namespace VrmSomaRetarget.Tests;

/// <summary>Random unit quaternions with a fixed seed, so every run samples the same rotations.</summary>
internal static class RandomRotations
{
    public static Quaternion Next(Random random)
    {
        // Uniform on the unit quaternion sphere (Shoemake).
        var u1 = (float)random.NextDouble();
        var u2 = (float)random.NextDouble();
        var u3 = (float)random.NextDouble();
        var x = MathF.Sqrt(1f - u1) * MathF.Sin(2f * MathF.PI * u2);
        var y = MathF.Sqrt(1f - u1) * MathF.Cos(2f * MathF.PI * u2);
        var z = MathF.Sqrt(u1) * MathF.Sin(2f * MathF.PI * u3);
        var w = MathF.Sqrt(u1) * MathF.Cos(2f * MathF.PI * u3);
        return QuaternionMath.Normalize(new Quaternion(x, y, z, w));
    }
}
