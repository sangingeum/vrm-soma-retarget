# vrm-soma-retarget

Bidirectional skeleton, pose, and animation retargeting between **VRM** (1.0 and 0.x) humanoid
avatars, **NVIDIA SOMA** (30-joint and 77-joint) motion representations, **Mixamo**, **BVH**,
**custom skeletons**, and **Unity Humanoid** — a deterministic, engine-independent C# retargeting
library (`netstandard2.1` + `net10.0`) with a companion Unity Package Manager (UPM) runtime.

## Current status (`0.1.0` milestone complete)

The `0.1.0` release-hardening, Unity runtime integration, advanced retargeting quality, universal
skeleton adapter, and scalability milestone is complete and ready for downstream integration:

- **Frozen 1.0 public API contract:** **149 public types** across **13 namespaces** and
  **81 `DiagnosticCodes`** (`netstandard2.1` + `net10.0` dual-TFM parity), enforced by machine-checked
  signature snapshots and dual-TFM contract tests ([docs/API.md](docs/API.md)).
- **Automated verification (5 CI jobs):** **688 `.NET` xUnit tests** (80 test files, 0 warnings),
  **25 Python generator tests**, **6/6** Khronos glTF Validator + `@pixiv/three-vrm-animation`
  export checks (worst joint error `2.49e-6 m`, bar `1e-5 m`), isolated external NuGet `.nupkg`
  consumer smoke, and Markdown link + SemVer release hygiene checks.
- **Proportion & visual validation:** **7 VRM fixtures** (`1.42 m` to `1.92 m`, VRM 1.0 & 0.x),
  **42 ordered cross-rig pairs** (`<= 3.64e-5°` rotation error, `0.00e+0 m` FK consistency), a
  committed 7-fixture golden regression dataset, and **5 rendered Unity `6000.7.0f1` 1080p demos**
  (`walk`, `pose_puppet`, `moving_chair`, `parkour`, `dynamic`).
- **Full validation report, roadmap, and presentation outline:**
  [docs/validation/REPORT.md](docs/validation/REPORT.md) ·
  [docs/ROADMAP.md](docs/ROADMAP.md) ·
  [docs/ACCEPTANCE.md](docs/ACCEPTANCE.md).

## Demo

<img src="docs/media/demo-walk.gif" width="100%" alt="The same SOMA walk clip retargeted onto three VRM characters of different heights (Seed-san 1.58 m, humanis-default 1.70 m, Sakurada_Fumiriya 1.92 m), walking for two strides">

*Walk (`soma_walk_demo`, 91 frames, 3.0 s at 30 fps, two 1.20 m strides) — authored SOMA-space walk
cycle retargeted with `--contact-ik --soma77` onto three characters of different proportions, left
to right: Seed-san (1.580 m, VRM 1.0), humanis-default (1.703 m, VRM 1.0), and Sakurada_Fumiriya
(1.921 m, VRM 0.x). Passes all four foot-contact bars on all seven fixtures (planted-foot drift
`0.00 mm`, height error `0.50–0.53 mm`, leg segment change `2.16–3.89°`, added jump
`2.84–4.52°`) and exits `0` in Unity with `0` failures. Higher resolution:
[1080p MP4](docs/media/demo-walk.mp4) · [single-character GIF](docs/media/demo-walk-single.gif) ·
[poster](docs/media/demo-walk-poster.png) · [walk validation](docs/validation/walk.md).*

<img src="docs/validation/unity-visual/motionbricks-pose-puppet.gif" width="100%" alt="Pose puppet: the same character stands, sits on the floor, lies on its back, sits up again and rises to a one-leg stand, retargeted onto the three VRM characters">

*Pose puppet (365 frames) — relaxed stand, knees-up gather into an asymmetric grounded floor sit,
propped half-recline into a supine lie, recovery through floor sit, and an expressive crane
one-leg balance ([docs/validation/pose-puppet.md](docs/validation/pose-puppet.md)).*

<img src="docs/validation/unity-visual/motionbricks-moving-chair.gif" width="100%" alt="Moving chair: the same character stands, sits on chair A, stands up, side-steps to chair B and sits again, seen from a three-quarter front-right view">

