using System.Numerics;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Soma;
using VrmSomaRetarget.Validation;

namespace VrmSomaRetarget.Retarget;

/// <summary>
/// The foot-contact solve: contact classification with the E31 hysteresis fallback, per-foot planted
/// intervals with the planted-foot anchor, the E32 root-height correction (low-pass filtered) and an
/// analytic two-bone hip-knee-ankle IK with the knee direction taken from the FK pose, a near-full-
/// extension clamp, the landed foot orientation kept and a linear blend in and out.
/// </summary>
/// <remarks>
/// <para>
/// Legs only: the two-bone chain is <c>UpperLeg -> LowerLeg -> Foot</c> and the arm chains are not
/// touched. The solve is opt-in through <see cref="ContactIkOptions"/>; <see cref="TransferClip"/> without
/// options is unchanged.
/// </para>
/// <para>
/// For each frame and each of the four contact joints (<c>LeftFoot</c>, <c>LeftToes</c>,
/// <c>RightFoot</c>, <c>RightToes</c>) the contact set is the producer's label when the clip carries
/// one (the per-frame labels of <see cref="SomaClip.ContactLabelsPerFrame"/>, or the phase's planted set
/// when a frame has no label) and the E31 classification of MATH section 11.2 with hysteresis when it
/// does not. A maximal run of frames in which a foot or its toe is planted is a foot interval. The
/// target ankle is held at the horizontal position it lands on and at the height the source's contact
/// gap asks for (the ankle's own gap plus half of the toe-to-ankle mismatch); the target root height
/// is shifted by the low-pass-filtered E32 min-gap shift of the planted contacts' height error; and
/// the leg is solved analytically with the law of cosines to reach the ankle target, with the knee on
/// the FK side and the foot orientation kept at the FK orientation it landed with (the mean FK
/// orientation over the interval). The IK weight ramps in over
/// <see cref="ContactIkOptions.BlendFrames"/> frames before each interval and out over the same
/// number after it, and the world rotations of the upper leg, lower leg and foot are slerped from
/// the FK pose to the solved pose with that weight.
/// </para>
/// </remarks>
public static class FootContactSolver
{
    /// <summary>The four SOMA contact joints, in the order the E31 rule and the metrics use.</summary>
    public static IReadOnlyList<HumanoidJoint> ContactJoints { get; } = ValidationMetrics.ContactJoints;

    private static readonly HumanoidJoint[] Feet = { HumanoidJoint.LeftFoot, HumanoidJoint.RightFoot };

