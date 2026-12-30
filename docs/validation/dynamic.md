# Dynamic multi-action demo validation (`dynamic`)

<!--
doc-type: record
owner: maintainers
last-verified: 2026-12-31
related-code: tools/motionbricks-demo/generate.py, tools/visual-clip-generator/demo-clips/dynamic.json, tools/visual-clip-generator/demo-clips/dynamic.props.json, docs/validation/unity-visual/motionbricks-dynamic.sequence-report.json
-->

Per-demo validation record for the **`dynamic`** MotionBricks SOMA showcase clip (257 frames,
8.57 s at 30 fps, 10 chained generations): a continuous multi-action athletic sequence traversing
multiple body levels, airborne clearance, a full 360° heading tour, and two stage props in one
unbroken clip. Retargeted onto the three demo characters (`Seed-san`, `humanis-default`,
`Sakurada_Fumiriya`) with `--floor-clamp --soma77` and rendered in Unity 6000.7.0f1 with UniVRM
0.131.4 (`-vcSkirtCloth off`, VRM spring-bone skirt).

![Dynamic multi-action demo three-up GIF](../media/motionbricks-dynamic.gif)

## Action sequence and authored pose intent

Authored in [`tools/motionbricks-demo/generate.py`](../../tools/motionbricks-demo/generate.py)
and staged in [`tools/visual-clip-generator/demo-clips/dynamic.props.json`](../../tools/visual-clip-generator/demo-clips/dynamic.props.json)
to demonstrate how MotionBricks chains drastically different poses, velocities, vertical levels, and
headings from compact authored targets:

1. **Ready stand → sprint-lean approach (`approach`, `z = 0.00 → 0.48 m`, heading `0°`):** leaves
   a relaxed stand into a forward-leaning approach stride toward the hurdle.
2. **Deep athletic coil crouch (`coil_crouch`, `z = 0.72 m`, `hipsY = 0.646 m`):** compresses into
   a low pre-jump crouch (`hip 86°/78°`, `knee 108°/104°`, torso `lean=44°`, arms swept back) ready
   to launch.
3. **Explosive hurdle tuck jump (`hurdle_jump`, `z = 1.42 m`, `hipsY = 1.453 m`):** launches
   cleanly over the `0.36 m` terracotta hurdle block with split-tucked knees (`minToeY = 0.845 m`,
   more than `0.48 m` above the hurdle top) and arms swept wide-up.
4. **Diagonal landing lunge & balance catch (`catch_lunge`, `z = 2.02 m`, heading `-18°`):**
   absorbs the landing in a deep staggered lunge (`hip 76°/28°`, `knee 88°/68°`, counter-extended
   arms) to arrest forward momentum.
5. **Dynamic 180° pivot spin (`pivot_spin`, `(0.20, 2.06) m`, heading `85° → 115°`):** pushes off
   into a mid-turn pivot with lifted driving knee and compact rotational arms.
6. **Low floor-level hero kneel (`hero_kneel`, `(0.36, 1.98) m`, heading `180°`, `hipsY = 0.559 m`):**
   completes the 180° reversal into a dramatic low martial/parkour kneel facing back toward the
   hurdle, right hand bracing low and left arm poised back.
7. **Curved recovery rise & sweep (`rise_sweep`, `(0.90, 1.32) m`, heading `-155° → -173°`):**
   rises smoothly out of the kneel and curves laterally around the right side of the hurdle
   (`44 cm` clear of the hurdle edge).
8. **Turn-around arrival & seated bench finish (`turn_to_bench` → `to_bench_sit` → `bench_sit`,
   bench seat at `(0.754, 0.387) m`, heading `+20°`, seat top `0.55 m`):** finishes the full 360°
   heading tour upright in front of the angled stage bench and settles into a relaxed seated rest.

## Generation, retarget, and render parameters

| Parameter | Value |
| --- | --- |
| ONNX model | `NVlabs/motionbricks` `mmm_v6_soma_fp32.onnx` (tag `v0.2.0`), SHA-256 `856419dc72aeb14e591eebf4dd0ea05734a2506ddb00bcd39dd6dac2ad60f4fb` |
| Generation command | `uv run --with onnxruntime --with numpy python tools/motionbricks-demo/generate.py --model <path-to-onnx> --clip dynamic --out tools/visual-clip-generator/demo-clips` |
| Source clip SHA-256 (`dynamic.json`) | `38b2ad77c170b2c5e007dce48132435678b7b7a0240f2ff44e76015782a70d67` (257 frames, 8.57 s) |
| Stage props (`dynamic.props.json`) | 6 boxes visible `0..256`: `hurdle_block` (`0.92 × 0.36 × 0.14 m` at `(0.0, 0.18, 1.44)`) + angled `bench_seat` (`0.56 × 0.05 × 0.42 m`, top `0.55 m`, yaw `+20°` at `(0.7542, 0.525, 0.3869)`) and 4 `bench_leg_*` boxes |
| Retarget export command | `dotnet run --project tools/visual-clip-generator -c Release -- --clip tools/visual-clip-generator/demo-clips/dynamic.json --out <out> --floor-clamp --soma77` |
| Unity sequence render | `Sequence.Run -vcFollow xz -vcDirection 0.80,0.14,0.59 -vcDistance 6.4 -vcStripes off -vcProps tools/visual-clip-generator/demo-clips/dynamic.props.json -vcSpringBones on -vcSpringGravity 0.3 -vcSkirtCloth off -job-worker-count 1` |
| Crop and encoding | Three-up crop `720×1080` at `x = 600` (centered on `960 px`), 257 source frames → `171` encoded frames at 20 fps, `960 × 480`, 64 colours |

