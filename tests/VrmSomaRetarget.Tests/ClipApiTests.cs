using VrmSomaRetarget.Clips;

namespace VrmSomaRetarget.Tests;

/// <summary>
/// The clip API: <see cref="SomaClip"/> (frames, frame rate, contact labels, phases and
/// captures), <see cref="TransferClip"/> (per-frame target poses, diagnostics aggregated once
/// per clip) and the sign-continuity guarantee on the clip result and on the exported
/// <c>.vrma</c> values. The four clips are the committed keyframe clips; the frames are passed
/// through the 6D rotation representation, where a quaternion is reconstructed with
/// <c>w &gt;= 0</c> and so flips its sign when a joint's rotation crosses the 180 degree boundary.
/// A clip whose raw per-frame path is already sign-consistent has alternate frames negated by
/// hand, so the repair path is exercised on every clip.
/// </summary>
public class ClipApiTests
{
    private static readonly string[] ClipFiles =
    {
        "source-clip-demo.json",
        "pose_puppet.json",
        "moving_chair.json",
        "parkour.json",
        "dynamic.json",
    };

    public static IEnumerable<object[]> Clips()
    {
        foreach (var file in ClipFiles)
        {
            yield return new object[] { file };
        }
    }

    [Theory]
    [MemberData(nameof(Clips))]
    public void ClipResult_And_ExportedVrma_AreSignContinuous_OnAllFixtures(string clipFile)
    {
        var clip = LoadSomaClip(clipFile, canonicalize6D: true);
        foreach (var fixtureFile in TestRigs.AllFixtureFiles)
        {
            var target = TestRigs.SkeletonFor(fixtureFile);
            var raw = RawTransferFrames(clip, target);

            var result = TransferClip.Transfer(clip, target);
            Assert.Equal(clip.FrameCount, result.FrameCount);
            Assert.Equal(raw.Count, result.Poses.Count);
            Assert.Equal(0, QuaternionSignContinuity.CountSignFlips(result.Poses));

            // The clip result rotates every joint exactly as the single-pose core does.
            for (var frame = 0; frame < raw.Count; frame++)
            {
                Assert.Equal(raw[frame].LocalRotations.Length, result.Poses[frame].LocalRotations.Length);
                for (var joint = 0; joint < raw[frame].LocalRotations.Length; joint++)
                {
                    var angle = QuaternionMath.AngleBetweenDegrees(
                        raw[frame].LocalRotations[joint],
                        result.Poses[frame].LocalRotations[joint]);
                    Assert.True(
                        angle <= 1e-3,
                        $"{clipFile} / {fixtureFile} / frame {frame} joint {target.SemanticOf(joint)}: clip result changed the rotation by {angle:0.######} deg");
                }

                AssertMath.VectorNear(
                    raw[frame].RootTranslation,
                    result.Poses[frame].RootTranslation,
                    1e-6f,
                    $"{clipFile} / {fixtureFile} / frame {frame} root translation");
            }

            // The fully written .vrma carries the sign-continuous values of the clip result.
            var bytes = VrmaExporter.Export(target, result);
            var readBack = VrmaReader.Read(bytes);
            Assert.True(readBack.IsValid, string.Join(Environment.NewLine, readBack.Diagnostics));
            Assert.NotNull(readBack.Skeleton);
            Assert.Equal(clip.FrameCount, readBack.Samples.Count);
            Assert.Equal(0, QuaternionSignContinuity.CountSignFlips(readBack.Samples));
            for (var frame = 0; frame < clip.FrameCount; frame++)
            {
                for (var joint = 0; joint < target.Count; joint++)
                {
                    var semantic = target.SemanticOf(joint);
                    if (semantic is HumanoidJoint.LeftEye or HumanoidJoint.RightEye)
                    {
                        continue;
                    }

                    var other = readBack.Skeleton!.IndexOf(semantic);
                    if (other < 0)
                    {
                        continue;
                    }

                    var expected = result.Poses[frame].LocalRotations[joint];
                    var actual = readBack.Samples[frame].LocalRotations[other];
                    var dot = Quaternion.Dot(expected, actual);
                    Assert.True(
                        dot > 0f,
                        $"{clipFile} / {fixtureFile} / frame {frame} joint {semantic}: the .vrma sign differs from the clip result (dot {dot:0.####})");
                }
            }

            // The exporter also repairs a pose list that still has sign flips. A clip whose raw
            // per-frame path is already sign-consistent is flipped by hand, so the repair path is
            // exercised on every clip and fixture.
            var rawFlips = QuaternionSignContinuity.CountSignFlips(raw);
            var flipped = rawFlips > 0 ? raw : NegateAlternateFrames(raw);
            Assert.True(QuaternionSignContinuity.CountSignFlips(flipped) > 0, $"{clipFile} / {fixtureFile}: the flipped list must carry sign flips");
            var rawBytes = VrmaExporter.Export(target, flipped, clip.Fps);
            var rawRead = VrmaReader.Read(rawBytes);
            Assert.True(rawRead.IsValid, string.Join(Environment.NewLine, rawRead.Diagnostics));
            Assert.Equal(0, QuaternionSignContinuity.CountSignFlips(rawRead.Samples));
        }
    }

