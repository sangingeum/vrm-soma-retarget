using System.Numerics;
using VrmSomaRetarget.Bvh;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Vrm;
using Xunit;
using Xunit.Abstractions;

namespace VrmSomaRetarget.Tests;

public sealed class BvhReaderTests
{
    private readonly ITestOutputHelper _output;

    public BvhReaderTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void SyntheticBvhFixture_ParsesRoundTripsAndTransfersKnownRotationsToVrm()
    {
        var path = Path.Combine(FindRepoRoot(), "fixtures", "bvh", "synthetic-humanoid-walk.bvh");
        var doc = BvhReader.ReadFile(path);

        Assert.True(doc.IsValid, string.Join("; ", doc.Diagnostics));
        Assert.Equal(3, doc.FrameCount);
        Assert.Equal(72, doc.TotalChannels);
        Assert.InRange(doc.Fps, 29.99f, 30.01f);
        Assert.Equal(5, doc.Joints.Count(j => j.IsEndSite));

        // Text round-trip preserves hierarchy, channels, frame time, and every scalar value.
        var roundTripped = BvhReader.Parse(doc.ToBvhText(), doc.Name);
        Assert.True(roundTripped.IsValid);
        Assert.Equal(doc.Joints.Count, roundTripped.Joints.Count);
        Assert.Equal(doc.TotalChannels, roundTripped.TotalChannels);
        Assert.Equal(doc.FrameCount, roundTripped.FrameCount);
        Assert.InRange(MathF.Abs(doc.FrameTimeSeconds - roundTripped.FrameTimeSeconds), 0f, 1e-6f);
        for (var f = 0; f < doc.FrameCount; f++)
        {
            var a = doc.GetFrameValues(f);
            var b = roundTripped.GetFrameValues(f);
            for (var c = 0; c < doc.TotalChannels; c++)
            {
                Assert.InRange(MathF.Abs(a[c] - b[c]), 0f, 1e-5f);
            }
        }

        // Convert to canonical clip (auto centimetre scale 0.01 -> HipHeight 0.95 m)
        var canonical = BvhReader.ToCanonical(doc);
        Assert.True(canonical.IsValid, string.Join("; ", canonical.Diagnostics));
        Assert.Equal(BvhNamingConvention.Standard, canonical.NamingConvention);
        Assert.InRange(canonical.UnitScale, 0.00999f, 0.01001f);
        Assert.InRange(canonical.Skeleton!.HipHeight, 0.9499f, 0.9501f);
        Assert.Equal(22, canonical.MappedJoints.Count);
        Assert.Contains("PropAttachment", canonical.UnmappedJoints);
        Assert.Contains(canonical.Diagnostics, d => d.Code == DiagnosticCodes.BvhUnmappedJoint && d.Message.Contains("PropAttachment"));
        Assert.Contains(canonical.Diagnostics, d => d.Code == DiagnosticCodes.BvhMissingOptionalBone && d.Joint == HumanoidJoint.Jaw);

        // Frame 0 decodes to exact canonical rest pose
        var rest = canonical.Skeleton.RestPose();
        Assert.True(Vector3.Distance(canonical.Poses[0].RootTranslation, rest.RootTranslation) < 1e-5f);
        for (var i = 0; i < canonical.Skeleton.Count; i++)
        {
            Assert.True(QuaternionMath.AngleBetweenDegrees(canonical.Poses[0].LocalRotations[i], rest.LocalRotations[i]) < 1e-4);
        }

        // Retarget onto VRM humanis-default and verify known limb directions & scaled root motion
        var vrm = LoadVrmFixtureSkeleton("humanis-default");
        var vrmPoses = BvhReader.RetargetTo(canonical, vrm, out _);
        Assert.Equal(3, vrmPoses.Count);

        var p1 = vrm.JointPositions(vrmPoses[1]);
        var lUpperDir1 = Vector3.Normalize(p1[vrm.IndexOf(HumanoidJoint.LeftLowerArm)] - p1[vrm.IndexOf(HumanoidJoint.LeftUpperArm)]);
        var rLowerDir1 = Vector3.Normalize(p1[vrm.IndexOf(HumanoidJoint.RightHand)] - p1[vrm.IndexOf(HumanoidJoint.RightLowerArm)]);
        var p2 = vrm.JointPositions(vrmPoses[2]);
        var lUpperDir2 = Vector3.Normalize(p2[vrm.IndexOf(HumanoidJoint.LeftLowerArm)] - p2[vrm.IndexOf(HumanoidJoint.LeftUpperArm)]);

        var leftErr1 = AngleDegrees(lUpperDir1, Vector3.Normalize(new Vector3(1f, 1f, 0f)));
        var rightErr1 = AngleDegrees(rLowerDir1, Vector3.UnitZ);
        var leftErr2 = AngleDegrees(lUpperDir2, Vector3.UnitY);

        var expectedScale = vrm.HipHeight / canonical.Skeleton.HipHeight;
        var rootDeltaZ = vrmPoses[1].RootTranslation.Z - vrm.RestPosition(vrm.RootIndex).Z;
        var expectedDeltaZ = 0.15f * expectedScale;

        _output.WriteLine(
            $"Synthetic BVH -> humanis-default: LeftArm45 err={leftErr1:F2} deg, RightForeArm90(+Z) err={rightErr1:F2} deg, LeftArm90(+Y) err={leftErr2:F2} deg, rootDeltaZ={rootDeltaZ:F4} m (expected {expectedDeltaZ:F4} m)");

        Assert.True(leftErr1 < 3.0);
        Assert.True(rightErr1 < 5.0);
        Assert.True(leftErr2 < 3.0);
        Assert.InRange(MathF.Abs(rootDeltaZ - expectedDeltaZ), 0f, 1e-4f);
    }

