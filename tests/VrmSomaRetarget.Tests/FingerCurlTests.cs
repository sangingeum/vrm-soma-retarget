namespace VrmSomaRetarget.Tests;

/// <summary>
/// MATH section 10.3: the SOMA finger end markers carry the whole curl of a finger. On a VRM
/// target the curl is spread evenly over the finger chain — the distal bone keeps the
/// end-marker world delta exactly, the proximal and intermediate bones bend by an equal share —
/// and the middle end marker drives all four finger chains (index, middle, ring, little).
/// </summary>
public class FingerCurlTests
{
    private static Skeleton Soma => SomaAdapter.Skeleton;

    private static readonly HumanoidJoint[][] LeftChains =
    {
        new[] { HumanoidJoint.LeftThumbMetacarpal, HumanoidJoint.LeftThumbProximal, HumanoidJoint.LeftThumbDistal },
        new[] { HumanoidJoint.LeftIndexProximal, HumanoidJoint.LeftIndexIntermediate, HumanoidJoint.LeftIndexDistal },
        new[] { HumanoidJoint.LeftMiddleProximal, HumanoidJoint.LeftMiddleIntermediate, HumanoidJoint.LeftMiddleDistal },
        new[] { HumanoidJoint.LeftRingProximal, HumanoidJoint.LeftRingIntermediate, HumanoidJoint.LeftRingDistal },
        new[] { HumanoidJoint.LeftLittleProximal, HumanoidJoint.LeftLittleIntermediate, HumanoidJoint.LeftLittleDistal },
    };

    private static readonly HumanoidJoint[][] RightChains =
    {
        new[] { HumanoidJoint.RightThumbMetacarpal, HumanoidJoint.RightThumbProximal, HumanoidJoint.RightThumbDistal },
        new[] { HumanoidJoint.RightIndexProximal, HumanoidJoint.RightIndexIntermediate, HumanoidJoint.RightIndexDistal },
        new[] { HumanoidJoint.RightMiddleProximal, HumanoidJoint.RightMiddleIntermediate, HumanoidJoint.RightMiddleDistal },
        new[] { HumanoidJoint.RightRingProximal, HumanoidJoint.RightRingIntermediate, HumanoidJoint.RightRingDistal },
        new[] { HumanoidJoint.RightLittleProximal, HumanoidJoint.RightLittleIntermediate, HumanoidJoint.RightLittleDistal },
    };

    [Fact]
    public void CurledSomaHand_Bends_AllFourFingerChains_And_TheThumb()
    {
        var vrm = TestRigs.DefaultSkeleton;
        var pose = Soma.PoseFromNormalizedRotations(new Dictionary<HumanoidJoint, Quaternion>
        {
            [HumanoidJoint.LeftHandMiddleEnd] = TestPoses.Y(-60f),
            [HumanoidJoint.LeftHandThumbEnd] = TestPoses.Z(45f),
        });
        var sourceDeltas = Soma.WorldDeltas(pose);
        var result = RetargetCore.Transfer(pose, Soma, vrm);
        var deltas = vrm.WorldDeltas(result.Pose);

        // Every one of the four finger chains is driven by the middle end marker: the distal
        // keeps the end-marker world delta and each chain joint bends by 60 / 3 = 20 degrees.
        var middleEnd = sourceDeltas[Soma.IndexOf(HumanoidJoint.LeftHandMiddleEnd)];
        foreach (var chain in new[] { LeftChains[1], LeftChains[2], LeftChains[3], LeftChains[4] })
        {
            Assert.True(
                QuaternionMath.AngleBetweenDegrees(middleEnd, deltas[vrm.IndexOf(chain[2])]) <= 1e-3,
                $"{chain[2]} carries the middle end-marker world delta");
            foreach (var joint in chain)
            {
                var index = vrm.IndexOf(joint);
                var bend = QuaternionMath.AngleBetweenDegrees(result.Pose.LocalRotations[index], vrm.RestLocalRotation(index));
                AssertMath.ValueNear(20.0, bend, 1e-2, $"bend of {joint}");
            }
        }

        // The thumb chain is driven by the thumb end marker: 45 / 3 = 15 degrees per joint.
        var thumbEnd = sourceDeltas[Soma.IndexOf(HumanoidJoint.LeftHandThumbEnd)];
        Assert.True(
            QuaternionMath.AngleBetweenDegrees(thumbEnd, deltas[vrm.IndexOf(HumanoidJoint.LeftThumbDistal)]) <= 1e-3,
            "leftThumbDistal carries the thumb end-marker world delta");
        foreach (var joint in LeftChains[0])
        {
            var index = vrm.IndexOf(joint);
            var bend = QuaternionMath.AngleBetweenDegrees(result.Pose.LocalRotations[index], vrm.RestLocalRotation(index));
            AssertMath.ValueNear(15.0, bend, 1e-2, $"bend of {joint}");
        }

        // The right hand is straight in this pose: none of its finger bones move.
        foreach (var chain in RightChains)
        {
            foreach (var joint in chain)
            {
                var index = vrm.IndexOf(joint);
                AssertMath.QuaternionNear(vrm.RestLocalRotation(index), result.Pose.LocalRotations[index], 1e-4f, $"{joint} at rest");
            }
        }
    }

