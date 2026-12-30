using System.Numerics;
using VrmSomaRetarget.Bvh;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Custom;
using VrmSomaRetarget.Mapping;
using VrmSomaRetarget.Mixamo;
using VrmSomaRetarget.Vrm;
using Xunit;

namespace VrmSomaRetarget.Tests;

public sealed class AutoBoneMapperTests
{
    [Fact]
    public void InferFromMixamo_MapsFull52BoneRig_IgnoresEndMarkers_AndRoundTripsIntoCustomAdapter()
    {
        var mixamo = MixamoAdapter.CreateDefaultSyntheticSkeleton(includeFingers: true);
        var result = AutoBoneMapper.InferFromMixamo(mixamo);

        Assert.True(result.IsComplete, string.Join("; ", result.Diagnostics));
        Assert.Empty(result.MissingRequiredJoints);
        Assert.Empty(result.AmbiguousJoints);
        Assert.Equal(52, result.Matches.Count);
        Assert.All(result.Matches.Values, m => Assert.True(m.Confidence >= 0.85f, $"{m.Joint} confidence {m.Confidence}"));
        Assert.Equal("mixamorig:Hips", result.Matches[HumanoidJoint.Hips].BoneName);
        Assert.Equal("mixamorig:LeftArm", result.Matches[HumanoidJoint.LeftUpperArm].BoneName);
        Assert.Equal("mixamorig:LeftUpLeg", result.Matches[HumanoidJoint.LeftUpperLeg].BoneName);
        Assert.Equal("mixamorig:LeftLeg", result.Matches[HumanoidJoint.LeftLowerLeg].BoneName);
        Assert.Equal("mixamorig:RightHandPinky3", result.Matches[HumanoidJoint.RightLittleDistal].BoneName);

        // JSON round-trip and build into CustomSkeletonAdapter + transfer onto VRM.
        var json = result.ToJson();
        var reparsed = CustomSkeletonMapping.FromJson(json, out var jsonDiags);
        Assert.NotNull(reparsed);
        Assert.Empty(jsonDiags);

        var customInput = new CustomSkeletonInput
        {
            Name = mixamo.Name,
            Bones = mixamo.Bones.Select(b => new CustomBoneDefinition
            {
                Name = b.Name,
                ParentName = b.ParentName,
                LocalRestPosition = b.LocalRestPosition,
                LocalRestRotation = b.LocalRestRotation,
            }).ToList(),
        };

        var rig = CustomSkeletonAdapter.BuildRig(customInput, reparsed!);
        Assert.True(rig.IsValid, string.Join("; ", rig.Diagnostics));
        Assert.Equal(52, rig.Skeleton!.Count);

        var vrm = LoadVrmFixtureSkeleton("humanis-default");
        var transfer = CustomSkeletonAdapter.RetargetPose(rig, new CustomSkeletonPose(), vrm);
        Assert.Equal(vrm.Count, transfer.Pose.JointCount);
    }

