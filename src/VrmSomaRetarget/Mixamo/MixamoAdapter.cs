using System.Globalization;
using System.Numerics;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Mapping;
using VrmSomaRetarget.Retarget;

namespace VrmSomaRetarget.Mixamo;

/// <summary>
/// Converts Mixamo humanoid skeletons, poses, and clips into the canonical humanoid model
/// (<see cref="Skeleton"/> and <see cref="Pose"/>) so they transfer onto any VRM or SOMA target
/// through <see cref="RetargetCore"/>.
/// </summary>
/// <remarks>
/// Handles Mixamo-specific differences beyond bone naming:
/// <list type="bullet">
/// <item>Bone prefix variants (<c>mixamorig:</c>, <c>mixamorig&lt;n&gt;:</c>, <c>mixamorig_</c>, bare names).</item>
/// <item>Source length units (e.g. Mixamo FBX centimetres via <see cref="CentimetresToMetres"/> = <c>0.01</c> vs metres).</item>
/// <item>Coordinate spaces (standard right-handed <c>+Y</c> up / <c>+Z</c> forward, <c>-Z</c> forward via <c>Ry(180°)</c>, and left-handed Unity via X-mirror conjugation).</item>
/// <item>Non-identity Mixamo bone-local rest frames (<c>+Y</c> pointing along each bone) and intervening non-humanoid nodes (such as <c>Armature</c> or roll/twist bones).</item>
/// <item>Automatic T-pose limb normalization when a limb rests more than <see cref="MixamoSkeletonInput.RestPoseThresholdDegrees"/> from canonical T-pose.</item>
/// <item>Root-motion modes (<see cref="MixamoRootMotionMode.HipsAbsolute"/>, <see cref="MixamoRootMotionMode.HipsDeltaFromRest"/>, and <see cref="MixamoRootMotionMode.InPlace"/>).</item>
/// </list>
/// </remarks>
public static class MixamoAdapter
{
    /// <summary>Scale factor converting standard Mixamo FBX centimetre coordinates to metres (<c>0.01</c>).</summary>
    public const float CentimetresToMetres = 0.01f;

    /// <summary>Default limb rest-pose deviation threshold in degrees above which T-pose normalization triggers (<c>10.0°</c>).</summary>
    public const float DefaultRestPoseThresholdDegrees = 10.0f;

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

    /// <summary>
    /// Validates a <see cref="MixamoSkeletonInput"/>, converts it to canonical glTF space and
    /// metres, composes any intervening non-humanoid nodes, optionally normalizes non-T-pose
    /// limbs, and returns a <see cref="MixamoRig"/> ready for <see cref="DecodePose"/> and
    /// <see cref="RetargetCore.Transfer"/>.
    /// </summary>
    public static MixamoRig BuildRig(MixamoSkeletonInput input)
        => BuildRig(input, mappingOverride: null);

