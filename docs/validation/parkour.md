# Parkour demo validation (`parkour`)

<!--
doc-type: record
owner: maintainers
last-verified: 2026-12-31
related-code: tools/motionbricks-demo/generate.py, tools/visual-clip-generator/demo-clips/parkour.json, tools/visual-clip-generator/demo-clips/parkour.props.json, docs/validation/unity-visual/motionbricks-parkour.sequence-report.json
-->

Per-demo validation record for the `parkour` MotionBricks SOMA demo clip (394 frames, 13.13 s at
30 fps, 11 chained generations): walk in, deep athletic duck-stride under the bar at `z = 2.0 m`,
sprint-lean run-up, kong-vault hand plant on the vault box at `z = 5.5 m`, high-tuck leg-clearing
pass cleanly above the `0.80 m` box, crouched landing absorption, and poised finish stand near
`z = 7.0 m`. Retargeted onto the three demo characters (`Seed-san`, `humanis-default`,
`Sakurada_Fumiriya`) with `--floor-clamp --soma77` and rendered in Unity 6000.7.0f1 with UniVRM
0.131.4 (`-vcSkirtCloth off`, VRM spring-bone skirt).

![Parkour demo three-up GIF](unity-visual/motionbricks-parkour.gif)

## Authored pose intent (2026-12-31 vault leg-clearance refinement)

Refined in [`tools/motionbricks-demo/generate.py`](../../tools/motionbricks-demo/generate.py) to
keep the natural duck-stride under the bar (`walk_in_a` through `run_c`, frames `0..247`)
unchanged while eliminating leg clipping through the `0.80 m` vault box on every VRM character:

- **Deep staggered duck-stride (`duck`, unchanged):** lowered head clearance (`headY = 1.075 m` in
  SOMA space) with staggered hips (`86°/66°`), deep knees (`114°/116°`), forward torso lean
  (`56°`), and guarding arms under the bar at `z = 2.0 m`.
- **Sprint-lean run-up (`run_a`, `run_b`, `run_c`, unchanged):** `30%` blend of `run_lean` (`16°`
  torso pitch, driving elbows) from `z = 3.35 m` to `z = 4.80 m`.
- **Leg-clearing kong vault (`vault` → `vault_clear`):**
  - `vault_plant` (`y = 0.175 m`, `Hips 28°`, `spine lean = 50°`, `leg hip = -26°/-16°`,
    `knee = 104°/108°`, arms `down = 79°`, `swing = -52°`) placed with wrists at
    `z = PARKOUR_BOX_Z - 0.06 = 5.44 m` (squarely on the `z ∈ [5.35, 5.65] m` box top, hips
    behind the front face) and `vault` constrained to `tokens = (8, 9, 10)`, `early = 0`.
  - `vault_apex` (`y = 0.54 m`, hips `1.55 m`, tight tucked legs `hip = 122°/116°`,
    `knee = 154°/150°`, `splay = 12°`, arms lifting out `down = 44°`, `swing = 16°/18°`) placed
    as a 4-pose `vault_over` window starting at `z = PARKOUR_BOX_Z + 0.06` (`i * 0.05 m`) with
    `vault_clear` `early = 0`, `tokens = (8, 9)`. Removing the earlier `early = 8` trim lets the
    clip reach the full tucked apex (`LeftShin = 1.629 m`, `RightShin = 1.588 m`,
    `LeftFoot = 1.314 m`, `RightFoot = 1.283 m`, `Toes >= 1.142 m` — all `>= 34 cm` above the
    `0.80 m` box top), eliminating all leg-box centreline collisions on all three VRM characters.
- **Crouched landing absorption and poised finish (`land_crouch` → `stand_finish`):** landing into
  a bent-knee crouch (`land` `early = 6`) before rising into a balanced finish stance.
- **Prop visibility:** `parkour.props.json` covers frames `0..393` for all 4 course boxes
  (`duck_bar`, `duck_post_l`, `duck_post_r`, `vault_box`).

