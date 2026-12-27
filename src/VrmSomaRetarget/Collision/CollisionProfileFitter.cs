using System.Numerics;

namespace VrmSomaRetarget.Collision;

/// <summary>Fitting parameters of one profile generation run.</summary>
public sealed class CollisionFitOptions
{
    /// <summary>Quantile of the radial extent used for a capsule's effective radius (1 = rest-pose maximum).</summary>
    public double CapsulePercentile { get; set; } = 1.0;

    /// <summary>Margin added to a capsule's effective (radius + thickness) surface, metres.</summary>
    public float CapsuleMarginM { get; set; } = 0.003f;

    /// <summary>Contact offset / thickness recorded on fitted primitives, metres.</summary>
    public float ThicknessM { get; set; } = 0.002f;

    /// <summary>Quantile of the projected extent bounded by an oriented box on each principal axis.</summary>
    public double BoxPercentile { get; set; } = 0.95;

    /// <summary>Minimum half extent of a fitted box, metres (guards degenerately thin regions).</summary>
    public float MinimumHalfExtentM { get; set; } = 0.005f;

    /// <summary>Extreme-point count of an optional convex hull primitive.</summary>
    public int HullPointCount { get; set; } = 24;
}

/// <summary>Rest-pose vertex-cloud fitting: capsules, oriented boxes and optional convex hulls.</summary>
public static class CollisionProfileFitter
{
    /// <summary>
    /// Fits a capsule on the bone segment <paramref name="headLocal"/> -> <paramref name="tailLocal"/>
    /// (both in the bone's local rest frame) from the dominant-weight vertices of that bone.
    /// The effective surface (radius + thickness) covers <see cref="CollisionFitOptions.CapsulePercentile"/>
    /// of the vertices' radial extent plus the margin; radial statistics are recorded against the
    /// full bone segment so they compare with the rig's limb mesh extents.
    /// </summary>
    public static CollisionProfilePrimitive FitCapsule(
        string id,
        string region,
        string bone,
        string? tailBone,
        IReadOnlyList<Vector3> verticesLocal,
        Vector3 headLocal,
        Vector3 tailLocal,
        float headFraction,
        CollisionFitOptions options)
    {
        var radial = new List<float>(verticesLocal.Count);
        var tMin = float.PositiveInfinity;
        var tMax = float.NegativeInfinity;
        var bins = new float[10];
        for (var i = 0; i < verticesLocal.Count; i++)
        {
            var d = CollisionPrimitiveGeometry.PointSegmentDistance(verticesLocal[i], headLocal, tailLocal, out var t);
            radial.Add(d);
            tMin = MathF.Min(tMin, t);
            tMax = MathF.Max(tMax, t);
            var bin = Math.Clamp((int)MathF.Floor(Math.Clamp(t, 0f, 1f) * 10f), 0, 9);
            if (d > bins[bin])
            {
                bins[bin] = d;
            }
        }

        radial.Sort();
        var effectiveRadius = CollisionPrimitiveGeometry.Quantile(radial, options.CapsulePercentile) + options.CapsuleMarginM;
        var thickness = options.ThicknessM;
        var radius = MathF.Max(effectiveRadius - thickness, 0.001f);
        var primitive = new CollisionProfilePrimitive
        {
            Id = id,
            Region = region,
            Kind = CollisionProfileSchema.CapsuleKind,
            Bone = bone,
            TailBone = tailBone,
            Head = ToArray(headLocal),
            Tail = ToArray(tailLocal),
            HeadFraction = headFraction,
            Radius = radius,
            Thickness = thickness,
        };

        EvaluateCoverage(primitive, verticesLocal, out var coverRadius, out var coverEffective, out var overMedian, out var overMax, out var fitError);
        primitive.Derivation = new CollisionPrimitiveDerivation
        {
            DominantVertices = verticesLocal.Count,
            RadialP50 = CollisionPrimitiveGeometry.Quantile(radial, 0.50),
            RadialP95 = CollisionPrimitiveGeometry.Quantile(radial, 0.95),
            RadialMax = radial.Count > 0 ? radial[radial.Count - 1] : 0f,
            TBinsWorst = bins,
            CoverRadius = coverRadius,
            CoverEffective = coverEffective,
            OverCoverMedian = overMedian,
            OverCoverMax = overMax,
            FitErrorM = fitError,
            UnderCoverMaxM = fitError,
            Percentile = (float)options.CapsulePercentile,
            MarginM = options.CapsuleMarginM,
            ThicknessM = thickness,
            Note = string.Format(System.Globalization.CultureInfo.InvariantCulture, "radial distance to the full bone segment (t {0:0.00}..{1:0.00}); radius sized on the capsule segments after headFraction", tMin, tMax),
        };
        return primitive;
    }

