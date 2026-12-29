# Source-relative validation metrics

Measured by `tests/VrmSomaRetarget.Tests/SourceRelativeMetricsTests.cs` from the four committed
clips in `tools/visual-clip-generator/` (`source-clip-demo.json`, `demo-clips/pose_puppet.json`,
`demo-clips/moving_chair.json`, `demo-clips/parkour.json`) on all seven VRM fixtures.
Each clip frame is sampled on the SOMA 30-joint skeleton and transferred to the fixture with
`RetargetCore.Transfer`; the metrics then compare the target with the **source** pose across rigs.
This is the measurement the within-rig round-trip bars cannot make: the world-delta rotation,
FK consistency, bone-length and round-trip bars are regression tests for invertibility, and a
45 degree A-pose error passes all of them ([docs/MATH.md](../MATH.md) section 11.4 and 11.7).

## Definitions [DERIVED]

- **Segment direction error** — angle between the source and target world directions of each arm and
  leg segment: `upperArm -> lowerArm -> hand` and `upperLeg -> lowerLeg -> foot` on both sides (eight
  segments). The direction of a segment is `normalize(P(child) - P(parent))` from each rig's own
  forward kinematics in model space (+Y up, +Z forward); the angle is `2 * atan2(|s - t|, |s + t|)`
  for unit directions `s` and `t` (exact zero for identical directions).
  Reported per segment and as a maximum over segments and frames. **Bar: 6 degrees**.
- **Planted-foot height error** — at the frames and joints the clip's `phases[].planted` labels mark
  planted, and on every other frame and joint where the source pose's E31 classification is PLANTED
  (`|gap|` within the E31 tolerance band and speed at most 0.15 m/s), the contact gap of a joint is
  `gap = y - rest_y` above its own rig's rest contact height; the error is `|target gap - source gap|`.
  Reported as the maximum over planted joint-frames, metres.
- **Planted-foot drift** — for each maximal run of consecutive planted frames of one joint, the
  largest horizontal (XZ) distance of the target joint from its position at the interval's first frame.
  Reported as the maximum over intervals, metres; the source's own drift is shown for comparison.
- **Lowest sole gap** — per frame, the minimum over the four contact joints (left/right foot and toes)
  of `y - rest_y` on the target; reported as the minimum (deepest penetration) and the maximum (highest
  the lowest point floats) over the clip, metres. Zero is the rest contact height.
- **Hand position relative to the body** — `q = (P(hand) - P(shoulder)) / L_arm`, where `L_arm` is the
  rig's rest shoulder-to-hand distance; the error is `max_h ||q_source(h) - q_target(h)||`, in arm
  lengths. At rest `q` is the unit arm direction on every rig.

## Measured on the four clips x seven fixtures [NUM]

