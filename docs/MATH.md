# Mathematics of the VRM humanoid (0.x / 1.0) ↔ NVIDIA SOMA 30-joint conversion

> Companion to `docs/DESIGN.md`. This file is the normative specification: definitions, equations
> (E1–E34), rules and acceptance bars. The design's canonical model and mapping table are quoted
> in §4 and are not redesigned here; where the two documents disagree, §5.4 says so explicitly and
> proves which convention the formats require. Measurements, provenance tables, worked numbers and
> rest-pose tables are generated evidence in [`docs/MATH-EVIDENCE.md`](MATH-EVIDENCE.md), which
> keeps this file's section numbers.
>
> Implementation status: the formula sheet of §12.3, the constants of §12.2 and the worked numbers
> of §12.5 (T1–T11) are implemented in `src/VrmSomaRetarget` and asserted by
> `tests/VrmSomaRetarget.Tests`; the measured results are the level-1 and level-2 evidence of §11.5
> (evidence document).

## 0. How to read this document

A moved section keeps its heading and number here as a stub that names the evidence section;
[`docs/MATH-EVIDENCE.md`](MATH-EVIDENCE.md) carries the measurement tables, provenance tables,
worked numbers, acceptance-test numbers and rest-pose tables under the same section numbers
(§1, §3.1, §7.1–§7.2, §9.4, §11.0–§11.3, §11.5–§11.8, §12.5, Appendices A–C). Section numbers
are stable in both documents.

**Evidence labels** (one per claim, used consistently in both documents):

- **[DOC]** — quoted or restated from an official specification or vendor documentation; link given.
- **[DATA]** — measured from a real file: the seven VRM fixtures, the SOMA-X asset
  `SOMA_neutral.npz`, the Kimodo standard T-pose assets and the Kimodo SOMA NPZ sample named in
  evidence §1. Numbers were computed with a small NumPy GLB/BVH/NPZ reader and forward kinematics;
  they are reproducible from the files and hashes listed in evidence §1.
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

The official documentation table, the real-samples provenance table (files, properties
measured, SHA-256) and the notes on what is definition and what is missing are in
[`docs/MATH-EVIDENCE.md` §1](MATH-EVIDENCE.md).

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

The measured fixture tables — the skeleton summary, mesh bounds, T-pose checks, parent
rules, rest rotations and the canonical transform checks for the seven `.vrm` files — are
in [`docs/MATH-EVIDENCE.md` §3.1](MATH-EVIDENCE.md).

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
  and requires positive uniform scale on the T-pose hierarchy; none of the seven fixtures has
  non-unit scale on a humanoid bone. The adapter refuses non-positive or non-uniform humanoid scale with a named
  diagnostic before any math runs; a uniform positive scale is factored out by normalising the
  rotation part of the world matrix.

## 7. Proportion compensation

### 7.1 Measured dimensions

The rest-length and ratio tables of the seven fixtures and the two SOMA rest references
are in [`docs/MATH-EVIDENCE.md` §7.1](MATH-EVIDENCE.md).

### 7.2 Why a single global scale is wrong

The measured proportion ratios (leg, arm and height ratios, the height-ratio scaling
table and the per-segment ratios) are in [`docs/MATH-EVIDENCE.md` §7.2](MATH-EVIDENCE.md).
A single global scale cannot preserve contacts or joint positions. Two rules follow:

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

The rest-pose and walk-clip position values (Appendix A.1 and A.2 rest vectors, the rest
FK check, the walk clip frame 0 contact gaps) are in
[`docs/MATH-EVIDENCE.md` §9.4](MATH-EVIDENCE.md).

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
- **SOMA-30 → SOMA-77 template-fill expansion and direct 30-finger retargeting.** Following
  Kimodo's `SOMASkeleton30.to_SOMASkeleton77` (`Soma77Adapter.Expand`), a SOMA-30 pose's 30
  T-pose-relative local rotations `N_30` overwrite the 30 named joint slots of Kimodo's fixed
  `relaxed_hands_rest_pose.npy` template (`77 × 3 × 3`, Apache-2.0, commit `e1c219c`, SHA-256
  `64a3828e0d1ef1f1de8228c74eba8040c0810d898169f1892d8997a213b2b64c`: 38 articulated finger curls
  of 1.55°–34.22°, all other 39 joints identity), followed by forward kinematics on the 77-joint
  standard T-pose BVH offsets (`somaskel77_standard_tpose.bvh`, rest orientations `O_77 = I`). The
  four hand end markers receive their 30-tree local rotation under the finger-chain tip so
  `from_SOMASkeleton77(expand(x)) == x` holds to float floor (`<= 1e-3°`, `<= 1e-5 m`), and foot
  contacts expand 4 → 6 by copying each toe base to its toe end. In the canonical 56-joint SOMA-77
  skeleton (`Soma77Adapter.Skeleton`), the 30 VRM finger bones map directly (`Thumb1..3` →
  `ThumbMetacarpal / ThumbProximal / ThumbDistal`; `Index/Middle/Ring/Pinky 2..4` →
  `Proximal / Intermediate / Distal`), with the 8 palm metacarpals (`Index1/Middle1/Ring1/Pinky1`,
  1.55°–3.97°) absorbed into each proximal joint's world delta `Δ_77`. When transferring from
  SOMA-77 (or a native 77-joint Kimodo NPZ via `KimodoNpzResult.Clip77`), `RetargetCore` copies
  all 30 finger world deltas 1-to-1 and skips E34 end-marker distribution; the 30-joint path
  remains unchanged for non-77 sources. `LeftToeEnd` and `RightToeEnd` carry identity local
  rotations in both the template and Kimodo exports and have no VRM 1.0 humanoid bone, so
  `LeftToeBase` / `RightToeBase` continue to drive `leftToes` / `rightToes`. Measured on the
  six VRM fixtures with finger bones across all four demo clips **[NUM]**: before expansion, all
  30 finger bones sit at `0.00°` from rest; after expansion, every finger bone carries its
  template-driven curl (`6.34°–34.22°`, mean `16.33°`, constant across frames to `<= 0.0004°`;
  `Soma77ExpansionTests`). This buys a natural constant resting hand pose — not per-frame finger
  synthesis.

### 10.4 Jaw and eyes

- **Jaw**: `Jaw ↔ jaw` when present. None of the seven fixtures has a jaw; on SOMA → VRM the SOMA Jaw rotation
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

The two measurements of this level — the Unity engine visual check (one synthetic clip on
three characters) and the MotionBricks model-inference check (one request) — are in
[`docs/MATH-EVIDENCE.md` §11.0](MATH-EVIDENCE.md).

### 11.1 Ground plane and contact-joint rest heights

Both formats define the ground as Y = 0 in model space: VRM 1.0 requires the T-pose model
grounded at Y = 0 (mesh sole), and SOMA's model space has the XZ ground plane with the
root's ground position at Y = 0 **[DOC]**. Consequence: a fixed world-Y threshold such as
`y < 0.02 m` is wrong across rigs (the ankle is 5.5–13.5 cm above the ground); contact
tests must be relative to a per-rig contact reference height `h_c(j)` equal to the joint's
T-pose height (or a per-clip calibrated planted height). The measured rest heights of the
seven fixtures, the two SOMA rest references and the mesh minimum are in
[`docs/MATH-EVIDENCE.md` §11.1](MATH-EVIDENCE.md).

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

The measured contact gaps, speeds and PLANTED frame counts over the four owned clips, and
the E31 unit cases, are in [`docs/MATH-EVIDENCE.md` §11.2](MATH-EVIDENCE.md).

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

The worked alignment cases (single contact, two contacts, the walk clip frame 0 with E32
and E32b) are in [`docs/MATH-EVIDENCE.md` §11.3](MATH-EVIDENCE.md).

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

The measured validation results table (rest identity, worked poses, owned clips, public
fixtures, proportion stress, 6D round trip, MotionBricks inference, Unity visual check,
cross-rig matrix) is in [`docs/MATH-EVIDENCE.md` §11.5](MATH-EVIDENCE.md).

