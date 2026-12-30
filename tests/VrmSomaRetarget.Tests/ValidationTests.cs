using System.Globalization;
using System.Text;
using VrmSomaRetarget.Clips;

namespace VrmSomaRetarget.Tests;

/// <summary>
/// T9 of the implementation contract and the validation metrics of DESIGN section 4.5 / MATH
/// section 11: contact classification (E31), ground alignment (E32), contact preservation and
/// the validation report.
/// </summary>
public class ValidationTests
{
    [Theory]
    [InlineData(0.06000f, -0.00189f, 0.005f, ContactState.Planted)]
    [InlineData(0.03000f, -0.03189f, 0.000f, ContactState.Penetrated)]
    [InlineData(0.05500f, -0.00689f, 0.010f, ContactState.Planted)]
    [InlineData(0.11000f, 0.04811f, 0.000f, ContactState.Elevated)]
    [InlineData(0.06000f, -0.00189f, 0.400f, ContactState.Moving)]
    [InlineData(0.08190f, 0.02001f, 0.010f, ContactState.Elevated)]
    [InlineData(0.03188f, -0.03001f, 0.010f, ContactState.Penetrated)]
    public void ContactClassification_Matches_E31(float y, float expectedGap, float speed, ContactState expected)
    {
        // SOMA LeftFoot contact reference h_c = 0.06189 m (producer T-pose default).
        var gap = Contact.Gap(y, 0.06189f);
        AssertMath.ValueNear(expectedGap, gap, 1e-5, "gap = y - h_c");
        Assert.Equal(expected, Contact.Classify(gap, speed));
    }

    [Fact]
    public void ContactClassification_UsesTheBandEdgesInclusively()
    {
        var tolerances = ContactTolerances.Default;
        Assert.Equal(ContactState.Planted, Contact.Classify(-tolerances.PenetrationTolerance, 0f, tolerances));
        Assert.Equal(ContactState.Planted, Contact.Classify(tolerances.HeightTolerance, 0f, tolerances));
        Assert.Equal(ContactState.Planted, Contact.Classify(0f, tolerances.VelocityTolerance, tolerances));
        Assert.Equal(ContactState.Moving, Contact.Classify(0f, 0.1501f, tolerances));
        Assert.Equal(ContactState.Penetrated, Contact.Classify(-0.0301f, 0f, tolerances));
        Assert.Equal(ContactState.Elevated, Contact.Classify(0.0201f, 0f, tolerances));
    }

    [Fact]
    public void MinGapShift_And_WeightedLeastSquares_Match_T9c()
    {
        var frame0 = new[] { -0.01400f, -0.00827f, -0.01483f, -0.01029f };
        var minShift = Contact.MinGapShift(frame0);
        AssertMath.ValueNear(0.01483, minShift, 1e-5, "frame 0 min-gap shift");
        var shifted = frame0.Select(g => g + minShift).ToArray();
        AssertMath.ValueNear(0.00083, shifted[0], 1e-5, "shifted left ankle");
        AssertMath.ValueNear(0.00656, shifted[1], 1e-5, "shifted left toe");
        AssertMath.ValueNear(0.0, shifted[2], 1e-5, "shifted right ankle");
        AssertMath.ValueNear(0.00454, shifted[3], 1e-5, "shifted right toe");
        Assert.True(shifted.Min() >= -1e-6, "no joint below its reference after the min-gap shift");

        var wls = Contact.WeightedLeastSquaresShift(frame0);
        AssertMath.ValueNear(0.01185, wls, 1e-5, "frame 0 WLS shift");
        var wlsShifted = frame0.Select(g => g + wls).ToArray();
        AssertMath.ValueNear(-0.00215, wlsShifted[0], 1e-5, "WLS left ankle");
        AssertMath.ValueNear(0.00358, wlsShifted[1], 1e-5, "WLS left toe");
        AssertMath.ValueNear(-0.00298, wlsShifted[2], 1e-5, "WLS right ankle");
        AssertMath.ValueNear(0.00156, wlsShifted[3], 1e-5, "WLS right toe");

        // Two contacts: a heel at reference and a toe 2 cm high.
        var two = new[] { 0f, 0.020f };
        AssertMath.ValueNear(0.0, Contact.MinGapShift(two), 1e-6, "two-joint min-gap shift");
        AssertMath.ValueNear(-0.010, Contact.WeightedLeastSquaresShift(two), 1e-6, "two-joint WLS shift");

        // Single contact 1.3 cm above its reference.
        AssertMath.ValueNear(-0.013, Contact.MinGapShift(new[] { 0.013f }), 1e-6, "single-contact shift");
        AssertMath.ValueNear(0.0, Contact.MinGapShift(Array.Empty<float>()), 1e-9, "empty contact set");
    }

