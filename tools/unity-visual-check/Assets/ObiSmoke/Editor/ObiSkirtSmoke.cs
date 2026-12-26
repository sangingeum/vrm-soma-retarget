// Local-only smoke for the Obi cloth solver: compiled only when OBI_PRESENT is defined.
//
// Obi is a paid Unity Asset Store package and is not part of this repository. Drop a licensed
// Obi 7.2 install under Assets/Obi and define OBI_PRESENT (see the README, "Obi cloth (local, not
// distributed)") and this entry point appears; in a clean checkout without Obi it compiles to
// nothing and no committed code references an Obi type.
#if OBI_PRESENT
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UniVRM10;
using Obi;

namespace UnityVisualCheck.Editor
{
    /// <summary>
    /// Headless smoke for the Obi skinned-cloth solver on humanis-default's skirt.
    ///
    ///   Unity -batchmode -projectPath tools/unity-visual-check \
    ///     -executeMethod UnityVisualCheck.Editor.ObiSkirtSmoke.Run [-vcData dir] [-vcOut dir] [-vcFrames n]
    ///
    /// Loads the fixture the way the validation harness does, finds the skirt triangles with
    /// <see cref="SkirtLookup"/>, cuts them into a stand-alone skinned mesh, generates an
    /// <c>ObiSkinnedClothBlueprint</c> from it and drives an <c>ObiSolver</c> + <c>ObiSkinnedCloth</c> +
    /// <c>ObiSkinnedClothRenderer</c> through the walk clip's first frames: apply the clip pose, step
    /// the solver at 1/30 s, read the cloth particle positions. It exits 0 when the solver ran
    /// without an exception, created particles, and the cloth moved with the character (a checksum
    /// of the particle positions per frame is written together with the report); 1 when an assertion
    /// failed and 2 when the smoke itself could not run.
    /// </summary>
    public static class ObiSkirtSmoke
    {
        private const ulong FnvOffset = 14695981039346656037UL;
        private const ulong FnvPrime = 1099511628211UL;
        private const float MinimumClothTravelM = 0.001f;

