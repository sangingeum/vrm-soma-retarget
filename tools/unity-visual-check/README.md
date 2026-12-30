# Unity visual check

A small headless Unity project that loads VRM characters with [UniVRM](https://github.com/vrm-c/UniVRM),
applies the same retargeted animation to each of them, renders frames and measures what the
engine actually drew and where the bones ended up. It is the Unity side of the validation
recorded in [`docs/validation/unity-visual.md`](../../docs/validation/unity-visual.md); for the
canonical end-to-end reproduction runbook (pins, exact commands, expected report fields and the
`tools/unity-repro.sh` wrapper), see
[`docs/REPRODUCIBLE-VALIDATION.md`](../../docs/REPRODUCIBLE-VALIDATION.md).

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
  The manifest also carries the built-in packages `com.unity.burst` 2.0.0, `com.unity.collections` 6.7.0 and
  `com.unity.ugui` 2.7.0, which the optional local Obi cloth setup needs (see "Obi cloth (local, not distributed)" below).
  The shader comparison's `liltoon` variant also needs `jp.lilxyzw.liltoon` 2.4.1 from
  `https://github.com/lilxyzw/lilToon.git?path=Assets/lilToon#2.4.1` (MIT).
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

## Render the demo sequence (README media)

A second entry point renders **every frame** of a clip as a PNG sequence, for the README demo media
in `docs/media/`:

```sh
xvfb-run -a -s "-screen 0 1280x720x24" \
  Unity -batchmode -projectPath tools/unity-visual-check \
  -executeMethod UnityVisualCheck.Editor.Sequence.Run \
  -vcOut /tmp/vrm-soma-retarget-demo-frames \
  -logFile Logs/sequence.log
```

It reads `Assets/VisualCheckDataDemo/` by default (the walk demo clip written by
`tools/visual-clip-generator --clip source-clip-demo.json --out .../VisualCheckDataDemo --contact-ik`)
and writes `<out>/<character>/<character>_<frame:0000>.png` for every rendered frame of every
character, plus `sequence-report.json` in `<out>`. It does not touch `Assets/VisualCheckData/`,
the validation report or the 15 capture frames. The committed walk demo media is rendered with
the spring-bone simulation on at the default 0.3 gravity (`-vcSpringBones on`, see "Spring-bone
simulation" and "Spring gravity" below) and with `-vcDirection 0.80,0.10,0.60 -vcDistance 4.2
-vcStripes off` (the default direction and plain floor, the closer distance); `-vcSpringBones off`
renders it rigid, as the earlier media did.

Options: `-vcData <dir>` (default `Assets/VisualCheckDataDemo`; pass an absolute path or a path
relative to the Unity project directory), `-vcOut <dir>` (default a temp directory), `-vcEvery <n>`
(render every nth frame, default 1), `-vcWidth <px>` / `-vcHeight <px>` (default 1920 x 1080),
`-vcCharacter a,b` (render a subset), `-vcShadows off`, `-vcColorSpace gamma`, `-vcStripes off`,
`-vcShader <variant>` (default `mtoon`; see "Shader variants" below), `-vcOutlines off` (MToon
outlines off: the speckle diagnostic), `-vcSpringBones on|off` (default on: step the VRM 1.0
spring-bone runtime; see "Spring-bone simulation" below), `-vcSpringGravity <power>` (default
0.3: the `gravityPower` override on every spring joint; 0 reproduces the gravity-free run),
`-vcSkirtCloth obi|off` (default `off`: with `obi` the local Obi 7.2 skinned cloth rig drives the
skirt, holding the skirt spring joints at rest; see "Obi cloth (local, not distributed)" below —
in a build without Obi the option exits 2 with a message), `-vcClothContactPasses <1..4>` (default
1: Obi collider-contact refreshes per clip step; 2 runs the step as two half-steps of
`Substeps / 2` substeps, used by the two seated scenarios), `-vcClothSelfCollisions on|off`
(default off: the cloth's own particle-particle self collision; measured and left off, see "Cloth
self-collision" below), `-vcDebugCloth on|off` (default off: needs `-vcSkirtCloth obi`; annotates
the clip's worst mesh-surface penetration frame with the body capsule wireframes, cloth
particles, pin points and red penetration markers to `<out>/debug-<clip>.png`; see "Cloth debug
visualisation" below), `-vcPenetrationDiagnostics on|off` (default off: needs `-vcSkirtCloth obi`;
read-only skin-penetration spatial and temporal diagnostics, per-frame report fields and a
per-sample CSV, see "Skin penetration diagnostics" below), `-vcDiagnosticFrames a,b,c` (clip
frames rendered in addition to the `-vcEvery` stride with the penetration diagnostic overlay
`penetration-<clip>-f<frame>.png`; needs `-vcPenetrationDiagnostics on`), `-vcHipsRadius <m>` (collision-coverage sweep: overrides the Hips capsule
radius, default 0.095 m), `-vcLowerLegRadius <m>` (capsule-refinement sweep: overrides the radius of
both lower-leg capsules, default 0.050 m), `-vcHandCapsuleExtension <m>` (capsule-refinement sweep:
moves both hand capsule tails this far past their current end - the middle-finger proximal bone,
or the fallback length along the forearm; default 0 m keeps the current end), `-vcPelvisProxy default|off|p95|<m>` (collision-coverage sweep: the
pelvis capsule between the Hips bone and the crotch; `p95` sizes it from the mesh-measured p95
radial extent of the pelvis band, a number is a radius in metres, `off` disables it; default is
the rig's compiled-in setting, currently `off`), `-vcTorsoProxy default|off|<m>` (collision-
coverage sweep: a Spine -> Chest capsule at the given radius; default is the rig's compiled-in
setting, currently `off`), `-vcWaistbandPinCompliance <m>` (waistband pin sweep: overrides the
linear compliance of the 212 waistband pin constraints; default is the rig's compiled-in
2.000), `-vcPinCollisionFilter off|hips|hips-thighs|all` (waistband pin sweep: the body
capsules that skip contacts with the pinned particles through the Obi collision category/mask;
default `off`), `-vcClothSurfaceCollisions on|off` (surface-collision sweep: default `off`; `on`
sets `ObiActor.surfaceCollisions = true` on the skinned cloth, so the solver tests 3,520 triangle
simplices instead of 1,848 particle points; see "Surface collision sweep with the fine mesh"
below), `-vcClothSurfaceIterations <1..32>` (default 8: the solver's
`surfaceCollisionIterations`), `-vcClothSurfaceTolerance <m>` (default 0.005: the solver's
`surfaceCollisionTolerance`), `-vcMaxDepenetration <m/s>` (depenetration and collision-margin sweep: the solver's `maxDepenetration` velocity cap, default 10 m/s = Obi's default; see "Depenetration and collision margin sweep" below), `-vcCollisionMargin <m>` (depenetration and collision-margin sweep: the solver's `collisionMargin` contact-generation band, default 0.02 m = Obi's default), `-vcFollow z|xz|fixed` (camera target
follows the root along +Z only, the default; in X and Z; or `fixed` on the middle of the clip's root path),
`-vcDirection x,y,z` (offset direction from the look target to the camera; default
(0.80, 0.10, 0.60)), `-vcDistance <m>` (camera distance from the look target; default 4.4, or 5.1
with `-vcFollow xz` or `fixed`) and `-vcProps <file>` (a `*.props.json` primitive prop spec, below).

The demo look (kept separate from the validation render, whose options are unchanged):

- **Resolution and colour**: 1920 x 1080 PNG per frame, MSAA 4x on the render target, linear colour
  space (`PlayerSettings.colorSpace = ColorSpace.Linear`, asserted at start: the run stops when
  the colour space is not Linear), `QualitySettings.antiAliasing` 4x so the quality level agrees
  with the render target's sample count (the camera allows MSAA).
- **Materials and meshes**: the VRM's own materials (MToon10 for VRM 1.0, MToon for the migrated
  VRM 0.x) on a world-space snapshot mesh of the baked skinned meshes; `-vcShader` (default
  `mtoon`) renders a copy of those materials with the tuned MToon look (shade colour per material
  class, shading toony 0.90 with a per-class shift, matcap off, a cool rim on hair and clothes,
  thin world-coordinate ink outlines in a darkened version of each material's own shade colour
  — see "Shader variants" below) or converts them on the snapshot into another shader's material
  set.
  The snapshot is the same edit-mode workaround the validation frames use — a plain
  `Camera.Render()` draws a stale skinned pose in a batch-mode session — and it keeps UVs,
  normals, tangents and sub-meshes, so textures, normal maps and sub-mesh assignment are the
  loaded model's in every variant.
- **Lighting**: a near-white, slightly warm key directional light (colour (1.00, 0.97, 0.92),
  intensity 0.95) with soft shadows (strength 0.55, shadow distance 12 m, high resolution, one
  cascade) and a cool fill directional light without shadows (intensity 0.35), over a trilight
  ambient; the character casts a soft shadow on the floor. No reflection probe and no
  post-processing. The key light was 1.25 in the first round and 0.80 in the second; at 0.95 the
  white clothes keep their folds without clipping (see the comparison README for the measured
  fold contrast). The ambient was not changed.
- **Backdrop and floor**: a clean neutral grey backdrop (camera clear colour, sRGB 87/92/99) and a
  200 m flat studio floor whose Standard-shader material receives shadows. `-vcStripes off` turns them off, `-vcStripes on` keeps them: stripes are on by default) adds
  darker stripe bands whose pitch divides the clip's travel so the pattern repeats at the loop
  point; the committed GIF, MP4 and poster and the shader-comparison media were encoded from the
  plain floor (`-vcStripes off`) because the moving stripes made the GIF about five times larger.
- **Camera**: one perspective camera, 30° vertical FOV, offset direction (0.80, 0.10, 0.60) from a
  look target 0.98 m above the ground (a front-right three-quarter view). The tool defaults are
  4.4 m from the target (5.1 m with `-vcFollow xz` or `fixed`); the walk demo media is rendered at
  **4.2 m**, the closest distance the 2 % viewport margin allows for the 1.92 m character
  (`Sakurada_Fumiriya` reaches the margin at 4.1 m). The camera aspect is set from the stage size,
  so the viewport margins are measured in the render target's own aspect and not the batch-mode
  screen's. The target follows the root along +Z every frame, so the character stays centred while
  it advances; `-vcFollow xz` follows the root in X and Z, `-vcFollow fixed` holds the target on
  the middle of the clip's root path (X and Z), and `-vcDirection x,y,z` sets another offset
  direction. The same camera settings are used for all three characters, so their heights compare
  directly. At 4.2 m the frame-0 silhouette is 75.4 % (humanis-default), 86.0 % (Sakurada_Fumiriya)
  and 69.6 % (Seed-san) of the 1080-px pane height (was 71.9 / 81.9 / 66.3 % at 4.4 m); the
  720 x 1080 pane crop sits at x = 639.

The committed `docs/media/demo-walk.gif`, `demo-walk-single.gif`, `demo-walk.mp4` and
`demo-walk-poster.png` are rendered at 4.2 m (crop x = 639) with the tuned `mtoon` look (key light
0.95), the spring-bone simulation on, gravity 0.3 and the plain floor, and encoded with the same
filenames and encoding commands as before. Since the 2026-12-29 media refresh they are rendered
from the walk demo clip data regenerated with `--contact-ik` (the per-clip default) and with the
local Obi skirt cloth on humanis-default (`-vcSkirtCloth obi -job-worker-count 1`); the three
MotionBricks demo clips stay IK off. The earlier six-variant shader comparison images at the 4.4 m
framing were removed in demo media rebuild (see "Shader comparison media" below for the local commands to
regenerate them).

The run exits 0 only when every frame keeps the projected vertex silhouette (vertices at or above
the drawn floor: the opaque studio floor hides anything below the ground plane) inside a 2 %
viewport margin, draws no magenta pixels, differs from the previous frame, and frame 0 has a
pixel-counted character silhouette (against a character-free reference of the same camera) that does
not touch the border; with `-vcProps` every visible prop box must also stay inside the 2 % margin
and be visible on at least one frame. The report records the travel, the minimum mesh vertex height,
the maximum mesh vertex height, the viewport bounds and margins, per-box prop margins, per-capture
mesh top and bottom and per-capture silhouette bounds (`silhouetteMinX` / `MaxX` / `MinY` / `MaxY`
in viewport fractions: the projected mesh vertices at or above the drawn floor at that capture
frame, the same vertices the margin check uses), the frame 0 character pixels and the mean
frame-to-frame delta. On `llvmpipe` a
full run (3 characters x 91 frames at 1920 x 1080) takes about a minute.

### Spring-bone simulation (`-vcSpringBones`)

The sequence renderer steps each character's VRM 1.0 spring-bone runtime on every clip frame by
default (`-vcSpringBones on`); `-vcSpringBones off` keeps the spring-bone joints rigid (the rest
local rotation under their moving parents) and reproduces the earlier renders. The simulation is
the model's own VRM spring bones — its `VRMC_springBone` springs, joints and colliders — not
cloth. humanis-default carries 31 springs (77 spring joints, 28 colliders, 12 collider groups):
the six skirt chains (front / back / side, left and right; three spring joints each, 18 skirt
joints in 6 springs) plus sleeves, bust and hair. Seed-san has 9 springs (28 joints, 8 colliders,
2 groups: tail hair, front hair, robo wire) and Sakurada_Fumiriya, migrated from VRM 0.x on load,
13 springs (51 joints, 22 colliders, 10 groups: hair). No character other than humanis-default
has skirt springs.

Runtime and stepping: in a batch-mode edit-mode session (`Application.isPlaying` is false, there
is no player loop) UniVRM's loader creates `Vrm10FastSpringboneRuntimeStandalone`, the standalone
variant of the fast spring-bone job runtime, and its `InitializeAsync` builds nothing because it
is gated on `Application.isPlaying`. `Assets/Editor/VisualCheckSpringBones.cs` therefore drives
the runtime explicitly (`Vrm10Instance.Runtime.SpringBone`, an `IVrm10SpringBoneRuntime`):

- after the model loads at its rest pose it calls `ReconstructSpringBone()` to build the spring
  buffers;
- at the clip's first frame (after applying the frame's pose) it calls `RestoreInitialTransform()`
  to return every spring joint to its rest local rotation, with the tails at the posed transforms
  and zero velocity;
- on every clip frame, after the frame's pose is applied and before the mesh bake, it calls
  `Process(1f / 30f)` — a fixed 1/30 s step. `Process` schedules the job chain (pull transforms,
  verlet integrate with the model's stiffness / drag / gravity / colliders, push transforms) and
  completes it on the spot, so the result depends only on the clip's poses and the fixed step,
  not on the editor clock or frame timing. With `-vcEvery` > 1 every clip frame is still applied
  and stepped; only the render and the image measurements skip frames.

The run measures what the simulation did and reports it: top-level `springBones`,
`springBoneRuntime`, `springBoneStepSeconds`, `springBoneGravityPower` and `springBoneGravity`,
and per character a `springBone` object with the spring / joint / skirt-joint / collider counts,
the gravity override applied (`gravityPower`, `gravityOverrideJoints`, the model's `gravityDir`)
and the worst deviation from the rigid pose — each spring joint's world rotation against `anchor
world rotation x rest offset` (the rigid chain), the skirt joints' worst angle, and the skirt
chain tail's worst world displacement from its rigid position (`anchor.localToWorldMatrix x rest
local offset`). A rigid run reports 0 for all three. When `-vcSpringBones on` and a character has
spring joints, the run fails when no joint (or no skirt joint, for a character with skirt
springs) moved away from rigid. Determinism was checked by running the same 8-frame slice twice:
`sequence-report.json` and every PNG were byte-identical; the same was checked with the gravity
override on (a 9-frame slice of parkour, humanis-default, `-vcEvery 50`).
In a batch-mode log UniVRM also prints `Vrm10Runtime expects runtime behaviour.` with a stack
trace when the runtime object is first created; that warning is expected in edit mode.

### Spring gravity (`-vcSpringGravity`)

Every spring joint of all three fixtures carries `gravityPower: 0` (and `gravityDir`
(0, -1, 0)), and the runtime multiplies the two into its verlet step, so without an override the
spring bones feel no gravity at all — the skirt follows only inertia, stiffness and drag.
`-vcSpringGravity <power>` (default 0.3) sets every spring joint's `m_gravityPower` to that
value after the model loads and **before** `ReconstructSpringBone()` builds the spring buffers:
`VRM10SpringBoneJoint.Blittable` snapshots the joint's fields into the `BlittableJointMutable`
the job reads, so the override has to land before the buffer is built (changing the joint after
`ReconstructSpringBone` would need another rebuild). `m_gravityDir` is not touched: it stays the
model's own world-space direction (0, -1, 0), which the job adds directly — each 1/30 s step adds
`gravityDir x gravityPower x step` to the joint tail. `-vcSpringGravity 0` leaves the models'
own value and reproduces the gravity-free numbers. The default 0.3 was chosen from a sweep of
0.1 / 0.3 / 0.5 over the three demo clips (the per-clip numbers are in
[`docs/validation/unity-visual.md`](../../docs/validation/unity-visual.md#motionbricks-demo-gifs)).

What it is not: cloth. There is no cloth solver in these renders and no collision beyond the model's
own colliders (humanis-default's skirt chains collide only with the two upper-leg collider groups,
three spheres each); hair, sleeves and bust move with the same runtime. A cloth solver is a local,
non-distributed option: see "Obi cloth (local, not distributed)" below.

### Obi cloth (local, not distributed)

The skirt cloth experiments use [Obi](https://obi.virtualmethodstudio.com/) 7.2, a paid Unity Asset
Store package. Obi is **not** part of this repository: no Obi script, shader, sample, prefab,
texture or `.meta` is committed (`Assets/Obi/` and `Assets/Obi.meta` are git-ignored), and the
committed code does not reference an Obi type unless it is guarded, so a clean checkout builds
without Obi.

Enabling the option locally takes two steps:

1. Copy a licensed Obi 7.2 install to `tools/unity-visual-check/Assets/Obi` (the whole folder,
   `Samples` included). The manifest carries `com.unity.burst` 2.0.0, `com.unity.collections` 6.7.0
   and `com.unity.ugui` 2.7.0, so Obi's Burst backend and its sample scripts compile.
2. Create `tools/unity-visual-check/Assets/csc.rsp` holding the single line `-define:OBI_PRESENT`
   (git-ignored). Unity reads the response file at startup and defines the symbol for every
   script; without it `Assets/ObiSmoke/Editor/ObiSkirtSmoke.cs` compiles to nothing.

What the option adds:

- `Assets/Editor/VisualCheckSkirt.cs` (`SkirtLookup`) is always compiled and has no Obi dependency.
  It finds the skirt of a loaded character: the sub-mesh and the triangles whose three vertices each
  carry at least half of their skin weight on a bone whose name contains `Skirt`; it reports the
  mesh, sub-mesh, material, vertex and triangle counts, the bones that carry the weight and the
  triangles, and it cuts the triangles into a stand-alone mesh that keeps the source's skin weights
  and bind poses. `UnityVisualCheck.Editor.SkirtLookup.Run` loads a VRM fixture (`-vcVrm`, default
  humanis-default) and writes `skirt-lookup.json` into `-vcOut` (default `Logs/`).
- `Assets/ObiSmoke/Editor/ObiSkirtSmoke.cs` (`ObiSkirtSmoke.Run`) exists only when `OBI_PRESENT` is
  defined. It loads humanis-default through the same loader, builds an `ObiSkinnedClothBlueprint`
  from the skirt mesh, creates an `ObiSolver` + `ObiSkinnedCloth` + `ObiSkinnedClothRenderer`, applies
  the first frames of the walk demo clip and steps the solver at 1/30 s with the Burst backend. It
  writes `obi-skirt-smoke.json` into `-vcOut` (default `Logs/`): particle counts, the character's
  hips travel against the cloth's travel, the largest frame-to-frame particle move and an FNV-1a
  checksum of the particle positions per frame (quantised to 0.01 mm) plus the cumulative checksum.
  It exits 0 only when the solver ran, the blueprint has particles and the cloth moved with the
  character; 1 when an assertion failed, 2 when the smoke could not run. `-vcFrames <n>` sets the
  number of clip frames simulated (default 15); `-vcData <dir>` sets the clip data directory
  (default `Assets/VisualCheckDataDemo`). In a batch-mode edit-mode session the smoke initialises
  Obi's collision-world object by hand (Unity does not call `Awake` on the game object the Burst
  solver creates in edit mode) and drives the solver with `StartSimulation` / `CompleteSimulation`
  instead of the player loop.

Run both from the repository root with Obi installed and `OBI_PRESENT` defined:

```sh
xvfb-run -a -s "-screen 0 1280x720x24" Unity -batchmode -projectPath tools/unity-visual-check \
  -executeMethod UnityVisualCheck.Editor.SkirtLookup.Run \
  -vcOut Logs -logFile Logs/skirt-lookup.log

xvfb-run -a -s "-screen 0 1280x720x24" Unity -batchmode -projectPath tools/unity-visual-check \
  -executeMethod UnityVisualCheck.Editor.ObiSkirtSmoke.Run \
  -vcOut Logs -logFile Logs/obi-skirt-smoke.log
```

humanis-default's skirt as found by the lookup: mesh `Body.baked` (6642 vertices, 4 sub-meshes),
sub-mesh 1, material `F00_002_01_Tops_01_CLOTH` (1251 vertices and 2122 triangles in the sub-mesh),
138 skirt vertices and 220 skirt triangles. The renderer `Body` binds 152 bones / 152 bind poses,
24 of them skirt-named: the six `J_Sec_*_Skirt*` chains (18 joints) and their 6 `_end` leaves; the
weights sit on the twelve chains' level-1 and level-2 joints (about 37 to 49 skirt vertices each)
and on `J_Bip_C_Hips` at the waistband (33 vertices). The smoke's blueprint welds the 138 vertices
into 132 particles.

### The skirt cloth rig (`-vcSkirtCloth obi`)

`-vcSkirtCloth obi` hands humanis-default's skirt to the local Obi rig
(`Assets/ObiSmoke/Editor/ObiSkirtClothRig.cs`, `#if OBI_PRESENT`); the default is `off` — the
committed renderer and the repository default keep the VRM spring-bone skirt — and in a build
without Obi `-vcSkirtCloth obi` exits 2 with a message naming this section. The rig registers
itself into the editor assembly's factory seam (`SkirtCloth.Factory` in
`Assets/Editor/VisualCheckSkirtCloth.cs`, an `[InitializeOnLoad]` class) when the editor loads,
so the committed editor assembly holds no Obi type and no Obi reference.

The rig of one character:

- **Cloth** — an `ObiSkinnedClothBlueprint` from the skirt sub-mesh `SkirtLookup` cuts out
  (`Body.baked` sub-mesh 1, 138 vertices, 220 triangles), an `ObiSkinnedCloth` +
  `ObiSkinnedClothRenderer` on a cloth object at the solver's origin, an `ObiSolver` with the Burst
  backend. The mesh is uniformly barycentric-subdivided before the blueprint is built (order 4: 1869 vertices, 3520 triangles, welded to 1848 particles; rest edges at most 0.026 m
  instead of 0.102 m), so a rendered triangle is smaller than the capsules it can be dragged
  across and the mesh-surface metric samples the drawn surface (the coarse 138-vertex /
  220-triangle mesh, 132 particles). Only humanis-default has skirt-weighted triangles: the other
  two characters report `skirtCloth.enabled false` with the note `no skirt-weighted triangles on
  this character`.
- **Pins** — the waistband: the particles of the 33 skirt vertices that carry skin weight on
  `J_Bip_C_Hips` (about 0.3 of their weight each, the rest on the skirt chains): in waistband-hold 32
  coarse particles, in fine-mesh cloth the 213 fine ring vertices of the subdivided mesh, 212 of them
  pinned (`pinnedParticles`). They are held on the Hips bone by **dynamic pin constraints**: the
  `ObiPinConstraintsBatch` a dynamic `ObiParticleAttachment` adds, created directly because the
  attachment's edit-mode lifecycle is not driven in a batch-mode session, with linear compliance
  **2.000** in fine-mesh cloth (1.000 in waistband-hold; the 212 fine pins at 1.000 held the ring about ten
  times stiffer than the 32 coarse pins did, so a hand pressing the waistband left the cloth
  deeper than 1 cm inside the hand capsule) and rotational compliance 10000 (off), on a
  `SkirtPinTarget` collider that follows the Hips bone (position, rotation and lossy scale). The particles keep their inverse mass, so the
  collision projection (applied after the pin constraint in every substep) pushes the ring out of
  a thigh or hand and the pin pulls it back to the hips when the limb moves away. skirt drape and prop-collision pinned
  them with inverse mass 0 and wrote their position from the Hips transform every step (a static
  attachment); a collision could not move them, which was the visible penetration. Everything
  below the waistband simulates.
- **Collision** — eleven capsule `ObiCollider`s (a `CapsuleCollider` + `ObiCollider` on a child
  object of the solver, repositioned from the humanoid bones every frame before the collider world
  is updated): Hips (hips → spine, radius **0.095 m** — at the previous 0.12 m the capsule's lower
  cap dipped 1–3 cm below the floor in the lying frames, where the clip's own ground penetration
  puts the Hips bone near 0.09 m, and trapped cloth particles in a floor–capsule wedge), UpperLeg
  L/R (radius **0.092 m** — 0.060 m in skirt drape and prop-collision; measured from the thigh mesh at rest,
  dominant-weight vertices radial to the hip→knee segment: median 0.063 m, p95 0.084 m, max
  0.090 m, covered part below the 12 % head fraction max 0.087 m — starting 12 % of the thigh
  below the hip joint; the waistband vertices are at least 0.126 m from the thigh segments at
  rest, median 0.165 m, so the seated thigh does not swallow the ring), LowerLeg L/R (knee →
  ankle, radius 0.050 m), UpperArm L/R (shoulder → elbow, radius 0.045 m), Forearm L/R (elbow →
  wrist, radius 0.032 m) and Hand L/R (wrist → the middle-finger proximal bone: 0.065 m on
  humanis-default, else a fixed 0.09 m along the forearm direction; radius **0.039 m** — 0.042 m in
  waistband-hold, the measured hand mesh radial max is 0.039 m). The radii
  come from the humanoid mesh at the rest pose (dominant-weight vertices: lower leg median 0.032 /
  p95 0.070 / max 0.085 m, upper arm 0.041 / 0.064 / 0.074 m, forearm 0.029 / 0.062 / 0.066 m
  (the sleeve), hand 0.024 / 0.037 / 0.039 m — the hand is wider than its bone). The VRM's own
  spring colliders are not reused. Every collider carries a **contact offset** (`ObiCollider.Thickness`;
  Obi keeps the particle sphere that far outside the collider surface, so a resting contact is a
  positive clearance and not counted as an overlap): thigh 0.002, lower leg 0.006, upper arm
  0.033, forearm 0.036, hand **0.002** in fine-mesh cloth (0.016 in waistband-hold) m (0.002 m on
  every collider). waistband-hold pass's offsets made the effective collision surface cover the visible limb
  surface (thigh 0.094, lower leg 0.056, upper arm 0.078, forearm 0.068, hand 0.058 m) but sized
  the hand offset for the coarse 0.102 m edge, so the 0.058 m effective hand capsule overlapped
  the 0.094 m thigh capsule whenever the hand rested on the lap; with the subdivided cloth (rest
  edges at most 0.026 m) the hand radius 0.039 m with the 0.002 m contact offset (effective
  0.041 m, particle standoff 0.046 m) keeps the chord of a stretched fine edge within 1 cm of the
  capsule surface (a 0.07 m stretched edge at the 0.046 m standoff reaches 0.039 − sqrt(0.046² −
  0.035²) = 0.009 m). 0.005 m was measured unstable (moving_chair mesh-surface samples deeper
  than 1 cm 18 on one attractor, 256–290 on the other) and 0.004 m unstable on pose_puppet (0 vs
  350–579), so the 0.002 m default was kept. The thigh capsule stays 0.092 m: p95 0.084 m was tried and measured worse
  (walk mesh-surface samples deeper than 1 cm 5 → 35, parkour 681 → 2,725) because it let the
  cloth sink into the visible thigh. The 4 mm particles still collide as **0.004 m spheres** instead of the blueprint's half-shortest-edge radius (about
  0.023 m): the particle centre is where the mesh vertex is drawn, so a 23 mm sphere made the
  cloth hover 23 mm above the floor, the lap and the chair seats and stopped it draping into the
  gaps beside the body. The report separates the waistband triangles (`colliderOverlapPinnedSamples`,
  `worstPinnedOverlapClearanceM`) from the rest of the cloth (`colliderOverlapFreeSamples`,
  `worstFreeOverlapClearanceM`). **The collider bounds have to be synced to physics by hand**: in
  a batch-mode edit-mode session Unity does not tick physics, so the `CapsuleCollider.bounds` the
  shape tracker reads stayed frozen at the colliders' creation pose (centred on the origin) and
  the broadphase produced no contacts at all (`colliderContacts` 0 on every initial Obi cloth run); the rig
  calls `Physics.SyncTransforms()` before the collider-world update, and `colliderContacts` (the
  collider contacts of the last solver step) is non-zero (84 / 249 / 64 / 53 on walk /
  moving_chair / parkour / pose_puppet in waistband-hold).
