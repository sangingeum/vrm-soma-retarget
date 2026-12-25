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
/// The 30-joint layout and its order are part of the SOMA motion format. Two rest references are
/// carried as data (<see cref="SomaRestReference"/>): the default <see cref="SomaRestReference.ProducerTpose"/>
/// is the producer's own (Kimodo standard) T-pose — rest offsets from the Apache-2.0 Kimodo
/// asset <c>somaskel77_standard_tpose.bvh</c> (commit <c>e1c219c</c>) and rest world orientations
/// from its companion <c>standard_t_pose_global_offsets_rots.p</c>: hips at y = 1.0 m, shin
/// tilted 4.72 degrees back (ankle 43.7 mm behind the SOMA-X position), thigh tilted 1.06
/// degrees back; and <see cref="SomaRestReference.SomaXv020"/> is SOMA-X v0.2.0's reference
/// <c>t_pose_world__v0.2.0</c> with vertical shins and hips at y = 1.01282 m. The four finger
/// end markers are collapsed onto the hand in the 30-joint tree, which is what the SOMA 30-joint
/// motion subset does. Units are metres, +Y up, +Z forward, right-handed — the same conventions
/// as glTF, so no axis swap is needed.
/// </para>
/// <para>
/// The pose representation is <see cref="SomaPose"/>: 30 model-space joint positions and 30
/// model-space global rotations, with 6D as the storage form (<see cref="Rotation6D"/>). The
/// global rotations are interpreted through a <see cref="SomaRotationConvention"/>:
/// <see cref="SomaRotationConvention.Absolute"/> (the default, SOMA-X / MotionBricks) are the
/// absolute joint orientations <c>W_m</c>, so the orientation delta is <c>Delta = W_m O^T</c>;
/// <see cref="SomaRotationConvention.TposeRelative"/> (the Kimodo NPZ <c>global_rot_mats</c>
/// convention) are the deltas <c>Delta</c> directly, with identity at the rest pose, so
/// <c>W_m = Delta O</c> and all-identity input decodes to the canonical rest / T-pose.
/// </para>
/// </remarks>
public static class SomaAdapter
{
    /// <summary>Informative name of the SOMA canonical skeleton.</summary>
    public const string SkeletonName = "SOMA-30";

    /// <summary>
    /// Height of the default rest reference (the producer's standard T-pose) to <c>HeadEnd</c>,
    /// metres. Informative only: the 30-joint layout has no head-end joint and no math uses this
    /// value (root motion uses the hips rest height, <see cref="Skeleton.HipHeight"/>).
    /// </summary>
    public const float ReferenceHeight = 1.75894f;

    /// <summary>Height of the SOMA-X v0.2.0 rest reference to <c>HeadEnd</c>, metres (informative).</summary>
    public const float SomaXv020ReferenceHeight = 1.7717f;

    /// <summary>The default rest reference: the producer's own (Kimodo standard) T-pose.</summary>
    public const SomaRestReference DefaultRestReference = SomaRestReference.ProducerTpose;

    /// <summary>
    /// The default rotation convention: absolute model-space joint orientations (today's
    /// behaviour). Kimodo NPZ input is T-pose-relative and must select
    /// <see cref="SomaRotationConvention.TposeRelative"/>.
    /// </summary>
    public const SomaRotationConvention DefaultRotationConvention = SomaRotationConvention.Absolute;

    /// <summary>The SOMA motion sampling rate, Hz.</summary>
    public const float SampleRateHz = 30f;

    private readonly record struct JointRow(
        string Name, HumanoidJoint Semantic, int Parent, Vector3 RestPosition, Quaternion RestRotation);

