using Xunit.Sdk;

namespace VrmSomaRetarget.Tests;

/// <summary>Assertions with tolerances and readable failure messages (sign-invariant quaternion equality).</summary>
internal static class AssertMath
{
    public static void QuaternionNear(Quaternion expected, Quaternion actual, float tolerance = 1e-4f, string? because = null)
    {
        var candidate = Quaternion.Dot(expected, actual) < 0f ? Quaternion.Negate(actual) : actual;
        var dx = MathF.Abs(expected.X - candidate.X);
        var dy = MathF.Abs(expected.Y - candidate.Y);
        var dz = MathF.Abs(expected.Z - candidate.Z);
        var dw = MathF.Abs(expected.W - candidate.W);
        var max = MathF.Max(MathF.Max(dx, dy), MathF.Max(dz, dw));
        if (max > tolerance)
        {
            throw new XunitException(
                $"Quaternion expected ({expected.X:0.#####}, {expected.Y:0.#####}, {expected.Z:0.#####}, {expected.W:0.#####}) "
                + $"but was ({actual.X:0.#####}, {actual.Y:0.#####}, {actual.Z:0.#####}, {actual.W:0.#####}); "
                + $"max component difference {max:0.######e+0} > {tolerance:0.######e+0}" + (because is null ? string.Empty : $" ({because})"));
        }
    }

    public static void VectorNear(Vector3 expected, Vector3 actual, float tolerance = 1e-4f, string? because = null)
    {
        var dx = MathF.Abs(expected.X - actual.X);
        var dy = MathF.Abs(expected.Y - actual.Y);
        var dz = MathF.Abs(expected.Z - actual.Z);
        var max = MathF.Max(MathF.Max(dx, dy), dz);
        if (max > tolerance)
        {
            throw new XunitException(
                $"Vector expected ({expected.X:0.#####}, {expected.Y:0.#####}, {expected.Z:0.#####}) "
                + $"but was ({actual.X:0.#####}, {actual.Y:0.#####}, {actual.Z:0.#####}); "
                + $"max component difference {max:0.######e+0} > {tolerance:0.######e+0}" + (because is null ? string.Empty : $" ({because})"));
        }
    }

    public static void AngleNear(Quaternion expected, Quaternion actual, double toleranceDegrees, string? because = null)
    {
        var angle = QuaternionMath.AngleBetweenDegrees(expected, actual);
        if (angle > toleranceDegrees)
        {
            throw new XunitException(
                $"Angle between expected ({expected.X:0.#####}, {expected.Y:0.#####}, {expected.Z:0.#####}, {expected.W:0.5#####}) "
                + $"and actual ({actual.X:0.#####}, {actual.Y:0.#####}, {actual.Z:0.#####}, {actual.W:0.5#####}) "
                + $"is {angle:0.######} deg > {toleranceDegrees:0.######} deg" + (because is null ? string.Empty : $" ({because})"));
        }
    }

    public static void ValueNear(double expected, double actual, double tolerance, string? because = null)
    {
        if (Math.Abs(expected - actual) > tolerance)
        {
            throw new XunitException(
                $"Expected {expected:0.######} +/- {tolerance:0.######e+0} but was {actual:0.######}" + (because is null ? string.Empty : $" ({because})"));
        }
    }
}
