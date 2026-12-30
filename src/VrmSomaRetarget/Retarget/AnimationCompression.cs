using System.Buffers.Binary;
using System.Numerics;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Validation;

namespace VrmSomaRetarget.Retarget;

/// <summary>
/// Configuration for opt-in animation compression (<see cref="AnimationCompressor"/>).
/// Controls smallest-three quaternion quantization, bounding-box root-translation quantization,
/// constant-track collapsing, and error-bounded keyframe reduction.
/// </summary>
/// <remarks>
/// Compression guarantees that every reconstructed joint rotation on every frame stays within
/// <see cref="MaxAngularErrorDegrees"/> (or its <see cref="PerJointMaxAngularErrorDegrees"/>
/// override when specified) and every reconstructed root translation stays within
/// <see cref="MaxRootPositionErrorMetres"/>. If the requested <see cref="QuaternionBits"/> or
/// <see cref="RootPositionBits"/> cannot satisfy the error bound, the compressor automatically
/// promotes the effective bit width (up to exact 32-bit floats when required) so the guarantee
/// always holds.
/// </remarks>
public sealed class CompressionOptions
{
    /// <summary>Balanced default preset: 12-bit smallest-three quaternions, 16-bit root, 0.1° / 1 mm error bounds.</summary>
    public static CompressionOptions Default { get; } = new();

    /// <summary>High-precision preset: 16-bit smallest-three quaternions, 16-bit root, 0.01° / 0.2 mm error bounds.</summary>
    public static CompressionOptions HighPrecision { get; } = new()
    {
        QuaternionBits = 16,
        RootPositionBits = 16,
        MaxAngularErrorDegrees = 0.01f,
        MaxRootPositionErrorMetres = 0.0002f,
    };

    /// <summary>Compact preset: 10-bit smallest-three quaternions (32 bits/keyframe), 14-bit root, 0.35° / 2 mm error bounds.</summary>
    public static CompressionOptions Compact { get; } = new()
    {
        QuaternionBits = 10,
        RootPositionBits = 14,
        MaxAngularErrorDegrees = 0.35f,
        MaxRootPositionErrorMetres = 0.002f,
    };

    /// <summary>
    /// Target bits per component for smallest-three quaternion quantization (range <c>[8, 16]</c>,
    /// default <c>12</c>, corresponding to <c>2 + 3 * QuaternionBits</c> bits per stored keyframe).
    /// Automatically promoted if required to satisfy <see cref="MaxAngularErrorDegrees"/>.
    /// </summary>
    public int QuaternionBits { get; init; } = 12;

    /// <summary>
    /// Target bits per axis for root-translation bounding-box quantization (range <c>[8, 24]</c>,
    /// default <c>16</c>). Automatically promoted if required to satisfy
    /// <see cref="MaxRootPositionErrorMetres"/>.
    /// </summary>
    public int RootPositionBits { get; init; } = 16;

    /// <summary>
    /// Maximum allowed rotation reconstruction error in degrees across every joint and every frame
    /// (<c>&gt;= 0</c>, default <c>0.1°</c>). Set to <c>0</c> for lossless exact-float storage.
    /// </summary>
    public float MaxAngularErrorDegrees { get; init; } = 0.1f;

    /// <summary>
    /// Maximum allowed Euclidean root-translation reconstruction error in metres across every frame
    /// (<c>&gt;= 0</c>, default <c>0.001 m</c> = 1 mm). Set to <c>0</c> for lossless exact-float root storage.
    /// </summary>
    public float MaxRootPositionErrorMetres { get; init; } = 0.001f;

    /// <summary>
    /// When <c>true</c> (default), drops intermediate keyframes per joint track and on the root track
    /// using iterative Douglas–Peucker simplification whenever slerp/lerp reconstruction between
    /// quantized endpoints remains within the error bounds.
    /// </summary>
    public bool EnableKeyframeReduction { get; init; } = true;

    /// <summary>
    /// When <c>true</c> (default), collapses any track whose frames all remain within the error bound
    /// of a single quantized sample to one keyframe.
    /// </summary>
    public bool CollapseConstantTracks { get; init; } = true;

    /// <summary>
    /// Optional per-joint angular error bound overrides in degrees (<c>&gt;= 0</c>). Joints absent
    /// from this dictionary use <see cref="MaxAngularErrorDegrees"/>.
    /// </summary>
    public IReadOnlyDictionary<HumanoidJoint, float>? PerJointMaxAngularErrorDegrees { get; init; }

    internal void Validate()
    {
        if (QuaternionBits < 8 || QuaternionBits > 16)
        {
            throw new ArgumentOutOfRangeException(
                nameof(QuaternionBits),
                QuaternionBits,
                "QuaternionBits must be in [8, 16].");
        }

        if (RootPositionBits < 8 || RootPositionBits > 24)
        {
            throw new ArgumentOutOfRangeException(
                nameof(RootPositionBits),
                RootPositionBits,
                "RootPositionBits must be in [8, 24].");
        }

        if (!float.IsFinite(MaxAngularErrorDegrees) || MaxAngularErrorDegrees < 0f)
        {
            throw new ArgumentOutOfRangeException(
                nameof(MaxAngularErrorDegrees),
                MaxAngularErrorDegrees,
                "MaxAngularErrorDegrees must be finite and non-negative.");
        }

        if (!float.IsFinite(MaxRootPositionErrorMetres) || MaxRootPositionErrorMetres < 0f)
        {
            throw new ArgumentOutOfRangeException(
                nameof(MaxRootPositionErrorMetres),
                MaxRootPositionErrorMetres,
                "MaxRootPositionErrorMetres must be finite and non-negative.");
        }

        if (PerJointMaxAngularErrorDegrees is not null)
        {
            foreach (var kv in PerJointMaxAngularErrorDegrees)
            {
                if (!float.IsFinite(kv.Value) || kv.Value < 0f)
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(PerJointMaxAngularErrorDegrees),
                        kv.Value,
                        $"Per-joint angular bound for {kv.Key} must be finite and non-negative.");
                }
            }
        }
    }

    internal float ResolveJointAngularBound(HumanoidJoint joint)
    {
        if (PerJointMaxAngularErrorDegrees is not null
            && PerJointMaxAngularErrorDegrees.TryGetValue(joint, out var bound))
        {
            return bound;
        }

        return MaxAngularErrorDegrees;
    }
}

/// <summary>
/// Measured size and reconstruction-error statistics produced by <see cref="AnimationCompressor"/>.
/// </summary>
public sealed class CompressionStatistics
{
    internal CompressionStatistics(
        int frameCount,
        int jointCount,
        int effectiveQuaternionBits,
        int effectiveRootPositionBits,
        int uncompressedBytes,
        int compressedBytes,
        int rotationPayloadBytes,
        int totalRotationKeyframes,
        int rootKeyframes,
        int constantJointTracks,
        double maxAngularErrorDegrees,
        double meanAngularErrorDegrees,
        double maxRootPositionErrorMetres,
        HumanoidJoint? worstErrorJoint,
        int worstErrorFrame)
    {
        FrameCount = frameCount;
        JointCount = jointCount;
        EffectiveQuaternionBits = effectiveQuaternionBits;
        EffectiveRootPositionBits = effectiveRootPositionBits;
        UncompressedBytes = uncompressedBytes;
        CompressedBytes = compressedBytes;
        TotalRotationKeyframes = totalRotationKeyframes;
        TotalUncompressedRotationSamples = frameCount * jointCount;
        RootKeyframes = rootKeyframes;
        ConstantJointTracks = constantJointTracks;
        MaxAngularErrorDegrees = maxAngularErrorDegrees;
        MeanAngularErrorDegrees = meanAngularErrorDegrees;
        MaxRootPositionErrorMetres = maxRootPositionErrorMetres;
        WorstErrorJoint = worstErrorJoint;
        WorstErrorFrame = worstErrorFrame;

        CompressionRatio = compressedBytes > 0 ? uncompressedBytes / (double)compressedBytes : 1.0;
        var totalSamples = (double)frameCount * jointCount;
        UncompressedBitsPerJointFrame = totalSamples > 0.0 ? (uncompressedBytes * 8.0) / totalSamples : 0.0;
        CompressedBitsPerJointFrame = totalSamples > 0.0 ? (compressedBytes * 8.0) / totalSamples : 0.0;
        CompressedRotationBitsPerJointFrame = totalSamples > 0.0 ? (rotationPayloadBytes * 8.0) / totalSamples : 0.0;
    }

    /// <summary>Number of frames in the clip.</summary>
    public int FrameCount { get; }

    /// <summary>Number of joints in the target skeleton.</summary>
    public int JointCount { get; }

    /// <summary>
    /// Actual bits per smallest-three quaternion component used (<c>8..16</c>), or <c>32</c> when
    /// exact IEEE-754 float32 storage was selected to meet a very tight angular bound.
    /// </summary>
    public int EffectiveQuaternionBits { get; }

    /// <summary>
    /// Actual bits per axis used for root translation (<c>0</c> when static, <c>8..24</c> when
    /// bounding-box quantized, or <c>32</c> for exact float32 storage).
    /// </summary>
    public int EffectiveRootPositionBits { get; }

    /// <summary>Raw uncompressed pose payload size in bytes: <c>FrameCount * (JointCount * 16 + 12)</c>.</summary>
    public int UncompressedBytes { get; }

    /// <summary>Exact self-contained compressed payload size in bytes (matches <see cref="CompressedClip.ToBytes"/> length).</summary>
    public int CompressedBytes { get; }

    /// <summary>Size reduction ratio (<c>UncompressedBytes / CompressedBytes</c>).</summary>
    public double CompressionRatio { get; }

    /// <summary>Uncompressed payload bits divided by <c>FrameCount * JointCount</c>.</summary>
    public double UncompressedBitsPerJointFrame { get; }

    /// <summary>Total compressed payload bits (header + tables + root + rotations) divided by <c>FrameCount * JointCount</c>.</summary>
    public double CompressedBitsPerJointFrame { get; }

    /// <summary>Rotation-only compressed payload bits (rotation bitstream + keyframe index tables) divided by <c>FrameCount * JointCount</c>.</summary>
    public double CompressedRotationBitsPerJointFrame { get; }

    /// <summary>Total rotation keyframes stored across all joint tracks.</summary>
    public int TotalRotationKeyframes { get; }

