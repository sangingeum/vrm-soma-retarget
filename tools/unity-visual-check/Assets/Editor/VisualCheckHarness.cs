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
    /// Batch-mode entry point of the Unity visual check.
    ///
    ///   Unity -batchmode -projectPath tools/unity-visual-check \
    ///     -executeMethod UnityVisualCheck.Editor.Harness.Run
    ///
    /// For every <c>&lt;character&gt;.expected.json</c> in <c>Assets/VisualCheckData</c> the harness loads the
    /// VRM fixture with UniVRM, applies <c>&lt;character&gt;.vrma</c> frame by frame onto the loaded humanoid
    /// bones, measures the joint positions, the applied rotations, the foot contact and the lowest
    /// skinned-mesh vertex against the ground, renders the capture frames to PNG and writes
    /// <c>report.json</c> into the output directory. The expected data comes from the clip
    /// generator (tools/visual-clip-generator), which produced the .vrma and the expected JSON
    /// from the same retarget.
    /// </summary>
    public static class Harness
    {
        private const float HeightTolerance = 0.02f;
        private const float PenetrationTolerance = 0.03f;
        private const float VelocityTolerance = 0.15f;
        private static readonly string[] ContactJoints = { "leftFoot", "leftToes", "rightFoot", "rightToes" };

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
                Console.WriteLine("VISUAL-CHECK FAILED: " + exception);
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
                : Path.Combine(projectPath, "Assets", "VisualCheckData");
            var outputDirectory = options.TryGetValue("-vcOut", out var outOption)
                ? Path.GetFullPath(outOption)
                : Path.Combine(repoRoot, "docs", "validation", "unity-visual");
            Directory.CreateDirectory(outputDirectory);

            var expectedFiles = Directory.GetFiles(dataDirectory, "*.expected.json");
            Array.Sort(expectedFiles, StringComparer.Ordinal);
            if (expectedFiles.Length == 0)
            {
                Console.WriteLine("no *.expected.json in " + dataDirectory);
                return 2;
            }

            var stage = VisualCheckStage.Create();
            var report = new VisualCheckReport
            {
                kind = "unity-visual-check-report",
                unityVersion = Application.unityVersion,
                platform = Application.platform.ToString(),
                graphicsDeviceName = SystemInfo.graphicsDeviceName,
                graphicsDeviceType = SystemInfo.graphicsDeviceType.ToString(),
                graphicsDeviceVersion = SystemInfo.graphicsDeviceVersion,
                vrmPackage = PackageVersion("com.vrmc.vrm"),
                gltfPackage = PackageVersion("com.vrmc.gltf"),
                adapter = "Vrm10.LoadPathAsync (canLoadVrm0X: true, controlRigGenerationOption: None)",
                imageWidth = VisualCheckStage.ImageWidth,
                imageHeight = VisualCheckStage.ImageHeight,
                camera = "perspective, 30 deg vertical FOV, oblique front-left, framed from the expected world bounds",
                groundPlane = string.Format(CultureInfo.InvariantCulture, "drawn at y = {0:0.000} m (measured ground plane is y = 0)", VisualCheckStage.DrawnGroundY),
                meshMeasure = "every SkinnedMeshRenderer.BakeMesh vertex transformed to world space on every frame; lowest y",
                jointSpace = "Unity world position = (-x, y, z) of the expected JSON model-space position (glTF right-handed to Unity left-handed)",
                contactRule = "gap = foot bone y - its loaded rest y; planted by source = the clip phase names the joint; state: gap < -0.03 PENETRATED, gap > 0.02 ELEVATED, speed > 0.15 m/s MOVING, else PLANTED",
            };

            var characters = new List<CharacterReport>();
            var failures = new List<string>();
            foreach (var expectedFile in expectedFiles)
            {
                var characterName = Path.GetFileName(expectedFile).Replace(".expected.json", string.Empty);
                try
                {
                    var character = RunCharacter(characterName, expectedFile, Path.Combine(dataDirectory, characterName + ".vrma"), stage, outputDirectory, repoRoot, failures);
                    characters.Add(character);
                }
                catch (Exception exception)
                {
                    failures.Add(characterName + ": " + exception.Message);
                    Debug.LogException(exception);
                    Console.WriteLine("VISUAL-CHECK " + characterName + " FAILED: " + exception);
                }
            }

            var firstExpected = ExpectedClipData.Load(expectedFiles[0]);
            report.clipName = firstExpected.clipName;
            report.fps = firstExpected.fps;
            report.frameCount = firstExpected.frameCount;
            report.characters = characters.ToArray();
            report.failures = failures.ToArray();
            var reportPath = Path.Combine(outputDirectory, "report.json");
            File.WriteAllText(reportPath, JsonUtility.ToJson(report, true));
            Console.WriteLine("report: " + reportPath);
            if (failures.Count > 0)
            {
                Console.WriteLine("INTEGRITY FAILURES: " + failures.Count);
                foreach (var failure in failures)
                {
                    Console.WriteLine("  " + failure);
                }

                return 1;
            }

            Console.WriteLine("VISUAL-CHECK OK: " + characters.Count + " characters");
            return 0;
        }

        private static CharacterReport RunCharacter(
            string characterName,
            string expectedPath,
            string vrmaPath,
            VisualCheckStage stage,
            string outputDirectory,
            string repoRoot,
            List<string> failures)
        {
            var expected = ExpectedClipData.Load(expectedPath);
            var clip = VrmaClipData.Load(vrmaPath);
            var vrmPath = Path.Combine(repoRoot, expected.vrm);
            var report = new CharacterReport
            {
                character = expected.character,
                vrm = expected.vrm,
                vrmVersion = expected.vrmVersion,
                vrma = Path.GetFileName(vrmaPath),
                jointCount = expected.jointCount,
                expectedHeightM = expected.heightM,
                expectedHipHeightM = expected.hipHeightM,
                expectedRootScale = expected.rootScale,
                jointMaxDiffM = 0f,
                jointMeanDiffM = 0f,
                jointMaxDiffFrame = -1,
                jointMaxDiffJoint = "",
                poseMaxDeltaAngleDeg = 0f,
                poseMeanDeltaAngleDeg = 0f,
                poseWorstFrame = -1,
                poseWorstJoint = "",
                meshMinY = float.PositiveInfinity,
                meshMinYFrame = -1,
            };
            var notes = new List<string>();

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

            var rootBefore = instance.transform.position;
            var rootRotationBefore = instance.transform.rotation;
            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            notes.Add(string.Format(
                CultureInfo.InvariantCulture,
                "loaded root position {0} rotation {1} (set to origin / identity)",
                rootBefore,
                rootRotationBefore.eulerAngles));

            try
            {
                var humanoid = instance.Humanoid;
                if (humanoid == null)
                {
                    throw new InvalidOperationException("the loaded instance has no humanoid component");
                }

                // Resolve the humanoid bones named by the expected data.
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

                report.jointsFound = bones.Count(b => b != null);
                report.missingJoints = missing.Count;
                report.missingJointNames = missing.ToArray();
                if (missing.Count > 0)
                {
                    failures.Add($"{characterName}: {missing.Count} humanoid bones not found on the loaded rig: {string.Join(", ", missing)}");
                }

                if (expected.parents.Length != expected.jointCount)
                {
                    throw new InvalidDataException("the expected data has no parents array of jointCount entries");
                }

                // Resolve the node of every joint in the .vrma (by name).
                var nodeOfJoint = new int[expected.jointCount];
                for (var i = 0; i < expected.jointCount; i++)
                {
                    nodeOfJoint[i] = clip.TryGetNode(expected.joints[i], out var node) ? node : -1;
                }

                // Record the rest pose of the loaded rig.
                // Record the rest pose of the loaded rig.
                var restPosition = new Vector3[expected.jointCount];
                var restRotation = new Quaternion[expected.jointCount];
                for (var i = 0; i < expected.jointCount; i++)
                {
                    if (bones[i] == null)
                    {
                        continue;
                    }

                    restPosition[i] = bones[i].position;
                    restRotation[i] = bones[i].rotation;
                }

                var unityRestP = new float[expected.jointCount * 3];
                var unityRestR = new float[expected.jointCount * 4];
                var restRotationVsCanonicalMaxDeg = 0f;
                var restPositionVsCanonicalMaxM = 0f;
                for (var i = 0; i < expected.jointCount; i++)
                {
                    if (bones[i] == null)
                    {
                        continue;
                    }

                    unityRestP[i * 3] = restPosition[i].x;
                    unityRestP[i * 3 + 1] = restPosition[i].y;
                    unityRestP[i * 3 + 2] = restPosition[i].z;
                    unityRestR[i * 4] = restRotation[i].x;
                    unityRestR[i * 4 + 1] = restRotation[i].y;
                    unityRestR[i * 4 + 2] = restRotation[i].z;
                    unityRestR[i * 4 + 3] = restRotation[i].w;

                    // How the loaded rig's rest pose differs from the clip's own T-pose hierarchy.
                    restPositionVsCanonicalMaxM = Mathf.Max(
                        restPositionVsCanonicalMaxM,
                        Vector3.Distance(restPosition[i], Mirroring.Position(new Vector3(expected.restP[i * 3], expected.restP[i * 3 + 1], expected.restP[i * 3 + 2]))));
                    if (nodeOfJoint[i] >= 0)
                    {
                        restRotationVsCanonicalMaxDeg = Mathf.Max(
                            restRotationVsCanonicalMaxDeg,
                            Mirroring.AngleDeg(restRotation[i], Mirroring.Rotation(clip.RestWorldRotations[nodeOfJoint[i]])));
                    }
                }

                report.unityRestP = unityRestP;
                report.unityRestR = unityRestR;
                report.restPositionVsCanonicalMaxM = restPositionVsCanonicalMaxM;
                report.restRotationVsCanonicalMaxDeg = restRotationVsCanonicalMaxDeg;
                notes.Add(string.Format(
                    CultureInfo.InvariantCulture,
                    "loaded rest pose vs the clip's T-pose hierarchy: position max {0:0.000000} m, world-rotation max {1:0.0000} deg{2}",
                    restPositionVsCanonicalMaxM,
                    restRotationVsCanonicalMaxDeg,
                    restRotationVsCanonicalMaxDeg > 0.5f ? " (bone-axis convention differs; the pose is applied as a rest-normalised delta)" : string.Empty));
                var hips = expected.IndexOfJoint("hips");
                report.unityHipsRestY = hips >= 0 && bones[hips] != null ? restPosition[hips].y : float.NaN;

                var renderers = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                report.skinnedMeshRenderers = renderers.Length;
                report.skinnedVertices = renderers.Sum(r => r.sharedMesh != null ? r.sharedMesh.vertexCount : 0);
                if (renderers.Length == 0)
                {
                    failures.Add(characterName + ": the loaded model has no SkinnedMeshRenderer");
                }

                // The rest-pose skinned-mesh minimum, before any frame is applied.
                report.meshRestMinY = SkinnedMinY(renderers, out var restVertices);

                // Frame the camera on the expected world positions of all frames.
                var bounds = new Bounds();
                var first = true;
                for (var frame = 0; frame < expected.frameCount; frame++)
                {
                    for (var i = 0; i < expected.jointCount; i++)
                    {
                        var point = Mirroring.Position(expected.ModelPosition(frame, i));
                        if (first)
                        {
                            bounds = new Bounds(point, Vector3.zero);
                            first = false;
                        }
                        else
                        {
                            bounds.Encapsulate(point);
                        }
                    }
                }

                bounds.Encapsulate(new Vector3(bounds.center.x, 0f, bounds.center.z));
                bounds.Expand(new Vector3(0.15f, 0.1f, 0.15f));
                stage.Frame(bounds);

                // A character-free reference image of this camera, so a capture can count the
                // character's own pixels against it.
                instance.gameObject.SetActive(false);
                stage.CaptureReference();
                instance.gameObject.SetActive(true);

                var captureByFrame = new Dictionary<int, ExpectedCapture>();
                foreach (var capture in expected.captures)
                {
                    captureByFrame[capture.frame] = capture;
                }

                var meshByRenderer = new Mesh[renderers.Length];
                for (var r = 0; r < renderers.Length; r++)
                {
                    meshByRenderer[r] = new Mesh();
                }

                var jointPerFrameMax = new float[expected.frameCount];
                var jointPerJointMax = new float[expected.jointCount];
                var jointPerJointMaxFrame = new int[expected.jointCount];
                for (var i = 0; i < expected.jointCount; i++)
                {
                    jointPerJointMaxFrame[i] = -1;
                }

                var restDeviationPerFrame = new float[expected.frameCount];
                var meshMinYPerFrame = new float[expected.frameCount];
                var feet = new List<FootSample>();
                var renders = new List<RenderReport>();
                var previousFootPosition = new Dictionary<string, Vector3>();
                var doubleSum = 0.0;
                var positionCount = 0;
                var poseAngleSum = 0.0;
                var poseAngleCount = 0;
                var captureNames = new List<string>();
                var captureFrames = new List<int>();
                var captureRestDeviation = new List<float>();
                var captureRestDeviationJoint = new List<string>();

                for (var frame = 0; frame < expected.frameCount; frame++)
                {
                    var clipWorld = clip.WorldRotations(frame);
                    ApplyFrame(clipWorld, clip.RestWorldRotations, expected, bones, nodeOfJoint, hips, restRotation, clip.RootTranslation(frame));

                    // Joint positions against the library FK.
                    var frameMax = 0f;
                    for (var i = 0; i < expected.jointCount; i++)
                    {
                        if (bones[i] == null)
                        {
                            continue;
                        }

                        var want = Mirroring.Position(expected.ModelPosition(frame, i));
                        var diff = Vector3.Distance(bones[i].position, want);
                        doubleSum += diff;
                        positionCount++;
                        frameMax = Mathf.Max(frameMax, diff);
                        if (diff > jointPerJointMax[i])
                        {
                            jointPerJointMax[i] = diff;
                            jointPerJointMaxFrame[i] = frame;
                        }

                        if (diff > report.jointMaxDiffM)
                        {
                            report.jointMaxDiffM = diff;
                            report.jointMaxDiffFrame = frame;
                            report.jointMaxDiffJoint = expected.joints[i];
                        }
                    }

                    jointPerFrameMax[frame] = frameMax;

                    // Pose: the rest-normalised world delta the rig carries against the one the clip
                    // exports (delta = W * O^-1 on both sides), and how far the rig is from its own rest.
                    var restDeviation = 0f;
                    var restDeviationJoint = "";
                    for (var i = 0; i < expected.jointCount; i++)
                    {
                        if (bones[i] == null)
                        {
                            continue;
                        }

                        var appliedDelta = bones[i].rotation * Quaternion.Inverse(restRotation[i]);
                        if (nodeOfJoint[i] >= 0)
                        {
                            var node = nodeOfJoint[i];
                            var expectedDelta = Mirroring.Rotation(clipWorld[node] * Quaternion.Inverse(clip.RestWorldRotations[node]));
                            var angle = Mirroring.AngleDeg(appliedDelta, expectedDelta);
                            poseAngleSum += angle;
                            poseAngleCount++;
                            if (angle > report.poseMaxDeltaAngleDeg)
                            {
                                report.poseMaxDeltaAngleDeg = angle;
                                report.poseWorstFrame = frame;
                                report.poseWorstJoint = expected.joints[i];
                            }
                        }

                        var deviation = Mirroring.AngleDeg(appliedDelta, Quaternion.identity);
                        if (deviation > restDeviation)
                        {
                            restDeviation = deviation;
                            restDeviationJoint = expected.joints[i];
                        }
                    }

                    // Foot contact.
                    var speed = 0f;
                    foreach (var contactJoint in ContactJoints)
                    {
                        var index = expected.IndexOfJoint(contactJoint);
                        if (index < 0 || bones[index] == null)
                        {
                            continue;
                        }

                        var position = bones[index].position;
                        speed = previousFootPosition.TryGetValue(contactJoint, out var previous)
                            ? Vector3.Distance(position, previous) * expected.fps
                            : 0f;
                        previousFootPosition[contactJoint] = position;
                        var gap = position.y - restPosition[index].y;
                        feet.Add(new FootSample
                        {
                            frame = frame,
                            joint = contactJoint,
                            phase = expected.PhaseName(frame),
                            plantedBySource = expected.IsPlanted(frame, contactJoint),
                            y = position.y,
                            restY = restPosition[index].y,
                            gap = gap,
                            speed = speed,
                            state = Classify(gap, speed),
                        });
                    }

                    // Skinned-mesh minimum against the ground.
                    var minY = float.PositiveInfinity;
                    for (var r = 0; r < renderers.Length; r++)
                    {
                        var renderer = renderers[r];
                        renderer.BakeMesh(meshByRenderer[r], false);
                        var vertices = meshByRenderer[r].vertices;
                        var matrix = renderer.transform.localToWorldMatrix;
                        for (var v = 0; v < vertices.Length; v++)
                        {
                            var y = matrix.MultiplyPoint3x4(vertices[v]).y;
                            if (y < minY)
                            {
                                minY = y;
                            }
                        }
                    }

                    meshMinYPerFrame[frame] = minY;
                    if (minY < report.meshMinY)
                    {
                        report.meshMinY = minY;
                        report.meshMinYFrame = frame;
                    }

                    if (captureByFrame.TryGetValue(frame, out var capture))
                    {
                        // Render a snapshot of the exact baked meshes that were just measured:
                        // in a batch-mode edit-mode session a plain Camera.Render() kept showing a
                        // stale skinned pose while BakeMesh already had the current one, so the
                        // captured frame is a plain mesh of the baked vertices in world space.
                        var snapshots = new List<GameObject>();
                        var snapshotMeshes = new List<Mesh>();
                        for (var r = 0; r < renderers.Length; r++)
                        {
                            var worldMesh = BuildWorldMesh(renderers[r], meshByRenderer[r]);
                            snapshotMeshes.Add(worldMesh);
                            var snapshot = new GameObject("Snapshot_" + r);
                            snapshot.AddComponent<MeshFilter>().sharedMesh = worldMesh;
                            var meshRenderer = snapshot.AddComponent<MeshRenderer>();
                            meshRenderer.sharedMaterials = renderers[r].sharedMaterials;
                            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                            snapshots.Add(snapshot);
                        }

                        instance.gameObject.SetActive(false);
                        var render = stage.Render(outputDirectory, characterName + "_" + capture.name, capture.name, frame, out _);
                        instance.gameObject.SetActive(true);
                        foreach (var snapshot in snapshots)
                        {
                            UnityEngine.Object.DestroyImmediate(snapshot);
                        }

                        foreach (var snapshotMesh in snapshotMeshes)
                        {
                            UnityEngine.Object.DestroyImmediate(snapshotMesh);
                        }

                        renders.Add(render);
                        captureNames.Add(capture.name);
                        captureFrames.Add(frame);
                        captureRestDeviation.Add(restDeviation);
                        captureRestDeviationJoint.Add(restDeviationJoint);
                        Console.WriteLine(string.Format(
                            CultureInfo.InvariantCulture,
                            "{0} frame {1} ({2}): minY {3:0.0000} m, character pixels {4} ({5:0.000} of the frame), box x {6}..{7} y {8}..{9}, border {10}, magenta {11}, rest deviation {12:0.0} deg ({13})",
                            characterName,
                            frame,
                            capture.name,
                            minY,
                            render.characterPixels,
                            render.characterFraction,
                            render.characterMinX,
                            render.characterMaxX,
                            render.characterMinY,
                            render.characterMaxY,
                            render.touchesBorder,
                            render.magentaPixels,
                            restDeviation,
                            restDeviationJoint));
                    }
                }

                for (var r = 0; r < meshByRenderer.Length; r++)
                {
                    UnityEngine.Object.DestroyImmediate(meshByRenderer[r]);
                }

                report.jointMeanDiffM = positionCount > 0 ? (float)(doubleSum / positionCount) : 0f;
                report.jointPerFrameMaxDiffM = jointPerFrameMax;
                report.jointPerJointMaxDiffM = jointPerJointMax;
                report.jointPerJointMaxFrame = jointPerJointMaxFrame;
                report.poseMeanDeltaAngleDeg = poseAngleCount > 0 ? (float)(poseAngleSum / poseAngleCount) : 0f;
                report.poseRestDeviationPerFrameDeg = restDeviationPerFrame;
                report.captureNames = captureNames.ToArray();
                report.captureFrames = captureFrames.ToArray();
                report.captureRestDeviationDeg = captureRestDeviation.ToArray();
                report.captureRestDeviationJoint = captureRestDeviationJoint.ToArray();
                report.feet = feet.ToArray();
                report.footSummary = SummarizeFeet(feet);
                report.meshMinYPerFrame = meshMinYPerFrame;
                report.meshPenetratingFrames = meshMinYPerFrame.Count(y => y < 0f);
                report.meshFramesBelowOneMillimetre = meshMinYPerFrame.Count(y => y < -0.001f);
                report.meshPenetrationMaxAbs = meshMinYPerFrame.Min();
                report.renders = renders.ToArray();
                report.notes = notes.ToArray();

                Console.WriteLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}: joints {1}/{2}, max joint diff {3:0.000000} m ({4} @ frame {5}), mean {6:0.000000} m, pose max {7:0.0000} deg ({8} @ frame {9}), mesh min y {10:0.00000} m @ frame {11} (rest {12:0.00000}, {13} renderers, {14} vertices)",
                    characterName,
                    report.jointsFound,
                    report.jointCount,
                    report.jointMaxDiffM,
                    report.jointMaxDiffJoint,
                    report.jointMaxDiffFrame,
                    report.jointMeanDiffM,
                    report.poseMaxDeltaAngleDeg,
                    report.poseWorstJoint,
                    report.poseWorstFrame,
                    report.meshMinY,
                    report.meshMinYFrame,
                    report.meshRestMinY,
                    report.skinnedMeshRenderers,
                    report.skinnedVertices));

                // Integrity assertions: the harness is a measurement, but these four make a broken
                // load or a wrong axis a failure instead of a table of large numbers.
                if (report.jointMaxDiffM > 0.005f)
                {
                    failures.Add($"{characterName}: joint position diff {report.jointMaxDiffM:0.000000} m exceeds 0.005 m ({report.jointMaxDiffJoint} @ frame {report.jointMaxDiffFrame})");
                }

                if (report.poseMaxDeltaAngleDeg > 0.5f)
                {
                    failures.Add($"{characterName}: applied-vs-exported local rotation angle {report.poseMaxDeltaAngleDeg:0.0000} deg exceeds 0.5 deg ({report.poseWorstJoint} @ frame {report.poseWorstFrame})");
                }

                if (missing.Count > 0)
                {
                    failures.Add($"{characterName}: {missing.Count} joints missing");
                }

                if (renders.Count != expected.captures.Length)
                {
                    failures.Add($"{characterName}: {renders.Count} captures were rendered, the clip names {expected.captures.Length}");
                }

                if (renders.Any(r => r.characterPixels < 2000))
                {
                    failures.Add($"{characterName}: a capture frame shows fewer than 2000 character pixels (the character was not drawn)");
                }

                if (renders.Any(r => r.magentaPixels > 0))
                {
                    failures.Add($"{characterName}: a capture frame carries missing-material magenta pixels");
                }

                if (renders.Any(r => r.touchesBorder))
                {
                    failures.Add($"{characterName}: the drawn character touches the image border (framing too tight)");
                }

                if (float.IsNaN(report.meshMinY) || float.IsInfinity(report.meshMinY))
                {
                    failures.Add($"{characterName}: the skinned-mesh minimum was never measured");
                }

                if (Mathf.Abs(report.meshRestMinY) > 0.01f)
                {
                    failures.Add($"{characterName}: the rest-pose skinned mesh minimum is {report.meshRestMinY:0.00000} m, expected within 0.01 m of 0");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance.gameObject);
            }

            return report;
        }

        internal static void ApplyFrame(Quaternion[] world, Quaternion[] restWorld, ExpectedClipData expected, Transform[] bones, int[] nodeOfJoint, int hips, Quaternion[] restRotation, Vector3 rootTranslation)
        {
            // The clip's pose is applied as a rest-normalised world delta: delta = W * O^-1 (the
            // rotation the pose adds to the clip's own T-pose, in world axes), multiplied into the
            // loaded rig's rest rotation. For a VRM 1.0 rig whose rest world rotations equal the
            // clip's rest world rotations this is the clip's world rotation itself; it also keeps
            // the same pose on a rig whose bone-axis convention differs (the UniVRM-migrated VRM
            // 0.x model has identity bone rest rotations where the canonical model carries a
            // 180-degree yaw on every joint).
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

        /// <summary>
        /// A plain mesh of a baked skinned mesh with its vertices and normals in world space, for
        /// the capture render (see the capture block in RunCharacter).
        /// </summary>
        internal static Mesh BuildWorldMesh(SkinnedMeshRenderer renderer, Mesh baked)
        {
            var matrix = renderer.transform.localToWorldMatrix;
            var vertices = baked.vertices;
            for (var v = 0; v < vertices.Length; v++)
            {
                vertices[v] = matrix.MultiplyPoint3x4(vertices[v]);
            }

            var world = new Mesh();
            world.vertices = vertices;
            var normals = baked.normals;
            if (normals != null && normals.Length == vertices.Length)
            {
                for (var v = 0; v < normals.Length; v++)
                {
                    normals[v] = matrix.MultiplyVector(normals[v]).normalized;
                }

                world.normals = normals;
            }

            var uv = baked.uv;
            if (uv != null && uv.Length == vertices.Length)
            {
                world.uv = uv;
            }

            var tangents = baked.tangents;
            if (tangents != null && tangents.Length == vertices.Length)
            {
                world.tangents = tangents;
            }

            world.subMeshCount = baked.subMeshCount;
            for (var s = 0; s < baked.subMeshCount; s++)
            {
                world.SetTriangles(baked.GetTriangles(s), s);
            }

            world.RecalculateBounds();
            return world;
        }

        private static FootSummary[] SummarizeFeet(List<FootSample> feet)
        {
            var summaries = new List<FootSummary>();
            foreach (var joint in ContactJoints)
            {
                var samples = feet.Where(f => f.joint == joint).ToList();
                if (samples.Count == 0)
                {
                    continue;
                }

                var planted = samples.Where(f => f.plantedBySource).ToList();
                var worstPlanted = planted.Count > 0 ? planted.OrderByDescending(f => Mathf.Abs(f.gap)).First() : null;
                var lowest = samples.OrderBy(f => f.gap).First();
                var highest = samples.OrderByDescending(f => f.gap).First();
                summaries.Add(new FootSummary
                {
                    joint = joint,
                    plantedFrames = planted.Count,
                    plantedGapAbsMax = worstPlanted != null ? Mathf.Abs(worstPlanted.gap) : float.NaN,
                    plantedGapAbsMaxFrame = worstPlanted != null ? worstPlanted.frame : -1,
                    minGap = lowest.gap,
                    minGapFrame = lowest.frame,
                    maxGap = highest.gap,
                    maxGapFrame = highest.frame,
                });
            }

            return summaries.ToArray();
        }

        private static string Classify(float gap, float speed)
        {
            if (gap < -PenetrationTolerance)
            {
                return "PENETRATED";
            }

            if (gap > HeightTolerance)
            {
                return "ELEVATED";
            }

            if (speed > VelocityTolerance)
            {
                return "MOVING";
            }

            return "PLANTED";
        }

        private static float SkinnedMinY(SkinnedMeshRenderer[] renderers, out int vertices)
        {
            var minY = float.PositiveInfinity;
            vertices = 0;
            foreach (var renderer in renderers)
            {
                if (renderer.sharedMesh == null)
                {
                    continue;
                }

                var mesh = new Mesh();
                renderer.BakeMesh(mesh, false);
                var baked = mesh.vertices;
                var matrix = renderer.transform.localToWorldMatrix;
                for (var v = 0; v < baked.Length; v++)
                {
                    var y = matrix.MultiplyPoint3x4(baked[v]).y;
                    if (y < minY)
                    {
                        minY = y;
                    }
                }

                vertices += baked.Length;
                UnityEngine.Object.DestroyImmediate(mesh);
            }

            return minY;
        }

        private static string PackageVersion(string packageName)
        {
            var path = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Library", "PackageCache");
            if (!Directory.Exists(path))
            {
                return "unknown";
            }

            foreach (var directory in Directory.GetDirectories(path, packageName + "@*"))
            {
                var packageJson = Path.Combine(directory, "package.json");
                if (!File.Exists(packageJson))
                {
                    continue;
                }

                var text = File.ReadAllText(packageJson);
                var marker = "\"version\"";
                var at = text.IndexOf(marker, StringComparison.Ordinal);
                if (at < 0)
                {
                    continue;
                }

                var first = text.IndexOf('"', at + marker.Length);
                var second = first < 0 ? -1 : text.IndexOf('"', first + 1);
                if (first >= 0 && second > first)
                {
                    return packageName + " " + text.Substring(first + 1, second - first - 1);
                }
            }

            return "unknown";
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
