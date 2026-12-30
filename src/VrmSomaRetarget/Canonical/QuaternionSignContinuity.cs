using System.Numerics;

namespace VrmSomaRetarget.Canonical;

/// <summary>
/// Makes the local rotations of a pose sequence sign-continuous: for every joint, consecutive
/// frames are compared and the later quaternion is negated when its dot product with the
/// predecessor is negative. The first frame's sign is kept. <c>q</c> and <c>-q</c> are the same
/// rotation, but consecutive frames must take the shorter arc for per-component interpolation
/// and naive players (MATH sections 2.3 and 8.2).
/// </summary>
public static class QuaternionSignContinuity
{
    /// <summary>
    /// Returns a copy of <paramref name="poses"/> in which, for every joint and frame
    /// <c>t &gt; 0</c>, <c>dot(q_t, q_{t-1}) &gt;= 0</c>; the first frame keeps its sign.
    /// Rotations are normalized. The input poses are not modified.
    /// </summary>
    public static IReadOnlyList<Pose> Apply(IReadOnlyList<Pose> poses)
    {
        Guard.NotNull(poses);
        var result = new List<Pose>(poses.Count);
        for (var frame = 0; frame < poses.Count; frame++)
        {
            var source = poses[frame];
            if (source is null)
            {
                throw new ArgumentException($"Pose {frame} is null.", nameof(poses));
            }

            if (frame > 0 && source.LocalRotations.Length != result[frame - 1].LocalRotations.Length)
            {
                throw new ArgumentException("Every pose of a clip must have the same number of joints.", nameof(poses));
            }

            var local = new Quaternion[source.LocalRotations.Length];
            var srcRot = source.LocalRotations;
            if (frame == 0)
            {
                for (var joint = 0; joint < local.Length; joint++)
                {
                    local[joint] = QuaternionMath.Normalize(srcRot[joint]);
                }
            }
            else
            {
                var prevRot = result[frame - 1].LocalRotations;
                for (var joint = 0; joint < local.Length; joint++)
                {
                    var q = QuaternionMath.Normalize(srcRot[joint]);
                    local[joint] = Quaternion.Dot(q, prevRot[joint]) < 0f ? Quaternion.Negate(q) : q;
                }
            }

            var positions = source.JointPositions is null ? null : (Vector3[])source.JointPositions.Clone();
            result.Add(new Pose(local, source.RootTranslation, positions));
        }

        return result;
    }

    /// <summary>Counts adjacent frame pairs whose quaternion dot product is negative, over all joints.</summary>
    public static int CountSignFlips(IReadOnlyList<Pose> poses)
    {
        Guard.NotNull(poses);
        var count = 0;
        for (var frame = 1; frame < poses.Count; frame++)
        {
            var previous = poses[frame - 1];
            var current = poses[frame];
            if (previous.LocalRotations.Length != current.LocalRotations.Length)
            {
                throw new ArgumentException("Every pose of a clip must have the same number of joints.", nameof(poses));
            }

            for (var joint = 0; joint < current.LocalRotations.Length; joint++)
            {
                if (Quaternion.Dot(previous.LocalRotations[joint], current.LocalRotations[joint]) < 0f)
                {
                    count++;
                }
            }
        }

        return count;
    }
}
