using System.Globalization;
using VrmSomaRetarget.Clips;

namespace VrmSomaRetarget.Tests;

/// <summary>
/// The in-place (ground-frame) foot-contact solve (MATH section 11.8): the committed in-place walk
/// fixture (<c>tools/visual-clip-generator/source-clip-demo-inplace.json</c>, one stride of the
/// walk demo with the root's forward advance removed) has no planted contact under the default
/// root-motion rule (the stance foot travels backwards at the treadmill speed);
/// <c>ContactIkOptions.InPlace</c> evaluates the planted-contact rule and holds the anchors in the
/// ground frame, and the solve meets the four bars. Also the option surface: the ground velocity
/// is derived from the clip when absent, an explicit value is accepted, invalid values are
/// rejected, and the generator's <c>--contact-ik-inplace</c> switch selects the mode.
/// </summary>
public class InPlaceFootContactTests
{
    internal const int FixtureFrameCount = 46;

    private const string FixtureFile = "source-clip-demo-inplace.json";
    private const string FixtureCharacter = "humanis-default.vrm";

    private static readonly string[] DemoFixtures =
    {
        "humanis-default.vrm",
        "Seed-san.vrm",
        "Sakurada_Fumiriya.vrm",
    };
    private const double DriftBarMetres = 0.005;
    private const double HeightBarMetres = 0.005;
    private const double SegmentChangeBarDegrees = 10.0;
    private const double JumpBarDegrees = 5.0;
    private const float ExpectedGroundSpeed = 0.8f;

    private static readonly LimbSegment[] LegSegments =
    {
        new(HumanoidJoint.LeftUpperLeg, HumanoidJoint.LeftLowerLeg),
        new(HumanoidJoint.LeftLowerLeg, HumanoidJoint.LeftFoot),
        new(HumanoidJoint.RightUpperLeg, HumanoidJoint.RightLowerLeg),
        new(HumanoidJoint.RightLowerLeg, HumanoidJoint.RightFoot),
    };

    private static readonly Lazy<Row> DerivedRow = new(() => Measure(new ContactIkOptions { InPlace = true }));
    private static readonly Lazy<IReadOnlyList<Row>> CharacterDerivedRows = new(MeasureCharacters);
    private static readonly Lazy<Row> ExplicitRow = new(() => Measure(new ContactIkOptions
    {
        InPlace = true,
        GroundVelocity = new Vector3(0f, 0f, -ExpectedGroundSpeed),
    }));

    internal sealed record Row(
        Vector3 GroundVelocity,
        int PlantedJointFrames,
        int PlantedIntervals,
        int FootIntervals,
        double DriftOff,
        double DriftOn,
        double HeightOff,
        double HeightOn,
        double SegmentChange,
        string WorstSegment,
        double AddedJump,
        string AddedJumpAt,
        string Character)
    {
        public bool PassesFourBars =>
            DriftOn <= DriftBarMetres
            && HeightOn <= HeightBarMetres
            && SegmentChange <= SegmentChangeBarDegrees
            && AddedJump <= JumpBarDegrees;
    }

    // ---- The fixture --------------------------------------------------------------------

    [Fact]
    public void Fixture_IsOneStrideOfTheWalkDemoInPlace_WithAnExactLoop()
    {
        var clip = LoadFixture();
        Assert.Equal(46, clip.FrameCount);
        Assert.Equal(30f, clip.Fps);

        var soma = SomaAdapter.Skeleton;
        var rootIndex = soma.RootIndex;
        var rest = soma.RestPosition(rootIndex);
        double minX = double.PositiveInfinity, maxX = double.NegativeInfinity;
        double minZ = double.PositiveInfinity, maxZ = double.NegativeInfinity;
        for (var frame = 0; frame < clip.FrameCount; frame++)
        {
            var pose = SomaAdapter.Decode(clip.Frames[frame], clip.RotationConvention, clip.RestReference);
            minX = Math.Min(minX, pose.RootTranslation.X);
            maxX = Math.Max(maxX, pose.RootTranslation.X);
            minZ = Math.Min(minZ, pose.RootTranslation.Z);
            maxZ = Math.Max(maxZ, pose.RootTranslation.Z);
        }

        Assert.Equal(rest.Z, minZ, 5);
        Assert.Equal(rest.Z, maxZ, 5);
        Assert.True(maxX - minX > 0.01, "the lateral sway is kept");
        Assert.True(maxX - minX < 0.05, "the root does not travel sideways");

        var first = SomaAdapter.Decode(clip.Frames[0], clip.RotationConvention, clip.RestReference);
        var last = SomaAdapter.Decode(clip.Frames[^1], clip.RotationConvention, clip.RestReference);
        Assert.Equal(first.RootTranslation, last.RootTranslation);
        for (var joint = 0; joint < soma.Count; joint++)
        {
            Assert.True(
                QuaternionMath.AngleBetweenDegrees(first.LocalRotations[joint], last.LocalRotations[joint]) <= 0.01,
                $"joint {soma.SemanticOf(joint)}: the fixture does not loop");
        }
    }