    /// <summary>
    /// Resolves the planted contact set of every frame of <paramref name="clip"/>: the producer's label
    /// when the frame carries one (its <see cref="SomaClip.ContactLabelsPerFrame"/> entry, or the planted
    /// set of the phase that covers it), otherwise the E31 classification of the source pose with
    /// hysteresis. A joint that is already planted stays planted while its gap lies within the E31
    /// height band widened by <see cref="ContactIkOptions.HysteresisHeight"/> and its speed is at most
    /// the E31 velocity tolerance plus <see cref="ContactIkOptions.HysteresisVelocity"/>.
    /// </summary>
    public static IReadOnlyList<IReadOnlyCollection<HumanoidJoint>> ResolvePlantedContacts(
        SomaClip clip,
        Skeleton source,
        IReadOnlyList<Pose> sourcePoses,
        ContactIkOptions? options = null)
    {
        Guard.NotNull(clip);
        Guard.NotNull(source);
        Guard.NotNull(sourcePoses);
        options ??= ContactIkOptions.Default;
        options.Validate();
        if (sourcePoses.Count != clip.FrameCount)
        {
            throw new ArgumentException(
                $"sourcePoses has {sourcePoses.Count} frames but the clip has {clip.FrameCount}.",
                nameof(sourcePoses));
        }

        var frameCount = clip.FrameCount;
        var sourcePositions = new Vector3[frameCount][];
        for (var frame = 0; frame < frameCount; frame++)
        {
            sourcePositions[frame] = source.JointPositions(sourcePoses[frame]);
        }

        var tolerances = options.Tolerances;
        var heightBand = tolerances.HeightTolerance + options.HysteresisHeight;
        var penetrationBand = tolerances.PenetrationTolerance + options.HysteresisHeight;
        var velocityBand = tolerances.VelocityTolerance + options.HysteresisVelocity;
        var wasPlanted = new bool[ContactJoints.Count];
        var result = new IReadOnlyCollection<HumanoidJoint>[frameCount];

        for (var frame = 0; frame < frameCount; frame++)
        {
            var labels = clip.ContactLabelsPerFrame?[frame] ?? PhaseLabels(clip, frame);
            var planted = new HashSet<HumanoidJoint>();
            for (var k = 0; k < ContactJoints.Count; k++)
            {
                var joint = ContactJoints[k];
                var index = source.IndexOf(joint);
                bool isPlanted;
                if (labels is not null)
                {
                    isPlanted = Contains(labels, joint);
                }
                else if (index < 0)
                {
                    isPlanted = false;
                }
                else
                {
                    var gap = sourcePositions[frame][index].Y - source.RestPosition(index).Y;
                    var speed = Speed(sourcePositions, index, frame, frameCount, clip.Fps);
                    if (Contact.Classify(gap, speed, tolerances) == ContactState.Planted)
                    {
                        isPlanted = true;
                    }
                    else if (wasPlanted[k])
                    {
                        isPlanted = gap >= -penetrationBand && gap <= heightBand && speed <= velocityBand;
                    }
                    else
                    {
                        isPlanted = false;
                    }
                }

                wasPlanted[k] = isPlanted;
                if (isPlanted)
                {
                    planted.Add(joint);
                }
            }

            result[frame] = planted;
        }

        return result;
    }

