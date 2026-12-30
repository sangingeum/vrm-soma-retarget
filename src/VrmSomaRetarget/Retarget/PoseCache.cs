using System.Numerics;
using System.Runtime.CompilerServices;
using VrmSomaRetarget.Canonical;

namespace VrmSomaRetarget.Retarget;

/// <summary>
/// Thread-safe, bounded-LRU memoization cache for repeated single-pose retargeting
/// (<see cref="RetargetCore.Transfer"/>) and quantized clip-frame sampling
/// (<see cref="RuntimeClipPlayer.Sample(float, RuntimePoseBuffer, bool)"/>).
/// </summary>
/// <remarks>
/// <para>
/// <b>Eviction policy and memory bound:</b> Strict least-recently-used (LRU) eviction enforced on
/// both <see cref="MaxEntries"/> (default <c>1024</c>) and <see cref="MaxEstimatedBytes"/>
/// (default <c>16 MiB</c>). Whenever inserting a new entry would exceed either bound, the least
/// recently accessed entries are evicted first until both bounds hold.
/// </para>
/// <para>
/// <b>Determinism:</b> Single-pose transfer keys hash the exact IEEE-754 bit representation of
/// every rotation component and root translation alongside source and target skeleton identities
/// (and validate exact pose equality on hit to prevent hash collisions), so identical inputs
/// always return identical results and any bit change triggers recomputation.
/// </para>
/// </remarks>
public sealed class PoseCache
{
    /// <summary>Default maximum entry count (<c>1024</c>).</summary>
    public const int DefaultMaxEntries = 1024;

    /// <summary>Default maximum estimated memory footprint (<c>16 MiB</c>).</summary>
    public const long DefaultMaxEstimatedBytes = 16L * 1024L * 1024L;

    private readonly object _gate = new();
    private readonly Dictionary<string, LinkedListNode<CacheEntry>> _map;
    private readonly LinkedList<CacheEntry> _lru = new();
    private long _hits;
    private long _misses;
    private long _evictions;
    private long _estimatedBytes;

