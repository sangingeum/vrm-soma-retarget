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
| soma_walk_demo | humanis-default | 91 | 4.735 | RightLowerArm->RightHand | 4.35 | 10.24 | 8.25 | 56 | 8 | -5.6 | 16.1 | 0.158 |
| soma_walk_demo | humanis-wick | 91 | 0.001 | LeftLowerArm->LeftHand | 1.52 | 9.42 | 8.25 | 56 | 8 | 1.3 | 4.3 | 0.099 |
| soma_walk_demo | VRM1_Constraint_Twist_Sample | 91 | 3.441 | RightLowerLeg->RightFoot | 6.46 | 8.41 | 8.25 | 56 | 8 | -5.2 | 15.9 | 0.127 |
| soma_walk_demo | Seed-san | 91 | 2.616 | RightLowerLeg->RightFoot | 4.05 | 14.27 | 8.25 | 56 | 8 | 0.9 | 13.9 | 0.107 |
| soma_walk_demo | Sendagaya_Shibu | 91 | 4.721 | LeftLowerArm->LeftHand | 4.79 | 8.11 | 8.25 | 56 | 8 | -5.3 | 17.3 | 0.160 |
| soma_walk_demo | Sakurada_Fumiriya | 91 | 4.746 | LeftLowerArm->LeftHand | 7.15 | 13.03 | 8.25 | 56 | 8 | -6.2 | 22.0 | 0.145 |
| soma_walk_demo | Sendagaya_Shino | 91 | 4.721 | LeftLowerArm->LeftHand | 5.11 | 8.42 | 8.25 | 56 | 8 | -5.5 | 17.8 | 0.160 |
| pose_puppet | humanis-default | 99 | 4.735 | RightLowerArm->RightHand | 0.72 | 18.11 | 19.86 | 19 | 4 | -240.0 | 70.5 | 0.158 |
| pose_puppet | humanis-wick | 99 | 0.001 | RightLowerArm->RightHand | 2.97 | 11.94 | 19.86 | 19 | 4 | -103.4 | 108.3 | 0.090 |
| pose_puppet | VRM1_Constraint_Twist_Sample | 99 | 3.441 | LeftLowerLeg->LeftFoot | 0.78 | 17.12 | 19.86 | 19 | 4 | -231.7 | 101.8 | 0.118 |
| pose_puppet | Seed-san | 99 | 2.616 | RightLowerLeg->RightFoot | 3.18 | 15.46 | 19.86 | 19 | 4 | -135.2 | 171.5 | 0.103 |
| pose_puppet | Sendagaya_Shibu | 99 | 4.721 | LeftLowerArm->LeftHand | 0.82 | 17.98 | 19.86 | 19 | 4 | -226.6 | 102.2 | 0.160 |
| pose_puppet | Sakurada_Fumiriya | 99 | 4.746 | LeftLowerArm->LeftHand | 1.41 | 23.98 | 19.86 | 19 | 4 | -205.6 | 141.1 | 0.148 |
| pose_puppet | Sendagaya_Shino | 99 | 4.721 | LeftLowerArm->LeftHand | 0.75 | 18.51 | 19.86 | 19 | 4 | -231.0 | 104.2 | 0.160 |
| moving_chair | humanis-default | 148 | 4.735 | RightLowerArm->RightHand | 47.59 | 56.06 | 55.04 | 329 | 17 | -77.9 | 0.5 | 0.159 |
| moving_chair | humanis-wick | 148 | 0.001 | RightUpperArm->RightLowerArm | 19.09 | 31.82 | 55.04 | 329 | 17 | -30.9 | 12.4 | 0.090 |
| moving_chair | VRM1_Constraint_Twist_Sample | 148 | 3.441 | RightLowerLeg->RightFoot | 42.92 | 43.54 | 55.04 | 329 | 17 | -57.0 | 0.6 | 0.128 |
| moving_chair | Seed-san | 148 | 2.616 | RightLowerLeg->RightFoot | 17.58 | 42.13 | 55.04 | 329 | 17 | -36.1 | 8.0 | 0.106 |
| moving_chair | Sendagaya_Shibu | 148 | 4.721 | LeftLowerArm->LeftHand | 43.11 | 50.93 | 55.04 | 329 | 17 | -71.8 | 0.5 | 0.161 |
| moving_chair | Sakurada_Fumiriya | 148 | 4.746 | LeftLowerArm->LeftHand | 24.59 | 74.23 | 55.04 | 329 | 17 | -67.9 | 19.5 | 0.145 |
| moving_chair | Sendagaya_Shino | 148 | 4.721 | LeftLowerArm->LeftHand | 41.44 | 49.20 | 55.04 | 329 | 17 | -72.4 | 0.6 | 0.161 |
| parkour | humanis-default | 144 | 4.735 | RightLowerArm->RightHand | 36.16 | 50.95 | 77.23 | 149 | 19 | -47.9 | 452.7 | 0.158 |
| parkour | humanis-wick | 144 | 0.001 | LeftUpperArm->LeftLowerArm | 14.68 | 45.92 | 77.23 | 149 | 19 | -8.2 | 295.5 | 0.090 |
| parkour | VRM1_Constraint_Twist_Sample | 144 | 3.441 | LeftLowerLeg->LeftFoot | 26.63 | 44.29 | 77.23 | 149 | 19 | -43.4 | 446.9 | 0.140 |
| parkour | Seed-san | 144 | 2.616 | RightLowerLeg->RightFoot | 28.57 | 31.81 | 77.23 | 149 | 19 | -11.6 | 411.9 | 0.105 |
| parkour | Sendagaya_Shibu | 144 | 4.721 | LeftLowerArm->LeftHand | 27.95 | 41.54 | 77.23 | 149 | 19 | -43.6 | 445.8 | 0.161 |
| parkour | Sakurada_Fumiriya | 144 | 4.746 | LeftLowerArm->LeftHand | 39.53 | 122.08 | 77.23 | 149 | 19 | -16.1 | 612.6 | 0.142 |
| parkour | Sendagaya_Shino | 144 | 4.721 | LeftLowerArm->LeftHand | 28.51 | 44.97 | 77.23 | 149 | 19 | -42.0 | 461.7 | 0.161 |