    // Producer's own T-pose (default), from NVIDIA Kimodo (Apache-2.0), commit e1c219c:
    //   https://github.com/nv-tlabs/kimodo/blob/e1c219c/kimodo/assets/skeletons/somaskel77/somaskel77_standard_tpose.bvh
    //   https://github.com/nv-tlabs/kimodo/blob/e1c219c/kimodo/assets/skeletons/somaskel77/standard_t_pose_global_offsets_rots.p
    // The 30-joint subset of the 77-joint hierarchy, expressed as canonical local transforms
    // (rest world orientations from the offsets file, rest offsets from the BVH; the end markers
    // collapsed onto the hand), five decimals. Hips at y = 1.0 m; the shin is tilted 4.72
    // degrees back (foot behind knee) and the thigh 1.06 degrees back. Bone lengths match the
    // SOMA-X v0.2.0 rows to 0.0084 mm except the two middle-finger end markers (0.17 mm).
    private static readonly JointRow[] ProducerTposeRows =
    {
        new("Hips", HumanoidJoint.Hips, -1,
            new Vector3(0.00000f, 1.00000f, 0.00000f), new Quaternion(0.49917f, 0.50083f, 0.49917f, 0.50083f)),
        new("Spine1", HumanoidJoint.Spine, 0,
            new Vector3(0.05004f, -0.00037f, -0.00014f), new Quaternion(-0.00000f, 0.00000f, -0.00043f, 1.00000f)),
        new("Spine2", HumanoidJoint.Chest, 1,
            new Vector3(0.07125f, -0.00000f, 0.00000f), new Quaternion(0.00000f, 0.00000f, -0.05171f, 0.99866f)),
        new("Chest", HumanoidJoint.UpperChest, 2,
            new Vector3(0.07594f, 0.00000f, -0.00000f), new Quaternion(-0.00000f, 0.00000f, 0.05204f, 0.99865f)),
        new("Neck1", HumanoidJoint.Neck1, 3,
            new Vector3(0.26313f, -0.00460f, -0.00182f), new Quaternion(-0.00000f, 0.00000f, 0.14636f, 0.98923f)),
        new("Neck2", HumanoidJoint.Neck2, 4,
            new Vector3(0.08046f, -0.00000f, -0.00000f), new Quaternion(-0.00000f, 0.00000f, 0.00917f, 0.99996f)),
        new("Head", HumanoidJoint.Head, 5,
            new Vector3(0.06433f, 0.00000f, -0.00000f), new Quaternion(-0.00000f, 0.00000f, -0.21155f, 0.97737f)),
        new("Jaw", HumanoidJoint.Jaw, 6,
            new Vector3(0.00109f, 0.03129f, 0.00003f), new Quaternion(-0.00000f, 0.00000f, 0.00000f, 1.00000f)),
        new("LeftEye", HumanoidJoint.LeftEye, 6,
            new Vector3(0.04452f, 0.08166f, 0.03206f), new Quaternion(0.03310f, 0.00084f, 0.09232f, 0.99518f)),
        new("RightEye", HumanoidJoint.RightEye, 6,
            new Vector3(0.04437f, 0.08136f, -0.03222f), new Quaternion(-0.03310f, -0.00083f, 0.09232f, 0.99518f)),
        new("LeftShoulder", HumanoidJoint.LeftShoulder, 3,
            new Vector3(0.23219f, 0.05196f, 0.01622f), new Quaternion(0.12550f, -0.69588f, -0.12304f, 0.69632f)),
        new("LeftArm", HumanoidJoint.LeftUpperArm, 10,
            new Vector3(0.15902f, 0.00000f, -0.00000f), new Quaternion(-0.00000f, -0.00000f, 0.17570f, 0.98444f)),
        new("LeftForeArm", HumanoidJoint.LeftLowerArm, 11,
            new Vector3(0.28739f, -0.00000f, -0.00000f), new Quaternion(0.00000f, -0.00000f, 0.00009f, 1.00000f)),
        new("LeftHand", HumanoidJoint.LeftHand, 12,
            new Vector3(0.27094f, -0.00000f, -0.00000f), new Quaternion(0.08465f, 0.00002f, 0.00000f, 0.99641f)),
        new("LeftHandThumbEnd", HumanoidJoint.LeftHandThumbEnd, 13,
            new Vector3(0.12269f, 0.05306f, 0.02359f), new Quaternion(0.64471f, -0.00005f, -0.00002f, 0.76443f)),
        new("LeftHandMiddleEnd", HumanoidJoint.LeftHandMiddleEnd, 13,
            new Vector3(0.19012f, 0.00017f, 0.00315f), new Quaternion(-0.11425f, -0.06383f, -0.00341f, 0.99139f)),
        new("RightShoulder", HumanoidJoint.RightShoulder, 3,
            new Vector3(0.23162f, 0.05296f, -0.01380f), new Quaternion(0.69588f, 0.12550f, 0.69632f, 0.12304f)),
        new("RightArm", HumanoidJoint.RightUpperArm, 16,
            new Vector3(-0.16027f, -0.00000f, 0.00000f), new Quaternion(0.00000f, -0.00000f, 0.17570f, 0.98444f)),
        new("RightForeArm", HumanoidJoint.RightLowerArm, 17,
            new Vector3(-0.28737f, 0.00000f, 0.00000f), new Quaternion(-0.00000f, -0.00000f, 0.00009f, 1.00000f)),
        new("RightHand", HumanoidJoint.RightHand, 18,
            new Vector3(-0.27134f, 0.00000f, 0.00000f), new Quaternion(0.08465f, 0.00002f, 0.00000f, 0.99641f)),
        new("RightHandThumbEnd", HumanoidJoint.RightHandThumbEnd, 19,
            new Vector3(-0.12265f, -0.05276f, -0.02356f), new Quaternion(0.64471f, -0.00005f, -0.00002f, 0.76443f)),
        new("RightHandMiddleEnd", HumanoidJoint.RightHandMiddleEnd, 19,
            new Vector3(-0.19001f, -0.00019f, -0.00309f), new Quaternion(-0.11426f, -0.06383f, -0.00341f, 0.99139f)),
        new("LeftLeg", HumanoidJoint.LeftUpperLeg, 0,
            new Vector3(-0.08443f, 0.02568f, 0.10043f), new Quaternion(0.00000f, -0.00000f, -0.99994f, 0.01095f)),
        new("LeftShin", HumanoidJoint.LeftLowerLeg, 22,
            new Vector3(0.43229f, -0.00000f, -0.00000f), new Quaternion(0.00000f, 0.00000f, 0.03191f, 0.99949f)),
        new("LeftFoot", HumanoidJoint.LeftFoot, 23,
            new Vector3(0.42299f, -0.00000f, 0.00000f), new Quaternion(-0.00000f, -0.00000f, -0.60039f, 0.79971f)),
        new("LeftToeBase", HumanoidJoint.LeftToes, 24,
            new Vector3(0.14166f, 0.00000f, 0.00000f), new Quaternion(0.00023f, 0.00070f, -0.04126f, 0.99915f)),
        new("RightLeg", HumanoidJoint.RightUpperLeg, 0,
            new Vector3(-0.08304f, 0.02593f, -0.10047f), new Quaternion(-0.00000f, -0.00000f, 0.01095f, 0.99994f)),
        new("RightShin", HumanoidJoint.RightLowerLeg, 26,
            new Vector3(-0.43370f, 0.00000f, 0.00000f), new Quaternion(-0.00000f, -0.00000f, 0.03191f, 0.99949f)),
        new("RightFoot", HumanoidJoint.RightFoot, 27,
            new Vector3(-0.42261f, 0.00000f, 0.00000f), new Quaternion(0.00000f, 0.00000f, -0.60039f, 0.79971f)),
        new("RightToeBase", HumanoidJoint.RightToes, 28,
            new Vector3(-0.14222f, -0.00000f, -0.00000f), new Quaternion(0.00023f, 0.00070f, -0.04126f, 0.99915f)),
    };

