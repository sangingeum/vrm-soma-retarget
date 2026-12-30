using System.Globalization;
using System.Numerics;
using System.Text;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Mapping;

namespace VrmSomaRetarget.Bvh;

/// <summary>Channel type declared on a BVH joint's <c>CHANNELS</c> line.</summary>
public enum BvhChannelType
{
    /// <summary>Local X translation channel (<c>Xposition</c>), in source length units.</summary>
    XPosition = 0,

    /// <summary>Local Y translation channel (<c>Yposition</c>), in source length units.</summary>
    YPosition = 1,

    /// <summary>Local Z translation channel (<c>Zposition</c>), in source length units.</summary>
    ZPosition = 2,

    /// <summary>Intrinsic rotation about local X (<c>Xrotation</c>), in degrees.</summary>
    XRotation = 3,

    /// <summary>Intrinsic rotation about local Y (<c>Yrotation</c>), in degrees.</summary>
    YRotation = 4,

    /// <summary>Intrinsic rotation about local Z (<c>Zrotation</c>), in degrees.</summary>
    ZRotation = 5,
}

/// <summary>Joint-naming convention used when mapping BVH joint names to <see cref="HumanoidJoint"/>.</summary>
public enum BvhNamingConvention
{
    /// <summary>
    /// Automatically detects SOMA / Kimodo naming (when <c>LeftShin</c>/<c>RightShin</c> or
    /// <c>Neck1</c> is present); otherwise uses <see cref="Standard"/> (Mixamo, VRM 1.0, and
    /// standard CMU / MotionBuilder BVH names).
    /// </summary>
    Auto = 0,

    /// <summary>Standard humanoid BVH naming (Mixamo <c>mixamorig:*</c>, VRM 1.0, and common CMU/MotionBuilder aliases).</summary>
    Standard = 1,

    /// <summary>SOMA / Kimodo <c>somaskel77</c> BVH naming (<c>Spine1/Spine2/Chest</c>, <c>LeftLeg/LeftShin</c>, 4-bone fingers).</summary>
    Soma = 2,
}

/// <summary>One node in a parsed BVH <c>HIERARCHY</c> tree (a <c>ROOT</c>, <c>JOINT</c>, or <c>End Site</c>).</summary>
public sealed class BvhJoint
{
    internal BvhJoint(
        int index,
        string name,
        int parentIndex,
        Vector3 offset,
        IReadOnlyList<BvhChannelType> channels,
        int channelOffset,
        bool isEndSite)
    {
        Index = index;
        Name = name;
        ParentIndex = parentIndex;
        Offset = offset;
        Channels = channels;
        ChannelOffset = channelOffset;
        IsEndSite = isEndSite;
    }

    /// <summary>Zero-based preorder index in <see cref="BvhDocument.Joints"/>.</summary>
    public int Index { get; }

    /// <summary>Joint name (or <c>"End Site"</c> for anonymous BVH end-site blocks).</summary>
    public string Name { get; }

    /// <summary>Parent index in <see cref="BvhDocument.Joints"/>, or <c>-1</c> for the root.</summary>
    public int ParentIndex { get; }

    /// <summary>Parent-local rest <c>OFFSET</c> in the BVH file's native length units.</summary>
    public Vector3 Offset { get; }

    /// <summary>Ordered channel declarations for this joint (empty for <c>End Site</c> nodes).</summary>
    public IReadOnlyList<BvhChannelType> Channels { get; }

    /// <summary>Starting column index of this joint's channels inside each motion frame row.</summary>
    public int ChannelOffset { get; }

    /// <summary>True when this node was parsed from an <c>End Site</c> block.</summary>
    public bool IsEndSite { get; }
}

/// <summary>
/// Parsed BioVision Hierarchy (<c>.bvh</c>) document containing the raw hierarchy, channel layout,
/// timing metadata, numeric motion frames, and any parse diagnostics.
/// </summary>
public sealed class BvhDocument
{
    private readonly float[][] _frames;

