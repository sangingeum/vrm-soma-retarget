# Unity visual check

A small headless Unity project that loads VRM characters with [UniVRM](https://github.com/vrm-c/UniVRM),
applies the same retargeted animation to each of them, renders frames and measures what the
engine actually drew and where the bones ended up. It is the Unity side of the validation
recorded in [`docs/validation/unity-visual.md`](../../docs/validation/unity-visual.md).

The animation and the expected numbers are produced by the library, not by hand:
[`tools/visual-clip-generator`](../visual-clip-generator) authors a synthetic 2.0 s clip in
SOMA space, runs `RetargetCore.Transfer` onto each character and writes, into
`Assets/VisualCheckData/`:

- `<character>.vrma` — the retargeted clip, written by `VrmaExporter` (30 fps, 61 samples);
- `<character>.expected.json` — the per-frame world position and local rotation of every
  humanoid joint on the character's canonical skeleton, plus the clip's phases, its planted
  contact joints and the frames to render.

The harness (`Assets/Editor/VisualCheckHarness.cs`) reads both, loads the fixture VRM from
`fixtures/<character>/<character>.vrm` with UniVRM (`Vrm10.LoadPathAsync`, with VRM 0.x
migration enabled), applies each frame onto the loaded humanoid bones, measures and renders.

## Requirements

- Unity 6000.7.0f1 (Unity 6.7 LTS) with the Linux editor.
- Network access to `github.com` on the first open (UniVRM is a git package: `com.vrmc.gltf` and
  `com.vrmc.vrm` from `https://github.com/vrm-c/UniVRM.git` tag `v0.131.4`, plus the registry
  packages `com.unity.mathematics` 1.2.6, `com.unity.timeline` 1.7.6 and `com.unity.test-framework` 1.4.6).
- A display and a graphics device: the harness renders with a camera to a `RenderTexture`, so it
  is **not** run with `-nographics`. On a machine without a desktop, `xvfb-run` provides one
  (llvmpipe software OpenGL is enough).

## Regenerate the clip data

```sh
dotnet run --project tools/visual-clip-generator -c Release
```

This rewrites the three `.vrma` files and the three `.expected.json` files under
`tools/unity-visual-check/Assets/VisualCheckData/` from
[`tools/visual-clip-generator/source-clip.json`](../visual-clip-generator/source-clip.json).
The run is deterministic; the generator reads each exported `.vrma` back with `VrmaReader` and
fails unless its forward kinematics reproduces the expected positions.

## Run the check

From the repository root:

```sh
xvfb-run -a -s "-screen 0 1280x720x24" \
  Unity -batchmode -projectPath tools/unity-visual-check \
  -executeMethod UnityVisualCheck.Editor.Harness.Run \
  -logFile Logs/visual-check.log
```

(`Unity` is the Unity 6000.7.0f1 editor binary; on a machine with a display, drop `xvfb-run`.)
The method exits 0 when every character passes the integrity assertions, 1 when one fails and 2
when the harness itself could not run; the reasons are in `failures` in the report and on stdout
of the log.

The harness writes into `docs/validation/unity-visual/`:

- `report.json` — the measured numbers (see below);
- `<character>_<capture>.png` — 1280 x 720 frames of the capture frames named by the clip
  (rest, arm raise, head nod, knee lift, root step), one set per character.

Optional arguments (after `-executeMethod`): `-vcData <dir>` for the expected-data directory
(default `Assets/VisualCheckData`), `-vcOut <dir>` for the output directory (default
`docs/validation/unity-visual`).

## What is measured

For every character and every frame (61 frames at 30 fps):

- **Joint positions** — the Unity world position of every humanoid bone against the expected
  position of the library's forward kinematics, mapped from glTF's right-handed model space to
  Unity's left-handed world with `(-x, y, z)`. Reported as max / mean difference in metres, and
  per joint and per frame. The integrity bar is 5 mm.
- **Pose** — the local rotation of every joint relative to its humanoid parent, as applied, against
  the rotation the `.vrma` carries (bar 0.5°), and the angle away from the loaded rest pose (which
  is what shows the frame is the retargeted pose and not rest).
- **Foot contact** — for the four contact joints (`leftFoot`, `leftToes`, `rightFoot`,
  `rightToes`): world y, the loaded rest y as the per-rig contact reference, the gap, the speed,
  whether the source clip keeps the joint planted in that phase, and the contact state
  (PENETRATED / ELEVATED / MOVING / PLANTED with the tolerances of the mathematics document
  §11.2: 0.02 m above, 0.03 m below, 0.15 m/s).
- **Penetration** — every skinned-mesh vertex of every `SkinnedMeshRenderer`, baked with
  `BakeMesh` and transformed to world space on every frame; the lowest y per frame against the
  ground plane y = 0. Reported as the minimum and its frame, the number of frames with a vertex
  below zero, and the per-frame minimum.
- **Frames** — a 1280 x 720 PNG at each capture frame, with a silhouette check (non-empty,
  not touching the image border).

Body-vs-body and self-intersection are not measured.

The scene is created in memory (no scene asset is saved): a perspective camera (30° vertical
FOV, oblique front-left, framed from the expected world bounds), a key and a fill directional
light with shadows off, and a 14 m ground plane whose drawn surface sits 1 mm below y = 0 so a
sole at y = 0 does not z-fight with it.

## Layout

```
Packages/manifest.json            UniVRM v0.131.4 git packages and the registry packages they need
ProjectSettings/ProjectVersion.txt the editor version pin (the rest of ProjectSettings is generated)
Assets/Editor/VisualCheckHarness.cs  entry point, per-frame apply / measure loop, report
Assets/Editor/VisualCheckData.cs     expected-data and .vrma readers, VRM bone-name mapping, mirroring
Assets/Editor/VisualCheckStage.cs    camera, lights, ground plane, PNG render and silhouette check
Assets/Editor/VisualCheckReport.cs   the report shape
Assets/VisualCheckData/           generated: <character>.vrma and <character>.expected.json
```

`Library/`, `Temp/`, `Logs/`, `obj/`, `UserSettings/`, the resolved `Packages/packages-lock.json`
and the generated `ProjectSettings/` files are git-ignored.

## Limits

See the "What it does and does not show" section of
[`docs/validation/unity-visual.md`](../../docs/validation/unity-visual.md). In short: one synthetic
clip, three characters, one camera, a rest-pose contact reference, no foot IK in the clip, no
cloth/hair/spring-bone simulation, and no claim about naturalness.
