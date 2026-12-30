using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Soma;
using VrmSomaRetarget.Vrm;

namespace VrmSomaRetarget.Retarget;

/// <summary>
/// Plays a retargeted <see cref="SomaClip"/>, <see cref="Soma77Clip"/>, <see cref="TransferClipResult"/>,
/// or imported <see cref="VrmaClip"/> directly in memory into a reusable <see cref="RuntimePoseBuffer"/>
/// at any sample time without writing <c>.vrma</c> files during playback.
/// </summary>
/// <remarks>
/// Clips are retargeted once on construction via <see cref="TransferClip"/> (including optional
/// SOMA-77 finger expansion, foot-contact IK, or floor clamp) so per-frame <see cref="Sample(float, RuntimePoseBuffer, bool)"/>
/// calls perform frame-rate-independent shortest-arc interpolation into the caller's
/// <see cref="RuntimePoseBuffer"/> with zero heap allocations.
/// </remarks>
public sealed class RuntimeClipPlayer
{
    private readonly IReadOnlyList<Pose> _poses;
    private readonly float[]? _sampleTimes;
    private readonly float _durationSeconds;

    private RuntimeClipPlayer(TransferClipResult transferResult)
    {
        Guard.NotNull(transferResult);
        if (transferResult.Poses.Count == 0)
        {
            throw new ArgumentException("TransferClipResult must contain at least one pose.", nameof(transferResult));
        }

        TransferResult = transferResult;
        Target = transferResult.Target;
        ClipName = transferResult.Name;
        Fps = transferResult.Fps;
        RootScale = transferResult.RootScale;
        ContactIkApplied = transferResult.ContactIkApplied;
        Soma77Applied = transferResult.Soma77Applied;
        Diagnostics = transferResult.Diagnostics;
        _poses = transferResult.Poses;
        _sampleTimes = null;
        _durationSeconds = _poses.Count <= 1 ? 0f : (_poses.Count - 1) / Fps;
    }

    private RuntimeClipPlayer(VrmaClip vrmaClip)
    {
        Guard.NotNull(vrmaClip);
        if (!vrmaClip.IsValid || vrmaClip.Skeleton is null || vrmaClip.Samples.Count == 0)
        {
            throw new ArgumentException("VrmaClip must be valid and contain at least one sample.", nameof(vrmaClip));
        }

        TransferResult = null;
        Target = vrmaClip.Skeleton;
        ClipName = vrmaClip.Skeleton.Definition.Name;
        _poses = vrmaClip.Samples;
        _sampleTimes = vrmaClip.SampleTimes;

        var startTime = _sampleTimes.Length > 0 ? _sampleTimes[0] : 0f;
        var endTime = _sampleTimes.Length > 0 ? _sampleTimes[^1] : 0f;
        _durationSeconds = Math.Max(0f, endTime - startTime);
        Fps = _poses.Count > 1 && _durationSeconds > 0f
            ? (_poses.Count - 1) / _durationSeconds
            : 30f;
        RootScale = 1f;
        ContactIkApplied = false;
        Soma77Applied = false;
        Diagnostics = Array.Empty<ClipDiagnostic>();
    }

    /// <summary>
    /// The underlying clip transfer result produced once at bind time, or <c>null</c> when created
    /// from an imported <see cref="VrmaClip"/> via <see cref="FromVrmaClip"/>.
    /// </summary>
    public TransferClipResult? TransferResult { get; }

    /// <summary>The target skeleton this player produces poses for.</summary>
    public Skeleton Target { get; }

    /// <summary>Optional name of the source clip.</summary>
    public string? ClipName { get; }

    /// <summary>Source frame rate in frames per second (average sample rate for non-uniform VRMA clips).</summary>
    public float Fps { get; }

    /// <summary>Number of keyframes in the clip.</summary>
    public int FrameCount => _poses.Count;

    /// <summary>Clip duration in seconds (<c>(FrameCount - 1) / Fps</c>, or 0 for a single-frame clip).</summary>
    public float DurationSeconds => _durationSeconds;

