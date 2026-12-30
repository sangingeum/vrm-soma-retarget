# Troubleshooting and Diagnostic Code Reference

`VrmSomaRetarget` reports file, rig, producer, and retarget issues as structured `Diagnostic`
(single-frame) or `ClipDiagnostic` (clip-deduplicated) values with stable string codes in
`VrmSomaRetarget.Canonical.DiagnosticCodes`.

This guide catalogues **all 83 diagnostic codes**, explains the most common consumer failure modes
and fixes, and states the library's known limits.

## 1. Common Failure Modes and Fixes

### 1.1 Avatar Fails to Load (`VrmModel.IsValid == false`)

- **Symptom:** `VrmAdapter.ReadFile(path)` returns `IsValid == false` and `Skeleton == null`.
- **Inspect:** Print every entry in `model.Diagnostics` where `Severity == DiagnosticSeverity.Error`.
- **Common causes & fixes:**
  - `GLB_INVALID_CONTAINER` / `GLTF_MALFORMED`: the file is truncated, not a GLB binary, or has
    malformed glTF JSON (wrong types, cycles, or invalid node indices). Re-export the VRM or verify
    the file with a glTF validator.
  - `VRM_MISSING_EXTENSION`: the file is a plain `.glb` without `VRMC_vrm` (VRM 1.0) or `VRM`
    (VRM 0.x). Pass a VRM humanoid avatar, not a raw mesh GLB.
  - `VRM_MISSING_REQUIRED_BONE`: one of the mandatory humanoid bones (`hips`, `spine`, `head`,
    upper/lower arms, hands, upper/lower legs, feet) is missing from `humanBones`.
  - `VRM_HANDEDNESS` or `VRM_FORWARD_AXIS`: the rig has a mirrored basis (negative determinant) or
    faces the wrong axis (toes are not ahead of ankles in `+Z`). Check the avatar's export axes
    (VRM 1.0 must face `+Z`; VRM 0.x must face `-Z` in-file so `VrmAdapter` can apply `Ry(180°)`).

### 1.2 Retarget Looks Twisted, Inverted, or Stuck in T-Pose

- **Symptom:** A Kimodo NPZ or custom SOMA pose produces bent-double limbs or a warning
  `SOMA_TPOSE_CONVENTION_SUSPECTED`.
- **Cause:** Mixing up `SomaRotationConvention.Absolute` (`W_m`, used by MotionBricks / SOMA-X)
  and `SomaRotationConvention.TposeRelative` (`Δ`, rest = identity, used by Kimodo
  `global_rot_mats`).
- **Fix:** Pass the matching `SomaRotationConvention` to `SomaAdapter.Decode` or `new SomaClip(...)`
  (or use `--convention tpose` / `--convention absolute` in `tools/retarget-cli`). When using
  `KimodoNpzReader` or `SomaMotionBricksDecoder`, the reader sets the format's convention
  automatically.
- **Check A-pose avatars:** If the source avatar is authored in an A-pose instead of a T-pose,
  `VrmAdapter` automatically normalizes limbs resting more than `10°` from canonical T-pose and
  emits `VRM_REST_POSE_NORMALIZED` (warning). That warning is informational and expected on
  non-T-pose avatars.

### 1.3 Fingers Stay Flat at T-Pose Rest

- **Symptom:** Body motion transfers cleanly, but all 30 VRM finger bones remain rigid/flat.
- **Cause:** Standard SOMA-30 has **no articulated finger chains** — only two end markers per hand
  (`LeftHandThumbEnd`, `LeftHandMiddleEnd`, `RightHandThumbEnd`, `RightHandMiddleEnd`).
- **Fix:**
  - If your source is a **77-joint Kimodo NPZ**, pass `kimodo.Clip77!` to
    `TransferClip.Transfer(kimodo.Clip77!, vrm)` (or pass `--soma77` to `retarget-cli`) to drive
    all 30 VRM finger bones natively.
  - If your source is **SOMA-30** (MotionBricks, `SourceClip`, or a 30-joint `SomaClip`), call
    `TransferClip.TransferExpanded(clip, vrm)` (or `Soma77Adapter.ExpandClip(clip)` / `--soma77`)
    to fill Kimodo's Apache-2.0 relaxed-hands template (`relaxed_hands_rest_pose.npy`), curling
    all 30 VRM finger bones naturally instead of leaving flat T-pose hands.

### 1.4 Feet Slide or Dip Through the Floor

- **Symptom:** Planted feet drift horizontally or drop below `y = 0` after retargeting onto a
  taller/shorter avatar.
- **Cause:** Pure FK retargeting (`TransferClip.Transfer(clip, vrm)`) scales only root motion by
  hip-height ratio and preserves exact joint rotations — it does not lock feet to the ground.
