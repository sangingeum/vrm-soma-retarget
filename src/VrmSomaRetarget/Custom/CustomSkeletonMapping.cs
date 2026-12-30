using System.Text;
using System.Text.Json;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Mapping;

namespace VrmSomaRetarget.Custom;

/// <summary>
/// User-authored mapping from an arbitrary skeleton's bone names to the canonical
/// <see cref="HumanoidJoint"/> vocabulary, with versioned AOT-safe JSON serialization and
/// validation against a <see cref="CustomSkeletonInput"/>.
/// </summary>
/// <remarks>
/// Reuses <see cref="HumanoidMapping"/> for canonical VRM 1.0 bone names without duplicating the
/// bone vocabulary. Required canonical joints not present on a partial/stylized rig may be listed
/// in <see cref="ExplicitlyAbsentJoints"/> (except <see cref="HumanoidJoint.Hips"/>, which is
/// always required as the canonical skeleton root).
/// </remarks>
public sealed class CustomSkeletonMapping
{
    /// <summary>Current JSON schema version string (<c>"custom-skeleton-mapping/1"</c>).</summary>
    public const string CurrentSchemaVersion = "custom-skeleton-mapping/1";

    /// <summary>Default limb rest-pose deviation threshold in degrees above which T-pose normalization triggers.</summary>
    public const float DefaultRestPoseThresholdDegrees = 10.0f;

    /// <summary>The 15 standard required humanoid joints (Hips, Spine, Head, 6 arm joints, 6 leg joints).</summary>
    public static IReadOnlyList<HumanoidJoint> RequiredJoints { get; } = new[]
    {
        HumanoidJoint.Hips,
        HumanoidJoint.Spine,
        HumanoidJoint.Head,
        HumanoidJoint.LeftUpperArm,
        HumanoidJoint.LeftLowerArm,
        HumanoidJoint.LeftHand,
        HumanoidJoint.RightUpperArm,
        HumanoidJoint.RightLowerArm,
        HumanoidJoint.RightHand,
        HumanoidJoint.LeftUpperLeg,
        HumanoidJoint.LeftLowerLeg,
        HumanoidJoint.LeftFoot,
        HumanoidJoint.RightUpperLeg,
        HumanoidJoint.RightLowerLeg,
        HumanoidJoint.RightFoot,
    };

    /// <summary>The 10 optional non-finger body joints (Chest, UpperChest, Neck, face, shoulders, toes).</summary>
    public static IReadOnlyList<HumanoidJoint> OptionalBodyJoints { get; } = new[]
    {
        HumanoidJoint.Chest,
        HumanoidJoint.UpperChest,
        HumanoidJoint.Neck,
        HumanoidJoint.Jaw,
        HumanoidJoint.LeftEye,
        HumanoidJoint.RightEye,
        HumanoidJoint.LeftShoulder,
        HumanoidJoint.RightShoulder,
        HumanoidJoint.LeftToes,
        HumanoidJoint.RightToes,
    };

    /// <summary>Schema version string. Must equal <see cref="CurrentSchemaVersion"/>.</summary>
    public string SchemaVersion { get; init; } = CurrentSchemaVersion;

    /// <summary>Human-readable name for this custom mapping profile.</summary>
    public string Name { get; init; } = "CustomSkeleton";

    /// <summary>Scale factor converting source skeleton positions to metres (e.g. <c>1.0</c> for metres, <c>0.01</c> for cm).</summary>
    public float UnitScale { get; init; } = 1.0f;

    /// <summary>Coordinate-system convention of the source skeleton. Default: <see cref="CustomCoordinateSpace.RightHandedYUpZForward"/>.</summary>
    public CustomCoordinateSpace CoordinateSpace { get; init; } = CustomCoordinateSpace.RightHandedYUpZForward;

    /// <summary>Whether source bone name lookup is case-sensitive. Default: <c>false</c> (ordinal case-insensitive).</summary>
    public bool CaseSensitive { get; init; }

    /// <summary>When <c>true</c> (default), limbs resting more than <see cref="RestPoseThresholdDegrees"/> from T-pose are normalized.</summary>
    public bool NormalizeRestPose { get; init; } = true;

    /// <summary>Deviation threshold in degrees above which limb T-pose normalization triggers. Default: <c>10.0</c>.</summary>
    public float RestPoseThresholdDegrees { get; init; } = DefaultRestPoseThresholdDegrees;

