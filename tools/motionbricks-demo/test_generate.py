#!/usr/bin/env python3
"""Unit tests for the MotionBricks demo generator, without the ONNX model.

Run from the repository root:

    uv run --with numpy python -m unittest discover -s tools/motionbricks-demo -p "test_*.py" -v

The generations here come from stand-in functions: they return fixed frames and record what
they were called with, so nothing needs onnxruntime or the model.
"""

import math
import os
import sys
import unittest

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate as g


class StandIn:
    """A stand-in for run_generation: no model, `frames` marker frames per generation."""

    def __init__(self, frames=10):
        self.frames = frames
        self.calls = []

    def __call__(self, session, rest, context, targets, allowed_tokens):
        self.calls.append({"context": list(context), "targets": list(targets),
                           "allowed_tokens": allowed_tokens})
        generation = len(self.calls)
        world = [(generation, i) for i in range(self.frames)]
        info = {"tokens": self.frames // 4, "raw_frames": self.frames, "valid_frames": self.frames,
                "block_fk_error_max": 0.0, "block_fk_error_mean": 0.0,
                "raw_start_pos_err": 0.0, "raw_end_pos_err": 0.0, "raw_end_rot_err": 0.0}
        return world, info


class GeneratorTestCase(unittest.TestCase):
    """The rest skeleton and the authored poses, built once for the whole module."""

    @classmethod
    def setUpClass(cls):
        cls.rest = g.build_rest()
        cls.poses = g.build_poses(cls.rest)

    def root_offset(self, pose):
        return pose.positions[0] - self.rest.P[0]

    def run_with_stand_in(self, spec, stand_in, allowed=None):
        original = g.run_generation
        g.run_generation = stand_in
        try:
            return g.run_clip(None, self.rest, self.poses, spec,
                              g.DEFAULT_TOKEN_COUNTS if allowed is None else allowed, verbose=False)
        finally:
            g.run_generation = original


