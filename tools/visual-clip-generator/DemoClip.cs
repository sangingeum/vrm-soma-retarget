using System.Globalization;
using System.Numerics;
using System.Text;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Mapping;
using VrmSomaRetarget.Soma;

namespace VisualClipGenerator;

/// <summary>
/// Authors the natural demo clip in the same keyframe format as <c>source-clip.json</c>: a walk
/// cycle of two strides at 30 fps in SOMA rest-normalised rotation space, with alternating
/// hip/knee/ankle flexion, opposite arm swing, counter-rotating torso, a hip bob that follows the
/// foot roll and a straight root advance. The clip is an authored procedural animation, not
/// motion capture and not model-generated, and the library has no foot IK: the leg angles and the
/// root speed are chosen so that the stance foot roughly holds its ground, not exactly.
///
/// Every joint angle is a periodic function of the gait phase p (0 = left heel strike, 1 = the
/// next left heel strike). The thigh sweeps nearly linearly through stance to match the constant
/// root speed, the knee flexes through swing and the foot rolls heel-to-toe. The root height is
/// solved from the skeleton's own forward kinematics so that the lowest sole proxy (heel or toe
/// tip of either foot) rests on the ground frame by frame. Keyframes are sampled every
/// <see cref="KeyEveryFrames"/> frames; the generator slerps between them.
/// </summary>
public static class DemoClip
{
    public const string ClipName = "soma_walk_demo";
    public const string InPlaceClipName = "soma_walk_demo_inplace";
    public const float Fps = 30f;
    public const int CycleFrames = 45;
    public const int CycleCount = 2;
    public const int FrameCount = CycleFrames * CycleCount + 1;
    public const int KeyEveryFrames = 1;
    public const float StrideMetres = 1.20f;

    private const double HipSwingDeg = 24.0;
    private const double ArmSwingDeg = 25.0;
    private const double ArmDownDeg = 80.5;
    private const double ArmOutClearanceDeg = 3.0;
    private const double ArmPhaseLag = 0.04;
    private const double ElbowBaseDeg = 11.0;
    private const double ElbowSwingDeg = 23.0;
    private const double ShoulderYawDeg = 3.5;
    private const double ShoulderDropDeg = 1.5;
    private const double WristRelaxRollDeg = 4.0;
    private const double WristSwingPitchDeg = 5.0;
    private const double PelvisYawDeg = 4.0;
    private const double PelvisRollDeg = 2.0;
    private const double PelvisPitchDeg = 0.0;
    private const double TorsoYawSpineDeg = 3.2;
    private const double TorsoYawChestDeg = 3.4;
    private const double TorsoYawUpperChestDeg = 3.0;
    private const double TorsoLeanSpineDeg = 3.2;
    private const double TorsoLeanChestDeg = 2.2;
    private const double TorsoLeanUpperChestDeg = 1.2;
    private const double NeckPitchDeg = -4.2;
    private const double HeadPitchDeg = -2.4;
    private const double RootSwayX = 0.018;
    private const double HeelBehindAnkle = 0.055;
    private const double ToeTipAheadOfAnkle = 0.197;

    // Periodic control points: (phase, degrees). Every curve is C1 Hermite / Catmull-Rom.
    private static readonly double[] ThighPhase = { 0.00, 0.04, 0.08, 0.16, 0.24, 0.30, 0.38, 0.45, 0.50, 0.58, 0.66, 0.76, 0.86, 0.93, 0.97 };
    private static readonly double[] ThighDeg = { 24.0, 22.03, 20.69, 14.45, 6.10, 0.03, -7.41, -13.22, -16.89, -19.37, -8.0, 5.0, 17.0, 23.0, 24.2 };
    private static readonly double[] KneePhase = { 0.00, 0.12, 0.30, 0.45, 0.58, 0.74, 0.83, 0.92 };
    private static readonly double[] KneeDeg = { 8.0, 14.0, 7.0, 5.0, 12.0, 42.0, 30.0, 14.0 };
    private static readonly double[] FootPhase = { 0.00, 0.08, 0.35, 0.50, 0.60, 0.68, 0.80, 0.92 };
    private static readonly double[] FootDeg = { -12.0, 0.0, 0.0, 8.0, 20.0, 2.0, -6.0, -10.0 };