    [Fact]
    public void Compare_Reports_PerJointErrors_AndBoneLengths()
    {
        var vrm = TestRigs.DefaultSkeleton;
        var rest = vrm.RestPose();
        var identical = ValidationMetrics.Compare(vrm, rest, rest);
        Assert.True(identical.MaxRotationErrorDegrees <= 1e-9, identical.Describe());
        Assert.True(identical.MaxPositionErrorMetres <= 1e-9, identical.Describe());
        Assert.True(identical.MaxBoneLengthDeviation <= 1e-9, identical.Describe());
        Assert.True(identical.Passes());
        Assert.Equal(vrm.Count, identical.RotationErrorDegrees.Count);

        // Rotate the head 10 degrees: the head and its children rotate, positions of the head itself stay put.
        var rotated = vrm.PoseFromNormalizedRotations(new Dictionary<HumanoidJoint, Quaternion>
        {
            [HumanoidJoint.Head] = TestPoses.X(10f),
        });
        var report = ValidationMetrics.Compare(vrm, rest, rotated);
        AssertMath.ValueNear(10.0, report.MaxRotationErrorDegrees, 1e-3, "max rotation error");
        Assert.Contains(report.WorstRotationJoint!.Value, new[] { HumanoidJoint.Head, HumanoidJoint.LeftEye, HumanoidJoint.RightEye });
        AssertMath.ValueNear(0.0, report.PositionErrorMetres[HumanoidJoint.Head], 1e-6, "head position error");
        Assert.True(report.PositionErrorMetres[HumanoidJoint.LeftEye] > 0.001, "an eye child of the head moves");
        Assert.True(report.MaxPositionErrorMetres > 0.0, "children of the head move");
        Assert.True(report.MaxBoneLengthDeviation <= ValidationBars.Default.BoneLengthRatio, $"rotation-only pose keeps bone lengths: deviation {report.MaxBoneLengthDeviation:E3}");
        Assert.False(report.Passes(), "a 10 degree error exceeds the 1 degree bar");
        Assert.True(report.Passes(new ValidationBars { RotationDegrees = 20.0, PositionMetres = 0.05 }), "bar override");
    }

    [Fact]
    public void ContactHeightChanges_AreZero_On_GroundedRestPoses_And_Reported_For_APosedTransfer()
    {
        var soma = SomaAdapter.Skeleton;
        var vrm = TestRigs.DefaultSkeleton;

        // Both rest poses are grounded at Y = 0: the gaps are 0, so the change is 0.
        var restChanges = ValidationMetrics.ContactHeightChanges(soma, soma.RestPose(), vrm, vrm.RestPose());
        Assert.Equal(4, restChanges.Count);
        Assert.All(restChanges.Values, v => Assert.True(Math.Abs(v) <= 1e-6, $"rest contact change {v}"));

        // A posed transfer: the measured change is reported for all four contact joints.
        var retargeted = RetargetCore.Transfer(TestPoses.ModerateSomaPose(), soma, vrm);
        var changes = ValidationMetrics.ContactHeightChanges(soma, TestPoses.ModerateSomaPose(), vrm, retargeted.Pose);
        Assert.Equal(4, changes.Count);
        foreach (var joint in ValidationMetrics.ContactJoints)
        {
            Assert.True(changes.ContainsKey(joint), $"contact change for {joint}");
            Assert.False(double.IsNaN(changes[joint]));
        }
    }

    [Fact]
    public void OwnedClips_ContactEvidenceAndRoundTripBounds_MatchCurrentClips()
    {
        var soma = SomaAdapter.Skeleton;
        var somaRootRest = soma.RestPosition(soma.RootIndex);
        var vrm = TestRigs.DefaultSkeleton;
        var contactJoints = new[]
        {
            HumanoidJoint.LeftFoot,
            HumanoidJoint.LeftToes,
            HumanoidJoint.RightFoot,
            HumanoidJoint.RightToes,
        };
        var mappedJoints = SomaAdapter.Definition.Joints
            .Select(j => j.Semantic)
            .Where(s => s != HumanoidJoint.Neck2 && s != HumanoidJoint.Jaw)
            .ToArray();
        var neck2Index = soma.IndexOf(HumanoidJoint.Neck2);
        var headIndex = soma.IndexOf(HumanoidJoint.Head);
        var jawIndex = soma.IndexOf(HumanoidJoint.Jaw);

        var summary = new StringBuilder();
        foreach (var clipFile in new[] { "source-clip-demo.json", "pose_puppet.json", "moving_chair.json", "parkour.json" })
        {
            var clipPath = Path.Combine(AppContext.BaseDirectory, "demo-clips", clipFile);
            var clip = SourceClip.Load(clipPath);
            var poses = new Pose[clip.FrameCount];
            var positions = new IReadOnlyList<Vector3>[clip.FrameCount];
            for (var f = 0; f < clip.FrameCount; f++)
            {
                poses[f] = clip.Sample(f, soma, somaRootRest);
                positions[f] = poses[f].JointPositions ?? soma.JointPositions(poses[f]);
            }

            if (clipFile == "source-clip-demo.json")
            {
                var g0 = contactJoints
                    .Select(j =>
                    {
                        var idx = soma.IndexOf(j);
                        return Contact.Gap(positions[0][idx].Y, soma.RestPosition(idx).Y);
                    })
                    .ToArray();
                var shift = Contact.MinGapShift(g0);
                Assert.All(g0, g => Assert.True(g + shift >= -1e-6f));
                summary.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "walk_frame0_gaps=({0:F5},{1:F5},{2:F5},{3:F5}) minShift={4:F5} wlsShift={5:F5}",
                    g0[0], g0[1], g0[2], g0[3], shift, Contact.WeightedLeastSquaresShift(g0)));
            }

