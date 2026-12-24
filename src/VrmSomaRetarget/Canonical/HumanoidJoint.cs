namespace VrmSomaRetarget.Canonical;

/// <summary>
/// The union of the VRM 1.0 humanoid bone vocabulary and the SOMA 30-joint semantics.
/// </summary>
/// <remarks>
/// The enum is the shared vocabulary of the canonical humanoid model: every joint of a rig
/// that can be described in the canonical model carries one of these semantics. The first 55
/// values are the VRM 1.0 humanoid bones (25 body bones and 30 finger bones); the last six are
/// SOMA semantics that have no VRM 1.0 bone of their own (the two neck joints and the four
/// finger end markers).
/// </remarks>
public enum HumanoidJoint
{
    Hips,
    Spine,
    Chest,
    UpperChest,
    Neck,
    Head,
    Jaw,
    LeftEye,
    RightEye,

    LeftShoulder,
    LeftUpperArm,
    LeftLowerArm,
    LeftHand,
    RightShoulder,
    RightUpperArm,
    RightLowerArm,
    RightHand,

    LeftUpperLeg,
    LeftLowerLeg,
    LeftFoot,
    LeftToes,
    RightUpperLeg,
    RightLowerLeg,
    RightFoot,
    RightToes,

    // Fingers (VRM 1.0 vocabulary; SOMA has end markers only).
    LeftThumbMetacarpal,
    LeftThumbProximal,
    LeftThumbDistal,
    LeftIndexProximal,
    LeftIndexIntermediate,
    LeftIndexDistal,
    LeftMiddleProximal,
    LeftMiddleIntermediate,
    LeftMiddleDistal,
    LeftRingProximal,
    LeftRingIntermediate,
    LeftRingDistal,
    LeftLittleProximal,
    LeftLittleIntermediate,
    LeftLittleDistal,
    RightThumbMetacarpal,
    RightThumbProximal,
    RightThumbDistal,
    RightIndexProximal,
    RightIndexIntermediate,
    RightIndexDistal,
    RightMiddleProximal,
    RightMiddleIntermediate,
    RightMiddleDistal,
    RightRingProximal,
    RightRingIntermediate,
    RightRingDistal,
    RightLittleProximal,
    RightLittleIntermediate,
    RightLittleDistal,

    // SOMA-only semantics that have no VRM 1.0 bone.
    Neck1,
    Neck2,
    LeftHandThumbEnd,
    LeftHandMiddleEnd,
    RightHandThumbEnd,
    RightHandMiddleEnd,
}
