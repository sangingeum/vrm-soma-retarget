using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Soma;

namespace VrmSomaRetarget.Retarget;

/// <summary>
/// The outcome of a clip transfer: the sign-continuous target poses, the diagnostics aggregated
/// over the clip, the target skeleton and the root scale used.
/// </summary>
public sealed class TransferClipResult
{
    internal TransferClipResult(
        SomaClip clip,
        IReadOnlyList<Pose> poses,
        Skeleton target,
        IReadOnlyList<ClipDiagnostic> diagnostics,
        float rootScale,
        bool contactIkApplied = false,
        Soma77Clip? expandedClip = null,
        bool handContactIkApplied = false,
        bool jointLimitsApplied = false,
        bool motionSmoothingApplied = false,
        bool contactBlendApplied = false,
        bool bodyOrientationApplied = false,
        bool collisionAwarenessApplied = false)
    {
        Clip = clip;
        Poses = poses;
        Target = target;
        Diagnostics = diagnostics;
        RootScale = rootScale;
        ContactIkApplied = contactIkApplied;
        ExpandedClip = expandedClip;
        HandContactIkApplied = handContactIkApplied;
        JointLimitsApplied = jointLimitsApplied;
        MotionSmoothingApplied = motionSmoothingApplied;
        ContactBlendApplied = contactBlendApplied;
        BodyOrientationApplied = bodyOrientationApplied;
        CollisionAwarenessApplied = collisionAwarenessApplied;
    }

    /// <summary>The source clip that was transferred.</summary>
    public SomaClip Clip { get; }

    /// <summary>The 77-joint SOMA clip when transferred on the SOMA-77 path, or null on the 30-joint path.</summary>
    public Soma77Clip? ExpandedClip { get; }

    /// <summary>Whether the transfer ran through the 77-joint SOMA skeleton (driving the articulated finger chains).</summary>
    public bool Soma77Applied => ExpandedClip is not null;

    /// <summary>
    /// Per-frame target poses in frame order, with joint positions from forward kinematics and
    /// local rotations whose sign is continuous across frames (see <see cref="QuaternionSignContinuity"/>).
    /// </summary>
    public IReadOnlyList<Pose> Poses { get; }

    /// <summary>The target skeleton.</summary>
    public Skeleton Target { get; }

    /// <summary>
    /// The per-clip diagnostics: one entry per distinct (code, joint) raised while decoding and
    /// transferring the frames, with the first frame it occurred on and how many frames carried it.
    /// </summary>
    public IReadOnlyList<ClipDiagnostic> Diagnostics { get; }

    /// <summary>The target-to-source hip height ratio used to scale the root displacement.</summary>
    public float RootScale { get; }

    /// <summary>Whether the optional foot-contact solve was applied to <see cref="Poses"/>.</summary>
    public bool ContactIkApplied { get; }

    /// <summary>Whether the optional hand-contact IK solve was applied to <see cref="Poses"/>.</summary>
    public bool HandContactIkApplied { get; }

    /// <summary>Whether the optional anatomical joint-limit pass was applied to <see cref="Poses"/>.</summary>
    public bool JointLimitsApplied { get; }

    /// <summary>Whether the optional temporal motion smoothing pass was applied to <see cref="Poses"/>.</summary>
    public bool MotionSmoothingApplied { get; }

    /// <summary>Whether the optional contact-aware constraint blending pass was applied to <see cref="Poses"/>.</summary>
    public bool ContactBlendApplied { get; }

    /// <summary>Whether the optional upper-body and pelvis orientation coordination pass was applied to <see cref="Poses"/>.</summary>
    public bool BodyOrientationApplied { get; }

    /// <summary>Whether the optional body–environment collision-awareness pass was applied to <see cref="Poses"/>.</summary>
    public bool CollisionAwarenessApplied { get; }

    /// <summary>Optional name of the source clip.</summary>
    public string? Name => Clip.Name;

    /// <summary>Frame rate of the source clip, Hz.</summary>
    public float Fps => Clip.Fps;

    /// <summary>Number of frames in the clip.</summary>
    public int FrameCount => Poses.Count;
}

/// <summary>
/// Transfers a whole <see cref="SomaClip"/> or <see cref="Soma77Clip"/> onto a target skeleton:
/// each frame goes through the single-pose <see cref="RetargetCore.Transfer(Pose, Skeleton, Skeleton)"/>
/// (kept unchanged), the resulting target poses are made sign-continuous, and the diagnostics are
/// reported once per clip instead of once per frame.
/// </summary>
public static class TransferClip
{
    /// <summary>
    /// Transfers every frame of <paramref name="clip"/> onto <paramref name="target"/> without the
    /// foot-contact solve; the result is identical to the transfer without a contact step.
    /// </summary>
    public static TransferClipResult Transfer(SomaClip clip, Skeleton target)
        => Transfer(clip, target, null, null, null, null);