class TargetTokenTests(GeneratorTestCase):
    """Four target poses pass through, one stops; the repeat is dropped; early hand-over."""

    def test_a_four_pose_target_passes_four_poses_and_a_stop_target_one(self):
        stand_in = StandIn(frames=8)
        spec = {"steps": [
            {"name": "to_sit_a", "context": ["stand"] * 4, "targets": g.window("to_sit_a")},
            {"name": "sit", "context": None, "targets": ["sit"]},
        ]}
        self.run_with_stand_in(spec, stand_in)
        self.assertEqual([id(p) for p in stand_in.calls[0]["targets"]],
                         [id(self.poses[n]) for n in g.window("to_sit_a")])
        self.assertEqual(len(stand_in.calls[0]["targets"]), 4)
        self.assertEqual(len(stand_in.calls[1]["targets"]), 1)
        self.assertIs(stand_in.calls[1]["targets"][0], self.poses["sit"])

    def test_chained_steps_drop_the_repeated_first_frame(self):
        stand_in = StandIn(frames=10)
        spec = {"steps": [
            {"name": "one", "context": ["stand"] * 4, "targets": ["sit"]},
            {"name": "two", "context": None, "targets": ["sit_moved"]},
        ]}
        frames, report = self.run_with_stand_in(spec, stand_in)
        self.assertEqual([r["total_frames"] for r in report], [10, 19])
        self.assertEqual(frames, [(1, i) for i in range(10)] + [(2, i) for i in range(1, 10)])
        self.assertEqual(stand_in.calls[1]["context"], [(1, i) for i in range(6, 10)])

    def test_early_hand_over_drops_the_last_frames_and_chains_from_the_kept_ones(self):
        stand_in = StandIn(frames=12)
        spec = {"steps": [
            {"name": "one", "context": ["stand"] * 4, "targets": ["sit"], "early": 5},
            {"name": "two", "context": None, "targets": ["sit_moved"], "early": 2},
        ]}
        frames, report = self.run_with_stand_in(spec, stand_in)
        self.assertEqual([r["early"] for r in report], [5, 2])
        self.assertEqual([r["total_frames"] for r in report], [7, 16])
        self.assertEqual(frames, [(1, i) for i in range(7)] + [(2, i) for i in range(1, 10)])
        self.assertEqual(stand_in.calls[1]["context"], [(1, i) for i in range(3, 7)])
        self.assertEqual(len(frames), 7 + 9)

    def test_a_step_may_override_the_allowed_token_counts(self):
        stand_in = StandIn(frames=8)
        spec = {"steps": [
            {"name": "one", "context": ["stand"] * 4, "targets": ["sit"], "tokens": (12, 16)},
            {"name": "two", "context": None, "targets": ["sit_moved"]},
        ]}
        self.run_with_stand_in(spec, stand_in, allowed=(8, 16))
        self.assertEqual(stand_in.calls[0]["allowed_tokens"], (12, 16))
        self.assertEqual(stand_in.calls[1]["allowed_tokens"], (8, 16))

    def test_a_target_window_fills_the_root_velocity_of_its_first_three_slots(self):
        context = [self.poses["stand"]] * 4
        targets = [self.poses[n] for n in g.window("to_sit_a")]
        inputs, meta = g.build_request(self.rest, context, targets, g.DEFAULT_TOKEN_COUNTS)
        self.assertEqual(inputs["has_global_root_values"][0].tolist(), [1] * 8)
        self.assertEqual(inputs["has_local_poses"][0].tolist(), [1] * 8)
        self.assertEqual(inputs["has_local_root_values"][0].tolist(), [1, 1, 1, 0, 1, 1, 1, 0])
        roots = [g.encode_features(self.rest, p)[0] for p in meta["aligned_targets"]]
        thetas = [g.encode_features(self.rest, p)[2] for p in meta["aligned_targets"]]
        expected = [g.wrap_angle(thetas[1] - thetas[0]) * g.SAMPLE_RATE,
                    (roots[1][0] - roots[0][0]) * g.SAMPLE_RATE,
                    (roots[1][2] - roots[0][2]) * g.SAMPLE_RATE,
                    roots[0][1]]
        np.testing.assert_allclose(inputs["local_root_values"][0][4], expected, atol=1e-3)
        # the fourth target slot has no root velocity (mask 0): its first three entries are zero
        np.testing.assert_allclose(inputs["local_root_values"][0][7][:3], 0.0, atol=1e-9)
        single, _ = g.build_request(self.rest, context, [self.poses["sit"]], g.DEFAULT_TOKEN_COUNTS)
        self.assertEqual(single["has_local_root_values"][0].tolist(), [1, 1, 1, 0, 0, 0, 0, 0])
        self.assertEqual(single["has_global_root_values"][0].tolist(), [1, 1, 1, 1, 1, 0, 0, 0])

    def test_allowed_token_counts_go_up_to_16(self):
        self.assertEqual(g.DEFAULT_TOKEN_COUNTS, tuple(range(8, 17)))
        context = [self.poses["stand"]] * 4
        inputs, _ = g.build_request(self.rest, context, [self.poses["sit"]], g.DEFAULT_TOKEN_COUNTS)
        allowed = inputs["allowed_pred_num_tokens"][0].tolist()
        self.assertEqual(len(allowed), 11)
        self.assertEqual(allowed, [0, 0, 1, 1, 1, 1, 1, 1, 1, 1, 1])
        with self.assertRaises(AssertionError):
            g.build_request(self.rest, context, [self.poses["sit"]], (17,))
        with self.assertRaises(AssertionError):
            g.build_request(self.rest, context, [self.poses["sit"]], (5,))


class PlanTests(GeneratorTestCase):
    """The clip plans run end to end through a stand-in that builds the real model request."""

    def run_plan(self, clip, frames=20):
        requests = []

        def stand_in(session, rest, context, targets, allowed_tokens):
            inputs, _meta = g.build_request(rest, context, targets, allowed_tokens)
            requests.append(inputs)
            last = targets[-1]
            world = [g.Pose(last.rotations, last.positions + np.array([0.0, 0.0, 0.001 * i]))
                     for i in range(frames)]
            info = {"tokens": frames // 4, "raw_frames": frames, "valid_frames": frames,
                    "block_fk_error_max": 0.0, "block_fk_error_mean": 0.0,
                    "raw_start_pos_err": 0.0, "raw_end_pos_err": 0.0, "raw_end_rot_err": 0.0}
            return world, info

        frames_out, report = self.run_with_stand_in(g.build_clips(self.poses)[clip], stand_in)
        return frames_out, report, requests

    def test_moving_chair_runs_with_stand_in_generations(self):
        frames, report, requests = self.run_plan("moving_chair")
        self.assertEqual(len(requests), 7)
        # 10 kept frames for the first step, then 19, 15, 13, 13, 9 and 19 after the drops and trims
        self.assertEqual([r["total_frames"] for r in report], [10, 29, 44, 57, 70, 79, 98])
        self.assertEqual(len(frames), 98)
        self.assertEqual([int(r["has_global_root_values"][0].sum()) for r in requests],
                         [8, 5, 8, 8, 8, 8, 5])
        # a four-pose target fills the root velocity of its first three slots; a stop target has none
        self.assertEqual([r["has_local_root_values"][0].tolist()[4:] for r in requests],
                         [[1, 1, 1, 0], [0, 0, 0, 0], [1, 1, 1, 0], [1, 1, 1, 0],
                          [1, 1, 1, 0], [1, 1, 1, 0], [0, 0, 0, 0]])

    def test_pose_puppet_runs_with_stand_in_generations(self):
        frames, report, requests = self.run_plan("pose_puppet")
        self.assertEqual(len(requests), 8)
        self.assertEqual([r["total_frames"] for r in report], [10, 29, 38, 57, 66, 85, 94, 113])
        self.assertEqual(len(frames), 113)

    def test_default_captures_name_window_steps_after_the_step(self):
        frames, report, _requests = self.run_plan("moving_chair")
        captures = g.default_captures("moving_chair", len(frames), report)
        self.assertEqual([c["name"] for c in captures],
                         ["start", "first_transition_mid", "to_sit_a", "sit", "to_stand_a",
                          "side_step", "stand_at_b", "to_sit_b", "sit_moved"])
        self.assertEqual(captures[-1]["frame"], len(frames) - 1)


