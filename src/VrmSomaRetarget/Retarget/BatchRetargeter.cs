using System.Diagnostics;
using System.Threading.Tasks;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Soma;

namespace VrmSomaRetarget.Retarget;

/// <summary>
/// Configuration options for <see cref="BatchRetargeter"/> multi-character clip transfer.
/// </summary>
public sealed class BatchRetargetOptions
{
    /// <summary>Default batch options: parallel execution enabled (ThreadPool default), per-character rest caches reused.</summary>
    public static BatchRetargetOptions Default { get; } = new();

    /// <summary>
    /// When <c>true</c> (default) and more than one character is supplied (with
    /// <see cref="MaxDegreeOfParallelism"/> not equal to <c>1</c>), transfers characters concurrently
    /// via <see cref="Parallel.For(int, int, ParallelOptions, Action{int})"/> into pre-allocated
    /// output slots. Output order and values are strictly deterministic and bit-identical between
    /// sequential and parallel execution.
    /// </summary>
    public bool EnableParallelism { get; init; } = true;

    /// <summary>
    /// Maximum worker concurrency when <see cref="EnableParallelism"/> is <c>true</c>.
    /// Use <c>-1</c> (default) for the runtime's default parallelism, or any positive integer (<c>1</c>
    /// forces sequential execution).
    /// </summary>
    public int MaxDegreeOfParallelism { get; init; } = -1;

    /// <summary>
    /// Optional <see cref="CharacterRetargetConfig"/> applied to every character when transferring
    /// onto raw <see cref="Skeleton"/> targets, or overriding individual profile configs when
    /// supplied to profile-based overloads. When <c>null</c>, raw skeletons use
    /// <see cref="CharacterRetargetConfig.Default"/> and profiles use their own
    /// <see cref="CharacterRetargetProfile.Config"/>.
    /// </summary>
    public CharacterRetargetConfig? SharedConfig { get; init; }

    internal void Validate()
    {
        if (MaxDegreeOfParallelism != -1 && MaxDegreeOfParallelism < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(MaxDegreeOfParallelism),
                MaxDegreeOfParallelism,
                "MaxDegreeOfParallelism must be -1 or >= 1.");
        }
    }
}

/// <summary>
/// Per-character output entry produced by <see cref="BatchRetargeter"/>, preserving input character
/// ordering and exposing rest-cache reuse observability.
/// </summary>
public sealed class BatchCharacterResult
{
    internal BatchCharacterResult(
        int characterIndex,
        string characterId,
        TransferClipResult transfer,
        CharacterRetargetProfile? profile,
        bool restCacheReused)
    {
        CharacterIndex = characterIndex;
        CharacterId = characterId;
        Transfer = transfer;
        Profile = profile;
        RestCacheReused = restCacheReused;
    }

    /// <summary>Zero-based index matching the character's position in the input collection.</summary>
    public int CharacterIndex { get; }

    /// <summary>Identifier of the character (<see cref="CharacterRetargetProfile.CharacterId"/> or <see cref="SkeletonDefinition.Name"/>).</summary>
    public string CharacterId { get; }

    /// <summary>The retargeted clip result for this character (bit-identical to single-character transfer).</summary>
    public TransferClipResult Transfer { get; }

    /// <summary>The <see cref="CharacterRetargetProfile"/> whose cached rest pose was reused, or <c>null</c> for raw <see cref="Skeleton"/> calls.</summary>
    public CharacterRetargetProfile? Profile { get; }

    /// <summary>Whether the character's precomputed rest pose cache was reused without rebuilding rest kinematics.</summary>
    public bool RestCacheReused { get; }

    /// <summary>Wraps <see cref="Transfer"/> in a zero-allocation <see cref="RuntimeClipPlayer"/>.</summary>
    public RuntimeClipPlayer CreatePlayer() => RuntimeClipPlayer.FromTransferResult(Transfer);
}

