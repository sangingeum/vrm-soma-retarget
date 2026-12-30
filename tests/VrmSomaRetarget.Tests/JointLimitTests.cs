using System.Numerics;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Clips;
using VrmSomaRetarget.Retarget;
using VrmSomaRetarget.Soma;

namespace VrmSomaRetarget.Tests;

public sealed class JointLimitTests
{
    public static IEnumerable<object[]> AllFixtures()
        => TestRigs.AllFixtureFiles.Select(f => new object[] { f });

    private static Pose ApplyCanonicalRelativeRotation(Skeleton skeleton, Pose basePose, HumanoidJoint joint, Quaternion qRel)
    {
        var idx = skeleton.IndexOf(joint);
        Assert.True(idx >= 0, $"Joint {joint} missing on skeleton {skeleton.Definition.Name}");

        var parentIdx = skeleton.ParentOf(idx);
        var restParent = parentIdx >= 0 ? skeleton.RestWorldRotation(parentIdx) : Quaternion.Identity;
        var restJoint = skeleton.RestWorldRotation(idx);

        var local = basePose.LocalRotations.ToArray();
        local[idx] = QuaternionMath.Multiply(
            QuaternionMath.Multiply(QuaternionMath.Conjugate(restParent), qRel),
            restJoint);
        return new Pose(local, basePose.RootTranslation);
    }

    private static Quaternion ReadCanonicalRelativeRotation(Skeleton skeleton, Pose pose, HumanoidJoint joint)
    {
        var idx = skeleton.IndexOf(joint);
        var parentIdx = skeleton.ParentOf(idx);
        var restParent = parentIdx >= 0 ? skeleton.RestWorldRotation(parentIdx) : Quaternion.Identity;
        var restJoint = skeleton.RestWorldRotation(idx);

        return QuaternionMath.Multiply(
            QuaternionMath.Multiply(restParent, pose.LocalRotations[idx]),
            QuaternionMath.Conjugate(restJoint));
    }

    [Theory]
    [MemberData(nameof(AllFixtures))]
    public void ClampPose_HyperextendedAndOverflexedKnee_ClampedAcrossAllSevenFixtures(string fixtureFile)
    {
        var skeleton = TestRigs.SkeletonFor(fixtureFile);
        var rest = skeleton.RestPose();

        // 1. Hyperextended left knee (-30 deg around +X) -> clamped to 0 deg (straight).
        var hyperPose = ApplyCanonicalRelativeRotation(
            skeleton,
            rest,
            HumanoidJoint.LeftLowerLeg,
            QuaternionMath.FromAxisAngleDegrees(Vector3.UnitX, -30f));

        var diags = new List<Diagnostic>();
        var clampedHyper = JointLimitSolver.ClampPose(skeleton, hyperPose, JointLimitOptions.Default, diags);

        var hyperRel = ReadCanonicalRelativeRotation(skeleton, clampedHyper, HumanoidJoint.LeftLowerLeg);
        Assert.True(QuaternionMath.AngleBetweenDegrees(hyperRel, Quaternion.Identity) < 1e-3, $"{fixtureFile}: expected 0 deg after hyperextension clamp");

        var diag = Assert.Single(diags);
        Assert.Equal(DiagnosticCodes.JointLimitClamped, diag.Code);
        Assert.Equal(DiagnosticSeverity.Warning, diag.Severity);
        Assert.Equal(HumanoidJoint.LeftLowerLeg, diag.Joint);
        Assert.Contains("30.0 deg", diag.Message);

        // Idempotency: re-clamping returns the same pose instance with 0 diagnostics.
        diags.Clear();
        var reClamped = JointLimitSolver.ClampPose(skeleton, clampedHyper, JointLimitOptions.Default, diags);
        Assert.Same(clampedHyper, reClamped);
        Assert.Empty(diags);

        // 2. Over-flexed right knee (+175 deg around +X) -> clamped to +150 deg (excess 25 deg).
        var overFlexPose = ApplyCanonicalRelativeRotation(
            skeleton,
            rest,
            HumanoidJoint.RightLowerLeg,
            QuaternionMath.FromAxisAngleDegrees(Vector3.UnitX, 175f));

        var clampedOver = JointLimitSolver.ClampPose(skeleton, overFlexPose, JointLimitOptions.Default, diags);
        var expected150 = QuaternionMath.FromAxisAngleDegrees(Vector3.UnitX, 150f);
        var overRel = ReadCanonicalRelativeRotation(skeleton, clampedOver, HumanoidJoint.RightLowerLeg);
        Assert.True(QuaternionMath.AngleBetweenDegrees(overRel, expected150) < 1e-3, $"{fixtureFile}: expected 150 deg after over-flex clamp");

        var overDiag = Assert.Single(diags);
        Assert.Equal(DiagnosticCodes.JointLimitClamped, overDiag.Code);
        Assert.Equal(HumanoidJoint.RightLowerLeg, overDiag.Joint);
        Assert.Contains("25.0 deg", overDiag.Message);
    }

