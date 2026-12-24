using System.Numerics;

namespace VrmSomaRetarget.Canonical;

/// <summary>
/// One joint of a canonical skeleton: its semantic, its parent, and its rest transform relative
/// to the parent's rest frame.
/// </summary>
/// <param name="Semantic">The canonical semantics of the joint.</param>
/// <param name="ParentIndex">Index of the parent joint, or -1 for the root (Hips).</param>
/// <param name="RestPosition">Rest translation local to the parent, metres.</param>
/// <param name="RestRotation">Rest rotation local to the parent, unit quaternion (x, y, z, w).</param>
public readonly record struct JointDefinition(
    HumanoidJoint Semantic,
    int ParentIndex,
    Vector3 RestPosition,
    Quaternion RestRotation);

/// <summary>
/// The immutable description of a canonical skeleton: joint semantics, parent indices and rest
/// transforms. It is a description of a rig, not the rig's runtime state (see <see cref="Pose"/>).
/// </summary>
/// <remarks>
/// Invariants, checked in the constructor: joints are ordered parents-before-children;
/// <c>Joints[RootIndex].Semantic</c> is <see cref="HumanoidJoint.Hips"/> with parent -1; every
/// other parent index is smaller than the joint's own index; semantics are unique.
/// </remarks>
public sealed class SkeletonDefinition
{
    public SkeletonDefinition(string name, IReadOnlyList<JointDefinition> joints, int rootIndex, float height)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(joints);
        if (joints.Count == 0)
        {
            throw new ArgumentException("A skeleton needs at least one joint.", nameof(joints));
        }

        if (rootIndex < 0 || rootIndex >= joints.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(rootIndex));
        }

        var seen = new HashSet<HumanoidJoint>();
        for (var i = 0; i < joints.Count; i++)
        {
            var joint = joints[i];
            if (!seen.Add(joint.Semantic))
            {
                throw new ArgumentException($"Duplicate joint semantic {joint.Semantic}.", nameof(joints));
            }

            if (i == rootIndex)
            {
                if (joint.ParentIndex != -1)
                {
                    throw new ArgumentException("The root joint must have parent index -1.", nameof(joints));
                }
            }
            else if (joint.ParentIndex < 0 || joint.ParentIndex >= i)
            {
                throw new ArgumentException(
                    $"Joint {joint.Semantic} at index {i} must reference a parent before itself.",
                    nameof(joints));
            }

            if (joint.RestRotation.LengthSquared() < 1e-6f)
            {
                throw new ArgumentException($"Joint {joint.Semantic} has a zero rest rotation.", nameof(joints));
            }
        }

        if (joints[rootIndex].Semantic != HumanoidJoint.Hips)
        {
            throw new ArgumentException("The root joint must carry the Hips semantic.", nameof(joints));
        }

        Name = name;
        Joints = joints;
        RootIndex = rootIndex;
        Height = height;
    }

    /// <summary>Informative name of the rig, e.g. <c>humanis-default</c> or <c>SOMA-30</c>.</summary>
    public string Name { get; }

    /// <summary>The joints, ordered parents-before-children.</summary>
    public IReadOnlyList<JointDefinition> Joints { get; }

    /// <summary>Index of the root joint (Hips).</summary>
    public int RootIndex { get; }

    /// <summary>Rest-pose height in metres (informative).</summary>
    public float Height { get; }
}
