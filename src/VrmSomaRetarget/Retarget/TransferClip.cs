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
        bool contactIkApplied = false)
    {
        Clip = clip;
        Poses = poses;
        Target = target;
        Diagnostics = diagnostics;
        RootScale = rootScale;
        ContactIkApplied = contactIkApplied;
    }

    /// <summary>The source clip that was transferred.</summary>
    public SomaClip Clip { get; }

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

    /// <summary>Optional name of the source clip.</summary>
    public string? Name => Clip.Name;

    /// <summary>Frame rate of the source clip, Hz.</summary>
    public float Fps => Clip.Fps;

    /// <summary>Number of frames in the clip.</summary>
    public int FrameCount => Poses.Count;
}

/// <summary>
/// Transfers a whole <see cref="SomaClip"/> onto a target skeleton: each frame goes through the
/// single-pose <see cref="RetargetCore.Transfer(Pose, Skeleton, Skeleton)"/> (kept unchanged), the
/// resulting target poses are made sign-continuous, and the diagnostics are reported once per
/// clip instead of once per frame.
/// </summary>
public static class TransferClip
{
    /// <summary>
    /// Transfers every frame of <paramref name="clip"/> onto <paramref name="target"/> without the
    /// foot-contact solve; the result is identical to the transfer without a contact step.
    /// </summary>
    public static TransferClipResult Transfer(SomaClip clip, Skeleton target)
        => Transfer(clip, target, null);

    /// <summary>
    /// Transfers every frame of <paramref name="clip"/> onto <paramref name="target"/> and, when
    /// <paramref name="contactIk"/> is given with <see cref="ContactIkOptions.Enable"/> or
    /// <see cref="ContactIkOptions.FloorClamp"/> set, applies the opt-in foot-contact solve of
    /// <see cref="FootContactSolver"/> to the transferred poses before the sign continuity pass.
    /// Without options (or with <c>Enable = false</c> and <c>FloorClamp = false</c>) the poses are
    /// unchanged.
    /// </summary>
    public static TransferClipResult Transfer(SomaClip clip, Skeleton target, ContactIkOptions? contactIk)
    {
        Guard.NotNull(clip);
        Guard.NotNull(target);

        var contactIkEnabled = contactIk is not null && (contactIk.Enable || contactIk.FloorClamp);
        if (contactIk is not null)
        {
            contactIk.Validate();
        }

        var source = SomaAdapter.GetSkeleton(clip.RestReference);
        var rawPoses = new List<Pose>(clip.FrameCount);
        var sourcePoses = contactIkEnabled ? new List<Pose>(clip.FrameCount) : null;
        var diagnostics = new List<ClipDiagnostic>();
        var indexByKey = new Dictionary<(string Code, HumanoidJoint? Joint), int>();
        var rootScale = 0f;

        void AddDiagnostic(Diagnostic diagnostic, int frame)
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

        for (var frame = 0; frame < clip.FrameCount; frame++)
        {
            var sourcePose = SomaAdapter.Decode(
                clip.Frames[frame],
                clip.RotationConvention,
                clip.RestReference,
                out var decodeDiagnostics);
            foreach (var diagnostic in decodeDiagnostics)
            {
                AddDiagnostic(diagnostic, frame);
            }

            if (sourcePoses is not null)
            {
                sourcePoses.Add(sourcePose);
            }

            var transfer = RetargetCore.Transfer(sourcePose, source, target);
            foreach (var diagnostic in transfer.Diagnostics)
            {
                AddDiagnostic(diagnostic, frame);
            }

            rawPoses.Add(transfer.Pose);
            if (frame == 0 || (rootScale == 0f && transfer.RootScale != 0f))
            {
                rootScale = transfer.RootScale;
            }
        }

        var signContinuous = QuaternionSignContinuity.Apply(rawPoses);
        IReadOnlyList<Pose> poses = signContinuous;
        if (contactIkEnabled)
        {
            var solved = FootContactSolver.Solve(clip, source, sourcePoses!, target, signContinuous, contactIk);
            poses = QuaternionSignContinuity.Apply(solved);
        }

        return new TransferClipResult(clip, poses, target, diagnostics, rootScale, contactIkEnabled);
    }
}
