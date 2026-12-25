# Cross-rig validation matrix

Measured by `tests/VrmSomaRetarget.Tests/CrossRigTests.cs` from the committed fixtures. Every
ordered pair of the seven fixtures (42 distinct source → target pairs, plus the seven
self-pairs) runs a fixed deterministic pose set through the public path: source VRM
skeleton → canonical pose → `RetargetCore.Transfer` to SOMA → `SomaAdapter.Encode` (30
positions and 30 global rotations) → `SomaAdapter.ToRotation6D` / `FromRotation6D` (the
180-value SOMA tensor) → `SomaAdapter.Decode` → `RetargetCore.Transfer` to the target
VRM skeleton.

The pose set of every source is three rest-normalized poses authored in VRM semantics:
the worked arm pose (`TestPoses.WorkedVrmPose`, MATH-EVIDENCE Appendix C), the moderate full-body
pose (`TestPoses.ModerateVrmPose`, root displacement (0.06, −0.03, 0.10) m) and a
seeded random pose applied to every mapped joint the source has (`RandomRotations`, seed
20261225, root displacement (0.12, −0.02, 0.08) m); joints a sparse fixture lacks stay at
rest. The bars asserted on every pair are: world-delta rotation ≤ 1e-3° on every shared
mapped joint; target FK consistency ≤ 1e-6 m; bone-length deviation ≤ 1e-5 (the float
floor); root translation scaled by the hip-height ratio (E19) with the displacement error
≤ 1e-6 m and each transfer leg's `RootScale` equal to its own hip-height ratio. Structural
numbers are recorded, not asserted.

A target with no `upperChest` carries the SOMA `Chest` delta on its `chest` bone and folds
SOMA `Spine2` into that bone's local rotation (MATH section 6.3 step 3): `Spine2` is the
approximated joint, and a pair whose source has `upperChest` compares the target `chest`
against the source `upperChest`.

These bars are regression tests for invertibility and consistency, not retarget accuracy:
a rig whose rest arms hang 45° down passes them with an exact round trip. The source-relative
metrics (segment direction error with a 6° bar, planted foot, sole, hand position) are in
[source-metrics.md](source-metrics.md) (MATH section 11.7).

## Pair matrix [NUM]

