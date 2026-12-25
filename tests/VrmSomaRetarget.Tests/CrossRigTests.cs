using System.Globalization;
using System.Text;
using System.Text.Json;

namespace VrmSomaRetarget.Tests;

/// <summary>
/// The cross-rig validation matrix: every ordered pair of the seven fixtures (42 pairs) and the
/// seven self-pairs transfers a fixed deterministic pose set through the public path
/// VRM -> canonical -> SOMA tensor -> canonical -> target VRM, and asserts the measured bars:
/// world-delta rotation preservation (&lt;= 1e-3 deg) on every shared mapped joint, target
/// forward-kinematics consistency (&lt;= 1e-6 m), bone length preservation and root translation
/// scaling by the hip-height ratio (E19). Structural differences (mapped joint count, dropped
/// and folded joints, the Neck2 split angle and its 2L sin(alpha/2) bound) are recorded and not
/// failed. The gated <c>CrossRig_WriteReport_WhenRequested</c> writes the measured matrix as
/// Markdown; <c>docs/validation/cross-rig.md</c> is that output.
/// </summary>
public class CrossRigTests
{
    private static Skeleton Soma => SomaAdapter.Skeleton;

    private const double RotationBarDegrees = 1e-3;
    private const double PositionBarMetres = 1e-6;
    private const double BoneLengthBarRatio = 1e-5;
    private const double ScaleBar = 1e-6;
    private const int RandomPoseSeed = 20261225;

    private static readonly string[] FixtureFiles = TestRigs.AllFixtureFiles;

    /// <summary>Every ordered pair of distinct fixtures (7 * 6 = 42).</summary>
    public static IEnumerable<object[]> OrderedPairs()
    {
        foreach (var source in FixtureFiles)
        {
            foreach (var target in FixtureFiles)
            {
                if (!string.Equals(source, target, StringComparison.Ordinal))
                {
                    yield return new object[] { source, target };
                }
            }
        }
    }

    /// <summary>The seven self-pairs (one fixture used as both source and target).</summary>
    public static IEnumerable<object[]> SelfPairs()
        => FixtureFiles.Select(file => new object[] { file });

    [Theory]
    [MemberData(nameof(OrderedPairs))]
    public void CrossRig_Transfer_MeetsTheMeasurementBars(string sourceFile, string targetFile)
    {
        AssertPairBars(sourceFile, targetFile);
    }

    [Theory]
    [MemberData(nameof(SelfPairs))]
    public void CrossRig_SelfPair_MeetsTheMeasurementBars(string fixtureFile)
    {
        AssertPairBars(fixtureFile, fixtureFile);
    }

    /// <summary>
    /// Writes the measured matrix as Markdown to the path named by the VRM_WRITE_CROSS_RIG
    /// environment variable; does nothing when the variable is unset.
    /// </summary>
    [Fact]
    public void CrossRig_WriteReport_WhenRequested()
    {
        var path = Environment.GetEnvironmentVariable("VRM_WRITE_CROSS_RIG");
        if (string.IsNullOrEmpty(path))
        {
            return;
        }

        File.WriteAllText(path, BuildReportMarkdown());
    }

    private static void AssertPairBars(string sourceFile, string targetFile)
    {
        var row = MeasurePair(sourceFile, targetFile);
        var source = SkeletonOf(sourceFile);
        var target = SkeletonOf(targetFile);
        var label = row.Describe();

        Assert.True(row.MaxRotationDegrees <= RotationBarDegrees, "world-delta rotation bar: " + label);
        Assert.True(row.FkPositionMetres <= PositionBarMetres, "FK position consistency bar: " + label);
        Assert.True(row.BoneLengthDeviation <= BoneLengthBarRatio, "bone length preservation bar: " + label);
        Assert.True(row.RootDisplacementErrorMetres <= PositionBarMetres, "root translation scaling bar: " + label);
        AssertMath.ValueNear(target.HipHeight / source.HipHeight, row.RootScale, ScaleBar, "overall hip-height ratio: " + label);
        AssertMath.ValueNear(Soma.HipHeight / source.HipHeight, row.FromSourceToSomaScale, ScaleBar, "source -> SOMA root scale: " + label);
        AssertMath.ValueNear(target.HipHeight / Soma.HipHeight, row.FromSomaToTargetScale, ScaleBar, "SOMA -> target root scale: " + label);
        AssertMath.ValueNear(row.RootScale, row.FromSourceToSomaScale * row.FromSomaToTargetScale, ScaleBar, "product of the two leg scales: " + label);
        Assert.True(row.MappedJointCount > 0, "no shared mapped joints: " + label);
        var expectedMapped = HumanoidMapping.VrmVocabulary.Count(
            v => HumanoidMapping.TryGetSomaCounterpart(v, out _) && source.Has(v) && target.Has(v));
        Assert.Equal(expectedMapped, row.MappedJointCount);
    }

