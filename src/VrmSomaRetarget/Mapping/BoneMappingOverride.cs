using System.Text;
using System.Text.Json;
using VrmSomaRetarget.Canonical;

namespace VrmSomaRetarget.Mapping;

/// <summary>
/// Kind of manual correction applied by a <see cref="BoneMappingOverride"/> on top of a
/// skeleton's built-in or automatic bone mapping.
/// </summary>
public enum BoneMappingOverrideAction
{
    /// <summary>Replaced an existing automatic bone mapping for a canonical joint with a different bone.</summary>
    Replace = 0,

    /// <summary>Added a bone mapping for a canonical joint that had no automatic mapping.</summary>
    Add = 1,

    /// <summary>Marked a canonical joint as intentionally absent (removing any automatic mapping for it).</summary>
    MarkAbsent = 2,
}

/// <summary>
/// Record of one applied manual override returned by <see cref="BoneMappingOverride.Apply"/>.
/// </summary>
public sealed class BoneMappingOverrideApplication
{
    internal BoneMappingOverrideApplication(
        HumanoidJoint joint,
        BoneMappingOverrideAction action,
        string? boneName,
        string? previousBoneName)
    {
        Joint = joint;
        Action = action;
        BoneName = boneName;
        PreviousBoneName = previousBoneName;
    }

    /// <summary>The canonical humanoid joint affected by this override.</summary>
    public HumanoidJoint Joint { get; }

    /// <summary>Whether the override replaced, added, or marked the joint absent.</summary>
    public BoneMappingOverrideAction Action { get; }

    /// <summary>The bone name assigned to <see cref="Joint"/>, or <c>null</c> for <see cref="BoneMappingOverrideAction.MarkAbsent"/>.</summary>
    public string? BoneName { get; }

    /// <summary>The bone name previously assigned to <see cref="Joint"/> before the override, or <c>null</c> if previously unmapped.</summary>
    public string? PreviousBoneName { get; }
}

/// <summary>
/// User-supplied manual bone-mapping override layer applied on top of built-in or automatic
/// mappings across VRM 1.0 / 0.x, Mixamo, BVH, and custom skeletons.
/// </summary>
/// <remarks>
/// Supports three recovery actions:
/// <list type="bullet">
/// <item><b>Replace:</b> redirect a canonical joint to a different bone name (e.g. a renamed Mixamo/BVH bone or a misassigned VRM node).</item>
/// <item><b>Add:</b> assign a bone name to an unmapped required or optional canonical joint.</item>
/// <item><b>Mark absent:</b> declare a canonical joint intentionally absent (removing any automatic mapping and allowing partial rigs without failing required-joint validation, except <see cref="HumanoidJoint.Hips"/>).</item>
/// </list>
/// Every applied override emits <see cref="DiagnosticCodes.MappingOverrideApplied"/> (<see cref="DiagnosticSeverity.Info"/>).
/// Serializes deterministically with AOT/IL2CPP-safe JSON (<see cref="CurrentSchemaVersion"/>).
/// </remarks>
public sealed class BoneMappingOverride
{
    /// <summary>Current JSON schema version string (<c>"bone-mapping-override/1"</c>).</summary>
    public const string CurrentSchemaVersion = "bone-mapping-override/1";

    /// <summary>Reusable empty override that performs no modifications.</summary>
    public static BoneMappingOverride Empty { get; } = new();

    /// <summary>Schema version string. Must equal <see cref="CurrentSchemaVersion"/>.</summary>
    public string SchemaVersion { get; init; } = CurrentSchemaVersion;

    /// <summary>Optional human-readable label for this override set.</summary>
    public string Name { get; init; } = "BoneMappingOverride";

    /// <summary>Whether source bone names are matched case-sensitively. Default: <c>false</c> (case-insensitive).</summary>
    public bool CaseSensitive { get; init; }