    /// <summary>Writes the demo clip description (<c>source-clip-demo.json</c>) to <paramref name="path"/>.</summary>
    public static void Write(string path)
    {
        var skeleton = SomaAdapter.GetSkeleton(SomaRestReference.SomaXv020);
        var builder = new StringBuilder();
        builder.Append("{\n");
        builder.Append($"  \"name\": \"{ClipName}\",\n");
        builder.Append("  \"description\": \"Authored two-stride walk cycle (3.0 s at 30 fps) in SOMA rest-normalised rotation space: alternating hip, knee and ankle flexion, opposite arm swing, torso counter-rotation, a hip bob solved from the foot roll and a straight root advance of 2 x 1.20 m. Procedural authoring, not motion capture and not model-generated; there is no foot IK, so the stance foot roughly holds its ground and slides slightly. Frame 0 and frame 90 are the same pose, so frames 0..89 loop seamlessly.\",\n");
        builder.Append("  \"rotationConvention\": \"A keyframe maps a SOMA joint name to an axis-angle in degrees. The rotation is the joint's rest-normalised rotation in the SOMA rest-world frame (the parent chain composes down the hierarchy); a joint not listed is at rest (identity).\",\n");
        builder.Append("  \"rootOffset\": \"Metres (x, y, z), added to the SOMA hips rest position. +Z is the model's forward, +Y is up.\",\n");
        builder.Append($"  \"fps\": {Fps.ToString(CultureInfo.InvariantCulture)},\n");
        builder.Append($"  \"frameCount\": {FrameCount},\n");
        builder.Append("  \"keyframes\": [\n");
        var keys = new List<int>();
        for (var frame = 0; frame < FrameCount; frame += KeyEveryFrames)
        {
            keys.Add(frame);
        }

        if (keys[^1] != FrameCount - 1)
        {
            keys.Add(FrameCount - 1);
        }

        for (var k = 0; k < keys.Count; k++)
        {
            var frame = keys[k];
            var sample = Frame(skeleton, frame);
            AppendKeyframe(builder, sample, frame, k == keys.Count - 1);
        }

        builder.Append("  ],\n");
        builder.Append("  \"phases\": [\n");
        builder.Append($"    {{\"name\": \"walk\", \"firstFrame\": 0, \"lastFrame\": {FrameCount - 1}, \"planted\": []}}\n");
        builder.Append("  ],\n");
        builder.Append("  \"captures\": [\n");
        builder.Append("    {\"name\": \"left_contact\", \"frame\": 0},\n");
        builder.Append("    {\"name\": \"passing\", \"frame\": 11},\n");
        builder.Append("    {\"name\": \"right_contact\", \"frame\": 22},\n");
        builder.Append("    {\"name\": \"swing\", \"frame\": 34}\n");
        builder.Append("  ]\n");
        builder.Append("}\n");
        File.WriteAllText(path, builder.ToString());
        Console.WriteLine($"wrote {path}: {ClipName}, {FrameCount} frames at {Fps} Hz, {keys.Count} keyframes, stride {StrideMetres} m, hip swing +-{HipSwingDeg} deg");
    }

    /// <summary>
    /// Writes the in-place variant of the walk demo (<c>source-clip-demo-inplace.json</c>) to
    /// <paramref name="path"/>: one stride (frames 0..45, 46 frames at 30 fps) with the root's
    /// forward advance removed and its lateral sway kept, so the planted foot travels backwards
    /// under the fixed root at 0.80 m/s and the clip loops exactly.
    /// </summary>
    public static void WriteInPlace(string path)
    {
        var skeleton = SomaAdapter.Skeleton;
        var builder = new StringBuilder();
        builder.Append("{\n");
        builder.Append($"  \"name\": \"{InPlaceClipName}\",\n");
        builder.Append("  \"description\": \"In-place variant of the walk demo (one stride, 46 frames at 30 fps, exact loop): the same SOMA rest-normalised rotations as source-clip-demo.json frames 0-45 with the root's forward advance removed and its lateral sway kept. The ground moves backwards under the fixed root at 0.80 m/s, so the stance foot travels backwards at that speed and the ground-frame contact solve can hold it.\",\n");
        builder.Append("  \"rotationConvention\": \"A keyframe maps a SOMA joint name to an axis-angle in degrees. The rotation is the joint's rest-normalised rotation in the SOMA rest-world frame (the parent chain composes down the hierarchy); a joint not listed is at rest (identity).\",\n");
        builder.Append("  \"rootOffset\": \"Metres (x, y, z), added to the SOMA hips rest position. +Z is the model's forward, +Y is up.\",\n");
        builder.Append($"  \"fps\": {Fps.ToString(CultureInfo.InvariantCulture)},\n");
        builder.Append($"  \"frameCount\": {CycleFrames + 1},\n");
        builder.Append("  \"keyframes\": [\n");
        for (var frame = 0; frame <= CycleFrames; frame++)
        {
            var sample = Frame(skeleton, frame, inPlace: true);
            AppendKeyframe(builder, sample, frame, frame == CycleFrames);
        }

        builder.Append("  ],\n");
        builder.Append("  \"phases\": [\n");
        builder.Append($"    {{\"name\": \"walk\", \"firstFrame\": 0, \"lastFrame\": {CycleFrames}, \"planted\": []}}\n");
        builder.Append("  ],\n");
        builder.Append("  \"captures\": [\n");
        builder.Append("    {\"name\": \"left_contact\", \"frame\": 0},\n");
        builder.Append("    {\"name\": \"passing\", \"frame\": 11},\n");
        builder.Append("    {\"name\": \"right_contact\", \"frame\": 22},\n");
        builder.Append("    {\"name\": \"swing\", \"frame\": 34}\n");
        builder.Append("  ]\n");
        builder.Append("}\n");
        File.WriteAllText(path, builder.ToString());
        Console.WriteLine($"wrote {path}: {InPlaceClipName}, {CycleFrames + 1} frames at {Fps} Hz, one stride in place (forward advance removed, lateral sway kept)");
    }