    /// <summary>User-supplied map from source skeleton bone names to canonical <see cref="HumanoidJoint"/> semantics.</summary>
    public IReadOnlyDictionary<string, HumanoidJoint> BoneToJoint { get; init; } =
        new Dictionary<string, HumanoidJoint>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Canonical joints the author explicitly declares absent on this rig (allowing partial
    /// skeletons without failing required-joint validation, except <see cref="HumanoidJoint.Hips"/>).
    /// </summary>
    public IReadOnlyCollection<HumanoidJoint> ExplicitlyAbsentJoints { get; init; } =
        Array.Empty<HumanoidJoint>();

    /// <summary>
    /// Parses a canonical joint name in either VRM 1.0 camelCase (<c>"leftUpperArm"</c>, via
    /// <see cref="HumanoidMapping.TryParseVrmBoneName"/>) or <see cref="HumanoidJoint"/> enum
    /// spelling (<c>"LeftUpperArm"</c>, case-insensitive).
    /// </summary>
    public static bool TryParseCanonicalJointName(string name, out HumanoidJoint joint)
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

        return Enum.TryParse<HumanoidJoint>(trimmed, ignoreCase: true, out joint) &&
            Enum.IsDefined(typeof(HumanoidJoint), joint);
    }

    /// <summary>
    /// Formats a <see cref="HumanoidJoint"/> using its canonical VRM 1.0 name via
    /// <see cref="HumanoidMapping.VrmBoneName"/> when in the VRM 1.0 vocabulary, or its enum name
    /// otherwise.
    /// </summary>
    public static string FormatCanonicalJointName(HumanoidJoint joint)
        => HumanoidMapping.IsVrmVocabulary(joint) ? HumanoidMapping.VrmBoneName(joint) : joint.ToString();

    /// <summary>
    /// Validates this mapping's settings, duplicate targets, required/absent joint coverage, and
    /// (when <paramref name="skeleton"/> is supplied) verifies that every mapped source bone exists
    /// in the skeleton.
    /// </summary>
    public CustomSkeletonValidationResult Validate(CustomSkeletonInput? skeleton = null)
        => CustomSkeletonAdapter.ValidateMapping(this, skeleton);

    /// <summary>
    /// Applies a manual <see cref="BoneMappingOverride"/> on top of this mapping (replacing, adding,
    /// or marking joints intentionally absent) and returns a new <see cref="CustomSkeletonMapping"/>
    /// together with override diagnostics. When <paramref name="skeleton"/> is provided, every
    /// overridden bone name is verified against <see cref="CustomSkeletonInput.Bones"/>.
    /// </summary>
    public CustomSkeletonMapping WithOverride(
        BoneMappingOverride mappingOverride,
        out IReadOnlyList<Diagnostic> diagnostics,
        CustomSkeletonInput? skeleton = null)
    {
        Guard.NotNull(mappingOverride);
        if (mappingOverride.IsEmpty)
        {
            diagnostics = Array.Empty<Diagnostic>();
            return this;
        }

        var baseJointToBone = new Dictionary<HumanoidJoint, string>();
        if (BoneToJoint is not null)
        {
            foreach (var kv in BoneToJoint)
            {
                if (!string.IsNullOrWhiteSpace(kv.Key))
                {
                    baseJointToBone[kv.Value] = kv.Key.Trim();
                }
            }
        }

        var availableBones = new List<string>();
        if (skeleton is not null && skeleton.Bones is not null)
        {
            for (var i = 0; i < skeleton.Bones.Count; i++)
            {
                var b = skeleton.Bones[i];
                if (b is not null && !string.IsNullOrWhiteSpace(b.Name))
                {
                    availableBones.Add(b.Name.Trim());
                }
            }
        }
        else
        {
            foreach (var kv in baseJointToBone)
            {
                availableBones.Add(kv.Value);
            }

            if (mappingOverride.Overrides is not null)
            {
                foreach (var kv in mappingOverride.Overrides)
                {
                    if (!string.IsNullOrWhiteSpace(kv.Key))
                    {
                        availableBones.Add(kv.Key.Trim());
                    }
                }
            }
        }

        var resolved = mappingOverride.Apply(baseJointToBone, availableBones, out var applied, out diagnostics);
        if (diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error))
        {
            return this;
        }

        var comparer = CaseSensitive ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;
        var updatedBoneToJoint = new Dictionary<string, HumanoidJoint>(resolved.Count, comparer);
        foreach (var kv in resolved)
        {
            updatedBoneToJoint[kv.Value] = kv.Key;
        }