### 11.6 Cross-rig validation matrix [NUM]

The measured worst rows, the 7×7 matrix, the structural-difference and rest-orientation
measurements are in [`docs/MATH-EVIDENCE.md` §11.6](MATH-EVIDENCE.md) and the full tables
in [`docs/validation/cross-rig.md`](validation/cross-rig.md).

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
`demo-clips/{pose_puppet,moving_chair,parkour}.json`, sampled on the SOMA skeleton and
transferred with `RetargetCore.Transfer` to all seven fixtures. The measured values over the
28 rows, and the 45° A-pose case, are in [`docs/MATH-EVIDENCE.md` §11.7](MATH-EVIDENCE.md).

### 11.8 Foot contact solve and two-bone leg IK [NUM]

`src/VrmSomaRetarget/Retarget/FootContactSolver.cs` is an opt-in second pass over a transferred
clip: `TransferClip.Transfer(clip, target)` is unchanged, and
`TransferClip.Transfer(clip, target, new ContactIkOptions())` solves the planted legs after the
per-frame transfer and before the sign-continuity pass (`TransferClipResult.ContactIkApplied` is
then true); the opt-in floor-clamp pass (`ContactIkOptions.FloorClamp`, default off; below) lifts
any foot below its rest height, alone or after the planted solve. The measured report (four clips × seven fixtures, IK off as the baseline) is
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
source foot's swing; in in-place mode (below) the blend frames keep the source's ankle gap plus
toe offset instead, because the anchored foot has been released and the ground-frame anchor
keeps travelling. `g_j = y_j − rest_y_j` is the source joint's contact gap.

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

**In-place ground frame [SPEC].** `ContactIkOptions.InPlace` (default `false`: the root-motion
solution above is unchanged) treats the clip as in place: the root is fixed horizontally and the
ground moves backwards under it. The horizontal ground velocity `g` (m/s in the source rig's
model frame, `g_y = 0`) is either `ContactIkOptions.GroundVelocity` or, when it is null (the
default), derived from the clip by `FootContactSolver.ResolveGroundVelocity`: every contact
joint-frame of a frame `f >= 1` whose gap lies in the E31 band `[-p_tol, h_tol]` votes with its
horizontal velocity `v = ((P(f) − P(f − 1)) fps).xz`; the ground direction is
`d = normalize(median(v))` (component-wise median of the votes); the votes moving along it
(`v · d >= 0`) are projected, `s_i = v_i · d`, and the ground speed `s*` is their 1-D consensus —
the projection the most `s_i` lie within `v_tol` of (ties go to the earliest), refined by
`s* ← mean{s_i : |s_i − s*| <= v_tol}` until it moves by at most `1e-5`; then `g = d s*`. The
E31 speed of a contact joint is measured in the ground frame:
`speed = |(P(f) − P(f − 1)) fps − g|` for `f >= 1` and `|(P(1) − P(0)) fps − g|` at frame 0; the
gap band, the hysteresis margins and the producer labels are unchanged. An interval
`[s, e]`'s anchor at frame `f` is `anchor + ρ g (f − s) / fps`, where `ρ = t_hip / s_hip` is the
target-to-source hip-height ratio of the retarget (E19–E21); the ramp blend between intervals is
evaluated on these moving anchors. The E32 root-height correction, the two-bone IK and the linear
blend are unchanged; on the blend frames the height target follows the source foot's ankle gap
plus toe offset (the root-motion path holds the planted height instead), so a blend-out does not
pull a nearly straight leg toward a held low ankle while the source heel lifts. The validation metric
`SourceRelativeMetrics.Evaluate` takes the same optional `groundVelocity` (m/s in the source
frame): the planted-foot drift of the source is measured with `g` and that of the target with
`ρ g`, and the E31 fallback speed subtracts `g`.

**Floor-clamp pass [SPEC].** `ContactIkOptions.FloorClamp` (default `false`) adds a pass after the
planted-foot IK loop and before the pose is stored; it is independent of the planted-contact
classification. With the frame's local rotations `local` and root `root` after the planted solve, the pass first
checks whether leg-only vertical clamping of either foot's sole deficit would rotate the upper leg
more than `MaxFloorClampThighRotationDegrees = 6°` from its pre-clamp direction (which otherwise
happens on deep seated poses where the hip sits close to the floor and a tall rest ankle forces the
solved hip-to-ankle distance below the shin-minus-thigh gap, folding the thigh backward). When
either thigh would exceed that cap, the pass bisects the smallest vertical root lift `Δy` (between
0 and the larger foot's sole deficit) that keeps both legs within the 6° cap and adds `(0, Δy, 0)`
to `root` before solving the legs — leaving `root.x`, `root.z`, and frames within the 6° cap
untouched. Then, for each foot `f` in `{LeftFoot, RightFoot}` (a foot whose chain `u = UpperLegOf(f)`,
`l = LowerLegOf(f)`, `b = f` is missing on the target is skipped) the pass runs forward kinematics
on the current pose, `(W, P) = FK(local, root)`, and builds the foot's sole geometry from the rest
pose: the foot-local heel point `h = R_b^{-1}(0, -y_b, 0)` and, when the toe joint `t` exists, the
ball point `q = R_b^{-1}(x_t - x_b, -y_b, z_t - z_b)` (`y_b` the foot joint's rest height, `R_b` its
rest world orientation). The lowest sole point in the current pose is
`m = min(P_b_y + (W_b h)_y, P_b_y + (W_b q)_y)` and the lift is `lift = max(0, -m)`: the target
plane is the floor `y = 0`, reached by the foot's own sole points, not the standing rest height of
the ankle or toe joints. When `lift > 0` the leg is solved by the two-bone IK above with ankle
target `T_b = P_b + (0, lift, 0)`, the foot's world orientation kept at its FK value `W_b`, weight 1
and `MinKneeBendDegrees`: `SolveLeg(u, l, b, T_b, W_b, 1, MinKneeBendDegrees)`, with the knee pole on
the FK knee's side of the hip-to-target line (`k - hip` projected off the line) and, when the FK
knee's pole is under 2% of the thigh length, the thigh's flexion direction (the rest foot forward
`(x_t - x_b, 0, z_t - z_b)` carried by the upper leg) projected off the line. The forward kinematics
is re-run before each foot, so the second foot is clamped against the pose the first produced. The
option is independent of the planted-solve master switch: `Enable = false, FloorClamp = true` runs
the clamp alone (`TransferClipResult.ContactIkApplied` is true when either pass ran);
`FloorClamp = true` with the default options runs it after the planted solve, and
`FloorClamp = false` (the default) leaves the solve unchanged. The measured sole depth (zero in
every region), lying ankle height, knee flexion side, largest joint rotation against the unclamped
pose and the residual knee dip in the deep-fold sit-down frames are in
[`docs/validation/foot-contact.md`](validation/foot-contact.md) section "Floor-clamp pass".

The measured report (28 root-motion rows, IK off as the baseline) is in
[`docs/MATH-EVIDENCE.md` §11.8](MATH-EVIDENCE.md) and
[`docs/validation/foot-contact.md`](validation/foot-contact.md); the in-place ground-frame rows
(the committed 46-frame in-place walk fixture and a 60-sample in-place walk, IK off vs on) are
in the same note, section "In-place (ground-frame) clips".

**Locomotion stabilization (walk, run, landing) [SPEC].** Six opt-in properties on
`ContactIkOptions` (all default off so `ContactIkOptions.Default` is bit-identical) and the
curated `ContactIkOptions.Stabilized` preset address the three root-caused failure modes recorded
in [`docs/validation/foot-contact.md`](validation/foot-contact.md):

1. **Reach-preserving vertical pelvis drop (`MaxRootReachDropMetres`, default `0`, `0.06 m` in
   `Stabilized`):** After the E32 root-height shift `rootShift[f]`, for each active foot with hip
   `H = (H_x, H_y + rootShift[f], H_z)`, desired ankle `T`, and maximum reach
   `r_max = √(L1² + L2² + 2 L1 L2 cos bend)`, let `Δ_xz² = (T_x − H_x)² + (T_z − H_z)²`. When
   `Δ_xz² < r_max²`, the maximum hip height that avoids reach-clamp foot pull-off is
   `H_y,max = T_y + √(r_max² − Δ_xz²)`; the required drop is
   `rawDrop[f] = min(MaxRootReachDropMetres, max_foot(w · max(0, H_y − H_y,max)))`. `rawDrop` is
   zero-phase low-pass filtered with `RootHeightSmoothing` and subtracted from `rootShift[f]`.
2. **Source-following blend height (`FollowSourceBlendHeight`, default `false`, `true` in
   `Stabilized`) and smooth-step ramps (`SmoothBlendRamp`, default `false`):** Blend-in and
   blend-out frames follow the source foot's ankle gap plus decaying toe offset (matching the
   in-place blend rule) instead of resisting heel lift at toe-off or foot descent before landing;
   `SmoothBlendRamp` shapes the `BlendFrames` ramp with `3u² − 2u³`.
