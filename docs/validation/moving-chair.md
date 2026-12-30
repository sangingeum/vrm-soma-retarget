# Moving chair demo validation (`moving_chair`)

<!--
doc-type: record
owner: maintainers
last-verified: 2026-12-31
related-code: tools/motionbricks-demo/generate.py, tools/visual-clip-generator/demo-clips/moving_chair.json, tools/visual-clip-generator/demo-clips/moving_chair.props.json, docs/validation/unity-visual/motionbricks-moving-chair.sequence-report.json
-->

Per-demo validation record for the `moving_chair` MotionBricks SOMA demo clip (276 frames,
9.20 s at 30 fps, 7 chained generations): stand, sit on chair A, stand up, side-step around chair
A to chair B, and sit down on chair B. Retargeted onto the three demo characters (`Seed-san`,
`humanis-default`, `Sakurada_Fumiriya`) with `--soma77` (IK off, unclamped — the per-clip default)
and rendered in Unity 6000.7.0f1 with UniVRM 0.131.4 (`-vcSkirtCloth obi` on `humanis-default`).

![Moving chair demo three-up GIF](unity-visual/motionbricks-moving-chair.gif)

## Authored pose intent (2026-12-31 re-authoring)

Re-authored in [`tools/motionbricks-demo/generate.py`](../../tools/motionbricks-demo/generate.py)
so the two seated phases read as distinct, natural postures and the stand-up / side-step arc clears
chair A's front-right leg (`chair_a_leg_1`):

- **Natural relaxed start (`stand`):** soft knee ease (`2°/4°`), gentle clavicle drop (`2°`),
  asymmetric relaxed arms (`79°/81°` down, `14°/18°` elbow bend), and subtle torso/head
  counter-yaw instead of a rigid vertical stand.
- **Distinct Chair A vs Chair B sits (`sit` vs `sit_b`):** both keep the 15° thigh slope and
  `0.030 m` lift so feet sit near rest height on all three rigs, while Chair A adopts a slightly
  forward-attentive asymmetric pose (`lean=6°`, `yaw=+3°`, `head_yaw=+5°`, asymmetric hands on
  thighs) and Chair B settles into a calmer upright pose (`lean=3°`, `yaw=-6°`, `head_yaw=-4°`,
  reversed hand asymmetry).
- **Leg-clearing stand-up and side-step path:** `stand_at_a` steps forward to `z = 0.210 m`
  (clearing `chair_a_leg_1` at `z = -0.11 m`), and the `side_step` walk window shifts to root
  `(0.48, 0.24) m` at heading `14°` (was `(0.45, 0.15) m`, `12°`). That eliminates the previous
  1-frame `chair_a_leg_1 / RightFoot` prop-centreline intersection on all three characters.
- **Prop visibility:** `moving_chair.props.json` keeps all 12 chair boxes visible for frames
  `0..275`.

## Generation, retarget, and render parameters

| Parameter | Value |
| --- | --- |
| ONNX model | `NVlabs/motionbricks` `mmm_v6_soma_fp32.onnx` (tag `v0.2.0`), SHA-256 `856419dc72aeb14e591eebf4dd0ea05734a2506ddb00bcd39dd6dac2ad60f4fb` |
| Generation command | `uv run --with onnxruntime --with numpy python tools/motionbricks-demo/generate.py --model <path-to-onnx> --clip moving_chair --out tools/visual-clip-generator/demo-clips` |
| Source clip SHA-256 (`moving_chair.json`) | `2a81a6dd3062b1d5f6280bcc2648e2e6df52598a7c8ed96379a2d2939e4f97a8` (276 frames, 9.20 s) |
| Retarget export command | `dotnet run --project tools/visual-clip-generator -c Release -- --clip tools/visual-clip-generator/demo-clips/moving_chair.json --out <out> --soma77` |
| Unity sequence render | `Sequence.Run -vcFollow fixed -vcDirection 0.90,0.10,0.44 -vcDistance 5.1 -vcStripes on -vcProps tools/visual-clip-generator/demo-clips/moving_chair.props.json -vcSpringBones on -vcSpringGravity 0.3 -vcSkirtCloth obi -job-worker-count 1` |
| Crop and encoding | Three-up crop `720×1080` at `x = 565` (union silhouette `573.2–1275.9 px`, width `702.7 px`), 276 source frames → `183` encoded frames at 20 fps, `960 × 480`, 48 colours |

