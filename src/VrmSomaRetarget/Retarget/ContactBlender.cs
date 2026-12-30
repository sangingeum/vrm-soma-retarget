using System.Numerics;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Soma;

namespace VrmSomaRetarget.Retarget;

/// <summary>
/// Deterministic contact-aware constraint blender that blends a contact-resolved pose or clip
/// (from <see cref="FootContactSolver"/>, <see cref="HandContactSolver"/>, two-hand constraints,
/// or any external contact solver) over the raw retargeted pose using time-varying per-chain
/// weights and smooth onset/release ramps.
/// </summary>
public static class ContactBlender
{
    private const float AutoDetectRotationThresholdDegrees = 1e-3f;
    private const float AutoDetectRootThresholdMetres = 1e-5f;

    /// <summary>
    /// Evaluates the shaping curve <paramref name="curve"/> at normalized progress
    /// <paramref name="t"/> (clamped to <c>[0, 1]</c>).
    /// </summary>
    public static float EvaluateCurve(float t, ContactBlendCurve curve = ContactBlendCurve.SmoothStep)
    {
        if (!float.IsFinite(t))
        {
            throw new ArgumentOutOfRangeException(nameof(t), t, "Progress must be finite.");
        }

        var u = t <= 0f ? 0f : (t >= 1f ? 1f : t);
        return curve switch
        {
            ContactBlendCurve.Linear => u,
            ContactBlendCurve.SmoothStep => u * u * (3f - (2f * u)),
            ContactBlendCurve.Cosine => 0.5f * (1f - MathF.Cos(MathF.PI * u)),
            _ => throw new ArgumentOutOfRangeException(nameof(curve), curve, "Unknown ContactBlendCurve value."),
        };
    }

    /// <summary>
    /// Computes deterministic per-frame ramp weights in <c>[0, 1]</c> from a boolean contact
    /// activity mask. Inactive frames stay at <c>0</c>; each contiguous active interval ramps in
    /// over <paramref name="easeInFrames"/> on onset (when starting after frame 0), holds at
    /// <c>1</c> through its interior, and ramps out over <paramref name="easeOutFrames"/> on
    /// release (when ending before the final frame).
    /// </summary>
    public static float[] ComputeRampWeights(
        IReadOnlyList<bool> activeMask,
        int easeInFrames,
        int easeOutFrames,
        ContactBlendCurve curve = ContactBlendCurve.SmoothStep)
    {
        Guard.NotNull(activeMask);
        if (easeInFrames < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(easeInFrames), easeInFrames, "easeInFrames must be non-negative.");
        }