- **Fix:**
  - For walking/locomotion clips with clear stance intervals, opt into foot-contact IK:
    `TransferClip.Transfer(clip, vrm, new ContactIkOptions())`.
  - For treadmill / in-place clips where the root stays horizontally fixed, set
    `new ContactIkOptions { InPlace = true }` (optionally supplying `GroundVelocity`).
  - For clips where full foot-contact IK over-constrains seated or acrobatic motion, enable the
    independent sole-plane floor clamp alone:
    `new ContactIkOptions { Enable = false, FloorClamp = true }`.
  - Always quantify the trade-off with `SourceRelativeMetrics.Evaluate(...)` before adopting IK on
    a new clip (see [`docs/validation/foot-contact.md`](validation/foot-contact.md)).

### 1.5 Non-Finite Values (`NaN` / `Infinity`) or `VrmaExporter` Throwing `ArgumentException`

- **Symptom:** `RETARGET_NON_FINITE_POSE`, `SOMA_NON_FINITE_POSE`, `SOMA_MOTION_NON_FINITE`,
  `KIMODO_NON_FINITE`, or `ArgumentException` thrown by `VrmaExporter.Export`.
- **Cause:** A pose or producer tensor contains `NaN`, `±Infinity`, or a zero-length quaternion /
  degenerate 6D rotation column.
- **Fix:** Check `decoded.IsValid` and `result.Diagnostics` before exporting. `RetargetCore` and
  `SomaAdapter` fall back to the rest pose and emit an error diagnostic; `VrmaExporter.Export`
  refuses non-finite samples with `ArgumentException` rather than writing corrupt GLB accessors.

### 1.6 `.vrma` Readback Fails (`VRMA_UNSUPPORTED_INTERPOLATION`, `VRMA_MISSING_EXTENSION`)

- **Symptom:** `VrmaReader.Read` returns `IsValid == false`.
- **Cause:** The file is missing `extensions.VRMC_vrm_animation`, has invalid GLB/accessor data,
  or uses an unknown glTF animation interpolation mode outside `LINEAR`, `STEP`, and `CUBICSPLINE`.
- **Fix:** Verify the file with `tools/gltf-validate` (Khronos glTF Validator) and ensure all
  animation samplers use standard glTF 2.0 interpolation (`LINEAR`, `STEP`, or `CUBICSPLINE`).

### 1.7 Real-Time Runtime Diagnostics (`RuntimeDiagnosticsCollector`)

- **Symptom:** Missing bones on a Unity rig, corrupt frames during live playback, silent retargeting
  warnings, or planted feet sinking through the floor.
- **Inspect:** Attach a `RuntimeDiagnosticsCollector` (or `UnityDiagnosticsSink.CreateUnityLogCollector()`
  in Unity) to `CharacterRetargetProfile.Diagnostics`, `RuntimeClipCrossfader.Diagnostics`, or
  `SomaClipPlayerBehaviour.Diagnostics`.
- **The four runtime cases:**
  - **Missing bone (`RUNTIME_MISSING_BONE`):** Emitted once at bind time (`HumanoidBoneBinding` /
    `CharacterRetargetProfile.ValidateSkeleton`) — `Error` for any of the 15 required VRM humanoid
    bones, `Warning` for optional bones. Check the avatar's `Animator` humanoid bone mapping or
    custom resolver.
  - **Invalid pose (`RUNTIME_INVALID_POSE`):** Emitted as `Error` when `TryWriteFrom`,
    `TryWriteInterpolated`, `TryValidate`, `RuntimeClipPlayer.Sample(..., diagnostics)`, or
    `HumanoidBoneBinding.Apply(..., diagnostics)` sees `NaN`/`Infinity` or a zero-length
    quaternion. The invalid pose is **rejected** and the previous valid pose in the buffer / rig
    is preserved unchanged.
  - **Retargeting warning (library codes such as `SOMA_TPOSE_CONVENTION_SUSPECTED`,
    `SOMA_DEGENERATE_6D`, `RETARGET_DROPPED_JOINT`, `RETARGET_NON_POSITIVE_HIP_HEIGHT`):**
    Forwarded automatically when registering or playing a clip on a profile or crossfader with an
    attached collector.
  - **Contact failure (`RUNTIME_CONTACT_FAILURE`):** Emitted as `Warning` when a planted foot/toe
    violates `ContactTolerances` (default penetration `< -0.03 m` or elevation `> 0.02 m`), or
    when any foot sole penetrates below `-0.03 m` during sampling. Enable `ContactIkOptions`
    (`FloorClamp = true` or `Enable = true`) on `CharacterRetargetConfig` to resolve floor sinks.

