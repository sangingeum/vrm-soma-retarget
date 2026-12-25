namespace VrmSomaRetarget.Tests;

/// <summary>
/// Appendix A of docs/MATH-EVIDENCE.md: the SOMA 30-joint rest pose (SOMA-X v0.2.0 T-pose world
/// orientations and the 30-joint BVH offsets), five decimals, in SOMA model order.
/// </summary>
internal static class AppendixA
{
    public static readonly Vector3[] RestPositions =
    {
        new(-0.00005f, 1.01282f, 0.00000f),   // 0 Hips
        new(-0.00018f, 1.06285f, -0.00105f),  // 1 Spine1
        new(-0.00018f, 1.13408f, -0.00261f),  // 2 Spine2
        new(-0.00018f, 1.20977f, -0.00875f),  // 3 Chest
        new(-0.00200f, 1.47289f, -0.01429f),  // 4 Neck1
        new(-0.00200f, 1.54978f, 0.00939f),   // 5 Neck2
        new(-0.00200f, 1.61126f, 0.02831f),   // 6 Head
        new(-0.00197f, 1.61633f, 0.05921f),   // 7 Jaw
        new(0.03006f, 1.66582f, 0.10364f),    // 8 LeftEye
        new(-0.03422f, 1.66563f, 0.10336f),   // 9 RightEye
        new(0.01603f, 1.44214f, 0.04238f),    // 10 LeftShoulder
        new(0.16523f, 1.44214f, -0.01264f),   // 11 LeftArm
        new(0.45263f, 1.44214f, -0.01264f),   // 12 LeftForeArm
        new(0.72357f, 1.44214f, -0.01264f),   // 13 LeftHand
        new(0.84623f, 1.40995f, 0.03572f),    // 14 LeftHandThumbEnd
        new(0.91387f, 1.44198f, -0.01262f),   // 15 LeftHandMiddleEnd
        new(-0.01398f, 1.44158f, 0.04339f),   // 16 RightShoulder
        new(-0.16436f, 1.44158f, -0.01207f),  // 17 RightArm
        new(-0.45172f, 1.44158f, -0.01207f),  // 18 RightForeArm
        new(-0.72306f, 1.44158f, -0.01207f),  // 19 RightHand
        new(-0.84568f, 1.40947f, 0.03600f),   // 20 RightHandThumbEnd
        new(-0.91325f, 1.44147f, -0.01202f),  // 21 RightHandMiddleEnd
        new(0.10039f, 0.92874f, 0.02683f),    // 22 LeftLeg
        new(0.10039f, 0.49645f, 0.02683f),    // 23 LeftShin
        new(0.10039f, 0.07347f, 0.02683f),    // 24 LeftFoot
        new(0.10039f, 0.02287f, 0.15914f),    // 25 LeftToeBase
        new(-0.10052f, 0.93014f, 0.02706f),   // 26 RightLeg
        new(-0.10052f, 0.49644f, 0.02706f),   // 27 RightShin
        new(-0.10052f, 0.07383f, 0.02706f),   // 28 RightFoot
        new(-0.10052f, 0.02304f, 0.15990f),   // 29 RightToeBase
    };

    public static readonly Quaternion[] WorldOrientations =
    {
        new(0.49657f, 0.50340f, 0.49657f, 0.50340f),   // Hips
        new(0.49450f, 0.50544f, 0.49450f, 0.50544f),   // Spine1
        new(0.47936f, 0.51982f, 0.47936f, 0.51982f),   // Spine2
        new(0.49911f, 0.50088f, 0.49911f, 0.50088f),   // Chest
        new(0.56882f, 0.42005f, 0.56882f, 0.42005f),   // Neck1
        new(0.56882f, 0.42005f, 0.56882f, 0.42005f),   // Neck2
        new(0.46708f, 0.53088f, 0.46708f, 0.53088f),   // Head
        new(0.46972f, 0.52855f, 0.46972f, 0.52855f),   // Jaw
        new(0.53335f, 0.49863f, 0.49914f, 0.46665f),   // LeftEye
        new(0.49914f, 0.46665f, 0.53335f, 0.49863f),   // RightEye
        new(0.69610f, 0.12427f, -0.12427f, 0.69610f),  // LeftShoulder
        new(0.70711f, 0.00000f, 0.00000f, 0.70711f),   // LeftArm
        new(0.70711f, 0.00000f, 0.00000f, 0.70711f),   // LeftForeArm
        new(0.76444f, -0.00013f, 0.00029f, 0.64470f),  // LeftHand
        new(1.00000f, 0.00000f, -0.00000f, 0.00000f),  // LeftHandThumbEnd
        new(0.70711f, 0.00000f, -0.00000f, 0.70711f),  // LeftHandMiddleEnd
        new(-0.69610f, -0.12427f, -0.12427f, 0.69610f), // RightShoulder
        new(-0.70711f, -0.00000f, 0.00000f, 0.70711f), // RightArm
        new(-0.70711f, -0.00000f, 0.00000f, 0.70711f), // RightForeArm
        new(-0.64470f, 0.00029f, 0.00013f, 0.76444f),  // RightHand
        new(-0.00000f, 0.00000f, 0.00000f, 1.00000f),  // RightHandThumbEnd
        new(-0.70711f, 0.00000f, -0.00000f, 0.70711f), // RightHandMiddleEnd
        new(-0.50000f, 0.50000f, -0.50000f, 0.50000f), // LeftLeg
        new(-0.50000f, 0.50000f, -0.50000f, 0.50000f), // LeftShin
        new(0.69535f, -0.12841f, 0.69535f, -0.12841f), // LeftFoot
        new(0.69954f, -0.09953f, 0.70057f, -0.09968f), // LeftToeBase
        new(0.50000f, 0.50000f, 0.50000f, 0.50000f),   // RightLeg
        new(0.50000f, 0.50000f, 0.50000f, 0.50000f),   // RightShin
        new(0.12841f, 0.69535f, 0.12841f, 0.69535f),   // RightFoot
        new(0.09968f, 0.70057f, 0.09954f, 0.69954f),   // RightToeBase
    };

    /// <summary>The printed <c>rot6d</c> column for the joints asserted by value (column 0 then column 1).</summary>
    public static readonly Dictionary<int, float[]> Rotation6DByJoint = new()
    {
        [0] = new[] { 0.00000f, 0.99991f, -0.01366f, 0.00000f, 0.01366f, 0.99991f },   // Hips
        [1] = new[] { 0.00000f, 0.99976f, -0.02188f, 0.00000f, 0.02188f, 0.99976f },   // Spine1
        [6] = new[] { 0.00000f, 0.99186f, -0.12733f, 0.00000f, 0.12733f, 0.99186f },   // Head
        [11] = new[] { 1.00000f, 0.00000f, -0.00000f, -0.00000f, -0.00000f, 1.00000f }, // LeftArm
        [22] = new[] { -0.00000f, -1.00000f, 0.00000f, 0.00000f, 0.00000f, -1.00000f }, // LeftLeg
        [24] = new[] { -0.00000f, -0.35715f, 0.93405f, -0.00000f, -0.93405f, -0.35715f }, // LeftFoot
    };
}
