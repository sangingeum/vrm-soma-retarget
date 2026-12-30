# Synthetic BVH Fixture

This directory contains **100% synthetic** BioVision Hierarchy (`.bvh`) test data authored in-repo
under the project's Apache-2.0 licence.

- `synthetic-humanoid-walk.bvh` — Standard 23-joint humanoid BVH hierarchy (22 canonical body
  joints + 1 unmapped auxiliary `PropAttachment` joint + 5 `End Site` leaves, 72 channels total)
  in centimetres (`Hips OFFSET 0 95 0`), right-handed `+Y` up / `+Z` forward, `Zrotation Yrotation
  Xrotation` intrinsic Euler degrees, `30 Hz` (`Frame Time: 0.0333333333`), 3 frames:
  - Frame 0: rest T-pose (`Hips = [0, 95, 0]`, all rotations `0°`).
  - Frame 1: `LeftArm` raised `45°` upward (`Zrotation = 45°`), `RightForeArm` bent `90°` forward
    (`Yrotation = 90°`), `Hips` stepped `+15 cm` forward (`[0, 95, 15]`).
  - Frame 2: `LeftArm` raised `90°` straight up (`Zrotation = 90°`), `Hips` at `[0, 100, 30]`.

The repository also carries the real Apache-2.0 77-joint SOMA BVH skeleton
[`fixtures/producers/kimodo-somaskel77-standard-tpose.bvh`](../producers/kimodo-somaskel77-standard-tpose.bvh),
which `BvhReaderTests` also parses and converts end-to-end.
