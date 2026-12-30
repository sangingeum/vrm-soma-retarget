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
| pose_puppet | humanis-default | 365 | 96.45 | 1.56 | 39.81 | 0.16 | 42.96 | 14.709 | RightUpperLeg->RightLowerLeg | 4.848 |
| pose_puppet | humanis-wick | 365 | 36.25 | 2.13 | 25.25 | 0.12 | 42.96 | 7.098 | LeftUpperLeg->LeftLowerLeg | 4.179 |
| pose_puppet | VRM1_Constraint_Twist_Sample | 365 | 75.56 | 1.46 | 40.99 | 0.00 | 42.96 | 12.219 | RightUpperLeg->RightLowerLeg | 3.896 |
| pose_puppet | Seed-san | 365 | 70.25 | 1.27 | 33.54 | 0.11 | 42.96 | 6.137 | LeftUpperLeg->LeftLowerLeg | 5.795 |
| pose_puppet | Sendagaya_Shibu | 365 | 69.98 | 1.52 | 40.14 | 0.14 | 42.96 | 12.774 | RightUpperLeg->RightLowerLeg | 4.169 |
| pose_puppet | Sakurada_Fumiriya | 365 | 75.27 | 1.18 | 51.09 | 0.05 | 42.96 | 7.669 | RightLowerLeg->RightFoot | 3.931 |
| pose_puppet | Sendagaya_Shino | 365 | 70.63 | 1.52 | 41.52 | 0.14 | 42.96 | 11.785 | RightUpperLeg->RightLowerLeg | 3.831 |
| moving_chair | humanis-default | 293 | 37.61 | 5.80 | 85.77 | 0.66 | 111.52 | 13.340 | RightUpperLeg->RightLowerLeg | 4.288 |
| moving_chair | humanis-wick | 293 | 13.69 | 5.76 | 90.14 | 0.07 | 111.52 | 13.448 | LeftLowerLeg->LeftFoot | 5.238 |
| moving_chair | VRM1_Constraint_Twist_Sample | 293 | 32.34 | 5.84 | 80.57 | 0.05 | 111.52 | 9.872 | RightUpperLeg->RightLowerLeg | 6.449 |
| moving_chair | Seed-san | 293 | 21.08 | 6.08 | 99.87 | 0.16 | 111.52 | 11.430 | LeftUpperLeg->LeftLowerLeg | 4.684 |
| moving_chair | Sendagaya_Shibu | 293 | 34.38 | 5.81 | 80.57 | 0.19 | 111.52 | 12.440 | RightUpperLeg->RightLowerLeg | 4.252 |
| moving_chair | Sakurada_Fumiriya | 293 | 22.37 | 5.98 | 178.66 | 0.34 | 111.52 | 13.846 | LeftLowerLeg->LeftFoot | 6.226 |
| moving_chair | Sendagaya_Shino | 293 | 33.23 | 5.81 | 85.59 | 0.20 | 111.52 | 11.730 | RightUpperLeg->RightLowerLeg | 4.253 |
| parkour | humanis-default | 394 | 38.94 | 26.60 | 80.59 | 11.23 | 85.26 | 14.677 | LeftUpperLeg->LeftLowerLeg | 10.833 |
| parkour | humanis-wick | 394 | 38.08 | 16.64 | 45.71 | 5.47 | 85.26 | 16.160 | LeftLowerLeg->LeftFoot | 7.975 |
| parkour | VRM1_Constraint_Twist_Sample | 394 | 35.88 | 28.65 | 88.51 | 11.86 | 85.26 | 15.411 | LeftLowerLeg->LeftFoot | 10.888 |
| parkour | Seed-san | 394 | 20.72 | 20.54 | 78.52 | 7.29 | 85.26 | 16.179 | LeftLowerLeg->LeftFoot | 8.663 |
| parkour | Sendagaya_Shibu | 394 | 35.79 | 23.69 | 84.69 | 9.67 | 85.26 | 14.939 | LeftLowerLeg->LeftFoot | 10.796 |
| parkour | Sakurada_Fumiriya | 394 | 21.80 | 33.42 | 99.44 | 13.74 | 85.26 | 16.643 | LeftLowerLeg->LeftFoot | 9.552 |
| parkour | Sendagaya_Shino | 394 | 34.51 | 24.83 | 87.66 | 10.13 | 85.26 | 15.058 | LeftLowerLeg->LeftFoot | 10.796 |

