using System.Globalization;
using System.Numerics;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Clips;

namespace DemoClipChecks;

/// <summary>The bars of the six geometric demo clip checks of the review (section 9.3).</summary>
public static class ReviewBars
{
    /// <summary>Bone centreline inside a prop: 0 frames.</summary>
    public const int CentrelineFrames = 0;

    /// <summary>Time in the air without support against the ballistic time: at most 1.2x.</summary>
    public const double AirTimeRatio = 1.2;

    /// <summary>A foot joint counts as lifted off the ground when it is this far above its rest height, metres.</summary>
    public const double AirFootLiftMetres = 0.05;

    public const double Gravity = 9.81;

    /// <summary>Mean joint speed at a step boundary that is not a hold: at least 75% of the mean over the 10 frames on each side.</summary>
    public const double StepBoundaryRatio = 0.75;

    public const int StepWindowFrames = 10;

    /// <summary>A step boundary whose 20-frame side mean is below this speed is a hold (the character is at rest) and is not checked, m/s.</summary>
    public const double HoldMeanSpeedMetresPerSecond = 0.05;

    /// <summary>Foot joints below their rest height: at most 1 cm.</summary>
    public const double FootDipMetres = 0.01;

    /// <summary>The hips leave standing height for the last time below this fraction of the standing hip height.</summary>
    public const double HipsStandingFraction = 0.9;

    /// <summary>A foot is at its final place when it is within this distance of its last-frame position, metres.</summary>
    public const double FeetHomeMetres = 0.05;

    /// <summary>Hand on the vault box: at least 4 frames within 3 cm of the top.</summary>
    public const int HandOnBoxFrames = 4;

    public const double HandOnBoxMetres = 0.03;
}

public enum CheckStatus
{
    Pass,
    Fail,
    NotApplicable,
}

/// <summary>The outcome of the six checks for one clip and one subject.</summary>
public sealed class ClipCheckResult
{
    public ClipCheckResult(
        string clip,
        string subject,
        int frameCount,
        CentrelineCheck centreline,
        AirTimeCheck airTime,
        StepBoundaryCheck stepBoundary,
        FootDipCheck footDip,
        HipsEarlyCheck hipsEarly,
        HandOnBoxCheck handOnBox)
    {
        Clip = clip;
        Subject = subject;
        FrameCount = frameCount;
        Centreline = centreline;
        AirTime = airTime;
        StepBoundary = stepBoundary;
        FootDip = footDip;
        HipsEarly = hipsEarly;
        HandOnBox = handOnBox;
    }

    public string Clip { get; }

    public string Subject { get; }

    public int FrameCount { get; }

    public CentrelineCheck Centreline { get; }

    public AirTimeCheck AirTime { get; }

    public StepBoundaryCheck StepBoundary { get; }

    public FootDipCheck FootDip { get; }

    public HipsEarlyCheck HipsEarly { get; }

    public HandOnBoxCheck HandOnBox { get; }

    public IEnumerable<(string Name, CheckStatus Status, string Detail)> Checks()
    {
        yield return ("centreline inside a prop", Centreline.Status, Centreline.Detail());
        yield return ("air without support vs ballistic", AirTime.Status, AirTime.Detail());
        yield return ("step boundary speed", StepBoundary.Status, StepBoundary.Detail());
        yield return ("foot joints below rest height", FootDip.Status, FootDip.Detail());
        yield return ("hips early", HipsEarly.Status, HipsEarly.Detail());
        yield return ("hand on the vault box", HandOnBox.Status, HandOnBox.Detail());
    }

    public bool Passed => Checks().All(c => c.Status != CheckStatus.Fail);

    public int FailedCount => Checks().Count(c => c.Status == CheckStatus.Fail);
}

/// <summary>Bone centreline inside a prop: the frames where any bone segment (joint to parent) touches a visible prop box.</summary>
public sealed class CentrelineCheck
{
    public CentrelineCheck(int frames, int frameCount, string? firstHit)
    {
        Frames = frames;
        FrameCount = frameCount;
        FirstHit = firstHit;
    }

