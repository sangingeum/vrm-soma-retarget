namespace VrmSomaRetarget.Validation;

/// <summary>The four-state contact classification of E31a-E31d.</summary>
public enum ContactState
{
    /// <summary>Inside the tolerance band and slow: the joint is on the ground.</summary>
    Planted,

    /// <summary>Below the band: the joint has sunk below its contact reference by more than the penetration allowance.</summary>
    Penetrated,

    /// <summary>Above the band: the joint is off the ground.</summary>
    Elevated,

    /// <summary>Inside the band but moving faster than the velocity tolerance.</summary>
    Moving,
}

/// <summary>The contact tolerances of E31: <c>h_tol</c>, <c>p_tol</c> and <c>v_tol</c>. Proposed defaults.</summary>
public sealed class ContactTolerances
{
    /// <summary>Allowed height above the contact reference, metres (<c>h_tol</c>).</summary>
    public float HeightTolerance { get; init; } = 0.02f;

    /// <summary>Allowed compression below the contact reference, metres (<c>p_tol</c>).</summary>
    public float PenetrationTolerance { get; init; } = 0.03f;

    /// <summary>Maximum speed of a planted joint, metres per second (<c>v_tol</c>).</summary>
    public float VelocityTolerance { get; init; } = 0.15f;

    /// <summary>The proposed defaults: 0.02 m, 0.03 m, 0.15 m/s.</summary>
    public static ContactTolerances Default { get; } = new();
}

/// <summary>
/// The geometric contact rule of MATH section 11.2 and the ground alignment policies of section
/// 11.3. These are validation and Phase 3 helpers: the v0.1 retarget core measures contact but
/// does not enforce it and does not shift the ground.
/// </summary>
public static class Contact
{
    /// <summary>The signed gap of a joint: its height above the rig's own contact reference, metres.</summary>
    public static float Gap(float jointHeight, float restHeight) => jointHeight - restHeight;

    /// <summary>
    /// Classifies a contact joint from its signed gap and its speed (metres, metres per second).
    /// Precedence: penetration, elevation, motion, planted; the band edges are inclusive.
    /// </summary>
    public static ContactState Classify(float gap, float speed, ContactTolerances? tolerances = null)
    {
        if (!float.IsFinite(gap))
        {
            throw new ArgumentOutOfRangeException(nameof(gap), gap, "The contact gap must be finite.");
        }

        if (!float.IsFinite(speed) || speed < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(speed), speed, "The contact speed must be a non-negative finite number.");
        }

        tolerances ??= ContactTolerances.Default;
        if (gap < -tolerances.PenetrationTolerance)
        {
            return ContactState.Penetrated;
        }

        if (gap > tolerances.HeightTolerance)
        {
            return ContactState.Elevated;
        }

        if (speed > tolerances.VelocityTolerance)
        {
            return ContactState.Moving;
        }

        return ContactState.Planted;
    }

    /// <summary>
    /// The min-gap ground shift of E32: <c>delta = -min(gaps)</c> over the planted joints, 0 when
    /// the set is empty. After the shift no joint of the set is below its reference and at least
    /// one touches it; it is the smallest shift with that property.
    /// </summary>
    public static float MinGapShift(IReadOnlyList<float> gaps)
    {
        Guard.NotNull(gaps);
        if (gaps.Count == 0)
        {
            return 0f;
        }

        var minimum = float.PositiveInfinity;
        foreach (var gap in gaps)
        {
            minimum = MathF.Min(minimum, gap);
        }

        return -minimum;
    }

    /// <summary>
    /// The equal-weight or weighted least-squares shift of E32b: <c>delta = -sum(w g) / sum(w)</c>.
    /// Minimises the weighted squared gaps; individual residuals may be positive or negative.
    /// </summary>
    public static float WeightedLeastSquaresShift(IReadOnlyList<float> gaps, IReadOnlyList<float>? weights = null)
    {
        Guard.NotNull(gaps);
        if (gaps.Count == 0)
        {
            return 0f;
        }

        if (weights is not null && weights.Count != gaps.Count)
        {
            throw new ArgumentException("The weight count must match the gap count.", nameof(weights));
        }

        double weighted = 0.0;
        double total = 0.0;
        for (var i = 0; i < gaps.Count; i++)
        {
            var w = weights is null ? 1.0 : weights[i];
            weighted += w * gaps[i];
            total += w;
        }

        return total <= 0.0 ? 0f : (float)(-weighted / total);
    }
}
