using System.Numerics;

namespace VrmSomaRetarget.Soma;

/// <summary>
/// A SOMA 77-joint pose (<c>somaskel77</c>): model-space joint positions, T-pose-relative local
/// rotations and T-pose-relative global rotations on the 77-joint skeleton tree (26 body joints,
/// 38 finger joints, 10 finger end markers, <c>HeadEnd</c>, <c>LeftToeEnd</c> and
/// <c>RightToeEnd</c>), in Kimodo's <c>somaskel77</c> bone order.
/// </summary>
public sealed class Soma77Pose
{
    /// <summary>Number of joints in the SOMA 77-joint layout.</summary>
    public const int JointCount = 77;

    public Soma77Pose(Vector3[] positions, Quaternion[] localRotations, Quaternion[] globalRotations)
    {
        Guard.NotNull(positions);
        Guard.NotNull(localRotations);
        Guard.NotNull(globalRotations);
        if (positions.Length != JointCount)
        {
            throw new ArgumentException($"Expected {JointCount} joint positions, got {positions.Length}.", nameof(positions));
        }

        if (localRotations.Length != JointCount)
        {
            throw new ArgumentException($"Expected {JointCount} local rotations, got {localRotations.Length}.", nameof(localRotations));
        }

        if (globalRotations.Length != JointCount)
        {
            throw new ArgumentException($"Expected {JointCount} global rotations, got {globalRotations.Length}.", nameof(globalRotations));
        }

        Positions = positions;
        LocalRotations = localRotations;
        GlobalRotations = globalRotations;
    }

    /// <summary>Joint positions in SOMA model space, metres, from 77-tree forward kinematics.</summary>
    public Vector3[] Positions { get; }

    /// <summary>
    /// T-pose-relative local rotations on the 77-joint tree (<c>local_rot_mats</c> in Kimodo;
    /// rest = identity).
    /// </summary>
    public Quaternion[] LocalRotations { get; }

    /// <summary>
    /// T-pose-relative global orientation deltas on the 77-joint tree (<c>global_rot_mats</c> in
    /// Kimodo; rest = identity).
    /// </summary>
    public Quaternion[] GlobalRotations { get; }

    /// <summary>Returns a deep copy of the pose.</summary>
    public Soma77Pose Clone()
        => new(
            (Vector3[])Positions.Clone(),
            (Quaternion[])LocalRotations.Clone(),
            (Quaternion[])GlobalRotations.Clone());
}
