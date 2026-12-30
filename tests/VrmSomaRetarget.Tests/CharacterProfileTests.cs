using VrmSomaRetarget.Clips;

namespace VrmSomaRetarget.Tests;

/// <summary>
/// Verifies <see cref="CharacterRetargetProfile"/> and <see cref="CharacterRetargetConfig"/>:
/// per-character rest-pose caching, retarget configuration plumbing (ContactIk, FloorClamp,
/// SOMA-77 expansion, ApplyRootMotion), bit-exact parity with <see cref="TransferClip"/> across
/// all seven VRM fixtures, and the named clip registry seam with zero per-frame allocations.
/// </summary>
public class CharacterProfileTests
{
    public static IEnumerable<object[]> AllFixtures()
        => TestRigs.AllFixtureFiles.Select(f => new object[] { f });

    [Theory]
    [MemberData(nameof(AllFixtures))]
    public void CharacterProfile_CachesRestPoseAndMetrics_OnceAcrossAllSevenFixtures(string fixtureFile)
    {
        var skeleton = TestRigs.SkeletonFor(fixtureFile);
        var profile = new CharacterRetargetProfile(Path.GetFileNameWithoutExtension(fixtureFile), skeleton);

        Assert.Same(skeleton, profile.Skeleton);
        Assert.Same(profile.CachedRestPose, profile.CachedRestPose);
        AssertMath.ValueNear(skeleton.Definition.Height, profile.HeightMetres, 1e-6, "height");
        AssertMath.ValueNear(skeleton.HipHeight, profile.HipHeightMetres, 1e-6, "hipHeight");
        AssertMath.ValueNear(skeleton.HipHeight / SomaAdapter.Skeleton.HipHeight, profile.SomaRootScale, 1e-6, "somaRootScale");
        Assert.Equal(skeleton.Count, profile.RestLocalPositions.Count);
        Assert.Equal(skeleton.Count, profile.RestLocalRotations.Count);
        Assert.Equal(skeleton.Count, profile.RestWorldPositions.Count);
        Assert.Equal(skeleton.Count, profile.RestWorldRotations.Count);

        for (var i = 0; i < skeleton.Count; i++)
        {
            AssertMath.VectorNear(skeleton.RestLocalPosition(i), profile.RestLocalPositions[i], 1e-6f, $"localPos {i}");
            AssertMath.AngleNear(skeleton.RestLocalRotation(i), profile.RestLocalRotations[i], 1e-5, $"localRot {i}");
        }
    }

    [Theory]
    [MemberData(nameof(AllFixtures))]
    public void CharacterProfile_PlaybackMatchesTransferClip_OnAllSevenFixtures(string fixtureFile)
    {
        var skeleton = TestRigs.SkeletonFor(fixtureFile);
        var walkPath = Path.Combine(AppContext.BaseDirectory, "demo-clips", "source-clip-demo.json");
        var clip = SourceClip.Load(walkPath).ToSomaClip();

        var config = new CharacterRetargetConfig
        {
            ContactIk = new ContactIkOptions { Enable = true },
            UseSoma77Expansion = true,
            ApplyRootMotion = true,
        };

        var profile = new CharacterRetargetProfile(Path.GetFileNameWithoutExtension(fixtureFile), skeleton, config);
        var player = RuntimeClipPlayer.FromProfile(profile, clip);
        var directTransfer = TransferClip.TransferExpanded(clip, skeleton, config.ContactIk);

        Assert.Equal(directTransfer.FrameCount, player.FrameCount);
        Assert.True(player.ContactIkApplied);
        Assert.True(player.Soma77Applied);

        var buffer = profile.CreatePoseBuffer();
        for (var frame = 0; frame < directTransfer.FrameCount; frame += 10)
        {
            player.Sample(frame / clip.Fps, buffer, loop: false);
            var expectedPose = directTransfer.Poses[frame];
            var expectedPositions = skeleton.JointPositions(expectedPose);

            AssertMath.VectorNear(expectedPose.RootTranslation, buffer.RootTranslation, 1e-5f, $"{fixtureFile} f{frame} root");
            for (var i = 0; i < skeleton.Count; i++)
            {
                AssertMath.AngleNear(expectedPose.LocalRotations[i], buffer.GetLocalRotation(i), 1e-4, $"{fixtureFile} f{frame} rot {i}");
                AssertMath.VectorNear(expectedPositions[i], buffer.GetWorldPosition(i), 1e-5f, $"{fixtureFile} f{frame} pos {i}");
            }
        }
    }

