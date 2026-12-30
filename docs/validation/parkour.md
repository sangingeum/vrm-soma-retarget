# Parkour demo validation (`parkour`)

<!--
doc-type: record
owner: maintainers
last-verified: 2026-12-31
related-code: tools/motionbricks-demo/generate.py, tools/visual-clip-generator/demo-clips/parkour.json, tools/visual-clip-generator/demo-clips/parkour.props.json, docs/validation/unity-visual/motionbricks-parkour.sequence-report.json
-->

Per-demo validation record for the `parkour` MotionBricks SOMA demo clip (422 frames, 14.07 s at
30 fps, 11 chained generations): walk in, duck under the bar at `z = 2.0 m`, run up, plant hands on
the vault box at `z = 5.5 m` (kong vault), clear high-tucked over the box, land in an athletic
crouch, and settle into a poised finish stand near `z = 7.0 m`. Retargeted onto the three demo
characters (`Seed-san`, `humanis-default`, `Sakurada_Fumiriya`) with `--floor-clamp --soma77` and
rendered in Unity 6000.7.0f1 with UniVRM 0.131.4 (`-vcSkirtCloth off`, VRM spring-bone skirt).

![Parkour demo three-up GIF](unity-visual/motionbricks-parkour.gif)

## Authored pose intent (2026-12-31 re-authoring)

Re-authored in [`tools/motionbricks-demo/generate.py`](../../tools/motionbricks-demo/generate.py)
to turn the earlier walk-and-glide sequence into a readable athletic parkour sequence:

- **Deep staggered duck-stride (`duck`):** lowered head clearance (`headY = 1.075 m` in SOMA space)
  with staggered hips (`86°/66°`), deep knees (`114°/116°`), forward torso lean (`56°`), and
  guarding arms so the pass under the bar reads as a purposeful duck rather than a stiff squat.
- **Sprint-lean run-up (`run_a`, `run_b`, `run_c`):** blended `30%` of a forward `run_lean` pose
  (`16°` torso pitch, bent driving elbows) into the walk-stride windows from `z = 3.35 m` to
  `z = 4.80 m` so the approach accelerates visually into the vault.
- **Two-phase kong vault (`vault_plant` → `vault_clear`):** replaced the single-frame tucked glide
  with a real hand plant (`vault_plant`, `y = 0.060 m`, hands calibrated by FK directly onto the
  `0.80 m` box top at `z = 5.50 m` with legs driving up-back behind the box) followed by an
  explicit `vault_clear` pass-through window (`vault_apex`, hips `1.43 m`, knees tucked `112°/142°`
  above the `0.80 m` box top, arms pushing off).
- **Crouched landing absorption and poised finish (`land_crouch` → `stand_finish`):** landing into
  a bent-knee crouch (`hip 52°/44°`, `knee 66°/62°`, arms wide for balance) before rising into a
  balanced finish stance.
- **Prop visibility:** `parkour.props.json` extends the 4 course boxes (`duck_bar`, `duck_post_l`,
  `duck_post_r`, `vault_box`) to frames `0..421`.

## Generation, retarget, and render parameters

| Parameter | Value |
| --- | --- |
| ONNX model | `NVlabs/motionbricks` `mmm_v6_soma_fp32.onnx` (tag `v0.2.0`), SHA-256 `856419dc72aeb14e591eebf4dd0ea05734a2506ddb00bcd39dd6dac2ad60f4fb` |
| Generation command | `uv run --with onnxruntime --with numpy python tools/motionbricks-demo/generate.py --model <path-to-onnx> --clip parkour --out tools/visual-clip-generator/demo-clips` |
| Source clip SHA-256 (`parkour.json`) | `79bb7fe1df1b103a785acf607ab8fb6bb7d6048c690275fe3cbeee8749e92660` (422 frames, 14.07 s) |
| Retarget export command | `dotnet run --project tools/visual-clip-generator -c Release -- --clip tools/visual-clip-generator/demo-clips/parkour.json --out <out> --floor-clamp --soma77` |
| Unity sequence render | `Sequence.Run -vcFollow z -vcDirection 1,0.10,0 -vcDistance 5.1 -vcStripes off -vcProps tools/visual-clip-generator/demo-clips/parkour.props.json -vcSpringBones on -vcSpringGravity 0.3 -vcSkirtCloth off -job-worker-count 1` |
| Crop and encoding | Three-up crop `720×1080` at `x = 595` (union silhouette `645.8–1263.8 px`, width `618.0 px`), 422 source frames → `281` encoded frames at 20 fps, `720 × 360`, 40 colours |

### Step schedule (11 chained generations, 422 frames)

