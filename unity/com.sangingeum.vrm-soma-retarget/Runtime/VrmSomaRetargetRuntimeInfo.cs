using System.Reflection;
using VrmSomaRetarget.Retarget;
using VrmSomaRetarget.Soma;

namespace VrmSomaRetarget.Unity
{
    /// <summary>
    /// Exposes version and skeleton metadata from the engine-independent <c>VrmSomaRetarget</c>
    /// library loaded into Unity's Runtime domain.
    /// </summary>
    public static class VrmSomaRetargetRuntimeInfo
    {
        public const string PackageName = "com.sangingeum.vrm-soma-retarget";
        public const string PackageVersion = "0.1.0";

        public static string LibraryInformationalVersion
        {
            get
            {
                var attr = typeof(RetargetCore).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>();
                return attr != null ? attr.InformationalVersion : "unknown";
            }
        }

        public static string LibraryAssemblyVersion
        {
            get
            {
                var version = typeof(RetargetCore).Assembly.GetName().Version;
                return version != null ? version.ToString() : "unknown";
            }
        }

        public static int Soma30JointCount => SomaPose.JointCount;
        public static int Soma77JointCount => Soma77Pose.JointCount;
        public static float SomaRestHipHeightMetres => SomaAdapter.Skeleton.HipHeight;
    }
}