    /// <summary>
    /// Transfers every frame of <paramref name="clip"/> onto <paramref name="target"/> and, when
    /// <paramref name="contactIk"/> is given with <see cref="ContactIkOptions.Enable"/> or
    /// <see cref="ContactIkOptions.FloorClamp"/> set, applies the opt-in foot-contact solve of
    /// <see cref="FootContactSolver"/> to the transferred poses before the sign continuity pass.
    /// Without options (or with <c>Enable = false</c> and <c>FloorClamp = false</c>) the poses are
    /// unchanged.
    /// </summary>
    public static TransferClipResult Transfer(SomaClip clip, Skeleton target, ContactIkOptions? contactIk)
        => Transfer(clip, target, contactIk, null, null, null);

    /// <summary>
    /// Transfers every frame of <paramref name="clip"/> onto <paramref name="target"/> with
    /// optional foot-contact IK (<paramref name="contactIk"/>) and opt-in hand-contact IK
    /// (<paramref name="handContact"/>). When <paramref name="handContact"/> is <c>null</c>,
    /// disabled, or carries no targets, the output is bit-identical to the non-hand-IK overload.
    /// </summary>
    public static TransferClipResult Transfer(
        SomaClip clip,
        Skeleton target,
        ContactIkOptions? contactIk,
        HandContactOptions? handContact)
        => Transfer(clip, target, contactIk, handContact, null, null);

    /// <summary>
    /// Transfers every frame of <paramref name="clip"/> onto <paramref name="target"/> with
    /// optional foot-contact IK (<paramref name="contactIk"/>), opt-in hand-contact IK
    /// (<paramref name="handContact"/>), and opt-in anatomical joint limits
    /// (<paramref name="jointLimits"/>). Disabled passes leave poses bit-identical.
    /// </summary>
    public static TransferClipResult Transfer(
        SomaClip clip,
        Skeleton target,
        ContactIkOptions? contactIk,
        HandContactOptions? handContact,
        JointLimitOptions? jointLimits)
        => Transfer(clip, target, contactIk, handContact, jointLimits, null);

    /// <summary>
    /// Transfers every frame of <paramref name="clip"/> onto <paramref name="target"/> with
    /// opt-in foot-contact IK, hand-contact IK, contact-safe temporal motion smoothing
    /// (<paramref name="motionSmoothing"/>), and anatomical joint limits (run last so clamped
    /// limits hold after all solves and smoothing). Disabled passes leave poses bit-identical.
    /// </summary>
    public static TransferClipResult Transfer(
        SomaClip clip,
        Skeleton target,
        ContactIkOptions? contactIk,
        HandContactOptions? handContact,
        JointLimitOptions? jointLimits,
        MotionSmoothingOptions? motionSmoothing)
        => Transfer(clip, target, contactIk, handContact, jointLimits, motionSmoothing, null);

    /// <summary>
    /// Transfers every frame of <paramref name="clip"/> onto <paramref name="target"/> with
    /// opt-in foot-contact IK, hand-contact IK, contact-aware constraint blending
    /// (<paramref name="contactBlend"/>), contact-safe temporal motion smoothing
    /// (<paramref name="motionSmoothing"/>), and anatomical joint limits (run last so clamped
    /// limits hold after all solves, blending, and smoothing). Disabled passes leave poses
    /// bit-identical.
    /// </summary>
    public static TransferClipResult Transfer(
        SomaClip clip,
        Skeleton target,
        ContactIkOptions? contactIk,
        HandContactOptions? handContact,
        JointLimitOptions? jointLimits,
        MotionSmoothingOptions? motionSmoothing,
        ContactBlendOptions? contactBlend)
        => Transfer(clip, target, contactIk, handContact, jointLimits, motionSmoothing, contactBlend, null);

    /// <summary>
    /// Transfers every frame of <paramref name="clip"/> onto <paramref name="target"/> with
    /// opt-in body-orientation coordination (<paramref name="bodyOrientation"/>), foot-contact IK,
    /// hand-contact IK, contact-aware constraint blending (<paramref name="contactBlend"/>),
    /// contact-safe temporal motion smoothing (<paramref name="motionSmoothing"/>), and anatomical
    /// joint limits (run last). Disabled passes leave poses bit-identical.
    /// </summary>
    public static TransferClipResult Transfer(
        SomaClip clip,
        Skeleton target,
        ContactIkOptions? contactIk,
        HandContactOptions? handContact,
        JointLimitOptions? jointLimits,
        MotionSmoothingOptions? motionSmoothing,
        ContactBlendOptions? contactBlend,
        BodyOrientationOptions? bodyOrientation)
        => Transfer(clip, target, contactIk, handContact, jointLimits, motionSmoothing, contactBlend, bodyOrientation, null);