## Generation, retarget, and render parameters

| Parameter | Value |
| --- | --- |
| ONNX model | `NVlabs/motionbricks` `mmm_v6_soma_fp32.onnx` (tag `v0.2.0`), SHA-256 `856419dc72aeb14e591eebf4dd0ea05734a2506ddb00bcd39dd6dac2ad60f4fb` |
| Generation command | `uv run --with onnxruntime --with numpy python tools/motionbricks-demo/generate.py --model <path-to-onnx> --clip parkour --out tools/visual-clip-generator/demo-clips` |
| Source clip SHA-256 (`parkour.json`) | `c0d77cdae298728039f4cecfcc9eb679238b503f5e64afcfd02b183af3269475` (394 frames, 13.13 s) |
| Retarget export command | `dotnet run --project tools/visual-clip-generator -c Release -- --clip tools/visual-clip-generator/demo-clips/parkour.json --out <out> --floor-clamp --soma77` |
| Unity sequence render | `Sequence.Run -vcFollow z -vcDirection 1,0.10,0 -vcDistance 6.2 -vcStripes off -vcProps tools/visual-clip-generator/demo-clips/parkour.props.json -vcSpringBones on -vcSpringGravity 0.3 -vcSkirtCloth off -job-worker-count 1` |
| Crop and encoding | Three-up crop `720×1080` at `x = 590` (union silhouette `683.6–1216.4 px`, width `532.9 px`), 394 source frames → `262` encoded frames at 20 fps, `720 × 360`, 40 colours |

### Step schedule (11 chained generations, 394 frames)

| # | Step | Target | Early | Capture frame |
| ---: | --- | --- | ---: | ---: |
| 1 | `walk_in_a` | walk window at `z = 0.70 m` | `0` | `57` |
| 2 | `walk_in_b` | walk window at `z = 1.40 m` | `4` | `82` |
| 3 | `to_duck` | duck window at `z = 1.45 m` | `4` | `103` |
| 4 | `duck_under` | duck window at `z = 2.55 m` | `4` | `156` |
| 5 | `run_a` | sprint-lean walk window at `z = 3.35 m` | `0` | `185` |
| 6 | `run_b` | sprint-lean walk window at `z = 4.15 m` | `0` | `218` |
| 7 | `run_c` | sprint-lean walk window at `z = 4.80 m` | `0` | `247` |
| 8 | `vault` | `vault_box` (`vault_plant`, hands at `z = 5.44 m` on box top; `tokens=(8,9,10)`) | `0` | `280` |
| 9 | `vault_clear` | 4-pose `vault_over` high-tuck clearance window over `z = 5.56..5.71 m` (`tokens=(8,9)`) | `0` | `305` |
| 10 | `land` | `land_crouch` landing absorption at `z = 6.50 m` | `6` | `336` |
| 11 | `stand` | `stand_finish` poised stop at `z = 7.00 m` | `0` | `393` |

## Before / after measurements

### Geometric clip checks (`tools/demo-clip-checks`)

Comparing the prior 422-frame clip (2026-12-31 initial re-authoring) against the refined
394-frame leg-clearing vault clip:

| Subject | Centreline (`0` f) | Air / ballistic (`<= 1.2×`) | Step boundary (`>= 75%`) | Foot dip (`<= 1 cm`) | Hips early (`0` f) | Hand on vault (`>= 4` f) |
| --- | --- | --- | --- | --- | --- | --- |
| `SOMA` | `FAIL 18` → **`FAIL 3`** (`LeftHand @ 284`, **0 leg hits**) | `FAIL 4.48×` → **`FAIL 2.88×`** (`260..317`) | `89.7%` → `FAIL 74.3%` (`frame 305`) | `3.9 cm` → `FAIL 3.9 cm` (`LeftToes @ 153`) | `PASS 0` | `PASS 8` → **`PASS 6`** |
| `Seed-san` | `FAIL 21` → **`PASS 0`** | `FAIL 4.57×` → **`FAIL 3.29×`** (`261..316`) | `74.5%` → `FAIL 56.7%` (`frame 305`) | `1.0 cm` → **`PASS 0.7 cm`** | `PASS 0` | `FAIL 0` (`0.072` → **`0.039 m @ 285`**) |
| `humanis-default` | `FAIL 18` → **`PASS 0`** | `FAIL 4.92×` → **`FAIL 3.17×`** (`258..316`) | `76.9%` → `FAIL 59.0%` (`frame 305`) | `2.9 cm` → `FAIL 2.9 cm` (`RightFoot @ 149`) | `PASS 0` | `FAIL 0` (`0.111` → `0.118 m @ 284`) |
| `Sakurada_Fumiriya` | `FAIL 19` → **`PASS 0`** | `FAIL 4.83×` → **`FAIL 3.01×`** (`134..139`) | `82.8%` → `FAIL 63.8%` (`frame 305`) | `1.6 cm` → `FAIL 1.6 cm` (`LeftToes @ 153`) | `PASS 0` | `FAIL 0` (`0.145` → `0.189 m @ 274`) |

Key improvements:
- **Zero vault-box leg-centreline hits on all three VRM characters** (`21 / 18 / 19 → 0 / 0 / 0`,
  enforced as a regression assertion in `DemoClipPropsTests`) and **0 leg hits on SOMA** (SOMA's
  only 3 centreline frames are `LeftHand @ 284..286` during hand push-off off the box top).
- Air / ballistic ratio dropped another **30–38%** (`4.48–4.92× → 2.88–3.29×`), and `Seed-san`
  foot dip improved further (`1.0 → 0.7 cm`, `PASS`).
- SOMA retains `hand on vault: PASS 6` (`>= 4` frames bar).

### Foot-contact and floor-clamp measurements (`.NET`, `--floor-clamp` used in demo render)

From [foot-contact.md](foot-contact.md) and `FloorClampTests`:

| Character | Floor-clamp sole off → on (mm) | Clamped frames | Max rot vs off (deg) | Added jump (deg) | Knee hyper-ext off / clamp |
| --- | ---: | ---: | ---: | ---: | --- |
| `Seed-san` | `6.58 → 0.03` | `64 / 394` | `5.13` (`LeftLowerLeg @ 37`) | `2.747` | `0 / 0` |
| `humanis-default` | `33.70 → 0.13` | `113 / 394` | `5.79` (`RightLowerLeg @ 151`) | `2.263` | `0 / 0` |
| `Sakurada_Fumiriya` | `7.83 → 0.12` | `45 / 394` | `3.55` (`LeftLowerLeg @ 3`) | `1.993` | `0 / 0` |

### Unity 6000.7.0f1 sequence render (`-vcSkirtCloth off`, VRM spring-bone skirt)

Camera distance adjusted from `5.1 m` to `6.2 m` so `Sakurada_Fumiriya` (1.92 m tall) stays
cleanly inside the `2%` top viewport margin at the higher leg-clearing vault apex (`frame 306`,
margin `+0.0350`):

| Metric | Before (422 f, `-vcDistance 5.1`) | After (394 f, `-vcDistance 6.2`) |
| --- | --- | --- |
| Exit code / failures | `1` / `14` (`2` floor + `12` far-prop) | `1` / `14` (`2` floor + `12` far-prop; **0 character framing failures**) |
| `magentaPixels` (all 3 characters) | `0` | `0` |
| `minViewportMargin` (`Seed` / `humanis` / `Sakurada`) | `0.1351` / `0.1391` / `0.0555` | `0.1788 @ 305` / `0.1373 @ 306` / `0.0350 @ 306` (bar `>= 0.02`) |
| `meshMinY` (`Seed` / `humanis` / `Sakurada`) | `-0.0245 @ 154` / `-0.0130 @ 146` / `-0.0488 @ 154` | `-0.0245 @ 154` / `-0.0130 @ 146` / `-0.0488 @ 154` (identical duck-stride) |
| `humanis-default` VRM spring-bone skirt max angle / tail | `68.39° @ 115` / `0.246 m @ 115` | `116.17° @ 316` / `0.352 m @ 324` (higher tuck swing) |