    /// <summary>Total uncompressed rotation samples (<c>FrameCount * JointCount</c>).</summary>
    public int TotalUncompressedRotationSamples { get; }

    /// <summary>Number of keyframes stored for the root-translation track.</summary>
    public int RootKeyframes { get; }

    /// <summary>Number of joint tracks collapsed to a single constant keyframe.</summary>
    public int ConstantJointTracks { get; }

    /// <summary>Exact measured maximum angular reconstruction error across all frames and joints, in degrees.</summary>
    public double MaxAngularErrorDegrees { get; }

    /// <summary>Mean angular reconstruction error across all frames and joints, in degrees.</summary>
    public double MeanAngularErrorDegrees { get; }

    /// <summary>Exact measured maximum Euclidean root-translation error across all frames, in metres.</summary>
    public double MaxRootPositionErrorMetres { get; }

    /// <summary>Joint semantic that incurred <see cref="MaxAngularErrorDegrees"/>, or <c>null</c> when empty.</summary>
    public HumanoidJoint? WorstErrorJoint { get; }

    /// <summary>Zero-based frame index that incurred <see cref="MaxAngularErrorDegrees"/>.</summary>
    public int WorstErrorFrame { get; }
}

/// <summary>
/// Compact, error-bounded representation of a retargeted animation clip storing bit-packed
/// smallest-three quantized joint rotations, bounding-box quantized root translations, and
/// per-track reduced keyframes. Supports full decompression, direct zero-allocation runtime
/// sampling into a <see cref="RuntimePoseBuffer"/>, and deterministic binary serialization.
/// </summary>
public sealed class CompressedClip
{
    private const uint BinaryMagic = 0x434D5356; // "VSMC" little-endian
    private const byte BinaryVersion = 1;
    private const byte Flag32BitFrameIndices = 1 << 0;

    private readonly int[] _trackSampleOffsets;
    private readonly int[] _trackKeyFrameOffsets;
    private readonly ushort[]? _rotationKeyFrames16;
    private readonly int[]? _rotationKeyFrames32;
    private readonly byte[] _rotationBitStream;
    private readonly int _effectiveQuaternionBits;

    private readonly Vector3 _rootMin;
    private readonly Vector3 _rootMax;
    private readonly ushort[]? _rootKeyFrames16;
    private readonly int[]? _rootKeyFrames32;
    private readonly byte[] _rootBitStream;
    private readonly int _rootKeyframeCount;
    private readonly int _effectiveRootPositionBits;
    private readonly byte[]? _plantedFootMaskPerFrame;

    internal CompressedClip(
        Skeleton target,
        string? name,
        float fps,
        int frameCount,
        float rootScale,
        CompressionOptions options,
        CompressionStatistics statistics,
        IReadOnlyList<ClipDiagnostic> diagnostics,
        int[] trackSampleOffsets,
        int[] trackKeyFrameOffsets,
        ushort[]? rotationKeyFrames16,
        int[]? rotationKeyFrames32,
        byte[] rotationBitStream,
        int effectiveQuaternionBits,
        Vector3 rootMin,
        Vector3 rootMax,
        ushort[]? rootKeyFrames16,
        int[]? rootKeyFrames32,
        byte[] rootBitStream,
        int rootKeyframeCount,
        int effectiveRootPositionBits,
        byte[]? plantedFootMaskPerFrame,
        bool contactIkApplied,
        bool handContactIkApplied,
        bool jointLimitsApplied,
        bool motionSmoothingApplied,
        bool contactBlendApplied,
        bool bodyOrientationApplied,
        bool collisionAwarenessApplied,
        bool soma77Applied)
    {
        Target = target;
        Name = name;
        Fps = fps;
        FrameCount = frameCount;
        DurationSeconds = frameCount <= 1 ? 0f : (frameCount - 1) / fps;
        RootScale = rootScale;
        Options = options;
        Statistics = statistics;
        Diagnostics = diagnostics;
        _trackSampleOffsets = trackSampleOffsets;
        _trackKeyFrameOffsets = trackKeyFrameOffsets;
        _rotationKeyFrames16 = rotationKeyFrames16;
        _rotationKeyFrames32 = rotationKeyFrames32;
        _rotationBitStream = rotationBitStream;
        _effectiveQuaternionBits = effectiveQuaternionBits;
        _rootMin = rootMin;
        _rootMax = rootMax;
        _rootKeyFrames16 = rootKeyFrames16;
        _rootKeyFrames32 = rootKeyFrames32;
        _rootBitStream = rootBitStream;
        _rootKeyframeCount = rootKeyframeCount;
        _effectiveRootPositionBits = effectiveRootPositionBits;
        _plantedFootMaskPerFrame = plantedFootMaskPerFrame;
        ContactIkApplied = contactIkApplied;
        HandContactIkApplied = handContactIkApplied;
        JointLimitsApplied = jointLimitsApplied;
        MotionSmoothingApplied = motionSmoothingApplied;
        ContactBlendApplied = contactBlendApplied;
        BodyOrientationApplied = bodyOrientationApplied;
        CollisionAwarenessApplied = collisionAwarenessApplied;
        Soma77Applied = soma77Applied;
    }

    /// <summary>The target skeleton whose joint hierarchy this compressed clip encodes.</summary>
    public Skeleton Target { get; }

    /// <summary>Optional clip name.</summary>
    public string? Name { get; }

    /// <summary>Frame rate of the clip in frames per second.</summary>
    public float Fps { get; }

    /// <summary>Total frame count of the uncompressed clip.</summary>
    public int FrameCount { get; }

    /// <summary>Clip duration in seconds (<c>(FrameCount - 1) / Fps</c>, or 0 for a single-frame clip).</summary>
    public float DurationSeconds { get; }

    /// <summary>Target-to-source hip height ratio carried from the source transfer.</summary>
    public float RootScale { get; }

    /// <summary>Options used to compress this clip.</summary>
    public CompressionOptions Options { get; }

    /// <summary>Measured size reduction and reconstruction error statistics.</summary>
    public CompressionStatistics Statistics { get; }

    /// <summary>Clip-level diagnostics carried from the source transfer.</summary>
    public IReadOnlyList<ClipDiagnostic> Diagnostics { get; }

    /// <summary>Whether foot-contact IK or floor clamp had been applied to the compressed clip.</summary>
    public bool ContactIkApplied { get; }

    /// <summary>Whether hand-contact IK had been applied to the compressed clip.</summary>
    public bool HandContactIkApplied { get; }

    /// <summary>Whether anatomical joint limits had been applied to the compressed clip.</summary>
    public bool JointLimitsApplied { get; }

    /// <summary>Whether temporal motion smoothing had been applied to the compressed clip.</summary>
    public bool MotionSmoothingApplied { get; }

    /// <summary>Whether contact-aware constraint blending had been applied to the compressed clip.</summary>
    public bool ContactBlendApplied { get; }

    /// <summary>Whether upper-body / pelvis orientation coordination had been applied to the compressed clip.</summary>
    public bool BodyOrientationApplied { get; }

    /// <summary>Whether body–environment collision awareness had been applied to the compressed clip.</summary>
    public bool CollisionAwarenessApplied { get; }

    /// <summary>Whether the SOMA-77 finger path had been used for the compressed clip.</summary>
    public bool Soma77Applied { get; }

    internal byte[]? PlantedFootMaskPerFrame => _plantedFootMaskPerFrame;

    /// <summary>Returns the number of kept keyframes stored for joint <paramref name="jointIndex"/>.</summary>
    public int GetJointKeyframeCount(int jointIndex)
    {
        if (jointIndex < 0 || jointIndex >= Target.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(jointIndex));
        }

