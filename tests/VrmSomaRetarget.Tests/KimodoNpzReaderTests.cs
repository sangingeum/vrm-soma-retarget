using VrmSomaRetarget.Producers;

namespace VrmSomaRetarget.Tests;

/// <summary>
/// The Kimodo SOMA NPZ reader and the <c>somaskel77</c> to SOMA-30 subset: the joint mapping
/// against Kimodo's skeleton definition and T-pose BVH, a real Kimodo-generated 77-joint NPZ
/// (32 frames of the public ProtoMotions example; see <c>fixtures/producers/README.md</c>), the
/// T-pose-relative convention (identity input gives the T-pose), the contacts, malformed files,
/// and the real NPZ becoming a valid <c>.vrma</c> on the fixture characters.
/// </summary>
public class KimodoNpzReaderTests
{
    private static readonly Lazy<KimodoTposeBvh> Bvh = new(() => KimodoTposeBvh.Load(ProducerFixture("kimodo-somaskel77-standard-tpose.bvh")));

    public static IEnumerable<object[]> FixtureFiles()
    {
        foreach (var file in TestRigs.AllFixtureFiles)
        {
            yield return new object[] { file };
        }
    }

    [Fact]
    public void Somaskel77_MapsAllThirtyModelJointsByName()
    {
        var names = KimodoSkeleton.Somaskel77JointNames;
        Assert.Equal(KimodoSkeleton.Somaskel77JointCount, names.Count);
        Assert.Equal(77, names.Distinct().Count());
        Assert.Empty(KimodoSkeleton.MissingFromSomaskel77);

        var mapping = KimodoSkeleton.Somaskel30Indices;
        Assert.Equal(30, mapping.Count);
        Assert.Equal(30, mapping.Distinct().Count());
        for (var joint = 0; joint < SomaPose.JointCount; joint++)
        {
            Assert.InRange(mapping[joint], 0, 76);
            Assert.Equal(SomaAdapter.JointNames[joint], names[mapping[joint]]);
        }

        // Kimodo's order puts the two hand end markers after their finger chains and the toe
        // bases before the toe ends, unlike the 30-joint model order.
        Assert.Equal(18, mapping[ModelIndex("LeftHandThumbEnd")]);
        Assert.Equal(28, mapping[ModelIndex("LeftHandMiddleEnd")]);
        Assert.Equal(46, mapping[ModelIndex("RightHandThumbEnd")]);
        Assert.Equal(56, mapping[ModelIndex("RightHandMiddleEnd")]);
        Assert.Equal(70, mapping[ModelIndex("LeftToeBase")]);
        Assert.Equal(75, mapping[ModelIndex("RightToeBase")]);
        Assert.Equal("LeftToeEnd", names[71]);
        Assert.Equal("RightToeEnd", names[76]);
    }

    [Fact]
    public void KimodoTposeBvh_MatchesTheSkeletonDefinition_AndTheSomaRestOffsets()
    {
        var bvh = Bvh.Value;
        Assert.Equal(KimodoSkeleton.Somaskel77JointNames, bvh.JointNames);
        Assert.Equal(KimodoSkeleton.Somaskel77ParentIndices, bvh.ParentIndices);
        Assert.Equal(-1, bvh.ParentIndices[0]);
        Assert.Equal("Hips", bvh.JointNames[0]);
        AssertMath.VectorNear(new Vector3(0f, 1f, 0f), bvh.RestPositions[0], 1e-5f, "BVH rest hips height");

        var soma = SomaAdapter.Skeleton;
        var toModel = new Dictionary<int, int>();
        for (var joint = 0; joint < SomaPose.JointCount; joint++)
        {
            toModel[KimodoSkeleton.Somaskel30Indices[joint]] = joint;
        }

        var worst = 0f;
        for (var joint = 0; joint < SomaPose.JointCount; joint++)
        {
            var source = KimodoSkeleton.Somaskel30Indices[joint];
            worst = MathF.Max(worst, Vector3.Distance(soma.RestPosition(joint), bvh.RestPositions[source]));
            AssertMath.VectorNear(soma.RestPosition(joint), bvh.RestPositions[source], 5e-5f, $"rest position of {SomaAdapter.JointNames[joint]}");

            // The 30-joint tree is the 77-joint tree restricted to the 30 selected joints.
            var parent = bvh.ParentIndices[source];
            while (parent >= 0 && !toModel.ContainsKey(parent))
            {
                parent = bvh.ParentIndices[parent];
            }

            var expectedParent = parent < 0 ? -1 : toModel[parent];
            Assert.Equal(soma.ParentOf(joint), expectedParent);
        }

        Assert.True(worst <= 5e-5f, $"worst rest position difference {worst:0.#######} m");
    }