class LeanPoseTests(GeneratorTestCase):
    """The lean pose of sitting down and standing up, and the hands on the thighs."""

    def test_lean_pose_hips_flat_feet_and_planted_ankles(self):
        lean = self.poses["lean"]
        self.assertAlmostEqual(float(lean.positions[g.JOINT["Hips"]][1]), 0.662, delta=0.005)
        for side in ("Left", "Right"):
            foot = g.JOINT[side + "Foot"]
            self.assertLess(g.rotation_angle_deg(lean.rotations[foot], self.rest.O[foot]), 0.05)
        for j in g.FOOT_JOINTS:
            # The lean pose sits on a 1 cm lift so the shorter ankles do not dip below their rest height.
            self.assertAlmostEqual(float(lean.positions[j][1]), float(self.rest.P[j][1]) + 0.01, delta=0.002)
        for side in ("Left", "Right"):
            ankle = g.JOINT[side + "Foot"]
            self.assertAlmostEqual(float(lean.positions[ankle][2]),
                                   float(self.poses["sit"].positions[ankle][2]), delta=0.002)

    def test_lean_pose_centre_of_mass_is_behind_the_heels(self):
        lean = self.poses["lean"]
        behind = g.heel_z(lean) - float(g.centre_of_mass(lean)[2])
        self.assertGreater(behind, 0.03)
        self.assertLess(behind, 0.07)
        seated = self.poses["sit"]
        seated_behind = g.heel_z(seated) - float(g.centre_of_mass(seated)[2])
        self.assertGreater(seated_behind, 0.2)

    def test_hands_on_thighs_left_and_right(self):
        sit = self.poses["sit"]
        left = sit.positions[g.JOINT["LeftHand"]]
        right = sit.positions[g.JOINT["RightHand"]]
        np.testing.assert_allclose(left, (0.18, 0.749, 0.01), atol=0.02)
        np.testing.assert_allclose(right, (-0.18, 0.749, 0.01), atol=0.02)
        hip = sit.positions[g.JOINT["LeftLeg"]]
        knee = sit.positions[g.JOINT["LeftShin"]]
        along = (left[2] - hip[2]) / (knee[2] - hip[2])
        self.assertTrue(0.0 < along < 1.0)
        self.assertGreater(float(left[1]), float(hip[1] + along * (knee[1] - hip[1])))

    def test_raised_arms_keep_the_forward_form(self):
        np.testing.assert_allclose(g.arm_l(down=22, forward=96),
                                   g.rot_axis((0, 1, 0), -96) @ g.rot_axis((0, 0, 1), -22), atol=1e-12)
        np.testing.assert_allclose(g.arm_r(down=22, forward=96),
                                   g.rot_axis((0, 1, 0), 96) @ g.rot_axis((0, 0, 1), 22), atol=1e-12)
        vault = self.poses["vault"]
        np.testing.assert_allclose(vault.positions[g.JOINT["LeftHand"]], (0.07, 0.98, 1.17), atol=0.02)