    /// <summary>
    /// Fits an oriented box to a vertex cloud in the bone's local rest frame: the orientation is
    /// the principal-axis frame of the cloud, the centre is the midpoint of each axis' bounded
    /// projection, and the half extents bound <see cref="CollisionFitOptions.BoxPercentile"/> of
    /// the cloud per axis. The box is symmetric about its centre; thickness expands the collision
    /// surface without changing the geometric half extents.
    /// </summary>
    public static CollisionProfilePrimitive FitBox(
        string id,
        string region,
        string bone,
        IReadOnlyList<Vector3> verticesLocal,
        CollisionFitOptions options,
        string? note = null)
    {
        if (verticesLocal.Count == 0)
        {
            throw new InvalidOperationException($"cannot fit box '{id}': no vertices");
        }

        var mean = Vector3.Zero;
        for (var i = 0; i < verticesLocal.Count; i++)
        {
            mean += verticesLocal[i];
        }

        mean /= verticesLocal.Count;
        var covariance = new double[3, 3];
        for (var i = 0; i < verticesLocal.Count; i++)
        {
            var d = verticesLocal[i] - mean;
            covariance[0, 0] += d.X * d.X;
            covariance[0, 1] += d.X * d.Y;
            covariance[0, 2] += d.X * d.Z;
            covariance[1, 1] += d.Y * d.Y;
            covariance[1, 2] += d.Y * d.Z;
            covariance[2, 2] += d.Z * d.Z;
        }

        covariance[1, 0] = covariance[0, 1];
        covariance[2, 0] = covariance[0, 2];
        covariance[2, 1] = covariance[1, 2];
        var axes = PrincipalAxes(covariance);
        var projections = new List<float>[3];
        for (var a = 0; a < 3; a++)
        {
            projections[a] = new List<float>(verticesLocal.Count);
            for (var i = 0; i < verticesLocal.Count; i++)
            {
                projections[a].Add(Vector3.Dot(verticesLocal[i] - mean, axes[a]));
            }

            projections[a].Sort();
        }

        var lowTail = (1.0 - options.BoxPercentile) * 0.5;
        var center = mean;
        var halfExtents = Vector3.Zero;
        for (var a = 0; a < 3; a++)
        {
            var lo = CollisionPrimitiveGeometry.Quantile(projections[a], lowTail);
            var hi = CollisionPrimitiveGeometry.Quantile(projections[a], 1.0 - lowTail);
            center += axes[a] * ((lo + hi) * 0.5f);
            var half = MathF.Max((hi - lo) * 0.5f, options.MinimumHalfExtentM);
            if (a == 0) halfExtents.X = half; else if (a == 1) halfExtents.Y = half; else halfExtents.Z = half;
        }

        var rotation = RotationFromAxes(axes[0], axes[1], axes[2]);
        var primitive = new CollisionProfilePrimitive
        {
            Id = id,
            Region = region,
            Kind = CollisionProfileSchema.BoxKind,
            Bone = bone,
            LocalCenter = ToArray(center),
            LocalHalfExtents = ToArray(halfExtents),
            LocalRotation = new[] { rotation.X, rotation.Y, rotation.Z, rotation.W },
            Thickness = options.ThicknessM,
        };
        EvaluateCoverage(primitive, verticesLocal, out var coverRadius, out var coverEffective, out var overMedian, out var overMax, out var fitError);
        primitive.Derivation = new CollisionPrimitiveDerivation
        {
            DominantVertices = verticesLocal.Count,
            CoverRadius = coverRadius,
            CoverEffective = coverEffective,
            OverCoverMedian = overMedian,
            OverCoverMax = overMax,
            FitErrorM = fitError,
            UnderCoverMaxM = fitError,
            Percentile = (float)options.BoxPercentile,
            MarginM = 0f,
            ThicknessM = options.ThicknessM,
            Note = note ?? "oriented box: principal axes of the vertex cloud, symmetric percentile bounds",
        };
        return primitive;
    }

