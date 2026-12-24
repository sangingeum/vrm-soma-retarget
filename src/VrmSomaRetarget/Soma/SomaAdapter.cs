using System.Numerics;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Mapping;

namespace VrmSomaRetarget.Soma;

/// <summary>
/// The SOMA 30-joint adapter: the canonical SOMA skeleton, the pose representation (joint
/// positions plus 6D rotations in SOMA model space), and the SOMA motion feature frame.
/// </summary>
/// <remarks>
/// <para>
/// The 30-joint layout and its order are part of the SOMA motion format. The rest pose is
/// SOMA-X's T-pose reference <c>t_pose_world__v0.2.0</c> (world orientations) combined with
/// the 30-joint BVH offsets (local translations), carried here as data. Units are metres,
/// +Y up, +Z forward, right-handed — the same conventions as glTF, so no axis swap is needed.
/// The four finger end markers are collapsed onto the hand in the 30-joint tree, which is
/// what the SOMA 30-joint motion subset does.
/// </para>
/// <para>
/// The pose representation is <see cref="SomaPose"/>: 30 model-space joint positions and 30
/// model-space global rotations, with 6D as the storage form (<see cref="Rotation6D"/>).
/// </para>
/// </remarks>
public static class SomaAdapter
{
    /// <summary>Informative name of the SOMA canonical skeleton.</summary>
    public const string SkeletonName = "SOMA-30";

    /// <summary>
    /// SOMA-X T-pose height measured to <c>HeadEnd</c>, metres. Informative only: the 30-joint
    /// layout has no head-end joint and no math uses this value (root motion uses the hips
    /// rest height, <see cref="Skeleton.HipHeight"/>).
    /// </summary>
    public const float ReferenceHeight = 1.7717f;

    /// <summary>The SOMA motion sampling rate, Hz.</summary>
    public const float SampleRateHz = 30f;

    private readonly record struct JointRow(
        string Name, HumanoidJoint Semantic, int Parent, Vector3 RestPosition, Quaternion RestRotation);

