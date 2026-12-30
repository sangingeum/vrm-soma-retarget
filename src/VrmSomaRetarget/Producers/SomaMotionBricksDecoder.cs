using System.Numerics;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Mapping;
using VrmSomaRetarget.Soma;

namespace VrmSomaRetarget.Producers;

/// <summary>
/// A MotionBricks SOMA output tensor: <c>pred_global_motions</c> as <c>rowCount</c> rows of 366
/// values plus the predicted token count <c>pred_num_tokens</c>. The model emits one padded
/// tensor per request (<c>[N, 64, 366]</c>); the leading <c>4 * pred_num_tokens</c> rows are the
/// generated motion and the rest of the buffer is unused. The constructor accepts the used rows
/// (or the full buffer) as long as <c>4 * pred_num_tokens</c> rows are present.
/// </summary>
/// <remarks>
/// Layout of one <c>pred_global_motions</c> row (MATH §12.2, measured in
/// <c>docs/validation/motionbricks.md</c>):
/// <list type="bullet">
/// <item><description><c>0..4</c> root feature: <c>[x, y, z, cos θ, sin θ]</c> — the hips position in
/// SOMA model space (height at index 1) and the heading (E3; +X is 90°).</description></item>
/// <item><description><c>5..91</c> 29 non-root joint positions relative to the root ground
/// <c>(root.x, 0, root.z)</c>, joint <c>j = 1..29</c> at <c>5 + 3 * (j - 1)</c>. A predicted
/// feature, not rigid forward kinematics: the decoder does not use it.</description></item>
/// <item><description><c>92..271</c> 30 global 6D rotations (joint <c>j</c> at <c>92 + 6 * j</c>),
/// the first two columns of the joint's absolute model-space rotation <c>W_m</c> — the same
/// convention as <see cref="SomaAdapter.DecodeLocalPoses(System.ReadOnlySpan{float}, System.Numerics.Vector3, out System.Collections.Generic.IReadOnlyList{Diagnostic})"/>.</description></item>
/// <item><description><c>272..361</c> 30 joint velocities (not used by the decoder).</description></item>
/// <item><description><c>362..365</c> four foot-contact confidences in the order
/// <c>LeftFoot, LeftToeBase, RightFoot, RightToeBase</c>; continuous values, not booleans, and
/// unclamped in the raw output (the engine clamps to <c>[0, 1]</c>).</description></item>
/// </list>
/// </remarks>
public sealed class SomaMotionBricksTensor
{
    /// <summary>Number of values in one <c>pred_global_motions</c> row.</summary>
    public const int FrameLength = 366;

    /// <summary>Poses per token (30 Hz frames): the model generates four frames per token.</summary>
    public const int PosesPerToken = 4;

    /// <summary>Fewest tokens the model generates.</summary>
    public const int MinTokenCount = 6;

    /// <summary>Most tokens the model generates.</summary>
    public const int MaxTokenCount = 16;

    /// <summary>Rows in the engine's padded output tensor (<c>[N, 64, 366]</c>).</summary>
    public const int PaddedRowCount = 64;

    /// <summary>Boundary frames the engine removes at each end of the generated motion.</summary>
    public const int BoundaryFrames = 3;

    private readonly float[] _values;

    /// <summary>
    /// Wraps <paramref name="values"/> (<c>rowCount * 366</c> values, row-major) and the predicted
    /// token count. <paramref name="rowCount"/> is the number of rows the tensor carries — the
    /// padded 64-row buffer or just the <c>4 * pred_num_tokens</c> used rows.
    /// </summary>
    public SomaMotionBricksTensor(ReadOnlySpan<float> values, int rowCount, int predNumTokens)
    {
        if (rowCount < 1 || rowCount > PaddedRowCount)
        {
            throw new ArgumentOutOfRangeException(nameof(rowCount), rowCount, $"The row count must be between 1 and {PaddedRowCount}.");
        }

        if (predNumTokens < MinTokenCount || predNumTokens > MaxTokenCount)
        {
            throw new ArgumentOutOfRangeException(nameof(predNumTokens), predNumTokens, $"The token count must be between {MinTokenCount} and {MaxTokenCount}.");
        }

        if (values.Length != rowCount * FrameLength)
        {
            throw new ArgumentException(
                $"Expected {rowCount * FrameLength} values for {rowCount} rows of {FrameLength}, got {values.Length}.",
                nameof(values));
        }

        if (predNumTokens * PosesPerToken > rowCount)
        {
            throw new ArgumentException(
                $"The tensor has {rowCount} rows but pred_num_tokens = {predNumTokens} needs {predNumTokens * PosesPerToken} (4 per token).",
                nameof(predNumTokens));
        }

        _values = values.ToArray();
        RowCount = rowCount;
        PredNumTokens = predNumTokens;
    }

