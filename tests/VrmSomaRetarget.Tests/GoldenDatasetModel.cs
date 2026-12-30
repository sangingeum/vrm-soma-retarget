using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using VrmSomaRetarget.Clips;
using VrmSomaRetarget.Producers;

namespace VrmSomaRetarget.Tests;

internal static class GoldenDatasetSchema
{
    public const string Version = "golden-dataset/1";
    public const double PositionToleranceMetres = 1e-5;
    public const double RotationToleranceDegrees = 1e-3;
    public const double ScaleTolerance = 1e-5;
    public const double MetricDegreesTolerance = 1e-3;
    public const double MetricMetresTolerance = 1e-5;
    public const double MetricRatioTolerance = 1e-5;

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };
}

internal sealed record GoldenTolerances(
    double PositionMetres,
    double RotationDegrees,
    double Scale,
    double MetricDegrees,
    double MetricMetres,
    double MetricRatio);

internal sealed record GoldenFixtureIdentity(
    string Name,
    string File,
    string Sha256,
    string VrmVersion,
    double HeightMetres,
    double HipHeightMetres,
    int JointCount,
    Dictionary<string, int> Diagnostics);

internal sealed record GoldenManifest(
    string SchemaVersion,
    string SomaRestReference,
    GoldenTolerances Tolerances,
    List<GoldenFixtureIdentity> Fixtures);

internal sealed record GoldenJointRest(
    string Joint,
    string? Parent,
    double[] LocalPosition,
    double[] WorldPosition,
    double[] LocalRotation,
    double[] WorldRotation);

internal sealed record GoldenFixtureRestPose(
    string Fixture,
    int JointCount,
    List<GoldenJointRest> Joints);

internal sealed record GoldenRestPosesDocument(
    string SchemaVersion,
    List<GoldenFixtureRestPose> Fixtures);

internal sealed record GoldenClipDiagnosticEntry(
    string Code,
    string Severity,
    string? Joint,
    int FirstFrame,
    int OccurrenceCount);

internal sealed record GoldenSourceRelativeSummary(
    double MaxSegmentDirectionErrorDegrees,
    string? WorstSegment,
    int WorstSegmentFrame,
    double PlantedFootHeightErrorMetres,
    double PlantedFootDriftMetres,
    double LowestSoleGapMinMetres,
    double LowestSoleGapMaxMetres,
    double HandPositionErrorArmLengths);

internal sealed record GoldenVrmaReadbackSummary(
    int VrmaByteLength,
    int VrmaJointCount,
    int ReadbackFrameCount,
    double ReadbackMaxPositionDiffMetres,
    double ReadbackMaxRotationDiffDegrees);

internal sealed record GoldenSinglePoseTransfer(
    double RootScale,
    Dictionary<string, int> Diagnostics,
    double[] RootTranslation,
    Dictionary<string, double[]> WorldPositions,
    Dictionary<string, double[]> LocalRotations,
    GoldenVrmaReadbackSummary VrmaReadback);

internal sealed record GoldenClipTransferSummary(
    int FrameCount,
    double RootScale,
    int SignFlipCount,
    bool UsedSoma77Expansion,
    bool UsedContactIk,
    List<GoldenClipDiagnosticEntry> ClipDiagnostics,
    GoldenSourceRelativeSummary SourceRelative,
    int SampleFrame,
    double[] SampleRootTranslation,
    Dictionary<string, double[]> SampleJointPositions,
    GoldenVrmaReadbackSummary? VrmaReadback);

internal sealed record GoldenSomaToVrmFixture(
    string Fixture,
    GoldenSinglePoseTransfer ModeratePose,
    GoldenClipTransferSummary WalkDemoFk,
    GoldenClipTransferSummary WalkDemoSoma77,
    GoldenClipTransferSummary WalkDemoContactIk);

internal sealed record GoldenSomaToVrmDocument(
    string SchemaVersion,
    string ClipName,
    int SampleFrame,
    List<GoldenSomaToVrmFixture> Fixtures);

internal sealed record GoldenCrossRigPair(
    string Source,
    string Target,
    int MappedJointCount,
    double SourceToSomaScale,
    double SomaToTargetScale,
    double RootScale,
    double MaxWorldDeltaDegrees,
    double FkPositionErrorMetres,
    double BoneLengthDeviation,
    double RootDisplacementErrorMetres,
    double[] TargetRootTranslation,
    Dictionary<string, int> Diagnostics);

internal sealed record GoldenCrossRigDocument(
    string SchemaVersion,
    int PairCount,
    List<GoldenCrossRigPair> Pairs);

internal sealed record GoldenProducerRetarget(
    string TargetFixture,
    double RootScale,
    bool UsedSoma77Expansion,
    List<GoldenClipDiagnosticEntry> ClipDiagnostics,
    GoldenSourceRelativeSummary SourceRelative,
    GoldenVrmaReadbackSummary VrmaReadback);

internal sealed record GoldenMotionBricksEntry(
    string File,
    string Sha256,
    int RawFrameCount,
    int ValidFrameCount,
    double Fps,
    string Convention,
    string RestReference,
    Dictionary<string, int> DecodeDiagnostics,
    double[] Frame0Root,
    double[] MidFrameRoot,
    List<GoldenProducerRetarget> Retargets);

internal sealed record GoldenKimodoEntry(
    string File,
    string Sha256,
    int FrameCount,
    double Fps,
    string Convention,
    bool HasClip77,
    Dictionary<string, int> DecodeDiagnostics,
    double[] Frame0Root,
    double[] MidFrameRoot,
    List<GoldenProducerRetarget> NativeSoma77Retargets);

internal sealed record GoldenProducersDocument(
    string SchemaVersion,
    GoldenMotionBricksEntry MotionBricks,
    GoldenKimodoEntry Kimodo);

internal static class GoldenDatasetBuilder
{
    private const int WalkSampleFrame = 45;

    private static readonly HumanoidJoint[] WalkSampleJoints =
    {
        HumanoidJoint.Hips,
        HumanoidJoint.Head,
        HumanoidJoint.LeftHand,
        HumanoidJoint.RightHand,
        HumanoidJoint.LeftFoot,
        HumanoidJoint.RightFoot,
        HumanoidJoint.LeftToes,
        HumanoidJoint.RightToes,
    };

    private static readonly HumanoidJoint[] FingerSampleJoints =
    {
        HumanoidJoint.LeftThumbDistal,
        HumanoidJoint.LeftIndexDistal,
        HumanoidJoint.LeftMiddleDistal,
        HumanoidJoint.RightThumbDistal,
        HumanoidJoint.RightIndexDistal,
        HumanoidJoint.RightMiddleDistal,
    };

    private static readonly string[] ProducerTargetFixtures =
    {
        "humanis-default.vrm",
        "Sakurada_Fumiriya.vrm",
    };

