using System.Numerics;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Validation;

namespace VrmSomaRetarget.Retarget;

/// <summary>
/// Options for the optional foot-contact solve: the two-bone leg IK (hip-knee-ankle), the planted-foot
/// anchor, the E32 root-height correction (low-pass filtered) and the blend in and out.
/// </summary>
/// <remarks>
/// The solve is opt-in. <see cref="TransferClip.Transfer(Soma.SomaClip, Skeleton)"/> without options returns
/// the same poses it did before the solver existed; pass this options object to
/// <see cref="TransferClip.Transfer(Soma.SomaClip, Skeleton, ContactIkOptions?)"/> (or call
/// <see cref="FootContactSolver.Solve"/> directly) to enable it. The defaults are the values the
/// validation note <c>docs/validation/foot-contact.md</c> measures: 5 blend frames, a 0.6
/// low-pass factor, a 4 degree knee bend at the extension clamp and the E31 tolerances with a
/// 1 mm / 0.005 m/s hysteresis margin.
/// </remarks>
public sealed class ContactIkOptions
{
    /// <summary>
    /// Master switch of the planted-contact solve; <c>false</c> leaves the poses on the IK-off
    /// transfer path unless <see cref="FloorClamp"/> is also <c>true</c>.
    /// </summary>
    public bool Enable { get; init; } = true;

    /// <summary>
    /// The floor-clamp pass: after the planted-foot solve, each foot whose sole points (the rest
    /// floor points under the foot and toe joints, carried by the foot's current world orientation)
    /// lie below the floor is lifted until the lowest sole point reaches <c>y = 0</c> (the leg is
    /// solved at full weight with the foot world orientation kept, the knee kept on the FK knee's
    /// side of the hip-to-target line and the thigh's front used when the FK knee is near-straight).
    /// The pass is independent of the planted-contact classification, so it also lifts feet that
    /// are below the floor while swinging or while the source motion itself is below the floor; it
    /// can be combined with the planted solve or used alone
    /// (<c>Enable = false, FloorClamp = true</c>). Default <c>false</c>: the poses are unchanged.
    /// </summary>
    public bool FloorClamp { get; init; }

    /// <summary>
    /// Per-foot IK weights for <see cref="HumanoidJoint.LeftFoot"/> and
    /// <see cref="HumanoidJoint.RightFoot"/>, each in <c>[0, 1]</c>. A missing entry is 1; 0 plants
    /// no foot on that side. Any other key is rejected.
    /// </summary>
    public IReadOnlyDictionary<HumanoidJoint, float>? Weights { get; init; }

    /// <summary>
    /// Frames over which the IK weight ramps from 0 to 1 before a planted interval and back to 0
    /// after it. 3 to 5 frames are the recommended values; the default is 5.
    /// </summary>
    public int BlendFrames { get; init; } = 5;

    /// <summary>
    /// First-order low-pass coefficient for the E32 root-height correction, in <c>(0, 1]</c>:
    /// <c>shift[f] = shift[f-1] + alpha * (raw[f] - shift[f-1])</c>, run forward then backward so
    /// the filter is zero-phase. 1 applies the correction unfiltered; the default 0.6 smooths it.
    /// </summary>
    public float RootHeightSmoothing { get; init; } = 0.6f;

    /// <summary>
    /// Smallest knee bend kept by the extension clamp, in degrees: the reach is clamped so the knee
    /// never straightens past this bend and does not pop. Default 4; 0 disables the clamp and
    /// allows a fully straight leg.
    /// </summary>
    public float MinKneeBendDegrees { get; init; } = 4f;

    /// <summary>Contact tolerances of the E31 fallback (defaults: 0.02 m / 0.03 m / 0.15 m/s).</summary>
    public ContactTolerances Tolerances { get; init; } = ContactTolerances.Default;

    /// <summary>Height hysteresis margin for the E31 fallback, metres: a joint that is already planted stays planted this far outside the E31 band.</summary>
    public float HysteresisHeight { get; init; } = 0.001f;

    /// <summary>Speed hysteresis margin for the E31 fallback, metres per second: a joint that is already planted stays planted up to this much faster than the E31 velocity tolerance.</summary>
    public float HysteresisVelocity { get; init; } = 0.005f;