    /// <summary>
    /// Optional convex hull primitive: the farthest-point sample of the cloud (extreme points),
    /// stored as hull vertices. Containment uses the supporting planes of the hull.
    /// </summary>
    public static CollisionProfilePrimitive FitConvexHull(
        string id,
        string region,
        string bone,
        IReadOnlyList<Vector3> verticesLocal,
        CollisionFitOptions options,
        string? note = null)
    {
        if (verticesLocal.Count < 4)
        {
            throw new InvalidOperationException($"cannot fit convex hull '{id}': fewer than 4 vertices");
        }

        var selected = new List<int>();
        var first = 0;
        for (var i = 1; i < verticesLocal.Count; i++)
        {
            if (verticesLocal[i].LengthSquared() > verticesLocal[first].LengthSquared())
            {
                first = i;
            }
        }

        selected.Add(first);
        var bestDistance = new float[verticesLocal.Count];
        Array.Fill(bestDistance, float.PositiveInfinity);
        while (selected.Count < Math.Min(options.HullPointCount, verticesLocal.Count))
        {
            var next = -1;
            var nextDistance = -1f;
            for (var i = 0; i < verticesLocal.Count; i++)
            {
                var d = Vector3.DistanceSquared(verticesLocal[i], verticesLocal[selected[selected.Count - 1]]);
                if (d < bestDistance[i])
                {
                    bestDistance[i] = d;
                }

                if (bestDistance[i] > nextDistance)
                {
                    nextDistance = bestDistance[i];
                    next = i;
                }
            }

            if (next < 0)
            {
                break;
            }

            selected.Add(next);
        }

        var hullVertices = new List<float[]>(selected.Count);
        foreach (var index in selected)
        {
            hullVertices.Add(ToArray(verticesLocal[index]));
        }

        var primitive = new CollisionProfilePrimitive
        {
            Id = id,
            Region = region,
            Kind = CollisionProfileSchema.ConvexHullKind,
            Bone = bone,
            ConvexHullVertices = hullVertices,
            Thickness = options.ThicknessM,
        };
        EvaluateCoverage(primitive, verticesLocal, out var coverRadius, out var coverEffective, out var overMedian, out var overMax, out var fitError);
        primitive.Derivation = new CollisionPrimitiveDerivation
        {
            DominantVertices = verticesLocal.Count,
            CoverRadius = coverRadius,
            CoverEffective = coverEffective,
            OverCoverMedian = overMedian,
            OverCoverMax = overMax,
            FitErrorM = fitError,
            UnderCoverMaxM = fitError,
            ThicknessM = options.ThicknessM,
            Note = note ?? "convex hull of the farthest-point extreme vertices",
        };
        return primitive;
    }