    /// <summary>Number of rows the tensor carries.</summary>
    public int RowCount { get; }

    /// <summary>The predicted token count, <c>pred_num_tokens</c>.</summary>
    public int PredNumTokens { get; }

    /// <summary>Number of generated rows: <c>4 * pred_num_tokens</c>.</summary>
    public int RawFrameCount => PredNumTokens * PosesPerToken;

    /// <summary>One raw row (366 values) by raw frame index.</summary>
    public ReadOnlySpan<float> Row(int rawFrame)
    {
        if (rawFrame < 0 || rawFrame >= RowCount)
        {
            throw new ArgumentOutOfRangeException(nameof(rawFrame), rawFrame, $"The tensor has {RowCount} rows.");
        }

        return _values.AsSpan(rawFrame * FrameLength, FrameLength);
    }

    /// <summary>Returns a copy of the tensor values.</summary>
    public float[] ToArray() => (float[])_values.Clone();
}

/// <summary>Options for <see cref="SomaMotionBricksDecoder.Decode"/>.</summary>
public sealed class SomaMotionBricksDecodeOptions
{
    /// <summary>Default contact confidence at or above which a foot joint counts as planted.</summary>
    public const float DefaultContactThreshold = 0.5f;

    /// <summary>
    /// Frames to drop at each end of the generated motion: 3 by default, the MotionBricks engine
    /// boundary trim. 0 decodes the raw rows.
    /// </summary>
    public int BoundaryFrames { get; init; } = SomaMotionBricksTensor.BoundaryFrames;

    /// <summary>
    /// Clamped contact confidence at or above which the contact joint is a planted label in the
    /// clip's <see cref="SomaClip.ContactLabelsPerFrame"/>.
    /// </summary>
    public float ContactThreshold { get; init; } = DefaultContactThreshold;

    /// <summary>The SOMA rest reference the decoded poses are expressed against.</summary>
    public SomaRestReference RestReference { get; init; } = SomaAdapter.DefaultRestReference;

    /// <summary>Optional clip name.</summary>
    public string? Name { get; init; }

    /// <summary>
    /// Optional endpoint correction (MotionBricks' <c>apply_endpoint_deltas</c>): the last context
    /// pose the generation started from, in the same aligned SOMA model space as the tensor and
    /// with absolute rotations. When both <see cref="StartGuide"/> and <see cref="EndGuide"/> are
    /// given the corrected motion starts exactly at the start guide and ends exactly at the end
    /// guide.
    /// </summary>
    public SomaPose? StartGuide { get; init; }

    /// <summary>The first target pose the generation aimed at; see <see cref="StartGuide"/>.</summary>
    public SomaPose? EndGuide { get; init; }
}

/// <summary>
/// The outcome of decoding a <see cref="SomaMotionBricksTensor"/>: the clip (null when an error
/// diagnostic was raised), the diagnostics, the frame counts and the clamped contact confidences.
/// </summary>
public sealed class SomaMotionBricksDecodeResult
{
    internal SomaMotionBricksDecodeResult(
        SomaClip? clip,
        IReadOnlyList<Diagnostic> diagnostics,
        int rawFrameCount,
        int trimmedStart,
        int trimmedEnd,
        float[] contactConfidences)
    {
        Clip = clip;
        Diagnostics = diagnostics;
        RawFrameCount = rawFrameCount;
        TrimmedStart = trimmedStart;
        TrimmedEnd = trimmedEnd;
        ContactConfidences = contactConfidences;
    }

    /// <summary>The decoded clip at 30 Hz with absolute rotations, or null when decoding failed.</summary>
    public SomaClip? Clip { get; }

    /// <summary>True when a clip was produced and no error diagnostic was raised.</summary>
    public bool IsValid => Clip is not null && Diagnostics.All(d => d.Severity != DiagnosticSeverity.Error);

