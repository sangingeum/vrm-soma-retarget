using VrmSomaRetarget.Soma;

namespace VrmSomaRetarget.Retarget;

/// <summary>
/// Per-character retarget configuration reused across all clips played through a
/// <see cref="CharacterRetargetProfile"/>.
/// </summary>
public sealed class CharacterRetargetConfig
{
    /// <summary>Default configuration: pure FK retargeting, root motion enabled, 30-joint SOMA path.</summary>
    public static CharacterRetargetConfig Default { get; } = new();

    /// <summary>
    /// Optional foot-contact IK / in-place / sole-plane floor-clamp options. <c>null</c> keeps
    /// pure forward-kinematics retargeting.
    /// </summary>
    public ContactIkOptions? ContactIk { get; init; }

    /// <summary>
    /// Optional hand-contact IK options (analytic two-bone arm IK for table rests, armrests,
    /// props, or two-handed holds). <c>null</c> (default) leaves arms on pure FK retargeting.
    /// </summary>
    public HandContactOptions? HandContactIk { get; init; }

    /// <summary>
    /// Optional anatomical joint-limit pass (<see cref="JointLimitSolver"/>) applied after
    /// retargeting and additive IK passes. <c>null</c> (default) leaves poses unclamped.
    /// </summary>
    public JointLimitOptions? JointLimits { get; init; }
    /// <summary>
    /// Optional contact-safe temporal motion smoothing pass (<see cref="MotionSmoother"/>) applied
    /// after IK solves and before joint limits. <c>null</c> (default) leaves poses unsmoothed.
    /// </summary>
    public MotionSmoothingOptions? MotionSmoothing { get; init; }

    /// <summary>
    /// Optional contact-aware constraint blending pass (<see cref="ContactBlender"/>) that blends
    /// foot-contact IK, hand-contact IK, and two-hand constraint solves over the raw retargeted
    /// pose using onset/release ramps and weights. <c>null</c> (default) keeps unblended solves.
    /// </summary>
    public ContactBlendOptions? ContactBlend { get; init; }

    /// <summary>
    /// Optional upper-body and pelvis orientation coordination pass
    /// (<see cref="BodyOrientationCoordinator"/>) that distributes spine twist and aligns or caps
    /// pelvis-to-chest yaw while preserving upper-body facing. <c>null</c> (default) leaves
    /// pelvis and spine rotations unchanged.
    /// </summary>
    public BodyOrientationOptions? BodyOrientation { get; init; }

    /// <summary>
    /// Optional body–environment collision-awareness pass (<see cref="CollisionAwarenessSolver"/>)
    /// that pushes penetrating torso, arm, or leg proxies out of host-supplied
    /// <see cref="Collision.EnvironmentObstacle"/> shapes. <c>null</c> (default) leaves poses
    /// unchanged.
    /// </summary>
    public CollisionAwarenessOptions? CollisionAwareness { get; init; }

    /// <summary>
    /// When <c>true</c>, 30-joint <see cref="SomaClip"/> inputs are expanded onto the 77-joint
    /// SOMA skeleton using the relaxed-hands template so all 30 VRM finger bones articulate.
    /// Defaults to <c>false</c>.
    /// </summary>
    public bool UseSoma77Expansion { get; init; }
    /// <summary>
    /// When <c>true</c> (default), root horizontal translation from the clip is preserved (scaled
    /// by hip-height ratio). When <c>false</c>, horizontal root X/Z is locked to the character's
    /// rest hips X/Z while preserving vertical root height (Y) and all joint rotations.
    /// </summary>
    public bool ApplyRootMotion { get; init; } = true;

    /// <summary>
    /// Optional override for the SOMA rest reference used when interpreting 30-joint
    /// <see cref="SomaClip"/> frames. <c>null</c> honours each clip's own <see cref="SomaClip.RestReference"/>.
    /// </summary>
    public SomaRestReference? RestReferenceOverride { get; init; }
}