/// <summary>
/// Aggregate outcome of a multi-character <see cref="BatchRetargeter"/> run: carries all N
/// character results in deterministic input order plus shared-decode, rest-cache reuse, and timing
/// telemetry.
/// </summary>
public sealed class BatchRetargetResult
{
    internal BatchRetargetResult(
        string? clipName,
        int frameCount,
        IReadOnlyList<BatchCharacterResult> results,
        int sourceFramesDecoded,
        int soma77ExpansionsPerformed,
        int restCacheHits,
        bool usedParallelism,
        double elapsedMilliseconds)
    {
        ClipName = clipName;
        FrameCount = frameCount;
        Results = results;
        SourceFramesDecoded = sourceFramesDecoded;
        Soma77ExpansionsPerformed = soma77ExpansionsPerformed;
        RestCacheHits = restCacheHits;
        UsedParallelism = usedParallelism;
        ElapsedMilliseconds = elapsedMilliseconds;
    }

    /// <summary>Name of the source clip.</summary>
    public string? ClipName { get; }

    /// <summary>Number of frames in the source clip.</summary>
    public int FrameCount { get; }

    /// <summary>Number of characters transferred in this batch.</summary>
    public int CharacterCount => Results.Count;

    /// <summary>Per-character results in deterministic input order (<c>0..CharacterCount - 1</c>).</summary>
    public IReadOnlyList<BatchCharacterResult> Results { get; }

    /// <summary>
    /// Total source frames decoded across the entire batch. When all characters share the same
    /// source rest reference and expansion mode, this equals <see cref="FrameCount"/> (decoded once
    /// for all N characters rather than <c>N * FrameCount</c>).
    /// </summary>
    public int SourceFramesDecoded { get; }

    /// <summary>
    /// Total SOMA-30 to SOMA-77 relaxed-hands clip expansions performed across the batch (at most 1
    /// per distinct <see cref="SomaRestReference"/> rather than once per character).
    /// </summary>
    public int Soma77ExpansionsPerformed { get; }

    /// <summary>Number of characters whose existing <see cref="CharacterRetargetProfile"/> / <see cref="Skeleton"/> rest cache was reused.</summary>
    public int RestCacheHits { get; }

    /// <summary>Whether <see cref="Parallel.For(int, int, ParallelOptions, Action{int})"/> was used for this batch.</summary>
    public bool UsedParallelism { get; }

    /// <summary>Wall-clock duration of the batch call in milliseconds.</summary>
    public double ElapsedMilliseconds { get; }

    /// <summary>Builds a <see cref="RuntimeClipPlayer"/> per character in deterministic input order.</summary>
    public IReadOnlyList<RuntimeClipPlayer> CreatePlayers()
    {
        var players = new RuntimeClipPlayer[Results.Count];
        for (var i = 0; i < Results.Count; i++)
        {
            players[i] = Results[i].CreatePlayer();
        }

        return players;
    }
}

/// <summary>
/// Retargets a single <see cref="SomaClip"/> or <see cref="Soma77Clip"/> onto N characters in one
/// call: decodes (and optionally SOMA-77-expands) the source clip once across all characters that
/// share a source reference, reuses every character's cached rest pose, and optionally runs
/// per-character transfer passes in parallel with strictly deterministic output ordering.
/// </summary>
public static class BatchRetargeter
{
    private sealed class DecodedSoma30Source
    {
        public DecodedSoma30Source(
            SomaClip effectiveClip,
            Skeleton sourceSkeleton,
            Pose[] poses,
            IReadOnlyList<Diagnostic>[] diagnosticsPerFrame)
        {
            EffectiveClip = effectiveClip;
            SourceSkeleton = sourceSkeleton;
            Poses = poses;
            DiagnosticsPerFrame = diagnosticsPerFrame;
        }

        public SomaClip EffectiveClip { get; }
        public Skeleton SourceSkeleton { get; }
        public Pose[] Poses { get; }
        public IReadOnlyList<Diagnostic>[] DiagnosticsPerFrame { get; }
    }

