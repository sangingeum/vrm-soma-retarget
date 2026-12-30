# Licences, Provenance, and Third-Party Asset Audit

This document is the consolidated licence and provenance record for `vrm-soma-retarget` and every
non-code asset tracked in the repository (audited on 2026-12-30).

## 1. Project Licence and Distribution Boundary

- **Project code (`src/`, `tests/`, `tools/`):** Licensed under the **Apache License 2.0**
  (verbatim text in [`LICENSE`](../LICENSE), attribution notices in [`NOTICE`](../NOTICE)).
- **NuGet package (`VrmSomaRetarget.<version>.nupkg`):** Ships **only** the compiled library
  assemblies (`lib/net10.0/VrmSomaRetarget.dll`, `lib/netstandard2.1/VrmSomaRetarget.dll`), XML
  documentation (`VrmSomaRetarget.xml`), `README.md`, and `LICENSE`. **No VRM fixtures, no
  producer slices, no demo media, and no third-party models are bundled in the NuGet package.**
- **Runtime package dependencies of `VrmSomaRetarget`:**
  - `net10.0`: none (zero third-party runtime dependencies).
  - `netstandard2.1`: `System.Text.Json` `10.0.16` (MIT, Microsoft).
- **Restated skeleton data inside `src/VrmSomaRetarget/`:**
  - `SomaAdapter` carries the 30-joint rest offsets restated as data from **Kimodo**
    (`nv-tlabs/kimodo` commit `e1c219c`, Apache-2.0) and **SOMA-X v0.2.0** (`NVlabs/SOMA-X`,
    Apache-2.0).
  - `Soma77Adapter` and `KimodoSkeleton` carry the 77-joint joint names, parent indices, standard
    T-pose offsets, and relaxed-hands local rotation template restated as data from **Kimodo**
    (`nv-tlabs/kimodo` commit `e1c219c`, Apache-2.0; confirmed for all repository files including
    skeleton assets in `nv-tlabs/kimodo#55`).
- **`NOTICE` file:** Root [`NOTICE`](../NOTICE) collects the Apache-2.0 third-party attributions
  (Kimodo, SOMA-X, ProtoMotions) and the required VRM Public License 1.0 credit line for
  `Seed-san` so any redistribution of the repository preserves required credits in one place.

## 2. VRM Avatar Fixtures (`fixtures/*/`)

All seven `.vrm` binaries are verified by SHA-256 (`sha256sum fixtures/*/*.vrm`). Each folder
carries its own `LICENCE.md`, `PROVENANCE.md`, and measured `.profile.json`.

| Path | Source / Author | Licence | Attribution required? | Redistribution notes | Licence text / record |
| --- | --- | --- | --- | --- | --- |
| `fixtures/humanis-default/humanis-default.vrm` | Derived by this project from VRoid Project `β Ver AvatarSample_2` (pixiv Inc., CC0) | CC0 1.0 Universal | No | Public domain dedication; commercial and derivative use allowed. | [`fixtures/humanis-default/LICENCE.md`](../fixtures/humanis-default/LICENCE.md), [`fixtures/CC0-1.0.txt`](../fixtures/CC0-1.0.txt) |
| `fixtures/humanis-wick/humanis-wick.vrm` | Original low-poly character authored from code in this project | CC0 1.0 Universal | No | Public domain dedication; no external assets. | [`fixtures/humanis-wick/LICENCE.md`](../fixtures/humanis-wick/LICENCE.md), [`fixtures/CC0-1.0.txt`](../fixtures/CC0-1.0.txt) |
| `fixtures/Seed-san/Seed-san.vrm` | Official VRM 1.0 sample (`vrm-c/vrm-specification` commit `94e82dd`), VirtualCast, Inc. | VRM Public License 1.0 | **Yes** (`creditNotation: "required"`) | Shipped unmodified (`allowRedistribution: true`, `commercialUsage: corporation`). Must include: `"Seed-san by VirtualCast, Inc. — https://vrm.dev/licenses/1.0/"`. | [`fixtures/Seed-san/LICENCE.md`](../fixtures/Seed-san/LICENCE.md), <https://vrm.dev/licenses/1.0/> |
| `fixtures/VRM1_Constraint_Twist_Sample/VRM1_Constraint_Twist_Sample.vrm` | Official VRM 1.0 sample (`vrm-c/vrm-specification` commit `94e82dd`), `(c) 2022 pixiv Inc.` | VRM Public License 1.0 | No (`creditNotation: "unnecessary"`, credit kept anyway) | Shipped unmodified (`allowRedistribution: true`, `commercialUsage: corporation`). | [`fixtures/VRM1_Constraint_Twist_Sample/LICENCE.md`](../fixtures/VRM1_Constraint_Twist_Sample/LICENCE.md), <https://vrm.dev/licenses/1.0/> |
| `fixtures/Sendagaya_Shibu/Sendagaya_Shibu.vrm` | VRoid Studio beta sample (`madjin/vrm-samples` commit `e16eb18`) | CC0 1.0 Universal | No | Shipped unmodified (`VRM.meta.licenseName: "CC0"`). | [`fixtures/Sendagaya_Shibu/LICENCE.md`](../fixtures/Sendagaya_Shibu/LICENCE.md), [`fixtures/CC0-1.0.txt`](../fixtures/CC0-1.0.txt) |
| `fixtures/Sakurada_Fumiriya/Sakurada_Fumiriya.vrm` | VRoid Studio beta sample (`madjin/vrm-samples` commit `e16eb18`) | CC0 1.0 Universal | No | Shipped unmodified (`VRM.meta.licenseName: "CC0"`). | [`fixtures/Sakurada_Fumiriya/LICENCE.md`](../fixtures/Sakurada_Fumiriya/LICENCE.md), [`fixtures/CC0-1.0.txt`](../fixtures/CC0-1.0.txt) |
| `fixtures/Sendagaya_Shino/Sendagaya_Shino.vrm` | VRoid Studio beta sample (`madjin/vrm-samples` commit `e16eb18`) | CC0 1.0 Universal | No | Shipped unmodified (`VRM.meta.licenseName: "CC0"`). | [`fixtures/Sendagaya_Shino/LICENCE.md`](../fixtures/Sendagaya_Shino/LICENCE.md), [`fixtures/CC0-1.0.txt`](../fixtures/CC0-1.0.txt) |

