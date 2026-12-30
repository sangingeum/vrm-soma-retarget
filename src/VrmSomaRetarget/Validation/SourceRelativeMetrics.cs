using System.Numerics;
using VrmSomaRetarget.Canonical;

namespace VrmSomaRetarget.Validation;

/// <summary>
/// One limb segment: the world-space vector from a parent joint to its child (upper arm to
/// lower arm, lower arm to hand, upper leg to lower leg, lower leg to foot).
/// </summary>
public readonly record struct LimbSegment(HumanoidJoint Parent, HumanoidJoint Child)
{
    public override string ToString() => $"{Parent}->{Child}";
}

/// <summary>
/// Pass bars for the source-relative metrics of MATH section 11.7. A null bar is measured and
/// reported but not enforced; the default enforces only the 6 degree segment-direction bar.
/// </summary>
public sealed class SourceRelativeBars
{
    /// <summary>Maximum angle between the source and target direction of every arm and leg segment, degrees.</summary>
    public double? SegmentDirectionDegrees { get; init; } = 6.0;

    /// <summary>Maximum planted-foot height error (contact-gap change), metres. Null = reported only.</summary>
    public double? PlantedFootHeightMetres { get; init; }

    /// <summary>Maximum planted-foot horizontal drift over a planted interval, metres. Null = reported only.</summary>
    public double? PlantedFootDriftMetres { get; init; }

    /// <summary>Maximum allowed magnitude of the lowest sole gap (penetration or float), metres. Null = reported only.</summary>
    public double? LowestSoleGapMetres { get; init; }

    /// <summary>Maximum hand-position error relative to the body, in arm lengths. Null = reported only.</summary>
    public double? HandPositionArmLengths { get; init; }

    /// <summary>The default bars: 6 degrees segment-direction error, everything else reported.</summary>
    public static SourceRelativeBars Default { get; } = new();
}

/// <summary>
/// The source-relative validation report: every metric compares the target pose with the source
/// pose across rigs, so a uniformly wrong retarget (for example an A-pose rig whose arms are
/// 45 degrees off) fails even though a within-rig round trip would pass.
/// </summary>
public sealed class SourceRelativeReport
{
    internal SourceRelativeReport(
        IReadOnlyDictionary<LimbSegment, double> maxSegmentDirectionErrorDegrees,
        double maxSegmentDirectionErrorDegreesAll,
        LimbSegment? worstSegment,
        int worstSegmentFrame,
        double plantedFootHeightErrorMetres,
        int plantedJointFrameCount,
        double plantedFootDriftMetres,
        double sourcePlantedFootDriftMetres,
        int plantedIntervalCount,
        double lowestSoleGapMinMetres,
        double lowestSoleGapMaxMetres,
        int lowestSoleFrame,
        double sourceLowestSoleGapMinMetres,
        double sourceLowestSoleGapMaxMetres,
        double handPositionErrorArmLengths,
        int worstHandFrame,
        int frameCount)
    {
        MaxSegmentDirectionErrorPerSegmentDegrees = maxSegmentDirectionErrorDegrees;
        MaxSegmentDirectionErrorDegrees = maxSegmentDirectionErrorDegreesAll;
        WorstSegment = worstSegment;
        WorstSegmentFrame = worstSegmentFrame;
        PlantedFootHeightErrorMetres = plantedFootHeightErrorMetres;
        PlantedJointFrameCount = plantedJointFrameCount;
        PlantedFootDriftMetres = plantedFootDriftMetres;
        SourcePlantedFootDriftMetres = sourcePlantedFootDriftMetres;
        PlantedIntervalCount = plantedIntervalCount;
        LowestSoleGapMinMetres = lowestSoleGapMinMetres;
        LowestSoleGapMaxMetres = lowestSoleGapMaxMetres;
        LowestSoleFrame = lowestSoleFrame;
        SourceLowestSoleGapMinMetres = sourceLowestSoleGapMinMetres;
        SourceLowestSoleGapMaxMetres = sourceLowestSoleGapMaxMetres;
        HandPositionErrorArmLengths = handPositionErrorArmLengths;
        WorstHandFrame = worstHandFrame;
        FrameCount = frameCount;
    }