    /// <summary>
    /// Solves the foot contacts on <paramref name="targetPoses"/>: every planted leg is driven by a
    /// two-bone IK to its anchored foot target, the root height carries the filtered E32 shift and the
    /// IK is blended in and out over the blend frames. Returns new poses; the inputs are not changed.
    /// </summary>
    public static IReadOnlyList<Pose> Solve(
        SomaClip clip,
        Skeleton source,
        IReadOnlyList<Pose> sourcePoses,
        Skeleton target,
        IReadOnlyList<Pose> targetPoses,
        ContactIkOptions? options = null)
    {
        Guard.NotNull(clip);
        Guard.NotNull(source);
        Guard.NotNull(sourcePoses);
        Guard.NotNull(target);
        Guard.NotNull(targetPoses);
        options ??= ContactIkOptions.Default;
        options.Validate();
        if (sourcePoses.Count != clip.FrameCount)
        {
            throw new ArgumentException(
                $"sourcePoses has {sourcePoses.Count} frames but the clip has {clip.FrameCount}.",
                nameof(sourcePoses));
        }

        if (targetPoses.Count != clip.FrameCount)
        {
            throw new ArgumentException(
                $"targetPoses has {targetPoses.Count} frames but the clip has {clip.FrameCount}.",
                nameof(targetPoses));
        }

        var frameCount = clip.FrameCount;
        if (!options.Enable || frameCount == 0)
        {
            var unchanged = new Pose[targetPoses.Count];
            for (var frame = 0; frame < targetPoses.Count; frame++)
            {
                unchanged[frame] = targetPoses[frame];
            }

            return unchanged;
        }

        var planted = ResolvePlantedContacts(clip, source, sourcePoses, options);
        var sourcePositions = new Vector3[frameCount][];
        var targetPositions = new Vector3[frameCount][];
        var targetWorld = new Quaternion[frameCount][];
        for (var frame = 0; frame < frameCount; frame++)
        {
            sourcePositions[frame] = source.JointPositions(sourcePoses[frame]);
            targetWorld[frame] = target.ForwardKinematics(targetPoses[frame], out targetPositions[frame]);
        }

        // The E32 root-height correction: the min-gap shift of the planted target contacts' height
        // error (target gap minus source gap), low-pass filtered so the correction is smooth.
        var rawShift = new float[frameCount];
        var gaps = new List<float>(ContactJoints.Count);
        for (var frame = 0; frame < frameCount; frame++)
        {
            gaps.Clear();
            foreach (var joint in ContactJoints)
            {
                if (!Contains(planted[frame], joint))
                {
                    continue;
                }

                var targetIndex = target.IndexOf(joint);
                var sourceIndex = source.IndexOf(joint);
                if (targetIndex < 0 || sourceIndex < 0)
                {
                    continue;
                }

                var targetGap = targetPositions[frame][targetIndex].Y - target.RestPosition(targetIndex).Y;
                var sourceGap = sourcePositions[frame][sourceIndex].Y - source.RestPosition(sourceIndex).Y;
                gaps.Add(targetGap - sourceGap);
            }

            rawShift[frame] = Contact.MinGapShift(gaps);
        }

        var rootShift = new float[frameCount];
        var smoothing = options.RootHeightSmoothing;
        for (var frame = 0; frame < frameCount; frame++)
        {
            rootShift[frame] = frame == 0
                ? rawShift[0]
                : rootShift[frame - 1] + smoothing * (rawShift[frame] - rootShift[frame - 1]);
        }

        // The backward pass makes the low-pass zero-phase: the correction starts to move before a
        // contact begins and settles after it ends, instead of jumping at the interval edges.
        for (var frame = frameCount - 2; frame >= 0; frame--)
        {
            rootShift[frame] += smoothing * (rootShift[frame + 1] - rootShift[frame]);
        }

        var intervals = BuildFootIntervals(planted, frameCount);
        var anchors = BuildAnchors(intervals, targetPositions, targetWorld, target, frameCount);
        var heightTargets = new Dictionary<HumanoidJoint, float[]>();
        foreach (var foot in Feet)
        {
            heightTargets[foot] = BuildHeightTargets(
                foot,
                planted,
                source,
                sourcePositions,
                target,
                anchors[foot],
                frameCount,
                options.BlendFrames);
        }

        var solved = new List<Pose>(frameCount);
        for (var frame = 0; frame < frameCount; frame++)
        {
            var basePose = targetPoses[frame];
            var local = (Quaternion[])basePose.LocalRotations.Clone();
            var root = new Vector3(
                basePose.RootTranslation.X,
                basePose.RootTranslation.Y + rootShift[frame],
                basePose.RootTranslation.Z);
            var pose = new Pose(local, root);
            var world = target.ForwardKinematics(pose, out var positions);

            foreach (var foot in Feet)
            {
                var sourceFoot = source.IndexOf(foot);
                var toeJoint = ToeOf(foot);
                var upperIndex = target.IndexOf(UpperLegOf(foot));
                var lowerIndex = target.IndexOf(LowerLegOf(foot));
                var footIndex = target.IndexOf(foot);
                if (footIndex < 0 || upperIndex < 0 || lowerIndex < 0 || sourceFoot < 0)
                {
                    continue;
                }

                var footWeight = options.WeightFor(foot);
                if (!(footWeight > 0f))
                {
                    continue;
                }

                var weight = AnchorWeight(
                    anchors[foot],
                    frame,
                    options.BlendFrames,
                    out var anchorX,
                    out var anchorZ,
                    out var anchorFootWorld)
                    * footWeight;
                if (!(weight > 0f))
                {
                    continue;
                }

                weight = MathF.Min(1f, weight);

                var sourceGap = heightTargets[foot][frame];

                var desired = new Vector3(anchorX, target.RestPosition(footIndex).Y + sourceGap, anchorZ);
                SolveLeg(
                    target,
                    local,
                    world,
                    positions,
                    upperIndex,
                    lowerIndex,
                    footIndex,
                    desired,
                    anchorFootWorld,
                    weight,
                    options.MinKneeBendDegrees);
            }

            var result = new Pose(local, root);
            solved.Add(result.WithJointPositions(target.JointPositions(result)));
        }

        return solved;
    }