    [Fact]
    public void ClampPose_ElbowFlexionAndPronation_LegalUnchangedAndIllegalClamped()
    {
        var skeleton = TestRigs.SkeletonFor(TestRigs.AllFixtureFiles[0]);
        var rest = skeleton.RestPose();

        // Legal left elbow: 90 deg flexion (-Y) + 70 deg pronation twist (+X).
        var legalElbow = QuaternionMath.Multiply(
            QuaternionMath.FromAxisAngleDegrees(-Vector3.UnitY, 90f),
            QuaternionMath.FromAxisAngleDegrees(Vector3.UnitX, 70f));
        var legalPose = ApplyCanonicalRelativeRotation(skeleton, rest, HumanoidJoint.LeftLowerArm, legalElbow);

        var diags = new List<Diagnostic>();
        var clampedLegal = JointLimitSolver.ClampPose(skeleton, legalPose, JointLimitOptions.Default, diags);
        Assert.Same(legalPose, clampedLegal);
        Assert.Empty(diags);

        // Hyperextended left elbow (-35 deg around -Y == +35 deg around +Y) -> clamped to 0 deg.
        var hyperElbowPose = ApplyCanonicalRelativeRotation(
            skeleton,
            rest,
            HumanoidJoint.LeftLowerArm,
            QuaternionMath.FromAxisAngleDegrees(-Vector3.UnitY, -35f));

        var clampedHyper = JointLimitSolver.ClampPose(skeleton, hyperElbowPose, JointLimitOptions.Default, diags);
        var hyperRel = ReadCanonicalRelativeRotation(skeleton, clampedHyper, HumanoidJoint.LeftLowerArm);
        Assert.True(QuaternionMath.AngleBetweenDegrees(hyperRel, Quaternion.Identity) < 1e-3);
        var hyperDiag = Assert.Single(diags);
        Assert.Equal(DiagnosticCodes.JointLimitClamped, hyperDiag.Code);
        Assert.Equal(HumanoidJoint.LeftLowerArm, hyperDiag.Joint);
        Assert.Contains("35.0 deg", hyperDiag.Message);

        // Over-flexed right elbow (+170 deg around +Y) -> clamped to 150 deg (excess 20 deg).
        diags.Clear();
        var overRightPose = ApplyCanonicalRelativeRotation(
            skeleton,
            rest,
            HumanoidJoint.RightLowerArm,
            QuaternionMath.FromAxisAngleDegrees(Vector3.UnitY, 170f));
        var clampedRight = JointLimitSolver.ClampPose(skeleton, overRightPose, JointLimitOptions.Default, diags);
        var rightRel = ReadCanonicalRelativeRotation(skeleton, clampedRight, HumanoidJoint.RightLowerArm);
        Assert.True(QuaternionMath.AngleBetweenDegrees(rightRel, QuaternionMath.FromAxisAngleDegrees(Vector3.UnitY, 150f)) < 1e-3);
        Assert.Contains("20.0 deg", Assert.Single(diags).Message);
    }