*Moving chair (293 frames) — stand, glance back-down at chair A before sitting, attentive sit on
chair A, stand and side-step cleanly past chair A's legs to chair B, glance back-down at chair B,
and settle into a distinct upright sit on chair B; three-quarter front-right view with both chairs
visible throughout ([docs/validation/moving-chair.md](docs/validation/moving-chair.md)).*

<img src="docs/validation/unity-visual/motionbricks-parkour.gif" width="100%" alt="Parkour: the same character walks in, ducks under a bar, runs up and vaults a box, lands and stops">

*Parkour (394 frames) — walk in, deep staggered duck under the bar, sprint-lean run-up, kong-vault
hand plant on the box top and high-tuck leg-clearing pass cleanly above the box, crouched landing
absorption, and poised finish stand ([docs/validation/parkour.md](docs/validation/parkour.md)).*

<img src="docs/media/motionbricks-dynamic.gif" width="100%" alt="Dynamic multi-action showcase: the same character sprints in, coils, jumps cleanly over a hurdle, catches balance in a lunge, spins 180 degrees, drops into a low hero kneel, sweeps around the hurdle, and finishes seated on a stage bench">

*Dynamic showcase (257 frames, 10 chained MotionBricks generations) — sprint-lean approach, deep
pre-jump coil crouch, explosive tuck jump cleanly over a low hurdle, diagonal lunge balance catch,
180° pivot spin, floor-level hero kneel, curved recovery sweep around the hurdle, and seated rest
on the stage bench, completing a full 360° heading tour with zero prop-centreline collisions across
all three characters ([docs/validation/dynamic.md](docs/validation/dynamic.md)).*

*What these renders show:* the walk demo is an authored procedural clip (`--contact-ik --soma77`),
and the four MotionBricks demos (`pose_puppet`, `moving_chair`, `parkour`, `dynamic`) are
generated by the public `NVlabs/motionbricks` SOMA ONNX model (NVIDIA Open Model Agreement) from
authored target poses only, retargeted onto Seed-san, humanis-default, and Sakurada_Fumiriya with
`--soma77` (`pose_puppet`, `parkour`, and `dynamic` also apply `--floor-clamp`; `moving_chair`
stays unclamped) and rendered at 1080p in Unity `6000.7.0f1` + UniVRM `0.131.4` with VRM spring
bones. On `walk`, `pose_puppet`, and `moving_chair`, `humanis-default` uses a local Obi 7.2 skirt
cloth install (`-vcSkirtCloth obi`; paid package, **not** distributed with this repository — a
clean checkout renders the avatar's VRM spring-bone skirt via `-vcSkirtCloth off`, which `parkour`
and `dynamic` use). Props are visual orientation boxes (also solid to the local Obi cloth), not
physics-simulated grips. See [docs/validation/motionbricks-demos.md](docs/validation/motionbricks-demos.md)
and [docs/validation/unity-visual.md](docs/validation/unity-visual.md).

## Why

Two humanoid ecosystems cannot talk to each other directly:

- **VRM** (VRM 1.0 / VRM 0.x / glTF) ships humanoid avatars with a standard bone map and `.vrma`
  animation clips.
- **NVIDIA SOMA** (`SOMA-30` / `somaskel77`) is the canonical skeleton used across NVIDIA's motion
  models (`MotionBricks`, `Kimodo`, `SOMA-X`, `ARDY`, `GEM-X`), while NVIDIA's own SOMA Retargeter
  targets physical robots rather than VRM avatars.

`vrm-soma-retarget` bridges them through an engine-independent **Canonical Humanoid** intermediate
layer that also accepts **Mixamo**, **BVH**, **custom skeletons**, and **Unity Humanoid** avatars,
and outputs either `.vrma` files for storage/exchange or zero-allocation in-memory pose buffers for
real-time Unity playback.

## Capabilities

### Core, canonical humanoid & adapters
- **Canonical humanoid (`VrmSomaRetarget.Canonical`, `Mapping`):** 61 `HumanoidJoint` semantics,
  immutable `SkeletonDefinition`, forward kinematics (`Skeleton`), `Pose`, `Mat3`, `QuaternionMath`,
  `QuaternionSignContinuity`, and 81 structured `DiagnosticCodes`.
