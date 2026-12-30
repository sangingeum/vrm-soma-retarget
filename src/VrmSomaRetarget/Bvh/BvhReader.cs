using System.Globalization;
using System.Numerics;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Mapping;
using VrmSomaRetarget.Mixamo;
using VrmSomaRetarget.Retarget;

namespace VrmSomaRetarget.Bvh;

/// <summary>
/// Reads BioVision Hierarchy (<c>.bvh</c>) motion-capture files and converts them into the
/// canonical humanoid model (<see cref="BvhCanonicalClip"/>) for retargeting onto any VRM or SOMA
/// skeleton via <see cref="RetargetTo"/> or <see cref="RetargetCore"/>.
/// </summary>
/// <remarks>
/// <para>
/// <b>Angle convention:</b> BVH rotation channels (<c>Xrotation</c>, <c>Yrotation</c>,
/// <c>Zrotation</c>) are in <b>degrees</b> and compose as <b>intrinsic</b> rotations in the exact
/// channel order declared on each joint (for example, <c>Zrotation Yrotation Xrotation</c>
/// computes <c>R_z(z) · R_y(y) · R_x(x)</c>).
/// </para>
/// <para>
/// <b>Rest-pose convention:</b> Every BVH joint has identity rest local rotation and parent-local
/// <c>OFFSET</c> in native length units (auto-scaled from centimetres to metres when raw rest hip
/// height exceeds 10 units, or using <see cref="BvhConvertOptions.UnitScale"/>). Non-T-pose limbs
/// exceeding <see cref="BvhConvertOptions.RestPoseThresholdDegrees"/> (default <c>10°</c>) are
/// automatically normalized to canonical T-pose when
/// <see cref="BvhConvertOptions.NormalizeRestPose"/> is enabled.
/// </para>
/// </remarks>
public static class BvhReader
{
    /// <summary>
    /// Maximum number of motion frames accepted by <see cref="Parse"/> (~9.2 hours at 30 fps).
    /// <see cref="DiagnosticCodes.BvhFrameCountExceeded"/> instead of allocating.
    /// </summary>
    public const int MaxFrameCount = 1_000_000;

    /// <summary>
    /// Maximum joint hierarchy nesting depth accepted by <see cref="Parse"/> (<c>ROOT</c> = depth 1).
    /// Deeper hierarchies return an invalid <see cref="BvhDocument"/> with
    /// <see cref="DiagnosticCodes.BvhHierarchyDepthExceeded"/>.
    /// </summary>
    public const int MaxHierarchyDepth = 256;

    private const float DegToRad = MathF.PI / 180f;
    private static readonly Quaternion RotateY180 = new(0f, 1f, 0f, 0f);

    private static readonly (HumanoidJoint Joint, HumanoidJoint Child, Vector3 Canonical)[] LimbSegments =
    {
        (HumanoidJoint.LeftUpperArm, HumanoidJoint.LeftLowerArm, Vector3.UnitX),
        (HumanoidJoint.LeftLowerArm, HumanoidJoint.LeftHand, Vector3.UnitX),
        (HumanoidJoint.RightUpperArm, HumanoidJoint.RightLowerArm, -Vector3.UnitX),
        (HumanoidJoint.RightLowerArm, HumanoidJoint.RightHand, -Vector3.UnitX),
        (HumanoidJoint.LeftUpperLeg, HumanoidJoint.LeftLowerLeg, -Vector3.UnitY),
        (HumanoidJoint.LeftLowerLeg, HumanoidJoint.LeftFoot, -Vector3.UnitY),
        (HumanoidJoint.RightUpperLeg, HumanoidJoint.RightLowerLeg, -Vector3.UnitY),
        (HumanoidJoint.RightLowerLeg, HumanoidJoint.RightFoot, -Vector3.UnitY),
    };

    /// <summary>Reads and parses a <c>.bvh</c> file from disk.</summary>
    public static BvhDocument ReadFile(string path)
    {
        Guard.NotNull(path);
        var text = File.ReadAllText(path);
        return Parse(text, Path.GetFileNameWithoutExtension(path));
    }