        if (easeOutFrames < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(easeOutFrames), easeOutFrames, "easeOutFrames must be non-negative.");
        }

        if (!Enum.IsDefined(typeof(ContactBlendCurve), curve))
        {
            throw new ArgumentOutOfRangeException(nameof(curve), curve, "Unknown ContactBlendCurve value.");
        }

        var count = activeMask.Count;
        var weights = new float[count];
        var i = 0;
        while (i < count)
        {
            if (!activeMask[i])
            {
                i++;
                continue;
            }

            var start = i;
            while (i + 1 < count && activeMask[i + 1])
            {
                i++;
            }

            var end = i;
            for (var f = start; f <= end; f++)
            {
                var wIn = (start == 0 || easeInFrames == 0)
                    ? 1f
                    : EvaluateCurve((f - start + 1f) / (easeInFrames + 1f), curve);
                var wOut = (end == count - 1 || easeOutFrames == 0)
                    ? 1f
                    : EvaluateCurve((end - f + 1f) / (easeOutFrames + 1f), curve);
                weights[f] = MathF.Min(wIn, wOut);
            }

            i++;
        }

        return weights;
    }

    /// <summary>
    /// Advances a live scalar contact blend weight monotonically toward <paramref name="targetWeight"/>
    /// over <paramref name="deltaTimeSeconds"/> using separate rise (<paramref name="easeInSeconds"/>)
    /// and fall (<paramref name="easeOutSeconds"/>) durations. Suitable for zero-allocation real-time
    /// playback loops paired with <see cref="EvaluateCurve"/> and <see cref="BlendBuffer(RuntimePoseBuffer, RuntimePoseBuffer, RuntimePoseBuffer, float, float?)"/>.
    /// </summary>
    public static float StepWeight(
        float currentWeight,
        float targetWeight,
        float deltaTimeSeconds,
        float easeInSeconds,
        float easeOutSeconds)
    {
        ContactBlendOptions.ValidateUnitWeight(currentWeight, nameof(currentWeight));
        ContactBlendOptions.ValidateUnitWeight(targetWeight, nameof(targetWeight));
        if (!float.IsFinite(deltaTimeSeconds) || deltaTimeSeconds < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(deltaTimeSeconds), deltaTimeSeconds, "deltaTimeSeconds must be finite and non-negative.");
        }

        if (!float.IsFinite(easeInSeconds) || easeInSeconds < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(easeInSeconds), easeInSeconds, "easeInSeconds must be finite and non-negative.");
        }

        if (!float.IsFinite(easeOutSeconds) || easeOutSeconds < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(easeOutSeconds), easeOutSeconds, "easeOutSeconds must be finite and non-negative.");
        }

        if (targetWeight > currentWeight)
        {
            if (easeInSeconds <= 0f)
            {
                return targetWeight;
            }

            return MathF.Min(targetWeight, currentWeight + (deltaTimeSeconds / easeInSeconds));
        }

        if (targetWeight < currentWeight)
        {
            if (easeOutSeconds <= 0f)
            {
                return targetWeight;
            }

            return MathF.Max(targetWeight, currentWeight - (deltaTimeSeconds / easeOutSeconds));
        }

        return targetWeight;
    }

    /// <summary>
    /// Blends a contact-resolved pose <paramref name="solvedPose"/> over <paramref name="rawPose"/>
    /// at uniform rotation weight <paramref name="weight"/> (<c>0</c> = raw, <c>1</c> = solved)
    /// using shortest-arc quaternion slerp and linear root translation interpolation.
    /// </summary>
    public static Pose BlendPose(
        Skeleton target,
        Pose rawPose,
        Pose solvedPose,
        float weight,
        float? rootWeight = null)
    {
        Guard.NotNull(target);
        Guard.NotNull(rawPose);
        Guard.NotNull(solvedPose);
        ValidatePoseLength(target, rawPose, nameof(rawPose));
        ValidatePoseLength(target, solvedPose, nameof(solvedPose));
        ContactBlendOptions.ValidateUnitWeight(weight, nameof(weight));
        var rw = rootWeight ?? weight;
        ContactBlendOptions.ValidateUnitWeight(rw, nameof(rootWeight));

        var jointCount = target.Count;
        var rotations = new Quaternion[jointCount];
        for (var i = 0; i < jointCount; i++)
        {
            rotations[i] = BlendRotation(rawPose.LocalRotations[i], solvedPose.LocalRotations[i], weight);
        }

        var root = BlendRoot(rawPose.RootTranslation, solvedPose.RootTranslation, rw);
        var blended = new Pose(rotations, root);
        return new Pose(rotations, root, target.JointPositions(blended));
    }

    /// <summary>
    /// Blends a contact-resolved pose <paramref name="solvedPose"/> over <paramref name="rawPose"/>
    /// using per-joint weights from <paramref name="jointWeights"/> (joints absent from the
    /// dictionary use weight <c>0</c>, preserving the raw pose) and <paramref name="rootWeight"/>
    /// for root translation.
    /// </summary>
    public static Pose BlendPose(
        Skeleton target,
        Pose rawPose,
        Pose solvedPose,
        IReadOnlyDictionary<HumanoidJoint, float> jointWeights,
        float rootWeight)
    {
        Guard.NotNull(target);
        Guard.NotNull(rawPose);
        Guard.NotNull(solvedPose);
        Guard.NotNull(jointWeights);
        ValidatePoseLength(target, rawPose, nameof(rawPose));
        ValidatePoseLength(target, solvedPose, nameof(solvedPose));
        ContactBlendOptions.ValidateUnitWeight(rootWeight, nameof(rootWeight));

        var jointCount = target.Count;
        var rotations = new Quaternion[jointCount];
        for (var i = 0; i < jointCount; i++)
        {
            var semantic = target.SemanticOf(i);
            var w = 0f;
            if (jointWeights.TryGetValue(semantic, out var configured))
            {
                ContactBlendOptions.ValidateUnitWeight(configured, nameof(jointWeights));
                w = configured;
            }

            rotations[i] = BlendRotation(rawPose.LocalRotations[i], solvedPose.LocalRotations[i], w);
        }

        var root = BlendRoot(rawPose.RootTranslation, solvedPose.RootTranslation, rootWeight);
        var blended = new Pose(rotations, root);
        return new Pose(rotations, root, target.JointPositions(blended));
    }

    /// <summary>
    /// Blends <paramref name="solvedBuffer"/> over <paramref name="rawBuffer"/> into
    /// <paramref name="destination"/> in place with zero heap allocations. <paramref name="destination"/>
    /// may safely alias <paramref name="rawBuffer"/> or <paramref name="solvedBuffer"/>.
    /// </summary>
    public static void BlendBuffer(
        RuntimePoseBuffer rawBuffer,
        RuntimePoseBuffer solvedBuffer,
        RuntimePoseBuffer destination,
        float weight,
        float? rootWeight = null)
    {
        Guard.NotNull(rawBuffer);
        Guard.NotNull(solvedBuffer);
        Guard.NotNull(destination);
        ValidateBuffers(rawBuffer, solvedBuffer, destination);
        ContactBlendOptions.ValidateUnitWeight(weight, nameof(weight));
        var rw = rootWeight ?? weight;
        ContactBlendOptions.ValidateUnitWeight(rw, nameof(rootWeight));

        var rawRots = rawBuffer.LocalRotationsArray;
        var solvedRots = solvedBuffer.LocalRotationsArray;
        var dstRots = destination.LocalRotationsArray;
        for (var i = 0; i < dstRots.Length; i++)
        {
            dstRots[i] = BlendRotation(rawRots[i], solvedRots[i], weight);
        }

        var root = BlendRoot(rawBuffer.RootTranslation, solvedBuffer.RootTranslation, rw);
        destination.SetRootAndSampleTimeInternal(root, solvedBuffer.SampleTime);
        destination.RefreshKinematicsInternal();
    }

    /// <summary>
    /// Blends <paramref name="solvedBuffer"/> over <paramref name="rawBuffer"/> into
    /// <paramref name="destination"/> in place with zero heap allocations using per-joint weights
    /// indexed in <see cref="Skeleton"/> joint order (<c>jointWeights.Length == Skeleton.JointCount</c>).
    /// <paramref name="destination"/> may safely alias <paramref name="rawBuffer"/> or
    /// <paramref name="solvedBuffer"/>.
    /// </summary>
    public static void BlendBuffer(
        RuntimePoseBuffer rawBuffer,
        RuntimePoseBuffer solvedBuffer,
        RuntimePoseBuffer destination,
        ReadOnlySpan<float> jointWeights,
        float rootWeight)
    {
        Guard.NotNull(rawBuffer);
        Guard.NotNull(solvedBuffer);
        Guard.NotNull(destination);
        ValidateBuffers(rawBuffer, solvedBuffer, destination);
        ContactBlendOptions.ValidateUnitWeight(rootWeight, nameof(rootWeight));

        var jointCount = destination.JointCount;
        if (jointWeights.Length != jointCount)
        {
            throw new ArgumentException(
                $"jointWeights length ({jointWeights.Length}) must match skeleton joint count ({jointCount}).",
                nameof(jointWeights));
        }

        for (var i = 0; i < jointCount; i++)
        {
            ContactBlendOptions.ValidateUnitWeight(jointWeights[i], nameof(jointWeights));
        }

        var rawRots = rawBuffer.LocalRotationsArray;
        var solvedRots = solvedBuffer.LocalRotationsArray;
        var dstRots = destination.LocalRotationsArray;
        for (var i = 0; i < jointCount; i++)
        {
            dstRots[i] = BlendRotation(rawRots[i], solvedRots[i], jointWeights[i]);
        }

        var root = BlendRoot(rawBuffer.RootTranslation, solvedBuffer.RootTranslation, rootWeight);
        destination.SetRootAndSampleTimeInternal(root, solvedBuffer.SampleTime);
        destination.RefreshKinematicsInternal();
    }

    /// <summary>
    /// Blends a contact-resolved clip <paramref name="solvedPoses"/> over the raw retargeted clip
    /// <paramref name="rawPoses"/> per limb contact chain (left leg, right leg, left arm, right arm)
    /// and body/root using onset/release ramps and optional per-frame or per-joint weights.
    /// When <paramref name="options"/> is <c>null</c> or <see cref="ContactBlendOptions.Enable"/> is
    /// <c>false</c>, returns <paramref name="solvedPoses"/> unchanged.
    /// </summary>
    /// <remarks>
    /// When <paramref name="activeContactsPerFrame"/> is <c>null</c>, active limb contact intervals
    /// are detected automatically from the frames where <paramref name="solvedPoses"/> differs from
    /// <paramref name="rawPoses"/>, making this method directly usable on outputs of
    /// <see cref="FootContactSolver"/>, <see cref="HandContactSolver"/>, two-hand constraints, or
    /// custom contact solvers.
    /// </remarks>
    public static IReadOnlyList<Pose> BlendClip(
        Skeleton target,
        IReadOnlyList<Pose> rawPoses,
        IReadOnlyList<Pose> solvedPoses,
        ContactBlendOptions? options = null,
        IReadOnlyList<IReadOnlyCollection<HumanoidJoint>?>? activeContactsPerFrame = null)
    {
        Guard.NotNull(target);
        Guard.NotNull(rawPoses);
        Guard.NotNull(solvedPoses);

        if (rawPoses.Count != solvedPoses.Count)
        {
            throw new ArgumentException(
                $"rawPoses length ({rawPoses.Count}) must match solvedPoses length ({solvedPoses.Count}).",
                nameof(solvedPoses));
        }

        var frameCount = rawPoses.Count;
        if (options is null || !options.Enable)
        {
            return solvedPoses;
        }

        options.Validate(frameCount);

        if (activeContactsPerFrame is not null && activeContactsPerFrame.Count != frameCount)
        {
            throw new ArgumentException(
                $"activeContactsPerFrame length ({activeContactsPerFrame.Count}) must match clip frame count ({frameCount}).",
                nameof(activeContactsPerFrame));
        }

        if (frameCount == 0)
        {
            return Array.Empty<Pose>();
        }

        var jointCount = target.Count;
        for (var f = 0; f < frameCount; f++)
        {
            ValidatePoseLength(target, rawPoses[f], nameof(rawPoses));
            ValidatePoseLength(target, solvedPoses[f], nameof(solvedPoses));
        }

        var channels = new ContactChannel[jointCount];
        for (var i = 0; i < jointCount; i++)
        {
            channels[i] = ClassifyJointChannel(target.SemanticOf(i));
        }

        var leftLegMask = new bool[frameCount];
        var rightLegMask = new bool[frameCount];
        var leftArmMask = new bool[frameCount];
        var rightArmMask = new bool[frameCount];
        var bodyMask = new bool[frameCount];

        if (activeContactsPerFrame is not null)
        {
            for (var f = 0; f < frameCount; f++)
            {
                var contacts = activeContactsPerFrame[f];
                if (contacts is null)
                {
                    continue;
                }

                foreach (var joint in contacts)
                {
                    switch (ClassifyJointChannel(joint))
                    {
                        case ContactChannel.LeftLeg:
                            leftLegMask[f] = true;
                            break;
                        case ContactChannel.RightLeg:
                            rightLegMask[f] = true;
                            break;
                        case ContactChannel.LeftArm:
                            leftArmMask[f] = true;
                            break;
                        case ContactChannel.RightArm:
                            rightArmMask[f] = true;
                            break;
                        default:
                            bodyMask[f] = true;
                            break;
                    }
                }
            }
        }
        else
        {
            DetectActiveChannelMasks(
                rawPoses,
                solvedPoses,
                channels,
                leftLegMask,
                rightLegMask,
                leftArmMask,
                rightArmMask,
                bodyMask);
        }

        var leftLegRamp = ComputeRampWeights(leftLegMask, options.EaseInFrames, options.EaseOutFrames, options.Curve);
        var rightLegRamp = ComputeRampWeights(rightLegMask, options.EaseInFrames, options.EaseOutFrames, options.Curve);
        var leftArmRamp = ComputeRampWeights(leftArmMask, options.EaseInFrames, options.EaseOutFrames, options.Curve);
        var rightArmRamp = ComputeRampWeights(rightArmMask, options.EaseInFrames, options.EaseOutFrames, options.Curve);
        var bodyRamp = ComputeRampWeights(bodyMask, options.EaseInFrames, options.EaseOutFrames, options.Curve);

        var jointMultipliers = new float[jointCount];
        for (var i = 0; i < jointCount; i++)
        {
            var mult = 1f;
            if (options.JointWeights is not null && options.JointWeights.TryGetValue(target.SemanticOf(i), out var configured))
            {
                mult = configured;
            }

            jointMultipliers[i] = mult;
        }

        var blendedPoses = new Pose[frameCount];
        for (var f = 0; f < frameCount; f++)
        {
            var frameScale = options.Weight * (options.FrameWeights is not null ? options.FrameWeights[f] : 1f);
            var wLeftLeg = Clamp01(frameScale * options.FootWeight * leftLegRamp[f]);
            var wRightLeg = Clamp01(frameScale * options.FootWeight * rightLegRamp[f]);
            var wLeftArm = Clamp01(frameScale * options.HandWeight * leftArmRamp[f]);
            var wRightArm = Clamp01(frameScale * options.HandWeight * rightArmRamp[f]);

            var maxActive = MathF.Max(
                MathF.Max(leftLegRamp[f], rightLegRamp[f]),
                MathF.Max(MathF.Max(leftArmRamp[f], rightArmRamp[f]), bodyRamp[f]));
            var wRoot = Clamp01(frameScale * options.RootWeight * maxActive);

            var rawPose = rawPoses[f];
            var solvedPose = solvedPoses[f];
            var rotations = new Quaternion[jointCount];
            for (var i = 0; i < jointCount; i++)
            {
                var baseWeight = channels[i] switch
                {
                    ContactChannel.LeftLeg => wLeftLeg,
                    ContactChannel.RightLeg => wRightLeg,
                    ContactChannel.LeftArm => wLeftArm,
                    ContactChannel.RightArm => wRightArm,
                    _ => wRoot,
                };

                var w = Clamp01(baseWeight * jointMultipliers[i]);
                rotations[i] = BlendRotation(rawPose.LocalRotations[i], solvedPose.LocalRotations[i], w);
            }

            var root = BlendRoot(rawPose.RootTranslation, solvedPose.RootTranslation, wRoot);
            var pose = new Pose(rotations, root);
            blendedPoses[f] = new Pose(rotations, root, target.JointPositions(pose));
        }

        return QuaternionSignContinuity.Apply(blendedPoses);
    }

    internal static IReadOnlyList<IReadOnlyCollection<HumanoidJoint>?> BuildClipContactList(
        SomaClip clip,
        Skeleton target,
        IReadOnlyList<Pose> rawPoses,
        IReadOnlyList<Pose> solvedPoses,
        ContactIkOptions? contactIk,
        HandContactOptions? handContact)
    {
        var frameCount = clip.FrameCount;
        var jointCount = target.Count;
        var channels = new ContactChannel[jointCount];
        for (var i = 0; i < jointCount; i++)
        {
            channels[i] = ClassifyJointChannel(target.SemanticOf(i));
        }

        var leftLegDelta = new bool[frameCount];
        var rightLegDelta = new bool[frameCount];
        var leftArmDelta = new bool[frameCount];
        var rightArmDelta = new bool[frameCount];
        var bodyDelta = new bool[frameCount];
        DetectActiveChannelMasks(
            rawPoses,
            solvedPoses,
            channels,
            leftLegDelta,
            rightLegDelta,
            leftArmDelta,
            rightArmDelta,
            bodyDelta);

        var footEnabled = contactIk is not null && (contactIk.Enable || contactIk.FloorClamp);
        var handEnabled = handContact is not null && handContact.Enable && handContact.HasAnyTargets;
        var explicitFromClip = MotionSmoother.BuildClipProtectionList(
            clip,
            handEnabled ? handContact : null);

        var result = new IReadOnlyCollection<HumanoidJoint>?[frameCount];
        for (var f = 0; f < frameCount; f++)
        {
            List<HumanoidJoint>? list = null;

            if (footEnabled && explicitFromClip is not null && explicitFromClip[f] is { Count: > 0 } clipContacts)
            {
                foreach (var j in clipContacts)
                {
                    if (j is HumanoidJoint.LeftFoot or HumanoidJoint.LeftToes or HumanoidJoint.RightFoot or HumanoidJoint.RightToes)
                    {
                        AddUnique(ref list, j);
                    }
                }
            }

            if (handEnabled && explicitFromClip is not null && explicitFromClip[f] is { Count: > 0 } handContacts)
            {
                foreach (var j in handContacts)
                {
                    if (j is HumanoidJoint.LeftHand or HumanoidJoint.RightHand)
                    {
                        AddUnique(ref list, j);
                    }
                }
            }

            if (footEnabled && leftLegDelta[f])
            {
                AddUnique(ref list, HumanoidJoint.LeftFoot);
            }

            if (footEnabled && rightLegDelta[f])
            {
                AddUnique(ref list, HumanoidJoint.RightFoot);
            }

            if (handEnabled && leftArmDelta[f])
            {
                AddUnique(ref list, HumanoidJoint.LeftHand);
            }

            if (handEnabled && rightArmDelta[f])
            {
                AddUnique(ref list, HumanoidJoint.RightHand);
            }

            if ((footEnabled || handEnabled) && bodyDelta[f])
            {
                AddUnique(ref list, HumanoidJoint.Hips);
            }

            result[f] = list;
        }

        return result;
    }

    private enum ContactChannel
    {
        Body = 0,
        LeftLeg = 1,
        RightLeg = 2,
        LeftArm = 3,
        RightArm = 4,
    }

    private static ContactChannel ClassifyJointChannel(HumanoidJoint joint)
    {
        return joint switch
        {
            HumanoidJoint.LeftUpperLeg or HumanoidJoint.LeftLowerLeg or HumanoidJoint.LeftFoot or HumanoidJoint.LeftToes
                => ContactChannel.LeftLeg,
            HumanoidJoint.RightUpperLeg or HumanoidJoint.RightLowerLeg or HumanoidJoint.RightFoot or HumanoidJoint.RightToes
                => ContactChannel.RightLeg,
            HumanoidJoint.LeftShoulder or HumanoidJoint.LeftUpperArm or HumanoidJoint.LeftLowerArm or HumanoidJoint.LeftHand
                or HumanoidJoint.LeftThumbMetacarpal or HumanoidJoint.LeftThumbProximal or HumanoidJoint.LeftThumbDistal
                or HumanoidJoint.LeftIndexProximal or HumanoidJoint.LeftIndexIntermediate or HumanoidJoint.LeftIndexDistal
                or HumanoidJoint.LeftMiddleProximal or HumanoidJoint.LeftMiddleIntermediate or HumanoidJoint.LeftMiddleDistal
                or HumanoidJoint.LeftRingProximal or HumanoidJoint.LeftRingIntermediate or HumanoidJoint.LeftRingDistal
                or HumanoidJoint.LeftLittleProximal or HumanoidJoint.LeftLittleIntermediate or HumanoidJoint.LeftLittleDistal
                => ContactChannel.LeftArm,
            HumanoidJoint.RightShoulder or HumanoidJoint.RightUpperArm or HumanoidJoint.RightLowerArm or HumanoidJoint.RightHand
                or HumanoidJoint.RightThumbMetacarpal or HumanoidJoint.RightThumbProximal or HumanoidJoint.RightThumbDistal
                or HumanoidJoint.RightIndexProximal or HumanoidJoint.RightIndexIntermediate or HumanoidJoint.RightIndexDistal
                or HumanoidJoint.RightMiddleProximal or HumanoidJoint.RightMiddleIntermediate or HumanoidJoint.RightMiddleDistal
                or HumanoidJoint.RightRingProximal or HumanoidJoint.RightRingIntermediate or HumanoidJoint.RightRingDistal
                or HumanoidJoint.RightLittleProximal or HumanoidJoint.RightLittleIntermediate or HumanoidJoint.RightLittleDistal
                => ContactChannel.RightArm,
            _ => ContactChannel.Body,
        };
    }

    private static void DetectActiveChannelMasks(
        IReadOnlyList<Pose> rawPoses,
        IReadOnlyList<Pose> solvedPoses,
        ContactChannel[] channels,
        bool[] leftLegMask,
        bool[] rightLegMask,
        bool[] leftArmMask,
        bool[] rightArmMask,
        bool[] bodyMask)
    {
        var frameCount = rawPoses.Count;
        var jointCount = channels.Length;
        for (var f = 0; f < frameCount; f++)
        {
            var raw = rawPoses[f];
            var solved = solvedPoses[f];
            if (Vector3.Distance(raw.RootTranslation, solved.RootTranslation) > AutoDetectRootThresholdMetres)
            {
                bodyMask[f] = true;
            }

            for (var i = 0; i < jointCount; i++)
            {
                if (QuaternionMath.AngleBetweenDegrees(raw.LocalRotations[i], solved.LocalRotations[i]) <= AutoDetectRotationThresholdDegrees)
                {
                    continue;
                }

                switch (channels[i])
                {
                    case ContactChannel.LeftLeg:
                        leftLegMask[f] = true;
                        break;
                    case ContactChannel.RightLeg:
                        rightLegMask[f] = true;
                        break;
                    case ContactChannel.LeftArm:
                        leftArmMask[f] = true;
                        break;
                    case ContactChannel.RightArm:
                        rightArmMask[f] = true;
                        break;
                    default:
                        bodyMask[f] = true;
                        break;
                }
            }
        }
    }

    private static Quaternion BlendRotation(Quaternion raw, Quaternion solved, float weight)
    {
        if (weight <= 0f)
        {
            return QuaternionMath.Normalize(raw);
        }

        if (weight >= 1f)
        {
            return QuaternionMath.Normalize(solved);
        }

        return QuaternionMath.Slerp(raw, solved, weight);
    }

    private static Vector3 BlendRoot(Vector3 raw, Vector3 solved, float weight)
    {
        if (weight <= 0f)
        {
            return raw;
        }

        if (weight >= 1f)
        {
            return solved;
        }

        return Vector3.Lerp(raw, solved, weight);
    }

    private static float Clamp01(float value)
        => value <= 0f ? 0f : (value >= 1f ? 1f : value);

    private static void AddUnique(ref List<HumanoidJoint>? list, HumanoidJoint joint)
    {
        list ??= new List<HumanoidJoint>(4);
        if (!list.Contains(joint))
        {
            list.Add(joint);
        }
    }

    private static void ValidatePoseLength(Skeleton target, Pose pose, string paramName)
    {
        if (pose.LocalRotations.Length != target.Count)
        {
            throw new ArgumentException(
                $"Pose joint count ({pose.LocalRotations.Length}) must match skeleton joint count ({target.Count}).",
                paramName);
        }
    }

    private static void ValidateBuffers(
        RuntimePoseBuffer rawBuffer,
        RuntimePoseBuffer solvedBuffer,
        RuntimePoseBuffer destination)
    {
        if (rawBuffer.JointCount != destination.JointCount)
        {
            throw new ArgumentException(
                $"rawBuffer joint count ({rawBuffer.JointCount}) must match destination joint count ({destination.JointCount}).",
                nameof(rawBuffer));
        }

        if (solvedBuffer.JointCount != destination.JointCount)
        {
            throw new ArgumentException(
                $"solvedBuffer joint count ({solvedBuffer.JointCount}) must match destination joint count ({destination.JointCount}).",
                nameof(solvedBuffer));
        }
    }
}
