using System.Globalization;
using System.Text;
using VrmSomaRetarget.Clips;

namespace VrmSomaRetarget.Tests;

/// <summary>
/// The floor-clamp pass (<c>ContactIkOptions.FloorClamp</c>, MATH section 11.8): lifts every foot whose
/// sole points (the rest floor points under the foot and toe joints, carried by the foot's current
/// world orientation) lie below the floor, independently of the planted-contact classification. The
/// knee pole keeps the FK knee's side of the hip-to-target line and takes the thigh's front when
/// the FK knee is near-straight. Measured on <c>pose_puppet</c> (stand-up frames 306-384,
/// sit-floor frames 0-104 and the 45 lying frames 185-229) on the three demo characters: the sole
/// floor-contact depth, the lying ankle height, the knee flexion side and the largest joint rotation
/// against the unclamped pose, plus the four-bar regression check on the rows where the solve on
/// passes all four bars and the option and generator-switch surface.
/// </summary>
public class FloorClampTests
{
    private const double DriftBarMetres = 0.005;
    private const double HeightBarMetres = 0.005;
    private const double SegmentChangeBarDegrees = 10.0;
    private const double JumpBarDegrees = 5.0;

    internal const int StandUpFirstFrame = 306;
    internal const int StandUpLastFrame = 384;
    internal const int SitFloorFirstFrame = 0;
    internal const int SitFloorLastFrame = 104;
    internal const int LyingFirstFrame = 185;
    internal const int LyingLastFrame = 229;

    private static readonly string[] DemoFixtures =
    {
        "humanis-default.vrm",
        "Seed-san.vrm",
        "Sakurada_Fumiriya.vrm",
    };

    private static readonly HumanoidJoint[] ContactJoints =
    {
        HumanoidJoint.LeftFoot,
        HumanoidJoint.LeftToes,
        HumanoidJoint.RightFoot,
        HumanoidJoint.RightToes,
    };

    private static readonly HumanoidJoint[] LegJoints =
    {
        HumanoidJoint.LeftUpperLeg,
        HumanoidJoint.LeftLowerLeg,
        HumanoidJoint.LeftFoot,
        HumanoidJoint.RightUpperLeg,
        HumanoidJoint.RightLowerLeg,
        HumanoidJoint.RightFoot,
    };

    private static readonly LimbSegment[] LegSegments =
    {
        new(HumanoidJoint.LeftUpperLeg, HumanoidJoint.LeftLowerLeg),
        new(HumanoidJoint.LeftLowerLeg, HumanoidJoint.LeftFoot),
        new(HumanoidJoint.RightUpperLeg, HumanoidJoint.RightLowerLeg),
        new(HumanoidJoint.RightLowerLeg, HumanoidJoint.RightFoot),
    };

    private static readonly Lazy<IReadOnlyList<DepthRow>> MeasuredDepths = new(MeasureDepths);
    private static readonly Lazy<IReadOnlyList<RegressionRow>> MeasuredRegression = new(MeasureRegression);

    internal sealed record DepthRow(
        string Character,
        double StandUpOn,
        double StandUpClamped,
        double SitFloorOn,
        double SitFloorClamped,
        double LyingOn,
        double LyingClamped,
        double SoleStandUpClamped,
        double SoleSitFloorClamped,
        double SoleLyingClamped,
        double SoleAllClamped,
        double LyingAnkleMin,
        double LyingAnkleHeight,
        double RestAnkleHeight,
        double LyingJointChange,
        double MaxJointRotation,
        string MaxJointRotationWhere,
        int KneeFlexionNegativeStandUp,
        int KneeFlexionNegativeSitFloor,
        double KneeFlexionMinClamped,
        string StandUpWorstOn,
        double SegmentJumpOn,
        double SegmentJumpClamped,
        double LocalJumpOn,
        double LocalJumpClamped)
    {
        public bool SoleMeetsFloor =>
            SoleStandUpClamped <= 0.0005
            && SoleSitFloorClamped <= 0.0005
            && SoleLyingClamped <= 0.0005
            && SoleAllClamped <= 0.0005;
    }

    internal sealed record RegressionRow(
        string Clip,
        string Character,
        double DriftOn,
        double DriftClamped,
        double HeightOn,
        double HeightClamped,
        double SegmentChangeOn,
        double SegmentChangeClamped,
        double AddedJumpOn,
        double AddedJumpClamped)
    {
        public bool PassesOn =>
            DriftOn <= DriftBarMetres
            && HeightOn <= HeightBarMetres
            && SegmentChangeOn <= SegmentChangeBarDegrees
            && AddedJumpOn <= JumpBarDegrees;

        public bool PassesClamped =>
            DriftClamped <= DriftBarMetres
            && HeightClamped <= HeightBarMetres
            && SegmentChangeClamped <= SegmentChangeBarDegrees
            && AddedJumpClamped <= JumpBarDegrees;
    }

    // ---- Measurements --------------------------------------------------------------------

    [Fact]
    public void FloorClamp_KeepsTheSolesOnTheFloor_AndLeavesTheLyingAnklesLow()
    {
        var rows = MeasuredDepths.Value;
        Assert.Equal(DemoFixtures.Length, rows.Count);

        // The measured rest-height depths with the planted solve on (no clamp yet): stand-up
        // 3.5 / 13.7 / 7.4 cm (Seed-san / humanis-default / Sakurada_Fumiriya) and sit-floor
        // 8.2 / 18.3 / 11.4 cm on the smoother pose_puppet clip (was 20 / 31 / 30 and 33-46 cm).
        var expectedStandUp = new Dictionary<string, double>
        {
            ["Seed-san"] = 0.0350,
            ["humanis-default"] = 0.1369,
            ["Sakurada_Fumiriya"] = 0.0739,
        };
        var expectedSitFloor = new Dictionary<string, double>
        {
            ["Seed-san"] = 0.0816,
            ["humanis-default"] = 0.1834,
            ["Sakurada_Fumiriya"] = 0.1143,
        };

        foreach (var row in rows)
        {
            Assert.InRange(row.StandUpOn, expectedStandUp[row.Character] - 0.0005, expectedStandUp[row.Character] + 0.0005);
            Assert.InRange(row.SitFloorOn, expectedSitFloor[row.Character] - 0.0005, expectedSitFloor[row.Character] + 0.0005);

            // The clamp target is the sole plane: every sole point is on or above the floor in every
            // region (the T-001324 "feet out of the floor" numbers hold, now measured on the sole).
            Assert.True(row.SoleStandUpClamped <= 0.0005, $"{row.Character}: stand-up sole depth {Mm(row.SoleStandUpClamped)} mm after the clamp");
            Assert.True(row.SoleSitFloorClamped <= 0.0005, $"{row.Character}: sit-floor sole depth {Mm(row.SoleSitFloorClamped)} mm after the clamp");
            Assert.True(row.SoleLyingClamped <= 0.0005, $"{row.Character}: lying sole depth {Mm(row.SoleLyingClamped)} mm after the clamp");
            Assert.True(row.SoleAllClamped <= 0.0005, $"{row.Character}: the largest sole depth over the clip is {Mm(row.SoleAllClamped)} mm after the clamp");

            // A lying foot belongs below the standing ankle height: the clamp does not touch the
            // lying frames and the lying ankle stays at the clip's own height.
            Assert.True(row.LyingJointChange <= 1e-4, $"{row.Character}: the clamp changed the lying pose by {F(row.LyingJointChange, 4)} deg");
            Assert.True(
                Math.Abs(row.LyingAnkleHeight - row.RestAnkleHeight) > 0.005,
                $"{row.Character}: the lying ankle height {F(row.LyingAnkleHeight)} m is the standing rest height {F(row.RestAnkleHeight)} m");
        }

        // The sit-floor rest-height depth before the clamp is 8.2-18.3 cm on the smoother clip
        // (it was 33-46 cm on the earlier clip, the range quoted as the lying region then).
        Assert.InRange(rows.Min(row => row.SitFloorOn) * 100.0, 8.0, 8.5);
        Assert.InRange(rows.Max(row => row.SitFloorOn) * 100.0, 18.0, 18.5);
    }

