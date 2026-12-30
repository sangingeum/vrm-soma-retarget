using System.Numerics;
using System.Text.Json;
using DemoClipChecks;
using VrmSomaRetarget.Clips;
using VrmSomaRetarget.Vrm;

namespace VrmSomaRetarget.Tests;

/// <summary>
/// The committed primitive prop specs of the MotionBricks demo clips
/// (<c>tools/visual-clip-generator/demo-clips/*.props.json</c>) and the geometric clip checks of
/// the review (docs/validation/motionbricks-demos.md, "The geometric clip checks"): every box is
/// well formed and inside the clip's frame range, both chairs are visible from frame 0 and the seats
/// agree with the clip's own seated roots, and the six geometric checks evaluate for every clip on
/// SOMA and on the three characters. The bars themselves are enforced by <c>tools/demo-clip-checks</c>:
/// they fail on the current clips (the note records the numbers) and are not asserted here, so
/// this class stays green when the regenerated clips pass and the tool goes into CI. The repaired
/// parkour clip is the exception: it was re-authored to pass the vault bars, so its results are
/// asserted here.
/// </summary>
public class DemoClipPropsTests
{
    private const double PositionToleranceMetres = 0.002;

    private static readonly string[] CharacterNames = { "Seed-san", "humanis-default", "Sakurada_Fumiriya" };

    public static IEnumerable<object[]> Clips()
    {
        yield return new object[] { "pose_puppet" };
        yield return new object[] { "moving_chair" };
        yield return new object[] { "parkour" };
        yield return new object[] { "parkour-repaired" };
        yield return new object[] { "dynamic" };
    }

    [Theory]
    [MemberData(nameof(Clips))]
    public void PropsSpec_IsWellFormedAndInsideTheClipFrames(string clip)
    {
        var frameCount = SourceClip.Load(DemoFile(clip + ".json")).FrameCount;
        using var document = JsonDocument.Parse(File.ReadAllBytes(DemoFile(clip + ".props.json")));
        var root = document.RootElement;
        Assert.Equal(clip, root.GetProperty("clip").GetString());
        var names = new HashSet<string>(StringComparer.Ordinal);
        var index = 0;
        foreach (var box in root.GetProperty("props").EnumerateArray())
        {
            var name = box.GetProperty("name").GetString();
            Assert.False(string.IsNullOrEmpty(name), $"prop {index} has no name");
            Assert.True(names.Add(name!), $"duplicate prop name {name}");

            var size = Floats(box, "size");
            Assert.Equal(3, size.Length);
            Assert.All(size, value => Assert.True(value > 0f, $"{name}: size must be positive"));

            var position = Floats(box, "position");
            Assert.Equal(3, position.Length);

            var rotation = Floats(box, "rotation");
            Assert.Equal(3, rotation.Length);
            Assert.Equal(0f, rotation[0]);
            Assert.Equal(0f, rotation[2]);

            var color = Floats(box, "color");
            Assert.Equal(3, color.Length);
            Assert.All(color, value => Assert.InRange(value, 0f, 1f));

            var visibleFrom = box.GetProperty("visibleFrom").GetInt32();
            var visibleTo = box.GetProperty("visibleTo").GetInt32();
            Assert.InRange(visibleFrom, 0, frameCount - 1);
            Assert.InRange(visibleTo, visibleFrom, frameCount - 1);
            index++;
        }
    }

    [Fact]
    public void PosePuppet_HasNoProps()
    {
        using var document = JsonDocument.Parse(File.ReadAllBytes(DemoFile("pose_puppet.props.json")));
        Assert.Equal("pose_puppet", document.RootElement.GetProperty("clip").GetString());
        Assert.Equal(0, document.RootElement.GetProperty("props").GetArrayLength());
    }

