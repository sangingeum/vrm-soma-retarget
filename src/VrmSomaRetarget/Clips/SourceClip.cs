using System.Numerics;
using System.Text.Json;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Mapping;
using VrmSomaRetarget.Soma;

namespace VrmSomaRetarget.Clips;

/// <summary>One keyframe of the source clip: a full rest-normalised rotation set plus a root offset.</summary>
public sealed record ClipKeyframe(int Frame, IReadOnlyDictionary<HumanoidJoint, Quaternion> Rotations, Vector3 RootOffset);

/// <summary>A named frame range of the clip and the contact joints the source intends to keep planted in it.</summary>
public sealed record ClipPhase(string Name, int FirstFrame, int LastFrame, IReadOnlyList<string> Planted);

/// <summary>A frame to render and inspect.</summary>
public sealed record ClipCapture(string Name, int Frame);

/// <summary>
/// The synthetic source clip, read from a JSON description: keyframes of rest-normalised rotations on
/// SOMA joints plus a root offset, linearly interpolated in time (slerp for rotations).
/// </summary>
public sealed class SourceClip
{
    private SourceClip(
        string name,
        float fps,
        int frameCount,
        IReadOnlyList<ClipKeyframe> keyframes,
        IReadOnlyList<ClipPhase> phases,
        IReadOnlyList<ClipCapture> captures)
    {
        Name = name;
        Fps = fps;
        FrameCount = frameCount;
        Keyframes = keyframes;
        Phases = phases;
        Captures = captures;
    }

    public string Name { get; }
    public float Fps { get; }
    public int FrameCount { get; }
    public double DurationSeconds => (FrameCount - 1) / (double)Fps;
    public IReadOnlyList<ClipKeyframe> Keyframes { get; }
    public IReadOnlyList<ClipPhase> Phases { get; }
    public IReadOnlyList<ClipCapture> Captures { get; }
    public static SourceClip Load(string path)
    {
        using var document = JsonDocument.Parse(File.ReadAllBytes(path));
        var root = document.RootElement;
        var name = root.GetProperty("name").GetString() ?? "clip";
        var fps = root.GetProperty("fps").GetSingle();
        if (!(fps > 0f) || !float.IsFinite(fps))
        {
            throw new InvalidDataException($"clip '{name}' must have a finite positive fps (got {fps})");
        }

        var frameCount = root.GetProperty("frameCount").GetInt32();
        if (frameCount < 2 || frameCount > Bvh.BvhReader.MaxFrameCount)
        {
            throw new InvalidDataException($"clip '{name}' frameCount must be in [2, {Bvh.BvhReader.MaxFrameCount}] (got {frameCount})");
        }

        var keyframes = new List<ClipKeyframe>();
        foreach (var element in root.GetProperty("keyframes").EnumerateArray())
        {
            var frame = element.GetProperty("frame").GetInt32();
            var offset = element.GetProperty("rootOffset");
            if (offset.ValueKind != JsonValueKind.Array || offset.GetArrayLength() < 3)
            {
                throw new InvalidDataException($"clip '{name}' keyframe {frame} rootOffset must have 3 elements");
            }

            var rootOffset = new Vector3(offset[0].GetSingle(), offset[1].GetSingle(), offset[2].GetSingle());
            if (!float.IsFinite(rootOffset.X) || !float.IsFinite(rootOffset.Y) || !float.IsFinite(rootOffset.Z))
            {
                throw new InvalidDataException($"clip '{name}' keyframe {frame} rootOffset must be finite");
            }

            var rotations = new Dictionary<HumanoidJoint, Quaternion>();
            foreach (var joint in element.GetProperty("rotations").EnumerateObject())
            {
                var semantic = ParseSomaJoint(joint.Name);
                var axisElement = joint.Value.GetProperty("axis");
                if (axisElement.ValueKind != JsonValueKind.Array || axisElement.GetArrayLength() < 3)
                {
                    throw new InvalidDataException($"clip '{name}' keyframe {frame} joint '{joint.Name}' axis must have 3 elements");
                }

                var rawAxis = new Vector3(axisElement[0].GetSingle(), axisElement[1].GetSingle(), axisElement[2].GetSingle());
                var degrees = joint.Value.GetProperty("degrees").GetSingle();
                if (!float.IsFinite(rawAxis.X) || !float.IsFinite(rawAxis.Y) || !float.IsFinite(rawAxis.Z) || !float.IsFinite(degrees))
                {
                    throw new InvalidDataException($"clip '{name}' keyframe {frame} joint '{joint.Name}' rotation must be finite");
                }

                if (rawAxis.LengthSquared() <= 1e-12f)
                {
                    if (MathF.Abs(degrees) > 1e-12f)
                    {
                        throw new InvalidDataException($"clip '{name}' keyframe {frame} joint '{joint.Name}' has a zero rotation axis with non-zero angle ({degrees} deg)");
                    }

                    rotations[semantic] = Quaternion.Identity;
                }
                else
                {
                    var axis = Vector3.Normalize(rawAxis);
                    var radians = degrees * (MathF.PI / 180f);
                    rotations[semantic] = Quaternion.CreateFromAxisAngle(axis, radians);
                }
            }

            keyframes.Add(new ClipKeyframe(frame, rotations, rootOffset));
        }

        keyframes.Sort((a, b) => a.Frame.CompareTo(b.Frame));
        if (keyframes.Count < 2 || keyframes[0].Frame != 0 || keyframes[^1].Frame != frameCount - 1)
        {
            throw new InvalidDataException("the clip needs at least two keyframes, starting at frame 0 and ending at the last frame");
        }

        var phases = new List<ClipPhase>();
        foreach (var element in root.GetProperty("phases").EnumerateArray())
        {
            var planted = element.GetProperty("planted").EnumerateArray().Select(p => p.GetString() ?? string.Empty).ToList();
            phases.Add(new ClipPhase(
                element.GetProperty("name").GetString() ?? "phase",
                element.GetProperty("firstFrame").GetInt32(),
                element.GetProperty("lastFrame").GetInt32(),
                planted));
        }

        var captures = new List<ClipCapture>();
        foreach (var element in root.GetProperty("captures").EnumerateArray())
        {
            captures.Add(new ClipCapture(
                element.GetProperty("name").GetString() ?? "capture",
                element.GetProperty("frame").GetInt32()));
        }

        return new SourceClip(name, fps, frameCount, keyframes, phases, captures);
    }