## 3. Motion Producer Fixtures (`fixtures/producers/`)

All four files are verified by SHA-256 and documented in
[`fixtures/producers/README.md`](../fixtures/producers/README.md) and
[`docs/validation/producers.md`](validation/producers.md).

| Path | Source / Author | Licence | Attribution required? | Redistribution notes | Licence text / record |
| --- | --- | --- | --- | --- | --- |
| `fixtures/producers/kimodo-somaskel77-standard-tpose.bvh` | `nv-tlabs/kimodo` commit `e1c219c`, `somaskel77_standard_tpose.bvh` (unmodified) | Apache-2.0 | Yes (Apache-2.0 notice in `NOTICE`) | Redistributable skeleton asset under Apache-2.0 (`nv-tlabs/kimodo#55`). | [`NOTICE`](../NOTICE), [`fixtures/producers/README.md`](../fixtures/producers/README.md) |
| `fixtures/producers/kimodo-somaskel77-relaxed-hands-rest-pose.npy` | `nv-tlabs/kimodo` commit `e1c219c`, `relaxed_hands_rest_pose.npy` (unmodified) | Apache-2.0 | Yes (Apache-2.0 notice in `NOTICE`) | Redistributable skeleton template under Apache-2.0 (`nv-tlabs/kimodo#55`). | [`NOTICE`](../NOTICE), [`fixtures/producers/README.md`](../fixtures/producers/README.md) |
| `fixtures/producers/kimodo-somaskel77.npz` | 32-frame slice (frames 30..61) of `NVlabs/ProtoMotions` commit `546d5cd` `data/soma-kimodo-generated/output.npz` | Apache-2.0 repo (`ProtoMotions`); motion generated by Kimodo (checkpoint under NVIDIA Open Model License) | Yes (Apache-2.0 notice in `NOTICE`; kept with disclosure, owner decision 2026-12-30 (§8)) | Small 32-frame derived test slice; full LFS file is not committed. | [`fixtures/producers/README.md`](../fixtures/producers/README.md), [`docs/validation/producers.md`](validation/producers.md) |
| `fixtures/producers/motionbricks-pred-global-motions.npz` | 56-row (`14` tokens) inference output of `NVlabs/motionbricks` `v0.2.0` (`mmm_v6_soma_fp32.onnx`) on `docs/validation/motionbricks_input.json` | Derived output of a model under the **NVIDIA Open Model Agreement** (no model weights committed) | Kept with disclosure (owner decision 2026-12-30, §8) | Small 77 KB test tensor slice for `MotionBricksDecoderTests`; model weights are never committed. | [`fixtures/producers/README.md`](../fixtures/producers/README.md), [`docs/validation/motionbricks.md`](validation/motionbricks.md) |

