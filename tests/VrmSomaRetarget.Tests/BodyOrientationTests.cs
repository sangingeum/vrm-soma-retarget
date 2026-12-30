using System.Numerics;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Clips;
using VrmSomaRetarget.Retarget;
using Xunit;
using Xunit.Abstractions;

namespace VrmSomaRetarget.Tests;

public sealed class BodyOrientationTests
{
    private readonly ITestOutputHelper _output;

    public BodyOrientationTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void DistributeSpineTwist_CollapsedTwist_DistributesByWeightsAndPreservesHipsChestHead()
    {
        // 3-bone spine rig (humanis-default: Spine, Chest, UpperChest)
        var rig3 = LoadFixtureSkeleton("humanis-default");
        var collapsed3 = WithCanonicalLocalTwist(rig3, rig3.RestPose(), HumanoidJoint.Spine, 60f);
        var coordinated3 = BodyOrientationCoordinator.ApplyPose(rig3, collapsed3, BodyOrientationOptions.Default);

        var spineDeg3 = CanonicalTwistYDegrees(rig3, coordinated3, HumanoidJoint.Spine);
        var chestDeg3 = CanonicalTwistYDegrees(rig3, coordinated3, HumanoidJoint.Chest);
        var upperDeg3 = CanonicalTwistYDegrees(rig3, coordinated3, HumanoidJoint.UpperChest);
        _output.WriteLine($"3-bone 60 deg collapsed -> Spine={spineDeg3:F2}, Chest={chestDeg3:F2}, UpperChest={upperDeg3:F2} deg");

        Assert.InRange(spineDeg3, 14.95, 15.05);
        Assert.InRange(chestDeg3, 23.95, 24.05);
        Assert.InRange(upperDeg3, 20.95, 21.05);
        AssertWorldOrientationEqual(rig3, collapsed3, coordinated3, HumanoidJoint.Hips, 1e-4);
        AssertWorldOrientationEqual(rig3, collapsed3, coordinated3, HumanoidJoint.UpperChest, 1e-4);
        AssertWorldOrientationEqual(rig3, collapsed3, coordinated3, HumanoidJoint.Head, 1e-4);

        // Compound bend (25 deg pitch) + 60 deg collapsed twist: UpperChest and Head still stay exact!
        var bentAndTwisted = WithCanonicalLocalRotation(
            rig3,
            rig3.RestPose(),
            HumanoidJoint.Spine,
            Quaternion.Multiply(
                Quaternion.CreateFromAxisAngle(Vector3.UnitX, 25f * MathF.PI / 180f),
                Quaternion.CreateFromAxisAngle(Vector3.UnitY, 60f * MathF.PI / 180f)));
        var bentCoordinated = BodyOrientationCoordinator.ApplyPose(rig3, bentAndTwisted, BodyOrientationOptions.Default);
        AssertWorldOrientationEqual(rig3, bentAndTwisted, bentCoordinated, HumanoidJoint.Hips, 1e-4);
        AssertWorldOrientationEqual(rig3, bentAndTwisted, bentCoordinated, HumanoidJoint.UpperChest, 1e-4);
        AssertWorldOrientationEqual(rig3, bentAndTwisted, bentCoordinated, HumanoidJoint.Head, 1e-4);

        // 2-bone spine rig (Seed-san: Spine, Chest; no UpperChest -> normalized 0.3846 / 0.6154)
        var rig2 = LoadFixtureSkeleton("Seed-san");
        var collapsed2 = WithCanonicalLocalTwist(rig2, rig2.RestPose(), HumanoidJoint.Spine, 60f);
        var coordinated2 = BodyOrientationCoordinator.ApplyPose(rig2, collapsed2, BodyOrientationOptions.Default);

        var spineDeg2 = CanonicalTwistYDegrees(rig2, coordinated2, HumanoidJoint.Spine);
        var chestDeg2 = CanonicalTwistYDegrees(rig2, coordinated2, HumanoidJoint.Chest);
        _output.WriteLine($"2-bone 60 deg collapsed -> Spine={spineDeg2:F2}, Chest={chestDeg2:F2} deg");

        Assert.InRange(spineDeg2, 23.0, 23.15);
        Assert.InRange(chestDeg2, 36.85, 37.0);
        AssertWorldOrientationEqual(rig2, collapsed2, coordinated2, HumanoidJoint.Hips, 1e-4);
        AssertWorldOrientationEqual(rig2, collapsed2, coordinated2, HumanoidJoint.Chest, 1e-4);
        AssertWorldOrientationEqual(rig2, collapsed2, coordinated2, HumanoidJoint.Head, 1e-4);
    }

