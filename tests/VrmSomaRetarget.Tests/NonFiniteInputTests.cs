namespace VrmSomaRetarget.Tests;

/// <summary>
/// Non-finite poses and invalid hip heights are refused with error diagnostics or exceptions:
/// validation never reports a non-finite comparison as passing, the exporter writes no non-finite
/// sample, and the retarget core returns a finite pose with an error diagnostic.
/// </summary>
public class NonFiniteInputTests
{
    [Fact]
    public void Compare_Reports_NonFinitePose_As_InfiniteError()
    {
        var vrm = TestRigs.DefaultSkeleton;
        var rest = vrm.RestPose();
        var posed = rest.Clone();
        posed.LocalRotations[vrm.IndexOf(HumanoidJoint.Spine)] = new Quaternion(float.NaN, 0f, 0f, 1f);

        var report = ValidationMetrics.Compare(vrm, rest, posed);

        Assert.False(report.Passes(), "a pose with a NaN rotation must never pass");
        Assert.True(double.IsPositiveInfinity(report.MaxRotationErrorDegrees), report.Describe());
        Assert.True(double.IsPositiveInfinity(report.MaxPositionErrorMetres), report.Describe());
        Assert.True(double.IsPositiveInfinity(report.MaxBoneLengthDeviation), report.Describe());
        Assert.True(double.IsPositiveInfinity(report.RotationErrorDegrees[HumanoidJoint.Spine]), "the non-finite joint is an infinite error");
    }

    [Fact]
    public void Compare_Reports_NonFiniteRootTranslation_As_InfiniteError()
    {
        var vrm = TestRigs.DefaultSkeleton;
        var rest = vrm.RestPose();
        var posed = new Pose((Quaternion[])rest.LocalRotations.Clone(), new Vector3(float.NaN, 0f, 0f));

        var report = ValidationMetrics.Compare(vrm, rest, posed);

        Assert.False(report.Passes(), "a pose with a NaN root must never pass");
        Assert.True(double.IsPositiveInfinity(report.MaxPositionErrorMetres), report.Describe());
        Assert.True(double.IsPositiveInfinity(report.MaxBoneLengthDeviation), report.Describe());
        Assert.True(double.IsPositiveInfinity(ValidationMetrics.MaxBoneLengthDeviation(vrm, posed)), "bone length deviation is infinite");
        Assert.True(report.MaxRotationErrorDegrees <= 1e-9, "rotations are still finite");
    }

    [Fact]
    public void Export_Rejects_NonFiniteRotation()
    {
        var vrm = TestRigs.DefaultSkeleton;
        var pose = TestPoses.ModerateVrmPose(vrm);
        pose.LocalRotations[vrm.IndexOf(HumanoidJoint.Spine)] = new Quaternion(float.NaN, 0f, 0f, 1f);
        Assert.Throws<ArgumentException>(() => VrmaExporter.Export(vrm, pose));
    }

    [Fact]
    public void Export_Rejects_NonFiniteRootTranslation()
    {
        var vrm = TestRigs.DefaultSkeleton;
        var pose = TestPoses.ModerateVrmPose(vrm);
        var bad = new Pose((Quaternion[])pose.LocalRotations.Clone(), new Vector3(float.PositiveInfinity, 0f, 0f));
        Assert.Throws<ArgumentException>(() => VrmaExporter.Export(vrm, bad));
    }

    [Fact]
    public void Export_Rejects_NonFiniteSample_InAClip()
    {
        var vrm = TestRigs.DefaultSkeleton;
        var rest = vrm.RestPose();
        var bad = rest.Clone();
        bad.LocalRotations[vrm.IndexOf(HumanoidJoint.Head)] = new Quaternion(float.NaN, 0f, 0f, 1f);
        Assert.Throws<ArgumentException>(() => VrmaExporter.Export(vrm, new[] { rest, bad }, 30f));
    }

    [Fact]
    public void Transfer_Reports_ErrorDiagnostic_For_NonFinitePose()
    {
        var soma = SomaAdapter.Skeleton;
        var target = TestRigs.SeedSanSkeleton;
        var pose = soma.RestPose();
        pose.LocalRotations[soma.IndexOf(HumanoidJoint.Spine)] = new Quaternion(float.NaN, 0f, 0f, 1f);

        var result = RetargetCore.Transfer(pose, soma, target);

        Assert.Contains(result.Diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Code == DiagnosticCodes.NonFinitePose);
        AssertFinitePose(result.Pose);
        var report = ValidationMetrics.Compare(target, target.RestPose(), result.Pose);
        Assert.True(report.Passes(), report.Describe());
    }

    [Fact]
    public void Transfer_Reports_ErrorDiagnostic_For_NonPositiveHipHeight()
    {
        var flatSource = new Skeleton(new SkeletonDefinition(
            "flat-source", new[] { new JointDefinition(HumanoidJoint.Hips, -1, Vector3.Zero, Quaternion.Identity) }, 0, 1f));
        var sourcePose = new Pose(new[] { Quaternion.Identity }, Vector3.Zero);
        var target = TestRigs.DefaultSkeleton;

        var result = RetargetCore.Transfer(sourcePose, flatSource, target);

        Assert.Contains(result.Diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Code == DiagnosticCodes.NonPositiveHipHeight);
        Assert.True(float.IsFinite(result.RootScale), $"root scale must be finite, was {result.RootScale}");
        AssertFinitePose(result.Pose);
        AssertMath.VectorNear(target.RestPosition(target.RootIndex), result.Pose.RootTranslation, 1e-6f, "invalid hip height returns the target rest root");

        var flatTarget = new Skeleton(new SkeletonDefinition(
            "flat-target", new[] { new JointDefinition(HumanoidJoint.Hips, -1, Vector3.Zero, Quaternion.Identity) }, 0, 1f));
        var toFlat = RetargetCore.Transfer(target.RestPose(), target, flatTarget);
        Assert.Contains(toFlat.Diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Code == DiagnosticCodes.NonPositiveHipHeight);
        AssertFinitePose(toFlat.Pose);
        Assert.True(float.IsFinite(toFlat.RootScale), $"root scale must be finite, was {toFlat.RootScale}");
    }

    private static void AssertFinitePose(Pose pose)
    {
        foreach (var q in pose.LocalRotations)
        {
            Assert.True(
                float.IsFinite(q.X) && float.IsFinite(q.Y) && float.IsFinite(q.Z) && float.IsFinite(q.W),
                "every local rotation component must be finite");
        }

        Assert.True(
            float.IsFinite(pose.RootTranslation.X) && float.IsFinite(pose.RootTranslation.Y) && float.IsFinite(pose.RootTranslation.Z),
            "the root translation must be finite");
        if (pose.JointPositions is { } positions)
        {
            Assert.All(positions, p => Assert.True(
                float.IsFinite(p.X) && float.IsFinite(p.Y) && float.IsFinite(p.Z), "every joint position must be finite"));
        }
    }
}
