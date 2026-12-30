using VrmSomaRetarget.Canonical;

namespace VrmSomaRetarget.Mixamo;

/// <summary>
/// Authoritative mapping between standard Mixamo rig bone names (<c>mixamorig:*</c> and common
/// prefix variants) and the canonical <see cref="HumanoidJoint"/> vocabulary.
/// </summary>
public static class MixamoMapping
{
    /// <summary>Standard Mixamo bone name prefix (<c>"mixamorig:"</c>).</summary>
    public const string StandardPrefix = "mixamorig:";

    /// <summary>Total number of canonical humanoid joints mapped by the standard Mixamo rig (22 body + 30 fingers).</summary>
    public const int MappedJointCount = 52;

    private static readonly (string BareName, HumanoidJoint Joint)[] Entries =
    {
        // Body (22)
        ("Hips", HumanoidJoint.Hips),
        ("Spine", HumanoidJoint.Spine),
        ("Spine1", HumanoidJoint.Chest),
        ("Spine2", HumanoidJoint.UpperChest),
        ("Neck", HumanoidJoint.Neck),
        ("Head", HumanoidJoint.Head),

        ("LeftShoulder", HumanoidJoint.LeftShoulder),
        ("LeftArm", HumanoidJoint.LeftUpperArm),
        ("LeftForeArm", HumanoidJoint.LeftLowerArm),
        ("LeftHand", HumanoidJoint.LeftHand),
        ("RightShoulder", HumanoidJoint.RightShoulder),
        ("RightArm", HumanoidJoint.RightUpperArm),
        ("RightForeArm", HumanoidJoint.RightLowerArm),
        ("RightHand", HumanoidJoint.RightHand),

        ("LeftUpLeg", HumanoidJoint.LeftUpperLeg),
        ("LeftLeg", HumanoidJoint.LeftLowerLeg),
        ("LeftFoot", HumanoidJoint.LeftFoot),
        ("LeftToeBase", HumanoidJoint.LeftToes),
        ("RightUpLeg", HumanoidJoint.RightUpperLeg),
        ("RightLeg", HumanoidJoint.RightLowerLeg),
        ("RightFoot", HumanoidJoint.RightFoot),
        ("RightToeBase", HumanoidJoint.RightToes),

        // Left fingers (15)
        ("LeftHandThumb1", HumanoidJoint.LeftThumbMetacarpal),
        ("LeftHandThumb2", HumanoidJoint.LeftThumbProximal),
        ("LeftHandThumb3", HumanoidJoint.LeftThumbDistal),
        ("LeftHandIndex1", HumanoidJoint.LeftIndexProximal),
        ("LeftHandIndex2", HumanoidJoint.LeftIndexIntermediate),
        ("LeftHandIndex3", HumanoidJoint.LeftIndexDistal),
        ("LeftHandMiddle1", HumanoidJoint.LeftMiddleProximal),
        ("LeftHandMiddle2", HumanoidJoint.LeftMiddleIntermediate),
        ("LeftHandMiddle3", HumanoidJoint.LeftMiddleDistal),
        ("LeftHandRing1", HumanoidJoint.LeftRingProximal),
        ("LeftHandRing2", HumanoidJoint.LeftRingIntermediate),
        ("LeftHandRing3", HumanoidJoint.LeftRingDistal),
        ("LeftHandPinky1", HumanoidJoint.LeftLittleProximal),
        ("LeftHandPinky2", HumanoidJoint.LeftLittleIntermediate),
        ("LeftHandPinky3", HumanoidJoint.LeftLittleDistal),

        // Right fingers (15)
        ("RightHandThumb1", HumanoidJoint.RightThumbMetacarpal),
        ("RightHandThumb2", HumanoidJoint.RightThumbProximal),
        ("RightHandThumb3", HumanoidJoint.RightThumbDistal),
        ("RightHandIndex1", HumanoidJoint.RightIndexProximal),
        ("RightHandIndex2", HumanoidJoint.RightIndexIntermediate),
        ("RightHandIndex3", HumanoidJoint.RightIndexDistal),
        ("RightHandMiddle1", HumanoidJoint.RightMiddleProximal),
        ("RightHandMiddle2", HumanoidJoint.RightMiddleIntermediate),
        ("RightHandMiddle3", HumanoidJoint.RightMiddleDistal),
        ("RightHandRing1", HumanoidJoint.RightRingProximal),
        ("RightHandRing2", HumanoidJoint.RightRingIntermediate),
        ("RightHandRing3", HumanoidJoint.RightRingDistal),
        ("RightHandPinky1", HumanoidJoint.RightLittleProximal),
        ("RightHandPinky2", HumanoidJoint.RightLittleIntermediate),
        ("RightHandPinky3", HumanoidJoint.RightLittleDistal),
    };

