# Walk demo validation (`soma_walk_demo`)

<!--
doc-type: record
owner: maintainers
last-verified: 2026-12-31
related-code: tools/visual-clip-generator/DemoClip.cs, tools/visual-clip-generator/source-clip-demo.json, tools/visual-clip-generator/source-clip-demo-inplace.json, tools/unity-visual-check/Assets/VisualCheckDataDemo/
-->

Per-demo validation record for the authored procedural walk cycle (`soma_walk_demo`, 91 frames,
30 fps, two 1.20 m strides, 2.40 m total travel in SOMA space). Retargeted onto the three demo
characters (`Seed-san`, `humanis-default`, `Sakurada_Fumiriya`) with `--contact-ik --soma77` and
rendered in Unity 6000.7.0f1 with UniVRM 0.131.4 (`OpenGLCore` / `llvmpipe`).

![Walk demo three-up GIF](../media/demo-walk.gif)

Higher-resolution exports:
[1080p MP4](../media/demo-walk.mp4) ·
[single-character GIF](../media/demo-walk-single.gif) ·
[frame-0 poster](../media/demo-walk-poster.png).

## Authored pose intent (2026-12-31 re-authoring)

`tools/visual-clip-generator/DemoClip.cs` authors the 91-frame (`2 × 45`-frame seamless loop)
walk cycle analytically in rest-normalised SOMA-30 coordinates (`SourceClip`), plus the matching
in-place variant (`source-clip-demo-inplace.json`). The 2026-12-31 pass upgrades the upper-body
choreography while keeping the stance-leg gait curves matched to the `0.80 m/s` forward speed so
all four foot-contact bars stay green across all seven VRM fixtures:

- **Clavicle protraction and counter-rotation:** `LeftShoulder` and `RightShoulder` now animate
  with subtle yaw (`±3.5°`) and slight drop (`1.5°`) coupled to the opposing arm swing, softening
  the silhouette at the shoulder line instead of locking the clavicles at rest.
- **Biomechanical arm swing with phase lag:** upper-arm pitch amplitude raised to `25°` with a
  `0.04`-cycle phase lag behind the opposite leg (`ArmPhaseLag = 0.04`), hung at `80.5°` with
  a `3°` outward clearance from the skirt.
- **Asymmetric elbow flexion and relaxed wrists:** elbow bend ranges from `11°` on back-swing
  extension to `34°` on forward swing (`11°..34°`), paired with gentle wrist pitch (`±5°`) and
  pronation/supination roll (`±4°`), plus SOMA-77 relaxed finger curls via `--soma77`.
- **Counter-rotating torso and stabilized head:** `Spine`, `Chest`, and `UpperChest` distribute
  yaw counter-rotation (`±10.5°` combined) and subtle lateral roll compensation against the pelvis
  list (`PelvisRollDeg = 3.2°`, `PelvisYawDeg = 5.0°`), while `Neck1` and `Head` counter-rotate
  so the gaze stays level and forward.
- **Loop closure and grounding:** frame 90 repeats frame 0 (except `+2.40 m` root Z travel); the
  root-motion clip grounds on `SomaRestReference.SomaXv020` and the in-place clip grounds on
  `SomaAdapter.Skeleton` (`ProducerTpose`), preserving exact `0.80 m/s` stance velocity.

## Generation, retarget, and render parameters

| Parameter | Value |
| --- | --- |
| Authoring command | `dotnet run --project tools/visual-clip-generator -c Release -- --author-demo tools/visual-clip-generator/source-clip-demo.json` |
| In-place authoring command | `dotnet run --project tools/visual-clip-generator -c Release -- --author-demo-inplace tools/visual-clip-generator/source-clip-demo-inplace.json` |
| Export command (`VisualCheckDataDemo`) | `dotnet run --project tools/visual-clip-generator -c Release -- --clip tools/visual-clip-generator/source-clip-demo.json --out tools/unity-visual-check/Assets/VisualCheckDataDemo --contact-ik --soma77` |
| Source clip SHA-256 (`source-clip-demo.json`) | `bd4a92a659eaea30b5d45d151988c4ccf41b0aacc1c9a50b643fce163a2c72d4` (91 frames, 30 fps) |
| In-place clip SHA-256 (`source-clip-demo-inplace.json`) | `2a37480de1d133829e51a917fe48fdb38b02cca6ae6c5d836bb95a3cd2210017` (91 frames, 30 fps) |
| Unity sequence render | `Sequence.Run -vcDirection 0.80,0.10,0.60 -vcDistance 4.2 -vcStripes off -vcSpringBones on -vcSpringGravity 0.3 -vcSkirtCloth obi -job-worker-count 1` |
| Crop and encoding | Three-up crop `720×1080` at `x = 639` (union silhouette `702.6–1302.3 px`, width `599.8 px`, margins `63.6 px` left / `56.7 px` right); 90 frames (frames `0..89`) at 30 fps |

## Before / after measurements

### Foot-contact four-bar matrix (`--contact-ik`)

Measured by `FootContactTests` ([foot-contact.md](foot-contact.md)). All three demo characters
(and all seven fixtures) pass all four foot-contact bars before and after the re-authoring:

| Character | Height err off → on (mm) | Drift off → on (mm) | Leg segment change (deg) | Added jump (deg) | Four bars (`<= 5 mm`, `<= 5 mm`, `<= 10°`, `<= 5°`) |
| --- | ---: | ---: | ---: | ---: | --- |
| `Seed-san` | `3.28 → 0.50` | `12.65 → 0.00` | `3.894` | `2.836` | **PASS** |
| `humanis-default` | `3.99 → 0.53` | `10.82 → 0.00` | `2.174` | `3.455` | **PASS** |
| `Sakurada_Fumiriya` | `3.49 → 0.51` | `11.79 → 0.00` | `2.164` | `4.522` | **PASS** |