    // SOMA-X v0.2.0 T-pose reference (selectable): t_pose_world__v0.2.0 world orientations
    // (Apache-2.0, https://github.com/NVlabs/SOMA-X) with the SOMA-X 30-joint rest offsets,
    // expressed as canonical local transforms, five decimals. Vertical shins (tilt 0.00 deg),
    // hips at y = 1.01282 m. Bone lengths match the producer rows to 0.0084 mm except the two
    // middle-finger end markers (0.17 mm).
    private static readonly JointRow[] SomaXv020Rows =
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

    private static readonly SkeletonDefinition ProducerTposeDefinition;
    private static readonly Skeleton ProducerTposeSkeleton;
    private static readonly SkeletonDefinition SomaXv020Definition;
    private static readonly Skeleton SomaXv020Skeleton;

    static SomaAdapter()
    {
        ProducerTposeDefinition = BuildDefinition(SkeletonName + " (producer T-pose)", ProducerTposeRows, ReferenceHeight);
        ProducerTposeSkeleton = new Skeleton(ProducerTposeDefinition);
        SomaXv020Definition = BuildDefinition(SkeletonName + " (SOMA-X v0.2.0)", SomaXv020Rows, SomaXv020ReferenceHeight);
        SomaXv020Skeleton = new Skeleton(SomaXv020Definition);
    }

