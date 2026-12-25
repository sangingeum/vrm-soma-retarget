using System.Text.Json;

namespace VrmSomaRetarget.Tests;

/// <summary>
/// The committed primitive prop specs of the MotionBricks demo clips
/// (<c>tools/visual-clip-generator/demo-clips/*.props.json</c>) and the clip data they are placed
/// against: every box is well formed, the two chairs switch at the stand-up frame, and each seat
/// sits under the seated root of the clip it belongs to. The Unity sequence renderer reads the
/// same files; these tests guard them against drifting from the clips or being edited into a
/// shape the renderer cannot place.
/// </summary>
public class DemoClipPropsTests
{
    private const double PositionToleranceMetres = 0.002;

    private static readonly Dictionary<string, int> FrameCounts = new()
    {
        { "pose_puppet", 99 },
        { "moving_chair", 148 },
        { "parkour", 144 },
    };

    public static IEnumerable<object[]> Clips()
    {
        foreach (var clip in FrameCounts.Keys)
        {
            yield return new object[] { clip };
        }
    }

    [Theory]
    [MemberData(nameof(Clips))]
    public void PropsSpec_IsWellFormedAndInsideTheClipFrames(string clip)
    {
        using var document = JsonDocument.Parse(File.ReadAllBytes(DemoFile(clip + ".props.json")));
        var root = document.RootElement;
        Assert.Equal(clip, root.GetProperty("clip").GetString());
        var frameCount = FrameCounts[clip];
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
    public void MovingChair_ChairsSwitchAtTheStandUpAndSeatsSitUnderTheSeatedRoot()
    {
        using var props = JsonDocument.Parse(File.ReadAllBytes(DemoFile("moving_chair.props.json")));
        using var clip = JsonDocument.Parse(File.ReadAllBytes(DemoFile("moving_chair.json")));
        var boxes = Boxes(props.RootElement);
        Assert.Equal(12, boxes.Count);

        var chairA = boxes.Where(b => b.GetProperty("name").GetString()!.StartsWith("chair_a_", StringComparison.Ordinal)).ToList();
        var chairB = boxes.Where(b => b.GetProperty("name").GetString()!.StartsWith("chair_b_", StringComparison.Ordinal)).ToList();
        Assert.Equal(6, chairA.Count);
        Assert.Equal(6, chairB.Count);
        Assert.All(chairA, b =>
        {
            Assert.Equal(0, b.GetProperty("visibleFrom").GetInt32());
            Assert.Equal(98, b.GetProperty("visibleTo").GetInt32());
        });
        Assert.All(chairB, b =>
        {
            Assert.Equal(99, b.GetProperty("visibleFrom").GetInt32());
            Assert.Equal(147, b.GetProperty("visibleTo").GetInt32());
        });

        // Both chairs: seat top at 0.45 m; seat centre on the sit root of the clip, facing +Z (chair A)
        // or yawed +25 deg (chair B).
        var seatA = Box(chairA, "chair_a_seat");
        Assert.Equal(0.45f, Top(seatA), 4);
        Assert.Equal(0.0f, seatA.GetProperty("position")[0].GetSingle());
        Assert.Equal(-0.28f, seatA.GetProperty("position")[2].GetSingle(), 3);
        Assert.Equal(0f, seatA.GetProperty("rotation")[1].GetSingle());

        var seatB = Box(chairB, "chair_b_seat");
        Assert.Equal(0.45f, Top(seatB), 4);
        Assert.Equal(0.732f, seatB.GetProperty("position")[0].GetSingle(), 3);
        Assert.Equal(-0.254f, seatB.GetProperty("position")[2].GetSingle(), 3);
        Assert.Equal(25f, seatB.GetProperty("rotation")[1].GetSingle());

        // The seat centres agree with the clip's own seated root offsets at frames 49 and 147.
        var sit = RootOffset(clip.RootElement, 49);
        var sitMoved = RootOffset(clip.RootElement, 147);
        Assert.InRange(Math.Abs(sit[0] - seatA.GetProperty("position")[0].GetSingle()), 0.0, PositionToleranceMetres);
        Assert.InRange(Math.Abs(sit[2] - seatA.GetProperty("position")[2].GetSingle()), 0.0, PositionToleranceMetres);
        Assert.InRange(Math.Abs(sitMoved[0] - seatB.GetProperty("position")[0].GetSingle()), 0.0, PositionToleranceMetres);
        Assert.InRange(Math.Abs(sitMoved[2] - seatB.GetProperty("position")[2].GetSingle()), 0.0, PositionToleranceMetres);
    }

    [Fact]
    public void Parkour_ObstacleHeightsAndSeatSitUnderTheSeatedRoot()
    {
        using var props = JsonDocument.Parse(File.ReadAllBytes(DemoFile("parkour.props.json")));
        using var clip = JsonDocument.Parse(File.ReadAllBytes(DemoFile("parkour.json")));
        var boxes = Boxes(props.RootElement);
        Assert.All(boxes, b =>
        {
            Assert.Equal(0, b.GetProperty("visibleFrom").GetInt32());
            Assert.Equal(143, b.GetProperty("visibleTo").GetInt32());
        });

        // The duck bar clears the ducked head: the note's SOMA head joint is 0.99 m at frame 49, but
        // the rendered head mesh reaches 1.18-1.28 m on the three characters, so the bar bottom is
        // 1.65 m nominal (1.30 m on the 1.58 m character).
        var bar = Box(boxes, "duck_bar");
        Assert.Equal(1.65f, Bottom(bar), 4);
        foreach (var post in boxes.Where(b => b.GetProperty("name").GetString()!.StartsWith("duck_post_", StringComparison.Ordinal)))
        {
            Assert.Equal(0f, Bottom(post), 4);
            Assert.Equal(1.65f, Top(post), 4);
        }

        // The vault box top is 0.95 m and its footprint ends before the seat backrest.
        var vault = Box(boxes, "vault_box");
        Assert.Equal(0.95f, Top(vault), 4);
        var vaultNearZ = vault.GetProperty("position")[2].GetSingle() - vault.GetProperty("size")[2].GetSingle() * 0.5f;
        var vaultFarZ = vault.GetProperty("position")[2].GetSingle() + vault.GetProperty("size")[2].GetSingle() * 0.5f;
        Assert.Equal(0.52f, vaultNearZ, 4);
        Assert.Equal(0.78f, vaultFarZ, 4);

        var seat = Box(boxes, "parkour_seat_seat");
        Assert.Equal(0.45f, Top(seat), 4);
        Assert.Equal(1.02f, seat.GetProperty("position")[2].GetSingle(), 4);
        var back = Box(boxes, "parkour_seat_back");
        var backNearZ = back.GetProperty("position")[2].GetSingle() - back.GetProperty("size")[2].GetSingle() * 0.5f;
        Assert.True(vaultFarZ < backNearZ, $"the vault box (far z {vaultFarZ:0.000}) overlaps the seat back (near z {backNearZ:0.000})");

        // The seat centre is the clip's own seated root offset at frame 143 (the note's rounded
        // "z 1.30" is the 1.30 m travel from the chair-A seat, not the absolute seat position).
        var sitAhead = RootOffset(clip.RootElement, 143);
        Assert.InRange(Math.Abs(sitAhead[2] - seat.GetProperty("position")[2].GetSingle()), 0.0, PositionToleranceMetres);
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

    private static float[] RootOffset(JsonElement clip, int frame)
    {
        foreach (var keyframe in clip.GetProperty("keyframes").EnumerateArray())
        {
            if (keyframe.GetProperty("frame").GetInt32() == frame)
            {
                return Floats(keyframe, "rootOffset");
            }
        }

        throw new InvalidOperationException("the clip has no keyframe " + frame);
    }
}
