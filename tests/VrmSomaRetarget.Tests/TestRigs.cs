namespace VrmSomaRetarget.Tests;

/// <summary>The test fixtures: the two CC0 VRM files copied into the test output directory.</summary>
internal static class TestRigs
{
    private static readonly Lazy<VrmModel> DefaultModel = new(() => VrmAdapter.ReadFile(TestPaths.Fixture("humanis-default.vrm")));
    private static readonly Lazy<VrmModel> WickModel = new(() => VrmAdapter.ReadFile(TestPaths.Fixture("humanis-wick.vrm")));

    public static VrmModel Default => DefaultModel.Value;
    public static VrmModel Wick => WickModel.Value;
    public static Skeleton DefaultSkeleton => Default.Skeleton!;
    public static Skeleton WickSkeleton => Wick.Skeleton!;
    public static Skeleton Soma => SomaAdapter.Skeleton;
}

internal static class TestPaths
{
    public static string Fixture(string fileName) => Path.Combine(AppContext.BaseDirectory, "fixtures", fileName);
}
