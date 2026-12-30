# Roadmap

<!--
doc-type: record
owner: maintainers
last-verified: 2026-12-31
related-code: Directory.Build.props, src/VrmSomaRetarget/, unity/com.sangingeum.vrm-soma-retarget/, docs/research/nvidia-humanoid-works.md
-->

> **Freeze status (`2026-12-31`):** Following final acceptance of the **`v0.1.0`** milestone
> ([`docs/validation/FINAL-REPORT.md`](validation/FINAL-REPORT.md)), this repository is **frozen**:
> no new features or architectural changes are planned. Maintenance is limited to critical bug
> fixes, documentation corrections, and dependency or security updates.

This roadmap records what is implemented in the **`0.1.0` milestone**, what was intentionally
deferred or scoped to downstream host applications, what remains before tagging `1.0.0`, and the
prioritized 6–12 month NVIDIA ecosystem watchlist.

---

## 1. Implemented (`0.1.0` Milestone Complete)

| Track | Shipped Capabilities | Verification & Reference |
| --- | --- | --- |
| **Release Hardening** | 1.0 API candidate surface (`149` types / `13` namespaces / `83` `DiagnosticCodes`), SemVer single-source `<Version>`, dual-TFM NuGet package (`netstandard2.1` + `net10.0`) with deterministic portable PDB paths, isolated external consumer smoke, 5-job CI pipeline, reproducible local Unity/ONNX runbook, architecture/API/troubleshooting docs, complete licence audit, Unity compatibility matrix, and 7-fixture golden regression dataset. | [`docs/API.md`](API.md), [`docs/RELEASING.md`](RELEASING.md), [`docs/REPRODUCIBLE-VALIDATION.md`](REPRODUCIBLE-VALIDATION.md), [`docs/LICENSES.md`](LICENSES.md), [`docs/UNITY-COMPATIBILITY.md`](UNITY-COMPATIBILITY.md) |
| **Unity Runtime Integration** | UPM package (`unity/com.sangingeum.vrm-soma-retarget`) with Runtime / Editor / optional UniVRM 1.0 (`versionDefines`) isolation; direct `SomaClip` / `Soma77Clip` / `CompressedClip` playback without `.vrma` files (`RuntimePoseBuffer`, `RuntimeClipPlayer`, pose blending, `RuntimeClipCrossfader`); per-character cached rest poses and settings (`CharacterRetargetProfile`, `CharacterRetargetConfig`, `UnityCharacterProfile`); severity-filtered live diagnostics (`RuntimeDiagnosticsCollector`). | [`unity/README.md`](../unity/README.md), [`docs/ARCHITECTURE.md`](ARCHITECTURE.md) |
| **Advanced Retargeting Quality** | Strictly opt-in deterministic passes: `FootContactSolver` (two-bone leg IK, in-place mode, sole-plane floor clamp, walk/run/landing `Stabilized` preset), `HandContactSolver` & `TwoHandConstraint` (two-bone arm IK, elbow pole, rigid-span two-hand carry), `JointLimitSolver` (21-joint swing-twist bounds), `MotionSmoother` (contact-safe low-pass filter), `ContactBlender` (onset/release ramps), `BodyOrientationCoordinator` (spine twist + pelvis/chest yaw), and `CollisionAwarenessSolver` (body vs plane/box/capsule obstacles). Obi cloth collision-geometry candidates formally evaluated and closed. | [`docs/MATH.md`](MATH.md) §§11.8–11.15, [`docs/validation/REPORT.md`](validation/REPORT.md) |
| **Universal Skeleton Support** | `VrmAdapter` (VRM 1.0 & 0.x), `SomaAdapter` (SOMA-30), `Soma77Adapter` (SOMA-77 + relaxed-hand expansion), `SomaMotionBricksDecoder`, `KimodoNpzReader`, `MixamoAdapter` (52 bones), `BvhReader` (arbitrary Euler orders, capped frame count and iterative depth-capped parser), `UnityHumanoidAdapter` (`HumanBodyBones` ↔ `HumanoidJoint`), `CustomSkeletonMapping` (`custom-skeleton-mapping/1`), `BoneMappingOverride` (`bone-mapping-override/1`), and confidence-scored `AutoBoneMapper`. | [`docs/MIXAMO.md`](MIXAMO.md), [`docs/BVH.md`](BVH.md), [`docs/CUSTOM-SKELETON-MAPPING.md`](CUSTOM-SKELETON-MAPPING.md), [`docs/validation/producers.md`](validation/producers.md) |
| **Scalability & Performance** | `BatchRetargeter` (shared source decode, rest-cache reuse, optional `Parallel.For`), portable `SimdQuaternionMath`, 1–500 character CPU scaling benchmarks (`1.44 µs/char-frame` batch; `0 B/f` sequential live tick; `0.82 ms` parallel live tick at `N=500`), `SkeletonCache` / `RestPoseCache` / `PoseCache`, opt-in pure-C# Unity Job System (`UnityJobPoseSampler`), and error-bounded `AnimationCompressor` (`VSMC` v1 binary, zero-alloc direct compressed playback). | [`docs/validation/benchmarks.md`](validation/benchmarks.md), [`docs/MATH.md`](MATH.md) §11.16 |
| **Demos & Ecosystem Research** | 5 rendered Unity `6000.7.0f1` 1080p demos (`walk`, `pose_puppet`, `moving_chair`, `parkour`, `dynamic`) with per-demo validation pages and NVIDIA humanoid ecosystem technical survey. | [`docs/DEMOS.md`](DEMOS.md), [`docs/validation/REPORT.md`](validation/REPORT.md), [`docs/research/nvidia-humanoid-works.md`](research/nvidia-humanoid-works.md) |

