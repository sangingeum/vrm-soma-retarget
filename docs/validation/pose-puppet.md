# Pose puppet demo validation (`pose_puppet`)

<!--
doc-type: record
owner: maintainers
last-verified: 2026-12-31
related-code: tools/motionbricks-demo/generate.py, tools/visual-clip-generator/demo-clips/pose_puppet.json, docs/validation/unity-visual/motionbricks-pose-puppet.sequence-report.json
-->

Per-demo validation record for the `pose_puppet` MotionBricks SOMA demo clip (365 frames,
12.17 s at 30 fps, 8 chained generations): stand, gather through knees-up into an asymmetric
grounded floor sit, prop back through a half-recline into a relaxed supine lie, recover through
recline and floor sit, gather through knees-up, and rise into a crane one-leg balance pose.
Retargeted onto the three demo characters (`Seed-san`, `humanis-default`, `Sakurada_Fumiriya`)
with `--floor-clamp --soma77` and rendered in Unity 6000.7.0f1 with UniVRM 0.131.4
(`-vcSkirtCloth obi` on `humanis-default`).

![Pose puppet demo three-up GIF](unity-visual/motionbricks-pose-puppet.gif)

## Authored pose intent (2026-12-31 re-authoring)

Re-authored in [`tools/motionbricks-demo/generate.py`](../../tools/motionbricks-demo/generate.py)
for grounded, readable floor transitions and zero Obi arm/skirt snags across the full sit → lie →
recover → balance arc:

- **Grounded pelvis and heels (`knees_up`, `sit_floor`, `recline` at `y = -0.840 m`, hips
  `0.173 m`):** eliminates the deep floating/sinking mismatch of the prior clip while keeping the
  feet near `y = 0` during the knees-up gather and floor sit.
- **Asymmetric relaxed floor sit (`sit_floor`):** slightly splayed legs (`12°/10°`), mild torso
  yaw (`+5°`) with counter-turned head (`-4°`), left hand bracing cleanly behind/beside the hip
  (`down=62°, swing=+18°`) and right arm held open and clear of the right thigh/skirt hem
  (`down=54°, swing=-16°, forearm=22°`).
- **Engaged half-recline (`recline`) and relaxed supine lie (`lying` at `y = -0.870 m`):** head
  and neck pitch forward during the propped recline (`neck=16°, head=14°`) before settling flat
  with relaxed arms (`down=56°/52°`) and softly splayed knees (`8°/5°`).
- **Expressive crane one-leg balance (`one_leg`):** grounded left stance, high turned-out right
  knee (`hip=78°, knee=104°, splay=14°`), torso counter-yaw (`-6°`, `head_yaw=+7°`), and wide
  asymmetric balance arms (`down=28°/34°`) that clear the hips cleanly while rising out of
  `to_knees_up` (`early=20` for smooth continuous transition velocity).

## Generation, retarget, and render parameters

| Parameter | Value |
| --- | --- |
| ONNX model | `NVlabs/motionbricks` `mmm_v6_soma_fp32.onnx` (tag `v0.2.0`), SHA-256 `856419dc72aeb14e591eebf4dd0ea05734a2506ddb00bcd39dd6dac2ad60f4fb` |
| Generation command | `uv run --with onnxruntime --with numpy python tools/motionbricks-demo/generate.py --model <path-to-onnx> --clip pose_puppet --out tools/visual-clip-generator/demo-clips` |
| Source clip SHA-256 (`pose_puppet.json`) | `665e472f26e5ee14a730cf80e330596ca769c14c8c11a9b5f11d34d17938b67a` (365 frames, 12.17 s) |
| Retarget export command | `dotnet run --project tools/visual-clip-generator -c Release -- --clip tools/visual-clip-generator/demo-clips/pose_puppet.json --out <out> --floor-clamp --soma77` |
| Unity sequence render | `Sequence.Run -vcFollow xz -vcDirection 0.80,0.10,0.60 -vcDistance 5.6 -vcStripes off -vcSpringBones on -vcSpringGravity 0.3 -vcSkirtCloth obi -job-worker-count 1` |
| Crop and encoding | Three-up crop `720×1080` at `x = 699` (union silhouette `735.1–1383.0 px`, width `647.9 px`), 365 source frames → `243` encoded frames at 20 fps, `960 × 480`, 48 colours |

### Step schedule (8 chained generations, 365 frames)

