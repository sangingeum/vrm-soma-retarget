using System.Numerics;
using System.Runtime.CompilerServices;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Mapping;

namespace VrmSomaRetarget.Retarget;

/// <summary>
/// Transfers a pose between two canonical skeletons: VRM 1.0 to SOMA, SOMA to VRM, or any two
/// humanoid rigs described in the canonical model.
/// </summary>
/// <remarks>
/// <para>
/// The transfer copies the rest-normalized rotation <c>N</c> — equivalently the world-space
/// orientation delta <c>Delta = W_m O^T</c> — from each source joint to its mapped target joint
/// (equations E10-E12 of the mathematics document): <c>Delta_t = Delta_s</c>,
/// <c>W_m,t = Delta_s O_t</c>, <c>A_t = O_t(p)^T N_s O_t</c>. This is the form the VRM Animation
/// specification's <c>NormalizedLocalRotation</c> and SOMA-X's T-pose-relative local rotations
/// both define. The bone-local delta product (E13 of the mathematics document) is <em>not</em>
/// used: it agrees with the correct form only when the two rigs' rest frames coincide or commute,
/// and the measured rest frames do not (see MATH section 5.4).
/// </para>
/// <para>
/// Joints present on one side only follow the missing-joint rules: a target joint with no
/// counterpart on the source keeps <c>N = I</c> (rest relative to its parent); a source joint
/// with no counterpart on the target has its rotation absorbed by the next mapped descendant
/// whenever the source joint has one — the world-delta copy hands every descendant the posed
/// world orientation that already contains it, so a missing shoulder is reproduced exactly by
/// the upper arm — and only a leaf joint with no mapped descendant (a jaw, a toe, a finger end
/// marker on a target without fingers) is dropped. SOMA <c>Neck2</c> is interpolated as the
/// half-angle rotation of the source head rotation when the target is SOMA, and composed into
/// the head when the target is VRM. A target with no <c>upperChest</c> takes the SOMA <c>Chest</c>
/// delta on its <c>chest</c> bone (so the ribcage follows SOMA <c>Chest</c>) and folds SOMA
/// <c>Spine2</c> into the <c>chest</c> local rotation (MATH section 6.3 step 3, section 10.2).
/// A SOMA source's finger end markers carry the whole curl of a finger; on a VRM target that
/// curl is spread evenly over the finger chain, and the middle end marker drives all four
/// finger chains (index, middle, ring, little) (MATH section 10.3).
/// Root translation is scaled by the hip-height ratio
/// (E19-E21) and every other position comes from forward kinematics on the target's own rest
/// offsets.
/// </para>
/// </remarks>
public static class RetargetCore
{
    private static readonly ConditionalWeakTable<Skeleton, ConditionalWeakTable<Skeleton, RetargetPlan>> PlanCache = new();

    private readonly struct FingerChainPlan
    {
        public readonly int TargetHandIndex;
        public readonly int SourceEndIndex;
        public readonly int[] TargetJointIndices;

        public FingerChainPlan(int targetHandIndex, int sourceEndIndex, int[] targetJointIndices)
        {
            TargetHandIndex = targetHandIndex;
            SourceEndIndex = sourceEndIndex;
            TargetJointIndices = targetJointIndices;
        }
    }

    private sealed class RetargetPlan
    {
        public readonly int[] TargetToSourceIndex;
        public readonly bool SplitNeck;
        public readonly int SourceHeadIndex;
        public readonly int SourceHeadParentIndex;
        public readonly int TargetNeck2Index;
        public readonly FingerChainPlan[] FingerChains;
        public readonly Diagnostic[] StaticDiagnostics;

        public RetargetPlan(
            int[] targetToSourceIndex,
            bool splitNeck,
            int sourceHeadIndex,
            int sourceHeadParentIndex,
            int targetNeck2Index,
            FingerChainPlan[] fingerChains,
            Diagnostic[] staticDiagnostics)
        {
            TargetToSourceIndex = targetToSourceIndex;
            SplitNeck = splitNeck;
            SourceHeadIndex = sourceHeadIndex;
            SourceHeadParentIndex = sourceHeadParentIndex;
            TargetNeck2Index = targetNeck2Index;
            FingerChains = fingerChains;
            StaticDiagnostics = staticDiagnostics;
        }
    }

