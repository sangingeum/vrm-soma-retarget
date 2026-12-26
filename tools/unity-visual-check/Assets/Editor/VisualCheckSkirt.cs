using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UniVRM10;

namespace UnityVisualCheck.Editor
{
    /// <summary>
    /// Locates the skirt of a skinned character and cuts it out of its mesh.
    ///
    /// A character can carry the skirt in the same sub-mesh as another garment, skinned to a set of
    /// dedicated bones: the skirt is then the set of triangles whose three vertices each carry at
    /// least half of their skin weight on a bone whose name contains <c>Skirt</c>
    /// (<see cref="MinimumSkirtWeight"/>). <see cref="Find"/> reports the mesh, sub-mesh, material,
    /// vertex and triangle counts, the bones that own it and the triangles themselves;
    /// <see cref="BuildSkirtMesh"/> cuts those triangles out into a stand-alone mesh that keeps the
    /// skin weights and bind poses of the source, ready to be the input mesh of a cloth blueprint.
    ///
    /// <c>SkirtLookup.Run</c> is a batch-mode entry point that loads a VRM fixture (humanis-default by
    /// default), prints the identification numbers and writes them as JSON:
    ///
    ///   Unity -batchmode -nographics -quit -projectPath tools/unity-visual-check \
    ///     -executeMethod UnityVisualCheck.Editor.SkirtLookup.Run [-vcVrm path] [-vcOut dir]
    /// </summary>
    public static class SkirtLookup
    {
        public const string BoneToken = "Skirt";
        public const float MinimumSkirtWeight = 0.5f;

        /// <summary>One bone's share of the skirt vertices.</summary>
        [Serializable]
        public class BoneInfluence
        {
            public string bone;
            public int vertices;
            public float weight;
        }

        /// <summary>The skirt as found on a loaded character: counts, owning bones and the selected triangles.</summary>
        [Serializable]
        public class SkirtInfo
        {
            public string rendererName;
            public string rendererPath;
            public string meshName;
            public int submeshCount;
            public int submeshIndex;
            public string materialName;
            public int meshVertexCount;
            public int submeshVertexCount;
            public int submeshTriangleCount;
            public int skirtVertexCount;
            public int skirtTriangleCount;
            public int bindPoseCount;
            public int boneCount;
            public string[] skirtBones;
            public BoneInfluence[] influences;
            public int[] triangles;
            public int[] vertices;

            [NonSerialized] public SkinnedMeshRenderer renderer;
        }

        /// <summary>
        /// Finds the sub-mesh and triangles skinned to the skirt bones, over every skinned mesh renderer
        /// of the character. Returns null when no renderer carries skirt-weighted triangles.
        /// </summary>
        public static SkirtInfo Find(SkinnedMeshRenderer[] renderers)
        {
            SkirtInfo best = null;
            foreach (var renderer in renderers)
            {
                var info = FindInRenderer(renderer);
                if (info != null && (best == null || info.skirtTriangleCount > best.skirtTriangleCount))
                {
                    best = info;
                }
            }

            return best;
        }

