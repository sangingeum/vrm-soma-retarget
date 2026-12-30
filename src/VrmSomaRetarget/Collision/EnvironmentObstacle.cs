using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace VrmSomaRetarget.Collision;

/// <summary>Geometric primitive shape of a world-space <see cref="EnvironmentObstacle"/>.</summary>
public enum EnvironmentObstacleKind
{
    /// <summary>Infinite solid half-space bounded by a plane (<see cref="EnvironmentObstacle.Center"/> + outward unit <see cref="EnvironmentObstacle.SecondaryPoint"/>).</summary>
    Plane = 0,

    /// <summary>Oriented bounding box (OBB) defined by <see cref="EnvironmentObstacle.Center"/>, half extents (<see cref="EnvironmentObstacle.SecondaryPoint"/>), and world <see cref="EnvironmentObstacle.Rotation"/>.</summary>
    Box = 1,

    /// <summary>World-space capsule defined by segment endpoints <see cref="EnvironmentObstacle.Center"/> and <see cref="EnvironmentObstacle.SecondaryPoint"/> and <see cref="EnvironmentObstacle.Radius"/>.</summary>
    Capsule = 2,
}

/// <summary>
/// Minimal host-supplied description of an environment obstacle (floor plane, table/wall box, or
/// rail/column capsule) expressed in canonical right-handed glTF world space (<c>+Y</c> up,
/// <c>+Z</c> forward, metres).
/// </summary>
public sealed class EnvironmentObstacle
{
    private const float GoldenRatioConjugate = 0.6180339887498949f;
    private const float Epsilon = 1e-6f;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>Optional identifier used in diagnostics (e.g. <c>"table_top"</c>, <c>"wall_north"</c>).</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Primitive shape kind.</summary>
    public EnvironmentObstacleKind Kind { get; init; } = EnvironmentObstacleKind.Box;

    /// <summary>When <c>false</c>, the obstacle is ignored by collision awareness. Defaults to <c>true</c>.</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>Extra clearance buffer added outside the obstacle surface, in metres (<c>&gt;= 0</c>). Defaults to <c>0</c>.</summary>
    public float MarginMetres { get; init; }

    /// <summary>
    /// Marks this obstacle as a ground/floor surface so collision awareness can defer leg/foot
    /// contact handling to <c>FootContactSolver</c> when floor-contact cooperation is enabled.
    /// </summary>
    public bool IsFloor { get; init; }

    /// <summary>
    /// Primary spatial anchor in world metres: plane origin for <see cref="EnvironmentObstacleKind.Plane"/>,
    /// box center for <see cref="EnvironmentObstacleKind.Box"/>, or segment start point A for
    /// <see cref="EnvironmentObstacleKind.Capsule"/>.
    /// </summary>
    public Vector3 Center { get; init; }

    /// <summary>
    /// Secondary vector in world metres: outward unit normal for <see cref="EnvironmentObstacleKind.Plane"/>,
    /// positive half extents for <see cref="EnvironmentObstacleKind.Box"/>, or segment end point B for
    /// <see cref="EnvironmentObstacleKind.Capsule"/>.
    /// </summary>
    public Vector3 SecondaryPoint { get; init; } = Vector3.UnitY;

    /// <summary>World-space orientation quaternion (used by <see cref="EnvironmentObstacleKind.Box"/>).</summary>
    public Quaternion Rotation { get; init; } = Quaternion.Identity;

    /// <summary>Capsule radius in metres (used by <see cref="EnvironmentObstacleKind.Capsule"/>).</summary>
    public float Radius { get; init; }