3. **Contact interval stabilization (`MaxGapMergeFrames`, default `0`; `MinContactFrames`, default
   `1`) and stance foot roll (`AllowFootRoll`, default `false`):** Bridges brief E31 dropout
   flickers (`<= MaxGapMergeFrames`) before filtering isolated high-speed running chatter blips
   (`< MinContactFrames`), and when `AllowFootRoll = true`, distinguishes heel-strike (ankle
   pinned, pitch following FK), flat-foot (mean stance orientation), and toe-off (ball/toes pivot
   pinned at `P_toe_anchor`, ankle derived as `P_toe_anchor − Rotate(r_toe_local, W_roll)`) with
   zero-phase sub-phase blending (`α = 0.45`).

Measured before/after evidence (`FootContactStabilizationTests`) is recorded in
[`docs/validation/foot-contact.md`](validation/foot-contact.md) section "Locomotion stabilization
(walk, run, landing)".

`src/VrmSomaRetarget/Retarget/HandContactSolver.cs` provides deterministic, opt-in analytic
two-bone arm IK (`UpperArm -> LowerArm -> Hand`, with optional subtle clavicle reach assistance
on `LeftShoulder` / `RightShoulder`) for preserving hand-to-surface and hand-to-object contacts
(table rests, seated armrests, and two-handed carries) in both offline clip transfer
(`TransferClip.Transfer(..., handContact)` / `TransferExpanded(..., handContact)`) and live
real-time playback (`HandContactSolver.SolvePose` and allocation-free
`HandContactSolver.SolveBuffer`).

**Opt-in guarantee [SPEC].** Disabled by default: passing `handContact: null`, setting
`HandContactOptions.Enable = false`, or passing empty targets leaves transferred poses
bit-identical to the non-hand-IK path (`TransferClipResult.HandContactIkApplied == false`).

**Reach clamp and diagnostics [DERIVED].** Given rest segment lengths
`L_1 = ||P_rest(lower) - P_rest(upper)||` and `L_2 = ||P_rest(hand) - P_rest(lower)||`, upper-arm
origin `S = P(upper)`, target position `T`, distance `d = ||T - S||`, and minimum elbow bend
`β = MinElbowBendDegrees · π / 180` (default `4°`):

- Maximum reach: `r_max = sqrt(L_1² + L_2² + 2 L_1 L_2 cos β)`.
- Minimum reach: `r_min = |L_1 - L_2| + 10⁻⁴ m`.
- When `d > r_max + ReachToleranceMetres` or `d < r_min - ReachToleranceMetres` (default tolerance
  `0.005 m`), the solver clamps `r = clamp(d, r_min, r_max)` along `a = (T - S) / d` and emits
  `DiagnosticCodes.HandContactOutOfReach` (`RETARGET_HAND_CONTACT_OUT_OF_REACH`, `Warning`,
  keyed to `LeftHand` or `RightHand`) rather than distorting bone lengths or flipping the arm.
- When `ShoulderAllowanceDegrees > 0` (`[0, 25]`, default `0`) and the rig provides the matching
  clavicle (`LeftShoulder` / `RightShoulder`), targets exceeding `0.90 · r_max` rotate the
  clavicle minimally toward `T` by at most `weight · ShoulderAllowanceDegrees` before solving the
  two-bone arm chain.

**Elbow pole and law of cosines [DERIVED].** Let `E_fk = P(lower)` and `H_fk = P(hand)`. The unit
elbow pole `p ⊥ a` is chosen in priority order:

1. explicit `HandContactTarget.ElbowPoleHint` projected off `a` (when non-collinear);
2. the FK elbow perpendicular `(E_fk - S) - a ((E_fk - S) · a)` when its norm exceeds `0.02 L_1`;
3. the anatomically natural outward-down-back arm fallback `(+0.35 s, -0.40, -0.85)` (with
   `s = +1` for `LeftHand` and `s = -1` for `RightHand` in right-handed `+X` left, `+Y` up, `+Z`
   forward coordinates) projected off `a`.

The solved elbow and wrist positions follow from the law of cosines:

- `along = (L_1² - L_2² + r²) / (2 r)`, `height = sqrt(max(0, L_1² - along²))`
- `E_solved = S + a · along + p · height`, `H_solved = S + a · r`

World segment rotations are updated by minimal swing `QuaternionFromTo` from the FK segment
directions to the solved directions, slerped by the effective contact weight `w ∈ [0, 1]` (using
smooth-step ramps over `HandContactOptions.BlendFrames` around span targets `[StartFrame, EndFrame]`).
Hand world orientation uses explicit `HandContactTarget.Rotation`, minimal palm-to-surface alignment
(`-normalize(SurfaceNormal)` from canonical `-Y` palm rest direction), or the FK hand world
orientation when neither is supplied. All child finger local rotations remain untouched under the
solved hand.

### 11.10 Two-hand coordination constraint [SPEC]

`TwoHandConstraint` (`src/VrmSomaRetarget/Retarget/TwoHandConstraint.cs`) layers a rigid-span
grasp constraint on top of `HandContactSolver` (§11.9) so that both hands preserve a required
inter-hand separation `S = SpanMetres > 0` (for example, the width of a carried box or held bar)
even when the raw left/right targets or retargeted FK hands conflict with `S`.

**Residual distribution [DERIVED].** Given raw positions `P_L0` (`LeftTarget.Position`, or FK
`P(LeftHand)` when `LeftTarget` is `null`) and `P_R0` (`RightTarget.Position`, or FK
`P(RightHand)` when `RightTarget` is `null`), separation `v = P_L0 - P_R0`, current distance
`d = ||v||`, unit axis `u = v / d` (falling back to the normalized shoulder axis
`P(LeftUpperArm) - P(RightUpperArm)` when `d <= 10⁻⁶ m`), residual `δ = S - d`, and bias
`b = LeftDistributionBias ∈ [0, 1]` (default `0.5`):

- `P_L' = P_L0 + b · δ · u`
- `P_R' = P_R0 - (1 - b) · δ · u`

By construction `||P_L' - P_R'|| = S` identically. When `b = 0.5` (symmetric), the midpoint
`(P_L0 + P_R0) / 2` is preserved; `b = 0` anchors `LeftHand` and moves only `RightHand`; `b = 1`
anchors `RightHand` and moves only `LeftHand`.

**Two-bone solve and unreachable-span diagnostic [SPEC].** `(P_L', P_R')` are fed directly into
the two-bone arm IK solver of §11.9 (preserving hand orientations, surface normals, elbow pole
hints, bone lengths, and finger curls). At full constraint weight (`w = 1`), if either arm is
clamped by reach so that `|||P_solved(LeftHand) - P_solved(RightHand)|| - S| > SpanToleranceMetres`
(default `0.005 m`), the solver keeps the clamped, bone-length-preserving pose and emits
`DiagnosticCodes.TwoHandSpanUnreachable` (`RETARGET_TWO_HAND_SPAN_UNREACHABLE`, `Warning`).
Available offline via `HandContactOptions.TwoHandConstraints` / `TwoHandConstraintsPerFrame`
(with smooth-step `BlendFrames` ramps) and live without allocations via
`HandContactSolver.SolveTwoHandBuffer`.

