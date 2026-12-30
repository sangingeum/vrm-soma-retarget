using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using VrmSomaRetarget.Collision;
using VrmSomaRetarget.Vrm;

namespace CollisionProfileTool;

internal static class Program
{
    private static readonly (string Name, string RelativePath)[] Fixtures =
    {
        ("humanis-default", "fixtures/humanis-default/humanis-default.vrm"),
        ("Seed-san", "fixtures/Seed-san/Seed-san.vrm"),
        ("Sakurada_Fumiriya", "fixtures/Sakurada_Fumiriya/Sakurada_Fumiriya.vrm"),
    };

    public static int Main(string[] args)
    {
        try
        {
            var options = ParseArguments(args);
            if (options.ShowHelp)
            {
                PrintUsage(Console.Out);
                return 0;
            }
            if (options.ProbePelvis)
            {
                if (string.IsNullOrEmpty(options.VrmPath))
                {
                    Console.Error.WriteLine("usage: collision-profile --vrm <file.vrm> [--fixture <name>] --probe-pelvis");
                    return 2;
                }

                var probeVrm = VrmFile.Load(options.VrmPath);
                var probeMesh = probeVrm.ReadBodyMesh();
                PelvisEnvelopeProbe.Run(probeVrm, probeMesh, options.Fixture ?? Path.GetFileNameWithoutExtension(options.VrmPath));
                return 0;
            }

            if (options.BatchRoot != null)
            {
                return RunBatch(options);
            }

            if (string.IsNullOrEmpty(options.VrmPath) || string.IsNullOrEmpty(options.OutputPath))
            {
                Console.Error.WriteLine("usage: collision-profile --vrm <file.vrm> --fixture <name> --out <profile.json> [--report <report.json>] [--hull]");
                Console.Error.WriteLine("   or: collision-profile --batch <repo-root> --report <report.json> [--hull]");
                return 2;
            }

            var result = Generate(options.VrmPath, options.Fixture ?? Path.GetFileNameWithoutExtension(options.VrmPath), options.FitOptions, options.EmitHull, null, options.PelvisEnvelopeBox);
            result.Document.Save(options.OutputPath);
            Console.WriteLine(result.Summary);
            if (!string.IsNullOrEmpty(options.ReportPath))
            {
                WriteReport(options.ReportPath, new[] { result });
            }

            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine("collision-profile failed: " + exception.Message);
            return 1;
        }
    }

    private static int RunBatch(CommandOptions options)
    {
        var results = new List<GenerationResult>();
        foreach (var fixture in Fixtures)
        {
            var vrmPath = Path.Combine(options.BatchRoot!, fixture.RelativePath);
            var profilePath = Path.Combine(options.BatchRoot!, "fixtures", fixture.Name, fixture.Name + ".collision-profile.json");
            var result = Generate(vrmPath, fixture.Name, options.FitOptions, options.EmitHull, options.BatchRoot, options.PelvisEnvelopeBox);
            result.Document.Save(profilePath);
            result.OutputPath = "fixtures/" + fixture.Name + "/" + fixture.Name + ".collision-profile.json";
            results.Add(result);
            Console.WriteLine(result.Summary);
        }

        if (!string.IsNullOrEmpty(options.ReportPath))
        {
            WriteReport(options.ReportPath, results);
        }

        return 0;
    }

    private sealed class CommandOptions
    {
        public string? VrmPath;
        public string? Fixture;
        public string? OutputPath;
        public string? ReportPath;
        public string? BatchRoot;
        public bool EmitHull;
        public bool ProbePelvis;
        public bool PelvisEnvelopeBox;
        public bool ShowHelp;
        public CollisionFitOptions FitOptions = new();
    }

