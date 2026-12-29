#!/usr/bin/env python3
"""Generate the MotionBricks demo clips with the public SOMA ONNX model.

Feeds the MotionBricks SOMA FP32 ONNX model (not part of this repository) with the same
conditioning tensors its own SOMA engine writes (4 context poses + 1..4 target poses, the
masks of write_motionbricks_conditions_kernel, allowed token counts 8..16), trims the 3
boundary frames per end, applies the engine's endpoint correction, and converts the
``pred_global_motions`` frames into this repository's keyframe JSON format (the format
read by tools/visual-clip-generator: rest-normalised SOMA rotations, axis-angle degrees
in the SOMA rest-world frame, plus a root offset from the SOMA hips rest position).

Needs onnxruntime and numpy; the ONNX model is not part of this repository or of CI:

    uv run --with onnxruntime --with numpy python tools/motionbricks-demo/generate.py \\
        --model path/to/mmm_v6_soma_fp32.onnx --out /tmp/demo-clips

The conversion is the math of docs/MATH.md sections 5 and 9: the model's 6D rotations are
global model-space rotations R; the keyframe stores the rest-normalised local rotation
N(j) = delta(parent)^T delta(j) with delta(j) = R(j) O(j)^T and O the SOMA rest-pose
world orientations (Appendix A).  The root offset is P(Hips) - P_rest(Hips).

A step asks the model for one to four target poses: four poses 1/30 s apart are passed
through, one pose stops at it.  A step may hand over early (MotionBricks' "Transition Early
By"): the last `early` frames of the generated motion are dropped and the next step
continues from the frames that were played.  Walking targets take their four poses from our
own walk cycle (tools/visual-clip-generator/source-clip-demo.json); the others are sampled
from a short authored key-pose sequence.
"""

from __future__ import annotations

import argparse
import json
import math
import os
import sys
from dataclasses import dataclass

import numpy as np

# SOMA 30-joint order (docs/MATH.md section 12.2).
SOMA30 = [
    "Hips", "Spine1", "Spine2", "Chest", "Neck1", "Neck2", "Head", "Jaw", "LeftEye", "RightEye",
    "LeftShoulder", "LeftArm", "LeftForeArm", "LeftHand", "LeftHandThumbEnd", "LeftHandMiddleEnd",
    "RightShoulder", "RightArm", "RightForeArm", "RightHand", "RightHandThumbEnd", "RightHandMiddleEnd",
    "LeftLeg", "LeftShin", "LeftFoot", "LeftToeBase", "RightLeg", "RightShin", "RightFoot", "RightToeBase",
]
PARENTS = [-1, 0, 1, 2, 3, 4, 5, 6, 6, 6, 3, 10, 11, 12, 13, 13, 3, 16, 17, 18, 19, 19, 0, 22, 23, 24, 0, 26, 27, 28]
JOINT = {name: i for i, name in enumerate(SOMA30)}
FOOT_JOINTS = (24, 25, 28, 29)  # LeftFoot, LeftToeBase, RightFoot, RightToeBase
HEADING_RIGHT, HEADING_LEFT = 26, 22

# Rest pose from docs/MATH.md Appendix A (SomaAdapter rows): (name, parent, rest local
# translation in the parent's rest frame, rest local rotation xyzw).
REST_ROWS = [
    ("Hips", -1, (-0.00005, 1.01282, 0.00000), (0.49657, 0.50340, 0.49657, 0.50340)),
    ("Spine1", 0, (0.05004, -0.00037, -0.00014), (-0.00000, 0.00000, -0.00411, 0.99999)),
    ("Spine2", 1, (0.07125, -0.00000, -0.00000), (-0.00000, -0.00000, -0.02953, 0.99956)),
    ("Chest", 2, (0.07594, 0.00000, -0.00000), (0.00000, 0.00000, 0.03870, 0.99925)),
    ("Neck1", 3, (0.26313, -0.00460, -0.00182), (0.00000, 0.00000, 0.15052, 0.98861)),
    ("Neck2", 4, (0.08046, -0.00000, -0.00000), (0.00000, -0.00000, 0.00000, 1.00000)),
    ("Head", 5, (0.06433, -0.00000, -0.00000), (-0.00000, -0.00000, -0.21155, 0.97737)),
    ("Jaw", 6, (0.00109, 0.03129, 0.00003), (-0.00000, -0.00000, 0.00497, 0.99999)),
    ("LeftEye", 6, (0.04452, 0.08166, 0.03206), (0.03310, 0.00100, 0.09726, 0.99471)),
    ("RightEye", 6, (0.04437, 0.08136, -0.03222), (-0.03310, -0.00100, 0.09726, 0.99471)),
    ("LeftShoulder", 3, (0.23219, 0.05196, 0.01622), (0.12550, -0.69588, -0.12304, 0.69632)),
    ("LeftArm", 10, (0.15902, 0.00000, -0.00000), (-0.00000, 0.00000, 0.17574, 0.98444)),
    ("LeftForeArm", 11, (0.28739, -0.00000, -0.00000), (0.00000, 0.00000, 0.00000, 1.00000)),
    ("LeftHand", 12, (0.27094, -0.00000, -0.00000), (0.08467, 0.00011, 0.00030, 0.99641)),
    ("LeftHandThumbEnd", 13, (0.12269, 0.05303, 0.02361), (0.64470, -0.00029, -0.00013, 0.76444)),
    ("LeftHandMiddleEnd", 13, (0.19031, -0.00006, 0.00022), (-0.08467, -0.00011, -0.00030, 0.99641)),
    ("RightShoulder", 3, (0.23162, 0.05296, -0.01380), (0.69588, 0.12550, 0.69632, 0.12304)),
    ("RightArm", 16, (-0.16027, -0.00000, 0.00000), (-0.00000, 0.00000, 0.17574, 0.98444)),
    ("RightForeArm", 17, (-0.28737, 0.00000, -0.00000), (0.00000, 0.00000, 0.00000, 1.00000)),
    ("RightHand", 18, (-0.27134, 0.00000, -0.00000), (0.08467, 0.00011, 0.00030, 0.99641)),
    ("RightHandThumbEnd", 19, (-0.12265, -0.05273, -0.02357), (0.64470, -0.00029, -0.00013, 0.76444)),
    ("RightHandMiddleEnd", 19, (-0.19020, 0.00004, -0.00015), (-0.08467, -0.00011, -0.00030, 0.99641)),
    ("LeftLeg", 0, (-0.08443, 0.02568, 0.10043), (-0.00000, -0.00000, 0.99998, -0.00683)),
    ("LeftShin", 22, (0.43229, 0.00000, -0.00000), (0.00000, 0.00000, 0.00000, 1.00000)),
    ("LeftFoot", 23, (0.42299, 0.00000, 0.00000), (-0.00000, 0.00000, -0.56694, 0.82376)),
    ("LeftToeBase", 24, (0.14166, 0.00000, -0.00000), (0.00023, 0.00070, -0.04126, 0.99915)),
    ("RightLeg", 0, (-0.08304, 0.02593, -0.10047), (0.00000, -0.00000, 0.00683, 0.99998)),
    ("RightShin", 26, (-0.43370, 0.00000, -0.00000), (0.00000, 0.00000, 0.00000, 1.00000)),
    ("RightFoot", 27, (-0.42261, 0.00000, -0.00000), (0.00000, -0.00000, -0.56694, 0.82376)),
    ("RightToeBase", 28, (-0.14222, -0.00000, -0.00000), (0.00023, 0.00070, -0.04126, 0.99915)),
]

