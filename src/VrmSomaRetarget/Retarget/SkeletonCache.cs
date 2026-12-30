using System.Security.Cryptography;
using System.Text;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Mapping;
using VrmSomaRetarget.Vrm;

namespace VrmSomaRetarget.Retarget;

/// <summary>
/// Thread-safe, bounded-LRU cache for parsed <see cref="VrmModel"/> and canonical
/// <see cref="Skeleton"/> instances, eliminating repeated GLB parsing, node-graph construction,
/// and rest-pose normalization when the same character asset is loaded multiple times.
/// </summary>
/// <remarks>
/// <para>
/// File-based lookups (<see cref="GetOrLoadVrmFile"/>) key on the canonical full path, the
/// streaming SHA-256 hash of the file's bytes, and the serialized
/// <see cref="BoneMappingOverride"/> (when supplied), so editing a file on disk or changing the
/// override automatically invalidates the stale entry. Byte-based lookups
/// (<see cref="GetOrLoadVrmBytes"/>) key on the SHA-256 content hash plus optional override.
/// Arbitrary non-VRM skeletons (Mixamo, BVH, Custom) can be cached under caller-supplied keys via
/// <see cref="GetOrAdd"/>.
/// </para>
/// <para>
/// Eviction policy: strict least-recently-used (LRU) bounded by <see cref="MaxEntries"/>.
/// </para>
/// </remarks>
public sealed class SkeletonCache
{
    private readonly object _gate = new();
    private readonly Dictionary<string, LinkedListNode<CacheEntry>> _map;
    private readonly LinkedList<CacheEntry> _lru = new();
    private long _hits;
    private long _misses;
    private long _evictions;
    private long _estimatedBytes;

