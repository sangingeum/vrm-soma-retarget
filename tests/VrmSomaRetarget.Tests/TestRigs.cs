namespace VrmSomaRetarget.Tests;

/// <summary>
/// The test fixtures copied into the test output directory: the two home-made CC0 VRM 1.0 files
/// (humanis-default, humanis-wick) and the five public VRM files (VRM 1.0: VRM1_Constraint_Twist_Sample,
/// Seed-san; VRM 0.x: Sendagaya_Shibu, Sakurada_Fumiriya, Sendagaya_Shino).
/// </summary>
internal static class TestRigs
{
    private static readonly Lazy<VrmModel> DefaultModel = new(() => VrmAdapter.ReadFile(TestPaths.Fixture("humanis-default.vrm")));
    private static readonly Lazy<VrmModel> WickModel = new(() => VrmAdapter.ReadFile(TestPaths.Fixture("humanis-wick.vrm")));
    private static readonly Lazy<VrmModel> ConstraintTwistModel = new(() => VrmAdapter.ReadFile(TestPaths.Fixture("VRM1_Constraint_Twist_Sample.vrm")));
    private static readonly Lazy<VrmModel> SeedSanModel = new(() => VrmAdapter.ReadFile(TestPaths.Fixture("Seed-san.vrm")));
    private static readonly Lazy<VrmModel> ShibuModel = new(() => VrmAdapter.ReadFile(TestPaths.Fixture("Sendagaya_Shibu.vrm")));
    private static readonly Lazy<VrmModel> FumiriyaModel = new(() => VrmAdapter.ReadFile(TestPaths.Fixture("Sakurada_Fumiriya.vrm")));
    private static readonly Lazy<VrmModel> ShinoModel = new(() => VrmAdapter.ReadFile(TestPaths.Fixture("Sendagaya_Shino.vrm")));

    public static VrmModel Default => DefaultModel.Value;
    public static VrmModel Wick => WickModel.Value;
    public static VrmModel ConstraintTwist => ConstraintTwistModel.Value;
    public static VrmModel SeedSan => SeedSanModel.Value;
    public static VrmModel Shibu => ShibuModel.Value;
    public static VrmModel Fumiriya => FumiriyaModel.Value;
    public static VrmModel Shino => ShinoModel.Value;
    public static Skeleton DefaultSkeleton => Default.Skeleton!;
    public static Skeleton WickSkeleton => Wick.Skeleton!;
    public static Skeleton ConstraintTwistSkeleton => ConstraintTwist.Skeleton!;
    public static Skeleton SeedSanSkeleton => SeedSan.Skeleton!;
    public static Skeleton ShibuSkeleton => Shibu.Skeleton!;
    public static Skeleton FumiriyaSkeleton => Fumiriya.Skeleton!;
    public static Skeleton ShinoSkeleton => Shino.Skeleton!;
    public static Skeleton Soma => SomaAdapter.Skeleton;

    /// <summary>The canonical skeleton of one fixture file name (e.g. <c>Seed-san.vrm</c>).</summary>
    public static Skeleton SkeletonFor(string fixtureFile) => fixtureFile switch
    {
        "humanis-default.vrm" => DefaultSkeleton,
        "humanis-wick.vrm" => WickSkeleton,
        "VRM1_Constraint_Twist_Sample.vrm" => ConstraintTwistSkeleton,
        "Seed-san.vrm" => SeedSanSkeleton,
        "Sendagaya_Shibu.vrm" => ShibuSkeleton,
        "Sakurada_Fumiriya.vrm" => FumiriyaSkeleton,
        "Sendagaya_Shino.vrm" => ShinoSkeleton,
        _ => throw new ArgumentOutOfRangeException(nameof(fixtureFile), fixtureFile, "unknown fixture"),
    };

    public static string[] PublicFixtureFiles => new[]
    {
        "VRM1_Constraint_Twist_Sample.vrm",
        "Seed-san.vrm",
        "Sendagaya_Shibu.vrm",
        "Sakurada_Fumiriya.vrm",
        "Sendagaya_Shino.vrm",
    };

    public static string[] AllFixtureFiles => new[]
    {
        "humanis-default.vrm",
        "humanis-wick.vrm",
        "VRM1_Constraint_Twist_Sample.vrm",
        "Seed-san.vrm",
        "Sendagaya_Shibu.vrm",
        "Sakurada_Fumiriya.vrm",
        "Sendagaya_Shino.vrm",
    };
}

internal static class TestPaths
{
    public static string Fixture(string fileName)
    {
        var model = fileName.EndsWith(".profile.json", StringComparison.Ordinal)
            ? fileName[..^".profile.json".Length]
            : Path.GetFileNameWithoutExtension(fileName);
        return Path.Combine(AppContext.BaseDirectory, "fixtures", model, fileName);
    }
}