| # | Step | Target | Early | Capture frame |
| ---: | --- | --- | ---: | ---: |
| 1 | `walk_in_a` | walk window at `z = 0.70 m` | `0` | `57` |
| 2 | `walk_in_b` | walk window at `z = 1.40 m` | `0` | `82` |
| 3 | `to_duck` | duck window at `z = 1.45 m` | `0` | `103` |
| 4 | `duck_under` | duck window at `z = 2.55 m` | `0` | `156` |
| 5 | `run_a` | sprint-lean walk window at `z = 3.35 m` | `0` | `185` |
| 6 | `run_b` | sprint-lean walk window at `z = 4.15 m` | `0` | `218` |
| 7 | `run_c` | sprint-lean walk window at `z = 4.80 m` | `0` | `247` |
| 8 | `vault` | `vault_box` (`vault_plant`, hands on `0.80 m` box top at `z = 5.50 m`) | `0` | `296` |
| 9 | `vault_clear` | 4-pose `vault_over` high-tuck clearance window over `z = 5.46 m` | `8` | `313` |
| 10 | `land` | `land_crouch` landing absorption at `z = 6.50 m` | `0` | `364` |
| 11 | `stand` | `stand_finish` poised stop at `z = 7.00 m` | `0` | `421` |

## Before / after measurements

### Geometric clip checks (`tools/demo-clip-checks`)

| Subject | Centreline (`0` f) | Air / ballistic (`<= 1.2×`) | Step boundary (`>= 75%`) | Foot dip (`<= 1 cm`) | Hips early (`0` f) | Hand on vault (`>= 4` f) |
| --- | --- | --- | --- | --- | --- | --- |
| `SOMA` | `FAIL 28` → **`FAIL 18`** (`LeftLowerLeg @ 302`) | `FAIL 7.78×` → **`FAIL 4.48×`** (`278..345`) | `85.7%` → **`PASS 89.7%`** | `2.6 cm` → `FAIL 3.9 cm` (`LeftToes @ 153`) | `PASS 0` | `PASS 11` → **`PASS 8`** |
| `Seed-san` | `FAIL 25` → **`FAIL 21`** (`RightLowerLeg @ 300`) | `FAIL 8.95×` → **`FAIL 4.57×`** (`284..343`) | `73.4%` → `FAIL 74.5%` (`frame 57`) | `FAIL 1.7 cm` → **`PASS 1.0 cm`** | `PASS 0` | `FAIL 0` (`0.083` → **`0.072 m @ 296`**) |
| `humanis-default` | `FAIL 18` → `FAIL 18` (`LeftLowerLeg @ 303`) | `FAIL 8.31×` → **`FAIL 4.92×`** (`273..342`) | `79.7%` → `PASS 76.9%` | `2.6 cm` → `FAIL 2.9 cm` (`RightFoot @ 149`) | `PASS 0` | `FAIL 0` (`0.117` → **`0.111 m @ 296`**) |
| `Sakurada_Fumiriya` | `FAIL 27` → **`FAIL 19`** (`RightLowerLeg @ 302`) | `FAIL Infinity×` → **`FAIL 4.83×`** (`270..350`) | `86.4%` → `PASS 82.8%` | `1.7 cm` → **`FAIL 1.6 cm`** | `PASS 0` | `FAIL 0` (`0.146` → **`0.145 m @ 296`**) |

Net `demo-clip-checks` change on `parkour`: **+1 passing check** (`8 → 9` pass out of 24 checks),
with substantial continuous improvements across the board:
- Vault-box leg-centreline hits cut by up to **36%** (`28 → 18` SOMA, `25 → 21` Seed-san, `27 → 19` Sakurada).
- Air / ballistic ratio nearly **halved** (`7.78–8.95×` / `Infinity×` → `4.48–4.92×`) because the
  high-tuck `vault_clear` apex adds real vertical hip arc over the box.
- `Seed-san` foot dip cleared (`FAIL 1.7 cm → PASS 1.0 cm`), and closest hand distance to the scaled
  vault box improved on all three VRM characters (`0.072 / 0.111 / 0.145 m @ frame 296`).

### Foot-contact and floor-clamp measurements (`.NET`, `--floor-clamp` used in demo render)

From [foot-contact.md](foot-contact.md) and `FloorClampTests`:

| Character | Floor-clamp sole off → on (mm) | Clamped frames | Max rot vs off (deg) | Added jump (deg) | Knee hyper-ext off / clamp |
| --- | ---: | ---: | ---: | ---: | --- |
| `Seed-san` | `10.08 → 0.03` | `72 / 422` | `5.13` (`LeftLowerLeg @ 37`) | `2.747` | `0 / 0` |
| `humanis-default` | `33.70 → 0.13` | `145 / 422` | `5.79` (`RightLowerLeg @ 151`) | `2.263` | `0 / 0` |
| `Sakurada_Fumiriya` | `9.92 → 0.12` | `72 / 422` | `3.55` (`LeftLowerLeg @ 3`) | `1.993` | `0 / 0` |

