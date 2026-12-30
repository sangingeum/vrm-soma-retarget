# MotionBricks demo clip generator

Generates SOMA clips with the public MotionBricks SOMA ONNX model and converts them into the
keyframe JSON of [`tools/visual-clip-generator`](../visual-clip-generator/README.md) — the
same format as `source-clip-demo.json`: per-frame rest-normalised SOMA rotations (axis-angle
degrees in the SOMA rest-world frame) and a root offset from the SOMA hips rest position.

The model is not part of this repository. Download it from the MotionBricks release/checkpoint
(the manifest is `assets/onnx/soma/soma_n1.json`, ONNX SHA-256
`856419dc72aeb14e591eebf4dd0ea05734a2506ddb00bcd39dd6dac2ad60f4fb`) and point `--model` at it.
For the canonical ONNX + Unity reproduction runbook (exact pins, SHA-256 checks, expected clip
hashes and the `tools/onnx-repro.sh` wrapper), see
[`docs/REPRODUCIBLE-VALIDATION.md`](../../docs/REPRODUCIBLE-VALIDATION.md).

```sh
uv run --with onnxruntime --with numpy python tools/motionbricks-demo/generate.py \
    --model path/to/mmm_v6_soma_fp32.onnx --out tools/visual-clip-generator/demo-clips
```

Options: `--clip pose_puppet|moving_chair|parkour|all` (default all), `--tokens 8,9,...`
(allowed token counts, default 8..16), `--poses` (print the authored target-pose table and
exit), `--out <dir>` (default `tools/visual-clip-generator/demo-clips`).

The script does three things:

1. **Authors the target poses** (`pose_table()` and `build_targets()`): rest-normalised
   rotations on SOMA joints plus a root placement. Grounded poses solve the root height from
   the skeleton's forward kinematics so the lowest foot joint keeps its rest height. Poses:
   `stand`, `sit` (chair, hands on the thighs), `lean` (the half-way pose of sitting down and
   standing up: hips +24 deg about X, spine lean 36, hip 110, knee 110, ankle 24 - feet flat,
   hips at 0.58 m, centre of mass about 4 cm behind the heels), `duck`, `vault`, `lying`,
   `one_leg`, `sit_floor`, plus the pose_puppet transition poses `knees_up` (sitting on the floor
   with the feet flat near the hips) and `recline` (hips -50 deg, hands propping beside the hips),
   the moved chair `sit_moved` (yaw 25 deg, +0.85 m), `lean_b`
   and `stand_at_b`. A pass-through target is a window of four poses 1/30 s apart: walking
   targets take four frames of `tools/visual-clip-generator/source-clip-demo.json`, the others
   four samples of a short key-pose sequence (rest-normalised slerp between the keys) that
   starts at the anchor pose.
2. **Drives the ONNX model** exactly as the MotionBricks SOMA engine (`motionbricks/model/
   soma/kernels.py`) conditions it: 4 context poses (from the previous generation's last 4
   frames when chained) + 1 to 4 target poses (four poses pass through, one stops), the
   heading-aligned root and pose features, the `has_*` masks of
   `write_motionbricks_conditions_kernel`, allowed token counts 8..16. A step may hand over
   early (MotionBricks' "Transition Early By"): the last `early` frames of the generation are
   dropped and the next step continues from the frames that were played. The output is
   trimmed by the 3 boundary frames per end, decoded from the 6D global rotations with
   forward kinematics on the SOMA rest offsets, and corrected at both endpoints to the last
   context pose and the first target pose exactly as the engine does.
3. **Converts the frames to keyframe JSON**: `Delta(j) = R(j) O(j)^T` (O = SOMA rest world
   orientations), `N(j) = Delta(parent)^T Delta(j)`, axis-angle in degrees; `rootOffset =
   P(Hips) - P_rest(Hips)`. Readback is measured against the decoded frames (`measure_conversion`).

Clips (`--out` directory): `pose_puppet.json` (stand -> sit on the floor through the `knees_up`
stop target -> `recline` window -> lying -> `recline` window -> sit on the floor -> `knees_up` stop
target -> one-leg stand), `moving_chair.json` (stand -> lean over chair A -> sit -> stand at A ->
side-step -> stand at chair B -> lean over its seat -> sit; the chair moves 0.85 m
sideways and yaws 25 deg), `parkour.json` (the long course: walk in, duck under the bar at z 2.0, run up, vault the box
at z 5.5 with a hand on its top, land and stop near z 7; no seat). Results, generation
parameters and licence notes: `docs/validation/motionbricks-demos.md`.

The unit tests need numpy only, not the model:

```sh
uv run --with numpy python -m unittest discover -s tools/motionbricks-demo -p "test_*.py" -v
```
