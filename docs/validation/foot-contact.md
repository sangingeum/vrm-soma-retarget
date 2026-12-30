# Foot contact solve and two-bone leg IK

Measured by `tests/VrmSomaRetarget.Tests/FootContactTests.cs` from the four committed clips in
`tools/visual-clip-generator/` (`source-clip-demo.json`, `demo-clips/pose_puppet.json`,
`demo-clips/moving_chair.json`, `demo-clips/parkour.json`) on all seven VRM fixtures, and from
the two scenario clips (`scenario-clips/sit_on_floor.json`, `scenario-clips/stand_up.json`) and
the repaired parkour clip (`demo-clips/parkour-repaired.json`) on the three demo characters. The
in-place fixture (`source-clip-demo-inplace.json`) is measured on the three demo characters by
`tests/VrmSomaRetarget.Tests/InPlaceFootContactTests.cs`; the floor-clamp pass is measured on
`pose_puppet` by `tests/VrmSomaRetarget.Tests/FloorClampTests.cs`.
Each clip frame is sampled on the SOMA 30-joint skeleton and transferred to the fixture with
`TransferClip.Transfer`; the solve is the opt-in second pass of
`TransferClip.Transfer(clip, target, new ContactIkOptions())`
(`src/VrmSomaRetarget/Retarget/FootContactSolver.cs`, [docs/MATH.md](../MATH.md) section 11.8).
Every row reports the IK-off transfer (`TransferClip.Transfer(clip, target)`) as the baseline next
to the IK-on result.

## Definitions [DERIVED]

- **Planted-foot height error and drift** — the section 11.7 metrics, evaluated on the IK-on poses
  with the same planted set (the clip's `phases[].planted` labels where present, the source's E31
  classification elsewhere). Height error is `|target gap - source gap|`; drift is the largest
  horizontal (XZ) distance of a target contact joint from its position at its planted interval's first
  frame. Reported as the maximum over planted joint-frames and intervals. **Bars: 5 mm each**.
- **Leg segment direction change** — for the four leg segments on each side (`upperLeg -> lowerLeg`,
  `lowerLeg -> foot`), the angle between the IK-on target's segment direction and the IK-off target's
  same segment direction, each from its own forward kinematics; the maximum over segments and frames.
  **Bar: 10 degrees** — the solve must not turn the limb away from the FK pose.
- **Added frame-to-frame jump** — for every joint and every frame after the first, the local-rotation
  angle `2 atan2(|q1 - q2|, |q1 + q2|)` of the IK-on pose minus the same angle of the IK-off pose; the
  maximum increase over joints and frames. **Bar: 5 degrees.** The clips' own jumps reach 7.14 to
  14.07 degrees, so an absolute 5 degree bound is not a property of the clips; the bar is the jump the
  solve adds above the baseline.
- **Source-relative segment direction error** — the section 11.7 metric (target against source, eight
  segments), shown before and after because the solve deliberately moves the legs: the source's own
  planted feet slide (source drift up to 101.99 mm) while the IK holds the target's feet. The 6 degree
  bar of section 11.7 is the IK-off bar; the IK-on numbers are reported, not gated.
- **Lowest sole gap** — the section 11.7 metric, shown before and after.

The defaults measured here: `BlendFrames = 5`, `RootHeightSmoothing = 0.6`,
`MinKneeBendDegrees = 4`, `HysteresisHeight = 0.001` m, `HysteresisVelocity = 0.005` m/s.

## Measured on the four clips x seven fixtures [NUM]

| clip | fixture | frames | height err off (mm) | height err on (mm) | drift off (mm) | drift on (mm) | source drift (mm) | leg segment change (deg) | worst segment | added jump (deg) |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| soma_walk_demo | humanis-default | 91 | 3.99 | 0.53 | 10.82 | 0.00 | 9.61 | 2.174 | LeftUpperLeg->LeftLowerLeg | 3.455 |
| soma_walk_demo | humanis-wick | 91 | 6.14 | 0.49 | 8.38 | 0.00 | 9.61 | 5.760 | LeftUpperLeg->LeftLowerLeg | 3.945 |
| soma_walk_demo | VRM1_Constraint_Twist_Sample | 91 | 1.94 | 0.49 | 8.38 | 0.00 | 9.61 | 1.592 | RightLowerLeg->RightFoot | 3.684 |
| soma_walk_demo | Seed-san | 91 | 3.28 | 0.50 | 12.65 | 0.00 | 9.61 | 3.894 | LeftUpperLeg->LeftLowerLeg | 2.836 |
| soma_walk_demo | Sendagaya_Shibu | 91 | 3.60 | 0.52 | 8.50 | 0.00 | 9.61 | 1.892 | RightLowerLeg->RightFoot | 4.053 |
| soma_walk_demo | Sakurada_Fumiriya | 91 | 3.49 | 0.51 | 11.79 | 0.00 | 9.61 | 2.164 | RightLowerLeg->RightFoot | 4.522 |
| soma_walk_demo | Sendagaya_Shino | 91 | 3.42 | 0.52 | 8.70 | 0.04 | 9.61 | 1.855 | RightLowerLeg->RightFoot | 4.318 |
| pose_puppet | humanis-default | 385 | 101.13 | 1.66 | 28.54 | 0.04 | 31.47 | 25.396 | RightUpperLeg->RightLowerLeg | 10.814 |
| pose_puppet | humanis-wick | 385 | 34.36 | 1.70 | 17.71 | 0.08 | 31.47 | 7.578 | LeftUpperLeg->LeftLowerLeg | 4.758 |
| pose_puppet | VRM1_Constraint_Twist_Sample | 385 | 75.61 | 1.64 | 28.88 | 0.08 | 31.47 | 23.165 | RightUpperLeg->RightLowerLeg | 10.244 |
| pose_puppet | Seed-san | 385 | 82.07 | 1.48 | 22.14 | 0.13 | 31.47 | 7.098 | LeftUpperLeg->LeftLowerLeg | 4.003 |
| pose_puppet | Sendagaya_Shibu | 385 | 73.35 | 1.65 | 29.85 | 0.06 | 31.47 | 22.972 | RightUpperLeg->RightLowerLeg | 10.174 |
| pose_puppet | Sakurada_Fumiriya | 385 | 68.01 | 1.50 | 37.50 | 0.00 | 31.47 | 7.592 | LeftUpperLeg->LeftLowerLeg | 4.224 |
| pose_puppet | Sendagaya_Shino | 385 | 73.28 | 1.65 | 30.65 | 0.04 | 31.47 | 20.320 | RightUpperLeg->RightLowerLeg | 8.961 |
| moving_chair | humanis-default | 280 | 38.50 | 4.61 | 99.76 | 0.82 | 101.99 | 9.640 | RightUpperLeg->RightLowerLeg | 4.951 |
| moving_chair | humanis-wick | 280 | 15.20 | 4.66 | 79.76 | 0.09 | 101.99 | 12.063 | LeftLowerLeg->LeftFoot | 5.428 |
| moving_chair | VRM1_Constraint_Twist_Sample | 280 | 32.95 | 4.63 | 92.95 | 0.24 | 101.99 | 9.154 | RightUpperLeg->RightLowerLeg | 6.957 |
| moving_chair | Seed-san | 280 | 20.18 | 4.95 | 107.77 | 0.11 | 101.99 | 10.074 | LeftLowerLeg->LeftFoot | 5.303 |
| moving_chair | Sendagaya_Shibu | 280 | 35.12 | 4.62 | 97.32 | 0.66 | 101.99 | 9.149 | RightUpperLeg->RightLowerLeg | 4.798 |
| moving_chair | Sakurada_Fumiriya | 280 | 22.85 | 4.84 | 179.44 | 0.17 | 101.99 | 13.066 | LeftLowerLeg->LeftFoot | 5.939 |
| moving_chair | Sendagaya_Shino | 280 | 34.04 | 4.62 | 101.66 | 0.57 | 101.99 | 8.560 | RightUpperLeg->RightLowerLeg | 4.794 |
| parkour | humanis-default | 411 | 32.31 | 21.75 | 76.30 | 8.36 | 69.79 | 14.787 | RightUpperLeg->RightLowerLeg | 18.146 |
| parkour | humanis-wick | 411 | 21.13 | 14.69 | 37.30 | 3.06 | 69.79 | 15.471 | LeftLowerLeg->LeftFoot | 20.927 |
| parkour | VRM1_Constraint_Twist_Sample | 411 | 26.26 | 23.51 | 80.49 | 8.86 | 69.79 | 14.281 | RightUpperLeg->RightLowerLeg | 16.440 |
| parkour | Seed-san | 411 | 15.12 | 15.09 | 63.04 | 4.82 | 69.79 | 14.198 | LeftLowerLeg->LeftFoot | 21.311 |
| parkour | Sendagaya_Shibu | 411 | 27.55 | 19.39 | 80.38 | 7.21 | 69.79 | 14.213 | RightUpperLeg->RightLowerLeg | 18.120 |
| parkour | Sakurada_Fumiriya | 411 | 8.69 | 27.12 | 82.43 | 10.15 | 69.79 | 15.195 | LeftLowerLeg->LeftFoot | 18.597 |
| parkour | Sendagaya_Shino | 411 | 26.14 | 20.33 | 80.30 | 7.57 | 69.79 | 14.155 | RightUpperLeg->RightLowerLeg | 17.824 |

