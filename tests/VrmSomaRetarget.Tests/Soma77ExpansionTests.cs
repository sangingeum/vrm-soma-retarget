using System.Security.Cryptography;
using VrmSomaRetarget.Clips;
using VrmSomaRetarget.Producers;

namespace VrmSomaRetarget.Tests;

/// <summary>
/// SOMA-30 to SOMA-77 expansion (<see cref="Soma77Adapter"/>), relaxed-hands template provenance,
/// <c>from_SOMASkeleton77(expand(x)) == x</c> round-trip identity, 77-tree FK parity, direct
/// 30-finger retargeting onto VRM avatars (VRM 1.0 and 0.x), VRMA export/read-back, preservation
/// of the existing 30-joint path, and clip pipeline / CLI integration.
/// </summary>
public class Soma77ExpansionTests
{
    private static readonly Lazy<KimodoTposeBvh> Bvh = new(() =>
        KimodoTposeBvh.Load(ProducerFixture("kimodo-somaskel77-standard-tpose.bvh")));

    public static IEnumerable<object[]> FixturesWithFingers()
    {
        foreach (var file in TestRigs.AllFixtureFiles)
        {
            if (TestRigs.SkeletonFor(file).Has(HumanoidJoint.LeftIndexProximal))
            {
                yield return new object[] { file };
            }
        }
    }

    public static IEnumerable<object[]> AllDemoClips()
    {
        yield return new object[] { "source-clip-demo.json" };
        yield return new object[] { "pose_puppet.json" };
        yield return new object[] { "moving_chair.json" };
        yield return new object[] { "parkour.json" };
    }

    [Fact]
    public void RelaxedHandsTemplateAsset_MatchesProvenanceHash_AndEmbeddedTable()
    {
        var path = ProducerFixture("kimodo-somaskel77-relaxed-hands-rest-pose.npy");
        Assert.True(File.Exists(path), $"missing template asset {path}");

        var raw = File.ReadAllBytes(path);
        var sha = Convert.ToHexString(SHA256.HashData(raw)).ToLowerInvariant();
        Assert.Equal(Soma77Adapter.RelaxedHandsTemplateSha256, sha);
        Assert.Equal(2900, raw.Length);

        // Parse the .npy payload through NpzArchive by wrapping it as one entry.
        var archive = NpzArchive.Read(new NpzBuilder().AddRaw("relaxed_hands_rest_pose", raw).Build(), "template");
        Assert.True(archive.IsValid, string.Join(Environment.NewLine, archive.Diagnostics));
        Assert.True(archive.TryGet("relaxed_hands_rest_pose", out var array));
        Assert.Equal(new[] { 77, 3, 3 }, array.Shape);
        Assert.True(array.IsFloat32);

        var data = array.AsFloat32();
        var nonIdentityCount = 0;
        var minCurlDeg = double.PositiveInfinity;
        var maxCurlDeg = 0.0;
        for (var j = 0; j < Soma77Pose.JointCount; j++)
        {
            var o = j * 9;
            var mat = new Mat3(
                data[o], data[o + 1], data[o + 2],
                data[o + 3], data[o + 4], data[o + 5],
                data[o + 6], data[o + 7], data[o + 8]);
            var expected = mat.ToQuaternion();
            var embedded = Soma77Adapter.RelaxedHandsTemplate[j];
            AssertMath.AngleNear(expected, embedded, 1e-4, $"template joint {j} ({Soma77Adapter.JointNames[j]})");

            var deg = QuaternionMath.AngleBetweenDegrees(Quaternion.Identity, embedded);
            if (deg > 0.1)
            {
                nonIdentityCount++;
                minCurlDeg = Math.Min(minCurlDeg, deg);
                maxCurlDeg = Math.Max(maxCurlDeg, deg);
            }
        }

        // Exactly 38 articulated finger joints carry curls (1.55..34.22 deg); all other 39 joints are identity.
        Assert.Equal(38, nonIdentityCount);
        Assert.InRange(minCurlDeg, 1.5, 1.6);
        Assert.InRange(maxCurlDeg, 34.2, 34.3);

        // HeadEnd, LeftToeEnd, RightToeEnd and all 30 SOMA-30 joints are identity in the template.
        AssertMath.AngleNear(Quaternion.Identity, Soma77Adapter.RelaxedHandsTemplate[7], 1e-4, "HeadEnd");
        AssertMath.AngleNear(Quaternion.Identity, Soma77Adapter.RelaxedHandsTemplate[71], 1e-4, "LeftToeEnd");
        AssertMath.AngleNear(Quaternion.Identity, Soma77Adapter.RelaxedHandsTemplate[76], 1e-4, "RightToeEnd");
        foreach (var idx in KimodoSkeleton.Somaskel30Indices)
        {
            AssertMath.AngleNear(Quaternion.Identity, Soma77Adapter.RelaxedHandsTemplate[idx], 1e-4, $"SOMA-30 slot {Soma77Adapter.JointNames[idx]}");
        }
    }

