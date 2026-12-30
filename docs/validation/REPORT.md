# Final Validation Report (`0.1.0` Milestone)

<!--
doc-type: record
owner: maintainers
last-verified: 2026-12-31
related-code: .github/workflows/ci.yml, tests/VrmSomaRetarget.Tests/, tools/demo-clip-checks/, tools/benchmarks/, tools/unity-visual-check/, docs/validation/
-->

This report summarizes the end-to-end validation evidence for the **`0.1.0` milestone** of
`vrm-soma-retarget`: automated CI layers, five rendered Unity 1080p demo scenarios, seven-fixture
proportion coverage, motion-producer decoders, batch retargeting and 1–500 character CPU scaling
benchmarks, and honest limitations.

---

## 1. Test Layers & Automated Verification Summary

| Validation Layer | Scope & Evidence | Measured Result | Where It Runs |
| --- | --- | --- | --- |
| **`.NET` Build & xUnit Suite** | `dotnet build -c Release` (`netstandard2.1` + `net10.0`, `TreatWarningsAsErrors`) + `dotnet test -c Release` across **80 test files**: API contract snapshot (`149` public types / `13` namespaces / `83` `DiagnosticCodes`), assembly version coherence, README Quick Start smoke, 42-pair cross-rig matrix, 7-fixture golden dataset, producers, Mixamo/BVH/Custom/Auto-mapping/Override adapters, reader robustness caps, all 7 opt-in quality passes, batch retargeting, caches, SIMD, animation compression, runtime playback/blending/crossfade/diagnostics, and demo prop checks. | **`0` warnings, `0` errors; `693` passed, `0` failed, `0` skipped** | CI (`build-and-test`) + local |
| **Export Validation (`gltf-validate` + `three-vrm-check`)** | Khronos glTF Validator (`tools/gltf-validate/validate.mjs`) + `@pixiv/three-vrm-animation` playback against `.expected.json` (`tools/three-vrm-check/check.mjs`) on all 6 committed `.vrma` files (`VisualCheckData` + `VisualCheckDataDemo`). | **`6/6` valid (`0` errors, `0` warnings); `6/6` played, worst joint error `2.49e-6 m`** (bar `<= 1e-5 m`) | CI (`validate-exports`) + local |
| **NuGet Packaging & External Consumer Smoke** | `dotnet pack src/VrmSomaRetarget -c Release` (dual-TFM `netstandard2.1` + `net10.0` + XML docs + README) + `./tools/nuget-smoke.sh` creating a fresh console app outside the repo referencing only the `.nupkg`. | **Pass** (dual-TFM pack + external compile/run verified) | CI (`pack-and-nuget-smoke`) + local |
| **Python MotionBricks Generator Tests** | `uv run --with pytest --with numpy pytest tools/motionbricks-demo/test_generate.py`: target token encoding, chaining, early hand-over, plan step schedules, vault clearance geometry, pre-sit look-at-chair gaze angles, and `dynamic` showcase levels. | **`25` passed, `0` failed** | CI (`python-tool-tests`) + local |
| **Docs & Release Hygiene** | `python3 tools/check-markdown-links.py`, `./tools/release-check.sh`, `./tools/unity-repro.sh --check-only`, `./tools/onnx-repro.sh --check-only`. | **All tracked relative links & anchors pass; SemVer + `CHANGELOG.md` + UPM version coherent; Unity/UniVRM pins verified** | CI (`docs-and-release-hygiene`) + local |
| **Unity `6000.7.0f1` Level-3 Harness & UPM Smokes** | `tools/unity-visual-check` (`UniVRM 0.131.4`, Mono, `OpenGLCore` / `llvmpipe`): `Harness.Run` (61 f, 3 characters), UPM package compile & runtime/crossfade/profile/diagnostics/Unity-Humanoid/Job-System headless smokes. | **`Harness.Run` exit `0` (`0` failures, `jointMaxDiffM <= 2.6e-6 m` vs `5 mm` bar, `poseMaxDeltaAngleDeg <= 3.4e-5°` vs `0.5°` bar); all UPM smokes pass** | Local ([`REPRODUCIBLE-VALIDATION.md`](../REPRODUCIBLE-VALIDATION.md)) |
| **Unity 1080p Sequence Renders (5 Demos + 4 Cloth Scenarios)** | 5 multi-character 1080p renders (`walk`, `pose_puppet`, `moving_chair`, `parkour`, `dynamic`) + 4 dedicated Obi cloth validation scenarios (`arms_crossing`, `hand_on_thigh`, `sit_on_floor`, `stand_up`). | **`0` magenta pixels, `0` stale collider sync reads, `4/4` cloth scenarios PASS (`0` failures), all 5 demo reports & GIFs committed** | Local ([`unity-visual.md`](unity-visual.md)) |
| **MotionBricks ONNX Inference Check** | `docs/validation/motionbricks_check.py` against pinned `mmm_v6_soma_fp32.onnx` (SHA-256 `856419dc...`). | **`0` non-finite values, `0` 6D degeneracies, round-trip `<= 3.59e-7 m` / `2.5e-5°`** | Local ([`motionbricks.md`](motionbricks.md)) |

