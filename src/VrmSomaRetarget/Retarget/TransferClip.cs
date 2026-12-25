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
        float rootScale)
    {
        Clip = clip;
        Poses = poses;
        Target = target;
        Diagnostics = diagnostics;
        RootScale = rootScale;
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
    /// <summary>Transfers every frame of <paramref name="clip"/> onto <paramref name="target"/>.</summary>
    public static TransferClipResult Transfer(SomaClip clip, Skeleton target)
    {
        ArgumentNullException.ThrowIfNull(clip);
        ArgumentNullException.ThrowIfNull(target);

        var source = SomaAdapter.GetSkeleton(clip.RestReference);
        var rawPoses = new List<Pose>(clip.FrameCount);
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

        var poses = QuaternionSignContinuity.Apply(rawPoses);
        return new TransferClipResult(clip, poses, target, diagnostics, rootScale);
    }
}