---

## 2. Deferred Items & Host-Application Boundaries

Several ecosystem tooling items were intentionally excluded from the core `vrm-soma-retarget`
library so the library stays small, engine-independent, and focused on retargeting semantics:

### Deferred (revisit only when downstream workflows require them)
- **Retarget CLI workflow extensions:** `tools/retarget-cli` already converts single MotionBricks
  `.npz`, Kimodo `.npz`, and keyframe `.json` clips into `.vrma` + JSON validation reports.
  Additional CLI conveniences (multi-avatar fan-out flags, interactive prompts, watch modes) are
  deferred.
- **Standalone animation batch conversion CLI tool:** Multi-character batch retargeting is already
  implemented in the core C# library (`BatchRetargeter`) and exercised at up to `500` characters in
  `tools/benchmarks/`. A dedicated standalone CLI wrapper for bulk directory conversion is deferred.
- **Standalone diagnostic report viewer:** Every pipeline operation emits structured `Diagnostic` /
  `ClipDiagnostic` entries (83 `DiagnosticCodes`), `retarget-cli` writes JSON reports, and Unity
  consumers receive live events via `RuntimeDiagnosticsCollector`. Building a separate standalone
  UI to browse diagnostic reports is deferred.

### Host Character Studio & Authoring Tools (outside this repository)
- **GUI retargeting preview:** An interactive 3D viewport with timeline scrubbing, camera controls,
  and live pose inspection belongs in a downstream host authoring studio rather than inside an
  engine-independent retargeting library.
- **Interactive skeleton mapping editor:** Visual authoring of source-to-target bone maps —
  inspecting source and target hierarchies, comparing rest poses, highlighting missing bones and
  bone orientations, and previewing retargeting live — belongs in host authoring tools, persisting
  directly to this library's `CustomSkeletonMapping` (`custom-skeleton-mapping/1`),
  `AutoBoneMapper`, and `BoneMappingOverride` (`bone-mapping-override/1`) APIs.

### Host Character Profile Persistence (outside this repository)
- **JSON-based host retarget profile persistence:** Combining a host character's avatar asset
  reference, custom skeleton mapping, bone-mapping overrides, collision profile, and
  `CharacterRetargetConfig` into one persisted character record belongs in the downstream host's
  character-profile schema rather than inventing a parallel host-specific profile format inside
  `vrm-soma-retarget`.

---

