using System.Numerics;

namespace VrmSomaRetarget.Canonical;

/// <summary>
/// A canonical skeleton: a <see cref="SkeletonDefinition"/> plus the forward-kinematics helpers
/// that turn a <see cref="Pose"/> into world joint transforms and joint positions.
/// </summary>
/// <remarks>
/// Nothing in this type knows about VRM or SOMA. Rest world orientations <c>O</c> and rest world
/// positions <c>P_rest</c> are precomputed once in the constructor (equations E15 of the
/// mathematics document); a pose is evaluated by E16-E18.
/// </remarks>
public sealed class Skeleton
{
    private readonly int[] _parent;
    private readonly Dictionary<HumanoidJoint, int> _index;
    private readonly Quaternion[] _restLocalRotations;
    private readonly Vector3[] _localPositions;
    private readonly Quaternion[] _restWorldRotations;
    private readonly Vector3[] _restPositions;

    public Skeleton(SkeletonDefinition definition)
    {
        Guard.NotNull(definition);
        Definition = definition;
        Count = definition.Joints.Count;
        RootIndex = definition.RootIndex;
        _parent = new int[Count];
        _index = new Dictionary<HumanoidJoint, int>(Count);
        _restLocalRotations = new Quaternion[Count];
        _localPositions = new Vector3[Count];
        _restWorldRotations = new Quaternion[Count];
        _restPositions = new Vector3[Count];

        for (var i = 0; i < Count; i++)
        {
            var joint = definition.Joints[i];
            _parent[i] = joint.ParentIndex;
            _index[joint.Semantic] = i;
            _restLocalRotations[i] = QuaternionMath.Normalize(joint.RestRotation);
            _localPositions[i] = joint.RestPosition;
        }

        // Rest forward kinematics, equation E15: O(b) = O(p) L(b), P_rest(b) = P_rest(p) + O(p) t(b).
        for (var i = 0; i < Count; i++)
        {
            var p = _parent[i];
            if (p < 0)
            {
                _restWorldRotations[i] = _restLocalRotations[i];
                _restPositions[i] = _localPositions[i];
            }
            else
            {
                _restWorldRotations[i] = QuaternionMath.Multiply(_restWorldRotations[p], _restLocalRotations[i]);
                _restPositions[i] = _restPositions[p] + QuaternionMath.Rotate(_localPositions[i], _restWorldRotations[p]);
            }
        }
    }

    /// <summary>The immutable definition this skeleton was built from.</summary>
    public SkeletonDefinition Definition { get; }

    /// <summary>Number of joints.</summary>
    public int Count { get; }

    /// <summary>Index of the root joint (Hips).</summary>
    public int RootIndex { get; }

    /// <summary>Rest world orientation <c>O</c> of every joint, in model space.</summary>
    public IReadOnlyList<Quaternion> RestWorldRotations => _restWorldRotations;

    /// <summary>Rest world position <c>P_rest</c> of every joint, in model space, metres.</summary>
    public IReadOnlyList<Vector3> RestPositions => _restPositions;

    /// <summary>Rest height of the hips above the ground plane, metres (the root's rest Y).</summary>
    public float HipHeight => _restPositions[RootIndex].Y;

    /// <summary>Whether the skeleton has a joint with the given semantics.</summary>
    public bool Has(HumanoidJoint joint) => _index.ContainsKey(joint);

    /// <summary>The index of a joint by semantics, or -1 when the skeleton has no such joint.</summary>
    public int IndexOf(HumanoidJoint joint) => _index.TryGetValue(joint, out var i) ? i : -1;

    /// <summary>The semantic of a joint by index.</summary>
    public HumanoidJoint SemanticOf(int joint) => Definition.Joints[joint].Semantic;

    /// <summary>The parent index of a joint, or -1 for the root.</summary>
    public int ParentOf(int joint) => _parent[joint];

    /// <summary>The index of a joint's parent by semantic, or -1 for the root or an absent parent.</summary>
    public int ParentOf(HumanoidJoint joint)
    {
        var i = IndexOf(joint);
        return i < 0 ? -1 : _parent[i];
    }

    /// <summary>Rest translation of a joint local to its parent's rest frame, metres.</summary>
    public Vector3 RestLocalPosition(int joint) => _localPositions[joint];

    /// <summary>Rest rotation of a joint local to its parent's rest frame.</summary>
    public Quaternion RestLocalRotation(int joint) => _restLocalRotations[joint];

    /// <summary>Rest world orientation of a joint.</summary>
    public Quaternion RestWorldRotation(int joint) => _restWorldRotations[joint];

    /// <summary>Rest world position of a joint, metres.</summary>
    public Vector3 RestPosition(int joint) => _restPositions[joint];

