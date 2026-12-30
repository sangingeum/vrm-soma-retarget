# Design

> Status: design document for v0.1. This is the document an implementation builds from; it is
> meant to be read top to bottom before writing code, and to be edited when the code teaches us
> something the document got wrong. For the current consumer-facing release documentation, see
> [`docs/ARCHITECTURE.md`](ARCHITECTURE.md), [`docs/API.md`](API.md),
> [`docs/API-REFERENCE.md`](API-REFERENCE.md), and [`docs/TROUBLESHOOTING.md`](TROUBLESHOOTING.md).
>
> Implementation status: Phase 1 and Phase 2 (section 5.1-5.2) are implemented in
> `src/VrmSomaRetarget` and tested in `tests/VrmSomaRetarget.Tests`. One point of this document
> is superseded by `docs/MATH.md` where the code follows it: the VRMA exporter leaves eye bones
> out of the exported node hierarchy because the format forbids them in `humanBones` and in
> animation channels. The rotation transfer of section 4.4 is the world-delta / rest-normalized
> form of MATH section 5.4. The missing-`upperChest` rule of section 3.3 is as written here
> (VRM `chest` carries SOMA `Chest`; SOMA `Spine2` is the folded joint; MATH section 6.3 step 3).

## 1. Charter

**Mission.** A small, well-tested, engine-independent library that moves humanoid poses and
animations between VRM 1.0 avatars and the NVIDIA SOMA 30-joint motion representation — and
between any two humanoid rigs that can be described in one canonical humanoid model.

**What it is.**

- A **canonical humanoid model**: shared joint semantics, hierarchy, rest pose and transform
  conventions. It is *not* one fixed skeleton — it is the vocabulary and the conventions that
  let two different skeletons be compared and converted.
- **Adapters** that read a rig into that model (VRM 1.0 from a `.vrm`/`.glb` file; SOMA from its
  30-joint pose layout) and write poses back out.
- A **retarget core** that transfers rotations between rigs of different proportions and rest
  poses, compensates for proportion, carries root motion, and reconstructs joints a rig does
  not have.
- A **validation** layer that quantifies every conversion — round-trip regression metrics
  (reconstruction error, joint position error, bone length, contact, round-trip consistency)
  and source-relative metrics that compare the target against the source (segment direction,
  planted foot, sole height, hand position) — instead of asserting that two poses are
  "the same".
- A **VRMA exporter** that writes a retargeted pose or clip as a VRM Animation (`.vrma`) file
  any VRM 1.0 runtime can play.

**What it is not.**

- Not a generative motion model. It moves motion between representations; it does not create it.
- Not a Unity package (v0.1). The core is plain C# targeting `netstandard2.1` and `net10.0`
  with `System.Numerics`; a Unity adapter is a later phase and a separate package.
- Not a converter for every rig on earth. A conversion is *quantified*, not exact: SOMA has no
  finger chains and VRM rigs carry extra bones, so some information is intentionally lost and
  the loss is reported as a number.
- Not a bundler of third-party model weights or datasets. No checkpoints and no third-party sample
  motions are shipped in this repository; the two small derived producer slices used by the
  tests (`fixtures/producers/`) carry their own provenance and licence notes and the repository
  holds no model weights.

**v0.1 scope** (see §5 for the build order):

1. The canonical humanoid model and the VRM ↔ SOMA mapping table.
2. `VrmAdapter` (reads VRM 1.0 humanoid bone map and rest pose straight from the glTF JSON) and
   `SomaAdapter` (the 30-joint layout, positions + 6D rotations in and out).
3. `RetargetCore`: VRM → SOMA and SOMA → VRM pose conversion with rest-pose normalization and
   proportion compensation.
4. A round-trip test on at least two VRM characters of different proportions, and a `.vrma`
   export of the retargeted pose.
5. The validation metrics of §4.5, wired into the test suite as pass bars.

**Non-goals for v0.1.** Two-bone IK and contact preservation (Phase 3; the opt-in two-bone leg IK
and foot-contact solve landed ahead of Phase 3 — [foot-contact.md](validation/foot-contact.md) —
hand contact preservation stays out), animation-sequence
retargeting beyond a single clip (Phase 3), automatic bone mapping for arbitrary rigs (the VRM
humanoid map is the mapping; a manual override table is Phase 3), Mixamo/BVH/Unity Humanoid
adapters, a Unity package, and any facial expression or finger animation beyond what the
mapping table in §3.3 states.

**Licence.** Apache-2.0 (see `LICENSE`). Code contributions are accepted under the same licence.
The Apache-2.0 patent grant is the reason it was chosen over MIT: this library will be used by
commercial games and tooling, and an explicit patent grant removes a question.

**Contribution stance.** Any contribution is welcome — bug reports, a test character with
different proportions, a wrong retarget with numbers, documentation fixes, code. The repository
will ship issue and pull-request templates and a short list of good first issues; see
`CONTRIBUTING.md` and §5.6 for what is still to be added.

## 2. Ecosystem and licences

Everything this project builds on, and what each piece allows. Licences were checked against
the upstream repositories and documentation at the time of writing; re-check before vendoring
anything.