    /// <summary>
    /// Builds the planted intervals per foot from the union of the foot's and the toe's planted
    /// frames: a foot is in contact while either of its contact joints is planted.
    /// </summary>
    private static Dictionary<HumanoidJoint, List<(int Start, int End)>> BuildFootIntervals(
        IReadOnlyList<IReadOnlyCollection<HumanoidJoint>> planted,
        int frameCount)
    {
        var intervals = new Dictionary<HumanoidJoint, List<(int Start, int End)>>();
        foreach (var foot in Feet)
        {
            var toe = ToeOf(foot);
            var list = new List<(int Start, int End)>();
            var start = -1;
            for (var frame = 0; frame < frameCount; frame++)
            {
                var isPlanted = Contains(planted[frame], foot) || Contains(planted[frame], toe);
                if (isPlanted && start < 0)
                {
                    start = frame;
                }

                if (start >= 0 && (!isPlanted || frame == frameCount - 1))
                {
                    var end = isPlanted ? frame : frame - 1;
                    list.Add((start, end));
                    start = -1;
                }
            }

            intervals[foot] = list;
        }

        return intervals;
    }

    private readonly record struct FootAnchor(int Start, int End, float X, float Z, Quaternion Rotation, float Natural);

    /// <summary>
    /// The ankle height target of one foot at every frame, relative to the target's rest foot
    /// height. On a planted frame it is the source's ankle gap plus a toe-to-ankle offset: the foot
    /// keeps the orientation it landed with, so the source's ankle gap and the gap the toe asks for
    /// disagree by a mismatch c(f); the offset is half of c when both contact joints are planted
    /// (splitting the error between the two), the full c on a toe-only plant, and a half-life decay
    /// back to the ankle's own gap otherwise (so the target does not drop on the frame the toe
    /// lifts). The blend frames hold the height of the interval's nearest planted frame instead of
    /// following the source foot's swing.
    /// </summary>
    private static float[] BuildHeightTargets(
        HumanoidJoint foot,
        IReadOnlyList<IReadOnlyCollection<HumanoidJoint>> planted,
        Skeleton source,
        Vector3[][] sourcePositions,
        Skeleton target,
        List<FootAnchor> anchors,
        int frameCount,
        int blendFrames)
    {
        var result = new float[frameCount];
        var sourceFoot = source.IndexOf(foot);
        if (sourceFoot < 0 || frameCount == 0)
        {
            return result;
        }

        var toe = ToeOf(foot);
        var sourceToe = source.IndexOf(toe);
        var toeIndex = target.IndexOf(toe);
        var ankleGap = new float[frameCount];
        for (var frame = 0; frame < frameCount; frame++)
        {
            ankleGap[frame] = sourcePositions[frame][sourceFoot].Y - source.RestPosition(sourceFoot).Y;
        }

        var delta = new float[frameCount];
        if (sourceToe >= 0 && toeIndex >= 0)
        {
            var natural = new float[frameCount];
            foreach (var anchor in anchors)
            {
                for (var frame = anchor.Start; frame <= anchor.End && frame < frameCount; frame++)
                {
                    natural[frame] = anchor.Natural;
                }
            }

            var previous = 0f;
            for (var frame = 0; frame < frameCount; frame++)
            {
                var anklePlanted = Contains(planted[frame], foot);
                var toePlanted = Contains(planted[frame], toe);
                if (anklePlanted && toePlanted)
                {
                    var sourceToeGap = sourcePositions[frame][sourceToe].Y - source.RestPosition(sourceToe).Y;
                    previous = 0.5f * (sourceToeGap - ankleGap[frame] - natural[frame]);
                }
                else if (toePlanted)
                {
                    var sourceToeGap = sourcePositions[frame][sourceToe].Y - source.RestPosition(sourceToe).Y;
                    previous = sourceToeGap - ankleGap[frame] - natural[frame];
                }
                else
                {
                    previous *= 0.5f;
                }

                delta[frame] = previous;
            }
        }

        var isPlanted = new bool[frameCount];
        foreach (var anchor in anchors)
        {
            var last = Math.Min(anchor.End, frameCount - 1);
            for (var frame = anchor.Start; frame <= last; frame++)
            {
                result[frame] = ankleGap[frame] + delta[frame];
                isPlanted[frame] = true;
            }
        }

        foreach (var anchor in anchors)
        {
            var last = Math.Min(anchor.End, frameCount - 1);
            var firstTarget = result[anchor.Start];
            var lastTarget = result[last];
            var blendStart = Math.Max(0, anchor.Start - blendFrames);
            for (var frame = blendStart; frame < anchor.Start; frame++)
            {
                if (!isPlanted[frame])
                {
                    result[frame] = firstTarget;
                }
            }

            var blendEnd = Math.Min(frameCount, anchor.End + 1 + blendFrames);
            for (var frame = anchor.End + 1; frame < blendEnd; frame++)
            {
                if (!isPlanted[frame])
                {
                    result[frame] = lastTarget;
                }
            }
        }

        return result;
    }