    // Appendix A of docs/MATH.md: SOMA-X v0.2.0 T-pose world orientations and the 30-joint
    // BVH offsets, expressed as canonical local transforms. Five decimals.
    private static readonly JointRow[] Rows =
    {
        new("Hips", HumanoidJoint.Hips, -1,
            new Vector3(-0.00005f, 1.01282f, 0.00000f), new Quaternion(0.49657f, 0.50340f, 0.49657f, 0.50340f)),
        new("Spine1", HumanoidJoint.Spine, 0,
            new Vector3(0.05004f, -0.00037f, -0.00014f), new Quaternion(-0.00000f, 0.00000f, -0.00411f, 0.99999f)),
        new("Spine2", HumanoidJoint.Chest, 1,
            new Vector3(0.07125f, -0.00000f, -0.00000f), new Quaternion(-0.00000f, -0.00000f, -0.02953f, 0.99956f)),
        new("Chest", HumanoidJoint.UpperChest, 2,
            new Vector3(0.07594f, 0.00000f, -0.00000f), new Quaternion(0.00000f, 0.00000f, 0.03870f, 0.99925f)),
        new("Neck1", HumanoidJoint.Neck1, 3,
            new Vector3(0.26313f, -0.00460f, -0.00182f), new Quaternion(0.00000f, 0.00000f, 0.15052f, 0.98861f)),
        new("Neck2", HumanoidJoint.Neck2, 4,
            new Vector3(0.08046f, -0.00000f, -0.00000f), new Quaternion(0.00000f, -0.00000f, 0.00000f, 1.00000f)),
        new("Head", HumanoidJoint.Head, 5,
            new Vector3(0.06433f, -0.00000f, -0.00000f), new Quaternion(-0.00000f, -0.00000f, -0.21155f, 0.97737f)),
        new("Jaw", HumanoidJoint.Jaw, 6,
            new Vector3(0.00109f, 0.03129f, 0.00003f), new Quaternion(-0.00000f, -0.00000f, 0.00497f, 0.99999f)),
        new("LeftEye", HumanoidJoint.LeftEye, 6,
            new Vector3(0.04452f, 0.08166f, 0.03206f), new Quaternion(0.03310f, 0.00100f, 0.09726f, 0.99471f)),
        new("RightEye", HumanoidJoint.RightEye, 6,
            new Vector3(0.04437f, 0.08136f, -0.03222f), new Quaternion(-0.03310f, -0.00100f, 0.09726f, 0.99471f)),
        new("LeftShoulder", HumanoidJoint.LeftShoulder, 3,
            new Vector3(0.23219f, 0.05196f, 0.01622f), new Quaternion(0.12550f, -0.69588f, -0.12304f, 0.69632f)),
        new("LeftArm", HumanoidJoint.LeftUpperArm, 10,
            new Vector3(0.15902f, 0.00000f, -0.00000f), new Quaternion(-0.00000f, 0.00000f, 0.17574f, 0.98444f)),
        new("LeftForeArm", HumanoidJoint.LeftLowerArm, 11,
            new Vector3(0.28739f, -0.00000f, -0.00000f), new Quaternion(0.00000f, 0.00000f, 0.00000f, 1.00000f)),
        new("LeftHand", HumanoidJoint.LeftHand, 12,
            new Vector3(0.27094f, -0.00000f, -0.00000f), new Quaternion(0.08467f, 0.00011f, 0.00030f, 0.99641f)),
        new("LeftHandThumbEnd", HumanoidJoint.LeftHandThumbEnd, 13,
            new Vector3(0.12269f, 0.05303f, 0.02361f), new Quaternion(0.64470f, -0.00029f, -0.00013f, 0.76444f)),
        new("LeftHandMiddleEnd", HumanoidJoint.LeftHandMiddleEnd, 13,
            new Vector3(0.19031f, -0.00006f, 0.00022f), new Quaternion(-0.08467f, -0.00011f, -0.00030f, 0.99641f)),
        new("RightShoulder", HumanoidJoint.RightShoulder, 3,
            new Vector3(0.23162f, 0.05296f, -0.01380f), new Quaternion(0.69588f, 0.12550f, 0.69632f, 0.12304f)),
        new("RightArm", HumanoidJoint.RightUpperArm, 16,
            new Vector3(-0.16027f, -0.00000f, 0.00000f), new Quaternion(-0.00000f, 0.00000f, 0.17574f, 0.98444f)),
        new("RightForeArm", HumanoidJoint.RightLowerArm, 17,
            new Vector3(-0.28737f, 0.00000f, 0.00000f), new Quaternion(0.00000f, 0.00000f, 0.00000f, 1.00000f)),
        new("RightHand", HumanoidJoint.RightHand, 18,
            new Vector3(-0.27134f, 0.00000f, -0.00000f), new Quaternion(0.08467f, 0.00011f, 0.00030f, 0.99641f)),
        new("RightHandThumbEnd", HumanoidJoint.RightHandThumbEnd, 19,
            new Vector3(-0.12265f, -0.05273f, -0.02357f), new Quaternion(0.64470f, -0.00029f, -0.00013f, 0.76444f)),
        new("RightHandMiddleEnd", HumanoidJoint.RightHandMiddleEnd, 19,
            new Vector3(-0.19020f, 0.00004f, -0.00015f), new Quaternion(-0.08467f, -0.00011f, -0.00030f, 0.99641f)),
        new("LeftLeg", HumanoidJoint.LeftUpperLeg, 0,
            new Vector3(-0.08443f, 0.02568f, 0.10043f), new Quaternion(-0.00000f, -0.00000f, 0.99998f, -0.00683f)),
        new("LeftShin", HumanoidJoint.LeftLowerLeg, 22,
            new Vector3(0.43229f, 0.00000f, -0.00000f), new Quaternion(0.00000f, 0.00000f, 0.00000f, 1.00000f)),
        new("LeftFoot", HumanoidJoint.LeftFoot, 23,
            new Vector3(0.42299f, 0.00000f, 0.00000f), new Quaternion(-0.00000f, 0.00000f, -0.56694f, 0.82376f)),
        new("LeftToeBase", HumanoidJoint.LeftToes, 24,
            new Vector3(0.14166f, 0.00000f, -0.00000f), new Quaternion(0.00023f, 0.00070f, -0.04126f, 0.99915f)),
        new("RightLeg", HumanoidJoint.RightUpperLeg, 0,
            new Vector3(-0.08304f, 0.02593f, -0.10047f), new Quaternion(0.00000f, -0.00000f, 0.00683f, 0.99998f)),
        new("RightShin", HumanoidJoint.RightLowerLeg, 26,
            new Vector3(-0.43370f, 0.00000f, -0.00000f), new Quaternion(0.00000f, 0.00000f, 0.00000f, 1.00000f)),
        new("RightFoot", HumanoidJoint.RightFoot, 27,
            new Vector3(-0.42261f, 0.00000f, -0.00000f), new Quaternion(0.00000f, -0.00000f, -0.56694f, 0.82376f)),
        new("RightToeBase", HumanoidJoint.RightToes, 28,
            new Vector3(-0.14222f, -0.00000f, -0.00000f), new Quaternion(0.00023f, 0.00070f, -0.04126f, 0.99915f)),
    };