    [Fact]
    public void FloorClamp_KeepsTheKneeOnTheFlexionSide_AndBoundsTheJointRotation()
    {
        var rows = MeasuredDepths.Value;
        foreach (var row in rows)
        {
            // The culprit of T-001326 was 153.4 deg at frame 51 rightLowerLeg; the clamp now turns
            // no leg joint more than 120 deg away from the unclamped pose on any frame.
            Assert.True(
                row.MaxJointRotation <= 120.0,
                $"{row.Character}: the clamp rotates {row.MaxJointRotationWhere} {F(row.MaxJointRotation)} deg from the unclamped pose (bar 120 deg)");

            // The knee flexes one way only: no stand-up frame lands on the hyperextension side of
            // the thigh's hinge axis, and the sit-floor deep folds keep the count low.
            Assert.Equal(0, row.KneeFlexionNegativeStandUp);
            Assert.True(row.KneeFlexionNegativeSitFloor <= 4, $"{row.Character}: {row.KneeFlexionNegativeSitFloor} sit-floor frames on the hyperextension side");
            Assert.True(row.KneeFlexionMinClamped >= -0.15, $"{row.Character}: knee flexion sign reaches {F(row.KneeFlexionMinClamped, 3)}");

            Assert.InRange(row.SegmentJumpOn, 4.5, 5.5);
            Assert.InRange(row.SegmentJumpClamped, 5.0, 7.5);
            Assert.True(
                Math.Abs(row.SegmentJumpClamped - row.SegmentJumpOn) <= 2.5,
                $"{row.Character}: stand-up leg segment frame-to-frame rotation {F(row.SegmentJumpOn)} -> {F(row.SegmentJumpClamped)} deg");
        }

        Assert.All(rows, row => Assert.InRange(row.LocalJumpOn, 8.5, 9.0));
        Assert.All(rows, row => Assert.InRange(row.LocalJumpClamped, 10.0, 12.0));
    }

    [Fact]
    public void FloorClamp_RunsAloneWithoutThePlantedSolve()
    {
        var clip = LoadClip("pose_puppet.json").ToSomaClip();
        var target = TestRigs.SkeletonFor("humanis-default.vrm");
        var off = TransferClip.Transfer(clip, target);
        var disabled = TransferClip.Transfer(clip, target, new ContactIkOptions { Enable = false, FloorClamp = false });
        var clampOnly = TransferClip.Transfer(clip, target, new ContactIkOptions { Enable = false, FloorClamp = true });

        Assert.False(off.ContactIkApplied);
        Assert.False(disabled.ContactIkApplied);
        Assert.True(clampOnly.ContactIkApplied);
        for (var frame = 0; frame < clip.FrameCount; frame++)
        {
            Assert.Equal(off.Poses[frame].RootTranslation, disabled.Poses[frame].RootTranslation);
            for (var joint = 0; joint < target.Count; joint++)
            {
                Assert.True(
                    QuaternionMath.AngleBetweenDegrees(off.Poses[frame].LocalRotations[joint], disabled.Poses[frame].LocalRotations[joint]) <= 1e-5,
                    $"frame {frame} joint {target.SemanticOf(joint)}: Enable = false, FloorClamp = false changed the pose");
            }
        }

        // The clamp alone keeps horizontal root translation at the IK-off value, raises root Y only
        // on frames where leg-only clamping would fold a thigh beyond the 6 deg guard (leaving
        // standing and lying frames untouched), and puts every sole point on or above the floor on
        // every frame.
        var sole = FootSoleGeometry(target);
        for (var frame = 0; frame < clip.FrameCount; frame++)
        {
            Assert.Equal(off.Poses[frame].RootTranslation.X, clampOnly.Poses[frame].RootTranslation.X);
            Assert.Equal(off.Poses[frame].RootTranslation.Z, clampOnly.Poses[frame].RootTranslation.Z);
            Assert.True(
                clampOnly.Poses[frame].RootTranslation.Y >= off.Poses[frame].RootTranslation.Y - 1e-6f,
                $"frame {frame}: clamp-alone lowered root Y from {off.Poses[frame].RootTranslation.Y} to {clampOnly.Poses[frame].RootTranslation.Y}");
            if (frame >= LyingFirstFrame && frame <= LyingLastFrame)
            {
                Assert.Equal(off.Poses[frame].RootTranslation.Y, clampOnly.Poses[frame].RootTranslation.Y);
            }

            var depth = SoleDepth(target, clampOnly.Poses[frame], frame, sole);
            Assert.True(
                depth.Depth <= 0.0005,
                $"frame {frame} {depth.Where}: clamp-alone sole depth {Mm(depth.Depth)} mm (the planted solve is off)");
        }

        // It changes the poses where the feet were below the floor.
        var moved = false;
        for (var frame = 0; frame < clip.FrameCount; frame++)
        {
            for (var joint = 0; joint < target.Count; joint++)
            {
                if (QuaternionMath.AngleBetweenDegrees(off.Poses[frame].LocalRotations[joint], clampOnly.Poses[frame].LocalRotations[joint]) > 0.01)
                {
                    moved = true;
                }
            }
        }

        Assert.True(moved, "the clamp alone did not move any leg rotation");
    }