    [Fact]
    public void StandardTposeRestOffsets_MatchCommittedBvh_AcrossAll77Joints()
    {
        var bvh = Bvh.Value;
        Assert.Equal(77, bvh.JointNames.Count);
        Assert.Equal(Soma77Adapter.JointNames, bvh.JointNames);
        Assert.Equal(Soma77Adapter.ParentIndices, bvh.ParentIndices);

        for (var j = 0; j < Soma77Pose.JointCount; j++)
        {
            AssertMath.VectorNear(bvh.RestPositions[j], Soma77Adapter.RestPositions[j], 1e-5f, $"BVH rest position of {bvh.JointNames[j]}");
        }

        // The canonical 56-joint SOMA-77 skeleton matches the BVH T-pose rest positions and has identity rest orientations.
        var skeleton = Soma77Adapter.Skeleton;
        Assert.Equal(56, skeleton.Count);
        Assert.Equal(30, Soma77Adapter.FingerJointMapping.Count);
        AssertMath.ValueNear(1.0, skeleton.HipHeight, 1e-5, "SOMA-77 hip height");
        for (var i = 0; i < skeleton.Count; i++)
        {
            var bvhIdx = Soma77Adapter.CanonicalJointMapping[i].Soma77Index;
            AssertMath.VectorNear(bvh.RestPositions[bvhIdx], skeleton.RestPosition(i), 1e-5f, $"canonical rest pos {skeleton.SemanticOf(i)}");
            AssertMath.AngleNear(Quaternion.Identity, skeleton.RestWorldRotation(i), 1e-5, $"canonical rest orientation {skeleton.SemanticOf(i)}");
        }
    }