    public static GoldenManifest BuildManifest()
    {
        var fixtures = new List<GoldenFixtureIdentity>();
        foreach (var file in TestRigs.AllFixtureFiles)
        {
            var path = TestPaths.Fixture(file);
            var model = LoadModel(file);
            var skeleton = model.Skeleton!;
            fixtures.Add(new GoldenFixtureIdentity(
                Name: Path.GetFileNameWithoutExtension(file),
                File: file,
                Sha256: ComputeSha256(path),
                VrmVersion: model.Version?.ToString() ?? "Unknown",
                HeightMetres: Round6(model.Height),
                HipHeightMetres: Round6(skeleton.HipHeight),
                JointCount: skeleton.Count,
                Diagnostics: CountDiagnostics(model.Diagnostics)));
        }

        return new GoldenManifest(
            SchemaVersion: GoldenDatasetSchema.Version,
            SomaRestReference: SomaRestReference.ProducerTpose.ToString(),
            Tolerances: new GoldenTolerances(
                GoldenDatasetSchema.PositionToleranceMetres,
                GoldenDatasetSchema.RotationToleranceDegrees,
                GoldenDatasetSchema.ScaleTolerance,
                GoldenDatasetSchema.MetricDegreesTolerance,
                GoldenDatasetSchema.MetricMetresTolerance,
                GoldenDatasetSchema.MetricRatioTolerance),
            Fixtures: fixtures);
    }

    public static GoldenRestPosesDocument BuildRestPoses()
    {
        var fixtures = new List<GoldenFixtureRestPose>();
        foreach (var file in TestRigs.AllFixtureFiles)
        {
            var skeleton = TestRigs.SkeletonFor(file);
            var restPose = skeleton.RestPose();
            var worldPositions = skeleton.JointPositions(restPose);
            var worldRotations = skeleton.WorldRotations(restPose);
            var joints = new List<GoldenJointRest>(skeleton.Count);
            for (var i = 0; i < skeleton.Count; i++)
            {
                var parent = skeleton.ParentOf(i);
                joints.Add(new GoldenJointRest(
                    Joint: skeleton.SemanticOf(i).ToString(),
                    Parent: parent >= 0 ? skeleton.SemanticOf(parent).ToString() : null,
                    LocalPosition: Vec3(skeleton.RestLocalPosition(i)),
                    WorldPosition: Vec3(worldPositions[i]),
                    LocalRotation: Quat(skeleton.RestLocalRotation(i)),
                    WorldRotation: Quat(worldRotations[i])));
            }

            fixtures.Add(new GoldenFixtureRestPose(
                Fixture: Path.GetFileNameWithoutExtension(file),
                JointCount: skeleton.Count,
                Joints: joints));
        }

        return new GoldenRestPosesDocument(GoldenDatasetSchema.Version, fixtures);
    }

    public static GoldenSomaToVrmDocument BuildSomaToVrm()
    {
        var moderateSoma = TestPoses.ModerateSomaPose();
        var walkClipPath = Path.Combine(AppContext.BaseDirectory, "demo-clips", "source-clip-demo.json");
        var walkClip = SourceClip.Load(walkClipPath).ToSomaClip();
        var walkSourcePoses = DecodeSomaFrames(walkClip);
        var walkPlanted = walkClip.ContactLabelsPerFrame;

        var fixtures = new List<GoldenSomaToVrmFixture>();
        foreach (var file in TestRigs.AllFixtureFiles)
        {
            var target = TestRigs.SkeletonFor(file);
            var single = RetargetCore.Transfer(moderateSoma, SomaAdapter.Skeleton, target);
            var singlePositions = target.JointPositions(single.Pose);
            var worldPosMap = new Dictionary<string, double[]>(target.Count, StringComparer.Ordinal);
            var localRotMap = new Dictionary<string, double[]>(target.Count, StringComparer.Ordinal);
            for (var i = 0; i < target.Count; i++)
            {
                var name = target.SemanticOf(i).ToString();
                worldPosMap[name] = Vec3(singlePositions[i]);
                localRotMap[name] = Quat(single.Pose.LocalRotations[i]);
            }

            var singleVrma = VrmaExporter.Export(target, single.Pose);
            var singleReadback = MeasureVrmaReadback(singleVrma, target, new[] { single.Pose });

            var fkTransfer = TransferClip.Transfer(walkClip, target);
            var fkSummary = SummarizeClipTransfer(
                fkTransfer,
                SomaAdapter.Skeleton,
                target,
                walkSourcePoses,
                walkPlanted,
                walkClip.Fps,
                WalkSampleFrame,
                WalkSampleJoints,
                includeVrma: false);

            var expandedTransfer = TransferClip.TransferExpanded(walkClip, target);
            var expandedSummary = SummarizeClipTransfer(
                expandedTransfer,
                SomaAdapter.Skeleton,
                target,
                walkSourcePoses,
                walkPlanted,
                walkClip.Fps,
                WalkSampleFrame,
                FingerSampleJoints,
                includeVrma: true);

            var ikTransfer = TransferClip.Transfer(walkClip, target, new ContactIkOptions());
            var ikSummary = SummarizeClipTransfer(
                ikTransfer,
                SomaAdapter.Skeleton,
                target,
                walkSourcePoses,
                walkPlanted,
                walkClip.Fps,
                WalkSampleFrame,
                WalkSampleJoints,
                includeVrma: false);

            fixtures.Add(new GoldenSomaToVrmFixture(
                Fixture: Path.GetFileNameWithoutExtension(file),
                ModeratePose: new GoldenSinglePoseTransfer(
                    RootScale: Round6(single.RootScale),
                    Diagnostics: CountDiagnostics(single.Diagnostics),
                    RootTranslation: Vec3(single.Pose.RootTranslation),
                    WorldPositions: worldPosMap,
                    LocalRotations: localRotMap,
                    VrmaReadback: singleReadback),
                WalkDemoFk: fkSummary,
                WalkDemoSoma77: expandedSummary,
                WalkDemoContactIk: ikSummary));
        }

        return new GoldenSomaToVrmDocument(
            SchemaVersion: GoldenDatasetSchema.Version,
            ClipName: walkClip.Name ?? "soma_walk_demo",
            SampleFrame: WalkSampleFrame,
            Fixtures: fixtures);
    }

