using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;

namespace CollisionProfileTool;

/// <summary>One glTF node with rest-pose world transform.</summary>
internal sealed class VrmNode
{
    public int Index;
    public string Name = string.Empty;
    public int Parent = -1;
    public List<int> Children = new();
    public Vector3 Translation;
    public Quaternion Rotation = Quaternion.Identity;
    public Vector3 Scale = Vector3.One;
    public int Mesh = -1;
    public int Skin = -1;
    public Vector3 WorldPosition;
    public Quaternion WorldRotation = Quaternion.Identity;
    public Vector3 WorldScale = Vector3.One;
}

/// <summary>One skinned mesh primitive as read from the file.</summary>
internal sealed class VrmPrimitive
{
    public string MaterialName = string.Empty;
    public float[] Positions = Array.Empty<float>();
    public int[] Indices = Array.Empty<int>();
    public int[] JointIndices = Array.Empty<int>();
    public float[] Weights = Array.Empty<float>();
}

/// <summary>A minimal GLB / glTF reader for the rest-pose mesh, skin and humanoid map.</summary>
internal sealed class VrmFile
{
    public JsonDocument Json = null!;
    public byte[] Bin = Array.Empty<byte>();
    public List<VrmNode> Nodes = new();
    public Dictionary<string, int> HumanBones = new(StringComparer.Ordinal);
    public Dictionary<int, string> NodeBone = new();
    public List<int[]> Skins = new();
    public string Version = "unknown";

    public static VrmFile Load(string path)
    {
        var bytes = File.ReadAllBytes(path);
        if (bytes.Length < 20 || BitConverter.ToUInt32(bytes, 0) != 0x46546C67)
        {
            throw new InvalidDataException("not a GLB file: " + path);
        }

        var file = new VrmFile();
        var offset = 12;
        while (offset + 8 <= bytes.Length)
        {
            var chunkLength = (int)BitConverter.ToUInt32(bytes, offset);
            var chunkType = BitConverter.ToUInt32(bytes, offset + 4);
            if (offset + 8 + chunkLength > bytes.Length)
            {
                break;
            }

            if (chunkType == 0x4E4F534A)
            {
                file.Json = JsonDocument.Parse(new ReadOnlyMemory<byte>(bytes, offset + 8, chunkLength));
            }
            else if (chunkType == 0x004E4942)
            {
                file.Bin = new byte[chunkLength];
                Array.Copy(bytes, offset + 8, file.Bin, 0, chunkLength);
            }

            offset += 8 + chunkLength;
        }

        if (file.Json == null)
        {
            throw new InvalidDataException("the GLB has no JSON chunk: " + path);
        }

        file.ReadStructure();
        return file;
    }

    public int BoneNode(string key) => HumanBones.TryGetValue(key, out var node) ? node : -1;

    public int? FindBoneNode(params string[] keys)
    {
        foreach (var key in keys)
        {
            if (HumanBones.TryGetValue(key, out var node))
            {
                return node;
            }
        }

        return null;
    }