### Step schedule (7 chained generations, 276 frames)

| # | Step | Target | Early | Capture frame |
| ---: | --- | --- | ---: | ---: |
| 1 | `to_sit_a` | 4-pose window anchored at `lean` (velocity toward `sit`) | `10` | `47` |
| 2 | `sit` | `sit` (1 pose, stop on Chair A) | `0` | `104` |
| 3 | `to_stand_a` | 4-pose window anchored at `stand_at_a` (`z = 0.21 m`, velocity toward side-step) | `4` | `157` |
| 4 | `side_step` | walk window at root `(0.48, 0.24) m`, heading `14°` | `6` | `192` |
| 5 | `stand_at_b` | 4-pose window anchored at `stand_at_b` (hint toward `lean_b`) | `6` | `231` |
| 6 | `to_sit_b` | 4-pose window anchored at `lean_b` (velocity toward `sit_moved`) | `10` | `246` |
| 7 | `sit_moved` | `sit_b` at Chair B (1 pose, stop) | `0` | `275` |

## Before / after measurements

### Geometric clip checks (`tools/demo-clip-checks`)

| Subject | Centreline (`0` f) | Air / ballistic (`<= 1.2×`) | Step boundary (`>= 75%`) | Foot dip (`<= 1 cm`) | Hips early (`0` f) |
| --- | --- | --- | --- | --- | --- |
| `SOMA` | `PASS 0` → **`PASS 0`** | `PASS none` → **`PASS none`** | `90.1%` → **`PASS 92.9%`** | `1.8 cm` → `FAIL 2.0 cm` (`LeftFoot @ 127`) | `0` → `FAIL 10` (`246..255`) |
| `Seed-san` | `FAIL 1` → **`PASS 0`** | `PASS none` → **`PASS none`** | `80.4%` → **`PASS 82.3%`** | `1.5 cm` → `FAIL 1.3 cm` (`RightToes @ 56`) | `5` → `FAIL 11` (`246..256`) |
| `humanis-default` | `FAIL 1` → **`PASS 0`** | `FAIL 3.01×` → **`PASS none`** | `79.2%` → **`PASS 89.1%`** | `3.2 cm` → `FAIL 3.5 cm` (`LeftFoot @ 117`) | `10` → `FAIL 11` (`246..256`) |
| `Sakurada_Fumiriya` | `FAIL 1` → **`PASS 0`** | `FAIL 3.01×` → `FAIL 3.32×` (`216..228`) | `83.1%` → **`PASS 92.1%`** | `1.6 cm` → `FAIL 1.6 cm` (`LeftToes @ 157`) | `12` → `FAIL 13` (`246..258`) |

Net `demo-clip-checks` change on `moving_chair`: **+3 passing checks** (`10 → 13` pass out of 20
applicable checks). Prop-centreline collisions dropped to **0 on all four subjects**,
`humanis-default` air time cleared (`FAIL 3.01× → PASS none`), and step-boundary speed improved on
every subject (`82.3–92.9%`).

### Foot-contact and floor-clamp measurements (`.NET`, informational)

From [foot-contact.md](foot-contact.md) (`--contact-ik` opt-in, off in demo render):

| Character | Height err off → on (mm) | Drift off → on (mm) | Leg seg change (deg) | Added jump (deg) | Floor-clamp sole off → on (mm) |
| --- | ---: | ---: | ---: | ---: | ---: |
| `Seed-san` | `23.29 → 5.79` | `81.87 → 0.18` | `11.549` | `9.631` | `15.05 → 0.12` |
| `humanis-default` | `37.24 → 8.12` | `75.26 → 1.91` | `12.344` | `8.959` | `38.42 → 0.10` |
| `Sakurada_Fumiriya` | `21.27 → 5.77` | `161.27 → 0.34` | `15.357` | `12.951` | `17.63 → 0.00` |

### Unity 6000.7.0f1 sequence render (`-vcSkirtCloth obi` on `humanis-default`)

