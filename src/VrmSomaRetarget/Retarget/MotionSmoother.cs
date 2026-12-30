using System.Numerics;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Soma;

namespace VrmSomaRetarget.Retarget;

/// <summary>
/// Deterministic, contact-safe temporal low-pass smoother for retargeted pose sequences
/// (<see cref="SmoothClip"/>) and live <see cref="RuntimePoseBuffer"/> streams
/// (<see cref="StepBuffer"/>).
/// </summary>
public static class MotionSmoother
{
    /// <summary>
    /// Computes the discrete exponential smoothing factor <c>alpha = 1 - exp(-2 * pi * cutoffHz * dt)</c>
    /// in <c>(0, 1]</c> from <paramref name="cutoffHz"/> (Hz) and <paramref name="deltaTimeSeconds"/> (s).
    /// </summary>
    public static float ComputeAlpha(float cutoffHz, float deltaTimeSeconds)
    {
        if (!float.IsFinite(cutoffHz) || !(cutoffHz > 0f))
        {
            throw new ArgumentOutOfRangeException(nameof(cutoffHz), cutoffHz, "Cutoff frequency must be a positive finite number.");
        }

        if (!float.IsFinite(deltaTimeSeconds) || deltaTimeSeconds < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(deltaTimeSeconds), deltaTimeSeconds, "Delta time must be finite and non-negative.");
        }

        if (deltaTimeSeconds == 0f)
        {
            return 0f;
        }

