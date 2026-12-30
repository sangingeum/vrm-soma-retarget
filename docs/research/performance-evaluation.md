# Performance evaluation: skirt cloth solve, validation metric and the frame budget

Research note for the performance question: what does the skirt cloth simulation cost per frame, in
the headless Editor and in a built Unity player, what does the validation metric cost on top of
it, what would each option from the earlier notes add, and what does that mean against a 30 fps
(33.3 ms) frame budget? It changes no production code. *(For CPU retargeting and live runtime
playback scaling across 1–500 simultaneous VRM characters, see the standalone .NET benchmark suite
in [`tools/benchmarks/README.md`](../../tools/benchmarks/README.md) and its committed measurement
record in [`docs/validation/benchmarks.md`](../validation/benchmarks.md).)* Two scratch measurements were made for this
note and are not committed: an Editor phase-split probe around the committed rig (an instrumented
copy of the rig plus a small probe script) and a Mono Linux player benchmark that runs the same
cloth solve.

**Sources.** The committed `docs/validation/unity-visual/*.sequence-report.json` solve fields, the
record in [docs/validation/unity-visual.md](../validation/unity-visual.md) (wall times, per-clip
tables, the self-collision refresh), and the three companion notes for the cost of the options:
[Obi collision architecture](obi-collision-architecture.md),
[skinned-mesh collision detection](skinned-mesh-collision-detection.md) and
[collision proxy calibration](collision-proxy-calibration.md).

## Answer

- **The cloth solve alone exceeds a 30 fps frame budget.** The committed headless-Editor means are
  33.7-46.8 ms per frame over the eight clips (1848 particles, 3520 triangles, 12 substeps, 12
distance / 6 collision / 2 bending / 2 skin iterations, 11 capsules, 212 pins). 30 fps is 33.3 ms
  in total - solve, pose, render and everything else. Only one clip's mean (arms_crossing, 33.74 ms)
  is even nominally under it, and its maximum is 40 ms.
- **A built Mono Linux player measured 39.48 ms per frame mean for the solve** (walk demo clip,
  frames 1-29, no rendering), 38.81 ms on the same frames where the Editor probe measured 27.52 ms
  - the player is **1.41x the Editor** on a like-for-like run. The player build's generated Burst
  library header says `--target=X64_SSE2` (baseline x86-64) while the host CPU has AVX2 and FMA;
  the Burst target is the leading suspect for the gap and is a build setting to test.
- **The body-mesh validation metric is 0.6-1.2 s per frame - 20-35x the solve - and it is the vote,
  not `BakeMesh`.** Measured: measure 812 ms/frame, of which the body-mesh metric 798 ms:
  `BakeMesh` 0.16 ms, world transform 0.07 ms, BVH build 30.3 ms, the 24-ray vote plus nearest-depth
  query 767 ms (94.5 % of the measure), exact winding 0.6 ms. The proxy metric is 9.9 ms and the arm
  sweep 1.3 ms. A standalone `BakeMesh` call on the 10,774-triangle / 6,642-vertex Body mesh is
  0.13-0.16 ms.
- **The metric is validation-only and must never be part of a shipped frame.** A frame that
  measured it took 1,305 ms in the Editor (solve included).
- **Render cost in the Editor's batchmode llvmpipe** is 63-73 ms for `Camera.Render()` at
  1280x720 with 4x MSAA and about 104 ms for the full capture path (render, readback, PNG encode,
  pixel scan); this is a software rasteriser and not a GPU number. The player's render cost was
  **not measured** (section 3.4).
- **A realistic target for the implementation rounds:** the existing acceptance bar of mean solve
  <= 50 ms/frame is the right bar for experiments that do not change solver settings; a 30 fps
  total frame is not reachable at the current settings and needs a measured solver reduction
  (substeps 12 -> 6 with re-validation, or fewer particles, or the Burst target / player build), and
  the budget evidence has to come from a player run, not the Editor.

## 1. The committed numbers (Editor, batchmode)

### 1.1 Per-clip solve cost