    private static void AppendKeyframe(StringBuilder builder, ClipSample sample, int frame, bool last)
    {
        builder.Append($"    {{\"frame\": {frame}, \"rootOffset\": [{sample.Root.X.ToString("0.0000", CultureInfo.InvariantCulture)}, {sample.Root.Y.ToString("0.0000", CultureInfo.InvariantCulture)}, {sample.Root.Z.ToString("0.0000", CultureInfo.InvariantCulture)}], \"rotations\": {{");
        var first = true;
        foreach (var semantic in HumanoidMapping.SomaJointSemantics)
        {
            if (!sample.Rotations.TryGetValue(semantic, out var q))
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
            var name = HumanoidMapping.SomaJointName(semantic);
            builder.Append($"\"{name}\": {{\"axis\": [{axis.X.ToString("0.000000", CultureInfo.InvariantCulture)}, {axis.Y.ToString("0.000000", CultureInfo.InvariantCulture)}, {axis.Z.ToString("0.000000", CultureInfo.InvariantCulture)}], \"degrees\": {degrees.ToString("0.0000", CultureInfo.InvariantCulture)}}}");
        }

        builder.Append("}}" + (last ? "\n" : ",\n"));
    }

    private readonly record struct ClipSample(Dictionary<HumanoidJoint, Quaternion> Rotations, Vector3 Root);

    /// <summary>The rotations and root offset of one frame: the analytic gait plus the grounded root height.</summary>
    private static ClipSample Frame(Skeleton skeleton, int frame, bool inPlace = false)
    {
        var phase = (frame % CycleFrames) / (double)CycleFrames;
        var rotations = RotationsAt(phase);
        var rootX = RootSwayX * Math.Sin(2.0 * Math.PI * (phase - 0.05));
        var rootZ = inPlace ? 0.0 : StrideMetres * (frame / (double)CycleFrames);
        var restRoot = skeleton.RestPosition(skeleton.RootIndex);

        // Evaluate the leg geometry with the root at rest height and lower the root until the
        // lowest sole proxy (heel or toe tip of either foot) rests on the ground plane y = 0.
        var probe = skeleton.PoseFromNormalizedRotations(rotations, restRoot + new Vector3((float)rootX, 0f, (float)rootZ));
        var positions = skeleton.JointPositions(probe);
        var minY = float.PositiveInfinity;
        foreach (var (foot, thigh, shin, ankle) in new[]
                 {
                     (HumanoidJoint.LeftFoot, HumanoidJoint.LeftUpperLeg, HumanoidJoint.LeftLowerLeg, HumanoidJoint.LeftFoot),
                     (HumanoidJoint.RightFoot, HumanoidJoint.RightUpperLeg, HumanoidJoint.RightLowerLeg, HumanoidJoint.RightFoot),
                 })
        {
            var deltaFoot = Delta(rotations, thigh, shin, ankle);
            var footPosition = positions[skeleton.IndexOf(foot)];
            var restFoot = skeleton.RestPosition(skeleton.IndexOf(foot));
            var heel = QuaternionMath.Rotate(new Vector3(0f, -restFoot.Y, (float)-HeelBehindAnkle), deltaFoot);
            var toe = QuaternionMath.Rotate(new Vector3(0f, -restFoot.Y, (float)ToeTipAheadOfAnkle), deltaFoot);
            minY = Math.Min(minY, Math.Min(footPosition.Y + heel.Y, footPosition.Y + toe.Y));
        }

        var root = new Vector3((float)rootX, -minY, (float)rootZ);
        return new ClipSample(rotations, root);
    }

