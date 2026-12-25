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
| pose_puppet | humanis-default | 99 | 1.42 | 1.05 | 18.18 | 0.00 | 20.07 | 2.910 | LeftLowerLeg->LeftFoot | 2.130 |
| pose_puppet | humanis-wick | 99 | 1.88 | 1.14 | 12.38 | 0.00 | 20.07 | 3.503 | RightLowerLeg->RightFoot | 2.920 |
| pose_puppet | VRM1_Constraint_Twist_Sample | 99 | 1.09 | 1.04 | 17.19 | 0.01 | 20.07 | 2.539 | RightLowerLeg->RightFoot | 2.254 |
| pose_puppet | Seed-san | 99 | 2.47 | 0.95 | 17.60 | 0.00 | 20.07 | 2.136 | RightLowerLeg->RightFoot | 1.526 |
| pose_puppet | Sendagaya_Shibu | 99 | 1.10 | 1.05 | 18.05 | 0.00 | 20.07 | 2.672 | LeftLowerLeg->LeftFoot | 2.109 |
| pose_puppet | Sakurada_Fumiriya | 99 | 2.56 | 1.13 | 24.07 | 0.02 | 20.07 | 3.497 | LeftLowerLeg->LeftFoot | 1.788 |
| pose_puppet | Sendagaya_Shino | 99 | 1.34 | 1.05 | 18.58 | 0.01 | 20.07 | 2.758 | LeftLowerLeg->LeftFoot | 2.088 |
| moving_chair | humanis-default | 148 | 46.63 | 4.49 | 61.10 | 0.32 | 56.26 | 6.921 | LeftUpperLeg->LeftLowerLeg | 3.962 |
| moving_chair | humanis-wick | 148 | 18.97 | 3.67 | 30.73 | 0.18 | 56.26 | 6.013 | RightLowerLeg->RightFoot | 4.001 |
| moving_chair | VRM1_Constraint_Twist_Sample | 148 | 41.54 | 4.34 | 48.39 | 0.27 | 56.26 | 5.908 | LeftUpperLeg->LeftLowerLeg | 3.898 |
| moving_chair | Seed-san | 148 | 13.63 | 3.43 | 36.63 | 0.20 | 56.26 | 5.305 | LeftLowerLeg->LeftFoot | 4.150 |
| moving_chair | Sendagaya_Shibu | 148 | 41.79 | 4.18 | 55.83 | 0.26 | 56.26 | 6.468 | LeftUpperLeg->LeftLowerLeg | 3.958 |
| moving_chair | Sakurada_Fumiriya | 148 | 20.35 | 3.46 | 66.21 | 0.18 | 56.26 | 7.100 | LeftLowerLeg->LeftFoot | 4.091 |
| moving_chair | Sendagaya_Shino | 148 | 40.54 | 3.95 | 54.22 | 0.23 | 56.26 | 6.201 | LeftUpperLeg->LeftLowerLeg | 3.956 |
| parkour | humanis-default | 144 | 52.99 | 1.70 | 26.31 | 0.14 | 47.16 | 4.052 | LeftLowerLeg->LeftFoot | 3.174 |
| parkour | humanis-wick | 144 | 11.87 | 1.91 | 27.79 | 0.03 | 47.16 | 6.149 | LeftLowerLeg->LeftFoot | 3.567 |
| parkour | VRM1_Constraint_Twist_Sample | 144 | 42.22 | 1.72 | 27.12 | 0.02 | 47.16 | 3.365 | LeftLowerLeg->LeftFoot | 2.915 |
| parkour | Seed-san | 144 | 12.13 | 2.39 | 28.19 | 0.14 | 47.16 | 3.675 | LeftLowerLeg->LeftFoot | 3.471 |
| parkour | Sendagaya_Shibu | 144 | 44.55 | 1.71 | 26.32 | 0.05 | 47.16 | 3.522 | LeftLowerLeg->LeftFoot | 2.941 |
| parkour | Sakurada_Fumiriya | 144 | 17.89 | 2.18 | 76.16 | 0.06 | 47.16 | 8.999 | LeftLowerLeg->LeftFoot | 2.271 |
| parkour | Sendagaya_Shino | 144 | 42.29 | 1.71 | 27.18 | 0.03 | 47.16 | 3.550 | LeftLowerLeg->LeftFoot | 2.764 |

