# vrm-soma-retarget

Bidirectional skeleton, pose and animation retargeting between **VRM 1.0** humanoid avatars and the **NVIDIA SOMA** 30-joint motion representation — a reusable, engine-independent humanoid retargeting library.

> **Status:** early development. The design lives in [docs/DESIGN.md](docs/DESIGN.md).

## Why

Two ecosystems are both built on humanoid skeletons and cannot talk to each other:

- **VRM** (VRM 1.0 / glTF) ships humanoid avatars with a standard humanoid bone map and VRMA animation clips.
- **NVIDIA SOMA** is the 30-joint skeleton used by NVIDIA's motion models (e.g. MotionBricks), whose generated motion is expressed as SOMA joint positions and rotations.

VRM has no adapter to SOMA, and NVIDIA's SOMA Retargeter goes the other way (SOMA → robots). This project fills that gap: a small, well-tested library that maps a VRM humanoid onto a canonical humanoid representation, retargets poses and animation to and from SOMA, and exports VRM Animation (`.vrma`) clips.

## Scope (first release)

- A **canonical humanoid representation**: joint semantics, hierarchy, rest pose, local/global transform conventions (not one fixed skeleton).
- **VRM 1.0 adapter** — humanoid bone mapping and rest pose read straight from the glTF JSON (no Unity dependency in the core).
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
src/        the library (C#/.NET, System.Numerics, no Unity dependency)
tests/      unit and round-trip tests
docs/       design notes
fixtures/   small test assets (CC0 or original)
```

## Building

```bash
dotnet build
dotnet test
```

## License

Apache-2.0 — see [LICENSE](LICENSE).

## Contributing

Contributions are welcome — see [CONTRIBUTING.md](CONTRIBUTING.md). Bug reports, design feedback, new adapters, better contact handling and extra test characters are all useful.

New here? Read [docs/DESIGN.md](docs/DESIGN.md) first — it is the reference for the canonical humanoid model, the VRM ↔ SOMA mapping table and the phase plan — then look for a `good first issue`.
