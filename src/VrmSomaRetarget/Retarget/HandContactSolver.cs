using System.Numerics;
using VrmSomaRetarget.Canonical;

namespace VrmSomaRetarget.Retarget;

/// <summary>
/// Deterministic analytic two-bone arm IK solver (<c>UpperArm -&gt; LowerArm -&gt; Hand</c>, with
/// optional subtle clavicle reach allowance) for maintaining hand-to-object and hand-to-surface
/// contacts (table rest, armrest, two-handed object carry) while preserving bone lengths,
/// finger curls, and natural elbow bend direction.
/// </summary>
public static class HandContactSolver
{
    private const float MinSegmentLength = 1e-5f;

    /// <summary>
    /// Solves hand contact targets on a single canonical <paramref name="pose"/> and returns the
    /// adjusted <see cref="Pose"/>. When <paramref name="targets"/> is empty or
    /// <see cref="HandContactOptions.Enable"/> is <c>false</c>, returns <paramref name="pose"/>
    /// unchanged. Out-of-reach targets are clamped to reach and emit
    /// <see cref="DiagnosticCodes.HandContactOutOfReach"/> to <paramref name="diagnostics"/>.
    /// </summary>
    public static Pose SolvePose(
        Skeleton target,
        Pose pose,
        IReadOnlyList<HandContactTarget>? targets,
        HandContactOptions? options = null,
        IList<Diagnostic>? diagnostics = null)
    {
        Guard.NotNull(target);
        Guard.NotNull(pose);

        var opts = options ?? HandContactOptions.Default;
        opts.Validate();
        if (!opts.Enable || targets is null || targets.Count == 0)
        {
            return pose;
        }

        if (pose.LocalRotations.Length != target.Count)
        {
            throw new ArgumentException(
                $"Pose has {pose.LocalRotations.Length} joints, expected {target.Count} for skeleton '{target.Definition.Name}'.",
                nameof(pose));
        }

        var local = new Quaternion[target.Count];
        Array.Copy(pose.LocalRotations, local, local.Length);
        var world = new Quaternion[target.Count];
        var positions = new Vector3[target.Count];
        ComputeFk(target, local, pose.RootTranslation, world, positions);

        var modified = false;
        for (var i = 0; i < targets.Count; i++)
        {
            var contact = targets[i] ?? throw new ArgumentException("Hand contact target list cannot contain null entries.", nameof(targets));
            contact.Validate();
            if (contact.Weight <= 0f)
            {
                continue;
            }

            if (SolveArmInPlace(
                    target,
                    local,
                    world,
                    positions,
                    pose.RootTranslation,
                    contact,
                    contact.Weight,
                    opts,
                    diagnostics,
                    collector: null))
            {
                modified = true;
            }
        }

        if (!modified)
        {
            return pose;
        }

        ComputeFk(target, local, pose.RootTranslation, world, positions);
        return new Pose(local, pose.RootTranslation, positions);
    }

    /// <summary>
    /// Solves hand contact targets directly in place on a live <see cref="RuntimePoseBuffer"/>
    /// (recomputing cached world rotations, positions, and deltas) for real-time Unity or engine
    /// playback without allocating pose arrays on healthy reachable frames. Returns <c>true</c> if
    /// at least one arm was modified.
    /// </summary>
    public static bool SolveBuffer(
        RuntimePoseBuffer buffer,
        IReadOnlyList<HandContactTarget>? targets,
        HandContactOptions? options = null,
        RuntimeDiagnosticsCollector? diagnostics = null)
    {
        Guard.NotNull(buffer);

        var opts = options ?? HandContactOptions.Default;
        opts.Validate();
        if (!opts.Enable || targets is null || targets.Count == 0)
        {
            return false;
        }

        var skeleton = buffer.Skeleton;
        var local = buffer.LocalRotationsArray;
        var world = buffer.WorldRotationsArray;
        var positions = buffer.WorldPositionsArray;

        var modified = false;
        for (var i = 0; i < targets.Count; i++)
        {
            var contact = targets[i] ?? throw new ArgumentException("Hand contact target list cannot contain null entries.", nameof(targets));
            contact.Validate();
            if (contact.Weight <= 0f)
            {
                continue;
            }

            if (SolveArmInPlace(
                    skeleton,
                    local,
                    world,
                    positions,
                    buffer.RootTranslation,
                    contact,
                    contact.Weight,
                    opts,
                    diagnostics: null,
                    collector: diagnostics))
            {
                modified = true;
            }
        }

        if (modified)
        {
            buffer.RefreshKinematicsInternal();
        }

        return modified;
    }

