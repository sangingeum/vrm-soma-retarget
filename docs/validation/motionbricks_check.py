"""MotionBricks SOMA ONNX integration check (see docs/validation/motionbricks.md).

Runs the public MotionBricks SOMA FP32 ONNX model on a deterministic request built from
motionbricks_input.json (the SomaAdapter feature tensors of five poses derived from the
humanis-default fixture) and measures the output against the SOMA conventions of docs/MATH.md.

Needs onnxruntime and numpy; the ONNX model is not part of this repository or of CI.  Run:

    uv run --with onnxruntime --with numpy python docs/validation/motionbricks_check.py \
        --model path/to/mmm_v6_soma_fp32.onnx \
        [--input docs/validation/motionbricks_input.json] [--dump-frames out.json]

The output is deterministic for a given model file (SHA-256 printed) and onnxruntime version.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import sys

import numpy as np

SOMA30 = [
    "Hips", "Spine1", "Spine2", "Chest", "Neck1", "Neck2", "Head", "Jaw", "LeftEye", "RightEye",
    "LeftShoulder", "LeftArm", "LeftForeArm", "LeftHand", "LeftHandThumbEnd", "LeftHandMiddleEnd",
    "RightShoulder", "RightArm", "RightForeArm", "RightHand", "RightHandThumbEnd", "RightHandMiddleEnd",
    "LeftLeg", "LeftShin", "LeftFoot", "LeftToeBase", "RightLeg", "RightShin", "RightFoot", "RightToeBase",
]
PARENTS = [-1, 0, 1, 2, 3, 4, 5, 6, 6, 6, 3, 10, 11, 12, 13, 13, 3, 16, 17, 18, 19, 19, 0, 22, 23, 24, 0, 26, 27, 28]
CONTACT_JOINTS = [24, 25, 28, 29]
CONTACT_NAMES = ["LeftFoot", "LeftToeBase", "RightFoot", "RightToeBase"]
HEADING_RIGHT, HEADING_LEFT = 26, 22
ROOT_SIZE, POS_SIZE, ROT_SIZE, VEL_SIZE, CONTACT_SIZE = 5, 87, 180, 90, 4
FRAME_SIZE = ROOT_SIZE + POS_SIZE + ROT_SIZE + VEL_SIZE + CONTACT_SIZE  # 366

H_TOL, P_TOL, V_TOL = 0.02, 0.03, 0.15  # E31 contact tolerances, docs/MATH.md section 12.2
ZERO_LEN2 = 1e-24  # Rotation6D zero first column
PARALLEL_TOL = 1e-8  # Rotation6D cross-product guard


def fail(msg: str) -> None:
    print("FAIL: " + msg, file=sys.stderr)
    raise SystemExit(1)


def heading_rad(positions: np.ndarray) -> float:
    """Heading from the leg positions (MATH E3): 0 faces +Z, +pi/2 faces +X."""
    across = positions[HEADING_RIGHT] - positions[HEADING_LEFT]
    across = np.array([across[0], 0.0, across[2]])
    n = np.linalg.norm(across)
    if n < 1e-9:
        return 0.0
    across = across / n
    fwd = np.cross(np.array([0.0, 1.0, 0.0]), across)
    return float(np.arctan2(fwd[0], fwd[2]))


def rot6d_to_matrix(d: np.ndarray):
    """Mirror of Rotation6D.ToMatrix with the guards of docs/MATH.md section 12.2."""
    d = np.asarray(d, dtype=np.float64)
    if not bool(np.all(np.isfinite(d))):
        return np.eye(3), True, "nonfinite"
    x_raw, y_raw = d[0:3], d[3:6]
    x_len2 = float(np.dot(x_raw, x_raw))
    zero_x = (not np.isfinite(x_len2)) or x_len2 < ZERO_LEN2
    x = np.array([1.0, 0.0, 0.0]) if zero_x else x_raw / np.sqrt(x_len2)
    z_cross = np.cross(x, y_raw)
    cross_len = float(np.linalg.norm(z_cross))
    if zero_x or (not np.isfinite(cross_len)) or cross_len < PARALLEL_TOL:
        fallback_axis = np.array([1.0, 0.0, 0.0]) if abs(x[0]) < 0.9 else np.array([0.0, 1.0, 0.0])
        z = np.cross(x, fallback_axis)
        z = z / np.linalg.norm(z)
        return np.stack([x, np.cross(z, x), z], axis=1), True, ("zero" if zero_x else "parallel")
    z = z_cross / cross_len
    return np.stack([x, np.cross(z, x), z], axis=1), False, ""


def decode_frame(root5: np.ndarray, rot6d: np.ndarray, local_t: np.ndarray):
    """MATH section 9.3: root position + 30 6D rotations -> rotations, FK positions."""
    rotations, degenerate, kinds = [], [], []
    for j in range(30):
        r, deg, kind = rot6d_to_matrix(rot6d[j * 6:(j + 1) * 6])
        rotations.append(r)
        degenerate.append(deg)
        kinds.append(kind)
    positions = np.zeros((30, 3))
    positions[0] = root5[0:3]
    for j in range(1, 30):
        p = PARENTS[j]
        positions[j] = positions[p] + rotations[p] @ local_t[j]
    return positions, np.array(rotations), degenerate, kinds


def encode_frame(positions: np.ndarray, rotations: np.ndarray):
    """MATH section 9.2: positions + rotations -> 87 positions + 180 6D, root 5."""
    ground = np.array([positions[0][0], 0.0, positions[0][2]])
    pos_out = np.zeros(POS_SIZE)
    for j in range(1, 30):
        pos_out[3 * (j - 1):3 * j] = positions[j] - ground
    rot_out = np.zeros(ROT_SIZE)
    for j in range(30):
        rot_out[6 * j:6 * j + 3] = rotations[j][:, 0]
        rot_out[6 * j + 3:6 * j + 6] = rotations[j][:, 1]
    theta = heading_rad(positions)
    root5 = np.array([positions[0][0], positions[0][1], positions[0][2], np.cos(theta), np.sin(theta)])
    return root5, pos_out, rot_out


def rotation_angle_deg(a: np.ndarray, b: np.ndarray) -> float:
    c = (np.trace(a @ b.T) - 1.0) / 2.0
    return float(np.degrees(np.arccos(np.clip(c, -1.0, 1.0))))


def main() -> None:
    ap = argparse.ArgumentParser()
    ap.add_argument("--model", required=True)
    ap.add_argument("--input", default="docs/validation/motionbricks_input.json")
    ap.add_argument("--dump-frames", default=None)
    ap.add_argument("--checkpoint-skeleton", default=None)
    args = ap.parse_args()

    import onnxruntime as ort

    print("onnxruntime", ort.__version__, "numpy", np.__version__)
    h = hashlib.sha256()
    with open(args.model, "rb") as f:
        for block in iter(lambda: f.read(1 << 20), b""):
            h.update(block)
    print("model sha256", h.hexdigest())

    with open(args.input, "r", encoding="utf-8") as f:
        spec = json.load(f)
    if spec["soma_joint_names"] != SOMA30:
        fail("input joint names differ from the SOMA30 order of MATH section 12.2")
    if spec["parents"] != PARENTS:
        fail("input parents differ from the 30-joint tree")
    rest_pos = np.asarray(spec["rest_positions"], dtype=np.float64)
    local_t = np.asarray(spec["rest_local_positions"], dtype=np.float64)
    frames_in = spec["frames"]
    n_given = len(frames_in)
    n_context = 4
    n_target = n_given - n_context
    if not (1 <= n_target <= 4):
        fail("input must hold 4 context + 1..4 target poses")

    # Build the request as the MotionBricks SOMA engine does: write_conditions + pad_token_poses.
    slots = 8
    g_root = np.zeros((1, slots, 5), dtype=np.float32)
    l_root = np.zeros((1, slots, 4), dtype=np.float32)
    l_poses = np.zeros((1, slots, 267), dtype=np.float32)
    for s in range(slots):
        src = min(s, n_given - 1)  # unused slots pad with the last target pose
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
        allowed[0, count - 6] = 1  # MotionBricksInferenceConfig.default allowed token counts 8..14

    inputs = {
        "global_root_values": g_root,
        "has_global_root_values": has_global,
        "local_root_values": l_root,
        "has_local_root_values": has_local,
        "local_poses": l_poses,
        "has_local_poses": has_poses,
        "allowed_pred_num_tokens": allowed,
    }
    sess = ort.InferenceSession(args.model, providers=["CPUExecutionProvider"])
    print("onnx inputs:", [(i.name, i.shape, i.type) for i in sess.get_inputs()])
    out_names = [o.name for o in sess.get_outputs()]
    print("onnx outputs:", [(o.name, o.shape, o.type) for o in sess.get_outputs()])
    outputs = dict(zip(out_names, sess.run(None, inputs)))
    pred = outputs["pred_global_motions"]
    tokens = int(outputs["pred_num_tokens"][0])
    print("pred_global_motions", pred.shape, pred.dtype, "pred_num_tokens", tokens)
    if pred.shape != (1, 64, 366):
        fail("pred_global_motions shape differs from the manifest [1,64,366]")
    raw = 4 * tokens
    used = pred[0, :raw].astype(np.float64)
    unused = pred[0, raw:].astype(np.float64)
    print(f"raw frames {raw}, valid frames after boundary trim {raw - 6}, unused frames {64 - raw}")
    print("used frames finite:", bool(np.isfinite(used).all()))
    if unused.size:
        print("unused region finite:", bool(np.isfinite(unused).all()), "max abs", float(np.abs(unused).max()))

    # --- Layout slices (MATH section 12.2) ---
    root = used[:, 0:ROOT_SIZE]
    pos = used[:, ROOT_SIZE:ROOT_SIZE + POS_SIZE].reshape(raw, 29, 3)
    rot6d = used[:, ROOT_SIZE + POS_SIZE:ROOT_SIZE + POS_SIZE + ROT_SIZE].reshape(raw, 30, 6)
    vel = used[:, ROOT_SIZE + POS_SIZE + ROT_SIZE:ROOT_SIZE + POS_SIZE + ROT_SIZE + VEL_SIZE].reshape(raw, 30, 3)
    contacts = used[:, ROOT_SIZE + POS_SIZE + ROT_SIZE + VEL_SIZE:]
    if root.shape[1] != 5 or pos.shape[1:] != (29, 3) or rot6d.shape[1:] != (30, 6) or vel.shape[1:] != (30, 3) or contacts.shape[1] != 4:
        fail("layout slices do not match MATH section 12.2")

    # --- Root 5-vector and ground-relative positions ---
    abs_pos = np.zeros((raw, 30, 3))
    rel_pos = np.zeros((raw, 30, 3))
    for t in range(raw):
        ground_t = np.array([root[t, 0], 0.0, root[t, 2]])
        abs_pos[t, 0] = root[t, 0:3]
        rel_pos[t, 0] = abs_pos[t, 0] - ground_t
        for j in range(1, 30):
            abs_pos[t, j] = pos[t, j - 1] + ground_t
            rel_pos[t, j] = pos[t, j - 1]
    hn = np.linalg.norm(root[:, 3:5], axis=1)
    hdr = np.array([heading_rad(abs_pos[t]) for t in range(raw)])
    companion = np.stack([np.cos(hdr), np.sin(hdr)], axis=1)
    ang_diff = np.degrees(np.arccos(np.clip(np.sum(root[:, 3:5] * companion, axis=1) / hn, -1, 1)))
    print("\n== root 5-vector and heading ==")
    for t in (0, 1, 2, 3, raw - 4, raw - 1):
        print(f"  frame {t:2d}: root xyz {root[t, 0:3].round(5)}  heading {np.degrees(np.arctan2(root[t, 4], root[t, 3])):8.4f} deg  cos/sin norm {hn[t]:.9f}")
    print("  heading vector norm min %.9f max %.9f" % (hn.min(), hn.max()))
    print("  stored heading vs heading from leg positions: mean %.3f deg, max %.3f deg" % (ang_diff.mean(), ang_diff.max()))
    print("  root height range %.5f..%.5f m; root x range %.4f..%.4f; z range %.4f..%.4f" % (
        root[:, 1].min(), root[:, 1].max(), root[:, 0].min(), root[:, 0].max(), root[:, 2].min(), root[:, 2].max()))
    print("  frame 0: Spine1 rel y %.5f vs root y %.5f (positions are ground-relative); positions y range %.5f..%.5f" % (
        pos[0, 0, 1], root[0, 1], pos[:, :, 1].min(), pos[:, :, 1].max()))

    # --- 6D validity ---
    x_raw = rot6d[:, :, 0:3].reshape(-1, 3)
    y_raw = rot6d[:, :, 3:6].reshape(-1, 3)
    nx, ny = np.linalg.norm(x_raw, axis=1), np.linalg.norm(y_raw, axis=1)
    dot = np.sum(x_raw * y_raw, axis=1)
    cross_norm = np.linalg.norm(np.cross(x_raw / nx[:, None], y_raw), axis=1)
    n_pairs = x_raw.shape[0]
    guard = 0
    kinds = {"nonfinite": 0, "zero": 0, "parallel": 0}
    dets = []
    for t in range(raw):
        for j in range(30):
            m, deg, kind = rot6d_to_matrix(rot6d[t, j])
            guard += 1 if deg else 0
            if kind:
                kinds[kind] += 1
            dets.append(np.linalg.det(m))
    dets = np.array(dets)
    print("\n== 6D rotations (%d pairs = %d frames x 30 joints) ==" % (n_pairs, raw))
    print(f"  |x| {nx.min():.9f}..{nx.max():.9f}; |y| {ny.min():.9f}..{ny.max():.9f}; |x.y| max {np.abs(dot).max():.3e}; |x x y| min {cross_norm.min():.6f}")
    print(f"  pairs beyond 1e-3 of unit length or orthogonal: x {int((np.abs(nx - 1) > 1e-3).sum())}, y {int((np.abs(ny - 1) > 1e-3).sum())}, dot {int((np.abs(dot) > 1e-3).sum())}")
    print(f"  non-finite values {int((~np.isfinite(rot6d)).sum())}; ToMatrix guard tripped {guard}/{n_pairs} ({100.0 * guard / n_pairs:.4f}%); kinds {kinds}")
    print(f"  reconstructed det {dets.min():.9f}..{dets.max():.9f}")

    # --- Positions: bone lengths against the SOMA rest lengths ---
    rest_len = np.zeros(30)
    for j in range(1, 30):
        rest_len[j] = np.linalg.norm(rest_pos[j] - rest_pos[PARENTS[j]])
    model_len = np.zeros((raw, 30))
    dev = np.zeros((raw, 29))
    for t in range(raw):
        for j in range(1, 30):
            length = np.linalg.norm(rel_pos[t, j] - rel_pos[t, PARENTS[j]])
            model_len[t, j] = length
            dev[t, j - 1] = (length - rest_len[j]) / rest_len[j]
    absdev = np.abs(dev)
    wf, wj = np.unravel_index(np.argmax(absdev), absdev.shape)
    print("\n== positions: bone lengths vs SOMA rest (29 bones, %d frames) ==" % raw)
    print(f"  max |relative deviation| {absdev.max():.3e} (frame {wf}, {SOMA30[wj + 1]}); mean {absdev.mean():.3e}; p95 {np.percentile(absdev, 95):.3e}; bones over 1e-4: {int((absdev.max(axis=0) > 1e-4).sum())}/29")
    per_bone = absdev.max(axis=0)
    for k in np.argsort(per_bone)[-8:][::-1]:
        j = k + 1
        print(f"    {SOMA30[j]:18s} rest {rest_len[j]:.5f} m  model mean {model_len[:, j].mean():.5f} m  rel dev max {per_bone[k]:.3e}")
    spread = model_len[:, 1:].max(axis=0) - model_len[:, 1:].min(axis=0)
    print(f"  bone length spread across frames: max {spread.max():.3e} m ({SOMA30[int(np.argmax(spread)) + 1]})")

    # --- Decode (MATH 9.3) and encode (MATH 9.2) cross-check per frame ---
    fk_err = np.zeros((raw, 30))
    local_off = np.zeros((raw, 30, 3))
    root_xyz_diff = root_h_diff = 0.0
    pos_diff = rot_diff = 0.0
    round_pos = round_rot = 0.0
    decode_deg = 0
    for t in range(raw):
        p_dec, r_dec, degen, _ = decode_frame(root[t], rot6d[t].reshape(-1), local_t)
        decode_deg += sum(degen)
        for j in range(30):
            fk_err[t, j] = np.linalg.norm(p_dec[j] - abs_pos[t, j])
            if j > 0:
                local_off[t, j] = r_dec[PARENTS[j]].T @ (abs_pos[t, j] - abs_pos[t, PARENTS[j]])
        r5, p_out, rot_out = encode_frame(p_dec, r_dec)
        root_xyz_diff = max(root_xyz_diff, float(np.abs(r5[0:3] - root[t, 0:3]).max()))
        root_h_diff = max(root_h_diff, float(np.abs(r5[3:5] - root[t, 3:5]).max()))
        pos_diff = max(pos_diff, float(np.abs(p_out - pos[t].reshape(-1)).max()))
        rot_diff = max(rot_diff, float(np.abs(rot_out - rot6d[t].reshape(-1)).max()))
        p2, r2, _, _ = decode_frame(r5, rot_out, local_t)
        for j in range(30):
            round_pos = max(round_pos, float(np.linalg.norm(p2[j] - p_dec[j])))
            round_rot = max(round_rot, rotation_angle_deg(r2[j], r_dec[j]))
    fw, fj = np.unravel_index(np.argmax(fk_err), fk_err.shape)
    per_joint_fk = fk_err.max(axis=0)
    print("\n== decode (9.3) -> encode (9.2) cross-check on the model's frames ==")
    print(f"  FK position error vs the model's position block: max {fk_err.max():.3e} m (frame {fw}, {SOMA30[fj]}), mean {fk_err.mean():.3e} m")
    for j in np.argsort(per_joint_fk)[-6:][::-1]:
        print(f"    FK err {SOMA30[j]:18s} max {per_joint_fk[j]:.5f} m mean {fk_err[:, j].mean():.5f} m")
    print(f"  encode(decode(frame)) vs frame slice: root xyz max {root_xyz_diff:.3e}; heading cos/sin max {root_h_diff:.4f}; positions max {pos_diff:.3e}; rot6d max {rot_diff:.3e}")
    print(f"  decode->encode->decode round trip: position max {round_pos:.3e} m; rotation max {round_rot:.3e} deg; guard hits {decode_deg}")
    off_std = np.array([local_off[:, j].std(axis=0).max() for j in range(1, 30)])
    off_mean_dev = np.array([np.linalg.norm(local_off[:, j].mean(axis=0) - local_t[j]) for j in range(1, 30)])
    print(f"  model local offsets in the parent's decoded frame: std across frames median {np.median(off_std):.5f} m, max {off_std.max():.5f} m ({SOMA30[int(np.argmax(off_std)) + 1]}); mean offset vs our rest local: median {np.median(off_mean_dev):.5f}, max {off_mean_dev.max():.5f} m ({SOMA30[int(np.argmax(off_mean_dev)) + 1]})")

    # --- Velocities ---
    print("\n== velocities (90 = 30 joints x 3) ==")
    print("  finite:", bool(np.isfinite(vel).all()), "min %.4f max %.4f" % (vel.min(), vel.max()))
    vmag = np.linalg.norm(vel, axis=2)
    print("  speed per joint: p50 %.4f p95 %.4f max %.4f m/s (%s)" % (
        np.percentile(vmag, 50), np.percentile(vmag, 95), vmag.max(), SOMA30[int(np.unravel_index(np.argmax(vmag), vmag.shape)[1])]))
    fd_world = np.zeros_like(vel)
    for t in range(raw - 1):
        fd_world[t] = (abs_pos[t + 1] - abs_pos[t]) * 30.0
    d_world = np.abs(vel[:-1] - fd_world[:-1])
    fd_rel = np.zeros_like(vel)
    for t in range(raw - 1):
        fd_rel[t] = (rel_pos[t + 1] - rel_pos[t]) * 30.0
    d_rel = np.abs(vel[:-1] - fd_rel[:-1])
    d_bw = np.abs(vel[1:] - (abs_pos[1:] - abs_pos[:-1]) * 30.0)
    d_ct = np.abs(vel[1:-1] - (abs_pos[2:] - abs_pos[:-2]) * 15.0)
    root_fd = np.diff(root[:, 0:3], axis=0) * 30.0
    print("  world forward difference: max %.4f mean %.4f median %.4f m/s; speed corr %.4f" % (
        d_world.max(), d_world.mean(), np.median(d_world), np.corrcoef(vmag[:-1].reshape(-1), np.linalg.norm(fd_world[:-1], axis=2).reshape(-1))[0, 1]))
    print("  world backward max %.4f median %.4f; world central max %.4f median %.4f; ground-frame forward max %.4f median %.4f" % (
        d_bw.max(), np.median(d_bw), d_ct.max(), np.median(d_ct), d_rel.max(), np.median(d_rel)))
    print("  hips velocity vs root forward difference: max %.4f m/s" % np.abs(vel[:-1, 0] - root_fd).max())

    # --- Contacts ---
    print("\n== contacts (columns: LeftFoot, LeftToeBase, RightFoot, RightToeBase) ==")
    print("  finite:", bool(np.isfinite(contacts).all()), "min %.6f max %.6f" % (contacts.min(), contacts.max()))
    in01 = int(((contacts >= 0.0) & (contacts <= 1.0)).sum())
    exact = int(((contacts == 0.0) | (contacts == 1.0)).sum())
    print(f"  in [0,1]: {in01}/{contacts.size}; exact 0 or 1: {exact}/{contacts.size}; continuous: {contacts.size - exact}")
    for c in range(4):
        col = contacts[:, c]
        print(f"    {CONTACT_NAMES[c]:14s} min {col.min():.4f} max {col.max():.4f} mean {col.mean():.4f} p50 {np.median(col):.4f}")
    rest_h = np.array([rest_pos[j][1] for j in CONTACT_JOINTS])
    print("  E31 reference heights h_c: " + " ".join(f"{CONTACT_NAMES[k]} {rest_h[k]:.5f}" for k in range(4)))
    state = [[""] * 4 for _ in range(raw)]
    for t in range(raw):
        for k, j in enumerate(CONTACT_JOINTS):
            gap = abs_pos[t, j, 1] - rest_h[k]
            speed = 0.0 if t == 0 else float(np.linalg.norm(abs_pos[t, j] - abs_pos[t - 1, j]) * 30.0)
            if gap < -P_TOL:
                st = "PENETRATED"
            elif gap > H_TOL:
                st = "ELEVATED"
            elif speed > V_TOL:
                st = "MOVING"
            else:
                st = "PLANTED"
            state[t][k] = st
    print("  E31 geometric states and mean contact confidence by state:")
    for k in range(4):
        counts = {}
        vals = {}
        for t in range(raw):
            st = state[t][k]
            counts[st] = counts.get(st, 0) + 1
            vals.setdefault(st, []).append(contacts[t, k])
        parts = [f"{st} n={counts.get(st, 0)} mean={np.mean(vals[st]):.3f}" if st in vals else f"{st} n=0"
                 for st in ("PLANTED", "MOVING", "ELEVATED", "PENETRATED")]
        print(f"    {CONTACT_NAMES[k]:14s} " + "; ".join(parts))

    # --- Fed features vs the output tokens (first token = context, last token = target) ---
    print("\n== fed features vs output tokens ==")

    def compare(t: int, fr: dict):
        lp = np.asarray(fr["local_poses"], dtype=np.float64)
        g5 = np.asarray(fr["global_root_values"], dtype=np.float64)
        dxyz = float(np.abs(root[t, 0:3] - g5[0:3]).max())
        dh = float(np.degrees(np.arctan2(root[t, 4], root[t, 3]) - np.arctan2(g5[4], g5[3])))
        dp = float(np.abs(pos[t].reshape(-1) - lp[:POS_SIZE]).max())
        rin = lp[POS_SIZE:].reshape(30, 6)
        angs = [rotation_angle_deg(rot6d_to_matrix(rin[j])[0], rot6d_to_matrix(rot6d[t, j])[0]) for j in range(30)]
        jm = int(np.argmax(angs))
        return dxyz, dh, dp, angs[jm], SOMA30[jm]

    for k in range(4):
        dxyz, dh, dp, da, jn = compare(k, frames_in[k])
        print(f"  context frame {k}: root xyz max {dxyz:.4f} m; heading {dh:+.3f} deg; positions max {dp:.4f} m; rotation max {da:.2f} deg ({jn})")
    for t in range(raw - 4, raw):
        dxyz, dh, dp, da, jn = compare(t, frames_in[n_given - 1])
        print(f"  last-token frame {t}: vs target root xyz max {dxyz:.4f} m; heading {dh:+.3f} deg; positions max {dp:.4f} m; rotation max {da:.2f} deg ({jn})")

    # --- Python mirror self-check against the adapter's input features ---
    max_self = [0.0, 0.0, 0.0]
    for s in range(n_given):
        fr = frames_in[s]
        lp = np.asarray(fr["local_poses"], dtype=np.float64)
        g5 = np.asarray(fr["global_root_values"], dtype=np.float64)
        p_dec, r_dec, _, _ = decode_frame(g5, lp[POS_SIZE:], local_t)
        r5, p_out, rot_out = encode_frame(p_dec, r_dec)
        max_self[0] = max(max_self[0], float(np.abs(r5 - g5).max()))
        max_self[1] = max(max_self[1], float(np.abs(p_out - lp[:POS_SIZE]).max()))
        max_self[2] = max(max_self[2], float(np.abs(rot_out - lp[POS_SIZE:]).max()))
    print("\n== mirror self-check ==")
    print(f"  this script's 9.3->9.2 mirror vs the adapter input features: root5 {max_self[0]:.3e}; positions {max_self[1]:.3e}; rot6d {max_self[2]:.3e}")

    if args.checkpoint_skeleton:
        model_rest = np.load(args.checkpoint_skeleton)
        ours_rel = rest_pos - rest_pos[0]
        diff = np.linalg.norm(model_rest - ours_rel, axis=1)
        print("\n== checkpoint skeleton joints.npy vs our rest positions (relative to Hips) ==")
        print(f"  max {diff.max():.5f} m ({SOMA30[int(np.argmax(diff))]}); median {np.median(diff):.5f} m")
        for j in np.argsort(diff)[-6:][::-1]:
            print(f"    {SOMA30[j]:18s} diff {diff[j]:.5f} m  ours {ours_rel[j].round(4)} model {model_rest[j].round(4)}")

    if args.dump_frames:
        dump = {"frames": [
            {"root": root[t].tolist(), "positions": pos[t].reshape(-1).tolist(), "rot6d": rot6d[t].reshape(-1).tolist()}
            for t in range(raw)
        ]}
        with open(args.dump_frames, "w", encoding="utf-8") as f:
            json.dump(dump, f)
        print("dumped", raw, "frames to", args.dump_frames)


if __name__ == "__main__":
    main()