class MovingChairPlanTests(GeneratorTestCase):
    """The six-step moving_chair plan: targets, roots, headings and the walk window."""

    def setUp(self):
        self.steps = g.build_clips(self.poses)["moving_chair"]["steps"]

    def root_offset(self, pose):
        return pose.positions[0] - self.rest.P[0]

    def test_six_step_plan_targets_and_early(self):
        self.assertEqual([s["name"] for s in self.steps],
                         ["to_sit_a", "sit", "to_stand_a", "side_step", "stand_at_b",
                          "to_sit_b", "sit_moved"])
        self.assertEqual([len(s["targets"]) for s in self.steps], [4, 1, 4, 4, 4, 4, 1])
        self.assertEqual([s.get("early", 0) for s in self.steps], [10, 0, 4, 6, 6, 10, 0])
        self.assertEqual(self.steps[0]["context"], ["stand"] * 4)
        for step in self.steps[1:]:
            self.assertIsNone(step["context"])

    def test_lean_and_stand_are_the_anchors_of_the_sit_and_stand_windows(self):
        np.testing.assert_allclose(self.poses["to_sit_a_0"].positions, self.poses["lean"].positions, atol=1e-9)
        np.testing.assert_allclose(self.poses["to_stand_a_0"].positions, self.poses["stand_at_a"].positions, atol=1e-9)
        np.testing.assert_allclose(self.poses["to_sit_b_0"].positions, self.poses["lean_b"].positions, atol=1e-9)
        np.testing.assert_allclose(self.poses["stand_at_b_0"].positions, self.poses["stand_at_b"].positions, atol=1e-9)

    def test_target_root_offsets_and_headings(self):
        r = self.root_offset(self.poses["to_sit_a_0"])
        self.assertAlmostEqual(float(r[0]), 0.0, delta=0.01)
        self.assertAlmostEqual(float(r[2]), -0.07, delta=0.01)
        self.assertAlmostEqual(float(r[1]), -0.351, delta=0.01)
        r = self.root_offset(self.poses["sit"])
        np.testing.assert_allclose((float(r[0]), float(r[2])), (0.0, -0.28), atol=1e-3)
        r = self.root_offset(self.poses["to_stand_a_0"])
        np.testing.assert_allclose((float(r[0]), float(r[2])), (0.0, 0.152), atol=1e-3)
        r = self.root_offset(self.poses["to_stand_a_3"])
        np.testing.assert_allclose((float(r[0]), float(r[2])), (0.1125, 0.1515), atol=3e-3)
        r = self.root_offset(self.poses["side_step_0"])
        np.testing.assert_allclose((float(r[0]), float(r[2])), (0.45, 0.15), atol=1e-3)
        self.assertAlmostEqual(math.degrees(g.heading_rad(self.poses["side_step_0"].positions)), 12.0, delta=0.2)
        r = self.root_offset(self.poses["stand_at_b_0"])
        np.testing.assert_allclose((float(r[0]), float(r[2])), (0.914, 0.138), atol=2e-3)
        self.assertAlmostEqual(math.degrees(g.heading_rad(self.poses["stand_at_b_0"].positions)), 25.0, delta=0.5)
        moved = g.transform_pose(self.poses["stand_at_a"], 25.0, (0.85, 0.0, 0.0))
        np.testing.assert_allclose(self.poses["stand_at_b"].positions, moved.positions, atol=1e-9)
        r = self.root_offset(self.poses["to_sit_b_0"])
        np.testing.assert_allclose((float(r[0]), float(r[2])), (0.820, -0.064), atol=3e-3)
        self.assertAlmostEqual(math.degrees(g.heading_rad(self.poses["to_sit_b_0"].positions)), 25.0, delta=0.5)
        r = self.root_offset(self.poses["sit_moved"])
        np.testing.assert_allclose((float(r[0]), float(r[2])), (0.732, -0.254), atol=2e-3)
        self.assertAlmostEqual(math.degrees(g.heading_rad(self.poses["sit_moved"].positions)), 25.0, delta=0.5)

    def test_side_step_window_is_a_four_frame_window_of_our_walk_cycle(self):
        clip = g.source_clip_poses(self.rest)
        first = g.SIDE_STEP_FRAME
        window = [self.poses[f"side_step_{i}"] for i in range(g.WINDOW)]
        steps = [np.linalg.norm((self.root_offset(window[i + 1]) - self.root_offset(window[i]))[[0, 2]])
                 for i in range(3)]
        clip_steps = [np.linalg.norm((self.root_offset(clip[first + i + 1]) - self.root_offset(clip[first + i]))[[0, 2]])
                      for i in range(3)]
        np.testing.assert_allclose(steps, clip_steps, atol=1e-3)
        for i in range(1, 4):
            ours = g.rotation_angle_deg(window[i].rotations[g.JOINT["Chest"]], window[0].rotations[g.JOINT["Chest"]])
            theirs = g.rotation_angle_deg(clip[first + i].rotations[g.JOINT["Chest"]], clip[first].rotations[g.JOINT["Chest"]])
            self.assertAlmostEqual(ours, theirs, delta=1e-6)
        left_toe = [float(p.positions[g.JOINT["LeftToeBase"]][1]) for p in window]
        right_toe = [float(p.positions[g.JOINT["RightToeBase"]][1]) for p in window]
        self.assertLess(min(left_toe), float(self.rest.P[g.JOINT["LeftToeBase"]][1]) + 0.02)
        self.assertGreater(right_toe[-1], right_toe[0])
        anchor = window[0]
        ankles = [anchor.positions[g.JOINT["LeftFoot"]], anchor.positions[g.JOINT["RightFoot"]]]
        mid = 0.5 * (ankles[0] + ankles[1])
        h = g.heading_rad(anchor.positions)
        forward = np.array([math.sin(h), 0.0, math.cos(h)])
        hips = self.root_offset(anchor) + self.rest.P[0]
        between = float(np.dot(hips - mid, forward))
        spread = abs(float(np.dot(ankles[0] - ankles[1], forward))) / 2.0
        self.assertLess(abs(between), spread)