    private static Quaternion Delta(Dictionary<HumanoidJoint, Quaternion> rotations, HumanoidJoint thigh, HumanoidJoint shin, HumanoidJoint ankle)
    {
        var hips = rotations.TryGetValue(HumanoidJoint.Hips, out var h) ? h : Quaternion.Identity;
        var leg = rotations.TryGetValue(thigh, out var t) ? t : Quaternion.Identity;
        var knee = rotations.TryGetValue(shin, out var k) ? k : Quaternion.Identity;
        var foot = rotations.TryGetValue(ankle, out var f) ? f : Quaternion.Identity;
        return QuaternionMath.Multiply(QuaternionMath.Multiply(QuaternionMath.Multiply(hips, leg), knee), foot);
    }
    private static Dictionary<HumanoidJoint, Quaternion> RotationsAt(double p)
    {
        var rotations = new Dictionary<HumanoidJoint, Quaternion>();
        var hipLeft = Curve(ThighPhase, ThighDeg, p);
        var hipRight = Curve(ThighPhase, ThighDeg, Wrap(p + 0.5));
        var kneeLeft = Curve(KneePhase, KneeDeg, p);
        var kneeRight = Curve(KneePhase, KneeDeg, Wrap(p + 0.5));
        var footLeft = Curve(FootPhase, FootDeg, p);
        var footRight = Curve(FootPhase, FootDeg, Wrap(p + 0.5));

        // Limbs: rotation about +X in the SOMA rest-world frame. Negative raises a limb forward,
        // a positive knee angle bends the shin backward and a positive foot pitch points the toes
        // down; the ankle takes the remainder so the foot holds the intended world pitch.
        Add(rotations, HumanoidJoint.LeftUpperLeg, X(-hipLeft));
        Add(rotations, HumanoidJoint.LeftLowerLeg, X(kneeLeft));
        Add(rotations, HumanoidJoint.LeftFoot, X(footLeft + hipLeft - kneeLeft));
        Add(rotations, HumanoidJoint.RightUpperLeg, X(-hipRight));
        Add(rotations, HumanoidJoint.RightLowerLeg, X(kneeRight));
        Add(rotations, HumanoidJoint.RightFoot, X(footRight + hipRight - kneeRight));

        // Arms swing in opposite phase to the hips with a subtle biomechanical phase lag so the
        // hands trail the stride rhythm naturally; elbows flex more on forward swing and relax on
        // backswing, with gentle clavicle follow-through and soft wrists.
        var armPhaseLeft = Curve(ThighPhase, ThighDeg, Wrap(p - ArmPhaseLag)) / HipSwingDeg;
        var armPhaseRight = Curve(ThighPhase, ThighDeg, Wrap(p + 0.5 - ArmPhaseLag)) / HipSwingDeg;
        var swingLeft = ArmSwingDeg * armPhaseLeft;
        var swingRight = ArmSwingDeg * armPhaseRight;
        var elbowLeft = ElbowBaseDeg + ElbowSwingDeg * Math.Clamp(0.5 - 0.5 * armPhaseLeft, 0.0, 1.0);
        var elbowRight = ElbowBaseDeg + ElbowSwingDeg * Math.Clamp(0.5 - 0.5 * armPhaseRight, 0.0, 1.0);
        var abductLeft = ArmOutClearanceDeg * Math.Max(0.0, -armPhaseLeft);
        var abductRight = ArmOutClearanceDeg * Math.Max(0.0, -armPhaseRight);

        // Clavicles: subtle forward/back follow-through and relaxed slope.
        Add(rotations, HumanoidJoint.LeftShoulder, QuaternionMath.Multiply(Y(-ShoulderYawDeg * armPhaseLeft), Z(-ShoulderDropDeg)));
        Add(rotations, HumanoidJoint.RightShoulder, QuaternionMath.Multiply(Y(ShoulderYawDeg * armPhaseRight), Z(ShoulderDropDeg)));

        // Arms: lower from the T-pose about Z, swing about X, bend the elbow about Y, relax wrist.
        Add(rotations, HumanoidJoint.LeftUpperArm, QuaternionMath.Multiply(X(swingLeft), Z(-(ArmDownDeg - abductLeft))));
        Add(rotations, HumanoidJoint.LeftLowerArm, Y(-elbowLeft));
        Add(rotations, HumanoidJoint.LeftHand, QuaternionMath.Multiply(Z(-WristRelaxRollDeg), X(WristSwingPitchDeg * armPhaseLeft)));
        Add(rotations, HumanoidJoint.RightUpperArm, QuaternionMath.Multiply(X(swingRight), Z(ArmDownDeg - abductRight)));
        Add(rotations, HumanoidJoint.RightLowerArm, Y(elbowRight));
        Add(rotations, HumanoidJoint.RightHand, QuaternionMath.Multiply(Z(WristRelaxRollDeg), X(WristSwingPitchDeg * armPhaseRight)));

        var yaw = hipLeft / HipSwingDeg;
        var roll = -PelvisRollDeg * Math.Cos(2.0 * Math.PI * (p - 0.75));
        var pelvisPitch = PelvisPitchDeg * Math.Cos(4.0 * Math.PI * p);
        Add(rotations, HumanoidJoint.Hips, QuaternionMath.Multiply(QuaternionMath.Multiply(Z(roll), Y(-PelvisYawDeg * yaw)), X(pelvisPitch)));

        // Torso counter-rotation (yaw + subtle roll counter-balance) and natural athletic forward
        // lean; neck and head stabilise gaze forward and level.
        Add(rotations, HumanoidJoint.Spine, QuaternionMath.Multiply(QuaternionMath.Multiply(X(TorsoLeanSpineDeg), Y(TorsoYawSpineDeg * yaw)), Z(-0.40 * roll)));
        Add(rotations, HumanoidJoint.Chest, QuaternionMath.Multiply(QuaternionMath.Multiply(X(TorsoLeanChestDeg), Y(TorsoYawChestDeg * yaw)), Z(-0.35 * roll)));
        Add(rotations, HumanoidJoint.UpperChest, QuaternionMath.Multiply(QuaternionMath.Multiply(X(TorsoLeanUpperChestDeg), Y(TorsoYawUpperChestDeg * yaw)), Z(-0.25 * roll)));
        Add(rotations, HumanoidJoint.Neck1, QuaternionMath.Multiply(X(NeckPitchDeg - 0.5 * pelvisPitch), Y(-2.2 * yaw)));
        Add(rotations, HumanoidJoint.Head, QuaternionMath.Multiply(X(HeadPitchDeg - 0.5 * pelvisPitch), Y(-1.4 * yaw)));

        return rotations;
    }