    /// <summary>Diagnostics raised while decoding.</summary>
    public IReadOnlyList<Diagnostic> Diagnostics { get; }

    /// <summary>Generated rows in the tensor: <c>4 * pred_num_tokens</c>.</summary>
    public int RawFrameCount { get; }

    /// <summary>Boundary rows dropped from the start.</summary>
    public int TrimmedStart { get; }

    /// <summary>Boundary rows dropped from the end.</summary>
    public int TrimmedEnd { get; }

    /// <summary>Frames in <see cref="Clip"/> (0 when invalid).</summary>
    public int ValidFrameCount => Clip?.FrameCount ?? 0;

    /// <summary>
    /// The foot-contact confidences of the decoded frames, clamped to <c>[0, 1]</c> as the
    /// MotionBricks engine does, <c>ValidFrameCount * 4</c> values: frame <c>k</c>, column
    /// <c>c</c> at <c>k * 4 + c</c>, columns <c>LeftFoot, LeftToeBase, RightFoot, RightToeBase</c>.
    /// Empty when invalid.
    /// </summary>
    public IReadOnlyList<float> ContactConfidences { get; }

    /// <summary>One clamped contact confidence by decoded frame and contact column (0..3).</summary>
    public float ContactConfidence(int frame, int contact)
    {
        if (frame < 0 || frame >= ValidFrameCount)
        {
            throw new ArgumentOutOfRangeException(nameof(frame), frame, $"The clip has {ValidFrameCount} frames.");
        }

        if (contact < 0 || contact >= SomaMotionBricksDecoder.ContactLength)
        {
            throw new ArgumentOutOfRangeException(nameof(contact), contact, "There are four contact columns.");
        }

        return ContactConfidences[frame * SomaMotionBricksDecoder.ContactLength + contact];
    }
}

/// <summary>
/// Decodes a MotionBricks SOMA <c>pred_global_motions</c> tensor into a <see cref="SomaClip"/>: the
/// engine's boundary trim, the 30 absolute global rotations of each frame, the root position,
/// and the four foot-contact confidences clamped to <c>[0, 1]</c> and thresholded into contact
/// labels.
/// </summary>
/// <remarks>
/// <para>
/// One frame decodes like the MotionBricks SOMA engine's decode kernel (and
/// <see cref="SomaAdapter.DecodeLocalPoses(System.ReadOnlySpan{float}, System.Numerics.Vector3, out System.Collections.Generic.IReadOnlyList{Diagnostic})"/>): the root position is the root feature <c>[x, y,
/// z]</c>, the 30 rotations are the 6D pairs interpreted as absolute model-space joint
/// orientations <c>W_m</c>, and the joint positions are forward kinematics on the SOMA rest
/// offsets of the chosen <see cref="SomaRestReference"/>. The 87-position block and the
/// velocities are predicted features the engine ignores; so does this decoder.
/// </para>
/// <para>
/// The generated rows are <c>4 * pred_num_tokens</c>; the engine drops
/// <see cref="SomaMotionBricksTensor.BoundaryFrames"/> frames at each end, so 14 tokens give 56
/// raw frames and 50 valid frames. <see cref="SomaMotionBricksDecodeOptions.StartGuide"/> and
/// <see cref="SomaMotionBricksDecodeOptions.EndGuide"/> optionally apply the engine's endpoint
/// correction: the motion is blended so its first frame equals the last context pose and its
/// last frame equals the first target pose.
/// </para>
/// <para>
/// Contact confidences are clamped to <c>[0, 1]</c> (the raw model output can lie slightly
/// outside, roughly −0.14..1.05); the number of clamped values is reported as a
/// <c>SOMA_CONTACT_CLAMPED</c> warning. A clamped confidence at or above the contact threshold
/// (0.5 by default) adds the joint to the frame's <see cref="SomaClip.ContactLabelsPerFrame"/>;
/// the clamped confidences themselves are kept on the result
/// (<see cref="SomaMotionBricksDecodeResult.ContactConfidences"/>) for weighting.
/// </para>
/// </remarks>
public static class SomaMotionBricksDecoder
{
    /// <summary>Values per <c>pred_global_motions</c> row.</summary>
    public const int FrameLength = SomaMotionBricksTensor.FrameLength;

    /// <summary>Offset of the root feature <c>[x, y, z, cos θ, sin θ]</c>.</summary>
    public const int RootOffset = 0;

