using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UniHumanoid;
using UniVRM10;

namespace UnityVisualCheck.Editor
{
    [Serializable]
    public class CollisionProfileMeshData
    {
        public int vertices;
        public int triangles;
        public int skirtTrianglesRemoved;
        public float weldCellM;
        public string sha256;
    }

    [Serializable]
    public class CollisionProfileCharacterData
    {
        public string fixture;
        public string source;
        public CollisionProfileMeshData mesh;
    }

    [Serializable]
    public class CollisionProfileDerivationData
    {
        public int dominantVertices;
        public float radialP50;
        public float radialP95;
        public float radialMax;
        public float[] tBinsWorst;
        public float coverRadius;
        public float coverEffective;
        public float overCoverMedian;
        public float overCoverMax;
        public float fitErrorM;
        public float underCoverMaxM;
        public float percentile;
        public float marginM;
        public float thicknessM;
        public int falseCollisionVertices;
        public float falseCollisionShare;
        public string note;
    }

    [Serializable]
    public class CollisionProfilePrimitiveData
    {
        public string id;
        public string region;
        public string kind;
        public string bone;
        public string tailBone;
        public float[] head;
        public float[] tail;
        public float headFraction;
        public float radius;
        public float[] localCenter;
        public float[] localHalfExtents;
        public float[] localRotation;
        public float thickness;
        public CollisionProfileDerivationData derivation;
    }

    [Serializable]
    public class CollisionRegionCoverageData
    {
        public string region;
        public int vertices;
        public int insideRadius;
        public int insideEffective;
        public float fitErrorM;
    }

    [Serializable]
    public class CollisionProfileCoverageData
    {
        public int proxiedVertices;
        public int insideRadius;
        public int insideEffective;
        public CollisionRegionCoverageData[] byRegion;
    }

    [Serializable]
    public class CollisionProfileFile
    {
        public string schema;
        public CollisionProfileCharacterData character;
        public string units;
        public string frame;
        public string humanoid;
        public CollisionProfilePrimitiveData[] primitives;
        public CollisionProfileCoverageData coverage;
    }

    /// <summary>
    /// Loader and bone-local geometry of the character collision profile (schema
    /// character-collision-profile/1). The profile is stored in the glTF bone-local rest frame
    /// (right-handed, +Y up, +Z forward); Unity is left-handed with the model seen through
    /// x -> -x, so a position converts with (-x, y, z) and a rotation (x, y, z, w) with
    /// (x, -y, -z, w). This file has no Obi dependency and compiles in a clean checkout.
    /// </summary>
    public static class CollisionProfileUnity
    {
        public const string SupportedKinds = "capsule, box";

        public static CollisionProfileFile Load(string path, out string error)
        {
            error = null;
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                {
                    error = "collision profile file not found: " + path;
                    return null;
                }

                var profile = JsonUtility.FromJson<CollisionProfileFile>(File.ReadAllText(path));
                if (profile == null || profile.primitives == null)
                {
                    error = "collision profile is not readable JSON: " + path;
                    return null;
                }

                if (profile.schema != "character-collision-profile/1")
                {
                    error = "unsupported collision profile schema '" + profile.schema + "' (expected character-collision-profile/1)";
                    return null;
                }

                if (profile.units != "m")
                {
                    error = "unsupported collision profile units '" + profile.units + "' (expected m)";
                    return null;
                }

                return profile;
            }
            catch (Exception exception)
            {
                error = "collision profile load failed: " + exception.Message;
                return null;
            }
        }

