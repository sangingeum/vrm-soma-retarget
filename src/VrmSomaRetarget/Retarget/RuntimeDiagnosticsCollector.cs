using VrmSomaRetarget.Canonical;

namespace VrmSomaRetarget.Retarget;

/// <summary>
/// Lightweight diagnostics collector for real-time playback (<see cref="RuntimePoseBuffer"/>,
/// <see cref="RuntimeClipPlayer"/>, <see cref="RuntimeClipCrossfader"/>, and
/// <see cref="CharacterRetargetProfile"/>). Reuses <see cref="Diagnostic"/>,
/// <see cref="DiagnosticSeverity"/>, and <see cref="DiagnosticCodes"/> without introducing a
/// separate diagnostics vocabulary.
/// </summary>
/// <remarks>
/// Filtering checks <see cref="MinimumSeverity"/> before storing or invoking <see cref="Sink"/>,
/// and healthy frames emit nothing so the per-frame sample/apply path allocates zero heap memory.
/// </remarks>
public sealed class RuntimeDiagnosticsCollector
{
    private readonly List<Diagnostic> _entries = new();
    private readonly HashSet<(string Code, HumanoidJoint? Joint)> _reportedOnce = new();

    /// <summary>
    /// Creates a collector with the given severity threshold, optional real-time callback
    /// <paramref name="sink"/>, and optional in-memory entry recording.
    /// </summary>
    public RuntimeDiagnosticsCollector(
        DiagnosticSeverity minimumSeverity = DiagnosticSeverity.Warning,
        Action<Diagnostic>? sink = null,
        bool recordEntries = true)
    {
        MinimumSeverity = minimumSeverity;
        Sink = sink;
        RecordEntries = recordEntries;
    }

    /// <summary>Minimum severity required for a diagnostic to be recorded or forwarded to <see cref="Sink"/>.</summary>
    public DiagnosticSeverity MinimumSeverity { get; set; }

    /// <summary>Optional callback invoked synchronously for every accepted diagnostic (for example, a Unity log sink).</summary>
    public Action<Diagnostic>? Sink { get; set; }

    /// <summary>When <c>true</c> (default), accepted diagnostics are appended to <see cref="Diagnostics"/>.</summary>
    public bool RecordEntries { get; set; }

    /// <summary>Recorded diagnostics accepted since construction or the last <see cref="Clear"/>/<see cref="Reset"/>.</summary>
    public IReadOnlyList<Diagnostic> Diagnostics => _entries;

    /// <summary>Number of recorded diagnostics currently held in <see cref="Diagnostics"/>.</summary>
    public int Count => _entries.Count;

    /// <summary>True if at least one <see cref="DiagnosticSeverity.Error"/> diagnostic was accepted since the last clear.</summary>
    public bool HasErrors { get; private set; }

    /// <summary>True if at least one <see cref="DiagnosticSeverity.Warning"/> diagnostic was accepted since the last clear.</summary>
    public bool HasWarnings { get; private set; }

    /// <summary>
    /// Clears recorded <see cref="Diagnostics"/> and resets <see cref="HasErrors"/>/<see cref="HasWarnings"/>
    /// without releasing backing storage or forgetting once-only deduplication keys.
    /// </summary>
    public void Clear()
    {
        _entries.Clear();
        HasErrors = false;
        HasWarnings = false;
    }

    /// <summary>
    /// Clears recorded <see cref="Diagnostics"/>, resets severity flags, and forgets all
    /// <see cref="ReportOnce"/> deduplication keys so subsequent bind/clip warnings are emitted again.
    /// </summary>
    public void Reset()
    {
        Clear();
        _reportedOnce.Clear();
    }

    /// <summary>
    /// Reports a <see cref="Diagnostic"/> if its severity meets <see cref="MinimumSeverity"/>.
    /// Returns <c>true</c> when accepted, or <c>false</c> when filtered out.
    /// </summary>
    public bool Report(Diagnostic diagnostic)
    {
        if (diagnostic.Severity < MinimumSeverity)
        {
            return false;
        }

        if (diagnostic.Severity == DiagnosticSeverity.Error)
        {
            HasErrors = true;
        }
        else if (diagnostic.Severity == DiagnosticSeverity.Warning)
        {
            HasWarnings = true;
        }

        if (RecordEntries)
        {
            _entries.Add(diagnostic);
        }

        Sink?.Invoke(diagnostic);
        return true;
    }

    /// <summary>
    /// Reports a diagnostic constructed from its components if <paramref name="severity"/> meets
    /// <see cref="MinimumSeverity"/>.
    /// </summary>
    public bool Report(string code, DiagnosticSeverity severity, string message, HumanoidJoint? joint = null)
    {
        if (severity < MinimumSeverity)
        {
            return false;
        }

        return Report(new Diagnostic(code, severity, message, joint));
    }