    [Fact]
    public void FloorClamp_OnPosePuppetSitDown_DoesNotFoldHumanisLegsBackward()
    {
        var clip = LoadClip("pose_puppet.json").ToSomaClip();
        var target = TestRigs.SkeletonFor("humanis-default.vrm");
        var off = TransferClip.Transfer(clip, target);
        var clamped = TransferClip.Transfer(clip, target, new ContactIkOptions { Enable = false, FloorClamp = true });
        var sole = FootSoleGeometry(target);

        var leftUpper = target.IndexOf(HumanoidJoint.LeftUpperLeg);
        var leftLower = target.IndexOf(HumanoidJoint.LeftLowerLeg);
        var rightUpper = target.IndexOf(HumanoidJoint.RightUpperLeg);
        var rightLower = target.IndexOf(HumanoidJoint.RightLowerLeg);

        for (var frame = 0; frame < clip.FrameCount; frame++)
        {
            var depth = SoleDepth(target, clamped.Poses[frame], frame, sole);
            Assert.True(
                depth.Depth <= 0.0005,
                $"frame {frame} {depth.Where}: sole depth {Mm(depth.Depth)} mm exceeds 0.5 mm");

            var errors = SourceRelativeMetrics.SegmentDirectionErrors(target, off.Poses[frame], target, clamped.Poses[frame]);
            foreach (var thighSegment in new[]
                     {
                         new LimbSegment(HumanoidJoint.LeftUpperLeg, HumanoidJoint.LeftLowerLeg),
                         new LimbSegment(HumanoidJoint.RightUpperLeg, HumanoidJoint.RightLowerLeg),
                     })
            {
                Assert.True(
                    errors[thighSegment] <= 6.5,
                    $"frame {frame} {thighSegment}: floor clamp rotated thigh {F(errors[thighSegment])} deg away from the source pose (bar 6.5 deg)");
            }

            if (frame >= 30 && frame <= 60)
            {
                var positions = target.JointPositions(clamped.Poses[frame]);
                Assert.True(
                    positions[leftLower].Z - positions[leftUpper].Z >= 0.12f,
                    $"frame {frame}: left knee drifted backward (knee.Z - hip.Z = {positions[leftLower].Z - positions[leftUpper].Z:F4} m)");
                Assert.True(
                    positions[rightLower].Z - positions[rightUpper].Z >= 0.12f,
                    $"frame {frame}: right knee drifted backward (knee.Z - hip.Z = {positions[rightLower].Z - positions[rightUpper].Z:F4} m)");
            }
        }
    }

    [Fact]
    public void FloorClamp_DoesNotRegressTheFourBars_WhereTheSolveOnPasses()
    {
        var rows = MeasuredRegression.Value;
        Assert.Equal(9, rows.Count);
        foreach (var row in rows)
        {
            Assert.True(row.PassesOn, $"{row.Clip} / {row.Character}: the solve on no longer passes the four bars");
            Assert.True(
                row.PassesClamped,
                $"{row.Clip} / {row.Character}: the clamp regressed a bar ({Mm(row.DriftClamped)} mm drift, {Mm(row.HeightClamped)} mm height, {F(row.SegmentChangeClamped)} deg segment, {F(row.AddedJumpClamped)} deg jump)");
        }
    }

    [Fact]
    public void FloorClamp_IsOffByDefault_AndTheDisablePinHolds()
    {
        Assert.False(new ContactIkOptions().FloorClamp);
        Assert.True(new ContactIkOptions { FloorClamp = true }.FloorClamp);

        // The option off is the same code path as the defaults: the poses with FloorClamp = false
        // and the default options agree exactly, and the default path keeps the pinned measurements
        // of FootContactTests (drift, height, segment change and added jump unchanged).
        var clip = LoadClip("pose_puppet.json").ToSomaClip();
        var target = TestRigs.SkeletonFor("Seed-san.vrm");
        var defaults = TransferClip.Transfer(clip, target, new ContactIkOptions());
        var explicitOff = TransferClip.Transfer(clip, target, new ContactIkOptions { FloorClamp = false });
        for (var frame = 0; frame < clip.FrameCount; frame++)
        {
            Assert.Equal(defaults.Poses[frame].RootTranslation, explicitOff.Poses[frame].RootTranslation);
            for (var joint = 0; joint < target.Count; joint++)
            {
                Assert.True(
                    QuaternionMath.AngleBetweenDegrees(defaults.Poses[frame].LocalRotations[joint], explicitOff.Poses[frame].LocalRotations[joint]) <= 1e-5,
                    $"frame {frame} joint {target.SemanticOf(joint)}: FloorClamp = false changed the default pose");
            }
        }
    }

    [Fact]
    public void FloorClampSwitch_SelectsTheOptions_AloneAndCombined()
    {
        Assert.False(VisualClipGenerator.Program.FloorClampRequested(Array.Empty<string>()));
        Assert.True(VisualClipGenerator.Program.FloorClampRequested(new[] { "--floor-clamp" }));
        Assert.True(VisualClipGenerator.Program.ContactIkRequested(new[] { "--floor-clamp" }));

        Assert.Null(VisualClipGenerator.Program.ContactIkOptionsFrom(Array.Empty<string>()));

        var alone = VisualClipGenerator.Program.ContactIkOptionsFrom(new[] { "--floor-clamp" });
        Assert.NotNull(alone);
        Assert.False(alone!.Enable);
        Assert.True(alone.FloorClamp);
        Assert.False(alone.InPlace);

        var withIk = VisualClipGenerator.Program.ContactIkOptionsFrom(new[] { "--contact-ik", "--floor-clamp" });
        Assert.NotNull(withIk);
        Assert.True(withIk!.Enable);
        Assert.True(withIk.FloorClamp);
        Assert.False(withIk.InPlace);

        var inPlace = VisualClipGenerator.Program.ContactIkOptionsFrom(new[] { "--contact-ik-inplace", "--floor-clamp" });
        Assert.NotNull(inPlace);
        Assert.True(inPlace!.Enable);
        Assert.True(inPlace.FloorClamp);
        Assert.True(inPlace.InPlace);

        var ikOnly = VisualClipGenerator.Program.ContactIkOptionsFrom(new[] { "--contact-ik" });
        Assert.NotNull(ikOnly);
        Assert.True(ikOnly!.Enable);
        Assert.False(ikOnly.FloorClamp);
    }

