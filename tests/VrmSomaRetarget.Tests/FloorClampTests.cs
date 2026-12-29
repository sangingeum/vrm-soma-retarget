using System.Globalization;
using System.Text;
using VrmSomaRetarget.Clips;

namespace VrmSomaRetarget.Tests;

/// <summary>
/// The floor-clamp pass (<c>ContactIkOptions.FloorClamp</c>, MATH section 11.8): lifts every foot
/// whose ankle or toes lie below their rest height back onto the rest-height plane, independently of
/// the planted-contact classification. Measured on <c>pose_puppet</c> (stand-up frames 173-228,
/// sit-floor frames 0-57 and the 74 lying frames 80-153) on the three demo characters, with the
/// planted solve on and with the clamp added, plus the four-bar regression check on the rows where
/// the solve on passes all four bars. Also the option and generator-switch surface.
/// </summary>
public class FloorClampTests
{
    private const double DriftBarMetres = 0.005;
    private const double HeightBarMetres = 0.005;
    private const double SegmentChangeBarDegrees = 10.0;
    private const double JumpBarDegrees = 5.0;

    internal const int StandUpFirstFrame = 173;
    internal const int StandUpLastFrame = 228;
    internal const int SitFloorFirstFrame = 0;
    internal const int SitFloorLastFrame = 57;
    internal const int LyingFirstFrame = 80;
    internal const int LyingLastFrame = 153;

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
        string StandUpWorstOn,
        string StandUpWorstClamped,
        double SegmentJumpOn,
        double SegmentJumpClamped,
        double LocalJumpOn,
        double LocalJumpClamped,
        double AllFrameMaxClamped)
    {
        public bool StandUpClampedMeetsFloor => StandUpClamped <= 0.0005;
        public bool SitFloorClampedMeetsFloor => SitFloorClamped <= 0.0005;
        public bool LyingClampedMeetsFloor => LyingClamped <= 0.0005;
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
    public void FloorClamp_LiftsTheStandUpAndSitFloorFeetToTheRestHeight()
    {
        var rows = MeasuredDepths.Value;
        Assert.Equal(DemoFixtures.Length, rows.Count);

        // The owner's measured depths with the planted solve on (no clamp yet): stand-up
        // 20 / 31 / 30 cm (Seed-san / humanis-default / Sakurada_Fumiriya) and sit-floor 33-46 cm.
        var expectedStandUp = new Dictionary<string, double>
        {
            ["Seed-san"] = 0.2036,
            ["humanis-default"] = 0.3107,
            ["Sakurada_Fumiriya"] = 0.3007,
        };
        var expectedSitFloor = new Dictionary<string, double>
        {
            ["Seed-san"] = 0.3321,
            ["humanis-default"] = 0.4368,
            ["Sakurada_Fumiriya"] = 0.4632,
        };

        foreach (var row in rows)
        {
            Assert.InRange(row.StandUpOn, expectedStandUp[row.Character] - 0.0005, expectedStandUp[row.Character] + 0.0005);
            Assert.InRange(row.SitFloorOn, expectedSitFloor[row.Character] - 0.0005, expectedSitFloor[row.Character] + 0.0005);
            Assert.True(
                row.StandUpClamped <= 0.0005,
                $"{row.Character}: stand-up depth {Mm(row.StandUpClamped)} mm after the clamp (before {Mm(row.StandUpOn)} mm)");
            Assert.True(
                row.SitFloorClamped <= 0.0005,
                $"{row.Character}: sit-floor depth {Mm(row.SitFloorClamped)} mm after the clamp (before {Mm(row.SitFloorOn)} mm)");
            Assert.True(
                row.LyingClamped <= 0.0005,
                $"{row.Character}: lying depth {Mm(row.LyingClamped)} mm after the clamp (before {Mm(row.LyingOn)} mm)");
            Assert.True(
                row.AllFrameMaxClamped <= 0.0005,
                $"{row.Character}: the largest joint depth over the clip is {Mm(row.AllFrameMaxClamped)} mm after the clamp");
        }

        // The owner's quoted range: lying 33-46 cm before, 0 after.
        Assert.InRange(rows.Min(row => row.SitFloorOn) * 100.0, 33.0, 34.0);
        Assert.InRange(rows.Max(row => row.SitFloorOn) * 100.0, 46.0, 47.0);
    }

    [Fact]
    public void FloorClamp_LeavesTheLegFrameToFrameRotationUnchanged()
    {
        var rows = MeasuredDepths.Value;
        foreach (var row in rows)
        {
            Assert.InRange(row.SegmentJumpOn, 10.0, 11.0);
            Assert.InRange(row.SegmentJumpClamped, 9.0, 12.0);
            Assert.True(
                Math.Abs(row.SegmentJumpClamped - row.SegmentJumpOn) <= 1.5,
                $"{row.Character}: stand-up leg segment frame-to-frame rotation {F(row.SegmentJumpOn)} -> {F(row.SegmentJumpClamped)} deg");
        }

        // The local-rotation jump is reported, not gated: the clamp lifts the leg, so the local
        // angle between two frames grows a few degrees while the world segment directions hold.
        Assert.All(rows, row => Assert.InRange(row.LocalJumpOn, 11.0, 12.0));
        Assert.All(rows, row => Assert.InRange(row.LocalJumpClamped, 15.0, 16.0));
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

        // The clamp alone leaves the root height at the IK-off value and lifts both feet to the rest plane.
        for (var frame = 0; frame < clip.FrameCount; frame++)
        {
            Assert.Equal(off.Poses[frame].RootTranslation, clampOnly.Poses[frame].RootTranslation);
            var positions = target.JointPositions(clampOnly.Poses[frame]);
            foreach (var joint in ContactJoints)
            {
                var index = target.IndexOf(joint);
                if (index < 0)
                {
                    continue;
                }

                var depth = target.RestPosition(index).Y - positions[index].Y;
                Assert.True(
                    depth <= 0.0005f,
                    $"frame {frame} {joint}: clamp-alone depth {Mm(depth)} mm (the planted solve is off)");
            }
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
            var standOn = MaxDepth(target, on.Poses, StandUpFirstFrame, StandUpLastFrame);
            var standClamped = MaxDepth(target, clamped.Poses, StandUpFirstFrame, StandUpLastFrame);
            var sitOn = MaxDepth(target, on.Poses, SitFloorFirstFrame, SitFloorLastFrame);
            var sitClamped = MaxDepth(target, clamped.Poses, SitFloorFirstFrame, SitFloorLastFrame);
            var lyingOn = MaxDepth(target, on.Poses, LyingFirstFrame, LyingLastFrame);
            var lyingClamped = MaxDepth(target, clamped.Poses, LyingFirstFrame, LyingLastFrame);
            var allClamped = MaxDepth(target, clamped.Poses, 0, clip.FrameCount - 1);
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
                standOn.Where,
                standClamped.Where,
                segmentOn,
                segmentClamped,
                localOn,
                localClamped,
                allClamped.Depth));
        }

        return rows;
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

    internal static void AppendReportSection(StringBuilder builder)
    {
        var depths = MeasuredDepths.Value;
        var regression = MeasuredRegression.Value;
        builder.AppendLine("## Floor-clamp pass [NUM]");
        builder.AppendLine();
        builder.AppendLine("`ContactIkOptions.FloorClamp` (default `false`) adds a pass after the planted-foot IK and before");
        builder.AppendLine("the pose is stored (`docs/MATH.md` section 11.8): each foot whose ankle or toes lie below its rest");
        builder.AppendLine("height is lifted so both reach the rest height, with the leg solved at full weight and the foot");
        builder.AppendLine("world orientation kept. The pass is independent of the planted-contact classification and of");
        builder.AppendLine("`Enable`: `Enable = false, FloorClamp = true` runs the clamp alone, while `FloorClamp = true` with the");
        builder.AppendLine("default options runs it after the planted solve (`tools/visual-clip-generator --floor-clamp`, alone");
        builder.AppendLine("or with `--contact-ik` / `--contact-ik-inplace`); `TransferClipResult.ContactIkApplied` is true when");
        builder.AppendLine("either pass ran. The no-switch generator output stays byte-identical and the library default keeps");
        builder.AppendLine("the pass off.");
        builder.AppendLine();
        builder.AppendLine("Measured on `pose_puppet` on the three demo characters with the planted solve on");
        builder.AppendLine("(`new ContactIkOptions()`, the `on` column) and with the clamp added (`new ContactIkOptions { FloorClamp = true }`,");
        builder.AppendLine("the `on + clamp` column). Regions: stand-up = frames 173–228 (the last generation, sit floor to");
        builder.AppendLine("one-leg stand); sit-floor = frames 0–57 (the first generation, stand to sit on the floor, peak at");
        builder.AppendLine("frames 49–51 — the 33–46 cm measurement quoted as the lying region); lying = frames 80–153 (the");
        builder.AppendLine("74 lying frames of the clip). Depth is the largest `rest_y - y` over the four contact joints and");
        builder.AppendLine("the frames of the region, positive = below the rest-height plane.");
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
        builder.AppendLine("| character | stand-up leg segment jump on (deg) | stand-up leg segment jump on + clamp (deg) | stand-up leg local jump on (deg) | stand-up leg local jump on + clamp (deg) | all-frame max joint depth on + clamp (mm) |");
        builder.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: |");
        foreach (var row in depths)
        {
            builder.AppendLine(
                $"| {row.Character} | {F(row.SegmentJumpOn)} | {F(row.SegmentJumpClamped)} | {F(row.LocalJumpOn)} | {F(row.LocalJumpClamped)} | {Mm(row.AllFrameMaxClamped)} |");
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
        builder.AppendLine("**Residual (joint clamp vs mesh).** The largest joint-level residual after the clamp over the three characters is");
        builder.AppendLine($"{Mm(depths.Max(row => row.AllFrameMaxClamped))} mm (from the reach clamp and float rounding). The clamp is joint-based: it lifts the");
        builder.AppendLine("ankle and toe joints to their rest height, while a tilted foot keeps its FK world orientation, so the");
        builder.AppendLine("skinned shoe/foot mesh can still dip below the plane. Measured on the clamped `pose_puppet` data");
        builder.AppendLine("(planted solve on, clamp on; linear-blend skinning of the foot/toes-weighted vertices of each");
        builder.AppendLine("fixture mesh — 1738 / 818 / 9072 vertices; the subset's rest minimum reproduces the documented");
        builder.AppendLine("rest mesh minima): the lowest vertex over the clip is −41.5 mm (Seed-san), −6.3 mm");
        builder.AppendLine("(humanis-default) and −38.2 mm (Sakurada_Fumiriya); in the stand-up region −33.1 / −6.3 / −37.1 mm");
        builder.AppendLine("and in the sit-floor region −41.5 / −1.7 / −38.2 mm. The remainder is the tilted shoe, not the");
        builder.AppendLine("ankle or toe joints.");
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