    /// <summary>
    /// Parses BVH text (<c>HIERARCHY</c> + <c>MOTION</c>) into a <see cref="BvhDocument"/>.
    /// Malformed headers, unbalanced braces, unknown channels, non-finite values, or mismatched
    /// frame counts return an invalid document (<see cref="BvhDocument.IsValid"/> == <c>false</c>)
    /// with structured diagnostics instead of throwing.
    /// </summary>
    public static BvhDocument Parse(string bvhText, string? name = null)
    {
        Guard.NotNull(bvhText);

        var docName = string.IsNullOrWhiteSpace(name) ? "BvhClip" : name.Trim();
        var diagnostics = new List<Diagnostic>();
        var joints = new List<BvhJoint>();
        var totalChannels = 0;

        var lines = SplitLines(bvhText);
        var lineIndex = 0;

        if (!SkipEmptyLines(lines, ref lineIndex))
        {
            diagnostics.Add(Malformed("BVH input is empty."));
            return InvalidDocument(docName, diagnostics);
        }

        if (!lines[lineIndex].Trim().Equals("HIERARCHY", StringComparison.OrdinalIgnoreCase))
        {
            diagnostics.Add(Malformed($"Line {lineIndex + 1}: expected 'HIERARCHY', found '{lines[lineIndex].Trim()}'."));
            return InvalidDocument(docName, diagnostics);
        }

        lineIndex++;
        if (!SkipEmptyLines(lines, ref lineIndex))
        {
            diagnostics.Add(Malformed("Unexpected end of file after 'HIERARCHY'."));
            return InvalidDocument(docName, diagnostics);
        }

        // Parse one or more ROOT blocks until MOTION.
        var rootCount = 0;
        while (SkipEmptyLines(lines, ref lineIndex))
        {
            var trimmed = lines[lineIndex].Trim();
            if (trimmed.Equals("MOTION", StringComparison.OrdinalIgnoreCase))
            {
                break;
            }

            if (!StartsWithKeyword(trimmed, "ROOT", out var rootName))
            {
                diagnostics.Add(Malformed($"Line {lineIndex + 1}: expected 'ROOT <name>' or 'MOTION', found '{trimmed}'."));
                return InvalidDocument(docName, diagnostics);
            }
            if (string.IsNullOrWhiteSpace(rootName))
            {
                diagnostics.Add(Malformed($"Line {lineIndex + 1}: ROOT joint is missing a name."));
                return InvalidDocument(docName, diagnostics);
            }

            rootCount++;
            lineIndex++;
            if (!ParseJointHierarchyIterative(lines, ref lineIndex, rootName.Trim(), joints, ref totalChannels, diagnostics))
            {
                return InvalidDocument(docName, diagnostics);
            }
        }
        if (rootCount == 0)
        {
            diagnostics.Add(Malformed("BVH HIERARCHY contains no ROOT joint."));
            return InvalidDocument(docName, diagnostics);
        }

        if (!SkipEmptyLines(lines, ref lineIndex) || !lines[lineIndex].Trim().Equals("MOTION", StringComparison.OrdinalIgnoreCase))
        {
            diagnostics.Add(Malformed("BVH file is missing the 'MOTION' section."));
            return InvalidDocument(docName, diagnostics);
        }

        lineIndex++;
        if (!SkipEmptyLines(lines, ref lineIndex))
        {
            diagnostics.Add(Malformed("Unexpected end of file after 'MOTION' (missing 'Frames:')."));
            return InvalidDocument(docName, diagnostics);
        }

        var framesLine = lines[lineIndex].Trim();
        if (!TryParseColonLong(framesLine, "Frames", out var rawFrameCount) || rawFrameCount < 0)
        {
            diagnostics.Add(Malformed($"Line {lineIndex + 1}: invalid 'Frames:' declaration '{framesLine}'."));
            return InvalidDocument(docName, diagnostics);
        }

        if (rawFrameCount > MaxFrameCount)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.BvhFrameCountExceeded,
                DiagnosticSeverity.Error,
                $"Line {lineIndex + 1}: BVH frame count {rawFrameCount} exceeds maximum allowed {MaxFrameCount}."));
            return InvalidDocument(docName, diagnostics);
        }

        var frameCount = (int)rawFrameCount;

        lineIndex++;
        if (!SkipEmptyLines(lines, ref lineIndex))
        {
            diagnostics.Add(Malformed("Unexpected end of file after 'Frames:' (missing 'Frame Time:')."));
            return InvalidDocument(docName, diagnostics);
        }

        var frameTimeLine = lines[lineIndex].Trim();
        if (!TryParseColonFloat(frameTimeLine, "Frame Time", out var frameTime))
        {
            diagnostics.Add(Malformed($"Line {lineIndex + 1}: invalid 'Frame Time:' declaration '{frameTimeLine}'."));
            return InvalidDocument(docName, diagnostics);
        }

        if (!float.IsFinite(frameTime))
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.BvhNonFiniteValue,
                DiagnosticSeverity.Error,
                $"Line {lineIndex + 1}: Frame Time is non-finite."));
            return InvalidDocument(docName, diagnostics);
        }

        if (frameTime <= 0f)
        {
            diagnostics.Add(Malformed($"Line {lineIndex + 1}: Frame Time must be strictly positive (got {frameTime})."));
            return InvalidDocument(docName, diagnostics);
        }

        lineIndex++;
        var remainingLines = Math.Max(0, lines.Length - lineIndex);
        var frames = new List<float[]>(Math.Min(frameCount, remainingLines));
        for (var f = 0; f < frameCount; f++)
        {
            if (!SkipEmptyLines(lines, ref lineIndex))
            {
                diagnostics.Add(Malformed($"BVH MOTION section ended at frame {f}; expected {frameCount} frames."));
                return InvalidDocument(docName, diagnostics);
            }

            var tokens = Tokenize(lines[lineIndex]);
            if (tokens.Length != totalChannels)
            {
                diagnostics.Add(Malformed($"Line {lineIndex + 1}: frame {f} has {tokens.Length} channel values, expected {totalChannels}."));
                return InvalidDocument(docName, diagnostics);
            }

            var row = new float[totalChannels];
            for (var c = 0; c < totalChannels; c++)
            {
                if (!float.TryParse(tokens[c], NumberStyles.Float | NumberStyles.AllowExponent, CultureInfo.InvariantCulture, out var val))
                {
                    diagnostics.Add(Malformed($"Line {lineIndex + 1}: invalid numeric channel value '{tokens[c]}' at frame {f}, column {c}."));
                    return InvalidDocument(docName, diagnostics);
                }

                if (!float.IsFinite(val))
                {
                    diagnostics.Add(new Diagnostic(
                        DiagnosticCodes.BvhNonFiniteValue,
                        DiagnosticSeverity.Error,
                        $"Line {lineIndex + 1}: non-finite channel value at frame {f}, column {c}."));
                    return InvalidDocument(docName, diagnostics);
                }

                row[c] = val;
            }

            frames.Add(row);
            lineIndex++;
        }
        return new BvhDocument(docName, joints, totalChannels, frameTime, frames.ToArray(), diagnostics);
    }
    /// <summary>
    /// Composes intrinsic BVH Euler rotation channels (in degrees) into a normalized unit
    /// quaternion in the exact channel order listed in <paramref name="channels"/>. Translation
    /// channels in <paramref name="channels"/> are skipped.
    /// </summary>
    public static Quaternion ComposeEulerDegrees(
        IReadOnlyList<BvhChannelType> channels,
        ReadOnlySpan<float> values)
    {
        Guard.NotNull(channels);
        if (values.Length < channels.Count)
        {
            throw new ArgumentException($"Expected at least {channels.Count} channel values, got {values.Length}.", nameof(values));
        }

        var q = Quaternion.Identity;
        for (var i = 0; i < channels.Count; i++)
        {
            var angleRad = values[i] * DegToRad;
            Quaternion step;
            switch (channels[i])
            {
                case BvhChannelType.XRotation:
                    step = Quaternion.CreateFromAxisAngle(Vector3.UnitX, angleRad);
                    break;
                case BvhChannelType.YRotation:
                    step = Quaternion.CreateFromAxisAngle(Vector3.UnitY, angleRad);
                    break;
                case BvhChannelType.ZRotation:
                    step = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, angleRad);
                    break;
                default:
                    continue;
            }

            q = QuaternionMath.Multiply(q, step);
        }

        return QuaternionMath.Normalize(q);
    }

    /// <summary>Reads a <c>.bvh</c> file from disk and converts it directly into a <see cref="BvhCanonicalClip"/>.</summary>
    public static BvhCanonicalClip ReadCanonicalFile(string path, BvhConvertOptions? options = null)
        => ToCanonical(ReadFile(path), options);

    /// <summary>
    /// Converts a parsed <see cref="BvhDocument"/> into a canonical humanoid
    /// <see cref="BvhCanonicalClip"/> (canonical <see cref="Skeleton"/> + sign-continuous
    /// <see cref="Pose"/> list).
    /// </summary>
    public static BvhCanonicalClip ToCanonical(BvhDocument document, BvhConvertOptions? options = null)
    {
        Guard.NotNull(document);

        var opts = options ?? BvhConvertOptions.Default;
        var diagnostics = new List<Diagnostic>(document.Diagnostics);
        var mappedJoints = new Dictionary<HumanoidJoint, string>();
        var unmappedJoints = new List<string>();

        if (!document.IsValid)
        {
            return new BvhCanonicalClip(
                document.Name,
                document.FrameTimeSeconds,
                opts.UnitScale ?? 1f,
                opts.NamingConvention,
                null,
                Array.Empty<Pose>(),
                mappedJoints,
                unmappedJoints,
                diagnostics);
        }

        if (opts.UnitScale is { } explicitScale && (!float.IsFinite(explicitScale) || explicitScale <= 0f))
        {
            diagnostics.Add(Malformed($"BvhConvertOptions.UnitScale must be finite and > 0 (got {explicitScale})."));
            return InvalidCanonical(document, 1f, opts.NamingConvention, mappedJoints, unmappedJoints, diagnostics);
        }

        if (!float.IsFinite(opts.RestPoseThresholdDegrees) || opts.RestPoseThresholdDegrees < 0f)
        {
            diagnostics.Add(Malformed($"BvhConvertOptions.RestPoseThresholdDegrees must be finite and >= 0 (got {opts.RestPoseThresholdDegrees})."));
            return InvalidCanonical(document, opts.UnitScale ?? 1f, opts.NamingConvention, mappedJoints, unmappedJoints, diagnostics);
        }

        var convention = opts.NamingConvention == BvhNamingConvention.Auto
            ? BvhMapping.DetectConvention(document.Joints)
            : opts.NamingConvention;

        // Map BVH joints to canonical HumanoidJoint semantics.
        var nodeCount = document.Joints.Count;
        var nodeToSemantic = new HumanoidJoint?[nodeCount];
        var semanticToNode = new Dictionary<HumanoidJoint, int>();
        var availableJointNames = new List<string>(nodeCount);

        for (var i = 0; i < nodeCount; i++)
        {
            var joint = document.Joints[i];
            if (joint.IsEndSite)
            {
                continue;
            }

            availableJointNames.Add(joint.Name);

            HumanoidJoint semantic;
            var matched = false;
            if (opts.CustomBoneMap is not null && TryLookupCustom(opts.CustomBoneMap, joint.Name, out semantic))
            {
                matched = true;
            }
            else if (BvhMapping.TryParseBoneName(joint.Name, convention, out semantic))
            {
                matched = true;
            }

            if (matched)
            {
                if (!semanticToNode.TryAdd(semantic, i))
                {
                    diagnostics.Add(Malformed($"Multiple BVH joints map to canonical joint '{semantic}' ('{document.Joints[semanticToNode[semantic]].Name}' and '{joint.Name}')."));
                    return InvalidCanonical(document, opts.UnitScale ?? 1f, convention, mappedJoints, unmappedJoints, diagnostics);
                }

                nodeToSemantic[i] = semantic;
                mappedJoints[semantic] = joint.Name;
            }
        }

        // Apply optional manual BoneMappingOverride on top of built-in BVH recognition.
        HashSet<HumanoidJoint>? markedAbsent = null;
        if (opts.MappingOverride is not null && !opts.MappingOverride.IsEmpty)
        {
            var resolved = opts.MappingOverride.Apply(mappedJoints, availableJointNames, out var applied, out var overrideDiags);
            diagnostics.AddRange(overrideDiags);
            if (overrideDiags.Any(d => d.Severity == DiagnosticSeverity.Error))
            {
                return InvalidCanonical(document, opts.UnitScale ?? 1f, convention, mappedJoints, unmappedJoints, diagnostics);
            }

            markedAbsent = new HashSet<HumanoidJoint>();
            for (var i = 0; i < applied.Count; i++)
            {
                if (applied[i].Action == BoneMappingOverrideAction.MarkAbsent)
                {
                    markedAbsent.Add(applied[i].Joint);
                }
            }

            Array.Clear(nodeToSemantic, 0, nodeToSemantic.Length);
            semanticToNode.Clear();
            mappedJoints.Clear();

            var overrideComparer = opts.MappingOverride.CaseSensitive ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;
            var bvhNameToNode = new Dictionary<string, int>(nodeCount, overrideComparer);
            for (var i = 0; i < nodeCount; i++)
            {
                if (!document.Joints[i].IsEndSite)
                {
                    bvhNameToNode.TryAdd(document.Joints[i].Name, i);
                }
            }

            foreach (var kv in resolved)
            {
                var nodeIdx = bvhNameToNode[kv.Value];
                nodeToSemantic[nodeIdx] = kv.Key;
                semanticToNode[kv.Key] = nodeIdx;
                mappedJoints[kv.Key] = document.Joints[nodeIdx].Name;
            }
        }

        for (var i = 0; i < nodeCount; i++)
        {
            var joint = document.Joints[i];
            if (joint.IsEndSite || nodeToSemantic[i].HasValue)
            {
                continue;
            }

            if (!BvhMapping.IsIgnoredEndJoint(joint.Name, convention))
            {
                unmappedJoints.Add(joint.Name);
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.BvhUnmappedJoint,
                    DiagnosticSeverity.Info,
                    $"BVH joint '{joint.Name}' has no canonical mapping under convention '{convention}' and is retained as a structural intermediate node."));
            }
        }

        // Check all 15 required humanoid bones (honoring joints explicitly marked absent by override).
        var missingRequired = false;
        for (var i = 0; i < MixamoMapping.RequiredJoints.Count; i++)
        {
            var req = MixamoMapping.RequiredJoints[i];
            if (markedAbsent is not null && markedAbsent.Contains(req))
            {
                continue;
            }

            if (!semanticToNode.ContainsKey(req))
            {
                missingRequired = true;
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.BvhMissingRequiredBone,
                    DiagnosticSeverity.Error,
                    $"Required canonical joint '{req}' was not found in BVH '{document.Name}' (convention '{convention}').",
                    req));
            }
        }

        if (missingRequired)
        {
            return InvalidCanonical(document, opts.UnitScale ?? 1f, convention, mappedJoints, unmappedJoints, diagnostics);
        }

        // Report missing optional body joints (Info).
        for (var i = 0; i < MixamoMapping.OptionalBodyJoints.Count; i++)
        {
            var opt = MixamoMapping.OptionalBodyJoints[i];
            if (!semanticToNode.ContainsKey(opt))
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.BvhMissingOptionalBone,
                    DiagnosticSeverity.Info,
                    $"Optional canonical joint '{opt}' is absent from BVH '{document.Name}'.",
                    opt));
            }
        }

        // Verify Hips is an ancestor of all other mapped joints.
        var hipsNode = semanticToNode[HumanoidJoint.Hips];
        foreach (var kv in semanticToNode)
        {
            if (kv.Key == HumanoidJoint.Hips)
            {
                continue;
            }

            if (!IsDescendantOf(kv.Value, hipsNode, document.Joints))
            {
                diagnostics.Add(Malformed($"Mapped BVH joint '{kv.Key}' ('{document.Joints[kv.Value].Name}') is not a descendant of Hips ('{document.Joints[hipsNode].Name}')."));
                return InvalidCanonical(document, opts.UnitScale ?? 1f, convention, mappedJoints, unmappedJoints, diagnostics);
            }
        }

        // Compute raw unscaled world rest positions to auto-detect centimetre vs metre units.
        var rawRestWorldPos = new Vector3[nodeCount];
        for (var i = 0; i < nodeCount; i++)
        {
            var p = document.Joints[i].ParentIndex;
            rawRestWorldPos[i] = p < 0 ? document.Joints[i].Offset : rawRestWorldPos[p] + document.Joints[i].Offset;
        }

        var rawHipY = rawRestWorldPos[hipsNode].Y;
        var unitScale = opts.UnitScale ?? (MathF.Abs(rawHipY) > 10f ? 0.01f : 1f);

        // Compute canonical rest transforms for every BVH node (all BVH rest local rotations are Identity).
        var restLocalPos = new Vector3[nodeCount];
        var restLocalRot = new Quaternion[nodeCount];
        var restWorldPos = new Vector3[nodeCount];
        var restWorldRot = new Quaternion[nodeCount];
        for (var i = 0; i < nodeCount; i++)
        {
            var p = document.Joints[i].ParentIndex;
            var isRoot = p < 0;
            restLocalPos[i] = ConvertPosition(document.Joints[i].Offset, unitScale, opts.ReverseZForward, opts.MirrorX, isRoot);
            restLocalRot[i] = ConvertRotation(Quaternion.Identity, opts.ReverseZForward, opts.MirrorX, isRoot);
            if (isRoot)
            {
                restWorldPos[i] = restLocalPos[i];
                restWorldRot[i] = restLocalRot[i];
            }
            else
            {
                restWorldRot[i] = QuaternionMath.Multiply(restWorldRot[p], restLocalRot[i]);
                restWorldPos[i] = restWorldPos[p] + QuaternionMath.Rotate(restLocalPos[i], restWorldRot[p]);
            }
        }

        // Build canonical JointDefinition array rooted at Hips (index 0).
        var canonicalJoints = new List<JointDefinition>(semanticToNode.Count);
        var canonicalToNode = new List<int>(semanticToNode.Count);
        var nodeToCanonical = new Dictionary<int, int>(semanticToNode.Count);

        for (var i = 0; i < nodeCount; i++)
        {
            if (nodeToSemantic[i] is not { } semantic)
            {
                continue;
            }

            if (i == hipsNode)
            {
                nodeToCanonical[i] = canonicalJoints.Count;
                canonicalToNode.Add(i);
                canonicalJoints.Add(new JointDefinition(
                    HumanoidJoint.Hips,
                    -1,
                    restWorldPos[i],
                    QuaternionMath.Normalize(restWorldRot[i])));
                continue;
            }

            var ancestorNode = FindNearestMappedAncestor(i, document.Joints, nodeToSemantic);
            var canonicalParent = nodeToCanonical[ancestorNode];
            var parentWorldRot = restWorldRot[ancestorNode];
            var parentWorldPos = restWorldPos[ancestorNode];

            var relPos = QuaternionMath.Rotate(restWorldPos[i] - parentWorldPos, QuaternionMath.Conjugate(parentWorldRot));
            var relRot = QuaternionMath.Normalize(QuaternionMath.Multiply(QuaternionMath.Conjugate(parentWorldRot), restWorldRot[i]));

            nodeToCanonical[i] = canonicalJoints.Count;
            canonicalToNode.Add(i);
            canonicalJoints.Add(new JointDefinition(semantic, canonicalParent, relPos, relRot));
        }

        var jointsArray = canonicalJoints.ToArray();
        if (!(jointsArray[0].RestPosition.Y > 0f))
        {
            diagnostics.Add(Malformed($"BVH '{document.Name}' has non-positive canonical rest hip height ({jointsArray[0].RestPosition.Y:F4} m)."));
            return InvalidCanonical(document, unitScale, convention, mappedJoints, unmappedJoints, diagnostics);
        }

        if (opts.NormalizeRestPose)
        {
            NormalizeRestPoseLimbs(jointsArray, opts.RestPoseThresholdDegrees, diagnostics);
        }

        var (_, finalRestPos) = EvaluateRestFk(jointsArray);
        var headIdx = -1;
        for (var i = 0; i < jointsArray.Length; i++)
        {
            if (jointsArray[i].Semantic == HumanoidJoint.Head)
            {
                headIdx = i;
                break;
            }
        }

        var headY = headIdx >= 0 ? finalRestPos[headIdx].Y : jointsArray[0].RestPosition.Y * 1.6f;
        var estimatedHeight = MathF.Max(headY + 0.14f, jointsArray[0].RestPosition.Y * 1.6f);
        var skeleton = new Skeleton(new SkeletonDefinition(document.Name, jointsArray, 0, estimatedHeight));

        // Convert every motion frame into a canonical Pose.
        var rawPoses = new List<Pose>(document.FrameCount);
        var frameWorldRot = new Quaternion[nodeCount];
        var frameWorldPos = new Vector3[nodeCount];
        var canonicalNodeMap = canonicalToNode.ToArray();
        var restHipsWorld = restWorldPos[hipsNode];

        for (var f = 0; f < document.FrameCount; f++)
        {
            var row = document.GetFrameValues(f);
            for (var n = 0; n < nodeCount; n++)
            {
                var joint = document.Joints[n];
                var p = joint.ParentIndex;
                var isRoot = p < 0;

                var localT = joint.Offset;
                var localR = Quaternion.Identity;
                if (!joint.IsEndSite && joint.Channels.Count > 0)
                {
                    var slice = row.Slice(joint.ChannelOffset, joint.Channels.Count);
                    var hasX = false;
                    var hasY = false;
                    var hasZ = false;
                    var tx = localT.X;
                    var ty = localT.Y;
                    var tz = localT.Z;

                    for (var c = 0; c < joint.Channels.Count; c++)
                    {
                        switch (joint.Channels[c])
                        {
                            case BvhChannelType.XPosition: tx = slice[c]; hasX = true; break;
                            case BvhChannelType.YPosition: ty = slice[c]; hasY = true; break;
                            case BvhChannelType.ZPosition: tz = slice[c]; hasZ = true; break;
                        }
                    }

                    if (hasX || hasY || hasZ)
                    {
                        localT = new Vector3(tx, ty, tz);
                    }

                    localR = ComposeEulerDegrees(joint.Channels, slice);
                }

                var canonT = ConvertPosition(localT, unitScale, opts.ReverseZForward, opts.MirrorX, isRoot);
                var canonR = ConvertRotation(localR, opts.ReverseZForward, opts.MirrorX, isRoot);

                if (isRoot)
                {
                    frameWorldPos[n] = canonT;
                    frameWorldRot[n] = canonR;
                }
                else
                {
                    frameWorldRot[n] = QuaternionMath.Multiply(frameWorldRot[p], canonR);
                    frameWorldPos[n] = frameWorldPos[p] + QuaternionMath.Rotate(canonT, frameWorldRot[p]);
                }
            }

            var rootTranslation = frameWorldPos[hipsNode];
            if (opts.LockHorizontalRoot)
            {
                rootTranslation = new Vector3(restHipsWorld.X, rootTranslation.Y, restHipsWorld.Z);
            }

            var locals = new Quaternion[skeleton.Count];
            for (var j = 0; j < skeleton.Count; j++)
            {
                var nodeIdx = canonicalNodeMap[j];
                var parentCanon = skeleton.ParentOf(j);
                if (parentCanon < 0)
                {
                    locals[j] = QuaternionMath.Normalize(frameWorldRot[nodeIdx]);
                }
                else
                {
                    var parentNodeIdx = canonicalNodeMap[parentCanon];
                    locals[j] = QuaternionMath.Normalize(
                        QuaternionMath.Multiply(QuaternionMath.Conjugate(frameWorldRot[parentNodeIdx]), frameWorldRot[nodeIdx]));
                }
            }

            var pose = new Pose(locals, rootTranslation);
            rawPoses.Add(pose.WithJointPositions(skeleton.JointPositions(pose)));
        }

        var poses = rawPoses.Count > 1 ? QuaternionSignContinuity.Apply(rawPoses) : (IReadOnlyList<Pose>)rawPoses;

        return new BvhCanonicalClip(
            document.Name,
            document.FrameTimeSeconds,
            unitScale,
            convention,
            skeleton,
            poses,
            mappedJoints,
            unmappedJoints,
            diagnostics);
    }

    /// <summary>
    /// Transfers every frame of a valid <see cref="BvhCanonicalClip"/> onto
    /// <paramref name="target"/> via <see cref="RetargetCore.Transfer"/> with cross-frame
    /// quaternion sign continuity and clip-deduplicated diagnostics.
    /// </summary>
    public static IReadOnlyList<Pose> RetargetTo(
        BvhCanonicalClip clip,
        Skeleton target,
        out IReadOnlyList<ClipDiagnostic> diagnostics)
    {
        Guard.NotNull(clip);
        Guard.NotNull(target);

        if (!clip.IsValid || clip.Skeleton is null)
        {
            throw new ArgumentException("BvhCanonicalClip must be valid before retargeting.", nameof(clip));
        }

        var transferred = new List<Pose>(clip.Poses.Count);
        var diagList = new List<ClipDiagnostic>();
        var diagIndex = new Dictionary<(string Code, HumanoidJoint? Joint), int>();

        for (var f = 0; f < clip.Poses.Count; f++)
        {
            var result = RetargetCore.Transfer(clip.Poses[f], clip.Skeleton, target);
            transferred.Add(result.Pose);
            for (var i = 0; i < result.Diagnostics.Count; i++)
            {
                AggregateDiagnostic(diagList, diagIndex, result.Diagnostics[i], f);
            }
        }
        diagnostics = diagList;
        return transferred.Count > 1 ? QuaternionSignContinuity.Apply(transferred) : transferred;
    }

    private sealed class JointBlockState
    {
        public JointBlockState(string jointName, int parentIndex, bool isEndSite, int channelOffset, int depth)
        {
            JointName = jointName;
            ParentIndex = parentIndex;
            IsEndSite = isEndSite;
            ChannelOffset = channelOffset;
            Depth = depth;
        }

        public string JointName { get; }
        public int ParentIndex { get; }
        public bool IsEndSite { get; }
        public int Depth { get; }
        public bool HasOffset { get; set; }
        public Vector3 Offset { get; set; }
        public bool HasChannels { get; set; }
        public BvhChannelType[] Channels { get; set; } = Array.Empty<BvhChannelType>();
        public int ChannelOffset { get; set; }
        public int JointIndex { get; set; } = -1;
    }

    private static bool ParseJointHierarchyIterative(
        string[] lines,
        ref int lineIndex,
        string rootName,
        List<BvhJoint> joints,
        ref int totalChannels,
        List<Diagnostic> diagnostics)
    {
        if (!SkipEmptyLines(lines, ref lineIndex) || lines[lineIndex].Trim() != "{")
        {
            diagnostics.Add(Malformed($"Line {Math.Min(lineIndex + 1, lines.Length)}: expected '{{' to open block for '{rootName}'."));
            return false;
        }

        lineIndex++;
        var stack = new Stack<JointBlockState>();
        stack.Push(new JointBlockState(rootName, parentIndex: -1, isEndSite: false, totalChannels, depth: 1));

        while (stack.Count > 0)
        {
            var current = stack.Peek();
            if (!SkipEmptyLines(lines, ref lineIndex))
            {
                diagnostics.Add(Malformed($"Unexpected end of file before closing '}}' for joint '{current.JointName}'."));
                return false;
            }

            var trimmed = lines[lineIndex].Trim();
            if (trimmed == "}")
            {
                if (!current.HasOffset)
                {
                    diagnostics.Add(Malformed($"Line {lineIndex + 1}: joint '{current.JointName}' closed before OFFSET declaration."));
                    return false;
                }

                if (!current.IsEndSite && !current.HasChannels)
                {
                    diagnostics.Add(Malformed($"Line {lineIndex + 1}: joint '{current.JointName}' closed before CHANNELS declaration."));
                    return false;
                }

                if (current.JointIndex < 0)
                {
                    joints.Add(new BvhJoint(joints.Count, current.JointName, current.ParentIndex, current.Offset, current.Channels, current.ChannelOffset, current.IsEndSite));
                }

                stack.Pop();
                lineIndex++;
                continue;
            }

            if (StartsWithKeyword(trimmed, "OFFSET", out var offsetRest))
            {
                if (current.HasOffset)
                {
                    diagnostics.Add(Malformed($"Line {lineIndex + 1}: duplicate OFFSET on joint '{current.JointName}'."));
                    return false;
                }

                var parts = Tokenize(offsetRest);
                if (parts.Length != 3
                    || !TryParseFloat(parts[0], out var ox)
                    || !TryParseFloat(parts[1], out var oy)
                    || !TryParseFloat(parts[2], out var oz))
                {
                    diagnostics.Add(Malformed($"Line {lineIndex + 1}: invalid OFFSET on joint '{current.JointName}': '{trimmed}'."));
                    return false;
                }

                if (!float.IsFinite(ox) || !float.IsFinite(oy) || !float.IsFinite(oz))
                {
                    diagnostics.Add(new Diagnostic(
                        DiagnosticCodes.BvhNonFiniteValue,
                        DiagnosticSeverity.Error,
                        $"Line {lineIndex + 1}: non-finite OFFSET on joint '{current.JointName}'."));
                    return false;
                }

                current.Offset = new Vector3(ox, oy, oz);
                current.HasOffset = true;
                lineIndex++;
                continue;
            }

            if (StartsWithKeyword(trimmed, "CHANNELS", out var channelsRest))
            {
                if (current.IsEndSite)
                {
                    diagnostics.Add(Malformed($"Line {lineIndex + 1}: End Site cannot declare CHANNELS."));
                    return false;
                }

                if (current.HasChannels)
                {
                    diagnostics.Add(Malformed($"Line {lineIndex + 1}: duplicate CHANNELS on joint '{current.JointName}'."));
                    return false;
                }

                var parts = Tokenize(channelsRest);
                if (parts.Length < 1 || !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var declaredCount) || declaredCount < 0)
                {
                    diagnostics.Add(Malformed($"Line {lineIndex + 1}: invalid CHANNELS count on joint '{current.JointName}'."));
                    return false;
                }

                if (parts.Length != declaredCount + 1)
                {
                    diagnostics.Add(Malformed($"Line {lineIndex + 1}: CHANNELS on '{current.JointName}' declared {declaredCount} channels but listed {parts.Length - 1}."));
                    return false;
                }

                var channels = new BvhChannelType[declaredCount];
                for (var c = 0; c < declaredCount; c++)
                {
                    if (!TryParseChannel(parts[c + 1], out channels[c]))
                    {
                        diagnostics.Add(Malformed($"Line {lineIndex + 1}: unknown BVH channel '{parts[c + 1]}' on joint '{current.JointName}'."));
                        return false;
                    }
                }

                current.Channels = channels;
                current.ChannelOffset = totalChannels;
                totalChannels += declaredCount;
                current.HasChannels = true;

                // Register this joint before parsing children so preorder indices hold.
                current.JointIndex = joints.Count;
                joints.Add(new BvhJoint(current.JointIndex, current.JointName, current.ParentIndex, current.Offset, current.Channels, current.ChannelOffset, isEndSite: false));
                lineIndex++;
                continue;
            }

            if (StartsWithKeyword(trimmed, "JOINT", out var childName))
            {
                if (current.IsEndSite)
                {
                    diagnostics.Add(Malformed($"Line {lineIndex + 1}: End Site cannot have child JOINTs."));
                    return false;
                }

                if (string.IsNullOrWhiteSpace(childName))
                {
                    diagnostics.Add(Malformed($"Line {lineIndex + 1}: child JOINT is missing a name."));
                    return false;
                }

                if (!current.HasOffset || !current.HasChannels)
                {
                    diagnostics.Add(Malformed($"Line {lineIndex + 1}: child JOINT '{childName}' appeared before OFFSET/CHANNELS on '{current.JointName}'."));
                    return false;
                }

                var childNameTrimmed = childName.Trim();
                var nextDepth = current.Depth + 1;
                if (nextDepth > MaxHierarchyDepth)
                {
                    diagnostics.Add(new Diagnostic(
                        DiagnosticCodes.BvhHierarchyDepthExceeded,
                        DiagnosticSeverity.Error,
                        $"Line {lineIndex + 1}: BVH hierarchy depth {nextDepth} exceeds maximum allowed depth {MaxHierarchyDepth} at joint '{childNameTrimmed}'."));
                    return false;
                }

                lineIndex++;
                if (!SkipEmptyLines(lines, ref lineIndex) || lines[lineIndex].Trim() != "{")
                {
                    diagnostics.Add(Malformed($"Line {Math.Min(lineIndex + 1, lines.Length)}: expected '{{' to open block for '{childNameTrimmed}'."));
                    return false;
                }

                lineIndex++;
                stack.Push(new JointBlockState(childNameTrimmed, current.JointIndex, isEndSite: false, totalChannels, nextDepth));
                continue;
            }

            if (trimmed.Equals("End Site", StringComparison.OrdinalIgnoreCase))
            {
                if (current.IsEndSite)
                {
                    diagnostics.Add(Malformed($"Line {lineIndex + 1}: nested End Site is not allowed."));
                    return false;
                }

                if (!current.HasOffset || !current.HasChannels)
                {
                    diagnostics.Add(Malformed($"Line {lineIndex + 1}: End Site appeared before OFFSET/CHANNELS on '{current.JointName}'."));
                    return false;
                }

                var nextDepth = current.Depth + 1;
                if (nextDepth > MaxHierarchyDepth)
                {
                    diagnostics.Add(new Diagnostic(
                        DiagnosticCodes.BvhHierarchyDepthExceeded,
                        DiagnosticSeverity.Error,
                        $"Line {lineIndex + 1}: BVH hierarchy depth {nextDepth} exceeds maximum allowed depth {MaxHierarchyDepth} at End Site."));
                    return false;
                }

                lineIndex++;
                if (!SkipEmptyLines(lines, ref lineIndex) || lines[lineIndex].Trim() != "{")
                {
                    diagnostics.Add(Malformed($"Line {Math.Min(lineIndex + 1, lines.Length)}: expected '{{' to open block for 'End Site'."));
                    return false;
                }

                lineIndex++;
                stack.Push(new JointBlockState("End Site", current.JointIndex, isEndSite: true, totalChannels, nextDepth));
                continue;
            }

            diagnostics.Add(Malformed($"Line {lineIndex + 1}: unexpected token '{trimmed}' inside joint '{current.JointName}'."));
            return false;
        }

        return true;
    }

    private static bool TryParseChannel(string token, out BvhChannelType channel)
    {
        if (token.Equals("Xposition", StringComparison.OrdinalIgnoreCase)) { channel = BvhChannelType.XPosition; return true; }
        if (token.Equals("Yposition", StringComparison.OrdinalIgnoreCase)) { channel = BvhChannelType.YPosition; return true; }
        if (token.Equals("Zposition", StringComparison.OrdinalIgnoreCase)) { channel = BvhChannelType.ZPosition; return true; }
        if (token.Equals("Xrotation", StringComparison.OrdinalIgnoreCase)) { channel = BvhChannelType.XRotation; return true; }
        if (token.Equals("Yrotation", StringComparison.OrdinalIgnoreCase)) { channel = BvhChannelType.YRotation; return true; }
        if (token.Equals("Zrotation", StringComparison.OrdinalIgnoreCase)) { channel = BvhChannelType.ZRotation; return true; }
        channel = default;
        return false;
    }

    private static bool TryParseColonLong(string line, string key, out long value)
    {
        value = 0;
        var colon = line.IndexOf(':');
        if (colon < 0)
        {
            return false;
        }

        if (!line.Substring(0, colon).Trim().Equals(key, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return long.TryParse(line.Substring(colon + 1).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    private static bool TryParseColonFloat(string line, string key, out float value)
    {
        value = 0f;
        var colon = line.IndexOf(':');
        if (colon < 0)
        {
            return false;
        }

        if (!line.Substring(0, colon).Trim().Equals(key, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return TryParseFloat(line.Substring(colon + 1).Trim(), out value);
    }

    private static bool TryParseFloat(string token, out float value)
        => float.TryParse(token, NumberStyles.Float | NumberStyles.AllowExponent, CultureInfo.InvariantCulture, out value);

    private static bool StartsWithKeyword(string trimmedLine, string keyword, out string rest)
    {
        if (trimmedLine.StartsWith(keyword, StringComparison.OrdinalIgnoreCase)
            && (trimmedLine.Length == keyword.Length || char.IsWhiteSpace(trimmedLine[keyword.Length])))
        {
            rest = trimmedLine.Length == keyword.Length ? string.Empty : trimmedLine.Substring(keyword.Length).Trim();
            return true;
        }

        rest = string.Empty;
        return false;
    }

    private static string[] SplitLines(string text)
        => text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');

    private static bool SkipEmptyLines(string[] lines, ref int index)
    {
        while (index < lines.Length && string.IsNullOrWhiteSpace(lines[index]))
        {
            index++;
        }

        return index < lines.Length;
    }

    private static string[] Tokenize(string text)
        => text.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);

    private static bool TryLookupCustom(IReadOnlyDictionary<string, HumanoidJoint> map, string name, out HumanoidJoint joint)
    {
        if (map.TryGetValue(name, out joint))
        {
            return true;
        }

        foreach (var kv in map)
        {
            if (string.Equals(kv.Key, name, StringComparison.OrdinalIgnoreCase))
            {
                joint = kv.Value;
                return true;
            }
        }

        joint = default;
        return false;
    }

    private static bool IsDescendantOf(int node, int ancestor, IReadOnlyList<BvhJoint> joints)
    {
        var cur = joints[node].ParentIndex;
        while (cur >= 0)
        {
            if (cur == ancestor)
            {
                return true;
            }

            cur = joints[cur].ParentIndex;
        }

        return false;
    }

    private static int FindNearestMappedAncestor(int node, IReadOnlyList<BvhJoint> joints, HumanoidJoint?[] nodeToSemantic)
    {
        var cur = joints[node].ParentIndex;
        while (cur >= 0)
        {
            if (nodeToSemantic[cur].HasValue)
            {
                return cur;
            }

            cur = joints[cur].ParentIndex;
        }

        return -1;
    }

    private static Vector3 ConvertPosition(Vector3 p, float unitScale, bool reverseZ, bool mirrorX, bool isRoot)
    {
        var v = p * unitScale;
        if (mirrorX)
        {
            v = new Vector3(-v.X, v.Y, v.Z);
        }

        if (reverseZ && isRoot)
        {
            v = new Vector3(-v.X, v.Y, -v.Z);
        }

        return v;
    }

    private static Quaternion ConvertRotation(Quaternion q, bool reverseZ, bool mirrorX, bool isRoot)
    {
        var r = QuaternionMath.Normalize(q);
        if (mirrorX)
        {
            r = QuaternionMath.Normalize(new Quaternion(r.X, -r.Y, -r.Z, r.W));
        }

        if (reverseZ && isRoot)
        {
            r = QuaternionMath.Normalize(QuaternionMath.Multiply(RotateY180, r));
        }

        return r;
    }

    private static void NormalizeRestPoseLimbs(
        JointDefinition[] joints,
        float thresholdDegrees,
        List<Diagnostic> diagnostics)
    {
        var indexOf = new Dictionary<HumanoidJoint, int>(joints.Length);
        for (var i = 0; i < joints.Length; i++)
        {
            indexOf[joints[i].Semantic] = i;
        }

        foreach (var (joint, child, canonical) in LimbSegments)
        {
            if (!indexOf.TryGetValue(joint, out var jointIndex) || !indexOf.TryGetValue(child, out var childIndex))
            {
                continue;
            }

            var (worldRot, worldPos) = EvaluateRestFk(joints);
            var seg = worldPos[childIndex] - worldPos[jointIndex];
            var len = seg.Length();
            if (!float.IsFinite(len) || len <= 1e-6f)
            {
                continue;
            }

            var dir = seg / len;
            var angle = AngleDegrees(dir, canonical);
            if (!(angle > thresholdDegrees))
            {
                continue;
            }

            var parentIndex = joints[jointIndex].ParentIndex;
            var turnedWorld = QuaternionMath.Multiply(FromTo(dir, canonical), worldRot[jointIndex]);
            var local = parentIndex < 0
                ? turnedWorld
                : QuaternionMath.Multiply(QuaternionMath.Conjugate(worldRot[parentIndex]), turnedWorld);
            joints[jointIndex] = joints[jointIndex] with { RestRotation = QuaternionMath.Normalize(local) };

            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.BvhRestPoseNormalized,
                DiagnosticSeverity.Warning,
                string.Format(
                    CultureInfo.InvariantCulture,
                    "BVH rest pose is not a T-pose: '{0}' rests {1:0.0} deg from canonical T-pose and was normalized (threshold {2:0.0} deg).",
                    joint,
                    angle,
                    thresholdDegrees),
                joint));
        }
    }

    private static (Quaternion[] Rotations, Vector3[] Positions) EvaluateRestFk(JointDefinition[] joints)
    {
        var count = joints.Length;
        var rotations = new Quaternion[count];
        var positions = new Vector3[count];
        for (var i = 0; i < count; i++)
        {
            var j = joints[i];
            var p = j.ParentIndex;
            var l = QuaternionMath.Normalize(j.RestRotation);
            if (p < 0)
            {
                rotations[i] = l;
                positions[i] = j.RestPosition;
            }
            else
            {
                rotations[i] = QuaternionMath.Multiply(rotations[p], l);
                positions[i] = positions[p] + QuaternionMath.Rotate(j.RestPosition, rotations[p]);
            }
        }

        return (rotations, positions);
    }

    private static double AngleDegrees(Vector3 a, Vector3 b)
    {
        var diff = a - b;
        var sum = a + b;
        return 2.0 * Math.Atan2(diff.Length(), sum.Length()) * (180.0 / Math.PI);
    }

    private static Quaternion FromTo(Vector3 from, Vector3 to)
    {
        var dot = Math.Clamp(Vector3.Dot(from, to), -1f, 1f);
        if (dot > 1f - 1e-6f)
        {
            return Quaternion.Identity;
        }

        if (dot < -1f + 1e-6f)
        {
            var axis = Vector3.Normalize(MathF.Abs(from.X) < 0.9f
                ? Vector3.Cross(from, Vector3.UnitX)
                : Vector3.Cross(from, Vector3.UnitY));
            return Quaternion.CreateFromAxisAngle(axis, MathF.PI);
        }

        return Quaternion.Normalize(new Quaternion(Vector3.Cross(from, to), 1f + dot));
    }

    private static Diagnostic Malformed(string message)
        => new(DiagnosticCodes.BvhMalformed, DiagnosticSeverity.Error, message);

    private static BvhDocument InvalidDocument(string name, List<Diagnostic> diagnostics)
        => new(name, Array.Empty<BvhJoint>(), 0, 0f, Array.Empty<float[]>(), diagnostics);

    private static BvhCanonicalClip InvalidCanonical(
        BvhDocument doc,
        float unitScale,
        BvhNamingConvention convention,
        Dictionary<HumanoidJoint, string> mapped,
        List<string> unmapped,
        List<Diagnostic> diagnostics)
        => new(doc.Name, doc.FrameTimeSeconds, unitScale, convention, null, Array.Empty<Pose>(), mapped, unmapped, diagnostics);

    private static void AggregateDiagnostic(
        List<ClipDiagnostic> target,
        Dictionary<(string Code, HumanoidJoint? Joint), int> indexByKey,
        Diagnostic diagnostic,
        int frame)
    {
        var key = (diagnostic.Code, diagnostic.Joint);
        if (indexByKey.TryGetValue(key, out var index))
        {
            var existing = target[index];
            target[index] = existing with { OccurrenceCount = existing.OccurrenceCount + 1 };
        }
        else
        {
            indexByKey[key] = target.Count;
            target.Add(ClipDiagnostic.FromDiagnostic(diagnostic, frame));
        }
    }
}
