using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UniVRM10;

namespace UnityVisualCheck.Editor
{
    /// <summary>
    /// Batch-mode entry point that renders every frame of a clip as a PNG sequence:
    ///
    ///   Unity -batchmode -projectPath tools/unity-visual-check \
    ///     -executeMethod UnityVisualCheck.Editor.Sequence.Run \
    ///     -vcData Assets/VisualCheckDataDemo -vcOut /tmp/demo-frames -vcShader standard
    ///
    /// For every <c>&lt;character&gt;.expected.json</c> in the data directory the harness loads the VRM
    /// fixture, applies <c>&lt;character&gt;.vrma</c> frame by frame onto the humanoid bones, snapshots the
    /// baked skinned meshes with the VRM's own materials (MToon / MToon10) or with the converted
    /// material set selected by <c>-vcShader</c> (see <see cref="ShaderVariants"/>; default
    /// <c>mtoon</c>, the VRM's own materials) and renders each frame
    /// through a camera that follows the character along the walk axis. The demo look is a key
    /// directional light with soft shadows, a cool fill, trilight ambient, a neutral grey backdrop
    /// and a studio floor with stripes whose pitch divides the clip's travel so the sequence loops
    /// seamlessly. Output is 1920 x 1080 by default, MSAA 4x, linear colour space.
    /// </summary>
    public static class Sequence
    {
        public const int DefaultWidth = 1920;
        public const int DefaultHeight = 1080;
        public const float VerticalFov = 30f;
        public const float TargetHeight = 0.98f;
        public const float CameraDistance = 4.4f;
        public const float BorderMargin = 0.02f;
        public const float StripePitchTarget = 0.35f;

        // Studio light intensities (the second-round look: the key light is lower so white cloth
        // keeps its folds instead of clipping to white; the fill is unchanged).
        public const float KeyLightIntensity = 0.8f;
        public const float FillLightIntensity = 0.35f;

        /// <summary>Direction from the camera target towards the camera (front-right three-quarter view).</summary>
        public static readonly Vector3 CameraDirection = new Vector3(0.80f, 0.10f, 0.60f).normalized;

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
                Console.WriteLine("SEQUENCE FAILED: " + exception);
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
            var outputDirectory = options.TryGetValue("-vcOut", out var outOption)
                ? Path.GetFullPath(outOption)
                : Path.Combine(Path.GetTempPath(), "vrm-soma-retarget-demo-frames");
            var every = Math.Max(1, ParseInt(options, "-vcEvery", 1));
            var width = Math.Max(64, ParseInt(options, "-vcWidth", DefaultWidth));
            var height = Math.Max(64, ParseInt(options, "-vcHeight", DefaultHeight));
            var shadows = !options.TryGetValue("-vcShadows", out var shadowOption)
                || !string.Equals(shadowOption, "off", StringComparison.OrdinalIgnoreCase);
            var linear = !options.TryGetValue("-vcColorSpace", out var colorOption)
                || !string.Equals(colorOption, "gamma", StringComparison.OrdinalIgnoreCase);
            var only = options.TryGetValue("-vcCharacter", out var characterOption) ? characterOption : null;
            var stripes = !options.TryGetValue("-vcStripes", out var stripesOption)
                || !string.Equals(stripesOption, "off", StringComparison.OrdinalIgnoreCase);
            var shaderVariant = options.TryGetValue("-vcShader", out var shaderOption)
                ? shaderOption.Trim().ToLowerInvariant()
                : ShaderVariants.MToon;
            if (!ShaderVariants.IsKnown(shaderVariant))
            {
                Console.WriteLine("unknown -vcShader '" + shaderOption + "'; expected one of: " + string.Join(", ", ShaderVariants.All));
                return 2;
            }

            Directory.CreateDirectory(outputDirectory);
            Console.WriteLine("shader variant: " + shaderVariant);

            var expectedFiles = Directory.GetFiles(dataDirectory, "*.expected.json");
            Array.Sort(expectedFiles, StringComparer.Ordinal);
            if (only != null)
            {
                var names = only.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).ToArray();
                expectedFiles = expectedFiles
                    .Where(f => names.Contains(Path.GetFileName(f).Replace(".expected.json", string.Empty), StringComparer.Ordinal))
                    .ToArray();
            }