### 11.11 Anatomical joint limits and canonical swing-twist clamping [SPEC]

`JointLimitSolver` (`src/VrmSomaRetarget/Retarget/JointLimitSolver.cs`) provides a deterministic,
opt-in anatomical joint-limit pass that prevents impossible joint rotations (knee/elbow
hyperextension, over-flexion, shoulder/hip dislocation, or extreme axial twists) across VRM 1.0,
VRM 0.x, and SOMA skeletons.

**Pipeline order and opt-in guarantee [SPEC].** Disabled by default (`jointLimits: null` or
`JointLimitOptions.Enable = false` leaves output bit-identical). When enabled in `TransferClip`,
joint limits execute **last** — after `RetargetCore.Transfer`, `FootContactSolver`, and
`HandContactSolver` — so impossible rotations from either raw motion transfer or additive IK
passes are caught consistently.

**Rig-independent canonical rest-relative space [DERIVED].** Different VRM avatars author bones
with arbitrary local rest orientations `O(b)`. To apply one anatomical table uniformly across all
rigs, the local rotation `A(b)` of joint `b` with parent `p` is transformed into canonical T-pose
model axes (`+X` left, `+Y` up, `+Z` forward):

- `q_rel(b) = O(p) · A(b) · O(b)⁻¹` (equals identity `I` at rest regardless of authoring frame).
- After clamping `q_rel(b) -> q_clamped(b)`, the rig-local rotation is recovered via
  `A'(b) = O(p)⁻¹ · q_clamped(b) · O(b)` (sign-aligned to `A(b)`).
- Legal rotations are returned untouched (zero drift, idempotent on re-evaluation).

**Swing-twist decomposition and clamping [DERIVED].** Given unit longitudinal bone axis `t` in
canonical T-pose, `q_rel` (sign-normalized with `w >= 0`) factorizes uniquely into
`q_rel = q_swing · q_twist` by projecting the vector part `v` onto `t`:
`q_twist = normalize((v · t) t, w)` and `q_swing = q_rel · q_twist⁻¹`.

1. **Twist clamp:** signed twist angle `θ_t = 2 atan2(v_twist · t, w_twist)` is clamped to
   `[MinTwistDegrees, MaxTwistDegrees]`.
2. **`ConeTwist` (ball-and-socket / multi-axis joints):** swing angle
   `θ_s = 2 atan2(||v_swing||, w_swing)` is clamped to `[0, MaxSwingDegrees]` along the same unit
   swing axis (isotropic cone, zero gimbal lock).
3. **`HingeTwist` (knees, elbows, toes):** let `h ⊥ t` be the primary flexion axis and
   `o = normalize(t × h)` the perpendicular off-axis direction. Project the swing rotation vector
   `ω = θ_s u_swing` onto `(h, o)`, clamp `α_h = ω · h ∈ [MinHingeDegrees, MaxHingeDegrees]` and
   `α_o = ω · o ∈ [-MaxOffAxisDegrees, +MaxOffAxisDegrees]`, and reconstruct
   `q_swing' = exp(α_h' h + α_o' o)`.

Whenever the geodesic angular excess `AngleBetweenDegrees(q_rel, q_clamped)` exceeds
`JointLimitOptions.DiagnosticToleranceDegrees` (default `0.5°`), the solver emits
`DiagnosticCodes.JointLimitClamped` (`RETARGET_JOINT_LIMIT_CLAMPED`, `Warning`, naming the joint
and excess degrees).

**Default anatomical limit table (`JointLimitSolver.DefaultLimits`, 21 joints) [SPEC].**
*Provenance note:* These ranges are animation-safe engineering approximations adapted from
standard clinical joint range-of-motion references — American Academy of Orthopaedic Surgeons
(AAOS), *Joint Motion: Method of Measuring and Recording*, and C. C. Norkin & D. J. White,
*Measurement of Joint Motion: A Guide to Goniometry* — expressed in canonical right-handed T-pose
coordinates (`+X` left, `+Y` up, `+Z` forward). They are documented approximations for preventing
impossible character poses, not a medical standard; callers may replace or tighten any entry via
`JointLimitOptions.Overrides`.

| Joint(s) | Kind | Twist axis `t` | Hinge axis `h` | Swing / Hinge range | Off-axis | Twist range |
| --- | --- | --- | --- | --- | --- | --- |
| `Spine`, `Chest`, `UpperChest` | `ConeTwist` | `+Y` | — | `<= 45°` | — | `[-40°, +40°]` |
| `Neck` | `ConeTwist` | `+Y` | — | `<= 50°` | — | `[-60°, +60°]` |
| `Head` | `ConeTwist` | `+Y` | — | `<= 45°` | — | `[-50°, +50°]` |
| `LeftShoulder` / `RightShoulder` | `ConeTwist` | `+X` / `-X` | — | `<= 35°` | — | `[-25°, +25°]` |
| `LeftUpperArm` / `RightUpperArm` | `ConeTwist` | `+X` / `-X` | — | `<= 135°` | — | `[-95°, +95°]` |
| `LeftLowerArm` / `RightLowerArm` | `HingeTwist` | `+X` / `-X` | `-Y` / `+Y` | `[0°, 150°]` | `±12°` | `[-95°, +95°]` |
| `LeftHand` / `RightHand` | `ConeTwist` | `+X` / `-X` | — | `<= 80°` | — | `[-30°, +30°]` |
| `LeftUpperLeg` / `RightUpperLeg` | `ConeTwist` | `-Y` | — | `<= 135°` | — | `[-60°, +60°]` |
| `LeftLowerLeg` / `RightLowerLeg` | `HingeTwist` | `-Y` | `+X` | `[0°, 150°]` | `±10°` | `[-20°, +20°]` |
| `LeftFoot` / `RightFoot` | `ConeTwist` | `+Z` | — | `<= 60°` | — | `[-35°, +35°]` |
| `LeftToes` / `RightToes` | `HingeTwist` | `+Z` | `-X` | `[-35°, 75°]` | `±15°` | `[-15°, +15°]` |

### 11.12 Temporal motion smoothing and contact protection [SPEC]

`src/VrmSomaRetarget/Retarget/MotionSmoother.cs` (`MotionSmoothingOptions`, `MotionSmoother`)
provides an opt-in, deterministic, contact-safe low-pass filter over retargeted clip trajectories
and live pose buffers. It is disabled by default (`MotionSmoothingOptions` is `null` or
`Enable = false`), leaving existing outputs bit-identical.

**Filter law [DERIVED].** Given a positive cutoff frequency `f_c` in Hz and frame period
`Δt = 1 / fps` in seconds, the discrete first-order exponential smoothing factor is:

```
α(f_c, Δt) = 1 − exp(−2π f_c Δt),        t_{1/2} = ln(2) / (2π f_c)
```

- At the default `f_c = 6.0 Hz` and `fps = 30 Hz`: `α = 0.7154` and half-life `t_{1/2} = 18.4 ms`.
- For each joint's local rotation sequence `q_0, ..., q_{N-1}`, a causal pass advances by
  shortest-arc quaternion spherical linear interpolation:
  `y_t = slerp(y_{t-1}, q_t, α)` with `y_0 = q_0`.
- When `SmoothRootTranslation = true` (default), root translation `p_t` is filtered with linear
  interpolation `r_t = lerp(r_{t-1}, p_t, α_root)` using `RootCutoffHz` (default `6.0 Hz`).
- When `ZeroPhase = true` (default for clip transfer), `MotionSmoother.SmoothClip` runs a forward
  pass `f_0..f_{N-1}` followed by a backward pass `b_{N-1}..b_0` over the forward output
  (forward-backward filtering, equivalent to `filtfilt`). This removes phase lag and makes the
  impulse response symmetric around spikes (`t-1` and `t+1` equal). For a one-frame impulse at
  frame `k`, the zero-phase peak is `α / (2 − α)`: `0.5569` at `6 Hz` (`44.3%` reduction) and
  `0.3960` at `4 Hz` (`60.4%` reduction) at `30 fps`.
