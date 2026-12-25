using System.Numerics;
using System.Text.Json;

namespace DemoClipChecks;

/// <summary>One primitive prop box of a demo clip's <c>*.props.json</c>, in the clip's model space (glTF right-handed, +Y up, +Z forward, metres).</summary>
public sealed class PropBox
{
    public PropBox(string name, Vector3 size, Vector3 position, float yawDegrees, int visibleFrom, int visibleTo)
    {
        Name = name;
        Size = size;
        Position = position;
        YawDegrees = yawDegrees;
        VisibleFrom = visibleFrom;
        VisibleTo = visibleTo;
    }

    public string Name { get; }

    /// <summary>Full extents (x, y, z) in metres.</summary>
    public Vector3 Size { get; }

    /// <summary>Centre of the box in metres.</summary>
    public Vector3 Position { get; }

    /// <summary>Yaw about +Y in degrees (only the yaw component of the spec's <c>rotation</c> is supported).</summary>
    public float YawDegrees { get; }

    public int VisibleFrom { get; }

    public int VisibleTo { get; }
}

/// <summary>The prop boxes of one clip: <c>tools/visual-clip-generator/demo-clips/&lt;clip&gt;.props.json</c>.</summary>
public sealed class PropSpec
{
    private PropSpec(string clip, IReadOnlyList<PropBox> boxes)
    {
        Clip = clip;
        Boxes = boxes;
    }

    public string Clip { get; }

    public IReadOnlyList<PropBox> Boxes { get; }

    public static PropSpec Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var clip = root.GetProperty("clip").GetString() ?? string.Empty;
        var boxes = new List<PropBox>();
        foreach (var element in root.GetProperty("props").EnumerateArray())
        {
            var name = element.GetProperty("name").GetString() ?? string.Empty;
            var size = Vector(element, "size");
            var position = Vector(element, "position");
            var rotation = Vector(element, "rotation");
            if (string.IsNullOrEmpty(name) || size.X <= 0f || size.Y <= 0f || size.Z <= 0f)
            {
                throw new InvalidDataException($"prop '{name}' needs a name and a positive size");
            }

            boxes.Add(new PropBox(
                name,
                size,
                position,
                rotation.Y,
                element.GetProperty("visibleFrom").GetInt32(),
                element.GetProperty("visibleTo").GetInt32()));
        }

        return new PropSpec(clip, boxes);
    }

    public static PropSpec Load(string path) => Parse(File.ReadAllText(path));

    private static Vector3 Vector(JsonElement element, string property)
    {
        var values = element.GetProperty(property);
        if (values.GetArrayLength() != 3)
        {
            throw new InvalidDataException($"prop property '{property}' needs three numbers");
        }

        return new Vector3(values[0].GetSingle(), values[1].GetSingle(), values[2].GetSingle());
    }
}

/// <summary>
/// A prop box placed in one subject's model space. The Unity sequence renderer draws the boxes
/// scaled by the character's root scale around the character's rest hips and mirrored into Unity
/// (<c>VisualCheckProps.cs</c>): in model space a box sits at
/// <c>(restHipX + scale * position.x, scale * position.y, restHipZ + scale * position.z)</c> with
/// its size scaled by <c>scale</c> and yawed about +Y by <c>rotation[1]</c> degrees. For the SOMA
/// clip itself the scale is 1 and the rest hips are the SOMA skeleton's own.
/// </summary>
public sealed class PlacedBox
{
    public PlacedBox(string name, Vector3 center, Vector3 halfExtents, float yawDegrees, int visibleFrom, int visibleTo)
    {
        Name = name;
        Center = center;
        HalfExtents = halfExtents;
        YawRadians = yawDegrees * (MathF.PI / 180f);
        VisibleFrom = visibleFrom;
        VisibleTo = visibleTo;
    }

    public string Name { get; }

    public Vector3 Center { get; }

    public Vector3 HalfExtents { get; }

    public float YawRadians { get; }

    public int VisibleFrom { get; }

    public int VisibleTo { get; }

    /// <summary>The height of the top face, metres.</summary>
    public float TopY => Center.Y + HalfExtents.Y;

    public bool VisibleAt(int frame) => frame >= VisibleFrom && frame <= VisibleTo;

    /// <summary>Maps a model-space point into the box's local frame (yaw undone, centre at the origin, axes along the faces).</summary>
    public Vector3 ToLocal(Vector3 point)
    {
        var x = point.X - Center.X;
        var y = point.Y - Center.Y;
        var z = point.Z - Center.Z;
        var c = MathF.Cos(YawRadians);
        var s = MathF.Sin(YawRadians);
        return new Vector3(c * x - s * z, y, s * x + c * z);
    }

    /// <summary>Whether the line segment from <paramref name="a"/> to <paramref name="b"/> (a bone centreline) touches or enters the box.</summary>
    public bool ContainsSegment(Vector3 a, Vector3 b)
    {
        var la = ToLocal(a);
        var lb = ToLocal(b);
        var d = lb - la;
        var t0 = 0f;
        var t1 = 1f;
        for (var axis = 0; axis < 3; axis++)
        {
            var half = HalfExtents[axis];
            if (MathF.Abs(d[axis]) < 1e-12f)
            {
                if (MathF.Abs(la[axis]) > half)
                {
                    return false;
                }
            }
            else
            {
                var enter = (-half - la[axis]) / d[axis];
                var leave = (half - la[axis]) / d[axis];
                if (enter > leave)
                {
                    (enter, leave) = (leave, enter);
                }

                t0 = MathF.Max(t0, enter);
                t1 = MathF.Min(t1, leave);
                if (t0 > t1)
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>Whether a point lies inside the box footprint grown by <paramref name="margin"/> horizontally and within <paramref name="margin"/> of the top face vertically.</summary>
    public bool IsWithinTop(Vector3 point, float margin)
    {
        var local = ToLocal(point);
        return MathF.Abs(local.X) <= HalfExtents.X + margin
            && MathF.Abs(local.Z) <= HalfExtents.Z + margin
            && MathF.Abs(local.Y - HalfExtents.Y) <= margin;
    }

    /// <summary>Whether a point lies horizontally over the box footprint grown by <paramref name="margin"/>.</summary>
    public bool IsOver(Vector3 point, float margin)
    {
        var local = ToLocal(point);
        return MathF.Abs(local.X) <= HalfExtents.X + margin && MathF.Abs(local.Z) <= HalfExtents.Z + margin;
    }
}

/// <summary>Places the boxes of a <see cref="PropSpec"/> for one subject the way the renderer does.</summary>
public static class PropPlacement
{
    public static IReadOnlyList<PlacedBox> Place(PropSpec spec, float restHipX, float restHipZ, float rootScale)
    {
        var placed = new List<PlacedBox>(spec.Boxes.Count);
        foreach (var box in spec.Boxes)
        {
            var center = new Vector3(
                restHipX + rootScale * box.Position.X,
                rootScale * box.Position.Y,
                restHipZ + rootScale * box.Position.Z);
            var halfExtents = box.Size * (0.5f * rootScale);
            placed.Add(new PlacedBox(box.Name, center, halfExtents, box.YawDegrees, box.VisibleFrom, box.VisibleTo));
        }

        return placed;
    }
}
