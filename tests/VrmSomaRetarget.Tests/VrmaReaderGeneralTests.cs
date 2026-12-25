namespace VrmSomaRetarget.Tests;

/// <summary>
/// The general <c>.vrma</c> reading cases of the reader: a channel value is a node-local pose
/// relative to the node's parent in the file, so a rotated non-humanoid parent above the hips
/// must be composed through the node chain; channels keyed at different times are sampled on
/// one common time base; and every interpolation mode is either supported (LINEAR, STEP,
/// CUBICSPLINE value/tangent triplets) or rejected with a named diagnostic.
/// </summary>
public class VrmaReaderGeneralTests
{
    [Fact]
    public void HipsUnderARotatedNonHumanoidParent_IsReadThroughTheNodeChain()
    {
        var vrma = new SyntheticVrma();
        var armatureRotation = QuaternionMath.FromAxisAngleDegrees(Vector3.UnitY, 35f);
        var armatureTranslation = new Vector3(0.25f, 0.1f, -0.15f);
        var armature = vrma.AddNode("Armature", -1, armatureTranslation, armatureRotation);
        var hips = vrma.AddTposeHumanoid(armature);

        // The file's rest pose is still a world T-pose: the hips node cancels the armature.
        vrma.SetRotation(hips, QuaternionMath.Conjugate(armatureRotation));

        var hipsRotation = QuaternionMath.FromAxisAngleDegrees(Vector3.UnitY, 20f);
        var armRotation = QuaternionMath.FromAxisAngleDegrees(Vector3.UnitZ, -45f);
        var hipsTranslation = new Vector3(0.05f, 1.0f, 0.1f);
        vrma.AddRotationChannel("hips", new[] { 0f, 1f }, new[] { hipsRotation, hipsRotation });
        vrma.AddRotationChannel("leftUpperArm", new[] { 0f, 1f }, new[] { armRotation, armRotation });
        vrma.AddTranslationChannel("hips", new[] { 0f, 1f }, new[] { hipsTranslation, hipsTranslation });

        var clip = VrmaReader.Read(vrma.Build());
        Assert.True(clip.IsValid, string.Join(Environment.NewLine, clip.Diagnostics));
        Assert.Equal(2, clip.Samples.Count);

        // Expected world positions, independent of the reader: walk the node table with the
        // channel values applied to the animated nodes and the rest TRS everywhere else.
        var expectedRotations = vrma.RestLocalRotations();
        var expectedTranslations = vrma.RestLocalTranslations();
        expectedRotations[hips] = hipsRotation;
        expectedTranslations[hips] = hipsTranslation;
        expectedRotations[vrma.BoneNode("leftUpperArm")] = armRotation;
        var expectedPositions = vrma.NodeWorldPositions(expectedRotations, expectedTranslations);

        var skeleton = clip.Skeleton!;
        for (var sample = 0; sample < clip.Samples.Count; sample++)
        {
            var positions = skeleton.JointPositions(clip.Samples[sample]);
            var worst = 0f;
            foreach (var joint in skeleton.Definition.Joints.Select(j => j.Semantic))
            {
                var index = skeleton.IndexOf(joint);
                var expected = expectedPositions[vrma.BoneNode(HumanoidMapping.VrmBoneName(joint))];
                worst = Math.Max(worst, Vector3.Distance(positions[index], expected));
            }

            Assert.True(worst <= 1e-4f, $"sample {sample}: joint world position off by {worst:0.######} m");
        }
    }

