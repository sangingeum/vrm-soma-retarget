using System.Numerics;
using VrmSomaRetarget.Canonical;

namespace VrmSomaRetarget.Retarget;

/// <summary>
/// A flat, reusable, allocation-free per-joint pose store for real-time playback on a target
/// <see cref="Canonical.Skeleton"/>. Holds local rotations, root translation, and cached forward
/// kinematics (world rotations, world positions, and rest-normalised world deltas) evaluated in
/// place at a given <see cref="SampleTime"/>.
/// </summary>
public sealed class RuntimePoseBuffer
{
    private readonly Quaternion[] _localRotations;
    private readonly Quaternion[] _worldRotations;
    private readonly Quaternion[] _worldDeltas;
    private readonly Vector3[] _worldPositions;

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

    /// <summary>Returns the local rotation of joint <paramref name="jointIndex"/>.</summary>
    public Quaternion GetLocalRotation(int jointIndex) => _localRotations[jointIndex];

    /// <summary>Returns the model-space world rotation of joint <paramref name="jointIndex"/>.</summary>
    public Quaternion GetWorldRotation(int jointIndex) => _worldRotations[jointIndex];

    /// <summary>Returns the rest-normalised world delta of joint <paramref name="jointIndex"/>.</summary>
    public Quaternion GetWorldDelta(int jointIndex) => _worldDeltas[jointIndex];

    /// <summary>Returns the model-space world position of joint <paramref name="jointIndex"/>, in metres.</summary>
    public Vector3 GetWorldPosition(int jointIndex) => _worldPositions[jointIndex];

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

    /// <summary>Creates an immutable <see cref="Pose"/> snapshot copying the current buffer state.</summary>
    public Pose ToPose()
    {
        var rotations = new Quaternion[_localRotations.Length];
        var positions = new Vector3[_worldPositions.Length];
        Array.Copy(_localRotations, rotations, rotations.Length);
        Array.Copy(_worldPositions, positions, positions.Length);
        return new Pose(rotations, RootTranslation, positions);
    }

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
