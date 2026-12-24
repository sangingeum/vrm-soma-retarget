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

    /// <summary>Reads the node list of a glTF document. An absent node list is an empty graph.</summary>
    public static GltfNodeGraph Read(JsonElement root)
    {
        if (!root.TryGetProperty("nodes", out var nodesElement) || nodesElement.ValueKind != JsonValueKind.Array)
        {
            return new GltfNodeGraph(
                Array.Empty<string?>(), Array.Empty<int>(), Array.Empty<int[]>(),
                Array.Empty<Vector3>(), Array.Empty<Quaternion>(), Array.Empty<Vector3>(), Array.Empty<bool>(),
                Array.Empty<Vector3>(), Array.Empty<Quaternion>());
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
            names[index] = node.TryGetProperty("name", out var nameElement) && nameElement.ValueKind == JsonValueKind.String
                ? nameElement.GetString()
                : null;

            translation[index] = ReadVector3(node, "translation", Vector3.Zero);
            rotation[index] = QuaternionMath.Normalize(ReadQuaternion(node, "rotation", Quaternion.Identity));
            scale[index] = ReadVector3(node, "scale", Vector3.One);

            if (node.TryGetProperty("matrix", out var matrixElement) && matrixElement.ValueKind == JsonValueKind.Array
                && matrixElement.GetArrayLength() == 16)
            {
                // glTF stores the 4x4 matrix column-major; System.Numerics is row-vector.
                var m = ReadFloatArray(matrixElement);
                var matrix = new Matrix4x4(
                    m[0], m[4], m[8], m[12],
                    m[1], m[5], m[9], m[13],
                    m[2], m[6], m[10], m[14],
                    m[3], m[7], m[11], m[15]);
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

            children[index] = ReadIntArray(node, "children");
            index++;
        }

        for (var i = 0; i < count; i++)
        {
            foreach (var child in children[i])
            {
                if (child >= 0 && child < count)
                {
                    parent[child] = i;
                }
            }
        }

        var worldPosition = new Vector3[count];
        var worldRotation = new Quaternion[count];
        var worldMatrices = new Matrix4x4[count];
        var computed = new bool[count];
        for (var i = 0; i < count; i++)
        {
            ComputeWorld(i, parent, translation, rotation, scale, worldMatrices, worldPosition, worldRotation, computed);
        }

        return new GltfNodeGraph(names, parent, children, translation, rotation, scale, hasMatrix, worldPosition, worldRotation);
    }

    private static void ComputeWorld(
        int node,
        int[] parent,
        Vector3[] translation,
        Quaternion[] rotation,
        Vector3[] scale,
        Matrix4x4[] worldMatrices,
        Vector3[] worldPosition,
        Quaternion[] worldRotation,
        bool[] computed)
    {
        if (computed[node])
        {
            return;
        }

        var local = Matrix4x4.CreateScale(scale[node])
            * Matrix4x4.CreateFromQuaternion(rotation[node])
            * Matrix4x4.CreateTranslation(translation[node]);

        var p = parent[node];
        Matrix4x4 world;
        if (p < 0)
        {
            world = local;
        }
        else
        {
            ComputeWorld(p, parent, translation, rotation, scale, worldMatrices, worldPosition, worldRotation, computed);
            world = local * worldMatrices[p];
        }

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

    public static Vector3 ReadVector3(JsonElement element, string property, Vector3 fallback)
    {
        if (!element.TryGetProperty(property, out var value) || value.ValueKind != JsonValueKind.Array)
        {
            return fallback;
        }

        var a = ReadFloatArray(value);
        return a.Length >= 3 ? new Vector3(a[0], a[1], a[2]) : fallback;
    }

    public static Quaternion ReadQuaternion(JsonElement element, string property, Quaternion fallback)
    {
        if (!element.TryGetProperty(property, out var value) || value.ValueKind != JsonValueKind.Array)
        {
            return fallback;
        }

        var a = ReadFloatArray(value);
        return a.Length >= 4 ? new Quaternion(a[0], a[1], a[2], a[3]) : fallback;
    }

    public static float[] ReadFloatArray(JsonElement array)
    {
        var result = new float[array.GetArrayLength()];
        var i = 0;
        foreach (var item in array.EnumerateArray())
        {
            result[i++] = item.GetSingle();
        }

        return result;
    }

    private static int[] ReadIntArray(JsonElement element, string property)
    {
        if (!element.TryGetProperty(property, out var value) || value.ValueKind != JsonValueKind.Array)
        {
            return Array.Empty<int>();
        }

        var result = new int[value.GetArrayLength()];
        var i = 0;
        foreach (var item in value.EnumerateArray())
        {
            result[i++] = item.GetInt32();
        }

        return result;
    }
}