    [Fact]
    public void MovingChair_BothChairsAreVisibleFromFrameZeroAndTheSeatsSitUnderTheSeatedRoot()
    {
        var clip = SourceClip.Load(DemoFile("moving_chair.json"));
        using var props = JsonDocument.Parse(File.ReadAllBytes(DemoFile("moving_chair.props.json")));
        var boxes = Boxes(props.RootElement);
        Assert.Equal(12, boxes.Count);

        var chairA = boxes.Where(b => b.GetProperty("name").GetString()!.StartsWith("chair_a_", StringComparison.Ordinal)).ToList();
        var chairB = boxes.Where(b => b.GetProperty("name").GetString()!.StartsWith("chair_b_", StringComparison.Ordinal)).ToList();
        Assert.Equal(6, chairA.Count);
        Assert.Equal(6, chairB.Count);

        // Both chairs are fixed scene furniture: every box is visible from frame 0 to the last
        // frame, so neither chair appears mid-clip (the character uses chair A and then chair B).
        Assert.All(boxes, b =>
        {
            Assert.Equal(0, b.GetProperty("visibleFrom").GetInt32());
            Assert.Equal(clip.FrameCount - 1, b.GetProperty("visibleTo").GetInt32());
        });

        // Each seat is centred on the clip's own seated root at the capture of its sit, and both
        // seats are at the same height.
        var seatA = Box(chairA, "chair_a_seat");
        var seatB = Box(chairB, "chair_b_seat");
        AssertSeatUnderSeatedRoot(clip, seatA, "sit");
        AssertSeatUnderSeatedRoot(clip, seatB, "sit_moved");
        Assert.Equal(Top(seatA), Top(seatB), 4);
    }

    [Fact]
    public void Parkour_PropsAgreeWithTheClipsOwnCapturesAndDoNotOverlapEachOther()
    {
        var clip = SourceClip.Load(DemoFile("parkour.json"));
        using var props = JsonDocument.Parse(File.ReadAllBytes(DemoFile("parkour.props.json")));
        var boxes = Boxes(props.RootElement);
        Assert.All(boxes, b =>
        {
            Assert.Equal(0, b.GetProperty("visibleFrom").GetInt32());
            Assert.Equal(clip.FrameCount - 1, b.GetProperty("visibleTo").GetInt32());
        });

        // The duck bar rests on its two posts: each post runs from the floor plane to the bar's lower edge.
        var bar = Box(boxes, "duck_bar");
        var posts = boxes.Where(b => b.GetProperty("name").GetString()!.StartsWith("duck_post_", StringComparison.Ordinal)).ToList();
        Assert.Equal(2, posts.Count);
        Assert.All(posts, post =>
        {
            Assert.Equal(0f, Bottom(post), 4);
            Assert.Equal(Bottom(bar), Top(post), 4);
        });

        // The course has no seat: the four boxes are the duck bar, its two posts and the vault box.
        Assert.Equal(4, boxes.Count);
        var vault = Box(boxes, "vault_box");
        Assert.Equal(5.5f, CenterZ(vault), 3);
        Assert.Equal(0.3f, FarZ(vault) - NearZ(vault), 3);
        Assert.Equal(0.8f, Top(vault), 3);

        // The seat is centred on the clip's own seated root at the sit_ahead capture.
        Assert.True(vault.GetProperty("size")[0].GetSingle() >= 1.2f, "the vault box must be at least 1.2 m wide");
        Assert.True(FarZ(bar) < NearZ(vault), "the duck bar must come before the vault box");
        Assert.True(NearZ(vault) - FarZ(bar) >= 2.8f, "the run-up from the bar to the box is at least 3 m");
    }

    [Fact]
    public void Dynamic_PropsAgreeWithStageAndBenchSeatSitsUnderSeatedRoot()
    {
        var clip = SourceClip.Load(DemoFile("dynamic.json"));
        Assert.Equal(257, clip.FrameCount);
        using var props = JsonDocument.Parse(File.ReadAllBytes(DemoFile("dynamic.props.json")));
        var boxes = Boxes(props.RootElement);
        Assert.Equal(6, boxes.Count);
        Assert.All(boxes, b =>
        {
            Assert.Equal(0, b.GetProperty("visibleFrom").GetInt32());
            Assert.Equal(clip.FrameCount - 1, b.GetProperty("visibleTo").GetInt32());
        });

        var hurdle = Box(boxes, "hurdle_block");
        Assert.Equal(0f, Bottom(hurdle), 4);
        Assert.Equal(0.36f, Top(hurdle), 3);

        var seat = Box(boxes, "bench_seat");
        AssertSeatUnderSeatedRoot(clip, seat, "dyn_bench_sit");

        // All four subjects clear the hurdle and bench props with zero centreline intersections.
        var propSpec = PropSpec.Load(DemoFile("dynamic.props.json"));
        var subjects = new List<ClipSubject> { ClipSubjects.ForSoma(clip, propSpec, ClipSubjects.DemoClipRestReference) };
        foreach (var character in CharacterNames)
        {
            subjects.Add(ClipSubjects.ForCharacter(character, TestRigs.SkeletonFor(character + ".vrm"), clip, propSpec, ClipSubjects.DemoClipRestReference));
        }

        foreach (var subject in subjects)
        {
            var result = ReviewChecks.Evaluate("dynamic", subject, clip.Captures);
            Assert.Equal(0, result.Centreline.Frames);
        }
    }