    [Fact]
    public void InferFromBvh_MapsBothStandardAndKimodoSomaBvhFixtures()
    {
        var repoRoot = FindRepoRoot();

        // 1. Standard synthetic BVH (centimetres).
        var stdDoc = BvhReader.ReadFile(Path.Combine(repoRoot, "fixtures", "bvh", "synthetic-humanoid-walk.bvh"));
        Assert.True(stdDoc.IsValid);
        var stdResult = AutoBoneMapper.InferFromBvh(stdDoc);
        Assert.True(stdResult.IsComplete, string.Join("; ", stdResult.Diagnostics));
        Assert.Equal(0.01f, stdResult.DetectedUnitScale);
        Assert.Equal("LeftUpLeg", stdResult.Matches[HumanoidJoint.LeftUpperLeg].BoneName);
        Assert.Equal("LeftLeg", stdResult.Matches[HumanoidJoint.LeftLowerLeg].BoneName);

        // 2. Real committed Kimodo SOMA-77 T-pose BVH (SOMA naming: Spine1/Spine2/Chest, LeftLeg/LeftShin).
        var somaDoc = BvhReader.ReadFile(Path.Combine(repoRoot, "fixtures", "producers", "kimodo-somaskel77-standard-tpose.bvh"));
        Assert.True(somaDoc.IsValid);
        var somaResult = AutoBoneMapper.InferFromBvh(somaDoc);
        Assert.True(somaResult.IsComplete, string.Join("; ", somaResult.Diagnostics));
        Assert.Equal("Hips", somaResult.Matches[HumanoidJoint.Hips].BoneName);
        Assert.Equal("Spine1", somaResult.Matches[HumanoidJoint.Spine].BoneName);
        Assert.Equal("Spine2", somaResult.Matches[HumanoidJoint.Chest].BoneName);
        Assert.Equal("Chest", somaResult.Matches[HumanoidJoint.UpperChest].BoneName);
        Assert.Equal("LeftLeg", somaResult.Matches[HumanoidJoint.LeftUpperLeg].BoneName);
        Assert.Equal("LeftShin", somaResult.Matches[HumanoidJoint.LeftLowerLeg].BoneName);
        Assert.Equal("LeftArm", somaResult.Matches[HumanoidJoint.LeftUpperArm].BoneName);
        Assert.Equal("LeftForeArm", somaResult.Matches[HumanoidJoint.LeftLowerArm].BoneName);
    }