        return _trackSampleOffsets[jointIndex + 1] - _trackSampleOffsets[jointIndex];
    }

    /// <summary>Decompresses a single frame <paramref name="frameIndex"/> into a canonical <see cref="Pose"/> with forward-kinematics positions.</summary>
    public Pose DecompressFrame(int frameIndex)
    {
        if (frameIndex < 0 || frameIndex >= FrameCount)
        {
            throw new ArgumentOutOfRangeException(nameof(frameIndex));
        }

        var jointCount = Target.Count;
        var locals = new Quaternion[jointCount];
        for (var j = 0; j < jointCount; j++)
        {
            locals[j] = EvaluateJointAtFrame(j, frameIndex);
        }

        var root = EvaluateRootAtFrame(frameIndex);
        var worldRots = new Quaternion[jointCount];
        var worldPos = new Vector3[jointCount];
        Target.ForwardKinematicsInto(locals, root, worldRots, worldPos);
        return new Pose(locals, root, worldPos);
    }

    /// <summary>Decompresses every frame of this clip into sign-continuous canonical <see cref="Pose"/> instances.</summary>
    public IReadOnlyList<Pose> Decompress()
    {
        var jointCount = Target.Count;
        var poses = new Pose[FrameCount];
        var worldRots = new Quaternion[jointCount];
        Quaternion[]? prev = null;

        for (var f = 0; f < FrameCount; f++)
        {
            var locals = new Quaternion[jointCount];
            for (var j = 0; j < jointCount; j++)
            {
                var q = EvaluateJointAtFrame(j, f);
                if (prev is not null && Quaternion.Dot(prev[j], q) < 0f)
                {
                    q = -q;
                }

                locals[j] = q;
            }

            var root = EvaluateRootAtFrame(f);
            var worldPos = new Vector3[jointCount];
            Target.ForwardKinematicsInto(locals, root, worldRots, worldPos);
            poses[f] = new Pose(locals, root, worldPos);
            prev = locals;
        }

        return poses;
    }
    /// <summary>
    /// Samples this compressed clip directly at <paramref name="timeSeconds"/> into
    /// <paramref name="destination"/> without decompressing the full clip and with zero heap
    /// allocations.
    /// </summary>
    public void Sample(
        float timeSeconds,
        RuntimePoseBuffer destination,
        bool loop = false,
        float playbackSpeed = 1f)
    {
        Guard.NotNull(destination);
        if (!float.IsFinite(timeSeconds))
        {
            throw new ArgumentException("Sample time must be finite.", nameof(timeSeconds));
        }

        if (!float.IsFinite(playbackSpeed))
        {
            throw new ArgumentException("Playback speed must be finite.", nameof(playbackSpeed));
        }

        if (!ReferenceEquals(destination.Skeleton, Target) && destination.JointCount != Target.Count)
        {
            throw new ArgumentException(
                $"Destination buffer has {destination.JointCount} joints, expected {Target.Count} for target '{Target.Definition.Name}'.",
                nameof(destination));
        }

        var resolvedTime = ResolveSampleTime(timeSeconds, loop, playbackSpeed);
        var exactFrame = FrameCount <= 1 || DurationSeconds <= 0f ? 0f : resolvedTime * Fps;
        SampleAtExactFrame(exactFrame, destination, resolvedTime);
    }

    /// <summary>Creates a <see cref="RuntimeClipPlayer"/> backed directly by this compressed clip (no full-clip decompression).</summary>
    public RuntimeClipPlayer CreatePlayer()
        => RuntimeClipPlayer.FromCompressedClip(this);

    /// <summary>
    /// Serializes this compressed clip into a deterministic, self-contained little-endian binary
    /// payload (<c>VSMC</c> v1). The returned byte length matches <see cref="CompressionStatistics.CompressedBytes"/>.
    /// </summary>
    public byte[] ToBytes()
    {
        var jointCount = Target.Count;
        var use32Bit = FrameCount > ushort.MaxValue;
        var totalBytes = ComputeBinaryByteCount(
            jointCount,
            use32Bit,
            _trackSampleOffsets,
            _rootKeyframeCount,
            _rootBitStream.Length,
            _rotationBitStream.Length);

        var bytes = new byte[totalBytes];
        var span = bytes.AsSpan();
        var cursor = 0;

        BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(cursor, 4), BinaryMagic);
        cursor += 4;
        span[cursor++] = BinaryVersion;
        span[cursor++] = use32Bit ? Flag32BitFrameIndices : (byte)0;
        span[cursor++] = (byte)_effectiveQuaternionBits;
        span[cursor++] = (byte)_effectiveRootPositionBits;

        BinaryPrimitives.WriteInt32LittleEndian(span.Slice(cursor, 4), FrameCount);
        cursor += 4;
        BinaryPrimitives.WriteInt32LittleEndian(span.Slice(cursor, 4), jointCount);
        cursor += 4;
        WriteSingle(span, ref cursor, Fps);
        WriteSingle(span, ref cursor, RootScale);

        WriteSingle(span, ref cursor, _rootMin.X);
        WriteSingle(span, ref cursor, _rootMin.Y);
        WriteSingle(span, ref cursor, _rootMin.Z);
        WriteSingle(span, ref cursor, _rootMax.X);
        WriteSingle(span, ref cursor, _rootMax.Y);
        WriteSingle(span, ref cursor, _rootMax.Z);

        BinaryPrimitives.WriteInt32LittleEndian(span.Slice(cursor, 4), _rootKeyframeCount);
        cursor += 4;
        if (_rootKeyframeCount > 1)
        {
            for (var i = 0; i < _rootKeyframeCount; i++)
            {
                var frame = use32Bit ? _rootKeyFrames32![i] : _rootKeyFrames16![i];
                WriteFrameIndex(span, ref cursor, frame, use32Bit);
            }
        }

        BinaryPrimitives.WriteInt32LittleEndian(span.Slice(cursor, 4), _rootBitStream.Length);
        cursor += 4;
        _rootBitStream.CopyTo(span.Slice(cursor, _rootBitStream.Length));
        cursor += _rootBitStream.Length;

        for (var j = 0; j < jointCount; j++)
        {
            var count = _trackSampleOffsets[j + 1] - _trackSampleOffsets[j];
            WriteFrameIndex(span, ref cursor, count, use32Bit);
        }

        for (var j = 0; j < jointCount; j++)
        {
            var count = _trackSampleOffsets[j + 1] - _trackSampleOffsets[j];
            if (count <= 1)
            {
                continue;
            }

            var kfStart = _trackKeyFrameOffsets[j];
            for (var i = 0; i < count; i++)
            {
                var frame = use32Bit ? _rotationKeyFrames32![kfStart + i] : _rotationKeyFrames16![kfStart + i];
                WriteFrameIndex(span, ref cursor, frame, use32Bit);
            }
        }

        BinaryPrimitives.WriteInt32LittleEndian(span.Slice(cursor, 4), _rotationBitStream.Length);
        cursor += 4;
        _rotationBitStream.CopyTo(span.Slice(cursor, _rotationBitStream.Length));
        cursor += _rotationBitStream.Length;

        return bytes;
    }

    /// <summary>
    /// Restores a <see cref="CompressedClip"/> from a binary payload previously produced by
    /// <see cref="ToBytes"/> for the matching <paramref name="target"/> skeleton.
    /// </summary>
    public static CompressedClip FromBytes(ReadOnlySpan<byte> data, Skeleton target)
    {
        Guard.NotNull(target);
        const int minHeaderBytes = 4 + 4 + 16 + 24 + 4 + 4;
        if (data.Length < minHeaderBytes)
        {
            throw new InvalidDataException("Compressed clip binary payload is truncated.");
        }

        var cursor = 0;
        var magic = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(cursor, 4));
        cursor += 4;
        if (magic != BinaryMagic)
        {
            throw new InvalidDataException("Invalid compressed clip header magic (expected 'VSMC').");
        }

        var version = data[cursor++];
        if (version != BinaryVersion)
        {
            throw new InvalidDataException($"Unsupported compressed clip format version {version}.");
        }

        var flags = data[cursor++];
        var use32Bit = (flags & Flag32BitFrameIndices) != 0;
        int effectiveQuatBits = data[cursor++];
        int effectiveRootBits = data[cursor++];

        if (!((effectiveQuatBits >= 8 && effectiveQuatBits <= 16) || effectiveQuatBits == 32))
        {
            throw new InvalidDataException($"Invalid quaternion bit width {effectiveQuatBits}.");
        }

        if (!(effectiveRootBits == 0 || (effectiveRootBits >= 8 && effectiveRootBits <= 24) || effectiveRootBits == 32))
        {
            throw new InvalidDataException($"Invalid root position bit width {effectiveRootBits}.");
        }

        var frameCount = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(cursor, 4));
        cursor += 4;
        var jointCount = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(cursor, 4));
        cursor += 4;
        var fps = ReadSingle(data, ref cursor);
        var rootScale = ReadSingle(data, ref cursor);

        if (frameCount < 1)
        {
            throw new InvalidDataException($"Invalid frame count {frameCount}.");
        }

        if (jointCount != target.Count)
        {
            throw new InvalidDataException(
                $"Compressed clip joint count ({jointCount}) does not match target skeleton '{target.Definition.Name}' ({target.Count}).");
        }

        if (!float.IsFinite(fps) || fps <= 0f || !float.IsFinite(rootScale))
        {
            throw new InvalidDataException("Compressed clip contains non-finite or non-positive FPS/root scale.");
        }

        var rootMin = new Vector3(
            ReadSingle(data, ref cursor),
            ReadSingle(data, ref cursor),
            ReadSingle(data, ref cursor));
        var rootMax = new Vector3(
            ReadSingle(data, ref cursor),
            ReadSingle(data, ref cursor),
            ReadSingle(data, ref cursor));

        if (!IsFiniteVector(rootMin) || !IsFiniteVector(rootMax))
        {
            throw new InvalidDataException("Compressed clip contains non-finite root bounds.");
        }

        var rootKfCount = ReadInt32Checked(data, ref cursor);
        if (rootKfCount < 1 || rootKfCount > frameCount)
        {
            throw new InvalidDataException($"Invalid root keyframe count {rootKfCount}.");
        }

        ushort[]? rootKf16 = null;
        int[]? rootKf32 = null;
        if (rootKfCount > 1)
        {
            if (use32Bit)
            {
                rootKf32 = new int[rootKfCount];
            }
            else
            {
                rootKf16 = new ushort[rootKfCount];
            }

            var prevFrame = -1;
            for (var i = 0; i < rootKfCount; i++)
            {
                var frame = ReadFrameIndexChecked(data, ref cursor, use32Bit);
                if (frame <= prevFrame || frame >= frameCount)
                {
                    throw new InvalidDataException("Root keyframe indices must be strictly increasing within frame bounds.");
                }

                prevFrame = frame;
                if (use32Bit)
                {
                    rootKf32![i] = frame;
                }
                else
                {
                    rootKf16![i] = (ushort)frame;
                }
            }

            if ((use32Bit ? rootKf32![0] : rootKf16![0]) != 0
                || (use32Bit ? rootKf32![rootKfCount - 1] : rootKf16![rootKfCount - 1]) != frameCount - 1)
            {
                throw new InvalidDataException("Multi-keyframe root track must begin at frame 0 and end at FrameCount - 1.");
            }
        }

        var rootPayloadLen = ReadInt32Checked(data, ref cursor);
        var expectedRootLen = ComputeRootBitStreamByteLength(rootKfCount, effectiveRootBits);
        if (rootPayloadLen != expectedRootLen || cursor + rootPayloadLen > data.Length)
        {
            throw new InvalidDataException("Compressed clip root payload length is invalid or truncated.");
        }

        var rootPayload = data.Slice(cursor, rootPayloadLen).ToArray();
        cursor += rootPayloadLen;

        var trackSampleOffsets = new int[jointCount + 1];
        var trackKeyFrameOffsets = new int[jointCount + 1];
        var constantTracks = 0;
        for (var j = 0; j < jointCount; j++)
        {
            var count = ReadFrameIndexChecked(data, ref cursor, use32Bit);
            if (count < 1 || count > frameCount)
            {
                throw new InvalidDataException($"Invalid keyframe count {count} for joint {j}.");
            }

            if (count == 1)
            {
                constantTracks++;
            }

            trackSampleOffsets[j + 1] = trackSampleOffsets[j] + count;
            trackKeyFrameOffsets[j + 1] = trackKeyFrameOffsets[j] + (count > 1 ? count : 0);
        }

        var totalKeyFrameEntries = trackKeyFrameOffsets[jointCount];
        ushort[]? rotKf16 = null;
        int[]? rotKf32 = null;
        if (totalKeyFrameEntries > 0)
        {
            if (use32Bit)
            {
                rotKf32 = new int[totalKeyFrameEntries];
            }
            else
            {
                rotKf16 = new ushort[totalKeyFrameEntries];
            }

            for (var j = 0; j < jointCount; j++)
            {
                var count = trackSampleOffsets[j + 1] - trackSampleOffsets[j];
                if (count <= 1)
                {
                    continue;
                }

                var kfStart = trackKeyFrameOffsets[j];
                var prevFrame = -1;
                for (var i = 0; i < count; i++)
                {
                    var frame = ReadFrameIndexChecked(data, ref cursor, use32Bit);
                    if (frame <= prevFrame || frame >= frameCount)
                    {
                        throw new InvalidDataException($"Joint {j} keyframe indices must be strictly increasing within frame bounds.");
                    }

                    prevFrame = frame;
                    if (use32Bit)
                    {
                        rotKf32![kfStart + i] = frame;
                    }
                    else
                    {
                        rotKf16![kfStart + i] = (ushort)frame;
                    }
                }

                var first = use32Bit ? rotKf32![kfStart] : rotKf16![kfStart];
                var last = use32Bit ? rotKf32![kfStart + count - 1] : rotKf16![kfStart + count - 1];
                if (first != 0 || last != frameCount - 1)
                {
                    throw new InvalidDataException($"Multi-keyframe joint {j} track must begin at frame 0 and end at FrameCount - 1.");
                }
            }
        }

        var rotPayloadLen = ReadInt32Checked(data, ref cursor);
        var totalRotSamples = trackSampleOffsets[jointCount];
        var expectedRotLen = ComputeRotationBitStreamByteLength(totalRotSamples, effectiveQuatBits);
        if (rotPayloadLen != expectedRotLen || cursor + rotPayloadLen != data.Length)
        {
            throw new InvalidDataException("Compressed clip rotation payload length is invalid or has trailing bytes.");
        }

        var rotPayload = data.Slice(cursor, rotPayloadLen).ToArray();
        var indexByteSize = use32Bit ? 4 : 2;
        var rotTableBytes = (jointCount + totalKeyFrameEntries) * indexByteSize + rotPayload.Length;
        var uncompressedBytes = frameCount * (jointCount * 16 + 12);

        var stats = new CompressionStatistics(
            frameCount: frameCount,
            jointCount: jointCount,
            effectiveQuaternionBits: effectiveQuatBits,
            effectiveRootPositionBits: effectiveRootBits,
            uncompressedBytes: uncompressedBytes,
            compressedBytes: data.Length,
            rotationPayloadBytes: rotTableBytes,
            totalRotationKeyframes: totalRotSamples,
            rootKeyframes: rootKfCount,
            constantJointTracks: constantTracks,
            maxAngularErrorDegrees: 0.0,
            meanAngularErrorDegrees: 0.0,
            maxRootPositionErrorMetres: 0.0,
            worstErrorJoint: null,
            worstErrorFrame: 0);

        var options = new CompressionOptions
        {
            QuaternionBits = Math.Clamp(effectiveQuatBits, 8, 16),
            RootPositionBits = effectiveRootBits == 0 ? 16 : Math.Clamp(effectiveRootBits, 8, 24),
        };

        return new CompressedClip(
            target: target,
            name: null,
            fps: fps,
            frameCount: frameCount,
            rootScale: rootScale,
            options: options,
            statistics: stats,
            diagnostics: Array.Empty<ClipDiagnostic>(),
            trackSampleOffsets: trackSampleOffsets,
            trackKeyFrameOffsets: trackKeyFrameOffsets,
            rotationKeyFrames16: rotKf16,
            rotationKeyFrames32: rotKf32,
            rotationBitStream: rotPayload,
            effectiveQuaternionBits: effectiveQuatBits,
            rootMin: rootMin,
            rootMax: rootMax,
            rootKeyFrames16: rootKf16,
            rootKeyFrames32: rootKf32,
            rootBitStream: rootPayload,
            rootKeyframeCount: rootKfCount,
            effectiveRootPositionBits: effectiveRootBits,
            plantedFootMaskPerFrame: null,
            contactIkApplied: false,
            handContactIkApplied: false,
            jointLimitsApplied: false,
            motionSmoothingApplied: false,
            contactBlendApplied: false,
            bodyOrientationApplied: false,
            collisionAwarenessApplied: false,
            soma77Applied: false);
    }

    internal float ResolveSampleTime(float timeSeconds, bool loop, float playbackSpeed)
    {
        if (FrameCount <= 1 || DurationSeconds <= 0f)
        {
            return 0f;
        }

        var scaled = timeSeconds * playbackSpeed;
        if (loop)
        {
            var wrapped = scaled % DurationSeconds;
            if (wrapped < 0f)
            {
                wrapped += DurationSeconds;
            }

            return wrapped;
        }

        return Math.Clamp(scaled, 0f, DurationSeconds);
    }

    internal void SampleAtExactFrame(float exactFrame, RuntimePoseBuffer destination, float sampleTime)
    {
        var clampedFrame = FrameCount <= 1 ? 0f : Math.Clamp(exactFrame, 0f, FrameCount - 1);
        var locals = destination.LocalRotationsBuffer;
        var jointCount = Target.Count;
        for (var j = 0; j < jointCount; j++)
        {
            locals[j] = EvaluateJointAtFrame(j, clampedFrame);
        }

        var root = EvaluateRootAtFrame(clampedFrame);
        destination.CommitLocalRotations(root, sampleTime);
    }

    internal Quaternion EvaluateJointAtFrame(int jointIndex, float exactFrame)
    {
        var sampleStart = _trackSampleOffsets[jointIndex];
        var count = _trackSampleOffsets[jointIndex + 1] - sampleStart;
        if (count <= 1)
        {
            return DecodeQuaternion(sampleStart);
        }

        var kfStart = _trackKeyFrameOffsets[jointIndex];
        FindBracketingKeyframes(
            _rotationKeyFrames16,
            _rotationKeyFrames32,
            kfStart,
            count,
            exactFrame,
            out var local0,
            out var local1,
            out var alpha);

        var q0 = DecodeQuaternion(sampleStart + local0);
        if (local0 == local1 || alpha <= 0f)
        {
            return q0;
        }

        var q1 = DecodeQuaternion(sampleStart + local1);
        if (alpha >= 1f)
        {
            return q1;
        }

        return QuaternionMath.Slerp(q0, q1, alpha);
    }

    internal Vector3 EvaluateRootAtFrame(float exactFrame)
    {
        if (_rootKeyframeCount <= 1)
        {
            return DecodeRoot(0);
        }

        FindBracketingKeyframes(
            _rootKeyFrames16,
            _rootKeyFrames32,
            0,
            _rootKeyframeCount,
            exactFrame,
            out var idx0,
            out var idx1,
            out var alpha);

        var r0 = DecodeRoot(idx0);
        if (idx0 == idx1 || alpha <= 0f)
        {
            return r0;
        }

        var r1 = DecodeRoot(idx1);
        if (alpha >= 1f)
        {
            return r1;
        }

        return Vector3.Lerp(r0, r1, alpha);
    }

    private Quaternion DecodeQuaternion(int sampleIndex)
    {
        return AnimationCompressor.DecodeQuaternionFromBitStream(
            _rotationBitStream,
            sampleIndex,
            _effectiveQuaternionBits);
    }

    private Vector3 DecodeRoot(int sampleIndex)
    {
        return AnimationCompressor.DecodeRootFromBitStream(
            _rootBitStream,
            sampleIndex,
            _effectiveRootPositionBits,
            _rootMin,
            _rootMax);
    }

    private static void FindBracketingKeyframes(
        ushort[]? frames16,
        int[]? frames32,
        int offset,
        int count,
        float exactFrame,
        out int localIndex0,
        out int localIndex1,
        out float alpha)
    {
        var firstFrame = frames32 is not null ? frames32[offset] : frames16![offset];
        if (exactFrame <= firstFrame)
        {
            localIndex0 = 0;
            localIndex1 = 0;
            alpha = 0f;
            return;
        }

        var lastIdx = count - 1;
        var lastFrame = frames32 is not null ? frames32[offset + lastIdx] : frames16![offset + lastIdx];
        if (exactFrame >= lastFrame)
        {
            localIndex0 = lastIdx;
            localIndex1 = lastIdx;
            alpha = 0f;
            return;
        }

        var lo = 0;
        var hi = lastIdx;
        while (lo + 1 < hi)
        {
            var mid = lo + ((hi - lo) >> 1);
            var midFrame = frames32 is not null ? frames32[offset + mid] : frames16![offset + mid];
            if (midFrame <= exactFrame)
            {
                lo = mid;
            }
            else
            {
                hi = mid;
            }
        }

        var f0 = frames32 is not null ? frames32[offset + lo] : frames16![offset + lo];
        var f1 = frames32 is not null ? frames32[offset + hi] : frames16![offset + hi];
        if (f0 == f1 || exactFrame <= f0)
        {
            localIndex0 = lo;
            localIndex1 = lo;
            alpha = 0f;
            return;
        }

        if (exactFrame >= f1)
        {
            localIndex0 = hi;
            localIndex1 = hi;
            alpha = 0f;
            return;
        }

        localIndex0 = lo;
        localIndex1 = hi;
        alpha = (exactFrame - f0) / (f1 - f0);
    }

    internal static int ComputeBinaryByteCount(
        int jointCount,
        bool use32Bit,
        int[] trackSampleOffsets,
        int rootKeyframeCount,
        int rootBitStreamBytes,
        int rotationBitStreamBytes)
    {
        var idxBytes = use32Bit ? 4 : 2;
        var total = 4 + 4 + 16 + 24 + 4;
        if (rootKeyframeCount > 1)
        {
            total += rootKeyframeCount * idxBytes;
        }

        total += 4 + rootBitStreamBytes;
        total += jointCount * idxBytes;

        for (var j = 0; j < jointCount; j++)
        {
            var count = trackSampleOffsets[j + 1] - trackSampleOffsets[j];
            if (count > 1)
            {
                total += count * idxBytes;
            }
        }

        total += 4 + rotationBitStreamBytes;
        return total;
    }

    internal static int ComputeRotationBitStreamByteLength(int sampleCount, int effectiveQuatBits)
    {
        if (sampleCount <= 0)
        {
            return 0;
        }

        if (effectiveQuatBits == 32)
        {
            return sampleCount * 16;
        }

        var totalBits = (long)sampleCount * (2 + 3 * effectiveQuatBits);
        return (int)((totalBits + 7) >> 3);
    }

    internal static int ComputeRootBitStreamByteLength(int sampleCount, int effectiveRootBits)
    {
        if (sampleCount <= 0 || effectiveRootBits == 0)
        {
            return 0;
        }

        if (effectiveRootBits == 32)
        {
            return sampleCount * 12;
        }

        var totalBits = (long)sampleCount * (3 * effectiveRootBits);
        return (int)((totalBits + 7) >> 3);
    }

    private static void WriteSingle(Span<byte> span, ref int cursor, float value)
    {
        BinaryPrimitives.WriteInt32LittleEndian(span.Slice(cursor, 4), BitConverter.SingleToInt32Bits(value));
        cursor += 4;
    }

    private static float ReadSingle(ReadOnlySpan<byte> span, ref int cursor)
    {
        var bits = BinaryPrimitives.ReadInt32LittleEndian(span.Slice(cursor, 4));
        cursor += 4;
        return BitConverter.Int32BitsToSingle(bits);
    }

    private static void WriteFrameIndex(Span<byte> span, ref int cursor, int value, bool use32Bit)
    {
        if (use32Bit)
        {
            BinaryPrimitives.WriteInt32LittleEndian(span.Slice(cursor, 4), value);
            cursor += 4;
        }
        else
        {
            BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(cursor, 2), (ushort)value);
            cursor += 2;
        }
    }

    private static int ReadInt32Checked(ReadOnlySpan<byte> span, ref int cursor)
    {
        if (cursor + 4 > span.Length)
        {
            throw new InvalidDataException("Compressed clip binary payload is truncated.");
        }

        var v = BinaryPrimitives.ReadInt32LittleEndian(span.Slice(cursor, 4));
        cursor += 4;
        return v;
    }

    private static int ReadFrameIndexChecked(ReadOnlySpan<byte> span, ref int cursor, bool use32Bit)
    {
        var size = use32Bit ? 4 : 2;
        if (cursor + size > span.Length)
        {
            throw new InvalidDataException("Compressed clip binary payload is truncated.");
        }

        int value;
        if (use32Bit)
        {
            value = BinaryPrimitives.ReadInt32LittleEndian(span.Slice(cursor, 4));
        }
        else
        {
            value = BinaryPrimitives.ReadUInt16LittleEndian(span.Slice(cursor, 2));
        }

        cursor += size;
        return value;
    }

    private static bool IsFiniteVector(Vector3 v)
        => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
}

