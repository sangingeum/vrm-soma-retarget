using System.Globalization;
using System.Numerics;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Collision;

namespace VrmSomaRetarget.Retarget;

/// <summary>
/// Deterministic, opt-in body–environment collision-awareness solver.
/// Evaluates the character's collision proxies (either a fitted <see cref="CollisionProfileDocument"/>
/// or default canonical skeleton proxies) against host-supplied <see cref="EnvironmentObstacle"/>
/// shapes in the posed frame and applies minimal bounded resolution in priority order:
/// (1) root/torso push, (2) arm two-bone IK push, (3) non-floor leg two-bone IK push.
/// </summary>
public static class CollisionAwarenessSolver
{
    private const float MinSegmentLength = 1e-5f;
    private const float MinBendRadians = 2f * (MathF.PI / 180f);

    private enum ProxyGroup
    {
        RootTorso = 0,
        LeftArm = 1,
        RightArm = 2,
        LeftLeg = 3,
        RightLeg = 4,
    }

    private struct PenetrationHit
    {
        public float Depth;
        public Vector3 Normal;
        public HumanoidJoint Joint;
        public int ObstacleIndex;
    }

    /// <summary>
    /// Measures the maximum body–environment penetration depth (in metres, <c>&gt;= 0</c>) for
    /// <paramref name="pose"/> against <paramref name="options"/>. Returns <c>0</c> when disabled
    /// or when no proxy penetrates an obstacle.
    /// </summary>
    public static float MeasureMaxPenetration(
        Skeleton target,
        Pose pose,
        CollisionAwarenessOptions? options)
    {
        Guard.NotNull(target);
        Guard.NotNull(pose);

        if (options is null || !options.HasActiveObstacles)
        {
            return 0f;
        }

        options.Validate();
        ValidatePoseLength(target, pose);

        var world = new Quaternion[target.Count];
        var positions = new Vector3[target.Count];
        ComputeFk(target, pose.LocalRotations, pose.RootTranslation, world, positions);

        return EvaluateOverallMaxPenetration(target, world, positions, options).Depth;
    }

    /// <summary>
    /// Measures the maximum body–environment penetration depth (in metres, <c>&gt;= 0</c>) on a
    /// live <see cref="RuntimePoseBuffer"/> with zero heap allocations.
    /// </summary>
    public static float MeasureMaxPenetration(
        RuntimePoseBuffer buffer,
        CollisionAwarenessOptions? options)
    {
        Guard.NotNull(buffer);

        if (options is null || !options.HasActiveObstacles)
        {
            return 0f;
        }

        options.Validate();
        return EvaluateOverallMaxPenetration(
            buffer.Skeleton,
            buffer.WorldRotationsArray,
            buffer.WorldPositionsArray,
            options).Depth;
    }

    /// <summary>
    /// Resolves body–environment penetrations on a single canonical <paramref name="pose"/>.
    /// When <paramref name="options"/> is <c>null</c>, disabled, has no active obstacles, or no
    /// proxy penetrates beyond <see cref="CollisionAwarenessOptions.PenetrationToleranceMetres"/>,
    /// returns <paramref name="pose"/> unchanged.
    /// </summary>
    public static Pose ResolvePose(
        Skeleton target,
        Pose pose,
        CollisionAwarenessOptions? options = null,
        IList<Diagnostic>? diagnostics = null)
    {
        Guard.NotNull(target);
        Guard.NotNull(pose);

        if (options is null || !options.HasActiveObstacles)
        {
            return pose;
        }

        options.Validate();
        ValidatePoseLength(target, pose);

        var local = new Quaternion[target.Count];
        Array.Copy(pose.LocalRotations, local, local.Length);
        var world = new Quaternion[target.Count];
        var positions = new Vector3[target.Count];
        var rootTranslation = pose.RootTranslation;
        ComputeFk(target, local, rootTranslation, world, positions);

        var modified = ResolveInPlace(
            target,
            local,
            world,
            positions,
            ref rootTranslation,
            options,
            diagnostics,
            collector: null);

        if (!modified)
        {
            return pose;
        }

        ComputeFk(target, local, rootTranslation, world, positions);
        return new Pose(local, rootTranslation, positions);
    }

    /// <summary>
    /// Resolves body–environment penetrations directly inside a live <see cref="RuntimePoseBuffer"/>.
    /// Allocates zero heap memory on collision-free frames and during steady-state resolution
    /// when no residual diagnostic is emitted. Returns <c>true</c> if the pose was modified.
    /// </summary>
    public static bool ResolveBuffer(
        RuntimePoseBuffer buffer,
        CollisionAwarenessOptions? options = null,
        RuntimeDiagnosticsCollector? diagnostics = null)
    {
        Guard.NotNull(buffer);

        if (options is null || !options.HasActiveObstacles)
        {
            return false;
        }

        options.Validate();
        var rootTranslation = buffer.RootTranslation;
        var modified = ResolveInPlace(
            buffer.Skeleton,
            buffer.LocalRotationsArray,
            buffer.WorldRotationsArray,
            buffer.WorldPositionsArray,
            ref rootTranslation,
            options,
            diagnostics: null,
            collector: diagnostics);

        if (modified)
        {
            buffer.SetRootAndSampleTimeInternal(rootTranslation, buffer.SampleTime);
            buffer.RefreshKinematicsInternal();
        }

        return modified;
    }