    [Fact]
    public void Expand_Preserves30Slice_Matches30TreeFk_AndAppliesTemplateCurls()
    {
        var soma30 = SomaAdapter.Skeleton;
        var canonicalPose = soma30.PoseFromNormalizedRotations(
            new Dictionary<HumanoidJoint, Quaternion>
            {
                [HumanoidJoint.Hips] = TestPoses.Y(25f),
                [HumanoidJoint.Spine] = TestPoses.X(12f),
                [HumanoidJoint.UpperChest] = TestPoses.Z(-8f),
                [HumanoidJoint.LeftUpperArm] = TestPoses.Z(-50f),
                [HumanoidJoint.LeftLowerArm] = TestPoses.Y(35f),
                [HumanoidJoint.LeftHand] = TestPoses.X(15f),
                [HumanoidJoint.RightUpperArm] = TestPoses.Z(40f),
                [HumanoidJoint.RightLowerArm] = TestPoses.Y(-20f),
                [HumanoidJoint.LeftUpperLeg] = TestPoses.X(-30f),
                [HumanoidJoint.LeftLowerLeg] = TestPoses.X(55f),
                [HumanoidJoint.LeftFoot] = TestPoses.X(-25f),
                [HumanoidJoint.LeftHandThumbEnd] = TestPoses.Z(10f),
                [HumanoidJoint.RightHandMiddleEnd] = TestPoses.Y(-15f),
            },
            soma30.RestPosition(soma30.RootIndex) + new Vector3(0.35f, -0.08f, 0.90f));

        var somaPose30 = SomaAdapter.Encode(canonicalPose, SomaRotationConvention.Absolute, SomaRestReference.ProducerTpose);
        var delta30 = soma30.WorldDeltas(canonicalPose);
        var pos30 = soma30.JointPositions(canonicalPose);

        var expanded = Soma77Adapter.Expand(somaPose30, SomaRotationConvention.Absolute, SomaRestReference.ProducerTpose);

        var endMarkers = new HashSet<int> { 14, 15, 20, 21 }; // Left/Right ThumbEnd and MiddleEnd in 30 order
        var soma30Slots = new HashSet<int>(KimodoSkeleton.Somaskel30Indices);

        // 1. 30-slice local rotation equality (all 30) and global rotation / FK position equality (all 26 body joints).
        for (var j = 0; j < SomaPose.JointCount; j++)
        {
            var p30 = soma30.ParentOf(j);
            var expectedLocal30 = p30 < 0
                ? delta30[j]
                : QuaternionMath.Multiply(QuaternionMath.Conjugate(delta30[p30]), delta30[j]);
            var idx77 = KimodoSkeleton.Somaskel30Indices[j];

            AssertMath.AngleNear(expectedLocal30, expanded.LocalRotations[idx77], 1e-3, $"30-slice local rotation of {SomaAdapter.JointNames[j]}");
            if (!endMarkers.Contains(j))
            {
                AssertMath.AngleNear(delta30[j], expanded.GlobalRotations[idx77], 1e-3, $"global delta of {SomaAdapter.JointNames[j]}");
                AssertMath.VectorNear(pos30[j], expanded.Positions[idx77], 5e-5f, $"FK position of {SomaAdapter.JointNames[j]}");
            }
        }

        // 2. With an identity template (straight fingers), ALL 30 named joints including the 4 hand end markers match 30-tree FK.
        var identityTemplate = Enumerable.Repeat(Quaternion.Identity, Soma77Pose.JointCount).ToArray();
        var expandedStraight = Soma77Adapter.Expand(somaPose30, identityTemplate, SomaRotationConvention.Absolute, SomaRestReference.ProducerTpose);
        for (var j = 0; j < SomaPose.JointCount; j++)
        {
            var idx77 = KimodoSkeleton.Somaskel30Indices[j];
            AssertMath.VectorNear(pos30[j], expandedStraight.Positions[idx77], 5e-5f, $"straight FK position of {SomaAdapter.JointNames[j]}");
        }

        // 3. All 47 non-SOMA-30 joints equal the template local rotations (38 finger curls + 9 identity ends).
        for (var j = 0; j < Soma77Pose.JointCount; j++)
        {
            if (soma30Slots.Contains(j))
            {
                continue;
            }

            AssertMath.AngleNear(Soma77Adapter.RelaxedHandsTemplate[j], expanded.LocalRotations[j], 1e-4, $"template local rotation of {Soma77Adapter.JointNames[j]}");
        }
    }