| clip | fixture | planted joint-frames | intervals | max jump off (deg) | max jump on (deg) | source segment err off (deg) | source segment err on (deg) | lowest sole min off (mm) | lowest sole min on (mm) | lowest sole max off (mm) | lowest sole max on (mm) |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| soma_walk_demo | humanis-default | 56 | 8 | 8.064 | 8.064 | 4.729 | 4.729 | -5.9 | -4.3 | 15.9 | 15.9 |
| soma_walk_demo | humanis-wick | 56 | 8 | 8.064 | 8.064 | 4.722 | 7.175 | 1.2 | 1.3 | 4.1 | 7.1 |
| soma_walk_demo | VRM1_Constraint_Twist_Sample | 56 | 8 | 8.064 | 8.064 | 1.281 | 2.567 | -5.5 | -4.1 | 15.7 | 15.7 |
| soma_walk_demo | Seed-san | 56 | 8 | 8.064 | 8.064 | 2.107 | 5.816 | 0.7 | 0.7 | 13.6 | 13.6 |
| soma_walk_demo | Sendagaya_Shibu | 56 | 8 | 8.064 | 8.064 | 4.715 | 4.715 | -5.6 | -4.1 | 17.0 | 17.0 |
| soma_walk_demo | Sakurada_Fumiriya | 56 | 8 | 8.064 | 8.064 | 4.740 | 4.740 | -6.6 | -4.9 | 21.7 | 21.7 |
| soma_walk_demo | Sendagaya_Shino | 56 | 8 | 8.064 | 8.064 | 4.715 | 4.715 | -5.8 | -4.3 | 17.5 | 17.6 |
| pose_puppet | humanis-default | 20 | 4 | 9.786 | 9.786 | 4.729 | 4.729 | -248.5 | -248.5 | 60.3 | 60.3 |
| pose_puppet | humanis-wick | 20 | 4 | 9.786 | 9.786 | 4.722 | 4.839 | -108.5 | -108.5 | 102.0 | 102.0 |
| pose_puppet | VRM1_Constraint_Twist_Sample | 20 | 4 | 9.786 | 9.786 | 1.281 | 2.313 | -239.9 | -239.9 | 92.0 | 92.0 |
| pose_puppet | Seed-san | 20 | 4 | 9.786 | 9.786 | 2.107 | 2.839 | -142.4 | -142.4 | 162.8 | 162.8 |
| pose_puppet | Sendagaya_Shibu | 20 | 4 | 9.786 | 9.786 | 4.715 | 4.715 | -234.8 | -234.8 | 92.2 | 92.2 |
| pose_puppet | Sakurada_Fumiriya | 20 | 4 | 9.786 | 9.786 | 4.740 | 4.740 | -216.0 | -216.0 | 128.6 | 128.6 |
| pose_puppet | Sendagaya_Shino | 20 | 4 | 9.786 | 9.786 | 4.715 | 4.715 | -239.5 | -239.5 | 94.0 | 94.0 |
| moving_chair | humanis-default | 330 | 19 | 8.704 | 10.246 | 4.729 | 6.739 | -81.4 | -78.0 | 0.5 | 0.6 |
| moving_chair | humanis-wick | 330 | 19 | 8.704 | 8.358 | 4.722 | 9.545 | -32.5 | -39.3 | 9.3 | 9.3 |
| moving_chair | VRM1_Constraint_Twist_Sample | 330 | 19 | 8.704 | 9.742 | 1.281 | 6.040 | -60.5 | -58.4 | 0.6 | 0.6 |
| moving_chair | Seed-san | 330 | 19 | 8.704 | 9.243 | 2.107 | 5.943 | -38.3 | -43.3 | 3.6 | 3.6 |
| moving_chair | Sendagaya_Shibu | 330 | 19 | 8.704 | 10.150 | 4.715 | 6.333 | -75.3 | -72.1 | 0.5 | 0.6 |
| moving_chair | Sakurada_Fumiriya | 330 | 19 | 8.704 | 9.813 | 4.740 | 6.623 | -72.1 | -69.6 | 13.2 | 13.2 |
| moving_chair | Sendagaya_Shino | 330 | 19 | 8.704 | 10.144 | 4.715 | 6.154 | -76.0 | -72.7 | 0.5 | 0.6 |
| parkour | humanis-default | 123 | 18 | 12.906 | 12.906 | 4.729 | 4.729 | -52.9 | -52.9 | 454.6 | 454.6 |
| parkour | humanis-wick | 123 | 18 | 12.906 | 12.906 | 4.722 | 7.681 | -8.6 | -14.9 | 296.7 | 296.7 |
| parkour | VRM1_Constraint_Twist_Sample | 123 | 18 | 12.906 | 12.906 | 1.281 | 3.149 | -48.3 | -48.3 | 448.8 | 448.8 |
| parkour | Seed-san | 123 | 18 | 12.906 | 12.906 | 2.107 | 5.551 | -12.1 | -14.9 | 413.6 | 413.6 |
| parkour | Sendagaya_Shibu | 123 | 18 | 12.906 | 12.906 | 4.715 | 4.715 | -48.5 | -48.5 | 447.7 | 447.7 |
| parkour | Sakurada_Fumiriya | 123 | 18 | 12.906 | 12.906 | 4.740 | 7.996 | -16.7 | -16.2 | 614.9 | 614.9 |
| parkour | Sendagaya_Shino | 123 | 18 | 12.906 | 12.906 | 4.715 | 4.715 | -47.0 | -47.0 | 463.6 | 463.6 |

