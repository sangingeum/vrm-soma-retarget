using System.Globalization;
using System.Text;
using VrmSomaRetarget.Clips;
using VrmSomaRetarget.Soma;
using VrmSomaRetarget.Vrm;

namespace DemoClipChecks;

/// <summary>
/// The <c>demo-clip-checks</c> command-line tool: the six geometric demo clip checks of the review
/// (section 9.3). It reads only the clip JSON, the prop file next to it and the VRM fixtures: it
/// decodes the clip in its rest reference (SOMA), retargets it onto each character with the
/// library and evaluates the checks on every subject. Exit code 0 when every check passes, 1 when
/// any check fails, 2 on a usage or input error.
/// </summary>
public static class Program
{
    private const string DefaultCharacters = "Seed-san,humanis-default,Sakurada_Fumiriya";

    private const string Usage =
        "demo-clip-checks: the six geometric demo clip checks of the review (section 9.3)\n"
        + "\n"
        + "usage: demo-clip-checks [--clips <dir>] [--fixtures <dir>] [--characters a,b,c]\n"
        + "                        [--clip name[,name]] [--rest-reference somax|producer] [--help]\n"
        + "\n"
        + "  --clips <dir>        directory holding <clip>.json and <clip>.props.json\n"
        + "                       (default tools/visual-clip-generator/demo-clips)\n"
        + "  --fixtures <dir>     directory holding one <character>/<character>.vrm per character\n"
        + "                       (default fixtures)\n"
        + "  --characters <list>  characters to retarget each clip onto\n"
        + "                       (default Seed-san,humanis-default,Sakurada_Fumiriya)\n"
        + "  --clip <list>        only these clips (default: every <clip>.json that has a props file)\n"
        + "  --rest-reference     SOMA rest reference the clip JSON is decoded in: somax (default;\n"
        + "                       SOMA-X v0.2.0, the reference the MotionBricks demo clips were\n"
        + "                       authored in) or producer (the producer T-pose)\n"
        + "  --help               this text\n"
        + "\n"
        + "Each clip prints a table of the six checks for SOMA and for every character, a detail\n"
        + "line per failing check, and a summary. Exit code 1 when any check fails.\n";

    public static int Main(string[] args) => Run(args, Console.Out, Console.Error);

    /// <summary>Runs the tool in-process. Returns the exit code (0 all pass, 1 a check failed, 2 usage or input error).</summary>
    public static int Run(string[] args, TextWriter stdout, TextWriter stderr)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(stdout);
        ArgumentNullException.ThrowIfNull(stderr);

        string? clipsDir = null;
        string? fixturesDir = null;
        string? charactersOption = null;
        string? clipOption = null;
        var restReference = ClipSubjects.DemoClipRestReference;

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (arg is "--help" or "-h")
            {
                stdout.WriteLine(Usage);
                return 0;
            }

            if (arg is not ("--clips" or "--fixtures" or "--characters" or "--clip" or "--rest-reference"))
            {
                stderr.WriteLine($"demo-clip-checks: error: unknown argument '{arg}'");
                stderr.WriteLine();
                stderr.WriteLine(Usage);
                return 2;
            }

            if (i + 1 >= args.Length)
            {
                stderr.WriteLine($"demo-clip-checks: error: {arg} needs a value");
                return 2;
            }