| clip | fixture | frames | max segment err (deg) | worst segment | planted height err (mm) | planted drift (mm) | source drift (mm) | planted joint-frames | intervals | lowest sole min (mm) | lowest sole max (mm) | hand err (arm lengths) |
| --- | --- | ---: | ---: | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| soma_walk_demo | humanis-default | 91 | 4.729 | RightLowerArm->RightHand | 3.99 | 10.82 | 9.61 | 56 | 8 | -5.9 | 15.9 | 0.158 |
| soma_walk_demo | humanis-wick | 91 | 4.722 | LeftLowerLeg->LeftFoot | 6.14 | 8.38 | 9.61 | 56 | 8 | 1.2 | 4.1 | 0.099 |
| soma_walk_demo | VRM1_Constraint_Twist_Sample | 91 | 1.281 | LeftLowerLeg->LeftFoot | 1.94 | 8.38 | 9.61 | 56 | 8 | -5.5 | 15.7 | 0.127 |
| soma_walk_demo | Seed-san | 91 | 2.107 | RightLowerLeg->RightFoot | 3.28 | 12.65 | 9.61 | 56 | 8 | 0.7 | 13.6 | 0.107 |
| soma_walk_demo | Sendagaya_Shibu | 91 | 4.715 | LeftLowerArm->LeftHand | 3.60 | 8.50 | 9.61 | 56 | 8 | -5.6 | 17.0 | 0.160 |
| soma_walk_demo | Sakurada_Fumiriya | 91 | 4.740 | LeftLowerArm->LeftHand | 3.49 | 11.79 | 9.61 | 56 | 8 | -6.6 | 21.7 | 0.145 |
| soma_walk_demo | Sendagaya_Shino | 91 | 4.715 | LeftLowerArm->LeftHand | 3.42 | 8.70 | 9.61 | 56 | 8 | -5.8 | 17.5 | 0.160 |
| pose_puppet | humanis-default | 99 | 4.729 | RightLowerArm->RightHand | 1.42 | 18.18 | 20.07 | 20 | 4 | -248.5 | 60.3 | 0.158 |
| pose_puppet | humanis-wick | 99 | 4.722 | LeftLowerLeg->LeftFoot | 1.88 | 12.38 | 20.07 | 20 | 4 | -108.5 | 102.0 | 0.090 |
| pose_puppet | VRM1_Constraint_Twist_Sample | 99 | 1.281 | LeftLowerLeg->LeftFoot | 1.09 | 17.19 | 20.07 | 20 | 4 | -239.9 | 92.0 | 0.118 |
| pose_puppet | Seed-san | 99 | 2.107 | RightLowerLeg->RightFoot | 2.47 | 17.60 | 20.07 | 20 | 4 | -142.4 | 162.8 | 0.103 |
| pose_puppet | Sendagaya_Shibu | 99 | 4.715 | LeftLowerArm->LeftHand | 1.10 | 18.05 | 20.07 | 20 | 4 | -234.8 | 92.2 | 0.160 |
| pose_puppet | Sakurada_Fumiriya | 99 | 4.740 | LeftLowerArm->LeftHand | 2.56 | 24.07 | 20.07 | 20 | 4 | -216.0 | 128.6 | 0.148 |
| pose_puppet | Sendagaya_Shino | 99 | 4.715 | LeftLowerArm->LeftHand | 1.34 | 18.58 | 20.07 | 20 | 4 | -239.5 | 94.0 | 0.160 |
| moving_chair | humanis-default | 148 | 4.729 | RightLowerArm->RightHand | 46.63 | 61.10 | 56.26 | 330 | 19 | -81.4 | 0.5 | 0.159 |
| moving_chair | humanis-wick | 148 | 4.722 | LeftLowerLeg->LeftFoot | 18.97 | 30.73 | 56.26 | 330 | 19 | -32.5 | 9.3 | 0.090 |
| moving_chair | VRM1_Constraint_Twist_Sample | 148 | 1.281 | LeftLowerLeg->LeftFoot | 41.54 | 48.39 | 56.26 | 330 | 19 | -60.5 | 0.6 | 0.128 |
| moving_chair | Seed-san | 148 | 2.107 | LeftLowerLeg->LeftFoot | 13.63 | 36.63 | 56.26 | 330 | 19 | -38.3 | 3.6 | 0.106 |
| moving_chair | Sendagaya_Shibu | 148 | 4.715 | LeftLowerArm->LeftHand | 41.79 | 55.83 | 56.26 | 330 | 19 | -75.3 | 0.5 | 0.161 |
| moving_chair | Sakurada_Fumiriya | 148 | 4.740 | LeftLowerArm->LeftHand | 20.35 | 66.21 | 56.26 | 330 | 19 | -72.1 | 13.2 | 0.145 |
| moving_chair | Sendagaya_Shino | 148 | 4.715 | LeftLowerArm->LeftHand | 40.54 | 54.22 | 56.26 | 330 | 19 | -76.0 | 0.5 | 0.161 |
| parkour | humanis-default | 144 | 4.729 | RightLowerArm->RightHand | 52.99 | 26.31 | 47.16 | 123 | 18 | -52.9 | 454.6 | 0.158 |
| parkour | humanis-wick | 144 | 4.722 | LeftLowerLeg->LeftFoot | 11.87 | 27.79 | 47.16 | 123 | 18 | -8.6 | 296.7 | 0.090 |
| parkour | VRM1_Constraint_Twist_Sample | 144 | 1.281 | LeftLowerLeg->LeftFoot | 42.22 | 27.12 | 47.16 | 123 | 18 | -48.3 | 448.8 | 0.140 |
| parkour | Seed-san | 144 | 2.107 | LeftLowerLeg->LeftFoot | 12.13 | 28.19 | 47.16 | 123 | 18 | -12.1 | 413.6 | 0.105 |
| parkour | Sendagaya_Shibu | 144 | 4.715 | LeftLowerArm->LeftHand | 44.55 | 26.32 | 47.16 | 123 | 18 | -48.5 | 447.7 | 0.161 |
| parkour | Sakurada_Fumiriya | 144 | 4.740 | LeftLowerArm->LeftHand | 17.89 | 76.16 | 47.16 | 123 | 18 | -16.7 | 614.9 | 0.142 |
| parkour | Sendagaya_Shino | 144 | 4.715 | LeftLowerArm->LeftHand | 42.29 | 27.18 | 47.16 | 123 | 18 | -47.0 | 463.6 | 0.161 |