    [Fact]
    public void DesiredPelvisYaw_OrientsPelvisWhilePreservingUpperBodyFacing_AndRespectsLegOption()
    {
        var rig = LoadFixtureSkeleton("humanis-default");
        var rest = rig.RestPose();

        // Turn pelvis to +35 deg while keeping UpperChest and Head at 0 deg world facing.
        var optsKeepLegs = new BodyOrientationOptions
        {
            DesiredPelvisYawDegrees = 35f,
            PreserveUpperBodyFacing = true,
            PreserveLegWorldOrientation = true,
        };
        var resKeepLegs = BodyOrientationCoordinator.ApplyPose(rig, rest, optsKeepLegs);

        var hipsDelta = WorldDeltaOf(rig, resKeepLegs, HumanoidJoint.Hips);
        var upperDelta = WorldDeltaOf(rig, resKeepLegs, HumanoidJoint.UpperChest);
        var headDelta = WorldDeltaOf(rig, resKeepLegs, HumanoidJoint.Head);

        Assert.InRange(BodyOrientationCoordinator.ExtractYawDegrees(hipsDelta), 34.99, 35.01);
        Assert.InRange(Math.Abs(BodyOrientationCoordinator.ExtractYawDegrees(upperDelta)), 0.0, 1e-3);
        Assert.InRange(Math.Abs(BodyOrientationCoordinator.ExtractYawDegrees(headDelta)), 0.0, 1e-3);
        AssertWorldOrientationEqual(rig, rest, resKeepLegs, HumanoidJoint.UpperChest, 1e-4);
        AssertWorldOrientationEqual(rig, rest, resKeepLegs, HumanoidJoint.Head, 1e-4);
        AssertWorldOrientationEqual(rig, rest, resKeepLegs, HumanoidJoint.LeftUpperLeg, 1e-4);
        AssertWorldOrientationEqual(rig, rest, resKeepLegs, HumanoidJoint.RightUpperLeg, 1e-4);

        // With PreserveLegWorldOrientation = false (default), legs turn +35 deg with pelvis.
        var optsTurnLegs = new BodyOrientationOptions
        {
            DesiredPelvisYawDegrees = 35f,
            PreserveUpperBodyFacing = true,
            PreserveLegWorldOrientation = false,
        };
        var resTurnLegs = BodyOrientationCoordinator.ApplyPose(rig, rest, optsTurnLegs);
        var legDelta = WorldDeltaOf(rig, resTurnLegs, HumanoidJoint.LeftUpperLeg);
        Assert.InRange(BodyOrientationCoordinator.ExtractYawDegrees(legDelta), 34.99, 35.01);
        AssertWorldOrientationEqual(rig, rest, resTurnLegs, HumanoidJoint.UpperChest, 1e-4);
    }

