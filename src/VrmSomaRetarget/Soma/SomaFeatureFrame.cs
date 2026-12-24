namespace VrmSomaRetarget.Soma;

/// <summary>
/// One frame of the SOMA motion feature tensor: the 87 joint positions relative to the root's
/// ground position and the 180 rotation values packed as <c>local_poses</c>, plus the global
/// root feature (position + heading) and the local root feature (velocities + root height).
/// </summary>
/// <remarks>
/// Layout (SOMA model order, see <see cref="SomaAdapter"/>):
/// <list type="bullet">
/// <item><description><c>local_poses[0..86]</c>: 29 joint positions, joint <c>j = 1..29</c> at
/// <c>3 * (j - 1)</c>, relative to the root ground position <c>g = (hips.x, 0, hips.z)</c>.</description></item>
/// <item><description><c>local_poses[87..266]</c>: 30 6D rotations, joint <c>j</c> at
/// <c>87 + 6 * j</c>.</description></item>
/// <item><description><c>global_root_values</c>: <c>[hips.x, hips.y, hips.z, cos(heading), sin(heading)]</c>.</description></item>
/// <item><description><c>local_root_values</c>: <c>[heading_rate, d(hips.x)/dt, d(hips.z)/dt, hips.y]</c> for the
/// next frame at 30 Hz; zero velocities for a single-frame encode.</description></item>
/// </list>
/// </remarks>
public sealed class SomaFeatureFrame
{
    /// <summary>Number of values in the position block (29 joints times 3).</summary>
    public const int PositionLength = 87;

    /// <summary>Number of values in the rotation block (30 joints times 6).</summary>
    public const int Rotation6DLength = 180;

    /// <summary>Length of <c>local_poses</c> (87 + 180).</summary>
    public const int LocalPosesLength = PositionLength + Rotation6DLength;

    /// <summary>Length of the global root feature.</summary>
    public const int GlobalRootLength = 5;

    /// <summary>Length of the local root feature.</summary>
    public const int LocalRootLength = 4;

    public SomaFeatureFrame(float[] localPoses, float[] globalRootValues, float[] localRootValues)
    {
        ArgumentNullException.ThrowIfNull(localPoses);
        ArgumentNullException.ThrowIfNull(globalRootValues);
        ArgumentNullException.ThrowIfNull(localRootValues);
        if (localPoses.Length != LocalPosesLength)
        {
            throw new ArgumentException($"Expected {LocalPosesLength} local pose values, got {localPoses.Length}.", nameof(localPoses));
        }

        if (globalRootValues.Length != GlobalRootLength)
        {
            throw new ArgumentException($"Expected {GlobalRootLength} global root values, got {globalRootValues.Length}.", nameof(globalRootValues));
        }

        if (localRootValues.Length != LocalRootLength)
        {
            throw new ArgumentException($"Expected {LocalRootLength} local root values, got {localRootValues.Length}.", nameof(localRootValues));
        }

        LocalPoses = localPoses;
        GlobalRootValues = globalRootValues;
        LocalRootValues = localRootValues;
    }

    /// <summary>The 267 <c>local_poses</c> values: 87 positions followed by 180 rotation values.</summary>
    public float[] LocalPoses { get; }

    /// <summary><c>[hips.x, hips.y, hips.z, cos(heading), sin(heading)]</c>.</summary>
    public float[] GlobalRootValues { get; }

    /// <summary><c>[heading_rate, d(hips.x)/dt, d(hips.z)/dt, hips.y]</c>.</summary>
    public float[] LocalRootValues { get; }
}
