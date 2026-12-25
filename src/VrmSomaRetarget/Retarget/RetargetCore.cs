using System.Numerics;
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
/// with no counterpart on the target is dropped, or its rotation is folded into the next mapped
/// descendant when it is a torso or neck chain joint; SOMA <c>Neck2</c> is interpolated as the
/// half-angle rotation of the source head rotation when the target is SOMA, and composed into
/// the head when the target is VRM. A target with no <c>upperChest</c> takes the SOMA <c>Chest</c>
/// delta on its <c>chest</c> bone (so the ribcage follows SOMA <c>Chest</c>) and folds SOMA
/// <c>Spine2</c> into the <c>chest</c> local rotation (MATH section 6.3 step 3, section 10.2).
/// Root translation is scaled by the hip-height ratio
/// (E19-E21) and every other position comes from forward kinematics on the target's own rest
/// offsets.
/// </para>
/// </remarks>
public static class RetargetCore
{
    /// <summary>Transfers <paramref name="sourcePose"/> from <paramref name="source"/> to <paramref name="target"/>.</summary>
    public static RetargetResult Transfer(Pose sourcePose, Skeleton source, Skeleton target)
    {
        ArgumentNullException.ThrowIfNull(sourcePose);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(target);

        var diagnostics = new List<Diagnostic>();

        if (!IsFinite(sourcePose))
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.NonFinitePose,
                DiagnosticSeverity.Error,
                "The source pose contains a non-finite rotation or root translation; the target rest pose is returned."));
            var rest = target.RestPose();
            rest = rest.WithJointPositions(target.JointPositions(rest));
            return new RetargetResult(rest, target, diagnostics, 0f);
        }

        // 1. Source forward kinematics and world orientation deltas (E16-E18).
        var sourceWorld = source.ForwardKinematics(sourcePose, out _);
        var deltaSource = new Quaternion[source.Count];
        for (var i = 0; i < source.Count; i++)
        {
            deltaSource[i] = QuaternionMath.Delta(sourceWorld[i], source.RestWorldRotation(i));
        }

        // 2. Target world deltas per joint: the mapped deltas are copied, the SOMA Neck2 split is
        //    computed in rest-normalized space (section 6.2 step 3), everything else stays at rest.
        var deltaTarget = new Quaternion[target.Count];
        var targetIsSoma = target.Has(HumanoidJoint.Neck2);
        var sourceIsSoma = source.Has(HumanoidJoint.Neck2);
        var headIndex = source.IndexOf(HumanoidJoint.Head);
        var neckSplitHalf = Quaternion.Identity;
        var splitNeck = targetIsSoma && !sourceIsSoma && headIndex >= 0;
        if (splitNeck)
        {
            var headParent = source.ParentOf(headIndex);
            var deltaParent = headParent >= 0 ? deltaSource[headParent] : Quaternion.Identity;
            var normalizedHead = QuaternionMath.Multiply(QuaternionMath.Conjugate(deltaParent), deltaSource[headIndex]);
            neckSplitHalf = QuaternionMath.SlerpHalf(normalizedHead);
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.InterpolatedJoint,
                DiagnosticSeverity.Info,
                "SOMA Neck2 has no VRM bone: it receives half of the head's rest-normalized rotation and the head the other half.",
                HumanoidJoint.Neck2));
        }

        for (var t = 0; t < target.Count; t++)
        {
            var semantic = target.SemanticOf(t);
            if (TryFindSourceCounterpart(semantic, source, target, out var sourceSemantic))
            {
                deltaTarget[t] = deltaSource[source.IndexOf(sourceSemantic)];
            }
            else if (semantic == HumanoidJoint.Neck2 && splitNeck)
            {
                var parent = target.ParentOf(t);
                deltaTarget[t] = QuaternionMath.Multiply(deltaTarget[parent], neckSplitHalf);
            }
            else
            {
                var parent = target.ParentOf(t);
                deltaTarget[t] = parent >= 0 ? deltaTarget[parent] : Quaternion.Identity;
            }
        }

        // 3. Diagnostics for source joints that the target cannot represent, and for target
        //    joints that the source does not carry.
        AddSourceDiagnostics(source, target, diagnostics);
        AddTargetDiagnostics(source, target, diagnostics);

        // 4. Target world orientations, local rotations and root translation (E11, E12, E19-E21).
        var worldTarget = new Quaternion[target.Count];
        var localTarget = new Quaternion[target.Count];
        for (var t = 0; t < target.Count; t++)
        {
            worldTarget[t] = QuaternionMath.Multiply(deltaTarget[t], target.RestWorldRotation(t));
            var parent = target.ParentOf(t);
            localTarget[t] = parent < 0
                ? worldTarget[t]
                : QuaternionMath.Multiply(QuaternionMath.Conjugate(worldTarget[parent]), worldTarget[t]);
        }

        var sourceHipHeight = source.HipHeight;
        var targetHipHeight = target.HipHeight;
        var validHipHeights = float.IsFinite(sourceHipHeight) && sourceHipHeight > 0f
            && float.IsFinite(targetHipHeight) && targetHipHeight > 0f;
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

        var pose = new Pose(localTarget, rootTranslation);
        pose = pose.WithJointPositions(target.JointPositions(pose));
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

            if (IsTorsoOrNeckChain(semantic))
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
        var fingersAtRest = 0;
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
                // A VRM-only finger bone on the target: rest rotations.
                fingersAtRest++;
                continue;
            }

            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.TargetOnlyJointAtRest,
                DiagnosticSeverity.Info,
                $"{Label(target, semantic)} has no counterpart on the source; it is held at rest relative to its parent.",
                semantic));
        }

        if (fingersAtRest > 0)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.TargetOnlyJointAtRest,
                DiagnosticSeverity.Info,
                $"{fingersAtRest} VRM-only finger bones have no SOMA counterpart and are carried at rest."));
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
