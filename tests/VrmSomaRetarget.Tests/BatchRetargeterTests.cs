using System.Diagnostics;
using System.Globalization;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Clips;
using VrmSomaRetarget.Retarget;
using VrmSomaRetarget.Soma;
using VrmSomaRetarget.Vrm;
using Xunit;
using Xunit.Abstractions;

namespace VrmSomaRetarget.Tests;

public sealed class BatchRetargeterTests
{
    private static readonly string[] AllFixtureDirs =
    {
        "humanis-default",
        "humanis-wick",
        "VRM1_Constraint_Twist_Sample",
        "Seed-san",
        "Sendagaya_Shibu",
        "Sakurada_Fumiriya",
        "Sendagaya_Shino",
    };

    private readonly ITestOutputHelper _output;

    public BatchRetargeterTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void BatchTransfer_Skeletons_MatchesSingleCharacterPathBitForBit_InSequentialAndParallelModes()
    {
        var clip = LoadWalkDemoClip();
        var skeletons = LoadAllFixtureSkeletons();

        var seq = BatchRetargeter.Transfer(clip, skeletons, new BatchRetargetOptions { EnableParallelism = false });
        var par = BatchRetargeter.Transfer(clip, skeletons, new BatchRetargetOptions { EnableParallelism = true });

        Assert.False(seq.UsedParallelism);
        Assert.True(par.UsedParallelism);
        Assert.Equal(skeletons.Length, seq.CharacterCount);
        Assert.Equal(skeletons.Length, par.CharacterCount);
        Assert.Equal(clip.FrameCount, seq.SourceFramesDecoded);
        Assert.Equal(clip.FrameCount, par.SourceFramesDecoded);
        Assert.Equal(0, seq.Soma77ExpansionsPerformed);
        Assert.Equal(skeletons.Length, seq.RestCacheHits);
        Assert.Equal(skeletons.Length, par.RestCacheHits);

        for (var i = 0; i < skeletons.Length; i++)
        {
            var single = TransferClip.Transfer(clip, skeletons[i]);

            Assert.Equal(i, seq.Results[i].CharacterIndex);
            Assert.Equal(i, par.Results[i].CharacterIndex);
            Assert.Equal(skeletons[i].Definition.Name, seq.Results[i].CharacterId);
            Assert.Equal(skeletons[i].Definition.Name, par.Results[i].CharacterId);
            Assert.True(seq.Results[i].RestCacheReused);
            Assert.True(par.Results[i].RestCacheReused);
            Assert.Same(skeletons[i], seq.Results[i].Transfer.Target);
            Assert.Same(skeletons[i], par.Results[i].Transfer.Target);

            AssertTransferBitIdentical(single, seq.Results[i].Transfer);
            AssertTransferBitIdentical(single, par.Results[i].Transfer);
        }
    }

    [Fact]
    public void BatchTransfer_Profiles_ReusesRestCache_SharesSoma77Expansion_AndRegistersPlayers()
    {
        var clip = LoadWalkDemoClip();
        var skeletons = LoadAllFixtureSkeletons();

        // Heterogeneous per-character configs across the 7 fixtures:
        // even indices use SOMA-77 expansion; index 1 uses FloorClamp; index 3 locks horizontal root motion.
        var profiles = new CharacterRetargetProfile[skeletons.Length];
        var cachedRestBefore = new Pose[skeletons.Length];
        for (var i = 0; i < skeletons.Length; i++)
        {
            var cfg = new CharacterRetargetConfig
            {
                UseSoma77Expansion = (i % 2) == 0,
                ContactIk = i == 1 ? new ContactIkOptions { Enable = false, FloorClamp = true } : null,
                ApplyRootMotion = i != 3,
            };
            profiles[i] = new CharacterRetargetProfile($"char-{i}-{AllFixtureDirs[i]}", skeletons[i], cfg);
            cachedRestBefore[i] = profiles[i].CachedRestPose;
        }

        var batch = BatchRetargeter.RegisterClipOnProfiles("walk", clip, profiles);

        Assert.Equal(profiles.Length, batch.CharacterCount);
        Assert.Equal(profiles.Length, batch.RestCacheHits);
        // 4 profiles requested SOMA-77 expansion on ProducerTpose -> expanded ONCE (not 4 times)!
        Assert.Equal(1, batch.Soma77ExpansionsPerformed);
        // 1 SOMA-30 decode (91 frames) + 1 SOMA-77 decode (91 frames) = 2 * FrameCount (not 7 * FrameCount)!
        Assert.Equal(clip.FrameCount * 2, batch.SourceFramesDecoded);

        for (var i = 0; i < profiles.Length; i++)
        {
            var entry = batch.Results[i];
            Assert.Same(profiles[i], entry.Profile);
            Assert.Same(cachedRestBefore[i], profiles[i].CachedRestPose);
            Assert.Same(profiles[i].Skeleton, entry.Transfer.Target);
            Assert.True(entry.RestCacheReused);

            // Registered player matches single-profile CreatePlayer bit-for-bit.
            Assert.True(profiles[i].TryGetClip("walk", out var registeredPlayer));
            var singlePlayer = profiles[i].CreatePlayer(clip);
            AssertTransferBitIdentical(singlePlayer.TransferResult!, registeredPlayer!.TransferResult!);
        }
    }

