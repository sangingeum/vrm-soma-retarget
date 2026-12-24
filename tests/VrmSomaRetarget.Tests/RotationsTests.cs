namespace VrmSomaRetarget.Tests;

/// <summary>
/// T6 of the implementation contract: the 6D rotation conversion, the matrix-quaternion
/// round trip, the angle metric, the half-angle split and the heading.
/// </summary>
public class RotationsTests
{
    [Fact]
    public void Matrix_Quaternion_RoundTrip_ForRandomRotations()
    {
        var random = new Random(20261224);
        double maxDegrees = 0.0;
        for (var i = 0; i < 2000; i++)
        {
            var q = RandomRotations.Next(random);
            var m = Mat3.FromQuaternion(q);
            var back = m.ToQuaternion();
            maxDegrees = Math.Max(maxDegrees, QuaternionMath.AngleBetweenDegrees(q, back));
            AssertNear(1.0, m.Determinant, 1e-5, "rotation matrix determinant");
        }

        Assert.True(maxDegrees <= 1e-3, $"matrix -> quaternion round trip max angle error {maxDegrees:0.######e+0} deg exceeds 1e-3 deg");
    }

    [Fact]
    public void Rotation6D_Quaternion_Rotation6D_RoundTrip_ForRandomRotations()
    {
        var random = new Random(7001);
        double maxAngleRadians = 0.0;
        double maxComponent = 0.0;
        for (var i = 0; i < 2000; i++)
        {
            var q = RandomRotations.Next(random);
            var d = Rotation6D.FromQuaternion(q);
            var matrix = Rotation6D.ToMatrix(d, out var degenerate);
            Assert.False(degenerate);
            var back = matrix.ToQuaternion();
            maxAngleRadians = Math.Max(maxAngleRadians, QuaternionMath.AngleBetweenRadians(q, back));
            var d2 = Rotation6D.FromQuaternion(back);
            for (var k = 0; k < 6; k++)
            {
                maxComponent = Math.Max(maxComponent, Math.Abs(d[k] - d2[k]));
            }
        }

        Assert.True(maxAngleRadians <= 1e-4, $"6D round trip max angle error {maxAngleRadians:0.######e+0} rad exceeds 1e-4 rad");
        Assert.True(maxComponent <= 1e-4, $"6D round trip max component error {maxComponent:0.######e+0} exceeds 1e-4");
    }