    /// <summary>
    /// The anchor of every planted interval: the horizontal foot position at the interval's first
    /// frame, the mean FK foot world orientation over the interval and the toe-to-ankle gap offset
    /// of that mean orientation. The mean orientation is the planted foot's orientation: the FK
    /// orientation at each frame is kept by the transfer but the planted foot does not roll with the
    /// source, and the mean is the least-squares fit of the interval's FK orientations (so the toe's
    /// height target is balanced over the interval).
    /// </summary>
    private static Dictionary<HumanoidJoint, List<FootAnchor>> BuildAnchors(
        Dictionary<HumanoidJoint, List<(int Start, int End)>> intervals,
        Vector3[][] targetPositions,
        Quaternion[][] targetWorld,
        Skeleton target,
        int frameCount)
    {
        var anchors = new Dictionary<HumanoidJoint, List<FootAnchor>>();
        foreach (var foot in Feet)
        {
            var footIndex = target.IndexOf(foot);
            var toeIndex = target.IndexOf(ToeOf(foot));
            var list = new List<FootAnchor>();
            foreach (var (start, end) in intervals[foot])
            {
                if (footIndex < 0)
                {
                    list.Add(new FootAnchor(start, end, 0f, 0f, Quaternion.Identity, 0f));
                    continue;
                }

                var position = targetPositions[start][footIndex];
                var first = targetWorld[start][footIndex];
                double x = 0.0, y = 0.0, z = 0.0, w = 0.0;
                for (var frame = start; frame <= end && frame < frameCount; frame++)
                {
                    var rotation = targetWorld[frame][footIndex];
                    if (Quaternion.Dot(rotation, first) < 0f)
                    {
                        rotation = Quaternion.Negate(rotation);
                    }

                    x += rotation.X;
                    y += rotation.Y;
                    z += rotation.Z;
                    w += rotation.W;
                }

                var mean = QuaternionMath.Normalize(new Quaternion((float)x, (float)y, (float)z, (float)w));
                var natural = 0f;
                if (toeIndex >= 0)
                {
                    var restOffset = target.RestPosition(toeIndex) - target.RestPosition(footIndex);
                    var localOffset = QuaternionMath.Rotate(restOffset, QuaternionMath.Conjugate(target.RestWorldRotation(footIndex)));
                    natural = QuaternionMath.Rotate(localOffset, mean).Y - restOffset.Y;
                }

                list.Add(new FootAnchor(start, end, position.X, position.Z, mean, natural));
            }

            anchors[foot] = list;
        }

        return anchors;
    }