    private sealed class DecodedSoma77Source
    {
        public DecodedSoma77Source(
            Soma77Clip clip77,
            Skeleton sourceSkeleton,
            Pose[] poses,
            IReadOnlyList<Diagnostic>[] diagnosticsPerFrame)
        {
            Clip77 = clip77;
            SourceSkeleton = sourceSkeleton;
            Poses = poses;
            DiagnosticsPerFrame = diagnosticsPerFrame;
        }

        public Soma77Clip Clip77 { get; }
        public Skeleton SourceSkeleton { get; }
        public Pose[] Poses { get; }
        public IReadOnlyList<Diagnostic>[] DiagnosticsPerFrame { get; }
    }

    /// <summary>
    /// Retargets a 30-joint <see cref="SomaClip"/> onto every skeleton in <paramref name="targets"/>,
    /// decoding the source clip once and reusing each target <see cref="Skeleton"/>'s cached rest
    /// pose.
    /// </summary>
    public static BatchRetargetResult Transfer(
        SomaClip clip,
        IReadOnlyList<Skeleton> targets,
        BatchRetargetOptions? options = null)
    {
        Guard.NotNull(clip);
        Guard.NotNull(targets);

        var opts = options ?? BatchRetargetOptions.Default;
        opts.Validate();

        var sw = Stopwatch.StartNew();
        var count = targets.Count;
        if (count == 0)
        {
            sw.Stop();
            return new BatchRetargetResult(clip.Name, clip.FrameCount, Array.Empty<BatchCharacterResult>(), 0, 0, 0, false, sw.Elapsed.TotalMilliseconds);
        }

        for (var i = 0; i < count; i++)
        {
            if (targets[i] is null)
            {
                throw new ArgumentException($"Target skeleton at index {i} is null.", nameof(targets));
            }
        }

        var cfg = opts.SharedConfig ?? CharacterRetargetConfig.Default;
        var effectiveClip = CharacterRetargetProfile.ApplyRestReferenceOverride(clip, cfg);
        var sourceFramesDecoded = 0;
        var soma77Expansions = 0;
        DecodedSoma30Source? decoded30 = null;
        DecodedSoma77Source? decoded77 = null;

        if (cfg.UseSoma77Expansion)
        {
            var expanded = Soma77Adapter.ExpandClip(effectiveClip);
            soma77Expansions = 1;
            decoded77 = DecodeSoma77Once(expanded);
            sourceFramesDecoded = expanded.FrameCount;
        }
        else
        {
            decoded30 = DecodeSoma30Once(effectiveClip);
            sourceFramesDecoded = effectiveClip.FrameCount;
        }

        var results = new BatchCharacterResult[count];
        var useParallel = ShouldParallelize(count, opts);

        void ExecuteOne(int i)
        {
            var target = targets[i];
            var transfer = cfg.UseSoma77Expansion
                ? TransferClip.TransferDecoded77(
                    decoded77!.Clip77,
                    decoded77.SourceSkeleton,
                    decoded77.Poses,
                    decoded77.DiagnosticsPerFrame,
                    target,
                    cfg.ContactIk,
                    cfg.HandContactIk,
                    cfg.JointLimits,
                    cfg.MotionSmoothing,
                    cfg.ContactBlend,
                    cfg.BodyOrientation,
                    cfg.CollisionAwareness)
                : TransferClip.TransferDecoded30(
                    decoded30!.EffectiveClip,
                    decoded30.SourceSkeleton,
                    decoded30.Poses,
                    decoded30.DiagnosticsPerFrame,
                    target,
                    cfg.ContactIk,
                    cfg.HandContactIk,
                    cfg.JointLimits,
                    cfg.MotionSmoothing,
                    cfg.ContactBlend,
                    cfg.BodyOrientation,
                    cfg.CollisionAwareness);

            if (!cfg.ApplyRootMotion)
            {
                transfer = LockHorizontalRootMotion(target, transfer);
            }

            results[i] = new BatchCharacterResult(
                i,
                target.Definition.Name,
                transfer,
                profile: null,
                restCacheReused: true);
        }

        RunRange(count, useParallel, opts.MaxDegreeOfParallelism, ExecuteOne);
        sw.Stop();

        return new BatchRetargetResult(
            clip.Name,
            clip.FrameCount,
            results,
            sourceFramesDecoded,
            soma77Expansions,
            restCacheHits: count,
            usedParallelism: useParallel,
            elapsedMilliseconds: sw.Elapsed.TotalMilliseconds);
    }