    public int Frames { get; }

    public int FrameCount { get; }

    public string? FirstHit { get; }

    public CheckStatus Status => Frames <= ReviewBars.CentrelineFrames ? CheckStatus.Pass : CheckStatus.Fail;

    public string Cell() => Io.Status(Status) + " " + Frames.ToString(CultureInfo.InvariantCulture);

    public string Detail()
        => Frames == 0
            ? $"0 of {FrameCount} frames"
            : $"{Frames} of {FrameCount} frames (bar 0); first hit {FirstHit}";
}

/// <summary>Time in the air without support (every foot joint more than 5 cm above its rest height) against the ballistic time of the hip path.</summary>
public sealed class AirTimeCheck
{
    public AirTimeCheck(bool hasAir, double airSeconds, double ballisticSeconds, double ratio, int firstFrame, int lastFrame)
    {
        HasAir = hasAir;
        AirSeconds = airSeconds;
        BallisticSeconds = ballisticSeconds;
        Ratio = ratio;
        FirstFrame = firstFrame;
        LastFrame = lastFrame;
    }

    public bool HasAir { get; }

    public double AirSeconds { get; }

    public double BallisticSeconds { get; }

    public double Ratio { get; }

    public int FirstFrame { get; }

    public int LastFrame { get; }

    public CheckStatus Status => !HasAir || Ratio <= ReviewBars.AirTimeRatio ? CheckStatus.Pass : CheckStatus.Fail;

    public string Cell()
        => !HasAir ? Io.Status(Status) + " none" : Io.Status(Status) + " " + Io.Number(Ratio, "0.00") + "x";

    public string Detail()
        => !HasAir
            ? "no frame with every foot joint more than 5 cm above its rest height"
            : string.Format(
                CultureInfo.InvariantCulture,
                "{0:0.000} s over frames {1}..{2} vs ballistic {3:0.000} s for the same hip rise and drop ({4:0.00}x, bar {5:0.0}x)",
                AirSeconds,
                FirstFrame,
                LastFrame,
                BallisticSeconds,
                Ratio,
                ReviewBars.AirTimeRatio);
}

/// <summary>One step boundary that was checked: its frame, its joint speed and the mean over the 10 frames on each side.</summary>
public sealed record StepBoundarySample(int Frame, double Speed, double SideMean, double Ratio);

/// <summary>Mean joint speed at the step boundaries that are not holds, against the mean over the 10 frames on each side.</summary>
public sealed class StepBoundaryCheck
{
    public StepBoundaryCheck(IReadOnlyList<StepBoundarySample> checkedBoundaries, int holds)
    {
        Checked = checkedBoundaries;
        Holds = holds;
    }

    public IReadOnlyList<StepBoundarySample> Checked { get; }

    public int Holds { get; }

    public StepBoundarySample? Worst => Checked.Count == 0 ? null : Checked.OrderBy(c => c.Ratio).First();

    public CheckStatus Status => Worst is null || Worst.Ratio >= ReviewBars.StepBoundaryRatio ? CheckStatus.Pass : CheckStatus.Fail;

    public string Cell()
        => Worst is null ? Io.Status(Status) + " none" : Io.Status(Status) + " " + Io.Number(100.0 * Worst.Ratio, "0.0") + "%";

    public string Detail()
    {
        if (Checked.Count == 0)
        {
            return Holds == 0 ? "no step boundary with 10 frames on each side" : $"no non-hold step boundary ({Holds} hold(s) skipped)";
        }

        var parts = Checked.Select(c => string.Create(
            CultureInfo.InvariantCulture,
            $"frame {c.Frame}: {c.Speed:0.000} vs {c.SideMean:0.000} m/s = {100.0 * c.Ratio:0.0}%"));
        return string.Join(", ", parts) + $" (bar {ReviewBars.StepBoundaryRatio * 100.0:0}%, {Holds} hold(s) skipped)";
    }
}

