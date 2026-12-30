using System.Numerics;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Retarget;
using VrmSomaRetarget.Soma;
using VrmSomaRetarget.Validation;
using VrmSomaRetarget.Vrm;

namespace VrmSomaRetarget.Tests;

public sealed class RuntimeDiagnosticsTests
{
    private static Skeleton LoadFixtureSkeleton()
        => TestRigs.SkeletonFor(TestRigs.AllFixtureFiles[0]);

    private static Skeleton BuildSkeletonWithoutJoint(HumanoidJoint omitted)
    {
        var id = Quaternion.Identity;
        var all = new List<(HumanoidJoint Joint, HumanoidJoint? Parent, Vector3 LocalPos)>
        {
            (HumanoidJoint.Hips, null, new Vector3(0f, 0.90f, 0f)),
            (HumanoidJoint.Spine, HumanoidJoint.Hips, new Vector3(0f, 0.15f, 0f)),
            (HumanoidJoint.Chest, HumanoidJoint.Spine, new Vector3(0f, 0.15f, 0f)),
            (HumanoidJoint.Neck, HumanoidJoint.Chest, new Vector3(0f, 0.15f, 0f)),
            (HumanoidJoint.Head, HumanoidJoint.Neck, new Vector3(0f, 0.12f, 0f)),
            (HumanoidJoint.LeftUpperArm, HumanoidJoint.Chest, new Vector3(0.15f, 0.12f, 0f)),
            (HumanoidJoint.LeftLowerArm, HumanoidJoint.LeftUpperArm, new Vector3(0.25f, 0f, 0f)),
            (HumanoidJoint.LeftHand, HumanoidJoint.LeftLowerArm, new Vector3(0.25f, 0f, 0f)),
            (HumanoidJoint.RightUpperArm, HumanoidJoint.Chest, new Vector3(-0.15f, 0.12f, 0f)),
            (HumanoidJoint.RightLowerArm, HumanoidJoint.RightUpperArm, new Vector3(-0.25f, 0f, 0f)),
            (HumanoidJoint.RightHand, HumanoidJoint.RightLowerArm, new Vector3(-0.25f, 0f, 0f)),
            (HumanoidJoint.LeftUpperLeg, HumanoidJoint.Hips, new Vector3(0.10f, -0.05f, 0f)),
            (HumanoidJoint.LeftLowerLeg, HumanoidJoint.LeftUpperLeg, new Vector3(0f, -0.40f, 0f)),
            (HumanoidJoint.LeftFoot, HumanoidJoint.LeftLowerLeg, new Vector3(0f, -0.40f, 0f)),
            (HumanoidJoint.LeftToes, HumanoidJoint.LeftFoot, new Vector3(0f, -0.05f, 0.12f)),
            (HumanoidJoint.RightUpperLeg, HumanoidJoint.Hips, new Vector3(-0.10f, -0.05f, 0f)),
            (HumanoidJoint.RightLowerLeg, HumanoidJoint.RightUpperLeg, new Vector3(0f, -0.40f, 0f)),
            (HumanoidJoint.RightFoot, HumanoidJoint.RightLowerLeg, new Vector3(0f, -0.40f, 0f)),
            (HumanoidJoint.RightToes, HumanoidJoint.RightFoot, new Vector3(0f, -0.05f, 0.12f)),
        };

        var filtered = all.Where(entry => entry.Joint != omitted).ToList();
        var indexByJoint = new Dictionary<HumanoidJoint, int>();
        for (var i = 0; i < filtered.Count; i++)
        {
            indexByJoint[filtered[i].Joint] = i;
        }

        var defs = new JointDefinition[filtered.Count];
        for (var i = 0; i < filtered.Count; i++)
        {
            var entry = filtered[i];
            var parentIndex = entry.Parent is { } p ? indexByJoint[p] : -1;
            defs[i] = new JointDefinition(entry.Joint, parentIndex, entry.LocalPos, id);
        }

        return new Skeleton(new SkeletonDefinition("sparse-test-vrm", defs, 0, 1.65f));
    }

