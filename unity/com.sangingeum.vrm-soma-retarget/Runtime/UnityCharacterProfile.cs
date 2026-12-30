using System;
using System.Collections.Generic;
using UnityEngine;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Retarget;
using VrmSomaRetarget.Soma;
using VrmSomaRetarget.Vrm;
using CanonicalPose = VrmSomaRetarget.Canonical.Pose;

namespace VrmSomaRetarget.Unity
{
    /// <summary>
    /// Per-character Unity runtime profile linking a live Unity rig (<see cref="HumanoidBoneBinding"/>
    /// with cached bone transforms and rest world rotations) to its engine-agnostic
    /// <see cref="CharacterRetargetProfile"/> (cached canonical rest pose, proportion metrics,
    /// <see cref="CharacterRetargetConfig"/>, and named clip registry).
    /// </summary>
    public sealed class UnityCharacterProfile
    {
        public UnityCharacterProfile(
            CharacterRetargetProfile profile,
            HumanoidBoneBinding boneBinding,
            Transform rootTransform = null,
            RuntimeDiagnosticsCollector diagnostics = null)
        {
            Profile = profile ?? throw new ArgumentNullException(nameof(profile));
            BoneBinding = boneBinding ?? throw new ArgumentNullException(nameof(boneBinding));
            RootTransform = rootTransform;
            if (diagnostics != null)
            {
                Diagnostics = diagnostics;
            }
        }

        /// <summary>Engine-agnostic profile holding the cached rest pose, config, and clip registry.</summary>
        public CharacterRetargetProfile Profile { get; }

        /// <summary>Cached Unity bone transforms and rest world rotations.</summary>
        public HumanoidBoneBinding BoneBinding { get; }

        /// <summary>Optional character root transform used to place world-space root translation.</summary>
        public Transform RootTransform { get; }

        /// <summary>
        /// Optional runtime diagnostics collector. Setting this attaches the collector to
        /// <see cref="Profile"/> and reports any missing skeleton or Unity rig bones once.
        /// </summary>
        public RuntimeDiagnosticsCollector Diagnostics
        {
            get => Profile.Diagnostics;
            set
            {
                Profile.Diagnostics = value;
                if (value != null)
                {
                    Profile.ValidateSkeleton(value);
                    BoneBinding.ReportMissingBones(value);
                }
            }
        }

        public string CharacterId => Profile.CharacterId;
        public Skeleton Skeleton => Profile.Skeleton;
        public CharacterRetargetConfig Config => Profile.Config;
        public CanonicalPose CachedRestPose => Profile.CachedRestPose;
        public float HeightMetres => Profile.HeightMetres;
        public float HipHeightMetres => Profile.HipHeightMetres;
        public float SomaRootScale => Profile.SomaRootScale;
        public int BoundBoneCount => BoneBinding.BoundBoneCount;
        public IReadOnlyList<HumanoidJoint> MissingBones => BoneBinding.MissingBones;
        public IReadOnlyCollection<string> RegisteredClipIds => Profile.RegisteredClipIds;

        /// <summary>
        /// Builds a character profile from a Unity <see cref="Animator"/> and a canonical
        /// <see cref="Skeleton"/>, caching both canonical and Unity rest poses once.
        /// </summary>
        public static UnityCharacterProfile FromAnimator(
            string characterId,
            Animator animator,
            Skeleton canonicalSkeleton,
            CharacterRetargetConfig config = null,
            Transform rootTransform = null,
            RuntimeDiagnosticsCollector diagnostics = null)
        {
            if (animator == null)
            {
                throw new ArgumentNullException(nameof(animator));
            }

            var profile = new CharacterRetargetProfile(characterId, canonicalSkeleton, config);
            var binding = HumanoidBoneBinding.FromAnimator(animator, canonicalSkeleton, diagnostics);
            return new UnityCharacterProfile(profile, binding, rootTransform != null ? rootTransform : animator.transform, diagnostics);
        }