    /// <summary>
    /// Transfers every frame of <paramref name="clip"/> onto <paramref name="target"/> with
    /// opt-in body-orientation coordination, foot-contact IK, hand-contact IK, contact-aware
    /// constraint blending, body–environment collision awareness (<paramref name="collisionAwareness"/>),
    /// contact-safe temporal motion smoothing, and anatomical joint limits (run last). Disabled
    /// passes leave poses bit-identical.
    /// </summary>
    public static TransferClipResult Transfer(
        SomaClip clip,
        Skeleton target,
        ContactIkOptions? contactIk,
        HandContactOptions? handContact,
        JointLimitOptions? jointLimits,
        MotionSmoothingOptions? motionSmoothing,
        ContactBlendOptions? contactBlend,
        BodyOrientationOptions? bodyOrientation,
        CollisionAwarenessOptions? collisionAwareness)
    {
        Guard.NotNull(clip);
        Guard.NotNull(target);

        var bodyOrientationEnabled = bodyOrientation is not null && bodyOrientation.Enable;
        if (bodyOrientation is not null)
        {
            bodyOrientation.Validate();
        }

        var collisionAwarenessEnabled = collisionAwareness is not null && collisionAwareness.HasActiveObstacles;
        if (collisionAwareness is not null)
        {
            collisionAwareness.Validate();
        }

        var contactIkEnabled = contactIk is not null && (contactIk.Enable || contactIk.FloorClamp);
        if (contactIk is not null)
        {
            contactIk.Validate();
        }

        var handContactEnabled = handContact is not null && handContact.Enable && handContact.HasAnyTargets;
        if (handContact is not null)
        {
            handContact.Validate(clip.FrameCount);
        }

        var contactBlendEnabled = contactBlend is not null && contactBlend.Enable;
        if (contactBlend is not null)
        {
            contactBlend.Validate(clip.FrameCount);
        }

        var smoothingEnabled = motionSmoothing is not null && motionSmoothing.Enable;
        if (motionSmoothing is not null)
        {
            motionSmoothing.Validate();
        }

        var jointLimitsEnabled = jointLimits is not null && jointLimits.Enable;
        if (jointLimits is not null)
        {
            jointLimits.Validate();
        }

        var source = SomaAdapter.GetSkeleton(clip.RestReference);
        var decodedPoses = new Pose[clip.FrameCount];
        var decodeDiagsPerFrame = new IReadOnlyList<Diagnostic>[clip.FrameCount];
        for (var frame = 0; frame < clip.FrameCount; frame++)
        {
            decodedPoses[frame] = SomaAdapter.Decode(
                clip.Frames[frame],
                clip.RotationConvention,
                clip.RestReference,
                out var frameDiags);
            decodeDiagsPerFrame[frame] = frameDiags;
        }

        return TransferDecoded30(
            clip,
            source,
            decodedPoses,
            decodeDiagsPerFrame,
            target,
            contactIk,
            handContact,
            jointLimits,
            motionSmoothing,
            contactBlend,
            bodyOrientation,
            collisionAwareness);
    }

