using System.Numerics;

namespace VrmSomaRetarget.Soma;

/// <summary>
/// A SOMA 30-joint pose in the motion representation: model-space joint positions and
/// model-space global joint rotations, in SOMA model order.
/// </summary>
public sealed class SomaPose
{
    /// <summary>Number of joints in the SOMA motion layout.</summary>
    public const int JointCount = 30;

    public SomaPose(Vector3[] positions, Quaternion[] globalRotations)
    {
        ArgumentNullException.ThrowIfNull(positions);
        ArgumentNullException.ThrowIfNull(globalRotations);
        if (positions.Length != JointCount)
        {
            throw new ArgumentException($"Expected {JointCount} joint positions, got {positions.Length}.", nameof(positions));
        }

        if (globalRotations.Length != JointCount)
        {
            throw new ArgumentException($"Expected {JointCount} global rotations, got {globalRotations.Length}.", nameof(globalRotations));
        }

        Positions = positions;
        GlobalRotations = globalRotations;
    }

    /// <summary>Joint positions in SOMA model space, metres, in SOMA model order.</summary>
    public Vector3[] Positions { get; }

    /// <summary>Joint rotations in SOMA model space (the <c>W_m</c> of the SOMA skeleton), model order.</summary>
    public Quaternion[] GlobalRotations { get; }

    /// <summary>Returns a deep copy of the pose.</summary>
    public SomaPose Clone()
        => new((Vector3[])Positions.Clone(), (Quaternion[])GlobalRotations.Clone());
}