    /// <summary>Length of the root feature.</summary>
    public const int RootLength = 5;

    /// <summary>Offset of the 29 joint positions (joint <c>j = 1..29</c> at <c>5 + 3 (j - 1)</c>).</summary>
    public const int PositionOffset = 5;

    /// <summary>Length of the position block (29 joints times 3).</summary>
    public const int PositionLength = 87;

    /// <summary>Offset of the 30 6D rotations (joint <c>j</c> at <c>92 + 6 j</c>).</summary>
    public const int RotationOffset = 92;

    /// <summary>Length of the rotation block (30 joints times 6).</summary>
    public const int RotationLength = 180;

    /// <summary>Offset of the 30 joint velocities (not used by the decoder).</summary>
    public const int VelocityOffset = 272;

    /// <summary>Length of the velocity block (30 joints times 3).</summary>
    public const int VelocityLength = 90;

    /// <summary>Offset of the four foot-contact confidences.</summary>
    public const int ContactOffset = 362;

    /// <summary>Length of the contact block: <c>LeftFoot, LeftToeBase, RightFoot, RightToeBase</c>.</summary>
    public const int ContactLength = 4;

    /// <summary>The four foot-contact joints in column order.</summary>
    public static IReadOnlyList<HumanoidJoint> ContactJoints { get; } = new[]
    {
        HumanoidJoint.LeftFoot,
        HumanoidJoint.LeftToes,
        HumanoidJoint.RightFoot,
        HumanoidJoint.RightToes,
    };

