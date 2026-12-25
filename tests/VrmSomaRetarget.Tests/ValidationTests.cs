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
}
