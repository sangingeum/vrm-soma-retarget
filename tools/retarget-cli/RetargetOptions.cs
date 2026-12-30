using VrmSomaRetarget.Soma;

namespace RetargetCli;

/// <summary>The parsed command-line options of the <c>retarget</c> tool.</summary>
internal sealed class RetargetOptions
{
    public const string Usage = """
        Usage:
          retarget <motion> --avatar <avatar.vrm> --out <clip.vrma> --report <report.json>
                   [--rest-reference producer|somax] [--convention absolute|tpose] [--soma77]

        Motion formats (detected from the file extension and, for an NPZ archive, its arrays):
          .json  a keyframe JSON clip (the tools/visual-clip-generator format)
          .npz   a MotionBricks pred_global_motions tensor (pred_global_motions, pred_num_tokens)
                 or a Kimodo SOMA export (global_rot_mats, posed_joints, foot_contacts)

        Options:
          --avatar <path>         a VRM 1.0 or VRM 0.x avatar
          --out <path>            the VRM Animation 1.0 (.vrma) file to write
          --report <path>         the JSON report to write
          --rest-reference <ref>  the SOMA rest reference of the source data: producer (default,
                                  the producer standard T-pose) or somax (SOMA-X v0.2.0)
          --convention <conv>     how the source rotations are interpreted: absolute (the
                                  default for a MotionBricks tensor and a keyframe clip) or
                                  tpose (T-pose-relative deltas, the default for a Kimodo NPZ)
          --soma77                transfer through the 77-joint SOMA skeleton (expands SOMA-30
                                  sources with Kimodo's relaxed-hands template; uses the native
                                  77-joint pose for 77-joint Kimodo NPZ files) to drive VRM
                                  finger chains directly
          -h, --help              show this help

        Exit codes: 0 success; 1 on an argument error, a missing or unreadable file, or any error
        diagnostic.
        """;

    public required string MotionPath { get; init; }

    public required string AvatarPath { get; init; }

    public required string OutPath { get; init; }

    public required string ReportPath { get; init; }

    /// <summary>The requested SOMA rest reference, or null to use the source format's default.</summary>
    public SomaRestReference? RestReference { get; init; }

    /// <summary>The requested rotation convention, or null to use the source format's default.</summary>
    public SomaRotationConvention? Convention { get; init; }

    /// <summary>Whether to transfer through the 77-joint SOMA skeleton.</summary>
    public bool ExpandSoma77 { get; init; }
}

/// <summary>The result of parsing the command line: the options, a help request or the errors.</summary>
internal sealed class ParseOutcome
{
    public RetargetOptions? Options { get; init; }

    public bool ShowHelp { get; init; }

    public IReadOnlyList<string> Errors { get; init; } = Array.Empty<string>();
}

internal static class RetargetArgumentParser
{
    public static ParseOutcome Parse(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);

        string? motion = null;
        string? avatar = null;
        string? output = null;
        string? report = null;
        SomaRestReference? restReference = null;
        SomaRotationConvention? convention = null;
        var expandSoma77 = false;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var errors = new List<string>();

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (arg is "-h" or "--help")
            {
                return new ParseOutcome { ShowHelp = true };
            }

            if (arg == "--soma77")
            {
                if (!seen.Add(arg))
                {
                    errors.Add($"option '{arg}' is given more than once");
                }

                expandSoma77 = true;
                continue;
            }

            if (arg.StartsWith("--", StringComparison.Ordinal))
            {
                if (arg is not ("--avatar" or "--out" or "--report" or "--rest-reference" or "--convention"))
                {
                    errors.Add($"unknown option '{arg}'");
                    continue;
                }

                if (!seen.Add(arg))
                {
                    errors.Add($"option '{arg}' is given more than once");
                }

                if (i + 1 >= args.Length || args[i + 1].StartsWith("--", StringComparison.Ordinal))
                {
                    errors.Add($"option '{arg}' requires a value");
                    continue;
                }

                var value = args[++i];
                switch (arg)
                {
                    case "--avatar":
                        avatar = value;
                        break;
                    case "--out":
                        output = value;
                        break;
                    case "--report":
                        report = value;
                        break;
                    case "--rest-reference":
                        if (TryParseRestReference(value, out var parsedRest))
                        {
                            restReference = parsedRest;
                        }
                        else
                        {
                            errors.Add($"invalid value '{value}' for --rest-reference (expected producer or somax)");
                        }

                        break;
                    case "--convention":
                        if (TryParseConvention(value, out var parsedConvention))
                        {
                            convention = parsedConvention;
                        }
                        else
                        {
                            errors.Add($"invalid value '{value}' for --convention (expected absolute or tpose)");
                        }

                        break;
                }

                continue;
            }

            if (motion is null)
            {
                motion = arg;
            }
            else
            {
                errors.Add($"unexpected argument '{arg}' (give one <motion> path)");
            }
        }

        if (motion is null)
        {
            errors.Add("missing <motion> path");
        }

        if (avatar is null)
        {
            errors.Add("missing required option --avatar");
        }
        if (output is null)
        {
            errors.Add("missing required option --out");
        }

        if (report is null)
        {
            errors.Add("missing required option --report");
        }
        if (errors.Count > 0 || motion is null || avatar is null || output is null || report is null)
        {
            return new ParseOutcome { Errors = errors };
        }

        return new ParseOutcome
        {
            Options = new RetargetOptions
            {
                MotionPath = motion,
                AvatarPath = avatar,
                OutPath = output,
                ReportPath = report,
                RestReference = restReference,
                Convention = convention,
                ExpandSoma77 = expandSoma77,
            },
        };
    }

    private static bool TryParseRestReference(string value, out SomaRestReference restReference)
    {
        if (string.Equals(value, "producer", StringComparison.OrdinalIgnoreCase))
        {
            restReference = SomaRestReference.ProducerTpose;
            return true;
        }
        if (string.Equals(value, "somax", StringComparison.OrdinalIgnoreCase))
        {
            restReference = SomaRestReference.SomaXv020;
            return true;
        }

        restReference = default;
        return false;
    }

    private static bool TryParseConvention(string value, out SomaRotationConvention convention)
    {
        if (string.Equals(value, "absolute", StringComparison.OrdinalIgnoreCase))
        {
            convention = SomaRotationConvention.Absolute;
            return true;
        }

        if (string.Equals(value, "tpose", StringComparison.OrdinalIgnoreCase))
        {
            convention = SomaRotationConvention.TposeRelative;
            return true;
        }

        convention = default;
        return false;
    }
}
