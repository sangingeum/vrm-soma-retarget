# MotionBricks demo clip generator

Generates SOMA clips with the public MotionBricks SOMA ONNX model and converts them into the
keyframe JSON of [`tools/visual-clip-generator`](../visual-clip-generator/README.md) — the
same format as `source-clip-demo.json`: per-frame rest-normalised SOMA rotations (axis-angle
degrees in the SOMA rest-world frame) and a root offset from the SOMA hips rest position.

The model is not part of this repository. Download it from the MotionBricks release/checkpoint
(the manifest is `assets/onnx/soma/soma_n1.json`, ONNX SHA-256
`856419dc72aeb14e591eebf4dd0ea05734a2506ddb00bcd39dd6dac2ad60f4fb`) and point `--model` at it.

```sh
uv run --with onnxruntime --with numpy python tools/motionbricks-demo/generate.py \
    --model path/to/mmm_v6_soma_fp32.onnx --out tools/visual-clip-generator/demo-clips
```

Options: `--clip pose_puppet|moving_chair|parkour|all` (default all), `--tokens 8,9,...`
(allowed token counts, default 8..14), `--poses` (print the authored target-pose table and
exit), `--out <dir>` (default `tools/visual-clip-generator/demo-clips`).

The script does three things:

1. **Authors the target poses** (`pose_table()`): rest-normalised rotations on SOMA joints
   plus a root placement. Grounded poses solve the root height from the skeleton's forward
   kinematics so the lowest foot joint keeps its rest height. Poses: `stand`, `sit` (chair),
   `duck`, `vault`, `lying`, `one_leg`, plus the moved chair `sit_moved` (yaw 25 deg, +0.85 m).
2. **Drives the ONNX model** exactly as the MotionBricks SOMA engine (`motionbricks/model/
   soma/kernels.py`) conditions it: 4 context poses (from the previous generation's last 4
   frames when chained) + 1 target pose, the heading-aligned root and pose features, the
   `has_*` masks of `write_motionbricks_conditions_kernel`, allowed token counts 8..14. The
   output is trimmed by the 3 boundary frames per end, decoded from the 6D global rotations
   with forward kinematics on the SOMA rest offsets, and corrected at both endpoints to the
   last context pose and the target pose exactly as the engine does.
3. **Converts the frames to keyframe JSON**: `Delta(j) = R(j) O(j)^T` (O = SOMA rest world
   orientations), `N(j) = Delta(parent)^T Delta(j)`, axis-angle in degrees; `rootOffset =
   P(Hips) - P_rest(Hips)`. Readback is measured against the decoded frames (`measure_conversion`).

Clips (`--out` directory): `pose_puppet.json` (stand -> lying -> one-leg stand),
`moving_chair.json` (stand -> chair A -> stand -> chair B, 0.85 m sideways and yawed 25 deg),
`parkour.json` (stand -> duck -> vault -> sit). Results, generation parameters and licence
notes: `docs/validation/motionbricks-demos.md`.
