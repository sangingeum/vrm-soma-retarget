using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Mapping;
using VrmSomaRetarget.Retarget;
using VrmSomaRetarget.Vrm;

namespace VrmSomaRetarget.Vrma;

/// <summary>
/// Writes a canonical pose (or a clip of poses) on a VRM skeleton as a VRM Animation 1.0
/// (<c>.vrma</c>) file: a glTF 2.0 binary with no mesh, one node per humanoid bone in the VRM
/// T-pose hierarchy, <c>animations[0]</c> with rotation channels for every humanoid bone and a
/// single translation channel for <c>hips</c>, and the root-level <c>VRMC_vrm_animation</c>
/// extension with <c>specVersion "1.0"</c> and the <c>humanBones</c> node map.
/// </summary>
/// <remarks>
/// Rules honoured, following the VRM Animation 1.0 specification and its
/// <c>how_to_transform_human_pose.md</c> note: the node TRS of the exported hierarchy is the
/// clip's rest pose (the VRM T-pose of the source skeleton, so rest rotations are the target's
/// own <c>L</c>); the animation channel values are node-local rotations (the pose's
/// <c>A</c>, relative to the parent's posed frame), which is what the specification's
/// <c>NormalizedLocalRotation = W L^-1 A W^-1</c> consumes; there are no scale channels; no
/// translation channel exists for any bone other than <c>hips</c>; eye bones (<c>leftEye</c>,
/// <c>rightEye</c>) are neither in <c>humanBones</c> nor animated (gaze is <c>lookAt</c>) and are
/// therefore not part of the exported node hierarchy; the sampling rate defaults to 30 fps.
/// </remarks>
public static class VrmaExporter
{
    /// <summary>The <c>VRMC_vrm_animation</c> spec version written to the file.</summary>
    public const string SpecVersion = "1.0";

    /// <summary>Recommended sampling rate of a VRMA clip, Hz.</summary>
    public const float DefaultSampleRateHz = 30f;

    /// <summary>Value of <c>asset.generator</c>.</summary>
    public const string Generator = "vrm-soma-retarget";

    /// <summary>Exports a single static pose as a one-sample clip.</summary>
    public static byte[] Export(Skeleton vrmSkeleton, Pose pose)
    {
        Guard.NotNull(pose);
        return Export(vrmSkeleton, new[] { pose }, DefaultSampleRateHz);
    }

    /// <summary>
    /// Exports a transferred clip at its own frame rate: each frame is a target pose already
    /// made sign-continuous by <see cref="TransferClip"/>; the exporter re-applies the same sign
    /// continuity to the normalized values it writes.
    /// </summary>
    public static byte[] Export(Skeleton vrmSkeleton, TransferClipResult clip)
    {
        Guard.NotNull(clip);
        return Export(vrmSkeleton, clip.Poses, clip.Fps);
    }

