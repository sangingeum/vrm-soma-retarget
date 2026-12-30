using System.Numerics;
using System.Runtime.CompilerServices;
using VrmSomaRetarget.Canonical;

namespace VrmSomaRetarget.Retarget;

/// <summary>
/// Immutable, precomputed rest-pose bundle for a canonical <see cref="Canonical.Skeleton"/>,
/// avoiding repeated allocations of <see cref="Skeleton.RestPose"/>, forward-kinematic joint
/// positions, and per-joint rest bone lengths.
/// </summary>
public sealed class CachedRestPoseData
{
    private readonly float[] _boneLengths;

    internal CachedRestPoseData(Skeleton skeleton)
    {
        Skeleton = skeleton;
        var rest = skeleton.RestPose();
        var positions = new Vector3[skeleton.Count];
        for (var i = 0; i < skeleton.Count; i++)
        {
            positions[i] = skeleton.RestPosition(i);
        }

        RestPose = rest.WithJointPositions(positions);
        _boneLengths = new float[skeleton.Count];
        for (var i = 0; i < skeleton.Count; i++)
        {
            _boneLengths[i] = skeleton.BoneLength(i);
        }

        HipHeight = skeleton.HipHeight;
        Height = skeleton.Definition.Height;
        RootPosition = skeleton.RestPosition(skeleton.RootIndex);
    }

    /// <summary>The skeleton this rest-pose bundle was computed from.</summary>
    public Skeleton Skeleton { get; }

    /// <summary>Cached rest <see cref="Pose"/> with precomputed model-space joint positions.</summary>
    public Pose RestPose { get; }

    /// <summary>Rest distance in metres from each joint to its parent (<c>0</c> for the root).</summary>
    public IReadOnlyList<float> BoneLengths => _boneLengths;

    /// <summary>Rest height of the root joint (<c>Hips</c>) above the ground plane, in metres.</summary>
    public float HipHeight { get; }

    /// <summary>Character height from <see cref="SkeletonDefinition.Height"/>, in metres.</summary>
    public float Height { get; }

    /// <summary>Rest world position of the root joint (<c>Hips</c>), in metres.</summary>
    public Vector3 RootPosition { get; }

    /// <summary>Rest world orientations <c>O</c> of every joint in model space.</summary>
    public IReadOnlyList<Quaternion> RestWorldRotations => Skeleton.RestWorldRotations;

    /// <summary>Rest world positions <c>P_rest</c> of every joint in model space, metres.</summary>
    public IReadOnlyList<Vector3> RestPositions => Skeleton.RestPositions;
}

/// <summary>
/// Thread-safe, leak-free engine-agnostic cache for per-character <see cref="CachedRestPoseData"/>.
/// </summary>
/// <remarks>
/// <para>
/// Lookups keyed by <see cref="Skeleton"/> (<see cref="GetOrCompute"/>) use a
/// <see cref="ConditionalWeakTable{TKey, TValue}"/> so cached entries are automatically reclaimed
/// by the garbage collector when a skeleton is no longer referenced. Optional explicit string-keyed
/// entries (<see cref="GetOrAdd"/>) are bounded by <see cref="MaxNamedEntries"/> with strict LRU
/// eviction and can be invalidated individually or cleared.
/// </para>
/// </remarks>
public sealed class RestPoseCache
{
    private readonly object _gate = new();
    private ConditionalWeakTable<Skeleton, CachedRestPoseData> _bySkeleton = new();
    private readonly Dictionary<string, LinkedListNode<NamedEntry>> _byKey;
    private readonly LinkedList<NamedEntry> _lru = new();
    private int _weakEntryCount;
    private long _hits;
    private long _misses;
    private long _evictions;
    private long _estimatedBytes;

