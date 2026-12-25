using System.Numerics;
using System.Text.Json;
using VrmSomaRetarget.Canonical;

namespace VrmSomaRetarget.Vrm;

/// <summary>
/// The glTF node tree with TRS decomposed and world rest transforms computed (glTF 2.0 §3.5.3:
/// <c>M_local = T R S</c>, <c>M_world = M_local M_world(parent)</c>).
/// </summary>
internal sealed class GltfNodeGraph
{
    private GltfNodeGraph(
        string?[] names,
        int[] parent,
        int[][] children,
        Vector3[] localTranslation,
        Quaternion[] localRotation,
        Vector3[] localScale,
        bool[] hasMatrix,
        Vector3[] worldPosition,
        Quaternion[] worldRotation)
    {
        Names = names;
        Parent = parent;
        Children = children;
        LocalTranslation = localTranslation;
        LocalRotation = localRotation;
        LocalScale = localScale;
        HasMatrix = hasMatrix;
        WorldPosition = worldPosition;
        WorldRotation = worldRotation;
    }

    public int Count => Names.Length;
    public string?[] Names { get; }
    public int[] Parent { get; }
    public int[][] Children { get; }
    public Vector3[] LocalTranslation { get; }
    public Quaternion[] LocalRotation { get; }
    public Vector3[] LocalScale { get; }
    public bool[] HasMatrix { get; }
    public Vector3[] WorldPosition { get; }
    public Quaternion[] WorldRotation { get; }