    /// <summary>
    /// Resolves body–environment penetrations across every frame of a pose sequence.
    /// When disabled or no obstacles are active, returns <paramref name="poses"/> unchanged.
    /// </summary>
    public static IReadOnlyList<Pose> ResolveClip(
        Skeleton target,
        IReadOnlyList<Pose> poses,
        CollisionAwarenessOptions? options = null,
        IList<ClipDiagnostic>? diagnostics = null)
    {
        Guard.NotNull(target);
        Guard.NotNull(poses);

        if (options is null || !options.HasActiveObstacles || poses.Count == 0)
        {
            return poses;
        }

        options.Validate();

        var resolved = new Pose[poses.Count];
        var anyModified = false;
        List<Diagnostic>? frameDiagnostics = diagnostics is not null ? new List<Diagnostic>(4) : null;
        Dictionary<(string Code, HumanoidJoint? Joint), int>? diagIndex = diagnostics is not null
            ? new Dictionary<(string Code, HumanoidJoint? Joint), int>()
            : null;

        for (var frame = 0; frame < poses.Count; frame++)
        {
            frameDiagnostics?.Clear();
            var pose = poses[frame];
            var next = ResolvePose(target, pose, options, frameDiagnostics);
            resolved[frame] = next;
            if (!ReferenceEquals(next, pose))
            {
                anyModified = true;
            }

            if (diagnostics is not null && frameDiagnostics is not null && diagIndex is not null)
            {
                for (var d = 0; d < frameDiagnostics.Count; d++)
                {
                    AggregateDiagnostic(diagnostics, diagIndex, frameDiagnostics[d], frame);
                }
            }
        }

        return anyModified ? resolved : poses;
    }