    /// <summary>
    /// Validates a <see cref="MixamoSkeletonInput"/>, applies an optional manual
    /// <see cref="BoneMappingOverride"/> on top of built-in Mixamo name recognition, converts the
    /// hierarchy to canonical glTF space and metres, and returns a <see cref="MixamoRig"/>.
    /// </summary>
    public static MixamoRig BuildRig(MixamoSkeletonInput input, BoneMappingOverride? mappingOverride)
    {
        Guard.NotNull(input);

        var name = string.IsNullOrWhiteSpace(input.Name) ? "Mixamo" : input.Name.Trim();
        var diagnostics = new List<Diagnostic>();
        var mappedBones = new Dictionary<HumanoidJoint, string>();
        var ignoredEndMarkers = new List<string>();

        if (!float.IsFinite(input.UnitScale) || input.UnitScale <= 0f)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.MixamoInvalidHierarchy,
                DiagnosticSeverity.Error,
                $"Mixamo unit scale must be finite and strictly positive (got {input.UnitScale})."));
            return InvalidRig(name, input, mappedBones, ignoredEndMarkers, diagnostics);
        }

        if (!float.IsFinite(input.RestPoseThresholdDegrees) || input.RestPoseThresholdDegrees < 0f)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.MixamoInvalidHierarchy,
                DiagnosticSeverity.Error,
                $"Mixamo rest pose threshold must be finite and >= 0 (got {input.RestPoseThresholdDegrees})."));
            return InvalidRig(name, input, mappedBones, ignoredEndMarkers, diagnostics);
        }

        if (input.Bones is null || input.Bones.Count == 0)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.MixamoInvalidHierarchy,
                DiagnosticSeverity.Error,
                "Mixamo skeleton input contains no bones."));
            return InvalidRig(name, input, mappedBones, ignoredEndMarkers, diagnostics);
        }

        // Index bones by exact name and validate uniqueness and finite rest transforms.
        var inputCount = input.Bones.Count;
        var indexByName = new Dictionary<string, int>(inputCount, StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < inputCount; i++)
        {
            var bone = input.Bones[i];
            if (bone is null || string.IsNullOrWhiteSpace(bone.Name))
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.MixamoInvalidHierarchy,
                    DiagnosticSeverity.Error,
                    $"Mixamo bone at index {i} is null or has an empty name."));
                return InvalidRig(name, input, mappedBones, ignoredEndMarkers, diagnostics);
            }

            if (!indexByName.TryAdd(bone.Name.Trim(), i))
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.MixamoInvalidHierarchy,
                    DiagnosticSeverity.Error,
                    $"Duplicate Mixamo bone name '{bone.Name}'."));
                return InvalidRig(name, input, mappedBones, ignoredEndMarkers, diagnostics);
            }

            if (!IsFinite(bone.LocalRestPosition) || !IsValidRotation(bone.LocalRestRotation))
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.MixamoInvalidHierarchy,
                    DiagnosticSeverity.Error,
                    $"Mixamo bone '{bone.Name}' has a non-finite rest position or degenerate rest rotation."));
                return InvalidRig(name, input, mappedBones, ignoredEndMarkers, diagnostics);
            }
        }

        // Resolve parent indices and topologically sort (parents before children), detecting cycles.
        var rawParents = new int[inputCount];
        for (var i = 0; i < inputCount; i++)
        {
            var parentName = input.Bones[i].ParentName;
            if (string.IsNullOrWhiteSpace(parentName))
            {
                rawParents[i] = -1;
            }
            else if (!indexByName.TryGetValue(parentName.Trim(), out var parentIndex))
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.MixamoInvalidHierarchy,
                    DiagnosticSeverity.Error,
                    $"Mixamo bone '{input.Bones[i].Name}' references missing parent '{parentName}'."));
                return InvalidRig(name, input, mappedBones, ignoredEndMarkers, diagnostics);
            }
            else if (parentIndex == i)
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.MixamoInvalidHierarchy,
                    DiagnosticSeverity.Error,
                    $"Mixamo bone '{input.Bones[i].Name}' cannot be its own parent."));
                return InvalidRig(name, input, mappedBones, ignoredEndMarkers, diagnostics);
            }
            else
            {
                rawParents[i] = parentIndex;
            }
        }

        var topoOrder = TopologicalSort(inputCount, rawParents);
        if (topoOrder is null)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.MixamoInvalidHierarchy,
                DiagnosticSeverity.Error,
                "Mixamo bone hierarchy contains a parent cycle."));
            return InvalidRig(name, input, mappedBones, ignoredEndMarkers, diagnostics);
        }

        var oldToNew = new int[inputCount];
        var names = new string[inputCount];
        var normalizedNames = new string[inputCount];
        var parentIndices = new int[inputCount];
        var localPos = new Vector3[inputCount];
        var localRot = new Quaternion[inputCount];

        for (var n = 0; n < inputCount; n++)
        {
            oldToNew[topoOrder[n]] = n;
        }

        for (var n = 0; n < inputCount; n++)
        {
            var src = input.Bones[topoOrder[n]];
            var pOld = rawParents[topoOrder[n]];
            var pNew = pOld < 0 ? -1 : oldToNew[pOld];

            names[n] = src.Name.Trim();
            normalizedNames[n] = MixamoMapping.NormalizeBoneName(names[n]);
            parentIndices[n] = pNew;
            localPos[n] = ConvertPositionToCanonical(src.LocalRestPosition, input.UnitScale, input.CoordinateSpace, isRoot: pNew < 0);
            localRot[n] = ConvertRotationToCanonical(src.LocalRestRotation, input.CoordinateSpace, isRoot: pNew < 0);
        }

        // Map bones to canonical HumanoidJoint semantics.
        var nodeToJoint = new HumanoidJoint?[inputCount];
        var jointToNode = new Dictionary<HumanoidJoint, int>();
        var nodeIndexByExactName = new Dictionary<string, int>(inputCount, StringComparer.OrdinalIgnoreCase);
        for (var n = 0; n < inputCount; n++)
        {
            nodeIndexByExactName[names[n]] = n;
            if (MixamoMapping.TryParseBoneName(names[n], out var semantic))
            {
                if (!jointToNode.TryAdd(semantic, n))
                {
                    diagnostics.Add(new Diagnostic(
                        DiagnosticCodes.MixamoInvalidHierarchy,
                        DiagnosticSeverity.Error,
                        $"Multiple Mixamo bones map to canonical joint '{semantic}' ('{names[jointToNode[semantic]]}' and '{names[n]}').",
                        semantic));
                    return InvalidRig(name, input, mappedBones, ignoredEndMarkers, diagnostics);
                }

                nodeToJoint[n] = semantic;
                mappedBones[semantic] = names[n];
            }
        }

        // Apply optional manual bone-mapping overrides on top of built-in Mixamo name recognition.
        HashSet<HumanoidJoint>? markedAbsent = null;
        if (mappingOverride is not null && !mappingOverride.IsEmpty)
        {
            var resolved = mappingOverride.Apply(mappedBones, names, out var applied, out var overrideDiags);
            diagnostics.AddRange(overrideDiags);
            if (overrideDiags.Any(d => d.Severity == DiagnosticSeverity.Error))
            {
                return InvalidRig(name, input, mappedBones, ignoredEndMarkers, diagnostics);
            }

            markedAbsent = new HashSet<HumanoidJoint>();
            for (var i = 0; i < applied.Count; i++)
            {
                if (applied[i].Action == BoneMappingOverrideAction.MarkAbsent)
                {
                    markedAbsent.Add(applied[i].Joint);
                }
            }

            Array.Clear(nodeToJoint, 0, nodeToJoint.Length);
            jointToNode.Clear();
            mappedBones.Clear();

            var overrideComparer = mappingOverride.CaseSensitive ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;
            var nodeIndexByOverrideComparer = new Dictionary<string, int>(inputCount, overrideComparer);
            for (var n = 0; n < inputCount; n++)
            {
                nodeIndexByOverrideComparer[names[n]] = n;
            }

            foreach (var kv in resolved)
            {
                var nodeIdx = nodeIndexByOverrideComparer[kv.Value];
                nodeToJoint[nodeIdx] = kv.Key;
                jointToNode[kv.Key] = nodeIdx;
                mappedBones[kv.Key] = names[nodeIdx];
            }
        }

        for (var n = 0; n < inputCount; n++)
        {
            if (nodeToJoint[n].HasValue)
            {
                continue;
            }

            if (MixamoMapping.IsEndMarkerBone(names[n]))
            {
                ignoredEndMarkers.Add(names[n]);
            }
            else
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.MixamoUnknownBone,
                    DiagnosticSeverity.Info,
                    $"Unrecognized Mixamo bone '{names[n]}' is kept as a structural intermediate/auxiliary node and not mapped to a canonical joint."));
            }
        }

        // Verify all 15 required humanoid bones are present (unless marked absent by override).
        var missingRequired = false;
        for (var i = 0; i < MixamoMapping.RequiredJoints.Count; i++)
        {
            var req = MixamoMapping.RequiredJoints[i];
            if (markedAbsent is not null && markedAbsent.Contains(req))
            {
                continue;
            }

            if (!jointToNode.ContainsKey(req))
            {
                missingRequired = true;
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.MixamoMissingRequiredBone,
                    DiagnosticSeverity.Error,
                    $"Required Mixamo bone for canonical joint '{req}' is missing.",
                    req));
            }
        }

        if (missingRequired)
        {
            return InvalidRig(name, input, mappedBones, ignoredEndMarkers, diagnostics);
        }

        // Report missing optional body joints (Info, matching VrmAdapter semantics).
        for (var i = 0; i < MixamoMapping.OptionalBodyJoints.Count; i++)
        {
            var opt = MixamoMapping.OptionalBodyJoints[i];
            if (!jointToNode.ContainsKey(opt))
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.MixamoMissingOptionalBone,
                    DiagnosticSeverity.Info,
                    $"Optional canonical joint '{opt}' is absent from Mixamo rig '{name}'.",
                    opt));
            }
        }

        // Compute world rest transforms over the full Mixamo hierarchy.
        var worldRot = new Quaternion[inputCount];
        var worldPos = new Vector3[inputCount];
        for (var n = 0; n < inputCount; n++)
        {
            var p = parentIndices[n];
            if (p < 0)
            {
                worldRot[n] = localRot[n];
                worldPos[n] = localPos[n];
            }
            else
            {
                worldRot[n] = QuaternionMath.Multiply(worldRot[p], localRot[n]);
                worldPos[n] = worldPos[p] + QuaternionMath.Rotate(localPos[n], worldRot[p]);
            }
        }

        // Verify Hips is an ancestor of every other mapped humanoid joint.
        var hipsNode = jointToNode[HumanoidJoint.Hips];
        foreach (var kv in jointToNode)
        {
            if (kv.Key == HumanoidJoint.Hips)
            {
                continue;
            }

            if (!IsDescendantOf(kv.Value, hipsNode, parentIndices))
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.MixamoInvalidHierarchy,
                    DiagnosticSeverity.Error,
                    $"Mapped Mixamo joint '{kv.Key}' ('{names[kv.Value]}') is not a descendant of Hips ('{names[hipsNode]}').",
                    kv.Key));
                return InvalidRig(name, input, mappedBones, ignoredEndMarkers, diagnostics);
            }
        }

        // Build parent-before-child canonical JointDefinition array rooted at Hips (index 0).
        var canonicalJoints = new List<JointDefinition>(jointToNode.Count);
        var canonicalNodes = new List<int>(jointToNode.Count);
        var nodeToCanonicalIndex = new Dictionary<int, int>(jointToNode.Count);

        for (var n = 0; n < inputCount; n++)
        {
            if (nodeToJoint[n] is not { } semantic)
            {
                continue;
            }

            if (n == hipsNode)
            {
                nodeToCanonicalIndex[n] = canonicalJoints.Count;
                canonicalNodes.Add(n);
                canonicalJoints.Add(new JointDefinition(
                    HumanoidJoint.Hips,
                    -1,
                    worldPos[n],
                    QuaternionMath.Normalize(worldRot[n])));
                continue;
            }

            var ancestorNode = FindNearestMappedAncestor(n, parentIndices, nodeToJoint);
            var canonicalParent = nodeToCanonicalIndex[ancestorNode];
            var parentWorldRot = worldRot[ancestorNode];
            var parentWorldPos = worldPos[ancestorNode];

            var relPos = QuaternionMath.Rotate(worldPos[n] - parentWorldPos, QuaternionMath.Conjugate(parentWorldRot));
            var relRot = QuaternionMath.Normalize(QuaternionMath.Multiply(QuaternionMath.Conjugate(parentWorldRot), worldRot[n]));

            nodeToCanonicalIndex[n] = canonicalJoints.Count;
            canonicalNodes.Add(n);
            canonicalJoints.Add(new JointDefinition(semantic, canonicalParent, relPos, relRot));
        }

        var jointsArray = canonicalJoints.ToArray();

        // Check hips height.
        if (!(jointsArray[0].RestPosition.Y > 0f))
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.MixamoInvalidHierarchy,
                DiagnosticSeverity.Error,
                $"Mixamo rig '{name}' has non-positive rest hip height ({jointsArray[0].RestPosition.Y:F4} m).",
                HumanoidJoint.Hips));
            return InvalidRig(name, input, mappedBones, ignoredEndMarkers, diagnostics);
        }

        // Optional T-pose limb rest normalization (matches VrmAdapter RestPoseNormalizer).
        if (input.NormalizeRestPose)
        {
            NormalizeRestPoseLimbs(jointsArray, input.RestPoseThresholdDegrees, diagnostics);
        }

        // Compute approximate height from head/hips rest FK.
        var (_, finalRestPos) = EvaluateRestFk(jointsArray);
        var headCanonIdx = -1;
        for (var i = 0; i < jointsArray.Length; i++)
        {
            if (jointsArray[i].Semantic == HumanoidJoint.Head)
            {
                headCanonIdx = i;
                break;
            }
        }

        var headY = headCanonIdx >= 0 ? finalRestPos[headCanonIdx].Y : jointsArray[0].RestPosition.Y * 1.6f;
        var estimatedHeight = MathF.Max(headY + 0.14f, jointsArray[0].RestPosition.Y * 1.6f);
        var skeleton = new Skeleton(new SkeletonDefinition(name, jointsArray, 0, estimatedHeight));

        var hierarchy = new MixamoRigHierarchy(
            names,
            normalizedNames,
            parentIndices,
            localPos,
            localRot,
            hipsNode,
            canonicalNodes.ToArray(),
            worldPos[hipsNode]);

        return new MixamoRig(
            name,
            skeleton,
            input.UnitScale,
            input.CoordinateSpace,
            mappedBones,
            ignoredEndMarkers,
            diagnostics,
            hierarchy);
    }

    /// <summary>
    /// Decodes a single <see cref="MixamoPose"/> into a canonical <see cref="Pose"/> matching
    /// <see cref="MixamoRig.Skeleton"/>. Non-finite inputs emit
    /// <see cref="DiagnosticCodes.MixamoNonFinitePose"/> and return the rig's rest pose.
    /// </summary>
    public static Pose DecodePose(
        MixamoRig rig,
        MixamoPose pose,
        out IReadOnlyList<Diagnostic> diagnostics)
    {
        Guard.NotNull(rig);
        Guard.NotNull(pose);

        if (!rig.IsValid || rig.Skeleton is null || rig.Hierarchy is null)
        {
            throw new ArgumentException("MixamoRig must be valid before decoding poses.", nameof(rig));
        }

        var diagList = new List<Diagnostic>();
        diagnostics = diagList;

        var skeleton = rig.Skeleton;
        var h = rig.Hierarchy;
        var nodeCount = h.Names.Length;

        if (pose.HipsTranslation is { } rawHipsT && !IsFinite(rawHipsT))
        {
            diagList.Add(new Diagnostic(
                DiagnosticCodes.MixamoNonFinitePose,
                DiagnosticSeverity.Error,
                "Mixamo pose contains a non-finite hips translation; rest pose returned.",
                HumanoidJoint.Hips));
            return BuildRestPoseWithPositions(skeleton);
        }

        var nodeLocalRot = new Quaternion[nodeCount];
        for (var n = 0; n < nodeCount; n++)
        {
            if (TryGetPoseRotation(pose.LocalRotations, h.Names[n], h.NormalizedNames[n], out var srcRot))
            {
                if (!IsValidRotation(srcRot))
                {
                    diagList.Add(new Diagnostic(
                        DiagnosticCodes.MixamoNonFinitePose,
                        DiagnosticSeverity.Error,
                        $"Mixamo pose contains a non-finite or zero-length rotation on bone '{h.Names[n]}'; rest pose returned."));
                    return BuildRestPoseWithPositions(skeleton);
                }

                nodeLocalRot[n] = ConvertRotationToCanonical(srcRot, rig.CoordinateSpace, isRoot: h.ParentIndices[n] < 0);
            }
            else
            {
                nodeLocalRot[n] = h.CanonicalLocalRestRotations[n];
            }
        }

        // Evaluate world rotations over the full Mixamo hierarchy (composing intervening non-humanoid nodes).
        var nodeWorldRot = new Quaternion[nodeCount];
        var nodeWorldPos = new Vector3[nodeCount];
        for (var n = 0; n < nodeCount; n++)
        {
            var p = h.ParentIndices[n];
            if (p < 0)
            {
                nodeWorldRot[n] = nodeLocalRot[n];
                nodeWorldPos[n] = h.CanonicalLocalRestPositions[n];
            }
            else
            {
                nodeWorldRot[n] = QuaternionMath.Multiply(nodeWorldRot[p], nodeLocalRot[n]);
                nodeWorldPos[n] = nodeWorldPos[p] + QuaternionMath.Rotate(h.CanonicalLocalRestPositions[n], nodeWorldRot[p]);
            }
        }

        // Resolve canonical root (Hips) translation according to RootMotionMode.
        var rootTranslation = h.RawHipsRestWorldPosition;
        if (pose.HipsTranslation is { } hipsT)
        {
            var hipsParent = h.ParentIndices[h.HipsNodeIndex];
            var convertedT = ConvertPositionToCanonical(hipsT, rig.UnitScale, rig.CoordinateSpace, isRoot: hipsParent < 0);

            Vector3 worldHipsT;
            if (pose.RootMotionMode == MixamoRootMotionMode.HipsDeltaFromRest)
            {
                var deltaWorld = hipsParent < 0
                    ? convertedT
                    : QuaternionMath.Rotate(convertedT, nodeWorldRot[hipsParent]);
                worldHipsT = h.RawHipsRestWorldPosition + deltaWorld;
            }
            else
            {
                worldHipsT = hipsParent < 0
                    ? convertedT
                    : nodeWorldPos[hipsParent] + QuaternionMath.Rotate(convertedT, nodeWorldRot[hipsParent]);
            }

            rootTranslation = pose.RootMotionMode == MixamoRootMotionMode.InPlace
                ? new Vector3(h.RawHipsRestWorldPosition.X, worldHipsT.Y, h.RawHipsRestWorldPosition.Z)
                : worldHipsT;
        }

        // Extract canonical local rotations for every mapped humanoid joint.
        var canonicalLocals = new Quaternion[skeleton.Count];
        for (var j = 0; j < skeleton.Count; j++)
        {
            var nodeIndex = h.CanonicalJointToNodeIndex[j];
            var parentCanonical = skeleton.ParentOf(j);
            if (parentCanonical < 0)
            {
                canonicalLocals[j] = QuaternionMath.Normalize(nodeWorldRot[nodeIndex]);
            }
            else
            {
                var parentNodeIndex = h.CanonicalJointToNodeIndex[parentCanonical];
                canonicalLocals[j] = QuaternionMath.Normalize(
                    QuaternionMath.Multiply(QuaternionMath.Conjugate(nodeWorldRot[parentNodeIndex]), nodeWorldRot[nodeIndex]));
            }
        }

        var canonicalPose = new Pose(canonicalLocals, rootTranslation);
        return canonicalPose.WithJointPositions(skeleton.JointPositions(canonicalPose));
    }

    /// <summary>
    /// Decodes a <see cref="MixamoPose"/> into canonical space and transfers it onto
    /// <paramref name="target"/> via <see cref="RetargetCore.Transfer"/>.
    /// </summary>
    public static RetargetResult RetargetPose(MixamoRig rig, MixamoPose pose, Skeleton target)
    {
        Guard.NotNull(rig);
        Guard.NotNull(pose);
        Guard.NotNull(target);

        var canonicalPose = DecodePose(rig, pose, out var decodeDiagnostics);
        var transfer = RetargetCore.Transfer(canonicalPose, rig.Skeleton!, target);
        if (decodeDiagnostics.Count == 0)
        {
            return transfer;
        }

        var combined = new List<Diagnostic>(decodeDiagnostics.Count + transfer.Diagnostics.Count);
        combined.AddRange(decodeDiagnostics);
        combined.AddRange(transfer.Diagnostics);
        return new RetargetResult(transfer.Pose, transfer.Target, combined, transfer.RootScale);
    }

    /// <summary>
    /// Decodes every frame of a <see cref="MixamoClip"/> into sign-continuous canonical poses on
    /// <see cref="MixamoRig.Skeleton"/> with clip-deduplicated diagnostics.
    /// </summary>
    public static IReadOnlyList<Pose> DecodeClip(
        MixamoRig rig,
        MixamoClip clip,
        out IReadOnlyList<ClipDiagnostic> diagnostics)
    {
        Guard.NotNull(rig);
        Guard.NotNull(clip);

        var decoded = new List<Pose>(clip.Frames.Count);
        var diagList = new List<ClipDiagnostic>();
        var diagIndex = new Dictionary<(string Code, HumanoidJoint? Joint), int>();

        for (var frame = 0; frame < clip.Frames.Count; frame++)
        {
            var pose = DecodePose(rig, clip.Frames[frame], out var frameDiags);
            decoded.Add(pose);
            for (var i = 0; i < frameDiags.Count; i++)
            {
                AggregateDiagnostic(diagList, diagIndex, frameDiags[i], frame);
            }
        }

        diagnostics = diagList;
        return decoded.Count > 1 ? QuaternionSignContinuity.Apply(decoded) : decoded;
    }

    /// <summary>
    /// Decodes every frame of a <see cref="MixamoClip"/> and transfers it onto
    /// <paramref name="target"/> with cross-frame quaternion sign continuity and clip-deduplicated
    /// diagnostics.
    /// </summary>
    public static IReadOnlyList<Pose> RetargetClip(
        MixamoRig rig,
        MixamoClip clip,
        Skeleton target,
        out IReadOnlyList<ClipDiagnostic> diagnostics)
    {
        Guard.NotNull(rig);
        Guard.NotNull(clip);
        Guard.NotNull(target);

        var transferred = new List<Pose>(clip.Frames.Count);
        var diagList = new List<ClipDiagnostic>();
        var diagIndex = new Dictionary<(string Code, HumanoidJoint? Joint), int>();

        for (var frame = 0; frame < clip.Frames.Count; frame++)
        {
            var result = RetargetPose(rig, clip.Frames[frame], target);
            transferred.Add(result.Pose);
            for (var i = 0; i < result.Diagnostics.Count; i++)
            {
                AggregateDiagnostic(diagList, diagIndex, result.Diagnostics[i], frame);
            }
        }

        diagnostics = diagList;
        return transferred.Count > 1 ? QuaternionSignContinuity.Apply(transferred) : transferred;
    }

    /// <summary>
    /// Creates a synthetic Mixamo-convention T-pose skeleton (no third-party Mixamo asset data;
    /// constructed purely from public bone naming and Mixamo <c>+Y</c>-along-bone local-frame
    /// conventions) for testing, prototyping, and synthetic fixtures.
    /// </summary>
    public static MixamoSkeletonInput CreateDefaultSyntheticSkeleton(
        bool includeFingers = true,
        float unitScale = 1f,
        MixamoCoordinateSpace coordinateSpace = MixamoCoordinateSpace.RightHandedYUpZForward)
    {
        if (!float.IsFinite(unitScale) || unitScale <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(unitScale), unitScale, "UnitScale must be finite and > 0.");
        }

        var invScale = 1f / unitScale;
        var bones = new List<MixamoBoneDefinition>(includeFingers ? 65 : 25);

        void Add(string name, string? parent, Vector3 canonicalLocalPos, Quaternion canonicalLocalRot)
        {
            var isRoot = string.IsNullOrEmpty(parent);
            var srcPos = ConvertPositionFromCanonical(canonicalLocalPos, invScale, coordinateSpace, isRoot);
            var srcRot = ConvertRotationFromCanonical(canonicalLocalRot, coordinateSpace, isRoot);
            bones.Add(new MixamoBoneDefinition
            {
                Name = name,
                ParentName = parent,
                LocalRestPosition = srcPos,
                LocalRestRotation = srcRot,
            });
        }

        // Authentic Mixamo bone-local convention: each bone's local +Y points along the bone toward
        // its child (left arm Rz(-90°), right arm Rz(+90°), legs Rz(180°), feet Rx(+90°)).
        var leftArmRot = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -MathF.PI * 0.5f);
        var rightArmRot = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI * 0.5f);
        var downLegRot = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI);
        var footFromLegRot = Quaternion.Multiply(Quaternion.Conjugate(downLegRot), Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI * 0.5f));

        // Spine & head chain (local +Y = world +Y)
        Add("mixamorig:Hips", null, new Vector3(0f, 0.95f, 0f), Quaternion.Identity);
        Add("mixamorig:Spine", "mixamorig:Hips", new Vector3(0f, 0.11f, 0f), Quaternion.Identity);
        Add("mixamorig:Spine1", "mixamorig:Spine", new Vector3(0f, 0.13f, 0f), Quaternion.Identity);
        Add("mixamorig:Spine2", "mixamorig:Spine1", new Vector3(0f, 0.14f, 0f), Quaternion.Identity);
        Add("mixamorig:Neck", "mixamorig:Spine2", new Vector3(0f, 0.15f, 0f), Quaternion.Identity);
        Add("mixamorig:Head", "mixamorig:Neck", new Vector3(0f, 0.08f, 0f), Quaternion.Identity);
        Add("mixamorig:HeadTop_End", "mixamorig:Head", new Vector3(0f, 0.18f, 0f), Quaternion.Identity);

        // Left arm chain (+X outward; local +Y along +X via Rz(-90°))
        Add("mixamorig:LeftShoulder", "mixamorig:Spine2", new Vector3(0.05f, 0.11f, 0f), leftArmRot);
        Add("mixamorig:LeftArm", "mixamorig:LeftShoulder", new Vector3(0f, 0.11f, 0f), Quaternion.Identity);
        Add("mixamorig:LeftForeArm", "mixamorig:LeftArm", new Vector3(0f, 0.27f, 0f), Quaternion.Identity);
        Add("mixamorig:LeftHand", "mixamorig:LeftForeArm", new Vector3(0f, 0.25f, 0f), Quaternion.Identity);

        // Right arm chain (-X outward; local +Y along -X via Rz(+90°))
        Add("mixamorig:RightShoulder", "mixamorig:Spine2", new Vector3(-0.05f, 0.11f, 0f), rightArmRot);
        Add("mixamorig:RightArm", "mixamorig:RightShoulder", new Vector3(0f, 0.11f, 0f), Quaternion.Identity);
        Add("mixamorig:RightForeArm", "mixamorig:RightArm", new Vector3(0f, 0.27f, 0f), Quaternion.Identity);
        Add("mixamorig:RightHand", "mixamorig:RightForeArm", new Vector3(0f, 0.25f, 0f), Quaternion.Identity);

        // Left leg chain (-Y downward; local +Y along -Y via Rz(180°))
        Add("mixamorig:LeftUpLeg", "mixamorig:Hips", new Vector3(0.095f, -0.05f, 0f), downLegRot);
        Add("mixamorig:LeftLeg", "mixamorig:LeftUpLeg", new Vector3(0f, 0.43f, 0f), Quaternion.Identity);
        Add("mixamorig:LeftFoot", "mixamorig:LeftLeg", new Vector3(0f, 0.41f, 0f), footFromLegRot);
        Add("mixamorig:LeftToeBase", "mixamorig:LeftFoot", new Vector3(0f, 0.13f, -0.06f), Quaternion.Identity);
        Add("mixamorig:LeftToe_End", "mixamorig:LeftToeBase", new Vector3(0f, 0.06f, 0f), Quaternion.Identity);

        // Right leg chain (-Y downward)
        Add("mixamorig:RightUpLeg", "mixamorig:Hips", new Vector3(-0.095f, -0.05f, 0f), downLegRot);
        Add("mixamorig:RightLeg", "mixamorig:RightUpLeg", new Vector3(0f, 0.43f, 0f), Quaternion.Identity);
        Add("mixamorig:RightFoot", "mixamorig:RightLeg", new Vector3(0f, 0.41f, 0f), footFromLegRot);
        Add("mixamorig:RightToeBase", "mixamorig:RightFoot", new Vector3(0f, 0.13f, -0.06f), Quaternion.Identity);
        Add("mixamorig:RightToe_End", "mixamorig:RightToeBase", new Vector3(0f, 0.06f, 0f), Quaternion.Identity);

        if (includeFingers)
        {
            AddSyntheticFingerChain(Add, "Left", "mixamorig:LeftHand", isLeft: true);
            AddSyntheticFingerChain(Add, "Right", "mixamorig:RightHand", isLeft: false);
        }

        return new MixamoSkeletonInput
        {
            Name = "SyntheticMixamo",
            UnitScale = unitScale,
            CoordinateSpace = coordinateSpace,
            NormalizeRestPose = true,
            RestPoseThresholdDegrees = DefaultRestPoseThresholdDegrees,
            Bones = bones,
        };
    }

    private static void AddSyntheticFingerChain(
        Action<string, string?, Vector3, Quaternion> add,
        string side,
        string handBone,
        bool isLeft)
    {
        var sign = isLeft ? 1f : -1f;
        var fingers = new (string Finger, float ZOffset, float BaseY, float Seg1, float Seg2, float Seg3)[]
        {
            ("Thumb", 0.032f, 0.035f, 0.030f, 0.025f, 0.022f),
            ("Index", 0.026f, 0.085f, 0.032f, 0.024f, 0.020f),
            ("Middle", 0.008f, 0.088f, 0.035f, 0.026f, 0.021f),
            ("Ring", -0.010f, 0.084f, 0.032f, 0.024f, 0.019f),
            ("Pinky", -0.028f, 0.078f, 0.026f, 0.020f, 0.017f),
        };

        foreach (var (finger, zOff, baseY, s1, s2, s3) in fingers)
        {
            var b1 = $"mixamorig:{side}Hand{finger}1";
            var b2 = $"mixamorig:{side}Hand{finger}2";
            var b3 = $"mixamorig:{side}Hand{finger}3";
            var b4 = $"mixamorig:{side}Hand{finger}4";
            add(b1, handBone, new Vector3(0f, baseY, zOff), Quaternion.Identity);
            add(b2, b1, new Vector3(0f, s1, 0f), Quaternion.Identity);
            add(b3, b2, new Vector3(0f, s2, 0f), Quaternion.Identity);
            add(b4, b3, new Vector3(0f, s3, 0f), Quaternion.Identity);
        }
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
            var segment = worldPos[childIndex] - worldPos[jointIndex];
            var len = segment.Length();
            if (!float.IsFinite(len) || len <= 1e-6f)
            {
                continue;
            }

            var dir = segment / len;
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
                DiagnosticCodes.MixamoRestPoseNormalized,
                DiagnosticSeverity.Warning,
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Mixamo rest pose is not a T-pose: '{0}' rests {1:0.0} deg from canonical T-pose and was normalized (threshold {2:0.0} deg).",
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

    private static Vector3 ConvertPositionToCanonical(
        Vector3 src,
        float unitScale,
        MixamoCoordinateSpace space,
        bool isRoot)
    {
        var scaled = src * unitScale;
        return space switch
        {
            MixamoCoordinateSpace.RightHandedYUpZForward => scaled,
            MixamoCoordinateSpace.RightHandedYUpNegZForward => isRoot
                ? new Vector3(-scaled.X, scaled.Y, -scaled.Z)
                : scaled,
            MixamoCoordinateSpace.LeftHandedYUpZForward => new Vector3(-scaled.X, scaled.Y, scaled.Z),
            _ => scaled,
        };
    }

    private static Quaternion ConvertRotationToCanonical(
        Quaternion src,
        MixamoCoordinateSpace space,
        bool isRoot)
    {
        var q = QuaternionMath.Normalize(src);
        return space switch
        {
            MixamoCoordinateSpace.RightHandedYUpZForward => q,
            MixamoCoordinateSpace.RightHandedYUpNegZForward => isRoot
                ? QuaternionMath.Normalize(QuaternionMath.Multiply(RotateY180, q))
                : q,
            MixamoCoordinateSpace.LeftHandedYUpZForward => QuaternionMath.Normalize(new Quaternion(q.X, -q.Y, -q.Z, q.W)),
            _ => q,
        };
    }

    private static Vector3 ConvertPositionFromCanonical(
        Vector3 canonical,
        float invUnitScale,
        MixamoCoordinateSpace space,
        bool isRoot)
    {
        var converted = space switch
        {
            MixamoCoordinateSpace.RightHandedYUpZForward => canonical,
            MixamoCoordinateSpace.RightHandedYUpNegZForward => isRoot
                ? new Vector3(-canonical.X, canonical.Y, -canonical.Z)
                : canonical,
            MixamoCoordinateSpace.LeftHandedYUpZForward => new Vector3(-canonical.X, canonical.Y, canonical.Z),
            _ => canonical,
        };
        return converted * invUnitScale;
    }

    private static Quaternion ConvertRotationFromCanonical(
        Quaternion canonical,
        MixamoCoordinateSpace space,
        bool isRoot)
    {
        var q = QuaternionMath.Normalize(canonical);
        return space switch
        {
            MixamoCoordinateSpace.RightHandedYUpZForward => q,
            MixamoCoordinateSpace.RightHandedYUpNegZForward => isRoot
                ? QuaternionMath.Normalize(QuaternionMath.Multiply(RotateY180, q))
                : q,
            MixamoCoordinateSpace.LeftHandedYUpZForward => QuaternionMath.Normalize(new Quaternion(q.X, -q.Y, -q.Z, q.W)),
            _ => q,
        };
    }

    private static bool TryGetPoseRotation(
        IReadOnlyDictionary<string, Quaternion>? rotations,
        string exactName,
        string normalizedName,
        out Quaternion value)
    {
        if (rotations is null || rotations.Count == 0)
        {
            value = Quaternion.Identity;
            return false;
        }

        if (rotations.TryGetValue(exactName, out value))
        {
            return true;
        }

        if (rotations.TryGetValue(normalizedName, out value))
        {
            return true;
        }

        // Fallback case-insensitive + normalized lookup for callers passing alternate prefixes.
        foreach (var kv in rotations)
        {
            if (string.Equals(kv.Key, exactName, StringComparison.OrdinalIgnoreCase)
                || string.Equals(MixamoMapping.NormalizeBoneName(kv.Key), normalizedName, StringComparison.OrdinalIgnoreCase))
            {
                value = kv.Value;
                return true;
            }
        }

        value = Quaternion.Identity;
        return false;
    }

    private static int[]? TopologicalSort(int count, int[] parents)
    {
        var order = new int[count];
        var placed = new bool[count];
        var written = 0;

        while (written < count)
        {
            var progressed = false;
            for (var i = 0; i < count; i++)
            {
                if (placed[i])
                {
                    continue;
                }

                var p = parents[i];
                if (p < 0 || placed[p])
                {
                    order[written++] = i;
                    placed[i] = true;
                    progressed = true;
                }
            }

            if (!progressed)
            {
                return null;
            }
        }

        return order;
    }

    private static bool IsDescendantOf(int node, int ancestor, int[] parents)
    {
        var cur = parents[node];
        while (cur >= 0)
        {
            if (cur == ancestor)
            {
                return true;
            }

            cur = parents[cur];
        }

        return false;
    }

    private static int FindNearestMappedAncestor(int node, int[] parents, HumanoidJoint?[] nodeToJoint)
    {
        var cur = parents[node];
        while (cur >= 0)
        {
            if (nodeToJoint[cur].HasValue)
            {
                return cur;
            }

            cur = parents[cur];
        }

        return -1;
    }

    private static Pose BuildRestPoseWithPositions(Skeleton skeleton)
    {
        var rest = skeleton.RestPose();
        return rest.WithJointPositions(skeleton.JointPositions(rest));
    }

    private static MixamoRig InvalidRig(
        string name,
        MixamoSkeletonInput input,
        IReadOnlyDictionary<HumanoidJoint, string> mappedBones,
        IReadOnlyList<string> ignoredEndMarkers,
        IReadOnlyList<Diagnostic> diagnostics)
        => new(name, null, input.UnitScale, input.CoordinateSpace, mappedBones, ignoredEndMarkers, diagnostics, null);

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

    private static bool IsFinite(Vector3 v)
        => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);

    private static bool IsValidRotation(Quaternion q)
        => float.IsFinite(q.X) && float.IsFinite(q.Y) && float.IsFinite(q.Z) && float.IsFinite(q.W)
           && q.LengthSquared() >= 1e-12f;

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