    /// <summary>
    /// Applies opt-in hand contact IK across every frame of <paramref name="poses"/> according to
    /// <paramref name="options"/> (static/span targets with smooth <see cref="HandContactOptions.BlendFrames"/>
    /// ramps and/or per-frame targets). When <paramref name="options"/> is <c>null</c>, disabled,
    /// or has no targets, returns <paramref name="poses"/> unchanged.
    /// </summary>
    public static IReadOnlyList<Pose> SolveClip(
        Skeleton target,
        IReadOnlyList<Pose> poses,
        HandContactOptions? options,
        IList<ClipDiagnostic>? diagnostics = null)
    {
        Guard.NotNull(target);
        Guard.NotNull(poses);

        if (options is null || !options.Enable || !options.HasAnyTargets || poses.Count == 0)
        {
            return poses;
        }

        options.Validate(poses.Count);

        var frameCount = poses.Count;
        var output = new Pose[frameCount];
        var diagIndexByKey = diagnostics is not null
            ? new Dictionary<(string Code, HumanoidJoint? Joint), int>()
            : null;
        var frameDiags = diagnostics is not null ? new List<Diagnostic>(2) : null;

        // Reusable scratch arrays per clip solve.
        var world = new Quaternion[target.Count];
        var positions = new Vector3[target.Count];

        for (var f = 0; f < frameCount; f++)
        {
            var pose = poses[f];
            if (pose.LocalRotations.Length != target.Count)
            {
                throw new ArgumentException(
                    $"Frame {f} pose has {pose.LocalRotations.Length} joints, expected {target.Count} for skeleton '{target.Definition.Name}'.",
                    nameof(poses));
            }

            var left = ResolveHandForFrame(HumanoidJoint.LeftHand, f, frameCount, options, out var leftWeight);
            var right = ResolveHandForFrame(HumanoidJoint.RightHand, f, frameCount, options, out var rightWeight);

            if ((left is null || leftWeight <= 0f) && (right is null || rightWeight <= 0f))
            {
                output[f] = pose;
                continue;
            }

            var local = new Quaternion[target.Count];
            Array.Copy(pose.LocalRotations, local, local.Length);
            ComputeFk(target, local, pose.RootTranslation, world, positions);

            frameDiags?.Clear();
            var modified = false;

            if (left is not null && leftWeight > 0f)
            {
                if (SolveArmInPlace(target, local, world, positions, pose.RootTranslation, left, leftWeight, options, frameDiags, collector: null))
                {
                    modified = true;
                }
            }

            if (right is not null && rightWeight > 0f)
            {
                if (SolveArmInPlace(target, local, world, positions, pose.RootTranslation, right, rightWeight, options, frameDiags, collector: null))
                {
                    modified = true;
                }
            }

            if (frameDiags is not null && diagnostics is not null)
            {
                for (var d = 0; d < frameDiags.Count; d++)
                {
                    AggregateDiagnostic(diagnostics, diagIndexByKey!, frameDiags[d], f);
                }
            }

            if (!modified)
            {
                output[f] = pose;
                continue;
            }

            ComputeFk(target, local, pose.RootTranslation, world, positions);
            var posCopy = new Vector3[target.Count];
            Array.Copy(positions, posCopy, posCopy.Length);
            output[f] = new Pose(local, pose.RootTranslation, posCopy);
        }

        return output;
    }

