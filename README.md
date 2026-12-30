# vrm-soma-retarget

Engine-independent C# library (`netstandard2.1` + `net10.0`) and Unity UPM package for
bidirectional humanoid skeleton, pose, and animation retargeting between **VRM** (1.0 / 0.x),
**NVIDIA SOMA** (`SOMA-30` / `somaskel77`), **Mixamo**, **BVH**, **custom skeletons**, and
**Unity Humanoid** — outputting either `.vrma` files or zero-allocation live runtime pose buffers.

## Demo

<img src="docs/media/demo-walk.gif" width="100%" alt="The same SOMA walk clip retargeted onto three VRM characters of different heights (Seed-san 1.58 m, humanis-default 1.70 m, Sakurada_Fumiriya 1.92 m), walking for two strides">

*Walk — authored SOMA walk cycle on three VRM avatars of different heights. [Validation](docs/validation/walk.md) · [1080p MP4](docs/media/demo-walk.mp4)*

<img src="docs/validation/unity-visual/motionbricks-pose-puppet.gif" width="100%" alt="Pose puppet: the same character stands, sits on the floor, lies on its back, sits up again and rises to a one-leg stand, retargeted onto the three VRM characters">

*Pose puppet — stand, floor sit, lie, sit up, one-leg balance. [Validation](docs/validation/pose-puppet.md)*

<img src="docs/validation/unity-visual/motionbricks-moving-chair.gif" width="100%" alt="Moving chair: the same character stands, sits on chair A, stands up, side-steps to chair B and sits again, seen from a three-quarter front-right view">

*Moving chair — glance at chair A, sit, side-step to chair B, glance, sit. [Validation](docs/validation/moving-chair.md)*

<img src="docs/validation/unity-visual/motionbricks-parkour.gif" width="100%" alt="Parkour: the same character walks in, ducks under a bar, runs up and vaults a box, lands and stops">

*Parkour — walk in, duck under the bar, run up, vault the box, land. [Validation](docs/validation/parkour.md)*

<img src="docs/media/motionbricks-dynamic.gif" width="100%" alt="Dynamic multi-action showcase: the same character sprints in, coils, jumps cleanly over a hurdle, catches balance in a lunge, spins 180 degrees, drops into a low hero kneel, sweeps around the hurdle, and finishes seated on a stage bench">

*Dynamic showcase — sprint, coil, hurdle jump, lunge, 180° spin, kneel, sweep, sit (10 chained MotionBricks generations). [Validation](docs/validation/dynamic.md)*

All five 1080p renders (three avatars: Seed-san 1.58 m, humanis-default 1.70 m, Sakurada_Fumiriya 1.92 m) and how they were produced: [docs/DEMOS.md](docs/DEMOS.md).

## Install

- **.NET (`net10.0` / `netstandard2.1`):** pack locally or reference the project directly:
  ```bash
  dotnet pack src/VrmSomaRetarget -c Release -o artifacts/nupkg
  dotnet add package VrmSomaRetarget --source path/to/artifacts/nupkg
  ```
- **Unity Package Manager (Unity 6000.0+):** add
  `https://github.com/sangingeum/vrm-soma-retarget.git?path=/unity/com.sangingeum.vrm-soma-retarget`
  (see [unity/README.md](unity/README.md)).

## Quick start

```csharp
using VrmSomaRetarget.Producers;
using VrmSomaRetarget.Retarget;
using VrmSomaRetarget.Vrm;
using VrmSomaRetarget.Vrma;

var vrm = VrmAdapter.ReadFile("fixtures/Seed-san/Seed-san.vrm").Skeleton!;
var clip = KimodoNpzReader.ReadFile("fixtures/producers/kimodo-somaskel77.npz").Clip!;
var transfer = TransferClip.Transfer(clip, vrm);

// Export VRM Animation 1.0 (.vrma) for storage/exchange, or play directly in memory:
byte[] vrmaBytes = VrmaExporter.Export(vrm, transfer);
var player = RuntimeClipPlayer.FromTransferResult(transfer);
player.Sample(timeSeconds: 0.5f, new RuntimePoseBuffer(vrm), loop: true);
```

- **Unity runtime playback** (`SomaClipPlayerBehaviour`, `UnityCharacterProfile`,
  `UnityHumanoidAdapter`, optional UniVRM bridge & Job System): [unity/README.md](unity/README.md)
- **CLI converter** (`tools/retarget-cli`, auto-detects MotionBricks `.npz`, Kimodo `.npz`, and
  keyframe `.json`): [tools/retarget-cli/README.md](tools/retarget-cli/README.md)

## Status & capabilities (`0.1.0` — 1.0 API candidate)

Version **`0.1.0`** locks the **`1.0` API candidate** surface (**149 public types** across **13
namespaces**, **83 `DiagnosticCodes`**, dual-TFM `netstandard2.1` + `net10.0` parity) pending
external downstream feedback ([docs/API.md](docs/API.md)).

- **Adapters & producers:** VRM 1.0 / 0.x (`VrmAdapter`, `VrmaReader`, `VrmaExporter`), SOMA-30 &
  SOMA-77 (`SomaAdapter`, `Soma77Adapter`), MotionBricks & Kimodo `.npz` (`SomaMotionBricksDecoder`,
  `KimodoNpzReader`), Mixamo (`MixamoAdapter`), BVH (`BvhReader`), Unity Humanoid
  (`UnityHumanoidAdapter`), and custom/auto/manual bone mapping (`CustomSkeletonMapping`,
  `AutoBoneMapper`, `BoneMappingOverride`).
- **Opt-in quality passes** (disabled by default → bit-identical pure FK): foot-contact IK / floor
  clamp / locomotion stabilization, hand-contact IK & two-hand span coordination, 21-joint anatomical
  limits, contact-safe temporal smoothing, contact-aware constraint blending, spine/pelvis body
  orientation, and body–environment collision awareness.
