using System;
using UnityEngine;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Retarget;

namespace VrmSomaRetarget.Unity
{
    /// <summary>
    /// Pre-bound mapping from a canonical <see cref="Skeleton"/>'s joint indices to Unity
    /// <see cref="Transform"/> references and their captured rest world rotations.
    /// Created once when binding a character so per-frame <see cref="Apply"/> calls allocate
    /// zero memory and avoid <c>Animator.GetBoneTransform</c> lookups inside <c>Update</c>.
    /// </summary>
    public sealed class HumanoidBoneBinding
    {
        private readonly Skeleton _skeleton;
        private readonly Transform[] _bones;
        private readonly Quaternion[] _restWorldRotations;
        private readonly bool[] _bound;

        private HumanoidBoneBinding(
            Skeleton skeleton,
            Transform[] bones,
            Quaternion[] restWorldRotations,
            bool[] bound,
            int boundBoneCount)
        {
            _skeleton = skeleton;
            _bones = bones;
            _restWorldRotations = restWorldRotations;
            _bound = bound;
            BoundBoneCount = boundBoneCount;
        }

        /// <summary>The canonical skeleton whose joint indexing this binding matches.</summary>
        public Skeleton Skeleton => _skeleton;

        /// <summary>Number of humanoid bones resolved and ready for per-frame application.</summary>
        public int BoundBoneCount { get; }

        /// <summary>
        /// Binds every mapped humanoid bone of a Unity <see cref="Animator"/> and captures its
        /// current world rotation as the rest orientation.
        /// </summary>
        public static HumanoidBoneBinding FromAnimator(Animator animator, Skeleton skeleton)
        {
            if (animator == null)
            {
                throw new ArgumentNullException(nameof(animator));
            }

            return FromResolver(skeleton, joint =>
            {
                if (!HumanoidBoneMap.TryToUnityBone(joint, out var unityBone))
                {
                    return null;
                }

                return animator.GetBoneTransform(unityBone);
            });
        }

        /// <summary>
        /// Binds humanoid bones using a custom resolver (for example, a UniVRM <c>Vrm10Instance</c>
        /// or a synthetic rig) and captures each resolved bone's world rotation as rest.
        /// </summary>
        public static HumanoidBoneBinding FromResolver(Skeleton skeleton, Func<HumanoidJoint, Transform> boneResolver)
        {
            if (skeleton == null)
            {
                throw new ArgumentNullException(nameof(skeleton));
            }

            if (boneResolver == null)
            {
                throw new ArgumentNullException(nameof(boneResolver));
            }

            var count = skeleton.Count;
            var bones = new Transform[count];
            var restRotations = new Quaternion[count];
            var bound = new bool[count];
            var boundCount = 0;

            for (var i = 0; i < count; i++)
            {
                var boneTransform = boneResolver(skeleton.SemanticOf(i));
                if (boneTransform == null)
                {
                    continue;
                }

                bones[i] = boneTransform;
                restRotations[i] = boneTransform.rotation;
                bound[i] = true;
                boundCount++;
            }

            return new HumanoidBoneBinding(skeleton, bones, restRotations, bound, boundCount);
        }

        /// <summary>
        /// Applies a <see cref="RuntimePoseBuffer"/> directly onto the bound Unity transforms
        /// without allocating memory or reading any <c>.vrma</c> file.
        /// Returns the number of bone transforms updated.
        /// </summary>
        public int Apply(RuntimePoseBuffer buffer, Transform rootReference = null)
        {
            if (buffer == null)
            {
                throw new ArgumentNullException(nameof(buffer));
            }

            if (buffer.JointCount != _bones.Length)
            {
                throw new ArgumentException(
                    "RuntimePoseBuffer joint count (" + buffer.JointCount +
                    ") does not match binding (" + _bones.Length + ").",
                    nameof(buffer));
            }

            var rootIndex = _skeleton.RootIndex;
            var applied = 0;

            for (var i = 0; i < _bones.Length; i++)
            {
                if (!_bound[i])
                {
                    continue;
                }

                var bone = _bones[i];
                if (bone == null)
                {
                    continue;
                }

                var unityDelta = UnityCoordinateBridge.ToUnityRotation(buffer.GetWorldDelta(i));
                bone.rotation = unityDelta * _restWorldRotations[i];
                applied++;

                if (i == rootIndex)
                {
                    var localHipsPos = UnityCoordinateBridge.ToUnityPosition(buffer.RootTranslation);
                    bone.position = rootReference != null
                        ? rootReference.TransformPoint(localHipsPos)
                        : localHipsPos;
                }
            }

            return applied;
        }
    }
}