# A few Appendix A world rest positions for the self-check.
REST_EXPECTED = {
    "Hips": (-0.00005, 1.01282, 0.00000),
    "Spine1": (-0.00018, 1.06285, -0.00105),
    "Chest": (-0.00018, 1.20977, -0.00875),
    "Head": (-0.00200, 1.61126, 0.02831),
    "LeftHand": (0.72357, 1.44214, -0.01264),
    "RightHand": (-0.72306, 1.44158, -0.01207),
    "LeftToeBase": (0.10039, 0.02287, 0.15914),
    "RightToeBase": (-0.10052, 0.02304, 0.15990),
}

FRAME_FIELDS = 366
FRAME_ROOT = slice(0, 5)
FRAME_POS = slice(5, 92)
FRAME_ROT = slice(92, 272)
BOUNDARY = 3  # MODEL_BOUNDARY_FRAMES: 3 trimmed frames per end
SAMPLE_RATE = 30.0
WINDOW = 4  # poses in a pass-through target token: 4 poses 1/30 s apart, or 1 to stop
TOKEN_COUNTS_LOW = 8  # fewest tokens the generator asks for; the model's range is 6..16
TOKEN_COUNTS_HIGH = 16  # most tokens the model generates
DEFAULT_TOKEN_COUNTS = tuple(range(TOKEN_COUNTS_LOW, TOKEN_COUNTS_HIGH + 1))
SIT_DOWN_FRAMES = 12  # a sit-down key-pose sequence: stand -> lean -> sit, 12 frames per key
SIDE_STEP_FRAME = 48  # source-clip-demo.json frame where the left foot lands, weight between the feet
SIDE_STEP_HEADING = 12.0  # degrees (MATH E3)
PARKOUR_WALKS = (("walk_in_a", 0.70), ("walk_in_b", 1.40), ("run_a", 3.35), ("run_b", 4.15), ("run_c", 4.80))
SIDE_STEP_ROOT = (0.45, 0.15)  # root offset (x, z) in metres
PARKOUR_BAR_Z = 2.0  # duck bar under which the character ducks
PARKOUR_BOX_Z = 5.5  # centre of the vault box the character vaults over
PARKOUR_LAND_Z = 6.5  # landing after the vault
PARKOUR_END_Z = 7.0  # where the landing walk stops
REPO_ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SOURCE_CLIP = os.path.join(REPO_ROOT, "tools", "visual-clip-generator", "source-clip-demo.json")


# --------------------------------------------------------------------------- quaternions

def quat_normalize(q):
    q = np.asarray(q, dtype=np.float64)
    return q / np.linalg.norm(q)


def quat_conj(q):
    return np.array([-q[0], -q[1], -q[2], q[3]], dtype=np.float64)


def quat_mul(a, b):
    ax, ay, az, aw = a
    bx, by, bz, bw = b
    return np.array([
        aw * bx + ax * bw + ay * bz - az * by,
        aw * by - ax * bz + ay * bw + az * bx,
        aw * bz + ax * by - ay * bx + az * bw,
        aw * bw - ax * bx - ay * by - az * bz,
    ], dtype=np.float64)


def quat_from_axis_angle(axis, degrees):
    axis = np.asarray(axis, dtype=np.float64)
    n = np.linalg.norm(axis)
    if n < 1e-12 or abs(degrees) < 1e-12:
        return np.array([0.0, 0.0, 0.0, 1.0])
    axis = axis / n
    half = math.radians(degrees) * 0.5
    s = math.sin(half)
    return np.array([axis[0] * s, axis[1] * s, axis[2] * s, math.cos(half)], dtype=np.float64)


def quat_to_mat(q):
    x, y, z, w = quat_normalize(q)
    return np.array([
        [1.0 - 2.0 * (y * y + z * z), 2.0 * (x * y - z * w), 2.0 * (x * z + y * w)],
        [2.0 * (x * y + z * w), 1.0 - 2.0 * (x * x + z * z), 2.0 * (y * z - x * w)],
        [2.0 * (x * z - y * w), 2.0 * (y * z + x * w), 1.0 - 2.0 * (x * x + y * y)],
    ], dtype=np.float64)


def mat_to_quat(R):
    R = np.asarray(R, dtype=np.float64)
    t = float(np.trace(R))
    if t > 0.0:
        s = math.sqrt(t + 1.0) * 2.0
        w = 0.25 * s
        x = (R[2, 1] - R[1, 2]) / s
        y = (R[0, 2] - R[2, 0]) / s
        z = (R[1, 0] - R[0, 1]) / s
    elif R[0, 0] > R[1, 1] and R[0, 0] > R[2, 2]:
        s = math.sqrt(1.0 + R[0, 0] - R[1, 1] - R[2, 2]) * 2.0
        w = (R[2, 1] - R[1, 2]) / s
        x = 0.25 * s
        y = (R[0, 1] + R[1, 0]) / s
        z = (R[0, 2] + R[2, 0]) / s
    elif R[1, 1] > R[2, 2]:
        s = math.sqrt(1.0 + R[1, 1] - R[0, 0] - R[2, 2]) * 2.0
        w = (R[0, 2] - R[2, 0]) / s
        x = (R[0, 1] + R[1, 0]) / s
        y = 0.25 * s
        z = (R[1, 2] + R[2, 1]) / s
    else:
        s = math.sqrt(1.0 + R[2, 2] - R[0, 0] - R[1, 1]) * 2.0
        w = (R[1, 0] - R[0, 1]) / s
        x = (R[0, 2] + R[2, 0]) / s
        y = (R[1, 2] + R[2, 1]) / s
        z = 0.25 * s
    return quat_normalize(np.array([x, y, z, w]))


def quat_slerp(a, b, t):
    a = quat_normalize(a)
    b = quat_normalize(b)
    dot = float(np.dot(a, b))
    if dot < 0.0:
        b = -b
        dot = -dot
    if dot > 0.9995:
        return quat_normalize(a + t * (b - a))
    theta0 = math.acos(min(1.0, max(-1.0, dot)))
    theta = theta0 * t
    sin0 = math.sin(theta0)
    s0 = math.sin(theta0 - theta) / sin0
    s1 = math.sin(theta) / sin0
    return quat_normalize(s0 * a + s1 * b)


def rot_axis(axis, degrees):
    return quat_to_mat(quat_from_axis_angle(axis, degrees))


def rotation_angle_deg(a, b):
    c = (float(np.trace(a @ b.T)) - 1.0) / 2.0
    return float(math.degrees(math.acos(min(1.0, max(-1.0, c)))))


def mat_to_axis_angle(R):
    """Return (unit axis, degrees in [0, 180])."""
    R = np.asarray(R, dtype=np.float64)
    cos = max(-1.0, min(1.0, (float(np.trace(R)) - 1.0) / 2.0))
    ang = math.acos(cos)
    if ang < 1e-9:
        return np.array([1.0, 0.0, 0.0]), 0.0
    if math.pi - ang < 1e-4:
        A = (R + np.eye(3)) * 0.5
        axis = np.sqrt(np.maximum(np.diag(A), 0.0))
        k = int(np.argmax(axis))
        if k == 0:
            axis[1] = math.copysign(axis[1], R[0, 1] + R[1, 0])
            axis[2] = math.copysign(axis[2], R[0, 2] + R[2, 0])
        elif k == 1:
            axis[0] = math.copysign(axis[0], R[0, 1] + R[1, 0])
            axis[2] = math.copysign(axis[2], R[1, 2] + R[2, 1])
        else:
            axis[0] = math.copysign(axis[0], R[0, 2] + R[2, 0])
            axis[1] = math.copysign(axis[1], R[1, 2] + R[2, 1])
        n = np.linalg.norm(axis)
        return (axis / n if n > 1e-12 else np.array([1.0, 0.0, 0.0])), math.degrees(ang)
    axis = np.array([R[2, 1] - R[1, 2], R[0, 2] - R[2, 0], R[1, 0] - R[0, 1]], dtype=np.float64) / (2.0 * math.sin(ang))
    n = np.linalg.norm(axis)
    if n < 1e-12:
        return np.array([1.0, 0.0, 0.0]), 0.0
    return axis / n, math.degrees(ang)


