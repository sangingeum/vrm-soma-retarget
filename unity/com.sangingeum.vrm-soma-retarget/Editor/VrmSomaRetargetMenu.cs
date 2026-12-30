using System;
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
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace VrmSomaRetarget.Unity.Editor
{
    /// <summary>
    /// Editor menu, status window, and headless verification entry point for the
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
        /// Batch-mode verification entry point:
        /// <c>Unity -batchmode -nographics -quit -projectPath &lt;p&gt; -executeMethod VrmSomaRetarget.Unity.Editor.VrmSomaRetargetMenu.VerifyPackageLoaded</c>
        /// Exercises the compiled <c>VrmSomaRetarget</c> core assembly end to end inside Unity
        /// (SOMA pose transfer onto a canonical VRM skeleton, VRMA export via <c>Utf8JsonWriter</c>,
        /// and VRMA readback via <c>JsonDocument</c>) and reports whether the optional UniVRM adapter
        /// assembly is active.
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

                // Verify both System.Text.Json write (Utf8JsonWriter) and read (JsonDocument) inside Unity.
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
            catch (Exception ex)
            {
                Console.Error.WriteLine("VRM-SOMA-RETARGET UPM VERIFY FAILED: " + ex);
                Debug.LogException(ex);
                EditorApplication.Exit(1);
            }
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
