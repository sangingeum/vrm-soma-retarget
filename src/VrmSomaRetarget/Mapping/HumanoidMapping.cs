using VrmSomaRetarget.Canonical;

namespace VrmSomaRetarget.Mapping;

/// <summary>
/// The VRM 1.0 humanoid bone vocabulary, the SOMA 30-joint layout and the mapping table
/// between them, as data.
/// </summary>
/// <remarks>
/// The mapping is positional on the spine and neck chains: SOMA <c>Spine1</c> maps to VRM
/// <c>spine</c>, <c>Spine2</c> to <c>chest</c>, <c>Chest</c> to <c>upperChest</c>, <c>Neck1</c> to
/// <c>neck</c>, and <c>Neck2</c> has no VRM bone (it is interpolated as the half-rotation of the
/// VRM head rotation). SOMA's four finger end markers map to the VRM distal finger bones. The
/// 26 remaining VRM finger bones have no SOMA counterpart and are carried at rest.
/// </remarks>
public static class HumanoidMapping
{
    /// <summary>Number of joints in the SOMA motion layout.</summary>
    public const int SomaJointCount = 30;

    /// <summary>Number of bones in the VRM 1.0 humanoid vocabulary.</summary>
    public const int VrmVocabularyCount = 55;

    private static readonly string[] SomaNames =
    {
        "Hips", "Spine1", "Spine2", "Chest", "Neck1", "Neck2", "Head", "Jaw", "LeftEye", "RightEye",
        "LeftShoulder", "LeftArm", "LeftForeArm", "LeftHand", "LeftHandThumbEnd", "LeftHandMiddleEnd",
        "RightShoulder", "RightArm", "RightForeArm", "RightHand", "RightHandThumbEnd", "RightHandMiddleEnd",
        "LeftLeg", "LeftShin", "LeftFoot", "LeftToeBase", "RightLeg", "RightShin", "RightFoot", "RightToeBase",
    };

    private static readonly HumanoidJoint[] SomaSemantics =
    {
        HumanoidJoint.Hips, HumanoidJoint.Spine, HumanoidJoint.Chest, HumanoidJoint.UpperChest,
        HumanoidJoint.Neck1, HumanoidJoint.Neck2, HumanoidJoint.Head, HumanoidJoint.Jaw,
        HumanoidJoint.LeftEye, HumanoidJoint.RightEye,
        HumanoidJoint.LeftShoulder, HumanoidJoint.LeftUpperArm, HumanoidJoint.LeftLowerArm, HumanoidJoint.LeftHand,
        HumanoidJoint.LeftHandThumbEnd, HumanoidJoint.LeftHandMiddleEnd,
        HumanoidJoint.RightShoulder, HumanoidJoint.RightUpperArm, HumanoidJoint.RightLowerArm, HumanoidJoint.RightHand,
        HumanoidJoint.RightHandThumbEnd, HumanoidJoint.RightHandMiddleEnd,
        HumanoidJoint.LeftUpperLeg, HumanoidJoint.LeftLowerLeg, HumanoidJoint.LeftFoot, HumanoidJoint.LeftToes,
        HumanoidJoint.RightUpperLeg, HumanoidJoint.RightLowerLeg, HumanoidJoint.RightFoot, HumanoidJoint.RightToes,
    };

