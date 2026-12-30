using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Retarget;
using VrmSomaRetarget.Soma;
using VrmSomaRetarget.Vrm;
using VrmSomaRetarget.Vrma;
using CanonicalPose = VrmSomaRetarget.Canonical.Pose;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace VrmSomaRetarget.Unity.Editor
{
    /// <summary>
    /// Editor menu, status window, and headless verification entry points for the
    /// <c>com.sangingeum.vrm-soma-retarget</c> UPM package.
    /// </summary>
    public static class VrmSomaRetargetMenu
    {
        private const string UniVrmAdapterAssemblyName = "VrmSomaRetarget.Unity.UniVrm";

        [MenuItem("Tools/VRM SOMA Retarget/Package Info")]
        public static void ShowPackageInfo()
        {
            VrmSomaRetargetInfoWindow.Open();
        }

        public static bool IsUniVrmAdapterLoaded()
        {
            return AppDomain.CurrentDomain.GetAssemblies()
                .Any(a => string.Equals(a.GetName().Name, UniVrmAdapterAssemblyName, StringComparison.Ordinal));
        }

        /// <summary>
        /// Batch-mode verification entry point for package loading and System.Text.Json plugins.
        /// </summary>
        public static void VerifyPackageLoaded()
        {
            try
            {
                var soma = SomaAdapter.Skeleton;
                var miniVrm = BuildMinimalVrmSkeleton();
                var restPose = soma.RestPose();
                var retargeted = RetargetCore.Transfer(restPose, soma, miniVrm);
                var somaPose = SomaAdapter.Encode(RetargetCore.Transfer(retargeted.Pose, miniVrm, soma).Pose);
                var decoded = SomaAdapter.Decode(somaPose);
                var hipUnity = UnityCoordinateBridge.ToUnityPosition(decoded.RootTranslation);
                var uniVrmLoaded = IsUniVrmAdapterLoaded();

                var vrmaBytes = VrmaExporter.Export(miniVrm, retargeted.Pose);
                if (vrmaBytes == null || vrmaBytes.Length == 0)
                {
                    throw new InvalidOperationException("VrmaExporter returned empty bytes.");
                }

                var readback = VrmaReader.Read(vrmaBytes);
                if (!readback.IsValid || readback.Samples.Count != 1)
                {
                    throw new InvalidOperationException(
                        "VrmaReader failed inside Unity: " + string.Join("; ", readback.Diagnostics));
                }

                var summary =
                    "VRM-SOMA-RETARGET UPM VERIFY OK: " +
                    "package=" + VrmSomaRetargetRuntimeInfo.PackageVersion +
                    " library=" + VrmSomaRetargetRuntimeInfo.LibraryInformationalVersion +
                    " soma30=" + VrmSomaRetargetRuntimeInfo.Soma30JointCount +
                    " soma77=" + VrmSomaRetargetRuntimeInfo.Soma77JointCount +
                    " hipY=" + hipUnity.y.ToString("F5", CultureInfo.InvariantCulture) +
                    " vrmaBytes=" + vrmaBytes.Length +
                    " readbackSamples=" + readback.Samples.Count +
                    " uniVrmAdapter=" + (uniVrmLoaded ? "loaded" : "absent");

                EmitSummaryAndExit(summary);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("VRM-SOMA-RETARGET UPM VERIFY FAILED: " + ex);
                Debug.LogException(ex);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>
        /// Batch-mode verification entry point for direct <see cref="SomaClip"/> playback through
        /// <see cref="RuntimeClipPlayer"/>, <see cref="RuntimePoseBuffer"/>,
        /// <see cref="HumanoidBoneBinding"/>, and <see cref="SomaClipPlayerBehaviour"/> without
        /// writing or reading any <c>.vrma</c> file on disk.
        /// </summary>
        public static void VerifyRuntimePlayback()
        {
            GameObject rootObj = null;
            try
            {
                var projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
                var vrmaBefore = Directory.GetFiles(projectRoot, "*.vrma", SearchOption.AllDirectories).Length;

                var soma = SomaAdapter.Skeleton;
                var miniVrm = BuildMinimalVrmSkeleton();
                var clip = BuildAnimatedSomaClip(soma);

                // Build a live Unity Transform hierarchy matching the canonical skeleton.
                rootObj = new GameObject("SomaPlaybackSmokeRig");
                var bones = new Dictionary<HumanoidJoint, Transform>(miniVrm.Count);
                for (var i = 0; i < miniVrm.Count; i++)
                {
                    var semantic = miniVrm.SemanticOf(i);
                    var go = new GameObject(semantic.ToString());
                    var parentIndex = miniVrm.ParentOf(i);
                    go.transform.SetParent(parentIndex < 0 ? rootObj.transform : bones[miniVrm.SemanticOf(parentIndex)], false);
                    go.transform.localPosition = UnityCoordinateBridge.ToUnityPosition(miniVrm.RestLocalPosition(i));
                    go.transform.localRotation = UnityCoordinateBridge.ToUnityRotation(miniVrm.RestLocalRotation(i));
                    bones[semantic] = go.transform;
                }

                var binding = HumanoidBoneBinding.FromResolver(miniVrm, j => bones.TryGetValue(j, out var tr) ? tr : null);
                var playerBehaviour = rootObj.AddComponent<SomaClipPlayerBehaviour>();
                playerBehaviour.Loop = false;
                playerBehaviour.Bind(clip, miniVrm, contactIk: null, useSoma77Expansion: false, binding: binding, rootReference: rootObj.transform);

                // Sample exact frame 0, mid-frame (t = 0.517s, between frames 15 and 16), and exact frame 15 (t = 0.50s).
                var appliedAt0 = playerBehaviour.SampleAt(0.0f);
                var hipsPosAt0 = bones[HumanoidJoint.Hips].position;
                var armRotAt0 = bones[HumanoidJoint.LeftUpperArm].rotation;

                var appliedAtMid = playerBehaviour.SampleAt(0.517f);
                var hipsPosAtMid = bones[HumanoidJoint.Hips].position;
                var armRotAtMid = bones[HumanoidJoint.LeftUpperArm].rotation;

                var appliedAt15 = playerBehaviour.SampleAt(0.5f);
                var bufferAt15 = playerBehaviour.CurrentBuffer;

                if (appliedAt0 != miniVrm.Count || appliedAtMid != miniVrm.Count || appliedAt15 != miniVrm.Count)
                {
                    throw new InvalidOperationException("Expected all " + miniVrm.Count + " bones applied.");
                }

                var armAngleMoved = Quaternion.Angle(armRotAt0, armRotAtMid);
                var hipsMoved = Vector3.Distance(hipsPosAt0, hipsPosAtMid);
                if (armAngleMoved < 5f || hipsMoved < 0.05f)
                {
                    throw new InvalidOperationException(
                        "Rig did not animate as expected (armAngleMoved=" + armAngleMoved + ", hipsMoved=" + hipsMoved + ").");
                }

                // Confirm zero .vrma files were written anywhere in the Unity project during playback.
                var vrmaAfter = Directory.GetFiles(projectRoot, "*.vrma", SearchOption.AllDirectories).Length;
                var vrmaCreated = vrmaAfter - vrmaBefore;
                if (vrmaCreated != 0)
                {
                    throw new InvalidOperationException("Direct playback unexpectedly created " + vrmaCreated + " .vrma file(s).");
                }

                // In-memory parity check: direct RuntimePoseBuffer sample at frame 15 vs VrmaExporter -> VrmaReader.
                var vrmaBytes = VrmaExporter.Export(miniVrm, playerBehaviour.Player.TransferResult);
                var readback = VrmaReader.Read(vrmaBytes);
                if (!readback.IsValid || readback.Samples.Count != clip.FrameCount)
                {
                    throw new InvalidOperationException("In-memory VRMA parity readback failed.");
                }

                var vrmaSkel = readback.Skeleton;
                var vrmaPose15 = readback.Samples[15];
                var vrmaPos15 = vrmaSkel.JointPositions(vrmaPose15);
                var vrmaRot15 = vrmaSkel.WorldRotations(vrmaPose15);

                double maxRotDiffDeg = 0.0;
                double maxPosDiffM = 0.0;
                for (var i = 0; i < vrmaSkel.Count; i++)
                {
                    var semantic = vrmaSkel.SemanticOf(i);
                    var idx = miniVrm.IndexOf(semantic);
                    var posDiff = NumVector3.Distance(vrmaPos15[i], bufferAt15.GetWorldPosition(idx));
                    var rotDiff = QuaternionMath.AngleBetweenDegrees(vrmaRot15[i], bufferAt15.GetWorldRotation(idx));
                    if (posDiff > maxPosDiffM) maxPosDiffM = posDiff;
                    if (rotDiff > maxRotDiffDeg) maxRotDiffDeg = rotDiff;
                }

                if (maxRotDiffDeg > 1e-3 || maxPosDiffM > 1e-5)
                {
                    throw new InvalidOperationException(
                        "Direct playback diverged from VRMA readback: maxRotDiffDeg=" + maxRotDiffDeg +
                        ", maxPosDiffM=" + maxPosDiffM);
                }

                var summary =
                    "VRM-SOMA-RETARGET RUNTIME PLAYBACK OK: " +
                    "clip=" + clip.Name +
                    " frames=" + clip.FrameCount +
                    " sampleT=0.517s" +
                    " joints=" + binding.BoundBoneCount +
                    " armMovedDeg=" + armAngleMoved.ToString("F2", CultureInfo.InvariantCulture) +
                    " hipsMovedM=" + hipsMoved.ToString("F4", CultureInfo.InvariantCulture) +
                    " vrmaParityMaxRotDeg=" + maxRotDiffDeg.ToString("E2", CultureInfo.InvariantCulture) +
                    " vrmaParityMaxPosM=" + maxPosDiffM.ToString("E2", CultureInfo.InvariantCulture) +
                    " vrmaFilesCreated=" + vrmaCreated +
                    " uniVrmAdapter=" + (IsUniVrmAdapterLoaded() ? "loaded" : "absent");

                EmitSummaryAndExit(summary);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("VRM-SOMA-RETARGET RUNTIME PLAYBACK FAILED: " + ex);
                Debug.LogException(ex);
                EditorApplication.Exit(1);
            }
            finally
            {
                if (rootObj != null)
                {
                    UnityEngine.Object.DestroyImmediate(rootObj);
                }
            }
        }

        private static void EmitSummaryAndExit(string summary)
        {
            Console.WriteLine(summary);
            Debug.Log(summary);

            var outFile = Environment.GetEnvironmentVariable("VRM_SOMA_UNITY_VERIFY_OUT");
            if (!string.IsNullOrEmpty(outFile))
            {
                var dir = Path.GetDirectoryName(outFile);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                File.WriteAllText(outFile, summary + "\n");
            }

            EditorApplication.Exit(0);
        }

        private static SomaClip BuildAnimatedSomaClip(Skeleton soma)
        {
            const int frameCount = 31;
            const float fps = 30f;
            var frames = new SomaPose[frameCount];
            var restRoot = soma.RestPosition(soma.RootIndex);

            for (var f = 0; f < frameCount; f++)
            {
                var phase = f / (float)(frameCount - 1);
                var wave = (float)Math.Sin(phase * Math.PI);
                var rotations = new Dictionary<HumanoidJoint, NumQuaternion>
                {
                    { HumanoidJoint.Hips, QuaternionMath.FromAxisAngleDegrees(NumVector3.UnitY, 12f * wave) },
                    { HumanoidJoint.Spine, QuaternionMath.FromAxisAngleDegrees(NumVector3.UnitX, 6f * wave) },
                    { HumanoidJoint.LeftUpperArm, QuaternionMath.FromAxisAngleDegrees(NumVector3.UnitZ, -45f * wave) },
                    { HumanoidJoint.LeftLowerArm, QuaternionMath.FromAxisAngleDegrees(NumVector3.UnitY, -30f * wave) },
                    { HumanoidJoint.RightUpperLeg, QuaternionMath.FromAxisAngleDegrees(NumVector3.UnitX, -20f * wave) },
                    { HumanoidJoint.RightLowerLeg, QuaternionMath.FromAxisAngleDegrees(NumVector3.UnitX, 25f * wave) },
                };

                var root = restRoot + new NumVector3(0f, -0.02f * wave, 0.35f * phase);
                var canonicalPose = soma.PoseFromNormalizedRotations(rotations, root);
                frames[f] = SomaAdapter.Encode(canonicalPose);
            }

            return new SomaClip("upm-runtime-smoke", fps, frames);
        }

        private static Skeleton BuildMinimalVrmSkeleton()
        {
            var id = NumQuaternion.Identity;
            var joints = new[]
            {
                new JointDefinition(HumanoidJoint.Hips, -1, new NumVector3(0f, 0.90f, 0f), id),
                new JointDefinition(HumanoidJoint.Spine, 0, new NumVector3(0f, 0.15f, 0f), id),
                new JointDefinition(HumanoidJoint.Chest, 1, new NumVector3(0f, 0.15f, 0f), id),
                new JointDefinition(HumanoidJoint.Neck, 2, new NumVector3(0f, 0.15f, 0f), id),
                new JointDefinition(HumanoidJoint.Head, 3, new NumVector3(0f, 0.12f, 0f), id),
                new JointDefinition(HumanoidJoint.LeftUpperArm, 2, new NumVector3(0.15f, 0.12f, 0f), id),
                new JointDefinition(HumanoidJoint.LeftLowerArm, 5, new NumVector3(0.25f, 0f, 0f), id),
                new JointDefinition(HumanoidJoint.LeftHand, 6, new NumVector3(0.25f, 0f, 0f), id),
                new JointDefinition(HumanoidJoint.RightUpperArm, 2, new NumVector3(-0.15f, 0.12f, 0f), id),
                new JointDefinition(HumanoidJoint.RightLowerArm, 8, new NumVector3(-0.25f, 0f, 0f), id),
                new JointDefinition(HumanoidJoint.RightHand, 9, new NumVector3(-0.25f, 0f, 0f), id),
                new JointDefinition(HumanoidJoint.LeftUpperLeg, 0, new NumVector3(0.10f, -0.05f, 0f), id),
                new JointDefinition(HumanoidJoint.LeftLowerLeg, 11, new NumVector3(0f, -0.40f, 0f), id),
                new JointDefinition(HumanoidJoint.LeftFoot, 12, new NumVector3(0f, -0.40f, 0f), id),
                new JointDefinition(HumanoidJoint.LeftToes, 13, new NumVector3(0f, -0.05f, 0.12f), id),
                new JointDefinition(HumanoidJoint.RightUpperLeg, 0, new NumVector3(-0.10f, -0.05f, 0f), id),
                new JointDefinition(HumanoidJoint.RightLowerLeg, 15, new NumVector3(0f, -0.40f, 0f), id),
                new JointDefinition(HumanoidJoint.RightFoot, 16, new NumVector3(0f, -0.40f, 0f), id),
                new JointDefinition(HumanoidJoint.RightToes, 17, new NumVector3(0f, -0.05f, 0.12f), id),
            };
            return new Skeleton(new SkeletonDefinition("upm-smoke-vrm", joints, 0, 1.65f));
        }
    }

    internal sealed class VrmSomaRetargetInfoWindow : EditorWindow
    {
        public static void Open()
        {
            var window = GetWindow<VrmSomaRetargetInfoWindow>(true, "VRM SOMA Retarget", true);
            window.minSize = new Vector2(420f, 180f);
            window.Show();
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("VRM SOMA Retarget (UPM)", EditorStyles.boldLabel);
            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("Package", VrmSomaRetargetRuntimeInfo.PackageName);
            EditorGUILayout.LabelField("Package Version", VrmSomaRetargetRuntimeInfo.PackageVersion);
            EditorGUILayout.LabelField("Library Version", VrmSomaRetargetRuntimeInfo.LibraryInformationalVersion);
            EditorGUILayout.LabelField("SOMA Joints", VrmSomaRetargetRuntimeInfo.Soma30JointCount + " / " + VrmSomaRetargetRuntimeInfo.Soma77JointCount);
            EditorGUILayout.LabelField("UniVRM 1.0 Adapter", VrmSomaRetargetMenu.IsUniVrmAdapterLoaded() ? "Active (com.vrmc.vrm detected)" : "Inactive (optional)");
        }
    }
}