/// <summary>
/// Opt-in, deterministic, error-bounded animation compressor and decompressor using smallest-three
/// quaternion quantization, bounding-box root-translation quantization, constant-track collapsing,
/// and iterative Douglas–Peucker keyframe reduction.
/// </summary>
public static class AnimationCompressor
{
    private const double InvSqrt2 = 0.7071067811865475244;
    private const double Sqrt2 = 1.4142135623730950488;
    private const double Sqrt6 = 2.4494897427831780982;

    /// <summary>
    /// Returns the analytical worst-case 3D rotation angular error (in degrees) for smallest-three
    /// quaternion quantization at <paramref name="componentBits"/> bits per kept component
    /// (<c>8..16</c>, or <c>32</c> for exact IEEE-754 float32 storage returning <c>0</c>).
    /// </summary>
    public static double TheoreticalMaxQuaternionErrorDegrees(int componentBits)
    {
        if (componentBits == 32)
        {
            return 0.0;
        }

        if (componentBits < 8 || componentBits > 16)
        {
            throw new ArgumentOutOfRangeException(
                nameof(componentBits),
                componentBits,
                "componentBits must be in [8, 16] or 32.");
        }

        var levels = (1 << componentBits) - 1;
        var rad = 2.0 * Sqrt6 / levels;
        return rad * (180.0 / Math.PI);
    }

