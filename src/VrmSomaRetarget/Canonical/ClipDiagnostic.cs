namespace VrmSomaRetarget.Canonical;

/// <summary>
/// One diagnostic aggregated over a clip: the same finding raised on several frames of a
/// transfer is reported once, with the first frame it occurred on and how many frames carried
/// it. Entries are keyed by <see cref="Code"/> and <see cref="Joint"/>.
/// </summary>
public readonly record struct ClipDiagnostic(
    string Code,
    DiagnosticSeverity Severity,
    string Message,
    HumanoidJoint? Joint,
    int FirstFrame,
    int OccurrenceCount)
{
    /// <summary>Creates a clip diagnostic from a single-frame diagnostic first seen on <paramref name="frame"/>.</summary>
    public static ClipDiagnostic FromDiagnostic(Diagnostic diagnostic, int frame)
        => new(diagnostic.Code, diagnostic.Severity, diagnostic.Message, diagnostic.Joint, frame, 1);

    /// <summary>The single-frame diagnostic this entry stands for.</summary>
    public Diagnostic Diagnostic => new(Code, Severity, Message, Joint);

    public override string ToString()
    {
        var subject = Joint is { } joint ? $"{Code} [{joint}]" : Code;
        var plural = OccurrenceCount == 1 ? "occurrence" : "occurrences";
        return $"{Severity} {subject}: {Message} (first frame {FirstFrame}, {OccurrenceCount} {plural})";
    }
}