            var value = args[++i];
            switch (arg)
            {
                case "--clips":
                    clipsDir = value;
                    break;
                case "--fixtures":
                    fixturesDir = value;
                    break;
                case "--characters":
                    charactersOption = value;
                    break;
                case "--clip":
                    clipOption = value;
                    break;
                default:
                    if (value is "somax")
                    {
                        restReference = SomaRestReference.SomaXv020;
                    }
                    else if (value is "producer")
                    {
                        restReference = SomaRestReference.ProducerTpose;
                    }
                    else
                    {
                        stderr.WriteLine($"demo-clip-checks: error: invalid value '{value}' for --rest-reference (expected somax or producer)");
                        return 2;
                    }

                    break;
            }
        }

        string repoRoot;
        try
        {
            repoRoot = FindRepositoryRoot();
        }
        catch (InvalidOperationException exception)
        {
            stderr.WriteLine("demo-clip-checks: error: " + exception.Message);
            return 2;
        }

        clipsDir ??= Path.Combine(repoRoot, "tools", "visual-clip-generator", "demo-clips");
        fixturesDir ??= Path.Combine(repoRoot, "fixtures");
        var characters = (charactersOption ?? DefaultCharacters)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (!Directory.Exists(clipsDir))
        {
            stderr.WriteLine("demo-clip-checks: error: clip directory not found: " + clipsDir);
            return 2;
        }

        var clips = Directory.EnumerateFiles(clipsDir, "*.json")
            .Where(path => !path.EndsWith(".props.json", StringComparison.OrdinalIgnoreCase))
            .Select(Path.GetFileNameWithoutExtension)
            .Where(name => name is not null)
            .Select(name => name!)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();
        if (clipOption is not null)
        {
            var wanted = new HashSet<string>(clipOption.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries), StringComparer.Ordinal);
            clips = clips.Where(wanted.Contains).ToList();
        }

        if (clips.Count == 0)
        {
            stderr.WriteLine("demo-clip-checks: error: no clip found in " + clipsDir);
            return 2;
        }

        stdout.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"demo-clip-checks (review 9.3): rest reference {RestReferenceName(restReference)}, {clips.Count} clip(s), SOMA and {characters.Length} character(s)"));
        stdout.WriteLine();

        var totalChecks = 0;
        var passed = 0;
        var failed = 0;
        var notApplicable = 0;
        foreach (var clip in clips)
        {
            var clipPath = Path.Combine(clipsDir, clip + ".json");
            var propsPath = Path.Combine(clipsDir, clip + ".props.json");
            if (!File.Exists(propsPath))
            {
                stderr.WriteLine($"demo-clip-checks: error: {clip} has no props file next to it ({propsPath})");
                return 2;
            }

            SourceClip source;
            PropSpec props;
            try
            {
                source = SourceClip.Load(clipPath);
                props = PropSpec.Load(propsPath);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidDataException or InvalidOperationException or KeyNotFoundException or FormatException)
            {
                stderr.WriteLine($"demo-clip-checks: error: cannot read {clip}: {exception.Message}");
                return 2;
            }

            if (!string.Equals(props.Clip, clip, StringComparison.Ordinal))
            {
                stderr.WriteLine($"demo-clip-checks: error: {clip}.props.json names clip '{props.Clip}'");
                return 2;
            }

            var subjects = new List<ClipSubject>();
            try
            {
                subjects.Add(ClipSubjects.ForSoma(source, props, restReference));
                foreach (var character in characters)
                {
                    var vrmPath = Path.Combine(fixturesDir, character, character + ".vrm");
                    if (!File.Exists(vrmPath))
                    {
                        stderr.WriteLine($"demo-clip-checks: error: {character}: missing fixture {vrmPath}");
                        return 2;
                    }

                    var model = VrmAdapter.ReadFile(vrmPath);
                    if (!model.IsValid || model.Skeleton is null)
                    {
                        stderr.WriteLine($"demo-clip-checks: error: {character}: the VRM adapter could not read {vrmPath}");
                        return 2;
                    }

                    subjects.Add(ClipSubjects.ForCharacter(character, model.Skeleton, source, props, restReference));
                }
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException or InvalidOperationException)
            {
                stderr.WriteLine($"demo-clip-checks: error: {clip}: {exception.Message}");
                return 2;
            }

            var results = subjects.Select(subject => ReviewChecks.Evaluate(clip, subject, source.Captures)).ToList();
            stdout.WriteLine(string.Create(
                CultureInfo.InvariantCulture,
                $"clip {clip}: {source.FrameCount} frames at {source.Fps:0.##} Hz, {props.Boxes.Count} prop box(es), {subjects.Count} subject(s)"));
            PrintTable(stdout, results);
            foreach (var result in results)
            {
                foreach (var (name, status, detail) in result.Checks())
                {
                    totalChecks++;
                    switch (status)
                    {
                        case CheckStatus.Pass:
                            passed++;
                            break;
                        case CheckStatus.Fail:
                            failed++;
                            stdout.WriteLine($"  FAIL {clip} {result.Subject}: {name}: {detail}");
                            break;
                        default:
                            notApplicable++;
                            break;
                    }
                }
            }

            stdout.WriteLine();
        }

        stdout.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"summary: {totalChecks} checks: {passed} pass, {failed} fail, {notApplicable} not applicable"));
        return failed == 0 ? 0 : 1;
    }

    private static void PrintTable(TextWriter stdout, IReadOnlyList<ClipCheckResult> results)
    {
        var headers = new[] { "subject", "centreline", "air time", "step boundary", "foot dip", "hips early", "hand on vault" };
        var rows = new List<string[]>();
        foreach (var result in results)
        {
            rows.Add(new[]
            {
                result.Subject,
                result.Centreline.Cell(),
                result.AirTime.Cell(),
                result.StepBoundary.Cell(),
                result.FootDip.Cell(),
                result.HipsEarly.Cell(),
                result.HandOnBox.Cell(),
            });
        }

        var widths = new int[headers.Length];
        for (var column = 0; column < headers.Length; column++)
        {
            widths[column] = Math.Max(headers[column].Length, rows.Max(row => row[column].Length));
        }

        var line = new StringBuilder();
        line.Append("  ");
        for (var column = 0; column < headers.Length; column++)
        {
            line.Append(headers[column].PadRight(widths[column] + 2));
        }

        stdout.WriteLine(line.ToString().TrimEnd());
        foreach (var row in rows)
        {
            line.Clear();
            line.Append("  ");
            for (var column = 0; column < row.Length; column++)
            {
                line.Append(row[column].PadRight(widths[column] + 2));
            }

            stdout.WriteLine(line.ToString().TrimEnd());
        }
    }

    private static string RestReferenceName(SomaRestReference restReference)
        => restReference == SomaRestReference.SomaXv020 ? "SOMA-X v0.2.0" : "producer T-pose";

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
