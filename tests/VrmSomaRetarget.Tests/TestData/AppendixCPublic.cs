namespace VrmSomaRetarget.Tests;

/// <summary>
/// Appendix C of docs/MATH.md: the worked pose numbers (T4) on the public VRM 1.0
/// fixture VRM1_Constraint_Twist_Sample.vrm (the humanis-default numbers are in AppendixC): N(leftUpperArm) = Rz(-45 deg),
/// N(leftLowerArm) = Ry(-90 deg), identity elsewhere, root at rest.
/// </summary>
internal static class AppendixCPublic
{
    public static readonly Quaternion DeltaUpperArm = new(0.00000f, 0.00000f, -0.38268f, 0.92388f);
    public static readonly Quaternion DeltaForearm = new(-0.27060f, -0.65328f, -0.27060f, 0.65328f);

    public static readonly (HumanoidJoint Joint, Quaternion Delta, Quaternion World, Vector3 Position)[] Vrm =
    {
        (HumanoidJoint.LeftUpperArm,
            new Quaternion(0.00000f, 0.00000f, -0.38268f, 0.92388f),
            new Quaternion(0.00000f, 0.00000f, -0.38268f, 0.92388f), new Vector3(0.10856f, 1.27423f, -0.02547f)),
        (HumanoidJoint.LeftLowerArm,
            new Quaternion(-0.27060f, -0.65328f, -0.27060f, 0.65328f),
            new Quaternion(-0.26239f, -0.65596f, -0.26287f, 0.65709f), new Vector3(0.26402f, 1.11877f, -0.02547f)),
        (HumanoidJoint.LeftHand,
            new Quaternion(-0.27060f, -0.65328f, -0.27060f, 0.65328f),
            new Quaternion(-0.26239f, -0.65596f, -0.26287f, 0.65709f), new Vector3(0.26428f, 1.11851f, 0.18921f)),
    };

    public static readonly (int SomaIndex, Quaternion Delta, Quaternion World, float[] Rotation6D, Vector3 Position)[] Soma =
    {
        (10,
            new Quaternion(0.00000f, 0.00000f, 0.00000f, 1.00000f),
            new Quaternion(0.69610f, 0.12427f, -0.12427f, 0.69610f),
            new[] { 0.93823f, 0.00000f, -0.34602f, 0.34602f, 0.00000f, 0.93823f },
            new Vector3(0.01603f, 1.44215f, 0.04239f)),
        (11,
            new Quaternion(0.00000f, 0.00000f, -0.38268f, 0.92388f),
            new Quaternion(0.65328f, -0.27059f, -0.27060f, 0.65328f),
            new[] { 0.70711f, -0.70711f, -0.00001f, 0.00000f, -0.00001f, 1.00000f },
            new Vector3(0.16523f, 1.44215f, -0.01264f)),
        (12,
            new Quaternion(-0.27060f, -0.65328f, -0.27060f, 0.65328f),
            new Quaternion(0.27060f, -0.65328f, 0.27060f, 0.65328f),
            new[] { 0.00001f, -0.00001f, 1.00000f, -0.70711f, 0.70710f, 0.00001f },
            new Vector3(0.36844f, 1.23893f, -0.01264f)),
        (13,
            new Quaternion(-0.27060f, -0.65328f, -0.27060f, 0.65328f),
            new Quaternion(0.32472f, -0.62803f, 0.32516f, 0.62802f),
            new[] { -0.00031f, 0.00055f, 1.00000f, -0.81628f, 0.57765f, -0.00057f },
            new Vector3(0.36844f, 1.23893f, 0.25830f)),
        (14,
            new Quaternion(-0.27060f, -0.65328f, -0.27060f, 0.65328f),
            new Quaternion(0.65328f, -0.27060f, 0.65328f, 0.27059f),
            new[] { 0.00000f, -0.00001f, 1.00000f, -0.70710f, -0.70711f, -0.00001f },
            new Vector3(0.31148f, 1.25036f, 0.38097f)),
    };
}