---

## 2. Demo Scenarios Coverage (`walk`, `pose_puppet`, `moving_chair`, `parkour`, `dynamic`)

All five committed demos are retargeted onto three distinct character proportions (`Seed-san`
`1.580 m` VRM 1.0, `humanis-default` `1.703 m` VRM 1.0, `Sakurada_Fumiriya` `1.921 m` VRM 0.x)
with `--soma77` and rendered at 1080p in Unity `6000.7.0f1`:

| Demo | Frames (30 fps) | Source & Retarget Options | Geometric & Contact Highlights | Unity 1080p Sequence Summary (`magenta = 0` on all) | Record |
| --- | ---: | --- | --- | --- | --- |
| **`walk`** | `91` (`3.03 s`) | Procedural SOMA walk (`DemoClip.cs`), `--contact-ik --soma77`, Obi cloth | **7/7 fixtures pass all 4 foot-contact bars** (demo chars: drift `0.00 mm`, height `0.50–0.53 mm`, leg change `2.16–3.89°`, added jump `2.84–4.52°`). | **Exit `0` (`0` failures)**; `minMargin 0.0306..0.0455`; Obi `7 > 1 cm`, `0` arm overlaps, `158` skin inside (`0` free), stretch `1.55×`, `38.27 ms/f`. | [`walk.md`](walk.md) |
| **`pose_puppet`** | `365` (`12.17 s`) | MotionBricks (8 steps: stand → knees-up → floor sit → recline → lie → recover → crane balance), `--floor-clamp --soma77`, Obi cloth | Floor-clamp sole `<= 0.30 mm`, `0` knee hyper-ext; `4/4` pass `centreline` (`0`), `step boundary` (`80.4–87.6%`), `hips early` (`0`); `humanis` & `Sakurada` pass `air time` (`none`). | Exit `1` (`3` expected lying floor-dip entries, `25–31%` shallower than prior); `minMargin 0.1025..0.1252`; Obi `22` proxy (`0 > 1 cm`), `0` arm overlaps, `37` prop overlaps, stretch `3.57×`. | [`pose-puppet.md`](pose-puppet.md) |
| **`moving_chair`** | `293` (`9.77 s`) | MotionBricks (8 steps: look-at Chair A → sit A → stand → side-step → look-at Chair B → sit B), `--soma77` unclamped, Obi cloth | **All 4 subjects pass `centreline` (`0`), `air time` (`none`), and `step boundary` (`79.0–94.5%`)** (asserted in CI); pre-sit head gaze peaks at `-76.7°` / `+31.3°` (Chair A) and `-71.0°` / `+23.7°` (Chair B). | Exit `1` (`3` expected unclamped floor-dip entries); `minMargin 0.0742..0.0864`; worst prop margin `0.0945`; Obi prop overlaps `905` (`0.0103 m`), `0` skin `> 2 cm`, `40.03 ms/f`. | [`moving-chair.md`](moving-chair.md) |
| **`parkour`** | `394` (`13.13 s`) | MotionBricks (11 steps: walk → staggered duck under bar → sprint-lean run-up → kong vault → high-tuck clear → land → stand), `--floor-clamp --soma77`, VRM spring-bone skirt (`-vcDistance 6.2`) | **All 3 VRM characters pass `centreline` (`0` vault-box hits)** (asserted in CI); **0 leg hits on SOMA**; `SOMA hand on vault: PASS 6`; floor-clamp sole `<= 0.13 mm`, `0` knee hyper-ext; air ratio `2.88–3.29×`. | Exit `1` (`2` deep-duck floor dips + `12` far-prop entries; **`0` character framing failures**); `minMargin 0.0350..0.1788`; VRM spring skirt `116.17°`. | [`parkour.md`](parkour.md) |
| **`dynamic`** | `257` (`8.57 s`) | MotionBricks (10 steps: approach → coil crouch → hurdle tuck jump → lunge catch → 180° pivot spin → hero kneel → curved sweep → angled bench sit), `--floor-clamp --soma77`, VRM spring-bone skirt (`-vcDistance 6.4`) | **All 4 subjects pass `centreline` (`0` hits)** (asserted in CI); SOMA passes ballistic `air time` (`1.18× <= 1.20×`); floor-clamp sole `<= 0.08 mm`, `0` knee hyper-ext. | Exit `1` (`0` failures on `humanis-default`; `2` steep toe-off dips on `Seed-san` / `Sakurada` + `1` `hurdle_block` margin `0.0069`); `minMargin 0.1099..0.1791`. | [`dynamic.md`](dynamic.md) |

