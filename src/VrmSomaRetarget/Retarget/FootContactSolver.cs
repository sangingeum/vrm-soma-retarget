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
/// <para>
/// In-place mode (<see cref="ContactIkOptions.InPlace"/>): the clip's root is fixed horizontally
/// and the ground moves backwards under it. The contact-joint speed is then measured against the
/// ground velocity — the horizontal velocity of the ground in the model frame, explicit or
/// derived from the clip (<see cref="ResolveGroundVelocity"/>) — and a planted interval's anchor
/// travels with the ground, <c>anchor + groundVelocity * (f - intervalStart) / fps</c>, instead
/// of staying at a fixed model-space point. The root-height correction, the two-bone IK and the
/// linear blend are unchanged; on the blend frames the height target follows the source foot's
/// ankle gap plus toe offset instead of holding the planted interval's height, so a blend-out
/// does not pull a nearly straight leg toward a held low ankle while the source heel lifts.
/// </para>
/// <para>
/// Floor-clamp pass (<see cref="ContactIkOptions.FloorClamp"/>, default off): after the planted-foot
/// loop and just before the pose is built, each foot is evaluated by forward kinematics and, when
/// its sole points (the rest floor points under the foot and toe joints, carried by the foot's
/// world orientation) lie below the floor, lifted until the lowest sole point reaches <c>y = 0</c>
/// and solved by the same two-bone IK at full weight with the foot world orientation kept. The knee
/// pole stays on the FK knee's side of the hip-to-target line and takes the thigh's front when the
/// FK knee is near-straight. The pass does not depend on the planted classification or on
/// <see cref="ContactIkOptions.Enable"/>, so it can run alone or after the planted solve.
/// </para>
/// </remarks>
public static class FootContactSolver
{
    /// <summary>The four SOMA contact joints, in the order the E31 rule and the metrics use.</summary>
    public static IReadOnlyList<HumanoidJoint> ContactJoints { get; } = ValidationMetrics.ContactJoints;

    private static readonly HumanoidJoint[] Feet = { HumanoidJoint.LeftFoot, HumanoidJoint.RightFoot };

    /// <summary>
    /// Largest 3D thigh-direction rotation (degrees) that the floor-clamp pass absorbs through leg
    /// IK alone before lifting the root vertically to share the excess sole deficit. Keeps characters
    /// with high rest ankles or longer shins than thighs from folding their knees backward behind
    /// their hips during deep squats and floor sits while leaving characters and clips whose leg-only
    /// clamp stays within this bound unchanged.
    /// </summary>
    private const float MaxFloorClampThighRotationDegrees = 6.0f;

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

