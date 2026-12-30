# Project Presentation & Acceptance Outline (`0.1.0` Milestone)

<!--
doc-type: guide
owner: maintainers
last-verified: 2026-12-31
related-code: README.md, docs/ARCHITECTURE.md, docs/validation/REPORT.md, docs/ROADMAP.md
-->

A ready-to-present **5–15 minute** walkthrough of `vrm-soma-retarget` for engineering reviews,
milestone acceptance, or downstream integration kickoffs. Pick the **Short (5 min)** or **Full
(15 min)** time budget per section.

---

## 1. Problem (0:30 – 1:30)

- **The ecosystem gap:** VRM (`1.0` and `0.x`) is the dominant open humanoid avatar format for
  interactive games and Unity applications, while NVIDIA's 2025–2026 motion stack (`SOMA-X`,
  `MotionBricks`, `Kimodo`, `ARDY`, `GEM-X`) standardized on the **SOMA** (`SOMA-30` /
  `somaskel77`) skeleton. Neither ecosystem ships a bridge to the other (NVIDIA's own SOMA
  Retargeter targets physical robots in Python/Warp, not VRM avatars in C#/Unity).
- **Why naive mapping fails:** Source and target rigs differ in rest pose (A-pose vs T-pose),
  handedness and forward axes (`VRM 0.x` `-Z` vs `VRM 1.0` `+Z` vs Unity left-handed), optional
  bones (`upperChest`, `Neck2`, 30 finger bones), and body proportions (`1.42 m` to `1.92 m`).
- **Why `.vrma`-only runtimes fail in games:** Serializing and parsing `.vrma` files at runtime
  adds I/O and allocation overhead and blocks real-time crossfading, blending, and live IK across
  dozens or hundreds of characters.

## 2. Solution (0:30 – 1:30)

- **Engine-independent C# library (`netstandard2.1` + `net10.0`, zero Unity dependency):**
  - Maps VRM `1.0`/`0.x`, SOMA `30`/`77`, MotionBricks, Kimodo NPZ, Mixamo, BVH, custom skeletons,
    and Unity Humanoid through one **Canonical Humanoid** intermediate model (`61` joint semantics).
  - Separates **storage/exchange** (`VrmaExporter` → `.vrma`) from **real-time playback**
    (`RuntimePoseBuffer` + `RuntimeClipPlayer` + `RuntimeClipCrossfader`, zero per-frame
    allocations).
  - Provides **seven strictly opt-in quality passes** (foot-contact IK + floor clamp +
    stabilization, hand-contact IK + two-hand coordination, joint limits, contact-safe motion
    smoothing, contact-aware blending, body orientation coordination, body–environment collision
    awareness) — bit-identical pure FK when disabled.
  - Ships a companion **UPM Unity package** (`com.sangingeum.vrm-soma-retarget`) with clean
    Runtime / Editor / optional UniVRM isolation and opt-in pure-C# Unity Job System sampling.

## 3. Architecture (1:00 – 2:30)

Walk through the five layers in [`docs/ARCHITECTURE.md`](ARCHITECTURE.md):

1. **Canonical Humanoid (`Canonical`, `Mapping`):** 61 `HumanoidJoint` semantics, immutable
   `Skeleton`, rest-normalized world-delta rotation math (`Δ = W_m Oᵀ`), portable
   `SimdQuaternionMath`, `81` structured `DiagnosticCodes`, and `BoneMappingOverride`.
2. **Producers & Source Adapters:** `VrmAdapter` (1.0/0.x), `SomaAdapter` (30), `Soma77Adapter`
   (77), `SomaMotionBricksDecoder`, `KimodoNpzReader`, `MixamoAdapter`, `BvhReader`,
   `CustomSkeletonAdapter`, and confidence-scored `AutoBoneMapper`.
3. **Retarget Core, Quality Passes & Export:** `RetargetCore`, `TransferClip`, `BatchRetargeter`,
   `SkeletonCache` / `RestPoseCache` / `PoseCache`, `AnimationCompressor` (`VSMC` v1),
   `RuntimePoseBuffer` / `RuntimeClipPlayer` / `RuntimeClipCrossfader`, the 7 opt-in quality
   passes, `ValidationMetrics` / `SourceRelativeMetrics`, and `VrmaExporter`.
4. **Unity Runtime (`unity/com.sangingeum.vrm-soma-retarget`):** `HumanoidBoneBinding`,
   `UnityHumanoidAdapter`, `UnityCharacterProfile`, `SomaClipPlayerBehaviour`,
   `UnityJobPoseSampler`, optional `UniVrmRetargetBridge`, and Editor tools.
5. **Tools & Validation:** `retarget-cli`, `benchmarks` (1–500 chars), `visual-clip-generator`,
   `demo-clip-checks`, `gltf-validate`, `three-vrm-check`, and `unity-visual-check`.

*Key talking point:* Upstream NVIDIA generators (`Kimodo`, `MotionBricks`, future `ARDY`/`GEM-X`)
plug in strictly as external **Motion Producers** — zero Python, PyTorch, or ONNX runtime
dependency ever enters the C# library or Unity player.

## 4. Demo Walkthrough (1:00 – 3:00)

Show the five 1080p→GIF three-up renders side-by-side (`Seed-san 1.58 m` | `humanis-default
1.70 m` | `Sakurada_Fumiriya 1.92 m`, VRM 1.0 & 0.x) from [`README.md`](../README.md):

1. **Walk (`91` f, `--contact-ik --soma77`):** Planted-foot drift `0.00 mm`, height error
   `0.50–0.53 mm`, passes all 4 foot-contact bars across all 7 fixtures, `0` Unity failures.
2. **Pose Puppet (`365` f, `--floor-clamp --soma77`):** Stand → floor sit → supine lie → recover →
   crane balance; sole depth `<= 0.30 mm`, `0` knee hyper-extension, clean Obi skirt drape.
3. **Moving Chair (`293` f, `--soma77`):** Natural pre-sit look-at-chair glances before both Chair
   A (`-76.7°`) and Chair B (`-71.0°`), distinct sits, `0` chair-leg collisions and `0` air
   failures across all 4 subjects.
4. **Parkour (`394` f, `--floor-clamp --soma77`):** Staggered duck under bar → sprint-lean run-up
   → kong-vault hand plant → high-tuck leg-clearing vault (`0` vault-box centreline hits on all
   three VRM characters, `0` leg hits on SOMA, `0` framing failures).
5. **Dynamic Showcase (`257` f, `--floor-clamp --soma77`):** 10 chained MotionBricks actions in one
   continuous clip (coil → hurdle jump → lunge → 180° pivot spin → hero kneel → curved sweep →
   angled bench sit) completing a full 360° heading tour with `0` prop collisions across all 4
   subjects and `0` Unity failures on `humanis-default`.

## 5. Technical Challenges & Solutions (0:45 – 2:30)

- **Rest-pose & coordinate mismatch across VRM 0.x/1.0, SOMA, Mixamo, BVH, and Unity:** Solved by
  normalizing every skeleton into one right-handed `+Y` up / `+Z` forward canonical T-pose frame
  and transferring world-space rest-normalized orientation deltas (`Δ_t = Δ_s`) with hip-height
  root scaling.
- **SOMA-30 flat hands:** Added `Soma77Adapter` (Kimodo's Apache-2.0 `relaxed_hands_rest_pose.npy`
  template fill plus native 77-joint Kimodo `Clip77` finger transfer), bringing all 30 VRM finger
  bones from `0°` to natural `6.3°–34.2°` curls.
- **Floor-clamp vs knee/thigh artifacts & parkour vault clipping:** Added the 6° thigh-direction
  guard in `FootContactSolver.FloorClamp` (fixing backward leg drift in `pose_puppet`) and
  re-authored `vault_plant` / `vault_apex` with `early = 0` so legs clear the `0.80 m` vault box
  with `0` hits across all three VRM rigs.
- **Multi-character CPU performance without premature GPU retargeting:** Measured hotspots first,
  then added `BatchRetargeter` (shared source decode), `RestPoseCache`, portable
  `SimdQuaternionMath`, zero-alloc `RuntimePoseBuffer`, `AnimationCompressor` (`14.96×` at
  `0.0995°`), and opt-in `UnityJobPoseSampler` — reaching **`1.26 ms` sequential / `0.82 ms`
  parallel per tick for 500 characters** (`0 B/f` sequential allocation).
- **Evidence-led discipline on cloth colliders:** Tested all six Obi skirt-cloth collision-geometry
  candidates under a ratified tiered guard, proved none passed every guard, and closed them
  honestly instead of relaxing pass bars.

## 6. Validation & Evidence (0:30 – 1:30)

Quote the verified numbers from [`docs/validation/REPORT.md`](validation/REPORT.md):

- **Frozen 1.0 API:** `149` public types, `13` namespaces, `81` `DiagnosticCodes`, dual-TFM
  `netstandard2.1` + `net10.0` parity enforced in CI.
- **Automated CI (5 jobs):** `688` `.NET` xUnit tests (`0` warnings), `25` Python unit tests,
  `6/6` Khronos `gltf-validate` (`0` errors/warnings), `6/6` `three-vrm-check` (`<= 2.49e-6 m`),
  external NuGet `.nupkg` smoke, Markdown link check, and `./tools/release-check.sh`.
- **Proportion proof:** 7 VRM fixtures (`1.42–1.92 m`), 42 cross-rig pairs (`<= 3.64e-5°`),
  28/28 IK-off source-relative rows passing `<= 6°`, and a committed 7-fixture golden dataset.

## 7. Limitations & Future Scope (0:30 – 1:00)

- **Honest limitations:** SOMA-30 has no animated fingers without a 77-joint source; kinematic
  only (no physics/cloth/weights in core); foot-contact IK is opt-in per clip; only Unity
  `6000.7.0f1` + UniVRM `0.131.4` + Mono is directly executed so far (IL2CPP & other `6000.x`
  versions expected-but-untested).
- **Deferred / moved (see [`docs/ROADMAP.md`](ROADMAP.md)):** Extra CLI ergonomics, batch CLI
  wrapper, and diagnostic report viewer deferred; GUI retargeting preview and interactive skeleton
  mapping editor moved to **Vivarium Character Studio**; host JSON profile persistence moved to
  **Vivarium Character Profile**.
- **NVIDIA watchlist ([`docs/research/nvidia-humanoid-works.md`](research/nvidia-humanoid-works.md)):**
  `Kimodo-SOMA-RP` + `MotionBricks` ready offline now; `ARDY` (streaming) and `GEM-X` (video mocap)
  tracked for 3–6 month producer-seam evaluation.

## 8. Vivarium Integration Path (0:30 – 1:30)

1. Install `unity/com.sangingeum.vrm-soma-retarget` via UPM and validate under the Vivarium Unity
   client's target scripting backend.
2. Bind Vivarium Character Profile records to `UnityCharacterProfile`, `CharacterRetargetConfig`,
   `CustomSkeletonMapping`, and `BoneMappingOverride`.
3. Author Vivarium's offline Animation Library in `somaskel77` (`Kimodo-SOMA-RP` + `MotionBricks`)
   and ship compact `CompressedClip` (`VSMC` v1) / `.vrma` clips.
4. Drive live crowds through `RuntimeClipCrossfader`, `UnityJobPoseSampler`, and
   `RuntimeDiagnosticsCollector`; cut `v1.0.0` once end-to-end host integration is confirmed.