- **VRM 1.0 & 0.x adapter (`VrmSomaRetarget.Vrm`, `Vrma`):** Reads VRM 1.0 (`VRMC_vrm`) and VRM
  0.x (`VRM`, thumb-chain rename + 180° Y migration) straight from glTF JSON with no Unity
  dependency; normalizes non-T-pose rest limbs (> 10°); exports and reads back VRM Animation 1.0
  (`.vrma`, supporting `LINEAR`, `STEP`, and `CUBICSPLINE`).
- **SOMA-30 & SOMA-77 adapter (`VrmSomaRetarget.Soma`):** 30-joint SOMA (`ProducerTpose` and
  `SomaXv020` rest references, `Absolute` and `TposeRelative` conventions, 6D rotations, heading
  alignment) plus 77-joint `Soma77Adapter` for Kimodo `somaskel77` native finger retargeting and
  SOMA-30 → SOMA-77 relaxed-hand template expansion (`--soma77`).
- **Motion producer readers (`VrmSomaRetarget.Producers`, `Clips`):** Zero-dependency `.npz`/`.npy`
  reader (`NpzArchive`), MotionBricks 366-float `pred_global_motions` decoder (boundary trim,
  contact clamping, optional endpoint correction), Kimodo `somaskel77`/30-joint NPZ reader, and
  keyframe JSON `SourceClip` loader ([docs/validation/producers.md](docs/validation/producers.md)).
- **Mixamo adapter (`VrmSomaRetarget.Mixamo`):** 52-bone `mixamorig:*` mapping (ignoring 13 leaf
  markers), cm/m and coordinate-space conversion, non-identity `+Y`-along-bone rest frames,
  intermediate node folding, A-pose normalization, and `HipsAbsolute` / `HipsDeltaFromRest` /
  `InPlace` root motion ([docs/MIXAMO.md](docs/MIXAMO.md)).
- **BVH reader (`VrmSomaRetarget.Bvh`):** Parses `HIERARCHY` + `MOTION`, composes arbitrary
  intrinsic Euler degree orders, auto-detects Standard (Mixamo/VRM/CMU) vs SOMA/Kimodo naming and
  units, normalizes A-pose limbs, and reports unmapped joints ([docs/BVH.md](docs/BVH.md)).
- **Custom skeleton mapping, automatic mapping & manual override (`VrmSomaRetarget.Custom`, `Mapping`):**
  Versioned JSON custom mappings (`custom-skeleton-mapping/1`), confidence-scored automatic bone
  mapping (`AutoBoneMapper`) using name heuristics plus hierarchy/rest-pose cues with ambiguity
  guards, and a versioned manual override layer (`BoneMappingOverride`, `bone-mapping-override/1`)
  wired across VRM, Mixamo, BVH, and custom adapters ([docs/CUSTOM-SKELETON-MAPPING.md](docs/CUSTOM-SKELETON-MAPPING.md)).

### Opt-in retargeting quality passes (`VrmSomaRetarget.Retarget`)
All quality passes are strictly opt-in (disabled by default → bit-identical pure FK transfer):
- **Foot-contact solve, floor clamp & locomotion stabilization (`FootContactSolver`, `ContactIkOptions`):**
  Planted-foot anchors, root-height correction, analytic two-bone leg IK, in-place ground-frame
  mode (`InPlace`), sole-plane floor clamp (`FloorClamp`), and walk/run/landing stabilization
  (`ContactIkOptions.Stabilized` preset, foot roll, reach guard, contact hysteresis).
- **Hand-contact IK & two-hand coordination (`HandContactSolver`, `HandContactOptions`, `HandContactTarget`, `TwoHandConstraint`):**
  Analytic two-bone arm IK with elbow pole control, palm rotation/normal alignment, rigid-span
  two-hand carry conflict distribution, optional clavicle allowance, and out-of-reach diagnostics.
- **Anatomical joint limits (`JointLimitSolver`, `JointLimitOptions`):** Rest-relative swing-twist
  clamping across 21 core joints (hinge flexion on knees/elbows/toes, cone+twist on shoulders, hips,
  spine, neck, head, wrists, ankles).