| # | Step | Target | Early | Tokens | Valid | Capture frame |
| ---: | --- | --- | ---: | ---: | ---: | ---: |
| 1 | `to_knees` | `knees_up` (1 pose, stop) | `16` | `16` | `58` | `41` |
| 2 | `sit_floor` | `sit_floor` (1 pose, stop) | `0` | `16` | `58` | `98` |
| 3 | `to_recline` | 4-pose window anchored at `recline` (velocity toward `lying`) | `10` | `16` | `58` | `145` |
| 4 | `lying` | `lying` (1 pose, stop) | `0` | `16` | `58` | `202` |
| 5 | `to_recover` | 4-pose window anchored at `recline` (velocity toward `sit_floor`) | `10` | `16` | `58` | `249` |
| 6 | `sit_floor_up` | `sit_floor` (1 pose, stop) | `0` | `16` | `58` | `306` |
| 7 | `to_knees_up` | `knees_up` (1 pose, stop) | `20` | `10` | `34` | `319` |
| 8 | `one_leg` | `one_leg` (1 pose, stop) | `0` | `13` | `46` | `364` |

## Before / after measurements

### Geometric clip checks (`tools/demo-clip-checks`)

| Subject | Centreline (`0` f) | Air / ballistic (`<= 1.2×`) | Step boundary (`>= 75%`) | Foot dip (`<= 1 cm`) | Hips early (`0` f) |
| --- | --- | --- | --- | --- | --- |
| `SOMA` | `PASS 0` | `FAIL 11.66×` (`1.10 s`) → **`FAIL 6.83×`** (`0.53 s`, `194..209`) | `96.2%` → **`PASS 81.3%`** | `11.0 cm` → `FAIL 11.6 cm` (`LeftFoot @ 335`) | `PASS 0` |
| `Seed-san` | `PASS 0` | `FAIL 12.18×` (`1.07 s`) → `FAIL Infinity×` (`0.033 s`, 1 f `@ 206`) | `96.7%` → **`PASS 87.6%`** | `7.3 cm` → **`FAIL 7.2 cm`** (`RightFoot @ 70`) | `PASS 0` |
| `humanis-default` | `PASS 0` | `PASS none` → **`PASS none`** | `95.6%` → **`PASS 82.9%`** | `17.3 cm` → `FAIL 17.9 cm` (`RightFoot @ 71`) | `PASS 0` |
| `Sakurada_Fumiriya` | `PASS 0` | `FAIL 10.71×` (`0.30 s`) → **`PASS none`** | `93.4%` → **`PASS 80.4%`** | `10.2 cm` → **`FAIL 9.8 cm`** (`RightFoot @ 73`) | `PASS 0` |

Net `demo-clip-checks` change on `pose_puppet`: **+1 passing check** (`13 → 14` pass out of 20
applicable checks). `Sakurada_Fumiriya` air time cleared completely (`FAIL 10.71× → PASS none`),
SOMA air time was cut in half (`1.100 s → 0.533 s`), `Seed-san` air dropped from `32` frames
(`1.067 s`) to a single frame (`0.033 s`), and all four subjects pass `centreline`,
`step boundary`, and `hips early`.

### Floor-clamp pass (`.NET`, `--floor-clamp` used in demo render)

From [foot-contact.md](foot-contact.md) and `FloorClampTests` (stand-up `306–364`, sit-floor
`0–98`, lying `190–215`):

| Character | Sole off → on + clamp (mm) | Clamped frames | Lying ankle min–max / rest (m) | Max rot vs on (deg) | Knee hyper-ext (stand-up / sit-floor) |
| --- | ---: | ---: | --- | ---: | --- |
| `humanis-default` | `187.47 → 0.01` | `328 / 365` | `0.0427–0.1346` / `0.1352` | `11.4` (`LeftLowerLeg @ 359`) | **`0 / 0`** |
| `Seed-san` | `79.76 → 0.11` | `126 / 365` | `0.0461–0.1261` / `0.0758` | `8.8` (`LeftLowerLeg @ 360`) | **`0 / 0`** |
| `Sakurada_Fumiriya` | `107.50 → 0.30` | `201 / 365` | `0.0585–0.1264` / `0.1213` | `10.6` (`LeftLowerLeg @ 360`) | **`0 / 0`** |

### Unity 6000.7.0f1 sequence render (`-vcSkirtCloth obi` on `humanis-default`)