    private static PairMeasurement MeasurePair(string sourceFile, string targetFile)
    {
        var source = SkeletonOf(sourceFile);
        var target = SkeletonOf(targetFile);
        var pairs = SharedMappedPairs(source, target);
        var poses = PoseSet(source);

        var poseRows = new List<PoseMeasurement>();
        var diagnostics = new List<Diagnostic>();
        var seenDiagnostics = new HashSet<(string Code, HumanoidJoint? Joint, string Message)>();
        var maxRotation = -1.0;
        var worstRotationJoint = "-";
        double maxFkPosition = 0.0, maxBoneDeviation = 0.0, maxRootError = 0.0;
        double maxNeck2Angle = 0.0, maxNeck2Bound = 0.0;
        var sourceToSomaScale = 0f;
        var somaToTargetScale = 0f;
        var headLever = Soma.RestLocalPosition(Soma.IndexOf(HumanoidJoint.Head)).Length();

        foreach (var (poseName, sourcePose) in poses)
        {
            // Public path: VRM -> canonical -> SOMA tensor (positions + 6D rotations) -> canonical -> target VRM.
            var sourceDeltas = source.WorldDeltas(sourcePose);
            var toSoma = RetargetCore.Transfer(sourcePose, source, Soma);
            var somaPose = SomaAdapter.Encode(toSoma.Pose);
            var rotations6D = SomaAdapter.ToRotation6D(somaPose);
            var tensorPose = SomaAdapter.FromRotation6D(rotations6D, somaPose.Positions, out var tensorDiagnostics);
            var somaCanonical = SomaAdapter.Decode(tensorPose);
            var toTarget = RetargetCore.Transfer(somaCanonical, Soma, target);
            sourceToSomaScale = toSoma.RootScale;
            somaToTargetScale = toTarget.RootScale;

            foreach (var diagnostic in toSoma.Diagnostics.Concat(toTarget.Diagnostics).Concat(tensorDiagnostics))
            {
                if (seenDiagnostics.Add((diagnostic.Code, diagnostic.Joint, diagnostic.Message)))
                {
                    diagnostics.Add(diagnostic);
                }
            }

            var targetDeltas = target.WorldDeltas(toTarget.Pose);
            double poseMaxRotation = 0.0;
            string? poseWorstJoint = null;
            foreach (var (sourceSemantic, semantic) in pairs)
            {
                var angle = QuaternionMath.AngleBetweenDegrees(
                    sourceDeltas[source.IndexOf(sourceSemantic)], targetDeltas[target.IndexOf(semantic)]);
                if (poseWorstJoint is null || angle > poseMaxRotation)
                {
                    poseMaxRotation = angle;
                    poseWorstJoint = HumanoidMapping.VrmBoneName(semantic);
                }
            }

            var storedPositions = toTarget.Pose.JointPositions;
            Assert.NotNull(storedPositions);
            var freshPositions = target.JointPositions(toTarget.Pose);
            double poseFkPosition = 0.0;
            for (var i = 0; i < target.Count; i++)
            {
                poseFkPosition = Math.Max(poseFkPosition, Vector3.Distance(freshPositions[i], storedPositions![i]));
            }

            var poseBoneDeviation = ValidationMetrics.MaxBoneLengthDeviation(target, toTarget.Pose);

            var expectedDisplacement = (sourcePose.RootTranslation - source.RestPosition(source.RootIndex))
                * (target.HipHeight / source.HipHeight);
            var actualDisplacement = toTarget.Pose.RootTranslation - target.RestPosition(target.RootIndex);
            var poseRootError = (double)Vector3.Distance(expectedDisplacement, actualDisplacement);

            // The SOMA Neck2 joint carries the half-angle of the head's rest-normalized rotation:
            // measure it from the encoded SOMA pose and its 2 L sin(alpha / 2) lever bound.
            var somaDeltas = Soma.WorldDeltas(toSoma.Pose);
            var normalizedNeck2 = QuaternionMath.Multiply(
                QuaternionMath.Conjugate(somaDeltas[Soma.IndexOf(HumanoidJoint.Neck1)]),
                somaDeltas[Soma.IndexOf(HumanoidJoint.Neck2)]);
            var neck2Angle = QuaternionMath.AngleBetweenDegrees(normalizedNeck2, Quaternion.Identity);
            var neck2Bound = 2.0 * headLever * Math.Sin(neck2Angle * Math.PI / 180.0 / 2.0);

            poseRows.Add(new PoseMeasurement(
                poseName,
                poseMaxRotation,
                poseWorstJoint ?? "-",
                poseFkPosition,
                poseBoneDeviation,
                poseRootError,
                neck2Angle,
                neck2Bound));

            if (poseMaxRotation > maxRotation)
            {
                maxRotation = poseMaxRotation;
                worstRotationJoint = poseWorstJoint ?? "-";
            }

            maxFkPosition = Math.Max(maxFkPosition, poseFkPosition);
            maxBoneDeviation = Math.Max(maxBoneDeviation, poseBoneDeviation);
            maxRootError = Math.Max(maxRootError, poseRootError);
            maxNeck2Angle = Math.Max(maxNeck2Angle, neck2Angle);
            maxNeck2Bound = Math.Max(maxNeck2Bound, neck2Bound);
        }

        return new PairMeasurement(
            ShortName(sourceFile),
            ShortName(targetFile),
            maxRotation,
            worstRotationJoint,
            maxFkPosition,
            maxBoneDeviation,
            maxRootError,
            target.HipHeight / source.HipHeight,
            sourceToSomaScale,
            somaToTargetScale,
            pairs.Length,
            diagnostics.Count,
            DiagnosticJoints(diagnostics, DiagnosticCodes.DroppedJoint),
            DiagnosticJoints(diagnostics, DiagnosticCodes.FoldedJoint, SomaJointLabel),
            DiagnosticJoints(diagnostics, DiagnosticCodes.InterpolatedJoint),
            DiagnosticJoints(diagnostics, DiagnosticCodes.TargetOnlyJointAtRest),
            maxNeck2Angle,
            maxNeck2Bound,
            poseRows);
    }

