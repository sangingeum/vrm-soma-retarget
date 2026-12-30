using System.Text.Encodings.Web;
using System.Text.Json;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Retarget;
using VrmSomaRetarget.Soma;
using VrmSomaRetarget.Validation;
using VrmSomaRetarget.Vrm;

namespace RetargetCli;

/// <summary>The written .vrma and its read-back self-check.</summary>
internal sealed class OutputCheck
{
    public required string Path { get; init; }
    public required int Bytes { get; init; }
    public required int Frames { get; init; }
    public required bool ReadBackValid { get; init; }
    public required int ReadBackSamples { get; init; }
    public required double MaxPositionErrorMetres { get; init; }
    public required IReadOnlyList<Diagnostic> ReadBackDiagnostics { get; init; }
}

/// <summary>Everything one run of the tool reports.</summary>
internal sealed class RetargetReportData
{
    public required RetargetOptions Options { get; init; }

    public required LoadedMotion Motion { get; init; }

    public required int ExitCode { get; init; }

    public required string Status { get; init; }

    public SomaClip? Clip { get; init; }

    public VrmModel? Avatar { get; init; }

    public TransferClipResult? Transfer { get; init; }

    public SourceRelativeReport? Metrics { get; init; }

    public OutputCheck? Output { get; init; }

    public IReadOnlyList<Diagnostic> ExtraDiagnostics { get; init; } = Array.Empty<Diagnostic>();
}

/// <summary>Writes the JSON report of one run.</summary>
internal static class RetargetReportWriter
{
    public const string Kind = "vrm-soma-retarget-report";