    [Theory]
    [MemberData(nameof(HalfTurnAxes))]
    public void Rotation6D_Reconstructs_ExactHalfTurns_WithDetPlusOne(float ax, float ay, float az)
    {
        var axis = new Vector3(ax, ay, az);
        var q = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(Vector3.Normalize(axis), MathF.PI));
        var d = Rotation6D.FromQuaternion(q);
        var matrix = Rotation6D.ToMatrix(d, out var degenerate);
        Assert.False(degenerate);
        AssertNear(1.0, matrix.Determinant, 1e-5, "half-turn determinant");
        var back = matrix.ToQuaternion();
        AssertNear(0.0, QuaternionMath.AngleBetweenDegrees(q, back), 1e-3, "half-turn reconstruction angle");
    }

    public static IEnumerable<object[]> HalfTurnAxes()
    {
        yield return new object[] { 1f, 0f, 0f };
        yield return new object[] { 0f, 1f, 0f };
        yield return new object[] { 0f, 0f, 1f };
        yield return new object[] { 1f, 1f, 1f };
    }

    [Fact]
    public void Rotation6D_Projects_LeftHandedInput_Onto_ProperRotation()
    {
        // 6D of diag(1, 1, -1): columns 0 and 1 are the identity axes, which is a proper rotation.
        var d = new[] { 1f, 0f, 0f, 0f, 1f, 0f };
        var matrix = Rotation6D.ToMatrix(d, out var degenerate);
        Assert.False(degenerate);
        AssertNear(1.0, matrix.Determinant, 1e-5, "determinant after projection");
        AssertNear(1.0, matrix.M00, 1e-6);
        AssertNear(1.0, matrix.M11, 1e-6);
        AssertNear(1.0, matrix.M22, 1e-6);
    }

    [Fact]
    public void Rotation6D_FiveDecimalValues_Reconstruct_Within_OneThousandthOfADegree()
    {
        var random = new Random(55);
        double maxDegrees = 0.0;
        for (var i = 0; i < 500; i++)
        {
            var q = RandomRotations.Next(random);
            var d = Rotation6D.FromQuaternion(q);
            for (var k = 0; k < 6; k++)
            {
                d[k] = MathF.Round(d[k] * 100000f) / 100000f;
            }

            var back = Rotation6D.ToMatrix(d, out _).ToQuaternion();
            maxDegrees = Math.Max(maxDegrees, QuaternionMath.AngleBetweenDegrees(q, back));
        }

        Assert.True(maxDegrees <= 1e-3, $"five-decimal 6D reconstruction max angle error {maxDegrees:0.######} deg exceeds 1e-3 deg");
    }

    [Fact]
    public void Rotation6D_DegenerateInput_IsFlagged_And_ReturnsAProperRotation()
    {
        // The second column is parallel to the first: invalid SO(3) data.
        var d = new[] { 0f, 1f, 0f, 0f, 2f, 0f };
        var matrix = Rotation6D.ToMatrix(d, out var degenerate);
        Assert.True(degenerate);
        AssertNear(1.0, matrix.Determinant, 1e-5, "degenerate reconstruction determinant");
        AssertNear(1.0, matrix.Column0.Length(), 1e-5, "first column length");
        AssertNear(1.0, matrix.Column1.Length(), 1e-5, "second column length");
        AssertNear(0.0, Vector3.Dot(matrix.Column0, matrix.Column1), 1e-5, "columns orthogonal");
    }

    [Fact]
    public void Rotation6D_ZeroFirstColumn_IsDegenerate_AndReturnsAProperRotation()
    {
        // x_raw is the zero vector; the length guard must fire before any division.
        var d = new[] { 0f, 0f, 0f, 0f, 1f, 0f };
        var matrix = Rotation6D.ToMatrix(d, out var degenerate);
        Assert.True(degenerate);
        AssertProperRotation(matrix, "zero first column");
        AssertNear(1.0, matrix.M00, 1e-6, "fallback first column is +X");
    }

    [Fact]
    public void Rotation6D_ZeroSecondColumn_IsDegenerate_AndReturnsAProperRotation()
    {
        var d = new[] { 1f, 0f, 0f, 0f, 0f, 0f };
        var matrix = Rotation6D.ToMatrix(d, out var degenerate);
        Assert.True(degenerate);
        AssertProperRotation(matrix, "zero second column");
        AssertNear(1.0, matrix.M00, 1e-6, "first column kept as +X");
    }

    [Fact]
    public void Rotation6D_BothColumnsZero_IsDegenerate_AndReturnsAProperRotation()
    {
        var d = new[] { 0f, 0f, 0f, 0f, 0f, 0f };
        var matrix = Rotation6D.ToMatrix(d, out var degenerate);
        Assert.True(degenerate);
        AssertProperRotation(matrix, "both columns zero");
    }

    [Theory]
    [MemberData(nameof(NonFiniteSixD))]
    public void Rotation6D_NonFiniteInput_IsDegenerate_AndReturnsIdentity(float[] d)
    {
        var matrix = Rotation6D.ToMatrix(d, out var degenerate);
        Assert.True(degenerate);
        AssertProperRotation(matrix, "non-finite input");
        Assert.Equal(Mat3.Identity, matrix);

        var q = Rotation6D.ToQuaternion(d, out var degenerateQuaternion);
        Assert.True(degenerateQuaternion);
        Assert.True(
            float.IsFinite(q.X) && float.IsFinite(q.Y) && float.IsFinite(q.Z) && float.IsFinite(q.W),
            $"non-finite input produced a non-finite quaternion ({q.X}, {q.Y}, {q.Z}, {q.W})");
        Assert.Equal(Quaternion.Identity, q);
    }

    public static IEnumerable<object[]> NonFiniteSixD()
    {
        yield return new object[] { new[] { float.NaN, 0f, 0f, 0f, 1f, 0f } };
        yield return new object[] { new[] { 0f, float.NaN, 0f, 0f, 1f, 0f } };
        yield return new object[] { new[] { 0f, 0f, 1f, float.NaN, 0f, 0f } };
        yield return new object[] { new[] { 1f, 0f, 0f, 0f, float.PositiveInfinity, 0f } };
        yield return new object[] { new[] { 1f, 0f, 0f, 0f, 1f, float.NegativeInfinity } };
        yield return new object[] { new[] { float.PositiveInfinity, 0f, 0f, 0f, 1f, 0f } };
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(1.0)]
    [InlineData(90.0)]
    [InlineData(179.9)]
    public void AngleBetweenDegrees_MatchesTheRotationAngle_And_IgnoresSign(double degrees)
    {
        var axis = Vector3.Normalize(new Vector3(0.3f, -0.7f, 0.5f));
        var q = Quaternion.CreateFromAxisAngle(axis, (float)(degrees * Math.PI / 180.0));
        var identity = Quaternion.Identity;
        AssertNear(degrees, QuaternionMath.AngleBetweenDegrees(identity, q), 1e-3, "angle from identity");
        AssertNear(degrees, QuaternionMath.AngleBetweenDegrees(identity, Quaternion.Negate(q)), 1e-3, "angle from negated quaternion");
        AssertNear(0.0, QuaternionMath.AngleBetweenDegrees(q, Quaternion.Negate(q)), 1e-6, "angle between q and -q");
        AssertNear(0.0, QuaternionMath.AngleBetweenDegrees(q, q), 1e-9, "angle between q and q");
    }

    [Fact]
    public void SlerpHalf_SquaresBackToTheRotation()
    {
        var random = new Random(99);
        for (var i = 0; i < 200; i++)
        {
            var q = RandomRotations.Next(random);
            var half = QuaternionMath.SlerpHalf(q);
            var squared = QuaternionMath.Multiply(half, half);
            AssertNear(0.0, QuaternionMath.AngleBetweenDegrees(q, squared), 1e-3, "half rotation squared");
            AssertNear(0.0, QuaternionMath.AngleBetweenDegrees(half, QuaternionMath.Slerp(Quaternion.Identity, q, 0.5f)), 1e-3, "SlerpHalf vs Slerp(I, q, 0.5)");
        }
    }

    [Fact]
    public void SlerpHalf_OfAHalfTurn_IsAQuarterTurn()
    {
        var q = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI);
        var half = QuaternionMath.SlerpHalf(q);
        var squared = QuaternionMath.Multiply(half, half);
        AssertNear(0.0, QuaternionMath.AngleBetweenDegrees(q, squared), 1e-3, "half turn squared");
        AssertNear(90.0, QuaternionMath.AngleBetweenDegrees(Quaternion.Identity, half), 1e-3, "half of a half turn");
    }

    [Fact]
    public void SlerpHalf_OfAQuarterTurn_AboutY_MatchesTheWorkedValues()
    {
        // 90 degrees about Y; the wrong vector-only normalisation gives ~60.72 degrees (MATH section 6.4).
        var q = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2f);
        var half = QuaternionMath.SlerpHalf(q);
        AssertNear(45.0, QuaternionMath.AngleBetweenDegrees(Quaternion.Identity, half), 1e-3, "half of 90 degrees about Y");
        AssertNear(0.0, half.X, 1e-5, "half X");
        AssertNear(0.38268343, half.Y, 1e-5, "half Y");
        AssertNear(0.0, half.Z, 1e-5, "half Z");
        AssertNear(0.92387953, half.W, 1e-5, "half W");
        AssertNear(0.0, QuaternionMath.AngleBetweenDegrees(q, QuaternionMath.Multiply(half, half)), 1e-3, "quarter turn half squared");
    }

    [Theory]
    [MemberData(nameof(HalfTurnAxes))]
    public void SlerpHalf_OfAQuarterTurn_IsExactlyFortyFiveDegrees(float ax, float ay, float az)
    {
        var axis = Vector3.Normalize(new Vector3(ax, ay, az));
        var q = Quaternion.CreateFromAxisAngle(axis, MathF.PI / 2f);
        var half = QuaternionMath.SlerpHalf(q);
        AssertNear(45.0, QuaternionMath.AngleBetweenDegrees(Quaternion.Identity, half), 1e-3, "half of a quarter turn");
        AssertNear(0.0, QuaternionMath.AngleBetweenDegrees(half, Quaternion.CreateFromAxisAngle(axis, MathF.PI / 4f)), 1e-3, "half axis and angle");
        AssertNear(0.0, QuaternionMath.AngleBetweenDegrees(q, QuaternionMath.Multiply(half, half)), 1e-3, "quarter turn half squared");
    }

    [Fact]
    public void SlerpHalf_IsSignInvariant_QAndNegatedQ()
    {
        var random = new Random(314);
        for (var i = 0; i < 200; i++)
        {
            var q = RandomRotations.Next(random);
            var half = QuaternionMath.SlerpHalf(q);
            var halfNegated = QuaternionMath.SlerpHalf(Quaternion.Negate(q));
            AssertNear(0.0, QuaternionMath.AngleBetweenDegrees(half, halfNegated), 1e-4, "SlerpHalf(q) vs SlerpHalf(-q)");
            AssertNear(0.0, QuaternionMath.AngleBetweenDegrees(q, QuaternionMath.Multiply(halfNegated, halfNegated)), 1e-4, "negated half squared");
        }
    }

    [Fact]
    public void SlerpHalf_AtHalfTurnBoundary_IsDeterministic_ForQAndNegatedQ()
    {
        // At 180 degrees the minimax factorization of the neck split is not unique (MATH section 10.1):
        // R(u, pi) = R(u, pi/2)^2 = R(-u, pi/2)^2. The implementation's sign rule (flip so that w >= 0,
        // and at w == 0 keep the incoming vector sign) picks a deterministic half per input.
        var axis = Vector3.Normalize(new Vector3(0.3f, -0.7f, 0.5f));
        var q = Quaternion.CreateFromAxisAngle(axis, MathF.PI);
        var half = QuaternionMath.SlerpHalf(q);
        var halfNegated = QuaternionMath.SlerpHalf(Quaternion.Negate(q));

        // Float cos(pi/2) is about -4.4e-8, not zero, so both signs canonicalise to the same half.
        AssertNear(0.0, QuaternionMath.AngleBetweenDegrees(half, halfNegated), 1e-5, "half turn: SlerpHalf(q) vs SlerpHalf(-q)");
        AssertNear(0.0, QuaternionMath.AngleBetweenDegrees(q, QuaternionMath.Multiply(half, half)), 1e-3, "half turn half squared");
        AssertNear(0.0, QuaternionMath.AngleBetweenDegrees(q, QuaternionMath.Multiply(halfNegated, halfNegated)), 1e-3, "negated half turn half squared");

        // With w exactly zero the sign rule cannot distinguish q from -q and returns the two
        // opposite halves; each squares back to the same 180 degree rotation.
        var exact = new Quaternion(0f, 1f, 0f, 0f);
        var exactHalf = QuaternionMath.SlerpHalf(exact);
        AssertNear(0.0, exactHalf.X, 1e-6, "w=0 half X");
        AssertNear(0.70710678, exactHalf.Y, 1e-6, "w=0 half Y");
        AssertNear(0.0, exactHalf.Z, 1e-6, "w=0 half Z");
        AssertNear(0.70710678, exactHalf.W, 1e-6, "w=0 half W");

        var exactNegatedHalf = QuaternionMath.SlerpHalf(Quaternion.Negate(exact));
        AssertNear(0.0, exactNegatedHalf.X, 1e-6, "w=0 negated half X");
        AssertNear(-0.70710678, exactNegatedHalf.Y, 1e-6, "w=0 negated half Y");
        AssertNear(0.0, exactNegatedHalf.Z, 1e-6, "w=0 negated half Z");
        AssertNear(0.70710678, exactNegatedHalf.W, 1e-6, "w=0 negated half W");

        AssertNear(0.0, QuaternionMath.AngleBetweenDegrees(exact, QuaternionMath.Multiply(exactHalf, exactHalf)), 1e-5, "w=0 half squared");
        AssertNear(0.0, QuaternionMath.AngleBetweenDegrees(exact, QuaternionMath.Multiply(exactNegatedHalf, exactNegatedHalf)), 1e-5, "w=0 negated half squared");
    }

    [Fact]
    public void Heading_FromLegPositions_FacesPlusZ_AtRest_AndTurnsWithTheRig()
    {
        var atRest = SomaAdapter.HeadingFromLegs(new Vector3(0.10039f, 0.92874f, 0.02683f), new Vector3(-0.10052f, 0.93014f, 0.02706f));
        AssertNear(0.0, atRest, 0.01, "rest heading in degrees");

        // Facing +X: rotate the leg pair -90 degrees about Y.
        var facingX = SomaAdapter.HeadingFromLegs(new Vector3(0.02683f, 0.92874f, -0.10039f), new Vector3(0.02706f, 0.93014f, 0.10052f));
        AssertNear(90.0, facingX * 180.0 / Math.PI, 0.5, "heading facing +X");
    }

    private static void AssertProperRotation(Mat3 matrix, string what)
    {
        foreach (var value in new[]
                 {
                     matrix.M00, matrix.M01, matrix.M02,
                     matrix.M10, matrix.M11, matrix.M12,
                     matrix.M20, matrix.M21, matrix.M22,
                 })
        {
            Assert.True(float.IsFinite(value), $"{what}: matrix contains a non-finite component ({value})");
        }

        AssertNear(1.0, matrix.Determinant, 1e-5, $"{what} determinant");
        AssertNear(1.0, matrix.Column0.Length(), 1e-5, $"{what} column 0 length");
        AssertNear(1.0, matrix.Column1.Length(), 1e-5, $"{what} column 1 length");
        AssertNear(1.0, matrix.Column2.Length(), 1e-5, $"{what} column 2 length");
        AssertNear(0.0, Vector3.Dot(matrix.Column0, matrix.Column1), 1e-5, $"{what} columns 0 and 1 orthogonal");
        AssertNear(0.0, Vector3.Dot(matrix.Column0, matrix.Column2), 1e-5, $"{what} columns 0 and 2 orthogonal");
        AssertNear(0.0, Vector3.Dot(matrix.Column1, matrix.Column2), 1e-5, $"{what} columns 1 and 2 orthogonal");
    }

    private static void AssertNear(double expected, double actual, double tolerance, string? what = null)
    {
        if (Math.Abs(expected - actual) > tolerance)
        {
            throw new Xunit.Sdk.XunitException($"{what ?? "value"}: expected {expected:0.######} +/- {tolerance:0.######e+0} but was {actual:0.######}");
        }
    }
}