    [Fact]
    public void Infer_Bip01PartialRigMissingLeftHand_ReportsHonestly_AndRecoversWithManualOverride()
    {
        var bip01 = new CustomSkeletonInput
        {
            Name = "Bip01Partial",
            Bones = new CustomBoneDefinition[]
            {
                new() { Name = "Bip01 Pelvis", ParentName = null, LocalRestPosition = new Vector3(0f, 0.94f, 0f) },
                new() { Name = "Bip01 Spine", ParentName = "Bip01 Pelvis", LocalRestPosition = new Vector3(0f, 0.14f, 0f) },
                new() { Name = "Bip01 Spine1", ParentName = "Bip01 Spine", LocalRestPosition = new Vector3(0f, 0.16f, 0f) },
                new() { Name = "Bip01 Neck", ParentName = "Bip01 Spine1", LocalRestPosition = new Vector3(0f, 0.16f, 0f) },
                new() { Name = "Bip01 Head", ParentName = "Bip01 Neck", LocalRestPosition = new Vector3(0f, 0.10f, 0f) },
                new() { Name = "Bip01 HeadNub", ParentName = "Bip01 Head", LocalRestPosition = new Vector3(0f, 0.16f, 0f) },

                // Left arm deliberately missing hand!
                new() { Name = "Bip01 L Clavicle", ParentName = "Bip01 Spine1", LocalRestPosition = new Vector3(0.06f, 0.12f, 0f) },
                new() { Name = "Bip01 L UpperArm", ParentName = "Bip01 L Clavicle", LocalRestPosition = new Vector3(0.10f, 0f, 0f) },
                new() { Name = "Bip01 L Forearm", ParentName = "Bip01 L UpperArm", LocalRestPosition = new Vector3(0.26f, 0f, 0f) },

                // Right arm complete
                new() { Name = "Bip01 R Clavicle", ParentName = "Bip01 Spine1", LocalRestPosition = new Vector3(-0.06f, 0.12f, 0f) },
                new() { Name = "Bip01 R UpperArm", ParentName = "Bip01 R Clavicle", LocalRestPosition = new Vector3(-0.10f, 0f, 0f) },
                new() { Name = "Bip01 R Forearm", ParentName = "Bip01 R UpperArm", LocalRestPosition = new Vector3(-0.26f, 0f, 0f) },
                new() { Name = "Bip01 R Hand", ParentName = "Bip01 R Forearm", LocalRestPosition = new Vector3(-0.24f, 0f, 0f) },

                // Legs with Thigh / Calf / Foot synonyms
                new() { Name = "Bip01 L Thigh", ParentName = "Bip01 Pelvis", LocalRestPosition = new Vector3(0.10f, -0.04f, 0f) },
                new() { Name = "Bip01 L Calf", ParentName = "Bip01 L Thigh", LocalRestPosition = new Vector3(0f, -0.43f, 0f) },
                new() { Name = "Bip01 L Foot", ParentName = "Bip01 L Calf", LocalRestPosition = new Vector3(0f, -0.41f, 0f) },
                new() { Name = "Bip01 R Thigh", ParentName = "Bip01 Pelvis", LocalRestPosition = new Vector3(-0.10f, -0.04f, 0f) },
                new() { Name = "Bip01 R Calf", ParentName = "Bip01 R Thigh", LocalRestPosition = new Vector3(0f, -0.43f, 0f) },
                new() { Name = "Bip01 R Foot", ParentName = "Bip01 R Calf", LocalRestPosition = new Vector3(0f, -0.41f, 0f) },
            },
        };

        var result = AutoBoneMapper.Infer(bip01);

        Assert.False(result.IsComplete);
        Assert.Equal(new[] { HumanoidJoint.LeftHand }, result.MissingRequiredJoints);
        Assert.Contains(result.Diagnostics, d =>
            d.Code == DiagnosticCodes.AutoMapMissingRequiredJoint &&
            d.Joint == HumanoidJoint.LeftHand &&
            d.Severity == DiagnosticSeverity.Warning);

        // All 14 present required joints + optional clavicle/chest/neck inferred cleanly without mislabeling Forearm as Hand!
        Assert.Equal("Bip01 Pelvis", result.Matches[HumanoidJoint.Hips].BoneName);
        Assert.Equal("Bip01 L Forearm", result.Matches[HumanoidJoint.LeftLowerArm].BoneName);
        Assert.False(result.Matches.ContainsKey(HumanoidJoint.LeftHand));
        Assert.Equal("Bip01 L Calf", result.Matches[HumanoidJoint.LeftLowerLeg].BoneName);
        Assert.Equal("Bip01 R Hand", result.Matches[HumanoidJoint.RightHand].BoneName);
        Assert.Contains("Bip01 HeadNub", result.UnmappedBones);

        // Recover via manual BoneMappingOverride marking LeftHand intentionally absent -> valid CustomSkeletonRig!
        var manualFix = new BoneMappingOverride
        {
            Name = "AcknowledgeMissingLeftHand",
            AbsentJoints = new[] { HumanoidJoint.LeftHand },
        };
        var fixedMapping = result.WithManualOverride(manualFix, out var ovDiags, bip01);
        Assert.Contains(ovDiags, d => d.Code == DiagnosticCodes.MappingOverrideApplied && d.Joint == HumanoidJoint.LeftHand);

        var rig = CustomSkeletonAdapter.BuildRig(bip01, fixedMapping);
        Assert.True(rig.IsValid, string.Join("; ", rig.Diagnostics));
        Assert.False(rig.Skeleton!.Has(HumanoidJoint.LeftHand));
    }

