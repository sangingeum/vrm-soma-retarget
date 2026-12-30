# Custom Skeleton Mapping (`VrmSomaRetarget.Custom`)

`VrmSomaRetarget.Custom` enables retargeting from **arbitrary non-VRM skeletons** (stylized
characters, proprietary game rigs, partial/limb-omitted rigs, or bespoke DCC hierarchies) into the
canonical humanoid model (`VrmSomaRetarget.Canonical.Skeleton` and `Pose`) via a user-authored,
versioned JSON mapping.

## 1. JSON Mapping Schema (`custom-skeleton-mapping/1`)

Mappings serialize deterministically with AOT/IL2CPP-safe `Utf8JsonWriter` / `JsonDocument` (zero
reflection):

```json
{
  "schemaVersion": "custom-skeleton-mapping/1",
  "name": "SyntheticStylizedBipedPartial",
  "unitScale": 1,
  "coordinateSpace": "RightHandedYUpZForward",
  "caseSensitive": false,
  "normalizeRestPose": true,
  "restPoseThresholdDegrees": 10,
  "bones": {
    "pelvis_root": "hips",
    "torso_low": "spine",
    "torso_mid": "chest",
    "neck_base": "neck",
    "cranium": "head",
    "l_clavicle": "leftShoulder",
    "l_bicep": "leftUpperArm",
    "l_forearm": "leftLowerArm",
    "r_clavicle": "rightShoulder",
    "r_bicep": "rightUpperArm",
    "r_forearm": "rightLowerArm",
    "r_wrist": "rightHand",
    "l_thigh": "leftUpperLeg",
    "l_shin": "leftLowerLeg",
    "l_ankle": "leftFoot",
    "r_thigh": "rightUpperLeg",
    "r_shin": "rightLowerLeg",
    "r_ankle": "rightFoot"
  },
  "explicitlyAbsent": [
    "upperChest",
    "leftHand",
    "leftToes",
    "rightToes"
  ]
}
```

| Field | Type | Default | Description |
| --- | --- | --- | --- |
| `schemaVersion` | `string` (required) | `"custom-skeleton-mapping/1"` | Must equal `CustomSkeletonMapping.CurrentSchemaVersion`. Any other value fails with `CUSTOM_UNSUPPORTED_SCHEMA_VERSION`. |
| `name` | `string` | `"CustomSkeleton"` | Human-readable profile name. |
| `unitScale` | `number` (`> 0`) | `1.0` | Multiplier converting source positions to metres (`0.01` for centimetres). |
| `coordinateSpace` | `string` | `"RightHandedYUpZForward"` | One of `RightHandedYUpZForward`, `RightHandedYUpNegZForward` (`Ry(180°)` at roots), or `LeftHandedYUpZForward` (Unity-style X-mirror conjugation). |
| `caseSensitive` | `boolean` | `false` | Whether source bone names are matched case-sensitively (`Ordinal`) or case-insensitively (`OrdinalIgnoreCase`). |
| `normalizeRestPose` | `boolean` | `true` | Automatically normalizes upper/lower arm and leg rest orientations exceeding `restPoseThresholdDegrees` into canonical T-pose (`CUSTOM_REST_POSE_NORMALIZED`). |
| `restPoseThresholdDegrees` | `number` (`>= 0`) | `10.0` | Threshold in degrees above which limb T-pose normalization triggers. |
| `bones` | `object` (`sourceBone -> canonicalJoint`) | `{}` | Maps source bone names to canonical humanoid joints. Accepts VRM 1.0 camelCase (`"leftUpperArm"`, via `HumanoidMapping`) or `HumanoidJoint` PascalCase (`"LeftUpperArm"`). |
| `explicitlyAbsent` | `string[]` | `[]` | Canonical joints intentionally absent from this rig. Allows partial skeletons to pass required-joint validation (`CUSTOM_EXPLICITLY_ABSENT_BONE`, `Info`), except `hips` which is always required as the canonical root. |

## 2. Validation Rules (`CustomSkeletonMapping.Validate`)

Validating a mapping against a `CustomSkeletonInput` checks:

1. **Schema & numeric parameters:** `schemaVersion`, positive finite `unitScale`, and non-negative finite `restPoseThresholdDegrees`.
2. **Every mapped source bone exists:** Any key in `bones` absent from the skeleton emits `CUSTOM_MAPPED_BONE_NOT_FOUND` (`Error`) and is recorded in `MissingSourceBones`.
3. **No duplicate targets or conflicts:** Two source bones targeting the same `HumanoidJoint`, or a joint present in both `bones` and `explicitlyAbsent`, emits `CUSTOM_DUPLICATE_JOINT_MAPPING` (`Error`).
4. **Required canonical coverage:** Every joint in `CustomSkeletonMapping.RequiredJoints` (15 standard humanoid joints) must be either mapped or listed in `explicitlyAbsent`; otherwise `CUSTOM_MISSING_REQUIRED_BONE` (`Error`) is emitted. `Hips` cannot be declared absent.
5. **Unmapped structural bones preserved:** Any bone in `CustomSkeletonInput.Bones` omitted from `bones` (such as `rig_origin` or `torso_helper`) is listed in `UnmappedSourceBones` and retained in the internal hierarchy so its rest and live transforms compose cleanly into descendant canonical joints.

## 3. Usage Example

```csharp
using VrmSomaRetarget.Custom;
using VrmSomaRetarget.Vrm;

var mapping = CustomSkeletonMapping.ReadFile(
    "fixtures/custom/synthetic-stylized-biped.mapping.json", out var mapDiags)!;
var clip = CustomSkeletonClip.FromJson(
    File.ReadAllText("fixtures/custom/synthetic-stylized-biped.clip.json"), out var clipDiags)!;

var rig = CustomSkeletonAdapter.BuildRig(clip.Skeleton, mapping);
if (!rig.IsValid)
{
    foreach (var d in rig.Diagnostics)
        Console.Error.WriteLine(d);
    return;
}

var vrm = VrmAdapter.ReadFile("fixtures/humanis-default/humanis-default.vrm").Skeleton!;
var transferred = CustomSkeletonAdapter.RetargetClip(rig, clip, vrm, out var clipDiagnostics);
```

## 4. Synthetic Fixture

[`fixtures/custom/synthetic-stylized-biped.mapping.json`](../fixtures/custom/synthetic-stylized-biped.mapping.json)
and [`fixtures/custom/synthetic-stylized-biped.clip.json`](../fixtures/custom/synthetic-stylized-biped.clip.json)
are 100% synthetic non-VRM fixtures authored in-repo under Apache-2.0 (see
[`fixtures/custom/README.md`](../fixtures/custom/README.md)). They deliberately include two
unmapped intermediate nodes (`rig_origin`, `torso_helper`) and omit `LeftHand`, `UpperChest`, and
toes to exercise partial-humanoid validation and retargeting end to end.

## 5. Manual Bone-Mapping Override (`VrmSomaRetarget.Mapping.BoneMappingOverride`)

When an existing VRM 1.0 / 0.x, Mixamo, BVH, or custom mapping has a renamed bone, a missing
binding, or an intentionally absent joint (or when recovering from a wrong automatic mapping),
apply a versioned **`BoneMappingOverride`** (`"schemaVersion": "bone-mapping-override/1"`) on top
of the built-in adapter without rewriting the source asset:

```json
{
  "schemaVersion": "bone-mapping-override/1",
  "name": "FixRenamedLeftArm",
  "caseSensitive": false,
  "overrides": {
    "Custom_Arm_L": "leftUpperArm",
    "AddedNeck": "neck"
  },
  "absent": [
    "leftHand"
  ]
}
```

- **Three recovery actions (`BoneMappingOverrideAction`):**
  - **Replace** — redirects a canonical joint from its automatic bone to a different bone (automatically releasing any wrong automatic claim another joint held on that bone).
  - **Add** — binds an unmapped required or optional canonical joint to a bone name.
  - **MarkAbsent** — marks a canonical joint intentionally absent (removes any automatic mapping and allows partial rigs to pass required-joint validation; `Hips` cannot be marked absent).