# ------------------------------------------------------------------------------ skeleton

@dataclass
class Rest:
    parents: np.ndarray   # (30,) int
    t_local: np.ndarray   # (30, 3) rest local translation (root: rest world position)
    L: np.ndarray         # (30, 3, 3) rest local orientation
    O: np.ndarray         # (30, 3, 3) rest world orientation
    P: np.ndarray         # (30, 3) rest world position


def build_rest():
    parents = np.array([row[1] for row in REST_ROWS], dtype=np.int64)
    t_local = np.array([row[2] for row in REST_ROWS], dtype=np.float64)
    L = np.array([quat_to_mat(row[3]) for row in REST_ROWS], dtype=np.float64)
    O = np.zeros((30, 3, 3))
    P = np.zeros((30, 3))
    for j in range(30):
        p = int(parents[j])
        if p < 0:
            O[j] = L[j]
            P[j] = t_local[j]
        else:
            O[j] = O[p] @ L[j]
            P[j] = P[p] + O[p] @ t_local[j]
    return Rest(parents, t_local, L, O, P)


@dataclass
class Pose:
    rotations: np.ndarray  # (30, 3, 3) world-space global orientation R(j)
    positions: np.ndarray  # (30, 3) world-space joint position P(j)


def fk_positions(rest, rotations, hips):
    pos = np.zeros((30, 3))
    pos[0] = hips
    for j in range(1, 30):
        p = int(rest.parents[j])
        pos[j] = pos[p] + rotations[p] @ rest.t_local[j]
    return pos


def pose_from_normalized(rest, normalized, root_offset):
    """MATH E8: A(j) = O(p)^T N(j) O(j), composed down the hierarchy; W(j) = Delta(j) O(j)."""
    delta = np.zeros((30, 3, 3))
    for j in range(30):
        n = normalized.get(SOMA30[j])
        if n is None:
            n = np.eye(3)
        p = int(rest.parents[j])
        delta[j] = n if p < 0 else delta[p] @ n
    W = np.einsum("jab,jbc->jac", delta, rest.O)
    hips = rest.P[0] + np.asarray(root_offset, dtype=np.float64)
    return Pose(W, fk_positions(rest, W, hips))


def normalized_from_pose(rest, pose):
    """Inverse of pose_from_normalized: Delta = R O^T, N(j) = Delta(parent)^T Delta(j)."""
    delta = np.einsum("jab,jcb->jac", pose.rotations, rest.O)
    out = []
    for j in range(30):
        p = int(rest.parents[j])
        out.append(delta[j] if p < 0 else delta[p].T @ delta[j])
    return out


def translate(pose, delta):
    return Pose(pose.rotations, pose.positions + np.asarray(delta, dtype=np.float64))


def rotate_about_y(pose, angle, pivot):
    """Rotate a whole pose about the world +Y axis through `pivot`."""
    c, s = math.cos(angle), math.sin(angle)
    R = np.array([[c, 0.0, s], [0.0, 1.0, 0.0], [-s, 0.0, c]])
    positions = (pose.positions - pivot) @ R.T + pivot
    rotations = np.einsum("ab,jbc->jac", R, pose.rotations)
    return Pose(rotations, positions)


def transform_pose(pose, yaw_deg, translation):
    """World yaw about +Y through the origin, then a world translation."""
    out = rotate_about_y(pose, math.radians(yaw_deg), np.zeros(3))
    return translate(out, translation)


def heading_rad(positions):
    """MATH E3: heading from the leg positions; 0 faces +Z, +pi/2 faces +X."""
    across = positions[HEADING_RIGHT] - positions[HEADING_LEFT]
    across = np.array([across[0], 0.0, across[2]])
    n = np.linalg.norm(across)
    if n < 1e-9:
        return 0.0
    across = across / n
    fwd = np.cross(np.array([0.0, 1.0, 0.0]), across)
    return float(math.atan2(fwd[0], fwd[2]))


# ------------------------------------------------------------------- feature encoding

def rot6d_to_matrix(d):
    """Mirror of Rotation6D.ToMatrix (MATH section 12.2 guards)."""
    d = np.asarray(d, dtype=np.float64)
    x_raw, y_raw = d[0:3], d[3:6]
    x_len2 = float(np.dot(x_raw, x_raw))
    if not np.isfinite(x_len2) or x_len2 < 1e-24:
        x = np.array([1.0, 0.0, 0.0])
    else:
        x = x_raw / math.sqrt(x_len2)
    z = np.cross(x, y_raw)
    n = float(np.linalg.norm(z))
    if n < 1e-8:
        fallback = np.array([1.0, 0.0, 0.0]) if abs(x[0]) < 0.9 else np.array([0.0, 1.0, 0.0])
        z = np.cross(x, fallback)
        z = z / np.linalg.norm(z)
    else:
        z = z / n
    return np.stack([x, np.cross(z, x), z], axis=1)


def encode_features(rest, pose):
    """MATH 9.2: 29 ground-relative positions + 30 6D rotations, and the root 5-vector."""
    P = pose.positions
    ground = np.array([P[0, 0], 0.0, P[0, 2]])
    positions = (P[1:] - ground).reshape(-1)
    rotations = pose.rotations[:, :, :2].transpose(0, 2, 1).reshape(-1)
    theta = heading_rad(P)
    root5 = np.array([P[0, 0], P[0, 1], P[0, 2], math.cos(theta), math.sin(theta)])
    return root5, np.concatenate([positions, rotations]), theta


def wrap_angle(x):
    return math.atan2(math.sin(x), math.cos(x))


def build_request(rest, context, targets, allowed_tokens):
    """Build the SOMA engine inputs for 4 context poses + 1..4 target poses.

    Aligns like motionbricks/model/soma/kernels.py: the heading of the last context pose
    (from the leg positions) is turned to +X and its ground point moved to the origin.
    """
    assert len(context) == 4, "the context token needs 4 poses"
    assert 1 <= len(targets) <= 4, "the target token needs 1..4 poses"
    last = context[-1]
    heading = heading_rad(last.positions)
    pivot = np.array([last.positions[0, 0], 0.0, last.positions[0, 2]])
    angle = math.pi * 0.5 - heading
    aligned_context = [rotate_about_y(p, angle, pivot) for p in context]
    aligned_targets = [rotate_about_y(p, angle, pivot) for p in targets]
    all_poses = aligned_context + aligned_targets
    n_total = len(all_poses)

    roots = np.zeros((n_total, 5))
    poses = np.zeros((n_total, 267))
    thetas = np.zeros(n_total)
    for i, pose in enumerate(all_poses):
        roots[i], poses[i], thetas[i] = encode_features(rest, pose)

    def local_root(i, nxt):
        return [
            wrap_angle(thetas[nxt] - thetas[i]) * SAMPLE_RATE,
            (roots[nxt, 0] - roots[i, 0]) * SAMPLE_RATE,
            (roots[nxt, 2] - roots[i, 2]) * SAMPLE_RATE,
            roots[i, 1],
        ]

    slots = 8
    g_root = np.zeros((1, slots, 5), dtype=np.float32)
    l_root = np.zeros((1, slots, 4), dtype=np.float32)
    l_poses = np.zeros((1, slots, 267), dtype=np.float32)
    for s in range(slots):
        if s < 4:
            src = s
            nxt = s + 1 if s < 3 else s
        elif s < n_total:
            src = s
            nxt = s + 1 if s < n_total - 1 else s
        else:
            src = n_total - 1
            nxt = n_total - 1
        g_root[0, s] = roots[src]
        l_poses[0, s] = poses[src]
        l_root[0, s] = local_root(src, nxt)

    has_global = np.zeros((1, slots), dtype=np.int32)
    has_local = np.zeros((1, slots), dtype=np.int32)
    has_poses = np.zeros((1, slots), dtype=np.int32)
    for s in range(slots):
        on = 1 if s < n_total else 0
        has_global[0, s] = on
        has_poses[0, s] = on
        has_local[0, s] = 0 if (s == 3 or s == n_total - 1) else on
    allowed = np.zeros((1, 11), dtype=np.int32)
    for count in allowed_tokens:
        assert 6 <= count <= 16, "the model generates 6 to 16 tokens of 4 poses"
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
    meta = {
        "heading_rad": heading,
        "pivot": pivot,
        "angle": angle,
        "aligned_context": aligned_context,
        "aligned_targets": aligned_targets,
    }
    return inputs, meta