    private static SkeletonDefinition BuildDefinition(string name, JointRow[] rows, float height)
    {
        var joints = new JointDefinition[rows.Length];
        for (var i = 0; i < rows.Length; i++)
        {
            joints[i] = new JointDefinition(rows[i].Semantic, rows[i].Parent, rows[i].RestPosition, rows[i].RestRotation);
        }

        return new SkeletonDefinition(name, joints, 0, height);
    }

    /// <summary>The default SOMA 30-joint skeleton definition (producer T-pose).</summary>
    public static SkeletonDefinition Definition => ProducerTposeDefinition;

    /// <summary>The default SOMA 30-joint skeleton (producer T-pose).</summary>
    public static Skeleton Skeleton => ProducerTposeSkeleton;

    /// <summary>The SOMA 30-joint skeleton definition for <paramref name="restReference"/>.</summary>
    public static SkeletonDefinition GetDefinition(SomaRestReference restReference) => restReference switch
    {
        SomaRestReference.ProducerTpose => ProducerTposeDefinition,
        SomaRestReference.SomaXv020 => SomaXv020Definition,
        _ => throw new ArgumentOutOfRangeException(nameof(restReference), restReference, "Unknown SOMA rest reference."),
    };

    /// <summary>The SOMA 30-joint skeleton for <paramref name="restReference"/>.</summary>
    public static Skeleton GetSkeleton(SomaRestReference restReference) => restReference switch
    {
        SomaRestReference.ProducerTpose => ProducerTposeSkeleton,
        SomaRestReference.SomaXv020 => SomaXv020Skeleton,
        _ => throw new ArgumentOutOfRangeException(nameof(restReference), restReference, "Unknown SOMA rest reference."),
    };

    /// <summary>The SOMA joint names in model order.</summary>
    public static IReadOnlyList<string> JointNames => HumanoidMapping.SomaJointNames;

    /// <summary>The four SOMA foot-contact joints (output columns 0..3): LeftFoot, LeftToeBase, RightFoot, RightToeBase.</summary>
    public static IReadOnlyList<int> ContactJointIndices { get; } = new[] { 24, 25, 28, 29 };

    /// <summary>
    /// Encodes a canonical pose on the default SOMA skeleton as a <see cref="SomaPose"/> using the
    /// default rotation convention (absolute global rotations).
    /// </summary>
    public static SomaPose Encode(Pose somaPose) => Encode(somaPose, DefaultRotationConvention, DefaultRestReference);

    /// <summary>
    /// Encodes a canonical pose on the SOMA skeleton of <paramref name="restReference"/> as a
    /// <see cref="SomaPose"/> using the default rotation convention (absolute global rotations).
    /// </summary>
    public static SomaPose Encode(Pose somaPose, SomaRestReference restReference)
        => Encode(somaPose, DefaultRotationConvention, restReference);

    /// <summary>
    /// Encodes a canonical pose on the SOMA skeleton of <paramref name="restReference"/> as a
    /// <see cref="SomaPose"/>: model-space joint positions from forward kinematics, and the 30
    /// global rotations written as absolute orientations <c>W_m</c>
    /// (<see cref="SomaRotationConvention.Absolute"/>) or as T-pose-relative deltas
    /// <c>Delta = W_m O^T</c> (<see cref="SomaRotationConvention.TposeRelative"/>).
    /// </summary>
    public static SomaPose Encode(Pose somaPose, SomaRotationConvention convention, SomaRestReference restReference = DefaultRestReference)
    {
        Guard.NotNull(somaPose);
        var skeleton = GetSkeleton(restReference);
        var world = skeleton.ForwardKinematics(somaPose, out var positions);
        if (convention == SomaRotationConvention.TposeRelative)
        {
            for (var j = 0; j < SomaPose.JointCount; j++)
            {
                world[j] = QuaternionMath.Multiply(world[j], QuaternionMath.Conjugate(skeleton.RestWorldRotation(j)));
            }
        }
        else if (convention != SomaRotationConvention.Absolute)
        {
            throw new ArgumentOutOfRangeException(nameof(convention), convention, "Unknown SOMA rotation convention.");
        }

        return new SomaPose(positions, world);
    }

