using System.Numerics;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Mixamo;
using VrmSomaRetarget.Retarget;
using VrmSomaRetarget.Vrm;
using Xunit;
using Xunit.Abstractions;

namespace VrmSomaRetarget.Tests;

public sealed class MixamoAdapterTests
{
    private readonly ITestOutputHelper _output;

    public MixamoAdapterTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void MixamoMapping_CoversStandard52BoneRigPrefixVariantsAndEndMarkers()
    {
        // All 15 required joints + 7 optional body joints + 30 finger joints = 52 mapped joints.
        var mapped = 0;
        foreach (HumanoidJoint joint in Enum.GetValues(typeof(HumanoidJoint)))
        {
            if (MixamoMapping.TryGetMixamoBoneName(joint, out var withPrefix, includePrefix: true))
            {
                mapped++;
                Assert.StartsWith(MixamoMapping.StandardPrefix, withPrefix);
                Assert.True(MixamoMapping.TryParseBoneName(withPrefix, out var parsed));
                Assert.Equal(joint, parsed);

                Assert.True(MixamoMapping.TryGetMixamoBoneName(joint, out var bare, includePrefix: false));
                Assert.False(bare.Contains(':'));
                Assert.True(MixamoMapping.TryParseBoneName(bare, out var parsedBare));
                Assert.Equal(joint, parsedBare);
            }
        }

        Assert.Equal(MixamoMapping.MappedJointCount, mapped);
        Assert.Equal(52, mapped);

        // Prefix normalization variants
        Assert.True(MixamoMapping.TryParseBoneName("mixamorig:LeftUpLeg", out var lHip));
        Assert.Equal(HumanoidJoint.LeftUpperLeg, lHip);
        Assert.True(MixamoMapping.TryParseBoneName("mixamorig1:RightForeArm", out var rForearm));
        Assert.Equal(HumanoidJoint.RightLowerArm, rForearm);
        Assert.True(MixamoMapping.TryParseBoneName("mixamorig_Spine2", out var upperChest));
        Assert.Equal(HumanoidJoint.UpperChest, upperChest);
        Assert.True(MixamoMapping.TryParseBoneName("mixamorigLeftHandPinky3", out var pinky));
        Assert.Equal(HumanoidJoint.LeftLittleDistal, pinky);
        Assert.True(MixamoMapping.TryParseBoneName("Armature:RightToeBase", out var rToe));
        Assert.Equal(HumanoidJoint.RightToes, rToe);

        // Recognized leaf end markers (ignored cleanly without unknown-bone warnings)
        Assert.True(MixamoMapping.IsEndMarkerBone("mixamorig:HeadTop_End"));
        Assert.True(MixamoMapping.IsEndMarkerBone("mixamorig:LeftToe_End"));
        Assert.True(MixamoMapping.IsEndMarkerBone("mixamorig:RightToe_End"));
        Assert.True(MixamoMapping.IsEndMarkerBone("mixamorig:LeftHandThumb4"));
        Assert.True(MixamoMapping.IsEndMarkerBone("mixamorig:RightHandPinky4"));
        Assert.False(MixamoMapping.IsEndMarkerBone("mixamorig:Head"));

        // Standard Mixamo rigs do not have Jaw or Eyes
        Assert.False(MixamoMapping.TryGetMixamoBoneName(HumanoidJoint.Jaw, out _));
        Assert.False(MixamoMapping.TryGetMixamoBoneName(HumanoidJoint.LeftEye, out _));
        Assert.False(MixamoMapping.TryGetMixamoBoneName(HumanoidJoint.RightEye, out _));
    }

