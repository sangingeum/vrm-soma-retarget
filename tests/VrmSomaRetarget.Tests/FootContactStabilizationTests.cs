using System.Numerics;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Clips;
using VrmSomaRetarget.Retarget;
using VrmSomaRetarget.Soma;
using VrmSomaRetarget.Validation;
using Xunit;
using Xunit.Abstractions;

namespace VrmSomaRetarget.Tests;

public sealed class FootContactStabilizationTests
{
    private static readonly string[] DemoFixtures =
    {
        "humanis-default",
        "Seed-san",
        "Sakurada_Fumiriya",
    };

    private static readonly (HumanoidJoint A, HumanoidJoint B)[] LegSegments =
    {
        (HumanoidJoint.LeftUpperLeg, HumanoidJoint.LeftLowerLeg),
        (HumanoidJoint.LeftLowerLeg, HumanoidJoint.LeftFoot),
        (HumanoidJoint.RightUpperLeg, HumanoidJoint.RightLowerLeg),
        (HumanoidJoint.RightLowerLeg, HumanoidJoint.RightFoot),
    };

    private readonly ITestOutputHelper _output;

    public FootContactStabilizationTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void WalkDemo_StabilizedPreset_ClearsAllFourBarsAndCutsAddedJump()
    {
        var clipPath = Path.Combine(AppContext.BaseDirectory, "demo-clips", "source-clip-demo.json");
        var clip = SourceClip.Load(clipPath).ToSomaClip();
        var source = SomaAdapter.GetSkeleton(clip.RestReference);
        var sourcePoses = DecodeAll(clip);

        foreach (var fixture in DemoFixtures)
        {
            var target = LoadDemoSkeleton(fixture);
            var off = TransferClip.Transfer(clip, target);
            var def = TransferClip.Transfer(clip, target, ContactIkOptions.Default);
            var stabA = TransferClip.Transfer(clip, target, ContactIkOptions.Stabilized);
            var stabB = TransferClip.Transfer(clip, target, ContactIkOptions.Stabilized);

            // Determinism: identical bit-for-bit across repeated runs.
            AssertPosesBitIdentical(stabA.Poses, stabB.Poses);

            var before = Measure(clip, source, sourcePoses, target, off.Poses, def.Poses);
            var after = Measure(clip, source, sourcePoses, target, off.Poses, stabA.Poses);
            _output.WriteLine(
                $"soma_walk_demo/{fixture}: drift {before.DriftMm:F2}->{after.DriftMm:F2}mm, height {before.HeightMm:F2}->{after.HeightMm:F2}mm, seg {before.SegDeg:F2}->{after.SegDeg:F2}deg, jump {before.AddedJumpDeg:F2}->{after.AddedJumpDeg:F2}deg");

            Assert.True(after.DriftMm <= 5.0);
            Assert.True(after.HeightMm <= 5.0);
            Assert.True(after.SegDeg <= 10.0);
            Assert.True(after.AddedJumpDeg <= 5.0);
            Assert.True(after.AddedJumpDeg <= before.AddedJumpDeg, $"Expected Stabilized jump <= Default jump on {fixture}.");
        }
    }

