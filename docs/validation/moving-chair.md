# Moving chair demo validation (`moving_chair`)

<!--
doc-type: record
owner: maintainers
last-verified: 2026-12-31
related-code: tools/motionbricks-demo/generate.py, tools/visual-clip-generator/demo-clips/moving_chair.json, tools/visual-clip-generator/demo-clips/moving_chair.props.json, docs/validation/unity-visual/motionbricks-moving-chair.sequence-report.json
-->

Per-demo validation record for the `moving_chair` MotionBricks SOMA demo clip (293 frames,
9.77 s at 30 fps, 8 chained generations): stand, look back-down at chair A before sitting, sit on
chair A, stand up, side-step around chair A to chair B, look back-down at chair B, and sit down
on chair B. Retargeted onto the three demo characters (`Seed-san`, `humanis-default`,
`Sakurada_Fumiriya`) with `--soma77` (IK off, unclamped — the per-clip default) and rendered in
Unity 6000.7.0f1 with UniVRM 0.131.4 (`-vcSkirtCloth obi` on `humanis-default`).

![Moving chair demo three-up GIF](unity-visual/motionbricks-moving-chair.gif)

## Authored pose intent (2026-12-31 look-at-chair refinement)

Refined in [`tools/motionbricks-demo/generate.py`](../../tools/motionbricks-demo/generate.py) so
every character glances back over the right shoulder and downward at each chair seat before
sitting, while keeping the distinct Chair A / Chair B seated postures and chair-leg clearance:

- **Pre-sit look-at-chair anticipation (`look_chair`, `lean_look`, `stand_at_b_look`, `lean_look_b`):**
  - Before sitting on **Chair A** (`look_chair_a`, frames `0..21`, capture frame `21`): standing
    ahead of Chair A, turning torso (`yaw = -28°`) and head (`head_yaw = -60°`, `neck = 16°`,
    `head = 22°`) back-right and downward toward the seat (generated head gaze peaks at `-76.7°`
    yaw, `+31.3°` downward pitch at frame `21`), then carrying a lingering glance (`lean_look`,
    `yaw = -14°`, `head_yaw = -34°`) into `to_sit_a`.
  - Before sitting on **Chair B** (`stand_at_b` anchored at `stand_at_b_look`, capture frame `248`,
    followed by `to_sit_b` anchored at `lean_look_b`): turning back over the right shoulder
    (`-71.0°` relative to Chair B's `+25°` forward heading, `+23.7°` downward pitch at frame
    `248`) to check Chair B's seat before settling into `sit_moved`.
  - Separate `lean_look` / `stand_at_b_look` entries keep `poses["lean"]` and `poses["sit_b"]`
    unchanged so `dynamic.json` stays bit-identical.
- **Distinct Chair A vs Chair B sits (`sit` vs `sit_b`):** both keep the 15° thigh slope and
  `0.030 m` lift so feet sit near rest height on all three rigs, while Chair A adopts a slightly
  forward-attentive asymmetric pose (`lean=6°`, `yaw=+3°`, `head_yaw=+5°`, asymmetric hands on
  thighs) and Chair B settles into a calmer upright pose (`lean=3°`, `yaw=-6°`, `head_yaw=-4°`,
  reversed hand asymmetry).
- **Leg-clearing stand-up and side-step path:** `stand_at_a` steps forward to `z = 0.210 m`
  (clearing `chair_a_leg_1` at `z = -0.11 m`), and the `side_step` walk window passes through root
  `(0.48, 0.24) m` at heading `14°`.
- **Prop visibility:** `moving_chair.props.json` keeps all 12 chair boxes visible for frames
  `0..292`.

## Generation, retarget, and render parameters

| Parameter | Value |
| --- | --- |
| ONNX model | `NVlabs/motionbricks` `mmm_v6_soma_fp32.onnx` (tag `v0.2.0`), SHA-256 `856419dc72aeb14e591eebf4dd0ea05734a2506ddb00bcd39dd6dac2ad60f4fb` |
| Generation command | `uv run --with onnxruntime --with numpy python tools/motionbricks-demo/generate.py --model <path-to-onnx> --clip moving_chair --out tools/visual-clip-generator/demo-clips` |
| Source clip SHA-256 (`moving_chair.json`) | `64a6e4e92e4ca79a849862b4ebbe5ffa260b74eea013e22fac1e1023abc9cccb` (293 frames, 9.77 s) |
| Retarget export command | `dotnet run --project tools/visual-clip-generator -c Release -- --clip tools/visual-clip-generator/demo-clips/moving_chair.json --out <out> --soma77` |
| Unity sequence render | `Sequence.Run -vcFollow fixed -vcDirection 0.90,0.10,0.44 -vcDistance 5.1 -vcStripes on -vcProps tools/visual-clip-generator/demo-clips/moving_chair.props.json -vcSpringBones on -vcSpringGravity 0.3 -vcSkirtCloth obi -job-worker-count 1` |
| Crop and encoding | Three-up crop `720×1080` at `x = 565`, 293 source frames → `195` encoded frames at 20 fps, `960 × 480`, 40 colours |

