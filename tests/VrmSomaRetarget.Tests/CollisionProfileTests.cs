using System.Numerics;
using VrmSomaRetarget.Collision;

namespace VrmSomaRetarget.Tests;

/// <summary>
/// The character collision profile prototype (schema character-collision-profile/1): the JSON
/// model and validation, the closed-primitive geometry, the rest-pose capsule / oriented box /
/// convex hull fitting, and the glTF to Unity bone-local coordinate convention. The fitting
/// numbers themselves are produced by tools/collision-profile on the fixture meshes; these
/// tests pin the behaviour on synthetic clouds.
/// </summary>
public class CollisionProfileTests
{
    private static CollisionProfileDocument SampleDocument()
    {
        return new CollisionProfileDocument
        {
            Character = new CollisionProfileCharacter
            {
                Fixture = "synthetic",
                Source = "fixtures/synthetic.vrm",
                Mesh = new CollisionProfileMesh
                {
                    Vertices = 120,
                    Triangles = 80,
                    SkirtTrianglesRemoved = 4,
                    WeldCellM = 0.0001f,
                    Sha256 = "abc123",
                },
            },
            Primitives = new List<CollisionProfilePrimitive>
            {
                new()
                {
                    Id = "hips_box",
                    Region = "pelvis",
                    Kind = CollisionProfileSchema.BoxKind,
                    Bone = "hips",
                    LocalCenter = new[] { 0.01f, -0.02f, 0.03f },
                    LocalHalfExtents = new[] { 0.09f, 0.08f, 0.07f },
                    LocalRotation = new[] { 0f, 0.70710677f, 0f, 0.70710677f },
                    Thickness = 0.002f,
                    Derivation = new CollisionPrimitiveDerivation { DominantVertices = 105, CoverEffective = 0.95f, FitErrorM = 0.01f },
                },
                new()
                {
                    Id = "leftUpperLeg",
                    Region = "upperLeg",
                    Kind = CollisionProfileSchema.CapsuleKind,
                    Bone = "leftUpperLeg",
                    TailBone = "leftLowerLeg",
                    Head = new[] { 0f, 0f, 0f },
                    Tail = new[] { 0.01f, -0.35f, 0f },
                    HeadFraction = 0.12f,
                    Radius = 0.09f,
                    Thickness = 0.002f,
                    Derivation = new CollisionPrimitiveDerivation { DominantVertices = 184, RadialP50 = 0.063f, RadialP95 = 0.084f, RadialMax = 0.089f },
                },
            },
            Coverage = new CollisionProfileCoverage
            {
                ProxiedVertices = 120,
                InsideRadius = 90,
                InsideEffective = 100,
                ByRegion = new List<CollisionRegionCoverage>
                {
                    new() { Region = "pelvis", Vertices = 60, InsideRadius = 40, InsideEffective = 50, FitErrorM = 0.03f },
                },
            },
        };
    }

    [Fact]
    public void ProfileJson_RoundTrip_PreservesPrimitivesAndCoverage()
    {
        var document = SampleDocument();
        var json = document.ToJson();
        var parsed = CollisionProfileDocument.FromJson(json);

        Assert.Equal(CollisionProfileSchema.Version, parsed.Schema);
        Assert.Equal(CollisionProfileSchema.Units, parsed.Units);
        Assert.Equal("synthetic", parsed.Character.Fixture);
        Assert.Equal(120, parsed.Character.Mesh.Vertices);
        Assert.Equal(2, parsed.Primitives.Count);
        Assert.Equal("hips_box", parsed.Primitives[0].Id);
        Assert.Equal(CollisionProfileSchema.BoxKind, parsed.Primitives[0].Kind);
        Assert.Equal(0.09f, parsed.Primitives[0].LocalHalfExtents![0]);
        Assert.Equal("leftUpperLeg", parsed.Primitives[1].Bone);
        Assert.Equal(0.12f, parsed.Primitives[1].HeadFraction);
        Assert.Equal(184, parsed.Primitives[1].Derivation.DominantVertices);
        Assert.Equal(100, parsed.Coverage.InsideEffective);
        Assert.Single(parsed.Coverage.ByRegion);
    }

    [Fact]
    public void ProfileValidation_RejectsUnknownSchemaAndBadPrimitives()
    {
        var badSchema = SampleDocument();
        badSchema.Schema = "character-collision-profile/99";
        Assert.Throws<InvalidOperationException>(() => badSchema.Validate());

        var badUnits = SampleDocument();
        badUnits.Units = "cm";
        Assert.Throws<InvalidOperationException>(() => badUnits.Validate());

        var badKind = SampleDocument();
        badKind.Primitives[0].Kind = "sphere";
        Assert.Throws<InvalidOperationException>(() => badKind.Validate());

        var badCapsule = SampleDocument();
        badCapsule.Primitives[1].Radius = 0f;
        Assert.Throws<InvalidOperationException>(() => badCapsule.Validate());

        var duplicate = SampleDocument();
        duplicate.Primitives[1].Id = "hips_box";
        Assert.Throws<InvalidOperationException>(() => duplicate.Validate());

        var badRotation = SampleDocument();
        badRotation.Primitives[0].LocalRotation = new[] { 0f, 1f };
        Assert.Throws<InvalidOperationException>(() => badRotation.Validate());
    }

