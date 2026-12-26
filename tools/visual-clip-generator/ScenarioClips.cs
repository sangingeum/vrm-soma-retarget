using System.Globalization;
using System.Numerics;
using System.Text;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Mapping;
using VrmSomaRetarget.Soma;

namespace VisualClipGenerator;

/// <summary>
/// Authors the four synthetic validation scenario clips of the skirt-cloth review round in the same
/// keyframe format as <c>source-clip.json</c>: 61 frames at 30 fps (2.0 s), one keyframe per frame
/// so the generator's slerp reproduces the authored pose exactly. Poses are eased between a small
/// set of control poses and grounded on the SOMA skeleton's own forward kinematics. These are
/// validation artifacts for the local Obi skirt-cloth rig, not README demo media.
///
/// - <c>arms_crossing</c>: both hands sweep across in front of the skirt, crossing at the centre;
/// - <c>hand_on_thigh</c>: the right hand is placed on the front of the right thigh and held (the
///   moving_chair hand-on-lap squeeze);
/// - <c>sit_on_floor</c>: standing to seated on the floor, legs forward, torso reclined so the
///   cloth drapes over the legs;
/// - <c>stand_up</c>: from the seated pose back to standing.
/// </summary>
public static class ScenarioClips
{
    public const float Fps = 30f;
    public const int FrameCount = 61;

    private static readonly Skeleton Soma = SomaAdapter.Skeleton;
    private static readonly Vector3[] Rest = Soma.JointPositions(Soma.PoseFromNormalizedRotations(new Dictionary<HumanoidJoint, Quaternion>()));

    // The rig's capsule radii in SOMA units (humanis-default is about 7 % shorter than SOMA):
    // used only to ground the authored poses on the floor plane.
    private const float HipsProxyRadius = 0.102f;
    private const float ThighProxyRadius = 0.098f;
    private const float ShinProxyRadius = 0.054f;
    private const float HeelBehindAnkle = 0.055f;
    private const float ToeTipAheadOfAnkle = 0.197f;

    /// <summary>Writes the four scenario clip JSON files into <paramref name="directory"/>.</summary>
    public static IReadOnlyList<string> WriteAll(string directory)
    {
        Directory.CreateDirectory(directory);
        PrintLandmarks();
        return new List<string>
        {
            WriteClip(Path.Combine(directory, "arms_crossing.json"), "arms_crossing", "Both hands sweep across in front of the skirt: from the arms-down rest pose the hands come forward, sweep across the front of the body, cross at the centre, sweep back and return to the sides (61 frames, 30 fps).", ArmsCrossing),
            WriteClip(Path.Combine(directory, "hand_on_thigh.json"), "hand_on_thigh", "The right hand comes down onto the front of the right thigh, presses the skirt against the thigh and holds (the moving_chair hand-on-lap squeeze), then lifts back to the side (61 frames, 30 fps).", HandOnThigh),
            WriteClip(Path.Combine(directory, "sit_on_floor.json"), "sit_on_floor", "Stands, lowers to a seated pose on the floor with the legs forward and the torso reclined, and holds so the skirt drapes over the legs and the floor (61 frames, 30 fps).", SitOnFloor),
            WriteClip(Path.Combine(directory, "stand_up.json"), "stand_up", "Starts in the seated pose on the floor, folds the legs under and rises to standing, then settles with the arms at the sides - the cloth recovering from the drape (61 frames, 30 fps).", StandUp),
        };
    }

