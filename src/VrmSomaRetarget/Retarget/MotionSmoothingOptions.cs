namespace VrmSomaRetarget.Retarget;

/// <summary>
/// Options for the opt-in temporal motion smoothing pass (<see cref="MotionSmoother"/>).
/// </summary>
/// <remarks>
/// Disabled by default: passing <c>null</c> or setting <see cref="Enable"/> to <c>false</c>
/// leaves retargeted poses bit-identical to the unsmoothed output. Uses a continuous-time
/// exponential low-pass parameterized by cutoff frequency in Hz (<c>alpha = 1 - exp(-2 * pi * fc * dt)</c>),
/// run forward-then-backward (<see cref="ZeroPhase"/> = <c>true</c>) for zero phase lag on clips
/// or causally for live <see cref="RuntimePoseBuffer"/> streams, while protecting planted foot
/// and solved hand contact chains when <see cref="ProtectContacts"/> is <c>true</c>.
/// </remarks>
public sealed class MotionSmoothingOptions
{
    /// <summary>Master switch for temporal motion smoothing. When <c>false</c>, poses are left untouched.</summary>
    public bool Enable { get; init; } = true;

    /// <summary>
    /// Low-pass cutoff frequency for joint rotations, in Hz (<c>&gt; 0</c>). Lower values remove
    /// sharper spikes and jitter; higher values follow raw motion more closely. Defaults to
    /// <c>6.0</c> Hz (half-life ~18.4 ms; ~44% peak reduction on a 1-frame 30 fps spike under
    /// zero-phase filtering).
    /// </summary>
    public float RotationCutoffHz { get; init; } = 6f;

    /// <summary>
    /// Whether to apply temporal smoothing to <see cref="Canonical.Pose.RootTranslation"/> on
    /// frames where root translation is not contact-protected. Defaults to <c>true</c>.
    /// </summary>
    public bool SmoothRootTranslation { get; init; } = true;

    /// <summary>
    /// Low-pass cutoff frequency for <see cref="Canonical.Pose.RootTranslation"/>, in Hz
    /// (<c>&gt; 0</c>), used when <see cref="SmoothRootTranslation"/> is <c>true</c>. Defaults to
    /// <c>6.0</c> Hz.
    /// </summary>
    public float RootCutoffHz { get; init; } = 6f;

    /// <summary>
    /// When <c>true</c> (default), runs the exponential low-pass forward then backward over a clip
    /// for zero temporal phase lag. When <c>false</c>, runs a single causal forward pass.
    /// </summary>
    public bool ZeroPhase { get; init; } = true;

    /// <summary>
    /// When <c>true</c> (default), frames carrying planted foot contacts or active hand-contact
    /// targets/constraints lock their supporting kinematic chains (and root translation) to their
    /// exact solved contact poses so contacts are never smeared or lifted.
    /// </summary>
    public bool ProtectContacts { get; init; } = true;

    /// <summary>Default smoothing options (enabled, 6 Hz cutoff for rotations and root, zero-phase, contact-safe).</summary>
    public static MotionSmoothingOptions Default { get; } = new();

    internal void Validate()
    {
        if (!float.IsFinite(RotationCutoffHz) || !(RotationCutoffHz > 0f))
        {
            throw new ArgumentOutOfRangeException(
                nameof(RotationCutoffHz),
                RotationCutoffHz,
                "RotationCutoffHz must be a positive finite frequency in Hz.");
        }

        if (!float.IsFinite(RootCutoffHz) || !(RootCutoffHz > 0f))
        {
            throw new ArgumentOutOfRangeException(
                nameof(RootCutoffHz),
                RootCutoffHz,
                "RootCutoffHz must be a positive finite frequency in Hz.");
        }
    }
}