| source | target | max rot err (°) | worst joint | max FK pos err (m) | max bone-length dev | scale | max root err (m) | mapped | diagnostics |
| --- | --- | ---: | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| humanis-default | humanis-wick | 3.64e-5 | rightHand | 0.00e+0 | 6.56e-7 | 0.62055 | 1.96e-8 | 21 | 12 |
| humanis-default | VRM1_Constraint_Twist_Sample | 3.48e-5 | rightHand | 0.00e+0 | 2.74e-6 | 0.97156 | 2.79e-8 | 28 | 6 |
| humanis-default | Seed-san | 3.43e-5 | rightHand | 0.00e+0 | 1.43e-6 | 0.85120 | 3.25e-8 | 25 | 9 |
| humanis-default | Sendagaya_Shibu | 3.59e-5 | rightHand | 0.00e+0 | 1.19e-6 | 0.97333 | 4.11e-8 | 28 | 6 |
| humanis-default | Sakurada_Fumiriya | 3.59e-5 | rightHand | 0.00e+0 | 2.03e-6 | 1.22724 | 3.73e-8 | 28 | 6 |
| humanis-default | Sendagaya_Shino | 3.59e-5 | rightHand | 0.00e+0 | 1.43e-6 | 1.00040 | 5.45e-8 | 28 | 6 |
| humanis-wick | humanis-default | 2.58e-5 | leftHand | 0.00e+0 | 1.55e-6 | 1.61148 | 3.00e-8 | 21 | 12 |
| humanis-wick | VRM1_Constraint_Twist_Sample | 2.61e-5 | head | 0.00e+0 | 1.07e-6 | 1.56565 | 1.71e-8 | 21 | 12 |
| humanis-wick | Seed-san | 2.94e-5 | rightUpperArm | 0.00e+0 | 1.31e-6 | 1.37169 | 2.24e-8 | 21 | 15 |
| humanis-wick | Sendagaya_Shibu | 2.58e-5 | leftHand | 0.00e+0 | 1.31e-6 | 1.56850 | 2.11e-8 | 21 | 12 |
| humanis-wick | Sakurada_Fumiriya | 2.58e-5 | leftHand | 0.00e+0 | 2.38e-6 | 1.97767 | 2.39e-8 | 21 | 12 |
| humanis-wick | Sendagaya_Shino | 2.58e-5 | leftHand | 0.00e+0 | 1.19e-6 | 1.61212 | 3.35e-8 | 21 | 12 |
| VRM1_Constraint_Twist_Sample | humanis-default | 2.85e-5 | leftMiddleDistal | 0.00e+0 | 2.15e-6 | 1.02927 | 1.12e-8 | 28 | 6 |
| VRM1_Constraint_Twist_Sample | humanis-wick | 2.82e-5 | leftLowerArm | 0.00e+0 | 5.36e-7 | 0.63871 | 2.27e-8 | 21 | 12 |
| VRM1_Constraint_Twist_Sample | Seed-san | 2.18e-5 | rightMiddleDistal | 0.00e+0 | 1.31e-6 | 0.87612 | 3.62e-8 | 25 | 9 |
| VRM1_Constraint_Twist_Sample | Sendagaya_Shibu | 2.60e-5 | leftThumbDistal | 0.00e+0 | 1.19e-6 | 1.00182 | 3.35e-8 | 28 | 6 |
| VRM1_Constraint_Twist_Sample | Sakurada_Fumiriya | 2.60e-5 | leftThumbDistal | 0.00e+0 | 1.79e-6 | 1.26316 | 5.25e-8 | 28 | 6 |
| VRM1_Constraint_Twist_Sample | Sendagaya_Shino | 2.60e-5 | leftThumbDistal | 0.00e+0 | 1.37e-6 | 1.02968 | 4.08e-8 | 28 | 6 |
| Seed-san | humanis-default | 2.75e-5 | leftHand | 0.00e+0 | 1.55e-6 | 1.17481 | 4.10e-8 | 25 | 9 |
| Seed-san | humanis-wick | 2.25e-5 | leftHand | 0.00e+0 | 3.58e-7 | 0.72903 | 2.36e-8 | 21 | 15 |
| Seed-san | VRM1_Constraint_Twist_Sample | 1.83e-5 | leftShoulder | 0.00e+0 | 1.67e-6 | 1.14140 | 4.17e-8 | 25 | 9 |
| Seed-san | Sendagaya_Shibu | 2.04e-5 | rightMiddleDistal | 0.00e+0 | 1.07e-6 | 1.14348 | 5.27e-8 | 25 | 9 |
| Seed-san | Sakurada_Fumiriya | 2.04e-5 | rightMiddleDistal | 0.00e+0 | 2.15e-6 | 1.44178 | 1.12e-8 | 25 | 9 |
| Seed-san | Sendagaya_Shino | 2.04e-5 | rightMiddleDistal | 0.00e+0 | 1.25e-6 | 1.17528 | 1.86e-8 | 25 | 9 |
| Sendagaya_Shibu | humanis-default | 2.92e-5 | leftThumbDistal | 0.00e+0 | 2.15e-6 | 1.02740 | 1.12e-8 | 28 | 6 |
| Sendagaya_Shibu | humanis-wick | 2.63e-5 | leftLowerArm | 0.00e+0 | 5.36e-7 | 0.63755 | 1.92e-8 | 21 | 12 |
| Sendagaya_Shibu | VRM1_Constraint_Twist_Sample | 2.85e-5 | leftMiddleDistal | 0.00e+0 | 2.74e-6 | 0.99818 | 1.19e-8 | 28 | 6 |
| Sendagaya_Shibu | Seed-san | 2.93e-5 | leftMiddleDistal | 0.00e+0 | 1.25e-6 | 0.87452 | 2.74e-8 | 25 | 9 |
| Sendagaya_Shibu | Sakurada_Fumiriya | 2.59e-5 | leftHand | 0.00e+0 | 1.49e-6 | 1.26087 | 5.83e-8 | 28 | 6 |
| Sendagaya_Shibu | Sendagaya_Shino | 2.59e-5 | leftHand | 0.00e+0 | 1.55e-6 | 1.02781 | 2.64e-8 | 28 | 6 |
| Sakurada_Fumiriya | humanis-default | 2.92e-5 | leftThumbDistal | 0.00e+0 | 2.15e-6 | 0.81484 | 1.98e-8 | 28 | 6 |
| Sakurada_Fumiriya | humanis-wick | 2.63e-5 | leftLowerArm | 0.00e+0 | 5.36e-7 | 0.50565 | 1.77e-8 | 21 | 12 |
| Sakurada_Fumiriya | VRM1_Constraint_Twist_Sample | 2.85e-5 | leftMiddleDistal | 0.00e+0 | 2.74e-6 | 0.79166 | 2.79e-8 | 28 | 6 |
| Sakurada_Fumiriya | Seed-san | 2.93e-5 | leftMiddleDistal | 0.00e+0 | 1.25e-6 | 0.69359 | 2.17e-8 | 25 | 9 |
| Sakurada_Fumiriya | Sendagaya_Shibu | 2.59e-5 | leftHand | 0.00e+0 | 8.34e-7 | 0.79310 | 2.53e-8 | 28 | 6 |
| Sakurada_Fumiriya | Sendagaya_Shino | 2.59e-5 | leftHand | 0.00e+0 | 1.55e-6 | 0.81516 | 3.37e-8 | 28 | 6 |
| Sendagaya_Shino | humanis-default | 2.92e-5 | leftThumbDistal | 0.00e+0 | 2.15e-6 | 0.99960 | 5.08e-8 | 28 | 6 |
| Sendagaya_Shino | humanis-wick | 2.63e-5 | leftLowerArm | 0.00e+0 | 5.36e-7 | 0.62030 | 1.68e-8 | 21 | 12 |
| Sendagaya_Shino | VRM1_Constraint_Twist_Sample | 2.85e-5 | leftMiddleDistal | 0.00e+0 | 2.74e-6 | 0.97117 | 5.40e-8 | 28 | 6 |
| Sendagaya_Shino | Seed-san | 2.93e-5 | leftMiddleDistal | 0.00e+0 | 1.25e-6 | 0.85086 | 3.16e-8 | 25 | 9 |
| Sendagaya_Shino | Sendagaya_Shibu | 2.59e-5 | leftHand | 0.00e+0 | 8.34e-7 | 0.97294 | 4.66e-8 | 28 | 6 |
| Sendagaya_Shino | Sakurada_Fumiriya | 2.59e-5 | leftHand | 0.00e+0 | 1.49e-6 | 1.22675 | 2.24e-8 | 28 | 6 |