    /// <summary>Target-to-source hip height ratio applied to root displacement (1 for imported VRMA clips).</summary>
    public float RootScale { get; }

    /// <summary>Whether opt-in foot-contact IK or floor clamping was applied during retargeting.</summary>
    public bool ContactIkApplied { get; }

    /// <summary>Whether the 77-joint SOMA finger path was used during retargeting.</summary>
    public bool Soma77Applied { get; }

    /// <summary>Clip-level deduplicated diagnostics reported during retargeting.</summary>
    public IReadOnlyList<ClipDiagnostic> Diagnostics { get; }

    /// <summary>
    /// Retargets a 30-joint <see cref="SomaClip"/> onto <paramref name="target"/> once and returns
    /// a player that samples directly into a <see cref="RuntimePoseBuffer"/>.
    /// </summary>
    public static RuntimeClipPlayer FromSomaClip(
        SomaClip clip,
        Skeleton target,
        ContactIkOptions? contactIk = null,
        bool useSoma77Expansion = false)
    {
        Guard.NotNull(clip);
        Guard.NotNull(target);
        var transfer = useSoma77Expansion
            ? TransferClip.TransferExpanded(clip, target, contactIk)
            : TransferClip.Transfer(clip, target, contactIk);
        return new RuntimeClipPlayer(transfer);
    }

    /// <summary>
    /// Retargets a native 77-joint <see cref="Soma77Clip"/> onto <paramref name="target"/> once
    /// and returns a player that samples directly into a <see cref="RuntimePoseBuffer"/>.
    /// </summary>
    public static RuntimeClipPlayer FromSoma77Clip(
        Soma77Clip clip,
        Skeleton target,
        ContactIkOptions? contactIk = null)
    {
        Guard.NotNull(clip);
        Guard.NotNull(target);
        return new RuntimeClipPlayer(TransferClip.Transfer(clip, target, contactIk));
    }

    /// <summary>Wraps an existing <see cref="TransferClipResult"/> for direct runtime sampling.</summary>
    public static RuntimeClipPlayer FromTransferResult(TransferClipResult transferResult)
        => new(transferResult);

    /// <summary>
    /// Wraps an imported <see cref="VrmaClip"/> (from <see cref="VrmaReader"/>) so it can be
    /// sampled, blended, and crossfaded through the same <see cref="RuntimePoseBuffer"/> pipeline.
    /// </summary>
    public static RuntimeClipPlayer FromVrmaClip(VrmaClip vrmaClip)
        => new(vrmaClip);

    /// <summary>
    /// Creates a <see cref="RuntimeClipPlayer"/> for a 30-joint <see cref="SomaClip"/> using
    /// <paramref name="profile"/>'s cached skeleton and <see cref="CharacterRetargetConfig"/>.
    /// </summary>
    public static RuntimeClipPlayer FromProfile(
        CharacterRetargetProfile profile,
        SomaClip clip,
        CharacterRetargetConfig? configOverride = null)
    {
        Guard.NotNull(profile);
        return profile.CreatePlayer(clip, configOverride);
    }

    /// <summary>
    /// Creates a <see cref="RuntimeClipPlayer"/> for a native 77-joint <see cref="Soma77Clip"/>
    /// using <paramref name="profile"/>'s cached skeleton and <see cref="CharacterRetargetConfig"/>.
    /// </summary>
    public static RuntimeClipPlayer FromProfile(
        CharacterRetargetProfile profile,
        Soma77Clip clip,
        CharacterRetargetConfig? configOverride = null)
    {
        Guard.NotNull(profile);
        return profile.CreatePlayer(clip, configOverride);
    }

    /// <summary>
    /// Samples the clip at <paramref name="timeSeconds"/> (frame-rate independent) and writes the
    /// interpolated pose into <paramref name="destination"/> without allocating.
    /// </summary>
    /// <param name="timeSeconds">Playback time in seconds.</param>
    /// <param name="destination">Reusable pose buffer matching <see cref="Target"/>.</param>
    /// <param name="loop">When true, wraps times modulo <see cref="DurationSeconds"/>; otherwise clamps to <c>[0, DurationSeconds]</c>.</param>
    public void Sample(float timeSeconds, RuntimePoseBuffer destination, bool loop = false)
    {
        Sample(timeSeconds, destination, loop, playbackSpeed: 1f);
    }

