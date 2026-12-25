using System.Numerics;
using VrmSomaRetarget.Canonical;

namespace VrmSomaRetarget.Soma;

/// <summary>
/// The placement alignment MotionBricks applies to a SOMA sequence before encoding (MATH
/// sections 3.3 and 9.2): the ground position of the last context pose is removed, its heading
/// is turned to the configured ground direction (default +X) and the root height is kept.
/// </summary>
/// <remarks>
/// <para>
/// The model expects its input in a canonical frame — the last context pose at the origin,
/// facing +X. <see cref="FromPose"/> reads that pose's ground position, hips height and heading
/// (E3, from the leg positions) and computes the rotation about +Y, <c>desired − heading</c>,
/// that turns it to face <see cref="DesiredHeading"/>. <see cref="Apply"/> maps any pose of the
/// sequence into that frame: every world orientation is multiplied on the left by the rotation,
/// and every position is rotated about the vertical axis through the removed ground position
/// (<c>P' = R (P − g)</c>, root height unchanged). <see cref="Undo"/> is its inverse and
/// restores the placement of a predicted frame. Local rotations of non-root bones are the same
/// before and after <see cref="Apply"/>: a common rotation cancels in parent-to-child space.
/// </para>
/// <para>
/// <see cref="SomaAdapter.EncodeFrame(Pose, SomaAlignment, Pose?)"/> applies the alignment and
/// encodes; the frames of the MotionBricks <c>pred_global_motions</c> output are in the aligned
/// frame and are mapped back with <see cref="Undo"/>. All poses are on the default SOMA
/// skeleton, the skeleton <see cref="SomaAdapter.EncodeFrame(Pose, Pose?)"/> uses.
/// </para>
/// </remarks>
public sealed class SomaAlignment
{
    /// <summary>The heading of a pose facing +X under E3, radians (π/2); the default desired heading.</summary>
    public const float FacingPositiveX = MathF.PI / 2f;

    private SomaAlignment(Vector3 groundPosition, float rootHeight, float heading, float desiredHeading, float angle)
    {
        GroundPosition = groundPosition;
        RootHeight = rootHeight;
        Heading = heading;
        DesiredHeading = desiredHeading;
        Angle = angle;
        Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, angle);
    }

    /// <summary>
    /// The alignment whose reference pose is <paramref name="referencePose"/> — the last context
    /// pose of the sequence: its ground position is removed, its heading is turned to
    /// <paramref name="desiredHeading"/> (default <see cref="FacingPositiveX"/>), and its root
    /// height is kept.
    /// </summary>
    public static SomaAlignment FromPose(Pose referencePose, float desiredHeading = FacingPositiveX)
    {
        Guard.NotNull(referencePose);
        var skeleton = SomaAdapter.Skeleton;
        skeleton.ForwardKinematics(referencePose, out var positions);
        var root = positions[skeleton.RootIndex];
        var heading = SomaAdapter.HeadingFromLegs(
            positions[skeleton.IndexOf(HumanoidJoint.LeftUpperLeg)],
            positions[skeleton.IndexOf(HumanoidJoint.RightUpperLeg)]);
        var angle = WrapRadians(desiredHeading - heading);
        return new SomaAlignment(new Vector3(root.X, 0f, root.Z), root.Y, heading, desiredHeading, angle);
    }

    /// <summary>The removed ground position of the reference pose, <c>(x, 0, z)</c> in model space, metres.</summary>
    public Vector3 GroundPosition { get; }

    /// <summary>The root height of the reference pose, metres (kept by the alignment).</summary>
    public float RootHeight { get; }

    /// <summary>The heading of the reference pose, radians (E3).</summary>
    public float Heading { get; }

    /// <summary>The heading the aligned reference pose faces, radians.</summary>
    public float DesiredHeading { get; }

    /// <summary>The rotation about +Y that <see cref="Apply"/> multiplies onto the world orientations, radians.</summary>
    public float Angle { get; }

    /// <summary>The rotation about +Y that <see cref="Apply"/> multiplies onto the world orientations.</summary>
    public Quaternion Rotation { get; }

    /// <summary>
    /// Maps a pose of the sequence into the model's frame: <c>W' = R W</c> and
    /// <c>P' = R (P − g)</c> for every joint, with <c>R</c> the rotation about +Y by
    /// <see cref="Angle"/> and <c>g</c> the <see cref="GroundPosition"/>. The reference pose lands
    /// at the origin, at <see cref="RootHeight"/>, facing <see cref="DesiredHeading"/>.
    /// </summary>
    public Pose Apply(Pose pose)
    {
        Guard.NotNull(pose);
        var skeleton = SomaAdapter.Skeleton;
        var world = skeleton.ForwardKinematics(pose, out var positions);
        var rotated = new Quaternion[skeleton.Count];
        var moved = new Vector3[skeleton.Count];
        for (var i = 0; i < skeleton.Count; i++)
        {
            rotated[i] = QuaternionMath.Multiply(Rotation, world[i]);
            moved[i] = QuaternionMath.Rotate(positions[i] - GroundPosition, Rotation);
        }

        return skeleton.LocalFromWorld(rotated, moved[skeleton.RootIndex]);
    }

    /// <summary>
    /// The inverse of <see cref="Apply"/>: restores the placement of a pose in the aligned
    /// frame (for example a decoded model frame): <c>W = R⁻¹ W'</c> and <c>P = R⁻¹ P' + g</c>.
    /// </summary>
    public Pose Undo(Pose pose)
    {
        Guard.NotNull(pose);
        var skeleton = SomaAdapter.Skeleton;
        var world = skeleton.ForwardKinematics(pose, out var positions);
        var inverse = QuaternionMath.Conjugate(Rotation);
        var restored = new Quaternion[skeleton.Count];
        var moved = new Vector3[skeleton.Count];
        for (var i = 0; i < skeleton.Count; i++)
        {
            restored[i] = QuaternionMath.Multiply(inverse, world[i]);
            moved[i] = QuaternionMath.Rotate(positions[i], inverse) + GroundPosition;
        }

        return skeleton.LocalFromWorld(restored, moved[skeleton.RootIndex]);
    }

    private static float WrapRadians(float angle) => MathF.Atan2(MathF.Sin(angle), MathF.Cos(angle));
}
