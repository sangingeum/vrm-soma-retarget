namespace VrmSomaRetarget.Tests;

/// <summary>
/// Appendix A of docs/MATH-EVIDENCE.md, default rest reference: the SOMA 30-joint producer (Kimodo
/// standard) T-pose. Rest offsets from the Apache-2.0 Kimodo asset
/// <c>somaskel77_standard_tpose.bvh</c> (commit e1c219c) and rest world orientations from its
/// companion <c>standard_t_pose_global_offsets_rots.p</c>, five decimals, in SOMA model order.
/// </summary>
internal static class ProducerTpose
{
    public static readonly Vector3[] RestPositions =
    {
        new(0.00000f, 1.00000f, 0.00000f),    // 0 Hips
        new(-0.00014f, 1.05004f, -0.00054f),  // 1 Spine1
        new(-0.00014f, 1.12129f, -0.00083f),  // 2 Spine2
        new(-0.00014f, 1.19679f, -0.00899f),  // 3 Chest
        new(-0.00196f, 1.45990f, -0.01452f),  // 4 Neck1
        new(-0.00196f, 1.53700f, 0.00851f),   // 5 Neck2
        new(-0.00196f, 1.59829f, 0.02805f),   // 6 Head
        new(-0.00193f, 1.60304f, 0.05899f),   // 7 Jaw
        new(0.03010f, 1.65209f, 0.10391f),    // 8 LeftEye
        new(-0.03418f, 1.65191f, 0.10363f),   // 9 RightEye
        new(0.01608f, 1.42916f, 0.04215f),    // 10 LeftShoulder
        new(0.16528f, 1.42916f, -0.01287f),   // 11 LeftArm
        new(0.45267f, 1.42916f, -0.01290f),   // 12 LeftForeArm
        new(0.72361f, 1.42916f, -0.01288f),   // 13 LeftHand
        new(0.84629f, 1.39696f, 0.03546f),    // 14 LeftHandThumbEnd
        new(0.91373f, 1.42604f, -0.01322f),   // 15 LeftHandMiddleEnd
        new(-0.01394f, 1.42859f, 0.04315f),   // 16 RightShoulder
        new(-0.16431f, 1.42859f, -0.01230f),  // 17 RightArm
        new(-0.45168f, 1.42860f, -0.01233f),  // 18 RightForeArm
        new(-0.72302f, 1.42860f, -0.01231f),  // 19 RightHand
        new(-0.84567f, 1.39648f, 0.03573f),   // 20 RightHandThumbEnd
        new(-0.91303f, 1.42553f, -0.01262f),  // 21 RightHandMiddleEnd
        new(0.10043f, 0.91566f, 0.02596f),    // 22 LeftLeg
        new(0.10043f, 0.48344f, 0.01793f),    // 23 LeftShin
        new(0.10043f, 0.06189f, -0.01689f),   // 24 LeftFoot
        new(0.10043f, 0.01129f, 0.11543f),    // 25 LeftToeBase
        new(-0.10047f, 0.91705f, 0.02621f),   // 26 RightLeg
        new(-0.10047f, 0.48342f, 0.01815f),   // 27 RightShin
        new(-0.10047f, 0.06225f, -0.01664f),  // 28 RightFoot
        new(-0.10047f, 0.01145f, 0.11620f),   // 29 RightToeBase
    };

    public static readonly Quaternion[] WorldOrientations =
    {
        new(0.49917f, 0.50083f, 0.49917f, 0.50083f),    // Hips
        new(0.49895f, 0.50104f, 0.49895f, 0.50104f),    // Spine1
        new(0.47238f, 0.52617f, 0.47238f, 0.52617f),    // Spine2
        new(0.49912f, 0.50088f, 0.49912f, 0.50088f),    // Chest
        new(0.56705f, 0.42243f, 0.56705f, 0.42243f),    // Neck1
        new(0.57090f, 0.41722f, 0.57090f, 0.41722f),    // Neck2
        new(0.46972f, 0.52855f, 0.46972f, 0.52855f),    // Head
        new(0.46972f, 0.52855f, 0.46972f, 0.52855f),    // Jaw
        new(0.53335f, 0.49863f, 0.49915f, 0.46664f),    // LeftEye
        new(0.49915f, 0.46665f, 0.53336f, 0.49862f),    // RightEye
        new(0.69611f, 0.12427f, -0.12427f, 0.69610f),   // LeftShoulder
        new(0.70711f, 0.00003f, -0.00003f, 0.70710f),   // LeftArm
        new(0.70711f, -0.00003f, 0.00003f, 0.70710f),   // LeftForeArm
        new(0.76443f, -0.00001f, 0.00005f, 0.64471f),   // LeftHand
        new(1.00000f, 0.00000f, 0.00000f, 0.00000f),    // LeftHandThumbEnd
        new(0.68420f, -0.03857f, -0.05095f, 0.72649f),  // LeftHandMiddleEnd
        new(0.69610f, 0.12427f, 0.12427f, -0.69611f),   // RightShoulder
        new(0.70710f, 0.00003f, 0.00003f, -0.70711f),   // RightArm
        new(0.70710f, -0.00003f, -0.00003f, -0.70711f), // RightForeArm
        new(0.64471f, -0.00005f, -0.00001f, -0.76443f), // RightHand
        new(0.00000f, 0.00000f, 0.00000f, -1.00000f),   // RightHandThumbEnd
        new(0.72650f, 0.05095f, -0.03857f, -0.68419f),  // RightHandMiddleEnd
        new(-0.49533f, 0.50462f, -0.49533f, 0.50462f),  // LeftLeg
        new(-0.47898f, 0.52017f, -0.47898f, 0.52017f),  // LeftShin
        new(-0.69535f, 0.12841f, -0.69535f, 0.12841f),  // LeftFoot
        new(-0.69954f, 0.09954f, -0.70057f, 0.09968f),  // LeftToeBase
        new(0.50462f, 0.49533f, 0.50462f, 0.49533f),    // RightLeg
        new(0.52017f, 0.47898f, 0.52017f, 0.47898f),    // RightShin
        new(0.12841f, 0.69535f, 0.12841f, 0.69535f),    // RightFoot
        new(0.09968f, 0.70057f, 0.09954f, 0.69954f),    // RightToeBase
    };

    /// <summary>The printed <c>rot6d</c> column for the joints asserted by value (column 0 then column 1).</summary>
    public static readonly Dictionary<int, float[]> Rotation6DByJoint = new()
    {
        [0] = new[] { -0.00000f, 0.99999f, -0.00332f, 0.00000f, 0.00332f, 0.99999f },   // Hips
        [1] = new[] { -0.00000f, 0.99999f, -0.00418f, 0.00000f, 0.00418f, 0.99999f },   // Spine1
        [6] = new[] { 0.00000f, 0.99308f, -0.11745f, 0.00000f, 0.11745f, 0.99308f },    // Head
        [11] = new[] { 1.00000f, 0.00000f, -0.00009f, 0.00009f, -0.00001f, 1.00000f },  // LeftArm
        [22] = new[] { -0.00000f, -0.99983f, -0.01858f, 0.00000f, 0.01858f, -0.99983f }, // LeftLeg
        [24] = new[] { -0.00000f, -0.35717f, 0.93404f, 0.00000f, -0.93404f, -0.35717f }, // LeftFoot
    };
}