    [Fact]
    public void PelvisFollowAndCaps_BoundTorsoAndHeadYawWhilePreservingChestFacing()
    {
        var rig = LoadFixtureSkeleton("humanis-default");
        // Build pose: Hips at 0 deg, Spine twisted +75 deg (so Chest/UpperChest at +75 deg), Head +70 deg beyond chest.
        var twisted = WithCanonicalLocalTwist(rig, rig.RestPose(), HumanoidJoint.Spine, 75f);
        twisted = WithCanonicalLocalTwist(rig, twisted, HumanoidJoint.Head, 70f);

        var capped = BodyOrientationCoordinator.ApplyPose(
            rig,
            twisted,
            new BodyOrientationOptions
            {
                MaxTorsoTwistDegrees = 45f,
                MaxHeadYawFromChestDegrees = 50f,
                PreserveUpperBodyFacing = true,
            });

        // Pelvis turns +30 deg so pelvis-to-chest drops from 75 -> 45 deg, while chest stays exact +75 deg!
        var hipsYaw = BodyOrientationCoordinator.ExtractYawDegrees(WorldDeltaOf(rig, capped, HumanoidJoint.Hips));
        var upperYaw = BodyOrientationCoordinator.ExtractYawDegrees(WorldDeltaOf(rig, capped, HumanoidJoint.UpperChest));
        var headYaw = BodyOrientationCoordinator.ExtractYawDegrees(WorldDeltaOf(rig, capped, HumanoidJoint.Head));

        Assert.InRange(hipsYaw, 29.95, 30.05);
        Assert.InRange(upperYaw, 74.95, 75.05);
        AssertWorldOrientationEqual(rig, twisted, capped, HumanoidJoint.UpperChest, 1e-4);
        Assert.InRange(headYaw - upperYaw, 49.9, 50.1);

        // Spine twist shares of the remaining 45 deg: 11.25 / 18.0 / 15.75 deg.
        Assert.InRange(CanonicalTwistYDegrees(rig, capped, HumanoidJoint.Spine), 11.2, 11.3);
        Assert.InRange(CanonicalTwistYDegrees(rig, capped, HumanoidJoint.Chest), 17.95, 18.05);
        Assert.InRange(CanonicalTwistYDegrees(rig, capped, HumanoidJoint.UpperChest), 15.7, 15.8);

        // PelvisFollowUpperBodyWeight = 0.5 turns pelvis halfway (+37.5 deg) while keeping chest at +75 deg.
        var followed = BodyOrientationCoordinator.ApplyPose(
            rig,
            twisted,
            new BodyOrientationOptions { PelvisFollowUpperBodyWeight = 0.5f });
        Assert.InRange(BodyOrientationCoordinator.ExtractYawDegrees(WorldDeltaOf(rig, followed, HumanoidJoint.Hips)), 37.45, 37.55);
        AssertWorldOrientationEqual(rig, twisted, followed, HumanoidJoint.UpperChest, 1e-4);
    }

    [Fact]
    public void TransferClip_RealClipPosePuppet_ReducesPeakSpineTwist_AndDisabledIsBitIdentical()
    {
        var puppetPath = Path.Combine(AppContext.BaseDirectory, "demo-clips", "pose_puppet.json");
        var clip = SourceClip.Load(puppetPath).ToSomaClip();
        var rig = LoadFixtureSkeleton("humanis-default");

        var baseline = TransferClip.Transfer(clip, rig);
        var disabledNull = TransferClip.Transfer(clip, rig, null, null, null, null, null, null);
        var disabledFlag = TransferClip.Transfer(clip, rig, null, null, null, null, null, new BodyOrientationOptions { Enable = false });

        Assert.False(disabledNull.BodyOrientationApplied);
        Assert.False(disabledFlag.BodyOrientationApplied);
        AssertPosesBitIdentical(baseline.Poses, disabledNull.Poses);
        AssertPosesBitIdentical(baseline.Poses, disabledFlag.Poses);

        var coordinatedA = TransferClip.Transfer(clip, rig, null, null, null, null, null, BodyOrientationOptions.Default);
        var coordinatedB = TransferClip.Transfer(clip, rig, null, null, null, null, null, BodyOrientationOptions.Default);
        Assert.True(coordinatedA.BodyOrientationApplied);
        AssertPosesBitIdentical(coordinatedA.Poses, coordinatedB.Poses);

        // Measure peak single-spine-joint axial twist before vs after, and confirm 0 deg chest/head drift!
        var maxTwistBefore = MaxSingleSpineTwistDegrees(rig, baseline.Poses);
        var maxTwistAfter = MaxSingleSpineTwistDegrees(rig, coordinatedA.Poses);
        var maxUpperDrift = 0.0;
        var maxHeadDrift = 0.0;
        var maxHipsDrift = 0.0;
        for (var f = 0; f < clip.FrameCount; f++)
        {
            maxHipsDrift = Math.Max(maxHipsDrift, WorldAngleDiff(rig, baseline.Poses[f], coordinatedA.Poses[f], HumanoidJoint.Hips));
            maxUpperDrift = Math.Max(maxUpperDrift, WorldAngleDiff(rig, baseline.Poses[f], coordinatedA.Poses[f], HumanoidJoint.UpperChest));
            maxHeadDrift = Math.Max(maxHeadDrift, WorldAngleDiff(rig, baseline.Poses[f], coordinatedA.Poses[f], HumanoidJoint.Head));
        }

        _output.WriteLine(
            $"pose_puppet (humanis-default) peak single-spine-joint twist: {maxTwistBefore:F2} deg -> {maxTwistAfter:F2} deg; max world drift Hips={maxHipsDrift:E2}, UpperChest={maxUpperDrift:E2}, Head={maxHeadDrift:E2} deg");

        Assert.True(maxTwistAfter <= maxTwistBefore);
        Assert.True(maxHipsDrift < 1e-4);
        Assert.True(maxUpperDrift < 1e-4);
        Assert.True(maxHeadDrift < 1e-4);

        // Profile + RuntimeClipPlayer wiring check.
        var profile = new CharacterRetargetProfile(
            "humanis-default",
            rig,
            new CharacterRetargetConfig { BodyOrientation = BodyOrientationOptions.Default });
        var player = profile.CreatePlayer(clip);
        Assert.True(player.BodyOrientationApplied);
    }