    [Fact]
    public void RealKimodo77Npz_ReadsAsATposeRelativeClip_AndReproducesItsPosedJoints()
    {
        var result = KimodoNpzReader.ReadFile(ProducerFixture("kimodo-somaskel77.npz"));
        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));
        Assert.Empty(result.Diagnostics);
        var clip = result.Clip!;

        Assert.Equal(77, result.SourceJointCount);
        Assert.Equal(30, result.MappedJointCount);
        Assert.Equal(32, result.FrameCount);
        Assert.Equal("kimodo-somaskel77", clip.Name);
        Assert.Equal(32, clip.FrameCount);
        Assert.Equal(30f, clip.Fps);
        Assert.Equal(SomaRotationConvention.TposeRelative, clip.RotationConvention);
        Assert.Equal(SomaRestReference.ProducerTpose, clip.RestReference);
        Assert.True(result.HasContacts);
        Assert.NotNull(clip.ContactLabelsPerFrame);

        // The arrays the test compares against are the fixture's own.
        var archive = NpzArchive.ReadFile(ProducerFixture("kimodo-somaskel77.npz"));
        Assert.True(archive.IsValid, string.Join(Environment.NewLine, archive.Diagnostics));
        Assert.Contains("posed_joints", archive.Names);
        Assert.Contains("global_rot_mats", archive.Names);
        Assert.Contains("local_rot_mats", archive.Names);
        Assert.Contains("foot_contacts", archive.Names);
        Assert.True(archive.TryGet("global_rot_mats", out var matrices));
        Assert.True(archive.TryGet("posed_joints", out var posed));
        Assert.True(archive.TryGet("foot_contacts", out var contacts));
        Assert.Equal(new[] { 32, 77, 3, 3 }, matrices.Shape);
        Assert.Equal(new[] { 32, 77, 3 }, posed.Shape);
        Assert.Equal(new[] { 32, 4 }, contacts.Shape);
        var matrix = matrices.AsFloat32();
        var posedJoints = posed.AsFloat32();
        var footContacts = contacts.AsBool();

        var skeleton = SomaAdapter.Skeleton;
        var contactJoints = new[] { HumanoidJoint.LeftFoot, HumanoidJoint.LeftToes, HumanoidJoint.RightFoot, HumanoidJoint.RightToes };
        var endMarkers = new HashSet<int>
        {
            ModelIndex("LeftHandThumbEnd"),
            ModelIndex("LeftHandMiddleEnd"),
            ModelIndex("RightHandThumbEnd"),
            ModelIndex("RightHandMiddleEnd"),
        };

        Quaternion SourceRotation(int frame, int joint)
        {
            var offset = (frame * 77 + joint) * 9;
            return new Mat3(
                matrix[offset], matrix[offset + 1], matrix[offset + 2],
                matrix[offset + 3], matrix[offset + 4], matrix[offset + 5],
                matrix[offset + 6], matrix[offset + 7], matrix[offset + 8]).ToQuaternion();
        }

        var worstPosition = 0f;
        var worstEndMarkerPosition = 0f;
        var worstEndMarkerShift = 0.0;
        for (var frame = 0; frame < clip.FrameCount; frame++)
        {
            for (var joint = 0; joint < SomaPose.JointCount; joint++)
            {
                var source = KimodoSkeleton.Somaskel30Indices[joint];
                if (endMarkers.Contains(joint))
                {
                    // The 77-joint tree puts the finger joints between the hand and the end
                    // marker: the 30-joint rotation is the hand rotation times the marker's local
                    // rotation in the 77-joint tree, i.e. the finger chain stays out of it.
                    var fingerParent = KimodoSkeleton.Somaskel77ParentIndices[source];
                    var hand = KimodoSkeleton.Somaskel30Indices[skeleton.ParentOf(joint)];
                    var expected = QuaternionMath.Multiply(
                        SourceRotation(frame, hand),
                        QuaternionMath.Multiply(QuaternionMath.Conjugate(SourceRotation(frame, fingerParent)), SourceRotation(frame, source)));
                    AssertMath.AngleNear(expected, clip.Frames[frame].GlobalRotations[joint], 1e-3, $"frame {frame} end marker {SomaAdapter.JointNames[joint]}");
                    var shift = QuaternionMath.AngleBetweenDegrees(SourceRotation(frame, source), clip.Frames[frame].GlobalRotations[joint]);
                    worstEndMarkerShift = Math.Max(worstEndMarkerShift, shift);
                }
                else
                {
                    // The parent is the same joint in both trees: the named global rotation is kept.
                    AssertMath.AngleNear(SourceRotation(frame, source), clip.Frames[frame].GlobalRotations[joint], 1e-3, $"frame {frame} rotation {SomaAdapter.JointNames[joint]}");
                }
            }

            AssertMath.VectorNear(clip.Frames[frame].Positions[0], new Vector3(posedJoints[frame * 77 * 3], posedJoints[frame * 77 * 3 + 1], posedJoints[frame * 77 * 3 + 2]), 1e-6f, $"frame {frame} root");

            var planted = clip.ContactLabelsPerFrame![frame]!;
            for (var contact = 0; contact < 4; contact++)
            {
                Assert.Equal(footContacts[frame * 4 + contact], planted.Contains(contactJoints[contact]));
            }

            // The T-pose-relative decode on the producer T-pose reproduces the clip positions
            // (forward kinematics of the 30-joint tree) and the NPZ posed_joints of the 26
            // collapsed-tree joints; the four hand end markers differ by the curled finger chain,
            // which the 30-joint tree does not represent (MATH section 10.3).
            var decoded = SomaAdapter.Decode(clip.Frames[frame], clip.RotationConvention, clip.RestReference, out var diagnostics);
            Assert.Empty(diagnostics);
            var positions = skeleton.JointPositions(decoded);
            for (var joint = 0; joint < SomaPose.JointCount; joint++)
            {
                AssertMath.VectorNear(clip.Frames[frame].Positions[joint], positions[joint], 1e-5f, $"frame {frame} FK position {SomaAdapter.JointNames[joint]}");
                var source = KimodoSkeleton.Somaskel30Indices[joint];
                var pointOffset = (frame * 77 + source) * 3;
                var point = new Vector3(posedJoints[pointOffset], posedJoints[pointOffset + 1], posedJoints[pointOffset + 2]);
                var distance = Vector3.Distance(point, positions[joint]);
                if (endMarkers.Contains(joint))
                {
                    worstEndMarkerPosition = MathF.Max(worstEndMarkerPosition, distance);
                }
                else
                {
                    worstPosition = MathF.Max(worstPosition, distance);
                }
            }
        }

        Assert.True(worstPosition <= 1e-4f, $"30-joint FK vs the NPZ posed_joints: worst {worstPosition:0.#######} m");
        Assert.True(worstEndMarkerPosition >= 0.02f && worstEndMarkerPosition <= 0.07f, $"hand end-marker position difference (curled finger chain vs collapsed tree) {worstEndMarkerPosition:0.####} m");
        Assert.True(worstEndMarkerShift >= 20.0, $"hand end-marker rotation shift from the 77-joint global {worstEndMarkerShift:0.##} deg");
    }

    [Fact]
    public void IdentityRotations_DecodeToTheTpose_ThroughTheReader()
    {
        // A 77-joint NPZ whose rotations are all identity: the T-pose-relative convention says
        // the rest pose is the T-pose, so the frame must decode to the rest pose and transfer to
        // the VRM rest pose.
        var bvh = Bvh.Value;
        var builder = RestTposeNpz(frames: 2);
        var result = KimodoNpzReader.Read(builder.Build(), "identity-tpose");
        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));
        var clip = result.Clip!;
        Assert.Equal(2, clip.FrameCount);
        Assert.Equal(SomaRotationConvention.TposeRelative, clip.RotationConvention);
        Assert.Equal(SomaRestReference.ProducerTpose, clip.RestReference);
        Assert.False(result.HasContacts);

        var skeleton = SomaAdapter.Skeleton;
        var decoded = SomaAdapter.Decode(clip.Frames[0], clip.RotationConvention, clip.RestReference, out var diagnostics);
        Assert.Empty(diagnostics);
        var world = skeleton.WorldRotations(decoded);
        var positions = skeleton.JointPositions(decoded);
        for (var joint = 0; joint < SomaPose.JointCount; joint++)
        {
            AssertMath.AngleNear(skeleton.RestWorldRotation(joint), world[joint], 1e-4, $"T-pose world rotation {SomaAdapter.JointNames[joint]}");
            AssertMath.VectorNear(skeleton.RestPosition(joint), positions[joint], 1e-5f, $"T-pose position {SomaAdapter.JointNames[joint]}");
        }

        var vrm = TestRigs.DefaultSkeleton;
        var toVrm = RetargetCore.Transfer(decoded, skeleton, vrm);
        var report = ValidationMetrics.Compare(vrm, vrm.RestPose(), toVrm.Pose);
        Assert.True(report.MaxRotationErrorDegrees <= 1e-3, "identity NPZ transfer: " + report.Describe());
        Assert.True(report.MaxPositionErrorMetres <= 1e-5, "identity NPZ transfer: " + report.Describe());
        Assert.Equal(77, bvh.JointNames.Count);
    }

    [Fact]
    public void OldThirtyJointNpz_ReadsInModelOrder()
    {
        // An older Kimodo SOMA file (30 joints, model order) with the real frame 0 of the Kimodo
        // demo example: same T-pose-relative convention, no name mapping needed.
        var rotations = new float[SomaPose.JointCount * 9];
        for (var joint = 0; joint < SomaPose.JointCount; joint++)
        {
            var m = Mat3.FromQuaternion(KimodoSample.GlobalRotations[joint]);
            rotations[joint * 9] = m.M00;
            rotations[joint * 9 + 1] = m.M01;
            rotations[joint * 9 + 2] = m.M02;
            rotations[joint * 9 + 3] = m.M10;
            rotations[joint * 9 + 4] = m.M11;
            rotations[joint * 9 + 5] = m.M12;
            rotations[joint * 9 + 6] = m.M20;
            rotations[joint * 9 + 7] = m.M21;
            rotations[joint * 9 + 8] = m.M22;
        }

        var positions = new float[SomaPose.JointCount * 3];
        for (var joint = 0; joint < SomaPose.JointCount; joint++)
        {
            positions[joint * 3] = KimodoSample.Positions[joint].X;
            positions[joint * 3 + 1] = KimodoSample.Positions[joint].Y;
            positions[joint * 3 + 2] = KimodoSample.Positions[joint].Z;
        }

        var npz = new NpzBuilder()
            .AddFloat32("global_rot_mats", rotations, 1, SomaPose.JointCount, 3, 3)
            .AddFloat32("posed_joints", positions, 1, SomaPose.JointCount, 3)
            .AddBool("foot_contacts", new[] { true, true, false, true }, 1, 4)
            .Build();

        var result = KimodoNpzReader.Read(npz, "kimodo-30");
        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));
        Assert.Empty(result.Diagnostics);
        Assert.Equal(30, result.SourceJointCount);
        Assert.Equal(30, result.MappedJointCount);
        Assert.Equal(1, result.FrameCount);
        var clip = result.Clip!;
        Assert.Equal(SomaRotationConvention.TposeRelative, clip.RotationConvention);

        for (var joint = 0; joint < SomaPose.JointCount; joint++)
        {
            AssertMath.AngleNear(KimodoSample.GlobalRotations[joint], clip.Frames[0].GlobalRotations[joint], 1e-4, $"30-joint rotation {SomaAdapter.JointNames[joint]}");
            // Forward kinematics on the 5-decimal SomaAdapter rest offsets reproduces the NPZ
            // posed joints within the 0.2 mm bar of the adapter convention test.
            AssertMath.VectorNear(KimodoSample.Positions[joint], clip.Frames[0].Positions[joint], 2e-4f, $"30-joint position {SomaAdapter.JointNames[joint]}");
        }

        var planted = clip.ContactLabelsPerFrame![0]!;
        Assert.Equal(3, planted.Count);
        Assert.Contains(HumanoidJoint.LeftFoot, planted);
        Assert.Contains(HumanoidJoint.LeftToes, planted);
        Assert.Contains(HumanoidJoint.RightToes, planted);
        Assert.DoesNotContain(HumanoidJoint.RightFoot, planted);
    }

    [Fact]
    public void SixColumnContacts_MapToTheFourSomaContactJoints()
    {
        // The 77-joint export writes [L heel, L toe, L toe end, R heel, R toe, R toe end]; the
        // toe-end columns are copies of the toe columns and the four SOMA joints are 0, 1, 3, 4.
        var npz = RestTposeNpz(frames: 1)
            .AddBool("foot_contacts", new[] { true, false, true, false, true, false }, 1, 6)
            .Build();
        var result = KimodoNpzReader.Read(npz, "six-columns");
        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));
        var planted = result.Clip!.ContactLabelsPerFrame![0]!;
        Assert.Equal(2, planted.Count);
        Assert.Contains(HumanoidJoint.LeftFoot, planted);
        Assert.Contains(HumanoidJoint.RightToes, planted);
        Assert.DoesNotContain(HumanoidJoint.LeftToes, planted);
        Assert.DoesNotContain(HumanoidJoint.RightFoot, planted);
    }

    [Fact]
    public void MalformedNpzFiles_AreRefused_WithoutThrowing()
    {
        var identity = IdentityRotations(1, 77);
        var posed = new float[1 * 77 * 3];

        var notZip = KimodoNpzReader.Read(new byte[] { 1, 2, 3, 4, 5 });
        Assert.False(notZip.IsValid);
        Assert.Null(notZip.Clip);
        Assert.Contains(notZip.Diagnostics, d => d.Code == DiagnosticCodes.NpzInvalidArchive && d.Severity == DiagnosticSeverity.Error);

        var noRotations = KimodoNpzReader.Read(new NpzBuilder().AddFloat32("posed_joints", posed, 1, 77, 3).Build());
        Assert.False(noRotations.IsValid);
        Assert.Contains(noRotations.Diagnostics, d => d.Code == DiagnosticCodes.KimodoMissingArray && d.Severity == DiagnosticSeverity.Error);

        var noRoot = KimodoNpzReader.Read(new NpzBuilder().AddFloat32("global_rot_mats", identity, 1, 77, 3, 3).Build());
        Assert.False(noRoot.IsValid);
        Assert.Contains(noRoot.Diagnostics, d => d.Code == DiagnosticCodes.KimodoMissingArray && d.Severity == DiagnosticSeverity.Error);

        var wrongJoints = KimodoNpzReader.Read(new NpzBuilder()
            .AddFloat32("global_rot_mats", IdentityRotations(1, 50), 1, 50, 3, 3)
            .AddFloat32("posed_joints", new float[1 * 50 * 3], 1, 50, 3)
            .Build());
        Assert.False(wrongJoints.IsValid);
        Assert.Contains(wrongJoints.Diagnostics, d => d.Code == DiagnosticCodes.KimodoJointLayout && d.Severity == DiagnosticSeverity.Error);

        var wrongShape = KimodoNpzReader.Read(new NpzBuilder()
            .AddFloat32("global_rot_mats", IdentityRotations(2, 77), 2, 77, 3, 3)
            .AddFloat32("posed_joints", posed, 1, 77, 3)
            .Build());
        Assert.False(wrongShape.IsValid);
        Assert.Contains(wrongShape.Diagnostics, d => d.Code == DiagnosticCodes.KimodoArrayShape && d.Severity == DiagnosticSeverity.Error);

        var nonFinite = IdentityRotations(1, 77);
        nonFinite[5 * 9 + 2] = float.NaN;
        var broken = KimodoNpzReader.Read(new NpzBuilder()
            .AddFloat32("global_rot_mats", nonFinite, 1, 77, 3, 3)
            .AddFloat32("posed_joints", posed, 1, 77, 3)
            .Build());
        Assert.False(broken.IsValid);
        Assert.Contains(broken.Diagnostics, d => d.Code == DiagnosticCodes.KimodoNonFinite && d.Severity == DiagnosticSeverity.Error);

        var badEntry = KimodoNpzReader.Read(new NpzBuilder().AddRaw("global_rot_mats", new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 }).Build());
        Assert.False(badEntry.IsValid);
        Assert.Contains(badEntry.Diagnostics, d => d.Code == DiagnosticCodes.NpzUnreadableArray && d.Severity == DiagnosticSeverity.Error);

        var badContacts = KimodoNpzReader.Read(new NpzBuilder()
            .AddFloat32("global_rot_mats", identity, 1, 77, 3, 3)
            .AddFloat32("posed_joints", posed, 1, 77, 3)
            .AddBool("foot_contacts", new[] { true, false, true }, 1, 3)
            .Build());
        Assert.True(badContacts.IsValid, string.Join(Environment.NewLine, badContacts.Diagnostics));
        Assert.False(badContacts.HasContacts);
        Assert.Null(badContacts.Clip!.ContactLabelsPerFrame);
        Assert.Contains(badContacts.Diagnostics, d => d.Code == DiagnosticCodes.KimodoContactsUnsupported && d.Severity == DiagnosticSeverity.Warning);
    }

    [Fact]
    public void NpzArchive_ReadsAndReportsMalformedArchives()
    {
        var archive = NpzArchive.ReadFile(ProducerFixture("kimodo-somaskel77.npz"));
        Assert.True(archive.IsValid, string.Join(Environment.NewLine, archive.Diagnostics));
        Assert.Equal(4, archive.Names.Count);
        Assert.True(archive.TryGet("foot_contacts", out var contacts));
        Assert.True(contacts.IsBool);
        Assert.Equal(new[] { 32, 4 }, contacts.Shape);
        Assert.Equal(128, contacts.Length);
        Assert.False(archive.TryGet("missing", out _));

        var garbage = NpzArchive.Read(new byte[] { 9, 9, 9 });
        Assert.False(garbage.IsValid);
        Assert.Contains(garbage.Diagnostics, d => d.Code == DiagnosticCodes.NpzInvalidArchive && d.Severity == DiagnosticSeverity.Error);

        // A zip with no .npy entries at all.
        var empty = new NpzBuilder().Build();
        var noArrays = NpzArchive.Read(empty);
        Assert.False(noArrays.IsValid);
        Assert.Contains(noArrays.Diagnostics, d => d.Code == DiagnosticCodes.NpzInvalidArchive && d.Severity == DiagnosticSeverity.Error);
    }

    [Theory]
    [MemberData(nameof(FixtureFiles))]
    public void RealKimodo77Npz_BecomesAValidVrma_ThatReproducesThePose(string fixtureFile)
    {
        var clip = KimodoNpzReader.ReadFile(ProducerFixture("kimodo-somaskel77.npz")).Clip!;
        var target = TestRigs.SkeletonFor(fixtureFile);

        var transfer = TransferClip.Transfer(clip, target);
        Assert.Equal(32, transfer.FrameCount);
        Assert.Equal(30f, transfer.Fps);

        var bytes = VrmaExporter.Export(target, transfer);
        var readBack = VrmaReader.Read(bytes);
        Assert.True(readBack.IsValid, string.Join(Environment.NewLine, readBack.Diagnostics));
        Assert.NotNull(readBack.Skeleton);
        Assert.Equal(32, readBack.Samples.Count);
        AssertMath.ValueNear(0.0, readBack.SampleTimes[0], 1e-6, "sample 0 time");
        AssertMath.ValueNear(31.0 / 30.0, readBack.SampleTimes[^1], 1e-6, "last sample time");

        var maxAngle = 0.0;
        var maxPosition = 0f;
        var maxRootDelta = 0f;
        for (var frame = 0; frame < clip.FrameCount; frame++)
        {
            maxRootDelta = MathF.Max(maxRootDelta, Vector3.Distance(transfer.Poses[frame].RootTranslation, readBack.Samples[frame].RootTranslation));
            var expectedWorld = target.WorldRotations(transfer.Poses[frame]);
            var expectedPositions = target.JointPositions(transfer.Poses[frame]);
            var actualWorld = readBack.Skeleton.WorldRotations(readBack.Samples[frame]);
            var actualPositions = readBack.Skeleton.JointPositions(readBack.Samples[frame]);
            foreach (var joint in readBack.Skeleton.Definition.Joints.Select(j => j.Semantic))
            {
                var expectedIndex = target.IndexOf(joint);
                var actualIndex = readBack.Skeleton.IndexOf(joint);
                maxAngle = Math.Max(maxAngle, QuaternionMath.AngleBetweenDegrees(expectedWorld[expectedIndex], actualWorld[actualIndex]));
                maxPosition = MathF.Max(maxPosition, Vector3.Distance(expectedPositions[expectedIndex], actualPositions[actualIndex]));
            }
        }

        Assert.True(maxRootDelta <= 1e-5f, $"{fixtureFile}: hips translation changed by {maxRootDelta:0.#######} m");
        Assert.True(maxAngle <= 1e-3, $"{fixtureFile}: re-read world orientation error {maxAngle:0.######} deg");
        Assert.True(maxPosition <= 1e-4f, $"{fixtureFile}: re-read joint position error {maxPosition:0.#######} m");
    }

    private static int ModelIndex(string jointName)
    {
        for (var joint = 0; joint < SomaPose.JointCount; joint++)
        {
            if (SomaAdapter.JointNames[joint] == jointName)
            {
                return joint;
            }
        }

        throw new ArgumentOutOfRangeException(nameof(jointName), jointName, "unknown SOMA joint");
    }

    private static string ProducerFixture(string fileName)
        => Path.Combine(AppContext.BaseDirectory, "fixtures", "producers", fileName);

    private static float[] IdentityRotations(int frames, int joints)
    {
        var values = new float[frames * joints * 9];
        for (var matrix = 0; matrix < frames * joints; matrix++)
        {
            values[matrix * 9] = 1f;
            values[matrix * 9 + 4] = 1f;
            values[matrix * 9 + 8] = 1f;
        }

        return values;
    }

    private static NpzBuilder RestTposeNpz(int frames)
    {
        var bvh = Bvh.Value;
        var rotations = IdentityRotations(frames, 77);
        var posed = new float[frames * 77 * 3];
        for (var frame = 0; frame < frames; frame++)
        {
            for (var joint = 0; joint < 77; joint++)
            {
                var offset = (frame * 77 + joint) * 3;
                posed[offset] = bvh.RestPositions[joint].X;
                posed[offset + 1] = bvh.RestPositions[joint].Y;
                posed[offset + 2] = bvh.RestPositions[joint].Z;
            }
        }

        return new NpzBuilder()
            .AddFloat32("global_rot_mats", rotations, frames, 77, 3, 3)
            .AddFloat32("posed_joints", posed, frames, 77, 3);
    }
}