All 28 rows pass the 6 degree segment-direction bar. Worst rows:

- Segment direction: 4.746 deg on soma_walk_demo / Sakurada_Fumiriya (LeftLowerArm->LeftHand).
- Planted-foot height error: 47.59 mm on moving_chair / humanis-default.
- Planted-foot drift: 122.08 mm on parkour / Sakurada_Fumiriya (source drift 77.23 mm).
- Lowest sole gap: -240.0 mm on pose_puppet / humanis-default; highest lowest point 612.6 mm on parkour / Sakurada_Fumiriya.
- Hand position relative to the body: 0.161 arm lengths on moving_chair / Sendagaya_Shino.

The planted-foot, lowest-sole and hand metrics are measured and reported without a pass bar in v0.1
(the library has no foot contact solver yet); the numbers are the baseline for the contact work.
The 6 degree segment-direction bar is enforced on all 28 rows.

## The 45 degree A-pose case [NUM]

`VRM1_Constraint_Twist_Sample`'s skeleton with the upper arms' rest local rotations turned 45 degrees
down (all offsets and every other rest rotation unchanged), transferred from the moderate SOMA pose,
against the same skeleton in its T-pose:

| rig | max arm segment err (deg) | max leg segment err (deg) | max segment err (deg) | passes 6 deg bar |
| --- | ---: | ---: | ---: | --- |
| VRM1_Constraint_Twist_Sample T-pose | 0.101 | 3.441 | 3.441 | yes |
| same skeleton, 45 deg A-pose | 45.000 | 3.441 | 45.000 | no |

A-pose arm segments, per segment: left upper arm 45.000 deg, left forearm
45.000 deg, right upper arm 45.000 deg, right forearm 45.000 deg.
The within-rig round trip of the A-pose result still passes the old bars (rotation error 2.28e-5 deg, Passes() = true): that
is the gap the source-relative metric closes. This case is measured on the raw A-pose skeleton, bypassing
the adapter: the adapter re-poses a limb segment that rests more than 10 degrees from the T-pose before
any transfer (MATH section 5.4), and the same synthetic rig read through VrmAdapter reaches 0.101 deg
(arm) after normalisation (MATH section 12.5 T5(d)).

## Reproducing [NUM]

```bash
dotnet test --filter SourceRelativeMetrics
VRM_WRITE_SOURCE_METRICS=<path-to-source-metrics.md> dotnet test --filter SourceRelativeMetrics_WriteReport_WhenRequested
```