    [Fact]
    public void ProfileSelection_MatchesIdRegionAndAll()
    {
        var document = SampleDocument();
        var box = document.Primitives[0];
        var capsule = document.Primitives[1];

        Assert.True(document.IsSelected(box, "pelvis"));
        Assert.False(document.IsSelected(box, "torso"));
        Assert.True(document.IsSelected(box, "hips_box"));
        Assert.True(document.IsSelected(capsule, "leftUpperLeg"));
        Assert.True(document.IsSelected(box, "all"));
        Assert.True(document.IsSelected(box, " pelvis , torso "));
        Assert.False(document.IsSelected(capsule, ""));
    }

    [Fact]
    public void PointSegmentDistance_ClampsToSegment()
    {
        var a = new Vector3(0f, 0f, 0f);
        var b = new Vector3(0f, 2f, 0f);
        Assert.Equal(1f, CollisionPrimitiveGeometry.PointSegmentDistance(new Vector3(1f, 1f, 0f), a, b, out var t), 5);
        Assert.Equal(0.5f, t, 5);
        Assert.Equal(2f, CollisionPrimitiveGeometry.PointSegmentDistance(new Vector3(0f, 4f, 0f), a, b, out var tEnd), 5);
        Assert.Equal(1f, tEnd, 5);
    }

    [Fact]
    public void CapsuleSignedDistance_IsNegativeInsideAndAddsThickness()
    {
        var capsule = new CollisionProfilePrimitive
        {
            Kind = CollisionProfileSchema.CapsuleKind,
            Head = new[] { 0f, 0f, 0f },
            Tail = new[] { 0f, 1f, 0f },
            Radius = 0.1f,
            Thickness = 0.002f,
        };
        Assert.Equal(-0.1f, CollisionPrimitiveGeometry.SignedDistance(capsule, new Vector3(0f, 0.5f, 0f), false), 5);
        Assert.Equal(-0.102f, CollisionPrimitiveGeometry.SignedDistance(capsule, new Vector3(0f, 0.5f, 0f), true), 5);
        Assert.Equal(0.1f, CollisionPrimitiveGeometry.SignedDistance(capsule, new Vector3(0.2f, 0.5f, 0f), false), 5);
        Assert.Equal(0.098f, CollisionPrimitiveGeometry.SignedDistance(capsule, new Vector3(0.2f, 0.5f, 0f), true), 5);
    }

    [Fact]
    public void BoxSignedDistance_CenterFaceCorner()
    {
        var half = new Vector3(1f, 2f, 3f);
        Assert.Equal(-1f, CollisionPrimitiveGeometry.BoxSignedDistance(Vector3.Zero, half), 5);
        Assert.Equal(-1f, CollisionPrimitiveGeometry.BoxSignedDistance(new Vector3(0f, 1f, 0f), half), 5);
        Assert.Equal(0f, CollisionPrimitiveGeometry.BoxSignedDistance(new Vector3(1f, 0f, 0f), half), 5);
        Assert.Equal(0.5f, CollisionPrimitiveGeometry.BoxSignedDistance(new Vector3(1.5f, 0f, 0f), half), 5);
        Assert.Equal(MathF.Sqrt(3f), CollisionPrimitiveGeometry.BoxSignedDistance(new Vector3(2f, 3f, 4f), half), 5);
    }

    [Fact]
    public void Quantile_InterpolatesBetweenRankedValues()
    {
        var sorted = new[] { 0f, 10f, 20f, 30f, 40f };
        Assert.Equal(0f, CollisionPrimitiveGeometry.Quantile(sorted, 0.0), 5);
        Assert.Equal(20f, CollisionPrimitiveGeometry.Quantile(sorted, 0.5), 5);
        Assert.Equal(30f, CollisionPrimitiveGeometry.Quantile(sorted, 0.75), 5);
        Assert.Equal(40f, CollisionPrimitiveGeometry.Quantile(sorted, 1.0), 5);
    }