    [Theory]
    [InlineData(SomaRotationConvention.Absolute, SomaRestReference.ProducerTpose)]
    [InlineData(SomaRotationConvention.TposeRelative, SomaRestReference.ProducerTpose)]
    [InlineData(SomaRotationConvention.Absolute, SomaRestReference.SomaXv020)]
    [InlineData(SomaRotationConvention.TposeRelative, SomaRestReference.SomaXv020)]
    public void CollapseToSoma30_IsExactInverseOfExpand(SomaRotationConvention convention, SomaRestReference restReference)
    {
        var soma30 = SomaAdapter.GetSkeleton(restReference);
        var pose = soma30.PoseFromNormalizedRotations(
            new Dictionary<HumanoidJoint, Quaternion>
            {
                [HumanoidJoint.Hips] = TestPoses.Y(-40f),
                [HumanoidJoint.Chest] = TestPoses.X(18f),
                [HumanoidJoint.Head] = TestPoses.Y(22f),
                [HumanoidJoint.LeftUpperArm] = TestPoses.Z(-65f),
                [HumanoidJoint.LeftHand] = TestPoses.Z(12f),
                [HumanoidJoint.LeftHandThumbEnd] = TestPoses.X(30f),
                [HumanoidJoint.LeftHandMiddleEnd] = TestPoses.Y(-45f),
                [HumanoidJoint.RightUpperArm] = TestPoses.Z(55f),
                [HumanoidJoint.RightHandThumbEnd] = TestPoses.Z(-20f),
                [HumanoidJoint.RightHandMiddleEnd] = TestPoses.Y(35f),
                [HumanoidJoint.LeftUpperLeg] = TestPoses.X(-25f),
                [HumanoidJoint.RightLowerLeg] = TestPoses.X(40f),
            },
            soma30.RestPosition(soma30.RootIndex) + new Vector3(-0.2f, 0.05f, 1.1f));

        var encoded = SomaAdapter.Encode(pose, convention, restReference);
        var expanded = Soma77Adapter.Expand(encoded, convention, restReference);
        var collapsed = Soma77Adapter.CollapseToSoma30(expanded, convention, restReference);

        for (var j = 0; j < SomaPose.JointCount; j++)
        {
            AssertMath.AngleNear(encoded.GlobalRotations[j], collapsed.GlobalRotations[j], 1e-3, $"from_SOMASkeleton77(expand(x)) rotation {SomaAdapter.JointNames[j]}");
            AssertMath.VectorNear(encoded.Positions[j], collapsed.Positions[j], 1e-5f, $"from_SOMASkeleton77(expand(x)) position {SomaAdapter.JointNames[j]}");
        }
    }

    [Fact]
    public void ExpandFootContacts_CopiesToeBaseToToeEnd()
    {
        var expanded = Soma77Adapter.ExpandFootContacts(new[] { true, false, false, true });
        Assert.Equal(new[] { true, false, false, false, true, true }, expanded);

        var fromSet = Soma77Adapter.ExpandFootContacts(new[] { HumanoidJoint.LeftToes, HumanoidJoint.RightFoot });
        Assert.Equal(new[] { false, true, true, true, false, false }, fromSet);
    }

    [Fact]
    public void RealKimodo77Npz_MatchesExpandOfIts30Subset_AndExposesClip77()
    {
        var result = KimodoNpzReader.ReadFile(ProducerFixture("kimodo-somaskel77.npz"));
        Assert.True(result.IsValid);
        Assert.NotNull(result.Clip);
        Assert.NotNull(result.Clip77);
        Assert.Equal(32, result.Clip77!.FrameCount);

        var archive = NpzArchive.ReadFile(ProducerFixture("kimodo-somaskel77.npz"));
        Assert.True(archive.TryGet("posed_joints", out var posedArray));
        var posed = posedArray.AsFloat32();

        // Kimodo itself generated this 77-joint file by expanding SOMA-30 with the same template,
        // so Expand(Clip) must reproduce Clip77 and posed_joints across all 77 joints and 32 frames.
        var expandedClip = Soma77Adapter.ExpandClip(result.Clip!);
        var worstPosErr = 0f;
        var worstRotErr = 0.0;
        for (var f = 0; f < result.Clip77.FrameCount; f++)
        {
            var native77 = result.Clip77.Frames[f];
            var expanded77 = expandedClip.Frames[f];
            for (var j = 0; j < Soma77Pose.JointCount; j++)
            {
                var o = (f * 77 + j) * 3;
                var npzPos = new Vector3(posed[o], posed[o + 1], posed[o + 2]);
                worstPosErr = MathF.Max(worstPosErr, Vector3.Distance(npzPos, native77.Positions[j]));
                worstPosErr = MathF.Max(worstPosErr, Vector3.Distance(npzPos, expanded77.Positions[j]));
                worstRotErr = Math.Max(worstRotErr, QuaternionMath.AngleBetweenDegrees(native77.GlobalRotations[j], expanded77.GlobalRotations[j]));
            }
        }

        Assert.True(worstPosErr <= 1e-4f, $"77-joint FK vs real Kimodo NPZ posed_joints: worst {worstPosErr:0.#######} m");
        Assert.True(worstRotErr <= 1e-2, $"Expand(Clip30) vs native Clip77 global rotations: worst {worstRotErr:0.#####} deg");
    }