    [Fact]
    public void SyntheticFixture_RestPoseRoundTripsToCanonicalRestAndTransfersToVrm()
    {
        var fixturePath = Path.Combine(FindRepoRoot(), "fixtures", "mixamo", "synthetic-mixamo-clip.json");
        var json = File.ReadAllText(fixturePath);
        var clip = MixamoClip.FromJson(json);

        // Verify JSON serialization round-trip preserves structure and values
        var roundTripped = MixamoClip.FromJson(clip.ToJson());
        Assert.Equal(clip.Name, roundTripped.Name);
        Assert.Equal(clip.Fps, roundTripped.Fps);
        Assert.Equal(clip.Skeleton.Bones.Count, roundTripped.Skeleton.Bones.Count);
        Assert.Equal(clip.Frames.Count, roundTripped.Frames.Count);

        var rig = MixamoAdapter.BuildRig(clip.Skeleton);
        Assert.True(rig.IsValid, string.Join("; ", rig.Diagnostics));
        Assert.NotNull(rig.Skeleton);
        Assert.Equal(22, rig.MappedBones.Count);
        Assert.Equal(3, rig.IgnoredEndMarkers.Count);
        Assert.Contains("mixamorig:HeadTop_End", rig.IgnoredEndMarkers);
        Assert.Contains("mixamorig:LeftToe_End", rig.IgnoredEndMarkers);
        Assert.Contains("mixamorig:RightToe_End", rig.IgnoredEndMarkers);

        // Centimetre-to-metre scaling: 95 cm -> 0.95 m
        Assert.InRange(rig.Skeleton!.HipHeight, 0.9499f, 0.9501f);

        // Missing optional bones (Jaw, LeftEye, RightEye) reported as Info diagnostics
        Assert.Contains(rig.Diagnostics, d => d.Code == DiagnosticCodes.MixamoMissingOptionalBone && d.Joint == HumanoidJoint.Jaw);
        Assert.Contains(rig.Diagnostics, d => d.Code == DiagnosticCodes.MixamoMissingOptionalBone && d.Joint == HumanoidJoint.LeftEye);
        Assert.Contains(rig.Diagnostics, d => d.Code == DiagnosticCodes.MixamoMissingOptionalBone && d.Joint == HumanoidJoint.RightEye);
        Assert.DoesNotContain(rig.Diagnostics, d => d.Code == DiagnosticCodes.MixamoRestPoseNormalized);

        // Frame 0 (Mixamo rest pose) decodes to exact canonical rest pose
        var decodedRest = MixamoAdapter.DecodePose(rig, clip.Frames[0], out var decodeDiags);
        Assert.Empty(decodeDiags);
        var canonicalRest = rig.Skeleton.RestPose();
        Assert.True(Vector3.Distance(decodedRest.RootTranslation, canonicalRest.RootTranslation) < 1e-5f);
        for (var i = 0; i < rig.Skeleton.Count; i++)
        {
            var angleDeg = QuaternionMath.AngleBetweenDegrees(decodedRest.LocalRotations[i], canonicalRest.LocalRotations[i]);
            Assert.True(angleDeg < 1e-4, $"Joint {rig.Skeleton.SemanticOf(i)} rest drift {angleDeg:F6} deg.");
        }

        // Transfers onto VRM humanis-default at exact target rest pose
        var vrm = LoadVrmFixtureSkeleton("humanis-default");
        var transferred = MixamoAdapter.RetargetPose(rig, clip.Frames[0], vrm);
        var vrmRest = vrm.RestPose();
        Assert.True(Vector3.Distance(transferred.Pose.RootTranslation, vrmRest.RootTranslation) < 1e-5f);
        for (var i = 0; i < vrm.Count; i++)
        {
            var angleDeg = QuaternionMath.AngleBetweenDegrees(transferred.Pose.LocalRotations[i], vrmRest.LocalRotations[i]);
            Assert.True(angleDeg < 1e-4, $"VRM joint {vrm.SemanticOf(i)} rest transfer drift {angleDeg:F6} deg.");
        }
    }

