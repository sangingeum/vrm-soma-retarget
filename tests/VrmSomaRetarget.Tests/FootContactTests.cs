using System.Globalization;
using System.Text;
using VrmSomaRetarget.Clips;

namespace VrmSomaRetarget.Tests;

/// <summary>
/// The foot-contact solve (MATH section 11.8): planted-foot drift and height error, the leg
/// segment-direction change against the IK-off FK pose, the frame-to-frame jump the solve adds,
/// and the opt-in surface of <see cref="ContactIkOptions"/>. Measured on the four clips x seven
/// fixtures, the two scenario clips and the repaired parkour clip on the three demo characters,
/// with <c>TransferClip.Transfer(clip, target)</c> (IK off) as the baseline. The gated
/// <c>FootContact_WriteReport_WhenRequested</c> writes <c>docs/validation/foot-contact.md</c>.
/// </summary>
public class FootContactTests
{
    private const double DriftBarMetres = 0.005;
    private const double HeightBarMetres = 0.005;
    private const double SegmentChangeBarDegrees = 10.0;
    private const double JumpBarDegrees = 5.0;

    private static readonly string[] ClipFiles =
    {
        "source-clip-demo.json",
        "pose_puppet.json",
        "moving_chair.json",
        "parkour.json",
    };

    private static readonly string[] ClipNames =
    {
        "soma_walk_demo",
        "pose_puppet",
        "moving_chair",
        "parkour",
    };

    private static readonly string[] ScenarioClipFiles =
    {
        "sit_on_floor.json",
        "stand_up.json",
    };

    private static readonly string[] ScenarioClipNames =
    {
        "sit_on_floor",
        "stand_up",
    };

    private const string RepairedParkourFile = "parkour-repaired.json";
    private const string RepairedParkourName = "parkour-repaired";

    private static readonly string[] DemoFixtures =
    {
        "humanis-default",
        "Seed-san",
        "Sakurada_Fumiriya",
    };

    private static readonly LimbSegment[] LegSegments =
    {
        new(HumanoidJoint.LeftUpperLeg, HumanoidJoint.LeftLowerLeg),
        new(HumanoidJoint.LeftLowerLeg, HumanoidJoint.LeftFoot),
        new(HumanoidJoint.RightUpperLeg, HumanoidJoint.RightLowerLeg),
        new(HumanoidJoint.RightLowerLeg, HumanoidJoint.RightFoot),
    };

    private static readonly HumanoidJoint[] ContactJoints =
    {
        HumanoidJoint.LeftFoot,
        HumanoidJoint.LeftToes,
        HumanoidJoint.RightFoot,
        HumanoidJoint.RightToes,
    };

    private static readonly Lazy<IReadOnlyList<Row>> Measured = new(MeasureAll);
    private static readonly Lazy<IReadOnlyList<Row>> ScenarioMeasured = new(MeasureScenarioClips);
    private static readonly Lazy<IReadOnlyList<Row>> RepairedMeasured = new(MeasureParkourRepaired);

    /// <summary>The two scenario clips on the three demo characters: 6 rows.</summary>
    private static IReadOnlyList<Row> ScenarioRows => ScenarioMeasured.Value;

    /// <summary>The repaired parkour clip on the three demo characters: 3 rows.</summary>
    private static IReadOnlyList<Row> RepairedRows => RepairedMeasured.Value;

    /// <summary>
    /// The bar tests gate the authored walk clip only. The generated demo clips still miss a bar
    /// (the clip's own frame-to-frame joint jump reaches 8.8 degrees on pose_puppet after the smoother
    /// keyframes, up from 41.7, and 14.1 degrees on parkour; the solve adds up to 10.8 degrees on
    /// pose_puppet and 21.3 degrees on parkour), so their rows stay in foot-contact.md as information.
    /// </summary>
    private static IReadOnlyList<Row> Gated => Measured.Value.Where(row => row.Clip == "soma_walk_demo").ToList();

    /// <summary>The four clips on the three demo characters: 12 rows.</summary>
    private static IReadOnlyList<Row> DemoRows
        => Measured.Value.Where(row => DemoFixtures.Contains(row.Fixture)).ToList();

    private sealed record Row(
        string Clip,
        string Fixture,
        int Frames,
        double HeightOff,
        double HeightOn,
        double DriftOff,
        double DriftOn,
        double SourceDrift,
        int PlantedFrames,
        int Intervals,
        double SegmentChange,
        string WorstSegment,
        double JumpOff,
        double JumpOn,
        double AddedJump,
        string AddedJumpAt,
        double SourceSegmentOff,
        double SourceSegmentOn,
        double LowestSoleMinOff,
        double LowestSoleMinOn,
        double LowestSoleMaxOff,
        double LowestSoleMaxOn,
        double MaxJointAngleChange,
        string MaxJointAngleAt,
        double MaxPositionChange,
        string MaxPositionAt,
        string LowestSoleFootOff,
        string LowestSoleFootOn)
    {
        public bool PassesFourBars =>
            DriftOn <= DriftBarMetres
            && HeightOn <= HeightBarMetres
            && SegmentChange <= SegmentChangeBarDegrees
            && AddedJump <= JumpBarDegrees;
    }

    // ---- Bars --------------------------------------------------------------------------

    [Fact]
    public void PlantedFootDrift_MeetsBar_WithContactSolve()
    {
        var rows = Gated;
        foreach (var row in rows)
        {
            Assert.True(
                row.DriftOn <= DriftBarMetres,
                $"{row.Clip} / {row.Fixture}: planted-foot drift {Mm(row.DriftOn)} mm with the solve on (bar 5 mm)");
        }

        // The IK-off baseline is above the bar on every row: the bar is not trivially met.
        Assert.Contains(rows, row => row.DriftOff > DriftBarMetres);
    }

    [Fact]
    public void PlantedFootHeightError_MeetsBar_WithContactSolve()
    {
        var rows = Gated;
        foreach (var row in rows)
        {
            Assert.True(
                row.HeightOn <= HeightBarMetres,
                $"{row.Clip} / {row.Fixture}: planted-foot height error {Mm(row.HeightOn)} mm with the solve on (bar 5 mm)");
        }

        Assert.True(rows.Max(row => row.HeightOff) > HeightBarMetres, "the IK-off baseline already meets the height bar");
    }

    [Fact]
    public void LegSegmentDirectionChange_MeetsBar_WithContactSolve()
    {
        var rows = Gated;
        foreach (var row in rows)
        {
            Assert.True(
                row.SegmentChange <= SegmentChangeBarDegrees,
                $"{row.Clip} / {row.Fixture}: leg segment direction change {F(row.SegmentChange)} deg ({row.WorstSegment}, bar 10 deg)");
        }
    }

    [Fact]
    public void AddedFrameToFrameJump_MeetsBar_WithContactSolve()
    {
        var rows = Gated;
        foreach (var row in rows)
        {
            Assert.True(
                row.AddedJump <= JumpBarDegrees,
                $"{row.Clip} / {row.Fixture}: added frame-to-frame jump {F(row.AddedJump)} deg at {row.AddedJumpAt} (bar 5 deg)");
        }
    }

    [Fact]
    public void DemoCharacters_OnlyTheWalkClipPassesAllFourBars()
    {
        var rows = DemoRows;
        Assert.Equal(12, rows.Count);
        var walk = rows.Where(row => row.Clip == "soma_walk_demo").ToList();
        Assert.Equal(3, walk.Count);
        foreach (var row in walk)
        {
            Assert.True(
                row.PassesFourBars,
                $"{row.Clip} / {row.Fixture}: drift {Mm(row.DriftOn)} mm, height {Mm(row.HeightOn)} mm, leg change {F(row.SegmentChange)} deg, added jump {F(row.AddedJump)} deg (bars 5 mm, 5 mm, 10 deg, 5 deg)");
        }

        foreach (var clip in new[] { "pose_puppet", "moving_chair", "parkour" })
        {
            var clipRows = rows.Where(row => row.Clip == clip).ToList();
            Assert.Equal(3, clipRows.Count);
            Assert.Contains(clipRows, row => !row.PassesFourBars);
        }
    }

    // ---- Scenario clips and the repaired parkour clip -------------------------------------

    [Fact]
    public void ScenarioClips_CarryNoPlantedLabels_AndFallBackToTheSourceClassification()
    {
        var rows = ScenarioRows;
        Assert.Equal(6, rows.Count);
        foreach (var clipFile in ScenarioClipFiles)
        {
            var clip = LoadScenarioClip(clipFile);
            Assert.Empty(clip.Phases);
            Assert.Null(clip.ToSomaClip().ContactLabelsPerFrame);
            Assert.Equal(61, clip.FrameCount);
            Assert.Equal(30f, clip.Fps);
        }

        foreach (var clipName in ScenarioClipNames)
        {
            var clipRows = rows.Where(row => row.Clip == clipName).ToList();
            Assert.Equal(DemoFixtures.Length, clipRows.Count);
            foreach (var fixture in DemoFixtures)
            {
                var row = Assert.Single(clipRows, item => item.Fixture == fixture);
                Assert.Equal(61, row.Frames);
                Assert.True(row.PlantedFrames > 0, $"{row.Clip} / {row.Fixture}: the E31 classification found no planted joint-frame");
            }
        }
    }

