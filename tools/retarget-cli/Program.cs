using System.Numerics;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Retarget;
using VrmSomaRetarget.Soma;
using VrmSomaRetarget.Validation;
using VrmSomaRetarget.Vrm;
using VrmSomaRetarget.Vrma;

namespace RetargetCli;

/// <summary>
/// The <c>retarget</c> command-line tool: reads a MotionBricks tensor, a Kimodo NPZ export or a
/// keyframe JSON clip, retargets every frame onto a VRM avatar, writes a VRM Animation 1.0 file
/// and a JSON report. Exit code 0 on success, 1 on any error.
/// </summary>
public static class Program
{
    private const double ReadBackBarMetres = 1e-4;

    public static int Main(string[] args) => Run(args, Console.Out, Console.Error);

    /// <summary>Runs the tool in-process. Returns the process exit code (0 success, 1 error).</summary>
    public static int Run(string[] args, TextWriter stdout, TextWriter stderr)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(stdout);
        ArgumentNullException.ThrowIfNull(stderr);

        var parse = RetargetArgumentParser.Parse(args);
        if (parse.ShowHelp)
        {
            stdout.WriteLine(RetargetOptions.Usage);
            return 0;
        }

        if (parse.Options is null)
        {
            foreach (var error in parse.Errors)
            {
                stderr.WriteLine("retarget: error: " + error);
            }

            stderr.WriteLine();
            stderr.WriteLine(RetargetOptions.Usage);
            return 1;
        }

        var options = parse.Options;
        if (!File.Exists(options.MotionPath))
        {
            stderr.WriteLine("retarget: error: motion file not found: " + options.MotionPath);
            return 1;
        }

        if (!File.Exists(options.AvatarPath))
        {
            stderr.WriteLine("retarget: error: avatar file not found: " + options.AvatarPath);
            return 1;
        }

        var motion = MotionSourceLoader.Load(options.MotionPath, options.RestReference);
        var avatar = VrmAdapter.ReadFile(options.AvatarPath);
        var extra = new List<Diagnostic>();
        var clipLoaded = motion.IsLoaded;
        var avatarOk = avatar.IsValid && avatar.Skeleton is not null;
        if (!clipLoaded || !avatarOk)
        {
            PrintDiagnostics(stderr, "source", motion.Diagnostics);
            PrintDiagnostics(stderr, "avatar", avatar.Diagnostics);
            var failedReport = new RetargetReportData
            {
                Options = options,
                Motion = motion,
                ExitCode = 1,
                Status = "error",
                Clip = clipLoaded ? ApplyOverrides(motion.Clip!, options.Convention, options.RestReference) : null,
                Avatar = avatar,
                ExtraDiagnostics = extra,
            };
            RetargetReportWriter.WriteFile(options.ReportPath, failedReport);
            stderr.WriteLine($"retarget: failed; report written to {options.ReportPath}");
            return 1;
        }

        var target = avatar.Skeleton!;
        var clip = ApplyOverrides(motion.Clip!, options.Convention, options.RestReference);
        Soma77Clip? clip77 = null;
        if (options.ExpandSoma77)
        {
            var canUseNative77 = motion.Clip77 is not null
                && options.Convention is null
                && options.RestReference is null;
            clip77 = canUseNative77 ? motion.Clip77! : Soma77Adapter.ExpandClip(clip);
        }

        var transfer = clip77 is not null
            ? TransferClip.Transfer(clip77, target)
            : TransferClip.Transfer(clip, target);
        var vrmaBytes = VrmaExporter.Export(target, transfer);

        var readBack = VrmaReader.Read(vrmaBytes, Path.GetFileName(options.OutPath));
        var readBackValid = readBack.IsValid && readBack.Skeleton is not null && readBack.Samples.Count == transfer.FrameCount;
        var maxPositionError = 0.0;
        if (readBackValid)
        {
            var readBackSkeleton = readBack.Skeleton!;
            for (var frame = 0; frame < transfer.FrameCount; frame++)
            {
                var expected = target.JointPositions(transfer.Poses[frame]);
                var actual = readBackSkeleton.JointPositions(readBack.Samples[frame]);
                for (var joint = 0; joint < target.Count; joint++)
                {
                    var other = readBackSkeleton.IndexOf(target.SemanticOf(joint));
                    if (other >= 0)
                    {
                        maxPositionError = Math.Max(maxPositionError, (double)Vector3.Distance(expected[joint], actual[other]));
                    }
                }
            }
        }