    [Theory]
    [MemberData(nameof(FixturesWithFingers))]
    public void ExpandedRetarget_DrivesAll30VrmFingerBones_AndExportedVrmaMatchesTemplate(string fixtureFile)
    {
        var vrm = TestRigs.SkeletonFor(fixtureFile);
        var walkSource = SourceClip.Load(Path.Combine(AppContext.BaseDirectory, "demo-clips", "source-clip-demo.json"));
        var clip30 = walkSource.ToSomaClip();

        // Transfer on both paths: 30-joint (existing) and 77-joint (expanded).
        var transfer30 = TransferClip.Transfer(clip30, vrm);
        var transfer77 = TransferClip.TransferExpanded(clip30, vrm);
        Assert.False(transfer30.Soma77Applied);
        Assert.True(transfer77.Soma77Applied);
        Assert.NotNull(transfer77.ExpandedClip);

        // Export and read back the 77-driven .vrma.
        var vrmaBytes = VrmaExporter.Export(vrm, transfer77);
        var readBack = VrmaReader.Read(vrmaBytes);
        Assert.True(readBack.IsValid, string.Join(Environment.NewLine, readBack.Diagnostics));
        Assert.NotNull(readBack.Skeleton);
        Assert.Equal(clip30.FrameCount, readBack.Samples.Count);

        var fingerSet = new HashSet<HumanoidJoint>(Soma77Adapter.FingerJointMapping.Select(m => m.CanonicalJoint));

        // Check representative frames across the clip.
        foreach (var frame in new[] { 0, 22, 45, 90 })
        {
            var pose30 = transfer30.Poses[frame];
            var pose77 = transfer77.Poses[frame];
            var deltas77Target = vrm.WorldDeltas(pose77);
            var source77 = transfer77.ExpandedClip!.Frames[frame];
            var readBackDeltas = readBack.Skeleton!.WorldDeltas(readBack.Samples[frame]);

            // 1. All body (non-finger) joints match the 30-joint retarget exactly.
            for (var i = 0; i < vrm.Count; i++)
            {
                var semantic = vrm.SemanticOf(i);
                if (fingerSet.Contains(semantic))
                {
                    continue;
                }

                AssertMath.AngleNear(pose30.LocalRotations[i], pose77.LocalRotations[i], 1e-3, $"{fixtureFile} f{frame} body {semantic}");
            }

            // 2. All 30 finger bones are non-rest in both the transferred pose and the read-back .vrma,
            //    and their world deltas match the SOMA-77 joint world deltas exactly.
            foreach (var (soma77Idx, canonicalFinger) in Soma77Adapter.FingerJointMapping)
            {
                var targetIdx = vrm.IndexOf(canonicalFinger);
                Assert.True(targetIdx >= 0, $"{fixtureFile} expected finger {canonicalFinger}");

                // SOMA-30 path leaves all 30 finger bones at rest on straight-hand clips.
                var bend30 = QuaternionMath.AngleBetweenDegrees(vrm.RestLocalRotation(targetIdx), pose30.LocalRotations[targetIdx]);
                Assert.True(bend30 <= 1e-3, $"{fixtureFile} f{frame} SOMA-30 {canonicalFinger} stayed at rest ({bend30:0.####} deg)");

                // SOMA-77 path drives every finger bone away from rest (>= 6 deg) matching the 77-joint delta.
                var bend77 = QuaternionMath.AngleBetweenDegrees(vrm.RestLocalRotation(targetIdx), pose77.LocalRotations[targetIdx]);
                Assert.True(bend77 >= 6.0 && bend77 <= 36.0, $"{fixtureFile} f{frame} SOMA-77 {canonicalFinger} curl {bend77:0.##} deg");
                AssertMath.AngleNear(source77.GlobalRotations[soma77Idx], deltas77Target[targetIdx], 1e-3, $"{fixtureFile} f{frame} finger delta {canonicalFinger}");

                // The exported and read-back .vrma preserves the exact finger world delta and non-rest local bend.
                var readIdx = readBack.Skeleton.IndexOf(canonicalFinger);
                Assert.True(readIdx >= 0, $"{fixtureFile} .vrma missing {canonicalFinger}");
                var vrmaBend = QuaternionMath.AngleBetweenDegrees(readBack.Skeleton.RestLocalRotation(readIdx), readBack.Samples[frame].LocalRotations[readIdx]);
                AssertMath.ValueNear(bend77, vrmaBend, 1e-2, $"{fixtureFile} f{frame} .vrma bend {canonicalFinger}");
                AssertMath.AngleNear(source77.GlobalRotations[soma77Idx], readBackDeltas[readIdx], 1e-3, $"{fixtureFile} f{frame} .vrma delta {canonicalFinger}");
            }
        }
    }