## 2. Complete `DiagnosticCodes` Catalogue (60 Codes)

Every constant in `VrmSomaRetarget.Canonical.DiagnosticCodes`, grouped by subsystem:

### 2.1 GLB Container and VRM Adapter (15 codes)

| Constant | Code string | Typical severity | Meaning and remedy |
| --- | --- | --- | --- |
| `InvalidGlb` | `GLB_INVALID_CONTAINER` | Error | Byte stream is not a valid GLB 2.0 container (bad magic/version/chunk header, truncated buffer, or invalid UTF-8 JSON chunk). Re-export or check file integrity. |
| `MalformedGltf` | `GLTF_MALFORMED` | Error | glTF JSON violates structural expectations (non-object root, wrong property types, out-of-range accessor/node indices, self-links, multi-parent nodes, or node cycles). Fix the source glTF/VRM exporter. |
| `MissingVrmExtension` | `VRM_MISSING_EXTENSION` | Error | Neither `extensions.VRMC_vrm` (VRM 1.0) nor `extensions.VRM` (VRM 0.x) is present. Supply a VRM avatar, not a plain mesh GLB. |
| `MissingRequiredBone` | `VRM_MISSING_REQUIRED_BONE` | Error | A required humanoid bone (`hips`, `spine`, `head`, arms, hands, legs, feet) is absent from `humanBones`. Complete the avatar's humanoid bone mapping. |
| `MissingOptionalBone` | `VRM_MISSING_OPTIONAL_BONE` | Info / Warning | An optional humanoid bone (e.g., `upperChest`, `neck`, `jaw`, eyes, shoulders, toes, or fingers) is absent. Normal on sparse rigs; retargeting folds or drops accordingly. |
| `UnknownBoneName` | `VRM_UNKNOWN_BONE_NAME` | Warning | An entry in `humanBones` uses an unrecognized VRM 1.0 / 0.x bone key and is ignored. Check for typos in custom VRM metadata. |
| `BoneNotInNodeTree` | `VRM_BONE_NOT_IN_NODE_TREE` | Error / Warning | A mapped humanoid bone references a missing, non-integer, or disconnected glTF node index. Repair the VRM humanoid bone table. |
| `NonPositiveScale` | `VRM_NON_POSITIVE_SCALE` | Error | A node along a humanoid bone's parent chain has zero or negative scale. Bake positive unit scales in the authoring tool before exporting VRM. |
| `NonUniformScale` | `VRM_NON_UNIFORM_SCALE` | Warning | A node along a humanoid chain carries non-uniform scale; composed as-is, which can skew rest rotations. Prefer uniform scale `(1, 1, 1)`. |
| `Handedness` | `VRM_HANDEDNESS` | Error | A bone's rest rotation matrix has determinant `<= 0` (left-handed / mirrored). Fix mirrored transforms in the VRM source asset. |
| `ForwardAxis` | `VRM_FORWARD_AXIS` | Error | Avatar does not face canonical `+Z` after version handling (toes are not ahead of ankles in `+Z`). Re-export facing `+Z` (VRM 1.0) or `-Z` (VRM 0.x). |
| `MatrixNode` | `VRM_MATRIX_NODE` | Info / Warning | A glTF node uses a `4x4` `matrix` instead of TRS (`translation`/`rotation`/`scale`); decomposed to TRS where possible. Informational unless paired with scale warnings. |
| `Vrm0LocalRotation` | `VRM0_LOCAL_ROTATION` | Warning | A VRM 0.x humanoid bone carries a non-identity local rotation (VRM 0.x spec expects identity bone locals). Handled via world rest transforms; check rest pose if unexpected. |
| `Vrm0LocalScale` | `VRM0_LOCAL_SCALE` | Warning | A VRM 0.x humanoid bone carries non-unit local scale (VRM 0.x spec expects unit scale). Bake scales in the source model if proportions look off. |
| `RestPoseNormalized` | `VRM_REST_POSE_NORMALIZED` | Warning | A limb segment (upper arm, forearm, thigh, or shin) rested more than `10°` (`VrmAdapter.RestPoseThresholdDegrees`) from canonical T-pose and was automatically rotated into T-pose. Expected on A-pose avatars. |

### 2.2 VRMA Reader and Exporter (5 codes)