/// <summary>Foot joints below their rest height.</summary>
public sealed class FootDipCheck
{
    public FootDipCheck(double deepest, int frame, string joint)
    {
        Deepest = deepest;
        Frame = frame;
        Joint = joint;
    }

    public double Deepest { get; }

    public int Frame { get; }

    public string Joint { get; }

    public CheckStatus Status => Deepest <= ReviewBars.FootDipMetres ? CheckStatus.Pass : CheckStatus.Fail;

    public string Cell() => Io.Status(Status) + " " + Io.Number(100.0 * Deepest, "0.0") + " cm";

    public string Detail()
        => string.Format(
            CultureInfo.InvariantCulture,
            "deepest {0:0.0} cm below rest height ({1} @ frame {2}, bar {3:0} cm)",
            100.0 * Deepest,
            Joint,
            Frame,
            100.0 * ReviewBars.FootDipMetres);
}

/// <summary>Hips below 90% of standing height before both feet are within 5 cm of their final place.</summary>
public sealed class HipsEarlyCheck
{
    public HipsEarlyCheck(int frames, int firstFrame, int lastFrame, int lastStandingFrame, double standingHipHeight, double lowestHipHeight)
    {
        Frames = frames;
        FirstFrame = firstFrame;
        LastFrame = lastFrame;
        LastStandingFrame = lastStandingFrame;
        StandingHipHeight = standingHipHeight;
        LowestHipHeight = lowestHipHeight;
    }

    public int Frames { get; }

    public int FirstFrame { get; }

    public int LastFrame { get; }

    public int LastStandingFrame { get; }

    public double StandingHipHeight { get; }

    public double LowestHipHeight { get; }

    public CheckStatus Status => Frames == 0 ? CheckStatus.Pass : CheckStatus.Fail;

    public string Cell() => Io.Status(Status) + " " + Frames.ToString(CultureInfo.InvariantCulture);

    public string Detail()
    {
        if (Frames == 0)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "0 frames (hips at 90% of the {0:0.000} m standing height from frame {1} on, feet already home)",
                StandingHipHeight,
                LastStandingFrame + 1);
        }

        return string.Format(
            CultureInfo.InvariantCulture,
            "{0} frames below 90% of the {1:0.000} m standing height with the feet not within {2:0} cm of their final place: frames {3}..{4} (lowest hips {5:0.000} m; last frame at standing height {6})",
            Frames,
            StandingHipHeight,
            100.0 * ReviewBars.FeetHomeMetres,
            FirstFrame,
            LastFrame,
            LowestHipHeight,
            LastStandingFrame);
    }
}

/// <summary>Hand on the vault box: frames where a hand joint is within 3 cm of the box top.</summary>
public sealed class HandOnBoxCheck
{
    public HandOnBoxCheck(bool hasVaultBox, string? boxName, float topY, int frames, double closestGap, int closestFrame, int frameCount)
    {
        HasVaultBox = hasVaultBox;
        BoxName = boxName;
        TopY = topY;
        Frames = frames;
        ClosestGap = closestGap;
        ClosestFrame = closestFrame;
        FrameCount = frameCount;
    }

    public bool HasVaultBox { get; }

    public string? BoxName { get; }

    public float TopY { get; }

    public int Frames { get; }

    public double ClosestGap { get; }

    public int ClosestFrame { get; }

    public CheckStatus Status => !HasVaultBox
        ? CheckStatus.NotApplicable
        : Frames >= ReviewBars.HandOnBoxFrames ? CheckStatus.Pass : CheckStatus.Fail;

    public string Cell()
        => !HasVaultBox ? "n/a" : Io.Status(Status) + " " + Frames.ToString(CultureInfo.InvariantCulture);