- For live frame-by-frame streams (`MotionSmoother.StepBuffer`), a single causal step updates the
  persistent `RuntimePoseBuffer` state in place with zero heap allocations.

**Contact protection [SPEC].** Smoothing must never smear a planted foot or a solved hand contact.
When `ProtectContacts = true` (default), `TransferClip` builds a per-frame protected-joint list
from two sources: (1) planted foot/toe labels (`ContactLabelsPerFrame`, covering `SomaClipPhase`
planted sets, or E31 fallback when foot-contact IK is active) and (2) active hand-contact /
two-hand constraint frames (`HandContactOptions.Enable && HasAnyTargets`). Each protected contact
joint expands to its supporting kinematic chain plus root translation on that frame:

- `LeftFoot` / `LeftToes` → `Hips`, `LeftUpperLeg`, `LeftLowerLeg`, `LeftFoot`, `LeftToes`, and
  root translation.
- `RightFoot` / `RightToes` → `Hips`, `RightUpperLeg`, `RightLowerLeg`, `RightFoot`, `RightToes`,
  and root translation.
- `LeftHand` → `Hips`, `Spine`, `Chest`, `UpperChest`, `LeftShoulder`, `LeftUpperArm`,
  `LeftLowerArm`, `LeftHand`, and root translation.
- `RightHand` → `Hips`, `Spine`, `Chest`, `UpperChest`, `RightShoulder`, `RightUpperArm`,
  `RightLowerArm`, `RightHand`, and root translation.

On any protected frame, the protected joints (and root translation) hold their exact unfiltered
contact values and reset the filter state to those values on both the forward and backward passes,
guaranteeing zero contact drift while unprotected joints (such as swing limbs or upper body during
a foot plant) smooth normally.

**Pipeline order [SPEC].** Inside `TransferClip`, smoothing runs after Foot IK and Hand IK /
two-hand constraints and immediately **before** `JointLimitSolver` (and final sign-continuity
enforcement), so anatomical joint limits remain strictly enforced on the smoothed output:

```
Raw Transfer -> Foot Contact IK -> Hand Contact IK -> Contact-safe Motion Smoothing -> Joint Limits -> Sign Continuity
```

**Measured evidence (`MotionSmoothingTests`, 30 fps) [NUM]:**

- Injected `60.0°` one-frame rotation spike: reduced symmetrically to `33.41°` at `6 Hz`
  (`44.3%` reduction) and `23.76°` at `4 Hz` (`60.4%` reduction); `0.150 m` one-frame root spike
  reduced to `0.0835 m` at `6 Hz` (`44.3%` reduction).
- Smooth `0.5 Hz` (`±35°`) sine wave at `6 Hz` zero-phase cutoff: `maxErr = 0.212°`,
- Real clip `pose_puppet.json` retargeted onto `Seed-san` (with contact protection active on
  planted foot frames): maximum frame-to-frame joint rotation step reduced from `8.78°` (raw) to
  `8.06°` at `6 Hz` (`-8.2%`) and `7.33°` at `4 Hz` (`-16.5%`), with zero drift on planted feet
  and solved hand contacts.

### 11.13 Contact-aware constraint blending [SPEC]

`src/VrmSomaRetarget/Retarget/ContactBlender.cs` (`ContactBlendCurve`, `ContactBlendOptions`,
`ContactBlender`) provides a general, opt-in, deterministic **constraint blending** stage that
blends a contact-resolved pose or clip (produced by `FootContactSolver`, `HandContactSolver`,
two-hand coordination constraints, or any custom contact solver) over the raw retargeted pose
using time-varying per-chain weights and smooth onset/release ramps. When `ContactBlendOptions`
is `null` or `Enable = false`, no blending runs and output is bit-identical.

**Per-joint blend law [DERIVED].** Given a raw retargeted pose `(q_raw, p_raw)` and a
contact-resolved pose `(q_solved, p_solved)` with joint weight `w_j ∈ [0, 1]` and root weight
`w_root ∈ [0, 1]`:

```
q_final(j) = slerp(q_raw(j), q_solved(j), w_j)     (shortest-arc, normalized; w=0 -> raw, w=1 -> solved)
p_final    = lerp(p_raw, p_solved, w_root)
```

**Onset/release ramp envelope [SPEC].** For each independent contact channel (`LeftLeg`, `RightLeg`,
`LeftArm`, `RightArm`, and `Body`/root), let `M[0..N-1]` be the per-frame boolean contact activity
mask (derived either from explicit `activeContactsPerFrame` or automatically from frames where
`solved` differs from `raw` by more than `1e-3°` rotation or `1e-5 m` root translation). On every
maximal contiguous active interval `[s, e]`, the base envelope weight `r[f] ∈ [0, 1]` is:

```
w_in(f)  = 1   if s = 0 or N_in = 0,     else curve((f - s + 1) / (N_in + 1))
w_out(f) = 1   if e = N-1 or N_out = 0,  else curve((e - f + 1) / (N_out + 1))
r[f]     = min(w_in(f), w_out(f))        for f ∈ [s, e];   r[f] = 0 outside [s, e]
```

where `curve(u)` (`u` clamped to `[0, 1]`) is selectable via `ContactBlendCurve`:

- `Linear`: `f(u) = u`
- `SmoothStep` *(default)*: `f(u) = 3u² − 2u³` (`C¹` zero-slope onset and plateau; for `N_in = 4`,
  values are `0.1040, 0.3520, 0.6480, 0.8960`, bounding the single-frame weight jump to `0.2960`
  vs `1.000` unblended — a `70.4%` step reduction)
- `Cosine`: `f(u) = (1 − cos(π u)) / 2` (`0.0955, 0.3455, 0.6545, 0.9045` for `N_in = 4`)

On each frame `f`, the effective channel weight multiplies `r[f]` by the global `Weight`, region
multiplier (`FootWeight` / `HandWeight`), optional clip-aligned confidence signal `FrameWeights[f]`,
and optional per-joint override `JointWeights[j]`; root translation and torso/hips use
`Weight · RootWeight · max_c(r_c[f]) · FrameWeights[f]`. For live frame-by-frame streams,
`ContactBlender.StepWeight` advances a scalar weight linearly over `easeInSeconds` / `easeOutSeconds`
and feeds `EvaluateCurve` into zero-allocation `ContactBlender.BlendBuffer` (uniform or per-joint
`ReadOnlySpan<float>`).

**Pipeline order [SPEC].** Inside `TransferClip`, constraint blending runs immediately after the
contact solvers (`FootContactSolver`, `HandContactSolver`) against the pre-IK `signContinuous`
retargeted pose, and before contact-safe motion smoothing and anatomical joint limits:

```
Raw Transfer -> Foot Contact IK -> Hand Contact IK -> Contact-aware Blending -> Motion Smoothing -> Joint Limits -> Sign Continuity
```

**Measured evidence (`ContactBlendingTests`, 30 fps) [NUM]:**

- Hard-switched two-hand grasp (`BlendFrames = 0`, frames `[10..25]`): maximum frame-to-frame
  joint rotation step drops from `119.72°` (unblended) to `35.44°` with `SmoothStep` 4-frame
  ramps (`70.4%` reduction), while interior plateau frames `[14..21]` hold the `0.30 m` two-hand
  span within `< 1e-4 m` and inactive frames / non-contact limbs stay exact raw (`< 1e-5°`).
- Single-pose `BlendPose(0 / 0.5 / 1)` matches raw, exact shortest-arc `QuaternionMath.Slerp` +
- Live `BlendBuffer` (uniform + per-joint span, including destination aliasing) + `StepWeight` +
  `EvaluateCurve`: `0` bytes allocated across 1,000 iterations.

### 11.14 Body orientation (upper-body and pelvis twist coordination) [SPEC]