| clip | fixture | planted joint-frames | intervals | max jump off (deg) | max jump on (deg) | source segment err off (deg) | source segment err on (deg) | lowest sole min off (mm) | lowest sole min on (mm) | lowest sole max off (mm) | lowest sole max on (mm) |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| soma_walk_demo | humanis-default | 56 | 8 | 8.064 | 8.064 | 4.729 | 4.729 | -5.9 | -4.3 | 15.9 | 15.9 |
| soma_walk_demo | humanis-wick | 56 | 8 | 8.064 | 8.064 | 4.722 | 7.175 | 1.2 | 1.3 | 4.1 | 7.1 |
| soma_walk_demo | VRM1_Constraint_Twist_Sample | 56 | 8 | 8.064 | 8.064 | 1.281 | 2.567 | -5.5 | -4.1 | 15.7 | 15.7 |
| soma_walk_demo | Seed-san | 56 | 8 | 8.064 | 8.064 | 2.107 | 5.816 | 0.7 | 0.7 | 13.6 | 13.6 |
| soma_walk_demo | Sendagaya_Shibu | 56 | 8 | 8.064 | 8.064 | 4.715 | 4.715 | -5.6 | -4.1 | 17.0 | 17.0 |
| soma_walk_demo | Sakurada_Fumiriya | 56 | 8 | 8.064 | 8.064 | 4.740 | 4.740 | -6.6 | -4.9 | 21.7 | 21.7 |
| soma_walk_demo | Sendagaya_Shino | 56 | 8 | 8.064 | 8.064 | 4.715 | 4.715 | -5.8 | -4.3 | 17.5 | 17.6 |
| pose_puppet | humanis-default | 143 | 31 | 8.638 | 9.980 | 4.729 | 14.785 | -188.6 | -188.6 | 2.7 | 2.7 |
| pose_puppet | humanis-wick | 143 | 31 | 8.638 | 10.367 | 4.722 | 10.609 | -63.4 | -63.4 | 27.4 | 26.8 |
| pose_puppet | VRM1_Constraint_Twist_Sample | 143 | 31 | 8.638 | 9.948 | 1.281 | 12.085 | -175.3 | -175.3 | 1.3 | 1.3 |
| pose_puppet | Seed-san | 143 | 31 | 8.638 | 11.983 | 2.107 | 6.092 | -80.4 | -80.4 | 61.4 | 60.0 |
| pose_puppet | Sendagaya_Shibu | 143 | 31 | 8.638 | 9.902 | 4.715 | 12.911 | -176.9 | -176.9 | 2.8 | 2.8 |
| pose_puppet | Sakurada_Fumiriya | 143 | 31 | 8.638 | 10.028 | 4.740 | 9.011 | -109.5 | -108.9 | 13.8 | 13.8 |
| pose_puppet | Sendagaya_Shino | 143 | 31 | 8.638 | 9.916 | 4.715 | 11.882 | -177.5 | -177.5 | 3.0 | 3.0 |
| moving_chair | humanis-default | 561 | 35 | 6.478 | 8.157 | 4.729 | 14.407 | -41.5 | -27.3 | 24.2 | 21.9 |
| moving_chair | humanis-wick | 561 | 35 | 6.478 | 8.792 | 4.722 | 11.804 | -13.3 | -12.9 | 24.4 | 23.4 |
| moving_chair | VRM1_Constraint_Twist_Sample | 561 | 35 | 6.478 | 10.496 | 1.281 | 10.003 | -35.0 | -23.2 | 18.8 | 19.5 |
| moving_chair | Seed-san | 561 | 35 | 6.478 | 8.732 | 2.107 | 9.508 | -17.3 | -12.9 | 27.7 | 26.1 |
| moving_chair | Sendagaya_Shibu | 561 | 35 | 6.478 | 8.056 | 4.715 | 13.431 | -37.2 | -23.7 | 26.1 | 22.3 |
| moving_chair | Sakurada_Fumiriya | 561 | 35 | 6.478 | 8.095 | 4.740 | 14.969 | -18.8 | -31.7 | 41.4 | 35.9 |
| moving_chair | Sendagaya_Shino | 561 | 35 | 6.478 | 8.057 | 4.715 | 12.769 | -36.8 | -23.0 | 27.5 | 22.5 |
| parkour | humanis-default | 231 | 30 | 58.963 | 58.963 | 4.730 | 14.858 | -34.1 | -29.4 | 1041.1 | 1041.1 |
| parkour | humanis-wick | 231 | 30 | 58.963 | 58.963 | 4.722 | 19.010 | -40.3 | -41.5 | 644.7 | 644.7 |
| parkour | VRM1_Constraint_Twist_Sample | 231 | 30 | 58.963 | 58.963 | 1.281 | 16.336 | -31.2 | -24.9 | 1062.1 | 1062.1 |
| parkour | Seed-san | 231 | 30 | 58.963 | 58.963 | 2.107 | 18.126 | -7.6 | -4.8 | 949.6 | 949.6 |
| parkour | Sendagaya_Shibu | 231 | 30 | 58.963 | 58.963 | 4.715 | 15.141 | -30.7 | -24.3 | 1059.5 | 1059.5 |
| parkour | Sakurada_Fumiriya | 231 | 30 | 58.963 | 58.963 | 4.740 | 15.392 | -21.7 | -25.5 | 1345.1 | 1345.1 |
| parkour | Sendagaya_Shino | 231 | 30 | 58.963 | 58.963 | 4.715 | 15.130 | -29.5 | -22.8 | 1088.8 | 1088.8 |