    [Fact]
    public void BatchTransfer_Soma77Clip_IsDeterministicAndMatchesSinglePath()
    {
        var clip77 = Soma77Adapter.ExpandClip(LoadWalkDemoClip());
        var skeletons = LoadAllFixtureSkeletons();

        var run1 = BatchRetargeter.Transfer(clip77, skeletons, new BatchRetargetOptions { EnableParallelism = true });
        var run2 = BatchRetargeter.Transfer(clip77, skeletons, new BatchRetargetOptions { EnableParallelism = false });

        Assert.Equal(clip77.FrameCount, run1.SourceFramesDecoded);
        Assert.Equal(0, run1.Soma77ExpansionsPerformed);
        Assert.Equal(skeletons.Length, run1.RestCacheHits);

        for (var i = 0; i < skeletons.Length; i++)
        {
            var single = TransferClip.Transfer(clip77, skeletons[i]);
            AssertTransferBitIdentical(single, run1.Results[i].Transfer);
            AssertTransferBitIdentical(single, run2.Results[i].Transfer);
        }
    }

    /// <summary>
    /// Measurement-only scaling benchmark (NOT a pass/fail timing bar): measures single-character
    /// loop vs sequential batch vs parallel batch at 1, 10, and 50 characters on the 91-frame walk
    /// clip and logs the observed timings.
    /// </summary>
    [Fact]
    public void Measurement_ScalingBenchmark_1_10_50_Characters()
    {
        var clip = LoadWalkDemoClip();
        var baseSkeletons = LoadAllFixtureSkeletons();
        var counts = new[] { 1, 10, 50 };

        // Warm up JIT once before measuring.
        var warmProfiles = BuildProfiles(baseSkeletons, 2);
        _ = BatchRetargeter.Transfer(clip, warmProfiles, new BatchRetargetOptions { EnableParallelism = true });
        _ = BatchRetargeter.Transfer(clip, warmProfiles, new BatchRetargetOptions { EnableParallelism = false });
        _ = TransferClip.Transfer(clip, baseSkeletons[0]);

        _output.WriteLine($"Batch Retargeting Scaling Measurement (clip='{clip.Name}', frames={clip.FrameCount}, CPUs={Environment.ProcessorCount}):");
        foreach (var n in counts)
        {
            var profiles = BuildProfiles(baseSkeletons, n);

            var swLoop = Stopwatch.StartNew();
            for (var i = 0; i < n; i++)
            {
                _ = TransferClip.Transfer(clip, profiles[i].Skeleton);
            }

            swLoop.Stop();

            var seq = BatchRetargeter.Transfer(clip, profiles, new BatchRetargetOptions { EnableParallelism = false });
            var par = BatchRetargeter.Transfer(clip, profiles, new BatchRetargetOptions { EnableParallelism = true });

            Assert.Equal(n, seq.CharacterCount);
            Assert.Equal(n, par.CharacterCount);
            Assert.Equal(clip.FrameCount, seq.SourceFramesDecoded);
            Assert.Equal(clip.FrameCount, par.SourceFramesDecoded);
            Assert.Equal(n, seq.RestCacheHits);
            Assert.Equal(n, par.RestCacheHits);

            _output.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "  N={0,2}: singleLoop={1,7:F2} ms ({2,5:F2} ms/char) | batchSeq={3,7:F2} ms ({4,5:F2} ms/char) | batchPar={5,7:F2} ms ({6,5:F2} ms/char) | decodedFrames={7}",
                n,
                swLoop.Elapsed.TotalMilliseconds,
                swLoop.Elapsed.TotalMilliseconds / n,
                seq.ElapsedMilliseconds,
                seq.ElapsedMilliseconds / n,
                par.ElapsedMilliseconds,
                par.ElapsedMilliseconds / n,
                par.SourceFramesDecoded));
        }
    }

    private static CharacterRetargetProfile[] BuildProfiles(IReadOnlyList<Skeleton> baseSkeletons, int count)
    {
        var profiles = new CharacterRetargetProfile[count];
        for (var i = 0; i < count; i++)
        {
            var skel = baseSkeletons[i % baseSkeletons.Count];
            profiles[i] = new CharacterRetargetProfile($"agent-{i:D2}", skel);
        }

        return profiles;
    }

    private static void AssertTransferBitIdentical(TransferClipResult expected, TransferClipResult actual)
    {
        Assert.Equal(expected.FrameCount, actual.FrameCount);
        Assert.Equal(expected.RootScale, actual.RootScale);
        Assert.Equal(expected.ContactIkApplied, actual.ContactIkApplied);
        Assert.Equal(expected.Soma77Applied, actual.Soma77Applied);
        Assert.Equal(expected.Diagnostics.Select(d => d.ToString()), actual.Diagnostics.Select(d => d.ToString()));

        for (var f = 0; f < expected.FrameCount; f++)
        {
            var ep = expected.Poses[f];
            var ap = actual.Poses[f];
            Assert.Equal(ep.RootTranslation, ap.RootTranslation);
            Assert.Equal(ep.JointCount, ap.JointCount);
            for (var j = 0; j < ep.JointCount; j++)
            {
                Assert.Equal(ep.LocalRotations[j], ap.LocalRotations[j]);
            }
        }
    }

    private static SomaClip LoadWalkDemoClip()
    {
        var walkPath = Path.Combine(AppContext.BaseDirectory, "demo-clips", "source-clip-demo.json");
        return SourceClip.Load(walkPath).ToSomaClip();
    }

    private static Skeleton[] LoadAllFixtureSkeletons()
    {
        var repoRoot = FindRepoRoot();
        var list = new Skeleton[AllFixtureDirs.Length];
        for (var i = 0; i < AllFixtureDirs.Length; i++)
        {
            var path = Path.Combine(repoRoot, "fixtures", AllFixtureDirs[i], $"{AllFixtureDirs[i]}.vrm");
            var model = VrmAdapter.ReadFile(path);
            Assert.True(model.IsValid, $"Failed to load fixture '{AllFixtureDirs[i]}'.");
            list[i] = model.Skeleton!;
        }

        return list;
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "VrmSomaRetarget.sln")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