| Project | What it is | Licence | What we take from it |
| --- | --- | --- | --- |
| [UniVRM](https://github.com/vrm-c/UniVRM) | The reference VRM 1.0 / glTF implementation for Unity (C#) | MIT | The VRM 1.0 humanoid bone vocabulary, the VRM 0.x → 1.0 migration rules (the thumb-chain rename and the 180-degree Y rotation) and the `.vrma` format definition; read as a specification, not linked |
| [VRM specification](https://github.com/vrm-c/vrm-specification) (`VRMC_vrm` 1.0, `VRMC_vrm_animation` 1.0, VRM 0.x) | The normative JSON schema and prose for the 0.x and 1.0 humanoid maps and VRM Animation | no separate licence file in the repository; cited as the normative specification | The bone names, parent rules, T-pose requirement, the VRM 0.x rules (faces -Z, no local rotation or scale for bones) and the minimal `.vrma` structure in §4.2 |
| UniHumanoid / `HumanPoseTransfer` (part of the UniVRM distribution) | Unity-side humanoid mapping and pose transfer helpers | MIT | Prior art for pose transfer; not used by the core (Unity dependency) |
| [NVIDIA SOMA Retargeter](https://github.com/nvidia/soma-retargeter) | SOMA-skeleton BVH → humanoid **robot** CSV (Unitree G1/H2, Booster T1, AGIBot) | Apache-2.0 code; bundled motions under the NVIDIA Sample Data Evaluation License | Direction reference only: it goes SOMA → robot, not SOMA ↔ VRM. Its contact/IK ideas inform Phase 3 |
| [NVlabs/SOMA-X](https://github.com/NVlabs/SOMA-X) | Parametric human body model with the canonical SOMA skeleton (78 public joints, 30-joint motion subset) | Apache-2.0; optional identity backends (SMPL, MANO, MHR, Anny) keep their own licences and are user-supplied | The SOMA joint names, hierarchy and conventions (Y-up, +Z forward, right-handed, metres output, centimetres native) cited in §3.2–§3.3 |
| [MotionBricks](https://github.com/NVlabs/motionbricks) / [nvidia/MotionBricks](https://huggingface.co/nvidia/MotionBricks) | Pose-conditioned motion generation on the 30-joint SOMA skeleton | Code Apache-2.0; **weights under the NVIDIA Open Model Agreement**; bundled BONES sample motions under the NVIDIA Sample Data Evaluation License | The 30-joint list, the pose representation (joint positions + 6D rotations, SOMA model space) and the `pred_global_motions` decode rules (366-value layout, 3-frame boundary trim, endpoint correction, contact clamp) |
| [Kimodo](https://github.com/nv-tlabs/kimodo) | Text/constraint-conditioned motion generation on the SOMA 77/30-joint skeleton | Apache-2.0 | The standard T-pose rest reference (`somaskel77_standard_tpose.bvh` and `standard_t_pose_global_offsets_rots.p`, commit `e1c219c`), the relaxed-hands template (`relaxed_hands_rest_pose.npy`, commit `e1c219c`, SHA-256 `64a3828e0d1ef1f1de8228c74eba8040c0810d898169f1892d8997a213b2b64c`; Apache-2.0 confirmed for all repository files including skeleton assets in nv-tlabs/kimodo#55), the NPZ key layout, the `global_rot_mats` T-pose-relative convention and the `to_SOMASkeleton77` / `from_SOMASkeleton77` rules. No code vendored |
| [saori-eth/vrm-mixamo-retargeter](https://github.com/saori-eth/vrm-mixamo-retargeter) | Three.js library retargeting Mixamo FBX animations to VRM avatars | MIT | Prior art for the bone-map + height-scaling approach in JavaScript; not a dependency |
| Humanis default (`humanis-default.vrm`) — home-made | VRM 1.0 character, 54 humanoid bones, 1.70343 m, T-pose, faces +Z | CC0 1.0 | Test fixture (see §5.4) |
| Humanis Wick (`humanis-wick.vrm`) — home-made | VRM 1.0 character, 21 humanoid bones, 1.420 m, deliberately short-legged and large-headed | CC0 1.0 | Test fixture — the sparse short rig (see §5.4) |
| Seed-san (`Seed-san.vrm`) — VRM specification sample | VRM 1.0 character, 51 humanoid bones, 1.58014 m, T-pose, faces +Z | VRM Public License 1.0 (credit: VirtualCast, Inc.) | Test fixture (see §5.4) |
| VRM1_Constraint_Twist_Sample (`VRM1_Constraint_Twist_Sample.vrm`) — VRM specification sample | VRM 1.0 character, 54 humanoid bones, 1.61542 m, T-pose, faces +Z | VRM Public License 1.0, (c) 2022 pixiv Inc. | Test fixture (see §5.4) |
| VRoid Studio beta samples (`Sendagaya_Shibu.vrm`, `Sendagaya_Shino.vrm`, `Sakurada_Fumiriya.vrm`) | VRM 0.x characters, 54 humanoid bones each, 1.61596 m / 1.64522 m / 1.9214 m, T-pose, faces -Z in the file | CC0 1.0 | Test fixtures (see §5.4) |

**What the SOMA-X licence allows.** SOMA-X is Apache-2.0, including the skeleton definition and
the joint naming. We do not copy SOMA-X code or assets; we restate the joint names,
conventions and the 30-joint rest reference as data in our own adapter, with a citation. The
optional identity backends (SMPL, MANO) are not redistributed by SOMA-X and are not used here.

**What the Kimodo licence allows.** Kimodo is Apache-2.0 (confirmed for all repository files,
skeleton assets included, in nv-tlabs/kimodo#55). We carry the 30-joint subset of its standard
T-pose skeleton asset in `SomaAdapter`, plus the 77-joint standard T-pose offsets and
`relaxed_hands_rest_pose.npy` template in `Soma77Adapter` (and verbatim under `fixtures/producers/`),
restated as data with the source commit and SHA-256 recorded in MATH-EVIDENCE §1, Appendix A and
`fixtures/producers/README.md`; no Kimodo code and none of its demo motions are vendored here.

**What another VRM of a different shape could be.** The fixture set spans 1.42 m to 1.92 m across
both VRM versions: the home-made pair covers a synthetic sparse rig and a deliberately
short-legged, large-headed proportion, the public files cover VRoid-style proportions. A
contributed public character of a genuinely different *shape* (long-limbed, child-proportioned)
is still welcome; the repository should say so and invite one.

## 3. The canonical humanoid model

The canonical model is the union of the semantics VRM 1.0 and SOMA both use, expressed as data:
a list of joint definitions (semantic, parent, rest position, rest rotation) plus a pose
(local rotations, root translation, optional joint positions). It is a *description* of a
skeleton, not a skeleton: any rig that can be described this way can be retargeted to any
other.

### 3.1 Types

```csharp
// The union of VRM 1.0 humanoid bones and the SOMA 30-joint semantics.
public enum HumanoidJoint
{
    Hips, Spine, Chest, UpperChest, Neck, Head, Jaw, LeftEye, RightEye,
    LeftShoulder, LeftUpperArm, LeftLowerArm, LeftHand,
    RightShoulder, RightUpperArm, RightLowerArm, RightHand,
    LeftUpperLeg, LeftLowerLeg, LeftFoot, LeftToes,
    RightUpperLeg, RightLowerLeg, RightFoot, RightToes,
    // Fingers (VRM 1.0 vocabulary; SOMA has end markers only)
    LeftThumbMetacarpal, LeftThumbProximal, LeftThumbDistal,
    LeftIndexProximal, LeftIndexIntermediate, LeftIndexDistal,
    LeftMiddleProximal, LeftMiddleIntermediate, LeftMiddleDistal,
    LeftRingProximal, LeftRingIntermediate, LeftRingDistal,
    LeftLittleProximal, LeftLittleIntermediate, LeftLittleDistal,
    RightThumbMetacarpal, RightThumbProximal, RightThumbDistal,
    RightIndexProximal, RightIndexIntermediate, RightIndexDistal,
    RightMiddleProximal, RightMiddleIntermediate, RightMiddleDistal,
    RightRingProximal, RightRingIntermediate, RightRingDistal,
    RightLittleProximal, RightLittleIntermediate, RightLittleDistal,
    // SOMA-only semantics that have no VRM 1.0 bone
    Neck1, Neck2,
    LeftHandThumbEnd, LeftHandMiddleEnd, RightHandThumbEnd, RightHandMiddleEnd,
}

public readonly record struct JointDefinition(
    HumanoidJoint Semantic,
    int ParentIndex,            // -1 for the root (Hips)
    Vector3 RestPosition,       // local to parent, metres
    Quaternion RestRotation);   // local to parent, unit

public sealed class SkeletonDefinition
{
    public string Name { get; init; }
    public IReadOnlyList<JointDefinition> Joints { get; init; }
    public int RootIndex { get; init; }          // index of Hips
    public float Height { get; init; }           // rest-pose height, metres (informative)
}

public sealed class Pose
{
    public Quaternion[] LocalRotations { get; init; }   // per joint, relative to parent
    public Vector3 RootTranslation { get; init; }       // model space, metres
    public Vector3[]? JointPositions { get; init; }     // optional, model space, metres
}
```

`SkeletonDefinition` is the static description; `Pose` is the per-frame data. A `Skeleton` is a
`SkeletonDefinition` plus the forward-kinematics helpers that turn a `Pose` into world joint
transforms and joint positions. Invariants: `Joints` is ordered parents-before-children;
`Joints[RootIndex].Semantic == Hips` and its parent is -1; every other `ParentIndex` is less
than the joint's own index; semantics are unique.

### 3.2 Coordinate and unit conventions

- **glTF / VRM 1.0**: right-handed, +Y up, +Z forward, metres. A VRM 1.0 model faces +Z; the
  humanoid bones are in a T-pose at rest (VRM 1.0 requires it).
- **glTF / VRM 0.x**: right-handed, +Y up, metres, but the model faces **-Z**, the bones carry
  no local rotation and no scale, and the model is placed at the origin (VRM 0.x specification,
  "VRM rules"). The adapter converts a VRM 0.x rig into the canonical VRM 1.0 frame with a
  180-degree rotation about Y on the rest world transforms (`P' = R P`, `O' = R O`,
  `R = Ry(180)`; the VRM 1.0 migration's Y-axis 180-degree rotation). Because `R` is a
  rotation, every non-root canonical local transform is unchanged and only the Hips rest
  transform carries `R`. The VRM 0.x thumb chain names `ThumbProximal`, `ThumbIntermediate`,
  `ThumbDistal` map onto the VRM 1.0 `ThumbMetacarpal`, `ThumbProximal`, `ThumbDistal`.
- **SOMA**: right-handed, +Y up, +Z forward, metres in the motion representation (the SOMA-X
  rig itself is authored in centimetres and converts to metres on output). The 30-joint motion
  layout is a subset of SOMA-X's 78-joint skeleton.
- **The canonical model uses glTF conventions**: right-handed, +Y up, +Z forward, metres.
  SOMA poses therefore need no axis swap — only a unit check (metres, not centimetres) and a
  forward-axis check (SOMA +Z forward, same as VRM).
- **Handedness and axis check.** The adapters assert handedness by a determinant test on the
  rest rotations (all +1) and by a forward test: the toe joint must sit at a greater +Z than
  the ankle on both rigs. A rig that fails either is refused with a named diagnostic rather
  than silently mirrored.
- **Rotations** are unit quaternions in `System.Numerics` order (x, y, z, w). SOMA 6D
  rotations are the first two columns of the joint's rotation matrix in SOMA model space
  (row-major, column 0 then column 1); the conversion is Gram-Schmidt orthonormalization
  followed by a matrix-to-quaternion conversion.

### 3.3 The VRM ↔ SOMA mapping table

Every SOMA joint (30) mapped to a VRM 1.0 humanoid bone. "VRM bone" is the `humanBones` key in
`VRMC_vrm.humanoid`; "SOMA joint" is the name in the 30-joint motion layout. Where the two
skeletons disagree in structure, the mapping choice and the interpolation rule are stated.

| # | SOMA joint | VRM 1.0 bone | Note |
| --- | --- | --- | --- |
| 0 | Hips | `hips` | Root on both sides. VRM `hips` is the only bone allowed a translation channel in `.vrma` |
| 1 | Spine1 | `spine` | SOMA's first spine joint maps to VRM `spine` |
| 2 | Spine2 | `chest` | SOMA's second spine joint maps to VRM `chest` |
| 3 | Chest | `upperChest` | SOMA's `Chest` maps to VRM `upperChest`; if the VRM has no `upperChest`, `chest` carries the SOMA `Chest` delta and SOMA `Spine2` is folded into its local rotation (see below) |
| 4 | Neck1 | `neck` | SOMA's first neck joint maps to VRM `neck` |
| 5 | Neck2 | (interpolated) | No VRM bone. Half-rotation between `neck` and `head` (see below) |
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

**What is absent on each side, and the rule.**

- **Fingers.** SOMA's 30-joint layout has no finger chains: `LeftHandThumbEnd` and
  `LeftHandMiddleEnd` are end markers, not articulated joints. They map to the VRM distal
  bones (`leftThumbDistal`, `leftMiddleDistal`) so the hand's overall orientation is carried.
  The end-marker rotation is the finger's whole curl relative to the hand: on a VRM target the
  transfer spreads it evenly over the finger chain — the thumb end marker over
  `thumbMetacarpal`, `thumbProximal` and `thumbDistal`; the middle end marker over the three
  joints of each of the four chains (index, middle, ring and little), because the 30-joint
  layout carries one finger curl per hand. The distal bone keeps the end-marker world delta
  exactly and the proximal and intermediate bones bend by an equal share. A VRM with no finger
  bones simply drops these two joints per hand. When a clip runs through the **SOMA-77 expansion**
  (`Soma77Adapter.Expand` / `ExpandClip`, following Kimodo's `to_SOMASkeleton77` template-fill rule
  with `relaxed_hands_rest_pose.npy`), or comes natively from a 77-joint Kimodo NPZ
  (`KimodoNpzResult.Clip77`), all 30 articulated VRM finger bones map directly onto the 77-joint
  finger chains (`Thumb1..3` → `ThumbMetacarpal/Proximal/Distal`, `Index/Middle/Ring/Pinky 2..4`
  → `Proximal/Intermediate/Distal`, with palm metacarpals `Index1/Middle1/Ring1/Pinky1` absorbed
  via 77-tree world deltas) using the 77-joint standard T-pose rest; `RetargetCore` skips
  end-marker curl distribution whenever the source carries articulated finger joints directly.
  `LeftToeEnd` and `RightToeEnd` carry identity local rotations in the template and Kimodo exports
  and have no VRM 1.0 bone, so `LeftToeBase` / `RightToeBase` continue to drive `leftToes` / `rightToes`.
- **Spine chain.** SOMA has three torso joints above Hips (`Spine1`, `Spine2`, `Chest`); VRM
  has `spine`, `chest`, `upperChest` (the last two optional). The mapping is positional: first →
  first, second → second, third → third. If the VRM has no `upperChest`, its `chest` is the
  ribcage and carries the SOMA `Chest` rotation (`Δ(chest) = Δ_s(Chest)`); SOMA `Spine2` is then
  the approximated joint and its rotation is composed into the VRM `chest`'s local rotation
  (`N_v(chest) = N_s(Spine2) · N_s(Chest)`). If it has no `chest` either, the torso joints
  above SOMA `Spine1` have no VRM bone and are reported as folded. Nothing is dropped.
- **Neck chain.** SOMA has `Neck1`, `Neck2`, `Head`; VRM has `neck`, `head` (`neck` optional).
  `Neck1` → `neck`, `Head` → `head`. `Neck2` has no VRM bone: converting VRM → SOMA splits the
  head's local rotation in half, `Neck2 = slerp(I, R_head, 0.5)` and `Head = slerp(I, R_head,
  0.5)` (their product is `R_head`); converting SOMA → VRM composes `head = Neck2 · Head` and
  `neck = Neck1`. If the VRM has no `neck`, the whole neck bend composes into `head`
  (`head = Neck1 · Neck2 · Head`). This is the "half-rotation between Neck1 and Head" rule and
  it round-trips exactly.
- **Face.** SOMA has `Jaw`, `LeftEye`, `RightEye`; VRM has `jaw`, `leftEye`, `rightEye` as
  optional bones. They are mapped one-to-one and dropped with a diagnostic when the VRM lacks
  them. `.vrma` does not animate eye bones (gaze is LookAt), so the exporter writes them as
  rest rotations.
- **Toes.** `LeftToeBase`/`RightToeBase` ↔ `leftToes`/`rightToes`; optional on VRM, required
  for SOMA's foot-contact features. A VRM without toes reports the contact joints as absent.
- **VRM-only bones** (the 26 finger bones that have no SOMA counterpart — everything except
  the four distal bones mapped to the end markers — and any non-humanoid bones) have no joint
  of their own in SOMA. On a SOMA → VRM transfer the 26 finger bones of the chains (every finger
  bone except the four mapped distals) take the curl distributed from the end markers (above);
  with a VRM source, or with no end marker to read, they keep their rest rotation. Non-humanoid
  bones are never touched.

## 4. The components

Six components, each a separate C# namespace in one library assembly. The dependency direction
is one-way: `Skeleton` and the canonical model at the bottom, adapters on top of it, the
retarget core on top of the adapters, validation and export on top of the core.

### 4.1 `Skeleton` — the canonical model

- `SkeletonDefinition` (§3.1) is the immutable description: joint semantics, parent indices,
  rest positions and rotations local to each joint's parent.
- `Skeleton` wraps a definition with forward kinematics: `WorldTransforms(Pose) -> Matrix4x4[]`,
  `JointPositions(Pose) -> Vector3[]`, `LocalFromWorld(...)`, and the inverse rest transform
  `RestWorldRotation(joint)` used by the retarget core.
- It also answers the structural questions the core needs: `Has(HumanoidJoint)`, `IndexOf`,
  `AncestorsOf(joint)`, `BoneLength(parent, child)` and `LimbLengthRatio(other, joint)`.
- Nothing in `Skeleton` knows about VRM or SOMA. It is the only type the retarget core sees.

### 4.2 `VrmAdapter` — reading VRM 1.0 and VRM 0.x from the glTF JSON

No Unity, no UniVRM: a VRM file is a glTF 2.0 binary (`.vrm`/`.glb`) whose JSON chunk carries
`extensions.VRMC_vrm.humanoid.humanBones` (VRM 1.0, an object map) or
`extensions.VRM.humanoid.humanBones` (VRM 0.x, an array of `{ bone, node }`). The adapter:

1. Parses the GLB container (12-byte header, JSON chunk, BIN chunk) and reads the JSON chunk.
2. Detects the version: `VRMC_vrm` (VRM 1.0) takes precedence, then `VRM` (VRM 0.x); a file
   with neither is refused with a named diagnostic that names both extensions.
3. Reads the humanoid bone map into `(bone name, node index)` entries. VRM 1.0 names parse as
   they are; VRM 0.x names map onto the VRM 1.0 vocabulary — the thumb chain is
   `leftThumbProximal` → `LeftThumbMetacarpal`, `leftThumbIntermediate` → `LeftThumbProximal`,
   `leftThumbDistal` → `LeftThumbDistal` (right likewise), which is the UniVRM migration's
   mapping; every other bone name is shared.
4. For each mapped node, reads its TRS (`translation`, `rotation`, `scale`; defaults identity)
   and walks the node's parent chain to compute the **world rest transform** of every humanoid
   bone. A node's `matrix` is read in its column-major storage order directly (glTF column-major
   and `System.Numerics.Matrix4x4` row-major row-vector coincide, so the 16 values are not
   transposed) and decomposed to TRS when possible; non-uniform or non-unit scale on
   non-humanoid intermediate nodes is composed as-is. The rest pose is the file's bind pose; both
   VRM versions require it to be a T-pose. A rest pose that is not a T-pose is normalised: when a
   limb segment (upper arm, forearm, thigh or shin) rests more than 10° from the canonical T-pose
   direction (arms horizontal out, legs down), the adapter turns only that joint's rest local
   rotation by the world rotation that brings the segment onto the T-pose direction — the offsets
   are unchanged — and reports a `VRM_REST_POSE_NORMALIZED` warning naming the joint and the
   measured angle (MATH §5.4). The shoulder, spine, neck and foot rest directions differ
   anatomically and are not corrected.
   For VRM 0.x the rest world transforms are rotated by `R = Ry(180)` into the VRM 1.0 frame
   (`P' = R P`, `O' = R O`): the model faces -Z in VRM 0.x and +Z in VRM 1.0, and because `R`
   is a rotation the non-root canonical local transforms are unchanged.
5. Builds a `SkeletonDefinition` in canonical `HumanoidJoint` terms: the parent of each joint is
   the nearest humanoid ancestor in the node chain (non-humanoid nodes between humanoid bones
   are skipped, as the VRM specification allows), and the rest position/rotation are the world
   rest transform of the node (the yawed one for VRM 0.x).
6. Validates: required bones present (`hips`, `spine`, `head`, both arm and leg chains), scale
   components positive, handedness and forward-axis check (§3.2). For VRM 0.x the two rules
   "no local rotation for bone" and "no scale for bone" are checked and reported as warnings.
   Failures are named diagnostics, not exceptions. Malformed JSON shapes (a non-object root,
   wrong property types in nodes, humanoid maps, transform arrays, accessors or animation
   channels, and non-integer node indices) produce error diagnostics rather than exceptions.
   Self-links, multiple parents and cycles in `nodes[].children` are reported, the offending
   links are ignored, and world transforms are computed iteratively so a deep or cyclic tree
   cannot overflow the stack.
7. Reads the meta block into the canonical metadata: VRM 0.x `meta.title`, `author`,
   `licenseName`, `otherLicenseUrl` and VRM 1.0 `meta.name`, `authors`, `licenseUrl`.

**Minimal `.vrma` (VRM Animation 1.0).** A `.vrma` is a glTF 2.0 file with no mesh: a node
hierarchy in the VRM T-pose, an `animations[0]` with rotation channels for the humanoid bones
(and a translation channel for `hips` only), and the root-level extension
`VRMC_vrm_animation` with `specVersion: "1.0"` and `humanoid.humanBones` mapping each bone name
to its node index. The specification's rules the exporter must honour: no scale channels on
humanoid bones, no translation channels on bones other than `hips`, eye bones carry no
animation (gaze is `lookAt`), and 30 fps is the recommended sampling rate. The adapter's
reader is the inverse of this: it reads a `.vrma` into a `Pose` on the canonical skeleton.
Reading is general, not only the exporter's own shape: a channel value is a node-local
transform relative to the node's parent in the file, and that parent need not be a humanoid
bone, so each sample is composed through the full node chain to world transforms and then
converted to the canonical locals `A(b) = W(parent)^T W(b)` and the model-space hips
translation (a joint whose node sits directly under its humanoid parent's node keeps the
sampled value as is). All channels are sampled on one common time base, the sorted union of
their key times; `LINEAR`, `STEP` and `CUBICSPLINE` (value/tangent triplets) are supported,
and any other interpolation is rejected with the error diagnostic
`VRMA_UNSUPPORTED_INTERPOLATION`.

### 4.3 `SomaAdapter` — the 30-joint layout

The SOMA motion representation is a fixed 30-joint list (the order is part of the format):

```
Hips, Spine1, Spine2, Chest, Neck1, Neck2, Head, Jaw, LeftEye, RightEye,
LeftShoulder, LeftArm, LeftForeArm, LeftHand, LeftHandThumbEnd, LeftHandMiddleEnd,
RightShoulder, RightArm, RightForeArm, RightHand, RightHandThumbEnd, RightHandMiddleEnd,
LeftLeg, LeftShin, LeftFoot, LeftToeBase, RightLeg, RightShin, RightFoot, RightToeBase
```

- **In**: joint positions (30 × 3, metres, SOMA model space) and 6D rotations (30 × 6, the
  first two columns of each joint's rotation matrix in SOMA model space). The adapter
  orthonormalizes each 6D rotation to a quaternion and converts the model-space rotations to
  local rotations on the SOMA `SkeletonDefinition`. Two explicit options keep both conventions
documented:
  - `SomaRestReference` selects the rest pose: default `ProducerTpose` — the 30-joint subset of
    the Kimodo standard T-pose (Apache-2.0, commit `e1c219c`): hips 1.00000 m, shin tilted
    −4.72°, thigh −1.065° — or `SomaXv020` — the SOMA-X v0.2.0 `t_pose_world__v0.2.0`
    reference: hips 1.01282 m, vertical shins.
  - `SomaRotationConvention` selects how rotations are read: `Absolute` (default; SOMA-X /
    MotionBricks joint-frame world rotations `W_m`) or `TposeRelative` (Kimodo NPZ
    `global_rot_mats` world deltas `Δ`; rest = identity). Both yield the same `Δ_s` and the
    same VRM pose; non-finite input is an error diagnostic with a rest fallback, and an
    all-identity input under `Absolute` raises a `TPOSE_CONVENTION_SUSPECTED` warning.
  The hierarchy is `Hips → Spine1 → Spine2 → Chest → Neck1 → Neck2 →
  Head`, `Chest → LeftShoulder → LeftArm → LeftForeArm → LeftHand`, `Hips → LeftLeg → LeftShin
  → LeftFoot → LeftToeBase`, mirrored right; `Jaw`, `LeftEye`, `RightEye` are children of
  `Head`. Both rest references are restated as data in our own adapter (MATH-EVIDENCE Appendix A.1 and
  A.2); their bone lengths agree to 0.0084 mm except the middle-finger end markers (0.17 mm).
- **Out**: the same two arrays, written from a canonical `Pose` on the SOMA skeleton: world
  rotations (or world deltas for `TposeRelative`) to 6D columns, joint positions from forward
  kinematics.
- **Feature frame and alignment.** `SomaAdapter.EncodeFrame` writes one frame of the SOMA
  motion feature tensor (MATH E26–E30): 29 positions relative to the root ground position, the
  30 6D rotations, the global root feature `[x, y, z, cos θ, sin θ]` and the local root feature
  `[θ̇, ẋ, ż, y]`. MotionBricks expects its input with the last context pose at the origin and
  facing +X: `SomaAlignment.FromPose(lastContextPose)` computes that placement (ground position
  removed, rotation about +Y by `desired heading − heading`, root height kept; MATH E33),
  `SomaAdapter.EncodeFrame(pose, alignment, nextPose)` encodes a sequence in the aligned frame,
  and `SomaAlignment.Undo` restores the placement of a frame the model returns.
- The foot-contact joints are `LeftFoot`, `LeftToeBase`, `RightFoot`, `RightToeBase`; the
  adapter exposes them by name for the validation layer.
- The SOMA skeleton's rest pose is a selectable reference (default: the producer standard
  T-pose; SOMA-X v0.2.0 selectable); the adapter carries both as data so the retarget core's
  rest-pose normalization has a reference on both sides. The VRM fixtures' own shin tilt is
  −2.6° to −3.9° (0.0° for `humanis-wick`), so the reference choice shifts a rest-pose shin by
  up to 4.72° (MATH §3.4).

### 4.4 `RetargetCore` — transferring a pose

**Rotation transfer.** Rotations transfer in world space through each joint's rest (T-pose) world
orientation `O` and its world-space orientation delta `Δ = W_m Oᵀ` (MATH §5.2, E10–E12):

```
Δ_s(b) = W_m,s(b) · O_s(b)ᵀ
Δ_t(b) = Δ_s(b)
W_m,t(b) = Δ_s(b) · O_t(b)
A_t(b) = O_t(p)ᵀ · Δ_s(p)⁻¹ · Δ_s(b) · O_t(b)   ( = O_t(p)ᵀ · N_s(b) · O_t(b) )
```

On the SOMA side a `TposeRelative` input supplies `Δ_s` directly (Kimodo NPZ
`global_rot_mats`); an `Absolute` input supplies `W_m,s` and the adapter forms
`Δ_s = W_m,s O_sᵀ` (MATH §3.4).

`O` is a joint's rest world orientation, `W_m` its posed world orientation, `A` its local rotation
relative to the parent's posed frame (the node-local rotation of the glTF hierarchy), and
`N = O(p)ᵀ A O(b)` the rest-normalized local rotation (E6–E9). Equivalently: copy `N` from the
source joint to the mapped target joint and rebuild the target's local rotation with E8. The
transfer is expressed against **each rig's own rest orientations**, so a rest pose maps to the rest
pose and a world-space rotation applied to a source joint appears as the same world-space rotation
on the target.

The local-frame form `A_t = L_t L_s⁻¹ A_s` (the delta expressed in the bone's own rest frame) is
equal to this only when the two rigs' rest frames commute (`K δ = δ K`) and is off by tens of
degrees between VRM and SOMA (MATH §5.3); it is not used. **The order of multiplication is the
whole content of the formula.** The test suite pins the convention with a known-answer test
(MATH-EVIDENCE §12.5 T5(b)): a single root bone with source rest identity and source local rotation
`A_s = Rx(90°)` on a target whose rest is `Rz(90°)` gives `A_t = Rx(90°)·Rz(90°)` — world delta
`Rx(90°)` — not `Rz(90°)·Rx(90°)`. Quaternions are normalized; the single-pose core leaves each
quaternion's sign free. Sign continuity between consecutive clip frames is implemented by the
clip API described next (MATH §8.2).

**Clip API (`SomaClip`, `TransferClip`).** `SomaClip` is an ordered list of SOMA poses at a frame
rate, with an optional name, the source contact labels per frame, named phases (the contact
joints a phase keeps planted) and named captures where the source carries them; its frames are
read with an explicit SOMA rotation convention and rest reference. `TransferClip` decodes each
frame with those settings, applies the single-pose transfer above, and returns the per-frame
target poses. It then walks every joint over the frames and flips `q → −q` whenever
`dot(q_t, q_{t−1}) < 0`, keeping the first frame's sign, so the clip result is sign-continuous.
The per-frame diagnostics of the decoder and the core are aggregated once per clip, keyed by
diagnostic code and joint, with the first frame they occurred on and the occurrence count. The
single-pose `RetargetCore.Transfer` is unchanged and remains the core the wrapper calls.

**T-pose vs A-pose rest.** A rig whose rest pose is not a T-pose is re-posed by the adapter before
it reaches the core (MATH §5.4): when a limb segment (upper arm, forearm, thigh, shin) rests more
than 10° from the canonical T-pose direction, the adapter turns that joint's rest local rotation
so the segment rests in the T-pose, leaves the offsets unchanged and reports a
`VRM_REST_POSE_NORMALIZED` warning with the joint and the measured angle. Shoulder, spine, neck
and foot rest directions differ anatomically and are not corrected. With the rest correspondence
`C(b)` — the world rotation that takes the target's rest bone direction to the source's — the
transfer reads `Δ_t(b) = Δ_s(b) · C(b)`, which the re-posed rest makes identical to (E10)–(E12).

**Proportion compensation.** Rotations transfer exactly; translations do not. The root
translation is scaled by the ratio of the two rigs' hip heights (`height_target / height_source`,
measured from the rest pose), and every joint position the core emits is recomputed by forward
kinematics on the target's own bone lengths — the target's limb lengths are never borrowed from
the source. A per-limb length ratio (`LimbLengthRatio`) is exposed for Phase 3 IK; v0.1 uses the
uniform height ratio for root motion only.

**Root motion.** `Hips` is the only joint whose translation is carried; its rest height is
replaced by the target's rest height, and horizontal displacement is scaled by the height
ratio. Heading is preserved (both rigs are +Z forward). A source pose with a non-finite
rotation or root translation, or a rig whose hip height is not positive and finite, yields
the target rest pose (or the normally computed rotations with the root at the target rest
position) and an error diagnostic; the reported root scale is then 0, never Infinity or NaN.

**Pose reconstruction.** After transfer, the core runs forward kinematics on the target
skeleton to produce joint positions, and (for validation) can reconstruct the source pose from
the transferred pose to measure the round-trip error.

**Missing-joint rules.** A joint present on the source but absent on the target is absorbed by
the next mapped descendant when the source joint has one — the world-delta copy hands every
descendant the posed world orientation that already contains the joint's rotation, so a
missing shoulder is reproduced exactly by the upper arm — and only a leaf joint (a jaw, a toe,
a finger end marker on a target without fingers) is dropped; a diagnostic names either case. A
joint present on the target but absent on the source keeps its rest rotation, except the VRM
finger chains, which take the curl distributed from the SOMA end markers (§3.3). The chain
joints the target cannot represent follow §3.3: `Neck2` is interpolated, and when `upperChest`
is absent the target `chest` carries the SOMA `Chest` delta while SOMA `Spine2` is folded into
the `chest` local rotation. No joint is invented beyond those rules in v0.1.

### 4.5 `Validation` — metrics, units and pass bars

Every metric is computed in metres or degrees on the canonical skeleton, and every test
asserts a bar rather than an identity.

**Within-rig regression metrics.** The first group compares a pose with its own round trip or
re-encoding on the same rig. They are **invertibility and consistency regression tests, not
evidence of retarget quality**: a SOMA pose transferred onto a rig whose rest arms hang 45°
down is off by 45° in every pose and still passes all of them with a round-trip error below
0.00001° (MATH-EVIDENCE §11.7).

| Metric | Definition | Unit | v0.1 pass bar |
| --- | --- | --- | --- |
| Pose reconstruction error | Max angle between the source joint's world rotation and the pose reconstructed after a round trip (VRM → SOMA → VRM), over the mapped joints | degrees | ≤ 1.0° |
| Joint position error | Max distance between a joint's source world position and its round-trip position, over the mapped joints | metres | ≤ 0.01 m (1 cm) |
| Bone length preservation | Max relative change of any parent→child bone length between rest and posed target | ratio | ≤ 1e-4 |
| Contact preservation | For each SOMA contact joint (foot, toe), the change in height (Y) of the joint between source and target pose when the source marks it in contact | metres | ≤ 0.01 m (v0.1: measured, reported; bar enforced in Phase 3) |
| Round-trip consistency | The above three metrics computed on the round trip, reported per joint and as a maximum | degrees / metres | same bars |
| Rest-pose identity | Retargeting a rest pose to another rig and back returns the rest pose | degrees | ≤ 1e-3° |

**Source-relative metrics.** The second group compares the target pose with the **source** pose
across rigs (MATH-EVIDENCE §11.7, measured report in
[`docs/validation/source-metrics.md`](validation/source-metrics.md)). They are the metrics that
can see a uniformly wrong retarget.

| Metric | Definition | Unit | v0.1 pass bar |
| --- | --- | --- | --- |
| Segment direction error | Angle between the source and target world direction of each arm and leg segment (upper arm → lower arm → hand, upper leg → lower leg → foot) | degrees | ≤ 6° on the seven fixtures and four clips |
| Planted-foot height error | For each planted joint-frame (clip `phases[].planted` labels, else the E31 classification of the source), the change in contact gap `y - rest_y` between source and target | metres | ≤ 5 mm with the foot-contact solve (MATH §11.8); otherwise measured and reported |
| Planted-foot drift | Largest horizontal (XZ) travel of a planted target joint from its interval's first frame | metres | ≤ 5 mm with the foot-contact solve (MATH §11.8); otherwise measured and reported |
| Lowest sole gap | Minimum over the four contact joints of `y - rest_y`, minimum and maximum over the clip | metres | measured and reported |
| Hand position relative to the body | Hand position relative to its shoulder normalised by the rig's rest shoulder-to-hand arm length; error is the distance between the source and target normalised vectors | arm lengths | measured and reported |

Metrics are reported as a `ValidationReport` (per-joint values plus the maxima) or a
`SourceRelativeReport` (per-segment values plus the maxima, planted-foot, sole and hand
figures) so a failing test prints which joint or segment failed and by how much. A non-finite
angle, position or bone-length error is recorded as `double.PositiveInfinity`, so a pose
containing NaN or infinity never passes `Passes()`.

**Foot contact solve.** `Retarget/FootContactSolver.cs` is an opt-in second pass over a
transferred clip — `TransferClip.Transfer(clip, target, ContactIkOptions)`; without options the
transfer is unchanged (MATH §11.8). It classifies contacts from the producer labels with an E31
hysteresis fallback, groups them into per-foot planted intervals, anchors the target foot where
it lands (position and FK orientation), adjusts the root height with the low-pass-filtered E32
min-gap shift, solves hip-knee-ankle analytically with the knee pole from the FK pose and an
extension clamp, and blends in and out over 3–5 frames (`ContactIkOptions.InPlace` switches the
rule and anchors to the ground frame for treadmill clips; `ContactIkOptions.FloorClamp` adds an
independent post-pass that lifts any foot whose sole plane dips below `y = 0` with an anatomy-safe
knee pole). Its validation note is
[`docs/validation/foot-contact.md`](validation/foot-contact.md) (four clips × seven fixtures, IK
off as the baseline): planted-foot drift ≤ 5 mm, height error ≤ 5 mm, leg segment direction
change ≤ 10° and added frame-to-frame jump ≤ 5°.

### 4.6 `VrmaExporter` — writing a `.vrma`

Takes a canonical `Pose` on a VRM skeleton and writes a minimal glTF 2.0 binary: one node per
humanoid bone in the VRM T-pose hierarchy, `animations[0]` with rotation channels for every
mapped bone and one translation channel for `hips`, and the `VRMC_vrm_animation` extension
with `specVersion: "1.0"` and the `humanBones` map. Eye bones are written as rest rotations;
finger bones present on the VRM are written as rest rotations unless the pose carries them.
The exporter writes one static pose, a list of poses at a given sample rate, or a `TransferClip`
result at the clip's own frame rate. The quaternions it writes are normalized and sign-continuous
across frames (§4.4): the exporter applies the same per-joint flip rule, so a pose list that
still contains sign flips is repaired on the way out. A sample whose local rotation or root
translation is not finite is refused with `ArgumentException` rather than written to the file.

### 4.7 `Producers` — MotionBricks tensors and Kimodo NPZ files

Two public SOMA motion producers write data this library can read directly; the
`VrmSomaRetarget.Producers` namespace turns either into a `SomaClip` (measured in
[`docs/validation/producers.md`](validation/producers.md)).

- **`SomaMotionBricksDecoder`** — a MotionBricks SOMA output tensor (`pred_global_motions`
  [N, 64, 366] plus `pred_num_tokens`, wrapped as `SomaMotionBricksTensor`). One row is the root
  feature `[x, y, z, cos θ, sin θ]`, 29 ground-relative positions (not used: a predicted
  feature), 30 absolute global 6D rotations, 30 velocities (not used) and four foot-contact
  confidences (`LeftFoot, LeftToeBase, RightFoot, RightToeBase`). `Decode` drops the engine's
  three boundary rows at each end (14 tokens → 56 raw rows → 50 frames), reads the root and the
  rotations as absolute `W_m` (the `DecodeLocalPoses` rule), and builds forward-kinematics
  positions on the chosen rest reference at 30 Hz. Contacts are clamped to `[0, 1]` (the engine
  rule) with one `SOMA_CONTACT_CLAMPED` warning counting the clamped values; a clamped
  confidence at or above 0.5 becomes a contact label and the clamped confidences stay on the
  result. Optional `StartGuide` / `EndGuide` poses apply the engine's endpoint correction (first
  frame = last context pose, last frame = first target pose, linear fade). Non-finite rows and a
  trim that leaves no frame are refused with an error diagnostic and no clip.
- **`KimodoNpzReader`** — a Kimodo SOMA NPZ file (`global_rot_mats` [T, J, 3, 3],
  `posed_joints` [T, J, 3], optional `foot_contacts` [T, 4] or [T, 6]). The 30 SOMA model joints
  are selected **by name** from the 77-joint `somaskel77` export layout (`KimodoSkeleton`, whose
  names and parents equal Kimodo's standard T-pose BVH) or taken in model order from an older
  30-joint file. Like Kimodo's own `from_SOMASkeleton77`, the selected joints' local rotations in
  the 77-joint tree are composed on the 30-joint tree, so the four hand end markers keep the
  collapsed-tree convention of §4.3 even though the 77-joint tree parents them to finger chains.
  The clip is built with the `TposeRelative` convention and the producer T-pose rest reference
  (`global_rot_mats` is the world delta, rest = identity), so an all-identity file decodes to the
  rest T-pose; positions are forward kinematics of the 30-joint tree. Malformed files, missing or
  wrongly shaped arrays, an unexpected joint count and non-finite values are error diagnostics
  and an invalid result, never an exception.
- **`NpzArchive` / `NpyArray`** — the `.npz` (zip of `.npy` arrays) reader both use: total,
  little-endian numeric and bool arrays, malformed archives refused with diagnostics.

## 5. Phases and the first slice

### 5.1 Phase 1 — skeleton abstraction, canonical model, adapters, mapping

1. `SkeletonDefinition`, `JointDefinition`, `HumanoidJoint`, `Pose`, `Skeleton` (FK, rest
   transforms, bone lengths).
2. `VrmAdapter`: GLB parse, `humanBones` read, world rest transforms, validation diagnostics.
3. `SomaAdapter`: 30-joint definition, 6D rotation conversion, positions in/out.
4. The mapping table of §3.3 as code (`HumanoidMapping.VrmToSoma`, `SomaToVrm`) with the
   interpolation rules.
5. Tests: a VRM fixture parses to the expected joint count and rest heights; a SOMA pose
   round-trips through 6D ↔ quaternion to ≤ 1e-4; the mapping table covers all 30 SOMA joints.

### 5.2 Phase 2 — retarget core, round trip, VRMA export (the first implementation target)

1. `RetargetCore.Transfer(sourcePose, sourceSkeleton, targetSkeleton)` for both directions
   (VRM → SOMA and SOMA → VRM), with rest-pose normalization, root motion and missing-joint
   rules.
2. `Validation` metrics and `ValidationReport`.
3. Round-trip test on **two VRM characters of different proportions**: the home-made pair
   of §5.4 (humanis-default at 1.70 m and humanis-wick at 1.42 m) and the public pair
   (Seed-san at 1.58 m and Sakurada_Fumiriya at 1.92 m): a SOMA pose → VRM A → SOMA →
   VRM B → SOMA, with the §4.5 bars, and a proportion-stress transfer between the short and
   the tall rig of each pair.
4. `VrmaExporter`: write the retargeted pose as a `.vrma` and re-read it with `VrmaReader` to
   prove the file is well-formed.

### 5.3 Phase 3 and later

- Phase 3: two-bone IK and foot/hand contact preservation, ground alignment, joint limits,
  animation-sequence retargeting (a clip of poses), manual bone-mapping override, per-limb
  proportion compensation. (Landed: the clip transfer, the foot-contact solve and the two-bone
  leg IK of MATH §11.8 with the E32 root-height filter.)
- Phase 4: a Unity package/adapter (UniVRM-based), Mixamo and BVH adapters, a Unity Editor
  visualization tool, a MotionBricks integration example (SOMA frames → `.vrma`).

### 5.4 Fixtures and the test matrix

| Fixture | What it is | Licence | Role |
| --- | --- | --- | --- |
| `humanis-default.vrm` (home-made) | VRM 1.0, 54 humanoid bones, 1.70343 m, T-pose, faces +Z | CC0 1.0 | home-made VRM A (the tall rig) |
| `humanis-wick.vrm` (home-made) | VRM 1.0, 21 humanoid bones, 1.420 m, short-legged, large-headed | CC0 1.0 | home-made VRM B (the different proportion) |
| `VRM1_Constraint_Twist_Sample.vrm` (public) | VRM 1.0, 54 humanoid bones (no jaw), 1.61542 m, T-pose, faces +Z | VRM Public License 1.0, (c) 2022 pixiv Inc. | public VRM 1.0 (the complete mapped set) |
| `Seed-san.vrm` (public) | VRM 1.0, 51 humanoid bones (no upperChest, eyes or jaw), 1.58014 m, T-pose, faces +Z | VRM Public License 1.0, credit VirtualCast, Inc. | public VRM 1.0 (sparse optional bones, the short rig) |
| `Sakurada_Fumiriya.vrm` (public) | VRM 0.x, 54 humanoid bones, 1.9214 m, T-pose, faces -Z in the file | CC0 1.0 | public VRM 0.x (the tall rig, proportion stress) |
| `Sendagaya_Shibu.vrm` (public) | VRM 0.x, 54 humanoid bones, 1.61596 m | CC0 1.0 | public VRM 0.x reader fixture |
| `Sendagaya_Shino.vrm` (public) | VRM 0.x, 54 humanoid bones, 1.64522 m | CC0 1.0 | public VRM 0.x sample |
| A SOMA rest pose + a few SOMA poses | 30 joints, positions + 6D rotations in SOMA model space | original / CC0 | The SOMA side of every test |

Every fixture lives in `fixtures/<name>/` with its VRM file, provenance record and licence, and a
measured profile `fixtures/<name>/<name>.profile.json` generated from the file by the test
project. The two
home-made humanis models and the three VRoid Studio beta samples are CC0 1.0; the two VRM 1.0
samples are redistributed under the VRM Public License 1.0 with their required credit lines
(`fixtures/README.md` lists them). The home-made pair is the project's own and covers a sparse
1.42 m proportion; the public set proves the same numbers on well-known files of both VRM
versions. A public character of a genuinely different shape is still owed as a contribution. The cross-rig
transfer matrix over every ordered pair of the seven fixtures, with the measured fixture
differences and rest-orientation variety, is in
[`docs/validation/cross-rig.md`](validation/cross-rig.md) (MATH-EVIDENCE §11.6). The SOMA
feature tensor conventions were checked against one real inference request of the public
MotionBricks SOMA ONNX model — layout, joint order, root/heading/6D conventions, positions and
contacts, with the measured differences — in
[`docs/validation/motionbricks.md`](validation/motionbricks.md) (MATH-EVIDENCE §11.0);
the check needs onnxruntime and the model download and is not part of CI. The Unity engine
visual check — one synthetic SOMA clip retargeted onto `Seed-san`, `humanis-default` and
`Sakurada_Fumiriya`, applied and rendered in Unity 6000.7.0f1 with UniVRM 0.131.4, with the joint
positions, foot contact, skinned-mesh penetration and 15 capture frames measured (re-run
2026-12-29; capture stills replaced in-tree by the MotionBricks demo GIFs) — is in
[`docs/validation/unity-visual.md`](validation/unity-visual.md); its data is produced by
[`tools/visual-clip-generator`](../tools/visual-clip-generator) and run by
[`tools/unity-visual-check`](../tools/unity-visual-check), and it is the first measurement at
Level 3 of the mathematics document §11.0 (one clip, one camera — see the note's limits).

Test matrix (v0.1):

| Test | Input | Assertion |
| --- | --- | --- |
| VRM parse (1.0 and 0.x) | each fixture (home-made and public) | bone count, height, rest positions, handedness, forward axis, metadata; VRM 0.x yaw and thumb-chain names |
| Fixture profiles | each fixture (home-made and public) | the committed profile matches a fresh measurement |
| SOMA 6D round trip | synthetic 30-joint pose | rotation error ≤ 1e-4 rad |
| Mapping coverage | mapping table | all 30 SOMA joints mapped; every VRM bone either mapped or declared VRM-only |
| Rest-pose identity | rest pose → other rig → back | ≤ 1e-3° |
| Static pose transfer | SOMA pose → every fixture (home-made and public) | joint position error ≤ 1 cm, rotation ≤ 1° |
| Round trip | SOMA → VRM A → SOMA → VRM B → SOMA (both fixture pairs) | §4.5 bars |
| Proportion stress | 1.70 m vs 1.42 m and 1.58 m vs 1.92 m | root translation scaled by hip-height ratio; bone lengths preserved |
| Cross-rig matrix | every ordered pair of the seven fixtures (42 pairs) plus the 7 self-pairs, a fixed 3-pose set per source, through VRM → SOMA tensor → VRM | world-delta rotation ≤ 1e-3°, FK consistency ≤ 1e-6 m, bone lengths ≤ 1e-5, root scale = hip-height ratio; structural diagnostics recorded (`docs/validation/cross-rig.md`) |
| Source-relative metrics | the four clips in `tools/visual-clip-generator/` × the seven fixtures; plus the 45° A-pose case | segment direction error ≤ 6° on all 28 rows; planted-foot height and drift, lowest sole gap and body-relative hand position measured and reported (`docs/validation/source-metrics.md`); the 45° A-pose case fails the 6° bar with a 45° arm error |
| MotionBricks ONNX check | public MotionBricks SOMA FP32 ONNX model, one request of 4 context + 1 target poses from `humanis-default` | not a CI test; interface, layout, joint order and conventions matched, measured differences recorded (`docs/validation/motionbricks.md`) |
| Unity visual check | one synthetic 30 fps SOMA clip on `Seed-san`, `humanis-default` and `Sakurada_Fumiriya`; Unity 6000.7.0f1 + UniVRM 0.131.4 (`tools/unity-visual-check`) | not a CI test; Unity bone positions vs the library FK ≤ 2.6e-6 m, applied-vs-exported pose ≤ 3.4e-5°, contact gap 0.00000 m on planted frames, mesh minimum −0.0161 … −0.0228 m on the root-dip frames, 15 frames rendered (`docs/validation/unity-visual.md`) |
| VRMA export | retargeted pose | file re-reads as VRM Animation 1.0 with the expected channels |
| glTF validation | the six committed `.vrma` files, Khronos glTF Validator (`tools/gltf-validate`) | 0 errors, 0 warnings (CI) |
| three-vrm playback | the six committed `.vrma` files, `@pixiv/three-vrm` 3.7.0 and `@pixiv/three-vrm-animation` 3.7.0, every frame (`tools/three-vrm-check`) | worst joint error 2.5e-6 m against the expected clip data, bar 1e-5 m (CI) |

### 5.5 Repository layout, build and CI

```
src/VrmSomaRetarget/            the library (netstandard2.1 and net10.0, System.Numerics, no Unity dependency)
  Canonical/                    HumanoidJoint, JointDefinition, SkeletonDefinition, Pose, Skeleton
tests/VrmSomaRetarget.Tests/    unit and round-trip tests
fixtures/                       the home-made and public VRM characters, provenance, licences and measured profiles
docs/                           this document
.github/workflows/ci.yml        dotnet build + dotnet test on push and pull request
```

- **.NET 10** for tests and tools (`net10.0`); the library also targets `netstandard2.1` so it
  loads in Unity's Mono backend (Unity exposes .NET Standard 2.1 up to 6.7).
  `System.Numerics` for vectors and quaternions. `System.Text.Json` is the one package
  reference, on the `netstandard2.1` target only; the `net10.0` target uses the framework copy.
- **Test framework: xUnit.** Chosen over NUnit because it is the default template for `dotnet
  new xunit`, has first-class `[Theory]`/`[MemberData]` for the per-joint and per-fixture test
  matrix above, and needs no adapter package. NUnit would work equally well; the choice is
  made once and not revisited.
- **CI**: GitHub Actions, two jobs on `ubuntu-latest`. `build-and-test` runs `dotnet restore`,
  `dotnet build -c Release` and `dotnet test -c Release` on .NET 10. `validate-exports` runs the
  Khronos glTF Validator and the three-vrm playback check on Node 22 (`npm ci` in each tool
  directory). No secrets; network is NuGet and the npm registry.

### 5.6 What the repository still needs for contributors

- `.github/ISSUE_TEMPLATE/bug_report.md` and `feature_request.md`, and
  `.github/pull_request_template.md`.
- A `good first issue` label and three to five seeded issues: "add a third test character",
  "document the SOMA 6D conversion", "add a per-joint validation report", "add a `.vrma`
  round-trip test".
- A short "good first contribution" section in `CONTRIBUTING.md` pointing at those issues.
- `fixtures/README.md` with the provenance and licence of each fixture.