### Bars [NUM]

| bar | IK off | IK on |
| --- | --- | --- |
| planted-foot drift <= 5 mm | 0/28 rows pass (worst 178.66 mm) | 21/28 rows pass (worst 13.74 mm) |
| planted-foot height error <= 5 mm | 6/28 rows pass (worst 96.45 mm) | 14/28 rows pass (worst 33.42 mm) |
| leg segment direction change <= 10 deg | not applicable (the FK pose itself) | 11/28 rows pass (worst 16.643 deg) |
| added frame-to-frame jump <= 5 deg | not applicable (the IK-off pose itself) | 17/28 rows pass (worst 10.888 deg) |
| source-relative segment direction err <= 6 deg (section 11.7) | 28/28 rows pass (worst 4.740 deg) | 6/28 rows pass (worst 19.010 deg) |

The source-relative 6 degree bar is the IK-off bar; with the solve on the legs follow the planted
feet instead of the sliding source feet, so the source-relative leg error grows (up to
19.010 deg). It is reported before and after, not gated.

Worst rows with the solve on:

- leg segment direction change: 16.643 deg on parkour / Sakurada_Fumiriya (LeftLowerLeg->LeftFoot).
- planted-foot height error: 33.42 mm on parkour / Sakurada_Fumiriya (IK off 21.80 mm).
- planted-foot drift: 13.74 mm on parkour / Sakurada_Fumiriya (IK off 99.44 mm, source drift 85.26 mm).
- added frame-to-frame jump: 10.888 deg on parkour / VRM1_Constraint_Twist_Sample at frame 206 LeftLowerLeg.
- source-relative segment direction error: 19.010 deg on parkour / humanis-wick (IK off 4.722 deg).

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
| pose_puppet | humanis-default | 365 | 96.45 | 1.56 | 39.81 | 0.16 | 42.96 | 14.709 | RightUpperLeg->RightLowerLeg | 4.848 |
| pose_puppet | Seed-san | 365 | 70.25 | 1.27 | 33.54 | 0.11 | 42.96 | 6.137 | LeftUpperLeg->LeftLowerLeg | 5.795 |
| pose_puppet | Sakurada_Fumiriya | 365 | 75.27 | 1.18 | 51.09 | 0.05 | 42.96 | 7.669 | RightLowerLeg->RightFoot | 3.931 |
| moving_chair | humanis-default | 293 | 37.61 | 5.80 | 85.77 | 0.66 | 111.52 | 13.340 | RightUpperLeg->RightLowerLeg | 4.288 |
| moving_chair | Seed-san | 293 | 21.08 | 6.08 | 99.87 | 0.16 | 111.52 | 11.430 | LeftUpperLeg->LeftLowerLeg | 4.684 |
| moving_chair | Sakurada_Fumiriya | 293 | 22.37 | 5.98 | 178.66 | 0.34 | 111.52 | 13.846 | LeftLowerLeg->LeftFoot | 6.226 |
| parkour | humanis-default | 394 | 38.94 | 26.60 | 80.59 | 11.23 | 85.26 | 14.677 | LeftUpperLeg->LeftLowerLeg | 10.833 |
| parkour | Seed-san | 394 | 20.72 | 20.54 | 78.52 | 7.29 | 85.26 | 16.179 | LeftLowerLeg->LeftFoot | 8.663 |
| parkour | Sakurada_Fumiriya | 394 | 21.80 | 33.42 | 99.44 | 13.74 | 85.26 | 16.643 | LeftLowerLeg->LeftFoot | 9.552 |

