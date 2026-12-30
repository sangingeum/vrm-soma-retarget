using VrmSomaRetarget.Canonical;

namespace VrmSomaRetarget.Soma;

/// <summary>
/// A SOMA 77-joint animation clip: an ordered list of <see cref="Soma77Pose"/> frames at a frame
/// rate, together with optional 4-joint canonical contact labels, 6-column SOMA-77 foot contacts
/// (<c>[LeftFoot, LeftToeBase, LeftToeEnd, RightFoot, RightToeBase, RightToeEnd]</c>), named
/// phases and captures.
/// </summary>
public sealed class Soma77Clip
{
    /// <summary>Number of foot-contact columns in the 77-joint export layout.</summary>
    public const int FootContactColumns = 6;

    public Soma77Clip(
        string? name,
        float fps,
        IReadOnlyList<Soma77Pose> frames,
        IReadOnlyList<IReadOnlyCollection<HumanoidJoint>?>? contactLabelsPerFrame = null,
        IReadOnlyList<bool[]?>? footContacts6PerFrame = null,
        IReadOnlyList<SomaClipPhase>? phases = null,
        IReadOnlyList<SomaClipCapture>? captures = null,
        SomaRestReference restReference = SomaAdapter.DefaultRestReference,
        SomaClip? sourceClip = null)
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

        if (footContacts6PerFrame is not null)
        {
            if (footContacts6PerFrame.Count != frames.Count)
            {
                throw new ArgumentException(
                    $"footContacts6PerFrame has {footContacts6PerFrame.Count} entries but there are {frames.Count} frames.",
                    nameof(footContacts6PerFrame));
            }

            for (var i = 0; i < footContacts6PerFrame.Count; i++)
            {
                var row = footContacts6PerFrame[i];
                if (row is not null && row.Length != FootContactColumns)
                {
                    throw new ArgumentException(
                        $"footContacts6PerFrame[{i}] has {row.Length} entries; expected {FootContactColumns}.",
                        nameof(footContacts6PerFrame));
                }
            }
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

        if (restReference != SomaRestReference.ProducerTpose && restReference != SomaRestReference.SomaXv020)
        {
            throw new ArgumentOutOfRangeException(nameof(restReference), restReference, "Unknown SOMA rest reference.");
        }

        Name = name;
        Fps = fps;
        Frames = frames;
        ContactLabelsPerFrame = contactLabelsPerFrame;
        FootContacts6PerFrame = footContacts6PerFrame;
        Phases = phases ?? Array.Empty<SomaClipPhase>();
        Captures = captures ?? Array.Empty<SomaClipCapture>();
        RestReference = restReference;
        SourceClip = sourceClip;
    }

    /// <summary>Optional display name of the clip.</summary>
    public string? Name { get; }

    /// <summary>Frame rate of the clip, Hz.</summary>
    public float Fps { get; }

    /// <summary>The 77-joint frames in playback order.</summary>
    public IReadOnlyList<Soma77Pose> Frames { get; }

    /// <summary>Number of frames in the clip.</summary>
    public int FrameCount => Frames.Count;

    /// <summary>Duration of the clip at <see cref="Fps"/>: <c>(frames - 1) / fps</c>.</summary>
    public double DurationSeconds => FrameCount <= 1 ? 0.0 : (FrameCount - 1) / (double)Fps;

    /// <summary>Optional 4-joint canonical contact labels aligned with <see cref="Frames"/>.</summary>
    public IReadOnlyList<IReadOnlyCollection<HumanoidJoint>?>? ContactLabelsPerFrame { get; }

    /// <summary>
    /// Optional 6-column SOMA-77 foot contacts aligned with <see cref="Frames"/>:
    /// <c>[LeftFoot, LeftToeBase, LeftToeEnd, RightFoot, RightToeBase, RightToeEnd]</c>.
    /// </summary>
    public IReadOnlyList<bool[]?>? FootContacts6PerFrame { get; }

    /// <summary>Named phases of the clip and the contact joints each phase keeps planted.</summary>
    public IReadOnlyList<SomaClipPhase> Phases { get; }

    /// <summary>Named frames captured for inspection or rendering.</summary>
    public IReadOnlyList<SomaClipCapture> Captures { get; }

    /// <summary>The SOMA rest reference associated with the source clip.</summary>
    public SomaRestReference RestReference { get; }

    /// <summary>The originating 30-joint clip when expanded from one, or null.</summary>
    public SomaClip? SourceClip { get; }

    /// <summary>
    /// Returns the 30-joint <see cref="SomaClip"/> view of this clip: <see cref="SourceClip"/>
    /// when present, otherwise collapsed frame by frame with <see cref="Soma77Adapter.CollapseToSoma30"/>.
    /// </summary>
    public SomaClip ToSoma30Clip()
    {
        if (SourceClip is not null)
        {
            return SourceClip;
        }

        var frames30 = new SomaPose[Frames.Count];
        for (var i = 0; i < Frames.Count; i++)
        {
            frames30[i] = Soma77Adapter.CollapseToSoma30(Frames[i], SomaRotationConvention.TposeRelative, RestReference);
        }

        return new SomaClip(
            Name,
            Fps,
            frames30,
            ContactLabelsPerFrame,
            Phases,
            Captures,
            SomaRotationConvention.TposeRelative,
            RestReference);
    }

    /// <summary>Returns a deep copy of the clip.</summary>
    public Soma77Clip Clone()
    {
        var frames = new Soma77Pose[Frames.Count];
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

        IReadOnlyList<bool[]?>? contacts6 = null;
        if (FootContacts6PerFrame is not null)
        {
            var copy = new bool[]?[FootContacts6PerFrame.Count];
            for (var i = 0; i < copy.Length; i++)
            {
                copy[i] = FootContacts6PerFrame[i]?.ToArray();
            }

            contacts6 = copy;
        }

        var phases = new SomaClipPhase[Phases.Count];
        for (var i = 0; i < phases.Length; i++)
        {
            phases[i] = Phases[i] with { Planted = Phases[i].Planted.ToArray() };
        }

        return new Soma77Clip(
            Name,
            Fps,
            frames,
            labels,
            contacts6,
            phases,
            Captures.ToArray(),
            RestReference,
            SourceClip?.Clone());
    }
}