    /// <summary>
    /// Samples the clip at <paramref name="timeSeconds"/> scaled by <paramref name="playbackSpeed"/>
    /// (supports slow motion, fast forward, or reverse playback when negative) and writes the
    /// interpolated pose into <paramref name="destination"/> without allocating.
    /// </summary>
    public void Sample(float timeSeconds, RuntimePoseBuffer destination, bool loop, float playbackSpeed)
    {
        Guard.NotNull(destination);
        if (!float.IsFinite(timeSeconds))
        {
            throw new ArgumentException("Sample time must be finite.", nameof(timeSeconds));
        }

        if (!float.IsFinite(playbackSpeed))
        {
            throw new ArgumentException("Playback speed must be finite.", nameof(playbackSpeed));
        }

        if (!ReferenceEquals(destination.Skeleton, Target) && destination.JointCount != Target.Count)
        {
            throw new ArgumentException(
                $"Destination buffer has {destination.JointCount} joints, expected {Target.Count} for target '{Target.Definition.Name}'.",
                nameof(destination));
        }

        var duration = _durationSeconds;
        if (FrameCount == 1 || duration <= 0f)
        {
            destination.WriteFrom(_poses[0], 0f);
            return;
        }

        var scaledTime = timeSeconds * playbackSpeed;
        float resolvedTime;
        if (loop)
        {
            resolvedTime = scaledTime % duration;
            if (resolvedTime < 0f)
            {
                resolvedTime += duration;
            }
        }
        else
        {
            resolvedTime = Math.Clamp(scaledTime, 0f, duration);
        }

        if (_sampleTimes is not null)
        {
            SampleNonUniform(resolvedTime, destination);
            return;
        }

        var exactFrame = resolvedTime * Fps;
        var index0 = (int)MathF.Floor(exactFrame);
        if (index0 < 0)
        {
            index0 = 0;
        }
        else if (index0 >= FrameCount - 1)
        {
            destination.WriteFrom(_poses[FrameCount - 1], resolvedTime);
            return;
        }

        var index1 = index0 + 1;
        var alpha = exactFrame - index0;
        destination.WriteInterpolated(_poses[index0], _poses[index1], alpha, resolvedTime);
    }

    /// <summary>
    /// Samples the clip by normalized progress <paramref name="normalizedTime"/> in <c>[0, 1]</c>
    /// (wrapped modulo 1 when <paramref name="loop"/> is true) without allocating.
    /// </summary>
    public void SampleNormalized(float normalizedTime, RuntimePoseBuffer destination, bool loop = false)
    {
        if (!float.IsFinite(normalizedTime))
        {
            throw new ArgumentException("Normalized time must be finite.", nameof(normalizedTime));
        }

        Sample(normalizedTime * _durationSeconds, destination, loop, playbackSpeed: 1f);
    }

    private void SampleNonUniform(float resolvedTime, RuntimePoseBuffer destination)
    {
        var times = _sampleTimes!;
        var targetTime = times[0] + resolvedTime;
        if (targetTime <= times[0])
        {
            destination.WriteFrom(_poses[0], resolvedTime);
            return;
        }

        var lastIndex = times.Length - 1;
        if (targetTime >= times[lastIndex])
        {
            destination.WriteFrom(_poses[lastIndex], resolvedTime);
            return;
        }

        // Binary search for largest index lo such that times[lo] <= targetTime < times[lo + 1].
        var lo = 0;
        var hi = lastIndex;
        while (lo + 1 < hi)
        {
            var mid = lo + ((hi - lo) >> 1);
            if (times[mid] <= targetTime)
            {
                lo = mid;
            }
            else
            {
                hi = mid;
            }
        }

        var span = times[hi] - times[lo];
        var alpha = span > 0f ? (targetTime - times[lo]) / span : 0f;
        destination.WriteInterpolated(_poses[lo], _poses[hi], alpha, resolvedTime);
    }
}