| clip | character | planted joint-frames | intervals | max jump off (deg) | max jump on (deg) | source segment err off (deg) | source segment err on (deg) | lowest sole min off (mm) | lowest sole min on (mm) | lowest sole max off (mm) | lowest sole max on (mm) |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| soma_walk_demo | humanis-default | 56 | 8 | 8.064 | 8.064 | 4.729 | 4.729 | -5.9 | -4.3 | 15.9 | 15.9 |
| soma_walk_demo | Seed-san | 56 | 8 | 8.064 | 8.064 | 2.107 | 5.816 | 0.7 | 0.7 | 13.6 | 13.6 |
| soma_walk_demo | Sakurada_Fumiriya | 56 | 8 | 8.064 | 8.064 | 4.740 | 4.740 | -6.6 | -4.9 | 21.7 | 21.7 |
| pose_puppet | humanis-default | 143 | 31 | 8.638 | 9.980 | 4.729 | 14.785 | -188.6 | -188.6 | 2.7 | 2.7 |
| pose_puppet | Seed-san | 143 | 31 | 8.638 | 11.983 | 2.107 | 6.092 | -80.4 | -80.4 | 61.4 | 60.0 |
| pose_puppet | Sakurada_Fumiriya | 143 | 31 | 8.638 | 10.028 | 4.740 | 9.011 | -109.5 | -108.9 | 13.8 | 13.8 |
| moving_chair | humanis-default | 561 | 35 | 6.478 | 8.157 | 4.729 | 14.407 | -41.5 | -27.3 | 24.2 | 21.9 |
| moving_chair | Seed-san | 561 | 35 | 6.478 | 8.732 | 2.107 | 9.508 | -17.3 | -12.9 | 27.7 | 26.1 |
| moving_chair | Sakurada_Fumiriya | 561 | 35 | 6.478 | 8.095 | 4.740 | 14.969 | -18.8 | -31.7 | 41.4 | 35.9 |
| parkour | humanis-default | 231 | 30 | 58.963 | 58.963 | 4.730 | 14.858 | -34.1 | -29.4 | 1041.1 | 1041.1 |
| parkour | Seed-san | 231 | 30 | 58.963 | 58.963 | 2.107 | 18.126 | -7.6 | -4.8 | 949.6 | 949.6 |
| parkour | Sakurada_Fumiriya | 231 | 30 | 58.963 | 58.963 | 4.740 | 15.392 | -21.7 | -25.5 | 1345.1 | 1345.1 |

| clip | character | max joint angle change (deg) | worst joint angle | max joint position change (mm) | worst joint position |
| --- | --- | ---: | --- | ---: | --- |
| soma_walk_demo | humanis-default | 2.77 | frame 62 LeftLowerLeg | 13.76 | frame 17 LeftLowerLeg |
| soma_walk_demo | Seed-san | 5.52 | frame 61 LeftLowerLeg | 23.25 | frame 16 LeftLowerLeg |
| soma_walk_demo | Sakurada_Fumiriya | 3.44 | frame 83 RightLowerLeg | 15.66 | frame 85 RightFoot |
| pose_puppet | humanis-default | 15.17 | frame 249 RightLowerLeg | 105.11 | frame 47 RightLowerLeg |
| pose_puppet | Seed-san | 10.98 | frame 261 LeftFoot | 75.24 | frame 306 LeftToes |
| pose_puppet | Sakurada_Fumiriya | 12.95 | frame 249 RightLowerLeg | 81.26 | frame 233 RightToes |
| moving_chair | humanis-default | 19.43 | frame 160 RightLowerLeg | 90.93 | frame 60 LeftFoot |
| moving_chair | Seed-san | 14.44 | frame 62 LeftFoot | 103.78 | frame 60 LeftFoot |
| moving_chair | Sakurada_Fumiriya | 18.98 | frame 62 LeftFoot | 187.13 | frame 62 LeftFoot |
| parkour | humanis-default | 25.25 | frame 75 LeftLowerLeg | 107.08 | frame 39 LeftToes |
| parkour | Seed-san | 26.11 | frame 40 LeftLowerLeg | 111.69 | frame 39 LeftToes |
| parkour | Sakurada_Fumiriya | 25.25 | frame 75 LeftLowerLeg | 133.58 | frame 37 LeftFoot |

