using System.Buffers.Binary;
using System.Text.Json.Nodes;

namespace VrmSomaRetarget.Tests;

/// <summary>
/// Builds a minimal synthetic <c>.vrma</c> in memory: a T-pose humanoid node hierarchy with the
/// 15 required bones, the <c>VRMC_vrm_animation</c> humanBones map, and animation samplers with
/// explicit key times, values, tangents and interpolation. The exporter only writes LINEAR
/// one-key samplers over a direct humanoid hierarchy; these files exercise the general reader
/// (a rotated non-humanoid parent above the hips, CUBICSPLINE triplets, STEP, and channels whose
/// key times differ).
/// </summary>
internal sealed class SyntheticVrma
{
    private readonly List<JsonObject> _nodes = new();
    private readonly List<int> _parents = new();
    private readonly List<Vector3> _translations = new();
    private readonly List<Quaternion> _rotations = new();
    private readonly Dictionary<string, int> _boneNodes = new(StringComparer.Ordinal);
    private readonly List<JsonObject> _channels = new();
    private readonly List<JsonObject> _samplers = new();
    private readonly List<JsonObject> _accessors = new();
    private readonly List<JsonObject> _bufferViews = new();
    private readonly List<byte> _bin = new();

    public int NodeCount => _nodes.Count;

    /// <summary>A hierarchy with no non-humanoid nodes: the 15 required bones in a T-pose.</summary>
    public static SyntheticVrma Tpose()
    {
        var vrma = new SyntheticVrma();
        vrma.AddTposeHumanoid(-1);
        return vrma;
    }

    public int AddNode(string name, int parent, Vector3 translation, Quaternion? rotation = null)
    {
        var index = _nodes.Count;
        var node = new JsonObject
        {
            ["name"] = name,
            ["translation"] = new JsonArray(translation.X, translation.Y, translation.Z),
        };
        if (rotation is { } r)
        {
            node["rotation"] = new JsonArray(r.X, r.Y, r.Z, r.W);
        }

        _nodes.Add(node);
        _parents.Add(parent);
        _translations.Add(translation);
        _rotations.Add(rotation ?? Quaternion.Identity);
        if (parent >= 0)
        {
            if (_nodes[parent]["children"] is JsonArray siblings)
            {
                siblings.Add(index);
            }
            else
            {
                _nodes[parent]["children"] = new JsonArray(index);
            }
        }

        return index;
    }

    /// <summary>
    /// Adds the 15 required humanoid bones as a T-pose hierarchy under <paramref name="parent"/>:
    /// arms along +-X, legs along -Y, toes absent (the feet's left/right placement faces +Z).
    /// Returns the hips node index.
    /// </summary>
    public int AddTposeHumanoid(int parent)
    {
        var hips = AddBone("hips", parent, new Vector3(0f, 1f, 0f));
        var spine = AddBone("spine", hips, new Vector3(0f, 0.1f, 0f));
        AddBone("head", spine, new Vector3(0f, 0.2f, 0f));
        var leftUpperArm = AddBone("leftUpperArm", spine, new Vector3(0.1f, 0.15f, 0f));
        var leftLowerArm = AddBone("leftLowerArm", leftUpperArm, new Vector3(0.2f, 0f, 0f));
        AddBone("leftHand", leftLowerArm, new Vector3(0.2f, 0f, 0f));
        var rightUpperArm = AddBone("rightUpperArm", spine, new Vector3(-0.1f, 0.15f, 0f));
        var rightLowerArm = AddBone("rightLowerArm", rightUpperArm, new Vector3(-0.2f, 0f, 0f));
        AddBone("rightHand", rightLowerArm, new Vector3(-0.2f, 0f, 0f));
        var leftUpperLeg = AddBone("leftUpperLeg", hips, new Vector3(0.1f, 0f, 0f));
        var leftLowerLeg = AddBone("leftLowerLeg", leftUpperLeg, new Vector3(0f, -0.4f, 0f));
        AddBone("leftFoot", leftLowerLeg, new Vector3(0f, -0.4f, 0f));
        var rightUpperLeg = AddBone("rightUpperLeg", hips, new Vector3(-0.1f, 0f, 0f));
        var rightLowerLeg = AddBone("rightLowerLeg", rightUpperLeg, new Vector3(0f, -0.4f, 0f));
        AddBone("rightFoot", rightLowerLeg, new Vector3(0f, -0.4f, 0f));
        return hips;
    }

    public int AddBone(string vrmBoneName, int parent, Vector3 translation, Quaternion? rotation = null)
    {
        var node = AddNode(vrmBoneName, parent, translation, rotation);
        _boneNodes[vrmBoneName] = node;
        return node;
    }

    public int BoneNode(string vrmBoneName) => _boneNodes[vrmBoneName];

    public Vector3 RestTranslation(int node) => _translations[node];

    public Quaternion RestRotation(int node) => _rotations[node];

    public void SetRotation(int node, Quaternion rotation)
    {
        _rotations[node] = rotation;
        _nodes[node]["rotation"] = new JsonArray(rotation.X, rotation.Y, rotation.Z, rotation.W);
    }