    private static readonly (string Name, HumanoidJoint Semantic)[] VrmNames =
    {
        ("hips", HumanoidJoint.Hips),
        ("spine", HumanoidJoint.Spine),
        ("chest", HumanoidJoint.Chest),
        ("upperChest", HumanoidJoint.UpperChest),
        ("neck", HumanoidJoint.Neck),
        ("head", HumanoidJoint.Head),
        ("leftEye", HumanoidJoint.LeftEye),
        ("rightEye", HumanoidJoint.RightEye),
        ("jaw", HumanoidJoint.Jaw),
        ("leftUpperLeg", HumanoidJoint.LeftUpperLeg),
        ("leftLowerLeg", HumanoidJoint.LeftLowerLeg),
        ("leftFoot", HumanoidJoint.LeftFoot),
        ("leftToes", HumanoidJoint.LeftToes),
        ("rightUpperLeg", HumanoidJoint.RightUpperLeg),
        ("rightLowerLeg", HumanoidJoint.RightLowerLeg),
        ("rightFoot", HumanoidJoint.RightFoot),
        ("rightToes", HumanoidJoint.RightToes),
        ("leftShoulder", HumanoidJoint.LeftShoulder),
        ("leftUpperArm", HumanoidJoint.LeftUpperArm),
        ("leftLowerArm", HumanoidJoint.LeftLowerArm),
        ("leftHand", HumanoidJoint.LeftHand),
        ("rightShoulder", HumanoidJoint.RightShoulder),
        ("rightUpperArm", HumanoidJoint.RightUpperArm),
        ("rightLowerArm", HumanoidJoint.RightLowerArm),
        ("rightHand", HumanoidJoint.RightHand),
        ("leftThumbMetacarpal", HumanoidJoint.LeftThumbMetacarpal),
        ("leftThumbProximal", HumanoidJoint.LeftThumbProximal),
        ("leftThumbDistal", HumanoidJoint.LeftThumbDistal),
        ("leftIndexProximal", HumanoidJoint.LeftIndexProximal),
        ("leftIndexIntermediate", HumanoidJoint.LeftIndexIntermediate),
        ("leftIndexDistal", HumanoidJoint.LeftIndexDistal),
        ("leftMiddleProximal", HumanoidJoint.LeftMiddleProximal),
        ("leftMiddleIntermediate", HumanoidJoint.LeftMiddleIntermediate),
        ("leftMiddleDistal", HumanoidJoint.LeftMiddleDistal),
        ("leftRingProximal", HumanoidJoint.LeftRingProximal),
        ("leftRingIntermediate", HumanoidJoint.LeftRingIntermediate),
        ("leftRingDistal", HumanoidJoint.LeftRingDistal),
        ("leftLittleProximal", HumanoidJoint.LeftLittleProximal),
        ("leftLittleIntermediate", HumanoidJoint.LeftLittleIntermediate),
        ("leftLittleDistal", HumanoidJoint.LeftLittleDistal),
        ("rightThumbMetacarpal", HumanoidJoint.RightThumbMetacarpal),
        ("rightThumbProximal", HumanoidJoint.RightThumbProximal),
        ("rightThumbDistal", HumanoidJoint.RightThumbDistal),
        ("rightIndexProximal", HumanoidJoint.RightIndexProximal),
        ("rightIndexIntermediate", HumanoidJoint.RightIndexIntermediate),
        ("rightIndexDistal", HumanoidJoint.RightIndexDistal),
        ("rightMiddleProximal", HumanoidJoint.RightMiddleProximal),
        ("rightMiddleIntermediate", HumanoidJoint.RightMiddleIntermediate),
        ("rightMiddleDistal", HumanoidJoint.RightMiddleDistal),
        ("rightRingProximal", HumanoidJoint.RightRingProximal),
        ("rightRingIntermediate", HumanoidJoint.RightRingIntermediate),
        ("rightRingDistal", HumanoidJoint.RightRingDistal),
        ("rightLittleProximal", HumanoidJoint.RightLittleProximal),
        ("rightLittleIntermediate", HumanoidJoint.RightLittleIntermediate),
        ("rightLittleDistal", HumanoidJoint.RightLittleDistal),
    };

    private static readonly (HumanoidJoint Soma, HumanoidJoint Vrm)[] Pairs =
    {
        (HumanoidJoint.Hips, HumanoidJoint.Hips),
        (HumanoidJoint.Spine, HumanoidJoint.Spine),
        (HumanoidJoint.Chest, HumanoidJoint.Chest),
        (HumanoidJoint.UpperChest, HumanoidJoint.UpperChest),
        (HumanoidJoint.Neck1, HumanoidJoint.Neck),
        (HumanoidJoint.Head, HumanoidJoint.Head),
        (HumanoidJoint.Jaw, HumanoidJoint.Jaw),
        (HumanoidJoint.LeftEye, HumanoidJoint.LeftEye),
        (HumanoidJoint.RightEye, HumanoidJoint.RightEye),
        (HumanoidJoint.LeftShoulder, HumanoidJoint.LeftShoulder),
        (HumanoidJoint.LeftUpperArm, HumanoidJoint.LeftUpperArm),
        (HumanoidJoint.LeftLowerArm, HumanoidJoint.LeftLowerArm),
        (HumanoidJoint.LeftHand, HumanoidJoint.LeftHand),
        (HumanoidJoint.LeftHandThumbEnd, HumanoidJoint.LeftThumbDistal),
        (HumanoidJoint.LeftHandMiddleEnd, HumanoidJoint.LeftMiddleDistal),
        (HumanoidJoint.RightShoulder, HumanoidJoint.RightShoulder),
        (HumanoidJoint.RightUpperArm, HumanoidJoint.RightUpperArm),
        (HumanoidJoint.RightLowerArm, HumanoidJoint.RightLowerArm),
        (HumanoidJoint.RightHand, HumanoidJoint.RightHand),
        (HumanoidJoint.RightHandThumbEnd, HumanoidJoint.RightThumbDistal),
        (HumanoidJoint.RightHandMiddleEnd, HumanoidJoint.RightMiddleDistal),
        (HumanoidJoint.LeftUpperLeg, HumanoidJoint.LeftUpperLeg),
        (HumanoidJoint.LeftLowerLeg, HumanoidJoint.LeftLowerLeg),
        (HumanoidJoint.LeftFoot, HumanoidJoint.LeftFoot),
        (HumanoidJoint.LeftToes, HumanoidJoint.LeftToes),
        (HumanoidJoint.RightUpperLeg, HumanoidJoint.RightUpperLeg),
        (HumanoidJoint.RightLowerLeg, HumanoidJoint.RightLowerLeg),
        (HumanoidJoint.RightFoot, HumanoidJoint.RightFoot),
        (HumanoidJoint.RightToes, HumanoidJoint.RightToes),
    };

