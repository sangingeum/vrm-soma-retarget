using System.Buffers.Binary;
using System.Text;
using System.Text.Json.Nodes;

namespace VrmSomaRetarget.Tests;

/// <summary>
/// Builds small synthetic GLB files in memory so the VRM adapter's refusal paths (missing
/// bones, bad scale, wrong forward axis, non-GLB bytes) can be tested without a fixture.
/// </summary>
internal static class SyntheticGlb
{
    public static byte[] Build(JsonNode json, byte[]? bin = null)
    {
        var jsonBytes = Encoding.UTF8.GetBytes(json.ToJsonString());
        var jsonPadded = Pad(jsonBytes, (byte)' ');
        var binPadded = bin is null ? Array.Empty<byte>() : Pad(bin, 0);
        var total = 12 + 8 + jsonPadded.Length + (binPadded.Length > 0 ? 8 + binPadded.Length : 0);
        var result = new byte[total];
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(0), 0x46546C67);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(4), 2);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(8), (uint)total);
        var offset = 12;
        WriteChunk(result, ref offset, 0x4E4F534A, jsonPadded);
        if (binPadded.Length > 0)
        {
            WriteChunk(result, ref offset, 0x004E4942, binPadded);
        }

        return result;
    }

    /// <summary>
    /// A minimal VRM 1.0 file with the 15 required humanoid bones: hips, spine, head, both arm
    /// chains and both leg chains. Optional bones can be added through <paramref name="tweak"/>,
    /// which may also edit nodes, the humanoid map or the root object before serialisation.
    /// </summary>
    public static JsonObject MinimalVrm(Action<JsonObject>? tweak = null)
    {
        var nodes = new JsonArray();
        var humanBones = new JsonObject();
        var children = new Dictionary<int, List<int>>();

        void AddNode(string name, int parent, float x, float y, float z, string? bone = null)
        {
            var index = nodes.Count;
            var node = new JsonObject
            {
                ["name"] = name,
                ["translation"] = new JsonArray(x, y, z),
            };
            nodes.Add(node);
            if (parent >= 0)
            {
                if (!children.TryGetValue(parent, out var list))
                {
                    list = new List<int>();
                    children[parent] = list;
                }

                list.Add(index);
            }

            if (bone is not null)
            {
                humanBones[bone] = new JsonObject { ["node"] = index };
            }
        }

        AddNode("hips", -1, 0f, 1f, 0f, "hips");
        AddNode("spine", 0, 0f, 0.1f, 0f, "spine");
        AddNode("head", 1, 0f, 0.2f, 0f, "head");
        AddNode("leftUpperArm", 1, 0.1f, 0.15f, 0f, "leftUpperArm");
        AddNode("leftLowerArm", 3, 0.2f, 0f, 0f, "leftLowerArm");
        AddNode("leftHand", 4, 0.2f, 0f, 0f, "leftHand");
        AddNode("rightUpperArm", 1, -0.1f, 0.15f, 0f, "rightUpperArm");
        AddNode("rightLowerArm", 6, -0.2f, 0f, 0f, "rightLowerArm");
        AddNode("rightHand", 7, -0.2f, 0f, 0f, "rightHand");
        AddNode("leftUpperLeg", 0, 0.1f, 0f, 0f, "leftUpperLeg");
        AddNode("leftLowerLeg", 9, 0f, -0.4f, 0f, "leftLowerLeg");
        AddNode("leftFoot", 10, 0f, -0.4f, 0f, "leftFoot");
        AddNode("rightUpperLeg", 0, -0.1f, 0f, 0f, "rightUpperLeg");
        AddNode("rightLowerLeg", 12, 0f, -0.4f, 0f, "rightLowerLeg");
        AddNode("rightFoot", 13, 0f, -0.4f, 0f, "rightFoot");

        foreach (var (parent, list) in children)
        {
            var array = new JsonArray();
            foreach (var child in list)
            {
                array.Add(child);
            }

            nodes[parent]!["children"] = array;
        }

        var root = new JsonObject
        {
            ["asset"] = new JsonObject { ["version"] = "2.0" },
            ["nodes"] = nodes,
            ["extensions"] = new JsonObject
            {
                ["VRMC_vrm"] = new JsonObject
                {
                    ["specVersion"] = "1.0",
                    ["humanoid"] = new JsonObject { ["humanBones"] = humanBones },
                },
            },
        };

        tweak?.Invoke(root);
        return root;
    }

    /// <summary>
    /// A minimal VRM 0.x file authored in the VRM 0.x frame (model faces -Z, left limbs at -X),
    /// with the 15 required bones and the thumb chain under the VRM 0.x names
    /// (<c>leftThumbProximal</c>, <c>leftThumbIntermediate</c>, <c>leftThumbDistal</c>). The toes
    /// sit 0.1 m behind the ankle in the file frame, so only the adapter's 180-degree yaw into
    /// the VRM 1.0 frame puts them forward (+Z) of the ankle. Optional edits go through
    /// <paramref name="tweak"/> before serialisation.
    /// </summary>
    public static JsonObject MinimalVrm0(Action<JsonObject>? tweak = null)
    {
        var nodes = new JsonArray();
        var humanBones = new JsonArray();
        var children = new Dictionary<int, List<int>>();

        void AddNode(string name, int parent, float x, float y, float z, string? bone = null)
        {
            var index = nodes.Count;
            nodes.Add(new JsonObject
            {
                ["name"] = name,
                ["translation"] = new JsonArray(x, y, z),
            });
            if (parent >= 0)
            {
                if (!children.TryGetValue(parent, out var list))
                {
                    list = new List<int>();
                    children[parent] = list;
                }

                list.Add(index);
            }

            if (bone is not null)
            {
                humanBones.Add(new JsonObject { ["bone"] = bone, ["node"] = index });
            }
        }

        AddNode("hips", -1, 0f, 1f, 0f, "hips");
        AddNode("spine", 0, 0f, 0.1f, 0f, "spine");
        AddNode("head", 1, 0f, 0.2f, 0f, "head");
        AddNode("leftUpperArm", 1, -0.1f, 0.15f, 0f, "leftUpperArm");
        AddNode("leftLowerArm", 3, -0.2f, 0f, 0f, "leftLowerArm");
        AddNode("leftHand", 4, -0.2f, 0f, 0f, "leftHand");
        AddNode("leftThumbProximal", 5, -0.05f, 0f, 0f, "leftThumbProximal");
        AddNode("leftThumbIntermediate", 6, -0.03f, 0f, 0f, "leftThumbIntermediate");
        AddNode("leftThumbDistal", 7, -0.02f, 0f, 0f, "leftThumbDistal");
        AddNode("rightUpperArm", 1, 0.1f, 0.15f, 0f, "rightUpperArm");
        AddNode("rightLowerArm", 9, 0.2f, 0f, 0f, "rightLowerArm");
        AddNode("rightHand", 10, 0.2f, 0f, 0f, "rightHand");
        AddNode("leftUpperLeg", 0, -0.1f, 0f, 0f, "leftUpperLeg");
        AddNode("leftLowerLeg", 12, 0f, -0.4f, 0f, "leftLowerLeg");
        AddNode("leftFoot", 13, 0f, -0.4f, 0f, "leftFoot");
        AddNode("leftToes", 14, 0f, 0f, -0.1f, "leftToes");
        AddNode("rightUpperLeg", 0, 0.1f, 0f, 0f, "rightUpperLeg");
        AddNode("rightLowerLeg", 16, 0f, -0.4f, 0f, "rightLowerLeg");
        AddNode("rightFoot", 17, 0f, -0.4f, 0f, "rightFoot");
        AddNode("rightToes", 18, 0f, 0f, -0.1f, "rightToes");

        foreach (var (parent, list) in children)
        {
            var array = new JsonArray();
            foreach (var child in list)
            {
                array.Add(child);
            }

            nodes[parent]!["children"] = array;
        }

        var root = new JsonObject
        {
            ["asset"] = new JsonObject { ["version"] = "2.0" },
            ["nodes"] = nodes,
            ["extensions"] = new JsonObject
            {
                ["VRM"] = new JsonObject
                {
                    ["exporterVersion"] = "UniGLTF-test",
                    ["meta"] = new JsonObject
                    {
                        ["title"] = "Synthetic VRM 0.x",
                        ["author"] = "Test Author",
                        ["licenseName"] = "CC0",
                        ["otherLicenseUrl"] = "https://creativecommons.org/publicdomain/zero/1.0/",
                    },
                    ["humanoid"] = new JsonObject { ["humanBones"] = humanBones },
                },
            },
        };

        tweak?.Invoke(root);
        return root;
    }

    /// <summary>Reads the JSON chunk and the BIN chunk of an existing GLB file.</summary>
    public static JsonObject ReadGlbJson(byte[] bytes, out byte[] bin)
    {
        bin = Array.Empty<byte>();
        JsonNode? json = null;
        var total = (int)Math.Min((uint)bytes.Length, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8)));
        var offset = 12;
        while (offset + 8 <= total)
        {
            var length = (int)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset));
            var type = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset + 4));
            offset += 8;
            if (type == 0x4E4F534Au)
            {
                json = JsonNode.Parse(Encoding.UTF8.GetString(bytes, offset, length));
            }
            else if (type == 0x004E4942u)
            {
                bin = bytes.AsSpan(offset, length).ToArray();
            }

            offset = (offset + length + 3) & ~3;
        }

        return json!.AsObject();
    }

    private static void WriteChunk(byte[] target, ref int offset, uint type, byte[] data)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(target.AsSpan(offset), (uint)data.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(target.AsSpan(offset + 4), type);
        data.CopyTo(target, offset + 8);
        offset += 8 + data.Length;
    }

    private static byte[] Pad(byte[] data, byte pad)
    {
        var remainder = data.Length % 4;
        if (remainder == 0)
        {
            return data;
        }

        var padded = new byte[data.Length + (4 - remainder)];
        data.CopyTo(padded, 0);
        for (var i = data.Length; i < padded.Length; i++)
        {
            padded[i] = pad;
        }

        return padded;
    }
}