    [Fact]
    public void DefaultOptions_OnTheInPlaceFixture_FindNoPlantedContact()
    {
        var clip = LoadFixture();
        var soma = SomaAdapter.Skeleton;
        var sourcePoses = SampleSource(clip);
        var planted = FootContactSolver.ResolvePlantedContacts(clip, soma, sourcePoses);
        Assert.Equal(0, planted.Sum(frame => frame.Count));
        Assert.Equal(Vector3.Zero, FootContactSolver.ResolveGroundVelocity(clip, soma, sourcePoses));

        var target = TestRigs.SkeletonFor(FixtureCharacter);
        var off = TransferClip.Transfer(clip, target);
        var on = TransferClip.Transfer(clip, target, new ContactIkOptions());
        for (var frame = 0; frame < clip.FrameCount; frame++)
        {
            Assert.Equal(off.Poses[frame].RootTranslation, on.Poses[frame].RootTranslation);
            for (var joint = 0; joint < target.Count; joint++)
            {
                Assert.True(
                    QuaternionMath.AngleBetweenDegrees(off.Poses[frame].LocalRotations[joint], on.Poses[frame].LocalRotations[joint]) <= 1e-5,
                    $"frame {frame} joint {target.SemanticOf(joint)}: the default rule changed the pose on an in-place clip");
            }
        }
    }

    // ---- The solve -----------------------------------------------------------------------

    [Fact]
    public void InPlaceSolve_DerivesTheGroundVelocity_FindsPlantedContacts_AndMeetsTheFourBars()
    {
        var row = DerivedRow.Value;
        Assert.True(row.PlantedJointFrames > 0, "the in-place solve found no planted joint-frames");
        Assert.True(row.PlantedIntervals > 0, "the in-place solve found no planted intervals");
        Assert.True(row.FootIntervals > 0, "the in-place solve found no foot intervals");

        Assert.Equal(0f, row.GroundVelocity.Y);
        Assert.InRange(row.GroundVelocity.X, -0.05f, 0.05f);
        Assert.InRange(row.GroundVelocity.Z, -(ExpectedGroundSpeed + 0.05f), -(ExpectedGroundSpeed - 0.05f));

        Assert.True(row.DriftOn <= DriftBarMetres, $"planted-foot drift {Mm(row.DriftOn)} mm (bar 5 mm)");
        Assert.True(row.DriftOff > DriftBarMetres, $"the IK-off drift {Mm(row.DriftOff)} mm already meets the 5 mm bar");
        Assert.True(row.HeightOn <= HeightBarMetres, $"planted-foot height error {Mm(row.HeightOn)} mm (bar 5 mm)");
        Assert.True(row.SegmentChange <= SegmentChangeBarDegrees, $"leg segment direction change {row.SegmentChange:F3} deg ({row.WorstSegment}, bar 10 deg)");
        Assert.True(row.AddedJump <= JumpBarDegrees, $"added frame-to-frame jump {row.AddedJump:F3} deg at {row.AddedJumpAt} (bar 5 deg)");
    }

    [Fact]
    public void InPlaceSolve_WithAnExplicitGroundVelocity_MeetsTheFourBars()
    {
        var row = ExplicitRow.Value;
        Assert.True(row.PlantedJointFrames > 0, "the explicit ground velocity found no planted joint-frames");
        Assert.True(row.DriftOn <= DriftBarMetres, $"planted-foot drift {Mm(row.DriftOn)} mm (bar 5 mm)");
        Assert.True(row.HeightOn <= HeightBarMetres, $"planted-foot height error {Mm(row.HeightOn)} mm (bar 5 mm)");
        Assert.True(row.SegmentChange <= SegmentChangeBarDegrees, $"leg segment direction change {row.SegmentChange:F3} deg ({row.WorstSegment}, bar 10 deg)");
        Assert.True(row.AddedJump <= JumpBarDegrees, $"added frame-to-frame jump {row.AddedJump:F3} deg at {row.AddedJumpAt} (bar 5 deg)");
    }

