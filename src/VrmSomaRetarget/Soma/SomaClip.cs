using System.Numerics;
using VrmSomaRetarget.Canonical;

namespace VrmSomaRetarget.Soma;

/// <summary>A named frame range of a SOMA clip and the contact joints its source marks as planted in it.</summary>
public sealed record SomaClipPhase(string Name, int FirstFrame, int LastFrame, IReadOnlyList<HumanoidJoint> Planted);

/// <summary>A named frame of a SOMA clip captured for inspection or rendering.</summary>
public sealed record SomaClipCapture(string Name, int Frame);

/// <summary>
/// A first-class SOMA clip: an ordered list of SOMA poses, the frame rate, the rotation
/// convention and rest reference its frames are interpreted with, and the optional source
/// contact labels, named phases and captures.
/// </summary>
/// <remarks>
/// <see cref="Frames"/> are SOMA poses (<see cref="SomaPose"/>: 30 model-space joint positions
/// and 30 model-space global rotations). <see cref="ContactLabelsPerFrame"/> is aligned with
/// <see cref="Frames"/>; a null entry means the source gave no explicit label for that frame,
/// and the whole property is null when the source carries no labels at all.
/// </remarks>
public sealed class SomaClip
{
    public SomaClip(
        string? name,
        float fps,
        IReadOnlyList<SomaPose> frames,
        IReadOnlyList<IReadOnlyCollection<HumanoidJoint>?>? contactLabelsPerFrame = null,
        IReadOnlyList<SomaClipPhase>? phases = null,
        IReadOnlyList<SomaClipCapture>? captures = null,
        SomaRotationConvention rotationConvention = SomaAdapter.DefaultRotationConvention,
        SomaRestReference restReference = SomaAdapter.DefaultRestReference)
    {
        Guard.NotNull(frames);
        if (frames.Count == 0)
        {
            throw new ArgumentException("A clip needs at least one frame.", nameof(frames));
        }

        if (!(fps > 0f) || !float.IsFinite(fps))
        {
            throw new ArgumentOutOfRangeException(nameof(fps), fps, "The frame rate must be a positive finite number.");
        }

        for (var i = 0; i < frames.Count; i++)
        {
            if (frames[i] is null)
            {
                throw new ArgumentException($"Frame {i} is null.", nameof(frames));
            }
        }

        if (contactLabelsPerFrame is not null && contactLabelsPerFrame.Count != frames.Count)
        {
            throw new ArgumentException(
                $"contactLabelsPerFrame has {contactLabelsPerFrame.Count} entries but there are {frames.Count} frames.",
                nameof(contactLabelsPerFrame));
        }

        if (phases is not null)
        {
            for (var i = 0; i < phases.Count; i++)
            {
                var phase = phases[i];
                if (phase is null)
                {
                    throw new ArgumentException($"Phase {i} is null.", nameof(phases));
                }

                if (phase.FirstFrame < 0 || phase.LastFrame < phase.FirstFrame || phase.LastFrame >= frames.Count)
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(phases),
                        $"Phase {i} spans frames {phase.FirstFrame}..{phase.LastFrame}, outside the clip's {frames.Count} frames.");
                }
            }
        }

        if (captures is not null)
        {
            for (var i = 0; i < captures.Count; i++)
            {
                var capture = captures[i];
                if (capture is null)
                {
                    throw new ArgumentException($"Capture {i} is null.", nameof(captures));
                }

                if (capture.Frame < 0 || capture.Frame >= frames.Count)
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(captures),
                        $"Capture {i} is on frame {capture.Frame}, outside the clip's {frames.Count} frames.");
                }
            }
        }

        if (rotationConvention != SomaRotationConvention.Absolute && rotationConvention != SomaRotationConvention.TposeRelative)
        {
            throw new ArgumentOutOfRangeException(nameof(rotationConvention), rotationConvention, "Unknown SOMA rotation convention.");
        }

        if (restReference != SomaRestReference.ProducerTpose && restReference != SomaRestReference.SomaXv020)
        {
            throw new ArgumentOutOfRangeException(nameof(restReference), restReference, "Unknown SOMA rest reference.");
        }

        Name = name;
        Fps = fps;
        Frames = frames;
        ContactLabelsPerFrame = contactLabelsPerFrame;
        Phases = phases ?? Array.Empty<SomaClipPhase>();
        Captures = captures ?? Array.Empty<SomaClipCapture>();
        RotationConvention = rotationConvention;
        RestReference = restReference;
    }

    /// <summary>Optional display name of the clip.</summary>
    public string? Name { get; }

    /// <summary>Frame rate of the clip, Hz.</summary>
    public float Fps { get; }

    /// <summary>The frames of the clip, in playback order.</summary>
    public IReadOnlyList<SomaPose> Frames { get; }

    /// <summary>Number of frames in the clip.</summary>
    public int FrameCount => Frames.Count;

    /// <summary>Duration of the clip at <see cref="Fps"/>: <c>(frames - 1) / fps</c>.</summary>
    public double DurationSeconds => FrameCount <= 1 ? 0.0 : (FrameCount - 1) / (double)Fps;

    /// <summary>
    /// Optional source contact labels aligned with <see cref="Frames"/>: per frame, the joints the
    /// source marks as planted, or null when the frame carries no label. The property is null when
    /// the source has no contact labels at all.
    /// </summary>
    public IReadOnlyList<IReadOnlyCollection<HumanoidJoint>?>? ContactLabelsPerFrame { get; }

    /// <summary>Named phases of the clip and the contact joints each phase keeps planted.</summary>
    public IReadOnlyList<SomaClipPhase> Phases { get; }

    /// <summary>Named frames captured for inspection or rendering.</summary>
    public IReadOnlyList<SomaClipCapture> Captures { get; }

    /// <summary>The convention <see cref="Frames"/>' global rotations are interpreted with.</summary>
    public SomaRotationConvention RotationConvention { get; }

    /// <summary>The SOMA rest reference <see cref="Frames"/> are expressed against.</summary>
    public SomaRestReference RestReference { get; }

    /// <summary>Returns a deep copy of the clip.</summary>
    public SomaClip Clone()
    {
        var frames = new SomaPose[Frames.Count];
        for (var i = 0; i < frames.Length; i++)
        {
            frames[i] = Frames[i].Clone();
        }

        IReadOnlyList<IReadOnlyCollection<HumanoidJoint>?>? labels = null;
        if (ContactLabelsPerFrame is not null)
        {
            var copy = new IReadOnlyCollection<HumanoidJoint>?[ContactLabelsPerFrame.Count];
            for (var i = 0; i < copy.Length; i++)
            {
                copy[i] = ContactLabelsPerFrame[i]?.ToArray();
            }

            labels = copy;
        }

        var phases = new SomaClipPhase[Phases.Count];
        for (var i = 0; i < phases.Length; i++)
        {
            phases[i] = Phases[i] with { Planted = Phases[i].Planted.ToArray() };
        }

        return new SomaClip(
            Name,
            Fps,
            frames,
            labels,
            phases,
            Captures.ToArray(),
            RotationConvention,
            RestReference);
    }
}
