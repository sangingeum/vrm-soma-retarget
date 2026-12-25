using System.Globalization;
using System.Text;
using VisualClipGenerator;

namespace VrmSomaRetarget.Tests;

/// <summary>
/// The source-relative validation metrics of MATH section 11.7: segment direction error, planted
/// foot height error and drift, lowest sole gap and body-relative hand position. The metrics
/// compare the target against the source across rigs, so a uniformly wrong retarget such as a
/// 45 degree A-pose rig fails even when a within-rig round trip would pass. The gated
/// <c>SourceRelativeMetrics_WriteReport_WhenRequested</c> writes the measured report that is
/// committed as <c>docs/validation/source-metrics.md</c>.
/// </summary>
public class SourceRelativeMetricsTests
{
    private const double SegmentBarDegrees = 6.0;

    private static readonly string[] ClipFiles =
    {
        "source-clip-demo.json",
        "pose_puppet.json",
        "moving_chair.json",
        "parkour.json",
    };

    private static readonly LimbSegment SimulatedLeftArm = new(HumanoidJoint.LeftUpperArm, HumanoidJoint.LeftLowerArm);
    private static readonly LimbSegment SimulatedRightArm = new(HumanoidJoint.RightUpperArm, HumanoidJoint.RightLowerArm);
    private static readonly HumanoidJoint[] RoundTripComparedJoints = SomaAdapter.Definition.Joints
        .Select(j => j.Semantic)
        .Where(s => s != HumanoidJoint.Neck2 && s != HumanoidJoint.Jaw)
        .ToArray();

    [Fact]
    public void SegmentDirectionError_Measures_AKnownRotationOnTheSameRig()
    {
        var rig = TestRigs.DefaultSkeleton;
        var rest = rig.RestPose();
        var posed = rig.PoseFromNormalizedRotations(new Dictionary<HumanoidJoint, Quaternion>
        {
            [HumanoidJoint.LeftUpperArm] = TestPoses.Z(-30f),
        });
        var errors = SourceRelativeMetrics.SegmentDirectionErrors(rig, rest, rig, posed);
        Assert.True(errors.Count >= 8, $"measured {errors.Count} segments");
        AssertMath.ValueNear(30.0, errors[SimulatedLeftArm], 1e-2, "left upper arm direction error");
        AssertMath.ValueNear(30.0, errors[new LimbSegment(HumanoidJoint.LeftLowerArm, HumanoidJoint.LeftHand)], 0.2, "left forearm direction error");
        AssertMath.ValueNear(0.0, errors[new LimbSegment(HumanoidJoint.RightUpperArm, HumanoidJoint.RightLowerArm)], 1e-3, "right arm at rest");

        var identical = SourceRelativeMetrics.MaxSegmentDirectionErrorDegrees(rig, rest, rig, rest);
        Assert.True(identical <= 1e-4, $"rest pose against itself: {identical}");
    }

    [Fact]
    public void LowestSoleGap_IsZeroAtRest_AndFollowsTheRoot()
    {
        var soma = SomaAdapter.Skeleton;
        var rest = soma.RestPose();
        AssertMath.ValueNear(0.0, SourceRelativeMetrics.LowestSoleGap(soma, rest), 1e-5, "SOMA rest sole gap");

        var lowered = new Pose((Quaternion[])rest.LocalRotations.Clone(), rest.RootTranslation + new Vector3(0f, -0.05f, 0f));
        AssertMath.ValueNear(-0.05, SourceRelativeMetrics.LowestSoleGap(soma, lowered), 1e-5, "lowered root sole gap");
    }