- **Obstacles (props and floor)** — every solid object of the demo scene collides with the cloth.
  The sequence renderer collects the clip's prop boxes from the `*.props.json` spec (their world
  box, rotation and visible frame range) plus the stage's floor box (400 × 0.2 × 400 m, top face
  at y = 0, always visible) into a list of `ClothObstacle`s and passes it through the factory seam
  (`SkirtCloth.Factory(instance, renderers, characterName, obstacles)`); `ClothObstacles.Collect`
  in `VisualCheckProps.cs` builds that list (the visible prop boxes of the frames each character
  renders, and the floor; it throws when the stage has no floor collider). The rig mirrors each
  obstacle into a world-space `BoxCollider` + `ObiCollider` on its own root object and copies
  the source box's position, rotation, scale, centre and size before every collider-world update
  while the obstacle is active (parked 1000 m below the floor otherwise), syncing physics first
  as for the body capsules. The particle-sphere / box overlap is measured every frame in the rig
  too: clearance = signed distance from the box to the particle centre minus the particle radius;
  `propOverlapSamples` (free / pinned), `propNearSamples` (within 1 cm of the box),
  `worstPropOverlapDepthM` / `worstFreePropOverlapDepthM` (with frame, particle and collider) and
  `propOverlapsByCollider` are the collision evidence.