    /// <summary>
    /// Map of source skeleton bone names to canonical <see cref="HumanoidJoint"/> targets.
    /// Replaces any existing automatic mapping for the target joint, or adds one when previously unmapped.
    /// </summary>
    public IReadOnlyDictionary<string, HumanoidJoint> Overrides { get; init; } =
        new Dictionary<string, HumanoidJoint>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Canonical joints explicitly marked intentionally absent on the target skeleton (removes any
    /// automatic mapping for those joints). <see cref="HumanoidJoint.Hips"/> cannot be marked absent.
    /// </summary>
    public IReadOnlyCollection<HumanoidJoint> AbsentJoints { get; init; } =
        Array.Empty<HumanoidJoint>();

    /// <summary>True when neither <see cref="Overrides"/> nor <see cref="AbsentJoints"/> contains any entries.</summary>
    public bool IsEmpty
        => (Overrides is null || Overrides.Count == 0)
            && (AbsentJoints is null || AbsentJoints.Count == 0);

    /// <summary>
    /// Parses a canonical joint name in either VRM 1.0 camelCase (<c>"leftUpperArm"</c>, via
    /// <see cref="HumanoidMapping.TryParseVrmBoneName"/>) or <see cref="HumanoidJoint"/> enum
    /// spelling (<c>"LeftUpperArm"</c>, case-insensitive).
    /// </summary>
    public static bool TryParseJointName(string name, out HumanoidJoint joint)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            joint = default;
            return false;
        }

        var trimmed = name.Trim();
        if (HumanoidMapping.TryParseVrmBoneName(trimmed, out joint))
        {
            return true;
        }