- **Contact-safe temporal motion smoothing (`MotionSmoother`, `MotionSmoothingOptions`):**
  Cutoff-frequency (`Hz`) low-pass slerp/lerp (zero-phase forward-backward for clips, causal
  zero-allocation for live buffers) that locks planted feet and solved hands on contact frames.
- **Contact-aware constraint blending (`ContactBlender`, `ContactBlendOptions`):** Per-chain
  shortest-arc slerp/lerp with `Linear` / `SmoothStep` / `Cosine` onset/release ramps and optional
  per-frame confidence weighting.
- **Body orientation coordination (`BodyOrientationCoordinator`, `BodyOrientationOptions`):**
  Axial spine twist distribution across `Spine`/`Chest`/`UpperChest` and pelvis-to-chest yaw
  alignment while preserving upper-body world facing.
- **Body–environment collision awareness (`CollisionAwarenessSolver`, `CollisionAwarenessOptions`, `EnvironmentObstacle`):**
  World-space plane/box/capsule obstacles evaluated against `CollisionProfileDocument` or
  skeleton-derived proxies in priority order (root/torso push, arm IK, non-floor leg IK) with
  floor-contact cooperation.

### Real-time runtime, Unity UPM & scalability
- **Runtime animation playback (`RuntimePoseBuffer`, `RuntimeClipPlayer`, `RuntimeClipCrossfader`):**
  Direct in-memory playback of `SomaClip`, `Soma77Clip`, and `CompressedClip` without `.vrma` file
  I/O — looping, clamped sampling, speed scaling, weighted pose blending, and smooth crossfades at
  **0 bytes/frame** sequential steady-state allocation.
- **Per-character profile & runtime diagnostics (`CharacterRetargetProfile`, `CharacterRetargetConfig`, `RuntimeDiagnosticsCollector`):**
  Per-character cached rest poses, reusable retarget configuration, and severity-filtered live
  diagnostics (missing bones, invalid poses, retarget warnings, contact failures).
- **Batch retargeting, SIMD, caching & animation compression (`BatchRetargeter`, `SimdQuaternionMath`, `SkeletonCache`, `RestPoseCache`, `PoseCache`, `AnimationCompressor`):**
  Shared source decoding and optional `Parallel.For` across N characters; portable `Vector<float>`
  Chebyshev minimax `SlerpBatch` (`<= 1.23e-5°`) + 128-bit AoS SIMD kernels; thread-safe SHA-256
  `SkeletonCache`, weak-referenced `RestPoseCache`, and memory-bounded LRU `PoseCache`; error-bounded
  smallest-three quaternion quantization + Douglas–Peucker keyframe reduction (`VSMC` v1 binary,
  `14.96×` at `0.0995°` / `8.67 bits/joint/frame` on `soma_walk_demo` with zero-alloc direct
  compressed playback).
- **Unity UPM package (`unity/com.sangingeum.vrm-soma-retarget`):** Clean Runtime / Editor /
  optional UniVRM 1.0 (`versionDefines`) assembly split, `UnityHumanoidAdapter` (`HumanBodyBones` ↔
  `HumanoidJoint`), `UnityCharacterProfile`, `SomaClipPlayerBehaviour`, and opt-in pure-C# Unity
  Job System multi-character sampling (`UnityJobPoseSampler`, `IJobParallelFor` / `IJob`, zero
  `com.unity.collections` / `com.unity.burst` dependency) ([unity/README.md](unity/README.md)).

## Supported inputs & outputs