    [Fact]
    public void FloorClampSwitch_ChangesTheGeneratorOutput_OnlyWhenPresent()
    {
        var repoRoot = RepositoryRoot();
        var clipPath = Path.Combine(repoRoot, "tools", "visual-clip-generator", "source-clip-demo.json");
        var fixturesDir = Path.Combine(repoRoot, "fixtures");
        var root = Path.Combine(Path.GetTempPath(), "vrm-floor-clamp-" + Guid.NewGuid().ToString("N"));
        var offDir = Path.Combine(root, "off");
        var clampDir = Path.Combine(root, "clamp");
        var ikDir = Path.Combine(root, "ik");
        var bothDir = Path.Combine(root, "both");
        try
        {
            foreach (var (dir, extra) in new[]
                     {
                         (offDir, Array.Empty<string>()),
                         (clampDir, new[] { "--floor-clamp" }),
                         (ikDir, new[] { "--contact-ik" }),
                         (bothDir, new[] { "--contact-ik", "--floor-clamp" }),
                     })
            {
                Assert.Equal(0, VisualClipGenerator.Program.Main(new[]
                {
                    "--clip", clipPath,
                    "--characters", "humanis-default",
                    "--fixtures", fixturesDir,
                    "--out", dir,
                }.Concat(extra).ToArray()));
            }

            // Off stays byte-identical to the no-option transfer (the pin in VisualClipGeneratorContactIkTests),
            // and the clamp changes the output; the clamped rows differ from the IK-only rows only by the clamp.
            Assert.NotEqual(
                File.ReadAllBytes(Path.Combine(offDir, "humanis-default.expected.json")),
                File.ReadAllBytes(Path.Combine(clampDir, "humanis-default.expected.json")));
            Assert.NotEqual(
                File.ReadAllBytes(Path.Combine(ikDir, "humanis-default.expected.json")),
                File.ReadAllBytes(Path.Combine(bothDir, "humanis-default.expected.json")));
            Assert.NotEqual(
                File.ReadAllBytes(Path.Combine(offDir, "humanis-default.vrma")),
                File.ReadAllBytes(Path.Combine(clampDir, "humanis-default.vrma")));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    // ---- Measurement --------------------------------------------------------------------

    private static SourceClip LoadClip(string file)
        => SourceClip.Load(Path.Combine(AppContext.BaseDirectory, "demo-clips", file));

    private static SourceClip LoadScenarioClip(string file)
        => SourceClip.Load(Path.Combine(AppContext.BaseDirectory, "scenario-clips", file));

    private static List<Pose> SampleSource(SomaClip clip)
    {
        var poses = new List<Pose>(clip.FrameCount);
        for (var frame = 0; frame < clip.FrameCount; frame++)
        {
            poses.Add(SomaAdapter.Decode(clip.Frames[frame], clip.RotationConvention, clip.RestReference));
        }

        return poses;
    }

    private static IReadOnlyList<DepthRow> MeasureDepths()
    {
        var clip = LoadClip("pose_puppet.json").ToSomaClip();
        var rows = new List<DepthRow>();
        foreach (var fixture in DemoFixtures)
        {
            var target = TestRigs.SkeletonFor(fixture);
            var on = TransferClip.Transfer(clip, target, new ContactIkOptions());
            var clamped = TransferClip.Transfer(clip, target, new ContactIkOptions { FloorClamp = true });
            var sole = FootSoleGeometry(target);
            var standOn = MaxDepth(target, on.Poses, StandUpFirstFrame, StandUpLastFrame);
            var standClamped = MaxDepth(target, clamped.Poses, StandUpFirstFrame, StandUpLastFrame);
            var sitOn = MaxDepth(target, on.Poses, SitFloorFirstFrame, SitFloorLastFrame);
            var sitClamped = MaxDepth(target, clamped.Poses, SitFloorFirstFrame, SitFloorLastFrame);
            var lyingOn = MaxDepth(target, on.Poses, LyingFirstFrame, LyingLastFrame);
            var lyingClamped = MaxDepth(target, clamped.Poses, LyingFirstFrame, LyingLastFrame);
            var soleStand = MaxSoleDepth(target, clamped.Poses, StandUpFirstFrame, StandUpLastFrame, sole);
            var soleSit = MaxSoleDepth(target, clamped.Poses, SitFloorFirstFrame, SitFloorLastFrame, sole);
            var soleLying = MaxSoleDepth(target, clamped.Poses, LyingFirstFrame, LyingLastFrame, sole);
            var soleAll = MaxSoleDepth(target, clamped.Poses, 0, clip.FrameCount - 1, sole);
            var (lyingAnkleMin, lyingAnkleMax, lyingChange) = LyingAnkles(target, on.Poses, clamped.Poses, LyingFirstFrame, LyingLastFrame);
            var (maxRotation, maxWhere) = MaxJointRotation(target, on.Poses, clamped.Poses, clip.FrameCount);
            var (flexNegStand, _, _) = KneeFlexion(target, clamped.Poses, StandUpFirstFrame, StandUpLastFrame);
            var (flexNegSit, flexMinSit, _) = KneeFlexion(target, clamped.Poses, SitFloorFirstFrame, SitFloorLastFrame);
            var (segmentOn, localOn) = LegJumps(target, on.Poses, StandUpFirstFrame, StandUpLastFrame);
            var (segmentClamped, localClamped) = LegJumps(target, clamped.Poses, StandUpFirstFrame, StandUpLastFrame);
            rows.Add(new DepthRow(
                Path.GetFileNameWithoutExtension(fixture),
                standOn.Depth,
                standClamped.Depth,
                sitOn.Depth,
                sitClamped.Depth,
                lyingOn.Depth,
                lyingClamped.Depth,
                soleStand,
                soleSit,
                soleLying,
                soleAll,
                lyingAnkleMin,
                lyingAnkleMax,
                target.RestPosition(target.IndexOf(HumanoidJoint.LeftFoot)).Y,
                lyingChange,
                maxRotation,
                maxWhere,
                flexNegStand,
                flexNegSit,
                flexMinSit,
                standOn.Where,
                segmentOn,
                segmentClamped,
                localOn,
                localClamped));
        }

        return rows;
    }

    private readonly record struct SoleGeometry(Vector3 HeelLocal, Vector3 BallLocal, int FootIndex, int ToeIndex, HumanoidJoint Foot);

    private readonly record struct LegHinge(int Upper, int Lower, int Foot, Vector3 HingeLocal);

    private static SoleGeometry[] FootSoleGeometry(Skeleton target)
    {
        var result = new List<SoleGeometry>();
        foreach (var foot in new[] { HumanoidJoint.LeftFoot, HumanoidJoint.RightFoot })
        {
            var footIndex = target.IndexOf(foot);
            if (footIndex < 0)
            {
                continue;
            }

            var toe = foot == HumanoidJoint.LeftFoot ? HumanoidJoint.LeftToes : HumanoidJoint.RightToes;
            var toeIndex = target.IndexOf(toe);
            var restFoot = target.RestPosition(footIndex);
            var inverse = QuaternionMath.Conjugate(target.RestWorldRotation(footIndex));
            var heel = QuaternionMath.Rotate(new Vector3(0f, -restFoot.Y, 0f), inverse);
            var ball = toeIndex >= 0
                ? QuaternionMath.Rotate(
                    new Vector3(target.RestPosition(toeIndex).X - restFoot.X, -restFoot.Y, target.RestPosition(toeIndex).Z - restFoot.Z),
                    inverse)
                : heel;
            result.Add(new SoleGeometry(heel, ball, footIndex, toeIndex, foot));
        }

        return result.ToArray();
    }

    private static (double Depth, string Where) SoleDepth(Skeleton target, Pose pose, int frame, SoleGeometry[] sole)
    {
        var world = target.ForwardKinematics(pose, out var positions);
        double worst = 0.0;
        var where = "-";
        foreach (var item in sole)
        {
            var lowest = positions[item.FootIndex].Y + QuaternionMath.Rotate(item.HeelLocal, world[item.FootIndex]).Y;
            if (item.ToeIndex >= 0)
            {
                lowest = MathF.Min(lowest, positions[item.FootIndex].Y + QuaternionMath.Rotate(item.BallLocal, world[item.FootIndex]).Y);
            }

            var depth = Math.Max(0.0, -lowest);
            if (depth > worst)
            {
                worst = depth;
                where = $"{item.Foot} sole @ frame {frame}";
            }
        }

        return (worst, where);
    }

    private static double MaxSoleDepth(Skeleton target, IReadOnlyList<Pose> poses, int first, int last, SoleGeometry[] sole)
    {
        double worst = 0.0;
        for (var frame = first; frame <= last && frame < poses.Count; frame++)
        {
            worst = Math.Max(worst, SoleDepth(target, poses[frame], frame, sole).Depth);
        }

        return worst;
    }

    private static (double Min, double Max, double JointChange) LyingAnkles(
        Skeleton target,
        IReadOnlyList<Pose> on,
        IReadOnlyList<Pose> clamped,
        int first,
        int last)
    {
        double min = double.MaxValue;
        double max = double.MinValue;
        double change = 0.0;
        for (var frame = first; frame <= last && frame < clamped.Count; frame++)
        {
            var positions = target.JointPositions(clamped[frame]);
            foreach (var joint in new[] { HumanoidJoint.LeftFoot, HumanoidJoint.RightFoot })
            {
                var index = target.IndexOf(joint);
                if (index < 0)
                {
                    continue;
                }

                var y = (double)positions[index].Y;
                min = Math.Min(min, y);
                max = Math.Max(max, y);
            }

            foreach (var joint in LegJoints)
            {
                var index = target.IndexOf(joint);
                if (index >= 0)
                {
                    change = Math.Max(change, QuaternionMath.AngleBetweenDegrees(on[frame].LocalRotations[index], clamped[frame].LocalRotations[index]));
                }
            }
        }

        return (min, max, change);
    }

    private static (double Max, string Where) MaxJointRotation(Skeleton target, IReadOnlyList<Pose> on, IReadOnlyList<Pose> clamped, int frameCount)
    {
        double max = 0.0;
        var where = "-";
        for (var frame = 0; frame < frameCount; frame++)
        {
            foreach (var joint in LegJoints)
            {
                var index = target.IndexOf(joint);
                if (index < 0)
                {
                    continue;
                }

                var angle = QuaternionMath.AngleBetweenDegrees(on[frame].LocalRotations[index], clamped[frame].LocalRotations[index]);
                if (angle > max)
                {
                    max = angle;
                    where = $"{joint} @ frame {frame}";
                }
            }
        }

        return (max, where);
    }

    private static (int Negative, double Min, int Count) KneeFlexion(Skeleton target, IReadOnlyList<Pose> poses, int first, int last)
    {
        var legs = new List<LegHinge>();
        foreach (var (upper, lower, foot, toe) in new[]
                 {
                     (HumanoidJoint.LeftUpperLeg, HumanoidJoint.LeftLowerLeg, HumanoidJoint.LeftFoot, HumanoidJoint.LeftToes),
                     (HumanoidJoint.RightUpperLeg, HumanoidJoint.RightLowerLeg, HumanoidJoint.RightFoot, HumanoidJoint.RightToes),
                 })
        {
            var ui = target.IndexOf(upper);
            var li = target.IndexOf(lower);
            var fi = target.IndexOf(foot);
            var ti = target.IndexOf(toe);
            if (ui < 0 || li < 0 || fi < 0)
            {
                continue;
            }

            var restFoot = target.RestPosition(fi);
            var forward = ti >= 0
                ? new Vector3(target.RestPosition(ti).X - restFoot.X, 0f, target.RestPosition(ti).Z - restFoot.Z)
                : Vector3.UnitZ;
            var thigh = target.RestPosition(li) - target.RestPosition(ui);
            if (forward.LengthSquared() <= 1e-12f || thigh.LengthSquared() <= 1e-12f)
            {
                continue;
            }

            var hingeWorld = Vector3.Cross(Vector3.Normalize(forward), Vector3.Normalize(thigh));
            if (hingeWorld.LengthSquared() <= 1e-12f)
            {
                continue;
            }

            var hingeLocal = QuaternionMath.Rotate(Vector3.Normalize(hingeWorld), QuaternionMath.Conjugate(target.RestWorldRotation(ui)));
            legs.Add(new LegHinge(ui, li, fi, hingeLocal));
        }

        var negative = 0;
        var min = double.MaxValue;
        var count = 0;
        for (var frame = first; frame <= last && frame < poses.Count; frame++)
        {
            var world = target.ForwardKinematics(poses[frame], out var positions);
            foreach (var leg in legs)
            {
                var hinge = QuaternionMath.Rotate(leg.HingeLocal, world[leg.Upper]);
                var u = Vector3.Normalize(positions[leg.Lower] - positions[leg.Upper]);
                var s = Vector3.Normalize(positions[leg.Foot] - positions[leg.Lower]);
                var sign = (double)Vector3.Dot(Vector3.Cross(u, s), hinge);
                count++;
                min = Math.Min(min, sign);
                if (sign < 0.0)
                {
                    negative++;
                }
            }
        }

        return (negative, min <= double.MaxValue ? min : 0.0, count);
    }

    private static (double Depth, string Where) MaxDepth(Skeleton target, IReadOnlyList<Pose> poses, int first, int last)
    {
        double worst = 0.0;
        var where = "-";
        for (var frame = first; frame <= last && frame < poses.Count; frame++)
        {
            var positions = target.JointPositions(poses[frame]);
            foreach (var joint in ContactJoints)
            {
                var index = target.IndexOf(joint);
                if (index < 0)
                {
                    continue;
                }

                var depth = (double)(target.RestPosition(index).Y - positions[index].Y);
                if (depth > worst)
                {
                    worst = depth;
                    where = $"{joint} @ frame {frame}";
                }
            }
        }

        return (worst, where);
    }

    /// <summary>
    /// The largest frame-to-frame change over the six leg joints in the frames of a region: the
    /// world leg-segment direction angle (`upperLeg -> lowerLeg` and `lowerLeg -> foot`, both sides)
    /// and the local-rotation angle. The segment angle is the reported "leg frame-to-frame rotation".
    /// </summary>
    private static (double Segment, double Local) LegJumps(Skeleton target, IReadOnlyList<Pose> poses, int first, int last)
    {
        double segment = 0.0;
        double local = 0.0;
        for (var frame = Math.Max(1, first); frame <= last && frame < poses.Count; frame++)
        {
            foreach (var joint in LegJoints)
            {
                var index = target.IndexOf(joint);
                if (index < 0)
                {
                    continue;
                }

                local = Math.Max(local, QuaternionMath.AngleBetweenDegrees(poses[frame - 1].LocalRotations[index], poses[frame].LocalRotations[index]));
            }

            var positions = target.JointPositions(poses[frame]);
            var previous = target.JointPositions(poses[frame - 1]);
            foreach (var legSegment in LegSegments)
            {
                var parent = target.IndexOf(legSegment.Parent);
                var child = target.IndexOf(legSegment.Child);
                if (parent < 0 || child < 0)
                {
                    continue;
                }

                var a = Vector3.Normalize(positions[child] - positions[parent]);
                var b = Vector3.Normalize(previous[child] - previous[parent]);
                var angle = Math.Acos(Math.Clamp((double)Vector3.Dot(a, b), -1.0, 1.0)) * (180.0 / Math.PI);
                segment = Math.Max(segment, angle);
            }
        }

        return (segment, local);
    }

    private static IReadOnlyList<RegressionRow> MeasureRegression()
    {
        var rows = new List<RegressionRow>();
        var clips = new (string Name, string Dir, string File, bool InPlace)[]
        {
            ("soma_walk_demo", "demo-clips", "source-clip-demo.json", false),
            ("sit_on_floor", "scenario-clips", "sit_on_floor.json", false),
            ("in_place_fixture", "demo-clips", "source-clip-demo-inplace.json", true),
        };

        foreach (var (name, dir, file, inPlace) in clips)
        {
            var source = dir == "demo-clips" ? LoadClip(file) : LoadScenarioClip(file);
            var clip = source.ToSomaClip();
            var soma = SomaAdapter.Skeleton;
            var sourcePoses = SampleSource(clip);
            foreach (var fixture in DemoFixtures)
            {
                var target = TestRigs.SkeletonFor(fixture);
                var off = TransferClip.Transfer(clip, target);
                var onOptions = new ContactIkOptions { InPlace = inPlace };
                var clampedOptions = new ContactIkOptions { InPlace = inPlace, FloorClamp = true };
                var on = TransferClip.Transfer(clip, target, onOptions);
                var clamped = TransferClip.Transfer(clip, target, clampedOptions);
                Assert.True(on.ContactIkApplied);
                Assert.True(clamped.ContactIkApplied);

                var planted = FootContactSolver.ResolvePlantedContacts(clip, soma, sourcePoses, onOptions);
                var labels = planted.Select(frame => (IReadOnlyCollection<HumanoidJoint>?)frame).ToList();
                var ground = inPlace ? FootContactSolver.ResolveGroundVelocity(clip, soma, sourcePoses, onOptions) : Vector3.Zero;
                var reportOn = SourceRelativeMetrics.Evaluate(soma, target, sourcePoses, on.Poses, labels, clip.Fps, ground);
                var reportClamped = SourceRelativeMetrics.Evaluate(soma, target, sourcePoses, clamped.Poses, labels, clip.Fps, ground);
                var (segmentOn, _) = SegmentChange(target, off.Poses, on.Poses, clip.FrameCount);
                var (segmentClamped, _) = SegmentChange(target, off.Poses, clamped.Poses, clip.FrameCount);
                rows.Add(new RegressionRow(
                    name,
                    Path.GetFileNameWithoutExtension(fixture),
                    reportOn.PlantedFootDriftMetres,
                    reportClamped.PlantedFootDriftMetres,
                    reportOn.PlantedFootHeightErrorMetres,
                    reportClamped.PlantedFootHeightErrorMetres,
                    segmentOn,
                    segmentClamped,
                    AddedJump(target, off.Poses, on.Poses, clip.FrameCount),
                    AddedJump(target, off.Poses, clamped.Poses, clip.FrameCount)));
            }
        }

        return rows;
    }

    private static (double Max, string Where) SegmentChange(
        Skeleton target,
        IReadOnlyList<Pose> baseline,
        IReadOnlyList<Pose> compared,
        int frameCount)
    {
        double max = 0.0;
        var where = "-";
        for (var frame = 0; frame < frameCount; frame++)
        {
            var errors = SourceRelativeMetrics.SegmentDirectionErrors(target, baseline[frame], target, compared[frame]);
            foreach (var segment in LegSegments)
            {
                if (errors.TryGetValue(segment, out var value) && value > max)
                {
                    max = value;
                    where = segment.ToString();
                }
            }
        }

        return (max, where);
    }

    private static double AddedJump(
        Skeleton target,
        IReadOnlyList<Pose> baseline,
        IReadOnlyList<Pose> compared,
        int frameCount)
    {
        double added = 0.0;
        for (var frame = 1; frame < frameCount; frame++)
        {
            for (var joint = 0; joint < target.Count; joint++)
            {
                var offAngle = QuaternionMath.AngleBetweenDegrees(baseline[frame - 1].LocalRotations[joint], baseline[frame].LocalRotations[joint]);
                var onAngle = QuaternionMath.AngleBetweenDegrees(compared[frame - 1].LocalRotations[joint], compared[frame].LocalRotations[joint]);
                added = Math.Max(added, onAngle - offAngle);
            }
        }

        return added;
    }

    // ---- Report -------------------------------------------------------------------------

    [Fact]
    public void FloorClampOnly_OnMotionBricksDemoClips_EliminatesSolePenetration()
    {
        var clampOnly = new ContactIkOptions { Enable = false, FloorClamp = true };
        var summary = new StringBuilder();
        foreach (var clipFile in new[] { "pose_puppet.json", "moving_chair.json", "parkour.json" })
        {
            var clipPath = Path.Combine(AppContext.BaseDirectory, "demo-clips", clipFile);
            var clip = SourceClip.Load(clipPath).ToSomaClip();
            foreach (var fixture in DemoFixtures)
            {
                var target = TestRigs.SkeletonFor(fixture);
                var sole = FootSoleGeometry(target);
                var off = TransferClip.Transfer(clip, target);
                var clamped = TransferClip.Transfer(clip, target, clampOnly);

                var soleOff = 0.0;
                var soleOffWhere = "-";
                var clampedFrames = 0;
                for (var f = 0; f < clip.FrameCount; f++)
                {
                    var (d, w) = SoleDepth(target, off.Poses[f], f, sole);
                    if (d > soleOff)
                    {
                        soleOff = d;
                        soleOffWhere = w;
                    }

                    if (d > 1e-5)
                    {
                        clampedFrames++;
                    }
                }

                var soleOn = MaxSoleDepth(target, clamped.Poses, 0, clip.FrameCount - 1, sole);
                Assert.True(soleOn <= 0.0005, $"{clipFile} / {fixture}: clamped sole depth {soleOn * 1000.0:F3} mm exceeds 0.5 mm");

                var (maxRot, maxWhere) = MaxJointRotation(target, off.Poses, clamped.Poses, clip.FrameCount);
                var (flexNegOff, _, _) = KneeFlexion(target, off.Poses, 0, clip.FrameCount - 1);
                var (flexNegClamp, flexMinClamp, _) = KneeFlexion(target, clamped.Poses, 0, clip.FrameCount - 1);
                var addedJump = AddedJump(target, off.Poses, clamped.Poses, clip.FrameCount);
                var (segChange, segWhere) = SegmentChange(target, off.Poses, clamped.Poses, clip.FrameCount);

                summary.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "{0} | {1} | frames={2} clampedFrames={3} | soleOffMm={4:F2} ({5}) -> soleClampMm={6:F2} | maxRotDeg={7:F2} ({8}) | segChangeDeg={9:F2} ({10}) | addedJumpDeg={11:F3} | kneeNegOff={12} kneeNegClamp={13} flexMin={14:F3}",
                    clip.Name,
                    Path.GetFileNameWithoutExtension(fixture),
                    clip.FrameCount,
                    clampedFrames,
                    soleOff * 1000.0,
                    soleOffWhere,
                    soleOn * 1000.0,
                    maxRot,
                    maxWhere,
                    segChange,
                    segWhere,
                    addedJump,
                    flexNegOff,
                    flexNegClamp,
                    flexMinClamp));
            }
        }

        var outPath = Environment.GetEnvironmentVariable("VRM_WRITE_DEMO_FLOOR_CLAMP");
        if (!string.IsNullOrWhiteSpace(outPath))
        {
            File.WriteAllText(outPath, summary.ToString());
        }
    }

