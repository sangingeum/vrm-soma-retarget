# Foot contact solve and two-bone leg IK

Measured by `tests/VrmSomaRetarget.Tests/FootContactTests.cs` from the four committed clips in
`tools/visual-clip-generator/` (`source-clip-demo.json`, `demo-clips/pose_puppet.json`,
`demo-clips/moving_chair.json`, `demo-clips/parkour.json`) on all seven VRM fixtures.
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
  maximum increase over joints and frames. **Bar: 5 degrees.** The clips' own jumps reach 8.06 to
  12.91 degrees, so an absolute 5 degree bound is not a property of the clips; the bar is the jump the
  solve adds above the baseline.
- **Source-relative segment direction error** — the section 11.7 metric (target against source, eight
  segments), shown before and after because the solve deliberately moves the legs: the source's own
  planted feet slide (source drift up to 56.26 mm) while the IK holds the target's feet. The 6 degree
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
| pose_puppet | humanis-default | 229 | 83.19 | 1.32 | 25.69 | 5.65 | 27.73 | 17.940 | LeftLowerLeg->LeftFoot | 41.690 |
| pose_puppet | humanis-wick | 229 | 40.92 | 1.35 | 16.42 | 3.46 | 27.73 | 11.242 | LeftUpperLeg->LeftLowerLeg | 12.544 |
| pose_puppet | VRM1_Constraint_Twist_Sample | 229 | 60.58 | 1.26 | 28.36 | 4.29 | 27.73 | 14.960 | LeftUpperLeg->LeftLowerLeg | 19.924 |
| pose_puppet | Seed-san | 229 | 76.45 | 1.40 | 35.44 | 5.96 | 27.73 | 13.180 | LeftLowerLeg->LeftFoot | 6.426 |
| pose_puppet | Sendagaya_Shibu | 229 | 49.85 | 1.29 | 26.31 | 4.80 | 27.73 | 14.737 | LeftUpperLeg->LeftLowerLeg | 25.730 |
| pose_puppet | Sakurada_Fumiriya | 229 | 67.24 | 2.12 | 35.85 | 4.93 | 27.73 | 12.522 | LeftLowerLeg->LeftFoot | 29.755 |
| pose_puppet | Sendagaya_Shino | 229 | 51.33 | 1.34 | 26.96 | 4.89 | 27.73 | 14.713 | LeftUpperLeg->LeftLowerLeg | 26.305 |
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
| pose_puppet | humanis-default | 108 | 13 | 137.532 | 137.532 | 4.729 | 20.101 | -436.8 | -436.8 | 0.5 | 20.1 |
| pose_puppet | humanis-wick | 108 | 13 | 137.532 | 137.532 | 4.722 | 12.171 | -256.9 | -256.9 | 42.3 | 42.3 |
| pose_puppet | VRM1_Constraint_Twist_Sample | 108 | 13 | 137.532 | 137.532 | 1.281 | 14.850 | -416.7 | -416.7 | 15.0 | 20.1 |
| pose_puppet | Seed-san | 108 | 13 | 137.532 | 137.532 | 2.107 | 11.231 | -332.1 | -332.1 | 92.0 | 92.0 |
| pose_puppet | Sendagaya_Shibu | 108 | 13 | 137.532 | 137.532 | 4.715 | 14.201 | -420.8 | -420.8 | 18.2 | 20.1 |
| pose_puppet | Sakurada_Fumiriya | 108 | 13 | 137.532 | 137.532 | 4.740 | 14.068 | -463.2 | -463.2 | 14.3 | 20.1 |
| pose_puppet | Sendagaya_Shino | 108 | 13 | 137.532 | 137.532 | 4.715 | 14.101 | -430.3 | -430.3 | 17.3 | 20.1 |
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
| planted-foot drift <= 5 mm | 0/28 rows pass (worst 179.44 mm) | 21/28 rows pass (worst 10.15 mm) |
| planted-foot height error <= 5 mm | 6/28 rows pass (worst 83.19 mm) | 21/28 rows pass (worst 27.12 mm) |
| leg segment direction change <= 10 deg | not applicable (the FK pose itself) | 11/28 rows pass (worst 17.940 deg) |
| added frame-to-frame jump <= 5 deg | not applicable (the IK-off pose itself) | 10/28 rows pass (worst 41.690 deg) |
| source-relative segment direction err <= 6 deg (section 11.7) | 28/28 rows pass (worst 4.740 deg) | 6/28 rows pass (worst 20.101 deg) |

The source-relative 6 degree bar is the IK-off bar; with the solve on the legs follow the planted
feet instead of the sliding source feet, so the source-relative leg error grows (up to
20.101 deg). It is reported before and after, not gated.

Worst rows with the solve on:

- leg segment direction change: 17.940 deg on pose_puppet / humanis-default (LeftLowerLeg->LeftFoot).
- planted-foot height error: 27.12 mm on parkour / Sakurada_Fumiriya (IK off 8.69 mm).
- planted-foot drift: 10.15 mm on parkour / Sakurada_Fumiriya (IK off 82.43 mm, source drift 69.79 mm).
- added frame-to-frame jump: 41.690 deg on pose_puppet / humanis-default at frame 102 LeftLowerLeg.
- source-relative segment direction error: 20.101 deg on pose_puppet / humanis-default (IK off 4.729 deg).

### Demo pipeline switch and the three demo characters [NUM]