| Direction | Format / Source | Entry Point | Notes |
| --- | --- | --- | --- |
| Avatar / Skeleton in | VRM 1.0 (`.vrm`), VRM 0.x (`.vrm`) | `VrmAdapter.ReadFile` / `Read` | Pure glTF JSON parse; auto-migrates VRM 0.x and normalizes > 10° non-T-pose limbs |
| Motion in | MotionBricks `pred_global_motions` (`.npz` / tensor) | `SomaMotionBricksDecoder.Decode` | 30-joint SOMA, 3-frame boundary trim, contact clamping; expand fingers via `--soma77` |
| Motion in | Kimodo `somaskel77` / 30-joint `.npz` | `KimodoNpzReader.ReadFile` | Native 77-joint finger clip (`Clip77`) + 30-joint subset (`Clip`), T-pose-relative |
| Motion in | Keyframe JSON (`SourceClip`) | `SourceClip.Load` | Authored / generated SOMA clips with phases, contacts, captures |
| Motion in | Mixamo rigs & clips | `MixamoAdapter` | 52 Mixamo bones, unit/coordinate/A-pose normalization |
| Motion in | BVH motion capture (`.bvh`) | `BvhReader.ReadFile` | Arbitrary Euler degree orders, Standard & SOMA/Kimodo naming |
| Motion in | Arbitrary custom skeleton | `CustomSkeletonAdapter`, `AutoBoneMapper`, `BoneMappingOverride` | Versioned JSON schema + confidence-scored inference + manual override |
| Motion in / out | Unity Humanoid (`Animator` / `HumanBodyBones`) | `UnityHumanoidAdapter` (UPM Runtime) | Bidirectional Unity left-handed ↔ canonical right-handed |
| Output | VRM Animation 1.0 (`.vrma`) | `VrmaExporter.Export` / `WriteFile` | Storage / interchange format; verified with `VrmaReader`, `gltf-validate`, `three-vrm` |
| Output | Live in-memory pose stream | `RuntimeClipPlayer`, `RuntimePoseBuffer`, `SomaClipPlayerBehaviour` | Real-time playback, blending, and crossfade with zero `.vrma` I/O |
| Output | Compact binary clip (`VSMC` v1) | `AnimationCompressor.Compress` / `CompressedClip.ToBytes` | Error-bounded quantized + keyframe-reduced clips playable directly at runtime |

## Honest limitations

1. **SOMA-30 has no finger articulation:** SOMA-30 clips carry only thumb/middle end markers. Passing
   `--soma77` (`Soma77Adapter.ExpandClip`) fills Kimodo's static Apache-2.0 relaxed-hand template
   for natural-looking hands, not per-frame finger animation. True animated fingers require a
   77-joint source (Kimodo `Clip77`, SOMA-77 BVH, Mixamo with fingers, or Unity Humanoid).
2. **Purely kinematic — no physics, cloth, or generative models in the library:** The library does
   not simulate rigid-body dynamics, ragdolls, RL controllers, or garment cloth, and ships no neural
   network weights. In the visual harness, `Obi 7.2` cloth is an optional local paid dependency not
   distributed here; all six Obi cloth collision-geometry candidates were evaluated and closed as
   rejected under the tiered acceptance guard.
3. **Foot-contact IK is opt-in and clip-dependent:** `--contact-ik` passes all four strict bars
   simultaneously on `soma_walk_demo` across all 7 fixtures, but on unconstrained MotionBricks clips
   (`pose_puppet`, `moving_chair`, `parkour`) enforcing planted contacts can trade off leg-segment
   direction or frame-to-frame jump bars. Use `--floor-clamp` when ground penetration alone is the
   concern, or tune `ContactIkOptions.Stabilized` per clip ([docs/validation/foot-contact.md](docs/validation/foot-contact.md)).
4. **Proportion extremes on world-space props:** Scaling root motion by hip-height ratio keeps feet
   grounded across `1.42–1.92 m` characters, but arm lengths do not scale identically with hip
   height. Exact hand-to-prop placement on arbitrary characters requires explicit
   `HandContactTarget` anchors rather than root scaling alone.
5. **Unity environment matrix:** Only **Unity `6000.7.0f1` + UniVRM `0.131.4` + Mono** (Linux
   headless batch mode) has been executed directly; other Unity `6000.x` versions, older UniVRM
   releases, and IL2CPP are expected to work on `netstandard2.1` but remain untested
   ([docs/UNITY-COMPATIBILITY.md](docs/UNITY-COMPATIBILITY.md)).
6. **Authoring GUIs live outside this repository:** Interactive GUI retarget preview, a visual
   skeleton-mapping editor, and host-level JSON character-profile persistence are intentionally left
   to downstream host tooling rather than bundled into this library ([docs/ROADMAP.md](docs/ROADMAP.md)).

## Quick start

### Installation