    [Fact]
    public void FitCapsule_CoversPercentileWithMarginAndRecordsDerivation()
    {
        var vertices = new List<Vector3>();
        for (var ring = 0; ring < 20; ring++)
        {
            var angle = ring * 0.7f;
            vertices.Add(new Vector3(MathF.Cos(angle) * 0.05f, ring * 0.02f, MathF.Sin(angle) * 0.05f));
        }

        vertices.Add(new Vector3(0.2f, 0.2f, 0f));
        var options = new CollisionFitOptions { CapsulePercentile = 0.95, CapsuleMarginM = 0.003f, ThicknessM = 0.002f };
        var capsule = CollisionProfileFitter.FitCapsule("test", "upperLeg", "leftUpperLeg", "leftLowerLeg", vertices, Vector3.Zero, new Vector3(0f, 0.4f, 0f), 0f, options);

        Assert.Equal(CollisionProfileSchema.CapsuleKind, capsule.Kind);
        Assert.Equal(0.05f + 0.003f - 0.002f, capsule.Radius, 3);
        Assert.Equal(0.002f, capsule.Thickness, 5);
        Assert.Equal(21, capsule.Derivation.DominantVertices);
        Assert.Equal(10, capsule.Derivation.TBinsWorst.Length);
        Assert.True(capsule.Derivation.CoverEffective >= 0.9f);
        Assert.True(capsule.Derivation.FitErrorM > 0.1f);
        Assert.Equal(0.05f, capsule.Derivation.RadialP50, 3);
    }

    [Fact]
    public void FitBox_PrincipalAxesBoundCloudAndCoverage()
    {
        var vertices = new List<Vector3>();
        for (var i = 0; i < 200; i++)
        {
            var x = ((i * 37) % 101) / 100f * 0.2f - 0.1f;
            var y = ((i * 53) % 101) / 100f * 0.1f - 0.05f;
            var z = ((i * 71) % 101) / 100f * 0.04f - 0.02f;
            vertices.Add(new Vector3(x, y, z));
        }

        var options = new CollisionFitOptions { BoxPercentile = 0.95, ThicknessM = 0.002f };
        var box = CollisionProfileFitter.FitBox("test_box", "torso", "chest", vertices, options);

        Assert.Equal(CollisionProfileSchema.BoxKind, box.Kind);
        Assert.Equal(3, box.LocalHalfExtents!.Length);
        Assert.Equal(4, box.LocalRotation!.Length);
        var sorted = box.LocalHalfExtents.OrderBy(h => h).ToArray();
        Assert.InRange(sorted[0], 0.015f, 0.03f);
        Assert.InRange(sorted[1], 0.04f, 0.06f);
        Assert.InRange(sorted[2], 0.08f, 0.11f);
        Assert.True(box.Derivation.CoverEffective > 0.9f);
        Assert.True(box.Derivation.FitErrorM < 0.03f);
        var center = CollisionPrimitiveGeometry.ToVector3(box.LocalCenter);
        Assert.True(center.Length() < 0.02f);
    }

    [Fact]
    public void FitConvexHull_ContainsCubeInteriorAndRejectsOutside()
    {
        var cube = new List<Vector3>();
        for (var x = -1; x <= 1; x += 2)
        {
            for (var y = -1; y <= 1; y += 2)
            {
                for (var z = -1; z <= 1; z += 2)
                {
                    cube.Add(new Vector3(x, y, z) * 0.1f);
                }
            }
        }

        var hull = CollisionProfileFitter.FitConvexHull("test_hull", "torso", "chest", cube, new CollisionFitOptions());
        Assert.Equal(CollisionProfileSchema.ConvexHullKind, hull.Kind);
        Assert.True(CollisionPrimitiveGeometry.SignedDistance(hull, Vector3.Zero, false) < 0f);
        Assert.True(CollisionPrimitiveGeometry.SignedDistance(hull, new Vector3(0.05f, 0.05f, 0.05f), false) < 0f);
        Assert.True(CollisionPrimitiveGeometry.SignedDistance(hull, new Vector3(0.2f, 0f, 0f), false) > 0f);
        Assert.Equal(1f, hull.Derivation.CoverEffective, 3);
    }

    [Fact]
    public void CoordinateConversion_MirrorsPositionAndConjugatesRotation()
    {
        var gltfPosition = new Vector3(0.3f, 0.4f, -0.2f);
        Assert.Equal(new Vector3(-0.3f, 0.4f, -0.2f), CollisionProfileCoordinates.ToUnityPosition(gltfPosition));

        var gltfRotation = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(0.2f, 1f, 0.3f)), 0.7f));
        var unityRotation = CollisionProfileCoordinates.ToUnityRotation(gltfRotation);
        var point = new Vector3(0.1f, 0.2f, 0.3f);
        var gltfRotated = Vector3.Transform(point, gltfRotation);
        var unityRotated = Vector3.Transform(CollisionProfileCoordinates.ToUnityPosition(point), unityRotation);
        var convertedRotated = CollisionProfileCoordinates.ToUnityPosition(gltfRotated);
        Assert.Equal(convertedRotated.X, unityRotated.X, 4);
        Assert.Equal(convertedRotated.Y, unityRotated.Y, 4);
        Assert.Equal(convertedRotated.Z, unityRotated.Z, 4);
    }
}
