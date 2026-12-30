using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace UnityVisualCheck.Editor
{
    [Serializable]
    public class ExpectedCapture
    {
        public string name;
        public int frame;
    }

    [Serializable]
    public class ExpectedPhase
    {
        public string name;
        public int firstFrame;
        public int lastFrame;
        public string[] planted;
    }

    [Serializable]
    public class ExpectedFrame
    {
        public int frame;
        public float[] root;
        public float[] p;
        public float[] r;
    }

    /// <summary>The expected data written by the clip generator, one file per character.</summary>
    [Serializable]
    public class ExpectedClipData
    {
        public string kind;
        public string clipName;
        public float fps;
        public int frameCount;
        public string character;
        public string vrm;
        public string vrmVersion;
        public float heightM;
        public float hipHeightM;
        public float rootScale;
        public string modelSpace;
        public int jointCount;
        public string[] joints;
        public int[] parents;
        public float[] restP;
        public ExpectedCapture[] captures;
        public ExpectedPhase[] phases;
        public ExpectedFrame[] frames;

        public static ExpectedClipData Load(string path) => JsonUtility.FromJson<ExpectedClipData>(File.ReadAllText(path));

        /// <summary>Expected world position of a joint in canonical model space (glTF, right-handed).</summary>
        public Vector3 ModelPosition(int frame, int joint)
        {
            var p = frames[frame].p;
            var i = joint * 3;
            return new Vector3(p[i], p[i + 1], p[i + 2]);
        }

        /// <summary>Expected local rotation of a joint in canonical model space (glTF, right-handed).</summary>
        public Quaternion ModelLocalRotation(int frame, int joint)
        {
            var r = frames[frame].r;
            var i = joint * 4;
            return new Quaternion(r[i], r[i + 1], r[i + 2], r[i + 3]);
        }

        public Vector3 ModelRoot(int frame)
        {
            var r = frames[frame].root;
            return new Vector3(r[0], r[1], r[2]);
        }

        public int IndexOfJoint(string vrmBoneName)
        {
            for (var i = 0; i < joints.Length; i++)
            {
                if (joints[i] == vrmBoneName)
                {
                    return i;
                }
            }

            return -1;
        }

        public string PhaseName(int frame)
        {
            foreach (var phase in phases)
            {
                if (frame >= phase.firstFrame && frame <= phase.lastFrame)
                {
                    return phase.name;
                }
            }

            return "";
        }

        public bool IsPlanted(int frame, string vrmBoneName)
        {
            foreach (var phase in phases)
            {
                if (frame >= phase.firstFrame && frame <= phase.lastFrame)
                {
                    foreach (var planted in phase.planted)
                    {
                        if (planted == vrmBoneName)
                        {
                            return true;
                        }
                    }

                    return false;
                }
            }

            return false;
        }
    }

    [Serializable]
    public class VrmaNodeJson
    {
        public string name;
        public float[] translation;
        public float[] rotation;
        public int[] children;
    }

    [Serializable]
    public class VrmaTargetJson
    {
        public int node;
        public string path;
    }

    [Serializable]
    public class VrmaChannelJson
    {
        public int sampler;
        public VrmaTargetJson target;
    }

    [Serializable]
    public class VrmaSamplerJson
    {
        public int input;
        public int output;
        public string interpolation;
    }

    [Serializable]
    public class VrmaAnimationJson
    {
        public VrmaChannelJson[] channels;
        public VrmaSamplerJson[] samplers;
    }

    [Serializable]
    public class VrmaAccessorJson
    {
        public int bufferView;
        public int byteOffset;
        public int componentType;
        public int count;
        public string type;
    }

    [Serializable]
    public class VrmaBufferViewJson
    {
        public int buffer;
        public int byteOffset;
        public int byteLength;
    }

    [Serializable]
    public class VrmaJson
    {
        public VrmaNodeJson[] nodes;
        public VrmaAnimationJson[] animations;
        public VrmaAccessorJson[] accessors;
        public VrmaBufferViewJson[] bufferViews;
    }

    /// <summary>
    /// A <c>.vrma</c> file read in Unity without the UniVRM importer: the node hierarchy, the
    /// rotation channel of every node and the hips translation channel. World rotations are the
    /// glTF node hierarchy composition (world = parent world * node local), the meaning the VRM
    /// Animation 1.0 specification gives the channels.
    /// </summary>
    public class VrmaClipData
    {
        private string[] _nodeNames;
        private int[] _nodeParent;
        private int[] _order;
        private float[][] _rotationChannels;
        private float[] _translation;
        private float[] _times;
        private Quaternion[] _restWorldRotation;
        private Dictionary<string, int> _nodeIndex;

        public int NodeCount => _nodeNames.Length;
        public int FrameCount => _times.Length;

        /// <summary>World rotation of every node in the clip's own T-pose rest hierarchy (the file's node TRS chained).</summary>
        public Quaternion[] RestWorldRotations => _restWorldRotation;

        public static VrmaClipData Load(string path)
        {
            var bytes = File.ReadAllBytes(path);
            if (bytes.Length < 20 || Encoding.ASCII.GetString(bytes, 0, 4) != "glTF")
            {
                throw new InvalidDataException("not a GLB file: " + path);
            }

            var offset = 12;
            string json = null;
            byte[] bin = null;
            while (offset + 8 <= bytes.Length)
            {
                var length = BitConverter.ToInt32(bytes, offset);
                if (length < 0 || offset + 8 + length > bytes.Length)
                {
                    throw new InvalidDataException("truncated GLB chunk: " + path);
                }

                var type = Encoding.ASCII.GetString(bytes, offset + 4, 4);
                if (type == "JSON")
                {
                    json = Encoding.UTF8.GetString(bytes, offset + 8, length);
                }
                else if (type == "BIN\0")
                {
                    bin = new byte[length];
                    Buffer.BlockCopy(bytes, offset + 8, bin, 0, length);
                }

                offset = (offset + 8 + length + 3) & ~3;
            }

            if (json == null || bin == null)
            {
                throw new InvalidDataException("the GLB has no JSON or BIN chunk: " + path);
            }

            var gltf = JsonUtility.FromJson<VrmaJson>(json);
            var clip = new VrmaClipData
            {
                _nodeNames = new string[gltf.nodes.Length],
                _nodeParent = new int[gltf.nodes.Length],
                _rotationChannels = new float[gltf.nodes.Length][],
                _nodeIndex = new Dictionary<string, int>(),
            };
            for (var i = 0; i < gltf.nodes.Length; i++)
            {
                clip._nodeNames[i] = gltf.nodes[i].name;
                clip._nodeParent[i] = -1;
                clip._nodeIndex[gltf.nodes[i].name] = i;
            }

            for (var i = 0; i < gltf.nodes.Length; i++)
            {
                var children = gltf.nodes[i].children;
                if (children == null)
                {
                    continue;
                }

                foreach (var child in children)
                {
                    clip._nodeParent[child] = i;
                }
            }

            var animation = gltf.animations[0];
            for (var c = 0; c < animation.channels.Length; c++)
            {
                var channel = animation.channels[c];
                var sampler = animation.samplers[channel.sampler];
                if (channel.target.path == "rotation")
                {
                    clip._rotationChannels[channel.target.node] = ReadFloats(gltf, bin, sampler.output, 4);
                    if (clip._times == null)
                    {
                        clip._times = ReadFloats(gltf, bin, sampler.input, 1);
                    }
                }
                else if (channel.target.path == "translation")
                {
                    clip._translation = ReadFloats(gltf, bin, sampler.output, 3);
                }
            }

            clip._order = TopologicalOrder(clip._nodeParent);
            if (clip._times == null || clip._translation == null)
            {
                throw new InvalidDataException("the animation has no rotation or no hips translation channel: " + path);
            }

            // The rest pose of the clip hierarchy: the node TRS rotations chained.
            clip._restWorldRotation = new Quaternion[gltf.nodes.Length];
            foreach (var i in clip._order)
            {
                var rotation = gltf.nodes[i].rotation;
                var local = rotation != null && rotation.Length == 4
                    ? new Quaternion(rotation[0], rotation[1], rotation[2], rotation[3])
                    : Quaternion.identity;
                var parent = clip._nodeParent[i];
                clip._restWorldRotation[i] = parent < 0 ? local : clip._restWorldRotation[parent] * local;
            }

            return clip;
        }

        public bool TryGetNode(string nodeName, out int node)
        {
            return _nodeIndex.TryGetValue(nodeName, out node);
        }

        public float SampleTime(int frame) => _times[frame];

        public Vector3 RootTranslation(int frame)
        {
            return new Vector3(_translation[frame * 3], _translation[frame * 3 + 1], _translation[frame * 3 + 2]);
        }

        public Quaternion LocalRotation(int node, int frame)
        {
            var values = _rotationChannels[node];
            if (values == null)
            {
                return Quaternion.identity;
            }

            var i = frame * 4;
            return new Quaternion(values[i], values[i + 1], values[i + 2], values[i + 3]);
        }

        /// <summary>World rotation of every node at <paramref name="frame"/>, chained from the node hierarchy.</summary>
        public Quaternion[] WorldRotations(int frame)
        {
            var world = new Quaternion[_nodeNames.Length];
            foreach (var node in _order)
            {
                var parent = _nodeParent[node];
                world[node] = parent < 0 ? LocalRotation(node, frame) : world[parent] * LocalRotation(node, frame);
            }

            return world;
        }

        private static int[] TopologicalOrder(int[] parent)
        {
            var order = new List<int>(parent.Length);
            var state = new int[parent.Length];
            for (var i = 0; i < parent.Length; i++)
            {
                Visit(i, parent, state, order);
            }

            return order.ToArray();
        }

        private static void Visit(int node, int[] parent, int[] state, List<int> order)
        {
            if (state[node] == 2)
            {
                return;
            }

            if (state[node] == 1)
            {
                throw new InvalidDataException("cycle in VRMA node hierarchy at node " + node);
            }

            state[node] = 1;
            var p = parent[node];
            if (p >= 0)
            {
                Visit(p, parent, state, order);
            }

            state[node] = 2;
            order.Add(node);
        }

        private static float[] ReadFloats(VrmaJson gltf, byte[] bin, int accessorIndex, int components)
        {
            var accessor = gltf.accessors[accessorIndex];
            var view = gltf.bufferViews[accessor.bufferView];
            var values = new float[accessor.count * components];
            Buffer.BlockCopy(bin, view.byteOffset + accessor.byteOffset, values, 0, values.Length * 4);
            return values;
        }
    }

    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class VrmBoneNames
    {
        private static readonly Dictionary<string, HumanBodyBones> Map = new Dictionary<string, HumanBodyBones>
        {
            { "hips", HumanBodyBones.Hips },
            { "spine", HumanBodyBones.Spine },
            { "chest", HumanBodyBones.Chest },
            { "upperChest", HumanBodyBones.UpperChest },
            { "neck", HumanBodyBones.Neck },
            { "head", HumanBodyBones.Head },
            { "leftEye", HumanBodyBones.LeftEye },
            { "rightEye", HumanBodyBones.RightEye },
            { "jaw", HumanBodyBones.Jaw },
            { "leftShoulder", HumanBodyBones.LeftShoulder },
            { "leftUpperArm", HumanBodyBones.LeftUpperArm },
            { "leftLowerArm", HumanBodyBones.LeftLowerArm },
            { "leftHand", HumanBodyBones.LeftHand },
            { "rightShoulder", HumanBodyBones.RightShoulder },
            { "rightUpperArm", HumanBodyBones.RightUpperArm },
            { "rightLowerArm", HumanBodyBones.RightLowerArm },
            { "rightHand", HumanBodyBones.RightHand },
            { "leftUpperLeg", HumanBodyBones.LeftUpperLeg },
            { "leftLowerLeg", HumanBodyBones.LeftLowerLeg },
            { "leftFoot", HumanBodyBones.LeftFoot },
            { "leftToes", HumanBodyBones.LeftToes },
            { "rightUpperLeg", HumanBodyBones.RightUpperLeg },
            { "rightLowerLeg", HumanBodyBones.RightLowerLeg },
            { "rightFoot", HumanBodyBones.RightFoot },
            { "rightToes", HumanBodyBones.RightToes },
            { "leftThumbMetacarpal", HumanBodyBones.LeftThumbProximal },
            { "leftThumbProximal", HumanBodyBones.LeftThumbIntermediate },
            { "leftThumbDistal", HumanBodyBones.LeftThumbDistal },
            { "leftIndexProximal", HumanBodyBones.LeftIndexProximal },
            { "leftIndexIntermediate", HumanBodyBones.LeftIndexIntermediate },
            { "leftIndexDistal", HumanBodyBones.LeftIndexDistal },
            { "leftMiddleProximal", HumanBodyBones.LeftMiddleProximal },
            { "leftMiddleIntermediate", HumanBodyBones.LeftMiddleIntermediate },
            { "leftMiddleDistal", HumanBodyBones.LeftMiddleDistal },
            { "leftRingProximal", HumanBodyBones.LeftRingProximal },
            { "leftRingIntermediate", HumanBodyBones.LeftRingIntermediate },
            { "leftRingDistal", HumanBodyBones.LeftRingDistal },
            { "leftLittleProximal", HumanBodyBones.LeftLittleProximal },
            { "leftLittleIntermediate", HumanBodyBones.LeftLittleIntermediate },
            { "leftLittleDistal", HumanBodyBones.LeftLittleDistal },
            { "rightThumbMetacarpal", HumanBodyBones.RightThumbProximal },
            { "rightThumbProximal", HumanBodyBones.RightThumbIntermediate },
            { "rightThumbDistal", HumanBodyBones.RightThumbDistal },
            { "rightIndexProximal", HumanBodyBones.RightIndexProximal },
            { "rightIndexIntermediate", HumanBodyBones.RightIndexIntermediate },
            { "rightIndexDistal", HumanBodyBones.RightIndexDistal },
            { "rightMiddleProximal", HumanBodyBones.RightMiddleProximal },
            { "rightMiddleIntermediate", HumanBodyBones.RightMiddleIntermediate },
            { "rightMiddleDistal", HumanBodyBones.RightMiddleDistal },
            { "rightRingProximal", HumanBodyBones.RightRingProximal },
            { "rightRingIntermediate", HumanBodyBones.RightRingIntermediate },
            { "rightRingDistal", HumanBodyBones.RightRingDistal },
            { "rightLittleProximal", HumanBodyBones.RightLittleProximal },
            { "rightLittleIntermediate", HumanBodyBones.RightLittleIntermediate },
            { "rightLittleDistal", HumanBodyBones.RightLittleDistal },
        };

        public static bool TryGet(string vrmBoneName, out HumanBodyBones bone)
        {
            return Map.TryGetValue(vrmBoneName, out bone);
        }
    }

    public static class Mirroring
    {
        /// <summary>glTF (right-handed) to Unity (left-handed) world position: x is reflected.</summary>
        public static Vector3 Position(Vector3 p) => new Vector3(-p.x, p.y, p.z);

        /// <summary>glTF rotation to the Unity rotation of the same pose, reflected about the YZ plane.</summary>
        public static Quaternion Rotation(Quaternion q) => new Quaternion(q.x, -q.y, -q.z, q.w);

        /// <summary>Sign-invariant angle between two orientations, degrees. Uses atan2 so that near-zero angles are not drowned by the acos floor.</summary>
        public static float AngleDeg(Quaternion a, Quaternion b)
        {
            a = Quaternion.Normalize(a);
            b = Quaternion.Normalize(b);
            var dot = a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w;
            if (dot < 0f)
            {
                b = new Quaternion(-b.x, -b.y, -b.z, -b.w);
            }

            var x = a.w * b.x - a.x * b.w - a.y * b.z + a.z * b.y;
            var y = a.w * b.y + a.x * b.z - a.y * b.w - a.z * b.x;
            var z = a.w * b.z - a.x * b.y + a.y * b.x - a.z * b.w;
            var w = a.w * b.w + a.x * b.x + a.y * b.y + a.z * b.z;
            var v = Mathf.Sqrt(x * x + y * y + z * z);
            return 2f * Mathf.Atan2(v, Mathf.Abs(w)) * Mathf.Rad2Deg;
        }
    }
}
