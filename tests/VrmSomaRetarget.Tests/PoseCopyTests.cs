namespace VrmSomaRetarget.Tests;

/// <summary>
/// <see cref="Pose.WithJointPositions"/> documents that the arrays are copied: a pose built
/// from another one owns its arrays, so editing either pose (or the array handed in) never
/// changes the other.
/// </summary>
public class PoseCopyTests
{
    [Fact]
    public void WithJointPositions_Copies_Both_Arrays()
    {
        var rotations = new[] { Quaternion.Identity, TestPoses.X(10f) };
        var positions = new[] { new Vector3(1f, 2f, 3f), new Vector3(4f, 5f, 6f) };
        var original = new Pose(rotations, new Vector3(0f, 1f, 0f));
        var copy = original.WithJointPositions(positions);

        Assert.NotSame(original.LocalRotations, copy.LocalRotations);
        Assert.NotSame(positions, copy.JointPositions);

        copy.LocalRotations[0] = TestPoses.Y(20f);
        copy.JointPositions![0] = new Vector3(9f, 9f, 9f);
        positions[1] = new Vector3(-1f, -1f, -1f);

        Assert.Equal(Quaternion.Identity, original.LocalRotations[0]);
        Assert.Equal(2, original.LocalRotations.Length);
        Assert.Null(original.JointPositions);
        // The copy keeps the value it was built with, not the caller's later edit of its array.
        Assert.Equal(new Vector3(9f, 9f, 9f), copy.JointPositions[0]);
        Assert.Equal(new Vector3(4f, 5f, 6f), copy.JointPositions[1]);

        var withoutPositions = original.WithJointPositions(null);
        Assert.Null(withoutPositions.JointPositions);
        withoutPositions.LocalRotations[1] = TestPoses.Z(5f);
        AssertMath.QuaternionNear(TestPoses.X(10f), original.LocalRotations[1], 1e-6f, "source array untouched");
    }
}