- **Material** — stretch compliance 0 (`stretchingScale` 1), distance-constraint `maxCompression`
  **1** (Obi's default 0 resists any shortening, so the closed hem ring of the flared skirt acts
  like an incompressible hoop and cannot collapse onto the lap), bending compliance **0.05** with
  max bending **0.08** (the defaults are 0.01 / 0.025), air drag and lift 0.05, no self
  collisions (the default; measured and left off, see "Cloth self-collision" below), tethers off (at the default 1.02 tether scale a hem particle could not move more
  than 2 % past its rest distance from the waistband), skin constraint radius **0.50 m** and
  compliance **0.05** (the blueprint's radius is 0.05 m with compliance 0, a hard limit), and the
  skin constraint's **backstop sphere off (radius 0)**. The backstop is what made the lying skirt
  stiff: at the blueprint's 0.10 m radius the backstop sphere is tangent to the rigid skinned
  skirt surface at every particle, so a particle can only slide along that surface or move
  outward — the top of the lying cone cannot move down onto the lap at all (measured: with the
  backstop on, no free particle came within 8 cm of a thigh capsule). With it off the eleven body
  capsules are the body backstop: the simulated cloth's worst overlap stays within 1 cm
  (pose_puppet −0.010 m) and the body is not penetrated.
- **Solver** — gravity (0, −9.81, 0), velocity damping 0.05, **12 substeps** per 1/30 s step
  (1/360 s substeps; 8, 4), **12 / 2 / 2 / 6 iterations** for the distance /
  bending / skin / collision constraints (8 / 2 / 2 / 4; 4 / 2 / 2 / 2), and
  **1 contact pass** per clip step (`SkirtCloth.ContactPasses`, `-vcClothContactPasses`): Obi
  generates the collider contacts once per `StartSimulation` call from the positions at its start
  and keeps them fixed through the substeps. `-vcClothContactPasses 2` runs the clip
  step as two half-steps of `Substeps / 2` substeps (same 12 substeps and 1/360 s substep) so the
  contacts are refreshed mid-step; it is used by the two seated scenarios, where a free-falling
  skirt hem (2.2 m/s at frame 42 of `sit_on_floor`) is 0.030 m deep in the floor for a frame with
  one pass. The
  substep count and distance iterations hold the cloth edges: with 4 iterations the hard collision
  projection stretched edges 2–3× across a limb so the rendered surface cut through the limb even
  with the particles outside, and with the subdivided mesh 8 substeps / 8 distance iterations
  still tore edges 13–23× across an overlapping capsule pair (a 0.011 m edge measured 0.15 m);
  12 substeps / 12 distance / 6 collision iterations cut the mesh-surface samples deeper than
  1 cm and the sustained hand overlaps (see the fine-mesh cloth numbers below). Gravity is applied
  and acts: `_solver.gravity = (0, −9.81, 0)` (`GravityY = -9.81f`; the solver transform is
  identity so this is world down, and nothing overrides it) and every report records
  `skirtCloth.gravityY = -9.8100004196167` for humanis-default. `ToReport` also runs a free-fall
  probe on a temporary solver with the same gravity (4-particle quad cloth starting at y = 1, all
  constraints, aerodynamics and collisions off, damping 0, sleeping off, 30 × 1/30 s step with 12
  substeps of 1/360 s): the end velocity over elapsed time gives `gravityProbeMps2` 9.8070 m/s² and
  `gravityProbeDropM` 4.9184 m against the semi-implicit Euler expectation
  `gravityProbeExpectedDropM` 4.9186 m. (skirt drape and prop-collision pass's probe had been resting on the floor collider
  at y = 0 and read 0.000 m/s² and drop −0.052 m; at 12 substeps the probe also read 0.000 until
  it switched sleeping off, because 9.81 / 360 = 0.027 m/s per substep has a kinetic energy below
  Obi's 0.0005 m²/s² sleep threshold.)
- **Stepping** — a fixed 1/30 s per clip frame, deterministic, after the frame's pose and the
  spring-bone step: collider capsules to the bones, collider world update, pins, then
  `StartSimulation(1/30 s, 1)` + `CompleteSimulation()`. On the clip's first frame the cloth is
  first settled by 60 warm-up steps (2 s) at the same fixed step and its velocities are zeroed:
  this model's skirt front and back chains hang from the upper-leg bones (`J_Sec_*_SkirtFront0` /
  `SkirtBack0` are children of `J_Bip_*_UpperLeg`; the side chains hang from the Hips), so the
  rigid skinned frame-0 skirt is not a valid rest state for a cloth pinned at the waist — without
  the warm-up the first step resolved that mismatch in one frame (up to 0.21 m on the walk hem).
  `solverSteps` in the report counts the warm-up and the clip frames.
- **Spring bones** — while the cloth drives the skirt the 18 skirt spring joints are held at
  their rest local rotation after every spring step (`SpringBoneSimulation.Create(...,
  skipSkirtJoints: true)`): the skinned-cloth skin constraint targets read the animated skeleton,
  so the skirt chains must not move the skirt bones. The sleeve, bust and hair springs keep
  running (31 springs / 77 joints on humanis-default, 59 of them non-skirt joints); the report's
  `springBone` object records `skirtJointsHeld`, `skirtJointsHeldCount` and a note.
- **Rendering** — the sequence renderer draws world-space snapshot meshes; the rig moves the 1869
  subdivided skirt vertices of that world mesh to the cloth deformation, the skin map's
  particle-to-vertex blend (`Translate(particle) x particleBindPose`, the formula Obi's
  `UpdateClothMeshJob` evaluates; cloth particle orientations are identity, so the rest normals
  are kept), and the renderer draws the 3520 fine triangles. The frame's silhouette, floor and
  pixel measurements see the cloth-deformed skirt.

The per-character report object `skirtCloth`: `particles`, `pinnedParticles`, `pin`, `colliders`,
`colliderBones`, `colliderRadiiM`, `substeps`, `stepSeconds`, `solverSteps`, `warmupFrames`,
`gravityY`, `damping`, `skinRadiusM`, `skinBackstopRadiusM`, `stretchCompliance`,
`bendingCompliance`, `maxBending`, `drag`, `lift`, `tethers`, `selfCollisions`,
`distanceIterations`, `bendingIterations`, `skinIterations`, `collisionIterations`, the collision
configuration (`surfaceCollisions`, the simplex counts `simplexCount` / `simplexPointCount` /
`simplexEdgeCount` / `simplexTriangleCount`, `maxDepenetration`, `collisionMargin`,
`colliderCCD`, `particleCCD`, `surfaceCollisionIterations`, `surfaceCollisionTolerance`, and per
constraint group the `distanceConstraintEnabled` / `distanceEvaluationOrder`,
`bendingConstraintEnabled` / `bendingEvaluationOrder`, `skinConstraintEnabled` /
`skinEvaluationOrder`, `collisionConstraintEnabled` / `collisionEvaluationOrder`,
`particleCollisionConstraintEnabled` / `particleCollisionEvaluationOrder`,
`pinConstraintEnabled` / `pinEvaluationOrder` and `pinIterations`), and the
measurements: `maxDisplacementM` (with its frame and particle), `p99DisplacementM`,
`meanDisplacementM`, `displacementSamples`, `minColliderClearanceM` (with its frame),
`colliderOverlapSamples`, `colliderOverlapPinnedSamples`, `colliderOverlapFreeSamples`,
`overlapFrames` (with `firstOverlapFrame` / `lastOverlapFrame`), the depth histogram
`overlapSamplesDeeperThan1cm` / `2cm` / `5cm` / `8cm`, `worstOverlapClearanceM` (with frame,
particle and collider), `worstFreeOverlapClearanceM` (with frame), `worstPinnedOverlapClearanceM`
(with frame), `overlapsByCollider` (one count per collider: the eleven names of `colliderBones`),
`rigidReferenceErrorM` and `colliderContacts` (collider contacts of the last solver step, the
check that collision is active). Hand-capsule overlaps are measured every frame from the hand
capsule segments whether or not a hand collider is simulated: `handOverlapSamples` /
`handOverlapFrames` (with first / last frame), `handOverlapLeftSamples` / `handOverlapRightSamples`,
`handOverlapPinnedSamples` / `handOverlapFreeSamples` / `handOverlapFreeFrames`,
`worstHandOverlapDepthM` (with frame, particle and hand) and `worstFreeHandOverlapDepthM` (with
frame, particle and hand). A hand overlap is a cloth particle whose centre lies within the hand
capsule radius (0.042 m), i.e. depth = radius − distance to the hand capsule axis; it is not the
particle-radius clearance the collider overlap fields use, so a hand overlap is deeper than a
collider overlap at the same pose. The gravity-probe fields are `gravityProbeMps2`,
`gravityProbeDropM`, `gravityProbeExpectedDropM`, `gravityProbeSteps` and `gravityProbe`. A
displacement is the distance of a
cloth particle from its rigid skinned position — the same rigid reference the spring-bone report
measures the skirt tail against (the anchor bone's transform applied to the rest offset). A
collider clearance is the distance from a particle centre to the capsule axis minus (capsule
radius + particle radius), so a negative clearance is a particle inside a capsule; overlaps are
counted per particle, per collider, per frame. The top-level report records `skirtCloth` (`obi` or
`off`) and `skirtClothRig`.

The skirt drape and prop-collision fields, added to the same object: material (`skinCompliance`, `maxCompression`,
`particleCollisionRadiusM`, `colliderThicknessM`), obstacles (`obstacleColliders`,
`obstacleNames`), prop/floor overlaps (`propOverlapSamples`, `propOverlapFreeSamples`,
`propOverlapPinnedSamples`, `propOverlapFreeDeeperThan1mm` / `1cm`, `propNearSamples`,
`propOverlapFrames` with first / last frame, `worstPropOverlapDepthM` / `worstFreePropOverlapDepthM` /
`worstPinnedPropOverlapDepthM` each with frame, particle and collider, `propOverlapsByCollider`),
body-overlap detail (`colliderOverlapFreeDeeperThan1mm` / `1cm` / `2cm`, `worstFreeOverlapParticle`,
`worstFreeOverlapCollider`), a safety check (`nonFiniteParticleSamples`, `minParticleHeightM`,
`maxParticleHeightM`) and the drape metric over the lying frames (`drapeLyingHeightM` = 0.25 m,
`drapeLyingFrames` with first / last frame, `drapeSamples`, `drapeMeanHeightM`, `drapeMaxHeightM`,
`drapeMinHeightM`, `drapeRigidMeanHeightM` (the rigid skinned skirt's own mean height over the
same samples), `drapeLapContactThresholdM` = 0.01 m, `drapeLapContactSamples` /
`drapeLapContactFraction` (a free particle sphere within 1 cm of either thigh capsule) and
`drapeFloorContactSamples` / `drapeFloorContactFraction` (a free particle sphere within ±1 cm of
the floor plane, i.e. touching it and not below it)). A frame counts as lying when the Hips and
the Chest bone centres are both below 0.25 m; clips with no lying frames report `drapeLyingFrames
0` and zero drape values. A prop/floor overlap is a particle sphere inside a prop or floor box
(depth = particle radius − signed distance to the box); the collider overlap fields use the same
sphere-radius clearance against the capsules.

The waistband-hold fields: the waistband hold (`waistbandPinCompliance`, `waistbandPinRotationalCompliance`,
`waistbandMaxDisplacementM`, `waistbandMeanDisplacementM`, `waistbandDisplacementSamples` — the
waistband particles' distance from their rigid skinned position, i.e. how far the ring yields),
the per-collider contact offsets (`colliderThicknessesM`), the limb mesh measurements
(`limbMeshExtents`, `thighMeshVertices`, `thighMeshRadialMedianM` / `P95M` / `MaxM` / `MaxCoveredM`,
`thighMeshTMin` / `TMax`, `waistbandRingRadiusMinM` / `MedianM` / `MaxM`), the mesh-surface
penetration metric (`meshSurfaceSubdivisions` = 8, `meshSurfaceSamplesPerTriangle` = 45,
`meshSurfaceSamplesPerFrame` = 9900, `meshSurfaceSamples`, `meshSurfaceColliderTests`,
`meshSurfaceOverlapSamples`, `meshSurfaceOverlapPinnedSamples`, `meshSurfaceOverlapFreeSamples`,
`meshSurfaceOverlapFrames` with first / last frame, `meshSurfaceOverlapFreeFrames`,
`meshSurfaceOverlapSamplesDeeperThan1cm` / `PinnedDeeperThan1cm` / `FreeDeeperThan1cm` /
`SamplesDeeperThan2cm`, `meshSurfaceWorstDepthM` (with frame, sample, collider, pinned),
`meshSurfaceWorstFreeDepthM` / `meshSurfaceWorstPinnedDepthM` (with frame, sample, collider),
`meshSurfaceOverlapsByCollider`, `meshSurfaceMaxDepthByCollider`, `meshSurfaceMinClearanceM` (with
frame and collider)) and the floor-contact drape fields (`drapeFloorContactSamples` /
`drapeFloorContactFraction`). A mesh-surface sample is a barycentric lattice point of a skirt
triangle (8 subdivisions, 45 per triangle, 220 triangles, 9900 per frame); it is inside a body
capsule when its distance to the capsule axis is below the capsule radius (depth = radius −
distance), and it is counted as waistband (pinned) when its triangle has a waistband vertex (70 of
the 220 triangles). The old particle-centre fields are unchanged.

The fine-mesh cloth fields: the fine cloth mesh (`skirtVertices` 1869, `skirtTriangles` 3520, `particles`
1848, and the `SKIRT-CLOTH cloth mesh` / `skirt mesh edge lengths` log lines), the per-frame arm-end
overlaps of the four hand and forearm capsules (`meshSurfaceArmOverlapFrames`,
`meshSurfaceArmOverlapFirstFrame` / `LastFrame`, `meshSurfaceArmOverlapSamples`,
`meshSurfaceArmSamplesDeeperThan1cm` / `meshSurfaceArmDeeperThan1cmFrames`,
`meshSurfaceArmWorstDepthM` with frame and collider, `meshSurfaceArmLongestRunFrames`,
`meshSurfaceArmLongestRunFirstFrame` / `LastFrame`, `meshSurfaceArmLongestRunSamples` /
`MaxDepthM`, `meshSurfaceArmSqueezedSamples` / `SqueezedFrames` (a surface sample inside an arm
capsule and another body capsule at the same time), `meshSurfaceArmMinEffectiveGapM` with frame
and pair (the smallest distance between an arm capsule axis and another body capsule axis minus
the two exclusion radii, radius + contact offset + particle radius; negative means no particle
sphere fits between them), `meshSurfaceArmByLimb` (frames, samples, worst depth, runs, longest run
per limb) and `meshSurfaceArmFrames` — one entry per frame with an arm-end overlap: frame, sample
counts pinned / free, max depth, deepest collider, per-limb sample counts and max depths,
deepest sample index and pinned flag, `deepestVertexMinAxisM` / `deepestVertexMinClearanceM`,
`deepestTriangleMaxEdgeM`, `squeezedSamples` / `squeezedPinnedSamples`, `minEffectiveGapM` /
`minEffectiveGapPair`), and the cloth edge stretch (`clothMeshMaxDeformedEdgeM` / `Frame`,
`clothMeshMaxEdgeStretchRatio` / `Frame`, `clothMeshStretchEdgesOver15x` / `Over2x` — the number
of fine edges over 1.5× / 2× rest at the worst-stretch frame). The log prints the same numbers
on the `SKIRT-CLOTH mesh surface arm ends` and `SKIRT-CLOTH cloth edges` lines.

The waistband-pin sweep fields: the pin collision filter (`pinCollisionFilter`, `pinCollisionCategory`,
`pinCollisionMask`, `pinnedCollisionsSkipped` — the colliders whose mask excludes the pinned
category, `none` when the filter is off), the skin-relative pin offset (`pinSkinOffsetMaxM`,
`pinSkinOffsetMeanM`, `pinSkinOffsetWorstFrame`, `pinSkinOffsetWorstParticle`,
`pinSkinOffsetSamples` — the pin target against the posed skinned skirt waistband position of
the same particle, every frame) and the rest ring against the posed body mesh
(`pinRingToBodySamples`, `pinRingToBodyInsideSamples`, `pinRingToBodyWorstInsideDepthM` with
frame and particle, `pinRingToBodyMeanDistanceM`, `pinRingToBodyMaxDistanceM` with frame — the
body-mesh inside vote and nearest-triangle distance at the 212 pin target positions). The log
prints the `SKIRT-CLOTH pin sweep:` and `SKIRT-CLOTH pin rest ring vs posed skinned waist:`
lines.

Run the walk demo clip with the cloth:

```sh
xvfb-run -a -s "-screen 0 1280x720x24" Unity -batchmode -projectPath tools/unity-visual-check \
  -executeMethod UnityVisualCheck.Editor.Sequence.Run \
  -vcDirection 0.80,0.10,0.60 -vcDistance 4.2 -vcStripes off \
  -vcSkirtCloth obi \
  -vcOut /tmp/vrm-soma-retarget-demo-frames-obi
```

Measured (2026-12-27, Unity 6000.7.0f1, xvfb, 1920 × 1080, humanis-default, the four committed
demo clips with `-vcSkirtCloth obi -vcSpringBones on -vcSpringGravity 0.3 -job-worker-count 1`;
the run logs are `artifacts/unity-visual-demo/logs/r6-*.log`, the frames in
`artifacts/unity-visual-demo/frames-obi-r6/`). This is the fine-mesh cloth round: the skirt cloth mesh
is subdivided (order 4: 1869 vertices, 3520 triangles, 1848 particles, rest edges at most
0.026 m), the hand capsule radius is the measured 0.039 m with a 0.002 m contact offset, the
waistband is 212 dynamic pins at compliance 2.000, the solver runs 12 substeps / 12 distance /
6 collision iterations, and the mesh-surface metric also measures the arm-end overlaps per frame
(see "Cloth", "Pins", "Collision" and "Solver" above). The initial Obi cloth, hand-collider, skirt drape and prop-collision and
waistband-hold numbers are superseded. motionbricks-demo re-rendered the four demo clips with the round-9 rig
(initial particle positions clamped to the floor plane, 1 contact pass): every fine-mesh cloth number
above reproduces exactly except `pose_puppet`'s prop/floor overlap samples (1 850 → 1 844),
collider contacts (844 → 843) and drape lap contact (37.19 → 37.21 %, floor 59.67 %); the two
seated scenarios use `-vcClothContactPasses 2` (see "Validation scenarios" above). The self-collision
refresh of the same rig re-reports `pose_puppet` at 1 850 prop/floor samples, 844 collider
contacts and drape lap contact 37.19 % / floor 59.67 % (the fine-mesh cloth numbers, and twice
reproducible); `walk`, `moving_chair` and `parkour` reproduce exactly. The refreshed
`motionbricks-*.sequence-report.json` files carry those numbers and the new self-collision fields.

| Clip | Camera (D-4) | Frames | Exit | `failures` | Cloth particles / pinned | Solver steps | Max displacement | p99 / mean | Min body clearance | Body overlap samples (pinned / simulated) | Overlap frames | Collider contacts | Obstacles | Prop/floor overlap samples (pinned / simulated) |
| --- | --- | ---: | ---: | ---: | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | --- |
| walk | 4.2 m, (0.80, 0.10, 0.60), follow z, plain floor | 91 | 0 | 0 | 1848 / 212 | 1812 | 0.232 m @ 48 | 0.193 / 0.101 m | −0.014 m @ 14 | 94 (0 / 94) | 7 (13..84) | 1118 | floor (1) | 0 |
| moving_chair | 5.1 m, (0.90, 0.10, 0.44), fixed, stripes on | 280 | 1 | 2 (mesh floor) | 1848 / 212 | 4080 | 0.329 m @ 96 | 0.249 / 0.115 m | −0.019 m @ 112 | 307 (105 / 202) | 52 (44..265) | 3496 | 12 chair boxes + floor (13) | 119 (0 / 119) |
| parkour | 5.1 m, (1, 0.10, 0), follow z, plain floor | 411 | 1 | 15 (3 mesh floor + 12 prop margin) | 1848 / 212 | 5652 | 0.619 m @ 318 | 0.396 / 0.127 m | −0.038 m @ 320 | 634 (236 / 398) | 51 (18..350) | 1330 | 4 course boxes + floor (5) | 145 (0 / 145) |
| pose_puppet | 5.6 m, (0.80, 0.10, 0.60), follow xz, plain floor | 229 | 1 | 3 (mesh floor) | 1848 / 212 | 3468 | 0.545 m @ 190 | 0.393 / 0.132 m | +0.001 m @ 52 | 0 (0 / 0) | 0 | 844 | floor (1) | 1850 (88 / 1762) |

- The `failures` are the same ones the spring-bone runs of the same clips record (the skinned mesh
  dipping below the 0.02 m floor limit, and the far parkour prop leaving the frame margin) — the
  cloth adds none (the walk clip is `SEQUENCE OK: 3 characters`); the clip failure lists are
  identical to the waistband-hold round, including the parkour prop margins and the mesh floor frames.
- **Mesh-surface penetration (waistband-hold metric, fine-mesh cloth result).** Every skirt triangle is
  sampled with a barycentric lattice of 8 subdivisions (45 samples per triangle, 220 source
  triangles, 9900 samples per frame); a sample is inside a body capsule when its distance to the
  capsule axis is below the capsule radius (depth = radius − distance); a sample is waistband
  (pinned) when its triangle has a waistband vertex (70 of the 220 triangles), else free. Before is
  the waistband-hold render (coarse 220-triangle mesh, hand radius 0.042 m with 0.016 m offset, 8
  substeps / 8 distance / 4 collision iterations); after is the table above (subdivided mesh,
  hand radius 0.039 m with 0.002 m offset, 12 substeps / 12 distance / 6 collision iterations, one
  job worker):

| Clip | Before: surface overlap samples (pinned / free) | Before: >1 cm / >2 cm | Before worst depth | After: surface overlap samples (pinned / free) | After: >1 cm / >2 cm | After worst depth | After worst free / pinned |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| walk (91 f) | 2,103 (8 / 2,095) | 9 / 0 | 0.0126 m @ 14 leftUpperLeg (free) | 245 (39 / 206) | 0 / 0 | 0.0100 m @ 14 leftUpperLeg (free) | 0.0100 @ 14 / 0.0073 @ 14 |
| moving_chair (280 f) | 29,248 (3,912 / 25,336) | 106 / 2 | 0.0265 m @ 206 leftHand (pinned) | 1,045 (645 / 400) | 52 / 0 | 0.0145 m @ 112 rightHand (free) | 0.0145 @ 112 / 0.0130 @ 66 |
| parkour (411 f) | 35,818 (4,104 / 31,714) | 1,984 / 1,164 | 0.0732 m @ 322 rightUpperLeg (free) | 1,906 (1,136 / 770) | 555 / 194 | 0.0370 m @ 284 rightHand (free) | 0.0370 @ 284 / 0.0370 @ 284 |
| pose_puppet (229 f) | 93,498 (6,297 / 87,201) | 116 / 0 | 0.0119 m @ 137 rightUpperLeg (free) | 0 (0 / 0) | 0 / 0 | none (min clearance 0.0029 m @ 80 rightHand) | — |

  After max depth by collider: walk leftUpperLeg 0.010 / rightUpperLeg 0.006 m; moving_chair
  rightHand 0.015 / rightUpperLeg 0.010 / leftUpperLeg 0.007 / leftHand 0.001 m; parkour rightHand
  0.037 / rightUpperLeg 0.034 / hips 0.033 / rightForearm 0.031 / leftUpperLeg 0.017 / leftHand
  0.009 / rightUpperArm 0.006 m; pose_puppet none. The target (no sample deeper than 1 cm) is met
  on pose_puppet (0 samples), walk (0, worst 1.0 cm at the thigh swing frame 14) and nearly on
  moving_chair (52 samples, none deeper than 1.5 cm, worst 1.45 cm where the hand presses the skirt
  onto the thigh, frames 108..126); parkour has 555 samples deeper than 1 cm in the run-up and
  vault frames 282..324, where the clip's own right forearm passes through the right thigh (the
  rig's own collider axes come within 0.002–0.10 m of each other; minimum effective gap −0.17 m at
  frame 297) and the tucked legs pass through the vault box — no cloth position is outside both
  capsules there (worst 3.7 cm @ 284 rightHand; waistband-hold 7.3 cm @ 322 rightUpperLeg). The parkour
  arm-end overlaps are those frames: right forearm 40 frames (longest run 29, 296..324, max
  3.1 cm), right hand 8 frames (max 3.7 cm @ 284), left hand 2 frames (0.9 cm).
- **Sustained hand and forearm overlaps (per frame).** The arm-end frames of the four
  hand and forearm capsules: frames with any surface sample inside them, the longest run of
  consecutive frames, its samples and deepest depth (`meshSurfaceArm*`; the per-frame array is in
  the reports). Before is the waistband-hold rig measured per frame with the same code (a
  measurement-only run, `-vcEvery 1000`; the cloth is nondeterministic, see "Determinism"):

| Clip | Before: frames / samples | Before: >1 cm | Before: worst / longest run | After: frames / samples | After: >1 cm | After: worst / longest run |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| walk (91 f) | 0 / 0 | 0 | — | 0 / 0 | 0 | — |
| moving_chair (280 f) | 34 / 718 | 97 in 8 frames | 0.0333 m @ 206 leftHand; 14 f (81..94) max 0.001 | 26 / 858 | 48 in 14 frames | 0.0145 m @ 112 rightHand; 19 f (108..126) max 0.0145 |
| parkour (411 f) | 18 / 714 | 289 in 17 frames | 0.0396 m @ 283 rightHand; 12 f (282..293) max 0.040 | 43 / 252 | 106 in 37 frames | 0.0370 m @ 284 rightHand; 29 f (296..324) max 0.0315 |
| pose_puppet (229 f) | 5 / 89 | 28 in 3 frames | 0.0296 m @ 89 leftHand; 5 f (85..89) max 0.0296 | 0 / 0 | 0 | — |

  After per limb (frames / samples / max depth): moving_chair right hand 26 / 838 / 0.015 m (four
  runs, longest 108..126), left hand 3 / 20 / 0.001 m, forearms 0; parkour right forearm 40 / 109 /
  0.031 m (three runs, longest 296..324), right hand 8 / 87 / 0.037 m @ 284, left hand 2 / 56 /
  0.009 m, left forearm 0; walk and pose_puppet none. Squeezed samples (a surface sample inside an
  arm capsule and another body capsule at once) 114 in 8 frames on moving_chair (frames 108..126,
  hand-vs-thigh gap down to −0.025 m) and 28 in 5 frames on parkour; the minimum effective gap (an
  arm capsule axis to another body capsule axis minus the two exclusion radii) is −0.097 m @ 55
  (leftForearm/leftUpperLeg) on moving_chair, −0.169 m @ 297 (leftForearm/leftUpperLeg) on parkour,
  −0.050 m @ 59 and −0.068 m @ 10 on walk and pose_puppet (no arm samples there). The fine mesh
  shows what the sustained frames are: on moving_chair the right hand rests on the lap for frames
  63..126 (four runs, longest 108..126) and the cloth there is stretched 5.9× by the hand-vs-thigh
  squeeze (largest deformed edge 0.091 m at frame 112 against 0.011–0.025 m rest edges), so the
  hand overlap is 1.45 cm where a free hand gets 0 cm.
- **Waistband hold.** The 212 waistband particles (the 213 fine ring vertices minus one) are held
  by dynamic pin constraints (linear compliance 2.000, rotational compliance off, inverse mass kept).
  Their displacement from the rigid skinned position (`waistbandMaxDisplacementM` /
  `waistbandMeanDisplacementM`): walk 0.201 / 0.070 m, moving_chair 0.258 / 0.080 m, parkour 0.388 /
  0.091 m, pose_puppet 0.218 / 0.051 m — the ring yields when a thigh or hand pushes it and the pin
  pulls it back to the hips when the limb moves away (32 pins at compliance 1.000, 0.138 /
  0.224 / 0.260 / 0.224 m max; the 212 fine pins at 1.000 held the ring about ten times stiffer, so
  the compliance was scaled to 2.000 — at 4.000 the ring sagged in the parkour vault, mesh-surface
  samples deeper than 1 cm 13,041 against 555).
- **Drape (pose_puppet, humanis-default, the 74 lying frames 80..153 where the Hips and Chest bone
centres are below 0.25 m; 121,064 free-particle samples — the subdivided mesh has 14× the free
particles, so the sample counts are not comparable with skirt drape and prop-collision pass's 7,400 but the fractions are).**
Before is the hand-collider material and colliders with no floor collider, run with the same skirt drape and prop-collision
metric code (0.51 % lap contact); after is the table above:

| Metric | hand-collider (stiff cone) | skirt drape and prop-collision (draped) | waistband-hold | fine-mesh cloth |
| --- | ---: | ---: | ---: | ---: |
| Mean free-particle height | 0.0639 m | 0.0583 m | 0.0524 m | 0.0534 m |
| Max free-particle height | 0.3306 m | 0.2918 m | 0.2516 m | 0.2636 m |
| Min free-particle height | −0.1792 m (hanging through the floor) | −0.0067 m | −0.0094 m | −0.0523 m |
| Rigid skinned skirt mean height (same samples) | 0.0631 m | 0.0631 m | 0.0631 m | 0.0650 m |
| Lap contact (free particle sphere within 1 cm of either thigh capsule) | 38 / 7400 = 0.51 % | 989 / 7400 = 13.36 % | 2800 / 7400 = 37.84 % | 45027 / 121064 = 37.19 % |
| Floor contact (sphere within ±1 cm of y = 0) | 268 / 7400 = 3.62 % | 3893 / 7400 = 52.61 % | 4472 / 7400 = 60.43 % | 72238 / 121064 = 59.67 % |

What changed: the hem ring no longer stands off the body as a rigid cone. At the
diagnostic frame 110 the five front hem particles (127–131) are at height 0.11–0.17 m resting on
the thigh capsules (sphere clearance 0.002 m — the contact offset) against a rigid skinned height
of 0.28–0.34 m, and 60.4 % of the free-particle samples rest on the floor round the body (the
rigid skirt's own mean height is 0.063 m because its lower half hangs below y = 0). The mean height
barely moves because it compares a cone hanging below the floor with a skirt lying on it; the min
height (−0.179 m → −0.009 m), the lap and floor contact fractions and the max height tell the
change. The 0.252 m max is the fabric next to the waistband (the waistband ring sits at 0.27 m on
the lying hips); the 0.092 m thigh capsule raises the lap contact from 13.4 % to 37.8 % because
the lap contact is measured against the thigh capsule. fine-mesh cloth keeps the fractions (lap 37.19 %,
floor 59.67 %, mean height 0.0534 m, max 0.2636 m) but its finer mesh lets more particles slip
under the floor plane (min height −0.052 m, worst floor overlap 5.6 cm at frame 85).
- **Prop and floor collisions (obstacles).** Every solid object of the demo scene is an Obi
collider: the floor on every clip (1 obstacle), the 12 chair boxes (2 seats, 2 backs, 8 legs) of
moving_chair (13 obstacles), the 4 parkour boxes (duck bar, its two posts, vault box) plus floor
(5 obstacles). hand-collider registered only the floor and it was not wired yet (0 obstacles); the
rig now mirrors the props and the floor. Overlap samples (a particle sphere inside a box; free /
pinned), worst depth, frames:

| Clip | Colliders | Prop/floor overlap samples | Frames | Worst depth | Worst free depth | By collider |
| --- | --- | ---: | --- | ---: | ---: | --- |
| moving_chair | 13 | 119 (0 / 119), 47,990 near | 20 (48..267) | 0.0116 m @ 184 (chair_a_seat) | 0.0116 m @ 184 chair_a_seat | seat A 59, seat B 60, others 0 |
| parkour | 5 | 145 (0 / 145), 2,903 near | 6 (280..319) | 0.0275 m @ 280 (vault_box) | 0.0275 m @ 280 vault_box | vault_box 145, duck bar / posts / floor 0 |
| pose_puppet | 1 | 1,850 (88 / 1,762), 141,498 near | 48 (35..152) | 0.0563 m @ 85 (floor) | 0.0563 m @ 85 floor | floor 1,850 |
| walk | 1 | 0 | — | — | — | floor 0 (skirt stays 0.50–0.86 m high) |

Read: the finer cloth has 14× the particles, so these counts are larger than waistband-hold pass's
(7 / 25 / 135): on moving_chair the seated skirt rests on both chair seats with a worst
penetration of 1.16 cm (1.08 cm); on parkour the skirt touches only the vault box
during the vault frames 280..319, where the clip's own tucked legs pass through the box volume
(2.75 cm into the box at frame 280, waistband-hold 3.94 cm); on pose_puppet the lying skirt sinks
5.63 cm under the floor at frame 85 (waistband-hold 2.37 cm, minimum particle height −0.052 m against
−0.020 m) because more particles are squeezed between the lying body and the floor plane (the
floor contact fraction is unchanged at 59.7 %). `nonFiniteParticleSamples` is 0 on all four clips
and the particle height ranges are sane (walk 0.495–0.858 m, moving_chair 0.319–0.941 m, parkour
0.161–1.104 m, pose_puppet −0.052 to 0.929 m — no tunnelling or explosion).
- Where the body overlaps are (particle level, a particle centre inside a capsule radius + 4 mm
particle radius): 94 (0 / 94), 307 (105 / 202), 634 (236 / 398), 0 (0 / 0) on walk / moving_chair /
parkour / pose_puppet (3, 5, 64, 44). The subdivided mesh has 14× the particles (1,848
against 132), so raw counts scale with density; per 1,000 particle-frames the overlap samples are
walk 0.250 → 0.559, moving_chair 0.135 → 0.593, parkour 1.180 → 0.835, pose_puppet 1.456 → 0.000
(coarse waistband-hold → fine fine-mesh cloth): walk and moving_chair rise because the finer cloth fills the
narrow pocket between the two thighs in the walk stride and the hand-on-thigh squeeze with more
particles; parkour and pose_puppet fall. The depth is the criterion that did not regress: worst
simulated clearance (`worstFreeOverlapClearanceM`) −0.014 / −0.019 / −0.020 / +0.001 m on walk /
moving_chair / parkour / pose_puppet (−0.017 / −0.010 / −0.075 / −0.013 m), overlap
frames 7 (13..84) / 52 (44..265) / 51 (18..350) / 0 (3 / 5 / 28 / 22), free samples
deeper than 1 cm 16 / 16 / 65 / 0 (1 / 0 / 28 / 3). By collider (moving_chair): leftHand
54, rightHand 215, rightUpperLeg 30, leftUpperLeg 8; (parkour): rightUpperLeg 405, hips 87,
leftUpperLeg 86, rightHand 30, leftHand 23, rightForearm 3; (walk): leftUpperLeg 61,
rightUpperLeg 33.
- Hand colliders — samples of a cloth particle whose centre is within the 0.039 m hand capsule
radius (waistband / simulated cloth), worst depth: walk 0; pose_puppet 0; moving_chair 80 (22 / 58)
in 20 frames (63..265), worst 0.0145 m @ 112 rightHand; parkour 25 (8 / 17) in 5 frames
(195..287), worst 0.0147 m @ 282 rightHand (0 / 0 / 6 / 6 / 0, worst 0.023 m). With the
hand offset reduced from 0.016 m to 0.002 m and the fine mesh the particle-centre hand counter now
sees the same hand-on-lap contact as the mesh-surface metric (the 0.039 m capsule is the measured
hand mesh radial max; the hand offset is 0.002 m, effective collider 0.041 m).
- Gravity: the solver's gravity is applied — `_solver.gravity = (0, −9.81, 0)` (`GravityY =
-9.81f`; the solver transform is identity, so it is world down) and every clip's report records
`skirtCloth.gravityY = -9.8100004196167` for humanis-default (the two skirtless characters report
0 with `enabled: false`). The rig also proves it acts: `ToReport` runs a free-fall probe on a
temporary solver with the same gravity (4-particle quad cloth starting at y = 1, every constraint,
aerodynamics and collision off, damping 0, sleeping off, 30 × 1/30 s = 12 substeps of 1/360 s
each); the end velocity over elapsed time reads `gravityProbeMps2` 9.8070 m/s² and the drop
`gravityProbeDropM` 4.9184 m against the semi-implicit Euler expectation `gravityProbeExpectedDropM`
4.9186 m. At 12 substeps the per-substep gravity velocity (9.81 / 360 = 0.027 m/s) has a kinetic
energy (0.00037 m²/s²) below Obi's default 0.0005 m²/s² sleep threshold, so a sleeping probe
particle would be held at its previous position; the probe switches sleeping off (and read 0.000
before it did), the main cloth keeps it.
- Warm-up: 60 steps before frame 0, counted in `solverSteps` (1812 = (60 + 91) × 12, 4080 = (60 +
280) × 12, 5652 = (60 + 411) × 12, 3468 = (60 + 229) × 12).
- Determinism: the step is fixed at 1/30 s with 12 substeps, and the fine-mesh cloth render was run with
  Unity's `-job-worker-count 1`: the Burst solver's collision contact order decides which side a
  cloth patch squeezed between two overlapping capsules comes out on, and with the default worker
  count two runs landed on two different outcomes (moving_chair mesh-surface samples deeper than
  1 cm 18 vs 256–290 at a 0.005 m hand offset; pose_puppet 0 vs 579 at 0.004 m). With one worker
  the same command reproduced the same numbers twice (walk 245 overlaps / 0 deeper than 1 cm,
  moving_chair 1,045 / 52, parkour 1,906 / 555, pose_puppet 0 / 0). The bulk numbers (max
  displacement, p99, drape heights) are stable across runs either way.
- Seed-san and Sakurada_Fumiriya have no skirt-weighted triangles: their `skirtCloth` object is
absent (`skirtClothRig` still describes the rig) and their renders are the spring-bone renders;
`-vcSkirtCloth off` (the default) is the spring-bone render for all three characters.
- The spring-bone numbers of the same clips for comparison (skirt tail displacement 0.287 / 0.181 /
0.248 m on pose_puppet / moving_chair / parkour, walk 0.171 m) are in
- The media committed in the fine-mesh cloth round: `docs/media/demo-walk.gif` 4.75 MB (960 × 480, 90
frames), `demo-walk-single.gif` 1.82 MB (960 × 540, 90 frames), `demo-walk.mp4` 0.71 MB,
`demo-walk-poster.png` 0.38 MB; `docs/validation/unity-visual/motionbricks-pose-puppet.gif`
4.34 MB (228 encoded frames = 229 clip frames, 960 × 480, 30 fps, 48 colours),
`motionbricks-moving-chair.gif` 4.76 MB (186 frames at 20 fps, 960 × 480, 48 colours),
`motionbricks-parkour.gif` 4.84 MB (273 frames at 20 fps, 720 × 360, 40 colours);
three 1080p MotionBricks MP4s (1.05 / 1.69 / 2.60 MB; removed in demo media rebuild); the three
`motionbricks-*.sequence-report.json` in `docs/validation/unity-visual/`.
- Caveat: Obi is not distributed with this repository (the package is git-ignored, `OBI_PRESENT`
comes from the git-ignored `Assets/csc.rsp`); the repository default and the clean-checkout path
stay the VRM spring-bone skirt.
### Joint, palm and pelvis proxies and the synchronisation proof

joint/palm/pelvis proxy added two things to the rig: a measurement of nine extra body proxies (the review's first
priority) and a per-frame animation → physics synchronisation proof. **The nine extra proxies are
measured but not created**: each one broke the fine-mesh cloth numbers, so the collider set stays the
eleven capsules of fine-mesh cloth (the module constants `ProxyElbows`, `ProxyWrists`, `ProxyPalms`,
`ProxyKnees`, `ProxyPelvis` in `ObiSkirtClothRig.cs` are all `false`).

Measured at rig creation from the character's own mesh at rest (dominant-weight vertices around
each proxy's own axis; the `SKIRT-CLOTH proxy measure` log lines, the `jointProxyRadiiM` /
`jointProxySpans` report fields; humanis-default):

| Proxy (L/R) | Axis (bone-length fractions) | Radius | Vertices | Span |
| --- | --- | ---: | ---: | ---: |
| elbow | elbow joint (LowerArm), 0.15 of the upper arm and 0.15 of the forearm either side | 0.065 m | 56 | 0.066 m |
| wrist | wrist joint (Hand), 0.15 of the forearm and 0.15 of the hand | 0.066 m | 93 | 0.042 m |
| palm | knuckle bar IndexProximal → LittleProximal (the four finger-proximal bones' vertices) | 0.039 m | 176 | 0.050 m |
| knee | knee joint (LowerLeg), 0.15 of the thigh and 0.15 of the shin | 0.058 m | 84 | 0.114 m |
| pelvis | Hips bone → crotch (0.14 of the thigh below the hip-joint midpoint), Hips-dominant vertices within half a hip-joint separation of the midline | 0.164 m | 105 | 0.091 m |

The constants that used to be absolute humanis-default lengths are now fractions: the hand fallback
length is `HandFallbackLengthFraction` 0.30 of the forearm bone length (the old 0.09 m constant),
the joint spans `JointSpanFraction` 0.15 of the adjacent bone, the pelvis `PelvisCrotchFraction`
0.14 of the thigh and `PelvisBandFraction` 0.5 of the hip-joint separation. The eleven fine-mesh cloth
capsule radii and contact offsets are unchanged.

What the probes measured (humanis-default only, `-vcEvery 1000`, `-job-worker-count 1`; sample
counts are the mesh-surface metric, order surface samples / deeper than 1 cm / worst depth):

| Rig | walk | moving_chair | parkour | pose_puppet | pose_puppet drape lap / floor |
| --- | --- | --- | --- | --- | --- |
| fine-mesh cloth (kept) | 245 / 0 / 0.0100 | 1 045 / 52 / 0.0145 | 1 906 / 555 / 0.0370 | 0 / 0 / — | 37.19 % / 59.67 % |
| all nine capsules | 270 / 58 / 0.0201 | 9 625 / 2 017 / 0.0334 rightPalm | 11 117 / 5 007 / 0.0899 leftUpperLeg | 2 241 / 988 / 0.0633 rightWrist | 6.31 % / 39.69 % |
| without the pelvis | 249 / 4 / 0.0108 | 7 059 / 1 641 / 0.0387 rightWrist | 5 949 / 2 028 / 0.0839 leftUpperLeg | 1 376 / 452 / 0.0620 rightWrist | 11.09 % / 37.93 % |
| elbows and knees | 229 / 4 / 0.0108 | 1 072 / 50 / 0.0135 rightHand | 2 302 / 598 / 0.0499 rightElbow | 0 / 0 / — | 37.04 % / 59.67 % |
| knees only | 229 / 4 / 0.0108 | 1 072 / 50 / 0.0135 rightHand | 1 766 / 626 / 0.0416 rightUpperLeg | 0 / 0 / — | 37.04 % / 59.67 % |
| none | 245 / 0 / 0.0100 | 1 045 / 52 / 0.0145 | 1 906 / 555 / 0.0370 | 0 / 0 / — | 37.19 % / 59.67 % |

The pelvis capsule (0.164 m = the measured pelvis depth) engulfs the lap/floor wedge in
pose_puppet, where the clip sinks the body ~0.4 m into the floor; the wrist and elbow capsules are
the sleeve radii (0.066 / 0.065 m), which the fine-mesh cloth forearm already covers with its contact
offset (radius 0.032 + 0.036 = 0.068 m effective) — they add no collision coverage but the
mesh-surface metric measures against the capsule radius and counts the sleeve. Rest-pose coverage
of the proxied body vertices (2 869 on humanis-default) is 2 155 (75.1 %) with the eleven
capsules and 2 556 (89.1 %) with the nine extra ones (`proxyCoverageBefore` / `proxyCoverageAfter`,
`proxyCoverageByBone`); the adjacent-pair overlap check (`proxyAdjacentWorstGapM`,
`proxyAdjacentPairs`; axis distance minus the two radii, negative = overlapping) was negative on
every pair in the all-nine probe (worst −0.053 m leftForearm/leftWrist). The report keeps
`jointProxies` 9 (measured) and `jointProxyColliders` 0 (created).

**Synchronisation proof.** Every clip frame runs: clip pose applied to the humanoid bones → skeleton
transforms final → collider transforms set from the bones → `Physics.SyncTransforms()` → collider
world update → cloth solve → measurements → bake and render (`syncOrder`; the order was already
the sequence renderer's). After the collider-world update `MeasureColliderSync` re-reads the
endpoints from the bones and compares the capsule's read-backs with the centre the bones give in
that same frame: the Unity transform position, the Unity physics shape `CapsuleCollider.bounds.center`
(only current after `Physics.SyncTransforms()`), the Obi collider world's
`colliderTransforms[handle].translation` and `colliderAabbs[handle].center`; it also compares the
Obi copy with the previous frame's bone centre and counts a read-back that still holds the previous
frame's centre while the bone moved as a stale read. On the four clips: 1 001 / 3 080 / 4 521 /
2 519 checks, **stale reads 0**, max same-frame difference 3.0e-8 m (transform), 2.4e-7 m (bounds),
3.0e-8 m (Obi world), 2.4e-7 m (Obi AABB); max bone motion of a collider centre 0.065 / 0.047 /
0.080 / 0.095 m (frames 14 / 168 / 314 / 52). Fields: `syncOrder`, `syncFrames`, `syncChecks`,
`syncMovedChecks`, `syncStaleReads`, `syncMaxColliderToBoneM`, `syncMaxPhysicsBoundsToBoneM`,
`syncMaxObiWorldToBoneM`, `syncMaxObiAabbToBoneM`, `syncMaxMoveM` (each with its frame).

### Validation scenarios, fast-hand tunnelling check and solver cost

validation-scenario adds four synthetic validation scenarios (61 frames at 30 fps each, authored with
`--author-scenarios` in the clip generator, see its README) rendered through the same sequence
renderer on humanis-default (`-vcSkirtCloth obi -vcSpringGravity 0.3 -vcCharacter humanis-default
-vcStripes off -job-worker-count 1`): `arms_crossing` (hands sweep across the front of the skirt),
`hand_on_thigh` (hand presses the skirt against the right thigh and holds), `sit_on_floor`
(standing → crouch → seated on the floor) and `stand_up` (seated → crouch → standing). Render the
seated ones with `-vcDistance 5.8` so the low silhouette keeps the 2 % viewport margin and with
`-vcClothContactPasses 2` (see below); the two standing scenarios and the demo clips
run at the default 1 contact pass.

motionbricks-demo (round 9) changed the two seated scenarios' clips, clamps the initial cloth positions to
the floor plane and adds the contact-pass option; all four scenarios now pass. The clip changes
(`ScenarioClips.cs`): the pose
is grounded on the humanis-default fixture (the rest-normalised rotations are applied to the
humanis skeleton and the lowest rest-mesh contact proxy — shoe sole corners, pelvis underside,
thigh/shin radial-profile spheres — is set on y = 0; the previous SOMA-space capsule proxies
were 4–5 cm off for the seated humanis body); the seated pose keeps the pelvis upright with the
torso reclined 52° through the spine (a reclined pelvis swings the pinned waistband ring below
the floor) and the hands beside the hips; the sit/stand transition is 42 frames (was 26), which
halves the per-substep arm-end motion to 3.59 mm (0.90× the particle radius) and fits the clip.
The initial particle positions are clamped to the floor plane (`InitialiseParticles`: a particle
whose rigid skinned position is below y = 0 starts at the 0.006 m floor standoff; the seated
skinned hem reaches 0.18 m below the floor, which the 0.2 m thick floor collider pushed out of
its bottom face). `-vcClothContactPasses <1..4>` (default 1,
`SkirtCloth.ContactPasses`, report field `contactPasses`) runs the clip step as that many
sub-steps of `Substeps / passes` substeps (same 12 substeps and 1/360 s substep) so the Obi
collider contacts, generated once per `StartSimulation` call, are refreshed mid-step: with 1 pass
a free-falling skirt hem (2.2 m/s at frame 42 of `sit_on_floor`) is 0.030 m deep in the floor for
a frame (mesh-floor failure); with 2 passes the floor overlap is 5 samples worst 0.0024 m and the
scenario passes. Two passes change the demo clips' numbers (measured: `pose_puppet` 0 → 14
surface samples, drape 36.1 / 57.6 %, stretch 10.2×; `moving_chair` stretch 7.9×, prop/floor 405
samples), so they keep 1 pass. Collision iterations 6 vs 8 (1 pass) are identical, so 6 is kept;
substeps stayed 12.

New `skirtCloth` report fields:

- contact passes: `contactPasses` (1 by default, 2 for the two seated scenarios);
- solver cost: `solveFrames`, `solveSubsteps`, `solveTotalMs`, `solveMeanMsPerFrame`,
  `solveMinMsPerFrame` / `solveMinMsFrame`, `solveMaxMsPerFrame` / `solveMaxMsFrame`,
  `solveWarmupMs`, `solveWarmupSteps`, `solveWarmupMeanMsPerStep` (Stopwatch around
  `StartSimulation` + `CompleteSimulation` in `Step` and `WarmUp`; 1848 particles, 12 substeps);
- fast-hand tunnelling: `armEndMaxFrameMoveM` / `armEndMaxFrameMoveFrame` /
  `armEndMaxFrameMoveCollider` (the worst frame-to-frame motion of the four fine-mesh cloth arm-end
  capsules, hands and forearms), `armEndWorstSubstepMoveM` (= frame move / substeps),
  `armEndSubstepOverParticleRadius`, `restEdgeMinM`, `restEdgeMedianM`,
  `armEndSubstepOverRestEdgeMin`, `armEndSubstepOverRestEdgeMedian`, and the swept-segment test
  `armSweepNearFrames` (frames with an arm-end capsule axis within `ArmSweepNearM` = 0.06 m of a
  cloth vertex), `armSweepEdgeTests` (fine cloth triangle edges tested against the frame sweep quad
  of the capsule axis, Möller–Trumbore segment–triangle), `armSweepCrossings`,
  `armSweepFirstCrossingFrame`, `armSweepFirstCrossingCollider`;
- arm contact: `armEndMinClearanceM` / `armEndMinClearanceFrame` / `armEndMinClearanceCollider`
  (closest mesh-surface sample to an arm-end capsule), `armEndContactBandM` (0.008 m),
  `armEndContactFrames` and the longest run `armEndContactLongestRunFrames` /
  `armEndContactLongestRunFirstFrame` / `armEndContactLongestRunLastFrame`.

self-collision fields: `skirtCloth` gains the self-collision report (`selfCollisionParticles` — the
particles whose solver phase carries the `SelfCollide` flag, 1848 when `-vcClothSelfCollisions on`
and 0 when off; `particleCollisionIterations` = 1; `particleContacts` — particle-particle contacts
of the last step; `particleContactFrames`; `particleContactsMax`), and each character report gains
the `debugCloth` object (`enabled`, `note`, `file`, `frame`, `worstPenetrationM`, `minClearanceM`,
`surfaceSamples`, `colliders`, `particles`, `pinnedParticles`, `markers`, `markersInView`,
`bodyMarkers`, `bodyMarkersInView`, `redPixels`, `bytes`). The top-level report records
`clothSelfCollisions` and `debugCloth` (booleans).

body-mesh penetration fields: the actual body-mesh penetration metric (`bodyMeshSurface*`) — the second
measure next to the capsule-proxy `meshSurface*` one (the earlier fields keep their meaning and
are the proxy measure). The mesh topology is reported once: `bodyMeshSurfaceTriangles` 10774,
`bodyMeshSurfaceVertices` 6642, `bodyMeshSurfaceWeldedVertices` 5507, `bodyMeshSurfaceComponents`
20, `bodyMeshSurfaceBoundaryEdges` 222, `bodyMeshSurfaceNonManifoldEdges` 40,
`bodyMeshSurfaceSamplesPerFrame` 9900, `bodyMeshSurfaceRayCount` 24, `bodyMeshSurfaceMethod`.
Per clip, on the same 9900 samples/frame: `bodyMeshSurfaceSamples`,
`bodyMeshSurfaceInsideSamples`, `bodyMeshSurfaceInsidePinnedSamples`,
`bodyMeshSurfaceInsideFreeSamples`, `bodyMeshSurfaceInsideFrames` (with
`bodyMeshSurfaceInsideFirstFrame` / `bodyMeshSurfaceInsideLastFrame`),
`bodyMeshSurfaceInsideSamplesDeeperThan1cm`, `bodyMeshSurfaceInsidePinnedDeeperThan1cm`,
`bodyMeshSurfaceInsideFreeDeeperThan1cm`, `bodyMeshSurfaceInsideSamplesDeeperThan2cm`,
`bodyMeshSurfaceWorstDepthM` / `…WorstDepthFrame` / `…WorstDepthSample` / `…WorstDepthPinned`,
`bodyMeshSurfaceWorstFreeDepthM` / `…WorstFreeFrame` / `…WorstFreeSample`,
`bodyMeshSurfaceWorstPinnedDepthM` / `…WorstPinnedFrame` / `…WorstPinnedSample`,
`bodyMeshSurfaceWorstWinding` / `bodyMeshSurfaceWorstWindingFrame` (the exact generalised winding
number of the body mesh at the worst inside sample: about 1.2–1.9 inside the body skin, 0.4–0.7
inside the top's open bowl only, about 0 outside). `bodyMeshSurfaceFrames` is one entry per frame
with a proxy overlap or a body-mesh penetration: `frame`, `proxySamples` / `proxyPinnedSamples` /
`proxyMaxDepthM` / `proxyDeepestCollider`, `bodySamples` / `bodyPinnedSamples` / `bodyFreeSamples`
/ `bodyMaxDepthM` / `bodyWorstSample` / `bodyWorstPinned` / `bodyWorstWinding`,
`capsuleIntersections` (the frame's capsule-capsule pairs and overlaps) / `capsuleIntersectionPair`
/ `capsuleIntersectionM` (the largest one), `minEffectiveGapM` / `minEffectiveGapPair` (axis
distance − radius − contact offset − particle radius of both colliders, most negative pair),
`squeezedSamples` / `squeezedPinnedSamples` / `squeezedParticles` / `squeezedPinnedParticles`.
Method: every frame `BakeMesh` + `localToWorld` of the `Body` renderer minus the skirt's 220
triangles (10774 triangles) into a world BVH; inside = the algebraic ray-crossing count
(Möller–Trumbore, no back-face culling) averaged over 24 fixed directions above 0.5; depth =
distance to the nearest body triangle. The `SKIRT-CLOTH body mesh surface:` log line prints the
same numbers; the metric adds 0.6–1.2 s per frame. `debugCloth` gains `bodyMarkers` and
`bodyMarkersInView`; the overlay draws orange (255, 140, 0) body-mesh markers after the red
capsule markers. The two-measure tables and the per-frame classification of the residual frames
are in [docs/validation/unity-visual.md](../../docs/validation/unity-visual.md), section
"Actual body-mesh penetration and the residual frames".

layer-split fields: the body-mesh metric is split by layer. The `Body` renderer's sub-meshes are
classified by material name - a material name containing `SKIN` is the **skin layer**
(`F00_002_02_Body_00_SKIN`, 7 732 triangles, 4 648 vertices), every other sub-mesh of the same
renderer is the **clothing layer** (`F00_002_01_Tops_01_CLOTH` blouse top, 1 902 triangles after
the skirt cut; `F00_002_01_Shoes_01_CLOTH` 760; `F00_000_HairBack_00_HAIR` 380: 3 042 triangles,
1 879 vertices). The skin triangles are stored first, so the whole-mesh vote is the exact sum of
the two layer votes and the whole-mesh winding the sum of the two layer windings: every
`bodyMeshSurface*` field and `bodyMeshSurfaceFrames` entry keeps its meaning and value. New
fields: `bodyMeshSkinSurface*` and `bodyMeshClothSurface*` - the whole-body field set mirrored:
`…Triangles`, `…Vertices`, `…Materials`, `…InsideSamples`, `…InsidePinnedSamples`,
`…InsideFreeSamples`, `…InsideSamplesDeeperThan1cm`, `…InsidePinnedDeeperThan1cm`,
`…InsideFreeDeeperThan1cm`, `…InsideSamplesDeeperThan2cm`, `…InsideFrames`, `…InsideFirstFrame`,
`…InsideLastFrame`, `…WorstDepthM`, `…WorstDepthFrame`, `…WorstDepthSample`, `…WorstDepthPinned`,
`…WorstFreeDepthM`, `…WorstFreeFrame`, `…WorstFreeSample`, `…WorstPinnedDepthM`,
`…WorstPinnedFrame`, `…WorstPinnedSample`, `…WorstWinding`, `…WorstWindingFrame`;
`bodyMeshLayerMethod` (the classification in words); `bodyMeshSurfaceInsideBothLayersSamples`,
`bodyMeshSurfaceInsideNeitherLayerSamples` and `bodyMeshSurfaceLayerOnlySamples`; and
each `bodyMeshSurfaceFrames` entry gains
`skinSamples`, `skinPinnedSamples`, `skinFreeSamples`, `skinMaxDepthM`, `skinWorstSample`,
`skinWorstWinding`, `clothSamples`, `clothPinnedSamples`, `clothFreeSamples`, `clothMaxDepthM`,
`clothWorstSample`, `clothWorstWinding`, plus the spatial skin-penetration diagnostic per-frame accounting
`skinClothBothSamples`, `skinClothNeitherSamples` and `layerOnlySamples`. A sample is inside a layer when that layer's own
24-direction vote is above 0.5; the layer depth is the distance to the nearest triangle of the
same layer; the layer winding is the exact generalised winding number of that layer alone at the
layer's worst sample of the frame. The counts account as
`whole = skin + clothing - both + neither - layerOnly` (`layerOnly` = skin + clothing - both +
neither - whole: samples whose single layer vote is above 0.5 while the whole-mesh sum is not,
the other layer's vote being negative). The `SKIRT-CLOTH body mesh layers:` log line prints the
definition and the per-layer totals. The layer split, its validation on the open-hem sample and
the rest skirt lattice, and the collision-profile prototype candidate re-test are in
[docs/validation/unity-visual.md](../../docs/validation/unity-visual.md), section "Body-mesh
layer split and collision-profile re-test", and
[docs/validation/collision-profile.md](../../docs/validation/collision-profile.md), section
"Layer-split body-mesh metric and candidate re-test".

The measured numbers (humanis-default, reports in
[docs/validation/unity-visual/](../../docs/validation/unity-visual/) as `scenario-*.sequence-report.json`):

| Scenario | Surface > 1 cm / total / worst | Contact frames (run) | Max stretch | Arm-end substep (× radius, × min edge) | Crossings | Solve mean ms/frame | Failures |
| --- | --- | --- | ---: | --- | ---: | ---: | --- |
| arms_crossing | 0 / 0 / — | 26 (9) | 1.52 | 0.0030 m (0.75×, 0.28×) | 0 | 34.0 | 0 |
| hand_on_thigh | 0 / 0 / — | 34 (9) | 1.51 | 0.0036 m (0.89×, 0.34×) | 0 | 33.8 | 0 |
| sit_on_floor | 0 / 0 / — (min clearance 0.0043 m @ 0 rightHand) | 5 (5) | 1.42 | 0.0036 m (0.90×, 0.34×) | 0 | 40.2 | 0 |
| stand_up | 0 / 0 / — (min clearance 0.0045 m @ 40 leftUpperLeg) | 5 (5) | 1.52 | 0.0036 m (0.90×, 0.34×) | 0 | 40.2 | 0 |

The full threshold table, tunnelling reading and solver-cost table are in
[docs/validation/unity-visual.md](../../docs/validation/unity-visual.md). In short: all four
scenarios pass (no penetration, per-substep motion below the 4 mm particle radius and the 10.6 mm
minimum rest edge, 0 swept crossings, solve below 50 ms/frame). Before motionbricks-demo the two seated
scenarios failed (sit: 2 804 surface samples deeper than 1 cm, worst 0.084 m @ 33 hips, edge
stretch 17.70×, mesh floor −0.037 m @ 38, arm-end 0.0122 m/substep = 3.06× the radius; stand:
604 / 0.048 m @ 21, 19.71×, mesh floor −0.295 m @ 4, 0.0108 m/substep = 2.70×); the seated
scenarios' drape metric reports 0 lying frames because the upright seated chest joint is at
0.330 m, above the 0.25 m lying threshold — floor contact is in the prop/floor overlap line
(9 727 near-floor samples, 5 inside by ≤ 0.0024 m on `sit_on_floor`; 8 981 near, 0 inside on
`stand_up`).

### Cloth self-collision: measured, left off

`-vcClothSelfCollisions on|off` (default `off`) turns on the cloth's own particle-particle
collision. Obi's `ObiActor.SetSelfCollisions` only writes the particles' solver phases when
`Application.isPlaying`, so in a batch-mode edit-mode session the flag did nothing; the rig now
sets the `SelfCollide` bit on every cloth particle's solver phase itself (reported as
`selfCollisionParticles`, 1848 when on and 0 when off) and keeps Obi's default particle-collision
iterations (1). `particleContacts` / `particleContactsMax` / `particleContactFrames` report the
particle-particle contacts of the last step — the proof that the collision ran: the busiest steps
have 16 131 (walk), 21 030 (moving_chair), 38 996 (parkour), 17 959 (arms_crossing), 20 744
(sit_on_floor) and 25 482 (stand_up) contacts, and every frame of every clip has contacts.

The measurement pass ran the four demo clips and the four validation scenarios both ways
(`-vcClothSelfCollisions off` and `on`, humanis-default, `-vcSkirtCloth obi -vcSpringGravity 0.3
-job-worker-count 1`, every frame rendered; logs and reports under `artifacts/unity-visual-r10/`):

| Clip | Solve ms/frame off → on | Warm-up ms/step off → on | Surface samples > 1 cm off → on | Worst depth off → on | Max stretch off → on | Failures |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| walk (91 f) | 35.8 → 69.0 | 40.5 → 112.0 | 0 → 19 | 0.0100 m @ 14 leftUpperLeg → 0.0187 m @ 14 leftUpperLeg | 1.57× → 1.66× | 0 → 0 |
| moving_chair (280 f) | 39.2 → 75.1 | 41.6 → 113.2 | 52 → 39 | 0.0145 m @ 112 rightHand → 0.0121 m @ 116 rightHand | 5.92× → 7.30× | 1 → 1 |
| parkour (411 f) | 37.5 → 78.7 | 41.2 → 112.7 | 555 → 627 | 0.0370 m @ 284 rightHand → 0.0455 m @ 316 hips | 14.17× → 16.15× | 5 → 5 |
| pose_puppet (229 f) | 45.6 → 107.8 | 40.7 → 113.7 | 0 → 0 | none (min clearance 0.0029 m → 0.0013 m) | 7.63× → 4.00× | 1 → 1 |
| arms_crossing | 33.9 → 68.1 | 41.3 → 111.7 | 0 → 0 | none (min clearance 0.0045 m → 0.0047 m) | 1.52× → 1.52× | 0 → 0 |
| hand_on_thigh | 33.8 → 67.7 | 41.3 → 112.3 | 0 → 0 | none (min clearance 0.0036 m → 0.0048 m) | 1.51× → 1.52× | 0 → 0 |
| sit_on_floor | 40.0 → 83.0 | 44.8 → 129.0 | 0 → 0 | none (min clearance 0.0043 m → 0.0043 m) | 1.42× → 1.54× | 0 → 0 |
| stand_up | 39.7 → 87.7 | 47.3 → 148.8 | 0 → 0 | none (min clearance 0.0045 m → 0.0043 m) | 1.52× → 1.46× | 0 → 0 |

Decision: **left off** (the default). Self collision does reduce the total overlap-sample count
(walk 245 → 78, moving_chair 1 045 → 800, parkour 1 906 → 1 515) and improves moving_chair's worst
depth (1.45 → 1.21 cm), pose_puppet's stretch (7.63× → 4.00×) and minimum particle height
(−0.052 → −0.009 m), but it regresses the acceptance numbers: walk gains 19 samples deeper than
1 cm (worst 1.0 → 1.9 cm), parkour's deeper counts rise (555 → 627 over 1 cm, 194 → 311 over
2 cm, worst 3.7 → 4.55 cm on the hips, longest arm-end run 29 → 41 frames), moving_chair's
stretch rises 5.9× → 7.3× and its prop/floor overlaps 119 → 362 (worst 1.16 → 1.70 cm),
pose_puppet's prop/floor overlaps 1 850 → 2 392 and its floor drape contact drops 59.67 →
53.49 %, sit_on_floor's stretch rises 1.42× → 1.54× (prop/floor 5 → 9 samples), and the solve
cost is 1.9–2.4× (warm-up 2.4–3.1×) on every clip. The failures are unchanged on all eight
clips. The option stays available for local experiments; the full table (drape, arm-end,
prop/floor, per-frame numbers) is in
[docs/validation/unity-visual.md](../../docs/validation/unity-visual.md#cloth-self-collision-and-cloth-debug-visualisation).

### Cloth debug visualisation (`-vcDebugCloth on`)

`-vcDebugCloth on` (default off; needs `-vcSkirtCloth obi` and exits 2 with a message otherwise)
draws one annotated frame per clip into the output directory as `debug-<clip>.png` (using the
clip's `clipName`), alongside the normal `sequence-report.json` and frames. It renders the clip as
usual and chooses the frame to annotate with the same mesh-surface metric the validation uses:
among the rendered frames, the one whose skirt surface has the deepest sample inside a body
capsule; ties (including a clip with no penetration at all) go to the frame whose cloth comes
closest to a capsule (smallest clearance). The overlay is projected with that frame's own camera
and drawn on top of the rendered character (x-ray, no occlusion), so a penetration hidden inside
the body is visible:
- **cyan wireframes** — the eleven body capsule colliders (head and tail ring plus longitudinal
  lines), at the capsule radius the metric measures against;
- **light green dots** — the 1 848 free cloth particles (1 px radius);
- **yellow dots** — the 212 pinned waistband particles (2 px radius);
- **red discs** — one marker per skirt-surface sample (9 900 per frame) that is inside a body
  capsule, 3 px radius (4 px when the sample is deeper than 1 cm), drawn last on top.

The per-character report object `debugCloth` records `enabled`, `file`, `frame`,
`worstPenetrationM`, `minClearanceM`, `surfaceSamples`, `colliders`, `particles`,
`pinnedParticles`, `markers` (samples inside a capsule), `markersInView`, `redPixels` and
`bytes`; the console prints the same line, e.g. `humanis-default: cloth debug frame 14 ->
debug-soma_walk_demo.png (11 capsule wireframes, 1848 particles (212 pinned), 192 penetration
markers (192 in view), red pixels 986, worst depth 0.0100 m, min clearance -0.0100 m)`. The
committed scenario and MotionBricks reports were rendered with `-vcDebugCloth on`: the overlay
only reads the solved cloth state, and the rendered frames reproduce byte for byte.

Run one clip with the overlay (the README demo media and the default runs are unchanged — the
flag is opt-in):

```sh
xvfb-run -a -s "-screen 0 1280x720x24" Unity -batchmode -projectPath tools/unity-visual-check \
  -executeMethod UnityVisualCheck.Editor.Sequence.Run \
  -vcData artifacts/unity-visual-demo/parkour -vcCharacter humanis-default \
  -vcFollow z -vcDirection 1,0.10,0 -vcDistance 5.1 -vcStripes off \
  -vcProps tools/visual-clip-generator/demo-clips/parkour.props.json \
  -vcSkirtCloth obi -vcSpringGravity 0.3 -vcDebugCloth on -job-worker-count 1 \
  -vcOut ../artifacts/unity-visual-r10/debug-parkour
```

(The paths passed to the editor are absolute or relative to the Unity project directory.) The
eight worst-frame debug PNGs originally committed under `docs/validation/unity-visual/` were
removed in demo media rebuild; the measured marker and pixel counts from that pass remain below:

| Clip | Frame | Worst depth | Min clearance | Markers (in view) | Red pixels |
| --- | ---: | ---: | ---: | ---: | ---: |
| walk | 14 | 0.0100 m @ leftUpperLeg | −0.0100 m | 192 (192) | 986 |
| pose_puppet | 80 | none | 0.0029 m | 0 (0) | 0 |
| moving_chair | 112 | 0.0145 m @ rightHand | −0.0145 m | 46 (46) | 348 |
| parkour | 284 | 0.0370 m @ rightHand | −0.0370 m | 17 (17) | 436 |
| arms_crossing | 21 | none | 0.0045 m | 0 (0) | 0 |
| hand_on_thigh | 18 | none | 0.0036 m | 0 (0) | 0 |
| sit_on_floor | 0 | none | 0.0043 m | 0 (0) | 0 |
| stand_up | 40 | none | 0.0045 m | 0 (0) | 0 |

Reading the measurements: a clip with no red discs (pose_puppet and the four validation scenarios)
has no mesh-surface sample inside a capsule; its frame is the closest approach. pose_puppet is the
draped/lying clip (the skirt lies on the lap and the floor with clearances of a few millimetres);
arms_crossing, hand_on_thigh, sit_on_floor and stand_up are the clean scenarios. walk,
moving_chair and parkour show red where the reports count overlaps: walk's frame 14 has 192
markers with the deepest sample 1.0 cm inside the left thigh capsule, moving_chair's frame 112
has 46 markers with the deepest 1.45 cm inside the right hand (the hand on the lap), and parkour's
frame 284 has 17 markers with the deepest 3.7 cm inside the right hand (the clip's own
forearm-through-thigh and vault-box squeeze). The overlay is opt-in and local (it needs the Obi
rig); a clean checkout prints the exit-2 message.

### Skin penetration diagnostics (`-vcPenetrationDiagnostics on`)

`-vcPenetrationDiagnostics on` (default off; needs `-vcSkirtCloth obi` and exits 2 otherwise)
is a read-only diagnostic layer on top of the skin-layer body-mesh metric. It does
not change a collider, the solver, the metric or any acceptance guard; with the default off the
report's `penetrationDiagnostics` object reports `enabled: false` and nothing else changes.

For every skirt-surface sample whose skin-layer 24-direction vote is above 0.5 (9,900 samples
per frame) the rig records:

- **anatomical region** of its nearest skin-layer triangle: the region of the humanoid bones
  carrying the largest summed skin weight over the triangle's three vertices (weights on
  non-humanoid bones count toward `other/unclassified`): `pelvis` (Hips), `abdomen` (Spine),
  `chest` (Chest/UpperChest), `upper legs` (Left/RightUpperLeg), `lower legs`
  (Left/RightLowerLeg), `arms` (shoulders, upper/lower arms, hands, fingers) and the explicit
  `other/unclassified` bucket (neck, head, eyes, jaw, feet, toes, non-humanoid bones or no
  weight). All seven rows are always reported.
- **nearest existing capsule** among the eleven production capsules and the signed distance to
  its surface (axis-segment distance minus the capsule radius, negative inside, the radius the
  capsule proxy metric uses; the 2 mm solver contact thickness is not added). A sample whose
  nearest signed distance is positive is `outside all capsules` (missing coverage); a sample
  its nearest capsule surface contains is `inside a capsule but still penetrated` (solver /
  contact-resolution failure).
- **skinning evidence** of that nearest skin triangle: influence count (largest count of
  non-zero bone-weight entries over its three vertices), dominant weight (largest single-bone
  weight over its three vertices), and the distance from the sample to the nearest humanoid
  joint (bone origin; finger joints included) with the joint's name.
- **temporal records**: one `frames` row per frame with skin penetration (overall count,
  pinned/free, max depth, p95 depth, > 1 cm, > 2 cm, coverage split, the per-frame
  layer-accounting fields `wholeSamples`, `bothLayers`, `neitherLayer`, `layerOnly`, and the
  per-region counts, max depth and p95 depth).

Report fields under `skirtCloth.penetrationDiagnostics`: `enabled`, `note`, `method`,
`regionRule`, `coverageRule`, `skinningRule`, `percentileRule` (p95 is the nearest-rank 95th
percentile; median is the middle value), `regionOrder`, `sampleDataFile`, `sampleDataRows`,
`skinInsideSamples`, `samplesClassified`, `samplesOutsideAllCapsules`,
`samplesInsideCapsuleButPenetrated`, `framesWithSkinPenetration`, `firstFrame`, `lastFrame`,
`maxDepthM`, `maxDepthFrame`, `p95DepthM`, `deeperThan1cm`, `deeperThan2cm`, `pinnedSamples`,
`freeSamples`, `bothLayerSamples`, `neitherLayerSamples`, `layerOnlySamples`,
`worstFrameByDepth`, `worstFrameByCount`, `worstFrameByCountSamples`, `regions[]` (region,
samples, share, max / p95 depth, > 1 cm, > 2 cm, pinned / free, coverage split, blended share,
dominant weight mean and below-half share, joint-distance median and within-3 cm share),
`capsules[]` (capsule, samples, outside / inside, max / p95 depth, > 1 cm, mean signed
distance), `frames[]` (`PenetrationDiagnosticFrame`: per-frame overall and per-region counts /
max / p95, coverage split, the accounting fields, the worst sample's region, capsule, joint
and skinning evidence) and `worstSamples[]` (the ten deepest samples with position and full
classification).

The rig also writes `penetration-samples-<character>.csv` into `-vcOut` when diagnostics are
on: one row per skin-penetration sample with frame, sample index, pinned flag, region, nearest
skin triangle, depth, world position, coverage flag, nearest capsule and signed distance,
influence count, dominant weight, nearest joint and joint distance.

`-vcDiagnosticFrames a,b,c` renders the listed clip frames in addition to the `-vcEvery`
stride and writes a diagnostic overlay `penetration-<clip>-f<frame>.png` into `-vcOut`:
capsules cyan (the worst skin sample's nearest capsule white), cloth particles, the body-mesh
boundary edges of the skin layer (blue) and of the clothing layer (magenta), clothing
penetration markers as magenta rings, skin-penetration markers as region-coloured filled
discs with a white ring when the sample is outside all capsules, the worst skin sample's
nearest skin triangle and marker in white, and text with the clip name, frame, counts and
the region legend. The existing `-vcDebugCloth` overlay path is unchanged. The measured
spatial and temporal results and the prioritised collision-geometry candidates are in
[docs/validation/penetration-diagnostics.md](../../docs/validation/penetration-diagnostics.md).

### Collision coverage sweep and collision instrumentation

Experiment 1 of the research notes (pelvis and torso collision coverage) was swept on
humanis-default: `-vcData <clip> -vcCharacter humanis-default -vcEvery 1000 -vcSkirtCloth obi
-vcSpringGravity 0.3 -job-worker-count 1 -vcClothSelfCollisions off`, no debug overlay. The
body-mesh metric and the solve do not depend on the render stride: the instrumentation-only
baseline reproduced the body-mesh penetration `pose_puppet` numbers exactly (449,968 body-mesh samples,
worst 0.0456 m @ 110, winding 1.70, drape lap 37.19 % / floor 59.67 %). Three sweep options were
added, each defaulting to the rig's compiled-in value (`ObiSkirtClothRig.cs`):

- `-vcHipsRadius <m>` — override the Hips capsule radius (0.095 m);
- `-vcPelvisProxy default|off|p95|<m>` — the joint/palm/pelvis proxy Hips -> crotch capsule; `p95` sizes it from
the mesh-measured p95 radial extent of the pelvis band (0.101 m) instead of the 0.164 m outward
maximum, a positive number is a radius in metres, `off` removes it;
- `-vcTorsoProxy default|off|<m>` — a Spine -> Chest capsule at the given radius (thickness
0.002 m as for the other body capsules).

The sweep matrix (coarse runs; body = actual body-mesh inside samples, proxy = mesh-surface
samples inside a body capsule; parkour has no drape frames):

| Config | parkour body (free / pinned) | parkour body > 1 cm / > 2 cm | parkour body worst (winding) | parkour proxy / > 1 cm (free > 1 cm) | parkour stretch | parkour solve ms |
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

**Decision: no collider change accepted; the rig keeps its eleven capsules.** Each candidate
fails a stated guard:

- **Hips radius 0.11-0.13 m** drops the total body-mesh count but fails the pose_puppet drape
  floor (lap contact 30.6-31.3 % against the 35 % bar; the baseline is 37.19 %) and raises the
  parkour proxy deeper than 1 cm (599-746 against 555). The vault worst depth does not fall
  either (0.063 -> 0.065-0.067 m).
- **Pelvis proxy p95 (0.101 m)** fails the drape floor (29.55 %), raises the pose_puppet body
  count (481,323) and explodes the parkour proxy (3,556 samples, 1,403 deeper than 1 cm) because
  the capsule's 0.101 m radius reaches the lap wedge between the thighs.
- **Spine -> Chest torso capsule 0.10-0.12 m** cuts the deep parkour vault frames (311-313 body
  worst 0.0597 / 0.0631 / 0.0625 m at winding 1.89-1.91 falls to 0.019-0.035 m) and improves
  pose_puppet (449,968 -> 423,869 / 387,805 / 336,098; worst depth 0.046 -> 0.046 / 0.041 /
  0.038 m, drape lap 36.92-37.79 % and floor 59.39-59.72 %; proxy still 0). But it fails the
  parkour guards: the clip-wide body-mesh count rises (86,737 / 75,079 / 70,099 against 56,595)
  and parkour proxy deeper than 1 cm rises (901 / 886 / 1,275 against 555; free 867 / 776 /
  1,119 against 184). The added body-mesh samples are in the open-blouse bowl band (winding
  0.47-0.66; e.g. frame 320 goes from 755 samples at winding 1.55 to 4,530 at winding 0.48 for
  the 0.11 m capsule) and the proxy samples sit in the clip's own right-forearm/thigh squeeze:
  the torso capsule pushes the skirt out of the body skin but into the space between the skin
  and the blouse, and into the limb-capsule overlap. Judging that trade needs the body-mesh
  count split into the skin winding band (1.0-2.0) and the blouse-bowl band; that split is not
  in this report (see the research notes, E2), so no torso capsule is kept.

Collision instrumentation added (values unchanged): `surfaceCollisions`; the simplex counts
`simplexCount` / `simplexPointCount` / `simplexEdgeCount` / `simplexTriangleCount`;
`maxDepenetration`, `collisionMargin`, `colliderCCD`, `particleCCD`,
`surfaceCollisionIterations`, `surfaceCollisionTolerance`; and for the six configured constraint
groups (`distance`, `bending`, `skin`, `collision`, `particleCollision`, `pin`) the
`...ConstraintEnabled` and `...EvaluationOrder` fields plus `pinIterations` (the existing
`distanceIterations` / `bendingIterations` / `skinIterations` / `collisionIterations` /
`particleCollisionIterations` fields keep their values). Every report also prints one
`SKIRT-CLOTH collision parameters:` log line. Measured baseline: surface collisions false,
1,848 point simplices (0 edge, 0 triangle), collision margin 0.020 m, max depenetration
10 m/s, collider CCD 1, particle CCD 0, surface collision iterations 8, tolerance 0.005 m;
distance Sequential x12, bending Parallel x2, skin Sequential x2, collision Sequential x6,
particle collision Sequential x1, pin Parallel x1.

### Waistband pin sweep: compliance, pin collision filter and skin-relative pin offset

Experiment 2 of the research notes (waistband pin compliance, a collision category/mask for the
pinned particles, the rest ring's offset from the posed skinned waist) was swept on
humanis-default: `-vcData <clip> -vcCharacter humanis-default -vcEvery 1000 -vcSkirtCloth obi
-vcSpringGravity 0.3 -job-worker-count 1 -vcClothSelfCollisions off`, no debug overlay. Two
sweep options were added, both defaulting to the rig's compiled-in value
(`ObiSkirtClothRig.cs`):

- `-vcWaistbandPinCompliance <m>` — override the linear compliance of the 212 dynamic waistband
  pin constraints (compiled-in 2.000; the pins sit on the Hips bone, rotational compliance off);
- `-vcPinCollisionFilter off|hips|hips-thighs|all` — the pinned waistband particles move to
  their own Obi collision category (category 2, mask 0xffff) and the named body capsules lose
  that category from their mask (0xffff -> 0xfffb, category 0), so they generate no contacts
  with the pin ring: `hips` = the Hips capsule, `hips-thighs` = Hips and both upper-leg
  capsules, `all` = all eleven body capsules; `off` (the default) is the compiled-in behaviour.

Two read-only measurements were added (physics unchanged): `pinSkinOffsetMaxM` /
`pinSkinOffsetMeanM` / `pinSkinOffsetWorstFrame` / `pinSkinOffsetWorstParticle` — the pin target
(the rest ring, the Hips-rigid rest offset of each pinned particle) against the posed skinned
skirt waistband position of the same particle, every frame; and `pinRingToBodySamples` /
`pinRingToBodyInsideSamples` / `pinRingToBodyWorstInsideDepthM` (+ frame, particle) /
`pinRingToBodyMeanDistanceM` / `pinRingToBodyMaxDistanceM` (+ frame) — the same ring against the
character's posed body mesh (the inside vote and nearest-triangle distance the surface samples
use). Each report also carries `pinCollisionFilter`, `pinCollisionCategory`, `pinCollisionMask`
and `pinnedCollisionsSkipped` (the colliders whose mask excludes the pinned category).

The sweep matrix (coarse runs; body = actual body-mesh inside samples, pinned = the pinned
share of them, proxy = mesh-surface samples inside a body capsule):

| Config | walk body (free / pinned) | walk worst pinned | walk proxy / > 1 cm | waistband max / mean displacement | stretch | solve ms |
| --- | ---: | --- | ---: | ---: | ---: | ---: |
| baseline (2.0, no filter) | 734 (0 / 734) | 0.0056 m @ 7 | 245 / 0 | 0.201 / 0.070 m | 1.57 | 37.5 |
| compliance 1.0 | 691 (33 / 658) | 0.0249 m @ 34 | 112 / 23 | 0.124 / 0.040 m | 1.70 | 37.1 |
| compliance 4.0 | 1,894 (1,853 / 41) | 0.0038 m @ 6 | 880 / 229 | 0.302 / 0.136 m | 1.45 | 39.5 |
| compliance 8.0 | 26,490 (22,779 / 3,711) | 0.0237 m @ 51 | 51 / 0 | 0.447 / 0.268 m | 1.32 | 40.6 |
| filter hips | 731 (0 / 731) | 0.0058 m @ 32 | 235 / 1 | 0.201 / 0.070 m | 1.57 | 36.8 |
| filter hips-thighs | 736 (0 / 736) | 0.0060 m @ 32 | 273 / 32 | 0.201 / 0.070 m | 1.57 | 36.6 |
| filter all | 1,058 (0 / 1,058) | 0.0089 m @ 34 | 2,191 / 778 | 0.197 / 0.068 m | 1.56 | 36.7 |

| Config | parkour body (free / pinned) | parkour worst pinned | parkour proxy / > 1 cm | waistband max / mean displacement | stretch | solve ms | arm-end longest run |
| --- | ---: | --- | ---: | ---: | ---: | ---: | ---: |
| baseline (2.0, no filter) | 56,595 (30,519 / 26,076) | 0.0625 m @ 313 | 1,906 / 555 | 0.388 / 0.091 m | 14.17 | 38.9 | 29 |
| compliance 1.0 | 61,408 (32,155 / 29,253) | 0.0707 m @ 321 | 2,450 / 771 | 0.312 / 0.065 m | 13.75 | 38.6 | 22 |
| compliance 4.0 | 44,573 (28,435 / 16,138) | 0.0453 m @ 204 | 3,647 / 891 | 0.580 / 0.162 m | 17.02 | 40.5 | 25 |
| compliance 8.0 | 94,961 (71,509 / 23,452) | 0.0381 m @ 227 | 8,265 / 4,725 | 1.249 / 0.345 m | 11.93 | 40.8 | 0 |
| filter hips | 54,673 (28,417 / 26,256) | 0.0696 m @ 312 | 5,691 / 2,662 | 0.364 / 0.091 m | 14.33 | 38.8 | 42 |
| filter hips-thighs | 93,135 (42,976 / 50,159) | 0.0698 m @ 312 | 77,205 / 48,173 | 0.422 / 0.090 m | 14.34 | 38.5 | 43 |
| filter all | 88,044 (33,407 / 54,637) | 0.0722 m @ 320 | 87,537 / 50,726 | 0.387 / 0.089 m | 14.43 | 38.0 | 52 |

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

- **compliance 1.0** (stiffer) holds the ring closer to its target (waistband max displacement
  0.201 -> 0.124 m on walk) and lowers `pose_puppet` (449,968 -> 424,712; pinned 84,017 ->
  83,102; worst pinned 0.0385 -> 0.0360 m), but `walk` worst pinned depth rises 0.0056 ->
  0.0249 m and its proxy deeper than 1 cm goes 0 -> 23 (guard 0); `parkour` body-mesh rises
  56,595 -> 61,408 (pinned 26,076 -> 29,253), worst pinned 0.0625 -> 0.0707 m, proxy > 1 cm
  555 -> 771; and the `pose_puppet` drape lap drops to 34.26 % (below the 35 % bar, baseline
  37.19 %).
- **compliance 4.0** lets the skirt below the ring sink into the body skin: `walk` body-mesh
  734 -> 1,894 (free 0 -> 1,853), proxy > 1 cm 0 -> 229; `parkour` proxy > 1 cm 555 -> 891,
  waistband drift 0.388 -> 0.580 m, stretch 14.17 -> 17.02; `pose_puppet` body-mesh 449,968 ->
  474,889, worst pinned 0.0385 -> 0.0468 m.
- **compliance 8.0** is too soft to hold the ring: `walk` body-mesh 26,490 (pinned 3,711),
  `parkour` 94,961, `pose_puppet` 532,570, waistband drift up to 1.249 m on parkour.
- **filter hips** improves `pose_puppet` (body 449,968 -> 444,412, pinned 84,017 -> 83,171,
  drape lap 37.38 %, floor 59.69 %) and lowers `parkour` body-mesh (54,673), but `parkour` proxy
  deeper than 1 cm goes 555 -> 2,662, collider-overlap pinned samples 236 -> 1,002, worst
  pinned 0.0625 -> 0.0696 m, arm-end longest run 29 -> 42 frames, and `walk` proxy > 1 cm
  0 -> 1: without the contact the ring sits inside the Hips capsule and drags the cloth beside
  it inside the capsule surface.
- **filter hips-thighs**: `walk` proxy > 1 cm 0 -> 32; `parkour` body-mesh 56,595 -> 93,135
  (pinned 26,076 -> 50,159), proxy > 1 cm 555 -> 48,173; `pose_puppet` proxy > 1 cm 0 -> 30,865.
- **filter all**: `walk` proxy > 1 cm 0 -> 778; `parkour` 555 -> 50,726; `pose_puppet`
  0 -> 34,583.

The decision keeps the compiled-in pin (linear compliance 2.000, rotational compliance off) and
the unfiltered collision masks, so every physics number stays at the body-mesh penetration baseline (`walk`
734, `moving_chair` 8,663, `parkour` 56,595, `pose_puppet` 449,968 body-mesh samples; drape lap
37.19 % / floor 59.67 %; arm-end runs 19 / 29 frames).

**Skin-relative pin offset (measured; the pin target is unchanged).** The pin target ring against
the posed skinned skirt waistband: `arms_crossing` max 0.000001 m (no leg motion, so the
skinning puts the ring exactly on the skinned waistband); `walk` max 0.060 m, mean 0.011 m;
`parkour` max 0.294 m, mean 0.027 m; `pose_puppet` max 0.285 m, mean 0.049 m. The offset exists
because the skirt's front and back chains hang from the upper-leg bones: the skinned waistband
follows the legs while the pin target stays rigid on the Hips bone. Against the posed body mesh
(the rest ring against the waist skin): `walk` 287 of 19,292 ring samples inside the body (worst
0.0080 m @ 89), `parkour` 8,808 of 87,132 (worst 0.0588 m @ 303), `pose_puppet` 9,333 of 48,548
(worst 0.0574 m @ 181). A skin-relative pin target (pinning the ring to the posed skinned
waistband instead of the Hips-rigid rest offset) would move the pin by these amounts; it needs
its own sweep and is not changed in this round.

**Refresh of the eight clips.** With the pin unchanged the eight clips were re-rendered
(`-vcSkirtCloth obi -vcSpringGravity 0.3 -job-worker-count 1 -vcDebugCloth on`, the D-4 cameras,
the seated scenarios with `-vcDistance 5.8 -vcClothContactPasses 2`) and the seven committed
reports refreshed: every field the collision-coverage sweep report already had reproduces it exactly, the eight
debug images are byte-identical, and each report now carries the new pin fields
(`pinCollisionFilter` `off`, `pinCollisionCategory` -1, `pinCollisionMask` `none`,
`pinnedCollisionsSkipped` `none`) and the skin-relative pin offset (`pinSkinOffsetMaxM` /
`pinSkinOffsetMeanM`: walk 0.060 / 0.011 m, moving_chair 0.259 / 0.041 m, parkour
0.294 / 0.027 m, pose_puppet 0.285 / 0.049 m, arms_crossing 0.000001 m, hand_on_thigh
0.003 / 0.001 m, sit_on_floor and stand_up 0.251 / 0.055 m; the rest ring inside the body mesh:
walk 287 of 19,292 samples, moving_chair 9,116 of 59,360, parkour 8,808 of 87,132, pose_puppet
9,333 of 48,548, arms_crossing 1,299 of 12,932, hand_on_thigh 604 of 12,932, sit_on_floor 2,419
of 12,932, stand_up 2,410 of 12,932).

### Surface collision sweep with the fine mesh

Experiment 3 of the research notes (surface collisions with the fine mesh) was swept on
humanis-default: `-vcData <clip> -vcCharacter humanis-default -vcEvery 1000 -vcSkirtCloth obi
-vcSpringGravity 0.3 -job-worker-count 1 -vcClothSelfCollisions off`, no debug overlay. Three
options were added, each defaulting to the compiled-in behaviour (`ObiSkirtClothRig.cs`):

- `-vcClothSurfaceCollisions on|off` — sets `ObiActor.surfaceCollisions` on the local Obi skirt
  cloth after the actor is loaded (the setter marks `solver.dirtySimplices |= simplexTypes` and
  the first `StartSimulation`'s `PushSimplices` rebuilds the simplex list and
  `solver.simplexCounts`); `off` (the default) leaves the blueprint and solver untouched;
- `-vcClothSurfaceIterations <1..32>` — the solver's `surfaceCollisionIterations` (default 8);
- `-vcClothSurfaceTolerance <m>` — the solver's `surfaceCollisionTolerance` (default 0.005 m).

`ObiSkinnedClothBlueprint.Initialize` generates `deformableTriangles` but does not call
`CreateSimplices` (the plain `ObiClothBlueprint` does), so `blueprint.triangles` stays null in
7.2 and `PushSimplices` would build zero simplices with `surfaceCollisions` on; the rig copies
`deformableTriangles` into `blueprint.triangles` when the switch is on. Measured simplex counts:
surface off 1,848 point simplices (0 edge, 0 triangle); surface on 3,520 triangle simplices
(0 point, 0 edge), 1.90× the broadphase.

The sweep matrix (coarse runs; body = actual body-mesh inside samples, proxy = mesh-surface
samples inside a body capsule; `on` configs show iterations / tolerance):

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

**Decision: no change accepted; surface collisions stay off.** The switch is kept (default `off`)
so the experiment can be re-run, but the rig's default path is unchanged:

- **The 50 ms mean solve bar breaks on all four clips and all three `on` configs.** Mean solve is
  92.7 / 105.7 / 107.4 / 141.2 ms on walk / moving_chair / parkour / pose_puppet at 8 / 0.005
  against 37.7 / 40.8 / 38.9 / 47.2 ms baseline (2.3-3.0×); iterations 4 does not recover it
  (92.3 / 105.8 / 104.7 / 141.8 ms) and tolerance 0.01 does not either (93.4 / 105.7 / 107.8 /
  141.8 ms). `colliderContacts` in the last step rise 1,118 → 2,343 (walk), 3,496 → 7,202
  (moving_chair), 1,330 → 5,431 (parkour), 844 → 1,955 (pose_puppet) at 8 / 0.005. A single-clip
  sanity check on `arms_crossing` (61 frames, coarse) with 8 / 0.005 confirmed the switch (3,520
  triangle simplices) and the same cost jump: solve mean 82.7 ms against 35.1 ms.
- **Body-mesh / worst depth do not improve.** parkour body-mesh 56,595 → 132,937 / 71,752 /
  163,362 (2.35× / 1.27× / 2.89×) and stretch 14.17× → 28.66× / 25.50× / 27.15×, breaking the
  20× stretch bar; walk 734 → 740 / 749 / 739 with worst 0.0056 → 0.0058 / 0.0059 / 0.0059 m;
  moving_chair 8,663 → 8,948 / 8,935 / 8,247 (only 8 / 0.01 improves the total) with worst 0.035
  → 0.032 / 0.036 / 0.036 m; pose_puppet improves mildly at 8 / 0.005 and 8 / 0.01 (449,968 →
  449,447 / 432,252, worst 0.046 → 0.045 / 0.046 m) but its drape floor falls 59.67 → 58.93 /
  57.58 % (lap 37.66 / 36.52 %, baseline 37.19 %).
- **The targeted stretched-edge frames do not improve either**: moving_chair 112 body mesh 216 →
  214 samples but proxy 46 → 172 samples (stretch max 5.92× → 6.53×); parkour 284 body mesh 15 →
  22 samples with worst 0.012 → 0.041 m and proxy 17 → 41 samples with worst 0.037 → 0.072 m.
- **The proxy guard breaks**: moving_chair proxy deeper than 1 cm 52 → 803 / 717 / 460 (8 /
  0.005, 4, 8 / 0.01), parkour 555 → 871 / 724 / 840; pose_puppet proxy 0 → 2,139 / 2,134 / 93
  samples (51 / 46 / 0 deeper than 1 cm).
- **No new physics failure and no non-finite sample**: the coarse sweep's physics failure list is
  empty for every run (the per-run failures are the same render-stride entries, plus the parkour
  prop frame-margin entries); the arm-end per-substep move and its ratio to the minimum rest edge
  are unchanged, and the parkour `armSweepCrossings` rises 58 → 83 / 69 / 122.

The off runs reproduce the body-mesh penetration / waistband-pin sweep baseline exactly (walk 734 / 0.0056 m @ 7 / 245 /
0; moving_chair 8,663 / 0.035 m @ 265 / 2,552 / 1,045 / 52; parkour 56,595 / 0.063 m @ 312 /
24,693 / 1,906 / 555; pose_puppet 449,968 / 0.046 m @ 110 / 221,802 / proxy 0 / drape 37.19 % /
59.67 %). Because the change is rejected, the committed seven sequence reports and eight debug
images are unchanged and the eight-clip refresh was not run; the reports already carry the same
`surfaceCollisions` (false), `simplexCount` (1,848), `surfaceCollisionIterations` (8) and
`surfaceCollisionTolerance` (0.005) fields.

### Depenetration and collision margin sweep

Experiment 4 of the research notes (depenetration and collision margin) was swept on
humanis-default: `-vcData <clip> -vcCharacter humanis-default -vcEvery 1000 -vcSkirtCloth obi
-vcSpringGravity 0.3 -job-worker-count 1 -vcClothSelfCollisions off`, no debug overlay. Two
options were added, each defaulting to the value already in effect (`ObiSkirtClothRig.cs`):

- `-vcMaxDepenetration <m/s>` — sets `solver.parameters.maxDepenetration` (default 10, Obi's
  default; the collider projection caps only the depth beyond `maxDepenetration * stepTime`,
  0.333 m/step at 10 m/s);
- `-vcCollisionMargin <m>` — sets `solver.parameters.collisionMargin` (default 0.02 m, Obi's
  default; the contact-generation band around each simplex).

The six solver values are already in the report since the collision instrumentation round:
`maxDepenetration`, `collisionMargin`, `colliderCCD`, `particleCCD`,
`surfaceCollisionIterations`, `surfaceCollisionTolerance`; the rig now sets the first two
explicitly, so the report records the value that ran, and the log prints `skirt cloth
depenetration: max depenetration <x> m/s, collision margin <y> m`.

The sweep matrix (coarse runs; body = actual body-mesh inside samples, proxy = mesh-surface
samples inside a body capsule; config = maxDepenetration / collisionMargin):

| Config | walk body | walk proxy / > 1 cm / worst | moving_chair body | moving_chair proxy / > 1 cm | parkour body | parkour proxy / > 1 cm | pose_puppet body | pose_puppet proxy | drape lap / floor | stretch walk / mc / pk / pp |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| base 10 / 0.02 | 734 | 245 / 0 / 0.0100 m | 8,663 | 1,045 / 52 | 56,595 | 1,906 / 555 | 449,968 | 0 | 37.19 / 59.67 % | 1.57 / 5.92 / 14.17 / 7.63 |
| 10 / 0.01 | 737 | 660 / 196 / 0.0201 m | 8,671 | 1,404 / 48 | 54,966 | 5,236 / 1,444 | 457,976 | 27 | 37.23 / 60.02 % | 1.57 / 5.81 / 15.79 / 3.48 |
| 1 / 0.02 | 743 | 222 / 4 / 0.0106 m | 8,775 | 1,033 / 33 | 56,726 | 2,309 / 739 | 447,122 | 0 | 37.68 / 59.90 % | 1.57 / 5.78 / 12.14 / 3.64 |
| 1 / 0.01 | 733 | 648 / 161 / 0.0207 m | 8,566 | 1,478 / 58 | 56,913 | 5,298 / 1,563 | 455,367 | 26 | 37.02 / 60.05 % | 1.57 / 5.95 / 12.51 / 3.65 |
| 0.1 / 0.02 | 748 | 246 / 15 / 0.0117 m | 8,622 | 4,347 / 717 | 85,390 | 6,960 / 3,008 | 423,230 | 1,575 | 36.68 / 60.07 % | 1.57 / 1.85 / 3.03 / 1.61 |
| 0.1 / 0.01 | 768 | 695 / 180 / 0.0203 m | 8,591 | 4,705 / 756 | 91,523 | 13,637 / 6,074 | 421,972 | 1,800 | 35.78 / 60.08 % | 1.57 / 1.85 / 3.28 / 1.60 |

**Decision: no change accepted; the rig keeps maxDepenetration 10 m/s and collisionMargin
0.02 m.** The sweep is not inert: every candidate changes measurable numbers on every clip,
and each breaks a guard. Margin 0.01 shrinks the contact band (walk colliderContacts 1,118 →
919, pose_puppet 844 → 647) and lets the skirt sink deeper (walk worst proxy 0.0100 → 0.0201 m
with 196 samples deeper than 1 cm; parkour 555 → 1,444 deeper than 1 cm). maxDepenetration
1 m/s (0.0333 m/step cap) binds only on contacts deeper than 33 mm — parkour's 0.0383 m and
pose_puppet's 0.0563 m obstacle contact pass it directly, while walk and moving_chair change
through the 60-step warm-up that starts from the rigid-skinned first-frame skirt (frame-0
character pixels 110,403 → 110,397 on walk) — and breaks walk's 1 cm worst-surface bar
(0.0106 m) and parkour's worst depths (body 0.0631 → 0.0689 m, proxy 0.0370 → 0.0525 m).
maxDepenetration 0.1 m/s (0.0033 m/step cap) binds on every contact: parkour body-mesh
56,595 → 85,390 (+51 %) and proxy 1,906 / 555 → 6,960 / 3,008, moving_chair proxy 1,045 →
4,347. No configuration has a non-finite sample, no new failure, and mean solve stays
34.5-47.3 ms (bar 50 ms).

The base configuration was run twice per clip: every report field is identical except the
wall-clock solve timings (a sorted whole-report diff after deleting `solve*Ms` is empty), so
the sim is deterministic. The base runs reproduce the surface-collision sweep baseline on all four clips, so
the committed seven sequence reports and eight debug images are unchanged (the default path now
sets the same 10 / 0.02 explicitly; the reports already carry all six solver values).

### Character collision profile prototype

A character-specific collision profile (`character-collision-profile/1`, one JSON file per
fixture under `fixtures/<character>/<character>.collision-profile.json`) stores closed
primitives in the **local rest frame of their humanoid bone** (capsules and oriented boxes;
the schema also accepts convex hulls and the offline generator can emit them). The generator
is the .NET console `tools/collision-profile` (rest-pose dominant-weight vertices of the
body mesh, fitted from the file's own skin, skeleton and humanoid bone map):

```sh
dotnet run --project tools/collision-profile -- \
  --batch . --report docs/validation/collision-profile/fitting-report.json
```

It writes the three fixture profiles, their fitting evidence (`derivation`: vertex count,
radial p50/p95/max, 0.1-t bins, coverage at radius and effective surface, over-cover, fit
error, false-collision count) and a fitting report; the profile schema and the per-character
numbers are described in
[`docs/validation/collision-profile.md`](../../docs/validation/collision-profile.md).

Two options run the prototype in the local Obi rig, both defaulting to the unchanged
eleven-capsule configuration:

- `-vcCollisionProfile off|<path>` — path to a profile JSON (relative paths resolve against
the repository root); `off` (the default) leaves the rig untouched; needs `-vcSkirtCloth obi`;
- `-vcCollisionProfilePrimitives <selection>` — comma-separated primitive ids or region names
(`pelvis`, `torso`, ...) or `all` (default `all`).

The profile primitives are **added on top of** the eleven base capsules (the production
collider set is never modified by the prototype). Each selected primitive becomes a Unity
`CapsuleCollider` or `BoxCollider` + `ObiCollider` whose transform is set every frame from its
associated humanoid bone (`transform = bone × profile local transform`; no hardcoded
world-space dimensions), inside the same animation → physics → solve order and
`Physics.SyncTransforms()` step as the base capsules. The glTF bone-local frame (right-handed,
+Y up, +Z forward) converts to Unity as position `(-x, y, z)` and quaternion `(x, -y, -z, w)`.
Each skirt-cloth report carries a `collisionProfile` block (enabled, source, selection,
primitive geometry, rest-pose body-mesh coverage at radius and effective surface, cloth
surface samples inside a profile primitive and deeper than 1 cm, worst depth and primitive,
overlap frames and minimum gap against the base capsules, and the profile's own sync-proof
counters: checks, stale reads, max |collider − bone| for the transform, the Unity bounds and
the Obi world transform/AABB). A run without `-vcCollisionProfile` reports `enabled: false`
and every other field unchanged. Convex-hull primitives are accepted by the schema and used by
the offline generator but the local Obi adapter logs them as skipped (unsupported kind).

The collision-profile prototype candidates were re-tested against the layer-split layer-split body-mesh metric (the
skin-only numbers): no candidate passes every guard, so the prototype stays off by default and
the eleven capsules are unchanged. The whole-body numbers reproduce collision-profile prototype; the skin layer
flips the body-mesh verdict for `hips_box` and the torso boxes, but the proxy, drape, arm-run,
solve and sweep-crossings guards still reject every candidate. Details in the `layer-split fields`
paragraph above and in
[docs/validation/collision-profile.md](../../docs/validation/collision-profile.md).

The pelvis/hip skin-envelope candidate is the same prototype path with one oriented
box on the `hips` bone fitted to all 258 Hips-dominant skin vertices (95th percentile per
principal axis; generator flag `--pelvis-envelope-box`, selection
`-vcCollisionProfilePrimitives hips_pelvis_envelope_box`). It was swept on the layer-split/targeted-capsule
clips and rejected under the tiered guard model (walk, moving_chair and pose_puppet fail a major
guard; the pose_puppet drape floor falls below 57 %), so the prototype stays off by default and
the eleven capsules are unchanged. The record is the pelvis/hip skin-envelope box section of
[docs/validation/collision-profile.md](../../docs/validation/collision-profile.md).

### Targeted capsule refinements from the skin-penetration diagnostics

Two sweep switches were added to the local Obi rig on top of the existing `-vcHipsRadius`:

- `-vcLowerLegRadius <m>` — radius of both lower-leg capsules (default 0.050 m);
- `-vcHandCapsuleExtension <m>` — moves the tail of both hand capsules this far past their current end
  (the middle-finger proximal bone, or the fallback length along the forearm); the hand-capsule
  overlap probe follows it; default 0 keeps the current end.

The sweep (`-vcEvery 1000`, the layer-split base setup, humanis-default): lower-leg radius {0.055,
0.065, 0.075, 0.085} on parkour and moving_chair, hand extension {0.010, 0.020} on moving_chair and
parkour, hips radius {0.100, 0.105} on pose_puppet, parkour and walk, plus the four scenario clips
(arms_crossing, hand_on_thigh, sit_on_floor, stand_up) for every candidate cell; 8 base runs and 50
candidate runs. The base runs reproduce layer-split/spatial skin-penetration diagnostic exactly. No candidate passes every guard
(skin-layer inside / > 1 cm / > 2 cm / worst depth, whole-body count, proxy and free > 1 cm, arm run,
stretch, solve, pose_puppet drape lap / floor, sweep crossings, failures and the scenario numbers),
so the production capsules stay at the compiled-in values. The full matrix and the per-family
reading are the section "Targeted capsule refinements from the skin-penetration diagnostics" in
[docs/validation/unity-visual.md](../../docs/validation/unity-visual.md).

The report's `colliderRadiiM` string carries the effective lower-leg radius and appends
`; hand capsule extended X m past its end` when the extension is non-zero; with the defaults it is
unchanged.

### Skirt hem fold after the vault: obstacle skip, skin-radius restore and material switches

The switches below run the post-vault skirt test on the local Obi rig without changing the
production defaults (see the skirt hem-fold check section of
[docs/validation/unity-visual.md](../../docs/validation/unity-visual.md)):

- `-vcClothSkipObstacles <names>` — comma-separated obstacle names left out of the cloth colliders
  (the prop still renders and its viewport margin is still measured); empty keeps every obstacle;
- `-vcSkinRadiusRestoreStart <frame>` / `-vcSkinRadiusRestoreFrames <n>` /
  `-vcSkinRadiusRestoreMin <m>` — an `n`-frame window (cosine-eased, minimum at the midpoint) that
  rewrites the skin constraint's radii from the global 0.50 m down to `m` (default 0.08 m) and back;
  the start frame is required and `SkinRadiusM` is unchanged. Per frame the rig writes
  `skinRadiiBackstop[i * 3]` on the skin batch and calls
  `SetConstraintsDirty(Oni.ConstraintType.Skin)`;
- `-vcMaxCompression <0..1>` — overrides the distance-constraint `maxCompression` (default 1.0);
- `-vcTetherScale <0.1..2>` — enables the tether constraints at that scale (default off).

Skirt-cloth report fields added: `skinRadiusRestore`, `skinRadiusRestoreStartFrame`,
`skinRadiusRestoreFrames`, `skinRadiusRestoreMinM`, `skinRadiusRestoreAppliedMinM` /
`skinRadiusRestoreAppliedMinFrame`, `propOverlapFrameList`, `tetherScale`, and the hem-ring fields
(`hemRingParticles`, `hemRingRestHeightMinM` / `MaxM`, `hemMaxLiftM` / frame,
`hemMinRadialChangeM` / frame, `hemTailFrames`, `hemTailMeanLiftM`, `hemTailMeanRadialChangeM` and
the per-frame arrays `hemMeanLiftByFrame`, `hemMeanRadialChangeByFrame`,
`hemMeanDisplacementByFrame`, `hemMaxDisplacementByFrame`). Two more per-frame arrays,
`lapContactByFrame` and `floorContactByFrame`, carry the same two contact tests the drape summary
applies to the lying frames only: on every clip frame, the fraction of the free particles whose
sphere is within 1 cm of either thigh capsule (`lapContactByFrame`) and within 1 cm of the floor
plane (`floorContactByFrame`). The drape summary fields and the simulation are unchanged. The
sequence report also carries
`clothObstacleSkip` and `skinRadiusRestore` strings. On the measured parkour clip none of the
switches removes the fold; the defaults are unchanged (the numbers are in the doc section).

### Skin-constraint compliance and radius sweep

Two sweep switches expose the local Obi rig's skin constraint without changing the production
defaults (see the grounded sit_floor / skin-compliance section of
[docs/validation/unity-visual.md](../../docs/validation/unity-visual.md#pose_puppet-seated-skirt-skin-constraint-compliance-and-the-grounded-sit_floor-clip)):

- `-vcSkinCompliance <c>` — overrides `SkinCompliance` (default 0.05; `c >= 0`). The Burst skin
  constraint clamps only the distance beyond the radius (`constraint = max(0, d - radius)`) and
  scales the compliance by `1 / dt^2`, so 0.05 is a soft leash and 0 is a hard limit at the radius;
- `-vcSkinRadius <m>` — overrides `SkinRadiusM` (default 0.50 m; `0 < m <= 0.5`).

The report's `skinRadiusM` and `skinCompliance` fields carry the effective values (the
`skinRadiusRestore` window ramps from the effective radius, not the compiled-in constant). None of
the compliance (0.02 / 0.01 / 0.005 / 0) or radius (0.20 / 0.10 / 0.05 at compliance 0) settings
fixes the seated drape without failing the lying drape floor guard or raising skin penetration and
stretch; the defaults stay unchanged and the sweep numbers are in the doc section.

### Cloth and body friction sweep

The local Obi rig assigns no `ObiCollisionMaterial` to the cloth or to any collider, so every
contact combines to Obi's default collision-material struct (all zeros: friction and stickiness
0) and is a frictionless normal projection. These switches set a material for the sweep without
changing the production defaults (all default off; see the cloth-friction and leash section of
[docs/validation/unity-visual.md](../../docs/validation/unity-visual.md)):

- `-vcClothFriction <f>` (0..2) — an `ObiCollisionMaterial` on the cloth actor with static and
  dynamic friction `f`, so it applies to the cloth's body contacts and floor contacts alike;
- `-vcClothStaticFriction <f>` / `-vcClothDynamicFriction <f>` (0..2) — set the static or the
  dynamic friction of that cloth material apart (default: the `-vcClothFriction` value);
- `-vcClothStickiness <s>` (0..1) and `-vcClothStickDistance <m>` (0..0.1) — the cloth
  material's adhesion and its reach;
- `-vcBodyFriction <f>` (0..2) — the same material on the body capsules only (the cloth and the
  floor obstacle keep their zero-friction default), so cloth–body friction can be measured
  apart from cloth–floor friction.

The report carries the effective values as `clothFriction` (the static value),
`clothStaticFriction`, `clothDynamicFriction`, `clothStickiness`, `clothStickDistance` and
`bodyFriction`; a value the sweep did not set is `NaN` (null in the JSON).

### Garment behaviour map, separated friction and region sticking

Three separate one-variable experiments on the local Obi rig; every switch defaults off and the
rig's compiled-in values are unchanged. The measurements are in the garment behaviour-map section of
[docs/validation/unity-visual.md](../../docs/validation/unity-visual.md); the metric definitions
and the reusable garment profile structure are in
[docs/research/garment-behavior.md](../../docs/research/garment-behavior.md).

Experiment A — the garment behaviour map (`-vcBehaviourMap off|ramp|step`, default `off`):

- classifies every particle by its rest-height fraction `h = (rest y - hem min y) / (free max y -
  hem min y)` into the pinned waistband ring, the leashed hip / upper-thigh band and the free
  lower skirt / hem, and applies a per-particle, constraint-specific weight with a continuous
  ramp across the boundaries (`ramp`: smoothstep over h 0.42..0.62 for the leash, over 0.82..1
  for the soft-pin band; `step`: a hard threshold at 0.52 / 0.91);
- **skin**: leash radius `lerp(0.50, 0.15 m, w)` and compliance geometric blend `0.05 -> 0.0005`
  with the leash weight `w` (the waistband ring has weight 0: the pin holds it);
- **pin**: the 212 ring pins keep compliance 2.0; non-ring particles with pin weight >= 0.12 get
  a soft pin on the Hips target with compliance `2.0 / weight^2` (weight 1 at the ring, fading to
  inert at the minimum);
- **distance**: compression slack `= (1 - mean edge weight) x rest length` (leashed edges hold
  their rest length, free edges keep the baseline slack); stretch compliance stays 0;
- **bend**: compliance `0.05 -> 0.005` and max bending `0.08 -> 0.02` with the weight (leashed
  stiffer, free baseline). The solver's merge re-creates the distance and bending groups from the
  actor-wide properties and ignores the blueprint's per-constraint values, so the rig writes the
  per-edge and per-triple distance/bending weights into the solver's merged batches after the
  first solver step; a later dirty push of those two groups would drop them.

The report fields: `behaviourMap`, `behaviourMapMethod`, `behaviourPinnedParticles`,
`behaviourSoftPinParticles`, `behaviourLeashedParticles`, `behaviourRampParticles`,
`behaviourFreeParticles`, `behaviourMeanWeight`, the applied ranges
`behaviourSkinRadiusMinM` / `MaxM`, `behaviourSkinComplianceMin` / `Max`,
`behaviourPinComplianceMin` / `Max`, `behaviourDistanceSlackMinM` / `MaxM`,
`behaviourBendComplianceMin` / `Max`, `behaviourBendMaxBendingMin` / `Max` (NaN when the map is
off). Single-variable tuning overrides (all default unset / `NaN`, leaving the compiled-in rig and
map constants unchanged): `-vcMaxBending` (`0..0.5` m) and `-vcBendCompliance` (`0..1`) override
the free / baseline cloth bending parameters; `-vcBehaviourLeashRadius` (`0.01..1` m),
`-vcBehaviourLeashCompliance` (`0..1`), `-vcBehaviourLeashBottom` (`0..0.99`) and
`-vcBehaviourLeashTop` (`(0..1]`, with `bottom < top`) override the leashed skin target and ramp
band; `-vcBehaviourPinBottom` (`0..1.1`, `>= 1` disables the non-ring soft pins),
`-vcBehaviourDistanceMinSlack` (`0..1`), `-vcBehaviourMaxBending` (`0..0.5` m) and
`-vcBehaviourBendCompliance` (`0..1`) override the leashed pin, compression-slack and bending
targets (measurements in [docs/research/garment-behavior.md](../../docs/research/garment-behavior.md)
section 7.7).

Experiment B — separated friction and contact response: the cloth-friction and leash switches separate static
and dynamic friction (`-vcClothStaticFriction`, `-vcClothDynamicFriction`), the adhesion
(`-vcClothStickiness`, `-vcClothStickDistance`), the body capsules (`-vcBodyFriction`) and, new
this round, the floor and prop obstacle colliders alone:

- `-vcObstacleFriction <f>` (0..2, default unset) — an `ObiCollisionMaterial` (static = dynamic =
  `f`) on the floor and prop obstacle colliders only, so a cloth-floor contact combines to this
  material while the cloth and the body capsules stay at their zero-friction default. Reported as
  `obstacleFriction` (NaN when unset). Together with `-vcBodyFriction 1.5` it separates
  cloth-body from cloth-floor friction.

Experiment C — region-limited sticking (`-vcRegionSticking on|off`, default `off`): a positional
pin constraint limited to the top-facing thigh and knee-collar regions of the limb capsules.

- activation: a free particle whose collision clearance to the limb capsule is <= 0.01 m, whose
  axial parameter is in 0.05..0.95 (upper-leg capsules) or 0.00..0.25 (lower-leg capsules) and
  whose radial direction points up (up component >= 0.2) gets a pin with its offset recorded in
  that capsule collider transform's local frame (the held point follows the limb);
- release: when the particle is pulled further than `-vcStickRelease` (0.001..0.5 m, default
  0.05) from its recorded target, or when the limb rotates so the held point no longer lies in
  the top-facing sticky region (radial up component < 0.2) or leaves the axial band, or held
  longer than `-vcStickMaxFrames` frames (0..1000, default 0 = no age limit);
- `-vcStickCompliance <c>` (0..1, default 0.001) — linear compliance of the sticking pin
  (divided by the substep squared by the solver, so 0.001 is a near-hard hold).

The report fields: `regionSticking`, `stickRegion`, `stickCompliance`, `stickReleaseM`,
`stickMaxFrames`, `stickActivations`, `stickReleasesByError`, `stickReleasesByAge`,
`stickReleasesByRegion`, `stickMaxActive`, `stickMaxHoldFrames`, `stickMeanHoldFrames`,
`stickActiveByFrame` (one active count per clip frame; zeros when the switch is off).

Constraint diagnostics (`constraintDiagnostics` on every skirt-cloth report, read-only): for each
constraint group (`skin`, `pin`, `distance`, `bend`, `sticking`) a `ConstraintGroupDiagnostics`
with `group`, `lastFrameConstraints`, `constraintEvaluations`, `activeConstraintEvaluations`,
`activeConstraintRatio`, `particleFrames`, `activeParticleFrames`, `activeParticleRatio`,
`maxErrorM`, `meanErrorM`, `lambdaSamples`, `correctionMean`, `correctionMax`,
`conflictParticleFrames`, `conflictRatio`, plus `method`, `epsilonM` (1e-4 m), `frames` and
`particles`. Error is the violation in metres beyond the constraint's allowed band (skin
`max(0, |p - skinned| - radius)`; pin `|p - target|`; distance `|(d - rest) beyond the compression
slack|`; bend `|bend - restBend| beyond maxBending`); a constraint is active when its error is
above 1e-4 m; the active particle ratio is the fraction of particle-frame samples with an active
incident constraint; the correction magnitude is the per-particle position correction in metres
the frame's solver multiplier represents (`|lambda|` for skin, `|lambda| x inverse mass` for the
mass-weighted groups pin, sticking, distance and bend); the conflict ratio is the fraction of
particle-frame samples in which the group is active on a particle whose particle sphere overlaps
a body capsule.

### Memory instrumentation

Each `characters[]` entry in `sequence-report.json` carries the clip's process memory numbers,
in bytes (`long`), read at the clip boundaries:

- `workingSetStartBytes` — the process working set (`Process.WorkingSet64`) just before the
  clip's frame loop starts, after the character, clip data and rigs are set up;
- `workingSetEndBytes` — the process working set after the last frame of the clip, before the
  mesh-buffer teardown in the `finally` block;
- `workingSetRiseBytes` — `workingSetEndBytes - workingSetStartBytes`, the rise across the clip
  that the 5 % rule compares;
- `peakWorkingSetBytes` — `Process.PeakWorkingSet64` read at clip end (the process peak since
  process start, not a clip-only peak);
- `unityAllocatedBytes` — `Profiler.GetTotalAllocatedMemoryLong()` at clip end;
- `unityReservedBytes` — `Profiler.GetTotalReservedMemoryLong()` at clip end;
- `gcTotalMemoryBytes` — `GC.GetTotalMemory(false)` at clip end.

`Process.GetCurrentProcess()` is read fresh at each capture (the process object is not cached
across frames). The report carries the raw numbers only and no memory verdict; the working-set
rule (the working set must not rise more than 5 % over the baseline) lives in
[docs/research/acceptance-guard-tiers.md](../../docs/research/acceptance-guard-tiers.md) section
2.5. The committed `docs/validation/unity-visual/*.sequence-report.json` reports are dated
measurements from before this change and carry no memory fields; the fields appear in reports
from this commit on.

### Shader variants (`-vcShader`)

`-vcShader <variant>` selects the character materials. The default `mtoon` renders a copy of
every `VRM10/MToon10` material with the tuned MToon look (see below); the other variants
convert every VRM material on the snapshot mesh once per character, keeping the same array order
(sub-meshes), the same main texture, base colour, real normal map, alpha mode (opaque / cutout /
transparent), cutoff, double-sidedness and render queue:

| Variant | Shader | Notes |
| --- | --- | --- |
| `mtoon` | `VRM10/MToon10` | baseline: the VRM's own materials with the tuned look — shade colour per material class, shading toony 0.90 with a per-class shift, matcap off, a cool rim on hair and clothes, thin world-coordinate ink outlines in a darkened version of each material's own shade colour (see below) |
| `unlit` | `UniGLTF/UniUnlit` | flat main texture x base colour, no lighting; alpha mode and double-sidedness carried |
| `standard` | Unity built-in Standard (PBR) | `_MainTex`, `_Color`, `_BumpMap` / `_BumpScale`, metallic 0, smoothness 0.25, emission if non-black, cutout `_ALPHATEST_ON` / transparent Fade `_ALPHABLEND_ON`, `_Cutoff`, `_Cull`, render queue; reflections off |
| `standard-gloss` | Unity built-in Standard (PBR) | as `standard` with smoothness 0.55 |
| `legacy-diffuse` | `Legacy Shaders/Diffuse` (Lambert) | `Legacy Shaders/Transparent/Cutout/Diffuse` for cutout and `Legacy Shaders/Transparent/Diffuse` for transparent; the legacy shaders have no double-sided variant |
| `liltoon` | lilToon 2.4.1: `lilToon`, `Hidden/lilToonCutout`, `Hidden/lilToonTransparent`, and the `*Outline` shader of the same render mode for a solid | `_MainTex`, `_Color`, `_Cutoff`, `_Cull`, `_UseBumpMap` / `_BumpMap` / `_BumpScale`, emission if non-black; lilToon's own shadow on with its default lavender shadow colour (0.82, 0.76, 0.85), border 0.5, blur 0.1, and its outline at the per-class ink and width below |

The `mtoon` look (tuned round) copies each source material and then sets:

- **Shade colour per material class** — skin / face (names with `face`, `skin` or `body`):
  peach-pink (1.00, 0.80, 0.78); white / low-saturation cloth (cloth name and base texture mean
  luminance >= 0.55, chroma <= 0.12): light lavender-blue (0.78, 0.82, 0.96); hair (names with
  `hair`): a darker, richer version of the material's own colour (value x 0.78, saturation
  x 1.30); every other material: the previous lavender (0.86, 0.84, 0.96). The tints are applied
  at the material's own shade lightness (`luminance(shade) x tint / luminance(tint)`), so a dark
  material's shade stays darker than its lit side.
- **Shading** — `_ShadingToonyFactor` 0.90 on every material (crisp anime terminator) and
  `_ShadingShiftFactor` per class: skin 0.20 (towards the lit side: a face keeps very little
  shadow), white cloth -0.05, hair 0.00, other 0.00.
- **Rim and matcap** — the matcap stays off (`_MatcapColor` black, `_MatcapTex` cleared): the VRM
  0.x additive sphere map (`_SphereAdd`) migrates to an MToon10 matcap with a white factor and
  rim lighting mix 1, the pale warm fringe along `Sakurada_Fumiriya`'s edges. A dim, cool
  parametric rim runs on hair and clothes only, never on the face: `_RimColor` (0.32, 0.38, 0.48),
  `_RimFresnelPower` 5.0, `_RimLift` 0, `_RimLightingMix` 0.30, `_RimTex` cleared.
- **Outlines** — world coordinates, uniform width (the outline width texture is cleared), fixed
  colour (`_OutlineLightingMix` = 0) and the ink derived from each material's own applied shade
  colour: `ink = shade x 0.30` (never pure black). Face/skin 0.50 mm, hair 0.50 mm, clothes
  0.60 mm. Alpha-blended materials and the eye / brow / lash / eyeline / mouth / robo_face
  materials get no outline. `-vcOutlines off` turns every outline off (the speckle diagnostic);
  the report records `outlines`.

`liltoon` uses the same per-class outline ink and width (lilToon scales `_OutlineWidth` by 0.01 m,
so 0.05 / 0.05 / 0.06) and lilToon's own shadow rather than the MToon shade colours.

The other variants do not carry toon-only properties (shade texture/colour, matcap, rim, outline,
shading shift/toony, UV animation). A source material with no normal map still returns the
shader's default `bump` texture from `Material.GetTexture`, so the default is filtered out by name.
URP `Lit` is not offered: the project is a built-in render pipeline project and URP is not in
`Packages/manifest.json`. The lighting, ambient, floor and camera are identical across variants
(no per-variant exposure tweak).

The sequence report records `shaderVariant`, the description of what was mapped, `mtoonLook` (the
look policy when the variant is `mtoon`), `outlines` (`false` for `-vcOutlines off`), the lighting,
and per character `materials`: one line per source material with its shader, alpha mode, cutoff,
sidedness, main texture, normal map, emission and, for `mtoon` and `liltoon`, what the look or the
conversion set on it. On the `mtoon` variant each character also carries the face/skin shade
measure taken at frame 0 - `faceSkinCorners`, `faceSkinShadedShareTuned` and
`faceSkinShadedSharePrevious` (share of face-band face/skin triangle corners on the shade side of
the terminator under the tuned shading and under each material's own toony/shift) and
`faceSkinMeanShadeTuned` / `faceSkinMeanShadePrevious`.

### Shader comparison media

The six shader variants (`mtoon`, `liltoon`, `unlit`, `standard`, `standard-gloss`,
`legacy-diffuse`) can be rendered locally for side-by-side inspection (the earlier committed
4.4 m comparison stills/GIFs were removed in demo media rebuild to keep only the README media in the
repository). Render one variant with `-vcShader <variant> -vcStripes off` (plain floor, same as
the committed demo media):

```sh
for v in mtoon liltoon unlit standard standard-gloss legacy-diffuse; do
  xvfb-run -a -s "-screen 0 1280x720x24" Unity -batchmode -projectPath tools/unity-visual-check \
    -executeMethod UnityVisualCheck.Editor.Sequence.Run \
    -vcShader $v -vcStripes off -vcOut /tmp/vrm-soma-retarget-demo-$v
done
```

Encode each variant's frames into a local scratch directory (`OUT`, e.g. `artifacts/shader-compare`)
with the same filters as the README media, per variant (`$V`, frames in
`/tmp/vrm-soma-retarget-demo-$V`; at the 4.4 m framing, crop x = 660):

```sh
# three-up GIF, 960 x 480, 30 fps, 90 frames
ffmpeg -y -framerate 30 -start_number 0 -i /tmp/vrm-soma-retarget-demo-$V/Seed-san/Seed-san_%04d.png \
  -framerate 30 -start_number 0 -i /tmp/vrm-soma-retarget-demo-$V/humanis-default/humanis-default_%04d.png \
  -framerate 30 -start_number 0 -i /tmp/vrm-soma-retarget-demo-$V/Sakurada_Fumiriya/Sakurada_Fumiriya_%04d.png \
  -filter_complex "[0:v]trim=end_frame=90,crop=720:1080:660:0,setpts=PTS-STARTPTS[a];[1:v]trim=end_frame=90,crop=720:1080:660:0,setpts=PTS-STARTPTS[b];[2:v]trim=end_frame=90,crop=720:1080:660:0,setpts=PTS-STARTPTS[c];[a][b][c]hstack=inputs=3,scale=960:480:flags=lanczos,split[s1][s2];[s1]palettegen=max_colors=192:stats_mode=diff[p];[s2][p]paletteuse=dither=bayer:bayer_scale=5:diff_mode=rectangle" \
  -loop 0 "$OUT/demo-walk-$V.gif"

# three-up still at frame 22, 1920 x 960
ffmpeg -y -i /tmp/vrm-soma-retarget-demo-$V/Seed-san/Seed-san_0022.png \
  -i /tmp/vrm-soma-retarget-demo-$V/humanis-default/humanis-default_0022.png \
  -i /tmp/vrm-soma-retarget-demo-$V/Sakurada_Fumiriya/Sakurada_Fumiriya_0022.png \
  -filter_complex "[0:v]crop=720:1080:660:0[a];[1:v]crop=720:1080:660:0[b];[2:v]crop=720:1080:660:0[c];[a][b][c]hstack=inputs=3,scale=1920:960:flags=lanczos" \
  -frames:v 1 "$OUT/still-$V.png"
```

### Encode the GIF and MP4

From the frame directory (90 frames = the 3.0 s loop; frame 90 repeats frame 0, so the commands
stop at frame 89; the frames were rendered at 4.2 m, crop x = 639):

```sh
# three-up GIF: Seed-san | humanis-default | Sakurada_Fumiriya, 960 x 480, 30 fps, 90 frames (4.8 MB)
ffmpeg -y -framerate 30 -start_number 0 -i Seed-san/Seed-san_%04d.png \
  -framerate 30 -start_number 0 -i humanis-default/humanis-default_%04d.png \
  -framerate 30 -start_number 0 -i Sakurada_Fumiriya/Sakurada_Fumiriya_%04d.png \
  -filter_complex "[0:v]trim=end_frame=90,crop=720:1080:639:0,setpts=PTS-STARTPTS[a];[1:v]trim=end_frame=90,crop=720:1080:639:0,setpts=PTS-STARTPTS[b];[2:v]trim=end_frame=90,crop=720:1080:639:0,setpts=PTS-STARTPTS[c];[a][b][c]hstack=inputs=3,scale=960:480:flags=lanczos,split[s1][s2];[s1]palettegen=max_colors=192:stats_mode=diff[p];[s2][p]paletteuse=dither=bayer:bayer_scale=5:diff_mode=rectangle" \
  -loop 0 docs/media/demo-walk.gif

# single-character GIF (humanis-default), 960 x 540, 30 fps, 90 frames (1.8 MB)
ffmpeg -y -framerate 30 -start_number 0 -i humanis-default/humanis-default_%04d.png \
  -filter_complex "[0:v]trim=end_frame=90,scale=960:540:flags=lanczos,setpts=PTS-STARTPTS,split[s1][s2];[s1]palettegen=max_colors=192:stats_mode=diff[p];[s2][p]paletteuse=dither=bayer:bayer_scale=5:diff_mode=rectangle" \
  -loop 0 docs/media/demo-walk-single.gif

# 1080p MP4 (humanis-default), H.264, 30 fps, 90 frames (0.66 MB)
ffmpeg -y -framerate 30 -start_number 0 -i humanis-default/humanis-default_%04d.png \
  -frames:v 90 -c:v libx264 -preset slow -crf 18 -pix_fmt yuv420p -movflags +faststart \
  docs/media/demo-walk.mp4

# three-up poster PNG, 1440 x 720 (frame 0) (0.39 MB)
ffmpeg -y -framerate 30 -start_number 0 -i Seed-san/Seed-san_%04d.png \
  -framerate 30 -start_number 0 -i humanis-default/humanis-default_%04d.png \
  -framerate 30 -start_number 0 -i Sakurada_Fumiriya/Sakurada_Fumiriya_%04d.png \
  -filter_complex "[0:v]crop=720:1080:639:0[a];[1:v]crop=720:1080:639:0[b];[2:v]crop=720:1080:639:0[c];[a][b][c]hstack=inputs=3,scale=1440:720:flags=lanczos" \
  -frames:v 1 docs/media/demo-walk-poster.png
```

The 720-pixel-wide crop at x = 639 covers the whole silhouette of all three characters on every
frame (their projected viewport x ranges at 4.2 m are 0.365–0.675, 0.417–0.594 and 0.397–0.610;
the union is 595 px wide, leaving 62 px on each side of the pane).

### MotionBricks demo clips (pose_puppet, moving_chair, parkour)

The three MotionBricks-generated clips in `tools/visual-clip-generator/demo-clips/` are rendered the
same way, with the clip's prop spec and a per-clip camera so the character (and, where they apply,
the props) stay inside the 720 x 1080 pane crop:

- `moving_chair` — a **fixed** camera (`-vcFollow fixed`: the target held on the middle of the
  root path) at offset direction (0.90, 0.10, 0.44), 5.1 m: a three-quarter **front-right profile**
  view (64 deg from the front), so the character's right side reads as a profile while the front
  stays visible; the floor stripes are on. The front-left angle (-0.70, 0.10, 0.70) was tried and
  rejected: at 4.6 m the frame-0 silhouette of `Seed-san` (whose model carries a 1.57 m robot arm
  on its left side) spans 801 px and the clip-wide union 1300 px, and even the mirror
  (0.80, 0.10, 0.60) needs 5.4 m to fit the 720-px pane; from the right side the arm is
  foreshortened and the union is 703 px at 5.1 m.
- `parkour` — a **side view** that follows the root along **+Z only** (direction (1, 0.10, 0)) at
  5.1 m. The closer follow-Z camera lets the far prop leave the frame at the ends of the clip (the
  vault box before the run-up, the duck bar after the duck); the sequence report records those 4
  prop-margin failures per character, while the prop that matters is inside the 2 % margin when it
  is used (duck bar 0.092–0.348 at frames 143 and 184, vault box 0.068–0.096 at frame 296).
- `pose_puppet` — the root follow in X and Z with the default direction (0.80, 0.10, 0.60) at
  5.6 m (a 45 deg front-right three-quarter view).

The distances are the closest the 720-px pane crop allows (the crop must hold the whole projected
silhouette on every frame): at them the frame-0 silhouette is 62.1–75.9 % of the 1080-px pane
height on `moving_chair`, 58.3–70.4 % on `parkour` and 53.9–64.4 % on `pose_puppet` (before the
pass, at 8.2 / 16.0 / 7.5 m: 35.9–43.0 %, 18.7–22.3 % and 40.0–48.0 %). The tallest character's
lying pose or a side-view stride is wider than a 75 %-height figure in a 2:3 pane, so the short
and middle characters sit below the 75–85 % target; `Sakurada_Fumiriya` (1.92 m) reaches 76 % /
70 % / 64 % at frame 0 (78.5 / 71.1 / 70.5 % over the clip).

```sh
# retarget each clip onto the three fixtures (scratch output; not committed)
dotnet run --project tools/visual-clip-generator -c Release -- \
  --clip tools/visual-clip-generator/demo-clips/<clip>.json --out artifacts/unity-visual-demo/<clip>

# render 1920 x 1080 PNG frames: 229 / 280 / 411 frames per character
BASE="$PWD/artifacts/unity-visual-demo"
run() { # clip distance direction follow stripes [props]
  xvfb-run -a -s "-screen 0 1280x720x24" Unity -batchmode -projectPath tools/unity-visual-check \
    -executeMethod UnityVisualCheck.Editor.Sequence.Run \
    -vcData "$BASE/$1" -vcFollow "$4" -vcDirection "$3" -vcDistance "$2" -vcStripes "$5" \
    ${6:+-vcProps "$PWD/tools/visual-clip-generator/demo-clips/$1.props.json"} \
    -vcOut "$BASE/frames/$1"
}
run moving_chair 5.1 0.90,0.10,0.44 fixed on props
run parkour 6.2 1,0.10,0 z off props
run pose_puppet 5.6 0.80,0.10,0.60 xz off
```

(Paths passed to the editor must be absolute or relative to the Unity project directory: the editor
changes the working directory to `tools/unity-visual-check`.)

`-vcProps <file>` adds the clip's primitive prop boxes: `tools/visual-clip-generator/demo-clips/<clip>.props.json`
is a list of flat boxes (`name`, `size`, `position`, `rotation` (Euler degrees, yaw only),
`visibleFrom`, `visibleTo`, `color`) in the clip's model space (glTF right-handed, metres). Each box
is a Unity cube with a Standard-shader material (neutral colour, gloss 0.10, metallic 0), scaled by
the character's root scale around the rest hips (`restHip.xz + rootScale * position.xz`, height
`rootScale * position.y`, size `rootScale * size`), mirrored in x with its yaw sign flipped, and
shown only on frames `visibleFrom..visibleTo`. The report records each box's minimum viewport margin
and the run fails if a visible box leaves the 2 % margin or is never visible. The boxes are visual
props for the character — nothing asserts contact or hand grip with the character — but they are
**solid to the local Obi skirt cloth**: `ClothObstacles.Collect` (in `VisualCheckProps.cs`) hands
the visible prop boxes and the stage floor (`FloorCollider`, a 400 × 0.2 × 400 m box, top face at
0 m) to the skirt cloth rig, which mirrors each one into a `BoxCollider` + `ObiCollider` while it
is visible (see "Obi cloth (local, not distributed)" below for the collider and report details).
`moving_chair.props.json` keeps
both chairs visible from frame 0 to the last frame (12 boxes, 0..279): the clip is a static room
with two chairs, and the character uses chair A and then chair B; at 5.1 m the worst chair margin
is 0.093 (Sakurada_Fumiriya, `chair_a_leg_3` at frame 0). `parkour.props.json` keeps the duck bar,
its two posts and the vault box visible 0..410: at the closer camera the vault box is out of the
frame before the run-up and the duck bar after the duck (the report's 4 prop-margin failures per
character, at frames 1 and 409), while at the frames they are used the duck bar is at 0.092–0.348
margin (frames 143 and 184) and the vault box at 0.068–0.096 (frame 296).

`-vcFollow z|xz|fixed` sets the camera target: `z` (the default) follows the root along +Z only,
`xz` follows it in X and Z, and `fixed` holds the target on the middle of the clip's root path (the
midpoint of the root's X and Z range over the frames, at the 0.98 m look height). `-vcDirection
x,y,z` sets the offset direction from the look target to the camera (default (0.80, 0.10, 0.60));
`-vcDistance <m>` sets the camera distance (default 4.4, or 5.1 with `-vcFollow xz` or `fixed`).
The viewport margins are measured in the render target's own aspect: the stage sets the camera
aspect from its width and height, because in batch mode the screen aspect defaults to 4:3 against
these 16:9 frames and scaled every reported x offset.

Encode the three-up GIF (Seed-san | humanis-default | Sakurada_Fumiriya) with the same filter as
the walk demo, the per-clip crop offset (pose_puppet 699, moving_chair 565, parkour 590; 720 x
1080 panes) and the resolution, frame rate and colour count each clip needs to stay under 5 MB:
`pose_puppet` 960 x 480 at 20 fps with 48 colours; `moving_chair` 960 x 480 at 20 fps with 40
colours; `parkour` 720 x 360 at 20 fps with 40 colours (a larger character changes more pixels
per frame than the earlier distant framing did):

```sh
# $CLIP = pose_puppet | moving_chair | parkour; $N = 365 | 293 | 394; $X = 699 | 565 | 590
# $FPS / $W x $H / $COLORS = 20 / 960 x 480 / 48 | 20 / 960 x 480 / 40 | 20 / 720 x 360 / 40
ffmpeg -y -framerate 30 -start_number 0 -i $OUT/$CLIP/Seed-san/Seed-san_%04d.png \
  -framerate 30 -start_number 0 -i $OUT/$CLIP/humanis-default/humanis-default_%04d.png \
  -framerate 30 -start_number 0 -i $OUT/$CLIP/Sakurada_Fumiriya/Sakurada_Fumiriya_%04d.png \
  -filter_complex "[0:v]trim=end_frame=$N,crop=720:1080:$X:0,setpts=PTS-STARTPTS[a];[1:v]trim=end_frame=$N,crop=720:1080:$X:0,setpts=PTS-STARTPTS[b];[2:v]trim=end_frame=$N,crop=720:1080:$X:0,setpts=PTS-STARTPTS[c];[a][b][c]hstack=inputs=3,fps=$FPS,scale=$W:$H:flags=lanczos,split[s1][s2];[s1]palettegen=max_colors=$COLORS:stats_mode=diff[p];[s2][p]paletteuse=dither=bayer:bayer_scale=5:diff_mode=rectangle" \
  -loop 0 docs/validation/unity-visual/motionbricks-$CLIP.gif

# optional local 1080p MP4 of humanis-default (not committed)
ffmpeg -y -framerate 30 -start_number 0 -i $OUT/$CLIP/humanis-default/humanis-default_%04d.png \
  -frames:v $N -c:v libx264 -preset slow -crf 18 -pix_fmt yuv420p -movflags +faststart \
  $OUT/motionbricks-$CLIP.mp4
```

The committed GIFs are `docs/validation/unity-visual/motionbricks-pose-puppet.gif` (4.79 MB,
4,794,124 bytes, 243 encoded frames at 20 fps, 960 x 480, 48 colours),
`motionbricks-moving-chair.gif` (5.00 MB, 4,995,456 bytes, 195 frames at 20 fps, 960 x 480, 40 colours),
`motionbricks-parkour.gif` (3.71 MB, 3,713,814 bytes, 262 frames at 20 fps, 720 x 360, 40
colours), and `docs/media/motionbricks-dynamic.gif` (4.85 MB, 4,846,138 bytes, 171 frames at 20 fps,
960 x 480, 64 colours, 257 source frames, `-vcFollow xz -vcDirection 0.80,0.14,0.59 -vcDistance 6.4 -vcSkirtCloth off`,
crop `x = 600`); their measured report numbers are in
[`docs/validation/unity-visual.md`](../../docs/validation/unity-visual.md#motionbricks-demo-gifs)
and the 2026-12-30 re-renders in its floor-clamp re-render, smoother pose_puppet, floor-clamp & behaviour-map sweep, demo media rebuild, floor-clamp thigh-guard and SOMA-77
sections (all four demos regenerated with `--soma77` for natural relaxed finger curls). They were rendered with the spring-bone
simulation on (the default) and the spring gravity override at its default 0.3 (`-vcSpringGravity`,
see "Spring gravity" above), at the closer cameras above, with `-job-worker-count 1` in fine-mesh cloth so
the Burst solver's contact order (and with it the squeeze outcome) reproduces across runs;
`-vcSpringBones off` renders the spring-bone joints rigid and `-vcSpringGravity 0` reproduces the
gravity-free spring numbers of the spring-bone skirt render. `pose_puppet` and `moving_chair` use the local
Obi skirt cloth (`-vcSkirtCloth obi`) on humanis-default (see "Obi cloth (local, not distributed)"
above); `pose_puppet` and `parkour` were re-rendered on 2026-12-30 from clip data regenerated with
`--floor-clamp` (clamp alone; `moving_chair` stays unclamped because lifting its seated feet raises
the thighs into the Obi skirt cloth), and `parkour` uses the VRM spring-bone skirt
(`-vcSkirtCloth off`) as the skirt-fold fallback. The companion MotionBricks 1080p MP4s were removed
from `docs/media/` in demo media rebuild so only the README media remain tracked.

## Layout

```
Packages/manifest.json UniVRM v0.131.4 and lilToon 2.4.1 git packages and the registry packages they need
ProjectSettings/ProjectVersion.txt the editor version pin (the rest of ProjectSettings is generated)
Assets/Editor/VisualCheckSequence.cs demo sequence render: whole clip, demo look, PNG frame sequence
Assets/Editor/VisualCheckProps.cs primitive prop boxes for the demo clips (`-vcProps` spec, placement, visibility)
Assets/Editor/VisualCheckSpringBones.cs spring-bone runtime stepping and rigid-deviation measurement (`-vcSpringBones`)
Assets/Editor/VisualCheckShaderVariants.cs -vcShader material conversions (UniUnlit, Standard, Legacy Diffuse, lilToon)
Assets/Editor/VisualCheckMToonLook.cs the tuned MToon look (per-class shade colours, toony/shift, rim, ink outlines)
Assets/Editor/VisualCheckHarness.cs entry point, per-frame apply / measure loop, report
Assets/Editor/VisualCheckData.cs expected-data and .vrma readers, VRM bone-name mapping, mirroring
Assets/Editor/VisualCheckStage.cs camera, lights, ground plane, PNG render and silhouette check
Assets/Editor/VisualCheckReport.cs the report shape
Assets/Editor/VisualCheckSkirt.cs skirt lookup: weight-based skirt triangles, counts, bone influences, cloth mesh cut-out
Assets/Editor/VisualCheckSkirtCloth.cs the Obi-free seam for -vcSkirtCloth: ISkirtClothRig, SkirtCloth.Factory, the report shape
Assets/Editor/VisualCheckClothDebug.cs the cloth debug overlay (-vcDebugCloth) and the penetration diagnostic overlay (-vcPenetrationDiagnostics): capsule wireframes, particles, pins, red penetration markers; skin/clothing boundary geometry, region-coloured skin markers, clothing rings, worst triangle and text
Assets/ObiSmoke/Editor/ObiSkirtSmoke.cs local-only Obi cloth smoke (`#if OBI_PRESENT`: compiles to nothing without Obi)
Assets/ObiSmoke/Editor/ObiSkirtClothRig.cs local-only Obi skirt cloth rig for -vcSkirtCloth obi (`#if OBI_PRESENT`: compiles to nothing without Obi)
Assets/VisualCheckData/ generated: <character>.vrma and <character>.expected.json (check clip)
Assets/VisualCheckDataDemo/ generated: the walk demo clip's .vrma and .expected.json
```

`Library/`, `Temp/`, `Logs/`, `obj/`, `UserSettings/`, the resolved `Packages/packages-lock.json`,
the generated `ProjectSettings/` files, the local Obi install (`Assets/Obi/`, `Assets/Obi.meta`) and
the local symbol file (`Assets/csc.rsp`) are git-ignored.

## Limits

See the "What it does and does not show" section of
[`docs/validation/unity-visual.md`](../../docs/validation/unity-visual.md). In short: one synthetic
clip, three characters, one camera, a rest-pose contact reference, no foot IK in the check clip
(the walk demo media use the opt-in `--contact-ik` solve), the committed renders step the model's
VRM spring bones by default (the validation harness does not) and use the local Obi skirt-cloth
option on humanis-default (a solver smoke only outside a local install, see "Obi cloth (local,
not distributed)"), and no claim about naturalness.
