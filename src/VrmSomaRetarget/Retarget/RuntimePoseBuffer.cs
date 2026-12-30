using System.Numerics;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Validation;

namespace VrmSomaRetarget.Retarget;

/// <summary>
/// A flat, reusable, allocation-free per-joint pose store for real-time playback on a target
/// <see cref="Canonical.Skeleton"/>. Holds local rotations, root translation, and cached forward
/// kinematics (world rotations, world positions, and rest-normalised world deltas) evaluated in
/// place at a given <see cref="SampleTime"/>.
/// </summary>
public sealed class RuntimePoseBuffer
{
    private const float MinQuaternionLengthSquared = 1e-12f;

    private static readonly HumanoidJoint[] FootJoints =
    {
        HumanoidJoint.LeftFoot,
        HumanoidJoint.RightFoot,
        HumanoidJoint.LeftToes,
        HumanoidJoint.RightToes,
    };

    private readonly Quaternion[] _localRotations;
    private readonly Quaternion[] _worldRotations;
    private readonly Quaternion[] _worldDeltas;
    private readonly Vector3[] _worldPositions;
    private readonly int[] _footJointIndices;

    /// <summary>
    /// Allocates the backing joint arrays once for <paramref name="skeleton"/> and initializes
    /// the buffer to its rest pose at <c>SampleTime = 0</c>.
    /// </summary>
    public RuntimePoseBuffer(Skeleton skeleton)
    {
        Guard.NotNull(skeleton);
        Skeleton = skeleton;
        _localRotations = new Quaternion[skeleton.Count];
        _worldRotations = new Quaternion[skeleton.Count];
        _worldDeltas = new Quaternion[skeleton.Count];
        _worldPositions = new Vector3[skeleton.Count];
        _footJointIndices = new int[FootJoints.Length];
        for (var i = 0; i < FootJoints.Length; i++)
        {
            _footJointIndices[i] = skeleton.IndexOf(FootJoints[i]);
        }

        ResetToRest(0f);
    }

    /// <summary>The target skeleton whose joint ordering this buffer matches.</summary>
    public Skeleton Skeleton { get; }

    /// <summary>Number of humanoid joints stored in the buffer.</summary>
    public int JointCount => Skeleton.Count;

    /// <summary>The clip time in seconds represented by the current buffer contents.</summary>
    public float SampleTime { get; private set; }

    /// <summary>Model-space translation of the root joint (<c>Hips</c>), in metres.</summary>
    public Vector3 RootTranslation { get; private set; }

    /// <summary>Per-joint local rotations in <see cref="Skeleton"/> joint order.</summary>
    public ReadOnlySpan<Quaternion> LocalRotations => _localRotations;

    /// <summary>Per-joint model-space world rotations evaluated from <see cref="LocalRotations"/>.</summary>
    public ReadOnlySpan<Quaternion> WorldRotations => _worldRotations;

    /// <summary>Per-joint rest-normalised world deltas <c>W_m(b) * O(b)^-1</c> in <see cref="Skeleton"/> joint order.</summary>
    public ReadOnlySpan<Quaternion> WorldDeltas => _worldDeltas;

    /// <summary>Per-joint model-space world positions in metres.</summary>
    public ReadOnlySpan<Vector3> WorldPositions => _worldPositions;

    internal Quaternion[] LocalRotationsArray => _localRotations;
    internal Quaternion[] WorldRotationsArray => _worldRotations;
    internal Vector3[] WorldPositionsArray => _worldPositions;
    internal void RefreshKinematicsInternal() => RecomputeKinematics();

    internal void SetRootAndSampleTimeInternal(Vector3 rootTranslation, float sampleTime)
    {
        RootTranslation = rootTranslation;
        SampleTime = sampleTime;
    }

    /// <summary>Returns the local rotation of joint <paramref name="jointIndex"/>.</summary>
    public Quaternion GetLocalRotation(int jointIndex) => _localRotations[jointIndex];

    /// <summary>Returns the model-space world rotation of joint <paramref name="jointIndex"/>.</summary>
    public Quaternion GetWorldRotation(int jointIndex) => _worldRotations[jointIndex];