    /// <summary>
    /// Reads the node list of a glTF document. An absent node list is an empty graph. Malformed
    /// entries are reported as named error diagnostics and never throw; self-links, multiple
    /// parents and cycles are detected before any world transform is computed.
    /// </summary>
    public static GltfNodeGraph Read(JsonElement root, List<Diagnostic> diagnostics)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            diagnostics.Add(Malformed("The glTF JSON root is not an object; the node graph is empty."));
            return Empty();
        }

        if (!root.TryGetProperty("nodes", out var nodesElement))
        {
            return Empty();
        }

        if (nodesElement.ValueKind != JsonValueKind.Array)
        {
            diagnostics.Add(Malformed("The glTF 'nodes' property is not an array; the node graph is empty."));
            return Empty();
        }

        var count = nodesElement.GetArrayLength();
        var names = new string?[count];
        var children = new int[count][];
        var translation = new Vector3[count];
        var rotation = new Quaternion[count];
        var scale = new Vector3[count];
        var hasMatrix = new bool[count];
        var parent = new int[count];
        Array.Fill(parent, -1);

        var index = 0;
        foreach (var node in nodesElement.EnumerateArray())
        {
            if (node.ValueKind != JsonValueKind.Object)
            {
                diagnostics.Add(Malformed($"glTF node {index} is not an object; it is treated as an identity node."));
                names[index] = null;
                translation[index] = Vector3.Zero;
                rotation[index] = Quaternion.Identity;
                scale[index] = Vector3.One;
                children[index] = Array.Empty<int>();
                index++;
                continue;
            }

            names[index] = node.TryGetProperty("name", out var nameElement) && nameElement.ValueKind == JsonValueKind.String
                ? nameElement.GetString()
                : null;

            translation[index] = ReadVector3(node, "translation", Vector3.Zero, index, diagnostics);
            rotation[index] = QuaternionMath.Normalize(ReadQuaternion(node, "rotation", Quaternion.Identity, index, diagnostics));
            scale[index] = ReadVector3(node, "scale", Vector3.One, index, diagnostics);

            if (node.TryGetProperty("matrix", out var matrixElement))
            {
                if (matrixElement.ValueKind != JsonValueKind.Array || matrixElement.GetArrayLength() != 16)
                {
                    diagnostics.Add(Malformed($"glTF node {index} has a 'matrix' that is not an array of 16 numbers; its TRS is used instead."));
                }
                else if (TryReadFloatArray(matrixElement, $"glTF node {index} matrix", diagnostics, out var m))
                {
                    // glTF stores the 4x4 matrix column-major for column vectors; System.Numerics is
                    // row-major for row vectors. The two conventions cancel, so the 16 values pass
                    // straight through in storage order.
                    var matrix = new Matrix4x4(
                        m[0], m[1], m[2], m[3],
                        m[4], m[5], m[6], m[7],
                        m[8], m[9], m[10], m[11],
                        m[12], m[13], m[14], m[15]);
                    if (Matrix4x4.Decompose(matrix, out var s, out var r, out var t))
                    {
                        translation[index] = t;
                        rotation[index] = QuaternionMath.Normalize(r);
                        scale[index] = s;
                    }
                    else
                    {
                        translation[index] = matrix.Translation;
                        rotation[index] = RotationFromMatrix(matrix);
                        scale[index] = Vector3.One;
                    }

                    hasMatrix[index] = true;
                }
            }

            children[index] = ReadChildren(node, index, count, diagnostics);
            index++;
        }

        // Parent links: reject self-links and multiple parents before any world transform runs.
        for (var i = 0; i < count; i++)
        {
            foreach (var child in children[i])
            {
                if (child == i)
                {
                    diagnostics.Add(Malformed($"glTF node {i} lists itself as its own child; the link is ignored."));
                    continue;
                }

                if (parent[child] == i)
                {
                    continue;
                }

                if (parent[child] != -1)
                {
                    diagnostics.Add(Malformed(
                        $"glTF node {child} has more than one parent (nodes {parent[child]} and {i}); the link from node {i} is ignored."));
                    continue;
                }

                parent[child] = i;
            }
        }

        // Break any remaining cycle in the parent pointers (a chain of length > 1).
        var state = new byte[count];
        var path = new List<int>();
        for (var start = 0; start < count; start++)
        {
            if (state[start] != 0)
            {
                continue;
            }

            path.Clear();
            var current = start;
            while (current >= 0 && state[current] == 0)
            {
                state[current] = 1;
                path.Add(current);
                current = parent[current];
            }

            if (current >= 0 && state[current] == 1)
            {
                diagnostics.Add(Malformed(
                    $"glTF node children form a cycle through node {current}; the closing parent link is ignored."));
                parent[path[^1]] = -1;
            }

            foreach (var visited in path)
            {
                state[visited] = 2;
            }
        }

        // World transforms are computed with an explicit parent chain, never by recursion, so a
        // deep or cyclic node list cannot overflow the stack.
        var worldPosition = new Vector3[count];
        var worldRotation = new Quaternion[count];
        var worldMatrices = new Matrix4x4[count];
        var computed = new bool[count];
        var chain = new List<int>();
        for (var i = 0; i < count; i++)
        {
            if (computed[i])
            {
                continue;
            }

            chain.Clear();
            var current = i;
            while (current >= 0 && !computed[current])
            {
                chain.Add(current);
                current = parent[current];
            }

            for (var k = chain.Count - 1; k >= 0; k--)
            {
                var node = chain[k];
                var local = Matrix4x4.CreateScale(scale[node])
                    * Matrix4x4.CreateFromQuaternion(rotation[node])
                    * Matrix4x4.CreateTranslation(translation[node]);

                var p = parent[node];
                var world = p < 0 ? local : local * worldMatrices[p];
                worldMatrices[node] = world;
                if (Matrix4x4.Decompose(world, out _, out var r, out var t))
                {
                    worldRotation[node] = QuaternionMath.Normalize(r);
                    worldPosition[node] = t;
                }
                else
                {
                    worldRotation[node] = p < 0
                        ? rotation[node]
                        : QuaternionMath.Normalize(QuaternionMath.Multiply(worldRotation[p], rotation[node]));
                    worldPosition[node] = new Vector3(world.M41, world.M42, world.M43);
                }

                computed[node] = true;
            }
        }

        return new GltfNodeGraph(names, parent, children, translation, rotation, scale, hasMatrix, worldPosition, worldRotation);
    }

    private static GltfNodeGraph Empty()
        => new(
            Array.Empty<string?>(), Array.Empty<int>(), Array.Empty<int[]>(),
            Array.Empty<Vector3>(), Array.Empty<Quaternion>(), Array.Empty<Vector3>(), Array.Empty<bool>(),
            Array.Empty<Vector3>(), Array.Empty<Quaternion>());

    private static Diagnostic Malformed(string message)
        => new(DiagnosticCodes.MalformedGltf, DiagnosticSeverity.Error, message);

    private static Quaternion RotationFromMatrix(Matrix4x4 matrix)
    {
        var row0 = Vector3.Normalize(new Vector3(matrix.M11, matrix.M12, matrix.M13));
        var row1 = Vector3.Normalize(new Vector3(matrix.M21, matrix.M22, matrix.M23));
        var row2 = Vector3.Normalize(new Vector3(matrix.M31, matrix.M32, matrix.M33));
        var rotation = new Matrix4x4(
            row0.X, row0.Y, row0.Z, 0f,
            row1.X, row1.Y, row1.Z, 0f,
            row2.X, row2.Y, row2.Z, 0f,
            0f, 0f, 0f, 1f);
        return Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(rotation));
    }

    // ---- JSON helpers -------------------------------------------------------------------

    private static Vector3 ReadVector3(
        JsonElement element, string property, Vector3 fallback, int nodeIndex, List<Diagnostic> diagnostics)
    {
        if (!element.TryGetProperty(property, out var value))
        {
            return fallback;
        }

        if (value.ValueKind != JsonValueKind.Array)
        {
            diagnostics.Add(Malformed($"glTF node {nodeIndex} property '{property}' is not an array of numbers; the default is used."));
            return fallback;
        }

        if (value.GetArrayLength() < 3)
        {
            diagnostics.Add(Malformed($"glTF node {nodeIndex} property '{property}' has fewer than 3 numbers; the default is used."));
            return fallback;
        }

        if (!TryReadFloatArray(value, $"glTF node {nodeIndex} property '{property}'", diagnostics, out var a))
        {
            return fallback;
        }

        return new Vector3(a[0], a[1], a[2]);
    }

    private static Quaternion ReadQuaternion(
        JsonElement element, string property, Quaternion fallback, int nodeIndex, List<Diagnostic> diagnostics)
    {
        if (!element.TryGetProperty(property, out var value))
        {
            return fallback;
        }

        if (value.ValueKind != JsonValueKind.Array)
        {
            diagnostics.Add(Malformed($"glTF node {nodeIndex} property '{property}' is not an array of numbers; the default is used."));
            return fallback;
        }

        if (value.GetArrayLength() < 4)
        {
            diagnostics.Add(Malformed($"glTF node {nodeIndex} property '{property}' has fewer than 4 numbers; the default is used."));
            return fallback;
        }

        if (!TryReadFloatArray(value, $"glTF node {nodeIndex} property '{property}'", diagnostics, out var a))
        {
            return fallback;
        }

        return new Quaternion(a[0], a[1], a[2], a[3]);
    }

    private static int[] ReadChildren(JsonElement node, int nodeIndex, int count, List<Diagnostic> diagnostics)
    {
        if (!node.TryGetProperty("children", out var value))
        {
            return Array.Empty<int>();
        }

        if (value.ValueKind != JsonValueKind.Array)
        {
            diagnostics.Add(Malformed($"glTF node {nodeIndex} property 'children' is not an array; it is ignored."));
            return Array.Empty<int>();
        }

        var result = new List<int>(value.GetArrayLength());
        var position = 0;
        foreach (var item in value.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Number || !item.TryGetInt32(out var child))
            {
                diagnostics.Add(Malformed(
                    $"glTF node {nodeIndex} has a non-integer child index at position {position}; it is ignored."));
            }
            else if (child < 0 || child >= count)
            {
                diagnostics.Add(Malformed(
                    $"glTF node {nodeIndex} lists child {child}, which is outside the node list; it is ignored."));
            }
            else
            {
                result.Add(child);
            }

            position++;
        }

        return result.ToArray();
    }

    private static bool TryReadFloatArray(
        JsonElement array, string context, List<Diagnostic> diagnostics, out float[] values)
    {
        var length = array.GetArrayLength();
        values = new float[length];
        var ok = true;
        var i = 0;
        foreach (var item in array.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Number || !item.TryGetSingle(out var value) || !float.IsFinite(value))
            {
                diagnostics.Add(Malformed($"{context}[{i}] is not a finite number."));
                ok = false;
                values[i] = 0f;
            }
            else
            {
                values[i] = value;
            }

            i++;
        }

        return ok;
    }
}
