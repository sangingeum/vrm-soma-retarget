using System.Globalization;
using System.Numerics;
using System.Text;
using VrmSomaRetarget.Bvh;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Mapping;
using VrmSomaRetarget.Mixamo;

namespace VrmSomaRetarget.Custom;

/// <summary>
/// Evidence source used by <see cref="AutoBoneMapper"/> to infer a bone-to-joint binding.
/// </summary>
public enum AutoBoneMappingSource
{
    /// <summary>Exact match against canonical VRM, Mixamo, BVH, or SOMA bone names.</summary>
    NameExact = 0,

    /// <summary>Normalized prefix/separator and synonym token match (e.g. Bip01, DEF-, thigh/calf/forearm).</summary>
    NameHeuristic = 1,

    /// <summary>Inferred purely from skeleton topology and rest-pose geometry (hips root, limb chains, X side).</summary>
    HierarchyAndRestPose = 2,

    /// <summary>Supported by both name matching and hierarchy/rest-pose verification.</summary>
    Combined = 3,
}

/// <summary>
/// Configuration options for <see cref="AutoBoneMapper.Infer"/>.
/// </summary>
public sealed class AutoBoneMappingOptions
{
    /// <summary>Default automatic bone-mapping options.</summary>
    public static AutoBoneMappingOptions Default { get; } = new();

    /// <summary>
    /// Optional explicit unit scale converting source positions to metres. When <c>null</c>
    /// (default), auto-detects centimetres (<c>0.01</c>) when raw rest hip height exceeds <c>10</c>
    /// units and metres (<c>1.0</c>) otherwise.
    /// </summary>
    public float? UnitScale { get; init; }

    /// <summary>
    /// Optional explicit coordinate-space convention. When <c>null</c> (default), detects
    /// mirrored left/right X handedness (<see cref="CustomCoordinateSpace.LeftHandedYUpZForward"/>)
    /// when side-named bones consistently place Left on <c>-X</c> and Right on <c>+X</c>,
    /// otherwise defaults to <see cref="CustomCoordinateSpace.RightHandedYUpZForward"/>.
    /// </summary>
    public CustomCoordinateSpace? CoordinateSpace { get; init; }

    /// <summary>
    /// Minimum confidence in <c>[0, 1]</c> required to accept an inferred joint binding. Candidates
    /// below this threshold are left unmapped and emit <see cref="DiagnosticCodes.AutoMapLowConfidence"/>.
    /// Default: <c>0.50</c>.
    /// </summary>
    public float MinimumConfidence { get; init; } = 0.50f;

    /// <summary>
    /// Minimum score separation required between the top two distinct candidate bones for a joint.
    /// When two candidates both pass <see cref="MinimumConfidence"/> within this margin, the joint
    /// is left unmapped and emits <see cref="DiagnosticCodes.AutoMapAmbiguousJoint"/>. Default: <c>0.08</c>.
    /// </summary>
    public float AmbiguityMargin { get; init; } = 0.08f;

    /// <summary>
    /// When <c>true</c> (default), uses hierarchy and rest-pose geometric cues (hips branching
    /// node, symmetric limb chains, limb lengths, and X-sign side disambiguation) alongside name
    /// heuristics.
    /// </summary>
    public bool UseHierarchyAndRestPoseCues { get; init; } = true;

    /// <summary>Propagated to the resulting <see cref="CustomSkeletonMapping.NormalizeRestPose"/>. Default: <c>true</c>.</summary>
    public bool NormalizeRestPose { get; init; } = true;

    /// <summary>Propagated to <see cref="CustomSkeletonMapping.RestPoseThresholdDegrees"/>. Default: <c>10.0</c>.</summary>
    public float RestPoseThresholdDegrees { get; init; } = CustomSkeletonMapping.DefaultRestPoseThresholdDegrees;
}

/// <summary>
/// One inferred canonical joint match produced by <see cref="AutoBoneMapper"/>, carrying its
/// confidence score, evidence source, and human-readable explanation.
/// </summary>
public sealed class InferredBoneMatch
{
    internal InferredBoneMatch(
        HumanoidJoint joint,
        string boneName,
        float confidence,
        AutoBoneMappingSource source,
        string reason)
    {
        Joint = joint;
        BoneName = boneName;
        Confidence = confidence;
        Source = source;
        Reason = reason;
    }

    /// <summary>The canonical humanoid joint inferred.</summary>
    public HumanoidJoint Joint { get; }

    /// <summary>The source skeleton bone name matched to <see cref="Joint"/>.</summary>
    public string BoneName { get; }

    /// <summary>Confidence score in <c>[0, 1]</c>.</summary>
    public float Confidence { get; }

    /// <summary>Which evidence source produced this match.</summary>
    public AutoBoneMappingSource Source { get; }

    /// <summary>Human-readable summary of why this bone was matched.</summary>
    public string Reason { get; }
}

/// <summary>
/// Inspectable, serialisable outcome of <see cref="AutoBoneMapper.Infer"/>: holds the generated
/// <see cref="CustomSkeletonMapping"/>, per-joint confidences and explanations, ambiguous or
/// missing required joints, and diagnostics. Feed into <see cref="CustomSkeletonAdapter.BuildRig(CustomSkeletonInput, CustomSkeletonMapping, BoneMappingOverride?)"/>
/// or apply a manual <see cref="BoneMappingOverride"/> via <see cref="WithManualOverride"/> to
/// recover from any ambiguous or incorrect inference.
/// </summary>
public sealed class AutoBoneMappingResult
{
    internal AutoBoneMappingResult(
        CustomSkeletonMapping mapping,
        IReadOnlyDictionary<HumanoidJoint, InferredBoneMatch> matches,
        IReadOnlyList<HumanoidJoint> ambiguousJoints,
        IReadOnlyList<HumanoidJoint> missingRequiredJoints,
        IReadOnlyList<string> unmappedBones,
        float detectedUnitScale,
        CustomCoordinateSpace detectedCoordinateSpace,
        IReadOnlyList<Diagnostic> diagnostics)
    {
        Mapping = mapping;
        Matches = matches;
        AmbiguousJoints = ambiguousJoints;
        MissingRequiredJoints = missingRequiredJoints;
        UnmappedBones = unmappedBones;
        DetectedUnitScale = detectedUnitScale;
        DetectedCoordinateSpace = detectedCoordinateSpace;
        Diagnostics = diagnostics;
    }

    /// <summary>Generated <see cref="CustomSkeletonMapping"/> ready to inspect, serialize, override, or pass to <see cref="CustomSkeletonAdapter"/>.</summary>
    public CustomSkeletonMapping Mapping { get; }

    /// <summary>Per-joint inferred matches with confidence scores, sources, and reasons.</summary>
    public IReadOnlyDictionary<HumanoidJoint, InferredBoneMatch> Matches { get; }

    /// <summary>Canonical joints left unmapped because multiple candidate bones tied within <see cref="AutoBoneMappingOptions.AmbiguityMargin"/>.</summary>
    public IReadOnlyList<HumanoidJoint> AmbiguousJoints { get; }

    /// <summary>Required humanoid joints that could not be inferred automatically.</summary>
    public IReadOnlyList<HumanoidJoint> MissingRequiredJoints { get; }

    /// <summary>Source skeleton bones not assigned to any canonical joint.</summary>
    public IReadOnlyList<string> UnmappedBones { get; }

    /// <summary>Detected or configured scale converting source coordinates to metres.</summary>
    public float DetectedUnitScale { get; }

    /// <summary>Detected or configured coordinate space of the source skeleton.</summary>
    public CustomCoordinateSpace DetectedCoordinateSpace { get; }

    /// <summary>Diagnostics recorded during inference (ambiguities, low confidence, missing required joints, mirrored handedness).</summary>
    public IReadOnlyList<Diagnostic> Diagnostics { get; }