    private static SomaClip BuildHealthyClip(int frameCount = 16, float fps = 30f)
    {
        var soma = SomaAdapter.Skeleton;
        var restRoot = soma.RestPosition(soma.RootIndex);
        var frames = new SomaPose[frameCount];
        for (var f = 0; f < frameCount; f++)
        {
            var phase = f / (float)(frameCount - 1);
            var wave = MathF.Sin(phase * MathF.PI);
            var rotations = new Dictionary<HumanoidJoint, Quaternion>
            {
                [HumanoidJoint.Spine] = QuaternionMath.FromAxisAngleDegrees(Vector3.UnitY, 10f * wave),
                [HumanoidJoint.LeftUpperArm] = QuaternionMath.FromAxisAngleDegrees(Vector3.UnitZ, -30f * wave),
                [HumanoidJoint.RightUpperArm] = QuaternionMath.FromAxisAngleDegrees(Vector3.UnitZ, 30f * wave),
            };
            var pose = soma.PoseFromNormalizedRotations(rotations, restRoot);
            frames[f] = SomaAdapter.Encode(pose);
        }

        return new SomaClip("healthy-test", fps, frames);
    }

    [Fact]
    public void Collector_FiltersByMinimumSeverity_AndInvokesSink()
    {
        var sinkItems = new List<Diagnostic>();
        var collector = new RuntimeDiagnosticsCollector(
            minimumSeverity: DiagnosticSeverity.Warning,
            sink: sinkItems.Add,
            recordEntries: true);

        Assert.False(collector.Report(DiagnosticCodes.DroppedJoint, DiagnosticSeverity.Info, "ignored info"));
        Assert.True(collector.Report(DiagnosticCodes.RuntimeContactFailure, DiagnosticSeverity.Warning, "foot penetrated", HumanoidJoint.LeftFoot));
        Assert.True(collector.Report(DiagnosticCodes.RuntimeInvalidPose, DiagnosticSeverity.Error, "nan rotation", HumanoidJoint.Hips));

        Assert.Equal(2, collector.Count);
        Assert.Equal(2, sinkItems.Count);
        Assert.True(collector.HasWarnings);
        Assert.True(collector.HasErrors);

        collector.Clear();
        Assert.Empty(collector.Diagnostics);
        Assert.False(collector.HasWarnings);
        Assert.False(collector.HasErrors);
    }

    [Fact]
    public void MissingBone_RequiredAndOptional_ReportedOnceByCode()
    {
        var sparseSkeleton = BuildSkeletonWithoutJoint(HumanoidJoint.LeftHand);
        var profile = new CharacterRetargetProfile("sparse-hero", sparseSkeleton);
        var collector = new RuntimeDiagnosticsCollector(DiagnosticSeverity.Warning);

        var reportedFirst = profile.ValidateSkeleton(collector);
        var reportedSecond = profile.ValidateSkeleton(collector);

        Assert.Equal(1, reportedFirst);
        Assert.Equal(0, reportedSecond);

        var handDiag = Assert.Single(collector.Diagnostics);
        Assert.Equal(DiagnosticCodes.RuntimeMissingBone, handDiag.Code);
        Assert.Equal(DiagnosticSeverity.Error, handDiag.Severity);
        Assert.Equal(HumanoidJoint.LeftHand, handDiag.Joint);

        // Optional bone missing reports Warning once; Reset allows re-reporting.
        Assert.True(collector.ReportMissingBone(HumanoidJoint.LeftToes, "Unity rig"));
        Assert.False(collector.ReportMissingBone(HumanoidJoint.LeftToes, "Unity rig"));

        var toesDiag = Assert.Single(collector.Diagnostics, d => d.Joint == HumanoidJoint.LeftToes);
        Assert.Equal(DiagnosticCodes.RuntimeMissingBone, toesDiag.Code);
        Assert.Equal(DiagnosticSeverity.Warning, toesDiag.Severity);

        collector.Reset();
        Assert.True(collector.ReportMissingBone(HumanoidJoint.LeftToes, "Unity rig"));
    }

