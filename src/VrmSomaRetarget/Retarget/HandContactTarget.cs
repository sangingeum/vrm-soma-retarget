using System.Numerics;
using VrmSomaRetarget.Canonical;

namespace VrmSomaRetarget.Retarget;

/// <summary>
/// A hand contact target in the canonical retarget frame (right-handed, <c>+Y</c> up, <c>+Z</c>
/// forward, metres) used by <see cref="HandContactSolver"/> to place <see cref="HumanoidJoint.LeftHand"/>
/// or <see cref="HumanoidJoint.RightHand"/> on a surface, prop, armrest, or two-handed hold while
/// maintaining a natural elbow direction.
/// </summary>
public sealed class HandContactTarget
{
    /// <summary>Which hand to solve: <see cref="HumanoidJoint.LeftHand"/> or <see cref="HumanoidJoint.RightHand"/>.</summary>
    public HumanoidJoint Hand { get; init; } = HumanoidJoint.LeftHand;

    /// <summary>Desired model-space position of the hand/wrist joint, in metres.</summary>
    public Vector3 Position { get; init; }

    /// <summary>
    /// Optional desired model-space world orientation of the hand. When <c>null</c>, the solver
    /// aligns the palm against <see cref="SurfaceNormal"/> (if provided) or preserves the FK hand
    /// world orientation.
    /// </summary>
    public Quaternion? Rotation { get; init; }

    /// <summary>
    /// Optional outward contact surface normal in model space (for example <c>(0, 1, 0)</c> for a
    /// horizontal table top). Ignored when <see cref="Rotation"/> is explicitly specified; when
    /// <see cref="Rotation"/> is <c>null</c>, rotates the FK hand minimally so its palm faces
    /// opposite to <see cref="SurfaceNormal"/>.
    /// </summary>
    public Vector3? SurfaceNormal { get; init; }

    /// <summary>
    /// Optional model-space elbow pole direction hint (points in the direction the elbow should
    /// bend away from the shoulder-to-hand line). When <c>null</c>, preserves the FK elbow bend
    /// plane and falls back to an anatomically natural outward-down-back pole if the FK arm is
    /// near-straight.
    /// </summary>
    public Vector3? ElbowPoleHint { get; init; }

    /// <summary>Blend weight in <c>[0, 1]</c> (<c>1</c> = full contact, <c>0</c> = pure FK). Defaults to <c>1</c>.</summary>
    public float Weight { get; init; } = 1f;

    /// <summary>
    /// Optional inclusive start frame index when used inside <see cref="HandContactOptions.Targets"/>
    /// over a clip (<c>null</c> means frame 0).
    /// </summary>
    public int? StartFrame { get; init; }

    /// <summary>
    /// Optional inclusive end frame index when used inside <see cref="HandContactOptions.Targets"/>
    /// over a clip (<c>null</c> means the last frame of the clip).
    /// </summary>
    public int? EndFrame { get; init; }

    internal void Validate()
    {
        if (Hand != HumanoidJoint.LeftHand && Hand != HumanoidJoint.RightHand)
        {
            throw new ArgumentException(
                $"HandContactTarget.Hand must be LeftHand or RightHand, not {Hand}.",
                nameof(Hand));
        }

        if (!IsFinite(Position))
        {
            throw new ArgumentOutOfRangeException(nameof(Position), Position, "Hand contact target position must be finite.");
        }

        if (Rotation is { } rot)
        {
            if (!float.IsFinite(rot.X) || !float.IsFinite(rot.Y) || !float.IsFinite(rot.Z) || !float.IsFinite(rot.W)
                || rot.LengthSquared() < 1e-12f)
            {
                throw new ArgumentOutOfRangeException(nameof(Rotation), rot, "Hand contact target rotation must be finite and non-zero.");
            }
        }

        if (SurfaceNormal is { } normal)
        {
            if (!IsFinite(normal) || normal.LengthSquared() < 1e-12f)
            {
                throw new ArgumentOutOfRangeException(nameof(SurfaceNormal), normal, "Hand contact surface normal must be finite and non-zero.");
            }
        }

        if (ElbowPoleHint is { } pole)
        {
            if (!IsFinite(pole) || pole.LengthSquared() < 1e-12f)
            {
                throw new ArgumentOutOfRangeException(nameof(ElbowPoleHint), pole, "Elbow pole hint must be finite and non-zero.");
            }
        }

        if (!float.IsFinite(Weight) || Weight < 0f || Weight > 1f)
        {
            throw new ArgumentOutOfRangeException(nameof(Weight), Weight, "Hand contact weight must lie in [0, 1].");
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

    private static bool IsFinite(Vector3 v)
        => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
}