    /// <summary>True when all 15 required humanoid joints were inferred with zero error diagnostics.</summary>
    public bool IsComplete => MissingRequiredJoints.Count == 0 && !Diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error);

    /// <summary>Serializes the inferred <see cref="Mapping"/> using the versioned <c>custom-skeleton-mapping/1</c> JSON schema.</summary>
    public string ToJson() => Mapping.ToJson();

    /// <summary>Exports the inferred bone bindings as a versioned <see cref="BoneMappingOverride"/> (<c>bone-mapping-override/1</c>).</summary>
    public BoneMappingOverride ToOverride()
        => new()
        {
            Name = Mapping.Name,
            CaseSensitive = Mapping.CaseSensitive,
            Overrides = new Dictionary<string, HumanoidJoint>(Mapping.BoneToJoint, Mapping.CaseSensitive ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase),
            AbsentJoints = Mapping.ExplicitlyAbsentJoints.ToArray(),
        };

    /// <summary>
    /// Applies a manual <see cref="BoneMappingOverride"/> on top of <see cref="Mapping"/> to fix
    /// any ambiguous, missing, or misinferred joint.
    /// </summary>
    public CustomSkeletonMapping WithManualOverride(
        BoneMappingOverride manualOverride,
        out IReadOnlyList<Diagnostic> diagnostics,
        CustomSkeletonInput? skeleton = null)
        => Mapping.WithOverride(manualOverride, out diagnostics, skeleton);
}

/// <summary>
/// Infers a <see cref="CustomSkeletonMapping"/> automatically from an arbitrary skeleton's bone
/// names, parent hierarchy, and rest-pose geometry, reporting per-joint confidences and leaving
/// ambiguous or low-confidence joints unmapped rather than guessing silently.
/// </summary>
public static class AutoBoneMapper
{
    private enum BoneSide
    {
        None = 0,
        Left = 1,
        Right = 2,
    }

    private sealed class Candidate
    {
        public Candidate(int boneIndex, string boneName, HumanoidJoint joint, float score, AutoBoneMappingSource source, string reason)
        {
            BoneIndex = boneIndex;
            BoneName = boneName;
            Joint = joint;
            Score = score;
            Source = source;
            Reason = reason;
        }

        public int BoneIndex { get; }
        public string BoneName { get; }
        public HumanoidJoint Joint { get; }
        public float Score { get; set; }
        public AutoBoneMappingSource Source { get; set; }
        public string Reason { get; set; }
    }

    private static readonly string[] KnownPrefixes =
    {
        "valvebiped.bip01_",
        "valvebiped.bip01 ",
        "valvebiped.",
        "mixamorig_",
        "cc_base_",
        "bip001_",
        "bip001 ",
        "bip001",
        "bip01_",
        "bip01 ",
        "bip01",
        "def-",
        "def_",
        "org-",
        "org_",
        "mch-",
        "mch_",
        "sk_",
        "bn_",
        "jnt_",
        "bone_",
        "j_bip_c_",
        "j_bip_",
    };