| Metric | Before (2026-12-30 SOMA-77, 385 f) | After (2026-12-31 re-authored, 365 f) |
| --- | --- | --- |
| Exit code / failures | `1` / `3` floor | `1` / `3` floor (all 3 shallower) |
| `magentaPixels` (all 3 characters) | `0` | `0` |
| `minViewportMargin` (`Seed` / `humanis` / `Sakurada`) | `0.1318` / `0.1217` / `0.1016` | `0.1252` / `0.1140` / `0.1025` (bar `>= 0.02`) |
| `meshMinY` (`Seed` / `humanis` / `Sakurada`) | `-0.6301 @ 177` / `-0.0808 @ 209` / `-0.0592 @ 207` | **`-0.6143 @ 182`** / **`-0.0555 @ 235`** (`-31%`) / **`-0.0442 @ 211`** (`-25%`) |
| `humanis-default` Obi proxy overlaps (total / `> 1 cm` / `> 2 cm`) | `84` / `0` / `0` | **`22`** (`-74%`) / **`0`** / **`0`** (worst **`0.0029 m @ 34`**) |
| `humanis-default` Obi arm overlaps / longest run / crossings | `25` / `5` / `—` | **`0`** / **`0`** / **`0`** |
| `humanis-default` Obi prop/floor free overlaps (worst) | `745` (`0.0219 m @ 337`) | **`37`** (`-95%`, worst **`0.0042 m @ 90`**) |
| `humanis-default` Obi max edge stretch (`> 1.5×` / `> 2×`) | `12.22×` | **`3.57× @ 24`** (`-71%`, `50` / `13` edges) |
| `humanis-default` body-mesh skin-layer inside (total / both layers) | `388,809` / `368,650` | **`324,428`** (`-17%`) / `312,437` |
| `humanis-default` lying drape frames / lap / floor contact | `108` / `29.73%` / `57.35%` | `94` / `28.20%` / `57.00%` |
| `humanis-default` `hemMaxLiftM` | `+0.0335 m @ 0` | **`+0.0172 m @ 0`** |
| `humanis-default` Obi solve time / `syncStaleReads` | `47.80 ms/f` / `0` | `44.65 ms/f` / `0` (`syncMaxColliderToBoneM 3.33e-8 m`) |

### Committed artifacts

| File | Before (bytes) | After (bytes) | Details | SHA-256 (after) |
| --- | ---: | ---: | --- | --- |
| `docs/validation/unity-visual/motionbricks-pose-puppet.gif` | `4,895,788` | `4,794,124` | `960 × 480`, 243 f @ 20 fps, 48 colours, crop `x = 699` | `b5ce4f5d3921f3c5a2df96f976d0824ecdbe8c9be12cfe4ed74135a57c6b8843` |
| `docs/validation/unity-visual/motionbricks-pose-puppet.sequence-report.json` | `1,146,072` | `1,078,860` | 365 frames | `f3efaa5cb5f488048c8bb843d1812b60211fe2e9f8f9942f379d6fa52350390a` |

## What passes, what fails, and why

- **Passes and improvements:** `0` magenta pixels, `0` stale collider sync reads, all three
  characters comfortably inside the `2%` viewport margin (`>= 0.1025`), `--floor-clamp` holds sole
  depth within `0.30 mm` (`<= 0.50 mm` bar) with `0` knee hyper-extension and max leg rotation
  `<= 11.4°` (`<= 120°` bar) while leaving lying ankles low (`0.043–0.059 m`). On `humanis-default`
  Obi cloth, every cloth-health metric improved sharply over the 2026-12-30 baseline: proxy
  overlaps fell `84 → 22` (`0 > 1 cm`, worst `2.9 mm`), arm/hand overlaps dropped to **`0`** (`0`
  sweep crossings), prop/floor overlaps dropped `745 → 37` (`-95%`), and max edge stretch fell
  `12.22× → 3.57×` (`-71%`). Visual inspection of frames `98` (`sit_floor` #1), `306`
  (`sit_floor` #2), and `364` (`one_leg`) confirms clean skirt drape and zero arm snags.
- **Expected failures (unchanged class):**
  - *3 floor-depth failures during supine lying (`meshMinY` `-0.044` / `-0.055` / `-0.614 m`):*
    `Seed-san`'s rigid dorsal robot arm swings below `y = 0` when lying on its back (`-0.614 m @ 182`),
    and the back-of-head hair / seated pelvis skin meshes extend `4.4–5.5 cm` below `y = 0` on
    `Sakurada_Fumiriya` and `humanis-default` (both shallower than before by `25–31%`).
  - *Unclamped geometric `foot dip` (`7.2–17.9 cm`):* measured by `demo-clip-checks` on the raw
    unclamped SOMA clip; the committed demo render uses `--floor-clamp`, which reduces sole depth
    to `0.01–0.30 mm`.
  - *SOMA / `Seed-san` air during supine lying (`6.83×` over `194..209` / 1 frame `@ 206`):* when
    lying flat on the back, the foot joints rest slightly above the standing rest height threshold
    used by the geometric air detector (`humanis-default` and `Sakurada_Fumiriya` both pass `none`).