    public static GoldenCrossRigDocument BuildCrossRigPairs()
    {
        var pairs = new List<GoldenCrossRigPair>();
        var soma = SomaAdapter.Skeleton;

        foreach (var sourceFile in TestRigs.AllFixtureFiles)
        {
            var source = TestRigs.SkeletonFor(sourceFile);
            var sourcePose = TestPoses.ModerateVrmPose(source);
            var sourceDeltas = source.WorldDeltas(sourcePose);
            var sourceRootDisp = sourcePose.RootTranslation - source.RestPosition(source.RootIndex);

            var toSoma = RetargetCore.Transfer(sourcePose, source, soma);
            var somaPose = SomaAdapter.Encode(toSoma.Pose);
            var rotations6D = SomaAdapter.ToRotation6D(somaPose);
            var tensorPose = SomaAdapter.FromRotation6D(rotations6D, somaPose.Positions, out var tensorDiagnostics);
            var somaCanonical = SomaAdapter.Decode(tensorPose);

            foreach (var targetFile in TestRigs.AllFixtureFiles)
            {
                if (string.Equals(sourceFile, targetFile, StringComparison.Ordinal))
                {
                    continue;
                }

                var target = TestRigs.SkeletonFor(targetFile);
                var toTarget = RetargetCore.Transfer(somaCanonical, soma, target);

                var allDiagnostics = toSoma.Diagnostics
                    .Concat(tensorDiagnostics)
                    .Concat(toTarget.Diagnostics)
                    .ToList();

                var shared = SharedMappedJoints(source, target);
                var targetDeltas = target.WorldDeltas(toTarget.Pose);
                var maxWorldDelta = 0.0;
                foreach (var joint in shared)
                {
                    var angle = QuaternionMath.AngleBetweenDegrees(
                        sourceDeltas[source.IndexOf(joint)],
                        targetDeltas[target.IndexOf(joint)]);
                    maxWorldDelta = Math.Max(maxWorldDelta, angle);
                }

                var stored = toTarget.Pose.JointPositions!;
                var fresh = target.JointPositions(toTarget.Pose);
                var maxFk = 0.0;
                for (var i = 0; i < target.Count; i++)
                {
                    maxFk = Math.Max(maxFk, Vector3.Distance(fresh[i], stored[i]));
                }

                var boneDeviation = 0.0;
                for (var i = 0; i < target.Count; i++)
                {
                    var parent = target.ParentOf(i);
                    if (parent < 0)
                    {
                        continue;
                    }

                    var restLen = target.BoneLength(i);
                    if (restLen <= 1e-6f)
                    {
                        continue;
                    }

                    var posedLen = Vector3.Distance(fresh[i], fresh[parent]);
                    boneDeviation = Math.Max(boneDeviation, Math.Abs(posedLen - restLen) / restLen);
                }

                var overallScale = target.HipHeight / source.HipHeight;
                var expectedRootDisp = sourceRootDisp * overallScale;
                var actualRootDisp = toTarget.Pose.RootTranslation - target.RestPosition(target.RootIndex);
                var rootError = Vector3.Distance(expectedRootDisp, actualRootDisp);

                pairs.Add(new GoldenCrossRigPair(
                    Source: Path.GetFileNameWithoutExtension(sourceFile),
                    Target: Path.GetFileNameWithoutExtension(targetFile),
                    MappedJointCount: shared.Count,
                    SourceToSomaScale: Round6(toSoma.RootScale),
                    SomaToTargetScale: Round6(toTarget.RootScale),
                    RootScale: Round6(overallScale),
                    MaxWorldDeltaDegrees: Round6(maxWorldDelta),
                    FkPositionErrorMetres: Round6(maxFk),
                    BoneLengthDeviation: Round6(boneDeviation),
                    RootDisplacementErrorMetres: Round6(rootError),
                    TargetRootTranslation: Vec3(toTarget.Pose.RootTranslation),
                    Diagnostics: CountDiagnostics(allDiagnostics)));
            }
        }

        return new GoldenCrossRigDocument(GoldenDatasetSchema.Version, pairs.Count, pairs);
    }

    public static GoldenProducersDocument BuildProducers()
    {
        var mbPath = ProducerFixture("motionbricks-pred-global-motions.npz");
        var archive = NpzArchive.ReadFile(mbPath);
        if (!archive.TryGet("pred_global_motions", out var motionArray) ||
            !archive.TryGet("pred_num_tokens", out var tokenArray))
        {
            throw new InvalidOperationException("MotionBricks fixture archive is missing required arrays.");
        }

        var rawFrames = motionArray.Shape[0];
        var predNumTokens = tokenArray.AsInt32()[0];
        var tensor = new SomaMotionBricksTensor(motionArray.AsFloat32(), rawFrames, predNumTokens);
        var mbDecoded = SomaMotionBricksDecoder.Decode(tensor, new SomaMotionBricksDecodeOptions { Name = "motionbricks-golden" });
        var mbClip = mbDecoded.Clip!;
        var mbSourcePoses = DecodeSomaFrames(mbClip);

        var mbRetargets = new List<GoldenProducerRetarget>();
        foreach (var file in ProducerTargetFixtures)
        {
            var target = TestRigs.SkeletonFor(file);
            var transfer = TransferClip.Transfer(mbClip, target);
            var report = SourceRelativeMetrics.Evaluate(
                SomaAdapter.GetSkeleton(mbClip.RestReference),
                target,
                mbSourcePoses,
                transfer.Poses,
                mbClip.ContactLabelsPerFrame,
                mbClip.Fps);
            var vrma = VrmaExporter.Export(target, transfer);
            var readback = MeasureVrmaReadback(vrma, target, transfer.Poses);
            mbRetargets.Add(new GoldenProducerRetarget(
                TargetFixture: Path.GetFileNameWithoutExtension(file),
                RootScale: Round6(transfer.RootScale),
                UsedSoma77Expansion: transfer.Soma77Applied,
                ClipDiagnostics: FormatClipDiagnostics(transfer.Diagnostics),
                SourceRelative: SummarizeSourceRelative(report),
                VrmaReadback: readback));
        }

        var motionBricks = new GoldenMotionBricksEntry(
            File: "motionbricks-pred-global-motions.npz",
            Sha256: ComputeSha256(mbPath),
            RawFrameCount: mbDecoded.RawFrameCount,
            ValidFrameCount: mbDecoded.ValidFrameCount,
            Fps: Round6(mbClip.Fps),
            Convention: mbClip.RotationConvention.ToString(),
            RestReference: mbClip.RestReference.ToString(),
            DecodeDiagnostics: CountDiagnostics(mbDecoded.Diagnostics),
            Frame0Root: Vec3(mbClip.Frames[0].Positions[0]),
            MidFrameRoot: Vec3(mbClip.Frames[mbClip.FrameCount / 2].Positions[0]),
            Retargets: mbRetargets);

        var kimodoPath = ProducerFixture("kimodo-somaskel77.npz");
        var kimodoResult = KimodoNpzReader.ReadFile(kimodoPath);
        var kimodoClip = kimodoResult.Clip!;
        var kimodoClip77 = kimodoResult.Clip77!;
        var kimodoSourcePoses = DecodeSomaFrames(kimodoClip);

        var kimodoRetargets = new List<GoldenProducerRetarget>();
        foreach (var file in ProducerTargetFixtures)
        {
            var target = TestRigs.SkeletonFor(file);
            var transfer = TransferClip.Transfer(kimodoClip77, target);
            var report = SourceRelativeMetrics.Evaluate(
                SomaAdapter.GetSkeleton(kimodoClip.RestReference),
                target,
                kimodoSourcePoses,
                transfer.Poses,
                kimodoClip.ContactLabelsPerFrame,
                kimodoClip.Fps);
            var vrma = VrmaExporter.Export(target, transfer);
            var readback = MeasureVrmaReadback(vrma, target, transfer.Poses);
            kimodoRetargets.Add(new GoldenProducerRetarget(
                TargetFixture: Path.GetFileNameWithoutExtension(file),
                RootScale: Round6(transfer.RootScale),
                UsedSoma77Expansion: transfer.Soma77Applied,
                ClipDiagnostics: FormatClipDiagnostics(transfer.Diagnostics),
                SourceRelative: SummarizeSourceRelative(report),
                VrmaReadback: readback));
        }

        var kimodo = new GoldenKimodoEntry(
            File: "kimodo-somaskel77.npz",
            Sha256: ComputeSha256(kimodoPath),
            FrameCount: kimodoClip.FrameCount,
            Fps: Round6(kimodoClip.Fps),
            Convention: kimodoClip.RotationConvention.ToString(),
            HasClip77: kimodoResult.Clip77 is not null,
            DecodeDiagnostics: CountDiagnostics(kimodoResult.Diagnostics),
            Frame0Root: Vec3(kimodoClip.Frames[0].Positions[0]),
            MidFrameRoot: Vec3(kimodoClip.Frames[kimodoClip.FrameCount / 2].Positions[0]),
            NativeSoma77Retargets: kimodoRetargets);

        return new GoldenProducersDocument(GoldenDatasetSchema.Version, motionBricks, kimodo);
    }