All 28 rows pass the 6 degree segment-direction bar. Worst rows:

- Segment direction: 4.740 deg on soma_walk_demo / Sakurada_Fumiriya (LeftLowerArm->LeftHand).
- Planted-foot height error: 52.99 mm on parkour / humanis-default.
- Planted-foot drift: 76.16 mm on parkour / Sakurada_Fumiriya (source drift 47.16 mm).
- Lowest sole gap: -248.5 mm on pose_puppet / humanis-default; highest lowest point 614.9 mm on parkour / Sakurada_Fumiriya.
- Hand position relative to the body: 0.161 arm lengths on moving_chair / Sendagaya_Shino.

The planted-foot, lowest-sole and hand metrics are measured and reported without a pass bar in v0.1;
they are the IK-off baseline for the opt-in foot-contact solve, and the IK-off vs IK-on rows in
[foot-contact.md](foot-contact.md) are the post-solve comparison.
The 6 degree segment-direction bar is enforced on all 28 rows.

## The 45 degree A-pose case [NUM]

`VRM1_Constraint_Twist_Sample`'s skeleton with the upper arms' rest local rotations turned 45 degrees
down (all offsets and every other rest rotation unchanged), transferred from the moderate SOMA pose,
against the same skeleton in its T-pose:

| rig | max arm segment err (deg) | max leg segment err (deg) | max segment err (deg) | passes 6 deg bar |
| --- | ---: | ---: | ---: | --- |
| VRM1_Constraint_Twist_Sample T-pose | 0.105 | 1.281 | 1.281 | yes |
| same skeleton, 45 deg A-pose | 45.000 | 1.281 | 45.000 | no |

A-pose arm segments, per segment: left upper arm 45.000 deg, left forearm
45.000 deg, right upper arm 45.000 deg, right forearm 45.000 deg.
The within-rig round trip of the A-pose result still passes the old bars (rotation error 1.80e-5 deg, Passes() = true): that
is the gap the source-relative metric closes. This case is measured on the raw A-pose skeleton, bypassing
the adapter: the adapter re-poses a limb segment that rests more than 10 degrees from the T-pose before
any transfer (MATH section 5.4), and the same synthetic rig read through VrmAdapter reaches 0.101 deg
(arm) after normalisation (MATH-EVIDENCE section 12.5 T5(d)).

## Reproducing [NUM]

```bash
dotnet test --filter SourceRelativeMetrics
VRM_WRITE_SOURCE_METRICS=<path-to-source-metrics.md> dotnet test --filter SourceRelativeMetrics_WriteReport_WhenRequested
```