    /// <summary>Exports a clip of poses sampled at <paramref name="sampleRateHz"/>.</summary>
    public static byte[] Export(Skeleton vrmSkeleton, IReadOnlyList<Pose> samples, float sampleRateHz = DefaultSampleRateHz)
    {
        Guard.NotNull(vrmSkeleton);
        Guard.NotNull(samples);
        if (samples.Count == 0)
        {
            throw new ArgumentException("A clip needs at least one sample.", nameof(samples));
        }

        if (!(sampleRateHz > 0f) || !float.IsFinite(sampleRateHz))
        {
            throw new ArgumentOutOfRangeException(nameof(sampleRateHz), sampleRateHz, "The sample rate must be a positive finite number.");
        }

        var count = vrmSkeleton.Count;
        for (var k = 0; k < samples.Count; k++)
        {
            var sample = samples[k];
            if (sample is null)
            {
                throw new ArgumentException($"Sample {k} is null.", nameof(samples));
            }

            if (sample.LocalRotations.Length != count)
            {
                throw new ArgumentException(
                    $"A pose has {sample.LocalRotations.Length} rotations but the skeleton has {count} joints.",
                    nameof(samples));
            }

            for (var i = 0; i < count; i++)
            {
                var q = sample.LocalRotations[i];
                if (!float.IsFinite(q.X) || !float.IsFinite(q.Y) || !float.IsFinite(q.Z) || !float.IsFinite(q.W))
                {
                    throw new ArgumentException(
                        $"Sample {k} has a non-finite rotation for joint {vrmSkeleton.SemanticOf(i)}.", nameof(samples));
                }
            }

            var root = sample.RootTranslation;
            if (!float.IsFinite(root.X) || !float.IsFinite(root.Y) || !float.IsFinite(root.Z))
            {
                throw new ArgumentException($"Sample {k} has a non-finite root translation.", nameof(samples));
            }
        }

        // Normalize and make every joint sign-continuous across frames: q and -q are the same
        // rotation, but consecutive samples must take the shorter arc so per-component players
        // interpolate correctly. The first frame keeps its sign.
        var continuous = QuaternionSignContinuity.Apply(samples);

        // Every exported joint must be a VRM 1.0 humanoid bone; the eye bones are not part of a
        // VRMA humanoid map or animation.
        var nodeOfJoint = new int[count];
        Array.Fill(nodeOfJoint, -1);
        var exported = new List<int>(count);
        for (var i = 0; i < count; i++)
        {
            var semantic = vrmSkeleton.SemanticOf(i);
            if (!HumanoidMapping.IsVrmVocabulary(semantic))
            {
                throw new ArgumentException(
                    $"Joint {semantic} is not a VRM 1.0 humanoid bone and cannot be exported to a .vrma file.",
                    nameof(vrmSkeleton));
            }

            if (semantic is HumanoidJoint.LeftEye or HumanoidJoint.RightEye)
            {
                continue;
            }

            nodeOfJoint[i] = exported.Count;
            exported.Add(i);
        }

        var hips = vrmSkeleton.IndexOf(HumanoidJoint.Hips);
        if (hips < 0 || nodeOfJoint[hips] < 0)
        {
            throw new ArgumentException("The skeleton has no hips joint.", nameof(vrmSkeleton));
        }

        var builder = new GltfBufferBuilder();
        var timeValues = new float[samples.Count];
        for (var k = 0; k < samples.Count; k++)
        {
            timeValues[k] = k / sampleRateHz;
        }

        var timeAccessor = builder.AddAccessor(timeValues, 1, new[] { timeValues[0] }, new[] { timeValues[^1] });

        var rotationAccessors = new int[exported.Count];
        for (var n = 0; n < exported.Count; n++)
        {
            var joint = exported[n];
            var values = new float[samples.Count * 4];
            for (var k = 0; k < samples.Count; k++)
            {
                var q = continuous[k].LocalRotations[joint];
                values[k * 4] = q.X;
                values[k * 4 + 1] = q.Y;
                values[k * 4 + 2] = q.Z;
                values[k * 4 + 3] = q.W;
            }

            rotationAccessors[n] = builder.AddAccessor(values, 4);
        }

        var translationValues = new float[samples.Count * 3];
        for (var k = 0; k < samples.Count; k++)
        {
            translationValues[k * 3] = continuous[k].RootTranslation.X;
            translationValues[k * 3 + 1] = continuous[k].RootTranslation.Y;
            translationValues[k * 3 + 2] = continuous[k].RootTranslation.Z;
        }

        var translationAccessor = builder.AddAccessor(translationValues, 3);

        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = false }))
        {
            writer.WriteStartObject();

            writer.WritePropertyName("asset");
            writer.WriteStartObject();
            writer.WriteString("version", "2.0");
            writer.WriteString("generator", Generator);
            writer.WriteEndObject();

            writer.WritePropertyName("extensionsUsed");
            writer.WriteStartArray();
            writer.WriteStringValue("VRMC_vrm_animation");
            writer.WriteEndArray();

            writer.WriteNumber("scene", 0);
            writer.WritePropertyName("scenes");
            writer.WriteStartArray();
            writer.WriteStartObject();
            writer.WritePropertyName("nodes");
            writer.WriteStartArray();
            writer.WriteNumberValue(nodeOfJoint[hips]);
            writer.WriteEndArray();
            writer.WriteEndObject();
            writer.WriteEndArray();

            // Nodes: one per humanoid bone, in definition order, at the T-pose rest transforms.
            writer.WritePropertyName("nodes");
            writer.WriteStartArray();
            foreach (var joint in exported)
            {
                writer.WriteStartObject();
                writer.WriteString("name", HumanoidMapping.VrmBoneName(vrmSkeleton.SemanticOf(joint)));
                WriteVector(writer, "translation", vrmSkeleton.RestLocalPosition(joint));
                WriteQuaternion(writer, "rotation", vrmSkeleton.RestLocalRotation(joint));

                var children = new List<int>();
                for (var other = 0; other < count; other++)
                {
                    if (nodeOfJoint[other] < 0 || other == joint)
                    {
                        continue;
                    }

                    if (vrmSkeleton.ParentOf(other) == joint)
                    {
                        children.Add(nodeOfJoint[other]);
                    }
                }

                if (children.Count > 0)
                {
                    writer.WritePropertyName("children");
                    writer.WriteStartArray();
                    foreach (var child in children)
                    {
                        writer.WriteNumberValue(child);
                    }

                    writer.WriteEndArray();
                }

                writer.WriteEndObject();
            }

            writer.WriteEndArray();

            // Animation: rotation channels for every humanoid bone and one translation channel for hips.
            writer.WritePropertyName("animations");
            writer.WriteStartArray();
            writer.WriteStartObject();
            writer.WriteString("name", "pose");

            writer.WritePropertyName("channels");
            writer.WriteStartArray();
            for (var n = 0; n < exported.Count; n++)
            {
                writer.WriteStartObject();
                writer.WriteNumber("sampler", n);
                writer.WritePropertyName("target");
                writer.WriteStartObject();
                writer.WriteNumber("node", n);
                writer.WriteString("path", "rotation");
                writer.WriteEndObject();
                writer.WriteEndObject();
            }

            writer.WriteStartObject();
            writer.WriteNumber("sampler", exported.Count);
            writer.WritePropertyName("target");
            writer.WriteStartObject();
            writer.WriteNumber("node", nodeOfJoint[hips]);
            writer.WriteString("path", "translation");
            writer.WriteEndObject();
            writer.WriteEndObject();
            writer.WriteEndArray();

            writer.WritePropertyName("samplers");
            writer.WriteStartArray();
            for (var n = 0; n < exported.Count; n++)
            {
                writer.WriteStartObject();
                writer.WriteNumber("input", timeAccessor);
                writer.WriteNumber("output", rotationAccessors[n]);
                writer.WriteString("interpolation", "LINEAR");
                writer.WriteEndObject();
            }

            writer.WriteStartObject();
            writer.WriteNumber("input", timeAccessor);
            writer.WriteNumber("output", translationAccessor);
            writer.WriteString("interpolation", "LINEAR");
            writer.WriteEndObject();
            writer.WriteEndArray();

            writer.WriteEndObject();
            writer.WriteEndArray();

            builder.WriteJson(writer);

            writer.WritePropertyName("extensions");
            writer.WriteStartObject();
            writer.WritePropertyName("VRMC_vrm_animation");
            writer.WriteStartObject();
            writer.WriteString("specVersion", SpecVersion);
            writer.WritePropertyName("humanoid");
            writer.WriteStartObject();
            writer.WritePropertyName("humanBones");
            writer.WriteStartObject();
            foreach (var joint in exported)
            {
                writer.WritePropertyName(HumanoidMapping.VrmBoneName(vrmSkeleton.SemanticOf(joint)));
                writer.WriteStartObject();
                writer.WriteNumber("node", nodeOfJoint[joint]);
                writer.WriteEndObject();
            }

            writer.WriteEndObject();
            writer.WriteEndObject();
            writer.WriteEndObject();
            writer.WriteEndObject();

            writer.WriteEndObject();
        }

        return GlbFile.Write(stream.ToArray(), builder.ToArray());
    }

    /// <summary>Exports a single pose and writes it to <paramref name="path"/>.</summary>
    public static void WriteFile(string path, Skeleton vrmSkeleton, Pose pose)
    {
        Guard.NotNullOrEmpty(path);
        File.WriteAllBytes(path, Export(vrmSkeleton, pose));
    }

    /// <summary>Exports a transferred clip and writes it to <paramref name="path"/>.</summary>
    public static void WriteFile(string path, Skeleton vrmSkeleton, TransferClipResult clip)
    {
        Guard.NotNullOrEmpty(path);
        Guard.NotNull(clip);
        File.WriteAllBytes(path, Export(vrmSkeleton, clip));
    }

    private static void WriteVector(Utf8JsonWriter writer, string property, Vector3 v)
    {
        writer.WritePropertyName(property);
        writer.WriteStartArray();
        writer.WriteNumberValue(v.X);
        writer.WriteNumberValue(v.Y);
        writer.WriteNumberValue(v.Z);
        writer.WriteEndArray();
    }

    private static void WriteQuaternion(Utf8JsonWriter writer, string property, Quaternion q)
    {
        writer.WritePropertyName(property);
        writer.WriteStartArray();
        writer.WriteNumberValue(q.X);
        writer.WriteNumberValue(q.Y);
        writer.WriteNumberValue(q.Z);
        writer.WriteNumberValue(q.W);
        writer.WriteEndArray();
    }

    /// <summary>Accumulates float accessors into one BIN buffer with one bufferView per accessor.</summary>
    private sealed class GltfBufferBuilder
    {
        private readonly MemoryStream _bin = new();
        private readonly List<(int Offset, int Length)> _views = new();
        private readonly List<(int View, int Components, int Count, float[]? Min, float[]? Max)> _accessors = new();

        public int AddAccessor(float[] values, int components, float[]? min = null, float[]? max = null)
        {
            var offset = (int)_bin.Position;
            var length = values.Length * 4;
            var bytes = new byte[length];
            for (var i = 0; i < values.Length; i++)
            {
                BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(i * 4), BitConverter.SingleToInt32Bits(values[i]));
            }

            _bin.Write(bytes, 0, bytes.Length);
            _views.Add((offset, length));
            _accessors.Add((_views.Count - 1, components, values.Length / components, min, max));
            return _accessors.Count - 1;
        }

        public byte[] ToArray() => _bin.ToArray();

        public void WriteJson(Utf8JsonWriter writer)
        {
            writer.WritePropertyName("accessors");
            writer.WriteStartArray();
            foreach (var accessor in _accessors)
            {
                writer.WriteStartObject();
                writer.WriteNumber("bufferView", accessor.View);
                writer.WriteNumber("componentType", 5126);
                writer.WriteNumber("count", accessor.Count);
                writer.WriteString("type", accessor.Components switch
                {
                    1 => "SCALAR",
                    3 => "VEC3",
                    4 => "VEC4",
                    _ => throw new InvalidOperationException($"Unsupported accessor width {accessor.Components}."),
                });
                if (accessor.Min is not null)
                {
                    writer.WritePropertyName("min");
                    writer.WriteStartArray();
                    foreach (var value in accessor.Min)
                    {
                        writer.WriteNumberValue(value);
                    }

                    writer.WriteEndArray();
                }

                if (accessor.Max is not null)
                {
                    writer.WritePropertyName("max");
                    writer.WriteStartArray();
                    foreach (var value in accessor.Max)
                    {
                        writer.WriteNumberValue(value);
                    }

                    writer.WriteEndArray();
                }

                writer.WriteEndObject();
            }

            writer.WriteEndArray();

            writer.WritePropertyName("bufferViews");
            writer.WriteStartArray();
            foreach (var view in _views)
            {
                writer.WriteStartObject();
                writer.WriteNumber("buffer", 0);
                writer.WriteNumber("byteOffset", view.Offset);
                writer.WriteNumber("byteLength", view.Length);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();

            writer.WritePropertyName("buffers");
            writer.WriteStartArray();
            writer.WriteStartObject();
            writer.WriteNumber("byteLength", (int)_bin.Length);
            writer.WriteEndObject();
            writer.WriteEndArray();
        }
    }
}
