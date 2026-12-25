# Unity visual validation

Measured on 2026-12-25 in a headless Unity project (`tools/unity-visual-check`): the same retargeted
clip is applied to three VRM characters of different proportions and both VRM versions, rendered,
and measured against the numbers this library predicts. It is the first measurement at **Level 3**
of [docs/MATH.md](../MATH.md) §11.0 (perceptual animation quality), and it is kept separate from the
Level 1–2 results: it measures geometry, contact and pixels in an engine, not naturalness. The
limits of that claim are stated under ["What it shows and does not show"](#what-it-shows-and-does-not-show).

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
| Report | [`report.json`](unity-visual/report.json) (all tables below are read from it); 15 PNG frames |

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

Each capture frame is rendered twice into the same 1280 × 720 image space: the five per character
show the poses at rest (frame 3), arm raise (15), head nod (30), knee lift (46) and root step (56).
Character pixels are counted against a character-free reference render of the same camera; "magenta"
counts missing-material pixels.

| Character | capture | frame | PNG | character pixels | share | bbox x / y (px) | border | magenta | pose vs rest (°) |
| --- | --- | ---: | --- | ---: | ---: | --- | --- | ---: | ---: |
| Seed-san | rest | 3 | [`Seed-san_rest.png`](unity-visual/Seed-san_rest.png) | 43 760 | 4.75 % | 396–937 / 103–556 | no | 0 | 0 |
| Seed-san | arm raise | 15 | [`Seed-san_arm_raise.png`](unity-visual/Seed-san_arm_raise.png) | 43 754 | 4.75 % | 396–937 / 103–627 | no | 0 | 70 |
| Seed-san | head nod | 30 | [`Seed-san_head_nod.png`](unity-visual/Seed-san_head_nod.png) | 43 576 | 4.73 % | 396–937 / 103–545 | no | 0 | 42 |
| Seed-san | knee lift | 46 | [`Seed-san_knee_lift.png`](unity-visual/Seed-san_knee_lift.png) | 43 032 | 4.67 % | 396–937 / 103–556 | no | 0 | 70 |
| Seed-san | root step | 56 | [`Seed-san_root_step.png`](unity-visual/Seed-san_root_step.png) | 45 456 | 4.93 % | 412–971 / 87–554 | no | 0 | 45 |
| humanis-default | rest | 3 | [`humanis-default_rest.png`](unity-visual/humanis-default_rest.png) | 39 859 | 4.33 % | 422–788 / 110–587 | no | 0 | 0 |
| humanis-default | arm raise | 15 | [`humanis-default_arm_raise.png`](unity-visual/humanis-default_arm_raise.png) | 40 140 | 4.36 % | 422–704 / 110–629 | no | 0 | 70 |
| humanis-default | head nod | 30 | [`humanis-default_head_nod.png`](unity-visual/humanis-default_head_nod.png) | 39 762 | 4.31 % | 422–788 / 110–579 | no | 0 | 42 |
| humanis-default | knee lift | 46 | [`humanis-default_knee_lift.png`](unity-visual/humanis-default_knee_lift.png) | 38 715 | 4.20 % | 422–788 / 110–587 | no | 0 | 70 |
| humanis-default | root step | 56 | [`humanis-default_root_step.png`](unity-visual/humanis-default_root_step.png) | 41 386 | 4.49 % | 443–826 / 89–586 | no | 0 | 45 |
| Sakurada_Fumiriya | rest | 3 | [`Sakurada_Fumiriya_rest.png`](unity-visual/Sakurada_Fumiriya_rest.png) | 30 588 | 3.32 % | 425–779 / 110–577 | no | 0 | 0 |
| Sakurada_Fumiriya | arm raise | 15 | [`Sakurada_Fumiriya_arm_raise.png`](unity-visual/Sakurada_Fumiriya_arm_raise.png) | 31 050 | 3.37 % | 425–700 / 110–628 | no | 0 | 70 |
| Sakurada_Fumiriya | head nod | 30 | [`Sakurada_Fumiriya_head_nod.png`](unity-visual/Sakurada_Fumiriya_head_nod.png) | 30 459 | 3.31 % | 425–779 / 110–569 | no | 0 | 42 |
| Sakurada_Fumiriya | knee lift | 46 | [`Sakurada_Fumiriya_knee_lift.png`](unity-visual/Sakurada_Fumiriya_knee_lift.png) | 29 927 | 3.25 % | 425–779 / 110–577 | no | 0 | 70 |
| Sakurada_Fumiriya | root step | 56 | [`Sakurada_Fumiriya_root_step.png`](unity-visual/Sakurada_Fumiriya_root_step.png) | 29 281 | 3.18 % | 448–819 / 88–575 | no | 0 | 45 |

("pose vs rest" is the largest angle of any joint's pose delta from the loaded rest pose in that
frame: 70° on the upper/lower arm and hand chain, 42° on the head, 70° on the upper leg, 45° on the
upper leg in the step — the sanity statement that the frame carries the retargeted pose and not
the rest pose.)

## What it shows and does not show

**Shows.** On three rigs of 1.58–1.92 m spanning both VRM versions, in Unity 6000.7.0f1 with UniVRM
0.131.4, the clip this library retargets lands the humanoid bones within 4.9e-7 … 2.6e-6 m of the
library's own forward kinematics on every frame, and the applied pose delta equals the exported one
to the report's 1e-4° printing resolution. The loaded rigs' rest poses match the canonical rest
to ≤ 3.8e-7 m; the skinned-mesh rest minimum matches MATH §11.1's accessor numbers to 0.1 mm. The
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
- **No cloth, hair or spring-bone simulation.** The VRM spring-bone runtime is not stepped; hair
  and skirts follow the bones rigidly.
- **No self-intersection or body-vs-body check.** Only the ground plane is tested.
- **One camera, one light rig, one render class.** 1280 × 720, oblique front-left, shadows off.
  The fidelity of the materials under other lights, pipelines or URP is not tested.
- **The applier is this harness's own**, not a VRM runtime's animation player nor UniVRM's `.vrma`
  importer: the `.vrma` is read back by `VrmaReader` and by the harness's minimal node-chain reader,
  but clip playback in an application is not exercised here.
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
frame plus `sequence-report.json`, and leaves the validation data, `report.json` and the 15 capture
frames above untouched. The README media (`docs/media/demo-walk.gif`, `demo-walk-single.gif`,
`demo-walk.mp4`, `demo-walk-poster.png`) is encoded from those frames with the ffmpeg commands in
the tool README.

```sh
# author and retarget the demo clip onto the three fixtures (writes Assets/VisualCheckDataDemo)
dotnet run --project tools/visual-clip-generator -c Release -- \
  --clip tools/visual-clip-generator/source-clip-demo.json \
  --out tools/unity-visual-check/Assets/VisualCheckDataDemo

# render 1920 x 1080 PNG frames for all three characters (about a minute on llvmpipe)
xvfb-run -a -s "-screen 0 1280x720x24" \
  Unity -batchmode -projectPath tools/unity-visual-check \
  -executeMethod UnityVisualCheck.Editor.Sequence.Run -vcOut /tmp/vrm-soma-retarget-demo-frames
```

Run of 2026-12-25: exit 0, `SEQUENCE OK: 3 characters`, 91 frames each; mesh minimum y
−0.00025 m (Seed-san), −0.00482 m (humanis-default) and −0.00721 m (Sakurada_Fumiriya), no magenta
pixels, minimum viewport margin 0.054 / 0.067 / 0.061, frame 0 character pixels 130 493 / 109 235 /
120 006. The demo render is not part of the measurements in this note: it is a presentation render
of an authored clip, not a quality benchmark.

## Regenerating

All files this note quotes are committed: the three `.vrma` clips and `.expected.json` files under
`tools/unity-visual-check/Assets/VisualCheckData/`, the report and the PNGs here. The generator is
deterministic; the test `UnityVisualCheckDataTests` re-checks the committed data against the
fixtures and the library. To rebuild from scratch:

```sh
dotnet run --project tools/visual-clip-generator -c Release
xvfb-run -a -s "-screen 0 1280x720x24" Unity -batchmode -projectPath tools/unity-visual-check \
  -executeMethod UnityVisualCheck.Editor.Harness.Run -logFile Logs/visual-check.log
```