    /// <summary>The SOMA-space pose of <paramref name="frame"/>: interpolated rotations plus the root offset.</summary>
    public Pose Sample(int frame, Skeleton soma, Vector3 somaRootRest)
    {
        var (before, after, t) = SurroundingKeyframes(frame);
        var rotations = new Dictionary<HumanoidJoint, Quaternion>(SomaJointCount);
        foreach (var semantic in HumanoidMapping.SomaJointSemantics)
        {
            var hasBefore = before.Rotations.TryGetValue(semantic, out var q0);
            var hasAfter = after.Rotations.TryGetValue(semantic, out var q1);
            if (!hasBefore && !hasAfter)
            {
                continue;
            }

            rotations[semantic] = Quaternion.Slerp(
                hasBefore ? q0 : Quaternion.Identity,
                hasAfter ? q1 : Quaternion.Identity,
                t);
        }

        var rootOffset = Vector3.Lerp(before.RootOffset, after.RootOffset, t);
        return soma.PoseFromNormalizedRotations(rotations, somaRootRest + rootOffset);
    }

    /// <summary>
    /// Builds the library clip for this source clip: every frame is sampled onto the SOMA
    /// skeleton and encoded as a <see cref="SomaPose"/>; the phases and captures become the
    /// clip's <see cref="SomaClipPhase"/> and <see cref="SomaClipCapture"/> lists, and the
    /// phases' planted joints become per-frame contact labels.
    /// </summary>
    public SomaClip ToSomaClip()
    {
        var soma = SomaAdapter.Skeleton;
        var somaRootRest = soma.RestPosition(soma.RootIndex);
        var frames = new SomaPose[FrameCount];
        for (var frame = 0; frame < FrameCount; frame++)
        {
            frames[frame] = SomaAdapter.Encode(Sample(frame, soma, somaRootRest));
        }

        var phases = new SomaClipPhase[Phases.Count];
        var labels = new IReadOnlyCollection<HumanoidJoint>?[FrameCount];
        var hasLabels = false;
        for (var i = 0; i < Phases.Count; i++)
        {
            var phase = Phases[i];
            var planted = new HashSet<HumanoidJoint>();
            foreach (var name in phase.Planted)
            {
                if (!TryParseJointName(name, out var joint))
                {
                    throw new InvalidDataException($"clip '{Name}' names an unknown planted joint '{name}'");
                }

                planted.Add(joint);
            }

            phases[i] = new SomaClipPhase(phase.Name, phase.FirstFrame, phase.LastFrame, planted.ToArray());
            if (planted.Count > 0)
            {
                hasLabels = true;
                for (var frame = Math.Max(0, phase.FirstFrame); frame <= Math.Min(FrameCount - 1, phase.LastFrame); frame++)
                {
                    labels[frame] = planted;
                }
            }
        }

        var captures = Captures.Select(capture => new SomaClipCapture(capture.Name, capture.Frame)).ToArray();
        return new SomaClip(Name, Fps, frames, hasLabels ? labels : null, phases, captures);
    }

    private static bool TryParseJointName(string name, out HumanoidJoint joint)
    {
        if (HumanoidMapping.TryParseVrmBoneName(name, out joint))
        {
            return true;
        }

        for (var i = 0; i < HumanoidMapping.SomaJointNames.Count; i++)
        {
            if (HumanoidMapping.SomaJointNames[i] == name)
            {
                joint = HumanoidMapping.SomaJointSemantics[i];
                return true;
            }
        }

        joint = default;
        return false;
    }

    private const int SomaJointCount = 30;

    private (ClipKeyframe Before, ClipKeyframe After, float T) SurroundingKeyframes(int frame)
    {
        for (var i = 0; i < Keyframes.Count - 1; i++)
        {
            var a = Keyframes[i];
            var b = Keyframes[i + 1];
            if (frame >= a.Frame && frame <= b.Frame)
            {
                var span = b.Frame - a.Frame;
                var t = span == 0 ? 0f : (frame - a.Frame) / (float)span;
                return (a, b, t);
            }
        }

        throw new ArgumentOutOfRangeException(nameof(frame), frame, "frame outside the clip");
    }

    private static HumanoidJoint ParseSomaJoint(string name)
    {
        for (var i = 0; i < HumanoidMapping.SomaJointNames.Count; i++)
        {
            if (HumanoidMapping.SomaJointNames[i] == name)
            {
                return HumanoidMapping.SomaJointSemantics[i];
            }
        }

        throw new InvalidDataException($"'{name}' is not a SOMA joint name");
    }
}
