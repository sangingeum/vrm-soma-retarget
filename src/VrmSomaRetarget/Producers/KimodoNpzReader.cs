using System.Numerics;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Soma;

namespace VrmSomaRetarget.Producers;

/// <summary>
/// The outcome of reading a Kimodo NPZ file: the <see cref="SomaClip"/> (null when an error
/// diagnostic was raised), the diagnostics and the layout facts of the file.
/// </summary>
public sealed class KimodoNpzResult
{
    internal KimodoNpzResult(
        SomaClip? clip,
        IReadOnlyList<Diagnostic> diagnostics,
        int sourceJointCount,
        int mappedJointCount,
        int frameCount,
        bool hasContacts,
        Soma77Clip? clip77 = null)
    {
        Clip = clip;
        Clip77 = clip77;
        Diagnostics = diagnostics;
        SourceJointCount = sourceJointCount;
        MappedJointCount = mappedJointCount;
        FrameCount = frameCount;
        HasContacts = hasContacts;
    }

    /// <summary>
    /// The clip at the requested frame rate with the T-pose-relative rotation convention and the
    /// producer T-pose rest reference, or null when an error diagnostic was raised.
    /// </summary>
    public SomaClip? Clip { get; }

    /// <summary>
    /// The full 77-joint SOMA clip when the file carried a 77-joint <c>somaskel77</c> layout and
    /// no error diagnostic was raised, or null for an older 30-joint file or an invalid read.
    /// </summary>
    public Soma77Clip? Clip77 { get; }

    /// <summary>True when a clip was produced and no error diagnostic was raised.</summary>
    public bool IsValid => Clip is not null && Diagnostics.All(d => d.Severity != DiagnosticSeverity.Error);

    /// <summary>Diagnostics raised while reading the file.</summary>
    public IReadOnlyList<Diagnostic> Diagnostics { get; }

    /// <summary>Joints in the file's skeleton layout: 77 (<c>somaskel77</c>) or 30 (the older model order).</summary>
    public int SourceJointCount { get; }

    /// <summary>SOMA model joints the file provided: 30 when valid.</summary>
    public int MappedJointCount { get; }

    /// <summary>Frames in the file (0 when invalid).</summary>
    public int FrameCount { get; }

    /// <summary>Whether the file carried foot-contact labels that became <c>ContactLabelsPerFrame</c>.</summary>
    public bool HasContacts { get; }
}

/// <summary>
/// Reads a Kimodo SOMA motion NPZ file into a <see cref="SomaClip"/>: the 30-joint SOMA subset
/// of the 77-joint <c>somaskel77</c> export layout taken by joint name (or, for an older
/// 30-joint file, the model order), the root position from <c>posed_joints</c>, the joint
/// positions from forward kinematics, and the <c>foot_contacts</c> labels.
/// </summary>
/// <remarks>
/// <para>
/// Kimodo's NPZ format (<c>kimodo/docs/source/user_guide/output_formats.md</c>, Apache-2.0) is a
/// zip of <c>.npy</c> arrays: <c>posed_joints</c> <c>[T, J, 3]</c> (global joint positions,
/// <c>[t, 0]</c> is the hips), <c>global_rot_mats</c> <c>[T, J, 3, 3]</c>, <c>local_rot_mats</c>
/// <c>[T, J, 3, 3]</c>, <c>foot_contacts</c> <c>[T, 4]</c> (or <c>[T, 6]</c> for the 77-joint
/// export: left heel, left toe, left toe end, right heel, right toe, right toe end), and the
/// optional <c>smooth_root_pos</c>, <c>root_positions</c> and <c>global_root_heading</c>.
/// <c>J</c> is 77 for SOMA exports on the full <c>somaskel77</c> skeleton (what Kimodo writes
/// today) or 30 for older SOMA files in the model's own order.
/// </para>
/// <para>
/// The rotations are <b>relative to the T-pose</b>: <c>global_rot_mats</c> is the world delta
/// <c>Δ</c> (rest = identity matrices, <c>W_m = Δ O</c>; see
/// <see cref="SomaRotationConvention.TposeRelative"/> and MATH §3.4). The clip is therefore built
/// with <see cref="SomaRotationConvention.TposeRelative"/> and the producer T-pose rest reference
/// (<see cref="SomaRestReference.ProducerTpose"/>), so an all-identity file decodes to the rest
/// T-pose. <c>local_rot_mats</c>, <c>smooth_root_pos</c> and <c>global_root_heading</c> are not
/// needed and are not read.
/// </para>
/// <para>
/// <b>The SOMA-30 subset.</b> Kimodo's 77-joint export is built from the 30-joint motion by
/// copying each of the 30 local rotations into the same-named 77-joint slot and running forward
/// kinematics on the 77-joint tree (<c>SOMASkeleton30.output_to_SOMASkeleton77</c>), so the
/// inverse is the same rule as <c>from_SOMASkeleton77</c>: take the <em>local</em> rotation of
/// each of the 30 named joints in the 77-joint tree and compose it on the 30-joint SOMA tree.
/// For the 26 joints whose parent is the same in both trees the global rotation equals the
/// named <c>global_rot_mats</c> entry. The four hand end markers
/// (<c>LeftHandThumbEnd</c>, <c>LeftHandMiddleEnd</c>, <c>RightHandThumbEnd</c>,
/// <c>RightHandMiddleEnd</c>) are children of the hand in the 30-joint tree but of the finger
/// chain (<c>LeftHandThumb3</c>, <c>LeftHandMiddle4</c>, …) in the 77-joint tree; composing
/// their local rotation under the hand keeps the collapsed-tree convention of
/// <see cref="SomaAdapter"/> (MATH §10.3), and the relaxed finger chain does not leak into
/// the 30-joint rotations. Frame positions are forward kinematics of the 30-joint tree; the
/// 77-joint export's <c>posed_joints</c> of the end markers carry the curled finger-chain
/// positions, which the collapsed tree does not represent.
/// </para>
/// <para>
/// Reading is total: a malformed archive, a missing array, a wrong shape, an unexpected joint
/// count or a non-finite value is an error diagnostic and an invalid result, never an
/// exception. A <c>foot_contacts</c> array whose shape is neither <c>(T, 4)</c> nor
/// <c>(T, 6)</c> is a warning and the clip carries no contact labels.
/// </para>
/// </remarks>
public static class KimodoNpzReader
{
    /// <summary>The rotation array read: T-pose-relative global rotation matrices.</summary>
    public const string GlobalRotationsArray = "global_rot_mats";