    /// <summary>
    /// Applies deterministic smallest-three quaternion quantization and reconstruction at
    /// <paramref name="componentBits"/> bits per kept component (<c>8..16</c>, or <c>32</c> for
    /// exact normalized pass-through).
    /// </summary>
    public static Quaternion QuantizeQuaternion(Quaternion rotation, int componentBits)
    {
        var normalized = QuaternionMath.Normalize(rotation);
        if (componentBits == 32)
        {
            return normalized;
        }

        if (componentBits < 8 || componentBits > 16)
        {
            throw new ArgumentOutOfRangeException(
                nameof(componentBits),
                componentBits,
                "componentBits must be in [8, 16] or 32.");
        }

        var packed = PackSmallestThree(normalized, componentBits);
        return UnpackSmallestThree(packed, componentBits);
    }

    /// <summary>Compresses a transferred clip (<see cref="TransferClipResult"/>) with optional <paramref name="options"/>.</summary>
    public static CompressedClip Compress(TransferClipResult transfer, CompressionOptions? options = null)
    {
        Guard.NotNull(transfer);
        var planted = RuntimeClipPlayer.BuildPlantedFootMasks(transfer.Clip.ContactLabelsPerFrame, transfer.Poses.Count);
        return CompressInternal(
            poses: transfer.Poses,
            target: transfer.Target,
            fps: transfer.Fps,
            name: transfer.Name,
            rootScale: transfer.RootScale,
            diagnostics: transfer.Diagnostics,
            plantedFootMasks: planted,
            contactIkApplied: transfer.ContactIkApplied,
            handContactIkApplied: transfer.HandContactIkApplied,
            jointLimitsApplied: transfer.JointLimitsApplied,
            motionSmoothingApplied: transfer.MotionSmoothingApplied,
            contactBlendApplied: transfer.ContactBlendApplied,
            bodyOrientationApplied: transfer.BodyOrientationApplied,
            collisionAwarenessApplied: transfer.CollisionAwarenessApplied,
            soma77Applied: transfer.Soma77Applied,
            options: options);
    }

    /// <summary>Compresses a sequence of canonical <see cref="Pose"/> frames for <paramref name="target"/>.</summary>
    public static CompressedClip Compress(
        IReadOnlyList<Pose> poses,
        Skeleton target,
        float fps,
        string? name = null,
        CompressionOptions? options = null)
    {
        Guard.NotNull(poses);
        Guard.NotNull(target);
        return CompressInternal(
            poses: poses,
            target: target,
            fps: fps,
            name: name,
            rootScale: 1f,
            diagnostics: Array.Empty<ClipDiagnostic>(),
            plantedFootMasks: null,
            contactIkApplied: false,
            handContactIkApplied: false,
            jointLimitsApplied: false,
            motionSmoothingApplied: false,
            contactBlendApplied: false,
            bodyOrientationApplied: false,
            collisionAwarenessApplied: false,
            soma77Applied: false,
            options: options);
    }

    /// <summary>Compresses a <see cref="RuntimeClipPlayer"/> into a <see cref="CompressedClip"/>.</summary>
    public static CompressedClip Compress(RuntimeClipPlayer player, CompressionOptions? options = null)
    {
        Guard.NotNull(player);
        if (player.TransferResult is not null)
        {
            return Compress(player.TransferResult, options);
        }

        if (player.CompressedClip is not null)
        {
            var decompressed = player.CompressedClip.Decompress();
            return CompressInternal(
                poses: decompressed,
                target: player.Target,
                fps: player.Fps,
                name: player.ClipName,
                rootScale: player.RootScale,
                diagnostics: player.Diagnostics,
                plantedFootMasks: player.CompressedClip.PlantedFootMaskPerFrame,
                contactIkApplied: player.ContactIkApplied,
                handContactIkApplied: player.HandContactIkApplied,
                jointLimitsApplied: player.JointLimitsApplied,
                motionSmoothingApplied: player.MotionSmoothingApplied,
                contactBlendApplied: player.ContactBlendApplied,
                bodyOrientationApplied: player.BodyOrientationApplied,
                collisionAwarenessApplied: player.CollisionAwarenessApplied,
                soma77Applied: player.Soma77Applied,
                options: options);
        }

        var poses = new Pose[player.FrameCount];
        var buffer = new RuntimePoseBuffer(player.Target);
        for (var f = 0; f < player.FrameCount; f++)
        {
            var t = player.Fps > 0f ? f / player.Fps : 0f;
            player.Sample(t, buffer, loop: false);
            poses[f] = buffer.ToPose();
        }

        return CompressInternal(
            poses: poses,
            target: player.Target,
            fps: player.Fps,
            name: player.ClipName,
            rootScale: player.RootScale,
            diagnostics: player.Diagnostics,
            plantedFootMasks: null,
            contactIkApplied: player.ContactIkApplied,
            handContactIkApplied: player.HandContactIkApplied,
            jointLimitsApplied: player.JointLimitsApplied,
            motionSmoothingApplied: player.MotionSmoothingApplied,
            contactBlendApplied: player.ContactBlendApplied,
            bodyOrientationApplied: player.BodyOrientationApplied,
            collisionAwarenessApplied: player.CollisionAwarenessApplied,
            soma77Applied: player.Soma77Applied,
            options: options);
    }

    /// <summary>Decompresses all frames of <paramref name="compressed"/> back into sign-continuous canonical <see cref="Pose"/> instances.</summary>
    public static IReadOnlyList<Pose> Decompress(CompressedClip compressed)
    {
        Guard.NotNull(compressed);
        return compressed.Decompress();
    }

    private static CompressedClip CompressInternal(
        IReadOnlyList<Pose> poses,
        Skeleton target,
        float fps,
        string? name,
        float rootScale,
        IReadOnlyList<ClipDiagnostic> diagnostics,
        byte[]? plantedFootMasks,
        bool contactIkApplied,
        bool handContactIkApplied,
        bool jointLimitsApplied,
        bool motionSmoothingApplied,
        bool contactBlendApplied,
        bool bodyOrientationApplied,
        bool collisionAwarenessApplied,
        bool soma77Applied,
        CompressionOptions? options)
    {
        var opts = options ?? CompressionOptions.Default;
        opts.Validate();

        if (poses.Count == 0)
        {
            throw new ArgumentException("Clip must contain at least one pose.", nameof(poses));
        }

        if (!float.IsFinite(fps) || fps <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(fps), fps, "Clip FPS must be finite and positive.");
        }

        var frameCount = poses.Count;
        var jointCount = target.Count;

        var origRotations = new Quaternion[jointCount][];
        for (var j = 0; j < jointCount; j++)
        {
            origRotations[j] = new Quaternion[frameCount];
        }

