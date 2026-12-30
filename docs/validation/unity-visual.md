# Unity visual validation

Measured on 2026-12-29 in a headless Unity project (`tools/unity-visual-check`): the same retargeted
clip is applied to three VRM characters of different proportions and both VRM versions, rendered,
and measured against the numbers this library predicts. It is the first measurement at **Level 3**
of [docs/MATH.md](../MATH.md) §11.0 (perceptual animation quality), and it is kept separate from the
Level 1–2 results: it measures geometry, contact and pixels in an engine, not naturalness. The
limits of that claim are stated under ["What it shows and does not show"](#what-it-shows-and-does-not-show).

**Reference note.** The committed clip data (`tools/unity-visual-check/Assets/VisualCheckData`
and `VisualCheckDataDemo`) was regenerated when the library's default SOMA rest reference changed
from SOMA-X v0.2.0 to the producer standard T-pose (MATH §3.4). Rotations are unchanged; root
translations scale with each character's hip-height ratio (+1.2–1.3%: the measured
`expectedRootScale` moved from 0.78551 / 0.92283 / 1.13253 to 0.79558 / 0.93466 / 1.14705 on
Seed-san / humanis-default / Sakurada_Fumiriya). The measurement below was re-run on 2026-12-29
with this data ([Re-run of 2026-12-29](#re-run-of-2026-12-29)): the world heights and root travel
moved by that amount, and the deepest root-dip mesh minima moved with them (−0.01588 → −0.01608 m
on Seed-san, −0.01859 → −0.01883 m on humanis-default, −0.02250 → −0.02279 m on
Sakurada_Fumiriya).

**Reference note.** The committed Seed-san demo clip data
(`VisualCheckDataDemo/Seed-san.vrma` and `.expected.json`) was regenerated when the
missing-`upperChest` rule changed (MATH §6.3 step 3, §10.2): the VRM `chest` now carries the SOMA
`Chest` delta and SOMA `Spine2` is folded into its local rotation. On the walk demo that changes
Seed-san's local rotations by up to 3.19° (neck) and joint positions by up to 6.1 mm; the check
clip data (`VisualCheckData`) and the other two characters are unchanged. The measurement below
was re-run on 2026-12-29 against the unchanged check clip data, so its Seed-san numbers do not
carry this delta; the walk demo render was regenerated from the current demo data in the
2026-12-29 walk media refresh (per-clip `--contact-ik` on, see
[Demo sequence render (README media)](#demo-sequence-render-readme-media)), so the walk frames
carry it. The MotionBricks GIFs were re-rendered from the regenerated clips with the current
library and the new cameras (see [MotionBricks demo GIFs](#motionbricks-demo-gifs)).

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

Run of 2026-12-29 (re-run; first run 2026-12-25): exit 0, `VISUAL-CHECK OK: 3 characters`,
`failures: []` in the report.

## Re-run of 2026-12-29

The measurement was re-run on 2026-12-29 against the current committed clip data; the numbers
throughout this document are from this run.

| Item | Value |
| --- | --- |
| Date | 2026-12-29 |
| Engine | Unity 6000.7.0f1 (Unity 6.7 LTS) Linux editor, `OpenGLCore` on `llvmpipe (LLVM 20.1.2, 256 bits)` under `xvfb-run` |
| Data | `tools/unity-visual-check/Assets/VisualCheckData` at commit `a7077e8`; the check clip data and `source-clip.json` were last regenerated in commit `578c4a7` |
| Command | the `Harness.Run` command under ["What was run"](#what-was-run) (editor binary of Unity 6000.7.0f1) |
| Result | exit 0, `VISUAL-CHECK OK: 3 characters`, `failures: []`; `report.json` rewritten and committed with this change; the 15 capture PNGs rewritten on disk and left untracked (removed from the repository in initial visual-harness) |
| Tests | `dotnet test -v q` (SDK 10.0.405): 462 passed, 0 failed, 0 skipped |

What moved relative to the 2026-12-25 run:

- The rest-reference change raised each character's root scale by 1.28% (0.78551 →
  0.79558 on Seed-san, 0.92283 → 0.93466 on humanis-default, 1.13253 → 1.14705 on
  Sakurada_Fumiriya), so the root-dip minima deepened by the same factor: foot-contact minimum
  gap −0.01571 → −0.01591 m (Seed-san), −0.01846 → −0.01869 m (humanis-default), −0.02265 →
  −0.02294 m (Sakurada_Fumiriya); skinned-mesh minimum −0.01588 → −0.01608 m (Seed-san),
  −0.01859 → −0.01883 m (humanis-default), −0.02250 → −0.02279 m (Sakurada_Fumiriya).
- The humanis-default mesh minimum moved from frame 56 to frame 60, and its foot min gap frame
  moved to 60 for all four contact joints (from frames 52–57).
- Joint positions stay sub-micrometre on Seed-san and Sakurada_Fumiriya and 2.6e-6 m on
  humanis-default; the worst joint/frame moved to leftMiddleDistal @ 6 on Seed-san (was @ 23) and
  leftLittleDistal @ 13 on Sakurada_Fumiriya (was leftRingDistal @ 6). The pose delta stays far
  inside the 0.5° bar (worst 3.4e-5°).
- Capture character-pixel counts moved with the new rest data (29 281 … 45 456 → 27 392 … 41 330);
  all 15 captures still pass the silhouette, border and magenta checks.
- The earlier pass `upperChest` change touched `VisualCheckDataDemo/Seed-san` only, and the walk demo
  data refresh in `a7077e8` (`--contact-ik` on, per-clip default) also touches
  `VisualCheckDataDemo` only; this harness reads `Assets/VisualCheckData` (`-vcData` defaults to
  it), so the measurement above is unaffected by either.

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
| Seed-san | 51 / 51 | 5.3e-7 | 1.3e-7 | leftMiddleDistal @ 6 | 3.3e-5 | 1.0e-5 |
| humanis-default | 54 / 54 | 2.6e-6 | 2.0e-7 | leftToes @ 44 | 3.4e-5 | 1.2e-5 |
| Sakurada_Fumiriya | 54 / 54 | 2.9e-7 | 5.2e-8 | leftLittleDistal @ 13 | 9.8e-6 | 1.8e-7 |

(The pose-delta columns are the report's worst and mean angles; the pose bar is 0.5° and all three
rigs are at most 3.4e-5°, which the harness's console line prints as `0.0000`. The angle is
computed with an `atan2` form so that it does not sit on the `acos` floor.) The loop Unity ↔ this
library's math closes to sub-micrometre joint positions on all three rigs.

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
| Seed-san | leftFoot / leftToes | 36 | 0.00000 | −0.01591 @ 56 | +0.29093 @ 44 |
| Seed-san | rightFoot / rightToes | 48 | 0.00000 | −0.01591 @ 52 | +0.16829 @ 56 |
| humanis-default | leftFoot / leftToes | 36 | 0.00000 | −0.01869 @ 60 | +0.29444 @ 44 |
| humanis-default | rightFoot / rightToes | 48 | 0.00000 | −0.01869 @ 60 | +0.16670 @ 56 |
| Sakurada_Fumiriya | leftFoot / leftToes | 36 | 0.00000 | −0.02294 @ 56 | +0.40693 @ 44 |
| Sakurada_Fumiriya | rightFoot / rightToes | 48 | 0.00000 | −0.02294 @ 52 | +0.21953 @ 56 |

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
| Seed-san | 5 / 34059 | −0.00017 | −0.01608 @ 52 | 60 | 11 |
| humanis-default | 3 / 18401 | −0.00013 | −0.01883 @ 60 | 60 | 11 |
| Sakurada_Fumiriya | 3 / 29352 | +0.00015 | −0.02279 @ 56 | 11 | 11 |

Mesh minimum per phase — minimum and maximum over the frames of the phase:

| phase | Seed-san | humanis-default | Sakurada_Fumiriya |
| --- | --- | --- | --- |
| rest (0–5) | −0.00017 | −0.00013 | +0.00015 |
| arm_raise (6–23) | −0.00017 | −0.00013 | +0.00015 |
| head_nod (24–35) | −0.00017 | −0.00013 | +0.00015 |
| knee_lift (36–47) | −0.00017 | −0.00013 | +0.00015 |
| root_step (48–60) | −0.01608 @ 52 … +0.03522 @ 54 | −0.01883 @ 60 … +0.03143 @ 54 | −0.02279 @ 56 … +0.04154 @ 54 |

The rest values reproduce the accessor-based mesh minima of [docs/MATH.md](../MATH.md) §11.1
(−0.000170, −0.000135, +0.000150 m) to 0.1 mm. In the first four phases no vertex is more than
0.17 mm below zero (the rest sole itself); the 11 frames below −1 mm are exactly the root-advance
frames, where the clip's deliberate −0.02 m root dip pushes the planted foot through the plane by
`0.02 × root scale` (0.0159 / 0.0187 / 0.0229 m — the measured foot-gap minima above; the mesh
minima are 0.00017 / 0.00013 m deeper on Seed-san and humanis-default and 0.00015 m shallower on
Sakurada_Fumiriya, the rest sole offset).

**Contact and penetration misses this clip exposes** (all properties of the synthetic clip, which has
no foot IK — stated so the numbers are not read as a solver result):

- feet slide during the root advances (state MOVING/ELEVATED; the clip translates the root
  rigidly and never re-plants a foot);
- between the two leg lifts (frame 54) **both** feet are off the ground — the mesh minimum rises
  to +3.1 … +4.2 cm, i.e. the character floats mid-stride;
- the root dip pushes the planted foot 1.6–2.3 cm below y = 0 for 11 frames;
- `Seed-san` and `humanis-default` already rest 0.17 mm and 0.13 mm below zero (a rest-pose
  property of those fixtures, not a pose miss).

## Frames

Each capture frame was rendered into the same 1280 × 720 image space: the five per character
show the poses at rest (frame 3), arm raise (15), head nod (30), knee lift (46) and root step (56).
Character pixels are counted against a character-free reference render of the same camera; "magenta"
counts missing-material pixels. The harness writes the 15 capture PNGs into this folder on every
run and they stay untracked — the earlier stills were removed when the MotionBricks demo GIFs
replaced them (see [MotionBricks demo GIFs](#motionbricks-demo-gifs)); the table below and
[`report.json`](unity-visual/report.json) are the committed record.

| Character | capture | frame | character pixels | share | bbox x / y (px) | border | magenta | pose vs rest (°) |
| --- | --- | ---: | ---: | ---: | --- | --- | ---: | ---: |
| Seed-san | rest | 3 | 39 073 | 4.24 % | 396–936 / 103–556 | no | 0 | 0 |
| Seed-san | arm raise | 15 | 39 221 | 4.26 % | 396–936 / 103–627 | no | 0 | 70 |
| Seed-san | head nod | 30 | 38 139 | 4.14 % | 396–936 / 103–545 | no | 0 | 42 |
| Seed-san | knee lift | 46 | 38 250 | 4.15 % | 396–936 / 103–556 | no | 0 | 70 |
| Seed-san | root step | 56 | 40 803 | 4.43 % | 412–971 / 87–553 | no | 0 | 45 |
| humanis-default | rest | 3 | 39 764 | 4.31 % | 422–787 / 111–587 | no | 0 | 0 |
| humanis-default | arm raise | 15 | 40 043 | 4.34 % | 422–703 / 111–629 | no | 0 | 70 |
| humanis-default | head nod | 30 | 39 662 | 4.30 % | 422–787 / 111–578 | no | 0 | 42 |
| humanis-default | knee lift | 46 | 38 616 | 4.19 % | 422–787 / 111–587 | no | 0 | 70 |
| humanis-default | root step | 56 | 41 330 | 4.48 % | 444–826 / 89–586 | no | 0 | 45 |
| Sakurada_Fumiriya | rest | 3 | 28 413 | 3.08 % | 425–779 / 110–577 | no | 0 | 0 |
| Sakurada_Fumiriya | arm raise | 15 | 28 890 | 3.13 % | 425–700 / 110–627 | no | 0 | 70 |
| Sakurada_Fumiriya | head nod | 30 | 28 276 | 3.07 % | 425–779 / 110–569 | no | 0 | 42 |
| Sakurada_Fumiriya | knee lift | 46 | 27 392 | 2.97 % | 425–779 / 110–577 | no | 0 | 70 |
| Sakurada_Fumiriya | root step | 56 | 27 505 | 2.98 % | 448–819 / 89–575 | no | 0 | 45 |

("pose vs rest" is the largest angle of any joint's pose delta from the loaded rest pose in that
frame: 70° on the upper/lower arm and hand chain, 42° on the head, 70° on the upper leg, 45° on the
upper leg in the step — the sanity statement that the frame carries the retargeted pose and not
the rest pose.)

## What it shows and does not show

**Shows.** On three rigs of 1.58–1.92 m spanning both VRM versions, in Unity 6000.7.0f1 with UniVRM
0.131.4, the clip this library retargets lands the humanoid bones within 2.9e-7 … 2.6e-6 m of the
library's own forward kinematics on every frame, and the applied pose delta equals the exported one
to at most 3.4e-5° (bar 0.5°). The loaded rigs' rest poses match the canonical rest
to ≤ 3.8e-7 m; the skinned-mesh rest minimum matches MATH-EVIDENCE §11.1's accessor numbers to 0.1 mm. The
planted feet hold their rest height to the printed 1e-5 m, the mesh drops below −1 mm only in the
frames the clip's root dip asks for, and all 15 captures carry the character (27 392 … 41 330
character pixels) with no border clipping and no missing-material pixels.

**Does not show.**

- **One synthetic clip.** 61 frames at 30 fps in SOMA space, authored by hand. No real motion clip,
  no motion-capture take, no generated (SOMA model) motion; a different clip exercises different
  reaches and a different root path.
- **No naturalness claim.** Timing, style, plausibility and the *look* of the pose are not scored;
  the frames and numbers are a geometry and contact check, not a visual-quality verdict.
- **No foot IK and no contact solving in this harness.** The harness applies the plain transfer
  (no `ContactIkOptions`); the opt-in foot-contact solve is measured in
  [foot-contact.md](foot-contact.md). Contact is measured against each rig's rest foot height,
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
render (`-vcSpringBones off` renders the spring-bone joints rigid). The committed media are
rendered with the local Obi skirt cloth on humanis-default (`-vcSkirtCloth obi`, see "Obi skirt
cloth (local only)" below): the skirt is cloth, the sleeve, bust and hair spring bones stay on.

```sh
# author and retarget the demo clip onto the three fixtures (writes Assets/VisualCheckDataDemo;
# --contact-ik is the walk demo's per-clip default, see docs/validation/foot-contact.md)
dotnet run --project tools/visual-clip-generator -c Release -- \
  --clip tools/visual-clip-generator/source-clip-demo.json \
  --out tools/unity-visual-check/Assets/VisualCheckDataDemo \
  --contact-ik

# render 1920 x 1080 PNG frames for all three characters (about a minute on llvmpipe; the
# committed walk media use -vcDirection 0.80,0.10,0.60 -vcDistance 4.2 -vcStripes off and, with
# a local Obi 7.2 install, -vcSkirtCloth obi -job-worker-count 1)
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

Run of 2026-12-27 (Obi skirt cloth): exit 0, `SEQUENCE OK: 3 characters`, 91 frames each, with
`-vcSkirtCloth obi -job-worker-count 1` at the same 4.2 m camera (the local Obi 7.2 skirt cloth on
humanis-default, its 18 skirt spring joints held, the other spring bones on with
`-vcSpringGravity 0.3`). Mesh
minimum y −0.00046 m (Seed-san), −0.00509 m (humanis-default) and −0.00755 m (Sakurada_Fumiriya),
no magenta pixels, minimum viewport margin 0.031 / 0.045 / 0.039, frame 0 character pixels
141 430 / 110 403 / 133 860. Seed-san and Sakurada_Fumiriya are unchanged (±1 px, no skirt);
humanis-default is 4 828 px smaller than in the spring-bone render because the cloth skirt hangs
closer to the legs. humanis-default's cloth: 1848 particles (212 held by dynamic pin constraints;
the subdivided 1869-vertex / 3520-triangle mesh), 1812 solver steps (12 substeps × 1/30 s), 60
warm-up frames before frame 0, max particle
displacement 0.232 m @ frame 48, p99 0.193 m, mean 0.101 m, 1118 collider contacts in the last step,
94 body overlap samples (0 pinned / 94 simulated, worst simulated −0.014 m @ 14), 1 obstacle (the
floor), 0 prop/floor overlap samples (the skirt stays 0.50–0.86 m above the floor), mesh-surface
overlap samples 245 (39 pinned / 206 simulated), 0 deeper than 1 cm (worst 0.0100 m @ 14
leftUpperLeg; 2103 overlaps, 9 deeper than 1 cm, worst 0.0126 m), 0 hand or forearm
samples. The README media are these frames: `demo-walk.gif` 4.71 MB (960 × 480, 90 frames),
`demo-walk-single.gif` 1.82 MB (960 × 540, 90 frames), `demo-walk.mp4` 0.71 MB,
`demo-walk-poster.png` 0.38 MB.

Run of 2026-12-27 (joint/palm/pelvis proxy re-render): exit 0, `SEQUENCE OK: 3 characters`, 91 frames each — the
same numbers as the fine-mesh cloth run above (245 mesh-surface overlap samples, 0 deeper than 1 cm, worst
0.0100 m @ 14 leftUpperLeg, 1118 collider contacts, 1848 particles), because joint/palm/pelvis proxy creates no
new collider: the nine joint / palm / pelvis proxies it measures from the mesh (elbow 0.065 m,
wrist 0.066 m, palm 0.039 m, knee 0.058 m, pelvis 0.164 m on humanis-default) were rejected on the
probes (see "Joint, palm and pelvis proxies" below). What is new in the reports is the
synchronisation proof (`syncChecks` 1001 on walk; `syncStaleReads` 0; the largest same-frame
distance between a collider read-back — transform, `CapsuleCollider.bounds`, `colliderTransforms`,
`colliderAabbs` — and the bones is 3.0e-8 m) and the proxy measurements (`jointProxies` 9 measured,
`jointProxyColliders` 0, rest-pose coverage 2 155 / 2 869 = 75.1 %). The re-encoded media:
`docs/media/demo-walk.gif` 4.75 MB (960 × 480, 90 frames), `demo-walk-single.gif` 1.82 MB,
`demo-walk.mp4` 0.71 MB, `demo-walk-poster.png` 0.38 MB; the three MotionBricks GIFs and MP4s are
byte-identical to the fine-mesh cloth encode (4.76 / 4.84 / 4.34 MB and 1.69 / 2.60 / 1.05 MB).

Run of 2026-12-29 (walk demo media refresh to the per-clip default, IK on): exit 0,
`SEQUENCE OK: 3 characters`, 91 frames each, rendered with `-vcSkirtCloth obi -vcSpringGravity 0.3
-job-worker-count 1` at the same 4.2 m camera from the walk demo clip data regenerated with
`--contact-ik` (`tools/visual-clip-generator --clip tools/visual-clip-generator/source-clip-demo.json
--out tools/unity-visual-check/Assets/VisualCheckDataDemo --contact-ik`; the `.vrma` and
`.expected.json` files keep their names, 91 samples each). The solve changes only the leg chains
and the root height: root y shifts by −0.00063 to +0.00170 m (Seed-san), +0.00001 to +0.00280 m
(humanis-default) and 0.00000 to +0.00302 m (Sakurada_Fumiriya), the root travel is unchanged, and
the largest joint position change is 23.3 / 13.8 / 15.7 mm (frame 16 leftLowerLeg, frame 17
leftLowerLeg, frame 85 rightFoot). Mesh minimum y −0.000375 m (Seed-san), −0.003877 m
(humanis-default) and −0.005855 m (Sakurada_Fumiriya) (IK off: −0.00046 / −0.00509 / −0.00755 m),
no magenta pixels, minimum viewport margin 0.031 / 0.045 / 0.039, frame 0 character pixels
141 437 / 110 392 / 133 860, frame-0 silhouette 69.6 / 75.4 / 86.0 % of the 1080-px pane height.
humanis-default's cloth: 1848 particles (212 held by dynamic pin constraints), 1812 solver steps,
max particle displacement 0.234 m @ frame 48, p99 0.194 m, mean 0.101 m, 100 body overlap samples
(worst simulated −0.015 m @ 14), mesh-surface overlap samples 250 (36 pinned / 214 simulated) in 7
frames (13..84), 9 deeper than 1 cm (worst 0.0112 m @ 14 leftUpperLeg), 0 deeper than 2 cm, 0 hand
or forearm samples, `syncStaleReads` 0 (`syncChecks` 1001, `syncMaxColliderToBoneM` 1.5e-8 m). The
re-encoded media: `docs/media/demo-walk.gif` 4,787,177 bytes (960 × 480, 90 frames, 30 fps, sha256
`7f7696d89e13ef584eb57bf2ead5dbabb002f76bb81b0d4084e7760993d7da5f`), `demo-walk-single.gif`
1,825,780 bytes (960 × 540, 90 frames, sha256
`4b7d8951e5665b35dfcd4b765dbbfb2907db3835e28a58e7e83f0cc7580e8294`), `demo-walk.mp4` 712,005
bytes (1920 × 1080, 90 frames, sha256
`653d0d5b5f0287c54f08d056f026f5c0badec6ecb63a241e410d0a17c7ed535a`) and `demo-walk-poster.png`
384,054 bytes (1440 × 720, sha256
`eb0714f1fe4c1f9e302f284a94ecaca569dc7d7b25fbf2860ec46289e0db0b82`). The three MotionBricks demo
clips stay IK off: their GIFs, MP4s and sequence reports are unchanged (byte-identical).

## Validation scenarios for the Obi skirt cloth

Four synthetic validation scenarios (61 frames at 30 fps; authored from
[`tools/visual-clip-generator/scenario-clips/`](../../tools/visual-clip-generator/scenario-clips/),
described in the clip generator README) exercise the local Obi 7.2 skirt cloth rig on
humanis-default:

- `arms_crossing` — both hands sweep across the front of the skirt and cross at the centre;
- `hand_on_thigh` — the right hand presses the skirt against the right thigh and holds;
- `sit_on_floor` — standing → crouch → seated on the floor: legs forward, pelvis upright with the
  torso reclined 52° through the spine, hands beside the hips (skirt drapes over the legs and the
  floor);
- `stand_up` — the reverse: seated → crouch → standing.

Each clip was retargeted onto humanis-default and rendered with the demo sequence renderer at
1920 × 1080, `-vcSkirtCloth obi -vcSpringGravity 0.3 -vcCharacter humanis-default -vcStripes off
-job-worker-count 1`: the two standing clips at the default 4.4 m camera, `sit_on_floor` and
`stand_up` at `-vcDistance 5.8` so the low seated silhouette keeps the 2 % viewport margin (the
runs at 4.4 m left the margin at frames 31–60 / 0–16, viewport margin 0.010–0.019). The two
seated scenarios are rendered with `-vcClothContactPasses 2` (see "Round 9" below); the two
standing scenarios and the demo clips run at the default 1 contact pass. The reports are
[`unity-visual/scenario-*.sequence-report.json`](unity-visual/).

**Acceptance thresholds** (stated before the runs, applied to all four): no non-finite particle
samples; no mesh-surface sample deeper than 1 cm into a body capsule and worst depth ≤ 1 cm; no
sequence failures; max cloth edge stretch ≤ 20× rest; arm-end capsule motion per substep ≤ 1×
particle radius (4 mm) and ≤ 1× the minimum rest edge (10.6 mm); swept-segment/edge crossings 0;
mean solve ≤ 50 ms/frame; for the two hand scenarios an arm-end contact run ≥ 5 frames. PASS when
every threshold holds, FAIL otherwise.

| Scenario | Surface samples > 1 cm / total / worst depth | Arm-end contact frames (longest run) | Drape frames / lap / floor | Max edge stretch | Arm-end per-substep move (× particle radius, × min rest edge) | Sweep crossings | Solve mean ms/frame | Failures | Verdict |
| --- | --- | --- | --- | ---: | --- | ---: | ---: | --- | --- |
| arms_crossing | 0 / 0 / — | 26 (9, frames 52–60) | — | 1.52 @ 27 | 0.0030 m (0.75×, 0.28×) | 0 (34 near frames, 1.42 M edge tests) | 34.5 | 0 | **PASS** |
| hand_on_thigh | 0 / 0 / — | 34 (9, frames 12–20) | — | 1.51 @ 27 | 0.0036 m (0.89×, 0.34×) | 0 (51 near frames, 1.86 M edge tests) | 33.7 | 0 | **PASS** |
| sit_on_floor | 0 / 0 / — (min clearance 0.0043 m @ 0 rightHand) | 5 (5, frames 0–4) | — | 1.42 @ 45 | 0.0036 m (0.90×, 0.34×) | 0 (5 near frames, 0.21 M edge tests) | 40.2 | 0 | **PASS** |
| stand_up | 0 / 0 / — (min clearance 0.0045 m @ 40 leftUpperLeg) | 5 (5, frames 56–60) | — | 1.52 @ 52 | 0.0036 m (0.90×, 0.34×) | 0 (6 near frames, 0.25 M edge tests) | 39.9 | 0 | **PASS** |

Reading the table:

- **Arm-end overlap frames are 0 in every scenario** (the existing fine-mesh cloth arm-end overlap metric
  counts surface samples inside a hand or forearm capsule): the cloth is pushed by the hand
  without being penetrated. What the hand scenarios do show is **contact**: a frame counts as arm
  contact when an arm-end capsule comes within 0.008 m of a cloth surface sample (particle radius
  plus contact slack). `arms_crossing` touches the cloth on 26 frames (longest run 9, frames
  52–60 as the hands return to the sides; mid-crossing the hands pass in front of the skirt at a
  clearance of 6–15 cm and do not touch it), `hand_on_thigh` on 34 frames (longest run 9, frames
  12–20; during the hold the clearance oscillates 0.005–0.026 m as the cloth slips around the
  hand, so contact is intermittent rather than a steady press). The two seated scenarios count the
  standing rest frames only (`sit_on_floor` 0–4, `stand_up` 56–60), where the hands hang beside
  the skirt; the seated pose's hands are 0.19 m above the floor beside the hips and do not touch
  the cloth.
- **All four scenarios pass** (motionbricks-demo round 9): no penetration, no failures, low edge stretch,
  per-substep arm-end motion below both the particle radius (4 mm) and the minimum rest edge
  (10.6 mm), no swept-segment crossings, solve below 50 ms/frame.
- **Floor contact and cloth tearing (validation-scenario → motionbricks-demo).** `sit_on_floor`: surface samples
  inside a body capsule 4 278 (2 804 deeper than 1 cm, worst 0.084 m into hips at frame 33, edge
  stretch 17.70×, edges over 1.5× / 2× rest 463 / 350) → **0** (min clearance 0.0043 m, stretch
  1.42× @ 45, no edge over 1.5×); skinned/cloth mesh floor minimum −0.037 m @ 38 → −0.0007 m @ 3
  (the seated body rests on the floor: hips 0.151 m, thigh capsule underside 0.017 m); prop/floor
  overlap samples 155 in 5 frames (worst 0.041 m @ 38 floor) → 5 samples in 2 frames (43–44, worst
  0.0024 m @ 44); body overlap samples 944 in 9 frames (worst −0.078 m @ 35) → 0; particle height
  range −0.037..0.837 → 0.0016..0.879 m; waistband max displacement 0.382 → 0.165 m, max
  particle displacement 0.575 @ 37 → 0.434 @ 60 m. `stand_up`: surface 2 583 (604 deeper than
  1 cm, worst 0.048 m @ 21 rightLowerLeg, stretch 19.71× @ 18, edges over 1.5× / 2× 1 546 / 537) →
  **0** (min clearance 0.0045 m, stretch 1.52× @ 52, 16 edges over 1.5×, none over 2×); mesh floor
  −0.295 m @ 4 → −0.0007 m @ 57; prop/floor 53 samples → 0; body overlaps 681 in 34 frames → 0;
  particle height range −0.295..0.643 → 0.005..0.896 m; waistband max displacement 0.887 →
  0.175 m, max particle displacement 1.064 @ 42 → 0.401 @ 1 m. The two standing scenarios are
  unchanged (`arms_crossing` / `hand_on_thigh` surface 0, stretch 1.52× → 1.52× / 1.51×, arm-end
  motion 0.75× / 0.89× the particle radius, zero failures).
- **Drape metric on the seated scenarios:** 0 lying frames. The drape summary samples only frames
  where the Hips and Chest joints are both below 0.250 m; with the pelvis upright (required to
  keep the pinned waistband ring above the floor) the seated chest joint is at 0.330 m, so the
  threshold is not reached (reclining the pelvis instead pitches the waistband ring 0.15–0.18 m
  below the floor and was the validation-scenario failure). The seated skirt's floor contact is measured by
  the prop/floor overlap line instead: 9 729 particle samples within 0.010 m of the floor and 5
  inside it (by at most 0.0024 m) on `sit_on_floor`, 9 050 near / 0 inside on `stand_up`.

**Fast-hand tunnelling check.** The rig sets each collider once per clip frame, before the 12
fixed solver substeps, so a collider is static during a frame's substeps; the reported per-substep
displacement is the equivalent of the frame-to-frame arm-end capsule motion divided by the
substeps. New fields: `armEndMaxFrameMoveM` (+ frame, collider), `armEndWorstSubstepMoveM`,
`armEndSubstepOverParticleRadius`, `restEdgeMinM` / `restEdgeMedianM` (0.0106 / 0.0173 m) and
`armEndSubstepOverRestEdgeMin/Median`, plus a direct **swept-segment / edge test**: on every frame
where an arm-end capsule axis passes within 0.06 m of a cloth vertex (`armSweepNearFrames`), the
capsule axis swept from the previous frame's segment to this frame's segment forms a quad; every
fine cloth triangle edge is tested against it (Möller–Trumbore segment–triangle,
`armSweepEdgeTests`), and a hit is counted in `armSweepCrossings` (with the first crossing's frame
and collider). Result: **0 crossings in all four scenarios**. In all four the per-substep
arm-end motion is below the particle radius (0.75× / 0.89× / 0.90× / 0.90×) and below the minimum
rest edge (0.28× / 0.34× / 0.34× / 0.34×), so a single substep cannot carry a hand capsule past a
cloth particle or a cloth edge: **no tunnelling is possible in any of the four clips**. The two
seated scenarios reached this in motionbricks-demo by lengthening the sit/stand transition to 42 frames
(0.0122 / 0.0108 m per substep = 3.06× / 2.70× the radius and 1.15× / 1.02× the
minimum rest edge on a 26-frame transition) — see "Round 9" below.

**Solver cost.** Wall time of the cloth solve (`StartSimulation` + `CompleteSimulation`) per
frame, 1848 particles, 3520 triangles, 12 substeps, 61 frames plus a 60-step warm-up (the two
seated scenarios run each clip step as two half-steps, `-vcClothContactPasses 2`):

| Scenario | mean ms/frame | min @ frame | max @ frame | warm-up 60 steps total / per step |
| --- | ---: | --- | --- | --- |
| arms_crossing | 34.5 | 31.8 @ 32 | 45.8 @ 1 | 2 483 ms / 41.4 ms |
| hand_on_thigh | 33.7 | 31.6 @ 42 | 38.6 @ 31 | 2 493 ms / 41.6 ms |
| sit_on_floor | 40.2 | 36.4 @ 9 | 48.4 @ 60 | 2 701 ms / 45.0 ms |
| stand_up | 39.9 | 35.1 @ 52 | 48.8 @ 9 | 2 871 ms / 47.9 ms |

(Those are the validation-scenario run's timings. The self-collision refresh of the committed scenario reports
re-measures the same cloth at 34.0 / 33.8 / 40.2 / 40.2 ms/frame mean and 41.2 / 41.4 / 44.7 /
47.0 ms per warm-up step for arms_crossing / hand_on_thigh / sit_on_floor / stand_up; both runs
are the same order of magnitude and the cloth numbers are identical.)

New report fields: `solveFrames`, `solveSubsteps`, `solveTotalMs`, `solveMeanMsPerFrame`,
`solveMinMsPerFrame` / `solveMinMsFrame`, `solveMaxMsPerFrame` / `solveMaxMsFrame`, `solveWarmupMs`,
`solveWarmupSteps`, `solveWarmupMeanMsPerStep`; log lines `SKIRT-CLOTH solve cost: …`,
`SKIRT-CLOTH fast-hand tunnelling check: …` and `SKIRT-CLOTH arm-end contact: …`.

**Round 9: the two seated scenarios pass.** Three changes, each measured:

1. **Authored clips** (`tools/visual-clip-generator --author-scenarios`; `ScenarioClips.cs`):
   - *Grounding calibrated on humanis-default.* The pose's rest-normalised rotations are applied to
     the humanis-default skeleton (the same forward kinematics the retarget performs; the clip
     rotations were verified against `humanis-default.expected.json` to 1e-6 m on the body chain)
     and the lowest of the fixture's measured rest-mesh contact proxies is set on y = 0: the shoe
     sole corners (heel and ball on the foot bone, blended 0.86 / 0.14 into the shin and 0.68 /
     0.32 into the toes; the toe tip on the toes bone), the pelvis underside (crotch on Hips; back
     of the pelvis 0.523 Hips / 0.477 upper leg) and the thigh and shin radial profiles (ten
     spheres along each bone segment, radius 0.051–0.090 m thigh and 0.043–0.085 m shin, measured
     from the skin mesh). The previous SOMA-space capsule proxies put the seated humanis-default
     legs at +0.039 m and the pitched-foot sole 0.013–0.028 m below the floor.
   - *Seated pose.* Pelvis upright (`HipsPitch 0`), torso reclined 52° through the spine, head
     pitched 40°, legs forward (thighs (0.12, −0.02, 0.99), shins (0.05, 0, 0.999), feet toes-up
     (0.04, 0.42, 0.91)), hands beside the hips; grounding rests the shoe heel at 0.000 m and
     sets the seated hips at 0.151 m, the thigh capsule underside at 0.017 m. An upright pelvis
     is what keeps the pinned waistband ring above the floor: a reclined pelvis (validation-scenario pitch
     −52°) swings the ring — whose front and back chains hang from the upper-leg bones — 0.18 m
     below the floor while the pins target the Hips-rigid ring, which was the source of the
     0.084 m cloth-into-body overlaps and the 17.7× tearing.
   - *Timelines.* `sit_on_floor`: rest 0–2, crouch at 14, seated at 56, hold to 60; `stand_up`:
     seated 0–4, crouch at 46, rest at 58, hold to 60. The 42-frame sit/stand transition (was 26)
     is the longest that fits the 61-frame clip and the slowest the clip can be: the 0.78 m
     shoulder drop peaks at 0.0430 m/frame = 3.59 mm/substep (0.90× the 4 mm particle radius,
     0.34× the 10.6 mm minimum rest edge) on a 12-frame rest↔crouch segment (3.14 mm/substep).
     The two standing scenarios' clips changed only by the grounding (root offset −0.5 mm).
2. **Initial particle positions on the floor plane** (local rig `InitialiseParticles`): a particle
   whose rigid skinned position is below the floor plane — the seated pose's skinned skirt hem
   reaches 0.18 m below it — is started at the floor standoff (particle radius + collider
   thickness, 0.006 m) instead of below it. With the 0.2 m thick floor collider (`FloorCollider`,
   unchanged) a particle below −0.1 m is nearer the box's bottom face and was pushed out under
   the floor, which was the validation-scenario `stand_up` mesh-floor failure (−0.295 m @ 4). The clamp only
   applies to particles that start below the floor, so the demo clips and the two standing
   scenarios are unchanged. A 2.0 m thick floor was tried instead and rejected: it changes the
   floor collider's broadphase ordering and with it `pose_puppet` (surface 0 → 10 samples, drape
   37.19 / 59.67 % → 37.09 / 59.66 %, prop/floor worst 0.0563 → 0.0601 m).
3. **Contact passes** — new option `-vcClothContactPasses <1..4>` (default 1; seam
   `SkirtCloth.ContactPasses`, report field `contactPasses`). Obi generates collider contacts
   once per solver step from the positions at its start and keeps them fixed through the
   substeps; a value of 2 runs the clip step as two half-steps of `Substeps / 2` substeps (same
   12 substeps and 1/360 s substep) and refreshes the contacts mid-step. Measured on
   `sit_on_floor` with the new clip: with 1 pass the skirt hem — released from the thighs around
   frame 35, falling at 2.2 m/s into frame 42 — is 0.030 m below the floor at frame 42 (probe:
   107 particles below y = 0.004, lowest 0.030 m at vy −2.2 to −2.65 m/s; prop/floor 144 samples
   in 4 frames worst 0.034 m @ 42; sequence failure mesh floor −0.030 m); with 2 passes the
   same probe reads 2 near-floor particles at frame 42 and prop/floor 5 samples in 2 frames
   (43–44), worst 0.0024 m @ 44, mesh floor −0.0007 m @ 3, edge stretch 1.42× @ 45 → PASS. The
   contact pass count is not free on the demo clips (measured with 2 passes and the 2.0 m floor
   of item 2, rejected): `pose_puppet` 0 → 14 surface samples (5 deeper than 1 cm), stretch
   7.63× → 10.21×, drape 37.19 / 59.67 % → 36.1 / 57.6 %; `moving_chair` 52 → 37 samples deeper
   than 1 cm, stretch 5.92× → 7.85×, prop/floor 119 → 405 samples; so the demo clips and the two
   standing scenarios keep 1 pass and the two seated scenarios use 2. Collision iterations 6 vs
   8 on `sit_on_floor` (1 pass): identical (144 samples, −0.0304 m, solve 38.61 vs 38.59 ms) →
   6 kept. Substeps stayed 12 (substep length unchanged; 14 substeps would add ~17 % to the
   solve, 40.2 → ~47 ms by the substep count, and would not address the once-per-step contact
   generation). No stretch-compliance or pin-compliance change was needed: with the upright
   pelvis and the slower transition the cloth stretches 1.42× / 1.52× against the 20× bar.

The two seated scenarios' before → after numbers are in the table above; the render commands are
the validation-scenario ones plus `-vcClothContactPasses 2` (README, scenario section).

**Demo-clip regression check (final rig).** The four demo clips were re-rendered with
the round-9 rig (`-vcSkirtCloth obi -vcSpringBones on -vcSpringGravity 0.3 -job-worker-count 1`,
the README commands): `walk` 245 surface samples / 0 deeper than 1 cm / worst 0.0100 m @ 14,
stretch 1.57× @ 67, 94 body overlap samples, 1 118 collider contacts, `SEQUENCE OK: 3`;
`moving_chair` 1 045 / 52 / 0.0145 m @ 112 rightHand, stretch 5.92× @ 113, prop/floor 119 samples
worst 0.0116 m @ 184 chair_a_seat, arm-end 26 frames / 858 samples / 48 deeper than 1 cm /
longest run 19 f (108–126), 2 failures; `parkour` 1 906 / 555 / 0.0370 m @ 284 rightHand, stretch
14.17× @ 324, prop/floor 145 samples worst 0.0275 m @ 280 vault_box, arm-end 43 frames / 252
samples / 106 deeper than 1 cm / longest run 29 f (296–324), 15 failures; `pose_puppet` 0 / 0,
stretch 7.63× @ 85, drape 74 lying frames 80–153, lap contact 37.21 % (fine-mesh cloth 37.19 %), floor
contact 59.67 % (59.67 %), prop/floor 1 844 samples worst 0.0563 m @ 85 floor (fine-mesh cloth 1 850),
3 failures. Every fine-mesh cloth number reproduces exactly except `pose_puppet`'s prop/floor samples
(1 850 → 1 844), collider contacts (844 → 843) and lap contact (37.19 → 37.21 %). A self-collision
rerun of the same commit reports `pose_puppet` at 1 850 / 844 / 37.19 % (twice, deterministic),
so those three small differences did not reproduce; the other three clips reproduce exactly. The
self-collision refresh of `motionbricks-*.sequence-report.json` carries the rerun numbers (1 850 /
844 / 37.19 %, floor 59.67 %) and the new report fields.

## MotionBricks demo GIFs

The three MotionBricks-generated clips in
[`tools/visual-clip-generator/demo-clips/`](../../tools/visual-clip-generator/demo-clips) (pose_puppet
229 frames, moving_chair 280 frames, parkour 411 frames at 30 fps; generation and verdicts in
[motionbricks-demos.md](motionbricks-demos.md)) were retargeted onto the same three characters and
rendered with the demo sequence renderer at 1920 × 1080, 4× MSAA, linear colour space and the
tuned MToon look described in the tool README, at the closer cameras of the camera pass below
(5.1 m for moving_chair and parkour, 5.6 m for pose_puppet), then encoded to a three-up GIF
(Seed-san | humanis-default | Sakurada_Fumiriya: 960 × 480 at 30 fps and 48 colours for
pose_puppet, 960 × 480 at 20 fps and 48 colours for moving_chair, 720 × 360 at 20 fps and 40
colours for parkour, each under 5 MB). The VRM spring-bone simulation is on for every clip
(`-vcSpringBones on`, the sequence renderer's default) with the spring-gravity override described
below (`-vcSpringGravity`, default 0.3). The committed GIFs were re-rendered on 2026-12-30
(smoother pose_puppet and floor-clamp & behaviour-map sweep; see the dated sections at the end):
`pose_puppet` from the 385-frame clip data regenerated with the floor-clamp pass (`--floor-clamp`,
clamp alone) with the local Obi skirt cloth on humanis-default (`-vcSkirtCloth obi`: the skirt's 18
spring joints are held, the sleeve, bust and hair springs stay on — see "Obi skirt cloth" below);
`parkour` from clip data regenerated with `--floor-clamp` (clamp alone) and the VRM
spring-bone skirt (`-vcSkirtCloth off`, no cloth solver); `moving_chair` is unchanged from the
fine-mesh cloth render (`--floor-clamp` was measured and rejected on Obi cloth penetration guards in
floor-clamp & behaviour-map sweep). The table summarizes those renders (`pose_puppet` row keeps its floor-clamp re-render 229-frame
numbers here; its 385-frame smoother pose_puppet update is in the smoother pose_puppet section below):

| Clip | GIF | Frames | Size | Frames per character | Character margin min | Prop margin min | Mesh min y (Seed / humanis / Sakurada) | Magenta |
| --- | --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| pose_puppet | [`motionbricks-pose-puppet.gif`](unity-visual/motionbricks-pose-puppet.gif) | 229 | 4.38 MB | 229 | 0.112 (Sakurada @ 172) | — (no props) | −0.6279 @ 98 / −0.0878 @ 141 / −0.0883 @ 41 | 0 |
| moving_chair | [`motionbricks-moving-chair.gif`](unity-visual/motionbricks-moving-chair.gif) | 280 | 4.76 MB | 280 | 0.077 (Sakurada @ 146) | 0.093 (Sakurada @ 0) | −0.0198 @ 55 / −0.0364 @ 118 / −0.0211 @ 163 | 0 |
| parkour | [`motionbricks-parkour.gif`](unity-visual/motionbricks-parkour.gif) | 411 | 4.82 MB | 411 | 0.131 (Seed-san @ 325) | −1.039 (Sakurada @ 1) | −0.0190 @ 41 / −0.0124 @ 172 / −0.0206 @ 321 | 0 |

The parkour prop margin is negative because the vault box is out of the frame at frame 1 (the far
prop leaves the frame at the ends of the closer follow-Z clip; the duck bar is out at frame 409).
The prop in use stays inside the 2 % margin: duck bar 0.092–0.348 at frames 143 and 184, vault box
0.068–0.096 at frame 296. The three-up GIFs hold 228 / 186 / 273 frames (pose_puppet at 30 fps;
moving_chair and parkour at 20 fps).

All three runs rendered every frame of every character at 1920 × 1080, 4× MSAA, `Linear`, shader
`mtoon` with outlines on, 0 magenta pixels, and a mean frame-to-frame delta of 0.48–0.95
(moving_chair), 0.77–1.07 (parkour) and 0.39–0.76 (pose_puppet) (per-character values in each
run's `sequence-report.json`). Frame-0 character pixels (against a character-free reference with
the floor and props in both images) were 95 604 / 77 184 / 87 468 (moving_chair), 76 997 / 63 962 /
64 211 (parkour) and 79 557 / 59 756 / 67 030 (pose_puppet), for Seed-san / humanis-default /
Sakurada_Fumiriya — Seed-san and Sakurada_Fumiriya are unchanged (±3 px); humanis-default is
1 454–3 031 px smaller than in the waistband-hold render on moving_chair and pose_puppet (the finer,
closer-fitting cloth; waistband-hold had been 83–1 892 px larger than skirt drape and prop-collision), and 4 692 px larger on
parkour than the Obi cloth render (59 270) because the spring-bone skirt hangs wider at frame 0. **`failures` is not empty** — every run fails the mesh floor limit below (two
characters on moving_chair, one on parkour after the floor-clamp & behaviour-map sweep `--floor-clamp` pass, three on pose_puppet), and the parkour run also
records the four prop-margin failures per character (the far prop leaves the frame at the ends of
the clip: the vault box at frame 1 and the duck bar at frame 409; the prop in use stays inside the
2 % margin — duck bar 0.092–0.348 at frames 143/184, vault box 0.068–0.096 at frame 296); all three
exit 1. Every other check passes, including the spring-bone checks (0 failures). The companion
1080p humanis-default MP4s of those renders (1.09 / 1.69 / 2.42 MB) were removed in demo media rebuild,
leaving the three README GIFs as the committed MotionBricks media.

**Spring-bone simulation.** These renders step the VRM 1.0 spring-bone runtime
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

**Gravity override.** All three fixtures ship `gravityPower: 0` on every spring joint
(humanis-default: 77 joints, 31 springs; `gravityDir` (0, −1, 0) on all of them), and the runtime
multiplies `gravityDir` by `gravityPower`, so the gravity term was zero and the skirt followed
only inertia, stiffness and drag. The sequence renderer's `-vcSpringGravity <power>` sets every
spring joint's `gravityPower` to that value after the model loads and **before**
`ReconstructSpringBone()` builds the spring buffers (the buffer snapshots each joint's
`VRM10SpringBoneJoint` fields into `BlittableJointMutable`, which the job reads). `gravityDir` is
not changed: it stays the model's own world-space direction (0, −1, 0), so each 1/30 s step adds
`gravityDir x gravityPower x step` to the joint tail. The default is 0.3; `-vcSpringGravity 0`
reproduces the spring-bone skirt numbers exactly (52.08 / 47.72 / 106.43° and 0.155 / 0.147 / 0.297 m). A
sweep of the three test values on the same clips (humanis-default skirt, worst joint angle / tail
displacement):

| Clip | gravityPower 0 | 0.1 | 0.3 (default, committed) | 0.5 |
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

**Obi skirt cloth (arm colliders and gravity check hand-collider, drape and prop colliders skirt drape and prop-collision, waistband hold and thigh/hand colliders waistband-hold, fine mesh and measured hand colliders fine-mesh cloth, local only).** The
committed walk media and the three MotionBricks GIFs/MP4s of this round are rendered with
`-vcSkirtCloth obi`: humanis-default's 138-vertex / 220-triangle skirt submesh (the skirt lookup
of `SkirtLookup` in `VisualCheckSkirt.cs`) is uniformly barycentric-subdivided (order
4: 1869 vertices, 3520 triangles, 1848 particles, rest edges at most 0.026 m — the
coarse mesh, 132 particles, edges up to 0.102 m) and simulated as an Obi 7.2 skinned cloth — 212
of its particles held at the waistband on the Hips bone by **dynamic pin constraints** (linear
compliance 2.000 in fine-mesh cloth, 1.000 in waistband-hold; rotational compliance off, the particles keep
their inverse mass — skirt drape and prop-collision pinned them with inverse mass 0), 11 capsule `ObiCollider`s
reconstructed from the humanoid bones every frame
(hips 0.095 m — 0.12 m in hand-collider; thigh **0.092 m** — 0.060 m in skirt drape and prop-collision, measured from the
thigh mesh: dominant-weight vertices radial median 0.063 m, p95 0.084 m, max 0.090 m, covered part
max 0.087 m — from 12 % below the hip joint to the knee; shin 0.050 m; upper arm 0.045 m; forearm
0.032 m; hand **0.039 m** in fine-mesh cloth — 0.042 m in waistband-hold, the measured hand mesh radial max —
from the wrist to the middle-finger proximal bone, 0.065 m on
humanis-default, else a fixed 0.09 m along the forearm direction), gravity −9.81 m/s², **12
substeps** per 1/30 s clip frame (8, 4), 60 warm-up frames before frame 0. **skirt drape and prop-collision**
rebuilt the cloth's drape and collision: the particles collide as 4 mm spheres with a collider
contact offset (`ObiCollider.Thickness`), the skin constraint's backstop sphere is off and its
radius/compliance are 0.50 m / 0.05, distance-constraint `maxCompression` is 1 and bending
compliance / max bending are 0.05 / 0.08, and **every demo prop box and the floor is an Obi
collider** — 1 obstacle (floor) on walk and pose_puppet, 13 (12 chair boxes + floor) on
moving_chair, 5 (duck bar, two posts, vault box, floor) on parkour. **waistband-hold** made the
waistband yield, set the thigh capsule from the measured thigh mesh and raised the contact offsets
of the small limb capsules (thigh 0.002, lower leg 0.006, upper arm 0.033, forearm 0.036, hand
0.016 m; effective collision radii 0.094 / 0.056 / 0.078 / 0.068 / 0.058 m) so the visible limb
surface is inside the effective collider and the longest skirt edge (0.102 m) cannot span a small
capsule, and raised the solver to 8 substeps / 8 distance / 4 collision iterations so the cloth
edges hold instead of stretching across a limb. **fine-mesh cloth** subdivided the cloth mesh (order 4:
1869 vertices / 3520 triangles, rest edges at most 0.026 m) so a rendered triangle can no longer
span a hand or forearm capsule, set the hand capsule to the measured hand mesh radial max
(radius 0.039 m, contact offset 0.002 m — 0.042 / 0.016 m in waistband-hold; the 0.058 m effective
hand capsule overlapped the 0.094 m thigh capsule when the hand rested on the lap, and 0.005 m /
0.004 m offsets landed on two different squeeze outcomes across runs), scaled the
waistband pin compliance to 2.000 for the 212 fine pins (32 in waistband-hold), kept the thigh capsule
at 0.092 m (p95 0.084 m measured worse) and raised the solver to 12 substeps / 12 distance /
6 collision iterations; it also added the per-frame arm-end surface measurement (`meshSurfaceArm*`:
frames, longest run, per-hand samples and depths, squeezed samples, minimum effective gap) and
the cloth edge stretch (`clothMeshMaxEdgeStretchRatio` etc.). When the cloth drives the skirt the skirt's 18 VRM
spring joints are held at rest local rotation for the run so the two do not fight, and the sleeve,
bust and hair springs stay on with `-vcSpringGravity 0.3`. The rig, material values and report
fields are in the tool README's "Obi cloth (local, not distributed)" section. **Obi is a paid
package and is not part of this repository**: the local `Assets/Obi` copy is git-ignored and
`OBI_PRESENT` comes from the git-ignored `Assets/csc.rsp`; a clean checkout builds and renders the
VRM spring-bone skirt (`-vcSkirtCloth off` is the default, and `obi` exits 2 with a message
without the package), and the previous round's spring-bone media stay in git history for that
path.

The collision model, the rig's settings against Obi 7.2's defaults, the collision, depenetration
and waistband-pin behaviour and the prioritised experiment list are in
[docs/research/obi-collision-architecture.md](../research/obi-collision-architecture.md).

**Fine cloth mesh and measured hand colliders.** The owner reported that humanis-default's hand was still inside the skirt and stayed there a long time. Measured per frame on
the waistband-hold rig (the arm-end frames of the four hand and forearm capsules, printed per frame)
the sustained overlaps were: moving_chair 34 frames in 5 runs (longest run 14 frames, 81..94), 718
samples, 97 deeper than 1 cm in 8 frames, worst 0.0333 m @ 206 leftHand; parkour 18 frames
(194..293), 714 samples, 289 deeper than 1 cm in 17 frames, worst 0.0396 m @ 283 rightHand,
longest run 12 frames (282..293); pose_puppet 5 frames (85..89), 89 samples, worst 0.0296 m @ 89
leftHand; walk 0. The cause was two-fold, measured: (1) a **coarse triangle spanning the capsule**
— in the deepest frames every particle sat at its collider standoff (vertex clearance +0.004 m,
i.e. outside the metric capsule) while the triangle interior was 1.6–4.0 cm inside the hand, with
triangle edges 0.08–0.16 m (rest ≤0.102 m); (2) a **squeeze between two overlapping capsules** —
when the hand rests on the thigh (or the forearm passes through the thigh) the hand and thigh
exclusion volumes overlap (minimum effective gap −0.097 to −0.169 m), no particle position is
outside both, the hard collision projection pushes particles apart and stretches fine edges up
to 13–14× their rest length.

What changed on the local rig (`Assets/ObiSmoke/Editor/ObiSkirtClothRig.cs`): the skirt cloth mesh
is uniformly barycentric-subdivided (order 4: 138 vertices / 220 triangles → **1869 vertices /
3520 triangles, 1848 particles**, rest edges at most 0.026 m instead of 0.102 m; the 33 source
waistband vertices become 213 ring vertices, 212 pinned particles); the hand capsule radius is
the measured hand mesh radial max **0.039 m** (0.042 in waistband-hold) with a **0.002 m contact
offset** (0.016 in waistband-hold — the 0.058 m effective capsule overlapped the 0.094 m thigh capsule
whenever the hand rested on the lap); the waistband pin compliance is **2.000** for the 212 fine
pins (1.000 on 32 coarse pins in waistband-hold); the thigh capsule stays 0.092 m (p95 0.084 m was
tried and measured worse); the solver runs **12 substeps / 12 distance / 6 collision iterations**
(8 / 8 / 4). The mesh-surface metric now also records the arm-end overlaps per frame
(`meshSurfaceArm*`: frames, runs, longest run, per-hand counts, squeezed samples, minimum
effective gap) and the cloth edge stretch (`clothMeshMaxEdgeStretchRatio`, `clothMeshMaxDeformedEdgeM`,
`clothMeshStretchEdgesOver15x` / `Over2x`). The render was run with `-job-worker-count 1`: the
squeeze outcome depends on the collision contact order, and with the default worker count the
same command gave two branches (moving_chair samples deeper than 1 cm 18 vs 256–290 at hand
offset 0.005 m; pose_puppet 0 vs 579 at 0.004 m); with one worker the command reproduces its
numbers exactly.

Surface metric (8 subdivisions, 45 samples per source triangle, 9900 samples/frame; waistband-hold →
fine-mesh cloth):

| Clip | Surface overlap samples | >1 cm / >2 cm | Worst depth | Worst pinned depth |
| --- | ---: | ---: | ---: | ---: |
| walk (91 f) | 2,103 → 245 | 9 / 0 → 0 / 0 | 0.0126 @ 14 leftUpperLeg → 0.0100 @ 14 leftUpperLeg | 0.0005 @ 35 → 0.0073 @ 14 |
| moving_chair (280 f) | 29,248 → 1,045 | 106 / 2 → 52 / 0 | 0.0265 @ 206 leftHand → 0.0145 @ 112 rightHand | 0.0265 @ 206 → 0.0130 @ 66 |
| parkour (411 f) | 35,818 → 1,906 | 1,984 / 1,164 → 555 / 194 | 0.0732 @ 322 rightUpperLeg → 0.0370 @ 284 rightHand | 0.0251 @ 322 → 0.0370 @ 284 |
| pose_puppet (229 f) | 93,498 → 0 | 116 / 0 → 0 / 0 | 0.0119 @ 137 rightUpperLeg → none (min clearance 0.0029 m @ 80 rightHand) | 0.0084 @ 135 → — |

Arm-end (hand and forearm) frames, the sustained overlaps the owner saw — before is the waistband-hold
rig measured per frame with the same code, after is this render:

| Clip | Before: frames / samples | Before: >1 cm | Before worst / longest run | After: frames / samples | After: >1 cm | After worst / longest run |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| walk (91 f) | 0 / 0 | 0 | — | 0 / 0 | 0 | — |
| moving_chair (280 f) | 34 / 718 | 97 in 8 frames | 0.0333 @ 206 leftHand; 14 f (81..94) max 0.001 | 26 / 858 | 48 in 14 frames | 0.0145 @ 112 rightHand; 19 f (108..126) max 0.0145 |
| parkour (411 f) | 18 / 714 | 289 in 17 frames | 0.0396 @ 283 rightHand; 12 f (282..293) max 0.040 | 43 / 252 | 106 in 37 frames | 0.0370 @ 284 rightHand; 29 f (296..324) max 0.0315 |
| pose_puppet (229 f) | 5 / 89 | 28 in 3 frames | 0.0296 @ 89 leftHand; 5 f (85..89) max 0.0296 | 0 / 0 | 0 | — |

Read: walk and pose_puppet are clean (0 arm-end samples; pose_puppet's closest sample to a hand is
2.9 mm outside the capsule); moving_chair's sustained hand-on-lap frames (108..126, 19 frames)
have their worst sample 1.45 cm inside the hand capsule (down from 3.3 cm @ 206 and a 14-frame
run), 48 samples deeper than 1 cm in 14 frames against 97 in 8 before, and the cloth there is
stretched 5.9× by the hand-vs-thigh squeeze (max deformed fine edge 0.091 m @ 112); parkour's
remaining arm-end frames are the clip's own right forearm passing through the right thigh (the
rig's collider axes 0.002–0.10 m apart, minimum effective gap −0.169 m @ 297) and the vault box
squeeze, frames 282..324, where no cloth position is outside both capsules. No sample is deeper
than 1.5 cm on moving_chair; the 1 cm target is met on walk and pose_puppet and missed by 4.5 mm
on moving_chair (1.45 cm) and by the clip's own interpenetration on parkour (3.7 cm).

Body overlaps (particle centre within capsule radius + 4 mm particle radius): waistband-hold → fine-mesh cloth
walk 3 → 94, moving_chair 5 → 307, parkour 64 → 634, pose_puppet 44 → 0. The fine mesh has 14×
the particles, so raw counts scale; per 1,000 particle-frames the same numbers are walk
0.250 → 0.559, moving_chair 0.135 → 0.593, parkour 1.180 → 0.835, pose_puppet 1.456 → 0.000
(walk and moving_chair rise because more fine particles fill the narrow inter-thigh and
hand-on-thigh pockets). The depth did not regress: worst simulated clearance −0.014 / −0.019 /
−0.020 / +0.001 m (waistband-hold −0.017 / −0.010 / −0.075 / −0.013 m); free samples deeper than 1 cm
16 / 16 / 65 / 0 (waistband-hold 1 / 0 / 28 / 3); overlap frames 7 / 52 / 51 / 0 (waistband-hold 3 / 5 / 28 /
22).

Prop/floor overlap samples waistband-hold → fine-mesh cloth (a particle sphere inside a box): moving_chair 7 →
119 (worst 0.0116 m @ 184 chair_a_seat, seated on both seats), parkour 25 → 145 (vault box, worst
0.0275 m @ 280 against 0.0394 m @ 312), pose_puppet 135 → 1,850 (floor, worst 0.0563 m @ 85
against 0.0237 m @ 89; more particles between the lying body and the floor plane, minimum particle
height −0.052 m against −0.020 m), walk 0 → 0. `nonFiniteParticleSamples` 0 on every clip.

Drape (pose_puppet, 74 lying frames 80..153, 121,064 free-particle samples — 14× skirt drape and prop-collision pass's
7,400, so the fractions compare and the counts do not): mean height 0.0534 m, max 0.2636 m, min
−0.0523 m (rigid skinned mean 0.0650 m); lap contact 45,027 / 121,064 = 37.19 % (waistband-hold
37.84 %), floor contact 72,238 / 121,064 = 59.67 % (waistband-hold 60.43 %); the skirt drape and prop-collision baseline was
13.36 % / 52.61 %. Waistband displacement max / mean: walk 0.201 / 0.070, moving_chair 0.258 /
0.080, parkour 0.388 / 0.091, pose_puppet 0.218 / 0.051 m (waistband-hold 0.138 / 0.224 / 0.260 / 0.224 m
max). `failures` are unchanged from the waistband-hold round: walk 0 (`SEQUENCE OK: 3 characters`),
moving_chair 2 mesh floor, parkour 15 = 3 mesh floor + 12 prop margin, pose_puppet 3 mesh floor;
solver steps 1812 / 4080 / 5652 / 3468 (12 substeps × (60 warm-up + frames)); collider contacts
1,118 / 3,496 / 1,330 / 844; particle height ranges walk 0.495–0.858, moving_chair 0.319–0.941,
parkour 0.161–1.104, pose_puppet −0.052–0.929 m. Still open: parkour 3.7 cm (the clip's own
forearm-through-thigh and vault-box squeeze) and moving_chair 1.45 cm on the hand-on-lap squeeze
(4.5 mm over the 1 cm target); the fine mesh's raw body and prop sample counts are 14× waistband-hold pass's
by particle count.

**Joint, palm and pelvis proxies: measured, then rejected.** The review's first priority was more body-collision proxies: a wrist between hand and forearm, a palm / back-of-hand capsule, an elbow overlap, a knee overlap and a pelvis capsule between the hips and the thighs. The rig now measures all nine of them from the character's own mesh at rest (dominant-weight vertices around each proxy's own axis) and reports the numbers, but **none of them is created as a collider**: each one broke the fine-mesh cloth acceptance numbers, and the calibrated rig is kept. The measurements (humanis-default):

| Proxy (L/R) | Axis (bone-length fractions) | Measured radius | Vertices | Span |
| --- | --- | ---: | ---: | ---: |
| elbow | elbow joint (LowerArm), 0.15 of the upper arm either side and 0.15 of the forearm | 0.065 m | 56 | 0.066 m |
| wrist | wrist joint (Hand), 0.15 of the forearm and 0.15 of the hand | 0.066 m | 93 | 0.042 m |
| palm | knuckle bar IndexProximal → LittleProximal (the four finger-proximal bones' vertices) | 0.039 m | 176 | 0.050 m |
| knee | knee joint (LowerLeg), 0.15 of the thigh and 0.15 of the shin | 0.058 m | 84 | 0.114 m |
| pelvis | Hips bone → crotch (0.14 of the thigh below the hip-joint midpoint), radius over the Hips-dominant vertices within half a hip-joint separation of the midline | 0.164 m | 105 | 0.091 m |

Measurements against the fine-mesh cloth numbers (humanis-default only, `-vcEvery 1000`, `-job-worker-count 1`, the same job-worker count as the committed renders; probe logs `r7-*`):

- **pelvis 0.164 m** is the measured pelvis depth (the Hips-dominant mesh is 0.09–0.21 m from the midline), but it engulfs the lap/floor wedge in pose_puppet, where the clip sinks the body ~0.4 m into the floor: drape lap contact 37.19 → 6.31 % and floor contact 59.67 → 39.69 %, 1 190 surface samples on the pelvis capsule alone. A smaller pelvis capsule cannot be sized without losing the coverage: the crotch midline is already inside the 0.095 m hips capsule's bottom cap; the hip sides are the thigh capsules'.
- **wrist 0.066 m** and **elbow 0.065 m** are the sleeve radii. The effective collision radius of the R6 forearm capsule is already 0.068 m (radius 0.032 + 0.036 contact offset), so the capsules add no collision coverage, but the mesh-surface metric (which measures against the capsule *radius*, not the effective surface) counts the sleeve: moving_chair 1 045 → 7 059 surface samples and 52 → 1 641 deeper than 1 cm, pose_puppet 0 → 1 376, with the worst samples at the wrist (0.0387 m) and palm (0.037 m).
- **all nine capsules at once:** walk 245 → 270 samples (>1 cm 0 → 58, worst 0.0100 → 0.0201), moving_chair 1 045 → 9 625 (>1 cm 52 → 2 017, worst 0.0145 → 0.0334 rightPalm), parkour 1 906 → 11 117 (>1 cm 555 → 5 007, worst 0.0370 → 0.0899 leftUpperLeg), pose_puppet 0 → 2 241 (>1 cm 0 → 988, worst 0.0633 rightWrist), drape 37.19 / 59.67 → 6.31 / 39.69 %.
- **without the pelvis (elbow, wrist, palm, knee):** walk 249 / 4, moving_chair 7 059 / 1 641 (worst 0.0387 rightWrist), parkour 5 949 / 2 028 (worst 0.0839 leftUpperLeg), pose_puppet 1 376 / 452 (worst 0.0620 rightWrist, drape 11.09 / 37.93 %).
- **elbows and knees only:** walk 229 / 4 (worst 0.0108), moving_chair 1 072 / 50 (worst 0.0135 rightHand — at or under the fine-mesh cloth numbers), parkour 2 302 / 598 (worst 0.0499 rightElbow, against 1 906 / 555 / 0.0370), pose_puppet 0, drape 37.04 / 59.67 %.
- **knees only:** walk 229 / 4 (worst 0.0108), moving_chair 1 072 / 50, parkour 1 766 / 626 (worst 0.0416 rightUpperLeg), pose_puppet 0.
- **none (the kept rig):** walk 245 / 0 / 0.0100, moving_chair 1 045 / 52 / 0.0145, parkour 1 906 / 555 / 0.0370, pose_puppet 0 / 0 / lap 37.19 % / floor 59.67 % — the fine-mesh cloth numbers exactly.

Rest-pose coverage of the proxied body vertices (hips, legs, arms, hands and the finger-proximal bones; 2 869 vertices on humanis-default) is 2 155 (75.1 %) with the eleven fine-mesh cloth capsules and 2 556 (89.1 %) with the nine extra capsules, so the extra proxies would have covered 14 % more of the mesh; the adjacent-pair overlap check (axis distance minus the two radii, negative = overlapping) stayed negative on every pair in every probe (worst −0.053 m leftForearm/leftWrist with all nine). The rig reports both: `jointProxies` 9 (measured), `jointProxyColliders` 0 (created), `proxyCoverageBefore` / `proxyCoverageAfter`, `proxyAdjacentWorstGapM`.

**Animation → physics synchronisation proof.** The per-frame order is the sequence renderer's: the clip pose is applied to the humanoid bones, the skeleton transforms are final, the collider transforms are set from those bones, `Physics.SyncTransforms()` is called, the collider world is updated, the cloth is solved, the frame is measured and then baked and rendered (`syncOrder`). The rig now proves it every frame: after the collider-world update it re-reads the endpoints from the bones and compares what the physics actually holds against the centre the bones give in the same frame — the Unity transform position, the Unity physics shape's `CapsuleCollider.bounds.center` (only current after `Physics.SyncTransforms()`), the Obi collider world's `colliderTransforms[handle].translation` and its `colliderAabbs[handle].center` — and it also compares the Obi copy with the previous frame's bone centre, counting a read-back that still holds the previous frame's centre while the bone moved as a stale read. Result on all four clips (`-job-worker-count 1`): 1 001 / 3 080 / 4 521 / 2 519 collider checks (walk / moving_chair / parkour / pose_puppet), **stale reads 0**, and the largest same-frame difference between a read-back and the bones is **3.0e-8 m (transform), 2.4e-7 m (bounds), 3.0e-8 m (Obi world), 2.4e-7 m (Obi AABB)** — float rounding, not a frame of lag. The largest bone motion of a collider centre between two frames is 0.065 / 0.047 / 0.080 / 0.095 m (frames 14 / 168 / 314 / 52: the skeleton does move a lot per frame, so a one-frame lag would be far larger than these numbers). The code already satisfied the order before this round; the proof fields are `syncOrder`, `syncFrames`, `syncChecks`, `syncMovedChecks`, `syncStaleReads`, `syncMaxColliderToBoneM`, `syncMaxPhysicsBoundsToBoneM`, `syncMaxObiWorldToBoneM`, `syncMaxObiAabbToBoneM` and `syncMaxMoveM`.

**Gravity is applied and acts (probe fixed waistband-hold, sleeping off fine-mesh cloth).** The solver sets `gravity = (0, −9.81, 0)`
(`ObiSkirtClothRig.GravityY = -9.81f`; the solver transform is identity so it is world down, and
no override touches it), and every clip's `sequence-report.json` records
`skirtCloth.gravityY = -9.8100004196167` for humanis-default (the two skirt-less characters report
0 with `enabled: false`). The rig also proves the gravity acts: `ToReport` runs a free-fall probe
on a temporary solver with the same gravity — a 4-particle quad cloth with every constraint and
aerodynamics off, damping 0, collisions off (since waistband-hold) and **sleeping off (since **
at 12 substeps the per-substep gravity velocity 9.81 / 360 = 0.027 m/s has a kinetic energy
0.00037 m²/s² below Obi's default 0.0005 m²/s² sleep threshold, and a sleeping probe particle
is held at its previous position — the probe read 0.000 m/s² and drop 0.000 m until it did), starting at y = 1, stepped
30 × 1/30 s with 12 substeps of 1/360 s — giving `gravityProbeMps2` 9.8070 m/s² (end velocity over
elapsed time) and `gravityProbeDropM` 4.9184 m against the semi-implicit Euler expectation
`gravityProbeExpectedDropM` 4.9186 m. The skirt drape and prop-collision probe had been resting on the floor collider
at y = 0 (the committed skirt drape and prop-collision reports read 0.000 m/s² and drop −0.052 m); the probe now
disables collisions.

**Collision had never acted before hand-collider.** In the batch-mode edit-mode session Unity does not
tick physics, so the `CapsuleCollider.bounds` the Obi shape tracker reads stayed frozen at the
colliders' creation pose (centred on the origin), the broadphase generated no contacts and the
collision constraint moved nothing (`colliderContacts` 0 on every initial Obi cloth run). The rig now calls
`Physics.SyncTransforms()` before the collider-world update and reports `colliderContacts` (84 /
249 / 64 / 53 on walk / moving_chair / parkour / pose_puppet in waistband-hold; 1,118 / 3,496 / 1,330 /
844 in fine-mesh cloth, where the subdivided cloth has 14× the particles). The eleven colliders are
hips, both thighs, both shins, both upper arms, both forearms and both hands. The radii come from
the humanoid mesh at rest (dominant-weight vertices, radial distance to the bone segment): thigh
median 0.063 / p95 0.084 / max 0.090 m (covered part max 0.087 m — waistband-hold raised the capsule
from 0.060 to 0.092 m), lower leg 0.032 / 0.070 / 0.085 m, upper arm 0.041 / 0.064 / 0.074 m,
forearm 0.029 / 0.062 / 0.066 m (the sleeve), hand 0.024 / 0.037 / 0.039 m. skirt drape and prop-collision gave every
collider a 2 mm contact offset, shrank the cloth particle collision radius to 4 mm (the blueprint
default is about 23 mm) and lowered the hips capsule to 0.095 m (at 0.12 m its lower cap dipped
below the floor in the lying frames of pose_puppet and trapped cloth particles in a floor–capsule
wedge). waistband-hold sets the contact offsets per collider (thigh 0.002, lower leg 0.006, upper arm
0.033, forearm 0.036, hand 0.016 m) so the effective collision surface covers the visible limb
surface (0.094 / 0.056 / 0.078 / 0.068 / 0.058 m) and the longest skirt edge (0.102 m) cannot span
a small capsule; the waistband vertices are at least 0.126 m from the thigh segments at rest
(median 0.165 m), so the 0.092 m thigh capsule does not swallow the ring. fine-mesh cloth keeps those
offsets except the hand (0.002 m — radius 0.039 m, effective 0.041 m; 0.005 m and 0.004 m were
tried and landed on different squeeze outcomes across runs) and the thigh (0.092 m; p95 0.084 m
measured worse).

Hand-through-skirt: a cloth particle whose centre lies within the 0.042 m hand capsule radius
(pinned waistband / simulated cloth), samples over the clip, frames, worst depth:

| Clip | Before (adc8379: 5 capsules, no active collision) | hand-collider (11 capsules, collision active) | skirt drape and prop-collision | waistband-hold (dynamic waistband, hand offset 0.016 m) | Simulated worst depth: before → hand-collider → skirt drape and prop-collision → waistband-hold |
| --- | --- | --- | --- | --- | --- |
| walk (91 f) | 254 (159 / 95), 91 f, 0.036 m | 165 (159 / 6), 91 f (6), 0.036 m | 167 (159 / 8), 91 f (4), 0.036 m | 0 (0 / 0) | 0.030 → 0.003 → 0.013 → 0 m |
| moving_chair (280 f) | 894 (298 / 596), 224 f, 0.041 m | 302 (298 / 4), 154 f (4), 0.034 m | 298 (298 / 0), 154 f (0), 0.034 m | 0 (0 / 0) | 0.041 → 0.003 → 0 → 0 m |
| parkour (411 f) | 1692 (1050 / 642), 367 f, 0.041 m | 1060 (1050 / 10), 351 f (9), 0.041 m | 1088 (1050 / 38), 351 f (34), 0.041 m | 6 (6 / 0), 6 f (0) | 0.038 → 0.016 → 0.028 → 0 m (worst 0.023 m pinned) |
| pose_puppet (229 f) | 547 (406 / 141), 100 f, 0.041 m | 406 (406 / 0), 100 f (0), 0.041 m | 406 (406 / 0), 100 f (0), 0.041 m | 0 (0 / 0) | 0.032 → 0 → 0 → 0 m |

skirt drape and prop-collision pass's worst depths were the pinned waistband particles (inverse mass 0), which a collision
cannot move. waistband-hold pass's dynamic waistband removes them: the hand-overlap samples are 0 on walk,
moving_chair and pose_puppet and 6 (all waistband, worst 0.023 m) on parkour, where the hand
presses the waistband against the body; the hand's 0.016 m contact offset keeps the cloth outside
the hand capsule (the hand mesh max radial extent is 0.039 m, the capsule 0.042 m, the effective
collider 0.058 m). In fine-mesh cloth (hand capsule radius 0.039 m, offset 0.002 m, fine mesh) the
particle-centre hand counter is walk 0, moving_chair 80 (22 / 58) in 20 frames (worst 0.0145 m @
112 rightHand), parkour 25 (8 / 17) in 5 frames (worst 0.0147 m @ 282 rightHand), pose_puppet 0.

The same clips, humanis-default skirt, spring bones (table above) against the Obi cloth (each
run's `sequence-report.json` carries the per-character `skirtCloth` object; the spring-bone
columns are from the hand-collider comparison render with `-vcSkirtCloth off`, the Obi columns are
the skirt drape and prop-collision render):

| Clip | Spring bones: max skirt joint angle / max skirt tail displacement | Obi cloth: max particle displacement | p99 / mean | Worst body overlap (pinned / simulated) | Overlap samples (pinned / simulated) | Solver steps | Collider contacts |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| walk (91 f) | 45.36° @ 7 / 0.171 m @ 5 | 0.191 m @ 14 | 0.160 / 0.071 m | −0.017 m @ 14 | 3 (0 / 3) | 1208 | 84 |
| moving_chair | 46.61° @ 119 / 0.181 m @ 119 | 0.348 m @ 273 | 0.252 / 0.103 m | −0.010 m @ 210 | 5 (4 / 1) | 2720 | 249 |
| parkour | 79.74° @ 309 / 0.248 m @ 180 | 0.573 m @ 317 | 0.323 / 0.088 m | −0.075 m @ 322 | 64 (9 / 55) | 3768 | 64 |
| pose_puppet | 80.56° @ 67 / 0.287 m @ 198 | 0.540 m @ 192 | 0.399 / 0.135 m | −0.013 m @ 135 | 44 (23 / 21) | 2312 | 53 |

The two are different simulations and their numbers only compare in scale: the spring bones are
six VRM bone chains (18 joints) with `gravityPower 0.3` and the model's own colliders, the cloth
is a particle system with capsule and box colliders; the cloth's "displacement" is the distance of a
particle from its rigid skinned position, the spring-bone "tail displacement" the world travel of
a skirt chain's end joint against its rigid position. The walk row's spring-bone numbers come from
a second render of the same clip with `-vcSkirtCloth off` (humanis-default, gravity 0.3, exit 0).
What the comparison does say: the skirt moves
by a comparable amount in both (0.35–0.48 m against 0.18–0.29 m in skirt drape and prop-collision, the cloth falling
further now that it can drape), the cloth is a genuine cloth solve (gravity, stretch/bend, 4
substeps) and the springs remain the repository default.

**Drape and prop/floor collisions.** The owner's two reports were that the skirt
"looks stiff" when the character lies on the ground — it does not fall on the lap and wrap it —
and that every demo object should collide with the cloth. Measurements, material and colliders:

*Why it read stiff.* The skin constraint's backstop sphere was on (blueprint radius 0.10 m). In
Obi's skin constraint the backstop sphere is centred inside the body at `skinPoint − normal ×
(particleRadius + backstopRadius)` with radius `particleRadius`, i.e. tangent to the rigid skinned
skirt surface at each particle: it keeps each particle on the outer side of the skinned cone and
out of the body, so the top of the lying cone could only slide along the rigid cone, never down
onto the lap. The distance constraints' `maxCompression` also defaults to 0, which resists any
edge shortening and makes the closed hem ring an incompressible hoop; bending was stiff (0.01 /
0.025); and the particle collision spheres were 23 mm (half the shortest neighbour edge), so the
cloth hovered 23 mm above whatever it touched and could not fit the gaps beside the body. The
floor had no collider at all. The material/skin changes:

| Parameter | hand-collider | skirt drape and prop-collision |
| --- | ---: | ---: |
| Skin radius | 0.30 m | 0.50 m |
| Skin compliance | 0 | 0.05 |
| Skin backstop radius | 0.10 m | 0 (off) |
| Distance `maxCompression` | 0 (default) | 1 |
| Bending compliance | 0.01 | 0.05 |
| Max bending | 0.025 | 0.08 |
| Particle collision radius | ≈0.023 m (blueprint) | 0.004 m |
| Collider contact offset (`Thickness`) | 0 | 0.002 m |
| Hips capsule radius | 0.12 m | 0.095 m |
| Stretch compliance / drag / lift / substeps / iterations | 0 / 0.05 / 0.05 / 4 / 4-2-2-2 | unchanged |

The backstop is off, not kept: with it on the cloth cannot leave the rigid skinned cone at all —
the measured result with the backstop on (hand-collider material, same clips) was 0.51 % lap contact.
The eleven body capsules are the body backstop instead: the simulated cloth's worst body overlap
is 1 cm (pose_puppet −0.010 m @ 135, hips) and the clip's own overlaps are not worse than
hand-collider (see the table above: 268 / 1249 / 2108 / 1332 samples against 569 / 2600 / 4092 / 2399;
simulated worst −0.017 / −0.003 / −0.042 / −0.010 m against −0.026 / −0.026 / −0.039 / −0.019 m).

*Drape metric (pose_puppet, humanis-default, the 74 lying frames 80..153 where the Hips and Chest
bone centres are below 0.25 m; 7400 free-particle samples; before = hand-collider material and
colliders with no floor collider, run with the same skirt drape and prop-collision metric code; waistband-hold = the dynamic
waistband, 0.092 m thigh capsule and 8 substeps):*

| Metric | Before (stiff cone) | skirt drape and prop-collision | waistband-hold |
| --- | ---: | ---: | ---: |
| Mean free-particle height | 0.0639 m | 0.0583 m | 0.0524 m |
| Max free-particle height | 0.3306 m | 0.2918 m | 0.2516 m |
| Min free-particle height | −0.1792 m (hanging through the floor) | −0.0067 m | −0.0094 m |
| Rigid skinned skirt mean height (same samples) | 0.0631 m | 0.0631 m | 0.0631 m |
| Lap contact (free particle sphere within 1 cm of either thigh capsule) | 38 / 7400 = 0.51 % | 989 / 7400 = 13.36 % | 2800 / 7400 = 37.84 % |
| Floor contact (free particle sphere within ±1 cm of y = 0) | 268 / 7400 = 3.62 % | 3893 / 7400 = 52.61 % | 4472 / 7400 = 60.43 % |

The mean height barely moves because before it compared a cone hanging below the floor with a
skirt lying on it (the rigid mean is 0.063 m); the min height, the contact fractions and the max
height are the change. At the diagnostic frame 110 five front hem particles are at height
0.11–0.17 m resting on the thigh capsules (sphere clearance 0.002 m, the contact offset) against a
rigid skinned height of 0.28–0.34 m, and 52.6 % of the free-particle samples rest on the floor
round the body. The 0.292 m max is the fabric next to the pinned waistband (the waistband ring
sits at 0.27 m on the lying hips).

*Prop and floor colliders.* Every solid object of the demo scene is an Obi collider: the floor on
every clip (a 400 × 0.2 × 400 m box with its top face at y = 0, always visible), the 12 chair
boxes of moving_chair (two seats, two backs, eight legs, visible 0..279) and the 4 parkour boxes
(duck bar, two posts, vault box, visible 0..410). The sequence renderer collects them from the
`*.props.json` spec and the stage floor (`ClothObstacles.Collect`) and passes them through the
`SkirtCloth.Factory` seam; the rig mirrors each into a world-space `BoxCollider` + `ObiCollider`
while it is visible and measures the particle-sphere/box overlap every frame:

| Clip | Obstacles | Prop/floor overlap samples (pinned / simulated) | Near (≤1 cm) | Frames | Worst depth | Worst simulated depth | By collider |
| --- | --- | ---: | ---: | --- | ---: | ---: | --- |
| walk | floor (1) | 0 | 0 | — | — | — | floor 0 (skirt 0.52–0.88 m high) |
| moving_chair | 12 chair boxes + floor (13) | 7 (0 / 7) | 2459 | 5 (108..264) | 0.0108 m @ 264 (chair_b_seat) | 0.0108 m @ 264 chair_b_seat | seat A 1, seat B 6, others 0 |
| parkour | 4 course boxes + floor (5) | 25 (1 / 24) | 156 | 6 (309..319) | 0.0394 m @ 312 vault_box | 0.0394 m @ 312 vault_box | vault_box 25, others 0 |
| pose_puppet | floor (1) | 135 (44 / 91) | 9643 | 38 (46..147) | 0.0237 m @ 89 (pinned waistband, floor) | 0.0134 m @ 136 floor | floor 135 |

On moving_chair the seated skirt rests on the chair seats and lies against the backs, no sample
deeper than 1.1 cm; on pose_puppet the lying skirt lies on the floor (60.4 % of the free-particle
samples within ±1 cm of y = 0, worst simulated depth 1.34 cm; the 2.37 cm depth is a pinned
waistband particle squeezed between the body and the floor at frame 89); on parkour the skirt
touches only the vault box and only during the vault frames 309–319, where the clip's own tucked
legs pass through the box volume and squeeze the cloth between the right thigh capsule and the box
(worst simulated body overlap −0.075 m @ 322 and 0.0394 m into the box @ 312).
`nonFiniteParticleSamples` is 0 on all four clips; particle height ranges are walk 0.525–0.876 m,
moving_chair 0.369–0.958 m, parkour 0.246–1.071 m, pose_puppet −0.020 to 0.926 m — no NaN,
tunnelling or explosion.

Caveats, measured: (1) waistband-hold made the waistband yield: the 32 waistband particles keep their
inverse mass and are held by dynamic pin constraints (compliance 1.000), so the collision
constraint pushes the ring out of a thigh or hand and the pin pulls it back. The remaining body
overlaps are 3 (0 / 3), 5 (4 / 1), 64 (9 / 55), 44 (23 / 21) on walk / moving_chair / parkour /
pose_puppet; the parkour worst (−0.075 m @ 322) is the vault-box squeeze above, the others are
≤ 1.3 cm. (2) The new mesh-surface metric (8 subdivisions, 45 samples per triangle, 9900 samples
per frame; a sample is waistband when its triangle has a waistband vertex, inside a capsule when
its distance to the capsule axis is below the capsule radius) measures the rendered skirt triangles,
not the particle centres: before → after overlap samples 16,995 → 2,103 (walk), 159,839 → 29,248
(moving_chair), 205,993 → 35,818 (parkour), 146,087 → 93,498 (pose_puppet); samples deeper than
1 cm 6,695 → 9, 76,794 → 106, 98,533 → 1,984, 60,750 → 116; worst depth 0.0415 → 0.0126,
0.0599 → 0.0265, 0.0598 → 0.0732, 0.0595 → 0.0119 m. The target (no sample deeper than 1 cm) is
met on pose_puppet and nearly on walk; the remaining deep samples are the parkour vault-box
squeeze and the hand pressed between the waistband and the body. (3) The skirt mesh is coarse
(edges 0.043–0.102 m): a single edge can still span a limb capsule when the cloth is dragged
across it, which is why the contact offsets of the small capsules were raised (thigh 0.002, lower
leg 0.006, upper arm 0.033, forearm 0.036, hand 0.016 m) — the cloth stands off the hand by up to
1.6 cm and the forearm by 3.6 cm. (4) The lower-leg capsule stays 0.050 m (the calf mesh reaches
0.085 m) so its lower cap does not dip below the floor in the lying pose; the cloth can sink
into the calf by up to 1 cm. (5) The colliders are eleven capsules from the humanoid bones plus
one box per demo prop and the floor box, not the model's 28 VRM spring colliders (those are
spheres authored for the springs). (6) Only humanis-default has a skirt: Seed-san and
Sakurada_Fumiriya have no skirt-weighted triangles and the rig is not created for them (their
`skirtCloth` report stays empty, the run does not fail). (7) The run is reproducible in bulk: the
step is fixed at 1/30 s with 8 substeps and the bulk numbers (max displacement, p99, drape
heights) are stable; with collisions active single contact samples vary between runs (the
pose_puppet surface samples deeper than 1 cm were 0–116 across runs, worst 0.008–0.013 m; the
skirt drape and prop-collision pose_puppet overlaps varied by a few samples). (8) The warm-up and the fixed 1/30 s step
are what make frame 0 deterministic; the cloth's frame 0 is a settled pose, not the bind pose.
(9) The hand-overlap totals include the waistband ring; the simulated cloth's numbers are the
`handOverlapFreeSamples` / `handOverlapFreeFrames` / `worstFreeHandOverlapDepthM` fields. (10) The
prop/floor overlap counts include the waistband ring where it passes through the floor during the
pose_puppet fall; the `propOverlapFreeSamples` / `worstFreePropOverlapDepthM` fields are the
simulated cloth's.

**Mesh floor limit.** `Sequence.MeshPenetrationLimit = 0.02 m` (added with the geometric clip
checks of [motionbricks-demos.md](motionbricks-demos.md#the-geometric-clip-checks-review-section-93)): the sequence
renderer fails a run when the skinned mesh dips more than 2 cm below the ground plane. The
regenerated clips still dip below it — the foot dips the geometric checks record
([motionbricks-demos.md](motionbricks-demos.md#the-geometric-clip-checks-review-section-93)): moving_chair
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
way) and mirrored into Unity with the character. **Every prop box and the floor box (top face at
y = 0) is also an Obi collider for the local skirt cloth** (`ClothObstacles.Collect` in
`VisualCheckProps.cs` passes the visible boxes and `VisualCheckStage.FloorCollider` to the rig,
which mirrors each into a `BoxCollider` + `ObiCollider`; see "Drape and prop/floor collisions"
above for the overlap samples):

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
is in [motionbricks-demos.md](motionbricks-demos.md#the-geometric-clip-checks-review-section-93)). The props are
**simple primitives placed for orientation, not real furniture**, and there is **no prop-contact
assertion or character–prop simulation**: the hands reach toward the vault-box height, the parkour
clip's
tucked legs pass through the box volume during the leap, and the characters do not grip or push
any prop. (The local Obi skirt cloth is the one thing that does collide with the props and the
floor — see "Drape and prop/floor collisions" above.) **pose_puppet shows the ground penetration of its own clip**: the skinned mesh dips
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
override: `-vcSpringGravity 0` keeps the spring bones but leaves gravity off, the spring-bone skirt
numbers); pass `-vcSpringBones off` for the earlier rigid renders.

## Cloth self-collision and cloth debug visualisation

### Cloth self-collision: measured, left off

`-vcClothSelfCollisions on|off` (default `off`, `SkirtCloth.SelfCollisions`) turns on the local
Obi skirt rig's own particle-particle collision. Obi gates `ObiActor.SetSelfCollisions` on
`Application.isPlaying`, so in a batch-mode edit-mode session setting `cloth.selfCollisions`
never touched the particles' solver phases; the rig now sets the `SelfCollide` bit on every cloth
particle's phase itself when the option is on (reported as `selfCollisionParticles`: 1848 when on,
0 when off) and keeps Obi's default particle-collision iterations (1,
`particleCollisionIterations`). `particleContacts` (last step), `particleContactsMax` and
`particleContactFrames` count the particle-particle contacts of the step: when on, every frame of
every clip has contacts and the busiest steps hold 16 131 (walk), 21 030 (moving_chair),
38 996 (parkour), 17 959 (arms_crossing), 20 744 (sit_on_floor) and 25 482 (stand_up) contacts;
when off all three fields are 0.

Measurement pass: the four demo clips (humanis-default) and the four validation scenarios, both
ways, with `-vcSkirtCloth obi -vcSpringGravity 0.3 -vcCharacter humanis-default -job-worker-count 1`
and every frame rendered (reports and logs under `artifacts/unity-visual-r10/sc-off/` and
`sc-on/`; `artifacts/unity-visual-r10/selfcollision-table.tsv`). Cost and mesh-surface result:

| Clip | Solve ms/frame off → on | Warm-up ms/step off → on | Solve max ms off → on | Overlap samples off → on | > 1 cm off → on | > 2 cm off → on | Worst depth off → on | Min clearance off → on | Max stretch off → on |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| walk (91 f) | 35.8 → 69.0 | 40.5 → 112.0 | 43.1 → 78.6 | 245 → 78 | 0 → 19 | 0 → 0 | 0.0100 @ 14 leftUpperLeg → 0.0187 @ 14 leftUpperLeg | −0.0100 → −0.0187 | 1.57× → 1.66× |
| moving_chair (280 f) | 39.2 → 75.1 | 41.6 → 113.2 | 52.6 → 96.3 | 1 045 → 800 | 52 → 39 | 0 → 0 | 0.0145 @ 112 rightHand → 0.0121 @ 116 rightHand | −0.0145 → −0.0121 | 5.92× → 7.30× |
| parkour (411 f) | 37.5 → 78.7 | 41.2 → 112.7 | 48.0 → 140.0 | 1 906 → 1 515 | 555 → 627 | 194 → 311 | 0.0370 @ 284 rightHand → 0.0455 @ 316 hips | −0.0370 → −0.0455 | 14.17× → 16.15× |
| pose_puppet (229 f) | 45.6 → 107.8 | 40.7 → 113.7 | 55.4 → 150.8 | 0 → 0 | 0 → 0 | 0 → 0 | none (min clearance 0.0029 @ 80 → 0.0013 @ 140) | +0.0029 → +0.0013 | 7.63× → 4.00× |
| arms_crossing (61 f) | 33.9 → 68.1 | 41.3 → 111.7 | 41.0 → 82.0 | 0 → 0 | 0 → 0 | 0 → 0 | none (0.0045 → 0.0047) | +0.0045 → +0.0047 | 1.52× → 1.52× |
| hand_on_thigh (61 f) | 33.8 → 67.7 | 41.3 → 112.3 | 41.5 → 83.4 | 0 → 0 | 0 → 0 | 0 → 0 | none (0.0036 → 0.0048) | +0.0036 → +0.0048 | 1.51× → 1.52× |
| sit_on_floor (61 f) | 40.0 → 83.0 | 44.8 → 129.0 | 45.9 → 109.5 | 0 → 0 | 0 → 0 | 0 → 0 | none (0.0043 → 0.0043) | +0.0043 → +0.0043 | 1.42× → 1.54× |
| stand_up (61 f) | 39.7 → 87.7 | 47.3 → 148.8 | 48.0 → 116.6 | 0 → 0 | 0 → 0 | 0 → 0 | none (0.0045 → 0.0043) | +0.0045 → +0.0043 | 1.52× → 1.46× |

Secondaries (off → on):

| Clip | Arm-end frames / longest run / worst arm depth | Prop/floor samples / worst depth | Drape (lap / floor contact) | Failures |
| --- | --- | --- | --- | ---: |
| walk | 0 / 0 / — → 0 / 0 / — | 0 / — → 0 / — | — | 0 → 0 |
| moving_chair | 26 / 19 / 0.0145 → 24 / 18 / 0.0121 | 119 / 0.0116 → 362 / 0.0170 | — | 1 → 1 |
| parkour | 43 / 29 / 0.0370 → 44 / 41 / 0.0360 | 145 / 0.0275 → 54 / 0.0076 | — | 5 → 5 |
| pose_puppet | 0 / 0 / — → 0 / 0 / — | 1 850 / 0.0563 → 2 392 / 0.0126 | lap 37.19 % → 39.09 %, floor 59.67 % → 53.49 % (74 lying frames; mean height 0.0534 → 0.0615 m, max 0.2636 → 0.2625 m, min −0.0523 → −0.0086 m) | 1 → 1 |
| arms_crossing | 0 / 0 / — → 0 / 0 / — | 0 / — → 0 / — | — | 0 → 0 |
| hand_on_thigh | 0 / 0 / — → 0 / 0 / — | 0 / — → 0 / — | — | 0 → 0 |
| sit_on_floor | 0 / 0 / — → 0 / 0 / — | 5 / 0.0024 → 9 / 0.0045 | — (minimum particle height 0.0016 → −0.0005 m) | 0 → 0 |
| stand_up | 0 / 0 / — → 0 / 0 / — | 0 / — → 0 / — | — | 0 → 0 |

`nonFiniteParticleSamples` is 0 on every run; the failures are the same clip failures as before
(the demo clips' own mesh-floor and parkour prop-margin failures; the four scenarios pass both
ways).

Decision: **leave self collision off** (the option stays available, default `off`). Enabling it
does cut the total overlap-sample count (walk 245 → 78, moving_chair 1 045 → 800, parkour
1 906 → 1 515), improves moving_chair's worst depth (1.45 → 1.21 cm), pose_puppet's stretch
(7.63× → 4.00×) and its minimum particle height (−0.052 → −0.009 m), and lowers parkour's
prop/floor overlaps (145 → 54); but it regresses the acceptance numbers on the clips that matter:
walk goes from 0 to 19 surface samples deeper than 1 cm (worst 1.0 → 1.9 cm at the left thigh),
parkour's deeper counts rise (555 → 627 over 1 cm, 194 → 311 over 2 cm, worst 3.7 → 4.55 cm on
the hips) with its longest arm-end run 29 → 41 frames and stretch 14.2× → 16.2×, moving_chair's
stretch rises 5.9× → 7.3× and its prop/floor overlaps 119 → 362 (worst 1.16 → 1.70 cm),
pose_puppet's prop/floor overlaps 1 850 → 2 392 and floor drape contact drops 59.67 → 53.49 %,
sit_on_floor's stretch rises 1.42× → 1.54× and prop/floor 5 → 9 samples; and the solve cost is
1.9–2.4× (warm-up 2.4–3.1×) on every clip (34–46 → 68–108 ms/frame, warm-up 40–47 → 112–149
ms/step). A measurement that trades a 1.9–2.4× cost increase for worse worst-depth and > 1 cm
counts on walk and parkour is not kept on.

### Cloth debug visualisation (`-vcDebugCloth on`)

`-vcDebugCloth on` (default off, `SkirtCloth.DebugCloth`; requires `-vcSkirtCloth obi`, and exits
2 with a message when off or Obi is absent) renders the clip normally and writes one annotated
frame per clip (`<out>/debug-<clip>.png`, using `clipName` from the clip data). The frame is the
clip's worst mesh-surface penetration frame: among the rendered frames, the one whose skirt surface
has the deepest sample inside a body capsule; ties — including clips with no penetration — go to
the frame with the smallest surface clearance. Every better frame redraws the file and replaces the
report's `debugCloth` entry, so the final image is the worst frame of the clip. The overlay is
projected with the frame's own camera and drawn on top of the rendered character (x-ray, no
occlusion):
- **cyan wireframes**: the eleven body capsule colliders (head and tail rings plus longitudinal
  lines) at the capsule radius the metric measures against;
- **light green dots**: the 1 848 free cloth particles;
- **yellow dots**: the 212 pinned waistband particles;
- **red discs**: one marker per skirt-surface sample inside at least one capsule (the depth is the
  deepest capsule of that sample), 3 px radius, 4 px when deeper than 1 cm, drawn last on top.

The character report's `debugCloth` object records `enabled`, `note`, `file`, `frame`,
`worstPenetrationM`, `minClearanceM`, `surfaceSamples`, `colliders`, `particles`,
`pinnedParticles`, `markers`, `markersInView`, `bodyMarkers`, `bodyMarkersInView`, `redPixels`
and `bytes`; the top-level report records `clothSelfCollisions` and `debugCloth`. The committed
scenario and MotionBricks reports were rendered with `-vcDebugCloth on` (the overlay only reads
the solved cloth state; the rendered frames are byte-identical to a run without it, checked on
walk, pose_puppet, moving_chair and parkour against the motionbricks-demo frames). The eight debug stills
originally committed under `docs/validation/unity-visual/` were removed in demo media rebuild; the marker
table (proxy markers, body-mesh markers, red and
orange pixels) is under **Debug overlay: orange body-mesh markers** below. The
debug option is opt-in: the default runs, the README demo media and the committed GIFs are
unchanged, and a clean checkout without Obi prints the exit-2 message for `-vcSkirtCloth obi` /
`-vcDebugCloth on`.

## Actual body-mesh penetration and the residual frames

The earlier sections measured one thing: a skirt-surface sample inside a body *capsule*. A capsule
is an approximation of a limb — a circular tube on the bone axis — so a sample inside a capsule is
not necessarily inside the character, and a sample outside every capsule can still be inside the
body mesh (the torso and the pelvis have no capsule). Round 11 adds the second measure — **actual
body-mesh penetration** — and classifies the frames the proxy metric still reported.

### The two measures

| Report fields | Asks | Against |
| --- | --- | --- |
| `meshSurface*` — **proxy penetration** | is the sample inside one of the 11 body capsules? | the capsule shell (radius 0.050–0.095 m, thickness 0.002–0.036 m) |
| `bodyMeshSurface*` — **actual body-mesh penetration** | is the sample inside the character's skinned body mesh this frame? | the body mesh itself (10 774 triangles) |

Both use the same 9 900 samples per frame (45 per skirt triangle, 8 subdivisions) and both are
reported per clip (`bodyMeshSurfaceInsideSamples`, `…InsidePinnedSamples`, `…InsideFreeSamples`,
`…InsideFrames`, first/last frame, `…InsideSamplesDeeperThan1cm`, `…DeeperThan2cm`,
`…WorstDepthM`/`Frame`/`Sample`/`Pinned`, `…WorstFreeDepthM`/`Frame`, `…WorstPinnedDepthM`/`Frame`,
`…WorstWinding`, plus the topology counts `…Triangles`, `…Vertices`, `…WeldedVertices`,
`…Components`, `…BoundaryEdges`, `…NonManifoldEdges`) and per frame (`bodyMeshSurfaceFrames`:
proxy and body counts, depths, the frame's capsule-capsule intersections, the smallest effective
gap, the squeezed samples and the winding at the worst sample). The earlier "penetration" numbers
in this document and the `mesh surface 9900 samples/frame …` log line are **proxy** penetration;
the new line is `body mesh surface: 9900 samples/frame … inside the body mesh …`.

### The body mesh

The mesh is the character's `Body` renderer's baked skinned mesh minus the skirt's own 220
triangles: **10 774 triangles, 6 642 vertices**, four sub-meshes — body skin 7 732 triangles, top
(the blouse; the skirt is cut from it) 1 902 after the skirt, shoes 760, hair back 380. Welded by
position at 0.1 mm the rest pose has 5 507 vertices in **20 components, 222 boundary edges and 40
non-manifold edges**: the mesh is not watertight (before the weld the body skin sub-mesh alone is
44 pieces with 1 480 boundary edges). The top is an open bowl: its solid angle at the hips is
0.65 and at the thigh 0.25.

### Method

Every frame, after the cloth step: `BakeMesh` of the `Body` renderer plus `localToWorld` (the same
two calls the render snapshot mesh uses), the world-space triangle list, a bounding-volume
hierarchy (median split on the longest centroid axis, 8-triangle leaves) and the 9 900 samples.

- **Inside test — the inside vote.** For a sample the algebraic crossing count of a ray with the
  body mesh (Möller–Trumbore, no back-face culling: +1 when the ray leaves through a triangle's
  front face, −1 when it enters) is averaged over **24 fixed Fibonacci-sphere directions**; the
  sample is inside when the mean is above 0.5. For a closed, consistently oriented mesh the
  algebraic crossing count is the winding number (+1 per shell: a point inside the body skin and
  inside the top counts 2), so the mean is the generalised winding number; for the open parts it
  is the mean solid-angle fraction over the directions.
- **Depth** — distance from the sample to the nearest body triangle (closest-point query on the
  same hierarchy), so it is an unsigned depth measured from inside.
- **Independent check** — `bodyMeshSurfaceWorstWinding` and the per-frame `bodyWorstWinding` are
  the exact generalised winding number of the whole mesh (the solid-angle sum over every
  triangle) at the frame's worst inside sample: about 1.2–1.9 inside the body skin, about 0
  outside, 0.4–0.7 inside the top's open bowl only.
- **Cost** — the vote adds 0.6–1.2 s per frame (24 rays × 9 900 samples): `walk` (91 frames plus
  the other two characters) 2 min 43 s, `pose_puppet` (229 frames) 8 min 14 s, `moving_chair`
  (280) 7 min 54 s, `parkour` (411) 11 min 19 s, scenarios (61 each) 1 min 20–40 s. The cloth,
  the renders and the proxy numbers are unchanged.

The method comparison for this metric, the prototype measurements behind the 24-direction and
topology choices and the limits they set are in
[docs/research/skinned-mesh-collision-detection.md](../research/skinned-mesh-collision-detection.md).

### Why not a signed nearest-surface test (the open-hem lesson)

The obvious approach — the closest body triangle and the sign of `dot(sample − closest,
interpolated vertex normal)` — fails at the top's open hem: the hem's vertex normals point up and
out, so a skirt sample 0.118 m below the hem (open air under the blouse) reads inside with depth
0.118 m while the exact winding number there is 0.13. With that test `walk` reported 43 907
samples inside the body mesh (38 274 pinned, 5 633 free) in all 91 frames, worst 0.204 m — mostly
false.

The vote needs enough directions. With 8 the mean at that sample was 0.63 (exact winding 0.11): a
ray from under the bowl's rim crosses the blouse wall on some directions and escapes through the
opening on others. With 24 directions the mean falls below 0.5 and the false positives vanish
(`walk`: 734 inside, all pinned, none deeper than 1 cm).

### Validation on known cases

- **Rest-pose winding numbers** (exact solid angle, whole mesh): hips 1.86, 35 % down the right
  thigh 1.69, chest + 5 cm 1.95 → inside; 0.5 m to the right of the hips −0.04, 0.2 m in front
  −0.10 → outside; the top alone at the thigh 0.25.
- **Agreement where the capsule matches the body** — `walk` frame 14: the proxy reports 192
  samples inside the left thigh capsule (39 pinned, 153 free, worst 0.0100 m); the body mesh
  reports 39 inside, all pinned, worst 0.0043 m, winding 1.24. The 39 pinned waistband samples are
  in both (a real 4 mm penetration of the waist skin); the 153 free samples are **proxy only**: the
  thigh capsule radius 0.092 m is 2 mm larger than the measured thigh mesh radial maximum 0.090 m
  and circular where the thigh cross-section is not.
- **A capsule overlap that is not a body penetration** — `parkour` frame 284: the proxy's worst
  sample (0.0370 m, right hand capsule) is inside the hand capsule, while the body mesh reports 15
  samples inside the skin (max 0.012 m, winding 0.97): the hand capsule overlaps the right thigh
  capsule by 0.093 m (the clip's own forearm through the thigh), so most of the proxy figure is
  the overlap of two proxy volumes, not body skin.
- **A body-mesh penetration the proxy almost misses** — `parkour` frame 316: the proxy reports
  0.033 m in the hips capsule; the body mesh reports 1 370 samples inside (643 pinned, 727 free),
  the same 0.033 m, winding 1.73 — the hips capsule (0.095 m) is much narrower than the pelvis
  mesh (0.164 m measured from the mesh), so the pelvis skin has no capsule at all.
- **The top's open bowl** — in `moving_chair` the vote counts the skirt inside the *top* (blouse)
  in the seated frames: exact winding 0.49–0.58 with the body skin at 0.00 and the top at
  0.49–0.58 (the 31 borderline frames visited in `parkour` are the same). Inside the body skin the
  winding is ≥ 1.05, so the per-frame `bodyWorstWinding` tells the two apart.

### Per-clip numbers: proxy penetration next to actual body-mesh penetration

Humanis-default, the standard invocations of this document, `-vcClothSelfCollisions off`.
`pinned` = waistband sample (the rig's pinned ring), `free` = simulated sample.

| Clip | Proxy samples (pinned / free) | Proxy frames | Proxy > 1 cm | Proxy worst | Body-mesh samples (pinned / free) | Body frames | Body > 1 cm / > 2 cm | Body worst | Winding at the worst |
| --- | ---: | ---: | ---: | --- | ---: | ---: | ---: | --- | ---: |
| walk | 245 (39 / 206) | 5 (14..84) | 0 | 0.0100 m @ 14 leftUpperLeg (free) | 734 (734 / 0) | 50 (4..84) | 0 / 0 | 0.006 m @ 7 (pinned) | 1.19 |
| pose_puppet | 0 | 0 | 0 | — | 449 968 (84 017 / 365 951) | 202 (2..210) | 221 802 / 43 716 | 0.046 m @ 110 (free) | 1.70 |
| moving_chair | 1 045 (645 / 400) | 36 (63..265) | 52 | 0.0145 m @ 112 rightHand (free) | 8 663 (6 307 / 2 356) | 175 (1..279) | 2 552 / 682 | 0.035 m @ 265 (pinned) | 0.49 |
| parkour | 1 906 (1 136 / 770) | 61 (45..330) | 555 | 0.0370 m @ 284 rightHand (pinned) | 56 595 (26 076 / 30 519) | 260 (1..390) | 24 693 / 5 164 | 0.063 m @ 312 (free) | 1.89 |
| arms_crossing | 0 | 0 | 0 | — | 198 (198 / 0) | 18 (5..57) | 0 / 0 | 0.005 m @ 55 (pinned) | 1.22 |
| hand_on_thigh | 0 | 0 | 0 | — | 172 (169 / 3) | 23 (5..60) | 0 / 0 | 0.005 m @ 58 (pinned) | 1.20 |
| sit_on_floor | 0 | 0 | 0 | — | 1 377 (48 / 1 329) | 11 (0..60) | 5 / 0 | 0.020 m @ 0 (pinned) | 0.44 |
| stand_up | 0 | 0 | 0 | — | 1 972 (202 / 1 770) | 24 (0..59) | 60 / 1 | 0.021 m @ 57 (pinned) | 0.44 |

Reading the two measures together:

- **The proxy over-counts where the capsules are wider than the limb** (walk: 245 proxy samples,
  0 free body-mesh samples; the free overlaps are the thigh capsule's circular shell).
- **The proxy under-counts where the body has no capsule.** `pose_puppet` has 0 proxy samples and
  449 968 body-mesh samples (46 mm at frame 110, winding 1.70): the skirt is pinned at the hips
  and drapes to the floor while the body lies on the floor — the clip's own skinned mesh dips
  0.408 m below the floor at frame 51 — so the skirt is trapped under the lying body, and the
  torso, the back and the pelvis have no capsule. `sit_on_floor` / `stand_up` (0 proxy samples)
  show the same at a smaller scale; their deepest samples wind at 0.44 (the top's bowl, not the
  skin, as in `moving_chair`).
- **The waistband ring is the one real penetration all clips share**: the pinned samples inside
  the waist skin (walk 734 in 50 frames, at most 6 mm; arms_crossing 198; hand_on_thigh 169) —
  the pinned ring is the cloth's anchor, not a simulation result.

### The residual frames, classified

`effective gap` = axis distance − (r₁ + r₂ + t₁ + t₂ + 2 × 0.004 m particle radius), i.e.
`−overlap − (t₁ + t₂ + 0.008)`; a negative gap means no particle fits between the two colliders.
The pairs shown are the frame's capsule-capsule intersections other than the intentional joint
overlaps (knee `upperLeg/lowerLeg` 0.142 m — effective gap −0.158 m — in every frame).

| Frame | Proxy | Body mesh | Capsule pairs that matter | Effective gap | Pinned / squeeze | Class |
| --- | --- | --- | --- | --- | --- | --- |
| walk 14 | 192 (39 pinned, 153 free), 0.0100 m leftUpperLeg | 39 (39 pinned), 0.0043 m, winding 1.24 | rightUpperLeg/rightHand 0.011, leftUpperLeg/rightLowerLeg 0.008, rightUpperLeg/leftLowerLeg 0.002; hips/leftUpperLeg 0.073; thighs 0.044 | −0.085 (hips/thigh), −0.056 (thighs), −0.023 (thigh/hand) | 39 pinned; squeezed 0 | **proxy-only** for the 153 free samples (thigh capsule 0.092 over the 0.090 thigh mesh); the 39 pinned are a shallow **real** waistband penetration (4.3 mm, skin, winding 1.24) |
| moving_chair 112 | 46 (25 pinned, 21 free), 0.0145 m rightHand | 216 (50 pinned, 166 free), 0.0306 m, winding 0.50 (skin 0.00, top 0.50) | rightUpperLeg/rightHand 0.010; hips/leftUpperLeg 0.085, hips/rightUpperLeg 0.083; thighs 0.026 | −0.097 (hips/thigh), −0.038 (thighs), −0.022 (thigh/hand) | 50 pinned; squeezed 1 sample (1 pinned) | **over-overlap squeeze** — the hand capsule sits 10 mm inside the thigh capsule (no room for a particle); the body mesh's 216 samples are inside the **top's open bowl** (blouse), not the body skin; the 14.5 mm proxy overlap does not reach the skin |
| parkour 284 | 17 (11 pinned), 0.0370 m rightHand | 15 (9 pinned, 6 free), 0.012 m, winding 0.97 | rightUpperLeg/rightHand 0.093, rightUpperLeg/rightForearm 0.045, rightLowerLeg/rightHand 0.013; hips/rightUpperLeg 0.083; thighs 0.021 | −0.105 (thigh/hand), −0.091 (thigh/forearm), −0.029 (shin/hand) | 11 pinned; squeezed 7 samples (4 pinned) | **over-overlap squeeze from the clip's own arm-through-thigh pose**: the hand capsule is 93 mm inside the thigh capsule and the forearm 45 mm; the skirt is squeezed between them (7 samples). The 37 mm proxy figure is mostly the two proxy volumes overlapping; the real body-mesh penetration is 15 samples, 12 mm (winding 0.97) |
| parkour 316 | 127 (124 pinned), 0.033 m hips | 1 370 (643 pinned, 727 free), 0.033 m, winding 1.73 | hips/leftUpperLeg 0.086, hips/rightUpperLeg 0.071; thighs 0.022 | −0.098 (hips/left thigh), −0.083 (hips/right thigh) | 643 pinned; squeezed 0 | **insufficient coverage** — the hips capsule (0.095 m) is narrower than the pelvis mesh (0.164 m measured); the skirt (the pinned waistband and 727 free samples) sinks 33 mm into the pelvis/waist skin (winding 1.73, inside the skin) |

The deepest body-mesh frames are next to 316: `parkour` 310–313 report 63 mm at frame 312 (free,
winding 1.89) with the body about 3 000 samples inside — the same insufficient pelvis coverage
during the vault, where the measured pelvis (0.164 m) is not covered by the 0.095 m hips capsule.

### No fix attempted in this round

The classification names the two calibration items the review reserves for a later round: the hips
capsule radius (0.095 m against the 0.164 m pelvis measured from the mesh) and the hand/thigh
collider overlap (the clip's own forearm through the thigh: 45–93 mm, which no radius or offset can
undo). No radius or offset was changed here — a change to the hips capsule changes the whole skirt
drape and has to be measured against all eight clips; the numbers above are the input to that
calibration.

### Limits of the metric

- The mesh is not watertight: the inside test is a vote (mean solid-angle fraction over 24
  directions), not an exact winding number; the exact value is recorded for the worst sample of
  each frame as the check. Samples within ±0.05 of 0.5 are borderline (the top's open hem).
- The body mesh includes the top sub-mesh (the blouse); a sample inside the blouse's bowl counts as
  inside the body mesh — the winding number separates it (0.4–0.7) from the body skin (≥ 1.05).
- Depth is the distance to the nearest triangle, measured only for samples the vote places inside.
- The vote costs 0.6–1.2 s per frame; the metric is on for every run that has the skirt rig (it is
  not a separate switch).

### Debug overlay: orange body-mesh markers

With `-vcDebugCloth on` the frame also draws **orange** (255, 140, 0) markers for the skirt-surface
samples the body-mesh vote places inside the body mesh — the red capsule markers are drawn first
and the orange ones after them, so a capsule overlap that is not a body penetration stays red. The
report's `debugCloth` gains `bodyMarkers` and `bodyMarkersInView`. All eight clips were re-run
with the new overlay (the eight PNG stills were later removed in demo media rebuild; the measured marker and
pixel counts remain below):

| Clip | Frame | Proxy markers (in view) | Body-mesh markers (in view) | Red pixels | Orange pixels |
| --- | ---: | ---: | ---: | ---: | ---: |
| walk | 14 | 192 (192) | 39 (39) | 986 | 340 |
| pose_puppet | 80 | 0 (0) | 1 520 (1 520) | 0 | 2 616 |
| moving_chair | 112 | 46 (46) | 216 (216) | 163 | 887 |
| parkour | 284 | 17 (17) | 15 (15) | 193 | 305 |
| arms_crossing | 21 | 0 (0) | 0 (0) | 0 | 0 |
| hand_on_thigh | 18 | 0 (0) | 12 (12) | 0 | 129 |
| sit_on_floor | 0 | 0 (0) | 15 (15) | 0 | 190 |
| stand_up | 40 | 0 (0) | 0 (0) | 0 | 0 |

The pixel columns count exact colours (255, 32, 32) and (255, 140, 0) in the saved PNG; the frame
is the one the report's `debugCloth.frame` names (the frame of the proxy's worst depth, or the
closest approach when there is no overlap). The debug option stays opt-in: the default runs, the
README demo media and the committed GIFs are unchanged, and a clean checkout without Obi still
prints the exit-2 message for `-vcSkirtCloth obi` / `-vcDebugCloth on`.


## Collision coverage sweep and collision instrumentation

Experiment 1 of the research notes ([`collision-proxy-calibration.md`](../research/collision-proxy-calibration.md)
§4.2-4.3, [`obi-collision-architecture.md`](../research/obi-collision-architecture.md) §4) was
swept on humanis-default: `-vcCharacter humanis-default -vcEvery 1000 -vcSkirtCloth obi
-vcSpringGravity 0.3 -job-worker-count 1 -vcClothSelfCollisions off`, no debug overlay, log and
report per configuration under `artifacts/unity-visual-t1283/sweep/`. The body-mesh metric and
the solve do not depend on the render stride: the instrumentation-only baseline reproduced the
body-mesh penetration numbers exactly (`pose_puppet` 449,968 body-mesh samples, worst 0.0456 m @ 110 winding
1.70, drape lap 37.19 % / floor 59.67 %, proxy 0; `parkour` 56,595, worst 0.0631 m @ 312,
proxy 1,906 / 555 deeper than 1 cm). Three sweep options were added, each defaulting to the
rig's compiled-in value (`ObiSkirtClothRig.cs`): `-vcHipsRadius <m>` (override the Hips capsule
radius 0.095 m); `-vcPelvisProxy default|off|p95|<m>` (the joint/palm/pelvis proxy Hips -> crotch capsule, `p95`
sizing it from the mesh-measured p95 radial extent of the pelvis band, 0.101 m, instead of the
0.164 m outward maximum); `-vcTorsoProxy default|off|<m>` (a Spine -> Chest capsule at the given
radius, thickness 0.002 m).

The sweep matrix (coarse runs; body = actual body-mesh inside samples; proxy = mesh-surface
samples inside a body capsule):

| Config | parkour body (free / pinned) | parkour body > 1 cm / > 2 cm | parkour body worst (winding) | parkour proxy / > 1 cm (free > 1 cm) | stretch | solve ms |
| --- | ---: | ---: | --- | ---: | ---: | ---: |
| baseline (11 capsules) | 56,595 (30,519 / 26,076) | 24,693 / 5,164 | 0.063 m @ 312 (1.89) | 1,906 / 555 (184) | 14.17 | 37.94 |
| hips 0.11 m | 53,701 (30,013 / 23,688) | 17,473 / 3,933 | 0.065 m @ 313 (1.90) | 1,709 / 669 (102) | 13.26 | 39.23 |
| hips 0.12 m | 49,988 (28,329 / 21,659) | 17,006 / 3,999 | 0.067 m @ 314 (1.91) | 2,198 / 746 (237) | 14.19 | 39.40 |
| hips 0.13 m | 38,587 (21,063 / 17,524) | 14,632 / 3,798 | 0.067 m @ 313 (1.91) | 1,462 / 599 (85) | 14.12 | 39.26 |
| pelvis p95 (0.101 m) | 54,941 (28,270 / 26,671) | 23,991 / 5,192 | 0.063 m @ 312 (1.89) | 3,556 / 1,403 (272) | 13.59 | 39.57 |
| torso 0.10 m | 86,737 (54,263 / 32,474) | 43,353 / 12,330 | 0.045 m @ 329 (0.52) | 2,429 / 901 (867) | 14.13 | 39.00 |
| torso 0.11 m | 75,079 (43,882 / 31,197) | 35,353 / 10,933 | 0.044 m @ 329 (0.51) | 2,699 / 886 (776) | 14.25 | 38.81 |
| torso 0.12 m | 70,099 (40,197 / 29,902) | 34,763 / 13,766 | 0.044 m @ 328 (0.49) | 2,981 / 1,275 (1,119) | 13.02 | 39.14 |

| Config | pose_puppet body (free / pinned) | pose_puppet body > 1 cm / > 2 cm | pose_puppet body worst (winding) | pose_puppet proxy / > 1 cm | drape lap / floor | stretch | solve ms |
| --- | ---: | ---: | --- | ---: | ---: | ---: | ---: |
| baseline (11 capsules) | 449,968 (365,951 / 84,017) | 221,802 / 43,716 | 0.046 m @ 110 (1.70) | 0 / 0 | 37.19 / 59.67 % | 7.63 | 46.80 |
| hips 0.11 m | 373,447 (292,636 / 80,811) | 186,172 / 33,972 | 0.039 m @ 60 (0.42) | 0 / 0 | 31.34 / 58.56 % | 4.72 | 47.41 |
| hips 0.12 m | 271,794 (189,873 / 81,921) | 138,015 / 16,352 | 0.040 m @ 82 (0.39) | 0 / 0 | 30.60 / 58.15 % | 2.90 | 47.52 |
| hips 0.13 m | 161,354 (102,680 / 58,674) | 67,784 / 8,576 | 0.039 m @ 44 (0.51) | 4 / 0 | 30.62 / 57.93 % | 2.78 | 47.73 |
| pelvis p95 (0.101 m) | 481,323 (384,389 / 96,934) | 236,387 / 37,453 | 0.041 m @ 110 (1.70) | 2 / 0 | 29.55 / 59.86 % | 3.69 | 49.15 |
| torso 0.10 m | 423,869 (343,349 / 80,520) | 208,450 / 40,869 | 0.046 m @ 116 (1.70) | 0 / 0 | 36.92 / 59.58 % | 6.99 | 48.49 |
| torso 0.11 m | 387,805 (317,243 / 70,562) | 199,209 / 39,468 | 0.041 m @ 115 (1.70) | 0 / 0 | 37.79 / 59.72 % | 3.61 | 49.42 |
| torso 0.12 m | 336,098 (261,625 / 74,473) | 171,518 / 31,071 | 0.038 m @ 43 (0.52) | 0 / 0 | 37.46 / 59.39 % | 2.70 | 48.84 |

**Decision: no collider change accepted; the rig keeps its eleven capsules.** Every candidate
fails a stated acceptance guard:

- **Hips radius 0.11 / 0.12 / 0.13 m** lowers the total body-mesh count but fails the pose_puppet
drape floor (lap contact 30.6-31.3 % against the 35 % bar, baseline 37.19 %) and raises the
parkour proxy deeper than 1 cm (599-746 against 555); the parkour vault worst depth does not
fall (0.063 -> 0.065-0.067 m).
- **Pelvis capsule at the measured p95 (0.101 m)** fails the drape floor (29.55 %), raises the
pose_puppet body-mesh count (481,323 against 449,968) and explodes the parkour proxy (3,556
samples, 1,403 deeper than 1 cm against 555) because a 0.101 m radius around the Hips -> crotch
axis reaches the lap wedge between the thighs.
- **Spine -> Chest torso capsule 0.10 / 0.11 / 0.12 m** cuts the parkour vault frames 311-313
(body worst 0.0597 / 0.0631 / 0.0625 m at winding 1.89-1.91 falls to 0.019-0.035 m) and
improves pose_puppet (449,968 -> 423,869 / 387,805 / 336,098; worst depth 0.046 -> 0.046 /
0.041 / 0.038 m; drape lap 36.92-37.79 % and floor 59.39-59.72 %; proxy still 0). It fails the
parkour guards: the clip-wide body-mesh count rises (86,737 / 75,079 / 70,099 against 56,595)
and the parkour proxy deeper than 1 cm rises (901 / 886 / 1,275 against 555; free 867 / 776 /
1,119 against 184). The added body-mesh samples are in the open-blouse bowl band (winding
0.47-0.66; e.g. frame 320 goes from 755 samples at winding 1.55 to 4,530 at winding 0.48 for
the 0.11 m capsule) and the proxy samples sit in the clip's own right-forearm/thigh squeeze:
the torso capsule pushes the skirt out of the body skin into the space between the skin and the
blouse, and into the limb-capsule overlap. Judging that trade needs the body-mesh count split
into the body-skin winding band (1.0-2.0) and the blouse-bowl band; the report does not yet
carry that split, so no torso capsule is kept.

The decision keeps the collider set and all its numbers at the body-mesh penetration baseline
(`walk` 734 body-mesh / 245 proxy, `moving_chair` 8,663 / 1,045 / 52 deeper than 1 cm,
`parkour` 56,595 / 1,906 / 555, `pose_puppet` 449,968 / 0, arm-end runs 19 / 29 frames,
drape 37.19 / 59.67 %).

**Instrumentation added (values unchanged).** Every skirt-cloth report now carries
`surfaceCollisions`; the simplex counts `simplexCount`, `simplexPointCount`, `simplexEdgeCount`,
`simplexTriangleCount`; the solver collision parameters `maxDepenetration`, `collisionMargin`,
`colliderCCD`, `particleCCD`, `surfaceCollisionIterations`, `surfaceCollisionTolerance`; and
for the six configured constraint groups (`distance`, `bending`, `skin`, `collision`,
`particleCollision`, `pin`) the `...ConstraintEnabled` and `...EvaluationOrder` fields plus
`pinIterations`. The rig prints a `SKIRT-CLOTH collision parameters:` log line per report.
Measured baseline: surface collisions false; 1,848 point simplices (0 edge, 0 triangle);
collision margin 0.020 m; max depenetration 10 m/s; collider CCD 1; particle CCD 0; surface
collision iterations 8; tolerance 0.005 m; distance Sequential x12, bending Parallel x2, skin
Sequential x2, collision Sequential x6, particle collision Sequential x1, pin Parallel x1.

**Refresh of the eight clips.** The eight clips were re-rendered with the unchanged rig and the
new report fields (`-vcSkirtCloth obi -vcSpringGravity 0.3 -job-worker-count 1`, the D-4 cameras,
the seated scenarios with `-vcDistance 5.8 -vcClothContactPasses 2`, `-vcDebugCloth on`,
`-vcClothSelfCollisions off`), and the seven committed reports
(`motionbricks-{moving-chair,parkour,pose-puppet}.sequence-report.json` and
`scenario-*.sequence-report.json`) plus the eight debug stills were refreshed in that run (the
eight debug PNGs were later removed in demo media rebuild). Every physics field reproduces the body-mesh penetration
numbers exactly: `walk` 734 body-mesh / 0.0056 m @ 7 / proxy 245 / 0 deeper than 1 cm, failures 0;
`moving_chair` 8,663 / 0.035 m @ 265 / > 1 cm 2,552 / proxy 1,045 / 52, failures 2, arm-end
longest run 19 frames; `parkour` 56,595 / 0.063 m @ 312 (winding 1.89) / > 1 cm 24,693 /
> 2 cm 5,164 / proxy 1,906 / 555, failures 15, arm-end longest run 29 frames; `pose_puppet`
449,968 (84,017 pinned / 365,951 free) / 0.046 m @ 110 winding 1.70 / > 1 cm 221,802 /
> 2 cm 43,716 / proxy 0 / drape lap 37.19 % and floor 59.67 %, failures 3; `arms_crossing` 198,
`hand_on_thigh` 172, `sit_on_floor` 1,377, `stand_up` 1,972, failures 0. All eight debug images
are byte-identical to the body-mesh penetration files (MD5), as expected from the unchanged physics. The
refreshed solve means are 37.5 / 40.9 / 38.9 / 47.6 ms per frame on walk / moving_chair / parkour /
pose_puppet and 35.3 / 35.7 / 41.5 / 41.4 on the four scenarios, all below the 50 ms bar. Each
report now carries the new fields (`surfaceCollisions` false, `simplexCount` 1,848 = 1,848 point /
0 edge / 0 triangle, `maxDepenetration` 10, `collisionMargin` 0.02, `colliderCCD` 1,
`particleCCD` 0, `surfaceCollisionIterations` 8, `surfaceCollisionTolerance` 0.005, and the
constraint-group fields listed above).


## Waistband pin sweep: compliance, pin collision filter and skin-relative pin offset

Experiment 2 of the research notes ([`obi-collision-architecture.md`](../research/obi-collision-architecture.md)
§2.4 and §4) was swept on humanis-default: `-vcCharacter humanis-default -vcEvery 1000
-vcSkirtCloth obi -vcSpringGravity 0.3 -job-worker-count 1 -vcClothSelfCollisions off`, no debug
overlay, log and report per configuration under `artifacts/unity-visual-t1284/sweep/`. Two sweep
options were added, each defaulting to the rig's compiled-in value (`ObiSkirtClothRig.cs`):
`-vcWaistbandPinCompliance <m>` (override the linear compliance of the 212 dynamic waistband pin
constraints, compiled-in 2.000, rotational compliance off) and `-vcPinCollisionFilter
off|hips|hips-thighs|all` (the pinned waistband particles move to their own Obi collision
category, category 2 with mask 0xffff, and the named body capsules lose that category from their
mask, 0xffff -> 0xfffb with category 0, so they generate no contacts with the pin ring; `hips` =
the Hips capsule, `hips-thighs` = Hips and both upper-leg capsules, `all` = all eleven body
capsules; `off` keeps the compiled-in behaviour).

The sweep matrix (coarse runs; body = actual body-mesh inside samples, pinned = the pinned share
of them, proxy = mesh-surface samples inside a body capsule):

| Config | walk body (free / pinned) | walk worst pinned | walk proxy / > 1 cm | waistband max / mean displacement | stretch | solve ms |
| --- | ---: | --- | ---: | ---: | ---: | ---: |
| baseline (2.0, no filter) | 734 (0 / 734) | 0.0056 m @ 7 | 245 / 0 | 0.201 / 0.070 m | 1.57 | 37.5 |
| compliance 1.0 | 691 (33 / 658) | 0.0249 m @ 34 | 112 / 23 | 0.124 / 0.040 m | 1.70 | 37.1 |
| compliance 4.0 | 1,894 (1,853 / 41) | 0.0038 m @ 6 | 880 / 229 | 0.302 / 0.136 m | 1.45 | 39.5 |
| compliance 8.0 | 26,490 (22,779 / 3,711) | 0.0237 m @ 51 | 51 / 0 | 0.447 / 0.268 m | 1.32 | 40.6 |
| filter hips | 731 (0 / 731) | 0.0058 m @ 32 | 235 / 1 | 0.201 / 0.070 m | 1.57 | 36.8 |
| filter hips-thighs | 736 (0 / 736) | 0.0060 m @ 32 | 273 / 32 | 0.201 / 0.070 m | 1.57 | 36.6 |
| filter all | 1,058 (0 / 1,058) | 0.0089 m @ 34 | 2,191 / 778 | 0.197 / 0.068 m | 1.56 | 36.7 |

| Config | parkour body (free / pinned) | parkour worst pinned | parkour proxy / > 1 cm (collider-overlap pinned) | waistband max / mean displacement | stretch | solve ms | arm-end longest run |
| --- | ---: | --- | ---: | ---: | ---: | ---: | ---: |
| baseline (2.0, no filter) | 56,595 (30,519 / 26,076) | 0.0625 m @ 313 | 1,906 / 555 (236) | 0.388 / 0.091 m | 14.17 | 38.9 | 29 |
| compliance 1.0 | 61,408 (32,155 / 29,253) | 0.0707 m @ 321 | 2,450 / 771 (242) | 0.312 / 0.065 m | 13.75 | 38.6 | 22 |
| compliance 4.0 | 44,573 (28,435 / 16,138) | 0.0453 m @ 204 | 3,647 / 891 (189) | 0.580 / 0.162 m | 17.02 | 40.5 | 25 |
| compliance 8.0 | 94,961 (71,509 / 23,452) | 0.0381 m @ 227 | 8,265 / 4,725 (387) | 1.249 / 0.345 m | 11.93 | 40.8 | 0 |
| filter hips | 54,673 (28,417 / 26,256) | 0.0696 m @ 312 | 5,691 / 2,662 (1,002) | 0.364 / 0.091 m | 14.33 | 38.8 | 42 |
| filter hips-thighs | 93,135 (42,976 / 50,159) | 0.0698 m @ 312 | 77,205 / 48,173 (15,055) | 0.422 / 0.090 m | 14.34 | 38.5 | 43 |
| filter all | 88,044 (33,407 / 54,637) | 0.0722 m @ 320 | 87,537 / 50,726 (18,539) | 0.387 / 0.089 m | 14.43 | 38.0 | 52 |

| Config | pose_puppet body (free / pinned) | pose_puppet worst pinned | pose_puppet proxy / > 1 cm | drape lap / floor | waistband max / mean displacement | stretch | solve ms |
| --- | ---: | --- | ---: | ---: | ---: | ---: | ---: |
| baseline (2.0, no filter) | 449,968 (365,951 / 84,017) | 0.0385 m @ 45 | 0 / 0 | 37.19 / 59.67 % | 0.218 / 0.051 m | 7.63 | 47.6 |
| compliance 1.0 | 424,712 (341,610 / 83,102) | 0.0360 m @ 114 | 0 / 0 | 34.26 / 58.79 % | 0.222 / 0.046 m | 3.63 | 46.6 |
| compliance 4.0 | 474,889 (387,467 / 87,422) | 0.0468 m @ 115 | 3 / 0 | 35.71 / 61.52 % | 0.299 / 0.066 m | 3.40 | 48.1 |
| compliance 8.0 | 532,570 (412,267 / 120,303) | 0.0504 m @ 116 | 0 / 0 | 35.23 / 63.40 % | 0.418 / 0.093 m | 3.90 | 48.9 |
| filter hips | 444,412 (361,241 / 83,171) | 0.0384 m @ 45 | 296 / 0 | 37.38 / 59.69 % | 0.216 / 0.051 m | 6.54 | 46.9 |
| filter hips-thighs | 439,964 (348,921 / 91,043) | 0.0396 m @ 43 | 55,066 / 30,865 | 35.55 / 59.97 % | 0.217 / 0.053 m | 3.47 | 46.5 |
| filter all | 434,798 (345,909 / 88,889) | 0.0370 m @ 114 | 65,609 / 34,583 | 36.05 / 60.26 % | 0.217 / 0.053 m | 3.40 | 45.9 |

**Decision: no change accepted; the pin stays at linear compliance 2.000 with no collision
filter.** Every candidate fails at least one stated guard:

- **Compliance 1.0 (stiffer)** holds the ring closer to its target (waistband max displacement
  0.201 -> 0.124 m on walk) and lowers `pose_puppet` (449,968 -> 424,712; pinned 84,017 ->
  83,102; worst pinned 0.0385 -> 0.0360 m), but `walk` worst pinned depth rises 0.0056 ->
  0.0249 m and its proxy deeper than 1 cm goes 0 -> 23 (guard: 0); `parkour` body-mesh rises
  56,595 -> 61,408 (pinned 26,076 -> 29,253), worst pinned 0.0625 -> 0.0707 m, proxy > 1 cm
  555 -> 771; and the `pose_puppet` drape lap drops to 34.26 % (below the 35 % bar, baseline
  37.19 %).
- **Compliance 4.0** lets the skirt below the ring sink into the body skin: `walk` body-mesh
  734 -> 1,894 (free 0 -> 1,853), proxy > 1 cm 0 -> 229; `parkour` proxy > 1 cm 555 -> 891,
  waistband drift 0.388 -> 0.580 m, stretch 14.17 -> 17.02; `pose_puppet` body-mesh 449,968 ->
  474,889, worst pinned 0.0385 -> 0.0468 m.
- **Compliance 8.0** is too soft to hold the ring: `walk` body-mesh 26,490 (pinned 3,711),
  `parkour` 94,961, `pose_puppet` 532,570, waistband drift up to 1.249 m on parkour.
- **Filter hips** improves `pose_puppet` (body 449,968 -> 444,412, pinned 84,017 -> 83,171,
  drape lap 37.38 %, floor 59.69 %) and lowers `parkour` body-mesh (54,673), but `parkour` proxy
  deeper than 1 cm goes 555 -> 2,662, collider-overlap pinned samples 236 -> 1,002, worst
  pinned 0.0625 -> 0.0696 m, arm-end longest run 29 -> 42 frames, and `walk` proxy > 1 cm
  0 -> 1: without the contact the ring sits inside the Hips capsule and drags the cloth beside
  it inside the capsule surface.
- **Filter hips-thighs**: `walk` proxy > 1 cm 0 -> 32; `parkour` body-mesh 56,595 -> 93,135
  (pinned 26,076 -> 50,159), proxy > 1 cm 555 -> 48,173; `pose_puppet` proxy > 1 cm 0 -> 30,865.
- **Filter all**: `walk` proxy > 1 cm 0 -> 778; `parkour` 555 -> 50,726; `pose_puppet`
  0 -> 34,583.

The decision keeps the compiled-in pin and the unfiltered collision masks, so every physics
number stays at the body-mesh penetration baseline (`walk` 734, `moving_chair` 8,663, `parkour` 56,595,
`pose_puppet` 449,968 body-mesh samples; drape lap 37.19 % / floor 59.67 %; arm-end runs
19 / 29 frames; failures 0 / 2 / 15 / 3).

**Skin-relative pin offset (measured; the pin target is unchanged).** The pin target ring against
the posed skinned skirt waistband: `arms_crossing` max 0.000001 m (no leg motion, so the
skinning puts the ring exactly on the skinned waistband); `walk` max 0.060 m, mean 0.011 m;
`parkour` max 0.294 m, mean 0.027 m; `pose_puppet` max 0.285 m, mean 0.049 m. The offset exists
because the skirt's front and back chains hang from the upper-leg bones: the skinned waistband
follows the legs while the pin target stays rigid on the Hips bone. Against the posed body mesh
(the rest ring against the waist skin, the same inside vote and nearest-triangle distance the
surface samples use): `walk` 287 of 19,292 ring samples inside the body (worst 0.0080 m @ 89),
`parkour` 8,808 of 87,132 (worst 0.0588 m @ 303), `pose_puppet` 9,333 of 48,548 (worst
0.0574 m @ 181). A skin-relative pin target (pinning the ring to the posed skinned waistband
instead of the Hips-rigid rest offset) would move the pin by these amounts; it needs its own
sweep and is not changed in this round.

**Instrumentation added (read only, values unchanged).** Every skirt-cloth report now carries
`pinCollisionFilter`, `pinCollisionCategory`, `pinCollisionMask`, `pinnedCollisionsSkipped`
(the colliders whose mask excludes the pinned category), `pinSkinOffsetMaxM`,
`pinSkinOffsetMeanM`, `pinSkinOffsetWorstFrame`, `pinSkinOffsetWorstParticle`,
`pinSkinOffsetSamples`, and `pinRingToBodySamples`, `pinRingToBodyInsideSamples`,
`pinRingToBodyWorstInsideDepthM`, `pinRingToBodyWorstInsideFrame`,
`pinRingToBodyWorstInsideParticle`, `pinRingToBodyMeanDistanceM`, `pinRingToBodyMaxDistanceM`,
`pinRingToBodyMaxDistanceFrame`; the rig prints a `SKIRT-CLOTH pin sweep:` line and a
`SKIRT-CLOTH pin rest ring vs posed skinned waist:` line per report. The instrumentation-only
baseline reproduces the body-mesh penetration numbers exactly (the `sanity_base` coarse `arms_crossing` run:
198 body-mesh / 0.00495 m @ 55 / waistband 0.169 / 0.066 m / stretch 1.52 / contact run 9
frames).

**Refresh of the eight clips (no pin change).** The eight clips were re-rendered with the
unchanged rig and the new report fields (`-vcSkirtCloth obi -vcSpringGravity 0.3
-job-worker-count 1`, the D-4 cameras, the seated scenarios with `-vcDistance 5.8
-vcClothContactPasses 2`, `-vcDebugCloth on`, `-vcClothSelfCollisions off`), and the seven
committed reports (`motionbricks-{moving-chair,parkour,pose-puppet}.sequence-report.json` and
`scenario-*.sequence-report.json`) were refreshed (the eight debug PNGs from that run were later
removed in demo media rebuild). Every field the collision-coverage sweep report already had reproduces it exactly
(0 value diffs across the seven reports, solve timings excepted): `walk` 734 body-mesh /
0.0056 m @ 7 / proxy 245 / 0 deeper than 1 cm, failures 0; `moving_chair` 8,663 / 0.035 m @ 265 /
> 1 cm 2,552 / proxy 1,045 / 52, failures 2, arm-end longest run 19 frames; `parkour` 56,595 /
0.063 m @ 312 (winding 1.89) / > 1 cm 24,693 / > 2 cm 5,164 / proxy 1,906 / 555, failures 15,
arm-end longest run 29 frames; `pose_puppet` 449,968 (84,017 pinned / 365,951 free) / 0.046 m
@ 110 winding 1.70 / > 1 cm 221,802 / > 2 cm 43,716 / proxy 0 / drape lap 37.19 % and floor
59.67 %, failures 3; `arms_crossing` 198, `hand_on_thigh` 172, `sit_on_floor` 1,377,
`stand_up` 1,972, failures 0. All eight debug images are byte-identical to the committed files
(MD5). The refreshed solve means are 37.4 / 41.2 / 39.3 / 47.3 ms per frame on walk /
moving_chair / parkour / pose_puppet and 35.1 / 36.0 / 41.6 / 41.6 on the four scenarios, all
below the 50 ms bar; the contact runs are 9 / 9 / 5 / 5 frames on arms_crossing / hand_on_thigh /
sit_on_floor / stand_up. Every report carries the new pin fields (`pinCollisionFilter` `off`,
`pinCollisionCategory` -1, `pinCollisionMask` `none`, `pinnedCollisionsSkipped` `none`) and the
per-clip skin-relative pin offset:

| Clip | pinSkinOffset max / mean | pin ring inside the body mesh (of samples) | worst inside depth |
| --- | ---: | ---: | --- |
| walk | 0.060 / 0.011 m | 287 / 19,292 | 0.0080 m @ 89 |
| moving_chair | 0.259 / 0.041 m | 9,116 / 59,360 | 0.0577 m @ 107 |
| parkour | 0.294 / 0.027 m | 8,808 / 87,132 | 0.0588 m @ 303 |
| pose_puppet | 0.285 / 0.049 m | 9,333 / 48,548 | 0.0574 m @ 181 |
| arms_crossing | 0.000001 / 0.000001 m | 1,299 / 12,932 | 0.0114 m @ 12 |
| hand_on_thigh | 0.003 / 0.001 m | 604 / 12,932 | 0.0118 m @ 29 |
| sit_on_floor | 0.251 / 0.055 m | 2,419 / 12,932 | 0.0579 m @ 40 |
| stand_up | 0.251 / 0.055 m | 2,410 / 12,932 | 0.0579 m @ 20 |

## Surface collision sweep with the fine mesh

Experiment 3 of the research notes ([`obi-collision-architecture.md`](../research/obi-collision-architecture.md)
§4) was swept on humanis-default: `-vcCharacter humanis-default -vcEvery 1000 -vcSkirtCloth obi
-vcSpringGravity 0.3 -job-worker-count 1 -vcClothSelfCollisions off`, no debug overlay, log and
report per configuration under `artifacts/unity-visual-t1285/sweep/`. Three options were added
(`ObiSkirtClothRig.cs`), each defaulting to the compiled-in behaviour:

- `-vcClothSurfaceCollisions on|off` (default `off`) — sets `ObiActor.surfaceCollisions = true`
  after the skinned cloth actor is loaded; the property setter marks `solver.dirtySimplices |=
  simplexTypes` and the first `StartSimulation`'s `PushSimplices` rebuilds the solver's simplex
  list and `solver.simplexCounts`;
- `-vcClothSurfaceIterations <n>` (1..32, default 8 = Obi's default) — the solver's
  `surfaceCollisionIterations` (Frank-Wolfe iterations per candidate pair);
- `-vcClothSurfaceTolerance <m>` (default 0.005 m = Obi's default) — the solver's
  `surfaceCollisionTolerance` (early-exit tolerance).

Two Obi 7.2 source facts had to be handled for the switch to be honoured. `ObiSkinnedClothBlueprint.Initialize`
generates `deformableTriangles` but never calls `CreateSimplices` (the plain `ObiClothBlueprint`
does), so the blueprint's `triangles` array stays null and `PushSimplices` builds zero simplices
when `surfaceCollisions` is true (the first sanity run reported 0 simplices, 0 triangles); the rig
copies `deformableTriangles` into `blueprint.triangles` when the switch is on. The runtime switch
is set after the actor is loaded (`_cloth.isLoaded`), because the setter's dirty mark only fires
when the solver is non-null. The switch off leaves the blueprint and the solver path untouched.

Measured simplex counts (report fields `simplexCount`, `simplexPointCount`, `simplexEdgeCount`,
`simplexTriangleCount`): surface off → 1,848 point simplices (0 edge, 0 triangle); surface on →
3,520 triangle simplices (0 point, 0 edge), 1.90× the broadphase list. A single-clip sanity check
on `arms_crossing` (61 frames, coarse) with 8 / 0.005 confirmed the switch: 3,520 triangle
simplices, `colliderContacts` 1,466 against 657, body-mesh 159 samples against 198, but solve
mean 82.7 ms against 35.1 ms.

The sweep matrix (coarse runs; body = actual body-mesh inside samples, proxy = mesh-surface
samples inside a body capsule; the `on` configs show iterations / tolerance):

| Config | walk body (free / pinned) | walk body > 1 cm / > 2 cm | walk body worst (frame) | walk proxy / > 1 cm | stretch | solve ms |
| --- | ---: | ---: | --- | ---: | ---: | ---: |
| off (baseline) | 734 (0 / 734) | 0 / 0 | 0.0056 m @ 7 (1.19) | 245 / 0 | 1.57 | 37.7 |
| on 8 / 0.005 | 740 (0 / 740) | 0 / 0 | 0.0058 m @ 9 (1.18) | 141 / 0 | 1.57 | 92.7 |
| on 4 / 0.005 | 749 (0 / 749) | 0 / 0 | 0.0059 m @ 14 (1.20) | 164 / 0 | 1.57 | 92.3 |
| on 8 / 0.01 | 739 (0 / 739) | 0 / 0 | 0.0059 m @ 52 (1.20) | 84 / 0 | 1.57 | 93.4 |

| Config | moving_chair body (free / pinned) | moving_chair body > 1 cm / > 2 cm | moving_chair body worst (frame) | moving_chair proxy / > 1 cm | stretch | solve ms | arm-end run |
| --- | ---: | ---: | --- | ---: | ---: | ---: | ---: |
| off (baseline) | 8,663 (2,356 / 6,307) | 2,552 / 682 | 0.035 m @ 265 (0.49) | 1,045 / 52 | 5.92 | 40.8 | 19 |
| on 8 / 0.005 | 8,948 (2,480 / 6,468) | 2,712 / 705 | 0.032 m @ 72 (0.46) | 3,392 / 803 | 6.53 | 105.7 | 21 |
| on 4 / 0.005 | 8,935 (2,488 / 6,447) | 2,725 / 655 | 0.036 m @ 264 (0.46) | 2,958 / 717 | 6.86 | 105.8 | 21 |
| on 8 / 0.01 | 8,247 (2,256 / 5,991) | 2,638 / 700 | 0.036 m @ 264 (0.46) | 1,918 / 460 | 7.96 | 105.7 | 19 |

| Config | parkour body (free / pinned) | parkour body > 1 cm / > 2 cm | parkour body worst (frame) | parkour proxy / > 1 cm | stretch | solve ms | arm-end run |
| --- | ---: | ---: | --- | ---: | ---: | ---: | ---: |
| off (baseline) | 56,595 (30,519 / 26,076) | 24,693 / 5,164 | 0.063 m @ 312 (1.89) | 1,906 / 555 | 14.17 | 38.9 | 29 |
| on 8 / 0.005 | 132,937 (64,023 / 68,914) | 53,834 / 10,929 | 0.067 m @ 388 (1.62) | 2,620 / 871 | 28.66 | 107.4 | 21 |
| on 4 / 0.005 | 71,752 (40,841 / 30,911) | 34,265 / 6,850 | 0.063 m @ 310 (1.89) | 2,350 / 724 | 25.50 | 104.7 | 14 |
| on 8 / 0.01 | 163,362 (96,238 / 67,124) | 74,378 / 10,915 | 0.082 m @ 349 (1.66) | 2,625 / 840 | 27.15 | 107.8 | 12 |

| Config | pose_puppet body (free / pinned) | pose_puppet body > 1 cm / > 2 cm | pose_puppet body worst (frame) | pose_puppet proxy / > 1 cm | drape lap / floor | stretch | solve ms |
| --- | ---: | ---: | --- | ---: | ---: | ---: | ---: |
| off (baseline) | 449,968 (365,951 / 84,017) | 221,802 / 43,716 | 0.046 m @ 110 (1.70) | 0 / 0 | 37.19 / 59.67 % | 7.63 | 47.2 |
| on 8 / 0.005 | 449,447 (358,338 / 91,109) | 215,567 / 40,780 | 0.045 m @ 119 (1.70) | 2,139 / 51 | 37.66 / 58.93 % | 8.29 | 141.2 |
| on 4 / 0.005 | 453,236 (362,523 / 90,713) | 222,141 / 42,157 | 0.045 m @ 109 (1.70) | 2,134 / 46 | 37.40 / 59.09 % | 8.40 | 141.8 |
| on 8 / 0.01 | 432,252 (343,456 / 88,796) | 211,383 / 41,486 | 0.046 m @ 104 (1.70) | 93 / 0 | 36.52 / 57.58 % | 9.04 | 141.8 |

The two targeted stretched-edge frames did not improve either (body mesh = samples, depth, and
the proxy count / worst depth of that frame):

| Frame | Config | body mesh (pinned / free) | body worst | proxy / worst |
| --- | --- | ---: | ---: | ---: |
| moving_chair 112 | off | 216 (50 / 166) | 0.031 m | 46 / 0.015 m |
| moving_chair 112 | on 8 / 0.005 | 214 (48 / 166) | 0.028 m | 172 / 0.019 m |
| moving_chair 112 | on 4 / 0.005 | 244 (52 / 192) | 0.030 m | 176 / 0.023 m |
| moving_chair 112 | on 8 / 0.01 | 227 (58 / 169) | 0.030 m | 78 / 0.019 m |
| parkour 284 | off | 15 (9 / 6) | 0.012 m | 17 / 0.037 m |
| parkour 284 | on 8 / 0.005 | 22 (15 / 7) | 0.041 m | 41 / 0.072 m |
| parkour 284 | on 4 / 0.005 | 15 (8 / 7) | 0.018 m | 35 / 0.036 m |
| parkour 284 | on 8 / 0.01 | 11 (5 / 6) | 0.013 m | 17 / 0.033 m |

**Decision: no change accepted; surface collisions stay off.** The switch is kept (default
`off`) so the experiment can be re-run, but the rig's default path is unchanged:

- **The 50 ms mean solve bar breaks on all four clips and all three `on` configs.** Mean solve
  is 92.7 / 105.7 / 107.4 / 141.2 ms on walk / moving_chair / parkour / pose_puppet at 8 / 0.005
  (baseline 37.7 / 40.8 / 38.9 / 47.2 ms, 2.3-3.0×); iterations 4 does not recover it (92.3 /
  105.8 / 104.7 / 141.8 ms) and neither does tolerance 0.01 (93.4 / 105.7 / 107.8 / 141.8 ms).
  `colliderContacts` in the last step rise 1,118 → 2,343 (walk), 3,496 → 7,202 (moving_chair),
  1,330 → 5,431 (parkour) and 844 → 1,955 (pose_puppet) at 8 / 0.005.
- **Body-mesh / worst depth do not improve.** parkour body-mesh 56,595 → 132,937 / 71,752 /
  163,362 (2.35× / 1.27× / 2.89×) and its stretch 14.17× → 28.66× / 25.50× / 27.15×, breaking
  the 20× stretch bar; walk 734 → 740 / 749 / 739 with worst 0.0056 → 0.0058 / 0.0059 /
  0.0059 m; moving_chair 8,663 → 8,948 / 8,935 / 8,247 (only 8 / 0.01 improves the total) with
  worst 0.035 → 0.032 / 0.036 / 0.036 m; pose_puppet is the only clip that improves mildly at
  8 / 0.005 and 8 / 0.01 (449,968 → 449,447 / 432,252, worst 0.046 → 0.045 / 0.046 m) but its
  drape floor falls 59.67 → 58.93 / 57.58 % (lap 37.66 / 36.52 %, baseline 37.19 %).
- **The stretched-edge frames** do not improve: moving_chair 112 body mesh 216 → 214 samples but
  the proxy rises 46 → 172 samples and the stretch max 5.92× → 6.53×; parkour 284 body mesh 15 →
  22 samples with worst 0.012 → 0.041 m and proxy 17 → 41 samples with worst 0.037 → 0.072 m.
- **The proxy guard breaks**: moving_chair proxy deeper than 1 cm 52 → 803 / 717 / 460 (8 /
  0.005, 4, 8 / 0.01), parkour 555 → 871 / 724 / 840; pose_puppet proxy 0 → 2,139 / 2,134 / 93
  samples (51 / 46 / 0 deeper than 1 cm).
- **No new physics failure and no non-finite sample**: the coarse sweep's physics failure list is
  empty for every run (the per-run failures are the same two render-stride entries, plus the
  parkour prop frame-margin entries); the arm-end per-substep move and its ratio to the minimum
  rest edge are unchanged (0.0039 / 0.0034 / 0.0054 / 0.0028 m per substep, 0.37 / 0.32 /
  0.51 / 0.27 × the minimum rest edge on walk / moving_chair / parkour / pose_puppet), and the
  parkour `armSweepCrossings` rises 58 → 83 / 69 / 122.

The off runs reproduce the body-mesh penetration / waistband-pin sweep baseline exactly: walk 734 body-mesh / 0.0056 m
@ 7 / 245 proxy / 0 deeper than 1 cm; moving_chair 8,663 / 0.035 m @ 265 / 2,552 / 1,045 / 52;
parkour 56,595 / 0.063 m @ 312 (winding 1.89) / 24,693 / 5,164 / 1,906 / 555; pose_puppet
449,968 / 0.046 m @ 110 (winding 1.70) / 221,802 / 43,716 / proxy 0 / drape 37.19 % / 59.67 %.

**No refresh of the eight clips.** Because the change is rejected, the default rig path and the
committed seven sequence reports and eight debug images are unchanged; those reports already
carry the same `surfaceCollisions` (false), `simplexCount` (1,848 = 1,848 point / 0 edge /
0 triangle), `surfaceCollisionIterations` (8) and `surfaceCollisionTolerance` (0.005) fields as
the collision-coverage sweep baseline.

**Left for a later round.** The `on` mode was measured only on the four demo clips (plus the one
`arms_crossing` sanity check above), not on the four validation scenarios; a full eight-clip
re-render was not run because the change is rejected. The `ObiSkinnedClothBlueprint` gap (no
`CreateSimplices` call, so `triangles` stays null in 7.2) is worked around in the rig when the
switch is on. Experiments 4-6 of the research notes remain open.

## Depenetration and collision margin sweep

Experiment 4 of the research notes ([`obi-collision-architecture.md`](../research/obi-collision-architecture.md)
§4) was swept on humanis-default: `-vcCharacter humanis-default -vcEvery 1000 -vcSkirtCloth obi
-vcSpringGravity 0.3 -job-worker-count 1 -vcClothSelfCollisions off`, no debug overlay, log and
report per configuration under `artifacts/unity-visual-t1286/sweep/`. Two options were added
(`VisualCheckSequence.cs`, `VisualCheckSkirtCloth.cs`, `ObiSkirtClothRig.cs`), each defaulting
to the value already in effect:

- `-vcMaxDepenetration <m/s>` (default 10 = Obi's default) — sets
  `solver.parameters.maxDepenetration`, the one-step depenetration velocity cap of the collider
  projection (`BurstContact.SolvePenetration` clamps only the depth beyond
  `maxDepenetration * stepTime`: 10 m/s x 1/30 s = 0.333 m/step);
- `-vcCollisionMargin <m>` (default 0.02 = Obi's default) — sets
  `solver.parameters.collisionMargin`, the contact-generation band around each simplex
  (broadphase box expansion and narrowphase contact distance).

The six solver values are reported per skirt-cloth run (since collision-coverage sweep): `maxDepenetration`,
`collisionMargin`, `colliderCCD`, `particleCCD`, `surfaceCollisionIterations`,
`surfaceCollisionTolerance`. The rig now sets the first two explicitly from the options, so
the report records the value that ran; the other four stay at Obi's defaults (1, 0, 8,
0.005 m). The harness log prints `skirt cloth depenetration: max depenetration <x> m/s,
collision margin <y> m`.

Sweep matrix (coarse runs; body = actual body-mesh inside samples, proxy = mesh-surface samples
inside a body capsule; the config is `maxDepenetration` / `collisionMargin`; a body cell is
total (free / pinned), then > 1 cm / > 2 cm, then the worst depth @ frame (winding); a proxy
cell is total / > 1 cm / worst; `arm run` is the hand/forearm surface-overlap longest run):

| Config | walk body (free / pinned) | walk body > 1 cm / > 2 cm | walk body worst (frame) | walk proxy / > 1 cm / worst | stretch | solve ms | arm run |
| --- | ---: | ---: | --- | ---: | ---: | ---: | ---: |
| base (10 / 0.02) | 734 (0 / 734) | 0 / 0 | 0.0056 m @ 7 (1.19) | 245 / 0 / 0.0100 m | 1.57 | 37.0 | 0 |
| repeat (10 / 0.02) | 734 (0 / 734) | 0 / 0 | 0.0056 m @ 7 (1.19) | 245 / 0 / 0.0100 m | 1.57 | 37.4 | 0 |
| 10 / 0.01 | 737 (0 / 737) | 0 / 0 | 0.0058 m @ 81 (1.20) | 660 / 196 / 0.0201 m | 1.57 | 34.5 | 0 |
| 1 / 0.02 | 743 (0 / 743) | 0 / 0 | 0.0057 m @ 81 (1.20) | 222 / 4 / 0.0106 m | 1.57 | 37.1 | 0 |
| 1 / 0.01 | 733 (0 / 733) | 0 / 0 | 0.0057 m @ 81 (1.19) | 648 / 161 / 0.0207 m | 1.57 | 34.5 | 0 |
| 0.1 / 0.02 | 748 (0 / 748) | 0 / 0 | 0.0053 m @ 81 (1.19) | 246 / 15 / 0.0117 m | 1.57 | 36.9 | 0 |
| 0.1 / 0.01 | 768 (0 / 768) | 0 / 0 | 0.0058 m @ 81 (1.20) | 695 / 180 / 0.0203 m | 1.57 | 34.7 | 0 |

| Config | moving_chair body (free / pinned) | moving_chair body > 1 cm / > 2 cm | moving_chair body worst (winding) | moving_chair proxy / > 1 cm / worst | stretch | solve ms | arm run |
| --- | ---: | ---: | --- | ---: | ---: | ---: | ---: |
| base (10 / 0.02) | 8,663 (2,356 / 6,307) | 2,552 / 682 | 0.0350 m @ 265 (0.49) | 1,045 / 52 / 0.0145 m | 5.92 | 41.3 | 19 |
| repeat (10 / 0.02) | 8,663 (2,356 / 6,307) | 2,552 / 682 | 0.0350 m @ 265 (0.49) | 1,045 / 52 / 0.0145 m | 5.92 | 40.9 | 19 |
| 10 / 0.01 | 8,671 (2,348 / 6,323) | 2,613 / 629 | 0.0333 m @ 265 (0.50) | 1,404 / 48 / 0.0146 m | 5.81 | 37.5 | 19 |
| 1 / 0.02 | 8,775 (2,450 / 6,325) | 2,482 / 644 | 0.0344 m @ 265 (0.49) | 1,033 / 33 / 0.0129 m | 5.78 | 40.6 | 19 |
| 1 / 0.01 | 8,566 (2,271 / 6,295) | 2,623 / 635 | 0.0345 m @ 265 (0.49) | 1,478 / 58 / 0.0138 m | 5.95 | 37.4 | 19 |
| 0.1 / 0.02 | 8,622 (2,476 / 6,146) | 2,224 / 513 | 0.0319 m @ 109 (0.46) | 4,347 / 717 / 0.0229 m | 1.85 | 40.6 | 18 |
| 0.1 / 0.01 | 8,591 (2,609 / 5,982) | 2,363 / 576 | 0.0317 m @ 109 (0.46) | 4,705 / 756 / 0.0229 m | 1.85 | 37.8 | 18 |

| Config | parkour body (free / pinned) | parkour body > 1 cm / > 2 cm | parkour body worst (winding) | parkour proxy / > 1 cm / worst | stretch | solve ms | arm run |
| --- | ---: | ---: | --- | ---: | ---: | ---: | ---: |
| base (10 / 0.02) | 56,595 (30,519 / 26,076) | 24,693 / 5,164 | 0.0631 m @ 312 (1.89) | 1,906 / 555 / 0.0370 m | 14.17 | 39.1 | 29 |
| repeat (10 / 0.02) | 56,595 (30,519 / 26,076) | 24,693 / 5,164 | 0.0631 m @ 312 (1.89) | 1,906 / 555 / 0.0370 m | 14.17 | 39.1 | 29 |
| 10 / 0.01 | 54,966 (29,577 / 25,389) | 22,809 / 4,749 | 0.0628 m @ 312 (1.89) | 5,236 / 1,444 / 0.0473 m | 15.79 | 35.9 | 41 |
| 1 / 0.02 | 56,726 (30,122 / 26,604) | 23,689 / 4,803 | 0.0689 m @ 319 (1.62) | 2,309 / 739 / 0.0525 m | 12.14 | 38.9 | 40 |
| 1 / 0.01 | 56,913 (29,629 / 27,284) | 23,311 / 4,604 | 0.0732 m @ 319 (1.62) | 5,298 / 1,563 / 0.0595 m | 12.51 | 35.9 | 33 |
| 0.1 / 0.02 | 85,390 (53,807 / 31,583) | 40,818 / 10,625 | 0.0634 m @ 315 (1.89) | 6,960 / 3,008 / 0.0563 m | 3.03 | 39.1 | 17 |
| 0.1 / 0.01 | 91,523 (57,564 / 33,959) | 44,646 / 13,009 | 0.0692 m @ 322 (1.63) | 13,637 / 6,074 / 0.0743 m | 3.28 | 35.6 | 16 |

| Config | pose_puppet body (free / pinned) | pose_puppet body > 1 cm / > 2 cm | pose_puppet body worst (winding) | pose_puppet proxy / > 1 cm / worst | drape lap / floor | stretch | solve ms |
| --- | ---: | ---: | --- | ---: | ---: | ---: | ---: |
| base (10 / 0.02) | 449,968 (365,951 / 84,017) | 221,802 / 43,716 | 0.0456 m @ 110 (1.70) | 0 / 0 / 0 | 37.19 / 59.67 % | 7.63 | 47.2 |
| repeat (10 / 0.02) | 449,968 (365,951 / 84,017) | 221,802 / 43,716 | 0.0456 m @ 110 (1.70) | 0 / 0 / 0 | 37.19 / 59.67 % | 7.63 | 47.1 |
| 10 / 0.01 | 457,976 (373,340 / 84,636) | 226,769 / 44,876 | 0.0453 m @ 110 (1.70) | 27 / 0 / 0.0031 m | 37.23 / 60.02 % | 3.48 | 42.7 |
| 1 / 0.02 | 447,122 (363,950 / 83,172) | 219,522 / 42,836 | 0.0452 m @ 111 (1.70) | 0 / 0 / 0 | 37.68 / 59.90 % | 3.64 | 47.2 |
| 1 / 0.01 | 455,367 (371,448 / 83,919) | 227,446 / 44,954 | 0.0452 m @ 107 (1.70) | 26 / 0 / 0.0028 m | 37.02 / 60.05 % | 3.65 | 43.0 |
| 0.1 / 0.02 | 423,230 (344,786 / 78,444) | 213,083 / 41,943 | 0.0452 m @ 111 (1.70) | 1,575 / 0 / 0.0098 m | 36.68 / 60.07 % | 1.61 | 47.3 |
| 0.1 / 0.01 | 421,972 (343,303 / 78,669) | 213,375 / 42,455 | 0.0454 m @ 111 (1.70) | 1,800 / 0 / 0.0098 m | 35.78 / 60.08 % | 1.60 | 42.8 |

`pose_puppet` has no arm capsule overlap (`arm run` 0) in any config, nor does `walk`.

**Deterministic repeat.** The base configuration was run twice per clip. Every report field is
identical between the two runs on all four clips (a sorted JSON diff of the whole report after
deleting the wall-clock solve timings is empty); only the solve timings differ, as expected from
wall-clock measurement: solve mean 37.0 / 37.4 (walk), 41.3 / 40.9 (moving_chair), 39.1 / 39.1
(parkour), 47.2 / 47.1 ms (pose_puppet); solve max 42.2 / 45.7, 53.1 / 59.1, 53.8 / 51.8,
61.2 / 59.7 ms.

**Decision: no change accepted; the rig keeps maxDepenetration 10 m/s and collisionMargin
0.02 m.** The sweep is **not inert** — every candidate changes measurable numbers on every
clip (the base-vs-repeat identity above rules out run-to-run noise as the source):

- **Collision margin 0.01 m shrinks the contact band.** Fewer contacts are generated:
  `colliderContacts` 1,118 → 919 / 920 (walk, the two 0.01 configs at 10 / 1 m/s), 3,496 →
  2,960 / 2,973 (moving_chair), 1,330 → 1,111 / 1,056 (parkour), 844 → 647 / 648
  (pose_puppet). The skirt then sinks deeper into the capsules: walk worst proxy 0.0100 →
  0.0201 / 0.0207 m with 196 / 161 samples deeper than 1 cm (baseline 0); parkour proxy 1,906 /
  555 → 5,236 / 1,444 and 5,298 / 1,563 with worst 0.0370 → 0.0473 / 0.0595 m; moving_chair
  proxy 1,045 → 1,404 / 1,478; pose_puppet body-mesh 449,968 → 457,976 / 455,367. The parkour
  arm-end surface run rises 29 → 41 / 33 frames and its stretch 14.17 → 15.79 / 12.51. It
  fails the 1 cm worst mesh-surface bar on walk and the proxy guards on parkour, moving_chair
  and pose_puppet.
- **maxDepenetration 1 m/s (0.0333 m/step cap) binds where a contact is deeper than 33 mm.**
  Measured-frame particle clearances bottom out at 0.0383 m on parkour (about 0.040 m in the
  narrowphase, `worstOverlapClearanceM` -0.0383) and 0.0563 m in the pose_puppet obstacle
  contact, so parkour and pose_puppet change directly; walk (0.016 m deepest) and moving_chair
  (0.020 m deepest) have no measured contact deeper than the cap, yet their results also
  differ from the base run — from the 60-step warm-up, which starts from the rigid-skinned
  first-frame skirt (the rig's warm-up note records up to 0.21 m of rest-pose mismatch on the
  walk hem); the rendered frame 0 changes (`characterPixelsFrame0` 110,403 → 110,397 on walk),
  so the settled state differs from the start of the clip. Result: walk body-mesh 734 → 743
  and worst proxy 0.0100 → 0.0106 m (over the 1 cm bar) with 4 samples deeper than 1 cm;
  parkour body-mesh 56,595 → 56,726, worst body 0.0631 → 0.0689 m @ 319, worst proxy 0.0370 →
  0.0525 m, proxy 1,906 / 555 → 2,309 / 739, arm surface run 29 → 40; moving_chair body-mesh
  8,663 → 8,775 (its proxy improves: 1,045 / 52 / 0.0145 → 1,033 / 33 / 0.0129 m);
  pose_puppet improves (449,968 → 447,122, drape lap 37.68 %, stretch 7.63 → 3.64). The walk
  and parkour regressions reject it.

- **maxDepenetration 0.1 m/s (0.0033 m/step cap) binds on essentially every contact.**
  parkour body-mesh 56,595 → 85,390 (+51 %) with > 1 cm 24,693 → 40,818, proxy 1,906 / 555 →
  6,960 / 3,008 and worst proxy 0.0370 → 0.0563 m; moving_chair proxy 1,045 / 52 → 4,347 / 717
  with worst 0.0145 → 0.0229 m; walk worst proxy 0.0100 → 0.0117 m (> 1 cm) with 15 deeper
  than 1 cm and body 734 → 748; pose_puppet proxy 0 → 1,575 samples and drape lap 37.19 →
  36.68 %. Stretch falls everywhere (parkour 14.17 → 3.03, moving_chair 5.92 → 1.85,
  pose_puppet 7.63 → 1.61): the slower depenetration leaves the cloth softer and less
  stretched, at much deeper penetration.
- **Combined configs** (1 / 0.01 and 0.1 / 0.01) fail worse than either change alone: walk
  worst proxy 0.0203 / 0.0207 m, parkour proxy 5,298 / 13,637 (6,074 deeper than 1 cm),
  pose_puppet drape lap 35.78 %.

**No new failure, no non-finite sample, solve inside the bar.** All 28 runs have
`nonFiniteParticleSamples` 0 and the same failure list as the baseline (two render-stride
entries on walk / moving_chair / pose_puppet, those plus the parkour prop frame-margin entry on
parkour); the arm-end per-substep move and its ratio to the minimum rest edge are identical in
every config (0.0039 / 0.0034 / 0.0054 / 0.0028 m; 0.37 / 0.32 / 0.51 / 0.27 x the minimum rest
edge on walk / moving_chair / parkour / pose_puppet); mean solve is 34.5-47.3 ms in every run
against the 50 ms bar. Parkour `armSweepCrossings` moves 58 → 52 / 25 / 36 / 27 / 11 across
(10/0.01, 1/0.02, 1/0.01, 0.1/0.02, 0.1/0.01).

**The base runs reproduce the surface-collision sweep baseline exactly** on all four clips: walk 734 body-mesh
/ 0.0056 m @ 7 / 245 proxy / 0 deeper than 1 cm; moving_chair 8,663 / 0.0350 m @ 265 (0.49) /
2,552 / 682 / 1,045 / 52 / 0.0145 m; parkour 56,595 / 0.0631 m @ 312 (1.89) / 24,693 / 5,164 /
1,906 / 555 / 0.0370 m; pose_puppet 449,968 / 0.0456 m @ 110 (1.70) / 221,802 / 43,716 /
proxy 0 / drape 37.19 % / 59.67 %. Setting `parameters.maxDepenetration` and
`parameters.collisionMargin` explicitly to 10 and 0.02 therefore leaves the rig unchanged.

**No refresh of the eight clips.** Because the defaults are kept and their values did not
change, the committed seven sequence reports and eight debug images are unchanged; those
reports already carry the six solver values (`maxDepenetration` 10, `collisionMargin` 0.02,
`colliderCCD` 1, `particleCCD` 0, `surfaceCollisionIterations` 8,
`surfaceCollisionTolerance` 0.005). The sweep used the four demo clips only; the eight-clip
full render was not repeated.

**Left for a later round.** Experiments 5 and 6 of the research notes remain open (experiment
5, collision iterations / contact passes with surface collisions on, is moot while surface
collisions stay off; experiment 6, a body-mesh collider or per-bone distance field, is
exploratory).

## Character collision profile prototype sweep

A per-character, bone-local collision profile of closed primitives (capsules and oriented
boxes, optional convex hulls) was fitted from each character's rest-pose body mesh, generated
by `tools/collision-profile` into `fixtures/<character>/<character>.collision-profile.json`,
and loaded into the local Obi rig through `-vcCollisionProfile <path> -vcCollisionProfilePrimitives
<selection>` (default off; the eleven-capsule production configuration is unchanged). The
schema, the three-character fitting report (`docs/validation/collision-profile/fitting-report.json`,
humanis-default torso 585/826 effective, pelvis 223/363; Seed-san 13 primitives; Sakurada 14),
the fitting validation against the rig's own `limbMeshExtents` (all eleven bones agree to
0.001 m), and the full sweep matrix live in
[`collision-profile.md`](collision-profile.md).

The pelvis/torso profile primitives were swept on humanis-default (`-vcEvery 1000`, the depenetration/margin sweep
setup) on `parkour` and `pose_puppet`: configs `pelvis` (hips_box + lateral pair), `hips_box`,
`lateral` and `torso` (spine_box + chest_box + upper_chest_box). Base runs reproduce this
round's baseline exactly (`parkour` 56,595 body / 1,906 proxy / 555 > 1 cm / 0.0631 m @ 312 /
29 arm frames / 14.17× stretch; `pose_puppet` 449,968 / 37.19 % / 59.67 % / 0.0456 m @ 110).
Every profile run keeps the sync proof clean (profile primitives: 0 stale reads, max
|collider − bone| 0 m transform, 2.4e-7 m bounds/Obi AABB; combined sync max 3.0e-8 m) and
no non-finite sample; the only report failures are the two coarse render-stride entries.

| Clip | Config | body-mesh | > 1 cm / > 2 cm | worst @ frame | proxy / > 1 cm (free) | drape lap / floor | stretch | solve ms | arm run |
| --- | --- | ---: | ---: | --- | ---: | ---: | ---: | ---: | ---: |
| parkour | base | 56,595 | 24,693 / 5,164 | 0.0631 m @ 312 | 1,906 / 555 (184) | - | 14.17 | 39.1 | 29 |
| parkour | pelvis | 41,236 | 18,611 / 6,414 | 0.0628 m @ 310 | 1,898 / 507 (224) | - | 13.64 | 39.1 | 31 |
| parkour | hips_box | 56,365 | 24,417 / 5,406 | 0.0627 m @ 313 | 2,000 / 686 (326) | - | 14.08 | 39.3 | 42 |
| parkour | lateral | 44,590 | 19,685 / 6,221 | 0.0630 m @ 309 | 3,886 / 1,368 (706) | - | 14.36 | 39.5 | 42 |
| parkour | torso | 47,161 | 19,329 / 4,421 | 0.0711 m @ 319 | 3,179 / 1,026 (727) | - | 14.42 | 39.2 | 16 |
| pose_puppet | base | 449,968 | 221,802 / 43,716 | 0.0456 m @ 110 | 0 / 0 (0) | 37.19 / 59.67 % | 7.63 | 48.0 | 0 |
| pose_puppet | pelvis | 312,682 | 148,635 / 19,751 | 0.0390 m @ 113 | 0 / 0 (0) | 45.96 / 56.13 % | 8.10 | 51.7 | 0 |
| pose_puppet | hips_box | 405,067 | 204,278 / 32,076 | 0.0452 m @ 111 | 88 / 0 (0) | 46.74 / 57.14 % | 8.05 | 50.5 | 0 |
| pose_puppet | lateral | 331,438 | 161,447 / 20,665 | 0.0383 m @ 45 | 0 / 0 (0) | 38.95 / 57.74 % | 6.35 | 49.2 | 0 |
| pose_puppet | torso | 410,459 | 211,016 / 42,856 | 0.0455 m @ 112 | 693 / 0 (0) | 35.92 / 59.81 % | 6.24 | 48.2 | 0 |

**Decision: no change accepted; the rig keeps its eleven capsules and `-vcCollisionProfile
off`.** Every candidate fails a stated guard: the pelvis variants drop the pose_puppet floor
drape fraction (59.67 → 56.13 / 57.14 / 57.74 %) and raise parkour proxy deeper than 1 cm
(hips_box 686, lateral 1,368), free deeper-than-1 cm (184 → 224 / 326 / 706), > 2 cm body
samples (5,164 → 6,414 / 5,406 / 6,221) and the arm-end run (29 → 31 / 42 / 42); pelvis and
hips_box also exceed the 50 ms solve bar on pose_puppet (51.7 / 50.5 ms). The torso boxes lower
parkour total body-mesh (47,161) and the arm run (16) but raise proxy deeper than 1 cm
555 → 1,026 (free 184 → 727), raise the worst parkour body depth to 0.0711 m @ 319, and drop
pose_puppet lap drape 37.19 → 35.92 %. Geometric cause: the pelvis boxes overlap the existing
hips capsule deeply (min effective gap −0.165 m; 411/411 parkour frames, 229/229 pose_puppet
frames), so the pelvis volume grows and lifts the skirt onto the lap/off the floor; the torso
boxes avoid the blouse as a fitting target (122 / 231 non-skin vertices inside chest_box /
upper_chest_box versus 360 for the rejected uniform torso capsule) yet still push cloth out of
the torso skin into the open blouse bowl winding band (worst pose_puppet samples move from
winding 1.70 to 0.45-0.50 for the pelvis variants; parkour chest_box holds 945 samples
> 1 cm, worst 0.0565 m @ 315). No threshold was relaxed.

The four validation-scenario scenarios were re-run with the profile off (`-vcEvery 1000`):
`arms_crossing` 198, `hand_on_thigh` 172, `sit_on_floor` 1,377, `stand_up` 1,972 body-mesh
samples, all at the committed baseline (physics failures 0). On `hand_on_thigh` the pelvis
profile gives 174 samples (worst 0.00630 m @ 12, stretch 1.577×) and the torso profile leaves it
at 172 with identical physics (the two `hand_on_thigh` before/after debug stills from that run
were later removed in demo media rebuild). Tests: 435 passing (11 new collision-profile tests).
Compile checks: Unity batchmode without Obi (`csc.rsp` hidden) and with `OBI_PRESENT` both
compiled with no `error CS`; no Obi file committed. Production integration recommendation:
keep the default off; revisit only after the body-mesh metric separates the blouse-bowl
winding band and a primitive can be placed without overlapping the existing capsules.

## Body-mesh layer split and collision-profile re-test

The body-mesh metric (`bodyMeshSurface*`) is now split by layer: the `Body`
renderer's four sub-meshes are classified by material name - a material name containing `SKIN`
is the **skin layer** (`F00_002_02_Body_00_SKIN`, 7,732 triangles, 4,648 vertices), every other
sub-mesh of the same renderer is the **clothing layer** (the blouse top
`F00_002_01_Tops_01_CLOTH`, 1,902 triangles after the skirt cut, 1,251 vertices; the shoes
`F00_002_01_Shoes_01_CLOTH`, 760 / 524; the hair back `F00_000_HairBack_00_HAIR`, 380 / 219:
3,042 triangles, 1,879 vertices) - and the collision-profile prototype collision-profile candidates are re-tested
against the skin-only numbers. **Decision: no candidate passes every guard; the production
eleven capsules and the `-vcCollisionProfile off` default are unchanged, no threshold was
relaxed, and the committed reports and debug images are untouched.**

The skin triangles are stored first in the metric's triangle list, so the whole-mesh 24-ray
vote is the exact sum of the two layer votes and the whole-mesh winding the sum of the two layer
windings: every existing `bodyMeshSurface*` number is unchanged. A sample is inside a layer
when that layer's own vote is above 0.5; its layer depth is the distance to the nearest triangle
of the same layer, and the exact winding of the layer alone is recorded at the layer's worst
sample of each frame. New report fields: `bodyMeshSkinSurface*` and `bodyMeshClothSurface*`
mirror the whole-body set (`Triangles`, `Vertices`, `Materials`, `InsideSamples`,
`InsidePinned/FreeSamples`, `InsideSamplesDeeperThan1cm` with the pinned / free split,
`InsideSamplesDeeperThan2cm`, `InsideFrames`, `InsideFirst/LastFrame`,
`WorstDepthM/Frame/Sample/Pinned`, `WorstFreeDepthM/Frame/Sample`,
`WorstPinnedDepthM/Frame/Sample`, `WorstWinding/WorstWindingFrame`); `bodyMeshLayerMethod`;
`bodyMeshSurfaceInsideBothLayersSamples` and `bodyMeshSurfaceInsideNeitherLayerSamples`; and each
`bodyMeshSurfaceFrames` entry gains `skinSamples`, `skinPinnedSamples`, `skinFreeSamples`,
`skinMaxDepthM`, `skinWorstSample`, `skinWorstWinding` and the same `cloth*` fields. The counts
account as `whole = skin + clothing - both + neither - layerOnly` (`layerOnly` 0-39 samples per
run: a single layer vote above 0.5 with the other layer's vote negative).

Validation on the known cases (rest pose, humanis-default):

- the open hem sample 0.118 m below the lowest hem vertex reads whole winding 0.121 (the
  recorded 0.13), skin 0.001 and clothing 0.119; the 24-ray vote calls it outside on both
  layers (whole 0.042, skin 0.000) - the signed nearest-surface false positive is gone and the
  residue is entirely the blouse;
- in-skin probes (hips 1.662, thigh 1.251, chest + 5 cm 1.927, spine + 5 cm 1.841, upperChest
  1.951) read skin winding 1.000-1.002 and skin vote 1.000 (inside), agreeing with the whole
  vote; the outside probes (hips + 0.5 m right -0.005, hips - 0.2 m front -0.125) are outside
  on both;
- over the 9,900-point rest skirt lattice the exact whole winding is -0.327 ... 0.696 (26
  points above 0.5, none above 0.75) and the 24-ray vote counts 0 inside on the whole mesh and
  on each layer.

The eight base clips (coarse runs, profile off; skin/clothing next to the unchanged whole
number):

| Clip | Whole | Skin | Skin > 1 cm / > 2 cm | Skin worst @ frame (winding) | Clothing | Clothing > 1 cm | Clothing worst @ frame (winding) |
| --- | ---: | ---: | ---: | --- | ---: | ---: | --- |
| walk | 734 | 734 | 0 / 0 | 0.0056 m @ 7 (1.0001) | 0 | 0 | - |
| pose_puppet | 449,968 | 137,814 | 60,802 / 23,060 | 0.0456 m @ 110 (1.0011) | 433,396 | 365,843 | 0.0940 m @ 134 (0.4780) |
| moving_chair | 8,663 | 3,229 | 0 / 0 | 0.0096 m @ 114 (1.0024) | 5,432 | 2,552 | 0.0488 m @ 250 (0.4269) |
| parkour | 56,595 | 26,071 | 11,436 / 3,035 | 0.0631 m @ 312 (0.9996) | 50,730 | 41,148 | 0.1008 m @ 320 (0.5027) |
| arms_crossing | 198 | 198 | 0 / 0 | 0.0050 m @ 55 (1.0007) | 0 | 0 | - |
| hand_on_thigh | 172 | 172 | 0 / 0 | 0.0051 m @ 58 (1.0012) | 0 | 0 | - |
| sit_on_floor | 1,377 | 17 | 0 / 0 | 0.0047 m @ 0 (1.0007) | 1,360 | 5 | 0.0426 m @ 0 (0.4348) |
| stand_up | 1,972 | 7 | 0 / 0 | 0.0012 m @ 0 (1.0128) | 1,972 | 67 | 0.0379 m @ 57 (0.4365) |

Where the old whole-body samples were in the skin the skin layer reproduces them exactly (walk,
arms_crossing, hand_on_thigh, with the same worst depths); where the old count was the blouse
bowl the skin count collapses (moving_chair 8,663 -> 3,229 skin / 5,432 clothing, sit_on_floor
1,377 -> 17 / 1,360, stand_up 1,972 -> 7 / 1,972).

Re-test of the collision-profile prototype candidates (`parkour`, `pose_puppet`; `-vcEvery 1000`, the depenetration/margin sweep
setup; configs `base`, `pelvis`, `hips_box`, `lateral`, `torso`): the whole-body numbers
reproduce collision-profile prototype exactly (one `pose_puppet` `torso` run differed by 26 samples out of 410,459
and reproduced on a repeat, a run-to-run cloth-solver difference in frames 194-208). On the skin
layer the parkour base reads 26,071 / 11,436 / 3,035 / 0.0631 m @ 312 and pose_puppet 137,814 /
60,802 / 23,060 / 0.0456 m @ 110. Two collision-profile prototype body-mesh verdicts change: the torso boxes' and
`hips_box`' parkour skin numbers are at or below the base (`hips_box` passes the skin guard on
both clips; its previously failing whole-mesh > 2 cm 5,164 -> 5,406 was blouse bowl). But every
candidate still fails other guards - `pelvis` and `lateral` parkour free > 1 cm, arm run and
skin > 2 cm; `hips_box` parkour proxy > 1 cm 686, free 326, arm run 42, pose_puppet drape floor
57.14 % and solve 50.2 ms; `torso` parkour proxy 1,026, free 727, sweep crossings 70, skin worst
depth 0.0711 m and pose_puppet drape lap 35.92 % - so the baseline stays. Full matrix, guard
values and the layer-split definition: [`collision-profile.md`](collision-profile.md), section
"Layer-split body-mesh metric and candidate re-test".

## Skin penetration spatial and temporal diagnostics

The spatial and temporal distribution of the skin-layer penetration under the production
configuration - anatomical regions, per-frame spans, existing-capsule coverage (missing
coverage vs solver-limited), skinning and near-joint evidence, and a prioritised list of
collision-geometry candidates - is in [`penetration-diagnostics.md`](penetration-diagnostics.md).
It is produced read-only by `-vcPenetrationDiagnostics on` with the `-vcDiagnosticFrames`
overlay frames; the per-frame machine-readable data is under `penetration-diagnostics/` (the
eight penetration overlay PNGs originally committed in `unity-visual/` were removed in demo media rebuild).
The production eleven capsules
and `-vcCollisionProfile off` are unchanged.

## Targeted capsule refinements from the skin-penetration diagnostics

The read-only diagnosis of [`penetration-diagnostics.md`](penetration-diagnostics.md) named three
capsule candidates; targeted-capsule re-tested them with two new local-rig sweep switches and no change to
the production configuration:

- `-vcLowerLegRadius <m>` - overrides the radius of both lower-leg capsules (default 0.050 m);
- `-vcHandCapsuleExtension <m>` - moves the tail of both hand capsules this far past their current
  end (the middle-finger proximal bone, or the fallback length along the forearm); the hand-capsule
  overlap probe follows it; default 0 keeps the current end;
- `-vcHipsRadius <m>` (present since collision-coverage sweep, default 0.095 m).

Sweep (the layer-split base setup: `-vcCharacter humanis-default -vcEvery 1000 -vcSkirtCloth obi
-vcSpringGravity 0.3 -job-worker-count 1 -vcClothSelfCollisions off`; one clip frame in 1000
rendered, every clip frame solved): lower-leg radius {0.055, 0.065, 0.075, 0.085} on parkour and
moving_chair; hand extension {0.010, 0.020} m on moving_chair and parkour; hips radius {0.100,
0.105} on pose_puppet, parkour and walk; plus the four scenario clips (arms_crossing, hand_on_thigh,
sit_on_floor, stand_up) for every candidate cell. 58 runs: 8 base runs and 50 candidate runs, the
reports under `artifacts/unity-visual-t1290/sweep/` (local, not committed).

Base reproduction: the four base runs repeat the layer-split/spatial skin-penetration diagnostic numbers exactly - walk 734 /
0.0056 m @ 7 / proxy 245, moving_chair 3,229 / 8,663 / proxy 1,045 (52 > 1 cm, 43 free > 1 cm, arm
run 19), parkour 26,071 / 11,436 / 3,035 / 0.0631 m @ 312 / 56,595 / proxy > 1 cm 555 / free 184 /
arm run 29 / 58 crossings / 3 failures, pose_puppet 137,814 / 60,802 / 23,060 / 0.0456 m @ 110 /
449,968 / drape lap 37.19 % / floor 59.67 %; the four scenario bases repeat 198 / 172 / 1,377
(skin 17) / 1,972 (skin 7). A field-by-field comparison of every report leaf against the layer-split
reports (except the solve clock) leaves one difference, the `bodyMeshLayerMethod` text extended in
spatial skin-penetration diagnostic.

Two runs of the first pass were repeated on a quiet host: while a whole-disk virus scan held the
host, the mean solve time of moving_chair base (55.4 ms) and of the hand_on_thigh he020 cell
(51.1 ms) rose above the 50 ms bar; the repeats read 39.1 and 33.6 ms and agree with the first pass
on every other field.

Guards (every cell against the base run of the same clip; no threshold relaxed): skin-layer inside
samples, > 1 cm, > 2 cm and worst depth must not rise; the whole-body count must not rise; proxy
> 1 cm (base 0 / 52 / 555 / 0 on pose_puppet / moving_chair / parkour / walk) must not rise; free
> 1 cm (184 parkour) and the arm run (19 moving_chair, 29 parkour) must not rise; stretch <= 20x;
solve <= 50 ms/frame; pose_puppet drape lap 37.19 % and floor 59.67 % must not fall; the parkour
sweep crossings (58) must not rise; the failures must be unchanged; and the four scenario clips
must not rise on the same numbers. In the coarse runs the two stride failures (one rendered frame,
no frame-to-frame change) plus the parkour prop-margin failure give 2 / 2 / 3 / 2 for walk /
moving_chair / parkour / pose_puppet, identical in every cell; the committed all-frames runs report
0 / 2 / 15 / 3.

Guard matrix. Skin columns are the skin-layer inside samples and the > 1 cm / > 2 cm split; worst is
the skin-layer worst depth and its frame; whole is the whole-body count; proxy / free are the body
mesh-surface samples deeper than 1 cm (all / free); drape is the pose_puppet lap / floor contact
fraction (the other clips have no lying frames); sweep is the arm-sweep crossing count; failures is
the report's failure count.

| Clip | Config | Skin inside | Skin > 1 cm | Skin > 2 cm | Skin worst @ frame | Whole | Proxy > 1 cm | Free > 1 cm | Arm run | Stretch | Solve ms | Drape lap / floor % | Sweep crossings | Failures | Verdict |
| --- | --- | ---: | ---: | ---: | --- | ---: | ---: | ---: | ---: | ---: | ---: | --- | ---: | ---: | --- |
| parkour | base | 26,071 | 11,436 | 3,035 | 0.0631 @ 312 | 56,595 | 555 | 184 | 29 | 14.17 | 43.4 | 0.00 / 0.00 | 58 | 3 | baseline |
| parkour | ll055 | 26,383 | 11,556 | 3,140 | 0.0620 @ 312 | 56,987 | 993 | 554 | 43 | 14.82 | 37.3 | 0.00 / 0.00 | 33 | 3 | rejected: skin 26,383 > 26,071; >1cm 11,556 > 11,436; >2cm 3,140 > 3,035; whole 56,987 > 56,595; proxy>1cm 993 > 555; free>1cm 554 > 184; armrun 43 > 29 |
| parkour | ll065 | 26,563 | 12,021 | 3,438 | 0.0630 @ 313 | 57,238 | 531 | 154 | 33 | 16.09 | 37.7 | 0.00 / 0.00 | 62 | 3 | rejected: skin 26,563 > 26,071; >1cm 12,021 > 11,436; >2cm 3,438 > 3,035; whole 57,238 > 56,595; armrun 33 > 29; sweep 62 > 58 |
| parkour | ll075 | 24,453 | 11,257 | 3,025 | 0.0622 @ 313 | 55,639 | 450 | 96 | 28 | 13.15 | 37.9 | 0.00 / 0.00 | 44 | 3 | pass |
| parkour | ll085 | 24,728 | 11,143 | 3,147 | 0.0630 @ 312 | 55,879 | 579 | 210 | 28 | 14.24 | 38.4 | 0.00 / 0.00 | 37 | 3 | rejected: >2cm 3,147 > 3,035; proxy>1cm 579 > 555; free>1cm 210 > 184 |
| parkour | he010 | 25,311 | 11,284 | 3,014 | 0.0630 @ 311 | 52,651 | 717 | 264 | 23 | 15.74 | 37.0 | 0.00 / 0.00 | 25 | 3 | rejected: proxy>1cm 717 > 555; free>1cm 264 > 184 |
| parkour | he020 | 26,066 | 12,783 | 3,288 | 0.0624 @ 310 | 53,486 | 773 | 278 | 27 | 13.57 | 37.8 | 0.00 / 0.00 | 32 | 3 | rejected: >1cm 12,783 > 11,436; >2cm 3,288 > 3,035; proxy>1cm 773 > 555; free>1cm 278 > 184 |
| parkour | hips100 | 23,585 | 8,028 | 2,312 | 0.0634 @ 313 | 55,745 | 523 | 125 | 31 | 13.40 | 37.1 | 0.00 / 0.00 | 48 | 3 | rejected: armrun 31 > 29; worst 0.0634 > 0.0631 |
| parkour | hips105 | 21,609 | 6,389 | 2,149 | 0.0642 @ 312 | 60,017 | 671 | 111 | 42 | 13.69 | 37.1 | 0.00 / 0.00 | 43 | 3 | rejected: whole 60,017 > 56,595; proxy>1cm 671 > 555; armrun 42 > 29; worst 0.0642 > 0.0631 |
| moving_chair | base | 3,229 | 0 | 0 | 0.0096 @ 114 | 8,663 | 52 | 43 | 19 | 5.92 | 39.1 | 0.00 / 0.00 | 0 | 2 | baseline |
| moving_chair | ll055 | 3,255 | 0 | 0 | 0.0089 @ 118 | 8,701 | 28 | 22 | 19 | 6.05 | 39.4 | 0.00 / 0.00 | 0 | 2 | rejected: skin 3,255 > 3,229; whole 8,701 > 8,663 |
| moving_chair | ll065 | 3,261 | 0 | 0 | 0.0094 @ 118 | 8,697 | 27 | 21 | 19 | 5.80 | 40.0 | 0.00 / 0.00 | 0 | 2 | rejected: skin 3,261 > 3,229; whole 8,697 > 8,663 |
| moving_chair | ll075 | 3,249 | 0 | 0 | 0.0087 @ 119 | 8,711 | 27 | 22 | 19 | 6.02 | 40.2 | 0.00 / 0.00 | 0 | 2 | rejected: skin 3,249 > 3,229; whole 8,711 > 8,663 |
| moving_chair | ll085 | 3,238 | 0 | 0 | 0.0097 @ 117 | 7,988 | 20 | 17 | 19 | 6.12 | 40.9 | 0.00 / 0.00 | 0 | 2 | rejected: skin 3,238 > 3,229; worst 0.0097 > 0.0096 |
| moving_chair | he010 | 2,649 | 0 | 0 | 0.0090 @ 202 | 9,187 | 65 | 45 | 20 | 5.78 | 39.2 | 0.00 / 0.00 | 0 | 2 | rejected: whole 9,187 > 8,663; proxy>1cm 65 > 52; free>1cm 45 > 43; armrun 20 > 19 |
| moving_chair | he020 | 1,934 | 0 | 0 | 0.0096 @ 116 | 11,872 | 111 | 69 | 24 | 6.35 | 39.3 | 0.00 / 0.00 | 0 | 2 | rejected: whole 11,872 > 8,663; proxy>1cm 111 > 52; free>1cm 69 > 43; armrun 24 > 19; worst 0.0096 > 0.0096 |
| pose_puppet | base | 137,814 | 60,802 | 23,060 | 0.0456 @ 110 | 449,968 | 0 | 0 | 0 | 7.63 | 45.8 | 37.19 / 59.67 | 0 | 2 | baseline |
| pose_puppet | hips100 | 118,899 | 49,886 | 19,129 | 0.0406 @ 109 | 436,417 | 0 | 0 | 0 | 6.18 | 45.6 | 37.51 / 59.20 | 0 | 2 | rejected: drape floor 59.20 < 59.67 |
| pose_puppet | hips105 | 102,846 | 39,460 | 12,707 | 0.0365 @ 112 | 412,803 | 0 | 0 | 0 | 4.62 | 45.6 | 38.87 / 58.61 | 0 | 2 | rejected: drape floor 58.61 < 59.67 |
| walk | base | 734 | 0 | 0 | 0.0056 @ 7 | 734 | 0 | 0 | 0 | 1.57 | 38.1 | 0.00 / 0.00 | 0 | 2 | baseline |
| walk | hips100 | 749 | 0 | 0 | 0.0062 @ 29 | 749 | 5 | 5 | 0 | 1.57 | 35.9 | 0.00 / 0.00 | 0 | 2 | rejected: skin 749 > 734; whole 749 > 734; proxy>1cm 5 > 0; free>1cm 5 > 0; worst 0.0062 > 0.0056 |
| walk | hips105 | 737 | 0 | 0 | 0.0059 @ 32 | 737 | 6 | 6 | 0 | 1.57 | 35.6 | 0.00 / 0.00 | 0 | 2 | rejected: skin 737 > 734; whole 737 > 734; proxy>1cm 6 > 0; free>1cm 6 > 0; worst 0.0059 > 0.0056 |
| arms_crossing | base | 198 | 0 | 0 | 0.0050 @ 55 | 198 | 0 | 0 | 0 | 1.52 | 34.1 | 0.00 / 0.00 | 0 | 2 | baseline |
| arms_crossing | ll055 | 198 | 0 | 0 | 0.0050 @ 55 | 198 | 0 | 0 | 0 | 1.52 | 32.8 | 0.00 / 0.00 | 0 | 2 | pass |
| arms_crossing | ll065 | 191 | 0 | 0 | 0.0047 @ 14 | 191 | 0 | 0 | 0 | 1.52 | 33.9 | 0.00 / 0.00 | 0 | 2 | pass |
| arms_crossing | ll075 | 199 | 0 | 0 | 0.0044 @ 14 | 199 | 0 | 0 | 0 | 1.52 | 33.8 | 0.00 / 0.00 | 0 | 2 | rejected: skin 199 > 198; whole 199 > 198 |
| arms_crossing | ll085 | 200 | 0 | 0 | 0.0047 @ 14 | 200 | 0 | 0 | 0 | 1.55 | 34.4 | 0.00 / 0.00 | 0 | 2 | rejected: skin 200 > 198; whole 200 > 198 |
| arms_crossing | he010 | 118 | 0 | 0 | 0.0051 @ 13 | 118 | 0 | 0 | 0 | 1.54 | 33.4 | 0.00 / 0.00 | 0 | 2 | rejected: worst 0.0051 > 0.0050 |
| arms_crossing | he020 | 36 | 0 | 0 | 0.0031 @ 14 | 36 | 0 | 0 | 0 | 1.54 | 33.4 | 0.00 / 0.00 | 0 | 2 | pass |
| arms_crossing | hips100 | 201 | 0 | 0 | 0.0048 @ 14 | 201 | 0 | 0 | 0 | 1.53 | 33.8 | 0.00 / 0.00 | 0 | 2 | rejected: skin 201 > 198; whole 201 > 198 |
| arms_crossing | hips105 | 192 | 0 | 0 | 0.0047 @ 14 | 192 | 0 | 0 | 0 | 1.53 | 33.6 | 0.00 / 0.00 | 0 | 2 | pass |
| hand_on_thigh | base | 172 | 0 | 0 | 0.0051 @ 58 | 172 | 0 | 0 | 0 | 1.51 | 33.4 | 0.00 / 0.00 | 0 | 2 | baseline |
| hand_on_thigh | ll055 | 172 | 0 | 0 | 0.0051 @ 58 | 172 | 0 | 0 | 0 | 1.51 | 34.5 | 0.00 / 0.00 | 0 | 2 | pass |
| hand_on_thigh | ll065 | 169 | 0 | 0 | 0.0051 @ 51 | 169 | 0 | 0 | 0 | 1.52 | 33.3 | 0.00 / 0.00 | 0 | 2 | pass |
| hand_on_thigh | ll075 | 182 | 0 | 0 | 0.0053 @ 58 | 182 | 0 | 0 | 0 | 1.52 | 33.5 | 0.00 / 0.00 | 0 | 2 | rejected: skin 182 > 172; whole 182 > 172; worst 0.0053 > 0.0051 |
| hand_on_thigh | ll085 | 175 | 0 | 0 | 0.0053 @ 60 | 175 | 0 | 0 | 0 | 1.55 | 33.6 | 0.00 / 0.00 | 0 | 2 | rejected: skin 175 > 172; whole 175 > 172; worst 0.0053 > 0.0051 |
| hand_on_thigh | he010 | 112 | 0 | 0 | 0.0051 @ 12 | 112 | 0 | 0 | 0 | 1.54 | 33.9 | 0.00 / 0.00 | 0 | 2 | pass |
| hand_on_thigh | he020 | 73 | 0 | 0 | 0.0039 @ 55 | 73 | 0 | 0 | 0 | 1.54 | 33.6 | 0.00 / 0.00 | 0 | 2 | pass |
| hand_on_thigh | hips100 | 175 | 0 | 0 | 0.0057 @ 58 | 175 | 0 | 0 | 0 | 1.53 | 33.4 | 0.00 / 0.00 | 0 | 2 | rejected: skin 175 > 172; whole 175 > 172; worst 0.0057 > 0.0051 |
| hand_on_thigh | hips105 | 170 | 0 | 0 | 0.0054 @ 60 | 170 | 0 | 0 | 0 | 1.53 | 33.6 | 0.00 / 0.00 | 0 | 2 | rejected: worst 0.0054 > 0.0051 |
| sit_on_floor | base | 17 | 0 | 0 | 0.0047 @ 0 | 1,377 | 0 | 0 | 0 | 1.42 | 39.8 | 0.00 / 0.00 | 0 | 2 | baseline |
| sit_on_floor | ll055 | 17 | 0 | 0 | 0.0046 @ 0 | 1,281 | 0 | 0 | 0 | 1.42 | 40.0 | 0.00 / 0.00 | 0 | 2 | pass |
| sit_on_floor | ll065 | 17 | 0 | 0 | 0.0047 @ 0 | 1,377 | 0 | 0 | 0 | 1.42 | 39.8 | 0.00 / 0.00 | 0 | 2 | pass |
| sit_on_floor | ll075 | 21 | 0 | 0 | 0.0047 @ 0 | 1,381 | 0 | 0 | 0 | 1.42 | 39.7 | 0.00 / 0.00 | 0 | 2 | rejected: skin 21 > 17; whole 1,381 > 1,377 |
| sit_on_floor | ll085 | 17 | 0 | 0 | 0.0047 @ 0 | 1,347 | 0 | 0 | 0 | 1.42 | 41.1 | 0.00 / 0.00 | 0 | 2 | rejected: worst 0.0047 > 0.0047 |
| sit_on_floor | he010 | 9 | 0 | 0 | 0.0041 @ 0 | 1,439 | 0 | 0 | 0 | 1.42 | 40.1 | 0.00 / 0.00 | 0 | 2 | rejected: whole 1,439 > 1,377 |
| sit_on_floor | he020 | 5 | 0 | 0 | 0.0035 @ 0 | 1,551 | 0 | 0 | 0 | 1.47 | 39.7 | 0.00 / 0.00 | 0 | 2 | rejected: whole 1,551 > 1,377 |
| sit_on_floor | hips100 | 16 | 0 | 0 | 0.0042 @ 0 | 299 | 0 | 0 | 0 | 1.42 | 39.8 | 0.00 / 0.00 | 0 | 2 | pass |
| sit_on_floor | hips105 | 15 | 0 | 0 | 0.0038 @ 0 | 61 | 0 | 0 | 0 | 1.42 | 39.3 | 0.00 / 0.00 | 0 | 2 | pass |
| stand_up | base | 7 | 0 | 0 | 0.0012 @ 0 | 1,972 | 0 | 0 | 0 | 1.52 | 40.6 | 0.00 / 0.00 | 0 | 2 | baseline |
| stand_up | ll055 | 7 | 0 | 0 | 0.0012 @ 0 | 1,972 | 0 | 0 | 0 | 1.52 | 39.8 | 0.00 / 0.00 | 0 | 2 | pass |
| stand_up | ll065 | 7 | 0 | 0 | 0.0012 @ 0 | 1,972 | 0 | 0 | 0 | 1.52 | 40.0 | 0.00 / 0.00 | 0 | 2 | pass |
| stand_up | ll075 | 7 | 0 | 0 | 0.0012 @ 0 | 1,972 | 0 | 0 | 0 | 1.52 | 40.1 | 0.00 / 0.00 | 0 | 2 | pass |
| stand_up | ll085 | 7 | 0 | 0 | 0.0012 @ 0 | 1,972 | 0 | 0 | 0 | 1.52 | 40.0 | 0.00 / 0.00 | 0 | 2 | pass |
| stand_up | he010 | 0 | 0 | 0 | - | 1,898 | 0 | 0 | 0 | 1.52 | 39.0 | 0.00 / 0.00 | 0 | 2 | pass |
| stand_up | he020 | 6 | 0 | 0 | 0.0010 @ 0 | 1,919 | 0 | 0 | 0 | 1.52 | 39.4 | 0.00 / 0.00 | 0 | 2 | pass |
| stand_up | hips100 | 0 | 0 | 0 | - | 687 | 0 | 0 | 0 | 1.52 | 39.4 | 0.00 / 0.00 | 0 | 2 | pass |
| stand_up | hips105 | 0 | 0 | 0 | - | 195 | 0 | 0 | 0 | 1.50 | 39.7 | 0.00 / 0.00 | 0 | 2 | pass |

Config: `base` is the unchanged rig; `llNNN` is `-vcLowerLegRadius 0.NNN`; `heNNN` is
`-vcHandCapsuleExtension 0.NNN`; `hipsNNN` is `-vcHipsRadius 0.NNN`. The report's `colliderRadiiM`
string carries the effective lower-leg radius, and for a hand extension a trailing `; hand capsule
extended X m past its end`; with the defaults it is byte-identical to the layer-split text.

Reading, family by family:

- **Lower-leg radius.** 0.055 and 0.065 raise the parkour skin-layer counts (26,071 -> 26,383 /
  26,563 inside; > 1 cm 11,436 -> 11,556 / 12,021; > 2 cm 3,035 -> 3,140 / 3,438), the whole-body
  count (56,595 -> 56,987 / 57,238), proxy > 1 cm (555 -> 993 / 531), free > 1 cm (184 -> 554 /
  154) and the arm run (29 -> 43 / 33; 0.065 also pushes the sweep crossings to 62 > 58), and raise
  the moving_chair skin count (3,229 -> 3,255 / 3,261) with its whole-body count (8,663 -> 8,701 /
  8,697). 0.075 is the only cell in the whole sweep that passes parkour (skin 24,453 / 11,257 /
  3,025 / 0.0622 @ 313, whole 55,639, proxy 450, free 96, arm run 28, sweep 44) but it fails
  moving_chair (skin 3,249 > 3,229, whole 8,711 > 8,663), arms_crossing (199 > 198), hand_on_thigh
  (182 > 172, worst 0.0053 > 0.0051) and sit_on_floor (skin 21 > 17, whole 1,381 > 1,377). 0.085
  fails parkour on > 2 cm (3,147 > 3,035), proxy > 1 cm (579 > 555) and free > 1 cm (210 > 184), and
  moving_chair on skin (3,238 > 3,229) and worst depth (0.0097 > 0.0096). The corridor the diagnosis
  suggested (mesh fit ~0.086 m) is not wide enough to pass: 0.055 and 0.065 raise the parkour
  counts, 0.075 is the first radius that lowers them (24,453) and the only cell that passes
  parkour, and 0.085 turns the parkour guards back (skin 24,728, > 2 cm 3,147, proxy > 1 cm 579,
  free > 1 cm 210) - the added volume pushes cloth into the thigh, hips and hand capsules
  elsewhere.
- **Hand capsule extension.** 0.010 and 0.020 lower the moving_chair skin-layer count (3,229 ->
  2,649 / 1,934) but raise the whole-body count (8,663 -> 9,187 / 11,872 - the blouse bowl), proxy
  > 1 cm (52 -> 65 / 111), free > 1 cm (43 -> 45 / 69) and the arm run (19 -> 20 / 24); parkour
  proxy > 1 cm rises to 717 / 773 (base 555) and free > 1 cm to 264 / 278 (base 184), and 0.020
  also raises > 1 cm (12,783 > 11,436) and > 2 cm (3,288 > 3,035); sit_on_floor's whole-body count
  rises to 1,439 / 1,551 (base 1,377). The extension does cover the fingers (the hand_on_thigh arm
  run is unchanged and arms_crossing drops from 198 to 118 / 36) but the cloth the longer capsule
  now intercepts is pushed into the thigh and the torso instead.
- **Hips radius.** 0.100 and 0.105 cut the pose_puppet skin-layer count (137,814 -> 118,899 /
  102,846), its > 1 cm (60,802 -> 49,886 / 39,460), > 2 cm (23,060 -> 19,129 / 12,707) and worst
  depth (0.0456 -> 0.0406 / 0.0365 m) and lift the drape lap (37.19 -> 37.51 / 38.87 %) - but the
  drape floor falls (59.67 -> 59.20 / 58.61 %), the parkour arm run rises (29 -> 31 / 42), the
  parkour worst depth rises (0.0631 -> 0.0634 / 0.0642 m) with the whole-body count at 0.105
  (60,017 > 56,595) and proxy > 1 cm (671 > 555), and the walk clip gets 5 / 6 proxy > 1 cm samples
  (base 0) with 749 / 737 skin samples (base 734, worst 0.0062 / 0.0059 > 0.0056). The smaller step
  did not avoid the collision-coverage sweep hazard; 0.100 still fails the drape floor (59.20 %), and 0.105 fails
  more parkour guards than 0.100 (whole-body 60,017 > 56,595, proxy > 1 cm 671 > 555 and arm run
  42 > 29, against arm run 31 and worst depth 0.0634 m at 0.100).

**Decision: no candidate passes every guard; the production eleven capsules and their compiled-in
values (hips 0.095 m, lower legs 0.050 m, hand capsule ending at the middle-finger proximal bone)
are unchanged, no threshold was relaxed, the eight committed sequence reports and debug images were
not re-rendered and the spatial skin-penetration diagnostic diagnostics were not re-run.** The two switches stay in the local
rig for future sweeps with their defaults equal to the production values.

The tiered guard model proposed in tiered acceptance-guard is in
[`docs/research/acceptance-guard-tiers.md`](../research/acceptance-guard-tiers.md): it re-scores
the 50 candidate cells of this matrix (21 PASS / 5 WARN / 24 FAIL against the 21 PASS / 29 FAIL
above, with no candidate accepted) and changes no threshold, configuration or decision.

The pelvis/hip skin-envelope box candidate fitted from the rest-pose skin cloud and swept under
the tiered model on `walk`, `moving_chair`, `parkour` and `pose_puppet` is recorded in the
pelvis/hip skin-envelope box section of [`collision-profile.md`](collision-profile.md): rejected (major regressions
on walk, moving_chair and pose_puppet; the pose_puppet drape floor falls to 54.11 % against the
57 % bar), production unchanged.

## Proper-keyframe parkour repair: production-rig re-measure

A repaired variant of the parkour clip
(`tools/visual-clip-generator/demo-clips/parkour-repaired.json`, same 411 frames and props, the vault
keyframes frames 268-327 re-authored) was measured on the same production rig as the layer-split /
targeted-capsule base - `-vcCharacter humanis-default -vcEvery 1000 -vcSkirtCloth obi -vcSpringGravity 0.3
-job-worker-count 1 -vcClothSelfCollisions off`, the four parkour props, one rendered frame in 1000 -
the report under `artifacts/unity-visual-t1295/sweep/parkour-repaired/` (local, not committed):

| Metric | parkour (base) | parkour-repaired |
| --- | ---: | ---: |
| skin-layer inside samples | 26,071 | 53,341 |
| skin > 1 cm / > 2 cm | 11,436 / 3,035 | 15,818 / 3,974 |
| skin worst depth @ frame | 0.0631 @ 312 | 0.0633 @ 316 |
| whole-body inside samples | 56,595 | 106,190 |
| proxy mesh surface > 1 cm (all / free) | 555 / 184 | 335 / 18 |
| arm-overlap surface frames | 43 | 2 |
| arm > 1 cm samples | 106 | 0 |
| arm longest run (frames) | 29 (296-324) | 1 |
| arm min capsule gap | -0.169 m @ 297 | -0.117 m @ 176 |
| cloth stretch (max) | 14.17 | 2.27 |
| solve mean / max ms | 43.4 / 93.1 | 37.1 / 50.6 |
| arm sweep crossings | 58 | 0 |
| arm-end substep / particle radius | 1.344 | 1.344 |
| hand-overlap frames / samples | 5 / 25 | 2 / 8 |
| prop-overlap samples (frames) | 145 (6) | 289 (10) |
| worst prop depth @ frame | 0.0275 @ 280 | 0.0302 @ 313 |
| failures | 3 | 3 (the same three) |

The clip-side interpenetration is removed (the geometric centreline failures go 28 / 25 / 18 / 27 ->
0 on SOMA and the three characters, arm-overlap frames 43 -> 2, sweep crossings 58 -> 0); the
skin-layer and whole-body counts rise, because the longer, tighter tuck holds the knees against the
torso and presses the skirt into it - that is the collision-coverage part and
is untouched. The keyframe edits, the geometric check table and the decision are in
[motionbricks-demos.md](motionbricks-demos.md#proper-keyframe-parkour-repair-local-obi-72-not-distributed);
`parkour.json` stays the committed MotionBricks output, no media were re-rendered.

## Skirt hem fold after the vault: cause check and skin-radius restore

The parkour demo's skirt was reported to catch its rear hem on the vault box during the vault,
stretch (one cloth edge at 14× rest length at frame 324) and stay rolled inward after release.
This section records the cause check, the scheduled post-obstacle skin-radius restore and, after
both failed, the material fallback, all measured on humanis-default with the production rig
`-vcCharacter humanis-default -vcEvery 1000 -vcSkirtCloth obi -vcSpringGravity 0.3
-job-worker-count 1 -vcClothSelfCollisions off`, the four parkour props and the floor. The runs
are dated 2026-12-29/30. The switches below were added to the local rig, all defaulting to the
unchanged production values:

- `-vcClothSkipObstacles <names>` leaves the named obstacle(s) out of the local Obi rig's cloth
  colliders (the prop still renders and its viewport margin is still measured);
- `-vcSkinRadiusRestoreStart <frame>` / `-vcSkinRadiusRestoreFrames <n>` / `-vcSkinRadiusRestoreMin <m>`
  ramps the skin-constraint radius from the global 0.50 m down to `m` at the window midpoint and
  back to 0.50 m over `n` frames (cosine-eased). Per frame the rig rewrites `skinRadiiBackstop[i * 3]`
  on the skin batch and calls `SetConstraintsDirty(Oni.ConstraintType.Skin)`; the global
  `SkinRadiusM` is never changed;
- `-vcMaxCompression <0..1>` overrides the distance-constraint compression allowance (default 1.0)
  and `-vcTetherScale <0.1..2>` enables the tether constraints at that scale (default off).

The rig also records a hem-ring metric: the 124 free particles in the lowest 15 % of the rest
skirt height (rest height 0.627..0.664 m against the free range 0.627..0.878 m), their mean lift
above the rigid skinned hem, their mean radial change toward the Hips vertical axis, and their
mean / max displacement from the skinned hem, per frame (`hemMeanLiftByFrame`,
`hemMeanRadialChangeByFrame`, `hemMeanDisplacementByFrame`, `hemMaxDisplacementByFrame`; summaries
`hemMaxLiftM` / frame, `hemMinRadialChangeM` / frame and the last-60-frame means). Positive lift
is the hem above its skinned height; negative radial change is the hem pulled inward.

**Cause check (step 1).** Removing `vault_box` from the cloth colliders (`-vcClothSkipObstacles
vault_box`, report and 411 rendered frames under `artifacts/unity-visual-t1325/parkour_novault/`,
local, not committed) leaves `duck_bar, duck_post_l, duck_post_r, floor` as the cloth obstacles and
drops the prop/floor overlaps from 145 samples in 6 frames (280, 309, 310, 317, 318, 319) to 0;
the stretch and the fold do not go away:

| parkour (411 frames) | baseline | vault_box skipped |
| --- | ---: | ---: |
| cloth obstacles | 5 (4 props + floor) | 4 (3 props + floor) |
| prop/floor overlap samples (frames) | 145 (6) | 0 (0) |
| max edge stretch @ frame | 14.17× @ 324 | 13.00× @ 323 |
| max deformed edge | 0.1606 m | 0.1692 m |
| edges > 1.5× / > 2× at the max frame | 71 / 29 | 170 / 77 |
| skin-layer inside samples | 26,071 | 27,788 |
| skin > 1 cm / > 2 cm | 11,436 / 3,035 | 12,476 / 3,373 |
| skin worst depth @ frame | 0.0631 m @ 312 | 0.0626 m @ 313 |
| whole-body inside samples | 56,595 | 60,727 |
| solve mean / max ms | 37.9 / 52.9 | 37.5 / 48.5 |

Reading: the vault box is not the start of the fold. The max-stretch edge at frame 324 lies at
(0.33, 0.92, 5.57) m — above the 0.80 m box top and about 0.2 m behind the hips (5.77 m) — and the
same 13–14× stretch appears with the box removed. The body-frame logs over frames 319–325 show
the mechanism: the tucked legs overlap in a 0.142 m capsule intersection (upper leg / lower leg)
and the skirt is pinched against the body mesh (body-mesh inside samples 500–1,238 per frame; proxy
surface samples up to 256). The rendered baseline and vault_box-skipped frames differ only in the
hem after release (mean |ΔRGB| sum over the three channels 0.52 of 765 over frames 340–410), and
the fold is present in both.

**Skin-radius restore (step 2).** Two windows were measured with the switch; the report's
`skinRadiusRestore` and `skinRadiusRestoreAppliedMin*` fields record the schedule and the smallest
radius actually applied:

| parkour (411 frames) | baseline | restore 320..339 (20 f) | restore 305..334 (30 f) |
| --- | ---: | ---: | ---: |
| applied skin radius min @ frame | — | 0.0829 m @ 329 | 0.0812 m @ 319 |
| max edge stretch @ frame | 14.17× @ 324 | 14.17× @ 324 | 13.86× @ 321 |
| edges > 1.5× / > 2× at the max frame | 71 / 29 | 71 / 29 | 210 / 110 |
| skin-layer inside samples | 26,071 | 25,928 | 26,978 |
| skin > 1 cm / > 2 cm | 11,436 / 3,035 | 11,289 / 3,022 | 11,735 / 3,145 |
| skin worst depth @ frame | 0.0631 m @ 312 | 0.0631 m @ 312 | 0.0631 m @ 312 |
| whole-body inside samples | 56,595 | 56,332 | 57,636 |
| prop/floor overlap samples (frames) | 145 (6) | 145 (6) | 181 (7) |
| hem max mean lift @ frame | 0.153 m @ 324 | — | 0.137 m @ 315 |
| hem min mean radial change @ frame | −0.170 m @ 333 | — | −0.196 m @ 328 |
| hem last-60-frames lift / radial change | −0.101 / −0.115 m | — | −0.103 / −0.115 m |
| solve mean / max ms | 37.2 / 49.0 | 37.8 / 54.3 | 38.1 / 47.8 |

(The 320..339 run predates the hem-ring instrumentation, so its hem cells are not available; its
411 rendered frames are kept under `artifacts/unity-visual-t1325/parkour_restore320-20/`.) The
320..339 window starts too late: at the 324 stretch peak the ramp has only reached about 0.34 m,
so the peak and the edge counts are unchanged. Moving the window to 305..334 puts the minimum
(0.081 m) at frame 319, in the pinch, and lowers the peak stretch to 13.86× @ 321, but skin
penetration and prop overlaps rise and the hem lift and post-release hem state are unchanged (tail
lift / radial within 0.002 m of the baseline). No window removes the fold.

**Material fallback (step 3).** Two settings were measured on top of the production colliders and
skin radius; no global default was changed:

| parkour (411 frames) | baseline | MaxCompression 0.2 | MaxCompression 0.3 + TetherScale 1.2 |
| --- | ---: | ---: | ---: |
| max edge stretch @ frame | 14.17× @ 324 | 13.58× @ 325 | 13.30× @ 320 |
| edges > 1.5× / > 2× at the max frame | 71 / 29 | 66 / 24 | 253 / 88 |
| skin-layer inside samples | 26,071 | 23,938 | 25,249 |
| skin > 1 cm / > 2 cm | 11,436 / 3,035 | 9,681 / 2,928 | 10,985 / 3,074 |
| skin worst depth @ frame | 0.0631 m @ 312 | 0.0630 m @ 312 | 0.0627 m @ 312 |
| whole-body inside samples | 56,595 | 51,264 | 52,141 |
| prop/floor overlap samples (frames) | 145 (6) | 157 (6) | 152 (8) |
| hem max mean lift @ frame | 0.153 m @ 324 | 0.149 m @ 315 | 0.179 m @ 316 |
| hem min mean radial change @ frame | −0.170 m @ 333 | −0.161 m @ 333 | −0.208 m @ 327 |
| hem last-60-frames lift / radial change | −0.101 / −0.115 m | −0.103 / −0.112 m | −0.099 / −0.112 m |
| solve mean / max ms | 37.2 / 49.0 | 36.9 / 49.4 | 38.1 / 55.9 |

`MaxCompression 0.2` lowers the skin-layer inside count by 2,133 samples and the whole-body count
by 5,331, with the stretch at 13.58×, but the hem lift peak, the inward pull and the post-release
hem state are unchanged (tail within 0.004 m of the baseline) and the prop overlaps rise slightly.
`MaxCompression 0.3 + TetherScale 1.2` follows the same pattern with worse hem lift and more
stretched edges. No setting removes the fold; none is accepted, and the production material stays
at `MaxCompression 1.0`, tethers off, `SkinRadiusM 0.50`, backstop 0 and self collision off. No
global value was changed, so the pose_puppet drape path (37.19 % lap / 59.67 % floor) is untouched
here and was not re-run in this round (the floor-clamp re-render floor-clamp re-render moved it to 35.25 % lap /
57.10 % floor; see the section below). The spring-bone fallback (`-vcSkirtCloth off`, with its
thigh-piercing check) was taken in floor-clamp re-render (see the section below).

**Conclusion.** The cause check places the parkour hem fold at the body-tuck pinch during the vault
(frames ~310–325), not at the vault box: removing the box removes all 145 prop overlaps but leaves
a 13.00× stretch and the same fold. The post-obstacle skin-radius restore and the material fallback
were measured; none removes the hem lift or the post-release state on this evidence. The switches
stay in the local rig, default off / default values, and the production configuration is
unchanged; render media were not re-rendered. The fold is left open for the clip-side or
collision-coverage route already recorded in the layer-split / spatial skin-penetration diagnostic / targeted-capsule sections.

## Floor-clamp pose_puppet and spring-bone parkour re-render

The two fixes from initial floor-clamp (floor clamp) and skirt hem-fold check (parkour skirt fold) were applied to the
demo media on 2026-12-30: `pose_puppet` re-rendered from clip data regenerated with the floor
clamp, and `parkour` rendered with the VRM spring-bone skirt (`-vcSkirtCloth off`) as the fallback
the skirt hem-fold check cause check left open. Both runs used the editor of Unity 6000.7.0f1 (`OpenGLCore`
on `llvmpipe` under `xvfb-run`) at 1920 × 1080, 4× MSAA, `Linear`, the tuned MToon look with
outlines, `-vcSpringBones on -vcSpringGravity 0.3`, `-vcStripes off`, `-job-worker-count 1` and the
committed cameras (pose_puppet `-vcDirection 0.80,0.10,0.60 -vcDistance 5.6 -vcFollow xz`;
parkour `-vcDirection 1,0.10,0 -vcDistance 5.1 -vcFollow z` with
`-vcProps tools/visual-clip-generator/demo-clips/parkour.props.json`). The clip data and frames
are local, not committed (`artifacts/unity-visual-t1326/`).

**pose_puppet clip data (floor clamp).** The three characters' clip data was regenerated with the
opt-in floor clamp:

```sh
dotnet run --project tools/visual-clip-generator -c Release -- \
  --clip tools/visual-clip-generator/demo-clips/pose_puppet.json \
  --characters Seed-san,humanis-default,Sakurada_Fumiriya --out <dir> --floor-clamp
```

`--floor-clamp` alone passes `new ContactIkOptions { Enable = false, FloorClamp = true }` (the
planted solve stays off, the MotionBricks clips' per-clip default). The clamp alone brings the four
contact joints onto the rest-height plane in the measured sense — the largest depth over all 229
frames is 0.0000 / 0.0398 / 0.0130 cm on Seed-san / humanis-default / Sakurada_Fumiriya, inside the
0.05 cm bar of the initial floor-clamp tests — so `--contact-ik --floor-clamp` was not needed. Measured
contact-joint depth below the rest height (`rest y − pose y`, the four contact joints, the
`FloorClampTests` regions) before (IK off, the committed demo data) → after (clamp alone):

| Character | stand-up 173–228 | sit-floor 0–57 | lying 80–153 |
| --- | ---: | ---: | ---: |
| Seed-san | 20.3605 → 0.0000 cm | 33.2074 → 0.0000 cm | 0.0000 → 0.0000 cm |
| humanis-default | 31.0688 → 0.0000 cm | 43.6786 → 0.0002 cm | 8.5123 → 0.0398 cm |
| Sakurada_Fumiriya | 30.0710 → 0.0020 cm | 46.3182 → 0.0000 cm | 7.1202 → 0.0130 cm |

The stand-up and sit-floor before values are the initial floor-clamp numbers; with the planted solve on the
initial floor-clamp tests measure the same stand-up / sit-floor depths and lying 1.33–6.33 cm → ≤ 0.032 cm
(the planted solve changes the lying region on Seed-san). A second generator run reproduced the
regenerated `.expected.json` files byte-identically, and the IK-off baseline reproduced the
committed demo data.

**pose_puppet render (Obi skirt cloth as before).** `SEQUENCE FAILURES: 3` (exit 1), 229 frames
per character, 0 magenta pixels, mean frame-to-frame delta 0.758 / 0.391 / 0.436, frame-0
character pixels 79 557 / 59 756 / 67 030, minimum viewport margin 0.139 @ 175 / 0.142 @ 95 /
0.122 @ 142 (Seed-san / humanis-default / Sakurada_Fumiriya). The mesh floor minimum moves from
−0.6279 @ 98 / −0.4082 @ 51 / −0.4340 @ 49 to −0.6279 @ 98 / −0.1479 @ 51 / −0.1457 @ 49: the two
non-hair minima are the clip's own sit-floor body sink (the clamp lifts feet and toes, not the
hips) and are 0.26–0.29 m shallower; Seed-san's −0.6279 m @ 98 is its moving hair tails
(unchanged). humanis-default's Obi cloth (1848 particles, 212 pinned, 3468 solver steps): drape lap
contact 35.25 % (was 37.19 %), floor contact 57.10 % (was 59.67 %), mean height 0.0548 m (was
0.0534 m), min −0.0498 m (was −0.0523 m), max 0.2635 m (was 0.2636 m), skin-layer inside 137 039
samples / worst 0.0454 m @ 118, whole-body inside 452 626 samples / worst 0.0454 m @ 118 (was
449 968 / 0.0456 m @ 110), max particle displacement 0.521 m @ 181 (was 0.545 m @ 190), max edge
stretch 13.73× @ 92 with 92 edges over 1.5× and 60 over 2× (was 7.63× @ 85) — the clamp changes
the leg poses in the lying frames, so the cloth metrics move; the committed cloth rig and defaults
are unchanged. Media: `docs/validation/unity-visual/motionbricks-pose-puppet.gif` 4,465,491 bytes
(960 × 480, 30 fps, 48 colours, 228 encoded frames from the 229 rendered; sha256
`3152d04078883c5f580d206643f78f276b22d85d9836c97c1eedeba6388029dc`) and its 1080p humanis-default
MP4 (1,094,107 bytes; removed in demo media rebuild). The sequence
report is `motionbricks-pose-puppet.sequence-report.json`.

**parkour render (VRM spring-bone skirt, `-vcSkirtCloth off`).** The committed clip data (IK off,
unchanged) was rendered with the model's own VRM spring-bone skirt — no cloth solver, the 18 skirt
spring joints free and colliding only with the two upper-leg collider groups. `SEQUENCE FAILURES:
15` (exit 1): the same 12 prop-margin failures (the far prop leaves the frame at frames 1 and 409)
and the 3 mesh-floor dips (−0.0249 @ 392 / −0.0290 @ 135 / −0.0281 @ 327, unchanged); 411 frames
per character, 0 magenta pixels, mean frame-to-frame delta 0.978 / 0.768 / 1.068, frame-0
character pixels 76 997 / 63 962 / 64 211 (humanis-default 4 692 px larger than the Obi cloth
render, 59 270, because the spring skirt hangs wider at frame 0), minimum viewport margin 0.130 @
96 / 0.137 @ 316 / 0.139 @ 118, prop margins unchanged (vault box −1.039 Sakurada @ 1, duck bar
0.092–0.348 @ 143/184, vault box 0.068–0.096 @ 296). The spring-bone skirt numbers are the
spring-bone skirt spring-bone values: humanis-default max skirt joint angle from rigid 79.74° @ 309
(`J_Sec_L_SkirtFront2`), max skirt tail displacement 0.248 m @ 180 (`J_Sec_L_SkirtFront2_end`),
skirt joints not held; Seed-san 65.64° @ 299 and Sakurada 64.09° @ 121 (hair). With
`-vcSkirtCloth off` the report has no cloth object: `skirtCloth.enabled` is false and the
body-mesh / skin-layer penetration counters are 0 (there is no cloth surface to measure — they are
not applicable, not zero penetration). The sequence report is
`motionbricks-parkour.sequence-report.json`.

**Obi fold vs spring-bone.** The cloth metrics that described the fold do not exist for the
spring-bone skirt (no particles, no edges, no hem ring). Measured on the rendered 1920 × 1080
frames of humanis-default (the only character with a skirt; the same pose, camera and clip data in
both renders; frames `artifacts/unity-visual-t1326/frames/parkour_spring/` and the Obi baseline
`artifacts/unity-visual-t1325/parkour_before/`; side-by-side crops in
`artifacts/unity-visual-t1326/check/`; pixel classes: green skirt `g > r + 5`, `g − b > 35`,
`g > 140`, `b < 180`; peach skin `r > 180`, `r − g > 20`, `g > 110`, `g > b`; "skin in the
skirt's row span" counts skin pixels between the leftmost and rightmost skirt pixel of a row that
has skirt pixels):

| parkour (humanis-default) | Obi cloth | spring-bone skirt |
| --- | ---: | ---: |
| cloth edge stretch (max) | 14.17× @ 324 | — (no cloth) |
| hem lift (max mean) / last-60-frame mean | 0.153 m @ 324 / −0.101 m | — |
| hem radial change (min mean) / last-60 mean | −0.170 m @ 333 / −0.115 m | — |
| skirt pixels @ 310 / @ 320 / @ 340 | 3 703 / 7 463 / 6 188 | 7 065 / 13 914 / 10 466 |
| skin in the skirt's row span @ 310 / @ 320 / @ 340 | 374 / 1 606 / 1 177 | 2 567 / 435 / 2 553 |
| total skin pixels @ 310 / @ 320 / @ 340 | 17 232 / 22 059 / 14 598 | 14 535 / 15 406 / 11 570 |
| skirt hem y @ 340 / @ 370 / @ 410 (rest 658) | 659 / 711 / 705 | 663 / 668 / 656 |

Reading: **the fold is gone.** The spring-bone skirt is a skinned mesh driven by the skirt joints,
so it has no cloth edges to stretch or roll: the hem hangs at its rest height after the landing
(656–668 px against 658 px at rest) where the Obi cloth stays stretched/rolled (705–711 px) and
its hem lift and inward radial tail state persist. **The thighs do not show through at the tuck
frames 319–325**: the spring skirt covers the thighs continuously (skin in the skirt's row span
388–448 px against 1 457–2 343 px in the Obi render at 319–321, where the folded cloth exposes the
thigh), and the spring render shows fewer total skin pixels than the Obi render at every frame
308–325 (1 091–6 695 px fewer). The one place a thigh shows is the 8-frame tuck onset 306–313: the
skirt panels separate and a strip of thigh appears between them (skin in the skirt's row span
peaks 2 742 px @ 311 against 1 073 px in the rest frame 0; skirt pixels dip to 7 065 @ 310 from
13 914 @ 320); the Obi cloth at the same frames collapses to 3 629–8 882 px (3 629 @ 309) with
14 675–20 998 total skin pixels over 309–313 against the spring render's 12 694–15 907. At 306–307
the spring render shows 0.7–1.0 k px more skin than the Obi render. After the landing the skirt
hangs normally: the skin inside its row span is the model's own skirt opening at rest (1 073 px at
frame 0, 1 389 px at frame 410) plus the legs in the landing crouch (2 553 px @ 340). The
spring-bone parkour was accepted for the committed media on that check: the fold is gone and the
thigh shows for 8 frames at the tuck onset, less exposed than the Obi render at the same frames.
Media: `docs/validation/unity-visual/motionbricks-parkour.gif` 4,836,926 bytes (720 × 360, 20 fps,
40 colours, 273 frames; sha256 `f158a23ba712d3cc10ac5ae463dd8761b070a8475905578fd5b309c8be442342`)
and its 1080p humanis-default MP4 (2,422,890 bytes; removed in demo media rebuild).

The skirt hem-fold check switches stay in the local rig, default off / default values, and the production
cloth configuration is unchanged; the parkour fold in the Obi path remains open for the
clip-side or collision-coverage route recorded above.

## Floor-clamp sole-plane pose_puppet re-render

The owner reported the `pose_puppet` lying pose looked unnatural: the feet stayed above the floor
but the legs "rotate backward" when the character lies down. Diagnosis from the floor-clamp re-render render
data (`artifacts/unity-visual-t1326/verify_baseline` vs `pose_puppet_clamp`): the floor clamp
targeted each ankle/toe joint's standing rest height (`rest_foot_y = 0.1352 m`, `rest_toe_y =
0.0762 m` on humanis-default) instead of the floor contact of the foot, and lifted the ankle by
the larger of the ankle and toe deficits. In the lying frames (80–153) the feet are almost
vertical, so the clamp lifted the ankles to the standing rest height (0.069 → 0.135 m, toes
0.158 → 0.224 m) — 6.6 cm above the clip's own lying foot; in the sit-down/stand-up deep folds
(frames 44–52) the base ankle is −0.055 .. −0.277 m and the clamp lifted it by +0.20 .. +0.41 m
(above its rest height), folding the knee to 8° interior with the knee going through the floor
(knee y −0.029 m @ 48) and a 153.4° joint rotation against base (frame 51 rightLowerLeg). The
clamp now lifts each foot until its **sole points** reach the floor: the rest floor point under
the foot joint (heel) and under the toe joint (ball), carried by the foot's current world
orientation, `lift = max(0, −min sole y)` to `y = 0` (MATH section 11.8). The knee pole stays on
the FK knee's side of the hip-to-target line, with the thigh's front (rest foot forward carried
by the upper leg) projected off the line when the FK pole is under 2% of the thigh length — no
arbitrary `UnitZ` fallback.

**Measured (three demo characters, `--floor-clamp` alone, clamped against the IK-off baseline):**

| Character | sole depth stand-up / sit-floor / lying / all frames (mm) | lying ankle height min–max (m) | standing ankle rest (m) | max leg-joint rotation vs base (deg) | knee flexion negative frames stand-up / sit-floor | sit-floor flexion min |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Seed-san | 0.00 / 0.00 / 0.00 / 0.00 | 0.0625–0.2199 | 0.0758 | 81.6 (LeftFoot @ 49) | 0 / 0 | 0.006 |
| humanis-default | 0.00 / 0.00 / 0.00 / 0.00 | 0.0720–0.2087 | 0.1352 | 94.0 (LeftFoot @ 50) | 0 / 4 | −0.142 |
| Sakurada_Fumiriya | 0.00 / 0.00 / 0.00 / 0.00 | 0.0824–0.2065 | 0.1213 | 85.5 (RightFoot @ 49) | 0 / 3 | −0.126 |

The lying frames are not touched by the clamp at all (largest local rotation change 0.0000°; the
lying ankle stays at the clip's own 0.072–0.209 m, no longer at the standing 0.135 m). The largest
joint rotation against the unclamped pose is 94.0° (was 153.4° @ 51 rightLowerLeg); the knee stays
on the flexion side in every stand-up frame; 4 (humanis, frames 47–50) and 3 (Sakurada) sit-floor
leg-frames keep the FK knee side with a hinge flexion sign slightly negative where the clip puts
the ankle target under the hip (knee joint dips −0.023 m @ 49 humanis-default). A thigh-roll
alignment that removes those signs was measured and rejected: it adds up to 24.5° frame-to-frame
jump to the planted-solve `sit_on_floor` clip. The four-bar regression rows and `FloorClampTests`
stay green (469 tests).

**Render.** The clip data was regenerated with the floor clamp alone:

```sh
dotnet run --project tools/visual-clip-generator -c Release -- \
  --clip tools/visual-clip-generator/demo-clips/pose_puppet.json \
  --characters Seed-san,humanis-default,Sakurada_Fumiriya --out <dir> --floor-clamp
```

and rendered with the committed pose_puppet camera and the same options as floor-clamp re-render
(`-vcDirection 0.80,0.10,0.60 -vcDistance 5.6 -vcFollow xz`, `-vcSkirtCloth obi`,
`-vcSpringBones on -vcSpringGravity 0.3 -vcStripes off`, `-job-worker-count 1`, 229 frames,
1920 × 1080, 4× MSAA, Unity 6000.7.0f1 `OpenGLCore`/`llvmpipe` under `xvfb-run`; frames and log
in `artifacts/unity-visual-t1328/`, local not committed). `SEQUENCE FAILURES: 3` (exit 1): 229
frames per character, 0 magenta pixels, mean frame-to-frame delta 0.757 / 0.391 / 0.441, frame-0
character pixels 79 557 / 59 756 / 67 030, minimum viewport margin 0.130 @ 54 / 0.129 @ 57 /
0.112 @ 172 (Seed-san / humanis-default / Sakurada_Fumiriya). The mesh floor minimum moves from
−0.6279 @ 98 / −0.1479 @ 51 / −0.1457 @ 49 to −0.6279 @ 98 / −0.0878 @ 141 / −0.0883 @ 41:
Seed-san's is its moving hair tails (unchanged), and the two sit-floor body sinks are 6.0–5.7 cm
shallower. humanis-default's Obi cloth (1848 particles, 212 pinned, 3468 solver steps): drape lap
contact 42.62 % (was 35.25 %), floor contact 69.22 % (was 57.10 %), mean height 0.0332 m (was
0.0548 m), min −0.0133 m (was −0.0498 m), max 0.2089 m (was 0.2635 m), skin-layer inside 123 269
samples / worst 0.0703 m @ 55, whole-body inside 350 319 samples / worst 0.0703 m @ 55 (was
452 626 / 0.0454 m @ 118), max particle displacement 0.662 m @ 226 (was 0.521 m @ 181), max edge
stretch 19.31× @ 56 with 237 edges over 1.5× and 180 over 2× (was 13.73× @ 92) — the lying and
sitting leg poses changed, so the skirt drapes over different knees; the cloth rig and defaults
are unchanged. Media: `docs/validation/unity-visual/motionbricks-pose-puppet.gif` 4,380,661 bytes
(960 × 480, 30 fps, 48 colours, 228 encoded frames from the 229 rendered; sha256
`237eca91b0a23b86d836ea192ba1b30837de19edf04b6660b3a7fd2195cbf86f`) and its 1080p humanis-default
MP4 (1,091,065 bytes; removed in demo media rebuild). The sequence report is
`motionbricks-pose-puppet.sequence-report.json`. The parkour media are the floor-clamp re-render render,
unchanged.

The `--floor-clamp` switch, the option default (`false`) and the clamp-alone path are unchanged;
`docs/validation/foot-contact.md` section "Floor-clamp pass" has the full tables.

## Smoother-keyframe pose_puppet re-render

`pose_puppet` was re-rendered on 2026-12-30 from the re-authored 385-frame clip (the knees-up and
recline intermediate keyframes, see
[motionbricks-demos.md](motionbricks-demos.md#smoother-pose_puppet-keyframes)). The clip
data for the three characters was regenerated with `--floor-clamp` alone (command as in sole-plane floor-clamp),
and rendered with the same 5.6 m camera and options as the sole-plane floor-clamp run
(`-vcDirection 0.80,0.10,0.60 -vcDistance 5.6 -vcFollow xz`, `-vcSkirtCloth obi`,
`-vcSpringBones on -vcSpringGravity 0.3 -vcStripes off`, `-job-worker-count 1`, 385 frames,
1920 × 1080, 4× MSAA, Unity 6000.7.0f1 `OpenGLCore`/`llvmpipe` under `xvfb-run`; frames and log
in `artifacts/unity-visual-t1329/`, local not committed). `SEQUENCE FAILURES: 3` (exit 1), the same three
mesh-floor failures: Seed-san −0.6301 @ 177 (its moving hair tails; sole-plane floor-clamp −0.6279 @ 98),
humanis-default −0.0870 @ 41 (sole-plane floor-clamp −0.0878 @ 141), Sakurada −0.0592 @ 207 (sole-plane floor-clamp −0.0883 @
41); 385 frames per character, 0 magenta pixels, mean frame-to-frame delta 0.571 / 0.307 / 0.336,
frame-0 character pixels 79 557 / 59 756 / 67 030, minimum viewport margin 0.132 @ 95 / 0.122 @
236 / 0.102 @ 235 (Seed-san / humanis-default / Sakurada_Fumiriya). humanis-default's Obi cloth
(1848 particles, 212 pinned, 5340 solver steps): drape lap contact 9.73 % (was 42.62 %), floor
contact 84.56 % (was 69.22 %), mean height 0.0108 m (was 0.0332 m), min −0.0055 m (was −0.0133 m),
max 0.1265 m (was 0.2089 m), skin-layer inside 24 103 samples / worst 0.0510 m @ 31, whole-body
inside 235 883 samples / worst 0.0510 m @ 31 (was 350 319 / 0.0703 m @ 55), max particle
displacement 0.679 m @ 41 (was 0.662 m @ 226), max edge stretch 13.58× @ 35 with 376 edges over
1.5× and 95 over 2× (was 19.31× @ 56) — the lying span is now 108 frames (152–259) and the legs
move through it more slowly, so the skirt drapes longer and flatter; the cloth rig and defaults are
unchanged. Media: `docs/validation/unity-visual/motionbricks-pose-puppet.gif` 4,948,554 bytes
(960 × 480, 20 fps, 48 colours, 256 encoded frames from the 385 rendered; sha256
`d799ab14e5e8297e85c56f8337e3a2037145e37db1a4a3eed8e985801f4ae948`; rebuilt at the tip in demo media rebuild
as 4,948,549 bytes) and its 1080p humanis-default MP4 (1,749,131 bytes, 385 frames; removed in
demo media rebuild). The sequence report is
`motionbricks-pose-puppet.sequence-report.json` (rewritten). The parkour and moving_chair media are
unchanged.

## pose_puppet sitting: the skirt lies on the floor at the seated frames

The owner reported on the smoother pose_puppet render that humanis-default's skirt goes below the thighs when
she sits. This section records the diagnosis and the lever sweep. **No lever moved the seated
drape: the media, the sequence report and the production cloth configuration are unchanged.**

**A seated-frame measurement.** The drape summary samples only frames where the Hips and the Chest
bone centres are both below 0.25 m (frames 152–259 of the 385-frame clip), so the seated frames
had no per-frame contact number. The local rig now also records, on every clip frame and for
every free particle, the two contact tests of the drape summary — the particle sphere within
1 cm of either thigh capsule and within 1 cm of the floor plane — as the per-frame fractions
`lapContactByFrame` / `floorContactByFrame` (385 entries; report fields, tool README "Obi cloth").
The simulation and every existing report field are unchanged: the re-run baseline reproduces
the smoother pose_puppet numbers exactly (skin-layer inside 24 103 / worst 0.0510 m @ 31, drape lap 9.73 % / floor
84.56 %, mean height 0.0108 m, stretch 13.58× @ 35).

**Diagnosis (baseline).** Runs are measurement-only (`-vcCharacter humanis-default -vcEvery 1000
-vcSkirtCloth obi -vcSpringBones on -vcSpringGravity 0.3 -job-worker-count 1`, the smoother pose_puppet clip
data, reports and logs under `artifacts/unity-visual-t1330/`, local not committed).

| frame span | pose | lap contact | floor contact |
| --- | --- | ---: | ---: |
| 0–40 | standing, sitting down | 11–32 % | 0 % |
| 60–140 (mean) | seated, first sit_floor hold | 4.62 % | 89.09 % |
| 270–340 (mean) | seated, second sit_floor hold | 2.32 % | 90.44 % |

- **The cloth is on the floor, not on the thighs.** Over the seated holds 83–90 % of the free
  particles are within 1 cm of the floor and 2–5 % within 1 cm of the thigh capsules: the skirt is
  draped on the floor around the legs.
- **It reaches the lap at each arrival and then slips off.** Lap contact rises through frames
  98–104 (9.8 → 33.1 %) and falls to 0.4 % by frame 110; the second arrival 296–304 (3.1 → 26.4 %)
  falls to 0 % by frame 310. The seated hold is the ~35 frames after the slide.
- **The rigid skinned reference is above the cloth.** The hem ring sits 0.175 m below its rigid
  skinned height at frame 104 (`hemMeanLiftByFrame[104]` = −0.175 m, mean hem displacement
  0.241 m): the skirt chains that hang from the upper-leg bones leave the hem on the thighs; the
  simulated cloth has left that shape for the floor.

- **It is not a penetration and not a missing collider.** At the two sit_floor captures (104, 304)
  the skin-penetration diagnostics report 0 skin-layer inside samples (241 / 249 clothing-layer
  markers instead); over the clip 24 097 of the 24 103 skin-layer inside samples are "outside all
  capsules" and 6 "inside a capsule but penetrated"; the mesh-surface capsule overlap is 100
  samples (worst 0.0069 m). The skin-layer bursts are elsewhere: the sit-down bend (chest, frames
  28–35, 993 samples @ 31, worst 0.0510 m @ 31), the hands on the floor beside the hips (arms,
  65–149 and 250–294) and the recline recovery (pelvis / upper legs, 230–250).
- **Rendered-frame check** (the floor-clamp re-render pixel classes on the committed 1920 × 1080 frames): at 104
  the skirt is 5 073 px against 13 717 skin px with 1 745 skin px in the skirt's row span; at 304
  5 171 / 13 713 / 1 736; the standing frame 0 8 808 / 12 784 / 2 186.
- **The 11 capsules at the seated pose:** the upper-leg capsule starts 0.12 of the thigh below the
  hip joint (a 4.3 cm crease gap), the pelvis capsule is off and the hips capsule runs hips →
  spine (upwards); the thigh capsule (0.092 + 0.002 m) at the seated pose overlaps the floor plane
  (the clip's own body sink is −0.0296 m at sit_floor).

**Lever sweep.** Each row is one `-vcEvery 1000` run of the same clip data with the same options;
the seated numbers are the means over frames 60–140 and 270–340, the drape numbers the
lying-frame summary (152–259):

| config | seated lap / floor 60–140 | seated lap / floor 270–340 | drape lap / floor | skin inside / worst | stretch |
| --- | ---: | ---: | ---: | ---: | ---: |
| baseline | 4.62 / 89.09 % | 2.32 / 90.44 % | 9.73 / 84.56 % | 24 103 / 0.0510 @ 31 | 13.58× @ 35 |
| skin-radius window 44..164, min 0.10 (applied 0.100 @ 103) | 5.47 / 88.74 % | 1.90 / 90.44 % | 11.25 / 84.75 % | 26 897 / 0.0510 @ 31 | 13.58× @ 35 |
| `-vcClothContactPasses 2` | 3.70 / 87.20 % | 3.10 / 88.74 % | 12.28 / 83.33 % | 23 428 / 0.0501 @ 31 | 4.94× @ 33 |
| `-vcPelvisProxy p95` | 4.89 / 86.73 % | 5.19 / 88.08 % | 9.71 / 83.11 % | 20 418 / 0.0540 @ 31 | 20.49× @ 36 |
| `-vcHipsRadius 0.13` | 5.82 / 83.56 % | 7.28 / 84.68 % | 10.50 / 80.46 % | 14 330 / 0.0396 @ 34 | 18.78× @ 42 |

Reading: the skin-radius window tightens the hem's radial pull (−77 → −27 mm at frame 104) but not its
height (lift −0.175 m in both); the contact passes cut the stretch (13.58× → 4.94×) and lower the
skin-layer inside samples slightly without moving the seated drape; the pelvis capsule and the
larger hips capsule lower the skin-layer inside samples (24 103 → 20 418 / 14 330) and raise the
seated lap contact a little (4.6 → 4.9 / 5.8 % in the first hold, 2.3 → 5.2 / 7.3 % in the second)
but leave 83–88 % of the cloth on the floor, and both raise the edge stretch to 18.8–20.5×.

**Decision.** No lever fixes the skirt-below-the-thighs shape: the seated drape stays on the floor
(83–89 % floor contact, 2–7 % lap contact) in every configuration measured, so no production
default is changed, no media is re-rendered and the committed sequence report is unchanged. The
report fields `lapContactByFrame` / `floorContactByFrame` stay in the local rig. Left open for a
clip-side route (the seated poses sink the body 0.0296 m into the floor) or a cloth-side one (a
skin constraint stiff enough to hold the cloth to the thigh-following skinned skirt — the window's
0.05 compliance is what leaves the cloth 0.17 m below it).

## pose_puppet seated skirt: skin-constraint compliance and the grounded sit_floor clip

Two levers left open by seated-skirt floor were measured on the seated skirt: a stiffer skin constraint and a
clip-side grounding of the `sit_floor` pose. **Neither moves the seated drape onto the lap without
failing another guard: the committed clip, media, sequence report and production cloth
configuration are unchanged.** The local rig carries two new sweep switches for the compliance and
radius values (`-vcSkinCompliance`, `-vcSkinRadius`; defaults unchanged, see the tool README), and
the report's `skinRadiusM` / `skinCompliance` fields now carry the effective values.

**Why compliance alone is weak.** The local Obi 7.2 Burst skin constraint (`BurstSkinConstraintsBatch`)
clamps only the part of the skin distance beyond the radius,
`constraint = max(0, d - radius)`, with `compliance` time-scaled by `1 / dt^2` (`dt = 1/360 s`, so
0.05 becomes 6480): at radius 0.50 m a soft constraint barely corrects a violation, while
compliance 0 is a hard limit at the radius. With the skirt particles 0.17–0.34 m from their rigid
skinned positions at the seated hold, the radius-0.50 m leash is therefore nearly inert unless
compliance is 0.

**Lever sweep.** Each row is one `-vcEvery 1000` run (humanis-default, the smoother pose_puppet clip data, the
same options; reports and logs under `artifacts/`, not committed). The baseline run reproduces the
T-1329 summary numbers exactly (skin-layer inside 24 103 / worst 0.0510 m @ 31, drape lap 9.73 % /
floor 84.56 %, stretch 13.58× @ 35); the seated means are frames 60–140 and 270–340 and the drape
numbers the lying frames 152–259:

| config | seated lap / floor 60–140 | seated lap / floor 270–340 | drape lap / floor | skin inside / worst | stretch | hem lift @ 104 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| baseline (compliance 0.05, radius 0.50) | 4.62 / 89.10 % | 2.29 / 90.28 % | 9.73 / 84.56 % | 24 103 / 0.0510 @ 31 | 13.58× @ 35 | −0.174 m |
| `-vcSkinCompliance 0.02` | 6.73 / 89.16 % | 2.09 / 90.29 % | 13.83 / 84.77 % | 20 092 / 0.0531 @ 31 | 13.66× @ 35 | −0.174 m |
| `-vcSkinCompliance 0.01` | 6.26 / 89.08 % | 1.82 / 90.30 % | 11.35 / 84.67 % | 18 274 / 0.0541 @ 31 | 14.21× @ 35 | −0.175 m |
| `-vcSkinCompliance 0.005` | 5.22 / 88.92 % | 1.66 / 90.32 % | 11.25 / 84.60 % | 27 460 / 0.0512 @ 30 | 10.72× @ 35 | −0.174 m |
| `-vcSkinCompliance 0` | 23.15 / 51.31 % | 37.41 / 53.99 % | 38.94 / 51.06 % | 114 535 / 0.0528 @ 31 | 14.85× @ 35 | −0.123 m |
| `-vcSkinCompliance 0 -vcSkinRadius 0.20` | 19.82 / 47.20 % | 33.52 / 49.36 % | 33.80 / 53.77 % | 218 815 / 0.0748 @ 37 | 21.22× @ 39 | −0.009 m |
| `-vcSkinCompliance 0 -vcSkinRadius 0.10` | 19.54 / 38.59 % | 24.08 / 41.92 % | 21.41 / 50.35 % | 89 842 / 0.0693 @ 323 | 20.55× @ 41 | −0.018 m |
| `-vcSkinCompliance 0 -vcSkinRadius 0.05` | 8.21 / 42.56 % | 11.21 / 39.66 % | 6.17 / 45.01 % | 76 279 / 0.0753 @ 322 | 17.48× @ 73 | −0.009 m |
| grounded `sit_floor` clip (compliance 0.05, radius 0.50) | 0.18 / 85.39 % | 0.40 / 86.93 % | 11.42 / 84.71 % | 17 771 / 0.0510 @ 31 | 13.58× @ 35 | −0.202 m |

Reading:

- **Compliance 0.02 / 0.01 / 0.005 do not move the seat drape.** The first-hold lap contact stays
  5–7 % and the second-hold 1.7–2.1 %, with 89–90 % on the floor and the hem 0.174–0.175 m below its
  rigid skinned height; the only visible changes are on the transient frames where a particle is
  more than 0.50 m from its skinned position (skin-layer inside 18–27 k, stretch 10.7–14.2×).
- **Compliance 0 at radius 0.50 is the first setting that lifts the seated drape** (lap 23.2 / 37.4 %,
  floor 51.3 / 54.0 %, hem −0.123 m) **but it fails the lying drape floor guard** (51.06 % against
  the 57 % bar), raises the skin-layer inside samples 4.8× (114 535 / worst 0.0528 m) and the
  whole-body inside samples to 358 814 (baseline 235 883), and raises the stretch to 14.85×.
- **Pairing a smaller radius with compliance 0 pulls the hem onto the rigid skinned height**
  (−0.009 / −0.018 / −0.009 m) and holds 8–34 % of the free particles within 1 cm of the thighs and
  40–49 % on the floor — still not the skirt on the lap — while the skin-layer inside samples rise
  up to 9× (218 815 / 89 842 / 76 279, worst depth 0.0748 / 0.0693 / 0.0753 m against 0.0510 m), the
  whole-body inside counts rise to 721 874 / 303 115 / 212 495, the edge stretch rises to
  21.22 / 20.55 / 17.48× with 544 / 425 / 402 edges over 2× (baseline 95) and 973–1 007 over 1.5×
  (baseline 376), and the lying drape floor falls to 53.77 / 50.35 / 45.01 %, all below the 57 %
  bar. The hard limit drags the cloth against the body capsules, and the collision projection
  stretches the mesh: the rigid skinned skirt shape is not itself collision-consistent at the
  seated pose.
- **Grounded `sit_floor` clip.** Raising the `sit_floor` pose from y −0.872 to −0.842 (+0.03 m) in a
  scratch copy of `tools/motionbricks-demo/generate.py` and regenerating `pose_puppet.json` with the
  MotionBricks model (two runs byte-identical; separate measurements in
  [motionbricks-demos.md](motionbricks-demos.md#grounded-sit_floor-pose_puppet-clip))
  lifts the humanis-default hips joint at frame 104 from 0.1196 to 0.1477 m (+0.028 m; finger tips
  −0.0089 → +0.0191 m, so the body sink −0.0296 m becomes −0.0016 m). The clip's smoothness, step
  boundary and foot depth are as good or better (max leg jump 10.04° @ 102 against 10.11°, foot dip
  5.6–15.7 cm against 7.3–17.3 cm, demo-clip-checks 13 pass / 7 fail / 4 n/a unchanged), and the
  T-1329 cloth numbers improve (skin-layer inside 17 771, whole-body 204 453, worst 0.0510 m @ 31,
  stretch 13.58× @ 35). **The seated drape still lies on the floor and its lap contact drops**
  (0.18 / 0.40 %, floor 85.39 / 86.93 %, hem −0.202 m): with the body above the floor the falling
  skirt stays beside the legs instead of settling over them, so the grounding alone does not solve
  the owner's complaint.

**Decision.** No lever fixes the seated skirt: every configuration that lifts the skirt off the
floor fails the lying drape floor guard (≤ 53.8 % against 57 %) and raises the skin-layer inside
counts and edge stretch, and the grounded clip lowers the seated lap contact to 0.2–0.4 %. No
production default is changed, the committed `pose_puppet.json`, media and sequence report are
unchanged, and the `sit_floor` pose in `generate.py` stays at −0.872. The `-vcSkinCompliance` /
`-vcSkinRadius` sweep switches and the effective-value report fields stay in the local rig. What
the numbers point to next is a seated-lap support: the cloth leaves the rigid skinned skirt for the
floor because nothing supports it over the gap beside the thighs, while clamping it to the skinned
skirt fights the body colliders; a collision-aware skin target, a seated-lap collider surface, or a
blend toward the skinned skirt at the seated hold is the next thing to measure.

## pose_puppet seated skirt: collision-material friction and a soft leash

seated-skirt floor and grounded sit_floor / skin-compliance left two mechanisms untouched: the local Obi rig assigns no
`ObiCollisionMaterial` to the cloth or to any collider, so every contact combines to Obi's
all-zero collision-material struct and is a frictionless normal projection, and the skin
constraint's radius (0.50 m) is larger than the measured displacement (0.17–0.34 m) while its
compliance (0.05) is 6480 after the solver divides it by the substep squared. This round adds
the sweep switches for the collision material (cloth, body capsules only, static and dynamic
friction apart, stickiness) and re-measures the seated drape with one variable at a time.
**No lever fixes the seated drape without failing a guard: the committed clip, media, sequence
report and production cloth configuration are unchanged.**

The research note is
[docs/research/garment-behavior.md](../research/garment-behavior.md); the tool side is the
"Cloth and body friction sweep" section of the
[unity-visual-check README](../../tools/unity-visual-check/README.md).

**Sweep switches (local rig, defaults off).** `-vcClothFriction <f>` puts an
`ObiCollisionMaterial` (static = dynamic = f) on the cloth actor; `-vcClothStaticFriction` /
`-vcClothDynamicFriction` set the pair apart; `-vcClothStickiness` / `-vcClothStickDistance`
the adhesion and its reach; `-vcBodyFriction <f>` puts the material on the body capsules only
(the cloth and the floor stay frictionless). The report carries the effective values
(`clothFriction`, `clothStaticFriction`, `clothDynamicFriction`, `clothStickiness`,
`clothStickDistance`, `bodyFriction`; NaN when unset). The skin-radius/compliance switches of
grounded sit_floor / skin-compliance are used for the leash row.

**Lever sweep.** Each row is one `-vcEvery 1000` run on humanis-default (`-vcSkirtCloth obi
-vcSpringBones on -vcSpringGravity 0.3 -job-worker-count 1`, the smoother pose_puppet clip data,
`-vcDirection 0.80,0.10,0.60 -vcDistance 5.6 -vcFollow xz`); the baseline row (new switches
unset) reproduces the grounded sit_floor / skin-compliance numbers exactly. Seated means are frames 60–140 and 270–340; the
drape numbers are the lying frames 152–259.

| config | seated lap / floor 60–140 | seated lap / floor 270–340 | drape lap / floor | skin inside / worst | stretch / >2× | hem lift @104 | mesh > 1 cm |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| baseline (no collision material) | 4.62 / 89.10 % | 2.29 / 90.28 % | 9.73 / 84.56 % | 24 103 / 0.0510 m | 13.58× / 95 | −0.174 m | 0 |
| `-vcClothFriction 0.30` | 2.79 / 88.09 % | 4.12 / 90.52 % | 5.67 / 84.78 % | 24 260 / 0.0742 m | 21.57× / 193 | −0.175 m | 49 |
| `-vcClothFriction 0.80` | 2.80 / 89.42 % | 2.68 / 90.39 % | 3.91 / 85.34 % | 21 312 / 0.0596 m | 16.90× / 259 | −0.174 m | 57 |
| `-vcClothFriction 1.50` | 30.69 / 0.86 % | 41.70 / 26.40 % | 39.71 / 23.17 % | 468 379 / 0.0756 m | 18.20× / 214 | −0.003 m | 314 |
| `-vcClothStaticFriction 1.50 -vcClothDynamicFriction 0.60` | 45.11 / 24.98 % | 51.56 / 34.23 % | 46.38 / 39.33 % | 131 755 / 0.0664 m | 37.16× / 177 | −0.050 m | 12 945 |
| `-vcSkinRadius 0.15 -vcSkinCompliance 0.0005` | 28.68 / 30.93 % | 32.84 / 47.50 % | 31.19 / 53.41 % | 105 107 / 0.0695 m | 24.67× / 147 | +0.001 m | 1 618 |

`stretch` is `clothMeshMaxEdgeStretchRatio` (20× bar), `mesh > 1 cm`
`meshSurfaceOverlapFreeDeeperThan1cm`, `skin inside` `bodyMeshSkinSurfaceInsideSamples`; the
whole-body inside count is 235 883 baseline and 207 813 / 267 729 / 922 737 / 672 794 / 368 207
in row order; mean solve 46.5–48.2 ms (50 ms bar). The drape bars are lap ≥ 35 % and floor ≥ 57 %:
the baseline meets the floor and not the lap, and no new row meets both.

Reading:

- **Friction is the switch, with a threshold between 0.8 and 1.5.** 0.3 and 0.8 leave the drape
  where it was (seated lap 2.8 %, hem −0.174 m) and cost stretch and mesh samples; 1.5 lifts the
  hem to its skinned height (−0.003 m) and holds the seated lap at 30.7 / 41.7 %. At 0.8 the
  slide is slower (lap by frame 104→112: 35 → 17 → 7 → 4 → 3 → 2 → 1 %, baseline 33 → 8 → 3 →
  2 %) but not stopped.
- **At 1.5 the hold is bought against the body:** skin-layer inside 19×, stretch 18.2×, mesh
  samples deeper than 1 cm 0 → 314, the lying floor share 23.2 % (the skirt stays on the legs
  when the character lies down). Static 1.5 / dynamic 0.6 holds further (45.1 / 51.6 %) at
  37.16× stretch and 12 945 mesh samples.
- **The soft leash** (radius 0.15 m, compliance 0.0005 = 64.8 after the 1/dt² scaling) is the
  graded form of the grounded sit_floor / skin-compliance clamp: hem at the skinned height (+0.001 m), seated lap
  28.7 / 32.8 %, but skin inside 4.4×, stretch 24.67×, mesh samples 1 618 and the lying floor
  share 53.4 % (below the 57 % bar). Radius 0.50 m is inert for every particle (0.17–0.34 m
  displacement) and the 0.005–0.02 compliance values of grounded sit_floor / skin-compliance were inert too.
- **A measurement caveat:** at frame 104 the thigh capsule bottom is −0.012 m (the clip's
  sit_floor sink) so the lap-contact test counts a ±5.25 cm floor strip beside the thigh; the lap
  fraction is an upper bound and the hem lift is the clean statement (see the research note).

**Decision.** No production default is changed, the committed clip, media and sequence report
are unchanged; the new sweep switches and report fields stay in the local rig. The seated
skirt's mechanism and the ranked hypotheses are in the research note; the next measurements are
the body-only friction, the stickiness switches, the friction values 0.8–1.5 and the combined
leash + friction + pelvis collider configuration.

## pose_puppet seated skirt: garment behaviour map, separated friction and region sticking

The owner's review of cloth-friction and leash ranked the per-vertex garment behaviour map as the key design
direction and asked for three separate small-scope experiments: **A** the behaviour map (pinned
waistband, leashed hip / upper thigh, free lower skirt / hem, with a continuous boundary ramp
and constraint-specific weight semantics), **B** static friction, dynamic friction and adhesion
separated, and **C** a region-limited positional sticking constraint on the knee / thigh. One
conceptual variable per row, never combined. **No production default is changed and the
committed clip data, media, sequence reports and production cloth configuration are unchanged.**
The research section is
[docs/research/garment-behavior.md](../research/garment-behavior.md#7-validation-round-behaviour-map-separated-contact-response-and-region-sticking-2026-12-30);
the tool switches and report fields are in the "Garment behaviour map, separated friction and
region sticking" section of the [unity-visual-check README](../../tools/unity-visual-check/README.md).

**Switches (local rig, defaults off).** `-vcBehaviourMap off|ramp|step` applies the map:
rest-height fraction h over the skirt's 0.627–0.878 m rest range; pin weight 1 on the 212-
particle waistband ring and a soft-pin ramp above h = 0.82 (146 pins, compliance 2.0–138.5 in the
ramp); leash weight 1 above h = 0.62 ramping to 0 at 0.42 (810 leashed / 391 ramp / 647 free,
mean 0.548); constraint semantics per constraint — skin radius 0.50 → 0.15 m and compliance
0.05 → 0.0005, pin compliance 2.0 / weight², distance compression slack (1 − mean edge weight) ×
rest length (0–0.0255 m), bend compliance 0.05 → 0.005 and max bending 0.08 → 0.02 (the distance
and bending weights are written to the solver's merged batches after the first step). `step`
uses the same weights with a hard boundary. `-vcObstacleFriction <f>` puts a friction material
on the floor and prop colliders only (separating cloth–floor from cloth–body contacts, which
`-vcBodyFriction` covers). `-vcRegionSticking on|off` enables the region-limited sticking pin on
the top-facing thigh band (upper-leg capsules, axial t 0.05–0.95) and knee collar (lower-leg
capsules, t 0.00–0.25), radial up component ≥ 0.2 and clearance ≤ 1 cm, offset recorded in the
capsule collider's local frame, compliance 0.001 (`-vcStickCompliance`), released past
`-vcStickRelease` 0.05 m from the target, when the limb rotates the held point out of the
top-facing region / axial band, or past `-vcStickMaxFrames` (0 = off). Every skirt-cloth report
now carries `constraintDiagnostics` (per group skin / pin / distance / bend / sticking:
active constraint ratio, active particle ratio, max / mean error, correction magnitude and
conflict share; definitions in the README and research note §7.1).

**Metric definitions.** `lap contact retention time` = frames from a hold's lap-contact peak to
the first frame below 1 % of free particles (`>N` = frames still ≥ 5 % after the peak when it
never falls below 1 %); `hem lift` = `hemMeanLiftByFrame` at frame 104 / 304 against the rigid
skinned hem; `stretch` = `clothMeshMaxEdgeStretchRatio`, **a geometric rest-length ratio of the
fine mesh edges (deformed / rest), not a constraint residual** (the distance residual is the
separate `constraintDiagnostics.distance.maxErrorM`); `skin inside` =
`bodyMeshSkinSurfaceInsideSamples` / worst depth; `mesh > 1 cm` =
`meshSurfaceOverlapFreeDeeperThan1cm`; transitions = frames 0–104 (sit down) and 327–384 (stand
up): mean lap / floor / hem and free-skirt-surface body-mesh penetration frames / samples.

**Runs.** Every row is one `-vcEvery 50` run of `pose_puppet` on `humanis-default` with the
smoother pose_puppet clip data and the seated-skirt floor camera flags (`-vcSkirtCloth obi -vcSpringBones on
-vcSpringGravity 0.3 -job-worker-count 1 -vcDirection 0.80,0.10,0.60 -vcDistance 5.6
-vcFollow xz`); the measurement is per clip frame regardless of the render stride. Reports and
logs are under the local artifacts, not committed. The baseline row reproduces cloth-friction and leash exactly
(seated lap 4.62 / 2.29 %, drape 9.73 / 84.56 %, skin 24 103, stretch 13.58×).

| config (one variable) | seated lap / floor 60–140 | seated lap / floor 270–340 | retention hold1 / hold2 | hem @104 / @304 | stretch / >2× | skin inside / worst | mesh > 1 cm | drape lap / floor | solve ms |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| baseline | 4.62 / 89.10 % | 2.29 / 90.28 % | 6 / 4 frames | −0.174 / −0.174 m | 13.58× / 95 | 24 103 / 0.0510 m | 0 | 9.73 / 84.56 % | 48.6 |
| `-vcBehaviourMap ramp` | 15.59 / 78.00 % | 15.97 / 77.98 % | >37 / >37 frames | −0.174 / −0.174 m | 22.19× / 279 | 18 204 / 0.0555 m | 38 | 17.55 / 77.88 % | 51.8 |
| `-vcBehaviourMap step` | 30.77 / 44.03 % | 41.58 / 49.99 % | >37 / >37 frames | −0.034 / −0.072 m | 17.71× / 138 | 91 247 / 0.0581 m | 727 | 41.08 / 47.67 % | 51.4 |
| `-vcClothStaticFriction 0 -vcClothDynamicFriction 1.5` | 30.69 / 0.86 % | 41.70 / 26.40 % | >69 / >19 frames | −0.003 / −0.020 m | 18.20× / 214 | 468 379 / 0.0756 m | 314 | 39.71 / 23.17 % | 49.8 |
| `-vcClothStaticFriction 1.5 -vcClothDynamicFriction 0` | 43.62 / 29.90 % | 49.99 / 37.74 % | >38 / >36 frames | −0.033 / −0.062 m | 50.23× / 242 | 118 369 / 0.0757 m | 11 989 | 45.24 / 42.03 % | 51.2 |
| `-vcClothStickiness 1.0 -vcClothStickDistance 0.02` | 0.02 / 0.51 % | 0.32 / 2.22 % | 1 / 1 frames | −0.209 / −0.221 m | 124.36× / 5 174 | 257 635 / 0.0358 m | 332 469 | 0.01 / 5.21 % | 65.6 |
| `-vcBodyFriction 1.5` | 30.70 / 0.83 % | 42.14 / 26.06 % | >69 / >36 frames | −0.003 / −0.019 m | 18.20× / 214 | 474 698 / 0.0756 m | 314 | 40.48 / 23.21 % | 49.5 |
| `-vcObstacleFriction 1.5` | 4.20 / 89.42 % | 3.80 / 90.41 % | 31 / 21 frames | −0.177 / −0.176 m | 13.58× / 95 | 16 592 / 0.0510 m | 6 | 7.72 / 84.19 % | 49.5 |
| `-vcRegionSticking on` (release 0.05) | 32.22 / 14.50 % | 40.31 / 18.35 % | >37 / >37 frames | −0.030 / −0.023 m | 20.35× / 225 | 58 239 / 0.0739 m | 3 060 | 45.57 / 31.02 % | 52.3 |
| `-vcRegionSticking on -vcStickRelease 0.02` | 3.53 / 88.91 % | 1.72 / 90.32 % | 7 / 3 frames | −0.174 / −0.174 m | 23.19× / 88 | 25 121 / 0.0694 m | 9 | 12.54 / 84.64 % | 49.0 |

The transition windows (sit down 0–104 / stand up 327–384; mean lap / floor / hem and free
skirt-surface body-mesh penetration frames / samples / worst depth):

| config | sit-down | stand-up |
| --- | --- | --- |
| baseline | 12.73 / 49.32 % / −0.143 m, 75 f / 9 458 s / 0.0510 m | 1.81 / 40.46 % / −0.286 m, 27 f / 4 149 s / 0.0169 m |
| behaviour map, ramp | 17.41 / 39.67 % / −0.147 m, 79 f / 10 099 s / 0.0555 m | 8.44 / 25.40 % / −0.285 m, 19 f / 373 s / 0.0178 m |
| behaviour map, step | 20.54 / 18.31 % / −0.069 m, 76 f / 7 520 s / 0.0581 m | 29.31 / 14.16 % / −0.145 m, 53 f / 56 330 s / 0.0426 m |
| dynamic-only 1.5 | 27.57 / 0.00 % / 0.032 m, 94 f / 153 220 s / 0.0734 m | 37.48 / 8.60 % / 0.015 m, 45 f / 79 935 s / 0.0382 m |
| static-only 1.5 | 36.15 / 14.41 % / −0.023 m, 93 f / 60 569 s / 0.0757 m | 41.78 / 10.36 % / −0.054 m, 58 f / 44 510 s / 0.0650 m |
| stickiness 1.0 / 0.02 | 28.45 / 0.39 % / −0.180 m, 40 f / 167 971 s / 0.0358 m | 0.00 / 0.01 % / −0.487 m, 0 f / 0 s / 0.0017 m |
| body-only 1.5 | 27.57 / 0.00 % / 0.032 m, 94 f / 153 220 s / 0.0734 m | 36.50 / 8.35 % / 0.020 m, 45 f / 80 003 s / 0.0385 m |
| obstacle-only 1.5 | 11.95 / 49.91 % / −0.143 m, 84 f / 11 188 s / 0.0510 m | 1.50 / 39.88 % / −0.287 m, 34 f / 3 390 s / 0.0220 m |
| region sticking on | 27.96 / 4.70 % / 0.007 m, 87 f / 24 368 s / 0.0739 m | 28.45 / 2.45 % / −0.003 m, 53 f / 4 476 s / 0.0362 m |
| region sticking, release 0.02 | 15.49 / 49.28 % / −0.138 m, 64 f / 11 023 s / 0.0694 m | 1.88 / 40.42 % / −0.288 m, 36 f / 4 498 s / 0.0169 m |

Reading:

- **A — the behaviour map is the first mechanism that keeps the lap for the whole hold.** The
  ramp row lifts the seated lap from 4.62 / 2.29 % to 15.59 / 15.97 % and never falls below
  9.84 / 7.95 % after the peak (baseline minimum 0.18 / 0.00 %), keeps the hem at its skinned-
  relative floor position (−0.174 m: the free hem still lies on the floor), lowers the skin-
  layer inside samples below baseline (18 204 against 24 103, worst 0.0555 m) and keeps the
  lying drape floor bar (77.88 % against 57 %). It still fails the stretch bar (22.19× against
  20×, 279 edges > 2×), the drape lap bar (17.55 % against 35 %) and adds 38 free mesh samples
  deeper than 1 cm; the solve mean is 51.8 ms (50 ms bar). **The boundary ramp matters:** the
  step row with the same weights holds more (30.77 / 41.58 %, peaks 77.2 / 70.1 %, minimum
  after peak 31.7 / 28.4 %) and stays under the stretch bar (17.71×), but costs 5× the skin
  samples (91 247), 19× the deep mesh samples (727), conflict up to 0.49 % and fails the lying
  drape floor bar (47.67 %).
- **B — the three contact roles are not interchangeable.** Dynamic-only 1.5 reproduces the
  cloth-friction and leash friction-1.50 row exactly (30.69 / 0.86 %, 41.70 / 26.40 %, skin 468 379, 18.20×,
  mesh 314, lying floor 23.17 %): with static equal to dynamic the static cone equals the
  dynamic cone, so that row was pure dynamic friction. Body-only 1.5 reproduces it within half a
  point (30.70 / 42.14 %, skin 474 698): the hold is a cloth–body contact response, not
  cloth–floor. Obstacle-only 1.5 leaves the skirt on the floor (4.20 / 3.80 %, stretch at
  baseline 13.58×) and only slows the fall (retention 31 / 21 frames against 6 / 4): floor
  friction drags. Static-only 1.5 grips harder (43.62 / 49.99 %, minimum after peak
  42.9 / 43.2 %) but costs 50.23× stretch, 11 989 deep mesh samples and 118 369 skin samples
  (distance error max 0.597 m, conflict 0.27 %). Stickiness 1.0 over 2 cm collapses the drape
  (lap 0.02 / 0.32 %, floor 0.5 / 2.2 %, stretch 124.36×, 332 469 deep mesh samples, solve
  65.6 ms): Obi's adhesion is a force with no contact-frame memory, not a positional holding
  constraint. **Stretch definition:** the stretch column is the geometric rest-length ratio of
  the fine edges, not a constraint residual; the distance residual is the separate
  `constraintDiagnostics.distance.maxErrorM` (baseline 0.158 m, dynamic-only 0.200 m,
  static-only 0.597 m).
- **C — region-limited sticking holds the lap, but its settings are not settled.** With the
  top-face region release the row keeps the lap for the whole hold (peaks 64.79 / 68.64 %,
  minimum after peak 37.29 / 27.75 %, seated 32.22 / 40.31 %), but fails the stretch bar by
  1.7 % (20.35×), the lying drape floor bar (31.02 % against 57 %), mesh > 1 cm (3 060), skin
  (58 239, worst 0.0739 m) and the solve bar (52.3 ms). The first pass without the top-face
  release (not in the table; 3 920 activations with 3 428 error releases, max hold 316 frames,
  mean 54.5, no region releases) let held points survive the whole clip and degraded stretch
  (24.20×), skin (105 456), mesh (15 210) and the stand-up transition (36 679 samples), so the
  pose-exit release is necessary; tightening the distance release to 0.02 m releases 1 857 of
  2 160 activations by error (mean hold 5.9 frames) and loses the lap (3.53 / 1.72 %, retention
  7 / 3 frames). A working value lies between 0.02 and 0.05 m.
- **Diagnostics.** Baseline exposes the dead constraint: skin active on 0.65 % of particle-
  frames (correction ~0), pin active on 100 % of constraints (mean error 0.066 m, correction
  2.5 mm), distance active on 4.54 % of constraints (max 0.158 m) and **bend active on 0.00 %**
  (its 0.08 m maxBending exceeds every bend deviation of the fine mesh). The map raises skin to
  14.15 % (ramp) / 16.79 % (step) and distance to 40.63 / 46.09 %, with bend still near inert
  (0.04 %); static-only raises distance conflict to 0.27 %, stickiness to 8.73 % and region
  sticking (release 0.05) has 0.53 % distance and 0.34 % sticking conflict.

**Decision.** No production default is changed, the committed clip data, media and sequence
reports are unchanged, and the new switches and diagnostics stay in the local rig. The behaviour
map is validated as the right direction (whole-hold lap retention, skin below baseline, lying
floor above the bar) but its values miss the stretch (22.19×) and drape-lap (17.55 %) guards; the
step ablation shows the boundary ramp is needed. Global dynamic/static friction and adhesion are
not standalone solutions, and the region-limited sticking constraint is validated as a mechanism
but needs release-tolerance tuning. The next measurements are single-variable: the map's leash
radius / compliance and ramp band, its bend/distance coupling, and the sticking release
tolerance between 0.02 and 0.05 m; each alone before any combination.

## Floor-clamp parkour re-render, `moving_chair` clamp check and behaviour-map single-variable sweeps

Three physics tracks were measured on 2026-12-30 under Unity 6000.7.0f1 (`OpenGLCore` on
`llvmpipe` via `xvfb-run`, `-job-worker-count 1`) and the `.NET` 10 suite: (1) sole-plane
`--floor-clamp` (`new ContactIkOptions { Enable = false, FloorClamp = true }`) evaluated on
`moving_chair` and `parkour`, (2) the single-variable behaviour-map, fine-mesh bend-scaling and
region-sticking sweeps named at the end of garment behaviour-map, and (3) a full 411-frame × 3-character
re-render of `parkour` for the adopted `--floor-clamp` pass.

### 1. Ground contact: `--floor-clamp` on `moving_chair` (rejected) and `parkour` (adopted)

In `.NET` (`FloorClampTests.FloorClampOnly_OnMotionBricksDemoClips_EliminatesSolePenetration`),
clamp-only reduces sole floor penetration to `<= 0.18 mm` across all three MotionBricks clips with
`0` hyperextended knee frames on `moving_chair` and `parkour`:

- `moving_chair` (280 frames): sole penetration `34.56 / 17.09 / 16.29 mm` (`humanis-default /
  Seed-san / Sakurada_Fumiriya`) → `0.08 / 0.00 / 0.18 mm` (`160 / 120 / 72` clamped frames), max
  joint rotation vs unclamped `10.23° / 9.65° / 9.77°`, leg segment direction change
  `5.38° / 5.13° / 5.27°` (≤ `10°`), added frame-to-frame jump `3.528° / 2.738° / 3.516°` (≤ `5°`).
- `parkour` (411 frames): sole penetration `28.36 / 17.69 / 17.67 mm` (`humanis-default @ 134 /
  Seed-san @ 117 / Sakurada_Fumiriya @ 119`) → `0.15 / 0.13 / 0.10 mm` (`216 / 171 / 164` clamped
  frames), max joint rotation vs unclamped `6.62° / 11.46° / 6.10°`, leg segment direction change
  `3.98° / 5.95° / 3.29°` (≤ `10°`), added jump `3.123° / 3.758° / 3.097°` (≤ `5°`).

**`moving_chair` Unity + Obi 7.2 guard check (`-vcEvery 1000`, `-vcSkirtCloth obi`, rejected).**
Lifting the feet onto `y = 0` while seated on the chair raises the thighs into the resting hands
and skirt on `humanis-default`, failing the ratified tiered cloth guards
([acceptance-guard-tiers.md](../research/acceptance-guard-tiers.md)): free capsule-surface samples
`> 1 cm` rise `43 → 181` (`+320.9 %`, Tier-2 FAIL; all proxy `> 1 cm` `52 → 347`, `+567.3 %`),
skin-layer inside samples rise `3 229 → 5 530` (`+71.3 %`, worst depth `0.0096 → 0.0456 m`, Tier-2
FAIL), whole-body inside rises `8 663 → 17 411` (`+101.0 %`), arm-overlap longest run rises
`19 → 25` frames (`+31.6 %`, Tier-2 FAIL), and max edge stretch rises `5.92× → 13.64×` (Tier-3
WARN). **Decision:** `--floor-clamp` is not adopted for `moving_chair`; its media and sequence
report remain unchanged.

**`parkour` full 411-frame re-render (`--floor-clamp`, `-vcSkirtCloth off`, adopted).** Clip data
regenerated with:

```sh
dotnet run --project tools/visual-clip-generator -c Release -- \
  --clip tools/visual-clip-generator/demo-clips/parkour.json \
  --characters Seed-san,humanis-default,Sakurada_Fumiriya --out <dir> --floor-clamp
```

and rendered at the committed camera (`-vcFollow z -vcDirection 1,0.10,0 -vcDistance 5.1
-vcStripes off -vcProps tools/visual-clip-generator/demo-clips/parkour.props.json -vcSpringBones on
-vcSpringGravity 0.3 -vcSkirtCloth off -job-worker-count 1`, 1920 × 1080, 4× MSAA, `Linear`):

| Character | `meshMinY` before (IK off) | `meshMinY` after (`--floor-clamp`) | Lift | Floor limit (`−0.020 m`) | Frame-0 pixels | Mean delta | Min viewport margin |
| --- | ---: | ---: | ---: | --- | ---: | ---: | ---: |
| `Seed-san` | `−0.02491 m @ 392` | `−0.01899 m @ 41` | `+5.92 mm` | **PASS** (`+1.01 mm` margin) | 76 997 | 0.977 | 0.131 @ 325 |
| `humanis-default` | `−0.02898 m @ 135` | `−0.01244 m @ 172` | `+16.54 mm` | **PASS** (`+7.56 mm` margin) | 63 962 | 0.768 | 0.138 @ 105 |
| `Sakurada_Fumiriya` | `−0.02807 m @ 327` | `−0.02059 m @ 321` | `+7.47 mm` | FAIL (`−0.59 mm` shoe-tip graze) | 64 211 | 1.068 | 0.140 @ 328 |

`SEQUENCE FAILURES` drops from `15` to `13` (a strict subset improvement: both `Seed-san` and
`humanis-default` clear the `−0.020 m` skinned-mesh floor bar, and `Sakurada_Fumiriya`'s `−28.07 mm`
landing sink at frame 327 is eliminated, leaving `−20.59 mm` at frame 321 plus the `12` far-prop
margin entries at frames 1 and 409); `0` magenta pixels on every character; spring-bone maxima
unchanged on `Seed-san` (`65.64° @ 299`) and `Sakurada_Fumiriya` (`64.09° @ 121`) and
`79.74° @ 309` / `0.250 m @ 180` on `humanis-default`. Committed artifacts refreshed:

- `docs/validation/unity-visual/motionbricks-parkour.gif` — `4 820 639` bytes (`4.82 MB`,
  `720 × 360`, 20 fps, 40 colours, 273 frames, crop `x = 616`; sha256
  `a6c340f07f3ad2c77b85570cc020fda3038d4ff41df65bfed812b3a12c721291`).
- `docs/validation/unity-visual/motionbricks-parkour.sequence-report.json` — sha256
  `1f9d60daeda281ab191641ffe2dad710aec900e8c1f7875824473771342f4316` (the companion 1080p MP4 of
  that render, `2 423 924` bytes, was removed in demo media rebuild).

### 2. Seated-skirt behaviour-map, fine-mesh bend and sticking-release sweeps (`pose_puppet`, local Obi 7.2)

Ten default-off (`NaN`) single-variable override flags (`-vcMaxBending`, `-vcBendCompliance`,
`-vcBehaviourLeashRadius`, `-vcBehaviourLeashCompliance`, `-vcBehaviourLeashBottom`,
`-vcBehaviourLeashTop`, `-vcBehaviourPinBottom`, `-vcBehaviourDistanceMinSlack`,
`-vcBehaviourMaxBending`, `-vcBehaviourBendCompliance`) were swept on the 385-frame `pose_puppet`
clip (`humanis-default`, `-vcEvery 50`, same flags as garment behaviour-map); full tables and constraint
diagnostics are in [docs/research/garment-behavior.md](../research/garment-behavior.md) section 7.7:

- **Fine-mesh bend sagitta scaling.** Obi 7.2's `BurstBendConstraintsBatch` measures centroid
  sagitta `(2/3) |p3 − (p1 + p2) / 2| <= (2/3) L <= 0.0173 m` on unstretched `0.0106..0.026 m`
  edges (`0.0120 m` typical), explaining why `maxBending = 0.08 m` (`0.00 %` active) and `0.02 m`
  (`0.04 %` active) were inert. `-vcMaxBending 0.004` alone wakes bend on `7.39 %` of
  particle-frames, extends lap retention `6 / 4 → 32 / 23` frames and reduces skin inside
  `24 103 → 22 591` (`1` free sample `> 1 cm`); `-vcBehaviourMap ramp -vcBehaviourMaxBending 0.002`
  wakes bend on `22.00 %` of particle-frames and reduces the map's stretch `22.19× → 17.90×`
  (`279 → 129` edges `> 2×`).
- **Behaviour-map single-variable tuning.** Four independent edits clear the `20×` stretch bar:
  `-vcBehaviourLeashCompliance 0.002` (`18.72×`, `78` edges `> 2×`), `-vcBehaviourLeashRadius 0.22`
  (`18.60×`, skin worst improved `0.0510 → 0.0446 m`), `-vcBehaviourPinBottom 1.0` (`18.26×`), and
  `-vcBehaviourMaxBending 0.002` (`17.90×`). Restoring full compression slack
  (`-vcBehaviourDistanceMinSlack 1.0`) worsens stretch to `24.35×`. Lowering the ramp band to
  `[0.22, 0.48]` or `[0.28, 0.52]` clears the `35 %` drape-lap bar (`41.64 %` / `40.84 %`) and
  stretch (`18.10×`) but drops lying `drapeFloor` to `46.43 %` / `46.92 %` (`sum = 87.76 % < 92 %`
  due to the `12.24 %` thigh-to-floor vertical bridge) and raises free `> 1 cm` to `1 106–1 120`.
- **Best overall candidate and decision.** `-vcBehaviourMap ramp -vcBehaviourLeashCompliance 0.002`
  holds seated lap (`12.34 / 13.70 %`, retention `>37 / >25` frames), clears stretch (`18.72× <=
  20×`), eliminates all `38` free capsule overlaps `> 1 cm` (`0` free `> 1 cm`, `0.00 %` conflict
  across all five constraint groups), cuts skin-layer inside by `25.7 %` (`24 103 → 17 898`), keeps
  lying `drapeFloor` at `77.01 %`, and solves in `48.6 ms` on a quiet host (`56.3 ms` under 3-way
  parallel load; simulation fields bit-identical). Under the ratified tiered guards it still misses
  lying `drapeLap` (`19.07 % < 35 %`), total proxy `> 1 cm` (`4 → 11`, pinned waistband) and
  `skinWorst` (`0.0510 → 0.0526 m`, `+1.6 mm`). Region sticking at `-vcStickRelease 0.030 / 0.035 /
  0.040` similarly clears `20×` stretch at `0.030` (`19.37×`) and `0.035` (`19.63×`, skin `21 481`
  below baseline) while adding `462–2 097` free overlaps `> 1 cm` and missing `57 %` lying floor.
  All Obi cloth switches therefore remain default-off and `tools/unity-visual-check` was verified
  to compile and pass `SkirtLookup.Run` (`exit 0`) in a clean checkout without Obi.

## Tip demo media rebuild and stale imagery prune

On 2026-12-30 the three non-parkour README demos were regenerated and re-rendered at the tip
(`parkour` stays at its floor-clamp & behaviour-map sweep render), using Unity 6000.7.0f1 (`OpenGLCore` on `llvmpipe` via
`xvfb-run`, `-vcSpringBones on -vcSpringGravity 0.3 -vcSkirtCloth obi -job-worker-count 1`):

- **Walk demo** (`soma_walk_demo`, 91 frames × 3 characters, `--contact-ik` into
  `Assets/VisualCheckDataDemo`, 4.2 m camera, crop `x = 639`): exit 0 (`failures: []`),
  `meshMinY` `−0.000375 m @ 50` (`Seed-san`) / `−0.003877 m @ 5` (`humanis-default`) /
  `−0.005855 m @ 5` (`Sakurada_Fumiriya`), Obi cloth `250` surface overlaps (`9 > 1 cm`, worst
  `0.0112 m @ 14`), skin-layer inside `746`, solve mean `36.11 ms/frame`. All four encoded walk
  files reproduced byte-identically: `docs/media/demo-walk.gif` (`4,787,177` bytes, sha256
  `7f7696d89e13ef584eb57bf2ead5dbabb002f76bb81b0d4084e7760993d7da5f`), `demo-walk-single.gif`
  (`1,825,780` bytes, sha256 `4b7d8951e5665b35dfcd4b765dbbfb2907db3835e28a58e7e83f0cc7580e8294`),
  `demo-walk.mp4` (`712,005` bytes, sha256
  `653d0d5b5f0287c54f08d056f026f5c0badec6ecb63a241e410d0a17c7ed535a`), `demo-walk-poster.png`
  (`384,054` bytes, sha256 `eb0714f1fe4c1f9e302f284a94ecaca569dc7d7b25fbf2860ec46289e0db0b82`).
- **`pose_puppet`** (385 frames × 3 characters, `--floor-clamp`, 5.6 m follow-XZ camera, crop
  `x = 672`): exit 1 (`3` mesh-floor failures: `−0.6301 @ 177` / `−0.0870 @ 41` / `−0.0592 @ 207`),
  every physics and cloth field reproduces smoother pose_puppet (`100` surface overlaps, `4 > 1 cm`, skin-layer
  inside `24 103`, whole-body `235 883`, drape lap `9.73 %` / floor `84.56 %`, stretch `13.58×`,
  solve mean `47.52 ms/frame`). Refreshed
  `docs/validation/unity-visual/motionbricks-pose-puppet.gif` (`4,948,549` bytes, `960 × 480`,
  20 fps, 48 colours, 256 frames, sha256
  `8fea539d4cea39fe6ed05adafecf69c1997c5e9086e4d686a88ddcf69c0b9efe`) and
  `motionbricks-pose-puppet.sequence-report.json` (sha256
  `136c2c566a9c79985d50eafc66751688b65f6c45eb3af48cc80c626ac499c5f8`).
- **`moving_chair`** (280 frames × 3 characters, unclamped, 5.1 m fixed camera with stripes and
  `moving_chair.props.json`, crop `x = 559`): exit 1 (`2` mesh-floor failures: `−0.0364 @ 118` /
  `−0.0211 @ 163`), every physics and cloth field reproduces fine-mesh cloth/layer-split (`1 045` surface
  overlaps, `52 > 1 cm`, arm run `19` frames, stretch `5.92×`, prop/floor `119`, whole-body `8 663`,
  skin-layer inside `3 229`, solve mean `39.74 ms/frame`). `docs/validation/unity-visual/motionbricks-moving-chair.gif`
  reproduced byte-identically (`4,764,776` bytes, `960 × 480`, 20 fps, 48 colours, 186 frames,
  sha256 `17debb141c49ea81cd4326aa1a29cd50d96b9a794f3a8aac06b9a4b8cc83847f`), and
  `motionbricks-moving-chair.sequence-report.json` was refreshed to the tip report schema (sha256
  `587930b90c32fea1ca1992748203c8ade83f746b64dd53397b8bd479d46c88e6`).

All 32 non-README media files under `docs/` (the 11 shader-comparison images and their README,
the 3 MotionBricks MP4s, the 8 cloth debug PNGs, the 8 penetration diagnostic PNGs and the 2
collision-profile before/after PNGs) were removed from the repository, leaving only the seven
README media files while preserving all measured tables and JSON reports.

## Floor-clamp thigh-rotation guard `pose_puppet` re-render

After adding the `6°` thigh-rotation guard with minimal vertical root lift to
`ContactIkOptions.FloorClamp` (`src/VrmSomaRetarget/Retarget/FootContactSolver.cs`, `docs/MATH.md`
§11.8), `pose_puppet` was regenerated (`--floor-clamp`, 385 frames × 3 characters) and re-rendered
with the committed Unity 6000.7.0f1 sequence recipe (`-vcDirection 0.80,0.10,0.60 -vcDistance 5.6
-vcFollow xz -vcStripes off -vcSpringBones on -vcSpringGravity 0.3 -vcSkirtCloth obi
-job-worker-count 1`, crop `x = 672`, 1920 × 1080, 4× MSAA, `Linear`).

| Character | `meshMinY` before | `meshMinY` after | Min viewport margin | Frame-0 pixels | Mean delta | Magenta pixels |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| `Seed-san` | `−0.630114 m @ 177` | `−0.630114 m @ 177` | `0.1318 @ 95` | 79 557 | 0.5731 | 0 |
| `humanis-default` | `−0.087048 m @ 41` | `−0.080807 m @ 209` | `0.1217 @ 236` | 59 756 | 0.3111 | 0 |
| `Sakurada_Fumiriya` | `−0.059196 m @ 207` | `−0.059196 m @ 207` | `0.1016 @ 235` | 67 030 | 0.3370 | 0 |

Exit 1 with the same 3 clip-floor failures (`humanis-default`'s sit-down sink `−0.0870 m @ 41` is
eliminated; its remaining worst dip is `−0.0808 m @ 209` during lying).

**Obi 7.2 skirt cloth on `humanis-default` (default Obi settings unchanged):**

| Metric | demo media rebuild (pre-fix) | floor-clamp thigh-guard (6° guard) |
| --- | ---: | ---: |
| Seated lap contact, frames 60–140 / 270–340 | `4.62 %` / `2.29 %` | **`28.59 %` / `30.08 %`** |
| Seated floor contact, frames 60–140 / 270–340 | `89.10 %` / `90.28 %` | `40.62 %` / `48.14 %` |
| Lying drape lap / floor contact (frame 200) | `9.73 %` / `84.56 %` | **`29.08 %` / `57.36 %`** |
| Hem mean lift at `sit_floor` frames 104 / 304 | `−0.1740 m` / `−0.1738 m` | **`−0.0580 m` / `−0.0543 m`** |
| Hem max lift (`hemMaxLiftM`) | `+0.2292 m @ 36` | **`+0.0335 m @ 0`** |
| Capsule proxy surface overlaps (total / `> 1 cm` / free `> 1 cm`) | `100` / `4` / `4` | **`69` / `1` / `1`** |
| Cloth mesh max edge stretch (edges `> 1.5×` / `> 2×`) | `13.58× @ 35` | **`10.88× @ 323`** (`56` / `10`) |
| Arm proxy overlaps / longest run | — | `6` / `3` frames |
| Prop/floor overlaps (free, worst) | — | `624` (`0.0141 m @ 238`) |
| Body-mesh skin-layer inside (worst) | `24 103` (`0.0510 m`) | `390 994` (`0.0660 m @ 42`, `372 179` in both layers) |
| Whole-body mesh inside (`bodyMeshSurfaceInsideSamples`) | `235 883` | `1 023 979` |
| Solve mean / max ms per frame | `47.52 ms` | `47.86 ms` / `65.35 ms @ 3` |

Note on body-mesh inside counts: in demo media rebuild the front skirt tunneled behind the thighs at frames
35–44 and spent the seated and lying phases hanging on the floor behind the hips, away from the
thigh skin mesh; with the fix the front skirt stays draped over the front thighs and lap across
`sit_floor` (104, 304), `lying` (200), `knees_up` (45, 323) and `one_leg` (384), which brings the
front apron/skirt mesh against the upper-thigh/pelvis skin+cloth double-layer (`372 179` of
`390 994` samples = `95.2 %` lie in `bodyMeshSurfaceInsideBothLayersSamples`) while capsule proxy
overlaps drop `100 → 69` (`> 1 cm`: `4 → 1`). Visual inspection of both 1080p renders and the
encoded 3-up GIF frames (`knees_up`, `sit_floor` #1, `lying`, `sit_floor` #2, `one_leg`) confirms
zero backward leg drift and the front skirt remaining cleanly on the front of the thighs throughout.

Committed artifacts refreshed:

- `docs/validation/unity-visual/motionbricks-pose-puppet.gif` — `4,922,407` bytes (`4.92 MB`,
  `960 × 480`, 20 fps, 48 colours, 256 encoded frames, crop `x = 672`; sha256
  `cb72be85509f3fda5b891e9b12ffc07476a5a029b4cc8c952b5e1b3e32a480cd`).
- `docs/validation/unity-visual/motionbricks-pose-puppet.sequence-report.json` — `1,140,639` bytes
  (sha256 `0dcbfb9285beb1eec0b45a0a2ddafcfc24a6f5fe4638d00c753c23b927bc6270`).

## SOMA-30 → SOMA-77 relaxed-hand expansion and four-demo re-render (2026-12-30)

After adding the SOMA-30 → SOMA-77 expansion layer (`Soma77Pose`, `Soma77Clip`, `Soma77Adapter`
following Kimodo's `to_SOMASkeleton77` template fill with Apache-2.0 `relaxed_hands_rest_pose.npy`,
commit `e1c219c`, SHA-256 `64a3828e0d1ef1f1de8228c74eba8040c0810d898169f1892d8997a213b2b64c`) and
direct 30-finger VRM retargeting (`--soma77` in `visual-clip-generator` and `retarget-cli`), all
four README demo datasets were regenerated with `--soma77` and re-rendered in Unity 6000.7.0f1
(`OpenGLCore` on `llvmpipe` via `xvfb-run`, `-vcSpringBones on -vcSpringGravity 0.3 -job-worker-count 1`)
at their recorded cameras and cloth settings (`-vcSkirtCloth obi` on walk, `pose_puppet` and
`moving_chair`; `-vcSkirtCloth off` on `parkour`).

### Finger-angle measurements (before vs after `--soma77`)

Across all four clips (`soma_walk_demo`, `pose_puppet`, `moving_chair`, `parkour`) and all three
demo characters (`Seed-san`, `humanis-default`, VRM 0.x `Sakurada_Fumiriya`), all 30 VRM finger
bones move from flat T-pose rest (`0.00°`) to the constant template-driven relaxed curls (frame-to-frame
range `<= 0.0004°`; non-finger body joints agree with the SOMA-30 retarget to `<= 0.001°` IK-off
and `<= 0.056°` under `--contact-ik` from the 6-decimal BVH vs 5-decimal SOMA-30 rest-offset
rounding):

| Metric (30 VRM finger bones) | Before (SOMA-30) | After (SOMA-77 `--soma77`) |
| --- | ---: | ---: |
| Min local bend from rest | `0.00°` | `6.34°` (`leftLittleIntermediate`) |
| Mean local bend from rest | `0.00°` | `16.33°` |
| Max local bend from rest | `0.00°` | `34.22°` (`leftRingIntermediate`) |
| Left thumb (`Metacarpal / Proximal / Distal`) | `0.00° / 0.00° / 0.00°` | `11.53° / 13.05° / 8.77°` |
| Right thumb (`Metacarpal / Proximal / Distal`) | `0.00° / 0.00° / 0.00°` | `6.49° / 15.94° / 12.69°` |
| Left proximal knuckles (`Index / Middle / Ring / Little`, incl. palm metacarpal fold) | `0.00°` | `14.13° / 22.93° / 14.77° / 19.72°` |
| Right proximal knuckles (`Index / Middle / Ring / Little`, incl. palm metacarpal fold) | `0.00°` | `9.13° / 16.23° / 20.71° / 27.42°` |
| `three-vrm` playback error across all joints incl. fingers (`VisualCheckDataDemo`) | — | `1.23e-6` / `1.75e-6` / `1.67e-6 m` (`Seed-san` / `humanis-default` / `Sakurada_Fumiriya`; bar `1e-5 m`) |

### Unity sequence-render measurements (all four demos)

| Clip | Options | Exit / failures | `meshMinY` (Seed / humanis / Sakurada) | Min viewport margin | Magenta | `humanis-default` Obi cloth / spring summary |
| --- | --- | --- | --- | --- | ---: | --- |
| `walk` (91 f) | `--contact-ik --soma77`, `-vcSkirtCloth obi`, 4.2 m | `0` / `0` | `−0.000375 @ 5` / `−0.003877 @ 5` / `−0.005855 @ 5` | `0.0306` / `0.0455` / `0.0392` | `0` | `261` proxy overlaps (`19 > 1 cm`, worst `0.0120 m @ 14`), skin inside `375` (was `746`, worst `0.0055 m @ 60`), stretch `1.57×`, solve `35.90 ms/f`, `syncStaleReads 0` |
| `pose_puppet` (385 f) | `--floor-clamp --soma77`, `-vcSkirtCloth obi`, 5.6 m | `1` / `3` floor | `−0.630115 @ 177` / `−0.080807 @ 209` / `−0.059196 @ 207` | `0.1318` / `0.1217` / `0.1016` | `0` | `84` proxy overlaps (**`0 > 1 cm`**, was `1`), skin inside `388 809` (was `390 994`, `368 650` both layers), stretch `12.22×`, arm overlaps `25` (run `5`), prop free `745` (`0.0219 m @ 337`), solve `47.80 ms/f`, `syncStaleReads 0` |
| `moving_chair` (280 f) | `--soma77` (unclamped), `-vcSkirtCloth obi`, 5.1 m | `1` / `2` floor | `−0.019782 @ 55` / `−0.036449 @ 118` / `−0.021146 @ 163` | `0.0860` / `0.0877` / `0.0769` | `0` | `1 213` proxy overlaps (**`37 > 1 cm`**, free **`30`**, was `52` / `43`), arm run `18` (was `19`), skin inside `3 310` (worst `0.0087 m`, was `0.0096 m`), stretch `6.23×`, prop free `149`, solve `40.17 ms/f`, `syncStaleReads 0` |
| `parkour` (411 f) | `--floor-clamp --soma77`, `-vcSkirtCloth off`, 5.1 m | `1` / `13` (`1` floor + `12` far-prop) | `−0.018989 @ 41` / `−0.012437 @ 172` / `−0.020594 @ 321` | `0.1310` / `0.1384` / `0.1397` | `0` | VRM spring-bone skirt: `79.74° @ 309`, tail displacement `0.250 m @ 180` (unchanged) |

### Refreshed committed media and reports

| Artifact | Size (bytes) | Dimensions / frames | SHA-256 |
| --- | ---: | --- | --- |
| `docs/media/demo-walk.gif` | `4,757,716` | `960 × 480`, 90 f @ 30 fps | `559d431d8887190759412ef8872581038f35c1f03e14b5ccd652a4c048d10ec4` |
| `docs/media/demo-walk-single.gif` | `1,817,316` | `960 × 540`, 90 f @ 30 fps | `0d0136f049d45d28e4a293394a48e20851bdd0792d6203f38017cb0f9f803a7f` |
| `docs/media/demo-walk.mp4` | `700,379` | `1920 × 1080`, 90 f @ 30 fps | `8dbc4cce61a4b639f50700d6781ccc6ee48cb52c0dc4b40e6e9ff8223ee0bbc9` |
| `docs/media/demo-walk-poster.png` | `383,018` | `1440 × 720`, frame 0 | `91c54d8aee007c1c770d9d9198fda7d5a1f53f5163634bdac8a38349a2651de2` |
| `docs/validation/unity-visual/motionbricks-pose-puppet.gif` | `4,895,788` | `960 × 480`, 256 f @ 20 fps, 48 colours | `c98b2eab8e883e91fdf195de397b8b045c102162dbbb35a9b174cf1cc51a2007` |
| `docs/validation/unity-visual/motionbricks-moving-chair.gif` | `4,731,032` | `960 × 480`, 186 f @ 20 fps, 48 colours | `11d4038ef9f02e2cd60f3d63a1a254cc166058ac9ce0f4b52824488614c4f3ed` |
| `docs/validation/unity-visual/motionbricks-parkour.gif` | `4,797,053` | `720 × 360`, 273 f @ 20 fps, 40 colours | `ad9988e151af354e2e848cee1c2c120b0a9050573e75404fdbd626ce6c7a0c1b` |
| `docs/validation/unity-visual/motionbricks-pose-puppet.sequence-report.json` | `1,146,072` | 385 frames | `4f2519fbbeecd08e4190e38ac0d1f4cde5e0130b466788822260b2077943d8bd` |
| `docs/validation/unity-visual/motionbricks-moving-chair.sequence-report.json` | `738,455` | 280 frames | `88b5f14d5839793fe113c90dad2cc02c479e7a1ba3e8ec72b280495e96b0a18d` |
| `docs/validation/unity-visual/motionbricks-parkour.sequence-report.json` | `177,415` | 411 frames | `2046587e6b9cf970b9da9d67435db8ec00416f0b619f698b4df3da6a2ba51d62` |

## Re-authored demo target poses and four-demo re-render (2026-12-31)

All four demo target-pose sets (`walk`, `pose_puppet`, `moving_chair`, `parkour`) were re-authored
and regenerated (`tools/visual-clip-generator/DemoClip.cs`, `tools/motionbricks-demo/generate.py`),
retargeted with their per-clip defaults (`--contact-ik --soma77` for `walk`, `--floor-clamp --soma77`
for `pose_puppet` and `parkour`, `--soma77` unclamped for `moving_chair`), and re-rendered at 1080p
in Unity `6000.7.0f1` (`OpenGLCore` / `llvmpipe` via `xvfb-run`, `-vcSpringBones on -vcSpringGravity 0.3 -job-worker-count 1`).
Detailed per-demo before/after records live in
[walk.md](walk.md), [pose-puppet.md](pose-puppet.md), [moving-chair.md](moving-chair.md), and
[parkour.md](parkour.md).

### Unity sequence-render measurements (2026-12-31)

| Clip | Options | Exit / failures | `meshMinY` (Seed / humanis / Sakurada) | Min viewport margin | Magenta | `humanis-default` Obi cloth / spring summary |
| --- | --- | --- | --- | --- | ---: | --- |
| [`walk`](walk.md) (91 f) | `--contact-ik --soma77`, `-vcSkirtCloth obi`, 4.2 m | `0` / `0` | `-0.0004 @ 5` / `-0.0039 @ 5` / `-0.0059 @ 5` | `0.0306` / `0.0455` / `0.0392` | `0` | `277` proxy overlaps (**`7 > 1 cm`**, was `19`, worst `0.0115 m @ 14`), `0` arm overlaps, skin inside **`158`** (was `375`, `0` free, worst `0.0055 m @ 58`), stretch **`1.55×`**, solve `38.27 ms/f`, `syncStaleReads 0` |
| [`pose_puppet`](pose-puppet.md) (365 f) | `--floor-clamp --soma77`, `-vcSkirtCloth obi`, 5.6 m | `1` / `3` floor | `-0.6143 @ 182` / `-0.0555 @ 235` / `-0.0442 @ 211` | `0.1252` / `0.1140` / `0.1025` | `0` | **`22`** proxy overlaps (was `84`, **`0 > 1 cm`**, worst `0.0029 m @ 34`), **`0`** arm overlaps (was `25`, `0` crossings), prop free **`37`** (`0.0042 m @ 90`, was `745`), stretch **`3.57×`** (was `12.22×`), skin inside `324,428` (`312,437` both layers), drape `94` f (`28.20%` lap / `57.00%` floor), solve `44.65 ms/f`, `syncStaleReads 0` |
| [`moving_chair`](moving-chair.md) (293 f) | `--soma77` (unclamped), `-vcSkirtCloth obi`, 5.1 m | `1` / `3` floor | `-0.0202 @ 219` / `-0.0408 @ 130` / `-0.0224 @ 175` | `0.0831` / `0.0864` / `0.0742` | `0` | `1,812` proxy overlaps (`561 > 1 cm`, free `215`, worst `0.0375 m @ 271`), arm overlaps `1,074` (run `30`, `35` crossings), prop free **`905`** (**`0.0103 m @ 112`**, was `5,228`), skin inside `3,698` (`0.0185 m @ 280`, `0 > 2 cm`), stretch `14.33×` (`51` / `28` edges), solve `40.03 ms/f`, `syncStaleReads 0`; `0` prop collisions and `0` air failures on all 4 subjects, look-at-chair anticipation before Chair A & B |
| [`parkour`](parkour.md) (394 f) | `--floor-clamp --soma77`, `-vcSkirtCloth off`, 6.2 m | `1` / `14` (`2` floor + `12` far-prop) | `-0.0245 @ 154` / `-0.0130 @ 146` / `-0.0488 @ 154` | `0.1788` / `0.1373` / `0.0350` | `0` | VRM spring-bone skirt: `116.17° @ 316`, tail displacement `0.352 m @ 324`; **0 vault-box centreline hits on all 3 VRM characters** (`0` leg hits on SOMA) |
| [`dynamic`](dynamic.md) (257 f) | `--floor-clamp --soma77`, `-vcSkirtCloth off`, 6.4 m (`xz`) | `1` / `3` (`2` floor + `1` hurdle margin `0.0069`) | `-0.0403 @ 190` / `-0.0108 @ 188` / `-0.0411 @ 189` | `0.1779` / `0.1791` / `0.1099` | `0` | VRM spring-bone skirt: `120.61° @ 94`, tail displacement `0.360 m @ 80`; `0` failures on `humanis-default` |

### Refreshed committed media and reports (2026-12-31)

| Artifact | Size (bytes) | Dimensions / frames | SHA-256 |
| --- | ---: | --- | --- |
| `docs/media/demo-walk.gif` | `4,787,020` | `960 × 480`, 90 f @ 30 fps, crop `x = 639` | `12db347d4266d1ad6d02921aab1c935f3d11eea2ae4560a4b3d9b756276fffe8` |
| `docs/media/demo-walk-single.gif` | `1,822,082` | `960 × 540`, 90 f @ 30 fps | `61059109d15483d793a7c0edc75110aacd3696019e096eea94a75e481acf5408` |
| `docs/media/demo-walk.mp4` | `703,750` | `1920 × 1080`, 90 f @ 30 fps | `402a1430984cb1b8475a695389fabfa84660e67f05c5d33ab528f16254e77333` |
| `docs/media/demo-walk-poster.png` | `384,370` | `1440 × 720`, frame 0 | `d1c7fcf299a5cd2559d07ff73561d47e9f0a35f680a142290d73bd553f471530` |
| `docs/validation/unity-visual/motionbricks-pose-puppet.gif` | `4,794,124` | `960 × 480`, 243 f @ 20 fps, 48 colours, crop `x = 699` | `b5ce4f5d3921f3c5a2df96f976d0824ecdbe8c9be12cfe4ed74135a57c6b8843` |
| `docs/validation/unity-visual/motionbricks-moving-chair.gif` | `4,995,456` | `960 × 480`, 195 f @ 20 fps, 40 colours, crop `x = 565` | `94a28c96ffba5f35820b7fce49e1339ec26147c50642d7f4358e6d5c83b403ad` |
| `docs/validation/unity-visual/motionbricks-parkour.gif` | `3,713,814` | `720 × 360`, 262 f @ 20 fps, 40 colours, crop `x = 590` | `704e5823674c34fd238b60ce1e4bdc616be6ac08b73fb1dbf33e90d3e4b7eab3` |
| `docs/validation/unity-visual/motionbricks-pose-puppet.sequence-report.json` | `1,078,860` | 365 frames | `f3efaa5cb5f488048c8bb843d1812b60211fe2e9f8f9942f379d6fa52350390a` |
| `docs/validation/unity-visual/motionbricks-moving-chair.sequence-report.json` | `915,976` | 293 frames | `a2afbc8505157127df7c4ea3030c67899db32596ce743eaaba4657644aff9b5d` |
| `docs/validation/unity-visual/motionbricks-parkour.sequence-report.json` | `178,870` | 394 frames | `e47660d00a10b33e14f6fbcb3902730fa4070c7081c84c56477e0c6215293039` |
| `docs/media/motionbricks-dynamic.gif` | `4,846,138` | `960 × 480`, 171 f @ 20 fps, 64 colours, crop `x = 600` | `709643953a3060239590eb40d82be4c728a4f82e23e5f07af5fb72d3fb260bd1` |
| `docs/validation/unity-visual/motionbricks-dynamic.sequence-report.json` | `178,334` | 257 frames | `5e70d5e5ce566ffa77e986d334484c217daf0384046fec9b2b572c25567ad794` |


