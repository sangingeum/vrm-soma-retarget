using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace VrmSomaRetarget.Collision;

/// <summary>Constants of the character collision profile format (schema version 1).</summary>
public static class CollisionProfileSchema
{
    public const string Version = "character-collision-profile/1";
    public const string Units = "m";
    public const string Frame = "bone-local rest; glTF right-handed, +Y up, +Z forward";
    public const string HumanoidConvention = "VRMC_vrm humanBones keys (hips, spine, chest, upperChest, leftUpperArm, leftLowerArm, leftUpperLeg, leftLowerLeg, ...)";
    public const string CapsuleKind = "capsule";
    public const string BoxKind = "box";
    public const string ConvexHullKind = "convexHull";
}

/// <summary>The mesh the profile was fitted to, recorded so a change to the mesh is visible.</summary>
public sealed class CollisionProfileMesh
{
    [JsonPropertyName("vertices")] public int Vertices { get; set; }
    [JsonPropertyName("triangles")] public int Triangles { get; set; }
    [JsonPropertyName("skirtTrianglesRemoved")] public int SkirtTrianglesRemoved { get; set; }
    [JsonPropertyName("weldCellM")] public float WeldCellM { get; set; }
    [JsonPropertyName("sha256")] public string Sha256 { get; set; } = string.Empty;
}

/// <summary>Identity of the character the profile belongs to.</summary>
public sealed class CollisionProfileCharacter
{
    [JsonPropertyName("fixture")] public string Fixture { get; set; } = string.Empty;
    [JsonPropertyName("source")] public string Source { get; set; } = string.Empty;
    [JsonPropertyName("mesh")] public CollisionProfileMesh Mesh { get; set; } = new();
}

/// <summary>The fit evidence of one primitive: the numbers that make its size auditable.</summary>
public sealed class CollisionPrimitiveDerivation
{
    [JsonPropertyName("dominantVertices")] public int DominantVertices { get; set; }
    [JsonPropertyName("radialP50")] public float RadialP50 { get; set; }
    [JsonPropertyName("radialP95")] public float RadialP95 { get; set; }
    [JsonPropertyName("radialMax")] public float RadialMax { get; set; }
    [JsonPropertyName("tBinsWorst")] public float[] TBinsWorst { get; set; } = Array.Empty<float>();
    [JsonPropertyName("coverRadius")] public float CoverRadius { get; set; }
    [JsonPropertyName("coverEffective")] public float CoverEffective { get; set; }
    [JsonPropertyName("overCoverMedian")] public float OverCoverMedian { get; set; }
    [JsonPropertyName("overCoverMax")] public float OverCoverMax { get; set; }
    [JsonPropertyName("fitErrorM")] public float FitErrorM { get; set; }
    [JsonPropertyName("underCoverMaxM")] public float UnderCoverMaxM { get; set; }
    [JsonPropertyName("percentile")] public float Percentile { get; set; }
    [JsonPropertyName("marginM")] public float MarginM { get; set; }
    [JsonPropertyName("thicknessM")] public float ThicknessM { get; set; }
    [JsonPropertyName("falseCollisionVertices")] public int FalseCollisionVertices { get; set; }
    [JsonPropertyName("falseCollisionShare")] public float FalseCollisionShare { get; set; }
    [JsonPropertyName("note")] public string? Note { get; set; }
}

/// <summary>One closed collision primitive expressed in the local rest frame of its humanoid bone.</summary>
public sealed class CollisionProfilePrimitive
{
    [JsonPropertyName("id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("region")] public string Region { get; set; } = string.Empty;
    [JsonPropertyName("kind")] public string Kind { get; set; } = CollisionProfileSchema.CapsuleKind;
    [JsonPropertyName("bone")] public string Bone { get; set; } = string.Empty;
    [JsonPropertyName("tailBone")] public string? TailBone { get; set; }
    [JsonPropertyName("head")] public float[]? Head { get; set; }
    [JsonPropertyName("tail")] public float[]? Tail { get; set; }
    [JsonPropertyName("headFraction")] public float HeadFraction { get; set; }
    [JsonPropertyName("radius")] public float Radius { get; set; }
    [JsonPropertyName("localCenter")] public float[]? LocalCenter { get; set; }
    [JsonPropertyName("localHalfExtents")] public float[]? LocalHalfExtents { get; set; }
    [JsonPropertyName("localRotation")] public float[]? LocalRotation { get; set; }
    [JsonPropertyName("convexHullVertices")] public List<float[]>? ConvexHullVertices { get; set; }
    [JsonPropertyName("thickness")] public float Thickness { get; set; }
    [JsonPropertyName("derivation")] public CollisionPrimitiveDerivation Derivation { get; set; } = new();
}

/// <summary>Coverage of one body region by the profile primitives.</summary>
public sealed class CollisionRegionCoverage
{
    [JsonPropertyName("region")] public string Region { get; set; } = string.Empty;
    [JsonPropertyName("vertices")] public int Vertices { get; set; }
    [JsonPropertyName("insideRadius")] public int InsideRadius { get; set; }
    [JsonPropertyName("insideEffective")] public int InsideEffective { get; set; }
    [JsonPropertyName("fitErrorM")] public float FitErrorM { get; set; }
}

/// <summary>Summary of rest-pose vertex coverage by the profile.</summary>
public sealed class CollisionProfileCoverage
{
    [JsonPropertyName("proxiedVertices")] public int ProxiedVertices { get; set; }
    [JsonPropertyName("insideRadius")] public int InsideRadius { get; set; }
    [JsonPropertyName("insideEffective")] public int InsideEffective { get; set; }
    [JsonPropertyName("byRegion")] public List<CollisionRegionCoverage> ByRegion { get; set; } = new();
}

/// <summary>One character collision profile document (schema <see cref="CollisionProfileSchema.Version"/>).</summary>
public sealed class CollisionProfileDocument
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    [JsonPropertyName("schema")] public string Schema { get; set; } = CollisionProfileSchema.Version;
    [JsonPropertyName("character")] public CollisionProfileCharacter Character { get; set; } = new();
    [JsonPropertyName("units")] public string Units { get; set; } = CollisionProfileSchema.Units;
    [JsonPropertyName("frame")] public string Frame { get; set; } = CollisionProfileSchema.Frame;
    [JsonPropertyName("humanoid")] public string Humanoid { get; set; } = CollisionProfileSchema.HumanoidConvention;
    [JsonPropertyName("primitives")] public List<CollisionProfilePrimitive> Primitives { get; set; } = new();
    [JsonPropertyName("coverage")] public CollisionProfileCoverage Coverage { get; set; } = new();

    /// <summary>Serialises the profile to indented JSON.</summary>
    public string ToJson() => JsonSerializer.Serialize(this, SerializerOptions);

    /// <summary>Writes the profile JSON to a file with a trailing newline.</summary>
    public void Save(string path) => File.WriteAllText(path, ToJson() + "\n");

    /// <summary>Reads and validates a profile JSON string.</summary>
    public static CollisionProfileDocument FromJson(string json)
    {
        var document = JsonSerializer.Deserialize<CollisionProfileDocument>(
            json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidOperationException("the collision profile JSON is empty");
        document.Validate();
        return document;
    }

    /// <summary>Reads and validates a profile file.</summary>
    public static CollisionProfileDocument Load(string path) => FromJson(File.ReadAllText(path));

    /// <summary>Returns the first primitive whose id or region matches the token, or null.</summary>
    public CollisionProfilePrimitive? FindPrimitive(string id) =>
        Primitives.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));

