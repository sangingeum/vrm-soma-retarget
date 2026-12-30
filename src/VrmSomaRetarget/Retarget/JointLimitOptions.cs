using VrmSomaRetarget.Canonical;

namespace VrmSomaRetarget.Retarget;

/// <summary>
/// Options for the opt-in anatomical joint-limit pass (<see cref="JointLimitSolver"/>).
/// </summary>
/// <remarks>
/// Disabled by default: passing <c>null</c> or setting <see cref="Enable"/> to <c>false</c>
/// leaves retargeted poses bit-identical to the unclamped path. When enabled in
/// <see cref="TransferClip"/>, joint limits run last (after foot-contact IK and hand-contact IK)
/// so impossible rotations from either raw retargeting or additive IK passes are caught and
/// clamped deterministically.
/// </remarks>
public sealed class JointLimitOptions
{
    /// <summary>Master switch for joint-limit clamping. When <c>false</c>, poses are left untouched.</summary>
    public bool Enable { get; init; } = true;

    /// <summary>
    /// When <c>true</c> (default), starts from <see cref="JointLimitSolver.DefaultLimits"/> and
    /// applies any entries in <see cref="Overrides"/> on top. When <c>false</c>, only joints
    /// present in <see cref="Overrides"/> are clamped.
    /// </summary>
    public bool UseDefaultTable { get; init; } = true;

    /// <summary>Optional per-joint limit overrides (replaces or adds to the default anatomical table).</summary>
    public IReadOnlyDictionary<HumanoidJoint, JointLimit>? Overrides { get; init; }

    /// <summary>
    /// Minimum angular excess in degrees before <see cref="DiagnosticCodes.JointLimitClamped"/> is
    /// emitted (avoids noisy warnings on sub-degree numerical boundary jitter). Defaults to <c>0.5</c>°.
    /// </summary>
    public float DiagnosticToleranceDegrees { get; init; } = 0.5f;

    /// <summary>Default joint-limit options using <see cref="JointLimitSolver.DefaultLimits"/>.</summary>
    public static JointLimitOptions Default { get; } = new();

    internal void Validate()
    {
        if (!float.IsFinite(DiagnosticToleranceDegrees) || DiagnosticToleranceDegrees < 0f || DiagnosticToleranceDegrees > 45f)
        {
            throw new ArgumentOutOfRangeException(
                nameof(DiagnosticToleranceDegrees),
                DiagnosticToleranceDegrees,
                "DiagnosticToleranceDegrees must lie in [0, 45].");
        }

        if (Overrides is not null)
        {
            foreach (var entry in Overrides)
            {
                if (entry.Value is null)
                {
                    throw new ArgumentException($"JointLimitOptions.Overrides contains a null limit for {entry.Key}.", nameof(Overrides));
                }

                entry.Value.Validate();
            }
        }
    }
}