    /// <summary>
    /// Whether the clip is in place (the root is fixed horizontally and the ground moves backwards
    /// under the character) instead of a root-motion clip. When <c>true</c> the planted-contact
    /// rule is evaluated in the ground frame — the contact-joint speed subtracts
    /// <see cref="GroundVelocity"/> — and the planted-foot anchors are held in that frame, moving
    /// with the ground. When <c>false</c> (the default) the solve keeps its root-motion behaviour:
    /// speeds and anchors are measured in the fixed model-space frame. In this mode the blend
    /// frames follow the source foot's ankle height rather than holding the planted interval's
    /// height (the root-motion path still holds it), so a blend-out does not pull a nearly straight
    /// leg toward a held low ankle while the source heel lifts.
    /// </summary>
    public bool InPlace { get; init; }

    /// <summary>
    /// The horizontal velocity of the ground relative to the model's fixed horizontal frame, metres
    /// per second, used when <see cref="InPlace"/> is <c>true</c>: for a walk advancing along +Z
    /// the ground moves along −Z, so the value is <c>(0, 0, −speed)</c>. It must be finite and
    /// horizontal (Y = 0). <c>null</c> (the default) derives it from the clip as the stance-foot
    /// consensus of the height-band contact joint-frames
    /// (<see cref="FootContactSolver.ResolveGroundVelocity"/>). A value set while
    /// <see cref="InPlace"/> is <c>false</c> is rejected.
    /// </summary>
    public Vector3? GroundVelocity { get; init; }

    /// <summary>
    /// Minimum contiguous planted-interval length (in frames) required before a foot interval is
    /// anchored (<c>&gt;= 1</c>). Values above 1 filter out spurious 1–2 frame running or landing
    /// contact chatter blips that would otherwise cause sudden knee snaps. Default <c>1</c>
    /// (preserves every interval).
    /// </summary>
    public int MinContactFrames { get; init; } = 1;

    /// <summary>
    /// Maximum unplanted gap length (in frames) bridged between two consecutive planted intervals
    /// of the same foot (<c>&gt;= 0</c>). Bridging 1–2 frame dropout flickers during heel-to-toe
    /// roll or landing bounce keeps one continuous anchor instead of fracturing into conflicting
    /// anchors. Applied before <see cref="MinContactFrames"/>. Default <c>0</c> (no bridging).
    /// </summary>
    public int MaxGapMergeFrames { get; init; }

    /// <summary>
    /// Maximum vertical pelvis/root drop (in metres, <c>&gt;= 0</c>) allowed to keep planted feet
    /// within leg reach (<see cref="MinKneeBendDegrees"/>) during wide running strides, deep
    /// landings, or straight-leg stand-ups. The required drop is shaped with a smooth-step ramp
    /// envelope over <see cref="BlendFrames"/> so the pelvis never pops. Default <c>0</c>
    /// (disabled; uses only the E32 root-height shift).
    /// </summary>
    public float MaxRootReachDropMetres { get; init; }

    /// <summary>
    /// When <c>true</c>, blend-in and blend-out frames follow the source foot's ankle height (plus
    /// decaying toe offset) instead of holding the flat planted interval's edge height, avoiding
    /// resistance against heel lift during toe-off or foot descent before landing. Default
    /// <c>false</c> (<see cref="InPlace"/> always follows source height on blend frames).
    /// </summary>
    public bool FollowSourceBlendHeight { get; init; }

    /// <summary>
    /// When <c>true</c>, shapes the <see cref="BlendFrames"/> onset and release ramps with a cubic
    /// Hermite smooth-step curve (<c>3u^2 - 2u^3</c>) instead of a piecewise-linear ramp, removing
    /// slope discontinuities at stance entry and exit. Default <c>false</c> (linear ramp).
    /// </summary>
    public bool SmoothBlendRamp { get; init; }

    /// <summary>
    /// When <c>true</c>, distinguishes heel-strike (foot-only), flat-foot (foot + toes), and
    /// toe-off (toes-only) sub-phases inside each planted interval: flat-foot locks to the mean
    /// stance orientation, heel-strike lets the foot pitch into the flat anchor around the pinned
    /// ankle, and toe-off lets the heel roll up around the pinned ball/toes pivot. Default
    /// <c>false</c> (constant mean foot orientation over the interval).
    /// </summary>
    public bool AllowFootRoll { get; init; }

    /// <summary>The default options (planted solve on, floor clamp off, 5 blend frames, 0.6 root smoothing, 4 degree minimum knee bend, 1 mm / 0.005 m/s hysteresis).</summary>
    public static ContactIkOptions Default { get; } = new();