    /// <summary>Largest segment-direction error of each measured limb segment over all frames, degrees.</summary>
    public IReadOnlyDictionary<LimbSegment, double> MaxSegmentDirectionErrorPerSegmentDegrees { get; }

    /// <summary>Largest segment-direction error over every limb segment and frame, degrees.</summary>
    public double MaxSegmentDirectionErrorDegrees { get; }

    /// <summary>The segment with the largest error, or null when no segment could be measured.</summary>
    public LimbSegment? WorstSegment { get; }

    /// <summary>The frame of <see cref="WorstSegment"/>, or -1.</summary>
    public int WorstSegmentFrame { get; }

    /// <summary>Largest |target contact gap - source contact gap| over the planted joint-frames, metres.</summary>
    public double PlantedFootHeightErrorMetres { get; }

    /// <summary>Number of (frame, joint) pairs classified as planted (from the labels, or E31 when absent).</summary>
    public int PlantedJointFrameCount { get; }

    /// <summary>Largest horizontal drift of a planted target joint from its interval's first frame, metres (in the ground frame when a ground velocity is given).</summary>
    public double PlantedFootDriftMetres { get; }

    /// <summary>The same drift measured on the source joint, metres (reference for comparison).</summary>
    public double SourcePlantedFootDriftMetres { get; }

    /// <summary>Number of planted intervals over all contact joints.</summary>
    public int PlantedIntervalCount { get; }

    /// <summary>Smallest over frames of the target's lowest contact-joint gap, metres (negative = below rest height).</summary>
    public double LowestSoleGapMinMetres { get; }

    /// <summary>Largest over frames of the target's lowest contact-joint gap, metres (positive = the whole sole floats).</summary>
    public double LowestSoleGapMaxMetres { get; }

    /// <summary>The frame of <see cref="LowestSoleGapMinMetres"/>, or -1.</summary>
    public int LowestSoleFrame { get; }

    /// <summary>Smallest over frames of the source's lowest contact-joint gap, metres.</summary>
    public double SourceLowestSoleGapMinMetres { get; }

    /// <summary>Largest over frames of the source's lowest contact-joint gap, metres.</summary>
    public double SourceLowestSoleGapMaxMetres { get; }

    /// <summary>Largest distance between the source and target body-relative hand positions, in arm lengths.</summary>
    public double HandPositionErrorArmLengths { get; }

    /// <summary>The frame of <see cref="HandPositionErrorArmLengths"/>, or -1.</summary>
    public int WorstHandFrame { get; }

    /// <summary>Number of frames evaluated.</summary>
    public int FrameCount { get; }

    /// <summary>
    /// Whether the report meets every non-null bar. Comparison is written so a non-finite metric
    /// fails instead of being skipped.
    /// </summary>
    public bool Passes(SourceRelativeBars? bars = null)
    {
        bars ??= SourceRelativeBars.Default;
        if (bars.SegmentDirectionDegrees is { } segment && !(MaxSegmentDirectionErrorDegrees <= segment))
        {
            return false;
        }

        if (bars.PlantedFootHeightMetres is { } height && !(PlantedFootHeightErrorMetres <= height))
        {
            return false;
        }

        if (bars.PlantedFootDriftMetres is { } drift && !(PlantedFootDriftMetres <= drift))
        {
            return false;
        }

        if (bars.LowestSoleGapMetres is { } sole
            && !(-sole <= LowestSoleGapMinMetres && LowestSoleGapMaxMetres <= sole))
        {
            return false;
        }

        if (bars.HandPositionArmLengths is { } hand && !(HandPositionErrorArmLengths <= hand))
        {
            return false;
        }

        return true;
    }

    /// <summary>A one-line summary that names the worst segment and the headline metrics.</summary>
    public string Describe()
        => $"segment max {MaxSegmentDirectionErrorDegrees:0.###} deg ({WorstSegment} frame {WorstSegmentFrame}), "
         + $"planted height {PlantedFootHeightErrorMetres:0.######} m, planted drift {PlantedFootDriftMetres:0.######} m, "
         + $"lowest sole {LowestSoleGapMinMetres:0.######}..{LowestSoleGapMaxMetres:0.######} m, "
         + $"hand {HandPositionErrorArmLengths:0.######} arm lengths";
}