        [Serializable]
        public class SmokeReport
        {
            public string kind;
            public string unityVersion;
            public string character;
            public string clipName;
            public string backend;
            public bool isPlaying;
            public bool supportsComputeShaders;
            public int frameCount;
            public float stepSeconds;
            public int skirtVertices;
            public int skirtTriangles;
            public int blueprintParticleCount;
            public int blueprintActiveParticleCount;
            public int solverParticleCapacity;
            public bool clothLoaded;
            public bool solverInitialized;
            public bool renderSystemRegistered;
            public float characterHipsTravelM;
            public float maxClothDisplacementM;
            public float maxFrameDeltaM;
            public string[] frameChecksums;
            public string cumulativeChecksum;
            public bool ok;
            public string[] failures;
        }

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
                Console.WriteLine("OBI-SKIRT-SMOKE FAILED: " + exception);
                EditorApplication.Exit(2);
            }
        }

        private static int RunInner()
        {
            var options = ParseOptions(Environment.GetCommandLineArgs());
            var projectPath = Path.GetDirectoryName(Application.dataPath);
            var repoRoot = Path.GetFullPath(Path.Combine(projectPath, "..", ".."));
            var dataDirectory = options.TryGetValue("-vcData", out var dataOption)
                ? Path.GetFullPath(dataOption)
                : Path.Combine(projectPath, "Assets", "VisualCheckDataDemo");
            var outDirectory = options.TryGetValue("-vcOut", out var outOption)
                ? Path.GetFullPath(outOption)
                : Path.Combine(projectPath, "Logs");
            var requestedFrames = options.TryGetValue("-vcFrames", out var framesOption)
                ? int.Parse(framesOption, CultureInfo.InvariantCulture)
                : 15;
            Directory.CreateDirectory(outDirectory);

            var character = "humanis-default";
            var expectedPath = Path.Combine(dataDirectory, character + ".expected.json");
            var vrmaPath = Path.Combine(dataDirectory, character + ".vrma");
            var expected = ExpectedClipData.Load(expectedPath);
            var clip = VrmaClipData.Load(vrmaPath);
            var vrmPath = Path.Combine(repoRoot, expected.vrm);

            var report = new SmokeReport
            {
                kind = "obi-skirt-smoke",
                unityVersion = Application.unityVersion,
                character = character,
                clipName = expected.clipName,
                isPlaying = Application.isPlaying,
                supportsComputeShaders = SystemInfo.supportsComputeShaders,
                frameCount = Mathf.Min(requestedFrames, expected.frameCount),
                stepSeconds = 1f / expected.fps,
                frameChecksums = new string[0],
                failures = new string[0],
            };
            var failures = new List<string>();
            var crashed = false;

            Vrm10Instance instance = null;
            GameObject solverGo = null;
            GameObject clothGo = null;
            ObiSkinnedCloth cloth = null;
            ObiSkinnedClothBlueprint blueprint = null;
            Mesh skirtMesh = null;

            try
            {
                if (!File.Exists(vrmPath))
                {
                    throw new FileNotFoundException("fixture not found: " + vrmPath, vrmPath);
                }

                if (!File.Exists(expectedPath) || !File.Exists(vrmaPath))
                {
                    throw new FileNotFoundException("clip data not found in " + dataDirectory);
                }

                // The sample mesh needs at least two frames of motion to show the cloth moving.
                if (report.frameCount < 2)
                {
                    report.frameCount = Mathf.Min(2, expected.frameCount);
                }

                instance = SkirtLookup.LoadCharacter(vrmPath);
                if (instance == null)
                {
                    throw new InvalidOperationException("UniVRM returned no Vrm10Instance for " + vrmPath);
                }

                instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

                var renderers = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                var skirt = SkirtLookup.Find(renderers);
                if (skirt == null)
                {
                    throw new InvalidOperationException("no skirt-weighted triangles found on " + vrmPath);
                }

                report.skirtVertices = skirt.skirtVertexCount;
                report.skirtTriangles = skirt.skirtTriangleCount;
                Console.WriteLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "OBI-SKIRT-SMOKE skirt: mesh {0} submesh {1} material {2}, {3} vertices, {4} triangles",
                    skirt.meshName,
                    skirt.submeshIndex,
                    skirt.materialName,
                    skirt.skirtVertexCount,
                    skirt.skirtTriangleCount));

                // Humanoid bones at the rest pose, the same mapping the validation harness uses.
                var humanoid = instance.Humanoid;
                if (humanoid == null)
                {
                    throw new InvalidOperationException("the loaded instance has no humanoid component");
                }

                var bones = new Transform[expected.jointCount];
                var restRotation = new Quaternion[expected.jointCount];
                var nodeOfJoint = new int[expected.jointCount];
                for (var i = 0; i < expected.jointCount; i++)
                {
                    if (VrmBoneNames.TryGet(expected.joints[i], out var bodyBone))
                    {
                        bones[i] = humanoid.GetBoneTransform(bodyBone);
                    }

                    if (bones[i] != null)
                    {
                        restRotation[i] = bones[i].rotation;
                    }

                    nodeOfJoint[i] = clip.TryGetNode(expected.joints[i], out var node) ? node : -1;
                }

                var hips = expected.IndexOfJoint("hips");
                if (hips < 0 || bones[hips] == null)
                {
                    throw new InvalidOperationException("the hips bone was not found on the loaded rig");
                }

                // The cloth mesh: the skirt triangles in a stand-alone mesh bound to the source's bones.
                skirtMesh = SkirtLookup.BuildSkirtMesh(skirt.renderer, skirt);

                solverGo = new GameObject("ObiSkirtSmokeSolver");
                var solver = solverGo.AddComponent<ObiSolver>();
                solver.simulateWhenInvisible = true;

                // The cloth object sits under the solver (an actor finds the first solver up its
                // hierarchy) and takes the source renderer's world transform, because the skirt
                // mesh carries the source's bind poses.
                clothGo = new GameObject("SkirtCloth");
                clothGo.transform.SetParent(solverGo.transform, false);
                clothGo.transform.SetPositionAndRotation(skirt.renderer.transform.position, skirt.renderer.transform.rotation);
                clothGo.transform.localScale = skirt.renderer.transform.lossyScale;

                var smr = clothGo.AddComponent<SkinnedMeshRenderer>();
                smr.sharedMesh = skirtMesh;
                smr.bones = skirt.renderer.bones;
                smr.rootBone = skirt.renderer.rootBone;
                smr.sharedMaterials = new[] { skirt.renderer.sharedMaterials[skirt.submeshIndex] };

                cloth = clothGo.AddComponent<ObiSkinnedCloth>();

                blueprint = ScriptableObject.CreateInstance<ObiSkinnedClothBlueprint>();
                blueprint.name = "ObiSkirtSmokeBlueprint";
                blueprint.inputMesh = skirtMesh;
                blueprint.scale = Vector3.one;
                blueprint.rotation = Quaternion.identity;
                blueprint.vertexWeldDistance = 0.0001f;
                blueprint.minimumParticleSize = 0f;
                blueprint.GenerateImmediate();

                report.blueprintParticleCount = blueprint.particleCount;
                report.blueprintActiveParticleCount = blueprint.activeParticleCount;

                // Assigning the blueprint adds the actor to its solver and loads its particles.
                cloth.skinnedClothBlueprint = blueprint;

                // In a batch-mode edit-mode session Unity does not call Awake on the collision-world
                // game object the Burst solver creates on first initialisation, so its grid is never
                // allocated; initialise it by hand and register it with the collider world, as the
                // play-mode Update / LateUpdate loop would.
                var burstColliderWorld = UnityEngine.Object.FindAnyObjectByType<BurstColliderWorld>();
                var colliderWorld = ObiColliderWorld.GetInstance();
                if (burstColliderWorld != null && (colliderWorld.implementations == null || !colliderWorld.implementations.Contains(burstColliderWorld)))
                {
                    burstColliderWorld.Awake();
                }

                colliderWorld.SetDirty();
                colliderWorld.UpdateWorld(0f);

                // The renderer registers the render system that pushes the animated skeleton onto the
                // skin constraint targets on every solver step (the skinning of the cloth).
                var clothRenderer = clothGo.AddComponent<ObiSkinnedClothRenderer>();

                report.backend = solver.backendType.ToString();
                report.solverInitialized = solver.initialized;
                report.clothLoaded = cloth.isLoaded;
                report.renderSystemRegistered = solver.GetRenderSystem(Oni.RenderingSystemType.SkinnedCloth) != null;

                // Build the render system's batches (skinmap, mesh and skeleton data) once before the loop.
                solver.Render(0f);

                if (!cloth.isLoaded)
                {
                    failures.Add("the cloth actor was not loaded into the solver (cloth.isLoaded is false)");
                }

                if (!report.renderSystemRegistered)
                {
                    failures.Add("no skinned cloth render system is registered (the skin targets would not follow the skeleton)");
                }

                if (report.blueprintActiveParticleCount <= 0)
                {
                    failures.Add("the blueprint generated no active particles");
                }

                report.solverParticleCapacity = solver.positions.count;

                var sampleCount = blueprint.activeParticleCount;
                var firstPositions = new Vector3[sampleCount];
                var previousPositions = new Vector3[sampleCount];
                var hasPrevious = false;
                var frameChecksums = new List<string>();
                var cumulative = FnvOffset;
                var hipsFirst = bones[hips].position;
                var maxHipsTravel = 0f;
                var maxClothDisplacement = 0f;
                var maxFrameDelta = 0f;

                for (var frame = 0; frame < report.frameCount; frame++)
                {
                    var clipWorld = clip.WorldRotations(frame);
                    ApplyFrame(clipWorld, clip.RestWorldRotations, expected, bones, nodeOfJoint, hips, restRotation, clip.RootTranslation(frame));

                    maxHipsTravel = Mathf.Max(maxHipsTravel, Vector3.Distance(bones[hips].position, hipsFirst));

                    solver.StartSimulation(report.stepSeconds, 1);
                    solver.CompleteSimulation();

                    var frameHash = FnvOffset;
                    for (var i = 0; i < sampleCount; i++)
                    {
                        var solverIndex = cloth.solverIndices[i];
                        var position = solver.positions[solverIndex];
                        var p = new Vector3(position.x, position.y, position.z);
                        frameHash = HashFloat(frameHash, p.x);
                        frameHash = HashFloat(frameHash, p.y);
                        frameHash = HashFloat(frameHash, p.z);

                        if (frame == 0)
                        {
                            firstPositions[i] = p;
                        }
                        else
                        {
                            maxClothDisplacement = Mathf.Max(maxClothDisplacement, Vector3.Distance(p, firstPositions[i]));
                        }

                        if (hasPrevious)
                        {
                            maxFrameDelta = Mathf.Max(maxFrameDelta, Vector3.Distance(p, previousPositions[i]));
                        }

                        previousPositions[i] = p;
                    }

                    hasPrevious = true;
                    frameChecksums.Add(frameHash.ToString("x16", CultureInfo.InvariantCulture));
                    cumulative = HashUInt64(cumulative, frameHash);
                }

                report.characterHipsTravelM = maxHipsTravel;
                report.maxClothDisplacementM = maxClothDisplacement;
                report.maxFrameDeltaM = maxFrameDelta;
                report.frameChecksums = frameChecksums.ToArray();
                report.cumulativeChecksum = cumulative.ToString("x16", CultureInfo.InvariantCulture);

                if (!(report.frameCount >= 2))
                {
                    failures.Add("fewer than two frames were simulated");
                }

                if (!(report.blueprintParticleCount > 0))
                {
                    failures.Add("the blueprint has no particles");
                }

                if (!crashed && !(maxClothDisplacement >= MinimumClothTravelM))
                {
                    failures.Add(string.Format(
                        CultureInfo.InvariantCulture,
                        "the cloth moved only {0:0.000000} m from frame 0 (the bar is {1:0.000} m); it did not follow the character",
                        maxClothDisplacement,
                        MinimumClothTravelM));
                }

                if (!crashed && !(maxHipsTravel >= MinimumClothTravelM))
                {
                    failures.Add(string.Format(
                        CultureInfo.InvariantCulture,
                        "the character's hips moved only {0:0.000000} m; the clip frame application did not move the character",
                        maxHipsTravel));
                }

                if (frameChecksums.Distinct().Count() < 2)
                {
                    failures.Add("every frame has the same position checksum; the cloth did not change over the frames");
                }
            }
            catch (Exception exception)
            {
                crashed = true;
                failures.Add(exception.GetType().Name + ": " + exception.Message);
                Debug.LogException(exception);
            }
            finally
            {
                if (clothGo != null)
                {
                    UnityEngine.Object.DestroyImmediate(clothGo);
                }

                if (solverGo != null)
                {
                    UnityEngine.Object.DestroyImmediate(solverGo);
                }

                if (blueprint != null)
                {
                    UnityEngine.Object.DestroyImmediate(blueprint);
                }

                if (skirtMesh != null)
                {
                    UnityEngine.Object.DestroyImmediate(skirtMesh);
                }

                if (instance != null)
                {
                    UnityEngine.Object.DestroyImmediate(instance.gameObject);
                }
            }

            report.failures = failures.ToArray();
            report.ok = failures.Count == 0;

            var reportPath = Path.Combine(outDirectory, "obi-skirt-smoke.json");
            File.WriteAllText(reportPath, JsonUtility.ToJson(report, true));
            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "OBI-SKIRT-SMOKE {0}: particles {1} (active {2}), frames {3} at {4:0.0000} s, backend {5}, cloth loaded {6}, render system {7}, hips travel {8:0.000000} m, cloth travel {9:0.000000} m, max frame delta {10:0.000000} m, checksum {11}",
                report.ok ? "OK" : "FAILED",
                report.blueprintParticleCount,
                report.blueprintActiveParticleCount,
                report.frameCount,
                report.stepSeconds,
                report.backend,
                report.clothLoaded,
                report.renderSystemRegistered,
                report.characterHipsTravelM,
                report.maxClothDisplacementM,
                report.maxFrameDeltaM,
                report.cumulativeChecksum));
            foreach (var failure in failures)
            {
                Console.WriteLine("  failure: " + failure);
            }

            Console.WriteLine("OBI-SKIRT-SMOKE report: " + reportPath);
            return report.ok ? 0 : (crashed ? 2 : 1);
        }

        // The same rest-normalised world delta the validation harness applies (VisualCheckHarness.ApplyFrame
        // is internal to the UnityVisualCheck.Editor assembly, which this local assembly only references).
        private static void ApplyFrame(
            Quaternion[] world,
            Quaternion[] restWorld,
            ExpectedClipData expected,
            Transform[] bones,
            int[] nodeOfJoint,
            int hips,
            Quaternion[] restRotation,
            Vector3 rootTranslation)
        {
            for (var i = 0; i < expected.jointCount; i++)
            {
                if (bones[i] == null || nodeOfJoint[i] < 0)
                {
                    continue;
                }

                var node = nodeOfJoint[i];
                var delta = world[node] * Quaternion.Inverse(restWorld[node]);
                bones[i].rotation = Mirroring.Rotation(delta) * restRotation[i];
            }

            if (hips >= 0 && bones[hips] != null)
            {
                bones[hips].position = Mirroring.Position(rootTranslation);
            }
        }

        private static ulong HashFloat(ulong hash, float value)
        {
            // 0.01 mm quantisation: the checksum reacts to a real particle move, not to float noise.
            var quantised = (int)Math.Round(value * 100000.0);
            return HashUInt32(hash, (uint)quantised);
        }

        private static ulong HashUInt32(ulong hash, uint value)
        {
            unchecked
            {
                for (var b = 0; b < 4; b++)
                {
                    hash ^= (value >> (8 * b)) & 0xFFu;
                    hash *= FnvPrime;
                }
            }

            return hash;
        }

        private static ulong HashUInt64(ulong hash, ulong value)
        {
            unchecked
            {
                hash ^= (uint)(value & 0xFFFFFFFFu);
                hash *= FnvPrime;
                hash ^= (uint)(value >> 32);
                hash *= FnvPrime;
            }

            return hash;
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
#endif
