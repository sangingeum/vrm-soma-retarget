using System.Numerics;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Clips;
using VrmSomaRetarget.Collision;
using VrmSomaRetarget.Retarget;
using VrmSomaRetarget.Soma;
using VrmSomaRetarget.Vrm;
using Xunit;
using Xunit.Abstractions;

namespace VrmSomaRetarget.Tests;

public sealed class CollisionAwarenessTests
{
    private readonly ITestOutputHelper _output;

    public CollisionAwarenessTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void EnvironmentObstacle_SdfNormalsValidationAndJsonRoundTrip()
    {
        // Floor plane at y = 0
        var floor = EnvironmentObstacle.Floor(0f, id: "ground", marginMetres: 0.005f);
        Assert.True(floor.IsFloor);
        var dFloor = floor.EvaluatePoint(new Vector3(1f, -0.02f, -2f), out var nFloor);
        Assert.InRange(dFloor, -0.0251f, -0.0249f);
        Assert.True(Vector3.Distance(nFloor, Vector3.UnitY) < 1e-5f);

        // Rotated box (45 deg yaw around +Y)
        var rot45 = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 4f);
        var box = EnvironmentObstacle.Box(
            center: new Vector3(0.5f, 0.8f, 0.3f),
            halfExtents: new Vector3(0.4f, 0.2f, 0.3f),
            rotation: rot45,
            id: "desk",
            marginMetres: 0.01f);

        // Point directly above the top face by 0.05 m (local y = +0.25 -> dist = 0.05 - margin 0.01 = 0.04)
        var dTop = box.EvaluatePoint(new Vector3(0.5f, 1.05f, 0.3f), out var nTop);
        Assert.InRange(dTop, 0.0399f, 0.0401f);
        Assert.True(Vector3.Distance(nTop, Vector3.UnitY) < 1e-5f);

        // Point inside box near +Y top face (local y = +0.16 -> insideDist = -0.04 - margin 0.01 = -0.05)
        var dInside = box.EvaluatePoint(new Vector3(0.5f, 0.96f, 0.3f), out var nInside);
        Assert.InRange(dInside, -0.0501f, -0.0499f);
        Assert.True(Vector3.Distance(nInside, Vector3.UnitY) < 1e-5f);

        // Capsule rail
        var rail = EnvironmentObstacle.Capsule(
            new Vector3(-1f, 0.9f, 0.5f),
            new Vector3(1f, 0.9f, 0.5f),
            radius: 0.04f,
            id: "handrail",
            marginMetres: 0.005f);
        var dRail = rail.EvaluatePoint(new Vector3(0f, 0.92f, 0.5f), out var nRail);
        Assert.InRange(dRail, -0.0251f, -0.0249f);
        Assert.True(Vector3.Distance(nRail, Vector3.UnitY) < 1e-5f);

        // JSON round-trip for all 3 kinds
        foreach (var obstacle in new[] { floor, box, rail })
        {
            var json = obstacle.ToJson();
            var roundTripped = EnvironmentObstacle.FromJson(json);
            Assert.Equal(obstacle.Id, roundTripped.Id);
            Assert.Equal(obstacle.Kind, roundTripped.Kind);
            Assert.Equal(obstacle.Enabled, roundTripped.Enabled);
            Assert.Equal(obstacle.IsFloor, roundTripped.IsFloor);
            Assert.InRange(MathF.Abs(obstacle.MarginMetres - roundTripped.MarginMetres), 0f, 1e-6f);
            Assert.True(Vector3.Distance(obstacle.Center, roundTripped.Center) < 1e-5f);
            Assert.True(Vector3.Distance(obstacle.SecondaryPoint, roundTripped.SecondaryPoint) < 1e-5f);
            Assert.InRange(MathF.Abs(obstacle.Radius - roundTripped.Radius), 0f, 1e-6f);
            Assert.True(MathF.Abs(Quaternion.Dot(obstacle.Rotation, roundTripped.Rotation)) > 0.99999f);
        }

