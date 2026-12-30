using VrmSomaRetarget.Canonical;

namespace VrmSomaRetarget.Retarget;

/// <summary>
/// Two-hand coordination constraint enforcing a required separation <see cref="SpanMetres"/>
/// between <see cref="HumanoidJoint.LeftHand"/> and <see cref="HumanoidJoint.RightHand"/> while
/// grasping or carrying an object.
/// </summary>
/// <remarks>
/// When the raw left and right hand positions do not match <see cref="SpanMetres"/>,
/// <see cref="HandContactSolver"/> distributes the residual along the line connecting the two
/// hands according to <see cref="LeftDistributionBias"/> (default <c>0.5</c> = symmetric
/// distribution preserving their midpoint) before running two-bone arm IK on both arms. If either
/// or both hands cannot satisfy the required span within arm reach (beyond
/// <see cref="SpanToleranceMetres"/>), the arms clamp cleanly and
/// <see cref="DiagnosticCodes.TwoHandSpanUnreachable"/> is emitted.
/// </remarks>
public sealed class TwoHandConstraint
{
    /// <summary>
    /// Optional desired left-hand target (<see cref="HandContactTarget.Hand"/> must be
    /// <see cref="HumanoidJoint.LeftHand"/>). When <c>null</c>, uses the frame's FK left-hand
    /// position and orientation as the raw anchor before enforcing <see cref="SpanMetres"/>.
    /// </summary>
    public HandContactTarget? LeftTarget { get; init; }

    /// <summary>
    /// Optional desired right-hand target (<see cref="HandContactTarget.Hand"/> must be
    /// <see cref="HumanoidJoint.RightHand"/>). When <c>null</c>, uses the frame's FK right-hand
    /// position and orientation as the raw anchor before enforcing <see cref="SpanMetres"/>.
    /// </summary>
    public HandContactTarget? RightTarget { get; init; }

    /// <summary>Required distance between <c>LeftHand</c> and <c>RightHand</c> contact points in metres (must be &gt; 0).</summary>
    public float SpanMetres { get; init; }

    /// <summary>
    /// Maximum allowed deviation between the achieved post-IK inter-hand distance and the required
    /// span before <see cref="DiagnosticCodes.TwoHandSpanUnreachable"/> is emitted. Defaults to
    /// <c>0.005</c> m (5 mm).
    /// </summary>
    public float SpanToleranceMetres { get; init; } = 0.005f;

    /// <summary>
    /// Fraction of the span residual applied to <c>LeftHand</c> in <c>[0, 1]</c>. <c>0.5</c>
    /// (default) distributes the correction symmetrically preserving the midpoint; <c>0</c> anchors
    /// <c>LeftHand</c> and moves only <c>RightHand</c>; <c>1</c> anchors <c>RightHand</c> and moves
    /// only <c>LeftHand</c>.
    /// </summary>
    public float LeftDistributionBias { get; init; } = 0.5f;

    /// <summary>Overall blend weight of this constraint in <c>[0, 1]</c>. Defaults to <c>1</c>.</summary>
    public float Weight { get; init; } = 1f;

    /// <summary>
    /// Optional inclusive start frame index when used inside
    /// <see cref="HandContactOptions.TwoHandConstraints"/> (<c>null</c> means frame 0).
    /// </summary>
    public int? StartFrame { get; init; }

    /// <summary>
    /// Optional inclusive end frame index when used inside
    /// <see cref="HandContactOptions.TwoHandConstraints"/> (<c>null</c> means the last frame).
    /// </summary>
    public int? EndFrame { get; init; }

    internal void Validate()
    {
        if (!float.IsFinite(SpanMetres) || !(SpanMetres > 0f))
        {
            throw new ArgumentOutOfRangeException(nameof(SpanMetres), SpanMetres, "SpanMetres must be a positive finite number.");
        }

        if (!float.IsFinite(SpanToleranceMetres) || SpanToleranceMetres < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(SpanToleranceMetres), SpanToleranceMetres, "SpanToleranceMetres must be a non-negative finite number.");
        }

        if (!float.IsFinite(LeftDistributionBias) || LeftDistributionBias < 0f || LeftDistributionBias > 1f)
        {
            throw new ArgumentOutOfRangeException(nameof(LeftDistributionBias), LeftDistributionBias, "LeftDistributionBias must lie in [0, 1].");
        }

        if (!float.IsFinite(Weight) || Weight < 0f || Weight > 1f)
        {
            throw new ArgumentOutOfRangeException(nameof(Weight), Weight, "Weight must lie in [0, 1].");
        }

        if (LeftTarget is not null)
        {
            LeftTarget.Validate();
            if (LeftTarget.Hand != HumanoidJoint.LeftHand)
            {
                throw new ArgumentException(
                    $"TwoHandConstraint.LeftTarget.Hand must be LeftHand, not {LeftTarget.Hand}.",
                    nameof(LeftTarget));
            }
        }

        if (RightTarget is not null)
        {
            RightTarget.Validate();
            if (RightTarget.Hand != HumanoidJoint.RightHand)
            {
                throw new ArgumentException(
                    $"TwoHandConstraint.RightTarget.Hand must be RightHand, not {RightTarget.Hand}.",
                    nameof(RightTarget));
            }
        }

        if (StartFrame is { } start && start < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(StartFrame), start, "StartFrame must be non-negative.");
        }

        if (EndFrame is { } end && end < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(EndFrame), end, "EndFrame must be non-negative.");
        }

        if (StartFrame is { } s && EndFrame is { } e && s > e)
        {
            throw new ArgumentException($"StartFrame ({s}) must be <= EndFrame ({e}).", nameof(StartFrame));
        }
    }
}