        var updatedAbsent = new HashSet<HumanoidJoint>(ExplicitlyAbsentJoints ?? Array.Empty<HumanoidJoint>());
        for (var i = 0; i < applied.Count; i++)
        {
            var app = applied[i];
            if (app.Action == BoneMappingOverrideAction.MarkAbsent)
            {
                updatedAbsent.Add(app.Joint);
            }
            else
            {
                updatedAbsent.Remove(app.Joint);
            }
        }

        return new CustomSkeletonMapping
        {
            SchemaVersion = SchemaVersion,
            Name = Name,
            UnitScale = UnitScale,
            CoordinateSpace = CoordinateSpace,
            CaseSensitive = CaseSensitive,
            NormalizeRestPose = NormalizeRestPose,
            RestPoseThresholdDegrees = RestPoseThresholdDegrees,
            BoneToJoint = updatedBoneToJoint,
            ExplicitlyAbsentJoints = updatedAbsent.OrderBy(j => (int)j).ToArray(),
        };
    }

    /// <summary>Serializes this mapping to deterministic, human-readable versioned JSON (AOT/IL2CPP-safe).</summary>
    public string ToJson()
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteString("schemaVersion", string.IsNullOrWhiteSpace(SchemaVersion) ? CurrentSchemaVersion : SchemaVersion);
            writer.WriteString("name", string.IsNullOrWhiteSpace(Name) ? "CustomSkeleton" : Name);
            writer.WriteNumber("unitScale", UnitScale);
            writer.WriteString("coordinateSpace", CoordinateSpace.ToString());
            writer.WriteBoolean("caseSensitive", CaseSensitive);
            writer.WriteBoolean("normalizeRestPose", NormalizeRestPose);
            writer.WriteNumber("restPoseThresholdDegrees", RestPoseThresholdDegrees);

            writer.WritePropertyName("bones");
            writer.WriteStartObject();
            foreach (var kv in BoneToJoint.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                writer.WriteString(kv.Key, FormatCanonicalJointName(kv.Value));
            }

            writer.WriteEndObject();

            writer.WritePropertyName("explicitlyAbsent");
            writer.WriteStartArray();
            foreach (var joint in ExplicitlyAbsentJoints.Distinct().OrderBy(j => (int)j))
            {
                writer.WriteStringValue(FormatCanonicalJointName(joint));
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>Writes this mapping as JSON to <paramref name="path"/>.</summary>
    public void WriteFile(string path)
    {
        Guard.NotNull(path);
        File.WriteAllText(path, ToJson() + "\n", Encoding.UTF8);
    }

    /// <summary>Reads and parses a versioned <see cref="CustomSkeletonMapping"/> JSON file from disk.</summary>
    public static CustomSkeletonMapping? ReadFile(string path, out IReadOnlyList<Diagnostic> diagnostics)
    {
        Guard.NotNull(path);
        if (!File.Exists(path))
        {
            diagnostics = new[]
            {
                new Diagnostic(
                    DiagnosticCodes.CustomMalformedJson,
                    DiagnosticSeverity.Error,
                    $"Custom skeleton mapping file not found: '{path}'."),
            };
            return null;
        }

        return FromJson(File.ReadAllText(path, Encoding.UTF8), out diagnostics);
    }

    /// <summary>
    /// Parses a versioned <see cref="CustomSkeletonMapping"/> from JSON using AOT-safe
    /// <see cref="JsonDocument"/>. Returns <c>null</c> and populates <paramref name="diagnostics"/>
    /// on malformed JSON, unsupported schema version, unknown canonical joint names, or duplicate
    /// bone/joint bindings.
    /// </summary>
    public static CustomSkeletonMapping? FromJson(string json, out IReadOnlyList<Diagnostic> diagnostics)
    {
        var diags = new List<Diagnostic>();
        diagnostics = diags;
        if (string.IsNullOrWhiteSpace(json))
        {
            diags.Add(new Diagnostic(
                DiagnosticCodes.CustomMalformedJson,
                DiagnosticSeverity.Error,
                "Custom skeleton mapping JSON is null or empty."));
            return null;
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                diags.Add(new Diagnostic(
                    DiagnosticCodes.CustomMalformedJson,
                    DiagnosticSeverity.Error,
                    "Custom skeleton mapping JSON root must be an object."));
                return null;
            }

            if (!root.TryGetProperty("schemaVersion", out var versionEl) || versionEl.ValueKind != JsonValueKind.String)
            {
                diags.Add(new Diagnostic(
                    DiagnosticCodes.CustomUnsupportedSchemaVersion,
                    DiagnosticSeverity.Error,
                    $"Custom skeleton mapping JSON must declare string 'schemaVersion' equal to '{CurrentSchemaVersion}'."));
                return null;
            }

            var schemaVersion = versionEl.GetString() ?? string.Empty;
            if (!string.Equals(schemaVersion, CurrentSchemaVersion, StringComparison.Ordinal))
            {
                diags.Add(new Diagnostic(
                    DiagnosticCodes.CustomUnsupportedSchemaVersion,
                    DiagnosticSeverity.Error,
                    $"Unsupported custom skeleton mapping schemaVersion '{schemaVersion}'; expected '{CurrentSchemaVersion}'."));
                return null;
            }

            var name = root.TryGetProperty("name", out var nameEl) && nameEl.ValueKind == JsonValueKind.String
                ? nameEl.GetString() ?? "CustomSkeleton"
                : "CustomSkeleton";

            var unitScale = 1.0f;
            if (root.TryGetProperty("unitScale", out var scaleEl))
            {
                if (scaleEl.ValueKind != JsonValueKind.Number || !scaleEl.TryGetSingle(out unitScale) || !float.IsFinite(unitScale) || unitScale <= 0f)
                {
                    diags.Add(new Diagnostic(
                        DiagnosticCodes.CustomMalformedJson,
                        DiagnosticSeverity.Error,
                        "Custom skeleton mapping 'unitScale' must be a finite positive number."));
                    return null;
                }
            }

            var coordSpace = CustomCoordinateSpace.RightHandedYUpZForward;
            if (root.TryGetProperty("coordinateSpace", out var csEl))
            {
                if (csEl.ValueKind != JsonValueKind.String ||
                    !Enum.TryParse<CustomCoordinateSpace>(csEl.GetString(), ignoreCase: true, out coordSpace))
                {
                    diags.Add(new Diagnostic(
                        DiagnosticCodes.CustomMalformedJson,
                        DiagnosticSeverity.Error,
                        $"Unknown custom skeleton mapping coordinateSpace '{csEl}'."));
                    return null;
                }
            }

            var caseSensitive = false;
            if (root.TryGetProperty("caseSensitive", out var caseEl))
            {
                if (caseEl.ValueKind != JsonValueKind.True && caseEl.ValueKind != JsonValueKind.False)
                {
                    diags.Add(new Diagnostic(
                        DiagnosticCodes.CustomMalformedJson,
                        DiagnosticSeverity.Error,
                        "Custom skeleton mapping 'caseSensitive' must be a boolean."));
                    return null;
                }

                caseSensitive = caseEl.GetBoolean();
            }

            var normalizeRest = true;
            if (root.TryGetProperty("normalizeRestPose", out var normEl))
            {
                if (normEl.ValueKind != JsonValueKind.True && normEl.ValueKind != JsonValueKind.False)
                {
                    diags.Add(new Diagnostic(
                        DiagnosticCodes.CustomMalformedJson,
                        DiagnosticSeverity.Error,
                        "Custom skeleton mapping 'normalizeRestPose' must be a boolean."));
                    return null;
                }

                normalizeRest = normEl.GetBoolean();
            }

            var restThreshold = DefaultRestPoseThresholdDegrees;
            if (root.TryGetProperty("restPoseThresholdDegrees", out var threshEl))
            {
                if (threshEl.ValueKind != JsonValueKind.Number || !threshEl.TryGetSingle(out restThreshold) || !float.IsFinite(restThreshold) || restThreshold < 0f)
                {
                    diags.Add(new Diagnostic(
                        DiagnosticCodes.CustomMalformedJson,
                        DiagnosticSeverity.Error,
                        "Custom skeleton mapping 'restPoseThresholdDegrees' must be a finite number >= 0."));
                    return null;
                }
            }

            if (!root.TryGetProperty("bones", out var bonesEl) || bonesEl.ValueKind != JsonValueKind.Object)
            {
                diags.Add(new Diagnostic(
                    DiagnosticCodes.CustomMalformedJson,
                    DiagnosticSeverity.Error,
                    "Custom skeleton mapping JSON must contain a 'bones' object mapping source bone names to canonical joints."));
                return null;
            }

            var comparer = caseSensitive ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;
            var boneToJoint = new Dictionary<string, HumanoidJoint>(comparer);
            var seenJoints = new Dictionary<HumanoidJoint, string>();
            var hasError = false;

            foreach (var prop in bonesEl.EnumerateObject())
            {
                var boneName = prop.Name.Trim();
                if (string.IsNullOrEmpty(boneName))
                {
                    diags.Add(new Diagnostic(
                        DiagnosticCodes.CustomMalformedJson,
                        DiagnosticSeverity.Error,
                        "Custom skeleton mapping 'bones' contains an empty bone name."));
                    hasError = true;
                    continue;
                }

                if (prop.Value.ValueKind != JsonValueKind.String)
                {
                    diags.Add(new Diagnostic(
                        DiagnosticCodes.CustomMalformedJson,
                        DiagnosticSeverity.Error,
                        $"Custom skeleton mapping target for bone '{boneName}' must be a string."));
                    hasError = true;
                    continue;
                }

                var jointName = prop.Value.GetString() ?? string.Empty;
                if (!TryParseCanonicalJointName(jointName, out var joint))
                {
                    diags.Add(new Diagnostic(
                        DiagnosticCodes.CustomUnknownJointName,
                        DiagnosticSeverity.Error,
                        $"Unknown canonical humanoid joint name '{jointName}' for source bone '{boneName}'."));
                    hasError = true;
                    continue;
                }

                if (!boneToJoint.TryAdd(boneName, joint))
                {
                    diags.Add(new Diagnostic(
                        DiagnosticCodes.CustomDuplicateJointMapping,
                        DiagnosticSeverity.Error,
                        $"Duplicate source bone key '{boneName}' in custom skeleton mapping (caseSensitive={caseSensitive}).",
                        joint));
                    hasError = true;
                    continue;
                }

                if (!seenJoints.TryAdd(joint, boneName))
                {
                    diags.Add(new Diagnostic(
                        DiagnosticCodes.CustomDuplicateJointMapping,
                        DiagnosticSeverity.Error,
                        $"Multiple source bones ('{seenJoints[joint]}' and '{boneName}') map to canonical joint '{joint}'.",
                        joint));
                    hasError = true;
                }
            }

            var explicitlyAbsent = new List<HumanoidJoint>();
            var absentSet = new HashSet<HumanoidJoint>();
            if (root.TryGetProperty("explicitlyAbsent", out var absentEl) && absentEl.ValueKind != JsonValueKind.Null)
            {
                if (absentEl.ValueKind != JsonValueKind.Array)
                {
                    diags.Add(new Diagnostic(
                        DiagnosticCodes.CustomMalformedJson,
                        DiagnosticSeverity.Error,
                        "Custom skeleton mapping 'explicitlyAbsent' must be a JSON array of joint names."));
                    return null;
                }

                foreach (var entry in absentEl.EnumerateArray())
                {
                    if (entry.ValueKind != JsonValueKind.String)
                    {
                        diags.Add(new Diagnostic(
                            DiagnosticCodes.CustomMalformedJson,
                            DiagnosticSeverity.Error,
                            "Custom skeleton mapping 'explicitlyAbsent' entries must be strings."));
                        hasError = true;
                        continue;
                    }

                    var jointName = entry.GetString() ?? string.Empty;
                    if (!TryParseCanonicalJointName(jointName, out var joint))
                    {
                        diags.Add(new Diagnostic(
                            DiagnosticCodes.CustomUnknownJointName,
                            DiagnosticSeverity.Error,
                            $"Unknown canonical humanoid joint name '{jointName}' in 'explicitlyAbsent'."));
                        hasError = true;
                        continue;
                    }

                    if (absentSet.Add(joint))
                    {
                        explicitlyAbsent.Add(joint);
                    }
                }
            }

            if (hasError)
            {
                return null;
            }

            return new CustomSkeletonMapping
            {
                SchemaVersion = schemaVersion,
                Name = name,
                UnitScale = unitScale,
                CoordinateSpace = coordSpace,
                CaseSensitive = caseSensitive,
                NormalizeRestPose = normalizeRest,
                RestPoseThresholdDegrees = restThreshold,
                BoneToJoint = boneToJoint,
                ExplicitlyAbsentJoints = explicitlyAbsent,
            };
        }
        catch (JsonException ex)
        {
            diags.Add(new Diagnostic(
                DiagnosticCodes.CustomMalformedJson,
                DiagnosticSeverity.Error,
                $"Custom skeleton mapping JSON could not be parsed: {ex.Message}"));
            return null;
        }
    }
}