    private static HandContactTarget? ResolveHandForFrame(
        HumanoidJoint hand,
        int frame,
        int frameCount,
        HandContactOptions options,
        out float effectiveWeight)
    {
        effectiveWeight = 0f;

        // 1. Per-frame targets take precedence when present for this hand on this frame.
        if (options.TargetsPerFrame is not null)
        {
            var frameTargets = options.TargetsPerFrame[frame];
            if (frameTargets is not null)
            {
                for (var i = frameTargets.Count - 1; i >= 0; i--)
                {
                    var candidate = frameTargets[i];
                    if (candidate.Hand == hand)
                    {
                        effectiveWeight = candidate.Weight;
                        return candidate;
                    }
                }
            }
        }

        // 2. Static / span targets with smooth blend-in and blend-out over BlendFrames.
        if (options.Targets is not null)
        {
            HandContactTarget? best = null;
            var bestWeight = 0f;
            for (var i = 0; i < options.Targets.Count; i++)
            {
                var candidate = options.Targets[i];
                if (candidate.Hand != hand)
                {
                    continue;
                }

                var spanWeight = ComputeSpanWeight(frame, frameCount, candidate.StartFrame, candidate.EndFrame, options.BlendFrames);
                var w = candidate.Weight * spanWeight;
                if (w > bestWeight)
                {
                    bestWeight = w;
                    best = candidate;
                }
            }

            if (best is not null)
            {
                effectiveWeight = bestWeight;
                return best;
            }
        }

        return null;
    }

    private static float ComputeSpanWeight(int frame, int frameCount, int? startFrame, int? endFrame, int blendFrames)
    {
        var start = startFrame ?? 0;
        var end = endFrame ?? (frameCount - 1);

        if (frame >= start && frame <= end)
        {
            return 1f;
        }

        if (blendFrames <= 0)
        {
            return 0f;
        }

        if (frame < start)
        {
            var dist = start - frame;
            if (dist > blendFrames)
            {
                return 0f;
            }

            var t = 1f - (dist / (float)(blendFrames + 1));
            return SmoothStep(t);
        }
        else
        {
            var dist = frame - end;
            if (dist > blendFrames)
            {
                return 0f;
            }

            var t = 1f - (dist / (float)(blendFrames + 1));
            return SmoothStep(t);
        }
    }

    private static float SmoothStep(float t)
    {
        var c = Math.Clamp(t, 0f, 1f);
        return c * c * (3f - 2f * c);
    }