    [Fact]
    public void InvalidPose_NonFiniteAndDegenerate_RejectedWithoutMutatingBuffer()
    {
        var skeleton = LoadFixtureSkeleton();
        var buffer = new RuntimePoseBuffer(skeleton);
        var collector = new RuntimeDiagnosticsCollector(DiagnosticSeverity.Warning);

        // Seed buffer with a known valid non-rest pose.
        var validClip = BuildHealthyClip();
        var player = RuntimeClipPlayer.FromSomaClip(validClip, skeleton);
        player.Sample(0.25f, buffer);
        var beforeTime = buffer.SampleTime;
        var beforeRoot = buffer.RootTranslation;
        var beforeArm = buffer.GetLocalRotation(skeleton.IndexOf(HumanoidJoint.LeftUpperArm));

        // 1. NaN quaternion rotation.
        var nanRotations = skeleton.RestPose().LocalRotations.ToArray();
        var armIndex = skeleton.IndexOf(HumanoidJoint.LeftUpperArm);
        nanRotations[armIndex] = new Quaternion(float.NaN, 0f, 0f, 1f);
        var nanPose = new Pose(nanRotations, skeleton.RestPosition(skeleton.RootIndex));

        Assert.False(RuntimePoseBuffer.IsValidPose(nanPose));
        Assert.False(buffer.TryWriteFrom(nanPose, 0.40f, collector));

        // 2. Degenerate zero-length quaternion.
        var zeroRotations = skeleton.RestPose().LocalRotations.ToArray();
        zeroRotations[armIndex] = new Quaternion(0f, 0f, 0f, 0f);
        var zeroPose = new Pose(zeroRotations, skeleton.RestPosition(skeleton.RootIndex));

        Assert.False(RuntimePoseBuffer.IsValidPose(zeroPose));
        Assert.False(buffer.TryWriteFrom(zeroPose, 0.45f, collector));

        // 3. Non-finite root translation via TryWriteInterpolated.
        var badRootPose = new Pose(
            skeleton.RestPose().LocalRotations.ToArray(),
            new Vector3(0f, float.PositiveInfinity, 0f));
        Assert.False(buffer.TryWriteInterpolated(skeleton.RestPose(), badRootPose, 0.5f, 0.50f, collector));

        // 4. Non-finite sample time through RuntimeClipPlayer.Sample.
        Assert.False(player.Sample(float.NaN, buffer, loop: false, playbackSpeed: 1f, collector));

        // Buffer must be completely unchanged by every rejected write.
        Assert.Equal(beforeTime, buffer.SampleTime);
        Assert.Equal(beforeRoot, buffer.RootTranslation);
        Assert.Equal(beforeArm, buffer.GetLocalRotation(armIndex));

        Assert.Equal(4, collector.Count);
        Assert.All(collector.Diagnostics, d =>
        {
            Assert.Equal(DiagnosticCodes.RuntimeInvalidPose, d.Code);
            Assert.Equal(DiagnosticSeverity.Error, d.Severity);
        });
    }

    [Fact]
    public void RetargetingWarning_ForwardedFromProfileAndCrossfader()
    {
        var skeleton = LoadFixtureSkeleton();
        var collector = new RuntimeDiagnosticsCollector(DiagnosticSeverity.Warning);
        var profile = new CharacterRetargetProfile("warn-hero", skeleton)
        {
            Diagnostics = collector,
        };

        // Construct a SOMA clip with identity rotations under Absolute convention -> SOMA_TPOSE_CONVENTION_SUSPECTED.
        var soma = SomaAdapter.Skeleton;
        var identityRots = new Quaternion[SomaPose.JointCount];
        Array.Fill(identityRots, Quaternion.Identity);
        var restPositions = soma.RestPositions.ToArray();
        var warnFrame = new SomaPose(restPositions, identityRots);
        var warnClip = new SomaClip(
            "tpose-warning-clip",
            30f,
            new[] { warnFrame, warnFrame },
            rotationConvention: SomaRotationConvention.Absolute);

        profile.RegisterClip("warn", warnClip);

        var warning = Assert.Single(collector.Diagnostics, d => d.Code == DiagnosticCodes.TposeConventionSuspected);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);

        // Info-level retarget diagnostics are also forwarded when MinimumSeverity == Info.
        var infoCollector = new RuntimeDiagnosticsCollector(DiagnosticSeverity.Info);
        var crossfader = new RuntimeClipCrossfader(skeleton) { Diagnostics = infoCollector };
        var healthyPlayer = RuntimeClipPlayer.FromSomaClip(BuildHealthyClip(), skeleton);
        crossfader.Play(healthyPlayer);

