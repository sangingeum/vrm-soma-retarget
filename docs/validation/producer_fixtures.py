"""Rebuild the producer test fixtures in fixtures/producers/ from their public sources.

Two fixtures are derived here; the repository commits no model weights and no full motion
sample, only these small slices:

1. motionbricks-pred-global-motions.npz -- the used rows of one real MotionBricks SOMA ONNX
   inference (pred_num_tokens = 14, 56 raw frames x 366 values, float32) plus pred_num_tokens.
   The request is the deterministic synthetic request of docs/validation/motionbricks_input.json
   used by docs/validation/motionbricks_check.py; the model is NVlabs/motionbricks v0.2.0
   (commit 54fc563), motionbricks/assets/onnx/soma/mmm_v6_soma_fp32.onnx, SHA-256
   856419dc72aeb14e591eebf4dd0ea05734a2506ddb00bcd39dd6dac2ad60f4fb (NVIDIA Open Model
   Agreement). The output is the model's own prediction, committed only as a small derived
   test tensor.

2. kimodo-somaskel77.npz -- frames 30..61 (32 frames) of the public Kimodo-generated SOMA
   motion NVlabs/ProtoMotions data/soma-kimodo-generated/output.npz (Apache-2.0 repository;
   Git LFS object sha256 6624bec7c961dde541fb6dacec48f8a6672f393f4baa09bda788237efd55b792,
   971858 bytes, commit 546d5cdea827bc06d30b3fce8be7b0f101ef20f4): posed_joints (T,77,3),
   global_rot_mats (T,77,3,3), local_rot_mats (T,77,3,3) and foot_contacts (T,4), float32
   and bool. That file is a Kimodo SOMA export on the full somaskel77 layout.

Run:

    uv run --with onnxruntime --with numpy python docs/validation/producer_fixtures.py \
        --model path/to/mmm_v6_soma_fp32.onnx \
        --input docs/validation/motionbricks_input.json \
        --kimodo-npz path/to/output.npz \
        --out-dir fixtures/producers

or pass --skip-motionbricks / --skip-kimodo to rebuild one of the two.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import sys

import numpy as np

MODEL_SHA256 = "856419dc72aeb14e591eebf4dd0ea05734a2506ddb00bcd39dd6dac2ad60f4fb"
KIMODO_SOURCE_SHA256 = "6624bec7c961dde541fb6dacec48f8a6672f393f4baa09bda788237efd55b792"
KIMODO_FIRST_FRAME = 30
KIMODO_FRAME_COUNT = 32


def sha256_file(path: str) -> str:
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for block in iter(lambda: f.read(1 << 20), b""):
            h.update(block)
    return h.hexdigest()


def build_motionbricks(model_path: str, input_path: str, out_path: str) -> None:
    import onnxruntime as ort

    digest = sha256_file(model_path)
    print("model sha256", digest)
    if digest != MODEL_SHA256:
        raise SystemExit(f"model sha256 {digest} is not the pinned {MODEL_SHA256}")

    with open(input_path, "r", encoding="utf-8") as f:
        spec = json.load(f)
    frames_in = spec["frames"]
    n_context = 4
    n_target = len(frames_in) - n_context
    slots = 8
    g_root = np.zeros((1, slots, 5), dtype=np.float32)
    l_root = np.zeros((1, slots, 4), dtype=np.float32)
    l_poses = np.zeros((1, slots, 267), dtype=np.float32)
    for s in range(slots):
        src = min(s, len(frames_in) - 1)
        g_root[0, s] = frames_in[src]["global_root_values"]
        l_root[0, s] = frames_in[src]["local_root_values"]
        l_poses[0, s] = frames_in[src]["local_poses"]
    has_global = np.zeros((1, slots), dtype=np.int32)
    has_local = np.zeros((1, slots), dtype=np.int32)
    has_poses = np.zeros((1, slots), dtype=np.int32)
    for s in range(slots):
        on = 1 if s < n_context + n_target else 0
        has_global[0, s] = on
        has_poses[0, s] = on
        has_local[0, s] = 0 if s in (n_context - 1, n_context + n_target - 1) else on
    allowed = np.zeros((1, 11), dtype=np.int32)
    for count in range(8, 15):
        allowed[0, count - 6] = 1
    inputs = {
        "global_root_values": g_root,
        "has_global_root_values": has_global,
        "local_root_values": l_root,
        "has_local_root_values": has_local,
        "local_poses": l_poses,
        "has_local_poses": has_poses,
        "allowed_pred_num_tokens": allowed,
    }
    session = ort.InferenceSession(model_path, providers=["CPUExecutionProvider"])
    outputs = dict(zip([o.name for o in session.get_outputs()], session.run(None, inputs)))
    pred = outputs["pred_global_motions"]
    tokens = int(outputs["pred_num_tokens"][0])
    raw = 4 * tokens
    used = pred[0, :raw].astype(np.float32)
    np.savez_compressed(out_path, pred_global_motions=used, pred_num_tokens=np.asarray([tokens], dtype=np.int32))
    print(f"wrote {out_path}: pred_global_motions {used.shape} float32, pred_num_tokens {tokens}")


def build_kimodo(source_path: str, out_path: str) -> None:
    digest = sha256_file(source_path)
    print("kimodo source sha256", digest)
    if digest != KIMODO_SOURCE_SHA256:
        raise SystemExit(f"source sha256 {digest} is not the pinned {KIMODO_SOURCE_SHA256}")
    with np.load(source_path, allow_pickle=False) as data:
        arrays = {name: data[name] for name in data.files}
    total = arrays["posed_joints"].shape[0]
    first, last = KIMODO_FIRST_FRAME, KIMODO_FIRST_FRAME + KIMODO_FRAME_COUNT
    if last > total:
        raise SystemExit(f"source has {total} frames, cannot slice {first}..{last - 1}")
    sliced = {name: np.ascontiguousarray(value[first:last]) for name, value in arrays.items()}
    np.savez_compressed(out_path, **sliced)
    print(f"wrote {out_path}: frames {first}..{last - 1} of {total}: "
          + ", ".join(f"{k} {v.shape} {v.dtype}" for k, v in sliced.items()))


def main() -> None:
    ap = argparse.ArgumentParser()
    ap.add_argument("--model")
    ap.add_argument("--input", default="docs/validation/motionbricks_input.json")
    ap.add_argument("--kimodo-npz")
    ap.add_argument("--out-dir", default="fixtures/producers")
    ap.add_argument("--skip-motionbricks", action="store_true")
    ap.add_argument("--skip-kimodo", action="store_true")
    args = ap.parse_args()

    if not args.skip_motionbricks:
        if not args.model:
            raise SystemExit("--model is required unless --skip-motionbricks")
        build_motionbricks(args.model, args.input, args.out_dir + "/motionbricks-pred-global-motions.npz")
    if not args.skip_kimodo:
        if not args.kimodo_npz:
            raise SystemExit("--kimodo-npz is required unless --skip-kimodo")
        build_kimodo(args.kimodo_npz, args.out_dir + "/kimodo-somaskel77.npz")
    for name in ("motionbricks-pred-global-motions.npz", "kimodo-somaskel77.npz"):
        path = args.out_dir + "/" + name
        try:
            print(name, sha256_file(path))
        except OSError:
            pass


if __name__ == "__main__":
    main()
