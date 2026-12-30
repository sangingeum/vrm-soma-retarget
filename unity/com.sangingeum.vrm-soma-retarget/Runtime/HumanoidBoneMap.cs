using System.Collections.Generic;
using UnityEngine;
using VrmSomaRetarget.Canonical;

namespace VrmSomaRetarget.Unity
{
    /// <summary>
    /// Bidirectional mapping between Unity's <see cref="HumanBodyBones"/> and
    /// <see cref="HumanoidJoint"/> without any UniVRM dependency.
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

        public static bool TryToUnityBone(HumanoidJoint joint, out HumanBodyBones unityBone)
        {
            return ToUnity.TryGetValue(joint, out unityBone);
        }

        public static bool TryToHumanoidJoint(HumanBodyBones unityBone, out HumanoidJoint joint)
        {
            return FromUnity.TryGetValue(unityBone, out joint);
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