        var groundVelocity = options.InPlace
            ? ResolveGroundVelocityCore(source, sourcePositions, clip.Fps, options)
            : Vector3.Zero;
        return ResolvePlantedContactsCore(clip, source, sourcePositions, options, groundVelocity);
    }

    /// <summary>
    /// Returns the horizontal ground velocity the solve uses, in metres per second: zero when
    /// <see cref="ContactIkOptions.InPlace"/> is <c>false</c>; the explicit
    /// <see cref="ContactIkOptions.GroundVelocity"/> when one is given; otherwise derived from the
    /// clip.
    /// </summary>
    /// <remarks>
    /// The derived velocity is the stance-foot consensus of the height-band contact joint-frames.
    /// Every frame after the first and every contact joint whose gap <c>y - rest_y</c> lies in
    /// the E31 band <c>[-p_tol, h_tol]</c> votes with its horizontal velocity
    /// <c>((P(f) - P(f - 1)) * fps).xz</c>. The ground direction is the unit vector of the
    /// component-wise median vote; the votes that move along it (<c>dot(v, direction) &gt;= 0</c>)
    /// are projected onto it, and the ground speed is the 1-D consensus of those projections —
    /// the projection the most votes lie within <see cref="ContactTolerances.VelocityTolerance"/>
    /// of (ties go to the earliest vote), refined by the mean of its cluster until it settles.
    /// The result is <c>direction * speed</c>. A clip with no height-band vote moving along the
    /// median direction derives zero.
    /// </remarks>
    public static Vector3 ResolveGroundVelocity(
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

        if (!options.InPlace)
        {
            return Vector3.Zero;
        }

        if (options.GroundVelocity is { } explicitVelocity)
        {
            return explicitVelocity;
        }

        var sourcePositions = new Vector3[clip.FrameCount][];
        for (var frame = 0; frame < clip.FrameCount; frame++)
        {
            sourcePositions[frame] = source.JointPositions(sourcePoses[frame]);
        }

        return ResolveGroundVelocityCore(source, sourcePositions, clip.Fps, options);
    }

    private static IReadOnlyList<IReadOnlyCollection<HumanoidJoint>> ResolvePlantedContactsCore(
        SomaClip clip,
        Skeleton source,
        Vector3[][] sourcePositions,
        ContactIkOptions options,
        Vector3 groundVelocity)
    {
        var frameCount = clip.FrameCount;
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
                    var speed = options.InPlace
                        ? GroundSpeed(sourcePositions, index, frame, frameCount, clip.Fps, groundVelocity)
                        : Speed(sourcePositions, index, frame, frameCount, clip.Fps);
                    if (!float.IsFinite(gap) || !float.IsFinite(speed))
                    {
                        isPlanted = false;
                    }
                    else if (Contact.Classify(gap, speed, tolerances) == ContactState.Planted)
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
        if ((!options.Enable && !options.FloorClamp) || frameCount == 0)
        {
            var unchanged = new Pose[targetPoses.Count];
            for (var frame = 0; frame < targetPoses.Count; frame++)
            {
                unchanged[frame] = targetPoses[frame];
            }

            return unchanged;
        }

        var sourcePositions = new Vector3[frameCount][];
        var targetPositions = new Vector3[frameCount][];
        var targetWorld = new Quaternion[frameCount][];
        for (var frame = 0; frame < frameCount; frame++)
        {
            sourcePositions[frame] = source.JointPositions(sourcePoses[frame]);
            targetWorld[frame] = target.ForwardKinematics(targetPoses[frame], out targetPositions[frame]);
        }

        var groundVelocity = options.Enable && options.InPlace
            ? ResolveGroundVelocityCore(source, sourcePositions, clip.Fps, options)
            : Vector3.Zero;
        var planted = options.Enable
            ? ResolvePlantedContactsCore(clip, source, sourcePositions, options, groundVelocity)
            : EmptyPlantedContacts(frameCount);
        var anchorGroundVelocity = ScaleGroundVelocity(groundVelocity, source, target);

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

        var intervals = BuildFootIntervals(planted, frameCount, options.MinContactFrames, options.MaxGapMergeFrames);
        var anchors = BuildAnchors(intervals, targetPositions, targetWorld, target, frameCount);
        var heightTargets = new Dictionary<HumanoidJoint, float[]>();
        var holdBlendHeight = !(options.InPlace || options.FollowSourceBlendHeight);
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
                options.BlendFrames,
                holdBlendHeight);
        }

        Dictionary<HumanoidJoint, FootRollTarget[]?>? rollTargets = null;
        if (options.AllowFootRoll)
        {
            rollTargets = new Dictionary<HumanoidJoint, FootRollTarget[]?>();
            foreach (var foot in Feet)
            {
                rollTargets[foot] = BuildFootRollTargets(
                    foot,
                    planted,
                    source,
                    sourcePositions,
                    target,
                    targetWorld,
                    anchors[foot],
                    heightTargets[foot],
                    anchorGroundVelocity,
                    clip.Fps,
                    frameCount);
            }
        }

        if (options.Enable && options.MaxRootReachDropMetres > 0f)
        {
            ApplyReachRootDrop(
                target,
                targetPositions,
                anchors,
                heightTargets,
                rollTargets,
                rootShift,
                anchorGroundVelocity,
                clip.Fps,
                options);
        }

        // The floor-contact geometry of each foot (the rest sole points and the thigh's knee hinge
        // axis), used by the floor clamp and by the knee-side rule of the leg solve.
        var floorGeometry = new FootFloorGeometry[Feet.Length];
        for (var side = 0; side < Feet.Length; side++)
        {
            var foot = Feet[side];
            floorGeometry[side] = BuildFloorGeometry(
                target,
                target.IndexOf(UpperLegOf(foot)),
                target.IndexOf(foot),
                target.IndexOf(ToeOf(foot)));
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

            for (var side = 0; side < Feet.Length; side++)
            {
                var foot = Feet[side];
                var sourceFoot = source.IndexOf(foot);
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
                    options.SmoothBlendRamp,
                    anchorGroundVelocity,
                    clip.Fps,
                    out var anchorX,
                    out var anchorZ,
                    out var anchorFootWorld)
                    * footWeight;
                if (!(weight > 0f))
                {
                    continue;
                }

                weight = MathF.Min(1f, weight);

                Vector3 desired;
                if (rollTargets is not null
                    && rollTargets[foot] is { } perFrameRoll
                    && perFrameRoll[frame].HasOverride)
                {
                    var roll = perFrameRoll[frame];
                    desired = roll.DesiredAnkle;
                    anchorFootWorld = roll.FootWorld;
                }
                else
                {
                    var sourceGap = heightTargets[foot][frame];
                    desired = new Vector3(anchorX, target.RestPosition(footIndex).Y + sourceGap, anchorZ);
                }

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
                    options.MinKneeBendDegrees,
                    default,
                    false);
            }

            if (options.FloorClamp)
            {
                // Independent of the planted classification: lift each foot whose sole points (the
                // rest floor points under the foot and toe joints, carried by the foot's current
                // world orientation) are below the floor, so the sole plane touches y = 0 instead of
                // thigh backward past MaxFloorClampThighRotationDegrees (e.g. a deep squat or floor
                // sit on a rig whose rest ankle is high and whose shin is longer than its thigh),
                // lift the root vertically by the smallest amount that keeps both thighs within the
                // bound before solving each leg's remaining sole deficit.
                var preClampWorld = target.ForwardKinematics(new Pose(local, root), out var preClampPositions);
                var floorRootLift = ComputeFloorClampRootLift(
                    target,
                    preClampWorld,
                    preClampPositions,
                    floorGeometry,
                    options.MinKneeBendDegrees,
                    MaxFloorClampThighRotationDegrees);
                if (floorRootLift > 0f)
                {
                    root = new Vector3(root.X, root.Y + floorRootLift, root.Z);
                }

                // The forward kinematics is re-run per foot so the second foot is clamped against
                // the pose the first produced.
                for (var side = 0; side < Feet.Length; side++)
                {
                    var foot = Feet[side];
                    var footIndex = target.IndexOf(foot);
                    var upperIndex = target.IndexOf(UpperLegOf(foot));
                    var lowerIndex = target.IndexOf(LowerLegOf(foot));
                    if (footIndex < 0 || upperIndex < 0 || lowerIndex < 0)
                    {
                        continue;
                    }

                    var clampWorld = target.ForwardKinematics(new Pose(local, root), out var clampPositions);
                    var geometry = floorGeometry[side];
                    var lift = SoleFloorDeficit(clampWorld, clampPositions, footIndex, geometry);
                    if (lift > 0f)
                    {
                        SolveLeg(
                            target,
                            local,
                            clampWorld,
                            clampPositions,
                            upperIndex,
                            lowerIndex,
                            footIndex,
                            clampPositions[footIndex] + new Vector3(0f, lift, 0f),
                            clampWorld[footIndex],
                            1f,
                            options.MinKneeBendDegrees,
                            geometry.FrontLocal,
                            geometry.HasFront);
                    }
                }
            }

            var result = new Pose(local, root);
            solved.Add(result.WithJointPositions(target.JointPositions(result)));
        }

        return solved;
    }

    private static IReadOnlyList<IReadOnlyCollection<HumanoidJoint>> EmptyPlantedContacts(int frameCount)
    {
        var result = new IReadOnlyCollection<HumanoidJoint>[frameCount];
        for (var frame = 0; frame < frameCount; frame++)
        {
            result[frame] = Array.Empty<HumanoidJoint>();
        }

        return result;
    }

    /// <summary>
    /// Builds the planted intervals per foot from the union of the foot's and the toe's planted
    /// frames: a foot is in contact while either of its contact joints is planted. Optional gap
    /// bridging (<paramref name="maxGapMergeFrames"/>) merges brief dropout flickers before
    /// minimum-length filtering (<paramref name="minContactFrames"/>) removes spurious running or
    /// landing contact blips.
    /// </summary>
    private static Dictionary<HumanoidJoint, List<(int Start, int End)>> BuildFootIntervals(
        IReadOnlyList<IReadOnlyCollection<HumanoidJoint>> planted,
        int frameCount,
        int minContactFrames,
        int maxGapMergeFrames)
    {
        var intervals = new Dictionary<HumanoidJoint, List<(int Start, int End)>>();
        foreach (var foot in Feet)
        {
            var toe = ToeOf(foot);
            var raw = new List<(int Start, int End)>();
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
                    raw.Add((start, end));
                    start = -1;
                }
            }

            // 1. Bridge brief unplanted dropout gaps (<= maxGapMergeFrames) so a continuous stance
            //    or landing does not fracture into conflicting anchors.
            List<(int Start, int End)> merged;
            if (maxGapMergeFrames > 0 && raw.Count > 1)
            {
                merged = new List<(int Start, int End)>(raw.Count) { raw[0] };
                for (var i = 1; i < raw.Count; i++)
                {
                    var prev = merged[^1];
                    var curr = raw[i];
                    var gap = curr.Start - prev.End - 1;
                    if (gap <= maxGapMergeFrames)
                    {
                        merged[^1] = (prev.Start, curr.End);
                    }
                    else
                    {
                        merged.Add(curr);
                    }
                }
            }
            else
            {
                merged = raw;
            }

            // 2. Drop spurious short blips (< minContactFrames) that cause sudden running knee snaps.
            if (minContactFrames > 1 && merged.Count > 0)
            {
                var filtered = new List<(int Start, int End)>(merged.Count);
                for (var i = 0; i < merged.Count; i++)
                {
                    if (merged[i].End - merged[i].Start + 1 >= minContactFrames)
                    {
                        filtered.Add(merged[i]);
                    }
                }

                intervals[foot] = filtered;
            }
            else
            {
                intervals[foot] = merged;
            }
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
    /// lifts). The blend frames hold the height of the interval's nearest planted frame when
    /// <paramref name="holdBlendHeight"/> is true (the root-motion path) and follow the source
    /// foot's ankle gap plus the toe offset when it is false (the in-place path, where the anchor
    /// keeps travelling with the ground while the source foot swings).
    /// </summary>
    private static float[] BuildHeightTargets(
        HumanoidJoint foot,
        IReadOnlyList<IReadOnlyCollection<HumanoidJoint>> planted,
        Skeleton source,
        Vector3[][] sourcePositions,
        Skeleton target,
        List<FootAnchor> anchors,
        int frameCount,
        int blendFrames,
        bool holdBlendHeight)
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
                    result[frame] = holdBlendHeight ? firstTarget : ankleGap[frame] + delta[frame];
                }
            }

            var blendEnd = Math.Min(frameCount, anchor.End + 1 + blendFrames);
            for (var frame = anchor.End + 1; frame < blendEnd; frame++)
            {
                if (!isPlanted[frame])
                {
                    result[frame] = holdBlendHeight ? lastTarget : ankleGap[frame] + delta[frame];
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
    /// anchor; between two plants the overlapping ramps interpolate the anchors. In in-place mode
    /// an interval's anchor travels with the ground: its horizontal position at <paramref name="frame"/>
    /// is <c>anchor + groundVelocity * (frame - anchor.Start) / fps</c> (the velocity is already in
    /// the target rig's scale).
    /// </summary>
    private static float AnchorWeight(
        IReadOnlyList<FootAnchor> anchors,
        int frame,
        int blendFrames,
        bool smoothBlendRamp,
        Vector3 groundVelocity,
        float fps,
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
                var offset = GroundOffset(groundVelocity, frame - anchor.Start, fps);
                anchorX = anchor.X + offset.X;
                anchorZ = anchor.Z + offset.Z;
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

            if (smoothBlendRamp)
            {
                ramp = ramp * ramp * (3f - (2f * ramp));
            }

            var offset = GroundOffset(groundVelocity, frame - anchor.Start, fps);
            total += ramp;
            weightedX += (anchor.X + offset.X) * ramp;
            weightedZ += (anchor.Z + offset.Z) * ramp;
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

    private readonly record struct FootRollTarget(bool HasOverride, Vector3 DesiredAnkle, Quaternion FootWorld);

    /// <summary>
    /// Computes per-frame ankle position and foot world rotation targets when
    /// <see cref="ContactIkOptions.AllowFootRoll"/> is enabled, distinguishing heel-strike
    /// (foot-only), flat-foot (foot + toes), and toe-off (toes-only) sub-phases inside each
    /// planted interval. On toe-off frames the ball/toes pivot stays anchored at the continuous
    /// flat-stance toe position while the heel rolls naturally with the source FK orientation;
    /// on heel-strike frames the ankle stays anchored while the foot pitches into flat stance.
    /// </summary>
    private static FootRollTarget[]? BuildFootRollTargets(
        HumanoidJoint foot,
        IReadOnlyList<IReadOnlyCollection<HumanoidJoint>> planted,
        Skeleton source,
        Vector3[][] sourcePositions,
        Skeleton target,
        Quaternion[][] targetWorld,
        IReadOnlyList<FootAnchor> anchors,
        float[] heightTargets,
        Vector3 anchorGroundVelocity,
        float fps,
        int frameCount)
    {
        var footIndex = target.IndexOf(foot);
        var toe = ToeOf(foot);
        var toeIndex = target.IndexOf(toe);
        var sourceToe = source.IndexOf(toe);
        if (footIndex < 0 || toeIndex < 0 || sourceToe < 0 || anchors.Count == 0)
        {
            return null;
        }

        var restFootPos = target.RestPosition(footIndex);
        var restToePos = target.RestPosition(toeIndex);
        var restOffset = restToePos - restFootPos;
        var toeLocalOffset = QuaternionMath.Rotate(restOffset, QuaternionMath.Conjugate(target.RestWorldRotation(footIndex)));

        var result = new FootRollTarget[frameCount];
        foreach (var anchor in anchors)
        {
            var start = anchor.Start;
            var end = Math.Min(anchor.End, frameCount - 1);
            var len = end - start + 1;
            if (len <= 0)
            {
                continue;
            }

            // Classify each frame in the interval: flat (both planted), heel-only, or toe-only.
            var flatW = new float[len];
            var toePivotW = new float[len];
            var hasSubPhaseRoll = false;
            for (var k = 0; k < len; k++)
            {
                var f = start + k;
                var anklePlanted = Contains(planted[f], foot);
                var toePlanted = Contains(planted[f], toe);
                if (anklePlanted && toePlanted)
                {
                    flatW[k] = 1f;
                }
                else if (toePlanted && !anklePlanted)
                {
                    toePivotW[k] = 1f;
                    hasSubPhaseRoll = true;
                }
                else if (anklePlanted && !toePlanted)
                {
                    hasSubPhaseRoll = true;
                }
                else
                {
                    // Bridged gap frame: hold flat-stance lock.
                    flatW[k] = 1f;
                }
            }

            if (!hasSubPhaseRoll)
            {
                continue;
            }

            // Zero-phase smoothing across sub-phase boundaries prevents 1-frame pitch snaps.
            SmoothInPlaceZeroPhase(flatW, 0.45f);
            SmoothInPlaceZeroPhase(toePivotW, 0.45f);

            var flatToeOffset = QuaternionMath.Rotate(toeLocalOffset, anchor.Rotation);
            var anchorToeX = anchor.X + flatToeOffset.X;
            var anchorToeZ = anchor.Z + flatToeOffset.Z;

            for (var k = 0; k < len; k++)
            {
                var f = start + k;
                var groundOffset = GroundOffset(anchorGroundVelocity, f - start, fps);
                var fkFootWorld = targetWorld[f][footIndex];
                var rolledWorld = QuaternionMath.Slerp(fkFootWorld, anchor.Rotation, flatW[k]);
                var rolledToeOffset = QuaternionMath.Rotate(toeLocalOffset, rolledWorld);

                var anklePinned = new Vector3(
                    anchor.X + groundOffset.X,
                    restFootPos.Y + heightTargets[f],
                    anchor.Z + groundOffset.Z);

                var sourceToeGap = sourcePositions[f][sourceToe].Y - source.RestPosition(sourceToe).Y;
                var toePinnedAnkle = new Vector3(
                    anchorToeX + groundOffset.X - rolledToeOffset.X,
                    restToePos.Y + sourceToeGap - rolledToeOffset.Y,
                    anchorToeZ + groundOffset.Z - rolledToeOffset.Z);

                var desired = Vector3.Lerp(anklePinned, toePinnedAnkle, toePivotW[k]);
                result[f] = new FootRollTarget(true, desired, rolledWorld);
            }
        }

        return result;
    }

    private static void SmoothInPlaceZeroPhase(float[] values, float alpha)
    {
        for (var i = 1; i < values.Length; i++)
        {
            values[i] = values[i - 1] + (alpha * (values[i] - values[i - 1]));
        }

        for (var i = values.Length - 2; i >= 0; i--)
        {
            values[i] += alpha * (values[i + 1] - values[i]);
        }
    }

    /// <summary>
    /// Computes a smooth, reach-preserving vertical pelvis drop so active planted legs stay within
    /// <see cref="ContactIkOptions.MinKneeBendDegrees"/> reach during wide running strides, deep
    /// landings, or straight-leg stand-ups. Uses a smooth-step dilation envelope over
    /// <see cref="ContactIkOptions.BlendFrames"/> so every reach-saturated frame receives its full
    /// required drop while neighbouring frames ramp smoothly in and out.
    /// </summary>
    private static void ApplyReachRootDrop(
        Skeleton target,
        Vector3[][] targetPositions,
        Dictionary<HumanoidJoint, List<FootAnchor>> anchors,
        Dictionary<HumanoidJoint, float[]> heightTargets,
        Dictionary<HumanoidJoint, FootRollTarget[]?>? rollTargets,
        float[] rootShift,
        Vector3 anchorGroundVelocity,
        float fps,
        ContactIkOptions options)
    {
        var frameCount = rootShift.Length;
        if (frameCount == 0)
        {
            return;
        }

        var bend = options.MinKneeBendDegrees * (MathF.PI / 180f);
        var cosBend = MathF.Cos(bend);
        var maxDrop = options.MaxRootReachDropMetres;
        var rawDrop = new float[frameCount];

        for (var side = 0; side < Feet.Length; side++)
        {
            var foot = Feet[side];
            var footWeight = options.WeightFor(foot);
            if (!(footWeight > 0f))
            {
                continue;
            }

            var upperIndex = target.IndexOf(UpperLegOf(foot));
            var lowerIndex = target.IndexOf(LowerLegOf(foot));
            var footIndex = target.IndexOf(foot);
            if (upperIndex < 0 || lowerIndex < 0 || footIndex < 0)
            {
                continue;
            }

            var l1 = Vector3.Distance(target.RestPosition(upperIndex), target.RestPosition(lowerIndex));
            var l2 = Vector3.Distance(target.RestPosition(lowerIndex), target.RestPosition(footIndex));
            if (!(l1 > 1e-5f) || !(l2 > 1e-5f))
            {
                continue;
            }

            var maxReach = MathF.Sqrt((l1 * l1) + (l2 * l2) + (2f * l1 * l2 * cosBend));
            var maxReachSq = maxReach * maxReach;
            var footRestY = target.RestPosition(footIndex).Y;
            var footAnchors = anchors[foot];
            var footHeights = heightTargets[foot];
            FootRollTarget[]? footRolls = rollTargets is not null && rollTargets.TryGetValue(foot, out var r) ? r : null;

            for (var f = 0; f < frameCount; f++)
            {
                var weight = AnchorWeight(
                    footAnchors,
                    f,
                    options.BlendFrames,
                    options.SmoothBlendRamp,
                    anchorGroundVelocity,
                    fps,
                    out var anchorX,
                    out var anchorZ,
                    out _)
                    * footWeight;
                if (!(weight > 0f))
                {
                    continue;
                }

                weight = MathF.Min(1f, weight);

                Vector3 desired;
                if (footRolls is not null && footRolls[f].HasOverride)
                {
                    desired = footRolls[f].DesiredAnkle;
                }
                else
                {
                    desired = new Vector3(anchorX, footRestY + footHeights[f], anchorZ);
                }

                var hip = targetPositions[f][upperIndex];
                var hipY = hip.Y + rootShift[f];
                var dx = desired.X - hip.X;
                var dz = desired.Z - hip.Z;
                var horizSq = (dx * dx) + (dz * dz);

                float needed;
                if (horizSq < maxReachSq)
                {
                    var maxHipY = desired.Y + MathF.Sqrt(maxReachSq - horizSq);
                    needed = hipY > maxHipY ? (hipY - maxHipY) * weight : 0f;
                }
                else
                {
                    needed = hipY > desired.Y ? (hipY - desired.Y) * weight : 0f;
                }

                if (needed > maxDrop)
                {
                    needed = maxDrop;
                }

                if (needed > rawDrop[f])
                {
                    rawDrop[f] = needed;
                }
            }
        }

        // Zero-phase low-pass filter (matching the E32 root-height filter) anticipates and
        // releases the pelvis drop smoothly without V-corners or straight-knee velocity pops.
        SmoothInPlaceZeroPhase(rawDrop, options.RootHeightSmoothing);

        for (var f = 0; f < frameCount; f++)
        {
            rootShift[f] -= rawDrop[f];
        }
    }
    /// <summary>
    /// The floor-contact geometry of one foot from the target's rest pose: the foot-local vectors
    /// from the foot joint to the rest floor points under the foot and toe joints (the sole
    /// points) and the thigh-local flexion direction (the rest foot forward carried by the upper
    /// leg, the side the knee flexes toward).
    /// </summary>
    private readonly record struct FootFloorGeometry(
        Vector3 HeelLocal,
        Vector3 BallLocal,
        Vector3 FrontLocal,
        bool HasToe,
        bool HasFront);

    private static FootFloorGeometry BuildFloorGeometry(
        Skeleton target,
        int upperIndex,
        int footIndex,
        int toeIndex)
    {
        if (footIndex < 0)
        {
            return default;
        }

        var restFoot = target.RestPosition(footIndex);
        var restFootWorld = target.RestWorldRotation(footIndex);
        var restFootWorldInverse = QuaternionMath.Conjugate(restFootWorld);
        var heelLocal = QuaternionMath.Rotate(new Vector3(0f, -restFoot.Y, 0f), restFootWorldInverse);
        var hasToe = toeIndex >= 0;
        var ballLocal = Vector3.Zero;
        if (hasToe)
        {
            var restToe = target.RestPosition(toeIndex);
            ballLocal = QuaternionMath.Rotate(
                new Vector3(restToe.X - restFoot.X, -restFoot.Y, restToe.Z - restFoot.Z),
                restFootWorldInverse);
        }

        var frontLocal = Vector3.Zero;
        var hasFront = false;
        if (upperIndex >= 0)
        {
            var forward = hasToe
                ? new Vector3(
                    target.RestPosition(toeIndex).X - restFoot.X,
                    0f,
                    target.RestPosition(toeIndex).Z - restFoot.Z)
                : Vector3.UnitZ;
            if (forward.LengthSquared() > 1e-12f)
            {
                frontLocal = QuaternionMath.Rotate(
                    Vector3.Normalize(forward),
                    QuaternionMath.Conjugate(target.RestWorldRotation(upperIndex)));
                hasFront = true;
            }
        }

        return new FootFloorGeometry(heelLocal, ballLocal, frontLocal, hasToe, hasFront);
    }

    private static float SoleFloorDeficit(
        Quaternion[] world,
        Vector3[] positions,
        int footIndex,
        FootFloorGeometry geometry)
    {
        var footWorld = world[footIndex];
        var lowest = positions[footIndex].Y + QuaternionMath.Rotate(geometry.HeelLocal, footWorld).Y;
        if (geometry.HasToe)
        {
            lowest = MathF.Min(
                lowest,
                positions[footIndex].Y + QuaternionMath.Rotate(geometry.BallLocal, footWorld).Y);
        }

        return MathF.Max(0f, -lowest);
    }

    private static float ComputeFloorClampRootLift(
        Skeleton target,
        Quaternion[] world,
        Vector3[] positions,
        FootFloorGeometry[] floorGeometry,
        float minKneeBendDegrees,
        float maxThighRotationDegrees)
    {
        var requiredLift = 0f;
        for (var side = 0; side < Feet.Length; side++)
        {
            var foot = Feet[side];
            var footIndex = target.IndexOf(foot);
            var upperIndex = target.IndexOf(UpperLegOf(foot));
            var lowerIndex = target.IndexOf(LowerLegOf(foot));
            if (footIndex < 0 || upperIndex < 0 || lowerIndex < 0)
            {
                continue;
            }

            var geometry = floorGeometry[side];
            var lift = SoleFloorDeficit(world, positions, footIndex, geometry);
            if (!(lift > 0f))
            {
                continue;
            }

            var fullLegAngle = FloorClampThighRotationDegrees(
                target,
                world,
                positions,
                upperIndex,
                lowerIndex,
                footIndex,
                lift,
                0f,
                minKneeBendDegrees,
                geometry);
            if (!(fullLegAngle > maxThighRotationDegrees))
            {
                continue;
            }

            var low = 0f;
            var high = lift;
            for (var iteration = 0; iteration < 20; iteration++)
            {
                var mid = 0.5f * (low + high);
                var angle = FloorClampThighRotationDegrees(
                    target,
                    world,
                    positions,
                    upperIndex,
                    lowerIndex,
                    footIndex,
                    lift,
                    mid,
                    minKneeBendDegrees,
                    geometry);
                if (angle > maxThighRotationDegrees)
                {
                    low = mid;
                }
                else
                {
                    high = mid;
                }
            }

            requiredLift = MathF.Max(requiredLift, high);
        }

        return requiredLift;
    }

    private static float FloorClampThighRotationDegrees(
        Skeleton target,
        Quaternion[] world,
        Vector3[] positions,
        int upperIndex,
        int lowerIndex,
        int footIndex,
        float soleLift,
        float rootLift,
        float minKneeBendDegrees,
        FootFloorGeometry geometry)
    {
        var remainingLift = soleLift - rootLift;
        if (!(remainingLift > 1e-6f))
        {
            return 0f;
        }

        var hip = positions[upperIndex];
        var knee = positions[lowerIndex];
        var ankle = positions[footIndex];
        // Shifting the whole body up by rootLift keeps (knee - hip) and (ankle - hip) unchanged
        // while reducing the ankle's remaining vertical lift relative to the hip to (soleLift - rootLift).
        var desired = ankle + new Vector3(0f, remainingLift, 0f);
        if (!TrySolveKneePosition(
                target,
                world[upperIndex],
                hip,
                knee,
                upperIndex,
                lowerIndex,
                footIndex,
                desired,
                minKneeBendDegrees,
                geometry.FrontLocal,
                geometry.HasFront,
                out var solvedKnee,
                out _))
        {
            return 0f;
        }

        var upperOld = Vector3.Normalize(knee - hip);
        var upperNew = Vector3.Normalize(solvedKnee - hip);
        var dot = Math.Clamp(Vector3.Dot(upperOld, upperNew), -1f, 1f);
        return MathF.Acos(dot) * (180f / MathF.PI);
    }

    private static bool TrySolveKneePosition(
        Skeleton target,
        Quaternion upperWorld,
        Vector3 hip,
        Vector3 knee,
        int upperIndex,
        int lowerIndex,
        int footIndex,
        Vector3 desired,
        float minKneeBendDegrees,
        Vector3 frontLocal,
        bool hasFront,
        out Vector3 solvedKnee,
        out Vector3 solvedAnkle)
    {
        solvedKnee = knee;
        solvedAnkle = desired;

        var upperLength = Vector3.Distance(target.RestPosition(upperIndex), target.RestPosition(lowerIndex));
        var lowerLength = Vector3.Distance(target.RestPosition(lowerIndex), target.RestPosition(footIndex));
        if (!(upperLength > 1e-5f) || !(lowerLength > 1e-5f))
        {
            return false;
        }

        var toTarget = desired - hip;
        var distance = toTarget.Length();
        if (!(distance > 1e-6f) || !float.IsFinite(distance))
        {
            return false;
        }

        var axis = toTarget / distance;
        var bend = minKneeBendDegrees * (MathF.PI / 180f);
        var maxReach = MathF.Sqrt(
            upperLength * upperLength + lowerLength * lowerLength
            + 2f * upperLength * lowerLength * MathF.Cos(bend));
        var minReach = MathF.Abs(upperLength - lowerLength) + 1e-4f;
        var reach = MathF.Min(MathF.Max(distance, minReach), maxReach);

        // The knee pole. The planted solve (no front geometry) keeps the FK side: the perpendicular
        // component of the FK knee from the hip-to-target line, with the model forward as the
        // straight-leg fallback. The floor clamp passes the thigh's flexion direction too: the
        // knee is a hinge that flexes one way only, so a near-straight FK leg (a pole under 2% of
        // the thigh length) takes the flexion side of the line (the thigh's front projected off
        // it) instead of a noisy perpendicular.
        var kneeVector = knee - hip;
        var perpendicular = kneeVector - axis * Vector3.Dot(kneeVector, axis);
        Vector3 pole;
        if (hasFront)
        {
            var posedFront = QuaternionMath.Rotate(frontLocal, upperWorld);
            var frontPole = posedFront - axis * Vector3.Dot(posedFront, axis);
            var poleThreshold = 0.02f * upperLength;
            if (perpendicular.LengthSquared() > poleThreshold * poleThreshold)
            {
                pole = Vector3.Normalize(perpendicular);
            }
            else if (frontPole.LengthSquared() > 0.25f)
            {
                pole = Vector3.Normalize(frontPole);
            }
            else if (perpendicular.LengthSquared() > 1e-12f)
            {
                pole = Vector3.Normalize(perpendicular);
            }
            else
            {
                pole = ModelForwardPole(axis);
            }
        }
        else if (perpendicular.LengthSquared() > 1e-12f)
        {
            pole = Vector3.Normalize(perpendicular);
        }
        else
        {
            pole = ModelForwardPole(axis);
        }

        var along = (upperLength * upperLength - lowerLength * lowerLength + reach * reach) / (2f * reach);
        var heightSquared = MathF.Max(0f, upperLength * upperLength - along * along);
        var height = MathF.Sqrt(heightSquared);
        solvedKnee = hip + axis * along + pole * height;
        solvedAnkle = hip + axis * reach;
        return true;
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
        float minKneeBendDegrees,
        Vector3 frontLocal,
        bool hasFront)
    {
        var hip = positions[upperIndex];
        var knee = positions[lowerIndex];
        var ankle = positions[footIndex];

        if (!TrySolveKneePosition(
                target,
                world[upperIndex],
                hip,
                knee,
                upperIndex,
                lowerIndex,
                footIndex,
                desired,
                minKneeBendDegrees,
                frontLocal,
                hasFront,
                out var solvedKnee,
                out var solvedAnkle))
        {
            return;
        }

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

    /// <summary>
    /// The straight-leg pole fallback: the model's forward direction projected off the hip-to-target
    /// line, or a lateral direction when the line is along the forward axis.
    /// </summary>
    private static Vector3 ModelForwardPole(Vector3 axis)
    {
        var forward = Vector3.UnitZ - axis * Vector3.Dot(Vector3.UnitZ, axis);
        return forward.LengthSquared() > 1e-12f
            ? Vector3.Normalize(forward)
            : Vector3.Normalize(Vector3.Cross(axis, Vector3.UnitX));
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

    private static Vector3 ResolveGroundVelocityCore(
        Skeleton source,
        Vector3[][] sourcePositions,
        float fps,
        ContactIkOptions options)
    {
        if (options.GroundVelocity is { } explicitVelocity)
        {
            return explicitVelocity;
        }

        return DeriveGroundVelocity(source, sourcePositions, fps, options);
    }

    private static Vector3 DeriveGroundVelocity(
        Skeleton source,
        Vector3[][] sourcePositions,
        float fps,
        ContactIkOptions options)
    {
        var tolerances = options.Tolerances;
        var votes = new List<Vector3>();
        for (var frame = 1; frame < sourcePositions.Length; frame++)
        {
            for (var k = 0; k < ContactJoints.Count; k++)
            {
                var index = source.IndexOf(ContactJoints[k]);
                if (index < 0)
                {
                    continue;
                }

                var gap = sourcePositions[frame][index].Y - source.RestPosition(index).Y;
                if (gap < -tolerances.PenetrationTolerance || gap > tolerances.HeightTolerance)
                {
                    continue;
                }

                var velocity = (sourcePositions[frame][index] - sourcePositions[frame - 1][index]) * fps;
                votes.Add(new Vector3(velocity.X, 0f, velocity.Z));
            }
        }

        if (votes.Count == 0)
        {
            return Vector3.Zero;
        }

        var xs = new List<float>(votes.Count);
        var zs = new List<float>(votes.Count);
        for (var i = 0; i < votes.Count; i++)
        {
            xs.Add(votes[i].X);
            zs.Add(votes[i].Z);
        }

        var direction = new Vector3(Median(xs), 0f, Median(zs));
        if (direction.LengthSquared() <= 1e-12f)
        {
            return Vector3.Zero;
        }

        direction = Vector3.Normalize(direction);
        var projections = new List<float>();
        for (var i = 0; i < votes.Count; i++)
        {
            var projection = Vector3.Dot(votes[i], direction);
            if (projection >= 0f)
            {
                projections.Add(projection);
            }
        }

        if (projections.Count == 0)
        {
            return Vector3.Zero;
        }

        var radius = tolerances.VelocityTolerance;
        var best = projections[0];
        var bestCount = -1;
        for (var i = 0; i < projections.Count; i++)
        {
            var count = 0;
            for (var j = 0; j < projections.Count; j++)
            {
                if (MathF.Abs(projections[i] - projections[j]) <= radius)
                {
                    count++;
                }
            }

            if (count > bestCount)
            {
                bestCount = count;
                best = projections[i];
            }
        }

        for (var iteration = 0; iteration < 16; iteration++)
        {
            var sum = 0f;
            var total = 0;
            for (var i = 0; i < projections.Count; i++)
            {
                if (MathF.Abs(projections[i] - best) <= radius)
                {
                    sum += projections[i];
                    total++;
                }
            }

            if (total == 0)
            {
                break;
            }

            var next = sum / total;
            var movement = MathF.Abs(next - best);
            best = next;
            if (movement <= 1e-5f)
            {
                break;
            }
        }

        return direction * best;
    }

    private static float Median(List<float> values)
    {
        values.Sort();
        var middle = values.Count / 2;
        return values.Count % 2 == 0 ? 0.5f * (values[middle - 1] + values[middle]) : values[middle];
    }

    private static float GroundSpeed(
        Vector3[][] positions,
        int index,
        int frame,
        int frameCount,
        float fps,
        Vector3 groundVelocity)
    {
        if (frameCount <= 1)
        {
            return 0f;
        }

        var velocity = frame == 0
            ? (positions[1][index] - positions[0][index]) * fps
            : (positions[frame][index] - positions[frame - 1][index]) * fps;
        return (velocity - groundVelocity).Length();
    }

    private static Vector3 GroundOffset(Vector3 groundVelocity, int frames, float fps)
    {
        if (groundVelocity == Vector3.Zero || frames == 0)
        {
            return Vector3.Zero;
        }

        return groundVelocity * (frames / fps);
    }

    private static Vector3 ScaleGroundVelocity(Vector3 groundVelocity, Skeleton source, Skeleton target)
    {
        var sourceHipHeight = source.HipHeight;
        var targetHipHeight = target.HipHeight;
        if (!float.IsFinite(sourceHipHeight) || !(sourceHipHeight > 0f)
            || !float.IsFinite(targetHipHeight) || !(targetHipHeight > 0f))
        {
            return groundVelocity;
        }

        return groundVelocity * (targetHipHeight / sourceHipHeight);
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