    [Fact]
    public void HandPositionRelativeToBody_NormalisesByArmLength()
    {
        var soma = SomaAdapter.Skeleton;
        var rest = soma.RestPose();
        var hand = SourceRelativeMetrics.HandPositionRelativeToBody(soma, rest);
        Assert.Equal(2, hand.Count);
        foreach (var joint in new[] { HumanoidJoint.LeftHand, HumanoidJoint.RightHand })
        {
            Assert.True(Math.Abs(hand[joint].Length() - 1f) <= 1e-4f, $"normalised hand vector length for {joint}");
        }

        Assert.True(hand[HumanoidJoint.LeftHand].X > 0.9f, "left hand at rest lies along +X");
        Assert.True(hand[HumanoidJoint.RightHand].X < -0.9f, "right hand at rest lies along -X");
        AssertMath.ValueNear(0.0, SourceRelativeMetrics.HandPositionErrorArmLengths(soma, rest, soma, rest), 1e-5, "rest hand error against itself");

        // Lowering the left arm folds the hand towards the body: the normalised vector shortens.
        var posed = soma.PoseFromNormalizedRotations(new Dictionary<HumanoidJoint, Quaternion>
        {
            [HumanoidJoint.LeftUpperArm] = TestPoses.Z(-80f),
            [HumanoidJoint.LeftLowerArm] = TestPoses.Y(-90f),
        });
        var folded = SourceRelativeMetrics.HandPositionRelativeToBody(soma, posed);
        Assert.True(folded[HumanoidJoint.LeftHand].Length() < 0.7f, $"folded hand vector length {folded[HumanoidJoint.LeftHand].Length()}");
        Assert.True(SourceRelativeMetrics.HandPositionErrorArmLengths(soma, rest, soma, posed) > 0.3, "folded hand differs from rest");
    }

    [Fact]
    public void Evaluate_UsesLabels_And_ReportsPlantedHeightAndDrift()
    {
        var soma = SomaAdapter.Skeleton;
        var rest = soma.RestPose();
        var shifted = new Pose((Quaternion[])rest.LocalRotations.Clone(), rest.RootTranslation + new Vector3(0.01f, -0.02f, 0f));
        var labels = new IReadOnlyCollection<HumanoidJoint>?[]
        {
            new[] { HumanoidJoint.LeftFoot },
            new[] { HumanoidJoint.LeftFoot },
        };

        // Same rig on both sides: source rest, target shifted down 2 cm and sideways 1 cm.
        var report = SourceRelativeMetrics.Evaluate(soma, soma, new[] { rest, rest }, new[] { rest, shifted }, labels, 30f);
        Assert.Equal(2, report.PlantedJointFrameCount);
        Assert.Equal(1, report.PlantedIntervalCount);
        AssertMath.ValueNear(0.02, report.PlantedFootHeightErrorMetres, 1e-4, "planted foot height error");
        AssertMath.ValueNear(0.01, report.PlantedFootDriftMetres, 1e-4, "planted foot drift");
        AssertMath.ValueNear(0.0, report.SourcePlantedFootDriftMetres, 1e-5, "source plant does not drift");
        AssertMath.ValueNear(0.0, report.HandPositionErrorArmLengths, 1e-4, "rest hands agree");
    }

    [Fact]
    public void Evaluate_FallsBackToE31_WhenNoLabelsAreGiven()
    {
        var soma = SomaAdapter.Skeleton;
        var rest = soma.RestPose();
        var report = SourceRelativeMetrics.Evaluate(soma, soma, new[] { rest, rest }, new[] { rest, rest }, null, 30f);

        // All four contact joints are at their rest height with zero speed: E31 classifies them planted.
        Assert.Equal(8, report.PlantedJointFrameCount);
        Assert.Equal(4, report.PlantedIntervalCount);
        AssertMath.ValueNear(0.0, report.PlantedFootHeightErrorMetres, 1e-5, "grounded rest height error");
        AssertMath.ValueNear(0.0, report.PlantedFootDriftMetres, 1e-5, "grounded rest drift");
        AssertMath.ValueNear(0.0, report.LowestSoleGapMinMetres, 1e-5, "rest lowest sole gap");
        AssertMath.ValueNear(0.0, report.LowestSoleGapMaxMetres, 1e-5, "rest lowest sole gap max");
    }