    /// <summary>Coverage and fitting error of one primitive over a bone-local vertex cloud.</summary>
    public static void EvaluateCoverage(
        CollisionProfilePrimitive primitive,
        IReadOnlyList<Vector3> verticesLocal,
        out float coverRadius,
        out float coverEffective,
        out float overCoverMedian,
        out float overCoverMax,
        out float fitError)
    {
        var insideRadius = 0;
        var insideEffective = 0;
        var depths = new List<float>(verticesLocal.Count);
        var error = 0f;
        for (var i = 0; i < verticesLocal.Count; i++)
        {
            var p = verticesLocal[i];
            var dRadius = CollisionPrimitiveGeometry.SignedDistance(primitive, p, false);
            var dEffective = CollisionPrimitiveGeometry.SignedDistance(primitive, p, true);
            if (dRadius <= 0f)
            {
                insideRadius++;
            }

            if (dEffective <= 0f)
            {
                insideEffective++;
                depths.Add(-dEffective);
            }
            else
            {
                error = MathF.Max(error, dEffective);
            }
        }

        var count = verticesLocal.Count;
        coverRadius = count > 0 ? (float)insideRadius / count : 0f;
        coverEffective = count > 0 ? (float)insideEffective / count : 0f;
        depths.Sort();
        overCoverMedian = depths.Count > 0 ? CollisionPrimitiveGeometry.Quantile(depths, 0.5) : 0f;
        overCoverMax = depths.Count > 0 ? depths[depths.Count - 1] : 0f;
        fitError = error;
    }

    /// <summary>Principal axes of a symmetric 3x3 covariance matrix, sorted by descending eigenvalue.</summary>
    private static Vector3[] PrincipalAxes(double[,] covariance)
    {
        var a = (double[,])covariance.Clone();
        var v = new double[3, 3];
        for (var i = 0; i < 3; i++)
        {
            v[i, i] = 1.0;
        }

        for (var iteration = 0; iteration < 64; iteration++)
        {
            var p = 0;
            var q = 1;
            var largest = Math.Abs(a[0, 1]);
            if (Math.Abs(a[0, 2]) > largest) { largest = Math.Abs(a[0, 2]); p = 0; q = 2; }
            if (Math.Abs(a[1, 2]) > largest) { largest = Math.Abs(a[1, 2]); p = 1; q = 2; }
            if (largest < 1e-18)
            {
                break;
            }

            var theta = 0.5 * Math.Atan2(2.0 * a[p, q], a[q, q] - a[p, p]);
            var c = Math.Cos(theta);
            var s = Math.Sin(theta);
            var app = a[p, p];
            var aqq = a[q, q];
            var apq = a[p, q];
            a[p, p] = c * c * app - 2.0 * s * c * apq + s * s * aqq;
            a[q, q] = s * s * app + 2.0 * s * c * apq + c * c * aqq;
            a[p, q] = 0.0;
            a[q, p] = 0.0;
            for (var k = 0; k < 3; k++)
            {
                if (k != p && k != q)
                {
                    var akp = a[k, p];
                    var akq = a[k, q];
                    a[k, p] = c * akp - s * akq;
                    a[p, k] = a[k, p];
                    a[k, q] = s * akp + c * akq;
                    a[q, k] = a[k, q];
                }

                var vkp = v[k, p];
                var vkq = v[k, q];
                v[k, p] = c * vkp - s * vkq;
                v[k, q] = s * vkp + c * vkq;
            }
        }

        var order = new[] { 0, 1, 2 };
        Array.Sort(order, (x, y) => a[y, y].CompareTo(a[x, x]));
        var axes = new Vector3[3];
        for (var i = 0; i < 3; i++)
        {
            var col = order[i];
            var axis = new Vector3((float)v[0, col], (float)v[1, col], (float)v[2, col]);
            axes[i] = axis.LengthSquared() > 1e-12f ? Vector3.Normalize(axis) : Vector3.UnitY;
        }

        if (Vector3.Dot(Vector3.Cross(axes[0], axes[1]), axes[2]) < 0f)
        {
            axes[2] = -axes[2];
        }

        return axes;
    }

    /// <summary>Quaternion of the rotation whose matrix columns are the three (right-handed) axes.</summary>
    private static Quaternion RotationFromAxes(Vector3 x, Vector3 y, Vector3 z)
    {
        var matrix = new Matrix4x4(
            x.X, y.X, z.X, 0f,
            x.Y, y.Y, z.Y, 0f,
            x.Z, y.Z, z.Z, 0f,
            0f, 0f, 0f, 1f);
        return Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(matrix));
    }

    private static float[] ToArray(Vector3 v) => new[] { v.X, v.Y, v.Z };
}