    /// <summary>
    /// Decodes a <see cref="SomaPose"/> into a canonical pose on the default SOMA skeleton
    /// (producer T-pose) using the default rotation convention (absolute global rotations).
    /// </summary>
    public static Pose Decode(SomaPose somaPose) => Decode(somaPose, DefaultRotationConvention, DefaultRestReference, out _);

    /// <summary>
    /// Decodes a <see cref="SomaPose"/> into a canonical pose on the SOMA skeleton of
    /// <paramref name="restReference"/>.
    /// </summary>
    public static Pose Decode(SomaPose somaPose, SomaRotationConvention convention, SomaRestReference restReference = DefaultRestReference)
        => Decode(somaPose, convention, restReference, out _);

    /// <summary>
    /// Decodes a <see cref="SomaPose"/> into a canonical pose on the SOMA skeleton of
    /// <paramref name="restReference"/>: local rotations from the global orientations and the
    /// hips position as the root translation; joint positions are recomputed by forward
    /// kinematics on the rest offsets. <paramref name="convention"/> interprets the input global
    /// rotations as absolute <c>W_m</c> or as T-pose-relative <c>Delta = W_m O^T</c>; under
    /// <see cref="SomaRotationConvention.TposeRelative"/> all-identity input returns the rest /
    /// T-pose. A non-finite input is reported as an error diagnostic and returns the rest pose.
    /// </summary>
    public static Pose Decode(
        SomaPose somaPose,
        SomaRotationConvention convention,
        SomaRestReference restReference,
        out IReadOnlyList<Diagnostic> diagnostics)
    {
        Guard.NotNull(somaPose);
        var skeleton = GetSkeleton(restReference);
        var list = new List<Diagnostic>();
        if (!IsFinite(somaPose))
        {
            list.Add(new Diagnostic(
                DiagnosticCodes.SomaNonFinitePose,
                DiagnosticSeverity.Error,
                "The SOMA pose contains a non-finite rotation or root position; the rest pose is returned."));
            diagnostics = list;
            var rest = skeleton.RestPose();
            return rest.WithJointPositions(skeleton.JointPositions(rest));
        }

        if (convention != SomaRotationConvention.Absolute && convention != SomaRotationConvention.TposeRelative)
        {
            throw new ArgumentOutOfRangeException(nameof(convention), convention, "Unknown SOMA rotation convention.");
        }

        if (convention == SomaRotationConvention.Absolute && AllNearIdentity(somaPose.GlobalRotations))
        {
            list.Add(new Diagnostic(
                DiagnosticCodes.TposeConventionSuspected,
                DiagnosticSeverity.Warning,
                $"All 30 SOMA global rotations are the identity, which is the T-pose-relative convention (rest = identity matrices) rather than the absolute joint-frame convention of rest reference {restReference}; use SomaRotationConvention.TposeRelative for T-pose-relative input (for example a Kimodo NPZ)."));
        }

        var world = new Quaternion[SomaPose.JointCount];
        for (var j = 0; j < SomaPose.JointCount; j++)
        {
            world[j] = convention == SomaRotationConvention.Absolute
                ? somaPose.GlobalRotations[j]
                : QuaternionMath.Multiply(somaPose.GlobalRotations[j], skeleton.RestWorldRotation(j));
        }

        var local = skeleton.LocalFromWorld(world, somaPose.Positions[skeleton.RootIndex]);
        diagnostics = list;
        return local.WithJointPositions(skeleton.JointPositions(local));
    }