    public Quaternion[] RestLocalRotations() => _rotations.ToArray();

    public Vector3[] RestLocalTranslations() => _translations.ToArray();

    public void AddRotationChannel(
        string vrmBoneName,
        float[] times,
        Quaternion[] values,
        string interpolation = "LINEAR",
        Quaternion[]? inTangents = null,
        Quaternion[]? outTangents = null)
    {
        var output = new List<float>();
        if (interpolation == "CUBICSPLINE")
        {
            for (var i = 0; i < times.Length; i++)
            {
                Append(output, inTangents![i]);
                Append(output, values[i]);
                Append(output, outTangents![i]);
            }
        }
        else
        {
            foreach (var value in values)
            {
                Append(output, value);
            }
        }

        AddSampler(vrmBoneName, "rotation", times, output, 4, interpolation);
    }

    public void AddTranslationChannel(
        string vrmBoneName,
        float[] times,
        Vector3[] values,
        string interpolation = "LINEAR")
    {
        var output = new List<float>();
        foreach (var value in values)
        {
            output.Add(value.X);
            output.Add(value.Y);
            output.Add(value.Z);
        }

        AddSampler(vrmBoneName, "translation", times, output, 3, interpolation);
    }

    /// <summary>
    /// Independent forward kinematics over the builder's own node table (parents are always
    /// added before their children): world positions of every node for the given local TRS.
    /// </summary>
    public Vector3[] NodeWorldPositions(Quaternion[] localRotation, Vector3[] localTranslation)
    {
        var worldRotation = new Quaternion[_nodes.Count];
        var worldPosition = new Vector3[_nodes.Count];
        for (var i = 0; i < _nodes.Count; i++)
        {
            var parent = _parents[i];
            worldRotation[i] = parent < 0
                ? localRotation[i]
                : QuaternionMath.Multiply(worldRotation[parent], localRotation[i]);
            worldPosition[i] = parent < 0
                ? localTranslation[i]
                : worldPosition[parent] + Vector3.Transform(localTranslation[i], worldRotation[parent]);
        }

        return worldPosition;
    }

    public byte[] Build()
    {
        var humanBones = new JsonObject();
        foreach (var (name, node) in _boneNodes)
        {
            humanBones[name] = new JsonObject { ["node"] = node };
        }

        var root = new JsonObject
        {
            ["asset"] = new JsonObject { ["version"] = "2.0" },
            ["nodes"] = new JsonArray(_nodes.ToArray()),
            ["accessors"] = new JsonArray(_accessors.ToArray()),
            ["bufferViews"] = new JsonArray(_bufferViews.ToArray()),
            ["buffers"] = new JsonArray(new JsonObject { ["byteLength"] = _bin.Count }),
            ["animations"] = new JsonArray(new JsonObject
            {
                ["samplers"] = new JsonArray(_samplers.ToArray()),
                ["channels"] = new JsonArray(_channels.ToArray()),
            }),
            ["extensions"] = new JsonObject
            {
                ["VRMC_vrm_animation"] = new JsonObject
                {
                    ["specVersion"] = "1.0",
                    ["humanoid"] = new JsonObject { ["humanBones"] = humanBones },
                },
            },
        };
        return SyntheticGlb.Build(root, _bin.ToArray());
    }

    private void AddSampler(string vrmBoneName, string path, float[] times, List<float> values, int components, string interpolation)
    {
        var input = AddAccessor(times, 1);
        var output = AddAccessor(values.ToArray(), components);
        _samplers.Add(new JsonObject
        {
            ["input"] = input,
            ["output"] = output,
            ["interpolation"] = interpolation,
        });
        _channels.Add(new JsonObject
        {
            ["sampler"] = _samplers.Count - 1,
            ["target"] = new JsonObject { ["node"] = _boneNodes[vrmBoneName], ["path"] = path },
        });
    }

    private int AddAccessor(float[] values, int components)
    {
        while (_bin.Count % 4 != 0)
        {
            _bin.Add(0);
        }

        var offset = _bin.Count;
        foreach (var value in values)
        {
            var bytes = new byte[4];
            BinaryPrimitives.WriteSingleLittleEndian(bytes, value);
            _bin.AddRange(bytes);
        }

        _bufferViews.Add(new JsonObject
        {
            ["buffer"] = 0,
            ["byteOffset"] = offset,
            ["byteLength"] = values.Length * 4,
        });
        _accessors.Add(new JsonObject
        {
            ["bufferView"] = _bufferViews.Count - 1,
            ["componentType"] = 5126,
            ["count"] = values.Length / components,
            ["type"] = components == 1 ? "SCALAR" : components == 3 ? "VEC3" : "VEC4",
        });
        return _accessors.Count - 1;
    }

    private static void Append(List<float> output, Quaternion value)
    {
        output.Add(value.X);
        output.Add(value.Y);
        output.Add(value.Z);
        output.Add(value.W);
    }
}