    [Fact]
    public void MiddleEndMarker_Drives_IndexRingLittle_And_LeavesTheThumb_AtRest()
    {
        var vrm = TestRigs.DefaultSkeleton;
        var pose = Soma.PoseFromNormalizedRotations(new Dictionary<HumanoidJoint, Quaternion>
        {
            [HumanoidJoint.LeftHandMiddleEnd] = TestPoses.Y(-60f),
        });
        var result = RetargetCore.Transfer(pose, Soma, vrm);
        foreach (var chain in new[] { LeftChains[1], LeftChains[2], LeftChains[3], LeftChains[4] })
        {
            foreach (var joint in chain)
            {
                var index = vrm.IndexOf(joint);
                var bend = QuaternionMath.AngleBetweenDegrees(result.Pose.LocalRotations[index], vrm.RestLocalRotation(index));
                Assert.True(bend > 15.0, $"{joint} should bend with the middle end marker, got {bend:0.###} deg");
            }
        }

        foreach (var joint in LeftChains[0])
        {
            var index = vrm.IndexOf(joint);
            AssertMath.QuaternionNear(vrm.RestLocalRotation(index), result.Pose.LocalRotations[index], 1e-4f, $"{joint} stays at rest");
        }
    }

    [Fact]
    public void ThumbEndMarker_Drives_TheThumbChain_And_LeavesTheOtherFingers_AtRest()
    {
        var vrm = TestRigs.DefaultSkeleton;
        var pose = Soma.PoseFromNormalizedRotations(new Dictionary<HumanoidJoint, Quaternion>
        {
            [HumanoidJoint.LeftHandThumbEnd] = TestPoses.Z(45f),
        });
        var result = RetargetCore.Transfer(pose, Soma, vrm);
        foreach (var joint in LeftChains[0])
        {
            var index = vrm.IndexOf(joint);
            var bend = QuaternionMath.AngleBetweenDegrees(result.Pose.LocalRotations[index], vrm.RestLocalRotation(index));
            AssertMath.ValueNear(15.0, bend, 1e-2, $"bend of {joint}");
        }

        for (var c = 1; c < LeftChains.Length; c++)
        {
            foreach (var joint in LeftChains[c])
            {
                var index = vrm.IndexOf(joint);
                AssertMath.QuaternionNear(vrm.RestLocalRotation(index), result.Pose.LocalRotations[index], 1e-4f, $"{joint} stays at rest");
            }
        }
    }

    [Fact]
    public void StraightSomaHand_Leaves_EveryFingerBone_AtRest()
    {
        var vrm = TestRigs.DefaultSkeleton;
        var result = RetargetCore.Transfer(Soma.RestPose(), Soma, vrm);
        foreach (var chain in LeftChains.Concat(RightChains))
        {
            foreach (var joint in chain)
            {
                var index = vrm.IndexOf(joint);
                AssertMath.QuaternionNear(vrm.RestLocalRotation(index), result.Pose.LocalRotations[index], 1e-4f, $"{joint} at rest");
            }
        }
    }
}