    [Fact]
    public void Infer_HandlesMirroredLeftRightRig_AndPureHierarchyUnnamedRig()
    {
        // 1. Mirrored left/right rig (Left bones at -X, Right bones at +X, Unity left-handed style).
        var baseSkel = CustomSkeletonAdapter.CreateSyntheticStylizedBiped(out _, omitLeftHand: false);
        var mirroredBones = baseSkel.Bones.Select(b => new CustomBoneDefinition
        {
            Name = b.Name,
            ParentName = b.ParentName,
            LocalRestPosition = new Vector3(-b.LocalRestPosition.X, b.LocalRestPosition.Y, b.LocalRestPosition.Z),
            LocalRestRotation = new Quaternion(b.LocalRestRotation.X, -b.LocalRestRotation.Y, -b.LocalRestRotation.Z, b.LocalRestRotation.W),
        }).ToList();
        var mirroredInput = new CustomSkeletonInput { Name = "MirroredBiped", Bones = mirroredBones };

        var mirroredResult = AutoBoneMapper.Infer(mirroredInput);
        Assert.True(mirroredResult.IsComplete, string.Join("; ", mirroredResult.Diagnostics));
        Assert.Equal(CustomCoordinateSpace.LeftHandedYUpZForward, mirroredResult.DetectedCoordinateSpace);
        Assert.Contains(mirroredResult.Diagnostics, d => d.Code == DiagnosticCodes.AutoMapMirroredHandedness);
        Assert.Equal("l_bicep", mirroredResult.Matches[HumanoidJoint.LeftUpperArm].BoneName);
        Assert.Equal("r_bicep", mirroredResult.Matches[HumanoidJoint.RightUpperArm].BoneName);

        // Build canonical skeleton -> LeftUpperArm rests at +X in canonical glTF right-handed space!
        var mirroredRig = CustomSkeletonAdapter.BuildRig(mirroredInput, mirroredResult.Mapping);
        Assert.True(mirroredRig.IsValid, string.Join("; ", mirroredRig.Diagnostics));
        var leftArmX = mirroredRig.Skeleton!.RestPosition(mirroredRig.Skeleton.IndexOf(HumanoidJoint.LeftUpperArm)).X;
        var rightArmX = mirroredRig.Skeleton.RestPosition(mirroredRig.Skeleton.IndexOf(HumanoidJoint.RightUpperArm)).X;
        Assert.True(leftArmX > 0.05f, $"Expected LeftUpperArm at +X in canonical space, got {leftArmX}");
        Assert.True(rightArmX < -0.05f, $"Expected RightUpperArm at -X in canonical space, got {rightArmX}");

        // 2. Pure hierarchy + rest-pose inference on completely generic bone names (bone_00..bone_18).
        var generic = new CustomSkeletonInput
        {
            Name = "UnnamedRig",
            Bones = new CustomBoneDefinition[]
            {
                new() { Name = "bone_00", ParentName = null, LocalRestPosition = new Vector3(0f, 0.92f, 0f) },
                new() { Name = "bone_01", ParentName = "bone_00", LocalRestPosition = new Vector3(0f, 0.16f, 0f) },
                new() { Name = "bone_02", ParentName = "bone_01", LocalRestPosition = new Vector3(0f, 0.20f, 0f) },
                new() { Name = "bone_03", ParentName = "bone_02", LocalRestPosition = new Vector3(0f, 0.14f, 0f) },
                new() { Name = "bone_04", ParentName = "bone_03", LocalRestPosition = new Vector3(0f, 0.10f, 0f) },

                new() { Name = "bone_05", ParentName = "bone_02", LocalRestPosition = new Vector3(0.15f, 0.10f, 0f) },
                new() { Name = "bone_06", ParentName = "bone_05", LocalRestPosition = new Vector3(0.26f, 0f, 0f) },
                new() { Name = "bone_07", ParentName = "bone_06", LocalRestPosition = new Vector3(0.24f, 0f, 0f) },

                new() { Name = "bone_08", ParentName = "bone_02", LocalRestPosition = new Vector3(-0.15f, 0.10f, 0f) },
                new() { Name = "bone_09", ParentName = "bone_08", LocalRestPosition = new Vector3(-0.26f, 0f, 0f) },
                new() { Name = "bone_10", ParentName = "bone_09", LocalRestPosition = new Vector3(-0.24f, 0f, 0f) },

                new() { Name = "bone_11", ParentName = "bone_00", LocalRestPosition = new Vector3(0.10f, -0.05f, 0f) },
                new() { Name = "bone_12", ParentName = "bone_11", LocalRestPosition = new Vector3(0f, -0.42f, 0f) },
                new() { Name = "bone_13", ParentName = "bone_12", LocalRestPosition = new Vector3(0f, -0.40f, 0f) },
                new() { Name = "bone_14", ParentName = "bone_13", LocalRestPosition = new Vector3(0f, -0.05f, 0.12f) },

                new() { Name = "bone_15", ParentName = "bone_00", LocalRestPosition = new Vector3(-0.10f, -0.05f, 0f) },
                new() { Name = "bone_16", ParentName = "bone_15", LocalRestPosition = new Vector3(0f, -0.42f, 0f) },
                new() { Name = "bone_17", ParentName = "bone_16", LocalRestPosition = new Vector3(0f, -0.40f, 0f) },
                new() { Name = "bone_18", ParentName = "bone_17", LocalRestPosition = new Vector3(0f, -0.05f, 0.12f) },
            },
        };

        var geomResult = AutoBoneMapper.Infer(generic);
        Assert.True(geomResult.IsComplete, string.Join("; ", geomResult.Diagnostics));
        Assert.Equal("bone_00", geomResult.Matches[HumanoidJoint.Hips].BoneName);
        Assert.Equal(AutoBoneMappingSource.HierarchyAndRestPose, geomResult.Matches[HumanoidJoint.Hips].Source);
        Assert.Equal("bone_04", geomResult.Matches[HumanoidJoint.Head].BoneName);
        Assert.Equal("bone_05", geomResult.Matches[HumanoidJoint.LeftUpperArm].BoneName);
        Assert.Equal("bone_08", geomResult.Matches[HumanoidJoint.RightUpperArm].BoneName);
        Assert.Equal("bone_11", geomResult.Matches[HumanoidJoint.LeftUpperLeg].BoneName);
        Assert.Equal("bone_15", geomResult.Matches[HumanoidJoint.RightUpperLeg].BoneName);
    }

