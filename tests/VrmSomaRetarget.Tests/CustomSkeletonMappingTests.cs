using System.Numerics;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Custom;
using VrmSomaRetarget.Retarget;
using VrmSomaRetarget.Soma;
using VrmSomaRetarget.Vrm;
using Xunit;

namespace VrmSomaRetarget.Tests;

public sealed class CustomSkeletonMappingTests
{
    [Fact]
    public void CommittedSyntheticFixture_Validates_RoundTripsJson_AndRetargetsToVrmAndSoma()
    {
        var repoRoot = FindRepoRoot();
        var mappingPath = Path.Combine(repoRoot, "fixtures", "custom", "synthetic-stylized-biped.mapping.json");
        var clipPath = Path.Combine(repoRoot, "fixtures", "custom", "synthetic-stylized-biped.clip.json");

        var mapping = CustomSkeletonMapping.ReadFile(mappingPath, out var mapDiags);
        Assert.NotNull(mapping);
        Assert.Empty(mapDiags);
        Assert.Equal(CustomSkeletonMapping.CurrentSchemaVersion, mapping!.SchemaVersion);
        Assert.Equal(18, mapping.BoneToJoint.Count);
        Assert.Contains(HumanoidJoint.LeftHand, mapping.ExplicitlyAbsentJoints);

        // Deterministic JSON serialization round-trip.
        var reserialized = mapping.ToJson();
        var reparsed = CustomSkeletonMapping.FromJson(reserialized, out var reparseDiags);
        Assert.NotNull(reparsed);
        Assert.Empty(reparseDiags);
        Assert.Equal(reserialized, reparsed!.ToJson());

        var clip = CustomSkeletonClip.FromJson(File.ReadAllText(clipPath), out var clipDiags);
        Assert.NotNull(clip);
        Assert.Empty(clipDiags);
        Assert.Equal(20, clip!.Skeleton.Bones.Count);
        Assert.Equal(3, clip.Frames.Count);

        // Validate mapping against the non-VRM partial skeleton.
        var validation = mapping.Validate(clip.Skeleton);
        Assert.True(validation.IsValid, string.Join("; ", validation.Diagnostics));
        Assert.Equal(18, validation.MappedBones.Count);
        Assert.Empty(validation.MissingRequiredJoints);
        Assert.Empty(validation.MissingSourceBones);
        Assert.Empty(validation.DuplicateJointTargets);
        Assert.Contains(HumanoidJoint.LeftHand, validation.ExplicitlyAbsentJoints);
        Assert.Contains("rig_origin", validation.UnmappedSourceBones);
        Assert.Contains("torso_helper", validation.UnmappedSourceBones);
        Assert.Contains(validation.Diagnostics, d =>
            d.Code == DiagnosticCodes.CustomExplicitlyAbsentBone &&
            d.Joint == HumanoidJoint.LeftHand &&
            d.Severity == DiagnosticSeverity.Info);

        // Build canonical rig and verify rest pose round-trip.
        var rig = CustomSkeletonAdapter.BuildRig(clip.Skeleton, mapping);
        Assert.True(rig.IsValid, string.Join("; ", rig.Diagnostics));
        Assert.NotNull(rig.Skeleton);
        Assert.Equal(18, rig.Skeleton!.Count);
        Assert.False(rig.Skeleton.Has(HumanoidJoint.LeftHand));

        var restDecoded = CustomSkeletonAdapter.DecodePose(rig, clip.Frames[0], out var restDiags);
        Assert.Empty(restDiags);
        var restExpected = rig.Skeleton.RestPose();
        Assert.True(Vector3.Distance(restExpected.RootTranslation, restDecoded.RootTranslation) < 1e-5f);
        for (var i = 0; i < rig.Skeleton.Count; i++)
        {
            Assert.True(QuaternionMath.AngleBetweenDegrees(restExpected.LocalRotations[i], restDecoded.LocalRotations[i]) < 1e-4);
        }

        // Verify frame 1 composes unmapped intermediate 'torso_helper' (+10 deg Y) into Chest delta.
        var posed = CustomSkeletonAdapter.DecodePose(rig, clip.Frames[1], out var poseDiags);
        Assert.Empty(poseDiags);
        var worldDeltas = rig.Skeleton.WorldDeltas(posed);
        var spineIdx = rig.Skeleton.IndexOf(HumanoidJoint.Spine);
        var chestIdx = rig.Skeleton.IndexOf(HumanoidJoint.Chest);
        var spineToChest = QuaternionMath.Multiply(QuaternionMath.Conjugate(worldDeltas[spineIdx]), worldDeltas[chestIdx]);
        var expectedHelper = QuaternionMath.FromAxisAngleDegrees(Vector3.UnitY, 10f);
        Assert.True(QuaternionMath.AngleBetweenDegrees(expectedHelper, spineToChest) < 0.05);

        // Transfer clip onto real VRM fixture (humanis-default) and SOMA-30 skeleton.
        var vrm = LoadVrmFixtureSkeleton("humanis-default");
        var vrmPoses = CustomSkeletonAdapter.RetargetClip(rig, clip, vrm, out var vrmClipDiags);
        Assert.Equal(3, vrmPoses.Count);
        Assert.Contains(vrmClipDiags, d => d.Code == DiagnosticCodes.TargetOnlyJointAtRest && d.Joint == HumanoidJoint.LeftHand);

        // Left upper arm raised +45 deg around Z transfers faithfully onto VRM.
        var srcLeftArmDelta = worldDeltas[rig.Skeleton.IndexOf(HumanoidJoint.LeftUpperArm)];
        var vrmLeftArmDelta = vrm.WorldDeltas(vrmPoses[1])[vrm.IndexOf(HumanoidJoint.LeftUpperArm)];
        Assert.True(QuaternionMath.AngleBetweenDegrees(srcLeftArmDelta, vrmLeftArmDelta) < 0.05);

        // Target-only absent LeftHand stays at rest relative to LeftLowerArm on VRM.
        var vrmLeftHandIdx = vrm.IndexOf(HumanoidJoint.LeftHand);
        Assert.True(QuaternionMath.AngleBetweenDegrees(vrm.RestLocalRotation(vrmLeftHandIdx), vrmPoses[1].LocalRotations[vrmLeftHandIdx]) < 1e-4);

        // Also transfers onto SOMA-30 cleanly.
        var somaTransfer = CustomSkeletonAdapter.RetargetPose(rig, clip.Frames[1], SomaAdapter.Skeleton);
        Assert.Equal(SomaAdapter.Skeleton.Count, somaTransfer.Pose.JointCount);
        Assert.True(somaTransfer.RootScale > 0.5f && somaTransfer.RootScale < 2.0f);
    }