# ------------------------------------------------------------------------- model output

def decode_output_frames(rest, pred, tokens):
    """Decode the raw output rows: boundary trim, 6D -> global rotations, FK positions."""
    raw = tokens * 4
    frames = []
    block_errors = []
    for t in range(BOUNDARY, raw - BOUNDARY):
        row = pred[t].astype(np.float64)
        roots = row[FRAME_ROOT]
        rot6d = row[FRAME_ROT].reshape(30, 6)
        rotations = np.stack([rot6d_to_matrix(rot6d[j]) for j in range(30)])
        positions = fk_positions(rest, rotations, roots[0:3])
        # The model's own 87-position block (ground-relative), for the diagnostic only.
        ground = np.array([roots[0], 0.0, roots[2]])
        block = row[FRAME_POS].reshape(29, 3) + ground
        block_errors.append(np.abs(positions[1:] - block))
        frames.append(Pose(rotations, positions))
    return frames, block_errors


def local_quats(pose):
    R = pose.rotations
    out = [None] * 30
    out[0] = mat_to_quat(R[0])
    for j in range(1, 30):
        out[j] = mat_to_quat(R[int(PARENTS[j])].T @ R[j])
    return out


def correct_endpoints(rest, frames, start_pose, end_pose):
    """The engine's endpoint correction (kernels.py compute/apply_endpoint_deltas)."""
    n = len(frames)
    ident = np.array([0.0, 0.0, 0.0, 1.0])
    loc = [local_quats(p) for p in frames]
    start_loc = local_quats(start_pose)
    end_loc = local_quats(end_pose)
    start_q = [quat_mul(quat_conj(loc[0][j]), start_loc[j]) for j in range(30)]
    end_q = [quat_mul(quat_conj(loc[-1][j]), end_loc[j]) for j in range(30)]
    start_p = start_pose.positions[0] - frames[0].positions[0]
    end_p = end_pose.positions[0] - frames[-1].positions[0]
    out = []
    for t in range(n):
        w = t / (n - 1)
        sw = 1.0 - w
        R = np.zeros((30, 3, 3))
        root_q = quat_mul(quat_mul(loc[t][0], quat_slerp(ident, start_q[0], sw)), quat_slerp(ident, end_q[0], w))
        R[0] = quat_to_mat(root_q)
        for j in range(1, 30):
            q = quat_mul(quat_mul(loc[t][j], quat_slerp(ident, start_q[j], sw)), quat_slerp(ident, end_q[j], w))
            R[j] = R[int(PARENTS[j])] @ quat_to_mat(q)
        hips = frames[t].positions[0] + start_p * sw + end_p * w
        out.append(Pose(R, fk_positions(rest, R, hips)))
    return out


def run_generation(session, rest, context, targets, allowed_tokens):
    inputs, meta = build_request(rest, context, targets, allowed_tokens)
    out_names = [o.name for o in session.get_outputs()]
    outputs = dict(zip(out_names, session.run(None, inputs)))
    pred = outputs["pred_global_motions"][0]
    tokens = int(outputs["pred_num_tokens"][0])
    raw = tokens * 4
    frames, block_errors = decode_output_frames(rest, pred, tokens)
    start_ref = meta["aligned_context"][-1]
    end_ref = meta["aligned_targets"][0]
    raw_start_pos = float(np.linalg.norm(frames[0].positions[0] - start_ref.positions[0]))
    raw_end_pos = float(np.linalg.norm(frames[-1].positions[0] - end_ref.positions[0]))
    raw_end_rot = max(rotation_angle_deg(frames[-1].rotations[j], end_ref.rotations[j]) for j in range(30))
    frames = correct_endpoints(rest, frames, start_ref, end_ref)
    angle = meta["angle"]
    pivot = meta["pivot"]
    world = [rotate_about_y(p, -angle, pivot) for p in frames]
    if block_errors:
        flat = np.concatenate([e.reshape(-1) for e in block_errors])
        block_max, block_mean = float(flat.max()), float(flat.mean())
    else:
        block_max = block_mean = 0.0
    info = {
        "tokens": tokens,
        "raw_frames": raw,
        "valid_frames": len(frames),
        "block_fk_error_max": block_max,
        "block_fk_error_mean": block_mean,
        "raw_start_pos_err": raw_start_pos,
        "raw_end_pos_err": raw_end_pos,
        "raw_end_rot_err": raw_end_rot,
    }
    return world, info


# ------------------------------------------------------------------ keyframe conversion

def keyframe_from_pose(rest, pose):
    norm = normalized_from_pose(rest, pose)
    rotations = {}
    for j in range(30):
        axis, degrees = mat_to_axis_angle(norm[j])
        if degrees < 0.01:
            continue
        rotations[SOMA30[j]] = {
            "axis": [round(float(axis[0]), 6), round(float(axis[1]), 6), round(float(axis[2]), 6)],
            "degrees": round(float(degrees), 4),
        }
    offset = pose.positions[0] - rest.P[0]
    return {
        "frame": 0,
        "rootOffset": [round(float(offset[0]), 4), round(float(offset[1]), 4), round(float(offset[2]), 4)],
        "rotations": rotations,
    }


def pose_from_keyframe(rest, keyframe):
    normalized = {}
    for name, value in keyframe["rotations"].items():
        axis = np.asarray(value["axis"], dtype=np.float64)
        normalized[name] = rot_axis(axis, float(value["degrees"]))
    return pose_from_normalized(rest, normalized, keyframe["rootOffset"])


def measure_conversion(rest, frames, keyframes):
    max_rot = 0.0
    max_pos = 0.0
    for pose, kf in zip(frames, keyframes):
        back = pose_from_keyframe(rest, kf)
        for j in range(30):
            max_rot = max(max_rot, rotation_angle_deg(pose.rotations[j], back.rotations[j]))
        max_pos = max(max_pos, float(np.abs(pose.positions - back.positions).max()))
    return max_rot, max_pos


# ------------------------------------------------------------------ pose authoring

def arm_l(down=0.0, forward=0.0):
    """Left arm from the T-pose: lower by `down` degrees (about Z), swing forward by `forward`."""
    return rot_axis((0, 1, 0), -forward) @ rot_axis((0, 0, 1), -down)


def arm_r(down=0.0, forward=0.0):
    return rot_axis((0, 1, 0), forward) @ rot_axis((0, 0, 1), down)


def forearm_l(bend=0.0):
    return rot_axis((0, 1, 0), -bend)


def forearm_r(bend=0.0):
    return rot_axis((0, 1, 0), bend)