    internal static TransferClipResult TransferDecoded30(
        SomaClip clip,
        Skeleton source,
        IReadOnlyList<Pose> decodedSourcePoses,
        IReadOnlyList<IReadOnlyList<Diagnostic>> decodeDiagnosticsPerFrame,
        Skeleton target,
        ContactIkOptions? contactIk,
        HandContactOptions? handContact,
        JointLimitOptions? jointLimits,
        MotionSmoothingOptions? motionSmoothing,
        ContactBlendOptions? contactBlend,
        BodyOrientationOptions? bodyOrientation,
        CollisionAwarenessOptions? collisionAwareness)
    {
        var bodyOrientationEnabled = bodyOrientation is not null && bodyOrientation.Enable;
        if (bodyOrientation is not null)
        {
            bodyOrientation.Validate();
        }

        var collisionAwarenessEnabled = collisionAwareness is not null && collisionAwareness.HasActiveObstacles;
        if (collisionAwareness is not null)
        {
            collisionAwareness.Validate();
        }

        var contactIkEnabled = contactIk is not null && (contactIk.Enable || contactIk.FloorClamp);
        if (contactIk is not null)
        {
            contactIk.Validate();
        }

        var handContactEnabled = handContact is not null && handContact.Enable && handContact.HasAnyTargets;
        if (handContact is not null)
        {
            handContact.Validate(clip.FrameCount);
        }

        var contactBlendEnabled = contactBlend is not null && contactBlend.Enable;
        if (contactBlend is not null)
        {
            contactBlend.Validate(clip.FrameCount);
        }

        var smoothingEnabled = motionSmoothing is not null && motionSmoothing.Enable;
        if (motionSmoothing is not null)
        {
            motionSmoothing.Validate();
        }

        var jointLimitsEnabled = jointLimits is not null && jointLimits.Enable;
        if (jointLimits is not null)
        {
            jointLimits.Validate();
        }

        var rawPoses = new List<Pose>(clip.FrameCount);
        var sourcePoses = contactIkEnabled ? new List<Pose>(clip.FrameCount) : null;
        var diagnostics = new List<ClipDiagnostic>();
        var indexByKey = new Dictionary<(string Code, HumanoidJoint? Joint), int>();
        var rootScale = 0f;

        for (var frame = 0; frame < clip.FrameCount; frame++)
        {
            var sourcePose = decodedSourcePoses[frame];
            foreach (var diagnostic in decodeDiagnosticsPerFrame[frame])
            {
                AddDiagnostic(diagnostics, indexByKey, diagnostic, frame);
            }

            if (sourcePoses is not null)
            {
                sourcePoses.Add(sourcePose);
            }

            var transfer = RetargetCore.Transfer(sourcePose, source, target);
            foreach (var diagnostic in transfer.Diagnostics)
            {
                AddDiagnostic(diagnostics, indexByKey, diagnostic, frame);
            }

            rawPoses.Add(transfer.Pose);
            if (frame == 0 || (rootScale == 0f && transfer.RootScale != 0f))
            {
                rootScale = transfer.RootScale;
            }
        }

        var signContinuous = QuaternionSignContinuity.Apply(rawPoses);
        IReadOnlyList<Pose> poses = signContinuous;
        if (bodyOrientationEnabled)
        {
            poses = BodyOrientationCoordinator.ApplyClip(target, poses, bodyOrientation);
        }

        var preContactPoses = poses;
        if (contactIkEnabled)
        {
            var solved = FootContactSolver.Solve(clip, source, sourcePoses!, target, poses, contactIk);
            poses = QuaternionSignContinuity.Apply(solved);
        }

        if (handContactEnabled)
        {
            var handDiagnostics = new List<ClipDiagnostic>();
            var solvedHands = HandContactSolver.SolveClip(target, poses, handContact, handDiagnostics);
            poses = QuaternionSignContinuity.Apply(solvedHands);
            MergeClipDiagnostics(diagnostics, indexByKey, handDiagnostics);
        }

        var contactBlendApplied = false;
        if (contactBlendEnabled && (contactIkEnabled || handContactEnabled))
        {
            var activeContacts = ContactBlender.BuildClipContactList(
                clip,
                target,
                preContactPoses,
                poses,
                contactIk,
                handContact);
            poses = ContactBlender.BlendClip(target, preContactPoses, poses, contactBlend, activeContacts);
            contactBlendApplied = true;
        }

        if (collisionAwarenessEnabled)
        {
            var collisionDiagnostics = new List<ClipDiagnostic>();
            var resolved = CollisionAwarenessSolver.ResolveClip(target, poses, collisionAwareness, collisionDiagnostics);
            if (!ReferenceEquals(resolved, poses))
            {
                poses = QuaternionSignContinuity.Apply(resolved);
            }

            MergeClipDiagnostics(diagnostics, indexByKey, collisionDiagnostics);
        }

        if (smoothingEnabled)
        {
            var protectedJoints = motionSmoothing!.ProtectContacts
                ? MotionSmoother.BuildClipProtectionList(clip, handContact)
                : null;
            var smoothed = MotionSmoother.SmoothClip(target, poses, clip.Fps, motionSmoothing, protectedJoints);
            if (!ReferenceEquals(smoothed, poses))
            {
                poses = QuaternionSignContinuity.Apply(smoothed);
            }
        }

        if (jointLimitsEnabled)
        {
            var limitDiagnostics = new List<ClipDiagnostic>();
            var clamped = JointLimitSolver.ClampClip(target, poses, jointLimits, limitDiagnostics);
            if (!ReferenceEquals(clamped, poses))
            {
                poses = QuaternionSignContinuity.Apply(clamped);
            }

            MergeClipDiagnostics(diagnostics, indexByKey, limitDiagnostics);
        }

        return new TransferClipResult(
            clip,
            poses,
            target,
            diagnostics,
            rootScale,
            contactIkEnabled,
            expandedClip: null,
            handContactIkApplied: handContactEnabled,
            jointLimitsApplied: jointLimitsEnabled,
            motionSmoothingApplied: smoothingEnabled,
            contactBlendApplied: contactBlendApplied,
            bodyOrientationApplied: bodyOrientationEnabled,
            collisionAwarenessApplied: collisionAwarenessEnabled);
    }

    /// <summary>
    /// Expands a 30-joint <see cref="SomaClip"/> onto the 77-joint SOMA skeleton via
    /// <see cref="Soma77Adapter.ExpandClip"/> (relaxed-hands template + 30-joint overwrite +
    /// 77-tree FK) and transfers every frame onto <paramref name="target"/>, driving all 30
    /// canonical finger bones directly.
    /// </summary>
    public static TransferClipResult TransferExpanded(SomaClip clip, Skeleton target, ContactIkOptions? contactIk = null)
        => TransferExpanded(clip, target, contactIk, null, null, null);