    private static IReadOnlyList<(string Name, Pose Pose)> PoseSet(Skeleton source)
    {
        var random = new Random(RandomPoseSeed);
        var rotations = new Dictionary<HumanoidJoint, Quaternion>();
        foreach (var vrmSemantic in HumanoidMapping.VrmVocabulary)
        {
            if (!HumanoidMapping.TryGetSomaCounterpart(vrmSemantic, out _) || !source.Has(vrmSemantic))
            {
                continue;
            }

            rotations[vrmSemantic] = RandomRotations.Next(random);
        }

        var root = source.RestPosition(source.RootIndex) + new Vector3(0.12f, -0.02f, 0.08f);
        return new[]
        {
            ("worked", TestPoses.WorkedVrmPose(source)),
            ("moderate", TestPoses.ModerateVrmPose(source)),
            ("seeded random", source.PoseFromNormalizedRotations(rotations, root)),
        };
    }

    private static HumanoidJoint[] SharedMappedJoints(Skeleton source, Skeleton target)
        => HumanoidMapping.VrmVocabulary
            .Where(v => HumanoidMapping.TryGetSomaCounterpart(v, out _) && source.Has(v) && target.Has(v))
            .ToArray();

    /// <summary>
    /// The (source, target) VRM bone pairs whose world deltas the transfer preserves. A target
    /// with no <c>upperChest</c> carries the SOMA <c>Chest</c> delta on its <c>chest</c> bone and
    /// folds SOMA <c>Spine2</c> (the source <c>chest</c>) into that bone's local rotation, so the
    /// pair is source <c>upperChest</c> -&gt; target <c>chest</c>.
    /// </summary>
    private static (HumanoidJoint Source, HumanoidJoint Target)[] SharedMappedPairs(Skeleton source, Skeleton target)
    {
        var pairs = new List<(HumanoidJoint Source, HumanoidJoint Target)>();
        foreach (var semantic in HumanoidMapping.VrmVocabulary)
        {
            if (!HumanoidMapping.TryGetSomaCounterpart(semantic, out _) || !source.Has(semantic) || !target.Has(semantic))
            {
                continue;
            }

            if (semantic == HumanoidJoint.Chest && !target.Has(HumanoidJoint.UpperChest) && source.Has(HumanoidJoint.UpperChest))
            {
                pairs.Add((HumanoidJoint.UpperChest, HumanoidJoint.Chest));
                continue;
            }

            pairs.Add((semantic, semantic));
        }

        return pairs.ToArray();
    }