    /// <summary>The ancestor chain of a joint, nearest ancestor first, excluding the joint itself.</summary>
    public IReadOnlyList<int> AncestorsOf(int joint)
    {
        var ancestors = new List<int>();
        var p = _parent[joint];
        while (p >= 0)
        {
            ancestors.Add(p);
            p = _parent[p];
        }

        return ancestors;
    }

    /// <summary>Rest distance in metres between a parent joint and a child joint.</summary>
    public float BoneLength(int parent, int child) => Vector3.Distance(_restPositions[parent], _restPositions[child]);

    /// <summary>Rest distance in metres between a joint and its parent (0 for the root).</summary>
    public float BoneLength(int joint)
    {
        var p = _parent[joint];
        return p < 0 ? 0f : BoneLength(p, joint);
    }

    /// <summary>
    /// The ratio of this rig's parent-to-joint rest bone length to the same joint's rest bone
    /// length on <paramref name="other"/> (target length / other length). Exposed for per-limb
    /// proportion compensation; the v0.1 retarget core uses only the hip-height ratio.
    /// </summary>
    public float LimbLengthRatio(Skeleton other, int joint)
    {
        Guard.NotNull(other);
        var otherLength = other.BoneLength(joint);
        return otherLength <= 0f ? 0f : BoneLength(joint) / otherLength;
    }

    /// <summary>Limb length ratio by joint semantics.</summary>
    public float LimbLengthRatio(Skeleton other, HumanoidJoint joint)
    {
        Guard.NotNull(other);
        var index = IndexOf(joint);
        var otherIndex = other.IndexOf(joint);
        if (index < 0 || otherIndex < 0)
        {
            return 0f;
        }

        var otherLength = other.BoneLength(otherIndex);
        return otherLength <= 0f ? 0f : BoneLength(index) / otherLength;
    }

    internal ReadOnlySpan<Quaternion> RestWorldRotationsSpan => _restWorldRotations;
    internal ReadOnlySpan<Vector3> LocalPositionsSpan => _localPositions;
    internal ReadOnlySpan<int> ParentIndicesSpan => _parent;

    // ---- Forward kinematics -------------------------------------------------------------

    /// <summary>
    /// Evaluates the pose: world orientations <c>W_m</c> (E16) and joint positions <c>P</c>
    /// (E17) in model space.
    /// </summary>
    public Quaternion[] ForwardKinematics(Pose pose, out Vector3[] positions)
    {
        Guard.NotNull(pose);
        if (pose.LocalRotations.Length != Count)
        {
            throw new ArgumentException(
                $"Pose has {pose.LocalRotations.Length} rotations but the skeleton has {Count} joints.",
                nameof(pose));
        }

        var world = new Quaternion[Count];
        positions = new Vector3[Count];
        ForwardKinematicsInto(pose.LocalRotations, pose.RootTranslation, world, positions);
        return world;
    }

    internal void ForwardKinematicsInto(
        ReadOnlySpan<Quaternion> localRotations,
        Vector3 rootTranslation,
        Span<Quaternion> worldRotations,
        Span<Vector3> positions)
    {
        var parents = _parent;
        var localPos = _localPositions;
        for (var i = 0; i < parents.Length; i++)
        {
            var p = parents[i];
            if (p < 0)
            {
                worldRotations[i] = QuaternionMath.Normalize(localRotations[i]);
                positions[i] = rootTranslation;
            }
            else
            {
                var pw = worldRotations[p];
                worldRotations[i] = QuaternionMath.Multiply(pw, localRotations[i]);
                positions[i] = positions[p] + Vector3.Transform(localPos[i], pw);
            }
        }
    }

    internal void WorldRotationsInto(ReadOnlySpan<Quaternion> localRotations, Span<Quaternion> worldRotations)
    {
        var parents = _parent;
        for (var i = 0; i < parents.Length; i++)
        {
            var p = parents[i];
            worldRotations[i] = p < 0
                ? QuaternionMath.Normalize(localRotations[i])
                : QuaternionMath.Multiply(worldRotations[p], localRotations[i]);
        }
    }

    internal void PositionsFromWorldRotations(
        ReadOnlySpan<Quaternion> worldRotations,
        Vector3 rootTranslation,
        Span<Vector3> positions)
    {
        var parents = _parent;
        var localPos = _localPositions;
        for (var i = 0; i < parents.Length; i++)
        {
            var p = parents[i];
            positions[i] = p < 0
                ? rootTranslation
                : positions[p] + Vector3.Transform(localPos[i], worldRotations[p]);
        }
    }