    private void ReadStructure()
    {
        var root = Json.RootElement;
        var extensions = root.TryGetProperty("extensions", out var ext) ? ext : default;
        if (extensions.ValueKind == JsonValueKind.Object && extensions.TryGetProperty("VRMC_vrm", out _))
        {
            Version = "1.0";
        }
        else if (extensions.ValueKind == JsonValueKind.Object && extensions.TryGetProperty("VRM", out _))
        {
            Version = "0.x";
        }

        if (root.TryGetProperty("nodes", out var nodesElement))
        {
            var index = 0;
            foreach (var nodeElement in nodesElement.EnumerateArray())
            {
                var node = new VrmNode { Index = index };
                if (nodeElement.TryGetProperty("name", out var name)) node.Name = name.GetString() ?? string.Empty;
                if (nodeElement.TryGetProperty("mesh", out var mesh) && mesh.TryGetInt32(out var meshIndex)) node.Mesh = meshIndex;
                if (nodeElement.TryGetProperty("skin", out var skin) && skin.TryGetInt32(out var skinIndex)) node.Skin = skinIndex;
                node.Translation = ReadVec3(nodeElement, "translation", Vector3.Zero);
                node.Rotation = ReadQuat(nodeElement, "rotation", Quaternion.Identity);
                node.Scale = ReadVec3(nodeElement, "scale", Vector3.One);
                if (nodeElement.TryGetProperty("matrix", out var matrix) && matrix.GetArrayLength() == 16)
                {
                    var m = new float[16];
                    for (var i = 0; i < 16; i++) m[i] = matrix[i].GetSingle();
                    var mat = new Matrix4x4(
                        m[0], m[1], m[2], m[3], m[4], m[5], m[6], m[7],
                        m[8], m[9], m[10], m[11], m[12], m[13], m[14], m[15]);
                    if (Matrix4x4.Decompose(mat, out var scale, out var rotation, out var translation))
                    {
                        node.Scale = scale;
                        node.Rotation = Quaternion.Normalize(rotation);
                        node.Translation = translation;
                    }
                }

                if (nodeElement.TryGetProperty("children", out var children))
                {
                    foreach (var child in children.EnumerateArray())
                    {
                        node.Children.Add(child.GetInt32());
                    }
                }

                Nodes.Add(node);
                index++;
            }
        }

        for (var i = 0; i < Nodes.Count; i++)
        {
            foreach (var child in Nodes[i].Children)
            {
                if (child >= 0 && child < Nodes.Count)
                {
                    Nodes[child].Parent = i;
                }
            }
        }

        var worldDone = new bool[Nodes.Count];
        for (var i = 0; i < Nodes.Count; i++)
        {
            ComputeWorld(i, worldDone, 0);
        }

        ReadHumanoid(root, extensions);
        ReadSkins(root);
    }

    private void ComputeWorld(int index, bool[] done, int depth)
    {
        if (index < 0 || index >= Nodes.Count || done[index] || depth > 256)
        {
            return;
        }

        var node = Nodes[index];
        if (node.Parent >= 0)
        {
            ComputeWorld(node.Parent, done, depth + 1);
            var parent = Nodes[node.Parent];
            node.WorldPosition = parent.WorldPosition + Vector3.Transform(node.Translation * parent.WorldScale, parent.WorldRotation);
            node.WorldRotation = Quaternion.Normalize(parent.WorldRotation * node.Rotation);
            node.WorldScale = parent.WorldScale * node.Scale;
        }
        else
        {
            node.WorldPosition = node.Translation;
            node.WorldRotation = Quaternion.Normalize(node.Rotation);
            node.WorldScale = node.Scale;
        }

        done[index] = true;
    }

    private void ReadHumanoid(JsonElement root, JsonElement extensions)
    {
        if (extensions.ValueKind == JsonValueKind.Object
            && extensions.TryGetProperty("VRMC_vrm", out var vrm1)
            && vrm1.TryGetProperty("humanoid", out var h1)
            && h1.TryGetProperty("humanBones", out var bones1))
        {
            foreach (var bone in bones1.EnumerateObject())
            {
                if (bone.Value.TryGetProperty("node", out var node) && node.TryGetInt32(out var nodeIndex))
                {
                    HumanBones[bone.Name] = nodeIndex;
                }
            }
        }
        else if (extensions.ValueKind == JsonValueKind.Object
            && extensions.TryGetProperty("VRM", out var vrm0)
            && vrm0.TryGetProperty("humanoid", out var h0)
            && h0.TryGetProperty("humanBones", out var bones0))
        {
            foreach (var entry in bones0.EnumerateArray())
            {
                if (entry.TryGetProperty("bone", out var bone) && entry.TryGetProperty("node", out var node)
                    && bone.ValueKind == JsonValueKind.String && node.TryGetInt32(out var nodeIndex))
                {
                    HumanBones[bone.GetString() ?? string.Empty] = nodeIndex;
                }
            }
        }

        foreach (var pair in HumanBones)
        {
            if (pair.Value >= 0 && pair.Value < Nodes.Count)
            {
                NodeBone[pair.Value] = pair.Key;
            }
        }
    }