def arms_on_thighs(swing=-10.0, down=88.0, bend=62.0):
    """Both arms lowered onto the thighs, for seated poses.

    A lowered arm swings forward about X (the lateral axis), not about Y: at 88 degrees down a
    turn about the vertical axis only twists the arm about its own length and moves the hand
    about 2 cm, which left the hands hanging outside the seat.  With this form the left wrist
    lands at (0.18, 0.61, 0.01) in `sit`, on the thigh.  `arm_l/arm_r(down, forward)` stays
    for raised arms such as `vault`.
    """
    return {
        "LeftArm": rot_axis((1, 0, 0), swing) @ rot_axis((0, 0, 1), -down),
        "RightArm": rot_axis((1, 0, 0), swing) @ rot_axis((0, 0, 1), down),
        "LeftForeArm": forearm_l(bend),
        "RightForeArm": forearm_r(bend),
    }


def leg(side, hip=0.0, knee=0.0, ankle=0.0):
    """hip: forward flexion; knee: flexion; ankle: dorsiflexion (all degrees)."""
    s = "Left" if side == "L" else "Right"
    return {
        s + "Leg": rot_axis((1, 0, 0), -hip),
        s + "Shin": rot_axis((1, 0, 0), knee),
        s + "Foot": rot_axis((1, 0, 0), -ankle),
    }


def spine(lean=0.0, neck=0.0, head=0.0):
    """Forward lean spread over the three spine joints; neck/head counter-rotate."""
    return {
        "Spine1": rot_axis((1, 0, 0), lean * 0.5),
        "Spine2": rot_axis((1, 0, 0), lean * 0.35),
        "Chest": rot_axis((1, 0, 0), lean * 0.15),
        "Neck1": rot_axis((1, 0, 0), neck),
        "Head": rot_axis((1, 0, 0), head),
    }


def pose_table():
    """The authored target poses: rest-normalised rotations (degrees) + root placement.

    Each entry maps to {"spec": {joint: 3x3}, "xz": (x, z) root offset, "ground": bool,
    "y": explicit root offset y or None}. Grounded poses solve the root height so the
    lowest foot joint keeps its rest height (the lowest sole proxy rests on y = 0).
    """
    table = {}
    table["stand"] = {
        "xz": (0.0, 0.0), "ground": True,
        "labels": "arms at the sides, slight knee bend",
        "spec": {
            "LeftArm": arm_l(down=78), "RightArm": arm_r(down=78),
            "LeftForeArm": forearm_l(12), "RightForeArm": forearm_r(12),
            **leg("L", hip=2, knee=4, ankle=2), **leg("R", hip=2, knee=4, ankle=2),
        },
    }
    table["sit"] = {
        "xz": (0.0, -0.28), "ground": True, "lift": 0.03,
        "labels": "chair sit: hips lowered and back, thighs sloping 15 deg down, shins vertical, feet flat, hands on thighs",
        "spec": {
            **spine(lean=7, neck=-3, head=-2),
            **leg("L", hip=75, knee=75, ankle=2), **leg("R", hip=75, knee=75, ankle=2),
            **arms_on_thighs(),
        },
    }
    table["lean"] = {
        "xz": (0.0, 0.0), "ground": True, "lift": 0.01,
        "spec": {
            "Hips": rot_axis((1, 0, 0), 24),
            **spine(lean=36),
            **leg("L", hip=100, knee=100, ankle=24), **leg("R", hip=100, knee=100, ankle=24),
            **arms_on_thighs(),
        },
    }
    table["duck"] = {
        "xz": (0.0, 0.0), "ground": True, "lift": 0.02,
        "labels": "deep crouch: knees ~125 deg, torso leaned forward, arms forward",
        "spec": {
            **spine(lean=42, neck=-18, head=-14),
            **leg("L", hip=77, knee=110, ankle=36), **leg("R", hip=77, knee=110, ankle=36),
            "LeftArm": arm_l(down=62, forward=42), "RightArm": arm_r(down=62, forward=42),
            "LeftForeArm": forearm_l(40), "RightForeArm": forearm_r(40),
        },
    }
    table["vault"] = {
        "xz": (0.0, 0.75), "ground": False, "y": 0.16,
        "labels": "vault: torso pitched ~50 deg, hands forward at ~1 m, knees tucked",
        "spec": {
            **spine(lean=50, neck=-26, head=-20),
            **leg("L", hip=78, knee=108, ankle=8), **leg("R", hip=78, knee=108, ankle=8),
            "LeftArm": arm_l(down=22, forward=96), "RightArm": arm_r(down=22, forward=96),
            "LeftForeArm": forearm_l(8), "RightForeArm": forearm_r(8),
        },
    }
    table["vault_apex"] = {
        "xz": (0.0, 0.0), "ground": False, "y": 0.307,
        "labels": "vault apex: hips over the box at 1.32 m, knees tucked, arms trailing",
        "spec": {
            **spine(lean=38, neck=-18, head=-14),
            **leg("L", hip=100, knee=130, ankle=10), **leg("R", hip=100, knee=130, ankle=10),
            "LeftArm": arm_l(down=60, forward=20), "RightArm": arm_r(down=60, forward=20),
            "LeftForeArm": forearm_l(10), "RightForeArm": forearm_r(10),
        },
    }
    table["vault_plant"] = {
        "xz": (0.0, 0.0), "ground": False, "y": 0.01,
        "labels": "vault plant: hands on the box top 0.80 m, hips behind, knees tucked",
        "spec": {
            **spine(lean=50, neck=-26, head=-20),
            **leg("L", hip=100, knee=150, ankle=0), **leg("R", hip=100, knee=150, ankle=0),
            "LeftArm": arm_l(down=22, forward=96), "RightArm": arm_r(down=22, forward=96),
            "LeftForeArm": forearm_l(8), "RightForeArm": forearm_r(8),
        },
    }
    table["lying"] = {
        "xz": (0.0, 0.0), "ground": False, "y": -0.872,
        "labels": "supine on the floor: hips rotated -90 deg about X, arms slightly out, legs straight",
        "spec": {
            "Hips": rot_axis((1, 0, 0), -90),
            "LeftArm": arm_l(down=12), "RightArm": arm_r(down=12),
            "LeftForeArm": forearm_l(8), "RightForeArm": forearm_r(8),
        },
    }
    table["one_leg"] = {
        "xz": (0.10, 0.0), "ground": True,
        "labels": "one-leg stand: left leg straight, right hip flexed 70 deg and knee flexed 95 deg, arms out",
        "spec": {
            "LeftArm": arm_l(down=48), "RightArm": arm_r(down=48),
            "LeftForeArm": forearm_l(14), "RightForeArm": forearm_r(14),
            **leg("L"), **leg("R", hip=70, knee=95, ankle=8),
        },
    }
    table["sit_floor"] = {
        "xz": (0.0, 0.0), "ground": False, "y": -0.872,
        "labels": "sit on the floor: hips on the ground, legs extended forward, hands on the floor beside the hips",
        "spec": {
            "Hips": rot_axis((1, 0, 0), -10),
            **spine(lean=8, neck=4),
            **leg("L", hip=86, knee=10, ankle=0), **leg("R", hip=86, knee=10, ankle=0),
            "LeftArm": arm_l(down=72), "RightArm": arm_r(down=72),
            "LeftForeArm": forearm_l(18), "RightForeArm": forearm_r(18),
        },
    }
    table["knees_up"] = {
        "xz": (0.0, 0.0), "ground": False, "y": -0.872,
        "labels": "sit on the floor with the knees up: feet flat on the floor near the hips, torso upright, hands beside the hips",
        "spec": {
            "Hips": rot_axis((1, 0, 0), -10),
            **spine(lean=22, neck=4),
            **leg("L", hip=145, knee=140, ankle=0), **leg("R", hip=145, knee=140, ankle=0),
            "LeftArm": arm_l(down=74), "RightArm": arm_r(down=74),
            "LeftForeArm": forearm_l(18), "RightForeArm": forearm_r(18),
        },
    }
    table["recline"] = {
        "xz": (0.0, 0.0), "ground": False, "y": -0.872,
        "labels": "recline on the floor between sitting and lying: hips rotated -50 deg about X, knees bent, hands propping beside the hips",
        "spec": {
            "Hips": rot_axis((1, 0, 0), -50),
            **spine(lean=12, neck=2),
            **leg("L", hip=62, knee=45, ankle=0), **leg("R", hip=62, knee=45, ankle=0),
            "LeftArm": arm_l(down=80), "RightArm": arm_r(down=80),
            "LeftForeArm": forearm_l(20), "RightForeArm": forearm_r(20),
        },
    }
    return table