        public static bool IsSelected(CollisionProfilePrimitiveData primitive, string selection)
        {
            if (primitive == null || string.IsNullOrEmpty(selection))
            {
                return false;
            }

            foreach (var token in selection.Split(','))
            {
                var trimmed = token.Trim();
                if (trimmed.Length == 0)
                {
                    continue;
                }

                if (string.Equals(trimmed, "all", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(trimmed, primitive.id, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(trimmed, primitive.region, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        public static bool TryBone(string key, out HumanBodyBones bone)
        {
            bone = HumanBodyBones.Hips;
            if (string.IsNullOrEmpty(key))
            {
                return false;
            }

            var name = char.ToUpperInvariant(key[0]) + key.Substring(1);
            return Enum.TryParse(name, out bone);
        }

        public static Transform ResolveBone(Vrm10Instance instance, string key)
        {
            if (instance == null || !TryBone(key, out var bone))
            {
                return null;
            }

            return instance.Humanoid.GetBoneTransform(bone);
        }

        public static Vector3 ToUnityPosition(float[] gltf)
        {
            if (gltf == null || gltf.Length < 3)
            {
                return Vector3.zero;
            }

            return new Vector3(-gltf[0], gltf[1], gltf[2]);
        }

        public static Quaternion ToUnityRotation(float[] gltf)
        {
            if (gltf == null || gltf.Length < 4)
            {
                return Quaternion.identity;
            }

            var q = new Quaternion(gltf[0], -gltf[1], -gltf[2], gltf[3]);
            return q == Quaternion.identity ? Quaternion.identity : q.normalized;
        }

        public static bool GetCapsuleLocal(CollisionProfilePrimitiveData primitive, out Vector3 headLocal, out Vector3 tailLocal, out float radius, out float thickness)
        {
            headLocal = ToUnityPosition(primitive.head);
            tailLocal = ToUnityPosition(primitive.tail);
            if (primitive.headFraction > 0f && primitive.headFraction < 1f)
            {
                headLocal = Vector3.Lerp(headLocal, tailLocal, primitive.headFraction);
            }

            radius = primitive.radius;
            thickness = primitive.thickness;
            return radius > 0f;
        }

        public static bool GetBoxLocal(CollisionProfilePrimitiveData primitive, out Vector3 centerLocal, out Quaternion rotationLocal, out Vector3 halfExtents, out float thickness)
        {
            centerLocal = ToUnityPosition(primitive.localCenter);
            rotationLocal = ToUnityRotation(primitive.localRotation);
            halfExtents = ToUnityPosition(primitive.localHalfExtents);
            halfExtents = new Vector3(Mathf.Abs(halfExtents.x), Mathf.Abs(halfExtents.y), Mathf.Abs(halfExtents.z));
            thickness = primitive.thickness;
            return halfExtents.x > 0f && halfExtents.y > 0f && halfExtents.z > 0f;
        }

        public static float PointSegmentDistance(Vector3 point, Vector3 a, Vector3 b)
        {
            var ab = b - a;
            var lengthSquared = ab.sqrMagnitude;
            if (lengthSquared < 1e-12f)
            {
                return Vector3.Distance(point, a);
            }

            var t = Mathf.Clamp01(Vector3.Dot(point - a, ab) / lengthSquared);
            return Vector3.Distance(point, a + ab * t);
        }

        public static float BoxSignedDistance(Vector3 point, Vector3 halfExtents)
        {
            var qx = Mathf.Abs(point.x) - halfExtents.x;
            var qy = Mathf.Abs(point.y) - halfExtents.y;
            var qz = Mathf.Abs(point.z) - halfExtents.z;
            var outside = new Vector3(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f), Mathf.Max(qz, 0f)).magnitude;
            var inside = Mathf.Min(Mathf.Max(qx, Mathf.Max(qy, qz)), 0f);
            return outside + inside;
        }

        /// <summary>Signed distance to a primitive in its bone-local frame (negative inside); effective adds the thickness.</summary>
        public static float SignedDistance(CollisionProfilePrimitiveData primitive, Vector3 pointInBoneLocal, bool effective)
        {
            var thickness = effective ? primitive.thickness : 0f;
            if (primitive.kind == "capsule")
            {
                GetCapsuleLocal(primitive, out var head, out var tail, out var radius, out _);
                return PointSegmentDistance(pointInBoneLocal, head, tail) - (radius + thickness);
            }

            if (primitive.kind == "box")
            {
                GetBoxLocal(primitive, out var center, out var rotation, out var halfExtents, out _);
                var local = Quaternion.Inverse(rotation) * (pointInBoneLocal - center);
                return BoxSignedDistance(local, halfExtents) - thickness;
            }

            return float.PositiveInfinity;
        }

        public static string PrimitiveText(CollisionProfilePrimitiveData primitive)
        {
            if (primitive.kind == "capsule")
            {
                return string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0} capsule {1} radius {2:0.000} thickness {3:0.000}", primitive.id, primitive.bone, primitive.radius, primitive.thickness);
            }

            if (primitive.kind == "box" && primitive.localHalfExtents != null && primitive.localHalfExtents.Length >= 3)
            {
                return string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0} box {1} half {2:0.000}/{3:0.000}/{4:0.000} thickness {5:0.000}", primitive.id, primitive.bone, primitive.localHalfExtents[0], primitive.localHalfExtents[1], primitive.localHalfExtents[2], primitive.thickness);
            }

            return primitive.id + " " + primitive.kind + " " + primitive.bone;
        }
    }
}
