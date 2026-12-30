using VrmSomaRetarget.Canonical;

namespace VrmSomaRetarget.Retarget;

/// <summary>
/// Shaping curve used by <see cref="ContactBlender"/> to ease contact-solver corrections in and
/// out over onset and release ramps.
/// </summary>
public enum ContactBlendCurve
{
    /// <summary>Linear ramp <c>f(u) = u</c>.</summary>
    Linear = 0,

    /// <summary>Cubic Hermite smooth-step <c>f(u) = 3u^2 - 2u^3</c> with zero slope at both ends.</summary>
    SmoothStep = 1,

    /// <summary>Cosine ease <c>f(u) = (1 - cos(pi * u)) / 2</c> with zero slope at both ends.</summary>
    Cosine = 2,
}

/// <summary>
/// Opt-in options for contact-aware constraint blending (<see cref="ContactBlender"/>).
/// Controls how contact-resolved poses (foot-contact IK, hand-contact IK, two-hand constraints,
/// and body/root adjustments) are blended over the raw retargeted pose using time-varying weights
/// and onset/release ramps so contacts do not snap.
/// </summary>
public sealed class ContactBlendOptions
{
    /// <summary>
    /// Default enabled contact-blend options: full plateau weight (<c>1.0</c>), 4-frame smooth-step
    /// ease-in and ease-out ramps on every contact onset and release.
    /// </summary>
    public static ContactBlendOptions Default { get; } = new();

    /// <summary>
    /// Master switch for contact-aware blending. When <see cref="ContactBlendOptions"/> is
    /// <c>null</c> or <c>Enable</c> is <c>false</c>, no blending runs and output is bit-identical
    /// to the unblended solve. Defaults to <c>true</c> on constructed instances.
    /// </summary>
    public bool Enable { get; init; } = true;

    /// <summary>
    /// Global blend weight multiplier in <c>[0, 1]</c>: <c>0</c> keeps the raw retargeted pose,
    /// <c>1</c> applies the full contact-resolved pose on active plateaus. Defaults to <c>1.0</c>.
    /// </summary>
    public float Weight { get; init; } = 1.0f;

    /// <summary>
    /// Weight multiplier in <c>[0, 1]</c> applied to left and right leg/foot contact chains.
    /// Defaults to <c>1.0</c>.
    /// </summary>
    public float FootWeight { get; init; } = 1.0f;

    /// <summary>
    /// Weight multiplier in <c>[0, 1]</c> applied to left and right arm/hand contact chains
    /// (including two-hand coordination constraints). Defaults to <c>1.0</c>.
    /// </summary>
    public float HandWeight { get; init; } = 1.0f;

    /// <summary>
    /// Weight multiplier in <c>[0, 1]</c> applied to root translation and torso/hips body
    /// adjustments driven by active contacts. Defaults to <c>1.0</c>.
    /// </summary>
    public float RootWeight { get; init; } = 1.0f;

    /// <summary>
    /// Number of frames used to ramp a contact weight from <c>0</c> to plateau at each contact
    /// onset (<c>&gt;= 0</c>). Defaults to <c>4</c> frames (~133 ms at 30 fps).
    /// </summary>
    public int EaseInFrames { get; init; } = 4;

    /// <summary>
    /// Number of frames used to ramp a contact weight from plateau back to <c>0</c> at each
    /// contact release (<c>&gt;= 0</c>). Defaults to <c>4</c> frames (~133 ms at 30 fps).
    /// </summary>
    public int EaseOutFrames { get; init; } = 4;

    /// <summary>
    /// Shaping curve evaluated across the onset and release ramps. Defaults to
    /// <see cref="ContactBlendCurve.SmoothStep"/>.
    /// </summary>
    public ContactBlendCurve Curve { get; init; } = ContactBlendCurve.SmoothStep;

    /// <summary>
    /// Optional per-joint multiplier overrides in <c>[0, 1]</c>. When a joint is present in this
    /// dictionary, its effective contact blend weight is multiplied by the entry.
    /// </summary>
    public IReadOnlyDictionary<HumanoidJoint, float>? JointWeights { get; init; }

    /// <summary>
    /// Optional clip-aligned per-frame scalar weight or contact-confidence signal in <c>[0, 1]</c>.
    /// When provided, its length must equal the clip frame count and it modulates the contact
    /// blend weight on each frame.
    /// </summary>
    public IReadOnlyList<float>? FrameWeights { get; init; }

    internal void Validate(int? frameCount = null)
    {
        ValidateUnitWeight(Weight, nameof(Weight));
        ValidateUnitWeight(FootWeight, nameof(FootWeight));
        ValidateUnitWeight(HandWeight, nameof(HandWeight));
        ValidateUnitWeight(RootWeight, nameof(RootWeight));

        if (EaseInFrames < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(EaseInFrames), EaseInFrames, "EaseInFrames must be non-negative.");
        }

        if (EaseOutFrames < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(EaseOutFrames), EaseOutFrames, "EaseOutFrames must be non-negative.");
        }

        if (!Enum.IsDefined(typeof(ContactBlendCurve), Curve))
        {
            throw new ArgumentOutOfRangeException(nameof(Curve), Curve, "Unknown ContactBlendCurve value.");
        }

        if (JointWeights is not null)
        {
            foreach (var kv in JointWeights)
            {
                ValidateUnitWeight(kv.Value, nameof(JointWeights));
            }
        }

        if (FrameWeights is not null)
        {
            if (frameCount.HasValue && FrameWeights.Count != frameCount.Value)
            {
                throw new ArgumentException(
                    $"FrameWeights length ({FrameWeights.Count}) must match clip frame count ({frameCount.Value}).",
                    nameof(FrameWeights));
            }

            for (var i = 0; i < FrameWeights.Count; i++)
            {
                ValidateUnitWeight(FrameWeights[i], nameof(FrameWeights));
            }
        }
    }

    internal static void ValidateUnitWeight(float value, string paramName)
    {
        if (!float.IsFinite(value) || value < 0f || value > 1f)
        {
            throw new ArgumentOutOfRangeException(paramName, value, "Weight must be finite and in [0, 1].");
        }
    }
}
