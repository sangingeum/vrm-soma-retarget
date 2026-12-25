using System.Numerics;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Clips;
using VrmSomaRetarget.Retarget;
using VrmSomaRetarget.Soma;
using VrmSomaRetarget.Vrm;

namespace DemoClipChecks;

/// <summary>
/// The per-frame joint positions of one subject of a demo clip: the SOMA skeleton itself (the clip
/// JSON decoded in its rest reference) or one character retargeted onto its own skeleton, with
/// the clip's prop boxes placed for it.
/// </summary>
public sealed class ClipSubject
{
    public ClipSubject(
        string name,
        Skeleton skeleton,
        IReadOnlyList<Vector3[]> positions,
        float fps,
        float rootScale,
        IReadOnlyList<PlacedBox> props)
    {
        Name = name;
        Skeleton = skeleton;
        Positions = positions;
        Fps = fps;
        RootScale = rootScale;
        Props = props;
    }

    /// <summary>"SOMA" or the character's name.</summary>
    public string Name { get; }

    public Skeleton Skeleton { get; }

    /// <summary>Model-space joint positions per frame (glTF right-handed, +Y up, +Z forward, metres), indexed as the skeleton.</summary>
    public IReadOnlyList<Vector3[]> Positions { get; }

    public float Fps { get; }

    public int FrameCount => Positions.Count;

    /// <summary>The target-to-source hip height ratio; 1 for the SOMA clip itself.</summary>
    public float RootScale { get; }

    public IReadOnlyList<PlacedBox> Props { get; }

    public int HipsIndex => Skeleton.RootIndex;
}

/// <summary>
/// Builds <see cref="ClipSubject"/>s from a keyframe clip: the SOMA skeleton decoded in a rest
/// reference, and each character's canonical skeleton after <see cref="TransferClip"/>.
/// </summary>
public static class ClipSubjects
{
    /// <summary>
    /// The demo clips store rest-normalised SOMA rotations (<c>docs/validation/motionbricks-demos.md</c>),
    /// which only mean the pose the motion generator wrote if they are decoded in the rest reference
    /// they were authored in: SOMA-X v0.2.0 for the MotionBricks demo clips.
    /// </summary>
    public const SomaRestReference DemoClipRestReference = SomaRestReference.SomaXv020;

    /// <summary>The SOMA clip decoded in <paramref name="restReference"/>: 30 joint positions per frame.</summary>
    public static SomaPose[] SampleSoma(SourceClip clip, SomaRestReference restReference, out Skeleton skeleton)
    {
        skeleton = SomaAdapter.GetSkeleton(restReference);
        var rootRest = skeleton.RestPosition(skeleton.RootIndex);
        var poses = new SomaPose[clip.FrameCount];
        for (var frame = 0; frame < clip.FrameCount; frame++)
        {
            poses[frame] = SomaAdapter.Encode(clip.Sample(frame, skeleton, rootRest), SomaRotationConvention.Absolute, restReference);
        }

        return poses;
    }

    /// <summary>The SOMA clip itself as a subject: joint positions and prop boxes at scale 1.</summary>
    public static ClipSubject ForSoma(SourceClip clip, PropSpec props, SomaRestReference restReference)
    {
        var poses = SampleSoma(clip, restReference, out var skeleton);
        var positions = new Vector3[poses.Length][];
        for (var frame = 0; frame < poses.Length; frame++)
        {
            positions[frame] = skeleton.JointPositions(SomaAdapter.Decode(poses[frame], SomaRotationConvention.Absolute, restReference));
        }

        var rootRest = skeleton.RestPosition(skeleton.RootIndex);
        return new ClipSubject("SOMA", skeleton, positions, clip.Fps, 1f, PropPlacement.Place(props, rootRest.X, rootRest.Z, 1f));
    }

    /// <summary>One character retargeted from the clip onto its own canonical skeleton.</summary>
    public static ClipSubject ForCharacter(string character, Skeleton skeleton, SourceClip clip, PropSpec props, SomaRestReference restReference)
    {
        var poses = SampleSoma(clip, restReference, out _);
        var somaClip = new SomaClip(
            clip.Name,
            clip.Fps,
            poses,
            contactLabelsPerFrame: null,
            phases: null,
            captures: null,
            SomaRotationConvention.Absolute,
            restReference);
        var transfer = TransferClip.Transfer(somaClip, skeleton);
        var positions = new Vector3[transfer.FrameCount][];
        for (var frame = 0; frame < transfer.FrameCount; frame++)
        {
            positions[frame] = skeleton.JointPositions(transfer.Poses[frame]);
        }

        var rootRest = skeleton.RestPosition(skeleton.RootIndex);
        return new ClipSubject(
            character,
            skeleton,
            positions,
            clip.Fps,
            transfer.RootScale,
            PropPlacement.Place(props, rootRest.X, rootRest.Z, transfer.RootScale));
    }
}
