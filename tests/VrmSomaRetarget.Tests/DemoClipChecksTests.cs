using System.Numerics;
using DemoClipChecks;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Clips;
using VrmSomaRetarget.Soma;

namespace VrmSomaRetarget.Tests;

/// <summary>
/// The geometry and the six demo clip checks of the review (section 9.3) on synthetic data:
/// whether a bone segment touches a (possibly yawed, scaled) prop box, how the prop boxes are
/// placed for a character, and that each check passes a plausible motion and fails the defect it
/// is there to catch. The clips themselves are swept by <see cref="DemoClipPropsTests"/>.
/// </summary>
public class DemoClipChecksTests
{
    private static readonly Skeleton Soma = SomaAdapter.GetSkeleton(SomaRestReference.SomaXv020);

    private static readonly HumanoidJoint[] FootSemantics =
    {
        HumanoidJoint.LeftFoot, HumanoidJoint.LeftToes, HumanoidJoint.RightFoot, HumanoidJoint.RightToes,
    };

    private static readonly int[] FootJoints = FootSemantics.Select(Soma.IndexOf).ToArray();

    private static Vector3[] RestPositions() => Enumerable.Range(0, Soma.Count).Select(Soma.RestPosition).ToArray();

    private static ClipSubject Subject(IEnumerable<Vector3[]> frames, IReadOnlyList<PlacedBox>? props = null, float fps = 30f)
        => new("SOMA", Soma, frames.ToArray(), fps, 1f, props ?? Array.Empty<PlacedBox>());

    private static Vector3[][] Repeated(int frames, Func<int, Vector3[]> frame)
        => Enumerable.Range(0, frames).Select(frame).ToArray();

    private static ClipCapture[] StepAt(int frame) => new[] { new ClipCapture("target", frame) };

    [Fact]
    public void PropBox_ContainsSegment_DetectsABoneThroughTheBoxOnly()
    {
        var box = new PlacedBox("b", new Vector3(0f, 1f, 0f), new Vector3(0.5f, 0.5f, 0.5f), 0f, 0, 10);
        Assert.True(box.ContainsSegment(new Vector3(0f, 1f, -2f), new Vector3(0f, 1f, 2f)));
        Assert.True(box.ContainsSegment(new Vector3(0.4f, 1.4f, 0.4f), new Vector3(0f, 1f, 0f)));
        Assert.False(box.ContainsSegment(new Vector3(1f, 1f, -2f), new Vector3(1f, 1f, 2f)));
        Assert.False(box.ContainsSegment(new Vector3(0f, 2f, -2f), new Vector3(0f, 2f, 2f)));
        Assert.False(box.ContainsSegment(new Vector3(0f, 1f, 0.6f), new Vector3(0f, 1f, 2f)));
    }

    [Fact]
    public void PropBox_ContainsSegment_UndoesYaw()
    {
        // A thin slab (local x half 0.5, z half 0.05) yawed 90 degrees about +Y is long in world z and thin in world x.
        var slab = new PlacedBox("slab", new Vector3(0f, 1f, 0f), new Vector3(0.5f, 0.5f, 0.05f), 90f, 0, 10);
        Assert.True(slab.ContainsSegment(new Vector3(-2f, 1f, 0f), new Vector3(2f, 1f, 0f)));
        Assert.True(slab.ContainsSegment(new Vector3(0f, 1f, -2f), new Vector3(0f, 1f, 2f)));
        Assert.False(slab.ContainsSegment(new Vector3(0.4f, 1f, -2f), new Vector3(0.4f, 1f, 2f)));
        Assert.False(slab.ContainsSegment(new Vector3(-2f, 1f, 0.6f), new Vector3(2f, 1f, 0.6f)));
    }

    [Fact]
    public void PropPlacement_ScalesTheBoxesAroundTheRestHipsTheWayTheRendererDoes()
    {
        var spec = PropSpec.Parse(
            "{\"clip\":\"c\",\"props\":[{\"name\":\"b\",\"size\":[0.6,0.4,0.2],\"position\":[0.5,1.0,0.25],\"rotation\":[0,30,0],\"visibleFrom\":0,\"visibleTo\":9}]}");
        var box = Assert.Single(PropPlacement.Place(spec, 0.1f, -0.2f, 2f));
        Assert.Equal(1.1f, box.Center.X, 4);
        Assert.Equal(2.0f, box.Center.Y, 4);
        Assert.Equal(0.3f, box.Center.Z, 4);
        Assert.Equal(0.6f, box.HalfExtents.X, 4);
        Assert.Equal(0.4f, box.HalfExtents.Y, 4);
        Assert.Equal(0.2f, box.HalfExtents.Z, 4);
        Assert.Equal(30.0, box.YawRadians * 180.0 / MathF.PI, 3);
        Assert.Equal(0, box.VisibleFrom);
        Assert.Equal(9, box.VisibleTo);
    }