    /// <summary>
    /// The IK weight and the anchor of one foot at a frame. Every interval contributes its ramp
    /// weight (1 inside the planted interval, a linear ramp over the blend frames before and after
    /// it); the returned weight is the sum of the ramps (capped at 1 by the caller) and the anchor is
    /// the ramp-weighted mean of the interval anchors. A planted frame is pinned to its own
    /// interval's anchor at full weight, so a neighbouring interval's ramp never pulls it off the
    /// anchor; between two plants the overlapping ramps interpolate the anchors.
    /// </summary>
    private static float AnchorWeight(
        IReadOnlyList<FootAnchor> anchors,
        int frame,
        int blendFrames,
        out float anchorX,
        out float anchorZ,
        out Quaternion anchorFootWorld)
    {
        anchorX = 0f;
        anchorZ = 0f;
        anchorFootWorld = Quaternion.Identity;

        foreach (var anchor in anchors)
        {
            if (frame >= anchor.Start && frame <= anchor.End)
            {
                anchorX = anchor.X;
                anchorZ = anchor.Z;
                anchorFootWorld = anchor.Rotation;
                return 1f;
            }
        }

        var total = 0f;
        var weightedX = 0f;
        var weightedZ = 0f;
        Quaternion? rotation = null;
        foreach (var anchor in anchors)
        {
            float ramp;
            if (blendFrames > 0 && frame < anchor.Start && frame > anchor.Start - blendFrames)
            {
                ramp = (float)(frame - (anchor.Start - blendFrames)) / blendFrames;
            }
            else if (blendFrames > 0 && frame > anchor.End && frame < anchor.End + blendFrames)
            {
                ramp = 1f - (float)(frame - anchor.End) / blendFrames;
            }
            else
            {
                continue;
            }

            if (ramp <= 0f)
            {
                continue;
            }

            total += ramp;
            weightedX += anchor.X * ramp;
            weightedZ += anchor.Z * ramp;
            rotation = rotation is null
                ? anchor.Rotation
                : QuaternionMath.Slerp(rotation.Value, anchor.Rotation, ramp / total);
        }

        if (total <= 0f)
        {
            return 0f;
        }

        anchorX = weightedX / total;
        anchorZ = weightedZ / total;
        anchorFootWorld = rotation ?? Quaternion.Identity;
        return total;
    }

    private static void SolveLeg(
        Skeleton target,
        Quaternion[] local,
        Quaternion[] world,
        Vector3[] positions,
        int upperIndex,
        int lowerIndex,
        int footIndex,
        Vector3 desired,
        Quaternion anchorFootWorld,
        float weight,
        float minKneeBendDegrees)
    {
        var hip = positions[upperIndex];
        var knee = positions[lowerIndex];
        var ankle = positions[footIndex];

        var upperLength = Vector3.Distance(target.RestPosition(upperIndex), target.RestPosition(lowerIndex));
        var lowerLength = Vector3.Distance(target.RestPosition(lowerIndex), target.RestPosition(footIndex));
        if (!(upperLength > 1e-5f) || !(lowerLength > 1e-5f))
        {
            return;
        }

        var toTarget = desired - hip;
        var distance = toTarget.Length();
        if (!(distance > 1e-6f) || !float.IsFinite(distance))
        {
            return;
        }

        var axis = toTarget / distance;
        var bend = minKneeBendDegrees * (MathF.PI / 180f);
        var maxReach = MathF.Sqrt(
            upperLength * upperLength + lowerLength * lowerLength
            + 2f * upperLength * lowerLength * MathF.Cos(bend));
        var minReach = MathF.Abs(upperLength - lowerLength) + 1e-4f;
        var reach = MathF.Min(MathF.Max(distance, minReach), maxReach);

        // The knee stays on the side it has on the FK pose: the perpendicular component of the FK
        // knee from the hip-to-target line. A completely straight FK leg falls back to the model's
        // forward direction.
        var kneeVector = knee - hip;
        var perpendicular = kneeVector - axis * Vector3.Dot(kneeVector, axis);
        Vector3 pole;
        if (perpendicular.LengthSquared() > 1e-12f)
        {
            pole = Vector3.Normalize(perpendicular);
        }
        else
        {
            var forward = Vector3.UnitZ - axis * Vector3.Dot(Vector3.UnitZ, axis);
            pole = forward.LengthSquared() > 1e-12f
                ? Vector3.Normalize(forward)
                : Vector3.Normalize(Vector3.Cross(axis, Vector3.UnitX));
        }

        var along = (upperLength * upperLength - lowerLength * lowerLength + reach * reach) / (2f * reach);
        var heightSquared = MathF.Max(0f, upperLength * upperLength - along * along);
        var height = MathF.Sqrt(heightSquared);
        var solvedKnee = hip + axis * along + pole * height;
        var solvedAnkle = hip + axis * reach;

        var upperOld = Vector3.Normalize(knee - hip);
        var upperNew = Vector3.Normalize(solvedKnee - hip);
        var lowerOld = Vector3.Normalize(ankle - knee);
        var lowerNew = Vector3.Normalize(solvedAnkle - solvedKnee);

        var upperWorldSolved = QuaternionMath.Multiply(QuaternionFromTo(upperOld, upperNew), world[upperIndex]);
        var lowerWorldSolved = QuaternionMath.Multiply(QuaternionFromTo(lowerOld, lowerNew), world[lowerIndex]);

        var upperWorld = QuaternionMath.Slerp(world[upperIndex], upperWorldSolved, weight);
        var lowerWorld = QuaternionMath.Slerp(world[lowerIndex], lowerWorldSolved, weight);
        var footWorld = QuaternionMath.Slerp(world[footIndex], anchorFootWorld, weight);
        var parent = target.ParentOf(upperIndex);
        var parentWorld = parent >= 0 ? world[parent] : Quaternion.Identity;

        local[upperIndex] = QuaternionMath.Multiply(QuaternionMath.Conjugate(parentWorld), upperWorld);
        local[lowerIndex] = QuaternionMath.Multiply(QuaternionMath.Conjugate(upperWorld), lowerWorld);
        local[footIndex] = QuaternionMath.Multiply(QuaternionMath.Conjugate(lowerWorld), footWorld);
    }

