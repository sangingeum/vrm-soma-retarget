# Unity visual validation

Measured on 2026-12-25 in a headless Unity project (`tools/unity-visual-check`): the same retargeted
clip is applied to three VRM characters of different proportions and both VRM versions, rendered,
and measured against the numbers this library predicts. It is the first measurement at **Level 3**
of [docs/MATH.md](../MATH.md) §11.0 (perceptual animation quality), and it is kept separate from the
Level 1–2 results: it measures geometry, contact and pixels in an engine, not naturalness. The
limits of that claim are stated under ["What it shows and does not show"](#what-it-shows-and-does-not-show).

**Reference note (T-001251).** The committed clip data (`tools/unity-visual-check/Assets/VisualCheckData`
and `VisualCheckDataDemo`) was regenerated when the library's default SOMA rest reference changed
from SOMA-X v0.2.0 to the producer standard T-pose (MATH §3.4). Rotations are unchanged; root
translations scale with each character's hip-height ratio (+1.2–1.3%). The measurement below was
taken with the earlier data and has not been re-run; numbers that read a world height or root
travel shift by that amount.

**Reference note (T-001255).** The committed Seed-san demo clip data
(`VisualCheckDataDemo/Seed-san.vrma` and `.expected.json`) was regenerated when the
missing-`upperChest` rule changed (MATH §6.3 step 3, §10.2): the VRM `chest` now carries the SOMA
`Chest` delta and SOMA `Spine2` is folded into its local rotation. On the walk demo that changes
Seed-san's local rotations by up to 3.19° (neck) and joint positions by up to 6.1 mm; the check
clip data (`VisualCheckData`) and the other two characters are unchanged. The measurement below and
the walk demo render were taken with the earlier data and have not been re-run; the Seed-san
frames shift by that amount. The MotionBricks GIFs were re-rendered in D-4 from the regenerated
clips with the current library and the new cameras (see [MotionBricks demo GIFs](#motionbricks-demo-gifs)).

## What was run

| Item | Value |
| --- | --- |
| Engine | Unity 6000.7.0f1 (Unity 6.7 LTS) Linux editor, `OpenGLCore` on `llvmpipe` (software OpenGL under `xvfb-run`; no `-nographics`, because the frames are rendered to a `RenderTexture`) |
| VRM runtime | UniVRM v0.131.4: `com.vrmc.vrm` 0.131.4 and `com.vrmc.gltf` 0.131.4 from `https://github.com/vrm-c/UniVRM.git` tag `v0.131.4` |
| Loader | `Vrm10.LoadPathAsync(path, canLoadVrm0X: true, controlRigGenerationOption: None)`; the loaded instance is placed at the origin with identity rotation |
| Clip | [`tools/visual-clip-generator/source-clip.json`](../../tools/visual-clip-generator/source-clip.json): 61 frames at 30 fps (2.0 s) in SOMA space — rest, left arm raise 70°, head nod (neck 12° + head 30°), left knee lift (thigh −70°, knee +100°, ankle −30°), then three root advances (+0.45 m forward, −0.02 m down) with alternating leg lifts |
| Characters | `Seed-san` (VRM 1.0, 1.58014 m, 51 humanoid bones, no upperChest / eyes / jaw), `humanis-default` (VRM 1.0, 1.70343 m, 54 bones), `Sakurada_Fumiriya` (VRM 0.x, 1.9214 m, 54 bones, migrated to VRM 1.0 by UniVRM on load) |
| Retarget | `RetargetCore.Transfer` (SOMA → each character's canonical skeleton) per frame; `VrmaExporter.Export` writes `<character>.vrma`; the expected per-frame world positions and local rotations are written as `<character>.expected.json` |
| Camera | one perspective camera, 30° vertical FOV, oblique front-left, framed from the expected world bounds; key and fill directional light with shadows off; 14 m ground plane whose drawn surface sits 1 mm below y = 0; 1280 × 720, 4× MSAA |
| Report | [`report.json`](unity-visual/report.json) (all tables below are read from it); the 15 key-frame PNG stills were replaced by the MotionBricks demo GIFs ([below](#motionbricks-demo-gifs)) |

```sh
# regenerate the clip data (.vrma + .expected.json) from source-clip.json and the fixtures
dotnet run --project tools/visual-clip-generator -c Release

# run the check (the editor binary of Unity 6000.7.0f1)
xvfb-run -a -s "-screen 0 1280x720x24" \
  Unity -batchmode -projectPath tools/unity-visual-check \
  -executeMethod UnityVisualCheck.Editor.Harness.Run \
  -logFile Logs/visual-check.log
```

Run of 2026-12-25: exit 0, `VISUAL-CHECK OK: 3 characters`, `failures: []` in the report.

## How the clip is applied and compared

- The harness (`Assets/Editor/VisualCheckHarness.cs`) reads the `.vrma` node rotations and the hips
translation channel itself, chains the node hierarchy per frame (`world = parent world × local`)
and applies every humanoid bone as a **rest-normalised world delta**, `Δ = W·O⁻¹` (the rotation
this pose adds to the clip's own T-pose, in world axes), multiplied into the loaded rig's own rest
rotation; the hips position comes from the translation channel. Positions then follow from the
rig's own hierarchy. Expected model space is glTF right-handed; Unity world is `(−x, y, z)` of it.
- The delta form is needed for one measured reason: the UniVRM-migrated VRM 0.x rig has identity
bone rest rotations where the canonical model carries a 180° yaw at every joint (rest positions
identical, see the table below). Applying the canonical world rotations directly put
`Sakurada_Fumiriya` at up to 1.51 m joint error (measured before the change); the delta form is the
identity on the two VRM 1.0 rigs and gives the right pose on the 0.x rig.
- The capture PNGs are plain-mesh snapshots of the same `BakeMesh` vertices the penetration measure
uses: in a batch-mode edit-mode session a plain `Camera.Render()` kept drawing a stale skinned
pose (measured: five capture frames per character byte-identical) while `BakeMesh` already held the
current one, so the snapshot removes the dependency on Unity's edit-mode skinning update.

## Joint positions and pose

Every humanoid bone, every frame (61 frames): the Unity world position against the expected
position of the library's forward kinematics, and the applied pose delta against the exported one.

| Character | joints found | joint position diff max (m) | mean (m) | worst joint @ frame | pose delta max (°) | mean (°) |
| --- | ---: | ---: | ---: | --- | ---: | ---: |
| Seed-san | 51 / 51 | 4.9e-7 | 1.5e-7 | leftMiddleDistal @ 23 | ≤ 1e-4 | ≤ 1e-4 |
| humanis-default | 54 / 54 | 2.6e-6 | 2.0e-7 | leftToes @ 44 | ≤ 1e-4 | ≤ 1e-4 |
| Sakurada_Fumiriya | 54 / 54 | 3.1e-7 | 5.2e-8 | leftRingDistal @ 6 | ≤ 1e-4 | ≤ 1e-4 |

(`≤ 1e-4 °` is the printed resolution of the report, `0.0000`; the angle is computed with an
`atan2` form so that it does not sit on the `acos` floor.) The loop Unity ↔ this library's math
closes to sub-micrometre joint positions on all three rigs.

How the loaded rigs relate to the expected data at rest:

| Character | rest position max diff (m) | rest world rotation max diff (°) |
| --- | ---: | ---: |
| Seed-san | 3.8e-7 | 0.0003 |
| humanis-default | 3.8e-7 | 0.0001 |
| Sakurada_Fumiriya | 9.0e-8 | 180.0000 (bone-axis convention; see above) |

## Foot contact

Contact reference is each rig's loaded rest height for the four contact bones; `gap = y − rest y`.
The source clip keeps both feet planted in the rest, arm-raise and head-nod phases (frames 0–35),
the right foot planted during the knee lift (frames 36–47) and plants no foot during the root
advances (frames 48–60). State uses the tolerances of [docs/MATH.md](../MATH.md) §11.2
(`h_tol` 0.02 m above, `p_tol` 0.03 m below, `v_tol` 0.15 m/s) — those defaults, not calibrated.

| Character | joint | planted frames | max abs gap on planted frames (m) | min gap (m) @ frame | max gap (m) @ frame |
| --- | --- | ---: | ---: | ---: | ---: |
| Seed-san | leftFoot / leftToes | 36 | 0.00000 | −0.01571 @ 56 | +0.29093 @ 44 |
| Seed-san | rightFoot / rightToes | 48 | 0.00000 | −0.01571 @ 52 | +0.16849 @ 56 |
| humanis-default | leftFoot / leftToes | 36 | 0.00000 | −0.01846 @ 56 / 57 | +0.29444 @ 44 |
| humanis-default | rightFoot / rightToes | 48 | 0.00000 | −0.01846 @ 52 | +0.16694 @ 56 |
| Sakurada_Fumiriya | leftFoot / leftToes | 36 | 0.00000 | −0.02265 @ 56 | +0.40693 @ 44 |
| Sakurada_Fumiriya | rightFoot / rightToes | 48 | 0.00000 | −0.02265 @ 52 | +0.21982 @ 56 |

State counts per phase (all three characters identical in structure):

| phase | frames | left foot / toes | right foot / toes |
| --- | --- | --- | --- |
| rest | 0–5 | PLANTED 6/6 | PLANTED 6/6 |
| arm_raise | 6–23 | PLANTED 18/18 | PLANTED 18/18 |
| head_nod | 24–35 | PLANTED 12/12 | PLANTED 12/12 |
| knee_lift | 36–47 | ELEVATED 10, PLANTED 1 (first frame, still at rest), MOVING 1 | PLANTED 12/12 |
| root_step | 48–60 | ELEVATED 7, MOVING 6 | MOVING 7, ELEVATED 5, PLANTED 1 (first frame) |

## Penetration

The lowest vertex of every skinned mesh (`SkinnedMeshRenderer.BakeMesh`, every vertex transformed
to world space, every frame) against the ground plane y = 0.

| Character | renderers / vertices | rest mesh min y (m) | mesh min y (m) @ frame | frames with a vertex < 0 | frames with a vertex < −1 mm |
| --- | ---: | ---: | ---: | ---: | ---: |
| Seed-san | 5 / 34059 | −0.00017 | −0.01588 @ 52 | 60 | 11 |
| humanis-default | 3 / 18401 | −0.00013 | −0.01859 @ 56 | 60 | 11 |
| Sakurada_Fumiriya | 3 / 29352 | +0.00015 | −0.02250 @ 56 | 11 | 11 |

Mesh minimum per phase — minimum and maximum over the frames of the phase:

| phase | Seed-san | humanis-default | Sakurada_Fumiriya |
| --- | --- | --- | --- |
| rest (0–5) | −0.00017 | −0.00013 | +0.00015 |
| arm_raise (6–23) | −0.00017 | −0.00013 | +0.00015 |
| head_nod (24–35) | −0.00017 | −0.00013 | +0.00015 |
| knee_lift (36–47) | −0.00017 | −0.00013 | +0.00015 |
| root_step (48–60) | −0.01588 @ 52 … +0.03542 @ 54 | −0.01859 @ 56 … +0.03167 @ 54 | −0.02250 @ 56 … +0.04183 @ 54 |

The rest values reproduce the accessor-based mesh minima of [docs/MATH.md](../MATH.md) §11.1
(−0.000170, −0.000135, +0.000150 m) to 0.1 mm. In the first four phases no vertex is more than
0.17 mm below zero (the rest sole itself); the 11 frames below −1 mm are exactly the root-advance
frames, where the clip's deliberate −0.02 m root dip pushes the planted foot through the plane by
`0.02 × root scale` (0.0157 / 0.0185 / 0.0227 m — the measured minima above).

**Contact and penetration misses this clip exposes** (all properties of the synthetic clip, which has
no foot IK — stated so the numbers are not read as a solver result):

- feet slide during the root advances (state MOVING/ELEVATED; the clip translates the root
  rigidly and never re-plants a foot);
- between the two leg lifts (frame 54) **both** feet are off the ground — the mesh minimum rises
  to +3.2 … +4.2 cm, i.e. the character floats mid-stride;
- the root dip pushes the planted foot 1.6–2.3 cm below y = 0 for 11 frames;
- `Seed-san` and `humanis-default` already rest 0.17 mm and 0.13 mm below zero (a rest-pose
  property of those fixtures, not a pose miss).

## Frames

Each capture frame was rendered into the same 1280 × 720 image space: the five per character
show the poses at rest (frame 3), arm raise (15), head nod (30), knee lift (46) and root step (56).
Character pixels are counted against a character-free reference render of the same camera; "magenta"
counts missing-material pixels. **The 15 PNG files these measurements were taken from were removed
and replaced by the MotionBricks demo GIFs in this folder** (see
[MotionBricks demo GIFs](#motionbricks-demo-gifs)); the measurements in the table and in
[`report.json`](unity-visual/report.json) are unchanged.

| Character | capture | frame | character pixels | share | bbox x / y (px) | border | magenta | pose vs rest (°) |
| --- | --- | ---: | ---: | ---: | --- | --- | ---: | ---: |
| Seed-san | rest | 3 | 43 760 | 4.75 % | 396–937 / 103–556 | no | 0 | 0 |
| Seed-san | arm raise | 15 | 43 754 | 4.75 % | 396–937 / 103–627 | no | 0 | 70 |
| Seed-san | head nod | 30 | 43 576 | 4.73 % | 396–937 / 103–545 | no | 0 | 42 |
| Seed-san | knee lift | 46 | 43 032 | 4.67 % | 396–937 / 103–556 | no | 0 | 70 |
| Seed-san | root step | 56 | 45 456 | 4.93 % | 412–971 / 87–554 | no | 0 | 45 |
| humanis-default | rest | 3 | 39 859 | 4.33 % | 422–788 / 110–587 | no | 0 | 0 |
| humanis-default | arm raise | 15 | 40 140 | 4.36 % | 422–704 / 110–629 | no | 0 | 70 |
| humanis-default | head nod | 30 | 39 762 | 4.31 % | 422–788 / 110–579 | no | 0 | 42 |
| humanis-default | knee lift | 46 | 38 715 | 4.20 % | 422–788 / 110–587 | no | 0 | 70 |
| humanis-default | root step | 56 | 41 386 | 4.49 % | 443–826 / 89–586 | no | 0 | 45 |
| Sakurada_Fumiriya | rest | 3 | 30 588 | 3.32 % | 425–779 / 110–577 | no | 0 | 0 |
| Sakurada_Fumiriya | arm raise | 15 | 31 050 | 3.37 % | 425–700 / 110–628 | no | 0 | 70 |
| Sakurada_Fumiriya | head nod | 30 | 30 459 | 3.31 % | 425–779 / 110–569 | no | 0 | 42 |
| Sakurada_Fumiriya | knee lift | 46 | 29 927 | 3.25 % | 425–779 / 110–577 | no | 0 | 70 |
| Sakurada_Fumiriya | root step | 56 | 29 281 | 3.18 % | 448–819 / 88–575 | no | 0 | 45 |

("pose vs rest" is the largest angle of any joint's pose delta from the loaded rest pose in that
frame: 70° on the upper/lower arm and hand chain, 42° on the head, 70° on the upper leg, 45° on the
upper leg in the step — the sanity statement that the frame carries the retargeted pose and not
the rest pose.)

## What it shows and does not show

**Shows.** On three rigs of 1.58–1.92 m spanning both VRM versions, in Unity 6000.7.0f1 with UniVRM
0.131.4, the clip this library retargets lands the humanoid bones within 4.9e-7 … 2.6e-6 m of the
library's own forward kinematics on every frame, and the applied pose delta equals the exported one
to the report's 1e-4° printing resolution. The loaded rigs' rest poses match the canonical rest
to ≤ 3.8e-7 m; the skinned-mesh rest minimum matches MATH-EVIDENCE §11.1's accessor numbers to 0.1 mm. The
planted feet hold their rest height to the printed 1e-5 m, the mesh dips below zero only in the
frames the clip's root dip asks for, and all 15 captures carry the character (29 281 … 45 456
character pixels) with no border clipping and no missing-material pixels.

**Does not show.**

- **One synthetic clip.** 61 frames at 30 fps in SOMA space, authored by hand. No real motion clip,
  no motion-capture take, no generated (SOMA model) motion; a different clip exercises different
  reaches and a different root path.
- **No naturalness claim.** Timing, style, plausibility and the *look* of the pose are not scored;
  the frames and numbers are a geometry and contact check, not a visual-quality verdict.
- **No foot IK and no contact solving.** Contact is measured against each rig's rest foot height,
  with the uncalibrated tolerances of MATH §11.2; the clip deliberately exposes sliding,
  float at frame 54 and the root-dip penetration listed above.
- **No cloth, hair or spring-bone simulation in the validation harness.** `Harness.Run` does not
  step the VRM spring-bone runtime; hair and skirts follow the bones rigidly in the measurement
  above. The demo sequence renderer (`Sequence.Run`) does step it — `-vcSpringBones on`, the
  default — with a `gravityPower` override on every spring joint (`-vcSpringGravity`, default
  0.3, because the fixtures ship `gravityPower: 0`), and the MotionBricks GIFs below were
  rendered that way (VRM spring bones, not cloth; no collision beyond the model's own colliders);
  that is a presentation render, not one of the measurements above.
- **No self-intersection or body-vs-body check.** Only the ground plane is tested.
- **One camera, one light rig, one render class.** 1280 × 720, oblique front-left, shadows off.
  The fidelity of the materials under other lights, pipelines or URP is not tested.
- **Unity playback is read through this harness's own applier**, not UniVRM's `.vrma`
  importer: the `.vrma` is read back by `VrmaReader` and by the harness's minimal node-chain reader.
  The runtime-import side is covered separately by `tools/three-vrm-check`, which plays every
  committed `.vrma` in `@pixiv/three-vrm` 3.7.0 and compares every frame's humanoid joint
  positions with the expected data (worst error 2.5e-6 m); it is not a Unity importer check.
- **Three characters** (two VRM 1.0, one migrated VRM 0.x, all T-pose rest); no A-pose rig, no
  non-humanoid rest pose, no scale ≠ 1 rig.
- **Capture renders are pure-mesh snapshots of the baked vertices** (the stale-`Camera.Render()`
  workaround above), so the pixels come from the same deformed vertices that were measured, but
  through a plain `MeshRenderer` rather than the live skinned renderer.

## Demo sequence render (README media)

The harness has a second entry point, `UnityVisualCheck.Editor.Sequence.Run`, that renders every
frame of a clip instead of the five capture frames and uses a demo look (1920 × 1080, MSAA 4×,
linear colour space, the VRM's own MToon / MToon10 materials on the baked-mesh snapshot, a
soft-shadow key light plus a fill light over trilight ambient, a neutral grey backdrop and a
shadow-receiving studio floor; details in
[`tools/unity-visual-check/README.md`](../../tools/unity-visual-check/README.md#render-the-demo-sequence-readme-media)).
It reads the separate walk demo clip data in `tools/unity-visual-check/Assets/VisualCheckDataDemo/`
(`soma_walk_demo`, 91 frames at 30 fps, two 1.20 m strides, authored by
`tools/visual-clip-generator --author-demo`) with a root-following 30° camera, writes one PNG per
frame plus `sequence-report.json`, and leaves the validation data and `report.json` untouched (the
15 capture stills above were later replaced by the MotionBricks demo GIFs — see the next section).
The README media (`docs/media/demo-walk.gif`, `demo-walk-single.gif`,
`demo-walk.mp4`, `demo-walk-poster.png`) is encoded from those frames with the ffmpeg commands in
the tool README, at the closer camera of the camera pass below (4.2 m, crop x = 639) with the
spring-bone simulation on (`-vcSpringBones on`, gravity 0.3); the earlier media was a 4.4 m rigid
render (`-vcSpringBones off` renders the spring-bone joints rigid). The media of this round are
rendered with the local Obi skirt cloth on humanis-default (`-vcSkirtCloth obi`, see "Obi skirt
cloth (local only)" below): the skirt is cloth, the sleeve, bust and hair spring bones stay on.

```sh
# author and retarget the demo clip onto the three fixtures (writes Assets/VisualCheckDataDemo)
dotnet run --project tools/visual-clip-generator -c Release -- \
  --clip tools/visual-clip-generator/source-clip-demo.json \
  --out tools/unity-visual-check/Assets/VisualCheckDataDemo

# render 1920 x 1080 PNG frames for all three characters (about a minute on llvmpipe; the
# committed walk media use -vcDirection 0.80,0.10,0.60 -vcDistance 4.2 -vcStripes off)
xvfb-run -a -s "-screen 0 1280x720x24" \
  Unity -batchmode -projectPath tools/unity-visual-check \
  -executeMethod UnityVisualCheck.Editor.Sequence.Run \
  -vcDirection 0.80,0.10,0.60 -vcDistance 4.2 -vcStripes off \
  -vcOut /tmp/vrm-soma-retarget-demo-frames
```

Run of 2026-12-25 (camera pass): exit 0, `SEQUENCE OK: 3 characters`, 91 frames each; mesh
minimum y −0.00046 m (Seed-san), −0.00509 m (humanis-default) and −0.00755 m (Sakurada_Fumiriya),
no magenta pixels, minimum viewport margin 0.031 / 0.045 / 0.039, frame 0 character pixels
141 429 / 119 858 / 133 860, frame-0 silhouette 69.6 / 75.4 / 86.0 % of the 1080-px pane height
(716 / 776 / 884 px, 66.3 / 71.9 / 81.9 %, at the earlier 4.4 m camera). The demo render is not
part of the measurements in this note: it is a presentation render of an authored clip, not a
quality benchmark.

Run of 2026-12-26 (Obi skirt cloth): exit 0, `SEQUENCE OK: 3 characters`, 91 frames each, with
`-vcSkirtCloth obi` at the same 4.2 m camera (the local Obi 7.2 skirt cloth on humanis-default,
its 18 skirt spring joints held, the other spring bones on with `-vcSpringGravity 0.3`). Mesh
minimum y −0.00046 m (Seed-san), −0.00509 m (humanis-default) and −0.00755 m (Sakurada_Fumiriya),
no magenta pixels, minimum viewport margin 0.031 / 0.045 / 0.039, frame 0 character pixels
141 430 / 114 187 / 133 860. Seed-san and Sakurada_Fumiriya are unchanged (±1 px, no skirt);
humanis-default is 5671 px smaller than in the spring-bone render because the cloth skirt hangs
closer to the legs. humanis-default's cloth: 132 particles (32 pinned), 604 solver steps (4
substeps × 1/30 s), 60 warm-up frames before frame 0, max particle displacement 0.136 m @ frame
30, p99 0.128 m, mean 0.035 m, minimum collider clearance +0.037 m @ frame 3, 0 collider overlap
samples. The README media are these frames: `demo-walk.gif` 4.78 MB (960 × 480, 90 frames),
`demo-walk-single.gif` 1.78 MB (960 × 540, 90 frames), `demo-walk.mp4` 0.64 MB, `demo-walk-poster.png`
0.39 MB.

## MotionBricks demo GIFs

The three MotionBricks-generated clips in
[`tools/visual-clip-generator/demo-clips/`](../../tools/visual-clip-generator/demo-clips) (pose_puppet
229 frames, moving_chair 280 frames, parkour 411 frames at 30 fps; generation and verdicts in
[motionbricks-demos.md](motionbricks-demos.md)) were retargeted onto the same three characters and
rendered with the demo sequence renderer at 1920 × 1080, 4× MSAA, linear colour space and the
tuned MToon look described in the tool README, at the closer cameras of the camera pass below
(5.1 m for moving_chair and parkour, 5.6 m for pose_puppet), then encoded to a three-up GIF
(Seed-san | humanis-default | Sakurada_Fumiriya: 960 × 480 at 30 fps and 64 colours for
pose_puppet, 960 × 480 at 20 fps and 48 colours for moving_chair, 720 × 360 at 20 fps and 40
colours for parkour, each under 5 MB). The VRM spring-bone simulation is on for every clip
(`-vcSpringBones on`, the sequence renderer's default) with the spring-gravity override described
below (`-vcSpringGravity`, default 0.3), and the committed GIFs of this round are rendered with the
local Obi skirt cloth on humanis-default (`-vcSkirtCloth obi`: the skirt's 18 spring joints are
held, the sleeve, bust and hair springs stay on — see "Obi skirt cloth" below); the table is that
render:

| Clip | GIF | Frames | Size | Frames per character | Character margin min | Prop margin min | Mesh min y (Seed / humanis / Sakurada) | Magenta |
| --- | --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| pose_puppet | [`motionbricks-pose-puppet.gif`](unity-visual/motionbricks-pose-puppet.gif) | 229 | 4.74 MB | 229 | 0.112 (Sakurada @ 172) | — (no props) | −0.6279 @ 98 / −0.4082 @ 51 / −0.4340 @ 49 | 0 |
| moving_chair | [`motionbricks-moving-chair.gif`](unity-visual/motionbricks-moving-chair.gif) | 280 | 4.76 MB | 280 | 0.077 (Sakurada @ 146) | 0.093 (Sakurada @ 0) | −0.0198 @ 55 / −0.0364 @ 118 / −0.0211 @ 163 | 0 |
| parkour | [`motionbricks-parkour.gif`](unity-visual/motionbricks-parkour.gif) | 411 | 4.82 MB | 411 | 0.130 (Seed-san @ 96) | −1.039 (Sakurada @ 1) | −0.0249 @ 392 / −0.0290 @ 135 / −0.0281 @ 327 | 0 |

The parkour prop margin is negative because the vault box is out of the frame at frame 1 (the far
prop leaves the frame at the ends of the closer follow-Z clip; the duck bar is out at frame 409).
The prop in use stays inside the 2 % margin: duck bar 0.092–0.348 at frames 143 and 184, vault box
0.068–0.096 at frame 296. The three-up GIFs hold 229 / 186 / 273 frames (pose_puppet at 30 fps;
moving_chair and parkour at 20 fps).

All three runs rendered every frame of every character at 1920 × 1080, 4× MSAA, `Linear`, shader
`mtoon` with outlines on, 0 magenta pixels, and a mean frame-to-frame delta of 0.47–0.95
(moving_chair), 0.74–1.07 (parkour) and 0.38–0.73 (pose_puppet) (per-character values in each
run's `sequence-report.json`). Frame-0 character pixels (against a character-free reference with
the floor and props in both images) were 95 604 / 79 062 / 87 468 (moving_chair), 76 997 / 60 793 /
64 211 (parkour) and 79 557 / 61 189 / 67 030 (pose_puppet), for Seed-san / humanis-default /
Sakurada_Fumiriya — Seed-san and Sakurada_Fumiriya are unchanged (±3 px), humanis-default is
3212–3512 px smaller than in the spring-bone render of the same clips (the cloth skirt hangs closer
to the legs). **`failures` is not empty** — every run fails the mesh floor limit below (two
characters on moving_chair, three on parkour, three on pose_puppet), and the parkour run also
records the four prop-margin failures per character (the far prop leaves the frame at the ends of
the clip: the vault box at frame 1 and the duck bar at frame 409; the prop in use stays inside the
2 % margin — duck bar 0.092–0.348 at frames 143/184, vault box 0.068–0.096 at frame 296); all three
exit 1. Every other check passes, including the spring-bone checks (0 failures). The 1080p MP4s of
the same renders (humanis-default) are in [`docs/media/`](../media): `motionbricks-pose-puppet.mp4`
(1.07 MB), `motionbricks-moving-chair.mp4` (1.56 MB), `motionbricks-parkour.mp4` (2.35 MB).

**Spring-bone simulation (T-001264).** These renders step the VRM 1.0 spring-bone runtime
(`-vcSpringBones on`, the sequence renderer's default; the tool README's "Spring-bone simulation"
section has the runtime and stepping details). UniVRM's loader picks
`Vrm10FastSpringboneRuntimeStandalone` in a batch-mode edit-mode session; the renderer builds the
buffers with `ReconstructSpringBone()`, resets every spring joint to its rest local rotation with
`RestoreInitialTransform()` at frame 0 after applying the pose, and calls `Process(1/30 s)` on
every clip frame after the pose and before the bake — a fixed step, so the run is deterministic
(the same 8-frame slice run twice gave byte-identical report and PNGs). The three runs' sequence
reports are committed as `motionbricks-pose-puppet.sequence-report.json`,
`motionbricks-moving-chair.sequence-report.json` and `motionbricks-parkour.sequence-report.json` in
this folder. It is the model's own VRM spring bones, not cloth: no cloth solver, and no collision
beyond the model's own colliders (humanis-default: 28 colliders in 12 groups; the six skirt chains
collide only with the two upper-leg collider groups, three spheres each). humanis-default has 31
springs (77 spring joints; 18 skirt joints in 6 skirt springs) plus sleeves, bust and hair;
Seed-san has 9 springs (28 joints, 8 colliders in 2 groups: tail
hair, front hair, robo wire) and Sakurada_Fumiriya, migrated from VRM 0.x on load, 13 springs (51
joints, 22 colliders in 10 groups: hair) — only humanis-default has a skirt spring chain. The
report's per-character `springBone` object records, against the rigid pose (each joint's world
rotation vs anchor world rotation x rest offset; skirt tail world position vs its rigid position):

| Clip | Character | Springs / joints | Max angle from rigid | Max skirt joint angle | Max skirt tail displacement |
| --- | --- | ---: | ---: | ---: | ---: |
| pose_puppet | Seed-san | 9 / 28 | 52.59° @ 109 (robo_wire.005) | — | — |
| pose_puppet | humanis-default | 31 / 77 | 111.19° @ 139 | 80.56° @ 67 (J_Sec_R_SkirtFront2) | 0.287 m @ 198 (J_Sec_R_SkirtFront2_end) |
| pose_puppet | Sakurada_Fumiriya | 13 / 51 | 88.36° @ 63 (hair) | — | — |
| moving_chair | Seed-san | 9 / 28 | 85.93° @ 248 (robo_wire.005) | — | — |
| moving_chair | humanis-default | 31 / 77 | 139.87° @ 130 | 46.61° @ 119 (J_Sec_L_SkirtFront2) | 0.181 m @ 119 (J_Sec_L_SkirtFront2_end) |
| moving_chair | Sakurada_Fumiriya | 13 / 51 | 133.62° @ 265 (hair) | — | — |
| parkour | Seed-san | 9 / 28 | 65.64° @ 299 (hair_tail_1) | — | — |
| parkour | humanis-default | 31 / 77 | 179.56° @ 320 | 79.74° @ 309 (J_Sec_L_SkirtFront2) | 0.248 m @ 180 (J_Sec_L_SkirtFront2_end) |
| parkour | Sakurada_Fumiriya | 13 / 51 | 64.09° @ 121 (hair) | — | — |

**Gravity override (T-001265).** All three fixtures ship `gravityPower: 0` on every spring joint
(humanis-default: 77 joints, 31 springs; `gravityDir` (0, −1, 0) on all of them), and the runtime
multiplies `gravityDir` by `gravityPower`, so the gravity term was zero and the skirt followed
only inertia, stiffness and drag. The sequence renderer's `-vcSpringGravity <power>` sets every
spring joint's `gravityPower` to that value after the model loads and **before**
`ReconstructSpringBone()` builds the spring buffers (the buffer snapshots each joint's
`VRM10SpringBoneJoint` fields into `BlittableJointMutable`, which the job reads). `gravityDir` is
not changed: it stays the model's own world-space direction (0, −1, 0), so each 1/30 s step adds
`gravityDir x gravityPower x step` to the joint tail. The default is 0.3; `-vcSpringGravity 0`
reproduces the T-001264 numbers exactly (52.08 / 47.72 / 106.43° and 0.155 / 0.147 / 0.297 m). A
sweep of the three test values on the same clips (humanis-default skirt, worst joint angle / tail
displacement):

| Clip | gravityPower 0 (T-001264) | 0.1 | 0.3 (default, committed) | 0.5 |
| --- | --- | --- | --- | --- |
| pose_puppet | 52.08° / 0.155 m | 53.13° / 0.173 m | 80.56° / 0.287 m | 106.65° / 0.375 m |
| moving_chair | 47.72° / 0.147 m | 38.51° / 0.122 m | 46.61° / 0.181 m | 69.05° / 0.253 m |
| parkour | 106.43° / 0.297 m | 100.90° / 0.279 m | 79.74° / 0.248 m | 100.38° / 0.349 m |

0.1 leaves the skirt close to the gravity-free behaviour; 0.5 swings pose_puppet past 100° and
0.37 m of tail travel (the skirt can swing clear of the body because there is no cloth collision);
0.3 is the middle value and is the default — the skirt hangs and lags in every clip and the
maxima stay in the same range as the gravity-free render (gravity lets the skirt hang down, so on
parkour its deviation from the rigid pose drops while pose_puppet's swinging skirt rises). The
per-character `springBone` object in the sequence report records `gravityPower`,
`gravityOverrideJoints` and the model's `gravityDir` for the run; the top-level report records
`springBoneGravityPower` and a `springBoneGravity` description.

The largest deviations on Seed-san are its robo wire (and its tail hair on parkour) and on the
other two characters hair joints; only humanis-default has skirt springs. With `-vcSpringBones
off` the same measurement reports 0 for every character and the frames are the earlier rigid-skirt
renders. The spring simulation changes one measured number of the demo renders: `pose_puppet`'s
Seed-san mesh minimum dips to −0.6279 m @ 98 (the moving hair tails; it was −0.6012 m @ 93
without spring bones, −0.6209 m with gravity off); the other mesh minima are unchanged (the
margins and prop margins move with the camera, see "Camera (camera pass)" above). **An Obi cloth
setup is a local, non-distributed option** — the committed media of this round are rendered with it
(see "Obi skirt cloth (local only)" below); without the package the renderer is VRM spring bones
on the existing model, not cloth (the tool README's "Obi cloth (local, not distributed)" section
has the rig).

**Obi skirt cloth (T-001268, arm colliders and gravity check T-001269, local only).** The
committed walk media and the three MotionBricks GIFs/MP4s of this round are rendered with
`-vcSkirtCloth obi`: humanis-default's 138-vertex / 220-triangle skirt submesh (the skirt lookup
of `SkirtLookup` in `VisualCheckSkirt.cs`) is an Obi 7.2 skinned cloth — 132 particles, 32 of them
pinned at the waistband on the Hips bone with inverse mass 0, 11 capsule `ObiCollider`s
reconstructed from the humanoid bones every frame (hips 0.12 m; thigh 0.06 m from 12 % below the
hip joint to the knee; shin 0.05 m; upper arm 0.045 m; forearm 0.032 m; hand 0.042 m from the wrist
to the middle-finger proximal bone, 0.065 m on humanis-default, else a fixed 0.09 m along the
forearm direction), gravity −9.81 m/s², 4 substeps per 1/30 s clip frame, 60 warm-up frames before
frame 0. When the cloth drives the skirt the skirt's 18 VRM spring joints are held at rest local
rotation for the run so the two do not fight, and the sleeve, bust and hair springs stay on with
`-vcSpringGravity 0.3`. The rig, material values and report fields are in the tool README's "Obi
cloth (local, not distributed)" section. **Obi is a paid package and is not part of this
repository**: the local `Assets/Obi` copy is git-ignored and `OBI_PRESENT` comes from the
git-ignored `Assets/csc.rsp`; a clean checkout builds and renders the VRM spring-bone skirt
(`-vcSkirtCloth off` is the default, and `obi` exits 2 with a message without the package), and
the previous round's spring-bone media stay in git history for that path.

**Gravity is applied and acts (T-001269).** The solver sets `gravity = (0, −9.81, 0)`
(`ObiSkirtClothRig.GravityY = -9.81f`; the solver transform is identity so it is world down, and
no override touches it), and every clip's `sequence-report.json` records
`skirtCloth.gravityY = -9.8100004196167` for humanis-default (the two skirt-less characters report
0 with `enabled: false`). The rig also proves the gravity acts: `ToReport` runs a free-fall probe
on a temporary solver with the same gravity — a 4-particle quad cloth with every constraint and
aerodynamics off and damping 0, stepped 30 × 1/30 s with 4 substeps of 1/120 s — giving
`gravityProbeMps2` 9.8099 m/s² (end velocity over elapsed time) and `gravityProbeDropM` 4.94584 m
against the semi-implicit Euler expectation `gravityProbeExpectedDropM` 4.94588 m.

**Collision had never acted before T-001269.** In the batch-mode edit-mode session Unity does not
tick physics, so the `CapsuleCollider.bounds` the Obi shape tracker reads stayed frozen at the
colliders' creation pose (centred on the origin), the broadphase generated no contacts and the
collision constraint moved nothing (`colliderContacts` 0 on every T-001268 run). The rig now calls
`Physics.SyncTransforms()` before the collider-world update and reports `colliderContacts` (80 /
149 / 79 / 59 on walk / moving_chair / parkour / pose_puppet). The eleven colliders are hips, both
thighs, both shins, both upper arms, both forearms and both hands; the forearm (0.032 m) and hand
(0.042 m) radii come from the humanoid mesh at rest (dominant-weight vertices: forearm radial
extent median 0.029 m, hand maximum 0.039 m).

Hand-through-skirt: a cloth particle whose centre lies within the 0.042 m hand capsule radius
(pinned waistband / simulated cloth), samples over the clip, frames, worst depth:

| Clip | Before (2b152cb: 5 capsules, no active collision) | After (11 capsules, collision active) | Simulated worst depth before → after |
| --- | --- | --- | --- |
| walk (91 f) | 254 (159 / 95), 91 f, 0.036 m | 165 (159 / 6), 91 f (6), 0.036 m | 0.030 → 0.003 m |
| moving_chair (280 f) | 894 (298 / 596), 224 f, 0.041 m | 302 (298 / 4), 154 f (4), 0.034 m | 0.041 → 0.003 m |
| parkour (411 f) | 1692 (1050 / 642), 367 f, 0.041 m | 1060 (1050 / 10), 351 f (9), 0.041 m | 0.038 → 0.016 m |
| pose_puppet (229 f) | 547 (406 / 141), 100 f, 0.041 m | 406 (406 / 0), 100 f (0), 0.041 m | 0.032 → 0 m |

The worst depths left after the fix are the pinned waistband particles (inverse mass 0), which a
collision cannot move; the simulated cloth's worst hand penetration (`worstFreeHandOverlapDepthM`)
and its hand-overlap frames (`handOverlapFreeFrames`) are the fix measure.

The same clips, humanis-default skirt, spring bones (table above) against the Obi cloth (each
run's `sequence-report.json` carries the per-character `skirtCloth` object):

| Clip | Spring bones: max skirt joint angle / max skirt tail displacement | Obi cloth: max particle displacement | p99 / mean | Min capsule clearance | Overlap samples (pinned / simulated) | Solver steps | Collider contacts |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| walk (91 f) | 45.36° @ 7 / 0.171 m @ 5 | 0.143 m @ 60 | 0.128 / 0.035 m | −0.059 m @ 78 | 569 (552 / 17) | 604 | 80 |
| moving_chair | 46.61° @ 119 / 0.181 m @ 119 | 0.259 m @ 260 | 0.191 / 0.055 m | −0.075 m @ 121 | 2600 (2279 / 321) | 1360 | 149 |
| parkour | 79.74° @ 309 / 0.248 m @ 180 | 0.294 m @ 300 | 0.164 / 0.045 m | −0.081 m @ 167 | 4092 (3805 / 287) | 1884 | 79 |
| pose_puppet | 80.56° @ 67 / 0.287 m @ 198 | 0.285 m @ 191 | 0.193 / 0.059 m | −0.075 m @ 181 | 2399 (2282 / 117) | 1156 | 59 |

The two are different simulations and their numbers only compare in scale: the spring bones are
six VRM bone chains (18 joints) with `gravityPower 0.3` and the model's own colliders, the cloth
is a particle system with capsule colliders; the cloth's "displacement" is the distance of a
particle from its rigid skinned position, the spring-bone "tail displacement" the world travel of
a skirt chain's end joint against its rigid position. The walk row's spring-bone numbers come from
a second render of the same clip with `-vcSkirtCloth off` (humanis-default, gravity 0.3, exit 0).
What the comparison does say: the skirt moves
by a comparable amount in both (0.26–0.29 m against 0.18–0.29 m), the cloth is a genuine cloth
solve (gravity, stretch/bend, 4 substeps) and the springs remain the repository default.

Caveats, measured: (1) the 32 pinned waistband particles keep inverse mass 0 (a static
attachment), so a collision cannot push them: where a seated thigh or a hand meets the waistband
ring they stay inside the capsule — most overlap samples are these pinned particles (2279 of 2600
on moving_chair, 3805 of 4092 on parkour, 2282 of 2399 on pose_puppet, 552 of 569 on walk; deepest
−0.075 / −0.081 / −0.075 m). The simulated cloth's own worst overlap is −0.026 / −0.026 / −0.039 /
−0.019 m at frames 8 / 191 / 205 / 70 (walk / moving_chair / parkour / pose_puppet); before the arm
colliders and the `Physics.SyncTransforms` fix the same clips had 0 / 107 / 438 / 433 free overlap
samples and a free worst of — / −0.041 / −0.073 / −0.061 m. (2) The colliders are eleven capsules
from the humanoid bones, not the model's 28 VRM spring colliders (those are spheres authored for
the springs). (3) Only humanis-default has a skirt: Seed-san and Sakurada_Fumiriya have no
skirt-weighted triangles and the rig is not created for them (their `skirtCloth` report stays
empty, the run does not fail). (4) The run is reproducible: the step is fixed at 1/30 s with 4
substeps and the walk clip (no active contacts at rest) reproduces its numbers exactly; with
collisions active a few contact samples vary between identical runs (pose_puppet 1565–1569
overlap samples across three runs before the fix, hand samples ±2) while max displacement and p99
stay stable. (5) The warm-up and the fixed 1/30 s step are what make frame 0 deterministic; the
cloth's frame 0 is a settled pose, not the bind pose. (6) The hand-overlap totals include the
pinned waistband ring; the simulated cloth's numbers are the `handOverlapFreeSamples` /
`handOverlapFreeFrames` / `worstFreeHandOverlapDepthM` fields.

**Mesh floor limit.** `Sequence.MeshPenetrationLimit = 0.02 m` (added with the geometric clip
checks of [motionbricks-demos.md](motionbricks-demos.md#the-geometric-clip-checks)): the sequence
renderer fails a run when the skinned mesh dips more than 2 cm below the ground plane. The
regenerated clips still dip below it — the foot dips the geometric checks record
([motionbricks-demos.md](motionbricks-demos.md#the-geometric-clip-checks)): moving_chair
`humanis-default` −0.036 m @ 118 and `Sakurada_Fumiriya` −0.021 m @ 163 (Seed-san −0.0198 m,
inside the limit); parkour −0.025 to −0.029 m (Seed-san @ 392, humanis-default @ 135, Sakurada @
327); pose_puppet −0.41 to −0.63 m during the fall and get-up. The frames are written and the GIFs
encoded from these clips anyway; the limit is a report failure, not a re-render trigger.

**Camera (camera pass).** Same 30° vertical FOV, 0.98 m look height and 1920 × 1080 frames, with
the three clips' cameras brought closer so the character fills the pane as far as the 720 × 1080
pane crop and the 2 % viewport margin allow (the crop has to hold the whole projected silhouette
on every frame; the frame-0 percentages below are the projected mesh-vertex silhouette against the
1080-px pane height):

- **moving_chair** — a **fixed** camera (`-vcFollow fixed`: the target held on the middle of the
  clip's root path) at offset direction **(0.90, 0.10, 0.44)**, **5.1 m** away: a three-quarter
  front-right profile view (64° from the front) so the side reads as a profile and the front stays
  visible. The floor stripes stay **on**. The clip-wide silhouette union is 567–1270 px, 703 px
  wide, so the pane crop sits at x = 559. Frame-0 silhouette 62.1 / 66.2 / 75.9 % (Seed-san /
  humanis-default / Sakurada_Fumiriya; over the clip 65.3 / 69.1 / 78.5 %), from 35.9 / 37.9 /
  43.0 % at 8.2 m. The front-left angle (−0.70, 0.10, 0.70) was rejected because `Seed-san`'s
  1.57 m robot arm on its left side makes the clip-wide union 1300 px at 4.6 m; from the right
  side it is foreshortened. Worst chair prop margin 0.093 (`chair_a_leg_3`, frame 0).
- **parkour** — a **side view** (offset direction (1, 0.10, 0)) that follows the root along **+Z
  only** (`-vcFollow z`) at **5.1 m** (was 16 m). The clip-wide union is 625–1326 px, 701 px wide,
  so the pane crop sits at x = 616. Frame-0 silhouette 58.3 / 62.3 / 70.4 % (Seed-san /
  humanis-default / Sakurada_Fumiriya; over the clip 61.8 / 63.4 / 71.1 %), from 18.7 / 19.7 /
  22.3 % at 16 m. The 411-frame side-view stride fills the 720-px pane horizontally, so this is
  the closest distance that holds the silhouette; the far prop leaves the frame at the ends
  (vault box out at frame 1, duck bar out at frame 409) and the duck bar / vault box stay inside
  the 2 % margin when they matter (duck bar 0.092–0.348 at frames 143/184; vault box 0.068–0.096
  at frame 296).
- **pose_puppet** — the (0.80, 0.10, 0.60) three-quarter view following the root in X and Z at
  **5.6 m** (was 7.5 m). The clip-wide union is 687–1377 px, 690 px wide (the lying pose is the
  widest frame), so the pane crop sits at x = 672. Frame-0 silhouette 53.9 / 56.9 / 64.4 %
  (Seed-san / humanis-default / Sakurada_Fumiriya; over the clip 57.2 / 61.5 / 70.5 %), from
  40.0 / 42.3 / 48.0 % at 7.5 m.

Two measurement notes from the earlier render still hold: the stage sets the camera aspect from
its own width and height (before the D-4 fix, `WorldToViewportPoint` read the batch-mode screen
aspect (4:3) against these 16:9 frames and inflated every reported x offset by 4/3, so the earlier
margin numbers were optimistic in x; the margins in the table are the drawn frame's), and the
frame-0 border check diffs against a character-free reference that includes the character's
shadow. Seed-san's static `robo_arm` accessory (a non-humanoid mesh on its backpack, 1.57 m to its
left at rest) set the moving_chair distance in D-4; from the new front-right profile view it is
foreshortened and no character leaves the 2 % margin (worst character margin 0.077 on moving_chair).

**Props.** The props are simple primitive boxes (Standard shader, neutral colours) from a spec next
to each clip, `tools/visual-clip-generator/demo-clips/<clip>.props.json`: size, position, rotation
(yaw only), visible frame range and colour per box. They are placed in the clip's model space, scaled
by each character's root scale around the rest hips (the retarget scales the root motion the same
way) and mirrored into Unity with the character:

- **moving_chair** — two chairs, each a seat top at 0.55 m, a back and four legs: chair A centred at
  (0, z −0.28), facing +Z; chair B at (0.732, z −0.254) yawed +25°. **Both chairs are visible from
  frame 0 to frame 279** (12 boxes): the clip is a static room, the character uses chair A and
  then chair B, and no chair appears mid-clip. With chair A in view after the stand-up, the
  geometric centreline check records one frame per character where the right foot passes through
  chair A's front leg (frames 169–170; [motionbricks-demos.md](motionbricks-demos.md)).
- **parkour** — the duck bar on two posts at z 2.0 (lower edge 1.59 m nominal) and the vault box at
  z 5.5 (0.3 m deep, 0.8 m high, 1.2 m wide), all four boxes visible 0..410; no seat (dropped in
  the D-3 course). At the 5.1 m camera the vault box is out of frame before the run-up (margin
  −0.513 / −0.714 / −1.039 at frame 1 for Seed-san / humanis-default / Sakurada_Fumiriya) and the
  duck bar after the duck (margin −0.420 / −0.607 / −0.910 at frame 409), which the report records
  as prop-margin failures; the props stay inside the 2 % margin at the frames they are used
  (duck bar 0.348 / 0.255 / 0.092 at frames 143 and 184, vault box 0.096 / 0.085 / 0.068 at frame
  296).
- **pose_puppet** — no props: the clip is shown on the bare studio floor.

**What these GIFs are and are not.** The clips are **model-generated** with the public
MotionBricks SOMA ONNX model (NVIDIA Open Model Agreement; our own authored target poses and the
pinned model download are the only inputs, and no weights or raw tensor dumps are committed), and
**they still fail some of the review's section 9.3 geometric checks** (the vault-box centreline
and glide air, the foot dips, the hips-early frames and the hand-on-box bar; the per-subject table
is in [motionbricks-demos.md](motionbricks-demos.md#the-geometric-clip-checks)). The props are
**simple primitives placed for orientation, not real furniture**, and there is **no prop-contact
assertion or contact simulation**: the hands reach toward the vault-box height, the parkour clip's
tucked legs pass through the box volume during the leap, and the characters do not grip or push
any prop. **pose_puppet shows the ground penetration of its own clip**: the skinned mesh dips
0.41–0.62 m below y = 0 during the fall and get-up (the model has no foot IK; Seed-san's backpack
and hair tails make it the deepest), which is hidden by the opaque studio floor and excluded from
the silhouette margin (only vertices above the drawn floor are measured); the lying pose also
leaves the toes above the floor. These are presentation renders of generated clips, not quality
benchmarks: the measured validation record above is unchanged.

## Regenerating

All files this note quotes are committed: the three `.vrma` clips and `.expected.json` files under
`tools/unity-visual-check/Assets/VisualCheckData/`, the report and the MotionBricks GIFs here. The
generator is
deterministic; the test `UnityVisualCheckDataTests` re-checks the committed data against the
fixtures and the library. To rebuild from scratch:

```sh
dotnet run --project tools/visual-clip-generator -c Release
xvfb-run -a -s "-screen 0 1280x720x24" Unity -batchmode -projectPath tools/unity-visual-check \
  -executeMethod UnityVisualCheck.Editor.Harness.Run -logFile Logs/visual-check.log
```

The demo sequence renderer's spring-bone simulation is on by default (with the 0.3 `gravityPower`
override: `-vcSpringGravity 0` keeps the spring bones but leaves gravity off, the T-001264
numbers); pass `-vcSpringBones off` for the earlier rigid renders.