    private void ReadSkins(JsonElement root)
    {
        if (!root.TryGetProperty("skins", out var skins))
        {
            return;
        }

        foreach (var skin in skins.EnumerateArray())
        {
            if (!skin.TryGetProperty("joints", out var joints))
            {
                Skins.Add(Array.Empty<int>());
                continue;
            }

            var list = new List<int>();
            foreach (var joint in joints.EnumerateArray())
            {
                list.Add(joint.GetInt32());
            }

            Skins.Add(list.ToArray());
        }
    }

    private static Vector3 ReadVec3(JsonElement element, string property, Vector3 fallback)
    {
        if (!element.TryGetProperty(property, out var value) || value.GetArrayLength() < 3)
        {
            return fallback;
        }

        return new Vector3(value[0].GetSingle(), value[1].GetSingle(), value[2].GetSingle());
    }

    private static Quaternion ReadQuat(JsonElement element, string property, Quaternion fallback)
    {
        if (!element.TryGetProperty(property, out var value) || value.GetArrayLength() < 4)
        {
            return fallback;
        }

        var q = new Quaternion(value[0].GetSingle(), value[1].GetSingle(), value[2].GetSingle(), value[3].GetSingle());
        return q.LengthSquared() > 1e-12f ? Quaternion.Normalize(q) : fallback;
    }

