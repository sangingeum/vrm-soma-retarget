using System;
using System.Collections.Generic;
using Unity.Collections;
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
        private readonly HumanoidJoint[] _missingBones;

        private HumanoidBoneBinding(
            Skeleton skeleton,
            Transform[] bones,
            Quaternion[] restWorldRotations,
            bool[] bound,
            int boundBoneCount,
            HumanoidJoint[] missingBones)
        {
            _skeleton = skeleton;
            _bones = bones;
            _restWorldRotations = restWorldRotations;
            _bound = bound;
            BoundBoneCount = boundBoneCount;
            _missingBones = missingBones;
        }

        /// <summary>The canonical skeleton whose joint indexing this binding matches.</summary>
        public Skeleton Skeleton => _skeleton;

        /// <summary>Number of humanoid bones resolved and ready for per-frame application.</summary>
        public int BoundBoneCount { get; }

        /// <summary>Humanoid joints present in <see cref="Skeleton"/> that resolved to <c>null</c> at bind time.</summary>
        public IReadOnlyList<HumanoidJoint> MissingBones => _missingBones;

        /// <summary>
        /// Binds every mapped humanoid bone of a Unity <see cref="Animator"/> and captures its
        /// current world rotation as the rest orientation. Reports any unresolved bone once to
        /// <paramref name="diagnostics"/> under <see cref="DiagnosticCodes.RuntimeMissingBone"/>.
        /// </summary>
        public static HumanoidBoneBinding FromAnimator(
            Animator animator,
            Skeleton skeleton,
            RuntimeDiagnosticsCollector diagnostics = null)
        {
            if (animator == null)
            {
                throw new ArgumentNullException(nameof(animator));
            }

            return FromResolver(
                skeleton,
                joint =>
                {
                    if (!HumanoidBoneMap.TryToUnityBone(joint, out var unityBone))
                    {
                        return null;
                    }

                    return animator.GetBoneTransform(unityBone);
                },
                diagnostics);
        }

        /// <summary>
        /// Binds humanoid bones using a custom resolver (for example, a UniVRM <c>Vrm10Instance</c>
        /// or a synthetic rig) and captures each resolved bone's world rotation as rest. Reports
        /// any unresolved bone once to <paramref name="diagnostics"/> under
        /// <see cref="DiagnosticCodes.RuntimeMissingBone"/>.
        /// </summary>
        public static HumanoidBoneBinding FromResolver(
            Skeleton skeleton,
            Func<HumanoidJoint, Transform> boneResolver,
            RuntimeDiagnosticsCollector diagnostics = null)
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
            List<HumanoidJoint> missing = null;

            for (var i = 0; i < count; i++)
            {
                var semantic = skeleton.SemanticOf(i);
                var boneTransform = boneResolver(semantic);
                if (boneTransform == null)
                {
                    if (missing == null)
                    {
                        missing = new List<HumanoidJoint>();
                    }

                    missing.Add(semantic);
                    continue;
                }

                bones[i] = boneTransform;
                restRotations[i] = boneTransform.rotation;
                bound[i] = true;
                boundCount++;
            }

            var missingArray = missing != null ? missing.ToArray() : Array.Empty<HumanoidJoint>();
            var binding = new HumanoidBoneBinding(skeleton, bones, restRotations, bound, boundCount, missingArray);
            if (diagnostics != null)
            {
                binding.ReportMissingBones(diagnostics);
            }

            return binding;
        }

        /// <summary>
        /// Reports every unresolved bone recorded in <see cref="MissingBones"/> once to
        /// <paramref name="diagnostics"/> under <see cref="DiagnosticCodes.RuntimeMissingBone"/>.
        /// Returns the number of diagnostics accepted.
        /// </summary>
        public int ReportMissingBones(RuntimeDiagnosticsCollector diagnostics)
        {
            if (diagnostics == null)
            {
                throw new ArgumentNullException(nameof(diagnostics));
            }

            var reported = 0;
            for (var i = 0; i < _missingBones.Length; i++)
            {
                if (diagnostics.ReportMissingBone(_missingBones[i], "Unity rig"))
                {
                    reported++;
                }
            }

            return reported;
        }

        /// <summary>
        /// Applies a <see cref="RuntimePoseBuffer"/> directly onto the bound Unity transforms
        /// without allocating memory or reading any <c>.vrma</c> file. Invalid poses (non-finite or
        /// degenerate rotations/root) are rejected before mutating any transform and reported to
        /// <paramref name="diagnostics"/> under <see cref="DiagnosticCodes.RuntimeInvalidPose"/>.
        /// Returns the number of bone transforms updated (0 if rejected).
        /// </summary>
        public int Apply(
            RuntimePoseBuffer buffer,
            Transform rootReference = null,
            RuntimeDiagnosticsCollector diagnostics = null)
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

            if (!buffer.TryValidate(diagnostics))
            {
                return 0;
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

        internal int ApplyCanonicalWorldDeltas(
            NativeArray<Quaternion> canonicalWorldDeltas,
            int offset,
            int jointCount,
            Vector3 canonicalRootTranslation,
            Transform rootReference)
        {
            if (jointCount != _bones.Length)
            {
                throw new ArgumentException(
                    "Job output joint count (" + jointCount +
                    ") does not match binding (" + _bones.Length + ").",
                    nameof(jointCount));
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

                var d = canonicalWorldDeltas[offset + i];
                var unityDelta = new Quaternion(d.x, -d.y, -d.z, d.w);
                bone.rotation = unityDelta * _restWorldRotations[i];
                applied++;

                if (i == rootIndex)
                {
                    var localHipsPos = new Vector3(-canonicalRootTranslation.x, canonicalRootTranslation.y, canonicalRootTranslation.z);
                    bone.position = rootReference != null
                        ? rootReference.TransformPoint(localHipsPos)
                        : localHipsPos;
                }
            }

            return applied;
        }
    }
}
