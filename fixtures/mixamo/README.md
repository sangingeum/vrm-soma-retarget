# Synthetic Mixamo Fixture

This directory contains **100% synthetic** Mixamo-convention test data authored in-repo under the
project's Apache-2.0 licence. **No Mixamo-licensed mesh, skeleton, or animation asset is stored or
redistributed in this repository.**

- `synthetic-mixamo-clip.json` — A synthetic Mixamo-convention rig and 3-frame animation clip
  constructed from the public Mixamo bone-naming convention (`mixamorig:*`), centimetre units
  (`unitScale = 0.01`, hips at `y = 95.0 cm`), right-handed `+Y` up / `+Z` forward coordinate space,
  non-identity `+Y`-along-bone local rest frames (`Rz(-90°)` left arm, `Rz(+90°)` right arm,
  `Rz(180°)` legs, `Rx(+90°)` feet), and standard leaf end markers (`HeadTop_End`, `LeftToe_End`,
  `RightToe_End`).
  - Frame 0: rest T-pose (`hipsTranslation = [0, 95, 0]`).
  - Frame 1: left arm raised `45°` upward toward `+Y`, right forearm bent `90°` forward toward `+Z`,
    hips stepped `+15 cm` forward (`[0, 95, 15]`).
  - Frame 2: left arm raised `90°` straight up (`+Y`), hips at `[0, 100, 30]`.
