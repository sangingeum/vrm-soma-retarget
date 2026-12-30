using System.Collections.ObjectModel;
using System.Numerics;
using VrmSomaRetarget.Canonical;

namespace VrmSomaRetarget.Retarget;

/// <summary>
/// Deterministic opt-in anatomical joint-limit solver using canonical rest-relative swing-twist
/// clamping (<c>q_rel(b) = O(p) * A(b) * O(b)^-1</c>). Works identically across VRM 1.0, VRM 0.x,
/// and SOMA skeletons regardless of per-rig authoring bone orientations.
/// </summary>
/// <remarks>
/// <para>
/// Default anatomical ranges in <see cref="DefaultLimits"/> are animation-safe approximations
/// adapted from standard clinical joint range-of-motion tables (American Academy of Orthopaedic
/// Surgeons, <em>Joint Motion: Method of Measuring and Recording</em>; Norkin &amp; White,
/// <em>Measurement of Joint Motion</em>) expressed in canonical right-handed T-pose coordinates
/// (<c>+X</c> left, <c>+Y</c> up, <c>+Z</c> forward). They are documented engineering limits for
/// preventing impossible humanoid rotations, not a medical standard.
/// </para>
/// </remarks>
public static class JointLimitSolver
{
    private const float DegToRad = MathF.PI / 180f;
    private const float RadToDeg = 180f / MathF.PI;
    private const float ClampEpsilonDegrees = 1e-4f;

    private static readonly Dictionary<HumanoidJoint, JointLimit> DefaultLimitsMutable = BuildDefaultLimits();

    /// <summary>
    /// Auditable default anatomical joint-limit table (21 core humanoid joints: spine/chest/upperChest,
    /// neck/head, shoulders, upper/lower arms, hands, upper/lower legs, feet, and toes).
    /// </summary>
    public static IReadOnlyDictionary<HumanoidJoint, JointLimit> DefaultLimits { get; } =
        new ReadOnlyDictionary<HumanoidJoint, JointLimit>(DefaultLimitsMutable);

