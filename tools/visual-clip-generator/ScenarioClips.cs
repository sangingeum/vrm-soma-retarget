using System.Globalization;
using System.Numerics;
using System.Text;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Mapping;
using VrmSomaRetarget.Soma;
using VrmSomaRetarget.Vrm;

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

    // Grounding is calibrated on the humanis-default fixture, the character the scenario clips are
    // rendered on: the pose's rest-normalised rotations are transferred unchanged onto that
    // skeleton (the same forward kinematics the retarget applies) and the lowest of the measured
    // rest-mesh contact proxies is set on the floor plane. The SOMA skeleton alone cannot ground
    // the posed humanis-default body: its rest proportions differ (the SOMA upper-leg joint sits
    // 0.084 m below the hips where humanis-default's sits 0.040 m below, and its ankle is 0.062 m
    // above the sole where humanis-default's is 0.135 m), so a SOMA-space proxy puts the seated
    // humanis-default legs 4-5 cm above the floor and a pitched foot 2-3 cm below it.
    private static Skeleton? _groundSkeleton;
    private static string GroundSkeletonName = "humanis-default";

    // Rest-mesh contact points of humanis-default (model space, metres) with their linear-blend
    // skin weights, measured from the fixture (fixtures/humanis-default/humanis-default.vrm):
    // the shoe sole corners (heel and ball on the foot bone, blended into the shin and toes, and
    // the toe tip on the toes bone), the pelvis underside (crotch and the back of the pelvis) and
    // the leg profile radii below.
    private static readonly (Vector3 RestPoint, (HumanoidJoint Bone, float Weight)[] Influences)[] GroundContactPoints =
    {
        (new Vector3(0.0390f, 0.0005f, -0.0709f), new[] { (HumanoidJoint.LeftFoot, 0.86f), (HumanoidJoint.LeftLowerLeg, 0.14f) }),
        (new Vector3(0.0158f, 0.0017f, 0.0594f), new[] { (HumanoidJoint.LeftFoot, 0.68f), (HumanoidJoint.LeftToes, 0.32f) }),
        (new Vector3(0.0499f, 0.0482f, 0.1210f), new[] { (HumanoidJoint.LeftToes, 1.00f) }),
        (new Vector3(-0.0396f, 0.0005f, -0.0709f), new[] { (HumanoidJoint.RightFoot, 0.86f), (HumanoidJoint.RightLowerLeg, 0.14f) }),
        (new Vector3(-0.0163f, 0.0017f, 0.0594f), new[] { (HumanoidJoint.RightFoot, 0.68f), (HumanoidJoint.RightToes, 0.32f) }),
        (new Vector3(-0.0505f, 0.0482f, 0.1210f), new[] { (HumanoidJoint.RightToes, 1.00f) }),
        (new Vector3(0.0000f, 0.8425f, 0.0342f), new[] { (HumanoidJoint.Hips, 1.00f) }),
        (new Vector3(0.0350f, 0.8742f, -0.0820f), new[] { (HumanoidJoint.Hips, 0.523f), (HumanoidJoint.LeftUpperLeg, 0.477f) }),
        (new Vector3(-0.0356f, 0.8742f, -0.0820f), new[] { (HumanoidJoint.Hips, 0.523f), (HumanoidJoint.RightUpperLeg, 0.477f) }),
    };

    // Humanis-default thigh and shin radial extents (metres from the bone segment) in ten bins along
    // the bone, head to tail (the measured limb mesh extents of the fixture).
    private static readonly float[] ThighRadiiM = { 0.090f, 0.087f, 0.085f, 0.081f, 0.069f, 0.074f, 0.068f, 0.061f, 0.055f, 0.051f };
    private static readonly float[] ShinRadiiM = { 0.059f, 0.070f, 0.084f, 0.085f, 0.079f, 0.075f, 0.060f, 0.050f, 0.044f, 0.043f };

    /// <summary>Writes the four scenario clip JSON files into <paramref name="directory"/>.</summary>
    public static IReadOnlyList<string> WriteAll(string directory, string repoRoot)
    {
        Directory.CreateDirectory(directory);
        var fixture = Path.Combine(repoRoot, "fixtures", GroundSkeletonName, GroundSkeletonName + ".vrm");
        var model = VrmAdapter.ReadFile(fixture);
        if (!model.IsValid || model.Skeleton is null)
        {
            throw new InvalidOperationException("the grounding fixture could not be read: " + fixture);
        }

        _groundSkeleton = model.Skeleton;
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
    /// Grounds the pose on the floor plane: the pose's rest-normalised rotations are applied to the
    /// humanis-default skeleton (the same forward kinematics the retarget performs) and the lowest
    /// point of the rest-mesh contact proxies (the shoe sole corners, the pelvis underside and the
    /// thigh and shin profile spheres) is set on y = 0. Returns the root offset in SOMA units (the
    /// clip's root offset is scaled by the character's hip height when it is retargeted).
    /// </summary>
    private static Vector3 Ground(Dictionary<HumanoidJoint, Quaternion> n)
    {
        if (_groundSkeleton == null)
        {
            throw new InvalidOperationException("the grounding skeleton has not been loaded");
        }

        var skeleton = _groundSkeleton;
        var restRoot = skeleton.RestPosition(skeleton.RootIndex);
        var pose = skeleton.PoseFromNormalizedRotations(n, restRoot);
        var positions = skeleton.JointPositions(pose);
        var lowest = float.PositiveInfinity;
        foreach (var (restPoint, influences) in GroundContactPoints)
        {
            var y = 0f;
            foreach (var (bone, weight) in influences)
            {
                var index = skeleton.IndexOf(bone);
                if (index < 0)
                {
                    continue;
                }

                var delta = WorldDelta(n, bone);
                var offset = Rot(restPoint - skeleton.RestPosition(index), delta);
                y += weight * (positions[index].Y + offset.Y);
            }

            lowest = Math.Min(lowest, y);
        }

        foreach (var (head, tail, radii) in new[]
                 {
                     (HumanoidJoint.LeftUpperLeg, HumanoidJoint.LeftLowerLeg, ThighRadiiM),
                     (HumanoidJoint.RightUpperLeg, HumanoidJoint.RightLowerLeg, ThighRadiiM),
                     (HumanoidJoint.LeftLowerLeg, HumanoidJoint.LeftFoot, ShinRadiiM),
                     (HumanoidJoint.RightLowerLeg, HumanoidJoint.RightFoot, ShinRadiiM),
                 })
        {
            var a = skeleton.IndexOf(head);
            var b = skeleton.IndexOf(tail);
            if (a < 0 || b < 0)
            {
                continue;
            }

            for (var k = 0; k < radii.Length; k++)
            {
                var t = k / (float)radii.Length;
                var axisY = positions[a].Y + (positions[b].Y - positions[a].Y) * t;
                lowest = Math.Min(lowest, axisY - radii[k]);
            }
        }

        return new Vector3(0f, -lowest / skeleton.HipHeight, 0f);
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
        // Standing -> crouch -> seated on the floor; the grounding drops the hips as the thighs go
        // horizontal. The descent takes 42 frames and the rise through the stand-up clip the same
        // 42 frames so the shoulder-level body drop (0.78 m) keeps the arm-end capsules below the
        // 4 mm particle radius per substep.
        var seated = SeatedSpec();
        return Track(frame,
            (0, RestSpec()),
            (2, RestSpec()),
            (14, CrouchSpec()),
            (56, seated),
            (60, seated));
    }

    private static PoseSpec StandUp(int frame)
    {
        // Seated on the floor -> crouch -> standing: the reverse of SitOnFloor.
        var seated = SeatedSpec();
        return Track(frame,
            (0, seated),
            (4, seated),
            (46, CrouchSpec()),
            (58, RestSpec()),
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
        // Sitting on the floor with the legs forward: the pelvis stays upright (a reclined pelvis
        // pitches the flared skirt's waistband ring, which is pinned to the Hips bone, below the
        // floor and drags the cloth into the hips and thigh capsules) and the torso reclines
        // through the spine instead; the hands are propped on the floor beside the hips so the
        // sit/stand transition does not swing the arms far from the crouch's forward reach.
        return new PoseSpec
        {
            HipsPitch = 0f,
            HipsYaw = 0f,
            HipsRoll = 0f,
            SpinePitch = -52f,
            SpineYaw = 0f,
            SpineRoll = 0f,
            HeadPitch = 40f,
            HeadYaw = 0f,
            HeadRoll = 0f,
            LeftThighDir = Vector3.Normalize(new Vector3(0.12f, -0.02f, 0.99f)),
            LeftShinDir = Vector3.Normalize(new Vector3(0.05f, 0.00f, 0.999f)),
            LeftFootDir = Vector3.Normalize(new Vector3(0.04f, 0.42f, 0.91f)),
            RightThighDir = Vector3.Normalize(new Vector3(-0.12f, -0.02f, 0.99f)),
            RightShinDir = Vector3.Normalize(new Vector3(-0.05f, 0.00f, 0.999f)),
            RightFootDir = Vector3.Normalize(new Vector3(-0.04f, 0.42f, 0.91f)),
            LeftUpperArmDir = Vector3.Normalize(new Vector3(0.40f, -0.88f, -0.25f)),
            LeftForearmDir = Vector3.Normalize(new Vector3(0.30f, -0.28f, 0.91f)),
            RightUpperArmDir = Vector3.Normalize(new Vector3(-0.40f, -0.88f, -0.25f)),
            RightForearmDir = Vector3.Normalize(new Vector3(-0.30f, -0.28f, 0.91f)),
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
