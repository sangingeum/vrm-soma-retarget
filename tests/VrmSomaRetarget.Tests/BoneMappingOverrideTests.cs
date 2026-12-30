using System.Numerics;
using VrmSomaRetarget.Bvh;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Custom;
using VrmSomaRetarget.Mapping;
using VrmSomaRetarget.Mixamo;
using VrmSomaRetarget.Retarget;
using VrmSomaRetarget.Soma;
using VrmSomaRetarget.Vrm;
using Xunit;

namespace VrmSomaRetarget.Tests;

public sealed class BoneMappingOverrideTests
{
    [Fact]
    public void Apply_ReplacesAddsMarksAbsent_ReassignsWrongAutoClaim_AndRoundTripsJson()
    {
        var baseMap = new Dictionary<HumanoidJoint, string>
        {
            [HumanoidJoint.Hips] = "Root",
            [HumanoidJoint.LeftShoulder] = "Arm_L_Renamed", // wrong automatic mapping!
            [HumanoidJoint.LeftUpperArm] = "WrongUpperArm",
            [HumanoidJoint.LeftToes] = "AutoToes_L",
        };
        var available = new[] { "Root", "Arm_L_Renamed", "WrongUpperArm", "AutoToes_L", "AddedNeck" };

        var overrideSet = new BoneMappingOverride
        {
            Name = "RecoverArmsAndAddNeck",
            Overrides = new Dictionary<string, HumanoidJoint>
            {
                ["Arm_L_Renamed"] = HumanoidJoint.LeftUpperArm, // replaces WrongUpperArm & releases wrong LeftShoulder claim
                ["AddedNeck"] = HumanoidJoint.Neck,             // adds unmapped joint
            },
            AbsentJoints = new[] { HumanoidJoint.LeftToes },    // removes automatic LeftToes
        };

        // JSON serialization round-trip with version field.
        var json = overrideSet.ToJson();
        Assert.Contains(BoneMappingOverride.CurrentSchemaVersion, json, StringComparison.Ordinal);
        var reparsed = BoneMappingOverride.FromJson(json, out var jsonDiags);
        Assert.NotNull(reparsed);
        Assert.Empty(jsonDiags);
        Assert.Equal(json, reparsed!.ToJson());

        var resolved = reparsed.Apply(baseMap, available, out var applied, out var diags);

        Assert.DoesNotContain(diags, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal(3, applied.Count);
        Assert.Equal(3, diags.Count(d => d.Code == DiagnosticCodes.MappingOverrideApplied));

        // LeftUpperArm replaced; wrong automatic LeftShoulder claim on Arm_L_Renamed released.
        Assert.Equal("Arm_L_Renamed", resolved[HumanoidJoint.LeftUpperArm]);
        Assert.False(resolved.ContainsKey(HumanoidJoint.LeftShoulder));
        Assert.Contains(applied, a =>
            a.Joint == HumanoidJoint.LeftUpperArm &&
            a.Action == BoneMappingOverrideAction.Replace &&
            a.PreviousBoneName == "WrongUpperArm" &&
            a.BoneName == "Arm_L_Renamed");

        // Neck added.
        Assert.Equal("AddedNeck", resolved[HumanoidJoint.Neck]);
        Assert.Contains(applied, a =>
            a.Joint == HumanoidJoint.Neck &&
            a.Action == BoneMappingOverrideAction.Add &&
            a.PreviousBoneName is null &&
            a.BoneName == "AddedNeck");

        // LeftToes marked absent and removed.
        Assert.False(resolved.ContainsKey(HumanoidJoint.LeftToes));
        Assert.Contains(applied, a =>
            a.Joint == HumanoidJoint.LeftToes &&
            a.Action == BoneMappingOverrideAction.MarkAbsent &&
            a.PreviousBoneName == "AutoToes_L" &&
            a.BoneName is null);
    }

    [Fact]
    public void MixamoAdapter_RecoversRenamedBone_AndHonorsMarkAbsentOverride()
    {
        var baseSkeleton = MixamoAdapter.CreateDefaultSyntheticSkeleton(includeFingers: false);

        // Rename mixamorig:LeftArm -> Custom_Arm_L and remove mixamorig:LeftHand.
        var renamedBones = baseSkeleton.Bones
            .Where(b => b.Name != "mixamorig:LeftHand")
            .Select(b => new MixamoBoneDefinition
            {
                Name = b.Name == "mixamorig:LeftArm" ? "Custom_Arm_L" : b.Name,
                ParentName = b.ParentName == "mixamorig:LeftArm" ? "Custom_Arm_L" : b.ParentName,
                LocalRestPosition = b.LocalRestPosition,
                LocalRestRotation = b.LocalRestRotation,
            })
            .ToList();

        var brokenInput = new MixamoSkeletonInput
        {
            Name = "RenamedMixamo",
            Bones = renamedBones,
        };

        // Without override, automatic mapping fails with missing LeftUpperArm and LeftHand.
        var brokenRig = MixamoAdapter.BuildRig(brokenInput);
        Assert.False(brokenRig.IsValid);
        Assert.Contains(brokenRig.Diagnostics, d => d.Code == DiagnosticCodes.MixamoMissingRequiredBone && d.Joint == HumanoidJoint.LeftUpperArm);

        // With manual override, the rig recovers cleanly and transfers poses onto VRM.
        var recovery = new BoneMappingOverride
        {
            Name = "MixamoArmRecovery",
            Overrides = new Dictionary<string, HumanoidJoint> { ["Custom_Arm_L"] = HumanoidJoint.LeftUpperArm },
            AbsentJoints = new[] { HumanoidJoint.LeftHand },
        };

        var recoveredRig = MixamoAdapter.BuildRig(brokenInput, recovery);
        Assert.True(recoveredRig.IsValid, string.Join("; ", recoveredRig.Diagnostics));
        Assert.Equal("Custom_Arm_L", recoveredRig.MappedBones[HumanoidJoint.LeftUpperArm]);
        Assert.False(recoveredRig.Skeleton!.Has(HumanoidJoint.LeftHand));
        Assert.Contains(recoveredRig.Diagnostics, d => d.Code == DiagnosticCodes.MappingOverrideApplied && d.Joint == HumanoidJoint.LeftUpperArm);
        Assert.Contains(recoveredRig.Diagnostics, d => d.Code == DiagnosticCodes.MappingOverrideApplied && d.Joint == HumanoidJoint.LeftHand);

        // Posing Custom_Arm_L transfers accurately onto VRM fixture.
        var vrm = LoadVrmFixtureSkeleton("humanis-default");
        var pose = new MixamoPose
        {
            LocalRotations = new Dictionary<string, Quaternion>
            {
                ["Custom_Arm_L"] = QuaternionMath.FromAxisAngleDegrees(Vector3.UnitZ, 45f),
            },
        };
        var transfer = MixamoAdapter.RetargetPose(recoveredRig, pose, vrm);
        var srcDelta = recoveredRig.Skeleton.WorldDeltas(MixamoAdapter.DecodePose(recoveredRig, pose, out _))[recoveredRig.Skeleton.IndexOf(HumanoidJoint.LeftUpperArm)];
        var vrmDelta = vrm.WorldDeltas(transfer.Pose)[vrm.IndexOf(HumanoidJoint.LeftUpperArm)];
        Assert.True(QuaternionMath.AngleBetweenDegrees(srcDelta, vrmDelta) < 0.05);
    }

    [Fact]
    public void BvhReader_RecoversRenamedBone_AndMarksOptionalJointAbsent()
    {
        var bvhPath = Path.Combine(FindRepoRoot(), "fixtures", "bvh", "synthetic-humanoid-walk.bvh");
        var originalText = File.ReadAllText(bvhPath);
        var originalDoc = BvhReader.Parse(originalText, "orig");
        var originalClip = BvhReader.ToCanonical(originalDoc);
        Assert.True(originalClip.IsValid);

        // Rename LeftUpLeg -> CustomThigh_L so automatic BVH mapping fails.
        var brokenText = originalText.Replace("JOINT LeftUpLeg", "JOINT CustomThigh_L", StringComparison.Ordinal);
        var brokenDoc = BvhReader.Parse(brokenText, "renamed-bvh");
        Assert.True(brokenDoc.IsValid);
        var brokenClip = BvhReader.ToCanonical(brokenDoc);
        Assert.False(brokenClip.IsValid);
        Assert.Contains(brokenClip.Diagnostics, d => d.Code == DiagnosticCodes.BvhMissingRequiredBone && d.Joint == HumanoidJoint.LeftUpperLeg);

        // Recover with BoneMappingOverride and also mark LeftToes intentionally absent.
        var ov = new BoneMappingOverride
        {
            Name = "BvhThighRecovery",
            Overrides = new Dictionary<string, HumanoidJoint> { ["CustomThigh_L"] = HumanoidJoint.LeftUpperLeg },
            AbsentJoints = new[] { HumanoidJoint.LeftToes },
        };
        var recoveredClip = BvhReader.ToCanonical(brokenDoc, new BvhConvertOptions { MappingOverride = ov });
        Assert.True(recoveredClip.IsValid, string.Join("; ", recoveredClip.Diagnostics));
        Assert.Equal("CustomThigh_L", recoveredClip.MappedJoints[HumanoidJoint.LeftUpperLeg]);
        Assert.False(recoveredClip.Skeleton!.Has(HumanoidJoint.LeftToes));
        Assert.Contains(recoveredClip.Diagnostics, d => d.Code == DiagnosticCodes.MappingOverrideApplied && d.Joint == HumanoidJoint.LeftUpperLeg);
        Assert.Contains(recoveredClip.Diagnostics, d => d.Code == DiagnosticCodes.MappingOverrideApplied && d.Joint == HumanoidJoint.LeftToes);

        // Recovered LeftUpperLeg pose matches the original BVH clip identically.
        var origIdx = originalClip.Skeleton!.IndexOf(HumanoidJoint.LeftUpperLeg);
        var recIdx = recoveredClip.Skeleton.IndexOf(HumanoidJoint.LeftUpperLeg);
        for (var f = 0; f < originalClip.Poses.Count; f++)
        {
            var err = QuaternionMath.AngleBetweenDegrees(originalClip.Poses[f].LocalRotations[origIdx], recoveredClip.Poses[f].LocalRotations[recIdx]);
            Assert.True(err < 1e-4, $"Frame {f} LeftUpperLeg diff {err} deg");
        }
    }

    [Fact]
    public void VrmAdapter_AppliesOverrideOnRealVrmFixture_AndRejectsMissingNodeName()
    {
        var vrmPath = Path.Combine(FindRepoRoot(), "fixtures", "humanis-default", "humanis-default.vrm");

        // Mark UpperChest and LeftToes intentionally absent on a real VRM 1.0 fixture.
        var ov = new BoneMappingOverride
        {
            Name = "StripUpperChestAndToes",
            AbsentJoints = new[] { HumanoidJoint.UpperChest, HumanoidJoint.LeftToes },
        };

        var model = VrmAdapter.ReadFile(vrmPath, ov);
        Assert.True(model.IsValid, string.Join("; ", model.Diagnostics));
        Assert.False(model.Skeleton!.Has(HumanoidJoint.UpperChest));
        Assert.False(model.Skeleton.Has(HumanoidJoint.LeftToes));
        Assert.Contains(model.Diagnostics, d => d.Code == DiagnosticCodes.MappingOverrideApplied && d.Joint == HumanoidJoint.UpperChest);
        Assert.Contains(model.Diagnostics, d => d.Code == DiagnosticCodes.MappingOverrideApplied && d.Joint == HumanoidJoint.LeftToes);

        // Retargeting from SOMA onto the overridden VRM skeleton succeeds cleanly (folds Spine2 into Chest).
        var transfer = RetargetCore.Transfer(SomaAdapter.Skeleton.RestPose(), SomaAdapter.Skeleton, model.Skeleton);
        Assert.Equal(model.Skeleton.Count, transfer.Pose.JointCount);

        // Override referencing a nonexistent glTF node name is rejected with MAPPING_OVERRIDE_BONE_NOT_FOUND.
        var badOv = new BoneMappingOverride
        {
            Overrides = new Dictionary<string, HumanoidJoint> { ["NonExistent_Gltf_Node"] = HumanoidJoint.Head },
        };
        var invalidModel = VrmAdapter.ReadFile(vrmPath, badOv);
        Assert.False(invalidModel.IsValid);
        Assert.Contains(invalidModel.Diagnostics, d =>
            d.Code == DiagnosticCodes.MappingOverrideBoneNotFound &&
            d.Joint == HumanoidJoint.Head &&
            d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void CustomSkeletonAdapter_AppliesOverrideLayer_AndRejectsConflictsAndMalformedJson()
    {
        var skeleton = CustomSkeletonAdapter.CreateSyntheticStylizedBiped(out var mapping, omitLeftHand: false);

        // Override replaces Chest with torso_helper and marks RightHand intentionally absent.
        var ov = new BoneMappingOverride
        {
            Name = "UseTorsoHelperAsChest",
            Overrides = new Dictionary<string, HumanoidJoint> { ["torso_helper"] = HumanoidJoint.Chest },
            AbsentJoints = new[] { HumanoidJoint.RightHand },
        };

        var rig = CustomSkeletonAdapter.BuildRig(skeleton, mapping, ov);
        Assert.True(rig.IsValid, string.Join("; ", rig.Diagnostics));
        Assert.Equal("torso_helper", rig.MappedBones[HumanoidJoint.Chest]);
        Assert.False(rig.Skeleton!.Has(HumanoidJoint.RightHand));
        Assert.Contains(rig.Diagnostics, d => d.Code == DiagnosticCodes.MappingOverrideApplied && d.Joint == HumanoidJoint.Chest);
        Assert.Contains(rig.Diagnostics, d => d.Code == DiagnosticCodes.MappingOverrideApplied && d.Joint == HumanoidJoint.RightHand);

        // Determinism: repeated runs produce identical diagnostics and skeleton rest rotations.
        var rig2 = CustomSkeletonAdapter.BuildRig(skeleton, mapping, ov);
        Assert.Equal(rig.Diagnostics.Select(d => d.ToString()), rig2.Diagnostics.Select(d => d.ToString()));
        for (var i = 0; i < rig.Skeleton.Count; i++)
        {
            Assert.Equal(rig.Skeleton.RestLocalRotation(i), rig2.Skeleton!.RestLocalRotation(i));
            Assert.Equal(rig.Skeleton.RestLocalPosition(i), rig2.Skeleton.RestLocalPosition(i));
        }

        // Reject malformed JSON, unsupported schemaVersion, unknown joint, duplicate target, conflict with absent, and absent Hips.
        Assert.Null(BoneMappingOverride.FromJson("{ bad", out var dMalformed));
        Assert.Contains(dMalformed, d => d.Code == DiagnosticCodes.MappingOverrideMalformedJson);

        Assert.Null(BoneMappingOverride.FromJson("""{"schemaVersion":"bone-mapping-override/99"}""", out var dVer));
        Assert.Contains(dVer, d => d.Code == DiagnosticCodes.MappingOverrideUnsupportedSchemaVersion);

        Assert.Null(BoneMappingOverride.FromJson("""{"schemaVersion":"bone-mapping-override/1","overrides":{"b1":"notAJoint"}}""", out var dUnknown));
        Assert.Contains(dUnknown, d => d.Code == DiagnosticCodes.MappingOverrideUnknownJoint);

        Assert.Null(BoneMappingOverride.FromJson("""{"schemaVersion":"bone-mapping-override/1","overrides":{"b1":"head","b2":"Head"}}""", out var dDup));
        Assert.Contains(dDup, d => d.Code == DiagnosticCodes.MappingOverrideConflict && d.Joint == HumanoidJoint.Head);

        Assert.Null(BoneMappingOverride.FromJson("""{"schemaVersion":"bone-mapping-override/1","overrides":{"b1":"head"},"absent":["head"]}""", out var dBoth));
        Assert.Contains(dBoth, d => d.Code == DiagnosticCodes.MappingOverrideConflict && d.Joint == HumanoidJoint.Head);

        Assert.Null(BoneMappingOverride.FromJson("""{"schemaVersion":"bone-mapping-override/1","absent":["hips"]}""", out var dHips));
        Assert.Contains(dHips, d => d.Code == DiagnosticCodes.MappingOverrideConflict && d.Joint == HumanoidJoint.Hips);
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
