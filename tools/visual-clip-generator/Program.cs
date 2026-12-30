using System.Numerics;
using System.Text.Json;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Clips;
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
        if (Array.IndexOf(args, "-h") >= 0 || Array.IndexOf(args, "--help") >= 0)
        {
            Console.WriteLine("usage: visual-clip-generator [--clip <clip.json>] [--fixtures <dir>] [--out <dir>] [--characters a,b,c]");
            Console.WriteLine("                             [--contact-ik | --contact-ik-inplace] [--floor-clamp] [--soma77]");
            Console.WriteLine("   or: visual-clip-generator --author-demo <path> | --author-demo-inplace <path> | --author-scenarios <dir>");
            return 0;
        }

        var repoRoot = FindRepositoryRoot();
        if (Option(args, "--author-demo") is string demoClipPath)
        {
            DemoClip.Write(demoClipPath);
            return 0;
        }

        if (Option(args, "--author-demo-inplace") is string inPlaceClipPath)
        {
            DemoClip.WriteInPlace(inPlaceClipPath);
            return 0;
        }

        if (Option(args, "--author-scenarios") is string scenarioDirectory)
        {
            ScenarioClips.WriteAll(scenarioDirectory, repoRoot);
            return 0;
        }

        var contactIk = ContactIkOptionsFrom(args);
        var expandSoma77 = ExpandSoma77Requested(args);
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
        var somaClip = clip.ToSomaClip();
        Directory.CreateDirectory(outDir);

        Console.WriteLine($"clip {clip.Name}: {clip.FrameCount} frames at {clip.Fps} Hz ({clip.DurationSeconds:0.###} s), {clip.Keyframes.Count} keyframes");
        Console.WriteLine($"output directory: {outDir}");
        if (expandSoma77)
        {
            Console.WriteLine("SOMA-77 expansion: on (relaxed hands template)");
        }

        if (contactIk is not null)
        {
            if (contactIk.Enable)
            {
                Console.WriteLine(contactIk.InPlace
                    ? "foot-contact IK: on, in place (ground frame, derived ground velocity)"
                    : "foot-contact IK: on (default ContactIkOptions)");
            }

            if (contactIk.FloorClamp)
            {
                Console.WriteLine("floor clamp: on");
            }
        }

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

            failures += ExportCharacter(character, vrmPath, clip, somaClip, outDir, repoRoot, contactIk, expandSoma77);
        }

        return failures == 0 ? 0 : 1;
    }

    private static int ExportCharacter(
        string character,
        string vrmPath,
        SourceClip clip,
        SomaClip somaClip,
        string outDir,
        string repoRoot,
        ContactIkOptions? contactIk,
        bool expandSoma77)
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
        var transfer = expandSoma77
            ? TransferClip.TransferExpanded(somaClip, skeleton, contactIk)
            : TransferClip.Transfer(somaClip, skeleton, contactIk);
        var samples = transfer.Poses;
        var positions = new List<Vector3[]>(samples.Count);
        for (var frame = 0; frame < samples.Count; frame++)
        {
            positions.Add(skeleton.JointPositions(samples[frame]));
        }

        var vrmaPath = Path.Combine(outDir, character + ".vrma");
        var vrmaBytes = VrmaExporter.Export(skeleton, transfer);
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

        for (var frame = 0; frame < samples.Count; frame++)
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
        ExpectedClip.Write(expectedPath, character, Path.GetRelativePath(repoRoot, vrmPath).Replace('\\', '/'), model, skeleton, somaClip, samples, positions, transfer.RootScale);
        Console.WriteLine(
            $"{character}: {skeleton.Count} joints, {model.Version}, height {model.Height:0.0000} m, hip height {skeleton.HipHeight:0.00000} m, root scale {transfer.RootScale:0.00000}, vrma {vrmaBytes.Length} bytes, read-back max {selfCheckMaxM:0.000000} m");
        return selfCheckMaxM <= 1e-4 ? 0 : 1;
    }

    /// <summary>
    /// The foot-contact options the generator passes to <see cref="TransferClip.Transfer"/>: null when
    /// no switch is present (the IK-off path); <c>--contact-ik</c> gives the default options;
    /// <c>--contact-ik-inplace</c> gives the default options with <c>InPlace = true</c> (the
    /// ground-frame solve for an in-place clip; the ground velocity is derived from the clip);
    /// <c>--floor-clamp</c> turns on the floor-clamp pass, alone (<c>Enable = false</c>) or together
    /// with either contact switch.
    /// </summary>
    public static ContactIkOptions? ContactIkOptionsFrom(string[] args)
    {
        var floorClamp = FloorClampRequested(args);
        if (InPlaceContactIkRequested(args))
        {
            return new ContactIkOptions { InPlace = true, FloorClamp = floorClamp };
        }

        if (Array.IndexOf(args, "--contact-ik") >= 0)
        {
            return new ContactIkOptions { FloorClamp = floorClamp };
        }

        return floorClamp ? new ContactIkOptions { Enable = false, FloorClamp = true } : null;
    }

    /// <summary>
    /// Whether the opt-in <c>--soma77</c> switch was passed: expands the 30-joint clip onto the
    /// 77-joint SOMA skeleton (relaxed-hands template) and drives the 30 VRM finger bones directly.
    /// </summary>
    public static bool ExpandSoma77Requested(string[] args)
    {
        return Array.IndexOf(args, "--soma77") >= 0;
    }

    /// <summary>
    /// Whether a foot-contact switch (<c>--contact-ik</c>, <c>--contact-ik-inplace</c> or
    /// <c>--floor-clamp</c>) was passed: the default (absent) leaves the retargeted poses on the
    /// IK-off transfer path.
    /// </summary>
    public static bool ContactIkRequested(string[] args)
    {
        return Array.IndexOf(args, "--contact-ik") >= 0
            || Array.IndexOf(args, "--contact-ik-inplace") >= 0
            || FloorClampRequested(args);
    }

    /// <summary>
    /// Whether the opt-in <c>--floor-clamp</c> switch was passed: the floor-clamp pass, usable
    /// alone or with <c>--contact-ik</c> / <c>--contact-ik-inplace</c>.
    /// </summary>
    public static bool FloorClampRequested(string[] args)
    {
        return Array.IndexOf(args, "--floor-clamp") >= 0;
    }

    /// <summary>
    /// Whether the opt-in <c>--contact-ik-inplace</c> switch was passed (it implies
    /// <c>--contact-ik</c>): the ground-frame contact solve for an in-place clip.
    /// </summary>
    public static bool InPlaceContactIkRequested(string[] args)
    {
        return Array.IndexOf(args, "--contact-ik-inplace") >= 0;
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