    private static GoldenClipTransferSummary SummarizeClipTransfer(
        TransferClipResult transfer,
        Skeleton sourceSkeleton,
        Skeleton targetSkeleton,
        IReadOnlyList<Pose> sourcePoses,
        IReadOnlyList<IReadOnlyCollection<HumanoidJoint>?>? planted,
        float fps,
        int sampleFrame,
        HumanoidJoint[] sampleJoints,
        bool includeVrma)
    {
        var report = SourceRelativeMetrics.Evaluate(
            sourceSkeleton,
            targetSkeleton,
            sourcePoses,
            transfer.Poses,
            planted,
            fps);

        var samplePose = transfer.Poses[sampleFrame];
        var sampleWorld = targetSkeleton.JointPositions(samplePose);
        var positions = new Dictionary<string, double[]>(StringComparer.Ordinal);
        foreach (var joint in sampleJoints)
        {
            if (targetSkeleton.Has(joint))
            {
                positions[joint.ToString()] = Vec3(sampleWorld[targetSkeleton.IndexOf(joint)]);
            }
        }

        GoldenVrmaReadbackSummary? vrmaReadback = null;
        if (includeVrma)
        {
            var vrmaBytes = VrmaExporter.Export(targetSkeleton, transfer);
            vrmaReadback = MeasureVrmaReadback(vrmaBytes, targetSkeleton, transfer.Poses);
        }

        return new GoldenClipTransferSummary(
            FrameCount: transfer.Poses.Count,
            RootScale: Round6(transfer.RootScale),
            SignFlipCount: QuaternionSignContinuity.CountSignFlips(transfer.Poses),
            UsedSoma77Expansion: transfer.Soma77Applied,
            UsedContactIk: transfer.ContactIkApplied,
            ClipDiagnostics: FormatClipDiagnostics(transfer.Diagnostics),
            SourceRelative: SummarizeSourceRelative(report),
            SampleFrame: sampleFrame,
            SampleRootTranslation: Vec3(samplePose.RootTranslation),
            SampleJointPositions: positions,
            VrmaReadback: vrmaReadback);
    }

    private static GoldenVrmaReadbackSummary MeasureVrmaReadback(
        byte[] vrmaBytes,
        Skeleton target,
        IReadOnlyList<Pose> expectedFrames)
    {
        var readback = VrmaReader.Read(vrmaBytes);
        if (!readback.IsValid || readback.Skeleton is null)
        {
            throw new InvalidOperationException(
                "VrmaReader failed on exported golden VRMA: " + string.Join("; ", readback.Diagnostics));
        }

        var vrmaSkel = readback.Skeleton;
        var maxPosDiff = 0.0;
        var maxRotDiff = 0.0;
        for (var f = 0; f < Math.Min(expectedFrames.Count, readback.Samples.Count); f++)
        {
            var expectedPos = target.JointPositions(expectedFrames[f]);
            var actualPos = vrmaSkel.JointPositions(readback.Samples[f]);
            var expectedRot = target.WorldRotations(expectedFrames[f]);
            var actualRot = vrmaSkel.WorldRotations(readback.Samples[f]);

            for (var i = 0; i < vrmaSkel.Count; i++)
            {
                var semantic = vrmaSkel.SemanticOf(i);
                if (!target.Has(semantic))
                {
                    continue;
                }

                var targetIndex = target.IndexOf(semantic);
                maxPosDiff = Math.Max(maxPosDiff, Vector3.Distance(expectedPos[targetIndex], actualPos[i]));
                maxRotDiff = Math.Max(maxRotDiff, QuaternionMath.AngleBetweenDegrees(expectedRot[targetIndex], actualRot[i]));
            }
        }

        return new GoldenVrmaReadbackSummary(
            VrmaByteLength: vrmaBytes.Length,
            VrmaJointCount: vrmaSkel.Count,
            ReadbackFrameCount: readback.Samples.Count,
            ReadbackMaxPositionDiffMetres: Round6(maxPosDiff),
            ReadbackMaxRotationDiffDegrees: Round6(maxRotDiff));
    }

    private static GoldenSourceRelativeSummary SummarizeSourceRelative(SourceRelativeReport report)
        => new(
            MaxSegmentDirectionErrorDegrees: Round6(report.MaxSegmentDirectionErrorDegrees),
            WorstSegment: report.WorstSegment?.ToString(),
            WorstSegmentFrame: report.WorstSegmentFrame,
            PlantedFootHeightErrorMetres: Round6(report.PlantedFootHeightErrorMetres),
            PlantedFootDriftMetres: Round6(report.PlantedFootDriftMetres),
            LowestSoleGapMinMetres: Round6(report.LowestSoleGapMinMetres),
            LowestSoleGapMaxMetres: Round6(report.LowestSoleGapMaxMetres),
            HandPositionErrorArmLengths: Round6(report.HandPositionErrorArmLengths));

    private static List<Pose> DecodeSomaFrames(SomaClip clip)
    {
        var poses = new List<Pose>(clip.FrameCount);
        foreach (var frame in clip.Frames)
        {
            poses.Add(SomaAdapter.Decode(frame, clip.RotationConvention, clip.RestReference));
        }

        return poses;
    }

    private static List<HumanoidJoint> SharedMappedJoints(Skeleton source, Skeleton target)
    {
        var list = new List<HumanoidJoint>();
        foreach (var joint in HumanoidMapping.VrmVocabulary)
        {
            if (HumanoidMapping.TryGetSomaCounterpart(joint, out _) && source.Has(joint) && target.Has(joint))
            {
                list.Add(joint);
            }
        }

        return list;
    }

    private static VrmModel LoadModel(string fixtureFile) => fixtureFile switch
    {
        "humanis-default.vrm" => TestRigs.Default,
        "humanis-wick.vrm" => TestRigs.Wick,
        "VRM1_Constraint_Twist_Sample.vrm" => TestRigs.ConstraintTwist,
        "Seed-san.vrm" => TestRigs.SeedSan,
        "Sendagaya_Shibu.vrm" => TestRigs.Shibu,
        "Sakurada_Fumiriya.vrm" => TestRigs.Fumiriya,
        "Sendagaya_Shino.vrm" => TestRigs.Shino,
        _ => throw new ArgumentOutOfRangeException(nameof(fixtureFile), fixtureFile, "unknown fixture"),
    };

