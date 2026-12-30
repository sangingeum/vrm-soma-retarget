using System.Collections.Generic;
using UnityEngine;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Mapping;

namespace VrmSomaRetarget.Unity
{
    /// <summary>
    /// Bidirectional mapping between Unity's <see cref="HumanBodyBones"/> (all 55 humanoid bones,
    /// excluding <c>LastBone</c>), canonical <see cref="HumanoidJoint"/> semantics, and VRM 1.0
    /// humanoid bone names, without any UniVRM dependency.
    /// </summary>
    public static class HumanoidBoneMap
    {
        private static readonly Dictionary<HumanoidJoint, HumanBodyBones> ToUnity =
            new Dictionary<HumanoidJoint, HumanBodyBones>
            {
                { HumanoidJoint.Hips, HumanBodyBones.Hips },
                { HumanoidJoint.Spine, HumanBodyBones.Spine },
                { HumanoidJoint.Chest, HumanBodyBones.Chest },
                { HumanoidJoint.UpperChest, HumanBodyBones.UpperChest },
                { HumanoidJoint.Neck, HumanBodyBones.Neck },
                { HumanoidJoint.Head, HumanBodyBones.Head },
                { HumanoidJoint.Jaw, HumanBodyBones.Jaw },
                { HumanoidJoint.LeftEye, HumanBodyBones.LeftEye },
                { HumanoidJoint.RightEye, HumanBodyBones.RightEye },
                { HumanoidJoint.LeftShoulder, HumanBodyBones.LeftShoulder },
                { HumanoidJoint.LeftUpperArm, HumanBodyBones.LeftUpperArm },
                { HumanoidJoint.LeftLowerArm, HumanBodyBones.LeftLowerArm },
                { HumanoidJoint.LeftHand, HumanBodyBones.LeftHand },
                { HumanoidJoint.RightShoulder, HumanBodyBones.RightShoulder },
                { HumanoidJoint.RightUpperArm, HumanBodyBones.RightUpperArm },
                { HumanoidJoint.RightLowerArm, HumanBodyBones.RightLowerArm },
                { HumanoidJoint.RightHand, HumanBodyBones.RightHand },
                { HumanoidJoint.LeftUpperLeg, HumanBodyBones.LeftUpperLeg },
                { HumanoidJoint.LeftLowerLeg, HumanBodyBones.LeftLowerLeg },
                { HumanoidJoint.LeftFoot, HumanBodyBones.LeftFoot },
                { HumanoidJoint.LeftToes, HumanBodyBones.LeftToes },
                { HumanoidJoint.RightUpperLeg, HumanBodyBones.RightUpperLeg },
                { HumanoidJoint.RightLowerLeg, HumanBodyBones.RightLowerLeg },
                { HumanoidJoint.RightFoot, HumanBodyBones.RightFoot },
                { HumanoidJoint.RightToes, HumanBodyBones.RightToes },
                { HumanoidJoint.LeftThumbMetacarpal, HumanBodyBones.LeftThumbProximal },
                { HumanoidJoint.LeftThumbProximal, HumanBodyBones.LeftThumbIntermediate },
                { HumanoidJoint.LeftThumbDistal, HumanBodyBones.LeftThumbDistal },
                { HumanoidJoint.LeftIndexProximal, HumanBodyBones.LeftIndexProximal },
                { HumanoidJoint.LeftIndexIntermediate, HumanBodyBones.LeftIndexIntermediate },
                { HumanoidJoint.LeftIndexDistal, HumanBodyBones.LeftIndexDistal },
                { HumanoidJoint.LeftMiddleProximal, HumanBodyBones.LeftMiddleProximal },
                { HumanoidJoint.LeftMiddleIntermediate, HumanBodyBones.LeftMiddleIntermediate },
                { HumanoidJoint.LeftMiddleDistal, HumanBodyBones.LeftMiddleDistal },
                { HumanoidJoint.LeftRingProximal, HumanBodyBones.LeftRingProximal },
                { HumanoidJoint.LeftRingIntermediate, HumanBodyBones.LeftRingIntermediate },
                { HumanoidJoint.LeftRingDistal, HumanBodyBones.LeftRingDistal },
                { HumanoidJoint.LeftLittleProximal, HumanBodyBones.LeftLittleProximal },
                { HumanoidJoint.LeftLittleIntermediate, HumanBodyBones.LeftLittleIntermediate },
                { HumanoidJoint.LeftLittleDistal, HumanBodyBones.LeftLittleDistal },
                { HumanoidJoint.RightThumbMetacarpal, HumanBodyBones.RightThumbProximal },
                { HumanoidJoint.RightThumbProximal, HumanBodyBones.RightThumbIntermediate },
                { HumanoidJoint.RightThumbDistal, HumanBodyBones.RightThumbDistal },
                { HumanoidJoint.RightIndexProximal, HumanBodyBones.RightIndexProximal },
                { HumanoidJoint.RightIndexIntermediate, HumanBodyBones.RightIndexIntermediate },
                { HumanoidJoint.RightIndexDistal, HumanBodyBones.RightIndexDistal },
                { HumanoidJoint.RightMiddleProximal, HumanBodyBones.RightMiddleProximal },
                { HumanoidJoint.RightMiddleIntermediate, HumanBodyBones.RightMiddleIntermediate },
                { HumanoidJoint.RightMiddleDistal, HumanBodyBones.RightMiddleDistal },
                { HumanoidJoint.RightRingProximal, HumanBodyBones.RightRingProximal },
                { HumanoidJoint.RightRingIntermediate, HumanBodyBones.RightRingIntermediate },
                { HumanoidJoint.RightRingDistal, HumanBodyBones.RightRingDistal },
                { HumanoidJoint.RightLittleProximal, HumanBodyBones.RightLittleProximal },
                { HumanoidJoint.RightLittleIntermediate, HumanBodyBones.RightLittleIntermediate },
                { HumanoidJoint.RightLittleDistal, HumanBodyBones.RightLittleDistal },
            };