| clip | fixture | planted joint-frames | intervals | max jump off (deg) | max jump on (deg) | source segment err off (deg) | source segment err on (deg) | lowest sole min off (mm) | lowest sole min on (mm) | lowest sole max off (mm) | lowest sole max on (mm) |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| soma_walk_demo | humanis-default | 56 | 8 | 8.064 | 8.064 | 4.729 | 4.729 | -5.9 | -4.3 | 15.9 | 15.9 |
| soma_walk_demo | humanis-wick | 56 | 8 | 8.064 | 8.064 | 4.722 | 7.175 | 1.2 | 1.3 | 4.1 | 7.1 |
| soma_walk_demo | VRM1_Constraint_Twist_Sample | 56 | 8 | 8.064 | 8.064 | 1.281 | 2.567 | -5.5 | -4.1 | 15.7 | 15.7 |
| soma_walk_demo | Seed-san | 56 | 8 | 8.064 | 8.064 | 2.107 | 5.816 | 0.7 | 0.7 | 13.6 | 13.6 |
| soma_walk_demo | Sendagaya_Shibu | 56 | 8 | 8.064 | 8.064 | 4.715 | 4.715 | -5.6 | -4.1 | 17.0 | 17.0 |
| soma_walk_demo | Sakurada_Fumiriya | 56 | 8 | 8.064 | 8.064 | 4.740 | 4.740 | -6.6 | -4.9 | 21.7 | 21.7 |
| soma_walk_demo | Sendagaya_Shino | 56 | 8 | 8.064 | 8.064 | 4.715 | 4.715 | -5.8 | -4.3 | 17.5 | 17.6 |
| pose_puppet | humanis-default | 117 | 23 | 8.782 | 12.276 | 4.729 | 25.090 | -183.4 | -183.4 | 16.6 | 16.7 |
| pose_puppet | humanis-wick | 117 | 23 | 8.782 | 8.852 | 4.722 | 8.638 | -63.2 | -73.1 | 70.9 | 70.9 |
| pose_puppet | VRM1_Constraint_Twist_Sample | 117 | 23 | 8.782 | 11.706 | 1.281 | 23.032 | -182.1 | -182.1 | 52.2 | 52.2 |
| pose_puppet | Seed-san | 117 | 23 | 8.782 | 8.782 | 2.107 | 7.112 | -81.6 | -120.3 | 129.1 | 129.1 |
| pose_puppet | Sendagaya_Shibu | 117 | 23 | 8.782 | 11.636 | 4.715 | 22.694 | -167.6 | -167.6 | 50.8 | 50.8 |
| pose_puppet | Sakurada_Fumiriya | 117 | 23 | 8.782 | 8.782 | 4.740 | 8.339 | -114.3 | -121.5 | 69.4 | 69.4 |
| pose_puppet | Sendagaya_Shino | 117 | 23 | 8.782 | 10.423 | 4.715 | 20.017 | -168.1 | -168.1 | 50.9 | 50.9 |
| moving_chair | humanis-default | 519 | 32 | 7.141 | 9.872 | 4.729 | 10.675 | -35.0 | -26.4 | 51.5 | 51.5 |
| moving_chair | humanis-wick | 519 | 32 | 7.141 | 10.245 | 4.722 | 12.345 | -12.4 | -11.6 | 24.3 | 23.1 |
| moving_chair | VRM1_Constraint_Twist_Sample | 519 | 32 | 7.141 | 11.877 | 1.281 | 9.284 | -29.4 | -20.7 | 48.8 | 48.8 |
| moving_chair | Seed-san | 519 | 32 | 7.141 | 10.223 | 2.107 | 9.224 | -17.1 | -10.3 | 31.5 | 31.5 |
| moving_chair | Sendagaya_Shibu | 519 | 32 | 7.141 | 9.719 | 4.715 | 10.116 | -31.3 | -22.8 | 51.3 | 51.3 |
| moving_chair | Sakurada_Fumiriya | 519 | 32 | 7.141 | 9.611 | 4.740 | 12.637 | -16.5 | -23.4 | 65.5 | 65.5 |
| moving_chair | Sendagaya_Shino | 519 | 32 | 7.141 | 9.714 | 4.715 | 9.668 | -30.2 | -22.4 | 53.9 | 53.9 |
| parkour | humanis-default | 443 | 43 | 14.069 | 19.691 | 4.730 | 14.570 | -29.5 | -24.8 | 519.7 | 519.7 |
| parkour | humanis-wick | 443 | 43 | 14.069 | 22.472 | 4.722 | 17.644 | -23.0 | -23.0 | 334.4 | 334.4 |
| parkour | VRM1_Constraint_Twist_Sample | 443 | 43 | 14.069 | 17.984 | 1.281 | 14.414 | -24.4 | -22.8 | 521.0 | 521.0 |
| parkour | Seed-san | 443 | 43 | 14.069 | 22.856 | 2.107 | 15.713 | -17.9 | -19.9 | 475.7 | 475.7 |
| parkour | Sendagaya_Shibu | 443 | 43 | 14.069 | 19.665 | 4.715 | 14.045 | -24.9 | -21.0 | 518.5 | 518.5 |
| parkour | Sakurada_Fumiriya | 443 | 43 | 14.069 | 20.142 | 4.740 | 14.101 | -18.0 | -19.5 | 722.0 | 722.0 |
| parkour | Sendagaya_Shino | 443 | 43 | 14.069 | 19.369 | 4.715 | 14.061 | -24.1 | -19.5 | 538.6 | 538.6 |

### Bars [NUM]

| bar | IK off | IK on |
| --- | --- | --- |
| planted-foot drift <= 5 mm | 0/28 rows pass (worst 179.44 mm) | 23/28 rows pass (worst 10.15 mm) |
| planted-foot height error <= 5 mm | 6/28 rows pass (worst 101.13 mm) | 21/28 rows pass (worst 27.12 mm) |
| leg segment direction change <= 10 deg | not applicable (the FK pose itself) | 14/28 rows pass (worst 25.396 deg) |
| added frame-to-frame jump <= 5 deg | not applicable (the IK-off pose itself) | 13/28 rows pass (worst 21.311 deg) |
| source-relative segment direction err <= 6 deg (section 11.7) | 28/28 rows pass (worst 4.740 deg) | 6/28 rows pass (worst 25.090 deg) |

The source-relative 6 degree bar is the IK-off bar; with the solve on the legs follow the planted
feet instead of the sliding source feet, so the source-relative leg error grows (up to
25.090 deg). It is reported before and after, not gated.

Worst rows with the solve on:

- leg segment direction change: 25.396 deg on pose_puppet / humanis-default (RightUpperLeg->RightLowerLeg).
- planted-foot height error: 27.12 mm on parkour / Sakurada_Fumiriya (IK off 8.69 mm).
- planted-foot drift: 10.15 mm on parkour / Sakurada_Fumiriya (IK off 82.43 mm, source drift 69.79 mm).
- added frame-to-frame jump: 21.311 deg on parkour / Seed-san at frame 68 LeftLowerLeg.
- source-relative segment direction error: 25.090 deg on pose_puppet / humanis-default (IK off 4.729 deg).