        if (!readBackValid || readBack.Diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error) || maxPositionError > ReadBackBarMetres)
        {
            extra.Add(new Diagnostic(
                CliDiagnosticCodes.OutputReadBack,
                DiagnosticSeverity.Error,
                $"the exported .vrma does not read back within {ReadBackBarMetres:0.#####} m (valid {readBackValid}, samples {readBack.Samples.Count} of {transfer.FrameCount}, max position error {maxPositionError:0.#######} m)"));
        }

        var hasErrors = transfer.Diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error) || extra.Any(d => d.Severity == DiagnosticSeverity.Error);
        OutputCheck? output = null;
        SourceRelativeReport? metrics = null;
        if (!hasErrors)
        {
            var outDirectory = Path.GetDirectoryName(options.OutPath);
            if (!string.IsNullOrEmpty(outDirectory))
            {
                Directory.CreateDirectory(outDirectory);
            }

            File.WriteAllBytes(options.OutPath, vrmaBytes);
            output = new OutputCheck
            {
                Path = options.OutPath,
                Bytes = vrmaBytes.Length,
                Frames = transfer.FrameCount,
                ReadBackValid = readBackValid,
                ReadBackSamples = readBack.Samples.Count,
                MaxPositionErrorMetres = maxPositionError,
                ReadBackDiagnostics = readBack.Diagnostics,
            };

            Skeleton sourceSkeleton;
            var sourcePoses = new List<Pose>(clip.FrameCount);
            if (clip77 is not null)
            {
                sourceSkeleton = Soma77Adapter.Skeleton;
                for (var frame = 0; frame < clip77.FrameCount; frame++)
                {
                    sourcePoses.Add(Soma77Adapter.Decode(clip77.Frames[frame]));
                }
            }
            else
            {
                sourceSkeleton = SomaAdapter.GetSkeleton(clip.RestReference);
                for (var frame = 0; frame < clip.FrameCount; frame++)
                {
                    sourcePoses.Add(SomaAdapter.Decode(clip.Frames[frame], clip.RotationConvention, clip.RestReference));
                }
            }

            metrics = SourceRelativeMetrics.Evaluate(sourceSkeleton, target, sourcePoses, transfer.Poses, clip.ContactLabelsPerFrame, clip.Fps);
        }

        var exitCode = hasErrors ? 1 : 0;
        var report = new RetargetReportData
        {
            Options = options,
            Motion = motion,
            ExitCode = exitCode,
            Status = hasErrors ? "error" : "ok",
            Clip = clip,
            Avatar = avatar,
            Transfer = transfer,
            Metrics = metrics,
            Output = output,
            ExtraDiagnostics = extra,
        };
        RetargetReportWriter.WriteFile(options.ReportPath, report);

        if (exitCode != 0)
        {
            PrintClipDiagnostics(stderr, "transfer", transfer.Diagnostics);
            foreach (var diagnostic in extra)
            {
                stderr.WriteLine($"retarget: output [{SeverityName(diagnostic.Severity)}] {diagnostic.Code}: {diagnostic.Message}");
            }

            stderr.WriteLine($"retarget: failed; report written to {options.ReportPath}");
            return 1;
        }

        var warnings = motion.Diagnostics.Count(d => d.Severity == DiagnosticSeverity.Warning)
            + avatar.Diagnostics.Count(d => d.Severity == DiagnosticSeverity.Warning)
            + transfer.Diagnostics.Count(d => d.Severity == DiagnosticSeverity.Warning);
        stdout.WriteLine(
            $"retarget: '{clip.Name}' {clip.FrameCount} frames at {clip.Fps} Hz ({motion.Format}, {OptionsName(clip.RotationConvention)}, {RestReferenceName(clip.RestReference)} rest reference) onto {target.Definition.Name} ({target.Count} joints, height {avatar.Height:0.###} m)");
        stdout.WriteLine(
            $"wrote {options.OutPath} ({vrmaBytes.Length} bytes, read-back max {maxPositionError:0.#######} m), report {options.ReportPath}; {warnings} warning(s), 0 error(s)");
        return 0;
    }

    /// <summary>Re-tags the clip with a requested convention or rest reference; the frame data is unchanged.</summary>
    private static SomaClip ApplyOverrides(SomaClip clip, SomaRotationConvention? convention, SomaRestReference? restReference)
    {
        var effectiveConvention = convention ?? clip.RotationConvention;
        var effectiveRestReference = restReference ?? clip.RestReference;
        if (effectiveConvention == clip.RotationConvention && effectiveRestReference == clip.RestReference)
        {
            return clip;
        }

        return new SomaClip(
            clip.Name,
            clip.Fps,
            clip.Frames,
            clip.ContactLabelsPerFrame,
            clip.Phases,
            clip.Captures,
            effectiveConvention,
            effectiveRestReference);
    }

    private static void PrintDiagnostics(TextWriter stderr, string label, IReadOnlyList<Diagnostic> diagnostics)
    {
        foreach (var diagnostic in diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error))
        {
            stderr.WriteLine($"retarget: {label} [{SeverityName(diagnostic.Severity)}] {diagnostic.Code}: {diagnostic.Message}");
        }
    }

    private static void PrintClipDiagnostics(TextWriter stderr, string label, IReadOnlyList<ClipDiagnostic> diagnostics)
    {
        foreach (var diagnostic in diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error))
        {
            stderr.WriteLine($"retarget: {label} [{SeverityName(diagnostic.Severity)}] {diagnostic}");
        }
    }

    private static string SeverityName(DiagnosticSeverity severity) => severity switch
    {
        DiagnosticSeverity.Info => "info",
        DiagnosticSeverity.Warning => "warning",
        _ => "error",
    };

    private static string OptionsName(SomaRotationConvention convention) => convention == SomaRotationConvention.TposeRelative ? "tpose" : "absolute";

    private static string RestReferenceName(SomaRestReference restReference) => restReference == SomaRestReference.SomaXv020 ? "somax" : "producer";
}