    /// <summary>
    /// Expands a 30-joint <see cref="SomaClip"/> onto the 77-joint SOMA skeleton and transfers
    /// every frame onto <paramref name="target"/> with optional foot-contact IK and opt-in
    /// hand-contact IK.
    /// </summary>
    public static TransferClipResult TransferExpanded(
        SomaClip clip,
        Skeleton target,
        ContactIkOptions? contactIk,
        HandContactOptions? handContact)
        => TransferExpanded(clip, target, contactIk, handContact, null, null);

    /// <summary>
    /// Expands a 30-joint <see cref="SomaClip"/> onto the 77-joint SOMA skeleton and transfers
    /// every frame onto <paramref name="target"/> with optional foot-contact IK, hand-contact IK,
    /// and anatomical joint limits.
    /// </summary>
    public static TransferClipResult TransferExpanded(
        SomaClip clip,
        Skeleton target,
        ContactIkOptions? contactIk,
        HandContactOptions? handContact,
        JointLimitOptions? jointLimits)
        => TransferExpanded(clip, target, contactIk, handContact, jointLimits, null);

    /// <summary>
    /// Expands a 30-joint <see cref="SomaClip"/> onto the 77-joint SOMA skeleton and transfers
    /// every frame onto <paramref name="target"/> with optional foot-contact IK, hand-contact IK,
    /// contact-safe motion smoothing, and anatomical joint limits.
    /// </summary>
    public static TransferClipResult TransferExpanded(
        SomaClip clip,
        Skeleton target,
        ContactIkOptions? contactIk,
        HandContactOptions? handContact,
        JointLimitOptions? jointLimits,
        MotionSmoothingOptions? motionSmoothing)
        => TransferExpanded(clip, target, contactIk, handContact, jointLimits, motionSmoothing, null);

    /// <summary>
    /// Expands a 30-joint <see cref="SomaClip"/> onto the 77-joint SOMA skeleton and transfers
    /// every frame onto <paramref name="target"/> with optional foot-contact IK, hand-contact IK,
    /// contact-aware constraint blending, contact-safe motion smoothing, and anatomical joint limits.
    /// </summary>
    public static TransferClipResult TransferExpanded(
        SomaClip clip,
        Skeleton target,
        ContactIkOptions? contactIk,
        HandContactOptions? handContact,
        JointLimitOptions? jointLimits,
        MotionSmoothingOptions? motionSmoothing,
        ContactBlendOptions? contactBlend)
        => TransferExpanded(clip, target, contactIk, handContact, jointLimits, motionSmoothing, contactBlend, null);

    /// <summary>
    /// Expands a 30-joint <see cref="SomaClip"/> onto the 77-joint SOMA skeleton and transfers
    /// every frame onto <paramref name="target"/> with optional body-orientation coordination,
    /// foot-contact IK, hand-contact IK, contact-aware constraint blending, contact-safe motion
    /// smoothing, and anatomical joint limits.
    /// </summary>
    public static TransferClipResult TransferExpanded(
        SomaClip clip,
        Skeleton target,
        ContactIkOptions? contactIk,
        HandContactOptions? handContact,
        JointLimitOptions? jointLimits,
        MotionSmoothingOptions? motionSmoothing,
        ContactBlendOptions? contactBlend,
        BodyOrientationOptions? bodyOrientation)
        => TransferExpanded(clip, target, contactIk, handContact, jointLimits, motionSmoothing, contactBlend, bodyOrientation, null);

    /// <summary>
    /// Expands a 30-joint <see cref="SomaClip"/> onto the 77-joint SOMA skeleton and transfers
    /// every frame onto <paramref name="target"/> with optional body-orientation coordination,
    /// foot-contact IK, hand-contact IK, contact-aware constraint blending, body–environment
    /// collision awareness, contact-safe motion smoothing, and anatomical joint limits.
    /// </summary>
    public static TransferClipResult TransferExpanded(
        SomaClip clip,
        Skeleton target,
        ContactIkOptions? contactIk,
        HandContactOptions? handContact,
        JointLimitOptions? jointLimits,
        MotionSmoothingOptions? motionSmoothing,
        ContactBlendOptions? contactBlend,
        BodyOrientationOptions? bodyOrientation,
        CollisionAwarenessOptions? collisionAwareness)
    {
        Guard.NotNull(clip);
        Guard.NotNull(target);
        return Transfer(Soma77Adapter.ExpandClip(clip), target, contactIk, handContact, jointLimits, motionSmoothing, contactBlend, bodyOrientation, collisionAwareness);
    }