    [Fact]
    public void ApplyBuffer_LivePath_MatchesApplyPoseWithZeroAllocations()
    {
        var rig = LoadFixtureSkeleton("humanis-default");
        var twisted = WithCanonicalLocalTwist(rig, rig.RestPose(), HumanoidJoint.Spine, 60f);
        var opts = new BodyOrientationOptions
        {
            MaxTorsoTwistDegrees = 40f,
            MaxHeadYawFromChestDegrees = 45f,
            PreserveUpperBodyFacing = true,
            PreserveLegWorldOrientation = true,
        };

        var expected = BodyOrientationCoordinator.ApplyPose(rig, twisted, opts);
        var buf = new RuntimePoseBuffer(rig);
        buf.WriteFrom(twisted, 0f);
        var changed = BodyOrientationCoordinator.ApplyBuffer(buf, opts);
        Assert.True(changed);
        for (var i = 0; i < rig.Count; i++)
        {
            Assert.True(QuaternionMath.AngleBetweenDegrees(expected.LocalRotations[i], buf.GetLocalRotation(i)) < 1e-4);
        }

        // Warmup JIT past Tier-1 threshold, then verify 0 bytes allocated across 1,000 live buffer updates.
        for (var k = 0; k < 64; k++)
        {
            buf.WriteFrom(twisted, k * 0.033f);
            BodyOrientationCoordinator.ApplyBuffer(buf, opts);
        }

        // The tiered JIT can still promote a method from a background thread inside the first
        // measurement window on a slow/loaded runner (a one-off allocation of a few KB). Retry
        // the window a bounded number of times so a healthy buffered path is still held to zero:
        // the steady state allocates nothing.
        var allocated = long.MaxValue;
        for (var attempt = 0; attempt < 3 && allocated != 0; attempt++)
        {
            var beforeBytes = GC.GetAllocatedBytesForCurrentThread();
            for (var k = 0; k < 1000; k++)
            {
                buf.WriteFrom(twisted, k * 0.033f);
                BodyOrientationCoordinator.ApplyBuffer(buf, opts);
            }

            allocated = GC.GetAllocatedBytesForCurrentThread() - beforeBytes;
        }

        Assert.Equal(0L, allocated);
    }

    private static Skeleton LoadFixtureSkeleton(string name)
    {
        var file = TestRigs.AllFixtureFiles.First(f => Path.GetFileNameWithoutExtension(f) == name);
        return TestRigs.SkeletonFor(file);
    }

    private static Pose WithCanonicalLocalTwist(Skeleton rig, Pose basePose, HumanoidJoint joint, float degrees)
        => WithCanonicalLocalRotation(rig, basePose, joint, Quaternion.CreateFromAxisAngle(Vector3.UnitY, degrees * MathF.PI / 180f));