    [Fact]
    public void ExpandedRetarget_OnSparseRigWithoutFingers_SucceedsAndMatchesBodyRetarget()
    {
        var wick = TestRigs.WickSkeleton;
        var clip = SourceClip.Load(Path.Combine(AppContext.BaseDirectory, "demo-clips", "source-clip-demo.json")).ToSomaClip();
        var transfer30 = TransferClip.Transfer(clip, wick);
        var transfer77 = TransferClip.TransferExpanded(clip, wick);

        Assert.Equal(transfer30.FrameCount, transfer77.FrameCount);
        for (var f = 0; f < transfer30.FrameCount; f++)
        {
            AssertMath.VectorNear(transfer30.Poses[f].RootTranslation, transfer77.Poses[f].RootTranslation, 1e-5f, $"wick root f{f}");
            for (var j = 0; j < wick.Count; j++)
            {
                AssertMath.AngleNear(transfer30.Poses[f].LocalRotations[j], transfer77.Poses[f].LocalRotations[j], 1e-3, $"wick f{f} {wick.SemanticOf(j)}");
            }
        }
    }

    [Fact]
    public void ExpandedRetarget_WithContactIkAndFloorClamp_PreservesFingerCurls()
    {
        var vrm = TestRigs.DefaultSkeleton;
        var clip = SourceClip.Load(Path.Combine(AppContext.BaseDirectory, "demo-clips", "source-clip-demo.json")).ToSomaClip();
        var plain77 = TransferClip.TransferExpanded(clip, vrm);
        var ik77 = TransferClip.TransferExpanded(clip, vrm, new ContactIkOptions { Enable = true, FloorClamp = true });

        Assert.True(ik77.Soma77Applied);
        Assert.True(ik77.ContactIkApplied);
        foreach (var (_, finger) in Soma77Adapter.FingerJointMapping)
        {
            var idx = vrm.IndexOf(finger);
            for (var f = 0; f < clip.FrameCount; f++)
            {
                AssertMath.AngleNear(plain77.Poses[f].LocalRotations[idx], ik77.Poses[f].LocalRotations[idx], 1e-3, $"IK/clamp preserved {finger} f{f}");
            }
        }
    }