    /// <summary>
    /// Creates a new <see cref="RestPoseCache"/>.
    /// </summary>
    /// <param name="maxNamedEntries">Maximum number of explicit string-keyed entries retained before LRU eviction (default <c>256</c>).</param>
    public RestPoseCache(int maxNamedEntries = 256)
    {
        if (maxNamedEntries <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxNamedEntries), "Maximum named entries must be positive.");
        }

        MaxNamedEntries = maxNamedEntries;
        _byKey = new Dictionary<string, LinkedListNode<NamedEntry>>(StringComparer.Ordinal);
    }

    /// <summary>Maximum number of explicit string-keyed entries retained before LRU eviction.</summary>
    public int MaxNamedEntries { get; }

    /// <summary>Number of explicit string-keyed entries currently stored.</summary>
    public int NamedCount
    {
        get
        {
            lock (_gate)
            {
                return _byKey.Count;
            }
        }
    }

    /// <summary>Returns a point-in-time telemetry snapshot across both skeleton-keyed and named lookups.</summary>
    public CacheStatistics GetStatistics()
    {
        lock (_gate)
        {
            return new CacheStatistics(_weakEntryCount + _byKey.Count, _hits, _misses, _evictions, _estimatedBytes);
        }
    }

    /// <summary>
    /// Returns the cached <see cref="CachedRestPoseData"/> for <paramref name="skeleton"/>, or
    /// computes and caches it once (held weakly so <paramref name="skeleton"/> can be garbage-collected).
    /// </summary>
    public CachedRestPoseData GetOrCompute(Skeleton skeleton)
    {
        Guard.NotNull(skeleton);
        lock (_gate)
        {
            if (_bySkeleton.TryGetValue(skeleton, out var cached))
            {
                _hits++;
                return cached;
            }

            _misses++;
            var created = new CachedRestPoseData(skeleton);
            _bySkeleton.Add(skeleton, created);
            _weakEntryCount++;
            _estimatedBytes += EstimateBytes(skeleton);
            return created;
        }
    }

    /// <summary>
    /// Returns the cached <see cref="CachedRestPoseData"/> stored under explicit <paramref name="key"/>,
    /// or computes it from <paramref name="skeletonFactory"/> on a miss.
    /// </summary>
    public CachedRestPoseData GetOrAdd(string key, Func<Skeleton> skeletonFactory)
    {
        ValidateKey(key);
        Guard.NotNull(skeletonFactory);

        lock (_gate)
        {
            if (_byKey.TryGetValue(key, out var existing))
            {
                TouchLocked(existing);
                _hits++;
                return existing.Value.Data;
            }

            _misses++;
        }

        var skeleton = skeletonFactory() ?? throw new InvalidOperationException($"Skeleton factory for key '{key}' returned null.");
        var data = GetOrComputeWithoutStats(skeleton);
        var bytes = EstimateBytes(skeleton);

        lock (_gate)
        {
            if (_byKey.TryGetValue(key, out var raced))
            {
                TouchLocked(raced);
                return raced.Value.Data;
            }

            while (_byKey.Count >= MaxNamedEntries && _lru.Last is not null)
            {
                RemoveNamedLocked(_lru.Last);
                _evictions++;
            }

            var node = _lru.AddFirst(new NamedEntry(key, data, bytes));
            _byKey[key] = node;
            _estimatedBytes += bytes;
            return data;
        }
    }

    /// <summary>Removes a single explicit string-keyed entry. Returns <c>true</c> if found.</summary>
    public bool Invalidate(string key)
    {
        ValidateKey(key);
        lock (_gate)
        {
            if (!_byKey.TryGetValue(key, out var node))
            {
                return false;
            }

            RemoveNamedLocked(node);
            return true;
        }
    }

    /// <summary>Removes a single <see cref="Skeleton"/>-keyed entry. Returns <c>true</c> if found.</summary>
    public bool Invalidate(Skeleton skeleton)
    {
        Guard.NotNull(skeleton);
        lock (_gate)
        {
            if (!_bySkeleton.Remove(skeleton))
            {
                return false;
            }

            _weakEntryCount = Math.Max(0, _weakEntryCount - 1);
            _estimatedBytes = Math.Max(0L, _estimatedBytes - EstimateBytes(skeleton));
            return true;
        }
    }

    /// <summary>Clears all skeleton-keyed and named entries and resets telemetry counters.</summary>
    public void Clear()
    {
        lock (_gate)
        {
            _bySkeleton = new ConditionalWeakTable<Skeleton, CachedRestPoseData>();
            _byKey.Clear();
            _lru.Clear();
            _weakEntryCount = 0;
            _estimatedBytes = 0;
            _hits = 0;
            _misses = 0;
            _evictions = 0;
        }
    }

    private CachedRestPoseData GetOrComputeWithoutStats(Skeleton skeleton)
    {
        lock (_gate)
        {
            if (_bySkeleton.TryGetValue(skeleton, out var cached))
            {
                return cached;
            }

            var created = new CachedRestPoseData(skeleton);
            _bySkeleton.Add(skeleton, created);
            _weakEntryCount++;
            return created;
        }
    }

    private void TouchLocked(LinkedListNode<NamedEntry> node)
    {
        if (!ReferenceEquals(_lru.First, node))
        {
            _lru.Remove(node);
            _lru.AddFirst(node);
        }
    }

    private void RemoveNamedLocked(LinkedListNode<NamedEntry> node)
    {
        _byKey.Remove(node.Value.Key);
        _lru.Remove(node);
        _estimatedBytes = Math.Max(0L, _estimatedBytes - node.Value.EstimatedBytes);
    }

    private static long EstimateBytes(Skeleton skeleton)
        => 256L + skeleton.Count * 32L;

    private static void ValidateKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            throw new ArgumentException("Cache key must not be null or whitespace.", nameof(key));
        }
    }

    private sealed class NamedEntry
    {
        public readonly string Key;
        public readonly CachedRestPoseData Data;
        public readonly long EstimatedBytes;

        public NamedEntry(string key, CachedRestPoseData data, long estimatedBytes)
        {
            Key = key;
            Data = data;
            EstimatedBytes = estimatedBytes;
        }
    }
}
