# Mathematics of the VRM humanoid (0.x / 1.0) ↔ NVIDIA SOMA 30-joint conversion

> Companion to `docs/DESIGN.md`. Every formula, constant and worked number needed to implement the
> adapters and the retarget core is stated here; the design's canonical model and mapping table
> are quoted in §4 and are not redesigned here. Where the two documents disagree, §5.4 says so
> explicitly and proves which convention the formats require.
>
> Implementation status: the formula sheet of §12.3, the constants of §12.2 and the worked numbers
> of §12.5 (T1-T10) are implemented in `src/VrmSomaRetarget` and asserted by
> `tests/VrmSomaRetarget.Tests`; the measured results are the level-1 and level-2 evidence of §11.5.

## 0. How to read this document

**Evidence labels** (one per claim, used consistently):

- **[DOC]** — quoted or restated from an official specification or vendor documentation; link given.
- **[DATA]** — measured from a real file: the seven VRM fixtures, the SOMA-X asset
  `SOMA_neutral.npz`, the Kimodo standard T-pose assets and the Kimodo SOMA NPZ sample named in
  §1. Numbers were computed with a small NumPy GLB/BVH/NPZ reader and forward kinematics; they
  are reproducible from the files and hashes listed in §1.
- **[DERIVED]** — derived in this document from the definitions above.
- **[NUM]** — numerically checked by the computations described; the check and its residual are
  stated where it matters.
- **[ASSUMPTION]** — not settled by the sources or data; listed again in §13.

**Notation.** Bones/joints are `b`, their parent `p(b)` in the same rig. Model space is the
coordinate system of each skeleton's root (metres, +Y up, +Z forward, right-handed). A rotation
matrix is 3×3, column vectors; `R(q)` is the matrix of quaternion `q = (x, y, z, w)`, `q(R)` its
inverse. `A` is a node's **local** rotation (the glTF `rotation` property), `O` a bone's rest
**world** orientation (T-pose), `L = O_p⁻¹ O_b` its rest **local** rotation, `W_m` its posed
**world** orientation, and `Δ = W_m O⁻¹` its **world-space orientation delta** (identity at rest).
Superscripts `s`, `t` mark source and target rigs. Angles in radians internally, degrees in tables.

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

## 2. Frames, handedness and rotations

### 2.1 Axes and units

- **glTF / VRM 1.0 [DOC]**: glTF is right-handed; +Y up, +Z forward, −X right, so **+X is the model's
  left**; the front of the asset faces +Z; linear distances are metres; angles are radians; positive
  rotation is counter-clockwise. VRM uses glTF's metric units and defines a model space relative to
  the glTF scene root. VRM 1.0 requires a T-pose rest pose: standing straight toward +Z, symmetrical
  in X, feet parallel to +Z pointing +Z, grounded at Y = 0 in the mesh, arms horizontal (T), hands
  palm down (−Y), fingers extended along X; all node scales positive uniform.
- **SOMA [DOC]**: SOMA-X native units are centimetres, up +Y, forward +Z, right-handed; its metadata
  records `handedness: right`, `up_axis: +Y`, `forward_axis: +Z`. The SOMA **motion representation**
  is in **metres**, model space Y up with the XZ plane as the ground plane (the root's ground
  position is the root projected to Y = 0).
- **Measured agreement [DATA]**: all seven VRM fixtures have left-side humanoid bones at +X
  (`leftUpperArm` x = +0.11124 m humanis-default, +0.16 m humanis-wick, +0.10856 m
  VRM1_Constraint_Twist_Sample, +0.14140 m Seed-san, +0.10842 m Sendagaya_Shibu, +0.14701 m
  Sakurada_Fumiriya, +0.10837 m Sendagaya_Shino) and toes at +Z after the adapter's frame
  conversion (`leftToes` z − `leftFoot` z = +0.11082 m, +0.10 m, +0.11069 m, +0.14734 m,
  +0.11060 m, +0.13632 m, +0.11054 m respectively); all humanoid rest world rotations have
  determinant +1; SOMA's T-pose has `LeftArm` at x = +0.16523 m, `LeftToeBase` z = +0.15914 m >
  `LeftFoot` z = +0.02683 m. The three VRM 0.x files face -Z in the file itself (`leftToes − leftFoot` z =
  −0.11060 m Sendagaya_Shibu, −0.13632 m Sakurada_Fumiriya, −0.11054 m Sendagaya_Shino) and the
  adapter's 180-degree yaw turns them into the +Z frame. No axis swap is needed between VRM and
  SOMA motion space; the only unit change is SOMA-X's cm → m (×0.01) for data taken from native
  SOMA-X assets.

### 2.2 Node transforms (glTF)

- Local transform: `M_local = T · R · S` — with column vectors, transformations are applied
  right-to-left: scale, then rotation, then translation **[DOC glTF §3.5.3]**. A node's `matrix` is a 4×4 stored
  column-major **[DOC glTF §5.25.4]**; `rotation` is a unit quaternion in the order **(x, y, z, w)** with
  w the scalar **[DOC glTF §5.25.6]**; defaults are translation (0,0,0), rotation (0,0,0,1), scale (1,1,1).
- Global transform: `M_world(b) = M_world(parent(b)) · M_local(b)` **[DOC glTF §3.5.3]**.
- All humanoid bones in all seven fixtures have unit scale **[DATA]**, so the pose math below is
  pure rigid motion: `W_m(b) = W_m(parent(b)) · R(A(b))`, `P(b) = P(parent(b)) + W_m(parent(b)) · t(b)`,
  where `t` is the local translation and `A` the local rotation. Node matrices are accepted by the
  adapter (decompose to TRS; no shear); the sixteen JSON values are read in their column-major
  storage order directly — glTF column-major matches `System.Numerics.Matrix4x4`'s row-major
  row-vector layout, so they are never transposed — and none of the seven fixtures uses `matrix`
  or non-unit humanoid scale.
- VRM humanoid nodes may have **non-humanoid nodes between them** **[DOC humanoid.md]**; the parent of a
  humanoid bone is its nearest humanoid ancestor in the node tree. Measured **[DATA]**: in
  `humanis-default`, `hips` sits under a non-humanoid `Root` node and the eyes sit under
  `J_Adj_L/R_FaceEyeSet` nodes; `humanis-wick` has none; in `VRM1_Constraint_Twist_Sample` the hips
  sit under a non-humanoid `Root` node; in `Seed-san` the hips, the hands (`leftHand`/`rightHand`)
  and every finger-chain root sit under one intermediate node; in the three VRM 0.x files the hips
  sit under a non-humanoid root and the eyes under `J_Adj_L/R_FaceEyeSet` adjust nodes. The adapter
  must compose through intermediate nodes and use the resulting relative transform as the
  canonical local transform.

### 2.3 Quaternions: conventions, conversions, sign

`R(q)` for unit `q = (x, y, z, w)` **[DERIVED]**:

```
        ⎡ 1−2(y²+z²)   2(xy−zw)     2(xz+yw)  ⎤
R(q) =  ⎢ 2(xy+zw)     1−2(x²+z²)   2(yz−xw)  ⎥
        ⎣ 2(xz−yw)     2(yz+xw)     1−2(x²+y²) ⎦
```

`q(R)` (stable branch on the largest diagonal term) and `R(q) → q` is the standard Shepperd
conversion; the sign of `q` is arbitrary (`q` and `−q` give the same rotation, so `R(q)` has a
2-to-1 inverse). Conventions that must not drift:

- glTF / VRM node and animation rotations are `(x, y, z, w)`; `System.Numerics.Quaternion` is also
  `(X, Y, Z, W)`; `Quaternion.Multiply(a, b)` composes as `R(a) R(b)` (apply `b` then `a`).
- Canonical sign: store `q` with `w ≥ 0` (or the first non-zero component positive) when a single
  representative is needed. Between consecutive animation frames, flip `q_{k+1} → −q_{k+1}` when
  `q_k · q_{k+1} < 0` so interpolation takes the shortest arc.
- Angle between two orientations (sign-invariant):
  `θ(q₁, q₂) = 2·acos(min(1, |q₁·q₂|)) = acos(clamp((tr(R₁ᵀR₂)−1)/2, −1, 1))` **[DERIVED]**;
  **[NUM]** exact to 4 decimals for 0°/1°/90°/179.9° and identical for `−q`.
- Mirroring: with `M = diag(−1, 1, 1)`, `M R(u, θ) M = R(M u, −θ)` and `det(M R M) = +1`; a rotation
  must never be multiplied by `M` alone (that gives determinant −1). For left/right symmetric rest
  frames: `O_right = M O_left M`; a mirrored pose satisfies `N_right = M N_left M` (with `N` as in
  §5). **[DERIVED, NUM]**: 200 random rotations, max error 1.7e-6° (the float residual of `acos`).

### 2.4 Heading

Define the heading angle `θ` of a facing direction `f` in the ground plane (XZ) by

```
θ = atan2(f.x, f.z)            (E1)
```

so that `R_y(θ) · ẑ = (sin θ, 0, cos θ)`; `θ = 0` faces +Z, `θ = +90°` faces +X, and

```
        ⎡ cos θ  0  sin θ ⎤
R_y(θ) =⎢   0    1    0   ⎥            (E2)
        ⎣−sin θ  0  cos θ ⎦
```

**[DERIVED, NUM]**: verified for θ = −90°, −30°, 0°, 45°, 135°. MotionBricks's heading feature is
computed from **joint positions**, not from the root rotation **[DOC kernels.py]**:

```
across  = normalize( (P(RightLeg) − P(LeftLeg)) restricted to XZ )
forward = (0,1,0) × across
θ       = atan2(forward.x, forward.z)                     (E3)
```

With SOMA's left at +X, a character facing +Z has `RightLeg − LeftLeg ≈ −X`, `up × across = +Z`, and
`θ = 0` **[DATA]**: on a T-pose the leg positions give `θ = 0°` exactly; on posed frames the
Hips local +Y axis and the leg-derived heading (E3) differ by about 0.1° due to pelvis lean.
</br>

## 3. The two formats as measured

### 3.1 VRM humanoid — 0.x and 1.0 (from the spec and the seven `.vrm` files)

A `.vrm` is a GLB: a 12-byte header (`glTF`, version 2, total length), a JSON chunk, and a BIN
chunk. The humanoid map is `extensions.VRMC_vrm.humanoid.humanBones`, an object keyed by humanoid
bone name with `{ "node": <index into nodes[]> }` **[DOC humanoid.md]**. There are 55 bone names in
the vocabulary: 25 non-finger bones (hips, spine, chest, upperChest, neck, head, eyes, jaw,
shoulders, arms, hands, legs, feet, toes) and 30 finger bones (3 per finger × 5 fingers × 2 hands). Required
bones are `hips`, `spine`, `head`, both upper/lower arms and hands, both upper/lower legs and feet;
everything else is optional, with parent rules (e.g. `upperChest` requires `chest`, `leftEye` parent
`head`, fingers in chains) **[DOC humanoid.md]**. The parent of each humanoid bone is its nearest
humanoid ancestor; non-humanoid nodes may sit between humanoid bones, and a humanoid bone's scale
components must be positive (zero is not permitted) **[DOC humanoid.md]**.