`src/VrmSomaRetarget/Retarget/BodyOrientationCoordinator.cs` (`BodyOrientationOptions`,
`BodyOrientationCoordinator`) provides an opt-in, deterministic pass that coordinates pelvis and
upper-body axial yaw in canonical rest-normalised space (`Δ(b) = W_m(b) · O(b)ᵀ`,
`N(b) = O(p) · A(b) · O(b)ᵀ`). Disabled by default (`BodyOrientationOptions` is `null` or
`Enable = false`), leaving transferred poses bit-identical.

**Canonical facing yaw and swing-twist decomposition [DERIVED].** For any rest-normalised world
delta `Δ`, the horizontal facing yaw `ψ(Δ)` is `atan2((Δ · e_z)_x, (Δ · e_z)_z)` (canonical `+Z`
forward is `0°`, `+X` left is `+90°`, matching E3 heading), falling back to axial twist about `+Y`
when pitched vertically. Each spine joint's canonical local rotation decomposes into swing times
axial twist about `+Y`: `N(b) = S(b) · R_y(θ_b)` where `R_y(θ_b) = normalize(0, N_y, 0, N_w)`
(sign-aligned so `N_w >= 0`) and `S(b) = N(b) · R_y(−θ_b)`.

**Three-stage coordination rule [SPEC]:**

1. **Pelvis yaw alignment or torso-twist capping:** Let `Δψ = wrap(ψ(Δ_top) − ψ(Δ_hips))` where
   `top` is the highest present spine joint (`UpperChest`, or `Chest` if `UpperChest` is absent).
   - If `DesiredPelvisYawDegrees` is supplied, the pelvis turns by
     `δ_hips = FacingBlendWeight · wrap(ψ_desired − ψ(Δ_hips))`.
   - Otherwise, `PelvisFollowUpperBodyWeight` turns `Hips` by `w_p · Δψ`, and if
     `MaxTorsoTwistDegrees` is exceeded (`|Δψ − δ_hips| > ψ_max`), `Hips` absorbs the excess yaw
     so the torso never twists past `ψ_max`.
   - Updating `W'_m(Hips) = R_y(δ_hips) · W_m(Hips)` rotates the pelvis cleanly; when
     `PreserveLegWorldOrientation = true`, `LeftUpperLeg` and `RightUpperLeg` locals are
     counter-rotated by `W'_m(Hips)⁻¹ · W_old(leg)` to keep legs world-stationary.
2. **Weighted spine twist redistribution preserving exact upper-body facing:** When
   `PreserveUpperBodyFacing = true` (default), `Δ_target(top) = Δ_old(top)`; otherwise
   `Δ_target(top) = R_y(δ_hips) · Δ_old(top)`. Let the present spine joints `[Spine, Chest, UpperChest]`
   have normalized anatomical weights `w_1, ..., w_k` (default `0.25 / 0.40 / 0.35`, re-normalized
   to `0.3846 / 0.6154` on 2-bone rigs lacking `UpperChest`). With total axial twist
   `θ_total = wrap(∑ θ_i − (PreserveUpperBodyFacing ? δ_hips : 0))`:
   - Lower spine joints `1 .. k-1` receive `N'_i = S_i · R_y(w_i · θ_total)`.
   - The top spine joint `k` closes the exact residual
     `N'_k = Δ'(k−1)⁻¹ · Δ_target(top)`, guaranteeing **exact (`0°` error)** world orientation
     preservation on `UpperChest`/`Chest`, `Neck`, `Head`, and shoulders even under simultaneous
     pitch/roll bending where swing and twist do not commute.
3. **Optional head-to-chest yaw cap (`MaxHeadYawFromChestDegrees`):** Clamps excessive axial yaw
   of `Head` relative to `top`, splitting the correction evenly across `Neck` and `Head` when
   `Neck` is present.

**Pipeline order [SPEC].** Inside `TransferClip`, body-orientation coordination runs right after
raw `RetargetCore` transfer and **before** Foot IK and Hand IK so subsequent contact solves track
the coordinated pelvis and upper body without introducing contact drift:

```
Raw Transfer -> Body Orientation -> Foot IK -> Hand IK -> Contact Blending -> Collision Awareness -> Motion Smoothing -> Joint Limits -> Sign Continuity
```

**Measured evidence (`BodyOrientationTests`) [NUM]:**

- `60°` collapsed twist on 3-bone spine (`humanis-default`): redistributed to exact
  `15.00° / 24.00° / 21.00°` (`-60.0%` peak per-joint twist), `Hips`/`UpperChest`/`Head` world
  drift `< 1e-4°` (including under compound `25°` bend + `60°` twist).
- `60°` collapsed twist on 2-bone spine (`Seed-san`, no `UpperChest`): redistributed to exact
  `23.08° / 36.92°` (`-38.5%` peak twist), `< 1e-4°` world drift.
- Real clip `pose_puppet.json` (`humanis-default`, 385 frames): peak single-spine-joint twist
  reduced from `4.88°` to `1.66°` (`-66.0%`), with max world drift `Hips = 4.44e-16°`,
  `UpperChest = 1.49e-5°`, `Head = 1.92e-5°`.
- Live `ApplyBuffer`: matches `ApplyPose` to `< 1e-4°` with `0` bytes allocated across 1,000
  iterations.

### 11.15 Body–environment collision awareness [SPEC]

`src/VrmSomaRetarget/Collision/EnvironmentObstacle.cs` (`EnvironmentObstacleKind`,
`EnvironmentObstacle`) and `src/VrmSomaRetarget/Retarget/CollisionAwarenessSolver.cs`
(`CollisionAwarenessOptions`, `CollisionAwarenessSolver`) provide an opt-in, deterministic pass
that evaluates character body proxies against host-supplied environment obstacles in the posed
frame and applies minimal bounded resolution without fighting floor/foot contacts. Disabled by
default (`CollisionAwarenessOptions` is `null`, `Enable = false`, or `Obstacles` has no enabled
entries), leaving poses bit-identical.

**Environment obstacle signed-distance functions [DERIVED].** Every obstacle is expressed in
canonical right-handed glTF world space (`+Y` up, `+Z` forward, metres) with an optional clearance
margin `m >= 0`:

- **Half-space plane (`EnvironmentObstacleKind.Plane` / `Floor`):** anchor `p_0`, unit outward
  normal `n`: `d(p) = (p - p_0) · n - m`, outward normal `n`.
- **Oriented bounding box (`EnvironmentObstacleKind.Box`):** center `c`, half extents `h > 0`,
  unit world rotation `q`. In box-local coordinates `u = q⁻¹ (p - c)` with `q_i = |u_i| - h_i`:
  - outside (`max_i q_i > 0`): `d(p) = ||max(q, 0)||_2 - m`, outward normal
    `q · normalize(sign(u) ⊙ max(q, 0))`;
  - inside (`max_i q_i <= 0`): `d(p) = max_i q_i - m` along the nearest face (deterministic
    `Y -> Z -> X` tie-break).
- **Capsule (`EnvironmentObstacleKind.Capsule`):** segment `[a, b]`, radius `R > 0`:
  `d(p) = ||p - proj_[a,b](p)||_2 - (R + m)` with radial outward unit normal.

A character sphere `(p, r)` has signed distance `d(p) - r`. A character capsule `(a_c, b_c, r_c)`
uses exact endpoint comparison against a plane, Ericson §5.1.9 clamped segment–segment closest
points against a capsule, and 12-iteration golden-section minimization on `[0, 1]` (exploiting
unimodality of the convex OBB signed-distance along a line segment) plus explicit endpoints
against an oriented box.

**Character proxies [SPEC].** When `CollisionAwarenessOptions.Profile` supplies a fitted
`CollisionProfileDocument`, each primitive (`capsule`, `box`, `convexHull`) is transformed from
its bone-local rest frame into posed world space via `p_world = P(b) + W_m(b) · p_local`. When
`Profile` is `null`, deterministic default body proxies are derived directly from the target
`Skeleton` (`Hips` pelvis sphere, `Hips -> UpperChest/Chest/Spine` torso capsule, `Head` sphere,
arm capsules/hand spheres, and leg capsules/foot spheres scaled by `clamp(HipHeight / 0.90, 0.5, 1.5)`).