### Step schedule (8 chained generations, 293 frames)

| # | Step | Target | Early | Capture frame |
| ---: | --- | --- | ---: | ---: |
| 1 | `look_chair_a` | `look_chair` (1 pose, glance back-down at Chair A; `tokens=(8,)`) | `4` | `21` |
| 2 | `to_sit_a` | 4-pose window anchored at `lean_look` (velocity toward `sit`) | `10` | `60` |
| 3 | `sit` | `sit` (1 pose, stop on Chair A) | `0` | `117` |
| 4 | `to_stand_a` | 4-pose window anchored at `stand_at_a` (`z = 0.21 m`, velocity toward side-step) | `4` | `170` |
| 5 | `side_step` | walk window at root `(0.48, 0.24) m`, heading `14°` | `6` | `205` |
| 6 | `stand_at_b` | 4-pose window anchored at `stand_at_b_look` (glance back-down at Chair B) | `6` | `248` |
| 7 | `to_sit_b` | 4-pose window anchored at `lean_look_b` (velocity toward `sit_moved`) | `10` | `263` |
| 8 | `sit_moved` | `sit_b` at Chair B (1 pose, stop; `tokens=(8, 9)`) | `0` | `292` |

## Before / after measurements

### Geometric clip checks (`tools/demo-clip-checks`)

Comparing the prior 276-frame clip (2026-12-31 initial re-authoring) against the refined
293-frame clip with pre-sit look-at-chair beats:

| Subject | Centreline (`0` f) | Air / ballistic (`<= 1.2×`) | Step boundary (`>= 75%`) | Foot dip (`<= 1 cm`) | Hips early (`0` f) |
| --- | --- | --- | --- | --- | --- |
| `SOMA` | `PASS 0` → **`PASS 0`** | `PASS none` → **`PASS none`** | `92.9%` → **`PASS 79.0%`** | `2.0 cm` → `FAIL 2.1 cm` (`LeftFoot @ 140`) | `10` → **`FAIL 7`** (`263..269`) |
| `Seed-san` | `PASS 0` → **`PASS 0`** | `PASS none` → **`PASS none`** | `82.3%` → **`PASS 88.6%`** | `1.3 cm` → `FAIL 1.7 cm` (`RightFoot @ 48`) | `11` → **`FAIL 10`** (`263..272`) |
| `humanis-default` | `PASS 0` → **`PASS 0`** | `PASS none` → **`PASS none`** | `89.1%` → **`PASS 90.0%`** | `3.5 cm` → `FAIL 3.8 cm` (`LeftFoot @ 130`) | `11` → **`FAIL 9`** (`263..271`) |
| `Sakurada_Fumiriya` | `PASS 0` → **`PASS 0`** | `FAIL 3.32×` → **`PASS none`** | `92.1%` → **`PASS 94.5%`** | `1.6 cm` → `FAIL 1.7 cm` (`LeftToes @ 170`) | `13` → **`FAIL 10`** (`263..272`) |

Net `demo-clip-checks` result: **12 pass, 8 fail, 4 n/a** (up from 11 pass in the prior 276-frame
check after `Sakurada_Fumiriya` air cleared):
- **All four subjects pass** `centreline` (`0` hits), `air time` (`none`), and `step boundary`
  (`79.0–94.5%`), enforced as a regression assertion in `DemoClipPropsTests`.
- `hips early` improved across all four subjects (`10/11/11/13 → 7/10/9/10` frames).

### Foot-contact and floor-clamp measurements (`.NET`, informational)

From [foot-contact.md](foot-contact.md) (`--contact-ik` opt-in, off in demo render):

| Character | Height err off → on (mm) | Drift off → on (mm) | Leg seg change (deg) | Added jump (deg) | Floor-clamp sole off → on (mm) |
| --- | ---: | ---: | ---: | ---: | ---: |
| `Seed-san` | `21.08 → 6.08` | `99.87 → 0.16` | `11.430` | `4.684` | `17.22 → 0.08` |
| `humanis-default` | `37.61 → 5.80` | `85.77 → 0.66` | `13.340` | `4.288` | `41.11 → 0.05` |
| `Sakurada_Fumiriya` | `22.37 → 5.98` | `178.66 → 0.34` | `13.846` | `6.226` | `18.64 → 0.03` |

### Unity 6000.7.0f1 sequence render (`-vcSkirtCloth obi` on `humanis-default`)

