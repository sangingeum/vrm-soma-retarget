using System.Numerics;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Soma;
using VrmSomaRetarget.Vrm;

namespace VrmSomaRetarget.Retarget;

/// <summary>
/// Per-character retargeting profile that binds a character's canonical <see cref="Skeleton"/>,
/// caches its rest pose once, stores its <see cref="CharacterRetargetConfig"/>, and provides a
/// lightweight named clip registry (the seam for an external Animation Library).
/// </summary>
public sealed class CharacterRetargetProfile
{
    private static readonly HumanoidJoint[] RequiredHumanoidBones =
    {
        HumanoidJoint.Hips,
        HumanoidJoint.Spine,
        HumanoidJoint.Head,
        HumanoidJoint.LeftUpperArm,
        HumanoidJoint.LeftLowerArm,
        HumanoidJoint.LeftHand,
        HumanoidJoint.RightUpperArm,
        HumanoidJoint.RightLowerArm,
        HumanoidJoint.RightHand,
        HumanoidJoint.LeftUpperLeg,
        HumanoidJoint.LeftLowerLeg,
        HumanoidJoint.LeftFoot,
        HumanoidJoint.RightUpperLeg,
        HumanoidJoint.RightLowerLeg,
        HumanoidJoint.RightFoot,
    };

    private readonly Vector3[] _restLocalPositions;
    private readonly Quaternion[] _restLocalRotations;
    private readonly Dictionary<string, RuntimeClipPlayer> _clips = new(StringComparer.Ordinal);

    /// <summary>
    /// Creates a character profile for <paramref name="skeleton"/>, caching its rest pose and
    /// proportion metrics once for reuse across all clips and frames.
    /// </summary>
    public CharacterRetargetProfile(
        string characterId,
        Skeleton skeleton,
        CharacterRetargetConfig? config = null)
    {
        if (string.IsNullOrWhiteSpace(characterId))
        {
            throw new ArgumentException("Character ID must be non-empty.", nameof(characterId));
        }

        Guard.NotNull(skeleton);

        CharacterId = characterId;
        Skeleton = skeleton;
        Config = config ?? CharacterRetargetConfig.Default;
        CachedRestPose = skeleton.RestPose();

        var count = skeleton.Count;
        _restLocalPositions = new Vector3[count];
        _restLocalRotations = new Quaternion[count];
        for (var i = 0; i < count; i++)
        {
            _restLocalPositions[i] = skeleton.RestLocalPosition(i);
            _restLocalRotations[i] = skeleton.RestLocalRotation(i);
        }

        HeightMetres = skeleton.Definition.Height;
        HipHeightMetres = skeleton.HipHeight;
        var somaHip = SomaAdapter.Skeleton.HipHeight;
        SomaRootScale = somaHip > 0f && HipHeightMetres > 0f ? HipHeightMetres / somaHip : 0f;
    }

    /// <summary>
    /// Creates a <see cref="CharacterRetargetProfile"/> directly from a valid <see cref="VrmModel"/>
    /// loaded by <see cref="VrmAdapter"/>.
    /// </summary>
    public static CharacterRetargetProfile FromVrmModel(
        VrmModel model,
        string? characterId = null,
        CharacterRetargetConfig? config = null)
    {
        Guard.NotNull(model);
        if (!model.IsValid || model.Skeleton is null)
        {
            throw new ArgumentException(
                "VrmModel is not valid: " + string.Join("; ", model.Diagnostics),
                nameof(model));
        }

        var id = string.IsNullOrWhiteSpace(characterId)
            ? model.Skeleton.Definition.Name
            : characterId;
        return new CharacterRetargetProfile(id, model.Skeleton, config);
    }

    /// <summary>Stable identifier for this character profile.</summary>
    public string CharacterId { get; }

    /// <summary>Canonical target skeleton bound to this character.</summary>
    public Skeleton Skeleton { get; }

    /// <summary>Default per-character retarget configuration applied to clips played on this profile.</summary>
    public CharacterRetargetConfig Config { get; }

    /// <summary>
    /// Optional runtime diagnostics collector. When set, clip transfer diagnostics from
    /// <see cref="CreatePlayer(SomaClip, CharacterRetargetConfig?)"/> / <see cref="RegisterClip(string, SomaClip, CharacterRetargetConfig?)"/>
    /// are forwarded automatically, and <see cref="CreateCrossfader"/> inherits the collector.
    /// </summary>
    public RuntimeDiagnosticsCollector? Diagnostics { get; set; }