/// <summary>
/// Source-relative validation metrics (MATH section 11.7): the target pose is compared with the
/// source pose across rigs, not with its own round trip. Every metric is scale-free or
/// rest-normalised so rigs of different proportions are comparable.
/// </summary>
public static class SourceRelativeMetrics
{
    /// <summary>The default segment-direction bar, degrees.</summary>
    public const double DefaultSegmentDirectionBarDegrees = 6.0;

    /// <summary>The eight arm and leg segments measured by segment-direction error.</summary>
    public static IReadOnlyList<LimbSegment> LimbSegments { get; } = new[]
    {
        new LimbSegment(HumanoidJoint.LeftUpperArm, HumanoidJoint.LeftLowerArm),
        new LimbSegment(HumanoidJoint.LeftLowerArm, HumanoidJoint.LeftHand),
        new LimbSegment(HumanoidJoint.RightUpperArm, HumanoidJoint.RightLowerArm),
        new LimbSegment(HumanoidJoint.RightLowerArm, HumanoidJoint.RightHand),
        new LimbSegment(HumanoidJoint.LeftUpperLeg, HumanoidJoint.LeftLowerLeg),
        new LimbSegment(HumanoidJoint.LeftLowerLeg, HumanoidJoint.LeftFoot),
        new LimbSegment(HumanoidJoint.RightUpperLeg, HumanoidJoint.RightLowerLeg),
        new LimbSegment(HumanoidJoint.RightLowerLeg, HumanoidJoint.RightFoot),
    };

    /// <summary>The hand anchor pairs: each hand relative to its shoulder.</summary>
    public static IReadOnlyList<(HumanoidJoint Hand, HumanoidJoint Shoulder)> HandAnchors { get; } = new[]
    {
        (HumanoidJoint.LeftHand, HumanoidJoint.LeftShoulder),
        (HumanoidJoint.RightHand, HumanoidJoint.RightShoulder),
    };

    /// <summary>
    /// The angle in degrees between the source and target world direction of every limb segment
    /// present on both rigs. The direction of a segment is <c>normalize(P(child) - P(parent))</c>
    /// from forward kinematics of each rig's own pose.
    /// </summary>
    public static IReadOnlyDictionary<LimbSegment, double> SegmentDirectionErrors(
        Skeleton sourceRig, Pose sourcePose, Skeleton targetRig, Pose targetPose)
    {
        Guard.NotNull(sourceRig);
        Guard.NotNull(sourcePose);
        Guard.NotNull(targetRig);
        Guard.NotNull(targetPose);

        var sourcePositions = sourceRig.JointPositions(sourcePose);
        var targetPositions = targetRig.JointPositions(targetPose);
        var errors = new Dictionary<LimbSegment, double>();
        foreach (var segment in LimbSegments)
        {
            var error = SegmentDirectionError(sourceRig, sourcePositions, targetRig, targetPositions, segment);
            if (error is { } value)
            {
                errors[segment] = value;
            }
        }

        return errors;
    }

    /// <summary>The largest segment-direction error over every segment present on both rigs, degrees.</summary>
    public static double MaxSegmentDirectionErrorDegrees(
        Skeleton sourceRig, Pose sourcePose, Skeleton targetRig, Pose targetPose)
    {
        var errors = SegmentDirectionErrors(sourceRig, sourcePose, targetRig, targetPose);
        double max = 0.0;
        foreach (var value in errors.Values)
        {
            if (!(value <= max) && double.IsFinite(value))
            {
                max = value;
            }
            else if (!double.IsFinite(value))
            {
                return double.PositiveInfinity;
            }
        }

        return max;
    }

    /// <summary>
    /// The hand position relative to the body: for each hand, the world vector from its shoulder
    /// joint to the hand joint divided by the rig's rest shoulder-to-hand distance (its arm
    /// length). At rest the vector is the arm's unit direction; it is therefore comparable
    /// across rigs of different proportions (for example a hand-on-hip pose).
    /// </summary>
    public static IReadOnlyDictionary<HumanoidJoint, Vector3> HandPositionRelativeToBody(Skeleton rig, Pose pose)
    {
        Guard.NotNull(rig);
        Guard.NotNull(pose);
        var positions = rig.JointPositions(pose);
        return HandPositionRelativeToBody(rig, positions);
    }

