namespace VrmSomaRetarget.Tests;

/// <summary>
/// The two-layer body-mesh metric accounting identity: whole = skin + clothing - both +
/// neither - layerOnly. The layers are not a partition (a sample can be inside both layer
/// votes, inside neither while the summed whole vote crosses the threshold, or inside exactly
/// one layer vote while the summed vote does not), so the identity is checked on synthetic
/// counts that exercise each term and on the recorded clip counts of the layer-split report.
/// </summary>
public class BodyMeshLayerAccountingTests
{
    [Fact]
    public void ExpectedWhole_IsTheLayerSumMinusBothPlusNeitherMinusLayerOnly()
    {
        Assert.Equal(1000, BodyMeshLayerAccounting.ExpectedWhole(skin: 600, clothing: 520, both: 150, neither: 40, layerOnly: 10));
    }

    [Fact]
    public void LayerOnlyResidual_EqualsTheExplicitLayerOnlyCount()
    {
        Assert.Equal(10, BodyMeshLayerAccounting.LayerOnlyResidual(whole: 1000, skin: 600, clothing: 520, both: 150, neither: 40));
        Assert.Equal(0, BodyMeshLayerAccounting.LayerOnlyResidual(whole: 1000, skin: 600, clothing: 400, both: 0, neither: 0));
        Assert.Equal(39, BodyMeshLayerAccounting.LayerOnlyResidual(whole: 220, skin: 180, clothing: 160, both: 120, neither: 39));
    }

    [Fact]
    public void IsConsistent_AcceptsTheIdentityAndRejectsAnyMismatch()
    {
        Assert.True(BodyMeshLayerAccounting.IsConsistent(1000, 600, 520, 150, 40, 10));
        Assert.False(BodyMeshLayerAccounting.IsConsistent(1000, 600, 520, 150, 40, 11));
        Assert.False(BodyMeshLayerAccounting.IsConsistent(1000, 600, 520, 150, 40, 9));
        Assert.False(BodyMeshLayerAccounting.IsConsistent(999, 600, 520, 150, 40, 10));
    }

    [Fact]
    public void IsConsistent_ZeroLayerOnlyIsThePlainInclusionExclusionIdentity()
    {
        // walk: 734 whole, 734 skin, 0 clothing, 0 both, 0 neither, 0 layerOnly.
        Assert.True(BodyMeshLayerAccounting.IsConsistent(734, 734, 0, 0, 0, 0));
        // arms_crossing: 198 whole, 198 skin.
        Assert.True(BodyMeshLayerAccounting.IsConsistent(198, 198, 0, 0, 0, 0));
        // hand_on_thigh: 172 whole, 172 skin.
        Assert.True(BodyMeshLayerAccounting.IsConsistent(172, 172, 0, 0, 0, 0));
        // sit_on_floor: 1,377 whole, 17 skin, 1,360 clothing.
        Assert.True(BodyMeshLayerAccounting.IsConsistent(1377, 17, 1360, 0, 0, 0));
    }

    [Fact]
    public void RecordedLayerSplitClipCounts_SatisfyTheIdentityWithTheirResidualLayerOnly()
    {
        // The eight clip counts of the layer-split report (T-001288), with the residual
        // layerOnly = skin + clothing - both + neither - whole printed here for each clip.
        var poseLayerOnly = BodyMeshLayerAccounting.LayerOnlyResidual(449968, 137814, 433396, 124330, 3092);
        Assert.Equal(4, poseLayerOnly);
        Assert.True(BodyMeshLayerAccounting.IsConsistent(449968, 137814, 433396, 124330, 3092, poseLayerOnly));

        var parkourLayerOnly = BodyMeshLayerAccounting.LayerOnlyResidual(56595, 26071, 50730, 20206, 13);
        Assert.Equal(13, parkourLayerOnly);
        Assert.True(BodyMeshLayerAccounting.IsConsistent(56595, 26071, 50730, 20206, 13, parkourLayerOnly));

        var movingChairLayerOnly = BodyMeshLayerAccounting.LayerOnlyResidual(8663, 3229, 5432, 0, 2);
        Assert.Equal(0, movingChairLayerOnly);
        Assert.True(BodyMeshLayerAccounting.IsConsistent(8663, 3229, 5432, 0, 2, movingChairLayerOnly));

        Assert.Equal(0, BodyMeshLayerAccounting.LayerOnlyResidual(734, 734, 0, 0, 0));
        Assert.Equal(0, BodyMeshLayerAccounting.LayerOnlyResidual(198, 198, 0, 0, 0));
        Assert.Equal(0, BodyMeshLayerAccounting.LayerOnlyResidual(172, 172, 0, 0, 0));
        Assert.Equal(0, BodyMeshLayerAccounting.LayerOnlyResidual(1377, 17, 1360, 0, 0));
        Assert.Equal(0, BodyMeshLayerAccounting.LayerOnlyResidual(1972, 7, 1972, 7, 0));
    }
}