    private static string WriteClip(string path, string name, string description, Func<int, PoseSpec> poseAt)
    {
        var builder = new StringBuilder();
        builder.Append("{\n");
        builder.Append("  \"name\": \"" + name + "\",\n");
        builder.Append("  \"description\": \"" + description + "\",\n");
        builder.Append("  \"rotationConvention\": \"A keyframe maps a SOMA joint name to an axis-angle in degrees. The rotation is the joint's rest-normalised rotation in the SOMA rest-world frame (the parent chain composes down the hierarchy); a joint not listed is at rest (identity).\",\n");
        builder.Append("  \"rootOffset\": \"Metres (x, y, z), added to the SOMA hips rest position. +Z is the model's forward, +Y is up.\",\n");
        builder.Append("  \"fps\": " + Fps.ToString(CultureInfo.InvariantCulture) + ",\n");
        builder.Append("  \"frameCount\": " + FrameCount.ToString(CultureInfo.InvariantCulture) + ",\n");
        builder.Append("  \"keyframes\": [\n");
        for (var frame = 0; frame < FrameCount; frame++)
        {
            var solved = Solve(poseAt(frame));
            builder.Append("    {\"frame\": " + frame.ToString(CultureInfo.InvariantCulture));
            builder.Append(", \"rootOffset\": [");
            builder.Append(solved.RootOffset.X.ToString("0.0000", CultureInfo.InvariantCulture) + ", ");
            builder.Append(solved.RootOffset.Y.ToString("0.0000", CultureInfo.InvariantCulture) + ", ");
            builder.Append(solved.RootOffset.Z.ToString("0.0000", CultureInfo.InvariantCulture));
            builder.Append("], \"rotations\": {");
            var first = true;
            foreach (var semantic in HumanoidMapping.SomaJointSemantics)
            {
                if (!solved.Rotations.TryGetValue(semantic, out var q))
                {
                    continue;
                }

                if (!TryAxisAngle(q, out var axis, out var degrees) || degrees < 0.01)
                {
                    continue;
                }

                if (!first)
                {
                    builder.Append(", ");
                }

                first = false;
                var jointName = HumanoidMapping.SomaJointName(semantic);
                builder.Append("\"" + jointName + "\": {\"axis\": [");
                builder.Append(axis.X.ToString("0.000000", CultureInfo.InvariantCulture) + ", ");
                builder.Append(axis.Y.ToString("0.000000", CultureInfo.InvariantCulture) + ", ");
                builder.Append(axis.Z.ToString("0.000000", CultureInfo.InvariantCulture) + "], \"degrees\": ");
                builder.Append(degrees.ToString("0.0000", CultureInfo.InvariantCulture) + "}");
            }

            builder.Append("}}" + (frame == FrameCount - 1 ? "\n" : ",\n"));
        }

        builder.Append("  ],\n");
        builder.Append("  \"phases\": [],\n");
        builder.Append("  \"captures\": []\n");
        builder.Append("}\n");
        File.WriteAllText(path, builder.ToString());
        Console.WriteLine("wrote " + path + ": " + name + ", " + FrameCount + " frames at " + Fps + " Hz");
        PrintSamples(name, poseAt);
        return path;
    }