The in-place clip (`source-clip-demo-inplace.json`) passes all `InPlaceFootContactTests` checks
(derived horizontal ground velocity `-0.814 m/s`, planted drift `0.00–0.10 mm`, height error
`0.75–0.78 mm`).

### Export validation (glTF + three-vrm)

| Check | Before (SOMA-77 baseline) | After (2026-12-31 re-authored) | Bar |
| --- | --- | --- | --- |
| Khronos `gltf-validate` (`VisualCheckDataDemo`, 3 files) | `0` errors, `0` warnings | `0` errors, `0` warnings | `0` errors, `0` warnings |
| `@pixiv/three-vrm-animation` playback worst joint error | `1.23e-6 / 1.75e-6 / 1.67e-6 m` | `1.69e-6 / 1.58e-6 / 1.81e-6 m` (`Seed-san` / `humanis-default` / `Sakurada_Fumiriya`) | `<= 1e-5 m` |

### Unity 6000.7.0f1 sequence render (`-vcSkirtCloth obi` on `humanis-default`)

| Metric | Before (2026-12-30 SOMA-77) | After (2026-12-31 re-authored) |
| --- | --- | --- |
| Frames / exit code / failures | `91` / `0` / `0` | `91` / `0` / `0` |
| `magentaPixels` (all 3 characters) | `0` | `0` |
| `minViewportMargin` (`Seed-san` / `humanis-default` / `Sakurada_Fumiriya`) | `0.0306` / `0.0455` / `0.0392` | `0.0306` / `0.0455` / `0.0392` (bar `>= 0.02`) |
| `meshMinY` (`Seed-san` / `humanis-default` / `Sakurada_Fumiriya`) | `-0.0004 @ 5` / `-0.0039 @ 5` / `-0.0059 @ 5` | `-0.0004 @ 5` / `-0.0039 @ 5` / `-0.0059 @ 5` (bar `>= -0.02 m`) |
| `humanis-default` Obi proxy surface overlaps (total / `> 1 cm` / `> 2 cm`) | `261` / `19` / `0` | `277` / **`7`** / `0` (`-63%` `> 1 cm`, worst `0.0115 m @ 14`) |
| `humanis-default` Obi arm/hand overlaps & sweep crossings | `0` / `0` | `0` / `0` (min arm-to-cloth clearance `0.0060 m @ 16`) |
| `humanis-default` body-mesh skin-layer inside samples (free / total / worst) | `—` / `375` / `0.0055 m @ 60` | **`0`** free / **`158`** pinned (`-58%`) / `0.0055 m @ 58` (`0 > 1 cm`) |
| `humanis-default` Obi max edge stretch (`> 1.5×` / `> 2×`) | `1.57×` | **`1.55×`** @ 26 (`14` / `0` edges) |
| `humanis-default` Obi solve time / `syncStaleReads` | `35.90 ms/f` / `0` | `38.27 ms/f` / `0` (`syncMaxColliderToBoneM 1.49e-8 m`) |

### Committed media

| File | Before (bytes) | After (bytes) | Dimensions / frames | SHA-256 (after) |
| --- | ---: | ---: | --- | --- |
| `docs/media/demo-walk.gif` | `4,757,716` | `4,787,020` | `960 × 480`, 90 f @ 30 fps, 192 colours | `12db347d4266d1ad6d02921aab1c935f3d11eea2ae4560a4b3d9b756276fffe8` |
| `docs/media/demo-walk-single.gif` | `1,817,316` | `1,822,082` | `960 × 540`, 90 f @ 30 fps, 192 colours | `61059109d15483d793a7c0edc75110aacd3696019e096eea94a75e481acf5408` |
| `docs/media/demo-walk.mp4` | `700,379` | `703,750` | `1920 × 1080`, 90 f @ 30 fps, H.264 crf 18 | `402a1430984cb1b8475a695389fabfa84660e67f05c5d33ab528f16254e77333` |
| `docs/media/demo-walk-poster.png` | `383,018` | `384,370` | `1440 × 720`, frame 0 three-up | `d1c7fcf299a5cd2559d07ff73561d47e9f0a35f680a142290d73bd553f471530` |

## What passes, what fails, and why

- **All automated and Unity sequence checks pass (`0` failures).** Every `.vrma` passes Khronos
  `gltf-validate` (0 errors, 0 warnings) and `three-vrm` playback (`<= 1.81e-6 m` vs `1e-5 m` bar),
  all three demo characters (and all seven fixtures) pass the four foot-contact bars, and the Unity
  1080p sequence render exits `0` with `0` magenta pixels, `0` viewport margin violations, and
  `meshMinY` within `5.9 mm` of `y = 0`.
- **Cloth improvement with wider arm swing:** adding the `3°` outward clearance and clavicle/torso
  coordination let the arm swing grow to `25°` while keeping `0` arm/skirt crossings (`6.0 mm`
  minimum clearance) and cutting Obi capsule overlaps `> 1 cm` from `19` to `7` (`-63%`) and
  body-mesh skin-layer inside samples from `375` to `158` (`-58%`, `0` free-particle samples).
- **Known residual:** the 7 Obi proxy overlap samples `> 1 cm` (max `1.15 cm` at frame 14 on
  `leftUpperLeg`) occur briefly on the leading thigh during mid-stride; all `158` body-mesh
  skin-inside samples are pinned waistband vertices (`<= 5.5 mm`, `0` free particles, `0 > 1 cm`).
  Clean checkouts without a local Obi 7.2 install reproduce the same pose with `-vcSkirtCloth off`
  (VRM spring-bone skirt).