    private static readonly HashSet<string> EndMarkerBareNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "HeadTop_End",
        "LeftToe_End",
        "RightToe_End",
        "LeftHandThumb4",
        "LeftHandIndex4",
        "LeftHandMiddle4",
        "LeftHandRing4",
        "LeftHandPinky4",
        "RightHandThumb4",
        "RightHandIndex4",
        "RightHandMiddle4",
        "RightHandRing4",
        "RightHandPinky4",
    };

    private static readonly Dictionary<string, HumanoidJoint> BareNameToJoint;
    private static readonly Dictionary<HumanoidJoint, string> JointToBareName;

    /// <summary>The 15 required humanoid joints that every valid Mixamo skeleton must supply.</summary>
    public static IReadOnlyList<HumanoidJoint> RequiredJoints { get; } = new[]
    {
        HumanoidJoint.Hips,
        HumanoidJoint.Spine,
        HumanoidJoint.Head,
        HumanoidJoint.LeftUpperArm,
        HumanoidJoint.LeftLowerArm,
        HumanoidJoint.LeftHand,
        HumanoidJoint.RightUpperArm,
        HumanoidJoint.RightLowerArm,
        HumanoidJoint.RightHand,
        HumanoidJoint.LeftUpperLeg,
        HumanoidJoint.LeftLowerLeg,
        HumanoidJoint.LeftFoot,
        HumanoidJoint.RightUpperLeg,
        HumanoidJoint.RightLowerLeg,
        HumanoidJoint.RightFoot,
    };

    /// <summary>Optional body joints expected on a standard Mixamo rig (absent joints emit <see cref="DiagnosticCodes.MixamoMissingOptionalBone"/>).</summary>
    public static IReadOnlyList<HumanoidJoint> OptionalBodyJoints { get; } = new[]
    {
        HumanoidJoint.Chest,
        HumanoidJoint.UpperChest,
        HumanoidJoint.Neck,
        HumanoidJoint.LeftShoulder,
        HumanoidJoint.RightShoulder,
        HumanoidJoint.LeftToes,
        HumanoidJoint.RightToes,
        HumanoidJoint.Jaw,
        HumanoidJoint.LeftEye,
        HumanoidJoint.RightEye,
    };

    static MixamoMapping()
    {
        BareNameToJoint = new Dictionary<string, HumanoidJoint>(Entries.Length, StringComparer.OrdinalIgnoreCase);
        JointToBareName = new Dictionary<HumanoidJoint, string>(Entries.Length);
        foreach (var (bareName, joint) in Entries)
        {
            BareNameToJoint[bareName] = joint;
            JointToBareName[joint] = bareName;
        }
    }

    /// <summary>
    /// Strips common Mixamo prefixes (<c>mixamorig:</c>, <c>mixamorig&lt;digits&gt;:</c>,
    /// <c>mixamorig_</c>, or <c>mixamorig</c>) and surrounding whitespace from a bone name.
    /// </summary>
    public static string NormalizeBoneName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return string.Empty;
        }

        var trimmed = name.Trim();
        const string prefix = "mixamorig";
        if (trimmed.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            var idx = prefix.Length;
            while (idx < trimmed.Length && char.IsDigit(trimmed[idx]))
            {
                idx++;
            }

            if (idx < trimmed.Length && (trimmed[idx] == ':' || trimmed[idx] == '_' || trimmed[idx] == '.' || trimmed[idx] == '-'))
            {
                idx++;
            }

            if (idx < trimmed.Length)
            {
                return trimmed.Substring(idx);
            }
        }

        var colon = trimmed.LastIndexOf(':');
        if (colon >= 0 && colon + 1 < trimmed.Length)
        {
            return trimmed.Substring(colon + 1);
        }

        return trimmed;
    }

    /// <summary>
    /// Resolves a Mixamo bone name (with or without <c>mixamorig:</c> / numbered / underscore
    /// prefix) to its canonical <see cref="HumanoidJoint"/> semantic.
    /// </summary>
    public static bool TryParseBoneName(string name, out HumanoidJoint semantic)
    {
        var bare = NormalizeBoneName(name);
        if (bare.Length == 0)
        {
            semantic = default;
            return false;
        }

        return BareNameToJoint.TryGetValue(bare, out semantic);
    }

    /// <summary>
    /// Returns <c>true</c> when <paramref name="name"/> is a standard Mixamo leaf end-site marker
    /// (<c>HeadTop_End</c>, <c>LeftToe_End</c>, <c>RightToe_End</c>, or <c>*Hand*4</c> finger tip)
    /// that has no canonical <see cref="HumanoidJoint"/> counterpart and is safely ignored.
    /// </summary>
    public static bool IsEndMarkerBone(string name)
    {
        var bare = NormalizeBoneName(name);
        return bare.Length > 0 && EndMarkerBareNames.Contains(bare);
    }

    /// <summary>
    /// Returns the standard Mixamo bone name for <paramref name="semantic"/> (for example
    /// <c>"mixamorig:LeftUpLeg"</c> when <paramref name="includePrefix"/> is <c>true</c>, or
    /// <c>"LeftUpLeg"</c> otherwise). Returns <c>false</c> for joints absent from standard Mixamo
    /// rigs (such as <see cref="HumanoidJoint.Jaw"/>, eyes, or SOMA-only semantics).
    /// </summary>
    public static bool TryGetMixamoBoneName(HumanoidJoint semantic, out string name, bool includePrefix = true)
    {
        if (!JointToBareName.TryGetValue(semantic, out var bare))
        {
            name = string.Empty;
            return false;
        }

        name = includePrefix ? StandardPrefix + bare : bare;
        return true;
    }
}
