# vrm-soma-retarget

Bidirectional skeleton, pose and animation retargeting between **VRM** (1.0 and 0.x) humanoid avatars and the **NVIDIA SOMA** 30-joint motion representation — a reusable, engine-independent humanoid retargeting library.

> **Status:** early development. The Phase 1-2 slice — canonical humanoid model, VRM 0.x/1.0 and SOMA
> adapters, retarget core, validation metrics and VRMA export — is implemented and tested against
> seven fixtures — the home-made humanis pair and five public VRM files (VRM 1.0 and VRM 0.x). Every
> ordered pair of the seven fixtures (42 cross-rig pairs) transfers a deterministic pose set through
> the SOMA tensor and meets the measured bars; the matrix is in
> [docs/validation/cross-rig.md](docs/validation/cross-rig.md). One real inference request of the
> public MotionBricks SOMA ONNX model was compared field by field with the SOMA feature layout and
> conventions in [docs/validation/motionbricks.md](docs/validation/motionbricks.md) (the check
> script needs onnxruntime and the model download; it is not part of CI). One synthetic 30 fps SOMA
> clip was retargeted onto three characters (Seed-san, humanis-default, Sakurada_Fumiriya), applied
> and rendered in Unity 6000.7.0f1 with UniVRM 0.131.4, and measured — joint positions, foot
> contact, skinned-mesh penetration, pose and 15 frames — in
> [docs/validation/unity-visual.md](docs/validation/unity-visual.md) (the first measurement at
> Level 3 of the mathematics document §11.0; tools `tools/visual-clip-generator` and
> `tools/unity-visual-check`). The design lives in
> [docs/DESIGN.md](docs/DESIGN.md); the formulas, the constants and the worked numbers are in
> [docs/MATH.md](docs/MATH.md).

## Why

Two ecosystems are both built on humanoid skeletons and cannot talk to each other:

- **VRM** (VRM 1.0 / VRM 0.x / glTF) ships humanoid avatars with a standard humanoid bone map and VRMA animation clips.
- **NVIDIA SOMA** is the 30-joint skeleton used by NVIDIA's motion models (e.g. MotionBricks), whose generated motion is expressed as SOMA joint positions and rotations.

VRM has no adapter to SOMA, and NVIDIA's SOMA Retargeter goes the other way (SOMA → robots). This project fills that gap: a small, well-tested library that maps a VRM humanoid onto a canonical humanoid representation, retargets poses and animation to and from SOMA, and exports VRM Animation (`.vrma`) clips.

## Scope (first release)

- A **canonical humanoid representation**: joint semantics, hierarchy, rest pose, local/global transform conventions (not one fixed skeleton).
- **VRM adapter (1.0 and 0.x)** — humanoid bone mapping, metadata and rest pose read straight from the glTF JSON (no Unity dependency in the core); VRM 0.x bone names, the thumb-chain rename and the 180-degree Y frame conversion are handled.
- **SOMA adapter** — the 30-joint SOMA skeleton and its pose representation.
- **Retargeting core** — rest-pose-normalized quaternion rotation transfer, proportion compensation, root motion; missing-joint handling (SOMA has no finger chains; VRM-only bones are kept out of the way).
- **Validation framework** — pose reconstruction error, joint position error, bone length preservation, contact checks, round-trip consistency (VRM → SOMA → VRM).
- **VRMA export** — retargeted motion as a `.vrma` clip that a VRM runtime can play.

Planned later: two-bone IK and foot/hand contact preservation, automatic and manual bone mapping override, a Unity package/adapter, Mixamo/BVH adapters.

## Non-goals

- Perfect conversion for *every* VRM character. A round-trip is quantified, not exact: SOMA has no finger chains and VRM rigs carry extra bones, so some information is intentionally lost.
- A generative motion model. This library moves motion between representations; it does not generate it.
- Bundling third-party model weights or datasets. No model checkpoints (e.g. MotionBricks weights) are shipped here.

## Repository layout

```
src/VrmSomaRetarget/         the library (.NET 8, System.Numerics, no Unity dependency)
  Canonical/                 HumanoidJoint, JointDefinition, SkeletonDefinition, Pose, Skeleton, Mat3, QuaternionMath
  Mapping/                   the VRM 1.0 <-> SOMA mapping table
  Vrm/                       VrmAdapter (VRM 1.0 and 0.x from the glTF JSON), VrmaReader (a .vrma read back)
  Soma/                      SomaAdapter (the 30-joint layout, 6D rotations, the feature frame)
  Retarget/                  RetargetCore (rotation transfer, proportion compensation, root motion)
  Validation/                metrics, pass bars, contact rules, ground alignment
  Vrma/                      VrmaExporter (a .vrma written)
tests/VrmSomaRetarget.Tests/ xUnit tests: the worked numbers, the round trips, the VRMA export
fixtures/                    the home-made and public VRM 1.0 and 0.x characters with provenance records, licences and measured profiles
docs/                        DESIGN.md, MATH.md and validation/ (cross-rig matrix, MotionBricks ONNX check, Unity visual check)
tools/                       visual-clip-generator (the synthetic check clip and its expected data) and unity-visual-check (the headless Unity project)
```

## Building

Requirements: .NET 8 SDK. No Unity, no third-party runtime dependency in the core.

```bash
dotnet build
dotnet test
```

## Quick start

Use the library from another project with a project reference (a NuGet package is planned once
the API is stable):

```xml
<ProjectReference Include="path/to/src/VrmSomaRetarget/VrmSomaRetarget.csproj" />
```

### A SOMA pose on a VRM avatar, written as a VRMA clip

```csharp
using System.Numerics;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Retarget;
using VrmSomaRetarget.Soma;
using VrmSomaRetarget.Vrm;
using VrmSomaRetarget.Vrma;

// 1. Read a VRM avatar (1.0 or 0.x): the humanoid bone map and the rest pose become a canonical skeleton.
var avatar = VrmAdapter.ReadFile("fixtures/Seed-san/Seed-san.vrm");
Skeleton vrm = avatar.Skeleton!;                      // avatar.Diagnostics names what was missing

// 2. Take a SOMA 30-joint pose: 30 model-space positions and 30 model-space rotations
//    (6D in the motion format; SomaAdapter.FromRotation6D rebuilds one from 6D values).
var somaPose = new SomaPose(positions, globalRotations);
Pose soma = SomaAdapter.Decode(somaPose);

// 3. Retarget onto the avatar. Diagnostics name every joint that was interpolated (SOMA Neck2),
//    folded (a missing upperChest) or dropped (a missing jaw, eyes or finger bones).
RetargetResult retargeted = RetargetCore.Transfer(soma, SomaAdapter.Skeleton, vrm);

// 4. Write a VRM Animation 1.0 file that a VRM runtime can play.
byte[] vrma = VrmaExporter.Export(vrm, retargeted.Pose);
```

Read a `.vrma` back with `VrmaReader.Read(bytes)`. Quantify any conversion with
`ValidationMetrics.Compare(...)` — a round trip is reported as numbers in degrees and metres
against the pass bars of [docs/DESIGN.md](docs/DESIGN.md) section 4.5, never asserted identical.

## License

Apache-2.0 — see [LICENSE](LICENSE).

## Contributing

Contributions are welcome — see [CONTRIBUTING.md](CONTRIBUTING.md). Bug reports, design feedback, new adapters, better contact handling and extra test characters are all useful.

New here? Read [docs/DESIGN.md](docs/DESIGN.md) first — it is the reference for the canonical humanoid model, the VRM ↔ SOMA mapping table and the phase plan — then look for a `good first issue`.