    private static IReadOnlyList<string> DiagnosticJoints(IReadOnlyList<Diagnostic> diagnostics, string code, Func<HumanoidJoint, string>? label = null)
        => diagnostics
            .Where(d => d.Code == code && d.Joint is not null)
            .Select(d => (label ?? JointLabel)(d.Joint!.Value))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

    private static string JointLabel(HumanoidJoint joint)
        => HumanoidMapping.IsVrmVocabulary(joint) ? HumanoidMapping.VrmBoneName(joint) : joint.ToString();

    private static string SomaJointLabel(HumanoidJoint joint)
        => HumanoidMapping.IsSomaJoint(joint) ? HumanoidMapping.SomaJointName(joint) : JointLabel(joint);

    private static string ShortName(string fixtureFile) => Path.GetFileNameWithoutExtension(fixtureFile);

    private static Skeleton SkeletonOf(string fixtureFile) => fixtureFile switch
    {
        "humanis-default.vrm" => TestRigs.DefaultSkeleton,
        "humanis-wick.vrm" => TestRigs.WickSkeleton,
        "VRM1_Constraint_Twist_Sample.vrm" => TestRigs.ConstraintTwistSkeleton,
        "Seed-san.vrm" => TestRigs.SeedSanSkeleton,
        "Sendagaya_Shibu.vrm" => TestRigs.ShibuSkeleton,
        "Sakurada_Fumiriya.vrm" => TestRigs.FumiriyaSkeleton,
        "Sendagaya_Shino.vrm" => TestRigs.ShinoSkeleton,
        _ => throw new ArgumentOutOfRangeException(nameof(fixtureFile), fixtureFile, "unknown fixture"),
    };

    private sealed record PoseMeasurement(
        string Pose,
        double MaxRotationDegrees,
        string WorstRotationJoint,
        double FkPositionMetres,
        double BoneLengthDeviation,
        double RootDisplacementErrorMetres,
        double Neck2SplitAngleDegrees,
        double Neck2BoundMetres);

    private sealed record PairMeasurement(
        string Source,
        string Target,
        double MaxRotationDegrees,
        string WorstRotationJoint,
        double FkPositionMetres,
        double BoneLengthDeviation,
        double RootDisplacementErrorMetres,
        double RootScale,
        double FromSourceToSomaScale,
        double FromSomaToTargetScale,
        int MappedJointCount,
        int DiagnosticsCount,
        IReadOnlyList<string> DroppedJoints,
        IReadOnlyList<string> FoldedJoints,
        IReadOnlyList<string> InterpolatedJoints,
        IReadOnlyList<string> TargetOnlyJoints,
        double Neck2SplitAngleDegrees,
        double Neck2BoundMetres,
        IReadOnlyList<PoseMeasurement> Poses)
    {
        public string Describe()
            => $"{Source} -> {Target}: rot {MaxRotationDegrees:0.####e+0} deg ({WorstRotationJoint}), "
             + $"FK pos {FkPositionMetres:0.####e+0} m, bone length {BoneLengthDeviation:0.####e+0}, "
             + $"root {RootDisplacementErrorMetres:0.####e+0} m, scale {RootScale:0.######}, "
             + $"mapped {MappedJointCount}, diagnostics {DiagnosticsCount}";
    }

    // ---- Measured report -------------------------------------------------------------