    /// <summary>
    /// Creates a new <see cref="PoseCache"/> with explicit entry-count and estimated-byte bounds.
    /// </summary>
    public PoseCache(int maxEntries = DefaultMaxEntries, long maxEstimatedBytes = DefaultMaxEstimatedBytes)
    {
        if (maxEntries <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxEntries), "Maximum entries must be positive.");
        }

        if (maxEstimatedBytes <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxEstimatedBytes), "Maximum estimated bytes must be positive.");
        }

        MaxEntries = maxEntries;
        MaxEstimatedBytes = maxEstimatedBytes;
        _map = new Dictionary<string, LinkedListNode<CacheEntry>>(StringComparer.Ordinal);
    }

    /// <summary>Maximum number of cached pose entries retained before LRU eviction.</summary>
    public int MaxEntries { get; }

    /// <summary>Maximum estimated memory footprint in bytes retained before LRU eviction.</summary>
    public long MaxEstimatedBytes { get; }

    /// <summary>Current number of cached entries.</summary>
    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _map.Count;
            }
        }
    }

    /// <summary>Current estimated memory footprint of cached entries in bytes.</summary>
    public long EstimatedBytes
    {
        get
        {
            lock (_gate)
            {
                return _estimatedBytes;
            }
        }
    }

    /// <summary>Returns a point-in-time snapshot of cache counts, hits, misses, evictions, and estimated bytes.</summary>
    public CacheStatistics GetStatistics()
    {
        lock (_gate)
        {
            return new CacheStatistics(_map.Count, _hits, _misses, _evictions, _estimatedBytes);
        }
    }

    /// <summary>
    /// Returns the memoized <see cref="RetargetResult"/> for transferring
    /// <paramref name="sourcePose"/> from <paramref name="source"/> to <paramref name="target"/>,
    /// or computes and caches it via <see cref="RetargetCore.Transfer"/> on a miss.
    /// </summary>
    public RetargetResult GetOrTransfer(Pose sourcePose, Skeleton source, Skeleton target)
    {
        Guard.NotNull(sourcePose);
        Guard.NotNull(source);
        Guard.NotNull(target);

        var poseHash = ComputePoseBitHash(sourcePose);
        var key = BuildTransferKey(source, target, poseHash);

        lock (_gate)
        {
            if (_map.TryGetValue(key, out var existing)
                && existing.Value.RetargetResult is not null
                && existing.Value.MatchesTransfer(source, target, sourcePose))
            {
                TouchLocked(existing);
                _hits++;
                return existing.Value.RetargetResult;
            }

            _misses++;
        }

        var computed = RetargetCore.Transfer(sourcePose, source, target);
        var sourceSnapshot = sourcePose.Clone();
        var estBytes = EstimateTransferBytes(sourcePose, computed);

        lock (_gate)
        {
            if (_map.TryGetValue(key, out var raced)
                && raced.Value.RetargetResult is not null
                && raced.Value.MatchesTransfer(source, target, sourcePose))
            {
                TouchLocked(raced);
                return raced.Value.RetargetResult;
            }

            PutLocked(key, CacheEntry.ForTransfer(key, source, target, sourceSnapshot, computed, estBytes));
            return computed;
        }
    }

    /// <summary>
    /// Returns a memoized sampled <see cref="Pose"/> for <paramref name="player"/> at
    /// <paramref name="timeSeconds"/> quantized to <paramref name="quantizationHz"/> Hz, keyed by
    /// <paramref name="clipKey"/>, target skeleton identity, quantized tick, and <paramref name="loop"/>.
    /// </summary>
    public Pose GetOrSample(
        string clipKey,
        RuntimeClipPlayer player,
        float timeSeconds,
        bool loop = true,
        int quantizationHz = 60)
    {
        ValidateClipKey(clipKey);
        Guard.NotNull(player);
        ValidateSampleInputs(timeSeconds, quantizationHz);

        var quantizedTick = QuantizeTime(timeSeconds, quantizationHz);
        var quantizedTime = (float)((double)quantizedTick / quantizationHz);
        var key = BuildSampleKey(clipKey, player.Target, quantizedTick, loop, quantizationHz);

        lock (_gate)
        {
            if (_map.TryGetValue(key, out var existing)
                && existing.Value.SampledPose is not null
                && ReferenceEquals(existing.Value.TargetSkeleton, player.Target))
            {
                TouchLocked(existing);
                _hits++;
                return existing.Value.SampledPose;
            }

            _misses++;
        }

        var buffer = new RuntimePoseBuffer(player.Target);
        player.Sample(quantizedTime, buffer, loop);
        var pose = buffer.ToPose();
        var estBytes = EstimatePoseBytes(pose);

        lock (_gate)
        {
            if (_map.TryGetValue(key, out var raced)
                && raced.Value.SampledPose is not null
                && ReferenceEquals(raced.Value.TargetSkeleton, player.Target))
            {
                TouchLocked(raced);
                return raced.Value.SampledPose;
            }

            PutLocked(key, CacheEntry.ForSample(key, clipKey, player.Target, pose, quantizedTime, estBytes));
            return pose;
        }
    }

    /// <summary>
    /// Samples <paramref name="player"/> at <paramref name="timeSeconds"/> (quantized to
    /// <paramref name="quantizationHz"/> Hz) and writes the result into
    /// <paramref name="destination"/>, reusing the cached <see cref="Pose"/> on hits without
    /// repeating slerp or allocating a new <see cref="Pose"/>.
    /// </summary>
    public bool SampleInto(
        string clipKey,
        RuntimeClipPlayer player,
        float timeSeconds,
        RuntimePoseBuffer destination,
        bool loop = true,
        int quantizationHz = 60)
    {
        ValidateClipKey(clipKey);
        Guard.NotNull(player);
        Guard.NotNull(destination);
        ValidateSampleInputs(timeSeconds, quantizationHz);

        var quantizedTick = QuantizeTime(timeSeconds, quantizationHz);
        var quantizedTime = (float)((double)quantizedTick / quantizationHz);
        var key = BuildSampleKey(clipKey, player.Target, quantizedTick, loop, quantizationHz);

        Pose? hitPose = null;
        lock (_gate)
        {
            if (_map.TryGetValue(key, out var existing)
                && existing.Value.SampledPose is not null
                && ReferenceEquals(existing.Value.TargetSkeleton, player.Target))
            {
                TouchLocked(existing);
                _hits++;
                hitPose = existing.Value.SampledPose;
            }
            else
            {
                _misses++;
            }
        }

        if (hitPose is not null)
        {
            destination.WriteFrom(hitPose, quantizedTime);
            return true;
        }

        player.Sample(quantizedTime, destination, loop);
        var snapshot = destination.ToPose();
        var estBytes = EstimatePoseBytes(snapshot);

        lock (_gate)
        {
            if (!_map.ContainsKey(key))
            {
                PutLocked(key, CacheEntry.ForSample(key, clipKey, player.Target, snapshot, quantizedTime, estBytes));
            }
        }

        return false;
    }

    /// <summary>
    /// Removes all cached clip-sample entries registered under <paramref name="clipKey"/>.
    /// Returns the number of entries removed.
    /// </summary>
    public int InvalidateClip(string clipKey)
    {
        ValidateClipKey(clipKey);
        lock (_gate)
        {
            var toRemove = new List<LinkedListNode<CacheEntry>>();
            foreach (var node in _map.Values)
            {
                if (string.Equals(node.Value.ClipKey, clipKey, StringComparison.Ordinal))
                {
                    toRemove.Add(node);
                }
            }

            for (var i = 0; i < toRemove.Count; i++)
            {
                RemoveNodeLocked(toRemove[i]);
            }

            return toRemove.Count;
        }
    }

    /// <summary>Clears all entries and resets telemetry counters.</summary>
    public void Clear()
    {
        lock (_gate)
        {
            _map.Clear();
            _lru.Clear();
            _estimatedBytes = 0;
            _hits = 0;
            _misses = 0;
            _evictions = 0;
        }
    }

    private void PutLocked(string key, CacheEntry entry)
    {
        if (_map.TryGetValue(key, out var existing))
        {
            RemoveNodeLocked(existing);
        }

        // Enforce strict entry-count and estimated-byte bounds via LRU eviction.
        while ((_map.Count >= MaxEntries || (_estimatedBytes + entry.EstimatedBytes > MaxEstimatedBytes && _map.Count > 0))
            && _lru.Last is not null)
        {
            RemoveNodeLocked(_lru.Last);
            _evictions++;
        }

        // If a single entry by itself exceeds MaxEstimatedBytes, do not store it.
        if (entry.EstimatedBytes > MaxEstimatedBytes)
        {
            _evictions++;
            return;
        }

        var node = _lru.AddFirst(entry);
        _map[key] = node;
        _estimatedBytes += entry.EstimatedBytes;
    }

    private void TouchLocked(LinkedListNode<CacheEntry> node)
    {
        if (!ReferenceEquals(_lru.First, node))
        {
            _lru.Remove(node);
            _lru.AddFirst(node);
        }
    }

    private void RemoveNodeLocked(LinkedListNode<CacheEntry> node)
    {
        _map.Remove(node.Value.Key);
        _lru.Remove(node);
        _estimatedBytes = Math.Max(0L, _estimatedBytes - node.Value.EstimatedBytes);
    }

    private static string BuildTransferKey(Skeleton source, Skeleton target, ulong poseHash)
        => string.Format(
            System.Globalization.CultureInfo.InvariantCulture,
            "xfer:{0:x8}:{1:x8}:{2:x16}",
            RuntimeHelpers.GetHashCode(source),
            RuntimeHelpers.GetHashCode(target),
            poseHash);

    private static string BuildSampleKey(string clipKey, Skeleton target, long tick, bool loop, int hz)
        => string.Format(
            System.Globalization.CultureInfo.InvariantCulture,
            "sample:{0}|{1:x8}|{2}|{3}|{4}",
            clipKey,
            RuntimeHelpers.GetHashCode(target),
            tick,
            loop ? 1 : 0,
            hz);

    private static long QuantizeTime(float timeSeconds, int quantizationHz)
        => (long)Math.Round((double)timeSeconds * quantizationHz, MidpointRounding.AwayFromZero);

    private static ulong ComputePoseBitHash(Pose pose)
    {
        // Deterministic 64-bit FNV-1a over raw IEEE-754 float bits (exact bit sensitivity).
        const ulong offsetBasis = 14695981039346656037UL;
        const ulong prime = 1099511628211UL;
        var hash = offsetBasis;

        hash = MixInt32(hash, pose.JointCount, prime);
        hash = MixFloat(hash, pose.RootTranslation.X, prime);
        hash = MixFloat(hash, pose.RootTranslation.Y, prime);
        hash = MixFloat(hash, pose.RootTranslation.Z, prime);

        var rots = pose.LocalRotations;
        for (var i = 0; i < rots.Length; i++)
        {
            var q = rots[i];
            hash = MixFloat(hash, q.X, prime);
            hash = MixFloat(hash, q.Y, prime);
            hash = MixFloat(hash, q.Z, prime);
            hash = MixFloat(hash, q.W, prime);
        }

        return hash;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ulong MixFloat(ulong hash, float value, ulong prime)
        => MixInt32(hash, BitConverter.SingleToInt32Bits(value), prime);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ulong MixInt32(ulong hash, int bits, ulong prime)
    {
        var u = unchecked((uint)bits);
        hash ^= (byte)(u & 0xFFu);
        hash *= prime;
        hash ^= (byte)((u >> 8) & 0xFFu);
        hash *= prime;
        hash ^= (byte)((u >> 16) & 0xFFu);
        hash *= prime;
        hash ^= (byte)((u >> 24) & 0xFFu);
        hash *= prime;
        return hash;
    }

    private static long EstimateTransferBytes(Pose sourcePose, RetargetResult result)
        => 256L + sourcePose.JointCount * 16L + result.Pose.JointCount * 28L + result.Diagnostics.Count * 96L;

    private static long EstimatePoseBytes(Pose pose)
        => 128L + pose.JointCount * 28L;

    private static void ValidateClipKey(string clipKey)
    {
        if (string.IsNullOrWhiteSpace(clipKey))
        {
            throw new ArgumentException("Clip key must not be null or whitespace.", nameof(clipKey));
        }
    }

    private static void ValidateSampleInputs(float timeSeconds, int quantizationHz)
    {
        if (!float.IsFinite(timeSeconds))
        {
            throw new ArgumentException("Sample time must be finite.", nameof(timeSeconds));
        }

        if (quantizationHz <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantizationHz), "Quantization frequency must be positive.");
        }
    }

    private static bool PosesBitEqual(Pose a, Pose b)
    {
        if (a.JointCount != b.JointCount)
        {
            return false;
        }

        if (BitConverter.SingleToInt32Bits(a.RootTranslation.X) != BitConverter.SingleToInt32Bits(b.RootTranslation.X)
            || BitConverter.SingleToInt32Bits(a.RootTranslation.Y) != BitConverter.SingleToInt32Bits(b.RootTranslation.Y)
            || BitConverter.SingleToInt32Bits(a.RootTranslation.Z) != BitConverter.SingleToInt32Bits(b.RootTranslation.Z))
        {
            return false;
        }

        var ra = a.LocalRotations;
        var rb = b.LocalRotations;
        for (var i = 0; i < ra.Length; i++)
        {
            if (BitConverter.SingleToInt32Bits(ra[i].X) != BitConverter.SingleToInt32Bits(rb[i].X)
                || BitConverter.SingleToInt32Bits(ra[i].Y) != BitConverter.SingleToInt32Bits(rb[i].Y)
                || BitConverter.SingleToInt32Bits(ra[i].Z) != BitConverter.SingleToInt32Bits(rb[i].Z)
                || BitConverter.SingleToInt32Bits(ra[i].W) != BitConverter.SingleToInt32Bits(rb[i].W))
            {
                return false;
            }
        }

        return true;
    }

    private sealed class CacheEntry
    {
        public readonly string Key;
        public readonly string? ClipKey;
        public readonly Skeleton? SourceSkeleton;
        public readonly Skeleton TargetSkeleton;
        public readonly Pose? SourcePoseSnapshot;
        public readonly RetargetResult? RetargetResult;
        public readonly Pose? SampledPose;
        public readonly float SampledTime;
        public readonly long EstimatedBytes;

        private CacheEntry(
            string key,
            string? clipKey,
            Skeleton? sourceSkeleton,
            Skeleton targetSkeleton,
            Pose? sourcePoseSnapshot,
            RetargetResult? retargetResult,
            Pose? sampledPose,
            float sampledTime,
            long estimatedBytes)
        {
            Key = key;
            ClipKey = clipKey;
            SourceSkeleton = sourceSkeleton;
            TargetSkeleton = targetSkeleton;
            SourcePoseSnapshot = sourcePoseSnapshot;
            RetargetResult = retargetResult;
            SampledPose = sampledPose;
            SampledTime = sampledTime;
            EstimatedBytes = estimatedBytes;
        }

        public static CacheEntry ForTransfer(
            string key,
            Skeleton source,
            Skeleton target,
            Pose sourcePoseSnapshot,
            RetargetResult result,
            long estimatedBytes)
            => new(key, null, source, target, sourcePoseSnapshot, result, null, 0f, estimatedBytes);

        public static CacheEntry ForSample(
            string key,
            string clipKey,
            Skeleton target,
            Pose sampledPose,
            float sampledTime,
            long estimatedBytes)
            => new(key, clipKey, null, target, null, null, sampledPose, sampledTime, estimatedBytes);

        public bool MatchesTransfer(Skeleton source, Skeleton target, Pose sourcePose)
            => ReferenceEquals(SourceSkeleton, source)
                && ReferenceEquals(TargetSkeleton, target)
                && SourcePoseSnapshot is not null
                && PosesBitEqual(SourcePoseSnapshot, sourcePose);
    }
}