    /// <summary>
    /// Reports <paramref name="diagnostic"/> at most once per distinct <c>(Code, Joint)</c> pair
    /// until <see cref="Reset"/> is called. Ideal for bind-time missing bones and clip-level warnings.
    /// </summary>
    public bool ReportOnce(Diagnostic diagnostic)
    {
        if (diagnostic.Severity < MinimumSeverity)
        {
            return false;
        }

        if (!_reportedOnce.Add((diagnostic.Code, diagnostic.Joint)))
        {
            return false;
        }

        return Report(diagnostic);
    }

    /// <summary>
    /// Forwards every entry in <paramref name="diagnostics"/> respecting <see cref="MinimumSeverity"/>
    /// (deduplicated per <c>(Code, Joint)</c> when <paramref name="deduplicate"/> is <c>true</c>).
    /// Returns the number of diagnostics accepted.
    /// </summary>
    public int ReportRange(IReadOnlyList<Diagnostic> diagnostics, bool deduplicate = true)
    {
        Guard.NotNull(diagnostics);
        var accepted = 0;
        for (var i = 0; i < diagnostics.Count; i++)
        {
            var entry = diagnostics[i];
            var ok = deduplicate ? ReportOnce(entry) : Report(entry);
            if (ok)
            {
                accepted++;
            }
        }

        return accepted;
    }

    /// <summary>
    /// Forwards clip-level deduplicated diagnostics (from <see cref="TransferClipResult.Diagnostics"/>
    /// or <see cref="RuntimeClipPlayer.Diagnostics"/>) respecting <see cref="MinimumSeverity"/>.
    /// Returns the number of diagnostics accepted.
    /// </summary>
    public int ReportClipDiagnostics(IReadOnlyList<ClipDiagnostic> clipDiagnostics, bool deduplicate = true)
    {
        Guard.NotNull(clipDiagnostics);
        var accepted = 0;
        for (var i = 0; i < clipDiagnostics.Count; i++)
        {
            var entry = clipDiagnostics[i].Diagnostic;
            var ok = deduplicate ? ReportOnce(entry) : Report(entry);
            if (ok)
            {
                accepted++;
            }
        }

        return accepted;
    }

    /// <summary>
    /// Reports a missing humanoid bone on a runtime rig once under
    /// <see cref="DiagnosticCodes.RuntimeMissingBone"/>: <see cref="DiagnosticSeverity.Error"/> for
    /// the 15 required VRM humanoid bones and <see cref="DiagnosticSeverity.Warning"/> for optional bones.
    /// </summary>
    public bool ReportMissingBone(HumanoidJoint joint, string? context = null)
    {
        var required = IsRequiredHumanoidBone(joint);
        var severity = required ? DiagnosticSeverity.Error : DiagnosticSeverity.Warning;
        if (severity < MinimumSeverity)
        {
            return false;
        }

        if (!_reportedOnce.Add((DiagnosticCodes.RuntimeMissingBone, joint)))
        {
            return false;
        }

        var kind = required ? "Required" : "Optional";
        var suffix = string.IsNullOrWhiteSpace(context) ? string.Empty : $" on {context}";
        var message = $"{kind} humanoid bone '{joint}' is missing{suffix}.";
        return Report(new Diagnostic(DiagnosticCodes.RuntimeMissingBone, severity, message, joint));
    }

    /// <summary>
    /// Returns <c>true</c> if <paramref name="joint"/> is one of the 15 required VRM humanoid bones
    /// (<c>Hips</c>, <c>Spine</c>, <c>Head</c>, upper/lower arms, hands, upper/lower legs, feet).
    /// </summary>
    public static bool IsRequiredHumanoidBone(HumanoidJoint joint)
        => joint switch
        {
            HumanoidJoint.Hips
                or HumanoidJoint.Spine
                or HumanoidJoint.Head
                or HumanoidJoint.LeftUpperArm
                or HumanoidJoint.LeftLowerArm
                or HumanoidJoint.LeftHand
                or HumanoidJoint.RightUpperArm
                or HumanoidJoint.RightLowerArm
                or HumanoidJoint.RightHand
                or HumanoidJoint.LeftUpperLeg
                or HumanoidJoint.LeftLowerLeg
                or HumanoidJoint.LeftFoot
                or HumanoidJoint.RightUpperLeg
                or HumanoidJoint.RightLowerLeg
                or HumanoidJoint.RightFoot => true,
            _ => false,
        };
}