    [Fact]
    public void StandUpAndSitOnFloor_StabilizedPreset_FlipsStandUpFromFailToAllFourBarsPass()
    {
        var standUpPath = Path.Combine(AppContext.BaseDirectory, "scenario-clips", "stand_up.json");
        var sitPath = Path.Combine(AppContext.BaseDirectory, "scenario-clips", "sit_on_floor.json");

        var standUp = SourceClip.Load(standUpPath).ToSomaClip();
        var standSource = SomaAdapter.GetSkeleton(standUp.RestReference);
        var standSourcePoses = DecodeAll(standUp);

        foreach (var fixture in DemoFixtures)
        {
            var target = LoadDemoSkeleton(fixture);
            var off = TransferClip.Transfer(standUp, target);
            var def = TransferClip.Transfer(standUp, target, ContactIkOptions.Default);
            var stab = TransferClip.Transfer(standUp, target, ContactIkOptions.Stabilized);

            var before = Measure(standUp, standSource, standSourcePoses, target, off.Poses, def.Poses);
            var after = Measure(standUp, standSource, standSourcePoses, target, off.Poses, stab.Poses);
            _output.WriteLine(
                $"stand_up/{fixture}: drift {before.DriftMm:F2}->{after.DriftMm:F2}mm, height {before.HeightMm:F2}->{after.HeightMm:F2}mm, seg {before.SegDeg:F2}->{after.SegDeg:F2}deg, jump {before.AddedJumpDeg:F2}->{after.AddedJumpDeg:F2}deg");

            // Default fails the 5 mm drift bar on every character; Stabilized clears all four bars.
            Assert.True(before.DriftMm > 5.0, $"Expected baseline stand_up/{fixture} drift > 5mm.");
            Assert.True(after.DriftMm <= 5.0, $"stand_up/{fixture} Stabilized drift={after.DriftMm:F2}mm > 5mm.");
            Assert.True(after.HeightMm <= 5.0, $"stand_up/{fixture} Stabilized height={after.HeightMm:F2}mm > 5mm.");
            Assert.True(after.SegDeg <= 10.0, $"stand_up/{fixture} Stabilized seg={after.SegDeg:F2}deg > 10deg.");
            Assert.True(after.AddedJumpDeg <= 5.0, $"stand_up/{fixture} Stabilized jump={after.AddedJumpDeg:F2}deg > 5deg.");
        }

        // sit_on_floor remains 3/3 pass with 0.00 mm drift and lower height error / jump.
        var sit = SourceClip.Load(sitPath).ToSomaClip();
        var sitSource = SomaAdapter.GetSkeleton(sit.RestReference);
        var sitSourcePoses = DecodeAll(sit);
        foreach (var fixture in DemoFixtures)
        {
            var target = LoadDemoSkeleton(fixture);
            var off = TransferClip.Transfer(sit, target);
            var stab = TransferClip.Transfer(sit, target, ContactIkOptions.Stabilized);
            var after = Measure(sit, sitSource, sitSourcePoses, target, off.Poses, stab.Poses);
            Assert.True(after.DriftMm <= 0.1, $"sit_on_floor/{fixture} drift={after.DriftMm:F2}mm.");
            Assert.True(after.HeightMm <= 0.5);
            Assert.True(after.SegDeg <= 10.0);
            Assert.True(after.AddedJumpDeg <= 5.0);
        }
    }

