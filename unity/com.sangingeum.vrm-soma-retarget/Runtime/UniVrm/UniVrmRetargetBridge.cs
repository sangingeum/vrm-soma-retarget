#if VRM_SOMA_UNIVRM_10
using System;
using System.Collections.Generic;
using UnityEngine;
using UniVRM10;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Retarget;
using CanonicalPose = VrmSomaRetarget.Canonical.Pose;

namespace VrmSomaRetarget.Unity.UniVrm
{
    /// <summary>
    /// Optional UniVRM 1.0 adapter assembly, compiled only when <c>com.vrmc.vrm</c> (&gt;= 0.120.0)
    /// is installed in the host Unity project. Bridges canonical <see cref="Skeleton"/> /
    /// <see cref="Pose"/> outputs onto a loaded <see cref="Vrm10Instance"/> (both VRM 1.0 and
    /// UniVRM-migrated VRM 0.x avatars).
    /// </summary>
    public static class UniVrmRetargetBridge
    {
        /// <summary>
        /// Captures the world rest rotations of every humanoid bone on a loaded
        /// <see cref="Vrm10Instance"/> before animation is applied.
        /// </summary>
        public static Dictionary<HumanoidJoint, Quaternion> CaptureRestWorldRotations(
            Vrm10Instance instance,
            Skeleton canonicalSkeleton)
        {
            if (instance == null)
            {
                throw new ArgumentNullException(nameof(instance));
            }

            if (canonicalSkeleton == null)
            {
                throw new ArgumentNullException(nameof(canonicalSkeleton));
            }

            var humanoid = instance.Humanoid;
            if (humanoid == null)
            {
                throw new InvalidOperationException("Vrm10Instance has no Humanoid component.");
            }

            var restRotations = new Dictionary<HumanoidJoint, Quaternion>(canonicalSkeleton.Count);
            for (var i = 0; i < canonicalSkeleton.Count; i++)
            {
                var semantic = canonicalSkeleton.SemanticOf(i);
                if (!HumanoidBoneMap.TryToUnityBone(semantic, out var unityBone))
                {
                    continue;
                }

                var boneTransform = humanoid.GetBoneTransform(unityBone);
                if (boneTransform != null)
                {
                    restRotations[semantic] = boneTransform.rotation;
                }
            }

            return restRotations;
        }

        /// <summary>
        /// Applies a canonical <see cref="Pose"/> onto a loaded <see cref="Vrm10Instance"/> using
        /// rest-normalised world deltas (<c>world = delta * restWorld</c>) and root hips position.
        /// This delta form preserves exact poses on both VRM 1.0 and UniVRM-migrated VRM 0.x rigs.
        /// Returns the number of humanoid bone transforms updated.
        /// </summary>
        public static int ApplyRestNormalizedPose(
            Vrm10Instance instance,
            Skeleton canonicalSkeleton,
            CanonicalPose canonicalPose,
            IReadOnlyDictionary<HumanoidJoint, Quaternion> restWorldRotations)
        {
            if (instance == null)
            {
                throw new ArgumentNullException(nameof(instance));
            }

            if (canonicalSkeleton == null)
            {
                throw new ArgumentNullException(nameof(canonicalSkeleton));
            }

            if (canonicalPose == null)
            {
                throw new ArgumentNullException(nameof(canonicalPose));
            }

            if (restWorldRotations == null)
            {
                throw new ArgumentNullException(nameof(restWorldRotations));
            }

            var humanoid = instance.Humanoid;
            if (humanoid == null)
            {
                throw new InvalidOperationException("Vrm10Instance has no Humanoid component.");
            }

            var worldDeltas = canonicalSkeleton.WorldDeltas(canonicalPose);
            var appliedCount = 0;

            for (var i = 0; i < canonicalSkeleton.Count; i++)
            {
                var semantic = canonicalSkeleton.SemanticOf(i);
                if (!HumanoidBoneMap.TryToUnityBone(semantic, out var unityBone))
                {
                    continue;
                }

                var boneTransform = humanoid.GetBoneTransform(unityBone);
                if (boneTransform == null)
                {
                    continue;
                }

                if (!restWorldRotations.TryGetValue(semantic, out var restWorld))
                {
                    continue;
                }

                var unityDelta = UnityCoordinateBridge.ToUnityRotation(worldDeltas[i]);
                boneTransform.rotation = unityDelta * restWorld;
                appliedCount++;

                if (i == canonicalSkeleton.RootIndex)
                {
                    var localHipsPos = UnityCoordinateBridge.ToUnityPosition(canonicalPose.RootTranslation);
                    boneTransform.position = instance.transform.TransformPoint(localHipsPos);
                }
            }

            return appliedCount;
        }

        /// <summary>
        /// Creates a pre-bound <see cref="HumanoidBoneBinding"/> for a loaded
        /// <see cref="Vrm10Instance"/> so subsequent <see cref="ApplyPoseBuffer"/> calls allocate
        /// zero memory per frame.
        /// </summary>
        public static HumanoidBoneBinding CreateBoneBinding(
            Vrm10Instance instance,
            Skeleton canonicalSkeleton,
            RuntimeDiagnosticsCollector diagnostics = null)
        {
            if (instance == null)
            {
                throw new ArgumentNullException(nameof(instance));
            }

            var humanoid = instance.Humanoid;
            if (humanoid == null)
            {
                throw new InvalidOperationException("Vrm10Instance has no Humanoid component.");
            }

            return HumanoidBoneBinding.FromResolver(
                canonicalSkeleton,
                joint =>
                {
                    if (!HumanoidBoneMap.TryToUnityBone(joint, out var unityBone))
                    {
                        return null;
                    }

                    return humanoid.GetBoneTransform(unityBone);
                },
                diagnostics);
        }

        /// <summary>
        /// Creates a <see cref="UnityCharacterProfile"/> bound to a loaded <see cref="Vrm10Instance"/>
        /// (caching both the canonical rest pose and UniVRM bone transforms once).
        /// </summary>
        public static UnityCharacterProfile CreateCharacterProfile(
            string characterId,
            Vrm10Instance instance,
            Skeleton canonicalSkeleton,
            CharacterRetargetConfig config = null,
            RuntimeDiagnosticsCollector diagnostics = null)
        {
            var binding = CreateBoneBinding(instance, canonicalSkeleton, diagnostics);
            var profile = new CharacterRetargetProfile(characterId, canonicalSkeleton, config);
            return new UnityCharacterProfile(profile, binding, instance.transform, diagnostics);
        }

        /// <summary>
        /// Applies a <see cref="RuntimePoseBuffer"/> directly onto a <see cref="Vrm10Instance"/>
        /// using a pre-bound <see cref="HumanoidBoneBinding"/> (zero per-frame allocations, no
        /// <c>.vrma</c> file required).
        /// </summary>
        public static int ApplyPoseBuffer(
            Vrm10Instance instance,
            RuntimePoseBuffer buffer,
            HumanoidBoneBinding binding,
            RuntimeDiagnosticsCollector diagnostics = null)
        {
            if (instance == null)
            {
                throw new ArgumentNullException(nameof(instance));
            }

            if (binding == null)
            {
                throw new ArgumentNullException(nameof(binding));
            }

            return binding.Apply(buffer, instance.transform, diagnostics);
        }
    }
}
#endif