    [Fact]
    public void Fixture_CarriesNoPlantedLabels_AndUsesTheGroundFrameSourceClassification()
    {
        var source = SourceClip.Load(Path.Combine(AppContext.BaseDirectory, "demo-clips", FixtureFile));
        Assert.Single(source.Phases);
        Assert.All(source.Phases, phase => Assert.Empty(phase.Planted));
        var clip = source.ToSomaClip();
        Assert.Null(clip.ContactLabelsPerFrame);

        var soma = SomaAdapter.Skeleton;
        var sourcePoses = SampleSource(clip);
        var plantedDefault = FootContactSolver.ResolvePlantedContacts(clip, soma, sourcePoses);
        var plantedInPlace = FootContactSolver.ResolvePlantedContacts(clip, soma, sourcePoses, new ContactIkOptions { InPlace = true });
        Assert.Equal(0, plantedDefault.Sum(frame => frame.Count));
        Assert.Equal(29, plantedInPlace.Sum(frame => frame.Count));
    }

    [Fact]
    public void InPlaceSolve_DerivedGroundVelocity_CoversThreeDemoCharacters()
    {
        var rows = CharacterRows();
        Assert.Equal(DemoFixtures.Length, rows.Count);
        foreach (var fixture in DemoFixtures)
        {
            var character = Path.GetFileNameWithoutExtension(fixture);
            var row = Assert.Single(rows, item => item.Character == character);
            Assert.Equal(0f, row.GroundVelocity.Y);
            Assert.InRange(row.GroundVelocity.X, -0.05f, 0.05f);
            Assert.InRange(row.GroundVelocity.Z, -(ExpectedGroundSpeed + 0.05f), -(ExpectedGroundSpeed - 0.05f));
            Assert.Equal(29, row.PlantedJointFrames);
            Assert.Equal(2, row.FootIntervals);
            Assert.True(row.DriftOff > DriftBarMetres, $"{character}: the IK-off drift {Mm(row.DriftOff)} mm already meets the 5 mm bar");
            Assert.True(row.DriftOn <= DriftBarMetres, $"{character}: planted-foot drift {Mm(row.DriftOn)} mm (bar 5 mm)");
            Assert.True(row.HeightOn <= HeightBarMetres, $"{character}: planted-foot height error {Mm(row.HeightOn)} mm (bar 5 mm)");
            Assert.True(row.SegmentChange <= SegmentChangeBarDegrees, $"{character}: leg segment direction change {row.SegmentChange:F3} deg ({row.WorstSegment}, bar 10 deg)");
            Assert.True(row.AddedJump <= JumpBarDegrees, $"{character}: added frame-to-frame jump {row.AddedJump:F3} deg at {row.AddedJumpAt} (bar 5 deg)");
            Assert.True(row.PassesFourBars, $"{character}: the in-place row fails a bar");
        }
    }

    [Fact]
    public void InPlaceSolve_BlendFramesFollowTheSourceAnkleHeight()
    {
        var clip = LoadFixture();
        var soma = SomaAdapter.Skeleton;
        var target = TestRigs.SkeletonFor(FixtureCharacter);
        var sourcePoses = SampleSource(clip);
        var options = new ContactIkOptions { InPlace = true };
        var off = TransferClip.Transfer(clip, target);
        var on = TransferClip.Transfer(clip, target, options);

        // The fixture's two planted intervals end at frame 16 (left) and frame 38 (right). The
        // first blend-out frame after each end is where the held planted height used to pin the
        // ankle down while the source heel lifts: the in-place solve follows the source ankle gap
        // on the blend frames instead (the root-motion path keeps the held height).
        foreach (var (foot, intervalEnd) in new[]
                 {
                     (HumanoidJoint.LeftFoot, 16),
                     (HumanoidJoint.RightFoot, 38),
                 })
        {
            var sourceIndex = soma.IndexOf(foot);
            var targetIndex = target.IndexOf(foot);
            var endGap = soma.JointPositions(sourcePoses[intervalEnd])[sourceIndex].Y - soma.RestPosition(sourceIndex).Y;
            var blendGap = soma.JointPositions(sourcePoses[intervalEnd + 1])[sourceIndex].Y - soma.RestPosition(sourceIndex).Y;
            Assert.True(
                blendGap > endGap + 0.003,
                $"the fixture's {foot} source gap should lift after the planted interval ({Mm(endGap)} mm -> {Mm(blendGap)} mm)");

            var rootShift = on.Poses[intervalEnd + 1].RootTranslation.Y - off.Poses[intervalEnd + 1].RootTranslation.Y;
            var ikLift = (on.Poses[intervalEnd + 1].JointPositions![targetIndex].Y
                - off.Poses[intervalEnd + 1].JointPositions![targetIndex].Y) - rootShift;
            Assert.True(
                ikLift > 0.001,
                $"frame {intervalEnd + 1}: the {foot} blend-out ankle moved {Mm(ikLift)} mm off the FK height; holding the planted height leaves it near 0");
        }
    }