    /// <summary>
    /// Transfers every frame of a 77-joint <see cref="Soma77Clip"/> onto <paramref name="target"/>
    /// using the canonical 77-tree T-pose rest skeleton (<see cref="Soma77Adapter.Skeleton"/>),
    /// driving the 30 VRM finger bones directly from the 77-joint finger chains, with optional
    /// foot-contact IK or floor clamping.
    /// </summary>
    public static TransferClipResult Transfer(Soma77Clip clip, Skeleton target, ContactIkOptions? contactIk = null)
        => Transfer(clip, target, contactIk, null, null, null);

    /// <summary>
    /// Transfers every frame of a 77-joint <see cref="Soma77Clip"/> onto <paramref name="target"/>
    /// with optional foot-contact IK and opt-in hand-contact IK (preserving all 30 finger bone
    /// curls attached to the solved hand orientation).
    /// </summary>
    public static TransferClipResult Transfer(
        Soma77Clip clip,
        Skeleton target,
        ContactIkOptions? contactIk,
        HandContactOptions? handContact)
        => Transfer(clip, target, contactIk, handContact, null, null);

    /// <summary>
    /// Transfers every frame of a 77-joint <see cref="Soma77Clip"/> onto <paramref name="target"/>
    /// with optional foot-contact IK, opt-in hand-contact IK, and opt-in anatomical joint limits.
    /// </summary>
    public static TransferClipResult Transfer(
        Soma77Clip clip,
        Skeleton target,
        ContactIkOptions? contactIk,
        HandContactOptions? handContact,
        JointLimitOptions? jointLimits)
        => Transfer(clip, target, contactIk, handContact, jointLimits, null);

    /// <summary>
    /// Transfers every frame of a 77-joint <see cref="Soma77Clip"/> onto <paramref name="target"/>
    /// with optional foot-contact IK, opt-in hand-contact IK, contact-safe motion smoothing, and
    /// opt-in anatomical joint limits.
    /// </summary>
    public static TransferClipResult Transfer(
        Soma77Clip clip,
        Skeleton target,
        ContactIkOptions? contactIk,
        HandContactOptions? handContact,
        JointLimitOptions? jointLimits,
        MotionSmoothingOptions? motionSmoothing)
        => Transfer(clip, target, contactIk, handContact, jointLimits, motionSmoothing, null);

    /// <summary>
    /// Transfers every frame of a 77-joint <see cref="Soma77Clip"/> onto <paramref name="target"/>
    /// with optional foot-contact IK, opt-in hand-contact IK, contact-aware constraint blending
    /// (<paramref name="contactBlend"/>), contact-safe motion smoothing, and opt-in anatomical
    /// joint limits.
    /// </summary>
    public static TransferClipResult Transfer(
        Soma77Clip clip,
        Skeleton target,
        ContactIkOptions? contactIk,
        HandContactOptions? handContact,
        JointLimitOptions? jointLimits,
        MotionSmoothingOptions? motionSmoothing,
        ContactBlendOptions? contactBlend)
        => Transfer(clip, target, contactIk, handContact, jointLimits, motionSmoothing, contactBlend, null);

    /// <summary>
    /// Transfers every frame of a 77-joint <see cref="Soma77Clip"/> onto <paramref name="target"/>
    /// with optional body-orientation coordination (<paramref name="bodyOrientation"/>),
    /// foot-contact IK, opt-in hand-contact IK, contact-aware constraint blending
    /// (<paramref name="contactBlend"/>), contact-safe motion smoothing, and opt-in anatomical
    /// joint limits.
    /// </summary>
    public static TransferClipResult Transfer(
        Soma77Clip clip,
        Skeleton target,
        ContactIkOptions? contactIk,
        HandContactOptions? handContact,
        JointLimitOptions? jointLimits,
        MotionSmoothingOptions? motionSmoothing,
        ContactBlendOptions? contactBlend,
        BodyOrientationOptions? bodyOrientation)
        => Transfer(clip, target, contactIk, handContact, jointLimits, motionSmoothing, contactBlend, bodyOrientation, null);