    private static Dictionary<HumanoidJoint, Vector3> HandPositionRelativeToBody(Skeleton rig, Vector3[] positions)
    {
        var result = new Dictionary<HumanoidJoint, Vector3>();
        foreach (var (hand, shoulder) in HandAnchors)
        {
            var handIndex = rig.IndexOf(hand);
            var shoulderIndex = rig.IndexOf(shoulder);
            if (handIndex < 0 || shoulderIndex < 0)
            {
                continue;
            }

            var armLength = Vector3.Distance(rig.RestPosition(handIndex), rig.RestPosition(shoulderIndex));
            if (!(armLength > 1e-9f) || !float.IsFinite(armLength))
            {
                continue;
            }

            result[hand] = (positions[handIndex] - positions[shoulderIndex]) / armLength;
        }

        return result;
    }

    /// <summary>
    /// The largest distance between the source and target body-relative hand vectors, in arm
    /// lengths: <c>max_h || q_source(h) - q_target(h) ||</c> where <c>q</c> is
    /// <see cref="HandPositionRelativeToBody(Skeleton, Pose)"/>.
    /// </summary>
    public static double HandPositionErrorArmLengths(
        Skeleton sourceRig, Pose sourcePose, Skeleton targetRig, Pose targetPose)
    {
        Guard.NotNull(sourceRig);
        Guard.NotNull(sourcePose);
        Guard.NotNull(targetRig);
        Guard.NotNull(targetPose);
        var source = HandPositionRelativeToBody(sourceRig, sourcePose);
        var target = HandPositionRelativeToBody(targetRig, targetPose);
        return HandErrorFromVectors(source, target);
    }

    private static double HandErrorFromVectors(
        IReadOnlyDictionary<HumanoidJoint, Vector3> source, IReadOnlyDictionary<HumanoidJoint, Vector3> target)
    {
        double max = 0.0;
        foreach (var (hand, _) in HandAnchors)
        {
            if (!source.TryGetValue(hand, out var a) || !target.TryGetValue(hand, out var b))
            {
                continue;
            }

            var distance = Vector3.Distance(a, b);
            if (!double.IsFinite(distance))
            {
                return double.PositiveInfinity;
            }

            max = Math.Max(max, distance);
        }

        return max;
    }

    /// <summary>
    /// The lowest sole gap of a pose: the minimum over the four contact joints of
    /// <c>y - rest_y</c>, i.e. the height of the lowest contact joint above its own rest contact
    /// height. Zero at the rest pose; negative is below the ground reference. NaN when the rig
    /// has none of the contact joints.
    /// </summary>
    public static double LowestSoleGap(Skeleton rig, Pose pose)
    {
        Guard.NotNull(rig);
        Guard.NotNull(pose);
        return LowestSoleGapFromPositions(rig, rig.JointPositions(pose));
    }

    private static double LowestSoleGapFromPositions(Skeleton rig, Vector3[] positions)
    {
        double min = double.PositiveInfinity;
        var found = false;
        foreach (var contact in ContactJoints)
        {
            var index = rig.IndexOf(contact);
            if (index < 0)
            {
                continue;
            }

            var gap = positions[index].Y - rig.RestPosition(index).Y;
            if (!double.IsFinite(gap))
            {
                return double.NaN;
            }

            found = true;
            if (gap < min)
            {
                min = gap;
            }
        }

        return found ? min : double.NaN;
    }

    /// <summary>The four SOMA contact joints measured by the planted-foot and sole metrics.</summary>
    public static IReadOnlyList<HumanoidJoint> ContactJoints => ValidationMetrics.ContactJoints;