    [Fact]
    public void ClampPose_ShoulderAndSpineConeTwistLimits_Respected()
    {
        var skeleton = TestRigs.SkeletonFor(TestRigs.AllFixtureFiles[0]);
        var rest = skeleton.RestPose();

        // Shoulder swing 160 deg around +Y (max 135 deg -> excess 25 deg).
        var overSwing = ApplyCanonicalRelativeRotation(
            skeleton,
            rest,
            HumanoidJoint.LeftUpperArm,
            QuaternionMath.FromAxisAngleDegrees(Vector3.UnitY, 160f));

        var diags = new List<Diagnostic>();
        var clampedSwing = JointLimitSolver.ClampPose(skeleton, overSwing, JointLimitOptions.Default, diags);
        var swingRel = ReadCanonicalRelativeRotation(skeleton, clampedSwing, HumanoidJoint.LeftUpperArm);
        Assert.True(QuaternionMath.AngleBetweenDegrees(swingRel, QuaternionMath.FromAxisAngleDegrees(Vector3.UnitY, 135f)) < 1e-3);
        var swingDiag = Assert.Single(diags);
        Assert.Equal(HumanoidJoint.LeftUpperArm, swingDiag.Joint);
        Assert.Contains("25.0 deg", swingDiag.Message);

        // Shoulder axial twist 125 deg around +X (max 95 deg -> excess 30 deg).
        diags.Clear();
        var overTwist = ApplyCanonicalRelativeRotation(
            skeleton,
            rest,
            HumanoidJoint.LeftUpperArm,
            QuaternionMath.FromAxisAngleDegrees(Vector3.UnitX, 125f));
        var clampedTwist = JointLimitSolver.ClampPose(skeleton, overTwist, JointLimitOptions.Default, diags);
        var twistRel = ReadCanonicalRelativeRotation(skeleton, clampedTwist, HumanoidJoint.LeftUpperArm);
        Assert.True(QuaternionMath.AngleBetweenDegrees(twistRel, QuaternionMath.FromAxisAngleDegrees(Vector3.UnitX, 95f)) < 1e-3);
        Assert.Contains("30.0 deg", Assert.Single(diags).Message);

        // Spine bent 70 deg forward around +X (max 45 deg -> excess 25 deg).
        diags.Clear();
        var overSpine = ApplyCanonicalRelativeRotation(
            skeleton,
            rest,
            HumanoidJoint.Spine,
            QuaternionMath.FromAxisAngleDegrees(Vector3.UnitX, 70f));
        var clampedSpine = JointLimitSolver.ClampPose(skeleton, overSpine, JointLimitOptions.Default, diags);
        var spineRel = ReadCanonicalRelativeRotation(skeleton, clampedSpine, HumanoidJoint.Spine);
        Assert.True(QuaternionMath.AngleBetweenDegrees(spineRel, QuaternionMath.FromAxisAngleDegrees(Vector3.UnitX, 45f)) < 1e-3);
        Assert.Contains("25.0 deg", Assert.Single(diags).Message);
    }

    [Fact]
    public void TransferClip_DisabledBitIdentical_AndEnabledClampsDeterministically()
    {
        var skeleton = TestRigs.SkeletonFor(TestRigs.AllFixtureFiles[0]);
        var walkPath = Path.Combine(AppContext.BaseDirectory, "demo-clips", "source-clip-demo.json");
        var walkClip = SourceClip.Load(walkPath).ToSomaClip();

        // Disabled path is bit-identical to default transfer.
        var baseline = TransferClip.Transfer(walkClip, skeleton);
        var withNull = TransferClip.Transfer(walkClip, skeleton, null, null, null);
        var withDisabled = TransferClip.Transfer(walkClip, skeleton, null, null, new JointLimitOptions { Enable = false });

        Assert.False(baseline.JointLimitsApplied);
        Assert.False(withNull.JointLimitsApplied);
        Assert.False(withDisabled.JointLimitsApplied);

        for (var f = 0; f < baseline.FrameCount; f++)
        {
            Assert.Equal(baseline.Poses[f].LocalRotations, withNull.Poses[f].LocalRotations);
            Assert.Equal(baseline.Poses[f].LocalRotations, withDisabled.Poses[f].LocalRotations);
        }

        // Clip containing an anatomically impossible -40 deg hyperextended left knee.
        var soma = SomaAdapter.Skeleton;
        var restRoot = soma.RestPosition(soma.RootIndex);
        var badFrame = SomaAdapter.Encode(
            soma.PoseFromNormalizedRotations(
                new Dictionary<HumanoidJoint, Quaternion>
                {
                    [HumanoidJoint.LeftLowerLeg] = QuaternionMath.FromAxisAngleDegrees(Vector3.UnitX, -40f),
                },
                restRoot));
        var badClip = new SomaClip("hyperextended-knee", 30f, new[] { badFrame, badFrame });

        var run1 = TransferClip.Transfer(badClip, skeleton, null, null, JointLimitOptions.Default);
        var run2 = TransferClip.Transfer(badClip, skeleton, null, null, JointLimitOptions.Default);

        Assert.True(run1.JointLimitsApplied);
        var clipDiag = Assert.Single(run1.Diagnostics, d => d.Code == DiagnosticCodes.JointLimitClamped);
        Assert.Equal(DiagnosticSeverity.Warning, clipDiag.Severity);
        Assert.Equal(HumanoidJoint.LeftLowerLeg, clipDiag.Joint);
        Assert.Equal(0, clipDiag.FirstFrame);
        Assert.Equal(2, clipDiag.OccurrenceCount);

        var clampedKneeRel = ReadCanonicalRelativeRotation(skeleton, run1.Poses[0], HumanoidJoint.LeftLowerLeg);
        Assert.True(QuaternionMath.AngleBetweenDegrees(clampedKneeRel, Quaternion.Identity) < 1e-2);

        // Determinism.
        for (var f = 0; f < run1.FrameCount; f++)
        {
            Assert.Equal(run1.Poses[f].LocalRotations, run2.Poses[f].LocalRotations);
            Assert.Equal(run1.Poses[f].RootTranslation, run2.Poses[f].RootTranslation);
        }
    }

