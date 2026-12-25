namespace VrmSomaRetarget.Tests;

/// <summary>
/// Frame 0 of a real Kimodo SOMA NPZ (the public demo example
/// <c>kimodo/assets/demo/examples/kimodo-soma-rp/01_single_text_prompt/motion.npz</c>, Apache-2.0,
/// branch main commit e1c219c): <c>global_rot_mats[0]</c> as quaternions and
/// <c>posed_joints[0]</c>, five or six decimals. The NPZ stores T-pose-relative rotations
/// (rest = identity), so decoding this frame with <see cref="SomaRotationConvention.TposeRelative"/>
/// on the producer T-pose reproduces the NPZ's own posed joints.
/// </summary>
internal static class KimodoSample
{
    public static readonly Quaternion[] GlobalRotations =
    {
        new(0.037586f, -0.000842f, -0.005757f, 0.999276f), // Hips
        new(0.013695f, -0.001179f, -0.001154f, 0.999905f), // Spine1
        new(-0.035682f, -0.002107f, -0.002710f, 0.999357f), // Spine2
        new(0.049330f, -0.016291f, -0.001874f, 0.998648f), // Chest
        new(0.051450f, 0.008290f, -0.001021f, 0.998641f), // Neck1
        new(0.019907f, 0.017667f, -0.002547f, 0.999642f), // Neck2
        new(-0.023508f, 0.008315f, 0.023864f, 0.999404f), // Head
        new(-0.023532f, 0.009132f, 0.023740f, 0.999399f), // Jaw
        new(-0.114871f, -0.026110f, 0.028938f, 0.992616f), // LeftEye
        new(-0.116498f, 0.039962f, 0.019973f, 0.992186f), // RightEye
        new(0.137768f, -0.082107f, -0.147711f, 0.975941f), // LeftShoulder
        new(0.366124f, -0.322335f, -0.464660f, 0.739016f), // LeftArm
        new(0.237125f, -0.497025f, -0.542356f, 0.634498f), // LeftForeArm
        new(0.095676f, -0.459127f, -0.574476f, 0.670839f), // LeftHand
        new(0.292263f, -0.377876f, -0.609189f, 0.632993f), // LeftHandThumbEnd
        new(0.326087f, -0.335289f, -0.828160f, 0.308868f), // LeftHandMiddleEnd
        new(0.132859f, 0.081767f, 0.106222f, 0.982028f), // RightShoulder
        new(0.254604f, 0.148968f, 0.567223f, 0.768923f), // RightArm
        new(0.119324f, 0.318300f, 0.612152f, 0.713945f), // RightForeArm
        new(0.012198f, 0.241909f, 0.610201f, 0.754311f), // RightHand
        new(0.172684f, 0.148687f, 0.689374f, 0.687631f), // RightHandThumbEnd
        new(0.096228f, 0.163373f, 0.882979f, 0.429415f), // RightHandMiddleEnd
        new(0.023687f, 0.027016f, 0.029995f, 0.998904f), // LeftLeg
        new(0.112847f, 0.027486f, 0.027707f, 0.992846f), // LeftShin
        new(-0.000043f, 0.064116f, 0.012610f, 0.997863f), // LeftFoot
        new(0.002796f, 0.047856f, 0.027022f, 0.998485f), // LeftToeBase
        new(0.042394f, -0.019166f, -0.037767f, 0.998203f), // RightLeg
        new(0.091226f, -0.019115f, -0.037066f, 0.994957f), // RightShin
        new(-0.002598f, -0.070366f, 0.002703f, 0.997514f), // RightFoot
        new(-0.004347f, -0.061583f, -0.009944f, 0.998043f), // RightToeBase
    };

    public static readonly Vector3[] Positions =
    {
        new(0.00000f, 1.00074f, 0.05633f), // Hips
        new(0.00044f, 1.05067f, 0.05956f), // Spine1
        new(0.00060f, 1.12191f, 0.06121f), // Spine2
        new(0.00105f, 1.19663f, 0.04769f), // Chest
        new(-0.00002f, 1.45902f, 0.06806f), // Neck1
        new(0.00058f, 1.53334f, 0.09889f), // Neck2
        new(0.00162f, 1.59380f, 0.12083f), // Head
        new(0.00190f, 1.60001f, 0.15152f), // Jaw
        new(0.03224f, 1.65259f, 0.19353f), // LeftEye
        new(-0.03197f, 1.64935f, 0.19439f), // RightEye
        new(0.01608f, 1.42275f, 0.12198f), // LeftShoulder
        new(0.16782f, 1.38982f, 0.08762f), // LeftArm
        new(0.27141f, 1.12462f, 0.12675f), // LeftForeArm
        new(0.24907f, 0.87428f, 0.22796f), // LeftHand
        new(0.18198f, 0.77788f, 0.29599f), // LeftHandThumbEnd
        new(0.23166f, 0.70990f, 0.32193f), // LeftHandMiddleEnd
        new(-0.01395f, 1.42224f, 0.12195f), // RightShoulder
        new(-0.16939f, 1.40111f, 0.08910f), // RightArm
        new(-0.25910f, 1.12865f, 0.07191f), // RightForeArm
        new(-0.27209f, 0.87087f, 0.15561f), // RightHand
        new(-0.24142f, 0.76236f, 0.23088f), // RightHandThumbEnd
        new(-0.29567f, 0.69397f, 0.22089f), // RightHandMiddleEnd
        new(0.09941f, 0.91352f, 0.07600f), // LeftLeg
        new(0.12431f, 0.48294f, 0.04684f), // LeftShin
        new(0.14277f, 0.08052f, -0.08214f), // LeftFoot
        new(0.16097f, 0.03016f, 0.04901f), // LeftToeBase
        new(-0.10147f, 0.91722f, 0.07610f), // RightLeg
        new(-0.13313f, 0.48706f, 0.03076f), // RightShin
        new(-0.16116f, 0.08032f, -0.08048f), // RightFoot
        new(-0.17956f, 0.03016f, 0.05133f), // RightToeBase
    };
}