    [Fact]
    public void ParkourRunningAndLanding_StabilizedAndChatterFilter_SubstantiallyReduceDriftHeightAndJump()
    {
        var parkourPath = Path.Combine(AppContext.BaseDirectory, "demo-clips", "parkour.json");
        var clip = SourceClip.Load(parkourPath).ToSomaClip();
        var source = SomaAdapter.GetSkeleton(clip.RestReference);
        var sourcePoses = DecodeAll(clip);

        var runOpts = new ContactIkOptions
        {
            Enable = true,
            MinContactFrames = 3,
            MaxGapMergeFrames = 2,
            MaxRootReachDropMetres = 0.06f,
            FollowSourceBlendHeight = true,
            AllowFootRoll = true,
        };

        foreach (var fixture in DemoFixtures)
        {
            var target = LoadDemoSkeleton(fixture);
            var off = TransferClip.Transfer(clip, target);
            var def = TransferClip.Transfer(clip, target, ContactIkOptions.Default);
            var stab = TransferClip.Transfer(clip, target, ContactIkOptions.Stabilized);
            var run = TransferClip.Transfer(clip, target, runOpts);

            var before = Measure(clip, source, sourcePoses, target, off.Poses, def.Poses);
            var mid = Measure(clip, source, sourcePoses, target, off.Poses, stab.Poses);
            var afterRun = Measure(clip, source, sourcePoses, target, off.Poses, run.Poses);

            _output.WriteLine(
                $"parkour/{fixture}: Default(D={before.DriftMm:F2}mm H={before.HeightMm:F2}mm J={before.AddedJumpDeg:F2}deg) -> Stabilized(D={mid.DriftMm:F2}mm H={mid.HeightMm:F2}mm J={mid.AddedJumpDeg:F2}deg) -> Run(D={afterRun.DriftMm:F2}mm H={afterRun.HeightMm:F2}mm J={afterRun.AddedJumpDeg:F2}deg)");
            Assert.True(mid.DriftMm < before.DriftMm * 0.65, $"Expected >35% drift drop under Stabilized on {fixture}.");
            Assert.True(mid.HeightMm < before.HeightMm * 0.65, $"Expected >35% height error drop under Stabilized on {fixture}.");
            Assert.True(afterRun.DriftMm < before.DriftMm * 0.65, $"Expected >35% drift drop under Run opts on {fixture}.");
            Assert.True(afterRun.HeightMm < before.HeightMm * 0.55, $"Expected >45% height error drop under Run opts on {fixture}.");
        }

        // Also verify the >30% chatter-jump reduction on the high-jump 411-frame parkour-repaired clip.
        var repairedClip = SourceClip.Load(Path.Combine(AppContext.BaseDirectory, "demo-clips", "parkour-repaired.json")).ToSomaClip();
        var repairedSource = SomaAdapter.GetSkeleton(repairedClip.RestReference);
        var repairedPoses = DecodeAll(repairedClip);
        foreach (var fixture in DemoFixtures)
        {
            var target = LoadDemoSkeleton(fixture);
            var off = TransferClip.Transfer(repairedClip, target);
            var def = TransferClip.Transfer(repairedClip, target, ContactIkOptions.Default);
            var run = TransferClip.Transfer(repairedClip, target, runOpts);
            var before = Measure(repairedClip, repairedSource, repairedPoses, target, off.Poses, def.Poses);
            var afterRun = Measure(repairedClip, repairedSource, repairedPoses, target, off.Poses, run.Poses);
            Assert.True(afterRun.AddedJumpDeg < before.AddedJumpDeg * 0.70, $"Expected >30% jump drop under Run opts on parkour-repaired/{fixture}.");
        }
    }
    [Fact]
    public void ContactIntervalFilter_GapBridgingAndFootRoll_BehaveCorrectlyOnSyntheticLocomotion()
    {
        var target = TestRigs.SkeletonFor(TestRigs.AllFixtureFiles[0]);
        var somaSkeleton = SomaAdapter.GetSkeleton(SomaRestReference.ProducerTpose);
        var restSoma = somaSkeleton.RestPose();
        var leftFootSomaIdx = somaSkeleton.IndexOf(HumanoidJoint.LeftFoot);

        // 1. Gap bridging & 1-frame blip filtering:
        //    Frames [4..4]: 1-frame blip (should be dropped by MinContactFrames=2).
        //    Frames [12..16] + [18..22]: 1-frame dropout gap at frame 17 (should be bridged by MaxGapMergeFrames=1).
        const int frameCount = 30;
        var frames = new SomaPose[frameCount];
        var labels = new IReadOnlyCollection<HumanoidJoint>?[frameCount];
        for (var f = 0; f < frameCount; f++)
        {
            // Give the character a small steady horizontal walk shift so anchored vs unanchored frames differ.
            var root = restSoma.RootTranslation + new Vector3(0f, 0f, f * 0.015f);
            var pose = new Pose((Quaternion[])restSoma.LocalRotations.Clone(), root);
            frames[f] = SomaAdapter.Encode(pose);

            if (f == 4 || (f >= 12 && f <= 16) || (f >= 18 && f <= 22))
            {
                labels[f] = new[] { HumanoidJoint.LeftFoot, HumanoidJoint.LeftToes };
            }
            else
            {
                labels[f] = Array.Empty<HumanoidJoint>();
            }
        }

        var clip = new SomaClip("blip_and_gap_test", 30f, frames, contactLabelsPerFrame: labels);
        var raw = TransferClip.Transfer(clip, target);
        var unbridged = TransferClip.Transfer(
            clip,
            target,
            new ContactIkOptions
            {
                Enable = true,
                MinContactFrames = 2,
                MaxGapMergeFrames = 0,
                MaxRootReachDropMetres = 0.06f,
                BlendFrames = 2,
            });
        var filtered = TransferClip.Transfer(
            clip,
            target,
            new ContactIkOptions
            {
                Enable = true,
                MinContactFrames = 2,
                MaxGapMergeFrames = 1,
                MaxRootReachDropMetres = 0.06f,
                BlendFrames = 2,
            });

        // Frame 4 blip was filtered out -> LeftFoot on frame 4 stays exact raw pose!
        var leftFootIdx = target.IndexOf(HumanoidJoint.LeftFoot);
        Assert.True(
            QuaternionMath.AngleBetweenDegrees(raw.Poses[4].LocalRotations[leftFootIdx], filtered.Poses[4].LocalRotations[leftFootIdx]) < 1e-4);

        // Bridged stance [12..22] shares one single continuous anchor vs unbridged split anchor at frame 18!
        var unbridgedPos12 = target.JointPositions(unbridged.Poses[12])[leftFootIdx];
        var unbridgedPos18 = target.JointPositions(unbridged.Poses[18])[leftFootIdx];
        var unbridgedJump = float.Hypot(unbridgedPos18.X - unbridgedPos12.X, unbridgedPos18.Z - unbridgedPos12.Z);
        Assert.True(unbridgedJump > 0.05f, $"Expected unbridged split interval to jump >50 mm, got {unbridgedJump * 1000f:F2} mm.");

        var pos12 = target.JointPositions(filtered.Poses[12])[leftFootIdx];
        var pos17 = target.JointPositions(filtered.Poses[17])[leftFootIdx];
        var pos22 = target.JointPositions(filtered.Poses[22])[leftFootIdx];
        var bridgedDrift = MathF.Max(
            float.Hypot(pos17.X - pos12.X, pos17.Z - pos12.Z),
            float.Hypot(pos22.X - pos12.X, pos22.Z - pos12.Z));
        Assert.True(bridgedDrift < 0.002f, $"Bridged stance drifted {bridgedDrift * 1000f:F2} mm across gap frame 17.");

        // 2. Heel-strike / toe-off foot roll:
        //    Frames [0..9]: flat foot (LeftFoot + LeftToes).
        //    Frames [10..17]: toe-off push-off (LeftToes only, foot pitches 25 deg around X).
        const int rollFrames = 18;
        var rollSomaFrames = new SomaPose[rollFrames];
        var rollLabels = new IReadOnlyCollection<HumanoidJoint>?[rollFrames];
        for (var f = 0; f < rollFrames; f++)
        {
            var rots = (Quaternion[])restSoma.LocalRotations.Clone();
            if (f >= 10)
            {
                var pitchRad = (f - 9) * (3.0f * MathF.PI / 180f); // ramps up to 24 deg toe-off pitch
                rots[leftFootSomaIdx] = QuaternionMath.Normalize(
                    QuaternionMath.Multiply(rots[leftFootSomaIdx], Quaternion.CreateFromAxisAngle(Vector3.UnitX, pitchRad)));
                rollLabels[f] = new[] { HumanoidJoint.LeftToes };
            }
            else
            {
                rollLabels[f] = new[] { HumanoidJoint.LeftFoot, HumanoidJoint.LeftToes };
            }

            rollSomaFrames[f] = SomaAdapter.Encode(new Pose(rots, restSoma.RootTranslation));
        }

        var rollClip = new SomaClip("toe_off_roll_test", 30f, rollSomaFrames, contactLabelsPerFrame: rollLabels);
        var lockedFoot = TransferClip.Transfer(rollClip, target, new ContactIkOptions { Enable = true, AllowFootRoll = false });
        var rollingFoot = TransferClip.Transfer(rollClip, target, new ContactIkOptions { Enable = true, AllowFootRoll = true });

        var leftToeIdx = target.IndexOf(HumanoidJoint.LeftToes);
        var lockedWorld0 = target.WorldRotations(lockedFoot.Poses[0])[leftFootIdx];
        var lockedWorldEnd = target.WorldRotations(lockedFoot.Poses[rollFrames - 1])[leftFootIdx];
        var rollWorld0 = target.WorldRotations(rollingFoot.Poses[0])[leftFootIdx];
        var rollWorldEnd = target.WorldRotations(rollingFoot.Poses[rollFrames - 1])[leftFootIdx];

        var lockedPitchChangeDeg = QuaternionMath.AngleBetweenDegrees(lockedWorld0, lockedWorldEnd);
        var rollingPitchChangeDeg = QuaternionMath.AngleBetweenDegrees(rollWorld0, rollWorldEnd);
        Assert.True(lockedPitchChangeDeg < 0.1, $"Expected locked foot to stay flat, got {lockedPitchChangeDeg:F2} deg.");
        Assert.True(rollingPitchChangeDeg > 12.0, $"Expected AllowFootRoll to permit natural toe-off roll (>12 deg), got {rollingPitchChangeDeg:F2} deg.");

        // Planted toe stays pinned horizontally (< 2 mm drift) throughout the toe-off roll!
        var toePos0 = target.JointPositions(rollingFoot.Poses[0])[leftToeIdx];
        var toePosEnd = target.JointPositions(rollingFoot.Poses[rollFrames - 1])[leftToeIdx];
        var toeDriftMm = float.Hypot(toePosEnd.X - toePos0.X, toePosEnd.Z - toePos0.Z) * 1000f;
        Assert.True(toeDriftMm < 2.0f, $"Planted toe drifted {toeDriftMm:F2} mm during toe-off roll.");
    }