All 42 distinct pairs and all 7 self-pairs meet every bar; each row is the maximum over the
three poses.

Worst rows:

- Rotation: 3.64e-5° on humanis-default → humanis-wick (rightHand).
- FK position consistency: 0.00e+0 m on humanis-default → humanis-wick.
- Bone-length deviation: 2.74e-6 on humanis-default → VRM1_Constraint_Twist_Sample.
- Root scaling: 5.83e-8 m on Sendagaya_Shibu → Sakurada_Fumiriya.
- Root scale range: 0.50565 (Sakurada_Fumiriya → humanis-wick) to 1.97767 (humanis-wick → Sakurada_Fumiriya).

### Self-pairs [NUM]

| fixture | max rot err (°) | max FK pos err (m) | max bone-length dev | scale | max root err (m) | mapped | diagnostics |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| humanis-default | 3.92e-5 | 0.00e+0 | 2.15e-6 | 1.00000 | 0.00e+0 | 28 | 6 |
| humanis-wick | 3.24e-5 | 0.00e+0 | 3.58e-7 | 1.00000 | 7.45e-9 | 21 | 18 |
| VRM1_Constraint_Twist_Sample | 3.08e-5 | 0.00e+0 | 2.74e-6 | 1.00000 | 7.45e-9 | 28 | 6 |
| Seed-san | 2.16e-5 | 0.00e+0 | 1.31e-6 | 1.00000 | 1.49e-8 | 25 | 12 |
| Sendagaya_Shibu | 2.59e-5 | 0.00e+0 | 8.34e-7 | 1.00000 | 1.05e-8 | 28 | 6 |
| Sakurada_Fumiriya | 2.59e-5 | 0.00e+0 | 1.49e-6 | 1.00000 | 0.00e+0 | 28 | 6 |
| Sendagaya_Shino | 2.59e-5 | 0.00e+0 | 1.55e-6 | 1.00000 | 7.45e-9 | 28 | 6 |