    [Fact]
    public void ScenarioClips_RecordTheMeasuredFourBars()
    {
        var rows = ScenarioRows;
        var sit = rows.Where(row => row.Clip == "sit_on_floor").ToList();
        Assert.Equal(DemoFixtures.Length, sit.Count);
        foreach (var row in sit)
        {
            Assert.True(
                row.PassesFourBars,
                $"sit_on_floor / {row.Fixture}: {RowBarVerdicts(row)} (bars 5 mm, 5 mm, 10 deg, 5 deg)");
            Assert.InRange(row.PlantedFrames, 1, int.MaxValue);
            Assert.InRange(row.Intervals, 1, int.MaxValue);
        }

        // stand_up fails the planted-foot drift bar on every demo character; the other three bars pass.
        var stand = rows.Where(row => row.Clip == "stand_up").ToList();
        Assert.Equal(DemoFixtures.Length, stand.Count);
        foreach (var row in stand)
        {
            Assert.True(
                row.DriftOn > DriftBarMetres,
                $"stand_up / {row.Fixture}: planted-foot drift {Mm(row.DriftOn)} mm met the 5 mm bar (the measured failure changed)");
            Assert.True(row.HeightOn <= HeightBarMetres, $"stand_up / {row.Fixture}: height {Mm(row.HeightOn)} mm (bar 5 mm)");
            Assert.True(row.SegmentChange <= SegmentChangeBarDegrees, $"stand_up / {row.Fixture}: leg segment change {F(row.SegmentChange)} deg ({row.WorstSegment}, bar 10 deg)");
            Assert.True(row.AddedJump <= JumpBarDegrees, $"stand_up / {row.Fixture}: added jump {F(row.AddedJump)} deg (bar 5 deg)");
            Assert.False(row.PassesFourBars, $"stand_up / {row.Fixture}: all four bars pass despite the drift failure");
        }
    }

    [Fact]
    public void RepairedParkourClip_IsFrameForFrameComparableToParkour()
    {
        var parkour = LoadClip("parkour.json");
        var repaired = LoadClip(RepairedParkourFile);
        Assert.Equal(411, repaired.FrameCount);
        Assert.Equal(30f, repaired.Fps);
        Assert.Equal(parkour.FrameCount, repaired.FrameCount);
        Assert.Equal(parkour.Fps, repaired.Fps);
        Assert.Equal(parkour.Captures, repaired.Captures);
        Assert.Empty(parkour.Phases);
        Assert.Empty(repaired.Phases);
        Assert.Null(parkour.ToSomaClip().ContactLabelsPerFrame);
        Assert.Null(repaired.ToSomaClip().ContactLabelsPerFrame);

        // Only the vault keyframes 268-327 differ; every other keyframe is identical.
        var differing = new List<int>();
        Assert.Equal(parkour.Keyframes.Count, repaired.Keyframes.Count);
        for (var i = 0; i < parkour.Keyframes.Count; i++)
        {
            var before = parkour.Keyframes[i];
            var after = repaired.Keyframes[i];
            Assert.Equal(before.Frame, after.Frame);
            if (before.RootOffset != after.RootOffset || !SameRotations(before.Rotations, after.Rotations))
            {
                differing.Add(before.Frame);
            }
        }

        Assert.NotEmpty(differing);
        Assert.All(differing, frame => Assert.InRange(frame, 268, 327));
        Assert.Contains(268, differing);
        Assert.Contains(327, differing);
    }

    [Fact]
    public void RepairedParkourClip_RecordsTheMeasuredRows()
    {
        var rows = RepairedRows;
        Assert.Equal(DemoFixtures.Length, rows.Count);
        foreach (var fixture in DemoFixtures)
        {
            var row = Assert.Single(rows, item => item.Fixture == fixture);
            var parkour = Measured.Value.Single(item => item.Clip == "parkour" && item.Fixture == fixture);
            Assert.Equal(RepairedParkourName, row.Clip);
            Assert.Equal(411, row.Frames);
            Assert.Equal(442, row.PlantedFrames);
            Assert.Equal(42, row.Intervals);
            Assert.True(row.HeightOn > HeightBarMetres, $"parkour-repaired / {fixture}: height {Mm(row.HeightOn)} mm meets the 5 mm bar");
            Assert.True(row.SegmentChange > SegmentChangeBarDegrees, $"parkour-repaired / {fixture}: leg segment change {F(row.SegmentChange)} deg meets the 10 deg bar");
            Assert.True(row.AddedJump > JumpBarDegrees, $"parkour-repaired / {fixture}: added jump {F(row.AddedJump)} deg meets the 5 deg bar");
            Assert.Equal(fixture == "Seed-san", row.DriftOn <= DriftBarMetres);
            Assert.Equal(parkour.PassesFourBars, row.PassesFourBars);
        }
    }

    // ---- Opt-in surface ----------------------------------------------------------------

    [Fact]
    public void ContactSolve_IsOptIn_AndOffPathMatchesTheDisabledOptions()
    {
        var clip = LoadClip("pose_puppet.json").ToSomaClip();
        var target = TestRigs.SkeletonFor("humanis-default.vrm");
        var off = TransferClip.Transfer(clip, target);
        var disabled = TransferClip.Transfer(clip, target, new ContactIkOptions { Enable = false });
        var on = TransferClip.Transfer(clip, target, new ContactIkOptions());

        Assert.False(off.ContactIkApplied);
        Assert.False(disabled.ContactIkApplied);
        Assert.True(on.ContactIkApplied);
        Assert.Equal(off.Poses.Count, on.Poses.Count);

        var changed = false;
        for (var frame = 0; frame < off.Poses.Count; frame++)
        {
            Assert.Equal(off.Poses[frame].RootTranslation, disabled.Poses[frame].RootTranslation);
            for (var joint = 0; joint < target.Count; joint++)
            {
                Assert.True(
                    QuaternionMath.AngleBetweenDegrees(off.Poses[frame].LocalRotations[joint], disabled.Poses[frame].LocalRotations[joint]) <= 1e-5,
                    $"frame {frame} joint {target.SemanticOf(joint)}: Enable = false changed the pose");
                if (QuaternionMath.AngleBetweenDegrees(off.Poses[frame].LocalRotations[joint], on.Poses[frame].LocalRotations[joint]) > 0.01)
                {
                    changed = true;
                }
            }
        }

        Assert.True(changed, "the solve with default options did not change any local rotation");
    }

    [Fact]
    public void Weights_Zero_LeavesThatLegOnTheFkPose()
    {
        var clip = LoadClip("source-clip-demo.json").ToSomaClip();
        var target = TestRigs.SkeletonFor("humanis-default.vrm");
        var off = TransferClip.Transfer(clip, target);
        var options = new ContactIkOptions
        {
            Weights = new Dictionary<HumanoidJoint, float> { [HumanoidJoint.LeftFoot] = 0f },
        };
        var on = TransferClip.Transfer(clip, target, options);

        var leftLeg = new[] { HumanoidJoint.LeftUpperLeg, HumanoidJoint.LeftLowerLeg, HumanoidJoint.LeftFoot };
        var rightLeg = new[] { HumanoidJoint.RightUpperLeg, HumanoidJoint.RightLowerLeg, HumanoidJoint.RightFoot };
        var rightChanged = false;
        for (var frame = 0; frame < off.Poses.Count; frame++)
        {
            foreach (var joint in leftLeg)
            {
                var index = target.IndexOf(joint);
                Assert.True(
                    QuaternionMath.AngleBetweenDegrees(off.Poses[frame].LocalRotations[index], on.Poses[frame].LocalRotations[index]) <= 1e-5,
                    $"frame {frame}: the left leg moved with the left foot weight at 0 ({joint})");
            }

            foreach (var joint in rightLeg)
            {
                var index = target.IndexOf(joint);
                if (QuaternionMath.AngleBetweenDegrees(off.Poses[frame].LocalRotations[index], on.Poses[frame].LocalRotations[index]) > 0.01)
                {
                    rightChanged = true;
                }
            }
        }

        Assert.True(rightChanged, "the right leg did not move with its default weight");
    }