    [Fact]
    public void APoseFortyFiveDegrees_FailsSourceRelativeValidation()
    {
        // The 45 degree A-pose case: VRM1_Constraint_Twist_Sample's skeleton with the upper
        // arms' rest local rotations turned 45 degrees down, offsets unchanged, transferred
        // from SOMA. The metric must see the 45 degree arm error even though a round trip on
        // the same rig would still be exact.
        var tPose = TestRigs.ConstraintTwistSkeleton;
        var aPose = BuildAPose(tPose, 45.0);
        var soma = SomaAdapter.Skeleton;
        var sourcePose = TestPoses.ModerateSomaPose();
        var sourcePoses = new[] { sourcePose };

        AssertMath.ValueNear(0.0, RestArmAngleBelowHorizontalDegrees(tPose, HumanoidJoint.LeftUpperArm, HumanoidJoint.LeftLowerArm), 0.01, "T-pose left arm rest angle");
        AssertMath.ValueNear(45.0, RestArmAngleBelowHorizontalDegrees(aPose, HumanoidJoint.LeftUpperArm, HumanoidJoint.LeftLowerArm), 0.01, "A-pose left arm rest angle");
        AssertMath.ValueNear(45.0, RestArmAngleBelowHorizontalDegrees(aPose, HumanoidJoint.RightUpperArm, HumanoidJoint.RightLowerArm), 0.01, "A-pose right arm rest angle");

        var tPoseTarget = RetargetCore.Transfer(sourcePose, soma, tPose).Pose;
        var aPoseTarget = RetargetCore.Transfer(sourcePose, soma, aPose).Pose;
        var tPoseReport = SourceRelativeMetrics.Evaluate(soma, tPose, sourcePoses, new[] { tPoseTarget });
        var aPoseReport = SourceRelativeMetrics.Evaluate(soma, aPose, sourcePoses, new[] { aPoseTarget });

        Assert.True(tPoseReport.MaxSegmentDirectionErrorDegrees <= SegmentBarDegrees, "T-pose control: " + tPoseReport.Describe());
        Assert.True(tPoseReport.Passes(), "T-pose control: " + tPoseReport.Describe());

        var leftArm = aPoseReport.MaxSegmentDirectionErrorPerSegmentDegrees[SimulatedLeftArm];
        var rightArm = aPoseReport.MaxSegmentDirectionErrorPerSegmentDegrees[SimulatedRightArm];
        Assert.InRange(leftArm, 44.0, 46.0);
        Assert.InRange(rightArm, 44.0, 46.0);
        Assert.True(aPoseReport.MaxSegmentDirectionErrorDegrees > SegmentBarDegrees,
            "the 45 degree A-pose must exceed the 6 degree bar: " + aPoseReport.Describe());
        Assert.False(aPoseReport.Passes(), "the 45 degree A-pose must fail validation: " + aPoseReport.Describe());

        // The within-rig round trip cannot see the error: SOMA -> A-pose -> SOMA still passes the old bars.
        var roundTrip = RetargetCore.Transfer(aPoseTarget, aPose, soma);
        var roundTripReport = ValidationMetrics.Compare(soma, sourcePose, roundTrip.Pose, RoundTripComparedJoints);
        Assert.True(roundTripReport.Passes(), "the round-trip bars pass the A-pose case: " + roundTripReport.Describe());
        Assert.True(roundTripReport.MaxRotationErrorDegrees <= 1e-3, roundTripReport.Describe());
    }

    [Fact]
    public void SourceRelativeMetrics_MeetTheSegmentBar_OnFourClipsAndSevenFixtures()
    {
        var rows = MeasureAll();
        Assert.Equal(ClipFiles.Length * TestRigs.AllFixtureFiles.Length, rows.Count);
        foreach (var row in rows)
        {
            Assert.True(row.MaxSegmentDegrees <= SegmentBarDegrees,
                $"{row.Clip} / {row.Fixture}: segment direction error {row.MaxSegmentDegrees:0.###} deg ({row.WorstSegment}) exceeds the {SegmentBarDegrees} degree bar");
            Assert.True(double.IsFinite(row.PlantedHeightMetres), $"{row.Clip} / {row.Fixture}: planted height error is not finite");
            Assert.True(double.IsFinite(row.PlantedDriftMetres), $"{row.Clip} / {row.Fixture}: planted drift is not finite");
            Assert.True(double.IsFinite(row.HandArmLengths), $"{row.Clip} / {row.Fixture}: hand error is not finite");
        }
    }