def ground_shift(rest, pose):
    """Vertical shift that puts the lowest foot joint back at its rest height."""
    return -min(float(pose.positions[j, 1] - rest.P[j, 1]) for j in FOOT_JOINTS)


def ankle_forward(pose):
    """Mean ankle position along the forward axis (metres)."""
    return float(0.5 * (pose.positions[JOINT["LeftFoot"], 2] + pose.positions[JOINT["RightFoot"], 2]))


# Approximate segment masses (fraction of body mass) and centres, after Dempster / Winter:
# (name, mass, proximal joint, distal joint, centre fraction from the proximal joint).
SEGMENTS = (
    ("head", 0.081, 5, 4, 0.5),
    ("trunk", 0.497, 0, 3, 0.55),
    ("upper arm left", 0.028, 11, 12, 0.436),
    ("upper arm right", 0.028, 17, 18, 0.436),
    ("forearm left", 0.016, 12, 13, 0.430),
    ("forearm right", 0.016, 18, 19, 0.430),
    ("hand left", 0.006, 13, 15, 0.5),
    ("hand right", 0.006, 19, 21, 0.5),
    ("thigh left", 0.100, 22, 23, 0.433),
    ("thigh right", 0.100, 26, 27, 0.433),
    ("shin left", 0.0465, 23, 24, 0.433),
    ("shin right", 0.0465, 27, 28, 0.433),
    ("foot left", 0.0145, 24, 25, 0.5),
    ("foot right", 0.0145, 28, 29, 0.5),
)


def centre_of_mass(pose):
    """Whole-body centre of mass from SEGMENTS (an approximate balance check, not a measurement)."""
    P = pose.positions
    total = np.zeros(3)
    for _name, mass, proximal, distal, fraction in SEGMENTS:
        total = total + mass * (P[proximal] + fraction * (P[distal] - P[proximal]))
    return total


def heel_z(pose):
    """Forward position of the heels: a quarter of the foot length behind the ankle joints."""
    P = pose.positions
    heels = [P[ankle] - 0.25 * (P[toe] - P[ankle])
             for ankle, toe in ((JOINT["LeftFoot"], JOINT["LeftToeBase"]), (JOINT["RightFoot"], JOINT["RightToeBase"]))]
    return float(0.5 * (heels[0][2] + heels[1][2]))


def build_poses(rest):
    poses = {}
    for name, entry in pose_table().items():
        xz = entry["xz"]
        if entry.get("ground", False):
            pose = pose_from_normalized(rest, entry["spec"], (xz[0], 0.0, xz[1]))
            pose = translate(pose, (0.0, ground_shift(rest, pose) + entry.get("lift", 0.0), 0.0))
        else:
            pose = pose_from_normalized(rest, entry["spec"], (xz[0], entry.get("y", 0.0), xz[1]))
        poses[name] = pose
    # The lean pose is the half-way pose of sitting down and standing up: its feet stay where
    # the seated feet are (the sit pose's ankles), which puts the hips above the front edge of
    # chair A at z -0.07 (the seat box is 0.42 m deep and centred at z -0.28).
    lean = poses["lean"]
    poses["lean"] = translate(lean, (0.0, 0.0, ankle_forward(poses["sit"]) - ankle_forward(lean)))
    # The chair moved 0.85 m to the character's left and yawed 25 degrees.
    poses["sit_moved"] = transform_pose(poses["sit"], 25.0, (0.85, 0.0, 0.0))
    poses["lean_b"] = transform_pose(poses["lean"], 25.0, (0.85, 0.0, 0.0))
    # Standing up from chair A: the feet stay where the seated pose left them (ankle z 0.179,
    # standing ankle z 0.027, so the stand pose moves +0.152 m forward).
    poses["stand_at_a"] = transform_pose(poses["stand"], 0.0, (0.0, 0.0, 0.152))
    # The same standing pose moved with chair B.
    poses["stand_at_b"] = transform_pose(poses["stand_at_a"], 25.0, (0.85, 0.0, 0.0))
    # Parkour: the duck at the bar, the vault plant on the box, the landing and the end stand.
    duck = poses["duck"]
    poses["duck_bar"] = translate(duck, (0.0, 0.0, PARKOUR_BAR_Z - float(duck.positions[0][2])))
    vp = poses["vault_plant"]
    hand_z = 0.5 * (float(vp.positions[JOINT["LeftHand"]][2]) + float(vp.positions[JOINT["RightHand"]][2]))
    poses["vault_box"] = translate(vp, (0.0, 0.0, PARKOUR_BOX_Z - hand_z))
    va = poses["vault_apex"]
    poses["vault_apex"] = translate(va, (0.0, 0.0, PARKOUR_BOX_Z + 0.05 - float(va.positions[0][2])))
    poses["stand_land"] = transform_pose(poses["stand"], 0.0, (0.0, 0.0, PARKOUR_LAND_Z))
    poses["stand_end"] = transform_pose(poses["stand"], 0.0, (0.0, 0.0, PARKOUR_END_Z))
    poses.update(build_targets(rest, poses))
    return poses


def blend_pose(rest, a, b, w):
    """Rest-normalised slerp between two poses, with a linear root offset."""
    na = normalized_from_pose(rest, a)
    nb = normalized_from_pose(rest, b)
    normalized = {}
    for j in range(30):
        normalized[SOMA30[j]] = quat_to_mat(quat_slerp(mat_to_quat(na[j]), mat_to_quat(nb[j]), w))
    root = (1.0 - w) * (a.positions[0] - rest.P[0]) + w * (b.positions[0] - rest.P[0])
    return pose_from_normalized(rest, normalized, root)


def pose_at_frame(rest, keys, frame):
    """The pose at `frame` of a key-pose sequence [(frame, pose), ...], slerped between keys."""
    if frame <= keys[0][0]:
        return keys[0][1]
    for (f0, p0), (f1, p1) in zip(keys, keys[1:]):
        if frame <= f1:
            if frame == f1:
                return p1
            return blend_pose(rest, p0, p1, (frame - f0) / float(f1 - f0))
    return keys[-1][1]


def sample_key_poses(rest, keys, start, count=WINDOW):
    """`count` poses one frame (1/30 s) apart from a key-pose sequence, starting at `start`."""
    return [pose_at_frame(rest, keys, start + i) for i in range(count)]


def place_window(rest, window_poses, heading_deg, root_xz):
    """Turn a window so its first pose reads heading_deg, then move its first root to root_xz.

    heading_deg follows MATH E3 (0 faces +Z, 90 faces +X); root_xz is in metres from the SOMA
    hips rest position.
    """
    yaw = math.radians(heading_deg) - heading_rad(window_poses[0].positions)
    turned = [rotate_about_y(p, yaw, np.zeros(3)) for p in window_poses]
    off = turned[0].positions[0] - rest.P[0]
    shift = (root_xz[0] - off[0], 0.0, root_xz[1] - off[2])
    return [translate(p, shift) for p in turned]