Wall time of `ObiSolver.StartSimulation` + `CompleteSimulation` per clip frame, measured by the rig
with a `Stopwatch` (`solveFrames`, `solveMeanMsPerFrame`, `solveMinMsPerFrame` / `solveMinMsFrame`,
`solveMaxMsPerFrame` / `solveMaxMsFrame`, `solveWarmupMs` / `solveWarmupSteps` /
`solveWarmupMeanMsPerStep`). Unity 6000.7.0f1 headless Editor, llvmpipe, `-job-worker-count 1`
(deterministic contact order). 1848 particles, 3520 triangles, 1869 skirt vertices, 12 substeps,
11 colliders, 212 pinned particles.

| clip | frames | contact passes | solve mean ms | solve min ms @ frame | solve max ms @ frame | warm-up ms/step | collider contacts |
| --- | ---: | ---: | ---: | --- | --- | ---: | ---: |
| arms_crossing | 61 | 1 | 33.74 | 31.30 @ 11 | 40.01 @ 30 | 41.49 | 657 |
| hand_on_thigh | 61 | 1 | 33.88 | 30.78 @ 12 | 40.41 @ 18 | 41.43 | 640 |
| sit_on_floor | 61 | 2 | 40.09 | 36.91 @ 9 | 45.80 @ 60 | 44.41 | 2,493 |
| stand_up | 61 | 2 | 40.03 | 35.06 @ 50 | 46.37 @ 2 | 47.22 | 1,382 |
| moving_chair | 280 | 1 | 39.49 | 31.83 @ 12 | 50.69 @ 275 | 40.41 | 3,496 |
| parkour | 411 | 1 | 37.94 | 31.84 @ 41 | 48.72 @ 183 | 40.81 | 1,330 |
| pose_puppet | 229 | 1 | 46.80 | 33.77 @ 227 | 61.84 @ 134 | 40.98 | 844 |
| walk (demo clip) | 91 | 1 | 35.8 (quoted) | - | - | - | - |

Sources: `scenario-*.sequence-report.json` and `motionbricks-*.sequence-report.json` (humanis-default
entries); the walk demo clip's report is rendered into the scratch output directory and is not
committed - 35.8 ms/frame is the figure the validation record quotes (the self-collision refresh), and
moving_chair / parkour / pose_puppet there read 39.2 / 37.5 / 45.6 ms/frame against the committed
reports' 39.49 / 37.94 / 46.80 (the same configuration re-run; differences of 1-3 %).

The two seated scenarios run two contact passes (each pass half a step, 6 + 6 substeps = the same
12 substeps), which is why their means sit 6 ms above the standing scenarios. The demo clips carry
up to 3,496 collider contacts per step (moving_chair) against 640-657 on the standing scenarios.

### 1.2 The body-mesh validation metric and the clip wall times

The actual body-mesh penetration metric described in
[skinned-mesh-collision-detection.md](skinned-mesh-collision-detection.md) costs **0.6-1.2 s per
frame** in the Editor, on top of the solve: per frame `BakeMesh` of the 10,774-triangle Body mesh,
a BVH rebuild, 9,900 skirt-surface samples x 24 rays, a nearest-triangle depth for every inside
sample and one exact winding number per frame. It is always on when the skirt rig runs. Measured
wall times of the four demo clips and the four scenarios (humanis-default, renderer every frame,
1280x720 PNG):

| clip | frames | wall time | per frame |
| --- | ---: | ---: | ---: |
| parkour | 411 | 11 min 19 s | 1.65 s |
| pose_puppet | 229 | 8 min 14 s | 2.16 s |
| moving_chair | 280 | 7 min 54 s | 1.69 s |
| walk | 91 | 2 min 43 s (with the other two characters) | 1.79 s |
| each scenario | 61 | 1 min 20 s - 1 min 40 s | 1.3-1.6 s |

The prototype of the same code on .NET 8 (single-threaded, the same 10,774-triangle mesh) measured
BVH build 9.2 ms, the 24-ray vote 147 ms, the nearest-depth query 24 ms and the exact winding
1,735 ms for 9,900 samples. The Editor is 3.3x (BVH) to 5.2x (vote) slower than the prototype for
the same code - the same 4-8x factor the collision-detection note records.