    /// <summary>Returns the rest-normalised world delta of joint <paramref name="jointIndex"/>.</summary>
    public Quaternion GetWorldDelta(int jointIndex) => _worldDeltas[jointIndex];

    /// <summary>Returns the model-space world position of joint <paramref name="jointIndex"/>, in metres.</summary>
    public Vector3 GetWorldPosition(int jointIndex) => _worldPositions[jointIndex];

    /// <summary>
    /// Returns <c>true</c> if <paramref name="pose"/> has a finite root translation and every local
    /// rotation is finite and non-degenerate (<c>LengthSquared &gt;= 1e-12</c>). Allocates zero memory.
    /// </summary>
    public static bool IsValidPose(Pose pose)
    {
        if (pose is null || !IsFiniteVector(pose.RootTranslation))
        {
            return false;
        }

        var rotations = pose.LocalRotations;
        for (var i = 0; i < rotations.Length; i++)
        {
            if (!IsValidRotation(rotations[i]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Validates the current contents of this buffer (finite sample time, finite root translation,
    /// and finite non-degenerate local rotations). Allocates zero memory when valid; emits
    /// <see cref="DiagnosticCodes.RuntimeInvalidPose"/> (<see cref="DiagnosticSeverity.Error"/>)
    /// to <paramref name="diagnostics"/> when invalid.
    /// </summary>
    public bool TryValidate(RuntimeDiagnosticsCollector? diagnostics = null)
    {
        if (!float.IsFinite(SampleTime))
        {
            diagnostics?.Report(
                DiagnosticCodes.RuntimeInvalidPose,
                DiagnosticSeverity.Error,
                "Runtime pose buffer has a non-finite sample time; pose rejected.");
            return false;
        }

        if (!IsFiniteVector(RootTranslation))
        {
            diagnostics?.Report(
                DiagnosticCodes.RuntimeInvalidPose,
                DiagnosticSeverity.Error,
                "Runtime pose buffer has a non-finite root translation; pose rejected.",
                Skeleton.SemanticOf(Skeleton.RootIndex));
            return false;
        }

        for (var i = 0; i < _localRotations.Length; i++)
        {
            if (!IsValidRotation(_localRotations[i]))
            {
                var joint = Skeleton.SemanticOf(i);
                diagnostics?.Report(
                    DiagnosticCodes.RuntimeInvalidPose,
                    DiagnosticSeverity.Error,
                    $"Runtime pose buffer has a non-finite or degenerate rotation on joint '{joint}'; pose rejected.",
                    joint);
                return false;
            }
        }

        return true;
    }

    /// <summary>Resets all joints to <see cref="Skeleton"/>'s rest pose in place without allocating.</summary>
    public void ResetToRest(float sampleTime = 0f)
    {
        if (!float.IsFinite(sampleTime))
        {
            throw new ArgumentException("Sample time must be finite.", nameof(sampleTime));
        }

        for (var i = 0; i < _localRotations.Length; i++)
        {
            _localRotations[i] = Skeleton.RestLocalRotation(i);
        }

        RootTranslation = Skeleton.RestPosition(Skeleton.RootIndex);
        SampleTime = sampleTime;
        RecomputeKinematics();
    }

    /// <summary>
    /// Copies <paramref name="pose"/> into this buffer and recomputes world rotations, positions,
    /// and rest-normalised world deltas in place without allocating.
    /// </summary>
    public void WriteFrom(Pose pose, float sampleTime = 0f)
    {
        Guard.NotNull(pose);
        ValidatePoseLength(pose, nameof(pose));
        if (!float.IsFinite(sampleTime))
        {
            throw new ArgumentException("Sample time must be finite.", nameof(sampleTime));
        }

        var source = pose.LocalRotations;
        for (var i = 0; i < _localRotations.Length; i++)
        {
            _localRotations[i] = QuaternionMath.Normalize(source[i]);
        }

        RootTranslation = pose.RootTranslation;
        SampleTime = sampleTime;
        RecomputeKinematics();
    }

    /// <summary>
    /// Validates <paramref name="pose"/> and <paramref name="sampleTime"/>, and writes into this
    /// buffer in place if valid (zero heap allocations). If invalid (null, mismatched length,
    /// non-finite root, non-finite sample time, or non-finite/degenerate rotation), leaves this
    /// buffer completely unchanged, emits <see cref="DiagnosticCodes.RuntimeInvalidPose"/> to
    /// <paramref name="diagnostics"/>, and returns <c>false</c>.
    /// </summary>
    public bool TryWriteFrom(Pose pose, float sampleTime = 0f, RuntimeDiagnosticsCollector? diagnostics = null)
    {
        if (!float.IsFinite(sampleTime))
        {
            diagnostics?.Report(
                DiagnosticCodes.RuntimeInvalidPose,
                DiagnosticSeverity.Error,
                "Sample time is non-finite; pose rejected.");
            return false;
        }

        if (!ValidatePoseForWrite(pose, diagnostics))
        {
            return false;
        }

        var source = pose.LocalRotations;
        for (var i = 0; i < _localRotations.Length; i++)
        {
            _localRotations[i] = QuaternionMath.Normalize(source[i]);
        }

        RootTranslation = pose.RootTranslation;
        SampleTime = sampleTime;
        RecomputeKinematics();
        return true;
    }

    /// <summary>
    /// Interpolates between <paramref name="poseA"/> and <paramref name="poseB"/> at fraction
    /// <paramref name="t"/> (clamped to <c>[0, 1]</c>) using shortest-arc quaternion slerp on local
    /// rotations and linear interpolation on root translation, updating this buffer in place without
    /// allocating.
    /// </summary>
    public void WriteInterpolated(Pose poseA, Pose poseB, float t, float sampleTime)
    {
        Guard.NotNull(poseA);
        Guard.NotNull(poseB);
        ValidatePoseLength(poseA, nameof(poseA));
        ValidatePoseLength(poseB, nameof(poseB));
        if (!float.IsFinite(t))
        {
            throw new ArgumentException("Interpolation factor must be finite.", nameof(t));
        }

        if (!float.IsFinite(sampleTime))
        {
            throw new ArgumentException("Sample time must be finite.", nameof(sampleTime));
        }

        var clamped = Math.Clamp(t, 0f, 1f);
        if (clamped <= 0f)
        {
            WriteFrom(poseA, sampleTime);
            return;
        }

        if (clamped >= 1f)
        {
            WriteFrom(poseB, sampleTime);
            return;
        }

        var rotA = poseA.LocalRotations;
        var rotB = poseB.LocalRotations;
        for (var i = 0; i < _localRotations.Length; i++)
        {
            _localRotations[i] = QuaternionMath.Slerp(rotA[i], rotB[i], clamped);
        }

        RootTranslation = Vector3.Lerp(poseA.RootTranslation, poseB.RootTranslation, clamped);
        SampleTime = sampleTime;
        RecomputeKinematics();
    }

    /// <summary>
    /// Validates <paramref name="poseA"/>, <paramref name="poseB"/>, <paramref name="t"/>, and
    /// <paramref name="sampleTime"/>, and writes the interpolated pose in place if valid (zero
    /// heap allocations). On any invalid input, leaves this buffer completely unchanged, emits
    /// <see cref="DiagnosticCodes.RuntimeInvalidPose"/> to <paramref name="diagnostics"/>, and
    /// returns <c>false</c>.
    /// </summary>
    public bool TryWriteInterpolated(
        Pose poseA,
        Pose poseB,
        float t,
        float sampleTime,
        RuntimeDiagnosticsCollector? diagnostics = null)
    {
        if (!float.IsFinite(t) || !float.IsFinite(sampleTime))
        {
            diagnostics?.Report(
                DiagnosticCodes.RuntimeInvalidPose,
                DiagnosticSeverity.Error,
                "Interpolation factor or sample time is non-finite; pose rejected.");
            return false;
        }

        var clamped = Math.Clamp(t, 0f, 1f);
        if (clamped <= 0f)
        {
            return TryWriteFrom(poseA, sampleTime, diagnostics);
        }

        if (clamped >= 1f)
        {
            return TryWriteFrom(poseB, sampleTime, diagnostics);
        }

        if (!ValidatePoseForWrite(poseA, diagnostics) || !ValidatePoseForWrite(poseB, diagnostics))
        {
            return false;
        }

        var rotA = poseA.LocalRotations;
        var rotB = poseB.LocalRotations;
        for (var i = 0; i < _localRotations.Length; i++)
        {
            _localRotations[i] = QuaternionMath.Slerp(rotA[i], rotB[i], clamped);
        }

        RootTranslation = Vector3.Lerp(poseA.RootTranslation, poseB.RootTranslation, clamped);
        SampleTime = sampleTime;
        RecomputeKinematics();
        return true;
    }

    /// <summary>
    /// Copies all joint rotations, cached kinematics, root translation, and sample time from
    /// <paramref name="source"/> into this buffer in place without allocating.
    /// </summary>
    public void CopyFrom(RuntimePoseBuffer source)
    {
        Guard.NotNull(source);
        ValidateBufferLength(source, nameof(source));
        if (ReferenceEquals(this, source))
        {
            return;
        }

        Array.Copy(source._localRotations, _localRotations, _localRotations.Length);
        Array.Copy(source._worldRotations, _worldRotations, _worldRotations.Length);
        Array.Copy(source._worldDeltas, _worldDeltas, _worldDeltas.Length);
        Array.Copy(source._worldPositions, _worldPositions, _worldPositions.Length);
        RootTranslation = source.RootTranslation;
        SampleTime = source.SampleTime;
    }

    /// <summary>
    /// Blends <paramref name="poseA"/> and <paramref name="poseB"/> at <paramref name="weight"/>
    /// (clamped to <c>[0, 1]</c>, where <c>0</c> = <paramref name="poseA"/> and <c>1</c> =
    /// <paramref name="poseB"/>) using shortest-arc quaternion slerp on local rotations and linear
    /// interpolation on root translation, updating this buffer in place without allocating.
    /// Safe when this buffer aliases <paramref name="poseA"/> or <paramref name="poseB"/>.
    /// </summary>
    public void Blend(RuntimePoseBuffer poseA, RuntimePoseBuffer poseB, float weight)
    {
        Blend(poseA, poseB, weight, poseB?.SampleTime ?? 0f);
    }

    /// <summary>
    /// Blends <paramref name="poseA"/> and <paramref name="poseB"/> at <paramref name="weight"/>
    /// (clamped to <c>[0, 1]</c>) and records <paramref name="sampleTime"/> in place without
    /// allocating. Safe when this buffer aliases <paramref name="poseA"/> or <paramref name="poseB"/>.
    /// </summary>
    public void Blend(RuntimePoseBuffer poseA, RuntimePoseBuffer poseB, float weight, float sampleTime)
    {
        Guard.NotNull(poseA);
        Guard.NotNull(poseB);
        ValidateBufferLength(poseA, nameof(poseA));
        ValidateBufferLength(poseB, nameof(poseB));
        if (!float.IsFinite(weight))
        {
            throw new ArgumentException("Blend weight must be finite.", nameof(weight));
        }

        if (!float.IsFinite(sampleTime))
        {
            throw new ArgumentException("Sample time must be finite.", nameof(sampleTime));
        }

        var w = Math.Clamp(weight, 0f, 1f);
        if (w <= 0f)
        {
            CopyFrom(poseA);
            SampleTime = sampleTime;
            return;
        }

        if (w >= 1f)
        {
            CopyFrom(poseB);
            SampleTime = sampleTime;
            return;
        }

        var rotA = poseA._localRotations;
        var rotB = poseB._localRotations;
        for (var i = 0; i < _localRotations.Length; i++)
        {
            _localRotations[i] = QuaternionMath.Slerp(rotA[i], rotB[i], w);
        }

        RootTranslation = Vector3.Lerp(poseA.RootTranslation, poseB.RootTranslation, w);
        SampleTime = sampleTime;
        RecomputeKinematics();
    }

    /// <summary>
    /// Checks whether every joint in <paramref name="plantedJoints"/> satisfies the vertical contact
    /// tolerance band (<c>[-PenetrationTolerance, +HeightTolerance]</c> relative to its rest height).
    /// Allocates zero memory when all planted contacts pass; reports
    /// <see cref="DiagnosticCodes.RuntimeContactFailure"/> (<see cref="DiagnosticSeverity.Warning"/>)
    /// to <paramref name="diagnostics"/> for each unsatisfied planted joint.
    /// </summary>
    public bool CheckPlantedContacts(
        IReadOnlyList<HumanoidJoint>? plantedJoints,
        RuntimeDiagnosticsCollector? diagnostics,
        ContactTolerances? tolerances = null)
    {
        if (plantedJoints is null || plantedJoints.Count == 0)
        {
            return true;
        }

        var tol = tolerances ?? ContactTolerances.Default;
        var allSatisfied = true;

        for (var i = 0; i < plantedJoints.Count; i++)
        {
            var joint = plantedJoints[i];
            var idx = Skeleton.IndexOf(joint);
            if (idx < 0)
            {
                continue;
            }

            if (!CheckJointContact(idx, joint, checkElevation: true, tol, diagnostics))
            {
                allSatisfied = false;
            }
        }

        return allSatisfied;
    }

    /// <summary>
    /// Checks the target skeleton's foot and toe joints (<c>LeftFoot</c>, <c>RightFoot</c>,
    /// <c>LeftToes</c>, <c>RightToes</c>) for floor penetration exceeding
    /// <see cref="ContactTolerances.PenetrationTolerance"/>. Allocates zero memory when no foot
    /// penetrates; reports <see cref="DiagnosticCodes.RuntimeContactFailure"/>
    /// (<see cref="DiagnosticSeverity.Warning"/>) to <paramref name="diagnostics"/> otherwise.
    /// </summary>
    public bool CheckSoleFloorPenetration(
        RuntimeDiagnosticsCollector? diagnostics,
        ContactTolerances? tolerances = null)
        => CheckPlantedFootMask(0, diagnostics, tolerances);

    internal bool CheckPlantedFootMask(
        byte plantedMask,
        RuntimeDiagnosticsCollector? diagnostics,
        ContactTolerances? tolerances = null)
    {
        var tol = tolerances ?? ContactTolerances.Default;
        var allSatisfied = true;

        for (var k = 0; k < _footJointIndices.Length; k++)
        {
            var idx = _footJointIndices[k];
            if (idx < 0)
            {
                continue;
            }

            var isPlanted = (plantedMask & (1 << k)) != 0;
            if (!CheckJointContact(idx, FootJoints[k], checkElevation: isPlanted, tol, diagnostics))
            {
                allSatisfied = false;
            }
        }

        return allSatisfied;
    }

    /// <summary>Creates an immutable <see cref="Pose"/> snapshot copying the current buffer state.</summary>
    public Pose ToPose()
    {
        var rotations = new Quaternion[_localRotations.Length];
        var positions = new Vector3[_worldPositions.Length];
        Array.Copy(_localRotations, rotations, rotations.Length);
        Array.Copy(_worldPositions, positions, positions.Length);
        return new Pose(rotations, RootTranslation, positions);
    }

    private bool CheckJointContact(
        int jointIndex,
        HumanoidJoint joint,
        bool checkElevation,
        ContactTolerances tol,
        RuntimeDiagnosticsCollector? diagnostics)
    {
        var gap = Contact.Gap(_worldPositions[jointIndex].Y, Skeleton.RestPosition(jointIndex).Y);
        if (gap < -tol.PenetrationTolerance)
        {
            if (diagnostics is not null && diagnostics.MinimumSeverity <= DiagnosticSeverity.Warning)
            {
                diagnostics.Report(
                    DiagnosticCodes.RuntimeContactFailure,
                    DiagnosticSeverity.Warning,
                    $"Foot contact failure on '{joint}': sole penetrated {-gap:F3} m below rest plane (tolerance {tol.PenetrationTolerance:F3} m).",
                    joint);
            }

            return false;
        }

        if (checkElevation && gap > tol.HeightTolerance)
        {
            if (diagnostics is not null && diagnostics.MinimumSeverity <= DiagnosticSeverity.Warning)
            {
                diagnostics.Report(
                    DiagnosticCodes.RuntimeContactFailure,
                    DiagnosticSeverity.Warning,
                    $"Planted contact failure on '{joint}': joint elevated {gap:F3} m above rest plane (tolerance {tol.HeightTolerance:F3} m).",
                    joint);
            }

            return false;
        }

        return true;
    }

    private bool ValidatePoseForWrite(Pose pose, RuntimeDiagnosticsCollector? diagnostics)
    {
        if (pose is null)
        {
            diagnostics?.Report(
                DiagnosticCodes.RuntimeInvalidPose,
                DiagnosticSeverity.Error,
                "Pose is null; pose rejected.");
            return false;
        }

        if (pose.LocalRotations.Length != _localRotations.Length)
        {
            diagnostics?.Report(
                DiagnosticCodes.RuntimeInvalidPose,
                DiagnosticSeverity.Error,
                $"Pose has {pose.LocalRotations.Length} joints, expected {_localRotations.Length} for skeleton '{Skeleton.Definition.Name}'; pose rejected.");
            return false;
        }

        if (!IsFiniteVector(pose.RootTranslation))
        {
            diagnostics?.Report(
                DiagnosticCodes.RuntimeInvalidPose,
                DiagnosticSeverity.Error,
                "Pose has a non-finite root translation; pose rejected.",
                Skeleton.SemanticOf(Skeleton.RootIndex));
            return false;
        }

        var rotations = pose.LocalRotations;
        for (var i = 0; i < rotations.Length; i++)
        {
            if (!IsValidRotation(rotations[i]))
            {
                var joint = Skeleton.SemanticOf(i);
                diagnostics?.Report(
                    DiagnosticCodes.RuntimeInvalidPose,
                    DiagnosticSeverity.Error,
                    $"Pose has a non-finite or degenerate rotation on joint '{joint}'; pose rejected.",
                    joint);
                return false;
            }
        }

        return true;
    }

    private static bool IsFiniteVector(Vector3 v)
        => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);

    private static bool IsValidRotation(Quaternion q)
        => float.IsFinite(q.X)
            && float.IsFinite(q.Y)
            && float.IsFinite(q.Z)
            && float.IsFinite(q.W)
            && q.LengthSquared() >= MinQuaternionLengthSquared;

    private void ValidatePoseLength(Pose pose, string paramName)
    {
        if (pose.LocalRotations.Length != _localRotations.Length)
        {
            throw new ArgumentException(
                $"Pose has {pose.LocalRotations.Length} joints, expected {_localRotations.Length} for skeleton '{Skeleton.Definition.Name}'.",
                paramName);
        }
    }

    private void ValidateBufferLength(RuntimePoseBuffer other, string paramName)
    {
        if (other.JointCount != _localRotations.Length)
        {
            throw new ArgumentException(
                $"Buffer has {other.JointCount} joints, expected {_localRotations.Length} for skeleton '{Skeleton.Definition.Name}'.",
                paramName);
        }
    }

    private void RecomputeKinematics()
    {
        for (var i = 0; i < _localRotations.Length; i++)
        {
            var parent = Skeleton.ParentOf(i);
            if (parent < 0)
            {
                _worldRotations[i] = _localRotations[i];
                _worldPositions[i] = RootTranslation;
            }
            else
            {
                _worldRotations[i] = QuaternionMath.Multiply(_worldRotations[parent], _localRotations[i]);
                _worldPositions[i] = _worldPositions[parent]
                    + QuaternionMath.Rotate(Skeleton.RestLocalPosition(i), _worldRotations[parent]);
            }

            _worldDeltas[i] = QuaternionMath.Multiply(
                _worldRotations[i],
                QuaternionMath.Conjugate(Skeleton.RestWorldRotation(i)));
        }
    }
}