The library builds for `netstandard2.1` and `net10.0` (on `net10.0` it has zero third-party runtime
dependencies; on `netstandard2.1` it references only `System.Text.Json`):

- **Local NuGet feed (available now):**
  ```bash
  dotnet pack src/VrmSomaRetarget -c Release -o artifacts/nupkg
  dotnet add package VrmSomaRetarget --source path/to/artifacts/nupkg
  ./tools/nuget-smoke.sh   # verifies an isolated external consumer project
  ```
- **Direct project reference (source checkout):**
  ```xml
  <ProjectReference Include="path/to/src/VrmSomaRetarget/VrmSomaRetarget.csproj" />
  ```
- **Unity Package Manager (UPM, Unity 6000.0+):**
  Add `https://github.com/sangingeum/vrm-soma-retarget.git?path=/unity/com.sangingeum.vrm-soma-retarget`
  in Unity Package Manager (or via local `file:` path). See [unity/README.md](unity/README.md).

### Standalone usage (.NET): SOMA / MotionBricks / Kimodo → VRM → `.vrma`

```csharp
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Producers;
using VrmSomaRetarget.Retarget;
using VrmSomaRetarget.Soma;
using VrmSomaRetarget.Vrm;
using VrmSomaRetarget.Vrma;

// 1. Load a VRM 1.0 or 0.x avatar (no Unity required).
var avatar = VrmAdapter.ReadFile("fixtures/Seed-san/Seed-san.vrm");
Skeleton vrm = avatar.Skeleton!;

// 2. Load a motion source (Kimodo NPZ, MotionBricks tensor, SourceClip, Mixamo, or BVH).
KimodoNpzResult kimodo = KimodoNpzReader.ReadFile("fixtures/producers/kimodo-somaskel77.npz");
SomaClip clip = kimodo.Clip!;   // or kimodo.Clip77! for native 77-joint finger animation

// 3. Retarget (add optional ContactIkOptions, HandContactOptions, JointLimitOptions, etc.).
TransferClipResult transfer = TransferClip.Transfer(clip, vrm);

// 4a. Storage / exchange: write VRM Animation 1.0 (.vrma).
byte[] vrmaBytes = VrmaExporter.Export(vrm, transfer);

// 4b. Or real-time in-memory playback with zero .vrma I/O and zero steady-state allocations:
var player = RuntimeClipPlayer.FromTransferResult(transfer);
var buffer = new RuntimePoseBuffer(vrm);
player.Sample(timeSeconds: 0.5f, buffer, loop: true);
```

### Unity runtime usage (UPM package)

Attach `SomaClipPlayerBehaviour` to a VRM or Unity Humanoid GameObject (or bind directly in code
via `UnityCharacterProfile` and `UnityHumanoidAdapter`), avoiding per-frame `.vrma` serialization:

```csharp
using UnityEngine;
using VrmSomaRetarget.Retarget;
using VrmSomaRetarget.Soma;
using VrmSomaRetarget.Unity;

// Build once per character (caches canonical rest pose, hip height, and Unity bone transforms):
var config = new CharacterRetargetConfig
{
    ContactIk = new ContactIkOptions { FloorClamp = true },
    UseSoma77Expansion = true,
};
var profile = UnityCharacterProfile.FromVrmFileAndAnimator("hero", vrmPath, animator, config);
profile.RegisterClip("walk", walkSomaClip);
profile.RegisterClip("idle", idleSomaClip);

// Play and crossfade clips directly without touching .vrma files (0 B steady-state allocation):
var player = avatarGameObject.AddComponent<SomaClipPlayerBehaviour>();
player.BindProfile(profile);
player.PlayRegisteredClip("walk");
player.CrossfadeToRegisteredClip("idle", durationSeconds: 0.30f);
```

See [unity/README.md](unity/README.md) for `SomaClipPlayerBehaviour`, `RuntimeClipCrossfader`,
`UnityHumanoidAdapter`, optional UniVRM 1.0 bridge (`UniVrmRetargetBridge`), and opt-in Unity Job
System batch sampling (`UnityJobPoseSampler`).

### Command line (`tools/retarget-cli`)

