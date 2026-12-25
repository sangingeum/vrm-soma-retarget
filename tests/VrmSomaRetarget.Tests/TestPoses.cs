namespace VrmSomaRetarget.Tests;

/// <summary>Test poses authored as rest-normalized rotations (equation E8) on either rig.</summary>
internal static class TestPoses
{
    public static Quaternion X(float degrees) => QuaternionMath.FromAxisAngleDegrees(Vector3.UnitX, degrees);
    public static Quaternion Y(float degrees) => QuaternionMath.FromAxisAngleDegrees(Vector3.UnitY, degrees);
    public static Quaternion Z(float degrees) => QuaternionMath.FromAxisAngleDegrees(Vector3.UnitZ, degrees);

    /// <summary>Composes rotations left to right: the first argument is applied last.</summary>
    public static Quaternion Mul(params Quaternion[] rotations)
    {
        var result = Quaternion.Identity;
        foreach (var q in rotations)
        {
            result = QuaternionMath.Multiply(result, q);
        }

        return result;
    }

    /// <summary>T4: the worked pose of Appendix C on a VRM skeleton.</summary>
    public static Pose WorkedVrmPose(Skeleton vrm)
        => vrm.PoseFromNormalizedRotations(new Dictionary<HumanoidJoint, Quaternion>
        {
            [HumanoidJoint.LeftUpperArm] = Z(-45f),
            [HumanoidJoint.LeftLowerArm] = Y(-90f),
        });

    /// <summary>
    /// A full-body pose on the SOMA skeleton: pelvis twist, a torso bend, a head nod with a
    /// non-symmetric Neck2 split, jaw and eye rotations, lowered arms with elbow and wrist bends,
    /// finger end markers, a walking leg stance and a root displacement.
    /// </summary>
    public static Pose ModerateSomaPose() => ModerateSomaPose(SomaAdapter.Skeleton);

    public static Pose ModerateSomaPose(Skeleton skeleton)
    {
        var rotations = new Dictionary<HumanoidJoint, Quaternion>
        {
            [HumanoidJoint.Hips] = Mul(Y(10f), X(-3f)),
            [HumanoidJoint.Spine] = X(5f),
            [HumanoidJoint.Chest] = X(5f),
            [HumanoidJoint.UpperChest] = X(4f),
            [HumanoidJoint.Neck1] = Mul(Y(3f), X(4f)),
            [HumanoidJoint.Neck2] = X(6f),
            [HumanoidJoint.Head] = Mul(Y(5f), X(8f)),
            [HumanoidJoint.Jaw] = X(5f),
            [HumanoidJoint.LeftEye] = Y(6f),
            [HumanoidJoint.RightEye] = Y(6f),
            [HumanoidJoint.LeftShoulder] = Z(4f),
            [HumanoidJoint.LeftUpperArm] = Z(-65f),
            [HumanoidJoint.LeftLowerArm] = Y(-35f),
            [HumanoidJoint.LeftHand] = Y(-10f),
            [HumanoidJoint.LeftHandThumbEnd] = Z(8f),
            [HumanoidJoint.LeftHandMiddleEnd] = Y(-10f),
            [HumanoidJoint.RightShoulder] = Z(-4f),
            [HumanoidJoint.RightUpperArm] = Z(65f),
            [HumanoidJoint.RightLowerArm] = Y(35f),
            [HumanoidJoint.RightHand] = Y(10f),
            [HumanoidJoint.RightHandThumbEnd] = Z(-8f),
            [HumanoidJoint.RightHandMiddleEnd] = Y(10f),
            [HumanoidJoint.LeftUpperLeg] = X(-22f),
            [HumanoidJoint.LeftLowerLeg] = X(18f),
            [HumanoidJoint.LeftFoot] = X(-6f),
            [HumanoidJoint.LeftToes] = X(8f),
            [HumanoidJoint.RightUpperLeg] = X(14f),
            [HumanoidJoint.RightLowerLeg] = X(10f),
            [HumanoidJoint.RightFoot] = X(-4f),
            [HumanoidJoint.RightToes] = X(6f),
        };

        var root = skeleton.RestPosition(skeleton.RootIndex) + new Vector3(0.06f, -0.03f, 0.10f);
        return skeleton.PoseFromNormalizedRotations(rotations, root);
    }