    private static bool SolveArmInPlace(
        Skeleton target,
        Quaternion[] local,
        Quaternion[] world,
        Vector3[] positions,
        Vector3 rootTranslation,
        HandContactTarget contact,
        float weight,
        HandContactOptions options,
        IList<Diagnostic>? diagnostics,
        RuntimeDiagnosticsCollector? collector)
    {
        var hand = contact.Hand;
        var upperJoint = hand == HumanoidJoint.LeftHand ? HumanoidJoint.LeftUpperArm : HumanoidJoint.RightUpperArm;
        var lowerJoint = hand == HumanoidJoint.LeftHand ? HumanoidJoint.LeftLowerArm : HumanoidJoint.RightLowerArm;
        var shoulderJoint = hand == HumanoidJoint.LeftHand ? HumanoidJoint.LeftShoulder : HumanoidJoint.RightShoulder;

        var upperIndex = target.IndexOf(upperJoint);
        var lowerIndex = target.IndexOf(lowerJoint);
        var handIndex = target.IndexOf(hand);
        if (upperIndex < 0 || lowerIndex < 0 || handIndex < 0)
        {
            var missing = upperIndex < 0 ? upperJoint : lowerIndex < 0 ? lowerJoint : hand;
            EmitDiagnostic(
                diagnostics,
                collector,
                DiagnosticCodes.RuntimeMissingBone,
                DiagnosticSeverity.Warning,
                $"Hand contact IK skipped for '{hand}': arm joint '{missing}' is missing on skeleton '{target.Definition.Name}'.",
                missing);
            return false;
        }

        var upperLength = Vector3.Distance(target.RestPosition(upperIndex), target.RestPosition(lowerIndex));
        var lowerLength = Vector3.Distance(target.RestPosition(lowerIndex), target.RestPosition(handIndex));
        if (!(upperLength > MinSegmentLength) || !(lowerLength > MinSegmentLength))
        {
            return false;
        }

        var bendRadians = options.MinElbowBendDegrees * (MathF.PI / 180f);
        var maxReach = MathF.Sqrt(
            upperLength * upperLength + lowerLength * lowerLength
            + 2f * upperLength * lowerLength * MathF.Cos(bendRadians));
        var minReach = MathF.Abs(upperLength - lowerLength) + 1e-4f;

        // Optional subtle clavicle/shoulder reach assist when ShoulderAllowanceDegrees > 0.
        var shoulderIndex = target.IndexOf(shoulderJoint);
        if (options.ShoulderAllowanceDegrees > 0f && shoulderIndex >= 0 && target.ParentOf(upperIndex) == shoulderIndex)
        {
            var currentDist = Vector3.Distance(positions[upperIndex], contact.Position);
            if (currentDist > maxReach * 0.90f)
            {
                ApplyShoulderAllowance(
                    target,
                    local,
                    world,
                    positions,
                    rootTranslation,
                    shoulderIndex,
                    upperIndex,
                    contact.Position,
                    options.ShoulderAllowanceDegrees * weight);
            }
        }

        var shoulderPos = positions[upperIndex];
        var fkElbow = positions[lowerIndex];
        var fkHand = positions[handIndex];

        var toTarget = contact.Position - shoulderPos;
        var distance = toTarget.Length();
        if (!float.IsFinite(distance))
        {
            return false;
        }

        Vector3 axis;
        if (distance > 1e-6f)
        {
            axis = toTarget / distance;
        }
        else
        {
            var fkArm = fkHand - shoulderPos;
            axis = fkArm.LengthSquared() > 1e-12f
                ? Vector3.Normalize(fkArm)
                : new Vector3(hand == HumanoidJoint.LeftHand ? 1f : -1f, 0f, 0f);
        }

        if (distance > maxReach + options.ReachToleranceMetres)
        {
            EmitDiagnostic(
                diagnostics,
                collector,
                DiagnosticCodes.HandContactOutOfReach,
                DiagnosticSeverity.Warning,
                $"Hand contact target for '{hand}' is beyond arm reach (distance {distance:F3} m vs max reach {maxReach:F3} m); clamped to reach.",
                hand);
        }
        else if (distance < minReach - options.ReachToleranceMetres)
        {
            EmitDiagnostic(
                diagnostics,
                collector,
                DiagnosticCodes.HandContactOutOfReach,
                DiagnosticSeverity.Warning,
                $"Hand contact target for '{hand}' is closer than minimum arm reach (distance {distance:F3} m vs min reach {minReach:F3} m); clamped to reach.",
                hand);
        }

        var reach = MathF.Min(MathF.Max(distance, minReach), maxReach);
        var pole = ResolveElbowPole(hand, axis, shoulderPos, fkElbow, upperLength, contact.ElbowPoleHint);

        // Law of cosines in the (axis, pole) plane.
        var along = (upperLength * upperLength - lowerLength * lowerLength + reach * reach) / (2f * reach);
        var heightSquared = MathF.Max(0f, upperLength * upperLength - along * along);
        var height = MathF.Sqrt(heightSquared);
        var solvedElbow = shoulderPos + axis * along + pole * height;
        var solvedHand = shoulderPos + axis * reach;

        var upperOldVec = fkElbow - shoulderPos;
        var lowerOldVec = fkHand - fkElbow;
        if (upperOldVec.LengthSquared() < 1e-12f || lowerOldVec.LengthSquared() < 1e-12f)
        {
            return false;
        }

        var upperOld = Vector3.Normalize(upperOldVec);
        var upperNew = Vector3.Normalize(solvedElbow - shoulderPos);
        var lowerOld = Vector3.Normalize(lowerOldVec);
        var lowerNew = Vector3.Normalize(solvedHand - solvedElbow);

        var upperWorldSolved = QuaternionMath.Multiply(QuaternionFromTo(upperOld, upperNew), world[upperIndex]);
        var lowerWorldSolved = QuaternionMath.Multiply(QuaternionFromTo(lowerOld, lowerNew), world[lowerIndex]);

        var upperWorld = weight >= 1f
            ? upperWorldSolved
            : QuaternionMath.Slerp(world[upperIndex], upperWorldSolved, weight);
        var lowerWorld = weight >= 1f
            ? lowerWorldSolved
            : QuaternionMath.Slerp(world[lowerIndex], lowerWorldSolved, weight);

        var desiredHandWorld = ResolveDesiredHandWorldRotation(target, handIndex, world[handIndex], contact);
        var handWorld = weight >= 1f
            ? desiredHandWorld
            : QuaternionMath.Slerp(world[handIndex], desiredHandWorld, weight);

        var upperParent = target.ParentOf(upperIndex);
        var upperParentWorld = upperParent >= 0 ? world[upperParent] : Quaternion.Identity;

        local[upperIndex] = QuaternionMath.Multiply(QuaternionMath.Conjugate(upperParentWorld), upperWorld);
        local[lowerIndex] = QuaternionMath.Multiply(QuaternionMath.Conjugate(upperWorld), lowerWorld);
        local[handIndex] = QuaternionMath.Multiply(QuaternionMath.Conjugate(lowerWorld), handWorld);

        // Refresh world transforms for this chain (and keep any subsequent hand solve consistent).
        world[upperIndex] = upperWorld;
        positions[lowerIndex] = shoulderPos + QuaternionMath.Rotate(target.RestLocalPosition(lowerIndex), upperWorld);
        world[lowerIndex] = lowerWorld;
        positions[handIndex] = positions[lowerIndex] + QuaternionMath.Rotate(target.RestLocalPosition(handIndex), lowerWorld);
        world[handIndex] = handWorld;

        return true;
    }