```bash
dotnet run --project tools/retarget-cli -c Release -- \
  fixtures/producers/kimodo-somaskel77.npz \
  --avatar fixtures/humanis-default/humanis-default.vrm \
  --out artifacts/kimodo.vrma \
  --report artifacts/kimodo.report.json \
  --soma77
```

Auto-detects MotionBricks `.npz`, Kimodo `.npz`, and keyframe `.json` clips (`--rest-reference
producer|somax`, `--convention absolute|tpose`, `--soma77`). See
[tools/retarget-cli/README.md](tools/retarget-cli/README.md).

## Building

Requirements: **.NET 10 SDK** (no Unity needed).

```bash
dotnet build -c Release
dotnet test -c Release
(cd tools/gltf-validate && npm ci && node validate.mjs)
(cd tools/three-vrm-check && npm ci && node check.mjs)
```

## Validation coverage

CI (`.github/workflows/ci.yml`) runs **five hermetic jobs** on every push to `main` and every PR:

| CI Job | What it verifies |
| --- | --- |
| `build-and-test` | `.NET 10` Release build (`netstandard2.1` + `net10.0`, 0 warnings) + **688 xUnit tests** (API contract, golden dataset, 42-pair cross-rig, producers, adapters, quality passes, caches, SIMD, compression, runtime playback) |
| `validate-exports` | Node 22: Khronos `gltf-validate` (`6/6` `.vrma`, 0 errors/warnings) + `@pixiv/three-vrm-animation` playback (`6/6`, worst `2.49e-6 m <= 1e-5 m`) |
| `pack-and-nuget-smoke` | Dual-TFM `dotnet pack` + `./tools/nuget-smoke.sh` (isolated external console consumer) |
| `python-tool-tests` | `uv run --with pytest --with numpy pytest -v tools/motionbricks-demo/test_generate.py` (**25 model-free unit tests**) |
| `docs-and-release-hygiene` | `tools/check-markdown-links.py`, `./tools/release-check.sh --allow-branch`, `./tools/unity-repro.sh --check-only` |

Local-only validation layers (reproducible via [docs/REPRODUCIBLE-VALIDATION.md](docs/REPRODUCIBLE-VALIDATION.md)):
Unity `6000.7.0f1` + UniVRM `0.131.4` visual/sequence harness, optional local Obi 7.2 cloth,
MotionBricks ONNX generation & inference check, and the 1–500 character benchmark harness.

## Performance

Measured by [`tools/benchmarks/`](tools/benchmarks/README.md) across `1 / 10 / 50 / 100 / 500`
VRM characters (all 7 fixtures cycled, mean `48.86` joints/character, 91-frame `soma_walk_demo`
clip, 12-vCPU Ubuntu 24.04 VM, `.NET 10.0.16` Release, AVX2 `Vector<float>.Count=8`; **measurement
record, not a CI pass/fail bar** — full details in [docs/validation/benchmarks.md](docs/validation/benchmarks.md)):

| Characters (`N`) | Batch par total (91 f) | Batch par / char-frame | Rest cache / decode reuse | Live update seq mean (`0 B/f`) | Live update par mean | Managed heap peak |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | `1.10 ms` | `12.09 µs` | `100%` / `0.00%` | `0.005 ms` | `0.004 ms` | `4.03 MB` |
| 10 | `2.38 ms` | `2.62 µs` | `100%` / `90.00%` | `0.042 ms` | `0.025 ms` | `11.28 MB` |
| 50 | `11.51 ms` | `2.53 µs` | `100%` / `98.00%` | `0.142 ms` | `0.044 ms` | `18.23 MB` |
| 100 | `18.33 ms` | `2.02 µs` | `100%` / `99.00%` | `0.281 ms` | `0.059 ms` | `32.39 MB` |
| 500 | `65.50 ms` | `1.44 µs` | `100%` / `99.80%` | `1.258 ms` | `0.824 ms` | `72.92 MB` |

## Repository layout