    /// <summary>
    /// Evaluates a pose sequence: every source pose is paired with the target pose the retarget
    /// produced. Segment directions, the lowest sole gap and the hand position are measured per
    /// frame; planted-foot height error and drift are measured on the source's contact labels
    /// (<paramref name="plantedJointsPerFrame"/>), falling back to the E31 classification of the
    /// source pose on frames without a label.
    /// </summary>
    /// <param name="sourceRig">Source canonical skeleton.</param>
    /// <param name="targetRig">Target canonical skeleton.</param>
    /// <param name="sourcePoses">Per-frame poses on <paramref name="sourceRig"/>.</param>
    /// <param name="targetPoses">Corresponding per-frame transferred poses on <paramref name="targetRig"/>.</param>
    /// <param name="plantedJointsPerFrame">Per-frame planted joint sets, or null entries / a null list for E31.</param>
    /// <param name="fps">Clip sampling rate used for the E31 speed test and the frame step, Hz.</param>
    /// <param name="groundVelocity">
    /// The horizontal velocity of the ground in the source rig's model frame, m/s, for an
    /// in-place clip: planted-foot drift is measured in the ground frame (the source position
    /// The default zero keeps the root-motion model-space measurement.
    /// </param>
    public static SourceRelativeReport Evaluate(
        Skeleton sourceRig,
        Skeleton targetRig,
        IReadOnlyList<Pose> sourcePoses,
        IReadOnlyList<Pose> targetPoses,
        IReadOnlyList<IReadOnlyCollection<HumanoidJoint>?>? plantedJointsPerFrame = null,
        float fps = 30f,
        Vector3 groundVelocity = default)
    {
        Guard.NotNull(sourceRig);
        Guard.NotNull(targetRig);
        Guard.NotNull(sourcePoses);
        Guard.NotNull(targetPoses);
        if (sourcePoses.Count == 0)
        {
            throw new ArgumentException("At least one frame is required.", nameof(sourcePoses));
        }

        if (sourcePoses.Count != targetPoses.Count)
        {
            throw new ArgumentException(
                $"sourcePoses has {sourcePoses.Count} frames but targetPoses has {targetPoses.Count}.",
                nameof(targetPoses));
        }

        if (plantedJointsPerFrame is not null && plantedJointsPerFrame.Count != sourcePoses.Count)
        {
            throw new ArgumentException(
                $"plantedJointsPerFrame has {plantedJointsPerFrame.Count} frames but there are {sourcePoses.Count} poses.",
                nameof(plantedJointsPerFrame));
        }

        if (!(fps > 0f) || !float.IsFinite(fps))
        {
            throw new ArgumentOutOfRangeException(nameof(fps), fps, "The frame rate must be a positive finite number.");
        }

        var frameCount = sourcePoses.Count;
        var sourcePositions = new Vector3[frameCount][];
        var targetPositions = new Vector3[frameCount][];
        var targetGroundVelocity = groundVelocity;
        if (groundVelocity != Vector3.Zero)
        {
            var sourceHipHeight = sourceRig.HipHeight;
            var targetHipHeight = targetRig.HipHeight;
            if (float.IsFinite(sourceHipHeight) && sourceHipHeight > 0f
                && float.IsFinite(targetHipHeight) && targetHipHeight > 0f)
            {
                targetGroundVelocity = groundVelocity * (targetHipHeight / sourceHipHeight);
            }
        }
        for (var f = 0; f < frameCount; f++)
        {
            sourcePositions[f] = sourceRig.JointPositions(sourcePoses[f]);
            targetPositions[f] = targetRig.JointPositions(targetPoses[f]);
        }

        // Segment direction error.
        var segmentMax = new Dictionary<LimbSegment, double>();
        foreach (var segment in LimbSegments)
        {
            segmentMax[segment] = 0.0;
        }

        double maxSegment = 0.0;
        LimbSegment? worstSegment = null;
        var worstSegmentFrame = -1;

        // Contacts, hand anchors and rest references used by the planted-foot metrics.
        var contactJoints = new List<HumanoidJoint>();
        foreach (var contact in ContactJoints)
        {
            var sourceIndex = sourceRig.IndexOf(contact);
            var targetIndex = targetRig.IndexOf(contact);
            if (sourceIndex >= 0 && targetIndex >= 0)
            {
                contactJoints.Add(contact);
            }
        }

        var intervalState = new Dictionary<HumanoidJoint, (bool Active, Vector3 TargetAnchor, Vector3 SourceAnchor, int StartFrame)>();
        foreach (var joint in contactJoints)
        {
            intervalState[joint] = (false, default, default, 0);
        }

        double plantedHeightError = 0.0;
        var plantedJointFrames = 0;
        double plantedDrift = 0.0;
        double sourceDrift = 0.0;
        var plantedIntervals = 0;
        double lowestSoleMin = double.PositiveInfinity;
        double lowestSoleMax = double.NegativeInfinity;
        var lowestSoleFrame = -1;
        double sourceLowestSoleMin = double.PositiveInfinity;
        double sourceLowestSoleMax = double.NegativeInfinity;
        double handError = 0.0;
        var worstHandFrame = -1;

        for (var f = 0; f < frameCount; f++)
        {
            foreach (var segment in LimbSegments)
            {
                var error = SegmentDirectionError(sourceRig, sourcePositions[f], targetRig, targetPositions[f], segment);
                if (error is not { } value)
                {
                    continue;
                }

                if (!(value <= segmentMax[segment]))
                {
                    segmentMax[segment] = value;
                }

                if (!(value <= maxSegment))
                {
                    maxSegment = value;
                    worstSegment = segment;
                    worstSegmentFrame = f;
                }
            }

            var targetLowest = LowestSoleGapFromPositions(targetRig, targetPositions[f]);
            if (!double.IsFinite(targetLowest))
            {
                targetLowest = double.PositiveInfinity;
            }

            if (targetLowest < lowestSoleMin)
            {
                lowestSoleMin = targetLowest;
                lowestSoleFrame = f;
            }

            if (targetLowest > lowestSoleMax)
            {
                lowestSoleMax = targetLowest;
            }

            var sourceLowest = LowestSoleGapFromPositions(sourceRig, sourcePositions[f]);
            if (!double.IsFinite(sourceLowest))
            {
                sourceLowest = double.PositiveInfinity;
            }

            sourceLowestSoleMin = Math.Min(sourceLowestSoleMin, sourceLowest);
            sourceLowestSoleMax = Math.Max(sourceLowestSoleMax, sourceLowest);

            var sourceHands = HandPositionRelativeToBody(sourceRig, sourcePositions[f]);
            var targetHands = HandPositionRelativeToBody(targetRig, targetPositions[f]);
            var frameHandError = HandErrorFromVectors(sourceHands, targetHands);
            if (!(frameHandError <= handError))
            {
                handError = frameHandError;
                worstHandFrame = f;
            }

            IReadOnlyCollection<HumanoidJoint>? explicitLabels =
                plantedJointsPerFrame is null ? null : plantedJointsPerFrame[f];
            foreach (var joint in contactJoints)
            {
                bool planted;
                if (explicitLabels is not null)
                {
                    planted = explicitLabels.Contains(joint);
                }
                else
                {
                    var sourceIndex = sourceRig.IndexOf(joint);
                    var gap = Contact.Gap(sourcePositions[f][sourceIndex].Y, sourceRig.RestPosition(sourceIndex).Y);
                    var speed = 0f;
                    if (frameCount > 1)
                    {
                        if (groundVelocity == Vector3.Zero)
                        {
                            var other = f == 0 ? 1 : f - 1;
                            speed = Vector3.Distance(sourcePositions[f][sourceIndex], sourcePositions[other][sourceIndex]) * fps;
                        }
                        else
                        {
                            var velocity = f == 0
                                ? (sourcePositions[1][sourceIndex] - sourcePositions[0][sourceIndex]) * fps
                                : (sourcePositions[f][sourceIndex] - sourcePositions[f - 1][sourceIndex]) * fps;
                            speed = (velocity - groundVelocity).Length();
                        }
                    }

                    planted = float.IsFinite(gap) && float.IsFinite(speed)
                        && Contact.Classify(gap, speed) == ContactState.Planted;
                }

                var state = intervalState[joint];
                if (planted)
                {
                    plantedJointFrames++;
                    var sourceIndex = sourceRig.IndexOf(joint);
                    var targetIndex = targetRig.IndexOf(joint);
                    var sourceGap = sourcePositions[f][sourceIndex].Y - sourceRig.RestPosition(sourceIndex).Y;
                    var targetGap = targetPositions[f][targetIndex].Y - targetRig.RestPosition(targetIndex).Y;
                    double heightError = Math.Abs((double)targetGap - sourceGap);
                    if (!double.IsFinite(heightError))
                    {
                        heightError = double.PositiveInfinity;
                    }

                    if (!(heightError <= plantedHeightError))
                    {
                        plantedHeightError = heightError;
                    }

                    if (!state.Active)
                    {
                        state = (true, targetPositions[f][targetIndex], sourcePositions[f][sourceIndex], f);
                        plantedIntervals++;
                    }
                    else
                    {
                        var targetMove = HorizontalDistance(
                            targetPositions[f][targetIndex], state.TargetAnchor, targetGroundVelocity, f - state.StartFrame, fps);
                        var sourceMove = HorizontalDistance(
                            sourcePositions[f][sourceIndex], state.SourceAnchor, groundVelocity, f - state.StartFrame, fps);
                        if (!double.IsFinite(targetMove))
                        {
                            targetMove = double.PositiveInfinity;
                        }

                        if (!double.IsFinite(sourceMove))
                        {
                            sourceMove = double.PositiveInfinity;
                        }

                        if (!(targetMove <= plantedDrift))
                        {
                            plantedDrift = targetMove;
                        }

                        if (!(sourceMove <= sourceDrift))
                        {
                            sourceDrift = sourceMove;
                        }
                    }
                }
                else
                {
                    state = (false, default, default, 0);
                }

                intervalState[joint] = state;
            }
        }

        return new SourceRelativeReport(
            segmentMax,
            maxSegment,
            worstSegment,
            worstSegmentFrame,
            plantedHeightError,
            plantedJointFrames,
            plantedDrift,
            sourceDrift,
            plantedIntervals,
            lowestSoleMin,
            lowestSoleMax,
            lowestSoleFrame,
            sourceLowestSoleMin,
            sourceLowestSoleMax,
            handError,
            worstHandFrame,
            frameCount);
    }

