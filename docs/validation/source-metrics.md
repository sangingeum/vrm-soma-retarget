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
| soma_walk_demo | humanis-wick | 91 | 4.722 | RightLowerLeg->RightFoot | 6.14 | 8.38 | 9.61 | 56 | 8 | 1.2 | 4.1 | 0.099 |
| soma_walk_demo | VRM1_Constraint_Twist_Sample | 91 | 1.281 | LeftLowerLeg->LeftFoot | 1.94 | 8.38 | 9.61 | 56 | 8 | -5.5 | 15.7 | 0.127 |
| soma_walk_demo | Seed-san | 91 | 2.107 | RightLowerLeg->RightFoot | 3.28 | 12.65 | 9.61 | 56 | 8 | 0.7 | 13.6 | 0.107 |
| soma_walk_demo | Sendagaya_Shibu | 91 | 4.715 | LeftLowerArm->LeftHand | 3.60 | 8.50 | 9.61 | 56 | 8 | -5.6 | 17.0 | 0.160 |
| soma_walk_demo | Sakurada_Fumiriya | 91 | 4.740 | LeftLowerArm->LeftHand | 3.49 | 11.79 | 9.61 | 56 | 8 | -6.6 | 21.7 | 0.145 |
| soma_walk_demo | Sendagaya_Shino | 91 | 4.715 | LeftLowerArm->LeftHand | 3.42 | 8.70 | 9.61 | 56 | 8 | -5.8 | 17.5 | 0.160 |
| pose_puppet | humanis-default | 385 | 4.729 | RightLowerArm->RightHand | 101.13 | 28.54 | 31.47 | 117 | 23 | -183.4 | 16.6 | 0.159 |
| pose_puppet | humanis-wick | 385 | 4.722 | RightLowerLeg->RightFoot | 34.36 | 17.71 | 31.47 | 117 | 23 | -63.2 | 70.9 | 0.090 |
| pose_puppet | VRM1_Constraint_Twist_Sample | 385 | 1.281 | RightLowerLeg->RightFoot | 75.61 | 28.88 | 31.47 | 117 | 23 | -182.1 | 52.2 | 0.128 |
| pose_puppet | Seed-san | 385 | 2.107 | RightLowerLeg->RightFoot | 82.07 | 22.14 | 31.47 | 117 | 23 | -81.6 | 129.1 | 0.109 |
| pose_puppet | Sendagaya_Shibu | 385 | 4.715 | LeftLowerArm->LeftHand | 73.35 | 29.85 | 31.47 | 117 | 23 | -167.6 | 50.8 | 0.161 |
| pose_puppet | Sakurada_Fumiriya | 385 | 4.740 | LeftLowerArm->LeftHand | 68.01 | 37.50 | 31.47 | 117 | 23 | -114.3 | 69.4 | 0.153 |
| pose_puppet | Sendagaya_Shino | 385 | 4.715 | LeftLowerArm->LeftHand | 73.28 | 30.65 | 31.47 | 117 | 23 | -168.1 | 50.9 | 0.161 |
| moving_chair | humanis-default | 280 | 4.729 | RightLowerArm->RightHand | 38.50 | 99.76 | 101.99 | 519 | 32 | -35.0 | 51.5 | 0.158 |
| moving_chair | humanis-wick | 280 | 4.722 | RightLowerLeg->RightFoot | 15.20 | 79.76 | 101.99 | 519 | 32 | -12.4 | 24.3 | 0.093 |
| moving_chair | VRM1_Constraint_Twist_Sample | 280 | 1.281 | RightLowerLeg->RightFoot | 32.95 | 92.95 | 101.99 | 519 | 32 | -29.4 | 48.8 | 0.130 |
| moving_chair | Seed-san | 280 | 2.107 | RightLowerLeg->RightFoot | 20.18 | 107.77 | 101.99 | 519 | 32 | -17.1 | 31.5 | 0.113 |
| moving_chair | Sendagaya_Shibu | 280 | 4.715 | LeftLowerArm->LeftHand | 35.12 | 97.32 | 101.99 | 519 | 32 | -31.3 | 51.3 | 0.161 |
| moving_chair | Sakurada_Fumiriya | 280 | 4.740 | LeftLowerArm->LeftHand | 22.85 | 179.44 | 101.99 | 519 | 32 | -16.5 | 65.5 | 0.150 |
| moving_chair | Sendagaya_Shino | 280 | 4.715 | LeftLowerArm->LeftHand | 34.04 | 101.66 | 101.99 | 519 | 32 | -30.2 | 53.9 | 0.161 |
| parkour | humanis-default | 411 | 4.730 | RightLowerArm->RightHand | 32.31 | 76.30 | 69.79 | 443 | 43 | -29.5 | 519.7 | 0.160 |
| parkour | humanis-wick | 411 | 4.722 | LeftLowerLeg->LeftFoot | 21.13 | 37.30 | 69.79 | 443 | 43 | -23.0 | 334.4 | 0.097 |
| parkour | VRM1_Constraint_Twist_Sample | 411 | 1.281 | LeftLowerLeg->LeftFoot | 26.26 | 80.49 | 69.79 | 443 | 43 | -24.4 | 521.0 | 0.140 |
| parkour | Seed-san | 411 | 2.107 | RightLowerLeg->RightFoot | 15.12 | 63.04 | 69.79 | 443 | 43 | -17.9 | 475.7 | 0.108 |
| parkour | Sendagaya_Shibu | 411 | 4.715 | LeftLowerArm->LeftHand | 27.55 | 80.38 | 69.79 | 443 | 43 | -24.9 | 518.5 | 0.162 |
| parkour | Sakurada_Fumiriya | 411 | 4.740 | LeftLowerArm->LeftHand | 8.69 | 82.43 | 69.79 | 443 | 43 | -18.0 | 722.0 | 0.153 |
| parkour | Sendagaya_Shino | 411 | 4.715 | LeftLowerArm->LeftHand | 26.14 | 80.30 | 69.79 | 443 | 43 | -24.1 | 538.6 | 0.162 |

All 28 rows pass the 6 degree segment-direction bar. Worst rows:

- Segment direction: 4.740 deg on parkour / Sakurada_Fumiriya (LeftLowerArm->LeftHand).
- Planted-foot height error: 101.13 mm on pose_puppet / humanis-default.
- Planted-foot drift: 179.44 mm on moving_chair / Sakurada_Fumiriya (source drift 101.99 mm).
- Lowest sole gap: -183.4 mm on pose_puppet / humanis-default; highest lowest point 722.0 mm on parkour / Sakurada_Fumiriya.
- Hand position relative to the body: 0.162 arm lengths on parkour / Sendagaya_Shino.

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

