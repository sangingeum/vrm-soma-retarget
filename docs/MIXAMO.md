# Mixamo Source Adapter (`VrmSomaRetarget.Mixamo`)

`VrmSomaRetarget.Mixamo` converts **Mixamo humanoid skeletons, poses, and clips** into the
engine-independent canonical humanoid model (`VrmSomaRetarget.Canonical.Skeleton` and `Pose`) so
they transfer directly onto any VRM 1.0, VRM 0.x, or SOMA target through `RetargetCore`.

## 1. Beyond Bone Naming: Mixamo Conventions Handled

Mixamo exports differ from VRM and SOMA across six dimensions — a name-only lookup is not enough:

1. **Bone prefix variants (`MixamoMapping.NormalizeBoneName`):** Accepts canonical `mixamorig:*`
   (`mixamorig:Hips`), numbered namespaces (`mixamorig1:LeftArm`), underscore/stripped prefixes
   (`mixamorig_Spine2`, `mixamorigLeftHandPinky3`), generic namespace prefixes (`Armature:Hips`),
   and bare names (`LeftUpLeg`).
2. **Length units (`MixamoSkeletonInput.UnitScale`):** Standard Mixamo FBX assets use
   **centimetres** (`MixamoAdapter.CentimetresToMetres = 0.01f`, hips at `y ≈ 95–100 cm`),
   whereas glTF/Unity-imported rigs are often already in **metres** (`UnitScale = 1.0f`).
3. **Coordinate spaces (`MixamoCoordinateSpace`):**
   - `RightHandedYUpZForward` (default): standard Mixamo FBX / glTF (`+Y` up, `+Z` forward).
   - `RightHandedYUpNegZForward`: `+Y` up, `-Z` forward — applies `Ry(180°)` at root nodes so the
     canonical skeleton faces `+Z` (matching VRM 0.x handling).
   - `LeftHandedYUpZForward`: Unity left-handed `+Y` up, `+Z` forward — conjugates local positions
     and rotations by `diag(-1, 1, 1)` (`x -> -x`, `(qx, -qy, -qz, qw)`).
4. **Non-identity bone-local rest orientations (`+Y` along bone):** Mixamo joints orient each
   bone's local `+Y` axis along the bone toward its child (e.g. `Rz(-90°)` on left arm, `Rz(+90°)`
   on right arm, `Rz(180°)` on legs, `Rx(+90°)` on feet). `MixamoAdapter.BuildRig` preserves each
   bone's exact world rest orientation `O(b)` so `RetargetCore` transfers rest-normalized world
   deltas `Δ(b) = W_m(b) · O(b)ᵀ` without distortion.
5. **Non-T-pose rest normalization (`NormalizeRestPose = true`):** When a Mixamo rig was authored
   in an A-pose or with tilted limbs exceeding `RestPoseThresholdDegrees` (default `10.0°`),
   `BuildRig` rotates the limb rest local rotations into canonical T-pose (matching
   `VrmAdapter.RestPoseThresholdDegrees`) and emits `DiagnosticCodes.MixamoRestPoseNormalized`
   (`Warning`).
6. **Intermediate non-humanoid nodes & root-motion modes (`MixamoRootMotionMode`):**
   - Intervening non-humanoid nodes (such as an `Armature` parent above `Hips` or twist/roll helper
     bones like `LeftArmRoll`) are kept in the internal hierarchy and composed into the canonical
     joints in both rest and animated poses.
   - Root translation supports `HipsAbsolute` (full hips position in source units),
     `HipsDeltaFromRest` (offset added to rest hips), and `InPlace` (horizontal X/Z locked to rest
     hips while preserving vertical Y bob).

## 2. Bone Mapping Table (52 Mapped Joints + 13 Ignored End Markers)

| Mixamo bone (bare) | Canonical `HumanoidJoint` | Status |
| --- | --- | --- |
| `Hips`, `Spine`, `Head` | `Hips`, `Spine`, `Head` | Required |
| `Spine1`, `Spine2`, `Neck` | `Chest`, `UpperChest`, `Neck` | Optional |
| `LeftShoulder`, `RightShoulder` | `LeftShoulder`, `RightShoulder` | Optional |
| `LeftArm`, `LeftForeArm`, `LeftHand` | `LeftUpperArm`, `LeftLowerArm`, `LeftHand` | Required |
| `RightArm`, `RightForeArm`, `RightHand` | `RightUpperArm`, `RightLowerArm`, `RightHand` | Required |
| `LeftUpLeg`, `LeftLeg`, `LeftFoot` | `LeftUpperLeg`, `LeftLowerLeg`, `LeftFoot` | Required |
| `RightUpLeg`, `RightLeg`, `RightFoot` | `RightUpperLeg`, `RightLowerLeg`, `RightFoot` | Required |
| `LeftToeBase`, `RightToeBase` | `LeftToes`, `RightToes` | Optional |
| `{Left,Right}HandThumb{1,2,3}` | `{Left,Right}Thumb{Metacarpal,Proximal,Distal}` | Optional (6) |
| `{Left,Right}Hand{Index,Middle,Ring}{1,2,3}` | `{Left,Right}{Index,Middle,Ring}{Proximal,Intermediate,Distal}` | Optional (18) |
| `{Left,Right}HandPinky{1,2,3}` | `{Left,Right}Little{Proximal,Intermediate,Distal}` | Optional (6) |

- **Recognized leaf end markers (ignored cleanly without `MIXAMO_UNKNOWN_BONE`):**
  `HeadTop_End`, `LeftToe_End`, `RightToe_End`, and `{Left,Right}Hand{Thumb,Index,Middle,Ring,Pinky}4`
  (13 markers total, recorded in `MixamoRig.IgnoredEndMarkers`).
- **Absent VRM bones on standard Mixamo rigs (`Jaw`, `LeftEye`, `RightEye`):** Emitted as
  `MIXAMO_MISSING_OPTIONAL_BONE` (`Info`). When retargeting onto a VRM avatar, `RetargetCore` keeps
  those target-only joints at rest (`RETARGET_TARGET_ONLY_JOINT_AT_REST`).

## 3. Usage Example

```csharp
using VrmSomaRetarget.Mixamo;
using VrmSomaRetarget.Vrm;

var clip = MixamoClip.FromJson(File.ReadAllText("fixtures/mixamo/synthetic-mixamo-clip.json"));
var rig = MixamoAdapter.BuildRig(clip.Skeleton);
var vrm = VrmAdapter.ReadFile("fixtures/humanis-default/humanis-default.vrm");

var poses = MixamoAdapter.RetargetClip(rig, clip, vrm.Skeleton!, out var diagnostics);
```

## 4. Synthetic Fixture Note

No Mixamo-licensed asset is committed to this repository.
[`fixtures/mixamo/synthetic-mixamo-clip.json`](../fixtures/mixamo/synthetic-mixamo-clip.json) and
`MixamoAdapter.CreateDefaultSyntheticSkeleton(...)` are **100% synthetic** fixtures authored
in-repo under Apache-2.0 from the public Mixamo bone-naming and local-axis conventions (see
[`fixtures/mixamo/README.md`](../fixtures/mixamo/README.md)).