    private static double? SegmentDirectionError(
        Skeleton sourceRig,
        Vector3[] sourcePositions,
        Skeleton targetRig,
        Vector3[] targetPositions,
        LimbSegment segment)
    {
        var sourceParent = sourceRig.IndexOf(segment.Parent);
        var sourceChild = sourceRig.IndexOf(segment.Child);
        var targetParent = targetRig.IndexOf(segment.Parent);
        var targetChild = targetRig.IndexOf(segment.Child);
        if (sourceParent < 0 || sourceChild < 0 || targetParent < 0 || targetChild < 0)
        {
            return null;
        }

        var sourceVector = sourcePositions[sourceChild] - sourcePositions[sourceParent];
        var targetVector = targetPositions[targetChild] - targetPositions[targetParent];
        if (!IsFinite(sourceVector) || !IsFinite(targetVector))
        {
            return double.PositiveInfinity;
        }

        var sourceLength = sourceVector.Length();
        var targetLength = targetVector.Length();
        if (!(sourceLength > 1e-9f) || !(targetLength > 1e-9f))
        {
            return null;
        }

        var sourceUnit = sourceVector / sourceLength;
        var targetUnit = targetVector / targetLength;
        // 2 * atan2(|a - b|, |a + b|): exact zero for identical directions and no acos
        // amplification near 0, unlike acos(dot).
        var difference = (sourceUnit - targetUnit).Length();
        var sum = (sourceUnit + targetUnit).Length();
        return 2.0 * Math.Atan2(difference, sum) * (180.0 / Math.PI);
    }

    private static bool IsFinite(Vector3 value)
        => float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);

    private static double HorizontalDistance(Vector3 a, Vector3 b)
    {
        var dx = a.X - b.X;
        var dz = a.Z - b.Z;
        return Math.Sqrt(dx * dx + dz * dz);
    }

    private static double HorizontalDistance(Vector3 a, Vector3 b, Vector3 groundVelocity, int frames, float fps)
    {
        if (groundVelocity != Vector3.Zero && frames != 0)
        {
            a -= groundVelocity * (frames / fps);
        }

        return HorizontalDistance(a, b);
    }}
