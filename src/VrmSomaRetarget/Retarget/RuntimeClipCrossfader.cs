using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Validation;

namespace VrmSomaRetarget.Retarget;

/// <summary>
/// Manages smooth, allocation-free crossfade transitions between two playing
/// <see cref="RuntimeClipPlayer"/> instances on a shared target <see cref="Skeleton"/>.
/// </summary>
/// <remarks>
/// Two internal <see cref="RuntimePoseBuffer"/> scratch buffers are allocated once in the
/// constructor so per-frame <see cref="Sample"/> and <see cref="Advance"/> calls allocate zero
/// heap memory. At crossfade start (<c>BlendWeight == 0</c>) output matches <see cref="CurrentClip"/>;
/// during the transition output is the weighted slerp/lerp blend; when <c>CrossfadeElapsed &gt;= CrossfadeDuration</c>
/// the transition completes cleanly onto <see cref="NextClip"/>.
/// </remarks>
public sealed class RuntimeClipCrossfader
{
    private readonly RuntimePoseBuffer _fromBuffer;
    private readonly RuntimePoseBuffer _toBuffer;

    private bool _currentLoop;
    private float _currentSpeed = 1f;
    private bool _nextLoop;
    private float _nextSpeed = 1f;

    /// <summary>Creates a crossfader with pre-allocated scratch buffers for <paramref name="target"/>.</summary>
    public RuntimeClipCrossfader(Skeleton target)
    {
        Guard.NotNull(target);
        Target = target;
        _fromBuffer = new RuntimePoseBuffer(target);
        _toBuffer = new RuntimePoseBuffer(target);
    }

    /// <summary>Creates a crossfader bound to <paramref name="profile"/>'s cached target skeleton.</summary>
    public static RuntimeClipCrossfader FromProfile(CharacterRetargetProfile profile)
    {
        Guard.NotNull(profile);
        return new RuntimeClipCrossfader(profile.Skeleton)
        {
            Diagnostics = profile.Diagnostics,
        };
    }

    /// <summary>
    /// Optional runtime diagnostics collector. When attached, clip transfer diagnostics are
    /// forwarded on <see cref="Play"/>/<see cref="CrossfadeTo"/>, invalid sampled poses are
    /// rejected without mutating the destination buffer, and runtime contact failures are reported
    /// with zero heap allocations on healthy frames.
    /// </summary>
    public RuntimeDiagnosticsCollector? Diagnostics { get; set; }

    /// <summary>
    /// Optional foot-contact tolerances used when <see cref="Diagnostics"/> is attached. Defaults
    /// to <see cref="ContactTolerances.Default"/> when <c>null</c>.
    /// </summary>
    public ContactTolerances? ContactTolerances { get; set; }

    /// <summary>Plays a clip registered on <paramref name="profile"/> by its <paramref name="clipId"/>.</summary>
    public void PlayClip(
        CharacterRetargetProfile profile,
        string clipId,
        bool loop = true,
        float playbackSpeed = 1f,
        float startTime = 0f)
    {
        Guard.NotNull(profile);
        if (!profile.TryGetClip(clipId, out var clip) || clip is null)
        {
            throw new KeyNotFoundException($"Clip '{clipId}' is not registered on profile '{profile.CharacterId}'.");
        }

        Play(clip, loop, playbackSpeed, startTime);
    }

    /// <summary>Crossfades to a clip registered on <paramref name="profile"/> by its <paramref name="clipId"/>.</summary>
    public void CrossfadeToClip(
        CharacterRetargetProfile profile,
        string clipId,
        float durationSeconds,
        bool loop = true,
        float playbackSpeed = 1f,
        float nextStartTime = 0f)
    {
        Guard.NotNull(profile);
        if (!profile.TryGetClip(clipId, out var clip) || clip is null)
        {
            throw new KeyNotFoundException($"Clip '{clipId}' is not registered on profile '{profile.CharacterId}'.");
        }

        CrossfadeTo(clip, durationSeconds, loop, playbackSpeed, nextStartTime);
    }

    /// <summary>The target skeleton shared by all clips played through this crossfader.</summary>
    public Skeleton Target { get; }

    /// <summary>The primary playing clip (source clip while crossfading), or <c>null</c> before <see cref="Play"/>.</summary>
    public RuntimeClipPlayer? CurrentClip { get; private set; }