    [Fact]
    public void Validation_ReportsMissingRequired_MissingSourceBone_Duplicates_AndForbiddenAbsentHips()
    {
        var skeleton = CustomSkeletonAdapter.CreateSyntheticStylizedBiped(out var validMapping, omitLeftHand: true);

        // 1. Missing required bone NOT declared absent -> CUSTOM_MISSING_REQUIRED_BONE.
        var undeclaredAbsent = new CustomSkeletonMapping
        {
            Name = "UndeclaredMissingHand",
            BoneToJoint = validMapping.BoneToJoint,
            ExplicitlyAbsentJoints = Array.Empty<HumanoidJoint>(),
        };
        var resMissingReq = undeclaredAbsent.Validate(skeleton);
        Assert.False(resMissingReq.IsValid);
        Assert.Contains(HumanoidJoint.LeftHand, resMissingReq.MissingRequiredJoints);
        Assert.Contains(resMissingReq.Diagnostics, d =>
            d.Code == DiagnosticCodes.CustomMissingRequiredBone &&
            d.Joint == HumanoidJoint.LeftHand &&
            d.Severity == DiagnosticSeverity.Error);

        // 2. Declaring Hips explicitly absent is still rejected (Hips is always required as root).
        var withoutHips = new Dictionary<string, HumanoidJoint>(validMapping.BoneToJoint);
        withoutHips.Remove("pelvis_root");
        var absentHips = new CustomSkeletonMapping
        {
            Name = "AbsentHips",
            BoneToJoint = withoutHips,
            ExplicitlyAbsentJoints = new[] { HumanoidJoint.Hips, HumanoidJoint.LeftHand },
        };
        var resAbsentHips = absentHips.Validate(skeleton);
        Assert.False(resAbsentHips.IsValid);
        Assert.Contains(HumanoidJoint.Hips, resAbsentHips.MissingRequiredJoints);
        Assert.Contains(resAbsentHips.Diagnostics, d =>
            d.Code == DiagnosticCodes.CustomMissingRequiredBone &&
            d.Joint == HumanoidJoint.Hips);

        // 3. Mapped bone absent from skeleton -> CUSTOM_MAPPED_BONE_NOT_FOUND.
        var nonexistentBoneMap = new Dictionary<string, HumanoidJoint>(validMapping.BoneToJoint)
        {
            ["ghost_hand_bone"] = HumanoidJoint.LeftHand,
        };
        var resMissingBone = new CustomSkeletonMapping
        {
            Name = "GhostBone",
            BoneToJoint = nonexistentBoneMap,
            ExplicitlyAbsentJoints = new[] { HumanoidJoint.UpperChest, HumanoidJoint.LeftToes, HumanoidJoint.RightToes },
        }.Validate(skeleton);
        Assert.False(resMissingBone.IsValid);
        Assert.Contains("ghost_hand_bone", resMissingBone.MissingSourceBones);
        Assert.Contains(resMissingBone.Diagnostics, d =>
            d.Code == DiagnosticCodes.CustomMappedBoneNotFound &&
            d.Joint == HumanoidJoint.LeftHand);

        // 4. Duplicate canonical joint target -> CUSTOM_DUPLICATE_JOINT_MAPPING.
        var duplicateMap = new Dictionary<string, HumanoidJoint>(validMapping.BoneToJoint)
        {
            ["torso_helper"] = HumanoidJoint.Chest, // torso_mid already maps to Chest
        };
        var resDup = new CustomSkeletonMapping
        {
            Name = "DuplicateChest",
            BoneToJoint = duplicateMap,
            ExplicitlyAbsentJoints = validMapping.ExplicitlyAbsentJoints,
        }.Validate(skeleton);
        Assert.False(resDup.IsValid);
        Assert.Contains(HumanoidJoint.Chest, resDup.DuplicateJointTargets);
        Assert.Contains(resDup.Diagnostics, d =>
            d.Code == DiagnosticCodes.CustomDuplicateJointMapping &&
            d.Joint == HumanoidJoint.Chest);

        // 5. Same joint both mapped AND in ExplicitlyAbsentJoints -> CUSTOM_DUPLICATE_JOINT_MAPPING.
        var conflictAbsent = new CustomSkeletonMapping
        {
            Name = "ConflictAbsent",
            BoneToJoint = validMapping.BoneToJoint,
            ExplicitlyAbsentJoints = new[] { HumanoidJoint.LeftHand, HumanoidJoint.Head },
        }.Validate(skeleton);
        Assert.False(conflictAbsent.IsValid);
        Assert.Contains(HumanoidJoint.Head, conflictAbsent.DuplicateJointTargets);
        Assert.Contains(conflictAbsent.Diagnostics, d =>
            d.Code == DiagnosticCodes.CustomDuplicateJointMapping &&
            d.Joint == HumanoidJoint.Head);
    }