    [Fact]
    public void ExplicitGroundVelocity_AgreesWithTheDerivedOne()
    {
        var derived = DerivedRow.Value.GroundVelocity;
        var explicitVelocity = new Vector3(0f, 0f, -ExpectedGroundSpeed);
        Assert.True(
            Vector3.Distance(derived, explicitVelocity) <= 0.05f,
            $"derived ground velocity ({derived.X:F4}, {derived.Z:F4}) is not within 0.05 m/s of the clip's {ExpectedGroundSpeed} m/s treadmill speed");
    }

    [Fact]
    public void GroundFrameMetrics_MeasurePlantedDriftRelativeToTheGround()
    {
        var clip = LoadFixture();
        var soma = SomaAdapter.Skeleton;
        var target = TestRigs.SkeletonFor(FixtureCharacter);
        var sourcePoses = SampleSource(clip);
        var options = new ContactIkOptions { InPlace = true, GroundVelocity = new Vector3(0f, 0f, -ExpectedGroundSpeed) };
        var planted = FootContactSolver.ResolvePlantedContacts(clip, soma, sourcePoses, options);
        var labels = planted.Select(frame => (IReadOnlyCollection<HumanoidJoint>?)frame).ToList();
        var off = TransferClip.Transfer(clip, target);

        var modelReport = SourceRelativeMetrics.Evaluate(soma, target, sourcePoses, off.Poses, labels, clip.Fps);
        var groundReport = SourceRelativeMetrics.Evaluate(
            soma, target, sourcePoses, off.Poses, labels, clip.Fps, new Vector3(0f, 0f, -ExpectedGroundSpeed));

        Assert.InRange(groundReport.PlantedFootDriftMetres, DriftBarMetres, 0.02);
        Assert.True(
            modelReport.PlantedFootDriftMetres > 0.1,
            $"model-space drift {Mm(modelReport.PlantedFootDriftMetres)} mm: the stance foot should travel with the ground in model space");
        Assert.True(
            groundReport.PlantedFootDriftMetres < modelReport.PlantedFootDriftMetres / 5.0,
            $"ground-frame drift {Mm(groundReport.PlantedFootDriftMetres)} mm should be far below the model-space drift {Mm(modelReport.PlantedFootDriftMetres)} mm");
    }

    // ---- Option surface ------------------------------------------------------------------

    [Fact]
    public void GroundVelocity_IsReturnedExplicitly_AndRejectedWhenInvalid()
    {
        var clip = LoadFixture();
        var soma = SomaAdapter.Skeleton;
        var target = TestRigs.SkeletonFor(FixtureCharacter);
        var sourcePoses = SampleSource(clip);

        var explicitVelocity = new Vector3(0.05f, 0f, -0.9f);
        var options = new ContactIkOptions { InPlace = true, GroundVelocity = explicitVelocity };
        Assert.Equal(explicitVelocity, FootContactSolver.ResolveGroundVelocity(clip, soma, sourcePoses, options));

        Assert.Throws<ArgumentOutOfRangeException>(() => TransferClip.Transfer(clip, target, new ContactIkOptions
        {
            InPlace = true,
            GroundVelocity = new Vector3(0f, 0.1f, -0.8f),
        }));
        Assert.Throws<ArgumentOutOfRangeException>(() => TransferClip.Transfer(clip, target, new ContactIkOptions
        {
            InPlace = true,
            GroundVelocity = new Vector3(float.NaN, 0f, -0.8f),
        }));
        Assert.Throws<ArgumentException>(() => TransferClip.Transfer(clip, target, new ContactIkOptions
        {
            GroundVelocity = new Vector3(0f, 0f, -0.8f),
        }));
    }

    // ---- Measurement ---------------------------------------------------------------------

    /// <summary>The two fixture rows the validation note tabulates (derived and explicit ground velocity).</summary>
    internal static IReadOnlyList<(string Option, Row Row)> DocumentRows() => new[]
    {
        ("derived", DerivedRow.Value),
        ("explicit (0, 0, −0.80)", ExplicitRow.Value),
    };

