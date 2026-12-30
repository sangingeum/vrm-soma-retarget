# Technical Survey: NVIDIA Humanoid & SOMA Ecosystem

**Date:** 2026-12-31
**Scope:** Evaluation of NVIDIA's current open humanoid body, motion-generation, motion-estimation, dataset, retargeting, and whole-body-control works against `vrm-soma-retarget` (`0.1.0` 1.0 API candidate surface, 149 public types / 13 namespaces) and downstream Unity VRM character-simulation hosts.
**Status:** Survey & decision record (no code changes, no new dependencies).

> **Executive takeaway:** Across 2025–2026, NVIDIA's humanoid research stack converged on **SOMA** — specifically the **77-joint `somaskel77` skeleton** (`NVlabs/SOMA-X` + `nv-tlabs/kimodo`) — as its shared intermediate human-motion representation across motion diffusion (`Kimodo`, `ARDY`), latent in-betweening (`MotionBricks`), monocular video capture (`GEM-X`), large-scale optical mocap (`BONES-SEED`), GPU physics RL (`ProtoMotions`), and robot retargeting (`NVIDIA/soma-retargeter` → `GR00T-WholeBodyControl`).
>
> This convergence **validates rather than disrupts** `vrm-soma-retarget`'s architecture. Every valuable NVIDIA technology in this survey enters **strictly as an external Motion Producer** (feeding `VrmSomaRetarget.Producers` or `VrmSomaRetarget.Bvh`), leaving the engine-independent Canonical Humanoid, Retarget Core, contact/quality passes, animation compression, VRMA exporter, and Unity Runtime package untouched.

---

## 1. Architectural Invariant: What Stays Untouched

Before evaluating individual projects, the architectural boundary is fixed:

- **What stays untouched in `vrm-soma-retarget`:**
  - `Canonical` (`HumanoidJoint`, `Skeleton`, `Pose`, `QuaternionMath`, `SimdQuaternionMath`, `DiagnosticCodes`).
  - `Retarget` (`RetargetCore`, `TransferClip`, `BatchRetargeter`, `SkeletonCache` / `RestPoseCache` / `PoseCache`, `AnimationCompressor` / `CompressedClip`, `RuntimePoseBuffer`, `RuntimeClipPlayer`, `RuntimeClipCrossfader`, `CharacterRetargetProfile`, `RuntimeDiagnosticsCollector`, and all opt-in quality passes: `FootContactSolver`, `HandContactSolver`, `TwoHandConstraint`, `ContactBlender`, `BodyOrientationCoordinator`, `CollisionAwarenessSolver`, `MotionSmoother`, `JointLimitSolver`).
  - `Vrm` / `Vrma` (`VrmAdapter` 1.0 & 0.x, `VrmaReader`, `VrmaExporter`) and source adapters (`SomaAdapter`, `Soma77Adapter`, `MixamoAdapter`, `BvhReader`, `CustomSkeletonAdapter`, `AutoBoneMapper`, `BoneMappingOverride`).
  - `unity/com.sangingeum.vrm-soma-retarget` (`VrmSomaRetarget.Unity.Runtime`, optional `VrmSomaRetarget.Unity.UniVrm`, `UnityHumanoidAdapter`, `UnityJobPoseSampler`, `VrmSomaRetarget.Unity.Editor`).
- **How any adopted NVIDIA work integrates:**
  - **Zero Python, PyTorch, Warp, CUDA, or ONNX runtime dependencies** enter `src/VrmSomaRetarget` or the UPM package.
  - Upstream NVIDIA generators (`Kimodo`, `MotionBricks`, and potentially `ARDY` or `GEM-X` later) run **outside** the C# library (offline authoring pipeline or an optional external inference service) and emit standard SOMA-30 / `somaskel77` `.npz` / `.bvh` / tensor streams consumed through `VrmSomaRetarget.Producers` or `VrmSomaRetarget.Bvh`.
  - No NVIDIA robotics framework (`NVIDIA/soma-retargeter`, `ProtoMotions`, `GR00T-WholeBodyControl`, `IsaacLab`) replaces our kinematic retargeter or Unity runtime playback layer.

---

## 2. Executive Summary & Adoption Matrix