    private static Quaternion QuaternionFromTo(Vector3 from, Vector3 to)
    {
        var a = Vector3.Normalize(from);
        var b = Vector3.Normalize(to);
        var dot = Vector3.Dot(a, b);
        if (dot > 0.9999999f)
        {
            return Quaternion.Identity;
        }

        if (dot < -0.9999999f)
        {
            var axis = Vector3.Cross(Vector3.UnitX, a);
            if (axis.LengthSquared() < 1e-8f)
            {
                axis = Vector3.Cross(Vector3.UnitY, a);
            }

            axis = Vector3.Normalize(axis);
            return Quaternion.CreateFromAxisAngle(axis, MathF.PI);
        }

        var cross = Vector3.Cross(a, b);
        return Quaternion.Normalize(new Quaternion(cross.X, cross.Y, cross.Z, 1f + dot));
    }

    private static HumanoidJoint UpperLegOf(HumanoidJoint foot)
        => foot == HumanoidJoint.LeftFoot ? HumanoidJoint.LeftUpperLeg : HumanoidJoint.RightUpperLeg;

    private static HumanoidJoint LowerLegOf(HumanoidJoint foot)
        => foot == HumanoidJoint.LeftFoot ? HumanoidJoint.LeftLowerLeg : HumanoidJoint.RightLowerLeg;

    private static HumanoidJoint ToeOf(HumanoidJoint foot)
        => foot == HumanoidJoint.LeftFoot ? HumanoidJoint.LeftToes : HumanoidJoint.RightToes;

    private static IReadOnlyCollection<HumanoidJoint>? PhaseLabels(SomaClip clip, int frame)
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

    private static float Speed(Vector3[][] positions, int index, int frame, int frameCount, float fps)
    {
        if (frameCount <= 1)
        {
            return 0f;
        }

        var other = frame == 0 ? 1 : frame - 1;
        return Vector3.Distance(positions[frame][index], positions[other][index]) * fps;
    }

    private static bool Contains(IReadOnlyCollection<HumanoidJoint> set, HumanoidJoint joint)
    {
        foreach (var item in set)
        {
            if (item == joint)
            {
                return true;
            }
        }

        return false;
    }
}
