using System.Numerics;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Producers;
using VrmSomaRetarget.Retarget;
using VrmSomaRetarget.Soma;
using VrmSomaRetarget.Validation;
using VrmSomaRetarget.Vrm;
using VrmSomaRetarget.Vrma;

namespace VrmSomaRetarget.Tests;

/// <summary>
/// Consumer smoke tests mirroring the Quick Start examples in <c>README.md</c>. These compile
/// and execute strictly against the public API of <c>VrmSomaRetarget</c> so an internal
/// refactor cannot silently break documented external usage.
/// </summary>
public class ReadmeQuickStartContractTests
{
    [Fact]
    public void QuickStart_SomaPoseOnVrmAvatar_RetargetsExportsAndReadsBack()
    {
        // 1. Read a VRM avatar (1.0 or 0.x): the humanoid bone map and rest pose become a canonical skeleton.
        var avatar = VrmAdapter.ReadFile(TestPaths.Fixture("Seed-san.vrm"));
        Assert.True(avatar.IsValid, string.Join(Environment.NewLine, avatar.Diagnostics));
        Skeleton vrm = avatar.Skeleton!;

        // 2. Take a SOMA 30-joint pose: 30 model-space positions and 30 model-space rotations
        //    (rebuilt from 6D rotation values via SomaAdapter.FromRotation6D).
        var restSomaPose = SomaAdapter.Encode(SomaAdapter.Skeleton.RestPose());
        float[] rotation6D = SomaAdapter.ToRotation6D(restSomaPose);
        SomaPose rebuilt = SomaAdapter.FromRotation6D(rotation6D, restSomaPose.Positions, out var decodeDiagnostics);
        Assert.DoesNotContain(decodeDiagnostics, d => d.Severity == DiagnosticSeverity.Error);

        var somaPose = new SomaPose(rebuilt.Positions, rebuilt.GlobalRotations);
        Pose soma = SomaAdapter.Decode(somaPose);

        // 3. Retarget onto the avatar.
        RetargetResult retargeted = RetargetCore.Transfer(soma, SomaAdapter.Skeleton, vrm);
        Assert.NotNull(retargeted.Pose);
        Assert.True(retargeted.RootScale > 0f);

        // 4. Write a VRM Animation 1.0 file that a VRM runtime can play, and read it back.
        byte[] vrma = VrmaExporter.Export(vrm, retargeted.Pose);
        Assert.NotEmpty(vrma);

        VrmaClip readBack = VrmaReader.Read(vrma);
        Assert.True(readBack.IsValid, string.Join(Environment.NewLine, readBack.Diagnostics));
        Assert.NotNull(readBack.Pose);

        // 5. Quantify the conversion with ValidationMetrics.
        ValidationReport report = ValidationMetrics.Compare(vrm, vrm.RestPose(), retargeted.Pose);
        Assert.True(report.Passes(), report.Describe());
    }

    [Fact]
    public void QuickStart_MotionBricksAndKimodoProducers_TransferAndExportVrma()
    {
        var avatar = VrmAdapter.ReadFile(TestPaths.Fixture("humanis-default.vrm"));
        Assert.True(avatar.IsValid, string.Join(Environment.NewLine, avatar.Diagnostics));
        Skeleton vrm = avatar.Skeleton!;

        // MotionBricks: pred_global_motions rows + pred_num_tokens read from an NPZ archive.
        var mbPath = Path.Combine(AppContext.BaseDirectory, "fixtures", "producers", "motionbricks-pred-global-motions.npz");
        NpzArchive archive = NpzArchive.ReadFile(mbPath);
        Assert.True(archive.IsValid, string.Join(Environment.NewLine, archive.Diagnostics));
        Assert.True(archive.TryGet("pred_global_motions", out var motionsArray));
        Assert.True(archive.TryGet("pred_num_tokens", out var tokensArray));

        float[] predGlobalMotions = motionsArray.AsFloat32();
        int rowCount = motionsArray.Shape[^2];
        int predNumTokens = tokensArray.AsInt32()[0];

        var tensor = new SomaMotionBricksTensor(predGlobalMotions, rowCount, predNumTokens);
        SomaMotionBricksDecodeResult decoded = SomaMotionBricksDecoder.Decode(tensor);
        Assert.True(decoded.IsValid, string.Join(Environment.NewLine, decoded.Diagnostics));
        SomaClip mbClip = decoded.Clip!;

        TransferClipResult mbTransfer = TransferClip.Transfer(mbClip, vrm);
        byte[] mbVrma = VrmaExporter.Export(vrm, mbTransfer);
        Assert.True(VrmaReader.Read(mbVrma).IsValid);

        // Kimodo NPZ: global_rot_mats, posed_joints and foot_contacts.
        var kimodoPath = Path.Combine(AppContext.BaseDirectory, "fixtures", "producers", "kimodo-somaskel77.npz");
        KimodoNpzResult kimodo = KimodoNpzReader.ReadFile(kimodoPath);
        Assert.True(kimodo.IsValid, string.Join(Environment.NewLine, kimodo.Diagnostics));
        SomaClip kimodoClip = kimodo.Clip!;

        TransferClipResult kimodoTransfer = TransferClip.Transfer(kimodoClip, vrm);
        byte[] kimodoVrma = VrmaExporter.Export(vrm, kimodoTransfer);
        Assert.True(VrmaReader.Read(kimodoVrma).IsValid);

        // Opt-in foot-contact IK and SOMA-77 expanded finger transfer contracts.
        TransferClipResult contactTransfer = TransferClip.Transfer(kimodoClip, vrm, new ContactIkOptions());
        Assert.True(contactTransfer.ContactIkApplied);
        Assert.Equal(kimodoClip.FrameCount, contactTransfer.FrameCount);

        TransferClipResult expandedTransfer = TransferClip.TransferExpanded(kimodoClip, vrm);
        Assert.True(expandedTransfer.Soma77Applied);
        Assert.NotNull(expandedTransfer.ExpandedClip);

        // Source-relative evaluation contract on the transferred clip.
        var sourcePoses = kimodoClip.Frames
            .Select(f => SomaAdapter.Decode(f, kimodoClip.RotationConvention, kimodoClip.RestReference))
            .ToArray();
        SourceRelativeReport sourceReport = SourceRelativeMetrics.Evaluate(
            SomaAdapter.GetSkeleton(kimodoClip.RestReference),
            vrm,
            sourcePoses,
            kimodoTransfer.Poses,
            kimodoClip.ContactLabelsPerFrame,
            kimodoClip.Fps);
        Assert.True(sourceReport.Passes(), sourceReport.Describe());
    }
}
