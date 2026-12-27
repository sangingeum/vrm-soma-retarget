using System.Numerics;

namespace VrmSomaRetarget.Collision;

/// <summary>
/// The glTF (VRM model space, right-handed) to Unity (left-handed, x -> -x) coordinate
/// convention for a bone-local collision primitive: a position converts with (-x, y, z) and a
/// rotation quaternion (x, y, z, w) with (x, -y, -z, w) - conjugation by the mirror
/// diag(-1, 1, 1). The Unity editor loader mirrors these two formulas without referencing this
/// library, and the tests check that a converted rotation maps a converted vector to the
/// converted result (the reflection cancels in a bone-local frame).
/// </summary>
public static class CollisionProfileCoordinates
{
    /// <summary>Converts a glTF model-space or bone-local position to Unity space.</summary>
    public static Vector3 ToUnityPosition(Vector3 gltf) => new(-gltf.X, gltf.Y, gltf.Z);

    /// <summary>Converts a glTF quaternion to the Unity quaternion of the same rotation.</summary>
    public static Quaternion ToUnityRotation(Quaternion gltf)
    {
        var q = new Quaternion(gltf.X, -gltf.Y, -gltf.Z, gltf.W);
        return q.LengthSquared() > 1e-12f ? Quaternion.Normalize(q) : Quaternion.Identity;
    }
}