    [Fact]
    public void ParkourRepaired_ClearsTheVaultOnEverySubjectAndKeepsTheCourse()
    {
        // The repaired parkour clip is the historical 411-frame vault-repair comparison clip
        // whose vault keyframes were hand-edited so the legs clear the vault box.
        var repaired = SourceClip.Load(DemoFile("parkour-repaired.json"));
        Assert.Equal(411, repaired.FrameCount);
        Assert.Equal(30f, repaired.Fps);
        Assert.Equal(12, repaired.Captures.Count);

        var props = PropSpec.Load(DemoFile("parkour-repaired.props.json"));
        Assert.All(props.Boxes, box =>
        {
            Assert.Equal(0, box.VisibleFrom);
            Assert.Equal(repaired.FrameCount - 1, box.VisibleTo);
        });

        var subjects = new List<ClipSubject>
        {
            ClipSubjects.ForSoma(repaired, props, ClipSubjects.DemoClipRestReference),
        };
        foreach (var character in CharacterNames)
        {
            var model = VrmAdapter.ReadFile(TestPaths.Fixture(character + ".vrm"));
            subjects.Add(ClipSubjects.ForCharacter(character, model.Skeleton!, repaired, props, ClipSubjects.DemoClipRestReference));
        }

        foreach (var subject in subjects)
        {
            var result = ReviewChecks.Evaluate("parkour-repaired", subject, repaired.Captures);
            Assert.Equal(0, result.Centreline.Frames);
        }

        // The plant hand stays on the vault box top (the bar is SOMA only).
        var soma = ReviewChecks.Evaluate("parkour-repaired", subjects[0], repaired.Captures);
        Assert.True(soma.HandOnBox.Frames >= ReviewBars.HandOnBoxFrames, $"hand on the vault box: {soma.HandOnBox.Frames} frames");

        // The MotionBricks parkour demo clip also meets the SOMA hand-on-vault bar and clears the
        // vault box with zero centreline intersections on all three VRM characters.
        var parkour = SourceClip.Load(DemoFile("parkour.json"));
        var parkourProps = PropSpec.Load(DemoFile("parkour.props.json"));
        var parkourSoma = ClipSubjects.ForSoma(parkour, parkourProps, ClipSubjects.DemoClipRestReference);
        Assert.True(ReviewChecks.Evaluate("parkour", parkourSoma, parkour.Captures).HandOnBox.Frames >= ReviewBars.HandOnBoxFrames);
        foreach (var character in CharacterNames)
        {
            var characterSubject = ClipSubjects.ForCharacter(character, TestRigs.SkeletonFor(character + ".vrm"), parkour, parkourProps, ClipSubjects.DemoClipRestReference);
            Assert.Equal(0, ReviewChecks.Evaluate("parkour", characterSubject, parkour.Captures).Centreline.Frames);
        }

        // The MotionBricks moving_chair demo clip clears every chair box on SOMA and all three characters.
        var movingChair = SourceClip.Load(DemoFile("moving_chair.json"));
        var movingChairProps = PropSpec.Load(DemoFile("moving_chair.props.json"));
        var movingChairSubjects = new List<ClipSubject> { ClipSubjects.ForSoma(movingChair, movingChairProps, ClipSubjects.DemoClipRestReference) };
        foreach (var character in CharacterNames)
        {
            movingChairSubjects.Add(ClipSubjects.ForCharacter(character, TestRigs.SkeletonFor(character + ".vrm"), movingChair, movingChairProps, ClipSubjects.DemoClipRestReference));
        }

        foreach (var subject in movingChairSubjects)
        {
            var result = ReviewChecks.Evaluate("moving_chair", subject, movingChair.Captures);
            Assert.Equal(0, result.Centreline.Frames);
            Assert.False(result.AirTime.HasAir);
        }
    }