    private static bool IsFinite(SomaPose pose)
    {
        for (var j = 0; j < SomaPose.JointCount; j++)
        {
            var q = pose.GlobalRotations[j];
            if (!float.IsFinite(q.X) || !float.IsFinite(q.Y) || !float.IsFinite(q.Z) || !float.IsFinite(q.W))
            {
                return false;
            }
        }

        var root = pose.Positions[0];
        return float.IsFinite(root.X) && float.IsFinite(root.Y) && float.IsFinite(root.Z);
    }

    private static bool AllNearIdentity(Quaternion[] rotations)
    {
        for (var j = 0; j < rotations.Length; j++)
        {
            // angle from the identity <= 1e-3 degrees (|w| = cos(angle / 2) ~= 1 - 1.5e-10).
            var q = QuaternionMath.Normalize(rotations[j]);
            if (MathF.Abs(q.W) < 1f - 1e-8f)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The 180 rotation values (30 joints times 6) of a <see cref="SomaPose"/>.</summary>
    public static float[] ToRotation6D(SomaPose pose)
    {
        Guard.NotNull(pose);
        var values = new float[SomaPose.JointCount * Rotation6D.Size];
        for (var j = 0; j < SomaPose.JointCount; j++)
        {
            Rotation6D.FromQuaternion(pose.GlobalRotations[j], values.AsSpan(j * Rotation6D.Size, Rotation6D.Size));
        }

        return values;
    }

    /// <summary>
    /// Builds a <see cref="SomaPose"/> from the 180 rotation values and 30 joint positions,
    /// orthonormalizing each 6D rotation. The rotations are stored as given; 
    /// <see cref="Decode(SomaPose,SomaRotationConvention,SomaRestReference)"/> interprets them
    /// through the chosen rotation convention. A degenerate 6D input (zero-length first column,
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
    /// This is the model-space encoding; use <see cref="EncodeFrame(Pose, SomaAlignment, Pose?)"/>
    /// to encode a sequence in the aligned frame the MotionBricks model expects.
    /// </summary>
    public static SomaFeatureFrame EncodeFrame(Pose somaPose, Pose? nextPose = null)
    {
        Guard.NotNull(somaPose);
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
    /// Encodes one SOMA feature frame after applying <paramref name="alignment"/> to both poses:
    /// the aligned frame has the reference pose's ground position removed and its heading turned
    /// to +X (MATH sections 3.3 and 9.2). This is the frame the MotionBricks model expects —
    /// the last context pose at the origin, facing +X — and its predicted frames are mapped back
    /// with <see cref="SomaAlignment.Undo"/>.
    /// </summary>
    public static SomaFeatureFrame EncodeFrame(Pose somaPose, SomaAlignment alignment, Pose? nextPose = null)
    {
        Guard.NotNull(somaPose);
        Guard.NotNull(alignment);
        return EncodeFrame(alignment.Apply(somaPose), nextPose is null ? null : alignment.Apply(nextPose));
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
        => DecodeLocalPoses(localPoses, hipsPosition, out diagnostics, DefaultRestReference);

    /// <summary>
    /// Decodes the rotation block of a SOMA feature frame on the SOMA skeleton of
    /// <paramref name="restReference"/> (the 30 6D values are absolute model-space rotations).
    /// </summary>
    public static SomaPose DecodeLocalPoses(
        ReadOnlySpan<float> localPoses,
        Vector3 hipsPosition,
        out IReadOnlyList<Diagnostic> diagnostics,
        SomaRestReference restReference)
    {
        if (localPoses.Length != SomaFeatureFrame.LocalPosesLength)
        {
            throw new ArgumentException(
                $"Expected {SomaFeatureFrame.LocalPosesLength} local pose values, got {localPoses.Length}.",
                nameof(localPoses));
        }

        var skeleton = GetSkeleton(restReference);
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

        var local = skeleton.LocalFromWorld(rotations, hipsPosition);
        var positions = skeleton.JointPositions(local);
        diagnostics = list;
        return new SomaPose(positions, rotations);
    }

    private static float WrapRadians(float angle) => MathF.Atan2(MathF.Sin(angle), MathF.Cos(angle));
}
