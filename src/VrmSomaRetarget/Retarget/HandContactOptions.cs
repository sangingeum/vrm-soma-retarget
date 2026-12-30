namespace VrmSomaRetarget.Retarget;

/// <summary>
/// Options for opt-in analytic two-bone arm IK (<see cref="HandContactSolver"/>): places
/// <c>LeftHand</c> and/or <c>RightHand</c> onto static, frame-span, or per-frame
/// <see cref="HandContactTarget"/>s and optional <see cref="TwoHandConstraint"/>s while preserving
/// natural elbow direction, inter-hand grasp span, and bone lengths.
/// </summary>
/// <remarks>
/// Disabled by default: passing <c>null</c>, setting <see cref="Enable"/> to <c>false</c>, or
/// providing no targets/constraints leaves retargeted poses bit-identical to pure FK / foot-contact
/// transfer.
/// </remarks>
public sealed class HandContactOptions
{
    /// <summary>Master switch for hand contact IK. When <c>false</c>, poses are left untouched.</summary>
    public bool Enable { get; init; } = true;

    /// <summary>
    /// Static or frame-span hand contact targets applied across the clip (bounded by each target's
    /// optional <see cref="HandContactTarget.StartFrame"/> and <see cref="HandContactTarget.EndFrame"/>).
    /// </summary>
    public IReadOnlyList<HandContactTarget>? Targets { get; init; }

    /// <summary>
    /// Optional per-frame hand contact targets aligned with clip frames. When non-null, its length
    /// must match the clip frame count; any hand present on frame <c>f</c> overrides static
    /// <see cref="Targets"/> for that hand on frame <c>f</c>.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<HandContactTarget>?>? TargetsPerFrame { get; init; }

    /// <summary>
    /// Static or frame-span two-hand coordination constraints enforcing a fixed inter-hand grasp
    /// span (<see cref="TwoHandConstraint.SpanMetres"/>) across the clip.
    /// </summary>
    public IReadOnlyList<TwoHandConstraint>? TwoHandConstraints { get; init; }

    /// <summary>
    /// Optional per-frame two-hand coordination constraints aligned with clip frames. When
    /// non-null, its length must match the clip frame count; a non-null entry on frame <c>f</c>
    /// takes precedence over static <see cref="TwoHandConstraints"/> and single-hand targets on
    /// frame <c>f</c>.
    /// </summary>
    public IReadOnlyList<TwoHandConstraint?>? TwoHandConstraintsPerFrame { get; init; }

    /// <summary>
    /// Number of frames over which static/span targets and two-hand constraints ramp smoothly from
    /// 0 to their weight before <c>StartFrame</c> and back to 0 after <c>EndFrame</c>. Must lie in
    /// <c>[0, 30]</c>; defaults to <c>4</c>.
    /// </summary>
    public int BlendFrames { get; init; } = 4;

    /// <summary>
    /// Minimum elbow bend angle in degrees kept by the extension clamp so the arm does not lock
    /// straight or pop. Must lie in <c>[0, 45]</c>; defaults to <c>4</c>.
    /// </summary>
    public float MinElbowBendDegrees { get; init; } = 4f;

    /// <summary>
    /// Reach shortfall tolerance in metres before <see cref="Canonical.DiagnosticCodes.HandContactOutOfReach"/>
    /// is emitted when clamping an unreachable target. Defaults to <c>0.005</c> (5 mm).
    /// </summary>
    public float ReachToleranceMetres { get; init; } = 0.005f;

    /// <summary>
    /// Optional clavicle/shoulder (<c>LeftShoulder</c> / <c>RightShoulder</c>) reach-assist rotation
    /// allowance in degrees (<c>[0, 25]</c>). Defaults to <c>0</c> (torso and shoulders kept fixed).
    /// </summary>
    public float ShoulderAllowanceDegrees { get; init; }

    /// <summary>Default solver parameters with no targets or constraints attached.</summary>
    public static HandContactOptions Default { get; } = new();

    internal bool HasAnyTargets =>
        (Targets is not null && Targets.Count > 0)
        || (TargetsPerFrame is not null && TargetsPerFrame.Count > 0)
        || (TwoHandConstraints is not null && TwoHandConstraints.Count > 0)
        || (TwoHandConstraintsPerFrame is not null && TwoHandConstraintsPerFrame.Count > 0);

    internal void Validate(int? clipFrameCount = null)
    {
        if (BlendFrames < 0 || BlendFrames > 30)
        {
            throw new ArgumentOutOfRangeException(nameof(BlendFrames), BlendFrames, "BlendFrames must lie in [0, 30].");
        }

        if (!float.IsFinite(MinElbowBendDegrees) || MinElbowBendDegrees < 0f || MinElbowBendDegrees > 45f)
        {
            throw new ArgumentOutOfRangeException(nameof(MinElbowBendDegrees), MinElbowBendDegrees, "MinElbowBendDegrees must lie in [0, 45].");
        }

        if (!float.IsFinite(ReachToleranceMetres) || ReachToleranceMetres < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(ReachToleranceMetres), ReachToleranceMetres, "ReachToleranceMetres must be finite and non-negative.");
        }

        if (!float.IsFinite(ShoulderAllowanceDegrees) || ShoulderAllowanceDegrees < 0f || ShoulderAllowanceDegrees > 25f)
        {
            throw new ArgumentOutOfRangeException(nameof(ShoulderAllowanceDegrees), ShoulderAllowanceDegrees, "ShoulderAllowanceDegrees must lie in [0, 25].");
        }

        if (Targets is not null)
        {
            for (var i = 0; i < Targets.Count; i++)
            {
                var target = Targets[i] ?? throw new ArgumentException("HandContactOptions.Targets cannot contain null entries.", nameof(Targets));
                target.Validate();
            }
        }

        if (TargetsPerFrame is not null)
        {
            if (clipFrameCount is { } expected && TargetsPerFrame.Count != expected)
            {
                throw new ArgumentException(
                    $"TargetsPerFrame length ({TargetsPerFrame.Count}) must match clip frame count ({expected}).",
                    nameof(TargetsPerFrame));
            }

            for (var f = 0; f < TargetsPerFrame.Count; f++)
            {
                var frameList = TargetsPerFrame[f];
                if (frameList is null)
                {
                    continue;
                }

                for (var i = 0; i < frameList.Count; i++)
                {
                    var target = frameList[i] ?? throw new ArgumentException("TargetsPerFrame cannot contain null target entries.", nameof(TargetsPerFrame));
                    target.Validate();
                }
            }
        }

        if (TwoHandConstraints is not null)
        {
            for (var i = 0; i < TwoHandConstraints.Count; i++)
            {
                var constraint = TwoHandConstraints[i] ?? throw new ArgumentException("HandContactOptions.TwoHandConstraints cannot contain null entries.", nameof(TwoHandConstraints));
                constraint.Validate();
            }
        }

        if (TwoHandConstraintsPerFrame is not null)
        {
            if (clipFrameCount is { } expected && TwoHandConstraintsPerFrame.Count != expected)
            {
                throw new ArgumentException(
                    $"TwoHandConstraintsPerFrame length ({TwoHandConstraintsPerFrame.Count}) must match clip frame count ({expected}).",
                    nameof(TwoHandConstraintsPerFrame));
            }

            for (var f = 0; f < TwoHandConstraintsPerFrame.Count; f++)
            {
                TwoHandConstraintsPerFrame[f]?.Validate();
            }
        }
    }
}