def source_clip_poses(rest):
    """Our own authored walk cycle, as poses (tools/visual-clip-generator/source-clip-demo.json)."""
    with open(SOURCE_CLIP, encoding="utf-8") as f:
        doc = json.load(f)
    return [pose_from_keyframe(rest, kf) for kf in doc["keyframes"]]


def window(name):
    """The pose names of a 4-pose pass-through target (see build_targets)."""
    return [f"{name}_{i}" for i in range(WINDOW)]


def build_targets(rest, poses):
    """The 4-pose pass-through target windows, by name.

    A window is four poses 1/30 s apart: MotionBricks' target token where four poses are passed
    through and one pose stops.  A walking target takes a four-frame window of our own walk
    cycle; the others are four samples of a short authored key-pose sequence that starts at
    the anchor pose.
    """
    out = {}
    # Sitting down at chair A: stand -> lean (the anchor) -> sit, SIT_DOWN_FRAMES per key.
    sit_down_a = [(0, poses["stand"]), (SIT_DOWN_FRAMES, poses["lean"]),
                  (2 * SIT_DOWN_FRAMES, poses["sit"])]
    for i, pose in enumerate(sample_key_poses(rest, sit_down_a, SIT_DOWN_FRAMES)):
        out[f"to_sit_a_{i}"] = pose
    # The side step to chair B: our own walk cycle at the frame the left foot lands with the
    # weight between the feet, four frames from there, facing SIDE_STEP_HEADING.
    clip = source_clip_poses(rest)
    side_step = place_window(rest, clip[SIDE_STEP_FRAME:SIDE_STEP_FRAME + WINDOW],
                             SIDE_STEP_HEADING, SIDE_STEP_ROOT)
    for i, pose in enumerate(side_step):
        out[f"side_step_{i}"] = pose
    # Standing up at chair A: the anchor is stand_at_a; the next three poses start the side step.
    stand_up_a = [(0, poses["stand_at_a"]), (SIT_DOWN_FRAMES, side_step[0])]
    for i, pose in enumerate(sample_key_poses(rest, stand_up_a, 0)):
        out[f"to_stand_a_{i}"] = pose
    # At chair B: stand_at_b -> lean_b -> sit_moved, SIT_DOWN_FRAMES per key.  The stand window
    # is the sequence at frame 0, the sit window the same sequence at frame SIT_DOWN_FRAMES.
    sit_down_b = [(0, poses["stand_at_b"]), (SIT_DOWN_FRAMES, poses["lean_b"]),
                  (2 * SIT_DOWN_FRAMES, poses["sit_moved"])]
    stand_b_keys = [(0, poses["stand_at_b"]), (6, poses["lean_b"]), (12, poses["sit_moved"])]
    for i, pose in enumerate(sample_key_poses(rest, stand_b_keys, 0)):
        out[f"stand_at_b_{i}"] = pose
    for i, pose in enumerate(sample_key_poses(rest, sit_down_b, SIT_DOWN_FRAMES)):
        out[f"to_sit_b_{i}"] = pose
    # Parkour: four-frame walk windows along +Z, and the duck entry / duck under windows
    # (the duck pose advanced 0.03 m per pose, 0.9 m/s).
    walk = source_clip_poses(rest)[SIDE_STEP_FRAME:SIDE_STEP_FRAME + WINDOW]
    for name, z in PARKOUR_WALKS:
        for i, pose in enumerate(place_window(rest, walk, 0.0, (0.0, z))):
            out[f"{name}_{i}"] = pose
    for name, z in (("duck_entry", 1.45), ("duck_under", 2.55)):
        for i in range(WINDOW):
            out[f"{name}_{i}"] = translate(poses["duck_bar"], (0.0, 0.0, z - PARKOUR_BAR_Z + i * 0.03))
    # Pose puppet: the recline transition (sit_floor <-> lying) is split by the recline
    # pose, which anchors a four-pose window carrying the velocity toward the end pose (the
    # moving_chair to_sit_a pattern): sit_floor -> recline -> lying -> recline -> sit_floor.
    # The knees-up pose is a stop target with an early hand-over instead (stand -> knees_up ->
    # sit_floor -> ... -> sit_floor -> knees_up -> one_leg): a pass-through window there left
    # a step-boundary speed dip on SOMA, a stop target did not.
    for name, anchor, end in (
        ("to_recline", "recline", "lying"),
        ("to_recover", "recline", "sit_floor"),
    ):
        keys = [(0, poses[anchor]), (SIT_DOWN_FRAMES, poses[end])]
        for i, pose in enumerate(sample_key_poses(rest, keys, 0)):
            out[f"{name}_{i}"] = pose
    return out


# ------------------------------------------------------------------------- the clips

def build_clips(poses):
    """Each clip is a list of steps: context pose names (or None = chain), target names, early.

    `targets` names one pose (stop at it) or four poses (pass through them, 1/30 s apart).
    `early` is MotionBricks' "Transition Early By": the last frames of the generation are
    dropped and the next step continues from the frames that were played.
    """
    stand = ["stand", "stand", "stand", "stand"]
    return {
        "pose_puppet": {
            "description": "Pose puppet: the standing context is held for four frames, then the character sits down on the floor through the knees-up pose, reclines onto its back through the recline, rises through the recline and sits on the floor again, gathers through the knees-up pose and rises to a one-leg stand; the knees-up intermediate geometry is a stop target with an early hand-over and the recline intermediate geometry anchors a four-pose pass-through window.",
            "steps": [
                {"name": "to_knees", "context": stand, "targets": ["knees_up"], "early": 10},
                {"name": "sit_floor", "context": None, "targets": ["sit_floor"]},
                {"name": "to_recline", "context": None, "targets": window("to_recline"), "early": 10},
                {"name": "lying", "context": None, "targets": ["lying"]},
                {"name": "to_recover", "context": None, "targets": window("to_recover"), "early": 10},
                {"name": "sit_floor_up", "context": None, "targets": ["sit_floor"]},
                {"name": "to_knees_up", "context": None, "targets": ["knees_up"], "early": 10},
                {"name": "one_leg", "context": None, "targets": ["one_leg"]},
            ],
            "phases": [
                {"name": "stand", "firstFrame": 0, "lastFrame": 3, "planted": ["leftFoot", "leftToes", "rightFoot", "rightToes"]},
            ],
        },
        "moving_chair": {
            "description": "Moving chair: the character stands in front of chair A and leans over the seat (to_sit_a), sits (sit), leans over its feet (to_stand_a), side-steps to chair B (side_step), stands in front of it (stand_at_b), leans over its seat (to_sit_b) and sits on chair B (sit_moved). Between the two sits the chair target moves 0.85 m to the character's left and yaws 25 degrees.",
            "steps": [
                {"name": "to_sit_a", "context": stand, "targets": window("to_sit_a"), "early": 10},
                {"name": "sit", "context": None, "targets": ["sit"], "early": 0},
                {"name": "to_stand_a", "context": None, "targets": window("to_stand_a"), "early": 4},
                {"name": "side_step", "context": None, "targets": window("side_step"), "early": 6},
                {"name": "stand_at_b", "context": None, "targets": window("stand_at_b"), "early": 6},
                {"name": "to_sit_b", "context": None, "targets": window("to_sit_b"), "early": 10},
                {"name": "sit_moved", "context": None, "targets": ["sit_moved"], "early": 0, "tokens": (8, 9)},
            ],
            "phases": [],
        },
        "parkour": {
            "description": "Parkour: walk in, duck under the bar at z 2.0, run up past the vault box at z 5.5 with a hand on its top, land and stop near z 7 (no seat).",
            "steps": [
                {"name": "walk_in_a", "context": stand, "targets": window("walk_in_a")},
                {"name": "walk_in_b", "context": None, "targets": window("walk_in_b")},
                {"name": "to_duck", "context": None, "targets": window("duck_entry")},
                {"name": "duck_under", "context": None, "targets": window("duck_under")},
                {"name": "run_a", "context": None, "targets": window("run_a")},
                {"name": "run_b", "context": None, "targets": window("run_b")},
                {"name": "run_c", "context": None, "targets": window("run_c")},
                {"name": "vault", "context": None, "targets": ["vault_box"]},
                {"name": "land", "context": None, "targets": ["stand_land"]},
                {"name": "stand", "context": None, "targets": ["stand_end"]},
            ],
            "phases": [],
        },
    }


