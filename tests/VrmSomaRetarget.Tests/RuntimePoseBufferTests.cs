using VrmSomaRetarget.Clips;
using VrmSomaRetarget.Producers;

namespace VrmSomaRetarget.Tests;

/// <summary>
/// Verifies <see cref="RuntimePoseBuffer"/> and <see cref="RuntimeClipPlayer"/>: direct in-memory
/// <see cref="SomaClip"/> / <see cref="Soma77Clip"/> playback without <c>.vrma</c> files,
/// frame-rate-independent interpolation, looping/clamping, zero per-frame heap allocations, and
/// exact numerical parity against the <see cref="VrmaExporter"/> / <see cref="VrmaReader"/> route.
/// </summary>
public class RuntimePoseBufferTests
{
    public static IEnumerable<object[]> AllFixtures()
        => TestRigs.AllFixtureFiles.Select(f => new object[] { f });

    [Theory]
    [MemberData(nameof(AllFixtures))]
    public void DirectPlayback_MatchesVrmaExportAndReadback_OnAllSevenFixtures(string fixtureFile)
    {
        var target = TestRigs.SkeletonFor(fixtureFile);
        var walkPath = Path.Combine(AppContext.BaseDirectory, "demo-clips", "source-clip-demo.json");
        var clip = SourceClip.Load(walkPath).ToSomaClip();

        var player = RuntimeClipPlayer.FromSomaClip(clip, target, new ContactIkOptions(), useSoma77Expansion: true);
        Assert.True(player.ContactIkApplied);
        Assert.True(player.Soma77Applied);
        Assert.Equal(clip.FrameCount, player.FrameCount);

        // Export the exact same retargeted clip to VRMA and read it back for parity comparison.
        var vrmaBytes = VrmaExporter.Export(target, player.TransferResult!);
        var vrma = VrmaReader.Read(vrmaBytes);
        Assert.True(vrma.IsValid, string.Join("; ", vrma.Diagnostics));
        Assert.Equal(clip.FrameCount, vrma.Samples.Count);

        var vrmaSkel = vrma.Skeleton!;
        var buffer = new RuntimePoseBuffer(target);

        // Compare every 5th frame across the clip (start, middle, end).
        for (var frame = 0; frame < clip.FrameCount; frame += 5)
        {
            var t = frame / clip.Fps;
            player.Sample(t, buffer, loop: false);
            AssertMath.ValueNear(t, buffer.SampleTime, 1e-6, $"sample time frame {frame}");

            var vrmaPose = vrma.Samples[frame];
            var vrmaWorldPos = vrmaSkel.JointPositions(vrmaPose);
            var vrmaWorldRot = vrmaSkel.WorldRotations(vrmaPose);

            AssertMath.VectorNear(vrmaPose.RootTranslation, buffer.RootTranslation, 1e-5f, $"{fixtureFile} f{frame} root");

            for (var i = 0; i < vrmaSkel.Count; i++)
            {
                var semantic = vrmaSkel.SemanticOf(i);
                var targetIndex = target.IndexOf(semantic);
                Assert.True(targetIndex >= 0);

                AssertMath.VectorNear(
                    vrmaWorldPos[i],
                    buffer.GetWorldPosition(targetIndex),
                    1e-5f,
                    $"{fixtureFile} f{frame} pos {semantic}");
                AssertMath.AngleNear(
                    vrmaWorldRot[i],
                    buffer.GetWorldRotation(targetIndex),
                    1e-3,
                    $"{fixtureFile} f{frame} rot {semantic}");
            }
        }
    }