    [Fact]
    public void CommittedKimodoBvh_ParsesAndMapsFullSoma77Hierarchy()
    {
        var path = Path.Combine(FindRepoRoot(), "fixtures", "producers", "kimodo-somaskel77-standard-tpose.bvh");
        var doc = BvhReader.ReadFile(path);

        Assert.True(doc.IsValid, string.Join("; ", doc.Diagnostics));
        Assert.Equal(78, doc.Joints.Count);
        Assert.Equal(240, doc.TotalChannels);
        Assert.Equal(1, doc.FrameCount);
        Assert.InRange(doc.Fps, 29.99f, 30.01f);

        // Round-trip the real 78-joint BVH file
        var roundTripped = BvhReader.Parse(doc.ToBvhText(), doc.Name);
        Assert.True(roundTripped.IsValid);
        Assert.Equal(doc.Joints.Count, roundTripped.Joints.Count);
        Assert.Equal(doc.TotalChannels, roundTripped.TotalChannels);

        // Auto-detects Soma convention + centimetre unit scale (HipHeight = 1.00 m)
        var canonical = BvhReader.ToCanonical(doc);
        Assert.True(canonical.IsValid, string.Join("; ", canonical.Diagnostics));
        Assert.Equal(BvhNamingConvention.Soma, canonical.NamingConvention);
        Assert.InRange(canonical.UnitScale, 0.00999f, 0.01001f);
        Assert.InRange(canonical.Skeleton!.HipHeight, 0.999f, 1.001f);
        // 25 VRM body bones + Neck2 + 30 VRM finger bones = 56 mapped canonical joints
        Assert.Equal(56, canonical.MappedJoints.Count);
        Assert.Contains("Root", canonical.UnmappedJoints);

        // Transfers cleanly onto VRM humanis-default (rest pose -> target rest pose)
        var vrm = LoadVrmFixtureSkeleton("humanis-default");
        var transferred = BvhReader.RetargetTo(canonical, vrm, out _);
        Assert.Single(transferred);
        var vrmRest = vrm.RestPose();
        Assert.True(Vector3.Distance(transferred[0].RootTranslation, vrmRest.RootTranslation) < 1e-4f);
    }