    private static string BuildReportMarkdown()
    {
        var rows = new List<PairMeasurement>();
        foreach (var source in FixtureFiles)
        {
            foreach (var target in FixtureFiles)
            {
                rows.Add(MeasurePair(source, target));
            }
        }

        var distinct = rows.Where(r => !string.Equals(r.Source, r.Target, StringComparison.Ordinal)).ToArray();
        var self = rows.Where(r => string.Equals(r.Source, r.Target, StringComparison.Ordinal)).ToArray();
        var builder = new StringBuilder();

        builder.AppendLine("# Cross-rig validation matrix");
        builder.AppendLine();
        builder.AppendLine("Measured by `tests/VrmSomaRetarget.Tests/CrossRigTests.cs` from the committed fixtures. Every");
        builder.AppendLine("ordered pair of the seven fixtures (42 distinct source → target pairs, plus the seven");
        builder.AppendLine("self-pairs) runs a fixed deterministic pose set through the public path: source VRM");
        builder.AppendLine("skeleton → canonical pose → `RetargetCore.Transfer` to SOMA → `SomaAdapter.Encode` (30");
        builder.AppendLine("positions and 30 global rotations) → `SomaAdapter.ToRotation6D` / `FromRotation6D` (the");
        builder.AppendLine("180-value SOMA tensor) → `SomaAdapter.Decode` → `RetargetCore.Transfer` to the target");
        builder.AppendLine("VRM skeleton.");
        builder.AppendLine();
        builder.AppendLine("The pose set of every source is three rest-normalized poses authored in VRM semantics:");
        builder.AppendLine("the worked arm pose (`TestPoses.WorkedVrmPose`, MATH-EVIDENCE Appendix C), the moderate full-body");
        builder.AppendLine("pose (`TestPoses.ModerateVrmPose`, root displacement (0.06, −0.03, 0.10) m) and a");
        builder.AppendLine("seeded random pose applied to every mapped joint the source has (`RandomRotations`, seed");
        builder.AppendLine("20261225, root displacement (0.12, −0.02, 0.08) m); joints a sparse fixture lacks stay at");
        builder.AppendLine("rest. The bars asserted on every pair are: world-delta rotation ≤ 1e-3° on every shared");
        builder.AppendLine("mapped joint; target FK consistency ≤ 1e-6 m; bone-length deviation ≤ 1e-5 (the float");
        builder.AppendLine("floor); root translation scaled by the hip-height ratio (E19) with the displacement error");
        builder.AppendLine("≤ 1e-6 m and each transfer leg's `RootScale` equal to its own hip-height ratio. Structural");
        builder.AppendLine("numbers are recorded, not asserted.");
        builder.AppendLine();
        builder.AppendLine("A target with no `upperChest` carries the SOMA `Chest` delta on its `chest` bone and folds");
        builder.AppendLine("SOMA `Spine2` into that bone's local rotation (MATH section 6.3 step 3): `Spine2` is the");
        builder.AppendLine("approximated joint, and a pair whose source has `upperChest` compares the target `chest`");
        builder.AppendLine("against the source `upperChest`.");
        builder.AppendLine();
        builder.AppendLine("These bars are regression tests for invertibility and consistency, not retarget accuracy:");
        builder.AppendLine("a rig whose rest arms hang 45° down passes them with an exact round trip. The source-relative");
        builder.AppendLine("metrics (segment direction error with a 6° bar, planted foot, sole, hand position) are in");
        builder.AppendLine("[source-metrics.md](source-metrics.md) (MATH section 11.7).");
        builder.AppendLine();

        builder.AppendLine("## Pair matrix [NUM]");
        builder.AppendLine();
        builder.AppendLine("| source | target | max rot err (°) | worst joint | max FK pos err (m) | max bone-length dev | scale | max root err (m) | mapped | diagnostics |");
        builder.AppendLine("| --- | --- | ---: | --- | ---: | ---: | ---: | ---: | ---: | ---: |");
        foreach (var row in distinct)
        {
            builder.AppendLine(MatrixRow(row));
        }

        builder.AppendLine();
        builder.AppendLine("All 42 distinct pairs and all 7 self-pairs meet every bar; each row is the maximum over the");
        builder.AppendLine("three poses.");
        builder.AppendLine();
        builder.AppendLine("Worst rows:");
        builder.AppendLine();
        var worstRotation = distinct.MaxBy(r => r.MaxRotationDegrees)!;
        var worstFk = distinct.MaxBy(r => r.FkPositionMetres)!;
        var worstBone = distinct.MaxBy(r => r.BoneLengthDeviation)!;
        var worstRoot = distinct.MaxBy(r => r.RootDisplacementErrorMetres)!;
        var smallestScale = distinct.MinBy(r => r.RootScale)!;
        var largestScale = distinct.MaxBy(r => r.RootScale)!;
        builder.AppendLine($"- Rotation: {E(worstRotation.MaxRotationDegrees)}° on {worstRotation.Source} → {worstRotation.Target} ({worstRotation.WorstRotationJoint}).");
        builder.AppendLine($"- FK position consistency: {E(worstFk.FkPositionMetres)} m on {worstFk.Source} → {worstFk.Target}.");
        builder.AppendLine($"- Bone-length deviation: {E(worstBone.BoneLengthDeviation)} on {worstBone.Source} → {worstBone.Target}.");
        builder.AppendLine($"- Root scaling: {E(worstRoot.RootDisplacementErrorMetres)} m on {worstRoot.Source} → {worstRoot.Target}.");
        builder.AppendLine($"- Root scale range: {F(smallestScale.RootScale)} ({smallestScale.Source} → {smallestScale.Target}) to {F(largestScale.RootScale)} ({largestScale.Source} → {largestScale.Target}).");
        builder.AppendLine();

        builder.AppendLine("### Self-pairs [NUM]");
        builder.AppendLine();
        builder.AppendLine("| fixture | max rot err (°) | max FK pos err (m) | max bone-length dev | scale | max root err (m) | mapped | diagnostics |");
        builder.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
        foreach (var row in self)
        {
            builder.AppendLine($"| {row.Source} | {E(row.MaxRotationDegrees)} | {E(row.FkPositionMetres)} | {E(row.BoneLengthDeviation)} | {F(row.RootScale)} | {E(row.RootDisplacementErrorMetres)} | {row.MappedJointCount} | {row.DiagnosticsCount} |");
        }

        builder.AppendLine();
        builder.AppendLine("## Structural differences [NUM]");
        builder.AppendLine();
        builder.AppendLine("Dropped joints are source joints with no target counterpart (non-chain bones such as the");
        builder.AppendLine("jaw and eyes); folded joints are torso/neck chain joints absorbed by the next mapped");
        builder.AppendLine("descendant (SOMA `Spine2` when the target has no `upperChest`); `Neck2` is interpolated in");
        builder.AppendLine("both legs. The Neck2 split angle α is the angle of the SOMA `Neck2` rest-normalized");
        builder.AppendLine("rotation (half of the head's rest-normalized rotation) at its largest over the pose set;");
        builder.AppendLine("on a VRM → SOMA → VRM path the split is recombined exactly, and `2 L sin(α/2)` with");
        builder.AppendLine("`L = 0.06433 m` (Neck2 → Head rest offset) is the bound on the equivalent SOMA → VRM →");
        builder.AppendLine("SOMA Head position loss (MATH section 10.1).");
        builder.AppendLine();
        builder.AppendLine("| source | target | dropped | folded | target-only at rest | Neck2 α (°) | 2L sin(α/2) (m) |");
        builder.AppendLine("| --- | --- | --- | --- | --- | ---: | ---: |");
        foreach (var row in distinct)
        {
            builder.AppendLine($"| {row.Source} | {row.Target} | {Join(row.DroppedJoints)} | {Join(row.FoldedJoints)} | {Join(row.TargetOnlyJoints)} | {F(row.Neck2SplitAngleDegrees, 2)} | {F(row.Neck2BoundMetres, 4)} |");
        }

        builder.AppendLine();
        builder.AppendLine("## Fixture differences [NUM]");
        builder.AppendLine();
        builder.AppendLine("From the committed measured profiles `fixtures/<name>/<name>.profile.json`, plus the mapped");
        builder.AppendLine("joint count (out of the 29 mapped joints) and the optional bones present on the");
        builder.AppendLine("canonical skeleton.");
        builder.AppendLine();
        builder.AppendLine("| fixture | VRM version | boneCount | hasUpperChest | height (m) | armSpan (m) | legLength (m) | headToBodyRatio | mapped joints | optional bones |");
        builder.AppendLine("| --- | --- | ---: | --- | ---: | ---: | ---: | ---: | ---: | --- |");
        foreach (var file in FixtureFiles)
        {
            var profile = LoadProfile(file);
            var skeleton = SkeletonOf(file);
            var mapped = HumanoidMapping.VrmVocabulary.Count(v => HumanoidMapping.TryGetSomaCounterpart(v, out _) && skeleton.Has(v));
            builder.AppendLine(
                $"| {ShortName(file)} | {profile.VrmVersion} | {profile.Skeleton.BoneCount} | {profile.Skeleton.HasUpperChest} | "
                + $"{F(profile.Proportions.Height)} | {F(profile.Proportions.ArmSpan)} | {F(profile.Proportions.LegLength)} | "
                + $"{F(profile.Proportions.HeadToBodyRatio)} | {mapped}/29 | {OptionalBones(skeleton)} |");
        }

        builder.AppendLine();
        builder.AppendLine("## Rest-pose difference [NUM]");
        builder.AppendLine();
        builder.AppendLine("Pairwise difference between the rest world orientations `O` of the shared mapped joints:");
        builder.AppendLine("the mean and maximum angle over the shared joints, in degrees. The aligned columns compare");
        builder.AppendLine("`O(hips)^T O(joint)` instead, which removes the global frame orientation (the VRM 0.x");
        builder.AppendLine("180° yaw rule lands in `O(hips)` and nowhere else on those files).");
        builder.AppendLine();
        builder.AppendLine("| fixture A | fixture B | shared | mean world (°) | max world (°) | mean aligned (°) | max aligned (°) |");
        builder.AppendLine("| --- | --- | ---: | ---: | ---: | ---: | ---: |");
        var restPairs = new List<(string A, string B, int Shared, double MeanWorld, double MaxWorld, double MeanAligned, double MaxAligned)>();
        for (var i = 0; i < FixtureFiles.Length; i++)
        {
            for (var j = i + 1; j < FixtureFiles.Length; j++)
            {
                var (sharedCount, meanWorld, maxWorld, meanAligned, maxAligned) =
                    RestPoseDifference(SkeletonOf(FixtureFiles[i]), SkeletonOf(FixtureFiles[j]));
                restPairs.Add((ShortName(FixtureFiles[i]), ShortName(FixtureFiles[j]), sharedCount, meanWorld, maxWorld, meanAligned, maxAligned));
                builder.AppendLine(
                    $"| {ShortName(FixtureFiles[i])} | {ShortName(FixtureFiles[j])} | {sharedCount} | {F(meanWorld, 3)} | {F(maxWorld, 3)} | {F(meanAligned, 3)} | {F(maxAligned, 3)} |");
            }
        }

        builder.AppendLine();
        builder.AppendLine("Class summary:");
        builder.AppendLine();
        var versions = FixtureFiles.ToDictionary(file => ShortName(file), file => LoadProfile(file).VrmVersion);
        foreach (var (label, predicate) in new (string Label, Func<string, string, bool> Predicate)[]
        {
            ("VRM 1.0 ↔ VRM 1.0", (a, b) => versions[a] == "1.0" && versions[b] == "1.0"),
            ("VRM 0.x ↔ VRM 0.x", (a, b) => versions[a] == "0.x" && versions[b] == "0.x"),
            ("VRM 1.0 ↔ VRM 0.x", (a, b) => versions[a] != versions[b]),
        })
        {
            var selected = restPairs.Where(p => predicate(p.A, p.B)).ToArray();
            if (selected.Length == 0)
            {
                continue;
            }

            builder.AppendLine(
                $"- {label}: {selected.Length} pairs; world mean {F(selected.Min(p => p.MeanWorld), 3)}–{F(selected.Max(p => p.MeanWorld), 3)}°, "
                + $"world max {F(selected.Min(p => p.MaxWorld), 3)}–{F(selected.Max(p => p.MaxWorld), 3)}°, "
                + $"aligned mean {F(selected.Min(p => p.MeanAligned), 3)}–{F(selected.Max(p => p.MeanAligned), 3)}°, "
                + $"aligned max {F(selected.Min(p => p.MaxAligned), 3)}–{F(selected.Max(p => p.MaxAligned), 3)}°.");
        }

        builder.AppendLine();
        var vrm1Pairs = restPairs.Where(p => versions[p.A] == "1.0" && versions[p.B] == "1.0").ToArray();
        builder.AppendLine("All seven fixtures are T-pose skeletons (docs/MATH-EVIDENCE.md section 3.1): their rest joint");
        builder.AppendLine("positions are T-pose positions and differ only by proportion. What the table above measures");
        builder.AppendLine("is the rest orientation `O` of each joint — the bone-axis frame the adapter records. Those frames differ");
        builder.AppendLine($"substantially: over all 21 pairs the mean angle is {F(restPairs.Min(p => p.MeanWorld), 1)}°–{F(restPairs.Max(p => p.MeanWorld), 1)}° with a maximum of {F(restPairs.Max(p => p.MaxWorld), 1)}°,");
        builder.AppendLine($"and even among the three VRM 1.0 files the mean is {F(vrm1Pairs.Min(p => p.MeanWorld), 1)}°–{F(vrm1Pairs.Max(p => p.MeanWorld), 1)}°. The VRM specification pins");
        builder.AppendLine("the T-pose posture, not a bone-axis convention: each file carries its own local rest");
        builder.AppendLine("rotations (hips, spine, chest, shoulders, upper legs, eyes, fingers), and the three VRM");
        builder.AppendLine("0.x files add the global 180° yaw of the −Z rule. The aligned columns remove that global");
        builder.AppendLine("frame; what remains is the per-bone rest-frame difference. This is the rest-pose variety the");
        builder.AppendLine("rest-normalised transfer (E8–E12) absorbs; a local-rotation transfer (E13) would be off by");
        builder.AppendLine("the angles above.");
        builder.AppendLine();
        builder.AppendLine("## Regenerating [NUM]");
        builder.AppendLine();
        builder.AppendLine("```bash");
        builder.AppendLine("VRM_WRITE_CROSS_RIG=<path-to-cross-rig.md> dotnet test --filter CrossRig_WriteReport_WhenRequested");
        builder.AppendLine("```");
        builder.AppendLine();
        return builder.ToString();
    }

