using System.Globalization;
using System.Numerics;
using VrmSomaRetarget.Collision;

namespace CollisionProfileTool;

/// <summary>
/// Read-only rest-pose envelope probe for the pelvis/hip primitive candidate: prints the
/// Hips-dominant skin vertex cloud in the hips bone-local frame, its radial extents about the
/// vertical (hips -> spine) and lateral (hip joint to hip joint) segments and vertical slices.
/// Prints only; writes no profile.
/// </summary>
internal static class PelvisEnvelopeProbe
{
    public static void Run(VrmFile vrm, BodyMeshData mesh, string fixture)
    {
        var hipsIndex = vrm.BoneNode("hips");
        var leftLegIndex = vrm.BoneNode("leftUpperLeg");
        var rightLegIndex = vrm.BoneNode("rightUpperLeg");
        var spineIndex = vrm.BoneNode("spine");
        if (hipsIndex < 0 || leftLegIndex < 0 || rightLegIndex < 0)
        {
            Console.WriteLine("probe " + fixture + ": missing hips / upper leg bones");
            return;
        }

        var hipsNode = vrm.Nodes[hipsIndex];
        var leftHip = Program.ToLocal(hipsNode, vrm.Nodes[leftLegIndex].WorldPosition);
        var rightHip = Program.ToLocal(hipsNode, vrm.Nodes[rightLegIndex].WorldPosition);
        var spine = spineIndex >= 0 ? Program.ToLocal(hipsNode, vrm.Nodes[spineIndex].WorldPosition) : Vector3.UnitY * 0.1f;
        var separation = Vector3.Distance(leftHip, rightHip);
        var lateral = Vector3.Normalize(leftHip - rightHip);
        var hipMid = (leftHip + rightHip) * 0.5f;
        Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "probe {0}: hips-local: leftHip {1:0.000}/{2:0.000}/{3:0.000} rightHip {4:0.000}/{5:0.000}/{6:0.000} spine {7:0.000}/{8:0.000}/{9:0.000}; joint separation {10:0.000} m; lateral axis {11:0.000}/{12:0.000}/{13:0.000}", fixture, leftHip.X, leftHip.Y, leftHip.Z, rightHip.X, rightHip.Y, rightHip.Z, spine.X, spine.Y, spine.Z, separation, lateral.X, lateral.Y, lateral.Z));

        var all = new List<Vector3>();
        var skin = new List<Vector3>();
        for (var v = 0; v < mesh.VertexCount; v++)
        {
            if (mesh.DominantNode[v] != hipsIndex)
            {
                continue;
            }

            var local = Program.ToLocal(hipsNode, mesh.VertexWorld[v]);
            all.Add(local);
            if (mesh.IsSkin[v])
            {
                skin.Add(local);
            }
        }

        Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "probe {0}: Hips-dominant vertices {1}, skin {2}", fixture, all.Count, skin.Count));

        var up = spine.LengthSquared() > 1e-12f ? Vector3.Normalize(spine) : Vector3.UnitY;
        var forward = Vector3.Cross(up, lateral);
        if (forward.LengthSquared() > 1e-12f) forward = Vector3.Normalize(forward);

        PrintBounds(fixture, "all", all);
        PrintBounds(fixture, "skin", skin);
        PrintRadial(fixture, "vertical hips->spine", skin, Vector3.Zero, spine);
        PrintRadial(fixture, "lateral leftHip->rightHip", skin, leftHip, rightHip);

        // vertical slices along up, 0.02 m bins, over the skin cloud.
        var sMin = float.PositiveInfinity;
        var sMax = float.NegativeInfinity;
        foreach (var p in skin)
        {
            var s = Vector3.Dot(p, up);
            sMin = MathF.Min(sMin, s);
            sMax = MathF.Max(sMax, s);
        }

        Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "probe {0}: slices along up ({1:0.000}/{2:0.000}/{3:0.000}) from {4:0.000} to {5:0.000} m; columns: slice(c) count maxLat(|dot lat|) maxFwd dot(min..max) maxRadialUp maxRadialLateral minSignedHips095 maxSignedHips095", fixture, up.X, up.Y, up.Z, sMin, sMax));
        var slice = 0.02f;
        for (var c = MathF.Floor(sMin / slice) * slice; c < sMax + slice; c += slice)
        {
            var count = 0;
            var maxLat = 0f;
            var maxFwd = float.NegativeInfinity;
            var minFwd = float.PositiveInfinity;
            var maxRadialUp = 0f;
            var maxRadialLat = 0f;
            var maxCapsule = float.NegativeInfinity;
            var minCapsule = float.PositiveInfinity;
            foreach (var p in skin)
            {
                var s = Vector3.Dot(p, up);
                if (s < c || s >= c + slice)
                {
                    continue;
                }

                count++;
                maxLat = MathF.Max(maxLat, MathF.Abs(Vector3.Dot(p, lateral)));
                var f = Vector3.Dot(p, forward);
                maxFwd = MathF.Max(maxFwd, f);
                minFwd = MathF.Min(minFwd, f);
                maxRadialUp = MathF.Max(maxRadialUp, Vector3.Distance(p, up * s));
                maxRadialLat = MathF.Max(maxRadialLat, DistanceToSegment(p, leftHip, rightHip));
                var capsule = DistanceToSegment(p, Vector3.Zero, spine) - 0.095f;
                maxCapsule = MathF.Max(maxCapsule, capsule);
                minCapsule = MathF.Min(minCapsule, capsule);
            }

            if (count == 0)
            {
                continue;
            }

            Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "  {0,6:0.00} {1,3} lat {2:0.000} fwd {3:0.000}..{4:0.000} rUp {5:0.000} rLat {6:0.000} hips095 {7:0.000}..{8:0.000}", c, count, maxLat, minFwd, maxFwd, maxRadialUp, maxRadialLat, minCapsule, maxCapsule));
        }

        // coverage of a lateral capsule at several radii over the skin cloud.
        foreach (var r in new[] { 0.090f, 0.100f, 0.110f, 0.120f, 0.130f, 0.140f })
        {
            var inside = 0;
            var maxUnder = 0f;
            foreach (var p in skin)
            {
                var d = DistanceToSegment(p, leftHip, rightHip) - r;
                if (d <= 0f) inside++; else maxUnder = MathF.Max(maxUnder, d);
            }

            Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "probe {0}: lateral capsule radius {1:0.000} covers {2}/{3} skin vertices ({4:0.0}%), max outside {5:0.000} m", fixture, r, inside, skin.Count, 100f * inside / skin.Count, maxUnder));
        }
        var options = new CollisionFitOptions { CapsulePercentile = 0.95, CapsuleMarginM = 0.003f, ThicknessM = 0.002f, BoxPercentile = 0.95 };
        PrintCandidateFit("vertical capsule hips->spine p95 (258 skin)", CollisionProfileFitter.FitCapsule("probe", "pelvis", "hips", null, skin, Vector3.Zero, spine, 0f, options), Vector3.Zero, spine, 0.095f);
        PrintCandidateFit("lateral capsule leftHip->rightHip p95 (258 skin)", CollisionProfileFitter.FitCapsule("probe", "pelvis", "hips", null, skin, leftHip, rightHip, 0f, options), Vector3.Zero, spine, 0.095f);
        var hipBand = skin.Where(p => Vector3.Dot(p, up) >= -0.06f && Vector3.Dot(p, up) <= 0.06f).ToList();
        PrintCandidateFit("lateral capsule leftHip->rightHip p95 (hip band |s|<=0.06, n=" + hipBand.Count + ")", CollisionProfileFitter.FitCapsule("probe", "pelvis", "hips", null, hipBand, leftHip, rightHip, 0f, options), Vector3.Zero, spine, 0.095f);
        PrintCandidateFit("box p95 principal axes (258 skin)", CollisionProfileFitter.FitBox("probe", "pelvis", "hips", skin, options), Vector3.Zero, spine, 0.095f);
        var bandSkin = skin.Where(p => MathF.Abs(Vector3.Dot(p - hipMid, lateral)) <= 0.5f * separation).ToList();
        PrintCandidateFit("box p95 principal axes (pelvis band n=" + bandSkin.Count + ")", CollisionProfileFitter.FitBox("probe", "pelvis", "hips", bandSkin, options), Vector3.Zero, spine, 0.095f);
        var centroid = Vector3.Zero;
        foreach (var p in skin) centroid += p;
        centroid /= skin.Count;
        var sphereRadial = skin.Select(p => Vector3.Distance(p, centroid)).OrderBy(v => v).ToList();
        var sphereP95 = sphereRadial[Math.Clamp((int)Math.Ceiling(0.95 * sphereRadial.Count) - 1, 0, sphereRadial.Count - 1)];
        Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "probe {0}: skin centroid {1:0.000}/{2:0.000}/{3:0.000}; distance to centroid p50 {4:0.000} p95 {5:0.000} max {6:0.000} m", fixture, centroid.X, centroid.Y, centroid.Z, sphereRadial[sphereRadial.Count / 2], sphereP95, sphereRadial[^1]));
    }

    private static void PrintCandidateFit(string label, CollisionProfilePrimitive primitive, Vector3 baseHead, Vector3 baseTail, float baseRadius)
    {
        var d = primitive.Derivation;
        var text = primitive.Kind == CollisionProfileSchema.CapsuleKind
            ? string.Format(CultureInfo.InvariantCulture, "capsule head {0:0.000}/{1:0.000}/{2:0.000} tail {3:0.000}/{4:0.000}/{5:0.000} radius {6:0.000} thickness {7:0.000} effective {8:0.000}", primitive.Head![0], primitive.Head[1], primitive.Head[2], primitive.Tail![0], primitive.Tail[1], primitive.Tail[2], primitive.Radius, primitive.Thickness, primitive.Radius + primitive.Thickness)
            : string.Format(CultureInfo.InvariantCulture, "box center {0:0.000}/{1:0.000}/{2:0.000} half {3:0.000}/{4:0.000}/{5:0.000} rotation {6:0.000}/{7:0.000}/{8:0.000}/{9:0.000} thickness {10:0.000}", primitive.LocalCenter![0], primitive.LocalCenter[1], primitive.LocalCenter[2], primitive.LocalHalfExtents![0], primitive.LocalHalfExtents[1], primitive.LocalHalfExtents[2], primitive.LocalRotation![0], primitive.LocalRotation[1], primitive.LocalRotation[2], primitive.LocalRotation[3], primitive.Thickness);
        var gap = MinEffectiveGap(primitive, baseHead, baseTail, baseRadius);
        Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "probe {0}: CANDIDATE {1}: {2}; fit coverage radius {3:0.0}% effective {4:0.0}% fitError {5:0.000} m; min gap to hips capsule {6:0.000} m", "", label, text, 100f * d.CoverRadius, 100f * d.CoverEffective, d.FitErrorM, gap));
    }

    private static float MinEffectiveGap(CollisionProfilePrimitive primitive, Vector3 baseHead, Vector3 baseTail, float baseRadius)
    {
        var best = float.PositiveInfinity;
        if (primitive.Kind == CollisionProfileSchema.CapsuleKind)
        {
            var head = CollisionPrimitiveGeometry.ToVector3(primitive.Head);
            var tail = CollisionPrimitiveGeometry.ToVector3(primitive.Tail);
            if (primitive.HeadFraction > 0f && primitive.HeadFraction < 1f)
            {
                head = Vector3.Lerp(head, tail, primitive.HeadFraction);
            }

            for (var i = 0; i <= 64; i++)
            {
                var a = Vector3.Lerp(head, tail, i / 64f);
                var dist = CollisionPrimitiveGeometry.PointSegmentDistance(a, baseHead, baseTail, out _);
                var g = dist - (primitive.Radius + primitive.Thickness) - (baseRadius + 0.002f);
                if (g < best) best = g;
            }

            return best;
        }

        for (var s = 0; s <= 16; s++)
        {
            var point = Vector3.Lerp(baseHead, baseTail, s / 16f);
            var dd = CollisionPrimitiveGeometry.SignedDistance(primitive, point, true);
            var g = dd - (baseRadius + 0.002f);
            if (g < best) best = g;
        }

        return best;
    }

    private static float DistanceToSegment(Vector3 point, Vector3 a, Vector3 b)
    {
        var ab = b - a;
        var lengthSquared = ab.LengthSquared();
        if (lengthSquared < 1e-12f)
        {
            return Vector3.Distance(point, a);
        }

        var t = Math.Clamp(Vector3.Dot(point - a, ab) / lengthSquared, 0f, 1f);
        return Vector3.Distance(point, a + ab * t);
    }

    private static void PrintBounds(string fixture, string label, List<Vector3> points)
    {
        var xs = points.Select(p => p.X).OrderBy(v => v).ToList();
        var ys = points.Select(p => p.Y).OrderBy(v => v).ToList();
        var zs = points.Select(p => p.Z).OrderBy(v => v).ToList();
        var q = (List<float> s, double f) => s[Math.Clamp((int)Math.Ceiling(f * s.Count) - 1, 0, s.Count - 1)];
        Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "probe {0}: bounds {1} ({2}): x {3:0.000}..{4:0.000} (p50 {5:0.000}) y {6:0.000}..{7:0.000} (p50 {8:0.000}) z {9:0.000}..{10:0.000} (p50 {11:0.000})", fixture, label, points.Count, xs[0], xs[^1], q(xs, 0.5), ys[0], ys[^1], q(ys, 0.5), zs[0], zs[^1], q(zs, 0.5)));
    }

    private static void PrintRadial(string fixture, string label, List<Vector3> points, Vector3 a, Vector3 b)
    {
        var radial = new List<float>(points.Count);
        foreach (var p in points)
        {
            radial.Add(DistanceToSegment(p, a, b));
        }

        radial.Sort();
        var q = (double f) => radial[Math.Clamp((int)Math.Ceiling(f * radial.Count) - 1, 0, radial.Count - 1)];
        Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "probe {0}: radial about {1}: n {2} p50 {3:0.000} p90 {4:0.000} p95 {5:0.000} max {6:0.000} m", fixture, label, radial.Count, q(0.5), q(0.90), q(0.95), radial[^1]));
    }
}