## 4. Clips, Exported `.vrma` Files, and Validation Data

| Path | Source / Author | Licence | Attribution required? | Redistribution notes | Licence text / record |
| --- | --- | --- | --- | --- | --- |
| `tools/visual-clip-generator/source-clip.json`, `source-clip-demo.json`, `source-clip-demo-inplace.json` | Authored procedurally in this repository | Apache-2.0 | Standard Apache-2.0 | Project's own authored keyframe clips. | [`LICENSE`](../LICENSE) |
| `tools/visual-clip-generator/scenario-clips/*.json` (`arms_crossing`, `hand_on_thigh`, `sit_on_floor`, `stand_up`) | Authored in this repository | Apache-2.0 | Standard Apache-2.0 | Project's own authored scenario clips. | [`LICENSE`](../LICENSE) |
| `tools/visual-clip-generator/demo-clips/*.props.json` | Authored in this repository | Apache-2.0 | Standard Apache-2.0 | Primitive prop box specifications. | [`LICENSE`](../LICENSE) |
| `tools/visual-clip-generator/demo-clips/{moving_chair,parkour,parkour-repaired,pose_puppet}.json` | Converted from outputs of `NVlabs/motionbricks` `mmm_v6_soma_fp32.onnx` driven by project-authored target poses (`parkour-repaired.json` adds hand-authored vault keyframes) | Derived output of a model under the **NVIDIA Open Model Agreement** (plus project-authored pose/keyframe contributions) | Kept with disclosure (owner decision 2026-12-30, §8) | Keyframe JSON clips only; no model weights or raw ONNX tensors. | [`docs/validation/motionbricks-demos.md`](validation/motionbricks-demos.md) |
| `tools/unity-visual-check/Assets/VisualCheckData/*.{vrma,expected.json}` & `VisualCheckDataDemo/*.{vrma,expected.json}` | Generated in-repo by `tools/visual-clip-generator` from project-authored clips (`source-clip.json`, `source-clip-demo.json`) + fixture rest skeletons (`Seed-san`, `humanis-default`, `Sakurada_Fumiriya`) | Apache-2.0 (carries `Seed-san` rest-skeleton proportions; credit kept in `NOTICE`) | Credit for `Seed-san` preserved in `NOTICE` | Deterministic `.vrma` / `.expected.json` test exports; no meshes or textures. | [`LICENSE`](../LICENSE), [`NOTICE`](../NOTICE) |
| `fixtures/*/*.profile.json`, `fixtures/*/*.collision-profile.json`, `docs/validation/**/*.json`, `tests/VrmSomaRetarget.Tests/PublicApi.snapshot.txt` | Generated measurements, collision profiles, validation reports, and API snapshot in this repository | Apache-2.0 | Standard Apache-2.0 | Machine-generated metrics and JSON records. | [`LICENSE`](../LICENSE) |
| `fixtures/mixamo/synthetic-mixamo-clip.json` | 100% synthetic Mixamo-convention skeleton and 3-frame test clip authored in this repository (no Mixamo-licensed asset) | Apache-2.0 | Standard Apache-2.0 | Authored purely from public Mixamo bone-naming and local-axis conventions. | [`LICENSE`](../LICENSE), [`fixtures/mixamo/README.md`](../fixtures/mixamo/README.md) |
| `fixtures/bvh/synthetic-humanoid-walk.bvh` | 100% synthetic 23-joint (72-channel, 3-frame) BVH motion-capture test fixture authored in this repository | Apache-2.0 | Standard Apache-2.0 | Authored purely from the public BioVision BVH text specification. | [`LICENSE`](../LICENSE), [`fixtures/bvh/README.md`](../fixtures/bvh/README.md) |

## 5. Committed Demo Media (`docs/media/`, `docs/validation/unity-visual/*.gif`)

All seven committed media files are renders of the three demo characters: `Seed-san` (VRM Public
License 1.0, credit required), `humanis-default` (CC0 1.0), and `Sakurada_Fumiriya` (CC0 1.0).