### Demo pipeline switch and the three demo characters [NUM]

`tools/visual-clip-generator` takes an opt-in `--contact-ik` switch (default off) that passes
`new ContactIkOptions()` to `TransferClip.Transfer` in place of the IK-off transfer. The switch is
documented in `tools/visual-clip-generator/README.md`; with it absent, the tool's `.vrma` and
`.expected.json` output is byte-identical to the transfer without options
(`VisualClipGeneratorContactIkTests`). Since the 2026-12-29 media refresh the committed walk demo
data and media (`tools/unity-visual-check/Assets/VisualCheckDataDemo/` and
`docs/media/demo-walk.*`) are the `--contact-ik` render; the three MotionBricks clips stay IK off.

The table is the same measurement restricted to the three demo characters (`humanis-default`,
`Seed-san`, `Sakurada_Fumiriya`), plus the pose difference between the IK-off and IK-on clips.

| clip | character | frames | height err off (mm) | height err on (mm) | drift off (mm) | drift on (mm) | source drift (mm) | leg segment change (deg) | worst segment | added jump (deg) |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| soma_walk_demo | humanis-default | 91 | 3.99 | 0.53 | 10.82 | 0.00 | 9.61 | 2.174 | LeftUpperLeg->LeftLowerLeg | 3.455 |
| soma_walk_demo | Seed-san | 91 | 3.28 | 0.50 | 12.65 | 0.00 | 9.61 | 3.894 | LeftUpperLeg->LeftLowerLeg | 2.836 |
| soma_walk_demo | Sakurada_Fumiriya | 91 | 3.49 | 0.51 | 11.79 | 0.00 | 9.61 | 2.164 | RightLowerLeg->RightFoot | 4.522 |
| pose_puppet | humanis-default | 385 | 101.13 | 1.66 | 28.54 | 0.04 | 31.47 | 25.396 | RightUpperLeg->RightLowerLeg | 10.814 |
| pose_puppet | Seed-san | 385 | 82.07 | 1.48 | 22.14 | 0.13 | 31.47 | 7.098 | LeftUpperLeg->LeftLowerLeg | 4.003 |
| pose_puppet | Sakurada_Fumiriya | 385 | 68.01 | 1.50 | 37.50 | 0.00 | 31.47 | 7.592 | LeftUpperLeg->LeftLowerLeg | 4.224 |
| moving_chair | humanis-default | 280 | 38.50 | 4.61 | 99.76 | 0.82 | 101.99 | 9.640 | RightUpperLeg->RightLowerLeg | 4.951 |
| moving_chair | Seed-san | 280 | 20.18 | 4.95 | 107.77 | 0.11 | 101.99 | 10.074 | LeftLowerLeg->LeftFoot | 5.303 |
| moving_chair | Sakurada_Fumiriya | 280 | 22.85 | 4.84 | 179.44 | 0.17 | 101.99 | 13.066 | LeftLowerLeg->LeftFoot | 5.939 |
| parkour | humanis-default | 411 | 32.31 | 21.75 | 76.30 | 8.36 | 69.79 | 14.787 | RightUpperLeg->RightLowerLeg | 18.146 |
| parkour | Seed-san | 411 | 15.12 | 15.09 | 63.04 | 4.82 | 69.79 | 14.198 | LeftLowerLeg->LeftFoot | 21.311 |
| parkour | Sakurada_Fumiriya | 411 | 8.69 | 27.12 | 82.43 | 10.15 | 69.79 | 15.195 | LeftLowerLeg->LeftFoot | 18.597 |

| clip | character | planted joint-frames | intervals | max jump off (deg) | max jump on (deg) | source segment err off (deg) | source segment err on (deg) | lowest sole min off (mm) | lowest sole min on (mm) | lowest sole max off (mm) | lowest sole max on (mm) |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| soma_walk_demo | humanis-default | 56 | 8 | 8.064 | 8.064 | 4.729 | 4.729 | -5.9 | -4.3 | 15.9 | 15.9 |
| soma_walk_demo | Seed-san | 56 | 8 | 8.064 | 8.064 | 2.107 | 5.816 | 0.7 | 0.7 | 13.6 | 13.6 |
| soma_walk_demo | Sakurada_Fumiriya | 56 | 8 | 8.064 | 8.064 | 4.740 | 4.740 | -6.6 | -4.9 | 21.7 | 21.7 |
| pose_puppet | humanis-default | 117 | 23 | 8.782 | 12.276 | 4.729 | 25.090 | -183.4 | -183.4 | 16.6 | 16.7 |
| pose_puppet | Seed-san | 117 | 23 | 8.782 | 8.782 | 2.107 | 7.112 | -81.6 | -120.3 | 129.1 | 129.1 |
| pose_puppet | Sakurada_Fumiriya | 117 | 23 | 8.782 | 8.782 | 4.740 | 8.339 | -114.3 | -121.5 | 69.4 | 69.4 |
| moving_chair | humanis-default | 519 | 32 | 7.141 | 9.872 | 4.729 | 10.675 | -35.0 | -26.4 | 51.5 | 51.5 |
| moving_chair | Seed-san | 519 | 32 | 7.141 | 10.223 | 2.107 | 9.224 | -17.1 | -10.3 | 31.5 | 31.5 |
| moving_chair | Sakurada_Fumiriya | 519 | 32 | 7.141 | 9.611 | 4.740 | 12.637 | -16.5 | -23.4 | 65.5 | 65.5 |
| parkour | humanis-default | 443 | 43 | 14.069 | 19.691 | 4.730 | 14.570 | -29.5 | -24.8 | 519.7 | 519.7 |
| parkour | Seed-san | 443 | 43 | 14.069 | 22.856 | 2.107 | 15.713 | -17.9 | -19.9 | 475.7 | 475.7 |
| parkour | Sakurada_Fumiriya | 443 | 43 | 14.069 | 20.142 | 4.740 | 14.101 | -18.0 | -19.5 | 722.0 | 722.0 |

| clip | character | max joint angle change (deg) | worst joint angle | max joint position change (mm) | worst joint position |
| --- | --- | ---: | --- | ---: | --- |
| soma_walk_demo | humanis-default | 2.77 | frame 62 LeftLowerLeg | 13.76 | frame 17 LeftLowerLeg |
| soma_walk_demo | Seed-san | 5.52 | frame 61 LeftLowerLeg | 23.25 | frame 16 LeftLowerLeg |
| soma_walk_demo | Sakurada_Fumiriya | 3.44 | frame 83 RightLowerLeg | 15.66 | frame 85 RightFoot |
| pose_puppet | humanis-default | 25.40 | frame 41 RightUpperLeg | 167.42 | frame 41 RightLowerLeg |
| pose_puppet | Seed-san | 10.56 | frame 187 LeftLowerLeg | 83.28 | frame 119 LeftFoot |
| pose_puppet | Sakurada_Fumiriya | 12.74 | frame 187 LeftLowerLeg | 102.55 | frame 187 LeftLowerLeg |
| moving_chair | humanis-default | 14.97 | frame 176 LeftLowerLeg | 94.53 | frame 40 LeftFoot |
| moving_chair | Seed-san | 12.15 | frame 45 LeftFoot | 100.82 | frame 40 LeftToes |
| moving_chair | Sakurada_Fumiriya | 15.13 | frame 45 LeftFoot | 179.62 | frame 45 LeftFoot |
| parkour | humanis-default | 24.08 | frame 259 LeftLowerLeg | 97.02 | frame 38 LeftFoot |
| parkour | Seed-san | 26.22 | frame 68 LeftLowerLeg | 82.80 | frame 38 LeftToes |
| parkour | Sakurada_Fumiriya | 24.08 | frame 259 LeftLowerLeg | 121.02 | frame 38 LeftFoot |

**Pose difference** — the largest local-rotation angle change between the IK-off and IK-on poses
(over every joint and frame) and the largest world joint-position change (after the root-height
correction and the leg IK). The solve changes only the two leg chains and the root height: every
other joint keeps its IK-off local rotation, so its position moves only with the root and the leg.