---

## 3. Proportion & Structural Rig Coverage (7 VRM Fixtures)

The test suite exercises **seven unmodified VRM fixtures** spanning both VRM specifications,
sparse vs complete bone maps (`21` to `54` bones), and heights from `1.42 m` to `1.92 m`
([`fixtures/README.md`](../../fixtures/README.md)):

| Fixture | VRM | Bones | Height | Arm Span | Leg Length | Structural Notes |
| --- | --- | ---: | ---: | ---: | ---: | --- |
| `humanis-wick` | 1.0 | 21 | `1.420 m` | `1.080 m` | `0.505 m` | Short-legged sparse rig (no `upperChest`, eyes, jaw, or fingers) |
| `Seed-san` | 1.0 | 51 | `1.580 m` | `1.233 m` | `0.730 m` | Sparse optional bones (no `upperChest`, eyes, jaw; 30 fingers) |
| `VRM1_Constraint_Twist_Sample` | 1.0 | 54 | `1.615 m` | `1.086 m` | `0.768 m` | Complete VRM 1.0 mapped set (incl. `upperChest` + 30 fingers) |
| `Sendagaya_Shibu` | 0.x | 54 | `1.616 m` | `1.083 m` | `0.768 m` | VRM 0.x migration fixture |
| `Sendagaya_Shino` | 0.x | 54 | `1.645 m` | `1.083 m` | `0.792 m` | VRM 0.x sample |
| `humanis-default` | 1.0 | 54 | `1.703 m` | `1.103 m` | `0.760 m` | Complete VRM 1.0 + spring/Obi skirt reference |
| `Sakurada_Fumiriya` | 0.x | 54 | `1.921 m` | `1.231 m` | `0.984 m` | Tall VRM 0.x rig (proportion stress vs `humanis-wick` / `Seed-san`) |