    private static bool ResolveInPlace(
        Skeleton target,
        Quaternion[] local,
        Quaternion[] world,
        Vector3[] positions,
        ref Vector3 rootTranslation,
        CollisionAwarenessOptions options,
        IList<Diagnostic>? diagnostics,
        RuntimeDiagnosticsCollector? collector)
    {
        var obstacles = options.Obstacles!;
        var hasFloorObstacle = HasEnabledFloorObstacle(obstacles);
        var baseRoot = rootTranslation;

        var leftHandIdx = target.IndexOf(HumanoidJoint.LeftHand);
        var rightHandIdx = target.IndexOf(HumanoidJoint.RightHand);
        var leftFootIdx = target.IndexOf(HumanoidJoint.LeftFoot);
        var rightFootIdx = target.IndexOf(HumanoidJoint.RightFoot);

        var baseLeftHand = leftHandIdx >= 0 ? positions[leftHandIdx] : Vector3.Zero;
        var baseRightHand = rightHandIdx >= 0 ? positions[rightHandIdx] : Vector3.Zero;
        var baseLeftFoot = leftFootIdx >= 0 ? positions[leftFootIdx] : Vector3.Zero;
        var baseRightFoot = rightFootIdx >= 0 ? positions[rightFootIdx] : Vector3.Zero;

        var modified = false;

        for (var iteration = 0; iteration < options.MaxIterations; iteration++)
        {
            var iterModified = false;

            // Priority 1: Root / Torso / Pelvis / Head push.
            if (options.ResolveRoot && options.MaxRootCorrectionMetres > 0f)
            {
                var rootHit = EvaluateGroupPenetration(target, world, positions, options, ProxyGroup.RootTorso);
                if (rootHit.Depth > options.PenetrationToleranceMetres)
                {
                    var delta = rootHit.Normal * rootHit.Depth;
                    if (options.RespectFloorContacts && hasFloorObstacle && delta.Y < 0f && (rootTranslation.Y + delta.Y) < baseRoot.Y)
                    {
                        delta.Y = baseRoot.Y - rootTranslation.Y;
                    }

                    var candidateRoot = rootTranslation + delta;
                    var totalOffset = candidateRoot - baseRoot;
                    var totalLen = totalOffset.Length();
                    if (totalLen > options.MaxRootCorrectionMetres && totalLen > 1e-6f)
                    {
                        candidateRoot = baseRoot + totalOffset * (options.MaxRootCorrectionMetres / totalLen);
                    }

                    if ((candidateRoot - rootTranslation).LengthSquared() > 1e-12f)
                    {
                        rootTranslation = candidateRoot;
                        ComputeFk(target, local, rootTranslation, world, positions);
                        iterModified = true;
                        modified = true;
                    }
                }
            }

            // Priority 2: Arm limb IK push (LeftArm, RightArm).
            if (options.ResolveArms && options.MaxLimbCorrectionMetres > 0f)
            {
                if (leftHandIdx >= 0)
                {
                    var hit = EvaluateGroupPenetration(target, world, positions, options, ProxyGroup.LeftArm);
                    if (hit.Depth > options.PenetrationToleranceMetres
                        && ResolveLimbPush(
                            target,
                            local,
                            world,
                            positions,
                            HumanoidJoint.LeftUpperArm,
                            HumanoidJoint.LeftLowerArm,
                            HumanoidJoint.LeftHand,
                            baseLeftHand,
                            hit.Normal * hit.Depth,
                            options.MaxLimbCorrectionMetres,
                            isArm: true,
                            isLeft: true))
                    {
                        ComputeFk(target, local, rootTranslation, world, positions);
                        iterModified = true;
                        modified = true;
                    }
                }

                if (rightHandIdx >= 0)
                {
                    var hit = EvaluateGroupPenetration(target, world, positions, options, ProxyGroup.RightArm);
                    if (hit.Depth > options.PenetrationToleranceMetres
                        && ResolveLimbPush(
                            target,
                            local,
                            world,
                            positions,
                            HumanoidJoint.RightUpperArm,
                            HumanoidJoint.RightLowerArm,
                            HumanoidJoint.RightHand,
                            baseRightHand,
                            hit.Normal * hit.Depth,
                            options.MaxLimbCorrectionMetres,
                            isArm: true,
                            isLeft: false))
                    {
                        ComputeFk(target, local, rootTranslation, world, positions);
                        iterModified = true;
                        modified = true;
                    }
                }
            }

            // Priority 3: Leg limb IK push (LeftLeg, RightLeg; skips IsFloor when RespectFloorContacts is true).
            if (options.ResolveLegs && options.MaxLimbCorrectionMetres > 0f)
            {
                if (leftFootIdx >= 0)
                {
                    var hit = EvaluateGroupPenetration(target, world, positions, options, ProxyGroup.LeftLeg);
                    if (hit.Depth > options.PenetrationToleranceMetres
                        && ResolveLimbPush(
                            target,
                            local,
                            world,
                            positions,
                            HumanoidJoint.LeftUpperLeg,
                            HumanoidJoint.LeftLowerLeg,
                            HumanoidJoint.LeftFoot,
                            baseLeftFoot,
                            hit.Normal * hit.Depth,
                            options.MaxLimbCorrectionMetres,
                            isArm: false,
                            isLeft: true))
                    {
                        ComputeFk(target, local, rootTranslation, world, positions);
                        iterModified = true;
                        modified = true;
                    }
                }

                if (rightFootIdx >= 0)
                {
                    var hit = EvaluateGroupPenetration(target, world, positions, options, ProxyGroup.RightLeg);
                    if (hit.Depth > options.PenetrationToleranceMetres
                        && ResolveLimbPush(
                            target,
                            local,
                            world,
                            positions,
                            HumanoidJoint.RightUpperLeg,
                            HumanoidJoint.RightLowerLeg,
                            HumanoidJoint.RightFoot,
                            baseRightFoot,
                            hit.Normal * hit.Depth,
                            options.MaxLimbCorrectionMetres,
                            isArm: false,
                            isLeft: false))
                    {
                        ComputeFk(target, local, rootTranslation, world, positions);
                        iterModified = true;
                        modified = true;
                    }
                }
            }

            if (!iterModified)
            {
                break;
            }
        }

        // Check residual penetration and emit diagnostic if unresolved beyond tolerance.
        if (diagnostics is not null || collector is not null)
        {
            var residual = EvaluateOverallMaxPenetration(target, world, positions, options);
            if (residual.Depth > options.DiagnosticToleranceMetres)
            {
                var obstacleName = residual.ObstacleIndex >= 0 && residual.ObstacleIndex < obstacles.Count
                    ? (string.IsNullOrEmpty(obstacles[residual.ObstacleIndex].Id)
                        ? $"obstacle#{residual.ObstacleIndex}"
                        : obstacles[residual.ObstacleIndex].Id)
                    : "obstacle";

                var message = string.Format(
                    CultureInfo.InvariantCulture,
                    "Residual body-environment penetration of {0:F1} mm remains on '{1}' against '{2}' after bounded collision resolution.",
                    residual.Depth * 1000f,
                    residual.Joint,
                    obstacleName);

                var diag = new Diagnostic(
                    DiagnosticCodes.CollisionPenetrationResidual,
                    DiagnosticSeverity.Warning,
                    message,
                    residual.Joint);

                diagnostics?.Add(diag);
                collector?.Report(diag);
            }
        }

        return modified;
    }

    private static bool ResolveLimbPush(
        Skeleton target,
        Quaternion[] local,
        Quaternion[] world,
        Vector3[] positions,
        HumanoidJoint upperJoint,
        HumanoidJoint lowerJoint,
        HumanoidJoint endJoint,
        Vector3 baseEndPosition,
        Vector3 pushStep,
        float maxLimbCorrection,
        bool isArm,
        bool isLeft)
    {
        var upperIdx = target.IndexOf(upperJoint);
        var lowerIdx = target.IndexOf(lowerJoint);
        var endIdx = target.IndexOf(endJoint);
        if (upperIdx < 0 || lowerIdx < 0 || endIdx < 0)
        {
            return false;
        }

        var upperLen = Vector3.Distance(target.RestPosition(upperIdx), target.RestPosition(lowerIdx));
        var lowerLen = Vector3.Distance(target.RestPosition(lowerIdx), target.RestPosition(endIdx));
        if (!(upperLen > MinSegmentLength) || !(lowerLen > MinSegmentLength))
        {
            return false;
        }

        var rootPos = positions[upperIdx];
        var fkMid = positions[lowerIdx];
        var fkEnd = positions[endIdx];

        var desiredEnd = fkEnd + pushStep;
        var offsetFromBase = desiredEnd - baseEndPosition;
        var offsetLen = offsetFromBase.Length();
        if (offsetLen > maxLimbCorrection && offsetLen > 1e-6f)
        {
            desiredEnd = baseEndPosition + offsetFromBase * (maxLimbCorrection / offsetLen);
        }

        if ((desiredEnd - fkEnd).LengthSquared() <= 1e-12f)
        {
            return false;
        }

        var maxReach = MathF.Sqrt(
            upperLen * upperLen + lowerLen * lowerLen
            + 2f * upperLen * lowerLen * MathF.Cos(MinBendRadians));
        var minReach = MathF.Abs(upperLen - lowerLen) + 1e-4f;

        var toTarget = desiredEnd - rootPos;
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
            var fkLimb = fkEnd - rootPos;
            axis = fkLimb.LengthSquared() > 1e-12f
                ? Vector3.Normalize(fkLimb)
                : (isArm ? new Vector3(isLeft ? 1f : -1f, 0f, 0f) : -Vector3.UnitY);
        }