    private static void PrintUsage(TextWriter output)
    {
        output.WriteLine("usage: collision-profile --vrm <file.vrm> --fixture <name> --out <profile.json> [--report <report.json>] [--hull] [--pelvis-envelope-box]");
        output.WriteLine("   or: collision-profile --batch <repo-root> --report <report.json> [--hull] [--pelvis-envelope-box]");
        output.WriteLine("   or: collision-profile --vrm <file.vrm> [--fixture <name>] --probe-pelvis");
    }

    private sealed class GenerationResult
    {
        public CollisionProfileDocument Document = new();
        public string Fixture = string.Empty;
        public string VrmVersion = string.Empty;
        public List<string> LimbExtents = new();
        public List<string> ProfileSummaries = new();
        public string Summary = string.Empty;
        public string OutputPath = string.Empty;
    }

    private static CommandOptions ParseArguments(string[] args)
    {
        var options = new CommandOptions();
        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            string? Next() => i + 1 < args.Length ? args[++i] : null;
            switch (arg)
            {
                case "-h":
                case "--help": options.ShowHelp = true; break;
                case "--vrm": options.VrmPath = Next(); break;
                case "--fixture": options.Fixture = Next(); break;
                case "--out": options.OutputPath = Next(); break;
                case "--report": options.ReportPath = Next(); break;
                case "--batch": options.BatchRoot = Next(); break;
                case "--hull": options.EmitHull = true; break;
                case "--probe-pelvis": options.ProbePelvis = true; break;
                case "--pelvis-envelope-box": options.PelvisEnvelopeBox = true; break;
                case "--capsule-percentile": options.FitOptions.CapsulePercentile = double.Parse(Next() ?? "1", System.Globalization.CultureInfo.InvariantCulture); break;
                case "--capsule-margin": options.FitOptions.CapsuleMarginM = float.Parse(Next() ?? "0.003", System.Globalization.CultureInfo.InvariantCulture); break;
                case "--thickness": options.FitOptions.ThicknessM = float.Parse(Next() ?? "0.002", System.Globalization.CultureInfo.InvariantCulture); break;
                case "--box-percentile": options.FitOptions.BoxPercentile = double.Parse(Next() ?? "0.95", System.Globalization.CultureInfo.InvariantCulture); break;
                default: throw new ArgumentException("unknown argument '" + arg + "'");
            }
        }