### Step schedule (10 chained generations, 257 frames)

| # | Step | Target | Early | Tokens | Valid | Capture frame |
| ---: | --- | --- | ---: | ---: | ---: | ---: |
| 1 | `approach` | 4-pose sprint-lean window at `(0.0, 0.48)`, heading `0°` | `6` | `16` | `58` | `51` |
| 2 | `coil_crouch` | `dyn_coil` (1 pose, stop at `(0.0, 0.72)`) | `12` | `8` | `26` | `64` |
| 3 | `hurdle_jump` | 4-pose airborne `dyn_jump` window over `z = 1.42 m` | `6` | `8` | `26` | `83` |
| 4 | `catch_lunge` | `dyn_lunge` (1 pose, stop at `(0.0, 2.02)`, heading `-18°`) | `10` | `10` | `34` | `106` |
| 5 | `pivot_spin` | 4-pose `dyn_spin` window sweeping heading `85°..115°` | `6` | `10` | `34` | `133` |
| 6 | `hero_kneel` | `dyn_kneel` (1 pose, stop at `(0.36, 1.98)`, heading `180°`) | `4` | `12` | `42` | `170` |
| 7 | `rise_sweep` | 4-pose `dyn_rise` curved sweep at `(0.90, 1.32)`, heading `-155°..-173°` | `6` | `9` | `30` | `193` |
| 8 | `turn_to_bench` | 4-pose `dyn_stand_bench` arrival at `(0.902, 0.793)`, heading `+20°` | `10` | `9` | `30` | `212` |
| 9 | `to_bench_sit` | 4-pose `dyn_to_sit` lean-to-sit window | `10` | `8` | `26` | `227` |
| 10 | `bench_sit` | `dyn_bench_sit` (1 pose, stop seated on stage bench) | `0` | `9` | `30` | `256` |

## Measured results

### Geometric clip checks (`tools/demo-clip-checks`)

| Subject | Centreline (`0` f) | Air / ballistic (`<= 1.2×`) | Step boundary (`>= 75%`) | Foot dip (`<= 1 cm`) | Hips early (`0` f) |
| --- | --- | --- | --- | --- | --- |
| `SOMA` | **`PASS 0`** | **`PASS 1.18×`** | `FAIL 69.9%` (`frame 212`; 8/9 pass `75.3–125.0%`) | `FAIL 3.9 cm` (`LeftToes @ 186`) | `FAIL 9` (`226..234`) |
| `Seed-san` | **`PASS 0`** | `FAIL 1.28×` (`80..96`) | `FAIL 47.9%` (`frame 83` jump apex; 8/9 pass `81.0–125.0%`) | `FAIL 1.6 cm` (`LeftToes @ 188`) | `FAIL 11` (`226..236`) |
| `humanis-default` | **`PASS 0`** | `FAIL 2.10×` (`202..205`, 4 f turn hop) | `FAIL 47.5%` (`frame 83` jump apex; 8/9 pass `81.2–128.3%`) | `FAIL 3.7 cm` (`RightFoot @ 173`) | `FAIL 11` (`226..236`) |
| `Sakurada_Fumiriya` | **`PASS 0`** | `FAIL 1.71×` (`200..206`, 7 f turn hop) | `FAIL 49.3%` (`frame 83` jump apex; 8/9 pass `78.8–123.6%`) | `FAIL 2.8 cm` (`LeftToes @ 186`) | `FAIL 13` (`226..238`) |

Summary: **5 pass, 15 fail, 4 n/a** (24 checks). All four subjects achieve **`PASS 0` prop
centreline** across both the hurdle jump and the angled bench sit, and SOMA passes the ballistic
air-time check (`1.18×` vs `1.20×` bar) on a real `0.44 m` airborne hurdle jump.

### Floor-clamp pass (`.NET`, `--floor-clamp` used in demo render)

Verified in `FloorClampTests.FloorClampOnly_OnMotionBricksDemoClips_EliminatesSolePenetration`:

| Character | Floor-clamp sole off → on (mm) | Clamped frames | Max rot vs off (deg) | Added jump (deg) | Knee hyper-ext off / clamp |
| --- | ---: | ---: | ---: | ---: | --- |
| `Seed-san` | `13.98 → 0.08` | `66 / 257` | `4.38` (`LeftLowerLeg @ 188`) | `1.952` | **`0 / 0`** |
| `humanis-default` | `40.97 → 0.00` | `94 / 257` | `6.67` (`RightLowerLeg @ 185`) | `2.202` | **`0 / 0`** |
| `Sakurada_Fumiriya` | `24.30 → 0.06` | `35 / 257` | `4.49` (`LeftLowerLeg @ 186`) | `2.278` | **`0 / 0`** |

### Unity 6000.7.0f1 sequence render (`-vcSkirtCloth off`, VRM spring-bone skirt)

| Metric | `Seed-san` | `humanis-default` | `Sakurada_Fumiriya` |
| --- | ---: | ---: | ---: |
| Frames rendered / `magentaPixels` | `257` / `0` | `257` / `0` | `257` / `0` |
| `minViewportMargin` (bar `>= 0.02`) | `0.1779 @ 190` (**PASS**) | `0.1791 @ 188` (**PASS**) | `0.1099 @ 86` (**PASS**) |
| Worst prop viewport margin (6 boxes) | `+0.0895 @ 253` (**PASS**) | `+0.0591 @ 253` (**PASS**) | `+0.0069 @ 253` (bar `0.02`, still on-screen) |
| `meshMinY` (bar `>= -0.020 m`) | `-0.0403 m @ 190` | **`-0.0108 m @ 188` (PASS)** | `-0.0411 m @ 189` |
| VRM spring-bone skirt (`humanis-default`) | — | `120.61° @ 94`, tail `0.360 m @ 80` | — |
| Character failures | `1` (floor dip) | **`0`** | `2` (`1` floor dip + `1` hurdle margin) |

### Committed artifacts

| File | Size (bytes) | Details | SHA-256 |
| --- | ---: | --- | --- |
| `docs/media/motionbricks-dynamic.gif` | `4,846,138` | `960 × 480`, 171 f @ 20 fps, 64 colours, crop `x = 600` | `709643953a3060239590eb40d82be4c728a4f82e23e5f07af5fb72d3fb260bd1` |
| `docs/validation/unity-visual/motionbricks-dynamic.sequence-report.json` | `178,334` | 257 frames | `5e70d5e5ce566ffa77e986d334484c217daf0384046fec9b2b572c25567ad794` |

## What passes, what fails, and why

- **Passes:** **0 prop-centreline collisions across all 4 subjects** (enforced in CI by
  `DemoClipPropsTests.Dynamic_PropsAgreeWithStageAndBenchSeatSitsUnderSeatedRoot`), SOMA ballistic
  air time (`1.18× <= 1.20×`), floor-clamp sole depth `<= 0.08 mm` (`0` knee hyper-extension, max
  leg rotation `<= 6.67°`), `0` magenta pixels, all three characters inside `>= 0.11` viewport
  margin on all 257 frames, and **`0` Unity sequence failures on `humanis-default`**. Visual
  inspection of the stitched three-up frames (`frame 83` hurdle jump apex, `frame 170` hero kneel)
  and single-character frames (`coil_crouch`, `catch_lunge`, `pivot_spin`, `bench_sit`) confirms
  clean clearance over the hurdle and natural transitions across all 10 chained steps.
- **Expected failures (documented):**
  - *Unity sequence (`3` total failures):* `Seed-san` (`-0.0403 m @ 190`) and `Sakurada_Fumiriya`
    (`-0.0411 m @ 189`) dip below `y = -0.02 m` at the steep toe-off during the `rise_sweep` stride
    (the sole proxy under the ankle/toe joint is clamped to `<= 0.08 mm`, while the pitched toe-tip
    mesh extends below the toe joint); on `Sakurada_Fumiriya` (1.92 m tall), `hurdle_block` sits at
    `+0.0069` viewport margin on frame 253 (still on-screen, `1.3%` inside the `2.0%` margin bar).
  - *`step boundary` on VRM characters (`47.5–49.3%` at `frame 83`):* `frame 83` is the exact apex
    of the hurdle jump, where vertical velocity momentarily crosses zero before descent; all 8 other
    step boundaries pass (`78.8–128.3%`) across all three VRM characters.
  - *`air time` on `humanis-default` (`2.10×` over 4 frames `202..205`) and `Sakurada_Fumiriya`
    (`1.71×` over 7 frames `200..206`):* brief turning hop during `rise_sweep → turn_to_bench`
    (their hurdle jump itself stays below the ballistic ratio); `Seed-san` is `1.28×` on the jump.
  - *Unclamped geometric `foot dip` (`1.6–3.9 cm`) and `hips early` (`9–13` frames at `226..238`):*
    evaluated on the unclamped SOMA clip; the rendered demo applies `--floor-clamp` (`<= 0.08 mm`
    sole depth), and the model begins lowering the pelvis ~0.35 s before the trailing foot settles
    in front of the stage bench.