    internal BvhDocument(
        string name,
        IReadOnlyList<BvhJoint> joints,
        int totalChannels,
        float frameTimeSeconds,
        float[][] frames,
        IReadOnlyList<Diagnostic> diagnostics)
    {
        Name = name;
        Joints = joints;
        TotalChannels = totalChannels;
        FrameTimeSeconds = frameTimeSeconds;
        _frames = frames;
        Diagnostics = diagnostics;
    }

    /// <summary>Optional document or file name.</summary>
    public string Name { get; }

    /// <summary>True when parsing succeeded with no error diagnostics.</summary>
    public bool IsValid => Joints.Count > 0 && !Diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error);

    /// <summary>All parsed nodes in preorder (parents before children), including <c>End Site</c> leaves.</summary>
    public IReadOnlyList<BvhJoint> Joints { get; }

    /// <summary>Total number of scalar channel values per motion frame.</summary>
    public int TotalChannels { get; }

    /// <summary>Number of motion frames in the <c>MOTION</c> block.</summary>
    public int FrameCount => _frames.Length;

    /// <summary>Seconds per frame (<c>Frame Time:</c>).</summary>
    public float FrameTimeSeconds { get; }

    /// <summary>Frame rate in Hz (<c>1 / FrameTimeSeconds</c>, or <c>0</c> if invalid).</summary>
    public float Fps => FrameTimeSeconds > 0f ? 1f / FrameTimeSeconds : 0f;

    /// <summary>Diagnostics emitted while parsing the BVH text.</summary>
    public IReadOnlyList<Diagnostic> Diagnostics { get; }

    /// <summary>Returns the raw scalar channel row for <paramref name="frameIndex"/>.</summary>
    public ReadOnlySpan<float> GetFrameValues(int frameIndex)
    {
        if ((uint)frameIndex >= (uint)_frames.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(frameIndex), frameIndex, $"Frame index must be in [0, {_frames.Length - 1}].");
        }

        return _frames[frameIndex];
    }

    /// <summary>
    /// Formats this valid <see cref="BvhDocument"/> back into standard BVH text
    /// (<c>HIERARCHY</c> + <c>MOTION</c>) for deterministic round-trip testing and export.
    /// </summary>
    public string ToBvhText()
    {
        if (!IsValid)
        {
            throw new InvalidOperationException("Cannot format an invalid BvhDocument to BVH text.");
        }

        var childrenByParent = new List<int>[Joints.Count];
        for (var i = 0; i < Joints.Count; i++)
        {
            childrenByParent[i] = new List<int>();
        }

        var roots = new List<int>();
        for (var i = 0; i < Joints.Count; i++)
        {
            var p = Joints[i].ParentIndex;
            if (p < 0)
            {
                roots.Add(i);
            }
            else
            {
                childrenByParent[p].Add(i);
            }
        }

        var sb = new StringBuilder();
        sb.AppendLine("HIERARCHY");
        for (var r = 0; r < roots.Count; r++)
        {
            WriteJoint(sb, roots[r], childrenByParent, depth: 0, isRoot: true);
        }

        sb.AppendLine("MOTION");
        sb.Append("Frames: ").AppendLine(_frames.Length.ToString(CultureInfo.InvariantCulture));
        sb.Append("Frame Time: ").AppendLine(FrameTimeSeconds.ToString("G9", CultureInfo.InvariantCulture));

        for (var f = 0; f < _frames.Length; f++)
        {
            var row = _frames[f];
            for (var c = 0; c < row.Length; c++)
            {
                if (c > 0)
                {
                    sb.Append(' ');
                }

                sb.Append(row[c].ToString("G9", CultureInfo.InvariantCulture));
            }

            sb.AppendLine();
        }

        return sb.ToString();
    }

    private void WriteJoint(StringBuilder sb, int index, List<int>[] childrenByParent, int depth, bool isRoot)
    {
        var indent = new string(' ', depth * 2);
        var inner = new string(' ', (depth + 1) * 2);
        var joint = Joints[index];

        if (joint.IsEndSite)
        {
            sb.Append(indent).AppendLine("End Site");
            sb.Append(indent).AppendLine("{");
            sb.Append(inner)
              .Append("OFFSET ")
              .Append(joint.Offset.X.ToString("G9", CultureInfo.InvariantCulture)).Append(' ')
              .Append(joint.Offset.Y.ToString("G9", CultureInfo.InvariantCulture)).Append(' ')
              .Append(joint.Offset.Z.ToString("G9", CultureInfo.InvariantCulture)).AppendLine();
            sb.Append(indent).AppendLine("}");
            return;
        }

        sb.Append(indent).Append(isRoot ? "ROOT " : "JOINT ").AppendLine(joint.Name);
        sb.Append(indent).AppendLine("{");
        sb.Append(inner)
          .Append("OFFSET ")
          .Append(joint.Offset.X.ToString("G9", CultureInfo.InvariantCulture)).Append(' ')
          .Append(joint.Offset.Y.ToString("G9", CultureInfo.InvariantCulture)).Append(' ')
          .Append(joint.Offset.Z.ToString("G9", CultureInfo.InvariantCulture)).AppendLine();

        sb.Append(inner).Append("CHANNELS ").Append(joint.Channels.Count.ToString(CultureInfo.InvariantCulture));
        for (var c = 0; c < joint.Channels.Count; c++)
        {
            sb.Append(' ').Append(FormatChannel(joint.Channels[c]));
        }

        sb.AppendLine();

        var children = childrenByParent[index];
        for (var i = 0; i < children.Count; i++)
        {
            WriteJoint(sb, children[i], childrenByParent, depth + 1, isRoot: false);
        }

        sb.Append(indent).AppendLine("}");
    }

    private static string FormatChannel(BvhChannelType channel) => channel switch
    {
        BvhChannelType.XPosition => "Xposition",
        BvhChannelType.YPosition => "Yposition",
        BvhChannelType.ZPosition => "Zposition",
        BvhChannelType.XRotation => "Xrotation",
        BvhChannelType.YRotation => "Yrotation",
        BvhChannelType.ZRotation => "Zrotation",
        _ => throw new ArgumentOutOfRangeException(nameof(channel), channel, null),
    };
}

