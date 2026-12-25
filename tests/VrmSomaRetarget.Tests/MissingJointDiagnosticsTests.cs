namespace VrmSomaRetarget.Tests;

/// <summary>
/// The missing-joint rules of MATH section 6.3: a source joint with no counterpart on the target
/// is absorbed by the next mapped descendant when the source joint has one (the world-delta copy
/// hands the descendant the posed orientation that already contains the joint's rotation), and
/// only a leaf joint is dropped.
/// </summary>
public class MissingJointDiagnosticsTests
{
    private static Skeleton Soma => SomaAdapter.Skeleton;

    [Fact]
    public void MissingShoulder_IsReported_As_Absorbed_And_TheArm_Carries_TheFullRotation()
    {
        var vrm = TestRigs.DefaultSkeleton;
        var target = WithoutJoint(vrm, HumanoidJoint.LeftShoulder);
        Assert.False(target.Has(HumanoidJoint.LeftShoulder));

        // 20 degrees on the SOMA left shoulder alone.
        var pose = Soma.PoseFromNormalizedRotations(new Dictionary<HumanoidJoint, Quaternion>
        {
            [HumanoidJoint.LeftShoulder] = TestPoses.Z(20f),
        });
        var result = RetargetCore.Transfer(pose, Soma, target);

        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.FoldedJoint && d.Joint == HumanoidJoint.LeftShoulder && d.Severity == DiagnosticSeverity.Info);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.DroppedJoint && d.Joint == HumanoidJoint.LeftShoulder);
        Assert.Contains(result.Diagnostics, d => d.Joint == HumanoidJoint.LeftShoulder && d.Message.Contains("absorbed", StringComparison.Ordinal));

        // The next mapped descendant — leftUpperArm — reproduces the 20 degree shoulder rotation exactly.
        var arm = target.IndexOf(HumanoidJoint.LeftUpperArm);
        var sourceArmDelta = Soma.WorldDeltas(pose)[Soma.IndexOf(HumanoidJoint.LeftUpperArm)];
        var targetArmDelta = target.WorldDeltas(result.Pose)[arm];
        Assert.True(QuaternionMath.AngleBetweenDegrees(sourceArmDelta, targetArmDelta) <= 1e-3, "target upper arm world delta equals SOMA LeftArm");
        AssertMath.ValueNear(20.0, QuaternionMath.AngleBetweenDegrees(targetArmDelta, Quaternion.Identity), 1e-3, "the shoulder's 20.00 degrees on the arm");
        AssertMath.ValueNear(20.0, QuaternionMath.AngleBetweenDegrees(result.Pose.LocalRotations[arm], target.RestLocalRotation(arm)), 1e-2, "arm local rotation carries 20.00 degrees");
    }

    [Fact]
    public void LeafJoint_WithNoCounterpart_IsStill_Dropped()
    {
        // A toe on a target without toes is a leaf: nothing absorbs it, so the warning stays.
        var vrm = TestRigs.DefaultSkeleton;
        var target = WithoutJoint(vrm, HumanoidJoint.LeftToes);
        var pose = Soma.PoseFromNormalizedRotations(new Dictionary<HumanoidJoint, Quaternion>
        {
            [HumanoidJoint.LeftToes] = TestPoses.X(15f),
        });
        var result = RetargetCore.Transfer(pose, Soma, target);
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.DroppedJoint && d.Joint == HumanoidJoint.LeftToes && d.Severity == DiagnosticSeverity.Warning);
    }

    /// <summary>
    /// The rig without one joint: children of the removed joint are re-parented to its parent and
    /// their rest local transforms are re-expressed in the new parent's rest frame, so the rest
    /// pose of the remaining joints is unchanged.
    /// </summary>
    private static Skeleton WithoutJoint(Skeleton rig, HumanoidJoint removed)
    {
        var drop = rig.IndexOf(removed);
        var joints = new List<JointDefinition>();
        for (var i = 0; i < rig.Count; i++)
        {
            if (i == drop)
            {
                continue;
            }

            var joint = rig.Definition.Joints[i];
            if (joint.ParentIndex == drop)
            {
                var newParent = rig.ParentOf(drop);
                var parentWorld = rig.RestWorldRotation(newParent);
                var restRotation = QuaternionMath.Multiply(QuaternionMath.Conjugate(parentWorld), rig.RestWorldRotation(i));
                var restPosition = QuaternionMath.Rotate(rig.RestPosition(i) - rig.RestPosition(newParent), QuaternionMath.Conjugate(parentWorld));
                joints.Add(joint with { ParentIndex = newParent, RestRotation = restRotation, RestPosition = restPosition });
                continue;
            }

            var parent = joint.ParentIndex > drop ? joint.ParentIndex - 1 : joint.ParentIndex;
            joints.Add(joint with { ParentIndex = parent });
        }

        return new Skeleton(new SkeletonDefinition(rig.Definition.Name + "-without-" + removed, joints, rig.Definition.RootIndex, rig.Definition.Height));
    }
}