**Priority order, bounded resolution, and floor-contact cooperation [SPEC].** Up to
`MaxIterations` (default `3`) passes run until penetration is within `PenetrationToleranceMetres`
(default `0.002 m`):

1. **Priority 1 — Root / Torso / Pelvis / Head (`ResolveRoot`):** shifts `RootTranslation`
   minimally along the deepest outward normal (`depth · n`), capped cumulatively at
   `MaxRootCorrectionMetres` (default `0.15 m`). When `RespectFloorContacts = true` (default) and
   an enabled `IsFloor` obstacle is present, downward root pushes below the pre-solve root height
   are suppressed.
2. **Priority 2 — Left & Right Arms (`ResolveArms`):** displaces the penetrating arm's hand target
   and elbow pole along `depth · n` (capped cumulatively at `MaxLimbCorrectionMetres`, default
   `0.20 m`) and solves analytic two-bone arm IK (`UpperArm -> LowerArm -> Hand`) preserving bone
   lengths and hand world rotation.
3. **Priority 3 — Left & Right Legs (`ResolveLegs`):** applies the same bounded two-bone leg IK
   (`UpperLeg -> LowerLeg -> Foot`) against non-floor obstacles (skipping `IsFloor` obstacles when
   `RespectFloorContacts = true` so `FootContactSolver` keeps sole ownership of ground contact).
4. **Residual diagnostic:** if remaining penetration after bounded resolution exceeds
   `DiagnosticToleranceMetres` (default `0.003 m`), emits
   `DiagnosticCodes.CollisionPenetrationResidual` (`RETARGET_COLLISION_PENETRATION_RESIDUAL`,
   `Warning`) naming the obstacle ID, deepest joint, and residual in millimetres.

Inside `TransferClip`, collision awareness runs right after Foot IK / Hand IK / Contact Blending
and before Motion Smoothing and Joint Limits.

**Measured evidence (`CollisionAwarenessTests`) [NUM]:**

- Torso vs `front_wall` box (`humanis-default`): `69.69 mm -> 0.00 mm` residual (root shifted
  `-0.0697 m` in Z, `0` diagnostics).
- Right arm vs `side_table` box (`humanis-default`, torso clear): `50.00 mm -> 1.16 mm` residual
  (root unchanged, hand lifted `+0.0612 m` in Y, segment lengths preserved to `< 1e-4 m`).
- Fitted `CollisionProfileDocument` (`pelvis_box` + `right_forearm_capsule`) vs `counter_edge`
  box + `forearm_rail` capsule: `61.41 mm -> 0.34 mm` residual.
- Bounded cap (`MaxRootCorrectionMetres = 0.05 m`) vs `trapped_wall` box: `149.69 mm -> 99.69 mm`
  (`50.00 mm` capped root shift) with `RETARGET_COLLISION_PENETRATION_RESIDUAL` emitted.
- `TransferClip` with Foot IK + `Floor(0)` + `corridor_wall` box: `0.00 mm` max post-solve
  penetration across 12 frames with zero downward root push below Foot IK.
- Live `ResolveBuffer` + `MeasureMaxPenetration`: `0` bytes allocated across 1,000 iterations on
  both collision-free and active-resolution frames.

### 11.16 Animation compression (smallest-three quantization & error-bounded keyframe reduction) [SPEC]

Opt-in animation compression (`AnimationCompressor`, `CompressedClip`, `CompressionOptions`, `CompressionStatistics`) reduces per-clip memory footprint while mathematically guaranteeing that every reconstructed frame and joint stays within the caller's angular and root-translation error bounds.

1. **Smallest-three unit quaternion quantization.** For any unit quaternion $q = (x, y, z, w)$ with $\|q\| = 1$, let $k = \arg\max_{i \in \{0,1,2,3\}} |q_i|$ be the largest-magnitude component ($|q_k| \ge \frac{1}{2}$). By double-cover sign canonicalization ($q \equiv -q$), multiply $q$ by $\operatorname{sgn}(q_k)$ so $q_k > 0$; the remaining three components $c = (c_0, c_1, c_2)$ each lie strictly in $[-\frac{1}{\sqrt{2}}, +\frac{1}{\sqrt{2}}]$. Each $c_i$ is quantized uniformly onto $B \in [8, 16]$ bits ($L = 2^B - 1$):
   $$u_i = \operatorname{round}\!\left(\frac{c_i + \frac{1}{\sqrt{2}}}{\sqrt{2}}\, L\right) \in [0, L], \qquad \hat{c}_i = \frac{u_i}{L}\sqrt{2} - \frac{1}{\sqrt{2}}$$
   Packing the 2-bit index $k$ and three $B$-bit integers takes $2 + 3B$ bits per sample (e.g. `32` bits at $B=10$, `38` bits at $B=12$, `50` bits at $B=16$). Reconstruction recovers $\hat{q}_k = \sqrt{\max(0, 1 - \|\hat{c}\|^2)}$ and normalizes $\hat{q}$. The analytical worst-case 3D rotation angular error across all unit quaternions ($q_k \ge \frac{1}{2}$, $|\delta c_i| \le \frac{1}{\sqrt{2}\,L}$) is:
   $$\theta_{\max}(B) = \frac{180^\circ}{\pi}\cdot \frac{2\sqrt{6}}{2^B - 1}$$
   giving `0.2744°` ($B=10$), `0.0685°` ($B=12$), `0.0086°` ($B=15$), and `0.0043°` ($B=16$).
2. **Bounding-box root-translation quantization.** Across frames $0 \ldots F-1$, let $r_{\min} = \min_f r_f$ and $r_{\max} = \max_f r_f$ component-wise. Static roots ($r_{\min} = r_{\max}$) store `0` payload bits (`EffectiveRootPositionBits = 0`). Moving roots quantize each axis uniformly onto $B_r \in [8, 24]$ bits with analytical worst-case Euclidean error $\epsilon_{\text{root}}(B_r) = \frac{\|r_{\max} - r_{\min}\|_2}{2(2^{B_r} - 1)}$.
3. **Guaranteed error bounds (auto-promotion + quantized-endpoint Douglas–Peucker).**
   - For each joint $j$, resolve bound $\tau_j$ (`PerJointMaxAngularErrorDegrees[joint]` if specified, else `MaxAngularErrorDegrees`). `EffectiveQuaternionBits` starts at `QuaternionBits` and automatically promotes through $16$ (or `32` exact IEEE-754 float32 when $\tau_j$ is tighter than 16-bit smallest-three) until every quantized sample $\hat{q}_{j,f}$ satisfies $\angle(q_{j,f}, \hat{q}_{j,f}) \le \tau_j$. Root bits promote analogously up to `24` (or `32` exact float32) for `MaxRootPositionErrorMetres`.
   - When `CollapseConstantTracks` is enabled, any track for which $\max_f \angle(q_{j,f}, \hat{q}_{\text{const}}) \le \tau_j$ (testing $\hat{q}_{j,0}$ and $\hat{q}_{j,\lfloor F/2 \rfloor}$) collapses to a single keyframe.
   - When `EnableKeyframeReduction` is enabled, iterative Douglas–Peucker simplification keeps endpoints $0$ and $F-1$ and splits any interval $(a, b)$ whenever an interior frame $i \in (a, b)$ violates $\angle(q_{j,i}, \operatorname{Slerp}(\hat{q}_{j,a}, \hat{q}_{j,b}, \frac{i-a}{b-a})) \le \tau_j$ (and Euclidean `Vector3.Lerp` against `MaxRootPositionErrorMetres` for the root track). Because interior splits evaluate the **quantized** endpoints directly against the **original** unquantized poses, total reconstruction error (quantization + keyframe drop) is guaranteed $\le \tau_j$ on every frame and joint.