    private static string MatrixRow(PairMeasurement row)
        => $"| {row.Source} | {row.Target} | {E(row.MaxRotationDegrees)} | {row.WorstRotationJoint} | {E(row.FkPositionMetres)} | {E(row.BoneLengthDeviation)} | {F(row.RootScale)} | {E(row.RootDisplacementErrorMetres)} | {row.MappedJointCount} | {row.DiagnosticsCount} |";

    private static string Join(IReadOnlyList<string> values) => values.Count == 0 ? "—" : string.Join(", ", values);

    private static string E(double value) => value.ToString("0.00e+0", CultureInfo.InvariantCulture);

    private static string F(double value, int digits = 5) => value.ToString("F" + digits.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);

    private static string OptionalBones(Skeleton skeleton)
    {
        var present = new List<string>();
        if (skeleton.Has(HumanoidJoint.UpperChest))
        {
            present.Add("upperChest");
        }

        if (skeleton.Has(HumanoidJoint.Jaw))
        {
            present.Add("jaw");
        }

        if (skeleton.Has(HumanoidJoint.LeftEye) && skeleton.Has(HumanoidJoint.RightEye))
        {
            present.Add("eyes");
        }

        if (skeleton.Has(HumanoidJoint.LeftIndexProximal))
        {
            present.Add("fingers");
        }

        present.Add(skeleton.Has(HumanoidJoint.LeftToes) && skeleton.Has(HumanoidJoint.RightToes) ? "toes" : "no toes");
        return string.Join(", ", present);
    }