**Pose difference** — the largest local-rotation angle change between the IK-off and IK-on poses
(over every joint and frame) and the largest world joint-position change (after the root-height
correction and the leg IK). The solve changes only the two leg chains and the root height: every
other joint keeps its IK-off local rotation, so its position moves only with the root and the leg.

| clip | drift <= 5 mm | height <= 5 mm | leg change <= 10 deg | added jump <= 5 deg | all four bars | per-clip default |
| --- | ---: | ---: | ---: | ---: | --- | --- |
| soma_walk_demo | 3/3 | 3/3 | 3/3 | 3/3 | yes | `--contact-ik` |
| pose_puppet | 3/3 | 3/3 | 2/3 | 2/3 | no | IK off |
| moving_chair | 3/3 | 0/3 | 0/3 | 2/3 | no | IK off |
| parkour | 0/3 | 0/3 | 0/3 | 0/3 | no | IK off |

The four bars are the gated bars of `FootContactTests`; the source-relative segment error and the
lowest sole gap are reported above, not gated. The rule is `--contact-ik` only when all four bars
pass on all three demo characters. The visible change is the leg and foot being held at the
planted anchor plus the vertical root correction:

- **soma_walk_demo** — all four bars pass on all three characters; max joint angle change 5.52 deg at frame 61 LeftLowerLeg (Seed-san), max joint position change 23.25 mm at frame 16 LeftLowerLeg (Seed-san).
- **pose_puppet** — at least one bar fails on the three characters; max joint angle change 15.17 deg at frame 249 RightLowerLeg (humanis-default), max joint position change 105.11 mm at frame 47 RightLowerLeg (humanis-default).
- **moving_chair** — at least one bar fails on the three characters; max joint angle change 19.43 deg at frame 160 RightLowerLeg (humanis-default), max joint position change 187.13 mm at frame 62 LeftFoot (Sakurada_Fumiriya).
- **parkour** — at least one bar fails on the three characters; max joint angle change 26.11 deg at frame 40 LeftLowerLeg (Seed-san), max joint position change 133.58 mm at frame 37 LeftFoot (Sakurada_Fumiriya).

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

- humanis-default: 442 planted joint-frames in 42 intervals against 231 in 30 for `parkour.json`.
- Seed-san: 442 planted joint-frames in 42 intervals against 231 in 30 for `parkour.json`.
- Sakurada_Fumiriya: 442 planted joint-frames in 42 intervals against 231 in 30 for `parkour.json`.

The four gated bar values differ from the `parkour.json` rows on at least one character (see the
per-row lines above).
The clip's own max frame-to-frame jump is 26.182 deg against 58.963 deg on `parkour.json`, and the lowest sole max is
787.3, 756.7, 1025.3 mm against 1041.1, 949.6, 1345.1 mm (humanis-default, Seed-san, Sakurada_Fumiriya).

Per row, repaired against `parkour.json` (same four bars):

- **humanis-default** — repaired: drift 8.36 mm FAIL, height 21.75 mm FAIL, leg segment change 14.787 deg FAIL (RightUpperLeg->RightLowerLeg), added jump 18.146 deg FAIL; parkour: drift 11.23 mm FAIL, height 26.60 mm FAIL, leg segment change 14.677 deg FAIL (LeftUpperLeg->LeftLowerLeg), added jump 10.833 deg FAIL.
- **Seed-san** — repaired: drift 4.82 mm pass, height 15.09 mm FAIL, leg segment change 14.198 deg FAIL (LeftLowerLeg->LeftFoot), added jump 21.311 deg FAIL; parkour: drift 7.29 mm FAIL, height 20.54 mm FAIL, leg segment change 16.179 deg FAIL (LeftLowerLeg->LeftFoot), added jump 8.663 deg FAIL.
- **Sakurada_Fumiriya** — repaired: drift 10.15 mm FAIL, height 27.12 mm FAIL, leg segment change 15.195 deg FAIL (LeftLowerLeg->LeftFoot), added jump 18.597 deg FAIL; parkour: drift 13.74 mm FAIL, height 33.42 mm FAIL, leg segment change 16.643 deg FAIL (LeftLowerLeg->LeftFoot), added jump 9.552 deg FAIL.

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
the `on + clamp` column). Regions: stand-up = frames 306–364 (the last generation, sit floor to
one-leg stand); sit-floor = frames 0–98 (the first generation, stand to sit on the floor); lying =
frames 190–215 (the lying window around capture 202).