        var reach = MathF.Min(MathF.Max(distance, minReach), maxReach);

        // Bias pole vector along the push step so mid-joint (elbow/knee) penetrations also clear.
        var polePoint = fkMid + pushStep;
        var pole = ResolveLimbPole(axis, rootPos, polePoint, upperLen, isArm, isLeft);

        var along = (upperLen * upperLen - lowerLen * lowerLen + reach * reach) / (2f * reach);
        var heightSq = MathF.Max(0f, upperLen * upperLen - along * along);
        var height = MathF.Sqrt(heightSq);
        var solvedMid = rootPos + axis * along + pole * height;
        var solvedEnd = rootPos + axis * reach;

        var upperOldVec = fkMid - rootPos;
        var lowerOldVec = fkEnd - fkMid;
        if (upperOldVec.LengthSquared() < 1e-12f || lowerOldVec.LengthSquared() < 1e-12f)
        {
            return false;
        }

        var upperOld = Vector3.Normalize(upperOldVec);
        var upperNew = Vector3.Normalize(solvedMid - rootPos);
        var lowerOld = Vector3.Normalize(lowerOldVec);
        var lowerNew = Vector3.Normalize(solvedEnd - solvedMid);

        var upperWorld = QuaternionMath.Multiply(QuaternionFromTo(upperOld, upperNew), world[upperIdx]);
        var lowerWorld = QuaternionMath.Multiply(QuaternionFromTo(lowerOld, lowerNew), world[lowerIdx]);
        var endWorld = world[endIdx];

        var upperParent = target.ParentOf(upperIdx);
        var upperParentWorld = upperParent >= 0 ? world[upperParent] : Quaternion.Identity;