        Assert.Contains(infoCollector.Diagnostics, d =>
            d.Code == DiagnosticCodes.DroppedJoint ||
            d.Code == DiagnosticCodes.FoldedJoint ||
            d.Code == DiagnosticCodes.TargetOnlyJointAtRest);
    }

    [Fact]
    public void ContactFailure_PenetrationAndElevationDetected_AndClearedByFloorClamp()
    {
        var skeleton = LoadFixtureSkeleton();
        var soma = SomaAdapter.Skeleton;
        var restRoot = soma.RestPosition(soma.RootIndex);

        // 1. Planted foot sinking -0.12 m below rest plane -> penetration failure.
        var sunkPose = SomaAdapter.Encode(
            soma.PoseFromNormalizedRotations(new Dictionary<HumanoidJoint, Quaternion>(), restRoot + new Vector3(0f, -0.12f, 0f)));
        var plantedLabels = new IReadOnlyCollection<HumanoidJoint>[]
        {
            new[] { HumanoidJoint.LeftFoot, HumanoidJoint.RightFoot },
            new[] { HumanoidJoint.LeftFoot, HumanoidJoint.RightFoot },
        };
        var sunkClip = new SomaClip("sunk-feet", 30f, new[] { sunkPose, sunkPose }, contactLabelsPerFrame: plantedLabels);

        var collector = new RuntimeDiagnosticsCollector(DiagnosticSeverity.Warning);
        var crossfader = new RuntimeClipCrossfader(skeleton) { Diagnostics = collector };
        var buffer = new RuntimePoseBuffer(skeleton);

        var rawPlayer = RuntimeClipPlayer.FromSomaClip(sunkClip, skeleton);
        crossfader.Play(rawPlayer);
        crossfader.Sample(buffer);

        Assert.Contains(collector.Diagnostics, d =>
            d.Code == DiagnosticCodes.RuntimeContactFailure &&
            d.Severity == DiagnosticSeverity.Warning &&
            d.Joint == HumanoidJoint.LeftFoot);
        Assert.Contains(collector.Diagnostics, d =>
            d.Code == DiagnosticCodes.RuntimeContactFailure &&
            d.Severity == DiagnosticSeverity.Warning &&
            d.Joint == HumanoidJoint.RightFoot);

        // 2. Enabling sole-plane floor clamp lifts the sunk clip back above the floor -> 0 contact failures.
        collector.Clear();
        var clampedPlayer = RuntimeClipPlayer.FromSomaClip(
            sunkClip,
            skeleton,
            new ContactIkOptions { Enable = false, FloorClamp = true });
        crossfader.Play(clampedPlayer);
        crossfader.Sample(buffer);

        Assert.DoesNotContain(collector.Diagnostics, d => d.Code == DiagnosticCodes.RuntimeContactFailure);

        // 3. Planted foot elevated +0.10 m above rest plane -> elevation failure via CheckPlantedContacts.
        collector.Clear();
        var liftedRotations = skeleton.RestPose().LocalRotations.ToArray();
        var liftedRoot = skeleton.RestPosition(skeleton.RootIndex) + new Vector3(0f, 0.10f, 0f);
        buffer.WriteFrom(new Pose(liftedRotations, liftedRoot), 0f);

        var ok = buffer.CheckPlantedContacts(new[] { HumanoidJoint.LeftFoot }, collector);
        Assert.False(ok);
        var elevDiag = Assert.Single(collector.Diagnostics);
        Assert.Equal(DiagnosticCodes.RuntimeContactFailure, elevDiag.Code);
        Assert.Equal(DiagnosticSeverity.Warning, elevDiag.Severity);
        Assert.Equal(HumanoidJoint.LeftFoot, elevDiag.Joint);
    }

    [Fact]
    public void HealthyPath_WithAttachedDiagnosticsCollector_AllocatesZeroBytesPerSample()
    {
        var skeleton = LoadFixtureSkeleton();
        var clipA = BuildHealthyClip(frameCount: 20);
        var clipB = BuildHealthyClip(frameCount: 20);

        var collector = new RuntimeDiagnosticsCollector(DiagnosticSeverity.Warning);
        var profile = new CharacterRetargetProfile("alloc-hero", skeleton)
        {
            Diagnostics = collector,
        };
        profile.RegisterClip("a", clipA);
        profile.RegisterClip("b", clipB);

        var crossfader = profile.CreateCrossfader();
        var buffer = profile.CreatePoseBuffer();
        crossfader.PlayClip(profile, "a", loop: true);
        crossfader.CrossfadeToClip(profile, "b", durationSeconds: 2.0f, loop: true);

        // Clear bind-time transfer diagnostics (e.g., Jaw dropped on rigs without Jaw)
        // before measuring per-frame playback allocations and diagnostics.
        collector.Clear();

        // Warm up Tier-0/Tier-1 JIT and verify healthy per-frame playback emits 0 diagnostics.
        for (var w = 0; w < 64; w++)
        {
            crossfader.Advance(0.001f, buffer);
            Assert.True(buffer.TryValidate(collector));
            Assert.True(buffer.CheckSoleFloorPenetration(collector));
        }

        Assert.Empty(collector.Diagnostics);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 60; i++)
        {
            crossfader.Advance(0.016f, buffer);
            _ = buffer.TryValidate(collector);
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, allocated);
        Assert.Empty(collector.Diagnostics);
    }
}