    static SomaAdapter()
    {
        var joints = new JointDefinition[Rows.Length];
        for (var i = 0; i < Rows.Length; i++)
        {
            joints[i] = new JointDefinition(Rows[i].Semantic, Rows[i].Parent, Rows[i].RestPosition, Rows[i].RestRotation);
        }

        Definition = new SkeletonDefinition(SkeletonName, joints, 0, ReferenceHeight);
        Skeleton = new Skeleton(Definition);
    }

    /// <summary>The canonical SOMA 30-joint skeleton definition.</summary>
    public static SkeletonDefinition Definition { get; }

    /// <summary>The canonical SOMA 30-joint skeleton.</summary>
    public static Skeleton Skeleton { get; }

    /// <summary>The SOMA joint names in model order.</summary>
    public static IReadOnlyList<string> JointNames => HumanoidMapping.SomaJointNames;

    /// <summary>The four SOMA foot-contact joints (output columns 0..3): LeftFoot, LeftToeBase, RightFoot, RightToeBase.</summary>
    public static IReadOnlyList<int> ContactJointIndices { get; } = new[] { 24, 25, 28, 29 };

    /// <summary>
    /// Encodes a canonical pose on the SOMA skeleton as a <see cref="SomaPose"/>: model-space
    /// joint positions from forward kinematics and model-space global rotations.
    /// </summary>
    public static SomaPose Encode(Pose somaPose)
    {
        ArgumentNullException.ThrowIfNull(somaPose);
        var world = Skeleton.ForwardKinematics(somaPose, out var positions);
        return new SomaPose(positions, world);
    }

    /// <summary>
    /// Decodes a <see cref="SomaPose"/> into a canonical pose on the SOMA skeleton: local
    /// rotations from the global rotations and the hips position as the root translation;
    /// joint positions are recomputed by forward kinematics on the SOMA rest offsets.
    /// </summary>
    public static Pose Decode(SomaPose somaPose)
    {
        ArgumentNullException.ThrowIfNull(somaPose);
        var local = Skeleton.LocalFromWorld(somaPose.GlobalRotations, somaPose.Positions[Skeleton.RootIndex]);
        return local.WithJointPositions(Skeleton.JointPositions(local));
    }

    /// <summary>The 180 rotation values (30 joints times 6) of a <see cref="SomaPose"/>.</summary>
    public static float[] ToRotation6D(SomaPose pose)
    {
        ArgumentNullException.ThrowIfNull(pose);
        var values = new float[SomaPose.JointCount * Rotation6D.Size];
        for (var j = 0; j < SomaPose.JointCount; j++)
        {
            Rotation6D.FromQuaternion(pose.GlobalRotations[j], values.AsSpan(j * Rotation6D.Size, Rotation6D.Size));
        }

        return values;
    }

    /// <summary>
    /// Builds a <see cref="SomaPose"/> from the 180 rotation values and 30 joint positions,
    /// orthonormalizing each 6D rotation. A degenerate 6D input (zero-length first column,
    /// parallel columns or a non-finite value) is reported as a diagnostic and reconstructed
    /// deterministically: non-finite values return the identity rotation, the other cases use
    /// a deterministic perpendicular.
    /// </summary>
    public static SomaPose FromRotation6D(
        ReadOnlySpan<float> rotation6D,
        Vector3[] positions,
        out IReadOnlyList<Diagnostic> diagnostics)
    {
        if (rotation6D.Length != SomaPose.JointCount * Rotation6D.Size)
        {
            throw new ArgumentException(
                $"Expected {SomaPose.JointCount * Rotation6D.Size} 6D rotation values, got {rotation6D.Length}.",
                nameof(rotation6D));
        }

        var list = new List<Diagnostic>();
        var rotations = new Quaternion[SomaPose.JointCount];
        for (var j = 0; j < SomaPose.JointCount; j++)
        {
            rotations[j] = Rotation6D.ToQuaternion(
                rotation6D.Slice(j * Rotation6D.Size, Rotation6D.Size),
                out var degenerate);
            if (degenerate)
            {
                list.Add(new Diagnostic(
                    DiagnosticCodes.Degenerate6D,
                    DiagnosticSeverity.Warning,
                    $"SOMA joint {JointNames[j]} has a degenerate 6D rotation (zero-length first column, parallel columns or non-finite values); a deterministic fallback was used.",
                    HumanoidMapping.SomaJointSemantics[j]));
            }
        }

        diagnostics = list;
        return new SomaPose(positions, rotations);
    }