`tools/visual-clip-generator` takes an opt-in `--contact-ik` switch (default off) that passes
`new ContactIkOptions()` to `TransferClip.Transfer` in place of the IK-off transfer. The switch is
documented in `tools/visual-clip-generator/README.md`; with it absent, the tool's `.vrma` and
`.expected.json` output is byte-identical to the transfer without options
(`VisualClipGeneratorContactIkTests`). The committed demo media and
`tools/unity-visual-check/Assets/VisualCheckDataDemo/` are generated without it.

The table is the same measurement restricted to the three demo characters (`humanis-default`,
`Seed-san`, `Sakurada_Fumiriya`), plus the pose difference between the IK-off and IK-on clips.

| clip | character | frames | height err off (mm) | height err on (mm) | drift off (mm) | drift on (mm) | source drift (mm) | leg segment change (deg) | worst segment | added jump (deg) |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| soma_walk_demo | humanis-default | 91 | 3.99 | 0.53 | 10.82 | 0.00 | 9.61 | 2.174 | LeftUpperLeg->LeftLowerLeg | 3.455 |
| soma_walk_demo | Seed-san | 91 | 3.28 | 0.50 | 12.65 | 0.00 | 9.61 | 3.894 | LeftUpperLeg->LeftLowerLeg | 2.836 |
| soma_walk_demo | Sakurada_Fumiriya | 91 | 3.49 | 0.51 | 11.79 | 0.00 | 9.61 | 2.164 | RightLowerLeg->RightFoot | 4.522 |
| pose_puppet | humanis-default | 229 | 83.19 | 1.32 | 25.69 | 5.65 | 27.73 | 17.940 | LeftLowerLeg->LeftFoot | 41.690 |
| pose_puppet | Seed-san | 229 | 76.45 | 1.40 | 35.44 | 5.96 | 27.73 | 13.180 | LeftLowerLeg->LeftFoot | 6.426 |
| pose_puppet | Sakurada_Fumiriya | 229 | 67.24 | 2.12 | 35.85 | 4.93 | 27.73 | 12.522 | LeftLowerLeg->LeftFoot | 29.755 |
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
| pose_puppet | humanis-default | 108 | 13 | 137.532 | 137.532 | 4.729 | 20.101 | -436.8 | -436.8 | 0.5 | 20.1 |
| pose_puppet | Seed-san | 108 | 13 | 137.532 | 137.532 | 2.107 | 11.231 | -332.1 | -332.1 | 92.0 | 92.0 |
| pose_puppet | Sakurada_Fumiriya | 108 | 13 | 137.532 | 137.532 | 4.740 | 14.068 | -463.2 | -463.2 | 14.3 | 20.1 |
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
| pose_puppet | humanis-default | 30.06 | frame 102 LeftLowerLeg | 144.93 | frame 98 LeftLowerLeg |
| pose_puppet | Seed-san | 21.36 | frame 167 LeftFoot | 102.81 | frame 167 LeftToes |
| pose_puppet | Sakurada_Fumiriya | 22.19 | frame 101 LeftLowerLeg | 132.39 | frame 101 LeftLowerLeg |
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

| clip | drift <= 5 mm | height <= 5 mm | leg change <= 10 deg | added jump <= 5 deg | all four bars | recommendation |
| --- | ---: | ---: | ---: | ---: | --- | --- |
| soma_walk_demo | 3/3 | 3/3 | 3/3 | 3/3 | yes | use `--contact-ik` |
| pose_puppet | 1/3 | 3/3 | 0/3 | 0/3 | no | keep IK off |
| moving_chair | 3/3 | 3/3 | 1/3 | 1/3 | no | keep IK off |
| parkour | 1/3 | 0/3 | 0/3 | 0/3 | no | keep IK off |

The four bars are the gated bars of `FootContactTests`; the source-relative segment error and the
lowest sole gap are reported above, not gated. The recommendation is `use --contact-ik` only when
all four bars pass on all three demo characters. The visible change is the leg and foot being held
at the planted anchor plus the vertical root correction:

- **soma_walk_demo** — all four bars pass on all three characters; max joint angle change 5.52 deg at frame 61 LeftLowerLeg (Seed-san), max joint position change 23.25 mm at frame 16 LeftLowerLeg (Seed-san).
- **pose_puppet** — at least one bar fails on the three characters; max joint angle change 30.06 deg at frame 102 LeftLowerLeg (humanis-default), max joint position change 144.93 mm at frame 98 LeftLowerLeg (humanis-default).
- **moving_chair** — at least one bar fails on the three characters; max joint angle change 15.13 deg at frame 45 LeftFoot (Sakurada_Fumiriya), max joint position change 179.62 mm at frame 45 LeftFoot (Sakurada_Fumiriya).
- **parkour** — at least one bar fails on the three characters; max joint angle change 26.22 deg at frame 68 LeftLowerLeg (Seed-san), max joint position change 121.02 mm at frame 38 LeftFoot (Sakurada_Fumiriya).

The committed demo media, the tool default and `VisualCheckDataDemo/` are not changed: the switch is
opt-in and the recommendation is left for the owner's decision.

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

The 28 root-motion rows above are unchanged: with `InPlace` off (the default) the solve takes
the original code path.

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
- **Scope** — legs only: the two-bone chains `UpperLeg -> LowerLeg -> Foot` on each side. Arms, spine,
  head, fingers and toes keep the FK local rotations; the root is translated only vertically.

## Reproducing [NUM]

```bash
dotnet test --filter FootContact
dotnet test --filter InPlaceFootContact
VRM_WRITE_FOOT_CONTACT=<path-to-foot-contact.md> dotnet test --filter FootContact_WriteReport_WhenRequested
dotnet run --project tools/visual-clip-generator -c Release -- --author-demo-inplace tools/visual-clip-generator/source-clip-demo-inplace.json
```