4. **Direct compressed runtime playback and binary container (`VSMC` v1).** Because subdividing a geodesic $\operatorname{Slerp}$ arc between kept keyframes reproduces the identical geodesic at any fractional timestamp, `RuntimeClipPlayer.FromCompressedClip(compressed)` samples directly from the bit-packed tracks via binary search on kept keyframe indices with **zero heap allocations** per `Sample(...)` call and without expanding the clip into a full `Pose[]` array (`maxLocalDeg = 9.53e-6°` vs sampling `Decompress()`). `CompressedClip.ToBytes()` / `FromBytes()` provide deterministic little-endian binary serialization whose exact byte length equals `CompressionStatistics.CompressedBytes`.

**Measured compression record (`AnimationCompressionTests`, measurement record — not a ratio bar):**

| Clip / preset | Frames × joints | Uncompressed | Compressed (`VSMC`) | Ratio | Bits / joint / frame (before → after) | Kept rot KF | Const tracks | Max ang err (bound) | Max root err (bound) |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| `soma_walk_demo` → `humanis-default` (`Compact`, 10b/14b) | `91 × 54` | `79,716 B` | `2,963 B` | `26.90×` | `129.78 → 4.82` (`4.48` rot) | `453 / 4,914` | `38` | `0.3489°` (`<= 0.35°`) | `1.781 mm` (`<= 2.0 mm`) |
| `soma_walk_demo` → `humanis-default` (`Default`, 12b/16b) | `91 × 54` | `79,716 B` | `5,327 B` | `14.96×` | `129.78 → 8.67` (`8.12` rot) | `734 / 4,914` | `38` | `0.0995°` (`<= 0.10°`) | `0.985 mm` (`<= 1.0 mm`) |
| `soma_walk_demo` → `humanis-default` (`HighPrecision`, 16b/16b) | `91 × 54` | `79,716 B` | `10,954 B` | `7.28×` | `129.78 → 17.83` (`16.67` rot) | `1,237 / 4,914` | `38` | `0.0099°` (`<= 0.01°`) | `0.198 mm` (`<= 0.2 mm`) |
| `soma_walk_demo` → `Seed-san` (`Default`, 12b/16b) | `91 × 51` | `75,348 B` | `5,190 B` | `14.52×` | `129.88 → 8.95` (`8.43` rot) | `720 / 4,641` | `36` | `0.0995°` (`<= 0.10°`) | `0.928 mm` (`<= 1.0 mm`) |
| MotionBricks slice → `humanis-default` (`Default`, 12b/16b) | `50 × 54` | `43,800 B` | `13,819 B` | `3.17×` | `129.78 → 40.95` (`40.08` rot) | `1,988 / 2,700` | `0` | `0.0999°` (`<= 0.10°`) | `1.000 mm` (`<= 1.0 mm`) |
| MotionBricks slice → `humanis-default` (`Compact`, 10b/14b) | `50 × 54` | `43,800 B` | `5,700 B` | `7.68×` | `129.78 → 16.89` (`16.30` rot) | `899 / 2,700` | `0` | `0.3500°` (`<= 0.35°`) | `1.745 mm` (`<= 2.0 mm`) |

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
floor-clamp pass (opt-in, §11.8): ContactIkOptions.FloorClamp default false; sole points heel/ball from the rest
  foot/toe geometry carried by the foot world orientation; lift = max(0, −min sole y) to the floor y = 0; knee pole =
  FK knee's side of the hip-to-target line, thigh front projected off the line when the pole is under 2% of the thigh
  length; full-weight leg solve with the FK foot world orientation kept; FK re-run before each foot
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

The acceptance tests T1–T11 with their worked numbers and measured values are in
[`docs/MATH-EVIDENCE.md` §12.5](MATH-EVIDENCE.md). The tolerances are the table tolerance
of §12.2: 1e-4 per quaternion, position or 6D component; angles 1e-3°.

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

The producer T-pose (A.1) and SOMA-X v0.2.0 (A.2) rest-pose tables — `t_local`, `L_local`,
`P_world`, `O_world` and `rot6d` per joint — are in
[`docs/MATH-EVIDENCE.md` Appendix A](MATH-EVIDENCE.md).

## Appendix B — VRM fixture rest poses

The canonical rest transforms of the fixtures (B.1–B.5) are in
[`docs/MATH-EVIDENCE.md` Appendix B](MATH-EVIDENCE.md).

## Appendix C — Worked pose numbers (T4)

The worked pose numbers (C.1, C.2) are in
[`docs/MATH-EVIDENCE.md` Appendix C](MATH-EVIDENCE.md).

## References

Accessed 2026-12-24.

1. Khronos Group, *glTF 2.0 Specification*: https://registry.khronos.org/glTF/specs/2.0/glTF-2.0.html — §3.4 Coordinate System and Units; §3.5.3 Transformations; §5.7 Animation Channel Target; §5.25 Node.
2. VRM Consortium, *VRMC_vrm 1.0*: https://github.com/vrm-c/vrm-specification/blob/master/specification/VRMC_vrm-1.0/README.md; `humanoid.md`; `tpose.md`.
3. VRM Consortium, *VRMC_vrm_animation 1.0*: https://github.com/vrm-c/vrm-specification/blob/master/specification/VRMC_vrm_animation-1.0/README.md; `how_to_transform_human_pose.md`; `schema/VRMC_vrm_animation.schema.json`.
4. NVIDIA, *SOMA-X*: https://github.com/NVlabs/SOMA-X — `README.md`, `docs/data_assets.md`, `docs/procedural_control_format.md`, `assets/SOMA_procedural_transforms.json`, `assets/SOMA_neutral.npz` (default reference `t_pose_world__v0.2.0`).
5. NVIDIA, *MotionBricks*: https://github.com/NVlabs/motionbricks — `docs/soma_model.md`, `docs/runtime_api.md`, `assets/onnx/soma/soma_n1.json`, `motionbricks/model/soma/kernels.py`, `motionbricks/model/soma/contract.py`, `motionbricks/io/bvh.py`, `motionbricks/animation/foot_contacts.py`.
6. NVIDIA, *Kimodo*: https://github.com/nv-tlabs/kimodo — Apache-2.0; commit `e1c219c99b4b94ba48be1fb6a1cbc64ecee4c954`; `kimodo/assets/skeletons/somaskel77/somaskel77_standard_tpose.bvh`, `kimodo/assets/skeletons/somaskel77/standard_t_pose_global_offsets_rots.p`, `kimodo/assets/demo/examples/kimodo-soma-rp/01_single_text_prompt/motion.npz`, `kimodo/skeleton/transforms.py`, `kimodo/skeleton/base.py`, `docs/source/user_guide/output_formats.md`.
6. Fixtures — home-made (CC0 1.0): `humanis-default.vrm` SHA-256 `b02cbfbff2b77f06817aa37a7ce30bdf0eb6750122fec0899fd5162d4d73ba42`, `humanis-wick.vrm` SHA-256 `186296d3bdcfbdf1a0aea374ab5b90d9e0a16fdff9e389719dc03bfc5ef56be0`. Public VRM 1.0 (VRM Public License 1.0, vrm-c/vrm-specification commit `94e82dd346fa6cf0337c4421728640e5252dd38e`): `VRM1_Constraint_Twist_Sample.vrm` SHA-256 `12c2b97e95e700783a6a550dc0eee2d7880aeedccef9ae67bc4c5a2f0f2631a2` (c) 2022 pixiv Inc., `Seed-san.vrm` SHA-256 `624d0d554bc205bbdc33e22a68a2c3c20edebb3e573011ead8878a65e5329b23` credit VirtualCast, Inc. Public VRM 0.x (CC0 1.0, VRoid Studio beta samples, madjin/vrm-samples commit `e16eb187100149a315ad92c3c9968f1d5baa6c7d`): `Sendagaya_Shibu.vrm` SHA-256 `b7bcad5e5890abc4d7c65f9afc31da2445db03197d44f1ec10447f9db5abeaff`, `Sakurada_Fumiriya.vrm` SHA-256 `d8fb05f33e377df028cb6b9d58c441ce68326c41fa23f6c735d40c65ae3dc710`, `Sendagaya_Shino.vrm` SHA-256 `1e177c1a7b14f783a9c48395831db8616260d3bddd4154cb2784b779adca49b5`.