    private static void ApplyShoulderAllowance(
        Skeleton target,
        Quaternion[] local,
        Quaternion[] world,
        Vector3[] positions,
        Vector3 rootTranslation,
        int shoulderIndex,
        int upperIndex,
        Vector3 targetPos,
        float maxDegrees)
    {
        var clavStart = positions[shoulderIndex];
        var clavCurrent = positions[upperIndex] - clavStart;
        var clavDesired = targetPos - clavStart;
        if (clavCurrent.LengthSquared() < 1e-10f || clavDesired.LengthSquared() < 1e-10f)
        {
            return;
        }

        var fromDir = Vector3.Normalize(clavCurrent);
        var toDir = Vector3.Normalize(clavDesired);
        var dot = Math.Clamp(Vector3.Dot(fromDir, toDir), -1f, 1f);
        var angleDeg = MathF.Acos(dot) * (180f / MathF.PI);
        if (angleDeg < 1e-4f)
        {
            return;
        }

        var clampedDeg = MathF.Min(angleDeg, maxDegrees);
        var frac = clampedDeg / angleDeg;
        var fullDelta = QuaternionFromTo(fromDir, toDir);
        var partialDelta = QuaternionMath.Slerp(Quaternion.Identity, fullDelta, frac);

        var newShoulderWorld = QuaternionMath.Multiply(partialDelta, world[shoulderIndex]);
        var shoulderParent = target.ParentOf(shoulderIndex);
        var shoulderParentWorld = shoulderParent >= 0 ? world[shoulderParent] : Quaternion.Identity;
        local[shoulderIndex] = QuaternionMath.Multiply(QuaternionMath.Conjugate(shoulderParentWorld), newShoulderWorld);

        // Recompute full FK so shoulder, upper arm, lower arm, and hand stay exact.
        ComputeFk(target, local, rootTranslation, world, positions);
    }

    private static Vector3 ResolveElbowPole(
        HumanoidJoint hand,
        Vector3 axis,
        Vector3 shoulderPos,
        Vector3 fkElbow,
        float upperLength,
        Vector3? poleHint)
    {
        if (poleHint is { } hint)
        {
            var projHint = hint - axis * Vector3.Dot(hint, axis);
            if (projHint.LengthSquared() > 1e-12f)
            {
                return Vector3.Normalize(projHint);
            }
        }

        var fkVec = fkElbow - shoulderPos;
        var fkPerp = fkVec - axis * Vector3.Dot(fkVec, axis);
        var threshold = 0.02f * upperLength;
        if (fkPerp.LengthSquared() > threshold * threshold)
        {
            return Vector3.Normalize(fkPerp);
        }

        // Anatomical natural elbow bend fallback in right-handed glTF space (+X = left, +Y = up, +Z = forward):
        // slightly outward (+X for LeftHand, -X for RightHand), slightly down (-Y), and backward (-Z).
        var side = hand == HumanoidJoint.LeftHand ? 1f : -1f;
        var natural = new Vector3(0.35f * side, -0.40f, -0.85f);
        var naturalPerp = natural - axis * Vector3.Dot(natural, axis);
        if (naturalPerp.LengthSquared() > 1e-12f)
        {
            return Vector3.Normalize(naturalPerp);
        }

        if (fkPerp.LengthSquared() > 1e-12f)
        {
            return Vector3.Normalize(fkPerp);
        }

        var down = -Vector3.UnitY - axis * Vector3.Dot(-Vector3.UnitY, axis);
        return down.LengthSquared() > 1e-12f
            ? Vector3.Normalize(down)
            : Vector3.Normalize(Vector3.Cross(axis, Vector3.UnitZ));
    }