    /// <summary>
    /// Locomotion-stabilized preset tuned for walking, running, and landing: enables smooth
    /// reach-preserving pelvis drop (up to 60 mm) and source-following blend-in/out height while
    /// preserving all planted contact intervals. Combine with <see cref="MinContactFrames"/>,
    /// <see cref="MaxGapMergeFrames"/>, <see cref="SmoothBlendRamp"/>, or <see cref="AllowFootRoll"/>
    /// for noisy high-speed running or articulated toe-off clips.
    /// </summary>
    public static ContactIkOptions Stabilized { get; } = new()
    {
        Enable = true,
        MaxRootReachDropMetres = 0.06f,
        FollowSourceBlendHeight = true,
    };

    /// <summary>The IK weight of one foot; 1 when no entry is given, 0 when the entry is 0.</summary>
    public float WeightFor(HumanoidJoint foot)
    {
        if (Weights is null)
        {
            return 1f;
        }

        return Weights.TryGetValue(foot, out var weight) ? weight : 1f;
    }

    internal void Validate()
    {
        if (BlendFrames < 0 || BlendFrames > 30)
        {
            throw new ArgumentOutOfRangeException(nameof(BlendFrames), BlendFrames, "The blend frame count must lie in [0, 30].");
        }

        if (!(RootHeightSmoothing > 0f && RootHeightSmoothing <= 1f))
        {
            throw new ArgumentOutOfRangeException(nameof(RootHeightSmoothing), RootHeightSmoothing, "The root height smoothing must lie in (0, 1].");
        }

        if (!(MinKneeBendDegrees >= 0f && MinKneeBendDegrees <= 45f))
        {
            throw new ArgumentOutOfRangeException(nameof(MinKneeBendDegrees), MinKneeBendDegrees, "The minimum knee bend must lie in [0, 45] degrees.");
        }

        if (!float.IsFinite(HysteresisHeight) || HysteresisHeight < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(HysteresisHeight), HysteresisHeight, "The height hysteresis must be a non-negative finite number.");
        }

        if (!float.IsFinite(HysteresisVelocity) || HysteresisVelocity < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(HysteresisVelocity), HysteresisVelocity, "The velocity hysteresis must be a non-negative finite number.");
        }

        if (MinContactFrames < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(MinContactFrames), MinContactFrames, "MinContactFrames must be at least 1.");
        }

        if (MaxGapMergeFrames < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(MaxGapMergeFrames), MaxGapMergeFrames, "MaxGapMergeFrames must be non-negative.");
        }

        if (!float.IsFinite(MaxRootReachDropMetres) || MaxRootReachDropMetres < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(MaxRootReachDropMetres), MaxRootReachDropMetres, "MaxRootReachDropMetres must be a non-negative finite number.");
        }

        if (GroundVelocity is { } groundVelocity)
        {
            if (!float.IsFinite(groundVelocity.X) || !float.IsFinite(groundVelocity.Y) || !float.IsFinite(groundVelocity.Z))
            {
                throw new ArgumentOutOfRangeException(nameof(GroundVelocity), groundVelocity, "The ground velocity must be finite.");
            }

            if (groundVelocity.Y != 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(GroundVelocity), groundVelocity, "The ground velocity must be horizontal (Y = 0).");
            }

            if (!InPlace)
            {
                throw new ArgumentException("GroundVelocity is only used when InPlace is true.", nameof(GroundVelocity));
            }
        }

        if (Tolerances is null)
        {
            throw new ArgumentNullException(nameof(Tolerances));
        }

        if (!float.IsFinite(Tolerances.HeightTolerance) || !(Tolerances.HeightTolerance > 0f)
            || !float.IsFinite(Tolerances.PenetrationTolerance) || !(Tolerances.PenetrationTolerance > 0f)
            || !float.IsFinite(Tolerances.VelocityTolerance) || !(Tolerances.VelocityTolerance > 0f))
        {
            throw new ArgumentOutOfRangeException(nameof(Tolerances), "The contact tolerances must be positive finite numbers.");
        }

        if (Weights is not null)
        {
            Guard.NotNull(Weights);
            foreach (var entry in Weights)
            {
                if (entry.Key != HumanoidJoint.LeftFoot && entry.Key != HumanoidJoint.RightFoot)
                {
                    throw new ArgumentException(
                        $"The weights are keyed by LeftFoot or RightFoot, not {entry.Key}.", nameof(Weights));
                }

                if (!float.IsFinite(entry.Value) || entry.Value < 0f || entry.Value > 1f)
                {
                    throw new ArgumentOutOfRangeException(nameof(Weights), entry.Value, $"The {entry.Key} weight must lie in [0, 1].");
                }
            }
        }
    }
}
