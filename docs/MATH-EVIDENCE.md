# Evidence for the Mathematics document

Generated evidence for [`docs/MATH.md`](MATH.md): the provenance and measurement tables,
worked numbers, acceptance-test numbers and rest-pose tables that the specification cites.

- Normative definitions, equations (E1–E34), rules and acceptance bars are in
  [`docs/MATH.md`](MATH.md). Every section number and heading below is the one MATH.md uses: a
  stub in MATH.md stands where a block moved, and the section numbers keep their meaning in
  both files.
- The evidence labels — **[DOC]**, **[DATA]**, **[DERIVED]**, **[NUM]**, **[ASSUMPTION]** — are
  defined in MATH §0.
- The blocks are verbatim from MATH.md at the split. The files, hashes and fixture profiles
  they name are in `fixtures/` and `docs/validation/`.

</br>

## 1. Sources and real data

### Official documentation

| Source | Used for | Link |
| --- | --- | --- |
| glTF 2.0 specification §3.4, §3.5.3, §5.7, §5.25 | axes, units, TRS composition, column-major matrices, quaternion order, animation channels | https://registry.khronos.org/glTF/specs/2.0/glTF-2.0.html |
| VRM 1.0 `VRMC_vrm` README | model space, metric units, glTF dependencies | https://github.com/vrm-c/vrm-specification/blob/master/specification/VRMC_vrm-1.0/README.md |
| VRM 1.0 `humanoid.md` | humanBone list, parent rules, non-humanoid nodes allowed, positive scales | https://github.com/vrm-c/vrm-specification/blob/master/specification/VRMC_vrm-1.0/humanoid.md |
| VRM 1.0 `tpose.md` | VRM T-pose appearance and transform rules | https://github.com/vrm-c/vrm-specification/blob/master/specification/VRMC_vrm-1.0/tpose.md |
| VRM 0.x specification `specification/0.0/README.md` | the VRM 0.x bone list, `VRM.meta`, the humanoid array and the "VRM rules" (faces -Z, T-pose, no local rotation, no scale, origin) | https://github.com/vrm-c/vrm-specification/blob/master/specification/0.0/README.md |
| VRM 1.0 changes (`vrm1/changed`) | the 0.x → 1.0 changes: z- forward → z+ forward, implementation Y-axis 180-degree rotation | https://vrm.dev/en/vrm1/changed.html |
| UniVRM `MigrationVrmHumanoid.cs` | the VRM 0.x → 1.0 thumb-chain rename (`ThumbProximal` → `Metacarpal`, `ThumbIntermediate` → `Proximal`) | https://github.com/vrm-c/UniVRM |
| VRM Animation 1.0 `VRMC_vrm_animation` README + schema | `.vrma` structure, node map, channel restrictions, 30 fps guideline, expressions, lookAt | https://github.com/vrm-c/vrm-specification/blob/master/specification/VRMC_vrm_animation-1.0/README.md |
| VRM Animation 1.0 `how_to_transform_human_pose.md` | rest rotation, `NormalizedLocalRotation`, hips-translation scaling | https://github.com/vrm-c/vrm-specification/blob/master/specification/VRMC_vrm_animation-1.0/how_to_transform_human_pose.md |
| SOMA-X README, `docs/data_assets.md`, `docs/procedural_control_format.md` | native cm, +Y up/+Z forward/right-handed, T-pose reference arrays, T-pose-relative local rotation convention | https://github.com/NVlabs/SOMA-X |
| Kimodo `docs/source/user_guide/output_formats.md`, `kimodo/skeleton/transforms.py`, `kimodo/skeleton/base.py` | the NPZ keys and shapes, the SOMA 77-joint export layout, the standard T-pose convention (`global_rot_mats` rest = identity, `to_standard_tpose`) | https://github.com/nv-tlabs/kimodo |
| MotionBricks `docs/soma_model.md`, `docs/runtime_api.md`, `assets/onnx/soma/soma_n1.json` | 30 joint names, SOMA model space, 6D definition, feature tensor layouts, foot-contact joints | https://github.com/NVlabs/motionbricks |
| MotionBricks `motionbricks/model/soma/kernels.py`, `model/soma/contract.py`, `io/bvh.py`, `animation/foot_contacts.py` | exact encode/decode formulas (6D reconstruction, position centering, heading from hip positions, BVH channel handling) | https://github.com/NVlabs/motionbricks |

### Real samples (provenance)

| File | Properties measured | SHA-256 |
| --- | --- | --- |
| `humanis-default.vrm` (home-made, CC0 1.0) | GLB 2.0, VRM 1.0, 54 humanoid bones, 157 nodes, 1 skin (152 joints), 1.70343 m mesh height, no jaw, upperChest/eyes/30 finger bones present | `b02cbfbff2b77f06817aa37a7ce30bdf0eb6750122fec0899fd5162d4d73ba42` |
| `humanis-wick.vrm` (home-made, CC0 1.0) | GLB 2.0, VRM 1.0, 21 humanoid bones, 22 nodes, 1.42 m mesh height, no upperChest/eyes/jaw/fingers, toes present | `186296d3bdcfbdf1a0aea374ab5b90d9e0a16fdff9e389719dc03bfc5ef56be0` |
| `VRM1_Constraint_Twist_Sample.vrm` (VRM Public License 1.0, (c) 2022 pixiv Inc.) | GLB 2.0, VRM 1.0, 54 humanoid bones, 171 nodes, 1.61542 m mesh height, no jaw, upperChest/eyes/30 finger bones/toes present | `12c2b97e95e700783a6a550dc0eee2d7880aeedccef9ae67bc4c5a2f0f2631a2` |
| `Seed-san.vrm` (VRM Public License 1.0, credit VirtualCast, Inc.) | GLB 2.0, VRM 1.0, 51 humanoid bones, 147 nodes, 1.58014 m mesh height, no upperChest/eyes/jaw, toes/30 finger bones present | `624d0d554bc205bbdc33e22a68a2c3c20edebb3e573011ead8878a65e5329b23` |
| `Sendagaya_Shibu.vrm` (CC0 1.0) | GLB 2.0, VRM 0.x, 54 humanoid bones, 134 nodes, 1.61596 m mesh height, no jaw, upperChest/eyes/30 finger bones/toes present | `b7bcad5e5890abc4d7c65f9afc31da2445db03197d44f1ec10447f9db5abeaff` |
| `Sakurada_Fumiriya.vrm` (CC0 1.0) | GLB 2.0, VRM 0.x, 54 humanoid bones, 112 nodes, 1.9214 m mesh height, no jaw, upperChest/eyes/30 finger bones/toes present | `d8fb05f33e377df028cb6b9d58c441ce68326c41fa23f6c735d40c65ae3dc710` |
| `Sendagaya_Shino.vrm` (CC0 1.0) | GLB 2.0, VRM 0.x, 54 humanoid bones, 153 nodes, 1.64522 m mesh height, no jaw, upperChest/eyes/30 finger bones/toes present | `1e177c1a7b14f783a9c48395831db8616260d3bddd4154cb2784b779adca49b5` |
| SOMA-X `assets/SOMA_neutral.npz` (Apache-2.0) | selectable T-pose reference `t_pose_world__v0.2.0` (78 joints), mesh height 1.6840 m, metadata: right, +Y up, +Z forward | `5829af4a5333abdba5ad449360b868faacee99d395971e62f35c0e7169432b63` |
| Kimodo `kimodo/assets/skeletons/somaskel77/somaskel77_standard_tpose.bvh` (Apache-2.0, commit `e1c219c`) | 77-joint SOMA skeleton in the standard T-pose: offsets, 1 frame, cm units; the 30-joint subset gives the default rest reference (hips 1.00000 m, shin tilt −4.72°, thigh −1.065°) | `3e8cdaf72d2b12a25450ff1af7da261175a830e186c1e07ff094f99ef604d85b` |
| Kimodo `kimodo/assets/skeletons/somaskel77/standard_t_pose_global_offsets_rots.p` (Apache-2.0, commit `e1c219c`) | 77 world-orientation offsets of the standard T-pose; the 30-joint subset gives the default rest world orientations | `464a8a95159d5e26ad24a702107aec86698935deeb034e02c9fe51e55472d75b` |
| Kimodo `kimodo/assets/demo/examples/kimodo-soma-rp/01_single_text_prompt/motion.npz` (Apache-2.0, branch `main` commit `e1c219c`) | 150 frames of 30 joints: `posed_joints` (150,30,3), `global_rot_mats` (150,30,3,3), `foot_contacts` (150,4); confirms T-pose-relative rotations | `37b6f13ed9c9f55696a9f9c896e8770fbdbd622864b08cd075e4eaf3a6a21f95` |
| ProtoMotions `data/soma-kimodo-generated/output.npz` (Apache-2.0 repository, commit `546d5cd`; Git LFS object) | a Kimodo SOMA export on the 77-joint layout: 150 frames, `posed_joints` (150,77,3), `global_rot_mats` (150,77,3,3), `local_rot_mats` (150,77,3,3), `foot_contacts` (150,4); confirms T-pose-relative rotations and `local = parent^T global` on the 77-joint tree | `6624bec7c961dde541fb6dacec48f8a6672f393f4baa09bda788237efd55b792` |
| `fixtures/producers/kimodo-somaskel77.npz` (derived test slice, frames 30..61 of the sample above) | the same four arrays for 32 frames | `a88a04b78f56973923dfd633186855a4758f6b56ffea861acc1ee9f73a9d8acd` |
| `fixtures/producers/motionbricks-pred-global-motions.npz` (derived test slice, NVIDIA Open Model Agreement) | the used rows of one real MotionBricks SOMA ONNX inference (model `mmm_v6_soma_fp32.onnx`, SHA-256 `856419dc72aeb14e591eebf4dd0ea05734a2506ddb00bcd39dd6dac2ad60f4fb`, on the request of `docs/validation/motionbricks_input.json`): `pred_global_motions` (56,366) float32, `pred_num_tokens` 14 | `a3cfe54cf63b22dc4e38c73d77c7611bea9b6cb533ffd702747a927e178097f0` |

### What is definition and what is missing

- The 30-joint list, feature layouts and 6D convention are **[DOC]** (manifest and model card) and
  confirmed against the encoder/decoder source **[DOC]**. The joint-order list is in §3.3.
- The SOMA 30-joint **rest pose** is a named, selectable option (§3.4, `SomaRestReference`):
  the default `ProducerTpose` is the producer's own standard T-pose from the Apache-2.0 Kimodo
  assets `somaskel77_standard_tpose.bvh` (rest offsets, commit `e1c219c`) and
  `standard_t_pose_global_offsets_rots.p` (rest world orientations). Its 30-joint subset has hips
  at y = 1.00000 m, shin tilted −4.72° and thigh −1.065°; it is carried as `t_local`, `L_local`
  and the world orientations in Appendix A.1. The selectable `SomaXv020` reference keeps SOMA-X
  v0.2.0's `t_pose_world__v0.2.0` orientations with vertical shins and hips at 1.01282 m
  (Appendix A.2). The two references' bone lengths agree to 0.0084 mm except the two middle-finger
  end markers (0.17 mm). **[DATA]**
- **Kimodo NPZ rotation convention [DOC, DATA]**: `global_rot_mats` are T-pose-relative world
  rotations Δ (rest = identity matrices; `W_m = Δ O`), not absolute joint-frame rotations. Checked
  on one real public NPZ (the demo example above, commit `e1c219c`): its keys and shapes are
  `posed_joints` (150,30,3), `global_rot_mats` (150,30,3,3) and `foot_contacts` (150,4); forward
  kinematics of `global_rot_mats` as world deltas on the producer T-pose rest offsets reproduces
  `posed_joints` to 0.0005 mm over all 150 frames (frame 0: Hips (0.00000, 1.00074, 0.05633),
  Head (0.00162, 1.59380, 0.12083), LeftFoot (0.14277, 0.08052, −0.08214) m; Hips rotation
  4.36° from identity), and all-identity input gives the rest T-pose. The adapter takes the
  convention explicitly (`SomaRotationConvention.Absolute` for SOMA-X / MotionBricks absolute
  joint-frame rotations, `TposeRelative` for Kimodo Δ) and reports a non-finite input as an error
  diagnostic; see §3.4.
- **Predicted SOMA feature samples** were measured in `docs/validation/motionbricks.md` (one real
  `pred_global_motions` tensor) and `docs/validation/producers.md` (the 366-value decode, the
  Kimodo 77-joint subset, both becoming `.vrma`): the decode rules are §9.6 and the tensor
  layout is §12.2.
- `SOMA_template_rig.usda` and the MotionBricks `soma_base_skel_minimal_no_root.usd` were not
  parsed (the USD is a binary crate); rest positions come from the BVH cross-check above.


## 3.1 VRM humanoid — 0.x and 1.0 (measured fixtures)

Measured from the fixtures **[DATA]**:

```
fixture                      humanoid  nodes  mesh height  hips rest (x,y,z)              head rest (x,y,z)             leftHand rest (x,y,z)          leftFoot rest (x,y,z)          leftToes rest (x,y,z)          present extras
humanis-default              54        157    1.70343 m    (-0.00029,+0.93466,+0.00805)  (-0.00029,+1.43351,-0.00698)   (+0.55097,+1.30518,+0.01476)   (+0.04797,+0.13525,-0.02719)   (+0.05047,+0.07621,+0.08363)   upperChest, eyes, all 30 fingers, toes; no jaw
humanis-wick                 21         22    1.42000 m    (+0.00000,+0.58000,+0.00000)  (+0.00000,+1.12000,+0.00000)   (+0.54000,+1.00000,+0.00000)   (+0.10000,+0.05500,+0.00000)   (+0.10000,+0.02000,+0.10000)   toes; no upperChest, no eyes, no jaw, no fingers
VRM1_Constraint_Twist_Sample 54        171    1.61542 m    (+0.00000,+0.90808,+0.00358)  (+0.00000,+1.38627,-0.02471)   (+0.54309,+1.27423,-0.02585)   (+0.07716,+0.10065,-0.03240)   (+0.07716,+0.03760,+0.07829)   upperChest, eyes, all 30 fingers, toes; no jaw; VRM 1.0
Seed-san                     51        147    1.58014 m    (+0.00000,+0.79558,-0.03385)  (+0.00000,+1.33202,-0.01204)   (+0.61635,+1.23662,-0.01675)   (+0.08961,+0.07585,-0.00536)   (+0.08944,+0.01534,+0.14198)   neck, shoulders, all 30 fingers, toes; no upperChest, no eyes, no jaw; VRM 1.0
Sendagaya_Shibu              54        134    1.61596 m    (-0.00026,+0.90973,+0.00577)  (-0.00026,+1.38756,-0.00796)   (+0.54101,+1.26247,+0.01351)   (+0.04625,+0.10294,-0.02523)   (+0.04772,+0.03958,+0.08537)   upperChest, eyes, all 30 fingers, toes; no jaw; VRM 0.x
Sakurada_Fumiriya            54        112    1.92140 m    (-0.00076,+1.14705,+0.01281)  (-0.00076,+1.68420,+0.00889)   (+0.61464,+1.53257,+0.02901)   (+0.04274,+0.12133,-0.03948)   (+0.04447,+0.04450,+0.09684)   upperChest, eyes, all 30 fingers, toes; no jaw; VRM 0.x
Sendagaya_Shino              54        153    1.64522 m    (-0.00031,+0.93503,+0.00681)  (-0.00031,+1.41654,-0.00713)   (+0.54095,+1.28988,+0.01432)   (+0.04523,+0.10486,-0.02744)   (+0.04666,+0.04042,+0.08310)   upperChest, eyes, all 30 fingers, toes; no jaw; VRM 0.x
```

- **Mesh height** is from the union of the `POSITION` accessor min/max of all primitives; every
  fixture has unit node scale and an identity mesh-node transform, so it is the model height.
  Bounding boxes **[DATA]**: humanis-default x ∈ [−0.69858, 0.69801], y ∈ [−0.000135, 1.70330],
  z ∈ [−0.27739, 0.22879]; humanis-wick x ∈ [−0.63, 0.63], y ∈ [0, 1.42], z ∈ [−0.115, 0.17];
  VRM1_Constraint_Twist_Sample x ∈ [−0.69448, 0.69448], y ∈ [−0.00000, 1.61542],
  z ∈ [−0.19198, 0.13508]; Seed-san x ∈ [−0.60515, 1.21353], y ∈ [−0.00017, 1.57997],
  z ∈ [−0.48331, 0.19261]; Sendagaya_Shibu x ∈ [−0.69174, 0.69225], y ∈ [−0.00019, 1.61577],
  z ∈ [−0.13824, 0.15038]; Sakurada_Fumiriya x ∈ [−0.78043, 0.78195], y ∈ [+0.00015, 1.92155],
  z ∈ [−0.17314, 0.17120]; Sendagaya_Shino x ∈ [−0.69169, 0.69231], y ∈ [−0.00008, 1.64514],
  z ∈ [−0.13899, 0.20137] **[DATA]**.