        return options;
    }

    private static void WriteReport(string path, IReadOnlyList<GenerationResult> results)
    {
        var report = new Dictionary<string, object?>
        {
            ["schema"] = "collision-profile-fitting-report/1",
            ["characters"] = results.Select(r => new Dictionary<string, object?>
            {
                ["fixture"] = r.Fixture,
                ["output"] = r.OutputPath,
                ["vrmVersion"] = r.VrmVersion,
                ["character"] = r.Document.Character,
                ["coverage"] = r.Document.Coverage,
                ["limbExtents"] = r.LimbExtents,
                ["primitives"] = r.Document.Primitives.Select(p => new Dictionary<string, object?>
                {
                    ["id"] = p.Id,
                    ["region"] = p.Region,
                    ["kind"] = p.Kind,
                    ["bone"] = p.Bone,
                    ["tailBone"] = p.TailBone,
                    ["head"] = p.Head,
                    ["tail"] = p.Tail,
                    ["headFraction"] = p.HeadFraction,
                    ["radius"] = p.Radius,
                    ["localCenter"] = p.LocalCenter,
                    ["localHalfExtents"] = p.LocalHalfExtents,
                    ["localRotation"] = p.LocalRotation,
                    ["thickness"] = p.Thickness,
                    ["derivation"] = p.Derivation,
                }).ToList(),
            }).ToList(),
        };
        var directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(path, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }) + "\n");
    }

    private static GenerationResult Generate(string vrmPath, string fixture, CollisionFitOptions fit, bool emitHull, string? repoRoot = null, bool emitPelvisEnvelopeBox = false)
    {
        var vrm = VrmFile.Load(vrmPath);
        var mesh = vrm.ReadBodyMesh();
        var result = new GenerationResult { Fixture = fixture, VrmVersion = vrm.Version };
        var document = result.Document;
        document.Character.Fixture = fixture;
        var fullPath = Path.GetFullPath(vrmPath);
        var source = fullPath;
        if (repoRoot != null)
        {
            source = Path.GetRelativePath(repoRoot, fullPath).Replace('\\', '/');
        }
        else
        {
            var marker = fullPath.IndexOf("/fixtures/", StringComparison.Ordinal);
            if (marker >= 0)
            {
                source = "fixtures/" + fullPath.Substring(marker + 10).Replace('\\', '/');
            }
        }

        document.Character.Source = source;
        document.Character.Mesh = new CollisionProfileMesh
        {
            Vertices = mesh.VertexCount,
            Triangles = mesh.Triangles,
            SkirtTrianglesRemoved = mesh.SkirtTrianglesRemoved,
            WeldCellM = 0.0001f,
            Sha256 = mesh.Sha256,
        };

        var byNode = new Dictionary<int, List<int>>();
        for (var v = 0; v < mesh.VertexCount; v++)
        {
            var dominant = mesh.DominantNode[v];
            if (dominant >= 0)
            {
                if (!byNode.TryGetValue(dominant, out var list))
                {
                    list = new List<int>();
                    byNode[dominant] = list;
                }

                list.Add(v);
            }
        }

        var nonSkinTotal = 0;
        for (var v = 0; v < mesh.VertexCount; v++)
        {
            if (!mesh.IsSkin[v]) nonSkinTotal++;
        }

        // --- limb capsules (all bones listed in the profile scope) ---
        var limbs = new (string Bone, string Tail, string Region, float HeadFraction)[]
        {
            ("leftUpperLeg", "leftLowerLeg", "upperLeg", 0.12f),
            ("rightUpperLeg", "rightLowerLeg", "upperLeg", 0.12f),
            ("leftLowerLeg", "leftFoot", "lowerLeg", 0f),
            ("rightLowerLeg", "rightFoot", "lowerLeg", 0f),
            ("leftUpperArm", "leftLowerArm", "upperArm", 0f),
            ("rightUpperArm", "rightLowerArm", "upperArm", 0f),
            ("leftLowerArm", "leftHand", "lowerArm", 0f),
            ("rightLowerArm", "rightHand", "lowerArm", 0f),
        };
        foreach (var limb in limbs)
        {
            var boneIndex = vrm.BoneNode(limb.Bone);
            var tailIndex = vrm.BoneNode(limb.Tail);
            if (boneIndex < 0 || tailIndex < 0 || !byNode.TryGetValue(boneIndex, out var vertexList))
            {
                continue;
            }

            var boneNode = vrm.Nodes[boneIndex];
            var tailNode = vrm.Nodes[tailIndex];
            var verticesLocal = vertexList.Select(v => ToLocal(boneNode, mesh.VertexWorld[v])).ToList();
            var tailLocal = ToLocal(boneNode, tailNode.WorldPosition);
            var primitive = CollisionProfileFitter.FitCapsule(limb.Bone, limb.Region, limb.Bone, limb.Tail, verticesLocal, Vector3.Zero, tailLocal, limb.HeadFraction, fit);
            document.Primitives.Add(primitive);
            result.ProfileSummaries.Add(SummaryLine(primitive));
        }

        // --- pelvis: the narrow band box and the two lateral lobe boxes (all on hips) ---
        var hipsIndex = vrm.BoneNode("hips");
        var leftHipIndex = vrm.BoneNode("leftUpperLeg");
        var rightHipIndex = vrm.BoneNode("rightUpperLeg");
        if (hipsIndex >= 0 && leftHipIndex >= 0 && rightHipIndex >= 0 && byNode.TryGetValue(hipsIndex, out var hipsVerts))
        {
            var hipsNode = vrm.Nodes[hipsIndex];
            var leftHipLocal = ToLocal(hipsNode, vrm.Nodes[leftHipIndex].WorldPosition);
            var rightHipLocal = ToLocal(hipsNode, vrm.Nodes[rightHipIndex].WorldPosition);
            var separation = Vector3.Distance(leftHipLocal, rightHipLocal);
            var lateral = separation > 1e-6f ? Vector3.Normalize(leftHipLocal - rightHipLocal) : Vector3.UnitX;
            var hipMid = (leftHipLocal + rightHipLocal) * 0.5f;
            var band = new List<Vector3>();
            var leftLobe = new List<Vector3>();
            var rightLobe = new List<Vector3>();
            var bandAll = 0;
            foreach (var v in hipsVerts)
            {
                var local = ToLocal(hipsNode, mesh.VertexWorld[v]);
                var lateralOffset = Vector3.Dot(local - hipMid, lateral);
                if (MathF.Abs(lateralOffset) <= 0.5f * separation)
                {
                    bandAll++;
                    if (mesh.IsSkin[v]) band.Add(local);
                }
                else if (mesh.IsSkin[v])
                {
                    if (lateralOffset > 0f) leftLobe.Add(local);
                    else rightLobe.Add(local);
                }
            }

            if (band.Count >= 8)
            {
                var note = string.Format(System.Globalization.CultureInfo.InvariantCulture, "pelvis band: Hips-dominant skin vertices within half the hip-joint separation ({0:0.000} m) of the midline; {1} band vertices in the whole body mesh ({2} skin), hip-joint separation {3:0.000} m", separation, bandAll, band.Count, separation);
                var hipsBox = CollisionProfileFitter.FitBox("hips_box", "pelvis", "hips", band, fit, note);
                ApplyFalseCollision(hipsBox, hipsNode, mesh);
                document.Primitives.Add(hipsBox);
                result.ProfileSummaries.Add(SummaryLine(hipsBox));
            }

            AddLobeBox(document, result, "hips_lateral_left", "hips", hipsNode, leftLobe, mesh, fit, "lateral pelvis lobe on the left side of the midline (Hips-dominant skin vertices outside the central band)");
            AddLobeBox(document, result, "hips_lateral_right", "hips", hipsNode, rightLobe, mesh, fit, "lateral pelvis lobe on the right side of the midline (Hips-dominant skin vertices outside the central band)");

            if (emitHull && band.Count >= 4)
            {
                var hull = CollisionProfileFitter.FitConvexHull("pelvis_hull", "pelvis", "hips", band, fit, "convex hull of the pelvis band skin vertices (optional)");
                ApplyFalseCollision(hull, hipsNode, mesh);
                document.Primitives.Add(hull);
                result.ProfileSummaries.Add(SummaryLine(hull));
            }

            if (emitPelvisEnvelopeBox)
            {
                var envelope = new List<Vector3>();
                foreach (var v in hipsVerts)
                {
                    if (mesh.IsSkin[v])
                    {
                        envelope.Add(ToLocal(hipsNode, mesh.VertexWorld[v]));
                    }
                }

                if (envelope.Count >= 8)
                {
                    var note = string.Format(System.Globalization.CultureInfo.InvariantCulture, "pelvis/hip skin envelope: all {0} Hips-dominant skin vertices (central band and both lateral lobes together); principal-axis box at the {1:0.00} quantile per axis", envelope.Count, fit.BoxPercentile);
                    var envelopeBox = CollisionProfileFitter.FitBox("hips_pelvis_envelope_box", "pelvis", "hips", envelope, fit, note);
                    ApplyFalseCollision(envelopeBox, hipsNode, mesh);
                    document.Primitives.Add(envelopeBox);
                    result.ProfileSummaries.Add(SummaryLine(envelopeBox));
                }
            }
        }

        // --- torso: per-bone boxes fitted to body-skin vertices only (the open blouse is left out) ---
        var spineIndex = vrm.BoneNode("spine");
        if (spineIndex >= 0 && byNode.TryGetValue(spineIndex, out var spineVerts))
        {
            var spineNode = vrm.Nodes[spineIndex];
            var verts = spineVerts.Where(v => mesh.IsSkin[v]).Select(v => ToLocal(spineNode, mesh.VertexWorld[v])).ToList();
            if (verts.Count >= 8)
            {
                var box = CollisionProfileFitter.FitBox("spine_box", "torso", "spine", verts, fit, "spine dominant body-skin vertices (non-skin cloth and hair excluded)");
                ApplyFalseCollision(box, spineNode, mesh);
                document.Primitives.Add(box);
                result.ProfileSummaries.Add(SummaryLine(box));
            }
        }

        var chestIndex = vrm.FindBoneNode("chest", "upperChest") ?? -1;
        var upperChestIndex = vrm.BoneNode("upperChest");
        if (chestIndex >= 0)
        {
            var chestNode = vrm.Nodes[chestIndex];
            var chestVerts = new List<Vector3>();
            foreach (var nodeIndex in new[] { chestIndex })
            {
                if (nodeIndex < 0 || !byNode.TryGetValue(nodeIndex, out var list)) continue;
                foreach (var v in list)
                {
                    if (mesh.IsSkin[v]) chestVerts.Add(ToLocal(chestNode, mesh.VertexWorld[v]));
                }
            }

            if (chestVerts.Count >= 8)
            {
                var chestKey = chestIndex == upperChestIndex ? "upperChest" : "chest";
                var box = CollisionProfileFitter.FitBox("chest_box", "torso", chestKey, chestVerts, fit, "chest dominant body-skin vertices (non-skin cloth and hair excluded)");
                ApplyFalseCollision(box, chestNode, mesh);
                document.Primitives.Add(box);
                result.ProfileSummaries.Add(SummaryLine(box));
                if (emitHull && chestVerts.Count >= 4)
                {
                    var hull = CollisionProfileFitter.FitConvexHull("chest_hull", "torso", chestKey, chestVerts, fit, "convex hull of the chest body-skin vertices (optional)");
                    ApplyFalseCollision(hull, chestNode, mesh);
                    document.Primitives.Add(hull);
                    result.ProfileSummaries.Add(SummaryLine(hull));
                }
            }
        }

        if (upperChestIndex >= 0 && upperChestIndex != chestIndex && byNode.TryGetValue(upperChestIndex, out var upperChestList))
        {
            var upperNode = vrm.Nodes[upperChestIndex];
            var upperVerts = upperChestList.Where(v => mesh.IsSkin[v]).Select(v => ToLocal(upperNode, mesh.VertexWorld[v])).ToList();
            if (upperVerts.Count >= 8)
            {
                var upperBox = CollisionProfileFitter.FitBox("upper_chest_box", "torso", "upperChest", upperVerts, fit, "upper chest dominant body-skin vertices (non-skin cloth and hair excluded)");
                ApplyFalseCollision(upperBox, upperNode, mesh);
                document.Primitives.Add(upperBox);
                result.ProfileSummaries.Add(SummaryLine(upperBox));
            }
        }

        BuildCoverage(vrm, mesh, document);
        result.LimbExtents = MeasureExtents(vrm, mesh, byNode);
        result.Summary = string.Format(
            System.Globalization.CultureInfo.InvariantCulture,
            "PROFILE {0} ({1} VRM): {2} primitives; body mesh {3} verts / {4} tris (skirt {5} tris removed); regions: {6}; proxied coverage {7}/{8} effective, {9}/{10} radius",
            fixture,
            vrm.Version,
            document.Primitives.Count,
            mesh.VertexCount,
            mesh.Triangles,
            mesh.SkirtTrianglesRemoved,
            string.Join(", ", document.Coverage.ByRegion.Select(r => string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0} {1}/{2} ({3:0.0}%)", r.Region, r.InsideEffective, r.Vertices, r.Vertices > 0 ? 100f * r.InsideEffective / r.Vertices : 0f))),
            document.Coverage.InsideEffective,
            document.Coverage.ProxiedVertices,
            document.Coverage.InsideRadius,
            document.Coverage.ProxiedVertices);
        return result;
    }

    internal static Vector3 ToLocal(VrmNode node, Vector3 world)
    {
        var local = Vector3.Transform(world - node.WorldPosition, Quaternion.Conjugate(node.WorldRotation));
        var sx = MathF.Abs(node.WorldScale.X) > 1e-9f ? node.WorldScale.X : 1f;
        var sy = MathF.Abs(node.WorldScale.Y) > 1e-9f ? node.WorldScale.Y : 1f;
        var sz = MathF.Abs(node.WorldScale.Z) > 1e-9f ? node.WorldScale.Z : 1f;
        return new Vector3(local.X / sx, local.Y / sy, local.Z / sz);
    }

    private static void AddLobeBox(
        CollisionProfileDocument document,
        GenerationResult result,
        string id,
        string bone,
        VrmNode boneNode,
        List<Vector3> verticesLocal,
        BodyMeshData mesh,
        CollisionFitOptions fit,
        string note)
    {
        if (verticesLocal.Count < 8)
        {
            return;
        }

        var box = CollisionProfileFitter.FitBox(id, "pelvis", bone, verticesLocal, fit, note + " (" + verticesLocal.Count + " vertices)");
        ApplyFalseCollision(box, boneNode, mesh);
        document.Primitives.Add(box);
        result.ProfileSummaries.Add(SummaryLine(box));
    }

    private static void ApplyFalseCollision(CollisionProfilePrimitive primitive, VrmNode boneNode, BodyMeshData mesh)
    {
        var falseVertices = 0;
        var nonSkin = 0;
        for (var v = 0; v < mesh.VertexCount; v++)
        {
            if (mesh.IsSkin[v]) continue;
            nonSkin++;
            var local = ToLocal(boneNode, mesh.VertexWorld[v]);
            if (CollisionPrimitiveGeometry.SignedDistance(primitive, local, true) <= 0f)
            {
                falseVertices++;
            }
        }

        primitive.Derivation.FalseCollisionVertices = falseVertices;
        primitive.Derivation.FalseCollisionShare = nonSkin > 0 ? (float)falseVertices / nonSkin : 0f;
    }

    private static string SummaryLine(CollisionProfilePrimitive primitive)
    {
        var derivation = primitive.Derivation;
        if (primitive.Kind == CollisionProfileSchema.CapsuleKind)
        {
            return string.Format(
                System.Globalization.CultureInfo.InvariantCulture,
                "{0} [{1}/{2}] capsule r {3:0.000} t {4:0.000} eff {5:0.000} m; {6} verts; cover r {7:0.00} eff {8:0.00}; fitError {9:0.000} m; false {10}",
                primitive.Id, primitive.Region, primitive.Bone, primitive.Radius, primitive.Thickness, primitive.Radius + primitive.Thickness, derivation.DominantVertices, derivation.CoverRadius, derivation.CoverEffective, derivation.FitErrorM, derivation.FalseCollisionVertices);
        }

        if (primitive.Kind == CollisionProfileSchema.BoxKind)
        {
            var half = primitive.LocalHalfExtents ?? new float[3];
            var center = primitive.LocalCenter ?? new float[3];
            return string.Format(
                System.Globalization.CultureInfo.InvariantCulture,
                "{0} [{1}/{2}] box half {3:0.000}/{4:0.000}/{5:0.000} m center {6:0.000}/{7:0.000}/{8:0.000}; {9} verts; cover r {10:0.00} eff {11:0.00}; fitError {12:0.000} m; false {13} ({14:0.0}% of non-skin)",
                primitive.Id, primitive.Region, primitive.Bone, half[0], half[1], half[2], center[0], center[1], center[2], derivation.DominantVertices, derivation.CoverRadius, derivation.CoverEffective, derivation.FitErrorM, derivation.FalseCollisionVertices, 100f * derivation.FalseCollisionShare);
        }

        return string.Format(
            System.Globalization.CultureInfo.InvariantCulture,
            "{0} [{1}/{2}] convexHull {3} pts; {4} verts; cover r {5:0.00} eff {6:0.00}; fitError {7:0.000} m; false {8}",
            primitive.Id, primitive.Region, primitive.Bone, primitive.ConvexHullVertices?.Count ?? 0, derivation.DominantVertices, derivation.CoverRadius, derivation.CoverEffective, derivation.FitErrorM, derivation.FalseCollisionVertices);
    }

    private static void BuildCoverage(VrmFile vrm, BodyMeshData mesh, CollisionProfileDocument document)
    {
        var regions = new (string Region, string[] Bones)[]
        {
            ("pelvis", new[] { "hips" }),
            ("torso", new[] { "spine", "chest", "upperChest" }),
            ("upperArm", new[] { "leftUpperArm", "rightUpperArm" }),
            ("lowerArm", new[] { "leftLowerArm", "rightLowerArm" }),
            ("upperLeg", new[] { "leftUpperLeg", "rightUpperLeg" }),
            ("lowerLeg", new[] { "leftLowerLeg", "rightLowerLeg" }),
        };
        var coverage = new CollisionProfileCoverage();
        foreach (var region in regions)
        {
            var primitives = document.Primitives.Where(p => string.Equals(p.Region, region.Region, StringComparison.OrdinalIgnoreCase)).ToList();
            var vertices = new List<int>();
            for (var v = 0; v < mesh.VertexCount; v++)
            {
                if (vrm.NodeBone.TryGetValue(mesh.DominantNode[v], out var bone) && region.Bones.Contains(bone))
                {
                    vertices.Add(v);
                }
            }

            var insideRadius = 0;
            var insideEffective = 0;
            var fitError = 0f;
            foreach (var v in vertices)
            {
                var world = mesh.VertexWorld[v];
                var anyRadius = false;
                var anyEffective = false;
                var minEffective = float.PositiveInfinity;
                foreach (var primitive in primitives)
                {
                    var dRadius = PrimitiveDistance(vrm, primitive, world, false);
                    var dEffective = PrimitiveDistance(vrm, primitive, world, true);
                    if (dRadius <= 0f) anyRadius = true;
                    if (dEffective <= 0f) anyEffective = true;
                    if (dEffective < minEffective) minEffective = dEffective;
                }

                if (anyRadius) insideRadius++;
                if (anyEffective) insideEffective++;
                if (minEffective > fitError) fitError = minEffective;
            }

            coverage.ByRegion.Add(new CollisionRegionCoverage
            {
                Region = region.Region,
                Vertices = vertices.Count,
                InsideRadius = insideRadius,
                InsideEffective = insideEffective,
                FitErrorM = fitError,
            });
            coverage.ProxiedVertices += vertices.Count;
            coverage.InsideRadius += insideRadius;
            coverage.InsideEffective += insideEffective;
        }

        document.Coverage = coverage;
    }

    private static float PrimitiveDistance(VrmFile vrm, CollisionProfilePrimitive primitive, Vector3 worldPoint, bool effective)
    {
        var boneIndex = vrm.BoneNode(primitive.Bone);
        if (boneIndex < 0)
        {
            return float.PositiveInfinity;
        }

        var local = ToLocal(vrm.Nodes[boneIndex], worldPoint);
        return CollisionPrimitiveGeometry.SignedDistance(primitive, local, effective);
    }

    private static List<string> MeasureExtents(VrmFile vrm, BodyMeshData mesh, Dictionary<int, List<int>> byNode)
    {
        var specs = new (string Name, string Tail, float HeadFraction)[]
        {
            ("hips", "spine", 0f),
            ("leftUpperLeg", "leftLowerLeg", 0.12f),
            ("rightUpperLeg", "rightLowerLeg", 0.12f),
            ("leftLowerLeg", "leftFoot", 0f),
            ("rightLowerLeg", "rightFoot", 0f),
            ("leftUpperArm", "leftLowerArm", 0f),
            ("rightUpperArm", "rightLowerArm", 0f),
            ("leftLowerArm", "leftHand", 0f),
            ("rightLowerArm", "rightHand", 0f),
            ("leftHand", "leftMiddleProximal", 0f),
            ("rightHand", "rightMiddleProximal", 0f),
        };
        var lines = new List<string>();
        foreach (var spec in specs)
        {
            var boneIndex = vrm.BoneNode(spec.Name);
            if (boneIndex < 0 || !byNode.TryGetValue(boneIndex, out var vertexList)) continue;
            var boneNode = vrm.Nodes[boneIndex];
            var tailIndex = vrm.BoneNode(spec.Tail);
            Vector3 tailWorld;
            if (tailIndex >= 0)
            {
                tailWorld = vrm.Nodes[tailIndex].WorldPosition;
            }
            else if (spec.Name.EndsWith("Hand", StringComparison.Ordinal))
            {
                var forearmIndex = vrm.BoneNode("leftLowerArm");
                if (spec.Name.StartsWith("right", StringComparison.Ordinal)) forearmIndex = vrm.BoneNode("rightLowerArm");
                var forearm = forearmIndex >= 0 ? vrm.Nodes[forearmIndex].WorldPosition : boneNode.WorldPosition;
                var direction = boneNode.WorldPosition - forearm;
                if (direction.LengthSquared() < 1e-10f) direction = Vector3.UnitY;
                tailWorld = boneNode.WorldPosition + Vector3.Normalize(direction) * (0.30f * Vector3.Distance(boneNode.WorldPosition, forearm));
            }
            else
            {
                continue;
            }

            var head = boneNode.WorldPosition;
            var ab = tailWorld - head;
            var lengthSq = ab.LengthSquared();
            if (lengthSq < 1e-12f) continue;
            var radial = new List<float>();
            var tMin = float.PositiveInfinity;
            var tMax = float.NegativeInfinity;
            var maxHead = 0f;
            var maxCovered = 0f;
            var bins = new float[10];
            foreach (var v in vertexList)
            {
                var p = mesh.VertexWorld[v];
                var t = Vector3.Dot(p - head, ab) / lengthSq;
                var clamped = Math.Clamp(t, 0f, 1f);
                var r = Vector3.Distance(p, head + ab * clamped);
                radial.Add(r);
                tMin = MathF.Min(tMin, t);
                tMax = MathF.Max(tMax, t);
                if (t < spec.HeadFraction) maxHead = MathF.Max(maxHead, r);
                else maxCovered = MathF.Max(maxCovered, r);
                var bin = Math.Clamp((int)MathF.Floor(clamped * 10f), 0, 9);
                if (r > bins[bin]) bins[bin] = r;
            }

            radial.Sort();
            var median = radial[radial.Count / 2];
            var p95 = radial[Math.Clamp((int)MathF.Ceiling(0.95f * radial.Count) - 1, 0, radial.Count - 1)];
            var max = radial[radial.Count - 1];
            lines.Add(string.Format(
                System.Globalization.CultureInfo.InvariantCulture,
                "{0}: {1} verts, radial median {2:0.000} p95 {3:0.000} max {4:0.000} m (head t<{5:0.00}: {6:0.000}, covered {7:0.000}), t {8:0.00}..{9:0.00}, 0.1-t bins {10}",
                spec.Name, radial.Count, median, p95, max, spec.HeadFraction, maxHead, maxCovered, tMin, tMax,
                string.Join("/", bins.Select(b => b.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)))));
        }

        return lines;
    }
}
