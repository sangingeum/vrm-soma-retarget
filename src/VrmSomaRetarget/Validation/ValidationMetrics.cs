using System.Numerics;
using VrmSomaRetarget.Canonical;

namespace VrmSomaRetarget.Validation;

/// <summary>
/// The within-rig validation metrics of DESIGN section 4.5 / MATH section 11.4: pose
/// reconstruction error, joint position error, bone length preservation, contact preservation and
/// round-trip consistency. They are regression tests for invertibility and consistency, not
/// retarget accuracy: see <see cref="SourceRelativeMetrics"/> and MATH section 11.7 for the
/// metrics that compare the target against the source across rigs. Every metric is a number in
/// metres or degrees, reported per joint and as a maximum; tests assert the bars of
/// <see cref="ValidationBars"/>.
/// </summary>
public static class ValidationMetrics
{
    /// <summary>
    /// Compares a reference pose and an actual pose on the <em>same</em> rig: world orientation
    /// error and joint position error per joint, and the bone length preservation of the actual
    /// pose. <paramref name="joints"/> restricts the comparison (default: every joint of the rig).
    /// Cross-rig positions are not comparable (MATH section 7.5); compare within one rig.
    /// </summary>
    public static ValidationReport Compare(
        Skeleton rig,
        Pose reference,
        Pose actual,
        IReadOnlyCollection<HumanoidJoint>? joints = null)
    {
        ArgumentNullException.ThrowIfNull(rig);
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentNullException.ThrowIfNull(actual);

        var referenceWorld = rig.ForwardKinematics(reference, out var referencePositions);
        var actualWorld = rig.ForwardKinematics(actual, out var actualPositions);

        var rotation = new Dictionary<HumanoidJoint, double>();
        var position = new Dictionary<HumanoidJoint, double>();
        double maxRotation = 0.0, maxPosition = 0.0;
        HumanoidJoint? worstRotation = null, worstPosition = null;

        for (var i = 0; i < rig.Count; i++)
        {
            var semantic = rig.SemanticOf(i);
            if (joints is not null && !joints.Contains(semantic))
            {
                continue;
            }

            var angle = QuaternionMath.AngleBetweenDegrees(referenceWorld[i], actualWorld[i]);
            if (!double.IsFinite(angle))
            {
                angle = double.PositiveInfinity;
            }

            double distance = Vector3.Distance(referencePositions[i], actualPositions[i]);
            if (!double.IsFinite(distance))
            {
                distance = double.PositiveInfinity;
            }

            rotation[semantic] = angle;
            position[semantic] = distance;
            if (angle > maxRotation)
            {
                maxRotation = angle;
                worstRotation = semantic;
            }

            if (distance > maxPosition)
            {
                maxPosition = distance;
                worstPosition = semantic;
            }
        }

        var (boneDeviation, worstBone) = BoneLengthDeviation(rig, actualPositions);
        return new ValidationReport(
            rotation, position, maxRotation, worstRotation, maxPosition, worstPosition, boneDeviation, worstBone);
    }

    /// <summary>
    /// The largest relative change of any parent-to-child bone length of <paramref name="actual"/>,
    /// compared with the rig's rest bone lengths: <c>| |P(child) - P(parent)| / L_rest - 1 |</c>.
    /// </summary>
    public static double MaxBoneLengthDeviation(Skeleton rig, Pose actual)
    {
        ArgumentNullException.ThrowIfNull(rig);
        ArgumentNullException.ThrowIfNull(actual);
        var positions = rig.JointPositions(actual);
        return BoneLengthDeviation(rig, positions).Deviation;
    }

    private static (double Deviation, HumanoidJoint? Worst) BoneLengthDeviation(Skeleton rig, Vector3[] positions)
    {
        double maxDeviation = 0.0;
        HumanoidJoint? worst = null;
        for (var i = 0; i < rig.Count; i++)
        {
            var parent = rig.ParentOf(i);
            if (parent < 0)
            {
                continue;
            }

            var rest = rig.BoneLength(parent, i);
            if (rest <= 0f)
            {
                continue;
            }

            var posed = Vector3.Distance(positions[parent], positions[i]);
            var deviation = Math.Abs(posed / rest - 1.0);
            if (!double.IsFinite(deviation))
            {
                deviation = double.PositiveInfinity;
            }

            if (deviation > maxDeviation)
            {
                maxDeviation = deviation;
                worst = rig.SemanticOf(i);
            }
        }

        return (maxDeviation, worst);
    }

    /// <summary>
    /// Contact preservation: for each SOMA contact joint (foot, toe) present on both rigs, the
    /// change of the joint's height relative to its own rest height between the source and the
    /// target pose — target gap minus source gap, where <c>gap = y - rest_y</c> is the signed
    /// height above the rig's own contact reference (MATH section 11.1). Measured and reported in
    /// v0.1; the bar is enforced in Phase 3.
    /// </summary>
    public static IReadOnlyDictionary<HumanoidJoint, double> ContactHeightChanges(
        Skeleton sourceRig, Pose sourcePose, Skeleton targetRig, Pose targetPose)
    {
        ArgumentNullException.ThrowIfNull(sourceRig);
        ArgumentNullException.ThrowIfNull(sourcePose);
        ArgumentNullException.ThrowIfNull(targetRig);
        ArgumentNullException.ThrowIfNull(targetPose);

        var sourcePositions = sourceRig.JointPositions(sourcePose);
        var targetPositions = targetRig.JointPositions(targetPose);
        var changes = new Dictionary<HumanoidJoint, double>();
        foreach (var contact in ContactJoints)
        {
            var sourceIndex = sourceRig.IndexOf(contact);
            var targetIndex = targetRig.IndexOf(contact);
            if (sourceIndex < 0 || targetIndex < 0)
            {
                continue;
            }

            var sourceGap = sourcePositions[sourceIndex].Y - sourceRig.RestPosition(sourceIndex).Y;
            var targetGap = targetPositions[targetIndex].Y - targetRig.RestPosition(targetIndex).Y;
            changes[contact] = targetGap - sourceGap;
        }

        return changes;
    }

    /// <summary>The four SOMA contact joints: left foot, left toes, right foot, right toes.</summary>
    public static IReadOnlyList<HumanoidJoint> ContactJoints { get; } = new[]
    {
        HumanoidJoint.LeftFoot, HumanoidJoint.LeftToes, HumanoidJoint.RightFoot, HumanoidJoint.RightToes,
    };
}