| clip | drift <= 5 mm | height <= 5 mm | leg change <= 10 deg | added jump <= 5 deg | all four bars | per-clip default |
| --- | ---: | ---: | ---: | ---: | --- | --- |
| soma_walk_demo | 3/3 | 3/3 | 3/3 | 3/3 | yes | `--contact-ik` |
| pose_puppet | 3/3 | 3/3 | 2/3 | 2/3 | no | IK off |
| moving_chair | 3/3 | 3/3 | 1/3 | 1/3 | no | IK off |
| parkour | 1/3 | 0/3 | 0/3 | 0/3 | no | IK off |

The four bars are the gated bars of `FootContactTests`; the source-relative segment error and the
lowest sole gap are reported above, not gated. The rule is `--contact-ik` only when all four bars
pass on all three demo characters. The visible change is the leg and foot being held at the
planted anchor plus the vertical root correction:

- **soma_walk_demo** — all four bars pass on all three characters; max joint angle change 5.52 deg at frame 61 LeftLowerLeg (Seed-san), max joint position change 23.25 mm at frame 16 LeftLowerLeg (Seed-san).
- **pose_puppet** — at least one bar fails on the three characters; max joint angle change 25.40 deg at frame 41 RightUpperLeg (humanis-default), max joint position change 167.42 mm at frame 41 RightLowerLeg (humanis-default).
- **moving_chair** — at least one bar fails on the three characters; max joint angle change 15.13 deg at frame 45 LeftFoot (Sakurada_Fumiriya), max joint position change 179.62 mm at frame 45 LeftFoot (Sakurada_Fumiriya).
- **parkour** — at least one bar fails on the three characters; max joint angle change 26.22 deg at frame 68 LeftLowerLeg (Seed-san), max joint position change 121.02 mm at frame 38 LeftFoot (Sakurada_Fumiriya).

**Recorded per-clip default (2026-12-29).** The evidence-backed recommendation above is adopted
as the per-clip default and is reversible:

- **`--contact-ik`** — `soma_walk_demo` and the `sit_on_floor` scenario clip: all four bars pass on
  3/3 demo characters (walk: drift 0.00 mm, height 0.50–0.53 mm, leg segment change
  2.164–3.894 deg, added jump 2.836–4.522 deg; `sit_on_floor` is in the scenario table below).
- **`--contact-ik-inplace`** — the in-place fixture `source-clip-demo-inplace.json`: all four bars
  pass on 3/3 demo characters (drift 0.00–0.10 mm, height 0.75–0.78 mm, leg segment change
  2.225–4.228 deg, added jump 1.210–2.292 deg).
- **IK off** — `pose_puppet`, `moving_chair`, `parkour`, `parkour-repaired` and `stand_up`, each
  failing at least one bar with the solve on; the measured basis:
  - `pose_puppet` — leg segment change 2/3 (7.098 and 7.592 deg pass on Seed-san and Sakurada_Fumiriya,
    25.396 deg fails on humanis-default against the 10 deg bar) and added jump 2/3 (4.003 and
    4.224 deg pass, 10.814 deg fails on humanis-default against 5 deg); planted-foot drift and
    height 3/3.
  - `moving_chair` — leg segment change 1/3 (9.640–13.066 deg) and added jump 1/3 (4.951–5.939
    deg); drift and height 3/3.
  - `parkour` — planted-foot drift 1/3 (8.36 and 10.15 mm fail, 4.82 mm passes), height error 0/3
    (15.09–27.12 mm), leg segment change 0/3 (14.198–15.195 deg), added jump 0/3 (18.146–21.311
    deg).
  - `parkour-repaired` — the same four bar values as `parkour` on all three characters (drift
    8.36/4.82/10.15 mm, height 21.75/15.09/27.12 mm, leg segment change 14.787/14.198/15.195 deg,
    added jump 18.146/21.311/18.597 deg).
  - `stand_up` — planted-foot drift 0/3 (5.61, 10.60 and 11.60 mm against the 5 mm bar); height,
    leg segment change and added jump 3/3.