    private static string ProducerFixture(string fileName)
        => Path.Combine(AppContext.BaseDirectory, "fixtures", "producers", fileName);

    private static Dictionary<string, int> CountDiagnostics(IReadOnlyList<Diagnostic> diagnostics)
    {
        var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var d in diagnostics)
        {
            counts[d.Code] = counts.TryGetValue(d.Code, out var n) ? n + 1 : 1;
        }

        return new Dictionary<string, int>(counts, StringComparer.Ordinal);
    }

    private static List<GoldenClipDiagnosticEntry> FormatClipDiagnostics(IReadOnlyList<ClipDiagnostic> diagnostics)
        => diagnostics
            .OrderBy(d => d.Code, StringComparer.Ordinal)
            .ThenBy(d => d.Joint?.ToString() ?? string.Empty, StringComparer.Ordinal)
            .ThenBy(d => d.FirstFrame)
            .Select(d => new GoldenClipDiagnosticEntry(
                d.Code,
                d.Severity.ToString(),
                d.Joint?.ToString(),
                d.FirstFrame,
                d.OccurrenceCount))
            .ToList();

    private static string ComputeSha256(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    private static double Round6(double value) => Math.Round(value, 6, MidpointRounding.AwayFromZero);

    private static double[] Vec3(Vector3 v) => new[] { Round6(v.X), Round6(v.Y), Round6(v.Z) };

    private static double[] Quat(Quaternion q)
    {
        var n = QuaternionMath.Normalize(q);
        // Canonical sign (first non-zero component positive) for stable human-readable JSON diffs.
        if (n.W < -1e-7f ||
            (Math.Abs(n.W) <= 1e-7f && n.X < -1e-7f) ||
            (Math.Abs(n.W) <= 1e-7f && Math.Abs(n.X) <= 1e-7f && n.Y < -1e-7f) ||
            (Math.Abs(n.W) <= 1e-7f && Math.Abs(n.X) <= 1e-7f && Math.Abs(n.Y) <= 1e-7f && n.Z < 0f))
        {
            n = new Quaternion(-n.X, -n.Y, -n.Z, -n.W);
        }

        return new[] { Round6(n.X), Round6(n.Y), Round6(n.Z), Round6(n.W) };
    }
}

internal static class GoldenDatasetComparer
{
    public static List<string> CompareManifest(GoldenManifest expected, GoldenManifest actual)
    {
        var diffs = new List<string>();
        CompareString("manifest.schemaVersion", expected.SchemaVersion, actual.SchemaVersion, diffs);
        CompareString("manifest.somaRestReference", expected.SomaRestReference, actual.SomaRestReference, diffs);
        CompareInt("manifest.fixtures.count", expected.Fixtures.Count, actual.Fixtures.Count, diffs);

        var count = Math.Min(expected.Fixtures.Count, actual.Fixtures.Count);
        for (var i = 0; i < count; i++)
        {
            var e = expected.Fixtures[i];
            var a = actual.Fixtures[i];
            var p = $"manifest.fixtures[{e.Name}]";
            CompareString($"{p}.name", e.Name, a.Name, diffs);
            CompareString($"{p}.file", e.File, a.File, diffs);
            CompareString($"{p}.sha256", e.Sha256, a.Sha256, diffs);
            CompareString($"{p}.vrmVersion", e.VrmVersion, a.VrmVersion, diffs);
            CompareNumber($"{p}.heightMetres", e.HeightMetres, a.HeightMetres, GoldenDatasetSchema.PositionToleranceMetres, diffs);
            CompareNumber($"{p}.hipHeightMetres", e.HipHeightMetres, a.HipHeightMetres, GoldenDatasetSchema.PositionToleranceMetres, diffs);
            CompareInt($"{p}.jointCount", e.JointCount, a.JointCount, diffs);
            CompareDiagnosticMap($"{p}.diagnostics", e.Diagnostics, a.Diagnostics, diffs);
        }

        return diffs;
    }

    public static List<string> CompareRestPoses(GoldenRestPosesDocument expected, GoldenRestPosesDocument actual)
    {
        var diffs = new List<string>();
        CompareString("restPoses.schemaVersion", expected.SchemaVersion, actual.SchemaVersion, diffs);
        CompareInt("restPoses.fixtures.count", expected.Fixtures.Count, actual.Fixtures.Count, diffs);

        var count = Math.Min(expected.Fixtures.Count, actual.Fixtures.Count);
        for (var i = 0; i < count; i++)
        {
            var ef = expected.Fixtures[i];
            var af = actual.Fixtures[i];
            var p = $"restPoses[{ef.Fixture}]";
            CompareString($"{p}.fixture", ef.Fixture, af.Fixture, diffs);
            CompareInt($"{p}.jointCount", ef.JointCount, af.JointCount, diffs);
            CompareInt($"{p}.joints.count", ef.Joints.Count, af.Joints.Count, diffs);

            var jc = Math.Min(ef.Joints.Count, af.Joints.Count);
            for (var j = 0; j < jc; j++)
            {
                var ej = ef.Joints[j];
                var aj = af.Joints[j];
                var jp = $"{p}.{ej.Joint}";
                CompareString($"{jp}.joint", ej.Joint, aj.Joint, diffs);
                CompareString($"{jp}.parent", ej.Parent, aj.Parent, diffs);
                CompareVec3($"{jp}.localPosition", ej.LocalPosition, aj.LocalPosition, GoldenDatasetSchema.PositionToleranceMetres, diffs);
                CompareVec3($"{jp}.worldPosition", ej.WorldPosition, aj.WorldPosition, GoldenDatasetSchema.PositionToleranceMetres, diffs);
                CompareQuat($"{jp}.localRotation", ej.LocalRotation, aj.LocalRotation, GoldenDatasetSchema.RotationToleranceDegrees, diffs);
                CompareQuat($"{jp}.worldRotation", ej.WorldRotation, aj.WorldRotation, GoldenDatasetSchema.RotationToleranceDegrees, diffs);
            }
        }

        return diffs;
    }

    public static List<string> CompareSomaToVrm(GoldenSomaToVrmDocument expected, GoldenSomaToVrmDocument actual)
    {
        var diffs = new List<string>();
        CompareString("somaToVrm.schemaVersion", expected.SchemaVersion, actual.SchemaVersion, diffs);
        CompareString("somaToVrm.clipName", expected.ClipName, actual.ClipName, diffs);
        CompareInt("somaToVrm.sampleFrame", expected.SampleFrame, actual.SampleFrame, diffs);
        CompareInt("somaToVrm.fixtures.count", expected.Fixtures.Count, actual.Fixtures.Count, diffs);

        var count = Math.Min(expected.Fixtures.Count, actual.Fixtures.Count);
        for (var i = 0; i < count; i++)
        {
            var ef = expected.Fixtures[i];
            var af = actual.Fixtures[i];
            var p = $"somaToVrm[{ef.Fixture}]";
            CompareString($"{p}.fixture", ef.Fixture, af.Fixture, diffs);

            CompareSinglePose($"{p}.moderatePose", ef.ModeratePose, af.ModeratePose, diffs);
            CompareClipSummary($"{p}.walkDemoFk", ef.WalkDemoFk, af.WalkDemoFk, diffs);
            CompareClipSummary($"{p}.walkDemoSoma77", ef.WalkDemoSoma77, af.WalkDemoSoma77, diffs);
            CompareClipSummary($"{p}.walkDemoContactIk", ef.WalkDemoContactIk, af.WalkDemoContactIk, diffs);
        }

        return diffs;
    }