class PosePuppetPlanTests(GeneratorTestCase):
    """The pose_puppet plan: the sit_floor / lying end states through the knees_up and recline intermediates."""

    def test_the_transitions_use_the_knees_up_stop_and_the_recline_window(self):
        steps = g.build_clips(self.poses)["pose_puppet"]["steps"]
        self.assertEqual([s["name"] for s in steps],
                         ["to_knees", "sit_floor", "to_recline", "lying",
                          "to_recover", "sit_floor_up", "to_knees_up", "one_leg"])
        self.assertEqual([s["targets"] for s in steps],
                         [["knees_up"], ["sit_floor"], g.window("to_recline"), ["lying"],
                          g.window("to_recover"), ["sit_floor"], ["knees_up"], ["one_leg"]])
        self.assertEqual([s.get("early", 0) for s in steps], [10, 0, 10, 0, 10, 0, 10, 0])
        self.assertEqual(steps[0]["context"], ["stand"] * 4)
        for step in steps[1:]:
            self.assertIsNone(step["context"])

        # The recline windows start at the recline pose (velocity toward the end pose); the
        # knees_up steps name the knees_up pose directly.
        np.testing.assert_allclose(self.poses["to_recline_0"].positions, self.poses["recline"].positions, atol=1e-9)
        np.testing.assert_allclose(self.poses["to_recover_0"].positions, self.poses["recline"].positions, atol=1e-9)
        self.assertGreater(
            g.rotation_angle_deg(self.poses["to_recline_3"].rotations[g.JOINT["Hips"]],
                                 self.poses["recline"].rotations[g.JOINT["Hips"]]), 0.0)

    def test_knees_up_sits_on_the_floor_with_the_feet_down(self):
        pose = self.poses["knees_up"]
        hips = pose.positions[g.JOINT["Hips"]]
        self.assertAlmostEqual(float(hips[1]), 0.141, delta=0.01)
        knee = pose.positions[g.JOINT["LeftShin"]]
        self.assertGreater(float(knee[1]), float(hips[1]) + 0.25)
        for j in g.FOOT_JOINTS:
            self.assertGreater(float(pose.positions[j][1]), 0.0)
            self.assertLess(float(pose.positions[j][1]), 0.30)

    def test_recline_is_between_the_floor_sit_and_lying(self):
        recline = self.poses["recline"]
        sit = self.poses["sit_floor"]
        lying = self.poses["lying"]
        head = recline.positions[g.JOINT["Head"]]
        self.assertLess(float(head[2]), float(sit.positions[g.JOINT["Head"]][2]))
        self.assertGreater(float(head[2]), float(lying.positions[g.JOINT["Head"]][2]))
        self.assertAlmostEqual(float(recline.positions[g.JOINT["Hips"]][1]), float(sit.positions[g.JOINT["Hips"]][1]), delta=0.01)
        for j in g.FOOT_JOINTS:
            self.assertGreater(float(recline.positions[j][1]), 0.0)

    def test_sit_floor_pose_is_on_the_floor(self):
        pose = self.poses["sit_floor"]
        hips = pose.positions[g.JOINT["Hips"]]
        self.assertGreater(float(hips[1]), 0.05)
        self.assertLess(float(hips[1]), 0.20)
        for j in g.FOOT_JOINTS:
            self.assertGreaterEqual(float(pose.positions[j][1]), float(self.rest.P[j][1]) - 0.01)
        for j in (g.JOINT["LeftHand"], g.JOINT["RightHand"]):
            self.assertLess(float(pose.positions[j][1]), 0.10)


if __name__ == "__main__":
    unittest.main()