    /// <summary>
    /// Infers a canonical humanoid mapping for <paramref name="skeleton"/> using name normalization
    /// and synonym heuristics combined with hierarchy and rest-pose geometric cues.
    /// </summary>
    public static AutoBoneMappingResult Infer(
        CustomSkeletonInput skeleton,
        AutoBoneMappingOptions? options = null)
    {
        Guard.NotNull(skeleton);

        var opts = options ?? AutoBoneMappingOptions.Default;
        var diagnostics = new List<Diagnostic>();
        var name = string.IsNullOrWhiteSpace(skeleton.Name) ? "AutoMappedSkeleton" : skeleton.Name.Trim();

        if (skeleton.Bones is null || skeleton.Bones.Count == 0)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.CustomInvalidHierarchy,
                DiagnosticSeverity.Error,
                "Cannot infer bone mapping: skeleton contains no bones."));
            return EmptyResult(name, opts, diagnostics);
        }

        // Index bones and topologically sort.
        var count = skeleton.Bones.Count;
        var indexByName = new Dictionary<string, int>(count, StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < count; i++)
        {
            var b = skeleton.Bones[i];
            if (b is null || string.IsNullOrWhiteSpace(b.Name))
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.CustomInvalidHierarchy,
                    DiagnosticSeverity.Error,
                    $"Skeleton bone at index {i} is null or has an empty name."));
                return EmptyResult(name, opts, diagnostics);
            }

            var trimmed = b.Name.Trim();
            if (!indexByName.TryAdd(trimmed, i))
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.CustomInvalidHierarchy,
                    DiagnosticSeverity.Error,
                    $"Duplicate bone name '{trimmed}' in skeleton '{name}'."));
                return EmptyResult(name, opts, diagnostics);
            }
        }

        var rawParents = new int[count];
        for (var i = 0; i < count; i++)
        {
            var parentName = skeleton.Bones[i].ParentName;
            if (string.IsNullOrWhiteSpace(parentName))
            {
                rawParents[i] = -1;
            }
            else if (!indexByName.TryGetValue(parentName.Trim(), out var pIdx) || pIdx == i)
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.CustomInvalidHierarchy,
                    DiagnosticSeverity.Error,
                    $"Skeleton bone '{skeleton.Bones[i].Name}' references invalid parent '{parentName}'."));
                return EmptyResult(name, opts, diagnostics);
            }
            else
            {
                rawParents[i] = pIdx;
            }
        }

        var topo = TopologicalSort(count, rawParents);
        if (topo is null)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.CustomInvalidHierarchy,
                DiagnosticSeverity.Error,
                $"Skeleton '{name}' hierarchy contains a parent cycle."));
            return EmptyResult(name, opts, diagnostics);
        }

        var oldToNew = new int[count];
        for (var n = 0; n < count; n++)
        {
            oldToNew[topo[n]] = n;
        }

        var boneNames = new string[count];
        var parents = new int[count];
        var children = new List<int>[count];
        var worldPos = new Vector3[count];
        var worldRot = new Quaternion[count];
        var isEndMarker = new bool[count];

        for (var n = 0; n < count; n++)
        {
            children[n] = new List<int>();
        }

        for (var n = 0; n < count; n++)
        {
            var src = skeleton.Bones[topo[n]];
            var pOld = rawParents[topo[n]];
            var pNew = pOld < 0 ? -1 : oldToNew[pOld];
            boneNames[n] = src.Name.Trim();
            parents[n] = pNew;
            if (pNew >= 0)
            {
                children[pNew].Add(n);
            }

            var localRot = QuaternionMath.Normalize(src.LocalRestRotation);
            if (pNew < 0)
            {
                worldRot[n] = localRot;
                worldPos[n] = src.LocalRestPosition;
            }
            else
            {
                worldRot[n] = QuaternionMath.Multiply(worldRot[pNew], localRot);
                worldPos[n] = worldPos[pNew] + QuaternionMath.Rotate(src.LocalRestPosition, worldRot[pNew]);
            }

            isEndMarker[n] = IsEndMarkerName(boneNames[n]);
        }

        // Context flags for disambiguating SOMA vs Mixamo/Bip01 naming conventions.
        var hasBareSpine = false;
        var hasSomaShin = false;
        for (var n = 0; n < count; n++)
        {
            var (_, core) = TokenizeAndExtractSide(boneNames[n]);
            if (core == "spine")
            {
                hasBareSpine = true;
            }

            if (core == "shin" || core == "calf")
            {
                hasSomaShin = true;
            }
        }

        // Stage 1: Name heuristics per bone.
        var candidatesByJoint = new Dictionary<HumanoidJoint, List<Candidate>>();
        var bestNameMatchByBone = new Dictionary<int, Candidate>();
        var nameSideByBone = new BoneSide[count];

        void AddOrBoostCandidate(int boneIdx, HumanoidJoint joint, float score, AutoBoneMappingSource source, string reason)
        {
            if (!candidatesByJoint.TryGetValue(joint, out var list))
            {
                list = new List<Candidate>();
                candidatesByJoint[joint] = list;
            }

            for (var i = 0; i < list.Count; i++)
            {
                if (list[i].BoneIndex == boneIdx)
                {
                    var existing = list[i];
                    var combinedScore = Math.Min(0.99f, Math.Max(existing.Score, score) + 0.08f);
                    existing.Score = combinedScore;
                    existing.Source = AutoBoneMappingSource.Combined;
                    existing.Reason = existing.Reason + "; " + reason;
                    return;
                }
            }

            list.Add(new Candidate(boneIdx, boneNames[boneIdx], joint, score, source, reason));
        }

        for (var n = 0; n < count; n++)
        {
            if (isEndMarker[n])
            {
                continue;
            }

            var (side, _) = TokenizeAndExtractSide(boneNames[n]);
            nameSideByBone[n] = side;

            if (TryMatchByName(boneNames[n], n, parents, children, boneNames, hasBareSpine, hasSomaShin, out var joint, out var score, out var source, out var reason))
            {
                var cand = new Candidate(n, boneNames[n], joint, score, source, reason);
                bestNameMatchByBone[n] = cand;
                AddOrBoostCandidate(n, joint, score, source, reason);
            }
        }

        // Stage 2: Detect coordinate space (mirrored X handedness) and unit scale.
        var minY = float.PositiveInfinity;
        var maxY = float.NegativeInfinity;
        for (var n = 0; n < count; n++)
        {
            if (worldPos[n].Y < minY)
            {
                minY = worldPos[n].Y;
            }

            if (worldPos[n].Y > maxY)
            {
                maxY = worldPos[n].Y;
            }
        }

        var spanY = Math.Max(1e-4f, maxY - minY);
        var detectedCoordSpace = DetectCoordinateSpace(
            opts.CoordinateSpace,
            count,
            nameSideByBone,
            worldPos,
            spanY,
            diagnostics);

        var leftXSign = detectedCoordSpace == CustomCoordinateSpace.RightHandedYUpZForward ? 1f : -1f;

        // Stage 3: Hierarchy & rest-pose structural cues.
        var structuralHipsIdx = -1;
        if (opts.UseHierarchyAndRestPoseCues)
        {
            structuralHipsIdx = ApplyHierarchyAndRestPoseCues(
                count,
                boneNames,
                parents,
                children,
                worldPos,
                isEndMarker,
                leftXSign,
                spanY,
                bestNameMatchByBone,
                AddOrBoostCandidate);
        }

        // Detect unit scale from best hips candidate Y (or total skeleton spanY).
        var rawHipsY = spanY * 0.55f;
        if (candidatesByJoint.TryGetValue(HumanoidJoint.Hips, out var hipsCands) && hipsCands.Count > 0)
        {
            var topHips = hipsCands.OrderByDescending(c => c.Score).ThenBy(c => c.BoneIndex).First();
            rawHipsY = Math.Abs(worldPos[topHips.BoneIndex].Y);
        }
        else if (structuralHipsIdx >= 0)
        {
            rawHipsY = Math.Abs(worldPos[structuralHipsIdx].Y);
        }

        var detectedUnitScale = opts.UnitScale ?? (rawHipsY > 10f ? 0.01f : 1.0f);

        // Stage 4: Deterministic conflict-free assignment with explicit ambiguity & low-confidence checks.
        var matches = new Dictionary<HumanoidJoint, InferredBoneMatch>();
        var ambiguousJoints = new List<HumanoidJoint>();
        var claimedBones = new HashSet<int>();

        // Process joints sorted by their top candidate's confidence descending (tie-break by enum order)
        // so high-confidence exact matches claim their bones before weaker heuristic/structural candidates.
        var jointOrder = candidatesByJoint.Keys
            .OrderByDescending(j => candidatesByJoint[j].Max(c => c.Score))
            .ThenBy(j => (int)j)
            .ToList();

        for (var idx = 0; idx < jointOrder.Count; idx++)
        {
            var joint = jointOrder[idx];
            var sorted = candidatesByJoint[joint]
                .Where(c => !claimedBones.Contains(c.BoneIndex))
                .OrderByDescending(c => c.Score)
                .ThenBy(c => c.BoneIndex)
                .ToList();

            if (sorted.Count == 0)
            {
                continue;
            }

            var top1 = sorted[0];
            if (top1.Score < opts.MinimumConfidence)
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.AutoMapLowConfidence,
                    DiagnosticSeverity.Warning,
                    string.Format(
                        CultureInfo.InvariantCulture,
                        "Best candidate '{0}' for canonical joint '{1}' had confidence {2:F2} below minimum {3:F2}; left unmapped.",
                        top1.BoneName,
                        joint,
                        top1.Score,
                        opts.MinimumConfidence),
                    joint));
                continue;
            }

            if (sorted.Count > 1)
            {
                var top2 = sorted[1];
                if (top2.Score >= opts.MinimumConfidence && (top1.Score - top2.Score) < opts.AmbiguityMargin)
                {
                    ambiguousJoints.Add(joint);
                    diagnostics.Add(new Diagnostic(
                        DiagnosticCodes.AutoMapAmbiguousJoint,
                        DiagnosticSeverity.Warning,
                        string.Format(
                            CultureInfo.InvariantCulture,
                            "Ambiguous automatic mapping for '{0}': '{1}' ({2:F2}) and '{3}' ({4:F2}) are within margin {5:F2}; left unmapped (resolve via BoneMappingOverride).",
                            joint,
                            top1.BoneName,
                            top1.Score,
                            top2.BoneName,
                            top2.Score,
                            opts.AmbiguityMargin),
                        joint));
                    continue;
                }
            }

            claimedBones.Add(top1.BoneIndex);
            matches[joint] = new InferredBoneMatch(
                joint,
                top1.BoneName,
                Math.Clamp(top1.Score, 0f, 1f),
                top1.Source,
                top1.Reason);
        }

        ambiguousJoints.Sort((a, b) => ((int)a).CompareTo((int)b));

        // Stage 5: Check required humanoid joints and collect unmapped bones.
        var missingRequired = new List<HumanoidJoint>();
        for (var i = 0; i < CustomSkeletonMapping.RequiredJoints.Count; i++)
        {
            var req = CustomSkeletonMapping.RequiredJoints[i];
            if (!matches.ContainsKey(req))
            {
                missingRequired.Add(req);
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.AutoMapMissingRequiredJoint,
                    DiagnosticSeverity.Warning,
                    $"Required canonical joint '{req}' could not be inferred automatically; supply a BoneMappingOverride to assign a bone or mark it intentionally absent.",
                    req));
            }
        }

        var boneToJoint = new Dictionary<string, HumanoidJoint>(matches.Count, StringComparer.OrdinalIgnoreCase);
        foreach (var kv in matches.OrderBy(p => (int)p.Key))
        {
            boneToJoint[kv.Value.BoneName] = kv.Key;
        }

        var unmappedBones = new List<string>();
        for (var n = 0; n < count; n++)
        {
            if (!claimedBones.Contains(n))
            {
                unmappedBones.Add(boneNames[n]);
            }
        }

        var mapping = new CustomSkeletonMapping
        {
            Name = name,
            UnitScale = detectedUnitScale,
            CoordinateSpace = detectedCoordSpace,
            CaseSensitive = false,
            NormalizeRestPose = opts.NormalizeRestPose,
            RestPoseThresholdDegrees = opts.RestPoseThresholdDegrees,
            BoneToJoint = boneToJoint,
            ExplicitlyAbsentJoints = Array.Empty<HumanoidJoint>(),
        };

        return new AutoBoneMappingResult(
            mapping,
            matches,
            ambiguousJoints,
            missingRequired,
            unmappedBones,
            detectedUnitScale,
            detectedCoordSpace,
            diagnostics);
    }

    /// <summary>
    /// Converts a parsed <see cref="BvhDocument"/> hierarchy into a <see cref="CustomSkeletonInput"/>
    /// and runs <see cref="Infer"/> on it.
    /// </summary>
    public static AutoBoneMappingResult InferFromBvh(BvhDocument document, AutoBoneMappingOptions? options = null)
    {
        Guard.NotNull(document);
        var bones = new List<CustomBoneDefinition>(document.Joints.Count);
        for (var i = 0; i < document.Joints.Count; i++)
        {
            var j = document.Joints[i];
            if (j.IsEndSite)
            {
                continue;
            }

            var parentName = j.ParentIndex >= 0 ? document.Joints[j.ParentIndex].Name : null;
            bones.Add(new CustomBoneDefinition
            {
                Name = j.Name,
                ParentName = parentName,
                LocalRestPosition = j.Offset,
                LocalRestRotation = Quaternion.Identity,
            });
        }

        return Infer(new CustomSkeletonInput { Name = document.Name, Bones = bones }, options);
    }

    /// <summary>
    /// Converts a <see cref="MixamoSkeletonInput"/> into a <see cref="CustomSkeletonInput"/> and
    /// runs <see cref="Infer"/> on it.
    /// </summary>
    public static AutoBoneMappingResult InferFromMixamo(MixamoSkeletonInput skeleton, AutoBoneMappingOptions? options = null)
    {
        Guard.NotNull(skeleton);
        var bones = new List<CustomBoneDefinition>(skeleton.Bones.Count);
        for (var i = 0; i < skeleton.Bones.Count; i++)
        {
            var b = skeleton.Bones[i];
            bones.Add(new CustomBoneDefinition
            {
                Name = b.Name,
                ParentName = b.ParentName,
                LocalRestPosition = b.LocalRestPosition,
                LocalRestRotation = b.LocalRestRotation,
            });
        }

        var effectiveOptions = options ?? new AutoBoneMappingOptions
        {
            UnitScale = skeleton.UnitScale,
            CoordinateSpace = skeleton.CoordinateSpace switch
            {
                MixamoCoordinateSpace.RightHandedYUpNegZForward => CustomCoordinateSpace.RightHandedYUpNegZForward,
                MixamoCoordinateSpace.LeftHandedYUpZForward => CustomCoordinateSpace.LeftHandedYUpZForward,
                _ => CustomCoordinateSpace.RightHandedYUpZForward,
            },
            NormalizeRestPose = skeleton.NormalizeRestPose,
            RestPoseThresholdDegrees = skeleton.RestPoseThresholdDegrees,
        };

        return Infer(new CustomSkeletonInput { Name = skeleton.Name, Bones = bones }, effectiveOptions);
    }

    private static CustomCoordinateSpace DetectCoordinateSpace(
        CustomCoordinateSpace? explicitSpace,
        int count,
        BoneSide[] nameSideByBone,
        Vector3[] worldPos,
        float spanY,
        List<Diagnostic> diagnostics)
    {
        if (explicitSpace is { } space)
        {
            return space;
        }

        var eps = spanY * 0.02f;
        var leftSumX = 0f;
        var leftCount = 0;
        var rightSumX = 0f;
        var rightCount = 0;

        for (var n = 0; n < count; n++)
        {
            if (Math.Abs(worldPos[n].X) <= eps)
            {
                continue;
            }

            if (nameSideByBone[n] == BoneSide.Left)
            {
                leftSumX += worldPos[n].X;
                leftCount++;
            }
            else if (nameSideByBone[n] == BoneSide.Right)
            {
                rightSumX += worldPos[n].X;
                rightCount++;
            }
        }

        if (leftCount >= 2 && rightCount >= 2)
        {
            var leftMean = leftSumX / leftCount;
            var rightMean = rightSumX / rightCount;
            if (leftMean < -eps && rightMean > eps)
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.AutoMapMirroredHandedness,
                    DiagnosticSeverity.Info,
                    string.Format(
                        CultureInfo.InvariantCulture,
                        "Detected mirrored X-axis handedness (Left-named bones average X={0:F3}, Right-named bones average X={1:F3}); selected LeftHandedYUpZForward.",
                        leftMean,
                        rightMean)));
                return CustomCoordinateSpace.LeftHandedYUpZForward;
            }
        }

        return CustomCoordinateSpace.RightHandedYUpZForward;
    }

    private static int ApplyHierarchyAndRestPoseCues(
        int count,
        string[] boneNames,
        int[] parents,
        List<int>[] children,
        Vector3[] worldPos,
        bool[] isEndMarker,
        float leftXSign,
        float spanY,
        Dictionary<int, Candidate> bestNameMatchByBone,
        Action<int, HumanoidJoint, float, AutoBoneMappingSource, string> addOrBoost)
    {
        bool CanStructurallyPropose(int boneIdx, HumanoidJoint target)
        {
            if (!bestNameMatchByBone.TryGetValue(boneIdx, out var named))
            {
                return true;
            }

            return named.Joint == target || named.Score < 0.75f;
        }

        // Compute subtree minY/maxY for every node.
        var subtreeMinY = new float[count];
        var subtreeMaxY = new float[count];
        for (var n = count - 1; n >= 0; n--)
        {
            var lo = worldPos[n].Y;
            var hi = worldPos[n].Y;
            foreach (var c in children[n])
            {
                if (subtreeMinY[c] < lo)
                {
                    lo = subtreeMinY[c];
                }

                if (subtreeMaxY[c] > hi)
                {
                    hi = subtreeMaxY[c];
                }
            }

            subtreeMinY[n] = lo;
            subtreeMaxY[n] = hi;
        }

        // 1. Identify Hips branching node: lowest node with >= 2 downward subtrees and >= 1 upward subtree.
        var hipsIdx = -1;
        var bestHipsScore = float.NegativeInfinity;
        for (var n = 0; n < count; n++)
        {
            if (isEndMarker[n] || children[n].Count < 2)
            {
                continue;
            }

            var downCount = 0;
            var upCount = 0;
            foreach (var c in children[n])
            {
                if (subtreeMinY[c] < worldPos[n].Y - spanY * 0.20f)
                {
                    downCount++;
                }

                if (subtreeMaxY[c] > worldPos[n].Y + spanY * 0.20f)
                {
                    upCount++;
                }
            }

            if (downCount >= 2 && upCount >= 1)
            {
                // Prefer deeper node closest to the actual pelvis fork (not an outer Armature origin).
                var score = 10f + n * 0.001f - Math.Abs(worldPos[n].X);
                if (score > bestHipsScore)
                {
                    bestHipsScore = score;
                    hipsIdx = n;
                }
            }
        }

        if (hipsIdx < 0)
        {
            return -1;
        }

        if (CanStructurallyPropose(hipsIdx, HumanoidJoint.Hips))
        {
            addOrBoost(hipsIdx, HumanoidJoint.Hips, 0.78f, AutoBoneMappingSource.HierarchyAndRestPose, "pelvis branching root (>=2 downward leg subtrees + upward trunk)");
        }

        // Partition Hips's direct children into leg subtrees (downward) and trunk subtree (upward).
        var legRoots = new List<int>();
        var trunkRoot = -1;
        var bestTrunkMaxY = float.NegativeInfinity;

        foreach (var c in children[hipsIdx])
        {
            var goesDown = subtreeMinY[c] < worldPos[hipsIdx].Y - spanY * 0.20f;
            var goesUp = subtreeMaxY[c] > worldPos[hipsIdx].Y + spanY * 0.20f;
            if (goesUp && !goesDown && subtreeMaxY[c] > bestTrunkMaxY)
            {
                bestTrunkMaxY = subtreeMaxY[c];
                trunkRoot = c;
            }
            else if (goesDown)
            {
                legRoots.Add(c);
            }
        }

        // 2. Symmetric leg chains (longer lower chains descending from Hips).
        if (legRoots.Count >= 2)
        {
            var rankedLegs = legRoots
                .Select(r => (Root: r, Drop: worldPos[hipsIdx].Y - subtreeMinY[r], MeanX: ComputeSubtreeMeanX(r, children, worldPos, isEndMarker)))
                .OrderByDescending(x => x.Drop)
                .Take(2)
                .OrderByDescending(x => x.MeanX * leftXSign)
                .ToList();

            AssignLegChain(rankedLegs[0].Root, isLeft: true, children, worldPos, isEndMarker, CanStructurallyPropose, addOrBoost);
            AssignLegChain(rankedLegs[1].Root, isLeft: false, children, worldPos, isEndMarker, CanStructurallyPropose, addOrBoost);
        }

        // 3. Upward central trunk -> chest fork -> neck/head + symmetric arm chains.
        if (trunkRoot >= 0)
        {
            var trunkChain = new List<int>();
            var cursor = trunkRoot;
            var chestFork = -1;
            var armRoots = new List<int>();

            while (cursor >= 0 && !isEndMarker[cursor])
            {
                trunkChain.Add(cursor);
                var activeKids = children[cursor].Where(c => !isEndMarker[c]).ToList();
                if (activeKids.Count == 0)
                {
                    break;
                }

                // Check if two lateral opposite-X subtrees branch here (shoulders/arms).
                var lateralCandidates = activeKids
                    .Select(c => (Node: c, MeanX: ComputeSubtreeMeanX(c, children, worldPos, isEndMarker), Reach: ComputeMaxChainLength(c, children, worldPos, isEndMarker)))
                    .Where(x => Math.Abs(x.MeanX) > spanY * 0.04f)
                    .ToList();

                var hasPosX = lateralCandidates.Any(x => x.MeanX > spanY * 0.04f);
                var hasNegX = lateralCandidates.Any(x => x.MeanX < -spanY * 0.04f);
                if (hasPosX && hasNegX)
                {
                    chestFork = cursor;
                    var leftArmRoot = lateralCandidates
                        .Where(x => x.MeanX * leftXSign > 0f)
                        .OrderByDescending(x => x.Reach)
                        .First().Node;
                    var rightArmRoot = lateralCandidates
                        .Where(x => x.MeanX * leftXSign < 0f)
                        .OrderByDescending(x => x.Reach)
                        .First().Node;
                    armRoots.Add(leftArmRoot);
                    armRoots.Add(rightArmRoot);
                    break;
                }

                // Advance along the central highest child.
                cursor = activeKids
                    .OrderBy(c => Math.Abs(worldPos[c].X))
                    .ThenByDescending(c => subtreeMaxY[c])
                    .First();
            }

            // Assign Spine / Chest / UpperChest along trunkChain.
            if (trunkChain.Count == 1)
            {
                if (CanStructurallyPropose(trunkChain[0], HumanoidJoint.Spine))
                {
                    addOrBoost(trunkChain[0], HumanoidJoint.Spine, 0.72f, AutoBoneMappingSource.HierarchyAndRestPose, "trunk node above Hips");
                }
            }
            else if (trunkChain.Count == 2)
            {
                if (CanStructurallyPropose(trunkChain[0], HumanoidJoint.Spine))
                {
                    addOrBoost(trunkChain[0], HumanoidJoint.Spine, 0.74f, AutoBoneMappingSource.HierarchyAndRestPose, "lower trunk node above Hips");
                }

                if (CanStructurallyPropose(trunkChain[1], HumanoidJoint.Chest))
                {
                    addOrBoost(trunkChain[1], HumanoidJoint.Chest, 0.74f, AutoBoneMappingSource.HierarchyAndRestPose, "upper trunk shoulder-branch node");
                }
            }
            else if (trunkChain.Count >= 3)
            {
                if (CanStructurallyPropose(trunkChain[0], HumanoidJoint.Spine))
                {
                    addOrBoost(trunkChain[0], HumanoidJoint.Spine, 0.74f, AutoBoneMappingSource.HierarchyAndRestPose, "lower trunk node above Hips");
                }

                var mid = trunkChain[trunkChain.Count / 2];
                if (CanStructurallyPropose(mid, HumanoidJoint.Chest))
                {
                    addOrBoost(mid, HumanoidJoint.Chest, 0.70f, AutoBoneMappingSource.HierarchyAndRestPose, "mid trunk node");
                }

                var top = trunkChain[^1];
                if (CanStructurallyPropose(top, HumanoidJoint.UpperChest))
                {
                    addOrBoost(top, HumanoidJoint.UpperChest, 0.72f, AutoBoneMappingSource.HierarchyAndRestPose, "upper trunk shoulder-branch node");
                }
            }

            if (chestFork >= 0)
            {
                // Arm chains.
                if (armRoots.Count == 2)
                {
                    AssignArmChain(armRoots[0], isLeft: true, children, worldPos, isEndMarker, CanStructurallyPropose, addOrBoost);
                    AssignArmChain(armRoots[1], isLeft: false, children, worldPos, isEndMarker, CanStructurallyPropose, addOrBoost);
                }

                // Neck -> Head central chain above chestFork (excluding armRoots).
                var headBranch = children[chestFork]
                    .Where(c => !isEndMarker[c] && !armRoots.Contains(c))
                    .OrderBy(c => Math.Abs(worldPos[c].X))
                    .ThenByDescending(c => subtreeMaxY[c])
                    .DefaultIfEmpty(-1)
                    .First();

                if (headBranch >= 0)
                {
                    var neckHeadChain = new List<int>();
                    var hc = headBranch;
                    while (hc >= 0 && !isEndMarker[hc])
                    {
                        neckHeadChain.Add(hc);
                        var centralKids = children[hc]
                            .Where(c => !isEndMarker[c] && Math.Abs(worldPos[c].X) <= spanY * 0.05f && worldPos[c].Y >= worldPos[hc].Y - 1e-4f)
                            .OrderByDescending(c => subtreeMaxY[c])
                            .ToList();
                        if (centralKids.Count == 0)
                        {
                            break;
                        }

                        hc = centralKids[0];
                    }

                    if (neckHeadChain.Count == 1)
                    {
                        if (CanStructurallyPropose(neckHeadChain[0], HumanoidJoint.Head))
                        {
                            addOrBoost(neckHeadChain[0], HumanoidJoint.Head, 0.74f, AutoBoneMappingSource.HierarchyAndRestPose, "top central node above chest");
                        }
                    }
                    else if (neckHeadChain.Count >= 2)
                    {
                        if (CanStructurallyPropose(neckHeadChain[0], HumanoidJoint.Neck))
                        {
                            addOrBoost(neckHeadChain[0], HumanoidJoint.Neck, 0.72f, AutoBoneMappingSource.HierarchyAndRestPose, "central neck node above chest");
                        }

                        var headNode = neckHeadChain[^1];
                        if (CanStructurallyPropose(headNode, HumanoidJoint.Head))
                        {
                            addOrBoost(headNode, HumanoidJoint.Head, 0.76f, AutoBoneMappingSource.HierarchyAndRestPose, "top central head node");
                        }
                    }
                }
            }
        }

        return hipsIdx;
    }

    private static void AssignLegChain(
        int root,
        bool isLeft,
        List<int>[] children,
        Vector3[] worldPos,
        bool[] isEndMarker,
        Func<int, HumanoidJoint, bool> canPropose,
        Action<int, HumanoidJoint, float, AutoBoneMappingSource, string> addOrBoost)
    {
        var chain = ExtractLongestChain(root, children, worldPos, isEndMarker, stopAtFanOut: false);
        var sideLabel = isLeft ? "left" : "right";
        HumanoidJoint[] joints = isLeft
            ? new[] { HumanoidJoint.LeftUpperLeg, HumanoidJoint.LeftLowerLeg, HumanoidJoint.LeftFoot, HumanoidJoint.LeftToes }
            : new[] { HumanoidJoint.RightUpperLeg, HumanoidJoint.RightLowerLeg, HumanoidJoint.RightFoot, HumanoidJoint.RightToes };

        var limit = Math.Min(chain.Count, joints.Length);
        for (var i = 0; i < limit; i++)
        {
            if (canPropose(chain[i], joints[i]))
            {
                addOrBoost(chain[i], joints[i], 0.74f, AutoBoneMappingSource.HierarchyAndRestPose, $"{sideLabel} downward leg chain segment {i}");
            }
        }
    }

    private static void AssignArmChain(
        int root,
        bool isLeft,
        List<int>[] children,
        Vector3[] worldPos,
        bool[] isEndMarker,
        Func<int, HumanoidJoint, bool> canPropose,
        Action<int, HumanoidJoint, float, AutoBoneMappingSource, string> addOrBoost)
    {
        var chain = ExtractLongestChain(root, children, worldPos, isEndMarker, stopAtFanOut: true);
        var sideLabel = isLeft ? "left" : "right";

        HumanoidJoint[] joints;
        if (chain.Count >= 4)
        {
            joints = isLeft
                ? new[] { HumanoidJoint.LeftShoulder, HumanoidJoint.LeftUpperArm, HumanoidJoint.LeftLowerArm, HumanoidJoint.LeftHand }
                : new[] { HumanoidJoint.RightShoulder, HumanoidJoint.RightUpperArm, HumanoidJoint.RightLowerArm, HumanoidJoint.RightHand };
        }
        else
        {
            joints = isLeft
                ? new[] { HumanoidJoint.LeftUpperArm, HumanoidJoint.LeftLowerArm, HumanoidJoint.LeftHand }
                : new[] { HumanoidJoint.RightUpperArm, HumanoidJoint.RightLowerArm, HumanoidJoint.RightHand };
        }

        var limit = Math.Min(chain.Count, joints.Length);
        for (var i = 0; i < limit; i++)
        {
            if (canPropose(chain[i], joints[i]))
            {
                addOrBoost(chain[i], joints[i], 0.72f, AutoBoneMappingSource.HierarchyAndRestPose, $"{sideLabel} lateral arm chain segment {i}");
            }
        }
    }

    private static List<int> ExtractLongestChain(
        int start,
        List<int>[] children,
        Vector3[] worldPos,
        bool[] isEndMarker,
        bool stopAtFanOut)
    {
        var chain = new List<int>();
        var cursor = start;
        while (cursor >= 0 && !isEndMarker[cursor])
        {
            chain.Add(cursor);
            var activeKids = children[cursor].Where(c => !isEndMarker[c]).ToList();
            if (activeKids.Count == 0)
            {
                break;
            }

            if (stopAtFanOut && activeKids.Count >= 3)
            {
                // Multi-finger fan-out indicates the hand joint itself.
                break;
            }

            cursor = activeKids
                .OrderByDescending(c => ComputeMaxChainLength(c, children, worldPos, isEndMarker))
                .First();
        }

        return chain;
    }

    private static float ComputeSubtreeMeanX(int root, List<int>[] children, Vector3[] worldPos, bool[] isEndMarker)
    {
        var sum = 0f;
        var count = 0;
        var stack = new Stack<int>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            var curr = stack.Pop();
            if (!isEndMarker[curr])
            {
                sum += worldPos[curr].X;
                count++;
            }

            foreach (var c in children[curr])
            {
                stack.Push(c);
            }
        }

        return count > 0 ? sum / count : worldPos[root].X;
    }

    private static float ComputeMaxChainLength(int node, List<int>[] children, Vector3[] worldPos, bool[] isEndMarker)
    {
        var best = 0f;
        foreach (var c in children[node])
        {
            if (isEndMarker[c])
            {
                continue;
            }

            var seg = Vector3.Distance(worldPos[node], worldPos[c]);
            var len = seg + ComputeMaxChainLength(c, children, worldPos, isEndMarker);
            if (len > best)
            {
                best = len;
            }
        }

        return best;
    }

    private static bool TryMatchByName(
        string rawName,
        int boneIdx,
        int[] parents,
        List<int>[] children,
        string[] boneNames,
        bool hasBareSpine,
        bool hasSomaShin,
        out HumanoidJoint joint,
        out float confidence,
        out AutoBoneMappingSource source,
        out string reason)
    {
        // 1. Exact VRM 1.0 or VRM 0.x bone name.
        if (HumanoidMapping.TryParseVrmBoneName(rawName, out joint))
        {
            confidence = 0.96f;
            source = AutoBoneMappingSource.NameExact;
            reason = $"exact VRM 1.0 name '{rawName}'";
            return true;
        }

        if (HumanoidMapping.TryParseVrm0BoneName(rawName, out joint))
        {
            confidence = 0.95f;
            source = AutoBoneMappingSource.NameExact;
            reason = $"exact VRM 0.x name '{rawName}'";
            return true;
        }

        // 2. Context-aware Mixamo / SOMA / BVH exact check before general synonyms.
        var (side, core) = TokenizeAndExtractSide(rawName);

        // Disambiguate SOMA LeftLeg (=UpperLeg) vs Mixamo LeftLeg (=LowerLeg) by hierarchy/sibling cues.
        if (core == "leg" && side != BoneSide.None)
        {
            var isUpper = hasSomaShin ||
                (parents[boneIdx] >= 0 && TokenizeAndExtractSide(boneNames[parents[boneIdx]]).Core is "hips" or "hip" or "pelvis" or "pelvisroot");
            joint = isUpper
                ? (side == BoneSide.Left ? HumanoidJoint.LeftUpperLeg : HumanoidJoint.RightUpperLeg)
                : (side == BoneSide.Left ? HumanoidJoint.LeftLowerLeg : HumanoidJoint.RightLowerLeg);
            confidence = 0.90f;
            source = AutoBoneMappingSource.NameExact;
            reason = isUpper
                ? $"SOMA-convention upper leg '{rawName}'"
                : $"Mixamo-convention lower leg '{rawName}'";
            return true;
        }

        // Disambiguate SOMA Spine1/Spine2/Chest vs Mixamo/Bip01 Spine/Spine1/Spine2.
        if (side == BoneSide.None)
        {
            if (core is "spine1" or "spine01")
            {
                joint = hasBareSpine ? HumanoidJoint.Chest : HumanoidJoint.Spine;
                confidence = 0.90f;
                source = AutoBoneMappingSource.NameHeuristic;
                reason = hasBareSpine
                    ? $"Mixamo/Bip01 chest '{rawName}' (bare Spine present)"
                    : $"SOMA-convention spine '{rawName}'";
                return true;
            }

            if (core is "spine2" or "spine02")
            {
                joint = hasBareSpine ? HumanoidJoint.UpperChest : HumanoidJoint.Chest;
                confidence = 0.90f;
                source = AutoBoneMappingSource.NameHeuristic;
                reason = hasBareSpine
                    ? $"Mixamo/Bip01 upperChest '{rawName}' (bare Spine present)"
                    : $"SOMA-convention chest '{rawName}'";
                return true;
            }

            if (core == "chest")
            {
                // In SOMA (no bare Spine, Spine1 & Spine2 present), 'Chest' maps to UpperChest.
                var somaChest = !hasBareSpine && hasSomaShin;
                joint = somaChest ? HumanoidJoint.UpperChest : HumanoidJoint.Chest;
                confidence = 0.92f;
                source = AutoBoneMappingSource.NameExact;
                reason = somaChest ? $"SOMA-convention upperChest '{rawName}'" : $"exact chest name '{rawName}'";
                return true;
            }
        }

        if (MixamoMapping.TryParseBoneName(rawName, out joint))
        {
            confidence = 0.94f;
            source = AutoBoneMappingSource.NameExact;
            reason = $"Mixamo convention name '{rawName}'";
            return true;
        }

        // 3. Finger synonyms (30 VRM 1.0 finger joints).
        if (side != BoneSide.None && TryMatchFinger(core, side, out joint))
        {
            confidence = 0.86f;
            source = AutoBoneMappingSource.NameHeuristic;
            reason = $"finger synonym '{rawName}' -> {joint}";
            return true;
        }

        // 4. Core body & limb synonyms.
        if (side == BoneSide.None)
        {
            switch (core)
            {
                case "hips":
                case "hip":
                case "pelvis":
                case "pelvisroot":
                case "cog":
                case "waist":
                    joint = HumanoidJoint.Hips;
                    confidence = 0.90f;
                    source = AutoBoneMappingSource.NameHeuristic;
                    reason = $"pelvis/hips synonym '{rawName}'";
                    return true;
                case "spine":
                case "spine0":
                case "spine00":
                case "abdomen":
                case "torsolow":
                case "lowerback":
                case "lumbar":
                    joint = HumanoidJoint.Spine;
                    confidence = 0.88f;
                    source = AutoBoneMappingSource.NameHeuristic;
                    reason = $"spine synonym '{rawName}'";
                    return true;
                case "torsomid":
                case "ribcage":
                case "thorax":
                case "upperback":
                    joint = HumanoidJoint.Chest;
                    confidence = 0.86f;
                    source = AutoBoneMappingSource.NameHeuristic;
                    reason = $"chest synonym '{rawName}'";
                    return true;
                case "upperchest":
                case "spine3":
                case "spine03":
                case "torsoup":
                case "torsoupper":
                case "upperthorax":
                    joint = HumanoidJoint.UpperChest;
                    confidence = 0.86f;
                    source = AutoBoneMappingSource.NameHeuristic;
                    reason = $"upperChest synonym '{rawName}'";
                    return true;
                case "neck":
                case "neck1":
                case "neck01":
                case "neckbase":
                case "cervical":
                    joint = HumanoidJoint.Neck;
                    confidence = 0.88f;
                    source = AutoBoneMappingSource.NameHeuristic;
                    reason = $"neck synonym '{rawName}'";
                    return true;
                case "head":
                case "cranium":
                case "skull":
                    joint = HumanoidJoint.Head;
                    confidence = 0.90f;
                    source = AutoBoneMappingSource.NameHeuristic;
                    reason = $"head synonym '{rawName}'";
                    return true;
                case "jaw":
                case "chin":
                case "mandible":
                    joint = HumanoidJoint.Jaw;
                    confidence = 0.86f;
                    source = AutoBoneMappingSource.NameHeuristic;
                    reason = $"jaw synonym '{rawName}'";
                    return true;
            }
        }
        else
        {
            var isLeft = side == BoneSide.Left;
            switch (core)
            {
                case "eye":
                case "eyeball":
                    joint = isLeft ? HumanoidJoint.LeftEye : HumanoidJoint.RightEye;
                    confidence = 0.86f;
                    source = AutoBoneMappingSource.NameHeuristic;
                    reason = $"eye synonym '{rawName}'";
                    return true;
                case "shoulder":
                case "clavicle":
                case "collar":
                case "clav":
                    joint = isLeft ? HumanoidJoint.LeftShoulder : HumanoidJoint.RightShoulder;
                    confidence = 0.88f;
                    source = AutoBoneMappingSource.NameHeuristic;
                    reason = $"shoulder/clavicle synonym '{rawName}'";
                    return true;
                case "upperarm":
                case "uparm":
                case "arm":
                case "bicep":
                case "humerus":
                case "shldr":
                    joint = isLeft ? HumanoidJoint.LeftUpperArm : HumanoidJoint.RightUpperArm;
                    confidence = 0.88f;
                    source = AutoBoneMappingSource.NameHeuristic;
                    reason = $"upperArm synonym '{rawName}'";
                    return true;
                case "lowerarm":
                case "lowarm":
                case "forearm":
                case "elbow":
                case "ulna":
                case "radius":
                    joint = isLeft ? HumanoidJoint.LeftLowerArm : HumanoidJoint.RightLowerArm;
                    confidence = 0.88f;
                    source = AutoBoneMappingSource.NameHeuristic;
                    reason = $"lowerArm/forearm synonym '{rawName}'";
                    return true;
                case "hand":
                case "wrist":
                case "palm":
                    joint = isLeft ? HumanoidJoint.LeftHand : HumanoidJoint.RightHand;
                    confidence = 0.88f;
                    source = AutoBoneMappingSource.NameHeuristic;
                    reason = $"hand/wrist synonym '{rawName}'";
                    return true;
                case "upperleg":
                case "upleg":
                case "thigh":
                case "femur":
                case "hip":
                    joint = isLeft ? HumanoidJoint.LeftUpperLeg : HumanoidJoint.RightUpperLeg;
                    confidence = 0.88f;
                    source = AutoBoneMappingSource.NameHeuristic;
                    reason = $"upperLeg/thigh synonym '{rawName}'";
                    return true;
                case "lowerleg":
                case "lowleg":
                case "shin":
                case "calf":
                case "knee":
                case "tibia":
                    joint = isLeft ? HumanoidJoint.LeftLowerLeg : HumanoidJoint.RightLowerLeg;
                    confidence = 0.88f;
                    source = AutoBoneMappingSource.NameHeuristic;
                    reason = $"lowerLeg/calf/shin synonym '{rawName}'";
                    return true;
                case "foot":
                case "ankle":
                    joint = isLeft ? HumanoidJoint.LeftFoot : HumanoidJoint.RightFoot;
                    confidence = 0.88f;
                    source = AutoBoneMappingSource.NameHeuristic;
                    reason = $"foot/ankle synonym '{rawName}'";
                    return true;
                case "toes":
                case "toe":
                case "toebase":
                case "ball":
                case "forefoot":
                case "toe0":
                    joint = isLeft ? HumanoidJoint.LeftToes : HumanoidJoint.RightToes;
                    confidence = 0.86f;
                    source = AutoBoneMappingSource.NameHeuristic;
                    reason = $"toes synonym '{rawName}'";
                    return true;
            }
        }

        joint = default;
        confidence = 0f;
        source = AutoBoneMappingSource.NameHeuristic;
        reason = string.Empty;
        return false;
    }

    private static bool TryMatchFinger(string core, BoneSide side, out HumanoidJoint joint)
    {
        var isLeft = side == BoneSide.Left;
        // Strip leading "hand" or "finger" qualifier (e.g. "handthumb1" -> "thumb1", "finger01" not guessed).
        var f = core;
        if (f.StartsWith("hand", StringComparison.Ordinal) && f.Length > 4)
        {
            f = f.Substring(4);
        }

        var (finger, seg) = ParseFingerAndSegment(f);
        if (finger is null || seg < 1 || seg > 3)
        {
            joint = default;
            return false;
        }

        joint = (isLeft, finger, seg) switch
        {
            (true, "thumb", 1) => HumanoidJoint.LeftThumbMetacarpal,
            (true, "thumb", 2) => HumanoidJoint.LeftThumbProximal,
            (true, "thumb", 3) => HumanoidJoint.LeftThumbDistal,
            (true, "index", 1) => HumanoidJoint.LeftIndexProximal,
            (true, "index", 2) => HumanoidJoint.LeftIndexIntermediate,
            (true, "index", 3) => HumanoidJoint.LeftIndexDistal,
            (true, "middle", 1) => HumanoidJoint.LeftMiddleProximal,
            (true, "middle", 2) => HumanoidJoint.LeftMiddleIntermediate,
            (true, "middle", 3) => HumanoidJoint.LeftMiddleDistal,
            (true, "ring", 1) => HumanoidJoint.LeftRingProximal,
            (true, "ring", 2) => HumanoidJoint.LeftRingIntermediate,
            (true, "ring", 3) => HumanoidJoint.LeftRingDistal,
            (true, "little", 1) => HumanoidJoint.LeftLittleProximal,
            (true, "little", 2) => HumanoidJoint.LeftLittleIntermediate,
            (true, "little", 3) => HumanoidJoint.LeftLittleDistal,

            (false, "thumb", 1) => HumanoidJoint.RightThumbMetacarpal,
            (false, "thumb", 2) => HumanoidJoint.RightThumbProximal,
            (false, "thumb", 3) => HumanoidJoint.RightThumbDistal,
            (false, "index", 1) => HumanoidJoint.RightIndexProximal,
            (false, "index", 2) => HumanoidJoint.RightIndexIntermediate,
            (false, "index", 3) => HumanoidJoint.RightIndexDistal,
            (false, "middle", 1) => HumanoidJoint.RightMiddleProximal,
            (false, "middle", 2) => HumanoidJoint.RightMiddleIntermediate,
            (false, "middle", 3) => HumanoidJoint.RightMiddleDistal,
            (false, "ring", 1) => HumanoidJoint.RightRingProximal,
            (false, "ring", 2) => HumanoidJoint.RightRingIntermediate,
            (false, "ring", 3) => HumanoidJoint.RightRingDistal,
            (false, "little", 1) => HumanoidJoint.RightLittleProximal,
            (false, "little", 2) => HumanoidJoint.RightLittleIntermediate,
            (false, "little", 3) => HumanoidJoint.RightLittleDistal,
            _ => default,
        };
        return true;
    }

    private static (string? Finger, int Segment) ParseFingerAndSegment(string f)
    {
        string? finger = null;
        string rest = string.Empty;

        if (f.StartsWith("thumb", StringComparison.Ordinal))
        {
            finger = "thumb";
            rest = f.Substring(5);
        }
        else if (f.StartsWith("index", StringComparison.Ordinal))
        {
            finger = "index";
            rest = f.Substring(5);
        }
        else if (f.StartsWith("middle", StringComparison.Ordinal))
        {
            finger = "middle";
            rest = f.Substring(6);
        }
        else if (f.StartsWith("ring", StringComparison.Ordinal))
        {
            finger = "ring";
            rest = f.Substring(4);
        }
        else if (f.StartsWith("pinky", StringComparison.Ordinal))
        {
            finger = "little";
            rest = f.Substring(5);
        }
        else if (f.StartsWith("little", StringComparison.Ordinal))
        {
            finger = "little";
            rest = f.Substring(6);
        }

        if (finger is null)
        {
            return (null, 0);
        }

        var seg = rest switch
        {
            "1" or "01" or "metacarpal" or "proximal" => finger == "thumb" && rest == "proximal" ? 2 : 1,
            "2" or "02" or "intermediate" or "middle" => 2,
            "3" or "03" or "distal" => 3,
            _ => 0,
        };

        return (finger, seg);
    }

    private static (BoneSide Side, string Core) TokenizeAndExtractSide(string rawName)
    {
        var s = rawName.Trim();

        // Strip namespace prefix (e.g. "mixamorig:", "mixamorig1:", "Armature:").
        var colon = s.LastIndexOf(':');
        if (colon >= 0 && colon + 1 < s.Length)
        {
            s = s.Substring(colon + 1);
        }

        // Handle J_Bip_L_ / J_Bip_R_ (VRoid style) directly before stripping prefix.
        var detectedSide = BoneSide.None;
        if (s.StartsWith("J_Bip_L_", StringComparison.OrdinalIgnoreCase))
        {
            detectedSide = BoneSide.Left;
            s = s.Substring("J_Bip_L_".Length);
        }
        else if (s.StartsWith("J_Bip_R_", StringComparison.OrdinalIgnoreCase))
        {
            detectedSide = BoneSide.Right;
            s = s.Substring("J_Bip_R_".Length);
        }
        else
        {
            var lower = s.ToLowerInvariant();
            for (var i = 0; i < KnownPrefixes.Length; i++)
            {
                if (lower.StartsWith(KnownPrefixes[i], StringComparison.Ordinal) && s.Length > KnownPrefixes[i].Length)
                {
                    s = s.Substring(KnownPrefixes[i].Length);
                    break;
                }
            }
        }

        // Split on separators and camelCase / digit transitions.
        var tokens = SplitIntoTokens(s);
        var coreBuilder = new StringBuilder();
        for (var i = 0; i < tokens.Count; i++)
        {
            var tok = tokens[i];
            if (detectedSide == BoneSide.None && (tok == "left" || tok == "l" || tok == "lt"))
            {
                detectedSide = BoneSide.Left;
                continue;
            }

            if (detectedSide == BoneSide.None && (tok == "right" || tok == "r" || tok == "rt"))
            {
                detectedSide = BoneSide.Right;
                continue;
            }

            coreBuilder.Append(tok);
        }

        return (detectedSide, coreBuilder.ToString());
    }

    private static List<string> SplitIntoTokens(string text)
    {
        var tokens = new List<string>();
        var current = new StringBuilder();

        void Flush()
        {
            if (current.Length > 0)
            {
                tokens.Add(current.ToString().ToLowerInvariant());
                current.Clear();
            }
        }

        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];
            if (ch == '_' || ch == '-' || ch == '.' || ch == ' ' || ch == '/' || ch == '\\')
            {
                Flush();
                continue;
            }

            if (current.Length > 0 && char.IsUpper(ch))
            {
                var prev = text[i - 1];
                var nextIsLower = i + 1 < text.Length && char.IsLower(text[i + 1]);
                if (char.IsLower(prev) || char.IsDigit(prev) || (char.IsUpper(prev) && nextIsLower))
                {
                    Flush();
                }
            }

            current.Append(ch);
        }

        Flush();
        return tokens;
    }

    private static bool IsEndMarkerName(string rawName)
    {
        if (MixamoMapping.IsEndMarkerBone(rawName) || BvhMapping.IsIgnoredEndJoint(rawName, BvhNamingConvention.Standard))
        {
            return true;
        }

        var lower = rawName.Trim().ToLowerInvariant();
        return lower.EndsWith("_end", StringComparison.Ordinal)
            || lower.EndsWith(" end", StringComparison.Ordinal)
            || lower.EndsWith("nub", StringComparison.Ordinal)
            || lower.EndsWith("endsite", StringComparison.Ordinal)
            || lower.EndsWith("_tip", StringComparison.Ordinal)
            || lower.EndsWith("tip", StringComparison.Ordinal) && lower.Contains("finger");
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

    private static AutoBoneMappingResult EmptyResult(
        string name,
        AutoBoneMappingOptions opts,
        List<Diagnostic> diagnostics)
        => new(
            new CustomSkeletonMapping
            {
                Name = name,
                UnitScale = opts.UnitScale ?? 1.0f,
                CoordinateSpace = opts.CoordinateSpace ?? CustomCoordinateSpace.RightHandedYUpZForward,
                NormalizeRestPose = opts.NormalizeRestPose,
                RestPoseThresholdDegrees = opts.RestPoseThresholdDegrees,
            },
            new Dictionary<HumanoidJoint, InferredBoneMatch>(),
            Array.Empty<HumanoidJoint>(),
            CustomSkeletonMapping.RequiredJoints,
            Array.Empty<string>(),
            opts.UnitScale ?? 1.0f,
            opts.CoordinateSpace ?? CustomCoordinateSpace.RightHandedYUpZForward,
            diagnostics);
}
