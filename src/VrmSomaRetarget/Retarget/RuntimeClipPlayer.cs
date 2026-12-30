using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Soma;
using VrmSomaRetarget.Validation;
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
    private readonly IReadOnlyList<Pose>? _poses;
    private readonly CompressedClip? _compressedClip;
    private readonly float[]? _sampleTimes;
    private readonly byte[]? _plantedFootMaskPerFrame;
    private readonly float _durationSeconds;

    private RuntimeClipPlayer(TransferClipResult transferResult)
    {
        Guard.NotNull(transferResult);
        if (transferResult.Poses.Count == 0)
        {
            throw new ArgumentException("TransferClipResult must contain at least one pose.", nameof(transferResult));
        }

        TransferResult = transferResult;
        CompressedClip = null;
        Target = transferResult.Target;
        ClipName = transferResult.Name;
        Fps = transferResult.Fps;
        RootScale = transferResult.RootScale;
        ContactIkApplied = transferResult.ContactIkApplied;
        HandContactIkApplied = transferResult.HandContactIkApplied;
        JointLimitsApplied = transferResult.JointLimitsApplied;
        MotionSmoothingApplied = transferResult.MotionSmoothingApplied;
        ContactBlendApplied = transferResult.ContactBlendApplied;
        BodyOrientationApplied = transferResult.BodyOrientationApplied;
        CollisionAwarenessApplied = transferResult.CollisionAwarenessApplied;
        Soma77Applied = transferResult.Soma77Applied;
        Diagnostics = transferResult.Diagnostics;
        _poses = transferResult.Poses;
        _compressedClip = null;
        _sampleTimes = null;
        _plantedFootMaskPerFrame = BuildPlantedFootMasks(transferResult.Clip.ContactLabelsPerFrame, _poses.Count);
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
        CompressedClip = null;
        Target = vrmaClip.Skeleton;
        ClipName = vrmaClip.Skeleton.Definition.Name;
        _poses = vrmaClip.Samples;
        _compressedClip = null;
        _sampleTimes = vrmaClip.SampleTimes;
        _plantedFootMaskPerFrame = null;

        var startTime = _sampleTimes.Length > 0 ? _sampleTimes[0] : 0f;
        var endTime = _sampleTimes.Length > 0 ? _sampleTimes[^1] : 0f;
        _durationSeconds = Math.Max(0f, endTime - startTime);
        Fps = _poses.Count > 1 && _durationSeconds > 0f
            ? (_poses.Count - 1) / _durationSeconds
            : 30f;
        RootScale = 1f;
        ContactIkApplied = false;
        HandContactIkApplied = false;
        JointLimitsApplied = false;
        MotionSmoothingApplied = false;
        ContactBlendApplied = false;
        BodyOrientationApplied = false;
        CollisionAwarenessApplied = false;
        Soma77Applied = false;
        Diagnostics = ConvertDiagnostics(vrmaClip.Diagnostics);
    }

    private RuntimeClipPlayer(IReadOnlyList<Pose> poses, Skeleton target, float fps, string? name)
    {
        Guard.NotNull(poses);
        Guard.NotNull(target);
        if (poses.Count == 0)
        {
            throw new ArgumentException("Clip must contain at least one pose.", nameof(poses));
        }

        if (!float.IsFinite(fps) || fps <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(fps), fps, "Clip FPS must be finite and positive.");
        }

        TransferResult = null;
        CompressedClip = null;
        Target = target;
        ClipName = name;
        Fps = fps;
        RootScale = 1f;
        ContactIkApplied = false;
        HandContactIkApplied = false;
        JointLimitsApplied = false;
        MotionSmoothingApplied = false;
        ContactBlendApplied = false;
        BodyOrientationApplied = false;
        CollisionAwarenessApplied = false;
        Soma77Applied = false;
        Diagnostics = Array.Empty<ClipDiagnostic>();
        _poses = poses;
        _compressedClip = null;
        _sampleTimes = null;
        _plantedFootMaskPerFrame = null;
        _durationSeconds = poses.Count <= 1 ? 0f : (poses.Count - 1) / fps;
    }

    private RuntimeClipPlayer(CompressedClip compressedClip)
    {
        Guard.NotNull(compressedClip);

        TransferResult = null;
        CompressedClip = compressedClip;
        Target = compressedClip.Target;
        ClipName = compressedClip.Name;
        Fps = compressedClip.Fps;
        RootScale = compressedClip.RootScale;
        ContactIkApplied = compressedClip.ContactIkApplied;
        HandContactIkApplied = compressedClip.HandContactIkApplied;
        JointLimitsApplied = compressedClip.JointLimitsApplied;
        MotionSmoothingApplied = compressedClip.MotionSmoothingApplied;
        ContactBlendApplied = compressedClip.ContactBlendApplied;
        BodyOrientationApplied = compressedClip.BodyOrientationApplied;
        CollisionAwarenessApplied = compressedClip.CollisionAwarenessApplied;
        Soma77Applied = compressedClip.Soma77Applied;
        Diagnostics = compressedClip.Diagnostics;
        _poses = null;
        _compressedClip = compressedClip;
        _sampleTimes = null;
        _plantedFootMaskPerFrame = compressedClip.PlantedFootMaskPerFrame;
        _durationSeconds = compressedClip.DurationSeconds;
    }

    /// <summary>
    /// The underlying clip transfer result produced once at bind time, or <c>null</c> when created
    /// from an imported <see cref="VrmaClip"/> via <see cref="FromVrmaClip"/> or a
    /// <see cref="Retarget.CompressedClip"/> via <see cref="FromCompressedClip"/>.
    /// </summary>
    public TransferClipResult? TransferResult { get; }

    /// <summary>
    /// The underlying compressed clip when created via <see cref="FromCompressedClip"/>, or
    /// <c>null</c> for uncompressed players.
    /// </summary>
    public CompressedClip? CompressedClip { get; }

    /// <summary>The target skeleton this player produces poses for.</summary>
    public Skeleton Target { get; }

    /// <summary>Optional name of the source clip.</summary>
    public string? ClipName { get; }

    /// <summary>Source frame rate in frames per second (average sample rate for non-uniform VRMA clips).</summary>
    public float Fps { get; }

    /// <summary>Number of keyframes in the clip.</summary>
    public int FrameCount => _compressedClip is not null ? _compressedClip.FrameCount : _poses!.Count;

    /// <summary>Clip duration in seconds (<c>(FrameCount - 1) / Fps</c>, or 0 for a single-frame clip).</summary>
    public float DurationSeconds => _durationSeconds;

    /// <summary>Target-to-source hip height ratio applied to root displacement (1 for imported VRMA clips).</summary>
    public float RootScale { get; }

    /// <summary>Whether opt-in foot-contact IK or floor clamping was applied during retargeting.</summary>
    public bool ContactIkApplied { get; }

    /// <summary>Whether opt-in hand-contact IK was applied during retargeting.</summary>
    public bool HandContactIkApplied { get; }

    /// <summary>Whether opt-in anatomical joint limits were applied during retargeting.</summary>
    public bool JointLimitsApplied { get; }

    /// <summary>Whether opt-in temporal motion smoothing was applied during retargeting.</summary>
    public bool MotionSmoothingApplied { get; }

    /// <summary>Whether opt-in contact-aware constraint blending was applied during retargeting.</summary>
    public bool ContactBlendApplied { get; }

    /// <summary>Whether opt-in upper-body and pelvis orientation coordination was applied during retargeting.</summary>
    public bool BodyOrientationApplied { get; }

    /// <summary>Whether opt-in body–environment collision awareness was applied during retargeting.</summary>
    public bool CollisionAwarenessApplied { get; }

    /// <summary>Whether the 77-joint SOMA finger path was used during retargeting.</summary>
    public bool Soma77Applied { get; }

    /// <summary>Clip-level deduplicated diagnostics reported during retargeting.</summary>
    public IReadOnlyList<ClipDiagnostic> Diagnostics { get; }

    /// <summary>
    /// Forwards this clip's transfer/import diagnostics into <paramref name="diagnostics"/>
    /// respecting its severity threshold. Returns the number of diagnostics accepted.
    /// </summary>
    public int ReportTransferDiagnostics(RuntimeDiagnosticsCollector diagnostics, bool deduplicate = true)
    {
        Guard.NotNull(diagnostics);
        return diagnostics.ReportClipDiagnostics(Diagnostics, deduplicate);
    }

    /// <summary>
    /// Retargets a 30-joint <see cref="SomaClip"/> onto <paramref name="target"/> once and returns
    /// a player that samples directly into a <see cref="RuntimePoseBuffer"/>.
    /// </summary>
    public static RuntimeClipPlayer FromSomaClip(
        SomaClip clip,
        Skeleton target,
        ContactIkOptions? contactIk = null,
        bool useSoma77Expansion = false)
        => FromSomaClip(clip, target, contactIk, useSoma77Expansion, handContact: null);

    /// <summary>
    /// Retargets a 30-joint <see cref="SomaClip"/> onto <paramref name="target"/> once with
    /// optional foot-contact IK and opt-in hand-contact IK, returning a direct runtime player.
    /// </summary>
    public static RuntimeClipPlayer FromSomaClip(
        SomaClip clip,
        Skeleton target,
        ContactIkOptions? contactIk,
        bool useSoma77Expansion,
        HandContactOptions? handContact)
        => FromSomaClip(clip, target, contactIk, useSoma77Expansion, handContact, jointLimits: null);

    /// <summary>
    /// Retargets a 30-joint <see cref="SomaClip"/> onto <paramref name="target"/> once with
    /// optional foot-contact IK, hand-contact IK, and anatomical joint limits.
    /// </summary>
    public static RuntimeClipPlayer FromSomaClip(
        SomaClip clip,
        Skeleton target,
        ContactIkOptions? contactIk,
        bool useSoma77Expansion,
        HandContactOptions? handContact,
        JointLimitOptions? jointLimits)
        => FromSomaClip(clip, target, contactIk, useSoma77Expansion, handContact, jointLimits, motionSmoothing: null);

    /// <summary>
    /// Retargets a 30-joint <see cref="SomaClip"/> onto <paramref name="target"/> once with
    /// optional foot-contact IK, hand-contact IK, contact-safe motion smoothing, and anatomical
    /// joint limits.
    /// </summary>
    public static RuntimeClipPlayer FromSomaClip(
        SomaClip clip,
        Skeleton target,
        ContactIkOptions? contactIk,
        bool useSoma77Expansion,
        HandContactOptions? handContact,
        JointLimitOptions? jointLimits,
        MotionSmoothingOptions? motionSmoothing)
        => FromSomaClip(clip, target, contactIk, useSoma77Expansion, handContact, jointLimits, motionSmoothing, contactBlend: null);

    /// <summary>
    /// Retargets a 30-joint <see cref="SomaClip"/> onto <paramref name="target"/> once with
    /// optional foot-contact IK, hand-contact IK, contact-aware blending, contact-safe motion
    /// smoothing, and anatomical joint limits.
    /// </summary>
    public static RuntimeClipPlayer FromSomaClip(
        SomaClip clip,
        Skeleton target,
        ContactIkOptions? contactIk,
        bool useSoma77Expansion,
        HandContactOptions? handContact,
        JointLimitOptions? jointLimits,
        MotionSmoothingOptions? motionSmoothing,
        ContactBlendOptions? contactBlend)
        => FromSomaClip(clip, target, contactIk, useSoma77Expansion, handContact, jointLimits, motionSmoothing, contactBlend, bodyOrientation: null);

    /// <summary>
    /// Retargets a 30-joint <see cref="SomaClip"/> onto <paramref name="target"/> once with
    /// optional body-orientation coordination, foot-contact IK, hand-contact IK, contact-aware
    /// blending, contact-safe motion smoothing, and anatomical joint limits.
    /// </summary>
    public static RuntimeClipPlayer FromSomaClip(
        SomaClip clip,
        Skeleton target,
        ContactIkOptions? contactIk,
        bool useSoma77Expansion,
        HandContactOptions? handContact,
        JointLimitOptions? jointLimits,
        MotionSmoothingOptions? motionSmoothing,
        ContactBlendOptions? contactBlend,
        BodyOrientationOptions? bodyOrientation)
        => FromSomaClip(clip, target, contactIk, useSoma77Expansion, handContact, jointLimits, motionSmoothing, contactBlend, bodyOrientation, collisionAwareness: null);

    /// <summary>
    /// Retargets a 30-joint <see cref="SomaClip"/> onto <paramref name="target"/> once with
    /// optional body-orientation coordination, foot-contact IK, hand-contact IK, contact-aware
    /// blending, body–environment collision awareness, contact-safe motion smoothing, and
    /// anatomical joint limits.
    /// </summary>
    public static RuntimeClipPlayer FromSomaClip(
        SomaClip clip,
        Skeleton target,
        ContactIkOptions? contactIk,
        bool useSoma77Expansion,
        HandContactOptions? handContact,
        JointLimitOptions? jointLimits,
        MotionSmoothingOptions? motionSmoothing,
        ContactBlendOptions? contactBlend,
        BodyOrientationOptions? bodyOrientation,
        CollisionAwarenessOptions? collisionAwareness)
    {
        Guard.NotNull(clip);
        Guard.NotNull(target);
        var transfer = useSoma77Expansion
            ? TransferClip.TransferExpanded(clip, target, contactIk, handContact, jointLimits, motionSmoothing, contactBlend, bodyOrientation, collisionAwareness)
            : TransferClip.Transfer(clip, target, contactIk, handContact, jointLimits, motionSmoothing, contactBlend, bodyOrientation, collisionAwareness);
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
        => FromSoma77Clip(clip, target, contactIk, handContact: null, jointLimits: null, motionSmoothing: null);

    /// <summary>
    /// Retargets a native 77-joint <see cref="Soma77Clip"/> onto <paramref name="target"/> once
    /// with optional foot-contact IK and opt-in hand-contact IK, returning a direct runtime player.
    /// </summary>
    public static RuntimeClipPlayer FromSoma77Clip(
        Soma77Clip clip,
        Skeleton target,
        ContactIkOptions? contactIk,
        HandContactOptions? handContact)
        => FromSoma77Clip(clip, target, contactIk, handContact, jointLimits: null, motionSmoothing: null);

    /// <summary>
    /// Retargets a native 77-joint <see cref="Soma77Clip"/> onto <paramref name="target"/> once
    /// with optional foot-contact IK, hand-contact IK, and anatomical joint limits.
    /// </summary>
    public static RuntimeClipPlayer FromSoma77Clip(
        Soma77Clip clip,
        Skeleton target,
        ContactIkOptions? contactIk,
        HandContactOptions? handContact,
        JointLimitOptions? jointLimits)
        => FromSoma77Clip(clip, target, contactIk, handContact, jointLimits, motionSmoothing: null);

    /// <summary>
    /// Retargets a native 77-joint <see cref="Soma77Clip"/> onto <paramref name="target"/> once
    /// with optional foot-contact IK, hand-contact IK, contact-safe motion smoothing, and
    /// anatomical joint limits.
    /// </summary>
    public static RuntimeClipPlayer FromSoma77Clip(
        Soma77Clip clip,
        Skeleton target,
        ContactIkOptions? contactIk,
        HandContactOptions? handContact,
        JointLimitOptions? jointLimits,
        MotionSmoothingOptions? motionSmoothing)
        => FromSoma77Clip(clip, target, contactIk, handContact, jointLimits, motionSmoothing, contactBlend: null);

    /// <summary>
    /// Retargets a native 77-joint <see cref="Soma77Clip"/> onto <paramref name="target"/> once
    /// with optional foot-contact IK, hand-contact IK, contact-aware blending, contact-safe motion
    /// smoothing, and anatomical joint limits.
    /// </summary>
    public static RuntimeClipPlayer FromSoma77Clip(
        Soma77Clip clip,
        Skeleton target,
        ContactIkOptions? contactIk,
        HandContactOptions? handContact,
        JointLimitOptions? jointLimits,
        MotionSmoothingOptions? motionSmoothing,
        ContactBlendOptions? contactBlend)
        => FromSoma77Clip(clip, target, contactIk, handContact, jointLimits, motionSmoothing, contactBlend, bodyOrientation: null);

    /// <summary>
    /// Retargets a native 77-joint <see cref="Soma77Clip"/> onto <paramref name="target"/> once
    /// with optional body-orientation coordination, foot-contact IK, hand-contact IK, contact-aware
    /// blending, contact-safe motion smoothing, and anatomical joint limits.
    /// </summary>
    public static RuntimeClipPlayer FromSoma77Clip(
        Soma77Clip clip,
        Skeleton target,
        ContactIkOptions? contactIk,
        HandContactOptions? handContact,
        JointLimitOptions? jointLimits,
        MotionSmoothingOptions? motionSmoothing,
        ContactBlendOptions? contactBlend,
        BodyOrientationOptions? bodyOrientation)
        => FromSoma77Clip(clip, target, contactIk, handContact, jointLimits, motionSmoothing, contactBlend, bodyOrientation, collisionAwareness: null);

    /// <summary>
    /// Retargets a native 77-joint <see cref="Soma77Clip"/> onto <paramref name="target"/> once
    /// with optional body-orientation coordination, foot-contact IK, hand-contact IK, contact-aware
    /// blending, body–environment collision awareness, contact-safe motion smoothing, and anatomical
    /// joint limits.
    /// </summary>
    public static RuntimeClipPlayer FromSoma77Clip(
        Soma77Clip clip,
        Skeleton target,
        ContactIkOptions? contactIk,
        HandContactOptions? handContact,
        JointLimitOptions? jointLimits,
        MotionSmoothingOptions? motionSmoothing,
        ContactBlendOptions? contactBlend,
        BodyOrientationOptions? bodyOrientation,
        CollisionAwarenessOptions? collisionAwareness)
    {
        Guard.NotNull(clip);
        Guard.NotNull(target);
        return new RuntimeClipPlayer(TransferClip.Transfer(clip, target, contactIk, handContact, jointLimits, motionSmoothing, contactBlend, bodyOrientation, collisionAwareness));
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
    /// Wraps a <see cref="Retarget.CompressedClip"/> so it can be sampled, blended, and crossfaded
    /// directly from its compact bit-packed tracks without decompressing the full clip in memory.
    /// </summary>
    public static RuntimeClipPlayer FromCompressedClip(CompressedClip compressedClip)
        => new(compressedClip);

    /// <summary>
    /// Wraps a sequence of canonical <see cref="Pose"/> frames (for example from
    /// <see cref="AnimationCompressor.Decompress(CompressedClip)"/>) for direct runtime sampling.
    /// </summary>
    public static RuntimeClipPlayer FromPoses(
        IReadOnlyList<Pose> poses,
        Skeleton target,
        float fps,
        string? name = null)
        => new(poses, target, fps, name);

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

        if (_compressedClip is not null)
        {
            var resolved = _compressedClip.ResolveSampleTime(timeSeconds, loop, playbackSpeed);
            var exact = FrameCount <= 1 || _durationSeconds <= 0f ? 0f : resolved * Fps;
            _compressedClip.SampleAtExactFrame(exact, destination, resolved);
            return;
        }

        var poses = _poses!;
        var duration = _durationSeconds;
        if (FrameCount == 1 || duration <= 0f)
        {
            destination.WriteFrom(poses[0], 0f);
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
            destination.WriteFrom(poses[FrameCount - 1], resolvedTime);
            return;
        }

        var index1 = index0 + 1;
        var alpha = exactFrame - index0;
        destination.WriteInterpolated(poses[index0], poses[index1], alpha, resolvedTime);
    }

    /// <summary>
    /// Diagnostic-aware sampling: validates inputs and sampled poses (rejecting invalid poses
    /// without mutating <paramref name="destination"/> and reporting
    /// <see cref="DiagnosticCodes.RuntimeInvalidPose"/>), then checks planted foot contacts and
    /// sole floor penetration (reporting <see cref="DiagnosticCodes.RuntimeContactFailure"/>).
    /// Allocates zero heap memory on healthy frames. Returns <c>true</c> if a valid pose was
    /// written to <paramref name="destination"/>; <c>false</c> if rejected.
    /// </summary>
    public bool Sample(
        float timeSeconds,
        RuntimePoseBuffer destination,
        bool loop,
        float playbackSpeed,
        RuntimeDiagnosticsCollector? diagnostics,
        ContactTolerances? contactTolerances = null)
    {
        Guard.NotNull(destination);
        if (!float.IsFinite(timeSeconds) || !float.IsFinite(playbackSpeed))
        {
            diagnostics?.Report(
                DiagnosticCodes.RuntimeInvalidPose,
                DiagnosticSeverity.Error,
                "Sample time or playback speed is non-finite; pose rejected.");
            return false;
        }

        if (!ReferenceEquals(destination.Skeleton, Target) && destination.JointCount != Target.Count)
        {
            diagnostics?.Report(
                DiagnosticCodes.RuntimeInvalidPose,
                DiagnosticSeverity.Error,
                $"Destination buffer has {destination.JointCount} joints, expected {Target.Count} for target '{Target.Definition.Name}'; pose rejected.");
            return false;
        }

        var duration = _durationSeconds;
        byte plantedMask = 0;
        bool wrote;

        if (_compressedClip is not null)
        {
            var resolvedTime = _compressedClip.ResolveSampleTime(timeSeconds, loop, playbackSpeed);
            var exactFrame = FrameCount <= 1 || duration <= 0f ? 0f : resolvedTime * Fps;
            _compressedClip.SampleAtExactFrame(exactFrame, destination, resolvedTime);
            wrote = true;

            if (_plantedFootMaskPerFrame is not null)
            {
                if (FrameCount == 1 || duration <= 0f)
                {
                    plantedMask = _plantedFootMaskPerFrame[0];
                }
                else
                {
                    var index0 = (int)MathF.Floor(exactFrame);
                    if (index0 < 0)
                    {
                        index0 = 0;
                    }

                    if (index0 >= FrameCount - 1)
                    {
                        plantedMask = _plantedFootMaskPerFrame[FrameCount - 1];
                    }
                    else
                    {
                        var alpha = exactFrame - index0;
                        plantedMask = alpha <= 0f
                            ? _plantedFootMaskPerFrame[index0]
                            : alpha >= 1f
                                ? _plantedFootMaskPerFrame[index0 + 1]
                                : (byte)(_plantedFootMaskPerFrame[index0] & _plantedFootMaskPerFrame[index0 + 1]);
                    }
                }
            }
        }
        else if (FrameCount == 1 || duration <= 0f)
        {
            wrote = destination.TryWriteFrom(_poses![0], 0f, diagnostics);
            if (_plantedFootMaskPerFrame is not null)
            {
                plantedMask = _plantedFootMaskPerFrame[0];
            }
        }
        else
        {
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
                wrote = TrySampleNonUniform(resolvedTime, destination, diagnostics);
            }
            else
            {
                var poses = _poses!;
                var exactFrame = resolvedTime * Fps;
                var index0 = (int)MathF.Floor(exactFrame);
                if (index0 < 0)
                {
                    index0 = 0;
                }

                if (index0 >= FrameCount - 1)
                {
                    wrote = destination.TryWriteFrom(poses[FrameCount - 1], resolvedTime, diagnostics);
                    if (_plantedFootMaskPerFrame is not null)
                    {
                        plantedMask = _plantedFootMaskPerFrame[FrameCount - 1];
                    }
                }
                else
                {
                    var index1 = index0 + 1;
                    var alpha = exactFrame - index0;
                    wrote = destination.TryWriteInterpolated(poses[index0], poses[index1], alpha, resolvedTime, diagnostics);
                    if (_plantedFootMaskPerFrame is not null)
                    {
                        plantedMask = alpha <= 0f
                            ? _plantedFootMaskPerFrame[index0]
                            : alpha >= 1f
                                ? _plantedFootMaskPerFrame[index1]
                                : (byte)(_plantedFootMaskPerFrame[index0] & _plantedFootMaskPerFrame[index1]);
                    }
                }
            }
        }

        if (!wrote)
        {
            return false;
        }

        if (diagnostics is not null)
        {
            destination.CheckPlantedFootMask(plantedMask, diagnostics, contactTolerances);
        }

        return true;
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
        var poses = _poses!;
        var times = _sampleTimes!;
        var targetTime = times[0] + resolvedTime;
        if (targetTime <= times[0])
        {
            destination.WriteFrom(poses[0], resolvedTime);
            return;
        }

        var lastIndex = times.Length - 1;
        if (targetTime >= times[lastIndex])
        {
            destination.WriteFrom(poses[lastIndex], resolvedTime);
            return;
        }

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
        destination.WriteInterpolated(poses[lo], poses[hi], alpha, resolvedTime);
    }

    private bool TrySampleNonUniform(
        float resolvedTime,
        RuntimePoseBuffer destination,
        RuntimeDiagnosticsCollector? diagnostics)
    {
        var poses = _poses!;
        var times = _sampleTimes!;
        var targetTime = times[0] + resolvedTime;
        if (targetTime <= times[0])
        {
            return destination.TryWriteFrom(poses[0], resolvedTime, diagnostics);
        }

        var lastIndex = times.Length - 1;
        if (targetTime >= times[lastIndex])
        {
            return destination.TryWriteFrom(poses[lastIndex], resolvedTime, diagnostics);
        }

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
        return destination.TryWriteInterpolated(poses[lo], poses[hi], alpha, resolvedTime, diagnostics);
    }

    internal static byte[]? BuildPlantedFootMasks(
        IReadOnlyList<IReadOnlyCollection<HumanoidJoint>?>? labelsPerFrame,
        int frameCount)
    {
        if (labelsPerFrame is null || labelsPerFrame.Count != frameCount)
        {
            return null;
        }

        var masks = new byte[frameCount];
        var anyPlanted = false;
        for (var f = 0; f < frameCount; f++)
        {
            var frameLabels = labelsPerFrame[f];
            if (frameLabels is null || frameLabels.Count == 0)
            {
                continue;
            }

            byte mask = 0;
            foreach (var joint in frameLabels)
            {
                switch (joint)
                {
                    case HumanoidJoint.LeftFoot:
                        mask |= 1 << 0;
                        break;
                    case HumanoidJoint.RightFoot:
                        mask |= 1 << 1;
                        break;
                    case HumanoidJoint.LeftToes:
                        mask |= 1 << 2;
                        break;
                    case HumanoidJoint.RightToes:
                        mask |= 1 << 3;
                        break;
                }
            }

            if (mask != 0)
            {
                masks[f] = mask;
                anyPlanted = true;
            }
        }

        return anyPlanted ? masks : null;
    }

    private static IReadOnlyList<ClipDiagnostic> ConvertDiagnostics(IReadOnlyList<Diagnostic> diagnostics)
    {
        if (diagnostics is null || diagnostics.Count == 0)
        {
            return Array.Empty<ClipDiagnostic>();
        }

        var result = new ClipDiagnostic[diagnostics.Count];
        for (var i = 0; i < diagnostics.Count; i++)
        {
            result[i] = ClipDiagnostic.FromDiagnostic(diagnostics[i], 0);
        }

        return result;
    }
}
