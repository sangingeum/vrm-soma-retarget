using System.Globalization;

namespace VrmSomaRetarget.Tests;

/// <summary>
/// The Kimodo standard T-pose BVH (<c>fixtures/producers/kimodo-somaskel77-standard-tpose.bvh</c>,
/// Kimodo <c>kimodo/assets/skeletons/somaskel77/somaskel77_standard_tpose.bvh</c>, Apache-2.0,
/// commit <c>e1c219c</c>): its 77 joint names, parents and rest world positions parsed from the
/// file. The file's leading <c>Root</c> node is dropped; <c>Hips</c> is joint 0, its offset
/// (0, 100, 0) cm from <c>Root</c> making the rest hips height 1.0 m.
/// </summary>
internal sealed class KimodoTposeBvh
{
    private KimodoTposeBvh(IReadOnlyList<string> jointNames, IReadOnlyList<int> parentIndices, IReadOnlyList<Vector3> restPositions)
    {
        JointNames = jointNames;
        ParentIndices = parentIndices;
        RestPositions = restPositions;
    }

    /// <summary>The 77 joint names in file order (without <c>Root</c>).</summary>
    public IReadOnlyList<string> JointNames { get; }

    /// <summary>Parent index of every joint in <see cref="JointNames"/> (-1 for Hips).</summary>
    public IReadOnlyList<int> ParentIndices { get; }

    /// <summary>Rest world position of every joint, metres (offsets are cm in the file).</summary>
    public IReadOnlyList<Vector3> RestPositions { get; }

    public static KimodoTposeBvh Load(string path)
    {
        var allNames = new List<string>();
        var allParents = new List<int>();
        var allOffsets = new List<Vector3>();
        var stack = new Stack<int>();
        var current = -1;
        foreach (var raw in File.ReadAllLines(path))
        {
            var line = raw.Trim();
            if (line.StartsWith("ROOT ", StringComparison.Ordinal) || line.StartsWith("JOINT ", StringComparison.Ordinal))
            {
                var name = line.Split(' ', StringSplitOptions.RemoveEmptyEntries)[1];
                allNames.Add(name);
                allParents.Add(stack.Count == 0 ? -1 : stack.Peek());
                allOffsets.Add(Vector3.Zero);
                current = allNames.Count - 1;
            }
            else if (line.StartsWith("OFFSET ", StringComparison.Ordinal))
            {
                var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                var x = float.Parse(parts[1], CultureInfo.InvariantCulture) / 100f;
                var y = float.Parse(parts[2], CultureInfo.InvariantCulture) / 100f;
                var z = float.Parse(parts[3], CultureInfo.InvariantCulture) / 100f;
                if (current >= 0)
                {
                    allOffsets[current] = new Vector3(x, y, z);
                }
            }
            else if (line == "{")
            {
                // A joint's OFFSET follows its opening brace and belongs to that joint.
                stack.Push(current);
            }
            else if (line == "}")
            {
                stack.Pop();
                current = stack.Count == 0 ? -1 : stack.Peek();
            }
            else if (line == "End Site")
            {
                current = -1;
            }
        }

        var world = new Vector3[allNames.Count];
        for (var i = 0; i < world.Length; i++)
        {
            world[i] = (allParents[i] >= 0 ? world[allParents[i]] : Vector3.Zero) + allOffsets[i];
        }

        // Drop the leading Root node (no channels of interest, offset 0): joints are 1..n.
        var names = new List<string>();
        var parents = new List<int>();
        var positions = new List<Vector3>();
        for (var i = 1; i < allNames.Count; i++)
        {
            names.Add(allNames[i]);
            parents.Add(allParents[i] - 1);
            positions.Add(world[i]);
        }

        return new KimodoTposeBvh(names, parents, positions);
    }
}