    /// <summary>
    /// Transfers every frame of a 77-joint <see cref="Soma77Clip"/> onto <paramref name="target"/>
    /// with optional body-orientation coordination, foot-contact IK, opt-in hand-contact IK,
    /// contact-aware constraint blending, body–environment collision awareness
    /// (<paramref name="collisionAwareness"/>), contact-safe motion smoothing, and opt-in
    /// anatomical joint limits.
    /// </summary>
    public static TransferClipResult Transfer(
        Soma77Clip clip,
        Skeleton target,
        ContactIkOptions? contactIk,
        HandContactOptions? handContact,
        JointLimitOptions? jointLimits,
        MotionSmoothingOptions? motionSmoothing,
        ContactBlendOptions? contactBlend,
        BodyOrientationOptions? bodyOrientation,
        CollisionAwarenessOptions? collisionAwareness)
    {
        Guard.NotNull(clip);
        Guard.NotNull(target);

        var bodyOrientationEnabled = bodyOrientation is not null && bodyOrientation.Enable;
        if (bodyOrientation is not null)
        {
            bodyOrientation.Validate();
        }

        var collisionAwarenessEnabled = collisionAwareness is not null && collisionAwareness.HasActiveObstacles;
        if (collisionAwareness is not null)
        {
            collisionAwareness.Validate();
        }

        var contactIkEnabled = contactIk is not null && (contactIk.Enable || contactIk.FloorClamp);
        if (contactIk is not null)
        {
            contactIk.Validate();
        }

        var handContactEnabled = handContact is not null && handContact.Enable && handContact.HasAnyTargets;
        if (handContact is not null)
        {
            handContact.Validate(clip.FrameCount);
        }

        var contactBlendEnabled = contactBlend is not null && contactBlend.Enable;
        if (contactBlend is not null)
        {
            contactBlend.Validate(clip.FrameCount);
        }

        var smoothingEnabled = motionSmoothing is not null && motionSmoothing.Enable;
        if (motionSmoothing is not null)
        {
            motionSmoothing.Validate();
        }

        var jointLimitsEnabled = jointLimits is not null && jointLimits.Enable;
        if (jointLimits is not null)
        {
            jointLimits.Validate();
        }

        var source = Soma77Adapter.Skeleton;
        var decodedPoses = new Pose[clip.FrameCount];
        var decodeDiagsPerFrame = new IReadOnlyList<Diagnostic>[clip.FrameCount];
        for (var frame = 0; frame < clip.FrameCount; frame++)
        {
            decodedPoses[frame] = Soma77Adapter.Decode(clip.Frames[frame], out var frameDiags);
            decodeDiagsPerFrame[frame] = frameDiags;
        }

        return TransferDecoded77(
            clip,
            source,
            decodedPoses,
            decodeDiagsPerFrame,
            target,
            contactIk,
            handContact,
            jointLimits,
            motionSmoothing,
            contactBlend,
            bodyOrientation,
            collisionAwareness);
    }