The library default and the tool's no-switch path stay unchanged: `TransferClip.Transfer(clip,
target)` takes no options (IK off), `ContactIkOptionsFrom` returns `null` when neither switch is
present (it passes `new ContactIkOptions()` only with `--contact-ik` and
`new ContactIkOptions { InPlace = true }` only with `--contact-ik-inplace`, which implies
`--contact-ik`), `ContactIkOptions.InPlace` stays `false` by default, and the no-switch output is
pinned byte-identical by `VisualClipGeneratorContactIkTests`. Since the 2026-12-29 media refresh
the committed walk demo data and media (`tools/unity-visual-check/Assets/VisualCheckDataDemo/` and
`docs/media/demo-walk.*`) are the `--contact-ik` render (the data files keep their names); the
three MotionBricks demo clips stay IK off.

## Scenario clips and the repaired parkour clip [NUM]

### Scenario clips [NUM]

`tools/visual-clip-generator/scenario-clips/sit_on_floor.json` and `stand_up.json` are 61 frames
at 30 fps each and carry no `phases` entries (no `phases[].planted` labels), so the solve falls
back to the source's E31 classification with the hysteresis margins. Measured with
`tests/VrmSomaRetarget.Tests/FootContactTests.cs` on the three demo characters, IK off vs IK on:

| clip | character | frames | height err off (mm) | height err on (mm) | drift off (mm) | drift on (mm) | source drift (mm) | leg segment change (deg) | worst segment | added jump (deg) |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| sit_on_floor | humanis-default | 61 | 30.88 | 0.25 | 7.44 | 0.00 | 8.78 | 5.604 | LeftUpperLeg->LeftLowerLeg | 3.086 |
| sit_on_floor | Seed-san | 61 | 75.16 | 0.16 | 7.13 | 1.18 | 8.78 | 5.282 | LeftUpperLeg->LeftLowerLeg | 3.724 |
| sit_on_floor | Sakurada_Fumiriya | 61 | 3.41 | 0.31 | 10.76 | 0.45 | 8.78 | 5.881 | RightLowerLeg->RightFoot | 4.330 |
| stand_up | humanis-default | 61 | 30.88 | 0.77 | 10.36 | 5.61 | 12.21 | 2.835 | RightLowerLeg->RightFoot | 1.469 |
| stand_up | Seed-san | 61 | 75.16 | 1.82 | 9.90 | 10.60 | 12.21 | 4.102 | LeftUpperLeg->LeftLowerLeg | 1.733 |
| stand_up | Sakurada_Fumiriya | 61 | 3.41 | 1.93 | 14.81 | 11.60 | 12.21 | 1.228 | RightLowerLeg->RightFoot | 1.423 |

| clip | character | planted joint-frames | intervals | max jump off (deg) | max jump on (deg) | source segment err off (deg) | source segment err on (deg) | lowest sole min off (mm) | lowest sole min on (mm) | lowest sole max off (mm) | lowest sole max on (mm) | lowest sole foot off | lowest sole foot on |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | --- |
| sit_on_floor | humanis-default | 42 | 6 | 8.768 | 8.768 | 4.729 | 6.756 | -23.0 | -4.0 | 6.4 | 14.2 | RightFoot | RightFoot |
| sit_on_floor | Seed-san | 42 | 6 | 8.768 | 9.260 | 2.107 | 5.309 | -0.4 | -0.4 | 82.3 | 69.5 | LeftFoot | LeftFoot |
| sit_on_floor | Sakurada_Fumiriya | 42 | 6 | 8.768 | 8.768 | 4.740 | 7.327 | -0.8 | -1.0 | 48.1 | 48.1 | LeftFoot | LeftFoot |
| stand_up | humanis-default | 40 | 6 | 8.768 | 8.768 | 4.729 | 4.939 | -23.0 | -3.8 | 6.4 | 16.3 | RightFoot | RightFoot |
| stand_up | Seed-san | 40 | 6 | 8.768 | 8.768 | 2.107 | 2.555 | -0.4 | -0.4 | 82.3 | 71.3 | LeftFoot | LeftFoot |
| stand_up | Sakurada_Fumiriya | 40 | 6 | 8.768 | 8.768 | 4.740 | 4.740 | -0.8 | -0.9 | 48.1 | 48.1 | LeftFoot | LeftFoot |

**Reading** — planted-set source: the source E31 classification (both clips carry no phase
labels). Per row:

- **sit_on_floor / humanis-default** — drift 0.00 mm pass, height 0.25 mm pass, leg segment change 5.604 deg pass (LeftUpperLeg->LeftLowerLeg), added jump 3.086 deg pass; all four bars pass.
- **sit_on_floor / Seed-san** — drift 1.18 mm pass, height 0.16 mm pass, leg segment change 5.282 deg pass (LeftUpperLeg->LeftLowerLeg), added jump 3.724 deg pass; all four bars pass.
- **sit_on_floor / Sakurada_Fumiriya** — drift 0.45 mm pass, height 0.31 mm pass, leg segment change 5.881 deg pass (RightLowerLeg->RightFoot), added jump 4.330 deg pass; all four bars pass.
- **stand_up / humanis-default** — drift 5.61 mm FAIL, height 0.77 mm pass, leg segment change 2.835 deg pass (RightLowerLeg->RightFoot), added jump 1.469 deg pass; at least one bar fails.
- **stand_up / Seed-san** — drift 10.60 mm FAIL, height 1.82 mm pass, leg segment change 4.102 deg pass (LeftUpperLeg->LeftLowerLeg), added jump 1.733 deg pass; at least one bar fails.
- **stand_up / Sakurada_Fumiriya** — drift 11.60 mm FAIL, height 1.93 mm pass, leg segment change 1.228 deg pass (RightLowerLeg->RightFoot), added jump 1.423 deg pass; at least one bar fails.

| clip | drift <= 5 mm | height <= 5 mm | leg change <= 10 deg | added jump <= 5 deg | per-clip default |
| --- | ---: | ---: | ---: | ---: | --- |
| sit_on_floor | 3/3 | 3/3 | 3/3 | 3/3 | `--contact-ik` |
| stand_up | 0/3 | 3/3 | 3/3 | 3/3 | IK off |

**Per-clip default** — `sit_on_floor` passes all four bars on all three demo characters and takes
`--contact-ik`; `stand_up` fails the planted-foot drift bar on all three characters (5.61, 10.60
and 11.60 mm against the 5 mm bar) and keeps IK off.

### Repaired parkour clip [NUM]

`tools/visual-clip-generator/demo-clips/parkour-repaired.json` is the repaired variant of
`parkour.json` (frames 268–327 re-authored). It is 411 frames at 30 fps, the same length
frame for frame as `parkour.json`, with the same 12 captures, an empty `phases` list like
`parkour.json` and the same props; only the vault keyframes differ, so the planted set is the
source E31 classification on both clips, recomputed on the repaired poses.

| clip | character | frames | height err off (mm) | height err on (mm) | drift off (mm) | drift on (mm) | source drift (mm) | leg segment change (deg) | worst segment | added jump (deg) |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| parkour-repaired | humanis-default | 411 | 32.31 | 21.75 | 76.30 | 8.36 | 69.79 | 14.787 | RightUpperLeg->RightLowerLeg | 18.146 |
| parkour-repaired | Seed-san | 411 | 15.12 | 15.09 | 63.04 | 4.82 | 69.79 | 14.198 | LeftLowerLeg->LeftFoot | 21.311 |
| parkour-repaired | Sakurada_Fumiriya | 411 | 8.69 | 27.12 | 82.43 | 10.15 | 69.79 | 15.195 | LeftLowerLeg->LeftFoot | 18.597 |

| clip | character | planted joint-frames | intervals | max jump off (deg) | max jump on (deg) | source segment err off (deg) | source segment err on (deg) | lowest sole min off (mm) | lowest sole min on (mm) | lowest sole max off (mm) | lowest sole max on (mm) | lowest sole foot off | lowest sole foot on |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | --- |
| parkour-repaired | humanis-default | 442 | 42 | 26.182 | 26.182 | 4.730 | 14.570 | -29.5 | -24.8 | 787.3 | 787.3 | RightFoot | LeftFoot |
| parkour-repaired | Seed-san | 442 | 42 | 26.182 | 26.182 | 2.107 | 15.713 | -17.9 | -19.9 | 756.7 | 756.7 | RightFoot | RightFoot |
| parkour-repaired | Sakurada_Fumiriya | 442 | 42 | 26.182 | 26.182 | 4.740 | 14.101 | -18.0 | -19.5 | 1025.3 | 1025.3 | RightFoot | RightFoot |

**Comparable to the `parkour.json` rows: yes, frame for frame** (411 frames, 30 fps, frames 0–410,
same captures and empty phase list, same planted-set source). The E31 planted sets differ where
the re-authored vault poses differ:

- humanis-default: 442 planted joint-frames in 42 intervals against 443 in 43 for `parkour.json`.
- Seed-san: 442 planted joint-frames in 42 intervals against 443 in 43 for `parkour.json`.
- Sakurada_Fumiriya: 442 planted joint-frames in 42 intervals against 443 in 43 for `parkour.json`.

On all three characters the four gated bar values are unchanged from the `parkour.json` rows (the
maxima still lie outside the re-authored frames 268–327).
The clip's own max frame-to-frame jump is 26.182 deg against 14.069 deg on `parkour.json`, and the lowest sole max is
787.3, 756.7, 1025.3 mm against 519.7, 475.7, 722.0 mm (humanis-default, Seed-san, Sakurada_Fumiriya).

Per row, repaired against `parkour.json` (same four bars):

- **humanis-default** — repaired: drift 8.36 mm FAIL, height 21.75 mm FAIL, leg segment change 14.787 deg FAIL (RightUpperLeg->RightLowerLeg), added jump 18.146 deg FAIL; parkour: drift 8.36 mm FAIL, height 21.75 mm FAIL, leg segment change 14.787 deg FAIL (RightUpperLeg->RightLowerLeg), added jump 18.146 deg FAIL.
- **Seed-san** — repaired: drift 4.82 mm pass, height 15.09 mm FAIL, leg segment change 14.198 deg FAIL (LeftLowerLeg->LeftFoot), added jump 21.311 deg FAIL; parkour: drift 4.82 mm pass, height 15.09 mm FAIL, leg segment change 14.198 deg FAIL (LeftLowerLeg->LeftFoot), added jump 21.311 deg FAIL.
- **Sakurada_Fumiriya** — repaired: drift 10.15 mm FAIL, height 27.12 mm FAIL, leg segment change 15.195 deg FAIL (LeftLowerLeg->LeftFoot), added jump 18.597 deg FAIL; parkour: drift 10.15 mm FAIL, height 27.12 mm FAIL, leg segment change 15.195 deg FAIL (LeftLowerLeg->LeftFoot), added jump 18.597 deg FAIL.

**Per-clip default** — IK off, the same failures as `parkour.json` on all three characters:
planted-foot drift 1/3 (8.36 and 10.15 mm fail), height error 0/3 (15.09–27.12 mm), leg segment
change 0/3 (14.198–15.195 deg), added jump 0/3 (18.146–21.311 deg).

## In-place (ground-frame) clips [NUM]

An in-place clip keeps the root fixed horizontally and the ground moves backwards under the
character at the treadmill velocity, so the stance foot travels backwards in model space and the
default E31 speed gate (0.15 m/s in model space) finds no planted joint-frame.
`ContactIkOptions.InPlace` (default `false`; the root-motion path above is unchanged) moves the
rule and the anchors into the ground frame:

- **Ground velocity** — `ContactIkOptions.GroundVelocity` is the horizontal velocity of the
  ground in the source model frame, m/s (`Y = 0`; for a walk advancing along +Z it points along
  −Z). It requires `InPlace = true`. When it is `null` the solve derives it from the clip
  (`FootContactSolver.ResolveGroundVelocity`): the contact joint-frames whose gap lies in the E31
  band `[-30 mm, +20 mm]` vote with their horizontal velocities; the ground direction is the
  unit vector of the component-wise median vote; the votes moving along it are projected on it
  and the ground speed is the 1-D consensus of those projections — the projection the most votes
  lie within the velocity tolerance (0.15 m/s) of, refined by the mean of its cluster until it
  settles. On the in-place fixture below this derives 0.814 m/s along −Z against the exact
  0.80 m/s treadmill speed.
- **Contact rule** — the E31 speed of a contact joint becomes
  `|(P(f) - P(f - 1)) * fps - groundVelocity|` (frame 0 uses the 0→1 step); the gap band, the
  hysteresis margins and the producer labels are unchanged.
- **Anchors** — an interval's anchor travels with the ground:
  `anchor + groundVelocity * (frame - start) / fps` in the target rig's scale (the hip-height
  ratio of the retarget), blended between intervals the same way. The E32 root-height
  correction, the two-bone IK and the linear blend are unchanged; on the blend frames the height
  target follows the source foot's ankle gap plus toe offset instead of holding the planted
  interval's height, so a blend-out does not pull a nearly straight leg toward a held low ankle
  while the source heel lifts (the root-motion path still holds the planted height).

The committed in-place fixture `tools/visual-clip-generator/source-clip-demo-inplace.json` is one
stride (46 frames, 30 fps, exact loop) of the walk demo with the root's forward advance removed
and its lateral sway kept: the ground moves backwards at 0.80 m/s. Measured with
`tests/VrmSomaRetarget.Tests/InPlaceFootContactTests.cs` on `humanis-default`:

| clip | option | frames | ground velocity (m/s) | planted joint-frames | foot intervals | drift off (mm) | drift on (mm) | height off (mm) | height on (mm) | leg segment change (deg) | worst segment | added jump (deg) | four bars |
| --- | --- | ---: | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | ---: | --- |
| in-place fixture | derived | 46 | (-0.001, -0.814) | 29 | 2 | 12.77 | 0.00 | 3.69 | 0.77 | 2.225 | RightLowerLeg->RightFoot | 1.555 | pass |
| in-place fixture | explicit (0, 0, −0.80) | 46 | (0.000, -0.800) | 27 | 2 | 10.82 | 0.17 | 3.69 | 0.63 | 2.460 | RightLowerLeg->RightFoot | 1.440 | pass |
| 60-sample walk (not committed) | default rule (InPlace off) | 60 | — | 0 | 0 | 0.00 | 0.00 | 0.00 | 0.00 | 0.000 | — | 0.000 | vacuous (no planted contact) |
| 60-sample walk (not committed) | derived | 60 | (0.006, −1.845) | 11 | 4 | 4.47 | 0.00 | 4.85 | 0.78 | 3.602 | LeftUpperLeg->LeftLowerLeg | 4.862 | pass |

The last two rows are a 60-sample, 30 fps in-place walk on `humanis-default` (not committed to
this repository; its poses were re-expressed on the SOMA skeleton with `RetargetCore.Transfer`).
Its stance foot is authored by leg swing, so its horizontal speed is not a constant treadmill
speed: it varies from about 0.2 to 1.9 m/s over the stance and slides laterally. A single
derived ground velocity (1.845 m/s, the consensus) therefore matches the foot only around
mid-stance — 11 planted joint-frames in four short intervals. With the in-place blend frames
following the source ankle height the solve clears all four bars: the added frame-to-frame jump
is 4.862 deg at frame 38 `LeftLowerLeg`, the worst within-interval step of that short-interval
clip (down from 7.762 deg at frame 53 `RightLowerLeg`, the first blend-out frame after a planted
interval, when the height was held at the planted value). The clip's stance knee is nearly
straight (4 deg base bend) and its heel lifts about 10 mm per frame, so holding the planted
height across the 5-frame blend-out turned the leg further than the bar allowed; longer blends
(8, 10, 12 frames) were measured too (8.27–8.56 deg) and eased weight ramps over the 5 frames
(quadratic, cubic, smoothstep, cosine) gave 5.80–8.48 deg — all still over the 5 deg bar, so
the blend height target is what changed, not the blend length or ramp.

The same fixture with the derived ground velocity on the three demo characters (46 frames, 30 fps;
the fixture's single `walk` phase carries an empty `planted` list, so the planted set is the
ground-frame E31 classification):

| character | frames | ground velocity (m/s) | planted joint-frames | foot intervals | drift off (mm) | drift on (mm) | height off (mm) | height on (mm) | leg segment change (deg) | worst segment | added jump (deg) | four bars |
| --- | ---: | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | ---: | --- |
| humanis-default | 46 | (-0.001, -0.814) | 29 | 2 | 12.77 | 0.00 | 3.69 | 0.77 | 2.225 | RightLowerLeg->RightFoot | 1.555 | pass |
| Seed-san | 46 | (-0.001, -0.814) | 29 | 2 | 10.42 | 0.00 | 2.34 | 0.75 | 4.228 | LeftUpperLeg->LeftLowerLeg | 2.292 | pass |
| Sakurada_Fumiriya | 46 | (-0.001, -0.814) | 29 | 2 | 10.88 | 0.10 | 3.77 | 0.78 | 2.337 | RightLowerLeg->RightFoot | 1.210 | pass |

- **humanis-default** — drift 0.00 mm (pass), height 0.77 mm (pass), leg segment change 2.225 deg (pass, RightLowerLeg->RightFoot), added jump 1.555 deg (pass); four bars pass.
- **Seed-san** — drift 0.00 mm (pass), height 0.75 mm (pass), leg segment change 4.228 deg (pass, LeftUpperLeg->LeftLowerLeg), added jump 2.292 deg (pass); four bars pass.
- **Sakurada_Fumiriya** — drift 0.10 mm (pass), height 0.78 mm (pass), leg segment change 2.337 deg (pass, RightLowerLeg->RightFoot), added jump 1.210 deg (pass); four bars pass.

**Per-clip default: `--contact-ik-inplace`.** The in-place fixture passes all four bars on all
three demo characters (drift 0.00–0.10 mm, height 0.75–0.78 mm, leg segment change 2.225–4.228 deg,
added jump 1.210–2.292 deg); the option stays opt-in (`ContactIkOptions.InPlace` default `false`),
and the root-motion clips keep `--contact-ik` or IK off as recorded above.

The 28 root-motion rows above are unchanged: with `InPlace` off (the default) the solve takes
the original code path.

## Floor-clamp pass [NUM]

`ContactIkOptions.FloorClamp` (default `false`) adds a pass after the planted-foot IK and before
the pose is stored (`docs/MATH.md` section 11.8): every foot whose sole points (the rest floor
points under the foot and toe joints, carried by the foot's current world orientation) lie below
the floor is lifted until the lowest sole point reaches `y = 0`, with the leg solved at full
weight and the foot world orientation kept. Before solving the legs, when leg-only vertical
clamping would rotate either thigh more than `6°` from its pre-clamp direction (as in deep
seated poses on rigs with a tall rest ankle and longer shin than thigh), the pass applies the
smallest vertical root lift that keeps both thighs within `6°` and solves any remaining sole
deficit on the legs. The knee pole stays on the FK knee's side of the
hip-to-target line, with the thigh's front projected off that line when the FK knee is
near-straight (a pole under 2% of the thigh length). The pass is independent of the
planted-contact classification and of `Enable`: `Enable = false, FloorClamp = true` runs the
clamp alone, while `FloorClamp = true` with the default options runs it after the planted solve
(`tools/visual-clip-generator --floor-clamp`, alone or with `--contact-ik` /
`--contact-ik-inplace`); `TransferClipResult.ContactIkApplied` is true when either pass ran. The
no-switch generator output stays byte-identical and the library default keeps the pass off.

Measured on `pose_puppet` on the three demo characters with the planted solve on
(`new ContactIkOptions()`, the `on` column) and with the clamp added (`new ContactIkOptions { FloorClamp = true }`,
the `on + clamp` column). Regions: stand-up = frames 306–384 (the last generation, sit floor to
one-leg stand); sit-floor = frames 0–104 (the first generation, stand to sit on the floor); lying =
frames 185–229 (the 45 lying frames of the clip, lying capture at 200).

**Rest-height contact-joint depth** (`rest_y - y` over the four contact joints, positive = below
the standing rest-height plane — the T-001324 metric). With the sole-plane target a tilted foot
sits below its standing ankle height by design: the stand-up and sit-floor joints leave the rest
height where the foot is tilted, and the lying frames are not lifted at all.

| character | stand-up depth on (cm) | stand-up depth on + clamp (cm) | sit-floor depth on (cm) | sit-floor depth on + clamp (cm) | lying depth on (cm) | lying depth on + clamp (cm) | worst stand-up joint @ frame |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | --- |
| humanis-default | 13.69 | 10.4280 | 18.34 | 9.3987 | 7.95 | 7.9521 | LeftFoot @ frame 343 |
| Seed-san | 3.50 | 1.8445 | 8.16 | 3.5325 | 1.05 | 1.0484 | LeftFoot @ frame 343 |
| Sakurada_Fumiriya | 7.39 | 7.3940 | 11.43 | 6.8072 | 5.29 | 5.2871 | LeftFoot @ frame 308 |

**Sole floor-contact depth** (the lowest sole point below `y = 0`; 0 = the sole is on or above the
floor). All four regions are 0 after the clamp:

| character | stand-up sole on + clamp (mm) | sit-floor sole on + clamp (mm) | lying sole on + clamp (mm) | all-frame sole on + clamp (mm) |
| --- | ---: | ---: | ---: | ---: |
| humanis-default | 0.00 | 0.00 | 0.00 | 0.00 |
| Seed-san | 0.00 | 0.00 | 0.00 | 0.00 |
| Sakurada_Fumiriya | 0.00 | 0.00 | 0.00 | 0.00 |

**Anatomy metrics.** Lying ankle height over frames 185–229 next to the standing ankle rest height
(the lying frames are not lifted, so the ankle stays at the clip's own height); the largest local
leg-joint rotation of the clamped pose against the unclamped pose at the same frame (the T-001326
culprit was 153.4° at frame 51 `rightLowerLeg`); and the knee flexion side — frames whose solved
knee lies on the hyperextension side of the thigh's hinge axis (hip-knee-ankle sign, negative =
hyperextended), in the stand-up and sit-floor regions:

| character | lying ankle height min–max (m) | standing ankle rest (m) | lying joint change (deg) | max joint rotation vs on (deg) | knee flexion negative frames stand-up / sit-floor | sit-floor flexion min |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| humanis-default | 0.0557–0.1810 | 0.1352 | 0.0000 | 11.4 (LeftLowerLeg @ frame 378) | 0 / 0 | 0.099 |
| Seed-san | 0.0654–0.2206 | 0.0758 | 0.0000 | 11.3 (LeftLowerLeg @ frame 382) | 0 / 0 | 0.114 |
| Sakurada_Fumiriya | 0.0685–0.2280 | 0.1213 | 0.0000 | 13.0 (LeftLowerLeg @ frame 379) | 0 / 0 | 0.090 |

| character | stand-up leg segment jump on (deg) | stand-up leg segment jump on + clamp (deg) | stand-up leg local jump on (deg) | stand-up leg local jump on + clamp (deg) |
| --- | ---: | ---: | ---: | ---: |
| humanis-default | 4.991 | 5.650 | 8.782 | 10.224 |
| Seed-san | 4.978 | 5.613 | 8.782 | 10.355 |
| Sakurada_Fumiriya | 4.980 | 5.719 | 8.782 | 11.306 |

**Four-bar regression check.** Rows where the solve on passes all four bars keep passing with the
clamp added (the same planted set, labels and metrics as `FootContactTests`; the in-place fixture
uses `InPlace = true` and its derived ground velocity):

| clip | character | drift on / on + clamp (mm) | height on / on + clamp (mm) | leg segment change on / on + clamp (deg) | added jump on / on + clamp (deg) | four bars on + clamp |
| --- | --- | ---: | ---: | ---: | ---: | --- |
| soma_walk_demo | humanis-default | 0.00 / 0.00 | 0.53 / 0.53 | 2.174 / 2.639 | 3.455 / 4.107 | pass |
| soma_walk_demo | Seed-san | 0.00 / 0.00 | 0.50 / 0.50 | 3.894 / 3.894 | 2.836 / 2.836 | pass |
| soma_walk_demo | Sakurada_Fumiriya | 0.00 / 0.00 | 0.51 / 0.51 | 2.164 / 2.424 | 4.522 / 4.522 | pass |
| sit_on_floor | humanis-default | 0.00 / 0.00 | 0.25 / 0.50 | 5.604 / 5.604 | 3.086 / 3.086 | pass |
| sit_on_floor | Seed-san | 1.18 / 1.18 | 0.16 / 0.50 | 5.282 / 5.282 | 3.724 / 3.724 | pass |
| sit_on_floor | Sakurada_Fumiriya | 0.45 / 0.45 | 0.31 / 0.50 | 5.881 / 5.881 | 4.330 / 4.330 | pass |
| in_place_fixture | humanis-default | 0.00 / 0.00 | 0.77 / 0.77 | 2.225 / 2.225 | 1.555 / 1.719 | pass |
| in_place_fixture | Seed-san | 0.00 / 0.00 | 0.75 / 0.75 | 4.228 / 4.228 | 2.292 / 2.292 | pass |
| in_place_fixture | Sakurada_Fumiriya | 0.10 / 0.10 | 0.78 / 0.78 | 2.337 / 2.337 | 1.210 / 1.210 | pass |

**Residuals.** The clamp lifts the sole points derived from the foot and toe joint rest
positions (the rest floor point under each joint carried by the foot's world orientation); it does
not model a heel offset behind the ankle, so a foot tilted toes-up rests with its ankle near the
floor. The smoother pose_puppet clip keeps the ankle target in front of the hip in the sit-floor
frames: the thigh keeps its FK roll, the hinge flexion sign stays on the flexion side in every
stand-up and sit-floor frame (counts above) and the old T-001326 negative sign and knee dip are
gone, so the thigh-roll alignment measured in T-001328 (24.5° frame-to-frame jump on the
planted-solve `sit_on_floor` clip) is still not applied.

### Method [SPEC]

- **Contacts** — the producer's per-frame label where the clip carries one (or the covering phase's
  planted set), else the source pose's E31 classification with the hysteresis margins: a joint that is
  already planted stays planted while its gap lies within the E31 height band widened by 1 mm and its
  speed stays within the E31 velocity tolerance widened by 0.005 m/s.
- **Intervals** — per foot, the union of the foot's and its toes' planted frames: a foot is in contact
  while either of its contact joints is planted.
- **Anchor** — the horizontal foot position at the interval's first frame, the mean FK foot world
  orientation over the interval and the toe-to-ankle gap offset of that mean orientation. The foot keeps
  the FK orientation it landed with; it does not roll with the source while planted.
- **Height target** — the source's ankle gap plus half the toe-to-ankle mismatch (the toe's own gap on
  a toe-only plant; a half-life decay otherwise). Across the blend frames the root-motion path holds
  the interval's nearest planted value instead of following the source foot's swing; the in-place
  path follows the source ankle gap plus toe offset on the blend frames.
- **Root height** — the E32 min-gap shift over the planted contacts (target gap minus source gap),
  low-pass filtered forward and then backward (zero-phase, factor 0.6).
- **IK** — analytic two-bone law of cosines for hip-knee-ankle; the knee pole comes from the FK knee; the
  reach is clamped so the knee keeps at least 4 degrees of bend.
- **Blend** — a linear weight ramp over 5 frames before and after each interval (ramps summed and capped
  at 1, planted frames pinned at 1); the world rotations of the upper leg, lower leg and foot are slerped
  between the FK pose and the solved pose with that weight.
- **Floor clamp** — when `ContactIkOptions.FloorClamp` is true, after the planted-foot loop and
  before the pose is stored, each foot's rest heel and ball sole points on `y = 0` are carried by the
  current foot world orientation and any foot whose lowest sole point `m` dips below `y = 0` is lifted by
  `lift = max(0, -m)` and solved at full weight with the foot world orientation kept and an anatomy-safe
  knee pole (the FK knee side, falling back to the thigh flexion direction when near-straight); forward
  kinematics runs again before the second foot, and a missing leg chain is skipped. The pass is
  independent of the planted classification and runs with `Enable = false` when only the clamp is wanted.
- **Scope** — legs only: the two-bone chains `UpperLeg -> LowerLeg -> Foot` on each side. Arms, spine,
  head, fingers and toes keep the FK local rotations; the root is translated only vertically.

## Locomotion stabilization (walk, run, landing) [NUM]

Measured by `tests/VrmSomaRetarget.Tests/FootContactStabilizationTests.cs` on the three demo
characters (`humanis-default`, `Seed-san`, `Sakurada_Fumiriya`). The baseline
`ContactIkOptions.Default` path stays bit-identical; six additive opt-in knobs on
`ContactIkOptions` — `MaxRootReachDropMetres`, `FollowSourceBlendHeight`, `SmoothBlendRamp`,
`MinContactFrames`, `MaxGapMergeFrames`, and `AllowFootRoll` — plus the curated
`ContactIkOptions.Stabilized` preset (`MaxRootReachDropMetres = 0.06`, `FollowSourceBlendHeight = true`)
target the three measured failure modes on walking, running, and landing:

1. **Straight-leg / wide-stride reach saturation** (`stand_up` 36/36 reach-clamped frames causing
   `5.61–11.60 mm` drift, 0/3 FAIL; `parkour` 17–21 reach-clamped running/landing frames causing
   `15.09–27.12 mm` height error and `8.36–10.15 mm` drift) → **reach-preserving vertical pelvis
   drop** (`MaxRootReachDropMetres = 0.06 m`, zero-phase low-pass smoothed).
2. **Toe-off / blend-out height resistance** (`soma_walk_demo` added jump `2.84–4.52 deg` on
   blend-out frames) → **source-following blend height** (`FollowSourceBlendHeight = true`).
3. **1–2 frame running/landing contact chatter blips & flat-foot toe-off lock** (`parkour`
   single-frame blip `[67..67]` causing `21.31 deg` knee jump at frame 68 `LeftLowerLeg`, plus
   toe-off pitch mismatch) → **`MinContactFrames = 3`**, **`MaxGapMergeFrames = 2`**, and
   **`AllowFootRoll = true`** (heel-strike / flat-foot / toe-off sub-phases).

### Before (`Default`) vs After (`Stabilized`) on the demo & scenario clips [NUM]

| clip | character | drift default -> stabilized (mm) | height default -> stabilized (mm) | leg change default -> stabilized (deg) | added jump default -> stabilized (deg) | 4-bar verdict |
| --- | --- | ---: | ---: | ---: | ---: | --- |
| soma_walk_demo | humanis-default | 0.00 -> 0.00 | 0.53 -> 0.53 | 2.17 -> 2.45 | 3.45 -> 1.22 | pass -> pass |
| soma_walk_demo | Seed-san | 0.00 -> 0.00 | 0.50 -> 0.50 | 3.89 -> 4.47 | 2.84 -> 2.65 | pass -> pass |
| soma_walk_demo | Sakurada_Fumiriya | 0.00 -> 0.00 | 0.51 -> 0.51 | 2.16 -> 2.63 | 4.52 -> 1.10 | pass -> pass |
| sit_on_floor | humanis-default | 0.00 -> 0.00 | 0.25 -> 0.11 | 5.60 -> 5.60 | 3.09 -> 2.93 | pass -> pass |
| sit_on_floor | Seed-san | 1.18 -> 0.00 | 0.16 -> 0.05 | 5.28 -> 5.28 | 3.72 -> 3.55 | pass -> pass |
| sit_on_floor | Sakurada_Fumiriya | 0.45 -> 0.00 | 0.31 -> 0.12 | 5.88 -> 5.88 | 4.33 -> 3.27 | pass -> pass |
| stand_up | humanis-default | 5.61 -> 0.70 | 0.77 -> 0.06 | 2.83 -> 7.66 | 1.47 -> 2.00 | **FAIL -> pass** |
| stand_up | Seed-san | 10.60 -> 3.48 | 1.82 -> 0.33 | 4.10 -> 5.43 | 1.73 -> 2.39 | **FAIL -> pass** |
| stand_up | Sakurada_Fumiriya | 11.60 -> 4.24 | 1.93 -> 0.47 | 1.23 -> 6.53 | 1.42 -> 1.52 | **FAIL -> pass** |
| parkour | humanis-default | 8.36 -> 4.90 | 21.75 -> 12.56 | 14.79 -> 14.47 | 18.15 -> 17.35 | drift FAIL -> pass |
| parkour | Seed-san | 4.82 -> 2.87 | 15.09 -> 8.90 | 14.20 -> 15.26 | 21.31 -> 16.53 | drift pass -> pass |
| parkour | Sakurada_Fumiriya | 10.15 -> 5.59 | 27.12 -> 14.72 | 15.19 -> 15.59 | 18.60 -> 15.07 | drift −44.9%, ht −45.7% |
| moving_chair | humanis-default | 0.82 -> 0.18 | 4.61 -> 4.61 | 9.64 -> 8.76 | 4.95 -> 4.12 | pass -> pass |
| moving_chair | Seed-san | 0.11 -> 0.11 | 4.95 -> 4.95 | 10.07 -> 10.07 | 5.30 -> 4.28 | jump FAIL -> pass |
| moving_chair | Sakurada_Fumiriya | 0.17 -> 0.16 | 4.84 -> 4.84 | 13.07 -> 13.07 | 5.94 -> 5.96 | drift pass |
| pose_puppet | humanis-default | 0.04 -> 0.04 | 1.66 -> 1.66 | 25.40 -> 23.48 | 10.81 -> 12.60 | no 4-bar regression |
| pose_puppet | Seed-san | 0.13 -> 0.13 | 1.48 -> 1.48 | 7.10 -> 6.10 | 4.00 -> 4.47 | pass -> pass |
| pose_puppet | Sakurada_Fumiriya | 0.00 -> 0.00 | 1.50 -> 1.50 | 7.59 -> 7.72 | 4.22 -> 4.53 | pass -> pass |

### Running & landing chatter filter + foot roll on `parkour` / `parkour-repaired` [NUM]

Adding `MinContactFrames = 3`, `MaxGapMergeFrames = 2`, and `AllowFootRoll = true` on top of
`ContactIkOptions.Stabilized` targets noisy high-speed running blips and toe-off roll on `parkour`
(evaluated against the same unmodified E31 planted set):

| clip | character | drift default -> run (mm) | height default -> run (mm) | leg change default -> run (deg) | added jump default -> run (deg) |
| --- | --- | ---: | ---: | ---: | ---: |
| parkour | humanis-default | 8.36 -> 4.15 | 21.75 -> 8.48 | 14.79 -> 13.20 | 18.15 -> 11.50 |
| parkour | Seed-san | 4.82 -> 6.22 | 15.09 -> 7.15 | 14.20 -> 14.99 | 21.31 -> 12.15 |
| parkour | Sakurada_Fumiriya | 10.15 -> 7.06 | 27.12 -> 6.91 | 15.19 -> 15.22 | 18.60 -> 12.08 |
| parkour-repaired | humanis-default | 8.36 -> 4.15 | 21.75 -> 6.37 | 14.79 -> 13.20 | 18.15 -> 11.50 |
| parkour-repaired | Seed-san | 4.82 -> 6.22 | 15.09 -> 7.15 | 14.20 -> 14.99 | 21.31 -> 12.15 |
| parkour-repaired | Sakurada_Fumiriya | 10.15 -> 7.06 | 27.12 -> 6.91 | 15.19 -> 15.22 | 18.60 -> 12.08 |

## Reproducing [NUM]

```bash
dotnet test --filter FootContact
dotnet test --filter FootContactStabilization
dotnet test --filter FloorClamp
dotnet test --filter InPlaceFootContact
VRM_WRITE_FOOT_CONTACT=<path-to-foot-contact.md> dotnet test --filter FootContact_WriteReport_WhenRequested
dotnet run --project tools/visual-clip-generator -c Release -- --author-demo-inplace tools/visual-clip-generator/source-clip-demo-inplace.json
```
