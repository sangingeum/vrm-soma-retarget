using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Soma;

namespace VrmSomaRetarget.Retarget;

/// <summary>
/// Plays a retargeted <see cref="SomaClip"/> or <see cref="Soma77Clip"/> directly in memory into a
/// reusable <see cref="RuntimePoseBuffer"/> at any sample time without writing or reading a
/// <c>.vrma</c> file.
/// </summary>
/// <remarks>
/// The clip is retargeted once on construction via <see cref="TransferClip"/> (including optional
/// SOMA-77 finger expansion, foot-contact IK, or floor clamp) so per-frame <see cref="Sample"/>
/// calls perform frame-rate-independent shortest-arc interpolation into the caller's
/// <see cref="RuntimePoseBuffer"/> with zero heap allocations.
/// </remarks>
public sealed class RuntimeClipPlayer
{
    private readonly IReadOnlyList<Pose> _poses;

    private RuntimeClipPlayer(TransferClipResult transferResult)
    {
        Guard.NotNull(transferResult);
        if (transferResult.Poses.Count == 0)
        {
            throw new ArgumentException("TransferClipResult must contain at least one pose.", nameof(transferResult));
        }

        TransferResult = transferResult;
        _poses = transferResult.Poses;
    }

    /// <summary>The underlying clip transfer result produced once at bind time.</summary>
    public TransferClipResult TransferResult { get; }

    /// <summary>The target skeleton this player produces poses for.</summary>
    public Skeleton Target => TransferResult.Target;

    /// <summary>Optional name of the source clip.</summary>
    public string? ClipName => TransferResult.Name;

    /// <summary>Source frame rate in frames per second.</summary>
    public float Fps => TransferResult.Fps;

    /// <summary>Number of retargeted keyframes in the clip.</summary>
    public int FrameCount => _poses.Count;

    /// <summary>Clip duration in seconds (<c>(FrameCount - 1) / Fps</c>, or 0 for a single-frame clip).</summary>
    public float DurationSeconds => FrameCount <= 1 ? 0f : (FrameCount - 1) / Fps;

    /// <summary>Target-to-source hip height ratio applied to root displacement.</summary>
    public float RootScale => TransferResult.RootScale;

    /// <summary>Whether opt-in foot-contact IK or floor clamping was applied during retargeting.</summary>
    public bool ContactIkApplied => TransferResult.ContactIkApplied;

    /// <summary>Whether the 77-joint SOMA finger path was used during retargeting.</summary>
    public bool Soma77Applied => TransferResult.Soma77Applied;

    /// <summary>Clip-level deduplicated diagnostics reported during retargeting.</summary>
    public IReadOnlyList<ClipDiagnostic> Diagnostics => TransferResult.Diagnostics;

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
    /// Samples the clip at <paramref name="timeSeconds"/> (frame-rate independent) and writes the
    /// interpolated pose into <paramref name="destination"/> without allocating.
    /// </summary>
    /// <param name="timeSeconds">Playback time in seconds.</param>
    /// <param name="destination">Reusable pose buffer matching <see cref="Target"/>.</param>
    /// <param name="loop">When true, wraps times modulo <see cref="DurationSeconds"/>; otherwise clamps to <c>[0, DurationSeconds]</c>.</param>
    public void Sample(float timeSeconds, RuntimePoseBuffer destination, bool loop = false)
    {
        Guard.NotNull(destination);
        if (!float.IsFinite(timeSeconds))
        {
            throw new ArgumentException("Sample time must be finite.", nameof(timeSeconds));
        }

        if (!ReferenceEquals(destination.Skeleton, Target) && destination.JointCount != Target.Count)
        {
            throw new ArgumentException(
                $"Destination buffer has {destination.JointCount} joints, expected {Target.Count} for target '{Target.Definition.Name}'.",
                nameof(destination));
        }

        var duration = DurationSeconds;
        if (FrameCount == 1 || duration <= 0f)
        {
            destination.WriteFrom(_poses[0], 0f);
            return;
        }

        float resolvedTime;
        if (loop)
        {
            resolvedTime = timeSeconds % duration;
            if (resolvedTime < 0f)
            {
                resolvedTime += duration;
            }
        }
        else
        {
            resolvedTime = Math.Clamp(timeSeconds, 0f, duration);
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
}