    public static List<string> CompareCrossRig(GoldenCrossRigDocument expected, GoldenCrossRigDocument actual)
    {
        var diffs = new List<string>();
        CompareString("crossRig.schemaVersion", expected.SchemaVersion, actual.SchemaVersion, diffs);
        CompareInt("crossRig.pairCount", expected.PairCount, actual.PairCount, diffs);
        CompareInt("crossRig.pairs.count", expected.Pairs.Count, actual.Pairs.Count, diffs);

        var count = Math.Min(expected.Pairs.Count, actual.Pairs.Count);
        for (var i = 0; i < count; i++)
        {
            var ep = expected.Pairs[i];
            var ap = actual.Pairs[i];
            var p = $"crossRig[{ep.Source}->{ep.Target}]";
            CompareString($"{p}.source", ep.Source, ap.Source, diffs);
            CompareString($"{p}.target", ep.Target, ap.Target, diffs);
            CompareInt($"{p}.mappedJointCount", ep.MappedJointCount, ap.MappedJointCount, diffs);
            CompareNumber($"{p}.sourceToSomaScale", ep.SourceToSomaScale, ap.SourceToSomaScale, GoldenDatasetSchema.ScaleTolerance, diffs);
            CompareNumber($"{p}.somaToTargetScale", ep.SomaToTargetScale, ap.SomaToTargetScale, GoldenDatasetSchema.ScaleTolerance, diffs);
            CompareNumber($"{p}.rootScale", ep.RootScale, ap.RootScale, GoldenDatasetSchema.ScaleTolerance, diffs);
            CompareNumber($"{p}.maxWorldDeltaDegrees", ep.MaxWorldDeltaDegrees, ap.MaxWorldDeltaDegrees, GoldenDatasetSchema.MetricDegreesTolerance, diffs);
            CompareNumber($"{p}.fkPositionErrorMetres", ep.FkPositionErrorMetres, ap.FkPositionErrorMetres, GoldenDatasetSchema.MetricMetresTolerance, diffs);
            CompareNumber($"{p}.boneLengthDeviation", ep.BoneLengthDeviation, ap.BoneLengthDeviation, GoldenDatasetSchema.MetricRatioTolerance, diffs);
            CompareNumber($"{p}.rootDisplacementErrorMetres", ep.RootDisplacementErrorMetres, ap.RootDisplacementErrorMetres, GoldenDatasetSchema.MetricMetresTolerance, diffs);
            CompareVec3($"{p}.targetRootTranslation", ep.TargetRootTranslation, ap.TargetRootTranslation, GoldenDatasetSchema.PositionToleranceMetres, diffs);
            CompareDiagnosticMap($"{p}.diagnostics", ep.Diagnostics, ap.Diagnostics, diffs);
        }

        return diffs;
    }

    public static List<string> CompareProducers(GoldenProducersDocument expected, GoldenProducersDocument actual)
    {
        var diffs = new List<string>();
        CompareString("producers.schemaVersion", expected.SchemaVersion, actual.SchemaVersion, diffs);

        var emb = expected.MotionBricks;
        var amb = actual.MotionBricks;
        CompareString("producers.motionBricks.file", emb.File, amb.File, diffs);
        CompareString("producers.motionBricks.sha256", emb.Sha256, amb.Sha256, diffs);
        CompareInt("producers.motionBricks.rawFrameCount", emb.RawFrameCount, amb.RawFrameCount, diffs);
        CompareInt("producers.motionBricks.validFrameCount", emb.ValidFrameCount, amb.ValidFrameCount, diffs);
        CompareNumber("producers.motionBricks.fps", emb.Fps, amb.Fps, GoldenDatasetSchema.ScaleTolerance, diffs);
        CompareString("producers.motionBricks.convention", emb.Convention, amb.Convention, diffs);
        CompareString("producers.motionBricks.restReference", emb.RestReference, amb.RestReference, diffs);
        CompareDiagnosticMap("producers.motionBricks.decodeDiagnostics", emb.DecodeDiagnostics, amb.DecodeDiagnostics, diffs);
        CompareVec3("producers.motionBricks.frame0Root", emb.Frame0Root, amb.Frame0Root, GoldenDatasetSchema.PositionToleranceMetres, diffs);
        CompareVec3("producers.motionBricks.midFrameRoot", emb.MidFrameRoot, amb.MidFrameRoot, GoldenDatasetSchema.PositionToleranceMetres, diffs);
        CompareProducerRetargets("producers.motionBricks.retargets", emb.Retargets, amb.Retargets, diffs);

        var ek = expected.Kimodo;
        var ak = actual.Kimodo;
        CompareString("producers.kimodo.file", ek.File, ak.File, diffs);
        CompareString("producers.kimodo.sha256", ek.Sha256, ak.Sha256, diffs);
        CompareInt("producers.kimodo.frameCount", ek.FrameCount, ak.FrameCount, diffs);
        CompareNumber("producers.kimodo.fps", ek.Fps, ak.Fps, GoldenDatasetSchema.ScaleTolerance, diffs);
        CompareString("producers.kimodo.convention", ek.Convention, ak.Convention, diffs);
        CompareBool("producers.kimodo.hasClip77", ek.HasClip77, ak.HasClip77, diffs);
        CompareDiagnosticMap("producers.kimodo.decodeDiagnostics", ek.DecodeDiagnostics, ak.DecodeDiagnostics, diffs);
        CompareVec3("producers.kimodo.frame0Root", ek.Frame0Root, ak.Frame0Root, GoldenDatasetSchema.PositionToleranceMetres, diffs);
        CompareVec3("producers.kimodo.midFrameRoot", ek.MidFrameRoot, ak.MidFrameRoot, GoldenDatasetSchema.PositionToleranceMetres, diffs);
        CompareProducerRetargets("producers.kimodo.nativeSoma77Retargets", ek.NativeSoma77Retargets, ak.NativeSoma77Retargets, diffs);

        return diffs;
    }

    public static string FormatDiffs(string fileName, List<string> diffs)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Golden dataset mismatch in tests/VrmSomaRetarget.Tests/GoldenDataset/{fileName} ({diffs.Count} difference(s)):");
        const int maxLines = 40;
        for (var i = 0; i < Math.Min(diffs.Count, maxLines); i++)
        {
            sb.Append("  - ").AppendLine(diffs[i]);
        }

        if (diffs.Count > maxLines)
        {
            sb.AppendLine($"  ... and {diffs.Count - maxLines} more difference(s).");
        }