| Project | Role in NVIDIA Stack | Skeletons & Formats | Code / Weights / Data Licence | Commercial Use? | Relation to `vrm-soma-retarget` | Decision (`vrm-soma-retarget` & Downstream Hosts) |
| --- | --- | --- | --- | --- | --- | --- |
| [**NVlabs/SOMA-X**](https://github.com/NVlabs/SOMA-X) | Canonical body/hand/skeleton layer | 77-joint default (`somaskel77`) / 78-joint legacy; `.npz`, `.usda`, `SOMA_procedural_transforms.json`, `.bvh` | Code & native SOMA assets: **Apache-2.0**; optional SMPL/SMPL-X/MANO backends: **third-party restricted** | **Yes** (native SOMA only; exclude SMPL/MANO) | **Complement (spec authority)** — rest-pose reference (`SomaRestReference.SomaXv020`) already restated | **Adopt selectively (spec tracking only)** — already integrated at v0.2.0; do not add `py-soma-x` runtime dep |
| [**nv-tlabs/kimodo**](https://github.com/nv-tlabs/kimodo) | Offline controllable kinematic motion diffusion (text + keyframes/paths/end-effectors) | `somaskel77` (77-joint SOMA), Unitree G1 (34-joint), SMPL-X (22-joint); `.npz`, `.bvh`, CSV | Code & skeleton assets: **Apache-2.0**; SOMA/G1 weights: **NVIDIA Open Model License**; SMPL-X weights: **R&D only**; text encoder: **Meta Llama 3 Community License** | **Yes** for `Kimodo-SOMA-RP` outputs (with attribution & Llama 3 compliance); **No** for SMPL-X | **Complement (offline Motion Producer)** — `KimodoNpzReader` & `Soma77Adapter` already read `somaskel77` | **Adopt NOW (offline Animation Library authoring)** — use `Kimodo-SOMA-RP` only; never SMPL-X |
| [**NVlabs/motionbricks**](https://github.com/NVlabs/motionbricks) | Modular latent in-betweening / pose-conditioned generation (ONNX) | 30-joint SOMA-RP, Unitree G1; ONNX `pred_global_motions` `(4*N, 366)` float32, `.bvh` | Code: **Apache-2.0**; SOMA/G1 ONNX weights: **NVIDIA Open Model Agreement**; sample BVHs: **Evaluation only** | **Yes** for ONNX inference outputs (with attribution); **No** for sample BVHs | **Complement (existing Motion Producer)** — `SomaMotionBricksDecoder` already integrated & validated | **Adopted NOW** — keep for lightweight CPU/ONNX offline transitions; expand fingers via `--soma77` |
| [**nv-tlabs/ardy**](https://github.com/nv-tlabs/ardy) | Streaming real-time autoregressive motion diffusion (~33 ms latency) | `somaskel77` / 30-joint SOMA, Unitree G1; `.npz` (`posed_joints`, `global_rot_mats`, `local_rot_mats`, `foot_contacts`), `.bvh` | Code: **Apache-2.0**; weights: **NVIDIA Open Model License** (check per-card Hugging Face terms + optional Llama encoder) | **Yes** (code + NOMA weights with attribution; verify per checkpoint) | **Complement (future streaming Motion Producer)** — fits behind `Producers` → `RetargetCore` → `RuntimePoseBuffer` | **Adopt LATER (Watch / Phase 2+ streaming seam)** — top candidate if live GPU streaming motion is ever needed |
| [**NVlabs/GEM-X**](https://github.com/NVlabs/GEM-X) | Monocular RGB video → 3D whole-body + hand SOMA motion | 77-joint SOMA (`somaskel77`) with hands & global camera trajectory; `.npz`, `.bvh` | Code: **Apache-2.0**; weights: **NVIDIA Open Model License**; optional vision backbones (e.g. DINOv3/SAM parts): **separate third-party notices** | **Conditional** — audit `ATTRIBUTIONS.md` / backbone licences before commercial use | **Complement (offline video-to-mocap Producer)** — `.bvh` already works via `BvhReader`; `.npz` needs small reader if adopted | **Adopt LATER (Watch / authoring tooling)** — high value for turning reference videos into VRM animations once backbone licences are cleared |
| [**bones-studio/seed**](https://huggingface.co/datasets/bones-studio/seed) (**BONES-SEED**) | 142k-clip / 288-hr optical mocap dataset (120 fps, 500+ actors, text captions) | `somaskel77` BVH (`SOMA Uniform` & `SOMA Proportional`), Unitree G1 | **Gated custom licence (`bones-seed-license`)** — free only for non-profit academic or qualifying early-stage startups; redistribution prohibited | **No** without paid commercial licence (unless qualifying startup within limits) | **Complement (external offline corpus)** — `BvhReader` already parses `somaskel77` BVH | **Do NOT adopt into repo or shipping assets** — optional local R&D test corpus only if licence-eligible |
| [**NVlabs/ProtoMotions**](https://github.com/NVlabs/ProtoMotions) | GPU physics simulation & RL training (DeepMimic, AMP, ASE, MaskedMimic, FSQ/GPC) | SMPL/SMPL-X, SOMA, Unitree H1/G1; IsaacLab / IsaacGym / MuJoCo / Newton | Code: **Apache-2.0**; weights: **NVIDIA Open Model License**; training datasets & some MaskedMimic artifacts: **restricted / CC BY-NC-SA** | **Partial** (framework code yes; datasets & some research artifacts restricted) | **Orthogonal (Python/GPU RL research stack)** — does not fit C# Unity kinematic runtime | **Do NOT adopt** — keep kinematic retarget + contact IK + collision awareness in Unity; watch only if full RL ragdoll physics is ever scoped |
| [**NVIDIA/soma-retargeter**](https://github.com/NVIDIA/soma-retargeter) | SOMA BVH → physical humanoid robot trajectories (Newton + Warp) | Input: SOMA BVH; Output: robot joint CSVs (`joint_pos.csv`, `body_pos.csv`, `body_quat.csv`) for G1/H2/T1/Agibot | Code: **Apache-2.0** | **Yes** (code) | **Orthogonal (opposite direction: SOMA → robots)** — no VRM, no C#/Unity | **Do NOT adopt (Ignore)** — algorithmic reference only for contact/limit ideas |
| [**NVlabs/GR00T-WholeBodyControl**](https://github.com/NVlabs/GR00T-WholeBodyControl) (**GEAR-SONIC**) | Humanoid robot whole-body control foundation policies | Robot-DOF CSVs → Isaac Lab `.pkl` motion libs (`root_trans_offset`, `root_rot`, `pose_aa`/`dof`, 29-DOF G1, 30 fps) | Code: **Apache-2.0**; weights: **NVIDIA Open Model License** | **Yes** (code + NOMA weights with attribution) | **Orthogonal (physical robot deployment)** — robot-DOF-specific, not VRM humanoid | **Do NOT adopt (Ignore)** — outside VRM / game-character domain |
| [**isaac-sim/IsaacLab**](https://github.com/isaac-sim/IsaacLab) & [**NVlabs/HOVER**](https://github.com/NVlabs/HOVER) | Robotics RL simulation platform & multi-mode robot control distillation | Robot URDF/USD embodiments (H1, G1, etc.) | IsaacLab: **BSD-3-Clause** / **Apache-2.0** (requires Isaac Sim EULA); HOVER: research/AMASS-dependent | **Restricted by Isaac Sim EULA / AMASS** | **Orthogonal (robotics simulator infrastructure)** | **Do NOT adopt (Ignore)** |

---

## 3. Per-Project Technical Evaluation

### 3.1 `NVlabs/SOMA-X` — Unified Parametric Human Body & Skeleton Layer

- **Links:** [GitHub (`NVlabs/SOMA-X`)](https://github.com/NVlabs/SOMA-X) · [Docs](https://nvlabs.github.io/SOMA-X/) · [Hugging Face (`nvidia/SOMA-X`)](https://huggingface.co/nvidia/SOMA-X)
- **What it is & architecture:** NVIDIA's open unification layer mapping heterogeneous parametric human models (SMPL, SMPL-X, MHR, Anny, GarmentMeasurements) onto one canonical mid-LOD mesh topology (e.g., 18,056 vertices) and one standardized skeletal rig. Native units are centimetres, `+Y` up, `+Z` forward, right-handed.
- **Skeletons & data formats:**
  - **77 controllable joints (`somaskel77`)** by default in `SOMALayer` (plus a legacy **78-joint** public rig when `enable_procedural_transforms=False` prunes auxiliary twist joints and re-aggregates skinning weights).
  - Declarative twist sidecar `SOMA_procedural_transforms.json` paired with `SOMA_template_rig.usda` (`local_x_euler` / `local_x_swing_twist`, sparse COO matrices, evaluation order).
  - Neutral shape/topology assets stored as pickle-free `.npz` (`SOMA_neutral.npz`); motion interchange via `.npz` and `.bvh`.
- **Licence & commercial use:** Code and native SOMA runtime assets are **Apache-2.0** (commercially usable). Optional third-party identity backends (SMPL, SMPL-X, MANO) are **not** covered and must be supplied under their own restrictive licences.
- **VRM / SOMA compatibility:** Upstream specification authority for `SomaRestReference.SomaXv020` (already restated in `SomaAdapter`, documented in [`docs/MATH.md`](../MATH.md) §§1, 4, Appendix A.2) and the 77-joint finger-articulated layout (`Soma77Adapter`).
- **Replace or complement:** **Complement (upstream specification only).** `py-soma-x` is a Python/PyTorch mesh-deformation library; `vrm-soma-retarget` operates directly on VRM meshes in C#/.NET/Unity and does not need SOMA-X's mesh layer at runtime.
- **Adoption decision:** **Adopt selectively (spec tracking only).** Track SOMA-X minor releases (`v0.2.x` / `v0.3.x`) only if rest-pose offsets or joint names change; never take a runtime dependency on `py-soma-x` or SMPL/MANO backends.

### 3.2 `nv-tlabs/kimodo` — Controllable Kinematic Motion Diffusion

- **Links:** [GitHub (`nv-tlabs/kimodo`)](https://github.com/nv-tlabs/kimodo) · [Hugging Face (`nvidia/Kimodo-v1`)](https://huggingface.co/collections/nvidia/kimodo-v1)
- **What it is & architecture:** Kinematic motion diffusion model from NVIDIA Toronto AI Lab generating 3D human and humanoid motions from text prompts combined with dense or sparse kinematic constraints (full-body keyframes, end-effector positions/rotations, 2D ground paths, 2D waypoints). In March 2026, Kimodo standardized model I/O on the 77-joint **`somaskel77`** skeleton.
- **Skeletons & data formats:**
  - `Kimodo-SOMA-RP` (trained on 700-hr Bones RigPlay 1) and `Kimodo-SOMA-SEED` (trained on BONES-SEED): 77-joint `somaskel77` `.npz` (`posed_joints [T,77,3]`, `global_rot_mats [T,77,3,3]`, `local_rot_mats [T,77,3,3]`, `foot_contacts [T,4]` or `[T,6]`, `smooth_root_pos`, `global_root_heading`) and `.bvh`.
  - `Kimodo-G1-RP` / `Kimodo-G1-SEED`: 34-joint Unitree G1 (`qpos` CSV/NPZ).
  - `Kimodo-SMPLX-RP`: 22-joint SMPL-X (AMASS-style NPZ).
- **Licence & commercial use:**
  - Code & skeleton assets (`somaskel77_standard_tpose.bvh`, `relaxed_hands_rest_pose.npy`): **Apache-2.0** (already tracked & attributed in [`NOTICE`](../../NOTICE) and [`docs/LICENSES.md`](../LICENSES.md)).
  - `Kimodo-SOMA-RP` / `Kimodo-G1-*` checkpoints: **NVIDIA Open Model License** (commercial use permitted, outputs owned by user, attribution required).
  - `Kimodo-SMPLX-RP`: **R&D use only** due to SMPL-X restrictions — **do not use commercially**.
  - Runtime text encoder dependency: `meta-llama/Meta-Llama-3-8B-Instruct` (requires accepting the **Meta Llama 3 Community License** on Hugging Face).
- **VRM / SOMA compatibility:** **First-class native match.** `KimodoNpzReader` already decodes both 30-joint (`Clip`) and full 77-joint (`Clip77`, driving all 30 VRM finger bones) Kimodo `.npz` files with `TposeRelative` + `ProducerTpose` semantics, and `Soma77Adapter` uses Kimodo's Apache-2.0 `relaxed_hands_rest_pose.npy` template ([`docs/validation/producers.md`](../validation/producers.md)).
- **Replace or complement:** **Complement (offline Motion Producer).** Generates authored clips offline that enter `KimodoNpzReader` → `TransferClip` / `BatchRetargeter` → `AnimationCompressor` (`CompressedClip`) / `VrmaExporter`.
- **Adoption decision:** **Adopt NOW for offline host animation-library authoring** (`Kimodo-SOMA-RP` only). Text + waypoint/keyframe conditioning is directly useful for creating everyday character behaviors (walking paths, sitting, reaching, gestures) offline and baking them into compressed or `.vrma` assets with zero runtime GPU cost.

### 3.3 `NVlabs/motionbricks` — Modular Latent Motion In-Betweening (ONNX Baseline)

- **Links:** [GitHub (`NVlabs/motionbricks`)](https://github.com/NVlabs/motionbricks) · [Hugging Face (`nvidia/MotionBricks`)](https://huggingface.co/nvidia/MotionBricks)
- **What it is & architecture:** SIGGRAPH 2026 modular latent generative model (pose tokenizer + pose predictor + root predictor) for real-time motion generation and pose-to-pose in-betweening conditioned on context frames and target poses. Ships ready-to-run **ONNX** models (`mmm_v6_soma_fp32.onnx`, ~758 MB) runnable via ONNX Runtime / TensorRT without PyTorch.
- **Skeletons & data formats:** 30-joint SOMA-RP (`pred_global_motions` `(4 * pred_num_tokens, 366)` float32: root xyz + cos/sin yaw, 29 positions, 30 absolute 6D rotations, 30 velocities, 4 foot contacts at 30 Hz) and Unitree G1.
- **Licence & commercial use:** Code **Apache-2.0**; SOMA/G1 ONNX models **NVIDIA Open Model Agreement** (commercial use permitted, outputs owned by user, attribution required); bundled sample `.bvh` motions carry the **NVIDIA Sample Data Evaluation License** (evaluation only — never ship).
- **VRM / SOMA compatibility:** **Already integrated and validated** via `SomaMotionBricksDecoder` (3-frame boundary trim, contact clamping, endpoint guide correction) plus `Soma77Adapter` relaxed-hand expansion ([`docs/validation/motionbricks.md`](../validation/motionbricks.md), [`docs/validation/motionbricks-demos.md`](../validation/motionbricks-demos.md)).
- **Replace or complement:** **Complement (existing Motion Producer).**
- **Adoption decision:** **Adopted NOW (keep as lightweight CPU/ONNX transition generator).** Complements Kimodo: MotionBricks runs on CPU ONNX without a Llama 3 text encoder and excels at short pose-to-pose transitions, whereas Kimodo handles text/path-conditioned whole clips with native 77-joint finger motion.

### 3.4 `nv-tlabs/ardy` — Real-Time Streaming Autoregressive Motion Diffusion

- **Links:** [GitHub (`nv-tlabs/ardy`)](https://github.com/nv-tlabs/ardy) · [Hugging Face (`nvidia` collection)](https://huggingface.co/nvidia)
- **What it is & architecture:** SIGGRAPH streaming 3D human/humanoid motion generator (~33 ms frame latency) combining autoregressive diffusion with a hybrid representation (explicit root trajectory + latent body embedding). Supports online text prompt switching and long-horizon kinematic constraints (root trajectories, keyframes, sparse joint positions/rotations).
- **Skeletons & data formats:** SOMA (`somaskel77` / 30-joint SOMA via `py-soma-x`, 20/25/30 fps variants) and Unitree G1; exports `.npz` (`posed_joints`, `global_rot_mats`, `local_rot_mats`, `foot_contacts`, `root_positions`, `smooth_root_pos`) and `.bvh`.
- **Licence & commercial use:** Code **Apache-2.0**; pretrained checkpoints **NVIDIA Open Model License** (commercial use permitted with attribution; verify individual Hugging Face model cards and any optional Llama text-encoder terms before commercial deployment).
- **VRM / SOMA compatibility:** **High.** Because ARDY shares the Kimodo/SOMA `.npz` and `.bvh` vocabulary, offline ARDY `.npz` dumps are closely aligned with `KimodoNpzReader` / `BvhReader`. For real-time streaming, ARDY would connect strictly as a **streaming Motion Producer adapter** emitting per-frame `SomaPose` / `Soma77Pose` into `RetargetCore.Transfer` → `RuntimePoseBuffer` + causal `MotionSmoother.StepBuffer` + live `HandContactSolver.SolveBuffer` / `CollisionAwarenessSolver.ResolveBuffer`.
- **Replace or complement:** **Complement (future Motion Producer adapter).** Must **not** replace `Canonical`, `RetargetCore`, or `RuntimePoseBuffer`.
- **Adoption decision:** **Adopt LATER (Watch / Phase 2+ optional streaming producer).** Do not add an ARDY live inference dependency before a host's clip-library runtime (`RuntimeClipCrossfader` + `CompressedClip` + `UnityJobPoseSampler`) hits a concrete expressiveness ceiling. Once a live GPU/ONNX streaming server or local TensorRT runtime is justified, ARDY is the #1 candidate because of its ~33 ms latency and native SOMA schema.

### 3.5 `NVlabs/GEM-X` — Monocular Video to Whole-Body SOMA Motion

- **Links:** [GitHub (`NVlabs/GEM-X`)](https://github.com/NVlabs/GEM-X) · [Hugging Face (`nvidia/GEM-X`)](https://huggingface.co/nvidia/GEM-X)
- **What it is & architecture:** Generalist monocular video-to-3D whole-body and hand pose/motion estimation framework handling dynamic moving cameras and reconstructing global world-space motion directly into the SOMA skeleton.
- **Skeletons & data formats:** **77-joint SOMA (`somaskel77`)** including wrists/fingers and global root trajectories, exported as `.npz` and SOMA `.bvh`.
- **Licence & commercial use:** Code **Apache-2.0**; pretrained weights **NVIDIA Open Model License**. **Compliance caveat:** optional vision backbones or third-party components (e.g., Meta DINOv3 / SAM-derived pieces documented in `ATTRIBUTIONS.md` / `LICENSES/`) carry independent licence terms that must be verified before using GEM-X in a commercial asset pipeline.
- **VRM / SOMA compatibility:** **Very High.** GEM-X `.bvh` exports map directly into `BvhReader` (`BvhNamingConvention.Soma`) today, and a lightweight `GemXNpzReader` under `VrmSomaRetarget.Producers` would be trivial if direct `.npz` ingestion is desired later. Because GEM-X predicts finger poses directly in SOMA-77, it transfers straight onto VRM's 30 finger bones via `Soma77Adapter` / `BvhReader`.
- **Replace or complement:** **Complement (offline video-to-mocap Producer).**
- **Adoption decision:** **Adopt LATER (Watch / offline content-authoring tool).** Valuable whenever custom animations are easier to film on a phone/webcam than prompt via text (e.g., specific everyday gestures or seated interactions), subject to clearing third-party vision-backbone licences for commercial output.

### 3.6 `bones-studio/seed` (BONES-SEED) — Large-Scale SOMA Optical Mocap Dataset

- **Links:** [Hugging Face (`bones-studio/seed`)](https://huggingface.co/datasets/bones-studio/seed) · [Bones Studio](https://bones.studio/)
- **What it is & architecture:** Enterprise-grade optical motion-capture dataset containing 142,000+ annotated clips (~288 hours at 120 fps across 500+ actors) covering locomotion, daily activities, object interactions, and whole-body motions, with up to 6 text descriptions and fine-grained temporal labels per clip.
- **Skeletons & data formats:** **77-joint SOMA (`somaskel77`) BVH** in two variants — `SOMA Uniform` (shared standardized skeleton) and `SOMA Proportional` (per-actor body proportions) — plus Unitree G1 conversions.
- **Licence & commercial use:** **Gated custom licence (`bones-seed-license`)**. Free access is strictly limited to (1) non-profit academic scientific research for open publication, or (2) qualifying early-stage startups below Bones Studio's defined revenue/funding caps. **Redistribution of dataset files and general commercial use are prohibited** without a separate paid commercial licence (`licensing@bones.studio`).
- **VRM / SOMA compatibility:** Format-compatible with `BvhReader` (`BvhNamingConvention.Soma`), and directly aligned with `Soma77Adapter`.
- **Replace or complement:** **Complement (external offline test/training corpus only).**
- **Adoption decision:** **Do NOT adopt into `vrm-soma-retarget` or shipping host assets.** Never commit BONES-SEED clips or derived outputs into the public repository. Only use locally for private R&D stress testing if explicitly eligible under `bones-seed-license` (or under a purchased commercial licence).

### 3.7 `NVlabs/ProtoMotions` — GPU Physics Simulation & RL Character Control

- **Links:** [GitHub (`NVlabs/ProtoMotions`)](https://github.com/NVlabs/ProtoMotions)
- **What it is & architecture:** GPU-accelerated simulation and reinforcement-learning framework (supporting IsaacLab, IsaacGym, MuJoCo, and Newton) for training physically simulated humanoids via DeepMimic, AMP, ASE, MaskedMimic, and discrete-latent FSQ/GPC controllers, plus PyRoki retargeting utilities.
- **Skeletons & data formats:** SMPL / SMPL-X, SOMA (`somaskel77`), Unitree H1 and G1; PyTorch checkpoints, simulator motion libraries, and `.npz` reference motions.
- **Licence & commercial use:** Code **Apache-2.0**; pretrained checkpoints **NVIDIA Open Model License**; underlying training datasets (AMASS, BONES-SEED) and robot meshes carry separate restricted terms, and some MaskedMimic academic artifacts carry CC BY-NC-SA 4.0 terms.
- **VRM / SOMA compatibility:** Consumes and produces SOMA-compatible motion files (this repo's 32-frame Kimodo test slice originated from a Kimodo sample hosted in `ProtoMotions`), but its core runtime is a GPU RL physics simulator in Python — incompatible with a lightweight C# Unity runtime running dozens of VRM avatars.
- **Replace or complement:** **Orthogonal (offline physics RL research stack).** Does **not** replace `RetargetCore`, `FootContactSolver`, `HandContactSolver`, or `CollisionAwarenessSolver`.
- **Adoption decision:** **Do NOT adopt** for `vrm-soma-retarget` or downstream character runtimes. Unity character animation stays deterministic, kinematic, and CPU-cheap (`0.82 ms/tick` for 500 characters in [`docs/validation/benchmarks.md`](../validation/benchmarks.md)).

### 3.8 `NVIDIA/soma-retargeter` — SOMA-to-Robot Retargeter (Newton + Warp)

- **Links:** [GitHub (`NVIDIA/soma-retargeter`)](https://github.com/NVIDIA/soma-retargeter)
- **What it is & architecture:** Python library built on **Newton** and **NVIDIA Warp** that scales SOMA BVH human motions to robot limb proportions, runs frame-by-frame IK with contact stabilization and joint-limit clamping, and exports actuated robot trajectories.
- **Skeletons & data formats:** Input: SOMA BVH (`somaskel77`). Output: robot CSV trajectories (`joint_pos.csv`, `body_pos.csv`, `body_quat.csv`) for Unitree G1/H2, Booster T1, Agibot X2Ultra/A3T3, etc.
- **Licence & commercial use:** **Apache-2.0** (code).
- **VRM / SOMA compatibility:** **Opposite direction.** Converts `SOMA → Robot URDF/CSV`, whereas `vrm-soma-retarget` converts `SOMA / Mixamo / BVH / Custom / Unity Humanoid ↔ Canonical Humanoid ↔ VRM 1.0/0.x / VRMA / Unity`. Has zero VRM/glTF/Unity support and requires Python + Warp.
- **Replace or complement:** **Neither — orthogonal sibling.** Useful only as an open-source algorithmic reference if we ever compare IK/contact heuristics.
- **Adoption decision:** **Do NOT adopt (Ignore).**

### 3.9 `NVlabs/GR00T-WholeBodyControl` (GEAR-SONIC) — Robot Whole-Body Control

- **Links:** [GitHub (`NVlabs/GR00T-WholeBodyControl`)](https://github.com/NVlabs/GR00T-WholeBodyControl) · [Hugging Face (`nvidia/GEAR-SONIC`)](https://huggingface.co/nvidia/GEAR-SONIC)
- **What it is & architecture:** Unified platform for training and deploying whole-body humanoid robot controllers (`GEAR-SONIC`). Ingests SOMA-retargeted robot CSVs via `convert_soma_csv_to_motion_lib.py` into Isaac Lab `.pkl` motion libraries (`root_trans_offset`, `root_rot`, `pose_aa`/`dof`, 30 fps) for physical robot actuation (e.g., 29-DOF Unitree G1).
- **Licence & commercial use:** Code **Apache-2.0**; weights **NVIDIA Open Model License**.
- **VRM / SOMA compatibility:** **Low / Indirect.** Operates downstream of `soma-retargeter` in robot-specific 29-DOF joint spaces, not humanoid avatar animation.
- **Replace or complement:** **Orthogonal (physical robotics deployment).**
- **Adoption decision:** **Do NOT adopt (Ignore).**

### 3.10 Adjacent NVIDIA Robotics Infrastructure (`IsaacLab`, `HOVER`)

- **`isaac-sim/IsaacLab`** ([GitHub](https://github.com/isaac-sim/IsaacLab), BSD-3-Clause / Apache-2.0, requires NVIDIA Isaac Sim EULA) and **`NVlabs/HOVER`** ([GitHub](https://github.com/NVlabs/HOVER), multi-mode humanoid robot policy distillation, AMASS-dependent) target GPU robot policy training rather than VRM avatar animation. **Decision: Do NOT adopt (Ignore).**

---

## 4. Licence & Commercial-Use Compliance Summary

NVIDIA's 2026 humanoid releases consistently separate **code**, **model weights**, and **datasets/third-party backbones**. For commercial use in downstream host applications or games:

1. **Green (clean for commercial shipping with standard notices):**
   - **Apache-2.0 code & skeleton assets:** `vrm-soma-retarget`, `SOMA-X` native assets, `Kimodo` skeleton assets (`somaskel77_standard_tpose.bvh`, `relaxed_hands_rest_pose.npy`), `MotionBricks`/`ARDY`/`GEM-X` inference code.
   - **NVIDIA Open Model License / Agreement (`NOMA`) generated outputs:** Explicitly permits commercial use and derivative models; NVIDIA claims **no ownership** over model outputs. Preserve the required `NOTICE` / attribution statement if redistributing model weights or derivatives. Applies to `MotionBricks` SOMA ONNX weights, `Kimodo-SOMA-RP` checkpoints, and `ARDY` SOMA checkpoints (always verify the exact Hugging Face model card before deployment).
2. **Yellow (audit before commercial pipeline use):**
   - **Text encoders & vision backbones:** `Kimodo` (and some `ARDY` configs) depend on `meta-llama/Meta-Llama-3-8B-Instruct` (**Meta Llama 3 Community License** — check commercial thresholds and notice terms). `GEM-X` includes optional third-party vision backbones (DINOv3 / SAM-derived components) — audit `ATTRIBUTIONS.md` / `LICENSES/` before using GEM-X outputs commercially.
3. **Red (never ship / exclude from commercial assets):**
   - `Kimodo-SMPLX-RP` checkpoints and `SOMA-X` SMPL / SMPL-X / MANO identity backends (**R&D only / third-party restricted**).
   - `MotionBricks` bundled sample BVHs (**NVIDIA Sample Data Evaluation License** — evaluation only).
   - `BONES-SEED` dataset files (**`bones-seed-license`** — gated, no redistribution, commercial use prohibited outside qualifying startup limits without a paid Bones Studio licence).
   - `AMASS` / `MaskedMimic` CC BY-NC-SA artifacts.

---

## 5. Replace vs Complement: Architecture Verdict

| Current `vrm-soma-retarget` Layer | Could any NVIDIA project replace it? | Verdict |
| --- | --- | --- |
| **Canonical Humanoid (`Canonical`, `Mapping`)** | `SOMA-X` defines a canonical 77-joint mesh/skeleton in Python, not a C# VRM/Unity/Mixamo/BVH intermediate layer. | **Keep.** `Canonical` bridges VRM 1.0/0.x, SOMA-30/77, Mixamo, BVH, Custom, and Unity Humanoid with zero Python/GPU dependencies. |
| **Retarget Core & Quality Passes (`Retarget`)** | `NVIDIA/soma-retargeter` targets physical robots (Warp/Python, no VRM); `ProtoMotions` requires GPU RL physics. | **Keep.** Our deterministic C# `RetargetCore`, `FootContactSolver`, `HandContactSolver`, `TwoHandConstraint`, `ContactBlender`, `BodyOrientationCoordinator`, `CollisionAwarenessSolver`, `MotionSmoother`, and `JointLimitSolver` have no C#/VRM equivalent in NVIDIA's stack. |
| **Performance & Runtime Playback (`BatchRetargeter`, Caches, `AnimationCompressor`, `RuntimeClipPlayer`, UPM + `UnityJobPoseSampler`)** | None of NVIDIA's repos ship a C#/.NET Standard 2.1 Unity Runtime playback, compression, or Job System layer. | **Keep.** Directly serves multi-character Unity runtimes (`0.82 ms/tick` for 500 characters; `14.96×` clip compression with `0 B` steady-state sample allocation). |
| **Motion Producers (`Producers`, `Bvh`)** | `Kimodo`, `MotionBricks`, `ARDY`, and `GEM-X` all produce motion **upstream** of this library in SOMA-30 / `somaskel77` format. | **Complement cleanly.** Every adopted generator plugs in strictly as an external producer emitting `.npz` / `.bvh` / streaming `SomaPose` frames — zero core redesign. |

---

## 6. Prioritized 6–12 Month Watchlist

Actions are strictly bounded to producer seams, spec hygiene, and licensing checks — **no speculative architecture changes**:

| Priority | Horizon | Target | Concrete Trigger & Action | Architectural Boundary |
| --- | --- | --- | --- | --- |
| **P0 (Now)** | 0–3 months | **`nv-tlabs/kimodo` (`Kimodo-SOMA-RP`)** + **`NVlabs/motionbricks`** | Use offline to author initial animation-library clips (`somaskel77` `.npz` → `KimodoNpzReader` → `TransferClip` / `AnimationCompressor` / `.vrma`). Keep `Kimodo-SMPLX-RP` and evaluation BVHs strictly excluded. | External offline authoring only; zero runtime dependency in `vrm-soma-retarget`. |
| **P1 (Watch)** | 3–6 months | **`nv-tlabs/ardy`** | Monitor for (a) ONNX / TensorRT export scripts, (b) non-Llama or lightweight text-conditioning options, and (c) stable `somaskel77` streaming frame schema. If a downstream host later requires real-time prompt-driven streaming motion on GPU, add a small streaming producer adapter feeding `SomaPose` / `Soma77Pose` into `RetargetCore` + `RuntimePoseBuffer`. | Producer adapter only (`VrmSomaRetarget.Producers`); `Canonical` and `RetargetCore` stay frozen. |
| **P1 (Watch)** | 3–6 months | **`NVlabs/GEM-X`** | Audit `ATTRIBUTIONS.md` / third-party vision-backbone licences for commercial video-to-mocap authoring. Test a real GEM-X `somaskel77` `.bvh` through `BvhReader`; add a minimal `GemXNpzReader` only if `.npz` carries richer fields (e.g., confidence/contacts) than `.bvh`. | Offline authoring tool + optional `Producers` reader; zero core changes. |
| **P2 (Maintain)** | 6–12 months | **`NVlabs/SOMA-X`** | Check release notes for any `somaskel77` rest-pose or joint-naming revision (`v0.3+`). Only add a new `SomaRestReference` enum value if upstream ships a breaking rest-pose change used by Kimodo/ARDY. | Additive rest-reference data only; SemVer-compatible. |
| **P3 (Ignore unless scope changes)** | 6–12+ months | **`ProtoMotions`**, **`BONES-SEED`**, **`soma-retargeter`**, **`GR00T-WholeBodyControl`**, **`IsaacLab`**, **`HOVER`** | No action unless a downstream host explicitly adds GPU RL ragdoll simulation (`ProtoMotions`) or purchases a commercial `BONES-SEED` dataset licence. Robotics repos stay permanently out of scope. | Out of scope for `vrm-soma-retarget`. |