    /// <summary>World orientations <c>W_m</c> of every joint for a pose (E16).</summary>
    public Quaternion[] WorldRotations(Pose pose)
    {
        Guard.NotNull(pose);
        if (pose.LocalRotations.Length != Count)
        {
            throw new ArgumentException(
                $"Pose has {pose.LocalRotations.Length} rotations but the skeleton has {Count} joints.",
                nameof(pose));
        }

        var world = new Quaternion[Count];
        WorldRotationsInto(pose.LocalRotations, world);
        return world;
    }

    /// <summary>Joint positions in model space, metres, for a pose (E17).</summary>
    public Vector3[] JointPositions(Pose pose)
    {
        ForwardKinematics(pose, out var positions);
        return positions;
    }

    /// <summary>World transforms (rotation + translation, no scale) of every joint for a pose.</summary>
    public Matrix4x4[] WorldTransforms(Pose pose)
    {
        var world = ForwardKinematics(pose, out var positions);
        var transforms = new Matrix4x4[Count];
        for (var i = 0; i < Count; i++)
        {
            transforms[i] = Matrix4x4.CreateFromQuaternion(world[i]);
            transforms[i].M41 = positions[i].X;
            transforms[i].M42 = positions[i].Y;
            transforms[i].M43 = positions[i].Z;
            transforms[i].M44 = 1f;
        }

        return transforms;
    }

    /// <summary>World-space orientation deltas <c>Delta(b) = W_m(b) O(b)^T</c> of every joint (E18).</summary>
    public Quaternion[] WorldDeltas(Pose pose)
    {
        Guard.NotNull(pose);
        if (pose.LocalRotations.Length != Count)
        {
            throw new ArgumentException(
                $"Pose has {pose.LocalRotations.Length} rotations but the skeleton has {Count} joints.",
                nameof(pose));
        }

        Span<Quaternion> world = Count <= 128 ? stackalloc Quaternion[Count] : new Quaternion[Count];
        WorldRotationsInto(pose.LocalRotations, world);
        var deltas = new Quaternion[Count];
        for (var i = 0; i < Count; i++)
        {
            deltas[i] = QuaternionMath.Delta(world[i], _restWorldRotations[i]);
        }

        return deltas;
    }

    /// <summary>
    /// The local rotations of a pose from its world orientations: <c>A(b) = W_m(p)^T W_m(b)</c>
    /// (root: <c>A(root) = W_m(root)</c>, equation E25).
    /// </summary>
    public Pose LocalFromWorld(Quaternion[] worldRotations, Vector3 rootTranslation)
    {
        Guard.NotNull(worldRotations);
        if (worldRotations.Length != Count)
        {
            throw new ArgumentException(
                $"Expected {Count} world rotations, got {worldRotations.Length}.",
                nameof(worldRotations));
        }

        var local = new Quaternion[Count];
        var parents = _parent;
        for (var i = 0; i < parents.Length; i++)
        {
            var p = parents[i];
            local[i] = p < 0
                ? QuaternionMath.Normalize(worldRotations[i])
                : QuaternionMath.Multiply(QuaternionMath.Conjugate(worldRotations[p]), worldRotations[i]);
        }

        return new Pose(local, rootTranslation);
    }

    /// <summary>The rest pose: rest local rotations and the rest root position.</summary>
    public Pose RestPose() => new((Quaternion[])_restLocalRotations.Clone(), _restPositions[RootIndex]);

    /// <summary>
    /// Builds a pose from rest-normalized local rotations <c>N</c> (equation E8): each joint's
    /// rotation relative to its own rest orientation is <paramref name="normalizedRotations"/>,
    /// and the local rotation is <c>A(b) = O(p)^T N(b) O(b)</c>. Joints absent from the map are
    /// held at rest (<c>N = I</c>). A convenient way to author a test pose without touching
    /// each rig's rest orientations.
    /// </summary>
    public Pose PoseFromNormalizedRotations(
        IReadOnlyDictionary<HumanoidJoint, Quaternion> normalizedRotations,
        Vector3? rootTranslation = null)
    {
        Guard.NotNull(normalizedRotations);
        var deltas = new Quaternion[Count];
        var world = new Quaternion[Count];
        var local = new Quaternion[Count];
        for (var i = 0; i < Count; i++)
        {
            var p = _parent[i];
            var n = normalizedRotations.TryGetValue(SemanticOf(i), out var q) ? QuaternionMath.Normalize(q) : Quaternion.Identity;
            deltas[i] = p < 0 ? n : QuaternionMath.Multiply(deltas[p], n);
            world[i] = QuaternionMath.Multiply(deltas[i], _restWorldRotations[i]);
            local[i] = p < 0
                ? world[i]
                : QuaternionMath.Multiply(QuaternionMath.Conjugate(world[p]), world[i]);
        }

        return new Pose(local, rootTranslation ?? _restPositions[RootIndex]);
    }
}