    internal static TransferClipResult TransferDecoded77(
        Soma77Clip clip,
        Skeleton source,
        IReadOnlyList<Pose> decodedSourcePoses,
        IReadOnlyList<IReadOnlyList<Diagnostic>> decodeDiagnosticsPerFrame,
        Skeleton target,
        ContactIkOptions? contactIk,
        HandContactOptions? handContact,
        JointLimitOptions? jointLimits,
        MotionSmoothingOptions? motionSmoothing,
        ContactBlendOptions? contactBlend,
        BodyOrientationOptions? bodyOrientation,
        CollisionAwarenessOptions? collisionAwareness)
    {
        var bodyOrientationEnabled = bodyOrientation is not null && bodyOrientation.Enable;
        if (bodyOrientation is not null)
        {
            bodyOrientation.Validate();
        }

        var collisionAwarenessEnabled = collisionAwareness is not null && collisionAwareness.HasActiveObstacles;
        if (collisionAwareness is not null)
        {
            collisionAwareness.Validate();
        }

        var contactIkEnabled = contactIk is not null && (contactIk.Enable || contactIk.FloorClamp);
        if (contactIk is not null)
        {
            contactIk.Validate();
        }

        var handContactEnabled = handContact is not null && handContact.Enable && handContact.HasAnyTargets;
        if (handContact is not null)
        {
            handContact.Validate(clip.FrameCount);
        }

        var contactBlendEnabled = contactBlend is not null && contactBlend.Enable;
        if (contactBlend is not null)
        {
            contactBlend.Validate(clip.FrameCount);
        }

        var smoothingEnabled = motionSmoothing is not null && motionSmoothing.Enable;
        if (motionSmoothing is not null)
        {
            motionSmoothing.Validate();
        }

        var jointLimitsEnabled = jointLimits is not null && jointLimits.Enable;
        if (jointLimits is not null)
        {
            jointLimits.Validate();
        }

        var rawPoses = new List<Pose>(clip.FrameCount);
        var sourcePoses = contactIkEnabled ? new List<Pose>(clip.FrameCount) : null;
        var diagnostics = new List<ClipDiagnostic>();
        var indexByKey = new Dictionary<(string Code, HumanoidJoint? Joint), int>();
        var rootScale = 0f;

        for (var frame = 0; frame < clip.FrameCount; frame++)
        {
            var sourcePose = decodedSourcePoses[frame];
            foreach (var diagnostic in decodeDiagnosticsPerFrame[frame])
            {
                AddDiagnostic(diagnostics, indexByKey, diagnostic, frame);
            }

            if (sourcePoses is not null)
            {
                sourcePoses.Add(sourcePose);
            }

            var transfer = RetargetCore.Transfer(sourcePose, source, target);
            foreach (var diagnostic in transfer.Diagnostics)
            {
                AddDiagnostic(diagnostics, indexByKey, diagnostic, frame);
            }

            rawPoses.Add(transfer.Pose);
            if (frame == 0 || (rootScale == 0f && transfer.RootScale != 0f))
            {
                rootScale = transfer.RootScale;
            }
        }

        var soma30Clip = clip.ToSoma30Clip();
        var signContinuous = QuaternionSignContinuity.Apply(rawPoses);
        IReadOnlyList<Pose> poses = signContinuous;
        if (bodyOrientationEnabled)
        {
            poses = BodyOrientationCoordinator.ApplyClip(target, poses, bodyOrientation);
        }

        var preContactPoses = poses;
        if (contactIkEnabled)
        {
            var solved = FootContactSolver.Solve(soma30Clip, source, sourcePoses!, target, poses, contactIk);
            poses = QuaternionSignContinuity.Apply(solved);
        }

        if (handContactEnabled)
        {
            var handDiagnostics = new List<ClipDiagnostic>();
            var solvedHands = HandContactSolver.SolveClip(target, poses, handContact, handDiagnostics);
            poses = QuaternionSignContinuity.Apply(solvedHands);
            MergeClipDiagnostics(diagnostics, indexByKey, handDiagnostics);
        }

        var contactBlendApplied = false;
        if (contactBlendEnabled && (contactIkEnabled || handContactEnabled))
        {
            var activeContacts = ContactBlender.BuildClipContactList(
                soma30Clip,
                target,
                preContactPoses,
                poses,
                contactIk,
                handContact);
            poses = ContactBlender.BlendClip(target, preContactPoses, poses, contactBlend, activeContacts);
            contactBlendApplied = true;
        }

        if (collisionAwarenessEnabled)
        {
            var collisionDiagnostics = new List<ClipDiagnostic>();
            var resolved = CollisionAwarenessSolver.ResolveClip(target, poses, collisionAwareness, collisionDiagnostics);
            if (!ReferenceEquals(resolved, poses))
            {
                poses = QuaternionSignContinuity.Apply(resolved);
            }

            MergeClipDiagnostics(diagnostics, indexByKey, collisionDiagnostics);
        }

        if (smoothingEnabled)
        {
            var protectedJoints = motionSmoothing!.ProtectContacts
                ? MotionSmoother.BuildClipProtectionList(soma30Clip, handContact)
                : null;
            var smoothed = MotionSmoother.SmoothClip(target, poses, clip.Fps, motionSmoothing, protectedJoints);
            if (!ReferenceEquals(smoothed, poses))
            {
                poses = QuaternionSignContinuity.Apply(smoothed);
            }
        }

        if (jointLimitsEnabled)
        {
            var limitDiagnostics = new List<ClipDiagnostic>();
            var clamped = JointLimitSolver.ClampClip(target, poses, jointLimits, limitDiagnostics);
            if (!ReferenceEquals(clamped, poses))
            {
                poses = QuaternionSignContinuity.Apply(clamped);
            }

            MergeClipDiagnostics(diagnostics, indexByKey, limitDiagnostics);
        }

        return new TransferClipResult(
            soma30Clip,
            poses,
            target,
            diagnostics,
            rootScale,
            contactIkEnabled,
            clip,
            handContactEnabled,
            jointLimitsEnabled,
            smoothingEnabled,
            contactBlendApplied,
            bodyOrientationEnabled,
            collisionAwarenessEnabled);
    }

    private static void AddDiagnostic(
        List<ClipDiagnostic> diagnostics,
        Dictionary<(string Code, HumanoidJoint? Joint), int> indexByKey,
        Diagnostic diagnostic,
        int frame)
    {
        var key = (diagnostic.Code, diagnostic.Joint);
        if (indexByKey.TryGetValue(key, out var index))
        {
            var existing = diagnostics[index];
            diagnostics[index] = existing with { OccurrenceCount = existing.OccurrenceCount + 1 };
        }
        else
        {
            indexByKey[key] = diagnostics.Count;
            diagnostics.Add(ClipDiagnostic.FromDiagnostic(diagnostic, frame));
        }
    }

    private static void MergeClipDiagnostics(
        List<ClipDiagnostic> target,
        Dictionary<(string Code, HumanoidJoint? Joint), int> indexByKey,
        List<ClipDiagnostic> incoming)
    {
        for (var i = 0; i < incoming.Count; i++)
        {
            var item = incoming[i];
            var key = (item.Code, item.Joint);
            if (indexByKey.TryGetValue(key, out var index))
            {
                var existing = target[index];
                target[index] = existing with
                {
                    FirstFrame = Math.Min(existing.FirstFrame, item.FirstFrame),
                    OccurrenceCount = existing.OccurrenceCount + item.OccurrenceCount,
                };
            }
            else
            {
                indexByKey[key] = target.Count;
                target.Add(item);
            }
        }
    }
}