**Rest-height contact-joint depth** (`rest_y - y` over the four contact joints, positive = below
the standing rest-height plane — the initial floor-clamp metric). With the sole-plane target a tilted foot
sits below its standing ankle height by design: the stand-up and sit-floor joints leave the rest
height where the foot is tilted, and the lying frames are not lifted at all.

| character | stand-up depth on (cm) | stand-up depth on + clamp (cm) | sit-floor depth on (cm) | sit-floor depth on + clamp (cm) | lying depth on (cm) | lying depth on + clamp (cm) | worst stand-up joint @ frame |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | --- |
| humanis-default | 17.76 | 8.9636 | 18.86 | 7.5515 | 9.74 | 9.2545 | LeftFoot @ frame 334 |
| Seed-san | 8.04 | 2.2113 | 8.03 | 1.4896 | 2.98 | 2.9757 | LeftFoot @ frame 334 |
| Sakurada_Fumiriya | 10.69 | 4.2374 | 10.89 | 3.8351 | 6.28 | 6.2805 | LeftFoot @ frame 335 |

**Sole floor-contact depth** (the lowest sole point below `y = 0`; 0 = the sole is on or above the
floor). All four regions are 0 after the clamp:

| character | stand-up sole on + clamp (mm) | sit-floor sole on + clamp (mm) | lying sole on + clamp (mm) | all-frame sole on + clamp (mm) |
| --- | ---: | ---: | ---: | ---: |
| humanis-default | 0.00 | 0.01 | 0.00 | 0.28 |
| Seed-san | 0.11 | 0.09 | 0.00 | 0.11 |
| Sakurada_Fumiriya | 0.00 | 0.00 | 0.00 | 0.39 |

**Anatomy metrics.** Lying ankle height over frames 190–215 next to the standing ankle rest height
(the lying frames are not lifted, so the ankle stays at the clip's own height); the largest local
leg-joint rotation of the clamped pose against the unclamped pose at the same frame (the floor-clamp re-render
culprit was 153.4° at frame 51 `rightLowerLeg`); and the knee flexion side — frames whose solved
knee lies on the hyperextension side of the thigh's hinge axis (hip-knee-ankle sign, negative =
hyperextended), in the stand-up and sit-floor regions:

| character | lying ankle height min–max (m) | standing ankle rest (m) | lying joint change (deg) | max joint rotation vs on (deg) | knee flexion negative frames stand-up / sit-floor | sit-floor flexion min |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| humanis-default | 0.0427–0.1346 | 0.1352 | 1.8351 | 11.4 (LeftLowerLeg @ frame 359) | 0 / 0 | 0.090 |
| Seed-san | 0.0461–0.1261 | 0.0758 | 0.0000 | 8.8 (LeftLowerLeg @ frame 360) | 0 / 0 | 0.100 |
| Sakurada_Fumiriya | 0.0585–0.1264 | 0.1213 | 0.0000 | 10.6 (LeftLowerLeg @ frame 360) | 0 / 0 | 0.080 |

| character | stand-up leg segment jump on (deg) | stand-up leg segment jump on + clamp (deg) | stand-up leg local jump on (deg) | stand-up leg local jump on + clamp (deg) |
| --- | ---: | ---: | ---: | ---: |
| humanis-default | 6.600 | 6.756 | 9.980 | 10.306 |
| Seed-san | 6.085 | 6.085 | 11.983 | 11.983 |
| Sakurada_Fumiriya | 5.982 | 5.982 | 10.028 | 10.028 |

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
stand-up and sit-floor frame (counts above) and the old floor-clamp re-render negative sign and knee dip are
gone, so the thigh-roll alignment measured in sole-plane floor-clamp (24.5° frame-to-frame jump on the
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

## Reproducing [NUM]

```bash
dotnet test --filter FootContact
dotnet test --filter FloorClamp
dotnet test --filter InPlaceFootContact
VRM_WRITE_FOOT_CONTACT=<path-to-foot-contact.md> dotnet test --filter FootContact_WriteReport_WhenRequested
dotnet run --project tools/visual-clip-generator -c Release -- --author-demo-inplace tools/visual-clip-generator/source-clip-demo-inplace.json
```

