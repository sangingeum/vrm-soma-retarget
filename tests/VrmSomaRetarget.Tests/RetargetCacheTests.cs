using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Clips;
using VrmSomaRetarget.Mapping;
using VrmSomaRetarget.Retarget;
using VrmSomaRetarget.Soma;
using VrmSomaRetarget.Vrm;
using Xunit;
using Xunit.Abstractions;

namespace VrmSomaRetarget.Tests;

public sealed class RetargetCacheTests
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

    public RetargetCacheTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void SkeletonCache_VrmFileHit_MatchesColdLoad_AndAutoInvalidatesOnContentOrOverrideChange()
    {
        var sourceVrm = GetFixturePath("humanis-default");
        var tempDir = Path.Combine(Path.GetTempPath(), $"vrm-soma-skel-cache-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var tempVrm = Path.Combine(tempDir, "avatar.vrm");
            File.Copy(sourceVrm, tempVrm);

            var cache = new SkeletonCache(maxEntries: 8);
            var cold = VrmAdapter.ReadFile(tempVrm);

            var first = cache.GetOrLoadVrmFile(tempVrm);
            var second = cache.GetOrLoadVrmFile(tempVrm);

            Assert.Same(first, second);
            Assert.NotNull(first.Skeleton);
            Assert.Equal(cold.Skeleton!.Count, first.Skeleton!.Count);
            Assert.Equal(cold.Skeleton.HipHeight, first.Skeleton.HipHeight);

            var stats = cache.GetStatistics();
            Assert.Equal(1, stats.Count);
            Assert.Equal(1, stats.Misses);
            Assert.Equal(1, stats.Hits);
            Assert.Equal(0.5, stats.HitRate, 6);

            // Different BoneMappingOverride produces a separate entry (miss, not stale hit).
            var ov = new BoneMappingOverride
            {
                Name = "MarkJawAbsent",
                AbsentJoints = new[] { HumanoidJoint.Jaw },
            };
            var withOv = cache.GetOrLoadVrmFile(tempVrm, ov);
            Assert.NotSame(first, withOv);
            Assert.Equal(2, cache.Count);

            // Modifying file bytes on disk changes the SHA-256 content key -> automatic miss & reload!
            var bytes = File.ReadAllBytes(tempVrm);
            var modified = new byte[bytes.Length + 4];
            Array.Copy(bytes, modified, bytes.Length);
            // GLB trailing 4 zero padding bytes change SHA-256 while keeping header/chunks valid?
            // Safer: copy a different committed fixture to the exact same path!
            File.Copy(GetFixturePath("Seed-san"), tempVrm, overwrite: true);

            var reloaded = cache.GetOrLoadVrmFile(tempVrm);
            Assert.NotSame(first, reloaded);
            Assert.NotEqual(first.Skeleton.HipHeight, reloaded.Skeleton!.HipHeight);

            // Explicit path invalidation removes all versions cached at that path.
            var removed = cache.InvalidateVrmFile(tempVrm);
            Assert.Equal(3, removed);
            Assert.Equal(0, cache.Count);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void SkeletonCache_ExplicitKeyAndLruEviction_StayWithinMaxEntries()
    {
        var cache = new SkeletonCache(maxEntries: 2);
        var s1 = LoadFixtureSkeleton("humanis-default");
        var s2 = LoadFixtureSkeleton("Seed-san");
        var s3 = LoadFixtureSkeleton("Sakurada_Fumiriya");

        var calls = 0;
        var a = cache.GetOrAdd("k1", () => { calls++; return s1; });
        var b = cache.GetOrAdd("k2", () => { calls++; return s2; });
        // Touch k1 so k2 becomes the LRU entry.
        Assert.True(cache.TryGet("k1", out var hitA));
        Assert.Same(a, hitA);

        // Inserting k3 must evict k2 (LRU), keeping k1 and k3.
        var c = cache.GetOrAdd("k3", () => { calls++; return s3; });
        Assert.Same(s3, c);
        Assert.Equal(2, cache.Count);
        Assert.Equal(3, calls);
        Assert.Equal(1, cache.GetStatistics().Evictions);

        Assert.True(cache.TryGet("k1", out _));
        Assert.False(cache.TryGet("k2", out _));
        Assert.True(cache.TryGet("k3", out _));
        Assert.Same(s2, b);

        cache.Clear();
        Assert.Equal(0, cache.Count);
        Assert.Equal(0, cache.GetStatistics().TotalLookups);
    }

    [Fact]
    public void RestPoseCache_ReusesPrecomputedRestData_InvalidatesCleanly_AndDoesNotLeakSkeletons()
    {
        var skel = LoadFixtureSkeleton("humanis-default");
        var cache = new RestPoseCache(maxNamedEntries: 2);

        var first = cache.GetOrCompute(skel);
        var second = cache.GetOrCompute(skel);

        Assert.Same(first, second);
        Assert.Same(skel, first.Skeleton);
        Assert.Equal(skel.HipHeight, first.HipHeight);
        Assert.Equal(skel.Definition.Height, first.Height);
        Assert.NotNull(first.RestPose.JointPositions);
        Assert.Equal(skel.Count, first.BoneLengths.Count);
        for (var i = 0; i < skel.Count; i++)
        {
            Assert.Equal(skel.BoneLength(i), first.BoneLengths[i]);
            Assert.Equal(skel.RestPosition(i), first.RestPose.JointPositions![i]);
        }

        var stats = cache.GetStatistics();
        Assert.Equal(1, stats.Misses);
        Assert.Equal(1, stats.Hits);
        Assert.Equal(0.5, stats.HitRate, 6);

        Assert.True(cache.Invalidate(skel));
        var recomputed = cache.GetOrCompute(skel);
        Assert.NotSame(first, recomputed);

        // Named LRU bound check.
        var s2 = LoadFixtureSkeleton("Seed-san");
        var s3 = LoadFixtureSkeleton("Sakurada_Fumiriya");
        _ = cache.GetOrAdd("n1", () => skel);
        _ = cache.GetOrAdd("n2", () => s2);
        _ = cache.GetOrAdd("n3", () => s3);
        Assert.Equal(2, cache.NamedCount);
        Assert.Equal(1, cache.GetStatistics().Evictions);

        // Weak-reference GC reclamation check: unreferenced Skeleton is not pinned by RestPoseCache.
        var weakRef = CreateAndCacheEphemeralSkeleton(cache);
        for (var g = 0; g < 3 && weakRef.IsAlive; g++)
        {
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
            GC.WaitForPendingFinalizers();
        }

        Assert.False(weakRef.IsAlive);
    }

    [Fact]
    public void PoseCache_TransferAndSample_MatchColdResultsBitForBit_AndEnforceBounds()
    {
        var clip = LoadWalkDemoClip();
        var source = SomaAdapter.GetSkeleton(clip.RestReference);
        var target = LoadFixtureSkeleton("humanis-default");
        var sourcePose = SomaAdapter.Decode(clip.Frames[25], clip.RotationConvention, clip.RestReference);

        var cache = new PoseCache(maxEntries: 4, maxEstimatedBytes: 1024 * 1024);
        var cold = RetargetCore.Transfer(sourcePose, source, target);

        var r1 = cache.GetOrTransfer(sourcePose, source, target);
        var r2 = cache.GetOrTransfer(sourcePose, source, target);
        Assert.Same(r1, r2);
        AssertPosesBitEqual(cold.Pose, r1.Pose);
        Assert.Equal(1, cache.GetStatistics().Hits);
        Assert.Equal(1, cache.GetStatistics().Misses);

        // Changing a single bit in sourcePose must trigger a miss and recompute.
        var tweaked = sourcePose.Clone();
        tweaked.LocalRotations[0] = QuaternionMath.Multiply(
            tweaked.LocalRotations[0],
            QuaternionMath.FromAxisAngleDegrees(Vector3.UnitY, 0.5f));
        var rTweaked = cache.GetOrTransfer(tweaked, source, target);
        Assert.NotSame(r1, rTweaked);
        AssertPosesBitEqual(RetargetCore.Transfer(tweaked, source, target).Pose, rTweaked.Pose);

        // Clip sampling (GetOrSample and SampleInto) match cold RuntimeClipPlayer.Sample at quantized time.
        var player = RuntimeClipPlayer.FromSomaClip(clip, target);
        var coldBuf = new RuntimePoseBuffer(target);
        var cachedBuf = new RuntimePoseBuffer(target);
        var quantizedTime = 30f / 60f; // exact 0.5 s at 60 Hz
        player.Sample(quantizedTime, coldBuf, loop: true);

        var miss = cache.SampleInto("walk", player, quantizedTime, cachedBuf, loop: true, quantizationHz: 60);
        Assert.False(miss);
        Assert.Equal(coldBuf.LocalRotations.ToArray(), cachedBuf.LocalRotations.ToArray());
        Assert.Equal(coldBuf.RootTranslation, cachedBuf.RootTranslation);

        var hit = cache.SampleInto("walk", player, quantizedTime, cachedBuf, loop: true, quantizationHz: 60);
        Assert.True(hit);
        Assert.Equal(coldBuf.LocalRotations.ToArray(), cachedBuf.LocalRotations.ToArray());

        // Enforce MaxEntries LRU eviction bound.
        for (var tick = 1; tick <= 10; tick++)
        {
            _ = cache.GetOrSample("walk", player, tick / 60f, loop: true, quantizationHz: 60);
        }

        Assert.True(cache.Count <= cache.MaxEntries);
        Assert.True(cache.GetStatistics().Evictions > 0);

        // Enforce MaxEstimatedBytes bound.
        var tinyByteCache = new PoseCache(maxEntries: 100, maxEstimatedBytes: 4096);
        for (var tick = 0; tick < 20; tick++)
        {
            _ = tinyByteCache.GetOrSample("walk", player, tick / 60f, loop: true, quantizationHz: 60);
            Assert.True(tinyByteCache.EstimatedBytes <= tinyByteCache.MaxEstimatedBytes);
        }

        Assert.True(tinyByteCache.GetStatistics().Evictions > 0);
        Assert.True(cache.InvalidateClip("walk") > 0);
    }

    [Fact]
    public void AllThreeCaches_AreThreadSafeAndDeterministicUnderConcurrency()
    {
        var clip = LoadWalkDemoClip();
        var source = SomaAdapter.GetSkeleton(clip.RestReference);
        var vrmPath = GetFixturePath("humanis-default");
        var skelCache = new SkeletonCache(maxEntries: 16);
        var restCache = new RestPoseCache(maxNamedEntries: 16);
        var poseCache = new PoseCache(maxEntries: 32, maxEstimatedBytes: 4 * 1024 * 1024);

        var target = skelCache.GetOrLoadVrmFile(vrmPath).Skeleton!;
        var player = RuntimeClipPlayer.FromSomaClip(clip, target);
        var expectedTransfers = new RetargetResult[8];
        var sourcePoses = new Pose[8];
        for (var i = 0; i < 8; i++)
        {
            sourcePoses[i] = SomaAdapter.Decode(clip.Frames[i * 10], clip.RotationConvention, clip.RestReference);
            expectedTransfers[i] = RetargetCore.Transfer(sourcePoses[i], source, target);
        }

        Parallel.For(0, 8, new ParallelOptions { MaxDegreeOfParallelism = 8 }, worker =>
        {
            var localBuf = new RuntimePoseBuffer(target);
            for (var iter = 0; iter < 40; iter++)
            {
                var loaded = skelCache.GetOrLoadVrmFile(vrmPath);
                Assert.Same(target, loaded.Skeleton);

                var rest = restCache.GetOrCompute(target);
                Assert.Equal(target.HipHeight, rest.HipHeight);

                var idx = (worker + iter) % sourcePoses.Length;
                var xfer = poseCache.GetOrTransfer(sourcePoses[idx], source, target);
                AssertPosesBitEqual(expectedTransfers[idx].Pose, xfer.Pose);

                poseCache.SampleInto("walk", player, ((worker + iter) % 6) / 60f, localBuf, loop: true, quantizationHz: 60);
                Assert.Equal(target.Count, localBuf.JointCount);
            }
        });

        Assert.True(skelCache.GetStatistics().HitRate > 0.95);
        Assert.True(restCache.GetStatistics().HitRate > 0.95);
        Assert.True(poseCache.GetStatistics().HitRate > 0.80);
        Assert.True(poseCache.Count <= poseCache.MaxEntries);
    }

    /// <summary>
    /// Measurement-only cold-vs-cached comparison (NOT a pass/fail timing bar).
    /// Measures repeated VRM loading (SkeletonCache), repeated rest-pose queries (RestPoseCache),
    /// and repeated transfer/sample queries (PoseCache) on this host.
    /// </summary>
    [Fact]
    public void Measurement_ColdVsCached_HitRatesAndTimings()
    {
        var clip = LoadWalkDemoClip();
        var source = SomaAdapter.GetSkeleton(clip.RestReference);
        var vrmPath = GetFixturePath("humanis-default");
        var fixtures = AllFixtureDirs.Select(LoadFixtureSkeleton).ToArray();

        // 1. SkeletonCache: 15 repeated VRM file loads
        const int vrmLoads = 15;
        var swVrmCold = Stopwatch.StartNew();
        for (var i = 0; i < vrmLoads; i++)
        {
            _ = VrmAdapter.ReadFile(vrmPath);
        }

        swVrmCold.Stop();

        var skelCache = new SkeletonCache();
        var swVrmWarm = Stopwatch.StartNew();
        for (var i = 0; i < vrmLoads; i++)
        {
            _ = skelCache.GetOrLoadVrmFile(vrmPath);
        }

        swVrmWarm.Stop();
        var skelStats = skelCache.GetStatistics();

        // 2. RestPoseCache: 10,000 repeated rest-pose + bone-length queries across 7 fixtures
        const int restQueries = 10_000;
        var swRestCold = Stopwatch.StartNew();
        for (var i = 0; i < restQueries; i++)
        {
            var s = fixtures[i % fixtures.Length];
            var p = s.RestPose();
            var pos = s.JointPositions(p);
            _ = p.WithJointPositions(pos);
        }

        swRestCold.Stop();

        var restCache = new RestPoseCache();
        var swRestWarm = Stopwatch.StartNew();
        for (var i = 0; i < restQueries; i++)
        {
            _ = restCache.GetOrCompute(fixtures[i % fixtures.Length]);
        }

        swRestWarm.Stop();
        var restStats = restCache.GetStatistics();

        // 3. PoseCache: 500 agents x 10 shared pose queries = 5,000 transfers across 7 fixtures
        var samplePoses = Enumerable.Range(0, 10)
            .Select(k => SomaAdapter.Decode(clip.Frames[k * 9], clip.RotationConvention, clip.RestReference))
            .ToArray();

        var swPoseCold = Stopwatch.StartNew();
        for (var agent = 0; agent < 500; agent++)
        {
            var tgt = fixtures[agent % fixtures.Length];
            for (var k = 0; k < samplePoses.Length; k++)
            {
                _ = RetargetCore.Transfer(samplePoses[k], source, tgt);
            }
        }

        swPoseCold.Stop();

        var poseCache = new PoseCache(maxEntries: 256);
        var swPoseWarm = Stopwatch.StartNew();
        for (var agent = 0; agent < 500; agent++)
        {
            var tgt = fixtures[agent % fixtures.Length];
            for (var k = 0; k < samplePoses.Length; k++)
            {
                _ = poseCache.GetOrTransfer(samplePoses[k], source, tgt);
            }
        }

        swPoseWarm.Stop();
        var poseStats = poseCache.GetStatistics();

        _output.WriteLine(string.Format(
            CultureInfo.InvariantCulture,
            "SkeletonCache ({0} VRM loads): cold={1:F2} ms | cached={2:F2} ms | hitRate={3:P1} ({4} hits / {5} misses)",
            vrmLoads,
            swVrmCold.Elapsed.TotalMilliseconds,
            swVrmWarm.Elapsed.TotalMilliseconds,
            skelStats.HitRate,
            skelStats.Hits,
            skelStats.Misses));

        _output.WriteLine(string.Format(
            CultureInfo.InvariantCulture,
            "RestPoseCache ({0} queries): cold={1:F2} ms | cached={2:F2} ms | hitRate={3:P2} ({4} hits / {5} misses)",
            restQueries,
            swRestCold.Elapsed.TotalMilliseconds,
            swRestWarm.Elapsed.TotalMilliseconds,
            restStats.HitRate,
            restStats.Hits,
            restStats.Misses));

        _output.WriteLine(string.Format(
            CultureInfo.InvariantCulture,
            "PoseCache (5,000 transfers, 70 unique): cold={0:F2} ms | cached={1:F2} ms | hitRate={2:P2} ({3} hits / {4} misses, est={5:F1} KB)",
            swPoseCold.Elapsed.TotalMilliseconds,
            swPoseWarm.Elapsed.TotalMilliseconds,
            poseStats.HitRate,
            poseStats.Hits,
            poseStats.Misses,
            poseStats.EstimatedBytes / 1024.0));

        Assert.True(skelStats.HitRate > 0.90);
        Assert.True(restStats.HitRate > 0.99);
        Assert.True(poseStats.HitRate > 0.98);
    }

    private static WeakReference CreateAndCacheEphemeralSkeleton(RestPoseCache cache)
    {
        var joints = new[]
        {
            new JointDefinition(HumanoidJoint.Hips, -1, new Vector3(0f, 1f, 0f), Quaternion.Identity),
            new JointDefinition(HumanoidJoint.Spine, 0, new Vector3(0f, 0.2f, 0f), Quaternion.Identity),
        };
        var skel = new Skeleton(new SkeletonDefinition("ephemeral", joints, 0, 1.7f));
        _ = cache.GetOrCompute(skel);
        return new WeakReference(skel);
    }

    private static void AssertPosesBitEqual(Pose expected, Pose actual)
    {
        Assert.Equal(expected.RootTranslation, actual.RootTranslation);
        Assert.Equal(expected.LocalRotations, actual.LocalRotations);
    }

    private static SomaClip LoadWalkDemoClip()
    {
        var walkPath = Path.Combine(AppContext.BaseDirectory, "demo-clips", "source-clip-demo.json");
        return SourceClip.Load(walkPath).ToSomaClip();
    }

    private static Skeleton LoadFixtureSkeleton(string name)
        => VrmAdapter.ReadFile(GetFixturePath(name)).Skeleton!;

    private static string GetFixturePath(string name)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "VrmSomaRetarget.sln")))
        {
            dir = dir.Parent;
        }

        return Path.Combine(dir!.FullName, "fixtures", name, $"{name}.vrm");
    }
}
