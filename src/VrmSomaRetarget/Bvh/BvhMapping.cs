using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Mapping;
using VrmSomaRetarget.Mixamo;

namespace VrmSomaRetarget.Bvh;

/// <summary>
/// Maps BVH joint names from standard humanoid conventions (Mixamo <c>mixamorig:*</c>, VRM 1.0,
/// CMU / MotionBuilder aliases, and SOMA / Kimodo <c>somaskel77</c>) to canonical
/// <see cref="HumanoidJoint"/> semantics.
/// </summary>
public static class BvhMapping
{
    private static readonly Dictionary<string, HumanoidJoint> StandardAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        // Common CMU / MotionBuilder / Poser / generic BVH aliases beyond Mixamo & VRM 1.0
        ["pelvis"] = HumanoidJoint.Hips,
        ["hip"] = HumanoidJoint.Hips,
        ["root_hips"] = HumanoidJoint.Hips,
        ["abdomen"] = HumanoidJoint.Spine,
        ["lowerback"] = HumanoidJoint.Spine,
        ["waist"] = HumanoidJoint.Spine,
        ["torso"] = HumanoidJoint.Chest,
        ["thorax"] = HumanoidJoint.Chest,
        ["upperback"] = HumanoidJoint.UpperChest,
        ["chest2"] = HumanoidJoint.UpperChest,
        ["lCollar"] = HumanoidJoint.LeftShoulder,
        ["rCollar"] = HumanoidJoint.RightShoulder,
        ["lShldr"] = HumanoidJoint.LeftUpperArm,
        ["rShldr"] = HumanoidJoint.RightUpperArm,
        ["lForeArm"] = HumanoidJoint.LeftLowerArm,
        ["rForeArm"] = HumanoidJoint.RightLowerArm,
        ["lHand"] = HumanoidJoint.LeftHand,
        ["rHand"] = HumanoidJoint.RightHand,
        ["lThigh"] = HumanoidJoint.LeftUpperLeg,
        ["rThigh"] = HumanoidJoint.RightUpperLeg,
        ["lShin"] = HumanoidJoint.LeftLowerLeg,
        ["rShin"] = HumanoidJoint.RightLowerLeg,
        ["lFoot"] = HumanoidJoint.LeftFoot,
        ["rFoot"] = HumanoidJoint.RightFoot,
        ["lToe"] = HumanoidJoint.LeftToes,
        ["rToe"] = HumanoidJoint.RightToes,
        ["LeftHip"] = HumanoidJoint.LeftUpperLeg,
        ["RightHip"] = HumanoidJoint.RightUpperLeg,
        ["LeftThigh"] = HumanoidJoint.LeftUpperLeg,
        ["RightThigh"] = HumanoidJoint.RightUpperLeg,
        ["LeftKnee"] = HumanoidJoint.LeftLowerLeg,
        ["RightKnee"] = HumanoidJoint.RightLowerLeg,
        ["LeftShin"] = HumanoidJoint.LeftLowerLeg,
        ["RightShin"] = HumanoidJoint.RightLowerLeg,
        ["LeftAnkle"] = HumanoidJoint.LeftFoot,
        ["RightAnkle"] = HumanoidJoint.RightFoot,
        ["LeftToe"] = HumanoidJoint.LeftToes,
        ["RightToe"] = HumanoidJoint.RightToes,
        ["LeftElbow"] = HumanoidJoint.LeftLowerArm,
        ["RightElbow"] = HumanoidJoint.RightLowerArm,
        ["LeftWrist"] = HumanoidJoint.LeftHand,
        ["RightWrist"] = HumanoidJoint.RightHand,
        ["LeftClavicle"] = HumanoidJoint.LeftShoulder,
        ["RightClavicle"] = HumanoidJoint.RightShoulder,
    };

    private static readonly Dictionary<string, HumanoidJoint> SomaJointMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Hips"] = HumanoidJoint.Hips,
        ["Spine1"] = HumanoidJoint.Spine,
        ["Spine2"] = HumanoidJoint.Chest,
        ["Chest"] = HumanoidJoint.UpperChest,
        ["Neck1"] = HumanoidJoint.Neck,
        ["Neck2"] = HumanoidJoint.Neck2,
        ["Head"] = HumanoidJoint.Head,
        ["Jaw"] = HumanoidJoint.Jaw,
        ["LeftEye"] = HumanoidJoint.LeftEye,
        ["RightEye"] = HumanoidJoint.RightEye,

        ["LeftShoulder"] = HumanoidJoint.LeftShoulder,
        ["LeftArm"] = HumanoidJoint.LeftUpperArm,
        ["LeftForeArm"] = HumanoidJoint.LeftLowerArm,
        ["LeftHand"] = HumanoidJoint.LeftHand,
        ["RightShoulder"] = HumanoidJoint.RightShoulder,
        ["RightArm"] = HumanoidJoint.RightUpperArm,
        ["RightForeArm"] = HumanoidJoint.RightLowerArm,
        ["RightHand"] = HumanoidJoint.RightHand,

        ["LeftLeg"] = HumanoidJoint.LeftUpperLeg,
        ["LeftShin"] = HumanoidJoint.LeftLowerLeg,
        ["LeftFoot"] = HumanoidJoint.LeftFoot,
        ["LeftToeBase"] = HumanoidJoint.LeftToes,
        ["RightLeg"] = HumanoidJoint.RightUpperLeg,
        ["RightShin"] = HumanoidJoint.RightLowerLeg,
        ["RightFoot"] = HumanoidJoint.RightFoot,
        ["RightToeBase"] = HumanoidJoint.RightToes,

        // Kimodo somaskel77 finger naming (1 = metacarpal for non-thumb fingers, 2/3/4 = proximal/intermediate/distal)
        ["LeftHandThumb1"] = HumanoidJoint.LeftThumbMetacarpal,
        ["LeftHandThumb2"] = HumanoidJoint.LeftThumbProximal,
        ["LeftHandThumb3"] = HumanoidJoint.LeftThumbDistal,
        ["LeftHandIndex2"] = HumanoidJoint.LeftIndexProximal,
        ["LeftHandIndex3"] = HumanoidJoint.LeftIndexIntermediate,
        ["LeftHandIndex4"] = HumanoidJoint.LeftIndexDistal,
        ["LeftHandMiddle2"] = HumanoidJoint.LeftMiddleProximal,
        ["LeftHandMiddle3"] = HumanoidJoint.LeftMiddleIntermediate,
        ["LeftHandMiddle4"] = HumanoidJoint.LeftMiddleDistal,
        ["LeftHandRing2"] = HumanoidJoint.LeftRingProximal,
        ["LeftHandRing3"] = HumanoidJoint.LeftRingIntermediate,
        ["LeftHandRing4"] = HumanoidJoint.LeftRingDistal,
        ["LeftHandPinky2"] = HumanoidJoint.LeftLittleProximal,
        ["LeftHandPinky3"] = HumanoidJoint.LeftLittleIntermediate,
        ["LeftHandPinky4"] = HumanoidJoint.LeftLittleDistal,

        ["RightHandThumb1"] = HumanoidJoint.RightThumbMetacarpal,
        ["RightHandThumb2"] = HumanoidJoint.RightThumbProximal,
        ["RightHandThumb3"] = HumanoidJoint.RightThumbDistal,
        ["RightHandIndex2"] = HumanoidJoint.RightIndexProximal,
        ["RightHandIndex3"] = HumanoidJoint.RightIndexIntermediate,
        ["RightHandIndex4"] = HumanoidJoint.RightIndexDistal,
        ["RightHandMiddle2"] = HumanoidJoint.RightMiddleProximal,
        ["RightHandMiddle3"] = HumanoidJoint.RightMiddleIntermediate,
        ["RightHandMiddle4"] = HumanoidJoint.RightMiddleDistal,
        ["RightHandRing2"] = HumanoidJoint.RightRingProximal,
        ["RightHandRing3"] = HumanoidJoint.RightRingIntermediate,
        ["RightHandRing4"] = HumanoidJoint.RightRingDistal,
        ["RightHandPinky2"] = HumanoidJoint.RightLittleProximal,
        ["RightHandPinky3"] = HumanoidJoint.RightLittleIntermediate,
        ["RightHandPinky4"] = HumanoidJoint.RightLittleDistal,
    };

    private static readonly HashSet<string> EndJointNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "HeadEnd",
        "HeadTop_End",
        "LeftToeEnd",
        "RightToeEnd",
        "LeftToe_End",
        "RightToe_End",
        "LeftHandThumbEnd",
        "LeftHandIndexEnd",
        "LeftHandMiddleEnd",
        "LeftHandRingEnd",
        "LeftHandPinkyEnd",
        "RightHandThumbEnd",
        "RightHandIndexEnd",
        "RightHandMiddleEnd",
        "RightHandRingEnd",
        "RightHandPinkyEnd",
    };

    /// <summary>
    /// Detects whether <paramref name="joints"/> follows SOMA / Kimodo (<c>LeftShin</c>/<c>Neck1</c>)
    /// or standard humanoid BVH naming (Mixamo / VRM / CMU).
    /// </summary>
    public static BvhNamingConvention DetectConvention(IReadOnlyList<BvhJoint> joints)
    {
        Guard.NotNull(joints);

        var hasSomaShin = false;
        var hasSomaNeck = false;
        var hasUpLeg = false;
        for (var i = 0; i < joints.Count; i++)
        {
            if (joints[i].IsEndSite)
            {
                continue;
            }

            var bare = MixamoMapping.NormalizeBoneName(joints[i].Name);
            if (bare.Equals("LeftShin", StringComparison.OrdinalIgnoreCase)
                || bare.Equals("RightShin", StringComparison.OrdinalIgnoreCase))
            {
                hasSomaShin = true;
            }
            else if (bare.Equals("Neck1", StringComparison.OrdinalIgnoreCase)
                || bare.Equals("Neck2", StringComparison.OrdinalIgnoreCase))
            {
                hasSomaNeck = true;
            }
            else if (bare.Equals("LeftUpLeg", StringComparison.OrdinalIgnoreCase)
                || bare.Equals("RightUpLeg", StringComparison.OrdinalIgnoreCase)
                || bare.Equals("LeftUpperLeg", StringComparison.OrdinalIgnoreCase))
            {
                hasUpLeg = true;
            }
        }

        return (hasSomaShin || hasSomaNeck) && !hasUpLeg
            ? BvhNamingConvention.Soma
            : BvhNamingConvention.Standard;
    }

    /// <summary>
    /// Resolves a BVH joint name to a canonical <see cref="HumanoidJoint"/> under
    /// <paramref name="convention"/> (<see cref="BvhNamingConvention.Auto"/> falls back to
    /// <see cref="BvhNamingConvention.Standard"/>).
    /// </summary>
    public static bool TryParseBoneName(string name, BvhNamingConvention convention, out HumanoidJoint semantic)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            semantic = default;
            return false;
        }

        var bare = MixamoMapping.NormalizeBoneName(name);
        if (bare.Length == 0)
        {
            semantic = default;
            return false;
        }

        if (convention == BvhNamingConvention.Soma)
        {
            return SomaJointMap.TryGetValue(bare, out semantic);
        }

        if (MixamoMapping.TryParseBoneName(name, out semantic))
        {
            return true;
        }

        if (HumanoidMapping.TryParseVrmBoneName(bare, out semantic))
        {
            return true;
        }

        if (StandardAliases.TryGetValue(bare, out semantic))
        {
            return true;
        }

        semantic = default;
        return false;
    }

    /// <summary>Returns <c>true</c> for conventional BVH leaf end-marker joints (e.g. <c>HeadEnd</c>, <c>LeftToeEnd</c>, <c>*ThumbEnd</c>, or Mixamo <c>*4</c> markers under Standard convention).</summary>
    public static bool IsIgnoredEndJoint(string name, BvhNamingConvention convention = BvhNamingConvention.Standard)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        var bare = MixamoMapping.NormalizeBoneName(name);
        if (EndJointNames.Contains(bare))
        {
            return true;
        }

        return convention != BvhNamingConvention.Soma && MixamoMapping.IsEndMarkerBone(name);
    }
}