    [Fact]
    public void MappingJson_RejectsMalformedJson_UnsupportedSchemaVersion_UnknownJoint_AndDuplicates()
    {
        // Malformed JSON
        var bad1 = CustomSkeletonMapping.FromJson("{ not json", out var d1);
        Assert.Null(bad1);
        Assert.Contains(d1, d => d.Code == DiagnosticCodes.CustomMalformedJson && d.Severity == DiagnosticSeverity.Error);

        // Unsupported schemaVersion
        var bad2 = CustomSkeletonMapping.FromJson(
            """{"schemaVersion":"custom-skeleton-mapping/99","bones":{"pelvis":"hips"}}""",
            out var d2);
        Assert.Null(bad2);
        Assert.Contains(d2, d => d.Code == DiagnosticCodes.CustomUnsupportedSchemaVersion && d.Severity == DiagnosticSeverity.Error);

        // Unknown canonical joint name
        var bad3 = CustomSkeletonMapping.FromJson(
            """{"schemaVersion":"custom-skeleton-mapping/1","bones":{"pelvis":"notARealJoint"}}""",
            out var d3);
        Assert.Null(bad3);
        Assert.Contains(d3, d => d.Code == DiagnosticCodes.CustomUnknownJointName && d.Severity == DiagnosticSeverity.Error);

        // Duplicate target joint across two bones
        var bad4 = CustomSkeletonMapping.FromJson(
            """{"schemaVersion":"custom-skeleton-mapping/1","bones":{"pelvis":"hips","root2":"Hips"}}""",
            out var d4);
        Assert.Null(bad4);
        Assert.Contains(d4, d => d.Code == DiagnosticCodes.CustomDuplicateJointMapping && d.Joint == HumanoidJoint.Hips);
    }