    [Fact]
    public void CubicSplineSampler_ReadsTheValueTriplet_AndUsesTheTangents()
    {
        var vrma = SyntheticVrma.Tpose();
        var key0 = Quaternion.Identity;
        var key1 = QuaternionMath.FromAxisAngleDegrees(Vector3.UnitX, 40f);
        var outTangent0 = new Quaternion(0.2f, 0f, 0f, 0f);
        vrma.AddRotationChannel(
            "head",
            new[] { 0f, 1f },
            new[] { key0, key1 },
            "CUBICSPLINE",
            new[] { new Quaternion(0f, 0f, 0f, 0f), new Quaternion(0f, 0f, 0f, 0f) },
            new[] { outTangent0, new Quaternion(0f, 0f, 0f, 0f) });

        // A three-key hips translation puts 0.5 on the common time base, so the head channel is
        // sampled in the middle of its cubic segment.
        var hips = vrma.BoneNode("hips");
        var rest = vrma.RestTranslation(hips);
        vrma.AddTranslationChannel(
            "hips",
            new[] { 0f, 0.5f, 1f },
            new[] { rest, rest + new Vector3(0f, 0.1f, 0f), rest });

        var clip = VrmaReader.Read(vrma.Build());
        Assert.True(clip.IsValid, string.Join(Environment.NewLine, clip.Diagnostics));

        // Two keys of value/tangent triplets are two samples, not six.
        Assert.Equal(3, clip.Samples.Count);
        AssertMath.ValueNear(0f, clip.SampleTimes[0], 1e-6, "sample 0 time");
        AssertMath.ValueNear(0.5f, clip.SampleTimes[1], 1e-6, "sample 1 time");
        AssertMath.ValueNear(1f, clip.SampleTimes[2], 1e-6, "sample 2 time");

        // glTF Appendix C: p(t) = h00 a0 + h10 dt b0 + h01 a1 + h11 dt b1 at t = 0.5, dt = 1.
        var middle = 0.5f * new Vector4(key0.X, key0.Y, key0.Z, key0.W)
            + 0.125f * new Vector4(outTangent0.X, outTangent0.Y, outTangent0.Z, outTangent0.W)
            + 0.5f * new Vector4(key1.X, key1.Y, key1.Z, key1.W);
        var expectedMiddle = Quaternion.Normalize(new Quaternion(middle.X, middle.Y, middle.Z, middle.W));

        var skeleton = clip.Skeleton!;
        var headIndex = skeleton.IndexOf(HumanoidJoint.Head);
        var worlds = clip.Samples.Select(s => skeleton.WorldRotations(s)[headIndex]).ToArray();
        AssertMath.AngleNear(key0, worlds[0], 1e-3, "first key value");
        AssertMath.AngleNear(expectedMiddle, worlds[1], 1e-3, "cubic middle sample with the tangent");
        AssertMath.AngleNear(key1, worlds[2], 1e-3, "last key value");

        // Ignoring the tangent would leave the plain half-way quaternion; this must differ clearly.
        var noTangent = Quaternion.Normalize(new Quaternion(
            0.5f * (key0.X + key1.X), 0.5f * (key0.Y + key1.Y), 0.5f * (key0.Z + key1.Z), 0.5f * (key0.W + key1.W)));
        Assert.True(QuaternionMath.AngleBetweenDegrees(expectedMiddle, noTangent) > 1.0, "the test tangent must move the middle sample");
    }