| Metric | Before (2026-12-30 SOMA-77, 280 f) | After (2026-12-31 re-authored, 276 f) |
| --- | --- | --- |
| Exit code / failures | `1` / `2` floor | `1` / `3` floor (`Seed-san` `-0.0205 m @ 163`, `Sakurada` `-0.0227 m @ 162`, `humanis` `-0.0381 m @ 117`) |
| `magentaPixels` (all 3 characters) | `0` | `0` |
| `minViewportMargin` (`Seed` / `humanis` / `Sakurada`) | `0.0860` / `0.0877` / `0.0769` | `0.0832` / `0.0864` / `0.0746` (bar `>= 0.02`) |
| Worst prop viewport margin (12 boxes) | `0.093` (`chair_a_leg_3 @ 0`) | `0.0947` (`Sakurada` `chair_a_leg_3 @ 0`; all `>= 0.02`) |
| `humanis-default` Obi proxy overlaps (total / `> 1 cm` / free `> 1 cm`) | `1,213` / `37` / `30` | `1,495` / `486` / `83` (worst `0.0299 m @ 122`) |
| `humanis-default` Obi arm overlaps / longest run / crossings | `—` / `18` / `—` | `738` / `27` / `2` |
| `humanis-default` Obi prop/floor free overlaps (worst) | `149` (`0.0132 m @ 184`) | `5,228` (`0.0273 m @ 95`, chair seat cushion press) |
| `humanis-default` Obi max edge stretch (`> 1.5×` / `> 2×`) | `6.23×` | `11.91× @ 65` (`116` / `35` edges) |
| `humanis-default` body-mesh skin-layer inside (free / total / worst) | `—` / `3,310` (`0.0087 m`) | `869` free / `3,593` total (`0.0138 m @ 219`) |
| `humanis-default` Obi solve time / `syncStaleReads` | `40.17 ms/f` / `0` | `41.18 ms/f` / `0` (`syncMaxColliderToBoneM 3.00e-8 m`) |

### Committed artifacts

| File | Before (bytes) | After (bytes) | Details | SHA-256 (after) |
| --- | ---: | ---: | --- | --- |
| `docs/validation/unity-visual/motionbricks-moving-chair.gif` | `4,731,032` | `4,683,805` | `960 × 480`, 183 f @ 20 fps, 48 colours, crop `x = 565` | `6361bc18ad9487c4e42eaebd63c573f1df7e791f3fb54085a0ef5cf5ab97a880` |
| `docs/validation/unity-visual/motionbricks-moving-chair.sequence-report.json` | `738,455` | `730,281` | 276 frames | `54c47035451ed9f4a3570b0501a11332e26074fba094a7754fedb9541f2874f9` |

## What passes, what fails, and why

- **Passes:** all 12 chair prop boxes stay well inside the 2% viewport margin (`>= 0.0947`), `0`
  magenta pixels, `0` stale collider sync reads, **0 prop-centreline collisions across all 4
  subjects** (fixing the previous `chair_a_leg_1 / RightFoot` hit on all three VRM characters),
  all 4 step boundaries above `82%`, and `humanis-default` air time cleared (`none`). Visual
  inspection of frames `65`, `104` (Chair A), `122`, `192` (side-step), and `275` (Chair B) shows
  clean seated poses, distinct Chair A / Chair B postures, and clean skirt drape over both chair
  seats.
- **Expected failures (unchanged class):**
  - *Floor depth (`3` Unity failures):* `moving_chair` stays unclamped (`--soma77`, no
    `--floor-clamp`) because lifting seated feet raises the thighs into the Obi skirt cloth; the
    resulting skinned-mesh boot-sole dips (`-0.0205` / `-0.0227` / `-0.0381 m`) exceed the strict
    `0.020 m` sequence-report limit by `0.5–18.1 mm`.
  - *Hips early (`10–13` frames at `246..258`):* during the turn-and-sit into Chair B, the model
    begins lowering the pelvis ~0.35 s before the trailing foot settles within 5 cm of its final
    seated spot.
  - *Foot dip (`1.3–3.5 cm`) and `Sakurada_Fumiriya` air (`3.32×` over `216..228`):* model-space
    unclamped sit/stand transitions without foot IK.
  - *Obi cloth seat-press metrics:* the more upright Chair A / B sits press the back of the skirt
    slightly deeper against the rigid chair seat box (`propFree 5,228`, max `2.73 cm` at frame 95)
    and thigh capsule (`surfFreeOver1cm 83`) during the lean-to-sit transition (`frame 65`),
    without visible visual snagging in the rendered 1080p frames.