    /// <summary>The incoming clip while a crossfade is active, or <c>null</c> when idle.</summary>
    public RuntimeClipPlayer? NextClip { get; private set; }

    /// <summary>True while a timed transition from <see cref="CurrentClip"/> to <see cref="NextClip"/> is in progress.</summary>
    public bool IsCrossfading => NextClip is not null;

    /// <summary>Current playback cursor of <see cref="CurrentClip"/> in seconds.</summary>
    public float CurrentTime { get; private set; }

    /// <summary>Current playback cursor of <see cref="NextClip"/> in seconds (0 when not crossfading).</summary>
    public float NextTime { get; private set; }

    /// <summary>Total duration of the active crossfade in seconds (0 when not crossfading).</summary>
    public float CrossfadeDuration { get; private set; }

    /// <summary>Elapsed time in seconds of the active crossfade (0 when not crossfading).</summary>
    public float CrossfadeElapsed { get; private set; }

    /// <summary>
    /// Current blend weight toward <see cref="NextClip"/> in <c>[0, 1]</c> (<c>0</c> when not
    /// crossfading or at crossfade start).
    /// </summary>
    public float BlendWeight =>
        NextClip is null || CrossfadeDuration <= 0f
            ? 0f
            : Math.Clamp(CrossfadeElapsed / CrossfadeDuration, 0f, 1f);

    /// <summary>
    /// Immediately switches playback to <paramref name="clip"/>, cancelling any active crossfade.
    /// </summary>
    public void Play(RuntimeClipPlayer clip, bool loop = true, float playbackSpeed = 1f, float startTime = 0f)
    {
        ValidateClip(clip, nameof(clip));
        ValidateFinite(playbackSpeed, nameof(playbackSpeed));
        ValidateFinite(startTime, nameof(startTime));

        CurrentClip = clip;
        _currentLoop = loop;
        _currentSpeed = playbackSpeed;
        CurrentTime = startTime;

        NextClip = null;
        _nextLoop = false;
        _nextSpeed = 1f;
        NextTime = 0f;
        CrossfadeDuration = 0f;
        CrossfadeElapsed = 0f;

        if (Diagnostics is not null)
        {
            clip.ReportTransferDiagnostics(Diagnostics);
        }
    }

    /// <summary>
    /// Starts a crossfade from <see cref="CurrentClip"/> to <paramref name="nextClip"/> over
    /// <paramref name="durationSeconds"/>. If <paramref name="durationSeconds"/> is &lt;= 0 or no
    /// clip is currently playing, switches immediately to <paramref name="nextClip"/>.
    /// </summary>
    public void CrossfadeTo(
        RuntimeClipPlayer nextClip,
        float durationSeconds,
        bool loop = true,
        float playbackSpeed = 1f,
        float nextStartTime = 0f)
    {
        ValidateClip(nextClip, nameof(nextClip));
        ValidateFinite(durationSeconds, nameof(durationSeconds));
        ValidateFinite(playbackSpeed, nameof(playbackSpeed));
        ValidateFinite(nextStartTime, nameof(nextStartTime));

        if (CurrentClip is null || durationSeconds <= 0f)
        {
            Play(nextClip, loop, playbackSpeed, nextStartTime);
            return;
        }

        // If a crossfade is already running and past halfway, promote its target before starting the new fade.
        if (NextClip is not null && BlendWeight >= 0.5f)
        {
            CurrentClip = NextClip;
            _currentLoop = _nextLoop;
            _currentSpeed = _nextSpeed;
            CurrentTime = NextTime;
        }

        NextClip = nextClip;
        _nextLoop = loop;
        _nextSpeed = playbackSpeed;
        NextTime = nextStartTime;
        CrossfadeDuration = durationSeconds;
        CrossfadeElapsed = 0f;

        if (Diagnostics is not null)
        {
            nextClip.ReportTransferDiagnostics(Diagnostics);
        }
    }

