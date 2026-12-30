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