        return Enum.TryParse<HumanoidJoint>(trimmed, ignoreCase: true, out joint)
            && Enum.IsDefined(typeof(HumanoidJoint), joint);
    }

    /// <summary>
    /// Formats a <see cref="HumanoidJoint"/> using its VRM 1.0 canonical bone name via
    /// <see cref="HumanoidMapping.VrmBoneName"/> when in the VRM 1.0 vocabulary, or its enum name
    /// otherwise.
    /// </summary>
    public static string FormatJointName(HumanoidJoint joint)
        => HumanoidMapping.IsVrmVocabulary(joint) ? HumanoidMapping.VrmBoneName(joint) : joint.ToString();

    /// <summary>
    /// Applies this override set on top of <paramref name="baseMapping"/> against a skeleton's
    /// <paramref name="availableBoneNames"/>, returning the resolved canonical-joint-to-bone-name map,
    /// the deterministic list of <paramref name="appliedOverrides"/>, and structured
    /// <paramref name="diagnostics"/> (including <see cref="DiagnosticCodes.MappingOverrideApplied"/>
    /// for every applied override and error diagnostics for any conflict, unknown joint, or missing bone).
    /// </summary>
    public IReadOnlyDictionary<HumanoidJoint, string> Apply(
        IReadOnlyDictionary<HumanoidJoint, string> baseMapping,
        IReadOnlyCollection<string> availableBoneNames,
        out IReadOnlyList<BoneMappingOverrideApplication> appliedOverrides,
        out IReadOnlyList<Diagnostic> diagnostics)
    {
        Guard.NotNull(baseMapping);
        Guard.NotNull(availableBoneNames);

        var diags = new List<Diagnostic>();
        var applications = new List<BoneMappingOverrideApplication>();
        diagnostics = diags;
        appliedOverrides = applications;

        var resolved = new Dictionary<HumanoidJoint, string>(baseMapping);
        if (IsEmpty)
        {
            return resolved;
        }

        if (!string.Equals(SchemaVersion, CurrentSchemaVersion, StringComparison.Ordinal))
        {
            diags.Add(new Diagnostic(
                DiagnosticCodes.MappingOverrideUnsupportedSchemaVersion,
                DiagnosticSeverity.Error,
                $"Unsupported bone-mapping override schemaVersion '{SchemaVersion}'; expected '{CurrentSchemaVersion}'."));
            return resolved;
        }

        var comparer = CaseSensitive ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;

        // Build lookup over available skeleton bone names.
        var availableLookup = new Dictionary<string, string>(comparer);
        foreach (var rawName in availableBoneNames)
        {
            if (string.IsNullOrWhiteSpace(rawName))
            {
                continue;
            }

            var trimmed = rawName.Trim();
            availableLookup.TryAdd(trimmed, trimmed);
        }

        // Validate Overrides (non-empty keys, valid enum targets, unique source keys, unique joint targets, existence in skeleton).
        var validatedOverrides = new List<(string BoneName, HumanoidJoint Joint)>();
        var seenSourceKeys = new HashSet<string>(comparer);
        var overrideTargetOwners = new Dictionary<HumanoidJoint, string>();
        var hasError = false;

        if (Overrides is not null)
        {
            foreach (var pair in Overrides.OrderBy(p => p.Key ?? string.Empty, StringComparer.Ordinal))
            {
                var rawBone = pair.Key?.Trim() ?? string.Empty;
                var joint = pair.Value;

                if (string.IsNullOrEmpty(rawBone))
                {
                    diags.Add(new Diagnostic(
                        DiagnosticCodes.MappingOverrideConflict,
                        DiagnosticSeverity.Error,
                        "Bone-mapping override contains an empty bone name.",
                        Enum.IsDefined(typeof(HumanoidJoint), joint) ? joint : null));
                    hasError = true;
                    continue;
                }

                if (!Enum.IsDefined(typeof(HumanoidJoint), joint))
                {
                    diags.Add(new Diagnostic(
                        DiagnosticCodes.MappingOverrideUnknownJoint,
                        DiagnosticSeverity.Error,
                        $"Bone-mapping override for '{rawBone}' references undefined HumanoidJoint value '{(int)joint}'."));
                    hasError = true;
                    continue;
                }

                if (!seenSourceKeys.Add(rawBone))
                {
                    diags.Add(new Diagnostic(
                        DiagnosticCodes.MappingOverrideConflict,
                        DiagnosticSeverity.Error,
                        $"Duplicate source bone '{rawBone}' in bone-mapping overrides (caseSensitive={CaseSensitive}).",
                        joint));
                    hasError = true;
                    continue;
                }

                if (overrideTargetOwners.TryGetValue(joint, out var existingBone))
                {
                    diags.Add(new Diagnostic(
                        DiagnosticCodes.MappingOverrideConflict,
                        DiagnosticSeverity.Error,
                        $"Multiple bone-mapping overrides ('{existingBone}' and '{rawBone}') target canonical joint '{joint}'.",
                        joint));
                    hasError = true;
                    continue;
                }

                overrideTargetOwners[joint] = rawBone;

                if (!availableLookup.TryGetValue(rawBone, out var actualBoneName))
                {
                    diags.Add(new Diagnostic(
                        DiagnosticCodes.MappingOverrideBoneNotFound,
                        DiagnosticSeverity.Error,
                        $"Bone-mapping override bone '{rawBone}' (for canonical joint '{joint}') does not exist in the skeleton.",
                        joint));
                    hasError = true;
                    continue;
                }

                validatedOverrides.Add((actualBoneName, joint));
            }
        }

        // Validate AbsentJoints (valid enum values, Hips forbidden, no conflict with Overrides).
        var validatedAbsent = new List<HumanoidJoint>();
        var absentSet = new HashSet<HumanoidJoint>();
        if (AbsentJoints is not null)
        {
            foreach (var joint in AbsentJoints.OrderBy(j => (int)j))
            {
                if (!Enum.IsDefined(typeof(HumanoidJoint), joint))
                {
                    diags.Add(new Diagnostic(
                        DiagnosticCodes.MappingOverrideUnknownJoint,
                        DiagnosticSeverity.Error,
                        $"Bone-mapping override AbsentJoints contains undefined HumanoidJoint value '{(int)joint}'."));
                    hasError = true;
                    continue;
                }

                if (!absentSet.Add(joint))
                {
                    continue;
                }

                if (joint == HumanoidJoint.Hips)
                {
                    diags.Add(new Diagnostic(
                        DiagnosticCodes.MappingOverrideConflict,
                        DiagnosticSeverity.Error,
                        "Canonical root joint 'Hips' cannot be marked absent by a bone-mapping override.",
                        HumanoidJoint.Hips));
                    hasError = true;
                    continue;
                }

                if (overrideTargetOwners.TryGetValue(joint, out var mappedBone))
                {
                    diags.Add(new Diagnostic(
                        DiagnosticCodes.MappingOverrideConflict,
                        DiagnosticSeverity.Error,
                        $"Canonical joint '{joint}' cannot be both overridden to '{mappedBone}' and marked absent.",
                        joint));
                    hasError = true;
                    continue;
                }

                validatedAbsent.Add(joint);
            }
        }

        if (hasError)
        {
            return resolved;
        }

        // 1. Apply MarkAbsent overrides first.
        for (var i = 0; i < validatedAbsent.Count; i++)
        {
            var joint = validatedAbsent[i];
            string? previous = null;
            if (resolved.TryGetValue(joint, out var existing))
            {
                previous = existing;
                resolved.Remove(joint);
            }

            applications.Add(new BoneMappingOverrideApplication(
                joint,
                BoneMappingOverrideAction.MarkAbsent,
                null,
                previous));

            var detail = previous is not null
                ? $"Manual bone-mapping override marked '{joint}' as intentionally absent (removed automatic mapping '{previous}')."
                : $"Manual bone-mapping override marked '{joint}' as intentionally absent.";
            diags.Add(new Diagnostic(
                DiagnosticCodes.MappingOverrideApplied,
                DiagnosticSeverity.Info,
                detail,
                joint));
        }

        // 2. Apply Add / Replace overrides (releasing any automatic claim by another joint on the same bone).
        for (var i = 0; i < validatedOverrides.Count; i++)
        {
            var (boneName, joint) = validatedOverrides[i];

            HumanoidJoint? stolenFrom = null;
            foreach (var kv in resolved)
            {
                if (kv.Key != joint && comparer.Equals(kv.Value, boneName))
                {
                    stolenFrom = kv.Key;
                    break;
                }
            }

            if (stolenFrom is { } priorOwner)
            {
                resolved.Remove(priorOwner);
            }

            if (resolved.TryGetValue(joint, out var previousBone))
            {
                resolved[joint] = boneName;
                applications.Add(new BoneMappingOverrideApplication(
                    joint,
                    BoneMappingOverrideAction.Replace,
                    boneName,
                    previousBone));

                var stealNote = stolenFrom is { } owner
                    ? $" (released bone from automatic joint '{owner}')"
                    : string.Empty;
                diags.Add(new Diagnostic(
                    DiagnosticCodes.MappingOverrideApplied,
                    DiagnosticSeverity.Info,
                    $"Manual bone-mapping override replaced '{joint}': '{previousBone}' -> '{boneName}'{stealNote}.",
                    joint));
            }
            else
            {
                resolved[joint] = boneName;
                applications.Add(new BoneMappingOverrideApplication(
                    joint,
                    BoneMappingOverrideAction.Add,
                    boneName,
                    null));

                var stealNote = stolenFrom is { } owner
                    ? $" (released bone from automatic joint '{owner}')"
                    : string.Empty;
                diags.Add(new Diagnostic(
                    DiagnosticCodes.MappingOverrideApplied,
                    DiagnosticSeverity.Info,
                    $"Manual bone-mapping override added '{joint}' -> '{boneName}'{stealNote}.",
                    joint));
            }
        }

        return resolved;
    }

    /// <summary>Serializes this override set to deterministic, human-readable versioned JSON (AOT/IL2CPP-safe).</summary>
    public string ToJson()
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteString("schemaVersion", string.IsNullOrWhiteSpace(SchemaVersion) ? CurrentSchemaVersion : SchemaVersion);
            writer.WriteString("name", string.IsNullOrWhiteSpace(Name) ? "BoneMappingOverride" : Name);
            writer.WriteBoolean("caseSensitive", CaseSensitive);

            writer.WritePropertyName("overrides");
            writer.WriteStartObject();
            if (Overrides is not null)
            {
                foreach (var kv in Overrides.OrderBy(p => p.Key, StringComparer.Ordinal))
                {
                    writer.WriteString(kv.Key, FormatJointName(kv.Value));
                }
            }

            writer.WriteEndObject();

            writer.WritePropertyName("absent");
            writer.WriteStartArray();
            if (AbsentJoints is not null)
            {
                foreach (var joint in AbsentJoints.Distinct().OrderBy(j => (int)j))
                {
                    writer.WriteStringValue(FormatJointName(joint));
                }
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>Writes this override set as versioned JSON to <paramref name="path"/>.</summary>
    public void WriteFile(string path)
    {
        Guard.NotNull(path);
        File.WriteAllText(path, ToJson() + "\n", Encoding.UTF8);
    }

    /// <summary>Reads and parses a versioned <see cref="BoneMappingOverride"/> JSON file from disk.</summary>
    public static BoneMappingOverride? ReadFile(string path, out IReadOnlyList<Diagnostic> diagnostics)
    {
        Guard.NotNull(path);
        if (!File.Exists(path))
        {
            diagnostics = new[]
            {
                new Diagnostic(
                    DiagnosticCodes.MappingOverrideMalformedJson,
                    DiagnosticSeverity.Error,
                    $"Bone-mapping override file not found: '{path}'."),
            };
            return null;
        }

        return FromJson(File.ReadAllText(path, Encoding.UTF8), out diagnostics);
    }

    /// <summary>
    /// Parses a versioned <see cref="BoneMappingOverride"/> from JSON using AOT-safe
    /// <see cref="JsonDocument"/>. Returns <c>null</c> and populates <paramref name="diagnostics"/>
    /// on malformed JSON, unsupported schemaVersion, unknown canonical joint names, or conflicts.
    /// </summary>
    public static BoneMappingOverride? FromJson(string json, out IReadOnlyList<Diagnostic> diagnostics)
    {
        var diags = new List<Diagnostic>();
        diagnostics = diags;
        if (string.IsNullOrWhiteSpace(json))
        {
            diags.Add(new Diagnostic(
                DiagnosticCodes.MappingOverrideMalformedJson,
                DiagnosticSeverity.Error,
                "Bone-mapping override JSON is null or empty."));
            return null;
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                diags.Add(new Diagnostic(
                    DiagnosticCodes.MappingOverrideMalformedJson,
                    DiagnosticSeverity.Error,
                    "Bone-mapping override JSON root must be an object."));
                return null;
            }

            if (!root.TryGetProperty("schemaVersion", out var versionEl) || versionEl.ValueKind != JsonValueKind.String)
            {
                diags.Add(new Diagnostic(
                    DiagnosticCodes.MappingOverrideUnsupportedSchemaVersion,
                    DiagnosticSeverity.Error,
                    $"Bone-mapping override JSON must declare string 'schemaVersion' equal to '{CurrentSchemaVersion}'."));
                return null;
            }

            var schemaVersion = versionEl.GetString() ?? string.Empty;
            if (!string.Equals(schemaVersion, CurrentSchemaVersion, StringComparison.Ordinal))
            {
                diags.Add(new Diagnostic(
                    DiagnosticCodes.MappingOverrideUnsupportedSchemaVersion,
                    DiagnosticSeverity.Error,
                    $"Unsupported bone-mapping override schemaVersion '{schemaVersion}'; expected '{CurrentSchemaVersion}'."));
                return null;
            }

            var name = root.TryGetProperty("name", out var nameEl) && nameEl.ValueKind == JsonValueKind.String
                ? nameEl.GetString() ?? "BoneMappingOverride"
                : "BoneMappingOverride";

            var caseSensitive = false;
            if (root.TryGetProperty("caseSensitive", out var caseEl))
            {
                if (caseEl.ValueKind != JsonValueKind.True && caseEl.ValueKind != JsonValueKind.False)
                {
                    diags.Add(new Diagnostic(
                        DiagnosticCodes.MappingOverrideMalformedJson,
                        DiagnosticSeverity.Error,
                        "Bone-mapping override 'caseSensitive' must be a boolean."));
                    return null;
                }

                caseSensitive = caseEl.GetBoolean();
            }

            var comparer = caseSensitive ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;
            var overrides = new Dictionary<string, HumanoidJoint>(comparer);
            var seenJoints = new Dictionary<HumanoidJoint, string>();
            var hasError = false;

            if (root.TryGetProperty("overrides", out var overridesEl) && overridesEl.ValueKind != JsonValueKind.Null)
            {
                if (overridesEl.ValueKind != JsonValueKind.Object)
                {
                    diags.Add(new Diagnostic(
                        DiagnosticCodes.MappingOverrideMalformedJson,
                        DiagnosticSeverity.Error,
                        "Bone-mapping override 'overrides' must be a JSON object."));
                    return null;
                }

                foreach (var prop in overridesEl.EnumerateObject())
                {
                    var boneName = prop.Name.Trim();
                    if (string.IsNullOrEmpty(boneName))
                    {
                        diags.Add(new Diagnostic(
                            DiagnosticCodes.MappingOverrideConflict,
                            DiagnosticSeverity.Error,
                            "Bone-mapping override 'overrides' contains an empty bone name."));
                        hasError = true;
                        continue;
                    }

                    if (prop.Value.ValueKind != JsonValueKind.String)
                    {
                        diags.Add(new Diagnostic(
                            DiagnosticCodes.MappingOverrideMalformedJson,
                            DiagnosticSeverity.Error,
                            $"Bone-mapping override target for '{boneName}' must be a string."));
                        hasError = true;
                        continue;
                    }

                    var jointName = prop.Value.GetString() ?? string.Empty;
                    if (!TryParseJointName(jointName, out var joint))
                    {
                        diags.Add(new Diagnostic(
                            DiagnosticCodes.MappingOverrideUnknownJoint,
                            DiagnosticSeverity.Error,
                            $"Unknown canonical joint name '{jointName}' for bone '{boneName}'."));
                        hasError = true;
                        continue;
                    }

                    if (!overrides.TryAdd(boneName, joint))
                    {
                        diags.Add(new Diagnostic(
                            DiagnosticCodes.MappingOverrideConflict,
                            DiagnosticSeverity.Error,
                            $"Duplicate source bone '{boneName}' in bone-mapping overrides (caseSensitive={caseSensitive}).",
                            joint));
                        hasError = true;
                        continue;
                    }

                    if (!seenJoints.TryAdd(joint, boneName))
                    {
                        diags.Add(new Diagnostic(
                            DiagnosticCodes.MappingOverrideConflict,
                            DiagnosticSeverity.Error,
                            $"Multiple override bones ('{seenJoints[joint]}' and '{boneName}') target canonical joint '{joint}'.",
                            joint));
                        hasError = true;
                    }
                }
            }

            var absent = new List<HumanoidJoint>();
            var absentSet = new HashSet<HumanoidJoint>();
            if (root.TryGetProperty("absent", out var absentEl) && absentEl.ValueKind != JsonValueKind.Null)
            {
                if (absentEl.ValueKind != JsonValueKind.Array)
                {
                    diags.Add(new Diagnostic(
                        DiagnosticCodes.MappingOverrideMalformedJson,
                        DiagnosticSeverity.Error,
                        "Bone-mapping override 'absent' must be a JSON array of canonical joint names."));
                    return null;
                }

                foreach (var entry in absentEl.EnumerateArray())
                {
                    if (entry.ValueKind != JsonValueKind.String)
                    {
                        diags.Add(new Diagnostic(
                            DiagnosticCodes.MappingOverrideMalformedJson,
                            DiagnosticSeverity.Error,
                            "Bone-mapping override 'absent' entries must be strings."));
                        hasError = true;
                        continue;
                    }

                    var jointName = entry.GetString() ?? string.Empty;
                    if (!TryParseJointName(jointName, out var joint))
                    {
                        diags.Add(new Diagnostic(
                            DiagnosticCodes.MappingOverrideUnknownJoint,
                            DiagnosticSeverity.Error,
                            $"Unknown canonical joint name '{jointName}' in 'absent'."));
                        hasError = true;
                        continue;
                    }

                    if (joint == HumanoidJoint.Hips)
                    {
                        diags.Add(new Diagnostic(
                            DiagnosticCodes.MappingOverrideConflict,
                            DiagnosticSeverity.Error,
                            "Canonical root joint 'Hips' cannot be marked absent.",
                            HumanoidJoint.Hips));
                        hasError = true;
                        continue;
                    }

                    if (seenJoints.TryGetValue(joint, out var conflictingBone))
                    {
                        diags.Add(new Diagnostic(
                            DiagnosticCodes.MappingOverrideConflict,
                            DiagnosticSeverity.Error,
                            $"Canonical joint '{joint}' cannot be both overridden to '{conflictingBone}' and listed in 'absent'.",
                            joint));
                        hasError = true;
                        continue;
                    }

                    if (absentSet.Add(joint))
                    {
                        absent.Add(joint);
                    }
                }
            }

            if (hasError)
            {
                return null;
            }

            return new BoneMappingOverride
            {
                SchemaVersion = schemaVersion,
                Name = name,
                CaseSensitive = caseSensitive,
                Overrides = overrides,
                AbsentJoints = absent,
            };
        }
        catch (JsonException ex)
        {
            diags.Add(new Diagnostic(
                DiagnosticCodes.MappingOverrideMalformedJson,
                DiagnosticSeverity.Error,
                $"Bone-mapping override JSON could not be parsed: {ex.Message}"));
            return null;
        }
    }
}