    /// <summary>
    /// Retargets a 30-joint <see cref="SomaClip"/> onto every character in
    /// <paramref name="profiles"/>, reusing each character's cached rest pose and per-character
    /// <see cref="CharacterRetargetConfig"/> (unless overridden by
    /// <see cref="BatchRetargetOptions.SharedConfig"/>) while decoding each distinct source
    /// rest-reference / expansion combination only once.
    /// </summary>
    public static BatchRetargetResult Transfer(
        SomaClip clip,
        IReadOnlyList<CharacterRetargetProfile> profiles,
        BatchRetargetOptions? options = null)
    {
        Guard.NotNull(clip);
        Guard.NotNull(profiles);

        var opts = options ?? BatchRetargetOptions.Default;
        opts.Validate();

        var sw = Stopwatch.StartNew();
        var count = profiles.Count;
        if (count == 0)
        {
            sw.Stop();
            return new BatchRetargetResult(clip.Name, clip.FrameCount, Array.Empty<BatchCharacterResult>(), 0, 0, 0, false, sw.Elapsed.TotalMilliseconds);
        }

        var configs = new CharacterRetargetConfig[count];
        for (var i = 0; i < count; i++)
        {
            if (profiles[i] is null)
            {
                throw new ArgumentException($"Character profile at index {i} is null.", nameof(profiles));
            }

            configs[i] = opts.SharedConfig ?? profiles[i].Config;
        }

        // Pre-decode each distinct (SomaRestReference, UseSoma77Expansion) source once across the batch.
        var decoded30ByRef = new Dictionary<SomaRestReference, DecodedSoma30Source>();
        var decoded77ByRef = new Dictionary<SomaRestReference, DecodedSoma77Source>();
        var sourceFramesDecoded = 0;
        var soma77Expansions = 0;

        for (var i = 0; i < count; i++)
        {
            var cfg = configs[i];
            var effectiveRef = cfg.RestReferenceOverride ?? clip.RestReference;
            if (cfg.UseSoma77Expansion)
            {
                if (!decoded77ByRef.ContainsKey(effectiveRef))
                {
                    var effectiveClip = CharacterRetargetProfile.ApplyRestReferenceOverride(clip, cfg);
                    var expanded = Soma77Adapter.ExpandClip(effectiveClip);
                    var decoded = DecodeSoma77Once(expanded);
                    decoded77ByRef[effectiveRef] = decoded;
                    soma77Expansions++;
                    sourceFramesDecoded += expanded.FrameCount;
                }
            }
            else
            {
                if (!decoded30ByRef.ContainsKey(effectiveRef))
                {
                    var effectiveClip = CharacterRetargetProfile.ApplyRestReferenceOverride(clip, cfg);
                    var decoded = DecodeSoma30Once(effectiveClip);
                    decoded30ByRef[effectiveRef] = decoded;
                    sourceFramesDecoded += effectiveClip.FrameCount;
                }
            }
        }

        var results = new BatchCharacterResult[count];
        var useParallel = ShouldParallelize(count, opts);

        void ExecuteOne(int i)
        {
            var profile = profiles[i];
            var cfg = configs[i];
            var effectiveRef = cfg.RestReferenceOverride ?? clip.RestReference;

            var transfer = cfg.UseSoma77Expansion
                ? TransferClip.TransferDecoded77(
                    decoded77ByRef[effectiveRef].Clip77,
                    decoded77ByRef[effectiveRef].SourceSkeleton,
                    decoded77ByRef[effectiveRef].Poses,
                    decoded77ByRef[effectiveRef].DiagnosticsPerFrame,
                    profile.Skeleton,
                    cfg.ContactIk,
                    cfg.HandContactIk,
                    cfg.JointLimits,
                    cfg.MotionSmoothing,
                    cfg.ContactBlend,
                    cfg.BodyOrientation,
                    cfg.CollisionAwareness)
                : TransferClip.TransferDecoded30(
                    decoded30ByRef[effectiveRef].EffectiveClip,
                    decoded30ByRef[effectiveRef].SourceSkeleton,
                    decoded30ByRef[effectiveRef].Poses,
                    decoded30ByRef[effectiveRef].DiagnosticsPerFrame,
                    profile.Skeleton,
                    cfg.ContactIk,
                    cfg.HandContactIk,
                    cfg.JointLimits,
                    cfg.MotionSmoothing,
                    cfg.ContactBlend,
                    cfg.BodyOrientation,
                    cfg.CollisionAwareness);

            transfer = profile.ApplyRootMotionPolicy(transfer, cfg);
            results[i] = new BatchCharacterResult(
                i,
                profile.CharacterId,
                transfer,
                profile,
                restCacheReused: true);
        }

        RunRange(count, useParallel, opts.MaxDegreeOfParallelism, ExecuteOne);

        // Forward diagnostics sequentially in deterministic character order to preserve collector ordering and thread safety.
        for (var i = 0; i < count; i++)
        {
            var diag = profiles[i].Diagnostics;
            if (diag is not null)
            {
                diag.ReportClipDiagnostics(results[i].Transfer.Diagnostics);
            }
        }

        sw.Stop();
        return new BatchRetargetResult(
            clip.Name,
            clip.FrameCount,
            results,
            sourceFramesDecoded,
            soma77Expansions,
            restCacheHits: count,
            usedParallelism: useParallel,
            elapsedMilliseconds: sw.Elapsed.TotalMilliseconds);
    }