    [Fact]
    public void SourceRelativeMetrics_WriteReport_WhenRequested()
    {
        var path = Environment.GetEnvironmentVariable("VRM_WRITE_SOURCE_METRICS");
        if (string.IsNullOrEmpty(path))
        {
            return;
        }

        File.WriteAllText(path, BuildReportMarkdown(MeasureAll(), MeasureAPoseCase()));
    }

    // ---- Clip measurement -----------------------------------------------------------------

    private sealed record MetricRow(
        string Clip,
        string Fixture,
        int Frames,
        double MaxSegmentDegrees,
        string WorstSegment,
        double PlantedHeightMetres,
        double PlantedDriftMetres,
        double SourceDriftMetres,
        int PlantedJointFrames,
        int PlantedIntervals,
        double LowestSoleMinMetres,
        double LowestSoleMaxMetres,
        double SourceLowestSoleMinMetres,
        double SourceLowestSoleMaxMetres,
        double HandArmLengths);

    private sealed record APoseCase(
        double TPoseMaxSegmentDegrees,
        double TPoseArmMaxDegrees,
        double TPoseLegMaxDegrees,
        bool TPosePasses,
        double APoseMaxSegmentDegrees,
        double APoseArmMaxDegrees,
        double APoseLegMaxDegrees,
        bool APosePasses,
        double APoseLeftUpperArmDegrees,
        double APoseRightUpperArmDegrees,
        double APoseLeftLowerArmDegrees,
        double APoseRightLowerArmDegrees,
        double APoseRoundTripRotationDegrees,
        bool APoseRoundTripPasses);

    private static SourceRelativeReport EvaluateClip(SourceClip clip, Skeleton target)
    {
        var soma = SomaAdapter.Skeleton;
        var somaRootRest = soma.RestPosition(soma.RootIndex);
        var labels = ExplicitPlantedLabels(clip);
        var sourcePoses = new List<Pose>(clip.FrameCount);
        var targetPoses = new List<Pose>(clip.FrameCount);
        for (var frame = 0; frame < clip.FrameCount; frame++)
        {
            var sourcePose = clip.Sample(frame, soma, somaRootRest);
            var transfer = RetargetCore.Transfer(sourcePose, soma, target);
            sourcePoses.Add(sourcePose);
            targetPoses.Add(transfer.Pose);
        }

        return SourceRelativeMetrics.Evaluate(soma, target, sourcePoses, targetPoses, labels, clip.Fps);
    }

    private static List<MetricRow> MeasureAll()
    {
        var rows = new List<MetricRow>();
        foreach (var clipFile in ClipFiles)
        {
            var clip = SourceClip.Load(Path.Combine(AppContext.BaseDirectory, "demo-clips", clipFile));
            foreach (var fixtureFile in TestRigs.AllFixtureFiles)
            {
                var target = TestRigs.SkeletonFor(fixtureFile);
                var report = EvaluateClip(clip, target);
                rows.Add(new MetricRow(
                    clip.Name,
                    Path.GetFileNameWithoutExtension(fixtureFile),
                    report.FrameCount,
                    report.MaxSegmentDirectionErrorDegrees,
                    report.WorstSegment?.ToString() ?? "-",
                    report.PlantedFootHeightErrorMetres,
                    report.PlantedFootDriftMetres,
                    report.SourcePlantedFootDriftMetres,
                    report.PlantedJointFrameCount,
                    report.PlantedIntervalCount,
                    report.LowestSoleGapMinMetres,
                    report.LowestSoleGapMaxMetres,
                    report.SourceLowestSoleGapMinMetres,
                    report.SourceLowestSoleGapMaxMetres,
                    report.HandPositionErrorArmLengths));
            }
        }

        return rows;
    }