            var gapMin = float.PositiveInfinity;
            var gapMax = float.NegativeInfinity;
            var speedMax = 0f;
            var plantedCounts = new int[4];
            var maxMappedRot = 0.0;
            var maxNeck2Local = 0.0;
            var frame0Neck2Local = 0.0;
            var maxHeadWorldRot = 0.0;
            var maxHeadPos = 0.0;
            var frame0HeadPos = 0.0;
            var sumHeadPos = 0.0;
            var maxJawRot = 0.0;

            for (var f = 0; f < clip.FrameCount; f++)
            {
                var other = f == 0 ? 1 : f - 1;
                for (var c = 0; c < contactJoints.Length; c++)
                {
                    var idx = soma.IndexOf(contactJoints[c]);
                    var gap = Contact.Gap(positions[f][idx].Y, soma.RestPosition(idx).Y);
                    var speed = Vector3.Distance(positions[f][idx], positions[other][idx]) * clip.Fps;
                    gapMin = MathF.Min(gapMin, gap);
                    gapMax = MathF.Max(gapMax, gap);
                    speedMax = MathF.Max(speedMax, speed);
                    if (Contact.Classify(gap, speed) == ContactState.Planted)
                    {
                        plantedCounts[c]++;
                    }
                }

                var toVrm = RetargetCore.Transfer(poses[f], soma, vrm);
                var back = RetargetCore.Transfer(toVrm.Pose, vrm, soma);
                var report = ValidationMetrics.Compare(soma, poses[f], back.Pose, mappedJoints);
                maxMappedRot = Math.Max(maxMappedRot, report.MaxRotationErrorDegrees);

                var neck2Diff = QuaternionMath.AngleBetweenDegrees(poses[f].LocalRotations[neck2Index], back.Pose.LocalRotations[neck2Index]);
                maxNeck2Local = Math.Max(maxNeck2Local, neck2Diff);
                if (f == 0)
                {
                    frame0Neck2Local = neck2Diff;
                }

                var w0 = soma.WorldRotations(poses[f]);
                var w1 = soma.WorldRotations(back.Pose);
                maxHeadWorldRot = Math.Max(maxHeadWorldRot, QuaternionMath.AngleBetweenDegrees(w0[headIndex], w1[headIndex]));
                maxJawRot = Math.Max(maxJawRot, QuaternionMath.AngleBetweenDegrees(w0[jawIndex], w1[jawIndex]));

                var backPositions = back.Pose.JointPositions ?? soma.JointPositions(back.Pose);
                var headPosErr = Vector3.Distance(positions[f][headIndex], backPositions[headIndex]);
                maxHeadPos = Math.Max(maxHeadPos, headPosErr);
                sumHeadPos += headPosErr;
                if (f == 0)
                {
                    frame0HeadPos = headPosErr;
                }
            }

            Assert.True(plantedCounts.Sum() > 0 && plantedCounts.All(count => count < clip.FrameCount), $"{clipFile} must have both planted and non-planted frames");
            Assert.True(maxMappedRot <= 1e-3, $"{clipFile} mapped rotation error {maxMappedRot}");
            Assert.True(maxHeadWorldRot <= 1e-3, $"{clipFile} head world rotation error {maxHeadWorldRot}");
            if (clipFile == "source-clip-demo.json")
            {
                Assert.True(maxHeadPos <= ValidationBars.Default.PositionMetres, $"walk head position error {maxHeadPos}");
            }

            var meanHeadPos = sumHeadPos / clip.FrameCount;
            summary.AppendLine(string.Format(
                CultureInfo.InvariantCulture,
                "{0} frames={1} hips0={2:F5} gap=[{3:F5},{4:F5}] speedMax={5:F4} planted={6}/{7}/{8}/{9} mappedRot={10:E2} neck2Max={11:F3} neck2F0={12:F3} headRot={13:E2} headPosMaxMm={14:F3} headPosMeanMm={15:F3} headPosF0Mm={16:F3} jawMax={17:F5}",
                clipFile,
                clip.FrameCount,
                positions[0][soma.RootIndex].Y,
                gapMin,
                gapMax,
                speedMax,
                plantedCounts[0],
                plantedCounts[1],
                plantedCounts[2],
                plantedCounts[3],
                maxMappedRot,
                maxNeck2Local,
                frame0Neck2Local,
                maxHeadWorldRot,
                maxHeadPos * 1000.0,
                meanHeadPos * 1000.0,
                frame0HeadPos * 1000.0,
                maxJawRot));
        }

        var outputPath = Environment.GetEnvironmentVariable("VRM_WRITE_OWNED_CLIP_EVIDENCE");
        if (!string.IsNullOrWhiteSpace(outputPath))
        {
            File.WriteAllText(outputPath, summary.ToString());
        }
    }
}