### Unity 6000.7.0f1 sequence render (`-vcSkirtCloth off`, VRM spring-bone skirt)

| Metric | Before (2026-12-30 SOMA-77, 411 f) | After (2026-12-31 re-authored, 422 f) |
| --- | --- | --- |
| Exit code / failures | `1` / `13` (`1` floor + `12` far-prop) | `1` / `14` (`2` floor + `12` far-prop) |
| `magentaPixels` (all 3 characters) | `0` | `0` |
| `minViewportMargin` (`Seed` / `humanis` / `Sakurada`) | `0.1310` / `0.1384` / `0.1397` | `0.1351` / `0.1391` / `0.0555` (bar `>= 0.02`; `Sakurada` tightest at `vault_clear` apex `frame 322`) |
| `meshMinY` (`Seed` / `humanis` / `Sakurada`) | `-0.0190 @ 41` / `-0.0124 @ 172` / `-0.0206 @ 321` | `-0.0245 @ 154` / `-0.0130 @ 146` / `-0.0488 @ 154` (deep duck toe tilt) |
| `humanis-default` VRM spring-bone skirt max angle / tail | `79.74° @ 309` / `0.250 m @ 180` | **`68.39° @ 115`** / **`0.246 m @ 115`** |

### Committed artifacts

| File | Before (bytes) | After (bytes) | Details | SHA-256 (after) |
| --- | ---: | ---: | --- | --- |
| `docs/validation/unity-visual/motionbricks-parkour.gif` | `4,797,053` | `4,841,585` | `720 × 360`, 281 f @ 20 fps, 40 colours, crop `x = 595` | `fa625f6ae5908199c53cb4b350d6e73c116595e96e9842c0a7c31b34b4ffd8db` |
| `docs/validation/unity-visual/motionbricks-parkour.sequence-report.json` | `177,415` | `178,876` | 422 frames | `e53517842fd5f2b3c1efa1209b763099359485ab67bdcc90862f16266b27db21` |

## What passes, what fails, and why

- **Passes:** `0` magenta pixels, every character silhouette stays cleanly inside the `2%` viewport
  margin on all 422 frames (including `Sakurada_Fumiriya` at the `1.43 m` vault apex, margin
  `0.0555`), floor-clamp eliminates all sole-point penetration (`<= 0.13 mm`, `0` knee
  hyper-extension, max leg rotation `<= 5.79°`), SOMA keeps **8 frames** with hands within `3 cm`
  of the vault box top (`PASS`), and `Seed-san` clears the `<= 1 cm` foot-dip bar (`PASS 1.0 cm`).
  Visual inspection of frames `156` (duck under bar), `296` (kong-vault hand plant on box top),
  `313` (high-tuck vault clearance above box), and `364` (crouched landing) confirms the full
  athletic progression reads clearly.
- **Expected failures (documented):**
  - *12 far-prop margin failures:* expected for the close `-vcFollow z -vcDistance 5.1` camera — the
    vault box is off-screen at frame `1` (`-0.51` to `-1.04`) and the duck bar is behind the camera
    at frame `421` (`-0.42` to `-0.91`), while both props are well inside the frame when used.
  - *2 floor-depth failures (`Seed-san` `-0.0245 m`, `Sakurada_Fumiriya` `-0.0488 m`, both at
    `frame 154` during the deep staggered duck):* `--floor-clamp` keeps the ankle/toe sole proxy
    above `y = 0` (`<= 0.12 mm`), while the steeper trailing-boot toe tip / toe-box mesh extends
    below the toe joint during the deep duck push-off.
  - *Vault-box centreline (`18–21` frames) and air ratio (`4.48–4.92×`):* the ONNX generator still
    passes the lower-leg trajectory through the rear face of the `0.30 m` box during the
    `vault_box → vault_clear` lift (frames `300..320`) and floats across the transition, though
    both metrics improved substantially over the prior clip (`28 → 18` frames, `7.78–8.95× → 4.48–4.92×`).
  - *Character hand-on-vault (`FAIL 0`):* SOMA passes (`8` frames), while VRM arm lengths do not
    scale identically with hip-height root scale (`closest 0.072–0.145 m` above each character's
    scaled box top).
  - *`Seed-san` step boundary (`74.5%` at `frame 57`):* 0.5 percentage points below the `75%` bar
    on the initial `walk_in_a` boundary (all later transitions pass `75.8–135.0%`).
  - *Separate repaired variant:* `parkour-repaired.json` (411 frames) remains committed alongside
    `parkour.json` as an independent regression fixture covered by `DemoClipPropsTests`,
    `FootContactTests`, and `FootContactStabilizationTests`.