    private static readonly Dictionary<HumanoidJoint, HumanoidJoint> VrmToSomaMap;
    private static readonly Dictionary<HumanoidJoint, HumanoidJoint> SomaToVrmMap;
    private static readonly Dictionary<string, HumanoidJoint> VrmNameMap;
    private static readonly Dictionary<HumanoidJoint, string> VrmSemanticToName;
    private static readonly HumanoidJoint[] VrmVocabularyArray;
    private static readonly HumanoidJoint[] VrmOnlyArray;

    static HumanoidMapping()
    {
        VrmNameMap = new Dictionary<string, HumanoidJoint>(VrmNames.Length, StringComparer.Ordinal);
        VrmSemanticToName = new Dictionary<HumanoidJoint, string>(VrmNames.Length);
        foreach (var (name, semantic) in VrmNames)
        {
            VrmNameMap.Add(name, semantic);
            VrmSemanticToName.Add(semantic, name);
        }

        VrmVocabularyArray = new HumanoidJoint[VrmNames.Length];
        for (var i = 0; i < VrmNames.Length; i++)
        {
            VrmVocabularyArray[i] = VrmNames[i].Semantic;
        }

        VrmToSomaMap = new Dictionary<HumanoidJoint, HumanoidJoint>(Pairs.Length);
        SomaToVrmMap = new Dictionary<HumanoidJoint, HumanoidJoint>(Pairs.Length);
        foreach (var (soma, vrm) in Pairs)
        {
            VrmToSomaMap.Add(vrm, soma);
            SomaToVrmMap.Add(soma, vrm);
        }

        var vrmOnly = new List<HumanoidJoint>();
        foreach (var semantic in VrmVocabularyArray)
        {
            if (!VrmToSomaMap.ContainsKey(semantic))
            {
                vrmOnly.Add(semantic);
            }
        }

        VrmOnlyArray = vrmOnly.ToArray();
    }

    /// <summary>The SOMA 30-joint names in model order (the order is part of the SOMA format).</summary>
    public static IReadOnlyList<string> SomaJointNames => SomaNames;

    /// <summary>The canonical semantics of the 30 SOMA joints, in model order.</summary>
    public static IReadOnlyList<HumanoidJoint> SomaJointSemantics => SomaSemantics;

    /// <summary>VRM humanoid bone semantic to its SOMA counterpart (29 pairs; <c>Neck2</c> is interpolated).</summary>
    public static IReadOnlyDictionary<HumanoidJoint, HumanoidJoint> VrmToSoma => VrmToSomaMap;

    /// <summary>SOMA joint semantic to its VRM humanoid bone counterpart (29 pairs; excludes <c>Neck2</c>).</summary>
    public static IReadOnlyDictionary<HumanoidJoint, HumanoidJoint> SomaToVrm => SomaToVrmMap;

    /// <summary>The 55 VRM 1.0 humanoid bones in canonical vocabulary order.</summary>
    public static IReadOnlyList<HumanoidJoint> VrmVocabulary => VrmVocabularyArray;

    /// <summary>VRM humanoid bones with no SOMA counterpart (the 26 finger bones that are not the mapped distals).</summary>
    public static IReadOnlyList<HumanoidJoint> VrmOnlyBones => VrmOnlyArray;

    /// <summary>SOMA joints with no VRM bone of their own.</summary>
    public static IReadOnlyList<HumanoidJoint> SomaOnlyJoints { get; } = new[]
    {
        HumanoidJoint.Neck2,
        HumanoidJoint.LeftHandThumbEnd,
        HumanoidJoint.LeftHandMiddleEnd,
        HumanoidJoint.RightHandThumbEnd,
        HumanoidJoint.RightHandMiddleEnd,
    };