    [Fact]
    public void Centreline_FlagsABoneThroughAPropAndIgnoresTheFingerEndMarkers()
    {
        var rest = RestPositions();
        var hand = Soma.IndexOf(HumanoidJoint.LeftHand);
        var foreArm = Soma.IndexOf(HumanoidJoint.LeftLowerArm);
        var thumbEnd = Soma.IndexOf(HumanoidJoint.LeftHandThumbEnd);
        var frames = Repeated(8, _ => (Vector3[])rest.Clone());

        // A box around the middle of the LeftHand -> LeftHandThumbEnd bone: a finger end marker, not counted.
        var markerMid = (rest[hand] + rest[thumbEnd]) * 0.5f;
        var markerBox = new PlacedBox("prop", markerMid, new Vector3(0.02f, 0.02f, 0.02f), 0f, 0, 999);
        var marker = ReviewChecks.Centreline(Subject(frames, new[] { markerBox }));
        Assert.Equal(0, marker.Frames);
        Assert.Equal(CheckStatus.Pass, marker.Status);

        // A box around the middle of the LeftForeArm -> LeftHand bone: hit on every frame.
        var boneMid = (rest[foreArm] + rest[hand]) * 0.5f;
        var boneBox = new PlacedBox("prop", boneMid, new Vector3(0.02f, 0.02f, 0.02f), 0f, 0, 999);
        var hit = ReviewChecks.Centreline(Subject(frames, new[] { boneBox }));
        Assert.Equal(8, hit.Frames);
        Assert.Equal(CheckStatus.Fail, hit.Status);
        Assert.NotNull(hit.FirstHit);
    }

    [Fact]
    public void AirTime_PassesABallisticArcAndFailsTheSameRiseHeldInTheAirTwiceAsLong()
    {
        var arc = ReviewChecks.AirTime(AirSubject(10, 19));
        Assert.True(arc.HasAir);
        Assert.Equal(10, arc.FirstFrame);
        Assert.Equal(19, arc.LastFrame);
        Assert.InRange(arc.Ratio, 0.95, 1.1);
        Assert.Equal(CheckStatus.Pass, arc.Status);

        var slow = ReviewChecks.AirTime(AirSubject(5, 24));
        Assert.True(slow.Ratio > 1.9, $"ratio {slow.Ratio:0.00}");
        Assert.Equal(CheckStatus.Fail, slow.Status);

        var grounded = ReviewChecks.AirTime(Subject(Repeated(15, _ => RestPositions())));
        Assert.False(grounded.HasAir);
        Assert.Equal(CheckStatus.Pass, grounded.Status);
    }

    [Fact]
    public void StepBoundary_FailsAPauseAtTheBoundaryAndAcceptsEvenMotionOrAHold()
    {
        var even = ReviewChecks.StepBoundary(StepSubject(dipAdvance: 0.01f), StepAt(15));
        var sample = Assert.Single(even.Checked);
        Assert.Equal(15, sample.Frame);
        Assert.Equal(1.0, sample.Ratio, 3);
        Assert.Equal(CheckStatus.Pass, even.Status);

        var pause = ReviewChecks.StepBoundary(StepSubject(dipAdvance: 0.002f), StepAt(15));
        var dip = Assert.Single(pause.Checked);
        Assert.Equal(0.2, dip.Ratio, 3);
        Assert.Equal(CheckStatus.Fail, pause.Status);

        var hold = ReviewChecks.StepBoundary(Subject(Repeated(30, _ => RestPositions())), StepAt(15));
        Assert.Empty(hold.Checked);
        Assert.Equal(1, hold.Holds);
        Assert.Equal(CheckStatus.Pass, hold.Status);

        // The start frame and the named mid-transition captures are not step boundaries.
        var filtered = ReviewChecks.StepBoundary(
            StepSubject(dipAdvance: 0.002f),
            new[] { new ClipCapture("start", 0), new ClipCapture("first_transition_mid", 15) });
        Assert.Empty(filtered.Checked);
        Assert.Equal(0, filtered.Holds);
    }

    [Fact]
    public void FootDip_FlagsTwoCentimetresBelowRestHeightAndAcceptsHalfACentimetre()
    {
        var deep = ReviewChecks.FootDip(DipSubject(0.02f));
        Assert.Equal(CheckStatus.Fail, deep.Status);
        Assert.Equal(5, deep.Frame);
        Assert.Equal("LeftFoot", deep.Joint);
        Assert.Equal(0.02, deep.Deepest, 4);

        var shallow = ReviewChecks.FootDip(DipSubject(0.005f));
        Assert.Equal(CheckStatus.Pass, shallow.Status);
    }