    /// <summary>Creates a half-space plane obstacle whose interior lies on the negative side of <paramref name="normal"/>.</summary>
    public static EnvironmentObstacle Plane(
        Vector3 point,
        Vector3 normal,
        string? id = null,
        float marginMetres = 0f,
        bool isFloor = false)
    {
        if (!IsFinite(point))
        {
            throw new ArgumentException("Plane point must be finite.", nameof(point));
        }

        if (!IsFinite(normal) || normal.LengthSquared() <= 1e-12f)
        {
            throw new ArgumentException("Plane normal must be finite and non-zero.", nameof(normal));
        }

        var obstacle = new EnvironmentObstacle
        {
            Id = id ?? string.Empty,
            Kind = EnvironmentObstacleKind.Plane,
            Enabled = true,
            MarginMetres = marginMetres,
            IsFloor = isFloor,
            Center = point,
            SecondaryPoint = Vector3.Normalize(normal),
            Rotation = Quaternion.Identity,
            Radius = 0f,
        };
        obstacle.Validate();
        return obstacle;
    }

    /// <summary>Creates an upward-facing ground plane at <c>y = heightY</c> with <see cref="IsFloor"/> set to <c>true</c>.</summary>
    public static EnvironmentObstacle Floor(float heightY = 0f, string? id = null, float marginMetres = 0f)
    {
        if (!float.IsFinite(heightY))
        {
            throw new ArgumentOutOfRangeException(nameof(heightY), "Floor height must be finite.");
        }

        return Plane(new Vector3(0f, heightY, 0f), Vector3.UnitY, id ?? "floor", marginMetres, isFloor: true);
    }

    /// <summary>Creates an oriented bounding box (OBB) obstacle (e.g. a table, chair, desk, or wall).</summary>
    public static EnvironmentObstacle Box(
        Vector3 center,
        Vector3 halfExtents,
        Quaternion? rotation = null,
        string? id = null,
        float marginMetres = 0f)
    {
        var q = rotation ?? Quaternion.Identity;
        if (!IsFinite(q) || q.LengthSquared() <= 1e-12f)
        {
            throw new ArgumentException("Box rotation must be finite and non-zero.", nameof(rotation));
        }

        var obstacle = new EnvironmentObstacle
        {
            Id = id ?? string.Empty,
            Kind = EnvironmentObstacleKind.Box,
            Enabled = true,
            MarginMetres = marginMetres,
            IsFloor = false,
            Center = center,
            SecondaryPoint = halfExtents,
            Rotation = Quaternion.Normalize(q),
            Radius = 0f,
        };
        obstacle.Validate();
        return obstacle;
    }

    /// <summary>Creates a world-space capsule obstacle (e.g. a railing, pillar, or armrest bar).</summary>
    public static EnvironmentObstacle Capsule(
        Vector3 pointA,
        Vector3 pointB,
        float radius,
        string? id = null,
        float marginMetres = 0f)
    {
        var obstacle = new EnvironmentObstacle
        {
            Id = id ?? string.Empty,
            Kind = EnvironmentObstacleKind.Capsule,
            Enabled = true,
            MarginMetres = marginMetres,
            IsFloor = false,
            Center = pointA,
            SecondaryPoint = pointB,
            Rotation = Quaternion.Identity,
            Radius = radius,
        };
        obstacle.Validate();
        return obstacle;
    }

    /// <summary>Validates all geometry parameters and throws <see cref="ArgumentOutOfRangeException"/> on invalid values.</summary>
    public void Validate()
    {
        if (!float.IsFinite(MarginMetres) || MarginMetres < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(MarginMetres), MarginMetres, "MarginMetres must be finite and >= 0.");
        }

        if (!IsFinite(Center))
        {
            throw new ArgumentOutOfRangeException(nameof(Center), "Center must be finite.");
        }

        if (!IsFinite(SecondaryPoint))
        {
            throw new ArgumentOutOfRangeException(nameof(SecondaryPoint), "SecondaryPoint must be finite.");
        }