- **Runtime & scale:** zero-allocation `RuntimePoseBuffer` / `RuntimeClipPlayer` /
  `RuntimeClipCrossfader`, per-character rest-pose profiles & diagnostics, `BatchRetargeter`,
  portable SIMD quaternion math, `SkeletonCache` / `RestPoseCache` / `PoseCache`, error-bounded
  `AnimationCompressor` (`VSMC` v1), and opt-in Unity Job System sampling
  ([docs/validation/benchmarks.md](docs/validation/benchmarks.md)).

## Honest limitations

- **SOMA-30 has no finger articulation:** `--soma77` fills Kimodo's static Apache-2.0 relaxed-hand
  template; animated fingers require a 77-joint source (Kimodo `Clip77`, SOMA-77 BVH, Mixamo, or
  Unity Humanoid).
- **Purely kinematic:** no rigid-body physics, cloth simulation, or bundled neural weights.
- **Foot-contact IK is clip-dependent:** passes all 4 strict bars on `soma_walk_demo` across all 7
  fixtures; on unconstrained MotionBricks clips, prefer `--floor-clamp` or tune
  `ContactIkOptions.Stabilized` ([docs/validation/foot-contact.md](docs/validation/foot-contact.md)).
- **Unity matrix:** directly executed on **Unity `6000.7.0f1` + UniVRM `0.131.4` + Mono** (Linux
  batch mode); other `6000.x` versions and IL2CPP are expected to work on `netstandard2.1` but
  untested ([docs/UNITY-COMPATIBILITY.md](docs/UNITY-COMPATIBILITY.md)).
- **Authoring GUIs stay out of scope:** visual previewers, mapping editors, and host character
  databases belong in downstream host tools ([docs/ROADMAP.md](docs/ROADMAP.md)).

## Building & validation coverage

Requirements: **.NET 10 SDK** (no Unity needed).

```bash
dotnet build -c Release
dotnet test -c Release
```

CI (`.github/workflows/ci.yml`) runs **five hermetic jobs** on every push and PR: `.NET` Release
build + **693 xUnit tests** (80 test files, 0 warnings), Khronos `gltf-validate` (`6/6`) +
`@pixiv/three-vrm-animation` playback (`6/6`, worst `2.49e-6 m`), dual-TFM `dotnet pack` +
`./tools/nuget-smoke.sh`, **25 model-free Python generator tests**, and Markdown link + SemVer
release hygiene checks. Local Unity/ONNX reproduction and 1–500 character profiling are documented
in [docs/REPRODUCIBLE-VALIDATION.md](docs/REPRODUCIBLE-VALIDATION.md) and
[docs/validation/REPORT.md](docs/validation/REPORT.md).

## Documentation

| Document | Contents |
| --- | --- |
| [docs/DEMOS.md](docs/DEMOS.md) | All 5 rendered Unity demos (`walk`, `pose_puppet`, `moving_chair`, `parkour`, `dynamic`) & render notes |
| [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) | 5-layer system overview, 13-namespace module graph, data flow, and extension points |
| [docs/API.md](docs/API.md) · [docs/API-REFERENCE.md](docs/API-REFERENCE.md) | 1.0 API candidate inventory (149 types / 13 namespaces), SemVer policy, and generated member reference |
| [docs/TROUBLESHOOTING.md](docs/TROUBLESHOOTING.md) | Complete catalogue of all 83 `DiagnosticCodes`, failure remedies, and known limits |
| [docs/validation/REPORT.md](docs/validation/REPORT.md) · [docs/validation/FINAL-REPORT.md](docs/validation/FINAL-REPORT.md) · [docs/validation/benchmarks.md](docs/validation/benchmarks.md) | Validation report, final acceptance & freeze record, and 1–500 character CPU scaling benchmarks |
| [unity/README.md](unity/README.md) · [docs/UNITY-COMPATIBILITY.md](docs/UNITY-COMPATIBILITY.md) | UPM package usage, Runtime/Editor/UniVRM split, Job System, and Unity compatibility matrix |
| [docs/MIXAMO.md](docs/MIXAMO.md) · [docs/BVH.md](docs/BVH.md) · [docs/CUSTOM-SKELETON-MAPPING.md](docs/CUSTOM-SKELETON-MAPPING.md) | Source adapter conventions, JSON schemas, auto-mapping, and manual bone overrides |
| [docs/REPRODUCIBLE-VALIDATION.md](docs/REPRODUCIBLE-VALIDATION.md) · [docs/RELEASING.md](docs/RELEASING.md) | Local Unity/ONNX reproduction runbook, release procedure, and [CHANGELOG.md](CHANGELOG.md) |
| [docs/ROADMAP.md](docs/ROADMAP.md) · [docs/LICENSES.md](docs/LICENSES.md) | Implemented scope, deferred items, NVIDIA watchlist, and third-party asset licence audit |
| [docs/DESIGN.md](docs/DESIGN.md) · [docs/MATH.md](docs/MATH.md) · [docs/MATH-EVIDENCE.md](docs/MATH-EVIDENCE.md) | Design rationale, normative mathematical equations, and worked rest-pose measurements |

## License & Contributing

Apache-2.0 — see [LICENSE](LICENSE) and [NOTICE](NOTICE). Third-party fixture, producer-slice, and
demo-media licences (including the required VRM Public License 1.0 credit for the `Seed-san`
character depicted in the demo renders: *Seed-san by VirtualCast, Inc. —
https://vrm.dev/licenses/1.0/*) are audited in [docs/LICENSES.md](docs/LICENSES.md).

Contributions are welcome — see [CONTRIBUTING.md](CONTRIBUTING.md).