    /// <summary>
    /// The heading of a SOMA pose in radians from the leg joints (E3): the ground-plane
    /// direction perpendicular to the vector from the left leg to the right leg. Facing +Z
    /// gives 0.
    /// </summary>
    public static float HeadingFromLegs(Vector3 leftLegPosition, Vector3 rightLegPosition)
    {
        var across = new Vector3(rightLegPosition.X - leftLegPosition.X, 0f, rightLegPosition.Z - leftLegPosition.Z);
        var length = across.Length();
        if (length < 1e-9f)
        {
            return 0f;
        }

        across /= length;
        var forward = Vector3.Cross(Vector3.UnitY, across);
        return MathF.Atan2(forward.X, forward.Z);
    }

    /// <summary>
    /// Encodes one SOMA feature frame (E26-E30): the 29 positions relative to the root ground
    /// position, the 30 6D rotations, the global root feature and the local root feature.
    /// When <paramref name="nextPose"/> is given its root displacement and heading change give
    /// the local root velocities; otherwise the velocities are zero (the last-frame rule).
    /// </summary>
    public static SomaFeatureFrame EncodeFrame(Pose somaPose, Pose? nextPose = null)
    {
        ArgumentNullException.ThrowIfNull(somaPose);
        var world = Skeleton.ForwardKinematics(somaPose, out var p);

        var local = new float[SomaFeatureFrame.LocalPosesLength];
        var ground = new Vector3(p[0].X, 0f, p[0].Z);
        for (var j = 1; j < SomaPose.JointCount; j++)
        {
            var relative = p[j] - ground;
            var offset = 3 * (j - 1);
            local[offset] = relative.X;
            local[offset + 1] = relative.Y;
            local[offset + 2] = relative.Z;
        }

        for (var j = 0; j < SomaPose.JointCount; j++)
        {
            Rotation6D.FromQuaternion(world[j], local.AsSpan(SomaFeatureFrame.PositionLength + j * Rotation6D.Size, Rotation6D.Size));
        }

        var heading = HeadingFromLegs(p[22], p[26]);
        var global = new[] { p[0].X, p[0].Y, p[0].Z, MathF.Cos(heading), MathF.Sin(heading) };

        float headingRate = 0f, velocityX = 0f, velocityZ = 0f;
        if (nextPose != null)
        {
            Skeleton.ForwardKinematics(nextPose, out var next);
            var nextHeading = HeadingFromLegs(next[22], next[26]);
            headingRate = WrapRadians(nextHeading - heading) * SampleRateHz;
            velocityX = (next[0].X - p[0].X) * SampleRateHz;
            velocityZ = (next[0].Z - p[0].Z) * SampleRateHz;
        }

        var localRoot = new[] { headingRate, velocityX, velocityZ, p[0].Y };
        return new SomaFeatureFrame(local, global, localRoot);
    }

    /// <summary>
    /// Decodes the rotation block of a SOMA feature frame, as the SOMA engine does: the global
    /// rotations come from the 30 6D values and the joint positions from forward kinematics on
    /// the SOMA rest offsets rooted at <paramref name="hipsPosition"/>. The 87 stored position
    /// values are features and are not used to reconstruct the pose.
    /// </summary>
    public static SomaPose DecodeLocalPoses(
        ReadOnlySpan<float> localPoses,
        Vector3 hipsPosition,
        out IReadOnlyList<Diagnostic> diagnostics)
    {
        if (localPoses.Length != SomaFeatureFrame.LocalPosesLength)
        {
            throw new ArgumentException(
                $"Expected {SomaFeatureFrame.LocalPosesLength} local pose values, got {localPoses.Length}.",
                nameof(localPoses));
        }

        var rotations = new Quaternion[SomaPose.JointCount];
        var list = new List<Diagnostic>();
        for (var j = 0; j < SomaPose.JointCount; j++)
        {
            rotations[j] = Rotation6D.ToQuaternion(
                localPoses.Slice(SomaFeatureFrame.PositionLength + j * Rotation6D.Size, Rotation6D.Size),
                out var degenerate);
            if (degenerate)
            {
                list.Add(new Diagnostic(
                    DiagnosticCodes.Degenerate6D,
                    DiagnosticSeverity.Warning,
                    $"SOMA joint {JointNames[j]} has a degenerate 6D rotation (zero-length first column, parallel columns or non-finite values); a deterministic fallback was used.",
                    HumanoidMapping.SomaJointSemantics[j]));
            }
        }

        var local = Skeleton.LocalFromWorld(rotations, hipsPosition);
        var positions = Skeleton.JointPositions(local);
        diagnostics = list;
        return new SomaPose(positions, rotations);
    }

    private static float WrapRadians(float angle) => MathF.Atan2(MathF.Sin(angle), MathF.Cos(angle));
}
