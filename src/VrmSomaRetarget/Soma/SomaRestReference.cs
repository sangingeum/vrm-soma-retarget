namespace VrmSomaRetarget.Soma;

/// <summary>
/// The SOMA rest reference: the rest pose of the 30-joint canonical SOMA skeleton (its rest
/// offsets and rest world orientations <c>O</c>) used to separate a pose's orientation delta
/// <c>Delta = W_m O^T</c> from its absolute global rotations <c>W_m</c>.
/// </summary>
public enum SomaRestReference
{
    /// <summary>
    /// The producer's own T-pose: Kimodo's standard T-pose (the skeleton MotionBricks and Kimodo
    /// use). Rest offsets and rest world orientations come from the Apache-2.0 Kimodo assets
    /// <c>kimodo/assets/skeletons/somaskel77/somaskel77_standard_tpose.bvh</c> and
    /// <c>standard_t_pose_global_offsets_rots.p</c>: hips at y = 1.0 m, shin tilted 4.72 degrees
    /// back (ankle 43.7 mm behind the SOMA-X v0.2.0 position), thigh tilted 1.06 degrees back.
    /// This is the default.
    /// </summary>
    ProducerTpose,

    /// <summary>
    /// SOMA-X v0.2.0: the <c>t_pose_world__v0.2.0</c> world orientations with the SOMA-X
    /// 30-joint rest offsets. Vertical shins (0 degrees), hips at y = 1.01282 m. Kept for data
    /// authored against the older reference.
    /// </summary>
    SomaXv020,
}

/// <summary>
/// How the 30 global rotation matrices of a SOMA pose are interpreted by
/// <see cref="SomaAdapter.Decode(SomaPose,SomaRotationConvention,SomaRestReference)"/> (and
/// written by the matching <see cref="SomaAdapter.Encode(Canonical.Pose,SomaRotationConvention,SomaRestReference)"/>).
/// </summary>
public enum SomaRotationConvention
{
    /// <summary>
    /// Absolute model-space joint orientations <c>W_m</c> (the SOMA-X and MotionBricks convention):
    /// the pose's orientation delta is <c>Delta(b) = W_m(b) O(b)^T</c>. This is today's behaviour
    /// and the default.
    /// </summary>
    Absolute,

    /// <summary>
    /// T-pose-relative global rotations <c>Delta</c> (the Kimodo NPZ <c>global_rot_mats</c>
    /// convention: rest = identity matrices): the pose's absolute orientation is
    /// <c>W_m(b) = Delta(b) O(b)</c>. All identity rotations therefore decode to the canonical
    /// rest / T-pose.
    /// </summary>
    TposeRelative,
}