        var origRoots = new Vector3[frameCount];
        var rootMin = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
        var rootMax = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);

        for (var f = 0; f < frameCount; f++)
        {
            var pose = poses[f];
            if (pose is null)
            {
                throw new ArgumentException($"Pose at frame {f} is null.", nameof(poses));
            }

            if (pose.LocalRotations.Length != jointCount)
            {
                throw new ArgumentException(
                    $"Pose at frame {f} has {pose.LocalRotations.Length} joints, expected {jointCount} for skeleton '{target.Definition.Name}'.",
                    nameof(poses));
            }

            var root = pose.RootTranslation;
            if (!float.IsFinite(root.X) || !float.IsFinite(root.Y) || !float.IsFinite(root.Z))
            {
                throw new ArgumentException($"Root translation at frame {f} is non-finite.", nameof(poses));
            }

            origRoots[f] = root;
            rootMin = Vector3.Min(rootMin, root);
            rootMax = Vector3.Max(rootMax, root);

            for (var j = 0; j < jointCount; j++)
            {
                var q = pose.LocalRotations[j];
                if (!float.IsFinite(q.X) || !float.IsFinite(q.Y) || !float.IsFinite(q.Z) || !float.IsFinite(q.W))
                {
                    throw new ArgumentException($"Joint {j} rotation at frame {f} is non-finite.", nameof(poses));
                }

                origRotations[j][f] = QuaternionMath.Normalize(q);
            }
        }

        var jointBounds = new float[jointCount];
        for (var j = 0; j < jointCount; j++)
        {
            jointBounds[j] = opts.ResolveJointAngularBound(target.SemanticOf(j));
        }

        var effectiveQuatBits = SelectEffectiveQuaternionBits(origRotations, jointBounds, opts.QuaternionBits);
        var quantRotations = new Quaternion[jointCount][];
        for (var j = 0; j < jointCount; j++)
        {
            quantRotations[j] = new Quaternion[frameCount];
            for (var f = 0; f < frameCount; f++)
            {
                quantRotations[j][f] = QuantizeQuaternion(origRotations[j][f], effectiveQuatBits);
            }
        }

        var effectiveRootBits = SelectEffectiveRootBits(origRoots, rootMin, rootMax, opts.RootPositionBits, opts.MaxRootPositionErrorMetres);
        var quantRoots = new Vector3[frameCount];
        for (var f = 0; f < frameCount; f++)
        {
            quantRoots[f] = QuantizeRoot(origRoots[f], rootMin, rootMax, effectiveRootBits);
        }

        var keptJointFrames = new int[jointCount][];
        var keptJointValues = new Quaternion[jointCount][];
        var trackSampleOffsets = new int[jointCount + 1];
        var trackKeyFrameOffsets = new int[jointCount + 1];
        var constantJointTracks = 0;

        for (var j = 0; j < jointCount; j++)
        {
            var bound = jointBounds[j];
            var orig = origRotations[j];
            var quant = quantRotations[j];

            if (frameCount == 1)
            {
                keptJointFrames[j] = new[] { 0 };
                keptJointValues[j] = new[] { quant[0] };
                constantJointTracks++;
            }
            else if (opts.CollapseConstantTracks && TryFindConstantRotation(orig, quant, bound, out var constQ))
            {
                keptJointFrames[j] = new[] { 0 };
                keptJointValues[j] = new[] { constQ };
                constantJointTracks++;
            }
            else if (opts.EnableKeyframeReduction)
            {
                var kept = ReduceRotationKeyframes(orig, quant, bound);
                keptJointFrames[j] = kept;
                var vals = new Quaternion[kept.Length];
                for (var i = 0; i < kept.Length; i++)
                {
                    vals[i] = quant[kept[i]];
                }

                keptJointValues[j] = vals;
            }
            else
            {
                var kept = new int[frameCount];
                var vals = new Quaternion[frameCount];
                for (var f = 0; f < frameCount; f++)
                {
                    kept[f] = f;
                    vals[f] = quant[f];
                }

                keptJointFrames[j] = kept;
                keptJointValues[j] = vals;
            }

            var count = keptJointFrames[j].Length;
            trackSampleOffsets[j + 1] = trackSampleOffsets[j] + count;
            trackKeyFrameOffsets[j + 1] = trackKeyFrameOffsets[j] + (count > 1 ? count : 0);
        }

        int[] keptRootFrames;
        Vector3[] keptRootValues;
        if (frameCount == 1 || effectiveRootBits == 0)
        {
            keptRootFrames = new[] { 0 };
            keptRootValues = new[] { quantRoots[0] };
        }
        else if (opts.CollapseConstantTracks
                 && TryFindConstantRoot(origRoots, quantRoots, opts.MaxRootPositionErrorMetres, out var constRoot))
        {
            keptRootFrames = new[] { 0 };
            keptRootValues = new[] { constRoot };
        }
        else if (opts.EnableKeyframeReduction)
        {
            keptRootFrames = ReduceRootKeyframes(origRoots, quantRoots, opts.MaxRootPositionErrorMetres);
            keptRootValues = new Vector3[keptRootFrames.Length];
            for (var i = 0; i < keptRootFrames.Length; i++)
            {
                keptRootValues[i] = quantRoots[keptRootFrames[i]];
            }
        }
        else
        {
            keptRootFrames = new int[frameCount];
            keptRootValues = new Vector3[frameCount];
            for (var f = 0; f < frameCount; f++)
            {
                keptRootFrames[f] = f;
                keptRootValues[f] = quantRoots[f];
            }
        }

        var use32BitFrames = frameCount > ushort.MaxValue;
        var totalRotSamples = trackSampleOffsets[jointCount];
        var rotBitStream = new byte[CompressedClip.ComputeRotationBitStreamByteLength(totalRotSamples, effectiveQuatBits)];
        var sampleCursor = 0;
        for (var j = 0; j < jointCount; j++)
        {
            var vals = keptJointValues[j];
            for (var i = 0; i < vals.Length; i++)
            {
                EncodeQuaternionToBitStream(rotBitStream, sampleCursor++, vals[i], effectiveQuatBits);
            }
        }

        var totalRotKfEntries = trackKeyFrameOffsets[jointCount];
        ushort[]? rotKf16 = null;
        int[]? rotKf32 = null;
        if (totalRotKfEntries > 0)
        {
            if (use32BitFrames)
            {
                rotKf32 = new int[totalRotKfEntries];
            }
            else
            {
                rotKf16 = new ushort[totalRotKfEntries];
            }

            for (var j = 0; j < jointCount; j++)
            {
                var kept = keptJointFrames[j];
                if (kept.Length <= 1)
                {
                    continue;
                }

                var kfOffset = trackKeyFrameOffsets[j];
                for (var i = 0; i < kept.Length; i++)
                {
                    if (use32BitFrames)
                    {
                        rotKf32![kfOffset + i] = kept[i];
                    }
                    else
                    {
                        rotKf16![kfOffset + i] = (ushort)kept[i];
                    }
                }
            }
        }

        var rootKfCount = keptRootFrames.Length;
        var rootBitStream = new byte[CompressedClip.ComputeRootBitStreamByteLength(rootKfCount, effectiveRootBits)];
        for (var i = 0; i < rootKfCount; i++)
        {
            EncodeRootToBitStream(rootBitStream, i, keptRootValues[i], effectiveRootBits, rootMin, rootMax);
        }

        ushort[]? rootKf16 = null;
        int[]? rootKf32 = null;
        if (rootKfCount > 1)
        {
            if (use32BitFrames)
            {
                rootKf32 = new int[rootKfCount];
                Array.Copy(keptRootFrames, rootKf32, rootKfCount);
            }
            else
            {
                rootKf16 = new ushort[rootKfCount];
                for (var i = 0; i < rootKfCount; i++)
                {
                    rootKf16[i] = (ushort)keptRootFrames[i];
                }
            }
        }

        var uncompressedBytes = frameCount * (jointCount * 16 + 12);
        var compressedBytes = CompressedClip.ComputeBinaryByteCount(
            jointCount,
            use32BitFrames,
            trackSampleOffsets,
            rootKfCount,
            rootBitStream.Length,
            rotBitStream.Length);
        var idxSize = use32BitFrames ? 4 : 2;
        var rotationPayloadBytes = (jointCount + totalRotKfEntries) * idxSize + rotBitStream.Length;

        var clip = new CompressedClip(
            target: target,
            name: name,
            fps: fps,
            frameCount: frameCount,
            rootScale: rootScale,
            options: opts,
            statistics: new CompressionStatistics(
                frameCount,
                jointCount,
                effectiveQuatBits,
                effectiveRootBits,
                uncompressedBytes,
                compressedBytes,
                rotationPayloadBytes,
                totalRotSamples,
                rootKfCount,
                constantJointTracks,
                0.0,
                0.0,
                0.0,
                null,
                0),
            diagnostics: diagnostics,
            trackSampleOffsets: trackSampleOffsets,
            trackKeyFrameOffsets: trackKeyFrameOffsets,
            rotationKeyFrames16: rotKf16,
            rotationKeyFrames32: rotKf32,
            rotationBitStream: rotBitStream,
            effectiveQuaternionBits: effectiveQuatBits,
            rootMin: rootMin,
            rootMax: rootMax,
            rootKeyFrames16: rootKf16,
            rootKeyFrames32: rootKf32,
            rootBitStream: rootBitStream,
            rootKeyframeCount: rootKfCount,
            effectiveRootPositionBits: effectiveRootBits,
            plantedFootMaskPerFrame: plantedFootMasks,
            contactIkApplied: contactIkApplied,
            handContactIkApplied: handContactIkApplied,
            jointLimitsApplied: jointLimitsApplied,
            motionSmoothingApplied: motionSmoothingApplied,
            contactBlendApplied: contactBlendApplied,
            bodyOrientationApplied: bodyOrientationApplied,
            collisionAwarenessApplied: collisionAwarenessApplied,
            soma77Applied: soma77Applied);

        var maxAngErr = 0.0;
        var sumAngErr = 0.0;
        HumanoidJoint? worstJoint = jointCount > 0 ? target.SemanticOf(0) : null;
        var worstFrame = 0;
        var maxRootErr = 0.0;

        for (var f = 0; f < frameCount; f++)
        {
            var rHat = clip.EvaluateRootAtFrame(f);
            var rErr = Vector3.Distance(origRoots[f], rHat);
            if (rErr > maxRootErr)
            {
                maxRootErr = rErr;
            }

            for (var j = 0; j < jointCount; j++)
            {
                var qHat = clip.EvaluateJointAtFrame(j, f);
                var angErr = QuaternionMath.AngleBetweenDegrees(origRotations[j][f], qHat);
                sumAngErr += angErr;
                if (angErr > maxAngErr)
                {
                    maxAngErr = angErr;
                    worstJoint = target.SemanticOf(j);
                    worstFrame = f;
                }
            }
        }

        var meanAngErr = (frameCount * jointCount) > 0 ? sumAngErr / (frameCount * jointCount) : 0.0;
        var finalStats = new CompressionStatistics(
            frameCount: frameCount,
            jointCount: jointCount,
            effectiveQuaternionBits: effectiveQuatBits,
            effectiveRootPositionBits: effectiveRootBits,
            uncompressedBytes: uncompressedBytes,
            compressedBytes: compressedBytes,
            rotationPayloadBytes: rotationPayloadBytes,
            totalRotationKeyframes: totalRotSamples,
            rootKeyframes: rootKfCount,
            constantJointTracks: constantJointTracks,
            maxAngularErrorDegrees: maxAngErr,
            meanAngularErrorDegrees: meanAngErr,
            maxRootPositionErrorMetres: maxRootErr,
            worstErrorJoint: worstJoint,
            worstErrorFrame: worstFrame);

        return new CompressedClip(
            target: target,
            name: name,
            fps: fps,
            frameCount: frameCount,
            rootScale: rootScale,
            options: opts,
            statistics: finalStats,
            diagnostics: diagnostics,
            trackSampleOffsets: trackSampleOffsets,
            trackKeyFrameOffsets: trackKeyFrameOffsets,
            rotationKeyFrames16: rotKf16,
            rotationKeyFrames32: rotKf32,
            rotationBitStream: rotBitStream,
            effectiveQuaternionBits: effectiveQuatBits,
            rootMin: rootMin,
            rootMax: rootMax,
            rootKeyFrames16: rootKf16,
            rootKeyFrames32: rootKf32,
            rootBitStream: rootBitStream,
            rootKeyframeCount: rootKfCount,
            effectiveRootPositionBits: effectiveRootBits,
            plantedFootMaskPerFrame: plantedFootMasks,
            contactIkApplied: contactIkApplied,
            handContactIkApplied: handContactIkApplied,
            jointLimitsApplied: jointLimitsApplied,
            motionSmoothingApplied: motionSmoothingApplied,
            contactBlendApplied: contactBlendApplied,
            bodyOrientationApplied: bodyOrientationApplied,
            collisionAwarenessApplied: collisionAwarenessApplied,
            soma77Applied: soma77Applied);
    }

    private static int SelectEffectiveQuaternionBits(Quaternion[][] origRotations, float[] jointBounds, int requestedBits)
    {
        var minBound = float.PositiveInfinity;
        for (var j = 0; j < jointBounds.Length; j++)
        {
            if (jointBounds[j] < minBound)
            {
                minBound = jointBounds[j];
            }
        }

        if (minBound <= 0f)
        {
            return 32;
        }

        for (var bits = requestedBits; bits <= 16; bits++)
        {
            if (AllFramesWithinQuantizationBound(origRotations, jointBounds, bits))
            {
                return bits;
            }
        }

        return 32;
    }

    private static bool AllFramesWithinQuantizationBound(Quaternion[][] origRotations, float[] jointBounds, int bits)
    {
        for (var j = 0; j < origRotations.Length; j++)
        {
            var bound = jointBounds[j];
            var track = origRotations[j];
            for (var f = 0; f < track.Length; f++)
            {
                var qHat = QuantizeQuaternion(track[f], bits);
                if (QuaternionMath.AngleBetweenDegrees(track[f], qHat) > bound)
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static int SelectEffectiveRootBits(
        Vector3[] origRoots,
        Vector3 rootMin,
        Vector3 rootMax,
        int requestedBits,
        float maxRootErrorMetres)
    {
        var span = rootMax - rootMin;
        if (span.X == 0f && span.Y == 0f && span.Z == 0f)
        {
            return 0;
        }

        if (maxRootErrorMetres <= 0f)
        {
            return 32;
        }

        for (var bits = requestedBits; bits <= 24; bits++)
        {
            var ok = true;
            for (var f = 0; f < origRoots.Length; f++)
            {
                var rHat = QuantizeRoot(origRoots[f], rootMin, rootMax, bits);
                if (Vector3.Distance(origRoots[f], rHat) > maxRootErrorMetres)
                {
                    ok = false;
                    break;
                }
            }

            if (ok)
            {
                return bits;
            }
        }

        return 32;
    }

    private static bool TryFindConstantRotation(
        Quaternion[] orig,
        Quaternion[] quant,
        float maxErrorDeg,
        out Quaternion constantValue)
    {
        if (IsConstantRotationValid(orig, quant[0], maxErrorDeg))
        {
            constantValue = quant[0];
            return true;
        }

        var mid = orig.Length / 2;
        if (mid > 0 && IsConstantRotationValid(orig, quant[mid], maxErrorDeg))
        {
            constantValue = quant[mid];
            return true;
        }

        constantValue = default;
        return false;
    }

    private static bool IsConstantRotationValid(Quaternion[] orig, Quaternion candidate, float maxErrorDeg)
    {
        for (var f = 0; f < orig.Length; f++)
        {
            if (QuaternionMath.AngleBetweenDegrees(orig[f], candidate) > maxErrorDeg)
            {
                return false;
            }
        }

        return true;
    }

    private static bool TryFindConstantRoot(
        Vector3[] orig,
        Vector3[] quant,
        float maxErrorMetres,
        out Vector3 constantValue)
    {
        if (IsConstantRootValid(orig, quant[0], maxErrorMetres))
        {
            constantValue = quant[0];
            return true;
        }

        var mid = orig.Length / 2;
        if (mid > 0 && IsConstantRootValid(orig, quant[mid], maxErrorMetres))
        {
            constantValue = quant[mid];
            return true;
        }

        constantValue = default;
        return false;
    }

    private static bool IsConstantRootValid(Vector3[] orig, Vector3 candidate, float maxErrorMetres)
    {
        for (var f = 0; f < orig.Length; f++)
        {
            if (Vector3.Distance(orig[f], candidate) > maxErrorMetres)
            {
                return false;
            }
        }

        return true;
    }

    private static int[] ReduceRotationKeyframes(Quaternion[] orig, Quaternion[] quant, float maxErrorDeg)
    {
        var n = orig.Length;
        var keep = new bool[n];
        keep[0] = true;
        keep[n - 1] = true;

        var stack = new Stack<(int Start, int End)>();
        stack.Push((0, n - 1));

        while (stack.Count > 0)
        {
            var (start, end) = stack.Pop();
            if (end - start <= 1)
            {
                continue;
            }

            var qStart = quant[start];
            var qEnd = quant[end];
            var span = (float)(end - start);

            var worstIdx = -1;
            var worstErr = -1.0;

            for (var i = start + 1; i < end; i++)
            {
                var alpha = (i - start) / span;
                var interp = QuaternionMath.Slerp(qStart, qEnd, alpha);
                var err = QuaternionMath.AngleBetweenDegrees(orig[i], interp);
                if (err > maxErrorDeg && err > worstErr)
                {
                    worstErr = err;
                    worstIdx = i;
                }
            }

            if (worstIdx > start)
            {
                keep[worstIdx] = true;
                stack.Push((start, worstIdx));
                stack.Push((worstIdx, end));
            }
        }

        var count = 0;
        for (var i = 0; i < n; i++)
        {
            if (keep[i])
            {
                count++;
            }
        }

        var result = new int[count];
        var cursor = 0;
        for (var i = 0; i < n; i++)
        {
            if (keep[i])
            {
                result[cursor++] = i;
            }
        }

        return result;
    }

    private static int[] ReduceRootKeyframes(Vector3[] orig, Vector3[] quant, float maxErrorMetres)
    {
        var n = orig.Length;
        var keep = new bool[n];
        keep[0] = true;
        keep[n - 1] = true;

        var stack = new Stack<(int Start, int End)>();
        stack.Push((0, n - 1));

        while (stack.Count > 0)
        {
            var (start, end) = stack.Pop();
            if (end - start <= 1)
            {
                continue;
            }

            var rStart = quant[start];
            var rEnd = quant[end];
            var span = (float)(end - start);

            var worstIdx = -1;
            var worstErr = -1.0;

            for (var i = start + 1; i < end; i++)
            {
                var alpha = (i - start) / span;
                var interp = Vector3.Lerp(rStart, rEnd, alpha);
                var err = Vector3.Distance(orig[i], interp);
                if (err > maxErrorMetres && err > worstErr)
                {
                    worstErr = err;
                    worstIdx = i;
                }
            }

            if (worstIdx > start)
            {
                keep[worstIdx] = true;
                stack.Push((start, worstIdx));
                stack.Push((worstIdx, end));
            }
        }

        var count = 0;
        for (var i = 0; i < n; i++)
        {
            if (keep[i])
            {
                count++;
            }
        }

        var result = new int[count];
        var cursor = 0;
        for (var i = 0; i < n; i++)
        {
            if (keep[i])
            {
                result[cursor++] = i;
            }
        }

        return result;
    }

    internal static void EncodeQuaternionToBitStream(byte[] bitStream, int sampleIndex, Quaternion q, int effectiveBits)
    {
        var norm = QuaternionMath.Normalize(q);
        if (effectiveBits == 32)
        {
            var byteOffset = sampleIndex * 16;
            BinaryPrimitives.WriteInt32LittleEndian(bitStream.AsSpan(byteOffset, 4), BitConverter.SingleToInt32Bits(norm.X));
            BinaryPrimitives.WriteInt32LittleEndian(bitStream.AsSpan(byteOffset + 4, 4), BitConverter.SingleToInt32Bits(norm.Y));
            BinaryPrimitives.WriteInt32LittleEndian(bitStream.AsSpan(byteOffset + 8, 4), BitConverter.SingleToInt32Bits(norm.Z));
            BinaryPrimitives.WriteInt32LittleEndian(bitStream.AsSpan(byteOffset + 12, 4), BitConverter.SingleToInt32Bits(norm.W));
            return;
        }

        var packed = PackSmallestThree(norm, effectiveBits);
        var bitsPerQuat = 2 + 3 * effectiveBits;
        WriteBits(bitStream, (long)sampleIndex * bitsPerQuat, packed, bitsPerQuat);
    }

    internal static Quaternion DecodeQuaternionFromBitStream(byte[] bitStream, int sampleIndex, int effectiveBits)
    {
        if (effectiveBits == 32)
        {
            var byteOffset = sampleIndex * 16;
            var x = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(bitStream.AsSpan(byteOffset, 4)));
            var y = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(bitStream.AsSpan(byteOffset + 4, 4)));
            var z = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(bitStream.AsSpan(byteOffset + 8, 4)));
            var w = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(bitStream.AsSpan(byteOffset + 12, 4)));
            return new Quaternion(x, y, z, w);
        }

        var bitsPerQuat = 2 + 3 * effectiveBits;
        var packed = ReadBits(bitStream, (long)sampleIndex * bitsPerQuat, bitsPerQuat);
        return UnpackSmallestThree(packed, effectiveBits);
    }

    internal static void EncodeRootToBitStream(
        byte[] bitStream,
        int sampleIndex,
        Vector3 root,
        int effectiveBits,
        Vector3 rootMin,
        Vector3 rootMax)
    {
        if (effectiveBits == 0)
        {
            return;
        }

        if (effectiveBits == 32)
        {
            var byteOffset = sampleIndex * 12;
            BinaryPrimitives.WriteInt32LittleEndian(bitStream.AsSpan(byteOffset, 4), BitConverter.SingleToInt32Bits(root.X));
            BinaryPrimitives.WriteInt32LittleEndian(bitStream.AsSpan(byteOffset + 4, 4), BitConverter.SingleToInt32Bits(root.Y));
            BinaryPrimitives.WriteInt32LittleEndian(bitStream.AsSpan(byteOffset + 8, 4), BitConverter.SingleToInt32Bits(root.Z));
            return;
        }

        var maxVal = (1u << effectiveBits) - 1u;
        var qx = QuantizeAxis(root.X, rootMin.X, rootMax.X, maxVal);
        var qy = QuantizeAxis(root.Y, rootMin.Y, rootMax.Y, maxVal);
        var qz = QuantizeAxis(root.Z, rootMin.Z, rootMax.Z, maxVal);

        var bitOffset = (long)sampleIndex * (3 * effectiveBits);
        WriteBits(bitStream, bitOffset, qx, effectiveBits);
        WriteBits(bitStream, bitOffset + effectiveBits, qy, effectiveBits);
        WriteBits(bitStream, bitOffset + 2L * effectiveBits, qz, effectiveBits);
    }

    internal static Vector3 DecodeRootFromBitStream(
        byte[] bitStream,
        int sampleIndex,
        int effectiveBits,
        Vector3 rootMin,
        Vector3 rootMax)
    {
        if (effectiveBits == 0)
        {
            return rootMin;
        }

        if (effectiveBits == 32)
        {
            var byteOffset = sampleIndex * 12;
            var x = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(bitStream.AsSpan(byteOffset, 4)));
            var y = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(bitStream.AsSpan(byteOffset + 4, 4)));
            var z = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(bitStream.AsSpan(byteOffset + 8, 4)));
            return new Vector3(x, y, z);
        }

        var maxVal = (1u << effectiveBits) - 1u;
        var bitOffset = (long)sampleIndex * (3 * effectiveBits);
        var qx = (uint)ReadBits(bitStream, bitOffset, effectiveBits);
        var qy = (uint)ReadBits(bitStream, bitOffset + effectiveBits, effectiveBits);
        var qz = (uint)ReadBits(bitStream, bitOffset + 2L * effectiveBits, effectiveBits);

        return new Vector3(
            DequantizeAxis(qx, rootMin.X, rootMax.X, maxVal),
            DequantizeAxis(qy, rootMin.Y, rootMax.Y, maxVal),
            DequantizeAxis(qz, rootMin.Z, rootMax.Z, maxVal));
    }

    private static Vector3 QuantizeRoot(Vector3 root, Vector3 rootMin, Vector3 rootMax, int effectiveBits)
    {
        if (effectiveBits == 0)
        {
            return rootMin;
        }

        if (effectiveBits == 32)
        {
            return root;
        }

        var maxVal = (1u << effectiveBits) - 1u;
        return new Vector3(
            DequantizeAxis(QuantizeAxis(root.X, rootMin.X, rootMax.X, maxVal), rootMin.X, rootMax.X, maxVal),
            DequantizeAxis(QuantizeAxis(root.Y, rootMin.Y, rootMax.Y, maxVal), rootMin.Y, rootMax.Y, maxVal),
            DequantizeAxis(QuantizeAxis(root.Z, rootMin.Z, rootMax.Z, maxVal), rootMin.Z, rootMax.Z, maxVal));
    }

    private static uint QuantizeAxis(float value, float min, float max, uint maxLevel)
    {
        var span = (double)max - min;
        if (span <= 0.0)
        {
            return 0u;
        }

        var u = ((double)value - min) / span;
        if (u <= 0.0)
        {
            return 0u;
        }

        if (u >= 1.0)
        {
            return maxLevel;
        }

        var q = (long)Math.Round(u * maxLevel, MidpointRounding.AwayFromZero);
        if (q < 0)
        {
            return 0u;
        }

        if (q > maxLevel)
        {
            return maxLevel;
        }

        return (uint)q;
    }

    private static float DequantizeAxis(uint quantized, float min, float max, uint maxLevel)
    {
        var span = (double)max - min;
        if (span <= 0.0)
        {
            return min;
        }

        return (float)(min + (quantized / (double)maxLevel) * span);
    }

    private static ulong PackSmallestThree(Quaternion q, int componentBits)
    {
        var ax = Math.Abs(q.X);
        var ay = Math.Abs(q.Y);
        var az = Math.Abs(q.Z);
        var aw = Math.Abs(q.W);

        var largestIndex = 3;
        var largestAbs = aw;
        if (ax > largestAbs)
        {
            largestAbs = ax;
            largestIndex = 0;
        }

        if (ay > largestAbs)
        {
            largestAbs = ay;
            largestIndex = 1;
        }

        if (az > largestAbs)
        {
            largestIndex = 2;
        }

        var sign = largestIndex switch
        {
            0 => q.X < 0f ? -1.0 : 1.0,
            1 => q.Y < 0f ? -1.0 : 1.0,
            2 => q.Z < 0f ? -1.0 : 1.0,
            _ => q.W < 0f ? -1.0 : 1.0,
        };

        double c0, c1, c2;
        switch (largestIndex)
        {
            case 0:
                c0 = q.Y * sign;
                c1 = q.Z * sign;
                c2 = q.W * sign;
                break;
            case 1:
                c0 = q.X * sign;
                c1 = q.Z * sign;
                c2 = q.W * sign;
                break;
            case 2:
                c0 = q.X * sign;
                c1 = q.Y * sign;
                c2 = q.W * sign;
                break;
            default:
                c0 = q.X * sign;
                c1 = q.Y * sign;
                c2 = q.Z * sign;
                break;
        }

        var maxLevel = (1u << componentBits) - 1u;
        var u0 = QuantizeComponent(c0, maxLevel);
        var u1 = QuantizeComponent(c1, maxLevel);
        var u2 = QuantizeComponent(c2, maxLevel);

        return (ulong)(uint)largestIndex
            | ((ulong)u0 << 2)
            | ((ulong)u1 << (2 + componentBits))
            | ((ulong)u2 << (2 + 2 * componentBits));
    }

    private static Quaternion UnpackSmallestThree(ulong packed, int componentBits)
    {
        var largestIndex = (int)(packed & 0x3UL);
        var mask = (1UL << componentBits) - 1UL;
        var u0 = (uint)((packed >> 2) & mask);
        var u1 = (uint)((packed >> (2 + componentBits)) & mask);
        var u2 = (uint)((packed >> (2 + 2 * componentBits)) & mask);

        var maxLevel = (double)((1u << componentBits) - 1u);
        var c0 = (u0 / maxLevel) * Sqrt2 - InvSqrt2;
        var c1 = (u1 / maxLevel) * Sqrt2 - InvSqrt2;
        var c2 = (u2 / maxLevel) * Sqrt2 - InvSqrt2;

        var rem = 1.0 - (c0 * c0 + c1 * c1 + c2 * c2);
        var largest = rem > 0.0 ? Math.Sqrt(rem) : 0.0;

        Quaternion raw = largestIndex switch
        {
            0 => new Quaternion((float)largest, (float)c0, (float)c1, (float)c2),
            1 => new Quaternion((float)c0, (float)largest, (float)c1, (float)c2),
            2 => new Quaternion((float)c0, (float)c1, (float)largest, (float)c2),
            _ => new Quaternion((float)c0, (float)c1, (float)c2, (float)largest),
        };

        return QuaternionMath.Normalize(raw);
    }

    private static uint QuantizeComponent(double c, uint maxLevel)
    {
        var u = (c + InvSqrt2) / Sqrt2;
        if (u <= 0.0)
        {
            return 0u;
        }

        if (u >= 1.0)
        {
            return maxLevel;
        }

        var q = (long)Math.Round(u * maxLevel, MidpointRounding.AwayFromZero);
        if (q < 0)
        {
            return 0u;
        }

        if (q > maxLevel)
        {
            return maxLevel;
        }

        return (uint)q;
    }

    private static void WriteBits(byte[] buffer, long bitOffset, ulong value, int bitCount)
    {
        var remaining = bitCount;
        var pos = bitOffset;
        var v = value;
        while (remaining > 0)
        {
            var byteIndex = (int)(pos >> 3);
            var bitInByte = (int)(pos & 7);
            var space = 8 - bitInByte;
            var take = remaining < space ? remaining : space;
            var mask = (1u << take) - 1u;
            buffer[byteIndex] |= (byte)(((uint)v & mask) << bitInByte);
            v >>= take;
            pos += take;
            remaining -= take;
        }
    }

    private static ulong ReadBits(byte[] buffer, long bitOffset, int bitCount)
    {
        ulong result = 0;
        var shift = 0;
        var remaining = bitCount;
        var pos = bitOffset;
        while (remaining > 0)
        {
            var byteIndex = (int)(pos >> 3);
            var bitInByte = (int)(pos & 7);
            var avail = 8 - bitInByte;
            var take = remaining < avail ? remaining : avail;
            var mask = (1u << take) - 1u;
            result |= (ulong)((buffer[byteIndex] >> bitInByte) & mask) << shift;
            shift += take;
            pos += take;
            remaining -= take;
        }
        return result;
    }
}