    /// <summary>Negates every rotation on the odd frames of a pose list: a deliberately sign-flipped copy.</summary>
    private static List<Pose> NegateAlternateFrames(List<Pose> poses)
    {
        var flipped = new List<Pose>(poses.Count);
        for (var i = 0; i < poses.Count; i++)
        {
            var pose = poses[i];
            if (i % 2 == 0)
            {
                flipped.Add(pose);
                continue;
            }

            var rotations = new Quaternion[pose.LocalRotations.Length];
            for (var j = 0; j < rotations.Length; j++)
            {
                rotations[j] = Quaternion.Negate(pose.LocalRotations[j]);
            }

            flipped.Add(new Pose(rotations, pose.RootTranslation, pose.JointPositions));
        }

        return flipped;
    }

    [Fact]
    public void QuaternionSignContinuity_KeepsTheFirstSign_AndFlipsNegativeDotProducts()
    {
        var first = Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(1f, 2f, 3f)), 0.7f);
        var poses = new[]
        {
            new Pose(new[] { first }, Vector3.Zero),
            new Pose(new[] { Quaternion.Negate(first) }, Vector3.Zero),
            new Pose(new[] { Quaternion.Negate(first) }, Vector3.Zero),
            new Pose(new[] { first }, Vector3.Zero),
        };

        Assert.Equal(2, QuaternionSignContinuity.CountSignFlips(poses));

        var continuous = QuaternionSignContinuity.Apply(poses);
        Assert.Equal(0, QuaternionSignContinuity.CountSignFlips(continuous));
        Assert.True(Quaternion.Dot(first, continuous[0].LocalRotations[0]) > 0.999999f, "the first frame keeps its sign");
        for (var frame = 1; frame < continuous.Count; frame++)
        {
            Assert.True(
                Quaternion.Dot(first, continuous[frame].LocalRotations[0]) > 0.999999f,
                $"frame {frame} was not flipped to the first frame's sign");
        }

        // The input is not modified.
        Assert.True(Quaternion.Dot(Quaternion.Negate(first), poses[1].LocalRotations[0]) > 0.999999f);
    }

    [Theory]
    [InlineData("pose_puppet.json", "pose_puppet", 365)]
    [InlineData("source-clip-demo.json", "soma_walk_demo", 91)]
    public void SomaClip_Loader_ReadsNameFpsFramesPhasesContactsAndCaptures(string clipFile, string expectedName, int expectedFrames)
    {
        var source = SourceClip.Load(Path.Combine(AppContext.BaseDirectory, "demo-clips", clipFile));
        var clip = source.ToSomaClip();

        Assert.Equal(expectedName, clip.Name);
        Assert.Equal(30f, clip.Fps);
        Assert.Equal(expectedFrames, clip.FrameCount);
        Assert.Equal(expectedFrames, clip.Frames.Count);
        AssertMath.ValueNear((expectedFrames - 1) / 30.0, clip.DurationSeconds, 1e-6, "clip duration");
        Assert.Equal(SomaRotationConvention.Absolute, clip.RotationConvention);
        Assert.Equal(SomaRestReference.ProducerTpose, clip.RestReference);
        Assert.NotEmpty(clip.Captures);
        Assert.NotEmpty(clip.Phases);
    }

    [Fact]
    public void SomaClip_Loader_CarriesContactLabelsOnlyWhenTheSourceHasThem()
    {
        var posePuppet = SourceClip.Load(Path.Combine(AppContext.BaseDirectory, "demo-clips", "pose_puppet.json")).ToSomaClip();
        var phase = Assert.Single(posePuppet.Phases);
        Assert.Equal("stand", phase.Name);
        Assert.Equal(0, phase.FirstFrame);
        Assert.Equal(3, phase.LastFrame);
        Assert.Equal(4, phase.Planted.Count);
        Assert.Contains(HumanoidJoint.LeftFoot, phase.Planted);
        Assert.Contains(HumanoidJoint.LeftToes, phase.Planted);
        Assert.Contains(HumanoidJoint.RightFoot, phase.Planted);
        Assert.Contains(HumanoidJoint.RightToes, phase.Planted);
        Assert.NotNull(posePuppet.ContactLabelsPerFrame);
        Assert.Equal(posePuppet.FrameCount, posePuppet.ContactLabelsPerFrame!.Count);
        for (var frame = 0; frame <= 3; frame++)
        {
            Assert.NotNull(posePuppet.ContactLabelsPerFrame[frame]);
            Assert.Equal(4, posePuppet.ContactLabelsPerFrame[frame]!.Count);
        }

        Assert.Null(posePuppet.ContactLabelsPerFrame[4]);
        Assert.Null(posePuppet.ContactLabelsPerFrame[^1]);
        Assert.Equal(10, posePuppet.Captures.Count);
        Assert.Equal("start", posePuppet.Captures[0].Name);
        Assert.Equal(0, posePuppet.Captures[0].Frame);
        Assert.Equal("one_leg", posePuppet.Captures[^1].Name);
        Assert.Equal(364, posePuppet.Captures[^1].Frame);

        var walk = SourceClip.Load(Path.Combine(AppContext.BaseDirectory, "demo-clips", "source-clip-demo.json")).ToSomaClip();
        Assert.Null(walk.ContactLabelsPerFrame);
        Assert.Equal(91, walk.FrameCount);

        var movingChair = SourceClip.Load(Path.Combine(AppContext.BaseDirectory, "demo-clips", "moving_chair.json")).ToSomaClip();
        Assert.Null(movingChair.ContactLabelsPerFrame);
        Assert.Empty(movingChair.Phases);
    }

    [Fact]
    public void SomaClip_Frames_RoundTripThroughTheKeyframeSampler()
    {
        var source = SourceClip.Load(Path.Combine(AppContext.BaseDirectory, "demo-clips", "pose_puppet.json"));
        var clip = source.ToSomaClip();
        var soma = SomaAdapter.Skeleton;
        var root = soma.RestPosition(soma.RootIndex);
        Assert.Equal(clip.FrameCount, source.FrameCount);

        for (var frame = 0; frame < clip.FrameCount; frame += 17)
        {
            var expected = source.Sample(frame, soma, root);
            var actual = SomaAdapter.Decode(clip.Frames[frame]);
            var expectedWorld = soma.WorldRotations(expected);
            var actualWorld = soma.WorldRotations(actual);
            for (var joint = 0; joint < soma.Count; joint++)
            {
                var angle = QuaternionMath.AngleBetweenDegrees(expectedWorld[joint], actualWorld[joint]);
                Assert.True(angle <= 1e-3, $"frame {frame} joint {soma.SemanticOf(joint)}: {angle:0.######} deg");
            }

            AssertMath.VectorNear(expected.RootTranslation, actual.RootTranslation, 1e-4f, $"frame {frame} root");
        }
    }

    [Fact]
    public void SomaClip_Clone_IsIndependent()
    {
        var clip = LoadSomaClip("pose_puppet.json");
        var clone = clip.Clone();
        Assert.Equal(clip.FrameCount, clone.FrameCount);
        Assert.Equal(clip.Name, clone.Name);
        Assert.Equal(clip.Fps, clone.Fps);

        var original = clip.Frames[0].GlobalRotations[0];
        clone.Frames[0].GlobalRotations[0] = Quaternion.Negate(original);
        Assert.Equal(original, clip.Frames[0].GlobalRotations[0]);
        Assert.NotEqual(clip.Frames[0].GlobalRotations[0], clone.Frames[0].GlobalRotations[0]);
        Assert.Equal(clip.ContactLabelsPerFrame![0]!.Count, clone.ContactLabelsPerFrame![0]!.Count);
    }

    [Fact]
    public void SomaClip_Rejects_MalformedClips()
    {
        var frame = LoadSomaClip("pose_puppet.json").Frames[0];
        Assert.Throws<ArgumentException>(() => new SomaClip("empty", 30f, Array.Empty<SomaPose>()));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SomaClip("zero", 0f, new[] { frame }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SomaClip("not-finite", float.PositiveInfinity, new[] { frame }));
        Assert.Throws<ArgumentException>(() => new SomaClip(
            "labels",
            30f,
            new[] { frame },
            new IReadOnlyCollection<HumanoidJoint>?[] { null, null }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SomaClip(
            "phase",
            30f,
            new[] { frame },
            phases: new[] { new SomaClipPhase("outside", 0, 1, Array.Empty<HumanoidJoint>()) }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SomaClip(
            "capture",
            30f,
            new[] { frame },
            captures: new[] { new SomaClipCapture("outside", 1) }));
    }

    [Fact]
    public void TransferClip_ReportsDiagnosticsOncePerClip_WithFirstFrameAndCount()
    {
        var clip = LoadSomaClip("pose_puppet.json", canonicalize6D: true);
        var target = TestRigs.DefaultSkeleton;
        var source = SomaAdapter.Skeleton;

        var raw = new Dictionary<(string Code, HumanoidJoint? Joint), (int Count, int FirstFrame, DiagnosticSeverity Severity, string Message)>();
        var rawDiagnostics = 0;
        for (var frame = 0; frame < clip.FrameCount; frame++)
        {
            var sourcePose = SomaAdapter.Decode(
                clip.Frames[frame],
                clip.RotationConvention,
                clip.RestReference,
                out var decodeDiagnostics);
            foreach (var diagnostic in decodeDiagnostics)
            {
                rawDiagnostics++;
                AddRaw(raw, diagnostic, frame);
            }

            var transfer = RetargetCore.Transfer(sourcePose, source, target);
            foreach (var diagnostic in transfer.Diagnostics)
            {
                rawDiagnostics++;
                AddRaw(raw, diagnostic, frame);
            }
        }

        var result = TransferClip.Transfer(clip, target);
        Assert.Equal(target, result.Target);
        Assert.Equal(clip.Name, result.Name);
        Assert.Equal(clip.Fps, result.Fps);
        Assert.Equal(clip.FrameCount, result.FrameCount);
        Assert.True(raw.Count < rawDiagnostics, "the fixture clip should produce repeating diagnostics");
        Assert.Equal(raw.Count, result.Diagnostics.Count);
        Assert.Equal(rawDiagnostics, result.Diagnostics.Sum(d => d.OccurrenceCount));

        foreach (var (key, expected) in raw)
        {
            var entry = result.Diagnostics.Single(d => d.Code == key.Code && d.Joint == key.Joint);
            Assert.Equal(expected.Severity, entry.Severity);
            Assert.Equal(expected.Message, entry.Message);
            Assert.Equal(expected.FirstFrame, entry.FirstFrame);
            Assert.Equal(expected.Count, entry.OccurrenceCount);
        }

        var neck2 = result.Diagnostics.Single(d => d.Code == DiagnosticCodes.InterpolatedJoint && d.Joint == HumanoidJoint.Neck2);
        Assert.Equal(0, neck2.FirstFrame);
        Assert.Equal(clip.FrameCount, neck2.OccurrenceCount);
    }

    [Fact]
    public void TransferClip_KeepsTheFirstFrameWhereANewDiagnosticAppears()
    {
        var clip = LoadSomaClip("pose_puppet.json", canonicalize6D: true);
        var first = clip.Frames[0];
        var rotations = (Quaternion[])first.GlobalRotations.Clone();
        rotations[0] = new Quaternion(float.NaN, 0f, 0f, 1f);
        var broken = new SomaPose((Vector3[])first.Positions.Clone(), rotations);
        var synthetic = new SomaClip(
            "broken",
            30f,
            new[] { first, broken, broken },
            rotationConvention: clip.RotationConvention,
            restReference: clip.RestReference);

        var result = TransferClip.Transfer(synthetic, TestRigs.DefaultSkeleton);
        var nonFinite = result.Diagnostics.Single(d => d.Code == DiagnosticCodes.SomaNonFinitePose);
        Assert.Equal(1, nonFinite.FirstFrame);
        Assert.Equal(2, nonFinite.OccurrenceCount);
        Assert.Equal(3, result.FrameCount);
    }

    [Fact]
    public void VrmaExporter_Exports_AClipResult_AtTheClipFrameRate()
    {
        var clip = LoadSomaClip("pose_puppet.json", canonicalize6D: true);
        var target = TestRigs.DefaultSkeleton;
        var result = TransferClip.Transfer(clip, target);
        var bytes = VrmaExporter.Export(target, result);

        var path = Path.Combine(Path.GetTempPath(), $"vrma-clip-{Guid.NewGuid():N}.vrma");
        try
        {
            VrmaExporter.WriteFile(path, target, result);
            Assert.Equal(bytes, File.ReadAllBytes(path));
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }

        var readBack = VrmaReader.Read(bytes);
        Assert.True(readBack.IsValid, string.Join(Environment.NewLine, readBack.Diagnostics));
        Assert.Equal(result.FrameCount, readBack.Samples.Count);
        AssertMath.ValueNear(0.0, readBack.SampleTimes[0], 1e-6, "sample 0 time");
        AssertMath.ValueNear(1.0 / clip.Fps, readBack.SampleTimes[1], 1e-6, "sample 1 time");
        AssertMath.ValueNear((result.FrameCount - 1) / clip.Fps, readBack.SampleTimes[^1], 1e-6, "last sample time");
    }

    private static SomaClip LoadSomaClip(string clipFile, bool canonicalize6D = false)
    {
        var source = SourceClip.Load(Path.Combine(AppContext.BaseDirectory, "demo-clips", clipFile));
        var clip = source.ToSomaClip();
        if (!canonicalize6D)
        {
            return clip;
        }

        var frames = new SomaPose[clip.FrameCount];
        for (var frame = 0; frame < clip.FrameCount; frame++)
        {
            var sourcePose = clip.Frames[frame];
            var rotation6D = SomaAdapter.ToRotation6D(sourcePose);
            frames[frame] = SomaAdapter.FromRotation6D(rotation6D, sourcePose.Positions, out _);
        }

        return new SomaClip(clip.Name, clip.Fps, frames, clip.ContactLabelsPerFrame, clip.Phases, clip.Captures);
    }

    private static List<Pose> RawTransferFrames(SomaClip clip, Skeleton target)
    {
        var source = SomaAdapter.GetSkeleton(clip.RestReference);
        var poses = new List<Pose>(clip.FrameCount);
        for (var frame = 0; frame < clip.FrameCount; frame++)
        {
            var sourcePose = SomaAdapter.Decode(clip.Frames[frame], clip.RotationConvention, clip.RestReference);
            poses.Add(RetargetCore.Transfer(sourcePose, source, target).Pose);
        }

        return poses;
    }

    private static void AddRaw(
        Dictionary<(string Code, HumanoidJoint? Joint), (int Count, int FirstFrame, DiagnosticSeverity Severity, string Message)> raw,
        Diagnostic diagnostic,
        int frame)
    {
        var key = (diagnostic.Code, diagnostic.Joint);
        if (raw.TryGetValue(key, out var entry))
        {
            raw[key] = (entry.Count + 1, entry.FirstFrame, entry.Severity, entry.Message);
        }
        else
        {
            raw[key] = (1, frame, diagnostic.Severity, diagnostic.Message);
        }
    }
}