    [Fact]
    public void HipsEarly_FlagsAHipDropBeforeTheFeetArriveAndAcceptsItOnceTheyAreHome()
    {
        var early = ReviewChecks.HipsEarly(HipsSubject(feetHomeFrom: 20));
        Assert.Equal(5, early.Frames);
        Assert.Equal(15, early.FirstFrame);
        Assert.Equal(19, early.LastFrame);
        Assert.Equal(CheckStatus.Fail, early.Status);

        var home = ReviewChecks.HipsEarly(HipsSubject(feetHomeFrom: 15));
        Assert.Equal(0, home.Frames);
        Assert.Equal(CheckStatus.Pass, home.Status);
    }

    [Fact]
    public void HandOnBox_CountsFramesWithinThreeCentimetresOfTheTopOnly()
    {
        var box = new PlacedBox("vault_box", new Vector3(0f, 0.475f, 0.65f), new Vector3(0.3f, 0.475f, 0.13f), 0f, 0, 999);
        var hand = Soma.IndexOf(HumanoidJoint.LeftHand);

        ClipSubject OnBox(int first, int last)
            => Subject(
                Repeated(12, frame =>
                {
                    var positions = RestPositions();
                    if (frame >= first && frame <= last)
                    {
                        positions[hand] = new Vector3(0.05f, 0.94f, 0.65f);
                    }

                    return positions;
                }),
                new[] { box });

        var four = ReviewChecks.HandOnBox(OnBox(3, 6));
        Assert.True(four.HasVaultBox);
        Assert.Equal(4, four.Frames);
        Assert.Equal(0.01, four.ClosestGap, 4);
        Assert.Equal(CheckStatus.Pass, four.Status);

        var three = ReviewChecks.HandOnBox(OnBox(3, 5));
        Assert.Equal(3, three.Frames);
        Assert.Equal(CheckStatus.Fail, three.Status);

        var never = ReviewChecks.HandOnBox(Subject(Repeated(5, _ => RestPositions()), new[] { box }));
        Assert.Equal(0, never.Frames);
        Assert.Equal(CheckStatus.Fail, never.Status);

        var noVault = ReviewChecks.HandOnBox(Subject(Repeated(5, _ => RestPositions())));
        Assert.False(noVault.HasVaultBox);
        Assert.Equal(CheckStatus.NotApplicable, noVault.Status);
    }

    /// <summary>A jump: the feet lift more than 5 cm off their rest height over [firstAir, lastAir] and the hips trace one parabolic arc over the same interval.</summary>
    private static ClipSubject AirSubject(int firstAir, int lastAir)
    {
        var rest = RestPositions();
        var hips = Soma.IndexOf(HumanoidJoint.Hips);
        var frames = Repeated(30, frame =>
        {
            var positions = (Vector3[])rest.Clone();
            if (frame >= firstAir && frame <= lastAir)
            {
                foreach (var foot in FootJoints)
                {
                    positions[foot] = rest[foot] + new Vector3(0f, 0.2f, 0f);
                }

                var u = (frame - firstAir) / (float)(lastAir - firstAir);
                positions[hips] = rest[hips] + new Vector3(0f, 4f * 0.136f * u * (1f - u), 0f);
            }

            return positions;
        });
        return Subject(frames);
    }

    /// <summary>Every joint advances 1 cm per frame along +Z, except the advance into frame <paramref name="dipFrame"/> + 1 which is <paramref name="dipAdvance"/> metres.</summary>
    private static ClipSubject StepSubject(float dipAdvance)
    {
        var rest = RestPositions();
        var z = 0f;
        var frames = Repeated(30, frame =>
        {
            if (frame > 0)
            {
                z += frame == 16 ? dipAdvance : 0.01f;
            }

            return rest.Select(point => point + new Vector3(0f, 0f, z)).ToArray();
        });
        return Subject(frames);
    }

    private static ClipSubject DipSubject(float dip)
    {
        var rest = RestPositions();
        var foot = Soma.IndexOf(HumanoidJoint.LeftFoot);
        return Subject(Repeated(10, frame =>
        {
            var positions = (Vector3[])rest.Clone();
            if (frame == 5)
            {
                positions[foot] = rest[foot] - new Vector3(0f, dip, 0f);
            }

            return positions;
        }));
    }

    private static ClipSubject HipsSubject(int feetHomeFrom)
    {
        var rest = RestPositions();
        var hips = Soma.IndexOf(HumanoidJoint.Hips);
        return Subject(Repeated(30, frame =>
        {
            var positions = (Vector3[])rest.Clone();
            if (frame >= 15)
            {
                positions[hips] = rest[hips] - new Vector3(0f, 0.2f, 0f);
            }

            if (frame >= feetHomeFrom)
            {
                foreach (var foot in FootJoints)
                {
                    positions[foot] = rest[foot] + new Vector3(0f, 0f, 0.4f);
                }
            }

            return positions;
        }));
    }
}