    [Fact]
    public void RuntimeClipPlayer_InterpolatesMidFrameSmoothly_AndSupportsLoopAndClamp()
    {
        var target = TestRigs.DefaultSkeleton;
        var walkPath = Path.Combine(AppContext.BaseDirectory, "demo-clips", "source-clip-demo.json");
        var clip = SourceClip.Load(walkPath).ToSomaClip();
        var player = RuntimeClipPlayer.FromSomaClip(clip, target);

        var buf0 = new RuntimePoseBuffer(target);
        var buf1 = new RuntimePoseBuffer(target);
        var bufMid = new RuntimePoseBuffer(target);

        const int frame = 12;
        player.Sample(frame / clip.Fps, buf0);
        player.Sample((frame + 1) / clip.Fps, buf1);
        player.Sample((frame + 0.5f) / clip.Fps, bufMid);

        // Mid-frame root translation equals midpoint of frame and frame+1.
        var expectedRoot = Vector3.Lerp(buf0.RootTranslation, buf1.RootTranslation, 0.5f);
        AssertMath.VectorNear(expectedRoot, bufMid.RootTranslation, 1e-5f, "mid-frame root lerp");

        // Mid-frame local rotation equals slerp(q0, q1, 0.5) on every joint.
        for (var i = 0; i < target.Count; i++)
        {
            var expectedQ = QuaternionMath.Slerp(buf0.GetLocalRotation(i), buf1.GetLocalRotation(i), 0.5f);
            AssertMath.AngleNear(expectedQ, bufMid.GetLocalRotation(i), 1e-4, $"mid-frame joint {target.SemanticOf(i)}");
        }

        // Clamping beyond end matches last frame; negative clamps to frame 0.
        var bufEnd = new RuntimePoseBuffer(target);
        var bufOver = new RuntimePoseBuffer(target);
        player.Sample(player.DurationSeconds, bufEnd, loop: false);
        player.Sample(player.DurationSeconds + 10f, bufOver, loop: false);
        AssertMath.VectorNear(bufEnd.RootTranslation, bufOver.RootTranslation, 1e-6f, "clamped end");

        var bufStart = new RuntimePoseBuffer(target);
        var bufUnder = new RuntimePoseBuffer(target);
        player.Sample(0f, bufStart, loop: false);
        player.Sample(-5f, bufUnder, loop: false);
        AssertMath.VectorNear(bufStart.RootTranslation, bufUnder.RootTranslation, 1e-6f, "clamped start");

        // Looping wraps t + DurationSeconds back to t.
        var bufLoop = new RuntimePoseBuffer(target);
        player.Sample(0.5f, buf0, loop: true);
        player.Sample(0.5f + player.DurationSeconds, bufLoop, loop: true);
        AssertMath.VectorNear(buf0.RootTranslation, bufLoop.RootTranslation, 1e-5f, "loop wrap root");
        for (var i = 0; i < target.Count; i++)
        {
            AssertMath.AngleNear(buf0.GetLocalRotation(i), bufLoop.GetLocalRotation(i), 1e-3, $"loop wrap joint {i}");
        }
    }

    [Fact]
    public void RuntimeClipPlayer_PlaysNativeSoma77KimodoClip_DirectlyWithoutVrma()
    {
        var kimodoPath = Path.Combine(AppContext.BaseDirectory, "fixtures", "producers", "kimodo-somaskel77.npz");
        var kimodo = KimodoNpzReader.ReadFile(kimodoPath);
        Assert.True(kimodo.IsValid);
        Assert.NotNull(kimodo.Clip77);

        var target = TestRigs.FumiriyaSkeleton; // VRM 0.x
        var player = RuntimeClipPlayer.FromSoma77Clip(kimodo.Clip77!, target);
        Assert.True(player.Soma77Applied);
        Assert.Equal(kimodo.Clip77!.FrameCount, player.FrameCount);

        var buffer = new RuntimePoseBuffer(target);
        player.Sample(0.5f, buffer, loop: false);

        // World deltas in buffer match Skeleton.WorldDeltas(buffer.ToPose()) identically.
        var snapshot = buffer.ToPose();
        var expectedDeltas = target.WorldDeltas(snapshot);
        for (var i = 0; i < target.Count; i++)
        {
            AssertMath.AngleNear(expectedDeltas[i], buffer.GetWorldDelta(i), 1e-4, $"world delta {target.SemanticOf(i)}");
        }
    }

    [Fact]
    public void RuntimeClipPlayer_Sample_AllocatesZeroBytesPerFrame()
    {
        var target = TestRigs.DefaultSkeleton;
        var walkPath = Path.Combine(AppContext.BaseDirectory, "demo-clips", "source-clip-demo.json");
        var clip = SourceClip.Load(walkPath).ToSomaClip();
        var player = RuntimeClipPlayer.FromSomaClip(clip, target);
        var buffer = new RuntimePoseBuffer(target);

        // Warm up Tier-0/Tier-1 JIT across both exact-frame (WriteFrom) and interpolated paths.
        for (var i = 0; i < 64; i++)
        {
            player.Sample(0f, buffer, loop: true);
            player.Sample(0.123f, buffer, loop: true);
            player.Sample(0.456f, buffer, loop: false);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var step = 0; step < 200; step++)
        {
            player.Sample(step * 0.0166667f, buffer, loop: true);
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0L, allocated);
    }

    [Fact]
    public void RuntimeClipPlayer_SupportsFloorClampOnlyOption()
    {
        var target = TestRigs.SeedSanSkeleton;
        var walkPath = Path.Combine(AppContext.BaseDirectory, "demo-clips", "source-clip-demo.json");
        var clip = SourceClip.Load(walkPath).ToSomaClip();
        var options = new ContactIkOptions { Enable = false, FloorClamp = true };

        var player = RuntimeClipPlayer.FromSomaClip(clip, target, options);
        Assert.True(player.ContactIkApplied);

        var buffer = new RuntimePoseBuffer(target);
        player.Sample(1.0f, buffer);
        Assert.True(float.IsFinite(buffer.RootTranslation.Y));
    }
}
