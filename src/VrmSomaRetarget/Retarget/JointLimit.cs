using System.Numerics;

namespace VrmSomaRetarget.Retarget;

/// <summary>
/// Parameterization of an anatomical joint-rotation limit in canonical T-pose axes
/// (<c>+X</c> left, <c>+Y</c> up, <c>+Z</c> forward).
/// </summary>
public enum JointLimitKind
{
    /// <summary>Isotropic swing cone around <see cref="JointLimit.TwistAxis"/> plus axial twist bounds (ball-and-socket / multi-axis joints).</summary>
    ConeTwist = 0,

    /// <summary>Primary flexion hinge around <see cref="JointLimit.HingeAxis"/> plus tight off-axis and axial twist bounds (knees, elbows, toes).</summary>
    HingeTwist = 1,
}

/// <summary>
/// Anatomical rotation bounds for a single humanoid joint expressed in canonical T-pose model axes
/// (<c>+X</c> left, <c>+Y</c> up, <c>+Z</c> forward) relative to the joint's rest orientation.
/// </summary>
public sealed class JointLimit
{
    /// <summary>Whether the swing component is bounded by an isotropic cone or a directional hinge.</summary>
    public JointLimitKind Kind { get; init; } = JointLimitKind.ConeTwist;

    /// <summary>Canonical T-pose longitudinal twist axis of the bone segment (must be non-zero).</summary>
    public Vector3 TwistAxis { get; init; } = Vector3.UnitY;

    /// <summary>Canonical T-pose primary flexion hinge axis (used when <see cref="Kind"/> is <see cref="JointLimitKind.HingeTwist"/>; must not be collinear with <see cref="TwistAxis"/>).</summary>
    public Vector3 HingeAxis { get; init; } = Vector3.UnitX;

    /// <summary>Minimum allowed axial twist angle around <see cref="TwistAxis"/> in degrees (<c>[-180, 0]</c>).</summary>
    public float MinTwistDegrees { get; init; } = -45f;

    /// <summary>Maximum allowed axial twist angle around <see cref="TwistAxis"/> in degrees (<c>[0, 180]</c>).</summary>
    public float MaxTwistDegrees { get; init; } = 45f;

    /// <summary>Maximum allowed swing cone half-angle in degrees (<c>[0, 180]</c>, used for <see cref="JointLimitKind.ConeTwist"/>).</summary>
    public float MaxSwingDegrees { get; init; } = 60f;

    /// <summary>Minimum allowed hinge angle around <see cref="HingeAxis"/> in degrees (<c>[-180, 180]</c>, used for <see cref="JointLimitKind.HingeTwist"/>).</summary>
    public float MinHingeDegrees { get; init; }

    /// <summary>Maximum allowed hinge angle around <see cref="HingeAxis"/> in degrees (<c>[-180, 180]</c>, used for <see cref="JointLimitKind.HingeTwist"/>).</summary>
    public float MaxHingeDegrees { get; init; } = 150f;

    /// <summary>Maximum allowed off-axis bend perpendicular to both <see cref="TwistAxis"/> and <see cref="HingeAxis"/> in degrees (<c>[0, 90]</c>, used for <see cref="JointLimitKind.HingeTwist"/>).</summary>
    public float MaxOffAxisDegrees { get; init; } = 10f;

    /// <summary>Creates a cone-plus-twist limit for ball-and-socket or multi-axis joints (shoulders, hips, spine, neck, head, wrists, ankles).</summary>
    public static JointLimit Cone(Vector3 twistAxis, float maxSwingDegrees, float minTwistDegrees, float maxTwistDegrees)
        => new()
        {
            Kind = JointLimitKind.ConeTwist,
            TwistAxis = twistAxis,
            MaxSwingDegrees = maxSwingDegrees,
            MinTwistDegrees = minTwistDegrees,
            MaxTwistDegrees = maxTwistDegrees,
        };

    /// <summary>Creates a hinge-plus-twist limit for flexion joints (knees, elbows, toes).</summary>
    public static JointLimit Hinge(
        Vector3 twistAxis,
        Vector3 hingeAxis,
        float minHingeDegrees,
        float maxHingeDegrees,
        float maxOffAxisDegrees,
        float minTwistDegrees,
        float maxTwistDegrees)
        => new()
        {
            Kind = JointLimitKind.HingeTwist,
            TwistAxis = twistAxis,
            HingeAxis = hingeAxis,
            MinHingeDegrees = minHingeDegrees,
            MaxHingeDegrees = maxHingeDegrees,
            MaxOffAxisDegrees = maxOffAxisDegrees,
            MinTwistDegrees = minTwistDegrees,
            MaxTwistDegrees = maxTwistDegrees,
        };

    internal void Validate()
    {
        if (!IsFinite(TwistAxis) || TwistAxis.LengthSquared() < 1e-12f)
        {
            throw new ArgumentOutOfRangeException(nameof(TwistAxis), TwistAxis, "TwistAxis must be finite and non-zero.");
        }

        if (!float.IsFinite(MinTwistDegrees) || !float.IsFinite(MaxTwistDegrees)
            || MinTwistDegrees < -180f || MaxTwistDegrees > 180f || MinTwistDegrees > MaxTwistDegrees)
        {
            throw new ArgumentOutOfRangeException(nameof(MinTwistDegrees), "Twist bounds must lie in [-180, 180] with MinTwistDegrees <= MaxTwistDegrees.");
        }

        if (Kind == JointLimitKind.ConeTwist)
        {
            if (!float.IsFinite(MaxSwingDegrees) || MaxSwingDegrees < 0f || MaxSwingDegrees > 180f)
            {
                throw new ArgumentOutOfRangeException(nameof(MaxSwingDegrees), MaxSwingDegrees, "MaxSwingDegrees must lie in [0, 180].");
            }
        }
        else if (Kind == JointLimitKind.HingeTwist)
        {
            if (!IsFinite(HingeAxis) || HingeAxis.LengthSquared() < 1e-12f)
            {
                throw new ArgumentOutOfRangeException(nameof(HingeAxis), HingeAxis, "HingeAxis must be finite and non-zero.");
            }

            var t = Vector3.Normalize(TwistAxis);
            var hPerp = HingeAxis - t * Vector3.Dot(HingeAxis, t);
            if (hPerp.LengthSquared() < 1e-6f)
            {
                throw new ArgumentException("HingeAxis must not be collinear with TwistAxis.", nameof(HingeAxis));
            }

            if (!float.IsFinite(MinHingeDegrees) || !float.IsFinite(MaxHingeDegrees)
                || MinHingeDegrees < -180f || MaxHingeDegrees > 180f || MinHingeDegrees > MaxHingeDegrees)
            {
                throw new ArgumentOutOfRangeException(nameof(MinHingeDegrees), "Hinge bounds must lie in [-180, 180] with MinHingeDegrees <= MaxHingeDegrees.");
            }

            if (!float.IsFinite(MaxOffAxisDegrees) || MaxOffAxisDegrees < 0f || MaxOffAxisDegrees > 90f)
            {
                throw new ArgumentOutOfRangeException(nameof(MaxOffAxisDegrees), MaxOffAxisDegrees, "MaxOffAxisDegrees must lie in [0, 90].");
            }
        }
        else
        {
            throw new ArgumentOutOfRangeException(nameof(Kind), Kind, "Unknown JointLimitKind.");
        }
    }

    private static bool IsFinite(Vector3 v)
        => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
}