## Structural differences [NUM]

Dropped joints are source joints with no target counterpart (non-chain bones such as the
jaw and eyes); folded joints are torso/neck chain joints absorbed by the next mapped
descendant (SOMA `Spine2` when the target has no `upperChest`); `Neck2` is interpolated in
both legs. The Neck2 split angle α is the angle of the SOMA `Neck2` rest-normalized
rotation (half of the head's rest-normalized rotation) at its largest over the pose set;
on a VRM → SOMA → VRM path the split is recombined exactly, and `2 L sin(α/2)` with
`L = 0.06433 m` (Neck2 → Head rest offset) is the bound on the equivalent SOMA → VRM →
SOMA Head position loss (MATH section 10.1).

| source | target | dropped | folded | target-only at rest | Neck2 α (°) | 2L sin(α/2) (m) |
| --- | --- | --- | --- | --- | ---: | ---: |
| humanis-default | humanis-wick | LeftHandMiddleEnd, LeftHandThumbEnd, RightHandMiddleEnd, RightHandThumbEnd, jaw, leftEye, rightEye | Spine2 | jaw | 65.25 | 0.0694 |
| humanis-default | VRM1_Constraint_Twist_Sample | jaw | — | jaw | 65.25 | 0.0694 |
| humanis-default | Seed-san | jaw, leftEye, rightEye | Spine2 | jaw | 65.25 | 0.0694 |
| humanis-default | Sendagaya_Shibu | jaw | — | jaw | 65.25 | 0.0694 |
| humanis-default | Sakurada_Fumiriya | jaw | — | jaw | 65.25 | 0.0694 |
| humanis-default | Sendagaya_Shino | jaw | — | jaw | 65.25 | 0.0694 |
| humanis-wick | humanis-default | jaw | — | LeftHandMiddleEnd, LeftHandThumbEnd, RightHandMiddleEnd, RightHandThumbEnd, jaw, leftEye, rightEye, upperChest | 64.15 | 0.0683 |
| humanis-wick | VRM1_Constraint_Twist_Sample | jaw | — | LeftHandMiddleEnd, LeftHandThumbEnd, RightHandMiddleEnd, RightHandThumbEnd, jaw, leftEye, rightEye, upperChest | 64.15 | 0.0683 |
| humanis-wick | Seed-san | jaw, leftEye, rightEye | Spine2 | LeftHandMiddleEnd, LeftHandThumbEnd, RightHandMiddleEnd, RightHandThumbEnd, jaw, leftEye, rightEye, upperChest | 64.15 | 0.0683 |
| humanis-wick | Sendagaya_Shibu | jaw | — | LeftHandMiddleEnd, LeftHandThumbEnd, RightHandMiddleEnd, RightHandThumbEnd, jaw, leftEye, rightEye, upperChest | 64.15 | 0.0683 |
| humanis-wick | Sakurada_Fumiriya | jaw | — | LeftHandMiddleEnd, LeftHandThumbEnd, RightHandMiddleEnd, RightHandThumbEnd, jaw, leftEye, rightEye, upperChest | 64.15 | 0.0683 |
| humanis-wick | Sendagaya_Shino | jaw | — | LeftHandMiddleEnd, LeftHandThumbEnd, RightHandMiddleEnd, RightHandThumbEnd, jaw, leftEye, rightEye, upperChest | 64.15 | 0.0683 |
| VRM1_Constraint_Twist_Sample | humanis-default | jaw | — | jaw | 65.25 | 0.0694 |
| VRM1_Constraint_Twist_Sample | humanis-wick | LeftHandMiddleEnd, LeftHandThumbEnd, RightHandMiddleEnd, RightHandThumbEnd, jaw, leftEye, rightEye | Spine2 | jaw | 65.25 | 0.0694 |
| VRM1_Constraint_Twist_Sample | Seed-san | jaw, leftEye, rightEye | Spine2 | jaw | 65.25 | 0.0694 |
| VRM1_Constraint_Twist_Sample | Sendagaya_Shibu | jaw | — | jaw | 65.25 | 0.0694 |
| VRM1_Constraint_Twist_Sample | Sakurada_Fumiriya | jaw | — | jaw | 65.25 | 0.0694 |
| VRM1_Constraint_Twist_Sample | Sendagaya_Shino | jaw | — | jaw | 65.25 | 0.0694 |
| Seed-san | humanis-default | jaw | — | jaw, leftEye, rightEye, upperChest | 64.15 | 0.0683 |
| Seed-san | humanis-wick | LeftHandMiddleEnd, LeftHandThumbEnd, RightHandMiddleEnd, RightHandThumbEnd, jaw, leftEye, rightEye | Spine2 | jaw, leftEye, rightEye, upperChest | 64.15 | 0.0683 |
| Seed-san | VRM1_Constraint_Twist_Sample | jaw | — | jaw, leftEye, rightEye, upperChest | 64.15 | 0.0683 |
| Seed-san | Sendagaya_Shibu | jaw | — | jaw, leftEye, rightEye, upperChest | 64.15 | 0.0683 |
| Seed-san | Sakurada_Fumiriya | jaw | — | jaw, leftEye, rightEye, upperChest | 64.15 | 0.0683 |
| Seed-san | Sendagaya_Shino | jaw | — | jaw, leftEye, rightEye, upperChest | 64.15 | 0.0683 |
| Sendagaya_Shibu | humanis-default | jaw | — | jaw | 65.25 | 0.0694 |
| Sendagaya_Shibu | humanis-wick | LeftHandMiddleEnd, LeftHandThumbEnd, RightHandMiddleEnd, RightHandThumbEnd, jaw, leftEye, rightEye | Spine2 | jaw | 65.25 | 0.0694 |
| Sendagaya_Shibu | VRM1_Constraint_Twist_Sample | jaw | — | jaw | 65.25 | 0.0694 |
| Sendagaya_Shibu | Seed-san | jaw, leftEye, rightEye | Spine2 | jaw | 65.25 | 0.0694 |
| Sendagaya_Shibu | Sakurada_Fumiriya | jaw | — | jaw | 65.25 | 0.0694 |
| Sendagaya_Shibu | Sendagaya_Shino | jaw | — | jaw | 65.25 | 0.0694 |
| Sakurada_Fumiriya | humanis-default | jaw | — | jaw | 65.25 | 0.0694 |
| Sakurada_Fumiriya | humanis-wick | LeftHandMiddleEnd, LeftHandThumbEnd, RightHandMiddleEnd, RightHandThumbEnd, jaw, leftEye, rightEye | Spine2 | jaw | 65.25 | 0.0694 |
| Sakurada_Fumiriya | VRM1_Constraint_Twist_Sample | jaw | — | jaw | 65.25 | 0.0694 |
| Sakurada_Fumiriya | Seed-san | jaw, leftEye, rightEye | Spine2 | jaw | 65.25 | 0.0694 |
| Sakurada_Fumiriya | Sendagaya_Shibu | jaw | — | jaw | 65.25 | 0.0694 |
| Sakurada_Fumiriya | Sendagaya_Shino | jaw | — | jaw | 65.25 | 0.0694 |
| Sendagaya_Shino | humanis-default | jaw | — | jaw | 65.25 | 0.0694 |
| Sendagaya_Shino | humanis-wick | LeftHandMiddleEnd, LeftHandThumbEnd, RightHandMiddleEnd, RightHandThumbEnd, jaw, leftEye, rightEye | Spine2 | jaw | 65.25 | 0.0694 |
| Sendagaya_Shino | VRM1_Constraint_Twist_Sample | jaw | — | jaw | 65.25 | 0.0694 |
| Sendagaya_Shino | Seed-san | jaw, leftEye, rightEye | Spine2 | jaw | 65.25 | 0.0694 |
| Sendagaya_Shino | Sendagaya_Shibu | jaw | — | jaw | 65.25 | 0.0694 |
| Sendagaya_Shino | Sakurada_Fumiriya | jaw | — | jaw | 65.25 | 0.0694 |

## Fixture differences [NUM]

From the committed measured profiles `fixtures/<name>/<name>.profile.json`, plus the mapped
joint count (out of the 29 mapped joints) and the optional bones present on the
canonical skeleton.

| fixture | VRM version | boneCount | hasUpperChest | height (m) | armSpan (m) | legLength (m) | headToBodyRatio | mapped joints | optional bones |
| --- | --- | ---: | --- | ---: | ---: | ---: | ---: | ---: | --- |
| humanis-default | 1.0 | 54 | True | 1.70343 | 1.10252 | 0.76020 | 0.15838 | 28/29 | upperChest, eyes, fingers, toes |
| humanis-wick | 1.0 | 21 | False | 1.42000 | 1.08000 | 0.50500 | 0.21127 | 21/29 | toes |
| VRM1_Constraint_Twist_Sample | 1.0 | 54 | True | 1.61542 | 1.08619 | 0.76833 | 0.14185 | 28/29 | upperChest, eyes, fingers, toes |
| Seed-san | 1.0 | 51 | False | 1.58014 | 1.23271 | 0.73026 | 0.15692 | 25/29 | fingers, toes |
| Sendagaya_Shibu | 0.x | 54 | True | 1.61596 | 1.08252 | 0.76794 | 0.14123 | 28/29 | upperChest, eyes, fingers, toes |
| Sakurada_Fumiriya | 0.x | 54 | True | 1.92140 | 1.23081 | 0.98383 | 0.12353 | 28/29 | upperChest, eyes, fingers, toes |
| Sendagaya_Shino | 0.x | 54 | True | 1.64522 | 1.08252 | 0.79164 | 0.13895 | 28/29 | upperChest, eyes, fingers, toes |

## Rest-pose difference [NUM]

Pairwise difference between the rest world orientations `O` of the shared mapped joints:
the mean and maximum angle over the shared joints, in degrees. The aligned columns compare
`O(hips)^T O(joint)` instead, which removes the global frame orientation (the VRM 0.x
180° yaw rule lands in `O(hips)` and nowhere else on those files).

| fixture A | fixture B | shared | mean world (°) | max world (°) | mean aligned (°) | max aligned (°) |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| humanis-default | humanis-wick | 21 | 21.005 | 157.903 | 24.224 | 157.997 |
| humanis-default | VRM1_Constraint_Twist_Sample | 28 | 115.129 | 180.000 | 114.816 | 180.000 |
| humanis-default | Seed-san | 25 | 67.640 | 179.059 | 67.641 | 179.006 |
| humanis-default | Sendagaya_Shibu | 28 | 144.195 | 180.000 | 111.139 | 180.000 |
| humanis-default | Sakurada_Fumiriya | 28 | 144.195 | 180.000 | 111.139 | 180.000 |
| humanis-default | Sendagaya_Shino | 28 | 144.195 | 180.000 | 111.139 | 180.000 |
| humanis-wick | VRM1_Constraint_Twist_Sample | 21 | 113.969 | 180.000 | 110.741 | 180.000 |
| humanis-wick | Seed-san | 21 | 37.294 | 178.513 | 37.464 | 168.048 |
| humanis-wick | Sendagaya_Shibu | 21 | 148.571 | 180.000 | 107.551 | 180.000 |
| humanis-wick | Sakurada_Fumiriya | 21 | 148.571 | 180.000 | 107.551 | 180.000 |
| humanis-wick | Sendagaya_Shino | 21 | 148.571 | 180.000 | 107.551 | 180.000 |
| VRM1_Constraint_Twist_Sample | Seed-san | 25 | 107.808 | 180.000 | 108.101 | 180.000 |
| VRM1_Constraint_Twist_Sample | Sendagaya_Shibu | 28 | 175.820 | 180.000 | 21.813 | 112.528 |
| VRM1_Constraint_Twist_Sample | Sakurada_Fumiriya | 28 | 175.820 | 180.000 | 21.813 | 112.528 |
| VRM1_Constraint_Twist_Sample | Sendagaya_Shino | 28 | 175.820 | 180.000 | 21.813 | 112.528 |
| Seed-san | Sendagaya_Shibu | 25 | 153.394 | 180.000 | 103.547 | 180.000 |
| Seed-san | Sakurada_Fumiriya | 25 | 153.394 | 180.000 | 103.547 | 180.000 |
| Seed-san | Sendagaya_Shino | 25 | 153.394 | 180.000 | 103.547 | 180.000 |
| Sendagaya_Shibu | Sakurada_Fumiriya | 28 | 0.000 | 0.000 | 0.000 | 0.000 |
| Sendagaya_Shibu | Sendagaya_Shino | 28 | 0.000 | 0.000 | 0.000 | 0.000 |
| Sakurada_Fumiriya | Sendagaya_Shino | 28 | 0.000 | 0.000 | 0.000 | 0.000 |

Class summary:

- VRM 1.0 ↔ VRM 1.0: 6 pairs; world mean 21.005–115.129°, world max 157.903–180.000°, aligned mean 24.224–114.816°, aligned max 157.997–180.000°.
- VRM 0.x ↔ VRM 0.x: 3 pairs; world mean 0.000–0.000°, world max 0.000–0.000°, aligned mean 0.000–0.000°, aligned max 0.000–0.000°.
- VRM 1.0 ↔ VRM 0.x: 12 pairs; world mean 144.195–175.820°, world max 180.000–180.000°, aligned mean 21.813–111.139°, aligned max 112.528–180.000°.

All seven fixtures are T-pose skeletons (docs/MATH.md section 3.1): their rest joint
positions are T-pose positions and differ only by proportion. What the table above measures
is the rest orientation `O` of each joint — the bone-axis frame the adapter records. Those frames differ
substantially: over all 21 pairs the mean angle is 0.0°–175.8° with a maximum of 180.0°,
and even among the three VRM 1.0 files the mean is 21.0°–115.1°. The VRM specification pins
the T-pose posture, not a bone-axis convention: each file carries its own local rest
rotations (hips, spine, chest, shoulders, upper legs, eyes, fingers), and the three VRM
0.x files add the global 180° yaw of the −Z rule. The aligned columns remove that global
frame; what remains is the per-bone rest-frame difference. This is the rest-pose variety the
rest-normalised transfer (E8–E12) absorbs; a local-rotation transfer (E13) would be off by
the angles above.

## Regenerating [NUM]

```bash
VRM_WRITE_CROSS_RIG=<path-to-cross-rig.md> dotnet test --filter CrossRig_WriteReport_WhenRequested
```