            if (expectedFiles.Length == 0)
            {
                Console.WriteLine("no *.expected.json in " + dataDirectory);
                return 2;
            }

            if (linear)
            {
                PlayerSettings.colorSpace = ColorSpace.Linear;
            }

            ConfigureQuality(shadows);

            var stage = VisualCheckStage.Create(width, height, 20f);
            ConfigureLook(stage, shadows);

            var characters = new List<SequenceCharacterReport>();
            var failures = new List<string>();
            foreach (var expectedFile in expectedFiles)
            {
                var characterName = Path.GetFileName(expectedFile).Replace(".expected.json", string.Empty);
                try
                {
                    var character = RunCharacter(
                        characterName,
                        expectedFile,
                        Path.Combine(dataDirectory, characterName + ".vrma"),
                        stage,
                        outputDirectory,
                        repoRoot,
                        every,
                        stripes,
                        shaderVariant,
                        failures);
                    characters.Add(character);
                }
                catch (Exception exception)
                {
                    failures.Add(characterName + ": " + exception.Message);
                    Debug.LogException(exception);
                    Console.WriteLine("SEQUENCE " + characterName + " FAILED: " + exception);
                }
            }

            var first = ExpectedClipData.Load(expectedFiles[0]);
            var report = new SequenceReport
            {
                kind = "unity-visual-check-sequence-report",
                unityVersion = Application.unityVersion,
                platform = Application.platform.ToString(),
                graphicsDeviceName = SystemInfo.graphicsDeviceName,
                graphicsDeviceType = SystemInfo.graphicsDeviceType.ToString(),
                colorSpace = PlayerSettings.colorSpace.ToString(),
                imageWidth = width,
                imageHeight = height,
                antiAliasing = 4,
                fps = first.fps,
                frameCount = first.frameCount,
                every = every,
                camera = string.Format(
                    CultureInfo.InvariantCulture,
                    "perspective, {0} deg vertical FOV, follows the root along +Z at height {1:0.00} m, offset direction ({2:0.00}, {3:0.00}, {4:0.00}) x {5:0.00} m (front-right three-quarter view)",
                    VerticalFov,
                    TargetHeight,
                    CameraDirection.x,
                    CameraDirection.y,
                    CameraDirection.z,
                    CameraDistance),
                lighting = shadows
                    ? string.Format(CultureInfo.InvariantCulture, "key directional light with soft shadows (strength 0.55, intensity {0:0.00}) and a cool fill directional light without shadows (intensity {1:0.00}); trilight ambient", KeyLightIntensity, FillLightIntensity)
                    : string.Format(CultureInfo.InvariantCulture, "key and fill directional lights without shadows (intensities {0:0.00} and {1:0.00}); trilight ambient", KeyLightIntensity, FillLightIntensity),
                shaderVariant = shaderVariant,
                materials = ShaderVariants.Describe(shaderVariant),
                mtoonLook = shaderVariant == ShaderVariants.MToon ? MToonLook.DescribePolicy() : string.Empty,
                floor = stripes
                    ? "flat floor with darker stripe bands whose pitch divides the clip's travel (the stripe pattern repeats at the loop point)"
                    : "plain flat floor",
                shadowQuality = shadows ? "soft directional shadows" : "off",
                characters = characters.ToArray(),
                failures = failures.ToArray(),
            };
            var reportPath = Path.Combine(outputDirectory, "sequence-report.json");
            File.WriteAllText(reportPath, JsonUtility.ToJson(report, true));
            Console.WriteLine("sequence report: " + reportPath);
            if (failures.Count > 0)
            {
                Console.WriteLine("SEQUENCE FAILURES: " + failures.Count);
                foreach (var failure in failures)
                {
                    Console.WriteLine("  " + failure);
                }

                return 1;
            }

