# BVH Reader (`VrmSomaRetarget.Bvh`)

`VrmSomaRetarget.Bvh` parses **BioVision Hierarchy (`.bvh`)** motion-capture files (`HIERARCHY` +
`MOTION`) and converts them into the canonical humanoid model (`BvhCanonicalClip` carrying a
canonical `Skeleton` and sign-continuous `Pose` sequence) so they transfer onto any VRM 1.0,
VRM 0.x, or SOMA target via `BvhReader.RetargetTo` or `RetargetCore`.

## 1. Angle, Rest-Pose, and Unit Conventions

1. **Euler angles (degrees, intrinsic channel order):** BVH rotation channels (`Xrotation`,
   `Yrotation`, `Zrotation`) are in **degrees** and compose as **intrinsic** rotations in the exact
   order listed on each joint's `CHANNELS` line (e.g. `Zrotation Yrotation Xrotation` computes
   `R_z(z) · R_y(y) · R_x(x)`; exposed directly via `BvhReader.ComposeEulerDegrees`).
2. **Rest pose & T-pose normalization:** Every BVH joint has identity local rest rotation and a
   parent-local `OFFSET` vector. When `BvhConvertOptions.NormalizeRestPose` is `true` (default),
   any limb segment resting more than `RestPoseThresholdDegrees` (default `10.0°`) away from
   canonical T-pose is normalized into T-pose with a `BVH_REST_POSE_NORMALIZED` warning.
3. **Units (`UnitScale`):** When `BvhConvertOptions.UnitScale` is `null` (default), `ToCanonical`
   auto-detects centimetres (`0.01f`) if the raw rest hip height exceeds `10` units and metres
   (`1.0f`) otherwise. Pass an explicit `UnitScale` to override.
4. **Root & coordinate conventions:** Per the BVH spec, a joint's `Xposition`/`Yposition`/`Zposition`
   channels supply its full local translation for that frame (defaulting to rest `OFFSET` on joints
   without translation channels). Intervening unmapped joints (such as a `ROOT Root` wrapper above
   `JOINT Hips`) are composed cleanly in full-hierarchy FK. Optional `ReverseZForward` (`Ry(180°)`),
   `MirrorX` (`diag(-1, 1, 1)`), and `LockHorizontalRoot` (in-place mode) handle export variations.

## 2. Joint-Name Conventions (`BvhNamingConvention`)

- **`BvhNamingConvention.Auto` (default):** Automatically selects `Soma` when `LeftShin`/`RightShin`
  or `Neck1`/`Neck2` is present without `LeftUpLeg`; otherwise selects `Standard`.
- **`BvhNamingConvention.Standard`:** Accepts Mixamo (`mixamorig:*` and prefix variants), VRM 1.0
  bone names, and common CMU / MotionBuilder / Poser BVH aliases (`pelvis`, `abdomen`, `lowerback`,
  `thorax`, `lShldr`/`rShldr`, `lThigh`/`rThigh`, `lShin`/`rShin`, `LeftClavicle`, `LeftElbow`,
  etc.).
- **`BvhNamingConvention.Soma`:** Maps SOMA / Kimodo `somaskel77` hierarchies (`Spine1` → `Spine`,
  `Spine2` → `Chest`, `Chest` → `UpperChest`, `Neck1` → `Neck`, `Neck2` → `Neck2`, `LeftLeg` →
  `LeftUpperLeg`, `LeftShin` → `LeftLowerLeg`, plus 4-bone Kimodo fingers).
- **`CustomBoneMap`:** Optional case-insensitive per-joint override dictionary checked before
  built-in rules.
- **Unmapped joints:** Non-end-site joints without a mapping are reported honestly in
  `BvhCanonicalClip.UnmappedJoints` and as `BVH_UNMAPPED_JOINT` (`Info`) diagnostics, while staying
  in the FK tree as structural intermediate nodes.

## 3. Usage Example

```csharp
using VrmSomaRetarget.Bvh;
using VrmSomaRetarget.Vrm;

var canonical = BvhReader.ReadCanonicalFile("fixtures/bvh/synthetic-humanoid-walk.bvh");
var vrm = VrmAdapter.ReadFile("fixtures/humanis-default/humanis-default.vrm");

var poses = BvhReader.RetargetTo(canonical, vrm.Skeleton!, out var diagnostics);
```

## 4. Safety Limits

To protect callers from malformed or untrusted `.bvh` inputs, `BvhReader.Parse` uses an iterative
(non-recursive) hierarchy parser and enforces two documented caps before allocating frame buffers:

- **`BvhReader.MaxFrameCount` (`1,000,000`):** larger `Frames:` declarations return an invalid
  `BvhDocument` with `DiagnosticCodes.BvhFrameCountExceeded` (`BVH_FRAME_COUNT_EXCEEDED`) instead of
  throwing `OutOfMemoryException`.
- **`BvhReader.MaxHierarchyDepth` (`256`, `ROOT` = depth 1):** deeper joint hierarchies return an
  invalid `BvhDocument` with `DiagnosticCodes.BvhHierarchyDepthExceeded`
  (`BVH_HIERARCHY_DEPTH_EXCEEDED`) without growing the managed call stack.

## 5. Fixtures

- [`fixtures/bvh/synthetic-humanoid-walk.bvh`](../fixtures/bvh/synthetic-humanoid-walk.bvh) —
  synthetic 23-joint (72-channel, 3-frame, 30 Hz) humanoid BVH clip authored in-repo (Apache-2.0).
- [`fixtures/producers/kimodo-somaskel77-standard-tpose.bvh`](../fixtures/producers/kimodo-somaskel77-standard-tpose.bvh) —
  real Apache-2.0 78-joint (240-channel) Kimodo `somaskel77` BVH skeleton parsed and mapped end-to-end
  in `BvhReaderTests`.
