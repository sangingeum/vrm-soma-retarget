using System;
using System.Collections.Generic;
using UnityEngine;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Retarget;
using CanonicalPose = VrmSomaRetarget.Canonical.Pose;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace VrmSomaRetarget.Unity
{
    /// <summary>
    /// Converts coordinates between VrmSomaRetarget's glTF 2.0 right-handed space (+Y up, +Z forward, metres)
    /// and Unity's left-handed space (+Y up, +Z forward, metres), and applies canonical poses onto a standard
    /// Unity <see cref="Animator"/> without any UniVRM dependency.
    /// </summary>
    public static class UnityCoordinateBridge
    {
        /// <summary>Converts a glTF right-handed position to Unity left-handed space: (-x, y, z).</summary>
        public static Vector3 ToUnityPosition(NumVector3 gltfPosition)
        {
            return new Vector3(-gltfPosition.X, gltfPosition.Y, gltfPosition.Z);
        }

        /// <summary>Converts a Unity left-handed position to glTF right-handed space: (-x, y, z).</summary>
        public static NumVector3 ToGltfPosition(Vector3 unityPosition)
        {
            return new NumVector3(-unityPosition.x, unityPosition.y, unityPosition.z);
        }

        /// <summary>Converts a glTF right-handed quaternion to Unity left-handed space: (x, -y, -z, w).</summary>
        public static Quaternion ToUnityRotation(NumQuaternion gltfRotation)
        {
            return new Quaternion(gltfRotation.X, -gltfRotation.Y, -gltfRotation.Z, gltfRotation.W);
        }

        /// <summary>Converts a Unity left-handed quaternion to glTF right-handed space: (x, -y, -z, w).</summary>
        public static NumQuaternion ToGltfRotation(Quaternion unityRotation)
        {
            return new NumQuaternion(unityRotation.x, -unityRotation.y, -unityRotation.z, unityRotation.w);
        }

        /// <summary>
        /// Builds a canonical <see cref="HandContactTarget"/> from Unity world-space (or character-local
        /// when <paramref name="rootReference"/> is null) coordinates for <see cref="HandContactSolver"/>.
        /// </summary>
        public static HandContactTarget ToCanonicalHandTarget(
            HumanoidJoint hand,
            Vector3 unityPosition,
            Quaternion? unityRotation = null,
            Vector3? unitySurfaceNormal = null,
            Vector3? unityElbowPoleHint = null,
            float weight = 1f,
            Transform rootReference = null)
        {
            var localPos = rootReference != null
                ? rootReference.InverseTransformPoint(unityPosition)
                : unityPosition;

            NumQuaternion? canonicalRot = null;
            if (unityRotation.HasValue)
            {
                var localRot = rootReference != null
                    ? Quaternion.Inverse(rootReference.rotation) * unityRotation.Value
                    : unityRotation.Value;
                canonicalRot = ToGltfRotation(localRot);
            }

            NumVector3? canonicalNormal = null;
            if (unitySurfaceNormal.HasValue)
            {
                var localNormal = rootReference != null
                    ? rootReference.InverseTransformDirection(unitySurfaceNormal.Value)
                    : unitySurfaceNormal.Value;
                canonicalNormal = ToGltfPosition(localNormal);
            }

            NumVector3? canonicalPole = null;
            if (unityElbowPoleHint.HasValue)
            {
                var localPole = rootReference != null
                    ? rootReference.InverseTransformDirection(unityElbowPoleHint.Value)
                    : unityElbowPoleHint.Value;
                canonicalPole = ToGltfPosition(localPole);
            }

            return new HandContactTarget
            {
                Hand = hand,
                Position = ToGltfPosition(localPos),
                Rotation = canonicalRot,
                SurfaceNormal = canonicalNormal,
                ElbowPoleHint = canonicalPole,
                Weight = weight,
            };
        }

        /// <summary>
        /// Builds a canonical <see cref="TwoHandConstraint"/> from optional Unity world-space (or
        /// character-local when <paramref name="rootReference"/> is null) left and right hand
        /// grasp positions and required object span in metres.
        /// </summary>
        public static TwoHandConstraint ToCanonicalTwoHandConstraint(
            float spanMetres,
            Vector3? leftUnityPosition = null,
            Vector3? rightUnityPosition = null,
            float leftDistributionBias = 0.5f,
            float spanToleranceMetres = 0.005f,
            float weight = 1f,
            Transform rootReference = null)
        {
            HandContactTarget left = leftUnityPosition.HasValue
                ? ToCanonicalHandTarget(HumanoidJoint.LeftHand, leftUnityPosition.Value, weight: weight, rootReference: rootReference)
                : null;
            HandContactTarget right = rightUnityPosition.HasValue
                ? ToCanonicalHandTarget(HumanoidJoint.RightHand, rightUnityPosition.Value, weight: weight, rootReference: rootReference)
                : null;

            return new TwoHandConstraint
            {
                LeftTarget = left,
                RightTarget = right,
                SpanMetres = spanMetres,
                LeftDistributionBias = leftDistributionBias,
                SpanToleranceMetres = spanToleranceMetres,
                Weight = weight,
            };
        }

        /// <summary>
        /// Captures the world rest rotations of every mapped humanoid bone on an <see cref="Animator"/>
        /// for rest-normalised delta application via <see cref="ApplyRestNormalizedPose"/>.
        /// </summary>
        public static Dictionary<HumanoidJoint, Quaternion> CaptureRestWorldRotations(Animator animator, Skeleton skeleton)
        {
            if (animator == null)
            {
                throw new ArgumentNullException(nameof(animator));
            }

            if (skeleton == null)
            {
                throw new ArgumentNullException(nameof(skeleton));
            }

            var restRotations = new Dictionary<HumanoidJoint, Quaternion>(skeleton.Count);
            for (var i = 0; i < skeleton.Count; i++)
            {
                var semantic = skeleton.SemanticOf(i);
                if (!HumanoidBoneMap.TryToUnityBone(semantic, out var unityBone))
                {
                    continue;
                }

                var boneTransform = animator.GetBoneTransform(unityBone);
                if (boneTransform != null)
                {
                    restRotations[semantic] = boneTransform.rotation;
                }
            }

            return restRotations;
        }

        /// <summary>
        /// Applies a canonical <see cref="Pose"/> onto a Unity humanoid <see cref="Animator"/> using
        /// rest-normalised world deltas (<c>world = delta * restWorld</c>) and root hips translation.
        /// Returns the number of humanoid bone transforms updated.
        /// </summary>
        public static int ApplyRestNormalizedPose(
            Animator animator,
            Skeleton skeleton,
            CanonicalPose pose,
            IReadOnlyDictionary<HumanoidJoint, Quaternion> restWorldRotations,
            Transform rootReference = null)
        {
            if (animator == null)
            {
                throw new ArgumentNullException(nameof(animator));
            }

            if (skeleton == null)
            {
                throw new ArgumentNullException(nameof(skeleton));
            }

            if (pose == null)
            {
                throw new ArgumentNullException(nameof(pose));
            }

            if (restWorldRotations == null)
            {
                throw new ArgumentNullException(nameof(restWorldRotations));
            }

            var worldDeltas = skeleton.WorldDeltas(pose);
            var appliedCount = 0;

            for (var i = 0; i < skeleton.Count; i++)
            {
                var semantic = skeleton.SemanticOf(i);
                if (!HumanoidBoneMap.TryToUnityBone(semantic, out var unityBone))
                {
                    continue;
                }

                var boneTransform = animator.GetBoneTransform(unityBone);
                if (boneTransform == null)
                {
                    continue;
                }

                if (!restWorldRotations.TryGetValue(semantic, out var restWorld))
                {
                    continue;
                }

                var unityDelta = ToUnityRotation(worldDeltas[i]);
                boneTransform.rotation = unityDelta * restWorld;
                appliedCount++;

                if (i == skeleton.RootIndex)
                {
                    var localHipsPos = ToUnityPosition(pose.RootTranslation);
                    boneTransform.position = rootReference != null
                        ? rootReference.TransformPoint(localHipsPos)
                        : localHipsPos;
                }
            }

            return appliedCount;
        }

        /// <summary>
        /// Applies a pre-evaluated <see cref="RuntimePoseBuffer"/> directly onto a Unity humanoid
        /// <see cref="Animator"/> using its cached <see cref="RuntimePoseBuffer.WorldDeltas"/>
        /// without allocating <c>WorldDeltas</c> arrays per frame.
        /// </summary>
        public static int ApplyPoseBuffer(
            Animator animator,
            RuntimePoseBuffer buffer,
            IReadOnlyDictionary<HumanoidJoint, Quaternion> restWorldRotations,
            Transform rootReference = null)
        {
            if (animator == null)
            {
                throw new ArgumentNullException(nameof(animator));
            }

            if (buffer == null)
            {
                throw new ArgumentNullException(nameof(buffer));
            }

            if (restWorldRotations == null)
            {
                throw new ArgumentNullException(nameof(restWorldRotations));
            }

            var skeleton = buffer.Skeleton;
            var appliedCount = 0;

            for (var i = 0; i < skeleton.Count; i++)
            {
                var semantic = skeleton.SemanticOf(i);
                if (!HumanoidBoneMap.TryToUnityBone(semantic, out var unityBone))
                {
                    continue;
                }

                var boneTransform = animator.GetBoneTransform(unityBone);
                if (boneTransform == null)
                {
                    continue;
                }

                if (!restWorldRotations.TryGetValue(semantic, out var restWorld))
                {
                    continue;
                }

                var unityDelta = ToUnityRotation(buffer.GetWorldDelta(i));
                boneTransform.rotation = unityDelta * restWorld;
                appliedCount++;

                if (i == skeleton.RootIndex)
                {
                    var localHipsPos = ToUnityPosition(buffer.RootTranslation);
                    boneTransform.position = rootReference != null
                        ? rootReference.TransformPoint(localHipsPos)
                        : localHipsPos;
                }
            }

            return appliedCount;
        }
    }
}