    /// <summary>
    /// A full-body pose on a VRM skeleton, authored in VRM semantics. Bones the rig lacks
    /// (upperChest, jaw, eyes, finger distals on the short fixture) stay at rest.
    /// </summary>
    public static Pose ModerateVrmPose(Skeleton vrm)
    {
        var rotations = new Dictionary<HumanoidJoint, Quaternion>
        {
            [HumanoidJoint.Hips] = Mul(Y(10f), X(-3f)),
            [HumanoidJoint.Spine] = X(5f),
            [HumanoidJoint.Chest] = X(5f),
            [HumanoidJoint.UpperChest] = X(4f),
            [HumanoidJoint.Neck] = Mul(Y(3f), X(4f)),
            [HumanoidJoint.Head] = Mul(Y(5f), X(8f)),
            [HumanoidJoint.Jaw] = X(5f),
            [HumanoidJoint.LeftEye] = Y(6f),
            [HumanoidJoint.RightEye] = Y(6f),
            [HumanoidJoint.LeftShoulder] = Z(4f),
            [HumanoidJoint.LeftUpperArm] = Z(-65f),
            [HumanoidJoint.LeftLowerArm] = Y(-35f),
            [HumanoidJoint.LeftHand] = Y(-10f),
            [HumanoidJoint.LeftThumbDistal] = Z(8f),
            [HumanoidJoint.LeftMiddleDistal] = Y(-10f),
            [HumanoidJoint.LeftIndexProximal] = Y(-12f),
            [HumanoidJoint.RightShoulder] = Z(-4f),
            [HumanoidJoint.RightUpperArm] = Z(65f),
            [HumanoidJoint.RightLowerArm] = Y(35f),
            [HumanoidJoint.RightHand] = Y(10f),
            [HumanoidJoint.RightThumbDistal] = Z(-8f),
            [HumanoidJoint.RightMiddleDistal] = Y(10f),
            [HumanoidJoint.RightIndexProximal] = Y(12f),
            [HumanoidJoint.LeftUpperLeg] = X(-22f),
            [HumanoidJoint.LeftLowerLeg] = X(18f),
            [HumanoidJoint.LeftFoot] = X(-6f),
            [HumanoidJoint.LeftToes] = X(8f),
            [HumanoidJoint.RightUpperLeg] = X(14f),
            [HumanoidJoint.RightLowerLeg] = X(10f),
            [HumanoidJoint.RightFoot] = X(-4f),
            [HumanoidJoint.RightToes] = X(6f),
        };

        var root = vrm.RestPosition(vrm.RootIndex) + new Vector3(0.06f, -0.03f, 0.10f);
        return vrm.PoseFromNormalizedRotations(rotations, root);
    }

    /// <summary>
    /// The same skeleton with the upper arms' rest local rotations turned <paramref name="degreesDown"/>
    /// down from the T-pose (the A-pose rig of MATH section 11.7); every offset and every other rest
    /// rotation is unchanged.
    /// </summary>
    public static Skeleton UpperArmAPose(Skeleton rig, double degreesDown)
    {
        var joints = rig.Definition.Joints.ToArray();
        foreach (var (semantic, sign) in new[]
                 {
                     (HumanoidJoint.LeftUpperArm, -1.0),
                     (HumanoidJoint.RightUpperArm, 1.0),
                 })
        {
            var index = rig.IndexOf(semantic);
            var parentWorld = rig.RestWorldRotation(rig.ParentOf(index));
            var world = rig.RestWorldRotation(index);
            var delta = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, (float)(sign * degreesDown * Math.PI / 180.0));
            var newWorld = QuaternionMath.Multiply(delta, world);
            var newLocal = QuaternionMath.Normalize(QuaternionMath.Multiply(QuaternionMath.Conjugate(parentWorld), newWorld));
            joints[index] = joints[index] with { RestRotation = newLocal };
        }

        return new Skeleton(new SkeletonDefinition(rig.Definition.Name + "-a-pose", joints, rig.Definition.RootIndex, rig.Definition.Height));
    }

    /// <summary>A nod of <paramref name="nodDegrees"/> about +X with the rest split on Neck2 and Head.</summary>
    public static Pose HeadNodSomaPose(float nodDegrees)
    {
        var skeleton = SomaAdapter.Skeleton;
        return skeleton.PoseFromNormalizedRotations(new Dictionary<HumanoidJoint, Quaternion>
        {
            [HumanoidJoint.Head] = X(nodDegrees),
        });
    }
}