    /// <summary>The SOMA joint interpolated on the VRM side: <c>Neck2</c>.</summary>
    public static HumanoidJoint InterpolatedSomaJoint => HumanoidJoint.Neck2;

    /// <summary>The VRM 1.0 humanoid bone name of a semantic, e.g. <c>leftUpperArm</c>.</summary>
    public static string VrmBoneName(HumanoidJoint semantic)
        => VrmSemanticToName.TryGetValue(semantic, out var name)
            ? name
            : throw new ArgumentException($"{semantic} is not a VRM 1.0 humanoid bone.", nameof(semantic));

    /// <summary>Parses a VRM 1.0 humanoid bone name (e.g. <c>leftUpperArm</c>) into its semantic.</summary>
    public static bool TryParseVrmBoneName(string name, out HumanoidJoint semantic)
        => VrmNameMap.TryGetValue(name, out semantic);

    /// <summary>
    /// Parses a VRM 0.x humanoid bone name (<c>extensions.VRM.humanoid.humanBones[].bone</c>) into
    /// its canonical VRM 1.0 semantic.
    /// </summary>
    /// <remarks>
    /// VRM 0.x (specification/0.0/README.md, "Defined bones") uses the same names as VRM 1.0
    /// except for the thumb chain: the 0.x bones <c>ThumbProximal</c>, <c>ThumbIntermediate</c>
    /// and <c>ThumbDistal</c> were renamed in VRM 1.0 to <c>ThumbMetacarpal</c>,
    /// <c>ThumbProximal</c> and <c>ThumbDistal</c>. This mapping is the one UniVRM's migration
    /// applies (UniVRM <c>Packages/VRM10/Runtime/Migration/MigrationVrmHumanoid.cs</c>:
    /// <c>leftThumbProximal</c> -&gt; <c>LeftThumbMetacarpal</c>, <c>leftThumbIntermediate</c> -&gt;
    /// <c>LeftThumbProximal</c>, <c>leftThumbDistal</c> -&gt; <c>LeftThumbDistal</c>, and the
    /// right-hand equivalents). Names that exist only in VRM 1.0 (<c>ThumbMetacarpal</c>) are
    /// rejected here so a mislabelled file is reported instead of silently accepted.
    /// </remarks>
    public static bool TryParseVrm0BoneName(string name, out HumanoidJoint semantic)
    {
        switch (name)
        {
            case "leftThumbProximal":
                semantic = HumanoidJoint.LeftThumbMetacarpal;
                return true;
            case "leftThumbIntermediate":
                semantic = HumanoidJoint.LeftThumbProximal;
                return true;
            case "rightThumbProximal":
                semantic = HumanoidJoint.RightThumbMetacarpal;
                return true;
            case "rightThumbIntermediate":
                semantic = HumanoidJoint.RightThumbProximal;
                return true;
            case "leftThumbMetacarpal":
            case "rightThumbMetacarpal":
                semantic = default;
                return false;
            default:
                return TryParseVrmBoneName(name, out semantic);
        }
    }

    /// <summary>Whether the semantic is one of the 55 VRM 1.0 humanoid bones.</summary>
    public static bool IsVrmVocabulary(HumanoidJoint semantic) => VrmSemanticToName.ContainsKey(semantic);

    /// <summary>VRM semantic to SOMA semantic; false for VRM-only bones.</summary>
    public static bool TryGetSomaCounterpart(HumanoidJoint vrmSemantic, out HumanoidJoint somaSemantic)
        => VrmToSomaMap.TryGetValue(vrmSemantic, out somaSemantic);

    /// <summary>SOMA semantic to VRM semantic; false for <c>Neck2</c>.</summary>
    public static bool TryGetVrmCounterpart(HumanoidJoint somaJointSemantic, out HumanoidJoint vrmSemantic)
        => SomaToVrmMap.TryGetValue(somaJointSemantic, out vrmSemantic);

    /// <summary>Whether the semantic is one of the 30 SOMA joint semantics.</summary>
    public static bool IsSomaJoint(HumanoidJoint semantic) => Array.IndexOf(SomaSemantics, semantic) >= 0;

    /// <summary>The SOMA layout name of a SOMA joint semantic, e.g. <c>Chest</c> for <see cref="HumanoidJoint.UpperChest"/>.</summary>
    public static string SomaJointName(HumanoidJoint somaJointSemantic)
    {
        var index = Array.IndexOf(SomaSemantics, somaJointSemantic);
        return index < 0
            ? throw new ArgumentException($"{somaJointSemantic} is not a SOMA joint semantic.", nameof(somaJointSemantic))
            : SomaNames[index];
    }
}
