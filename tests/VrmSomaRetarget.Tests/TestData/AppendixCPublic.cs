namespace VrmSomaRetarget.Tests;

/// <summary>
/// Appendix C of docs/MATH-EVIDENCE.md: the worked pose numbers (T4) on the public VRM 1.0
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
            new Quaternion(0.69611f, 0.12427f, -0.12427f, 0.69610f),
            new[] { 0.93823f, 0.00001f, -0.34602f, 0.34602f, -0.00001f, 0.93823f },
            new Vector3(0.01608f, 1.42916f, 0.04215f)),
        (11,
            new Quaternion(0.00000f, 0.00000f, -0.38268f, 0.92388f),
            new Quaternion(0.65330f, -0.27057f, -0.27062f, 0.65326f),
            new[] { 0.70711f, -0.70711f, -0.00009f, 0.00005f, -0.00007f, 1.00000f },
            new Vector3(0.16528f, 1.42916f, -0.01287f)),
        (12,
            new Quaternion(-0.27060f, -0.65328f, -0.27060f, 0.65328f),
            new Quaternion(0.27057f, -0.65329f, 0.27063f, 0.65327f),
            new[] { -0.00006f, 0.00007f, 1.00000f, -0.70712f, 0.70710f, -0.00009f },
            new Vector3(0.36849f, 1.22595f, -0.01290f)),
        (13,
            new Quaternion(-0.27060f, -0.65328f, -0.27060f, 0.65328f),
            new Quaternion(0.32490f, -0.62802f, 0.32497f, 0.62803f),
            new[] { -0.00004f, 0.00010f, 1.00000f, -0.81626f, 0.57768f, -0.00009f },
            new Vector3(0.36848f, 1.22596f, 0.25804f)),
        (14,
            new Quaternion(-0.27060f, -0.65328f, -0.27060f, 0.65328f),
            new Quaternion(0.65329f, -0.27060f, 0.65328f, 0.27060f),
            new[] { 0.00001f, -0.00000f, 1.00000f, -0.70710f, -0.70711f, 0.00001f },
            new Vector3(0.31153f, 1.23737f, 0.38073f)),
    };
}