        // Validation guards
        Assert.Throws<ArgumentOutOfRangeException>(() => EnvironmentObstacle.Box(Vector3.Zero, new Vector3(-0.1f, 0.2f, 0.2f)));
        Assert.Throws<ArgumentOutOfRangeException>(() => EnvironmentObstacle.Capsule(Vector3.Zero, Vector3.UnitY, 0f));
        Assert.Throws<ArgumentException>(() => EnvironmentObstacle.Plane(Vector3.Zero, Vector3.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => EnvironmentObstacle.Floor(0f, marginMetres: -0.01f));
    }

    [Fact]
    public void ResolvePose_TorsoAndArmSinkingIntoBox_PushedOutWithMeasuredResidual()
    {
        var skeleton = LoadFixtureSkeleton("humanis-default");
        var rest = skeleton.RestPose();
        var positions = skeleton.JointPositions(rest);

        // Case A: Torso / hips sinking into a solid wall box in front (+Z) by ~60 mm.
        var hips = positions[skeleton.IndexOf(HumanoidJoint.Hips)];
        var chest = positions[skeleton.IndexOf(HumanoidJoint.UpperChest)];
        var torsoRadius = Math.Clamp(0.12f * skeleton.HipHeight, 0.08f, 0.15f);
        // Place front face of box at z = hips.Z + torsoRadius - 0.060 m so penetration is ~60 mm.
        var wallHalfZ = 0.25f;
        var wallCenterZ = hips.Z + torsoRadius - 0.060f + wallHalfZ;
        var wallBox = EnvironmentObstacle.Box(
            center: new Vector3(hips.X, 0.5f * (hips.Y + chest.Y), wallCenterZ),
            halfExtents: new Vector3(0.50f, 0.50f, wallHalfZ),
            id: "front_wall");

        var torsoOpts = new CollisionAwarenessOptions
        {
            Obstacles = new[] { wallBox },
            ResolveRoot = true,
            ResolveArms = true,
            ResolveLegs = false,
        };

        var beforeTorso = CollisionAwarenessSolver.MeasureMaxPenetration(skeleton, rest, torsoOpts);
        var torsoDiags = new List<Diagnostic>();
        var resolvedTorso = CollisionAwarenessSolver.ResolvePose(skeleton, rest, torsoOpts, torsoDiags);
        var afterTorso = CollisionAwarenessSolver.MeasureMaxPenetration(skeleton, resolvedTorso, torsoOpts);
        var rootShift = resolvedTorso.RootTranslation - rest.RootTranslation;

        _output.WriteLine(
            $"Torso vs front_wall: before={beforeTorso * 1000f:F2} mm -> after={afterTorso * 1000f:F2} mm, rootShift=({rootShift.X:F4}, {rootShift.Y:F4}, {rootShift.Z:F4}) m");

        Assert.True(beforeTorso > 0.050f, $"Expected > 50 mm initial torso penetration, got {beforeTorso * 1000f:F2} mm.");
        Assert.True(afterTorso <= 0.002f, $"Expected <= 2 mm torso residual, got {afterTorso * 1000f:F2} mm.");
        Assert.True(rootShift.Z < -0.050f, "Expected root to be pushed cleanly in -Z away from front_wall.");
        Assert.Empty(torsoDiags);

        // Case B: Right arm/hand sinking into a side table box while torso is completely clear.
        var rightHand = positions[skeleton.IndexOf(HumanoidJoint.RightHand)];
        var rightElbow = positions[skeleton.IndexOf(HumanoidJoint.RightLowerArm)];
        var scale = Math.Clamp(skeleton.HipHeight / 0.90f, 0.5f, 1.5f);
        var handRadius = 0.042f * scale;
        // Put top surface of table box 50 mm above the bottom of the right hand sphere (table lies under/around right arm, clear of torso X).
        var tableHalfY = 0.25f;
        var tableTopY = rightHand.Y - handRadius + 0.050f;
        var tableBox = EnvironmentObstacle.Box(
            center: new Vector3(rightHand.X - 0.05f, tableTopY - tableHalfY, rightHand.Z),
            halfExtents: new Vector3(0.22f, tableHalfY, 0.25f),
            id: "side_table");

        var armOpts = new CollisionAwarenessOptions
        {
            Obstacles = new[] { tableBox },
            ResolveRoot = true,
            ResolveArms = true,
            ResolveLegs = false,
        };

        var beforeArm = CollisionAwarenessSolver.MeasureMaxPenetration(skeleton, rest, armOpts);
        var armDiags = new List<Diagnostic>();
        var resolvedArm = CollisionAwarenessSolver.ResolvePose(skeleton, rest, armOpts, armDiags);
        var afterArm = CollisionAwarenessSolver.MeasureMaxPenetration(skeleton, resolvedArm, armOpts);
        var armPositions = skeleton.JointPositions(resolvedArm);
        var handShift = armPositions[skeleton.IndexOf(HumanoidJoint.RightHand)] - rightHand;

        _output.WriteLine(
            $"RightArm vs side_table: before={beforeArm * 1000f:F2} mm -> after={afterArm * 1000f:F2} mm, handShift=({handShift.X:F4}, {handShift.Y:F4}, {handShift.Z:F4}) m");

        Assert.True(beforeArm > 0.045f, $"Expected > 45 mm initial arm penetration, got {beforeArm * 1000f:F2} mm.");
        Assert.True(afterArm <= 0.002f, $"Expected <= 2 mm arm residual, got {afterArm * 1000f:F2} mm.");
        Assert.True(Vector3.Distance(resolvedArm.RootTranslation, rest.RootTranslation) < 1e-5f, "Torso was clear, so root should stay unchanged.");
        Assert.True(handShift.Y > 0.040f, "Expected right hand to lift upward out of side_table.");
        Assert.Empty(armDiags);

        // Verify arm segment lengths are preserved by two-bone IK.
        var upperIdx = skeleton.IndexOf(HumanoidJoint.RightUpperArm);
        var lowerIdx = skeleton.IndexOf(HumanoidJoint.RightLowerArm);
        var handIdx = skeleton.IndexOf(HumanoidJoint.RightHand);
        Assert.InRange(
            MathF.Abs(Vector3.Distance(armPositions[upperIdx], armPositions[lowerIdx]) - Vector3.Distance(positions[upperIdx], rightElbow)),
            0f,
            1e-4f);
        Assert.InRange(
            MathF.Abs(Vector3.Distance(armPositions[lowerIdx], armPositions[handIdx]) - Vector3.Distance(rightElbow, rightHand)),
            0f,
            1e-4f);
    }