    /// <summary>
    /// Retargets a native 77-joint <see cref="Soma77Clip"/> onto every skeleton in
    /// <paramref name="targets"/>, decoding the 77-joint source clip once across all characters.
    /// </summary>
    public static BatchRetargetResult Transfer(
        Soma77Clip clip,
        IReadOnlyList<Skeleton> targets,
        BatchRetargetOptions? options = null)
    {
        Guard.NotNull(clip);
        Guard.NotNull(targets);

        var opts = options ?? BatchRetargetOptions.Default;
        opts.Validate();

        var sw = Stopwatch.StartNew();
        var count = targets.Count;
        if (count == 0)
        {
            sw.Stop();
            return new BatchRetargetResult(clip.Name, clip.FrameCount, Array.Empty<BatchCharacterResult>(), 0, 0, 0, false, sw.Elapsed.TotalMilliseconds);
        }

        for (var i = 0; i < count; i++)
        {
            if (targets[i] is null)
            {
                throw new ArgumentException($"Target skeleton at index {i} is null.", nameof(targets));
            }
        }

        var cfg = opts.SharedConfig ?? CharacterRetargetConfig.Default;
        var decoded = DecodeSoma77Once(clip);
        var results = new BatchCharacterResult[count];
        var useParallel = ShouldParallelize(count, opts);

        void ExecuteOne(int i)
        {
            var target = targets[i];
            var transfer = TransferClip.TransferDecoded77(
                decoded.Clip77,
                decoded.SourceSkeleton,
                decoded.Poses,
                decoded.DiagnosticsPerFrame,
                target,
                cfg.ContactIk,
                cfg.HandContactIk,
                cfg.JointLimits,
                cfg.MotionSmoothing,
                cfg.ContactBlend,
                cfg.BodyOrientation,
                cfg.CollisionAwareness);

            if (!cfg.ApplyRootMotion)
            {
                transfer = LockHorizontalRootMotion(target, transfer);
            }

            results[i] = new BatchCharacterResult(
                i,
                target.Definition.Name,
                transfer,
                profile: null,
                restCacheReused: true);
        }

        RunRange(count, useParallel, opts.MaxDegreeOfParallelism, ExecuteOne);
        sw.Stop();

        return new BatchRetargetResult(
            clip.Name,
            clip.FrameCount,
            results,
            sourceFramesDecoded: clip.FrameCount,
            soma77ExpansionsPerformed: 0,
            restCacheHits: count,
            usedParallelism: useParallel,
            elapsedMilliseconds: sw.Elapsed.TotalMilliseconds);
    }