## 3. Path to `1.0.0` (Downstream Host Integration)

All library prerequisites are in place. Promoting the `0.1.0` 1.0 API candidate to `1.0.0` proceeds
in five bounded steps:

1. **Package installation:** Pin `com.sangingeum.vrm-soma-retarget` (UPM git URL or local package
   path) in a downstream Unity project and verify compilation under Unity `6000.x` + UniVRM
   (including IL2CPP if used for shipping builds — see
   [`docs/UNITY-COMPATIBILITY.md`](UNITY-COMPATIBILITY.md)).
2. **Character profile binding:** Map the host's character-profile data directly onto
   `UnityCharacterProfile`, `CharacterRetargetConfig`, `CustomSkeletonMapping`, and
   `BoneMappingOverride`, caching one profile per character archetype via `SkeletonCache` /
   `RestPoseCache`.
3. **Offline animation library authoring:** Generate motion assets offline using `Kimodo-SOMA-RP`
   (text/path-conditioned `somaskel77` clips with native finger motion) and `MotionBricks` (short
   pose-to-pose transitions), decode via `KimodoNpzReader` / `SomaMotionBricksDecoder`, and bake
   into `CompressedClip` (`VSMC` v1) or `.vrma` assets.
4. **Runtime playback & scheduling:** Drive character state transitions through
   `RuntimeClipPlayer` + `RuntimeClipCrossfader` (with `UnityJobPoseSampler` when scene character
   counts justify parallel Unity jobs), attach `RuntimeDiagnosticsCollector` to host telemetry, and
   enable opt-in passes (`FootContactSolver`, `HandContactSolver`, `TwoHandConstraint`,
   `CollisionAwarenessSolver`) only where an activity requires them.
5. **`v1.0.0` tag & optional NuGet.org publish:** After end-to-end downstream integration validates
   the 1.0 API candidate surface in a live scene, bump `<Version>` to `1.0.0`, run
   `./tools/release-check.sh`, tag `v1.0.0`, and publish the NuGet package per
   [`docs/RELEASING.md`](RELEASING.md).

---

## 4. Ecosystem Watchlist Summary (6–12 Months)

Full technical evaluation, licence matrix, and replace-vs-complement analysis live in
[`docs/research/nvidia-humanoid-works.md`](research/nvidia-humanoid-works.md). Every adopted
technology enters strictly as an external **Motion Producer** — `Canonical`, `RetargetCore`,
quality passes, compression, and the Unity Runtime remain untouched:

| Priority | Horizon | Technology | Planned Action |
| --- | --- | --- | --- |
| **P0 (Adopt Now)** | 0–3 months | **`nv-tlabs/kimodo`** (`Kimodo-SOMA-RP`) + **`NVlabs/motionbricks`** | Offline animation library authoring (`somaskel77` `.npz` / ONNX → `KimodoNpzReader` / `SomaMotionBricksDecoder` → `CompressedClip` / `.vrma`). Keep SMPL-X checkpoints and evaluation BVHs excluded. |
| **P1 (Watch)** | 3–6 months | **`nv-tlabs/ardy`** | Track ONNX/TensorRT export and lightweight text conditioning; top candidate if a downstream host later adds a real-time GPU streaming motion producer (`SomaPose` → `RuntimePoseBuffer`). |
| **P1 (Watch)** | 3–6 months | **`NVlabs/GEM-X`** | Audit third-party vision-backbone licences; evaluate monocular video-to-`somaskel77` `.bvh` capture for offline gesture authoring. |
| **P2 (Maintain)** | 6–12 months | **`NVlabs/SOMA-X`** | Track minor rest-pose / `somaskel77` spec revisions only (`SomaRestReference`); no Python runtime dependency. |
| **P3 (Out of Scope)** | 6–12+ months | **`ProtoMotions`**, **`BONES-SEED`**, **`soma-retargeter`**, **`GR00T-WholeBodyControl`**, **`IsaacLab`**, **`HOVER`** | Permanently out of scope unless a downstream host adopts GPU RL physics or purchases a commercial `BONES-SEED` licence. |