    [Fact]
    public void ResolvePose_CollisionProfileDocument_EvaluatesFittedPrimitivesInPosedFrame()
    {
        var skeleton = LoadFixtureSkeleton("humanis-default");
        var rest = skeleton.RestPose();
        var positions = skeleton.JointPositions(rest);
        var hipsIdx = skeleton.IndexOf(HumanoidJoint.Hips);
        var rLowerIdx = skeleton.IndexOf(HumanoidJoint.RightLowerArm);
        var rHandIdx = skeleton.IndexOf(HumanoidJoint.RightHand);

        var rLowerWorld = skeleton.WorldRotations(rest)[rLowerIdx];
        var tailLocal = Vector3.Transform(positions[rHandIdx] - positions[rLowerIdx], Quaternion.Conjugate(rLowerWorld));

        var profile = new CollisionProfileDocument
        {
            Primitives = new List<CollisionProfilePrimitive>
            {
                new()
                {
                    Id = "pelvis_box",
                    Region = "pelvis",
                    Kind = CollisionProfileSchema.BoxKind,
                    Bone = "hips",
                    LocalCenter = new[] { 0f, 0f, 0f },
                    LocalHalfExtents = new[] { 0.14f, 0.10f, 0.11f },
                    LocalRotation = new[] { 0f, 0f, 0f, 1f },
                    Thickness = 0.005f,
                },
                new()
                {
                    Id = "right_forearm_capsule",
                    Region = "lowerArm",
                    Kind = CollisionProfileSchema.CapsuleKind,
                    Bone = "rightLowerArm",
                    TailBone = "rightHand",
                    Head = new[] { 0f, 0f, 0f },
                    Tail = new[] { tailLocal.X, tailLocal.Y, tailLocal.Z },
                    HeadFraction = 0f,
                    Radius = 0.045f,
                    Thickness = 0.003f,
                },
            },
        };
        profile.Validate();

        // Obstacle 1: counter pressing into the fitted pelvis box from +Z.
        var hipsPos = positions[hipsIdx];
        var boxHalfZ = 0.20f;
        var frontFaceZ = hipsPos.Z + 0.11f + 0.005f - 0.045f;
        var counterObstacle = EnvironmentObstacle.Box(
            center: new Vector3(hipsPos.X, hipsPos.Y, frontFaceZ + boxHalfZ),
            halfExtents: new Vector3(0.20f, 0.20f, boxHalfZ),
            id: "counter_edge");

        // Obstacle 2: rail capsule intersecting the fitted right_forearm_capsule from below.
        var rMid = 0.5f * (positions[rLowerIdx] + positions[rHandIdx]);
        var railObstacle = EnvironmentObstacle.Capsule(
            pointA: new Vector3(rMid.X - 0.10f, rMid.Y - 0.03f, rMid.Z),
            pointB: new Vector3(rMid.X + 0.10f, rMid.Y - 0.03f, rMid.Z),
            radius: 0.035f,
            id: "forearm_rail");

        var opts = new CollisionAwarenessOptions
        {
            Obstacles = new[] { counterObstacle, railObstacle },
            Profile = profile,
        };

        var before = CollisionAwarenessSolver.MeasureMaxPenetration(skeleton, rest, opts);
        var resolved = CollisionAwarenessSolver.ResolvePose(skeleton, rest, opts);
        var after = CollisionAwarenessSolver.MeasureMaxPenetration(skeleton, resolved, opts);

        _output.WriteLine($"Fitted profile vs counter_edge + forearm_rail: before={before * 1000f:F2} mm -> after={after * 1000f:F2} mm");

        Assert.True(before > 0.040f, $"Expected > 40 mm initial penetration, got {before * 1000f:F2} mm.");
        Assert.True(after <= 0.002f, $"Expected <= 2 mm residual with fitted profile, got {after * 1000f:F2} mm.");
    }