    [Fact]
    public void OptionsValidation_RejectsInvalidStabilizationParameters()
    {
        var target = TestRigs.SkeletonFor(TestRigs.AllFixtureFiles[0]);
        var somaSkeleton = SomaAdapter.GetSkeleton(SomaRestReference.ProducerTpose);
        var clip = new SomaClip("val_test", 30f, new[] { SomaAdapter.Encode(somaSkeleton.RestPose()) });

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            TransferClip.Transfer(clip, target, new ContactIkOptions { MinContactFrames = 0 }));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            TransferClip.Transfer(clip, target, new ContactIkOptions { MaxGapMergeFrames = -1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            TransferClip.Transfer(clip, target, new ContactIkOptions { MaxRootReachDropMetres = -0.01f }));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            TransferClip.Transfer(clip, target, new ContactIkOptions { MaxRootReachDropMetres = float.NaN }));
    }

    private static Skeleton LoadDemoSkeleton(string fixtureName)
    {
        var file = TestRigs.AllFixtureFiles.First(f => Path.GetFileNameWithoutExtension(f) == fixtureName);
        return TestRigs.SkeletonFor(file);
    }

    private static List<Pose> DecodeAll(SomaClip clip)
        => clip.Frames.Select(f => SomaAdapter.Decode(f, clip.RotationConvention, clip.RestReference, out _)).ToList();

    private static (double DriftMm, double HeightMm, double SegDeg, double AddedJumpDeg) Measure(
        SomaClip clip,
        Skeleton source,
        List<Pose> sourcePoses,
        Skeleton target,
        IReadOnlyList<Pose> offPoses,
        IReadOnlyList<Pose> onPoses)
    {
        var planted = clip.ContactLabelsPerFrame;
        if (planted is null && clip.Phases.Count > 0)
        {
            var list = new IReadOnlyCollection<HumanoidJoint>?[clip.FrameCount];
            for (var f = 0; f < clip.FrameCount; f++)
            {
                foreach (var p in clip.Phases)
                {
                    if (f >= p.FirstFrame && f <= p.LastFrame && p.Planted.Count > 0)
                    {
                        list[f] = p.Planted;
                        break;
                    }
                }
            }

            planted = list;
        }

        var m = SourceRelativeMetrics.Evaluate(source, target, sourcePoses, onPoses, planted, clip.Fps);
        var maxSeg = 0.0;
        var maxAddJump = 0.0;
        for (var f = 0; f < clip.FrameCount; f++)
        {
            var pOff = target.JointPositions(offPoses[f]);
            var pOn = target.JointPositions(onPoses[f]);
            foreach (var (a, b) in LegSegments)
            {
                var ia = target.IndexOf(a);
                var ib = target.IndexOf(b);
                if (ia < 0 || ib < 0)
                {
                    continue;
                }

                var dOff = Vector3.Normalize(pOff[ib] - pOff[ia]);
                var dOn = Vector3.Normalize(pOn[ib] - pOn[ia]);
                var ang = Math.Acos(Math.Clamp(Vector3.Dot(dOff, dOn), -1f, 1f)) * (180.0 / Math.PI);
                if (ang > maxSeg)
                {
                    maxSeg = ang;
                }
            }

            if (f > 0)
            {
                for (var j = 0; j < target.Count; j++)
                {
                    var jOff = QuaternionMath.AngleBetweenDegrees(offPoses[f - 1].LocalRotations[j], offPoses[f].LocalRotations[j]);
                    var jOn = QuaternionMath.AngleBetweenDegrees(onPoses[f - 1].LocalRotations[j], onPoses[f].LocalRotations[j]);
                    if (jOn - jOff > maxAddJump)
                    {
                        maxAddJump = jOn - jOff;
                    }
                }
            }
        }

        return (m.PlantedFootDriftMetres * 1000.0, m.PlantedFootHeightErrorMetres * 1000.0, maxSeg, maxAddJump);
    }

    private static void AssertPosesBitIdentical(IReadOnlyList<Pose> expected, IReadOnlyList<Pose> actual)
    {
        Assert.Equal(expected.Count, actual.Count);
        for (var f = 0; f < expected.Count; f++)
        {
            Assert.Equal(expected[f].RootTranslation, actual[f].RootTranslation);
            Assert.Equal(expected[f].LocalRotations.Length, actual[f].LocalRotations.Length);
            for (var j = 0; j < expected[f].LocalRotations.Length; j++)
            {
                Assert.Equal(expected[f].LocalRotations[j], actual[f].LocalRotations[j]);
            }
        }
    }
}
