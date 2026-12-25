using System.Numerics;
using System.Text.Json;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Mapping;
using VrmSomaRetarget.Soma;
using VrmSomaRetarget.Vrm;

namespace VisualClipGenerator;

/// <summary>
/// Writes the expected data of one character: the world-space position and local rotation of every
/// humanoid joint on every frame, as the library computes them on the target's canonical skeleton.
/// The Unity harness loads this file, applies the matching <c>.vrma</c> and compares the loaded
/// bone transforms against it. Arrays are flat (<c>x, y, z, x, y, z, ...</c>) so that Unity's
/// <c>JsonUtility</c> can read the file without nested arrays.
/// </summary>
public static class ExpectedClip
{
    public static void Write(
        string path,
        string character,
        string vrmRelativePath,
        VrmModel model,
        Skeleton skeleton,
        SomaClip clip,
        IReadOnlyList<Pose> poses,
        IReadOnlyList<Vector3[]> positions,
        float rootScale)
    {
        var jointCount = skeleton.Count;
        using var stream = File.Create(path);
        using var writer = new Utf8JsonWriter(stream);
        writer.WriteStartObject();
        writer.WriteString("kind", "unity-visual-check-expected");
        writer.WriteString("clipName", clip.Name);
        writer.WriteNumber("fps", clip.Fps);
        writer.WriteNumber("frameCount", clip.FrameCount);
        writer.WriteString("character", character);
        writer.WriteString("vrm", vrmRelativePath);
        writer.WriteString("vrmVersion", model.Version == VrmVersion.Vrm0 ? "0.x" : "1.0");
        writer.WriteNumber("heightM", model.Height);
        writer.WriteNumber("hipHeightM", skeleton.HipHeight);
        writer.WriteNumber("rootScale", rootScale);
        writer.WriteString("modelSpace", "glTF right-handed, +Y up, +Z forward, metres; Unity world position = (-x, y, z)");
        writer.WriteNumber("jointCount", jointCount);

        writer.WriteStartArray("joints");
        for (var i = 0; i < jointCount; i++)
        {
            writer.WriteStringValue(HumanoidMapping.VrmBoneName(skeleton.SemanticOf(i)));
        }

        writer.WriteEndArray();

        writer.WriteStartArray("parents");
        for (var i = 0; i < jointCount; i++)
        {
            writer.WriteNumberValue(skeleton.ParentOf(i));
        }

        writer.WriteEndArray();

        writer.WriteStartArray("restP");
        for (var i = 0; i < jointCount; i++)
        {
            var rest = skeleton.RestPosition(i);
            writer.WriteNumberValue(rest.X);
            writer.WriteNumberValue(rest.Y);
            writer.WriteNumberValue(rest.Z);
        }

        writer.WriteEndArray();

        writer.WriteStartArray("captures");
        foreach (var capture in clip.Captures)
        {
            writer.WriteStartObject();
            writer.WriteString("name", capture.Name);
            writer.WriteNumber("frame", capture.Frame);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();

        writer.WriteStartArray("phases");
        foreach (var phase in clip.Phases)
        {
            writer.WriteStartObject();
            writer.WriteString("name", phase.Name);
            writer.WriteNumber("firstFrame", phase.FirstFrame);
            writer.WriteNumber("lastFrame", phase.LastFrame);
            writer.WriteStartArray("planted");
            foreach (var joint in phase.Planted)
            {
                writer.WriteStringValue(HumanoidMapping.VrmBoneName(joint));
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        writer.WriteEndArray();

        writer.WriteStartArray("frames");
        for (var frame = 0; frame < clip.FrameCount; frame++)
        {
            var pose = poses[frame];
            var positionsOfFrame = positions[frame];
            writer.WriteStartObject();
            writer.WriteNumber("frame", frame);
            writer.WriteStartArray("root");
            writer.WriteNumberValue(pose.RootTranslation.X);
            writer.WriteNumberValue(pose.RootTranslation.Y);
            writer.WriteNumberValue(pose.RootTranslation.Z);
            writer.WriteEndArray();

            writer.WriteStartArray("p");
            for (var i = 0; i < jointCount; i++)
            {
                writer.WriteNumberValue(positionsOfFrame[i].X);
                writer.WriteNumberValue(positionsOfFrame[i].Y);
                writer.WriteNumberValue(positionsOfFrame[i].Z);
            }

            writer.WriteEndArray();

            writer.WriteStartArray("r");
            for (var i = 0; i < jointCount; i++)
            {
                var q = Quaternion.Normalize(pose.LocalRotations[i]);
                writer.WriteNumberValue(q.X);
                writer.WriteNumberValue(q.Y);
                writer.WriteNumberValue(q.Z);
                writer.WriteNumberValue(q.W);
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }
}