    [Fact]
    public void SyntheticFixture_ArmRaiseAndForearmBend_MapToExpectedWorldDirectionsOnVrm()
    {
        var fixturePath = Path.Combine(FindRepoRoot(), "fixtures", "mixamo", "synthetic-mixamo-clip.json");
        var clip = MixamoClip.FromJson(File.ReadAllText(fixturePath));
        var rig = MixamoAdapter.BuildRig(clip.Skeleton);
        Assert.True(rig.IsValid);

        var vrm = LoadVrmFixtureSkeleton("humanis-default");
        var transferredFrames = MixamoAdapter.RetargetClip(rig, clip, vrm, out _);
        Assert.Equal(3, transferredFrames.Count);

        // Frame 1: LeftArm raised 45 deg upward toward +Y, RightForeArm bent 90 deg forward (+Z), Hips +15 cm in +Z.
        var p1 = vrm.JointPositions(transferredFrames[1]);
        var lUpperDir1 = Vector3.Normalize(p1[vrm.IndexOf(HumanoidJoint.LeftLowerArm)] - p1[vrm.IndexOf(HumanoidJoint.LeftUpperArm)]);
        var expectedLeft45 = Vector3.Normalize(new Vector3(1f, 1f, 0f));
        var leftErr1 = AngleDegrees(lUpperDir1, expectedLeft45);

        var rLowerDir1 = Vector3.Normalize(p1[vrm.IndexOf(HumanoidJoint.RightHand)] - p1[vrm.IndexOf(HumanoidJoint.RightLowerArm)]);
        var rightErr1 = AngleDegrees(rLowerDir1, Vector3.UnitZ);

        // Frame 2: LeftArm raised 90 deg straight up (+Y)
        var p2 = vrm.JointPositions(transferredFrames[2]);
        var lUpperDir2 = Vector3.Normalize(p2[vrm.IndexOf(HumanoidJoint.LeftLowerArm)] - p2[vrm.IndexOf(HumanoidJoint.LeftUpperArm)]);
        var leftErr2 = AngleDegrees(lUpperDir2, Vector3.UnitY);

        // Root motion scaled by vrm.HipHeight / mixamo.HipHeight
        var expectedScale = vrm.HipHeight / rig.Skeleton!.HipHeight;
        var rootDeltaZ = transferredFrames[1].RootTranslation.Z - vrm.RestPosition(vrm.RootIndex).Z;
        var expectedDeltaZ = 0.15f * expectedScale;

        _output.WriteLine(
            $"Synthetic Mixamo -> humanis-default: LeftArm45 err={leftErr1:F2} deg, RightForeArm90(+Z) err={rightErr1:F2} deg, LeftArm90(+Y) err={leftErr2:F2} deg, rootDeltaZ={rootDeltaZ:F4} m (expected {expectedDeltaZ:F4} m)");

        Assert.True(leftErr1 < 3.0, $"Expected LeftUpperArm near 45 deg up, got error {leftErr1:F2} deg.");
        Assert.True(rightErr1 < 5.0, $"Expected RightLowerArm pointing +Z forward, got error {rightErr1:F2} deg.");
        Assert.True(leftErr2 < 3.0, $"Expected LeftUpperArm pointing +Y straight up, got error {leftErr2:F2} deg.");
        Assert.InRange(MathF.Abs(rootDeltaZ - expectedDeltaZ), 0f, 1e-4f);
    }

