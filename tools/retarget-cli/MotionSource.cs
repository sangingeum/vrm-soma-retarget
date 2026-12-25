using System.Text.Json;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Producers;
using VrmSomaRetarget.Soma;
using VrmSomaRetarget.Clips;

namespace RetargetCli;

/// <summary>Diagnostic codes the command-line tool itself raises for its inputs and output.</summary>
internal static class CliDiagnosticCodes
{
    public const string UnsupportedFormat = "CLI_UNSUPPORTED_FORMAT";
    public const string SourceShape = "CLI_SOURCE_SHAPE";
    public const string SourceRead = "CLI_SOURCE_READ";
    public const string OutputReadBack = "CLI_OUTPUT_READBACK";
}

/// <summary>Format-specific facts reported under <c>source.details</c>.</summary>
internal sealed class MotionSourceDetails
{
    public int? RawFrames { get; init; }
    public int? TrimmedStart { get; init; }
    public int? TrimmedEnd { get; init; }
    public int? PredNumTokens { get; init; }
    public int? SourceJointCount { get; init; }
    public int? MappedJointCount { get; init; }
    public int? KeyframeCount { get; init; }
    public int? PhaseCount { get; init; }
    public int? CaptureCount { get; init; }
}

/// <summary>A loaded source motion: the <see cref="SomaClip"/> (null on failure), its format and diagnostics.</summary>
internal sealed class LoadedMotion
{
    public const string KeyframeJson = "keyframe-json";
    public const string KimodoNpz = "kimodo-npz";
    public const string MotionBricksTensor = "motionbricks-tensor";
    public const string Unknown = "unknown";

    public required SomaClip? Clip { get; init; }

    public required string Format { get; init; }

    public required string Name { get; init; }

    public required IReadOnlyList<Diagnostic> Diagnostics { get; init; }

    public required MotionSourceDetails Details { get; init; }

    public bool HasErrors => Diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error);

    public bool IsLoaded => Clip is not null && !HasErrors;
}

/// <summary>
/// Loads a source motion file into a <see cref="SomaClip"/>: a MotionBricks
/// <c>pred_global_motions</c> tensor or a Kimodo SOMA export in an NPZ archive, or a keyframe JSON
/// clip. The format is detected from the extension (and, inside an NPZ archive, from the arrays it
/// carries). Content errors are diagnostics, never exceptions.
/// </summary>
internal static class MotionSourceLoader
{
    private const string MotionBricksArray = "pred_global_motions";
    private const string MotionBricksTokensArray = "pred_num_tokens";

    public static LoadedMotion Load(string path, SomaRestReference? restReference)
    {
        ArgumentNullException.ThrowIfNull(path);
        var extension = Path.GetExtension(path).ToLowerInvariant();
        return extension switch
        {
            ".json" => LoadKeyframeJson(path),
            ".npz" => LoadNpz(path, restReference),
            _ => Fail(
                LoadedMotion.Unknown,
                Path.GetFileNameWithoutExtension(path),
                CliDiagnosticCodes.UnsupportedFormat,
                $"unsupported motion format '{extension}' for {path}: expected .npz (a MotionBricks pred_global_motions tensor or a Kimodo NPZ export) or .json (a keyframe clip)"),
        };
    }

    private static LoadedMotion LoadKeyframeJson(string path)
    {
        try
        {
            var source = SourceClip.Load(path);
            var clip = source.ToSomaClip();
            return new LoadedMotion
            {
                Clip = clip,
                Format = LoadedMotion.KeyframeJson,
                Name = source.Name,
                Diagnostics = Array.Empty<Diagnostic>(),
                Details = new MotionSourceDetails
                {
                    KeyframeCount = source.Keyframes.Count,
                    PhaseCount = source.Phases.Count,
                    CaptureCount = source.Captures.Count,
                },
            };
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return Fail(
                LoadedMotion.KeyframeJson,
                Path.GetFileNameWithoutExtension(path),
                CliDiagnosticCodes.SourceRead,
                $"cannot read the keyframe clip {path}: {exception.Message}");
        }
    }

    private static LoadedMotion LoadNpz(string path, SomaRestReference? restReference)
    {
        var archive = NpzArchive.ReadFile(path);
        if (!archive.IsValid)
        {
            return new LoadedMotion
            {
                Clip = null,
                Format = LoadedMotion.Unknown,
                Name = Path.GetFileNameWithoutExtension(path),
                Diagnostics = archive.Diagnostics,
                Details = new MotionSourceDetails(),
            };
        }

        if (archive.TryGet(MotionBricksArray, out _))
        {
            return LoadMotionBricks(path, archive, restReference);
        }

        if (archive.TryGet(KimodoNpzReader.GlobalRotationsArray, out _))
        {
            return LoadKimodo(path, archive);
        }

        return Fail(
            LoadedMotion.Unknown,
            Path.GetFileNameWithoutExtension(path),
            CliDiagnosticCodes.UnsupportedFormat,
            $"the NPZ archive {path} has neither {MotionBricksArray} (a MotionBricks tensor) nor {KimodoNpzReader.GlobalRotationsArray} (a Kimodo export); arrays: {string.Join(", ", archive.Names)}");
    }