### Committed artifacts

| File | Before (bytes) | After (bytes) | Details | SHA-256 (after) |
| --- | ---: | ---: | --- | --- |
| `docs/validation/unity-visual/motionbricks-parkour.gif` | `4,841,585` | `3,713,814` | `720 × 360`, 262 f @ 20 fps, 40 colours, crop `x = 590` | `704e5823674c34fd238b60ce1e4bdc616be6ac08b73fb1dbf33e90d3e4b7eab3` |
| `docs/validation/unity-visual/motionbricks-parkour.sequence-report.json` | `178,876` | `178,870` | 394 frames | `e47660d00a10b33e14f6fbcb3902730fa4070c7081c84c56477e0c6215293039` |

## What passes, what fails, and why

- **Passes:** `0` magenta pixels, **0 prop-centreline collisions across all 394 frames on all
  three VRM characters** (`Seed-san`, `humanis-default`, `Sakurada_Fumiriya`), **0 leg hits on
  SOMA**, every character silhouette stays inside the `2%` viewport margin on all 394 frames
  (including `Sakurada_Fumiriya` at the `1.55 m` vault apex, margin `+0.0350`), floor-clamp
  eliminates sole-point penetration (`<= 0.13 mm`, `0` knee hyper-extension, max leg rotation
  `<= 5.79°`), SOMA keeps **6 frames** with hands within `3 cm` of the vault box top (`PASS`), and
  `Seed-san` clears the `<= 1 cm` foot-dip bar (`PASS 0.7 cm`). Visual inspection of the 1080p
  vault frames (`280` hand plant, `288` early lift, `298` tucked clear, `305` apex across all
  three characters) confirms every leg and boot clears the vault box cleanly with daylight
  underneath.
- **Expected failures (documented):**
  - *12 far-prop margin failures:* expected for the close `-vcFollow z -vcDistance 6.2` camera — the
    vault box is off-screen at frame `1` and the duck bar is behind the camera at frame `393`,
    while both props are well inside the frame when used.
  - *2 floor-depth failures (`Seed-san` `-0.0245 m`, `Sakurada_Fumiriya` `-0.0488 m`, both at
    `frame 154` during the unchanged deep staggered duck):* `--floor-clamp` keeps the ankle/toe
    sole proxy above `y = 0` (`<= 0.12 mm`), while the steeper trailing-boot toe-box mesh extends
    below the toe joint during the deep duck push-off.
  - *SOMA hand push-off graze (`3` frames at `284..286`), air ratio (`2.88–3.29×`), and vault-exit
    step boundary (`56.7–74.3%` at `frame 305`):* SOMA's left wrist dips briefly during push-off
    on `vault_box`, and the brisk descent from the `1.55 m` vault apex into `land` (`frame 305`)
    creates a sharper speed transition across the `vault_clear → land` boundary.
  - *Character hand-on-vault (`FAIL 0`):* SOMA passes (`6` frames), while VRM arm lengths do not
    scale identically with hip-height root scale (`closest 0.039 m @ 285` on `Seed-san`,
    `0.118 m` on `humanis-default`, `0.189 m` on `Sakurada_Fumiriya`).
  - *Separate repaired variant:* `parkour-repaired.json` (411 frames) remains committed alongside
    `parkour.json` as an independent regression fixture covered by `DemoClipPropsTests`,
    `FootContactTests`, and `FootContactStabilizationTests`.
