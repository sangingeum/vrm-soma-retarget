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

        /// <summary>
        /// Batch-mode verification entry point for timed animation crossfading between two
        /// <see cref="SomaClip"/> instances inside Unity 6000.7.0f1 without creating <c>.vrma</c> files.
        /// Verifies start == clip A (w=0), midpoint == Blend(A, B, 0.5) (w=0.5), and end == clip B (w=1).
        /// </summary>
        public static void VerifyCrossfade()
        {
            GameObject rootObj = null;
            try
            {
                var projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
                var vrmaBefore = Directory.GetFiles(projectRoot, "*.vrma", SearchOption.AllDirectories).Length;

                var soma = SomaAdapter.Skeleton;
                var miniVrm = BuildMinimalVrmSkeleton();
                var clipA = BuildAnimatedSomaClip(soma);
                var clipB = BuildCounterPoseSomaClip(soma);
                var playerA = RuntimeClipPlayer.FromSomaClip(clipA, miniVrm);
                var playerB = RuntimeClipPlayer.FromSomaClip(clipB, miniVrm);

                rootObj = new GameObject("SomaCrossfadeSmokeRig");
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
                var behaviour = rootObj.AddComponent<SomaClipPlayerBehaviour>();
                behaviour.Loop = true;
                behaviour.Bind(playerA, binding, rootObj.transform);
                behaviour.AdvanceBy(0.30f);

                // Start a 0.40s crossfade from A (at 0.30s) to B (starting at 0.10s).
                behaviour.CrossfadeTo(playerB, durationSeconds: 0.40f, nextLoop: true, nextPlaybackSpeed: 1f, nextStartTime: 0.10f);
                var wStart = behaviour.BlendWeight;
                var refA = new RuntimePoseBuffer(miniVrm);
                var refB = new RuntimePoseBuffer(miniVrm);
                var refBlend = new RuntimePoseBuffer(miniVrm);

                playerA.Sample(0.30f, refA, loop: true);
                var diffStart = MaxRotationDiffDegrees(refA, behaviour.CurrentBuffer);

                // Advance halfway (dt = 0.20s -> w = 0.50; A at 0.50s, B at 0.30s).
                behaviour.AdvanceBy(0.20f);
                var wMid = behaviour.BlendWeight;
                playerA.Sample(0.50f, refA, loop: true);
                playerB.Sample(0.30f, refB, loop: true);
                refBlend.Blend(refA, refB, 0.50f);
                var diffMid = MaxRotationDiffDegrees(refBlend, behaviour.CurrentBuffer);

                // Advance to end (dt = 0.20s -> completed cleanly at B at 0.50s).
                behaviour.AdvanceBy(0.20f);
                var completed = !behaviour.IsCrossfading && ReferenceEquals(behaviour.Player, playerB);
                playerB.Sample(0.50f, refB, loop: true);
                var diffEnd = MaxRotationDiffDegrees(refB, behaviour.CurrentBuffer);

                var vrmaAfter = Directory.GetFiles(projectRoot, "*.vrma", SearchOption.AllDirectories).Length;
                var vrmaCreated = vrmaAfter - vrmaBefore;

                if (diffStart > 1e-3 || diffMid > 1e-3 || diffEnd > 1e-3 || !completed || vrmaCreated != 0)
                {
                    throw new InvalidOperationException(
                        "Crossfade verification failed: diffStart=" + diffStart +
                        ", diffMid=" + diffMid + ", diffEnd=" + diffEnd +
                        ", completed=" + completed + ", vrmaCreated=" + vrmaCreated);
                }

                var summary =
                    "VRM-SOMA-RETARGET CROSSFADE OK: " +
                    "duration=0.40s" +
                    " wStart=" + wStart.ToString("F2", CultureInfo.InvariantCulture) +
                    "(diffADeg=" + diffStart.ToString("E2", CultureInfo.InvariantCulture) + ")" +
                    " wMid=" + wMid.ToString("F2", CultureInfo.InvariantCulture) +
                    "(diffBlendDeg=" + diffMid.ToString("E2", CultureInfo.InvariantCulture) + ")" +
                    " wEnd=1.00(diffBDeg=" + diffEnd.ToString("E2", CultureInfo.InvariantCulture) + ")" +
                    " completed=" + completed +
                    " vrmaFilesCreated=" + vrmaCreated +
                    " uniVrmAdapter=" + (IsUniVrmAdapterLoaded() ? "loaded" : "absent");

                EmitSummaryAndExit(summary);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("VRM-SOMA-RETARGET CROSSFADE FAILED: " + ex);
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

        /// <summary>
        /// Batch-mode verification entry point for <see cref="UnityCharacterProfile"/>, cached rest
        /// pose reuse, per-character <see cref="CharacterRetargetConfig"/>, clip registry playback,
        /// and exact parity with <see cref="TransferClip"/> inside Unity 6000.7.0f1.
        /// </summary>
        public static void VerifyCharacterProfile()
        {
            GameObject rootObj = null;
            try
            {
                var projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
                var vrmaBefore = Directory.GetFiles(projectRoot, "*.vrma", SearchOption.AllDirectories).Length;

                var soma = SomaAdapter.Skeleton;
                var miniVrm = BuildMinimalVrmSkeleton();
                var clipWalk = BuildAnimatedSomaClip(soma);
                var clipCounter = BuildCounterPoseSomaClip(soma);

                rootObj = new GameObject("SomaCharacterProfileSmokeRig");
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

                var config = new CharacterRetargetConfig
                {
                    ContactIk = new ContactIkOptions { Enable = false, FloorClamp = true },
                    UseSoma77Expansion = false,
                    ApplyRootMotion = true,
                };

                var charProfile = UnityCharacterProfile.FromResolver(
                    "upm-smoke-hero",
                    miniVrm,
                    j => bones.TryGetValue(j, out var tr) ? tr : null,
                    config,
                    rootObj.transform);

                // Register two clips on the profile's animation library seam.
                charProfile.RegisterClip("walk", clipWalk);
                charProfile.RegisterClip("counter", clipCounter);

                var restPoseRef1 = charProfile.CachedRestPose;
                var behaviour = rootObj.AddComponent<SomaClipPlayerBehaviour>();
                behaviour.Loop = true;
                behaviour.BindProfile(charProfile);
                behaviour.PlayRegisteredClip("walk", startTime: 0.50f);

                // Compare profile playback at frame 15 (t = 0.50s) directly against TransferClip.Transfer.
                var directTransfer = TransferClip.Transfer(clipWalk, miniVrm, config.ContactIk);
                var expectedPose15 = directTransfer.Poses[15];
                var expectedPos15 = miniVrm.JointPositions(expectedPose15);
                var actualBuf = behaviour.CurrentBuffer;

                double maxRotDiffDeg = 0.0;
                double maxPosDiffM = 0.0;
                for (var i = 0; i < miniVrm.Count; i++)
                {
                    var rDiff = QuaternionMath.AngleBetweenDegrees(expectedPose15.LocalRotations[i], actualBuf.GetLocalRotation(i));
                    var pDiff = NumVector3.Distance(expectedPos15[i], actualBuf.GetWorldPosition(i));
                    if (rDiff > maxRotDiffDeg) maxRotDiffDeg = rDiff;
                    if (pDiff > maxPosDiffM) maxPosDiffM = pDiff;
                }

                // Crossfade by registered clip ID and verify cached rest pose reference was reused.
                behaviour.CrossfadeToRegisteredClip("counter", durationSeconds: 0.30f);
                behaviour.AdvanceBy(0.30f);
                var restReused = ReferenceEquals(restPoseRef1, charProfile.CachedRestPose);
                var switchedToCounter = !behaviour.IsCrossfading &&
                    charProfile.TryGetClip("counter", out var counterPlayer) &&
                    ReferenceEquals(behaviour.Player, counterPlayer);

                var vrmaAfter = Directory.GetFiles(projectRoot, "*.vrma", SearchOption.AllDirectories).Length;
                var vrmaCreated = vrmaAfter - vrmaBefore;

                if (!restReused || !switchedToCounter || maxRotDiffDeg > 1e-3 || maxPosDiffM > 1e-5 || vrmaCreated != 0)
                {
                    throw new InvalidOperationException(
                        "Character profile verification failed: restReused=" + restReused +
                        ", switchedToCounter=" + switchedToCounter +
                        ", maxRotDiffDeg=" + maxRotDiffDeg + ", maxPosDiffM=" + maxPosDiffM +
                        ", vrmaCreated=" + vrmaCreated);
                }

                var summary =
                    "VRM-SOMA-RETARGET CHARACTER PROFILE OK: " +
                    "id=" + charProfile.CharacterId +
                    " bones=" + charProfile.BoundBoneCount +
                    " hipH=" + charProfile.HipHeightMetres.ToString("F3", CultureInfo.InvariantCulture) + "m" +
                    " clips=" + charProfile.RegisteredClipIds.Count +
                    " restCached=" + restReused +
                    " transferParityMaxRotDeg=" + maxRotDiffDeg.ToString("E2", CultureInfo.InvariantCulture) +
                    " transferParityMaxPosM=" + maxPosDiffM.ToString("E2", CultureInfo.InvariantCulture) +
                    " switchedByClipId=" + switchedToCounter +
                    " vrmaFilesCreated=" + vrmaCreated +
                    " uniVrmAdapter=" + (IsUniVrmAdapterLoaded() ? "loaded" : "absent");

                EmitSummaryAndExit(summary);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("VRM-SOMA-RETARGET CHARACTER PROFILE FAILED: " + ex);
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

        /// <summary>
        /// Batch-mode verification entry point for runtime diagnostics: constructs and verifies
        /// all four named cases inside Unity 6000.7.0f1 — missing bone, invalid pose rejection,
        /// retargeting warning forwarding, and planted foot-contact failure — plus a healthy control.
        /// </summary>
        public static void VerifyRuntimeDiagnostics()
        {
            GameObject rootObj = null;
            try
            {
                var soma = SomaAdapter.Skeleton;
                var miniVrm = BuildMinimalVrmSkeleton();

                rootObj = new GameObject("SomaDiagnosticsSmokeRig");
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

                var sinkCount = 0;
                var collector = new RuntimeDiagnosticsCollector(
                    DiagnosticSeverity.Warning,
                    diag =>
                    {
                        sinkCount++;
                        UnityDiagnosticsSink.LogToUnityConsole(diag);
                    });

                // 1. Missing bone: omit LeftHand (required -> Error) and LeftToes (optional -> Warning).
                var profile = UnityCharacterProfile.FromResolver(
                    "diag-smoke-hero",
                    miniVrm,
                    j => (j == HumanoidJoint.LeftHand || j == HumanoidJoint.LeftToes)
                        ? null
                        : (bones.TryGetValue(j, out var tr) ? tr : null),
                    config: null,
                    rootTransform: rootObj.transform,
                    diagnostics: collector);

                var missingHand = collector.Diagnostics.FirstOrDefault(
                    d => d.Code == DiagnosticCodes.RuntimeMissingBone && d.Joint == HumanoidJoint.LeftHand);
                var missingToes = collector.Diagnostics.FirstOrDefault(
                    d => d.Code == DiagnosticCodes.RuntimeMissingBone && d.Joint == HumanoidJoint.LeftToes);
                var beforeDedup = collector.Count;
                profile.BoneBinding.ReportMissingBones(collector);
                var reportedOnce = collector.Count == beforeDedup;

                if (missingHand.Code != DiagnosticCodes.RuntimeMissingBone ||
                    missingHand.Severity != DiagnosticSeverity.Error ||
                    missingToes.Code != DiagnosticCodes.RuntimeMissingBone ||
                    missingToes.Severity != DiagnosticSeverity.Warning ||
                    !reportedOnce)
                {
                    throw new InvalidOperationException("Missing bone diagnostic check failed.");
                }

                // 2. Invalid pose: NaN rotation must be rejected without mutating buffer or rig transform.
                collector.Clear();
                var behaviour = rootObj.AddComponent<SomaClipPlayerBehaviour>();
                behaviour.Diagnostics = collector;
                behaviour.BindProfile(profile);

                var validClip = BuildAnimatedSomaClip(soma);
                behaviour.PlayClip(validClip);
                behaviour.SampleAt(0.50f);
                var armRotBefore = bones[HumanoidJoint.LeftUpperArm].rotation;

                var badRotations = new NumQuaternion[miniVrm.Count];
                for (var i = 0; i < miniVrm.Count; i++)
                {
                    badRotations[i] = miniVrm.RestLocalRotation(i);
                }

                badRotations[miniVrm.IndexOf(HumanoidJoint.LeftUpperArm)] = new NumQuaternion(float.NaN, 0f, 0f, 1f);
                var badPose = new CanonicalPose(badRotations, miniVrm.RestPosition(miniVrm.RootIndex));
                var wroteBad = behaviour.CurrentBuffer.TryWriteFrom(badPose, 0.55f, collector);
                var invalidDiag = collector.Diagnostics.FirstOrDefault(d => d.Code == DiagnosticCodes.RuntimeInvalidPose);
                var armRotAfter = bones[HumanoidJoint.LeftUpperArm].rotation;
                var poseRejected = !wroteBad && Quaternion.Angle(armRotBefore, armRotAfter) < 1e-4f;

                if (!poseRejected ||
                    invalidDiag.Code != DiagnosticCodes.RuntimeInvalidPose ||
                    invalidDiag.Severity != DiagnosticSeverity.Error)
                {
                    throw new InvalidOperationException("Invalid pose rejection check failed.");
                }

                // 3. Retargeting warning: identity rotations under Absolute convention trigger SOMA_TPOSE_CONVENTION_SUSPECTED.
                collector.Clear();
                var identityRots = new NumQuaternion[SomaPose.JointCount];
                var somaRestPositions = soma.RestPositions;
                var restPosCopy = new NumVector3[SomaPose.JointCount];
                for (var i = 0; i < SomaPose.JointCount; i++)
                {
                    identityRots[i] = NumQuaternion.Identity;
                    restPosCopy[i] = somaRestPositions[i];
                }

                var warnPose = new SomaPose(restPosCopy, identityRots);
                var warnClip = new SomaClip(
                    "diag-tpose-warning",
                    30f,
                    new[] { warnPose, warnPose },
                    rotationConvention: SomaRotationConvention.Absolute);
                profile.RegisterClip("warn", warnClip);
                var retargetWarn = collector.Diagnostics.FirstOrDefault(d => d.Code == DiagnosticCodes.TposeConventionSuspected);

                if (retargetWarn.Code != DiagnosticCodes.TposeConventionSuspected ||
                    retargetWarn.Severity != DiagnosticSeverity.Warning)
                {
                    throw new InvalidOperationException("Retargeting warning forwarding check failed.");
                }

                // 4. Contact failure: planted LeftFoot sinking 0.12 m below floor triggers RUNTIME_CONTACT_FAILURE.
                collector.Clear();
                var sunkRoot = soma.RestPosition(soma.RootIndex) + new NumVector3(0f, -0.12f, 0f);
                var sunkCanonical = soma.PoseFromNormalizedRotations(new Dictionary<HumanoidJoint, NumQuaternion>(), sunkRoot);
                var sunkSoma = SomaAdapter.Encode(sunkCanonical);
                var plantedLabels = new IReadOnlyCollection<HumanoidJoint>[]
                {
                    new[] { HumanoidJoint.LeftFoot, HumanoidJoint.RightFoot },
                    new[] { HumanoidJoint.LeftFoot, HumanoidJoint.RightFoot },
                };
                var contactFailClip = new SomaClip(
                    "diag-contact-fail",
                    30f,
                    new[] { sunkSoma, sunkSoma },
                    contactLabelsPerFrame: plantedLabels);
                profile.RegisterClip("contact-fail", contactFailClip);
                behaviour.PlayRegisteredClip("contact-fail", startTime: 0f);
                var contactDiag = collector.Diagnostics.FirstOrDefault(
                    d => d.Code == DiagnosticCodes.RuntimeContactFailure && d.Joint == HumanoidJoint.LeftFoot);

                if (contactDiag.Code != DiagnosticCodes.RuntimeContactFailure ||
                    contactDiag.Severity != DiagnosticSeverity.Warning)
                {
                    throw new InvalidOperationException("Contact failure diagnostic check failed.");
                }

                // 5. Healthy control: sampling a rest-pose clip produces 0 per-frame runtime diagnostics.
                var restSoma = SomaAdapter.Encode(soma.RestPose());
                var healthyClip = new SomaClip("diag-healthy", 30f, new[] { restSoma, restSoma });
                profile.RegisterClip("healthy", healthyClip);
                behaviour.PlayRegisteredClip("healthy", startTime: 0f);
                collector.Clear();
                behaviour.AdvanceBy(0.016f);
                var healthyCount = collector.Count;

                if (healthyCount != 0)
                {
                    throw new InvalidOperationException("Expected 0 runtime diagnostics on healthy sample, got " + healthyCount);
                }

                var summary =
                    "VRM-SOMA-RETARGET DIAGNOSTICS OK: " +
                    "missingBone=" + missingHand.Code + "(" + missingHand.Severity + "+" + missingToes.Severity + ",once=" + reportedOnce + ")" +
                    " invalidPose=" + invalidDiag.Code + "(" + invalidDiag.Severity + ",rejected=" + poseRejected + ")" +
                    " retargetWarn=" + retargetWarn.Code + "(" + retargetWarn.Severity + ")" +
                    " contactFail=" + contactDiag.Code + "(" + contactDiag.Severity + "," + contactDiag.Joint + ")" +
                    " healthyDiagnostics=" + healthyCount +
                    " sinkReceived=" + sinkCount +
                    " uniVrmAdapter=" + (IsUniVrmAdapterLoaded() ? "loaded" : "absent");

                EmitSummaryAndExit(summary);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("VRM-SOMA-RETARGET DIAGNOSTICS FAILED: " + ex);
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

        /// <summary>
        /// Batch-mode verification entry point for opt-in <see cref="HandContactSolver"/> in Unity
        /// 6000.7.0f1: applies a two-handed table/carry target to a live <see cref="RuntimePoseBuffer"/>
        /// and Unity rig, verifies achieved hand distance error and preserved inter-hand spacing, and
        /// verifies out-of-reach clamping + <see cref="DiagnosticCodes.HandContactOutOfReach"/>.
        /// </summary>
        public static void VerifyHandContactIk()
        {
            GameObject rootObj = null;
            try
            {
                var soma = SomaAdapter.Skeleton;
                var miniVrm = BuildMinimalVrmSkeleton();
                var clip = BuildAnimatedSomaClip(soma);

                rootObj = new GameObject("SomaHandIkSmokeRig");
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
                var player = RuntimeClipPlayer.FromSomaClip(clip, miniVrm);
                var buffer = new RuntimePoseBuffer(miniVrm);
                var collector = new RuntimeDiagnosticsCollector(DiagnosticSeverity.Warning);

                player.Sample(0.50f, buffer);

                // Reachable two-handed hold in front of torso (table/box carry in Unity coordinates).
                var leftUnityTarget = new Vector3(-0.22f, 1.05f, 0.32f);
                var rightUnityTarget = new Vector3(0.22f, 1.05f, 0.32f);
                var desiredSpan = Vector3.Distance(leftUnityTarget, rightUnityTarget);

                var targets = new[]
                {
                    UnityCoordinateBridge.ToCanonicalHandTarget(
                        HumanoidJoint.LeftHand,
                        leftUnityTarget,
                        unitySurfaceNormal: Vector3.up,
                        unityElbowPoleHint: new Vector3(-0.35f, -0.5f, -0.8f),
                        rootReference: rootObj.transform),
                    UnityCoordinateBridge.ToCanonicalHandTarget(
                        HumanoidJoint.RightHand,
                        rightUnityTarget,
                        unitySurfaceNormal: Vector3.up,
                        unityElbowPoleHint: new Vector3(0.35f, -0.5f, -0.8f),
                        rootReference: rootObj.transform),
                };

                var solved = HandContactSolver.SolveBuffer(buffer, targets, HandContactOptions.Default, collector);
                binding.Apply(buffer, rootObj.transform, collector);

                var leftIdx = miniVrm.IndexOf(HumanoidJoint.LeftHand);
                var rightIdx = miniVrm.IndexOf(HumanoidJoint.RightHand);
                var leftErr = Vector3.Distance(bones[HumanoidJoint.LeftHand].position, leftUnityTarget);
                var rightErr = Vector3.Distance(bones[HumanoidJoint.RightHand].position, rightUnityTarget);
                var actualSpan = Vector3.Distance(bones[HumanoidJoint.LeftHand].position, bones[HumanoidJoint.RightHand].position);
                var spanErr = Math.Abs(actualSpan - desiredSpan);

                // Out-of-reach probe: target 2.5 m ahead must clamp cleanly and emit RETARGET_HAND_CONTACT_OUT_OF_REACH.
                var unreachable = new[]
                {
                    UnityCoordinateBridge.ToCanonicalHandTarget(
                        HumanoidJoint.LeftHand,
                        new Vector3(-0.20f, 1.10f, 2.50f),
                        rootReference: rootObj.transform),
                };
                HandContactSolver.SolveBuffer(buffer, unreachable, HandContactOptions.Default, collector);
                var outOfReachDiag = collector.Diagnostics.FirstOrDefault(
                    d => d.Code == DiagnosticCodes.HandContactOutOfReach && d.Joint == HumanoidJoint.LeftHand);
                var clampedDist = NumVector3.Distance(
                    buffer.GetWorldPosition(miniVrm.IndexOf(HumanoidJoint.LeftUpperArm)),
                    buffer.GetWorldPosition(leftIdx));

                if (!solved || leftErr > 1e-3f || rightErr > 1e-3f || spanErr > 1e-3f ||
                    outOfReachDiag.Code != DiagnosticCodes.HandContactOutOfReach || clampedDist > 0.51f)
                {
                    throw new InvalidOperationException(
                        "Hand contact IK verification failed: solved=" + solved +
                        ", leftErr=" + leftErr + ", rightErr=" + rightErr + ", spanErr=" + spanErr +
                        ", diag=" + outOfReachDiag.Code + ", clampedDist=" + clampedDist);
                }

                var summary =
                    "VRM-SOMA-RETARGET HAND CONTACT IK OK: " +
                    "leftErrM=" + leftErr.ToString("E2", CultureInfo.InvariantCulture) +
                    " rightErrM=" + rightErr.ToString("E2", CultureInfo.InvariantCulture) +
                    " carrySpanErrM=" + spanErr.ToString("E2", CultureInfo.InvariantCulture) +
                    " outOfReachDiag=" + outOfReachDiag.Code + "(" + outOfReachDiag.Severity + ")" +
                    " clampedReachM=" + clampedDist.ToString("F4", CultureInfo.InvariantCulture) +
                    " uniVrmAdapter=" + (IsUniVrmAdapterLoaded() ? "loaded" : "absent");

                EmitSummaryAndExit(summary);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("VRM-SOMA-RETARGET HAND CONTACT IK FAILED: " + ex);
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

        /// <summary>
        /// Batch-mode verification entry point for <see cref="TwoHandConstraint"/> in Unity
        /// 6000.7.0f1: resolves two conflicting grasp targets (0.56 m apart) to a 0.34 m object
        /// span symmetrically via <see cref="HandContactSolver.SolveTwoHandBuffer"/>, verifies
        /// achieved span and midpoint on the Unity rig, and verifies an unreachable span emits
        /// <see cref="DiagnosticCodes.TwoHandSpanUnreachable"/>.
        /// </summary>
        public static void VerifyTwoHandConstraint()
        {
            GameObject rootObj = null;
            try
            {
                var soma = SomaAdapter.Skeleton;
                var miniVrm = BuildMinimalVrmSkeleton();
                var clip = BuildAnimatedSomaClip(soma);

                rootObj = new GameObject("SomaTwoHandSmokeRig");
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
                var player = RuntimeClipPlayer.FromSomaClip(clip, miniVrm);
                var buffer = new RuntimePoseBuffer(miniVrm);
                var collector = new RuntimeDiagnosticsCollector(DiagnosticSeverity.Warning);

                player.Sample(0.50f, buffer);

                // Conflicting targets: 0.56 m apart, constrained symmetrically to a 0.34 m object width.
                var rawLeftUnity = new Vector3(-0.28f, 1.05f, 0.30f);
                var rawRightUnity = new Vector3(0.28f, 1.05f, 0.30f);
                var expectedMidUnity = 0.5f * (rawLeftUnity + rawRightUnity);
                const float requiredSpan = 0.34f;

                var constraint = UnityCoordinateBridge.ToCanonicalTwoHandConstraint(
                    spanMetres: requiredSpan,
                    leftUnityPosition: rawLeftUnity,
                    rightUnityPosition: rawRightUnity,
                    leftDistributionBias: 0.5f,
                    rootReference: rootObj.transform);

                var solved = HandContactSolver.SolveTwoHandBuffer(buffer, constraint, HandContactOptions.Default, collector);
                binding.Apply(buffer, rootObj.transform, collector);

                var leftPos = bones[HumanoidJoint.LeftHand].position;
                var rightPos = bones[HumanoidJoint.RightHand].position;
                var achievedSpan = Vector3.Distance(leftPos, rightPos);
                var spanErr = Math.Abs(achievedSpan - requiredSpan);
                var midErr = Vector3.Distance(0.5f * (leftPos + rightPos), expectedMidUnity);
                var healthyDiags = collector.Count;

                // Impossible span probe (2.40 m > avatar wingspan) -> clamped + RETARGET_TWO_HAND_SPAN_UNREACHABLE.
                var impossible = UnityCoordinateBridge.ToCanonicalTwoHandConstraint(
                    spanMetres: 2.40f,
                    leftUnityPosition: rawLeftUnity,
                    rightUnityPosition: rawRightUnity,
                    rootReference: rootObj.transform);
                HandContactSolver.SolveTwoHandBuffer(buffer, impossible, HandContactOptions.Default, collector);
                var spanDiag = collector.Diagnostics.FirstOrDefault(d => d.Code == DiagnosticCodes.TwoHandSpanUnreachable);

                if (!solved || spanErr > 1e-3f || midErr > 1e-3f || healthyDiags != 0 ||
                    spanDiag.Code != DiagnosticCodes.TwoHandSpanUnreachable)
                {
                    throw new InvalidOperationException(
                        "Two-hand constraint verification failed: solved=" + solved +
                        ", spanErr=" + spanErr + ", midErr=" + midErr +
                        ", healthyDiags=" + healthyDiags + ", spanDiag=" + spanDiag.Code);
                }

                var summary =
                    "VRM-SOMA-RETARGET TWO-HAND CONSTRAINT OK: " +
                    "requiredSpanM=" + requiredSpan.ToString("F2", CultureInfo.InvariantCulture) +
                    " achievedSpanM=" + achievedSpan.ToString("F6", CultureInfo.InvariantCulture) +
                    " spanErrM=" + spanErr.ToString("E2", CultureInfo.InvariantCulture) +
                    " midErrM=" + midErr.ToString("E2", CultureInfo.InvariantCulture) +
                    " unreachableDiag=" + spanDiag.Code + "(" + spanDiag.Severity + ")" +
                    " uniVrmAdapter=" + (IsUniVrmAdapterLoaded() ? "loaded" : "absent");

                EmitSummaryAndExit(summary);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("VRM-SOMA-RETARGET TWO-HAND CONSTRAINT FAILED: " + ex);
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

        private static double MaxRotationDiffDegrees(RuntimePoseBuffer expected, RuntimePoseBuffer actual)
        {
            double maxDeg = 0.0;
            for (var i = 0; i < expected.JointCount; i++)
            {
                var diff = QuaternionMath.AngleBetweenDegrees(expected.GetLocalRotation(i), actual.GetLocalRotation(i));
                if (diff > maxDeg)
                {
                    maxDeg = diff;
                }
            }

            return maxDeg;
        }

        private static SomaClip BuildCounterPoseSomaClip(Skeleton soma)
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
                    { HumanoidJoint.Hips, QuaternionMath.FromAxisAngleDegrees(NumVector3.UnitY, -15f * wave) },
                    { HumanoidJoint.RightUpperArm, QuaternionMath.FromAxisAngleDegrees(NumVector3.UnitZ, 60f * wave) },
                    { HumanoidJoint.RightLowerArm, QuaternionMath.FromAxisAngleDegrees(NumVector3.UnitY, 35f * wave) },
                    { HumanoidJoint.LeftUpperLeg, QuaternionMath.FromAxisAngleDegrees(NumVector3.UnitX, -25f * wave) },
                };

                var root = restRoot + new NumVector3(0.20f * phase, 0f, 0.40f * phase);
                var canonicalPose = soma.PoseFromNormalizedRotations(rotations, root);
                frames[f] = SomaAdapter.Encode(canonicalPose);
            }

            return new SomaClip("upm-crossfade-target", fps, frames);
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