        private static readonly Dictionary<HumanBodyBones, HumanoidJoint> FromUnity = BuildReverse();

        private static readonly HumanBodyBones[] RequiredBonesArray =
        {
            HumanBodyBones.Hips,
            HumanBodyBones.Spine,
            HumanBodyBones.Head,
            HumanBodyBones.LeftUpperArm,
            HumanBodyBones.LeftLowerArm,
            HumanBodyBones.LeftHand,
            HumanBodyBones.RightUpperArm,
            HumanBodyBones.RightLowerArm,
            HumanBodyBones.RightHand,
            HumanBodyBones.LeftUpperLeg,
            HumanBodyBones.LeftLowerLeg,
            HumanBodyBones.LeftFoot,
            HumanBodyBones.RightUpperLeg,
            HumanBodyBones.RightLowerLeg,
            HumanBodyBones.RightFoot,
        };

        private static readonly HumanBodyBones[] OptionalBodyBonesArray =
        {
            HumanBodyBones.Chest,
            HumanBodyBones.UpperChest,
            HumanBodyBones.Neck,
            HumanBodyBones.Jaw,
            HumanBodyBones.LeftEye,
            HumanBodyBones.RightEye,
            HumanBodyBones.LeftShoulder,
            HumanBodyBones.RightShoulder,
            HumanBodyBones.LeftToes,
            HumanBodyBones.RightToes,
        };

        private static readonly HashSet<HumanBodyBones> RequiredBoneSet = new HashSet<HumanBodyBones>(RequiredBonesArray);

        /// <summary>Total number of mapped <see cref="HumanBodyBones"/> entries (all 55 VRM 1.0 / Unity humanoid bones).</summary>
        public static int MappedBoneCount => ToUnity.Count;

        /// <summary>Read-only view of the canonical <see cref="HumanoidJoint"/> to Unity <see cref="HumanBodyBones"/> map.</summary>
        public static IReadOnlyDictionary<HumanoidJoint, HumanBodyBones> CanonicalToUnity => ToUnity;

        /// <summary>Read-only view of the Unity <see cref="HumanBodyBones"/> to canonical <see cref="HumanoidJoint"/> map.</summary>
        public static IReadOnlyDictionary<HumanBodyBones, HumanoidJoint> UnityToCanonical => FromUnity;

        /// <summary>The 15 required humanoid bones shared by Unity Humanoid and VRM 1.0.</summary>
        public static IReadOnlyList<HumanBodyBones> RequiredUnityBones => RequiredBonesArray;

        /// <summary>The 10 optional non-finger body bones (chest, upper chest, neck, face, shoulders, toes).</summary>
        public static IReadOnlyList<HumanBodyBones> OptionalBodyUnityBones => OptionalBodyBonesArray;

        /// <summary>Returns <c>true</c> if <paramref name="unityBone"/> is one of the 15 required humanoid bones.</summary>
        public static bool IsRequiredBone(HumanBodyBones unityBone)
        {
            return RequiredBoneSet.Contains(unityBone);
        }

        /// <summary>Maps a canonical <see cref="HumanoidJoint"/> to its Unity <see cref="HumanBodyBones"/> value.</summary>
        public static bool TryToUnityBone(HumanoidJoint joint, out HumanBodyBones unityBone)
        {
            return ToUnity.TryGetValue(joint, out unityBone);
        }

        /// <summary>Maps a Unity <see cref="HumanBodyBones"/> value to its canonical <see cref="HumanoidJoint"/> semantic.</summary>
        public static bool TryToHumanoidJoint(HumanBodyBones unityBone, out HumanoidJoint joint)
        {
            return FromUnity.TryGetValue(unityBone, out joint);
        }

        /// <summary>
        /// Maps a Unity <see cref="HumanBodyBones"/> value to its VRM 1.0 humanoid bone name
        /// (for example, <c>HumanBodyBones.LeftThumbProximal</c> -&gt; <c>"leftThumbMetacarpal"</c>).
        /// </summary>
        public static bool TryToVrmBoneName(HumanBodyBones unityBone, out string vrmBoneName)
        {
            if (FromUnity.TryGetValue(unityBone, out var joint) && HumanoidMapping.IsVrmVocabulary(joint))
            {
                vrmBoneName = HumanoidMapping.VrmBoneName(joint);
                return true;
            }

            vrmBoneName = null;
            return false;
        }

        /// <summary>
        /// Parses a VRM 1.0 humanoid bone name (for example, <c>"leftThumbMetacarpal"</c>) into its
        /// corresponding Unity <see cref="HumanBodyBones"/> value (<c>HumanBodyBones.LeftThumbProximal</c>).
        /// </summary>
        public static bool TryFromVrmBoneName(string vrmBoneName, out HumanBodyBones unityBone)
        {
            if (!string.IsNullOrEmpty(vrmBoneName) &&
                HumanoidMapping.TryParseVrmBoneName(vrmBoneName, out var joint) &&
                ToUnity.TryGetValue(joint, out unityBone))
            {
                return true;
            }

            unityBone = default;
            return false;
        }

        private static Dictionary<HumanBodyBones, HumanoidJoint> BuildReverse()
        {
            var map = new Dictionary<HumanBodyBones, HumanoidJoint>(ToUnity.Count);
            foreach (var pair in ToUnity)
            {
                map[pair.Value] = pair.Key;
            }

            return map;
        }
    }
}
