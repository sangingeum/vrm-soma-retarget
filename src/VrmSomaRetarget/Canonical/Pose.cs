using System.Numerics;

namespace VrmSomaRetarget.Canonical;

/// <summary>
/// The per-frame data of a skeleton: a local rotation per joint, the root translation and
/// optionally the joint positions.
/// </summary>
/// <remarks>
/// <see cref="LocalRotations"/> are relative to the parent's posed frame (the root's entry is the
/// root's model-space orientation, <c>W_m(root)</c>). <see cref="RootTranslation"/> and
/// <see cref="JointPositions"/> are in model space, metres.
/// </remarks>
public sealed class Pose
{
    public Pose(Quaternion[] localRotations, Vector3 rootTranslation, Vector3[]? jointPositions = null)
    {
        Guard.NotNull(localRotations);
        LocalRotations = localRotations;
        RootTranslation = rootTranslation;
        JointPositions = jointPositions;
    }

    /// <summary>Local rotation per joint, relative to the parent's posed frame (unit quaternions).</summary>
    public Quaternion[] LocalRotations { get; }

    /// <summary>Root position in model space, metres (the hips position, <c>P(hips)</c>).</summary>
    public Vector3 RootTranslation { get; }

    /// <summary>Optional joint positions in model space, metres; null when not computed.</summary>
    public Vector3[]? JointPositions { get; }

    /// <summary>Number of joints in the pose.</summary>
    public int JointCount => LocalRotations.Length;

    /// <summary>
    /// Returns a copy with the given joint positions attached. The returned pose owns its own
    /// arrays: editing them, or editing <paramref name="jointPositions"/> afterwards, does not
    /// change this pose or the array the caller passed in.
    /// </summary>
    public Pose WithJointPositions(Vector3[]? jointPositions)
        => new((Quaternion[])LocalRotations.Clone(), RootTranslation, (Vector3[]?)jointPositions?.Clone());

    /// <summary>Returns a deep copy of the pose.</summary>
    public Pose Clone()
        => new((Quaternion[])LocalRotations.Clone(), RootTranslation, (Vector3[]?)JointPositions?.Clone());
}