    private static void Add(Dictionary<HumanoidJoint, Quaternion> rotations, HumanoidJoint semantic, Quaternion q)
    {
        rotations[semantic] = QuaternionMath.Normalize(q);
    }

    private static Quaternion X(double degrees) => Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)(degrees * Math.PI / 180.0));

    private static Quaternion Y(double degrees) => Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)(degrees * Math.PI / 180.0));

    private static Quaternion Z(double degrees) => Quaternion.CreateFromAxisAngle(Vector3.UnitZ, (float)(degrees * Math.PI / 180.0));

    private static double Wrap(double p) => p - Math.Floor(p);

    private static double Curve(double[] phases, double[] values, double p)
    {
        var n = phases.Length;
        p = Wrap(p);
        var segment = n - 1;
        for (var i = 0; i < n; i++)
        {
            var next = i + 1 < n ? phases[i + 1] : phases[0] + 1.0;
            if (p >= phases[i] && p < next)
            {
                segment = i;
                break;
            }
        }

        var p0 = phases[segment];
        var p1 = segment + 1 < n ? phases[segment + 1] : phases[0] + 1.0;
        var v0 = values[segment];
        var v1 = values[(segment + 1) % n];
        var previous = (segment - 1 + n) % n;
        var pp = segment - 1 >= 0 ? phases[previous] : phases[n - 1] - 1.0;
        var vp = values[previous];
        var following = (segment + 2) % n;
        var pn = following == 0 ? phases[0] + 1.0 : phases[following];
        if (pn <= p1)
        {
            pn += 1.0;
        }

        var vn = values[following];
        var h = p1 - p0;
        var t = (p - p0) / h;
        var m0 = (v1 - vp) / (p1 - pp);
        var m1 = (vn - v0) / (pn - p0);
        var t2 = t * t;
        var t3 = t2 * t;
        return (2 * t3 - 3 * t2 + 1) * v0 + (t3 - 2 * t2 + t) * h * m0 + (-2 * t3 + 3 * t2) * v1 + (t3 - t2) * h * m1;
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
}