        switch (Kind)
        {
            case EnvironmentObstacleKind.Plane:
                if (SecondaryPoint.LengthSquared() <= 1e-12f)
                {
                    throw new ArgumentOutOfRangeException(nameof(SecondaryPoint), "Plane normal must be non-zero.");
                }

                break;

            case EnvironmentObstacleKind.Box:
                if (SecondaryPoint.X <= 0f || SecondaryPoint.Y <= 0f || SecondaryPoint.Z <= 0f)
                {
                    throw new ArgumentOutOfRangeException(nameof(SecondaryPoint), "Box half extents must all be strictly positive.");
                }

                if (!IsFinite(Rotation) || Rotation.LengthSquared() <= 1e-12f)
                {
                    throw new ArgumentOutOfRangeException(nameof(Rotation), "Box rotation must be finite and non-zero.");
                }

                break;

            case EnvironmentObstacleKind.Capsule:
                if (!float.IsFinite(Radius) || Radius <= 0f)
                {
                    throw new ArgumentOutOfRangeException(nameof(Radius), Radius, "Capsule radius must be finite and > 0.");
                }

                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(Kind), Kind, "Unknown EnvironmentObstacleKind.");
        }
    }

    /// <summary>Serializes this obstacle to indented JSON so environment layouts can be persisted or shared.</summary>
    public string ToJson()
    {
        Validate();
        var dto = new EnvironmentObstacleDto
        {
            Id = string.IsNullOrEmpty(Id) ? null : Id,
            Kind = Kind.ToString().ToLowerInvariant(),
            Enabled = Enabled,
            MarginMetres = MarginMetres,
            IsFloor = IsFloor,
            Center = new[] { Center.X, Center.Y, Center.Z },
            SecondaryPoint = new[] { SecondaryPoint.X, SecondaryPoint.Y, SecondaryPoint.Z },
            Rotation = Kind == EnvironmentObstacleKind.Box
                ? new[] { Rotation.X, Rotation.Y, Rotation.Z, Rotation.W }
                : null,
            Radius = Kind == EnvironmentObstacleKind.Capsule ? Radius : null,
        };
        return JsonSerializer.Serialize(dto, SerializerOptions);
    }

    /// <summary>Deserializes and validates an <see cref="EnvironmentObstacle"/> from JSON created by <see cref="ToJson"/>.</summary>
    public static EnvironmentObstacle FromJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new ArgumentException("Environment obstacle JSON cannot be null or empty.", nameof(json));
        }

        var dto = JsonSerializer.Deserialize<EnvironmentObstacleDto>(
            json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidOperationException("Environment obstacle JSON is empty.");

        if (!Enum.TryParse<EnvironmentObstacleKind>(dto.Kind, ignoreCase: true, out var kind))
        {
            throw new InvalidOperationException($"Unknown environment obstacle kind '{dto.Kind}'.");
        }

        if (dto.Center is null || dto.Center.Length != 3)
        {
            throw new InvalidOperationException("Environment obstacle requires a 3-element 'center' array.");
        }

        if (dto.SecondaryPoint is null || dto.SecondaryPoint.Length != 3)
        {
            throw new InvalidOperationException("Environment obstacle requires a 3-element 'secondaryPoint' array.");
        }

        var center = new Vector3(dto.Center[0], dto.Center[1], dto.Center[2]);
        var secondary = new Vector3(dto.SecondaryPoint[0], dto.SecondaryPoint[1], dto.SecondaryPoint[2]);
        var rotation = Quaternion.Identity;
        if (dto.Rotation is not null)
        {
            if (dto.Rotation.Length != 4)
            {
                throw new InvalidOperationException("Environment obstacle 'rotation' must have 4 elements [x, y, z, w].");
            }

            rotation = new Quaternion(dto.Rotation[0], dto.Rotation[1], dto.Rotation[2], dto.Rotation[3]);
            if (rotation.LengthSquared() > 1e-12f)
            {
                rotation = Quaternion.Normalize(rotation);
            }
        }

        if (kind == EnvironmentObstacleKind.Plane && secondary.LengthSquared() > 1e-12f)
        {
            secondary = Vector3.Normalize(secondary);
        }

        var obstacle = new EnvironmentObstacle
        {
            Id = dto.Id ?? string.Empty,
            Kind = kind,
            Enabled = dto.Enabled ?? true,
            MarginMetres = dto.MarginMetres ?? 0f,
            IsFloor = dto.IsFloor ?? false,
            Center = center,
            SecondaryPoint = secondary,
            Rotation = rotation,
            Radius = dto.Radius ?? 0f,
        };
        obstacle.Validate();
        return obstacle;
    }

    /// <summary>
    /// Evaluates the signed distance from <paramref name="worldPoint"/> to the obstacle's effective
    /// surface (expanded by <see cref="MarginMetres"/>) and returns the unit outward push normal.
    /// A negative value indicates penetration by <c>-distance</c> metres. Allocates zero memory.
    /// </summary>
    public float EvaluatePoint(Vector3 worldPoint, out Vector3 outwardNormal)
    {
        switch (Kind)
        {
            case EnvironmentObstacleKind.Plane:
                return EvaluatePlanePoint(worldPoint, out outwardNormal);

            case EnvironmentObstacleKind.Box:
                return EvaluateBoxPoint(worldPoint, out outwardNormal);

            case EnvironmentObstacleKind.Capsule:
                return EvaluateCapsulePoint(worldPoint, out outwardNormal);

            default:
                outwardNormal = Vector3.UnitY;
                return float.PositiveInfinity;
        }
    }

    /// <summary>
    /// Evaluates the signed distance from a sphere (<paramref name="worldCenter"/>,
    /// <paramref name="sphereRadius"/>) to this obstacle and returns the unit outward push normal.
    /// Negative values indicate penetration. Allocates zero memory.
    /// </summary>
    public float EvaluateSphere(Vector3 worldCenter, float sphereRadius, out Vector3 outwardNormal)
        => EvaluatePoint(worldCenter, out outwardNormal) - sphereRadius;

    /// <summary>
    /// Evaluates the minimum signed distance from a world-space capsule segment
    /// (<paramref name="pointA"/>, <paramref name="pointB"/>, <paramref name="capsuleRadius"/>)
    /// to this obstacle, returning the deepest point on the segment and the unit outward push
    /// normal. Negative values indicate penetration. Allocates zero memory.
    /// </summary>
    public float EvaluateCapsule(
        Vector3 pointA,
        Vector3 pointB,
        float capsuleRadius,
        out Vector3 deepestPoint,
        out Vector3 outwardNormal)
    {
        var seg = pointB - pointA;
        if (seg.LengthSquared() <= 1e-12f)
        {
            deepestPoint = pointA;
            return EvaluateSphere(pointA, capsuleRadius, out outwardNormal);
        }

        switch (Kind)
        {
            case EnvironmentObstacleKind.Plane:
            {
                var dA = EvaluatePlanePoint(pointA, out var nA) - capsuleRadius;
                var dB = EvaluatePlanePoint(pointB, out var nB) - capsuleRadius;
                if (dA <= dB)
                {
                    deepestPoint = pointA;
                    outwardNormal = nA;
                    return dA;
                }

                deepestPoint = pointB;
                outwardNormal = nB;
                return dB;
            }

            case EnvironmentObstacleKind.Capsule:
            {
                ClosestPointsBetweenSegments(pointA, pointB, Center, SecondaryPoint, out var p1, out var p2);
                deepestPoint = p1;
                var diff = p1 - p2;
                var dist = diff.Length();
                if (dist > Epsilon)
                {
                    outwardNormal = diff / dist;
                }
                else
                {
                    outwardNormal = FallbackPerpendicular(SecondaryPoint - Center);
                }

                return dist - (capsuleRadius + Radius + MarginMetres);
            }

            case EnvironmentObstacleKind.Box:
            {
                // Signed distance of an OBB along any line segment is unimodal on [0, 1].
                // Golden-section search finds the global minimum deterministically with zero allocations,
                // and explicit endpoint evaluation guarantees exact boundary contact.
                var a = 0f;
                var b = 1f;
                var c = b - GoldenRatioConjugate * (b - a);
                var d = a + GoldenRatioConjugate * (b - a);
                var fc = EvaluateBoxPoint(pointA + seg * c, out _);
                var fd = EvaluateBoxPoint(pointA + seg * d, out _);

                for (var iter = 0; iter < 12; iter++)
                {
                    if (fc < fd)
                    {
                        b = d;
                        d = c;
                        fd = fc;
                        c = b - GoldenRatioConjugate * (b - a);
                        fc = EvaluateBoxPoint(pointA + seg * c, out _);
                    }
                    else
                    {
                        a = c;
                        c = d;
                        fc = fd;
                        d = a + GoldenRatioConjugate * (b - a);
                        fd = EvaluateBoxPoint(pointA + seg * d, out _);
                    }
                }

                var bestT = 0.5f * (a + b);
                deepestPoint = pointA + seg * bestT;
                var bestD = EvaluateBoxPoint(deepestPoint, out outwardNormal) - capsuleRadius;

                var d0 = EvaluateBoxPoint(pointA, out var n0) - capsuleRadius;
                if (d0 < bestD)
                {
                    bestD = d0;
                    deepestPoint = pointA;
                    outwardNormal = n0;
                }

                var d1 = EvaluateBoxPoint(pointB, out var n1) - capsuleRadius;
                if (d1 < bestD)
                {
                    bestD = d1;
                    deepestPoint = pointB;
                    outwardNormal = n1;
                }

                return bestD;
            }

            default:
                deepestPoint = pointA;
                outwardNormal = Vector3.UnitY;
                return float.PositiveInfinity;
        }
    }

    private float EvaluatePlanePoint(Vector3 worldPoint, out Vector3 outwardNormal)
    {
        var nLenSq = SecondaryPoint.LengthSquared();
        var n = nLenSq > 1e-12f ? SecondaryPoint / MathF.Sqrt(nLenSq) : Vector3.UnitY;
        outwardNormal = n;
        return Vector3.Dot(worldPoint - Center, n) - MarginMetres;
    }

    private float EvaluateBoxPoint(Vector3 worldPoint, out Vector3 outwardNormal)
    {
        var q = Rotation.LengthSquared() > 1e-12f ? Quaternion.Normalize(Rotation) : Quaternion.Identity;
        var local = Vector3.Transform(worldPoint - Center, Quaternion.Conjugate(q));
        var h = SecondaryPoint;

        var dx = MathF.Abs(local.X) - h.X;
        var dy = MathF.Abs(local.Y) - h.Y;
        var dz = MathF.Abs(local.Z) - h.Z;

        if (dx > 0f || dy > 0f || dz > 0f)
        {
            var ox = MathF.Max(dx, 0f);
            var oy = MathF.Max(dy, 0f);
            var oz = MathF.Max(dz, 0f);
            var dist = MathF.Sqrt(ox * ox + oy * oy + oz * oz);
            var localNormal = dist > Epsilon
                ? new Vector3(
                    local.X < 0f ? -ox / dist : ox / dist,
                    local.Y < 0f ? -oy / dist : oy / dist,
                    local.Z < 0f ? -oz / dist : oz / dist)
                : Vector3.UnitY;
            outwardNormal = Vector3.Transform(localNormal, q);
            return dist - MarginMetres;
        }

        // Inside the box: choose the nearest face with deterministic Y -> Z -> X tie-breaking
        // so upward/forward clearance is preferred on exact ties.
        Vector3 insideNormal;
        float insideDist;
        if (dy >= dz && dy >= dx)
        {
            insideDist = dy;
            insideNormal = local.Y < 0f ? -Vector3.UnitY : Vector3.UnitY;
        }
        else if (dz >= dx)
        {
            insideDist = dz;
            insideNormal = local.Z < 0f ? -Vector3.UnitZ : Vector3.UnitZ;
        }
        else
        {
            insideDist = dx;
            insideNormal = local.X < 0f ? -Vector3.UnitX : Vector3.UnitX;
        }

        outwardNormal = Vector3.Transform(insideNormal, q);
        return insideDist - MarginMetres;
    }

    private float EvaluateCapsulePoint(Vector3 worldPoint, out Vector3 outwardNormal)
    {
        var ab = SecondaryPoint - Center;
        var abLenSq = ab.LengthSquared();
        var t = abLenSq > 1e-12f ? Math.Clamp(Vector3.Dot(worldPoint - Center, ab) / abLenSq, 0f, 1f) : 0f;
        var closest = Center + ab * t;
        var diff = worldPoint - closest;
        var dist = diff.Length();
        if (dist > Epsilon)
        {
            outwardNormal = diff / dist;
        }
        else
        {
            outwardNormal = FallbackPerpendicular(ab);
        }

        return dist - (Radius + MarginMetres);
    }

    private static Vector3 FallbackPerpendicular(Vector3 axis)
    {
        var lenSq = axis.LengthSquared();
        if (lenSq <= 1e-12f)
        {
            return Vector3.UnitY;
        }

        var u = axis / MathF.Sqrt(lenSq);
        var refVec = MathF.Abs(u.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitZ;
        var perp = Vector3.Cross(u, refVec);
        var pLenSq = perp.LengthSquared();
        return pLenSq > 1e-12f ? perp / MathF.Sqrt(pLenSq) : Vector3.UnitX;
    }

    /// <summary>
    /// Exact clamped closest points between segments [p1, q1] and [p2, q2]
    /// (Ericson, Real-Time Collision Detection, §5.1.9).
    /// </summary>
    private static void ClosestPointsBetweenSegments(
        Vector3 p1,
        Vector3 q1,
        Vector3 p2,
        Vector3 q2,
        out Vector3 c1,
        out Vector3 c2)
    {
        var d1 = q1 - p1;
        var d2 = q2 - p2;
        var r = p1 - p2;
        var a = Vector3.Dot(d1, d1);
        var e = Vector3.Dot(d2, d2);
        var f = Vector3.Dot(d2, r);

        float s;
        float t;

        if (a <= 1e-12f && e <= 1e-12f)
        {
            s = 0f;
            t = 0f;
        }
        else if (a <= 1e-12f)
        {
            s = 0f;
            t = Math.Clamp(f / e, 0f, 1f);
        }
        else
        {
            var c = Vector3.Dot(d1, r);
            if (e <= 1e-12f)
            {
                t = 0f;
                s = Math.Clamp(-c / a, 0f, 1f);
            }
            else
            {
                var b = Vector3.Dot(d1, d2);
                var denom = a * e - b * b;
                s = denom > 1e-12f ? Math.Clamp((b * f - c * e) / denom, 0f, 1f) : 0f;

                var tnom = b * s + f;
                if (tnom < 0f)
                {
                    t = 0f;
                    s = Math.Clamp(-c / a, 0f, 1f);
                }
                else if (tnom > e)
                {
                    t = 1f;
                    s = Math.Clamp((b - c) / a, 0f, 1f);
                }
                else
                {
                    t = tnom / e;
                }
            }
        }

        c1 = p1 + d1 * s;
        c2 = p2 + d2 * t;
    }

    private static bool IsFinite(Vector3 v)
        => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);

    private static bool IsFinite(Quaternion q)
        => float.IsFinite(q.X) && float.IsFinite(q.Y) && float.IsFinite(q.Z) && float.IsFinite(q.W);

    private sealed class EnvironmentObstacleDto
    {
        [JsonPropertyName("id")] public string? Id { get; set; }
        [JsonPropertyName("kind")] public string? Kind { get; set; }
        [JsonPropertyName("enabled")] public bool? Enabled { get; set; }
        [JsonPropertyName("marginMetres")] public float? MarginMetres { get; set; }
        [JsonPropertyName("isFloor")] public bool? IsFloor { get; set; }
        [JsonPropertyName("center")] public float[]? Center { get; set; }
        [JsonPropertyName("secondaryPoint")] public float[]? SecondaryPoint { get; set; }
        [JsonPropertyName("rotation")] public float[]? Rotation { get; set; }
        [JsonPropertyName("radius")] public float? Radius { get; set; }
    }
}