### Bars [NUM]

| bar | IK off | IK on |
| --- | --- | --- |
| planted-foot drift <= 5 mm | 0/28 rows pass (worst 76.16 mm) | 28/28 rows pass (worst 0.32 mm) |
| planted-foot height error <= 5 mm | 13/28 rows pass (worst 52.99 mm) | 28/28 rows pass (worst 4.49 mm) |
| leg segment direction change <= 10 deg | not applicable (the FK pose itself) | 28/28 rows pass (worst 8.999 deg) |
| added frame-to-frame jump <= 5 deg | not applicable (the IK-off pose itself) | 28/28 rows pass (worst 4.522 deg) |
| source-relative segment direction err <= 6 deg (section 11.7) | 28/28 rows pass (worst 4.740 deg) | 19/28 rows pass (worst 9.545 deg) |

The source-relative 6 degree bar is the IK-off bar; with the solve on the legs follow the planted
feet instead of the sliding source feet, so the source-relative leg error grows (up to
9.545 deg). It is reported before and after, not gated.

Worst rows with the solve on:

- leg segment direction change: 8.999 deg on parkour / Sakurada_Fumiriya (LeftLowerLeg->LeftFoot).
- planted-foot height error: 4.49 mm on moving_chair / humanis-default (IK off 46.63 mm).
- planted-foot drift: 0.32 mm on moving_chair / humanis-default (IK off 61.10 mm, source drift 56.26 mm).
- added frame-to-frame jump: 4.522 deg on soma_walk_demo / Sakurada_Fumiriya at frame 17 LeftLowerLeg.
- source-relative segment direction error: 9.545 deg on moving_chair / humanis-wick (IK off 4.722 deg).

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
  a toe-only plant; a half-life decay otherwise), held at the interval's nearest planted value across the
  blend frames instead of following the source foot's swing.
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
VRM_WRITE_FOOT_CONTACT=<path-to-foot-contact.md> dotnet test --filter FootContact_WriteReport_WhenRequested
```