    public string Detail()
    {
        if (!HasVaultBox)
        {
            return "the clip has no vault box";
        }

        var gap = double.IsPositiveInfinity(ClosestGap)
            ? "no hand is ever over the box footprint"
            : string.Format(CultureInfo.InvariantCulture, "closest {0:0.000} m @ frame {1}", ClosestGap, ClosestFrame);
        return string.Format(
            CultureInfo.InvariantCulture,
            "{0} of {1} frames with a hand within {2:0} cm of the {3} top {4:0.000} m ({5}; bar {6} frames)",
            Frames,
            FrameCount,
            100.0 * ReviewBars.HandOnBoxMetres,
            BoxName,
            TopY,
            gap,
            ReviewBars.HandOnBoxFrames);
    }

    public int FrameCount { get; }
}

/// <summary>Small invariant-culture formatting helpers shared by the check results and the table.</summary>
internal static class Io
{
    public static string Status(CheckStatus status) => status switch
    {
        CheckStatus.Pass => "PASS",
        CheckStatus.Fail => "FAIL",
        _ => "n/a",
    };

    public static string Number(double value, string format) => value.ToString(format, CultureInfo.InvariantCulture);
}

/// <summary>The six geometric checks of review section 9.3, evaluated on one clip for one subject.</summary>
public static class ReviewChecks
{
    private static readonly HumanoidJoint[] FootSemantics =
    {
        HumanoidJoint.LeftFoot, HumanoidJoint.LeftToes, HumanoidJoint.RightFoot, HumanoidJoint.RightToes,
    };

    private static readonly HumanoidJoint[] HandSemantics = { HumanoidJoint.LeftHand, HumanoidJoint.RightHand };

    public static ClipCheckResult Evaluate(string clipName, ClipSubject subject, IReadOnlyList<ClipCapture> captures)
    {
        return new ClipCheckResult(
            clipName,
            subject.Name,
            subject.FrameCount,
            Centreline(subject),
            AirTime(subject),
            StepBoundary(subject, captures),
            FootDip(subject),
            HipsEarly(subject),
            HandOnBox(subject));
    }

    /// <summary>Whether a joint's bone (its segment to its parent) is a finger or a SOMA hand end marker, which the centreline check does not count.</summary>
    public static bool IsFingerOrEndMarker(HumanoidJoint joint)
        => (joint >= HumanoidJoint.LeftThumbMetacarpal && joint <= HumanoidJoint.RightLittleDistal)
            || joint is HumanoidJoint.LeftHandThumbEnd or HumanoidJoint.LeftHandMiddleEnd or HumanoidJoint.RightHandThumbEnd or HumanoidJoint.RightHandMiddleEnd;

    public static CentrelineCheck Centreline(ClipSubject subject)
    {
        var skeleton = subject.Skeleton;
        var frames = 0;
        string? first = null;
        for (var frame = 0; frame < subject.FrameCount; frame++)
        {
            var positions = subject.Positions[frame];
            var hit = CentrelineHit(subject, skeleton, positions, frame);
            if (hit is null)
            {
                continue;
            }

            frames++;
            first ??= hit;
        }

        return new CentrelineCheck(frames, subject.FrameCount, first);
    }

    private static string? CentrelineHit(ClipSubject subject, Skeleton skeleton, Vector3[] positions, int frame)
    {
        for (var joint = 0; joint < skeleton.Count; joint++)
        {
            var parent = skeleton.ParentOf(joint);
            if (parent < 0 || IsFingerOrEndMarker(skeleton.SemanticOf(joint)))
            {
                continue;
            }

            foreach (var box in subject.Props)
            {
                if (!box.VisibleAt(frame))
                {
                    continue;
                }

                if (box.ContainsSegment(positions[parent], positions[joint]))
                {
                    return string.Create(CultureInfo.InvariantCulture, $"{box.Name} / {skeleton.SemanticOf(joint)} @ frame {frame}");
                }
            }
        }

        return null;
    }

