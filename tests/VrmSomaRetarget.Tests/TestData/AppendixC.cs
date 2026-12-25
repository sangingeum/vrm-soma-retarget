namespace VrmSomaRetarget.Tests;

/// <summary>
/// Appendix C of docs/MATH-EVIDENCE.md: the worked pose numbers (T4). Input on humanis-default:
/// N(leftUpperArm) = Rz(-45 deg), N(leftLowerArm) = Ry(-90 deg), identity elsewhere, root at rest.
/// </summary>
internal static class AppendixC
{
    public static readonly Quaternion DeltaUpperArm = new(0.00000f, 0.00000f, -0.38268f, 0.92388f);
    public static readonly Quaternion DeltaForearm = new(-0.27060f, -0.65328f, -0.27060f, 0.65328f);

    public static readonly (HumanoidJoint Joint, Quaternion Delta, Quaternion World, Vector3 Position)[] Vrm =
    {
        (HumanoidJoint.LeftUpperArm, DeltaUpperArm,
            new Quaternion(0.67351f, 0.26389f, 0.64497f, -0.24649f), new Vector3(0.11124f, 1.31608f, -0.00492f)),
        (HumanoidJoint.LeftLowerArm, DeltaForearm,
            new Quaternion(0.24391f, 0.66282f, 0.64202f, 0.29831f), new Vector3(0.26227f, 1.15031f, -0.00304f)),
        (HumanoidJoint.LeftHand, DeltaForearm,
            new Quaternion(0.25026f, 0.68894f, 0.63580f, 0.24185f), new Vector3(0.24934f, 1.16257f, 0.21267f)),
    };

    public static readonly (int SomaIndex, Quaternion Delta, Quaternion World, float[] Rotation6D, Vector3 Position)[] Soma =
    {
        (10, Quaternion.Identity,
            new Quaternion(0.69611f, 0.12427f, -0.12427f, 0.69610f),
            new[] { 0.93823f, 0.00001f, -0.34602f, 0.34602f, -0.00001f, 0.93823f },
            new Vector3(0.01608f, 1.42916f, 0.04215f)),
        (11, DeltaUpperArm,
            new Quaternion(0.65330f, -0.27057f, -0.27062f, 0.65326f),
            new[] { 0.70711f, -0.70711f, -0.00009f, 0.00005f, -0.00007f, 1.00000f },
            new Vector3(0.16528f, 1.42916f, -0.01287f)),
        (12, DeltaForearm,
            new Quaternion(0.27057f, -0.65329f, 0.27063f, 0.65327f),
            new[] { -0.00006f, 0.00007f, 1.00000f, -0.70712f, 0.70710f, -0.00009f },
            new Vector3(0.36849f, 1.22595f, -0.01290f)),
        (13, DeltaForearm,
            new Quaternion(0.32490f, -0.62802f, 0.32497f, 0.62803f),
            new[] { -0.00004f, 0.00010f, 1.00000f, -0.81627f, 0.57768f, -0.00009f },
            new Vector3(0.36848f, 1.22596f, 0.25804f)),
        (14, DeltaForearm,
            new Quaternion(0.65329f, -0.27060f, 0.65328f, 0.27060f),
            new[] { 0.00001f, -0.00000f, 1.00000f, -0.70710f, -0.70711f, 0.00001f },
            new Vector3(0.31153f, 1.23737f, 0.38073f)),
    };
}