        private static SkirtInfo FindInRenderer(SkinnedMeshRenderer renderer)
        {
            if (renderer == null || renderer.sharedMesh == null)
            {
                return null;
            }

            var mesh = renderer.sharedMesh;
            var bones = renderer.bones;
            var weights = mesh.boneWeights;
            var vertexCount = mesh.vertexCount;
            if (weights == null || weights.Length != vertexCount || bones == null || bones.Length == 0)
            {
                return null;
            }

            var isSkirtBone = new bool[bones.Length];
            var skirtBones = new List<string>();
            for (var b = 0; b < bones.Length; b++)
            {
                var name = bones[b] != null ? bones[b].name : null;
                if (!string.IsNullOrEmpty(name) && name.IndexOf(BoneToken, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    isSkirtBone[b] = true;
                    skirtBones.Add(name);
                }
            }

            if (skirtBones.Count == 0)
            {
                return null;
            }

            // Total weight on the skirt bones, normalised by the vertex's four weights.
            var skirtWeight = new float[vertexCount];
            for (var v = 0; v < vertexCount; v++)
            {
                var w = weights[v];
                var total = w.weight0 + w.weight1 + w.weight2 + w.weight3;
                if (total <= 0f)
                {
                    continue;
                }

                var skirt = 0f;
                if (w.boneIndex0 >= 0 && w.boneIndex0 < isSkirtBone.Length && isSkirtBone[w.boneIndex0]) skirt += w.weight0;
                if (w.boneIndex1 >= 0 && w.boneIndex1 < isSkirtBone.Length && isSkirtBone[w.boneIndex1]) skirt += w.weight1;
                if (w.boneIndex2 >= 0 && w.boneIndex2 < isSkirtBone.Length && isSkirtBone[w.boneIndex2]) skirt += w.weight2;
                if (w.boneIndex3 >= 0 && w.boneIndex3 < isSkirtBone.Length && isSkirtBone[w.boneIndex3]) skirt += w.weight3;
                skirtWeight[v] = skirt / total;
            }

            // The sub-mesh with the most triangles whose three vertices are all skirt vertices.
            var submeshCount = mesh.subMeshCount;
            var bestSubmesh = -1;
            var bestCount = 0;
            for (var s = 0; s < submeshCount; s++)
            {
                var tris = mesh.GetTriangles(s);
                var count = 0;
                for (var t = 0; t + 2 < tris.Length; t += 3)
                {
                    if (skirtWeight[tris[t]] >= MinimumSkirtWeight &&
                        skirtWeight[tris[t + 1]] >= MinimumSkirtWeight &&
                        skirtWeight[tris[t + 2]] >= MinimumSkirtWeight)
                    {
                        count++;
                    }
                }

                if (count > bestCount)
                {
                    bestCount = count;
                    bestSubmesh = s;
                }
            }

            if (bestSubmesh < 0)
            {
                return null;
            }

            var submeshTriangles = mesh.GetTriangles(bestSubmesh);
            var selected = new List<int>();
            for (var t = 0; t + 2 < submeshTriangles.Length; t += 3)
            {
                var a = submeshTriangles[t];
                var b = submeshTriangles[t + 1];
                var c = submeshTriangles[t + 2];
                if (skirtWeight[a] >= MinimumSkirtWeight && skirtWeight[b] >= MinimumSkirtWeight && skirtWeight[c] >= MinimumSkirtWeight)
                {
                    selected.Add(a);
                    selected.Add(b);
                    selected.Add(c);
                }
            }

            var submeshVertexSet = new HashSet<int>(submeshTriangles);
            var vertexSet = new SortedSet<int>(selected);
            var vertices = vertexSet.ToArray();

            // Every bone that carries weight on the selected vertices (skirt bones and any other bone
            // the skirt is bound to, such as the hips at the waistband).
            var influenceVertices = new Dictionary<string, int>();
            var influenceWeight = new Dictionary<string, float>();
            foreach (var v in vertices)
            {
                var w = weights[v];
                AddInfluence(bones, w.boneIndex0, w.weight0, influenceVertices, influenceWeight);
                AddInfluence(bones, w.boneIndex1, w.weight1, influenceVertices, influenceWeight);
                AddInfluence(bones, w.boneIndex2, w.weight2, influenceVertices, influenceWeight);
                AddInfluence(bones, w.boneIndex3, w.weight3, influenceVertices, influenceWeight);
            }

            var influences = influenceVertices.Keys
                .OrderByDescending(name => influenceVertices[name])
                .ThenBy(name => name, StringComparer.Ordinal)
                .Select(name => new BoneInfluence { bone = name, vertices = influenceVertices[name], weight = influenceWeight[name] })
                .ToArray();

            var material = renderer.sharedMaterials != null && bestSubmesh < renderer.sharedMaterials.Length ? renderer.sharedMaterials[bestSubmesh] : null;
            var path = TransformPath(renderer.transform);

            return new SkirtInfo
            {
                rendererName = renderer.name,
                rendererPath = path,
                renderer = renderer,
                meshName = mesh.name,
                submeshCount = submeshCount,
                submeshIndex = bestSubmesh,
                materialName = material != null ? material.name : string.Empty,
                meshVertexCount = vertexCount,
                submeshVertexCount = submeshVertexSet.Count,
                submeshTriangleCount = submeshTriangles.Length / 3,
                skirtVertexCount = vertices.Length,
                skirtTriangleCount = selected.Count / 3,
                bindPoseCount = mesh.bindposes != null ? mesh.bindposes.Length : 0,
                boneCount = bones.Length,
                skirtBones = skirtBones.OrderBy(name => name, StringComparer.Ordinal).ToArray(),
                influences = influences,
                triangles = selected.ToArray(),
                vertices = vertices,
            };
        }

        private static string TransformPath(Transform transform)
        {
            var names = new List<string>();
            for (var t = transform; t != null; t = t.parent)
            {
                names.Add(t.name);
            }

            names.Reverse();
            return string.Join("/", names);
        }

        private static void AddInfluence(Transform[] bones, int index, float weight, Dictionary<string, int> counts, Dictionary<string, float> weights)
        {
            if (weight <= 0f || index < 0 || index >= bones.Length || bones[index] == null)
            {
                return;
            }

            var name = bones[index].name;
            counts[name] = counts.TryGetValue(name, out var count) ? count + 1 : 1;
            weights[name] = weights.TryGetValue(name, out var total) ? total + weight : weight;
        }

        /// <summary>
        /// Cuts the skirt triangles out of the renderer's mesh into a stand-alone mesh that keeps the
        /// source's skin weights and bind poses (the same bone array and <c>bindposes</c> as the source
        /// renderer, so it skins with that renderer's bones and transform).
        /// </summary>
        public static Mesh BuildSkirtMesh(SkinnedMeshRenderer renderer, SkirtInfo info)
        {
            var source = renderer.sharedMesh;
            var vertices = source.vertices;
            var normals = source.normals;
            var tangents = source.tangents;
            var uv = source.uv;
            var boneWeights = source.boneWeights;
            var count = info.vertices.Length;

            var remap = new int[vertices.Length];
            for (var v = 0; v < remap.Length; v++)
            {
                remap[v] = -1;
            }

            var skirtVertices = new Vector3[count];
            var skirtNormals = normals != null && normals.Length == vertices.Length ? new Vector3[count] : null;
            var skirtTangents = tangents != null && tangents.Length == vertices.Length ? new Vector4[count] : null;
            var skirtUv = uv != null && uv.Length == vertices.Length ? new Vector2[count] : null;
            var skirtWeights = boneWeights != null && boneWeights.Length == vertices.Length ? new BoneWeight[count] : null;
            for (var i = 0; i < count; i++)
            {
                var v = info.vertices[i];
                remap[v] = i;
                skirtVertices[i] = vertices[v];
                if (skirtNormals != null) skirtNormals[i] = normals[v];
                if (skirtTangents != null) skirtTangents[i] = tangents[v];
                if (skirtUv != null) skirtUv[i] = uv[v];
                if (skirtWeights != null) skirtWeights[i] = boneWeights[v];
            }

            var skirtTriangles = new int[info.triangles.Length];
            for (var t = 0; t < skirtTriangles.Length; t++)
            {
                skirtTriangles[t] = remap[info.triangles[t]];
                if (skirtTriangles[t] < 0)
                {
                    throw new InvalidOperationException("the skirt triangle references a vertex outside the skirt vertex list");
                }
            }

            var mesh = new Mesh { name = source.name + "_skirt" };
            mesh.vertices = skirtVertices;
            if (skirtNormals != null) mesh.normals = skirtNormals;
            if (skirtTangents != null) mesh.tangents = skirtTangents;
            if (skirtUv != null) mesh.uv = skirtUv;
            if (skirtWeights != null) mesh.boneWeights = skirtWeights;
            mesh.bindposes = source.bindposes;
            mesh.subMeshCount = 1;
            mesh.SetTriangles(skirtTriangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Loads a VRM fixture with the same adapter options the validation harness uses.</summary>
        public static Vrm10Instance LoadCharacter(string vrmPath)
        {
            return Vrm10.LoadPathAsync(vrmPath, true, ControlRigGenerationOption.None).GetAwaiter().GetResult();
        }

        /// <summary>Batch-mode entry point: load the fixture, report the skirt, write <c>skirt-lookup.json</c>.</summary>
        public static void Run()
        {
            try
            {
                var code = RunInner();
                EditorApplication.Exit(code);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                Console.WriteLine("SKIRT-LOOKUP FAILED: " + exception);
                EditorApplication.Exit(2);
            }
        }

        private static int RunInner()
        {
            var options = ParseOptions(Environment.GetCommandLineArgs());
            var projectPath = Path.GetDirectoryName(Application.dataPath);
            var repoRoot = Path.GetFullPath(Path.Combine(projectPath, "..", ".."));
            var vrmPath = options.TryGetValue("-vcVrm", out var vrmOption)
                ? Path.GetFullPath(vrmOption)
                : Path.Combine(repoRoot, "fixtures", "humanis-default", "humanis-default.vrm");
            var outDirectory = options.TryGetValue("-vcOut", out var outOption)
                ? Path.GetFullPath(outOption)
                : Path.Combine(projectPath, "Logs");
            Directory.CreateDirectory(outDirectory);

            if (!File.Exists(vrmPath))
            {
                Console.WriteLine("SKIRT-LOOKUP vrm not found: " + vrmPath);
                return 2;
            }

            var instance = LoadCharacter(vrmPath);
            if (instance == null)
            {
                Console.WriteLine("SKIRT-LOOKUP UniVRM returned no Vrm10Instance for " + vrmPath);
                return 2;
            }

            try
            {
                instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var renderers = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                var info = Find(renderers);
                if (info == null)
                {
                    Console.WriteLine("SKIRT-LOOKUP no skirt-weighted triangles found on " + vrmPath);
                    return 1;
                }

                Console.WriteLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "SKIRT-LOOKUP mesh {0} ({1} vertices) submesh {2}/{3} material {4}: {5} vertices, {6} triangles; skirt {7} vertices, {8} triangles; {9} skirt-named bones of {10} bind poses / {11} bones; renderer {12}",
                    info.meshName,
                    info.meshVertexCount,
                    info.submeshIndex,
                    info.submeshCount,
                    info.materialName,
                    info.submeshVertexCount,
                    info.submeshTriangleCount,
                    info.skirtVertexCount,
                    info.skirtTriangleCount,
                    info.skirtBones.Length,
                    info.bindPoseCount,
                    info.boneCount,
                    info.rendererName));
                foreach (var influence in info.influences)
                {
                    Console.WriteLine(string.Format(
                        CultureInfo.InvariantCulture,
                        "  bone {0}: {1} skirt vertices, weight sum {2:0.000}",
                        influence.bone,
                        influence.vertices,
                        influence.weight));
                }

                var skirtMesh = BuildSkirtMesh(info.renderer, info);
                var vertices = skirtMesh.vertexCount;
                var triangles = skirtMesh.triangles.Length / 3;
                var bindPoses = skirtMesh.bindposes.Length;
                var weights = skirtMesh.boneWeights.Length;
                var meshOk = vertices == info.skirtVertexCount && triangles == info.skirtTriangleCount && bindPoses == info.bindPoseCount && weights == info.skirtVertexCount;
                Console.WriteLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "SKIRT-LOOKUP skirt mesh {0}: {1} vertices, {2} triangles, {3} bind poses, {4} bone weights, ok {5}",
                    skirtMesh.name,
                    vertices,
                    triangles,
                    bindPoses,
                    weights,
                    meshOk));

                info.renderer = null;
                var reportPath = Path.Combine(outDirectory, "skirt-lookup.json");
                File.WriteAllText(reportPath, JsonUtility.ToJson(info, true));
                Console.WriteLine("SKIRT-LOOKUP report: " + reportPath);
                UnityEngine.Object.DestroyImmediate(skirtMesh);

                return meshOk ? 0 : 1;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance.gameObject);
            }
        }

        private static Dictionary<string, string> ParseOptions(string[] args)
        {
            var options = new Dictionary<string, string>();
            for (var i = 0; i + 1 < args.Length; i++)
            {
                if (args[i].StartsWith("-vc", StringComparison.Ordinal))
                {
                    options[args[i]] = args[i + 1];
                }
            }

            return options;
        }
    }
}