    /// <summary>
    /// Samples the current clip or active crossfade blend into <paramref name="destination"/>
    /// without advancing playback clocks and without allocating.
    /// </summary>
    public void Sample(RuntimePoseBuffer destination)
    {
        Guard.NotNull(destination);
        if (CurrentClip is null)
        {
            destination.ResetToRest(0f);
            return;
        }

        var diagnostics = Diagnostics;
        if (diagnostics is null)
        {
            SampleFast(destination);
            return;
        }

        var tolerances = ContactTolerances;
        if (NextClip is null)
        {
            CurrentClip.Sample(CurrentTime, destination, _currentLoop, _currentSpeed, diagnostics, tolerances);
            return;
        }

        var weight = BlendWeight;
        if (weight <= 0f)
        {
            CurrentClip.Sample(CurrentTime, destination, _currentLoop, _currentSpeed, diagnostics, tolerances);
            return;
        }

        if (weight >= 1f)
        {
            NextClip.Sample(NextTime, destination, _nextLoop, _nextSpeed, diagnostics, tolerances);
            return;
        }

        var okFrom = CurrentClip.Sample(CurrentTime, _fromBuffer, _currentLoop, _currentSpeed, diagnostics, tolerances);
        var okTo = NextClip.Sample(NextTime, _toBuffer, _nextLoop, _nextSpeed, diagnostics, tolerances);
        if (!okFrom || !okTo)
        {
            return;
        }

        destination.Blend(_fromBuffer, _toBuffer, weight, _toBuffer.SampleTime);
        destination.CheckSoleFloorPenetration(diagnostics, tolerances);
    }

    /// <summary>
    /// Advances playback clocks by <paramref name="deltaTimeSeconds"/> (must be finite and &gt;= 0),
    /// completes the crossfade cleanly when <c>CrossfadeElapsed &gt;= CrossfadeDuration</c>, and
    /// writes the resulting pose into <paramref name="destination"/> with zero heap allocations.
    /// </summary>
    public void Advance(float deltaTimeSeconds, RuntimePoseBuffer destination)
    {
        Guard.NotNull(destination);
        if (!float.IsFinite(deltaTimeSeconds) || deltaTimeSeconds < 0f)
        {
            throw new ArgumentException("Delta time must be finite and non-negative.", nameof(deltaTimeSeconds));
        }

        if (CurrentClip is null)
        {
            destination.ResetToRest(0f);
            return;
        }

        CurrentTime += deltaTimeSeconds;

        if (NextClip is not null)
        {
            NextTime += deltaTimeSeconds;
            CrossfadeElapsed += deltaTimeSeconds;

            if (CrossfadeElapsed >= CrossfadeDuration)
            {
                CurrentClip = NextClip;
                _currentLoop = _nextLoop;
                _currentSpeed = _nextSpeed;
                CurrentTime = NextTime;

                NextClip = null;
                _nextLoop = false;
                _nextSpeed = 1f;
                NextTime = 0f;
                CrossfadeDuration = 0f;
                CrossfadeElapsed = 0f;
            }
        }

        Sample(destination);
    }

    private void SampleFast(RuntimePoseBuffer destination)
    {
        if (NextClip is null)
        {
            CurrentClip!.Sample(CurrentTime, destination, _currentLoop, _currentSpeed);
            return;
        }

        var weight = BlendWeight;
        if (weight <= 0f)
        {
            CurrentClip!.Sample(CurrentTime, destination, _currentLoop, _currentSpeed);
            return;
        }

        if (weight >= 1f)
        {
            NextClip.Sample(NextTime, destination, _nextLoop, _nextSpeed);
            return;
        }

        CurrentClip!.Sample(CurrentTime, _fromBuffer, _currentLoop, _currentSpeed);
        NextClip.Sample(NextTime, _toBuffer, _nextLoop, _nextSpeed);
        destination.Blend(_fromBuffer, _toBuffer, weight, _toBuffer.SampleTime);
    }

    private void ValidateClip(RuntimeClipPlayer clip, string paramName)
    {
        Guard.NotNull(clip);
        if (!ReferenceEquals(clip.Target, Target) && clip.Target.Count != Target.Count)
        {
            throw new ArgumentException(
                $"Clip target has {clip.Target.Count} joints, expected {Target.Count} for '{Target.Definition.Name}'.",
                paramName);
        }
    }

    private static void ValidateFinite(float value, string paramName)
    {
        if (!float.IsFinite(value))
        {
            throw new ArgumentException("Value must be finite.", paramName);
        }
    }
}