    /// <summary>Cached canonical rest pose computed once at profile creation.</summary>
    public Pose CachedRestPose { get; }

    /// <summary>Character height in metres from the canonical skeleton definition.</summary>
    public float HeightMetres { get; }

    /// <summary>Character rest hips height above ground in metres.</summary>
    public float HipHeightMetres { get; }

    /// <summary>Target-to-SOMA hip height ratio (<c>HipHeightMetres / SomaAdapter.Skeleton.HipHeight</c>).</summary>
    public float SomaRootScale { get; }

    /// <summary>Cached per-joint rest local positions in metres.</summary>
    public IReadOnlyList<Vector3> RestLocalPositions => _restLocalPositions;

    /// <summary>Cached per-joint rest local rotations.</summary>
    public IReadOnlyList<Quaternion> RestLocalRotations => _restLocalRotations;

    /// <summary>Cached per-joint rest world positions in metres.</summary>
    public IReadOnlyList<Vector3> RestWorldPositions => Skeleton.RestPositions;

    /// <summary>Cached per-joint rest world rotations.</summary>
    public IReadOnlyList<Quaternion> RestWorldRotations => Skeleton.RestWorldRotations;

    /// <summary>Identifiers of all clips currently registered on this profile's clip registry.</summary>
    public IReadOnlyCollection<string> RegisteredClipIds => _clips.Keys;

    /// <summary>
    /// Checks this profile's canonical <see cref="Skeleton"/> for missing required humanoid bones
    /// and reports each missing bone once under <see cref="DiagnosticCodes.RuntimeMissingBone"/>
    /// to <paramref name="diagnostics"/>. Returns the number of missing-bone diagnostics reported.
    /// </summary>
    public int ValidateSkeleton(RuntimeDiagnosticsCollector diagnostics)
    {
        Guard.NotNull(diagnostics);
        var reported = 0;
        var context = $"character profile '{CharacterId}'";
        for (var i = 0; i < RequiredHumanoidBones.Length; i++)
        {
            var joint = RequiredHumanoidBones[i];
            if (Skeleton.IndexOf(joint) < 0 && diagnostics.ReportMissingBone(joint, context))
            {
                reported++;
            }
        }

        return reported;
    }

    /// <summary>Allocates a reusable <see cref="RuntimePoseBuffer"/> sized for this character's skeleton.</summary>
    public RuntimePoseBuffer CreatePoseBuffer() => new(Skeleton);

    /// <summary>Allocates a <see cref="RuntimeClipCrossfader"/> bound to this character's skeleton and collector.</summary>
    public RuntimeClipCrossfader CreateCrossfader() => new(Skeleton) { Diagnostics = Diagnostics };

    /// <summary>
    /// Retargets a 30-joint <see cref="SomaClip"/> onto this character using <see cref="Config"/>
    /// (or <paramref name="configOverride"/>) and returns a ready-to-sample <see cref="RuntimeClipPlayer"/>.
    /// </summary>
    public RuntimeClipPlayer CreatePlayer(SomaClip clip, CharacterRetargetConfig? configOverride = null)
    {
        Guard.NotNull(clip);
        var cfg = configOverride ?? Config;
        var effectiveClip = ApplyRestReferenceOverride(clip, cfg);
        var transfer = cfg.UseSoma77Expansion
            ? TransferClip.TransferExpanded(effectiveClip, Skeleton, cfg.ContactIk, cfg.HandContactIk, cfg.JointLimits, cfg.MotionSmoothing, cfg.ContactBlend, cfg.BodyOrientation, cfg.CollisionAwareness)
            : TransferClip.Transfer(effectiveClip, Skeleton, cfg.ContactIk, cfg.HandContactIk, cfg.JointLimits, cfg.MotionSmoothing, cfg.ContactBlend, cfg.BodyOrientation, cfg.CollisionAwareness);
        var player = RuntimeClipPlayer.FromTransferResult(ApplyRootMotionPolicy(transfer, cfg));
        if (Diagnostics is not null)
        {
            player.ReportTransferDiagnostics(Diagnostics);
        }

        return player;
    }