```
src/VrmSomaRetarget/         Core library (13 namespaces, netstandard2.1 + net10.0, zero Unity dep)
unity/                       com.sangingeum.vrm-soma-retarget UPM package (Runtime, Editor, optional UniVRM)
tests/VrmSomaRetarget.Tests/ 80 xUnit test files (688 tests), PublicApi.snapshot.txt, GoldenDataset/
fixtures/                    7 VRM 1.0 & 0.x avatars + producer/Mixamo/BVH/custom fixtures with licences
tools/                       retarget-cli, benchmarks, visual-clip-generator, demo-clip-checks,
                             motionbricks-demo, unity-visual-check, gltf-validate, three-vrm-check
docs/                        Architecture, API, troubleshooting, roadmap, validation report, presentation
                             outline, math specs, licences, and research surveys
```

## Documentation

| Document | Audience & contents |
| --- | --- |
| [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) | 5-layer system overview, 13-namespace module graph, data flow, invariants, and extension points |
| [docs/API.md](docs/API.md) | Frozen 1.0 public API inventory (149 types / 13 namespaces) and SemVer stability contract |
| [docs/API-REFERENCE.md](docs/API-REFERENCE.md) | Generated type-by-type API reference with consumer snippets (`tools/generate-api-reference.py`) |
| [docs/TROUBLESHOOTING.md](docs/TROUBLESHOOTING.md) | Complete catalogue of all 81 `DiagnosticCodes`, failure remedies, and known 1.0 limits |
| [docs/validation/REPORT.md](docs/validation/REPORT.md) | **Final validation report** — test layers, 5 demos, 7-fixture proportions, producers, batch/benchmarks, honest limits |
| [docs/ROADMAP.md](docs/ROADMAP.md) | **Roadmap** — implemented milestone, deferred items, host-studio boundaries, Vivarium integration, NVIDIA watchlist |
| [docs/ACCEPTANCE.md](docs/ACCEPTANCE.md) | **5–15 minute presentation outline** — problem, solution, architecture, demos, challenges, validation, future |
| [docs/validation/status.md](docs/validation/status.md) | Detailed validation audit trail and CI vs local-only coverage matrix |
| [docs/validation/benchmarks.md](docs/validation/benchmarks.md) | 1–500 character CPU scaling, update latency, allocation, and memory profiling record |
| [docs/REPRODUCIBLE-VALIDATION.md](docs/REPRODUCIBLE-VALIDATION.md) | Canonical local runbook for Unity `6000.7.0f1` + UniVRM and MotionBricks ONNX reproduction |
| [docs/UNITY-COMPATIBILITY.md](docs/UNITY-COMPATIBILITY.md) | Tested-vs-expected matrix across Unity `6000.x`, UniVRM versions, and Mono / IL2CPP |
| [unity/README.md](unity/README.md) | UPM package installation, Runtime / Editor / optional UniVRM split, Job System, and plugin sync |
| [docs/MIXAMO.md](docs/MIXAMO.md) · [docs/BVH.md](docs/BVH.md) · [docs/CUSTOM-SKELETON-MAPPING.md](docs/CUSTOM-SKELETON-MAPPING.md) | Source adapter conventions, schemas, auto-mapping, and manual bone overrides |
| [docs/RELEASING.md](docs/RELEASING.md) · [CHANGELOG.md](CHANGELOG.md) | SemVer release procedure, pre-release checks, and milestone release notes |
| [docs/LICENSES.md](docs/LICENSES.md) | Complete licence and provenance audit of all fixtures, producer slices, and demo media |
| [docs/research/nvidia-humanoid-works.md](docs/research/nvidia-humanoid-works.md) | Technical survey of NVIDIA humanoid & SOMA works, licence matrix, adoption decisions, and 6–12 month watchlist |
| [docs/DESIGN.md](docs/DESIGN.md) · [docs/MATH.md](docs/MATH.md) · [docs/MATH-EVIDENCE.md](docs/MATH-EVIDENCE.md) | Design rationale, normative mathematical equations, and worked rest-pose measurements |

## License & Contributing

Apache-2.0 — see [LICENSE](LICENSE) and [NOTICE](NOTICE). Third-party fixture, producer-slice,
and demo-media licences (including the required VRM Public License 1.0 credit for the `Seed-san`
character depicted in the demo renders: *Seed-san by VirtualCast, Inc. —
https://vrm.dev/licenses/1.0/*) are audited in [docs/LICENSES.md](docs/LICENSES.md).

Contributions are welcome — see [CONTRIBUTING.md](CONTRIBUTING.md).