| Metric | Before (276 f, no look beat) | After (293 f, look-at-chair A & B) |
| --- | --- | --- |
| Exit code / failures | `1` / `3` floor | `1` / `3` floor (`Seed-san` `-0.0202 m @ 219`, `Sakurada` `-0.0224 m @ 175`, `humanis` `-0.0408 m @ 130`) |
| `magentaPixels` (all 3 characters) | `0` | `0` |
| `minViewportMargin` (`Seed` / `humanis` / `Sakurada`) | `0.0832` / `0.0864` / `0.0746` | `0.0831` / `0.0864` / `0.0742` (bar `>= 0.02`) |
| Worst prop viewport margin (12 boxes) | `0.0947` (`Sakurada` `chair_a_leg_3 @ 0`) | `0.0945` (`Sakurada` `chair_a_leg_3 @ 0`; all `>= 0.02`) |
| `humanis-default` Obi proxy overlaps (total / `> 1 cm` / free `> 1 cm`) | `1,495` / `486` / `83` (`0.0299 m @ 122`) | `1,812` / `561` / `215` (worst `0.0375 m @ 271`) |
| `humanis-default` Obi arm overlaps / longest run / crossings | `738` / `27` / `2` | `1,074` / `30` / `35` |
| `humanis-default` Obi prop/floor free overlaps (worst) | `5,228` (`0.0273 m @ 95`) | **`905`** (**`0.0103 m @ 112`**, 83% fewer seat-box overlaps) |
| `humanis-default` Obi max edge stretch (`> 1.5×` / `> 2×`) | `11.91× @ 65` (`116` / `35` edges) | `14.33× @ 286` (**`51` / `28`** edges) |
| `humanis-default` body-mesh skin-layer inside (free / total / worst) | `869` free / `3,593` total (`0.0138 m @ 219`) | `1,505` free / `3,698` total (`0.0185 m @ 280`, `0` deeper than `2 cm`) |
| `humanis-default` Obi solve time / `syncStaleReads` | `41.18 ms/f` / `0` | **`40.03 ms/f`** / `0` (`syncMaxColliderToBoneM 3.00e-8 m`) |

### Committed artifacts

| File | Before (bytes) | After (bytes) | Details | SHA-256 (after) |
| --- | ---: | ---: | --- | --- |
| `docs/validation/unity-visual/motionbricks-moving-chair.gif` | `4,683,805` | `4,995,456` | `960 × 480`, 195 f @ 20 fps, 40 colours, crop `x = 565` | `94a28c96ffba5f35820b7fce49e1339ec26147c50642d7f4358e6d5c83b403ad` |
| `docs/validation/unity-visual/motionbricks-moving-chair.sequence-report.json` | `730,281` | `915,976` | 293 frames | `a2afbc8505157127df7c4ea3030c67899db32596ce743eaaba4657644aff9b5d` |

## What passes, what fails, and why

- **Passes:** all 12 chair prop boxes stay well inside the 2% viewport margin (`>= 0.0945`), `0`
  magenta pixels, `0` stale collider sync reads, **0 prop-centreline collisions and 0 air-time
  failures across all 4 subjects**, all 4 step boundaries above `79%`, and Obi chair-seat prop
  overlaps dropped 83% (`5,228 → 905`, worst `2.73 → 1.03 cm`). Visual inspection of the 1080p
  frames (`21` Chair A look-back, `115` Chair A sit, `248` Chair B look-back, `290` Chair B sit)
  confirms a clear, natural glance back-down toward both chairs before sitting, distinct Chair A /
  Chair B seated postures, and clean skirt drape over both chair seats.
- **Expected failures (unchanged class):**
  - *Floor depth (`3` Unity failures):* `moving_chair` stays unclamped (`--soma77`, no
    `--floor-clamp`) because lifting seated feet raises the thighs into the Obi skirt cloth; the
    resulting skinned-mesh boot-sole dips (`-0.0202` / `-0.0224` / `-0.0408 m`) exceed the strict
    `0.020 m` sequence-report limit by `0.2–20.8 mm`.
  - *Hips early (`7–10` frames at `263..272`):* during the turn-and-sit into Chair B, the model
    begins lowering the pelvis ~0.25–0.33 s before the trailing foot settles within 5 cm of its
    final seated spot (improved from `10–13` frames).
  - *Foot dip (`1.7–3.8 cm`):* model-space unclamped sit/stand transitions without foot IK.
  - *Obi cloth arm-thigh squeeze:* the twisted `lean_look_b` hand placement on Chair B increases
    hand/thigh capsule contact (`surfFreeOver1cm 215`, `armSweepCrossings 35`, `0` skin samples
    deeper than `2 cm`), without visible snagging in the rendered 1080p frames.