- **42 ordered cross-rig pairs + 7 self-pairs ([`cross-rig.md`](cross-rig.md)):** Every pair meets
  all regression bars across 3 deterministic poses (`max rot err 3.64e-5° <= 1e-3°`,
  `FK pos err 0.00e+0 m <= 1e-6 m`, `bone-length dev <= 2.74e-6 <= 1e-5`,
  `root scale err <= 5.83e-8 m <= 1e-6 m`, root scale range `0.506–1.978`).
- **Source-relative limb direction ([`source-metrics.md`](source-metrics.md)):** All **28/28**
  (4 clips × 7 fixtures) IK-off rows pass the `<= 6°` source-relative segment direction bar (worst
  `4.740°`).
- **Golden regression dataset (`GoldenDatasetTests`):** Committed human-readable snapshot
  (`tests/VrmSomaRetarget.Tests/GoldenDataset/soma-to-vrm.json`) pinning fixture SHA-256s,
  canonical rest poses, SOMA→VRM retarget outputs, `.vrma` readbacks, 42 cross-rig pairs, and
  producer decodes in CI.

---

## 4. Producer & Universal Source Adapter Validation

- **MotionBricks (`SomaMotionBricksDecoder`, [`producers.md`](producers.md)):** Verified against a
  real 14-token (`56` raw rows → `50` valid after 3-frame boundary trim) `pred_global_motions`
  tensor slice (`fixtures/producers/motionbricks-pred-global-motions.npz`), including 64-row
  NaN-padded buffers, contact clamping (`70/200` values clamped with `SOMA_CONTACT_CLAMPED`), and
  optional endpoint guides (`<= 1e-3°`, `<= 1e-4 m`).
- **Kimodo (`KimodoNpzReader`, [`producers.md`](producers.md)):** Verified against a real 32-frame
  77-joint `somaskel77` NPZ slice (`fixtures/producers/kimodo-somaskel77.npz`) and verbatim
  Apache-2.0 T-pose BVH (`rest offset err <= 1.6e-5 m`, 30/30 subset + full 77-joint `Clip77`
  finger retarget, FK pos `<= 2.1e-5 m` on the 26 collapsed joints, malformed input refusal tests).
- **Mixamo, BVH, Custom Mapping, Manual Override & Auto Mapping:** Verified in CI by
  `MixamoAdapterTests` (synthetic 52-bone Apache-2.0 fixture), `BvhReaderTests` (synthetic 72-channel
  walk BVH + 78-joint Kimodo BVH), `CustomSkeletonMappingTests`, `BoneMappingOverrideTests`, and
  `AutoBoneMapperTests` (Mixamo, BVH, `Bip01`, partial/mirrored rigs).

---

## 5. Batch Retargeting, Compression & 1–500 Character Benchmarks

Measured in [`docs/validation/benchmarks.md`](benchmarks.md) (`tools/benchmarks/`, 12-vCPU Ubuntu
24.04 VM, `.NET 10.0.16` Release, AVX2 `Vector<float>.Count=8`, 91-frame `soma_walk_demo` cycled
across all 7 VRM fixtures; **measurement record, not a CI pass/fail timing bar**):

| Characters (`N`) | Batch Par Total (91 f) | Batch Par / Char-Frame | Rest Cache / Decode Reuse | Live Update Seq (`0 B/f`) | Live Update Par | Managed Heap Peak |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| `1` | `1.10 ms` | `12.09 µs` | `100%` / `0.00%` | `0.005 ms` | `0.004 ms` | `4.03 MB` |
| `10` | `2.38 ms` | `2.62 µs` | `100%` / `90.00%` | `0.042 ms` | `0.025 ms` | `11.28 MB` |
| `50` | `11.51 ms` | `2.53 µs` | `100%` / `98.00%` | `0.142 ms` | `0.044 ms` | `18.23 MB` |
| `100` | `18.33 ms` | `2.02 µs` | `100%` / `99.00%` | `0.281 ms` | `0.059 ms` | `32.39 MB` |
| `500` | `65.50 ms` | `1.44 µs` | `100%` / `99.80%` | `1.258 ms` | `0.824 ms` | `72.92 MB` |