A VRM 0.x file is the same GLB container with the extension `extensions.VRM`:
`humanoid.humanBones` is an array of `{ "bone": <name>, "node": <index> }`, and `meta` carries
`title`, `author`, `licenseName`, `otherLicenseUrl` **[DOC specification/0.0/README.md]**. The
VRM 0.x bone list is the VRM 1.0 55-bone vocabulary with the thumb chain named `ThumbProximal`,
`ThumbIntermediate`, `ThumbDistal` instead of `ThumbMetacarpal`, `ThumbProximal`, `ThumbDistal`
**[DOC specification/0.0/README.md; UniVRM `MigrationVrmHumanoid.cs`]**. Its "VRM rules" require
a T-pose, no local rotation and no scale on the bones, the model at the origin, and a model that
faces **-Z** **[DOC specification/0.0/README.md]**. The adapter brings a VRM 0.x rig into the
canonical VRM 1.0 frame with `R = Ry(180)` on the rest world transforms, `P'(b) = R P(b)`,
`O'(b) = R O(b)` (the VRM 1.0 migration's 180-degree rotation about Y **[DOC vrm1/changed]**).
Because `R` is a rotation, `t(b) = O'(p)ᵀ (P'(b) − P'(p))` and `L(b) = O'(p)ᵀ O'(b)` are unchanged
for every non-root bone; only the hips rest transform carries `R`. Measured on the three VRM
0.x fixtures **[DATA]**: every humanoid node has identity local rotation and unit scale, so each
canonical rest world orientation is exactly `Ry(180) = (0, 1, 0, 0)` and every non-root canonical
rest local rotation is the identity; the yawed world positions are the file positions with x and
z negated (e.g. Sendagaya_Shibu hips `(+0.00026, +0.90973, −0.00577)` m in the file becomes
`(−0.00026, +0.90973, +0.00577)` m canonically).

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

### 3.2 VRM Animation (`.vrma`, `VRMC_vrm_animation` 1.0)

- A `.vrma` is a glTF 2.0 file with no mesh: nodes form the humanoid hierarchy; `animations` uses
  the glTF core animation model; `VRMC_vrm_animation` sits at the root of `extensions` **[DOC
  VRMC_vrm_animation README]**. As a general rule the first animation is loaded; 30 fps is proposed
  as a guideline sampling rate.
- `humanoid.humanBones` maps a `VRMC_vrm` bone name (`hips`, `leftUpperArm`, …) to `{ "node": <index> }`; the binding is by **node index**, not node name **[DOC]**. `leftEye` and `rightEye`
  cannot be defined in `humanBones` and humanoid eye nodes cannot carry animation data; gaze is
  carried by `lookAt`, whose node rotation is converted to yaw/pitch with extrinsic ZXY and whose
  origin is `offsetFromHeadBone` relative to the head bone. `expressions.preset`/`custom` map an
  expression name to a node whose **X translation** is the weight, clamped to [0, 1].
- **Rest pose: there is no `rest` field.** The schema's root properties are `specVersion` (required),
  `humanoid`, `expressions`, `lookAt` **[DOC schema `VRMC_vrm_animation.schema.json`]**. The rest pose of a
  `.vrma` is its humanoid node hierarchy with no animation applied; those nodes must be in the VRM
  T-pose, and the spec adds that "the hierarchy of T-pose can have any rotation" **[DOC README]**. A
  `.vrma` therefore carries its rest rotations implicitly in the node TRS of the animation file.
- **Channel restrictions [DOC README]**: humanoid animation data must not include scales; it must not
  include translations for bones other than `hips`; it is strongly recommended that the T-pose
  hierarchy carry no separate scale. Rotation channels are glTF quaternions `(x, y, z, w)`.
- **Pose-data compatibility [DOC how_to_transform_human_pose.md]** (non-normative but the
  authoritative definition): pose data = translation values of `hips` + local rotations of humanoid
  bones; `rest rotation` = the rotation of a node in the VRM T-pose. Let `W` = world rest rotation of
  the bone, `L` = local rest rotation, `A.LocalRotation` = the pose's local rotation. The spec's
  conversion is

```
NormalizedLocalRotation = W · L⁻¹ · A.LocalRotation · W⁻¹            (VRM spec, E4)
B.LocalRotation         = L_B · W_B⁻¹ · NormalizedLocalRotation · W_B   (VRM spec, E5)
```

  and, when the presence of non-required bones differs, rotations of missing source bones are
  applied to descendants that would be affected (the spec's example: if the source has `upperChest`
  and the destination does not, the destination `neck`, `leftShoulder`, `rightShoulder` receive the
  product of `upperChest` and the bone's own rotation), and the hips translation scale is
  `scaling_factor = y_dst / y_src` with `y` the T-pose hips height ("consider the height of the hips
  as the length of the leg"). §5 proves (E4)–(E5) equals the **rest-normalized local rotation**
  equality `N_t = N_s`, the same object SOMA-X calls `R_rel`.
- **What this means for the adapter**: the humanoid node TRS in the `.vrma` is the rest pose of the
  clip; a reader builds the animation skeleton from it (same canonicalisation as §3.1), reads the
  channels into a `Pose` (rotation channels; hips translation), and never assumes the nodes' rest
  rotations are identity. The writer emits the target VRM's humanoid hierarchy in its T-pose, the
  `humanoid.humanBones` map (without eye bones if they cannot be defined for the target), rotation
  channels for every animated bone, one translation channel for `hips`, no scale channels, and
  `specVersion: "1.0"`.
- **General reading.** A channel value is a node-local transform relative to the node's parent in
  the file, and that parent need not be a humanoid bone: `humanoid.humanBones` binds by node
  index and the rest of the hierarchy is free. The reader therefore evaluates every sample
  through the full node chain — the rest TRS for a node without a channel, the sampled value for
  a node with one — to world transforms, and converts them to the canonical locals
  `A(b) = W(parent)^T W(b)` (root: `A(root) = W(root)`) and the model-space hips translation.
  When a joint's node sits directly under its humanoid parent's node, the sampled value is
  already that canonical local and is used unchanged. All channels are sampled on one common
  time base, the sorted union of their key times, so channels keyed at different times are
  interpolated instead of index-clamped. `LINEAR` (slerp for rotations, linear for
  translations), `STEP` and `CUBICSPLINE` (value/tangent triplets, glTF 2.0 Appendix C) are
  supported; any other interpolation is rejected with the error diagnostic
  `VRMA_UNSUPPORTED_INTERPOLATION` and `IsValid == false`.

### 3.3 NVIDIA SOMA 30-joint skeleton and motion representation

- **Joint names in model order [DOC manifest `soma_n1.json`]** (index: name):
  0 Hips, 1 Spine1, 2 Spine2, 3 Chest, 4 Neck1, 5 Neck2, 6 Head, 7 Jaw, 8 LeftEye, 9 RightEye,
  10 LeftShoulder, 11 LeftArm, 12 LeftForeArm, 13 LeftHand, 14 LeftHandThumbEnd, 15 LeftHandMiddleEnd,
  16 RightShoulder, 17 RightArm, 18 RightForeArm, 19 RightHand, 20 RightHandThumbEnd,
  21 RightHandMiddleEnd, 22 LeftLeg, 23 LeftShin, 24 LeftFoot, 25 LeftToeBase, 26 RightLeg,
  27 RightShin, 28 RightFoot, 29 RightToeBase.
- **Hierarchy**: the 30 joints are a subset of SOMA-X's public 78-joint skeleton (`Root` + 77
  controllable joints) **[DOC SOMA-X data_assets]**; apart from the four finger end markers the parent
  in the 30-joint subset is the parent in the 78-joint rig: Hips→Spine1→Spine2→Chest→Neck1→Neck2→
  Head→{Jaw, LeftEye, RightEye}; Chest→LeftShoulder→LeftArm→LeftForeArm→LeftHand; Hips→LeftLeg→
  LeftShin→LeftFoot→LeftToeBase; mirrored right; Hips is the root. In the 78-joint rig
  `LeftHandThumbEnd`'s parent is `LeftHandThumb3` and `LeftHandMiddleEnd`'s parent is
  `LeftHandMiddle4`; those chains are not part of the 30-joint layout, so in the canonical 30-joint
  tree they collapse onto the hand with the full rest offset (Appendix A) — the consequence is
  quantified in §10.
- **Rest pose [DATA]**: the default is the producer standard T-pose (Kimodo, Apache-2.0): rest
  world orientations `O` from `standard_t_pose_global_offsets_rots.p` and rest positions from
  `somaskel77_standard_tpose.bvh` (both commit `e1c219c`; Appendix A.1). Default T-pose facts:
  Hips at (0, 1.00000, 0) m; LeftArm→LeftHand = (0.55833, 0, 0) m; LeftLeg→LeftFoot =
  (0, −0.85377, −0.04285) m (shin tilted −4.72°, ankle 43.7 mm behind the SOMA-X position);
  LeftFoot→LeftToeBase = (0, −0.05060, +0.13231) m; HeadEnd at y = 1.75894 m. The selectable
  SOMA-X v0.2.0 reference has vertical shins: Hips at (−0.00005, 1.01282, 0) m; LeftLeg→LeftFoot =
  (0, −0.85528, 0) m; LeftFoot→LeftToeBase = (0, −0.05060, +0.13231) m; HeadEnd at y = 1.7717 m;
  SOMA-X neutral mesh height 1.6840 m, min y = 0. Rest orientations: LeftArm = Rx(90°) (local X
  along the arm in +X), LeftLeg = 120° about (−0.577, 0.577, −0.577), Hips = 119.89° about
  (0.577, 0.577, 0.577) (maps local X to +Y and local Y to +Z) for SOMA-X v0.2.0; the producer
  field differs at the shins by 4.722°, thighs 1.065°, hips 0.592° and elsewhere ≤ 1.54° except
  the middle-finger end markers (8.09°). Full tables: Appendix A.1 (producer, default) and A.2
  (SOMA-X v0.2.0).
- **Bone-local axes**: SOMA bones run along **local +X** (BVH offsets Spine1/Spine2/Chest/Neck/
  ForeArm/Leg are (+length, 0, 0) in the parent's frame; the SOMA-X twist channels are local-X
  channels) **[DATA]**; the README's procedural control format maps arm local-X twist to axis X,
  left-leg twist to −Y, right-leg to +Y **[DOC SOMA-X procedural_control_format.md]**. This is why
  the bone-local-delta rotation transfer is not compatible with VRM bone axes (§5.4).
- **Units and space [DOC]**: SOMA-X native assets are centimetres; the motion representation is metres,
  Y up, XZ ground plane. Positions in the model's features are in SOMA model space.
- **Motion tensor layout [DOC soma_model.md + manifest + kernels.py]** (batch `N`):

```
input  global_root_values   [N, 8, 5]   [hips.x, hips.y, hips.z, cos(heading), sin(heading)]
       local_root_values    [N, 8, 4]   [heading_rate rad/s, d(hips.x)/dt m/s, d(hips.z)/dt m/s, hips.y m]
       local_poses          [N, 8, 267] [0:87]   29 joint positions relative to the root's ground position
                                        [87:267] 30 6D rotations (6 each, model order)
       has_global_root_values, has_local_root_values, has_local_poses  [N, 8] INT32 masks
       allowed_pred_num_tokens [N, 11] INT32
output pred_global_motions  [N, 64, 366] [0:5]     root position + heading (x, y, z, cos, sin)
                                        [5:92]    joint positions (87)
                                        [92:272]  6D rotations (180)
                                        [272:362] local joint velocities (90 = 3 per joint)
                                        [362:366] foot contacts (4)
       pred_num_tokens      [N] INT32
```

  - **`local_root_values`**: heading delta is wrapped to (−π, π] and multiplied by the 30 Hz sample
    rate; ground velocity is `(next_hips.xz − hips.xz) × 30`; height is the current hips y; root
    velocities use the next pose and are zero at the last context and last target pose **[DOC
    kernels.py]**. Heading itself is (E3) from the leg-joint positions, not the hips rotation.
  - **`local_poses` positions**: for model joints 1..29, `P_j − g` where `g = (hips.x, 0, hips.z)`
    is the root's ground position (Hips projected to the Y = 0 plane) **[DOC kernels.py]**. The
    offset for joint `j` is `3·(j−1)`. Rotation 6D for joint `j` is at `87 + 6·j`.
  - **6D convention**: the six values are the first two columns of the joint's rotation matrix in
    SOMA model space, `[R₀₀, R₁₀, R₂₀, R₀₁, R₁₁, R₂₁]` (column 0 then column 1) **[DOC soma_model.md;
    NUM checked against kernels.py encode/decode]**. The encoder writes `R·e_x` then `R·e_y`; the
    decoder is (E17) in §8.
  - **Decode**: the engine reconstructs a pose from the root position and the 30 6D rotations only:
    root local transform = (root position, 6D→rotation); for each other joint,
    `A_j = R(parent_global)ᵀ · R(joint_global)` and the local translation is the skeleton's rest
    translation **[DOC kernels.py]**. The 87 predicted positions are features, not inputs to that
    reconstruction (see §9 for the consequences).
  - **Foot contacts**: output columns 0..3 = left heel (`LeftFoot`), left toe (`LeftToeBase`), right
    heel (`RightFoot`), right toe (`RightToeBase`); confidences in [0, 1], clamped by the engine;
    they are learned model outputs, not a geometric threshold **[DOC soma_model.md, runtime_api.md,
    contract.py]**. The geometric contact rule is defined in §11.
  - **Alignment / placement**: the engine removes the last context pose's ground position and
    heading (keeping the root height), turns it to face the configured ground direction (default
    (1, 0) = +X in model space), and restores the placement after inference; the alignment is a
    rotation about +Y by `current_angle − desired_angle`, applied before encoding and undone after
    decoding, both headings in the E3 sense (so the rotation applied to the model is
    `Ry(desired − heading)`; `compute_guide_alignment_kernel` stores the quaternion
    `Ry(current − desired)` and rotates positions and rotations by its inverse) **[DOC kernels.py,
    runtime_api.md]**. `SomaAlignment` implements this step on the encode path (E33): the input to
    `EncodeFrame` must be in the aligned frame — `SomaAlignment.FromPose(lastContextPose)`,
    `SomaAdapter.EncodeFrame(pose, alignment, nextPose)`, `Undo` for the frames the model returns.
    Positions are rotated about the vertical axis through the removed ground position
    (`P' = R (P − g)`), the root height is kept; the local rotations of non-root bones are the
    same in both frames (a common rotation cancels parent-to-child). Encoding in SOMA model space
    without the alignment is only valid when the data is already at the origin facing +X.
  - **Timing**: 30 Hz; 4 poses per token; 4 context poses and up to 4 target poses; 8 slots in one
    request (`N,8,…`); 6–16 predicted tokens; 3 boundary frames removed at each end → 18–58 valid
    frames **[DOC soma_model.md, contract.py]**. Not needed for the retarget core, but needed to
    interpret a `pred_global_motions` buffer.

</br>

### 3.4 SOMA rest reference and rotation convention

The SOMA side of the adapter has two explicit options so that the rest pose and the rotation
convention are never left implicit.

**Rest reference (`SomaRestReference`).**

| Reference | Default | Hips y (m) | Shin tilt | Thigh tilt | HeadEnd y (m) | Source (Apache-2.0) |
| --- | --- | ---: | ---: | ---: | ---: | --- |
| `ProducerTpose` | yes | 1.00000 | −4.72° | −1.065° | 1.75894 | Kimodo standard T-pose: rest offsets `somaskel77_standard_tpose.bvh`, rest world orientations `standard_t_pose_global_offsets_rots.p`, commit `e1c219c` |
| `SomaXv020` | no | 1.01282 | 0.00° | 0.00° | 1.77170 | SOMA-X v0.2.0 `t_pose_world__v0.2.0` + SOMA-X 30-joint offsets |

Tilt is the angle of the segment from the knee to the ankle (or hip to knee) out of the vertical,
negative = the distal joint is behind the knee. The references differ by their rest orientations:
shins 4.722°, thighs 1.065°, hips 0.592°, head 0.573°, spine 1.015–1.538°, arms 0.000°, middle-finger
end markers 8.088°; bone lengths differ by at most 0.0084 mm except the middle-finger end markers
(0.17 mm). Measured shin tilt of the VRM fixtures' own rest poses: −2.615° to −3.943°
(humanis-default −3.096°, VRM1_Constraint_Twist_Sample −3.441°, Seed-san −2.615°,
Sendagaya_Shibu −2.923°, Sakurada_Fumiriya −3.943°, Sendagaya_Shino −3.002°), and `humanis-wick`
0.000°. Effect of the switch: the same absolute SOMA pose decoded with `SomaXv020` lands every VRM
at its own rest tilt (zero bias); with the default `ProducerTpose` the same pose lands +
4.722° on every target — +1.63° (humanis-default), +1.28° (VRM1), +2.11° (Seed-san), +1.80°
(Sendagaya_Shibu), +0.78° (Sakurada_Fumiriya), +1.72° (Sendagaya_Shino), +4.72° (humanis-wick) —
so a vertical-shin SOMA pose sits near the target rest for the six ordinary VRMs (within 2.5°)
and 4.72° away for the already-vertical `humanis-wick`. The default is the producer's own T-pose
because the motions come from Kimodo; SOMA-X v0.2.0 remains selectable and the Appendix A.2 rows
reproduce it exactly.

**Rotation convention (`SomaRotationConvention`).** For a decoded SOMA pose the adapter stores
world rotations `W_m` and world deltas `Δ_m = W_m O_m^T` (§5.1). The two input conventions are:

- `Absolute` (default; SOMA-X / MotionBricks): an encoded rotation is a joint-frame rotation
  `W_m`; the delta is `Δ_m = W_m O_m^T`.
- `TposeRelative` (Kimodo NPZ `global_rot_mats`): an encoded rotation is already the world delta
  `Δ_m`; the world rotation is `W_m = Δ_m O_m`. All-identity input is the rest T-pose `W_m = O_m`
  on the selected reference.

Both conventions are lossless: the same SOMA pose encoded in either convention decodes to the
same world rotations and the same VRM pose, and encoding in `Absolute` then decoding in
`TposeRelative` (or the reverse) changes the pose by the rest orientations (up to 120°). The
convention is the caller's explicit choice; the adapter reports a diagnostic where it can — an
all-identity rotation set under `Absolute` emits a warning (`TPOSE_CONVENTION_SUSPECTED`,
severity warning) because a vertical-shin T-pose cannot be the identity in absolute
joint-frame convention, and non-finite input is an error (`SOMA_NON_FINITE_POSE`) with a fallback
to the rest T-pose. Example: Kimodo frame 0 in §1 decodes under `TposeRelative` + `ProducerTpose`
to its `posed_joints` to 0.5 mm.

</br>

## 4. Canonical humanoid model and mapping (aligned with `docs/DESIGN.md`)

This section quotes the design's canonical model and mapping table unchanged; the additions
(parent table of the 30-joint SOMA canonical tree, the rest-normalized rotation `N`, and the
corrected transfer formula) feed it and are flagged as additions.

### 4.1 Types and conventions (quoted from DESIGN.md §3.1–§3.2)

> The canonical model is the union of the semantics VRM 1.0 and SOMA both use, expressed as data:
> a list of joint definitions (semantic, parent, rest position, rest rotation) plus a pose (local
> rotations, root translation, optional joint positions).
>
> `HumanoidJoint` enum: Hips, Spine, Chest, UpperChest, Neck, Head, Jaw, LeftEye, RightEye,
> LeftShoulder, LeftUpperArm, LeftLowerArm, LeftHand, RightShoulder, RightUpperArm, RightLowerArm,
> RightHand, LeftUpperLeg, LeftLowerLeg, LeftFoot, LeftToes, RightUpperLeg, RightLowerLeg,
> RightFoot, RightToes, the 30 VRM finger bones, and the SOMA-only semantics Neck1, Neck2,
> LeftHandThumbEnd, LeftHandMiddleEnd, RightHandThumbEnd, RightHandMiddleEnd.
>
> `JointDefinition(Semantic, ParentIndex, RestPosition, RestRotation)`: RestPosition is local to the
> parent in metres; RestRotation is local to the parent, unit. `SkeletonDefinition(Name, Joints,
> RootIndex, Height)`; `Pose(LocalRotations, RootTranslation, JointPositions?)` with LocalRotations
> relative to parent, RootTranslation and JointPositions in model space, metres. Invariants:
> `Joints` is ordered parents-before-children; `Joints[RootIndex].Semantic == Hips` with parent −1;
> every other `ParentIndex` is less than the joint's own index; semantics are unique.
>
> Coordinate and unit conventions: glTF/VRM 1.0 right-handed, +Y up, +Z forward, metres; a VRM model
> faces +Z and is in a T-pose at rest. SOMA right-handed, +Y up, +Z forward, metres in the motion
> representation (SOMA-X native cm converts to metres on output). The canonical model uses glTF
> conventions, so SOMA poses need no axis swap — only a unit check and a forward-axis check.
> Handedness and axis are asserted by a determinant test on the rest rotations (all +1) and by a
> forward test (toe joint at greater +Z than the ankle on both rigs); a rig that fails is refused
> with a named diagnostic. Rotations are unit quaternions in `System.Numerics` order (x, y, z, w).
> SOMA 6D rotations are the first two columns of the joint's rotation matrix in SOMA model space
> (row-major, column 0 then column 1); the conversion is Gram–Schmidt orthonormalization followed
> by a matrix-to-quaternion conversion.

**Addition A1 — the 30-joint SOMA canonical tree.** The SOMA `JointDefinition` list has index =
model order in §3.3 (so parents-before-children holds), parents as follows, with `t` and `L` from
Appendix A:

```
idx joint               parent        idx joint                parent
 0  Hips                —             15  LeftHandMiddleEnd    LeftHand (collapsed)
 1  Spine1              Hips          16  RightShoulder        Chest
 2  Spine2              Spine1        17  RightArm             RightShoulder
 3  Chest               Spine2        18  RightForeArm         RightArm
 4  Neck1               Chest         19  RightHand            RightForeArm
 5  Neck2               Neck1         20  RightHandThumbEnd    RightHand (collapsed)
 6  Head                Neck2         21  RightHandMiddleEnd   RightHand (collapsed)
 7  Jaw                 Head          22  LeftLeg              Hips
 8  LeftEye             Head          23  LeftShin             LeftLeg
 9  RightEye            Head          24  LeftFoot             LeftShin
10  LeftShoulder        Chest         25  LeftToeBase          LeftFoot
11  LeftArm             LeftShoulder  26  RightLeg             Hips
12  LeftForeArm         LeftArm       27  RightShin            RightLeg
13  LeftHand            LeftForeArm   28  RightFoot            RightShin
14  LeftHandThumbEnd    LeftHand      29  RightToeBase         RightFoot
                        (collapsed)
```

The collapsed entries use `t = O(hand)ᵀ (P(end) − P(hand))` and `L = O(hand)ᵀ O(end)` from the
SOMA rest reference (Appendix A; producer A.1 default, A.2 SOMA-X v0.2.0); they reproduce the
end-marker rest position but not a curled finger chain (§10).

**Addition A2 — canonical local transform.** For every joint `b` of either rig,
`t(b) = O(p)ᵀ (P(b) − P(p))` and `L(b) = O(p)ᵀ O(b)`, with `O`, `P` the world rest orientation and
position of the T-pose. This equals the node's own TRS only when no non-humanoid node intervenes
(§3.1).

### 4.2 The VRM ↔ SOMA mapping table (quoted from DESIGN.md §3.3)

| # | SOMA joint | VRM 1.0 bone | Note |
| --- | --- | --- | --- |
| 0 | Hips | `hips` | Root on both sides. VRM `hips` is the only bone allowed a translation channel in `.vrma` |
| 1 | Spine1 | `spine` | SOMA's first spine joint maps to VRM `spine` |
| 2 | Spine2 | `chest` | SOMA's second spine joint maps to VRM `chest` |
| 3 | Chest | `upperChest` | SOMA's `Chest` maps to VRM `upperChest`; if the VRM has no `upperChest`, VRM `chest` carries the SOMA `Chest` delta and SOMA `Spine2` is folded into its local rotation |
| 4 | Neck1 | `neck` | SOMA's first neck joint maps to VRM `neck` |
| 5 | Neck2 | (interpolated) | No VRM bone. Half-rotation between `neck` and `head` |
| 6 | Head | `head` | |
| 7 | Jaw | `jaw` | Optional on VRM; absent on many avatars — drop with a diagnostic |
| 8 | LeftEye | `leftEye` | Optional on VRM; eye bones are not animated in `.vrma` (LookAt handles gaze) |
| 9 | RightEye | `rightEye` | As above |
| 10 | LeftShoulder | `leftShoulder` | Optional on VRM |
| 11 | LeftArm | `leftUpperArm` | |
| 12 | LeftForeArm | `leftLowerArm` | |
| 13 | LeftHand | `leftHand` | |
| 14 | LeftHandThumbEnd | `leftThumbDistal` | SOMA end marker ↔ VRM thumb distal bone; if absent, drop |
| 15 | LeftHandMiddleEnd | `leftMiddleDistal` | SOMA end marker ↔ VRM middle distal bone; if absent, drop |
| 16 | RightShoulder | `rightShoulder` | Optional on VRM |
| 17 | RightArm | `rightUpperArm` | |
| 18 | RightForeArm | `rightLowerArm` | |
| 19 | RightHand | `rightHand` | |
| 20 | RightHandThumbEnd | `rightThumbDistal` | As left |
| 21 | RightHandMiddleEnd | `rightMiddleDistal` | As left |
| 22 | LeftLeg | `leftUpperLeg` | |
| 23 | LeftShin | `leftLowerLeg` | |
| 24 | LeftFoot | `leftFoot` | Foot contact joint on SOMA |
| 25 | LeftToeBase | `leftToes` | Toe contact joint on SOMA; optional on VRM |
| 26 | RightLeg | `rightUpperLeg` | |
| 27 | RightShin | `rightLowerLeg` | |
| 28 | RightFoot | `rightFoot` | Foot contact joint on SOMA |
| 29 | RightToeBase | `rightToes` | Toe contact joint on SOMA; optional on VRM |

Missing-joint rules quoted from DESIGN.md §3.3:

> - **Fingers.** SOMA's 30-joint layout has no finger chains: `LeftHandThumbEnd` and
>   `LeftHandMiddleEnd` are end markers, not articulated joints. They map to the VRM distal bones
>   (`leftThumbDistal`, `leftMiddleDistal`) so the hand's overall orientation is carried. The
>   end-marker rotation is the finger's whole curl relative to the hand: on a VRM target the
>   transfer spreads it evenly over the finger chain — the thumb end marker over
>   `thumbMetacarpal`, `thumbProximal` and `thumbDistal`; the middle end marker over the three
>   joints of each of the four chains (index, middle, ring and little), because the 30-joint
>   layout carries one finger curl per hand. The distal bone keeps the end-marker world delta
>   exactly and the proximal and intermediate bones bend by an equal share. A VRM with no finger
>   bones simply drops these two joints per hand.
> - **Spine chain.** SOMA has three torso joints above Hips (`Spine1`, `Spine2`, `Chest`); VRM has
>   `spine`, `chest`, `upperChest` (the last two optional). Mapping is positional: first → first,
>   second → second, third → third. If the VRM has no `upperChest`, its `chest` is the ribcage and
>   carries the SOMA `Chest` rotation (`Δ(chest) = Δ_s(Chest)`); SOMA `Spine2` is then the
>   approximated joint and its rotation is composed into the VRM `chest`'s local rotation
>   (`N_v(chest) = N_s(Spine2) · N_s(Chest)`). If it has no `chest` either, the torso joints above
>   SOMA `Spine1` have no VRM bone and are reported as folded.
> - **Neck chain.** `Neck1` → `neck`, `Head` → `head`. `Neck2` has no VRM bone: converting VRM →
>   SOMA splits the head's local rotation in half, `Neck2 = slerp(I, R_head, 0.5)` and
>   `Head = slerp(I, R_head, 0.5)` (their product is `R_head`); converting SOMA → VRM composes
>   `head = Neck2 · Head` and `neck = Neck1`. If the VRM has no `neck`, the whole neck bend composes
>   into `head` (`head = Neck1 · Neck2 · Head`). This "half-rotation between Neck1 and Head" rule
>   round-trips exactly.
> - **Face / Toes / VRM-only bones**: Jaw, eyes mapped one-to-one and dropped with a diagnostic when
>   the VRM lacks them; `.vrma` writes eye bones at rest; toes optional on VRM; VRM-only bones
>   (the 26 finger bones other than the four mapped distals keep rest rotations with a VRM source
>   and take the curl distributed from the end markers with a SOMA source, §10.3; non-humanoid
>   bones are not touched).

**Clarification C1 (order of the Neck2 split).** "Split the head's local rotation in half" in the
quote above must be read in the **rest-normalized** rotation space `N` of §5, not in raw node-local
rotations. `N_head` is the head's local rotation relative to the neck with each rig's rest
orientation divided out; `slerp(I, N_head, 0.5)` is exact because a single rotation is a one-parameter
subgroup (`R(u, θ/2)² = R(u, θ)`), and `N_vrm(head) = N_soma(Neck2) · N_soma(Head)` is the inverse
on the SOMA → VRM side. Splitting raw `A_head` would leave the rest-orientation mismatch of the two
inserted rotations in the product; §10 gives the exact formulas and the measured error.

**Measured coverage [DATA]**: in `humanis-default`, 28 of the 30 SOMA joints map to a present VRM
bone (`Jaw` is absent; all four end markers map to the distal finger bones); 26 VRM humanoid bones
are VRM-only (the 26 finger bones other than the four mapped distals). In `humanis-wick`, 21 SOMA
joints have a VRM bone: Jaw, LeftEye, RightEye, Neck2 (interpolated), the four finger end markers
and SOMA `Spine2` are not represented directly (the VRM has no `upperChest`; its torso is
spine→chest→neck). SOMA `Chest` is carried on the VRM `chest` delta and SOMA `Spine2` is the folded
joint; §10.2 derives the exact form of the fold.

## 5. Rest-pose normalization and rotation transfer

### 5.1 Definitions and the normalised local rotation

For a rig `X` and joint `b` with parent `p` (model root has `O = I`, `A = W_m`):

```
L_X(b) = O_X(p)⁻¹ · O_X(b)                         (rest local rotation; L = O for the root)
A_X(b) = local (node) rotation of the pose            (A = W_m for the root)
W_m,X(b) = W_m,X(p) · A_X(b)                        (posed world orientation)
Δ_X(b) = W_m,X(b) · O_X(b)⁻¹                        (world-space orientation delta, I at rest)
N_X(b) = O_X(p) · A_X(b) · O_X(b)⁻¹                  (rest-normalised local rotation)   (E6)
```

Three identities follow immediately **[DERIVED]**:

```
N_X(b) = Δ_X(p)⁻¹ · Δ_X(b)        (with Δ_X(p) = I for the root)                 (E7)
A_X(b) = O_X(p)⁻¹ · N_X(b) · O_X(b)                                          (E8)
N_X(b) = W · L⁻¹ · A_X(b) · W⁻¹   with W = O_X(b), L = L_X(b)                 (E9)
```

(E9) is exactly the VRM Animation specification's `NormalizedLocalRotation` (E4) — because
`W L⁻¹ = O_X(p)` and `W⁻¹ = L⁻¹ O_X(p)⁻¹` — and (E8) is the SOMA-X T-pose-relative convention
`R_abs = O_pᵀ R_rel O_j` **[DOC SOMA-X procedural_control_format.md]**. The two formats therefore
describe the same object: `N` is the joint's rotation expressed in the canonical no-rest model,
and `A_X(b) = O_X(p)⁻¹ N_X(b) O_X(b)`. For a rig with all rest rotations identity, `N = A`.
On the SOMA side the adapter takes `A_s = W_m,s` directly (`SomaRotationConvention.Absolute`,
default; the SOMA-X / MotionBricks convention) or takes the world delta `Δ_s` directly
(`SomaRotationConvention.TposeRelative`, Kimodo `global_rot_mats`) and forms `W_m,s = Δ_s O_s`;
both yield the same `Δ_s` and therefore the same VRM pose (§3.4).

### 5.2 The transfer theorem

**Theorem (rotation transfer).** *Let source and target rigs have the same parent structure on the
mapped joints (roots have parent identity) and let `N_t(b) = N_s(b)` at every mapped joint. Then*

```
Δ_t(b) = Δ_s(b)   for every mapped joint b                                      (E10)
W_m,t(b) = Δ_s(b) · O_t(b)                                                      (E11)
A_t(b) = O_t(p)⁻¹ · Δ_s(p)⁻¹ · Δ_s(b) · O_t(b) = O_t(p)⁻¹ · N_s(b) · O_t(b)      (E12)
```

*Proof.* For the root, `N = A O⁻¹ = W_m O⁻¹ = Δ`, so `N_t(root) = N_s(root)` gives `Δ_t(root) =
Δ_s(root)`. If the claim holds for `p`, then `Δ_t(b) = Δ_t(p) N_t(b)` by (E7) `= Δ_s(p) N_s(b) =
Δ_s(b)`. (E11) and (E12) are rearrangements of `Δ = W_m O⁻¹` and (E8). ∎ **[DERIVED]**

The theorem says the two equivalent, implementable statements are:

1. **normalised form** — copy `N` from source to target, then recover the local rotation with (E8);
2. **world-delta form** — copy the world-space orientation delta `Δ = W_m O⁻¹` (equivalently apply
   `W_m,t(b) = Δ_s(b) O_t(b)`), then recover the local rotation with `A_t(b) = O_t(p)⁻¹ W_m,t(b)`.

They give identical results and are the formulas the VRM Animation spec (E4)–(E5) and SOMA-X
require. Note what is *not* preserved: world orientations `W_m` themselves differ between rigs
(rest orientations differ), and joint positions differ with proportions (§7).

### 5.3 The local-frame delta form and when it agrees

DESIGN.md §4.4 states the world-delta transfer of §5.2. The bone-local form — what an earlier
revision of DESIGN.md §4.4 printed — states the transfer in the local frame instead:

```
A_t(b) = L_t(b) · L_s(b)⁻¹ · A_s(b)                                   (E13)
```

This is **not** (E12) in general. Let `δ(b) = L_s(b)⁻¹ A_s(b)` (the joint's rotation delta in its
own rest frame) and `K(b) = O_s(b)⁻¹ O_t(b)` (the rest-orientation difference expressed in the
source rest frame). Substituting `A_s = O_s(p)⁻¹ O_s(b) δ` into (E12) and (E13) gives **[DERIVED]**:

```
A_t^spec(b)  = O_t(p)⁻¹ · O_s(b) · δ(b) · K(b)
A_t^local(b) = O_t(p)⁻¹ · O_s(b) · K(b) · δ(b)
```

so the two forms are equal **if and only if `δ(b) K(b) = K(b) δ(b)`** at every mapped joint. In
particular they agree when `δ = I` (rest pose — both give the rest pose), when `K = I` (identical
rest orientations), or when the rest difference is a rotation about the same axis as the local
delta. A single counterexample **[DERIVED, NUM]**: one root bone, source rest identity, target
rest `Rz(90°)`, source local `A_s = Rx(90°)` (so `δ = Rx(90°)`, `K = Rz(90°)`): (E12) gives
`A_t = Rx(90°)·Rz(90°)` (world delta `Rx(90°)`), (E13) gives `Rz(90°)·Rx(90°)` (a bend about the
target's own local X); the two rotations differ by 90°.

Measured on the fixtures **[NUM]**: with the rest orientations of `humanis-default` and the SOMA
30-joint skeleton (which differ by construction: VRM rests are mostly about X with local Y along
the limb, SOMA's local X is along the limb), (E13) disagrees with (E12) by a median of **81.0°**
over the 28 mapped joints on a random pose (max 150.9° at RightFoot), and on the §12.5 worked
pose by **62.5°** (LeftArm), **161.4°** (LeftForeArm), **11.2°** (LeftHand). On that pose the
unmoved joints (hips, spine, legs) agree at 0° because `δ = I` there. The disagreement is not
rounding; it is the rest-axis convention mismatch.

### 5.4 Which form is correct, and T-pose vs A-pose

- **For VRM ↔ SOMA the correct form is (E10)–(E12).** VRM Animation defines pose-data
  compatibility with (E4)–(E5), which is (E10); SOMA-X converts its `R_rel` to FK-local rotations
  with `R_abs = O_pᵀ R_rel O_j`, which is (E8) with the same `N`. Because both formats define the
  pose relative to each rig's own T-pose rest orientations, transferring `N` (equivalently `Δ`)
  delivers "the same visual orientation relative to rest" — the spec's definition of the same
  posture, allowing the subtle T-pose differences quoted in §3.2. The bone-local formula (E13)
  transfers the bend about the bone's own local axis instead; it is only valid when the two
  rigs' rest frames coincide or commute (`K δ = δ K`), which the fixtures do not satisfy. **The
  implementation must use (E10)–(E12).** An earlier revision of DESIGN.md §4.4 printed (E13) and
  a known-answer test of "a 90° bend about local X on a target whose rest is rotated 90° about Z
  must bend about the target's own local X"; that test encodes the local-axis convention and must
  not be used as the cross-rig transfer. DESIGN §4.4 now states the world-delta form. The
  corrected known-answer test is in §12.5 T5: a source rest-identity joint given world delta
  `Rz(−45°)` produces `W_m,t = Rz(−45°) · O_t` on the target, whatever `O_t` is.
- **When rest orientations differ by more than an axis convention (T-pose vs A-pose).** Formula
  (E10) still maps rest to rest and keeps each bone's world delta relative to its own rest, but it
  no longer corresponds to the same anatomical bend: a 20° arm-lowering delta on a source whose
  rest arm already hangs at 45° below horizontal produces a target arm at 20° below horizontal,
  not 65°. Neither (E12) nor (E13) is a transfer of the same *posture* across a rest-posture
  difference (the two rigs' T-pose axes no longer describe the same anatomical direction). Let
  `d(b) = normalize(P_rest(child) − P_rest(b))` be the world direction of a bone segment and
  `C(b)` the world rotation that takes the **target's** rest bone direction to the **source's**
  rest bone direction, `C(b) d_t(b) = d_s(b)` (shortest arc: axis `d_t × d_s`, angle
  `2 atan2(|d_s − d_t|, |d_s + d_t|)`). It multiplies on the right:

```
Δ_t(b) = Δ_s(b) · C(b)          W_m,t(b) = Δ_s(b) · C(b) · O_t(b)              (E14)
```

  At the source rest (`Δ_s = I`) the target is `W_m,t = C O_t`, whose bone direction is `C d_t =
  d_s`; in a pose the target segment direction is `Δ_s C d_t = Δ_s d_s`, the source's own posed
  direction. **[DERIVED]** The first draft of (E14) instead constrained `U(b) O_s(b) = O_t(b)`
  under the conjugation `Δ_t = U Δ_s U⁻¹`. That constraint forces `U = O_t O_s⁻¹`, so `W_m,t = U
  W_m,s = O_t O_s⁻¹ W_m,s`, which with the parent at rest is the bone-local form (E13) that §5.3
  proves wrong (measured difference 0.0000°), and its `U = I` case is (E10) only when the rest
  orientations already agree. It also misses the example it was written for: an arm 65° below
  horizontal from a source resting 45° down comes out at 20°. Arm-direction error on a T-pose
  target from a source resting 45° down **[DERIVED, NUM]**:

  | Pose | E10 | E14 draft | E14 corrected |
  | --- | ---: | ---: | ---: |
  | 20° down | 45.0° | 45.0° | 0.00° |
  | 60° forward | 45.0° | 35.2° | 0.00° |
  | mixed | 45.0° | 33.2° | 0.00° |

  **Implementation: the adapter re-poses the rest, the core stays on (E10)–(E12).** Rotating the
  target rest by `C` gives `O'_t = C O_t`; transfer (E11) on the re-posed rig is `W_m,t = Δ_s O'_t
  = Δ_s C O_t`, which is (E14). "T-pose" here is the canonical VRM T-pose direction:
  upper arm and forearm horizontal outward (left `+X`, right `−X`), thigh and shin straight down
  (`−Y`). (The SOMA rest reference is a separate, selectable option, §3.4, and does not enter this
  normaliser.) For each side the adapter compares the rest direction of the four **limb
  segments** — upper arm `upperArm → lowerArm`, forearm `lowerArm → hand`, thigh `upperLeg →
  lowerLeg`, shin `lowerLeg → foot` — with those directions; when the angle exceeds **10°** it
  turns that limb joint's rest **local** rotation by the world rotation `C` that takes the
  measured direction onto the canonical one (`O'(b) = C O(b)`, `L'(b) = O(p)ᵀ O'(b)`) and emits a
  warning diagnostic `VRM_REST_POSE_NORMALIZED` naming the joint and the measured angle. The
  offsets `t` are in the parent's rest frame and do not change; the children's rest offsets
  follow the turned parent, and only the rest local rotation `L` changes. The shoulder (18–26°
  from SOMA), spine (up to 15°), neck (8–17°) and foot (1–9°) rest directions differ anatomically
  and are **not** corrected. The local rotations `Transfer` returns are node-local rotations of
  the hierarchy and keep their value on the original file; an exported `.vrma` also satisfies the
  VRM T-pose requirement. In the seven fixtures the largest limb-segment deviation is 4.7°
  (`Sakurada_Fumiriya`, left forearm), so none is re-posed and their numbers are unchanged; the
  synthetic 30° and 45° A-pose rigs are re-posed to the T-pose and reach an arm segment direction
  error of 0.101° against SOMA, the T-pose rig's own value (§12.5 T5(d)). The same normalisation
  was measured on 200 random poses in the review that prompted it: the worst arm-segment error
  against a 45° A-pose rig falls from 45.0° to 0.10°. **[DERIVED, NUM]**
- **Mirror-image rest orientations.** If a rig's rest pose is mirrored (left/right rest frames
  related by `M = diag(−1,1,1)`), `O_right = M O_left M` and the same conjugation applies to `N`;
  no determinant-negative matrix ever enters a rotation. Mirroring does not change (E10)–(E12); it
  just makes the computed `Δ` values related by `M Δ M` for symmetric poses. Also, the handedness
  check on the rest rotations (`det = +1`) rejects any rig with a mirrored local transform.
- **World vs local, in one line**: for every mapped joint, take the source's **world** orientation
  `W_m,s = Δ_s O_s`, multiply by `O_sᵀ O_t` (or equivalently copy `Δ`), and rebuild the target's
  local rotation with `A_t = O_t(p)ᵀ W_m,t`. All positions then come from FK on the target's own
  rest offsets (§9).

</br>

## 6. The transfer algorithm

### 6.1 Skeleton precomputation

For a rig with canonical joints (parents-before-children) and rest local transforms `(t, L)`:

```
O(root) = L(root);            O(b) = O(p(b)) · L(b)
P_rest(root) = t(root);       P_rest(b) = P_rest(p(b)) + O(p(b)) · t(b)      (E15)
```

Model-root parent rest orientation is the identity. `P_rest` for every fixture reproduces the
world rest positions in Appendix B (zero residual in the single-precision check on the public
fixtures, ≤ 5.4e-7 m on humanis-default, 1.2e-16 m on humanis-wick), and Appendix A for SOMA (1.6e-5 m
on the five-decimal A.1 rows, 2.1e-7 m on A.2) **[NUM]**. For a pose given by local rotations `A` and root position `P_root`:

```
W_m(root) = A(root);          W_m(b) = W_m(p(b)) · A(b)                       (E16)
P(root) = P_root;             P(b) = P(p(b)) + W_m(p(b)) · t(b)              (E17)
Δ(b) = W_m(b) · O(b)ᵀ                                                        (E18)
```

Inverse conversion: `A(b) = W_m(p(b))ᵀ W_m(b)` (root: `W_m(root)`), and
`P_root = P(root)`, `t(b)` fixed by the skeleton.

### 6.2 VRM → SOMA

Input: VRM humanoid pose — local rotations `A_v(b)` for the humanoid bones (defaults to rest
`L_v(b)` when a bone is unmapped or has no channel), hips translation if present (default
`P_v,rest(hips)`), world placement of the model if any applied to `P_v(hips)` only (root motion is
carried by `hips`; the glTF scene root should not be moved by a pose). Steps:

1. FK on the VRM canonical skeleton: (E16)–(E18) → `W_m,v(b)`, `P_v(b)`, `Δ_v(b) = W_m,v(b) O_v(b)ᵀ`.
2. For every mapped pair `(b_v, j_s)` in §4.2: `Δ_s(j_s) = Δ_v(b_v)` (rest-normalised copy, E10).
3. Unmapped SOMA joints: set `N_s(j) = I` (so `Δ_s(j) = Δ_s(p(j))`) except the neck split:
   let `h_v = head`, `n_v = its VRM parent` (`neck` if present, otherwise `upperChest`/`chest`);
   `N_head_vrm = Δ_v(n_v)⁻¹ Δ_v(h_v)`; then
   `N_s(Neck2) = slerp(I, N_head_vrm, 0.5)` and `N_s(Head) = slerp(I, N_head_vrm, 0.5)`.
   If the VRM has no neck, `N_s(Neck1) = I` and `Δ_s(Neck1) = Δ_s(Chest)`; the split still makes
   `Δ_s(Head) = Δ_v(head)`. `Jaw` (absent on every fixture) gets `N = I`; `Δ_s(Jaw) = Δ_s(Head)`.
   SOMA `Chest` (unmapped when the VRM lacks `upperChest`) gets `N = I`;
   `Δ_s(Chest) = Δ_s(Spine2) = Δ_v(chest)`.
4. SOMA world orientations: `W_m,s(j) = Δ_s(j) · O_s(j)`, hence 6D `= (W_m,s(j)·e_x, W_m,s(j)·e_y)`
   (§8) and quaternion `q(W_m,s(j))` for the canonical pose.
5. Root translation:

```
σ = h_s,rest(hips) / h_v,rest(hips)                 (hip-height ratio)          (E19)
P_s(hips) = P_s,rest(hips) + σ · (P_v(hips) − P_v,rest(hips))                 (E20)
```

   `P_v(hips)` is the VRM hips world/model position. If the source only has a translation channel
   relative to the model root, `P_v(hips) = P_v,rest(hips) + u_channel`; the formula then reads
   `P_s(hips) = P_s,rest(hips) + σ · u_channel`. (The VRM Animation spec's scaling factor is
   `y_dst / y_src` with T-pose hips heights **[DOC]**, which is (E19); §7 discusses the choice.)
6. SOMA joint positions by FK with the SOMA rest offsets: (E17) using `W_m,s`, `t_s`, root
   `P_s(hips)`. Returns the 29 positions `P_s(j) − g` with `g = (P_s(hips).x, 0, P_s(hips).z)` for the
   tensor, and model-space positions for validation.
7. Encode the feature frame (§9.1) if the SOMA tensor is the output; or emit the canonical `Pose`
   (`LocalRotations A_s(j) = W_m,s(p)ᵀ W_m,s(j)`, `RootTranslation = P_s(hips)`,
   `JointPositions = P_s`).

**Worked numbers** for the pose `N_v(leftUpperArm) = Rz(−45°)`, `N_v(leftLowerArm) = Ry(−90°)`, all
other `N = I` on `humanis-default` (§12.5 T4) are in §12.5 and Appendix C.

### 6.3 SOMA → VRM

Input: SOMA pose — 30 global (model-space) rotations (from 6D, or directly), root hips position,
and optionally the 29 positions. Steps:

1. `Δ_s(j) = W_m,s(j) · O_s(j)ᵀ` for the 30 joints (if only 6D is available, reconstruct
   `W_m,s(j)` with (E24) first; if only local rotations are available, FK first).
2. For every mapped VRM bone `b_v` with SOMA counterpart `j_s`: `Δ_v(b_v) = Δ_s(j_s)`. On a target
   with no `upperChest`, `chest` takes the SOMA `Chest` counterpart and SOMA `Spine2` has no VRM
   bone (the rule below).
3. VRM local rotations of mapped bones, with automatic handling of missing SOMA intermediates:
   `N_v(b_v) = Δ_v(p_v(b_v))⁻¹ · Δ_v(b_v)`, where `Δ_v(p_v)` is the Δ of the VRM parent bone when it
   is mapped, `I` for the root, and the nearest mapped ancestor's Δ if the parent is VRM-only
   (VRM-only finger bones get `N = I` instead, step 4). Then `A_v(b_v) = O_v(p_v)ᵀ N_v(b_v) O_v(b_v)`.
   **Absent `upperChest` rule.** When the target VRM has no `upperChest`, its `chest` is the
   ribcage joint and takes the SOMA `Chest` delta: `Δ_v(chest) = Δ_s(Chest)`. SOMA `Spine2` is
   then the approximated joint: its rotation is absorbed into the VRM `chest`'s local rotation,
   `N_v(chest) = Δ_s(Spine1)⁻¹ Δ_s(Chest) = N_s(Spine2) · N_s(Chest)`. This is what DESIGN §3.3
   originally said; the VRM guidance about applying a missing bone's rotation to descendants is
   about same-named bones across two VRMs and does not settle a cross-format mapping. The rule
   covers:
   - present `upperChest`: `N_v(upperChest) = Δ_s(Spine2)⁻¹ Δ_s(Chest) = N_s(Chest)`;
   - absent `upperChest` (e.g. `humanis-wick`, `Seed-san`; `spine`←SOMA `Spine1`,
     `chest`←SOMA `Chest`, `neck`←SOMA `Neck1`): `Δ_v(chest) = Δ_s(Chest)`,
     `Δ_v(neck) = Δ_s(Neck1)`, `N_v(chest) = N_s(Spine2) · N_s(Chest)`, `N_v(neck) = N_s(Neck1)` —
     the ribcage orientation is exact and the missing SOMA `Spine2` rotation sits in the VRM
     chest's local rotation;
   - absent `neck`: `N_v(head) = Δ_s(counterpart of head's VRM parent)⁻¹ Δ_s(Head)` =
     `N_s(Neck1) N_s(Neck2) N_s(Head)` (or the equivalent shorter product);
   - absent `chest` as well: the torso joints above SOMA `Spine1` have no VRM bone and are
     reported as folded; `spine` carries SOMA `Spine1`. **[DERIVED]**
4. VRM-only bones (non-humanoid): `N_v = I`, `A_v(b) = L_v(b)` (rest local rotation). The VRM
   finger chains (the 26 finger bones other than the four mapped distals) take the SOMA finger
   curl when the source has the end markers: for each chain `C = Δ_s(end) Δ_s(hand)⁻¹` and joint
   `k` of `n` gets `Δ_v(k) = slerp(I, C, k/n) Δ_s(hand)` (E34) — the thumb chain from the thumb
   end marker, the index, middle, ring and little chains from the middle end marker; with a VRM
   source they have no counterpart and keep `N_v = I`. `Jaw` when the VRM lacks it: dropped,
   diagnostic; its rotation is not represented (the rest of the head is unaffected).
5. Root translation (inverse of (E20)):

```
P_v(hips) = P_v,rest(hips) + (1/σ_s→v) · (P_s(hips) − P_s,rest(hips)),  σ_s→v = h_v,rest/h_s,rest   (E21)
```

6. FK on the VRM canonical skeleton → `W_m,v`, `P_v`; emit the canonical pose / VRMA channels
   (local rotations for every humanoid bone; translation channel for `hips` only; eyes at rest
   rotations; no scale).
7. Optionally use the SOMA positions for validation only: the VRM cannot reproduce SOMA joint
   positions (different proportions); compare world deltas and within-rig positions instead (§11).

**Exactness [DERIVED, NUM]**: VRM → SOMA → VRM returns the same world delta and the same local
rotation on every mapped joint (measured max 1.2e-6°, the `acos` precision floor of the angle
metric; positions exact to 2.2e-17 m on the rest pose, the worked pose, a head/torso/leg pose of
`humanis-default`, and two `humanis-wick` poses), and the VRM-only bones are at rest; SOMA → VRM →
SOMA returns the same world delta on every mapped SOMA joint (≤ 2.8e-5° over the four owned clips:
`source-clip-demo.json` 91 frames, `pose_puppet.json` 99, `moving_chair.json` 148, `parkour.json`
144). The losses are SOMA's `Neck2` split (residual ≤ 1.120°, 6.528°, 8.098°, 11.914° on its local
rotation and head position ≤ 1.14 mm, 7.23 mm, 9.08 mm, 13.35 mm on those clips; §10.1), the
dropped SOMA `Jaw` rotation when the VRM has no jaw (≤ 0.00002°, 1.865°, 0.814°, 0.895° on those
clips; §10.4), and the end-marker positions (§10.3). On a target with no `upperChest`, SOMA `Spine2`
is the approximated joint: its round-trip world delta becomes SOMA `Chest`'s, a change of
`angle(N_s(Chest))` (4.00° on the moderate test pose; §10.2).

### 6.4 Degenerate cases

- **slerp split, 180° head rotation**: at exactly π the axis sign is ambiguous (`R(u, π) =
  R(−u, π)`), but both `R(u, π/2)²` and `R(−u, π/2)²` equal `R(u, π)`, so the head still
  round-trips; the sign rule `w ≥ 0` cannot distinguish `q` from `−q` when `w = 0`, so the
  implementation returns the half whose axis has the sign of the incoming quaternion's vector
  part (deterministic for a given input, not canonical over the rotation; §10.1). The
  matrix-log/sqrt form is an alternative.
- **Numerical hygiene**: normalize every quaternion after every composition (error in a rest
  quaternion is amplified by the FK chain); keep `slerp(I, q, 0.5)` in quaternion form, with
  the sign flipped so `q.w ≥ 0` (`q` and `−q` are the same rotation):
  `q_half = slerp_half(q) = normalize(q.x, q.y, q.z, 1 + q.w) = (v, 1 + w) / sqrt(2(1 + w))`
  for unit `q = (v, w)`; here `normalize(...)` covers the whole quaternion (all four components
  of `(v, 1 + w)`), not the vector part alone. The normaliser is `sqrt(2(1 + w))` because
  `|v|² + (1 + w)² = 2(1 + w)`;
  the vector part keeps its magnitude `sin(θ/2)` and must **not** be normalised on its own —
  the wrong form `normalize(v/|v|, 1 + w)` changes the angle: for 90° about Y,
  `q = (0, 0.70711, 0, 0.70711)`, the correct half is `(0, 0.38268, 0, 0.92388)` (45° about Y)
  while the wrong form gives `(0, 0.50545, 0, 0.86286)` (60.72° about Y, whose square is
  121.44°) **[NUM]**. A rotation of exactly 180° gives `q.w = 0` and
  `q_half = (v, 1)/√2` (90° about `v`). Exact and branch-free **[DERIVED, NUM]**.
- **Scale**: VRM forbids zero/negative scale on humanoid bones (scale components must be positive)
  and requires positive uniform scale on the T-pose hierarchy; neither fixture has non-unit scale
  on a humanoid bone. The adapter refuses non-positive or non-uniform humanoid scale with a named
  diagnostic before any math runs; a uniform positive scale is factored out by normalising the
  rotation part of the world matrix.

## 7. Proportion compensation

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

### 7.2 Why a single global scale is wrong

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

1. **Rotations** transfer exactly (§5) and do not use any scale.
2. **Positions** are never transferred directly across rigs. They are either (a) produced by FK on
   the target's own rest offsets (v0.1, and the only exact option for bone length preservation),
   or (b) produced by scaling the source rest offsets per bone for a *synthesised* target skeleton
   / Phase-3 IK (below).

### 7.3 Per-bone scale and local translation scaling

For a mapped bone `b` with rest offset `t_s(b)` in its parent's rest frame, let
`L_s(b) = |t_s(b)|` and `L_t(b) = |t_t(b)|` be the parent→child rest lengths on each rig. The target
rest offset whose rest direction equals the source rest direction (so that the target joint sits
in the scaled direction of the source) is

```
t_t(b) = (L_t(b) / L_s(b)) · O_t(p)⁻¹ · O_s(p) · t_s(b)              (E22)
L_t(b) / L_s(b)  = target parent→child length / source parent→child length
```

**[DERIVED]**: both sides are `|O_t(p) t_t| = L_t` and `O_t(p) t_t` parallel to
`O_s(p) t_s = P_s(b) − P_s(p)`. If the two rests have the same orientation (`O_t(p) = O_s(p)`),
(E22) is the plain `t_t = (L_t/L_s) t_s`. With the rest direction correspondence `C` of §5.4 (target
rest bone direction to source rest bone direction): choose `t_t` so that its world direction equals
the source's, `O_t(p) t_t = (L_t/L_s) · C(b)⁻¹ · O_s(p) t_s`, i.e. `t_t = (L_t/L_s) O_t(p)⁻¹ C(b)⁻¹
O_s(p) t_s`.
The per-bone scale for Phase-3 IK/contact work is `L_t(b)/L_s(b)` for each mapped parent→child
segment; `LimbLengthRatio` in the canonical API returns it. In v0.1 the target skeleton already
has its fixed rest offsets, so (E22) is used only when synthesising proportions; with FK on the
target, bone lengths are constant by construction (validation §11).

### 7.4 Root translation scaling

**Classification: engineering-policy decision.** The VRM Animation specification's guidance for
scaling a hips translation between models of different sizes is `σ = y_dst / y_src`, where `y` is
the T-pose hips height, motivated by "the amount of movement will be proportional to the leg
length; consider the height of the hips as the length of the leg" **[DOC
how_to_transform_human_pose.md]**. We adopt this formula as a simple, documented, rig-independent
policy; it is **not** a universal biomechanically optimal scaling rule — it ignores per-limb
proportions, stride geometry and foot contact, and on the measured rigs the hip-height,
leg-length and body-height ratios differ (§7.1). In our terms (E19)–(E21):

```
σ_{s→t} = h_t,rest(hips) / h_s,rest(hips)
P_t(t) = P_t,rest(hips) + σ_{s→t} · (P_s(t) − P_s,rest(hips))
```

- `humanis-default → SOMA`: σ = 1.00000 / 0.93466 = **1.0699**.
- `humanis-wick → SOMA`: σ = 1.00000 / 0.58 = **1.7241**.
- `humanis-default → humanis-wick`: σ = 0.58 / 0.93466 = **0.6205**.
- On these rigs the alternative scalar ratios differ from the adopted one: default→wick body
  height ratio 0.8336 (34% above 0.6205) and leg-length ratio 0.6641 (7% above). Horizontal
  displacement uses the same σ (uniform scaling of the displacement, not of the rest height):
  a 0.30 m step of a wick-sized character maps to 0.517 m of SOMA root translation under
  σ = 1.7241.
- Vertical: the target's rest hip height replaces the source's; vertical root displacement is
  scaled by the same σ. For ground-planted poses, §11's ground alignment sets the height
  explicitly instead.
- Scaling the displacement by any constant preserves the shape of the root path and scales its
  length and endpoints; it does not preserve contact timing or foot positions — those are the
  job of contact preservation and IK (§11.3, Phase 3).

**Alternative scaling policies (future extensions, not in v0.1).** Each changes only the root
translation policy; rotations and target bone lengths are unaffected (§7.2):

- **Body-height ratio** `σ = h_t / h_s` (mesh height): simplest; wrong when proportions differ
  (leg/height 0.356 on wick, 0.446 on default, 0.483 on SOMA; §7.1).
- **Leg-length ratio** `σ = (thigh + shin)_t / (thigh + shin)_s` (measured 0.6641 default→wick,
  1.6936 wick→SOMA): closer to stride length than hip height for a short-legged rig.
- **Per-limb ratios** (`LimbLengthRatio`, §7.3): scale the root path per limb or per gait phase,
  or drive translations from per-bone ratios in a Phase-3 IK pass.
- **Foot-contact-preserving root motion**: derive the root translation from the planted contact
  joints (a no-slip constraint) instead of scaling a displacement; this is a constraint solve,
  not a scalar policy.
- **IK-based ground snapping**: solve two-bone IK to the contact targets with the root height
  adjusted so the soles meet the ground plane; handles unequal heel/toe gaps that no scalar
  policy can (§11.3).

The rest of this document uses (E19) (hip-height ratio) wherever a scalar `σ` is required.

### 7.5 Position consequences

Even with exact rotations, world joint positions of the two rigs differ because rest offsets and
rest heights differ: at rest, SOMA `LeftHand` is at x = 0.72357 m vs `humanis-default` leftHand
0.55097 m (17.3 cm), SOMA `Head` at y = 1.61126 m vs default 1.43351 m (17.8 cm). Cross-rig
position error is therefore not a valid test; use it within a rig after a round trip, or normalise by
proportions. The design's `≤ 1 cm` joint-position bar is a **within-rig round-trip** bar.

</br>

## 8. SOMA 6D rotation ↔ matrix ↔ quaternion ↔ VRM rotation

### 8.1 Forward and inverse

**Forward (matrix → 6D), SOMA model space [DOC soma_model.md, kernels.py]**:

```
R = joint's rotation matrix in SOMA model space (columns are the joint's local x, y, z axes)
d = (R00, R10, R20,  R01, R11, R21)   = (R·e_x, R·e_y)                    (E23)
```

**Inverse (6D → matrix, the decoder's formula) [DOC kernels.py]**:

```
x_raw = d[0:3]; y_raw = d[3:6]
degenerate = false
if any d[i] is NaN or ±Infinity:  degenerate = true; R = I; stop       // non-finite policy
if |x_raw|^2 is not finite or |x_raw|^2 < 1e-24:
    degenerate = true; x = (1, 0, 0); use_fallback_z = true            // zero-length guard first
else:
    x = x_raw / |x_raw|; use_fallback_z = false
z_cross = cross(x, y_raw);  c = |z_cross|
if c < 1e-8 or c is not finite:  degenerate = true; use_fallback_z = true   // cross-product guard
if use_fallback_z:
    fallback = |x.x| < 0.9 ? (1, 0, 0) : (0, 1, 0)
    z = normalize( cross(x, fallback) )
else:
    z = z_cross / c
y = cross(z, x)
R = [x  y  z]        (columns)                                            (E24)
```

(E24) is Gram–Schmidt on the first two columns **[DERIVED]**: `|x| = 1`, `z ⊥ x`, `y = z × x` is a
unit vector with `y = normalize(y_raw − (y_raw·x)x)`, and `x × y = z`, so `R ∈ SO(3)` with
determinant `+1` (right-handed). The sign convention is the cross product `z = x × y_raw`, not
`y × x`. Degenerate or invalid 6D inputs (e.g. a left-handed or non-orthogonal matrix) are
orthonormalised into a deterministic proper rotation; the procedure does not guarantee the
nearest rotation under a general matrix-distance metric. **[NUM]**: 2000 random rotations,
round-trip max angle error 2.1e-6°; 180° rotations about X, Y, Z and (1,1,1) reconstruct exactly
(0°, det +1); the left-handed matrix `diag(1,1,−1)` reconstructs to `I` (det +1; it is a
reflection, not a rotation); the shear matrix with columns `(1,0,0)`, `(1,1,0)`, `(0,0,1)`
decodes to `I` (`||A − I||_F = 1.000`), while its Frobenius-nearest proper rotation is a
−26.565° rotation about Z at `||A − R||_F = 0.72654` — Gram–Schmidt on the first two columns is
not a Frobenius nearest-rotation projection; feeding 5-decimal-rounded 6D values (max 5e-6 per
component) reconstructs to ≤ 4.9e-4°.

Guards, in the order the implementation applies them (`Rotation6D.ToMatrix`): (1) **non-finite
input** — if any of the six values is NaN or ±Infinity the input is degenerate; the decoder
returns the identity rotation (`R = I`, `degenerate = true`, det +1) and does not throw, so a
malformed tensor never poisons downstream math with NaN. (2) **zero-length first column** —
`|x_raw|² < 1e-24` (equivalently `|x_raw| < 1e-12`; also taken when `|x_raw|²` is not finite) is
checked **before** the normalisation, sets `degenerate = true` and substitutes `x = (1, 0, 0)`,
so a zero vector never divides by zero. (3) **cross-product degeneracy** — if
`|cross(x, y_raw)| < 1e-8` (never valid SO(3) data because col1 ⊥ col0; covers a zero second
column and a cross length that is not finite), pick the deterministic unit vector `z ⊥ x` from
the fallback rule above and continue. The `degenerate` flag is `true` when any guard fired and
`false` on a regular reconstruction; the returned matrix is always a proper rotation
(determinant +1), and the adapters record a diagnostic for a degenerate input (§12.5 T6).
**[NUM]**: a zero first column (`{0,0,0, 0,1,0}`), a zero second column (`{1,0,0, 0,0,0}`), both
columns zero, a NaN component and an infinity component each reconstruct to a finite proper
rotation with `degenerate = true` (the non-finite cases to `I`); the parallel-column case is
unchanged.

### 8.2 Quaternion conversion and packing

- SOMA feature tensors contain **no quaternions**; the 6D is the storage form. SOMA-X's sidecar
  conventions state `quaternion_order: xyzw` for its runtime data and `matrix_layout: row_major`,
  `rotation_matrix_handedness: right_handed`, `up_axis: +Y`, `forward_axis: +Z` **[DOC
  SOMA_procedural_transforms.json]**. The SOMA motion features use 6D only.
- VRM/glTF node and animation rotations are quaternions in the order **(x, y, z, w)** with w the
  scalar **[DOC glTF §5.25.6, §5.7.2]**. `System.Numerics.Quaternion` is `(X, Y, Z, W)`; its
  product `a * b` composes as `R(a) R(b)`.
- Canonical rotation conversion chain:

```
SOMA 6D --(E24)--> R --> q(R) --> canonical Quaternion --R(q)--> R --(E23)--> SOMA 6D
VRM node.rotation / animation rotation channel (x,y,z,w) --> q (already canonical)
```

- `R → q` uses the largest-diagonal branch; the result is normalized; `q` and `−q` are the same
  rotation. Normalize after every multiply. Sign continuity between frames: flip `q` when
  `q_prev · q_curr < 0`. The clip API (`SomaClip` / `TransferClip`) implements this rule per
  joint over the whole clip and keeps the first frame's sign; `VrmaExporter` writes those values
  (§12.6 note 10). Angle metric: `2 acos(min(1, |q₁·q₂|))`.
- The 6D encodes both the limb axis and the twist (unlike a direction-only 3-vector): the first
  column is the joint's x axis, the second its y axis; the third is `x × y`. Two 6D values that
  differ by the sign of the second column represent different rotations (twist by 180°), and the
  reconstruction is continuous across 180° rotations (verified above).

## 9. Joint positions vs rotations; forward kinematics and the SOMA tensor

### 9.1 Forward kinematics and inverse

For a canonical skeleton with rest local translations `t` and rest world orientations `O`, a pose
`(A, P_root)`: (E16)–(E17) in §6.1. Explicitly, in model space:

```
P(b)  = P(p) + W_m(p) · t(b)            (no scale; t(b) = O(p)ᵀ (P_rest(b) − P_rest(p)))
P(root) = P_root
A(b)  = W_m(p)ᵀ · W_m(b)                (root: A(root) = W_m(root))       (E25)
```

Positions are a function of rotations **and** the skeleton's rest offsets; rotations are not a
function of positions. Every joint is a rigid child of its parent's *posed* frame; no translation
is animated except the root (`hips`). The SOMA motion representation follows the same model: the
decoder sets `A_j = W_m(parent)ᵀ W_m(j)` and keeps each joint's rest translation **[DOC kernels.py]**.

### 9.2 SOMA feature frame encode

Given a SOMA pose `(W_m(j), P(Hips), t_s)` in model space (`j = 0..29`, order of §3.3) **[DOC
kernels.py; formulas restated here]**:

```
g = (P(Hips).x, 0, P(Hips).z)                                    (root ground position, E26)
pos[3·(j−1) + 0..2] = P(j) − g            for j = 1..29           (E27)
rot6d[87 + 6·j + 0..5] = (W_m(j)·e_x, W_m(j)·e_y)  for j = 0..29  (E28)
θ = heading from leg positions, (E3), using P(RightLeg), P(LeftLeg)
global_root_values = [P(Hips).x, P(Hips).y, P(Hips).z, cos θ, sin θ]   (E29)
local_root_values  = [wrap(θ_next − θ)·30,
                     (P_next(Hips).x − P(Hips).x)·30,
                     (P_next(Hips).z − P(Hips).z)·30,
                     P(Hips).y]                                   (E30)
wrap(x) = atan2(sin x, cos x) ∈ (−π, π]
```

- `local_poses` length is 87 + 180 = 267. The root's rotation is `rot6d[87..92]`; there is no
  position entry for Hips (its position is the root feature).
- `local_root_values` is the next-frame delta (zero at the last context and last target pose by
  construction **[DOC kernels.py]**); the height feature is the current root height, not a delta.
- The ground position `g` uses the **aligned** frame when alignment is non-identity; with identity
  alignment it is model space as written. The MotionBricks input is encoded in the aligned frame
  of E33: `SomaAdapter.EncodeFrame(pose, alignment, nextPose)` applies
  `SomaAlignment.FromPose(lastContextPose)` to the pose and its successor first, so `g` and the
  heading are measured after the alignment and the root feature of the reference pose is
  `[0, root height, 0, cos θ_desired, sin θ_desired]` with `θ_desired = π/2` (+X).

### 9.3 Decode and reconstruction

MotionBricks decodes a predicted frame with the root position and the 30 6D rotations only:

```
R_0 = 6D→R(rot6d at 87)            (Hips global rotation)
root local transform = (P(Hips), R_0)         in SOMA model space
for j = 1..29:  A_j = R_parent(j)ᵀ · R_j ; local translation = rest t_s(j)
W_m(j) = R_j ; P(j) = FK from root and A_j, t_s
```

**[DOC kernels.py]**; re-encoding the decoded pose reproduces the root features and the 6D
rotations exactly and the FK positions to floating-point precision. For a pose encoded from our
adapter (positions produced by the same FK), decode reproduces all positions at machine precision
**[NUM]**: max position error 0 and max rotation error 0 on the §12.5 worked pose. For a **real
SOMA motion**, the 87 positions include the four finger end markers whose positions come from
finger chains that are not in the 30-joint tree: reconstructing them from the 30-joint tree
(collapsed parent = hand) cannot reproduce a curled finger chain. The four owned clips carry the
30-joint layout only (no intermediate finger chain), so the deviation is not measurable on them
**[NUM]**. This is a property of the 30-joint subset, not an implementation error; §10.3 covers
how to handle it.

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

### 9.5 What positions can and cannot be derived

- For our adapter's VRM → SOMA conversion, all 29 positions come from FK on the 30-joint canonical
  SOMA skeleton (E27). That is self-consistent with the emitted 6D rotations for all joints except
  the four end markers, where the canonical tree assumes the finger chain is straight.
- For SOMA → VRM, SOMA's positions are **not** used to drive the VRM (the VRM has its own bone
  lengths); they can be used to validate rotation-driven FK on the SOMA rig itself, and the four
  end-marker *rotations* carry the finger curl that the intermediate finger bones do not (§10.3):
  the transfer spreads that curl over the VRM finger chains (E34), so the fingertip orientation
  matches and the chain bends. The end-marker *positions* of a 78-joint SOMA source (the curled
  fingertip location) are not represented on the VRM side; v0.1 does not drive the VRM chains
  from them.
- The 90 output velocity features (`pred_global_motions[272..362]`) are per-joint 3-vectors in model
  order; the MotionBricks decoder ignores them. They are not produced by our adapter.

</br>

### 9.6 Motion producers: the `pred_global_motions` decode and the Kimodo NPZ subset

Measured in [`docs/validation/producers.md`](validation/producers.md).

**MotionBricks `pred_global_motions`.** One row of 366 values: root 0..4, 29 positions 5..91, 30
global 6D rotations 92..271, 30 velocities 272..361, four foot-contact confidences 362..365
(§12.2). The model emits `4 × pred_num_tokens` generated rows in a padded 64-row buffer. The
decode follows the engine's decode kernel:

```
raw = 4 * pred_num_tokens            valid = max(0, raw - 2 * 3)        // 3 boundary rows per end
for frame in 0..valid-1:
    row = raw row (3 + frame)
    root = row[0..3];  W_m(j) = Rotation6D(row[92 + 6j .. 92 + 6j + 6])  j = 0..29   // absolute
    P = FK(W_m, rest offsets of the chosen rest reference) rooted at root
    contact(c) = clamp(row[362 + c], 0, 1)      c = 0..3  (LeftFoot, LeftToeBase, RightFoot, RightToeBase)
    planted label c  <=>  contact(c) >= 0.5
```

The 87 positions and the 90 velocities are predicted features the engine ignores; so does the
decoder. Optional endpoint correction (the engine's `apply_endpoint_deltas`): with the last
context pose `s` and the first target pose `e` (aligned model space, absolute rotations), the
first frame moves onto `s` and the last onto `e`; frame `k` of `n` has `end_weight = k/(n-1)`,
`start_weight = 1 - end_weight`, root position `P + ΔP_s·w_s + ΔP_e·w_e` and root rotation
`q · slerp(I, Δq_s, w_s) · slerp(I, Δq_e, w_e)`, and every non-root local rotation `A` becomes
`A · slerp(I, δ_s, w_s) · slerp(I, δ_e, w_e)` with `δ = A_first⁻¹ · A_guide` (resp. `A_last⁻¹
· A_guide`).

**Kimodo NPZ, the `somaskel77` → SOMA-30 subset.** Kimodo's 77-joint export is built from the
30-joint motion by assigning each of the 30 local rotations to the same-named 77-joint slot and
running FK on the 77-joint tree (`output_to_SOMASkeleton77`); the inverse (`from_SOMASkeleton77`)
takes the named joints' **local** rotations and runs FK on the 30-joint tree. The reader does
the same, because the two trees differ: the four hand end markers are children of the hand in
the 30-joint tree and of finger chains (`LeftHandThumb3`, `LeftHandMiddle4`, …) in the 77-joint
tree.

```
local(j) = Δ_77(parent77(src(j)))⁻¹ · Δ_77(src(j))          (root: local = Δ_77(root))
Δ_30(j)  = Δ_30(parent30(j)) · local(j)                    (on the SOMA-30 tree)
```

For the 26 joints whose parent is the same in both trees `Δ_30(j) = Δ_77(src(j))`; the four
end markers get the hand rotation times their 77-joint local rotation (in the measured fixture
the named 77-joint globals differ from this by up to 60.5° — the relaxed finger chain). The
clip uses `TposeRelative` and the producer T-pose rest reference, so all-identity rotations
(`Δ = I`) decode to the rest T-pose (`W_m = O`). Positions are FK of the 30-joint tree from the
root (`posed_joints[t, 0]`, or `root_positions[t]`); the 77-joint `posed_joints` of the end
markers differ by the curled finger chain (§10.3: 3.0–6.0 cm in the fixture). Foot contacts
label the four SOMA contact joints: columns 0..3 of `[T, 4]`, or columns 0, 1, 3, 4 of the 6-column
77-joint export order `[L heel, L toe, L toe end, R heel, R toe, R toe end]`.

## 10. What cannot be exact: mapping consequences

### 10.1 Neck chain and the interpolated `Neck2`

- **Algebra.** VRM has `neck → head`; SOMA has `Neck1 → Neck2 → Head`. In rest-normalised space:
  on VRM → SOMA copy `N_s(Neck1) = N_v(neck)` and split the head's normalised rotation
  `N_h = N_v(head) = Δ_v(neck)⁻¹ Δ_v(head)` as
  `N_s(Neck2) = slerp(I, N_h, ½)`, `N_s(Head) = slerp(I, N_h, ½)`. Because a rotation is a
  one-parameter subgroup, `N_s(Neck2) N_s(Head) = N_h`, so
  `Δ_s(Head) = Δ_s(Neck1) N_h = Δ_v(head)` exactly, and `Δ_s(Neck1) = Δ_v(neck)` exactly. The half
  split is the symmetric equal-angle decomposition along the axis `u` of `N_h`: for
  `N_h = R(u, θ)`, both halves are `R(u, θ/2)`. This is one specific factorization of `N_h`, not
  the only possible one: any `A ∈ SO(3)` with `B = Aᵀ N_h` satisfies `A·B = N_h`, and equal-angle
  factorizations `N_h = R(a, φ)·R(b, φ)` exist for every half-angle `φ ∈ [θ/2, π]` (for
  `φ > θ/2` the axes differ; e.g. `Rz(60°) = R(a, 90°)·R(b, 90°)` with
  `a = (0.96343, 0, 0.26795)`, `b = (−0.83436, 0.48172, 0.26795)` **[NUM]**). The symmetric split
  is, for `0 ≤ θ < π`, the unique factorization in which both factors have angle `θ/2` —
  equivalently the unique minimax factorization, because
  `θ = angle(A·B) ≤ angle(A) + angle(B) ≤ 2·max(angle(A), angle(B))` forces `max ≥ θ/2`, with
  equality only when both angles are `θ/2` and the axes coincide with `u`. At `θ = π` (the cut
  locus of SO(3), where `R(u, π) = R(−u, π)`) there are two minimax decompositions,
  `R(u, π/2)·R(u, π/2)` and `R(−u, π/2)·R(−u, π/2)`, 180° apart as rotations and both equal to
  `N_h`; the sign rule `w ≥ 0` does not distinguish `q` from `−q` when `w = 0`, so the
  implementation returns the half whose axis has the sign of the incoming quaternion's vector
  part (deterministic for a given input, not canonical over the rotation; the product still
  equals `N_h` and the round trip still holds) **[DERIVED, NUM]**. Keeping `w = ½` is an
  interface choice, not forced by the algebra: any
  `N_s(Neck2) = slerp(I, N_h, w)`, `N_s(Head) = slerp(I, N_h, 1−w)` gives the same product `N_h`
  and the same exact round trip for the head. **[DERIVED, NUM]**
  On SOMA → VRM: `N_v(neck) = N_s(Neck1)`, `N_v(head) = N_s(Neck2) N_s(Head)`; if the VRM has no
  `neck`, the product goes onto `head`: `N_v(head) = Δ_v(chest)⁻¹ Δ_v(Head) = N_s(Chest) N_s(Neck1)
  N_s(Neck2) N_s(Head)` (with `N_s(Chest) = I` when the torso is 1:1). **[DERIVED]**, verified as exact
  (`0.000000°`) on the worked pose and all clip frames.
- **Loss on SOMA → VRM → SOMA.** A SOMA pose has a real `Neck2` rotation; the VRM round trip
  re-splits `N_h` equally, changing `Neck2`'s local rotation by
  `α = angle(N_s(Neck2), slerp(I, N_h, ½))` while leaving `Neck1` and `Head` world deltas exact.
  Measured over the four owned clips **[NUM]**: `source-clip-demo.json` (91 frames): `α` up to
  **1.120°**, `Head` position error max **1.137 mm** (mean 1.128 mm); `pose_puppet.json` (99):
  **6.528°** / **7.23 mm** (mean 3.30 mm); `moving_chair.json` (148): **8.098°** / **9.08 mm**
  (mean 5.50 mm); `parkour.json` (144): **11.914°** / **13.35 mm** (mean 9.57 mm); `Head` world
  rotation change **0.000°** (≤ 1.7e-5° over the clips), mapped-joint rotation ≤ 2.8e-5°.
  Theoretical worst case for a pure head rotation of `θ` with `N_s(Neck2) = I`: the `Neck2` world
  orientation differs by `θ/2`, moving the Head joint on a lever `L = 0.06433 m` (Neck2→Head); the
  position error is `2 L sin(θ/4)`: **3.33 cm** at a 60° nod (measured 0.03330 m); for a 60° yaw
  about the neck axis the measured error is 0.98 cm (the offset is partly along the axis). If a
  tighter bar is needed, carry the real `Neck2` rotation through a side channel or keep the SOMA
  solve.
- **No mathematical loss on VRM → SOMA → VRM**: the split is undone by the product, so the VRM
  head/neck rotations return exactly (`0.000000°`).

### 10.2 Spine chain and the missing `upperChest` (e.g. `humanis-wick`, `Seed-san`)

- Present `upperChest` (humanis-default): `Spine1↔spine`, `Spine2↔chest`, `Chest↔upperChest` —
  every mapped world delta is exact; no loss.
- Absent `upperChest` (`humanis-wick`, `Seed-san`): the VRM has only `spine` and `chest` for the
  three SOMA torso joints. Rule (§6.3 step 3): the VRM `chest` is the ribcage joint and takes the
  SOMA `Chest` delta, `Δ_v(chest) = Δ_s(Chest)`, so the neck, head, both shoulders and both arms
  follow the SOMA `Chest` orientation. SOMA `Spine2` is the approximated joint: its rotation is
  absorbed into the VRM `chest`'s local rotation,
  `N_v(chest) = Δ_s(Spine1)⁻¹ Δ_s(Chest) = N_s(Spine2) · N_s(Chest)`; `spine` carries SOMA `Spine1`
  and `neck` carries SOMA `Neck1`. Measured on the three MotionBricks demo clips (`pose_puppet`,
  `moving_chair`, `parkour`; 99 / 148 / 144 frames): the ribcage orientation lag between the
  retargeted `chest` and SOMA `Chest` is **0°** (measured ≤ 1.0e-5° on both `Seed-san` and
  `humanis-wick`). Before this rule it followed SOMA `Spine2` and lagged by up to **18.91° /
  11.11° / 12.88°** on those clips; switching to the new rule moves the Seed-san neck, head and arm
  joints by up to **0.0756 m** (wick 0.0455 m) — the correction the review quoted as 7.6 cm.
  `neck` and `head` world orientations are exact; SOMA `Chest`'s own world orientation now equals
  `chest`'s. The pivot difference: a SOMA `Chest` rotation swings Neck1/Head about the SOMA Chest
  joint, 0.07594 m above Spine2, while the VRM chest pivot is the VRM's own chest joint (Seed-san's
  neck pivot is 0.23259 m above its chest joint; humanis-wick's is 0.140 m). In v0.1 positions are
  target-rig positions anyway; the world orientations of the mapped bones are exact. VRM → SOMA
  for a VRM without `upperChest`: SOMA `Chest` gets `N = I` and
  `Δ_s(Chest) = Δ_s(Spine2) = Δ_v(chest)`; no loss.
- On SOMA → VRM → SOMA the loss is therefore SOMA `Spine2`: its world delta returns as SOMA
  `Chest`'s, an error equal to `angle(N_s(Chest))` (4.00° on the moderate test pose), while SOMA
  `Chest`, `Neck1`, `Head` and every mapped arm rotation return exactly. Measured on the moderate
  SOMA pose: on `Seed-san` the 25 compared rotations are exact (max 2.3e-5°), on `humanis-wick`
  the 21 compared rotations (no fingers) are exact (max 1.5e-5°); the SOMA `Chest` joint shifts by
  **0.005301 m** (predicted `2 L sin(α/2)` with `L = 0.07594 m`, `α = 4.00°`), the Head joint by
  **0.006257 m** (the Spine2 shift plus the `Neck2` split), and every SOMA joint position stays
  inside the 1 cm bar (max 6.26 mm) — no position joint is excluded any more.

### 10.3 Fingers and the four end markers

- SOMA's 30-joint subset has no finger chain. In SOMA-X's 78-joint rig the end markers have 3
  (thumb: Thumb1, Thumb2, Thumb3) and 4 (middle: Middle1…Middle4) parent joints; the 30-joint
  layout keeps only the end marker's global rotation and position. Rest distances **[DATA]**:

```
                 hand → thumb end (m)   hand → middle end (m)
SOMA-X           0.13573                0.19031
humanis-default  0.09072 (leftThumbDistal)   0.12294 (leftMiddleDistal)
```

- **Mapping.** `LeftHandThumbEnd ↔ leftThumbDistal`, `LeftHandMiddleEnd ↔ leftMiddleDistal` (and
  right). The end marker's world delta relative to the hand is the finger's whole curl,
  `C = Δ_s(end) · Δ_s(hand)⁻¹`. On a VRM target the curl is **spread evenly over the finger chain**
  (E34): with `n` joints present in the chain, joint `k` (`k = 1` proximal … `k = n` distal)
  receives `Δ_v(k) = slerp(I, C, k/n) · Δ_s(hand)`. The distal bone keeps the end-marker world
  delta exactly (`k = n`) and each chain joint bends by `angle(C) / n` — a 60° curl bends each of
  the three joints of a chain by 20°. The middle end marker drives **all four finger chains**
  (index, middle, ring, little) — the 30-joint layout carries one curl per hand — and the thumb
  end marker drives the thumb chain (`thumbMetacarpal`, `thumbProximal`, `thumbDistal`). This cannot
  be exact: the 30-joint rotations do not determine a separate curl for each of the four fingers,
  and the two rigs' chain lengths differ (0.1357 m vs 0.0907 m for the thumb); the fingertip
  *position* of a curled 78-joint SOMA source is not represented on the VRM side.
- **Measured [NUM]**: the four owned clips carry the 30-joint layout only (straight finger chain at
  rest, no intermediate finger bones to curl), so the collapsed-tree end-marker deviation cannot be
  measured on them; the loss (a) below still holds for any 78-joint SOMA source whose finger chain
  is curled. Consequences: (a) SOMA → VRM → SOMA cannot reproduce end-marker *positions* if the
  source finger chain is curled (they are recomputed from the collapsed tree if one re-encodes);
  (b) VRM → SOMA writes the collapsed-tree positions, i.e. an uncurled finger chain — consistent
  with the emitted 6D rotations, which put all finger curl in the end marker. If a consumer needs
  the true SOMA end-marker positions, pass them from the SOMA side; the VRM side does not have
  them in v0.1. With the curl distributed (E34), a synthetic 60° middle end-marker rotation bends
  every joint of the index, middle, ring and little chains by 20.00° and a 45° thumb end-marker
  rotation bends every thumb-chain joint by 15.00°, each distal keeping the end-marker world
  delta to 1e-3° (`FingerCurlTests`) **[NUM]**.

### 10.4 Jaw and eyes

- **Jaw**: `Jaw ↔ jaw` when present. Neither fixture has a jaw; on SOMA → VRM the SOMA Jaw rotation
  is dropped with a diagnostic (`N_jaw = I`), and its world orientation changes from the clip
  value to the Head's delta; measured over the four owned clips **[NUM]**: max **1.865°**
  (`pose_puppet.json`), **0.814°** (`moving_chair.json`), **0.895°** (`parkour.json`), 0.000014°
  (`source-clip-demo.json`). The Jaw joint position still follows Head. On VRM → SOMA, SOMA Jaw
  gets `N = I` (rigid with Head).
- **Eyes**: `LeftEye ↔ leftEye`, `RightEye ↔ rightEye` when present. `humanis-default`,
  `VRM1_Constraint_Twist_Sample`, `Sendagaya_Shibu`, `Sakurada_Fumiriya` and `Sendagaya_Shino`
  have both (canonical rest rotation 180° about `(0, 1, 1)/√2`; node-local 158.53° because of the
  eye adjust node on humanis-default); `humanis-wick` and `Seed-san` have neither → dropped with a
  diagnostic. `VRMC_vrm_animation` cannot define
  or animate eye bones (gaze is `lookAt`), so a `.vrma` export writes them at rest; the canonical
  pose keeps the mapped eye rotation. A clip may carry nonzero eye rotations; no error is
  measured for the canonical pose since the mapping is 1:1 wherever the eyes are present, and for
  wick and Seed-san the eyes are absent by design.

### 10.5 Toes and VRM-only bones

- **Toes**: `LeftToeBase ↔ leftToes`, `RightToeBase ↔ rightToes`; present in all seven fixtures (rest
  heights in §11). SOMA foot-contact features use `LeftFoot`, `LeftToeBase`, `RightFoot`,
  `RightToeBase`; a VRM without toes reports the contact joints as absent (none of the fixtures).
- **VRM-only bones**: in `humanis-default`, 26 humanoid finger bones are VRM-only; in
  `humanis-wick` there are none. With a VRM source they keep their rest local rotations; any
  animation on them is lost in VRM → SOMA (and is at rest after a round trip). With a SOMA source
  the 26 VRM-only finger bones (every finger bone except the four mapped distals) take the curl
  distributed from the end markers (E34, §10.3). Non-humanoid nodes (hair, face adjust, scene
  root) are never touched.

### 10.6 Exactness summary

| Quantity | VRM → SOMA | SOMA → VRM | Round trip |
| --- | --- | --- | --- |
| world orientation delta of mapped joints | exact (0°) | exact (0°) | exact (0°) |
| local rotation of mapped joints | — | exact (0°) | VRM exact; SOMA mapped exact except Neck2 |
| world orientation of `Head`, `Neck1`/`neck` | exact | exact | exact |
| SOMA `Neck2` local rotation | set to half split | — | loses real split: ≤ 11.91° on owned clips (1.12° walk clip); head position ≤ 13.35 mm (1.14 mm walk clip); worst case 3.33 cm at 60° nod |
| SOMA `Jaw` rotation | `N=I` | dropped if no VRM jaw | ≤ 1.87° on owned clips (1.865° `pose_puppet.json`; 0.00002° walk clip) |
| SOMA `Spine2` / `Chest` with VRM lacking `upperChest` | `Spine2` = VRM `chest`; `Chest` gets `N=I` (= `Spine2`) | VRM `chest` = SOMA `Chest`; `Spine2` folded into its local rotation | `Chest` exact; `Spine2` returns as `Chest`'s delta (4.00° moderate pose); all joint positions ≤ 6.26 mm |
| finger curl (E34) | end-marker rotation = the whole curl (§10.3) | spread over each VRM finger chain: distal exact, each joint bends `angle(C)/n`; the middle end marker drives index, middle, ring and little | end-marker world deltas exact (distal); VRM-only finger rotations dropped on the way back |
| finger end-marker positions | collapsed-tree (uncurled) | not representable on VRM (fingertip position); the chain bends by the distributed curl | owned clips are 30-joint only (no intermediate finger chain); loss for curled 78-joint sources |
| VRM-only finger rotations | dropped | with a VRM source rest; with a SOMA source the curl distributed from the end markers | intended loss |
| VRM joint positions | — | target-rig FK | exact within the rig |

</br>

## 11. Contact, ground alignment and validation metrics

### 11.0 Validation scope: three levels, kept separate

Every quantitative claim in this document sits on one of three levels. They are not
interchangeable; the first two carry the mathematical evidence of this document, and the third
has one engine measurement recorded below and in
[`docs/validation/unity-visual.md`](validation/unity-visual.md):

1. **Mathematical round-trip correctness.** The transfer operators invert within tolerances on
   the canonical skeletons (E10–E12, E16–E17, E23–E24): §11.5 measures VRM → SOMA → VRM at
   1.2e-6° (the `acos` floor) and ≤ 2.3e-17 m, SOMA → VRM → SOMA mapped-joint rotations at
   ≤ 2.8e-5° over the four owned clips, and the 6D round trip at ≤ 2.1e-6°. This is
   evidence about the formulas and the implementation on the sampled poses and frames; it is
   not a proof for all inputs, and it says nothing about whether a pose is physically plausible
   or looks right. A pose that is uniformly wrong passes — a 45° A-pose retarget passes these
   bars and fails the source-relative metrics of §11.7 — because the bars test invertibility,
   not retarget accuracy. **[DERIVED, NUM]**
2. **Real-skeleton compatibility.** The seven VRM fixtures (`humanis-default.vrm`, `humanis-wick.vrm`
   and the five public files of §1), the SOMA-X v0.2.0 reference, the Kimodo standard T-pose assets
   (with one Kimodo SOMA NPZ frame) and the four owned 30-joint clips were parsed and measured:
   bone counts, rest transforms, T-pose checks, proportions, contact heights and the owned-clip
   gaps/speeds (§1, §3, §7, §11). These measurements support statements about **these files only**;
   no claim is made for other VRM rigs, A-pose rigs, other SOMA reference versions or other clips.
   **[DATA, NUM]**
3. **Perceptual animation quality.** Foot sliding, naturalness, timing, style, transition
   quality and physical plausibility have **not** been measured and no claim is made. A pose that
   passes the bars in §11.4 can still skate or look wrong; a visually plausible clip can exceed
   a bar.

**Engine visual check (first Level 3 measurement, 2026-12-25).**
[`docs/validation/unity-visual.md`](validation/unity-visual.md): one synthetic 2.0 s clip at 30 fps
(rest, left arm raise, head nod, knee lift, three root advances with a downward root dip) authored in
SOMA space, retargeted by this library and applied in Unity 6000.7.0f1 with UniVRM 0.131.4 to three
characters — `Seed-san` (VRM 1.0, 1.580 m), `humanis-default` (VRM 1.0, 1.703 m), `Sakurada_Fumiriya`
(VRM 0.x, 1.921 m). Measured in the engine on every frame: humanoid bone world positions against this
library's forward kinematics (max 4.9e-7 … 2.6e-6 m), the applied pose delta against the exported one
(≤ 1e-4°), the foot contact gap on the frames the clip keeps planted (0.00000 m against each rig's
rest foot height), the lowest skinned-mesh vertex against y = 0 (rest −0.00017 … +0.00015 m; a
−0.0159 … −0.0225 m dip on the 11 root-dip frames) and 15 rendered frames (1280 × 720, 29 281 …
45 456 character pixels each, no missing-material pixels). It shows that the retargeted clip lands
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

### 11.1 Ground plane and contact-joint rest heights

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

### 11.2 Geometric contact rule (for validation) and the model's own contact output

MotionBricks's foot-contact columns are learned confidences in [0, 1] clamped by the engine, with
column order left heel, left toe, right heel, right toe mapped to `LeftFoot`, `LeftToeBase`,
`RightFoot`, `RightToeBase` **[DOC]**. They are not a thresholded function of height/velocity. For
validation we define our own four-state rule **[DERIVED]** with a signed gap
`gap_j(t) = y_j(t) − h_c(j)` (positive = above the reference height, negative = below it):

```
−p_tol ≤ gap_j(t) ≤ h_tol  AND  |P_j(t) − P_j(t−Δt)| / Δt ≤ v_tol   ⇒ PLANTED     (E31a)
gap_j(t) < −p_tol                                                   ⇒ PENETRATED  (E31b)
gap_j(t) >  h_tol                                                   ⇒ ELEVATED    (E31c)
in the band but speed > v_tol                                      ⇒ MOVING      (E31d)
h_tol = 0.02 m, p_tol = 0.03 m, v_tol = 0.15 m/s   (proposed defaults)
```

- **Why a lower bound (classification: mathematical error in the earlier one-sided form).** The
  earlier predicate `gap_j ≤ h_tol` alone has no lower bound and accepts arbitrary penetration: a
  stationary foot at `y = 0.03000 m` with `h_c = 0.06189 m` (`gap = −0.03189 m`, speed 0) was
  classified planted; E31b now returns PENETRATED. The band is bounded on both sides; `p_tol` is
  the compression allowance for a planted foot (the walk clip's stance frames sit both slightly
  below and slightly above the T-pose contact heights), and `gap < −p_tol` is a defect to report,
  not contact.
- **Why separate `h_tol` and `p_tol` (engineering-policy choice).** A symmetric rule
  `|gap| ≤ h_tol` with `h_tol = 0.02` would also reject the old counterexample, but it gives
  compression and lift-off the same allowance and cannot distinguish "below the floor" from
  "above the floor". Separate tolerances keep the penetration diagnostic and let the compression
  allowance match the measured stance; a symmetric rule is the special case `p_tol = h_tol`.
- **Order and edges.** Classification precedence is E31b → E31c → E31d → E31a: penetration wins
  over elevation and motion, elevation over motion, and PLANTED requires both the band and the
  velocity test. Band edges are inclusive (`−p_tol ≤ gap ≤ h_tol`); comparisons use computed
  doubles, so boundary tests use margins of at least 1e-4 m. A joint below `−p_tol` that is moving
  upward out of the floor remains PENETRATED until it leaves the band (report depth and speed
  separately if both matter).

**Evidence from the owned clips (30 Hz) [NUM]:** no owned clip is planted throughout; the ranges
of gap (E31) and speed over the four contact joints, and the PLANTED frame counts per joint
(LeftFoot / LeftToeBase / RightFoot / RightToeBase), are:

```
clip             frames  gap min..max (m)       speed max (m/s)  PLANTED frames (LFoot/LToe/RFoot/RToe)
source-clip-demo     91  −0.00431 .. +0.11664   2.899            17 / 14 / 14 / 12
pose_puppet          99  −0.17914 .. +0.45682   2.716             6 /  6 /  1 /  1
moving_chair        148  −0.05540 .. +0.04953   2.516            90 / 84 / 81 / 77
parkour             144  −0.01617 .. +0.65072   2.914            37 / 34 / 26 / 29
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
to 0.65 m (`parkour`) and have compressed stance frames up to −0.179 m (`pose_puppet`). A clip
with real lift-off separates from these thresholds; a producer that uses different tolerances must
state them. These thresholds are a validation policy proposed here, not a calibrated sole/contact
model; the model's own contact output is the learned confidence described above, and the two must
not be compared as if one predicted the other without calibration.

### 11.3 Ground alignment

Let `C` be the set of contact joints to align: the PLANTED joints from §11.2 (E31a). If `C` is
empty the pose is airborne and no root shift is applied. For `j ∈ C` let
`gap_j = y_j − h_c(j)` (the E31 gap). Every joint is rigidly attached to the root, so a root shift
`Δ` adds `Δ` to every joint's height: `g'_j = gap_j + Δ`. Two facts follow **[DERIVED]**:

1. **The spread is invariant.** `g'_j − g'_k = gap_j − gap_k` for every pair `j, k ∈ C`: a rigid
   root translation cannot make two contact joints with different gaps both touch their reference
   heights. Simultaneous alignment by a root shift is possible only when all gaps in `C` are equal.
2. **The minimum-gap shift.** Adopting

```
Δ_min = − min_{j∈C} gap_j   ;   P(Hips).y ← P(Hips).y + Δ_min      (E32)
```

   gives `g'_j = gap_j − min_k gap_k ≥ 0` for all `j ∈ C`, with `g'_j = 0` exactly for the argmin
   joints. **Guarantee of (E32):** after the shift no joint in `C` is below its reference height,
   at least one joint touches its reference (`min_j g'_j = 0`), and the shift is the
   smallest-magnitude shift that achieves `min_j g'_j = 0`. It does **not** make every joint in
   `C` touch: the residual `g'_j` of the other joints is their gap difference from the lowest one.
   **[NUM]** verified over 1000 random 6-joint gap sets (`min g' = 0`, all `g' ≥ 0`).

**Single-contact vs multiple-contact cases.**

- `|C| = 1`: (E32) aligns the single joint exactly (`g' = 0`); there is nothing else to align.
- `|C| ≥ 2` with unequal gaps: exact simultaneous alignment is impossible by fact 1; the policy
  must choose where the residual goes. The alternative documented here is weighted least squares:

```
Δ_wls = − (Σ_{j∈C} w_j gap_j) / (Σ_{j∈C} w_j),   w_j > 0   (equal weights w_j = 1 by default)   (E32b)
```

  which minimises `Σ w_j (gap_j + Δ)²`; the weighted mean of the shifted gaps is then zero and
  individual residuals may be positive or negative (some contacts below their reference).
  A one-sided variant `min_Δ Σ w_j max(0, −(gap_j + Δ))²` penalises penetration only.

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

**Adopted policy (v0.1 and Phase-3 default): min-gap (E32).** It guarantees no penetration of
`C` (the physically worst failure), needs no weights, coincides with exact alignment for a single
contact or equal gaps, and is the "put the lowest contact joint on the ground" rule. WLS (E32b)
is the Phase-3 alternative when `C` spans a sole (heel + toe) and a mean-contact fit is
preferred; the one-sided variant trades worst penetration against mean gap. None of these
policies changes rotations or bone lengths; each is one root-Y shift. **Classification:** the
(E32) formula was correct, but the earlier wording overstated what it aligns (it suggested every
contact joint is moved to its reference); the choice of min-gap over WLS is an
**engineering-policy decision**.

For SOMA features the shift changes `global_root_values[1]` (and `local_root_values[3]`); it
must be applied before computing the 29 positions if they are relative to the shifted root (the
`g` XZ projection is unaffected). On a pose whose gaps are all zero (e.g. the T-pose)
`Δ_min = 0`. VRM's mesh sole height is not readable from bones alone (the spec says the sole
depends on the mesh appearance; for these fixtures mesh min y is 0 within 0.135 mm **[DATA]**).
**Ground alignment and contact preservation are Phase 3 in DESIGN.md; v0.1 measures contact
preservation but does not enforce it.**

### 11.4 Validation metrics and pass bars (DESIGN.md §4.5)

**What these bars measure.** The first five rows compare a pose with its own round trip or
re-encoding on the same rig. World-delta rotation ≤ 1e-3°, FK consistency ≤ 1e-6 m, bone-length
preservation and round-trip consistency are **invertibility and consistency regression tests**,
not evidence that a retarget is right: a SOMA pose transferred onto a rig whose rest arms hang
45° down is off by 45° in every pose and still passes every one of them with a round-trip error
below 0.00001° (§11.7). Retarget accuracy is measured by the **source-relative metrics** of
§11.7 (segment direction error ≤ 6°, planted-foot height and drift, lowest sole gap,
body-relative hand position), which compare the target pose with the source pose across rigs.

Quoted bars (all metrics computed on the canonical skeleton, reported per joint and as a maximum):

| Metric | Definition | Unit | v0.1 pass bar |
| --- | --- | --- | --- |
| Pose reconstruction error | max angle between the source joint's world rotation and the pose reconstructed after a round trip (VRM → SOMA → VRM), over the mapped joints | degrees | ≤ 1.0° |
| Joint position error | max distance between a joint's source world position and its round-trip position, over the mapped joints | metres | ≤ 0.01 m |
| Bone length preservation | max relative change of any parent→child bone length between rest and posed target | ratio | ≤ 1e-4 |
| Contact preservation | for each SOMA contact joint, the change in height (Y) of the joint between source and target pose when the source marks it in contact | metres | ≤ 0.01 m (v0.1: measured; enforced in Phase 3) |
| Round-trip consistency | the above three metrics computed on the round trip, per joint and as a maximum | degrees / metres | same bars |
| Rest-pose identity | retargeting a rest pose to another rig and back returns the rest pose | degrees | ≤ 1e-3° |

Explicit definitions for implementation **[DERIVED]**:

```
rotation error(b)  = 2·acos( clamp( |q_source(b) · q_roundtrip(b)|, 0, 1 ) )  in degrees
position error(b)  = || P_source(b) − P_roundtrip(b) ||₂   in metres
bone length ratio(b) = ||P(child) − P(parent)|| / L_rest(parent, child)   (must be 1 ± bar)
rest identity       = max_b rotation error(b) for rest → other → rest
```

- Use the **sign-invariant** quaternion metric (or the matrix trace form); never compare quaternion
  components directly without fixing the sign.
- A non-finite metric value (NaN or Infinity from a non-finite pose) is mapped to
  `double.PositiveInfinity`, so it fails every bar instead of being skipped by a comparison.
- Cross-rig position comparison is not a valid test (§7.5): compare positions only within one rig
  (round trip or after re-encoding), or compare scaled positions with a named scale rule.
- Where a tolerance is a test assertion, remember 5-decimal table values reconstruct rotations to
  ≤ 4.9e-4°; choose 1e-3° (or compare at full precision from the fixtures) rather than 1e-6°.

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
| SOMA → VRM → SOMA, owned clips | `source-clip-demo.json` (91 frames), `pose_puppet.json` (99), `moving_chair.json` (148), `parkour.json` (144); default `humanis-default` | 28 mapped joints rotation ≤ 2.8e-5°; `Neck2` local rotation change ≤ 1.120° / 6.528° / 8.098° / 11.914°; `Head` world rotation ≤ 1.7e-5°, `Head` position error ≤ 1.137 / 7.23 / 9.08 / 13.35 mm (mean 1.128 / 3.30 / 5.50 / 9.57 mm); `Jaw` rotation change ≤ 0.00002° / 1.865° / 0.814° / 0.895°; positional bar 1 cm **PASS on the walk clip** (1.14 mm) but exceeded on `parkour` (13.35 mm) and worst-case 3.33 cm at a 60° nod |
| SOMA → VRM → SOMA (public, complete) | VRM1_Constraint_Twist_Sample, moderate SOMA pose | mapped rotation 2.28e-5°; head position error 1.51 mm; contact 0; **PASS** |
| SOMA → VRM → SOMA (public, sparse) | Seed-san, moderate SOMA pose | 25 compared rotations ≤ 2.3e-5° (SOMA `Spine2` is the folded joint and returns as SOMA `Chest`'s delta: 4.00° = `angle(N_s(Chest))`, §10.2); every one of the 30 position joints within 6.26 mm (SOMA `Chest` 0.005301 m, predicted 0.005301 m; Head 0.006257 m); bone length deviation 1.4e-6; contact 0; **PASS** |
| Proportion stress (public) | Seed-san → Sakurada_Fumiriya, 0.30 m root step | root scale 1.44178, scaled root exact to 1e-5 m, bone length deviation 3.0e-6, world deltas ≤ 1e-3°; SOMA → Fumiriya → SOMA 1.86e-5°; **PASS** |
| Bone-length preservation | any mapped target pose | float floor (0 in exact arithmetic — target rest offsets fixed, FK is rigid; ≤ 2.74e-6 measured over the cross-rig matrix, §11.6); **PASS** ≤ 1e-4 |
| Rest FK consistency | Appendix A and B rest tables | max position residual 1.6e-5 m (SOMA producer, five-decimal rows), 2.1e-7 m (SOMA-X v0.2.0), 5.4e-7 m (default), 1.2e-16 m (wick), 0 m (all five public fixtures, single precision); **PASS** |
| 6D round trip | 2000 random rotations | ≤ 2.1e-6°; **PASS** |
| MotionBricks SOMA ONNX inference (`docs/validation/motionbricks.md`) | one request: 4 context + 1 target poses from `humanis-default`, SOMA FP32 ONNX, 56 raw frames | interface, layout, joint order, root/heading, ground offset and 6D conventions match; 6D orthonormal, 0/1680 guard trips; `encode(decode)` vs slice: 6D ≤ 5.36e-7, root xyz 0, heading 4.11°, positions 75.5 mm; FK vs the model's position block mean 11.6 mm, max 79.4 mm; decode→encode→decode 3.59e-7 m / 2.5e-5°; contacts continuous (not binary); raw context/target token error root ≤ 1.13 cm, heading ≤ 4.43°; **PASS** for layout and conventions, position block not rigid **[NUM]** |
| Unity engine visual check (`docs/validation/unity-visual.md`) | one synthetic 2.0 s / 30 fps SOMA clip (rest, arm raise, head nod, knee lift, root advances) on three characters: Seed-san, humanis-default, Sakurada_Fumiriya; Unity 6000.7.0f1 + UniVRM 0.131.4 | humanoid bone world positions vs this library's FK ≤ 2.6e-6 m on every frame; applied vs exported pose delta ≤ 1e-4°; planted-foot gap 0.00000 m; skinned-mesh minimum −0.00017 … +0.00015 m at rest and −0.0159 … −0.0225 m on the 11 root-dip frames; 15 frames rendered, 29 281 … 45 456 character pixels, no missing-material pixels; **PASS** (one clip, one camera: Level 3 otherwise unmeasured) **[NUM]** |
| Cross-rig transfer matrix (§11.6, §12.5 T11) | all 42 ordered pairs of the 7 fixtures + 7 self-pairs, 3 deterministic poses each, VRM → SOMA tensor → VRM | world-delta rotation ≤ 3.64e-5° (humanis-default → humanis-wick, rightHand), FK consistency 0 m, bone-length deviation ≤ 2.74e-6, root displacement error ≤ 5.83e-8 m, root scale 0.50565–1.97767 equal to the hip-height ratio; **PASS** (tables in `docs/validation/cross-rig.md`) |

Note the bar that fails a strict reading for SOMA → VRM → SOMA: a 60° head nod with `N_Neck2 = I`
can move the Head joint 3.33 cm (> 1 cm) because of the interpolated `Neck2` rule. On the owned
walk clip the error is ≤ 1.14 mm, inside the bar (on `parkour` it reaches 13.35 mm; §11.5). A test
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

### 11.7 Source-relative validation metrics [NUM]

`tests/VrmSomaRetarget.Tests/SourceRelativeMetricsTests.cs` measures four metrics that compare
the target pose with the **source** pose across rigs
(`src/VrmSomaRetarget/Validation/SourceRelativeMetrics.cs`). They are scale-free or
rest-normalised, so the seven fixtures' different proportions are comparable. The full 28-row
report (4 clips × 7 fixtures) and the A-pose case are in
[`docs/validation/source-metrics.md`](validation/source-metrics.md) **[NUM]**.

Definitions **[DERIVED]**:

| Metric | Definition | Unit | v0.1 pass bar |
| --- | --- | --- | --- |
| Segment direction error | For each of the eight arm and leg segments (`upperArm -> lowerArm -> hand`, `upperLeg -> lowerLeg -> foot`), the angle between the source and target world directions `normalize(P(child) - P(parent))` from each rig's own forward kinematics; `2 atan2(|s - t|, |s + t|)` for unit directions `s`, `t` | degrees | ≤ 6° on all four clips × seven fixtures |
| Planted-foot height error | At the frames/joints the clip's `phases[].planted` labels mark planted, and elsewhere where the source's E31 classification is PLANTED (gap within the band and speed ≤ 0.15 m/s), `|target gap - source gap|` with `gap = y - rest_y` per rig (same form as contact preservation) | metres | reported (no bar before foot contact) |
| Planted-foot drift | Over each maximal run of consecutive planted frames of one joint, the largest horizontal (XZ) distance of the target joint from its interval's first-frame position; the source drift is reported for comparison | metres | reported |
| Lowest sole gap | Per frame, the minimum over the four contact joints of `y - rest_y` on the target; reported as the minimum (deepest penetration) and maximum (highest the lowest point floats) over the clip | metres | reported |
| Hand position relative to the body | `q(hand) = (P(hand) - P(shoulder)) / L_arm` with `L_arm` the rig's rest shoulder-to-hand distance; error `max_h ||q_source - q_target||` | arm lengths | reported |

The four clips are `tools/visual-clip-generator/source-clip-demo.json` and
`demo-clips/{pose_puppet,moving_chair,parkour}.json`, sampled on the SOMA skeleton and transferred
with `RetargetCore.Transfer` to all seven fixtures. Measured over the 28 rows **[NUM]**:

- segment direction error: 1.281°–4.740° (worst `soma_walk_demo` on `Sakurada_Fumiriya`, left
  forearm), every row inside the 6° bar;
- planted-foot height error: up to 52.99 mm (`parkour` on `humanis-default`);
- planted-foot drift: up to 76.16 mm (`parkour` on `Sakurada_Fumiriya`, source drift 47.16 mm);
- lowest sole gap: from −248.5 mm (`pose_puppet` on `humanis-default`) to +614.9 mm
  (`parkour` on `Sakurada_Fumiriya`);
- hand position relative to the body: up to 0.161 arm lengths (`moving_chair` on
  `Sendagaya_Shino`).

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

### 11.8 Foot contact solve and two-bone leg IK [NUM]

`src/VrmSomaRetarget/Retarget/FootContactSolver.cs` is an opt-in second pass over a transferred
clip: `TransferClip.Transfer(clip, target)` is unchanged, and
`TransferClip.Transfer(clip, target, new ContactIkOptions())` solves the planted legs after the
per-frame transfer and before the sign-continuity pass (`TransferClipResult.ContactIkApplied` is
then true). The measured report (four clips × seven fixtures, IK off as the baseline) is
[`docs/validation/foot-contact.md`](validation/foot-contact.md) **[NUM]**, generated by
`tests/VrmSomaRetarget.Tests/FootContactTests.cs`.

**Scope [SPEC].** The legs only: the two-bone chains `UpperLeg -> LowerLeg -> Foot` on each
side. Arms, spine, neck, head, fingers and the toes' own local rotations keep the transfer's FK
values. The root is translated vertically only. The foot's world orientation is the FK
orientation of the anchor (below), never an independently solved roll.

**Contacts [DERIVED].** For each frame the planted set of the four SOMA contact joints
(`LeftFoot`, `LeftToes`, `RightFoot`, `RightToes`) is the producer's label when the clip carries
one (`SomaClip.ContactLabelsPerFrame`, or the planted set of the covering `SomaClipPhase`), and
the E31 classification of the source pose (§11.2) otherwise. The E31 fallback has hysteresis: a
joint that is already planted stays planted while `gap ∈ [−(p_tol + h_h), h_tol + h_h]` and
`speed ≤ v_tol + v_v` (`ContactIkOptions.HysteresisHeight` default 0.001 m,
`HysteresisVelocity` default 0.005 m/s). Each foot has its own interval list: a maximal run of
frames in which the foot **or its toes** is planted is one foot interval.

**Anchor [SPEC].** For an interval `[s, e]` of one foot:

- the horizontal (XZ) target FK foot position at frame `s` (the planted anchor): the target foot
does not travel horizontally during the interval;
- the mean of the target FK foot world rotations over `s..e` (the unit quaternion average,
sign-aligned to frame `s`): the foot keeps the FK orientation it landed with and does not roll
with the source while it is planted;
- the toe-to-ankle gap offset of that mean orientation,
`natural = (R_mean o_local)_y − o_ref_y`, with `o_local = O(foot)ᵀ (t_toes − t_foot)` in the
foot's rest frame and `o_ref_y = (t_toes − t_foot)_y`.

**Height target [DERIVED].** On a planted frame the target ankle height is the source's ankle
gap `g_ankle` plus a toe offset `δ`:

- foot and toes both planted: `δ = (g_toe − g_ankle − natural) / 2` — the rest-offset
difference is split between the two contact joints;
- toe-only plant: `δ = g_toe − g_ankle − natural` — the toe target is met exactly;
- otherwise `δ ← δ / 2` per frame (ankle-only frames and the swing): the offset decays instead
of dropping when the toe lifts.

On the blend frames around an interval the height target holds the interval's nearest planted
value (the first planted frame before, the last planted frame after) instead of following the
source foot's swing. `g_j = y_j − rest_y_j` is the source joint's contact gap.

**Root height [DERIVED].** E32 (§11.3) applied to the planted contacts' height error:
`raw[f] = −min_{j ∈ C_f} (targetGap_j − sourceGap_j) = Contact.MinGapShift(errors)` (a shift **up**
when the target's planted contacts float above the source's), where `targetGap` is the FK target's
gap before the solve. The correction is a first-order low-pass
`shift[f] = shift[f−1] + α (raw[f] − shift[f−1])` with `α = RootHeightSmoothing` (default 0.6)
run forward over the clip and then backward (`shift[f] += α (shift[f+1] − shift[f])`), which makes
it zero-phase: the correction starts before a contact begins and settles after it ends. The root
translation is `root_y + shift[f]`.

**Two-bone IK [DERIVED].** With the hip `H = P(upperLeg)`, the FK knee `K`, the FK ankle `A`,
rest bone lengths `L1 = |t_lowerLeg − t_upperLeg|`, `L2 = |t_foot − t_lowerLeg|`, the ankle target
`T` (anchor XZ; rest foot height + height target) and `d = |T − H|`:

- `bend = MinKneeBendDegrees` (default 4°); the reach is clamped to
  `d ∈ [|L1 − L2| + 1e-4, √(L1² + L2² + 2 L1 L2 cos bend)]` so the knee keeps an epsilon bend and
  does not pop;
- the knee pole is the perpendicular component of the FK knee from the hip-to-target line,
  `p = normalize((K − H) − ((K − H)·û) û)` with `û = (T − H)/|T − H|`; a straight FK leg falls back
  to the model's forward direction projected off `û`;
- `a = (L1² − L2² + d²) / (2 d)`, `h = √(L1² − a²)`, `K' = H + a û + h p`, `A' = H + d û`;
- the leg rotations are the minimal swings that carry the FK bone directions onto the solved
  ones: `q1 = FromTo(normalize(K − H), normalize(K' − H))`, `q2 = FromTo(normalize(A − K), normalize(A' − K'))`,
  `W_upper = q1 W_upper_fk`, `W_lower = q2 W_lower_fk`; the foot's target world orientation is the
  anchor orientation `R_mean`.

**Blend [SPEC].** Each interval contributes weight 1 on its frames and a linear ramp over
`BlendFrames` (default 5, allowed 3–5) frames before `s` and after `e`. A planted frame uses only
its own interval at weight 1; between plants the ramps are summed and capped at 1 and the anchors
are their ramp-weighted mean (position, orientation, `natural`). With weight `w` (times the
foot's `Weights` entry, default 1; 0 leaves that leg on the FK pose) the upper leg, lower leg and
foot world rotations are slerped from the FK pose to the solved pose and the local rotations follow
the chain: `local_up = conj(W_parent) W_upper`, `local_low = conj(W_upper) W_lower`,
`local_foot = conj(W_lower) W_foot`.

**Measured [NUM]** (defaults: 5 blend frames, 0.6 smoothing, 4° minimum knee bend, 1 mm /
0.005 m/s hysteresis): planted-foot drift 0.00–0.32 mm on all 28 rows (IK off 8.38–76.16 mm),
height error 0.49–4.49 mm (IK off 1.09–52.99 mm), leg segment direction change 1.59–9.00° (bar
10°), and the largest frame-to-frame jump the solve adds 1.53–4.52° (bar 5°; the clips' own jumps
are 8.06–12.91°). The source-relative segment-direction error of §11.7 grows from 1.281–4.740°
(IK off, 28/28 rows inside its 6° bar) to 2.313–9.545° (IK on, 19/28 inside): the solve holds the
target's feet while the source's own planted feet slide (source drift up to 56.26 mm), so that bar
is the IK-off bar.

</br>

## 12. Implementation contract

### 12.1 Canonical types: which space each field is in

| Field / type | Space and units | Notes |
| --- | --- | --- |
| `JointDefinition.RestPosition` (`t`) | parent's **rest local** frame, metres | equals node translation only if no non-humanoid node intervenes |
| `JointDefinition.RestRotation` (`L`) | parent's **rest local** frame, unit quaternion (x,y,z,w) | `L = O(p)ᵀ O(b)`; root `L = O(root)` |
| `SkeletonDefinition.Joints` | ordered parents-before-children; `RootIndex` = Hips index 0 | invariants in DESIGN §3.1 |
| `Pose.LocalRotations[b]` (`A`) | relative to the parent's **posed** frame, unit quaternion | node-local rotation; `A(root) = W_m(root)` |
| `Pose.RootTranslation` | **model** space, metres | `P(hips)`; only translated joint |
| `Pose.JointPositions[b]` | **model** space, metres | optional; from (E17) |
| derived `O[b]`, `W_m[b]` | **model** space rotations | rest and posed world orientations |
| derived `Δ[b] = W_m[b] O[b]ᵀ` | **model** space rotation | world orientation delta; identity at rest |
| derived `N[b] = O(p) A(b) O(b)ᵀ` | rest-normalised local rotation | equals `Δ(p)ᵀ Δ(b)` |
| SOMA 6D (`rot6d[j]`) | SOMA **model** space global rotation | first two columns of `W_m(j)`; with `TposeRelative` input the input 6D are the first two columns of `Δ(j)` |
| SOMA 29 positions | SOMA **model** space, relative to `(Hips.x, 0, Hips.z)` | metres |
| SOMA root features | SOMA **model** space; heading in radians via cos/sin | `[x,y,z,cosθ,sinθ]`, `[θ̇,ẋ,ż,y]` |
| VRM `.vrma` rotation channels | glTF node local rotation `(x,y,z,w)` | relative to parent's posed frame |
| VRM `.vrma` hips translation | glTF node translation, metres | relative to the model root |

### 12.2 Constants

```
SOMA rest references (Appendix A, §3.4):
  ProducerTpose (default): Kimodo standard T-pose, commit e1c219c99b4b94ba48be1fb6a1cbc64ecee4c954, Apache-2.0;
    hips 1.00000 m, shin tilt −4.72°, thigh tilt −1.065°; offsets from somaskel77_standard_tpose.bvh, world orientations from standard_t_pose_global_offsets_rots.p
  SomaXv020 (selectable): SOMA-X v0.2.0 t_pose_world__v0.2.0 + SOMA-X 30-joint offsets; hips 1.01282 m, vertical shins
SOMA rotation conventions: Absolute (default; Δ = W_m Oᵀ) and TposeRelative (Δ supplied directly; W_m = Δ O); identity input under TposeRelative = rest T-pose
SOMA30 (model order, 30):
 0 Hips, 1 Spine1, 2 Spine2, 3 Chest, 4 Neck1, 5 Neck2, 6 Head, 7 Jaw, 8 LeftEye, 9 RightEye,
 10 LeftShoulder, 11 LeftArm, 12 LeftForeArm, 13 LeftHand, 14 LeftHandThumbEnd, 15 LeftHandMiddleEnd,
 16 RightShoulder, 17 RightArm, 18 RightForeArm, 19 RightHand, 20 RightHandThumbEnd, 21 RightHandMiddleEnd,
 22 LeftLeg, 23 LeftShin, 24 LeftFoot, 25 LeftToeBase, 26 RightLeg, 27 RightShin, 28 RightFoot, 29 RightToeBase
SOMA parent indices (30-tree): see Addition A1 in §4.1
SOMA contact joints: LeftFoot, LeftToeBase, RightFoot, RightToeBase  (output columns 0,1,2,3)
SOMA sample rate 30 Hz; poses per token 4; context 4; target capacity 4; tokens 6..16; boundary frames 3
local_poses size 267:  positions 0..86 (joint j=1..29 at 3*(j-1)), rot6d 87..266 (joint j at 87+6*j)
pred_global_motions size 366: root 0..4, positions 5..91, rot6d 92..271, velocities 272..361, contacts 362..365
pred_global_motions decode: valid frames = 4 * pred_num_tokens - 2 * 3 (boundary trim 3 per end, §9.6);
  contacts clamped to [0, 1], label threshold 0.5; root xyz + 30 absolute W_m, positions by FK; endpoint correction optional
Kimodo NPZ subset (§9.6): model joint j taken by name; Delta(j) = Delta(parent30(j)) * (Delta_77(parent77)⁻¹ Delta_77(j)); TposeRelative, producer rest reference, 30 Hz
heading alignment default (1, 0) in (x, z) = +X
alignment (E33, SomaAlignment): reference = last context pose; g = (hips.x, 0, hips.z); angle = desired heading − heading (E3), desired = π/2 (+X);
  aligned W' = Ry(angle) W, P' = Ry(angle) (P − g), root height kept; undo W = Ry(−angle) W', P = Ry(−angle) P' + g
finger curl distribution (E34, SOMA → VRM): C = Δ(end) Δ(hand)⁻¹; chain joint k of n: Δ(k) = slerp(I, C, k/n) Δ(hand);
  thumb chain from the thumb end marker; index, middle, ring and little chains from the middle end marker
contact tolerances (proposed, E31a–d): h_tol = 0.02 m, p_tol = 0.03 m, v_tol = 0.15 m/s
ground alignment policy (default, E32): Δ = −min_{j∈C} gap_j over C = {PLANTED joints}; C empty → no shift
foot-contact solve (opt-in, §11.8): E31 fallback hysteresis 0.001 m / 0.005 m/s; blend 5 frames (3–5);
  root-height low-pass α = 0.6 forward + backward; minimum knee bend 4°; height target toe offset δ = half the
  toe mismatch (full on a toe-only plant, half-life decay otherwise); per-foot intervals = foot ∪ toes planted frames
root scaling policy (E19–E21): hip-height ratio (VRM Animation guidance; alternatives §7.4)
6D orthonormalisation guards, in order: any NaN/±Infinity value → R = I; |x_raw|² < 1e-24 (zero first column) → x = (1,0,0);
  |x × y_raw| < 1e-8 (parallel columns) → deterministic perpendicular; degenerate flag set
rest-pose normalisation (adapter, §5.4): threshold 10° on the four limb segments per side (upper arm, lower arm, upper leg, lower leg);
  each re-posed joint raises the warning VRM_REST_POSE_NORMALIZED with its name and the measured angle
table tolerance: 1e-4 per quaternion / position / 6D component; angle assertions 1e-3°
pass bars: DESIGN §4.5 (quoted in §11.4)
```

### 12.3 Formula sheet (all equations used by the implementation)

| # | Formula | Use |
| --- | --- | --- |
| E1–E3 | `θ = atan2(forward.x, forward.z)`; `forward = up × normalize((RightLeg−LeftLeg)_xz)` | heading |
| E4–E5 | VRM spec `N = W L⁻¹ A W⁻¹`, `B = L W⁻¹ N W` | authoritative pose compatibility |
| E6–E9 | `N = O(p) A O(b)ᵀ = Δ(p)ᵀ Δ(b)`; `A = O(p)ᵀ N O(b)` | normalisation |
| E10–E12 | `Δ_t = Δ_s`; `W_m,t = Δ_s O_t`; `A_t = O_t(p)ᵀ N_s O_t(b)` | transfer |
| E13 | `A_t = L_t L_s⁻¹ A_s` (bone-local form; only when `K δ = δ K`) | **do not use cross-rig** |
| E14 | `Δ_t(b) = Δ_s(b) · C(b)`; `W_m,t(b) = Δ_s(b) · C(b) · O_t(b)`; `C` takes the target's rest bone direction to the source's (`C d_t = d_s`) | rest-pose difference (A-pose); the adapter re-poses the rest with it (§5.4) |
| E15–E18 | rest FK; pose FK; `Δ = W_m Oᵀ` | skeleton/pose |
| E19–E21 | `σ = h_target_hips_rest / h_source_hips_rest` (policy, §7.4); root scaling both ways | root motion |
| E22 | `t_t(b) = (L_t/L_s) O_t(p)ᵀ O_s(p) t_s(b)` | per-bone translation scaling |
| E23–E24 | 6D ↔ rotation matrix | SOMA transfer |
| E25 | `A(b) = W_m(p)ᵀ W_m(b)` | local from world |
| E26–E30 | SOMA ground position, positions, 6D, root features | tensor encode |
| E31a–d | signed-gap contact states: band [−p_tol, h_tol] + speed; penetration < −p_tol; elevation > h_tol; moving | contacts |
| E32, E32b | min-gap ground shift (adopted); weighted least-squares alternative | ground alignment |
| E33 | `α = θ_desired − θ_ref`; `W' = Ry(α) W`, `P' = Ry(α) (P − g_ref)`; undo `W = Ry(−α) W'`, `P = Ry(−α) P' + g_ref` | MotionBricks alignment (`SomaAlignment`) |
| E34 | `C = Δ(end) Δ(hand)⁻¹`; chain joint `k` of `n`: `Δ(k) = slerp(I, C, k/n) Δ(hand)`; thumb chain ← thumb end marker, index/middle/ring/little ← middle end marker | finger curl spread (`RetargetCore`) |
| §8.2 | `q` order `(x,y,z,w)`; sign continuity; angle metric | quaternions |

### 12.4 Pseudo-code for the core

```
// ---- build a canonical skeleton (VRM adapter) ----
for each humanoid bone b in node order with its nearest humanoid ancestor p:
    O[b] = rest world rotation from the node chain;  P[b] = rest world position
    assert det(O[b]) > 1 - 1e-6 and det(O[b]) < 1 + 1e-6
    t[b] = O[p]^T (P[b] - P[p])          // p absent: t[root] = P[root]
    L[b] = O[p]^T O[b]                   // p absent: L[root] = O[root]
assert toe.z > foot.z on both feet (forward test)
build P_rest by FK (E15); check against P to 1e-6 m

// ---- VRM pose -> SOMA pose ----
FK_VRM(A_v, P_v_root): Wm_v, P_v by (E16)-(E17)
for b in VRM: Delta_v[b] = Wm_v[b] * transpose(O_v[b])
for b in VRM (non-root): N_v[b] = transpose(Delta_v[parent(b)]) * Delta_v[b]   // = O_v(p) A_v O_v(b)^T
for mapped (v, s): N_s[s] = N_v[v]
for unmapped s: N_s[s] = I
N_h = N_v[head]
N_s[Neck2] = slerp_half(N_h);  N_s[Head] = slerp_half(N_h)       // both = slerp_half(N_h)
    // normalize(q.x, q.y, q.z, 1 + q.w) normalises the WHOLE quaternion (all four components), not the
    // vector part alone; q is sign-flipped first so that q.w >= 0
Delta_s[j]: by hierarchy Delta_s[root] = N_s[root] (root: N = Delta); Delta_s[j] = Delta_s[parent] * N_s[j]
for j in SOMA30: Wm_s[j] = Delta_s[j] * O_s[j]; rot6d[j] = cols 0,1 of Wm_s[j]
P_s[Hips] = P_s_rest[Hips] + sigma * (P_v[Hips] - P_v_rest[Hips]), sigma = h_s_hips_rest / h_v_hips_rest
P_s[j] = P_s[parent] + Wm_s[parent] * t_s[j]                    // FK on the 30-joint tree
encode frame: g = (P_s[Hips].x, 0, P_s[Hips].z); pos = P_s[j]-g (j=1..29); root features (E29)-(E30)

// ---- SOMA pose -> VRM pose ----
Wm_s[j] = 6D->R(rot6d[j]) or given global rotation     // (E24; guards in §8.1: non-finite -> I, degenerate flag)
Delta_s[j] = Wm_s[j] * transpose(O_s[j])
for mapped (v, s): Delta_v[v] = Delta_s[s]
for topo VRM bones: N_v[b] = (parent mapped ? Delta_v[p] : I or nearest mapped ancestor Delta) ^T * Delta_v[b]
                    // root: N_v[root] = Delta_v[root]; VRM-only finger bones: N_v = I
A_v[b] = O_v(p)^T N_v[b] O_v[b]                                 // root: A_v[root] = Wm_v[root] = Delta_v[root] O_v[root]
P_v[Hips] = P_v_rest[Hips] + (1/sigma_s_v) * (P_s[Hips] - P_s_rest[Hips]), sigma_s_v = h_v_hips_rest / h_s_hips_rest
FK_VRM -> Wm_v, P_v;  export local rotations + hips translation (no scales; eyes at rest in .vrma)
```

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
the owned clips: mapped rotation error ≤ 2.8e-5°; `Neck2` local rotation difference equals
`angle(N_s(Neck2), slerp(I, N_s(Neck2) N_s(Head), ½))` (walk clip frame 0: 1.118°; max 1.120° on
the walk clip and 11.914° over the four owned clips); `Head` world rotation error ≤ 1.7e-5°;
`Head` position error equals the measured `2 L sin(α/2)` (walk clip frame 0: 0.00114 m; max
1.137 mm on the walk clip, 13.35 mm on `parkour`). `Jaw` dropped with diagnostic when the VRM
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
[−0.00431, +0.11664] m and speeds reach 2.8988 m/s; PLANTED frames per joint 17 / 14 / 14 / 12
(LeftFoot / LeftToeBase / RightFoot / RightToeBase); Hips height 0.97430 m at frame 0.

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

### 12.6 Notes for the implementer

1. **Use (E10)–(E12), not the bone-local (E13).** The latter is the same only in the `K δ = δ K`
   cases and is off by tens of degrees between VRM and SOMA (§5.3–§5.4). DESIGN §4.4 states the
   world-delta form and its known-answer test is T5(b); a code comment should cite §5.4.
2. **Compute canonical `t` and `L` from world rest transforms**, never by copying node TRS when
   intermediate nodes exist (§3.1; eyes in default). The same rule governs `.vrma` animation
   channels (§3.2): a channel value is the node-local transform relative to the node's parent in
   the file, which need not be a humanoid bone, so every sample is composed through the full
   node chain to world transforms and converted to the canonical locals `A(b) = W(parent)^T W(b)`
   and the model-space hips translation (taken directly when the node sits directly under its
   humanoid parent). All channels are sampled on the common time base, the sorted union of their
   key times; `LINEAR`, `STEP` and `CUBICSPLINE` are supported and any other interpolation is an
   error diagnostic `VRMA_UNSUPPORTED_INTERPOLATION`.
3. **Do the Neck2 split in `N` space** (§6.2 step 3, §10.1), with
   `slerp_half(q) = normalize(q.x, q.y, q.z, 1 + q.w) = (v, 1 + w) / sqrt(2(1 + w))` after
   flipping the sign so `q.w ≥ 0`; `normalize(...)` covers the whole quaternion (all four
   components `q.x, q.y, q.z, 1 + q.w`), never the vector part `v` alone (§6.4).
4. **Never scale bone lengths with a single height ratio** (§7.2). Rotations transfer without
   scale; positions come from target FK; root motion uses `σ = hip-height ratio` (E19–E21), a
   policy choice from the VRM Animation guidance, with alternatives listed in §7.4.
5. **Handle the torso fold as §6.3 step 3 states**: a target with no `upperChest` carries the SOMA
   `Chest` delta on `chest` and folds SOMA `Spine2` into the `chest` local rotation; every other
   optional-bone rule stays automatic.
6. **Keep the SOMA rest constants (Appendix A) as data** in the SomaAdapter: the default
   `ProducerTpose` (Kimodo `somaskel77_standard_tpose.bvh` rest offsets and
   `standard_t_pose_global_offsets_rots.p` rest world orientations, commit `e1c219c`,
   Apache-2.0) and the selectable `SomaXv020` (SOMA-X v0.2.0 `t_pose_world__v0.2.0` + 30-joint
   offsets); they are not derivable from the 30-joint model file. Document the reference in the
   code, expose the rest reference and the rotation convention as options (§3.4).
7. **Report diagnostics, not exceptions**, for missing optional bones (chest, upperChest, neck,
   jaw, eyes, shoulders, toes, fingers) and for dropped or absorbed rotations; the validation
   report records which joints were dropped/interpolated/folded. The same rule covers malformed
   glTF input: wrong JSON types, a non-object root, malformed accessors or animation channels
   produce named error diagnostics, and cycles or multiple parents in `nodes[].children` are
   rejected before world transforms.
8. **Use the four-state contact rule (E31a–d) and min-gap alignment (E32).** Report PENETRATED /
   ELEVATED / MOVING rather than only a boolean; restrict `C` to PLANTED joints (empty → no
   shift) and state the policy if WLS (E32b) is ever substituted.
9. **Do not claim level-3 (perceptual) or model-inference validation.** The evidence in this
   document is level 1 (round-trip mathematics) and level 2 (the seven fixtures, the SOMA
   references, the Kimodo standard T-pose assets and the four owned clips); see §11.0 and §13
   item 3 for the explicit limits.
10. **Clip API sign continuity and per-clip diagnostics.** `SomaClip` carries the ordered SOMA
    poses, frame rate, contact labels, phases and captures; `TransferClip` decodes every frame
    with the clip's rotation convention and rest reference, calls the unchanged single-pose
    `RetargetCore.Transfer`, and then applies the §8.2 rule (`q → −q` when
    `dot(q_t, q_{t−1}) < 0`, first frame's sign kept) to every joint of the clip result. The
    decoder and core diagnostics are aggregated once per clip by `(code, joint)` with the first
    frame and occurrence count. `VrmaExporter` writes the same sign-continuous values.
11. **Spread the finger curl over the chain, never onto the distal alone.** The SOMA end-marker
    rotation is the finger's whole curl relative to the hand. On a VRM target split it evenly over
    the chain joints (E34: the distal keeps the end-marker world delta exactly) and drive index,
    middle, ring and little from the middle end marker (§10.3). Copying the end-marker delta to
    the distal bone alone leaves the four chains straight and bends one fingertip joint by the
    whole curl.
12. **Align the sequence before encoding for MotionBricks.** `EncodeFrame(pose, nextPose)` writes
    the SOMA model-space frame. The model expects the last context pose at the origin, facing
    +X: build `SomaAlignment.FromPose(lastContextPose)` and encode with
    `EncodeFrame(pose, alignment, nextPose)` (E33, §9.2); undo the alignment on the predicted
    frames. Without that step the encoded frames cannot be fed to the model.

</br>

## 13. Open assumptions and things to check

1. **SOMA rest reference and rotation convention are selectable options** (§3.4). Default:
   `SomaRestReference.ProducerTpose` — Kimodo's standard T-pose (Apache-2.0, commit `e1c219c`),
   hips 1.00000 m, shin tilt −4.72°, thigh −1.065°; selectable `SomaRestReference.SomaXv020` —
   SOMA-X v0.2.0 `t_pose_world__v0.2.0`, vertical shins, hips 1.01282 m. The references' bone
   lengths agree to 0.0084 mm except the two middle-finger end markers (0.17 mm); their rest
   orientations differ at the shins by 4.722° and the thighs by 1.065° (elsewhere ≤ 1.54° except
   the middle-finger end markers, 8.088°). Rotation convention: `SomaRotationConvention.Absolute`
   (default; SOMA-X / MotionBricks joint-frame rotations) or `.TposeRelative` (Kimodo NPZ
   `global_rot_mats` world deltas; rest = identity; confirmed on one real Kimodo NPZ, §1). If a
   producer uses another rest reference, recompute `O_s` from it (SOMA-X `get_reference_pose()`
   returns `t_pose_world` for 78 joints; Kimodo's `to_standard_tpose` is the standard T-pose).
   **[DOC, DATA]**
2. **SOMA 6D are absolute model-space joint rotations** in the `Absolute` convention (the same
   frame as the T-pose orientations). Verified from the MotionBricks encoder/decoder (it writes
   `R·e_x, R·e_y` of the aligned global rotation and decodes them directly as global rotations)
   and the model card. Kimodo NPZ `global_rot_mats` are T-pose-relative world deltas, not
   absolute rotations; feed them with `SomaRotationConvention.TposeRelative`. A producer that
   emits rotations in a different placement must first apply the MotionBricks alignment
   (`quat_inverse(alignment.q)` on the rotation, positions relative to the aligned root ground).
   **[DOC + ASSUMPTION for other producers]**
3. **MotionBricks inference was checked with one real request** (2026-12-25): the 366-feature
   layout, the joint order, the root/heading/6D conventions and the contact columns agree with
   this document; the 29-position block is a predicted feature, not rigid FK (bone lengths vary;
   §11.0 and [`docs/validation/motionbricks.md`](validation/motionbricks.md)). The 90 velocities
   are not produced by our adapter. Motion quality, other inputs and the mixed FP16 model remain
   unverified; the model's bundled rest skeleton differs from the SOMA-X v0.2.0 rest offsets at
   the ankles (4.72° rest-offset rotation, 43.7 mm; bone lengths equal within 0.17 mm) and matches
   the default `ProducerTpose` reference (§3.4); this inference check used the selectable
   `SomaXv020` reference and was rerun only at that setting. **[NUM]**
4. **Foot-contact tolerances** (`h_tol = 0.02 m`, `p_tol = 0.03 m`, `v_tol = 0.15 m/s`, E31a–d)
   and the min-gap ground-alignment policy (E32) are proposed by us; the model emits learned
   confidences in [0, 1] that are not calibrated against a geometric rule. The four owned clips
   are not planted throughout (gaps from −0.179 m to +0.651 m; §11.2): the stance frames sit
   slightly below and above the T-pose contact heights, and the lifted frames separate the
   states; a clip with real lift-off would calibrate different tolerances. **[ASSUMPTION]**
5. **Root channels in clips.** MotionBricks BVHs have a static `Root` node and animated `Hips`
   translation channels; a general clip may animate `Root` too. In the 30-joint model the root is
   `Hips` at index 0; when reading a BVH with a `Root` node, compose `Root` × `Hips` into the Hips
   model-space position (and note the BVH loader replaces a joint's offset with its position
   channels rather than adding them). **[DOC kernels.py, bvh.py; DATA]**
6. **Fixture identity.** The tables are for `humanis-default.vrm` SHA-256 `b02cbfbf…` (54 bones,
   1.70343 m) and `humanis-wick.vrm` SHA-256 `186296d3…` (21 bones, 1.42 m), and for the five
   public fixtures of §1 (VRM1_Constraint_Twist_Sample, Seed-san, Sendagaya_Shibu,
   Sakurada_Fumiriya, Sendagaya_Shino; hashes in §1). A different export changes the numbers;
   regenerate the tables and `fixtures/<name>/<name>.profile.json` if a fixture changes. **[DATA]**
7. **Neck2 split weight.** The design uses the symmetric split `w = 0.5` in `N` space (§10.1); it
   is one factorization of `N_h` among many. Any `w` works (the product is always `N_h`); a
   rest-position-weighted split would be
   `w = 0.08046 / (0.08046 + 0.06433) = 0.5557` (Neck1→Neck2 vs Neck2→Head rest lengths), which
   places the interpolated joint's share proportionally to the segment lengths. There is no data
   preferring one; the equal split is the design's rule and round-trips exactly either way.
   **[DERIVED]**
8. **VRM T-pose subtle differences and A-pose rigs.** The transfer uses the measured rest
   orientations, so the default fixture's 2.67° arm droop is absorbed as its rest posture
   (allowed by the spec's "same posture" definition). A limb segment that rests more than 10°
   away from the canonical T-pose direction is re-posed by the adapter (rest local rotation only,
   with a `VRM_REST_POSE_NORMALIZED` warning, §5.4); the shoulder, spine, neck and foot rest
   directions are not corrected. Smaller differences stay as rest posture. **[DERIVED]**
9. **Eye bones in `.vrma`.** The VRMA spec forbids `leftEye`/`rightEye` in `humanBones` and animating
   them; the canonical mapping still carries them when a VRM has them. **[DOC]**
10. **Centre-of-mass / mesh height.** Height ratios used in this document are defined on joint
    heights (hips, HeadEnd); the meshes differ (SOMA mesh 1.684 m vs HeadEnd 1.75894 m in the
    producer T-pose, 1.7717 m in SOMA-X v0.2.0). Use the named measure, not an unspecified
    "height". **[DATA]**
11. **Root translation scaling is a policy.** `σ = h_t,rest(hips) / h_s,rest(hips)` (E19–E21)
    follows the VRM Animation guidance **[DOC]**; it is not a biomechanically optimal rule, and the
    alternatives (body-height ratio, leg-length ratio, per-limb ratios, contact-preserving root
    motion, IK ground snapping) are listed in §7.4 as future extensions. **[ASSUMPTION]**
12. **Validation scope.** Round-trip mathematics, real-skeleton compatibility and one MotionBricks
    inference request (§11.0, `docs/validation/motionbricks.md`) are the levels with evidence;
    perceptual quality is not measured and no claim is made. **[ASSUMPTION]**

</br>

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

## References

Accessed 2026-12-24.

1. Khronos Group, *glTF 2.0 Specification*: https://registry.khronos.org/glTF/specs/2.0/glTF-2.0.html — §3.4 Coordinate System and Units; §3.5.3 Transformations; §5.7 Animation Channel Target; §5.25 Node.
2. VRM Consortium, *VRMC_vrm 1.0*: https://github.com/vrm-c/vrm-specification/blob/master/specification/VRMC_vrm-1.0/README.md; `humanoid.md`; `tpose.md`.
3. VRM Consortium, *VRMC_vrm_animation 1.0*: https://github.com/vrm-c/vrm-specification/blob/master/specification/VRMC_vrm_animation-1.0/README.md; `how_to_transform_human_pose.md`; `schema/VRMC_vrm_animation.schema.json`.
4. NVIDIA, *SOMA-X*: https://github.com/NVlabs/SOMA-X — `README.md`, `docs/data_assets.md`, `docs/procedural_control_format.md`, `assets/SOMA_procedural_transforms.json`, `assets/SOMA_neutral.npz` (default reference `t_pose_world__v0.2.0`).
5. NVIDIA, *MotionBricks*: https://github.com/NVlabs/motionbricks — `docs/soma_model.md`, `docs/runtime_api.md`, `assets/onnx/soma/soma_n1.json`, `motionbricks/model/soma/kernels.py`, `motionbricks/model/soma/contract.py`, `motionbricks/io/bvh.py`, `motionbricks/animation/foot_contacts.py`.
6. NVIDIA, *Kimodo*: https://github.com/nv-tlabs/kimodo — Apache-2.0; commit `e1c219c99b4b94ba48be1fb6a1cbc64ecee4c954`; `kimodo/assets/skeletons/somaskel77/somaskel77_standard_tpose.bvh`, `kimodo/assets/skeletons/somaskel77/standard_t_pose_global_offsets_rots.p`, `kimodo/assets/demo/examples/kimodo-soma-rp/01_single_text_prompt/motion.npz`, `kimodo/skeleton/transforms.py`, `kimodo/skeleton/base.py`, `docs/source/user_guide/output_formats.md`.
6. Fixtures — home-made (CC0 1.0): `humanis-default.vrm` SHA-256 `b02cbfbff2b77f06817aa37a7ce30bdf0eb6750122fec0899fd5162d4d73ba42`, `humanis-wick.vrm` SHA-256 `186296d3bdcfbdf1a0aea374ab5b90d9e0a16fdff9e389719dc03bfc5ef56be0`. Public VRM 1.0 (VRM Public License 1.0, vrm-c/vrm-specification commit `94e82dd346fa6cf0337c4421728640e5252dd38e`): `VRM1_Constraint_Twist_Sample.vrm` SHA-256 `12c2b97e95e700783a6a550dc0eee2d7880aeedccef9ae67bc4c5a2f0f2631a2` (c) 2022 pixiv Inc., `Seed-san.vrm` SHA-256 `624d0d554bc205bbdc33e22a68a2c3c20edebb3e573011ead8878a65e5329b23` credit VirtualCast, Inc. Public VRM 0.x (CC0 1.0, VRoid Studio beta samples, madjin/vrm-samples commit `e16eb187100149a315ad92c3c9968f1d5baa6c7d`): `Sendagaya_Shibu.vrm` SHA-256 `b7bcad5e5890abc4d7c65f9afc31da2445db03197d44f1ec10447f9db5abeaff`, `Sakurada_Fumiriya.vrm` SHA-256 `d8fb05f33e377df028cb6b9d58c441ce68326c41fa23f6c735d40c65ae3dc710`, `Sendagaya_Shino.vrm` SHA-256 `1e177c1a7b14f783a9c48395831db8616260d3bddd4154cb2784b779adca49b5`.
