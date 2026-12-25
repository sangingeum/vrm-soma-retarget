using VrmSomaRetarget.Soma;

namespace VrmSomaRetarget.Producers;

/// <summary>
/// The Kimodo SOMA skeleton layouts: the full 77-joint <c>somaskel77</c> bone order — the layout
/// of a Kimodo SOMA NPZ export — and the 30-joint SOMA subset of <see cref="SomaAdapter"/>
/// mapped into it by joint name.
/// </summary>
/// <remarks>
/// The 77 names and their order are Kimodo's <c>somaskel77</c> skeleton definition
/// (<c>kimodo/skeleton/definitions.py</c>, <c>SOMASkeleton77.bone_order_names_with_parents</c>,
/// Apache-2.0, commit <c>e1c219c</c>) and equal the joint order of Kimodo's standard T-pose
/// asset <c>kimodo/assets/skeletons/somaskel77/somaskel77_standard_tpose.bvh</c> without its
/// leading <c>Root</c> node; the test suite checks both. All 30 SOMA model joints are present;
/// where the 30-joint hierarchy attaches a hand end marker to the hand, the 77-joint hierarchy
/// puts finger joints between them, so the mapping is by name and not by index.
/// </remarks>
public static class KimodoSkeleton
{
    /// <summary>Number of joints in the Kimodo SOMA export skeleton.</summary>
    public const int Somaskel77JointCount = 77;

    /// <summary>Number of joints in the SOMA motion layout (the model order of <see cref="SomaAdapter"/>).</summary>
    public const int Soma30JointCount = SomaPose.JointCount;

    /// <summary>The 77 <c>somaskel77</c> joint names in bone order (Kimodo's NPZ layout).</summary>
    public static IReadOnlyList<string> Somaskel77JointNames { get; } = new[]
    {
        "Hips", "Spine1", "Spine2", "Chest", "Neck1", "Neck2", "Head", "HeadEnd", "Jaw", "LeftEye", "RightEye",
        "LeftShoulder", "LeftArm", "LeftForeArm", "LeftHand",
        "LeftHandThumb1", "LeftHandThumb2", "LeftHandThumb3", "LeftHandThumbEnd",
        "LeftHandIndex1", "LeftHandIndex2", "LeftHandIndex3", "LeftHandIndex4", "LeftHandIndexEnd",
        "LeftHandMiddle1", "LeftHandMiddle2", "LeftHandMiddle3", "LeftHandMiddle4", "LeftHandMiddleEnd",
        "LeftHandRing1", "LeftHandRing2", "LeftHandRing3", "LeftHandRing4", "LeftHandRingEnd",
        "LeftHandPinky1", "LeftHandPinky2", "LeftHandPinky3", "LeftHandPinky4", "LeftHandPinkyEnd",
        "RightShoulder", "RightArm", "RightForeArm", "RightHand",
        "RightHandThumb1", "RightHandThumb2", "RightHandThumb3", "RightHandThumbEnd",
        "RightHandIndex1", "RightHandIndex2", "RightHandIndex3", "RightHandIndex4", "RightHandIndexEnd",
        "RightHandMiddle1", "RightHandMiddle2", "RightHandMiddle3", "RightHandMiddle4", "RightHandMiddleEnd",
        "RightHandRing1", "RightHandRing2", "RightHandRing3", "RightHandRing4", "RightHandRingEnd",
        "RightHandPinky1", "RightHandPinky2", "RightHandPinky3", "RightHandPinky4", "RightHandPinkyEnd",
        "LeftLeg", "LeftShin", "LeftFoot", "LeftToeBase", "LeftToeEnd",
        "RightLeg", "RightShin", "RightFoot", "RightToeBase", "RightToeEnd",
    };

    /// <summary>
    /// Parent index of every joint in <see cref="Somaskel77JointNames"/> (-1 for Hips), from the
    /// same Kimodo skeleton definition. The 77-joint tree puts the finger joints between the hand
    /// and the two hand end markers and the toe ends after the toe bases.
    /// </summary>
    public static IReadOnlyList<int> Somaskel77ParentIndices { get; } = new[]
    {
        -1, 0, 1, 2, 3, 4, 5, 6, 6, 6,
        6, 3, 11, 12, 13, 14, 15, 16, 17, 14,
        19, 20, 21, 22, 14, 24, 25, 26, 27, 14,
        29, 30, 31, 32, 14, 34, 35, 36, 37, 3,
        39, 40, 41, 42, 43, 44, 45, 42, 47, 48,
        49, 50, 42, 52, 53, 54, 55, 42, 57, 58,
        59, 60, 42, 62, 63, 64, 65, 0, 67, 68,
        69, 70, 0, 72, 73, 74, 75,
    };

    /// <summary>
    /// For each SOMA model joint <c>j</c> (<see cref="SomaAdapter.JointNames"/> order) the index
    /// of the same-named joint in <see cref="Somaskel77JointNames"/>.
    /// </summary>
    public static IReadOnlyList<int> Somaskel30Indices { get; }

    /// <summary>SOMA model joints that the <c>somaskel77</c> layout does not contain (empty for the 30-joint subset).</summary>
    public static IReadOnlyList<string> MissingFromSomaskel77 { get; }

    static KimodoSkeleton()
    {
        var names = Somaskel77JointNames;
        var indices = new int[Soma30JointCount];
        var missing = new List<string>();
        for (var joint = 0; joint < Soma30JointCount; joint++)
        {
            var name = SomaAdapter.JointNames[joint];
            var index = -1;
            for (var candidate = 0; candidate < names.Count; candidate++)
            {
                if (string.Equals(names[candidate], name, StringComparison.Ordinal))
                {
                    index = candidate;
                    break;
                }
            }

            if (index < 0)
            {
                missing.Add(name);
            }

            indices[joint] = index;
        }

        Somaskel30Indices = indices;
        MissingFromSomaskel77 = missing;
    }
}