    private static FixtureProfile LoadProfile(string fixtureFile)
    {
        var path = TestPaths.Fixture(ShortName(fixtureFile) + ".profile.json");
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        return JsonSerializer.Deserialize<FixtureProfile>(File.ReadAllText(path), options)
            ?? throw new InvalidOperationException("unreadable profile " + path);
    }

    private static (int Shared, double MeanWorld, double MaxWorld, double MeanAligned, double MaxAligned)
        RestPoseDifference(Skeleton a, Skeleton b)
    {
        var shared = SharedMappedJoints(a, b);
        var aHips = a.RestWorldRotation(a.IndexOf(HumanoidJoint.Hips));
        var bHips = b.RestWorldRotation(b.IndexOf(HumanoidJoint.Hips));
        double sumWorld = 0.0, maxWorld = 0.0, sumAligned = 0.0, maxAligned = 0.0;
        foreach (var semantic in shared)
        {
            var oa = a.RestWorldRotation(a.IndexOf(semantic));
            var ob = b.RestWorldRotation(b.IndexOf(semantic));
            var world = QuaternionMath.AngleBetweenDegrees(oa, ob);
            var aligned = QuaternionMath.AngleBetweenDegrees(
                QuaternionMath.Multiply(QuaternionMath.Conjugate(aHips), oa),
                QuaternionMath.Multiply(QuaternionMath.Conjugate(bHips), ob));
            sumWorld += world;
            maxWorld = Math.Max(maxWorld, world);
            sumAligned += aligned;
            maxAligned = Math.Max(maxAligned, aligned);
        }

        return (shared.Length, sumWorld / shared.Length, maxWorld, sumAligned / shared.Length, maxAligned);
    }
}