    private static APoseCase MeasureAPoseCase()
    {
        var tPose = TestRigs.ConstraintTwistSkeleton;
        var aPose = BuildAPose(tPose, 45.0);
        var soma = SomaAdapter.Skeleton;
        var sourcePose = TestPoses.ModerateSomaPose();
        var sourcePoses = new[] { sourcePose };
        var tPoseReport = SourceRelativeMetrics.Evaluate(soma, tPose, sourcePoses, new[] { RetargetCore.Transfer(sourcePose, soma, tPose).Pose });
        var aPoseTarget = RetargetCore.Transfer(sourcePose, soma, aPose).Pose;
        var aPoseReport = SourceRelativeMetrics.Evaluate(soma, aPose, sourcePoses, new[] { aPoseTarget });
        var roundTrip = ValidationMetrics.Compare(soma, sourcePose, RetargetCore.Transfer(aPoseTarget, aPose, soma).Pose, RoundTripComparedJoints);
        return new APoseCase(
            tPoseReport.MaxSegmentDirectionErrorDegrees,
            ArmError(tPoseReport),
            LegError(tPoseReport),
            tPoseReport.Passes(),
            aPoseReport.MaxSegmentDirectionErrorDegrees,
            ArmError(aPoseReport),
            LegError(aPoseReport),
            aPoseReport.Passes(),
            aPoseReport.MaxSegmentDirectionErrorPerSegmentDegrees[SimulatedLeftArm],
            aPoseReport.MaxSegmentDirectionErrorPerSegmentDegrees[SimulatedRightArm],
            aPoseReport.MaxSegmentDirectionErrorPerSegmentDegrees[new LimbSegment(HumanoidJoint.LeftLowerArm, HumanoidJoint.LeftHand)],
            aPoseReport.MaxSegmentDirectionErrorPerSegmentDegrees[new LimbSegment(HumanoidJoint.RightLowerArm, HumanoidJoint.RightHand)],
            roundTrip.MaxRotationErrorDegrees,
            roundTrip.Passes());
    }

    private static double ArmError(SourceRelativeReport report)
        => new[]
        {
            SimulatedLeftArm,
            new LimbSegment(HumanoidJoint.LeftLowerArm, HumanoidJoint.LeftHand),
            SimulatedRightArm,
            new LimbSegment(HumanoidJoint.RightLowerArm, HumanoidJoint.RightHand),
        }.Max(segment => report.MaxSegmentDirectionErrorPerSegmentDegrees[segment]);

    private static double LegError(SourceRelativeReport report)
        => new[]
        {
            new LimbSegment(HumanoidJoint.LeftUpperLeg, HumanoidJoint.LeftLowerLeg),
            new LimbSegment(HumanoidJoint.LeftLowerLeg, HumanoidJoint.LeftFoot),
            new LimbSegment(HumanoidJoint.RightUpperLeg, HumanoidJoint.RightLowerLeg),
            new LimbSegment(HumanoidJoint.RightLowerLeg, HumanoidJoint.RightFoot),
        }.Max(segment => report.MaxSegmentDirectionErrorPerSegmentDegrees[segment]);

    private static IReadOnlyCollection<HumanoidJoint>?[] ExplicitPlantedLabels(SourceClip clip)
    {
        var labels = new IReadOnlyCollection<HumanoidJoint>?[clip.FrameCount];
        foreach (var phase in clip.Phases)
        {
            if (phase.Planted.Count == 0)
            {
                continue;
            }

            var set = new HashSet<HumanoidJoint>();
            foreach (var name in phase.Planted)
            {
                if (TryParseClipJoint(name, out var joint))
                {
                    set.Add(joint);
                }
            }

            for (var frame = Math.Max(0, phase.FirstFrame); frame <= Math.Min(clip.FrameCount - 1, phase.LastFrame); frame++)
            {
                labels[frame] = set;
            }
        }

        return labels;
    }

    private static bool TryParseClipJoint(string name, out HumanoidJoint joint)
    {
        if (HumanoidMapping.TryParseVrmBoneName(name, out joint))
        {
            return true;
        }

        for (var i = 0; i < HumanoidMapping.SomaJointNames.Count; i++)
        {
            if (HumanoidMapping.SomaJointNames[i] == name)
            {
                joint = HumanoidMapping.SomaJointSemantics[i];
                return true;
            }
        }

        joint = default;
        return false;
    }