- **Batch parity (`BatchRetargeterTests`):** Multi-character batch results are bit-identical to
  single-character `TransferClip` with deterministic output ordering under `Parallel.For`.
- **Caches (`CacheTests`):** `SkeletonCache` (SHA-256 LRU), `RestPoseCache` (`ConditionalWeakTable`),
  and memory-bounded `PoseCache` verified thread-safe with explicit invalidation and observable
  `CacheStatistics`.
- **Animation compression (`AnimationCompressionTests`):** On `soma_walk_demo` → `humanis-default`
  (`91 × 54`, `79,716 B`): `Default` compresses to `5,327 B` (`14.96×`, `8.67 bits/joint/frame`,
  `maxAng = 0.0995° <= 0.10°`, `maxRoot = 0.985 mm`); `Compact` reaches `2,963 B` (`26.90×`,
  `4.82 bits/joint/frame`, `maxAng = 0.3489° <= 0.35°`); direct `RuntimeClipPlayer.FromCompressedClip`
  matches decompressed playback within `9.53e-6°` at **`0 B`** steady-state allocation.
- **Unity Job System (`UnityJobPoseSampler`):** Verified headless in Unity `6000.7.0f1` matching
  managed `RuntimeClipPlayer` output with zero `com.unity.collections` / `com.unity.burst`
  dependency.

---

## 6. Honest Limitations

- **SOMA-30 finger fidelity:** SOMA-30 sources carry no finger articulation; `--soma77` applies a
  static relaxed-hand template unless a native 77-joint source (Kimodo `Clip77`, SOMA-77 BVH,
  Mixamo, or Unity Humanoid) is provided.
- **Foot-contact IK trade-offs on generated clips:** While `soma_walk_demo` passes all four strict
  foot-contact bars on 7/7 fixtures (`0.00 mm` drift), unconstrained MotionBricks clips
  (`pose_puppet`, `moving_chair`, `parkour`) still fail leg-direction or jump bars under full
  contact IK; `--floor-clamp` resolves sole penetration (`<= 0.30 mm`, `0` knee hyper-extension)
  without altering leg swing trajectories, while `moving_chair` stays unclamped to avoid lifting
  seated thighs into Obi skirt cloth.
- **Unity sequence expected failures:** `walk` exits `0` (`0` failures); the four MotionBricks
  demos exit `1` only on documented, honest geometric limits (lying back-of-head/dorsal-arm floor
  depth in `pose_puppet`, unclamped seated sole depth in `moving_chair`, deep-duck toe-box mesh
  depth and far-prop off-screen bounds in `parkour`, and steep toe-off / `0.0069` prop margin on
  tall `Sakurada_Fumiriya` in `dynamic`).
- **Obi cloth collision geometry:** All six capsule/box/behaviour cloth-collider candidates were
  measured under the ratified tiered guard and closed as rejected; the visual harness keeps the 11
  production capsules (`-vcCollisionProfile off`), and Obi 7.2 remains an optional local-only paid
  package.
- **Unity compatibility scope:** Direct execution proof covers **Unity `6000.7.0f1` + UniVRM
  `0.131.4` + Mono** on Linux; other `6000.x` releases, older UniVRM versions, and IL2CPP are
  expected to work via `netstandard2.1` but are not yet executed ([`UNITY-COMPATIBILITY.md`](../UNITY-COMPATIBILITY.md)).
- **Local-only checks:** Unity renders, MotionBricks ONNX generation, and 1–500 character timing
  benchmarks run locally via [`docs/REPRODUCIBLE-VALIDATION.md`](../REPRODUCIBLE-VALIDATION.md)
  rather than in CI to keep CI fast, free, and hermetic.