    /// <summary>
    /// Clamps any joint in <paramref name="pose"/> whose canonical rest-relative rotation exceeds
    /// its configured <see cref="JointLimit"/>, returning the clamped <see cref="Pose"/>. When
    /// <paramref name="options"/> is disabled or every joint is already within limits, returns
    /// <paramref name="pose"/> unchanged. Emits <see cref="DiagnosticCodes.JointLimitClamped"/>
    /// (<see cref="DiagnosticSeverity.Warning"/>) to <paramref name="diagnostics"/> for each joint
    /// exceeding its limit by more than <see cref="JointLimitOptions.DiagnosticToleranceDegrees"/>.
    /// </summary>
    public static Pose ClampPose(
        Skeleton target,
        Pose pose,
        JointLimitOptions? options = null,
        IList<Diagnostic>? diagnostics = null)
    {
        Guard.NotNull(target);
        Guard.NotNull(pose);

        var opts = options ?? JointLimitOptions.Default;
        opts.Validate();
        if (!opts.Enable)
        {
            return pose;
        }

        if (pose.LocalRotations.Length != target.Count)
        {
            throw new ArgumentException(
                $"Pose has {pose.LocalRotations.Length} joints, expected {target.Count} for skeleton '{target.Definition.Name}'.",
                nameof(pose));
        }

        Quaternion[]? local = null;

        for (var i = 0; i < target.Count; i++)
        {
            if (i == target.RootIndex)
            {
                continue;
            }

            var semantic = target.SemanticOf(i);
            if (!TryGetLimit(semantic, opts, out var limit))
            {
                continue;
            }

            var currentLocal = pose.LocalRotations[i];
            if (!TryClampJointLocal(target, i, currentLocal, limit, out var clampedLocal, out var excessDegrees))
            {
                continue;
            }

            if (local is null)
            {
                local = new Quaternion[target.Count];
                Array.Copy(pose.LocalRotations, local, local.Length);
            }

            local[i] = clampedLocal;

            if (diagnostics is not null && excessDegrees > opts.DiagnosticToleranceDegrees)
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.JointLimitClamped,
                    DiagnosticSeverity.Warning,
                    $"Joint '{semantic}' exceeded anatomical limit by {excessDegrees:F1} deg; clamped into allowed range.",
                    semantic));
            }
        }

        if (local is null)
        {
            return pose;
        }

        var positions = target.JointPositions(new Pose(local, pose.RootTranslation));
        return new Pose(local, pose.RootTranslation, positions);
    }

    /// <summary>
    /// Clamps joint rotations directly in place on a live <see cref="RuntimePoseBuffer"/>
    /// (refreshing cached FK kinematics only when at least one joint was clamped) with zero heap
    /// allocations on legal frames. Returns <c>true</c> if any joint was clamped.
    /// </summary>
    public static bool ClampBuffer(
        RuntimePoseBuffer buffer,
        JointLimitOptions? options = null,
        RuntimeDiagnosticsCollector? diagnostics = null)
    {
        Guard.NotNull(buffer);

        var opts = options ?? JointLimitOptions.Default;
        opts.Validate();
        if (!opts.Enable)
        {
            return false;
        }

        var target = buffer.Skeleton;
        var local = buffer.LocalRotationsArray;
        var modified = false;

        for (var i = 0; i < target.Count; i++)
        {
            if (i == target.RootIndex)
            {
                continue;
            }

            var semantic = target.SemanticOf(i);
            if (!TryGetLimit(semantic, opts, out var limit))
            {
                continue;
            }

            if (!TryClampJointLocal(target, i, local[i], limit, out var clampedLocal, out var excessDegrees))
            {
                continue;
            }

            local[i] = clampedLocal;
            modified = true;

            if (diagnostics is not null
                && excessDegrees > opts.DiagnosticToleranceDegrees
                && diagnostics.MinimumSeverity <= DiagnosticSeverity.Warning)
            {
                diagnostics.Report(
                    DiagnosticCodes.JointLimitClamped,
                    DiagnosticSeverity.Warning,
                    $"Joint '{semantic}' exceeded anatomical limit by {excessDegrees:F1} deg; clamped into allowed range.",
                    semantic);
            }
        }

        if (modified)
        {
            buffer.RefreshKinematicsInternal();
        }

        return modified;
    }

    /// <summary>
    /// Applies opt-in anatomical joint-limit clamping across every frame of <paramref name="poses"/>.
    /// When <paramref name="options"/> is <c>null</c> or disabled, returns <paramref name="poses"/>
    /// unchanged. Aggregates per-joint <see cref="DiagnosticCodes.JointLimitClamped"/> entries into
    /// <paramref name="diagnostics"/> (recording the first clamped frame and total occurrence count).
    /// </summary>
    public static IReadOnlyList<Pose> ClampClip(
        Skeleton target,
        IReadOnlyList<Pose> poses,
        JointLimitOptions? options,
        IList<ClipDiagnostic>? diagnostics = null)
    {
        Guard.NotNull(target);
        Guard.NotNull(poses);

        if (options is null || !options.Enable || poses.Count == 0)
        {
            return poses;
        }

        options.Validate();

        var frameCount = poses.Count;
        var output = new Pose[frameCount];
        var anyModified = false;

        var diagIndexByKey = diagnostics is not null
            ? new Dictionary<(string Code, HumanoidJoint? Joint), int>()
            : null;
        var frameDiags = diagnostics is not null ? new List<Diagnostic>(4) : null;

        for (var f = 0; f < frameCount; f++)
        {
            frameDiags?.Clear();
            var original = poses[f];
            var clamped = ClampPose(target, original, options, frameDiags);
            output[f] = clamped;
            if (!ReferenceEquals(clamped, original))
            {
                anyModified = true;
            }

            if (frameDiags is not null && diagnostics is not null)
            {
                for (var d = 0; d < frameDiags.Count; d++)
                {
                    AggregateDiagnostic(diagnostics, diagIndexByKey!, frameDiags[d], f);
                }
            }
        }

        return anyModified ? output : poses;
    }

    private static bool TryGetLimit(HumanoidJoint joint, JointLimitOptions options, out JointLimit limit)
    {
        if (options.Overrides is not null && options.Overrides.TryGetValue(joint, out var custom))
        {
            limit = custom;
            return true;
        }

        if (options.UseDefaultTable && DefaultLimitsMutable.TryGetValue(joint, out var def))
        {
            limit = def;
            return true;
        }

        limit = null!;
        return false;
    }

    private static bool TryClampJointLocal(
        Skeleton target,
        int jointIndex,
        Quaternion currentLocal,
        JointLimit limit,
        out Quaternion clampedLocal,
        out float excessDegrees)
    {
        var parentIndex = target.ParentOf(jointIndex);
        var restParentWorld = parentIndex >= 0 ? target.RestWorldRotation(parentIndex) : Quaternion.Identity;
        var restJointWorld = target.RestWorldRotation(jointIndex);

        // Canonical rest-relative rotation in T-pose axes: q_rel = O(p) * A(b) * O(b)^-1.
        var qRel = QuaternionMath.Multiply(
            QuaternionMath.Multiply(restParentWorld, QuaternionMath.Normalize(currentLocal)),
            QuaternionMath.Conjugate(restJointWorld));
        if (qRel.W < 0f)
        {
            qRel = Quaternion.Negate(qRel);
        }

        if (!TryClampCanonicalRelative(qRel, limit, out var qClamped, out excessDegrees))
        {
            clampedLocal = currentLocal;
            return false;
        }

        // Map back to the rig's authoring local frame: A'(b) = O(p)^-1 * q_rel' * O(b).
        var rebuilt = QuaternionMath.Multiply(
            QuaternionMath.Multiply(QuaternionMath.Conjugate(restParentWorld), qClamped),
            restJointWorld);
        clampedLocal = QuaternionMath.AlignSign(rebuilt, currentLocal);
        return true;
    }

    private static bool TryClampCanonicalRelative(
        Quaternion qRel,
        JointLimit limit,
        out Quaternion qClamped,
        out float excessDegrees)
    {
        var twistAxis = Vector3.Normalize(limit.TwistAxis);
        DecomposeSwingTwist(qRel, twistAxis, out var swing, out var twist, out var twistDegrees);

        var clampedTwistDegrees = Math.Clamp(twistDegrees, limit.MinTwistDegrees, limit.MaxTwistDegrees);
        var twistChanged = MathF.Abs(clampedTwistDegrees - twistDegrees) > ClampEpsilonDegrees;

        Quaternion clampedSwing = swing;
        bool swingChanged;

        if (limit.Kind == JointLimitKind.ConeTwist)
        {
            var v = new Vector3(swing.X, swing.Y, swing.Z);
            var vLen = v.Length();
            var swingDegrees = vLen > 1e-7f ? 2f * MathF.Atan2(vLen, swing.W) * RadToDeg : 0f;
            if (swingDegrees > limit.MaxSwingDegrees + ClampEpsilonDegrees)
            {
                swingChanged = true;
                clampedSwing = limit.MaxSwingDegrees > 1e-6f
                    ? Quaternion.CreateFromAxisAngle(v / vLen, limit.MaxSwingDegrees * DegToRad)
                    : Quaternion.Identity;
            }
            else
            {
                swingChanged = false;
            }
        }
        else
        {
            var hingeAxis = Vector3.Normalize(limit.HingeAxis - twistAxis * Vector3.Dot(limit.HingeAxis, twistAxis));
            var offAxis = Vector3.Normalize(Vector3.Cross(twistAxis, hingeAxis));

            var v = new Vector3(swing.X, swing.Y, swing.Z);
            var vLen = v.Length();
            float hingeDegrees = 0f;
            float offDegrees = 0f;
            if (vLen > 1e-7f)
            {
                var swingDegrees = 2f * MathF.Atan2(vLen, swing.W) * RadToDeg;
                var rotVec = (v / vLen) * swingDegrees;
                hingeDegrees = Vector3.Dot(rotVec, hingeAxis);
                offDegrees = Vector3.Dot(rotVec, offAxis);
            }

            var clampedHinge = Math.Clamp(hingeDegrees, limit.MinHingeDegrees, limit.MaxHingeDegrees);
            var clampedOff = Math.Clamp(offDegrees, -limit.MaxOffAxisDegrees, limit.MaxOffAxisDegrees);
            swingChanged = MathF.Abs(clampedHinge - hingeDegrees) > ClampEpsilonDegrees
                || MathF.Abs(clampedOff - offDegrees) > ClampEpsilonDegrees;

            if (swingChanged)
            {
                var clampedVec = hingeAxis * clampedHinge + offAxis * clampedOff;
                var clampedAngle = clampedVec.Length();
                clampedSwing = clampedAngle > 1e-6f
                    ? Quaternion.CreateFromAxisAngle(clampedVec / clampedAngle, clampedAngle * DegToRad)
                    : Quaternion.Identity;
            }
        }

        if (!swingChanged && !twistChanged)
        {
            qClamped = qRel;
            excessDegrees = 0f;
            return false;
        }

        var clampedTwist = twistChanged
            ? Quaternion.CreateFromAxisAngle(twistAxis, clampedTwistDegrees * DegToRad)
            : twist;

        qClamped = QuaternionMath.Multiply(clampedSwing, clampedTwist);
        excessDegrees = (float)QuaternionMath.AngleBetweenDegrees(qRel, qClamped);
        return excessDegrees > ClampEpsilonDegrees;
    }

    private static void DecomposeSwingTwist(
        Quaternion q,
        Vector3 unitTwistAxis,
        out Quaternion swing,
        out Quaternion twist,
        out float twistDegrees)
    {
        if (q.W < 0f)
        {
            q = Quaternion.Negate(q);
        }

        var v = new Vector3(q.X, q.Y, q.Z);
        var proj = Vector3.Dot(v, unitTwistAxis);
        var twistRaw = new Quaternion(
            unitTwistAxis.X * proj,
            unitTwistAxis.Y * proj,
            unitTwistAxis.Z * proj,
            q.W);

        if (twistRaw.LengthSquared() < 1e-12f)
        {
            twist = Quaternion.Identity;
            twistDegrees = 0f;
            swing = q;
            return;
        }

        twist = QuaternionMath.Normalize(twistRaw);
        if (twist.W < 0f)
        {
            twist = Quaternion.Negate(twist);
        }

        var signedSinHalf = Vector3.Dot(new Vector3(twist.X, twist.Y, twist.Z), unitTwistAxis);
        twistDegrees = 2f * MathF.Atan2(signedSinHalf, twist.W) * RadToDeg;

        swing = QuaternionMath.Multiply(q, QuaternionMath.Conjugate(twist));
        if (swing.W < 0f)
        {
            swing = Quaternion.Negate(swing);
        }
    }

    private static Dictionary<HumanoidJoint, JointLimit> BuildDefaultLimits()
    {
        var table = new Dictionary<HumanoidJoint, JointLimit>
        {
            // Spine & head (canonical +Y vertical axis; segmental approximations of AAOS / Norkin & White ROM).
            [HumanoidJoint.Spine] = JointLimit.Cone(Vector3.UnitY, maxSwingDegrees: 45f, minTwistDegrees: -40f, maxTwistDegrees: 40f),
            [HumanoidJoint.Chest] = JointLimit.Cone(Vector3.UnitY, maxSwingDegrees: 45f, minTwistDegrees: -40f, maxTwistDegrees: 40f),
            [HumanoidJoint.UpperChest] = JointLimit.Cone(Vector3.UnitY, maxSwingDegrees: 45f, minTwistDegrees: -40f, maxTwistDegrees: 40f),
            [HumanoidJoint.Neck] = JointLimit.Cone(Vector3.UnitY, maxSwingDegrees: 50f, minTwistDegrees: -60f, maxTwistDegrees: 60f),
            [HumanoidJoint.Head] = JointLimit.Cone(Vector3.UnitY, maxSwingDegrees: 45f, minTwistDegrees: -50f, maxTwistDegrees: 50f),

            // Left arm (+X lateral bone axis; elbow flexes forward around -Y with forearm pronation/supination twist).
            [HumanoidJoint.LeftShoulder] = JointLimit.Cone(Vector3.UnitX, maxSwingDegrees: 35f, minTwistDegrees: -25f, maxTwistDegrees: 25f),
            [HumanoidJoint.LeftUpperArm] = JointLimit.Cone(Vector3.UnitX, maxSwingDegrees: 135f, minTwistDegrees: -95f, maxTwistDegrees: 95f),
            [HumanoidJoint.LeftLowerArm] = JointLimit.Hinge(
                twistAxis: Vector3.UnitX,
                hingeAxis: -Vector3.UnitY,
                minHingeDegrees: 0f,
                maxHingeDegrees: 150f,
                maxOffAxisDegrees: 12f,
                minTwistDegrees: -95f,
                maxTwistDegrees: 95f),
            [HumanoidJoint.LeftHand] = JointLimit.Cone(Vector3.UnitX, maxSwingDegrees: 80f, minTwistDegrees: -30f, maxTwistDegrees: 30f),

            // Right arm (-X lateral bone axis; elbow flexes forward around +Y).
            [HumanoidJoint.RightShoulder] = JointLimit.Cone(-Vector3.UnitX, maxSwingDegrees: 35f, minTwistDegrees: -25f, maxTwistDegrees: 25f),
            [HumanoidJoint.RightUpperArm] = JointLimit.Cone(-Vector3.UnitX, maxSwingDegrees: 135f, minTwistDegrees: -95f, maxTwistDegrees: 95f),
            [HumanoidJoint.RightLowerArm] = JointLimit.Hinge(
                twistAxis: -Vector3.UnitX,
                hingeAxis: Vector3.UnitY,
                minHingeDegrees: 0f,
                maxHingeDegrees: 150f,
                maxOffAxisDegrees: 12f,
                minTwistDegrees: -95f,
                maxTwistDegrees: 95f),
            [HumanoidJoint.RightHand] = JointLimit.Cone(-Vector3.UnitX, maxSwingDegrees: 80f, minTwistDegrees: -30f, maxTwistDegrees: 30f),

            // Legs (-Y downward bone axis; knees flex backward around +X with zero hyperextension).
            [HumanoidJoint.LeftUpperLeg] = JointLimit.Cone(-Vector3.UnitY, maxSwingDegrees: 135f, minTwistDegrees: -60f, maxTwistDegrees: 60f),
            [HumanoidJoint.LeftLowerLeg] = JointLimit.Hinge(
                twistAxis: -Vector3.UnitY,
                hingeAxis: Vector3.UnitX,
                minHingeDegrees: 0f,
                maxHingeDegrees: 150f,
                maxOffAxisDegrees: 10f,
                minTwistDegrees: -20f,
                maxTwistDegrees: 20f),
            [HumanoidJoint.LeftFoot] = JointLimit.Cone(Vector3.UnitZ, maxSwingDegrees: 60f, minTwistDegrees: -35f, maxTwistDegrees: 35f),
            [HumanoidJoint.LeftToes] = JointLimit.Hinge(
                twistAxis: Vector3.UnitZ,
                hingeAxis: -Vector3.UnitX,
                minHingeDegrees: -35f,
                maxHingeDegrees: 75f,
                maxOffAxisDegrees: 15f,
                minTwistDegrees: -15f,
                maxTwistDegrees: 15f),

            [HumanoidJoint.RightUpperLeg] = JointLimit.Cone(-Vector3.UnitY, maxSwingDegrees: 135f, minTwistDegrees: -60f, maxTwistDegrees: 60f),
            [HumanoidJoint.RightLowerLeg] = JointLimit.Hinge(
                twistAxis: -Vector3.UnitY,
                hingeAxis: Vector3.UnitX,
                minHingeDegrees: 0f,
                maxHingeDegrees: 150f,
                maxOffAxisDegrees: 10f,
                minTwistDegrees: -20f,
                maxTwistDegrees: 20f),
            [HumanoidJoint.RightFoot] = JointLimit.Cone(Vector3.UnitZ, maxSwingDegrees: 60f, minTwistDegrees: -35f, maxTwistDegrees: 35f),
            [HumanoidJoint.RightToes] = JointLimit.Hinge(
                twistAxis: Vector3.UnitZ,
                hingeAxis: -Vector3.UnitX,
                minHingeDegrees: -35f,
                maxHingeDegrees: 75f,
                maxOffAxisDegrees: 15f,
                minTwistDegrees: -15f,
                maxTwistDegrees: 15f),
        };

        foreach (var entry in table)
        {
            entry.Value.Validate();
        }

        return table;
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