    /// <summary>Reads the largest skinned mesh (the character's body mesh).</summary>
    public BodyMeshData ReadBodyMesh()
    {
        var root = Json.RootElement;
        var bestNode = -1;
        var bestVertices = -1;
        var bestMesh = -1;
        if (root.TryGetProperty("nodes", out var nodesElement))
        {
            var nodeIndex = 0;
            foreach (var nodeElement in nodesElement.EnumerateArray())
            {
                if (nodeElement.TryGetProperty("mesh", out var meshProp) && meshProp.TryGetInt32(out var meshIndex)
                    && nodeElement.TryGetProperty("skin", out var skinProp) && skinProp.TryGetInt32(out _))
                {
                    var meshElement = root.GetProperty("meshes")[meshIndex];
                    var isBodyNamed = meshElement.TryGetProperty("name", out var meshNameProp)
                        && (meshNameProp.GetString() ?? string.Empty).IndexOf("body", StringComparison.OrdinalIgnoreCase) >= 0;
                    var total = 0;
                    foreach (var primitive in meshElement.GetProperty("primitives").EnumerateArray())
                    {
                        var positionAccessor = primitive.GetProperty("attributes").GetProperty("POSITION");
                        total += root.GetProperty("accessors")[positionAccessor.GetInt32()].GetProperty("count").GetInt32();
                    }

                    var score = total + (isBodyNamed ? 100000000 : 0);
                    if (score > bestVertices)
                    {
                        bestVertices = score;
                        bestNode = nodeIndex;
                        bestMesh = meshIndex;
                    }
                }

                nodeIndex++;
            }
        }

        if (bestNode < 0)
        {
            throw new InvalidDataException("no skinned mesh found in the VRM");
        }

        var meshData = new BodyMeshData
        {
            NodeIndex = bestNode,
            MeshName = root.GetProperty("meshes")[bestMesh].TryGetProperty("name", out var meshName) ? meshName.GetString() ?? string.Empty : string.Empty,
        };
        var node = Nodes[bestNode];
        var skin = node.Skin >= 0 && node.Skin < Skins.Count ? Skins[node.Skin] : Array.Empty<int>();
        var materials = root.TryGetProperty("materials", out var mats) ? mats : default;
        var positionsWorld = new List<Vector3>();
        var dominant = new List<int>();
        var skirt = new List<bool>();
        var skinFlag = new List<bool>();
        var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var totalTriangles = 0;
        var skirtTriangles = 0;
        var anySkinMaterial = false;
        foreach (var primitiveElement in root.GetProperty("meshes")[bestMesh].GetProperty("primitives").EnumerateArray())
        {
            var attributes = primitiveElement.GetProperty("attributes");
            var positions = ReadAccessor(root, attributes.GetProperty("POSITION").GetInt32(), out var positionComponents);
            var joints = attributes.TryGetProperty("JOINTS_0", out var jointsProp)
                ? ReadAccessor(root, jointsProp.GetInt32(), out _)
                : new float[0];
            var weights = attributes.TryGetProperty("WEIGHTS_0", out var weightsProp)
                ? ReadAccessor(root, weightsProp.GetInt32(), out _)
                : new float[0];
            var indices = primitiveElement.TryGetProperty("indices", out var indexProp)
                ? ReadAccessor(root, indexProp.GetInt32(), out _)
                : new float[0];
            var vertexCount = positions.Length / positionComponents;
            var materialName = string.Empty;
            if (primitiveElement.TryGetProperty("material", out var materialProp) && materialProp.TryGetInt32(out var materialIndex)
                && materials.ValueKind == JsonValueKind.Array && materialIndex >= 0 && materialIndex < materials.GetArrayLength())
            {
                var material = materials[materialIndex];
                if (material.TryGetProperty("name", out var nameProp))
                {
                    materialName = nameProp.GetString() ?? string.Empty;
                }
            }

            var upperMaterial = materialName.ToUpperInvariant();
            var isSkin = upperMaterial.Contains("SKIN");
            if (isSkin)
            {
                anySkinMaterial = true;
            }

            for (var v = 0; v < vertexCount; v++)
            {
                var local = new Vector3(positions[v * 3], positions[v * 3 + 1], positions[v * 3 + 2]);
                var world = node.WorldPosition + Vector3.Transform(local * node.WorldScale, node.WorldRotation);
                positionsWorld.Add(world);
                hash.AppendData(BitConverter.GetBytes(positions[v * 3]));
                hash.AppendData(BitConverter.GetBytes(positions[v * 3 + 1]));
                hash.AppendData(BitConverter.GetBytes(positions[v * 3 + 2]));

                var bestJoint = -1;
                var bestWeight = 0f;
                var skirtWeight = 0f;
                for (var k = 0; k < 4; k++)
                {
                    var j = v * 4 + k;
                    if (j >= joints.Length || j >= weights.Length)
                    {
                        break;
                    }

                    var jointIndex = (int)MathF.Round(joints[j]);
                    var weight = weights[j];
                    if (weight > bestWeight)
                    {
                        bestWeight = weight;
                        bestJoint = jointIndex;
                    }

                    if (jointIndex >= 0 && jointIndex < skin.Length)
                    {
                        var boneNode = skin[jointIndex];
                        if (boneNode >= 0 && boneNode < Nodes.Count
                            && Nodes[boneNode].Name.IndexOf("Skirt", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            skirtWeight += weight;
                        }
                    }
                }

                var dominantNode = bestJoint >= 0 && bestJoint < skin.Length ? skin[bestJoint] : -1;
                dominant.Add(dominantNode);
                skirt.Add(skirtWeight >= 0.5f);
                skinFlag.Add(isSkin);
            }

            var triangleCount = indices.Length / 3;
            totalTriangles += triangleCount;
            for (var t = 0; t < triangleCount; t++)
            {
                var i0 = (int)MathF.Round(indices[t * 3]);
                var i1 = (int)MathF.Round(indices[t * 3 + 1]);
                var i2 = (int)MathF.Round(indices[t * 3 + 2]);
                if (i0 >= 0 && i0 < vertexCount && i1 >= 0 && i1 < vertexCount && i2 >= 0 && i2 < vertexCount)
                {
                    var baseVertex = positionsWorld.Count - vertexCount;
                    if (skirt[baseVertex + i0] && skirt[baseVertex + i1] && skirt[baseVertex + i2])
                    {
                        skirtTriangles++;
                    }
                }
            }

            meshData.Primitives.Add(new VrmPrimitive
            {
                MaterialName = materialName,
                Positions = positions,
                Indices = Array.ConvertAll(indices, x => (int)MathF.Round(x)),
                JointIndices = Array.ConvertAll(joints, x => (int)MathF.Round(x)),
                Weights = weights,
            });
            meshData.Materials.Add(materialName);
        }

        meshData.VertexWorld = positionsWorld.ToArray();
        meshData.DominantNode = dominant.ToArray();
        meshData.SkirtVertex = skirt.ToArray();
        meshData.IsSkin = skinFlag.ToArray();
        if (!anySkinMaterial)
        {
            Array.Fill(meshData.IsSkin, true);
        }

        meshData.VertexCount = meshData.VertexWorld.Length;
        meshData.TrianglesAll = totalTriangles;
        meshData.SkirtTrianglesRemoved = skirtTriangles;
        meshData.Triangles = totalTriangles - skirtTriangles;
        meshData.Sha256 = Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
        return meshData;
    }

    private float[] ReadAccessor(JsonElement root, int accessorIndex, out int components)
    {
        var accessor = root.GetProperty("accessors")[accessorIndex];
        var componentType = accessor.GetProperty("componentType").GetInt32();
        var count = accessor.GetProperty("count").GetInt32();
        var type = accessor.TryGetProperty("type", out var typeProp) ? typeProp.GetString() ?? "SCALAR" : "SCALAR";
        components = type switch
        {
            "SCALAR" => 1,
            "VEC2" => 2,
            "VEC3" => 3,
            "VEC4" => 4,
            "MAT2" => 4,
            "MAT3" => 9,
            "MAT4" => 16,
            _ => throw new InvalidDataException("unsupported accessor type " + type),
        };
        var normalized = accessor.TryGetProperty("normalized", out var normalizedProp) && normalizedProp.GetBoolean();
        var result = new float[count * components];
        if (!accessor.TryGetProperty("bufferView", out var bufferViewProp))
        {
            return result;
        }

        var bufferView = root.GetProperty("bufferViews")[bufferViewProp.GetInt32()];
        var viewOffset = bufferView.TryGetProperty("byteOffset", out var vo) ? vo.GetInt32() : 0;
        var width = componentType switch
        {
            5120 => 1,
            5121 => 1,
            5122 => 2,
            5123 => 2,
            5125 => 4,
            5126 => 4,
            _ => throw new InvalidDataException("unsupported accessor componentType " + componentType),
        };
        var stride = bufferView.TryGetProperty("byteStride", out var bs) ? bs.GetInt32() : width * components;
        var accessorOffset = accessor.TryGetProperty("byteOffset", out var ao) ? ao.GetInt32() : 0;
        for (var i = 0; i < count; i++)
        {
            for (var k = 0; k < components; k++)
            {
                var offset = viewOffset + accessorOffset + i * stride + k * width;
                float value;
                switch (componentType)
                {
                    case 5120: value = (sbyte)Bin[offset]; if (normalized) value = MathF.Max(value / 127f, -1f); break;
                    case 5121: value = Bin[offset]; if (normalized) value /= 255f; break;
                    case 5122: value = BitConverter.ToInt16(Bin, offset); if (normalized) value = MathF.Max(value / 32767f, -1f); break;
                    case 5123: value = BitConverter.ToUInt16(Bin, offset); if (normalized) value /= 65535f; break;
                    case 5125: value = BitConverter.ToUInt32(Bin, offset); break;
                    default: value = BitConverter.ToSingle(Bin, offset); break;
                }

                result[i * components + k] = value;
            }
        }

        return result;
    }
}

/// <summary>The body mesh of one character: vertices, rest-pose world positions, dominant bones and skin flags.</summary>
internal sealed class BodyMeshData
{
    public int NodeIndex;
    public string MeshName = string.Empty;
    public List<VrmPrimitive> Primitives = new();
    public List<string> Materials = new();
    public Vector3[] VertexWorld = Array.Empty<Vector3>();
    public int[] DominantNode = Array.Empty<int>();
    public bool[] SkirtVertex = Array.Empty<bool>();
    public bool[] IsSkin = Array.Empty<bool>();
    public int VertexCount;
    public int Triangles;
    public int TrianglesAll;
    public int SkirtTrianglesRemoved;
    public string Sha256 = string.Empty;
}