    /// <summary>The derived-ground-velocity row on each of the three demo characters.</summary>
    internal static IReadOnlyList<Row> CharacterRows() => CharacterDerivedRows.Value;

    private static SomaClip LoadFixture()
        => SourceClip.Load(Path.Combine(AppContext.BaseDirectory, "demo-clips", FixtureFile)).ToSomaClip();

    private static List<Pose> SampleSource(SomaClip clip)
    {
        var poses = new List<Pose>(clip.FrameCount);
        for (var frame = 0; frame < clip.FrameCount; frame++)
        {
            poses.Add(SomaAdapter.Decode(clip.Frames[frame], clip.RotationConvention, clip.RestReference));
        }

        return poses;
    }

    private static IReadOnlyList<Row> MeasureCharacters()
        => DemoFixtures.Select(fixture => Measure(new ContactIkOptions { InPlace = true }, fixture)).ToList();

    private static Row Measure(ContactIkOptions options, string fixtureFile = FixtureCharacter)
    {
        var clip = LoadFixture();
        var soma = SomaAdapter.Skeleton;
        var target = TestRigs.SkeletonFor(fixtureFile);
        var sourcePoses = SampleSource(clip);
        var planted = FootContactSolver.ResolvePlantedContacts(clip, soma, sourcePoses, options);
        var groundVelocity = FootContactSolver.ResolveGroundVelocity(clip, soma, sourcePoses, options);
        var labels = planted.Select(frame => (IReadOnlyCollection<HumanoidJoint>?)frame).ToList();
        var off = TransferClip.Transfer(clip, target);
        var on = TransferClip.Transfer(clip, target, options);
        Assert.True(on.ContactIkApplied);

        var reportOff = SourceRelativeMetrics.Evaluate(soma, target, sourcePoses, off.Poses, labels, clip.Fps, groundVelocity);
        var reportOn = SourceRelativeMetrics.Evaluate(soma, target, sourcePoses, on.Poses, labels, clip.Fps, groundVelocity);

        double segmentChange = 0.0;
        var worstSegment = "-";
        for (var frame = 0; frame < clip.FrameCount; frame++)
        {
            var errors = SourceRelativeMetrics.SegmentDirectionErrors(target, off.Poses[frame], target, on.Poses[frame]);
            foreach (var segment in LegSegments)
            {
                if (errors.TryGetValue(segment, out var value) && value > segmentChange)
                {
                    segmentChange = value;
                    worstSegment = segment.ToString();
                }
            }
        }

        double addedJump = 0.0;
        var addedAt = "-";
        for (var frame = 1; frame < clip.FrameCount; frame++)
        {
            for (var joint = 0; joint < target.Count; joint++)
            {
                var offAngle = QuaternionMath.AngleBetweenDegrees(off.Poses[frame - 1].LocalRotations[joint], off.Poses[frame].LocalRotations[joint]);
                var onAngle = QuaternionMath.AngleBetweenDegrees(on.Poses[frame - 1].LocalRotations[joint], on.Poses[frame].LocalRotations[joint]);
                if (onAngle - offAngle > addedJump)
                {
                    addedJump = onAngle - offAngle;
                    addedAt = $"frame {frame} {target.SemanticOf(joint)}";
                }
            }
        }

        var footIntervals = 0;
        foreach (var foot in new[] { HumanoidJoint.LeftFoot, HumanoidJoint.RightFoot })
        {
            var toe = foot == HumanoidJoint.LeftFoot ? HumanoidJoint.LeftToes : HumanoidJoint.RightToes;
            var start = -1;
            for (var frame = 0; frame < clip.FrameCount; frame++)
            {
                var isPlanted = planted[frame].Contains(foot) || planted[frame].Contains(toe);
                if (isPlanted && start < 0)
                {
                    start = frame;
                }

                if (start >= 0 && (!isPlanted || frame == clip.FrameCount - 1))
                {
                    footIntervals++;
                    start = -1;
                }
            }
        }

        return new Row(
            groundVelocity,
            planted.Sum(frame => frame.Count),
            reportOff.PlantedIntervalCount,
            footIntervals,
            reportOff.PlantedFootDriftMetres,
            reportOn.PlantedFootDriftMetres,
            reportOff.PlantedFootHeightErrorMetres,
            reportOn.PlantedFootHeightErrorMetres,
            segmentChange,
            worstSegment,
            addedJump,
            addedAt,
            Path.GetFileNameWithoutExtension(fixtureFile));
    }

    private static string Mm(double metres) => (metres * 1000.0).ToString("F2", CultureInfo.InvariantCulture);
}