    public static AirTimeCheck AirTime(ClipSubject subject)
    {
        var skeleton = subject.Skeleton;
        var footJoints = Joints(skeleton, FootSemantics);
        var hips = subject.HipsIndex;
        var frames = subject.FrameCount;
        var air = new bool[frames];
        for (var frame = 0; frame < frames; frame++)
        {
            var lifted = footJoints.Length > 0;
            foreach (var joint in footJoints)
            {
                if (!(subject.Positions[frame][joint].Y - skeleton.RestPosition(joint).Y > ReviewBars.AirFootLiftMetres))
                {
                    lifted = false;
                    break;
                }
            }

            air[frame] = lifted;
        }

        AirTimeCheck? worst = null;
        var start = -1;
        for (var frame = 0; frame <= frames; frame++)
        {
            var airborne = frame < frames && air[frame];
            if (airborne && start < 0)
            {
                start = frame;
            }
            else if (!airborne && start >= 0)
            {
                var last = frame - 1;
                var peak = 0f;
                for (var k = start; k <= last; k++)
                {
                    peak = MathF.Max(peak, subject.Positions[k][hips].Y);
                }

                var rise = Math.Max(0.0, peak - subject.Positions[start][hips].Y);
                var drop = Math.Max(0.0, peak - subject.Positions[last][hips].Y);
                var ballistic = Math.Sqrt(2.0 * rise / ReviewBars.Gravity) + Math.Sqrt(2.0 * drop / ReviewBars.Gravity);
                var airSeconds = (last - start + 1) / (double)subject.Fps;
                var ratio = ballistic > 1e-9 ? airSeconds / ballistic : double.PositiveInfinity;
                var check = new AirTimeCheck(true, airSeconds, ballistic, ratio, start, last);
                if (worst is null || check.Ratio > worst.Ratio)
                {
                    worst = check;
                }

                start = -1;
            }
        }

        return worst ?? new AirTimeCheck(false, 0.0, 0.0, 0.0, -1, -1);
    }

    public static StepBoundaryCheck StepBoundary(ClipSubject subject, IReadOnlyList<ClipCapture> captures)
    {
        var frames = subject.FrameCount;
        var jointCount = subject.Skeleton.Count;
        var speeds = new double[Math.Max(0, frames - 1)];
        for (var frame = 0; frame < speeds.Length; frame++)
        {
            var sum = 0.0;
            for (var joint = 0; joint < jointCount; joint++)
            {
                sum += Vector3.Distance(subject.Positions[frame][joint], subject.Positions[frame + 1][joint]);
            }

            speeds[frame] = sum / jointCount * subject.Fps;
        }

        var checkedBoundaries = new List<StepBoundarySample>();
        var holds = 0;
        foreach (var boundary in StepBoundaries(captures, frames))
        {
            var side = new List<double>(2 * ReviewBars.StepWindowFrames);
            for (var k = boundary - ReviewBars.StepWindowFrames; k < boundary; k++)
            {
                side.Add(speeds[k]);
            }

            for (var k = boundary + 1; k <= boundary + ReviewBars.StepWindowFrames; k++)
            {
                side.Add(speeds[k]);
            }

            var sideMean = side.Average();
            if (sideMean < ReviewBars.HoldMeanSpeedMetresPerSecond)
            {
                holds++;
                continue;
            }

            checkedBoundaries.Add(new StepBoundarySample(boundary, speeds[boundary], sideMean, speeds[boundary] / sideMean));
        }

        return new StepBoundaryCheck(checkedBoundaries, holds);
    }

