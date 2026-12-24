using VrmSomaRetarget.Canonical;

namespace VrmSomaRetarget.Retarget;

/// <summary>The outcome of a pose transfer: the target pose, the diagnostics and the root scale used.</summary>
public sealed class RetargetResult
{
    internal RetargetResult(Pose pose, Skeleton target, IReadOnlyList<Diagnostic> diagnostics, float rootScale)
    {
        Pose = pose;
        Target = target;
        Diagnostics = diagnostics;
        RootScale = rootScale;
    }

    /// <summary>The transferred pose on the target skeleton, with joint positions from forward kinematics.</summary>
    public Pose Pose { get; }

    /// <summary>The target skeleton.</summary>
    public Skeleton Target { get; }

    /// <summary>Named diagnostics: dropped joints, folded chain joints, interpolated joints and bones at rest.</summary>
    public IReadOnlyList<Diagnostic> Diagnostics { get; }

    /// <summary>
    /// The scale applied to the root displacement: the target hips rest height divided by the
    /// source hips rest height (the VRM Animation guidance, a documented policy choice).
    /// </summary>
    public float RootScale { get; }
}
