using System.Globalization;
using System.Numerics;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Mapping;

namespace VrmSomaRetarget.Vrm;

/// <summary>
/// Re-poses a rest pose that is not a T-pose: when a limb segment on either side (upper arm,
/// forearm, thigh or shin) rests more than <see cref="VrmAdapter.RestPoseThresholdDegrees"/> away
/// from the canonical T-pose direction, the rest local rotation of the limb joint is turned so
/// the segment rests in the T-pose, and a warning diagnostic names the joint and the measured
/// angle (docs/MATH.md section 5.4).
/// </summary>
/// <remarks>
/// <para>
/// "T-pose" is the canonical rest bone direction of the SOMA-X v0.2.0 T-pose reference
/// (docs/MATH.md Appendix A): upper arm and forearm horizontal outward (left +X, right -X),
/// thigh and shin straight down (-Y). The rest direction of a segment is
/// <c>normalize(P_rest(child) - P_rest(joint))</c> from the skeleton's own rest forward
/// kinematics. A shortest-arc world rotation <c>C</c> that takes the measured direction to the
/// canonical one (<c>C d = d_canonical</c>) is applied on the left of the joint's world rest
/// orientation, <c>O'(b) = C O(b)</c>, and the rest local rotation becomes
/// <c>L'(b) = O(p)^T O'(b)</c>. The offset <c>t</c> is in the parent's rest frame and is not
/// changed; the turned world orientation carries the offset, and the children's rest offsets
/// with it.
/// </para>
/// <para>
/// Only the four limb segment joints per side are candidates. The shoulder, spine, neck and foot
/// rest directions already differ from SOMA anatomically (18-26, up to 15, 8-17 and 1-9 degrees)
/// and are left alone. The local rotations the retarget core returns are node-local rotations of
/// the hierarchy, independent of the rest local rotations, so they keep their value on the
/// original file.
/// </para>
/// </remarks>
internal static class RestPoseNormalizer
{
    // Parents before children: a turned upper arm or thigh carries the segment below it, so the
    // forearm or shin is measured again after the change.
    private static readonly (HumanoidJoint Joint, HumanoidJoint Child, Vector3 Canonical)[] LimbSegments =
    {
        (HumanoidJoint.LeftUpperArm, HumanoidJoint.LeftLowerArm, Vector3.UnitX),
        (HumanoidJoint.LeftLowerArm, HumanoidJoint.LeftHand, Vector3.UnitX),
        (HumanoidJoint.RightUpperArm, HumanoidJoint.RightLowerArm, -Vector3.UnitX),
        (HumanoidJoint.RightLowerArm, HumanoidJoint.RightHand, -Vector3.UnitX),
        (HumanoidJoint.LeftUpperLeg, HumanoidJoint.LeftLowerLeg, -Vector3.UnitY),
        (HumanoidJoint.LeftLowerLeg, HumanoidJoint.LeftFoot, -Vector3.UnitY),
        (HumanoidJoint.RightUpperLeg, HumanoidJoint.RightLowerLeg, -Vector3.UnitY),
        (HumanoidJoint.RightLowerLeg, HumanoidJoint.RightFoot, -Vector3.UnitY),
    };

    /// <summary>
    /// Normalises <paramref name="joints"/> in place: turns the rest local rotation of every limb
    /// joint whose rest segment direction deviates from the T-pose direction by more than the
    /// threshold, and appends one warning diagnostic per turned joint.
    /// </summary>
    public static void Normalize(JointDefinition[] joints, List<Diagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(joints);
        ArgumentNullException.ThrowIfNull(diagnostics);

        var indexOf = new Dictionary<HumanoidJoint, int>(joints.Length);
        for (var i = 0; i < joints.Length; i++)
        {
            indexOf[joints[i].Semantic] = i;
        }

        foreach (var (joint, child, canonical) in LimbSegments)
        {
            if (!indexOf.TryGetValue(joint, out var jointIndex) || !indexOf.TryGetValue(child, out var childIndex))
            {
                continue;
            }

            var rest = RestForwardKinematics(joints);
            var segment = rest.Positions[childIndex] - rest.Positions[jointIndex];
            var length = segment.Length();
            if (!float.IsFinite(length) || length <= 1e-6f)
            {
                continue;
            }

            var direction = segment / length;
            var angle = AngleDegrees(direction, canonical);
            if (!(angle > VrmAdapter.RestPoseThresholdDegrees))
            {
                continue;
            }

            var parentIndex = joints[jointIndex].ParentIndex;
            var world = QuaternionMath.Multiply(FromTo(direction, canonical), rest.Rotations[jointIndex]);
            var local = parentIndex < 0
                ? world
                : QuaternionMath.Multiply(QuaternionMath.Conjugate(rest.Rotations[parentIndex]), world);
            joints[jointIndex] = joints[jointIndex] with { RestRotation = QuaternionMath.Normalize(local) };

            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.RestPoseNormalized,
                DiagnosticSeverity.Warning,
                string.Format(
                    CultureInfo.InvariantCulture,
                    "The rest pose is not a T-pose: the '{0}' rest direction is {1:0.0} deg from the T-pose direction; its rest local rotation was turned so the segment rests in the T-pose (threshold {2:0.0} deg).",
                    HumanoidMapping.VrmBoneName(joint),
                    angle,
                    VrmAdapter.RestPoseThresholdDegrees),
                joint));
        }
    }

    private static (Quaternion[] Rotations, Vector3[] Positions) RestForwardKinematics(JointDefinition[] joints)
    {
        var count = joints.Length;
        var rotations = new Quaternion[count];
        var positions = new Vector3[count];
        for (var i = 0; i < count; i++)
        {
            var joint = joints[i];
            var parent = joint.ParentIndex;
            var local = QuaternionMath.Normalize(joint.RestRotation);
            if (parent < 0)
            {
                rotations[i] = local;
                positions[i] = joint.RestPosition;
            }
            else
            {
                rotations[i] = QuaternionMath.Multiply(rotations[parent], local);
                positions[i] = positions[parent] + QuaternionMath.Rotate(joint.RestPosition, rotations[parent]);
            }
        }

        return (rotations, positions);
    }

    /// <summary>The angle between two unit directions in degrees, <c>2 atan2(|a - b|, |a + b|)</c>.</summary>
    private static double AngleDegrees(Vector3 a, Vector3 b)
    {
        var difference = a - b;
        var sum = a + b;
        return 2.0 * Math.Atan2(difference.Length(), sum.Length()) * (180.0 / Math.PI);
    }

    /// <summary>The shortest-arc rotation that takes unit direction <paramref name="from"/> onto <paramref name="to"/>.</summary>
    private static Quaternion FromTo(Vector3 from, Vector3 to)
    {
        var dot = Math.Clamp(Vector3.Dot(from, to), -1f, 1f);
        if (dot > 1f - 1e-6f)
        {
            return Quaternion.Identity;
        }

        if (dot < -1f + 1e-6f)
        {
            var axis = Vector3.Normalize(MathF.Abs(from.X) < 0.9f
                ? Vector3.Cross(from, Vector3.UnitX)
                : Vector3.Cross(from, Vector3.UnitY));
            return Quaternion.CreateFromAxisAngle(axis, MathF.PI);
        }

        return Quaternion.Normalize(new Quaternion(Vector3.Cross(from, to), 1f + dot));
    }
}