    [Fact]
    public void Infer_ReportsAmbiguousAndLowConfidenceJoints_AndIsDeterministic()
    {
        // Two competing bones with identical heuristic score for Jaw -> left unmapped with AUTO_MAP_AMBIGUOUS_JOINT.
        var skel = CustomSkeletonAdapter.CreateSyntheticStylizedBiped(out _, omitLeftHand: false);
        var withAmbiguousJaw = skel.Bones.Concat(new[]
        {
            new CustomBoneDefinition { Name = "DEF-chin", ParentName = "cranium", LocalRestPosition = new Vector3(0f, -0.04f, 0.06f) },
            new CustomBoneDefinition { Name = "DEF-mandible", ParentName = "cranium", LocalRestPosition = new Vector3(0f, -0.05f, 0.05f) },
        }).ToList();
        var ambiguousInput = new CustomSkeletonInput { Name = "AmbiguousJawRig", Bones = withAmbiguousJaw };

        var r1 = AutoBoneMapper.Infer(ambiguousInput);
        var r2 = AutoBoneMapper.Infer(ambiguousInput);

        Assert.Contains(HumanoidJoint.Jaw, r1.AmbiguousJoints);
        Assert.False(r1.Matches.ContainsKey(HumanoidJoint.Jaw));
        Assert.Contains(r1.Diagnostics, d =>
            d.Code == DiagnosticCodes.AutoMapAmbiguousJoint &&
            d.Joint == HumanoidJoint.Jaw &&
            d.Severity == DiagnosticSeverity.Warning);

        // Determinism across repeated calls.
        Assert.Equal(r1.ToJson(), r2.ToJson());
        Assert.Equal(r1.ToOverride().ToJson(), r2.ToOverride().ToJson());
        Assert.Equal(r1.Diagnostics.Select(d => d.ToString()), r2.Diagnostics.Select(d => d.ToString()));

        // Low-confidence guard rejects candidates below MinimumConfidence rather than guessing.
        var strictResult = AutoBoneMapper.Infer(
            ambiguousInput,
            new AutoBoneMappingOptions { MinimumConfidence = 0.995f, UseHierarchyAndRestPoseCues = false });
        Assert.False(strictResult.IsComplete);
        Assert.Contains(strictResult.Diagnostics, d =>
            d.Code == DiagnosticCodes.AutoMapLowConfidence &&
            d.Severity == DiagnosticSeverity.Warning);
    }

    private static Skeleton LoadVrmFixtureSkeleton(string fixtureDir)
    {
        var path = Path.Combine(FindRepoRoot(), "fixtures", fixtureDir, $"{fixtureDir}.vrm");
        var model = VrmAdapter.ReadFile(path);
        Assert.True(model.IsValid, $"Failed to load fixture '{fixtureDir}'.");
        return model.Skeleton!;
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