| Path | Characters & Motion Source | Licence / Attribution notes |
| --- | --- | --- |
| `docs/media/demo-walk.gif`, `demo-walk-single.gif`, `demo-walk.mp4`, `demo-walk-poster.png` | `Seed-san`, `humanis-default`, `Sakurada_Fumiriya` on project-authored `source-clip-demo.json` (with `--soma77` Apache-2.0 relaxed hands; `humanis-default` skirt simulated locally with licensed Obi 7.2 — no Obi files redistributed) | Project media (Apache-2.0) depicting `Seed-san`; required credit `"Seed-san by VirtualCast, Inc. — https://vrm.dev/licenses/1.0/"` carried in `README.md` and `NOTICE`. |
| `docs/validation/unity-visual/motionbricks-pose-puppet.gif`, `motionbricks-moving-chair.gif`, `motionbricks-parkour.gif` | Same three characters on MotionBricks-generated demo clips (`pose_puppet`, `moving_chair`, `parkour` with `--soma77`; `pose_puppet` and `moving_chair` rendered with local Obi 7.2 on `humanis-default`, `parkour` with VRM spring bones) | Project media depicting `Seed-san` (credit in `README.md` and `NOTICE`) and MotionBricks model-generated motion (kept with disclosure, owner decision 2026-12-30 (§8)). |

## 6. Development and Validation Tool Dependencies (Not Bundled in Library)

These dependencies are used only by CI/local validation scripts and are **not** linked into or
shipped with `VrmSomaRetarget`:

| Tool | Packages / Licenses |
| --- | --- |
| `tests/VrmSomaRetarget.Tests` | `Microsoft.NET.Test.Sdk` (MIT), `xunit` / `xunit.runner.visualstudio` (Apache-2.0) |
| `tools/gltf-validate` | `gltf-validator` `2.0.0-dev.3.10` (Apache-2.0) |
| `tools/three-vrm-check` | `@pixiv/three-vrm` `3.7.0` (MIT), `@pixiv/three-vrm-animation` `3.7.0` (MIT), `three` `0.188.0` (MIT) |
| `tools/unity-visual-check` (local-only) | `UniVRM` `v0.131.4` (`com.vrmc.vrm`, `com.vrmc.gltf`, MIT), `lilToon` `2.4.1` (MIT), Unity Editor packages (Unity Terms of Service) |
| `unity/com.sangingeum.vrm-soma-retarget/Runtime/Plugins/` (UPM package) | Microsoft .NET BCL assemblies bundled for Unity's `.NET Standard 2.1` profile: `System.Text.Json 10.0.16`, `System.IO.Pipelines 10.0.16`, `System.Text.Encodings.Web 10.0.16`, `Microsoft.Bcl.AsyncInterfaces 10.0.16`, `System.Runtime.CompilerServices.Unsafe 6.1.2` (all MIT, Microsoft; recorded in `Third Party Notices.md`) |

## 7. Explicitly NOT Redistributed in This Repository

The following third-party assets are **never committed** and **never packaged**:

- **MotionBricks SOMA ONNX model & checkpoints** (`NVlabs/motionbricks` `mmm_v6_soma_fp32.onnx`,
  757,864,273 bytes, Hugging Face `nvidia/MotionBricks` — **NVIDIA Open Model Agreement**).
  Obtained externally for local reproduction per [`docs/REPRODUCIBLE-VALIDATION.md`](REPRODUCIBLE-VALIDATION.md).
- **Kimodo model checkpoints & full LFS motion samples** (`NVlabs/ProtoMotions` full `output.npz`,
  NVIDIA Open Model License).
- **Obi Cloth 7.2** (paid Unity Asset Store package — `tools/unity-visual-check/Assets/Obi/` and
  `Assets/csc.rsp` are git-ignored).
- **SOMA-X optional body backends** (SMPL, MANO, MHR, Anny — not used and not redistributed).

## 8. Owner decisions (2026-12-30)

The two open licensing questions recorded in this audit were put to the owner on 2026-12-30 and
decided:

1. **NVIDIA Open Model Agreement (NOMA) derived outputs — kept with disclosure.** The tracked
   derived outputs (§3, §4: `fixtures/producers/motionbricks-pred-global-motions.npz`,
   `fixtures/producers/kimodo-somaskel77.npz`, the four MotionBricks demo-clip JSONs and their
   GIF renders) stay in the repository with the disclosures recorded in this document and in
   `NOTICE`. No model weights are committed and none ship in the NuGet package.
2. **VRM Public License 1.0 — verbatim copy archived.** The English canonical text is archived at
   [`fixtures/VRM-Public-License-1.0.txt`](../fixtures/VRM-Public-License-1.0.txt) (source
   <https://vrm.dev/en/licenses/1.0/>, archived 2026-12-30) and is linked from
   `fixtures/Seed-san/LICENCE.md` and `fixtures/VRM1_Constraint_Twist_Sample/LICENCE.md`.