        var exponent = -2.0 * Math.PI * cutoffHz * deltaTimeSeconds;
        var alpha = 1.0 - Math.Exp(exponent);
        return (float)Math.Clamp(alpha, 0.0, 1.0);
    }

    /// <summary>
    /// Applies opt-in temporal low-pass smoothing over <paramref name="poses"/> at sample rate
    /// <paramref name="fps"/>. When <paramref name="options"/> is <c>null</c>, disabled, or the
    /// clip has fewer than 3 frames, returns <paramref name="poses"/> unchanged.
    /// </summary>
    /// <remarks>
    /// When <see cref="MotionSmoothingOptions.ProtectContacts"/> is <c>true</c> and
    /// <paramref name="protectedJointsPerFrame"/> specifies planted feet (<c>LeftFoot</c>,
    /// <c>RightFoot</c>, <c>LeftToes</c>, <c>RightToes</c>) or solved hand contacts
    /// (<c>LeftHand</c>, <c>RightHand</c>) on a frame, their full supporting kinematic chains
    /// (and root translation) are locked to the exact unfiltered contact pose on that frame so
    /// contacts are never smeared.
    /// </remarks>
    public static IReadOnlyList<Pose> SmoothClip(
        Skeleton target,
        IReadOnlyList<Pose> poses,
        float fps,
        MotionSmoothingOptions? options = null,
        IReadOnlyList<IReadOnlyCollection<HumanoidJoint>?>? protectedJointsPerFrame = null)
    {
        Guard.NotNull(target);
        Guard.NotNull(poses);

        if (!float.IsFinite(fps) || !(fps > 0f))
        {
            throw new ArgumentOutOfRangeException(nameof(fps), fps, "Frame rate must be a positive finite number.");
        }

        var opts = options ?? MotionSmoothingOptions.Default;
        opts.Validate();
        if (!opts.Enable || poses.Count < 3)
        {
            return poses;
        }

        var frameCount = poses.Count;
        var jointCount = target.Count;
        if (protectedJointsPerFrame is not null && protectedJointsPerFrame.Count != frameCount)
        {
            throw new ArgumentException(
                $"protectedJointsPerFrame length ({protectedJointsPerFrame.Count}) must match pose count ({frameCount}).",
                nameof(protectedJointsPerFrame));
        }

        for (var f = 0; f < frameCount; f++)
        {
            if (poses[f].LocalRotations.Length != jointCount)
            {
                throw new ArgumentException(
                    $"Frame {f} pose has {poses[f].LocalRotations.Length} joints, expected {jointCount} for skeleton '{target.Definition.Name}'.",
                    nameof(poses));
            }
        }

        var dt = 1f / fps;
        var rotAlpha = ComputeAlpha(opts.RotationCutoffHz, dt);
        var rootAlpha = opts.SmoothRootTranslation ? ComputeAlpha(opts.RootCutoffHz, dt) : 1f;

        BuildProtectionMasks(
            target,
            frameCount,
            opts.ProtectContacts ? protectedJointsPerFrame : null,
            out var jointProtected,
            out var rootProtected);

        // Allocate per-frame working rotations and roots.
        var rotations = new Quaternion[frameCount][];
        var roots = new Vector3[frameCount];
        for (var f = 0; f < frameCount; f++)
        {
            rotations[f] = new Quaternion[jointCount];
            Array.Copy(poses[f].LocalRotations, rotations[f], jointCount);
            roots[f] = poses[f].RootTranslation;
        }

        // Smooth each joint independently along time with shortest-arc slerp.
        for (var j = 0; j < jointCount; j++)
        {
            // Forward pass.
            var state = rotations[0][j];
            for (var f = 1; f < frameCount; f++)
            {
                var sample = rotations[f][j];
                if (jointProtected is not null && jointProtected[f][j])
                {
                    state = sample;
                }
                else
                {
                    state = QuaternionMath.Slerp(state, sample, rotAlpha);
                    rotations[f][j] = state;
                }
            }

            // Backward pass for zero phase lag.
            if (opts.ZeroPhase)
            {
                state = rotations[frameCount - 1][j];
                for (var f = frameCount - 2; f >= 0; f--)
                {
                    var sample = rotations[f][j];
                    if (jointProtected is not null && jointProtected[f][j])
                    {
                        state = poses[f].LocalRotations[j];
                        rotations[f][j] = state;
                    }
                    else
                    {
                        state = QuaternionMath.Slerp(state, sample, rotAlpha);
                        rotations[f][j] = state;
                    }
                }
            }
        }

        // Smooth root translation when enabled and not contact-protected.
        if (opts.SmoothRootTranslation)
        {
            var rootState = roots[0];
            for (var f = 1; f < frameCount; f++)
            {
                if (rootProtected is not null && rootProtected[f])
                {
                    rootState = poses[f].RootTranslation;
                    roots[f] = rootState;
                }
                else
                {
                    rootState = Vector3.Lerp(rootState, roots[f], rootAlpha);
                    roots[f] = rootState;
                }
            }

            if (opts.ZeroPhase)
            {
                rootState = roots[frameCount - 1];
                for (var f = frameCount - 2; f >= 0; f--)
                {
                    if (rootProtected is not null && rootProtected[f])
                    {
                        rootState = poses[f].RootTranslation;
                        roots[f] = rootState;
                    }
                    else
                    {
                        rootState = Vector3.Lerp(rootState, roots[f], rootAlpha);
                        roots[f] = rootState;
                    }
                }
            }
        }

        var output = new Pose[frameCount];
        for (var f = 0; f < frameCount; f++)
        {
            var rawPose = new Pose(rotations[f], roots[f]);
            output[f] = new Pose(rotations[f], roots[f], target.JointPositions(rawPose));
        }

        return output;
    }

    /// <summary>
    /// Advances a live <see cref="RuntimePoseBuffer"/> <paramref name="state"/> smoothly toward
    /// <paramref name="targetSample"/> over <paramref name="deltaTimeSeconds"/> using causal
    /// exponential slerp/lerp with zero heap allocations. When <paramref name="options"/> is
    /// disabled, copies <paramref name="targetSample"/> into <paramref name="state"/> verbatim.
    /// </summary>
    public static void StepBuffer(
        RuntimePoseBuffer state,
        RuntimePoseBuffer targetSample,
        float deltaTimeSeconds,
        MotionSmoothingOptions? options = null)
    {
        Guard.NotNull(state);
        Guard.NotNull(targetSample);

        if (state.JointCount != targetSample.JointCount)
        {
            throw new ArgumentException(
                $"Target buffer has {targetSample.JointCount} joints, expected {state.JointCount}.",
                nameof(targetSample));
        }

        var opts = options ?? MotionSmoothingOptions.Default;
        opts.Validate();

        if (!opts.Enable)
        {
            state.CopyFrom(targetSample);
            return;
        }

        var rotAlpha = ComputeAlpha(opts.RotationCutoffHz, deltaTimeSeconds);
        var rootAlpha = opts.SmoothRootTranslation
            ? ComputeAlpha(opts.RootCutoffHz, deltaTimeSeconds)
            : 1f;

        if (rotAlpha <= 0f && rootAlpha <= 0f)
        {
            return;
        }

        var stateRot = state.LocalRotationsArray;
        var targetRot = targetSample.LocalRotationsArray;
        for (var i = 0; i < stateRot.Length; i++)
        {
            stateRot[i] = QuaternionMath.Slerp(stateRot[i], targetRot[i], rotAlpha);
        }

        var newRoot = opts.SmoothRootTranslation
            ? Vector3.Lerp(state.RootTranslation, targetSample.RootTranslation, rootAlpha)
            : targetSample.RootTranslation;

        state.SetRootAndSampleTimeInternal(newRoot, targetSample.SampleTime);
        state.RefreshKinematicsInternal();
    }

    internal static IReadOnlyList<IReadOnlyCollection<HumanoidJoint>?>? BuildClipProtectionList(
        SomaClip clip,
        HandContactOptions? handContact)
    {
        var frameCount = clip.FrameCount;
        List<HumanoidJoint>[]? perFrame = null;

        for (var f = 0; f < frameCount; f++)
        {
            // 1. Planted foot contacts from clip labels or phases.
            var footLabels = clip.ContactLabelsPerFrame is not null && f < clip.ContactLabelsPerFrame.Count
                ? clip.ContactLabelsPerFrame[f]
                : PhasePlantedLabels(clip, f);

            if (footLabels is not null && footLabels.Count > 0)
            {
                perFrame ??= new List<HumanoidJoint>[frameCount];
                perFrame[f] ??= new List<HumanoidJoint>(6);
                foreach (var joint in footLabels)
                {
                    if (!perFrame[f].Contains(joint))
                    {
                        perFrame[f].Add(joint);
                    }
                }
            }

            // 2. Active hand contacts / two-hand constraints.
            if (handContact is not null && handContact.Enable && handContact.HasAnyTargets)
            {
                AddActiveHandProtections(handContact, f, frameCount, ref perFrame);
            }
        }

        return perFrame;
    }

    private static IReadOnlyCollection<HumanoidJoint>? PhasePlantedLabels(SomaClip clip, int frame)
    {
        for (var i = 0; i < clip.Phases.Count; i++)
        {
            var phase = clip.Phases[i];
            if (frame >= phase.FirstFrame && frame <= phase.LastFrame && phase.Planted.Count > 0)
            {
                return phase.Planted;
            }
        }

        return null;
    }

    private static void AddActiveHandProtections(
        HandContactOptions handContact,
        int frame,
        int frameCount,
        ref List<HumanoidJoint>[]? perFrame)
    {
        var protectLeft = false;
        var protectRight = false;

        if (handContact.TwoHandConstraintsPerFrame is not null && handContact.TwoHandConstraintsPerFrame[frame] is { Weight: > 0f })
        {
            protectLeft = true;
            protectRight = true;
        }

        if (handContact.TwoHandConstraints is not null)
        {
            for (var i = 0; i < handContact.TwoHandConstraints.Count; i++)
            {
                var c = handContact.TwoHandConstraints[i];
                var start = c.StartFrame ?? 0;
                var end = c.EndFrame ?? (frameCount - 1);
                if (c.Weight > 0f && frame >= start && frame <= end)
                {
                    protectLeft = true;
                    protectRight = true;
                }
            }
        }

        if (handContact.TargetsPerFrame is not null && handContact.TargetsPerFrame[frame] is { } frameTargets)
        {
            for (var i = 0; i < frameTargets.Count; i++)
            {
                var t = frameTargets[i];
                if (t.Weight > 0f)
                {
                    if (t.Hand == HumanoidJoint.LeftHand) protectLeft = true;
                    else if (t.Hand == HumanoidJoint.RightHand) protectRight = true;
                }
            }
        }

        if (handContact.Targets is not null)
        {
            for (var i = 0; i < handContact.Targets.Count; i++)
            {
                var t = handContact.Targets[i];
                var start = t.StartFrame ?? 0;
                var end = t.EndFrame ?? (frameCount - 1);
                if (t.Weight > 0f && frame >= start && frame <= end)
                {
                    if (t.Hand == HumanoidJoint.LeftHand) protectLeft = true;
                    else if (t.Hand == HumanoidJoint.RightHand) protectRight = true;
                }
            }
        }

        if (!protectLeft && !protectRight)
        {
            return;
        }

        perFrame ??= new List<HumanoidJoint>[frameCount];
        perFrame[frame] ??= new List<HumanoidJoint>(6);
        if (protectLeft && !perFrame[frame].Contains(HumanoidJoint.LeftHand))
        {
            perFrame[frame].Add(HumanoidJoint.LeftHand);
        }

        if (protectRight && !perFrame[frame].Contains(HumanoidJoint.RightHand))
        {
            perFrame[frame].Add(HumanoidJoint.RightHand);
        }
    }

    private static void BuildProtectionMasks(
        Skeleton target,
        int frameCount,
        IReadOnlyList<IReadOnlyCollection<HumanoidJoint>?>? protectedJointsPerFrame,
        out bool[][]? jointProtected,
        out bool[]? rootProtected)
    {
        if (protectedJointsPerFrame is null)
        {
            jointProtected = null;
            rootProtected = null;
            return;
        }

        var jointCount = target.Count;
        var any = false;
        jointProtected = new bool[frameCount][];
        rootProtected = new bool[frameCount];

        for (var f = 0; f < frameCount; f++)
        {
            jointProtected[f] = new bool[jointCount];
            var frameJoints = protectedJointsPerFrame[f];
            if (frameJoints is null || frameJoints.Count == 0)
            {
                continue;
            }

            foreach (var joint in frameJoints)
            {
                any = true;
                switch (joint)
                {
                    case HumanoidJoint.LeftFoot:
                    case HumanoidJoint.LeftToes:
                        rootProtected[f] = true;
                        MarkJoint(target, jointProtected[f], HumanoidJoint.Hips);
                        MarkJoint(target, jointProtected[f], HumanoidJoint.LeftUpperLeg);
                        MarkJoint(target, jointProtected[f], HumanoidJoint.LeftLowerLeg);
                        MarkJoint(target, jointProtected[f], HumanoidJoint.LeftFoot);
                        MarkJoint(target, jointProtected[f], HumanoidJoint.LeftToes);
                        break;

                    case HumanoidJoint.RightFoot:
                    case HumanoidJoint.RightToes:
                        rootProtected[f] = true;
                        MarkJoint(target, jointProtected[f], HumanoidJoint.Hips);
                        MarkJoint(target, jointProtected[f], HumanoidJoint.RightUpperLeg);
                        MarkJoint(target, jointProtected[f], HumanoidJoint.RightLowerLeg);
                        MarkJoint(target, jointProtected[f], HumanoidJoint.RightFoot);
                        MarkJoint(target, jointProtected[f], HumanoidJoint.RightToes);
                        break;

                    case HumanoidJoint.LeftHand:
                        rootProtected[f] = true;
                        MarkJoint(target, jointProtected[f], HumanoidJoint.Hips);
                        MarkJoint(target, jointProtected[f], HumanoidJoint.Spine);
                        MarkJoint(target, jointProtected[f], HumanoidJoint.Chest);
                        MarkJoint(target, jointProtected[f], HumanoidJoint.UpperChest);
                        MarkJoint(target, jointProtected[f], HumanoidJoint.LeftShoulder);
                        MarkJoint(target, jointProtected[f], HumanoidJoint.LeftUpperArm);
                        MarkJoint(target, jointProtected[f], HumanoidJoint.LeftLowerArm);
                        MarkJoint(target, jointProtected[f], HumanoidJoint.LeftHand);
                        break;

                    case HumanoidJoint.RightHand:
                        rootProtected[f] = true;
                        MarkJoint(target, jointProtected[f], HumanoidJoint.Hips);
                        MarkJoint(target, jointProtected[f], HumanoidJoint.Spine);
                        MarkJoint(target, jointProtected[f], HumanoidJoint.Chest);
                        MarkJoint(target, jointProtected[f], HumanoidJoint.UpperChest);
                        MarkJoint(target, jointProtected[f], HumanoidJoint.RightShoulder);
                        MarkJoint(target, jointProtected[f], HumanoidJoint.RightUpperArm);
                        MarkJoint(target, jointProtected[f], HumanoidJoint.RightLowerArm);
                        MarkJoint(target, jointProtected[f], HumanoidJoint.RightHand);
                        break;

                    default:
                        MarkJoint(target, jointProtected[f], joint);
                        break;
                }
            }
        }

        if (!any)
        {
            jointProtected = null;
            rootProtected = null;
        }
    }

    private static void MarkJoint(Skeleton target, bool[] mask, HumanoidJoint joint)
    {
        var idx = target.IndexOf(joint);
        if (idx >= 0)
        {
            mask[idx] = true;
        }
    }
}