    /// <summary>
    /// Decodes <paramref name="tensor"/> into a <see cref="SomaClip"/> at 30 Hz with the absolute
    /// rotation convention and the configured rest reference. Never throws on tensor content: an
    /// unusable tensor yields an invalid result with an error diagnostic.
    /// </summary>
    public static SomaMotionBricksDecodeResult Decode(SomaMotionBricksTensor tensor, SomaMotionBricksDecodeOptions? options = null)
    {
        Guard.NotNull(tensor);
        options ??= new SomaMotionBricksDecodeOptions();
        if (options.BoundaryFrames < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options), options.BoundaryFrames, "The boundary trim cannot be negative.");
        }

        if (options.StartGuide is null != options.EndGuide is null)
        {
            throw new ArgumentException("StartGuide and EndGuide must be given together, or neither.", nameof(options));
        }

        if (options.StartGuide is not null && (!IsFiniteGuide(options.StartGuide) || !IsFiniteGuide(options.EndGuide!)))
        {
            throw new ArgumentException("StartGuide and EndGuide must have finite root positions and global rotations.", nameof(options));
        }

        if (!(options.ContactThreshold >= 0f && options.ContactThreshold <= 1f))
        {
            throw new ArgumentOutOfRangeException(nameof(options), options.ContactThreshold, "The contact threshold must lie in [0, 1].");
        }

        var diagnostics = new List<Diagnostic>();
        var rawFrameCount = tensor.RawFrameCount;
        var boundary = options.BoundaryFrames;
        var validFrameCount = Math.Max(0, rawFrameCount - 2 * boundary);
        var trimmedStart = Math.Min(boundary, rawFrameCount);
        var trimmedEnd = Math.Min(boundary, rawFrameCount);
        if (validFrameCount == 0)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.SomaMotionTrimEmpty,
                DiagnosticSeverity.Error,
                $"The tensor has {rawFrameCount} generated rows; removing {boundary} boundary rows at each end leaves no frame to decode."));
            return new SomaMotionBricksDecodeResult(null, diagnostics, rawFrameCount, trimmedStart, trimmedEnd, Array.Empty<float>());
        }

        var skeleton = SomaAdapter.GetSkeleton(options.RestReference);
        var rotations = new Quaternion[validFrameCount][];
        var rootPositions = new Vector3[validFrameCount];
        var confidences = new float[validFrameCount * ContactLength];
        var labels = new IReadOnlyCollection<HumanoidJoint>?[validFrameCount];
        var degenerateReported = new bool[SomaPose.JointCount];
        var clampedCount = 0;
        var rawContactMin = float.PositiveInfinity;
        var rawContactMax = float.NegativeInfinity;
        var nonFiniteRawFrame = -1;

        for (var frame = 0; frame < validFrameCount; frame++)
        {
            var rawFrame = boundary + frame;
            var row = tensor.Row(rawFrame);
            var rootX = row[RootOffset];
            var rootY = row[RootOffset + 1];
            var rootZ = row[RootOffset + 2];
            var nonFinite = !float.IsFinite(rootX) || !float.IsFinite(rootY) || !float.IsFinite(rootZ);
            var frameRotations = new Quaternion[SomaPose.JointCount];
            for (var joint = 0; joint < SomaPose.JointCount; joint++)
            {
                var six = row.Slice(RotationOffset + joint * Rotation6D.Size, Rotation6D.Size);
                for (var value = 0; value < Rotation6D.Size; value++)
                {
                    if (!float.IsFinite(six[value]))
                    {
                        nonFinite = true;
                    }
                }

                frameRotations[joint] = Rotation6D.ToQuaternion(six, out var degenerate);
                if (degenerate && !degenerateReported[joint])
                {
                    degenerateReported[joint] = true;
                    diagnostics.Add(new Diagnostic(
                        DiagnosticCodes.Degenerate6D,
                        DiagnosticSeverity.Warning,
                        $"SOMA joint {SomaAdapter.JointNames[joint]} has a degenerate 6D rotation in the MotionBricks tensor (frame {frame}; zero-length first column, parallel columns or non-finite values); a deterministic fallback was used.",
                        HumanoidMapping.SomaJointSemantics[joint]));
                }
            }

            if (nonFinite && nonFiniteRawFrame < 0)
            {
                nonFiniteRawFrame = rawFrame;
            }

            rotations[frame] = frameRotations;
            rootPositions[frame] = new Vector3(rootX, rootY, rootZ);

            var planted = new List<HumanoidJoint>(ContactLength);
            for (var contact = 0; contact < ContactLength; contact++)
            {
                var raw = row[ContactOffset + contact];
                rawContactMin = MathF.Min(rawContactMin, float.IsFinite(raw) ? raw : 0f);
                rawContactMax = MathF.Max(rawContactMax, float.IsFinite(raw) ? raw : 0f);
                float clamped;
                if (float.IsFinite(raw))
                {
                    clamped = Math.Clamp(raw, 0f, 1f);
                    if (clamped != raw)
                    {
                        clampedCount++;
                    }
                }
                else
                {
                    clamped = 0f;
                    clampedCount++;
                }

                confidences[frame * ContactLength + contact] = clamped;
                if (clamped >= options.ContactThreshold)
                {
                    planted.Add(ContactJoints[contact]);
                }
            }

            labels[frame] = planted;
        }

        if (nonFiniteRawFrame >= 0)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.SomaMotionNonFinite,
                DiagnosticSeverity.Error,
                $"The tensor row {nonFiniteRawFrame} (decoded frame {nonFiniteRawFrame - boundary}) contains a non-finite root position or 6D rotation; no clip was produced."));
            return new SomaMotionBricksDecodeResult(null, diagnostics, rawFrameCount, trimmedStart, trimmedEnd, Array.Empty<float>());
        }

        if (clampedCount > 0)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.SomaContactClamped,
                DiagnosticSeverity.Warning,
                $"{clampedCount} of {validFrameCount * ContactLength} foot-contact confidences were outside [0, 1] (raw range {rawContactMin:0.####}..{rawContactMax:0.####}) and were clamped, as the MotionBricks engine does."));
        }

        var poses = new SomaPose[validFrameCount];
        for (var frame = 0; frame < validFrameCount; frame++)
        {
            var local = skeleton.LocalFromWorld(rotations[frame], rootPositions[frame]);
            poses[frame] = new SomaPose(skeleton.JointPositions(local), rotations[frame]);
        }

        if (options.StartGuide is not null && options.EndGuide is not null)
        {
            poses = ApplyEndpointCorrection(poses, options.StartGuide, options.EndGuide, skeleton);
        }

        var clip = new SomaClip(
            options.Name,
            SomaAdapter.SampleRateHz,
            poses,
            labels,
            rotationConvention: SomaRotationConvention.Absolute,
            restReference: options.RestReference);
        return new SomaMotionBricksDecodeResult(clip, diagnostics, rawFrameCount, trimmedStart, trimmedEnd, confidences);
    }

    /// <summary>
    /// The MotionBricks endpoint correction: the first generated frame is moved onto the last
    /// context pose, the last onto the first target pose, and the two corrections fade linearly
    /// across the motion (start weight <c>1 - t</c>, end weight <c>t</c>). Non-root joints blend
    /// in the parent's posed local frame; the root blends its position linearly and its rotation
    /// by shortest-arc slerp.
    /// </summary>
    private static SomaPose[] ApplyEndpointCorrection(SomaPose[] frames, SomaPose startGuide, SomaPose endGuide, Skeleton skeleton)
    {
        var count = frames.Length;
        if (count < 2)
        {
            return frames;
        }

        var jointCount = SomaPose.JointCount;
        var root = skeleton.RootIndex;
        var startLocals = skeleton.LocalFromWorld(startGuide.GlobalRotations, Vector3.Zero).LocalRotations;
        var endLocals = skeleton.LocalFromWorld(endGuide.GlobalRotations, Vector3.Zero).LocalRotations;
        var firstLocals = skeleton.LocalFromWorld(frames[0].GlobalRotations, Vector3.Zero).LocalRotations;
        var lastLocals = skeleton.LocalFromWorld(frames[count - 1].GlobalRotations, Vector3.Zero).LocalRotations;

        var startDelta = new Quaternion[jointCount];
        var endDelta = new Quaternion[jointCount];
        for (var joint = 0; joint < jointCount; joint++)
        {
            startDelta[joint] = QuaternionMath.Multiply(QuaternionMath.Conjugate(firstLocals[joint]), startLocals[joint]);
            endDelta[joint] = QuaternionMath.Multiply(QuaternionMath.Conjugate(lastLocals[joint]), endLocals[joint]);
        }

        var startRootDelta = QuaternionMath.Multiply(QuaternionMath.Conjugate(frames[0].GlobalRotations[root]), startGuide.GlobalRotations[root]);
        var endRootDelta = QuaternionMath.Multiply(QuaternionMath.Conjugate(frames[count - 1].GlobalRotations[root]), endGuide.GlobalRotations[root]);
        var startPositionDelta = startGuide.Positions[root] - frames[0].Positions[root];
        var endPositionDelta = endGuide.Positions[root] - frames[count - 1].Positions[root];

        var corrected = new SomaPose[count];
        for (var frame = 0; frame < count; frame++)
        {
            var endWeight = (float)frame / (count - 1);
            var startWeight = 1f - endWeight;
            var frameLocals = skeleton.LocalFromWorld(frames[frame].GlobalRotations, Vector3.Zero).LocalRotations;
            var world = new Quaternion[jointCount];
            var positions = new Vector3[jointCount];
            world[root] = QuaternionMath.Multiply(
                QuaternionMath.Multiply(frames[frame].GlobalRotations[root], QuaternionMath.Slerp(Quaternion.Identity, startRootDelta, startWeight)),
                QuaternionMath.Slerp(Quaternion.Identity, endRootDelta, endWeight));
            positions[root] = frames[frame].Positions[root] + startPositionDelta * startWeight + endPositionDelta * endWeight;
            for (var joint = 0; joint < jointCount; joint++)
            {
                if (joint == root)
                {
                    continue;
                }

                var local = QuaternionMath.Multiply(
                    QuaternionMath.Multiply(frameLocals[joint], QuaternionMath.Slerp(Quaternion.Identity, startDelta[joint], startWeight)),
                    QuaternionMath.Slerp(Quaternion.Identity, endDelta[joint], endWeight));
                var parent = skeleton.ParentOf(joint);
                world[joint] = QuaternionMath.Multiply(world[parent], local);
                positions[joint] = positions[parent] + QuaternionMath.Rotate(skeleton.RestLocalPosition(joint), world[parent]);
            }

            corrected[frame] = new SomaPose(positions, world);
        }

        return corrected;
    }

    private static bool IsFiniteGuide(SomaPose pose)
    {
        for (var i = 0; i < SomaPose.JointCount; i++)
        {
            var p = pose.Positions[i];
            if (!float.IsFinite(p.X) || !float.IsFinite(p.Y) || !float.IsFinite(p.Z))
            {
                return false;
            }

            var q = pose.GlobalRotations[i];
            if (!float.IsFinite(q.X) || !float.IsFinite(q.Y) || !float.IsFinite(q.Z) || !float.IsFinite(q.W)
                || q.LengthSquared() <= 1e-12f)
            {
                return false;
            }
        }

        return true;
    }
}