/// <summary>
/// Options controlling conversion of a parsed <see cref="BvhDocument"/> into a canonical
/// <see cref="BvhCanonicalClip"/> (<see cref="BvhReader.ToCanonical"/>).
/// </summary>
public sealed class BvhConvertOptions
{
    /// <summary>Default options: auto unit scale (cm vs m), auto naming convention, T-pose limb normalization enabled.</summary>
    public static BvhConvertOptions Default { get; } = new();

    /// <summary>
    /// Optional explicit scale factor converting BVH units to metres (e.g. <c>0.01</c> for
    /// centimetres, <c>1.0</c> for metres). When <c>null</c> (default), auto-detects centimetres
    /// (<c>0.01</c>) when raw rest hip height exceeds <c>10</c> units, otherwise metres (<c>1.0</c>).
    /// </summary>
    public float? UnitScale { get; init; }

    /// <summary>Joint-naming convention used for mapping BVH names to <see cref="HumanoidJoint"/>. Defaults to <see cref="BvhNamingConvention.Auto"/>.</summary>
    public BvhNamingConvention NamingConvention { get; init; } = BvhNamingConvention.Auto;

    /// <summary>
    /// Optional caller-supplied bone-name overrides (matched case-insensitively before built-in
    /// rules) for custom BVH rigs.
    /// </summary>
    public IReadOnlyDictionary<string, HumanoidJoint>? CustomBoneMap { get; init; }

    /// <summary>
    /// Optional versioned manual <see cref="BoneMappingOverride"/> applied after built-in BVH
    /// recognition (and <see cref="CustomBoneMap"/>) to replace, add, or mark joints intentionally
    /// absent with structured <see cref="DiagnosticCodes.MappingOverrideApplied"/> diagnostics.
    /// </summary>
    public BoneMappingOverride? MappingOverride { get; init; }