    /// <summary>
    /// Retargets a native 77-joint <see cref="Soma77Clip"/> onto every character in
    /// <paramref name="profiles"/>, decoding the 77-joint source clip once and reusing every
    /// profile's cached rest pose and configuration.
    /// </summary>
    public static BatchRetargetResult Transfer(
        Soma77Clip clip,
        IReadOnlyList<CharacterRetargetProfile> profiles,
        BatchRetargetOptions? options = null)
    {
        Guard.NotNull(clip);
        Guard.NotNull(profiles);

        var opts = options ?? BatchRetargetOptions.Default;
        opts.Validate();

        var sw = Stopwatch.StartNew();
        var count = profiles.Count;
        if (count == 0)
        {
            sw.Stop();
            return new BatchRetargetResult(clip.Name, clip.FrameCount, Array.Empty<BatchCharacterResult>(), 0, 0, 0, false, sw.Elapsed.TotalMilliseconds);
        }

        var configs = new CharacterRetargetConfig[count];
        for (var i = 0; i < count; i++)
        {
            if (profiles[i] is null)
            {
                throw new ArgumentException($"Character profile at index {i} is null.", nameof(profiles));
            }

            configs[i] = opts.SharedConfig ?? profiles[i].Config;
        }

        var decoded = DecodeSoma77Once(clip);
        var results = new BatchCharacterResult[count];
        var useParallel = ShouldParallelize(count, opts);

        void ExecuteOne(int i)
        {
            var profile = profiles[i];
            var cfg = configs[i];
            var transfer = TransferClip.TransferDecoded77(
                decoded.Clip77,
                decoded.SourceSkeleton,
                decoded.Poses,
                decoded.DiagnosticsPerFrame,
                profile.Skeleton,
                cfg.ContactIk,
                cfg.HandContactIk,
                cfg.JointLimits,
                cfg.MotionSmoothing,
                cfg.ContactBlend,
                cfg.BodyOrientation,
                cfg.CollisionAwareness);

            transfer = profile.ApplyRootMotionPolicy(transfer, cfg);
            results[i] = new BatchCharacterResult(
                i,
                profile.CharacterId,
                transfer,
                profile,
                restCacheReused: true);
        }

        RunRange(count, useParallel, opts.MaxDegreeOfParallelism, ExecuteOne);

        for (var i = 0; i < count; i++)
        {
            var diag = profiles[i].Diagnostics;
            if (diag is not null)
            {
                diag.ReportClipDiagnostics(results[i].Transfer.Diagnostics);
            }
        }

        sw.Stop();
        return new BatchRetargetResult(
            clip.Name,
            clip.FrameCount,
            results,
            sourceFramesDecoded: clip.FrameCount,
            soma77ExpansionsPerformed: 0,
            restCacheHits: count,
            usedParallelism: useParallel,
            elapsedMilliseconds: sw.Elapsed.TotalMilliseconds);
    }