    internal static void AppendReportSection(StringBuilder builder)
    {
        var depths = MeasuredDepths.Value;
        var regression = MeasuredRegression.Value;
        builder.AppendLine("## Floor-clamp pass [NUM]");
        builder.AppendLine();
        builder.AppendLine("`ContactIkOptions.FloorClamp` (default `false`) adds a pass after the planted-foot IK and before");
        builder.AppendLine("the pose is stored (`docs/MATH.md` section 11.8): every foot whose sole points (the rest floor");
        builder.AppendLine("points under the foot and toe joints, carried by the foot's current world orientation) lie below");
        builder.AppendLine("the floor is lifted until the lowest sole point reaches `y = 0`, with the leg solved at full");
        builder.AppendLine("weight and the foot world orientation kept. Before solving the legs, when leg-only vertical");
        builder.AppendLine("clamping would rotate either thigh more than `6°` from its pre-clamp direction (as in deep");
        builder.AppendLine("seated poses on rigs with a tall rest ankle and longer shin than thigh), the pass applies the");
        builder.AppendLine("smallest vertical root lift that keeps both thighs within `6°` and solves any remaining sole");
        builder.AppendLine("deficit on the legs. The knee pole stays on the FK knee's side of the");
        builder.AppendLine("hip-to-target line, with the thigh's front projected off that line when the FK knee is");
        builder.AppendLine("near-straight (a pole under 2% of the thigh length). The pass is independent of the");
        builder.AppendLine("planted-contact classification and of `Enable`: `Enable = false, FloorClamp = true` runs the");
        builder.AppendLine("clamp alone, while `FloorClamp = true` with the default options runs it after the planted solve");
        builder.AppendLine("(`tools/visual-clip-generator --floor-clamp`, alone or with `--contact-ik` /");
        builder.AppendLine("`--contact-ik-inplace`); `TransferClipResult.ContactIkApplied` is true when either pass ran. The");
        builder.AppendLine("no-switch generator output stays byte-identical and the library default keeps the pass off.");
        builder.AppendLine();
        builder.AppendLine("Measured on `pose_puppet` on the three demo characters with the planted solve on");
        builder.AppendLine("(`new ContactIkOptions()`, the `on` column) and with the clamp added (`new ContactIkOptions { FloorClamp = true }`,");
        builder.AppendLine("the `on + clamp` column). Regions: stand-up = frames 306–384 (the last generation, sit floor to");
        builder.AppendLine("one-leg stand); sit-floor = frames 0–104 (the first generation, stand to sit on the floor); lying =");
        builder.AppendLine("frames 185–229 (the 45 lying frames of the clip, lying capture at 200).");
        builder.AppendLine();
        builder.AppendLine("**Rest-height contact-joint depth** (`rest_y - y` over the four contact joints, positive = below");
        builder.AppendLine("the standing rest-height plane — the T-001324 metric). With the sole-plane target a tilted foot");
        builder.AppendLine("sits below its standing ankle height by design: the stand-up and sit-floor joints leave the rest");
        builder.AppendLine("height where the foot is tilted, and the lying frames are not lifted at all.");
        builder.AppendLine();
        builder.AppendLine("| character | stand-up depth on (cm) | stand-up depth on + clamp (cm) | sit-floor depth on (cm) | sit-floor depth on + clamp (cm) | lying depth on (cm) | lying depth on + clamp (cm) | worst stand-up joint @ frame |");
        builder.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: | ---: | --- |");
        foreach (var row in depths)
        {
            builder.AppendLine(
                $"| {row.Character} | {Cm(row.StandUpOn)} | {Cm4(row.StandUpClamped)} | {Cm(row.SitFloorOn)} | {Cm4(row.SitFloorClamped)} | "
                + $"{Cm(row.LyingOn)} | {Cm4(row.LyingClamped)} | {row.StandUpWorstOn} |");
        }

        builder.AppendLine();
        builder.AppendLine("**Sole floor-contact depth** (the lowest sole point below `y = 0`; 0 = the sole is on or above the");
        builder.AppendLine("floor). All four regions are 0 after the clamp:");
        builder.AppendLine();
        builder.AppendLine("| character | stand-up sole on + clamp (mm) | sit-floor sole on + clamp (mm) | lying sole on + clamp (mm) | all-frame sole on + clamp (mm) |");
        builder.AppendLine("| --- | ---: | ---: | ---: | ---: |");
        foreach (var row in depths)
        {
            builder.AppendLine(
                $"| {row.Character} | {Mm(row.SoleStandUpClamped)} | {Mm(row.SoleSitFloorClamped)} | {Mm(row.SoleLyingClamped)} | {Mm(row.SoleAllClamped)} |");
        }

        builder.AppendLine();
        builder.AppendLine("**Anatomy metrics.** Lying ankle height over frames 185–229 next to the standing ankle rest height");
        builder.AppendLine("(the lying frames are not lifted, so the ankle stays at the clip's own height); the largest local");
        builder.AppendLine("leg-joint rotation of the clamped pose against the unclamped pose at the same frame (the T-001326");
        builder.AppendLine("culprit was 153.4° at frame 51 `rightLowerLeg`); and the knee flexion side — frames whose solved");
        builder.AppendLine("knee lies on the hyperextension side of the thigh's hinge axis (hip-knee-ankle sign, negative =");
        builder.AppendLine("hyperextended), in the stand-up and sit-floor regions:");
        builder.AppendLine();
        builder.AppendLine("| character | lying ankle height min–max (m) | standing ankle rest (m) | lying joint change (deg) | max joint rotation vs on (deg) | knee flexion negative frames stand-up / sit-floor | sit-floor flexion min |");
        builder.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: | ---: |");
        foreach (var row in depths)
        {
            builder.AppendLine(
                $"| {row.Character} | {F(row.LyingAnkleMin, 4)}–{F(row.LyingAnkleHeight, 4)} | {F(row.RestAnkleHeight, 4)} | {F(row.LyingJointChange, 4)} | "
                + $"{F(row.MaxJointRotation, 1)} ({row.MaxJointRotationWhere}) | {row.KneeFlexionNegativeStandUp} / {row.KneeFlexionNegativeSitFloor} | {F(row.KneeFlexionMinClamped, 3)} |");
        }

        builder.AppendLine();
        builder.AppendLine("| character | stand-up leg segment jump on (deg) | stand-up leg segment jump on + clamp (deg) | stand-up leg local jump on (deg) | stand-up leg local jump on + clamp (deg) |");
        builder.AppendLine("| --- | ---: | ---: | ---: | ---: |");
        foreach (var row in depths)
        {
            builder.AppendLine(
                $"| {row.Character} | {F(row.SegmentJumpOn)} | {F(row.SegmentJumpClamped)} | {F(row.LocalJumpOn)} | {F(row.LocalJumpClamped)} |");
        }

        builder.AppendLine();
        builder.AppendLine("**Four-bar regression check.** Rows where the solve on passes all four bars keep passing with the");
        builder.AppendLine("clamp added (the same planted set, labels and metrics as `FootContactTests`; the in-place fixture");
        builder.AppendLine("uses `InPlace = true` and its derived ground velocity):");
        builder.AppendLine();
        builder.AppendLine("| clip | character | drift on / on + clamp (mm) | height on / on + clamp (mm) | leg segment change on / on + clamp (deg) | added jump on / on + clamp (deg) | four bars on + clamp |");
        builder.AppendLine("| --- | --- | ---: | ---: | ---: | ---: | --- |");
        foreach (var row in regression)
        {
            builder.AppendLine(
                $"| {row.Clip} | {row.Character} | {Mm(row.DriftOn)} / {Mm(row.DriftClamped)} | {Mm(row.HeightOn)} / {Mm(row.HeightClamped)} | "
                + $"{F(row.SegmentChangeOn)} / {F(row.SegmentChangeClamped)} | {F(row.AddedJumpOn)} / {F(row.AddedJumpClamped)} | {(row.PassesClamped ? "pass" : "**fail**")} |");
        }

        builder.AppendLine();
        builder.AppendLine("**Residuals.** The clamp lifts the sole points derived from the foot and toe joint rest");
        builder.AppendLine("positions (the rest floor point under each joint carried by the foot's world orientation); it does");
        builder.AppendLine("not model a heel offset behind the ankle, so a foot tilted toes-up rests with its ankle near the");
        builder.AppendLine("floor. The smoother pose_puppet clip keeps the ankle target in front of the hip in the sit-floor");
        builder.AppendLine("frames: the thigh keeps its FK roll, the hinge flexion sign stays on the flexion side in every");
        builder.AppendLine("stand-up and sit-floor frame (counts above) and the old T-001326 negative sign and knee dip are");
        builder.AppendLine("gone, so the thigh-roll alignment measured in T-001328 (24.5° frame-to-frame jump on the");
        builder.AppendLine("planted-solve `sit_on_floor` clip) is still not applied.");
        builder.AppendLine();
    }

    private static string Cm(double metres) => (metres * 100.0).ToString("F2", CultureInfo.InvariantCulture);

    private static string Cm4(double metres) => (metres * 100.0).ToString("F4", CultureInfo.InvariantCulture);

    private static string F(double value, int digits = 3) => value.ToString("F" + digits.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);

    private static string Mm(double metres) => (metres * 1000.0).ToString("F2", CultureInfo.InvariantCulture);

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "VrmSomaRetarget.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("cannot find the repository root above " + AppContext.BaseDirectory);
    }
}