    /// <summary>
    /// Retargets a native 77-joint <see cref="Soma77Clip"/> onto this character using <see cref="Config"/>
    /// (or <paramref name="configOverride"/>) and returns a ready-to-sample <see cref="RuntimeClipPlayer"/>.
    /// </summary>
    public RuntimeClipPlayer CreatePlayer(Soma77Clip clip, CharacterRetargetConfig? configOverride = null)
    {
        Guard.NotNull(clip);
        var cfg = configOverride ?? Config;
        var transfer = TransferClip.Transfer(clip, Skeleton, cfg.ContactIk, cfg.HandContactIk, cfg.JointLimits, cfg.MotionSmoothing, cfg.ContactBlend, cfg.BodyOrientation, cfg.CollisionAwareness);
        var player = RuntimeClipPlayer.FromTransferResult(ApplyRootMotionPolicy(transfer, cfg));
        if (Diagnostics is not null)
        {
            player.ReportTransferDiagnostics(Diagnostics);
        }

        return player;
    }

    /// <summary>Retargets and registers a 30-joint <see cref="SomaClip"/> in this profile's clip registry.</summary>
    public RuntimeClipPlayer RegisterClip(string clipId, SomaClip clip, CharacterRetargetConfig? configOverride = null)
    {
        ValidateClipId(clipId);
        var player = CreatePlayer(clip, configOverride);
        _clips[clipId] = player;
        return player;
    }

    /// <summary>Retargets and registers a native 77-joint <see cref="Soma77Clip"/> in this profile's clip registry.</summary>
    public RuntimeClipPlayer RegisterClip(string clipId, Soma77Clip clip, CharacterRetargetConfig? configOverride = null)
    {
        ValidateClipId(clipId);
        var player = CreatePlayer(clip, configOverride);
        _clips[clipId] = player;
        return player;
    }

    /// <summary>Registers an imported <see cref="VrmaClip"/> in this profile's clip registry.</summary>
    public RuntimeClipPlayer RegisterClip(string clipId, VrmaClip vrmaClip)
    {
        ValidateClipId(clipId);
        var player = RuntimeClipPlayer.FromVrmaClip(vrmaClip);
        if (Diagnostics is not null)
        {
            player.ReportTransferDiagnostics(Diagnostics);
        }

        _clips[clipId] = player;
        return player;
    }

    /// <summary>Looks up a previously registered clip player by <paramref name="clipId"/>.</summary>
    public bool TryGetClip(string clipId, out RuntimeClipPlayer? player)
    {
        if (string.IsNullOrEmpty(clipId))
        {
            player = null;
            return false;
        }

        return _clips.TryGetValue(clipId, out player);
    }

    /// <summary>Removes a clip from this profile's registry. Returns true if it was present.</summary>
    public bool RemoveClip(string clipId)
        => !string.IsNullOrEmpty(clipId) && _clips.Remove(clipId);

    /// <summary>Clears all clips registered on this profile.</summary>
    public void ClearClips() => _clips.Clear();

    internal void SetRegisteredPlayer(string clipId, RuntimeClipPlayer player)
    {
        ValidateClipId(clipId);
        _clips[clipId] = player;
    }

    internal static SomaClip ApplyRestReferenceOverride(SomaClip clip, CharacterRetargetConfig cfg)
    {
        if (cfg.RestReferenceOverride is null || cfg.RestReferenceOverride.Value == clip.RestReference)
        {
            return clip;
        }

        return new SomaClip(
            clip.Name,
            clip.Fps,
            clip.Frames,
            clip.ContactLabelsPerFrame,
            clip.Phases,
            clip.Captures,
            clip.RotationConvention,
            cfg.RestReferenceOverride.Value);
    }

    internal TransferClipResult ApplyRootMotionPolicy(TransferClipResult transfer, CharacterRetargetConfig cfg)
    {
        if (cfg.ApplyRootMotion)
        {
            return transfer;
        }

        var restRoot = Skeleton.RestPosition(Skeleton.RootIndex);
        var lockedPoses = new Pose[transfer.Poses.Count];
        for (var i = 0; i < transfer.Poses.Count; i++)
        {
            var p = transfer.Poses[i];
            var lockedRoot = new Vector3(restRoot.X, p.RootTranslation.Y, restRoot.Z);
            var rotations = new Quaternion[p.LocalRotations.Length];
            Array.Copy(p.LocalRotations, rotations, rotations.Length);
            var lockedPose = new Pose(rotations, lockedRoot);
            lockedPoses[i] = new Pose(rotations, lockedRoot, Skeleton.JointPositions(lockedPose));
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

    private static void ValidateClipId(string clipId)
    {
        if (string.IsNullOrWhiteSpace(clipId))
        {
            throw new ArgumentException("Clip ID must be non-empty.", nameof(clipId));
        }
    }
}