    /// <summary>
    /// When <c>true</c> (default), limb segments resting more than <see cref="RestPoseThresholdDegrees"/>
    /// from canonical T-pose are re-posed into canonical T-pose with a
    /// <see cref="DiagnosticCodes.BvhRestPoseNormalized"/> warning.
    /// </summary>
    public bool NormalizeRestPose { get; init; } = true;

    /// <summary>Deviation threshold in degrees for rest-pose limb normalization. Defaults to <c>10.0°</c>.</summary>
    public float RestPoseThresholdDegrees { get; init; } = 10.0f;

    /// <summary>When <c>true</c>, rotates root transforms by <c>Ry(180°)</c> to convert a <c>-Z</c> forward BVH clip to canonical <c>+Z</c> forward.</summary>
    public bool ReverseZForward { get; init; }

    /// <summary>When <c>true</c>, mirrors X (<c>diag(-1, 1, 1)</c>) to convert a left-handed BVH export into canonical right-handed space.</summary>
    public bool MirrorX { get; init; }

    /// <summary>When <c>true</c>, locks horizontal root X/Z translation to rest hips while preserving vertical Y motion.</summary>
    public bool LockHorizontalRoot { get; init; }
}

/// <summary>
/// Canonical humanoid skeleton and sign-continuous pose sequence converted from a
/// <see cref="BvhDocument"/>, ready to transfer onto any VRM or SOMA target via
/// <see cref="BvhReader.RetargetTo"/> or <see cref="Retarget.RetargetCore"/>.
/// </summary>
public sealed class BvhCanonicalClip
{
    internal BvhCanonicalClip(
        string name,
        float frameTimeSeconds,
        float unitScale,
        BvhNamingConvention namingConvention,
        Skeleton? skeleton,
        IReadOnlyList<Pose> poses,
        IReadOnlyDictionary<HumanoidJoint, string> mappedJoints,
        IReadOnlyList<string> unmappedJoints,
        IReadOnlyList<Diagnostic> diagnostics)
    {
        Name = name;
        FrameTimeSeconds = frameTimeSeconds;
        UnitScale = unitScale;
        NamingConvention = namingConvention;
        Skeleton = skeleton;
        Poses = poses;
        MappedJoints = mappedJoints;
        UnmappedJoints = unmappedJoints;
        Diagnostics = diagnostics;
    }

    /// <summary>Clip or source file name.</summary>
    public string Name { get; }

    /// <summary>True when conversion produced a valid <see cref="Skeleton"/> with no error diagnostics.</summary>
    public bool IsValid => Skeleton is not null && !Diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error);

    /// <summary>Seconds per frame from the BVH <c>Frame Time:</c> header.</summary>
    public float FrameTimeSeconds { get; }

    /// <summary>Frame rate in Hz (<c>1 / FrameTimeSeconds</c>).</summary>
    public float Fps => FrameTimeSeconds > 0f ? 1f / FrameTimeSeconds : 0f;

    /// <summary>Effective length unit scale applied (metres per BVH unit).</summary>
    public float UnitScale { get; }

    /// <summary>Effective naming convention resolved during conversion.</summary>
    public BvhNamingConvention NamingConvention { get; }

    /// <summary>Canonical T-pose skeleton derived from the BVH hierarchy, or <c>null</c> on fatal error.</summary>
    public Skeleton? Skeleton { get; }

    /// <summary>Sign-continuous canonical poses (one per BVH motion frame), with cached joint positions.</summary>
    public IReadOnlyList<Pose> Poses { get; }

    /// <summary>Canonical humanoid joints mapped from the BVH hierarchy, paired with their source BVH joint names.</summary>
    public IReadOnlyDictionary<HumanoidJoint, string> MappedJoints { get; }

    /// <summary>Non-end-site BVH joints that had no canonical mapping (retained as structural intermediates).</summary>
    public IReadOnlyList<string> UnmappedJoints { get; }

    /// <summary>All diagnostics from parsing and canonical conversion.</summary>
    public IReadOnlyList<Diagnostic> Diagnostics { get; }
}