        /// <summary>
        /// Builds a character profile from a VRM file on disk and a Unity <see cref="Animator"/>.
        /// </summary>
        public static UnityCharacterProfile FromVrmFileAndAnimator(
            string characterId,
            string vrmPath,
            Animator animator,
            CharacterRetargetConfig config = null,
            Transform rootTransform = null,
            RuntimeDiagnosticsCollector diagnostics = null)
        {
            var model = VrmAdapter.ReadFile(vrmPath);
            if (diagnostics != null)
            {
                diagnostics.ReportRange(model.Diagnostics);
            }

            var profile = CharacterRetargetProfile.FromVrmModel(model, characterId, config);
            var binding = HumanoidBoneBinding.FromAnimator(animator, profile.Skeleton, diagnostics);
            return new UnityCharacterProfile(profile, binding, rootTransform != null ? rootTransform : animator.transform, diagnostics);
        }

        /// <summary>
        /// Builds a character profile directly from a valid <see cref="UnityHumanoidRig"/>
        /// (no <c>.vrm</c> file required), reusing its cached canonical skeleton, rest pose,
        /// and bone transforms.
        /// </summary>
        public static UnityCharacterProfile FromUnityHumanoid(
            UnityHumanoidRig rig,
            CharacterRetargetConfig config = null,
            RuntimeDiagnosticsCollector diagnostics = null)
        {
            if (rig == null)
            {
                throw new ArgumentNullException(nameof(rig));
            }

            return rig.CreateCharacterProfile(config, diagnostics);
        }

        /// <summary>
        /// Inspects a Unity Humanoid <see cref="Animator"/> directly via
        /// <see cref="UnityHumanoidAdapter.FromAnimator"/> and builds a
        /// <see cref="UnityCharacterProfile"/> without requiring a <c>.vrm</c> file on disk.
        /// </summary>
        public static UnityCharacterProfile FromUnityAnimator(
            Animator animator,
            UnityHumanoidOptions humanoidOptions = null,
            CharacterRetargetConfig config = null,
            Transform rootTransform = null,
            RuntimeDiagnosticsCollector diagnostics = null)
        {
            var rig = UnityHumanoidAdapter.FromAnimator(animator, humanoidOptions, rootTransform, diagnostics);
            return rig.CreateCharacterProfile(config, diagnostics);
        }

        /// <summary>
        /// Builds a character profile using a custom bone resolver (used by optional adapters such
        /// as UniVRM or synthetic rigs).
        /// </summary>
        public static UnityCharacterProfile FromResolver(
            string characterId,
            Skeleton canonicalSkeleton,
            Func<HumanoidJoint, Transform> boneResolver,
            CharacterRetargetConfig config = null,
            Transform rootTransform = null,
            RuntimeDiagnosticsCollector diagnostics = null)
        {
            var profile = new CharacterRetargetProfile(characterId, canonicalSkeleton, config);
            var binding = HumanoidBoneBinding.FromResolver(canonicalSkeleton, boneResolver, diagnostics);
            return new UnityCharacterProfile(profile, binding, rootTransform, diagnostics);
        }

        /// <summary>Retargets and registers a 30-joint <see cref="SomaClip"/> under <paramref name="clipId"/>.</summary>
        public RuntimeClipPlayer RegisterClip(string clipId, SomaClip clip, CharacterRetargetConfig configOverride = null)
            => Profile.RegisterClip(clipId, clip, configOverride);

        /// <summary>Retargets and registers a 77-joint <see cref="Soma77Clip"/> under <paramref name="clipId"/>.</summary>
        public RuntimeClipPlayer RegisterClip(string clipId, Soma77Clip clip, CharacterRetargetConfig configOverride = null)
            => Profile.RegisterClip(clipId, clip, configOverride);

        /// <summary>Registers an imported <see cref="VrmaClip"/> under <paramref name="clipId"/>.</summary>
        public RuntimeClipPlayer RegisterClip(string clipId, VrmaClip vrmaClip)
            => Profile.RegisterClip(clipId, vrmaClip);

        /// <summary>Looks up a registered clip player by ID.</summary>
        public bool TryGetClip(string clipId, out RuntimeClipPlayer player)
            => Profile.TryGetClip(clipId, out player);

        /// <summary>Applies a <see cref="RuntimePoseBuffer"/> directly onto this character's cached bones.</summary>
        public int Apply(RuntimePoseBuffer buffer)
            => BoneBinding.Apply(buffer, RootTransform, Diagnostics);
    }
}