    [Fact]
    public void Adapter_HandlesNonFinitePose_APoseNormalization_UnitsAndCoordinates_AndIsDeterministic()
    {
        var fullSkeleton = CustomSkeletonAdapter.CreateSyntheticStylizedBiped(out var fullMapping, omitLeftHand: false);
        var rig = CustomSkeletonAdapter.BuildRig(fullSkeleton, fullMapping);
        Assert.True(rig.IsValid);

        // 1. Non-finite rotation and hips translation return rest pose + CUSTOM_NON_FINITE_POSE without crashing.
        var badRotPose = CustomSkeletonAdapter.DecodePose(
            rig,
            new CustomSkeletonPose
            {
                LocalRotations = new Dictionary<string, Quaternion> { ["l_bicep"] = new Quaternion(0f, 0f, 0f, 0f) },
            },
            out var badRotDiags);
        Assert.Contains(badRotDiags, d => d.Code == DiagnosticCodes.CustomNonFinitePose && d.Severity == DiagnosticSeverity.Error);
        Assert.Equal(rig.Skeleton!.RestPose().RootTranslation, badRotPose.RootTranslation);

        var badRootPose = CustomSkeletonAdapter.DecodePose(
            rig,
            new CustomSkeletonPose { HipsTranslation = new Vector3(float.NaN, 0.92f, 0f) },
            out var badRootDiags);
        Assert.Contains(badRootDiags, d => d.Code == DiagnosticCodes.CustomNonFinitePose && d.Joint == HumanoidJoint.Hips);
        Assert.Equal(rig.Skeleton.RestPose().RootTranslation, badRootPose.RootTranslation);

        // 2. A-pose limb rest normalization (left arm lowered 40 deg) emits CUSTOM_REST_POSE_NORMALIZED and aligns to +X.
        var aPoseBones = fullSkeleton.Bones.Select(b =>
            b.Name == "l_bicep"
                ? new CustomBoneDefinition
                {
                    Name = b.Name,
                    ParentName = b.ParentName,
                    LocalRestPosition = b.LocalRestPosition,
                    LocalRestRotation = QuaternionMath.FromAxisAngleDegrees(Vector3.UnitZ, -40f),
                }
                : b).ToList();
        var aPoseRig = CustomSkeletonAdapter.BuildRig(
            new CustomSkeletonInput { Name = "APoseCustom", Bones = aPoseBones },
            fullMapping);
        Assert.True(aPoseRig.IsValid);
        Assert.Contains(aPoseRig.Diagnostics, d =>
            d.Code == DiagnosticCodes.CustomRestPoseNormalized &&
            d.Joint == HumanoidJoint.LeftUpperArm &&
            d.Severity == DiagnosticSeverity.Warning);

        var armDir = Vector3.Normalize(
            aPoseRig.Skeleton!.RestPosition(aPoseRig.Skeleton.IndexOf(HumanoidJoint.LeftLowerArm)) -
            aPoseRig.Skeleton.RestPosition(aPoseRig.Skeleton.IndexOf(HumanoidJoint.LeftUpperArm)));
        Assert.True(Vector3.Dot(armDir, Vector3.UnitX) > 0.9999f);

        // 3. Centimetre unit scale + LeftHandedYUpZForward coordinate conversion + InPlace root motion.
        var cmLhBones = fullSkeleton.Bones.Select(b => new CustomBoneDefinition
        {
            Name = b.Name,
            ParentName = b.ParentName,
            LocalRestPosition = new Vector3(-b.LocalRestPosition.X * 100f, b.LocalRestPosition.Y * 100f, b.LocalRestPosition.Z * 100f),
            LocalRestRotation = new Quaternion(b.LocalRestRotation.X, -b.LocalRestRotation.Y, -b.LocalRestRotation.Z, b.LocalRestRotation.W),
        }).ToList();
        var cmLhMapping = new CustomSkeletonMapping
        {
            Name = "CmLeftHanded",
            UnitScale = 0.01f,
            CoordinateSpace = CustomCoordinateSpace.LeftHandedYUpZForward,
            BoneToJoint = fullMapping.BoneToJoint,
            ExplicitlyAbsentJoints = fullMapping.ExplicitlyAbsentJoints,
        };
        var cmLhRig = CustomSkeletonAdapter.BuildRig(
            new CustomSkeletonInput { Name = "CmLhBiped", Bones = cmLhBones },
            cmLhMapping);
        Assert.True(cmLhRig.IsValid);
        Assert.True(MathF.Abs(cmLhRig.Skeleton!.HipHeight - 0.92f) < 1e-4f);

        var inPlacePose = CustomSkeletonAdapter.DecodePose(
            cmLhRig,
            new CustomSkeletonPose
            {
                HipsTranslation = new Vector3(30f, 96f, 80f),
                RootMotionMode = CustomRootMotionMode.InPlace,
            },
            out var inPlaceDiags);
        Assert.Empty(inPlaceDiags);
        Assert.True(MathF.Abs(inPlacePose.RootTranslation.X - 0f) < 1e-5f);
        Assert.True(MathF.Abs(inPlacePose.RootTranslation.Y - 0.96f) < 1e-5f);
        Assert.True(MathF.Abs(inPlacePose.RootTranslation.Z - 0f) < 1e-5f);

        // 4. Determinism across repeated builds and decodes.
        var poseInput = new CustomSkeletonPose
        {
            HipsTranslation = new Vector3(0.03f, 0.94f, 0.11f),
            LocalRotations = new Dictionary<string, Quaternion>
            {
                ["l_bicep"] = QuaternionMath.FromAxisAngleDegrees(Vector3.UnitZ, 35f),
                ["r_thigh"] = QuaternionMath.FromAxisAngleDegrees(Vector3.UnitX, -20f),
            },
        };
        var run1 = CustomSkeletonAdapter.DecodePose(rig, poseInput, out _);
        var run2 = CustomSkeletonAdapter.DecodePose(rig, poseInput, out _);
        Assert.Equal(run1.RootTranslation, run2.RootTranslation);
        for (var i = 0; i < rig.Skeleton.Count; i++)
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