    /// <summary>
    /// Batch-transfers <paramref name="clip"/> onto all <paramref name="profiles"/> in one call
    /// (decoding the source clip once) and registers the resulting <see cref="RuntimeClipPlayer"/>
    /// under <paramref name="clipId"/> on each profile's clip registry.
    /// </summary>
    public static BatchRetargetResult RegisterClipOnProfiles(
        string clipId,
        SomaClip clip,
        IReadOnlyList<CharacterRetargetProfile> profiles,
        BatchRetargetOptions? options = null)
    {
        if (string.IsNullOrWhiteSpace(clipId))
        {
            throw new ArgumentException("Clip ID must be non-empty.", nameof(clipId));
        }

        var batch = Transfer(clip, profiles, options);
        for (var i = 0; i < batch.Results.Count; i++)
        {
            var entry = batch.Results[i];
            entry.Profile!.SetRegisteredPlayer(clipId, entry.CreatePlayer());
        }

        return batch;
    }

    private static DecodedSoma30Source DecodeSoma30Once(SomaClip clip)
    {
        var source = SomaAdapter.GetSkeleton(clip.RestReference);
        var poses = new Pose[clip.FrameCount];
        var diagsPerFrame = new IReadOnlyList<Diagnostic>[clip.FrameCount];
        for (var frame = 0; frame < clip.FrameCount; frame++)
        {
            poses[frame] = SomaAdapter.Decode(
                clip.Frames[frame],
                clip.RotationConvention,
                clip.RestReference,
                out var frameDiags);
            diagsPerFrame[frame] = frameDiags;
        }

        return new DecodedSoma30Source(clip, source, poses, diagsPerFrame);
    }

    private static DecodedSoma77Source DecodeSoma77Once(Soma77Clip clip)
    {
        var source = Soma77Adapter.Skeleton;
        var poses = new Pose[clip.FrameCount];
        var diagsPerFrame = new IReadOnlyList<Diagnostic>[clip.FrameCount];
        for (var frame = 0; frame < clip.FrameCount; frame++)
        {
            poses[frame] = Soma77Adapter.Decode(clip.Frames[frame], out var frameDiags);
            diagsPerFrame[frame] = frameDiags;
        }

        return new DecodedSoma77Source(clip, source, poses, diagsPerFrame);
    }

    private static bool ShouldParallelize(int count, BatchRetargetOptions opts)
        => opts.EnableParallelism && count > 1 && opts.MaxDegreeOfParallelism != 1;

    private static void RunRange(int count, bool useParallel, int maxDop, Action<int> body)
    {
        if (useParallel)
        {
            var parallelOptions = new ParallelOptions { MaxDegreeOfParallelism = maxDop };
            Parallel.For(0, count, parallelOptions, body);
        }
        else
        {
            for (var i = 0; i < count; i++)
            {
                body(i);
            }
        }
    }

    private static TransferClipResult LockHorizontalRootMotion(Skeleton target, TransferClipResult transfer)
    {
        var restRoot = target.RestPosition(target.RootIndex);
        var lockedPoses = new Pose[transfer.Poses.Count];
        for (var i = 0; i < transfer.Poses.Count; i++)
        {
            var p = transfer.Poses[i];
            var lockedRoot = new System.Numerics.Vector3(restRoot.X, p.RootTranslation.Y, restRoot.Z);
            var rotations = new System.Numerics.Quaternion[p.LocalRotations.Length];
            Array.Copy(p.LocalRotations, rotations, rotations.Length);
            var lockedPose = new Pose(rotations, lockedRoot);
            lockedPoses[i] = new Pose(rotations, lockedRoot, target.JointPositions(lockedPose));
        }

        return new TransferClipResult(
            transfer.Clip,
            lockedPoses,
            transfer.Target,
            transfer.Diagnostics,
            transfer.RootScale,
            transfer.ContactIkApplied,
            transfer.ExpandedClip,
            transfer.HandContactIkApplied,
            transfer.JointLimitsApplied,
            transfer.MotionSmoothingApplied,
            transfer.ContactBlendApplied,
            transfer.BodyOrientationApplied,
            transfer.CollisionAwarenessApplied);
    }
}