    [Theory]
    [MemberData(nameof(AllDemoClips))]
    public void VisualClipGenerator_Soma77Flag_DrivesVrmaFingers_AndLeavesDefaultUnchanged(string clipFile)
    {
        var repoRoot = RepositoryRoot();
        var clipPath = clipFile == "source-clip-demo.json"
            ? Path.Combine(repoRoot, "tools", "visual-clip-generator", clipFile)
            : Path.Combine(repoRoot, "tools", "visual-clip-generator", "demo-clips", clipFile);
        var fixturesDir = Path.Combine(repoRoot, "fixtures");
        var root = Path.Combine(Path.GetTempPath(), "vrm-soma77-gen-" + Guid.NewGuid().ToString("N"));
        var dir77 = Path.Combine(root, "soma77");
        try
        {
            Assert.False(VisualClipGenerator.Program.ExpandSoma77Requested(Array.Empty<string>()));
            Assert.True(VisualClipGenerator.Program.ExpandSoma77Requested(new[] { "--soma77" }));

            var exit = VisualClipGenerator.Program.Main(new[]
            {
                "--clip", clipPath,
                "--characters", "humanis-default",
                "--fixtures", fixturesDir,
                "--out", dir77,
                "--soma77",
            });
            Assert.Equal(0, exit);

            var readBack = VrmaReader.ReadFile(Path.Combine(dir77, "humanis-default.vrma"));
            Assert.True(readBack.IsValid);
            Assert.NotNull(readBack.Skeleton);
            foreach (var (_, finger) in Soma77Adapter.FingerJointMapping)
            {
                var idx = readBack.Skeleton!.IndexOf(finger);
                Assert.True(idx >= 0);
                var bend = QuaternionMath.AngleBetweenDegrees(readBack.Skeleton.RestLocalRotation(idx), readBack.Samples[0].LocalRotations[idx]);
                Assert.True(bend >= 6.0, $"{clipFile}: {finger} should be curled under --soma77, got {bend:0.##} deg");
            }
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public void RetargetCli_Soma77Flag_DrivesFingers_AndRecordsOptionInReport()
    {
        using var temp = new CliTestHarness();
        var outPath = temp.PathOf("mb-soma77.vrma");
        var reportPath = temp.PathOf("mb-soma77.report.json");
        var (exit, _, stderr) = CliTestHarness.Run(
            CliTestHarness.ProducerFixture("motionbricks-pred-global-motions.npz"),
            "--avatar", CliTestHarness.Vrm("humanis-default.vrm"),
            "--out", outPath,
            "--report", reportPath,
            "--soma77");
        Assert.Equal(0, exit);
        Assert.Equal(string.Empty, stderr);

        using var report = CliTestHarness.ReadReport(reportPath);
        var options = report.RootElement.GetProperty("options");
        Assert.Equal("on", options.GetProperty("soma77").GetString());
        Assert.Equal("flag", options.GetProperty("soma77Source").GetString());

        var readBack = VrmaReader.ReadFile(outPath);
        Assert.True(readBack.IsValid);
        Assert.NotNull(readBack.Skeleton);
        foreach (var (_, finger) in Soma77Adapter.FingerJointMapping)
        {
            var idx = readBack.Skeleton!.IndexOf(finger);
            var bend = QuaternionMath.AngleBetweenDegrees(readBack.Skeleton.RestLocalRotation(idx), readBack.Samples[0].LocalRotations[idx]);
            Assert.True(bend >= 6.0, $"CLI --soma77 {finger} bend {bend:0.##} deg");
        }
    }

    private static string ProducerFixture(string fileName)
        => Path.Combine(AppContext.BaseDirectory, "fixtures", "producers", fileName);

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
