using System.Text.Json;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Soma;
using VrmSomaRetarget.Vrm;

namespace VrmSomaRetarget.Tests;

/// <summary>
/// The committed data of the walk demo clip (<c>tools/unity-visual-check/Assets/VisualCheckDataDemo</c>):
/// for each character the exported <c>.vrma</c> and the expected per-frame joint positions must
/// agree with the fixture's canonical skeleton and with each other, the pose must close its loop
/// (frame 0 and the last frame carry the same local rotations) and the root must advance by the
/// two 1.20 m strides scaled by the character's root scale. Like
/// <see cref="UnityVisualCheckDataTests"/> this guards the committed artefacts against drifting
/// from the library when the adapter, the mapping or the exporter changes.
/// </summary>
public class DemoClipDataTests
{
    private const double PositionToleranceMetres = 1e-4;
    private const double AngleToleranceDegrees = 0.01;
    private const float StrideMetres = 1.20f;
    private const int FrameCount = 91;

    public static IEnumerable<object[]> Characters()
    {
        yield return new object[] { "Seed-san" };
        yield return new object[] { "humanis-default" };
        yield return new object[] { "Sakurada_Fumiriya" };
    }

    [Theory]
    [MemberData(nameof(Characters))]
    public void DemoClipData_ExportedClipAndExpectedPositions_AgreeWithTheFixtureSkeleton(string character)
    {
        var directory = Path.Combine(AppContext.BaseDirectory, "demo-clip");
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
        Assert.Equal("soma_walk_demo", root.GetProperty("clipName").GetString());
        Assert.Equal(character, root.GetProperty("character").GetString());
        Assert.Equal(30f, root.GetProperty("fps").GetSingle());
        Assert.Equal(FrameCount, root.GetProperty("frameCount").GetInt32());
        Assert.Equal(skeleton!.Count, root.GetProperty("jointCount").GetInt32());
        Assert.Equal(FrameCount, clip.Samples.Count);

        var frames = root.GetProperty("frames");
        Assert.Equal(FrameCount, frames.GetArrayLength());
        for (var frame = 0; frame < FrameCount; frame++)
        {
            var samples = clip.Skeleton!.JointPositions(clip.Samples[frame]);
            var positions = frames[frame].GetProperty("p");
            var rootValues = frames[frame].GetProperty("root");
            Assert.Equal(skeleton.Count * 3, positions.GetArrayLength());
            var rootTranslation = clip.Samples[frame].RootTranslation;
            Assert.InRange(Math.Abs(rootTranslation.X - rootValues[0].GetSingle()), 0.0, PositionToleranceMetres);
            Assert.InRange(Math.Abs(rootTranslation.Y - rootValues[1].GetSingle()), 0.0, PositionToleranceMetres);
            Assert.InRange(Math.Abs(rootTranslation.Z - rootValues[2].GetSingle()), 0.0, PositionToleranceMetres);

            for (var i = 0; i < skeleton.Count; i++)
            {
                var other = clip.Skeleton.IndexOf(skeleton.SemanticOf(i));
                if (other < 0)
                {
                    continue;
                }

                var expectedPosition = samples[other];
                Assert.InRange(Math.Abs(expectedPosition.X - positions[i * 3].GetSingle()), 0.0, PositionToleranceMetres);
                Assert.InRange(Math.Abs(expectedPosition.Y - positions[i * 3 + 1].GetSingle()), 0.0, PositionToleranceMetres);
                Assert.InRange(Math.Abs(expectedPosition.Z - positions[i * 3 + 2].GetSingle()), 0.0, PositionToleranceMetres);
            }
        }

        // The loop closes: frame 0 and the last frame carry the same pose and the same root x / y.
        var first = frames[0];
        var last = frames[FrameCount - 1];
        var firstRotations = first.GetProperty("r");
        var lastRotations = last.GetProperty("r");
        for (var i = 0; i < skeleton.Count; i++)
        {
            var a = new System.Numerics.Quaternion(
                firstRotations[i * 4].GetSingle(), firstRotations[i * 4 + 1].GetSingle(), firstRotations[i * 4 + 2].GetSingle(), firstRotations[i * 4 + 3].GetSingle());
            var b = new System.Numerics.Quaternion(
                lastRotations[i * 4].GetSingle(), lastRotations[i * 4 + 1].GetSingle(), lastRotations[i * 4 + 2].GetSingle(), lastRotations[i * 4 + 3].GetSingle());
            var dot = Math.Clamp(Math.Abs(System.Numerics.Quaternion.Dot(a, b)), 0.0, 1.0);
            var degrees = 2.0 * Math.Acos(dot) * (180.0 / Math.PI);
            Assert.True(degrees <= AngleToleranceDegrees, $"joint {i}: frame 0 and frame {FrameCount - 1} differ by {degrees:0.0000} deg");
        }

        var firstRoot = first.GetProperty("root");
        var lastRoot = last.GetProperty("root");
        Assert.InRange(Math.Abs(firstRoot[0].GetSingle() - lastRoot[0].GetSingle()), 0.0, PositionToleranceMetres);
        Assert.InRange(Math.Abs(firstRoot[1].GetSingle() - lastRoot[1].GetSingle()), 0.0, PositionToleranceMetres);

        // The root advances by two strides scaled by the character's root scale.
        var rootScale = skeleton.HipHeight / SomaAdapter.Skeleton.HipHeight;
        Assert.InRange(Math.Abs(rootScale - root.GetProperty("rootScale").GetSingle()), 0.0, 1e-4);
        var travel = lastRoot[2].GetSingle() - firstRoot[2].GetSingle();
        var expectedTravel = 2f * StrideMetres * rootScale;
        Assert.InRange(Math.Abs(travel - expectedTravel), 0.0, 1e-3);
    }
}
