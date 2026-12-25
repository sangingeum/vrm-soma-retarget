using VrmSomaRetarget.Clips;

namespace VrmSomaRetarget.Tests;

/// <summary>
/// The missing-<c>upperChest</c> rule of MATH section 6.3 step 3 and section 10.2: a VRM rig
/// without <c>upperChest</c> carries the SOMA <c>Chest</c> delta on its <c>chest</c> bone, so the
/// ribcage follows SOMA <c>Chest</c> instead of SOMA <c>Spine2</c>, and SOMA <c>Spine2</c> is the
/// folded joint.
/// </summary>
public class ChestFoldTests
{
    public static IEnumerable<object[]> RigsWithoutUpperChest()
    {
        yield return new object[] { "Seed-san", TestRigs.SeedSanSkeleton };
        yield return new object[] { "humanis-wick", TestRigs.WickSkeleton };
    }

    [Theory]
    [MemberData(nameof(RigsWithoutUpperChest))]
    public void Ribcage_Chest_Takes_The_SomaChest_Delta_On_TheThreeDemoClips(string name, Skeleton target)
    {
        Assert.False(target.Has(HumanoidJoint.UpperChest), $"{name} has no upperChest");
        var soma = SomaAdapter.Skeleton;
        var somaChest = soma.IndexOf(HumanoidJoint.UpperChest);
        var targetChest = target.IndexOf(HumanoidJoint.Chest);

        foreach (var clipFile in new[] { "pose_puppet.json", "moving_chair.json", "parkour.json" })
        {
            var clip = SourceClip.Load(Path.Combine(AppContext.BaseDirectory, "demo-clips", clipFile)).ToSomaClip();
            var transfer = TransferClip.Transfer(clip, target);
            var maxLag = 0.0;
            for (var frame = 0; frame < clip.FrameCount; frame++)
            {
                var sourcePose = SomaAdapter.Decode(clip.Frames[frame], clip.RotationConvention, clip.RestReference);
                var sourceDelta = soma.WorldDeltas(sourcePose)[somaChest];
                var targetDelta = target.WorldDeltas(transfer.Poses[frame])[targetChest];
                maxLag = Math.Max(maxLag, QuaternionMath.AngleBetweenDegrees(targetDelta, sourceDelta));
            }

            Assert.True(maxLag <= 1e-3, $"{name} {clipFile}: ribcage (chest) lags SOMA Chest by {maxLag:0.######} deg");
            Assert.Contains(transfer.Diagnostics, d => d.Code == DiagnosticCodes.FoldedJoint && d.Joint == HumanoidJoint.Chest);
            Assert.DoesNotContain(transfer.Diagnostics, d => d.Code == DiagnosticCodes.FoldedJoint && d.Joint == HumanoidJoint.UpperChest);
        }
    }
}
