using VrmSomaRetarget.Producers;

namespace VrmSomaRetarget.Tests;

/// <summary>
/// The MotionBricks <c>pred_global_motions</c> decoder: the 366-value frame layout, the engine's
/// three-frame boundary trim, the clamped and thresholded foot contacts, the optional endpoint
/// correction, and the real model output becoming a valid <c>.vrma</c> on the fixture characters.
/// The tensor fixture is the used rows of one real SOMA ONNX inference (14 tokens, 56 raw frames;
/// see <c>fixtures/producers/README.md</c>).
/// </summary>
public class MotionBricksDecoderTests
{
    private const int FrameLength = SomaMotionBricksDecoder.FrameLength;

    public static IEnumerable<object[]> FixtureFiles()
    {
        foreach (var file in TestRigs.AllFixtureFiles)
        {
            yield return new object[] { file };
        }
    }

    [Fact]
    public void RealModelOutput_DecodesAfterTheThreeFrameBoundaryTrim_AsFiftyFrames()
    {
        var tensor = FixtureTensor();
        Assert.Equal(56, tensor.RawFrameCount);
        Assert.Equal(14, tensor.PredNumTokens);

        var result = SomaMotionBricksDecoder.Decode(tensor, new SomaMotionBricksDecodeOptions { Name = "motionbricks-14-tokens" });
        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));
        Assert.Equal(56, result.RawFrameCount);
        Assert.Equal(3, result.TrimmedStart);
        Assert.Equal(3, result.TrimmedEnd);
        Assert.Equal(50, result.ValidFrameCount);

        var clip = result.Clip!;
        Assert.Equal("motionbricks-14-tokens", clip.Name);
        Assert.Equal(50, clip.FrameCount);
        Assert.Equal(30f, clip.Fps);
        Assert.Equal(SomaRotationConvention.Absolute, clip.RotationConvention);
        Assert.Equal(SomaRestReference.ProducerTpose, clip.RestReference);
        Assert.Empty(clip.Phases);
        Assert.Empty(clip.Captures);
        Assert.NotNull(clip.ContactLabelsPerFrame);
        Assert.Equal(50, clip.ContactLabelsPerFrame!.Count);
        Assert.Equal(50 * 4, result.ContactConfidences.Count);

        // Frame k is raw row 3 + k: the root feature and the 6D rotations come from that row.
        for (var frame = 0; frame < clip.FrameCount; frame++)
        {
            var row = tensor.Row(3 + frame);
            AssertMath.VectorNear(new Vector3(row[0], row[1], row[2]), clip.Frames[frame].Positions[0], 1e-6f, $"frame {frame} root");
            for (var joint = 0; joint < SomaPose.JointCount; joint++)
            {
                var expected = Rotation6D.ToQuaternion(row.Slice(SomaMotionBricksDecoder.RotationOffset + joint * Rotation6D.Size, Rotation6D.Size));
                AssertMath.AngleNear(expected, clip.Frames[frame].GlobalRotations[joint], 1e-4, $"frame {frame} joint {SomaAdapter.JointNames[joint]}");
            }
        }

        // The documented raw frame 0 root (docs/validation/motionbricks.md); the first valid
        // frame is raw row 3, whose heading is the documented 86.2526 deg.
        var rawRow0 = tensor.Row(0);
        var row0Root = new Vector3(rawRow0[0], rawRow0[1], rawRow0[2]);
        AssertMath.VectorNear(new Vector3(-0.11378f, 0.99797f, -0.00009f), row0Root, 1e-4f, "documented raw frame 0 root");
        var row3 = tensor.Row(3);
        var row3Heading = MathF.Atan2(row3[4], row3[3]) * (180f / MathF.PI);
        AssertMath.ValueNear(86.2526, row3Heading, 1e-3, "first valid frame heading");
        AssertMath.VectorNear(new Vector3(row3[0], row3[1], row3[2]), clip.Frames[0].Positions[0], 1e-6f, "first valid frame root");
        Assert.True(Vector3.Distance(row0Root, clip.Frames[0].Positions[0]) > 0.01f, "the first valid frame is raw row 3, not raw row 0");

        // Positions are forward kinematics on the rest offsets: the clip frame decodes to itself.
        var skeleton = SomaAdapter.Skeleton;
        for (var frame = 0; frame < clip.FrameCount; frame += 7)
        {
            var decoded = SomaAdapter.Decode(clip.Frames[frame], clip.RotationConvention, clip.RestReference);
            var positions = skeleton.JointPositions(decoded);
            for (var joint = 0; joint < SomaPose.JointCount; joint++)
            {
                AssertMath.VectorNear(clip.Frames[frame].Positions[joint], positions[joint], 1e-5f, $"frame {frame} joint {SomaAdapter.JointNames[joint]} positions");
            }
        }

        Assert.DoesNotContain(result.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void PaddedSixtyFourRowTensor_ReadsOnlyTheGeneratedRows()
    {
        // The engine's tensor is [N, 64, 366]; rows past 4 * pred_num_tokens are unused. Fill them
        // with NaN to prove the decoder never reads them.
        var tensor = FixtureTensor();
        var paddedValues = new float[SomaMotionBricksTensor.PaddedRowCount * FrameLength];
        tensor.ToArray().CopyTo(paddedValues, 0);
        for (var index = tensor.RawFrameCount * FrameLength; index < paddedValues.Length; index++)
        {
            paddedValues[index] = float.NaN;
        }

        var padded = new SomaMotionBricksTensor(paddedValues, SomaMotionBricksTensor.PaddedRowCount, tensor.PredNumTokens);
        Assert.Equal(56, padded.RawFrameCount);
        var result = SomaMotionBricksDecoder.Decode(padded);
        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));
        Assert.Equal(50, result.ValidFrameCount);

        var baseline = SomaMotionBricksDecoder.Decode(tensor).Clip!;
        for (var frame = 0; frame < 50; frame++)
        {
            AssertMath.VectorNear(baseline.Frames[frame].Positions[0], result.Clip!.Frames[frame].Positions[0], 1e-7f, $"frame {frame} root");
            for (var joint = 0; joint < SomaPose.JointCount; joint++)
            {
                AssertMath.AngleNear(baseline.Frames[frame].GlobalRotations[joint], result.Clip.Frames[frame].GlobalRotations[joint], 1e-4, $"frame {frame} joint {joint}");
            }
        }
    }

    [Fact]
    public void BoundaryTrim_IsPerEnd_AndZeroKeepsTheRawRows()
    {
        var tensor = FixtureTensor();

        var untrimmed = SomaMotionBricksDecoder.Decode(tensor, new SomaMotionBricksDecodeOptions { BoundaryFrames = 0 });
        Assert.True(untrimmed.IsValid, string.Join(Environment.NewLine, untrimmed.Diagnostics));
        Assert.Equal(56, untrimmed.ValidFrameCount);
        Assert.Equal(0, untrimmed.TrimmedStart);
        Assert.Equal(0, untrimmed.TrimmedEnd);
        var row0 = tensor.Row(0);
        AssertMath.VectorNear(new Vector3(row0[0], row0[1], row0[2]), untrimmed.Clip!.Frames[0].Positions[0], 1e-6f, "untrimmed frame 0 root");

        var one = SomaMotionBricksDecoder.Decode(tensor, new SomaMotionBricksDecodeOptions { BoundaryFrames = 1 });
        Assert.Equal(54, one.ValidFrameCount);
        Assert.Equal(1, one.TrimmedStart);
        Assert.Equal(1, one.TrimmedEnd);
        var row1 = tensor.Row(1);
        AssertMath.VectorNear(new Vector3(row1[0], row1[1], row1[2]), one.Clip!.Frames[0].Positions[0], 1e-6f, "one-frame trim, frame 0 root");
        AssertMath.VectorNear(new Vector3(row1[0], row1[1], row1[2]), one.Clip.Frames[0].Positions[0], 1e-6f, "one-frame trim, frame 0 root again");
    }

    [Fact]
    public void SmallestTokenCount_TrimsTwentyFourRawFramesToEighteen()
    {
        // Six tokens (the model's minimum) = 24 raw rows. A rest T-pose tensor (root at the rest
        // hips height, each 6D the rest world orientation O) decodes to the rest pose.
        var tensor = new SomaMotionBricksTensor(RestPoseTensor(24), 24, 6);
        Assert.Equal(24, tensor.RawFrameCount);
        var result = SomaMotionBricksDecoder.Decode(tensor);
        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));
        Assert.Equal(18, result.ValidFrameCount);

        var skeleton = SomaAdapter.Skeleton;
        for (var frame = 0; frame < result.ValidFrameCount; frame++)
        {
            var decoded = SomaAdapter.Decode(result.Clip!.Frames[frame], SomaRotationConvention.Absolute, SomaRestReference.ProducerTpose, out var diagnostics);
            Assert.Empty(diagnostics);
            var world = skeleton.WorldRotations(decoded);
            var positions = skeleton.JointPositions(decoded);
            for (var joint = 0; joint < SomaPose.JointCount; joint++)
            {
                AssertMath.AngleNear(skeleton.RestWorldRotation(joint), world[joint], 1e-4, $"frame {frame} T-pose rotation {SomaAdapter.JointNames[joint]}");
                AssertMath.VectorNear(skeleton.RestPosition(joint), positions[joint], 1e-5f, $"frame {frame} T-pose position {SomaAdapter.JointNames[joint]}");
            }
        }
    }

    [Fact]
    public void Contacts_AreClampedToUnitRange_CountedInAWarning_AndThresholdedIntoLabels()
    {
        var tensor = FixtureTensor();
        var result = SomaMotionBricksDecoder.Decode(tensor);
        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));
        var clip = result.Clip!;

        var clampedExpected = 0;
        var rawMin = float.PositiveInfinity;
        var rawMax = float.NegativeInfinity;
        for (var frame = 0; frame < result.ValidFrameCount; frame++)
        {
            var row = tensor.Row(3 + frame);
            var planted = clip.ContactLabelsPerFrame![frame]!;
            Assert.NotNull(planted);
            for (var contact = 0; contact < SomaMotionBricksDecoder.ContactLength; contact++)
            {
                var raw = row[SomaMotionBricksDecoder.ContactOffset + contact];
                rawMin = MathF.Min(rawMin, raw);
                rawMax = MathF.Max(rawMax, raw);
                if (raw < 0f || raw > 1f)
                {
                    clampedExpected++;
                }

                var clamped = Math.Clamp(raw, 0f, 1f);
                Assert.Equal(clamped, result.ContactConfidence(frame, contact));
                Assert.Equal(clamped >= SomaMotionBricksDecodeOptions.DefaultContactThreshold, planted.Contains(SomaMotionBricksDecoder.ContactJoints[contact]));
            }
        }

        // The raw ONNX output is unclamped: the fixture has values below 0 and above 1.
        Assert.True(rawMin < 0f, $"raw contact minimum {rawMin} should be below 0");
        Assert.True(rawMax > 1f, $"raw contact maximum {rawMax} should be above 1");
        Assert.True(clampedExpected > 0);
        Assert.All(result.ContactConfidences, value => Assert.InRange(value, 0f, 1f));

        var warning = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.SomaContactClamped);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Contains(clampedExpected.ToString(), warning.Message);

        // The threshold is the cut between a planted label and its absence.
        var strict = SomaMotionBricksDecoder.Decode(tensor, new SomaMotionBricksDecodeOptions { ContactThreshold = 1f });
        var strictLabels = strict.Clip!.ContactLabelsPerFrame!;
        for (var frame = 0; frame < strict.ValidFrameCount; frame++)
        {
            for (var contact = 0; contact < SomaMotionBricksDecoder.ContactLength; contact++)
            {
                Assert.Equal(result.ContactConfidence(frame, contact) >= 1f, strictLabels[frame]!.Contains(SomaMotionBricksDecoder.ContactJoints[contact]));
            }
        }

        var permissive = SomaMotionBricksDecoder.Decode(tensor, new SomaMotionBricksDecodeOptions { ContactThreshold = 0f });
        foreach (var frame in permissive.Clip!.ContactLabelsPerFrame!)
        {
            Assert.Equal(SomaMotionBricksDecoder.ContactJoints.Count, frame!.Count);
        }
    }

    [Fact]
    public void SyntheticContacts_OutOfRangeAreClampedAndFlagged_AndMapToTheFourContactJoints()
    {
        var values = RestPoseTensor(24);
        for (var row = 0; row < 24; row++)
        {
            var offset = row * FrameLength + SomaMotionBricksDecoder.ContactOffset;
            values[offset] = 2f;      // LeftFoot above 1  -> clamped to 1, planted
            values[offset + 1] = -1f; // LeftToeBase below 0 -> clamped to 0, not planted
            values[offset + 2] = 0.6f; // RightFoot in range  -> planted
            values[offset + 3] = 0.2f; // RightToeBase in range -> not planted
        }

        var result = SomaMotionBricksDecoder.Decode(new SomaMotionBricksTensor(values, 24, 6));
        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));
        Assert.Equal(18, result.ValidFrameCount);
        for (var frame = 0; frame < 18; frame++)
        {
            Assert.Equal(1f, result.ContactConfidence(frame, 0));
            Assert.Equal(0f, result.ContactConfidence(frame, 1));
            Assert.Equal(0.6f, result.ContactConfidence(frame, 2));
            Assert.Equal(0.2f, result.ContactConfidence(frame, 3));
            var planted = result.Clip!.ContactLabelsPerFrame![frame]!;
            Assert.Equal(2, planted.Count);
            Assert.Contains(HumanoidJoint.LeftFoot, planted);
            Assert.Contains(HumanoidJoint.RightFoot, planted);
            Assert.DoesNotContain(HumanoidJoint.LeftToes, planted);
            Assert.DoesNotContain(HumanoidJoint.RightToes, planted);
        }

        var warning = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.SomaContactClamped);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Contains("36 of 72", warning.Message);
        Assert.Equal(new[] { HumanoidJoint.LeftFoot, HumanoidJoint.LeftToes, HumanoidJoint.RightFoot, HumanoidJoint.RightToes }, SomaMotionBricksDecoder.ContactJoints);
    }

    [Fact]
    public void DegenerateSixD_IsReportedOncePerJoint_AndFallsBackToIdentity()
    {
        var values = RestPoseTensor(24);
        var row = 5; // inside the valid window (3..20)
        var offset = row * FrameLength + SomaMotionBricksDecoder.RotationOffset + 22 * Rotation6D.Size;
        for (var i = 0; i < Rotation6D.Size; i++)
        {
            values[offset + i] = 0f;
        }

        var result = SomaMotionBricksDecoder.Decode(new SomaMotionBricksTensor(values, 24, 6));
        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));
        var warning = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.Degenerate6D);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Equal(HumanoidMapping.SomaJointSemantics[22], warning.Joint);
        Assert.Contains("frame 2", warning.Message);
        AssertMath.AngleNear(Quaternion.Identity, result.Clip!.Frames[2].GlobalRotations[22], 1e-4, "degenerate 6D fallback");
    }

    [Fact]
    public void NonFiniteRows_AreRefusedWithAnError_AndNoClip()
    {
        var values = RestPoseTensor(24);
        values[6 * FrameLength + 1] = float.NaN; // root height of raw row 6 (decoded frame 3)
        var result = SomaMotionBricksDecoder.Decode(new SomaMotionBricksTensor(values, 24, 6));
        Assert.False(result.IsValid);
        Assert.Null(result.Clip);
        Assert.Equal(0, result.ValidFrameCount);
        Assert.Empty(result.ContactConfidences);
        var error = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.SomaMotionNonFinite);
        Assert.Equal(DiagnosticSeverity.Error, error.Severity);
        Assert.Contains("row 6", error.Message);

        var rotation = RestPoseTensor(24);
        rotation[8 * FrameLength + SomaMotionBricksDecoder.RotationOffset + 3 * Rotation6D.Size + 2] = float.PositiveInfinity;
        var second = SomaMotionBricksDecoder.Decode(new SomaMotionBricksTensor(rotation, 24, 6));
        Assert.False(second.IsValid);
        Assert.Contains(second.Diagnostics, d => d.Code == DiagnosticCodes.SomaMotionNonFinite && d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void TrimLeavingNoFrame_IsRefused_AndTheTensorChecksItsShape()
    {
        var values = RestPoseTensor(24);
        var result = SomaMotionBricksDecoder.Decode(new SomaMotionBricksTensor(values, 24, 6), new SomaMotionBricksDecodeOptions { BoundaryFrames = 12 });
        Assert.False(result.IsValid);
        Assert.Null(result.Clip);
        Assert.Equal(24, result.RawFrameCount);
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.SomaMotionTrimEmpty && d.Severity == DiagnosticSeverity.Error);

        Assert.Throws<ArgumentException>(() => new SomaMotionBricksTensor(new float[100], 1, 6));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SomaMotionBricksTensor(values, 24, 5));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SomaMotionBricksTensor(values, 24, 17));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SomaMotionBricksTensor(values, 65, 14));
        Assert.Throws<ArgumentException>(() => new SomaMotionBricksTensor(new float[20 * FrameLength], 20, 6));
    }

    [Fact]
    public void EndpointCorrection_AnchorsTheFirstAndLastFrameToTheGuides()
    {
        var tensor = FixtureTensor();
        var untrimmed = SomaMotionBricksDecoder.Decode(tensor, new SomaMotionBricksDecodeOptions { BoundaryFrames = 0 }).Clip!;
        var trimmed = SomaMotionBricksDecoder.Decode(tensor).Clip!;
        var startGuide = untrimmed.Frames[0];
        var endGuide = untrimmed.Frames[^1];

        var corrected = SomaMotionBricksDecoder.Decode(tensor, new SomaMotionBricksDecodeOptions
        {
            StartGuide = startGuide,
            EndGuide = endGuide,
        });
        Assert.True(corrected.IsValid, string.Join(Environment.NewLine, corrected.Diagnostics));
        Assert.Equal(50, corrected.ValidFrameCount);
        var clip = corrected.Clip!;

        for (var joint = 0; joint < SomaPose.JointCount; joint++)
        {
            AssertMath.AngleNear(startGuide.GlobalRotations[joint], clip.Frames[0].GlobalRotations[joint], 1e-3, $"frame 0 rotation {SomaAdapter.JointNames[joint]}");
            AssertMath.AngleNear(endGuide.GlobalRotations[joint], clip.Frames[^1].GlobalRotations[joint], 1e-3, $"last frame rotation {SomaAdapter.JointNames[joint]}");
        }

        AssertMath.VectorNear(startGuide.Positions[0], clip.Frames[0].Positions[0], 1e-4f, "frame 0 root");
        AssertMath.VectorNear(endGuide.Positions[0], clip.Frames[^1].Positions[0], 1e-4f, "last frame root");

        // Positions stay forward kinematics of the corrected rotations.
        var skeleton = SomaAdapter.Skeleton;
        var lastLocal = skeleton.LocalFromWorld(clip.Frames[^1].GlobalRotations, clip.Frames[^1].Positions[0]);
        var lastPositions = skeleton.JointPositions(lastLocal);
        for (var joint = 0; joint < SomaPose.JointCount; joint++)
        {
            AssertMath.VectorNear(clip.Frames[^1].Positions[joint], lastPositions[joint], 1e-5f, $"last frame FK {SomaAdapter.JointNames[joint]}");
        }

        // The interior is blended: it differs from the uncorrected clip on some frame.
        var changed = 0;
        for (var frame = 0; frame < clip.FrameCount; frame++)
        {
            for (var joint = 0; joint < SomaPose.JointCount; joint++)
            {
                if (QuaternionMath.AngleBetweenDegrees(trimmed.Frames[frame].GlobalRotations[joint], clip.Frames[frame].GlobalRotations[joint]) > 0.01)
                {
                    changed++;
                }
            }
        }

        Assert.True(changed > 0, "the endpoint correction should change the blended motion");

        // Guides equal to the clip's own endpoints leave it unchanged.
        var unchanged = SomaMotionBricksDecoder.Decode(tensor, new SomaMotionBricksDecodeOptions
        {
            StartGuide = trimmed.Frames[0],
            EndGuide = trimmed.Frames[^1],
        });
        Assert.True(unchanged.IsValid, string.Join(Environment.NewLine, unchanged.Diagnostics));
        for (var frame = 0; frame < trimmed.FrameCount; frame++)
        {
            AssertMath.VectorNear(trimmed.Frames[frame].Positions[0], unchanged.Clip!.Frames[frame].Positions[0], 1e-5f, $"frame {frame} root");
            for (var joint = 0; joint < SomaPose.JointCount; joint++)
            {
                AssertMath.AngleNear(trimmed.Frames[frame].GlobalRotations[joint], unchanged.Clip.Frames[frame].GlobalRotations[joint], 1e-3, $"frame {frame} joint {joint}");
            }
        }
    }

    [Fact]
    public void OneGuideWithoutTheOther_IsRejected()
    {
        var tensor = FixtureTensor();
        var pose = SomaMotionBricksDecoder.Decode(tensor, new SomaMotionBricksDecodeOptions { BoundaryFrames = 0 }).Clip!.Frames[0];
        Assert.Throws<ArgumentException>(() => SomaMotionBricksDecoder.Decode(tensor, new SomaMotionBricksDecodeOptions { StartGuide = pose }));
        Assert.Throws<ArgumentException>(() => SomaMotionBricksDecoder.Decode(tensor, new SomaMotionBricksDecodeOptions { EndGuide = pose }));
    }

    [Theory]
    [MemberData(nameof(FixtureFiles))]
    public void RealModelOutput_BecomesAValidVrma_ThatReproducesThePose(string fixtureFile)
    {
        var tensor = FixtureTensor();
        var clip = SomaMotionBricksDecoder.Decode(tensor, new SomaMotionBricksDecodeOptions { Name = "motionbricks-14-tokens" }).Clip!;
        var target = TestRigs.SkeletonFor(fixtureFile);

        var transfer = TransferClip.Transfer(clip, target);
        Assert.Equal(50, transfer.FrameCount);
        Assert.Equal(30f, transfer.Fps);

        var bytes = VrmaExporter.Export(target, transfer);
        var readBack = VrmaReader.Read(bytes);
        Assert.True(readBack.IsValid, string.Join(Environment.NewLine, readBack.Diagnostics));
        Assert.NotNull(readBack.Skeleton);
        Assert.Equal(50, readBack.Samples.Count);
        AssertMath.ValueNear(0.0, readBack.SampleTimes[0], 1e-6, "sample 0 time");
        AssertMath.ValueNear(49.0 / 30.0, readBack.SampleTimes[^1], 1e-6, "last sample time");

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

    /// <summary>
    /// A tensor whose frames are the SOMA rest T-pose in the absolute convention: root at the
    /// rest hips position, heading +X, and each joint's 6D the first two columns of its rest
    /// world orientation O (the absolute-convention T-pose is W_m = O, not identity).
    /// </summary>
    private static float[] RestPoseTensor(int rowCount)
    {
        var skeleton = SomaAdapter.Skeleton;
        var values = new float[rowCount * FrameLength];
        var restSix = new float[SomaPose.JointCount * Rotation6D.Size];
        for (var joint = 0; joint < SomaPose.JointCount; joint++)
        {
            Rotation6D.FromQuaternion(skeleton.RestWorldRotation(joint), restSix.AsSpan(joint * Rotation6D.Size, Rotation6D.Size));
        }

        for (var row = 0; row < rowCount; row++)
        {
            var offset = row * FrameLength;
            values[offset] = 0f;
            values[offset + 1] = 1f;
            values[offset + 2] = 0f;
            values[offset + 3] = 0f; // cos 90 deg, sin 90 deg: heading +X
            values[offset + 4] = 1f;
            Array.Copy(restSix, 0, values, offset + SomaMotionBricksDecoder.RotationOffset, restSix.Length);
        }

        return values;
    }

    private static SomaMotionBricksTensor FixtureTensor()
    {
        var archive = NpzArchive.ReadFile(Path.Combine(AppContext.BaseDirectory, "fixtures", "producers", "motionbricks-pred-global-motions.npz"));
        Assert.True(archive.IsValid, string.Join(Environment.NewLine, archive.Diagnostics));
        Assert.True(archive.TryGet("pred_global_motions", out var frames), "pred_global_motions array");
        Assert.True(archive.TryGet("pred_num_tokens", out var tokens), "pred_num_tokens array");
        Assert.Equal(new[] { 56, 366 }, frames.Shape);
        Assert.Equal(new[] { 1 }, tokens.Shape);
        Assert.Equal(14, tokens.AsInt32()[0]);
        return new SomaMotionBricksTensor(frames.AsFloat32(), frames.Shape[0], tokens.AsInt32()[0]);
    }
}