    public static void WriteFile(string path, RetargetReportData report)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(report);
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        using var stream = File.Create(path);
        Write(stream, report);
    }

    public static void Write(Stream stream, RetargetReportData report)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(report);
        using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
        writer.WriteStartObject();
        writer.WriteString("kind", Kind);
        writer.WriteString("status", report.Status);
        writer.WriteNumber("exitCode", report.ExitCode);

        writer.WriteStartObject("source");
        writer.WriteString("path", report.Options.MotionPath);
        writer.WriteString("format", report.Motion.Format);
        writer.WriteString("name", report.Motion.Name);
        WriteDetails(writer, report.Motion.Details);
        WriteDiagnostics(writer, "diagnostics", report.Motion.Diagnostics);
        writer.WriteEndObject();

        writer.WriteStartObject("options");
        WriteOption(writer, "convention", ConventionName(report.Clip?.RotationConvention ?? report.Options.Convention), report.Options.Convention is null ? "format-default" : "flag");
        WriteOption(writer, "restReference", RestReferenceName(report.Clip?.RestReference ?? report.Options.RestReference), report.Options.RestReference is null ? "format-default" : "flag");
        WriteOption(writer, "soma77", report.Options.ExpandSoma77 ? "on" : "off", report.Options.ExpandSoma77 ? "flag" : "default");
        writer.WriteEndObject();

        if (report.Clip is { } clip)
        {
            writer.WriteStartObject("clip");
            WriteNullableString(writer, "name", clip.Name);
            writer.WriteNumber("frames", clip.FrameCount);
            writer.WriteNumber("fps", clip.Fps);
            writer.WriteNumber("durationSeconds", clip.DurationSeconds);
            writer.WriteString("rotationConvention", ConventionName(clip.RotationConvention));
            writer.WriteString("restReference", RestReferenceName(clip.RestReference));
            writer.WriteBoolean("hasContactLabels", clip.ContactLabelsPerFrame is not null);
            writer.WriteNumber("phaseCount", clip.Phases.Count);
            writer.WriteNumber("captureCount", clip.Captures.Count);
            writer.WriteEndObject();
        }

        if (report.Avatar is { } avatar)
        {
            var skeleton = avatar.Skeleton;
            writer.WriteStartObject("avatar");
            writer.WriteString("path", report.Options.AvatarPath);
            WriteNullableString(writer, "vrmVersion", VersionName(avatar.Version));
            WriteNullableString(writer, "metaName", avatar.MetaName);
            WriteNullableString(writer, "skeletonName", skeleton?.Definition.Name);
            WriteNullableNumber(writer, "jointCount", skeleton?.Count);
            writer.WriteNumber("heightMetres", avatar.Height);
            WriteNullableNumber(writer, "skeletonHeightMetres", skeleton?.Definition.Height);
            WriteNullableNumber(writer, "hipHeightMetres", skeleton?.HipHeight);
            WriteDiagnostics(writer, "diagnostics", avatar.Diagnostics);
            writer.WriteEndObject();
        }

        if (report.Transfer is { } transfer)
        {
            writer.WriteNumber("rootScale", transfer.RootScale);
            WriteClipDiagnostics(writer, "diagnostics", transfer.Diagnostics, report.ExtraDiagnostics);
        }
        else
        {
            WriteClipDiagnostics(writer, "diagnostics", Array.Empty<ClipDiagnostic>(), report.ExtraDiagnostics);
        }

        if (report.Metrics is { } metrics)
        {
            WriteMetrics(writer, metrics);
        }

        if (report.Output is { } output)
        {
            writer.WriteStartObject("output");
            writer.WriteString("vrma", output.Path);
            writer.WriteNumber("bytes", output.Bytes);
            writer.WriteNumber("frames", output.Frames);
            writer.WriteStartObject("readBack");
            writer.WriteBoolean("valid", output.ReadBackValid);
            writer.WriteNumber("samples", output.ReadBackSamples);
            WriteFiniteNumber(writer, "maxPositionErrorMetres", output.MaxPositionErrorMetres);
            WriteDiagnostics(writer, "diagnostics", output.ReadBackDiagnostics);
            writer.WriteEndObject();
            writer.WriteEndObject();
        }

        writer.WriteEndObject();
        writer.Flush();
    }

    private static void WriteDetails(Utf8JsonWriter writer, MotionSourceDetails details)
    {
        if (details is { RawFrames: null, TrimmedStart: null, TrimmedEnd: null, PredNumTokens: null, SourceJointCount: null, MappedJointCount: null, KeyframeCount: null, PhaseCount: null, CaptureCount: null })
        {
            return;
        }

        writer.WriteStartObject("details");
        WriteIfPresent(writer, "rawFrames", details.RawFrames);
        WriteIfPresent(writer, "trimmedStart", details.TrimmedStart);
        WriteIfPresent(writer, "trimmedEnd", details.TrimmedEnd);
        WriteIfPresent(writer, "predNumTokens", details.PredNumTokens);
        WriteIfPresent(writer, "sourceJointCount", details.SourceJointCount);
        WriteIfPresent(writer, "mappedJointCount", details.MappedJointCount);
        WriteIfPresent(writer, "keyframeCount", details.KeyframeCount);
        WriteIfPresent(writer, "phaseCount", details.PhaseCount);
        WriteIfPresent(writer, "captureCount", details.CaptureCount);
        writer.WriteEndObject();
    }

    private static void WriteIfPresent(Utf8JsonWriter writer, string name, int? value)
    {
        if (value is { } number)
        {
            writer.WriteNumber(name, number);
        }
    }

    private static void WriteMetrics(Utf8JsonWriter writer, SourceRelativeReport metrics)
    {
        writer.WriteStartObject("metrics");
        writer.WriteNumber("frameCount", metrics.FrameCount);
        WriteFiniteNumber(writer, "maxSegmentDirectionErrorDegrees", metrics.MaxSegmentDirectionErrorDegrees);
        WriteNullableString(writer, "worstSegment", metrics.WorstSegment?.ToString());
        writer.WriteNumber("worstSegmentFrame", metrics.WorstSegmentFrame);
        writer.WriteStartObject("segmentDirectionErrorDegrees");
        foreach (var pair in metrics.MaxSegmentDirectionErrorPerSegmentDegrees)
        {
            WriteFiniteNumber(writer, pair.Key.ToString(), pair.Value);
        }

        writer.WriteEndObject();
        WriteFiniteNumber(writer, "plantedFootHeightErrorMetres", metrics.PlantedFootHeightErrorMetres);
        WriteFiniteNumber(writer, "plantedFootDriftMetres", metrics.PlantedFootDriftMetres);
        WriteFiniteNumber(writer, "sourcePlantedFootDriftMetres", metrics.SourcePlantedFootDriftMetres);
        writer.WriteNumber("plantedJointFrameCount", metrics.PlantedJointFrameCount);
        writer.WriteNumber("plantedIntervalCount", metrics.PlantedIntervalCount);
        WriteFiniteNumber(writer, "lowestSoleGapMinMetres", metrics.LowestSoleGapMinMetres);
        WriteFiniteNumber(writer, "lowestSoleGapMaxMetres", metrics.LowestSoleGapMaxMetres);
        writer.WriteNumber("lowestSoleFrame", metrics.LowestSoleFrame);
        WriteFiniteNumber(writer, "sourceLowestSoleGapMinMetres", metrics.SourceLowestSoleGapMinMetres);
        WriteFiniteNumber(writer, "sourceLowestSoleGapMaxMetres", metrics.SourceLowestSoleGapMaxMetres);
        WriteFiniteNumber(writer, "handPositionErrorArmLengths", metrics.HandPositionErrorArmLengths);
        writer.WriteNumber("worstHandFrame", metrics.WorstHandFrame);
        writer.WriteBoolean("passes", metrics.Passes());
        writer.WriteNumber("segmentDirectionBarDegrees", SourceRelativeMetrics.DefaultSegmentDirectionBarDegrees);
        writer.WriteEndObject();
    }

    private static void WriteOption(Utf8JsonWriter writer, string name, string? value, string source)
    {
        WriteNullableString(writer, name, value);
        writer.WriteString(name + "Source", source);
    }

    private static void WriteDiagnostics(Utf8JsonWriter writer, string name, IReadOnlyList<Diagnostic> diagnostics)
    {
        writer.WriteStartArray(name);
        foreach (var diagnostic in diagnostics)
        {
            WriteDiagnosticObject(writer, diagnostic.Code, diagnostic.Severity, diagnostic.Message, diagnostic.Joint?.ToString(), null, null);
        }

        writer.WriteEndArray();
    }

    private static void WriteClipDiagnostics(
        Utf8JsonWriter writer,
        string name,
        IReadOnlyList<ClipDiagnostic> diagnostics,
        IReadOnlyList<Diagnostic> extra)
    {
        writer.WriteStartArray(name);
        foreach (var diagnostic in diagnostics)
        {
            WriteDiagnosticObject(writer, diagnostic.Code, diagnostic.Severity, diagnostic.Message, diagnostic.Joint?.ToString(), diagnostic.FirstFrame, diagnostic.OccurrenceCount);
        }

        foreach (var diagnostic in extra)
        {
            WriteDiagnosticObject(writer, diagnostic.Code, diagnostic.Severity, diagnostic.Message, diagnostic.Joint?.ToString(), null, null);
        }

        writer.WriteEndArray();
    }

    private static void WriteDiagnosticObject(
        Utf8JsonWriter writer,
        string code,
        DiagnosticSeverity severity,
        string message,
        string? joint,
        int? firstFrame,
        int? occurrenceCount)
    {
        writer.WriteStartObject();
        writer.WriteString("code", code);
        writer.WriteString("severity", SeverityName(severity));
        writer.WriteString("message", message);
        WriteNullableString(writer, "joint", joint);
        if (firstFrame is { } frame)
        {
            writer.WriteNumber("firstFrame", frame);
        }

        if (occurrenceCount is { } count)
        {
            writer.WriteNumber("occurrenceCount", count);
        }

        writer.WriteEndObject();
    }

    private static void WriteFiniteNumber(Utf8JsonWriter writer, string name, double value)
    {
        if (double.IsFinite(value))
        {
            writer.WriteNumber(name, value);
        }
        else
        {
            writer.WriteNull(name);
        }
    }

    private static void WriteNullableNumber(Utf8JsonWriter writer, string name, int? value)
    {
        if (value is { } number)
        {
            writer.WriteNumber(name, number);
        }
        else
        {
            writer.WriteNull(name);
        }
    }

    private static void WriteNullableNumber(Utf8JsonWriter writer, string name, float? value)
    {
        if (value is { } number)
        {
            if (float.IsFinite(number))
            {
                writer.WriteNumber(name, number);
            }
            else
            {
                writer.WriteNull(name);
            }
        }
        else
        {
            writer.WriteNull(name);
        }
    }

    private static void WriteNullableString(Utf8JsonWriter writer, string name, string? value)
    {
        if (value is null)
        {
            writer.WriteNull(name);
        }
        else
        {
            writer.WriteString(name, value);
        }
    }

    private static string? ConventionName(SomaRotationConvention? convention) => convention switch
    {
        SomaRotationConvention.Absolute => "absolute",
        SomaRotationConvention.TposeRelative => "tpose",
        _ => null,
    };

    private static string? RestReferenceName(SomaRestReference? restReference) => restReference switch
    {
        SomaRestReference.ProducerTpose => "producer",
        SomaRestReference.SomaXv020 => "somax",
        _ => null,
    };

    private static string? VersionName(VrmVersion? version) => version switch
    {
        VrmVersion.Vrm1 => "1.0",
        VrmVersion.Vrm0 => "0.x",
        _ => null,
    };

    private static string SeverityName(DiagnosticSeverity severity) => severity switch
    {
        DiagnosticSeverity.Info => "info",
        DiagnosticSeverity.Warning => "warning",
        _ => "error",
    };
}
