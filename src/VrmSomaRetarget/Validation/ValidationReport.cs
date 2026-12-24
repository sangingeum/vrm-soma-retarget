using VrmSomaRetarget.Canonical;

namespace VrmSomaRetarget.Validation;

/// <summary>The v0.1 pass bars of DESIGN section 4.5 / MATH section 11.4, in metres, degrees and ratios.</summary>
public sealed class ValidationBars
{
    /// <summary>Pose reconstruction error bar, degrees.</summary>
    public double RotationDegrees { get; init; } = 1.0;

    /// <summary>Joint position error bar within a rig, metres.</summary>
    public double PositionMetres { get; init; } = 0.01;

    /// <summary>Bone length preservation bar, relative change.</summary>
    public double BoneLengthRatio { get; init; } = 1e-4;

    /// <summary>Contact height change bar, metres (measured and reported in v0.1, enforced in Phase 3).</summary>
    public double ContactMetres { get; init; } = 0.01;

    /// <summary>Rest-pose identity bar, degrees.</summary>
    public double RestIdentityDegrees { get; init; } = 1e-3;

    /// <summary>The default v0.1 bars.</summary>
    public static ValidationBars Default { get; } = new();
}

/// <summary>
/// The result of validating a pose or a round trip: per-joint rotation and position errors,
/// bone length preservation, contact height changes and their maxima.
/// </summary>
public sealed class ValidationReport
{
    private readonly IReadOnlyDictionary<HumanoidJoint, double> _rotation;
    private readonly IReadOnlyDictionary<HumanoidJoint, double> _position;
    private readonly IReadOnlyDictionary<HumanoidJoint, double> _contact;

    internal ValidationReport(
        IReadOnlyDictionary<HumanoidJoint, double> rotation,
        IReadOnlyDictionary<HumanoidJoint, double> position,
        double maxRotation,
        HumanoidJoint? worstRotation,
        double maxPosition,
        HumanoidJoint? worstPosition,
        double maxBoneLengthDeviation,
        HumanoidJoint? worstBoneLength,
        IReadOnlyDictionary<HumanoidJoint, double>? contact = null)
    {
        _rotation = rotation;
        _position = position;
        _contact = contact ?? new Dictionary<HumanoidJoint, double>();
        MaxRotationErrorDegrees = maxRotation;
        WorstRotationJoint = worstRotation;
        MaxPositionErrorMetres = maxPosition;
        WorstPositionJoint = worstPosition;
        MaxBoneLengthDeviation = maxBoneLengthDeviation;
        WorstBoneLengthJoint = worstBoneLength;
    }

    /// <summary>World orientation error per compared joint, degrees (sign-invariant).</summary>
    public IReadOnlyDictionary<HumanoidJoint, double> RotationErrorDegrees => _rotation;

    /// <summary>Joint position error per compared joint, metres, within one rig.</summary>
    public IReadOnlyDictionary<HumanoidJoint, double> PositionErrorMetres => _position;

    /// <summary>Largest rotation error over the compared joints, degrees.</summary>
    public double MaxRotationErrorDegrees { get; }

    /// <summary>The joint with the largest rotation error.</summary>
    public HumanoidJoint? WorstRotationJoint { get; }

    /// <summary>Largest joint position error over the compared joints, metres.</summary>
    public double MaxPositionErrorMetres { get; }

    /// <summary>The joint with the largest position error.</summary>
    public HumanoidJoint? WorstPositionJoint { get; }

    /// <summary>Largest relative change of any parent-to-child bone length between rest and the validated pose.</summary>
    public double MaxBoneLengthDeviation { get; }

    /// <summary>The joint whose parent-to-child bone length changed most.</summary>
    public HumanoidJoint? WorstBoneLengthJoint { get; }

    /// <summary>Contact height change per SOMA contact joint, metres (target gap minus source gap). Empty unless attached.</summary>
    public IReadOnlyDictionary<HumanoidJoint, double> ContactHeightChangeMetres => _contact;

    /// <summary>Largest contact height change over the contact joints, metres (0 when none were measured).</summary>
    public double MaxContactHeightChangeMetres => _contact.Count == 0 ? 0.0 : _contact.Values.Select(Math.Abs).Max();

    /// <summary>Attaches measured contact height changes to this report.</summary>
    public ValidationReport WithContact(IReadOnlyDictionary<HumanoidJoint, double> contactChanges)
        => new(
            _rotation, _position, MaxRotationErrorDegrees, WorstRotationJoint,
            MaxPositionErrorMetres, WorstPositionJoint, MaxBoneLengthDeviation, WorstBoneLengthJoint, contactChanges);

    /// <summary>
    /// Whether the report meets the rotation, position and bone length bars. Contact is measured
    /// and reported but not enforced in v0.1 (DESIGN section 4.5).
    /// </summary>
    public bool Passes(ValidationBars? bars = null)
    {
        bars ??= ValidationBars.Default;
        return MaxRotationErrorDegrees <= bars.RotationDegrees
            && MaxPositionErrorMetres <= bars.PositionMetres
            && MaxBoneLengthDeviation <= bars.BoneLengthRatio;
    }

    /// <summary>A one-line summary that names the worst joint of each metric.</summary>
    public string Describe()
        => $"rotation max {MaxRotationErrorDegrees:0.######} deg ({WorstRotationJoint}), "
         + $"position max {MaxPositionErrorMetres:0.######} m ({WorstPositionJoint}), "
         + $"bone length deviation {MaxBoneLengthDeviation:0.######e+0} ({WorstBoneLengthJoint})"
         + (ContactHeightChangeMetres.Count > 0 ? $", contact max {MaxContactHeightChangeMetres:0.######} m" : string.Empty);
}