    [Fact]
    public void ClampBuffer_RuntimePath_LegalAllocatesZeroBytes_IllegalClampsAndReports()
    {
        var skeleton = TestRigs.SkeletonFor(TestRigs.AllFixtureFiles[0]);
        var buffer = new RuntimePoseBuffer(skeleton);
        var collector = new RuntimeDiagnosticsCollector(DiagnosticSeverity.Warning);

        // Warm up JIT on legal rest pose.
        buffer.ResetToRest();
        Assert.False(JointLimitSolver.ClampBuffer(buffer, JointLimitOptions.Default, collector));
        Assert.Empty(collector.Diagnostics);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 60; i++)
        {
            JointLimitSolver.ClampBuffer(buffer, JointLimitOptions.Default, collector);
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, allocated);
        Assert.Empty(collector.Diagnostics);

        // Over-rotated elbow written into buffer gets clamped and reported to collector.
        var badElbow = ApplyCanonicalRelativeRotation(
            skeleton,
            skeleton.RestPose(),
            HumanoidJoint.LeftLowerArm,
            QuaternionMath.FromAxisAngleDegrees(-Vector3.UnitY, 175f));
        buffer.WriteFrom(badElbow, 0f);

        Assert.True(JointLimitSolver.ClampBuffer(buffer, JointLimitOptions.Default, collector));
        var diag = Assert.Single(collector.Diagnostics);
        Assert.Equal(DiagnosticCodes.JointLimitClamped, diag.Code);
        Assert.Equal(DiagnosticSeverity.Warning, diag.Severity);
        Assert.Equal(HumanoidJoint.LeftLowerArm, diag.Joint);
    }

    [Fact]
    public void DefaultLimitsTable_CoversCoreHumanoidJointsAndSupportsCustomOverrides()
    {
        Assert.Equal(21, JointLimitSolver.DefaultLimits.Count);
        Assert.Contains(HumanoidJoint.LeftLowerLeg, JointLimitSolver.DefaultLimits.Keys);
        Assert.Contains(HumanoidJoint.RightLowerLeg, JointLimitSolver.DefaultLimits.Keys);
        Assert.Contains(HumanoidJoint.LeftLowerArm, JointLimitSolver.DefaultLimits.Keys);
        Assert.Contains(HumanoidJoint.RightLowerArm, JointLimitSolver.DefaultLimits.Keys);
        Assert.Contains(HumanoidJoint.LeftUpperArm, JointLimitSolver.DefaultLimits.Keys);
        Assert.Contains(HumanoidJoint.LeftUpperLeg, JointLimitSolver.DefaultLimits.Keys);
        Assert.Contains(HumanoidJoint.Spine, JointLimitSolver.DefaultLimits.Keys);
        Assert.Contains(HumanoidJoint.Neck, JointLimitSolver.DefaultLimits.Keys);
        Assert.Contains(HumanoidJoint.Head, JointLimitSolver.DefaultLimits.Keys);

        // Custom override tightening Spine max swing to 20 deg.
        var skeleton = TestRigs.SkeletonFor(TestRigs.AllFixtureFiles[0]);
        var pose35 = ApplyCanonicalRelativeRotation(
            skeleton,
            skeleton.RestPose(),
            HumanoidJoint.Spine,
            QuaternionMath.FromAxisAngleDegrees(Vector3.UnitX, 35f));

        var custom = new JointLimitOptions
        {
            UseDefaultTable = false,
            Overrides = new Dictionary<HumanoidJoint, JointLimit>
            {
                [HumanoidJoint.Spine] = JointLimit.Cone(Vector3.UnitY, maxSwingDegrees: 20f, minTwistDegrees: -20f, maxTwistDegrees: 20f),
            },
        };

        var diags = new List<Diagnostic>();
        var clamped = JointLimitSolver.ClampPose(skeleton, pose35, custom, diags);
        var rel = ReadCanonicalRelativeRotation(skeleton, clamped, HumanoidJoint.Spine);
        Assert.True(QuaternionMath.AngleBetweenDegrees(rel, QuaternionMath.FromAxisAngleDegrees(Vector3.UnitX, 20f)) < 1e-3);
        Assert.Contains("15.0 deg", Assert.Single(diags).Message);
    }
}