    /// <summary>
    /// The frames where one generation hands over to the next. The clip records them as its captures:
    /// every capture except the start frame and the named mid-transition frames is the last frame of
    /// a generation. A boundary needs <see cref="ReviewBars.StepWindowFrames"/> frames on each side.
    /// </summary>
    public static IEnumerable<int> StepBoundaries(IReadOnlyList<ClipCapture> captures, int frameCount)
    {
        foreach (var capture in captures)
        {
            if (string.Equals(capture.Name, "start", StringComparison.OrdinalIgnoreCase)
                || capture.Name.EndsWith("mid", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var frame = capture.Frame;
            if (frame >= ReviewBars.StepWindowFrames && frame + ReviewBars.StepWindowFrames <= frameCount - 2)
            {
                yield return frame;
            }
        }
    }

    public static FootDipCheck FootDip(ClipSubject subject)
    {
        var skeleton = subject.Skeleton;
        var footJoints = Joints(skeleton, FootSemantics);
        var deepest = 0.0;
        var frameOf = -1;
        var jointOf = "";
        for (var frame = 0; frame < subject.FrameCount; frame++)
        {
            foreach (var joint in footJoints)
            {
                var dip = skeleton.RestPosition(joint).Y - subject.Positions[frame][joint].Y;
                if (dip > deepest)
                {
                    deepest = dip;
                    frameOf = frame;
                    jointOf = skeleton.SemanticOf(joint).ToString();
                }
            }
        }

        return new FootDipCheck(deepest, frameOf, jointOf);
    }

    public static HipsEarlyCheck HipsEarly(ClipSubject subject)
    {
        var skeleton = subject.Skeleton;
        var hips = subject.HipsIndex;
        var footJoints = Joints(skeleton, FootSemantics);
        var frames = subject.FrameCount;
        var standing = skeleton.HipHeight;
        var limit = ReviewBars.HipsStandingFraction * standing;
        var finalPositions = subject.Positions[frames - 1];

        var lastStanding = -1;
        for (var frame = 0; frame < frames; frame++)
        {
            if (subject.Positions[frame][hips].Y >= limit)
            {
                lastStanding = frame;
            }
        }

        var count = 0;
        var first = -1;
        var last = -1;
        var lowest = double.PositiveInfinity;
        for (var frame = lastStanding + 1; frame < frames; frame++)
        {
            var hipsY = subject.Positions[frame][hips].Y;
            if (hipsY >= limit)
            {
                continue;
            }

            var feetHome = footJoints.All(joint => Vector3.Distance(subject.Positions[frame][joint], finalPositions[joint]) <= ReviewBars.FeetHomeMetres);
            if (feetHome)
            {
                continue;
            }

            count++;
            first = first < 0 ? frame : first;
            last = frame;
            lowest = Math.Min(lowest, hipsY);
        }

        return new HipsEarlyCheck(count, first, last, lastStanding, standing, count == 0 ? 0.0 : lowest);
    }

    public static HandOnBoxCheck HandOnBox(ClipSubject subject)
    {
        var vault = subject.Props.FirstOrDefault(box => box.Name.Contains("vault", StringComparison.OrdinalIgnoreCase));
        if (vault is null)
        {
            return new HandOnBoxCheck(false, null, 0f, 0, double.PositiveInfinity, -1, subject.FrameCount);
        }

        var hands = Joints(subject.Skeleton, HandSemantics);
        var frames = 0;
        var closest = double.PositiveInfinity;
        var closestFrame = -1;
        for (var frame = 0; frame < subject.FrameCount; frame++)
        {
            var onBox = false;
            foreach (var hand in hands)
            {
                var point = subject.Positions[frame][hand];
                if (vault.IsWithinTop(point, (float)ReviewBars.HandOnBoxMetres))
                {
                    onBox = true;
                }

                if (vault.IsOver(point, (float)ReviewBars.HandOnBoxMetres))
                {
                    var gap = Math.Abs(point.Y - vault.TopY);
                    if (gap < closest)
                    {
                        closest = gap;
                        closestFrame = frame;
                    }
                }
            }

            if (onBox)
            {
                frames++;
            }
        }

        return new HandOnBoxCheck(true, vault.Name, vault.TopY, frames, closest, closestFrame, subject.FrameCount);
    }

    private static int[] Joints(Skeleton skeleton, HumanoidJoint[] semantics)
    {
        var indices = new List<int>(semantics.Length);
        foreach (var semantic in semantics)
        {
            var index = skeleton.IndexOf(semantic);
            if (index >= 0)
            {
                indices.Add(index);
            }
        }

        return indices.ToArray();
    }
}