## 2. Phase split, measured (Editor)

### 2.1 Method

An instrumented copy of the committed rig (same source, `Stopwatch` buckets added around the
solve, the measurement passes and the body-mesh metric's steps; no behaviour change) was driven by
a scratch probe that replicates the sequence renderer's per-frame order: apply the clip pose,
advance the cloth one step, then the measurement pass. The walk demo clip (soma_walk_demo, 91
frames) was run for frames 0-11, Editor 6000.7.0f1 `-batchmode` under `xvfb-run` (llvmpipe,
1280x720), default job worker count (not pinned to 1), with the floor as the only obstacle. Both
files are scratch and not committed.

### 2.2 Results

| phase | mean ms | min ms | max ms | n |
| --- | ---: | ---: | ---: | ---: |
| rig create (blueprint, subdivision, solver, colliders) | 526.9 | - | - | 1 |
| warm-up (60 solver steps, before frame 0) | 2070.8 (34.51 per step) | - | - | 60 |
| pose apply (clip rotations + root translation) | 0.074 | 0.025 | 0.597 | 12 |
| collider sync (`UpdateColliders` + `Physics.SyncTransforms` + collider world) | 0.543 | 0.157 | 4.553 | 12 |
| **solve** (`StartSimulation` + `CompleteSimulation`) | **27.656** | 25.684 | 29.888 | 12 |
| **measure** (the whole measurement pass) | **812.14** | 691.90 | 979.85 | 12 |
| - proxy metric (`MeasureMeshSurface`, 9,900 samples x 11 capsules) | 9.948 | 9.675 | 12.281 | 12 |
| - **body-mesh metric** (`MeasureBodyMesh`) | **798.20** | 678.28 | 963.17 | 12 |
| &nbsp;&nbsp;`BakeMesh` (Body renderer, 6,642 vertices) | 0.161 | 0.112 | 0.618 | 12 |
| &nbsp;&nbsp;world transform (6,642 vertices) | 0.072 | 0.069 | 0.078 | 12 |
| &nbsp;&nbsp;BVH build (10,774 triangles) | 30.273 | 28.781 | 31.968 | 12 |
| &nbsp;&nbsp;24-ray vote + nearest depth (9,900 samples) | 767.18 | 647.65 | 931.22 | 12 |
| &nbsp;&nbsp;exact winding at the worst sample | 0.626 | 0.537 | 0.965 | 7 |
| - adjacent gaps | 0.031 | 0.003 | 0.334 | 12 |
| - arm sweep | 1.298 | 0.203 | 1.651 | 12 |
| `Camera.Render()` to a 1280x720 MSAA 4 target | 66.97 (steady state, frames 1-11) | 62.67 | 73.01 | 11 |
| `stage.Render` (render + readback + PNG encode + pixel scan) | 103.61 (steady state, frames 1-11) | 97.34 | 111.92 | 11 |
| whole frame (`Step` + pose + render + capture) | 1304.6 | 879.7 | 4706.9 | 12 |

Frame 0 carries the warm-up (2,070.8 ms inside `Step`) and the first `Camera.Render` compiles
shaders (1,515.8 ms against 62-73 ms afterwards); the steady-state columns exclude both.

### 2.3 Reading

- **`BakeMesh` is not the cost; the vote is.** `BakeMesh` plus the world transform is 0.23 ms. The
  24-ray algebraic-crossing vote over 9,900 samples dominates at 767 ms (94.5 % of the measure,
  94.5 % of the body-mesh metric), the BVH build is 30 ms. Separating bake from vote answers the
  question left open in the collision-detection note: the 0.6-1.2 s/frame is a vote-and-BVH cost,
  not a `BakeMesh` cost, and any cheaper metric would have to replace the vote (the prototypes in
  that note try; none of the cheaper classifiers kept the accuracy).
- With the measurement pass on, a frame is ~1.3 s; with it off (what a game would run) the frame is
  the solve (27.7 ms here), the pose (0.07 ms), the collider sync (0.5 ms) and the render
  (67-104 ms on llvmpipe).
- The probe runs at the default job worker count; the committed reports pin
  `-job-worker-count 1`. The probe's 27.66 ms against the committed 35.8 ms for the same clip is
  consistent with the worker count (and partly the frame range: the probe covers frames 0-11).
  The player comparison below uses the same default worker count on both sides.

## 3. The Unity Player measurement

### 3.1 What was built and run

A Mono standalone Linux player (Unity 6000.7.0f1, default scripting backend, `PlayerBench.dll`
plus the Obi runtime) built from the same project. It contains a runtime copy of the rig and the
skirt lookup (the committed sources with the editor attribute removed; the measurement pass is
skipped and the actor's play-mode buffered insertion is done explicitly so the setup matches the
edit-mode Editor), a minimal stage (camera, two lights, ground, floor collider, 1280x720 MSAA 4
target) and a bootstrap that loads `fixtures/humanis-default/humanis-default.vrm` through UniVRM,
applies the clip poses from the walk demo clip's `expected.json` / `.vrma` and runs N frames,
timing pose, solve and (optionally) render per frame. The player build, the bench scripts and the
keeper materials are scratch and were removed from the tree after the measurements.

Run: `ClothBench.x86_64 -batchmode -nographics -benchFrames 30 -benchRender off` (solve only, no
graphics device). Command-line options: `-benchVrm`, `-benchData`, `-benchCharacter`,
`-benchFrames`, `-benchRender on|off`, `-benchOut`, `-benchPasses`.

### 3.2 Numbers

| phase | value |
| --- | ---: |
| VRM load (`Vrm10.LoadPathAsync`, ImmediateCaller) | 328 ms |
| rig create | 430.7 ms |
| frame 0 (includes the 60-step warm-up: 2434.6 ms = 40.58 ms/step) | 2434.6 ms |
| **solve, frames 1-29: mean 39.48 ms, min 37.94, max 42.82** | 39.48 ms |
| pose, frames 1-29 | 0.019 ms |
| total frame (pose + solve, no rendering), frames 1-29 | 39.50 ms |
| solve, frames 1-11 only (for the like-for-like comparison) | 38.81 ms |
| graphics device / backend | Null Device (`-nographics`), Mono, Linux player |

### 3.3 Editor vs Player

| measurement | Editor (probe, default workers) | Player (Mono, default workers) | ratio |
| --- | ---: | ---: | ---: |
| solve, walk clip frames 1-11 | 27.52 ms | 38.81 ms | **1.41x** |
| solve, walk clip frames 0-11 | 27.66 ms | - | - |
| warm-up per step | 34.51 ms | 40.58 ms | 1.18x |

The player is 1.41x the Editor on the same frames, and 38.81 ms against the committed Editor
number under `-job-worker-count 1` (35.8 ms) is also about 1.08x - so the Editor's committed numbers are
not a safe stand-in for the player either way. **The leading suspect is the Burst target:** the
player build's `lib_burst_generated` header records `--platform=Linux`, `--backend=burst-llvm-22`,
`--target=X64_SSE2`, while the Editor compiles Burst for the host CPU (this host has AVX2, FMA,
BMI2). Baseline SSE2 code in the Burst jobs would explain a 1.2-1.4x gap in a solver whose inner
loops (distance constraints, collision projections) are Burst jobs over `float3` data. This is a
hypothesis from the build output, not yet a controlled measurement: build the same bench with the
Burst AOT target set to the host CPU and re-run the same frames; if the player then matches or
beats the Editor, the fix is a build setting, not a code change.

The player bench has no `-job-worker-count 1`: both sides of the 1.41x comparison ran at the
default worker count, so the ratio is like-for-like.

### 3.4 What was NOT measured (and how to close it)

- **Render cost in the player, and the total frame time with rendering.** Not measured. Two
  attempts failed: (a) the solve-only player run printed all its results and then did not exit
  (the process did not terminate on the harness's `Application.Quit` / dispose path, so the shell
  `timeout` had to kill it - the numbers above are from the log it printed before that); (b) the
  same player run with `-benchRender on` under `xvfb-run -a -s "-screen 0 1280x720x24"` timed out
  (exit 124) without printing a single bench line, so the cause was not diagnosed (it may be the
  same exit-path problem, the render path in a batchmode player, or the display). The method to
  close it is the same bench with `-benchRender on` (the code path is written: `Camera.Render()` in
  to the stage's RenderTexture each frame, timed), or a player run with a real display. The number
  would mean: render cost for the same stage (one character, 1280x720, 4x MSAA) on llvmpipe
  (software) or on the GPU (display with hardware GL); the total frame time is pose + solve +
  render + everything the game adds.
- **IL2CPP script backend.** The player was Mono (the project default). IL2CPP is installed on the
  host; the same bench built with IL2CPP would answer whether the managed layer around the Burst
  jobs costs anything.
- **GPU rendering cost.** The Editor batch runs use llvmpipe (software OpenGL); the camera render
  numbers above are software rasteriser numbers at 1280x720 with 4x MSAA, not a GPU measurement.
- **The full eight clips in the player.** The player ran the walk clip only (30 frames). The
  per-clip Editor means are in section 1.1.
- **Why the player hangs at the end of the run.** Not diagnosed; the results are printed before
  the exit path, and the process had to be killed. It did not prevent the solve measurement.

## 4. Cost of the options (from the earlier notes)

Measured or estimated in the companion notes; the solve budget is 33.7-46.8 ms mean in the Editor
and 39.5 ms in the player today.

| option | cost | source |
| --- | --- | --- |
| **surface collisions on** | broadphase entries 1,848 -> 3,520 (1.90x); narrowphase up to 8 Frank-Wolfe iterations per pair vs one capsule evaluation, early exit at tolerance 0.005; 3 particles per contact projection; collision group projected 7 times per substep (i = 2,4,6,8,10 + final + closing) = 84 per step at 12 substeps; contact count 640-3,496 per step today. Expected a fraction of the frame, not a multiple; not measured. | Obi note 2.2, 1.5 |
| **self-collisions on** | measured 1.9-2.4x the solve: walk 35.8 -> 69.0, moving_chair 39.2 -> 75.1, parkour 37.5 -> 78.7, pose_puppet 45.6 -> 107.8 ms/frame; left off. | validation record |
| **+1 collider** (11 -> 12) | 55 -> 66 collider pairs (+20 %); +2 colliders 55 -> 78 (+42 %). Measurement loop's collider tests +9-27 %. The dominant work is the distance iterations, so the solve change is expected small; measure. | proxy calibration 4.2-4.3, 4.8 |
| **substeps 12 -> 14** | +17 % by the substep count (sit_on_floor 40.2 -> ~47 ms); 12 substeps is the measured need for the fine mesh. 12 -> 6 would roughly halve the solve (a 33.7 ms mean -> ~17 ms) but is a quality change to re-validate. | validation record motionbricks-demo |
| **collision iterations 6 vs 8** | identical on sit_on_floor (144 samples, -0.0304 m, 38.61 vs 38.59 ms) -> 6 kept. Below 6 untested. | validation record motionbricks-demo |
| **contact passes 2** | same 12 substeps (6 + 6), same substep length; no solve-count change, but changes the demo clips' results (pose_puppet 0 -> 14 surface samples, stretch 7.63x -> 10.21x). | validation record motionbricks-demo |
| **SDF narrow band rebuilt per frame** | 20 mm: 165 ms, 0.9 MB, 195,360 cells; 10 mm: 206 ms, 6.5 MB, 1.36 M cells; 5 mm: 367 ms, 48.7 MB, 10.2 M cells (prototype .NET 8). 20-60x the Editor solve. | collision-detection note 4.2 |
| **SDF full grid, 10 mm** | 2,177 ms build, 5.2 MB. | collision-detection note 4.2 |
| **inclusion field** | 20 mm 16 ms / 0.2 MB; 10 mm 22 ms / 1.3 MB; no internal cells on this mesh. | collision-detection note 4.2 |
| **bone-local fields, 5 mm** | built once 325 ms, 6.7 MB (64 fields, 1.75 M cells); 3.3 ms per 9,900 queries -> ~0.6 ms for 1,848 particles. | collision-detection note 4.2, 5 |
| **BVH build over 10,774 triangles** | 9.2 ms prototype (.NET 8) / 30.3 ms Editor (measured here). | collision-detection note 4.2 / this note 2.2 |
| **24-ray vote, 9,900 samples** | 147 ms prototype / 767 ms Editor (measured here); 8-ray 41 ms; exact winding 1,735 ms per 9,900 prototype (12x the vote). | collision-detection note 4.2 / this note 2.2 |
| **Obi distance field (ASDF)** | octree, 8 corner distances + 10 error samples per node through a BIH; a one-time asset build, not a per-frame rebuild. | collision-detection note 1.4, 5 |

## 5. Budget analysis

30 fps = **33.33 ms** total frame (60 fps = 16.67 ms).

| item | Editor (committed, 1 worker) | Editor (probe, default workers) | Player (Mono, default workers) |
| --- | ---: | ---: | ---: |
| solve mean | 33.74 - 46.80 ms | 27.66 ms (walk, frames 0-11) | 39.48 ms (walk, frames 1-29) |
| solve max | 40.01 - 61.84 ms | 29.89 ms | 42.82 ms |
| pose + collider sync | not reported | 0.6 ms | 0.02 ms (pose only) |
| render (1280x720, 4x MSAA) | ~67 ms `Camera.Render()` + ~36 ms capture (llvmpipe) | 66.97 ms + 36.6 ms | not measured |
| validation metric | 600-1,200 ms (always on with the rig) | 812 ms | not in the player bench |

Verdict: **the current configuration does not meet a 30 fps frame budget in either environment.**
The solve alone is 33.7-46.8 ms mean (Editor) and 39.5 ms (player); the worst frames are 61.8 ms
(Editor, pose_puppet) and 42.8 ms (player, walk). Rendering (llvmpipe, software) is another ~67 ms;
a GPU render cost is unknown. A 30 fps target would need the solve plus pose plus render to fit in
33.3 ms, i.e. the solve at or below roughly 25 ms with any meaningful render cost, or a lower
frame-rate target for the cloth.

What would have to change, in the order the numbers suggest:

1. **Substeps 12 -> 6** (the dominant dial): roughly halves the solve (12 distance iterations x 12
   substeps is the dominant work; a 33.7 ms mean -> ~17 ms, a 46.8 ms mean -> ~23 ms in the Editor).
   This is a quality change: the validation round that chose 12 substeps is recorded, and the
   eight-clip validation (penetration, stretch, drape, tunnelling, contacts) must be re-run at 6.
2. **Particle count / subdivision** (1848 particles from the order-4 subdivision of the 138-vertex /
   220-triangle skirt): a coarser subdivision cuts the particle count, and the particle loop, but
   loses the fine-mesh properties (rest edge 0.0106 m minimum, chord sag under 3 mm) that the
   earlier rounds established; the coarse mesh was measured worse for penetration.
3. **Distance iterations 12 -> lower**: the dominant per-substep cost is 12 sequential distance
   iterations; the order is Sequential (Gauss-Seidel) and a Parallel order is a stability change.
   Collision iterations 6 -> 2-4 is untested below 6.
4. **The player build's Burst target** (X64_SSE2 today): if setting the host-CPU target recovers
   the 1.4x gap, that is a free win, not a code change.
5. **Surface collisions are not a way to meet the budget**: they add a 1.9x broadphase and up to
   8x narrowphase per pair on top of the current solve; they are a quality experiment, not a
   performance one.

A realistic target statement for the implementation rounds: keep the existing mean solve
<= 50 ms/frame bar for experiments that do not touch the solver settings; and for the product
target state plainly which frame rate the configuration gives - 30 fps needs a measured reduction
of the solve (item 1 or 2) validated on the eight clips and a player measurement, otherwise the
configuration is a ~20 fps cloth (50 ms budget) at best.

## 6. Acceptance criteria for the implementation rounds

1. **Report the solve separately from the measurement.** Every cloth experiment reports
   `solveMeanMsPerFrame`, `solveMaxMsPerFrame`, `solveMinMsPerFrame`, `solveWarmupMeanMsPerStep`
   and, where a probe is run, the phase split (pose, collider sync, solve, measure, render). The
   measurement pass (0.6-1.2 s/frame) is never counted in the solve and is never enabled in a
   shipped frame or in the player benchmark.
2. **Solve bar (unchanged configurations):** mean solve <= 50 ms/frame on every clip; report the
   per-clip mean and max, not an average over clips.
3. **Any solver-setting change** (substeps, distance / collision / bending / skin iterations,
   contact passes, surface collisions, particle count) must re-run the eight clips (four scenarios
   + four demo clips) and report all the existing guards: no non-finite samples, no sequence
   failures, edge stretch <= 20x, arm-end per-substep motion <= 4 mm and <= 10.6 mm minimum rest
   edge, zero arm-sweep crossings, arm-end contact run >= 5 frames on the hand scenarios, the
   body-mesh counts / depths / worst winding, the proxy counts, the drape guard (lap >= 35 %,
   floor >= 57 % on pose_puppet) and a deterministic repeat.
4. **A budget claim must be a player measurement.** The Editor's `-job-worker-count 1` numbers are
   the deterministic reference, not the budget evidence: the player is 1.41x the Editor on the same
   frames today. The player bench must report solve, render and total frame time separately, the
   graphics device (llvmpipe vs GPU), the scripting backend (Mono / IL2CPP) and the Burst target
   recorded in the build's `lib_burst_generated` header.
5. **The player bench is re-run with the host-CPU Burst target** before attributing the 1.41x gap
   to anything else; record both builds.
6. **Surface collisions** are accepted only if, with `surfaceCollisions = true` and the reported
   simplex counts (point / edge / triangle = 0 / 0 / 3,520) and `surfaceCollisionIterations` /
   `surfaceCollisionTolerance`, the worst body-mesh depth and >1 cm count improve on the clips
   that motivated it without breaking the 50 ms mean bar, the 20x stretch bar or the drape guard.
7. **Render cost is reported with its device**: a 1280x720 4x MSAA llvmpipe number (about 67 ms
   `Camera.Render()`, 104 ms with capture) is not a GPU number; state the device next to the figure.
8. **Do not propose a 30 fps claim** without a player run whose total (solve + pose + render +
   everything) is <= 33.3 ms on the target hardware; the current numbers are 34-47 ms (Editor) and
   39.5 ms (player) for the solve alone.

## 7. Limits of this note

- The Editor phase split is the walk demo clip, frames 0-11, one run, default worker count; the
  committed per-clip means are over all frames of eight clips at one worker. The phase ratios (vote
  dominates the measure, `BakeMesh` is negligible) are large enough to stand on one clip.
- The player ran the walk clip, 30 frames, Mono, `-batchmode -nographics` (solve only); render and
  total frame time in the player were not measured (section 3.4). The player bench used a runtime
  copy of the rig (the committed source with its editor attribute removed, the measurement pass
  skipped and the play-mode buffered actor insertion done explicitly); the solve path is the same
  `StartSimulation` + `CompleteSimulation` call.
- The Burst-target explanation for the 1.41x gap is read from the build's generated library header,
  not yet from a controlled build-and-measure pair.
- The Editor render figures are llvmpipe (software OpenGL) at 1280x720 with 4x MSAA; a timing run on
  the host GPU was not made.
- The option costs in section 4 come from the three companion notes (prototype .NET 8 timings and
  source estimates); the Editor is 3.3-5.2x slower than the .NET 8 prototype for the same code, so
  those prototype figures are lower bounds for Editor-equivalent work.

*The instrumented rig copy, the Editor probe and the player bench (runtime rig copy, stage,
benchmark bootstrap, keeper materials, scene) were scratch and are not committed; the numbers
above are their output on humanis-default and the walk demo clip.*