    /// <summary>The posed joint positions array read: <c>[t, 0]</c> is the root position.</summary>
    public const string PosedJointsArray = "posed_joints";

    /// <summary>The root trajectory array read when <see cref="PosedJointsArray"/> is absent.</summary>
    public const string RootPositionsArray = "root_positions";

    /// <summary>The foot-contact label array read.</summary>
    public const string FootContactsArray = "foot_contacts";

    /// <summary>The local rotation array of the format (present in a Kimodo file; not read).</summary>
    public const string LocalRotationsArray = "local_rot_mats";

    /// <summary>The SOMA frame rate, Hz: Kimodo SOMA motions are sampled at 30 Hz.</summary>
    public const float DefaultFrameRate = SomaAdapter.SampleRateHz;

    private const float OrthonormalTolerance = 1e-3f;

    /// <summary>Reads a Kimodo NPZ file from disk; the clip name is the file name without extension.</summary>
    public static KimodoNpzResult ReadFile(string path, float fps = DefaultFrameRate)
    {
        Guard.NotNull(path);
        return Read(File.ReadAllBytes(path), Path.GetFileNameWithoutExtension(path), fps);
    }

    /// <summary>Reads a Kimodo NPZ from its bytes. Never throws on file content.</summary>
    public static KimodoNpzResult Read(byte[] npzBytes, string? name = null, float fps = DefaultFrameRate)
    {
        Guard.NotNull(npzBytes);
        if (!(fps > 0f) || !float.IsFinite(fps))
        {
            throw new ArgumentOutOfRangeException(nameof(fps), fps, "The frame rate must be a positive finite number.");
        }

        var diagnostics = new List<Diagnostic>();
        var archive = NpzArchive.Read(npzBytes, name);
        diagnostics.AddRange(archive.Diagnostics);
        var subject = name is null ? "The Kimodo NPZ" : $"The Kimodo NPZ {name}";
        if (!archive.IsValid)
        {
            return new KimodoNpzResult(null, diagnostics, 0, 0, 0, false);
        }

        // The rotations: [T, J, 3, 3] float32.
        if (!archive.TryGet(GlobalRotationsArray, out var rotationsArray))
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.KimodoMissingArray,
                DiagnosticSeverity.Error,
                $"{subject} has no {GlobalRotationsArray} array (arrays: {describeArrays(archive)})."));
            return new KimodoNpzResult(null, diagnostics, 0, 0, 0, false);
        }

        if (rotationsArray.Shape.Length != 4 || rotationsArray.Shape[2] != 3 || rotationsArray.Shape[3] != 3)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.KimodoArrayShape,
                DiagnosticSeverity.Error,
                $"{subject}: {GlobalRotationsArray} has shape ({string.Join(", ", rotationsArray.Shape)}); expected [T, J, 3, 3]."));
            return new KimodoNpzResult(null, diagnostics, 0, 0, 0, false);
        }

        var frameCount = rotationsArray.Shape[0];
        var sourceJointCount = rotationsArray.Shape[1];
        if (frameCount < 1)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.KimodoArrayShape,
                DiagnosticSeverity.Error,
                $"{subject}: {GlobalRotationsArray} has no frames."));
            return new KimodoNpzResult(null, diagnostics, sourceJointCount, 0, 0, false);
        }

        int[] sourceIndices;
        if (sourceJointCount == KimodoSkeleton.Somaskel77JointCount)
        {
            if (KimodoSkeleton.MissingFromSomaskel77.Count > 0)
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.KimodoJointLayout,
                    DiagnosticSeverity.Error,
                    $"{subject}: the SOMA joint {string.Join(", ", KimodoSkeleton.MissingFromSomaskel77)} is not in the somaskel77 layout."));
                return new KimodoNpzResult(null, diagnostics, sourceJointCount, 0, frameCount, false);
            }

            sourceIndices = KimodoSkeleton.Somaskel30Indices.ToArray();
        }
        else if (sourceJointCount == SomaPose.JointCount)
        {
            sourceIndices = new int[SomaPose.JointCount];
            for (var joint = 0; joint < sourceIndices.Length; joint++)
            {
                sourceIndices[joint] = joint;
            }
        }
        else
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.KimodoJointLayout,
                DiagnosticSeverity.Error,
                $"{subject}: {GlobalRotationsArray} has {sourceJointCount} joints; expected {KimodoSkeleton.Somaskel77JointCount} (somaskel77) or {SomaPose.JointCount} (the older model order)."));
            return new KimodoNpzResult(null, diagnostics, sourceJointCount, 0, frameCount, false);
        }

        // The root trajectory: posed_joints [T, J, 3] (and the SOMA joint positions), or root_positions [T, 3].
        float[]? posedJoints = null;
        float[]? rootPositions = null;
        if (archive.TryGet(PosedJointsArray, out var posedArray))
        {
            if (posedArray.Shape.Length != 3 || posedArray.Shape[0] != frameCount || posedArray.Shape[1] != sourceJointCount || posedArray.Shape[2] != 3)
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.KimodoArrayShape,
                    DiagnosticSeverity.Error,
                    $"{subject}: {PosedJointsArray} has shape ({string.Join(", ", posedArray.Shape)}); expected [{frameCount}, {sourceJointCount}, 3]."));
                return new KimodoNpzResult(null, diagnostics, sourceJointCount, SomaPose.JointCount, frameCount, false);
            }

            posedJoints = posedArray.AsFloat32();
        }
        else if (archive.TryGet(RootPositionsArray, out var rootArray))
        {
            if (rootArray.Shape.Length != 2 || rootArray.Shape[0] != frameCount || rootArray.Shape[1] != 3)
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.KimodoArrayShape,
                    DiagnosticSeverity.Error,
                    $"{subject}: {RootPositionsArray} has shape ({string.Join(", ", rootArray.Shape)}); expected [{frameCount}, 3]."));
                return new KimodoNpzResult(null, diagnostics, sourceJointCount, SomaPose.JointCount, frameCount, false);
            }

            rootPositions = rootArray.AsFloat32();
        }
        else
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.KimodoMissingArray,
                DiagnosticSeverity.Error,
                $"{subject} has neither {PosedJointsArray} nor {RootPositionsArray}; the root position is unknown (arrays: {describeArrays(archive)})."));
            return new KimodoNpzResult(null, diagnostics, sourceJointCount, SomaPose.JointCount, frameCount, false);
        }

        // The contacts: [T, 4] in the documented order, or [T, 6] in the 77-joint export order.
        bool[]? contacts = null;
        var contactColumns = 0;
        if (archive.TryGet(FootContactsArray, out var contactsArray))
        {
            var columns = contactsArray.Shape.Length == 2 ? contactsArray.Shape[1] : 0;
            if (contactsArray.Shape.Length == 2 && contactsArray.Shape[0] == frameCount && (columns == 4 || columns == 6))
            {
                contacts = contactsArray.AsBool();
                contactColumns = columns;
            }
            else
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.KimodoContactsUnsupported,
                    DiagnosticSeverity.Warning,
                    $"{subject}: {FootContactsArray} has shape ({string.Join(", ", contactsArray.Shape)}); expected [{frameCount}, 4] or [{frameCount}, 6]. The clip carries no contact labels."));
            }
        }

        var matrix = rotationsArray.AsFloat32();
        var skeleton = SomaAdapter.Skeleton;
        var modelParents = new int[SomaPose.JointCount];
        for (var joint = 0; joint < SomaPose.JointCount; joint++)
        {
            modelParents[joint] = skeleton.ParentOf(joint);
        }

        // The source tree's parents: the 77-joint Kimodo hierarchy, or for an older 30-joint
        // file the SOMA model tree itself.
        var sourceParents = sourceJointCount == KimodoSkeleton.Somaskel77JointCount
            ? KimodoSkeleton.Somaskel77ParentIndices
            : (IReadOnlyList<int>)modelParents;

        var isSomaskel77 = sourceJointCount == KimodoSkeleton.Somaskel77JointCount;
        var frames = new SomaPose[frameCount];
        var frames77 = isSomaskel77 ? new Soma77Pose[frameCount] : null;
        IReadOnlyCollection<HumanoidJoint>?[]? labels = contacts is null ? null : new IReadOnlyCollection<HumanoidJoint>?[frameCount];
        bool[]?[]? contacts6 = isSomaskel77 && contacts is not null ? new bool[]?[frameCount] : null;
        var nonFiniteFrame = -1;
        var worstOrthonormalDeviation = 0f;
        var offCount = 0;

        for (var frame = 0; frame < frameCount; frame++)
        {
            // Read every source rotation of the frame: the selected joints and, for the finger
            // end markers, their finger-chain parents in the 77-joint tree.
            var sourceWorld = new Quaternion[sourceJointCount];
            for (var joint = 0; joint < sourceJointCount; joint++)
            {
                var offset = (frame * sourceJointCount + joint) * 9;
                var finite = true;
                for (var value = 0; value < 9; value++)
                {
                    if (!float.IsFinite(matrix[offset + value]))
                    {
                        finite = false;
                    }
                }

                if (!finite)
                {
                    if (nonFiniteFrame < 0)
                    {
                        nonFiniteFrame = frame;
                    }

                    sourceWorld[joint] = Quaternion.Identity;
                    continue;
                }

                var m = new Mat3(
                    matrix[offset], matrix[offset + 1], matrix[offset + 2],
                    matrix[offset + 3], matrix[offset + 4], matrix[offset + 5],
                    matrix[offset + 6], matrix[offset + 7], matrix[offset + 8]);
                var deviation = OrthonormalDeviation(m);
                if (deviation > OrthonormalTolerance)
                {
                    offCount++;
                    worstOrthonormalDeviation = MathF.Max(worstOrthonormalDeviation, deviation);
                }

                sourceWorld[joint] = m.ToQuaternion();
            }

            // The SOMA-30 subset, the way Kimodo's from_SOMASkeleton77 takes it: each named
            // joint's local rotation in the source tree is composed on the 30-joint tree. For
            // the 26 joints whose parent is the same in both trees the global rotation equals
            // the named source rotation. The four hand end markers sit under their finger chains
            // in the 77-joint tree, so their local rotation is applied under the hand in the
            // 30-joint tree; the relaxed finger chain does not leak into the collapsed tree.
            var world = new Quaternion[SomaPose.JointCount];
            for (var joint = 0; joint < SomaPose.JointCount; joint++)
            {
                var source = sourceIndices[joint];
                var parent = sourceParents[source];
                var local = parent < 0
                    ? sourceWorld[source]
                    : QuaternionMath.Multiply(QuaternionMath.Conjugate(sourceWorld[parent]), sourceWorld[source]);
                var modelParent = modelParents[joint];
                world[joint] = modelParent < 0 ? local : QuaternionMath.Multiply(world[modelParent], local);
            }

            Vector3 root;
            if (posedJoints is not null)
            {
                var rootOffset = frame * sourceJointCount * 3;
                root = new Vector3(posedJoints[rootOffset], posedJoints[rootOffset + 1], posedJoints[rootOffset + 2]);
            }
            else
            {
                root = new Vector3(rootPositions![frame * 3], rootPositions![frame * 3 + 1], rootPositions![frame * 3 + 2]);
            }

            if (!float.IsFinite(root.X) || !float.IsFinite(root.Y) || !float.IsFinite(root.Z))
            {
                if (nonFiniteFrame < 0)
                {
                    nonFiniteFrame = frame;
                }
            }

            // Positions are forward kinematics of the pose: the absolute world orientations are
            // Delta * O (MATH section 3.4). The 77-joint export's posed_joints carry the
            // finger-chain end-marker positions; those are not representable in the collapsed
            // 30-joint tree (MATH section 10.3).
            var absolute = new Quaternion[SomaPose.JointCount];
            for (var joint = 0; joint < SomaPose.JointCount; joint++)
            {
                absolute[joint] = QuaternionMath.Multiply(world[joint], skeleton.RestWorldRotation(joint));
            }

            var localPose = skeleton.LocalFromWorld(absolute, root);
            var positions = skeleton.JointPositions(localPose);
            frames[frame] = new SomaPose(positions, world);

            if (frames77 is not null)
            {
                var local77 = new Quaternion[KimodoSkeleton.Somaskel77JointCount];
                for (var j = 0; j < local77.Length; j++)
                {
                    var p77 = KimodoSkeleton.Somaskel77ParentIndices[j];
                    local77[j] = p77 < 0
                        ? sourceWorld[j]
                        : QuaternionMath.Multiply(QuaternionMath.Conjugate(sourceWorld[p77]), sourceWorld[j]);
                }

                frames77[frame] = Soma77Adapter.ForwardKinematics(local77, root);
            }

            if (labels is not null)
            {
                var planted = new List<HumanoidJoint>(4);
                for (var contact = 0; contact < 4; contact++)
                {
                    var column = contactColumns == 6 ? ContactColumnOf6(contact) : contact;
                    if (contacts![frame * contactColumns + column])
                    {
                        planted.Add(SomaAdapterContactJoints[contact]);
                    }
                }

                labels[frame] = planted;
                if (contacts6 is not null)
                {
                    if (contactColumns == 6)
                    {
                        var row = new bool[6];
                        for (var c = 0; c < 6; c++)
                        {
                            row[c] = contacts![frame * 6 + c];
                        }

                        contacts6[frame] = row;
                    }
                    else
                    {
                        contacts6[frame] = Soma77Adapter.ExpandFootContacts(planted);
                    }
                }
            }
        }

        if (nonFiniteFrame >= 0)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.KimodoNonFinite,
                DiagnosticSeverity.Error,
                $"{subject}: frame {nonFiniteFrame} contains a non-finite rotation or joint position; no clip was produced."));
            return new KimodoNpzResult(null, diagnostics, sourceJointCount, SomaPose.JointCount, frameCount, contacts is not null);
        }

        if (offCount > 0)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.KimodoRotationNotOrthonormal,
                DiagnosticSeverity.Warning,
                $"{subject}: {offCount} rotation matrices of {GlobalRotationsArray} are more than {OrthonormalTolerance:0.###} from a proper rotation (worst deviation {worstOrthonormalDeviation:0.####}); the nearest quaternion was used."));
        }

        var clip = new SomaClip(
            name,
            fps,
            frames,
            labels,
            rotationConvention: SomaRotationConvention.TposeRelative,
            restReference: SomaRestReference.ProducerTpose);
        var clip77 = frames77 is null
            ? null
            : new Soma77Clip(
                name,
                fps,
                frames77,
                labels,
                contacts6,
                restReference: SomaRestReference.ProducerTpose,
                sourceClip: clip);
        return new KimodoNpzResult(clip, diagnostics, sourceJointCount, SomaPose.JointCount, frameCount, contacts is not null, clip77);
    }
    private static readonly HumanoidJoint[] SomaAdapterContactJoints =
    {
        HumanoidJoint.LeftFoot,
        HumanoidJoint.LeftToes,
        HumanoidJoint.RightFoot,
        HumanoidJoint.RightToes,
    };

    // The 77-joint export writes six contact columns: left heel, left toe, left toe end, right
    // heel, right toe, right toe end. The four SOMA contact joints are columns 0, 1, 3 and 4.
    private static int ContactColumnOf6(int contact) => contact switch
    {
        0 => 0,
        1 => 1,
        2 => 3,
        _ => 4,
    };

    private static string describeArrays(NpzArchive archive) => archive.Names.Count == 0 ? "none" : string.Join(", ", archive.Names);

    private static float OrthonormalDeviation(Mat3 m)
    {
        var c0 = m.Column0;
        var c1 = m.Column1;
        var c2 = m.Column2;
        var deviation = MathF.Max(
            MathF.Max(MathF.Abs(c0.Length() - 1f), MathF.Abs(c1.Length() - 1f)),
            MathF.Abs(c2.Length() - 1f));
        deviation = MathF.Max(deviation, MathF.Max(MathF.Abs(Vector3.Dot(c0, c1)), MathF.Max(MathF.Abs(Vector3.Dot(c0, c2)), MathF.Abs(Vector3.Dot(c1, c2)))));
        return MathF.Max(deviation, MathF.Abs(m.Determinant - 1f));
    }
}