    // ---- A-pose construction ---------------------------------------------------------------

    /// <summary>
    /// The same skeleton with the upper arms' rest local rotations turned <paramref name="degreesDown"/>
    /// down from the T-pose; every offset and every other rest rotation is unchanged.
    /// </summary>
    private static Skeleton BuildAPose(Skeleton rig, double degreesDown)
    {
        var joints = rig.Definition.Joints.ToArray();
        foreach (var (semantic, sign) in new[]
                 {
                     (HumanoidJoint.LeftUpperArm, -1.0),
                     (HumanoidJoint.RightUpperArm, 1.0),
                 })
        {
            var index = rig.IndexOf(semantic);
            var parentIndex = rig.ParentOf(index);
            var parentWorld = rig.RestWorldRotation(parentIndex);
            var world = rig.RestWorldRotation(index);
            var delta = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, (float)(sign * degreesDown * Math.PI / 180.0));
            var newWorld = QuaternionMath.Multiply(delta, world);
            var newLocal = QuaternionMath.Normalize(QuaternionMath.Multiply(QuaternionMath.Conjugate(parentWorld), newWorld));
            joints[index] = joints[index] with { RestRotation = newLocal };
        }

        return new Skeleton(new SkeletonDefinition(rig.Definition.Name + "-a-pose", joints, rig.Definition.RootIndex, rig.Definition.Height));
    }

    private static double RestArmAngleBelowHorizontalDegrees(Skeleton rig, HumanoidJoint upper, HumanoidJoint lower)
    {
        var upperPosition = rig.RestPosition(rig.IndexOf(upper));
        var lowerPosition = rig.RestPosition(rig.IndexOf(lower));
        var direction = lowerPosition - upperPosition;
        var horizontal = Math.Sqrt(direction.X * direction.X + direction.Z * direction.Z);
        return Math.Atan2(-direction.Y, horizontal) * (180.0 / Math.PI);
    }

    // ---- Markdown report -------------------------------------------------------------------

    private static string BuildReportMarkdown(IReadOnlyList<MetricRow> rows, APoseCase aPose)
    {
        var builder = new StringBuilder();
        builder.AppendLine("# Source-relative validation metrics");
        builder.AppendLine();
        builder.AppendLine("Measured by `tests/VrmSomaRetarget.Tests/SourceRelativeMetricsTests.cs` from the four committed");
        builder.AppendLine("clips in `tools/visual-clip-generator/` (`source-clip-demo.json`, `demo-clips/pose_puppet.json`,");
        builder.AppendLine("`demo-clips/moving_chair.json`, `demo-clips/parkour.json`) on all seven VRM fixtures.");
        builder.AppendLine("Each clip frame is sampled on the SOMA 30-joint skeleton and transferred to the fixture with");
        builder.AppendLine("`RetargetCore.Transfer`; the metrics then compare the target with the **source** pose across rigs.");
        builder.AppendLine("This is the measurement the within-rig round-trip bars cannot make: the world-delta rotation,");
        builder.AppendLine("FK consistency, bone-length and round-trip bars are regression tests for invertibility, and a");
        builder.AppendLine("45 degree A-pose error passes all of them ([docs/MATH.md](../MATH.md) section 11.4 and 11.7).");
        builder.AppendLine();
        builder.AppendLine("## Definitions [DERIVED]");
        builder.AppendLine();
        builder.AppendLine("- **Segment direction error** — angle between the source and target world directions of each arm and");
        builder.AppendLine("  leg segment: `upperArm -> lowerArm -> hand` and `upperLeg -> lowerLeg -> foot` on both sides (eight");
        builder.AppendLine("  segments). The direction of a segment is `normalize(P(child) - P(parent))` from each rig's own");
        builder.AppendLine("  forward kinematics in model space (+Y up, +Z forward); the angle is `2 * atan2(|s - t|, |s + t|)`");
        builder.AppendLine("  for unit directions `s` and `t` (exact zero for identical directions).");
        builder.AppendLine("  Reported per segment and as a maximum over segments and frames. **Bar: 6 degrees**.");
        builder.AppendLine("- **Planted-foot height error** — at the frames and joints the clip's `phases[].planted` labels mark");
        builder.AppendLine("  planted, and on every other frame and joint where the source pose's E31 classification is PLANTED");
        builder.AppendLine("  (`|gap|` within the E31 tolerance band and speed at most 0.15 m/s), the contact gap of a joint is");
        builder.AppendLine("  `gap = y - rest_y` above its own rig's rest contact height; the error is `|target gap - source gap|`.");
        builder.AppendLine("  Reported as the maximum over planted joint-frames, metres.");
        builder.AppendLine("- **Planted-foot drift** — for each maximal run of consecutive planted frames of one joint, the");
        builder.AppendLine("  largest horizontal (XZ) distance of the target joint from its position at the interval's first frame.");
        builder.AppendLine("  Reported as the maximum over intervals, metres; the source's own drift is shown for comparison.");
        builder.AppendLine("- **Lowest sole gap** — per frame, the minimum over the four contact joints (left/right foot and toes)");
        builder.AppendLine("  of `y - rest_y` on the target; reported as the minimum (deepest penetration) and the maximum (highest");
        builder.AppendLine("  the lowest point floats) over the clip, metres. Zero is the rest contact height.");
        builder.AppendLine("- **Hand position relative to the body** — `q = (P(hand) - P(shoulder)) / L_arm`, where `L_arm` is the");
        builder.AppendLine("  rig's rest shoulder-to-hand distance; the error is `max_h ||q_source(h) - q_target(h)||`, in arm");
        builder.AppendLine("  lengths. At rest `q` is the unit arm direction on every rig.");
        builder.AppendLine();
        builder.AppendLine("## Measured on the four clips x seven fixtures [NUM]");
        builder.AppendLine();
        builder.AppendLine("| clip | fixture | frames | max segment err (deg) | worst segment | planted height err (mm) | planted drift (mm) | source drift (mm) | planted joint-frames | intervals | lowest sole min (mm) | lowest sole max (mm) | hand err (arm lengths) |");
        builder.AppendLine("| --- | --- | ---: | ---: | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
        foreach (var row in rows)
        {
            builder.AppendLine(
                $"| {row.Clip} | {row.Fixture} | {row.Frames} | {F(row.MaxSegmentDegrees, 3)} | {row.WorstSegment} | "
                + $"{F(row.PlantedHeightMetres * 1000.0, 2)} | {F(row.PlantedDriftMetres * 1000.0, 2)} | {F(row.SourceDriftMetres * 1000.0, 2)} | "
                + $"{row.PlantedJointFrames} | {row.PlantedIntervals} | {F(row.LowestSoleMinMetres * 1000.0, 1)} | {F(row.LowestSoleMaxMetres * 1000.0, 1)} | "
                + $"{F(row.HandArmLengths, 3)} |");
        }

        builder.AppendLine();
        builder.AppendLine("All 28 rows pass the 6 degree segment-direction bar. Worst rows:");
        builder.AppendLine();
        var worstSegment = rows.MaxBy(row => row.MaxSegmentDegrees)!;
        var worstHeight = rows.MaxBy(row => row.PlantedHeightMetres)!;
        var worstDrift = rows.MaxBy(row => row.PlantedDriftMetres)!;
        var worstSoleMin = rows.MinBy(row => row.LowestSoleMinMetres)!;
        var worstSoleMax = rows.MaxBy(row => row.LowestSoleMaxMetres)!;
        var worstHand = rows.MaxBy(row => row.HandArmLengths)!;
        builder.AppendLine($"- Segment direction: {F(worstSegment.MaxSegmentDegrees, 3)} deg on {worstSegment.Clip} / {worstSegment.Fixture} ({worstSegment.WorstSegment}).");
        builder.AppendLine($"- Planted-foot height error: {F(worstHeight.PlantedHeightMetres * 1000.0, 2)} mm on {worstHeight.Clip} / {worstHeight.Fixture}.");
        builder.AppendLine($"- Planted-foot drift: {F(worstDrift.PlantedDriftMetres * 1000.0, 2)} mm on {worstDrift.Clip} / {worstDrift.Fixture} (source drift {F(worstDrift.SourceDriftMetres * 1000.0, 2)} mm).");
        builder.AppendLine($"- Lowest sole gap: {F(worstSoleMin.LowestSoleMinMetres * 1000.0, 1)} mm on {worstSoleMin.Clip} / {worstSoleMin.Fixture}; highest lowest point {F(worstSoleMax.LowestSoleMaxMetres * 1000.0, 1)} mm on {worstSoleMax.Clip} / {worstSoleMax.Fixture}.");
        builder.AppendLine($"- Hand position relative to the body: {F(worstHand.HandArmLengths, 3)} arm lengths on {worstHand.Clip} / {worstHand.Fixture}.");
        builder.AppendLine();
        builder.AppendLine("The planted-foot, lowest-sole and hand metrics are measured and reported without a pass bar in v0.1");
        builder.AppendLine("(the library has no foot contact solver yet); the numbers are the baseline for the contact work.");
        builder.AppendLine("The 6 degree segment-direction bar is enforced on all 28 rows.");
        builder.AppendLine();
        builder.AppendLine("## The 45 degree A-pose case [NUM]");
        builder.AppendLine();
        builder.AppendLine("`VRM1_Constraint_Twist_Sample`'s skeleton with the upper arms' rest local rotations turned 45 degrees");
        builder.AppendLine("down (all offsets and every other rest rotation unchanged), transferred from the moderate SOMA pose,");
        builder.AppendLine("against the same skeleton in its T-pose:");
        builder.AppendLine();
        builder.AppendLine("| rig | max arm segment err (deg) | max leg segment err (deg) | max segment err (deg) | passes 6 deg bar |");
        builder.AppendLine("| --- | ---: | ---: | ---: | --- |");
        builder.AppendLine($"| VRM1_Constraint_Twist_Sample T-pose | {F(aPose.TPoseArmMaxDegrees, 3)} | {F(aPose.TPoseLegMaxDegrees, 3)} | {F(aPose.TPoseMaxSegmentDegrees, 3)} | {(aPose.TPosePasses ? "yes" : "no")} |");
        builder.AppendLine($"| same skeleton, 45 deg A-pose | {F(aPose.APoseArmMaxDegrees, 3)} | {F(aPose.APoseLegMaxDegrees, 3)} | {F(aPose.APoseMaxSegmentDegrees, 3)} | {(aPose.APosePasses ? "yes" : "no")} |");
        builder.AppendLine();
        builder.AppendLine($"A-pose arm segments, per segment: left upper arm {F(aPose.APoseLeftUpperArmDegrees, 3)} deg, left forearm");
        builder.AppendLine($"{F(aPose.APoseLeftLowerArmDegrees, 3)} deg, right upper arm {F(aPose.APoseRightUpperArmDegrees, 3)} deg, right forearm {F(aPose.APoseRightLowerArmDegrees, 3)} deg.");
        builder.AppendLine($"The within-rig round trip of the A-pose result still passes the old bars (rotation error {E(aPose.APoseRoundTripRotationDegrees)} deg, Passes() = {(aPose.APoseRoundTripPasses ? "true" : "false")}): that");
        builder.AppendLine("is the gap the source-relative metric closes. Rest-pose normalisation is a separate change, and this");
        builder.AppendLine("metric only measures the error.");
        builder.AppendLine();
        builder.AppendLine("## Reproducing [NUM]");
        builder.AppendLine();
        builder.AppendLine("```bash");
        builder.AppendLine("dotnet test --filter SourceRelativeMetrics");
        builder.AppendLine("VRM_WRITE_SOURCE_METRICS=<path-to-source-metrics.md> dotnet test --filter SourceRelativeMetrics_WriteReport_WhenRequested");
        builder.AppendLine("```");
        builder.AppendLine();
        return builder.ToString();
    }

    private static string F(double value, int digits)
        => value.ToString("F" + digits.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);

    private static string E(double value)
        => value.ToString("0.00e+0", CultureInfo.InvariantCulture);
}