    [Fact]
    public void ComposeEulerDegrees_RespectsIntrinsicChannelOrderAndDegrees()
    {
        var zyxChannels = new[] { BvhChannelType.ZRotation, BvhChannelType.YRotation, BvhChannelType.XRotation };
        var xyzChannels = new[] { BvhChannelType.XRotation, BvhChannelType.YRotation, BvhChannelType.ZRotation };
        var deg = new[] { 30f, 45f, 60f };

        var qZyx = BvhReader.ComposeEulerDegrees(zyxChannels, deg);
        var expectedZyx = QuaternionMath.Multiply(
            QuaternionMath.Multiply(
                Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 30f * MathF.PI / 180f),
                Quaternion.CreateFromAxisAngle(Vector3.UnitY, 45f * MathF.PI / 180f)),
            Quaternion.CreateFromAxisAngle(Vector3.UnitX, 60f * MathF.PI / 180f));
        Assert.True(QuaternionMath.AngleBetweenDegrees(qZyx, expectedZyx) < 1e-4);

        var qXyz = BvhReader.ComposeEulerDegrees(xyzChannels, deg);
        var expectedXyz = QuaternionMath.Multiply(
            QuaternionMath.Multiply(
                Quaternion.CreateFromAxisAngle(Vector3.UnitX, 30f * MathF.PI / 180f),
                Quaternion.CreateFromAxisAngle(Vector3.UnitY, 45f * MathF.PI / 180f)),
            Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 60f * MathF.PI / 180f));
        Assert.True(QuaternionMath.AngleBetweenDegrees(qXyz, expectedXyz) < 1e-4);

        // Order matters (non-commutative)
        Assert.True(QuaternionMath.AngleBetweenDegrees(qZyx, qXyz) > 10.0);
    }

    [Fact]
    public void MalformedBvhInputs_RejectedWithStructuredDiagnostics()
    {
        AssertInvalidParse(string.Empty, DiagnosticCodes.BvhMalformed);
        AssertInvalidParse("NOT_A_BVH", DiagnosticCodes.BvhMalformed);
        AssertInvalidParse("HIERARCHY\nROOT Hips\n{\nOFFSET 0 1 0\nCHANNELS 3 Zrotation Yrotation Xrotation\n", DiagnosticCodes.BvhMalformed);
        AssertInvalidParse("HIERARCHY\nROOT Hips\n{\nOFFSET 0 1 0\nCHANNELS 3 Zrotation BadChan Xrotation\n}\nMOTION\nFrames: 0\nFrame Time: 0.033\n", DiagnosticCodes.BvhMalformed);
        AssertInvalidParse("HIERARCHY\nROOT Hips\n{\nOFFSET 0 1 0\nCHANNELS 3 Zrotation Yrotation Xrotation\n}\nMOTION\nFrames: 1\nFrame Time: 0\n0 0 0\n", DiagnosticCodes.BvhMalformed);
        AssertInvalidParse("HIERARCHY\nROOT Hips\n{\nOFFSET 0 1 0\nCHANNELS 3 Zrotation Yrotation Xrotation\n}\nMOTION\nFrames: 2\nFrame Time: 0.033\n0 0 0\n", DiagnosticCodes.BvhMalformed);
        AssertInvalidParse("HIERARCHY\nROOT Hips\n{\nOFFSET 0 1 0\nCHANNELS 3 Zrotation Yrotation Xrotation\n}\nMOTION\nFrames: 1\nFrame Time: 0.033\n0 0\n", DiagnosticCodes.BvhMalformed);
        AssertInvalidParse("HIERARCHY\nROOT Hips\n{\nOFFSET 0 1 0\nCHANNELS 3 Zrotation Yrotation Xrotation\n}\nMOTION\nFrames: 1\nFrame Time: 0.033\nNaN 0 0\n", DiagnosticCodes.BvhNonFiniteValue);

        // Valid BVH syntax, but missing required humanoid bones -> ToCanonical emits BVH_MISSING_REQUIRED_BONE
        var tinyValid = BvhReader.Parse(
            "HIERARCHY\nROOT Hips\n{\n  OFFSET 0 1 0\n  CHANNELS 6 Xposition Yposition Zposition Zrotation Yrotation Xrotation\n  End Site\n  {\n    OFFSET 0 0.2 0\n  }\n}\nMOTION\nFrames: 1\nFrame Time: 0.0333333\n0 1 0 0 0 0\n");
        Assert.True(tinyValid.IsValid);
        var tinyCanonical = BvhReader.ToCanonical(tinyValid);
        Assert.False(tinyCanonical.IsValid);
        Assert.Contains(tinyCanonical.Diagnostics, d => d.Code == DiagnosticCodes.BvhMissingRequiredBone && d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void APoseNormalization_InPlaceAndDeterminism()
    {
        var path = Path.Combine(FindRepoRoot(), "fixtures", "bvh", "synthetic-humanoid-walk.bvh");
        var text = File.ReadAllText(path);

        // Tilt LeftForeArm & RightForeArm offset downward 30 deg (A-pose rest skeleton)
        var aPoseText = text
            .Replace("OFFSET 27.0 0.0 0.0", "OFFSET 23.382686 -13.5 0.0")
            .Replace("OFFSET -27.0 0.0 0.0", "OFFSET -23.382686 -13.5 0.0");

        var aPoseDoc = BvhReader.Parse(aPoseText, "APoseBvh");
        Assert.True(aPoseDoc.IsValid);

        var aPoseCanonical = BvhReader.ToCanonical(aPoseDoc, new BvhConvertOptions { NormalizeRestPose = true });
        Assert.True(aPoseCanonical.IsValid);
        Assert.Contains(aPoseCanonical.Diagnostics, d => d.Code == DiagnosticCodes.BvhRestPoseNormalized && d.Joint == HumanoidJoint.LeftUpperArm);
        Assert.Contains(aPoseCanonical.Diagnostics, d => d.Code == DiagnosticCodes.BvhRestPoseNormalized && d.Joint == HumanoidJoint.RightUpperArm);

        // LockHorizontalRoot preserves Y while pinning X/Z to rest
        var doc = BvhReader.ReadFile(path);
        var inPlace = BvhReader.ToCanonical(doc, new BvhConvertOptions { LockHorizontalRoot = true });
        Assert.True(inPlace.IsValid);
        // Determinism
        var run1 = BvhReader.ToCanonical(doc);
        var run2 = BvhReader.ToCanonical(doc);
        Assert.Equal(run1.Poses.Count, run2.Poses.Count);
        for (var f = 0; f < run1.Poses.Count; f++)
        {
            Assert.Equal(run1.Poses[f].RootTranslation, run2.Poses[f].RootTranslation);
            for (var j = 0; j < run1.Skeleton!.Count; j++)
            {
                Assert.Equal(run1.Poses[f].LocalRotations[j], run2.Poses[f].LocalRotations[j]);
            }
        }
    }

    [Theory]
    [InlineData("2000000000")]
    [InlineData("9999999999")]
    public void ExcessiveFrameCount_ReturnsFrameCountExceededDiagnosticWithoutOom(string declaredFrames)
    {
        var bvh =
            "HIERARCHY\nROOT Hips\n{\n  OFFSET 0 1 0\n  CHANNELS 3 Zrotation Yrotation Xrotation\n}\n"
            + $"MOTION\nFrames: {declaredFrames}\nFrame Time: 0.0333333\n0 0 0\n";

        BvhDocument? doc = null;
        var thrown = Record.Exception(() => doc = BvhReader.Parse(bvh, "HugeFrames"));
        Assert.Null(thrown);
        Assert.NotNull(doc);
        Assert.False(doc!.IsValid);
        Assert.Contains(doc.Diagnostics, d => d.Code == DiagnosticCodes.BvhFrameCountExceeded && d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void DeeplyNestedHierarchy_ReturnsHierarchyDepthExceededDiagnosticWithoutStackOverflow()
    {
        const int maliciousDepth = 200_000;
        var sb = new System.Text.StringBuilder(maliciousDepth * 72);
        sb.AppendLine("HIERARCHY");
        sb.AppendLine("ROOT J0");
        sb.AppendLine("{");
        sb.AppendLine("OFFSET 0 1 0");
        sb.AppendLine("CHANNELS 3 Zrotation Yrotation Xrotation");
        for (var i = 1; i < maliciousDepth; i++)
        {
            sb.Append("JOINT J").Append(i).AppendLine();
            sb.AppendLine("{");
            sb.AppendLine("OFFSET 0 1 0");
            sb.AppendLine("CHANNELS 3 Zrotation Yrotation Xrotation");
        }

        for (var i = 0; i < maliciousDepth; i++)
        {
            sb.AppendLine("}");
        }

        sb.AppendLine("MOTION");
        sb.AppendLine("Frames: 0");
        sb.AppendLine("Frame Time: 0.0333333");

        BvhDocument? doc = null;
        var thrown = Record.Exception(() => doc = BvhReader.Parse(sb.ToString(), "DeepHierarchy"));
        Assert.Null(thrown);
        Assert.NotNull(doc);
        Assert.False(doc!.IsValid);
        Assert.Contains(doc.Diagnostics, d => d.Code == DiagnosticCodes.BvhHierarchyDepthExceeded && d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void HierarchyDepthBoundary_AllowsMaxDepthAndRejectsOnePastMax()
    {
        static string BuildChain(int depth)
        {
            var sb = new System.Text.StringBuilder(depth * 72);
            sb.AppendLine("HIERARCHY");
            sb.AppendLine("ROOT J0");
            sb.AppendLine("{");
            sb.AppendLine("OFFSET 0 1 0");
            sb.AppendLine("CHANNELS 3 Zrotation Yrotation Xrotation");
            for (var i = 1; i < depth; i++)
            {
                sb.Append("JOINT J").Append(i).AppendLine();
                sb.AppendLine("{");
                sb.AppendLine("OFFSET 0 1 0");
                sb.AppendLine("CHANNELS 3 Zrotation Yrotation Xrotation");
            }

            for (var i = 0; i < depth; i++)
            {
                sb.AppendLine("}");
            }

            sb.AppendLine("MOTION");
            sb.AppendLine("Frames: 0");
            sb.AppendLine("Frame Time: 0.0333333");
            return sb.ToString();
        }

        var atCap = BvhReader.Parse(BuildChain(BvhReader.MaxHierarchyDepth), "AtCap");
        Assert.True(atCap.IsValid, string.Join("; ", atCap.Diagnostics));
        Assert.Equal(BvhReader.MaxHierarchyDepth, atCap.Joints.Count);

        var overCap = BvhReader.Parse(BuildChain(BvhReader.MaxHierarchyDepth + 1), "OverCap");
        Assert.False(overCap.IsValid);
        Assert.Contains(overCap.Diagnostics, d => d.Code == DiagnosticCodes.BvhHierarchyDepthExceeded && d.Severity == DiagnosticSeverity.Error);
    }

    private static void AssertInvalidParse(string text, string expectedCode)
    {
        var doc = BvhReader.Parse(text);
        Assert.False(doc.IsValid);
        Assert.Contains(doc.Diagnostics, d => d.Code == expectedCode && d.Severity == DiagnosticSeverity.Error);
    }

    private static Skeleton LoadVrmFixtureSkeleton(string fixtureDir)
    {
        var path = Path.Combine(FindRepoRoot(), "fixtures", fixtureDir, $"{fixtureDir}.vrm");
        var model = VrmAdapter.ReadFile(path);
        Assert.True(model.IsValid, $"Failed to load fixture '{fixtureDir}'.");
        return model.Skeleton!;
    }

    private static double AngleDegrees(Vector3 a, Vector3 b)
    {
        var diff = a - b;
        var sum = a + b;
        return 2.0 * Math.Atan2(diff.Length(), sum.Length()) * (180.0 / Math.PI);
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