def run_clip(session, rest, poses, spec, allowed_tokens, verbose=True):
    frames_out = []
    steps_report = []
    for step in spec["steps"]:
        if step["context"] is not None:
            context = [poses[n] for n in step["context"]]
        else:
            context = frames_out[-4:]
        targets = [poses[n] for n in step["targets"]]  # 4 poses 1/30 s apart to pass through, 1 to stop
        world, info = run_generation(session, rest, context, targets, step.get("tokens", allowed_tokens))
        if frames_out:
            world = world[1:]  # the first frame is the previous last frame (endpoint correction)
        early = step.get("early", 0)  # MotionBricks' "Transition Early By"
        assert 0 <= early < len(world), "early must leave at least one frame of the generation"
        if early:
            world = world[:-early]
        frames_out.extend(world)
        info["step"] = step["name"]
        info["context"] = step["context"] if step["context"] is not None else ["chained"] * 4
        info["targets"] = step["targets"]
        info["early"] = early
        info["total_frames"] = len(frames_out)
        steps_report.append(info)
        if verbose:
            print(f"  step {step['name']:18s} tokens {info['tokens']:2d} raw {info['raw_frames']:2d} valid {info['valid_frames']:2d} early {early:2d} "
                  f"chained_total {len(frames_out):3d}  block FK err max {info['block_fk_error_max']:.4f} m mean {info['block_fk_error_mean']:.4f} m"
                  f"  raw endpoint err: start {info['raw_start_pos_err']*1000:.1f} mm end {info['raw_end_pos_err']*1000:.1f} mm / {info['raw_end_rot_err']:.1f} deg")
            sys.stdout.flush()
    return frames_out, steps_report


def write_clip(path, name, description, frames, rest, phases, captures):
    keyframes = []
    for frame, pose in enumerate(frames):
        kf = keyframe_from_pose(rest, pose)
        kf["frame"] = frame
        keyframes.append(kf)
    doc = {
        "name": name,
        "description": description,
        "rotationConvention": "A keyframe maps a SOMA joint name to an axis-angle in degrees. The rotation is the joint's rest-normalised rotation in the SOMA rest-world frame (the parent chain composes down the hierarchy); a joint not listed is at rest (identity).",
        "rootOffset": "Metres (x, y, z), added to the SOMA hips rest position. +Z is the model's forward, +Y is up.",
        "fps": 30,
        "frameCount": len(keyframes),
        "keyframes": keyframes,
        "phases": phases,
        "captures": captures,
    }
    with open(path, "w", encoding="utf-8") as f:
        json.dump(doc, f, ensure_ascii=True, separators=(",", ":"))
        f.write("\n")
    return keyframes


def default_captures(name, frame_count, steps_report):
    """Capture frames: the last frame of each generation (a target reached) plus the
    midpoint of the first transition."""
    ends = [s["total_frames"] - 1 for s in steps_report]
    captures = [{"name": "start", "frame": 0}]
    first_len = steps_report[0]["total_frames"]
    if first_len > 1:
        captures.append({"name": "first_transition_mid", "frame": first_len // 2})
    for step, end in zip(steps_report, ends):
        label = step["targets"][0] if len(step["targets"]) == 1 else step["step"]
        captures.append({"name": label, "frame": end})
    return captures


def main():
    parser = argparse.ArgumentParser(description="Generate the MotionBricks demo clips.")
    parser.add_argument("--model", default=os.environ.get("MOTIONBRICKS_ONNX", ""), help="path to mmm_v6_soma_fp32.onnx")
    parser.add_argument("--out", default=None, help="output directory (default tools/visual-clip-generator/demo-clips)")
    parser.add_argument("--clip", choices=["pose_puppet", "moving_chair", "parkour", "all"], default="all")
    parser.add_argument("--tokens", default=None, help="comma-separated allowed token counts (default 8..16)")
    parser.add_argument("--poses", action="store_true", help="print the authored pose table and exit")
    args = parser.parse_args()

    rest = build_rest()
    poses = build_poses(rest)

    if args.poses:
        print_pose_table(rest, poses)
        return

    if not args.model or not os.path.isfile(args.model):
        parser.error("--model is required (or set MOTIONBRICKS_ONNX)")

    import onnxruntime as ort

    allowed = tuple(int(x) for x in args.tokens.split(",")) if args.tokens else DEFAULT_TOKEN_COUNTS
    repo_root = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
    out_dir = args.out or os.path.join(repo_root, "tools", "visual-clip-generator", "demo-clips")
    os.makedirs(out_dir, exist_ok=True)

    session = ort.InferenceSession(args.model, providers=["CPUExecutionProvider"])
    clips = build_clips(poses)
    names = [args.clip] if args.clip != "all" else ["pose_puppet", "moving_chair", "parkour"]
    for name in names:
        spec = clips[name]
        print(f"clip {name}")
        sys.stdout.flush()
        frames, steps = run_clip(session, rest, poses, spec, allowed)
        phases = list(spec.get("phases", []))
        if phases:
            phases = [phases[0]]
        captures = default_captures(name, len(frames), steps)
        path = os.path.join(out_dir, name + ".json")
        keyframes = write_clip(path, name, spec["description"], frames, rest, phases, captures)
        max_rot, max_pos = measure_conversion(rest, frames, keyframes)
        print(f"  wrote {path}: {len(frames)} frames; keyframe round trip max rotation {max_rot:.6f} deg, max position {max_pos:.3e} m")


def print_pose_table(rest, poses):
    print("authored poses (FK on the SOMA rest skeleton; joint heights in metres)")
    for name, entry in pose_table().items():
        pose = poses[name]
        off = pose.positions[0] - rest.P[0]
        head = pose.positions[JOINT["Head"]]
        hand = 0.5 * (pose.positions[JOINT["LeftHand"]] + pose.positions[JOINT["RightHand"]])
        toe = min(pose.positions[JOINT["LeftToeBase"]][1], pose.positions[JOINT["RightToeBase"]][1])
        print(f"  {name:10s} rootOffset ({off[0]:6.3f}, {off[1]:6.3f}, {off[2]:6.3f})  head y {head[1]:5.3f}  hands ({hand[0]:6.2f}, {hand[1]:5.2f}, {hand[2]:5.2f})  lowest toe y {toe:5.3f}  [{entry['labels']}]")
    for name in ("sit_moved", "stand_at_a", "stand_at_b", "lean_b", "sit_ahead"):
        pose = poses[name]
        off = pose.positions[0] - rest.P[0]
        print(f"  {name:10s} rootOffset ({off[0]:6.3f}, {off[1]:6.3f}, {off[2]:6.3f})")


if __name__ == "__main__":
    main()