    /// <summary>
    /// Creates a new <see cref="SkeletonCache"/> with the given maximum entry capacity.
    /// </summary>
    /// <param name="maxEntries">Maximum number of cached entries before LRU eviction (default <c>128</c>).</param>
    public SkeletonCache(int maxEntries = 128)
    {
        if (maxEntries <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxEntries), "Maximum entries must be positive.");
        }

        MaxEntries = maxEntries;
        _map = new Dictionary<string, LinkedListNode<CacheEntry>>(StringComparer.Ordinal);
    }

    /// <summary>Maximum number of cached entries retained before LRU eviction.</summary>
    public int MaxEntries { get; }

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

    /// <summary>Returns a point-in-time snapshot of cache counts, hits, misses, evictions, and estimated bytes.</summary>
    public CacheStatistics GetStatistics()
    {
        lock (_gate)
        {
            return new CacheStatistics(_map.Count, _hits, _misses, _evictions, _estimatedBytes);
        }
    }

    /// <summary>
    /// Loads a VRM 1.0 / 0.x file via <see cref="VrmAdapter.ReadFile(string, BoneMappingOverride?)"/>
    /// or returns the cached <see cref="VrmModel"/> when the canonical path, file SHA-256 content
    /// hash, and <paramref name="mappingOverride"/> match a prior load.
    /// </summary>
    public VrmModel GetOrLoadVrmFile(string path, BoneMappingOverride? mappingOverride = null)
    {
        Guard.NotNull(path);
        var fullPath = Path.GetFullPath(path);
        var contentHash = ComputeFileSha256Hex(fullPath);
        var key = BuildVrmFileKey(fullPath, contentHash, mappingOverride);

        lock (_gate)
        {
            if (_map.TryGetValue(key, out var existing) && existing.Value.VrmModel is not null)
            {
                TouchLocked(existing);
                _hits++;
                return existing.Value.VrmModel;
            }

            _misses++;
        }

        var loaded = VrmAdapter.ReadFile(fullPath, mappingOverride);
        var estBytes = EstimateModelBytes(loaded);

        lock (_gate)
        {
            if (_map.TryGetValue(key, out var raced) && raced.Value.VrmModel is not null)
            {
                TouchLocked(raced);
                return raced.Value.VrmModel;
            }

            PutLocked(key, new CacheEntry(key, loaded.Skeleton, loaded, estBytes));
            return loaded;
        }
    }

    /// <summary>
    /// Parses VRM 1.0 / 0.x bytes via <see cref="VrmAdapter.Read(byte[], BoneMappingOverride?, string?)"/>
    /// or returns the cached <see cref="VrmModel"/> when the byte SHA-256 content hash,
    /// <paramref name="mappingOverride"/>, and <paramref name="name"/> match a prior load.
    /// </summary>
    public VrmModel GetOrLoadVrmBytes(
        byte[] glbBytes,
        BoneMappingOverride? mappingOverride = null,
        string? name = null)
    {
        Guard.NotNull(glbBytes);
        var contentHash = ComputeBytesSha256Hex(glbBytes);
        var key = BuildVrmBytesKey(contentHash, mappingOverride, name);

        lock (_gate)
        {
            if (_map.TryGetValue(key, out var existing) && existing.Value.VrmModel is not null)
            {
                TouchLocked(existing);
                _hits++;
                return existing.Value.VrmModel;
            }

            _misses++;
        }

        var loaded = VrmAdapter.Read(glbBytes, mappingOverride, name);
        var estBytes = EstimateModelBytes(loaded);

        lock (_gate)
        {
            if (_map.TryGetValue(key, out var raced) && raced.Value.VrmModel is not null)
            {
                TouchLocked(raced);
                return raced.Value.VrmModel;
            }

            PutLocked(key, new CacheEntry(key, loaded.Skeleton, loaded, estBytes));
            return loaded;
        }
    }

    /// <summary>
    /// Returns the cached canonical <see cref="Skeleton"/> for <paramref name="key"/>, or invokes
    /// <paramref name="factory"/> on a miss and caches the resulting skeleton.
    /// </summary>
    public Skeleton GetOrAdd(string key, Func<Skeleton> factory)
    {
        ValidateKey(key);
        Guard.NotNull(factory);

        lock (_gate)
        {
            if (_map.TryGetValue(key, out var existing) && existing.Value.Skeleton is not null)
            {
                TouchLocked(existing);
                _hits++;
                return existing.Value.Skeleton;
            }

            _misses++;
        }

        var created = factory() ?? throw new InvalidOperationException($"Skeleton factory for key '{key}' returned null.");
        var estBytes = EstimateSkeletonBytes(created);

        lock (_gate)
        {
            if (_map.TryGetValue(key, out var raced) && raced.Value.Skeleton is not null)
            {
                TouchLocked(raced);
                return raced.Value.Skeleton;
            }

            PutLocked(key, new CacheEntry(key, created, null, estBytes));
            return created;
        }
    }

    /// <summary>Attempts to retrieve a cached <see cref="Skeleton"/> by its explicit <paramref name="key"/>.</summary>
    public bool TryGet(string key, out Skeleton? skeleton)
    {
        ValidateKey(key);
        lock (_gate)
        {
            if (_map.TryGetValue(key, out var node) && node.Value.Skeleton is not null)
            {
                TouchLocked(node);
                _hits++;
                skeleton = node.Value.Skeleton;
                return true;
            }

            _misses++;
            skeleton = null;
            return false;
        }
    }

    /// <summary>Removes a single entry by explicit <paramref name="key"/>. Returns <c>true</c> if present.</summary>
    public bool Invalidate(string key)
    {
        ValidateKey(key);
        lock (_gate)
        {
            if (!_map.TryGetValue(key, out var node))
            {
                return false;
            }

            RemoveNodeLocked(node);
            return true;
        }
    }

    /// <summary>
    /// Removes all cached VRM file entries associated with <paramref name="path"/> (regardless of
    /// file hash or override). Returns the number of entries removed.
    /// </summary>
    public int InvalidateVrmFile(string path)
    {
        Guard.NotNull(path);
        var prefix = "vrm-file:" + Path.GetFullPath(path) + "|";
        lock (_gate)
        {
            var toRemove = new List<LinkedListNode<CacheEntry>>();
            foreach (var pair in _map)
            {
                if (pair.Key.StartsWith(prefix, StringComparison.Ordinal))
                {
                    toRemove.Add(pair.Value);
                }
            }

            for (var i = 0; i < toRemove.Count; i++)
            {
                RemoveNodeLocked(toRemove[i]);
            }

            return toRemove.Count;
        }
    }

    /// <summary>Clears all entries from the cache and resets telemetry counters.</summary>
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

        while (_map.Count >= MaxEntries && _lru.Last is not null)
        {
            RemoveNodeLocked(_lru.Last);
            _evictions++;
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

    private static string BuildVrmFileKey(string fullPath, string contentHash, BoneMappingOverride? mappingOverride)
    {
        var ovHash = ComputeOverrideHashHex(mappingOverride);
        return $"vrm-file:{fullPath}|{contentHash}|{ovHash}";
    }

    private static string BuildVrmBytesKey(string contentHash, BoneMappingOverride? mappingOverride, string? name)
    {
        var ovHash = ComputeOverrideHashHex(mappingOverride);
        return $"vrm-bytes:{contentHash}|{ovHash}|{name ?? string.Empty}";
    }

    private static string ComputeFileSha256Hex(string fullPath)
    {
        using var stream = File.OpenRead(fullPath);
        using var sha = SHA256.Create();
        return BytesToHex(sha.ComputeHash(stream));
    }

    private static string ComputeBytesSha256Hex(byte[] data)
    {
        using var sha = SHA256.Create();
        return BytesToHex(sha.ComputeHash(data));
    }

    private static string ComputeOverrideHashHex(BoneMappingOverride? mappingOverride)
    {
        if (mappingOverride is null)
        {
            return "none";
        }

        var json = mappingOverride.ToJson();
        using var sha = SHA256.Create();
        return BytesToHex(sha.ComputeHash(Encoding.UTF8.GetBytes(json)));
    }

    private static string BytesToHex(byte[] bytes)
    {
        var sb = new StringBuilder(bytes.Length * 2);
        for (var i = 0; i < bytes.Length; i++)
        {
            sb.Append(bytes[i].ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
        }

        return sb.ToString();
    }

    private static long EstimateModelBytes(VrmModel model)
        => (model.Skeleton is null ? 256L : EstimateSkeletonBytes(model.Skeleton)) + 512L + model.Diagnostics.Count * 128L;

    private static long EstimateSkeletonBytes(Skeleton skeleton)
        => 512L + skeleton.Count * 160L;

    private static void ValidateKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            throw new ArgumentException("Cache key must not be null or whitespace.", nameof(key));
        }
    }

    private sealed class CacheEntry
    {
        public readonly string Key;
        public readonly Skeleton? Skeleton;
        public readonly VrmModel? VrmModel;
        public readonly long EstimatedBytes;

        public CacheEntry(string key, Skeleton? skeleton, VrmModel? vrmModel, long estimatedBytes)
        {
            Key = key;
            Skeleton = skeleton;
            VrmModel = vrmModel;
            EstimatedBytes = estimatedBytes;
        }
    }
}
