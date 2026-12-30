# Demo clip checks

The six geometric checks of the demo clips (see
[`docs/validation/motionbricks-demos.md`](../../docs/validation/motionbricks-demos.md#the-geometric-clip-checks-review-section-93)):
they read only the clip JSON, the prop spec next to it and the three VRM fixtures, so they run
without the ONNX model, without Unity and without a network.

```sh
dotnet run --project tools/demo-clip-checks -c Release
```

Each clip (`tools/visual-clip-generator/demo-clips/<clip>.json` and `<clip>.props.json`) is
retargeted onto the three fixtures with the library and checked on the SOMA clip itself and on
every character:

| Check | Bar |
| --- | --- |
| Bone centreline inside a prop | 0 frames |
| Time in the air without support, against the ballistic time | at most 1.2x |
| Mean joint speed at a step boundary that is not a hold | at least 75% of the mean over the 10 frames on each side |
| Foot joints below rest height | at most 1 cm |
| Hips below 90% of standing height before both feet are within 5 cm of their final place | never |
| Hand on the vault box | at least 4 frames within 3 cm of the top |

The output is one table per clip (one row per subject, PASS/FAIL and the measured number for each
check), a detail line for every failing check, and a summary. The tool exits 0 when every check
passes, 1 when any check fails and 2 on a usage or input error.

```
clip parkour: 144 frames at 30 Hz, 10 prop box(es), 4 subject(s)
  subject            centreline  air time    step boundary  foot dip     hips early  hand on vault
  SOMA               FAIL 41     FAIL 2.76x  FAIL 45.6%     FAIL 1.9 cm  FAIL 32     FAIL 0
  Seed-san           FAIL 44     FAIL 3.06x  FAIL 33.9%     FAIL 1.2 cm  FAIL 32     FAIL 0
  FAIL parkour SOMA: air without support vs ballistic: 0.967 s over frames 76..104 vs ballistic 0.350 s for the same hip rise and drop (2.76x, bar 1.2x)
```

## Options

| Option | Default | Meaning |
| --- | --- | --- |
| `--clips <dir>` | `tools/visual-clip-generator/demo-clips` | directory holding `<clip>.json` and `<clip>.props.json` |
| `--fixtures <dir>` | `fixtures` | directory holding one `<character>/<character>.vrm` per character |
| `--characters <list>` | `Seed-san,humanis-default,Sakurada_Fumiriya` | characters to retarget each clip onto |
| `--clip <list>` | every clip that has a props file | only these clips |
| `--rest-reference somax\|producer` | `somax` | the SOMA rest reference the clip JSON is decoded in |

## How the numbers are defined

- **Props.** The boxes of `<clip>.props.json` are placed the way the sequence renderer draws them:
  scaled by the subject's root scale around its rest hips (x and z; the scale also scales the box
  height and the centre's y), yawed about +Y by `rotation[1]`, and visible on the frames
  `visibleFrom..visibleTo`. The props are a visual scene; the checks treat them as solid boxes.
- **Bones.** A bone is the segment from a joint to its parent joint. Finger bones and the SOMA
  hand end markers are not counted (their volumes are the fingers themselves, not a limb).
- **Foot joints** are the foot and toe joints of both sides (SOMA `LeftFoot`, `LeftToeBase`,
  `RightFoot`, `RightToeBase`; VRM `leftFoot`, `leftToes`, `rightFoot`, `rightToes`), each measured
  against its own rest height.
- **Air time.** A frame is airborne when every foot joint is more than 5 cm above its rest height.
  An airborne interval is compared with `sqrt(2 * rise / g) + sqrt(2 * drop / g)` (g = 9.81 m/s^2)
  where `rise` and `drop` are the highest hip in the interval minus the hip height at the first
  and at the last airborne frame. The worst interval of a subject is reported.
- **Step boundaries** are the frames where one generation of the clip hands over to the next: the
  clip's captures other than the start frame and the named mid-transition captures. A boundary
  with fewer than 10 frames on a side is not checked; one whose 20-frame side mean joint speed is
  below 5 cm/s is a hold (the character is at rest there) and is skipped. The joint speed of a
  frame is the mean over joints of the distance to the next frame, times fps.
- **Hips early.** The last frame at which the hips are at their standing height (the skeleton's
  rest hip height) is found; any later frame below 90% of that height must have all four foot
  joints within 5 cm of their position on the last frame of the clip.
- **Hand on the vault box.** The box is the prop whose name contains `vault`. A frame counts when
  a hand joint (VRM `leftHand` / `rightHand`, SOMA `LeftHand` / `RightHand`) is within 3 cm of the
  top face vertically and over the footprint grown by 3 cm.

## The SOMA rest reference

The clip JSON stores rest-normalised SOMA rotations without recording the rest reference they
were written in. `tools/motionbricks-demo/generate.py` writes them in SOMA-X v0.2.0, so the
default here is `--rest-reference somax`, which restores the motion the model produced. The
library default is the producer T-pose; `--rest-reference producer` measures the clips as the
library decodes them without the SOMA-X reference (it shifts the numbers by a frame or two).

## Tests and CI

The checks are covered by `tests/VrmSomaRetarget.Tests/DemoClipChecksTests.cs` (the geometry and
each check on synthetic data) and `DemoClipPropsTests.cs` (the committed clips and fixtures).
The six bars are not asserted in the unit tests, because the committed clips fail them: the tool
is the gate, and its step goes into the CI workflow once the clips are regenerated.
