using System.Numerics;
using System.Text.Json;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Mapping;
using VrmSomaRetarget.Retarget;
using VrmSomaRetarget.Soma;
using VrmSomaRetarget.Vrm;
using VrmSomaRetarget.Vrma;

namespace VisualClipGenerator;

/// <summary>
/// Builds the synthetic SOMA-space check clip of <c>source-clip.json</c>, retargets every frame onto
/// each chosen VRM fixture with <see cref="RetargetCore"/> and writes, per character, a VRM Animation
/// file (<c>.vrma</c>, written by <see cref="VrmaExporter"/>) plus the expected per-frame humanoid
/// joint positions and local rotations (<c>.expected.json</c>) that the Unity visual check compares
/// its loaded bone transforms against.
/// </summary>
public static class Program
{
    private const string DefaultCharacters = "Seed-san,humanis-default,Sakurada_Fumiriya";

    public static int Main(string[] args)
    {
        var repoRoot = FindRepositoryRoot();
        if (Option(args, "--author-demo") is string demoClipPath)
        {
            DemoClip.Write(demoClipPath);
            return 0;
        }

        var clipPath = Option(args, "--clip") ?? Path.Combine(repoRoot, "tools", "visual-clip-generator", "source-clip.json");
        var fixturesDir = Option(args, "--fixtures") ?? Path.Combine(repoRoot, "fixtures");
        var outDir = Option(args, "--out") ?? Path.Combine(repoRoot, "tools", "unity-visual-check", "Assets", "VisualCheckData");
        var characters = (Option(args, "--characters") ?? DefaultCharacters)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (!File.Exists(clipPath))
        {
            Console.Error.WriteLine($"clip description not found: {clipPath}");
            return 2;
        }

        var clip = SourceClip.Load(clipPath);
        var soma = SomaAdapter.Skeleton;
        var somaRootRest = soma.RestPosition(soma.RootIndex);
        Directory.CreateDirectory(outDir);

        Console.WriteLine($"clip {clip.Name}: {clip.FrameCount} frames at {clip.Fps} Hz ({clip.DurationSeconds:0.###} s), {clip.Keyframes.Count} keyframes");
        Console.WriteLine($"output directory: {outDir}");
        var failures = 0;
        foreach (var character in characters)
        {
            var vrmPath = Path.Combine(fixturesDir, character, character + ".vrm");
            if (!File.Exists(vrmPath))
            {
                Console.Error.WriteLine($"{character}: missing fixture {vrmPath}");
                failures++;
                continue;
            }

            failures += ExportCharacter(character, vrmPath, clip, soma, somaRootRest, outDir, repoRoot);
        }

        return failures == 0 ? 0 : 1;
    }

    private static int ExportCharacter(
        string character,
        string vrmPath,
        SourceClip clip,
        Skeleton soma,
        Vector3 somaRootRest,
        string outDir,
        string repoRoot)
    {
        var model = VrmAdapter.ReadFile(vrmPath);
        if (!model.IsValid || model.Skeleton is null)
        {
            Console.Error.WriteLine($"{character}: the VRM adapter could not read the skeleton");
            foreach (var diagnostic in model.Diagnostics)
            {
                Console.Error.WriteLine($"  [{diagnostic.Severity}] {diagnostic.Code}: {diagnostic.Message}");
            }

            return 1;
        }

        var skeleton = model.Skeleton;
        var samples = new List<Pose>(clip.FrameCount);
        var positions = new List<Vector3[]>(clip.FrameCount);
        float rootScale = 0f;
        for (var frame = 0; frame < clip.FrameCount; frame++)
        {
            var pose = clip.Sample(frame, soma, somaRootRest);
            var transfer = RetargetCore.Transfer(pose, soma, skeleton);
            rootScale = transfer.RootScale;
            samples.Add(transfer.Pose);
            positions.Add(skeleton.JointPositions(transfer.Pose));
        }

        var vrmaPath = Path.Combine(outDir, character + ".vrma");
        var vrmaBytes = VrmaExporter.Export(skeleton, samples, clip.Fps);
        File.WriteAllBytes(vrmaPath, vrmaBytes);

        // Read the exported clip back and require that it reproduces the expected world positions.
        var readBack = VrmaReader.ReadFile(vrmaPath);
        double selfCheckMaxM = 0.0;
        if (!readBack.IsValid || readBack.Skeleton is null)
        {
            Console.Error.WriteLine($"{character}: the exported .vrma does not read back");
            foreach (var diagnostic in readBack.Diagnostics)
            {
                Console.Error.WriteLine($"  [{diagnostic.Severity}] {diagnostic.Code}: {diagnostic.Message}");
            }

            return 1;
        }

        for (var frame = 0; frame < clip.FrameCount; frame++)
        {
            var reread = readBack.Skeleton.JointPositions(readBack.Samples[frame]);
            for (var joint = 0; joint < skeleton.Count; joint++)
            {
                if (readBack.Skeleton.IndexOf(skeleton.SemanticOf(joint)) is var other && other >= 0)
                {
                    selfCheckMaxM = Math.Max(selfCheckMaxM, (double)Vector3.Distance(positions[frame][joint], reread[other]));
                }
            }
        }

        var expectedPath = Path.Combine(outDir, character + ".expected.json");
        ExpectedClip.Write(expectedPath, character, Path.GetRelativePath(repoRoot, vrmPath).Replace('\\', '/'), model, skeleton, clip, samples, positions, rootScale);
        Console.WriteLine(
            $"{character}: {skeleton.Count} joints, {model.Version}, height {model.Height:0.0000} m, hip height {skeleton.HipHeight:0.00000} m, root scale {rootScale:0.00000}, vrma {vrmaBytes.Length} bytes, read-back max {selfCheckMaxM:0.000000} m");
        return selfCheckMaxM <= 1e-4 ? 0 : 1;
    }

    internal static string? Option(string[] args, string name)
    {
        for (var i = 0; i + 1 < args.Length; i++)
        {
            if (args[i] == name)
            {
                return args[i + 1];
            }
        }

        return null;
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "VrmSomaRetarget.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("cannot find the repository root (a directory holding VrmSomaRetarget.sln) above " + AppContext.BaseDirectory);
    }
}