| Constant | Code string | Typical severity | Meaning and remedy |
| --- | --- | --- | --- |
| `MissingVrmaExtension` | `VRMA_MISSING_EXTENSION` | Error | File lacks `extensions.VRMC_vrm_animation`. Ensure you pass a `.vrma` clip to `VrmaReader`. |
| `VrmaEyeBone` | `VRMA_EYE_BONE` | Warning | The `.vrma` maps `leftEye`/`rightEye` in `humanBones`; per VRM Animation 1.0, eye bones are driven by LookAt rather than humanoid animation channels. |
| `VrmaChannelIgnored` | `VRMA_CHANNEL_IGNORED` | Info / Warning | An animation channel targets a non-humanoid node, an unsupported property (such as `scale` or translation on a non-`hips` bone), or an unmapped bone and was ignored. |
| `VrmaUnsupportedInterpolation` | `VRMA_UNSUPPORTED_INTERPOLATION` | Error | A `.vrma` sampler specifies an interpolation mode other than `LINEAR`, `STEP`, or `CUBICSPLINE`. Re-export using standard glTF 2.0 interpolation. |
| `VrmaExport` | `VRMA_EXPORT` | Info / Warning | Reserved code for VRMA export diagnostics (invalid runtime arguments to `VrmaExporter.Export` throw `ArgumentException`). |

### 2.3 SOMA Adapter (4 codes)

| Constant | Code string | Typical severity | Meaning and remedy |
| --- | --- | --- | --- |
| `Degenerate6D` | `SOMA_DEGENERATE_6D` | Warning | A 6D rotation pair had near-zero length (`<= 1e-8`) or collinear columns during Gram-Schmidt orthonormalization; fell back to identity rotation. Check the upstream motion generator output. |
| `FeatureFrameSize` | `SOMA_FEATURE_FRAME_SIZE` | Error | Reserved diagnostic code for unexpected SOMA feature-frame slice sizes (`SomaFeatureFrame.LocalPosesLength = 267`, etc.; direct constructors throw `ArgumentException`). |
| `SomaNonFinitePose` | `SOMA_NON_FINITE_POSE` | Error | Input `SomaPose` or `Soma77Pose` contains `NaN` or `Infinity` in positions or rotations; decoder returned the SOMA rest pose. Sanitize upstream frames before decoding. |
| `TposeConventionSuspected` | `SOMA_TPOSE_CONVENTION_SUSPECTED` | Warning | All 30 input rotations are near identity under `SomaRotationConvention.Absolute`, which usually means `TposeRelative` data (such as Kimodo `global_rot_mats`) was decoded as `Absolute`. Switch to `SomaRotationConvention.TposeRelative`. |

### 2.4 NumPy Archives and Motion Producers (11 codes)

| Constant | Code string | Typical severity | Meaning and remedy |
| --- | --- | --- | --- |
| `NpzInvalidArchive` | `NPZ_INVALID_ARCHIVE` | Error | Input bytes are not a readable ZIP / `.npz` archive. Verify the file path and that the file is not a Git LFS pointer stub. |
| `NpzUnreadableArray` | `NPZ_UNREADABLE_ARRAY` | Error | One `.npy` entry inside the `.npz` has an unsupported dtype, bad header, or exceeds `NpyArray.MaxElements` (`16,777,216`). Supported dtypes are float32/float64, int32/int64, and bool (C-contiguous). |
| `SomaMotionNonFinite` | `SOMA_MOTION_NON_FINITE` | Error | A MotionBricks `pred_global_motions` row (or guide pose) contains `NaN`/`Infinity`; decode aborted with `Clip == null`. |
| `SomaMotionTrimEmpty` | `SOMA_MOTION_TRIM_EMPTY` | Error | After trimming `BoundaryFrames` (default `3`) from each end of `4 * pred_num_tokens` rows, zero frames remain. Supply more tokens or lower `SomaMotionBricksDecodeOptions.BoundaryFrames`. |
| `SomaContactClamped` | `SOMA_CONTACT_CLAMPED` | Warning | Raw MotionBricks contact confidences fell outside `[0, 1]` and were clamped to `[0, 1]` (matching the MotionBricks engine kernel). Informational; expected on raw ONNX outputs. |
| `KimodoMissingArray` | `KIMODO_MISSING_ARRAY` | Error | A required array (`global_rot_mats` or `posed_joints`) is absent from the Kimodo `.npz`. Check the exporter version and archive keys (`NpzArchive.Names`). |
| `KimodoArrayShape` | `KIMODO_ARRAY_SHAPE` | Error | A Kimodo array has unexpected rank, frame count mismatch, or wrong inner dimensions (expected `[T, J, 3, 3]` for rotations, `[T, J, 3]` for positions). |
| `KimodoJointLayout` | `KIMODO_JOINT_LAYOUT` | Error | Joint count `J` is neither `77` (`somaskel77`) nor `30` (SOMA-30). |
| `KimodoContactsUnsupported` | `KIMODO_CONTACTS_UNSUPPORTED` | Warning | `foot_contacts` has a column count other than `4` or `6` (or mismatched frame count) and was ignored; transfer proceeds without producer contact labels. |
| `KimodoNonFinite` | `KIMODO_NON_FINITE` | Error | Kimodo rotation matrices or joint positions contain `NaN`/`Infinity`; read aborted with `Clip == null`. |
| `KimodoRotationNotOrthonormal` | `KIMODO_ROTATION_NOT_ORTHONORMAL` | Warning | One or more `3x3` matrices in `global_rot_mats` deviated from orthonormality beyond tolerance; normalized when converting to quaternions. |