        local[upperIdx] = QuaternionMath.Multiply(QuaternionMath.Conjugate(upperParentWorld), upperWorld);
        local[lowerIdx] = QuaternionMath.Multiply(QuaternionMath.Conjugate(upperWorld), lowerWorld);
        local[endIdx] = QuaternionMath.Multiply(QuaternionMath.Conjugate(lowerWorld), endWorld);
        return true;
    }

    private static Vector3 ResolveLimbPole(
        Vector3 axis,
        Vector3 rootPos,
        Vector3 desiredMidPoint,
        float upperLen,
        bool isArm,
        bool isLeft)
    {
        var rel = desiredMidPoint - rootPos;
        var perp = rel - axis * Vector3.Dot(rel, axis);
        if (perp.LengthSquared() > (upperLen * 0.02f) * (upperLen * 0.02f))
        {
            return Vector3.Normalize(perp);
        }

        var fallback = isArm
            ? Vector3.Normalize(new Vector3(isLeft ? 0.25f : -0.25f, -0.35f, -0.90f))
            : Vector3.UnitZ;
        perp = fallback - axis * Vector3.Dot(fallback, axis);
        if (perp.LengthSquared() > 1e-8f)
        {
            return Vector3.Normalize(perp);
        }

        var alt = MathF.Abs(axis.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX;
        return Vector3.Normalize(Vector3.Cross(axis, alt));
    }

    private static PenetrationHit EvaluateOverallMaxPenetration(
        Skeleton target,
        Quaternion[] world,
        Vector3[] positions,
        CollisionAwarenessOptions options)
    {
        var best = default(PenetrationHit);
        best.ObstacleIndex = -1;

        var h0 = EvaluateGroupPenetration(target, world, positions, options, ProxyGroup.RootTorso);
        if (h0.Depth > best.Depth) best = h0;

        var h1 = EvaluateGroupPenetration(target, world, positions, options, ProxyGroup.LeftArm);
        if (h1.Depth > best.Depth) best = h1;

        var h2 = EvaluateGroupPenetration(target, world, positions, options, ProxyGroup.RightArm);
        if (h2.Depth > best.Depth) best = h2;

        var h3 = EvaluateGroupPenetration(target, world, positions, options, ProxyGroup.LeftLeg);
        if (h3.Depth > best.Depth) best = h3;

        var h4 = EvaluateGroupPenetration(target, world, positions, options, ProxyGroup.RightLeg);
        if (h4.Depth > best.Depth) best = h4;

        return best;
    }

    private static PenetrationHit EvaluateGroupPenetration(
        Skeleton target,
        Quaternion[] world,
        Vector3[] positions,
        CollisionAwarenessOptions options,
        ProxyGroup group)
    {
        var best = default(PenetrationHit);
        best.ObstacleIndex = -1;

        var obstacles = options.Obstacles;
        if (obstacles is null || obstacles.Count == 0)
        {
            return best;
        }

        var skipFloor = options.RespectFloorContacts && (group == ProxyGroup.LeftLeg || group == ProxyGroup.RightLeg);

        if (options.Profile is not null)
        {
            EvaluateProfileGroup(target, world, positions, options.Profile, obstacles, group, skipFloor, ref best);
            return best;
        }

        EvaluateDefaultGroup(target, world, positions, obstacles, group, skipFloor, ref best);
        return best;
    }

    private static void EvaluateProfileGroup(
        Skeleton target,
        Quaternion[] world,
        Vector3[] positions,
        CollisionProfileDocument profile,
        IReadOnlyList<EnvironmentObstacle> obstacles,
        ProxyGroup group,
        bool skipFloor,
        ref PenetrationHit best)
    {
        var primitives = profile.Primitives;
        for (var p = 0; p < primitives.Count; p++)
        {
            var prim = primitives[p];
            if (!TryParseBoneName(prim.Bone, out var joint))
            {
                continue;
            }

            if (ClassifyJoint(joint) != group)
            {
                continue;
            }

            var boneIdx = target.IndexOf(joint);
            if (boneIdx < 0)
            {
                continue;
            }

            var bonePos = positions[boneIdx];
            var boneRot = world[boneIdx];

            for (var o = 0; o < obstacles.Count; o++)
            {
                var obstacle = obstacles[o];
                if (!obstacle.Enabled || (skipFloor && obstacle.IsFloor))
                {
                    continue;
                }

                EvaluatePrimitiveAgainstObstacle(prim, bonePos, boneRot, obstacle, o, joint, ref best);
            }
        }
    }

    private static void EvaluatePrimitiveAgainstObstacle(
        CollisionProfilePrimitive prim,
        Vector3 bonePos,
        Quaternion boneRot,
        EnvironmentObstacle obstacle,
        int obstacleIndex,
        HumanoidJoint joint,
        ref PenetrationHit best)
    {
        switch (prim.Kind)
        {
            case CollisionProfileSchema.CapsuleKind:
            {
                CollisionPrimitiveGeometry.CapsuleEndpoints(prim, out var headLocal, out var tailLocal);
                var worldA = bonePos + Vector3.Transform(headLocal, boneRot);
                var worldB = bonePos + Vector3.Transform(tailLocal, boneRot);
                var effRadius = prim.Radius + prim.Thickness;
                var sd = obstacle.EvaluateCapsule(worldA, worldB, effRadius, out _, out var normal);
                RecordIfDeeper(-sd, normal, joint, obstacleIndex, ref best);
                break;
            }

            case CollisionProfileSchema.BoxKind:
            {
                var localCenter = CollisionPrimitiveGeometry.ToVector3(prim.LocalCenter!);
                var half = CollisionPrimitiveGeometry.ToVector3(prim.LocalHalfExtents!);
                var localRot = CollisionPrimitiveGeometry.ToQuaternion(prim.LocalRotation!);
                var thickness = prim.Thickness;

                // Evaluate box center, 6 face centers, and 8 corners (15 stack samples, 0 alloc).
                EvaluateLocalBoxSample(localCenter, Vector3.Zero, localRot, bonePos, boneRot, thickness, obstacle, obstacleIndex, joint, ref best);

                EvaluateLocalBoxSample(localCenter, new Vector3(half.X, 0f, 0f), localRot, bonePos, boneRot, thickness, obstacle, obstacleIndex, joint, ref best);
                EvaluateLocalBoxSample(localCenter, new Vector3(-half.X, 0f, 0f), localRot, bonePos, boneRot, thickness, obstacle, obstacleIndex, joint, ref best);
                EvaluateLocalBoxSample(localCenter, new Vector3(0f, half.Y, 0f), localRot, bonePos, boneRot, thickness, obstacle, obstacleIndex, joint, ref best);
                EvaluateLocalBoxSample(localCenter, new Vector3(0f, -half.Y, 0f), localRot, bonePos, boneRot, thickness, obstacle, obstacleIndex, joint, ref best);
                EvaluateLocalBoxSample(localCenter, new Vector3(0f, 0f, half.Z), localRot, bonePos, boneRot, thickness, obstacle, obstacleIndex, joint, ref best);
                EvaluateLocalBoxSample(localCenter, new Vector3(0f, 0f, -half.Z), localRot, bonePos, boneRot, thickness, obstacle, obstacleIndex, joint, ref best);

                for (var sx = -1; sx <= 1; sx += 2)
                {
                    for (var sy = -1; sy <= 1; sy += 2)
                    {
                        for (var sz = -1; sz <= 1; sz += 2)
                        {
                            EvaluateLocalBoxSample(
                                localCenter,
                                new Vector3(sx * half.X, sy * half.Y, sz * half.Z),
                                localRot,
                                bonePos,
                                boneRot,
                                thickness,
                                obstacle,
                                obstacleIndex,
                                joint,
                                ref best);
                        }
                    }
                }

                break;
            }

            case CollisionProfileSchema.ConvexHullKind:
            {
                var verts = prim.ConvexHullVertices;
                if (verts is null)
                {
                    break;
                }

                var thickness = prim.Thickness;
                for (var i = 0; i < verts.Count; i++)
                {
                    var vLocal = CollisionPrimitiveGeometry.ToVector3(verts[i]);
                    var vWorld = bonePos + Vector3.Transform(vLocal, boneRot);
                    var sd = obstacle.EvaluateSphere(vWorld, thickness, out var normal);
                    RecordIfDeeper(-sd, normal, joint, obstacleIndex, ref best);
                }

                break;
            }
        }
    }

    private static void EvaluateLocalBoxSample(
        Vector3 localCenter,
        Vector3 boxOffset,
        Quaternion localRot,
        Vector3 bonePos,
        Quaternion boneRot,
        float thickness,
        EnvironmentObstacle obstacle,
        int obstacleIndex,
        HumanoidJoint joint,
        ref PenetrationHit best)
    {
        var pBoneLocal = localCenter + Vector3.Transform(boxOffset, localRot);
        var pWorld = bonePos + Vector3.Transform(pBoneLocal, boneRot);
        var sd = obstacle.EvaluateSphere(pWorld, thickness, out var normal);
        RecordIfDeeper(-sd, normal, joint, obstacleIndex, ref best);
    }

    private static void EvaluateDefaultGroup(
        Skeleton target,
        Quaternion[] world,
        Vector3[] positions,
        IReadOnlyList<EnvironmentObstacle> obstacles,
        ProxyGroup group,
        bool skipFloor,
        ref PenetrationHit best)
    {
        var hipHeight = target.HipHeight > 1e-4f ? target.HipHeight : 0.90f;
        var scale = Math.Clamp(hipHeight / 0.90f, 0.5f, 1.5f);

        for (var o = 0; o < obstacles.Count; o++)
        {
            var obstacle = obstacles[o];
            if (!obstacle.Enabled || (skipFloor && obstacle.IsFloor))
            {
                continue;
            }

            switch (group)
            {
                case ProxyGroup.RootTorso:
                {
                    var hipsIdx = target.IndexOf(HumanoidJoint.Hips);
                    if (hipsIdx >= 0)
                    {
                        var pelvisRadius = Math.Clamp(0.11f * hipHeight, 0.07f, 0.14f);
                        var sdPelvis = obstacle.EvaluateSphere(positions[hipsIdx], pelvisRadius, out var nPelvis);
                        RecordIfDeeper(-sdPelvis, nPelvis, HumanoidJoint.Hips, o, ref best);

                        var topTorsoIdx = target.IndexOf(HumanoidJoint.UpperChest);
                        var topJoint = HumanoidJoint.UpperChest;
                        if (topTorsoIdx < 0)
                        {
                            topTorsoIdx = target.IndexOf(HumanoidJoint.Chest);
                            topJoint = HumanoidJoint.Chest;
                        }

                        if (topTorsoIdx < 0)
                        {
                            topTorsoIdx = target.IndexOf(HumanoidJoint.Spine);
                            topJoint = HumanoidJoint.Spine;
                        }

                        if (topTorsoIdx >= 0)
                        {
                            var torsoRadius = Math.Clamp(0.12f * hipHeight, 0.08f, 0.15f);
                            var sdTorso = obstacle.EvaluateCapsule(positions[hipsIdx], positions[topTorsoIdx], torsoRadius, out _, out var nTorso);
                            RecordIfDeeper(-sdTorso, nTorso, topJoint, o, ref best);
                        }
                    }

                    var headIdx = target.IndexOf(HumanoidJoint.Head);
                    if (headIdx >= 0)
                    {
                        var headCenter = positions[headIdx] + Vector3.Transform(new Vector3(0f, 0.07f * hipHeight, 0f), world[headIdx]);
                        var headRadius = Math.Clamp(0.095f * hipHeight, 0.07f, 0.12f);
                        var sdHead = obstacle.EvaluateSphere(headCenter, headRadius, out var nHead);
                        RecordIfDeeper(-sdHead, nHead, HumanoidJoint.Head, o, ref best);
                    }

                    break;
                }

                case ProxyGroup.LeftArm:
                    EvaluateLimbDefaultProxies(
                        target, positions, obstacle, o,
                        HumanoidJoint.LeftUpperArm, HumanoidJoint.LeftLowerArm, HumanoidJoint.LeftHand,
                        0.045f * scale, 0.038f * scale, 0.042f * scale,
                        ref best);
                    break;

                case ProxyGroup.RightArm:
                    EvaluateLimbDefaultProxies(
                        target, positions, obstacle, o,
                        HumanoidJoint.RightUpperArm, HumanoidJoint.RightLowerArm, HumanoidJoint.RightHand,
                        0.045f * scale, 0.038f * scale, 0.042f * scale,
                        ref best);
                    break;

                case ProxyGroup.LeftLeg:
                    EvaluateLimbDefaultProxies(
                        target, positions, obstacle, o,
                        HumanoidJoint.LeftUpperLeg, HumanoidJoint.LeftLowerLeg, HumanoidJoint.LeftFoot,
                        0.065f * scale, 0.048f * scale, 0.045f * scale,
                        ref best);
                    break;

                case ProxyGroup.RightLeg:
                    EvaluateLimbDefaultProxies(
                        target, positions, obstacle, o,
                        HumanoidJoint.RightUpperLeg, HumanoidJoint.RightLowerLeg, HumanoidJoint.RightFoot,
                        0.065f * scale, 0.048f * scale, 0.045f * scale,
                        ref best);
                    break;
            }
        }
    }

    private static void EvaluateLimbDefaultProxies(
        Skeleton target,
        Vector3[] positions,
        EnvironmentObstacle obstacle,
        int obstacleIndex,
        HumanoidJoint upperJoint,
        HumanoidJoint lowerJoint,
        HumanoidJoint endJoint,
        float upperRadius,
        float lowerRadius,
        float endRadius,
        ref PenetrationHit best)
    {
        var upperIdx = target.IndexOf(upperJoint);
        var lowerIdx = target.IndexOf(lowerJoint);
        var endIdx = target.IndexOf(endJoint);

        if (upperIdx >= 0 && lowerIdx >= 0)
        {
            var sdUpper = obstacle.EvaluateCapsule(positions[upperIdx], positions[lowerIdx], upperRadius, out _, out var nUpper);
            RecordIfDeeper(-sdUpper, nUpper, upperJoint, obstacleIndex, ref best);
        }

        if (lowerIdx >= 0 && endIdx >= 0)
        {
            var sdLower = obstacle.EvaluateCapsule(positions[lowerIdx], positions[endIdx], lowerRadius, out _, out var nLower);
            RecordIfDeeper(-sdLower, nLower, lowerJoint, obstacleIndex, ref best);
        }

        if (endIdx >= 0)
        {
            var sdEnd = obstacle.EvaluateSphere(positions[endIdx], endRadius, out var nEnd);
            RecordIfDeeper(-sdEnd, nEnd, endJoint, obstacleIndex, ref best);
        }
    }

    private static void RecordIfDeeper(
        float depth,
        Vector3 normal,
        HumanoidJoint joint,
        int obstacleIndex,
        ref PenetrationHit best)
    {
        if (depth > best.Depth)
        {
            best.Depth = depth;
            best.Normal = normal;
            best.Joint = joint;
            best.ObstacleIndex = obstacleIndex;
        }
    }

    private static bool HasEnabledFloorObstacle(IReadOnlyList<EnvironmentObstacle> obstacles)
    {
        for (var i = 0; i < obstacles.Count; i++)
        {
            if (obstacles[i].Enabled && obstacles[i].IsFloor)
            {
                return true;
            }
        }

        return false;
    }

    private static ProxyGroup ClassifyJoint(HumanoidJoint joint)
    {
        switch (joint)
        {
            case HumanoidJoint.LeftUpperArm:
            case HumanoidJoint.LeftLowerArm:
            case HumanoidJoint.LeftHand:
            case HumanoidJoint.LeftThumbMetacarpal:
            case HumanoidJoint.LeftThumbProximal:
            case HumanoidJoint.LeftThumbDistal:
            case HumanoidJoint.LeftIndexProximal:
            case HumanoidJoint.LeftIndexIntermediate:
            case HumanoidJoint.LeftIndexDistal:
            case HumanoidJoint.LeftMiddleProximal:
            case HumanoidJoint.LeftMiddleIntermediate:
            case HumanoidJoint.LeftMiddleDistal:
            case HumanoidJoint.LeftRingProximal:
            case HumanoidJoint.LeftRingIntermediate:
            case HumanoidJoint.LeftRingDistal:
            case HumanoidJoint.LeftLittleProximal:
            case HumanoidJoint.LeftLittleIntermediate:
            case HumanoidJoint.LeftLittleDistal:
            case HumanoidJoint.LeftHandThumbEnd:
            case HumanoidJoint.LeftHandMiddleEnd:
                return ProxyGroup.LeftArm;

            case HumanoidJoint.RightUpperArm:
            case HumanoidJoint.RightLowerArm:
            case HumanoidJoint.RightHand:
            case HumanoidJoint.RightThumbMetacarpal:
            case HumanoidJoint.RightThumbProximal:
            case HumanoidJoint.RightThumbDistal:
            case HumanoidJoint.RightIndexProximal:
            case HumanoidJoint.RightIndexIntermediate:
            case HumanoidJoint.RightIndexDistal:
            case HumanoidJoint.RightMiddleProximal:
            case HumanoidJoint.RightMiddleIntermediate:
            case HumanoidJoint.RightMiddleDistal:
            case HumanoidJoint.RightRingProximal:
            case HumanoidJoint.RightRingIntermediate:
            case HumanoidJoint.RightRingDistal:
            case HumanoidJoint.RightLittleProximal:
            case HumanoidJoint.RightLittleIntermediate:
            case HumanoidJoint.RightLittleDistal:
            case HumanoidJoint.RightHandThumbEnd:
            case HumanoidJoint.RightHandMiddleEnd:
                return ProxyGroup.RightArm;

            case HumanoidJoint.LeftUpperLeg:
            case HumanoidJoint.LeftLowerLeg:
            case HumanoidJoint.LeftFoot:
            case HumanoidJoint.LeftToes:
                return ProxyGroup.LeftLeg;

            case HumanoidJoint.RightUpperLeg:
            case HumanoidJoint.RightLowerLeg:
            case HumanoidJoint.RightFoot:
            case HumanoidJoint.RightToes:
                return ProxyGroup.RightLeg;

            default:
                return ProxyGroup.RootTorso;
        }
    }

    private static bool TryParseBoneName(string boneName, out HumanoidJoint joint)
    {
        if (string.IsNullOrWhiteSpace(boneName))
        {
            joint = default;
            return false;
        }

        // Allocation-free fast path for all body bones used in collision profiles.
        if (boneName.Equals("hips", StringComparison.OrdinalIgnoreCase)) { joint = HumanoidJoint.Hips; return true; }
        if (boneName.Equals("spine", StringComparison.OrdinalIgnoreCase)) { joint = HumanoidJoint.Spine; return true; }
        if (boneName.Equals("chest", StringComparison.OrdinalIgnoreCase)) { joint = HumanoidJoint.Chest; return true; }
        if (boneName.Equals("upperChest", StringComparison.OrdinalIgnoreCase)) { joint = HumanoidJoint.UpperChest; return true; }
        if (boneName.Equals("neck", StringComparison.OrdinalIgnoreCase)) { joint = HumanoidJoint.Neck; return true; }
        if (boneName.Equals("head", StringComparison.OrdinalIgnoreCase)) { joint = HumanoidJoint.Head; return true; }
        if (boneName.Equals("leftShoulder", StringComparison.OrdinalIgnoreCase)) { joint = HumanoidJoint.LeftShoulder; return true; }
        if (boneName.Equals("leftUpperArm", StringComparison.OrdinalIgnoreCase)) { joint = HumanoidJoint.LeftUpperArm; return true; }
        if (boneName.Equals("leftLowerArm", StringComparison.OrdinalIgnoreCase)) { joint = HumanoidJoint.LeftLowerArm; return true; }
        if (boneName.Equals("leftHand", StringComparison.OrdinalIgnoreCase)) { joint = HumanoidJoint.LeftHand; return true; }
        if (boneName.Equals("rightShoulder", StringComparison.OrdinalIgnoreCase)) { joint = HumanoidJoint.RightShoulder; return true; }
        if (boneName.Equals("rightUpperArm", StringComparison.OrdinalIgnoreCase)) { joint = HumanoidJoint.RightUpperArm; return true; }
        if (boneName.Equals("rightLowerArm", StringComparison.OrdinalIgnoreCase)) { joint = HumanoidJoint.RightLowerArm; return true; }
        if (boneName.Equals("rightHand", StringComparison.OrdinalIgnoreCase)) { joint = HumanoidJoint.RightHand; return true; }
        if (boneName.Equals("leftUpperLeg", StringComparison.OrdinalIgnoreCase)) { joint = HumanoidJoint.LeftUpperLeg; return true; }
        if (boneName.Equals("leftLowerLeg", StringComparison.OrdinalIgnoreCase)) { joint = HumanoidJoint.LeftLowerLeg; return true; }
        if (boneName.Equals("leftFoot", StringComparison.OrdinalIgnoreCase)) { joint = HumanoidJoint.LeftFoot; return true; }
        if (boneName.Equals("leftToes", StringComparison.OrdinalIgnoreCase)) { joint = HumanoidJoint.LeftToes; return true; }
        if (boneName.Equals("rightUpperLeg", StringComparison.OrdinalIgnoreCase)) { joint = HumanoidJoint.RightUpperLeg; return true; }
        if (boneName.Equals("rightLowerLeg", StringComparison.OrdinalIgnoreCase)) { joint = HumanoidJoint.RightLowerLeg; return true; }
        if (boneName.Equals("rightFoot", StringComparison.OrdinalIgnoreCase)) { joint = HumanoidJoint.RightFoot; return true; }
        if (boneName.Equals("rightToes", StringComparison.OrdinalIgnoreCase)) { joint = HumanoidJoint.RightToes; return true; }

        return Enum.TryParse(boneName, ignoreCase: true, out joint);
    }

    private static void ComputeFk(
        Skeleton target,
        Quaternion[] local,
        Vector3 rootTranslation,
        Quaternion[] world,
        Vector3[] positions)
    {
        for (var i = 0; i < target.Count; i++)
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
        var dot = Math.Clamp(Vector3.Dot(from, to), -1f, 1f);
        if (dot > 1f - 1e-6f)
        {
            return Quaternion.Identity;
        }

        if (dot < -1f + 1e-6f)
        {
            var ortho = MathF.Abs(from.X) < 0.9f ? Vector3.UnitX : Vector3.UnitY;
            var axis = Vector3.Normalize(Vector3.Cross(from, ortho));
            return Quaternion.CreateFromAxisAngle(axis, MathF.PI);
        }

        var cross = Vector3.Cross(from, to);
        var w = MathF.Sqrt(from.LengthSquared() * to.LengthSquared()) + dot;
        var q = new Quaternion(cross.X, cross.Y, cross.Z, w);
        return q.LengthSquared() > 1e-12f ? Quaternion.Normalize(q) : Quaternion.Identity;
    }

    private static void ValidatePoseLength(Skeleton target, Pose pose)
    {
        if (pose.LocalRotations.Length != target.Count)
        {
            throw new ArgumentException(
                $"Pose has {pose.LocalRotations.Length} joints, expected {target.Count} for skeleton '{target.Definition.Name}'.",
                nameof(pose));
        }
    }

    private static void AggregateDiagnostic(
        IList<ClipDiagnostic> target,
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