    private static Pose WithCanonicalLocalRotation(Skeleton rig, Pose basePose, HumanoidJoint joint, Quaternion canonicalN)
    {
        var idx = rig.IndexOf(joint);
        var parentIdx = rig.ParentOf(idx);
        var oParent = parentIdx >= 0 ? rig.RestWorldRotation(parentIdx) : Quaternion.Identity;
        var oJoint = rig.RestWorldRotation(idx);
        var localRot = QuaternionMath.Normalize(
            QuaternionMath.Multiply(
                QuaternionMath.Multiply(QuaternionMath.Conjugate(oParent), canonicalN),
                oJoint));
        var rots = (Quaternion[])basePose.LocalRotations.Clone();
        rots[idx] = localRot;
        var pose = new Pose(rots, basePose.RootTranslation);
        return new Pose(rots, basePose.RootTranslation, rig.JointPositions(pose));
    }

    private static double CanonicalTwistYDegrees(Skeleton rig, Pose pose, HumanoidJoint joint)
    {
        var idx = rig.IndexOf(joint);
        var parentIdx = rig.ParentOf(idx);
        var oParent = parentIdx >= 0 ? rig.RestWorldRotation(parentIdx) : Quaternion.Identity;
        var oJoint = rig.RestWorldRotation(idx);
        var n = QuaternionMath.Normalize(
            QuaternionMath.Multiply(
                QuaternionMath.Multiply(oParent, pose.LocalRotations[idx]),
                QuaternionMath.Conjugate(oJoint)));
        if (n.W < 0f)
        {
            n = Quaternion.Negate(n);
        }

        return 2.0 * Math.Atan2(n.Y, n.W) * (180.0 / Math.PI);
    }

    private static Quaternion WorldDeltaOf(Skeleton rig, Pose pose, HumanoidJoint joint)
    {
        var idx = rig.IndexOf(joint);
        var world = rig.WorldRotations(pose)[idx];
        return QuaternionMath.Normalize(QuaternionMath.Multiply(world, QuaternionMath.Conjugate(rig.RestWorldRotation(idx))));
    }

    private static double WorldAngleDiff(Skeleton rig, Pose a, Pose b, HumanoidJoint joint)
    {
        var idx = rig.IndexOf(joint);
        return QuaternionMath.AngleBetweenDegrees(rig.WorldRotations(a)[idx], rig.WorldRotations(b)[idx]);
    }

    private static void AssertWorldOrientationEqual(Skeleton rig, Pose a, Pose b, HumanoidJoint joint, double tolDeg)
    {
        var diff = WorldAngleDiff(rig, a, b, joint);
        Assert.True(diff < tolDeg, $"{joint} world orientation differed by {diff:E3} deg (tol {tolDeg:E3}).");
    }

    private static double MaxSingleSpineTwistDegrees(Skeleton rig, IReadOnlyList<Pose> poses)
    {
        var spineJoints = new[] { HumanoidJoint.Spine, HumanoidJoint.Chest, HumanoidJoint.UpperChest };
        var maxDeg = 0.0;
        for (var f = 0; f < poses.Count; f++)
        {
            foreach (var j in spineJoints)
            {
                if (rig.IndexOf(j) < 0)
                {
                    continue;
                }

                var deg = Math.Abs(CanonicalTwistYDegrees(rig, poses[f], j));
                if (deg > maxDeg)
                {
                    maxDeg = deg;
                }
            }
        }

        return maxDeg;
    }

    private static void AssertPosesBitIdentical(IReadOnlyList<Pose> expected, IReadOnlyList<Pose> actual)
    {
        Assert.Equal(expected.Count, actual.Count);
        for (var f = 0; f < expected.Count; f++)
        {
            Assert.Equal(expected[f].RootTranslation, actual[f].RootTranslation);
            for (var j = 0; j < expected[f].LocalRotations.Length; j++)
            {
                Assert.Equal(expected[f].LocalRotations[j], actual[f].LocalRotations[j]);
            }
        }
    }
}