### 2.5 Retarget Core (10 codes)

| Constant | Code string | Typical severity | Meaning and remedy |
| --- | --- | --- | --- |
| `DroppedJoint` | `RETARGET_DROPPED_JOINT` | Info | A leaf source joint (such as `Jaw`, `LeftToes`, or hand end markers on a finger-less rig) has no counterpart on the target skeleton and was dropped. Expected on sparse rigs. |
| `FoldedJoint` | `RETARGET_FOLDED_JOINT` | Info | A chain joint (such as SOMA `Spine2` on a VRM without `upperChest`, or `Neck1`/`Neck2` without `neck`) was composed into its mapped descendant so no rotation is lost. |
| `InterpolatedJoint` | `RETARGET_INTERPOLATED_JOINT` | Info | A target-only chain joint (such as SOMA `Neck2` when converting VRM → SOMA) was synthesized by half-slerping the mapped descendant rotation (`QuaternionMath.SlerpHalf`). |
| `TargetOnlyJointAtRest` | `RETARGET_TARGET_ONLY_JOINT_AT_REST` | Info | A joint present on the target but absent from the source (e.g., VRM eyes or unmapped bones) kept its rest rotation. |
| `NonFinitePose` | `RETARGET_NON_FINITE_POSE` | Error | Source `Pose` contains a non-finite rotation or root translation; target rest pose returned with `RootScale = 0`. |
| `NonPositiveHipHeight` | `RETARGET_NON_POSITIVE_HIP_HEIGHT` | Error | Either the source or target skeleton has a non-positive or non-finite rest `HipHeight`; rotations are computed normally, root sits at target rest, and `RootScale = 0` (never `NaN`/`Infinity`). |
| `HandContactOutOfReach` | `RETARGET_HAND_CONTACT_OUT_OF_REACH` | Warning | A `HandContactTarget` lay beyond the arm's clamped reach (`maxReach + ReachToleranceMetres`) or closer than `minReach - ReachToleranceMetres`; `HandContactSolver` clamped the hand to reachable distance along the shoulder-to-target axis without altering bone lengths. Move the target closer, enable `HandContactOptions.ShoulderAllowanceDegrees`, or accept the clamped reach. |
| `TwoHandSpanUnreachable` | `RETARGET_TWO_HAND_SPAN_UNREACHABLE` | Warning | A `TwoHandConstraint` could not satisfy its required `SpanMetres` within `SpanToleranceMetres` after solving both arms (typically because the required span exceeds the avatar's wingspan or one target is beyond arm reach). Reduce `SpanMetres`, bring the grasp center closer to the chest, or enable `ShoulderAllowanceDegrees`. |
| `JointLimitClamped` | `RETARGET_JOINT_LIMIT_CLAMPED` | Warning | A joint's canonical rest-relative rotation exceeded its configured anatomical limit by more than `JointLimitOptions.DiagnosticToleranceDegrees` (default `0.5°`); `JointLimitSolver` clamped it back into range. Inspect the source motion or adjust per-joint limits via `JointLimitOptions.Overrides` if stylized over-rotation is intentional. |
| `CollisionPenetrationResidual` | `RETARGET_COLLISION_PENETRATION_RESIDUAL` | Warning | Body–environment penetration exceeded `CollisionAwarenessOptions.DiagnosticToleranceMetres` (default `3 mm`) after bounded resolution (`MaxRootCorrectionMetres` / `MaxLimbCorrectionMetres` / `MaxIterations`). Move the obstacle further away, raise correction caps if larger displacement is acceptable, or enable `ResolveRoot` / `ResolveArms` / `ResolveLegs`. |

### 2.6 Runtime Playback Diagnostics (3 codes)

| Constant | Code string | Typical severity | Meaning and remedy |
| --- | --- | --- | --- |
| `RuntimeMissingBone` | `RUNTIME_MISSING_BONE` | Error (required) / Warning (optional) | A canonical skeleton bone is absent on a runtime profile or resolved to `null` on a Unity rig (`HumanoidBoneBinding` / `CharacterRetargetProfile.ValidateSkeleton`). Reported once per missing bone. Fix the Avatar humanoid bone map or accept fallback if the bone is optional. |
| `RuntimeInvalidPose` | `RUNTIME_INVALID_POSE` | Error | A runtime sample, root translation, sample time, or quaternion is non-finite (`NaN`/`Infinity`) or zero-length (`LengthSquared < 1e-12`). The invalid pose is rejected and not written to `RuntimePoseBuffer` or applied to Unity transforms. Sanitize the source clip or pose producer. |
| `RuntimeContactFailure` | `RUNTIME_CONTACT_FAILURE` | Warning | A planted foot/toe joint exceeded `ContactTolerances` (`PenetrationTolerance = 0.03 m` or `HeightTolerance = 0.02 m`), or a foot sole penetrated below `-PenetrationTolerance` at runtime. Enable `ContactIkOptions` (`FloorClamp = true` or `Enable = true`) or adjust `ContactTolerances` on `RuntimeClipCrossfader`. |

### 2.7 Mixamo Adapter (6 codes)

| Constant | Code string | Typical severity | Meaning and remedy |
| --- | --- | --- | --- |
| `MixamoMissingRequiredBone` | `MIXAMO_MISSING_REQUIRED_BONE` | Error | One of the 15 mandatory humanoid bones (`Hips`, `Spine`, `Head`, upper/lower arms, hands, upper/lower legs, feet) is missing from `MixamoSkeletonInput.Bones`. Supply a complete Mixamo humanoid hierarchy. |
| `MixamoMissingOptionalBone` | `MIXAMO_MISSING_OPTIONAL_BONE` | Info | An optional humanoid bone (`Chest`/`Spine1`, `UpperChest`/`Spine2`, `Neck`, shoulders, toes, `Jaw`, eyes) is absent from the Mixamo rig. Expected for `Jaw`, `LeftEye`, and `RightEye` on standard Mixamo rigs. |
| `MixamoUnknownBone` | `MIXAMO_UNKNOWN_BONE` | Info | A bone name is neither one of the 52 mapped Mixamo humanoid bones nor one of the 13 recognized end markers (`HeadTop_End`, `*Toe_End`, `*Hand*4`); retained as an intermediate structural node so descendant transforms stay intact. |
| `MixamoInvalidHierarchy` | `MIXAMO_INVALID_HIERARCHY` | Error | Invalid unit scale, threshold, duplicate bone name, missing parent, parent cycle, non-finite rest transform, mapped bone outside the `Hips` subtree, or non-positive rest hip height. Fix the input hierarchy or `UnitScale`. |
| `MixamoNonFinitePose` | `MIXAMO_NON_FINITE_POSE` | Error | A `MixamoPose` contains `NaN`/`Infinity` or a zero-length quaternion; `MixamoAdapter.DecodePose` returns the rig's rest pose. Sanitize upstream animation curves. |
| `MixamoRestPoseNormalized` | `MIXAMO_REST_POSE_NORMALIZED` | Warning | A Mixamo limb segment rested more than `RestPoseThresholdDegrees` (default `10°`) from canonical T-pose and was automatically normalized into T-pose (expected on A-pose Mixamo exports). |

### 2.8 BVH Reader (8 codes)

| Constant | Code string | Typical severity | Meaning and remedy |
| --- | --- | --- | --- |
| `BvhMalformed` | `BVH_MALFORMED` | Error | Invalid BVH structure: missing `HIERARCHY` / `ROOT` / `MOTION`, unbalanced braces, unknown channel name, non-positive `Frame Time`, mismatched column count, or truncated motion rows. Inspect the reported line number. |
| `BvhNonFiniteValue` | `BVH_NON_FINITE_VALUE` | Error | `NaN` or `±Infinity` encountered in a joint `OFFSET`, `Frame Time`, or `MOTION` channel row. Sanitize the source `.bvh` file. |
| `BvhFrameCountExceeded` | `BVH_FRAME_COUNT_EXCEEDED` | Error | Declared `Frames:` count exceeds `BvhReader.MaxFrameCount` (`1,000,000`). Rejected before frame-array allocation to prevent out-of-memory errors on malformed or untrusted inputs. Split very long captures or fix the `Frames:` header. |
| `BvhHierarchyDepthExceeded` | `BVH_HIERARCHY_DEPTH_EXCEEDED` | Error | Joint nesting depth exceeds `BvhReader.MaxHierarchyDepth` (`256`, where `ROOT` is depth 1). Enforced iteratively without recursion to prevent stack overflow on pathological inputs. |
| `BvhMissingRequiredBone` | `BVH_MISSING_REQUIRED_BONE` | Error | One of the 15 required humanoid bones could not be mapped from the BVH joint names. Supply `BvhConvertOptions.CustomBoneMap` or select the matching `BvhNamingConvention`. |
| `BvhMissingOptionalBone` | `BVH_MISSING_OPTIONAL_BONE` | Info | An optional humanoid body bone (`Chest`, `UpperChest`, `Neck`, shoulders, toes, `Jaw`, eyes) is absent from the BVH hierarchy. |
| `BvhUnmappedJoint` | `BVH_UNMAPPED_JOINT` | Info | A non-end-site BVH joint had no canonical mapping and is retained as a structural intermediate/auxiliary node. Provide a `CustomBoneMap` entry if it should drive a canonical joint. |
| `BvhRestPoseNormalized` | `BVH_REST_POSE_NORMALIZED` | Warning | A BVH limb segment rested more than `RestPoseThresholdDegrees` (default `10°`) from canonical T-pose and was automatically normalized into T-pose. |

### 2.9 Custom Skeleton Mapping (11 codes)

| Constant | Code string | Typical severity | Meaning and remedy |
| --- | --- | --- | --- |
| `CustomMalformedJson` | `CUSTOM_MALFORMED_JSON` | Error | Malformed JSON syntax, missing file, wrong property types, or invalid numeric values when parsing a `CustomSkeletonMapping`, `CustomSkeletonInput`, or `CustomSkeletonClip`. Inspect the reported field name and schema ([`docs/CUSTOM-SKELETON-MAPPING.md`](CUSTOM-SKELETON-MAPPING.md)). |
| `CustomUnsupportedSchemaVersion` | `CUSTOM_UNSUPPORTED_SCHEMA_VERSION` | Error | `schemaVersion` is missing or does not equal `"custom-skeleton-mapping/1"`. Update the mapping file to the current schema version. |
| `CustomUnknownJointName` | `CUSTOM_UNKNOWN_JOINT_NAME` | Error | A canonical joint target in `bones` or `explicitlyAbsent` is neither a VRM 1.0 bone name (`leftUpperArm`) nor a `HumanoidJoint` enum name (`LeftUpperArm`). Fix the spelling. |
| `CustomDuplicateJointMapping` | `CUSTOM_DUPLICATE_JOINT_MAPPING` | Error | Duplicate source bone key, two source bones mapped to the same canonical `HumanoidJoint`, or a joint listed in both `bones` and `explicitlyAbsent`. Keep a 1:1 mapping per canonical joint. |
| `CustomMappedBoneNotFound` | `CUSTOM_MAPPED_BONE_NOT_FOUND` | Error | A source bone name listed in `CustomSkeletonMapping.BoneToJoint` does not exist in `CustomSkeletonInput.Bones`. Verify spelling or check `CaseSensitive`. |
| `CustomMissingRequiredBone` | `CUSTOM_MISSING_REQUIRED_BONE` | Error | One of the 15 required humanoid joints is neither mapped nor listed in `ExplicitlyAbsentJoints` (or `Hips` is missing/declared absent, since `Hips` is always required as the canonical root). Map the bone or add non-`Hips` absent limbs to `ExplicitlyAbsentJoints`. |
| `CustomMissingOptionalBone` | `CUSTOM_MISSING_OPTIONAL_BONE` | Info | An optional body joint (`Chest`, `UpperChest`, `Neck`, `Jaw`, eyes, shoulders, toes) is absent from the custom mapping. |
| `CustomExplicitlyAbsentBone` | `CUSTOM_EXPLICITLY_ABSENT_BONE` | Info | A canonical joint was explicitly declared absent in `ExplicitlyAbsentJoints`; the partial rig remains valid and `RetargetCore` holds that joint at rest on full targets. |
| `CustomInvalidHierarchy` | `CUSTOM_INVALID_HIERARCHY` | Error | Invalid `UnitScale`, `RestPoseThresholdDegrees`, empty/duplicate bone names, missing parent, parent cycle, non-finite rest transform, mapped bone outside the `Hips` subtree, or non-positive rest hip height. |
| `CustomNonFinitePose` | `CUSTOM_NON_FINITE_POSE` | Error | A `CustomSkeletonPose` contains `NaN`/`±Infinity` or a zero-length quaternion; `CustomSkeletonAdapter.DecodePose` returns the rig's rest pose instead of crashing. |
| `CustomRestPoseNormalized` | `CUSTOM_REST_POSE_NORMALIZED` | Warning | A custom skeleton limb rested more than `RestPoseThresholdDegrees` (default `10°`) from canonical T-pose and was automatically normalized into T-pose. |

### 2.10 Manual Bone-Mapping Overrides (6 codes)

| Constant | Code string | Typical severity | Meaning and remedy |
| --- | --- | --- | --- |
| `MappingOverrideApplied` | `MAPPING_OVERRIDE_APPLIED` | Info | A manual `BoneMappingOverride` entry (`Replace`, `Add`, or `MarkAbsent`) was applied on top of a VRM, Mixamo, BVH, or custom mapping. Expected audit trace for every applied override. |
| `MappingOverrideBoneNotFound` | `MAPPING_OVERRIDE_BONE_NOT_FOUND` | Error | A bone name listed in `BoneMappingOverride.Overrides` does not exist in the skeleton's bone/node list. Check exact spelling or `CaseSensitive`. |
| `MappingOverrideConflict` | `MAPPING_OVERRIDE_CONFLICT` | Error | Duplicate override bone key, two override bones targeting the same canonical joint, a joint both overridden and marked absent, or `Hips` listed in `AbsentJoints`. Resolve the conflicting entries. |
| `MappingOverrideUnknownJoint` | `MAPPING_OVERRIDE_UNKNOWN_JOINT` | Error | A canonical joint name in `overrides` or `absent` is neither a VRM 1.0 bone name nor a valid `HumanoidJoint` enum value. Fix the joint spelling. |
| `MappingOverrideMalformedJson` | `MAPPING_OVERRIDE_MALFORMED_JSON` | Error | Malformed JSON syntax, missing file, or invalid field types when reading a `BoneMappingOverride` file (`docs/CUSTOM-SKELETON-MAPPING.md` §5). |
| `MappingOverrideUnsupportedSchemaVersion` | `MAPPING_OVERRIDE_UNSUPPORTED_SCHEMA_VERSION` | Error | `schemaVersion` is missing or does not equal `"bone-mapping-override/1"`. Update the override JSON to the supported schema version. |

### 2.11 Automatic Bone-Mapping Inference (4 codes)

| Constant | Code string | Typical severity | Meaning and remedy |
| --- | --- | --- | --- |
| `AutoMapAmbiguousJoint` | `AUTO_MAP_AMBIGUOUS_JOINT` | Warning | Two or more candidate bones scored within `AutoBoneMappingOptions.AmbiguityMargin` (default `0.08`) for a canonical joint; left unmapped rather than guessing silently. Inspect the reported candidates and resolve via `BoneMappingOverride`. |
| `AutoMapLowConfidence` | `AUTO_MAP_LOW_CONFIDENCE` | Warning | The best candidate bone for a canonical joint scored below `AutoBoneMappingOptions.MinimumConfidence` (default `0.50`); left unmapped. Assign manually via `BoneMappingOverride` or adjust `MinimumConfidence`. |
| `AutoMapMissingRequiredJoint` | `AUTO_MAP_MISSING_REQUIRED_JOINT` | Warning | One of the 15 required humanoid joints could not be inferred automatically. Supply a `BoneMappingOverride` (assigning the bone or marking non-`Hips` absent limbs via `AbsentJoints`) before calling `CustomSkeletonAdapter.BuildRig`. |
| `AutoMapMirroredHandedness` | `AUTO_MAP_MIRRORED_HANDEDNESS` | Info | Side-named bones consistently place Left on `-X` and Right on `+X`; `AutoBoneMapper` selected `CustomCoordinateSpace.LeftHandedYUpZForward` and adjusted geometric side inference accordingly. |

## 3. Known Limits (1.0 Scope)

- **SOMA-30 has no articulated fingers:** SOMA-30 provides only two end markers per hand. Use
  `TransferClip.TransferExpanded` / `Soma77Adapter.ExpandClip` for Kimodo's constant relaxed-hand
  pose template, or feed native 77-joint Kimodo clips (`KimodoNpzResult.Clip77`) for full finger
  motion. The relaxed-hand template gives natural curled hands, not dynamic grasping or finger
  gestures.
- **Hand contact IK is kinematic only (host owns object physics):** `HandContactSolver` places
  `LeftHand` / `RightHand` onto caller-supplied `HandContactTarget` positions/orientations with
  analytic two-bone arm IK (and optional clavicle allowance); rigid-body prop dynamics, grasp
  finger collision, and object physics remain the host engine's responsibility.
- **No facial expressions or eye gaze in `.vrma`:** Per VRM Animation 1.0, `VrmaExporter` omits
  eye bones (`leftEye`/`rightEye`) from the exported hierarchy and does not author blendshape /
  expression tracks.
- **Round-trips are quantified, not lossless:** Moving VRM → SOMA-30 → VRM loses finger
  articulation and VRM-only extra bones; always assert against `ValidationBars` /
  `SourceRelativeBars` rather than bitwise pose equality.
- **No built-in cloth or physics solver:** `VrmSomaRetarget.Collision` provides the bone-local
  collision profile schema and rest-pose geometric fitter, not a runtime cloth simulation.