    [Fact]
    public void CharacterProfile_ApplyRootMotionFalse_LocksHorizontalRootWhileKeepingVerticalAndRotations()
    {
        var skeleton = TestRigs.DefaultSkeleton;
        var walkPath = Path.Combine(AppContext.BaseDirectory, "demo-clips", "source-clip-demo.json");
        var clip = SourceClip.Load(walkPath).ToSomaClip();

        var rootMotionProfile = new CharacterRetargetProfile("root-on", skeleton, new CharacterRetargetConfig { ApplyRootMotion = true });
        var inPlaceProfile = new CharacterRetargetProfile("root-off", skeleton, new CharacterRetargetConfig { ApplyRootMotion = false });

        var playerOn = rootMotionProfile.CreatePlayer(clip);
        var playerOff = inPlaceProfile.CreatePlayer(clip);
        var bufOn = rootMotionProfile.CreatePoseBuffer();
        var bufOff = inPlaceProfile.CreatePoseBuffer();

        var restRoot = skeleton.RestPosition(skeleton.RootIndex);
        playerOn.Sample(1.5f, bufOn, loop: false);
        playerOff.Sample(1.5f, bufOff, loop: false);

        // Root motion moved forward in Z, whereas ApplyRootMotion=false locks X and Z to rest hips.
        Assert.True(Math.Abs(bufOn.RootTranslation.Z - restRoot.Z) > 0.5f);
        AssertMath.ValueNear(restRoot.X, bufOff.RootTranslation.X, 1e-6, "locked X");
        AssertMath.ValueNear(restRoot.Z, bufOff.RootTranslation.Z, 1e-6, "locked Z");
        AssertMath.ValueNear(bufOn.RootTranslation.Y, bufOff.RootTranslation.Y, 1e-6, "preserved Y");

        // All local rotations match identically.
        for (var i = 0; i < skeleton.Count; i++)
        {
            AssertMath.AngleNear(bufOn.GetLocalRotation(i), bufOff.GetLocalRotation(i), 1e-5, $"joint {i}");
        }
    }

    [Fact]
    public void CharacterProfile_ClipRegistry_PlaysAndCrossfadesByClipId_WithZeroPerFrameAllocations()
    {
        var profile = CharacterRetargetProfile.FromVrmModel(TestRigs.SeedSan, "seed-san-hero", new CharacterRetargetConfig
        {
            ContactIk = new ContactIkOptions { Enable = false, FloorClamp = true },
        });

        var walkPath = Path.Combine(AppContext.BaseDirectory, "demo-clips", "source-clip-demo.json");
        var walkClip = SourceClip.Load(walkPath).ToSomaClip();
        var idleClip = new SomaClip("idle", 30f, new[] { walkClip.Frames[0], walkClip.Frames[0] });

        profile.RegisterClip("walk", walkClip);
        profile.RegisterClip("idle", idleClip);
        Assert.Contains("walk", profile.RegisteredClipIds);
        Assert.Contains("idle", profile.RegisteredClipIds);

        var crossfader = profile.CreateCrossfader();
        var buffer = profile.CreatePoseBuffer();

        // Warm up Tier-0/Tier-1 JIT before measuring per-frame crossfade allocations.
        crossfader.PlayClip(profile, "idle", loop: true);
        crossfader.CrossfadeToClip(profile, "walk", durationSeconds: 10.0f, loop: true);
        for (var w = 0; w < 64; w++)
        {
            crossfader.Advance(0.001f, buffer);
        }

        crossfader.PlayClip(profile, "idle", loop: true);
        crossfader.CrossfadeToClip(profile, "walk", durationSeconds: 0.5f, loop: true);
        crossfader.Advance(0.016f, buffer);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var step = 0; step < 100; step++)
        {
            crossfader.Advance(0.01f, buffer);
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0L, allocated);
        Assert.False(crossfader.IsCrossfading);
        Assert.True(profile.RemoveClip("idle"));
        Assert.False(profile.TryGetClip("idle", out _));
    }
}