- **T-pose checks [DATA]**: left limbs at +X (see §2.1); toes forward of the ankle (`leftToes − leftFoot`
  = (+0.00250, −0.05904, +0.11082) m humanis-default; (0, −0.035, +0.10) m humanis-wick;
  (+0.00000, −0.06305, +0.11069) m VRM1_Constraint_Twist_Sample; (+0.00017, −0.06051, +0.14734) m
  Seed-san; (+0.00147, −0.06336, +0.11060) m Sendagaya_Shibu; (+0.00173, −0.07683, +0.13632) m
  Sakurada_Fumiriya; (+0.00143, −0.06445, +0.11054) m Sendagaya_Shino — the last three are -Z in
  the file and +Z after the adapter's yaw, §3.1); arm droop (upper-arm / forearm segment angle
  below horizontal, positive = drooping): humanis-default 2.67° / 0.12°, humanis-wick 0.00° / 0.00°,
  VRM1_Constraint_Twist_Sample 0.00° / 0.001°, Seed-san −0.53° / −0.37° (0.53° above horizontal),
  Sendagaya_Shibu 2.666° / 0.124°, Sakurada_Fumiriya 2.651° / 0.143°, Sendagaya_Shino 2.666° /
  0.124° — the spec's rule is that subtle T-pose differences are the same posture and are absorbed
  by the rest orientations **[DOC how_to_transform_human_pose.md]**. Mirror symmetry:
  `leftUpperArm.x − rightUpperArm.x` = +0.22306 m humanis-default, +0.32 m humanis-wick,
  +0.21711 m Constraint, +0.28280 m Seed-san, +0.21736 m Shibu, +0.29555 m Fumiriya,
  +0.21736 m Shino (matching values within ≤ 0.4 mm in x and ≤ 0.1 mm in y/z where checked, wick
  exact). Ground: mesh min y is −0.000135 m (default), 0 m (wick), −0.00000 m (Constraint),
  −0.00017 m (Seed-san), −0.00019 m (Shibu), +0.00015 m (Fumiriya), −0.00008 m (Shino), so the
  Y = 0 plane is the sole plane.
- **Required bones / parent rules [DATA]**: no required bone is missing in any fixture, and every
  present humanoid bone's nearest humanoid ancestor matches the spec parent rules (no anomalies).
  Non-humanoid intermediate nodes: `humanis-default` has `hips` under node `Root` and
  `leftEye`/`rightEye` under `J_Adj_L_FaceEyeSet`/`J_Adj_R_FaceEyeSet`; `humanis-wick` has none;
  VRM1_Constraint_Twist_Sample has `hips` under a non-humanoid `Root`; Seed-san has `hips`, the
  hands and each finger-chain root under one intermediate node; Sendagaya_Shibu, Sakurada_Fumiriya
  and Sendagaya_Shino have `hips` under a non-humanoid root and the eyes under
  `J_Adj_L/R_FaceEyeSet` adjust nodes.
- **Rest rotations are non-identity [DATA]**: node-local rest rotations in humanis-default include
  hips 10.03°, chest 12.46°, upperChest 9.97°, neck 23.59°, leftShoulder 123.43°, leftFoot 65.35°,
  leftUpperLeg 170.59°, eyes 158.53° (node-local; the canonical head→eye rest rotation is 180° about
  (0, 1, 1)/√2 because of the adjust node). humanis-wick has left/right upperLeg 180° about X,
  shoulders 120° about (1,1,1)/√3, feet 70.71° about −X, toes 180° about (0, 0.98586, −0.16754), all
  other local rest rotations identity. VRM1_Constraint_Twist_Sample includes hips 13.52°, spine
  11.97°, chest 9.31°, upperChest 8.43°, neck 23.30°, head 115.97°, shoulders 18.07°, upperLegs
  12.32°, eyes 120°, thumbs 97.71°. Seed-san includes hips 10.47°, spine 10.60°, chest 2.36°, neck
  11.62°, shoulders 117.26°, upperArms 96.37°, hands 96.18°, upperLegs 168.68°, toes 179.99°,
  thumbs 74.82°. Rest-pose normalization (§5) is therefore not optional for the VRM 1.0 files.
  **VRM 0.x** (Sendagaya_Shibu, Sakurada_Fumiriya, Sendagaya_Shino): every humanoid node has
  identity local rotation and unit scale (the VRM 0.x rule), so its canonical rest world
  orientation is `Ry(180)` throughout and every non-root canonical rest local rotation is the
  identity.
- **Canonical local transforms are computed from world rest orientations, not copied from node TRS**
  when intermediate nodes exist: `t(b) = O(p)ᵀ (P(b) − P(p))` and `L(b) = O(p)ᵀ O(b)`. For direct
  children this equals the node's translation and rotation; for `humanis-default`'s eyes it does not
  (node translation (0, 0.06377, 0) vs canonical (0.02453, 0.06899, 0.03030)), nor for
  Sendagaya_Shibu's eyes (node translation (0.02139, 0.00347, 0.05429) vs canonical
  (−0.02084, 0.06215, −0.02836)), nor for Seed-san's left hand (node translation
  (−0.00026, 0.15992, 0.00013) vs canonical (−0.00445, 0.21990, 0.00037)). If the node TRS were
  copied for an implementation without an adjust node, the numbers would differ — so every
  implementation should compute `L` from world rest orientations. Rest FK from the canonical table
  reproduces the measured world rest transforms with max position error 5.4e-7 m and max angle error
  5.1e-6° (humanis-default), 1.2e-16 m / 0° (humanis-wick), and 0 m / 0° in the single-precision check
  on each of the five public fixtures **[NUM]**.
- **Scan of the skeletons**: no node uses `matrix`; non-unit scale appears only on 11 non-humanoid
  hair joints in humanis-default (≤ 2e-5 relative) and on 7 non-humanoid nodes in Seed-san, never
  on humanoid bones.

### 7.1 Measured dimensions

Rest lengths from the canonical rest positions (metres) **[DATA]**:

```
rig                          hips_y   height    thigh    shin     leg      upperArm  forearm  arm      shoulder-width  foot
humanis-default              0.93466  1.70343   0.35915  0.40127  0.76042  0.22426   0.21645  0.44071  0.22306         0.12559
humanis-wick                 0.58000  1.42000   0.26000  0.24500  0.50500  0.20000   0.18000  0.38000  0.32000         0.10595
VRM1_Constraint_Twist_Sample 0.90808  1.61542   0.35298  0.41549  0.76848  0.21985   0.21469  0.43454  0.21711         0.12739
Seed-san                     0.79558  1.58014   0.34247  0.38812  0.73059  0.25507   0.21994  0.47502  0.28280         0.15928
Sendagaya_Shibu              0.90973  1.61596   0.35283  0.41531  0.76814  0.21925   0.21430  0.43355  0.21736         0.12747
Sakurada_Fumiriya            1.14705  1.92140   0.52726  0.45684  0.98410  0.21978   0.24894  0.46872  0.29555         0.15649
Sendagaya_Shino              0.93503  1.64522   0.36613  0.42572  0.79185  0.21925   0.21430  0.43355  0.21736         0.12796
SOMA producer (default)      1.00000  1.75894   0.43229  0.42299  0.85528  0.28739   0.27094  0.55833  0.32959         0.14166
SOMA-X v0.2.0 (selectable)   1.01282  1.7717   0.43229  0.42299  0.85528  0.28739   0.27094  0.55833  0.32959         0.14166
```

¹ SOMA height is measured to `HeadEnd` (producer 1.75894 m, SOMA-X v0.2.0 1.7717 m); the SOMA
neutral mesh height is 1.6840 m and its T-pose Hips are at 1.00000 m (producer) or 1.01282 m
(SOMA-X v0.2.0). `leg = thigh + shin`, `arm = upperArm + forearm`, `foot = |LeftToeBase − LeftFoot|`,
`shoulder-width = |LeftArm.x − RightArm.x|`.

Dimension ratios:

```
                  hips_y   leg     arm     height
wick / def        0.6205   0.6641  0.8622  0.8336
Constraint / def  0.9716   1.0106  0.9860  0.9483
Seed / def        0.8512   0.9608  1.0779  0.9276
Shibu / def       0.9733   1.0102  0.9838  0.9487
Fum / Seed        1.4418   1.3470  0.9867  1.2160
Shino / def       1.0004   1.0413  0.9838  0.9658
SOMA / def        1.0699   1.1247  1.2669  1.0326
SOMA / wick       1.7241   1.6936  1.4693  1.2387
SOMA / Seed       1.2569   1.1707  1.1754  1.1132
SOMA / Fum        0.8718   0.8691  1.1912  0.9154
```

## 7.2 Why a single global scale is wrong (measured ratios)

Proportions are not similar: `humanis-wick` is short-legged and large-headed (leg/height 0.356 vs
default 0.446; SOMA 0.486), Sakurada_Fumiriya is long-legged (leg/height 0.512), and SOMA's arms
are long relative to its height (arm/height 0.317 vs default 0.259, Sakurada_Fumiriya 0.244,
Seed-san 0.301). Applying the height ratio to bone lengths:

```
source -> SOMA     height ratio   scaled leg vs SOMA leg      scaled arm vs SOMA arm
humanis-default    1.0326         0.7852 vs 0.8553 (−8.2%)     0.4551 vs 0.5583 (−18.5%)
humanis-wick       1.2387         0.6255 vs 0.8553 (−26.9%)    0.4707 vs 0.5583 (−15.7%)
Seed-san           1.1132         0.8133 vs 0.8553 (−4.9%)     0.5288 vs 0.5583 (−5.3%)
Sakurada_Fumiriya  0.9154         0.9009 vs 0.8553 (+5.3%)     0.4291 vs 0.5583 (−23.1%)
```

Segment ratios `humanis-default → SOMA` differ even within a limb: thigh 1.2036, shin 1.0541,
upper arm 1.2815, forearm 1.2517 (and `Seed-san → SOMA`: thigh 1.2623, shin 1.0898, upper arm
1.1267, forearm 1.2319). So a single factor leaves bone lengths wrong by 5–27% and
cannot preserve contacts or joint positions. Two rules follow:

### 9.4 Worked values (rest pose and the owned walk clip)

- SOMA rest pose (Appendix A.1, default producer T-pose): `g_rest = (0, 0, 0)` m, so the 29 rest
  position vectors are `P_rest(j)`: e.g. Spine1 `(−0.00014, 1.05004, −0.00054)`, Head `(−0.00196,
  1.59829, 0.02805)`, LeftHand `(0.72361, 1.42916, −0.01288)`, LeftToeBase `(0.10043, 0.01129,
  0.11542)`. SOMA-X v0.2.0 rows (Appendix A.2): `g_rest = (−0.00005, 0, 0)` m; Spine1 `(−0.00013,
  1.06285, −0.00105)`, Head `(−0.00195, 1.61126, 0.02831)`, LeftHand `(0.72362, 1.44214,
  −0.01264)`, LeftToeBase `(0.10044, 0.02287, 0.15914)`. The 30 rest 6D values are the `rot6d`
  column of Appendix A (they are the first two columns of the SOMA T-pose world orientations `O`).
- SOMA rest FK check: rest local translations × rest world orientations reproduce the Appendix A.1
  positions to max error 1.6e-5 m and 0° (five-decimal rows) and the Appendix A.2 positions to
  2.1e-7 m and 0° **[NUM]**.
- Owned walk clip, `source-clip-demo.json` frame 0 (30-joint layout, 30 Hz) **[DATA]**: Hips height
  0.97430 m; contact gaps (E31) of (LeftFoot, LeftToeBase, RightFoot, RightToeBase) =
  (0.01513, 0.04375, 0.04252, 0.02452) m against the producer reference heights (0.06189, 0.01129,
  0.06225, 0.01145) m; SOMA → VRM → SOMA Head position error 1.14 mm on that frame (§10.1).

## 11.0 Engine visual check and model-inference check (measured)

**Engine visual check (first Level 3 measurement, 2026-12-25; re-measured 2026-12-29).**
[`docs/validation/unity-visual.md`](validation/unity-visual.md): one synthetic 2.0 s clip at 30 fps
(rest, left arm raise, head nod, knee lift, three root advances with a downward root dip) authored in
SOMA space, retargeted by this library and applied in Unity 6000.7.0f1 with UniVRM 0.131.4 to three
characters — `Seed-san` (VRM 1.0, 1.580 m), `humanis-default` (VRM 1.0, 1.703 m), `Sakurada_Fumiriya`
(VRM 0.x, 1.921 m). Measured in the engine on every frame: humanoid bone world positions against this
library's forward kinematics (max 2.9e-7 … 2.6e-6 m), the applied pose delta against the exported one
(≤ 3.4e-5°), the foot contact gap on the frames the clip keeps planted (0.00000 m against each rig's
rest foot height), the lowest skinned-mesh vertex against y = 0 (rest −0.00017 … +0.00015 m; a
−0.0161 … −0.0228 m dip on the 11 root-dip frames) and 15 rendered frames (1280 × 720, 27 392 …
41 330 character pixels each, no missing-material pixels). It shows that the retargeted clip lands
where this document's forward kinematics says it should, on rigs of both VRM versions; it is one
clip, one camera, no foot IK, no cloth or hair simulation, and it does not measure naturalness — and
it exposes the synthetic clip's own sliding feet, a mid-step float (mesh minimum up to +4.2 cm at
frame 54) and the root-dip penetration. Level 3 is otherwise unmeasured. **[NUM]**

**Model-inference check (one request, measured 2026-12-25).** One real inference request of the
public MotionBricks SOMA ONNX model (`mmm_v6_soma_fp32.onnx`, commit `54fc563`, SHA-256
`856419dc…`) was compared field by field with this adapter
([`docs/validation/motionbricks.md`](validation/motionbricks.md)). The tensor interface and joint
order match SOMA30, the 267/366 layout and every field boundary match §12.2, the root feature is
`[x, y, z, cos θ, sin θ]` with the 87 positions relative to the root ground, the heading
definition and the +X alignment hold (frame 0 = 90.0000°), the 1680 6D pairs are orthonormal with
determinant +1 and no guard trips, and our decode → encode on the model's frames stays inside the
existing round-trip bars (measured with the selectable `SomaXv020` reference; the default
`ProducerTpose` was adopted afterwards). Two differences are measured, not layout errors: the model's 87-position
block is a predicted feature and is **not** rigid forward kinematics (bone lengths vary, max
25.7% relative deviation; FK vs the block mean 1.16 cm, max 7.94 cm at the hand end markers — the
vendor engine also reconstructs from the root and 6D rotations only), and the raw contacts are
continuous unclamped confidences (the engine clamps to [0,1]), not binary. The raw first/last
tokens reconstruct the fed context/target only approximately (root ≤ 1.1 cm, heading ≤ 4.5°).
One request, FP32, CPU, one synthetic pose set on one fixture: no claim is made about
end-to-end generated motion quality, the mixed FP16 model, or the calibration of the learned
foot-contact confidences. **[NUM]** **[ASSUMPTION]** (scope)

## 11.1 Ground plane and contact-joint rest heights (measured)

Both formats define the ground as Y = 0 in model space: VRM 1.0 requires the T-pose model grounded at
Y = 0 (mesh sole), and SOMA's model space has the XZ ground plane with the root's ground position
at Y = 0 **[DOC]**. Measured rest heights of the four SOMA contact joints (and the VRM toe/ankle
bones) above the ground plane **[DATA]**:

```
rig / joint                    left ankle   left toe   right ankle  right toe   mesh min y
humanis-default                0.13525      0.07621    0.13525      0.07621     −0.000135
humanis-wick                   0.05500      0.02000    0.05500      0.02000      0.000000
VRM1_Constraint_Twist_Sample   0.10065      0.03760    0.10065      0.03760     −0.000000
Seed-san                       0.07585      0.01534    0.07585      0.01534     −0.000170
Sendagaya_Shibu                0.10294      0.03958    0.10294      0.03958     −0.000190
Sakurada_Fumiriya              0.12133      0.04450    0.12133      0.04450     +0.000150
Sendagaya_Shino                0.10486      0.04042    0.10486      0.04042     −0.000080
SOMA producer T-pose (default) 0.06189      0.01129    0.06225      0.01145      0.000000
SOMA-X v0.2.0 (selectable)     0.07347      0.02287    0.07383      0.02304      0.000000
```

(`humanis-default` leftFoot 0.13525, leftToes 0.07621; `Seed-san` 0.07585 / 0.01534; SOMA producer
LeftFoot 0.06189, LeftToeBase 0.01129; SOMA-X v0.2.0 0.07347, 0.02287.) Consequence: a fixed world-Y threshold such as
`y < 0.02 m` is wrong across rigs (the ankle is 5.5–13.5 cm above the ground); contact tests must
be relative to a per-rig contact reference height `h_c(j)` equal to the joint's T-pose height (or
a per-clip calibrated planted height).

## 11.2 Contact evidence from the owned clips (measured)

**Evidence from the owned clips (30 Hz) [NUM]:** no owned clip is planted throughout; the ranges
of gap (E31) and speed over the four contact joints, and the PLANTED frame counts per joint
(LeftFoot / LeftToeBase / RightFoot / RightToeBase), are:

```
clip             frames  gap min..max (m)       speed max (m/s)  PLANTED frames (LFoot/LToe/RFoot/RToe)
source-clip-demo     91  −0.00431 .. +0.11664   2.899            16 / 14 / 14 / 12
pose_puppet         385  −0.13149 .. +0.33191   1.499            35 / 15 / 33 / 20
moving_chair        280  −0.01235 .. +0.22585   2.359           129 / 115 / 136 / 139
parkour             411  −0.01883 .. +0.69946   3.806           119 / 151 / 88 / 85
```

(gaps in metres against each clip's own rest heights, gap = y − h_c(j); speed in m/s;
`source-clip-demo.json` is `tools/visual-clip-generator/source-clip-demo.json`, the other three
are in `demo-clips/`.) **Unit cases for E31** (SOMA `LeftFoot` from the producer reference,
`h_c = 0.06189 m`, the same tolerances) **[NUM]**:

```
case (LeftFoot)                          y        gap       speed   old rule     new state
planted, stationary                      0.06000  −0.00189  0.005   planted      PLANTED
deeply penetrated, stationary            0.03000  −0.03189  0.000   planted      PENETRATED
slightly penetrated, inside p_tol        0.05500  −0.00689  0.010   planted      PLANTED
elevated, stationary                     0.11000  +0.04811  0.000   not planted  ELEVATED
near contact height, moving              0.06000  −0.00189  0.400   not planted  MOVING
just above the upper edge (h_tol+1e-5)   0.08190  +0.02001  0.010   not planted  ELEVATED
just below the lower edge (−p_tol−1e-5)  0.03188  −0.03001  0.010   planted      PENETRATED
```

The owned walk clip is not planted throughout: its contact gaps span −0.0043 … +0.1166 m over the
91 frames (Hips height 0.97430 m at frame 0 against the producer rest 1.0 m), so the band and the
motion test separate swing from stance as intended; the MotionBricks demo clips lift the feet up
to 0.70 m (`parkour`) and have compressed stance frames down to −0.131 m (`pose_puppet`). A clip
with real lift-off separates from these thresholds; a producer that uses different tolerances must
state them. These thresholds are a validation policy proposed here, not a calibrated sole/contact
model; the model's own contact output is the learned confidence described above, and the two must
not be compared as if one predicted the other without calibration.

## 11.3 Ground alignment — worked cases

**Worked cases [NUM].**

- Single contact, gap = +0.013 m: `Δ_min = −0.013 m` → `g' = 0` (exact alignment).
- Two contacts, gaps `(0, +0.020)` m (a heel at reference, a toe 2 cm high): `Δ_min = 0` →
  `g' = (0, +0.020)` (the toe stays 2 cm high); equal-weight WLS `Δ_wls = −0.010` →
  `g' = (−0.010, +0.010)` (splits the error: heel 1 cm below reference, toe 1 cm above).
- Owned walk clip (`source-clip-demo.json`) frame 0, `C` = all four joints, gaps =
  `(+0.01513, +0.04375, +0.04252, +0.02452)` m (left ankle, left toe, right ankle, right toe):
  `Δ_min = −0.01513` → `g' = (0, +0.02862, +0.02739, +0.00939)` m — the left ankle touches and
  the left toe ends 28.62 mm above its reference (the spread at that frame). Equal-weight WLS
  gives `Δ_wls = −0.03148` → `g' = (−0.01635, +0.01227, +0.01104, −0.00696)` m: no residual
  beyond ±17 mm, but two joints penetrate.

### 11.5 Measured validation results (real data)

All rows are level-1 (round-trip mathematics) or level-2 (fixture measurement) evidence in the
sense of §11.0; level 3 (perceptual quality) is not measured — the only engine measurement at that
level is the one synthetic-clip check of [`docs/validation/unity-visual.md`](validation/unity-visual.md)
summarised in §11.0; agreement with MotionBricks model
inference is measured for one request in [`docs/validation/motionbricks.md`](validation/motionbricks.md).
These rows are round-trip and artefact-consistency measurements: regression evidence for
invertibility, not retarget accuracy. The source-relative accuracy figures are in §11.7 and
[`docs/validation/source-metrics.md`](validation/source-metrics.md).