    [Fact]
    public void ResolvePose_BoundedCapHit_EmitsResidualDiagnostic()
    {
        var skeleton = LoadFixtureSkeleton("humanis-default");
        var rest = skeleton.RestPose();
        var positions = skeleton.JointPositions(rest);
        var hips = positions[skeleton.IndexOf(HumanoidJoint.Hips)];
        var torsoRadius = Math.Clamp(0.12f * skeleton.HipHeight, 0.08f, 0.15f);

        // Box penetrating torso by ~140 mm, but cap root push at 0.05 m.
        var halfZ = 0.30f;
        var frontFaceZ = hips.Z + torsoRadius - 0.140f;
        var trappedBox = EnvironmentObstacle.Box(
            center: new Vector3(hips.X, hips.Y + 0.15f, frontFaceZ + halfZ),
            halfExtents: new Vector3(0.45f, 0.45f, halfZ),
            id: "trapped_wall");

        var opts = new CollisionAwarenessOptions
        {
            Obstacles = new[] { trappedBox },
            MaxRootCorrectionMetres = 0.05f,
            ResolveArms = false,
            ResolveLegs = false,
        };

        var before = CollisionAwarenessSolver.MeasureMaxPenetration(skeleton, rest, opts);
        var diagnostics = new List<Diagnostic>();
        var resolved = CollisionAwarenessSolver.ResolvePose(skeleton, rest, opts, diagnostics);
        var after = CollisionAwarenessSolver.MeasureMaxPenetration(skeleton, resolved, opts);
        var rootShiftLen = Vector3.Distance(resolved.RootTranslation, rest.RootTranslation);

        _output.WriteLine(
            $"Capped push vs trapped_wall: before={before * 1000f:F2} mm -> after={after * 1000f:F2} mm, rootShift={rootShiftLen * 1000f:F2} mm");

        Assert.InRange(rootShiftLen, 0.049f, 0.051f);
        Assert.True(after > 0.080f);
        var diag = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticCodes.CollisionPenetrationResidual, diag.Code);
        Assert.Equal(DiagnosticSeverity.Warning, diag.Severity);
        Assert.Contains("trapped_wall", diag.Message);
        Assert.NotNull(diag.Joint);
    }

    [Fact]
    public void ResolvePose_ClearDisabledAndDeterminism_ExactGuarantees()
    {
        var skeleton = LoadFixtureSkeleton("humanis-default");
        var rest = skeleton.RestPose();

        // Far obstacle: zero penetration -> returns original Pose reference unchanged.
        var farBox = EnvironmentObstacle.Box(new Vector3(0f, 1f, 5f), new Vector3(0.5f, 0.5f, 0.5f), id: "far_box");
        var clearOpts = new CollisionAwarenessOptions { Obstacles = new[] { farBox } };
        Assert.Equal(0f, CollisionAwarenessSolver.MeasureMaxPenetration(skeleton, rest, clearOpts));
        var clearResult = CollisionAwarenessSolver.ResolvePose(skeleton, rest, clearOpts);
        Assert.Same(rest, clearResult);

        // Disabled options -> bit-identical / reference-identical.
        var closeBox = EnvironmentObstacle.Box(new Vector3(0f, 1f, 0.1f), new Vector3(0.5f, 0.5f, 0.5f), id: "close_box");
        var disabledOpts = new CollisionAwarenessOptions { Enable = false, Obstacles = new[] { closeBox } };
        Assert.Same(rest, CollisionAwarenessSolver.ResolvePose(skeleton, rest, disabledOpts));
        Assert.Same(rest, CollisionAwarenessSolver.ResolvePose(skeleton, rest, null));

        // Disabled obstacle entry -> unchanged.
        var disabledObstacle = new EnvironmentObstacle
        {
            Id = "off_box",
            Kind = EnvironmentObstacleKind.Box,
            Enabled = false,
            Center = new Vector3(0f, 1f, 0.1f),
            SecondaryPoint = new Vector3(0.5f, 0.5f, 0.5f),
            Rotation = Quaternion.Identity,
        };
        Assert.Same(rest, CollisionAwarenessSolver.ResolvePose(skeleton, rest, new CollisionAwarenessOptions { Obstacles = new[] { disabledObstacle } }));

        // Determinism: two solves on a penetrating pose produce bit-identical results.
        var activeOpts = new CollisionAwarenessOptions { Obstacles = new[] { closeBox } };
        var run1 = CollisionAwarenessSolver.ResolvePose(skeleton, rest, activeOpts);
        var run2 = CollisionAwarenessSolver.ResolvePose(skeleton, rest, activeOpts);
        Assert.Equal(run1.RootTranslation, run2.RootTranslation);
        for (var i = 0; i < skeleton.Count; i++)
        {
            Assert.Equal(run1.LocalRotations[i], run2.LocalRotations[i]);
        }
    }

    [Fact]
    public void TransferClip_CooperationWithFootContactIkAndCharacterProfile()
    {
        var skeleton = LoadFixtureSkeleton("humanis-default");
        var clip = BuildShortWalkClip();

        // Transfer with disabled CollisionAwareness is bit-identical to pure Transfer.
        var baseline = TransferClip.Transfer(clip, skeleton);
        var disabled = TransferClip.Transfer(
            clip,
            skeleton,
            contactIk: null,
            handContact: null,
            jointLimits: null,
            motionSmoothing: null,
            contactBlend: null,
            bodyOrientation: null,
            collisionAwareness: new CollisionAwarenessOptions { Enable = false, Obstacles = new[] { EnvironmentObstacle.Floor(0f) } });

        Assert.False(disabled.CollisionAwarenessApplied);
        for (var f = 0; f < baseline.FrameCount; f++)
        {
            Assert.Equal(baseline.Poses[f].RootTranslation, disabled.Poses[f].RootTranslation);
            for (var j = 0; j < skeleton.Count; j++)
            {
                Assert.Equal(baseline.Poses[f].LocalRotations[j], disabled.Poses[f].LocalRotations[j]);
            }
        }

        // Cooperation with Foot IK: add Floor(0f) + a front wall box intersecting frame 0..N torso.
        var frame0Positions = skeleton.JointPositions(baseline.Poses[0]);
        var hips0 = frame0Positions[skeleton.IndexOf(HumanoidJoint.Hips)];
        var torsoRadius = Math.Clamp(0.12f * skeleton.HipHeight, 0.08f, 0.15f);
        var frontWall = EnvironmentObstacle.Box(
            center: new Vector3(hips0.X, hips0.Y + 0.15f, hips0.Z + torsoRadius - 0.05f + 0.25f),
            halfExtents: new Vector3(0.50f, 0.45f, 0.25f),
            id: "corridor_wall");
        var floor = EnvironmentObstacle.Floor(0f, id: "ground");

        var collisionOpts = new CollisionAwarenessOptions
        {
            Obstacles = new[] { floor, frontWall },
            RespectFloorContacts = true,
        };
        var contactIk = new ContactIkOptions { Enable = true, FloorClamp = true };

        var withFootOnly = TransferClip.Transfer(clip, skeleton, contactIk);
        var withBoth = TransferClip.Transfer(
            clip,
            skeleton,
            contactIk,
            handContact: null,
            jointLimits: null,
            motionSmoothing: null,
            contactBlend: null,
            bodyOrientation: null,
            collisionAwareness: collisionOpts);

        Assert.True(withBoth.ContactIkApplied);
        Assert.True(withBoth.CollisionAwarenessApplied);

        // Floor obstacle must NOT push root downward below foot-IK root height, and front wall penetration must be cleared.
        var maxAfter = 0f;
        for (var f = 0; f < withBoth.FrameCount; f++)
        {
            Assert.True(
                withBoth.Poses[f].RootTranslation.Y >= withFootOnly.Poses[f].RootTranslation.Y - 1e-4f,
                $"Frame {f}: RespectFloorContacts violated (root Y dropped below Foot IK).");
            var pen = CollisionAwarenessSolver.MeasureMaxPenetration(skeleton, withBoth.Poses[f], collisionOpts);
            if (pen > maxAfter) maxAfter = pen;
        }

        _output.WriteLine($"TransferClip (FootIK + floor + corridor_wall): max post-solve penetration={maxAfter * 1000f:F2} mm");
        Assert.True(maxAfter <= 0.0025f, $"Expected <= 2.5 mm residual across clip, got {maxAfter * 1000f:F2} mm.");

        // CharacterRetargetProfile + RuntimeClipPlayer parity
        var profile = new CharacterRetargetProfile(
            "humanis-default",
            skeleton,
            new CharacterRetargetConfig
            {
                ContactIk = contactIk,
                CollisionAwareness = collisionOpts,
            });
        var player = profile.CreatePlayer(clip);
        Assert.True(player.CollisionAwarenessApplied);
        Assert.True(player.ContactIkApplied);

        var buf = profile.CreatePoseBuffer();
        player.Sample(0f, buf);
        Assert.True(Vector3.Distance(buf.RootTranslation, withBoth.Poses[0].RootTranslation) < 1e-5f);
    }

    [Fact]
    public void ResolveBuffer_LiveRuntimePath_ZeroHeapAllocationsAndParity()
    {
        var skeleton = LoadFixtureSkeleton("humanis-default");
        var rest = skeleton.RestPose();
        var positions = skeleton.JointPositions(rest);
        var hips = positions[skeleton.IndexOf(HumanoidJoint.Hips)];
        var torsoRadius = Math.Clamp(0.12f * skeleton.HipHeight, 0.08f, 0.15f);

        var clearBox = EnvironmentObstacle.Box(new Vector3(0f, 1f, 5f), new Vector3(0.5f, 0.5f, 0.5f), id: "far");
        var clearOpts = new CollisionAwarenessOptions { Obstacles = new[] { clearBox } };

        var wallBox = EnvironmentObstacle.Box(
            center: new Vector3(hips.X, hips.Y + 0.15f, hips.Z + torsoRadius - 0.055f + 0.25f),
            halfExtents: new Vector3(0.50f, 0.45f, 0.25f),
            id: "near_wall");
        var activeOpts = new CollisionAwarenessOptions { Obstacles = new[] { wallBox } };

        var buffer = new RuntimePoseBuffer(skeleton);
        buffer.WriteFrom(rest, 0f);

        // Parity check against ResolvePose
        var expected = CollisionAwarenessSolver.ResolvePose(skeleton, rest, activeOpts);
        var modified = CollisionAwarenessSolver.ResolveBuffer(buffer, activeOpts);
        Assert.True(modified);
        Assert.True(Vector3.Distance(buffer.RootTranslation, expected.RootTranslation) < 1e-5f);
        Assert.True(CollisionAwarenessSolver.MeasureMaxPenetration(buffer, activeOpts) <= 0.002f);

        // Warm up JIT past Tier-1 threshold
        for (var k = 0; k < 64; k++)
        {
            buffer.WriteFrom(rest, 0f);
            CollisionAwarenessSolver.ResolveBuffer(buffer, clearOpts);
            CollisionAwarenessSolver.MeasureMaxPenetration(buffer, clearOpts);
            CollisionAwarenessSolver.ResolveBuffer(buffer, activeOpts);
        }

        // Zero allocation on collision-free frames (1,000 iterations)
        buffer.WriteFrom(rest, 0f);
        var beforeClearBytes = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 1000; i++)
        {
            CollisionAwarenessSolver.ResolveBuffer(buffer, clearOpts);
            _ = CollisionAwarenessSolver.MeasureMaxPenetration(buffer, clearOpts);
        }

        var clearAlloc = GC.GetAllocatedBytesForCurrentThread() - beforeClearBytes;

        // Zero allocation on active resolution frames (1,000 iterations)
        var beforeActiveBytes = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 1000; i++)
        {
            buffer.WriteFrom(rest, 0f);
            CollisionAwarenessSolver.ResolveBuffer(buffer, activeOpts);
        }

        var activeAlloc = GC.GetAllocatedBytesForCurrentThread() - beforeActiveBytes;

        _output.WriteLine($"ResolveBuffer 1000x alloc: clear={clearAlloc} B, active={activeAlloc} B");
        Assert.Equal(0L, clearAlloc);
        Assert.Equal(0L, activeAlloc);
    }

    private static Skeleton LoadFixtureSkeleton(string fixtureDir)
    {
        var path = Path.Combine(FindRepoRoot(), "fixtures", fixtureDir, $"{fixtureDir}.vrm");
        var model = VrmAdapter.ReadFile(path);
        Assert.True(model.IsValid, $"Failed to load fixture '{fixtureDir}'.");
        return model.Skeleton!;
    }

    private static SomaClip BuildShortWalkClip()
    {
        var somaSkeleton = SomaAdapter.GetSkeleton(SomaRestReference.ProducerTpose);
        var rest = somaSkeleton.RestPose();
        var restWorld = somaSkeleton.WorldRotations(rest);
        var restPos = somaSkeleton.JointPositions(rest);
        var frames = new List<SomaPose>(12);
        var contacts = new List<IReadOnlyCollection<HumanoidJoint>?>(12);
        var bothFeet = new[] { HumanoidJoint.LeftFoot, HumanoidJoint.RightFoot };

        for (var f = 0; f < 12; f++)
        {
            var rots = new Quaternion[SomaPose.JointCount];
            var pos = new Vector3[SomaPose.JointCount];
            Array.Copy(restWorld, rots, rots.Length);
            Array.Copy(restPos, pos, pos.Length);
            // Slight forward sway so root moves gently along +Z
            var dz = 0.005f * f;
            for (var j = 0; j < pos.Length; j++)
            {
                pos[j] += new Vector3(0f, 0f, dz);
            }

            frames.Add(new SomaPose(pos, rots));
            contacts.Add(bothFeet);
        }

        return new SomaClip(
            "short_walk",
            30f,
            frames,
            contacts,
            phases: null,
            captures: null,
            SomaRotationConvention.Absolute,
            SomaRestReference.ProducerTpose);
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
