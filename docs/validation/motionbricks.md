# MotionBricks SOMA ONNX inference check

Measured on 2026-12-25 against the public MotionBricks SOMA ONNX model: one real inference
request, constructed from this library's own SOMA feature tensors, compared field by field
with the layout and conventions of [docs/MATH.md](../MATH.md) §9.2, §9.3 and §12.2. This is
the answer to whether our `local_poses` / `pred_global_motions` field conventions agree with
an actual `pred_global_motions` tensor (`[N, 64, 366]`) produced by the model.

| Item | Value |
| --- | --- |
| Model repository | NVlabs/motionbricks, commit `54fc563aeaaf819a753d72cc9fdc6713989cdd43` (tag `v0.2.0`) |
| ONNX file | `motionbricks/assets/onnx/soma/mmm_v6_soma_fp32.onnx` |
| ONNX SHA-256 / size | `856419dc72aeb14e591eebf4dd0ea05734a2506ddb00bcd39dd6dac2ad60f4fb` / 757,864,273 bytes (matches the repository's Git LFS pointer) |
| Manifest | `motionbricks/assets/onnx/soma/soma_n1.json` at the same commit |
| Runtime | ONNX Runtime 1.32.0, `CPUExecutionProvider`, Python 3.13.15, NumPy 2.5.5 |
| Request | batch 1: 4 context poses + 1 target pose, masks and allowed token counts as the SOMA engine writes them (`allowed_pred_num_tokens` 8..14) |
| Output | `pred_num_tokens = 14` → 56 raw frames (the documented 24..64 range), 50 valid after the engine's 3-frame boundary trim per end; the remaining 8 of the 64 rows are unused (finite, non-zero, not motion) |
| Script | `docs/validation/motionbricks_check.py` with input `docs/validation/motionbricks_input.json` (needs onnxruntime and the model download; not part of CI) |

The script was run twice with identical output. It is deterministic for the pinned model file
and onnxruntime version.

## Reproduce

```sh
git clone https://github.com/NVlabs/motionbricks.git     # commit 54fc563aeaaf819a753d72cc9fdc6713989cdd43 (v0.2.0)
cd motionbricks
# The ONNX ships through Git LFS. Either pull it:
git lfs pull
# or export it from the Hugging Face checkpoints (tools/onnx/README.md):
#   hf download nvidia/MotionBricks --local-dir checkpoints/MotionBricks --include "soma/*"
#   uv run --locked --project tools/onnx motionbricks-onnx --model soma --checkpoints checkpoints/MotionBricks/soma
sha256sum motionbricks/assets/onnx/soma/mmm_v6_soma_fp32.onnx
#   856419dc72aeb14e591eebf4dd0ea05734a2506ddb00bcd39dd6dac2ad60f4fb

# Back in this repository:
uv run --with onnxruntime --with numpy python docs/validation/motionbricks_check.py \
    --model path/to/mmm_v6_soma_fp32.onnx \
    --input docs/validation/motionbricks_input.json \
    --checkpoint-skeleton path/to/soma/.../vqvae-.../version_0/skeleton/joints.npy
#   (--checkpoint-skeleton is optional; it adds the rest-skeleton comparison at the end)
```

Any of the two download routes yields a file with the SHA-256 above. The model weights are not
committed here (see Licence).

## The request fed

The five poses are authored on the `humanis-default.vrm` fixture (VRM 1.0, CC0 1.0) as
rest-normalized world-delta rotations (`Skeleton.PoseFromNormalizedRotations`, MATH E8),
retargeted to the SOMA-30 canonical skeleton with `RetargetCore.Transfer`, then aligned the way
the MotionBricks SOMA engine aligns its inputs (`motionbricks/model/soma/kernels.py`): the
heading of the last context pose (from the leg positions) is turned to +X and its ground
position moved to the origin. All five frames are then encoded with `SomaAdapter.EncodeFrame`
(267 `local_poses`, the 5 root values and the 4 local root values per frame). The exact
rotation pattern, swing/yaw/translation tables, alignment numbers and the resulting tensors
are in `docs/validation/motionbricks_input.json` (`pose_recipe` and `frames`).

| | context frames 0–3 | target frame 4 |
| --- | --- | --- |
| arm/leg swing (deg) | −12, −6, 0, 6 | 12 |
| hips yaw (deg) | 0 | 25 |
| root translation from rest (m) | (0, −0.02, 0.035·t) | (0.25, −0.02, 1.20) |
| heading before alignment (deg) | 0.045 | 25.045 |
| heading after alignment (deg) | 90.000 (= +X) | 115.000 |
| root xyz after alignment (m) | frame 3: (0, 0.99115, 0) | (1.18678, 0.99115, −0.26998) |

Masks: `has_global_root_values` and `has_local_poses` = `[1,1,1,1,1,0,0,0]`;
`has_local_root_values` = `[1,1,1,0,0,0,0,0]` (the derivatives are masked at the last context
and last target pose, exactly as the engine's `write_motionbricks_conditions_kernel` does);
`allowed_pred_num_tokens` = 1 for token counts 8..14 (the engine default). The unused slots 6–7
are padded with the last target pose, as the engine's token padding does. The pose set is
synthetic (a stride/arm-swing pattern on one fixture), not a real clip: this check is about
conventions, not motion quality.

## Interface and layout

All 7 inputs and both outputs have the manifest's names, shapes and dtypes: motion tensors
float32, masks and `allowed_pred_num_tokens` int32; the ONNX graph's batch dimension is dynamic
(`batch_size`). One frame of `pred_global_motions` slices as:

| Field | Offsets | Size | MATH §12.2 | Manifest / model card |
| --- | --- | ---: | --- | --- |
| root | 0..4 | 5 | root 0..4 | root position (XYZ) and heading (cos, sin) |
| joint positions | 5..91 | 87 = 29 × 3 | positions 5..91 | 29 non-root joint positions relative to the root ground position |
| 6D rotations | 92..271 | 180 = 30 × 6 | rot6d 92..271 | a 6D rotation for each of the 30 joints |
| joint velocities | 272..361 | 90 = 30 × 3 | velocities 272..361 | joint velocities |
| foot contacts | 362..365 | 4 | contacts 362..365 | left heel, left toe, right heel, right toe |
| total | | 366 | 366 | `[N, 64, 366]` |

Every offset and size matches; the script asserts the slice shapes and stops on a mismatch.

**Joint order.** The manifest's `joint_names` list is exactly the SOMA30 order of MATH §12.2:
Hips, Spine1, Spine2, Chest, Neck1, Neck2, Head, Jaw, LeftEye, RightEye, LeftShoulder, LeftArm,
LeftForeArm, LeftHand, LeftHandThumbEnd, LeftHandMiddleEnd, RightShoulder, RightArm,
RightForeArm, RightHand, RightHandThumbEnd, RightHandMiddleEnd, LeftLeg, LeftShin, LeftFoot,
LeftToeBase, RightLeg, RightShin, RightFoot, RightToeBase. The output tensor has no names, but
comparing the context token against our fed features confirms the same order joint by joint
(errors stay joint-local, no permutation; the root xyz comes back within a centimetre).

## Root feature, heading and ground convention

- **Contents: `[x, y, z, cos θ, sin θ]`** — the `Hips` position in SOMA model space, metres,
  with the **height at index 1**, then the heading. Measured heading-vector norm
  0.999999961..1.000000031 (unit to float precision). Frame 0: root
  `[-0.11378, 0.99797, -0.00009, -1.6e-7, 1.0]` → θ = atan2(sin, cos) = 90.0000°.
- **Heading definition** is MATH E3 (from the leg positions: across = RightLeg − LeftLeg,
  forward = up × across, θ = atan2(forward.x, forward.z)); facing +Z is 0°, facing +X is 90°,
  i.e. cos/sin = (0, 1) for +X. The vendor engine's default `heading_alignment = (1, 0)`
  resolves to the same θ (`atan2(1, 0) = π/2`). Measured over all 56 raw frames, the stored
  heading differs from the heading computed from the decoded leg positions by mean 1.530°,
  max 4.512° (the network predicts the heading feature; it is close to, not exactly, the
  geometric heading of its own positions).
- **Frame 0 is aligned to +X as documented**: the fed context was aligned by the engine rule
  to 90.0000°, and output frame 0 has heading 90.0000° (cos/sin `(-1.6e-7, 1.0)`). Frames 1–3
  drift (88.7536°, 87.2167°, 86.2526°, see the token section) because the first output token is
  the VQ-VAE reconstruction of the context token, not a copy.
- **Ground offset**: the 87 positions are relative to the root ground `(root.x, 0, root.z)`, not
  to the hips. Frame 0 Spine1 relative y = 1.05011 while root y = 0.99797 (≈ 0.052 above the
  hips); the positions-block y range is 0.01004..1.60582. Root height range
  0.95134..0.99797 m; root x range −0.1138..1.1896; root z range −0.2752..0.0005 (the target was
  placed 1.2 m ahead with a 25° yaw). The `Hips` has no entry in the position block; its
  position is the root feature.

## 6D rotations

1680 pairs = 56 raw frames × 30 joints:

| Check | Measured |
| --- | --- |
| `\|x\|` range | 0.999999890..1.000000367 |
| `\|y\|` range | 0.999999890..1.000000333 |
| `\|x·y\|` max | 1.508e-7 |
| `\|x×y\|` min | 1.000000 |
| pairs further than 1e-3 from unit length / orthogonal | 0 (for x, y and dot) |
| non-finite values | 0 |
| `Rotation6D.ToMatrix` guard tripped | 0 / 1680 (0.0000%): no NaN, no zero first column, no parallel columns |
| reconstructed determinant | 1.000000000..1.000000000 |

The model's 6D pairs are orthonormal to float precision and never need the guards of MATH
§12.2. Decoding them with the exact `Rotation6D.ToMatrix` rule and re-encoding:

| Round trip on the model's frames | Measured | Existing bar |
| --- | --- | --- |
| `encode(decode(frame))` 6D vs the frame's 6D (max component) | 5.36e-7 (library `SomaAdapter`); 3.64e-7 (Python mirror) | — (a component difference at the float32 floor) |
| decode → encode → decode, position | 3.59e-7 m (library); 4.44e-16 m (mirror, matrix path) | ≤ 1e-5 m (`SomaAdapter` encode/decode test) |
| decode → encode → decode, rotation | 2.5e-5° (library, float32 chain); 1.71e-6° (mirror) | ≤ 1e-3° (`SomaAdapter` 6D round-trip test) |
| degenerate diagnostics | 0 | — |

The library figures come from the repository's own `SomaAdapter.DecodeLocalPoses` → `Decode` →
`EncodeFrame` on the dumped output frames; the script's Python mirror reproduces the same
frame measurements (the FK error below is identical to the millimetre) and agrees with the
adapter's own input features to 4.3e-7 maximum component.

## Positions, bone lengths and forward kinematics

The 87-value position block holds the 29 non-root joint positions relative to the root ground.

**Bone lengths are not constant in the model's position block.** Against the SOMA rest lengths
of MATH-EVIDENCE Appendix A, over 29 bones × 56 frames: max |relative deviation| 2.565e-1 (frame 55,
LeftHandMiddleEnd), mean 3.564e-2, p95 1.400e-1; all 29 bones exceed the 1e-4 bone-length bar;
the largest spread of one bone across frames is 4.133e-2 m (RightHandMiddleEnd).

| bone (parent → child) | rest (m) | model mean (m) | max rel. deviation |
| --- | ---: | ---: | ---: |
| LeftHandMiddleEnd | 0.19031 | 0.15967 | 2.565e-1 |
| RightHandMiddleEnd | 0.19020 | 0.16732 | 2.124e-1 |
| LeftHandThumbEnd | 0.13573 | 0.12061 | 2.032e-1 |
| RightHandThumbEnd | 0.13557 | 0.12331 | 1.900e-1 |
| Jaw | 0.03131 | 0.02989 | 1.647e-1 |
| RightArm | 0.16027 | 0.15409 | 1.645e-1 |
| LeftToeBase | 0.14166 | 0.13184 | 1.644e-1 |
| RightToeBase | 0.14222 | 0.14322 | 1.367e-1 |

Local offsets in the parent's decoded rotation frame, `R_parentᵀ (P_child − P_parent)`, vary
across frames with std median 4.49 mm and max 8.40 mm (RightHandMiddleEnd); their mean differs
from our rest local offset by median 4.23 mm, max 63.68 mm (LeftHandMiddleEnd). The block is a
**network-predicted feature with a few millimetres of jitter around a skeleton close to ours**,
not a rigid forward-kinematics output.

Our decode (MATH §9.3: root position + the 30 6D rotations, FK with the rest offsets; the 87
positions are not used) then encode (§9.2):

| Measure | Value |
| --- | --- |
| FK positions vs the model's position block | mean 1.161e-2 m; max 7.943e-2 m (frame 55, LeftHandMiddleEnd) |
| `encode(decode(frame))` vs the frame slice: root xyz | 0 (identical by construction) |
| … heading cos/sin | max 0.0661 (4.106°) |
| … positions | max 7.546e-2 m |
| … 6D | max 5.36e-7 (library) / 3.64e-7 (mirror) |

| worst FK joints | max error (m) | mean error (m) |
| --- | ---: | ---: |
| LeftHandMiddleEnd | 0.07943 | 0.06196 |
| RightHandMiddleEnd | 0.06950 | 0.05010 |
| RightHandThumbEnd | 0.03988 | 0.02033 |
| LeftHandThumbEnd | 0.03892 | 0.02908 |
| LeftHand | 0.03824 | 0.01188 |
| LeftEye | 0.03737 | 0.01123 |

This is a property of the data, not a layout mismatch. The MotionBricks engine itself
reconstructs a frame from "the root position and global rotations" and ignores the 87-position
block (`motionbricks/model/soma/kernels.py`, `decode_motionbricks_output_kernel`) — the same
rule our `Decode` / `DecodeLocalPoses` implement. The four hand end-marker positions carry
finger-chain information that the 30-joint rotations do not (MATH §9.3, §10.3); the rest is the
network's position prediction.

**Rest skeleton.** The checkpoint's `skeleton/joints.npy` (novaskel30, hips-relative rest
positions) matches our rest positions with median 0.52 mm, and the 29 bone lengths agree within
0.17 mm; only the ankle/foot chain differs: LeftFoot, RightFoot, LeftToeBase, RightToeBase
43.7 mm (a 4.72° rest-offset rotation of the shin→foot segment about X, same bone length),
LeftShin / RightShin 8.9 mm, Spine2 1.8 mm, the hand middle end markers 3.2 mm. Same
proportions, different ankle rest orientation.

## Velocities

- 90 values = 30 joints × 3; finite; range −1.5881..3.8440; per-joint speed p50 0.838 m/s,
  p95 1.653, max 3.990 (LeftToeBase).
- Consistent with the model-space linear velocity of each joint in m/s, as a learned feature:
  against the forward difference `(P(t+1) − P(t)) × 30` of the world positions, the median
  absolute component difference is 0.0192 m/s (mean 0.0309, max 0.5091); speed correlation
  0.9958; the hips entry against the root forward difference differs by at most 0.0262 m/s.
  Backward difference median 0.0335, central 0.0202, ground-frame (relative positions) forward
  difference median 0.1160 — the block is close to, not exactly, a finite difference. The
  MotionBricks decoder ignores it (MATH §9.5).

## Contacts

- Four columns in the manifest order: LeftFoot, LeftToeBase, RightFoot, RightToeBase.
- Finite, continuous confidences — **not `{0, 1}`**: range −0.138314..1.047753; 146/224 values
  lie in `[0, 1]`; 0/224 are exactly 0 or 1. The raw ONNX output is unclamped; the MotionBricks
  engine clamps to `[0, 1]` in its decode kernel.

| column | min | max | mean | p50 |
| --- | ---: | ---: | ---: | ---: |
| LeftFoot | −0.0433 | 1.0478 | 0.5822 | 0.8515 |
| LeftToeBase | −0.0638 | 1.0311 | 0.6456 | 0.9745 |
| RightFoot | −0.1383 | 1.0284 | 0.3969 | 0.0630 |
| RightToeBase | −0.0050 | 1.0201 | 0.5410 | 0.7288 |

Qualitative comparison with the geometric E31 rule (rest heights h_c from our SOMA rest
positions: 0.07347, 0.02287, 0.07383, 0.02304 m; h_tol 0.02, p_tol 0.03, v_tol 0.15 m/s;
states computed from the model's own positions over all 56 raw frames, boundary frames
included):

| joint | PLANTED n / mean conf. | MOVING n / mean conf. | ELEVATED n / mean conf. | PENETRATED |
| --- | --- | --- | --- | --- |
| LeftFoot | 25 / 0.908 | 18 / 0.546 | 13 / 0.005 | 0 |
| LeftToeBase | 26 / 0.993 | 17 / 0.601 | 13 / 0.009 | 0 |
| RightFoot | 17 / 0.934 | 18 / 0.341 | 21 / 0.010 | 0 |
| RightToeBase | 17 / 0.897 | 25 / 0.599 | 14 / 0.005 | 0 |

The learned confidence is high when the E31 rule calls the joint PLANTED, near zero when
ELEVATED, and in between when MOVING. They are not interchangeable (MATH §11.2): the model's
output is a learned confidence, ours a threshold rule.

## Fed features vs the output tokens

`docs/onnx_inference.md`: the first token holds the context poses and the last token the target
poses; the raw output includes boundary frames and has no endpoint correction. Comparing the
56 raw frames with the fed features (`motionbricks_input.json`):

| output frame | root xyz max diff (m) | heading diff (deg) | positions max diff (m) | rotation max diff |
| --- | ---: | ---: | ---: | --- |
| 0 (context) | 0.0068 | +0.000 | 0.2297 | 66.18° (RightHandThumbEnd) |
| 1 (context) | 0.0017 | −1.246 | 0.1242 | 62.62° (LeftHandThumbEnd) |
| 2 (context) | 0.0055 | −2.783 | 0.0697 | 62.06° (LeftHandThumbEnd) |
| 3 (last context) | 0.0113 | −3.747 | 0.1022 | 62.94° (LeftHandThumbEnd) |
| 52 (target token) | 0.0058 | −4.421 | 0.0620 | 61.76° (LeftHandThumbEnd) |
| 53 | 0.0052 | −4.430 | 0.0603 | 62.99° (LeftHandThumbEnd) |
| 54 | 0.0050 | −4.212 | 0.0637 | 62.77° (LeftHandThumbEnd) |
| 55 (last frame) | 0.0052 | −4.034 | 0.0670 | 61.59° (LeftHandThumbEnd) |

The first and last tokens are the VQ-VAE reconstruction of the fed context and target poses:
they keep the root position within 1.1 cm and the heading within 4.5°, and reconstruct body
joints within roughly 15° and a few centimetres, with the largest errors at the hand end
markers (up to 66°) and at a toe on frame 0 (0.23 m, the synthetic stride pose). The raw ONNX
output therefore reproduces the conditioning poses only approximately; the engine's boundary
trim and endpoint correction are the steps that anchor the final motion exactly to the last
context pose and the first target pose.

## What matches and what does not

**Matches.**

- Tensor interface: 7 inputs, 2 outputs; names, shapes and dtypes as the manifest; manifest
  `joint_names` equal the SOMA30 order of MATH §12.2.
- Field layout: all five offsets/sizes (5 / 87 / 180 / 90 / 4 = 366) as MATH §12.2.
- Root feature: `[x, y, z, cos θ, sin θ]`, height at index 1, heading unit-length, defined by
  E3; +X is θ = 90° (cos 0, sin 1); frame 0 is 90.0000° after the engine's alignment.
- Position block relative to the root ground `(root.x, 0, root.z)`, not the hips.
- 6D rotations: first two columns of the model-space rotation, orthonormal to 1.5e-7,
  determinant +1, zero guard trips; our decode → encode within the existing round-trip bars.
- Contact column order; velocities finite and consistent with per-joint model-space linear
  velocity.

**Does not match, or has to be read with care.**

1. The 87-position block is not rigid forward kinematics: bone lengths vary from frame to frame
   (max 25.7% relative deviation), and our FK positions differ from the block by mean 1.16 cm,
   max 7.94 cm at the hand end markers. The block is a predicted feature; the MotionBricks
   engine ignores it as well, so our decode path is unaffected, but a consumer must not treat
   the block as a rigid skeleton.
2. Raw contacts are continuous, unclamped confidences in −0.138..1.048, not `{0, 1}`; clamp and
   calibrate before comparing with a geometric rule.
3. The raw first and last output tokens reproduce the fed context and target poses only
   approximately (root within 1.1 cm, heading within 4.5°, hand end markers up to 66°). Use
   the engine's boundary trim and endpoint correction for exact anchoring.
4. The stored heading feature differs from the heading of the decoded leg positions by mean
   1.53°, max 4.51°.
5. The model's bundled novaskel30 rest skeleton has a 4.72° ankle rest-offset difference from
   the SOMA-X v0.2.0 rest offsets (43.7 mm at the ankles/toes; bone lengths agree within
   0.17 mm). That rest skeleton is the Kimodo standard T-pose, which is the library's default
   SOMA rest reference (`SomaRestReference.ProducerTpose`, MATH §3.4); all numbers in this
   file were measured with the selectable `SomaXv020` reference and have not been re-measured
   under the new default.
6. One request, FP32, CPU, one synthetic pose set on one fixture. No claim is made about the
   mixed FP16 model, other inputs, endpoint correction, contact calibration, or the quality of
   generated motion (the three levels of MATH §11.0).

## Licence

MotionBricks code is Apache-2.0; the ONNX model and the Hugging Face checkpoints are under the
NVIDIA Open Model Agreement; the repository's sample motions are evaluation-only and were not
used here. This note carries derived measurements only, and
`docs/validation/motionbricks_input.json` holds our own adapter's input features (derived from
the CC0 `humanis-default` fixture). The script re-derives every number above from the
SHA-256-pinned model file that the reader downloads from the public repository. One small
derived tensor from that run is committed as a test fixture —
`fixtures/producers/motionbricks-pred-global-motions.npz`, the 56 used rows of
`pred_global_motions` (float32) and `pred_num_tokens`, no model weights — with the decoder and
its round-trip numbers in [producers.md](producers.md).