| Test | Input | Result |
| --- | --- | --- |
| Rest-pose identity | `humanis-default` rest → SOMA → default (and `humanis-wick` rest → SOMA → wick) | rotation 1.2e-6° (float `acos` floor), positions 0; **PASS** ≤ 1e-3° |
| Rest-pose identity (public) | `Seed-san`, `VRM1_Constraint_Twist_Sample`, `Sendagaya_Shibu`, `Sakurada_Fumiriya`, `Sendagaya_Shino` rest → SOMA → back | rotation 7e-6° (Seed-san, LeftThumbMetacarpal) and 1.2e-5° (Sakurada_Fumiriya, LeftIndexDistal), positions 0; **PASS** ≤ 1e-3° |
| VRM → SOMA → VRM, worked pose (§12.5 T4) | humanis-default + arm/elbow pose | mapped rotation error 1.2e-6° (float floor), mapped position error 0 (2.2e-17 m); **PASS** |
| VRM → SOMA → VRM, worked pose (§12.5 T4 public) | VRM1_Constraint_Twist_Sample + arm/elbow pose | mapped rotation error 1.3e-5° (LeftThumbDistal), position 0, bone length deviation 8.3e-7; **PASS** |
| SOMA → VRM → SOMA, owned clips | `source-clip-demo.json` (91 frames), `pose_puppet.json` (385), `moving_chair.json` (280), `parkour.json` (411); default `humanis-default` | 28 mapped joints rotation ≤ 3.3e-5°; `Neck2` local rotation change ≤ 1.120° / 9.183° / 10.198° / 11.432°; `Head` world rotation ≤ 1.8e-5°, `Head` position error ≤ 1.137 / 10.27 / 11.43 / 12.81 mm (mean 1.128 / 5.07 / 5.43 / 5.47 mm); `Jaw` rotation change ≤ 0.00001° / 2.173° / 1.346° / 1.664°; positional bar 1 cm **PASS on the walk clip** (1.14 mm) but exceeded on the three MotionBricks clips (up to 12.81 mm on `parkour`) and worst-case 3.33 cm at a 60° nod |
| SOMA → VRM → SOMA (public, complete) | VRM1_Constraint_Twist_Sample, moderate SOMA pose | mapped rotation 2.28e-5°; head position error 1.51 mm; contact 0; **PASS** |
| SOMA → VRM → SOMA (public, sparse) | Seed-san, moderate SOMA pose | 25 compared rotations ≤ 2.3e-5° (SOMA `Spine2` is the folded joint and returns as SOMA `Chest`'s delta: 4.00° = `angle(N_s(Chest))`, §10.2); every one of the 30 position joints within 6.26 mm (SOMA `Chest` 0.005301 m, predicted 0.005301 m; Head 0.006257 m); bone length deviation 1.4e-6; contact 0; **PASS** |
| Proportion stress (public) | Seed-san → Sakurada_Fumiriya, 0.30 m root step | root scale 1.44178, scaled root exact to 1e-5 m, bone length deviation 3.0e-6, world deltas ≤ 1e-3°; SOMA → Fumiriya → SOMA 1.86e-5°; **PASS** |
| Bone-length preservation | any mapped target pose | float floor (0 in exact arithmetic — target rest offsets fixed, FK is rigid; ≤ 2.74e-6 measured over the cross-rig matrix, §11.6); **PASS** ≤ 1e-4 |
| Rest FK consistency | Appendix A and B rest tables | max position residual 1.6e-5 m (SOMA producer, five-decimal rows), 2.1e-7 m (SOMA-X v0.2.0), 5.4e-7 m (default), 1.2e-16 m (wick), 0 m (all five public fixtures, single precision); **PASS** |
| 6D round trip | 2000 random rotations | ≤ 2.1e-6°; **PASS** |
| MotionBricks SOMA ONNX inference (`docs/validation/motionbricks.md`) | one request: 4 context + 1 target poses from `humanis-default`, SOMA FP32 ONNX, 56 raw frames | interface, layout, joint order, root/heading, ground offset and 6D conventions match; 6D orthonormal, 0/1680 guard trips; `encode(decode)` vs slice: 6D ≤ 5.36e-7, root xyz 0, heading 4.11°, positions 75.5 mm; FK vs the model's position block mean 11.6 mm, max 79.4 mm; decode→encode→decode 3.59e-7 m / 2.5e-5°; contacts continuous (not binary); raw context/target token error root ≤ 1.13 cm, heading ≤ 4.43°; **PASS** for layout and conventions, position block not rigid **[NUM]** |
| Unity engine visual check (`docs/validation/unity-visual.md`) | one synthetic 2.0 s / 30 fps SOMA clip (rest, arm raise, head nod, knee lift, root advances) on three characters: Seed-san, humanis-default, Sakurada_Fumiriya; Unity 6000.7.0f1 + UniVRM 0.131.4 | humanoid bone world positions vs this library's FK ≤ 2.6e-6 m on every frame; applied vs exported pose delta ≤ 3.4e-5°; planted-foot gap 0.00000 m; skinned-mesh minimum −0.00017 … +0.00015 m at rest and −0.0161 … −0.0228 m on the 11 root-dip frames; 15 frames rendered, 27 392 … 41 330 character pixels, no missing-material pixels; **PASS** (one clip, one camera: Level 3 otherwise unmeasured) **[NUM]** |
| Cross-rig transfer matrix (§11.6, §12.5 T11) | all 42 ordered pairs of the 7 fixtures + 7 self-pairs, 3 deterministic poses each, VRM → SOMA tensor → VRM | world-delta rotation ≤ 3.64e-5° (humanis-default → humanis-wick, rightHand), FK consistency 0 m, bone-length deviation ≤ 2.74e-6, root displacement error ≤ 5.83e-8 m, root scale 0.50565–1.97767 equal to the hip-height ratio; **PASS** (tables in `docs/validation/cross-rig.md`) |

Note the bar that fails a strict reading for SOMA → VRM → SOMA: a 60° head nod with `N_Neck2 = I`
can move the Head joint 3.33 cm (> 1 cm) because of the interpolated `Neck2` rule. On the owned
walk clip the error is ≤ 1.14 mm, inside the bar (on `parkour` it reaches 12.81 mm; §11.5). A test
with a large head rotation should either allow the documented worst case or carry `Neck2`
separately (Phase 3). The missing-`upperChest` fold no longer moves the upper body out of the bar:
SOMA `Spine2` is the approximated joint and its 4° bend on the moderate pose moves SOMA `Chest` by
0.005301 m and the Head by 0.006257 m, inside the 1 cm bar (§10.2).

### 11.6 Cross-rig validation matrix [NUM]

`tests/VrmSomaRetarget.Tests/CrossRigTests.cs` transfers a fixed three-pose set (the worked arm
pose, the moderate full-body pose and a seeded random pose, seed 20261225, applied to the mapped
joints) through the public path source VRM → canonical pose → `RetargetCore.Transfer` to SOMA →
`SomaAdapter.Encode` → `ToRotation6D` / `FromRotation6D` (the 180-value tensor) →
`SomaAdapter.Decode` → `RetargetCore.Transfer` to the target VRM, for every ordered pair of the
seven fixtures: 42 distinct source → target pairs plus the 7 self-pairs. The full 42-row matrix,
the fixture difference table and the 21-pair rest-orientation table are in
[`docs/validation/cross-rig.md`](validation/cross-rig.md) **[NUM]**.

Bars asserted on every pair and the measured worst rows over the 42 pairs **[NUM]**:

| Metric | Bar | Measured worst | Row |
| --- | --- | --- | --- |
| World-delta rotation on every shared mapped joint | ≤ 1e-3° | 3.64e-5° | humanis-default → humanis-wick (`rightHand`) |
| Target FK consistency (stored joints = FK of local rotations) | ≤ 1e-6 m | 0 m | every pair |
| Target bone-length deviation | ≤ 1e-5 (float floor) | 2.74e-6 | humanis-default → VRM1_Constraint_Twist_Sample |
| Root displacement vs hip-height ratio | ≤ 1e-6 m | 5.83e-8 m | Sendagaya_Shibu → Sakurada_Fumiriya |
| Each transfer leg's `RootScale` equals `h_target_hips_rest / h_source_hips_rest` | ≤ 1e-6 | satisfied on both legs for every pair | every pair |
| Overall root scale range | — | 0.50565 (Sakurada_Fumiriya → humanis-wick) to 1.97767 (humanis-wick → Sakurada_Fumiriya) | — |

The 7×7 matrix (row = source, column = target; cell = max rotation error ° / max FK position
error m / root scale / shared mapped joints) **[NUM]**:

| source \ target | humanis-default | humanis-wick | VRM1_Constraint_Twist_Sample | Seed-san | Sendagaya_Shibu | Sakurada_Fumiriya | Sendagaya_Shino |
| --- | --- | --- | --- | --- | --- | --- | --- |
| humanis-default | 3.92e-5 / 0 / 1.00000 / 28 | 3.64e-5 / 0 / 0.62055 / 21 | 3.48e-5 / 0 / 0.97156 / 28 | 3.43e-5 / 0 / 0.85120 / 25 | 3.59e-5 / 0 / 0.97333 / 28 | 3.59e-5 / 0 / 1.22724 / 28 | 3.59e-5 / 0 / 1.00040 / 28 |
| humanis-wick | 2.58e-5 / 0 / 1.61148 / 21 | 3.24e-5 / 0 / 1.00000 / 21 | 2.61e-5 / 0 / 1.56565 / 21 | 2.94e-5 / 0 / 1.37169 / 21 | 2.58e-5 / 0 / 1.56850 / 21 | 2.58e-5 / 0 / 1.97767 / 21 | 2.58e-5 / 0 / 1.61212 / 21 |
| VRM1_Constraint_Twist_Sample | 2.85e-5 / 0 / 1.02927 / 28 | 2.82e-5 / 0 / 0.63871 / 21 | 3.08e-5 / 0 / 1.00000 / 28 | 2.18e-5 / 0 / 0.87612 / 25 | 2.60e-5 / 0 / 1.00182 / 28 | 2.60e-5 / 0 / 1.26316 / 28 | 2.60e-5 / 0 / 1.02968 / 28 |
| Seed-san | 2.75e-5 / 0 / 1.17481 / 25 | 2.25e-5 / 0 / 0.72903 / 21 | 1.83e-5 / 0 / 1.14140 / 25 | 2.16e-5 / 0 / 1.00000 / 25 | 2.04e-5 / 0 / 1.14348 / 25 | 2.04e-5 / 0 / 1.44178 / 25 | 2.04e-5 / 0 / 1.17528 / 25 |
| Sendagaya_Shibu | 2.92e-5 / 0 / 1.02740 / 28 | 2.63e-5 / 0 / 0.63755 / 21 | 2.85e-5 / 0 / 0.99818 / 28 | 2.93e-5 / 0 / 0.87452 / 25 | 2.59e-5 / 0 / 1.00000 / 28 | 2.59e-5 / 0 / 1.26087 / 28 | 2.59e-5 / 0 / 1.02781 / 28 |
| Sakurada_Fumiriya | 2.92e-5 / 0 / 0.81484 / 28 | 2.63e-5 / 0 / 0.50565 / 21 | 2.85e-5 / 0 / 0.79166 / 28 | 2.93e-5 / 0 / 0.69359 / 25 | 2.59e-5 / 0 / 0.79310 / 28 | 2.59e-5 / 0 / 1.00000 / 28 | 2.59e-5 / 0 / 0.81516 / 28 |
| Sendagaya_Shino | 2.92e-5 / 0 / 0.99960 / 28 | 2.63e-5 / 0 / 0.62030 / 21 | 2.85e-5 / 0 / 0.97117 / 28 | 2.93e-5 / 0 / 0.85086 / 25 | 2.59e-5 / 0 / 0.97294 / 28 | 2.59e-5 / 0 / 1.22675 / 28 | 2.59e-5 / 0 / 1.00000 / 28 |

**Structural differences [NUM].** The shared mapped joint count is 21 whenever `humanis-wick` is
involved (the sparse 21-bone rig), 25 whenever `Seed-san` is involved (no `upperChest`, eyes or
jaw) and 28 for the five complete 54-bone rigs (all without `jaw`, so 28 of the 29 mapped pairs).
The target `chest` of a rig without `upperChest` carries SOMA `Chest`, so a pair whose source has
`upperChest` compares it with the source `upperChest`; `Spine2` is the folded joint. Per pair the
diagnostics record: `Neck2` interpolated in both legs (always); `Spine2` folded into the VRM
`chest` whenever the target is `humanis-wick` or `Seed-san` (§10.2); `jaw` dropped
whenever the target lacks it (all seven fixtures), and the eyes dropped when the target is
`humanis-wick` or `Seed-san`; the four SOMA finger end markers dropped when the target is
`humanis-wick`; target-only joints held at rest when the source lacks them (`upperChest`, eyes,
jaw, finger end markers). The SOMA `Neck2` half-split angle over the pose set is α ≤ 65.25° for
the complete sources and ≤ 64.15° for `humanis-wick` / `Seed-san`, giving the equivalent SOMA →
VRM → SOMA Head position bound `2 L sin(α/2)` ≤ 0.0694 m with `L = 0.06433 m` (§10.1); on the
VRM → SOMA → VRM path the split is recombined exactly, so this is a recorded structural cost of
the 30-joint layout, not an error of the matrix.

**Fixture differences and rest-pose variety [NUM].** The seven profiles span 1.42 m
(`humanis-wick`) to 1.9214 m (`Sakurada_Fumiriya`), arm spans 1.08252–1.23271 m, leg lengths
0.505–0.98383 m, head-to-body ratios 0.12353–0.21127, 21–54 bones, two fixtures without
`upperChest` and three VRM 0.x files (tables in
[`docs/validation/cross-rig.md`](validation/cross-rig.md)). The rest *posture* is a T-pose in all
seven files (§3.1), but the rest *world orientations* `O` of the shared mapped joints differ
substantially: the pairwise mean angle is 0.0°–175.8° with a maximum of 180.0° over the 21
pairs, and even between the three VRM 1.0 files the mean is 21.0°–115.1° and the maximum 180.0°.
The three VRM 0.x files agree with each other (0.000°: identity local rotations plus the global
`Ry(180)`), while any VRM 1.0 ↔ VRM 0.x pair differs by 144.2°–175.8° in the mean; removing the
global hips frame (`O(hips)^T O(joint)`) leaves 0.0°–111.1° mean and up to 180.0° max, i.e. the
per-file bone-axis conventions (hips, spine, chest, shoulders, upper legs, eyes, fingers). So the
fixtures genuinely exercise rest-pose-normalised transfer (E8–E12); the local-rotation form (E13)
would be off by these angles.

## 11.7 Source-relative validation metrics — measured results

The four clips are `tools/visual-clip-generator/source-clip-demo.json` and
`demo-clips/{pose_puppet,moving_chair,parkour}.json`, sampled on the SOMA skeleton and transferred
with `RetargetCore.Transfer` to all seven fixtures. Measured over the 28 rows **[NUM]**:

- segment direction error: 1.281°–4.740° (worst `parkour` on `Sakurada_Fumiriya`, left
  forearm), every row inside the 6° bar;
- planted-foot height error: up to 101.13 mm (`pose_puppet` on `humanis-default`);
- planted-foot drift: up to 179.44 mm (`moving_chair` on `Sakurada_Fumiriya`, source drift 101.99 mm);
- lowest sole gap: from −183.4 mm (`pose_puppet` on `humanis-default`) to +722.0 mm
  (`parkour` on `Sakurada_Fumiriya`);
- hand position relative to the body: up to 0.162 arm lengths (`parkour` on `Sendagaya_Shibu`
  and `Sendagaya_Shino`).

**The 45° A-pose case.** `VRM1_Constraint_Twist_Sample`'s skeleton with the upper arms' rest
local rotations turned 45° down (offsets unchanged), transferred from the moderate SOMA pose,
gives 45.000° on all four arm segments and 1.281° on the legs: the source-relative metric fails
the 6° bar (`Passes()` false), while the same skeleton in its T-pose passes (arm 0.105°, legs
1.281°). The SOMA → A-pose → SOMA round trip still passes the bars of §11.4 with rotation
error 1.80e-5° (`Passes()` true), which is why those bars cannot see the error. The case is
measured on the raw A-pose skeleton (`TestPoses.UpperArmAPose`), bypassing the adapter: a file
whose limb segments rest more than 10° from the T-pose is re-posed by the adapter before any
transfer (§5.4), and the same synthetic rig read through `VrmAdapter` reaches 0.101° (arm) after
normalisation (§12.5 T5(d)).

## 11.8 Foot contact solve — measured results

**Measured [NUM]** (defaults: 5 blend frames, 0.6 smoothing, 4° minimum knee bend, 1 mm /
0.005 m/s hysteresis; full tables in [`docs/validation/foot-contact.md`](validation/foot-contact.md)):
across the 28 rows (four clips × seven fixtures), planted-foot drift is 0.00–10.15 mm (23/28 rows
≤ 5 mm; IK off 8.38–179.44 mm, 0/28), height error 0.49–27.12 mm (21/28 ≤ 5 mm; IK off
1.94–101.13 mm, 6/28), leg segment direction change 1.592–25.396° (14/28 ≤ 10°), and added
frame-to-frame jump 2.836–21.311° (13/28 ≤ 5°; the clips' own IK-off jumps are 7.141–14.069°). On
`soma_walk_demo` all seven fixtures pass all four bars (drift 0.00–0.04 mm, height error
0.49–0.53 mm, leg segment change 1.592–5.760°, added jump 2.836–4.522°); the three MotionBricks
clips stay IK-off in the demo pipeline, with `pose_puppet` using the sole-plane floor clamp
(`ContactIkOptions.FloorClamp`, zero sole depth below `y = 0` in every region). The source-relative
segment-direction error of §11.7 grows from 1.281–4.740° (IK off, 28/28 rows inside its 6° bar) to
2.567–25.090° (IK on, 6/28 inside): the solve holds the target's feet while the source's own
planted feet slide (source drift up to 101.99 mm), so that bar is the IK-off bar.

### 12.5 Acceptance tests (worked numbers from the real fixtures)

All values below are from Appendices A–C and the measured data of §1; tolerances: quaternion/6D
components **1e-4**, positions **1e-4 m**, angles **1e-3°** unless stated. They are designed so a C#
test can assert each number without re-reading the vendor files.

**T1 — VRM parse.** `humanis-default.vrm`: 54 humanoid bones; height 1.70343 m; `hips` rest world
position (−0.00029, 0.93466, 0.00805), `head` (−0.00029, 1.43351, −0.00698), `leftHand` (0.55097,
1.30518, 0.01476), `leftFoot` (0.04797, 0.13525, −0.02719), `leftToes` (0.05047, 0.07621, 0.08363);
all rest world rotation determinants +1; `leftToes.z > leftFoot.z`; no required bone missing; no
parent-rule anomaly; jaw absent; upperChest/eyes/30 finger bones present. `humanis-wick.vrm`:
21 bones; height 1.42 m; `hips` (0, 0.58, 0), `head` (0, 1.12, 0), `leftHand` (0.54, 1.0, 0),
`leftFoot` (0.1, 0.055, 0), `leftToes` (0.1, 0.02, 0.1); upperChest, eyes, jaw, fingers absent;
toes present. Public fixtures (Appendix B.3-B.5, §3.1): `VRM1_Constraint_Twist_Sample.vrm` 54 bones,
height 1.61542 m, `hips` (0, 0.90808, 0.00358), `leftHand` (0.54309, 1.27423, −0.02585), `leftFoot`
(0.07716, 0.10065, −0.03240), `leftToes` (0.07716, 0.03760, 0.07829), no jaw; `Seed-san.vrm`
51 bones, height 1.58014 m, `hips` (0, 0.79558, −0.03385), `leftHand` (0.61635, 1.23662, −0.01675),
`leftFoot` (0.08961, 0.07585, −0.00536), `leftToes` (0.08944, 0.01534, 0.14198), no upperChest/
eyes/jaw; `Sendagaya_Shibu.vrm` 54 bones, height 1.61596 m, `hips` (−0.00026, 0.90973, 0.00577),
`leftHand` (0.54101, 1.26247, 0.01351), `leftFoot` (0.04625, 0.10294, −0.02523), `leftToes`
(0.04772, 0.03958, 0.08537), VRM 0.x after the 180° yaw; `Sakurada_Fumiriya.vrm` 54 bones, height
1.9214 m, `hips` (−0.00076, 1.14705, 0.01281), `leftFoot` (0.04274, 0.12133, −0.03948), `leftToes`
(0.04447, 0.04450, 0.09684); `Sendagaya_Shino.vrm` 54 bones, height 1.64522 m, `hips`
(−0.00031, 0.93503, 0.00681), `leftFoot` (0.04523, 0.10486, −0.02744), `leftToes`
(0.04666, 0.04042, 0.08310). All: determinants +1, toes +Z, no required bone missing, jaw absent,
all 30 finger bones and toes present; the three VRM 0.x files have identity local rest rotations
and canonical world rest orientation `Ry(180)`.

**T2 — SOMA canonical skeleton.** Appendix A.1 (default producer T-pose) rest FK: positions match
to ≤ 2e-5 m (five-decimal rows); angles 0; `Hips` rest height 1.00000; `LeftArm→LeftHand`
(0.55833, 0, 0); `LeftLeg→LeftFoot` (0, −0.85377, −0.04285); `LeftFoot→LeftToeBase` (0, −0.05060,
0.13231); rest `rot6d` equal Appendix A.1 column within 1e-4; rest positions relative to
`g = (0, 0, 0)` as listed in §9.4. The selectable `SomaXv020` skeleton (Appendix A.2): rest FK
≤ 1e-6 m; `Hips` rest height 1.01282; `LeftLeg→LeftFoot` (0, −0.85528, 0); `LeftFoot→LeftToeBase`
(0, −0.05060, 0.13231); `g = (−0.00005, 0, 0)`; its rest orientations differ from the producer at
the shins by 4.722° and the thighs by 1.065° (§3.4).

**T3 — Rest-pose identity.** `humanis-default` rest → SOMA → `humanis-default`: max mapped rotation
error ≤ 1e-3° (measured 1.2e-6°, the `acos` float floor), positions 0; same for `humanis-wick`.
(Target SOMA rest 6D equals Appendix A.1 `rot6d` (default producer reference; the
`SomaXv020` tests use A.2); target VRM rest local rotations equal `L` in Appendix B.) On the public fixtures the same
test gives ≤ 1e-3° (measured 7e-6° on Seed-san, 1.2e-5° on Sakurada_Fumiriya, positions 0); for
the VRM 0.x fixtures the canonical rest world orientation is `Ry(180)` throughout and every
non-root canonical rest local rotation is the identity.

**T4 — Worked pose (VRM → SOMA).** Input on `humanis-default`: `N(leftUpperArm) = Rz(−45°)`,
`N(leftLowerArm) = Ry(−90°)`, identity elsewhere; root at rest. Expected (Appendix C):

```
VRM default:
  leftUpperArm  Wm_q=(+0.67351,+0.26389,+0.64497,−0.24649)  P=(+0.11124,+1.31608,−0.00492)
  leftLowerArm  Wm_q=(+0.24391,+0.66282,+0.64202,+0.29831)  P=(+0.26227,+1.15031,−0.00304)
  leftHand      Wm_q=(+0.25026,+0.68894,+0.63580,+0.24185)  P=(+0.24934,+1.16257,+0.21267)
SOMA 30-joint:
  LeftArm       Wm_q=(+0.65330,−0.27057,−0.27062,+0.65326)  rot6d=(+0.70711,−0.70711,−0.00009; +0.00005,−0.00007,+1.00000)  P=(+0.16528,+1.42916,−0.01287)
  LeftForeArm   Wm_q=(+0.27057,−0.65329,+0.27063,+0.65327)  rot6d=(−0.00006,+0.00007,+1.00000; −0.70712,+0.70710,−0.00009)  P=(+0.36849,+1.22595,−0.01290)
  LeftHand      Wm_q=(+0.32490,−0.62802,+0.32497,+0.62803)  rot6d=(−0.00004,+0.00010,+1.00000; −0.81627,+0.57768,−0.00009)  P=(+0.36848,+1.22596,+0.25804)
  LeftHandThumbEnd Wm_q=(+0.65329,−0.27060,+0.65328,+0.27060) rot6d=(+0.00001,−0.00000,+1.00000; −0.70710,−0.70711,+0.00001) P=(+0.31153,+1.23737,+0.38073)
```

Assert `Δ_v(leftUpperArm) = Rz(−45°)` and `Δ_s(LeftArm) = Rz(−45°)` (quaternion
`(0, 0, −0.38268, +0.92388)`), `Δ(leftForeArm/hand) = Δ_s(LeftForeArm/LeftHand) =
Rz(−45°)·Ry(−90°) = (−0.27060, −0.65328, −0.27060, +0.65328)`.

On the public fixture `VRM1_Constraint_Twist_Sample` with the same input (Appendix C.2; the SOMA
side is unchanged):

```
VRM1_Constraint_Twist_Sample:
  leftUpperArm  Wm_q=(+0.00000,+0.00000,-0.38268,+0.92388)  P=(+0.10856,+1.27423,-0.02547)
  leftLowerArm  Wm_q=(-0.26239,-0.65596,-0.26287,+0.65709)  P=(+0.26402,+1.11877,-0.02547)
  leftHand      Wm_q=(-0.26239,-0.65596,-0.26287,+0.65709)  P=(+0.26428,+1.11851,+0.18921)
```

Round trip on that fixture: mapped rotation error 1.3e-5° (LeftThumbDistal), position 0, bone
length deviation 8.3e-7.

**T5 — Transfer invariant and convention.** (a) For every mapped joint, `Δ_t = Δ_s` to ≤ 1e-6 in all
of T3/T4. (b) Corrected known-answer (replaces the local-X known-answer of the earlier DESIGN
§4.4): single root bone, source rest identity, source local `A_s = Rx(90°)`; target rest
`Rz(90°)`; transfer gives
`A_t = Rx(90°)·Rz(90°)` (world delta `Rx(90°)`), not `Rz(90°)·Rx(90°)`. (c) On a pose where rests
coincide (`O_s = O_t` for all bones), (E12) and (E13) agree to 1e-9°. (d) Rest-pose normalisation
(§5.4, `RestPoseNormalizationTests`): `VRM1_Constraint_Twist_Sample` with the upper arms' rest
local rotations turned 30° and 45° down, read through `VrmAdapter`, is re-posed to the T-pose
(rest arm direction 0.000° from the T-pose rig, arm rest positions within 4e-6 m), with one
`VRM_REST_POSE_NORMALIZED` warning per arm naming the joint and `30.0 deg` / `45.0 deg`; the
transfer from SOMA gives an arm segment direction error of 0.101° (the T-pose rig's own value,
while the un-normalised A-pose skeleton gives 30.0° / 45.0°); the returned local rotations applied
to the original A-pose skeleton give the same world directions (≤ 1e-3°); the seven fixtures raise
no warning (largest limb deviation 4.7°), and a turned shoulder is not re-posed.

**T6 — 6D conversions.** 2000 random rotations: `6D→R→q→R→6D` error ≤ 1e-4 rad (2.1e-6° measured);
180° rotations about X, Y, Z, (1,1,1) reconstruct exactly with det +1; left-handed input
diag(1,1,−1) reconstructs to `I` (det +1); 5-decimal 6D reconstructs to ≤ 1e-3°; degenerate guard
triggers on a zero `x_raw` or `y_raw` column, on `y_raw ∥ x_raw`, and on a NaN or infinity
component (det +1, no NaN; a non-finite input returns `I`); shear `d = (1,0,0, 1,1,0)` decodes to `I` (Gram–Schmidt, not the
Frobenius-nearest −26.565° Z rotation).

**T7 — Round trips.** VRM → SOMA → VRM on T4: mapped rotation error ≤ 1e-3° (measured 1.2e-6°,
float `acos` floor), mapped position error ≤ 1e-9 m (measured 0, 2.2e-17 m). Half split:
`slerp_half` of 90° about Y, `q = (0, 0.70711, 0, 0.70711)`, gives `(0, 0.38268, 0, 0.92388)`
(45° about Y) whose square is `q`; of 180° about Y, `(0, 1, 0, 0)`, gives `(0, 0.70711, 0,
0.70711)` (90° about Y), squared 180°; `slerp_half` of a rotated sign `−q` gives the other half
(axis `−u`), whose square is the same 180° rotation. SOMA → VRM → SOMA on
the owned clips: mapped rotation error ≤ 3.3e-5°; `Neck2` local rotation difference equals
`angle(N_s(Neck2), slerp(I, N_s(Neck2) N_s(Head), ½))` (walk clip frame 0: 1.118°; max 1.120° on
the walk clip and 11.432° over the four owned clips); `Head` world rotation error ≤ 1.8e-5°;
`Head` position error equals the measured `2 L sin(α/2)` (walk clip frame 0: 0.00114 m; max
1.137 mm on the walk clip, 12.81 mm on `parkour`). `Jaw` dropped with diagnostic when the VRM
has no jaw. With
`humanis-wick` (no `upperChest`) the VRM `chest` carries the SOMA `Chest` delta and SOMA `Spine2`
is folded into its local rotation: `N_v(chest) = N_s(Spine2) · N_s(Chest)`; `Chest↔chest`,
`Neck1↔neck` and `Head↔head` world deltas remain exact, and the round trip loses only SOMA
`Spine2` (rotation error 4.00° = `angle(N_s(Chest))`, position exact). On the public sparse fixture
`Seed-san` the same fold occurs: 25 compared rotations ≤ 2.3e-5° (SOMA `Spine2` excluded), all 30
position joints within 6.26 mm (SOMA `Chest` 0.005301 m = `2 L sin(α/2)` with `L = 0.07594 m`,
`α = 4.00°`; Head 0.006257 m), bone length deviation 1.4e-6, contact 0 — every bar **PASS**.
`SOMA → VRM1_Constraint_Twist_Sample → SOMA` has rotation error ≤ 2.3e-5° and head position error
1.51 mm.

**T8 — Proportions.** `σ(default→SOMA) = 1.069911`, `σ(wick→SOMA) = 1.724138`, `σ(default→wick) =
0.6205`. Height-ratio scaling (1.032587 default→SOMA) leaves the leg 8.2% short and the arm 18.5%
short; for wick (1.23869) 26.9% and 15.7%. A root displacement `u = (0.30, 0, 0)` on wick maps to
`(0.51724, 0, 0)` on SOMA; rest hip height maps to 1.0. Segment length ratios default→SOMA:
thigh 1.2036, shin 1.0541, upper arm 1.2815, forearm 1.2517. Public pair (`Seed-san` 1.58014 m →
`Sakurada_Fumiriya` 1.9214 m): `σ(Seed→SOMA) = 1.256945`, `σ(Fum→SOMA) = 0.871802`,
`σ(Seed→Fum) = 1.44178`; height ratios 1.113156 / 0.915448 (height scaling leaves Seed's leg 4.9%
short and arm 5.3% short, Fum's leg 5.3% long and arm 23.1% short); segment ratios Seed→SOMA
thigh 1.2623, shin 1.0898, upper arm 1.1267, forearm 1.2319; a 0.30 m root step on Fumiriya maps
to 0.26154 m on SOMA, rest hip height to 1.0.

**T9 — Contacts and ground alignment.** Rest heights from §11.1 (default ankle 0.13525, toe
0.07621; wick 0.055, 0.020; VRM1_Constraint_Twist_Sample 0.10065, 0.03760; Seed-san 0.07585,
0.01534; Sendagaya_Shibu 0.10294, 0.03958; Sakurada_Fumiriya 0.12133, 0.04450; Sendagaya_Shino
0.10486, 0.04042; SOMA producer `LeftFoot` 0.06189, `LeftToeBase` 0.01129; SOMA-X v0.2.0 `LeftFoot`
0.07347, `LeftToeBase` 0.02287). Tolerances (E31):
`h_tol = 0.02 m`, `p_tol = 0.03 m`, `v_tol = 0.15 m/s`; gap = y − h_c(j).

(a) State classification on SOMA `LeftFoot` (`h_c = 0.06189 m`, producer reference): assert the
expected state for each row (band edges inclusive; the last two rows use 1e-5 m margins):

```
case (LeftFoot)                          y        gap       speed   expected state
planted, stationary                      0.06000  −0.00189  0.005   PLANTED
deeply penetrated, stationary            0.03000  −0.03189  0.000   PENETRATED
slightly penetrated, inside p_tol        0.05500  −0.00689  0.010   PLANTED
elevated, stationary                     0.11000  +0.04811  0.000   ELEVATED
near contact height, moving              0.06000  −0.00189  0.400   MOVING
just above the upper edge                0.08190  +0.02001  0.010   ELEVATED
just below the lower edge                0.03188  −0.03001  0.010   PENETRATED
```

The one-sided rule this replaces would have returned "planted" for the deeply penetrated row.

(b) The owned walk clip (`source-clip-demo.json`): 91 frames; gaps over the four contact joints span
[−0.00431, +0.11664] m and speeds reach 2.8988 m/s; PLANTED frames per joint 16 / 14 / 14 / 12
(LeftFoot / LeftToeBase / RightFoot / RightToeBase, using two-point frame-0 speed; 17 on LeftFoot
at zero frame-0 speed); Hips height 0.97430 m at frame 0.

(c) Ground alignment (E32) on frame 0 of the walk clip: gaps (+0.01513, +0.04375, +0.04252,
+0.02452) m (left ankle, left toe, right ankle, right toe) → Δ_min = **−0.01513 m** → shifted
gaps (0, +0.02862, +0.02739, +0.00939) m (min 0 at the left ankle, all ≥ 0). Equal-weight WLS
(E32b): Δ_wls = −0.03148 m → shifted gaps (−0.01635, +0.01227, +0.01104, −0.00696) m. Two-joint
gaps (0, +0.020) m: Δ_min = 0 → (0, +0.020); WLS Δ = −0.010 → (−0.010, +0.010). Single-contact
gap +0.013 m: Δ_min = −0.013 → 0.

**T10 — VRMA export.** Exported file: `extensionsUsed` includes `VRMC_vrm_animation`;
`extensions.VRMC_vrm_animation.specVersion == "1.0"`; `humanoid.humanBones` maps required bones
by **node index**, with no `leftEye`/`rightEye` keys; `animations[0]` has rotation channels for
the mapped humanoid bones and a translation channel for `hips` only; no scale channel; humanoid
node hierarchy at the VRM T-pose; re-reading the file reproduces T3/T4 values to the table
tolerances.

**T11 — Cross-rig matrix.** Every ordered pair of the seven fixtures (42 pairs) and the seven
self-pairs, three deterministic poses (worked, moderate, seeded random seed 20261225), through
the public path VRM → canonical → SOMA tensor (`Encode` → `ToRotation6D` / `FromRotation6D` →
`Decode`) → canonical → target VRM: world-delta rotation ≤ 1e-3° (measured 3.64e-5° max,
humanis-default → humanis-wick, `rightHand`), FK consistency ≤ 1e-6 m (measured 0), target
bone-length deviation ≤ 1e-5 (measured 2.74e-6), root translation scaled by the hip-height ratio
with displacement error ≤ 1e-6 m (measured 5.83e-8 m) and each leg's `RootScale` equal to its own
hip-height ratio, overall scales 0.50565 (Sakurada_Fumiriya → humanis-wick) to 1.97767
(humanis-wick → Sakurada_Fumiriya); shared mapped joints 21 (`humanis-wick`), 25 (`Seed-san`) or
28 (complete rigs, no jaw); structural diagnostics recorded per pair (folded `Spine2` on
targets without `upperChest`, whose `chest` carries the SOMA `Chest` delta; dropped `jaw` / eyes /
end markers on targets without them, interpolated `Neck2` on every pair, `Neck2` split α ≤ 65.25°,
bound `2 L sin(α/2)` ≤ 0.0694 m, `L = 0.06433 m`). Rest-world-orientation difference between fixtures: pairwise mean 0.0°–175.8°, max 180.0°
(VRM 0.x pairs 0.000°, VRM 1.0 pairs mean 21.0°–115.1°). All 42 pairs and 7 self-pairs **PASS**
(tables in `docs/validation/cross-rig.md`, §11.6).

## Appendix A — SOMA 30-joint rest poses

All lengths in metres; quaternions `(x, y, z, w)`; `rot6d` = `(col0; col1)` of `O_world` (column 0,
then column 1); `parent` is the 30-joint canonical parent (collapsed end markers, §4.1); `t_local`
is the canonical rest translation in the parent's rest frame; `L_local` the canonical rest local
rotation; `P_world` the T-pose world position; `O_world` the T-pose world orientation. Two rest
references are carried as data (§3.4): the default producer standard T-pose (A.1) and the
selectable SOMA-X v0.2.0 reference (A.2).

### A.1 Producer standard T-pose (default)

The default rest reference is the producer's own T-pose, from NVIDIA Kimodo (Apache-2.0, commit
`e1c219c99b4b94ba48be1fb6a1cbc64ecee4c954`): rest offsets from
`kimodo/assets/skeletons/somaskel77/somaskel77_standard_tpose.bvh` (SHA-256
`3e8cdaf72d2b12a25450ff1af7da261175a830e186c1e07ff094f99ef604d85b`, the 77-joint skeleton's
30-joint subset, the four end markers collapsed onto the hand) and rest world orientations from
`kimodo/assets/skeletons/somaskel77/standard_t_pose_global_offsets_rots.p` (SHA-256
`464a8a95159d5e26ad24a702107aec86698935deeb034e02c9fe51e55472d75b`). Hips at y = 1.00000 m;
the shin is tilted 4.72° back (ankle 43.7 mm behind the SOMA-X v0.2.0 position) and the thigh
1.065° back. Bone lengths match A.2 to 0.0084 mm except the two middle-finger end markers (0.17 mm).
Five decimals; the rest FK reproduces the source data to 1.6e-5 m and 0°.

```
joint                parent          t_local(m)                     L_local xyzw                   P_world(m)                     rot6d (col0; col1)
Hips                 None            (+0.00000,+1.00000,+0.00000)   (+0.49917,+0.50083,+0.49917,+0.50083) (+0.00000,+1.00000,+0.00000)   (+0.00000,+0.99999,-0.00332; +0.00000,+0.00332,+0.99999)
Spine1               Hips            (+0.05004,-0.00037,-0.00014)   (-0.00000,+0.00000,-0.00043,+1.00000) (-0.00014,+1.05004,-0.00054)   (+0.00000,+0.99999,-0.00418; +0.00000,+0.00418,+0.99999)
Spine2               Spine1          (+0.07125,-0.00000,+0.00000)   (+0.00000,+0.00000,-0.05171,+0.99866) (-0.00014,+1.12129,-0.00083)   (-0.00000,+0.99421,-0.10744; +0.00000,+0.10744,+0.99421)
Chest                Spine2          (+0.07594,+0.00000,-0.00000)   (-0.00000,+0.00000,+0.05204,+0.99865) (-0.00014,+1.19679,-0.00899)   (+0.00000,+0.99999,-0.00352; +0.00000,+0.00352,+0.99999)
Neck1                Chest           (+0.26313,-0.00460,-0.00182)   (-0.00000,+0.00000,+0.14636,+0.98923) (-0.00196,+1.45990,-0.01452)   (-0.00000,+0.95817,+0.28620; +0.00000,-0.28620,+0.95817)
Neck2                Neck1           (+0.08046,-0.00000,-0.00000)   (-0.00000,+0.00000,+0.00917,+0.99996) (-0.00196,+1.53699,+0.00851)   (+0.00000,+0.95276,+0.30372; +0.00000,-0.30372,+0.95276)
Head                 Neck2           (+0.06433,+0.00000,-0.00000)   (-0.00000,+0.00000,-0.21155,+0.97737) (-0.00196,+1.59829,+0.02805)   (+0.00000,+0.99308,-0.11745; +0.00000,+0.11745,+0.99308)
Jaw                  Head            (+0.00109,+0.03129,+0.00003)   (-0.00000,+0.00000,+0.00000,+1.00000) (-0.00193,+1.60304,+0.05899)   (+0.00000,+0.99308,-0.11745; +0.00000,+0.11745,+0.99308)
LeftEye              Head            (+0.04452,+0.08166,+0.03206)   (+0.03310,+0.00084,+0.09232,+0.99518) (+0.03010,+1.65209,+0.10391)   (+0.00444,+0.99774,+0.06708; +0.06604,-0.06723,+0.99555)
RightEye             Head            (+0.04437,+0.08136,-0.03222)   (-0.03310,-0.00083,+0.09232,+0.99518) (-0.03418,+1.65190,+0.10363)   (-0.00446,+0.99774,+0.06708; -0.06603,-0.06723,+0.99555)
LeftShoulder         Chest           (+0.23219,+0.05196,+0.01622)   (+0.12550,-0.69588,-0.12304,+0.69632) (+0.01608,+1.42916,+0.04215)   (+0.93823,+0.00001,-0.34602; +0.34602,-0.00001,+0.93823)
LeftArm              LeftShoulder    (+0.15902,+0.00000,-0.00000)   (-0.00000,-0.00000,+0.17570,+0.98444) (+0.16528,+1.42916,-0.01287)   (+1.00000,+0.00000,-0.00009; +0.00009,-0.00001,+1.00000)
LeftForeArm          LeftArm         (+0.28739,-0.00000,-0.00000)   (+0.00000,-0.00000,+0.00009,+1.00000) (+0.45267,+1.42916,-0.01290)   (+1.00000,+0.00000,+0.00009; -0.00009,-0.00001,+1.00000)
LeftHand             LeftForeArm     (+0.27094,-0.00000,-0.00000)   (+0.08465,+0.00002,+0.00000,+0.99641) (+0.72361,+1.42916,-0.01288)   (+1.00000,+0.00004,+0.00009; -0.00009,-0.16871,+0.98567)
LeftHandThumbEnd     LeftHand        (+0.12269,+0.05306,+0.02359)   (+0.64471,-0.00005,-0.00002,+0.76443) (+0.84629,+1.39696,+0.03546)   (+1.00000,+0.00001,-0.00001; +0.00001,-1.00000,-0.00001)
LeftHandMiddleEnd    LeftHand        (+0.19012,+0.00017,+0.00315)   (-0.11425,-0.06383,-0.00341,+0.99139) (+0.91373,+1.42604,-0.01322)   (+0.99183,-0.12679,-0.01368; +0.02125,+0.05856,+0.99806)
RightShoulder        Chest           (+0.23162,+0.05296,-0.01380)   (+0.69588,+0.12550,+0.69632,+0.12304) (-0.01394,+1.42859,+0.04315)   (+0.93823,-0.00001,+0.34602; +0.34602,+0.00001,-0.93823)
RightArm             RightShoulder   (-0.16027,-0.00000,+0.00000)   (+0.00000,-0.00000,+0.17570,+0.98444) (-0.16431,+1.42859,-0.01230)   (+1.00000,-0.00000,+0.00009; +0.00009,+0.00001,-1.00000)
RightForeArm         RightArm        (-0.28737,+0.00000,+0.00000)   (-0.00000,-0.00000,+0.00009,+1.00000) (-0.45168,+1.42859,-0.01233)   (+1.00000,-0.00000,-0.00009; -0.00009,+0.00001,-1.00000)
RightHand            RightForeArm    (-0.27134,+0.00000,+0.00000)   (+0.08465,+0.00002,+0.00000,+0.99641) (-0.72302,+1.42859,-0.01231)   (+1.00000,-0.00004,-0.00009; -0.00009,+0.16871,-0.98567)
RightHandThumbEnd    RightHand       (-0.12265,-0.05276,-0.02356)   (+0.64471,-0.00005,-0.00002,+0.76443) (-0.84567,+1.39648,+0.03573)   (+1.00000,-0.00001,+0.00001; +0.00001,+1.00000,+0.00001)
RightHandMiddleEnd   RightHand       (-0.19001,-0.00019,-0.00309)   (-0.11426,-0.06383,-0.00341,+0.99139) (-0.91303,+1.42552,-0.01262)   (+0.99183,+0.12679,+0.01368; +0.02125,-0.05858,-0.99806)
LeftLeg              Hips            (-0.08443,+0.02568,+0.10043)   (+0.00000,-0.00000,-0.99994,+0.01095) (+0.10043,+0.91566,+0.02596)   (+0.00000,-0.99983,-0.01858; +0.00000,+0.01858,-0.99983)
LeftShin             LeftLeg         (+0.43229,-0.00000,-0.00000)   (+0.00000,+0.00000,+0.03191,+0.99949) (+0.10043,+0.48344,+0.01793)   (+0.00000,-0.99661,-0.08232; +0.00000,+0.08232,-0.99661)
LeftFoot             LeftShin        (+0.42299,-0.00000,+0.00000)   (-0.00000,-0.00000,-0.60039,+0.79971) (+0.10043,+0.06189,-0.01689)   (+0.00000,-0.35717,+0.93404; +0.00000,-0.93404,-0.35717)
LeftToeBase          LeftFoot        (+0.14166,+0.00000,+0.00000)   (+0.00023,+0.00070,-0.04126,+0.99915) (+0.10043,+0.01129,+0.11542)   (-0.00142,-0.27894,+0.96031; +0.00040,-0.96031,-0.27894)
RightLeg             Hips            (-0.08304,+0.02593,-0.10047)   (-0.00000,-0.00000,+0.01095,+0.99994) (-0.10047,+0.91705,+0.02621)   (+0.00000,+0.99983,+0.01858; +0.00000,-0.01858,+0.99983)
RightShin            RightLeg        (-0.43370,+0.00000,+0.00000)   (-0.00000,-0.00000,+0.03191,+0.99949) (-0.10047,+0.48342,+0.01815)   (+0.00000,+0.99661,+0.08232; +0.00000,-0.08232,+0.99661)
RightFoot            RightShin       (-0.42261,+0.00000,+0.00000)   (+0.00000,+0.00000,-0.60039,+0.79971) (-0.10047,+0.06225,-0.01664)   (+0.00000,+0.35717,-0.93404; +0.00000,+0.93404,+0.35717)
RightToeBase         RightFoot       (-0.14222,-0.00000,-0.00000)   (+0.00023,+0.00070,-0.04126,+0.99915) (-0.10047,+0.01145,+0.11620)   (-0.00142,+0.27894,-0.96031; +0.00040,+0.96031,+0.27894)
```

World rest orientation quaternions `O_world` (xyzw) for the producer rows:

```
Hips (+0.49917,+0.50083,+0.49917,+0.50083)  Spine1 (+0.49895,+0.50104,+0.49895,+0.50104)
Spine2 (+0.47238,+0.52617,+0.47238,+0.52617)  Chest (+0.49912,+0.50088,+0.49912,+0.50088)
Neck1 (+0.56705,+0.42243,+0.56705,+0.42243)  Neck2 (+0.57090,+0.41722,+0.57090,+0.41722)
Head (+0.46972,+0.52855,+0.46972,+0.52855)  Jaw (+0.46972,+0.52855,+0.46972,+0.52855)
LeftEye (+0.53335,+0.49863,+0.49915,+0.46664)  RightEye (+0.49915,+0.46665,+0.53336,+0.49862)
LeftShoulder (+0.69611,+0.12427,-0.12427,+0.69610)  RightShoulder (-0.69610,-0.12427,-0.12427,+0.69611)
LeftArm (+0.70711,+0.00003,-0.00003,+0.70710)  RightArm (-0.70710,-0.00003,-0.00003,+0.70711)
LeftForeArm (+0.70711,-0.00003,+0.00003,+0.70710)  RightForeArm (-0.70710,+0.00003,+0.00003,+0.70711)
LeftHand (+0.76443,-0.00001,+0.00005,+0.64471)  RightHand (-0.64471,+0.00005,+0.00001,+0.76443)
LeftHandThumbEnd (-1.00000,+0.00000,+0.00000,+0.00000)  RightHandThumbEnd (+0.00000,-0.00000,+0.00000,+1.00000)
LeftHandMiddleEnd (+0.68420,-0.03857,-0.05095,+0.72649)  RightHandMiddleEnd (-0.72650,-0.05095,+0.03857,+0.68419)
LeftLeg (-0.49533,+0.50462,-0.49533,+0.50462)  RightLeg (+0.50462,+0.49533,+0.50462,+0.49533)
LeftShin (-0.47898,+0.52017,-0.47898,+0.52017)  RightShin (+0.52017,+0.47898,+0.52017,+0.47898)
LeftFoot (-0.69535,+0.12841,-0.69535,+0.12841)  RightFoot (+0.12841,+0.69535,+0.12841,+0.69535)
LeftToeBase (-0.69954,+0.09954,-0.70057,+0.09968)  RightToeBase (+0.09968,+0.70057,+0.09954,+0.69954)
```

### A.2 SOMA-X v0.2.0 rest reference (selectable)

Selectable reference: SOMA-X v0.2.0's T-pose (`t_pose_world__v0.2.0` world orientations from
`SOMA_neutral.npz`, SHA-256 `5829af4a5333abdba5ad449360b868faacee99d395971e62f35c0e7169432b63`,
Apache-2.0, and the SOMA-X 30-joint rest offsets; bone lengths match A.1 to 0.0084 mm except the
middle-finger end markers, 0.17 mm). Vertical shins (0°), hips at y = 1.01282 m. Rest FK residual:
2.1e-7 m / 0°.

```
joint                parent          t_local(m)                     L_local xyzw                   P_world(m)                     rot6d (col0; col1)
Hips                 None            (-0.00005,+1.01282,+0.00000) (+0.49657,+0.50340,+0.49657,+0.50340) (-0.00005,+1.01282,+0.00000) (+0.00000,+0.99991,-0.01366; +0.00000,+0.01366,+0.99991)
Spine1               Hips            (+0.05004,-0.00037,-0.00014) (-0.00000,+0.00000,-0.00411,+0.99999) (-0.00018,+1.06285,-0.00105) (+0.00000,+0.99976,-0.02188; +0.00000,+0.02188,+0.99976)
Spine2               Spine1          (+0.07125,-0.00000,-0.00000) (-0.00000,-0.00000,-0.02953,+0.99956) (-0.00018,+1.13408,-0.00261) (+0.00000,+0.99673,-0.08086; +0.00000,+0.08086,+0.99673)
Chest                Spine2          (+0.07594,+0.00000,-0.00000) (+0.00000,+0.00000,+0.03870,+0.99925) (-0.00018,+1.20977,-0.00875) (+0.00000,+0.99999,-0.00354; -0.00000,+0.00354,+0.99999)
Neck1                Chest           (+0.26313,-0.00460,-0.00182) (+0.00000,+0.00000,+0.15052,+0.98861) (-0.00200,+1.47289,-0.01429) (+0.00000,+0.95574,+0.29423; -0.00000,-0.29423,+0.95574)
Neck2                Neck1           (+0.08046,-0.00000,-0.00000) (+0.00000,-0.00000,+0.00000,+1.00000) (-0.00200,+1.54978,+0.00939) (+0.00000,+0.95574,+0.29423; -0.00000,-0.29423,+0.95574)
Head                 Neck2           (+0.06433,-0.00000,-0.00000) (-0.00000,-0.00000,-0.21155,+0.97737) (-0.00200,+1.61126,+0.02831) (+0.00000,+0.99186,-0.12733; +0.00000,+0.12733,+0.99186)
Jaw                  Head            (+0.00109,+0.03129,+0.00003) (-0.00000,-0.00000,+0.00497,+0.99999) (-0.00197,+1.61633,+0.05921) (+0.00000,+0.99308,-0.11747; -0.00000,+0.11747,+0.99308)
LeftEye              Head            (+0.04452,+0.08166,+0.03206) (+0.03310,+0.00100,+0.09726,+0.99471) (+0.03006,+1.66582,+0.10364) (+0.00445,+0.99774,+0.06707; +0.06604,-0.06721,+0.99555)
RightEye             Head            (+0.04437,+0.08136,-0.03222) (-0.03310,-0.00100,+0.09726,+0.99471) (-0.03422,+1.66563,+0.10336) (-0.00445,+0.99774,+0.06707; -0.06604,-0.06721,+0.99555)
LeftShoulder         Chest           (+0.23219,+0.05196,+0.01622) (+0.12550,-0.69588,-0.12304,+0.69632) (+0.01603,+1.44214,+0.04238) (+0.93823,+0.00000,-0.34601; +0.34601,-0.00000,+0.93823)
LeftArm              LeftShoulder    (+0.15902,+0.00000,-0.00000) (-0.00000,+0.00000,+0.17574,+0.98444) (+0.16523,+1.44214,-0.01264) (+1.00000,+0.00000,-0.00000; -0.00000,-0.00000,+1.00000)
LeftForeArm          LeftArm         (+0.28739,-0.00000,-0.00000) (+0.00000,+0.00000,+0.00000,+1.00000) (+0.45263,+1.44214,-0.01264) (+1.00000,+0.00000,-0.00000; -0.00000,-0.00000,+1.00000)
LeftHand             LeftForeArm     (+0.27094,-0.00000,-0.00000) (+0.08467,+0.00011,+0.00030,+0.99641) (+0.72357,+1.44214,-0.01264) (+1.00000,+0.00018,+0.00061; -0.00057,-0.16872,+0.98566)
LeftHandThumbEnd     LeftHand        (+0.12269,+0.05303,+0.02361) (+0.64470,-0.00029,-0.00013,+0.76444) (+0.84623,+1.40995,+0.03572) (+1.00000,+0.00000,-0.00000; +0.00000,-1.00000,-0.00000)
LeftHandMiddleEnd    LeftHand        (+0.19031,-0.00006,+0.00022) (-0.08467,-0.00011,-0.00030,+0.99641) (+0.91387,+1.44198,-0.01262) (+1.00000,+0.00000,+0.00000; +0.00000,-0.00000,+1.00000)
RightShoulder        Chest           (+0.23162,+0.05296,-0.01380) (+0.69588,+0.12550,+0.69632,+0.12304) (-0.01398,+1.44158,+0.04339) (+0.93823,-0.00000,+0.34601; +0.34601,+0.00000,-0.93823)
RightArm             RightShoulder   (-0.16027,-0.00000,+0.00000) (-0.00000,+0.00000,+0.17574,+0.98444) (-0.16436,+1.44158,-0.01207) (+1.00000,+0.00000,+0.00000; -0.00000,+0.00000,-1.00000)
RightForeArm         RightArm        (-0.28737,+0.00000,+0.00000) (+0.00000,+0.00000,+0.00000,+1.00000) (-0.45172,+1.44158,-0.01207) (+1.00000,+0.00000,+0.00000; -0.00000,+0.00000,-1.00000)
RightHand            RightForeArm    (-0.27134,+0.00000,-0.00000) (+0.08467,+0.00011,+0.00030,+0.99641) (-0.72306,+1.44158,-0.01207) (+1.00000,-0.00018,-0.00061; -0.00057,+0.16872,-0.98566)
RightHandThumbEnd    RightHand       (-0.12265,-0.05273,-0.02357) (+0.64470,-0.00029,-0.00013,+0.76444) (-0.84568,+1.40947,+0.03600) (+1.00000,+0.00000,-0.00000; -0.00000,+1.00000,-0.00000)
RightHandMiddleEnd   RightHand       (-0.19020,+0.00004,-0.00015) (-0.08467,-0.00011,-0.00030,+0.99641) (-0.91325,+1.44147,-0.01202) (+1.00000,+0.00000,-0.00000; +0.00000,+0.00000,-1.00000)
LeftLeg              Hips            (-0.08443,+0.02568,+0.10043) (-0.00000,-0.00000,+0.99998,-0.00683) (+0.10039,+0.92874,+0.02683) (-0.00000,-1.00000,+0.00000; +0.00000,+0.00000,-1.00000)
LeftShin             LeftLeg         (+0.43229,+0.00000,-0.00000) (+0.00000,+0.00000,+0.00000,+1.00000) (+0.10039,+0.49645,+0.02683) (-0.00000,-1.00000,+0.00000; +0.00000,+0.00000,-1.00000)
LeftFoot             LeftShin        (+0.42299,+0.00000,+0.00000) (-0.00000,+0.00000,-0.56694,+0.82376) (+0.10039,+0.07347,+0.02683) (-0.00000,-0.35715,+0.93405; -0.00000,-0.93405,-0.35715)
LeftToeBase          LeftFoot        (+0.14166,+0.00000,-0.00000) (+0.00023,+0.00070,-0.04126,+0.99915) (+0.10039,+0.02287,+0.15914) (-0.00142,-0.27892,+0.96031; +0.00041,-0.96031,-0.27892)
RightLeg             Hips            (-0.08304,+0.02593,-0.10047) (+0.00000,-0.00000,+0.00683,+0.99998) (-0.10052,+0.93014,+0.02706) (+0.00000,+1.00000,-0.00000; -0.00000,-0.00000,+1.00000)
RightShin            RightLeg        (-0.43370,+0.00000,+0.00000) (+0.00000,+0.00000,+0.00000,+1.00000) (-0.10052,+0.49644,+0.02706) (+0.00000,+1.00000,-0.00000; -0.00000,-0.00000,+1.00000)
RightFoot            RightShin       (-0.42261,+0.00000,+0.00000) (+0.00000,-0.00000,-0.56694,+0.82376) (-0.10052,+0.07383,+0.02706) (+0.00000,+0.35715,-0.93405; +0.00000,+0.93405,+0.35715)
RightToeBase         RightFoot       (-0.14222,-0.00000,-0.00000) (+0.00023,+0.00070,-0.04126,+0.99915) (-0.10052,+0.02304,+0.15990) (-0.00142,+0.27893,-0.96031; +0.00041,+0.96031,+0.27893)
```

World rest orientation quaternions `O_world` (xyzw) for the same rows:

```
Hips (+0.49657,+0.50340,+0.49657,+0.50340)      Spine1 (+0.49450,+0.50544,+0.49450,+0.50544)
Spine2 (+0.47936,+0.51982,+0.47936,+0.51982)    Chest (+0.49911,+0.50088,+0.49911,+0.50088)
Neck1 (+0.56882,+0.42005,+0.56882,+0.42005)     Neck2 (+0.56882,+0.42005,+0.56882,+0.42005)
Head (+0.46708,+0.53088,+0.46708,+0.53088)      Jaw (+0.46972,+0.52855,+0.46972,+0.52855)
LeftEye (+0.53335,+0.49863,+0.49914,+0.46665)   RightEye (+0.49914,+0.46665,+0.53335,+0.49863)
LeftShoulder (+0.69610,+0.12427,-0.12427,+0.69610)  RightShoulder (-0.69610,-0.12427,-0.12427,+0.69610)
LeftArm (+0.70711,+0.00000,+0.00000,+0.70711)  RightArm (-0.70711,-0.00000,+0.00000,+0.70711)
LeftForeArm (+0.70711,+0.00000,+0.00000,+0.70711)  RightForeArm (-0.70711,-0.00000,+0.00000,+0.70711)
LeftHand (+0.76444,-0.00013,+0.00029,+0.64470)  RightHand (-0.64470,+0.00029,+0.00013,+0.76444)
LeftHandThumbEnd (+1.00000,+0.00000,-0.00000,+0.00000)  RightHandThumbEnd (-0.00000,+0.00000,+0.00000,+1.00000)
LeftHandMiddleEnd (+0.70711,+0.00000,-0.00000,+0.70711)  RightHandMiddleEnd (-0.70711,+0.00000,-0.00000,+0.70711)
LeftLeg (-0.50000,+0.50000,-0.50000,+0.50000)  RightLeg (+0.50000,+0.50000,+0.50000,+0.50000)
LeftShin (-0.50000,+0.50000,-0.50000,+0.50000) RightShin (+0.50000,+0.50000,+0.50000,+0.50000)
LeftFoot (+0.69535,-0.12841,+0.69535,-0.12841) RightFoot (+0.12841,+0.69535,+0.12841,+0.69535)
LeftToeBase (+0.69954,-0.09953,+0.70057,-0.09968)  RightToeBase (+0.09968,+0.70057,+0.09954,+0.69954)
```

</br>

## Appendix B — VRM fixture rest poses

Five-decimal canonical rest transforms. B.1 `humanis-default.vrm` (28 mapped bones), B.2
`humanis-wick.vrm` (all 21 humanoid bones), B.3 `VRM1_Constraint_Twist_Sample.vrm` (28 mapped
bones), B.4 `Seed-san.vrm` (25 mapped bones; no upperChest, eyes or jaw), B.5
`Sendagaya_Shibu.vrm` (28 mapped bones, VRM 0.x after the yaw). Columns: bone, parent, `t_local`
(m), `L_local` (xyzw), `P_world` (m), `O_world` (xyzw). Rest FK residual is 0 in the
single-precision check on the public fixtures, 5.4e-7 m / 5.1e-6° on humanis-default and
1.2e-16 m on humanis-wick.

### B.1 `humanis-default.vrm` — mapped bones (canonical rest transforms)

VRM bone, its SOMA counterpart, VRM parent, canonical `t_local` (parent rest frame, m), canonical
`L_local` (xyzw), world rest position `P_world` (m), world rest orientation `O_world` (xyzw).
Rest FK residual: 5.4e-7 m / 5.1e-6°.

```
VRM bone             SOMA                 parent(vrm)        t_local(m)                     L_local xyzw                   P_world(m)                     O_world xyzw
hips                 Hips                 None               (-0.00029,+0.93466,+0.00805) (+0.09166,-0.00000,-0.00000,+0.99579) (-0.00029,+0.93466,+0.00805) (+0.09166,-0.00000,-0.00000,+0.99579)
spine                Spine1               hips               (+0.00000,+0.05523,+0.00000) (-0.03777,+0.00000,+0.00000,+0.99929) (-0.00029,+0.98896,+0.01813) (+0.05399,-0.00000,-0.00000,+0.99854)
chest                Spine2               spine              (+0.00000,+0.12621,-0.00000) (-0.10855,+0.00000,+0.00000,+0.99409) (-0.00029,+1.11443,+0.03174) (-0.05472,+0.00000,+0.00000,+0.99850)
upperChest           Chest                chest              (-0.00000,+0.12813,+0.00000) (-0.08690,+0.00000,-0.00000,+0.99622) (-0.00029,+1.24179,+0.01774) (-0.14129,+0.00000,+0.00000,+0.98997)
neck                 Neck1                upperChest         (-0.00000,+0.12251,+0.00000) (+0.20440,-0.00000,-0.00000,+0.97889) (-0.00029,+1.35941,-0.01654) (+0.06405,-0.00000,-0.00000,+0.99795)
head                 Head                 neck               (-0.00000,+0.07471,-0.00000) (-0.06405,+0.00000,+0.00000,+0.99795) (-0.00029,+1.43351,-0.00698) (+0.00000,+0.00000,+0.00000,+1.00000)
leftEye              LeftEye              head               (+0.02453,+0.06899,+0.03030) (-0.00000,+0.70711,+0.70711,+0.00000) (+0.02425,+1.50250,+0.02332) (-0.00000,+0.70711,+0.70711,+0.00000)
rightEye             RightEye             head               (-0.02453,+0.06899,+0.03030) (-0.00000,+0.70711,+0.70711,+0.00000) (-0.02482,+1.50250,+0.02332) (-0.00000,+0.70711,+0.70711,+0.00000)
leftShoulder         LeftShoulder         upperChest         (+0.02297,+0.09386,-0.00199) (+0.51010,+0.43077,+0.57420,-0.47384) (+0.02269,+1.33134,-0.01043) (+0.57193,+0.50758,+0.50758,-0.39701)
leftUpperArm         LeftArm              leftShoulder       (-0.00000,+0.09003,-0.00000) (+0.06446,+0.06402,+0.01947,+0.99567) (+0.11124,+1.31608,-0.00492) (+0.52125,+0.50155,+0.50155,-0.47455)
leftLowerArm         LeftForeArm          leftUpperArm       (-0.00000,+0.22426,-0.00000) (+0.02124,+0.02316,-0.03750,+0.99880) (+0.33526,+1.30565,-0.00304) (+0.48013,+0.52016,+0.52016,-0.47786)
leftHand             LeftHand             leftLowerArm       (-0.00000,+0.21645,+0.00000) (+0.03655,+0.03962,+0.03223,+0.99803) (+0.55097,+1.30518,+0.01476) (-0.45787,-0.50374,-0.50374,+0.53184)
leftThumbDistal      LeftHandThumbEnd     leftThumbProximal  (-0.00000,+0.02851,-0.00000) (+0.00390,+0.01555,-0.03968,+0.99908) (+0.60494,+1.29408,+0.08683) (+0.29007,+0.65862,+0.65862,-0.21976)
leftMiddleDistal     LeftHandMiddleEnd    leftMiddleIntermediate (+0.00000,+0.02228,+0.00000) (+0.02158,+0.02211,+0.00153,+0.99952) (+0.67357,+1.30990,+0.02261) (+0.52613,+0.50668,+0.50668,-0.45797)
rightShoulder        RightShoulder        upperChest         (-0.02297,+0.09386,-0.00199) (-0.51011,+0.43077,+0.57420,+0.47384) (-0.02326,+1.33135,-0.01043) (+0.57194,-0.50758,-0.50758,-0.39701)
rightUpperArm        RightArm             rightShoulder      (-0.00000,+0.09003,-0.00000) (+0.06454,-0.06403,-0.01984,+0.99566) (-0.11182,+1.31609,-0.00492) (+0.52140,-0.50136,-0.50136,-0.47478)
rightLowerArm        RightForeArm         rightUpperArm      (-0.00000,+0.22427,+0.00000) (+0.02127,-0.02319,+0.03800,+0.99878) (-0.33584,+1.30567,-0.00321) (-0.47999,+0.52022,+0.52022,+0.47787)
rightHand            RightHand            rightLowerArm      (+0.00000,+0.21645,-0.00000) (+0.03638,-0.03945,-0.03220,+0.99804) (-0.55154,+1.30523,+0.01465) (-0.45789,+0.50382,+0.50382,+0.53167)
rightThumbDistal     RightHandThumbEnd    rightThumbProximal (+0.00000,+0.02851,+0.00000) (+0.00391,-0.01556,+0.03964,+0.99909) (-0.60548,+1.29413,+0.08674) (-0.28984,+0.65868,+0.65868,+0.21969)
rightMiddleDistal    RightHandMiddleEnd   rightMiddleIntermediate (-0.00000,+0.02228,+0.00000) (+0.02158,-0.02212,-0.00152,+0.99952) (-0.67415,+1.30992,+0.02253) (+0.52618,-0.50673,-0.50673,-0.45780)
leftUpperLeg         LeftLeg              hips               (+0.07915,-0.04099,+0.00025) (+0.99582,-0.03098,-0.02576,+0.08199) (+0.07886,+0.89431,+0.00081) (+0.99914,-0.02849,-0.02849,-0.00964)
leftLowerLeg         LeftShin             leftUpperLeg       (-0.00000,+0.35915,-0.00000) (+0.01751,+0.01540,-0.01671,+0.99959) (+0.05821,+0.53581,-0.00552) (+0.99948,-0.01243,-0.01243,-0.02717)
leftFoot             LeftFoot             leftLowerLeg       (-0.00000,+0.40127,-0.00000) (-0.53693,+0.04523,-0.03403,+0.84172) (+0.04797,+0.13525,-0.02719) (+0.85686,+0.02899,+0.02899,+0.51392)
leftToes             LeftToeBase          leftFoot           (-0.00000,+0.12559,+0.00000) (-0.21594,+0.14563,-0.04557,+0.96441) (+0.05047,+0.07621,+0.08363) (+0.70984,+0.13558,+0.13558,+0.67776)
rightUpperLeg        RightLeg             hips               (-0.07915,-0.04099,+0.00025) (+0.99582,+0.03098,+0.02576,+0.08199) (-0.07943,+0.89431,+0.00081) (+0.99914,+0.02849,+0.02849,-0.00964)
rightLowerLeg        RightShin            rightUpperLeg      (-0.00000,+0.35915,+0.00000) (+0.01751,-0.01540,+0.01671,+0.99959) (-0.05879,+0.53581,-0.00552) (+0.99948,+0.01243,+0.01243,-0.02717)
rightFoot            RightFoot            rightLowerLeg      (+0.00000,+0.40127,+0.00000) (-0.53693,-0.04522,+0.03402,+0.84172) (-0.04854,+0.13525,-0.02719) (+0.85686,-0.02898,-0.02898,+0.51392)
rightToes            RightToeBase          rightFoot           (-0.00000,+0.12559,-0.00000) (-0.21594,-0.14554,+0.04554,+0.96442) (-0.05104,+0.07621,+0.08363) (+0.70986,-0.13551,-0.13551,+0.67777)
```

### B.2 `humanis-wick.vrm` — all 21 humanoid bones (canonical rest transforms)

Columns: bone, parent, `t_local` (m), `L_local` (xyzw), `P_world` (m), `O_world` (xyzw). Rest FK
residual 1.2e-16 m / 0°.

```
bone                 parent             t_local(m)                     L_local xyzw                   P_world(m)                     O_world xyzw
hips                 None               (+0.00000,+0.58000,+0.00000) (+0.00000,+0.00000,+0.00000,+1.00000) (+0.00000,+0.58000,+0.00000) (+0.00000,+0.00000,+0.00000,+1.00000)
spine                hips               (+0.00000,+0.16000,+0.00000) (+0.00000,+0.00000,+0.00000,+1.00000) (+0.00000,+0.74000,+0.00000) (+0.00000,+0.00000,+0.00000,+1.00000)
chest                spine              (+0.00000,+0.16000,+0.00000) (+0.00000,+0.00000,+0.00000,+1.00000) (+0.00000,+0.90000,+0.00000) (+0.00000,+0.00000,+0.00000,+1.00000)
neck                 chest              (+0.00000,+0.14000,+0.00000) (+0.00000,+0.00000,+0.00000,+1.00000) (+0.00000,+1.04000,+0.00000) (+0.00000,+0.00000,+0.00000,+1.00000)
head                 neck               (+0.00000,+0.08000,+0.00000) (+0.00000,+0.00000,+0.00000,+1.00000) (+0.00000,+1.12000,+0.00000) (+0.00000,+0.00000,+0.00000,+1.00000)
leftShoulder         chest              (+0.03000,+0.10000,+0.00000) (+0.50000,+0.50000,+0.50000,-0.50000) (+0.03000,+1.00000,+0.00000) (+0.50000,+0.50000,+0.50000,-0.50000)
leftUpperArm         leftShoulder       (+0.00000,+0.13000,+0.00000) (+0.00000,+0.00000,+0.00000,+1.00000) (+0.16000,+1.00000,+0.00000) (-0.50000,-0.50000,-0.50000,+0.50000)
leftLowerArm         leftUpperArm       (+0.00000,+0.20000,+0.00000) (+0.00000,+0.00000,+0.00000,+1.00000) (+0.36000,+1.00000,+0.00000) (-0.50000,-0.50000,-0.50000,+0.50000)
leftHand             leftLowerArm       (+0.00000,+0.18000,+0.00000) (+0.00000,+0.00000,+0.00000,+1.00000) (+0.54000,+1.00000,+0.00000) (-0.50000,-0.50000,-0.50000,+0.50000)
rightShoulder        chest              (-0.03000,+0.10000,+0.00000) (-0.50000,+0.50000,+0.50000,+0.50000) (-0.03000,+1.00000,+0.00000) (-0.50000,+0.50000,+0.50000,+0.50000)
rightUpperArm        rightShoulder      (+0.00000,+0.13000,+0.00000) (+0.00000,-0.00000,+0.00000,+1.00000) (-0.16000,+1.00000,+0.00000) (-0.50000,+0.50000,+0.50000,+0.50000)
rightLowerArm        rightUpperArm      (+0.00000,+0.20000,+0.00000) (+0.00000,+0.00000,+0.00000,+1.00000) (-0.36000,+1.00000,+0.00000) (-0.50000,+0.50000,+0.50000,+0.50000)
rightHand            rightLowerArm      (+0.00000,+0.18000,+0.00000) (+0.00000,+0.00000,+0.00000,+1.00000) (-0.54000,+1.00000,+0.00000) (-0.50000,+0.50000,+0.50000,+0.50000)
leftUpperLeg         hips               (+0.10000,-0.02000,+0.00000) (+1.00000,+0.00000,-0.00000,+0.00000) (+0.10000,+0.56000,+0.00000) (+1.00000,+0.00000,-0.00000,+0.00000)
leftLowerLeg         leftUpperLeg       (+0.00000,+0.26000,+0.00000) (+0.00000,+0.00000,+0.00000,+1.00000) (+0.10000,+0.30000,+0.00000) (+1.00000,+0.00000,+0.00000,+0.00000)
leftFoot             leftLowerLeg       (+0.00000,+0.24500,+0.00000) (-0.57864,+0.00000,-0.00000,+0.81558) (+0.10000,+0.05500,+0.00000) (+0.81558,-0.00000,-0.00000,+0.57864)
leftToes             leftFoot           (+0.00000,+0.10595,+0.00000) (-0.00000,+0.98586,-0.16754,+0.00000) (+0.10000,+0.02000,+0.10000) (+0.00000,+0.70711,+0.70711,+0.00000)
rightUpperLeg        hips               (-0.10000,-0.02000,+0.00000) (+1.00000,+0.00000,-0.00000,+0.00000) (-0.10000,+0.56000,+0.00000) (+1.00000,+0.00000,-0.00000,+0.00000)
rightLowerLeg        rightUpperLeg      (+0.00000,+0.26000,+0.00000) (+0.00000,+0.00000,+0.00000,+1.00000) (-0.10000,+0.30000,+0.00000) (+1.00000,+0.00000,+0.00000,+0.00000)
rightFoot            rightLowerLeg      (+0.00000,+0.24500,+0.00000) (-0.57864,+0.00000,-0.00000,+0.81558) (-0.10000,+0.05500,+0.00000) (+0.81558,-0.00000,-0.00000,+0.57864)
rightToes            rightFoot          (+0.00000,+0.10595,+0.00000) (-0.00000,+0.98586,-0.16754,+0.00000) (-0.10000,+0.02000,+0.10000) (+0.00000,+0.70711,+0.70711,+0.00000)
```


### B.3 `VRM1_Constraint_Twist_Sample.vrm` — mapped bones (canonical rest transforms)

Public VRM 1.0 fixture; columns as B.2. 28 mapped bones (every mapped bone but the absent jaw).

```
bone                 parent             t_local(m)                     L_local xyzw                   P_world(m)                     O_world xyzw
hips                 None               (+0.00000,+0.90808,+0.00358) (+0.11768,+0.00000,+0.00000,+0.99305) (+0.00000,+0.90808,+0.00358) (+0.11768,+0.00000,+0.00000,+0.99305)
spine                hips               (+0.00000,+0.05355,+0.00000) (-0.10428,+0.00000,+0.00000,+0.99455) (+0.00000,+0.96015,+0.01609) (+0.01349,+0.00000,+0.00000,+0.99991)
leftUpperLeg         hips               (+0.07716,-0.03953,+0.00574) (-0.10729,+0.00000,+0.00000,+0.99423) (+0.07716,+0.86830,-0.00008) (+0.01046,+0.00000,+0.00000,+0.99995)
rightUpperLeg        hips               (-0.07716,-0.03953,+0.00574) (-0.10729,+0.00000,+0.00000,+0.99423) (-0.07716,+0.86830,-0.00008) (+0.01046,+0.00000,+0.00000,+0.99995)
chest                spine              (+0.00000,+0.11305,+0.00000) (-0.08102,+0.00000,+0.00000,+0.99671) (+0.00000,+1.07316,+0.01914) (-0.06757,+0.00000,+0.00000,+0.99771)
leftLowerLeg         leftUpperLeg       (+0.00000,-0.35298,+0.00000) (+0.01957,+0.00000,+0.00000,+0.99981) (+0.07716,+0.51540,-0.00747) (+0.03002,+0.00000,+0.00000,+0.99955)
rightLowerLeg        rightUpperLeg      (+0.00000,-0.35298,+0.00000) (+0.01957,+0.00000,+0.00000,+0.99981) (-0.07716,+0.51540,-0.00747) (+0.03002,+0.00000,+0.00000,+0.99955)
upperChest           chest              (+0.00000,+0.10863,+0.00000) (-0.07342,+0.00000,+0.00000,+0.99730) (+0.00000,+1.18080,+0.00450) (-0.14064,+0.00000,+0.00000,+0.99006)
leftFoot             leftLowerLeg       (+0.00000,-0.41549,+0.00000) (-0.03002,+0.00000,+0.00000,+0.99955) (+0.07716,+0.10065,-0.03240) (+0.00000,+0.00000,+0.00000,+1.00000)
rightFoot            rightLowerLeg      (+0.00000,-0.41549,+0.00000) (-0.03002,+0.00000,+0.00000,+0.99955) (-0.07716,+0.10065,-0.03240) (+0.00000,+0.00000,+0.00000,+1.00000)
neck                 upperChest         (+0.00000,+0.13774,+0.00000) (+0.20190,+0.00000,+0.00000,+0.97941) (+0.00000,+1.31309,-0.03386) (+0.06215,+0.00000,+0.00000,+0.99807)
leftShoulder         upperChest         (+0.02240,+0.10985,+0.00065) (+0.14028,+0.00993,-0.06991,+0.98759) (+0.02240,+1.28649,-0.02547) (+0.00000,+0.00000,-0.07062,+0.99750)
rightShoulder        upperChest         (-0.02240,+0.10985,+0.00065) (+0.14028,-0.00993,+0.06991,+0.98759) (-0.02240,+1.28649,-0.02547) (+0.00000,+0.00000,+0.07062,+0.99750)
leftToes             leftFoot           (+0.00000,-0.06305,+0.11069) (+0.00000,+0.00000,+0.00000,+1.00000) (+0.07716,+0.03760,+0.07829) (+0.00000,+0.00000,+0.00000,+1.00000)
rightToes            rightFoot          (+0.00000,-0.06305,+0.11069) (+0.00000,+0.00000,+0.00000,+1.00000) (-0.07716,+0.03760,+0.07829) (+0.00000,+0.00000,+0.00000,+1.00000)
head                 neck               (+0.00000,+0.07374,+0.00000) (+0.46796,+0.53011,+0.46796,+0.53011) (+0.00000,+1.38627,-0.02471) (+0.50000,+0.50000,+0.50000,+0.50000)
leftUpperArm         leftShoulder       (+0.08703,+0.00000,+0.00000) (+0.00000,+0.00000,+0.07062,+0.99750) (+0.10856,+1.27423,-0.02547) (+0.00000,+0.00000,+0.00000,+1.00000)
rightUpperArm        rightShoulder      (-0.08703,+0.00000,+0.00000) (+0.00000,+0.00000,-0.07062,+0.99750) (-0.10856,+1.27423,-0.02547) (+0.00000,+0.00000,+0.00000,+1.00000)
leftEye              head               (+0.06264,+0.02144,+0.01732) (-0.50000,-0.50000,-0.50000,+0.50000) (+0.01732,+1.44891,-0.00327) (+0.00000,+0.00000,+0.00000,+1.00000)
rightEye             head               (+0.06264,+0.02144,-0.01732) (-0.50000,-0.50000,-0.50000,+0.50000) (-0.01732,+1.44891,-0.00327) (+0.00000,+0.00000,+0.00000,+1.00000)
leftLowerArm         leftUpperArm       (+0.21985,+0.00000,+0.00000) (+0.01217,+0.00087,-0.00001,+0.99993) (+0.32841,+1.27423,-0.02547) (+0.01217,+0.00087,-0.00001,+0.99993)
rightLowerArm        rightUpperArm      (-0.21985,+0.00000,+0.00000) (+0.01218,+0.00087,-0.00001,+0.99993) (-0.32841,+1.27423,-0.02547) (+0.01218,+0.00087,-0.00001,+0.99993)
leftHand             leftLowerArm       (+0.21469,+0.00000,+0.00000) (+0.00000,+0.00000,+0.00000,+1.00000) (+0.54309,+1.27423,-0.02585) (+0.01217,+0.00087,-0.00001,+0.99993)
rightHand            rightLowerArm      (-0.21469,+0.00000,+0.00000) (+0.00000,+0.00000,+0.00000,+1.00000) (-0.54309,+1.27423,-0.02510) (+0.01218,+0.00087,-0.00001,+0.99993)
leftMiddleDistal     leftMiddleIntermediate (+0.02286,+0.00000,+0.00000) (+0.00000,+0.00000,+0.00000,+1.00000) (+0.66939,+1.28156,-0.02396) (+0.01217,+0.00087,-0.00001,+0.99993)
leftThumbDistal      leftThumbProximal  (+0.02866,+0.00000,+0.00000) (+0.00000,+0.00000,+0.00000,+1.00000) (+0.60478,+1.25964,+0.03748) (+0.68074,-0.24318,+0.21492,+0.65671)
rightMiddleDistal    rightMiddleIntermediate (-0.02286,+0.00000,+0.00000) (+0.00000,+0.00000,+0.00000,+1.00000) (-0.66939,+1.28156,-0.02277) (+0.01218,+0.00087,-0.00001,+0.99993)
rightThumbDistal     rightThumbProximal (-0.02866,+0.00000,+0.00000) (+0.00000,+0.00000,+0.00000,+1.00000) (-0.60456,+1.25964,+0.03844) (+0.68037,+0.24433,-0.21611,+0.65628)
```

### B.4 `Seed-san.vrm` — mapped bones (canonical rest transforms)

Public VRM 1.0 fixture; 25 mapped bones (no upperChest, eyes or jaw; all 30 finger bones map to the SOMA end markers at the distals).

```
bone                 parent             t_local(m)                     L_local xyzw                   P_world(m)                     O_world xyzw
hips                 None               (+0.00000,+0.79558,-0.03385) (+0.09120,+0.00000,+0.00000,+0.99583) (+0.00000,+0.79558,-0.03385) (+0.09120,+0.00000,+0.00000,+0.99583)
spine                hips               (+0.00000,+0.13893,+0.00000) (-0.09234,+0.00000,+0.00000,+0.99573) (+0.00000,+0.93220,-0.00861) (-0.00115,+0.00000,+0.00000,+1.00000)
leftUpperLeg         hips               (+0.08912,+0.01770,+0.03849) (+0.99510,+0.00065,+0.00602,+0.09865) (+0.08912,+0.80600,+0.00722) (+0.99995,+0.00009,+0.00606,+0.00749)
rightUpperLeg        hips               (-0.08912,+0.01770,+0.03849) (+0.99510,-0.00065,-0.00602,+0.09865) (-0.08912,+0.80600,+0.00722) (+0.99995,-0.00009,-0.00606,+0.00749)
chest                spine              (+0.00000,+0.12428,+0.00000) (-0.02060,+0.00000,+0.00000,+0.99979) (+0.00000,+1.05648,-0.00889) (-0.02175,+0.00000,+0.00000,+0.99976)
leftLowerLeg         leftUpperLeg       (+0.00000,+0.34247,+0.00000) (+0.03374,+0.00277,-0.00004,+0.99943) (+0.08916,+0.46356,+0.01235) (+0.99962,+0.00035,+0.00882,-0.02626)
rightLowerLeg        rightUpperLeg      (+0.00000,+0.34247,+0.00000) (+0.03374,-0.00277,+0.00004,+0.99943) (-0.08916,+0.46356,+0.01235) (+0.99962,-0.00035,-0.00882,-0.02626)
neck                 chest              (+0.00000,+0.23259,+0.00005) (+0.10105,+0.00000,+0.00000,+0.99488) (+0.00000,+1.28885,-0.01896) (+0.07939,+0.00000,+0.00000,+0.99684)
leftShoulder         chest              (+0.04339,+0.20849,+0.03749) (-0.57593,-0.40444,-0.48346,+0.52058) (+0.04339,+1.26640,+0.01949) (-0.58711,-0.41485,-0.47455,+0.50793)
rightShoulder        chest              (-0.04339,+0.20849,+0.03749) (-0.57593,+0.40444,+0.48346,+0.52058) (-0.04339,+1.26640,+0.01949) (-0.58711,+0.41485,+0.47455,+0.50793)
leftFoot             leftLowerLeg       (+0.00004,+0.38811,-0.00266) (-0.57844,-0.00722,-0.00420,+0.81568) (+0.08961,+0.07585,-0.00536) (+0.83062,-0.00042,+0.00029,+0.55684)
rightFoot            rightLowerLeg      (-0.00004,+0.38811,-0.00266) (-0.57844,+0.00722,+0.00420,+0.81568) (-0.08961,+0.07585,-0.00536) (+0.83062,+0.00042,-0.00029,+0.55684)
head                 neck               (+0.00000,+0.04372,+0.00000) (-0.08128,+0.00000,+0.00000,+0.99669) (+0.00000,+1.33202,-0.01204) (-0.00189,+0.00000,+0.00000,+1.00000)
leftUpperArm         leftShoulder       (-0.01190,+0.10628,-0.01882) (+0.12701,+0.73423,-0.01668,+0.66671) (+0.14140,+1.23285,-0.01306) (+0.02843,+0.02628,-0.70325,+0.70989)
rightUpperArm        rightShoulder      (+0.01190,+0.10628,-0.01882) (+0.12701,-0.73423,+0.01668,+0.66671) (-0.14140,+1.23285,-0.01306) (+0.02843,-0.02628,+0.70325,+0.70989)
leftToes             leftFoot           (+0.00000,+0.15928,+0.00000) (+0.00051,+0.98648,-0.16385,-0.00008) (+0.08944,+0.01534,+0.14198) (+0.00000,+0.68541,+0.72815,+0.00000)
rightToes            rightFoot          (+0.00000,+0.15928,+0.00000) (-0.00051,+0.98648,-0.16385,+0.00008) (-0.08944,+0.01534,+0.14198) (+0.00000,+0.68541,+0.72815,+0.00000)
leftLowerArm         leftUpperArm       (+0.00000,+0.25507,+0.00000) (-0.01188,-0.10520,-0.01125,+0.99432) (+0.39646,+1.23522,-0.01219) (-0.05444,-0.03987,-0.70991,+0.70105)
rightLowerArm        rightUpperArm      (+0.00000,+0.25507,+0.00000) (-0.01188,+0.10520,+0.01125,+0.99432) (-0.39646,+1.23522,-0.01219) (-0.05445,+0.03987,+0.70991,+0.70105)
leftHand             leftLowerArm       (-0.00445,+0.21990,+0.00037) (+0.00910,+0.74412,+0.00241,+0.66798) (+0.61635,+1.23662,-0.01675) (+0.49817,+0.48871,-0.51267,+0.50016)
rightHand            rightLowerArm      (+0.00445,+0.21990,+0.00037) (+0.00910,-0.74412,-0.00241,+0.66798) (-0.61635,+1.23662,-0.01675) (+0.49817,-0.48870,+0.51267,+0.50017)
leftThumbDistal      leftThumbProximal  (+0.00000,+0.02676,+0.00000) (-0.05615,+0.04191,+0.00136,+0.99754) (+0.67512,+1.22936,+0.04815) (+0.68854,+0.57445,+0.07750,+0.43578)
leftMiddleDistal     leftMiddleIntermediate (+0.00000,+0.02501,+0.00000) (-0.03126,-0.02739,-0.00210,+0.99913) (+0.75646,+1.23845,-0.00382) (+0.46759,+0.50529,-0.49804,+0.52726)
rightThumbDistal     rightThumbProximal (+0.00000,+0.02676,+0.00000) (-0.05615,-0.04191,-0.00136,+0.99754) (-0.67512,+1.22936,+0.04815) (+0.68854,-0.57445,-0.07750,+0.43579)
rightMiddleDistal    rightMiddleIntermediate (+0.00000,+0.02501,+0.00000) (+0.03126,-0.02739,-0.00210,-0.99913) (-0.75646,+1.23845,-0.00382) (+0.46759,-0.50529,+0.49803,+0.52726)
```

### B.5 `Sendagaya_Shibu.vrm` — mapped bones (canonical rest transforms)

Public VRM 0.x fixture after the 180-degree yaw into the VRM 1.0 frame; 28 mapped bones (no jaw). Bone names are the canonical VRM 1.0 names (`leftThumbProximal` in the file maps to `leftThumbMetacarpal`, `leftThumbIntermediate` to `leftThumbProximal`). Every non-root canonical rest local rotation is the identity and every rest world orientation is `Ry(180)` = (0, 1, 0, 0).

```
bone                 parent             t_local(m)                     L_local xyzw                   P_world(m)                     O_world xyzw
hips                 None               (-0.00026,+0.90973,+0.00577) (+0.00000,+1.00000,+0.00000,+0.00000) (-0.00026,+0.90973,+0.00577) (+0.00000,+1.00000,+0.00000,+0.00000)
spine                hips               (+0.00000,+0.05291,-0.00982) (+0.00000,+0.00000,+0.00000,+1.00000) (-0.00026,+0.96264,+0.01560) (+0.00000,+1.00000,+0.00000,+0.00000)
leftUpperLeg         hips               (-0.07712,-0.03995,+0.00350) (+0.00000,+0.00000,+0.00000,+1.00000) (+0.07687,+0.86978,+0.00227) (+0.00000,+1.00000,+0.00000,+0.00000)
rightUpperLeg        hips               (+0.07712,-0.03995,+0.00350) (+0.00000,+0.00000,+0.00000,+1.00000) (-0.07738,+0.86978,+0.00227) (+0.00000,+1.00000,+0.00000,+0.00000)
chest                spine              (+0.00000,+0.11399,-0.01417) (+0.00000,+0.00000,+0.00000,+1.00000) (-0.00026,+1.07663,+0.02977) (+0.00000,+1.00000,+0.00000,+0.00000)
leftLowerLeg         leftUpperLeg       (+0.02027,-0.35219,+0.00633) (+0.00000,+0.00000,+0.00000,+1.00000) (+0.05660,+0.51759,-0.00405) (+0.00000,+1.00000,+0.00000,+0.00000)
rightLowerLeg        rightUpperLeg      (-0.02027,-0.35219,+0.00633) (+0.00000,+0.00000,+0.00000,+1.00000) (-0.05711,+0.51759,-0.00405) (+0.00000,+1.00000,+0.00000,+0.00000)
upperChest           chest              (+0.00000,+0.12410,+0.01364) (+0.00000,+0.00000,+0.00000,+1.00000) (-0.00026,+1.20073,+0.01612) (+0.00000,+1.00000,+0.00000,+0.00000)
leftFoot             leftLowerLeg       (+0.01035,-0.41464,+0.02117) (+0.00000,+0.00000,+0.00000,+1.00000) (+0.04625,+0.10294,-0.02523) (+0.00000,+1.00000,+0.00000,+0.00000)
rightFoot            rightLowerLeg      (-0.01035,-0.41464,+0.02117) (+0.00000,+0.00000,+0.00000,+1.00000) (-0.04676,+0.10294,-0.02523) (+0.00000,+1.00000,+0.00000,+0.00000)
neck                 upperChest         (+0.00000,+0.11462,+0.03340) (+0.00000,+0.00000,+0.00000,+1.00000) (-0.00026,+1.31535,-0.01727) (+0.00000,+1.00000,+0.00000,+0.00000)
leftShoulder         upperChest         (-0.02239,+0.08726,+0.02744) (+0.00000,+0.00000,+0.00000,+1.00000) (+0.02213,+1.28800,-0.01132) (+0.00000,+1.00000,+0.00000,+0.00000)
rightShoulder        upperChest         (+0.02239,+0.08726,+0.02744) (+0.00000,+0.00000,+0.00000,+1.00000) (-0.02264,+1.28800,-0.01132) (+0.00000,+1.00000,+0.00000,+0.00000)
leftToes             leftFoot           (-0.00147,-0.06336,-0.11060) (+0.00000,+0.00000,+0.00000,+1.00000) (+0.04772,+0.03958,+0.08537) (+0.00000,+1.00000,+0.00000,+0.00000)
rightToes            rightFoot          (+0.00147,-0.06336,-0.11060) (+0.00000,+0.00000,+0.00000,+1.00000) (-0.04822,+0.03958,+0.08537) (+0.00000,+1.00000,+0.00000,+0.00000)
head                 neck               (+0.00000,+0.07221,-0.00931) (+0.00000,+0.00000,+0.00000,+1.00000) (-0.00026,+1.38756,-0.00796) (+0.00000,+1.00000,+0.00000,+0.00000)
leftUpperArm         leftShoulder       (-0.08629,-0.01487,-0.00536) (+0.00000,+0.00000,+0.00000,+1.00000) (+0.10842,+1.27313,-0.00595) (+0.00000,+1.00000,+0.00000,+0.00000)
rightUpperArm        rightShoulder      (+0.08629,-0.01487,-0.00536) (+0.00000,+0.00000,+0.00000,+1.00000) (-0.10894,+1.27313,-0.00595) (+0.00000,+1.00000,+0.00000,+0.00000)
leftEye              head               (-0.02084,+0.06215,-0.02836) (+0.00000,+0.00000,+0.00000,+1.00000) (+0.02058,+1.44971,+0.02040) (+0.00000,+1.00000,+0.00000,+0.00000)
rightEye             head               (+0.02084,+0.06215,-0.02836) (+0.00000,+0.00000,+0.00000,+1.00000) (-0.02109,+1.44971,+0.02040) (+0.00000,+1.00000,+0.00000,+0.00000)
leftLowerArm         leftUpperArm       (-0.21901,-0.01020,-0.00184) (+0.00000,+0.00000,+0.00000,+1.00000) (+0.32743,+1.26293,-0.00412) (+0.00000,+1.00000,+0.00000,+0.00000)
rightLowerArm        rightUpperArm      (+0.21901,-0.01020,-0.00184) (+0.00000,+0.00000,+0.00000,+1.00000) (-0.32794,+1.26293,-0.00412) (+0.00000,+1.00000,+0.00000,+0.00000)
leftHand             leftLowerArm       (-0.21357,-0.00047,-0.01763) (+0.00000,+0.00000,+0.00000,+1.00000) (+0.54101,+1.26247,+0.01351) (+0.00000,+1.00000,+0.00000,+0.00000)
rightHand            rightLowerArm      (+0.21357,-0.00047,-0.01763) (+0.00000,+0.00000,+0.00000,+1.00000) (-0.54152,+1.26247,+0.01351) (+0.00000,+1.00000,+0.00000,+0.00000)
leftMiddleDistal     leftMiddleIntermediate (-0.02268,-0.00241,-0.00094) (+0.00000,+0.00000,+0.00000,+1.00000) (+0.66670,+1.26708,+0.02167) (+0.00000,+1.00000,+0.00000,+0.00000)
leftThumbDistal      leftThumbProximal  (-0.02132,-0.00151,-0.01903) (+0.00000,+0.00000,+0.00000,+1.00000) (+0.59665,+1.25134,+0.08368) (+0.00000,+1.00000,+0.00000,+0.00000)
rightMiddleDistal    rightMiddleIntermediate (+0.02268,-0.00241,-0.00094) (+0.00000,+0.00000,+0.00000,+1.00000) (-0.66721,+1.26709,+0.02167) (+0.00000,+1.00000,+0.00000,+0.00000)
rightThumbDistal     rightThumbProximal (+0.02132,-0.00150,-0.01904) (+0.00000,+0.00000,+0.00000,+1.00000) (-0.59715,+1.25138,+0.08370) (+0.00000,+1.00000,+0.00000,+0.00000)
```
</br>

## Appendix C — Worked pose numbers (T4)

### C.1 Home-made fixture — `humanis-default.vrm`

Input pose on `humanis-default`: `N(leftUpperArm) = Rz(−45°)`, `N(leftLowerArm) = Ry(−90°)`, all
other `N = I`; root at rest. Quaternions xyzw, positions metres; values rounded to 5 decimals.

```
VRM default:
  leftUpperArm   Delta_q=(+0.00000,+0.00000,-0.38268,+0.92388) Wm_q=(+0.67351,+0.26389,+0.64497,-0.24649) P=(+0.11124,+1.31608,-0.00492)
  leftLowerArm   Delta_q=(-0.27060,-0.65328,-0.27060,+0.65328) Wm_q=(+0.24391,+0.66282,+0.64202,+0.29831) P=(+0.26227,+1.15031,-0.00304)
  leftHand       Delta_q=(-0.27060,-0.65328,-0.27060,+0.65328) Wm_q=(+0.25026,+0.68894,+0.63580,+0.24185) P=(+0.24934,+1.16257,+0.21267)
SOMA 30-joint:
  LeftShoulder       Delta_q=(+0.00000,+0.00000,+0.00000,+1.00000) Wm_q=(+0.69611,+0.12427,-0.12427,+0.69610) rot6d=(+0.93823,+0.00001,-0.34602; +0.34602,-0.00001,+0.93823) P=(+0.01608,+1.42916,+0.04215)
  LeftArm            Delta_q=(+0.00000,+0.00000,-0.38268,+0.92388) Wm_q=(+0.65330,-0.27057,-0.27062,+0.65326) rot6d=(+0.70711,-0.70711,-0.00009; +0.00005,-0.00007,+1.00000) P=(+0.16528,+1.42916,-0.01287)
  LeftForeArm        Delta_q=(-0.27060,-0.65328,-0.27060,+0.65328) Wm_q=(+0.27057,-0.65329,+0.27063,+0.65327) rot6d=(-0.00006,+0.00007,+1.00000; -0.70712,+0.70710,-0.00009) P=(+0.36849,+1.22595,-0.01290)
  LeftHand           Delta_q=(-0.27060,-0.65328,-0.27060,+0.65328) Wm_q=(+0.32490,-0.62802,+0.32497,+0.62803) rot6d=(-0.00004,+0.00010,+1.00000; -0.81627,+0.57768,-0.00009) P=(+0.36848,+1.22596,+0.25804)
  LeftHandThumbEnd   Delta_q=(-0.27060,-0.65328,-0.27060,+0.65328) Wm_q=(+0.65329,-0.27060,+0.65328,+0.27060) rot6d=(+0.00001,-0.00000,+1.00000; -0.70710,-0.70711,+0.00001) P=(+0.31153,+1.23737,+0.38073)
```

### C.2 Public fixture — `VRM1_Constraint_Twist_Sample.vrm`

Same input pose on the public VRM 1.0 fixture (`N(leftUpperArm) = Rz(−45°)`,
`N(leftLowerArm) = Ry(−90°)`, all other `N = I`; root at rest):

```
VRM1_Constraint_Twist_Sample:
  leftUpperArm   Delta_q=(+0.00000,+0.00000,-0.38268,+0.92388) Wm_q=(+0.00000,+0.00000,-0.38268,+0.92388) P=(+0.10856,+1.27423,-0.02547)
  leftLowerArm   Delta_q=(-0.27060,-0.65328,-0.27060,+0.65328) Wm_q=(-0.26239,-0.65596,-0.26287,+0.65709) P=(+0.26402,+1.11877,-0.02547)
  leftHand       Delta_q=(-0.27060,-0.65328,-0.27060,+0.65328) Wm_q=(-0.26239,-0.65596,-0.26287,+0.65709) P=(+0.26428,+1.11851,+0.18921)
SOMA 30-joint (same input; the SOMA rest pose is identical):
  LeftShoulder       Delta_q=(+0.00000,+0.00000,+0.00000,+1.00000) Wm_q=(+0.69611,+0.12427,-0.12427,+0.69610) rot6d=(+0.93823,+0.00001,-0.34602; +0.34602,-0.00001,+0.93823) P=(+0.01608,+1.42916,+0.04215)
  LeftArm            Delta_q=(+0.00000,+0.00000,-0.38268,+0.92388) Wm_q=(+0.65330,-0.27057,-0.27062,+0.65326) rot6d=(+0.70711,-0.70711,-0.00009; +0.00005,-0.00007,+1.00000) P=(+0.16528,+1.42916,-0.01287)
  LeftForeArm        Delta_q=(-0.27060,-0.65328,-0.27060,+0.65328) Wm_q=(+0.27057,-0.65329,+0.27063,+0.65327) rot6d=(-0.00006,+0.00007,+1.00000; -0.70712,+0.70710,-0.00009) P=(+0.36849,+1.22595,-0.01290)
  LeftHand           Delta_q=(-0.27060,-0.65328,-0.27060,+0.65328) Wm_q=(+0.32490,-0.62802,+0.32497,+0.62803) rot6d=(-0.00004,+0.00010,+1.00000; -0.81626,+0.57768,-0.00009) P=(+0.36848,+1.22596,+0.25804)
  LeftHandThumbEnd   Delta_q=(-0.27060,-0.65328,-0.27060,+0.65328) Wm_q=(+0.65329,-0.27060,+0.65328,+0.27060) rot6d=(+0.00001,-0.00000,+1.00000; -0.70710,-0.70711,+0.00001) P=(+0.31153,+1.23737,+0.38073)
```

Round trip VRM → SOMA → VRM on this fixture: mapped rotation error 1.3e-5° (LeftThumbDistal),
position 0, bone length deviation 8.3e-7.

</br>