        sb.AppendLine();
        sb.AppendLine("If this behaviour change is intentional, refresh the golden dataset with:");
        sb.AppendLine("  VRM_SOMA_UPDATE_GOLDEN_DATASET=1 dotnet test -c Release --filter GoldenDatasetTests");
        sb.AppendLine("Inspect git diff, document the reason in the commit message and CHANGELOG.md, and re-run without the env var.");
        return sb.ToString();
    }

    private static void CompareSinglePose(string prefix, GoldenSinglePoseTransfer expected, GoldenSinglePoseTransfer actual, List<string> diffs)
    {
        CompareNumber($"{prefix}.rootScale", expected.RootScale, actual.RootScale, GoldenDatasetSchema.ScaleTolerance, diffs);
        CompareDiagnosticMap($"{prefix}.diagnostics", expected.Diagnostics, actual.Diagnostics, diffs);
        CompareVec3($"{prefix}.rootTranslation", expected.RootTranslation, actual.RootTranslation, GoldenDatasetSchema.PositionToleranceMetres, diffs);
        CompareVec3Map($"{prefix}.worldPositions", expected.WorldPositions, actual.WorldPositions, GoldenDatasetSchema.PositionToleranceMetres, diffs);
        CompareQuatMap($"{prefix}.localRotations", expected.LocalRotations, actual.LocalRotations, GoldenDatasetSchema.RotationToleranceDegrees, diffs);
        CompareVrmaReadback($"{prefix}.vrmaReadback", expected.VrmaReadback, actual.VrmaReadback, diffs);
    }

    private static void CompareClipSummary(string prefix, GoldenClipTransferSummary expected, GoldenClipTransferSummary actual, List<string> diffs)
    {
        CompareInt($"{prefix}.frameCount", expected.FrameCount, actual.FrameCount, diffs);
        CompareNumber($"{prefix}.rootScale", expected.RootScale, actual.RootScale, GoldenDatasetSchema.ScaleTolerance, diffs);
        CompareInt($"{prefix}.signFlipCount", expected.SignFlipCount, actual.SignFlipCount, diffs);
        CompareBool($"{prefix}.usedSoma77Expansion", expected.UsedSoma77Expansion, actual.UsedSoma77Expansion, diffs);
        CompareBool($"{prefix}.usedContactIk", expected.UsedContactIk, actual.UsedContactIk, diffs);
        CompareClipDiagnostics($"{prefix}.clipDiagnostics", expected.ClipDiagnostics, actual.ClipDiagnostics, diffs);
        CompareSourceRelative($"{prefix}.sourceRelative", expected.SourceRelative, actual.SourceRelative, diffs);
        CompareInt($"{prefix}.sampleFrame", expected.SampleFrame, actual.SampleFrame, diffs);
        CompareVec3($"{prefix}.sampleRootTranslation", expected.SampleRootTranslation, actual.SampleRootTranslation, GoldenDatasetSchema.PositionToleranceMetres, diffs);
        CompareVec3Map($"{prefix}.sampleJointPositions", expected.SampleJointPositions, actual.SampleJointPositions, GoldenDatasetSchema.PositionToleranceMetres, diffs);
        if (expected.VrmaReadback is not null || actual.VrmaReadback is not null)
        {
            if (expected.VrmaReadback is null || actual.VrmaReadback is null)
            {
                diffs.Add($"{prefix}.vrmaReadback: presence mismatch (expected {(expected.VrmaReadback is null ? "null" : "present")}, actual {(actual.VrmaReadback is null ? "null" : "present")})");
            }
            else
            {
                CompareVrmaReadback($"{prefix}.vrmaReadback", expected.VrmaReadback, actual.VrmaReadback, diffs);
            }
        }
    }

    private static void CompareProducerRetargets(string prefix, List<GoldenProducerRetarget> expected, List<GoldenProducerRetarget> actual, List<string> diffs)
    {
        CompareInt($"{prefix}.count", expected.Count, actual.Count, diffs);
        var count = Math.Min(expected.Count, actual.Count);
        for (var i = 0; i < count; i++)
        {
            var e = expected[i];
            var a = actual[i];
            var p = $"{prefix}[{e.TargetFixture}]";
            CompareString($"{p}.targetFixture", e.TargetFixture, a.TargetFixture, diffs);
            CompareNumber($"{p}.rootScale", e.RootScale, a.RootScale, GoldenDatasetSchema.ScaleTolerance, diffs);
            CompareBool($"{p}.usedSoma77Expansion", e.UsedSoma77Expansion, a.UsedSoma77Expansion, diffs);
            CompareClipDiagnostics($"{p}.clipDiagnostics", e.ClipDiagnostics, a.ClipDiagnostics, diffs);
            CompareSourceRelative($"{p}.sourceRelative", e.SourceRelative, a.SourceRelative, diffs);
            CompareVrmaReadback($"{p}.vrmaReadback", e.VrmaReadback, a.VrmaReadback, diffs);
        }
    }

    private static void CompareSourceRelative(string prefix, GoldenSourceRelativeSummary expected, GoldenSourceRelativeSummary actual, List<string> diffs)
    {
        CompareNumber($"{prefix}.maxSegmentDirectionErrorDegrees", expected.MaxSegmentDirectionErrorDegrees, actual.MaxSegmentDirectionErrorDegrees, GoldenDatasetSchema.MetricDegreesTolerance, diffs);
        CompareString($"{prefix}.worstSegment", expected.WorstSegment, actual.WorstSegment, diffs);
        CompareInt($"{prefix}.worstSegmentFrame", expected.WorstSegmentFrame, actual.WorstSegmentFrame, diffs);
        CompareNumber($"{prefix}.plantedFootHeightErrorMetres", expected.PlantedFootHeightErrorMetres, actual.PlantedFootHeightErrorMetres, GoldenDatasetSchema.MetricMetresTolerance, diffs);
        CompareNumber($"{prefix}.plantedFootDriftMetres", expected.PlantedFootDriftMetres, actual.PlantedFootDriftMetres, GoldenDatasetSchema.MetricMetresTolerance, diffs);
        CompareNumber($"{prefix}.lowestSoleGapMinMetres", expected.LowestSoleGapMinMetres, actual.LowestSoleGapMinMetres, GoldenDatasetSchema.MetricMetresTolerance, diffs);
        CompareNumber($"{prefix}.lowestSoleGapMaxMetres", expected.LowestSoleGapMaxMetres, actual.LowestSoleGapMaxMetres, GoldenDatasetSchema.MetricMetresTolerance, diffs);
        CompareNumber($"{prefix}.handPositionErrorArmLengths", expected.HandPositionErrorArmLengths, actual.HandPositionErrorArmLengths, GoldenDatasetSchema.MetricRatioTolerance, diffs);
    }

    private static void CompareVrmaReadback(string prefix, GoldenVrmaReadbackSummary expected, GoldenVrmaReadbackSummary actual, List<string> diffs)
    {
        CompareInt($"{prefix}.vrmaByteLength", expected.VrmaByteLength, actual.VrmaByteLength, diffs);
        CompareInt($"{prefix}.vrmaJointCount", expected.VrmaJointCount, actual.VrmaJointCount, diffs);
        CompareInt($"{prefix}.readbackFrameCount", expected.ReadbackFrameCount, actual.ReadbackFrameCount, diffs);
        CompareNumber($"{prefix}.readbackMaxPositionDiffMetres", expected.ReadbackMaxPositionDiffMetres, actual.ReadbackMaxPositionDiffMetres, GoldenDatasetSchema.MetricMetresTolerance, diffs);
        CompareNumber($"{prefix}.readbackMaxRotationDiffDegrees", expected.ReadbackMaxRotationDiffDegrees, actual.ReadbackMaxRotationDiffDegrees, GoldenDatasetSchema.MetricDegreesTolerance, diffs);
    }

    private static void CompareDiagnosticMap(string prefix, Dictionary<string, int> expected, Dictionary<string, int> actual, List<string> diffs)
    {
        var keys = expected.Keys.Union(actual.Keys, StringComparer.Ordinal).OrderBy(k => k, StringComparer.Ordinal);
        foreach (var key in keys)
        {
            var eHas = expected.TryGetValue(key, out var eVal);
            var aHas = actual.TryGetValue(key, out var aVal);
            if (!eHas)
            {
                diffs.Add($"{prefix}[{key}]: unexpected diagnostic count {aVal}");
            }
            else if (!aHas)
            {
                diffs.Add($"{prefix}[{key}]: missing expected diagnostic count {eVal}");
            }
            else if (eVal != aVal)
            {
                diffs.Add($"{prefix}[{key}]: expected {eVal}, actual {aVal}");
            }
        }
    }

    private static void CompareClipDiagnostics(string prefix, List<GoldenClipDiagnosticEntry> expected, List<GoldenClipDiagnosticEntry> actual, List<string> diffs)
    {
        CompareInt($"{prefix}.count", expected.Count, actual.Count, diffs);
        var count = Math.Min(expected.Count, actual.Count);
        for (var i = 0; i < count; i++)
        {
            var e = expected[i];
            var a = actual[i];
            if (e != a)
            {
                diffs.Add($"{prefix}[{i}]: expected ({e.Code}, {e.Severity}, {e.Joint ?? "-"}, frame {e.FirstFrame}, x{e.OccurrenceCount}), actual ({a.Code}, {a.Severity}, {a.Joint ?? "-"}, frame {a.FirstFrame}, x{a.OccurrenceCount})");
            }
        }
    }

    private static void CompareVec3Map(string prefix, Dictionary<string, double[]> expected, Dictionary<string, double[]> actual, double tol, List<string> diffs)
    {
        var keys = expected.Keys.Union(actual.Keys, StringComparer.Ordinal).OrderBy(k => k, StringComparer.Ordinal);
        foreach (var key in keys)
        {
            if (!expected.TryGetValue(key, out var eVal))
            {
                diffs.Add($"{prefix}.{key}: unexpected joint");
            }
            else if (!actual.TryGetValue(key, out var aVal))
            {
                diffs.Add($"{prefix}.{key}: missing expected joint");
            }
            else
            {
                CompareVec3($"{prefix}.{key}", eVal, aVal, tol, diffs);
            }
        }
    }

    private static void CompareQuatMap(string prefix, Dictionary<string, double[]> expected, Dictionary<string, double[]> actual, double tolDegrees, List<string> diffs)
    {
        var keys = expected.Keys.Union(actual.Keys, StringComparer.Ordinal).OrderBy(k => k, StringComparer.Ordinal);
        foreach (var key in keys)
        {
            if (!expected.TryGetValue(key, out var eVal))
            {
                diffs.Add($"{prefix}.{key}: unexpected joint");
            }
            else if (!actual.TryGetValue(key, out var aVal))
            {
                diffs.Add($"{prefix}.{key}: missing expected joint");
            }
            else
            {
                CompareQuat($"{prefix}.{key}", eVal, aVal, tolDegrees, diffs);
            }
        }
    }

    private static void CompareVec3(string path, double[] expected, double[] actual, double tol, List<string> diffs)
    {
        if (expected.Length != 3 || actual.Length != 3)
        {
            diffs.Add($"{path}: invalid vector length (expected {expected.Length}, actual {actual.Length})");
            return;
        }

        var dx = actual[0] - expected[0];
        var dy = actual[1] - expected[1];
        var dz = actual[2] - expected[2];
        var dist = Math.Sqrt(dx * dx + dy * dy + dz * dz);
        if (dist > tol || !double.IsFinite(dist))
        {
            diffs.Add(string.Format(
                CultureInfo.InvariantCulture,
                "{0}: expected [{1:F6}, {2:F6}, {3:F6}], actual [{4:F6}, {5:F6}, {6:F6}] (dist {7:E3} m > tol {8:E1} m)",
                path, expected[0], expected[1], expected[2], actual[0], actual[1], actual[2], dist, tol));
        }
    }

    private static void CompareQuat(string path, double[] expected, double[] actual, double tolDegrees, List<string> diffs)
    {
        if (expected.Length != 4 || actual.Length != 4)
        {
            diffs.Add($"{path}: invalid quaternion length (expected {expected.Length}, actual {actual.Length})");
            return;
        }

        var qe = new Quaternion((float)expected[0], (float)expected[1], (float)expected[2], (float)expected[3]);
        var qa = new Quaternion((float)actual[0], (float)actual[1], (float)actual[2], (float)actual[3]);
        var angle = QuaternionMath.AngleBetweenDegrees(qe, qa);
        if (angle > tolDegrees || !double.IsFinite(angle))
        {
            diffs.Add(string.Format(
                CultureInfo.InvariantCulture,
                "{0}: expected [{1:F6}, {2:F6}, {3:F6}, {4:F6}], actual [{5:F6}, {6:F6}, {7:F6}, {8:F6}] (angle {9:F6} deg > tol {10:E1} deg)",
                path, expected[0], expected[1], expected[2], expected[3], actual[0], actual[1], actual[2], actual[3], angle, tolDegrees));
        }
    }

    private static void CompareNumber(string path, double expected, double actual, double tol, List<string> diffs)
    {
        var delta = Math.Abs(actual - expected);
        if (delta > tol || !double.IsFinite(delta))
        {
            diffs.Add(string.Format(
                CultureInfo.InvariantCulture,
                "{0}: expected {1:F6}, actual {2:F6} (delta {3:E3} > tol {4:E1})",
                path, expected, actual, delta, tol));
        }
    }

    private static void CompareInt(string path, int expected, int actual, List<string> diffs)
    {
        if (expected != actual)
        {
            diffs.Add($"{path}: expected {expected}, actual {actual}");
        }
    }

    private static void CompareBool(string path, bool expected, bool actual, List<string> diffs)
    {
        if (expected != actual)
        {
            diffs.Add($"{path}: expected {expected}, actual {actual}");
        }
    }

    private static void CompareString(string path, string? expected, string? actual, List<string> diffs)
    {
        if (!string.Equals(expected, actual, StringComparison.Ordinal))
        {
            diffs.Add($"{path}: expected '{expected ?? "<null>"}', actual '{actual ?? "<null>"}'");
        }
    }
}