    private static RetargetPlan GetOrBuildPlan(Skeleton source, Skeleton target)
    {
        var byTarget = PlanCache.GetOrCreateValue(source);
        return byTarget.GetValue(target, tgt => BuildPlan(source, tgt));
    }

    private static RetargetPlan BuildPlan(Skeleton source, Skeleton target)
    {
        var targetToSource = new int[target.Count];
        var targetIsSoma = target.Has(HumanoidJoint.Neck2);
        var sourceIsSoma = source.Has(HumanoidJoint.Neck2);
        var headIndex = source.IndexOf(HumanoidJoint.Head);
        var splitNeck = targetIsSoma && !sourceIsSoma && headIndex >= 0;
        var headParent = splitNeck ? source.ParentOf(headIndex) : -1;
        var targetNeck2Index = splitNeck ? target.IndexOf(HumanoidJoint.Neck2) : -1;

        for (var t = 0; t < target.Count; t++)
        {
            var semantic = target.SemanticOf(t);
            targetToSource[t] = TryFindSourceCounterpart(semantic, source, target, out var sourceSemantic)
                ? source.IndexOf(sourceSemantic)
                : -1;
        }

        var fingerChains = new List<FingerChainPlan>();
        CollectFingerChainPlans(source, target, HumanoidJoint.LeftHand, LeftFingerChains, fingerChains);
        CollectFingerChainPlans(source, target, HumanoidJoint.RightHand, RightFingerChains, fingerChains);

        var diagnostics = new List<Diagnostic>();
        if (splitNeck)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.InterpolatedJoint,
                DiagnosticSeverity.Info,
                "SOMA Neck2 has no VRM bone: it receives half of the head's rest-normalized rotation and the head the other half.",
                HumanoidJoint.Neck2));
        }

        AddSourceDiagnostics(source, target, diagnostics);
        AddTargetDiagnostics(source, target, diagnostics);

        return new RetargetPlan(
            targetToSource,
            splitNeck,
            headIndex,
            headParent,
            targetNeck2Index,
            fingerChains.ToArray(),
            diagnostics.ToArray());
    }

    private static void CollectFingerChainPlans(
        Skeleton source,
        Skeleton target,
        HumanoidJoint hand,
        (HumanoidJoint[] Joints, HumanoidJoint EndMarker)[] chains,
        List<FingerChainPlan> output)
    {
        var targetHand = target.IndexOf(hand);
        if (targetHand < 0)
        {
            return;
        }

        foreach (var (joints, endMarker) in chains)
        {
            var hasArticulatedChain = false;
            foreach (var joint in joints)
            {
                if (source.Has(joint))
                {
                    hasArticulatedChain = true;
                    break;
                }
            }

            if (hasArticulatedChain)
            {
                continue;
            }

            var sourceEnd = source.IndexOf(endMarker);
            if (sourceEnd < 0 || target.IndexOf(joints[joints.Length - 1]) < 0)
            {
                continue;
            }

            var present = new List<int>(joints.Length);
            foreach (var joint in joints)
            {
                var index = target.IndexOf(joint);
                if (index >= 0)
                {
                    present.Add(index);
                }
            }

            if (present.Count > 0)
            {
                output.Add(new FingerChainPlan(targetHand, sourceEnd, present.ToArray()));
            }
        }
    }

    /// <summary>Transfers <paramref name="sourcePose"/> from <paramref name="source"/> to <paramref name="target"/>.</summary>
    public static RetargetResult Transfer(Pose sourcePose, Skeleton source, Skeleton target)
    {
        Guard.NotNull(sourcePose);
        Guard.NotNull(source);
        Guard.NotNull(target);

        if (!IsFinite(sourcePose))
        {
            var errorDiagnostics = new List<Diagnostic>(1)
            {
                new(
                    DiagnosticCodes.NonFinitePose,
                    DiagnosticSeverity.Error,
                    "The source pose contains a non-finite rotation or root translation; the target rest pose is returned."),
            };
            var rest = target.RestPose();
            rest = rest.WithJointPositions(target.JointPositions(rest));
            return new RetargetResult(rest, target, errorDiagnostics, 0f);
        }

        var plan = GetOrBuildPlan(source, target);
        var sourceCount = source.Count;
        var targetCount = target.Count;

        // 1. Source forward kinematics (rotations only; no unused positions) and world deltas (E16-E18).
        Span<Quaternion> sourceWorld = sourceCount <= 128 ? stackalloc Quaternion[sourceCount] : new Quaternion[sourceCount];
        Span<Quaternion> deltaSource = sourceCount <= 128 ? stackalloc Quaternion[sourceCount] : new Quaternion[sourceCount];
        source.WorldRotationsInto(sourcePose.LocalRotations, sourceWorld);
        var sourceRestWorld = source.RestWorldRotationsSpan;
        for (var i = 0; i < sourceCount; i++)
        {
            deltaSource[i] = QuaternionMath.Delta(sourceWorld[i], sourceRestWorld[i]);
        }

        // 2. Target world deltas per joint: the mapped deltas are copied, the SOMA Neck2 split is
        //    computed in rest-normalized space (section 6.2 step 3), everything else stays at rest.
        Span<Quaternion> deltaTarget = targetCount <= 128 ? stackalloc Quaternion[targetCount] : new Quaternion[targetCount];
        var neckSplitHalf = Quaternion.Identity;
        if (plan.SplitNeck)
        {
            var deltaParent = plan.SourceHeadParentIndex >= 0 ? deltaSource[plan.SourceHeadParentIndex] : Quaternion.Identity;
            var normalizedHead = QuaternionMath.Multiply(QuaternionMath.Conjugate(deltaParent), deltaSource[plan.SourceHeadIndex]);
            neckSplitHalf = QuaternionMath.SlerpHalf(normalizedHead);
        }

        var targetToSource = plan.TargetToSourceIndex;
        var targetParents = target.ParentIndicesSpan;
        for (var t = 0; t < targetCount; t++)
        {
            var srcIdx = targetToSource[t];
            if (srcIdx >= 0)
            {
                deltaTarget[t] = deltaSource[srcIdx];
            }
            else if (t == plan.TargetNeck2Index && plan.SplitNeck)
            {
                var parent = targetParents[t];
                deltaTarget[t] = QuaternionMath.Multiply(deltaTarget[parent], neckSplitHalf);
            }
            else
            {
                var parent = targetParents[t];
                deltaTarget[t] = parent >= 0 ? deltaTarget[parent] : Quaternion.Identity;
            }
        }

        // The SOMA finger end markers carry the whole curl of a finger: spread it over the VRM
        // finger chains so all four fingers bend (MATH section 10.3).
        var fingerChains = plan.FingerChains;
        for (var c = 0; c < fingerChains.Length; c++)
        {
            var chain = fingerChains[c];
            var handDelta = deltaTarget[chain.TargetHandIndex];
            var curl = QuaternionMath.Multiply(deltaSource[chain.SourceEndIndex], QuaternionMath.Conjugate(handDelta));
            var indices = chain.TargetJointIndices;
            for (var k = 0; k < indices.Length; k++)
            {
                var share = QuaternionMath.Slerp(Quaternion.Identity, curl, (k + 1) / (float)indices.Length);
                deltaTarget[indices[k]] = QuaternionMath.Multiply(share, handDelta);
            }
        }

        // 3. Target world orientations and local rotations (E11, E12).
        Span<Quaternion> worldTarget = targetCount <= 128 ? stackalloc Quaternion[targetCount] : new Quaternion[targetCount];
        var localTarget = new Quaternion[targetCount];
        var targetRestWorld = target.RestWorldRotationsSpan;
        for (var t = 0; t < targetCount; t++)
        {
            worldTarget[t] = QuaternionMath.Multiply(deltaTarget[t], targetRestWorld[t]);
            var p = targetParents[t];
            localTarget[t] = p < 0
                ? worldTarget[t]
                : QuaternionMath.Multiply(QuaternionMath.Conjugate(worldTarget[p]), worldTarget[t]);
        }

        // 4. Root translation (E19-E21) and diagnostics.
        var sourceHipHeight = source.HipHeight;
        var targetHipHeight = target.HipHeight;
        var validHipHeights = float.IsFinite(sourceHipHeight) && sourceHipHeight > 0f
            && float.IsFinite(targetHipHeight) && targetHipHeight > 0f;

        var staticDiagnostics = plan.StaticDiagnostics;
        var diagnostics = new List<Diagnostic>(staticDiagnostics.Length + (validHipHeights ? 0 : 1));
        for (var i = 0; i < staticDiagnostics.Length; i++)
        {
            diagnostics.Add(staticDiagnostics[i]);
        }

        if (!validHipHeights)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.NonPositiveHipHeight,
                DiagnosticSeverity.Error,
                $"The hip height is not a positive finite number (source {sourceHipHeight}, target {targetHipHeight}); the root is kept at the target rest position."));
        }

        var rootScale = validHipHeights ? targetHipHeight / sourceHipHeight : 0f;
        var rootTranslation = validHipHeights
            ? target.RestPosition(target.RootIndex)
                + (sourcePose.RootTranslation - source.RestPosition(source.RootIndex)) * rootScale
            : target.RestPosition(target.RootIndex);

        // 5. Compute joint positions via target FK on localTarget (reusing stackalloc worldTarget,
        //    preserving bit-exact parity with target.JointPositions(pose)).
        var positions = new Vector3[targetCount];
        target.ForwardKinematicsInto(localTarget, rootTranslation, worldTarget, positions);
        var pose = new Pose(localTarget, rootTranslation, positions);
        return new RetargetResult(pose, target, diagnostics, rootScale);
    }

    /// <summary>
    /// Finds the joint of <paramref name="source"/> that corresponds to a target semantic: the
    /// same semantic when the source has it, otherwise the mapped counterpart (VRM <c>neck</c>
    /// to SOMA <c>Neck1</c>, VRM distal fingers to the SOMA end markers and back).
    /// </summary>
    /// <remarks>
    /// The torso rule: a target with no <c>upperChest</c> has only one chest-level bone. That bone
    /// is the ribcage, so it takes the SOMA <c>Chest</c> delta (the source's <c>upperChest</c> when
    /// the source has it) and SOMA <c>Spine2</c> is the joint folded into its local rotation. Every
    /// other mapping stays positional: <c>chest</c> &lt;-&gt; <c>Spine2</c> when the target has
    /// <c>upperChest</c>, and a source without <c>upperChest</c> keeps <c>chest</c> as the last
    /// torso bone.
    /// </remarks>
    internal static bool TryFindSourceCounterpart(HumanoidJoint targetSemantic, Skeleton source, Skeleton target, out HumanoidJoint sourceSemantic)
    {
        if (targetSemantic == HumanoidJoint.Chest
            && !target.Has(HumanoidJoint.UpperChest)
            && source.Has(HumanoidJoint.UpperChest))
        {
            sourceSemantic = HumanoidJoint.UpperChest;
            return true;
        }

        if (source.Has(targetSemantic))
        {
            sourceSemantic = targetSemantic;
            return true;
        }

        if (HumanoidMapping.TryGetSomaCounterpart(targetSemantic, out var toSoma) && source.Has(toSoma))
        {
            sourceSemantic = toSoma;
            return true;
        }

        if (HumanoidMapping.TryGetVrmCounterpart(targetSemantic, out var toVrm) && source.Has(toVrm))
        {
            sourceSemantic = toVrm;
            return true;
        }

        sourceSemantic = targetSemantic;
        return false;
    }

    private static bool IsFinite(Pose pose)
    {
        foreach (var q in pose.LocalRotations)
        {
            if (!float.IsFinite(q.X) || !float.IsFinite(q.Y) || !float.IsFinite(q.Z) || !float.IsFinite(q.W))
            {
                return false;
            }
        }

        var root = pose.RootTranslation;
        return float.IsFinite(root.X) && float.IsFinite(root.Y) && float.IsFinite(root.Z);
    }

    private static void AddSourceDiagnostics(Skeleton source, Skeleton target, List<Diagnostic> diagnostics)
    {
        var vrmOnlyAtRest = 0;
        for (var s = 0; s < source.Count; s++)
        {
            var semantic = source.SemanticOf(s);
            if (HasTargetCounterpart(semantic, source, target))
            {
                continue;
            }

            if (semantic == HumanoidJoint.Neck2)
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.InterpolatedJoint,
                    DiagnosticSeverity.Info,
                    "SOMA Neck2 has no VRM bone: its rotation is composed into the head's local rotation with the head rotation.",
                    HumanoidJoint.Neck2));
                continue;
            }

            if (HumanoidMapping.IsVrmVocabulary(semantic) && !HumanoidMapping.TryGetSomaCounterpart(semantic, out _))
            {
                // A VRM-only finger bone: carried at rest, not animated by the SOMA side.
                vrmOnlyAtRest++;
                continue;
            }

            if (IsTorsoOrNeckChain(semantic) || HasMappedDescendant(source, target, s))
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.FoldedJoint,
                    DiagnosticSeverity.Info,
                    $"{Label(source, semantic)} has no counterpart on the target; its rotation is absorbed by the local rotation of the next mapped descendant.",
                    semantic));
            }
            else
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.DroppedJoint,
                    DiagnosticSeverity.Warning,
                    $"{Label(source, semantic)} has no counterpart on the target; its rotation is dropped.",
                    semantic));
            }
        }

        if (vrmOnlyAtRest > 0)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.TargetOnlyJointAtRest,
                DiagnosticSeverity.Info,
                $"{vrmOnlyAtRest} VRM-only humanoid bones have no SOMA counterpart and are carried at rest."));
        }
    }

    private static void AddTargetDiagnostics(Skeleton source, Skeleton target, List<Diagnostic> diagnostics)
    {
        var targetIsSoma = target.Has(HumanoidJoint.Neck2);
        var vrmOnlyFingers = 0;
        for (var t = 0; t < target.Count; t++)
        {
            var semantic = target.SemanticOf(t);
            if (semantic == HumanoidJoint.Neck2 && !source.Has(HumanoidJoint.Neck2))
            {
                // Reported as the interpolated joint above.
                continue;
            }

            if (TryFindSourceCounterpart(semantic, source, target, out _))
            {
                continue;
            }

            if (HumanoidMapping.IsVrmVocabulary(semantic) && !HumanoidMapping.TryGetSomaCounterpart(semantic, out _))
            {
                // A VRM-only finger bone on the target: it takes the curl distributed from the SOMA
                // end markers when the source has them, otherwise it stays at rest.
                vrmOnlyFingers++;
                continue;
            }

            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.TargetOnlyJointAtRest,
                DiagnosticSeverity.Info,
                $"{Label(target, semantic)} has no counterpart on the source; it is held at rest relative to its parent.",
                semantic));
        }

        if (vrmOnlyFingers > 0)
        {
            var sourceDrivesFingers = source.Has(HumanoidJoint.LeftHandMiddleEnd) || source.Has(HumanoidJoint.LeftHandThumbEnd)
                || source.Has(HumanoidJoint.RightHandMiddleEnd) || source.Has(HumanoidJoint.RightHandThumbEnd);
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.TargetOnlyJointAtRest,
                DiagnosticSeverity.Info,
                sourceDrivesFingers
                    ? $"{vrmOnlyFingers} VRM-only finger bones have no SOMA counterpart; the curl of the SOMA finger end markers is spread over the finger chains."
                    : $"{vrmOnlyFingers} VRM-only finger bones have no counterpart on the source and are carried at rest."));
        }
    }

    private static bool HasTargetCounterpart(HumanoidJoint sourceSemantic, Skeleton source, Skeleton target)
    {
        for (var t = 0; t < target.Count; t++)
        {
            if (TryFindSourceCounterpart(target.SemanticOf(t), source, target, out var mapped) && mapped == sourceSemantic)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsTorsoOrNeckChain(HumanoidJoint semantic)
        => semantic is HumanoidJoint.Spine or HumanoidJoint.Chest or HumanoidJoint.UpperChest
            or HumanoidJoint.Neck or HumanoidJoint.Neck1 or HumanoidJoint.Neck2 or HumanoidJoint.Head;

    private static readonly (HumanoidJoint[] Joints, HumanoidJoint EndMarker)[] LeftFingerChains =
    {
        (new[] { HumanoidJoint.LeftThumbMetacarpal, HumanoidJoint.LeftThumbProximal, HumanoidJoint.LeftThumbDistal }, HumanoidJoint.LeftHandThumbEnd),
        (new[] { HumanoidJoint.LeftIndexProximal, HumanoidJoint.LeftIndexIntermediate, HumanoidJoint.LeftIndexDistal }, HumanoidJoint.LeftHandMiddleEnd),
        (new[] { HumanoidJoint.LeftMiddleProximal, HumanoidJoint.LeftMiddleIntermediate, HumanoidJoint.LeftMiddleDistal }, HumanoidJoint.LeftHandMiddleEnd),
        (new[] { HumanoidJoint.LeftRingProximal, HumanoidJoint.LeftRingIntermediate, HumanoidJoint.LeftRingDistal }, HumanoidJoint.LeftHandMiddleEnd),
        (new[] { HumanoidJoint.LeftLittleProximal, HumanoidJoint.LeftLittleIntermediate, HumanoidJoint.LeftLittleDistal }, HumanoidJoint.LeftHandMiddleEnd),
    };

    private static readonly (HumanoidJoint[] Joints, HumanoidJoint EndMarker)[] RightFingerChains =
    {
        (new[] { HumanoidJoint.RightThumbMetacarpal, HumanoidJoint.RightThumbProximal, HumanoidJoint.RightThumbDistal }, HumanoidJoint.RightHandThumbEnd),
        (new[] { HumanoidJoint.RightIndexProximal, HumanoidJoint.RightIndexIntermediate, HumanoidJoint.RightIndexDistal }, HumanoidJoint.RightHandMiddleEnd),
        (new[] { HumanoidJoint.RightMiddleProximal, HumanoidJoint.RightMiddleIntermediate, HumanoidJoint.RightMiddleDistal }, HumanoidJoint.RightHandMiddleEnd),
        (new[] { HumanoidJoint.RightRingProximal, HumanoidJoint.RightRingIntermediate, HumanoidJoint.RightRingDistal }, HumanoidJoint.RightHandMiddleEnd),
        (new[] { HumanoidJoint.RightLittleProximal, HumanoidJoint.RightLittleIntermediate, HumanoidJoint.RightLittleDistal }, HumanoidJoint.RightHandMiddleEnd),
    };

    /// <summary>Whether any descendant of the source joint has a counterpart on the target.</summary>
    private static bool HasMappedDescendant(Skeleton source, Skeleton target, int sourceIndex)
    {
        for (var s = 0; s < source.Count; s++)
        {
            if (!HasTargetCounterpart(source.SemanticOf(s), source, target))
            {
                continue;
            }

            for (var ancestor = source.ParentOf(s); ancestor >= 0; ancestor = source.ParentOf(ancestor))
            {
                if (ancestor == sourceIndex)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static string Label(Skeleton skeleton, HumanoidJoint semantic)
    {
        if (skeleton.Has(HumanoidJoint.Neck2) && HumanoidMapping.IsSomaJoint(semantic))
        {
            return HumanoidMapping.SomaJointName(semantic);
        }

        if (HumanoidMapping.IsVrmVocabulary(semantic))
        {
            return HumanoidMapping.VrmBoneName(semantic);
        }

        return semantic.ToString();
    }
}
