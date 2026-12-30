using VrmSomaRetarget.Collision;

namespace VrmSomaRetarget.Retarget;

/// <summary>
/// Options for the opt-in body–environment collision-awareness pass
/// (<see cref="CollisionAwarenessSolver"/>).
/// </summary>
/// <remarks>
/// Disabled by default when <c>null</c>, when <see cref="Enable"/> is <c>false</c>, or when
/// <see cref="Obstacles"/> is empty / has no enabled obstacles — leaving retargeted poses
/// bit-identical to pure FK / contact-IK output.
/// </remarks>
public sealed class CollisionAwarenessOptions
{
    /// <summary>
    /// Default options (<see cref="Enable"/> = <c>true</c> with empty obstacle list, so no
    /// adjustments occur until obstacles are supplied).
    /// </summary>
    public static CollisionAwarenessOptions Default { get; } = new();

    /// <summary>
    /// Master opt-in switch. When <c>false</c>, <see cref="CollisionAwarenessSolver"/> returns
    /// poses unchanged. Defaults to <c>true</c> when an options object is explicitly supplied.
    /// </summary>
    public bool Enable { get; init; } = true;

    /// <summary>
    /// Environment obstacles to evaluate against the character's collision proxies.
    /// </summary>
    public IReadOnlyList<EnvironmentObstacle>? Obstacles { get; init; }

    /// <summary>
    /// Optional fitted character collision profile (<see cref="CollisionProfileDocument"/>).
    /// When <c>null</c>, deterministic default body proxies are derived directly from the target
    /// <see cref="Canonical.Skeleton"/> segment lengths and hip height.
    /// </summary>
    public CollisionProfileDocument? Profile { get; init; }

    /// <summary>
    /// Penetration depths at or below this threshold (in metres) are treated as resolved and do
    /// not trigger corrective motion. Defaults to <c>0.002</c> m (2 mm).
    /// </summary>
    public float PenetrationToleranceMetres { get; init; } = 0.002f;

    /// <summary>
    /// Residual penetrations exceeding this threshold (in metres) after bounded resolution emit
    /// <see cref="Canonical.DiagnosticCodes.CollisionPenetrationResidual"/>. Defaults to
    /// <c>0.003</c> m (3 mm).
    /// </summary>
    public float DiagnosticToleranceMetres { get; init; } = 0.003f;

    /// <summary>
    /// Maximum cumulative root translation displacement allowed per pose to clear torso, pelvis,
    /// or head penetrations, in metres. Defaults to <c>0.15</c> m.
    /// </summary>
    public float MaxRootCorrectionMetres { get; init; } = 0.15f;

    /// <summary>
    /// Maximum cumulative limb endpoint displacement allowed per arm or leg to clear limb
    /// penetrations via analytic two-bone IK, in metres. Defaults to <c>0.20</c> m.
    /// </summary>
    public float MaxLimbCorrectionMetres { get; init; } = 0.20f;

    /// <summary>
    /// Maximum solver refinement passes per frame (<c>1..8</c>). Defaults to <c>3</c>.
    /// </summary>
    public int MaxIterations { get; init; } = 3;

    /// <summary>
    /// Priority 1: push root translation minimally along the obstacle outward normal when pelvis,
    /// torso, or head proxies penetrate an obstacle. Defaults to <c>true</c>.
    /// </summary>
    public bool ResolveRoot { get; init; } = true;

    /// <summary>
    /// Priority 2: adjust arms via analytic two-bone IK when upper-arm, forearm, or hand proxies
    /// penetrate an obstacle. Defaults to <c>true</c>.
    /// </summary>
    public bool ResolveArms { get; init; } = true;

    /// <summary>
    /// Priority 3: adjust legs via analytic two-bone IK when thigh, shin, or foot proxies
    /// penetrate a non-floor obstacle. Defaults to <c>true</c>.
    /// </summary>
    public bool ResolveLegs { get; init; } = true;

    /// <summary>
    /// When <c>true</c> (default), obstacles marked <see cref="EnvironmentObstacle.IsFloor"/> do
    /// not trigger leg IK pushes and root pushes will not push the hips downward past the current
    /// root height when a floor obstacle is present, keeping floor contact under the ownership of
    /// <see cref="FootContactSolver"/>.
    /// </summary>
    public bool RespectFloorContacts { get; init; } = true;

    /// <summary>True when <see cref="Enable"/> is set and at least one enabled obstacle is present.</summary>
    public bool HasActiveObstacles
    {
        get
        {
            if (!Enable || Obstacles is null || Obstacles.Count == 0)
            {
                return false;
            }

            for (var i = 0; i < Obstacles.Count; i++)
            {
                if (Obstacles[i] is { Enabled: true })
                {
                    return true;
                }
            }

            return false;
        }
    }

    internal void Validate()
    {
        ValidateNonNegative(PenetrationToleranceMetres, nameof(PenetrationToleranceMetres));
        ValidateNonNegative(DiagnosticToleranceMetres, nameof(DiagnosticToleranceMetres));
        ValidateNonNegative(MaxRootCorrectionMetres, nameof(MaxRootCorrectionMetres));
        ValidateNonNegative(MaxLimbCorrectionMetres, nameof(MaxLimbCorrectionMetres));

        if (MaxIterations < 1 || MaxIterations > 8)
        {
            throw new ArgumentOutOfRangeException(
                nameof(MaxIterations),
                MaxIterations,
                "MaxIterations must be in [1, 8].");
        }

        if (Obstacles is not null)
        {
            for (var i = 0; i < Obstacles.Count; i++)
            {
                var obstacle = Obstacles[i]
                    ?? throw new ArgumentException($"Obstacles[{i}] cannot be null.", nameof(Obstacles));
                obstacle.Validate();
            }
        }

        Profile?.Validate();
    }

    private static void ValidateNonNegative(float value, string paramName)
    {
        if (!float.IsFinite(value) || value < 0f)
        {
            throw new ArgumentOutOfRangeException(paramName, value, $"{paramName} must be finite and >= 0.");
        }
    }
}