    [Fact]
    public void CoordinateSpacesAndUnits_CentimetresNegZAndLeftHanded_ProduceIdenticalCanonicalPoses()
    {
        var inputRhM = MixamoAdapter.CreateDefaultSyntheticSkeleton(
            includeFingers: true,
            unitScale: 1f,
            coordinateSpace: MixamoCoordinateSpace.RightHandedYUpZForward);
        var inputNegZCm = MixamoAdapter.CreateDefaultSyntheticSkeleton(
            includeFingers: true,
            unitScale: MixamoAdapter.CentimetresToMetres,
            coordinateSpace: MixamoCoordinateSpace.RightHandedYUpNegZForward);
        var inputLhM = MixamoAdapter.CreateDefaultSyntheticSkeleton(
            includeFingers: true,
            unitScale: 1f,
            coordinateSpace: MixamoCoordinateSpace.LeftHandedYUpZForward);

        var rigRh = MixamoAdapter.BuildRig(inputRhM);
        var rigNegZ = MixamoAdapter.BuildRig(inputNegZCm);
        var rigLh = MixamoAdapter.BuildRig(inputLhM);

        Assert.True(rigRh.IsValid && rigNegZ.IsValid && rigLh.IsValid);
        Assert.Equal(52, rigRh.MappedBones.Count);
        Assert.Equal(52, rigNegZ.MappedBones.Count);
        Assert.Equal(52, rigLh.MappedBones.Count);

        // Apply the same 45 deg upward LeftArm raise in each source space:
        // - RH +Z forward & RH -Z forward (same local frame on non-root bone): Rz(+45 deg)
        // - LH +Z forward (X mirrored, so local Z rotation flips sign): Rz(-45 deg)
        var rzPlus45 = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 4f);
        var rzMinus45 = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -MathF.PI / 4f);

        var poseRh = MixamoAdapter.DecodePose(rigRh, new MixamoPose
        {
            HipsTranslation = new Vector3(0.10f, 0.95f, 0.20f),
            LocalRotations = new Dictionary<string, Quaternion> { ["mixamorig:LeftArm"] = rzPlus45 },
        }, out _);

        var poseNegZ = MixamoAdapter.DecodePose(rigNegZ, new MixamoPose
        {
            // In -Z forward space in cm, canonical (+0.10, 0.95, +0.20) m is (-10, 95, -20) cm
            HipsTranslation = new Vector3(-10f, 95f, -20f),
            LocalRotations = new Dictionary<string, Quaternion> { ["mixamorig:LeftArm"] = rzPlus45 },
        }, out _);

        var poseLh = MixamoAdapter.DecodePose(rigLh, new MixamoPose
        {
            // In LH +Z forward space, canonical (+0.10, 0.95, +0.20) m is (-0.10, 0.95, +0.20) m
            HipsTranslation = new Vector3(-0.10f, 0.95f, 0.20f),
            LocalRotations = new Dictionary<string, Quaternion> { ["mixamorig:LeftArm"] = rzMinus45 },
        }, out _);

        var deltasRh = rigRh.Skeleton!.WorldDeltas(poseRh);
        var deltasNegZ = rigNegZ.Skeleton!.WorldDeltas(poseNegZ);
        var deltasLh = rigLh.Skeleton!.WorldDeltas(poseLh);

        Assert.True(Vector3.Distance(poseRh.RootTranslation, poseNegZ.RootTranslation) < 1e-5f);
        Assert.True(Vector3.Distance(poseRh.RootTranslation, poseLh.RootTranslation) < 1e-5f);

        for (var i = 0; i < rigRh.Skeleton.Count; i++)
        {
            Assert.True(QuaternionMath.AngleBetweenDegrees(deltasRh[i], deltasNegZ[i]) < 1e-4);
            Assert.True(QuaternionMath.AngleBetweenDegrees(deltasRh[i], deltasLh[i]) < 1e-4);
            Assert.True(Vector3.Distance(poseRh.JointPositions![i], poseNegZ.JointPositions![i]) < 1e-5f);
            Assert.True(Vector3.Distance(poseRh.JointPositions![i], poseLh.JointPositions![i]) < 1e-5f);
        }
    }

    [Fact]
    public void APoseNormalization_IntermediateNodes_RootMotionModes_AndDiagnostics()
    {
        // 1. A-pose rig (arms resting 30 deg down from horizontal) triggers MIXAMO_REST_POSE_NORMALIZED
        var baseInput = MixamoAdapter.CreateDefaultSyntheticSkeleton(includeFingers: false);
        var aPoseBones = new List<MixamoBoneDefinition>();
        var drop30Left = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -30f * MathF.PI / 180f);
        var drop30Right = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 30f * MathF.PI / 180f);
        foreach (var b in baseInput.Bones)
        {
            if (b.Name == "mixamorig:LeftArm")
            {
                aPoseBones.Add(new MixamoBoneDefinition
                {
                    Name = b.Name,
                    ParentName = b.ParentName,
                    LocalRestPosition = b.LocalRestPosition,
                    LocalRestRotation = Quaternion.Multiply(b.LocalRestRotation, drop30Left),
                });
            }
            else if (b.Name == "mixamorig:RightArm")
            {
                aPoseBones.Add(new MixamoBoneDefinition
                {
                    Name = b.Name,
                    ParentName = b.ParentName,
                    LocalRestPosition = b.LocalRestPosition,
                    LocalRestRotation = Quaternion.Multiply(b.LocalRestRotation, drop30Right),
                });
            }
            else
            {
                aPoseBones.Add(b);
            }
        }

        var aPoseRig = MixamoAdapter.BuildRig(new MixamoSkeletonInput
        {
            Name = "APoseMixamo",
            Bones = aPoseBones,
            NormalizeRestPose = true,
        });
        Assert.True(aPoseRig.IsValid);
        Assert.Contains(aPoseRig.Diagnostics, d => d.Code == DiagnosticCodes.MixamoRestPoseNormalized && d.Joint == HumanoidJoint.LeftUpperArm);
        Assert.Contains(aPoseRig.Diagnostics, d => d.Code == DiagnosticCodes.MixamoRestPoseNormalized && d.Joint == HumanoidJoint.RightUpperArm);

        // Normalized rest skeleton must now have horizontal T-pose arms
        var normRest = aPoseRig.Skeleton!.RestPose();
        var normPos = aPoseRig.Skeleton.JointPositions(normRest);
        var lArmNormDir = Vector3.Normalize(normPos[aPoseRig.Skeleton.IndexOf(HumanoidJoint.LeftLowerArm)] - normPos[aPoseRig.Skeleton.IndexOf(HumanoidJoint.LeftUpperArm)]);
        Assert.True(AngleDegrees(lArmNormDir, Vector3.UnitX) < 1e-3);

        // 2. Intermediate non-humanoid nodes (Armature wrapper + LeftArmRoll helper) compose cleanly
        var extraBones = new List<MixamoBoneDefinition>
        {
            new() { Name = "Armature", ParentName = null, LocalRestPosition = Vector3.Zero, LocalRestRotation = Quaternion.Identity },
        };
        foreach (var b in baseInput.Bones)
        {
            if (b.Name == "mixamorig:Hips")
            {
                extraBones.Add(new MixamoBoneDefinition { Name = b.Name, ParentName = "Armature", LocalRestPosition = b.LocalRestPosition, LocalRestRotation = b.LocalRestRotation });
            }
            else if (b.Name == "mixamorig:LeftForeArm")
            {
                extraBones.Add(new MixamoBoneDefinition { Name = "mixamorig:LeftArmRoll", ParentName = "mixamorig:LeftArm", LocalRestPosition = new Vector3(0f, 0.135f, 0f), LocalRestRotation = Quaternion.Identity });
                extraBones.Add(new MixamoBoneDefinition { Name = b.Name, ParentName = "mixamorig:LeftArmRoll", LocalRestPosition = new Vector3(0f, 0.135f, 0f), LocalRestRotation = b.LocalRestRotation });
            }
            else
            {
                extraBones.Add(b);
            }
        }

        var wrappedRig = MixamoAdapter.BuildRig(new MixamoSkeletonInput { Name = "WrappedMixamo", Bones = extraBones });
        Assert.True(wrappedRig.IsValid);
        Assert.Contains(wrappedRig.Diagnostics, d => d.Code == DiagnosticCodes.MixamoUnknownBone && d.Message.Contains("LeftArmRoll"));

        var roll45 = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 4f);
        var wrappedPose = MixamoAdapter.DecodePose(wrappedRig, new MixamoPose
        {
            LocalRotations = new Dictionary<string, Quaternion> { ["mixamorig:LeftArmRoll"] = roll45 },
        }, out _);
        var foreArmDelta = wrappedRig.Skeleton!.WorldDeltas(wrappedPose)[wrappedRig.Skeleton.IndexOf(HumanoidJoint.LeftLowerArm)];
        Assert.InRange(QuaternionMath.AngleBetweenDegrees(foreArmDelta, Quaternion.Identity), 44.9, 45.1);

        // 3. Root-motion modes (HipsDeltaFromRest and InPlace)
        var stdRig = MixamoAdapter.BuildRig(baseInput);
        var deltaPose = MixamoAdapter.DecodePose(stdRig, new MixamoPose
        {
            HipsTranslation = new Vector3(0.10f, 0.05f, 0.25f),
            RootMotionMode = MixamoRootMotionMode.HipsDeltaFromRest,
        }, out _);
        Assert.True(Vector3.Distance(deltaPose.RootTranslation, new Vector3(0.10f, 1.00f, 0.25f)) < 1e-5f);

        var inPlacePose = MixamoAdapter.DecodePose(stdRig, new MixamoPose
        {
            HipsTranslation = new Vector3(0.40f, 0.88f, 1.20f),
            RootMotionMode = MixamoRootMotionMode.InPlace,
        }, out _);
        Assert.True(Vector3.Distance(inPlacePose.RootTranslation, new Vector3(0f, 0.88f, 0f)) < 1e-5f);

        // 4. Missing optional bone reported; missing required bone invalidates rig; non-finite pose falls back
        var withoutShoulder = baseInput.Bones.Where(b => b.Name != "mixamorig:LeftShoulder").Select(b =>
            b.Name == "mixamorig:LeftArm"
                ? new MixamoBoneDefinition { Name = b.Name, ParentName = "mixamorig:Spine2", LocalRestPosition = new Vector3(0.16f, 0.11f, 0f), LocalRestRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -MathF.PI * 0.5f) }
                : b).ToList();
        var sparseRig = MixamoAdapter.BuildRig(new MixamoSkeletonInput { Name = "NoLeftShoulder", Bones = withoutShoulder });
        Assert.True(sparseRig.IsValid);
        Assert.Contains(sparseRig.Diagnostics, d => d.Code == DiagnosticCodes.MixamoMissingOptionalBone && d.Joint == HumanoidJoint.LeftShoulder);

        var missingHead = baseInput.Bones.Where(b => b.Name != "mixamorig:Head" && b.Name != "mixamorig:HeadTop_End").ToList();
        var invalidRig = MixamoAdapter.BuildRig(new MixamoSkeletonInput { Name = "MissingHead", Bones = missingHead });
        Assert.False(invalidRig.IsValid);
        Assert.Contains(invalidRig.Diagnostics, d => d.Code == DiagnosticCodes.MixamoMissingRequiredBone && d.Joint == HumanoidJoint.Head);

        var badPose = MixamoAdapter.DecodePose(stdRig, new MixamoPose
        {
            HipsTranslation = new Vector3(float.NaN, 0.95f, 0f),
        }, out var badDiags);
        Assert.Contains(badDiags, d => d.Code == DiagnosticCodes.MixamoNonFinitePose && d.Severity == DiagnosticSeverity.Error);
        Assert.Equal(stdRig.Skeleton!.RestPose().RootTranslation, badPose.RootTranslation);

        // 5. Determinism
        var poseInput = new MixamoPose
        {
            HipsTranslation = new Vector3(0.05f, 0.96f, 0.12f),
            LocalRotations = new Dictionary<string, Quaternion> { ["mixamorig:LeftArm"] = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.5f) },
        };
        var run1 = MixamoAdapter.DecodePose(stdRig, poseInput, out _);
        var run2 = MixamoAdapter.DecodePose(stdRig, poseInput, out _);
        Assert.Equal(run1.RootTranslation, run2.RootTranslation);
        for (var i = 0; i < stdRig.Skeleton.Count; i++)
        {
            Assert.Equal(run1.LocalRotations[i], run2.LocalRotations[i]);
        }
    }

    private static Skeleton LoadVrmFixtureSkeleton(string fixtureDir)
    {
        var path = Path.Combine(FindRepoRoot(), "fixtures", fixtureDir, $"{fixtureDir}.vrm");
        var model = VrmAdapter.ReadFile(path);
        Assert.True(model.IsValid, $"Failed to load fixture '{fixtureDir}'.");
        return model.Skeleton!;
    }

    private static double AngleDegrees(Vector3 a, Vector3 b)
    {
        var diff = a - b;
        var sum = a + b;
        return 2.0 * Math.Atan2(diff.Length(), sum.Length()) * (180.0 / Math.PI);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "VrmSomaRetarget.sln")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