    private static void PrintSamples(string name, Func<int, PoseSpec> poseAt)
    {
        foreach (var frame in new[] { 0, 8, 18, 23, 31, 40, 46, 60 })
        {
            var solved = Solve(poseAt(frame));
            var positions = Soma.JointPositions(Soma.PoseFromNormalizedRotations(solved.Rotations, Soma.RestPosition(Soma.RootIndex) + solved.RootOffset));
            var lh = positions[Soma.IndexOf(HumanoidJoint.LeftHand)];
            var lt = positions[Soma.IndexOf(HumanoidJoint.LeftHandMiddleEnd)];
            var rh = positions[Soma.IndexOf(HumanoidJoint.RightHand)];
            var rt = positions[Soma.IndexOf(HumanoidJoint.RightHandMiddleEnd)];
            var hips = positions[Soma.IndexOf(HumanoidJoint.Hips)];
            var chest = positions[Soma.IndexOf(HumanoidJoint.UpperChest)];
            var lf = positions[Soma.IndexOf(HumanoidJoint.LeftFoot)];
            var rk = positions[Soma.IndexOf(HumanoidJoint.RightLowerLeg)];
            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "{0} f{1}: hips ({2:0.000},{3:0.000},{4:0.000}) chestY {5:0.000} lHand ({6:0.000},{7:0.000},{8:0.000}) lTip ({9:0.000},{10:0.000},{11:0.000}) rHand ({12:0.000},{13:0.000},{14:0.000}) rTip ({15:0.000},{16:0.000},{17:0.000}) lFoot ({18:0.000},{19:0.000},{20:0.000}) rKnee ({21:0.000},{22:0.000},{23:0.000})",
                name, frame, hips.X, hips.Y, hips.Z, chest.Y,
                lh.X, lh.Y, lh.Z, lt.X, lt.Y, lt.Z, rh.X, rh.Y, rh.Z, rt.X, rt.Y, rt.Z, lf.X, lf.Y, lf.Z, rk.X, rk.Y, rk.Z));
        }
    }

    private static bool TryAxisAngle(Quaternion q, out Vector3 axis, out double degrees)
    {
        q = Quaternion.Normalize(q);
        if (q.W < 0f)
        {
            q = new Quaternion(-q.X, -q.Y, -q.Z, -q.W);
        }

        var w = Math.Clamp(q.W, -1.0, 1.0);
        var angle = 2.0 * Math.Acos(w);
        var s = Math.Sqrt(Math.Max(0.0, 1.0 - w * w));
        degrees = angle * 180.0 / Math.PI;
        if (s < 1e-6)
        {
            axis = Vector3.UnitX;
            return false;
        }

        axis = new Vector3(q.X / (float)s, q.Y / (float)s, q.Z / (float)s);
        return true;
    }

    // ---- pose description ------------------------------------------------------------------

    private sealed class PoseSpec
    {
        public float HipsPitch;
        public float HipsYaw;
        public float HipsRoll;
        public float SpinePitch;
        public float SpineYaw;
        public float SpineRoll;
        public float HeadPitch;
        public float HeadYaw;
        public float HeadRoll;
        public Vector3 LeftThighDir = new(0f, -1f, 0f);
        public Vector3 LeftShinDir = new(0f, -1f, 0f);
        public Vector3 LeftFootDir = new(0f, -0.30f, 0.95f);
        public Vector3 RightThighDir = new(0f, -1f, 0f);
        public Vector3 RightShinDir = new(0f, -1f, 0f);
        public Vector3 RightFootDir = new(0f, -0.30f, 0.95f);
        public Vector3 LeftUpperArmDir = new(0.21f, -0.98f, 0f);
        public Vector3 LeftForearmDir = new(0.17f, -0.97f, 0.18f);
        public Vector3 RightUpperArmDir = new(-0.21f, -0.98f, 0f);
        public Vector3 RightForearmDir = new(-0.17f, -0.97f, 0.18f);
        public float LeftHandPitch;
        public float RightHandPitch;
    }

    private static Quaternion X(double degrees) => Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)(degrees * Math.PI / 180.0));

    private static Quaternion Y(double degrees) => Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)(degrees * Math.PI / 180.0));

    private static Quaternion Z(double degrees) => Quaternion.CreateFromAxisAngle(Vector3.UnitZ, (float)(degrees * Math.PI / 180.0));

    private static Quaternion Mul(Quaternion a, Quaternion b) => QuaternionMath.Multiply(a, b);

    private static Quaternion Conj(Quaternion q) => QuaternionMath.Conjugate(q);

    private static Vector3 Rot(Vector3 v, Quaternion q) => QuaternionMath.Rotate(v, q);

    private static Vector3 RestDir(HumanoidJoint from, HumanoidJoint to)
        => Vector3.Normalize(Rest[Soma.IndexOf(to)] - Rest[Soma.IndexOf(from)]);

    private static Quaternion Aim(Vector3 restDirection, Vector3 targetDirection)
    {
        restDirection = Vector3.Normalize(restDirection);
        targetDirection = Vector3.Normalize(targetDirection);
        var dot = Vector3.Dot(restDirection, targetDirection);
        if (dot > 0.999999f)
        {
            return Quaternion.Identity;
        }

        if (dot < -0.999999f)
        {
            var axis = Vector3.Normalize(Math.Abs(restDirection.X) < 0.9f ? Vector3.Cross(restDirection, Vector3.UnitX) : Vector3.Cross(restDirection, Vector3.UnitY));
            return Quaternion.CreateFromAxisAngle(axis, MathF.PI);
        }

        var cross = Vector3.Cross(restDirection, targetDirection);
        return Quaternion.Normalize(new Quaternion(cross.X, cross.Y, cross.Z, 1f + dot));
    }

    private static Quaternion Euler(float pitch, float yaw, float roll)
        => Mul(Mul(Y(yaw), X(pitch)), Z(roll));

    private static Quaternion WorldDelta(Dictionary<HumanoidJoint, Quaternion> n, HumanoidJoint joint)
    {
        var chain = new List<HumanoidJoint>();
        var index = Soma.IndexOf(joint);
        while (index >= 0)
        {
            chain.Add(Soma.SemanticOf(index));
            index = Soma.ParentOf(index);
        }

        chain.Reverse();
        var q = Quaternion.Identity;
        foreach (var j in chain)
        {
            if (n.TryGetValue(j, out var r))
            {
                q = Mul(q, r);
            }
        }

        return q;
    }

    private static void SetWorldDelta(Dictionary<HumanoidJoint, Quaternion> n, HumanoidJoint joint, Quaternion worldDelta)
    {
        var parentIndex = Soma.ParentOf(Soma.IndexOf(joint));
        var parentDelta = parentIndex >= 0 ? WorldDelta(n, Soma.SemanticOf(parentIndex)) : Quaternion.Identity;
        n[joint] = Mul(Conj(parentDelta), worldDelta);
    }

    private sealed class SolvedPose
    {
        public Vector3 RootOffset;
        public Dictionary<HumanoidJoint, Quaternion> Rotations = new();
    }

    private static SolvedPose Solve(PoseSpec spec)
    {
        var n = new Dictionary<HumanoidJoint, Quaternion>();
        SetWorldDelta(n, HumanoidJoint.Hips, Euler(spec.HipsPitch, spec.HipsYaw, spec.HipsRoll));
        var spineStep = Euler(spec.SpinePitch / 3f, spec.SpineYaw / 3f, spec.SpineRoll / 3f);
        n[HumanoidJoint.Spine] = spineStep;
        n[HumanoidJoint.Chest] = spineStep;
        n[HumanoidJoint.UpperChest] = spineStep;
        var chestDelta = WorldDelta(n, HumanoidJoint.UpperChest);
        var headDelta = Euler(spec.HeadPitch, spec.HeadYaw, spec.HeadRoll);
        var neckRelative = Mul(Conj(chestDelta), headDelta);
        n[HumanoidJoint.Neck1] = Quaternion.Slerp(Quaternion.Identity, neckRelative, 1f / 3f);
        n[HumanoidJoint.Neck2] = Quaternion.Slerp(Quaternion.Identity, neckRelative, 1f / 3f);
        n[HumanoidJoint.Head] = Quaternion.Slerp(Quaternion.Identity, neckRelative, 1f / 3f);

        // Legs: world directions for thigh, shin and foot.
        SetWorldDelta(n, HumanoidJoint.LeftUpperLeg, Aim(RestDir(HumanoidJoint.LeftUpperLeg, HumanoidJoint.LeftLowerLeg), spec.LeftThighDir));
        SetWorldDelta(n, HumanoidJoint.LeftLowerLeg, Aim(RestDir(HumanoidJoint.LeftLowerLeg, HumanoidJoint.LeftFoot), spec.LeftShinDir));
        SetWorldDelta(n, HumanoidJoint.LeftFoot, Aim(RestDir(HumanoidJoint.LeftFoot, HumanoidJoint.LeftToes), spec.LeftFootDir));
        SetWorldDelta(n, HumanoidJoint.RightUpperLeg, Aim(RestDir(HumanoidJoint.RightUpperLeg, HumanoidJoint.RightLowerLeg), spec.RightThighDir));
        SetWorldDelta(n, HumanoidJoint.RightLowerLeg, Aim(RestDir(HumanoidJoint.RightLowerLeg, HumanoidJoint.RightFoot), spec.RightShinDir));
        SetWorldDelta(n, HumanoidJoint.RightFoot, Aim(RestDir(HumanoidJoint.RightFoot, HumanoidJoint.RightToes), spec.RightFootDir));

        // Arms: world deltas aimed along the authored directions.
        SetWorldDelta(n, HumanoidJoint.LeftUpperArm, Aim(RestDir(HumanoidJoint.LeftUpperArm, HumanoidJoint.LeftLowerArm), spec.LeftUpperArmDir));
        SetWorldDelta(n, HumanoidJoint.LeftLowerArm, Aim(RestDir(HumanoidJoint.LeftLowerArm, HumanoidJoint.LeftHand), spec.LeftForearmDir));
        SetWorldDelta(n, HumanoidJoint.LeftHand, Mul(WorldDelta(n, HumanoidJoint.LeftLowerArm), X(spec.LeftHandPitch)));
        SetWorldDelta(n, HumanoidJoint.RightUpperArm, Aim(RestDir(HumanoidJoint.RightUpperArm, HumanoidJoint.RightLowerArm), spec.RightUpperArmDir));
        SetWorldDelta(n, HumanoidJoint.RightLowerArm, Aim(RestDir(HumanoidJoint.RightLowerArm, HumanoidJoint.RightHand), spec.RightForearmDir));
        SetWorldDelta(n, HumanoidJoint.RightHand, Mul(WorldDelta(n, HumanoidJoint.RightLowerArm), X(spec.RightHandPitch)));

        var rootOffset = Ground(n);
        return new SolvedPose { RootOffset = rootOffset, Rotations = n };
    }

    /// <summary>
    /// Grounds the pose: the lowest sole, pelvis, thigh or shin proxy rests on the floor plane y = 0.
    /// The sole proxy is the DemoClip heel/toe proxy; the body proxies are the humanis-default
    /// capsule radii divided by its 0.934657 root scale.
    /// </summary>
    private static Vector3 Ground(Dictionary<HumanoidJoint, Quaternion> n)
    {
        var somaRootRest = Soma.RestPosition(Soma.RootIndex);
        var pose = Soma.PoseFromNormalizedRotations(n, somaRootRest);
        var positions = Soma.JointPositions(pose);
        var lowest = positions[Soma.IndexOf(HumanoidJoint.Hips)].Y - HipsProxyRadius;
        foreach (var (upper, lower, radius) in new[]
                 {
                     (HumanoidJoint.LeftUpperLeg, HumanoidJoint.LeftLowerLeg, ThighProxyRadius),
                     (HumanoidJoint.RightUpperLeg, HumanoidJoint.RightLowerLeg, ThighProxyRadius),
                     (HumanoidJoint.LeftLowerLeg, HumanoidJoint.LeftFoot, ShinProxyRadius),
                     (HumanoidJoint.RightLowerLeg, HumanoidJoint.RightFoot, ShinProxyRadius),
                 })
        {
            var a = positions[Soma.IndexOf(upper)];
            var b = positions[Soma.IndexOf(lower)];
            for (var s = 0; s <= 4; s++)
            {
                lowest = Math.Min(lowest, Vector3.Lerp(a, b, s / 4f).Y - radius);
            }
        }

        foreach (var foot in new[] { HumanoidJoint.LeftFoot, HumanoidJoint.RightFoot })
        {
            var footIndex = Soma.IndexOf(foot);
            var footPosition = positions[footIndex];
            var footDelta = WorldDelta(n, foot);
            var heel = Rot(new Vector3(0f, -Rest[footIndex].Y, -HeelBehindAnkle), footDelta);
            var toe = Rot(new Vector3(0f, -Rest[footIndex].Y, ToeTipAheadOfAnkle), footDelta);
            lowest = Math.Min(lowest, Math.Min(footPosition.Y + heel.Y, footPosition.Y + toe.Y));
        }

        return new Vector3(0f, -lowest, 0f);
    }

    private static void PrintLandmarks()
    {
        Console.WriteLine(string.Format(
            CultureInfo.InvariantCulture,
            "SOMA landmarks: hips ({0:0.000}, {1:0.000}, {2:0.000}); head ({3:0.000}, {4:0.000}, {5:0.000}); leftWrist ({6:0.000}, {7:0.000}, {8:0.000}); leftKnee ({9:0.000}, {10:0.000}, {11:0.000}); leftFoot ({12:0.000}, {13:0.000}, {14:0.000})",
            Rest[Soma.IndexOf(HumanoidJoint.Hips)].X, Rest[Soma.IndexOf(HumanoidJoint.Hips)].Y, Rest[Soma.IndexOf(HumanoidJoint.Hips)].Z,
            Rest[Soma.IndexOf(HumanoidJoint.Head)].X, Rest[Soma.IndexOf(HumanoidJoint.Head)].Y, Rest[Soma.IndexOf(HumanoidJoint.Head)].Z,
            Rest[Soma.IndexOf(HumanoidJoint.LeftHand)].X, Rest[Soma.IndexOf(HumanoidJoint.LeftHand)].Y, Rest[Soma.IndexOf(HumanoidJoint.LeftHand)].Z,
            Rest[Soma.IndexOf(HumanoidJoint.LeftLowerLeg)].X, Rest[Soma.IndexOf(HumanoidJoint.LeftLowerLeg)].Y, Rest[Soma.IndexOf(HumanoidJoint.LeftLowerLeg)].Z,
            Rest[Soma.IndexOf(HumanoidJoint.LeftFoot)].X, Rest[Soma.IndexOf(HumanoidJoint.LeftFoot)].Y, Rest[Soma.IndexOf(HumanoidJoint.LeftFoot)].Z));
        Console.WriteLine(string.Format(
            CultureInfo.InvariantCulture,
            "SOMA rest dirs: thigh ({0:0.000}, {1:0.000}, {2:0.000}); shin ({3:0.000}, {4:0.000}, {5:0.000}); foot ({6:0.000}, {7:0.000}, {8:0.000}); upperArm ({9:0.000}, {10:0.000}, {11:0.000}); forearm ({12:0.000}, {13:0.000}, {14:0.000})",
            RestDir(HumanoidJoint.LeftUpperLeg, HumanoidJoint.LeftLowerLeg).X, RestDir(HumanoidJoint.LeftUpperLeg, HumanoidJoint.LeftLowerLeg).Y, RestDir(HumanoidJoint.LeftUpperLeg, HumanoidJoint.LeftLowerLeg).Z,
            RestDir(HumanoidJoint.LeftLowerLeg, HumanoidJoint.LeftFoot).X, RestDir(HumanoidJoint.LeftLowerLeg, HumanoidJoint.LeftFoot).Y, RestDir(HumanoidJoint.LeftLowerLeg, HumanoidJoint.LeftFoot).Z,
            RestDir(HumanoidJoint.LeftFoot, HumanoidJoint.LeftToes).X, RestDir(HumanoidJoint.LeftFoot, HumanoidJoint.LeftToes).Y, RestDir(HumanoidJoint.LeftFoot, HumanoidJoint.LeftToes).Z,
            RestDir(HumanoidJoint.LeftUpperArm, HumanoidJoint.LeftLowerArm).X, RestDir(HumanoidJoint.LeftUpperArm, HumanoidJoint.LeftLowerArm).Y, RestDir(HumanoidJoint.LeftUpperArm, HumanoidJoint.LeftLowerArm).Z,
            RestDir(HumanoidJoint.LeftLowerArm, HumanoidJoint.LeftHand).X, RestDir(HumanoidJoint.LeftLowerArm, HumanoidJoint.LeftHand).Y, RestDir(HumanoidJoint.LeftLowerArm, HumanoidJoint.LeftHand).Z));
    }

    // ---- the four scenarios ----------------------------------------------------------------

    private static PoseSpec ArmsCrossing(int frame)
    {
        // Arms down -> both hands rise into the front of the skirt, sweep across to the opposite
        // side (crossing at the centre) and back, then return to the sides.
        return Track(frame,
            (0, RestSpec()),
            (8, RestSpec()),
            (18, FrontReachSpec()),
            (31, CrossReachSpec()),
            (43, FrontReachSpec()),
            (52, RestSpec()),
            (60, RestSpec()));
    }

    private static PoseSpec HandOnThigh(int frame)
    {
        // Right hand reaches down to the front of the right thigh, presses the skirt against it
        // and holds, then lifts back to the side.
        return Track(frame,
            (0, RestSpec()),
            (7, RestSpec()),
            (18, ThighReachSpec()),
            (23, ThighPressSpec()),
            (46, ThighPressSpec()),
            (54, ThighReachSpec()),
            (60, RestSpec()));
    }

    private static PoseSpec SitOnFloor(int frame)
    {
        // Standing -> crouch -> seated on the floor; the grounding proxy drops the hips as the
        // thighs go horizontal.
        var seated = SeatedSpec();
        return Track(frame,
            (0, RestSpec()),
            (8, RestSpec()),
            (24, CrouchSpec()),
            (38, seated),
            (60, seated));
    }

    private static PoseSpec StandUp(int frame)
    {
        // Seated on the floor -> crouch -> standing: the reverse of SitOnFloor.
        var seated = SeatedSpec();
        return Track(frame,
            (0, seated),
            (8, seated),
            (24, CrouchSpec()),
            (42, RestSpec()),
            (60, RestSpec()));
    }

    private static PoseSpec RestSpec()
    {
        var leftUpper = Rot(RestDir(HumanoidJoint.LeftUpperArm, HumanoidJoint.LeftLowerArm), Z(-78));
        var leftFore = Rot(RestDir(HumanoidJoint.LeftLowerArm, HumanoidJoint.LeftHand), Mul(Z(-78), Y(-12)));
        var rightUpper = Rot(RestDir(HumanoidJoint.RightUpperArm, HumanoidJoint.RightLowerArm), Z(78));
        var rightFore = Rot(RestDir(HumanoidJoint.RightLowerArm, HumanoidJoint.RightHand), Mul(Z(78), Y(12)));
        return new PoseSpec
        {
            HipsPitch = 0f,
            HipsYaw = 0f,
            HipsRoll = 0f,
            SpinePitch = 0f,
            SpineYaw = 0f,
            SpineRoll = 0f,
            HeadPitch = 0f,
            HeadYaw = 0f,
            HeadRoll = 0f,
            LeftThighDir = RestDir(HumanoidJoint.LeftUpperLeg, HumanoidJoint.LeftLowerLeg),
            LeftShinDir = RestDir(HumanoidJoint.LeftLowerLeg, HumanoidJoint.LeftFoot),
            LeftFootDir = RestDir(HumanoidJoint.LeftFoot, HumanoidJoint.LeftToes),
            RightThighDir = RestDir(HumanoidJoint.RightUpperLeg, HumanoidJoint.RightLowerLeg),
            RightShinDir = RestDir(HumanoidJoint.RightLowerLeg, HumanoidJoint.RightFoot),
            RightFootDir = RestDir(HumanoidJoint.RightFoot, HumanoidJoint.RightToes),
            LeftUpperArmDir = leftUpper,
            LeftForearmDir = leftFore,
            RightUpperArmDir = rightUpper,
            RightForearmDir = rightFore,
            LeftHandPitch = 0f,
            RightHandPitch = 0f,
        };
    }

    private static PoseSpec FrontReachSpec()
    {
        return new PoseSpec
        {
            HipsPitch = 0f,
            HipsYaw = 0f,
            HipsRoll = 0f,
            SpinePitch = 12f,
            SpineYaw = 0f,
            SpineRoll = 0f,
            HeadPitch = 0f,
            HeadYaw = 0f,
            HeadRoll = 0f,
            LeftThighDir = RestDir(HumanoidJoint.LeftUpperLeg, HumanoidJoint.LeftLowerLeg),
            LeftShinDir = RestDir(HumanoidJoint.LeftLowerLeg, HumanoidJoint.LeftFoot),
            LeftFootDir = RestDir(HumanoidJoint.LeftFoot, HumanoidJoint.LeftToes),
            RightThighDir = RestDir(HumanoidJoint.RightUpperLeg, HumanoidJoint.RightLowerLeg),
            RightShinDir = RestDir(HumanoidJoint.RightLowerLeg, HumanoidJoint.RightFoot),
            RightFootDir = RestDir(HumanoidJoint.RightFoot, HumanoidJoint.RightToes),
            LeftUpperArmDir = Vector3.Normalize(new Vector3(-0.12f, -0.95f, 0.28f)),
            LeftForearmDir = Vector3.Normalize(new Vector3(-0.10f, -0.93f, 0.34f)),
            RightUpperArmDir = Vector3.Normalize(new Vector3(0.12f, -0.95f, 0.28f)),
            RightForearmDir = Vector3.Normalize(new Vector3(0.10f, -0.93f, 0.34f)),
            LeftHandPitch = 0f,
            RightHandPitch = 0f,
        };
    }

    private static PoseSpec CrossReachSpec()
    {
        return new PoseSpec
        {
            HipsPitch = 0f,
            HipsYaw = 0f,
            HipsRoll = 0f,
            SpinePitch = 10f,
            SpineYaw = 0f,
            SpineRoll = 0f,
            HeadPitch = 0f,
            HeadYaw = 0f,
            HeadRoll = 0f,
            LeftThighDir = RestDir(HumanoidJoint.LeftUpperLeg, HumanoidJoint.LeftLowerLeg),
            LeftShinDir = RestDir(HumanoidJoint.LeftLowerLeg, HumanoidJoint.LeftFoot),
            LeftFootDir = RestDir(HumanoidJoint.LeftFoot, HumanoidJoint.LeftToes),
            RightThighDir = RestDir(HumanoidJoint.RightUpperLeg, HumanoidJoint.RightLowerLeg),
            RightShinDir = RestDir(HumanoidJoint.RightLowerLeg, HumanoidJoint.RightFoot),
            RightFootDir = RestDir(HumanoidJoint.RightFoot, HumanoidJoint.RightToes),
            LeftUpperArmDir = Vector3.Normalize(new Vector3(-0.42f, -0.85f, 0.32f)),
            LeftForearmDir = Vector3.Normalize(new Vector3(-0.50f, -0.82f, 0.30f)),
            RightUpperArmDir = Vector3.Normalize(new Vector3(0.42f, -0.85f, 0.32f)),
            RightForearmDir = Vector3.Normalize(new Vector3(0.50f, -0.82f, 0.30f)),
            LeftHandPitch = 0f,
            RightHandPitch = 0f,
        };
    }

    private static PoseSpec ThighReachSpec()
    {
        return new PoseSpec
        {
            SpinePitch = 6f,
            LeftUpperArmDir = RestSpec().LeftUpperArmDir,
            LeftForearmDir = RestSpec().LeftForearmDir,
            RightUpperArmDir = Vector3.Normalize(new Vector3(0.08f, -0.97f, 0.20f)),
            RightForearmDir = Vector3.Normalize(new Vector3(0.14f, -0.96f, 0.22f)),
        };
    }

    private static PoseSpec ThighPressSpec()
    {
        return new PoseSpec
        {
            SpinePitch = 10f,
            LeftUpperArmDir = RestSpec().LeftUpperArmDir,
            LeftForearmDir = RestSpec().LeftForearmDir,
            RightUpperArmDir = Vector3.Normalize(new Vector3(0.08f, -0.99f, 0.12f)),
            RightForearmDir = Vector3.Normalize(new Vector3(0.13f, -0.99f, 0.10f)),
        };
    }

    private static PoseSpec CrouchSpec()
    {
        return new PoseSpec
        {
            HipsPitch = -12f,
            HipsYaw = 0f,
            HipsRoll = 0f,
            SpinePitch = 22f,
            SpineYaw = 0f,
            SpineRoll = 0f,
            HeadPitch = 0f,
            HeadYaw = 0f,
            HeadRoll = 0f,
            LeftThighDir = Vector3.Normalize(new Vector3(0.14f, -0.60f, 0.79f)),
            LeftShinDir = Vector3.Normalize(new Vector3(0.04f, -0.95f, -0.30f)),
            LeftFootDir = new Vector3(0f, -0.30f, 0.95f),
            RightThighDir = Vector3.Normalize(new Vector3(-0.14f, -0.60f, 0.79f)),
            RightShinDir = Vector3.Normalize(new Vector3(-0.04f, -0.95f, -0.30f)),
            RightFootDir = new Vector3(0f, -0.30f, 0.95f),
            LeftUpperArmDir = Vector3.Normalize(new Vector3(0.34f, -0.82f, 0.46f)),
            LeftForearmDir = Vector3.Normalize(new Vector3(0.20f, -0.70f, 0.68f)),
            RightUpperArmDir = Vector3.Normalize(new Vector3(-0.34f, -0.82f, 0.46f)),
            RightForearmDir = Vector3.Normalize(new Vector3(-0.20f, -0.70f, 0.68f)),
            LeftHandPitch = 0f,
            RightHandPitch = 0f,
        };
    }

    private static PoseSpec SeatedSpec()
    {
        return new PoseSpec
        {
            HipsPitch = -52f,
            HipsYaw = 0f,
            HipsRoll = 0f,
            SpinePitch = -45f,
            SpineYaw = 0f,
            SpineRoll = 0f,
            HeadPitch = 80f,
            HeadYaw = 0f,
            HeadRoll = 0f,
            LeftThighDir = Vector3.Normalize(new Vector3(0.10f, 0.06f, 0.99f)),
            LeftShinDir = Vector3.Normalize(new Vector3(0.06f, -0.08f, 0.99f)),
            LeftFootDir = Vector3.Normalize(new Vector3(0.04f, 0.55f, 0.83f)),
            RightThighDir = Vector3.Normalize(new Vector3(-0.10f, 0.06f, 0.99f)),
            RightShinDir = Vector3.Normalize(new Vector3(-0.06f, -0.08f, 0.99f)),
            RightFootDir = Vector3.Normalize(new Vector3(-0.04f, 0.55f, 0.83f)),
            LeftUpperArmDir = Vector3.Normalize(new Vector3(0.60f, -0.55f, -0.55f)),
            LeftForearmDir = Vector3.Normalize(new Vector3(0.30f, -0.05f, 0.95f)),
            RightUpperArmDir = Vector3.Normalize(new Vector3(-0.60f, -0.55f, -0.55f)),
            RightForearmDir = Vector3.Normalize(new Vector3(-0.30f, -0.05f, 0.95f)),
            LeftHandPitch = 0f,
            RightHandPitch = 0f,
        };
    }

    private static PoseSpec Track(int frame, params (int Frame, PoseSpec Pose)[] keys)
    {
        if (frame <= keys[0].Frame)
        {
            return keys[0].Pose;
        }

        for (var i = 0; i + 1 < keys.Length; i++)
        {
            var a = keys[i];
            var b = keys[i + 1];
            if (frame > b.Frame)
            {
                continue;
            }

            var span = b.Frame - a.Frame;
            if (span <= 0)
            {
                return b.Pose;
            }

            return Blend(a.Pose, b.Pose, (frame - a.Frame) / (float)span);
        }

        return keys[keys.Length - 1].Pose;
    }

    private static PoseSpec Blend(PoseSpec a, PoseSpec b, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        var e = t * t * (3f - 2f * t);
        return new PoseSpec
        {
            HipsPitch = Lerp(a.HipsPitch, b.HipsPitch, e),
            HipsYaw = Lerp(a.HipsYaw, b.HipsYaw, e),
            HipsRoll = Lerp(a.HipsRoll, b.HipsRoll, e),
            SpinePitch = Lerp(a.SpinePitch, b.SpinePitch, e),
            SpineYaw = Lerp(a.SpineYaw, b.SpineYaw, e),
            SpineRoll = Lerp(a.SpineRoll, b.SpineRoll, e),
            HeadPitch = Lerp(a.HeadPitch, b.HeadPitch, e),
            HeadYaw = Lerp(a.HeadYaw, b.HeadYaw, e),
            HeadRoll = Lerp(a.HeadRoll, b.HeadRoll, e),
            LeftThighDir = Direction(a.LeftThighDir, b.LeftThighDir, e),
            LeftShinDir = Direction(a.LeftShinDir, b.LeftShinDir, e),
            LeftFootDir = Direction(a.LeftFootDir, b.LeftFootDir, e),
            RightThighDir = Direction(a.RightThighDir, b.RightThighDir, e),
            RightShinDir = Direction(a.RightShinDir, b.RightShinDir, e),
            RightFootDir = Direction(a.RightFootDir, b.RightFootDir, e),
            LeftUpperArmDir = Direction(a.LeftUpperArmDir, b.LeftUpperArmDir, e),
            LeftForearmDir = Direction(a.LeftForearmDir, b.LeftForearmDir, e),
            RightUpperArmDir = Direction(a.RightUpperArmDir, b.RightUpperArmDir, e),
            RightForearmDir = Direction(a.RightForearmDir, b.RightForearmDir, e),
            LeftHandPitch = Lerp(a.LeftHandPitch, b.LeftHandPitch, e),
            RightHandPitch = Lerp(a.RightHandPitch, b.RightHandPitch, e),
        };
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;

    private static Vector3 Direction(Vector3 a, Vector3 b, float t)
        => Vector3.Normalize(Vector3.Lerp(Vector3.Normalize(a), Vector3.Normalize(b), t));
}