- **Diagnostics:** Every applied override emits `MAPPING_OVERRIDE_APPLIED` (`Info`). Nonexistent bones (`MAPPING_OVERRIDE_BONE_NOT_FOUND`), duplicate/conflicting bindings or absent `Hips` (`MAPPING_OVERRIDE_CONFLICT`), unknown canonical joint names (`MAPPING_OVERRIDE_UNKNOWN_JOINT`), bad schema versions (`MAPPING_OVERRIDE_UNSUPPORTED_SCHEMA_VERSION`), and malformed JSON (`MAPPING_OVERRIDE_MALFORMED_JSON`) are rejected cleanly with `Error` diagnostics.
- **Adapter entry points:**
  - **VRM 1.0 / 0.x:** `VrmAdapter.ReadFile(path, override)` / `VrmAdapter.Read(bytes, override, name)`
  - **Mixamo:** `MixamoAdapter.BuildRig(input, override)`
  - **BVH:** `BvhReader.ToCanonical(doc, new BvhConvertOptions { MappingOverride = override })`
  - **Custom:** `CustomSkeletonMapping.WithOverride(override, out diags, skeleton)` / `CustomSkeletonAdapter.BuildRig(skeleton, mapping, override)`

## 6. Automatic Bone Mapping (`AutoBoneMapper`)

When onboarding an unfamiliar skeleton, `AutoBoneMapper.Infer(skeleton, options)` (or
`InferFromBvh` / `InferFromMixamo`) automatically infers a `CustomSkeletonMapping` together with
per-joint confidences, evidence sources (`NameExact`, `NameHeuristic`, `HierarchyAndRestPose`,
`Combined`), and honest diagnostics:

- **Name normalization & synonyms:** Strips namespaces (`mixamorig:`, `Armature:`) and common DCC
  prefixes (`Bip01`, `Bip001`, `DEF-`, `ORG-`, `J_Bip_`, `CC_Base_`, `SK_`, `bn_`), extracts
  standalone left/right tokens, handles VRM 1.0 / 0.x, Mixamo, SOMA/Kimodo (`Spine1`/`Spine2`/`Chest`,
  `LeftLeg`/`LeftShin`), and common synonyms (`thigh`/`upleg`, `calf`/`shin`, `forearm`/`lowerarm`,
  `hand`/`wrist`, `clavicle`, `pelvis`, `cranium`, and all 30 finger bones) while ignoring leaf end
  markers (`*_End`, `*Nub`, `*4`).
- **Hierarchy & rest-pose cues:** Identifies the pelvis branching root (`>= 2` downward leg subtrees
  + upward trunk), symmetric leg chains vs lateral arm chains, trunk spine/chest/neck/head order,
  centimetre vs metre unit scale, and mirrored left/right X-axis handedness
  (`AUTO_MAP_MIRRORED_HANDEDNESS`).
- **Honest failure over silent guessing:** Competing candidates within `AmbiguityMargin` (`0.08`)
  are left unmapped with `AUTO_MAP_AMBIGUOUS_JOINT`; weak matches below `MinimumConfidence` (`0.50`)
  emit `AUTO_MAP_LOW_CONFIDENCE`; uninferred required joints emit `AUTO_MAP_MISSING_REQUIRED_JOINT`.
- **Recovery via manual override:** Inspect `result.Matches` / `result.Mapping.ToJson()` (or
  `result.ToOverride()`), then pass a `BoneMappingOverride` to `result.WithManualOverride(...)`
  before calling `CustomSkeletonAdapter.BuildRig`.

```csharp
using VrmSomaRetarget.Custom;
using VrmSomaRetarget.Mapping;

var inferred = AutoBoneMapper.Infer(customSkeleton);
var fixedMapping = inferred.WithManualOverride(
    new BoneMappingOverride { AbsentJoints = new[] { HumanoidJoint.LeftHand } },
    out var ovDiags,
    customSkeleton);
var rig = CustomSkeletonAdapter.BuildRig(customSkeleton, fixedMapping);
```


