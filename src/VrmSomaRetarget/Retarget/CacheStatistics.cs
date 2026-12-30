namespace VrmSomaRetarget.Retarget;

/// <summary>
/// Point-in-time telemetry snapshot for <see cref="SkeletonCache"/>, <see cref="RestPoseCache"/>,
/// and <see cref="PoseCache"/>.
/// </summary>
public readonly record struct CacheStatistics(
    int Count,
    long Hits,
    long Misses,
    long Evictions,
    long EstimatedBytes)
{
    /// <summary>Total lookup attempts (<see cref="Hits"/> + <see cref="Misses"/>).</summary>
    public long TotalLookups => Hits + Misses;

    /// <summary>Cache hit fraction in <c>[0, 1]</c>, or <c>0</c> when no lookups have been recorded.</summary>
    public double HitRate => TotalLookups > 0 ? (double)Hits / TotalLookups : 0.0;
}