    /// <summary>True when the primitive id is selected by a comma-separated selection (id, region or "all").</summary>
    public bool IsSelected(CollisionProfilePrimitive primitive, string selection)
    {
        if (string.IsNullOrWhiteSpace(selection))
        {
            return false;
        }

        foreach (var token in selection.Split(','))
        {
            var trimmed = token.Trim();
            if (trimmed.Length == 0)
            {
                continue;
            }

            if (string.Equals(trimmed, "all", StringComparison.OrdinalIgnoreCase)
                || string.Equals(trimmed, primitive.Id, StringComparison.OrdinalIgnoreCase)
                || string.Equals(trimmed, primitive.Region, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Throws <see cref="InvalidOperationException"/> when the document breaks the schema.</summary>
    public void Validate()
    {
        if (!string.Equals(Schema, CollisionProfileSchema.Version, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"unsupported collision profile schema '{Schema}'; expected '{CollisionProfileSchema.Version}'");
        }

        if (!string.Equals(Units, CollisionProfileSchema.Units, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"unsupported collision profile units '{Units}'; expected metres");
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var primitive in Primitives)
        {
            if (string.IsNullOrWhiteSpace(primitive.Id)) throw new InvalidOperationException("a collision primitive has no id");
            if (!seen.Add(primitive.Id)) throw new InvalidOperationException($"duplicate collision primitive id '{primitive.Id}'");
            if (string.IsNullOrWhiteSpace(primitive.Bone)) throw new InvalidOperationException($"primitive '{primitive.Id}' has no bone");
            switch (primitive.Kind)
            {
                case CollisionProfileSchema.CapsuleKind:
                    if (primitive.Head == null || primitive.Head.Length != 3) throw new InvalidOperationException($"capsule '{primitive.Id}' needs a 3-number head");
                    if (primitive.Tail == null || primitive.Tail.Length != 3) throw new InvalidOperationException($"capsule '{primitive.Id}' needs a 3-number tail");
                    if (!(primitive.Radius > 0f)) throw new InvalidOperationException($"capsule '{primitive.Id}' needs a radius > 0");
                    if (primitive.HeadFraction < 0f || primitive.HeadFraction >= 1f) throw new InvalidOperationException($"capsule '{primitive.Id}' headFraction must be in [0, 1)");
                    break;
                case CollisionProfileSchema.BoxKind:
                    if (primitive.LocalCenter == null || primitive.LocalCenter.Length != 3) throw new InvalidOperationException($"box '{primitive.Id}' needs a 3-number localCenter");
                    if (primitive.LocalHalfExtents == null || primitive.LocalHalfExtents.Length != 3) throw new InvalidOperationException($"box '{primitive.Id}' needs 3-number localHalfExtents");
                    if (primitive.LocalHalfExtents.Any(h => !(h > 0f))) throw new InvalidOperationException($"box '{primitive.Id}' needs positive half extents");
                    if (primitive.LocalRotation == null || primitive.LocalRotation.Length != 4) throw new InvalidOperationException($"box '{primitive.Id}' needs a 4-number localRotation quaternion");
                    break;
                case CollisionProfileSchema.ConvexHullKind:
                    if (primitive.ConvexHullVertices == null || primitive.ConvexHullVertices.Count < 4) throw new InvalidOperationException($"convex hull '{primitive.Id}' needs at least 4 vertices");
                    if (primitive.ConvexHullVertices.Any(v => v == null || v.Length != 3)) throw new InvalidOperationException($"convex hull '{primitive.Id}' vertices must be 3-number points");
                    break;
                default:
                    throw new InvalidOperationException($"primitive '{primitive.Id}' has unknown kind '{primitive.Kind}'");
            }

            if (primitive.Thickness < 0f) throw new InvalidOperationException($"primitive '{primitive.Id}' has a negative thickness");
        }
    }
}