    private static LoadedMotion LoadMotionBricks(string path, NpzArchive archive, SomaRestReference? restReference)
    {
        var name = Path.GetFileNameWithoutExtension(path);
        if (!archive.TryGet(MotionBricksArray, out var frames))
        {
            return Fail(LoadedMotion.MotionBricksTensor, name, CliDiagnosticCodes.SourceShape, $"{path}: missing {MotionBricksArray}");
        }

        if (!frames.IsFloat32)
        {
            return Fail(LoadedMotion.MotionBricksTensor, name, CliDiagnosticCodes.SourceShape, $"{path}: {MotionBricksArray} has dtype {frames.Dtype}; expected float32");
        }

        if (frames.Shape.Length != 2 || frames.Shape[1] != SomaMotionBricksDecoder.FrameLength)
        {
            return Fail(
                LoadedMotion.MotionBricksTensor,
                name,
                CliDiagnosticCodes.SourceShape,
                $"{path}: {MotionBricksArray} has shape ({string.Join(", ", frames.Shape)}); expected [rows, {SomaMotionBricksDecoder.FrameLength}]");
        }

        if (!archive.TryGet(MotionBricksTokensArray, out var tokensArray))
        {
            return Fail(
                LoadedMotion.MotionBricksTensor,
                name,
                CliDiagnosticCodes.SourceShape,
                $"{path}: {MotionBricksArray} is present but {MotionBricksTokensArray} is missing");
        }

        if (!tokensArray.IsInt32 || tokensArray.Length != 1)
        {
            return Fail(
                LoadedMotion.MotionBricksTensor,
                name,
                CliDiagnosticCodes.SourceShape,
                $"{path}: {MotionBricksTokensArray} must be one int32 value (dtype {tokensArray.Dtype}, shape ({string.Join(", ", tokensArray.Shape)}))");
        }

        SomaMotionBricksTensor tensor;
        try
        {
            tensor = new SomaMotionBricksTensor(frames.AsFloat32(), frames.Shape[0], tokensArray.AsInt32()[0]);
        }
        catch (ArgumentException exception)
        {
            return Fail(LoadedMotion.MotionBricksTensor, name, CliDiagnosticCodes.SourceShape, $"{path}: invalid MotionBricks tensor: {exception.Message}");
        }

        var options = new SomaMotionBricksDecodeOptions
        {
            RestReference = restReference ?? SomaAdapter.DefaultRestReference,
            Name = name,
        };
        var result = SomaMotionBricksDecoder.Decode(tensor, options);
        var diagnostics = new List<Diagnostic>(archive.Diagnostics);
        diagnostics.AddRange(result.Diagnostics);
        var details = new MotionSourceDetails
        {
            RawFrames = result.RawFrameCount,
            TrimmedStart = result.TrimmedStart,
            TrimmedEnd = result.TrimmedEnd,
            PredNumTokens = tensor.PredNumTokens,
        };
        return new LoadedMotion
        {
            Clip = result.IsValid ? result.Clip : null,
            Format = LoadedMotion.MotionBricksTensor,
            Name = name,
            Diagnostics = diagnostics,
            Details = details,
        };
    }

    private static LoadedMotion LoadKimodo(string path, NpzArchive archive)
    {
        var name = Path.GetFileNameWithoutExtension(path);
        var result = KimodoNpzReader.ReadFile(path);
        var diagnostics = new List<Diagnostic>(archive.Diagnostics);
        diagnostics.AddRange(result.Diagnostics);
        return new LoadedMotion
        {
            Clip = result.IsValid ? result.Clip : null,
            Format = LoadedMotion.KimodoNpz,
            Name = name,
            Diagnostics = diagnostics,
            Details = new MotionSourceDetails
            {
                SourceJointCount = result.SourceJointCount,
                MappedJointCount = result.MappedJointCount,
            },
        };
    }

    private static LoadedMotion Fail(string format, string name, string code, string message) => new()
    {
        Clip = null,
        Format = format,
        Name = name,
        Diagnostics = new[] { new Diagnostic(code, DiagnosticSeverity.Error, message) },
        Details = new MotionSourceDetails(),
    };
}
