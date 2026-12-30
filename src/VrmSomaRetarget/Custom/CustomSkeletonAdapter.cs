using System.Globalization;
using System.Numerics;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Mapping;
using VrmSomaRetarget.Retarget;

namespace VrmSomaRetarget.Custom;

/// <summary>
/// Validates user-supplied <see cref="CustomSkeletonMapping"/>s against arbitrary
/// <see cref="CustomSkeletonInput"/> hierarchies, builds canonical <see cref="Skeleton"/>s (with
/// coordinate/unit conversion, intermediate node folding, and T-pose limb normalization), and
/// decodes / retargets poses and clips through <see cref="RetargetCore"/>.
/// </summary>
public static class CustomSkeletonAdapter
{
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
    /// Validates <paramref name="mapping"/> on its own and, when <paramref name="skeleton"/> is
    /// provided, checks that every mapped source bone exists in the skeleton, no duplicate bone or
    /// canonical target exists, and every required canonical joint is either mapped or explicitly
    /// declared absent (with <see cref="HumanoidJoint.Hips"/> always required).
    /// </summary>
    public static CustomSkeletonValidationResult ValidateMapping(
        CustomSkeletonMapping mapping,
        CustomSkeletonInput? skeleton = null)
    {
        Guard.NotNull(mapping);

        var diagnostics = new List<Diagnostic>();
        var mappedBones = new Dictionary<HumanoidJoint, string>();
        var missingRequired = new List<HumanoidJoint>();
        var explicitlyAbsent = new List<HumanoidJoint>();
        var missingSourceBones = new List<string>();
        var duplicateTargets = new List<HumanoidJoint>();
        var unmappedSourceBones = new List<string>();

        if (!string.Equals(mapping.SchemaVersion, CustomSkeletonMapping.CurrentSchemaVersion, StringComparison.Ordinal))
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.CustomUnsupportedSchemaVersion,
                DiagnosticSeverity.Error,
                $"Unsupported custom skeleton mapping schemaVersion '{mapping.SchemaVersion}'; expected '{CustomSkeletonMapping.CurrentSchemaVersion}'."));
        }

        if (!float.IsFinite(mapping.UnitScale) || mapping.UnitScale <= 0f)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.CustomInvalidHierarchy,
                DiagnosticSeverity.Error,
                $"Custom skeleton UnitScale must be finite and strictly positive (got {mapping.UnitScale})."));
        }

        if (!float.IsFinite(mapping.RestPoseThresholdDegrees) || mapping.RestPoseThresholdDegrees < 0f)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.CustomInvalidHierarchy,
                DiagnosticSeverity.Error,
                $"Custom skeleton RestPoseThresholdDegrees must be finite and >= 0 (got {mapping.RestPoseThresholdDegrees})."));
        }

        var comparer = mapping.CaseSensitive ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;

        // Index source skeleton bone names if provided.
        Dictionary<string, string>? skeletonBoneNames = null;
        if (skeleton is not null)
        {
            skeletonBoneNames = new Dictionary<string, string>(comparer);
            if (skeleton.Bones is null || skeleton.Bones.Count == 0)
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.CustomInvalidHierarchy,
                    DiagnosticSeverity.Error,
                    "Custom skeleton input contains no bones."));
            }
            else
            {
                for (var i = 0; i < skeleton.Bones.Count; i++)
                {
                    var bone = skeleton.Bones[i];
                    if (bone is null || string.IsNullOrWhiteSpace(bone.Name))
                    {
                        diagnostics.Add(new Diagnostic(
                            DiagnosticCodes.CustomInvalidHierarchy,
                            DiagnosticSeverity.Error,
                            $"Custom skeleton bone at index {i} is null or has an empty name."));
                        continue;
                    }

                    var trimmed = bone.Name.Trim();
                    if (!skeletonBoneNames.TryAdd(trimmed, trimmed))
                    {
                        diagnostics.Add(new Diagnostic(
                            DiagnosticCodes.CustomInvalidHierarchy,
                            DiagnosticSeverity.Error,
                            $"Duplicate bone name '{trimmed}' in custom skeleton '{skeleton.Name}'."));
                    }
                }
            }
        }

        // Validate BoneToJoint entries (unique source keys under comparer, unique canonical targets, existence in skeleton).
        var seenSourceKeys = new HashSet<string>(comparer);
        var mappedSourceKeys = new HashSet<string>(comparer);
        var duplicateTargetSet = new HashSet<HumanoidJoint>();

        if (mapping.BoneToJoint is not null)
        {
            foreach (var pair in mapping.BoneToJoint)
            {
                var rawKey = pair.Key?.Trim() ?? string.Empty;
                var joint = pair.Value;
                if (string.IsNullOrEmpty(rawKey))
                {
                    diagnostics.Add(new Diagnostic(
                        DiagnosticCodes.CustomInvalidHierarchy,
                        DiagnosticSeverity.Error,
                        "Custom skeleton mapping contains an empty source bone name.",
                        joint));
                    continue;
                }

                if (!Enum.IsDefined(typeof(HumanoidJoint), joint))
                {
                    diagnostics.Add(new Diagnostic(
                        DiagnosticCodes.CustomUnknownJointName,
                        DiagnosticSeverity.Error,
                        $"Custom skeleton mapping for '{rawKey}' targets undefined HumanoidJoint value '{(int)joint}'."));
                    continue;
                }

                if (!seenSourceKeys.Add(rawKey))
                {
                    diagnostics.Add(new Diagnostic(
                        DiagnosticCodes.CustomDuplicateJointMapping,
                        DiagnosticSeverity.Error,
                        $"Duplicate source bone '{rawKey}' in custom skeleton mapping (caseSensitive={mapping.CaseSensitive}).",
                        joint));
                    continue;
                }

                if (mappedBones.TryGetValue(joint, out var existingBone))
                {
                    if (duplicateTargetSet.Add(joint))
                    {
                        duplicateTargets.Add(joint);
                    }

                    diagnostics.Add(new Diagnostic(
                        DiagnosticCodes.CustomDuplicateJointMapping,
                        DiagnosticSeverity.Error,
                        $"Multiple source bones ('{existingBone}' and '{rawKey}') map to canonical joint '{joint}'.",
                        joint));
                    continue;
                }

                if (skeletonBoneNames is not null)
                {
                    if (!skeletonBoneNames.TryGetValue(rawKey, out var actualBoneName))
                    {
                        missingSourceBones.Add(rawKey);
                        diagnostics.Add(new Diagnostic(
                            DiagnosticCodes.CustomMappedBoneNotFound,
                            DiagnosticSeverity.Error,
                            $"Mapped source bone '{rawKey}' (for canonical joint '{joint}') does not exist in skeleton '{skeleton!.Name}'.",
                            joint));
                        continue;
                    }

                    mappedBones[joint] = actualBoneName;
                    mappedSourceKeys.Add(actualBoneName);
                }
                else
                {
                    mappedBones[joint] = rawKey;
                    mappedSourceKeys.Add(rawKey);
                }
            }
        }

        // Validate ExplicitlyAbsentJoints.
        var absentSet = new HashSet<HumanoidJoint>();
        if (mapping.ExplicitlyAbsentJoints is not null)
        {
            foreach (var joint in mapping.ExplicitlyAbsentJoints)
            {
                if (!Enum.IsDefined(typeof(HumanoidJoint), joint))
                {
                    diagnostics.Add(new Diagnostic(
                        DiagnosticCodes.CustomUnknownJointName,
                        DiagnosticSeverity.Error,
                        $"ExplicitlyAbsentJoints contains undefined HumanoidJoint value '{(int)joint}'."));
                    continue;
                }

                if (!absentSet.Add(joint))
                {
                    continue;
                }

                explicitlyAbsent.Add(joint);

                if (mappedBones.ContainsKey(joint))
                {
                    if (duplicateTargetSet.Add(joint))
                    {
                        duplicateTargets.Add(joint);
                    }

                    diagnostics.Add(new Diagnostic(
                        DiagnosticCodes.CustomDuplicateJointMapping,
                        DiagnosticSeverity.Error,
                        $"Canonical joint '{joint}' cannot be both mapped (to '{mappedBones[joint]}') and listed in ExplicitlyAbsentJoints.",
                        joint));
                }
                else if (joint == HumanoidJoint.Hips)
                {
                    missingRequired.Add(HumanoidJoint.Hips);
                    diagnostics.Add(new Diagnostic(
                        DiagnosticCodes.CustomMissingRequiredBone,
                        DiagnosticSeverity.Error,
                        "Canonical root joint 'Hips' cannot be declared absent; every canonical humanoid skeleton requires Hips.",
                        HumanoidJoint.Hips));
                }
                else
                {
                    diagnostics.Add(new Diagnostic(
                        DiagnosticCodes.CustomExplicitlyAbsentBone,
                        DiagnosticSeverity.Info,
                        $"Canonical joint '{joint}' is explicitly declared absent in mapping '{mapping.Name}'.",
                        joint));
                }
            }
        }

        // Check required canonical joints.
        for (var i = 0; i < CustomSkeletonMapping.RequiredJoints.Count; i++)
        {
            var req = CustomSkeletonMapping.RequiredJoints[i];
            if (mappedBones.ContainsKey(req))
            {
                continue;
            }

            if (req != HumanoidJoint.Hips && absentSet.Contains(req))
            {
                continue;
            }

            if (!missingRequired.Contains(req))
            {
                missingRequired.Add(req);
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.CustomMissingRequiredBone,
                    DiagnosticSeverity.Error,
                    $"Required canonical joint '{req}' is neither mapped nor explicitly declared absent in mapping '{mapping.Name}'.",
                    req));
            }
        }

        // Report missing optional body joints (Info, matching VrmAdapter / MixamoAdapter).
        for (var i = 0; i < CustomSkeletonMapping.OptionalBodyJoints.Count; i++)
        {
            var opt = CustomSkeletonMapping.OptionalBodyJoints[i];
            if (!mappedBones.ContainsKey(opt) && !absentSet.Contains(opt))
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.CustomMissingOptionalBone,
                    DiagnosticSeverity.Info,
                    $"Optional canonical joint '{opt}' is absent from mapping '{mapping.Name}'.",
                    opt));
            }
        }

        // Record unmapped source skeleton bones (retained as structural intermediates).
        if (skeleton is not null && skeleton.Bones is not null)
        {
            for (var i = 0; i < skeleton.Bones.Count; i++)
            {
                var b = skeleton.Bones[i];
                if (b is null || string.IsNullOrWhiteSpace(b.Name))
                {
                    continue;
                }

                var trimmed = b.Name.Trim();
                if (!mappedSourceKeys.Contains(trimmed))
                {
                    unmappedSourceBones.Add(trimmed);
                }
            }
        }

        var isValid = !diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error);
        return new CustomSkeletonValidationResult(
            isValid,
            diagnostics,
            mappedBones,
            missingRequired,
            explicitlyAbsent,
            missingSourceBones,
            duplicateTargets,
            unmappedSourceBones);
    }

    /// <summary>
    /// Validates <paramref name="mapping"/> against <paramref name="skeleton"/>, converts the rest
    /// hierarchy into canonical glTF space and metres, folds intervening unmapped bones, optionally
    /// normalizes non-T-pose limbs, and returns a <see cref="CustomSkeletonRig"/>.
    /// </summary>
    public static CustomSkeletonRig BuildRig(
        CustomSkeletonInput skeleton,
        CustomSkeletonMapping mapping)
        => BuildRig(skeleton, mapping, mappingOverride: null);

    /// <summary>
    /// Applies an optional manual <see cref="BoneMappingOverride"/> on top of <paramref name="mapping"/>,
    /// validates against <paramref name="skeleton"/>, builds the canonical <see cref="Skeleton"/>,
    /// and returns a <see cref="CustomSkeletonRig"/> carrying all override and validation diagnostics.
    /// </summary>
    public static CustomSkeletonRig BuildRig(
        CustomSkeletonInput skeleton,
        CustomSkeletonMapping mapping,
        BoneMappingOverride? mappingOverride)
    {
        Guard.NotNull(skeleton);
        Guard.NotNull(mapping);

        var name = !string.IsNullOrWhiteSpace(skeleton.Name)
            ? skeleton.Name.Trim()
            : (!string.IsNullOrWhiteSpace(mapping.Name) ? mapping.Name.Trim() : "CustomSkeleton");

        var effectiveMapping = mapping;
        IReadOnlyList<Diagnostic> overrideDiags = Array.Empty<Diagnostic>();
        if (mappingOverride is not null && !mappingOverride.IsEmpty)
        {
            effectiveMapping = mapping.WithOverride(mappingOverride, out overrideDiags, skeleton);
            if (overrideDiags.Any(d => d.Severity == DiagnosticSeverity.Error))
            {
                var failedValidation = new CustomSkeletonValidationResult(
                    false,
                    overrideDiags,
                    new Dictionary<HumanoidJoint, string>(),
                    Array.Empty<HumanoidJoint>(),
                    Array.Empty<HumanoidJoint>(),
                    Array.Empty<string>(),
                    Array.Empty<HumanoidJoint>(),
                    Array.Empty<string>());
                return InvalidRig(name, mapping, failedValidation, new List<Diagnostic>(overrideDiags));
            }
        }

        var validation = ValidateMapping(effectiveMapping, skeleton);
        var diagnostics = new List<Diagnostic>(overrideDiags.Count + validation.Diagnostics.Count);
        diagnostics.AddRange(overrideDiags);
        diagnostics.AddRange(validation.Diagnostics);

        if (!validation.IsValid)
        {
            return InvalidRig(name, effectiveMapping, validation, diagnostics);
        }

        mapping = effectiveMapping;

        var comparer = mapping.CaseSensitive ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;
        var inputCount = skeleton.Bones.Count;
        var indexByName = new Dictionary<string, int>(inputCount, comparer);

        for (var i = 0; i < inputCount; i++)
        {
            var bone = skeleton.Bones[i];
            var trimmed = bone.Name.Trim();
            indexByName[trimmed] = i;

            if (!IsFinite(bone.LocalRestPosition) || !IsValidRotation(bone.LocalRestRotation))
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.CustomInvalidHierarchy,
                    DiagnosticSeverity.Error,
                    $"Custom skeleton bone '{trimmed}' has a non-finite rest position or degenerate rest rotation."));
                return InvalidRig(name, mapping, validation, diagnostics);
            }
        }

        // Resolve parent indices and topologically sort (parents before children), detecting cycles.
        var rawParents = new int[inputCount];
        for (var i = 0; i < inputCount; i++)
        {
            var parentName = skeleton.Bones[i].ParentName;
            if (string.IsNullOrWhiteSpace(parentName))
            {
                rawParents[i] = -1;
            }
            else if (!indexByName.TryGetValue(parentName.Trim(), out var parentIndex))
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.CustomInvalidHierarchy,
                    DiagnosticSeverity.Error,
                    $"Custom skeleton bone '{skeleton.Bones[i].Name}' references missing parent '{parentName}'."));
                return InvalidRig(name, mapping, validation, diagnostics);
            }
            else if (parentIndex == i)
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.CustomInvalidHierarchy,
                    DiagnosticSeverity.Error,
                    $"Custom skeleton bone '{skeleton.Bones[i].Name}' cannot be its own parent."));
                return InvalidRig(name, mapping, validation, diagnostics);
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
                DiagnosticCodes.CustomInvalidHierarchy,
                DiagnosticSeverity.Error,
                $"Custom skeleton '{name}' hierarchy contains a parent cycle."));
            return InvalidRig(name, mapping, validation, diagnostics);
        }

        var oldToNew = new int[inputCount];
        var names = new string[inputCount];
        var parentIndices = new int[inputCount];
        var localPos = new Vector3[inputCount];
        var localRot = new Quaternion[inputCount];

        for (var n = 0; n < inputCount; n++)
        {
            oldToNew[topoOrder[n]] = n;
        }

        for (var n = 0; n < inputCount; n++)
        {
            var src = skeleton.Bones[topoOrder[n]];
            var pOld = rawParents[topoOrder[n]];
            var pNew = pOld < 0 ? -1 : oldToNew[pOld];

            names[n] = src.Name.Trim();
            parentIndices[n] = pNew;
            localPos[n] = ConvertPositionToCanonical(src.LocalRestPosition, mapping.UnitScale, mapping.CoordinateSpace, isRoot: pNew < 0);
            localRot[n] = ConvertRotationToCanonical(src.LocalRestRotation, mapping.CoordinateSpace, isRoot: pNew < 0);
        }

        // Bind mapped canonical joints onto topological node indices.
        var boneNameToJoint = new Dictionary<string, HumanoidJoint>(validation.MappedBones.Count, comparer);
        foreach (var kv in validation.MappedBones)
        {
            boneNameToJoint[kv.Value] = kv.Key;
        }

        var nodeToJoint = new HumanoidJoint?[inputCount];
        var jointToNode = new Dictionary<HumanoidJoint, int>(validation.MappedBones.Count);
        for (var n = 0; n < inputCount; n++)
        {
            if (boneNameToJoint.TryGetValue(names[n], out var semantic))
            {
                nodeToJoint[n] = semantic;
                jointToNode[semantic] = n;
            }
        }

        // Evaluate world rest transforms across the complete source hierarchy.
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
                    DiagnosticCodes.CustomInvalidHierarchy,
                    DiagnosticSeverity.Error,
                    $"Mapped custom joint '{kv.Key}' ('{names[kv.Value]}') is not a descendant of Hips ('{names[hipsNode]}').",
                    kv.Key));
                return InvalidRig(name, mapping, validation, diagnostics);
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

        if (!(jointsArray[0].RestPosition.Y > 0f))
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.CustomInvalidHierarchy,
                DiagnosticSeverity.Error,
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Custom skeleton '{0}' has non-positive rest hip height ({1:F4} m).",
                    name,
                    jointsArray[0].RestPosition.Y),
                HumanoidJoint.Hips));
            return InvalidRig(name, mapping, validation, diagnostics);
        }

        if (mapping.NormalizeRestPose)
        {
            NormalizeRestPoseLimbs(jointsArray, mapping.RestPoseThresholdDegrees, diagnostics);
        }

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
        var canonicalSkeleton = new Skeleton(new SkeletonDefinition(name, jointsArray, 0, estimatedHeight));

        var hierarchy = new CustomRigHierarchy(
            names,
            parentIndices,
            localPos,
            localRot,
            hipsNode,
            canonicalNodes.ToArray(),
            worldPos[hipsNode]);

        return new CustomSkeletonRig(
            name,
            canonicalSkeleton,
            mapping,
            validation,
            validation.MappedBones,
            validation.UnmappedSourceBones,
            validation.ExplicitlyAbsentJoints,
            diagnostics,
            hierarchy);
    }

    /// <summary>
    /// Decodes a single <see cref="CustomSkeletonPose"/> into a canonical <see cref="Pose"/> on
    /// <see cref="CustomSkeletonRig.Skeleton"/>. Non-finite or zero-length inputs emit
    /// <see cref="DiagnosticCodes.CustomNonFinitePose"/> and return the rig's rest pose instead of
    /// crashing.
    /// </summary>
    public static Pose DecodePose(
        CustomSkeletonRig rig,
        CustomSkeletonPose pose,
        out IReadOnlyList<Diagnostic> diagnostics)
    {
        Guard.NotNull(rig);
        Guard.NotNull(pose);

        if (!rig.IsValid || rig.Skeleton is null || rig.Hierarchy is null)
        {
            throw new ArgumentException("CustomSkeletonRig must be valid before decoding poses.", nameof(rig));
        }

        var diagList = new List<Diagnostic>();
        diagnostics = diagList;

        var canonicalSkeleton = rig.Skeleton;
        var h = rig.Hierarchy;
        var nodeCount = h.Names.Length;
        var comparer = rig.Mapping.CaseSensitive ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;

        if (pose.HipsTranslation is { } rawHipsT && !IsFinite(rawHipsT))
        {
            diagList.Add(new Diagnostic(
                DiagnosticCodes.CustomNonFinitePose,
                DiagnosticSeverity.Error,
                "Custom skeleton pose contains a non-finite hips translation; rest pose returned.",
                HumanoidJoint.Hips));
            return BuildRestPoseWithPositions(canonicalSkeleton);
        }

        var nodeLocalRot = new Quaternion[nodeCount];
        for (var n = 0; n < nodeCount; n++)
        {
            if (TryGetPoseRotation(pose.LocalRotations, h.Names[n], comparer, out var srcRot))
            {
                if (!IsValidRotation(srcRot))
                {
                    diagList.Add(new Diagnostic(
                        DiagnosticCodes.CustomNonFinitePose,
                        DiagnosticSeverity.Error,
                        $"Custom skeleton pose contains a non-finite or zero-length rotation on bone '{h.Names[n]}'; rest pose returned."));
                    return BuildRestPoseWithPositions(canonicalSkeleton);
                }

                nodeLocalRot[n] = ConvertRotationToCanonical(srcRot, rig.Mapping.CoordinateSpace, isRoot: h.ParentIndices[n] < 0);
            }
            else
            {
                nodeLocalRot[n] = h.CanonicalLocalRestRotations[n];
            }
        }

        // Evaluate world transforms across the full source hierarchy (composing intermediate unmapped nodes).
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

        var rootTranslation = h.RawHipsRestWorldPosition;
        if (pose.HipsTranslation is { } hipsT)
        {
            var hipsParent = h.ParentIndices[h.HipsNodeIndex];
            var convertedT = ConvertPositionToCanonical(hipsT, rig.Mapping.UnitScale, rig.Mapping.CoordinateSpace, isRoot: hipsParent < 0);

            Vector3 worldHipsT;
            if (pose.RootMotionMode == CustomRootMotionMode.HipsDeltaFromRest)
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

            rootTranslation = pose.RootMotionMode == CustomRootMotionMode.InPlace
                ? new Vector3(h.RawHipsRestWorldPosition.X, worldHipsT.Y, h.RawHipsRestWorldPosition.Z)
                : worldHipsT;
        }

        var canonicalLocals = new Quaternion[canonicalSkeleton.Count];
        for (var j = 0; j < canonicalSkeleton.Count; j++)
        {
            var nodeIndex = h.CanonicalJointToNodeIndex[j];
            var parentCanonical = canonicalSkeleton.ParentOf(j);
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
        return canonicalPose.WithJointPositions(canonicalSkeleton.JointPositions(canonicalPose));
    }

    /// <summary>
    /// Decodes a <see cref="CustomSkeletonPose"/> into canonical space and transfers it onto
    /// <paramref name="target"/> via <see cref="RetargetCore.Transfer"/>.
    /// </summary>
    public static RetargetResult RetargetPose(CustomSkeletonRig rig, CustomSkeletonPose pose, Skeleton target)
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
    /// Decodes every frame of a <see cref="CustomSkeletonClip"/> into sign-continuous canonical
    /// poses on <see cref="CustomSkeletonRig.Skeleton"/> with clip-deduplicated diagnostics.
    /// </summary>
    public static IReadOnlyList<Pose> DecodeClip(
        CustomSkeletonRig rig,
        CustomSkeletonClip clip,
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
    /// Decodes every frame of a <see cref="CustomSkeletonClip"/> and transfers it onto
    /// <paramref name="target"/> with cross-frame quaternion sign continuity and clip-deduplicated
    /// diagnostics.
    /// </summary>
    public static IReadOnlyList<Pose> RetargetClip(
        CustomSkeletonRig rig,
        CustomSkeletonClip clip,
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
    /// Builds a synthetic non-VRM stylized biped skeleton (arbitrary custom bone names, an
    /// unmapped intermediate torso node, no toes/fingers/eyes/jaw, and optionally omitting
    /// <c>LeftHand</c> as an explicitly absent joint) together with its matching
    /// <see cref="CustomSkeletonMapping"/> for testing and documentation.
    /// </summary>
    public static CustomSkeletonInput CreateSyntheticStylizedBiped(
        out CustomSkeletonMapping mapping,
        bool omitLeftHand = false)
    {
        var bones = new List<CustomBoneDefinition>
        {
            new() { Name = "rig_origin", ParentName = null, LocalRestPosition = Vector3.Zero, LocalRestRotation = Quaternion.Identity },
            new() { Name = "pelvis_root", ParentName = "rig_origin", LocalRestPosition = new Vector3(0f, 0.92f, 0f) },
            new() { Name = "torso_low", ParentName = "pelvis_root", LocalRestPosition = new Vector3(0f, 0.14f, 0f) },
            new() { Name = "torso_helper", ParentName = "torso_low", LocalRestPosition = new Vector3(0f, 0.06f, 0f) },
            new() { Name = "torso_mid", ParentName = "torso_helper", LocalRestPosition = new Vector3(0f, 0.12f, 0f) },
            new() { Name = "neck_base", ParentName = "torso_mid", LocalRestPosition = new Vector3(0f, 0.16f, 0f) },
            new() { Name = "cranium", ParentName = "neck_base", LocalRestPosition = new Vector3(0f, 0.10f, 0f) },

            new() { Name = "l_clavicle", ParentName = "torso_mid", LocalRestPosition = new Vector3(0.06f, 0.12f, 0f) },
            new() { Name = "l_bicep", ParentName = "l_clavicle", LocalRestPosition = new Vector3(0.10f, 0f, 0f) },
            new() { Name = "l_forearm", ParentName = "l_bicep", LocalRestPosition = new Vector3(0.26f, 0f, 0f) },
            new() { Name = "r_clavicle", ParentName = "torso_mid", LocalRestPosition = new Vector3(-0.06f, 0.12f, 0f) },
            new() { Name = "r_bicep", ParentName = "r_clavicle", LocalRestPosition = new Vector3(-0.10f, 0f, 0f) },
            new() { Name = "r_forearm", ParentName = "r_bicep", LocalRestPosition = new Vector3(-0.26f, 0f, 0f) },
            new() { Name = "r_wrist", ParentName = "r_forearm", LocalRestPosition = new Vector3(-0.24f, 0f, 0f) },

            new() { Name = "l_thigh", ParentName = "pelvis_root", LocalRestPosition = new Vector3(0.10f, -0.04f, 0f) },
            new() { Name = "l_shin", ParentName = "l_thigh", LocalRestPosition = new Vector3(0f, -0.42f, 0f) },
            new() { Name = "l_ankle", ParentName = "l_shin", LocalRestPosition = new Vector3(0f, -0.40f, 0f) },
            new() { Name = "r_thigh", ParentName = "pelvis_root", LocalRestPosition = new Vector3(-0.10f, -0.04f, 0f) },
            new() { Name = "r_shin", ParentName = "r_thigh", LocalRestPosition = new Vector3(0f, -0.42f, 0f) },
            new() { Name = "r_ankle", ParentName = "r_shin", LocalRestPosition = new Vector3(0f, -0.40f, 0f) },
        };

        var boneMap = new Dictionary<string, HumanoidJoint>(StringComparer.OrdinalIgnoreCase)
        {
            { "pelvis_root", HumanoidJoint.Hips },
            { "torso_low", HumanoidJoint.Spine },
            { "torso_mid", HumanoidJoint.Chest },
            { "neck_base", HumanoidJoint.Neck },
            { "cranium", HumanoidJoint.Head },
            { "l_clavicle", HumanoidJoint.LeftShoulder },
            { "l_bicep", HumanoidJoint.LeftUpperArm },
            { "l_forearm", HumanoidJoint.LeftLowerArm },
            { "r_clavicle", HumanoidJoint.RightShoulder },
            { "r_bicep", HumanoidJoint.RightUpperArm },
            { "r_forearm", HumanoidJoint.RightLowerArm },
            { "r_wrist", HumanoidJoint.RightHand },
            { "l_thigh", HumanoidJoint.LeftUpperLeg },
            { "l_shin", HumanoidJoint.LeftLowerLeg },
            { "l_ankle", HumanoidJoint.LeftFoot },
            { "r_thigh", HumanoidJoint.RightUpperLeg },
            { "r_shin", HumanoidJoint.RightLowerLeg },
            { "r_ankle", HumanoidJoint.RightFoot },
        };

        var absent = new List<HumanoidJoint>
        {
            HumanoidJoint.UpperChest,
            HumanoidJoint.LeftToes,
            HumanoidJoint.RightToes,
        };

        if (!omitLeftHand)
        {
            bones.Add(new CustomBoneDefinition
            {
                Name = "l_wrist",
                ParentName = "l_forearm",
                LocalRestPosition = new Vector3(0.24f, 0f, 0f),
            });
            boneMap["l_wrist"] = HumanoidJoint.LeftHand;
        }
        else
        {
            absent.Add(HumanoidJoint.LeftHand);
        }

        mapping = new CustomSkeletonMapping
        {
            Name = omitLeftHand ? "SyntheticStylizedBipedPartial" : "SyntheticStylizedBiped",
            UnitScale = 1.0f,
            CoordinateSpace = CustomCoordinateSpace.RightHandedYUpZForward,
            CaseSensitive = false,
            NormalizeRestPose = true,
            RestPoseThresholdDegrees = CustomSkeletonMapping.DefaultRestPoseThresholdDegrees,
            BoneToJoint = boneMap,
            ExplicitlyAbsentJoints = absent,
        };

        return new CustomSkeletonInput
        {
            Name = mapping.Name,
            Bones = bones,
        };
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
                DiagnosticCodes.CustomRestPoseNormalized,
                DiagnosticSeverity.Warning,
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Custom skeleton rest pose is not a T-pose: '{0}' rests {1:0.0} deg from canonical T-pose and was normalized (threshold {2:0.0} deg).",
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
        CustomCoordinateSpace space,
        bool isRoot)
    {
        var scaled = src * unitScale;
        return space switch
        {
            CustomCoordinateSpace.RightHandedYUpZForward => scaled,
            CustomCoordinateSpace.RightHandedYUpNegZForward => isRoot
                ? new Vector3(-scaled.X, scaled.Y, -scaled.Z)
                : scaled,
            CustomCoordinateSpace.LeftHandedYUpZForward => new Vector3(-scaled.X, scaled.Y, scaled.Z),
            _ => scaled,
        };
    }

    private static Quaternion ConvertRotationToCanonical(
        Quaternion src,
        CustomCoordinateSpace space,
        bool isRoot)
    {
        var q = QuaternionMath.Normalize(src);
        return space switch
        {
            CustomCoordinateSpace.RightHandedYUpZForward => q,
            CustomCoordinateSpace.RightHandedYUpNegZForward => isRoot
                ? QuaternionMath.Multiply(RotateY180, q)
                : q,
            CustomCoordinateSpace.LeftHandedYUpZForward => QuaternionMath.Normalize(new Quaternion(q.X, -q.Y, -q.Z, q.W)),
            _ => q,
        };
    }

    private static bool TryGetPoseRotation(
        IReadOnlyDictionary<string, Quaternion>? rotations,
        string boneName,
        StringComparer comparer,
        out Quaternion value)
    {
        value = Quaternion.Identity;
        if (rotations is null || rotations.Count == 0)
        {
            return false;
        }

        if (rotations.TryGetValue(boneName, out value))
        {
            return true;
        }

        if (comparer == StringComparer.OrdinalIgnoreCase)
        {
            foreach (var kv in rotations)
            {
                if (comparer.Equals(kv.Key, boneName))
                {
                    value = kv.Value;
                    return true;
                }
            }
        }

        return false;
    }

    private static int[]? TopologicalSort(int count, int[] parents)
    {
        var state = new byte[count];
        var order = new List<int>(count);

        bool Visit(int idx)
        {
            if (state[idx] == 2)
            {
                return true;
            }

            if (state[idx] == 1)
            {
                return false;
            }

            state[idx] = 1;
            var p = parents[idx];
            if (p >= 0 && !Visit(p))
            {
                return false;
            }

            state[idx] = 2;
            order.Add(idx);
            return true;
        }

        for (var i = 0; i < count; i++)
        {
            if (!Visit(i))
            {
                return null;
            }
        }

        return order.ToArray();
    }

    private static bool IsDescendantOf(int node, int ancestor, int[] parents)
    {
        var cursor = parents[node];
        while (cursor >= 0)
        {
            if (cursor == ancestor)
            {
                return true;
            }

            cursor = parents[cursor];
        }

        return false;
    }

    private static int FindNearestMappedAncestor(int node, int[] parents, HumanoidJoint?[] nodeToJoint)
    {
        var cursor = parents[node];
        while (cursor >= 0)
        {
            if (nodeToJoint[cursor].HasValue)
            {
                return cursor;
            }

            cursor = parents[cursor];
        }

        return -1;
    }

    private static Pose BuildRestPoseWithPositions(Skeleton skeleton)
    {
        var rest = skeleton.RestPose();
        return rest.WithJointPositions(skeleton.JointPositions(rest));
    }

    private static CustomSkeletonRig InvalidRig(
        string name,
        CustomSkeletonMapping mapping,
        CustomSkeletonValidationResult validation,
        List<Diagnostic> diagnostics)
        => new(
            name,
            null,
            mapping,
            validation,
            validation.MappedBones,
            validation.UnmappedSourceBones,
            validation.ExplicitlyAbsentJoints,
            diagnostics,
            null);

    private static double AngleDegrees(Vector3 a, Vector3 b)
        => Math.Acos(Math.Clamp((double)Vector3.Dot(a, b), -1.0, 1.0)) * (180.0 / Math.PI);

    private static Quaternion FromTo(Vector3 from, Vector3 to)
    {
        var dot = Vector3.Dot(from, to);
        if (dot > 0.999999f)
        {
            return Quaternion.Identity;
        }

        if (dot < -0.999999f)
        {
            var ortho = MathF.Abs(from.X) < 0.9f ? Vector3.UnitX : Vector3.UnitY;
            var axis = Vector3.Normalize(Vector3.Cross(from, ortho));
            return new Quaternion(axis.X, axis.Y, axis.Z, 0f);
        }

        var cross = Vector3.Cross(from, to);
        return QuaternionMath.Normalize(new Quaternion(cross.X, cross.Y, cross.Z, 1f + dot));
    }

    private static bool IsFinite(Vector3 v)
        => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);

    private static bool IsValidRotation(Quaternion q)
        => float.IsFinite(q.X) && float.IsFinite(q.Y) && float.IsFinite(q.Z) && float.IsFinite(q.W)
            && q.LengthSquared() >= 1e-12f;

    private static void AggregateDiagnostic(
        List<ClipDiagnostic> list,
        Dictionary<(string Code, HumanoidJoint? Joint), int> index,
        Diagnostic diagnostic,
        int frame)
    {
        var key = (diagnostic.Code, diagnostic.Joint);
        if (index.TryGetValue(key, out var existingIdx))
        {
            var existing = list[existingIdx];
            list[existingIdx] = existing with { OccurrenceCount = existing.OccurrenceCount + 1 };
        }
        else
        {
            index[key] = list.Count;
            list.Add(ClipDiagnostic.FromDiagnostic(diagnostic, frame));
        }
    }
}