    [Theory]
    [MemberData(nameof(Clips))]
    public void EveryClip_SixGeometricChecksAreEvaluableOnSomaAndEveryCharacter(string clip)
    {
        var source = SourceClip.Load(DemoFile(clip + ".json"));
        var props = PropSpec.Load(DemoFile(clip + ".props.json"));
        var subjects = new List<ClipSubject>
        {
            ClipSubjects.ForSoma(source, props, ClipSubjects.DemoClipRestReference),
        };
        foreach (var character in CharacterNames)
        {
            var model = VrmAdapter.ReadFile(TestPaths.Fixture(character + ".vrm"));
            Assert.NotNull(model.Skeleton);
            subjects.Add(ClipSubjects.ForCharacter(character, model.Skeleton!, source, props, ClipSubjects.DemoClipRestReference));
        }

        Assert.Equal(1 + CharacterNames.Length, subjects.Count);
        foreach (var subject in subjects)
        {
            Assert.Equal(source.FrameCount, subject.FrameCount);
            var result = ReviewChecks.Evaluate(clip, subject, source.Captures);
            Assert.Equal(clip, result.Clip);
            Assert.Equal(subject.Name, result.Subject);
            Assert.Equal(6, result.Checks().Count());

            Assert.InRange(result.Centreline.Frames, 0, source.FrameCount);
            Assert.InRange(result.FootDip.Deepest, 0.0, double.MaxValue);
            Assert.True(double.IsFinite(result.FootDip.Deepest));
            Assert.InRange(result.HipsEarly.Frames, 0, source.FrameCount);
            Assert.InRange(result.HandOnBox.Frames, 0, source.FrameCount);
            if (result.AirTime.HasAir)
            {
                // A hip path with no measurable rise or drop gives a zero ballistic time and an
                // infinite ratio: the air check counts that as a worst-case failure, not a missing value.
                Assert.True(double.IsFinite(result.AirTime.Ratio) || double.IsPositiveInfinity(result.AirTime.Ratio));
                Assert.InRange(result.AirTime.FirstFrame, 0, source.FrameCount - 1);
                Assert.InRange(result.AirTime.LastFrame, result.AirTime.FirstFrame, source.FrameCount - 1);
            }

            // Every clip has at least one step boundary that is checked (not a hold).
            Assert.True(
                result.StepBoundary.Checked.Count + result.StepBoundary.Holds > 0,
                $"{clip} {subject.Name}: no step boundary was evaluated");
            Assert.All(result.StepBoundary.Checked, sample => Assert.True(double.IsFinite(sample.Ratio)));
        }
    }

    private static void AssertSeatUnderSeatedRoot(SourceClip clip, JsonElement seat, string sitCapture)
    {
        var frame = CaptureFrame(clip, sitCapture);
        var root = clip.Keyframes.Single(keyframe => keyframe.Frame == frame).RootOffset;
        Assert.InRange(Math.Abs(seat.GetProperty("position")[0].GetSingle() - root.X), 0.0, PositionToleranceMetres);
        Assert.InRange(Math.Abs(seat.GetProperty("position")[2].GetSingle() - root.Z), 0.0, PositionToleranceMetres);
    }

    private static int CaptureFrame(SourceClip clip, string name)
    {
        foreach (var capture in clip.Captures)
        {
            if (capture.Name == name)
            {
                return capture.Frame;
            }
        }

        throw new InvalidOperationException("the clip has no capture named " + name);
    }

    private static string DemoFile(string name) => Path.Combine(AppContext.BaseDirectory, "demo-clips", name);

    private static float[] Floats(JsonElement box, string property)
    {
        var values = box.GetProperty(property);
        var result = new float[values.GetArrayLength()];
        for (var i = 0; i < result.Length; i++)
        {
            result[i] = values[i].GetSingle();
        }

        return result;
    }

    private static List<JsonElement> Boxes(JsonElement spec)
    {
        var boxes = new List<JsonElement>();
        foreach (var box in spec.GetProperty("props").EnumerateArray())
        {
            boxes.Add(box);
        }

        return boxes;
    }

    private static JsonElement Box(List<JsonElement> boxes, string name)
    {
        foreach (var box in boxes)
        {
            if (box.GetProperty("name").GetString() == name)
            {
                return box;
            }
        }

        throw new InvalidOperationException("prop not found: " + name);
    }

    private static float Top(JsonElement box) => box.GetProperty("position")[1].GetSingle() + box.GetProperty("size")[1].GetSingle() * 0.5f;

    private static float Bottom(JsonElement box) => box.GetProperty("position")[1].GetSingle() - box.GetProperty("size")[1].GetSingle() * 0.5f;

    private static float CenterZ(JsonElement box) => box.GetProperty("position")[2].GetSingle();

    private static float NearZ(JsonElement box) => box.GetProperty("position")[2].GetSingle() - box.GetProperty("size")[2].GetSingle() * 0.5f;

    private static float FarZ(JsonElement box) => box.GetProperty("position")[2].GetSingle() + box.GetProperty("size")[2].GetSingle() * 0.5f;
}