    [Fact]
    public void Options_RejectOutOfRangeValues()
    {
        var clip = LoadClip("pose_puppet.json").ToSomaClip();
        var target = TestRigs.SkeletonFor("humanis-default.vrm");
        Assert.Throws<ArgumentOutOfRangeException>(() => TransferClip.Transfer(clip, target, new ContactIkOptions { BlendFrames = -1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => TransferClip.Transfer(clip, target, new ContactIkOptions { RootHeightSmoothing = 0f }));
        Assert.Throws<ArgumentOutOfRangeException>(() => TransferClip.Transfer(clip, target, new ContactIkOptions { MinKneeBendDegrees = 60f }));
        Assert.Throws<ArgumentException>(() => TransferClip.Transfer(clip, target, new ContactIkOptions
        {
            Weights = new Dictionary<HumanoidJoint, float> { [HumanoidJoint.LeftHand] = 0.5f },
        }));
        Assert.Throws<ArgumentOutOfRangeException>(() => TransferClip.Transfer(clip, target, new ContactIkOptions
        {
            Weights = new Dictionary<HumanoidJoint, float> { [HumanoidJoint.LeftFoot] = 1.5f },
        }));
        Assert.Throws<ArgumentOutOfRangeException>(() => TransferClip.Transfer(clip, target, new ContactIkOptions { HysteresisHeight = -0.1f }));
    }

    // ---- Contacts ----------------------------------------------------------------------

    [Fact]
    public void ResolvePlantedContacts_UsesTheProducerLabel_WhereOneExists()
    {
        var soma = SomaAdapter.Skeleton;
        var clip = LoadClip("pose_puppet.json");
        var somaClip = clip.ToSomaClip();
        var sourcePoses = SampleSource(clip);
        Assert.NotNull(somaClip.ContactLabelsPerFrame);

        var planted = FootContactSolver.ResolvePlantedContacts(somaClip, soma, sourcePoses);
        for (var frame = 0; frame <= 3; frame++)
        {
            foreach (var joint in ContactJoints)
            {
                Assert.True(
                    Contains(planted[frame], joint),
                    $"frame {frame}: {joint} is labelled planted in the stand phase but not in the resolved set");
            }
        }
    }

    [Fact]
    public void ResolvePlantedContacts_E31Fallback_HysteresisKeepsAPlantedJoint()
    {
        var soma = SomaAdapter.Skeleton;
        var rest = soma.RestPose();
        var raised = new Pose(
            (Quaternion[])rest.LocalRotations.Clone(),
            rest.RootTranslation + new Vector3(0f, 0.0205f, 0f));
        var frames = new[] { SomaAdapter.Encode(rest), SomaAdapter.Encode(raised) };
        var clip = new SomaClip("hysteresis", 5f, frames);
        var sourcePoses = new[] { SomaAdapter.Decode(frames[0]), SomaAdapter.Decode(frames[1]) };

        var withHysteresis = FootContactSolver.ResolvePlantedContacts(clip, soma, sourcePoses);
        var without = FootContactSolver.ResolvePlantedContacts(
            clip,
            soma,
            sourcePoses,
            new ContactIkOptions { HysteresisHeight = 0f, HysteresisVelocity = 0f });

        Assert.True(Contains(withHysteresis[0], HumanoidJoint.LeftFoot), "frame 0 at rest is planted by E31");
        Assert.True(
            Contains(withHysteresis[1], HumanoidJoint.LeftFoot),
            "frame 1 at a 20.5 mm gap stays planted inside the 1 mm hysteresis band");
        Assert.False(
            Contains(without[1], HumanoidJoint.LeftFoot),
            "frame 1 at a 20.5 mm gap is outside E31 without the hysteresis band");
    }

    // ---- Extension clamp ----------------------------------------------------------------

    [Fact]
    public void ExtensionClamp_LeavesTheMinimumKneeBend_WhenTheAnchorIsOutOfReach()
    {
        var soma = SomaAdapter.Skeleton;
        var rest = soma.RestPose();
        var frames = new List<SomaPose>();
        var labels = new List<IReadOnlyCollection<HumanoidJoint>?>();
        for (var frame = 0; frame < 60; frame++)
        {
            var pose = new Pose(
                (Quaternion[])rest.LocalRotations.Clone(),
                rest.RootTranslation + new Vector3(0.004f * frame, 0f, 0f));
            frames.Add(SomaAdapter.Encode(pose));
            labels.Add(ContactJoints);
        }

        var clip = new SomaClip("slide", 30f, frames, labels);
        var sourcePoses = SampleSource(clip);
        var target = TestRigs.SkeletonFor("humanis-default.vrm");
        var off = TransferClip.Transfer(clip, target);
        var options = new ContactIkOptions();
        var solved = FootContactSolver.Solve(clip, soma, sourcePoses, target, off.Poses, options);

        var upper = target.IndexOf(HumanoidJoint.LeftUpperLeg);
        var lower = target.IndexOf(HumanoidJoint.LeftLowerLeg);
        var foot = target.IndexOf(HumanoidJoint.LeftFoot);
        var upperLength = Vector3.Distance(target.RestPosition(upper), target.RestPosition(lower));
        var lowerLength = Vector3.Distance(target.RestPosition(lower), target.RestPosition(foot));
        var maxReach = MathF.Sqrt(
            upperLength * upperLength + lowerLength * lowerLength
            + 2f * upperLength * lowerLength * MathF.Cos(options.MinKneeBendDegrees * MathF.PI / 180f));

        var last = solved[^1].JointPositions!;
        var hip = last[upper];
        var knee = last[lower];
        var ankle = last[foot];
        var distance = Vector3.Distance(hip, ankle);
        Assert.True(distance <= maxReach + 1e-3f, $"hip-to-ankle distance {distance} exceeds the clamped reach {maxReach}");
        var bend = KneeBendDegrees(hip, knee, ankle);
        Assert.True(bend >= options.MinKneeBendDegrees - 0.1, $"knee bend {bend:F2} deg fell below the {options.MinKneeBendDegrees} deg clamp");
    }

    // ---- Report -------------------------------------------------------------------------

    [Fact]
    public void FootContact_WriteReport_WhenRequested()
    {
        var path = Environment.GetEnvironmentVariable("VRM_WRITE_FOOT_CONTACT");
        if (string.IsNullOrEmpty(path))
        {
            return;
        }

        File.WriteAllText(path, BuildReportMarkdown(Measured.Value));
    }

    // ---- Measurement --------------------------------------------------------------------

    private static IReadOnlyList<Row> MeasureAll()
    {
        var rows = new List<Row>();
        foreach (var clipFile in ClipFiles)
        {
            var clip = LoadClip(clipFile);
            foreach (var fixtureFile in TestRigs.AllFixtureFiles)
            {
                rows.Add(MeasureRow(clip, clipFile, fixtureFile));
            }
        }

        return rows;
    }

    private static IReadOnlyList<Row> MeasureScenarioClips()
    {
        var rows = new List<Row>();
        foreach (var clipFile in ScenarioClipFiles)
        {
            var clip = LoadScenarioClip(clipFile);
            foreach (var fixture in DemoFixtures)
            {
                rows.Add(MeasureRow(clip, clipFile, DemoFixtureFile(fixture)));
            }
        }

        return rows;
    }

    private static IReadOnlyList<Row> MeasureParkourRepaired()
    {
        var clip = LoadClip(RepairedParkourFile);
        var rows = new List<Row>();
        foreach (var fixture in DemoFixtures)
        {
            rows.Add(MeasureRow(clip, RepairedParkourFile, DemoFixtureFile(fixture)));
        }

        return rows;
    }

    private static Row MeasureRow(SourceClip clip, string clipFile, string fixtureFile)
    {
        var soma = SomaAdapter.Skeleton;
        var somaClip = clip.ToSomaClip();
        var sourcePoses = SampleSource(clip);
        var target = TestRigs.SkeletonFor(fixtureFile);
        var off = TransferClip.Transfer(somaClip, target);
        var on = TransferClip.Transfer(somaClip, target, new ContactIkOptions());
        Assert.False(off.ContactIkApplied);
        Assert.True(on.ContactIkApplied);

        var reportOff = SourceRelativeMetrics.Evaluate(soma, target, sourcePoses, off.Poses, somaClip.ContactLabelsPerFrame, clip.Fps);
        var reportOn = SourceRelativeMetrics.Evaluate(soma, target, sourcePoses, on.Poses, somaClip.ContactLabelsPerFrame, clip.Fps);

        double maxSegmentChange = 0.0;
        var worstSegment = "-";
        for (var frame = 0; frame < clip.FrameCount; frame++)
        {
            var errors = SourceRelativeMetrics.SegmentDirectionErrors(target, off.Poses[frame], target, on.Poses[frame]);
            foreach (var segment in LegSegments)
            {
                if (errors.TryGetValue(segment, out var value) && value > maxSegmentChange)
                {
                    maxSegmentChange = value;
                    worstSegment = segment.ToString();
                }
            }
        }

        double jumpOff = 0.0, jumpOn = 0.0, addedJump = 0.0;
        var addedAt = "-";
        for (var frame = 1; frame < clip.FrameCount; frame++)
        {
            for (var joint = 0; joint < target.Count; joint++)
            {
                var offAngle = QuaternionMath.AngleBetweenDegrees(off.Poses[frame - 1].LocalRotations[joint], off.Poses[frame].LocalRotations[joint]);
                var onAngle = QuaternionMath.AngleBetweenDegrees(on.Poses[frame - 1].LocalRotations[joint], on.Poses[frame].LocalRotations[joint]);
                if (offAngle > jumpOff)
                {
                    jumpOff = offAngle;
                }

                if (onAngle > jumpOn)
                {
                    jumpOn = onAngle;
                }

                if (onAngle - offAngle > addedJump)
                {
                    addedJump = onAngle - offAngle;
                    addedAt = $"frame {frame} {target.SemanticOf(joint)}";
                }
            }
        }

        double maxJointAngle = 0.0, maxPosition = 0.0;
        var maxJointAngleAt = "-";
        var maxPositionAt = "-";
        for (var frame = 0; frame < clip.FrameCount; frame++)
        {
            var offPositions = target.JointPositions(off.Poses[frame]);
            var onPositions = target.JointPositions(on.Poses[frame]);
            for (var joint = 0; joint < target.Count; joint++)
            {
                var angle = QuaternionMath.AngleBetweenDegrees(off.Poses[frame].LocalRotations[joint], on.Poses[frame].LocalRotations[joint]);
                if (angle > maxJointAngle)
                {
                    maxJointAngle = angle;
                    maxJointAngleAt = $"frame {frame} {target.SemanticOf(joint)}";
                }

                var distance = (double)Vector3.Distance(offPositions[joint], onPositions[joint]);
                if (distance > maxPosition)
                {
                    maxPosition = distance;
                    maxPositionAt = $"frame {frame} {target.SemanticOf(joint)}";
                }
            }
        }

        return new Row(
            clip.Name ?? clipFile,
            Path.GetFileNameWithoutExtension(fixtureFile),
            clip.FrameCount,
            reportOff.PlantedFootHeightErrorMetres,
            reportOn.PlantedFootHeightErrorMetres,
            reportOff.PlantedFootDriftMetres,
            reportOn.PlantedFootDriftMetres,
            reportOff.SourcePlantedFootDriftMetres,
            reportOff.PlantedJointFrameCount,
            reportOff.PlantedIntervalCount,
            maxSegmentChange,
            worstSegment,
            jumpOff,
            jumpOn,
            addedJump,
            addedAt,
            reportOff.MaxSegmentDirectionErrorDegrees,
            reportOn.MaxSegmentDirectionErrorDegrees,
            reportOff.LowestSoleGapMinMetres,
            reportOn.LowestSoleGapMinMetres,
            reportOff.LowestSoleGapMaxMetres,
            reportOn.LowestSoleGapMaxMetres,
            maxJointAngle,
            maxJointAngleAt,
            maxPosition,
            maxPositionAt,
            LowestSoleFoot(target, off.Poses, reportOff.LowestSoleFrame),
            LowestSoleFoot(target, on.Poses, reportOn.LowestSoleFrame));
    }

    /// <summary>The contact joint with the lowest gap on <paramref name="frame"/>.</summary>
    private static string LowestSoleFoot(Skeleton target, IReadOnlyList<Pose> poses, int frame)
    {
        if (frame < 0 || frame >= poses.Count)
        {
            return "-";
        }

        var positions = target.JointPositions(poses[frame]);
        double lowest = double.PositiveInfinity;
        var foot = "-";
        foreach (var contact in ContactJoints)
        {
            var index = target.IndexOf(contact);
            if (index < 0)
            {
                continue;
            }

            var gap = positions[index].Y - target.RestPosition(index).Y;
            if (gap < lowest)
            {
                lowest = gap;
                foot = contact.ToString();
            }
        }

        return foot;
    }

    private static string DemoFixtureFile(string fixture) => fixture + ".vrm";

    private static SourceClip LoadClip(string file)
        => SourceClip.Load(Path.Combine(AppContext.BaseDirectory, "demo-clips", file));

    private static SourceClip LoadScenarioClip(string file)
        => SourceClip.Load(Path.Combine(AppContext.BaseDirectory, "scenario-clips", file));

    private static List<Pose> SampleSource(SourceClip clip)
    {
        var soma = SomaAdapter.Skeleton;
        var rest = soma.RestPosition(soma.RootIndex);
        var poses = new List<Pose>(clip.FrameCount);
        for (var frame = 0; frame < clip.FrameCount; frame++)
        {
            poses.Add(clip.Sample(frame, soma, rest));
        }

        return poses;
    }

    private static List<Pose> SampleSource(SomaClip clip)
    {
        var poses = new List<Pose>(clip.FrameCount);
        for (var frame = 0; frame < clip.FrameCount; frame++)
        {
            poses.Add(SomaAdapter.Decode(clip.Frames[frame], clip.RotationConvention, clip.RestReference));
        }

        return poses;
    }

    private static bool SameRotations(
        IReadOnlyDictionary<HumanoidJoint, Quaternion> a,
        IReadOnlyDictionary<HumanoidJoint, Quaternion> b)
    {
        if (a.Count != b.Count)
        {
            return false;
        }

        foreach (var (joint, rotation) in a)
        {
            if (!b.TryGetValue(joint, out var other) || other != rotation)
            {
                return false;
            }
        }

        return true;
    }

    private static bool Contains(IReadOnlyCollection<HumanoidJoint> set, HumanoidJoint joint)
    {
        foreach (var item in set)
        {
            if (item == joint)
            {
                return true;
            }
        }

        return false;
    }

    private static double KneeBendDegrees(Vector3 hip, Vector3 knee, Vector3 ankle)
    {
        var a = Vector3.Normalize(hip - knee);
        var b = Vector3.Normalize(ankle - knee);
        var dot = Math.Clamp((double)Vector3.Dot(a, b), -1.0, 1.0);
        var interior = Math.Acos(dot) * (180.0 / Math.PI);
        return 180.0 - interior;
    }

    // ---- Markdown report ----------------------------------------------------------------

    private static string BuildReportMarkdown(IReadOnlyList<Row> rows)
    {
        var builder = new StringBuilder();
        builder.AppendLine("# Foot contact solve and two-bone leg IK");
        builder.AppendLine();
        builder.AppendLine("Measured by `tests/VrmSomaRetarget.Tests/FootContactTests.cs` from the four committed clips in");
        builder.AppendLine("`tools/visual-clip-generator/` (`source-clip-demo.json`, `demo-clips/pose_puppet.json`,");
        builder.AppendLine("`demo-clips/moving_chair.json`, `demo-clips/parkour.json`) on all seven VRM fixtures, and from");
        builder.AppendLine("the two scenario clips (`scenario-clips/sit_on_floor.json`, `scenario-clips/stand_up.json`) and");
        builder.AppendLine("the repaired parkour clip (`demo-clips/parkour-repaired.json`) on the three demo characters. The");
        builder.AppendLine("in-place fixture (`source-clip-demo-inplace.json`) is measured on the three demo characters by");
        builder.AppendLine("`tests/VrmSomaRetarget.Tests/InPlaceFootContactTests.cs`; the floor-clamp pass is measured on");
        builder.AppendLine("`pose_puppet` by `tests/VrmSomaRetarget.Tests/FloorClampTests.cs`.");
        builder.AppendLine("Each clip frame is sampled on the SOMA 30-joint skeleton and transferred to the fixture with");
        builder.AppendLine("`TransferClip.Transfer`; the solve is the opt-in second pass of");
        builder.AppendLine("`TransferClip.Transfer(clip, target, new ContactIkOptions())`");
        builder.AppendLine("(`src/VrmSomaRetarget/Retarget/FootContactSolver.cs`, [docs/MATH.md](../MATH.md) section 11.8).");
        builder.AppendLine("Every row reports the IK-off transfer (`TransferClip.Transfer(clip, target)`) as the baseline next");
        builder.AppendLine("to the IK-on result.");
        builder.AppendLine();
        builder.AppendLine("## Definitions [DERIVED]");
        builder.AppendLine();
        builder.AppendLine("- **Planted-foot height error and drift** — the section 11.7 metrics, evaluated on the IK-on poses");
        builder.AppendLine("  with the same planted set (the clip's `phases[].planted` labels where present, the source's E31");
        builder.AppendLine("  classification elsewhere). Height error is `|target gap - source gap|`; drift is the largest");
        builder.AppendLine("  horizontal (XZ) distance of a target contact joint from its position at its planted interval's first");
        builder.AppendLine("  frame. Reported as the maximum over planted joint-frames and intervals. **Bars: 5 mm each**.");
        builder.AppendLine("- **Leg segment direction change** — for the four leg segments on each side (`upperLeg -> lowerLeg`,");
        builder.AppendLine("  `lowerLeg -> foot`), the angle between the IK-on target's segment direction and the IK-off target's");
        builder.AppendLine("  same segment direction, each from its own forward kinematics; the maximum over segments and frames.");
        builder.AppendLine("  **Bar: 10 degrees** — the solve must not turn the limb away from the FK pose.");
        builder.AppendLine("- **Added frame-to-frame jump** — for every joint and every frame after the first, the local-rotation");
        builder.AppendLine("  angle `2 atan2(|q1 - q2|, |q1 + q2|)` of the IK-on pose minus the same angle of the IK-off pose; the");
        builder.AppendLine("  maximum increase over joints and frames. **Bar: 5 degrees.** The clips' own jumps reach 7.14 to");
        builder.AppendLine("  14.07 degrees, so an absolute 5 degree bound is not a property of the clips; the bar is the jump the");
        builder.AppendLine("  solve adds above the baseline.");
        builder.AppendLine("- **Source-relative segment direction error** — the section 11.7 metric (target against source, eight");
        builder.AppendLine("  segments), shown before and after because the solve deliberately moves the legs: the source's own");
        builder.AppendLine("  planted feet slide (source drift up to 101.99 mm) while the IK holds the target's feet. The 6 degree");
        builder.AppendLine("  bar of section 11.7 is the IK-off bar; the IK-on numbers are reported, not gated.");
        builder.AppendLine("- **Lowest sole gap** — the section 11.7 metric, shown before and after.");
        builder.AppendLine();
        builder.AppendLine("The defaults measured here: `BlendFrames = 5`, `RootHeightSmoothing = 0.6`,");
        builder.AppendLine("`MinKneeBendDegrees = 4`, `HysteresisHeight = 0.001` m, `HysteresisVelocity = 0.005` m/s.");
        builder.AppendLine();
        builder.AppendLine("## Measured on the four clips x seven fixtures [NUM]");
        builder.AppendLine();
        builder.AppendLine("| clip | fixture | frames | height err off (mm) | height err on (mm) | drift off (mm) | drift on (mm) | source drift (mm) | leg segment change (deg) | worst segment | added jump (deg) |");
        builder.AppendLine("| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | ---: |");
        foreach (var row in rows)
        {
            builder.AppendLine(
                $"| {row.Clip} | {row.Fixture} | {row.Frames} | {Mm(row.HeightOff)} | {Mm(row.HeightOn)} | "
                + $"{Mm(row.DriftOff)} | {Mm(row.DriftOn)} | {Mm(row.SourceDrift)} | {F(row.SegmentChange)} | {row.WorstSegment} | {F(row.AddedJump)} |");
        }

        builder.AppendLine();
        builder.AppendLine("| clip | fixture | planted joint-frames | intervals | max jump off (deg) | max jump on (deg) | source segment err off (deg) | source segment err on (deg) | lowest sole min off (mm) | lowest sole min on (mm) | lowest sole max off (mm) | lowest sole max on (mm) |");
        builder.AppendLine("| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
        foreach (var row in rows)
        {
            builder.AppendLine(
                $"| {row.Clip} | {row.Fixture} | {row.PlantedFrames} | {row.Intervals} | {F(row.JumpOff)} | {F(row.JumpOn)} | "
                + $"{F(row.SourceSegmentOff)} | {F(row.SourceSegmentOn)} | {Mm1(row.LowestSoleMinOff)} | {Mm1(row.LowestSoleMinOn)} | "
                + $"{Mm1(row.LowestSoleMaxOff)} | {Mm1(row.LowestSoleMaxOn)} |");
        }

        builder.AppendLine();
        builder.AppendLine("### Bars [NUM]");
        builder.AppendLine();
        var driftPassOff = rows.Count(row => row.DriftOff <= DriftBarMetres);
        var driftPassOn = rows.Count(row => row.DriftOn <= DriftBarMetres);
        var heightPassOff = rows.Count(row => row.HeightOff <= HeightBarMetres);
        var heightPassOn = rows.Count(row => row.HeightOn <= HeightBarMetres);
        var segmentPass = rows.Count(row => row.SegmentChange <= SegmentChangeBarDegrees);
        var jumpPass = rows.Count(row => row.AddedJump <= JumpBarDegrees);
        var sourceSegmentOff = rows.Count(row => row.SourceSegmentOff <= 6.0);
        var sourceSegmentOn = rows.Count(row => row.SourceSegmentOn <= 6.0);
        builder.AppendLine($"| bar | IK off | IK on |");
        builder.AppendLine("| --- | --- | --- |");
        builder.AppendLine($"| planted-foot drift <= 5 mm | {driftPassOff}/28 rows pass (worst {Mm(rows.Max(row => row.DriftOff))} mm) | {driftPassOn}/28 rows pass (worst {Mm(rows.Max(row => row.DriftOn))} mm) |");
        builder.AppendLine($"| planted-foot height error <= 5 mm | {heightPassOff}/28 rows pass (worst {Mm(rows.Max(row => row.HeightOff))} mm) | {heightPassOn}/28 rows pass (worst {Mm(rows.Max(row => row.HeightOn))} mm) |");
        builder.AppendLine($"| leg segment direction change <= 10 deg | not applicable (the FK pose itself) | {segmentPass}/28 rows pass (worst {F(rows.Max(row => row.SegmentChange))} deg) |");
        builder.AppendLine($"| added frame-to-frame jump <= 5 deg | not applicable (the IK-off pose itself) | {jumpPass}/28 rows pass (worst {F(rows.Max(row => row.AddedJump))} deg) |");
        builder.AppendLine($"| source-relative segment direction err <= 6 deg (section 11.7) | {sourceSegmentOff}/28 rows pass (worst {F(rows.Max(row => row.SourceSegmentOff))} deg) | {sourceSegmentOn}/28 rows pass (worst {F(rows.Max(row => row.SourceSegmentOn))} deg) |");
        builder.AppendLine();
        builder.AppendLine("The source-relative 6 degree bar is the IK-off bar; with the solve on the legs follow the planted");
        builder.AppendLine("feet instead of the sliding source feet, so the source-relative leg error grows (up to");
        builder.AppendLine($"{F(rows.Max(row => row.SourceSegmentOn))} deg). It is reported before and after, not gated.");
        builder.AppendLine();
        var worstSegment = rows.MaxBy(row => row.SegmentChange)!;
        var worstHeight = rows.MaxBy(row => row.HeightOn)!;
        var worstDrift = rows.MaxBy(row => row.DriftOn)!;
        var worstAdded = rows.MaxBy(row => row.AddedJump)!;
        var worstSourceSegment = rows.MaxBy(row => row.SourceSegmentOn)!;
        builder.AppendLine("Worst rows with the solve on:");
        builder.AppendLine();
        builder.AppendLine($"- leg segment direction change: {F(worstSegment.SegmentChange)} deg on {worstSegment.Clip} / {worstSegment.Fixture} ({worstSegment.WorstSegment}).");
        builder.AppendLine($"- planted-foot height error: {Mm(worstHeight.HeightOn)} mm on {worstHeight.Clip} / {worstHeight.Fixture} (IK off {Mm(worstHeight.HeightOff)} mm).");
        builder.AppendLine($"- planted-foot drift: {Mm(worstDrift.DriftOn)} mm on {worstDrift.Clip} / {worstDrift.Fixture} (IK off {Mm(worstDrift.DriftOff)} mm, source drift {Mm(worstDrift.SourceDrift)} mm).");
        builder.AppendLine($"- added frame-to-frame jump: {F(worstAdded.AddedJump)} deg on {worstAdded.Clip} / {worstAdded.Fixture} at {worstAdded.AddedJumpAt}.");
        builder.AppendLine($"- source-relative segment direction error: {F(worstSourceSegment.SourceSegmentOn)} deg on {worstSourceSegment.Clip} / {worstSourceSegment.Fixture} (IK off {F(worstSourceSegment.SourceSegmentOff)} deg).");
        builder.AppendLine();
        var demoRows = rows.Where(row => DemoFixtures.Contains(row.Fixture)).ToList();
        builder.AppendLine("### Demo pipeline switch and the three demo characters [NUM]");
        builder.AppendLine();
        builder.AppendLine("`tools/visual-clip-generator` takes an opt-in `--contact-ik` switch (default off) that passes");
        builder.AppendLine("`new ContactIkOptions()` to `TransferClip.Transfer` in place of the IK-off transfer. The switch is");
        builder.AppendLine("documented in `tools/visual-clip-generator/README.md`; with it absent, the tool's `.vrma` and");
        builder.AppendLine("`.expected.json` output is byte-identical to the transfer without options");
        builder.AppendLine("(`VisualClipGeneratorContactIkTests`). Since the 2026-12-29 media refresh the committed walk demo");
        builder.AppendLine("data and media (`tools/unity-visual-check/Assets/VisualCheckDataDemo/` and");
        builder.AppendLine("`docs/media/demo-walk.*`) are the `--contact-ik` render; the three MotionBricks clips stay IK off.");
        builder.AppendLine();
        builder.AppendLine("The table is the same measurement restricted to the three demo characters (`humanis-default`,");
        builder.AppendLine("`Seed-san`, `Sakurada_Fumiriya`), plus the pose difference between the IK-off and IK-on clips.");
        builder.AppendLine();
        builder.AppendLine("| clip | character | frames | height err off (mm) | height err on (mm) | drift off (mm) | drift on (mm) | source drift (mm) | leg segment change (deg) | worst segment | added jump (deg) |");
        builder.AppendLine("| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | ---: |");
        foreach (var row in demoRows)
        {
            builder.AppendLine(
                $"| {row.Clip} | {row.Fixture} | {row.Frames} | {Mm(row.HeightOff)} | {Mm(row.HeightOn)} | "
                + $"{Mm(row.DriftOff)} | {Mm(row.DriftOn)} | {Mm(row.SourceDrift)} | {F(row.SegmentChange)} | {row.WorstSegment} | {F(row.AddedJump)} |");
        }

        builder.AppendLine();
        builder.AppendLine("| clip | character | planted joint-frames | intervals | max jump off (deg) | max jump on (deg) | source segment err off (deg) | source segment err on (deg) | lowest sole min off (mm) | lowest sole min on (mm) | lowest sole max off (mm) | lowest sole max on (mm) |");
        builder.AppendLine("| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
        foreach (var row in demoRows)
        {
            builder.AppendLine(
                $"| {row.Clip} | {row.Fixture} | {row.PlantedFrames} | {row.Intervals} | {F(row.JumpOff)} | {F(row.JumpOn)} | "
                + $"{F(row.SourceSegmentOff)} | {F(row.SourceSegmentOn)} | {Mm1(row.LowestSoleMinOff)} | {Mm1(row.LowestSoleMinOn)} | "
                + $"{Mm1(row.LowestSoleMaxOff)} | {Mm1(row.LowestSoleMaxOn)} |");
        }

        builder.AppendLine();
        builder.AppendLine("| clip | character | max joint angle change (deg) | worst joint angle | max joint position change (mm) | worst joint position |");
        builder.AppendLine("| --- | --- | ---: | --- | ---: | --- |");
        foreach (var row in demoRows)
        {
            builder.AppendLine(
                $"| {row.Clip} | {row.Fixture} | {F(row.MaxJointAngleChange, 2)} | {row.MaxJointAngleAt} | "
                + $"{Mm(row.MaxPositionChange)} | {row.MaxPositionAt} |");
        }

        builder.AppendLine();
        builder.AppendLine("**Pose difference** — the largest local-rotation angle change between the IK-off and IK-on poses");
        builder.AppendLine("(over every joint and frame) and the largest world joint-position change (after the root-height");
        builder.AppendLine("correction and the leg IK). The solve changes only the two leg chains and the root height: every");
        builder.AppendLine("other joint keeps its IK-off local rotation, so its position moves only with the root and the leg.");
        builder.AppendLine();
        builder.AppendLine("| clip | drift <= 5 mm | height <= 5 mm | leg change <= 10 deg | added jump <= 5 deg | all four bars | per-clip default |");
        builder.AppendLine("| --- | ---: | ---: | ---: | ---: | --- | --- |");
        foreach (var clip in ClipNames)
        {
            var clipRows = demoRows.Where(row => row.Clip == clip).ToList();
            var drift = clipRows.Count(row => row.DriftOn <= DriftBarMetres);
            var height = clipRows.Count(row => row.HeightOn <= HeightBarMetres);
            var segment = clipRows.Count(row => row.SegmentChange <= SegmentChangeBarDegrees);
            var jump = clipRows.Count(row => row.AddedJump <= JumpBarDegrees);
            var all = clipRows.Count > 0 && clipRows.All(row => row.PassesFourBars);
            builder.AppendLine(
                $"| {clip} | {drift}/3 | {height}/3 | {segment}/3 | {jump}/3 | {(all ? "yes" : "no")} | "
                + $"{(all ? "`--contact-ik`" : "IK off")} |");
        }

        builder.AppendLine();
        builder.AppendLine("The four bars are the gated bars of `FootContactTests`; the source-relative segment error and the");
        builder.AppendLine("lowest sole gap are reported above, not gated. The rule is `--contact-ik` only when all four bars");
        builder.AppendLine("pass on all three demo characters. The visible change is the leg and foot being held at the");
        builder.AppendLine("planted anchor plus the vertical root correction:");
        builder.AppendLine();
        foreach (var clip in ClipNames)
        {
            var clipRows = demoRows.Where(row => row.Clip == clip).ToList();
            var worstAngle = clipRows.MaxBy(row => row.MaxJointAngleChange)!;
            var worstPosition = clipRows.MaxBy(row => row.MaxPositionChange)!;
            var all = clipRows.Count > 0 && clipRows.All(row => row.PassesFourBars);
            builder.AppendLine(
                $"- **{clip}** — {(all ? "all four bars pass on all three characters" : "at least one bar fails on the three characters")}; "
                + $"max joint angle change {F(worstAngle.MaxJointAngleChange, 2)} deg at {worstAngle.MaxJointAngleAt} ({worstAngle.Fixture}), "
                + $"max joint position change {Mm(worstPosition.MaxPositionChange)} mm at {worstPosition.MaxPositionAt} ({worstPosition.Fixture}).");
        }

        builder.AppendLine();
        builder.AppendLine("**Recorded per-clip default (2026-12-29).** The evidence-backed recommendation above is adopted");
        builder.AppendLine("as the per-clip default and is reversible:");
        builder.AppendLine();
        builder.AppendLine("- **`--contact-ik`** — `soma_walk_demo` and the `sit_on_floor` scenario clip: all four bars pass on");
        builder.AppendLine("  3/3 demo characters (walk: drift 0.00 mm, height 0.50–0.53 mm, leg segment change");
        builder.AppendLine("  2.164–3.894 deg, added jump 2.836–4.522 deg; `sit_on_floor` is in the scenario table below).");
        builder.AppendLine("- **`--contact-ik-inplace`** — the in-place fixture `source-clip-demo-inplace.json`: all four bars");
        builder.AppendLine("  pass on 3/3 demo characters (drift 0.00–0.10 mm, height 0.75–0.78 mm, leg segment change");
        builder.AppendLine("  2.225–4.228 deg, added jump 1.210–2.292 deg).");
        builder.AppendLine("- **IK off** — `pose_puppet`, `moving_chair`, `parkour`, `parkour-repaired` and `stand_up`, each");
        builder.AppendLine("  failing at least one bar with the solve on; the measured basis:");
        builder.AppendLine("  - `pose_puppet` — leg segment change 2/3 (7.098 and 7.592 deg pass on Seed-san and Sakurada_Fumiriya,");
        builder.AppendLine("    25.396 deg fails on humanis-default against the 10 deg bar) and added jump 2/3 (4.003 and");
        builder.AppendLine("    4.224 deg pass, 10.814 deg fails on humanis-default against 5 deg); planted-foot drift and");
        builder.AppendLine("    height 3/3.");
        builder.AppendLine("  - `moving_chair` — leg segment change 1/3 (9.640–13.066 deg) and added jump 1/3 (4.951–5.939");
        builder.AppendLine("    deg); drift and height 3/3.");
        builder.AppendLine("  - `parkour` — planted-foot drift 1/3 (8.36 and 10.15 mm fail, 4.82 mm passes), height error 0/3");
        builder.AppendLine("    (15.09–27.12 mm), leg segment change 0/3 (14.198–15.195 deg), added jump 0/3 (18.146–21.311");
        builder.AppendLine("    deg).");
        builder.AppendLine("  - `parkour-repaired` — the same four bar values as `parkour` on all three characters (drift");
        builder.AppendLine("    8.36/4.82/10.15 mm, height 21.75/15.09/27.12 mm, leg segment change 14.787/14.198/15.195 deg,");
        builder.AppendLine("    added jump 18.146/21.311/18.597 deg).");
        builder.AppendLine("  - `stand_up` — planted-foot drift 0/3 (5.61, 10.60 and 11.60 mm against the 5 mm bar); height,");
        builder.AppendLine("    leg segment change and added jump 3/3.");
        builder.AppendLine();
        builder.AppendLine("The library default and the tool's no-switch path stay unchanged: `TransferClip.Transfer(clip,");
        builder.AppendLine("target)` takes no options (IK off), `ContactIkOptionsFrom` returns `null` when neither switch is");
        builder.AppendLine("present (it passes `new ContactIkOptions()` only with `--contact-ik` and");
        builder.AppendLine("`new ContactIkOptions { InPlace = true }` only with `--contact-ik-inplace`, which implies");
        builder.AppendLine("`--contact-ik`), `ContactIkOptions.InPlace` stays `false` by default, and the no-switch output is");
        builder.AppendLine("pinned byte-identical by `VisualClipGeneratorContactIkTests`. Since the 2026-12-29 media refresh");
        builder.AppendLine("the committed walk demo data and media (`tools/unity-visual-check/Assets/VisualCheckDataDemo/` and");
        builder.AppendLine("`docs/media/demo-walk.*`) are the `--contact-ik` render (the data files keep their names); the");
        builder.AppendLine("three MotionBricks demo clips stay IK off.");
        builder.AppendLine();
        builder.AppendLine("## Scenario clips and the repaired parkour clip [NUM]");
        builder.AppendLine();
        builder.AppendLine("### Scenario clips [NUM]");
        builder.AppendLine();
        builder.AppendLine("`tools/visual-clip-generator/scenario-clips/sit_on_floor.json` and `stand_up.json` are 61 frames");
        builder.AppendLine("at 30 fps each and carry no `phases` entries (no `phases[].planted` labels), so the solve falls");
        builder.AppendLine("back to the source's E31 classification with the hysteresis margins. Measured with");
        builder.AppendLine("`tests/VrmSomaRetarget.Tests/FootContactTests.cs` on the three demo characters, IK off vs IK on:");
        builder.AppendLine();
        AppendRowTable(builder, ScenarioRows);
        builder.AppendLine();
        AppendRowDetailTable(builder, ScenarioRows);
        builder.AppendLine();
        builder.AppendLine("**Reading** — planted-set source: the source E31 classification (both clips carry no phase");
        builder.AppendLine("labels). Per row:");
        builder.AppendLine();
        foreach (var row in ScenarioRows)
        {
            builder.AppendLine($"- **{row.Clip} / {row.Fixture}** — {RowBarVerdicts(row)}; {(row.PassesFourBars ? "all four bars pass" : "at least one bar fails")}.");
        }

        builder.AppendLine();
        builder.AppendLine("| clip | drift <= 5 mm | height <= 5 mm | leg change <= 10 deg | added jump <= 5 deg | per-clip default |");
        builder.AppendLine("| --- | ---: | ---: | ---: | ---: | --- |");
        builder.AppendLine("| sit_on_floor | 3/3 | 3/3 | 3/3 | 3/3 | `--contact-ik` |");
        builder.AppendLine("| stand_up | 0/3 | 3/3 | 3/3 | 3/3 | IK off |");
        builder.AppendLine();
        builder.AppendLine("**Per-clip default** — `sit_on_floor` passes all four bars on all three demo characters and takes");
        builder.AppendLine("`--contact-ik`; `stand_up` fails the planted-foot drift bar on all three characters (5.61, 10.60");
        builder.AppendLine("and 11.60 mm against the 5 mm bar) and keeps IK off.");
        builder.AppendLine();
        builder.AppendLine("### Repaired parkour clip [NUM]");
        builder.AppendLine();
        builder.AppendLine("`tools/visual-clip-generator/demo-clips/parkour-repaired.json` is the repaired variant of");
        builder.AppendLine("`parkour.json` (frames 268–327 re-authored). It is 411 frames at 30 fps, the same length");
        builder.AppendLine("frame for frame as `parkour.json`, with the same 12 captures, an empty `phases` list like");
        builder.AppendLine("`parkour.json` and the same props; only the vault keyframes differ, so the planted set is the");
        builder.AppendLine("source E31 classification on both clips, recomputed on the repaired poses.");
        builder.AppendLine();
        AppendRowTable(builder, RepairedRows);
        builder.AppendLine();
        AppendRowDetailTable(builder, RepairedRows);
        builder.AppendLine();
        builder.AppendLine("**Comparable to the `parkour.json` rows: yes, frame for frame** (411 frames, 30 fps, frames 0–410,");
        builder.AppendLine("same captures and empty phase list, same planted-set source). The E31 planted sets differ where");
        builder.AppendLine("the re-authored vault poses differ:");
        builder.AppendLine();
        foreach (var row in RepairedRows)
        {
            var parkour = rows.First(r => r.Clip == "parkour" && r.Fixture == row.Fixture);
            builder.AppendLine($"- {row.Fixture}: {row.PlantedFrames} planted joint-frames in {row.Intervals} intervals against {parkour.PlantedFrames} in {parkour.Intervals} for `parkour.json`.");
        }

        var parkourRows = rows.Where(row => row.Clip == "parkour" && DemoFixtures.Contains(row.Fixture)).ToList();
        var sameGated = RepairedRows.All(row =>
        {
            var parkour = parkourRows.First(item => item.Fixture == row.Fixture);
            return Mm(row.DriftOn) == Mm(parkour.DriftOn)
                && Mm(row.HeightOn) == Mm(parkour.HeightOn)
                && F(row.SegmentChange) == F(parkour.SegmentChange)
                && F(row.AddedJump) == F(parkour.AddedJump);
        });
        builder.AppendLine();
        builder.AppendLine(sameGated
            ? "On all three characters the four gated bar values are unchanged from the `parkour.json` rows (the"
            : "The four gated bar values differ from the `parkour.json` rows on at least one character (see the");
        builder.AppendLine(sameGated
            ? "maxima still lie outside the re-authored frames 268–327)."
            : "per-row lines above).");
        builder.AppendLine($"The clip's own max frame-to-frame jump is {F(RepairedRows.Max(row => row.JumpOff))} deg against {F(parkourRows.Max(row => row.JumpOff))} deg on `parkour.json`, and the lowest sole max is");
        builder.AppendLine($"{string.Join(", ", RepairedRows.Select(row => Mm1(row.LowestSoleMaxOff)))} mm against {string.Join(", ", parkourRows.Select(row => Mm1(row.LowestSoleMaxOff)))} mm (humanis-default, Seed-san, Sakurada_Fumiriya).");

        builder.AppendLine();
        builder.AppendLine("Per row, repaired against `parkour.json` (same four bars):");
        builder.AppendLine();
        foreach (var row in RepairedRows)
        {
            var parkour = rows.First(r => r.Clip == "parkour" && r.Fixture == row.Fixture);
            builder.AppendLine($"- **{row.Fixture}** — repaired: {RowBarVerdicts(row)}; parkour: {RowBarVerdicts(parkour)}.");
        }

        builder.AppendLine();
        builder.AppendLine("**Per-clip default** — IK off, the same failures as `parkour.json` on all three characters:");
        builder.AppendLine("planted-foot drift 1/3 (8.36 and 10.15 mm fail), height error 0/3 (15.09–27.12 mm), leg segment");
        builder.AppendLine("change 0/3 (14.198–15.195 deg), added jump 0/3 (18.146–21.311 deg).");
        builder.AppendLine();
        builder.AppendLine("## In-place (ground-frame) clips [NUM]");
        builder.AppendLine();
        builder.AppendLine("An in-place clip keeps the root fixed horizontally and the ground moves backwards under the");
        builder.AppendLine("character at the treadmill velocity, so the stance foot travels backwards in model space and the");
        builder.AppendLine("default E31 speed gate (0.15 m/s in model space) finds no planted joint-frame.");
        builder.AppendLine("`ContactIkOptions.InPlace` (default `false`; the root-motion path above is unchanged) moves the");
        builder.AppendLine("rule and the anchors into the ground frame:");
        builder.AppendLine();
        builder.AppendLine("- **Ground velocity** — `ContactIkOptions.GroundVelocity` is the horizontal velocity of the");
        builder.AppendLine("  ground in the source model frame, m/s (`Y = 0`; for a walk advancing along +Z it points along");
        builder.AppendLine("  −Z). It requires `InPlace = true`. When it is `null` the solve derives it from the clip");
        builder.AppendLine("  (`FootContactSolver.ResolveGroundVelocity`): the contact joint-frames whose gap lies in the E31");
        builder.AppendLine("  band `[-30 mm, +20 mm]` vote with their horizontal velocities; the ground direction is the");
        builder.AppendLine("  unit vector of the component-wise median vote; the votes moving along it are projected on it");
        builder.AppendLine("  and the ground speed is the 1-D consensus of those projections — the projection the most votes");
        builder.AppendLine("  lie within the velocity tolerance (0.15 m/s) of, refined by the mean of its cluster until it");
        builder.AppendLine("  settles. On the in-place fixture below this derives 0.814 m/s along −Z against the exact");
        builder.AppendLine("  0.80 m/s treadmill speed.");
        builder.AppendLine("- **Contact rule** — the E31 speed of a contact joint becomes");
        builder.AppendLine("  `|(P(f) - P(f - 1)) * fps - groundVelocity|` (frame 0 uses the 0→1 step); the gap band, the");
        builder.AppendLine("  hysteresis margins and the producer labels are unchanged.");
        builder.AppendLine("- **Anchors** — an interval's anchor travels with the ground:");
        builder.AppendLine("  `anchor + groundVelocity * (frame - start) / fps` in the target rig's scale (the hip-height");
        builder.AppendLine("  ratio of the retarget), blended between intervals the same way. The E32 root-height");
        builder.AppendLine("  correction, the two-bone IK and the linear blend are unchanged; on the blend frames the height");
        builder.AppendLine("  target follows the source foot's ankle gap plus toe offset instead of holding the planted");
        builder.AppendLine("  interval's height, so a blend-out does not pull a nearly straight leg toward a held low ankle");
        builder.AppendLine("  while the source heel lifts (the root-motion path still holds the planted height).");
        builder.AppendLine();
        builder.AppendLine("The committed in-place fixture `tools/visual-clip-generator/source-clip-demo-inplace.json` is one");
        builder.AppendLine("stride (46 frames, 30 fps, exact loop) of the walk demo with the root's forward advance removed");
        builder.AppendLine("and its lateral sway kept: the ground moves backwards at 0.80 m/s. Measured with");
        builder.AppendLine("`tests/VrmSomaRetarget.Tests/InPlaceFootContactTests.cs` on `humanis-default`:");
        builder.AppendLine();
        builder.AppendLine("| clip | option | frames | ground velocity (m/s) | planted joint-frames | foot intervals | drift off (mm) | drift on (mm) | height off (mm) | height on (mm) | leg segment change (deg) | worst segment | added jump (deg) | four bars |");
        builder.AppendLine("| --- | --- | ---: | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | ---: | --- |");
        foreach (var (option, row) in InPlaceFootContactTests.DocumentRows())
        {
            builder.AppendLine(
                $"| in-place fixture | {option} | {InPlaceFootContactTests.FixtureFrameCount} | ({F(row.GroundVelocity.X, 3)}, {F(row.GroundVelocity.Z, 3)}) | {row.PlantedJointFrames} | {row.FootIntervals} | "
                + $"{Mm(row.DriftOff)} | {Mm(row.DriftOn)} | {Mm(row.HeightOff)} | {Mm(row.HeightOn)} | {F(row.SegmentChange)} | {row.WorstSegment} | {F(row.AddedJump)} | {(row.PassesFourBars ? "pass" : "**fail**")} |");
        }

        builder.AppendLine("| 60-sample walk (not committed) | default rule (InPlace off) | 60 | — | 0 | 0 | 0.00 | 0.00 | 0.00 | 0.00 | 0.000 | — | 0.000 | vacuous (no planted contact) |");
        builder.AppendLine("| 60-sample walk (not committed) | derived | 60 | (0.006, −1.845) | 11 | 4 | 4.47 | 0.00 | 4.85 | 0.78 | 3.602 | LeftUpperLeg->LeftLowerLeg | 4.862 | pass |");
        builder.AppendLine();
        builder.AppendLine("The last two rows are a 60-sample, 30 fps in-place walk on `humanis-default` (not committed to");
        builder.AppendLine("this repository; its poses were re-expressed on the SOMA skeleton with `RetargetCore.Transfer`).");
        builder.AppendLine("Its stance foot is authored by leg swing, so its horizontal speed is not a constant treadmill");
        builder.AppendLine("speed: it varies from about 0.2 to 1.9 m/s over the stance and slides laterally. A single");
        builder.AppendLine("derived ground velocity (1.845 m/s, the consensus) therefore matches the foot only around");
        builder.AppendLine("mid-stance — 11 planted joint-frames in four short intervals. With the in-place blend frames");
        builder.AppendLine("following the source ankle height the solve clears all four bars: the added frame-to-frame jump");
        builder.AppendLine("is 4.862 deg at frame 38 `LeftLowerLeg`, the worst within-interval step of that short-interval");
        builder.AppendLine("clip (down from 7.762 deg at frame 53 `RightLowerLeg`, the first blend-out frame after a planted");
        builder.AppendLine("interval, when the height was held at the planted value). The clip's stance knee is nearly");
        builder.AppendLine("straight (4 deg base bend) and its heel lifts about 10 mm per frame, so holding the planted");
        builder.AppendLine("height across the 5-frame blend-out turned the leg further than the bar allowed; longer blends");
        builder.AppendLine("(8, 10, 12 frames) were measured too (8.27–8.56 deg) and eased weight ramps over the 5 frames");
        builder.AppendLine("(quadratic, cubic, smoothstep, cosine) gave 5.80–8.48 deg — all still over the 5 deg bar, so");
        builder.AppendLine("the blend height target is what changed, not the blend length or ramp.");
        builder.AppendLine();
        builder.AppendLine("The same fixture with the derived ground velocity on the three demo characters (46 frames, 30 fps;");
        builder.AppendLine("the fixture's single `walk` phase carries an empty `planted` list, so the planted set is the");
        builder.AppendLine("ground-frame E31 classification):");
        builder.AppendLine();
        builder.AppendLine("| character | frames | ground velocity (m/s) | planted joint-frames | foot intervals | drift off (mm) | drift on (mm) | height off (mm) | height on (mm) | leg segment change (deg) | worst segment | added jump (deg) | four bars |");
        builder.AppendLine("| --- | ---: | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | ---: | --- |");
        foreach (var row in InPlaceFootContactTests.CharacterRows())
        {
            builder.AppendLine(
                $"| {row.Character} | {InPlaceFootContactTests.FixtureFrameCount} | ({F(row.GroundVelocity.X, 3)}, {F(row.GroundVelocity.Z, 3)}) | {row.PlantedJointFrames} | {row.FootIntervals} | "
                + $"{Mm(row.DriftOff)} | {Mm(row.DriftOn)} | {Mm(row.HeightOff)} | {Mm(row.HeightOn)} | {F(row.SegmentChange)} | {row.WorstSegment} | {F(row.AddedJump)} | {(row.PassesFourBars ? "pass" : "**fail**")} |");
        }

        builder.AppendLine();
        foreach (var row in InPlaceFootContactTests.CharacterRows())
        {
            builder.AppendLine(
                $"- **{row.Character}** — drift {Mm(row.DriftOn)} mm ({(row.DriftOn <= DriftBarMetres ? "pass" : "FAIL")}), "
                + $"height {Mm(row.HeightOn)} mm ({(row.HeightOn <= HeightBarMetres ? "pass" : "FAIL")}), "
                + $"leg segment change {F(row.SegmentChange)} deg ({(row.SegmentChange <= SegmentChangeBarDegrees ? "pass" : "FAIL")}, {row.WorstSegment}), "
                + $"added jump {F(row.AddedJump)} deg ({(row.AddedJump <= JumpBarDegrees ? "pass" : "FAIL")}); {(row.PassesFourBars ? "four bars pass" : "at least one bar fails")}.");
        }

        builder.AppendLine();
        builder.AppendLine("**Per-clip default: `--contact-ik-inplace`.** The in-place fixture passes all four bars on all");
        builder.AppendLine("three demo characters (drift 0.00–0.10 mm, height 0.75–0.78 mm, leg segment change 2.225–4.228 deg,");
        builder.AppendLine("added jump 1.210–2.292 deg); the option stays opt-in (`ContactIkOptions.InPlace` default `false`),");
        builder.AppendLine("and the root-motion clips keep `--contact-ik` or IK off as recorded above.");
        builder.AppendLine();
        builder.AppendLine("The 28 root-motion rows above are unchanged: with `InPlace` off (the default) the solve takes");
        builder.AppendLine("the original code path.");
        builder.AppendLine();
        FloorClampTests.AppendReportSection(builder);
        builder.AppendLine("### Method [SPEC]");
        builder.AppendLine();
        builder.AppendLine("- **Contacts** — the producer's per-frame label where the clip carries one (or the covering phase's");
        builder.AppendLine("  planted set), else the source pose's E31 classification with the hysteresis margins: a joint that is");
        builder.AppendLine("  already planted stays planted while its gap lies within the E31 height band widened by 1 mm and its");
        builder.AppendLine("  speed stays within the E31 velocity tolerance widened by 0.005 m/s.");
        builder.AppendLine("- **Intervals** — per foot, the union of the foot's and its toes' planted frames: a foot is in contact");
        builder.AppendLine("  while either of its contact joints is planted.");
        builder.AppendLine("- **Anchor** — the horizontal foot position at the interval's first frame, the mean FK foot world");
        builder.AppendLine("  orientation over the interval and the toe-to-ankle gap offset of that mean orientation. The foot keeps");
        builder.AppendLine("  the FK orientation it landed with; it does not roll with the source while planted.");
        builder.AppendLine("- **Height target** — the source's ankle gap plus half the toe-to-ankle mismatch (the toe's own gap on");
        builder.AppendLine("  a toe-only plant; a half-life decay otherwise). Across the blend frames the root-motion path holds");
        builder.AppendLine("  the interval's nearest planted value instead of following the source foot's swing; the in-place");
        builder.AppendLine("  path follows the source ankle gap plus toe offset on the blend frames.");
        builder.AppendLine("- **Root height** — the E32 min-gap shift over the planted contacts (target gap minus source gap),");
        builder.AppendLine("  low-pass filtered forward and then backward (zero-phase, factor 0.6).");
        builder.AppendLine("- **IK** — analytic two-bone law of cosines for hip-knee-ankle; the knee pole comes from the FK knee; the");
        builder.AppendLine("  reach is clamped so the knee keeps at least 4 degrees of bend.");
        builder.AppendLine("- **Blend** — a linear weight ramp over 5 frames before and after each interval (ramps summed and capped");
        builder.AppendLine("  at 1, planted frames pinned at 1); the world rotations of the upper leg, lower leg and foot are slerped");
        builder.AppendLine("  between the FK pose and the solved pose with that weight.");
        builder.AppendLine("- **Floor clamp** — when `ContactIkOptions.FloorClamp` is true, after the planted-foot loop and");
        builder.AppendLine("  before the pose is stored, each foot's rest heel and ball sole points on `y = 0` are carried by the");
        builder.AppendLine("  current foot world orientation and any foot whose lowest sole point `m` dips below `y = 0` is lifted by");
        builder.AppendLine("  `lift = max(0, -m)` and solved at full weight with the foot world orientation kept and an anatomy-safe");
        builder.AppendLine("  knee pole (the FK knee side, falling back to the thigh flexion direction when near-straight); forward");
        builder.AppendLine("  kinematics runs again before the second foot, and a missing leg chain is skipped. The pass is");
        builder.AppendLine("  independent of the planted classification and runs with `Enable = false` when only the clamp is wanted.");
        builder.AppendLine("- **Scope** — legs only: the two-bone chains `UpperLeg -> LowerLeg -> Foot` on each side. Arms, spine,");
        builder.AppendLine("  head, fingers and toes keep the FK local rotations; the root is translated only vertically.");
        builder.AppendLine();
        builder.AppendLine("## Reproducing [NUM]");
        builder.AppendLine();
        builder.AppendLine("```bash");
        builder.AppendLine("dotnet test --filter FootContact");
        builder.AppendLine("dotnet test --filter FloorClamp");
        builder.AppendLine("dotnet test --filter InPlaceFootContact");
        builder.AppendLine("VRM_WRITE_FOOT_CONTACT=<path-to-foot-contact.md> dotnet test --filter FootContact_WriteReport_WhenRequested");
        builder.AppendLine("dotnet run --project tools/visual-clip-generator -c Release -- --author-demo-inplace tools/visual-clip-generator/source-clip-demo-inplace.json");
        builder.AppendLine("```");
        builder.AppendLine();
        return builder.ToString();
    }

    private static void AppendRowTable(StringBuilder builder, IReadOnlyList<Row> rows)
    {
        builder.AppendLine("| clip | character | frames | height err off (mm) | height err on (mm) | drift off (mm) | drift on (mm) | source drift (mm) | leg segment change (deg) | worst segment | added jump (deg) |");
        builder.AppendLine("| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | ---: |");
        foreach (var row in rows)
        {
            builder.AppendLine(
                $"| {row.Clip} | {row.Fixture} | {row.Frames} | {Mm(row.HeightOff)} | {Mm(row.HeightOn)} | "
                + $"{Mm(row.DriftOff)} | {Mm(row.DriftOn)} | {Mm(row.SourceDrift)} | {F(row.SegmentChange)} | {row.WorstSegment} | {F(row.AddedJump)} |");
        }
    }

    private static void AppendRowDetailTable(StringBuilder builder, IReadOnlyList<Row> rows)
    {
        builder.AppendLine("| clip | character | planted joint-frames | intervals | max jump off (deg) | max jump on (deg) | source segment err off (deg) | source segment err on (deg) | lowest sole min off (mm) | lowest sole min on (mm) | lowest sole max off (mm) | lowest sole max on (mm) | lowest sole foot off | lowest sole foot on |");
        builder.AppendLine("| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | --- |");
        foreach (var row in rows)
        {
            builder.AppendLine(
                $"| {row.Clip} | {row.Fixture} | {row.PlantedFrames} | {row.Intervals} | {F(row.JumpOff)} | {F(row.JumpOn)} | "
                + $"{F(row.SourceSegmentOff)} | {F(row.SourceSegmentOn)} | {Mm1(row.LowestSoleMinOff)} | {Mm1(row.LowestSoleMinOn)} | "
                + $"{Mm1(row.LowestSoleMaxOff)} | {Mm1(row.LowestSoleMaxOn)} | {row.LowestSoleFootOff} | {row.LowestSoleFootOn} |");
        }
    }

    private static string RowBarVerdicts(Row row)
        => $"drift {Mm(row.DriftOn)} mm {(row.DriftOn <= DriftBarMetres ? "pass" : "FAIL")}, "
        + $"height {Mm(row.HeightOn)} mm {(row.HeightOn <= HeightBarMetres ? "pass" : "FAIL")}, "
        + $"leg segment change {F(row.SegmentChange)} deg {(row.SegmentChange <= SegmentChangeBarDegrees ? "pass" : "FAIL")} ({row.WorstSegment}), "
        + $"added jump {F(row.AddedJump)} deg {(row.AddedJump <= JumpBarDegrees ? "pass" : "FAIL")}";

    private static string F(double value, int digits = 3)
        => value.ToString("F" + digits.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);

    private static string Mm(double metres) => (metres * 1000.0).ToString("F2", CultureInfo.InvariantCulture);

    private static string Mm1(double metres) => (metres * 1000.0).ToString("F1", CultureInfo.InvariantCulture);
}