    private static Quaternion ResolveDesiredHandWorldRotation(
        Skeleton target,
        int handIndex,
        Quaternion currentHandWorld,
        HandContactTarget contact)
    {
        if (contact.Rotation is { } explicitRot)
        {
            return QuaternionMath.Normalize(explicitRot);
        }

        if (contact.SurfaceNormal is { } surfaceNormal)
        {
            // In canonical T-pose (+Y up, +Z forward, arms along +-X), the palm normal points downward (-Y).
            var palmLocal = QuaternionMath.Rotate(-Vector3.UnitY, QuaternionMath.Conjugate(target.RestWorldRotation(handIndex)));
            var currentPalmWorld = QuaternionMath.Rotate(palmLocal, currentHandWorld);
            var desiredPalmWorld = -Vector3.Normalize(surfaceNormal);
            var align = QuaternionFromTo(currentPalmWorld, desiredPalmWorld);
            return QuaternionMath.Multiply(align, currentHandWorld);
        }

        return currentHandWorld;
    }

    private static void ComputeFk(
        Skeleton target,
        Quaternion[] local,
        Vector3 rootTranslation,
        Quaternion[] world,
        Vector3[] positions)
    {
        for (var i = 0; i < local.Length; i++)
        {
            var parent = target.ParentOf(i);
            if (parent < 0)
            {
                world[i] = local[i];
                positions[i] = rootTranslation;
            }
            else
            {
                world[i] = QuaternionMath.Multiply(world[parent], local[i]);
                positions[i] = positions[parent] + QuaternionMath.Rotate(target.RestLocalPosition(i), world[parent]);
            }
        }
    }

    private static Quaternion QuaternionFromTo(Vector3 from, Vector3 to)
    {
        var a = Vector3.Normalize(from);
        var b = Vector3.Normalize(to);
        var dot = Vector3.Dot(a, b);
        if (dot > 0.9999999f)
        {
            return Quaternion.Identity;
        }

        if (dot < -0.9999999f)
        {
            var axis = Vector3.Cross(Vector3.UnitX, a);
            if (axis.LengthSquared() < 1e-8f)
            {
                axis = Vector3.Cross(Vector3.UnitY, a);
            }

            axis = Vector3.Normalize(axis);
            return Quaternion.CreateFromAxisAngle(axis, MathF.PI);
        }

        var cross = Vector3.Cross(a, b);
        return Quaternion.Normalize(new Quaternion(cross.X, cross.Y, cross.Z, 1f + dot));
    }

    private static void EmitDiagnostic(
        IList<Diagnostic>? list,
        RuntimeDiagnosticsCollector? collector,
        string code,
        DiagnosticSeverity severity,
        string message,
        HumanoidJoint joint)
    {
        if (list is not null)
        {
            list.Add(new Diagnostic(code, severity, message, joint));
        }

        collector?.Report(code, severity, message, joint);
    }

    private static void AggregateDiagnostic(
        IList<ClipDiagnostic> diagnostics,
        Dictionary<(string Code, HumanoidJoint? Joint), int> indexByKey,
        Diagnostic diagnostic,
        int frame)
    {
        var key = (diagnostic.Code, diagnostic.Joint);
        if (indexByKey.TryGetValue(key, out var index))
        {
            var existing = diagnostics[index];
            diagnostics[index] = existing with { OccurrenceCount = existing.OccurrenceCount + 1 };
        }
        else
        {
            indexByKey[key] = diagnostics.Count;
            diagnostics.Add(ClipDiagnostic.FromDiagnostic(diagnostic, frame));
        }
    }
}
