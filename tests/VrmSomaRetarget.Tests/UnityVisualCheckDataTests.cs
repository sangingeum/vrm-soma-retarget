using System.Text.Json;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Mapping;
using VrmSomaRetarget.Vrm;

namespace VrmSomaRetarget.Tests;

/// <summary>
/// The committed data of the Unity visual check (<c>tools/unity-visual-check/Assets/VisualCheckData</c>):
/// for each character the exported <c>.vrma</c> and the expected per-frame joint positions and
/// local rotations must agree with the fixture's canonical skeleton and with each other. This
/// guards the committed artefacts against drifting from the library when the adapter, the mapping
/// or the exporter changes; the Unity harness itself (<c>tools/unity-visual-check</c>) is what
/// compares the engine's transforms against this data.
/// </summary>
public class UnityVisualCheckDataTests
{
    private const double PositionToleranceMetres = 1e-4;
    private const double AngleToleranceDegrees = 0.01;
    private const double RestToleranceMetres = 1e-5;

    public static IEnumerable<object[]> Characters()
    {
        yield return new object[] { "Seed-san" };
        yield return new object[] { "humanis-default" };
        yield return new object[] { "Sakurada_Fumiriya" };
    }

    [Theory]
    [MemberData(nameof(Characters))]
    public void UnityCheckData_ExportedClipAndExpectedPositions_AgreeWithTheFixtureSkeleton(string character)
    {
        var directory = Path.Combine(AppContext.BaseDirectory, "visual-check");
        var expectedPath = Path.Combine(directory, character + ".expected.json");
        var vrmaPath = Path.Combine(directory, character + ".vrma");
        Assert.True(File.Exists(expectedPath), $"missing {expectedPath}");
        Assert.True(File.Exists(vrmaPath), $"missing {vrmaPath}");

        using var document = JsonDocument.Parse(File.ReadAllBytes(expectedPath));
        var root = document.RootElement;
        var model = VrmAdapter.ReadFile(TestPaths.Fixture(character + ".vrm"));
        var skeleton = model.Skeleton;
        Assert.NotNull(skeleton);
        var clip = VrmaReader.ReadFile(vrmaPath);
        Assert.True(clip.IsValid);
        Assert.NotNull(clip.Skeleton);

        Assert.Equal("unity-visual-check-expected", root.GetProperty("kind").GetString());
        Assert.Equal(character, root.GetProperty("character").GetString());
        Assert.Equal(skeleton!.Count, root.GetProperty("jointCount").GetInt32());
        Assert.Equal(30f, root.GetProperty("fps").GetSingle());

        // The joint list and hierarchy are the fixture's canonical skeleton.
        var joints = root.GetProperty("joints");
        var parents = root.GetProperty("parents");
        Assert.Equal(skeleton.Count, joints.GetArrayLength());
        Assert.Equal(skeleton.Count, parents.GetArrayLength());
        for (var i = 0; i < skeleton.Count; i++)
        {
            Assert.Equal(HumanoidMapping.VrmBoneName(skeleton.SemanticOf(i)), joints[i].GetString());
            Assert.Equal(skeleton.ParentOf(i), parents[i].GetInt32());
        }

        // Rest positions and the two scalar facts the harness prints.
        var restP = root.GetProperty("restP");
        Assert.Equal(skeleton.Count * 3, restP.GetArrayLength());
        for (var i = 0; i < skeleton.Count; i++)
        {
            var rest = skeleton.RestPosition(i);
            Assert.InRange(Math.Abs(rest.X - restP[i * 3].GetSingle()), 0.0, RestToleranceMetres);
            Assert.InRange(Math.Abs(rest.Y - restP[i * 3 + 1].GetSingle()), 0.0, RestToleranceMetres);
            Assert.InRange(Math.Abs(rest.Z - restP[i * 3 + 2].GetSingle()), 0.0, RestToleranceMetres);
        }

        Assert.InRange(Math.Abs(skeleton.HipHeight - root.GetProperty("hipHeightM").GetSingle()), 0.0, 1e-5);
        var rootScale = skeleton.HipHeight / SomaAdapter.Skeleton.HipHeight;
        Assert.InRange(Math.Abs(rootScale - root.GetProperty("rootScale").GetSingle()), 0.0, 1e-4);

        // Every frame: the clip read back from the .vrma reproduces the expected world positions,
        // the expected local rotations and the root translation. Joints the .vrma cannot carry
        // (the eyes) are not compared; they stay at rest.
        var frames = root.GetProperty("frames");
        var frameCount = root.GetProperty("frameCount").GetInt32();
        Assert.Equal(frameCount, frames.GetArrayLength());
        Assert.Equal(frameCount, clip.Samples.Count);
        var skipped = 0;
        for (var frame = 0; frame < frameCount; frame++)
        {
            Assert.InRange(Math.Abs(frame / 30.0 - clip.SampleTimes[frame]), 0.0, 1e-5);
            var samples = clip.Skeleton!.JointPositions(clip.Samples[frame]);
            var positions = frames[frame].GetProperty("p");
            var rotations = frames[frame].GetProperty("r");
            var rootValues = frames[frame].GetProperty("root");
            Assert.Equal(skeleton.Count * 3, positions.GetArrayLength());
            Assert.Equal(skeleton.Count * 4, rotations.GetArrayLength());
            var rootTranslation = clip.Samples[frame].RootTranslation;
            Assert.InRange(Math.Abs(rootTranslation.X - rootValues[0].GetSingle()), 0.0, PositionToleranceMetres);
            Assert.InRange(Math.Abs(rootTranslation.Y - rootValues[1].GetSingle()), 0.0, PositionToleranceMetres);
            Assert.InRange(Math.Abs(rootTranslation.Z - rootValues[2].GetSingle()), 0.0, PositionToleranceMetres);

            for (var i = 0; i < skeleton.Count; i++)
            {
                var other = clip.Skeleton.IndexOf(skeleton.SemanticOf(i));
                if (other < 0)
                {
                    skipped++;
                    continue;
                }

                var expectedPosition = samples[other];
                Assert.InRange(Math.Abs(expectedPosition.X - positions[i * 3].GetSingle()), 0.0, PositionToleranceMetres);
                Assert.InRange(Math.Abs(expectedPosition.Y - positions[i * 3 + 1].GetSingle()), 0.0, PositionToleranceMetres);
                Assert.InRange(Math.Abs(expectedPosition.Z - positions[i * 3 + 2].GetSingle()), 0.0, PositionToleranceMetres);

                var expectedRotation = clip.Samples[frame].LocalRotations[other];
                var stored = new System.Numerics.Quaternion(
                    rotations[i * 4].GetSingle(),
                    rotations[i * 4 + 1].GetSingle(),
                    rotations[i * 4 + 2].GetSingle(),
                    rotations[i * 4 + 3].GetSingle());
                var dot = Math.Clamp(Math.Abs(System.Numerics.Quaternion.Dot(expectedRotation, stored)), 0.0, 1.0);
                var degrees = 2.0 * Math.Acos(dot) * (180.0 / Math.PI);
                Assert.True(degrees <= AngleToleranceDegrees, $"frame {frame} joint {i}: local rotation differs by {degrees:0.0000} deg");
            }
        }

        if (!skeleton.Has(HumanoidJoint.LeftEye))
        {
            Assert.Equal(0, skipped);
        }

        // Phases cover every frame exactly once and every capture is a real frame.
        var covered = new int[frameCount];
        foreach (var phase in root.GetProperty("phases").EnumerateArray())
        {
            for (var frame = phase.GetProperty("firstFrame").GetInt32(); frame <= phase.GetProperty("lastFrame").GetInt32(); frame++)
            {
                covered[frame]++;
            }
        }

        Assert.All(covered, count => Assert.Equal(1, count));
        var captures = root.GetProperty("captures");
        Assert.True(captures.GetArrayLength() >= 4);
        foreach (var capture in captures.EnumerateArray())
        {
            var frame = capture.GetProperty("frame").GetInt32();
            Assert.InRange(frame, 0, frameCount - 1);
            Assert.False(string.IsNullOrEmpty(capture.GetProperty("name").GetString()));
        }
    }
}
