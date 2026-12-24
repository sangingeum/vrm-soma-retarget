namespace VrmSomaRetarget.Tests;

/// <summary>
/// The VRM &lt;-&gt; SOMA mapping table of DESIGN section 3.3, as data: coverage of all 30 SOMA
/// joints and all 55 VRM humanoid bones, the documented pairs, and the bone-name vocabulary.
/// </summary>
public class MappingTests
{
    [Fact]
    public void SomaLayout_Has_ThirtyDistinctJointNames_In_ModelOrder()
    {
        Assert.Equal(30, HumanoidMapping.SomaJointNames.Count);
        Assert.Equal(30, HumanoidMapping.SomaJointNames.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(30, HumanoidMapping.SomaJointSemantics.Count);
        Assert.Equal(30, HumanoidMapping.SomaJointSemantics.Distinct().Count());
        Assert.Equal("Hips", HumanoidMapping.SomaJointNames[0]);
        Assert.Equal("Spine1", HumanoidMapping.SomaJointNames[1]);
        Assert.Equal("Spine2", HumanoidMapping.SomaJointNames[2]);
        Assert.Equal("Chest", HumanoidMapping.SomaJointNames[3]);
        Assert.Equal("Neck1", HumanoidMapping.SomaJointNames[4]);
        Assert.Equal("Neck2", HumanoidMapping.SomaJointNames[5]);
        Assert.Equal("Head", HumanoidMapping.SomaJointNames[6]);
        Assert.Equal("LeftHandThumbEnd", HumanoidMapping.SomaJointNames[14]);
        Assert.Equal("LeftHandMiddleEnd", HumanoidMapping.SomaJointNames[15]);
        Assert.Equal("LeftToeBase", HumanoidMapping.SomaJointNames[25]);
        Assert.Equal("RightToeBase", HumanoidMapping.SomaJointNames[29]);
    }

    [Fact]
    public void MappingTable_Covers_All_Thirty_SomaJoints()
    {
        Assert.Equal(29, HumanoidMapping.SomaToVrm.Count);
        Assert.Equal(29, HumanoidMapping.VrmToSoma.Count);
        foreach (var semantic in HumanoidMapping.SomaJointSemantics)
        {
            if (semantic == HumanoidMapping.InterpolatedSomaJoint)
            {
                Assert.False(HumanoidMapping.TryGetVrmCounterpart(semantic, out _), "Neck2 is interpolated, not mapped");
                continue;
            }

            Assert.True(HumanoidMapping.TryGetVrmCounterpart(semantic, out var vrm), $"SOMA joint {semantic} must have a VRM counterpart");
            Assert.True(HumanoidMapping.TryGetSomaCounterpart(vrm, out var roundTrip), $"VRM counterpart {vrm} must map back");
            Assert.Equal(semantic, roundTrip);
        }
    }

    [Theory]
    [InlineData(0, "hips")]
    [InlineData(1, "spine")]
    [InlineData(2, "chest")]
    [InlineData(3, "upperChest")]
    [InlineData(4, "neck")]
    [InlineData(6, "head")]
    [InlineData(7, "jaw")]
    [InlineData(8, "leftEye")]
    [InlineData(9, "rightEye")]
    [InlineData(10, "leftShoulder")]
    [InlineData(11, "leftUpperArm")]
    [InlineData(12, "leftLowerArm")]
    [InlineData(13, "leftHand")]
    [InlineData(14, "leftThumbDistal")]
    [InlineData(15, "leftMiddleDistal")]
    [InlineData(16, "rightShoulder")]
    [InlineData(17, "rightUpperArm")]
    [InlineData(18, "rightLowerArm")]
    [InlineData(19, "rightHand")]
    [InlineData(20, "rightThumbDistal")]
    [InlineData(21, "rightMiddleDistal")]
    [InlineData(22, "leftUpperLeg")]
    [InlineData(23, "leftLowerLeg")]
    [InlineData(24, "leftFoot")]
    [InlineData(25, "leftToes")]
    [InlineData(26, "rightUpperLeg")]
    [InlineData(27, "rightLowerLeg")]
    [InlineData(28, "rightFoot")]
    [InlineData(29, "rightToes")]
    public void MappingTable_Row_Matches_Design_Section_3_3(int somaIndex, string expectedVrmBone)
    {
        var semantic = HumanoidMapping.SomaJointSemantics[somaIndex];
        Assert.True(HumanoidMapping.TryGetVrmCounterpart(semantic, out var vrm), $"SOMA joint {somaIndex} is not mapped");
        Assert.Equal(expectedVrmBone, HumanoidMapping.VrmBoneName(vrm));
    }

    [Fact]
    public void VrmVocabulary_Has_FiftyFive_Bones_And_TwentySix_Are_VrmOnly()
    {
        Assert.Equal(55, HumanoidMapping.VrmVocabulary.Count);
        Assert.Equal(55, HumanoidMapping.VrmVocabulary.Distinct().Count());
        Assert.Equal(26, HumanoidMapping.VrmOnlyBones.Count);
        Assert.Equal(55, HumanoidMapping.VrmToSoma.Count + HumanoidMapping.VrmOnlyBones.Count);
        foreach (var bone in HumanoidMapping.VrmVocabulary)
        {
            Assert.True(HumanoidMapping.IsVrmVocabulary(bone));
            var mapped = HumanoidMapping.VrmToSoma.ContainsKey(bone);
            var vrmOnly = HumanoidMapping.VrmOnlyBones.Contains(bone);
            Assert.True(mapped ^ vrmOnly, $"VRM bone {bone} must be either mapped or declared VRM-only");
        }
    }

    [Fact]
    public void BoneNames_Parse_And_Format_For_Every_VrmBone()
    {
        foreach (var bone in HumanoidMapping.VrmVocabulary)
        {
            var name = HumanoidMapping.VrmBoneName(bone);
            Assert.True(HumanoidMapping.TryParseVrmBoneName(name, out var parsed), $"name {name} should parse");
            Assert.Equal(bone, parsed);
        }

        Assert.False(HumanoidMapping.TryParseVrmBoneName("notABone", out _));
        Assert.False(HumanoidMapping.IsVrmVocabulary(HumanoidJoint.Neck1));
        Assert.False(HumanoidMapping.IsVrmVocabulary(HumanoidJoint.Neck2));
    }

    [Fact]
    public void Vrm0BoneNames_Map_ToTheCanonicalSemantics()
    {
        Assert.True(HumanoidMapping.TryParseVrm0BoneName("hips", out var hips));
        Assert.Equal(HumanoidJoint.Hips, hips);
        Assert.True(HumanoidMapping.TryParseVrm0BoneName("upperChest", out var upperChest));
        Assert.Equal(HumanoidJoint.UpperChest, upperChest);
        Assert.True(HumanoidMapping.TryParseVrm0BoneName("leftThumbProximal", out var leftMetacarpal));
        Assert.Equal(HumanoidJoint.LeftThumbMetacarpal, leftMetacarpal);
        Assert.True(HumanoidMapping.TryParseVrm0BoneName("leftThumbIntermediate", out var leftProximal));
        Assert.Equal(HumanoidJoint.LeftThumbProximal, leftProximal);
        Assert.True(HumanoidMapping.TryParseVrm0BoneName("leftThumbDistal", out var leftDistal));
        Assert.Equal(HumanoidJoint.LeftThumbDistal, leftDistal);
        Assert.True(HumanoidMapping.TryParseVrm0BoneName("rightThumbProximal", out var rightMetacarpal));
        Assert.Equal(HumanoidJoint.RightThumbMetacarpal, rightMetacarpal);
        Assert.True(HumanoidMapping.TryParseVrm0BoneName("rightThumbIntermediate", out var rightProximal));
        Assert.Equal(HumanoidJoint.RightThumbProximal, rightProximal);
        Assert.True(HumanoidMapping.TryParseVrm0BoneName("rightThumbDistal", out var rightDistal));
        Assert.Equal(HumanoidJoint.RightThumbDistal, rightDistal);

        // A VRM 1.0-only name is not accepted as a VRM 0.x bone name.
        Assert.False(HumanoidMapping.TryParseVrm0BoneName("leftThumbMetacarpal", out _));
        Assert.False(HumanoidMapping.TryParseVrm0BoneName("rightThumbMetacarpal", out _));
        Assert.False(HumanoidMapping.TryParseVrm0BoneName("notABone", out _));
    }
}
