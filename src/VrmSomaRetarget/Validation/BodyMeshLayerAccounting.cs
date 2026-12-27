namespace VrmSomaRetarget.Validation;

/// <summary>
/// Accounting for the two-layer body-mesh penetration metric (the body skin layer and the
/// clothing layer). The two layers are NOT a partition of the inside test: a skirt surface
/// sample's algebraic ray-crossing vote is counted over each layer separately and the
/// whole-mesh vote is the sum of the two. A sample can therefore be inside both layer votes,
/// inside neither layer vote while the summed whole-mesh vote is above the threshold, or
/// inside exactly one layer vote while the summed whole-mesh vote is not (the other layer's
/// vote is negative, as with the open blouse bowl seen from outside). The exact identity is
/// <c>whole = skin + clothing - both + neither - layerOnly</c>, where <c>layerOnly</c> is the
/// count of samples inside exactly one layer vote whose summed whole-mesh vote is not above
/// the threshold. The helper also exposes the residual form <c>skin + clothing - both +
/// neither - whole</c>, which must equal the explicit <c>layerOnly</c> count.
/// </summary>
public static class BodyMeshLayerAccounting
{
    /// <summary>The residual layer-only count implied by the reported clip or frame counts.</summary>
    public static long LayerOnlyResidual(long whole, long skin, long clothing, long both, long neither)
    {
        return skin + clothing - both + neither - whole;
    }

    /// <summary>The whole-mesh count implied by the layer counts and the explicit layer-only count.</summary>
    public static long ExpectedWhole(long skin, long clothing, long both, long neither, long layerOnly)
    {
        return skin + clothing - both + neither - layerOnly;
    }

    /// <summary>True when the counts satisfy the two-layer accounting identity exactly.</summary>
    public static bool IsConsistent(long whole, long skin, long clothing, long both, long neither, long layerOnly)
    {
        return ExpectedWhole(skin, clothing, both, neither, layerOnly) == whole;
    }
}