    [Fact]
    public void ChannelsWithDifferentKeyTimes_AreSampledOnTheCommonTimeBase()
    {
        var vrma = SyntheticVrma.Tpose();
        var zero = Quaternion.Identity;
        var sixty = QuaternionMath.FromAxisAngleDegrees(Vector3.UnitZ, 60f);
        vrma.AddRotationChannel("leftUpperArm", new[] { 0f, 1f }, new[] { zero, sixty });

        // The hips channel carries the three key times 0, 0.5, 1; the arm channel only has 0 and 1.
        var hips = vrma.BoneNode("hips");
        var rest = vrma.RestTranslation(hips);
        vrma.AddTranslationChannel("hips", new[] { 0f, 0.5f, 1f }, new[] { rest, rest, rest });

        var clip = VrmaReader.Read(vrma.Build());
        Assert.True(clip.IsValid, string.Join(Environment.NewLine, clip.Diagnostics));
        Assert.Equal(3, clip.Samples.Count);
        AssertMath.ValueNear(0f, clip.SampleTimes[0], 1e-6, "sample 0 time");
        AssertMath.ValueNear(0.5f, clip.SampleTimes[1], 1e-6, "sample 1 time");
        AssertMath.ValueNear(1f, clip.SampleTimes[2], 1e-6, "sample 2 time");

        var skeleton = clip.Skeleton!;
        var armIndex = skeleton.IndexOf(HumanoidJoint.LeftUpperArm);
        var restWorld = skeleton.RestWorldRotation(armIndex);
        var angles = clip.Samples
            .Select(sample => QuaternionMath.AngleBetweenDegrees(skeleton.WorldRotations(sample)[armIndex], restWorld))
            .ToArray();
        AssertMath.ValueNear(0.0, angles[0], 1e-3, "arm at time 0");
        AssertMath.ValueNear(30.0, angles[1], 1e-3, "arm at time 0.5");
        AssertMath.ValueNear(60.0, angles[2], 1e-3, "arm at time 1");
    }

    [Fact]
    public void StepInterpolation_HoldsThePreviousKey()
    {
        var vrma = SyntheticVrma.Tpose();
        var zero = Quaternion.Identity;
        var ninety = QuaternionMath.FromAxisAngleDegrees(Vector3.UnitZ, 90f);
        vrma.AddRotationChannel("leftUpperArm", new[] { 0f, 0.5f }, new[] { zero, ninety }, "STEP");

        var hips = vrma.BoneNode("hips");
        var rest = vrma.RestTranslation(hips);
        vrma.AddTranslationChannel("hips", new[] { 0f, 0.25f, 0.5f, 0.75f, 1f }, new[] { rest, rest, rest, rest, rest });

        var clip = VrmaReader.Read(vrma.Build());
        Assert.True(clip.IsValid, string.Join(Environment.NewLine, clip.Diagnostics));
        Assert.Equal(5, clip.Samples.Count);

        var skeleton = clip.Skeleton!;
        var armIndex = skeleton.IndexOf(HumanoidJoint.LeftUpperArm);
        var restWorld = skeleton.RestWorldRotation(armIndex);
        var angles = clip.Samples
            .Select(sample => QuaternionMath.AngleBetweenDegrees(skeleton.WorldRotations(sample)[armIndex], restWorld))
            .ToArray();
        AssertMath.ValueNear(0.0, angles[0], 1e-3, "time 0");
        AssertMath.ValueNear(0.0, angles[1], 1e-3, "time 0.25");
        AssertMath.ValueNear(90.0, angles[2], 1e-3, "time 0.5");
        AssertMath.ValueNear(90.0, angles[3], 1e-3, "time 0.75");
        AssertMath.ValueNear(90.0, angles[4], 1e-3, "time 1");
    }

    [Fact]
    public void AnUnsupportedInterpolation_IsRejectedWithANamedDiagnostic()
    {
        var vrma = SyntheticVrma.Tpose();
        vrma.AddRotationChannel("head", new[] { 0f, 1f }, new[] { Quaternion.Identity, Quaternion.Identity }, "QUADRATIC");

        var clip = VrmaReader.Read(vrma.Build());
        Assert.False(clip.IsValid);
        Assert.Contains(clip.Diagnostics, d => d.Code == DiagnosticCodes.VrmaUnsupportedInterpolation && d.Severity == DiagnosticSeverity.Error);

        // The rejected channel is ignored and the head stays at rest; the rest of the clip reads.
        var skeleton = clip.Skeleton!;
        var headIndex = skeleton.IndexOf(HumanoidJoint.Head);
        Assert.Single(clip.Samples);
        AssertMath.AngleNear(skeleton.RestWorldRotation(headIndex), skeleton.WorldRotations(clip.Samples[0])[headIndex], 1e-3, "head at rest");
    }
}