            Console.WriteLine("SEQUENCE OK: " + characters.Count + " characters");
            return 0;
        }

        private static void ConfigureQuality(bool shadows)
        {
            QualitySettings.shadows = shadows ? ShadowQuality.All : ShadowQuality.Disable;
            QualitySettings.shadowResolution = ShadowResolution.High;
            QualitySettings.shadowDistance = 12f;
            QualitySettings.shadowCascades = 1;
            QualitySettings.shadowProjection = ShadowProjection.StableFit;
            QualitySettings.antiAliasing = 0;
        }

        private static void ConfigureLook(VisualCheckStage stage, bool shadows)
        {
            stage.Camera.backgroundColor = new Color(0.34f, 0.36f, 0.39f, 1f);
            stage.Camera.clearFlags = CameraClearFlags.SolidColor;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.58f, 0.62f, 0.68f);
            RenderSettings.ambientEquatorColor = new Color(0.42f, 0.45f, 0.50f);
            RenderSettings.ambientGroundColor = new Color(0.24f, 0.26f, 0.29f);
            RenderSettings.fog = false;
            RenderSettings.reflectionIntensity = 0f;

            var key = GameObject.Find("KeyLight");
            if (key != null)
            {
                var light = key.GetComponent<Light>();
                light.color = new Color(1.0f, 0.96f, 0.89f);
                light.intensity = KeyLightIntensity;
                light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
                light.shadowStrength = 0.55f;
                light.shadowBias = 0.02f;
                light.shadowNormalBias = 0.2f;
                key.transform.rotation = Quaternion.LookRotation(new Vector3(-0.80f, -0.62f, -0.15f).normalized, Vector3.up);
            }

            var fill = GameObject.Find("FillLight");
            if (fill != null)
            {
                var light = fill.GetComponent<Light>();
                light.color = new Color(0.80f, 0.87f, 1.0f);
                light.intensity = FillLightIntensity;
                light.shadows = LightShadows.None;
                fill.transform.rotation = Quaternion.LookRotation(new Vector3(0.55f, -0.25f, -0.70f).normalized, Vector3.up);
            }

            var ground = GameObject.Find("Ground");
            if (ground != null)
            {
                var shader = Shader.Find("Standard");
                if (shader != null)
                {
                    var material = new Material(shader) { name = "DemoGround" };
                    material.SetColor("_Color", new Color(0.40f, 0.42f, 0.46f));
                    material.SetFloat("_Glossiness", 0.02f);
                    material.SetFloat("_Metallic", 0f);
                    var renderer = ground.GetComponent<Renderer>();
                    renderer.sharedMaterial = material;
                    renderer.receiveShadows = true;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                }
            }
        }

        private static List<GameObject> BuildStripes(float travel)
        {
            var stripes = new List<GameObject>();
            var count = Mathf.Max(4, Mathf.RoundToInt(travel / StripePitchTarget));
            var pitch = travel / count;
            var shader = Shader.Find("Standard");
            if (shader == null)
            {
                return stripes;
            }

            var material = new Material(shader) { name = "DemoStripe" };
            material.SetColor("_Color", new Color(0.13f, 0.145f, 0.17f));
            material.SetFloat("_Glossiness", 0.02f);
            material.SetFloat("_Metallic", 0f);
            var depth = pitch * 0.20f;
            var minIndex = -Mathf.CeilToInt(10f / pitch);
            var maxIndex = Mathf.CeilToInt((travel + 12f) / pitch);
            for (var i = minIndex; i <= maxIndex; i++)
            {
                var stripe = GameObject.CreatePrimitive(PrimitiveType.Cube);
                stripe.name = "Stripe_" + i;
                stripe.transform.position = new Vector3(0f, VisualCheckStage.DrawnGroundY, i * pitch);
                stripe.transform.localScale = new Vector3(30f, 0.001f, depth);
                var renderer = stripe.GetComponent<Renderer>();
                renderer.sharedMaterial = material;
                renderer.receiveShadows = true;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                stripes.Add(stripe);
            }

            return stripes;
        }

        private static SequenceCharacterReport RunCharacter(
            string characterName,
            string expectedPath,
            string vrmaPath,
            VisualCheckStage stage,
            string outputDirectory,
            string repoRoot,
            int every,
            bool withStripes,
            string shaderVariant,
            List<string> failures)
        {
            var expected = ExpectedClipData.Load(expectedPath);
            var clip = VrmaClipData.Load(vrmaPath);
            var vrmPath = Path.Combine(repoRoot, expected.vrm);
            if (clip.FrameCount != expected.frameCount)
            {
                failures.Add($"{characterName}: the .vrma has {clip.FrameCount} frames but the expected data has {expected.frameCount}");
            }

            if (!File.Exists(vrmPath))
            {
                throw new FileNotFoundException("fixture not found: " + vrmPath, vrmPath);
            }

            if (!File.Exists(vrmaPath))
            {
                throw new FileNotFoundException("clip not found: " + vrmaPath, vrmaPath);
            }

            var instance = Vrm10.LoadPathAsync(vrmPath, true, ControlRigGenerationOption.None).GetAwaiter().GetResult();
            if (instance == null)
            {
                throw new InvalidOperationException("UniVRM returned no Vrm10Instance for " + vrmPath);
            }

            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var characterDirectory = Path.Combine(outputDirectory, characterName);
            Directory.CreateDirectory(characterDirectory);
            var travel = expected.ModelRoot(expected.frameCount - 1).z - expected.ModelRoot(0).z;
            var stripeCount = Mathf.Max(4, Mathf.RoundToInt(travel / StripePitchTarget));
            var report = new SequenceCharacterReport
            {
                character = expected.character,
                vrma = Path.GetFileName(vrmaPath),
                heightM = expected.heightM,
                travelM = travel,
                stripePitchM = travel / stripeCount,
                firstFrame = 0,
                lastFrame = expected.frameCount - 1,
                meshMinY = float.PositiveInfinity,
                meshMinYFrame = -1,
                minViewportMargin = 1f,
                minViewportMarginFrame = -1,
                viewportMinX = 1f,
                viewportMaxX = 0f,
                viewportMinY = 1f,
                viewportMaxY = 0f,
            };
            var stripes = new List<GameObject>();
            var convertedMaterials = new Dictionary<Material, Material>();
            var createdMaterials = new List<Material>();
            var materialNotes = new List<string>();
            try
            {
                var humanoid = instance.Humanoid ?? throw new InvalidOperationException("the loaded instance has no humanoid component");
                var bones = new Transform[expected.jointCount];
                var missing = new List<string>();
                for (var i = 0; i < expected.jointCount; i++)
                {
                    if (!VrmBoneNames.TryGet(expected.joints[i], out var bodyBone))
                    {
                        missing.Add(expected.joints[i]);
                        continue;
                    }

                    bones[i] = humanoid.GetBoneTransform(bodyBone);
                    if (bones[i] == null)
                    {
                        missing.Add(expected.joints[i]);
                    }
                }

                if (missing.Count > 0)
                {
                    failures.Add($"{characterName}: {missing.Count} humanoid bones not found: {string.Join(", ", missing)}");
                }

                var nodeOfJoint = new int[expected.jointCount];
                for (var i = 0; i < expected.jointCount; i++)
                {
                    nodeOfJoint[i] = clip.TryGetNode(expected.joints[i], out var node) ? node : -1;
                }

                var restRotation = new Quaternion[expected.jointCount];
                for (var i = 0; i < expected.jointCount; i++)
                {
                    if (bones[i] != null)
                    {
                        restRotation[i] = bones[i].rotation;
                    }
                }

                var hips = expected.IndexOfJoint("hips");
                var renderers = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                if (renderers.Length == 0)
                {
                    failures.Add(characterName + ": the loaded model has no SkinnedMeshRenderer");
                }

                if (withStripes)
                {
                    stripes = BuildStripes(travel);
                }
                var meshBuffers = new Mesh[renderers.Length];
                for (var r = 0; r < renderers.Length; r++)
                {
                    meshBuffers[r] = new Mesh();
                }

                Color32[] previous = null;
                var motionSum = 0.0;
                var motionCount = 0;
                var renderedFrames = 0;
                try
                {
                    for (var frame = 0; frame < expected.frameCount; frame += every)
                    {
                        var clipWorld = clip.WorldRotations(frame);
                        Harness.ApplyFrame(clipWorld, clip.RestWorldRotations, expected, bones, nodeOfJoint, hips, restRotation, clip.RootTranslation(frame));

                        var target = new Vector3(0f, TargetHeight, expected.ModelRoot(frame).z);
                        stage.PlaceCamera(target + CameraDirection * CameraDistance, target);

                        if (frame == 0)
                        {
                            // A character-free reference of this exact camera, so frame 0 also gets a
                            // pixel-counted character silhouette and border check.
                            instance.gameObject.SetActive(false);
                            stage.CaptureReference();
                            instance.gameObject.SetActive(true);

                            // Record what every source material maps to under this variant.
                            foreach (var renderer in renderers)
                            {
                                foreach (var material in renderer.sharedMaterials)
                                {
                                    if (material == null)
                                    {
                                        continue;
                                    }

                                    var note = ShaderVariants.DescribeMaterial(material, shaderVariant);
                                    materialNotes.Add(note);
                                    Console.WriteLine(characterName + " material: " + note);
                                }
                            }
                        }

                        var snapshots = new List<GameObject>();
                        var worldMeshes = new List<Mesh>();
                        var frameMargin = 1f;
                        for (var r = 0; r < renderers.Length; r++)
                        {
                            var renderer = renderers[r];
                            if (renderer.sharedMesh == null)
                            {
                                continue;
                            }

                            renderer.BakeMesh(meshBuffers[r], false);
                            var worldMesh = Harness.BuildWorldMesh(renderer, meshBuffers[r]);
                            worldMeshes.Add(worldMesh);
                            var vertices = worldMesh.vertices;
                            for (var v = 0; v < vertices.Length; v++)
                            {
                                if (vertices[v].y < report.meshMinY)
                                {
                                    report.meshMinY = vertices[v].y;
                                    report.meshMinYFrame = frame;
                                }

                                if ((v & 7) != 0)
                                {
                                    continue;
                                }

                                // Screen-space silhouette bounds from the baked mesh vertices (the mesh
                                // that is drawn), so a frame that clips the character fails the run.
                                var viewport = stage.Camera.WorldToViewportPoint(vertices[v]);
                                report.viewportMinX = Mathf.Min(report.viewportMinX, viewport.x);
                                report.viewportMaxX = Mathf.Max(report.viewportMaxX, viewport.x);
                                report.viewportMinY = Mathf.Min(report.viewportMinY, viewport.y);
                                report.viewportMaxY = Mathf.Max(report.viewportMaxY, viewport.y);
                                frameMargin = Mathf.Min(frameMargin, Mathf.Min(Mathf.Min(viewport.x, 1f - viewport.x), Mathf.Min(viewport.y, 1f - viewport.y)));
                            }

                            var snapshot = new GameObject("Snapshot_" + r);
                            snapshot.AddComponent<MeshFilter>().sharedMesh = worldMesh;
                            var meshRenderer = snapshot.AddComponent<MeshRenderer>();
                            meshRenderer.sharedMaterials = ShaderVariants.Convert(renderer.sharedMaterials, shaderVariant, convertedMaterials, createdMaterials);
                            meshRenderer.shadowCastingMode = ShadowCastingMode.On;
                            meshRenderer.receiveShadows = true;
                            snapshots.Add(snapshot);
                        }

                        if (frameMargin < report.minViewportMargin)
                        {
                            report.minViewportMargin = frameMargin;
                            report.minViewportMarginFrame = frame;
                        }

                        if (frameMargin < BorderMargin)
                        {
                            failures.Add($"{characterName} frame {frame}: the character leaves the frame margin (viewport margin {frameMargin:0.000})");
                        }

                        instance.gameObject.SetActive(false);
                        var render = stage.Render(
                            characterDirectory,
                            characterName + "_" + frame.ToString("0000", CultureInfo.InvariantCulture),
                            "frame",
                            frame,
                            out var pixels);
                        if (frame == 0)
                        {
                            stage.ClearReference();
                            report.characterPixelsFrame0 = render.characterPixels;
                            if (render.characterPixels < 2000)
                            {
                                failures.Add($"{characterName} frame 0: fewer than 2000 character pixels ({render.characterPixels})");
                            }

                            if (render.touchesBorder)
                            {
                                failures.Add(characterName + " frame 0: the drawn character touches the image border");
                            }

                            if (render.nonBackgroundFraction <= 0f)
                            {
                                failures.Add(characterName + " frame 0: the frame is empty");
                            }
                        }

                        instance.gameObject.SetActive(true);
                        foreach (var snapshot in snapshots)
                        {
                            UnityEngine.Object.DestroyImmediate(snapshot);
                        }

                        foreach (var worldMesh in worldMeshes)
                        {
                            UnityEngine.Object.DestroyImmediate(worldMesh);
                        }

                        report.magentaPixels += render.magentaPixels;
                        if (render.magentaPixels > 0)
                        {
                            failures.Add($"{characterName} frame {frame}: {render.magentaPixels} missing-material magenta pixels");
                        }

                        if (previous != null)
                        {
                            var delta = 0.0;
                            var samples = 0;
                            for (var y = 0; y < stage.Height; y += 8)
                            {
                                for (var x = 0; x < stage.Width; x += 8)
                                {
                                    var index = y * stage.Width + x;
                                    var a = pixels[index];
                                    var b = previous[index];
                                    delta += Math.Abs(a.r - b.r) + Math.Abs(a.g - b.g) + Math.Abs(a.b - b.b);
                                    samples += 3;
                                }
                            }

                            if (samples > 0)
                            {
                                motionSum += delta / samples;
                                motionCount++;
                            }
                        }

                        previous = pixels;
                        renderedFrames++;
                    }
                }
                finally
                {
                    for (var r = 0; r < meshBuffers.Length; r++)
                    {
                        UnityEngine.Object.DestroyImmediate(meshBuffers[r]);
                    }
                }

                report.framesRendered = renderedFrames;
                report.materials = materialNotes.ToArray();
                report.meanFrameDelta = motionCount > 0 ? (float)(motionSum / motionCount) : 0f;

                if (float.IsNaN(report.meshMinY) || float.IsInfinity(report.meshMinY))
                {
                    failures.Add(characterName + ": the skinned-mesh minimum was never measured");
                }

                if (renderedFrames < 2)
                {
                    failures.Add($"{characterName}: only {renderedFrames} frames were rendered");
                }

                if (report.meanFrameDelta < 0.05f)
                {
                    failures.Add($"{characterName}: consecutive frames do not change (mean pixel delta {report.meanFrameDelta:0.000})");
                }

                Console.WriteLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}: {1} frames, travel {2:0.000} m, {3}, mesh min y {4:0.00000} m @ frame {5}, viewport margin min {6:0.000} @ frame {7} (x {8:0.000}..{9:0.000}, y {10:0.000}..{11:0.000}), frame 0 character pixels {12}, magenta {13}, mean frame delta {14:0.000}",
                    characterName,
                    renderedFrames,
                    travel,
                    withStripes ? string.Format(CultureInfo.InvariantCulture, "stripes every {0:0.000} m", report.stripePitchM) : "plain floor",
                    report.meshMinY,
                    report.meshMinYFrame,
                    report.minViewportMargin,
                    report.minViewportMarginFrame,
                    report.viewportMinX,
                    report.viewportMaxX,
                    report.viewportMinY,
                    report.viewportMaxY,
                    report.characterPixelsFrame0,
                    report.magentaPixels,
                    report.meanFrameDelta));
            }
            finally
            {
                foreach (var stripe in stripes)
                {
                    UnityEngine.Object.DestroyImmediate(stripe);
                }

                foreach (var material in createdMaterials)
                {
                    UnityEngine.Object.DestroyImmediate(material);
                }

                UnityEngine.Object.DestroyImmediate(instance.gameObject);
            }

            return report;
        }

        private static int ParseInt(Dictionary<string, string> options, string name, int fallback)
        {
            return options.TryGetValue(name, out var value) && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
                ? parsed
                : fallback;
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

    [Serializable]
    public class SequenceCharacterReport
    {
        public string character;
        public string vrma;
        public float heightM;
        public float travelM;
        public float stripePitchM;
        public string[] materials;
        public int firstFrame;
        public int lastFrame;
        public int framesRendered;
        public int characterPixelsFrame0;
        public float minViewportMargin;
        public int minViewportMarginFrame;
        public float viewportMinX;
        public float viewportMaxX;
        public float viewportMinY;
        public float viewportMaxY;
        public float meshMinY;
        public int meshMinYFrame;
        public long magentaPixels;
        public float meanFrameDelta;
    }

    [Serializable]
    public class SequenceReport
    {
        public string kind;
        public string unityVersion;
        public string platform;
        public string graphicsDeviceName;
        public string graphicsDeviceType;
        public string colorSpace;
        public int imageWidth;
        public int imageHeight;
        public int antiAliasing;
        public float fps;
        public int frameCount;
        public int every;
        public string camera;
        public string lighting;
        public string shaderVariant;
        public string materials;
        public string mtoonLook;
        public string floor;
        public string shadowQuality;
        public SequenceCharacterReport[] characters;
        public string[] failures;
    }
}
