# Character physics validation framework: body types, garments, motions and a reusable physical profile

Research note proposing how the Unity cloth validation environment grows from a single-character
skirt test into a **character physics validation framework**: a matrix of VRM body types,
garments and motions that is measured automatically, a reusable physical profile that each
character, garment and motion carries, and an offline evaluation of a new VRM before it is
accepted. It changes no production code. Everything described as existing is named by its
report field or source file; everything else is a proposal.

**Sources.** The four research notes that precede this one:
[the Obi 7.2 collision study](obi-collision-architecture.md),
[the skinned-mesh collision note](skinned-mesh-collision-detection.md),
[the collision proxy calibration](collision-proxy-calibration.md) and
[the performance evaluation](performance-evaluation.md); the validation record in
[docs/validation/unity-visual.md](../validation/unity-visual.md) and the committed
`sequence-report.json` files in `docs/validation/unity-visual/`; the harness source and README
in `tools/unity-visual-check/` (the skirt-cloth rig is `Assets/ObiSmoke/Editor/ObiSkirtClothRig.cs`,
the skirt lookup `Assets/Editor/VisualCheckSkirt.cs`, the sequence renderer
`Assets/Editor/VisualCheckSequence.cs`); the clip generator in `tools/visual-clip-generator/`;
and the fixture record in `fixtures/README.md`.

## Answer

- **The unit of the framework is a cell: one character x one garment x one motion.** A cell is
  one harness run that applies the motion to the character, simulates that garment, measures
  the result and writes one report with a pass/fail verdict. The example matrix - 5 VRM body
  types x 5 garments x 10 motions - is 250 cells. At the measured cost (1.3-2.16 s per frame
  with the body-mesh metric on; the eight existing clips average 157 frames) one full pass is
  39,219 frames, **14-24 hours** of Editor wall time and about **62 MiB** of reports. A full
  matrix is a nightly or release gate, not a per-change check; the full-fidelity body-mesh
  measurement on every frame is the reason.
- **The measuring half already exists for one cell family: humanis-default x skirt x 8 clips.**
  The harness reports proxy penetration and actual body-mesh penetration, stretch, drape,
  arm-end contact and tunnelling, solver cost, the collider-sync proof and a debug overlay, and
  the four validation scenarios have stated thresholds. What is missing is not a new simulator:
  the **profiles** that replace the hand-set capsule constants and the skirt-bone-specific
  lookup; the **matrix layer** (a manifest, a runner, a verdict summariser); two **metrics**
  (recovery after the motion, and a bend measure); and the **offline calibration pass** the
  profile needs and a pre-import evaluation of a new VRM is built from.
- **The reusable physical profile is three JSON layers plus the shared measurement contract.**
  - **Character** (per VRM): mesh identity and hash, skeleton proportions, the bone-local
    collision primitives with their derivation record and coverage, and the validation clip
    list with its guards - the `character-collision-profile/1` of the proxy-calibration note,
    wrapped with the identifiers the rest of the framework needs.
  - **Garment** (per garment instance): how its triangles are selected, the particle mesh, the
    pins, the material, the solver settings and the garment bars.
  - **Motion** (per clip): the clip and its phases, planted contacts, props, per-motion
    thresholds, solver overrides and a settle window.
  - **Shared**: metric definitions, report schema, default bars, the one-worker determinism
    pin (`-job-worker-count 1`).
- **The first build is the offline profile fit.** The procedure in the proxy-calibration note is
  cheap ("the eight clips skin and measure in a few seconds in a compiled language") and needs
  no Unity; it is both what the framework needs to load a character and what a pre-import
  evaluation of a user's VRM is. It is the only gap that blocks everything else.
- **Two blockers are not of engineering scale.** Garment segmentation beyond the skirt: the
  only rule today is a bone-name token (`Skirt`), and only one of the three characters has
  skirt-weighted triangles at all. And garments across body types: a garment today is a cut of
  the character's own body mesh (the skirt is 220 triangles of humanis-default's `Body`), so
  "5 garments x 5 body types" is 25 garment instances unless a garment becomes a standalone
  skinned mesh fitted to a body.
- **The budget is not there for a product claim.** The solve alone is 33.7-46.8 ms per frame in
  the Editor and 39.48 ms in a built player against a 33.3 ms 30 fps frame; the body-mesh metric
  is 0.6-1.2 s per frame and must never ship. The framework reports both separately; a 30 fps
  claim needs a measured solver reduction and a player run.

## 1. What exists today

### 1.1 The Unity visual-check harness

| piece | where | what it does today |
| --- | --- | --- |
| visual check | `tools/unity-visual-check`, `Harness.Run` | three characters (humanis-default 1.703 m, Seed-san 1.580 m, Sakurada_Fumiriya 1.921 m) x 61 frames at 30 fps: joint position (bar 5 mm), pose (bar 0.5 deg), foot contact (PENETRATED / ELEVATED / MOVING / PLANTED, tolerances 0.02 m above, 0.03 m below, 0.15 m/s), lowest skinned vertex against the ground plane, 1280 x 720 capture frames |
| sequence renderer | `Sequence.Run` | renders every frame of a clip at 1920 x 1080 (or 1280 x 720): demo clips, validation scenarios, props, capture frames; `-vcEvery` skips only the render and image measurements (every clip frame is still applied and stepped) |
| skirt lookup | `SkirtLookup` | selects triangles whose three vertices each carry at least 0.5 skin weight on a bone whose name contains `Skirt`; cuts them out. humanis-default: 138 vertices, 220 triangles from `Body` sub-mesh 1; the other two characters have none |
| skirt cloth rig | `ObiSkirtClothRig` (`-vcSkirtCloth obi`, local Obi 7.2, not distributed) | 1,848 particles, 3,520 triangles, 12 substeps, 11 capsule colliders, 212 pins, 4 mm particle radius, 60 warm-up steps; several hundred report fields |
| validation scenarios | 4 clips of 61 frames | `arms_crossing`, `hand_on_thigh`, `sit_on_floor`, `stand_up`; thresholds stated before the runs, PASS when every one holds |
| demo clips | 4 clips | `walk` (91 frames), `pose_puppet` (229), `moving_chair` (280), `parkour` (411); these are recorded numbers, not verdicts |
| debug overlay | `-vcDebugCloth on` | red capsule markers and orange body-mesh markers drawn on a rendered frame, with pixel counts |

The four validation scenarios' thresholds, as the record states them: no non-finite particle
samples; no mesh-surface sample deeper than 1 cm into a body capsule and worst depth <= 1 cm;
no sequence failures; max cloth edge stretch <= 20x rest; arm-end capsule motion per substep
<= 1 x particle radius (4 mm) and <= 1 x the minimum rest edge (10.6 mm); swept-segment/edge
crossings 0; mean solve <= 50 ms/frame; on the two hand scenarios an arm-end contact run
>= 5 frames. The demo clips are not held to these: their last record reports 2, 15 and 3
sequence failures on `moving_chair`, `parkour` and `pose_puppet`.

### 1.2 The four research notes in one table

| note | question it closed | the answer the framework builds on |
| --- | --- | --- |
| [Obi 7.2 collision architecture](obi-collision-architecture.md) (T-001278) | what the collision model is and what the rig uses | contacts are generated once per solver step, not per substep; 12 substeps and 6 collision iterations (7 collision projections per substep, the last word in each); thickness is added to the collider radius (effective radius `r + t`); capsule proxies cover 75.1 % of the 2,869 proxied vertices; the pelvis (0.164 m measured) outgrows its 0.095 m capsule and the torso has no capsule; the blouse is an open bowl and is deliberately not a collider; self-collision costs 1.9-2.4x and is off; the experiment list |
| [Skinned-mesh collision detection](skinned-mesh-collision-detection.md) (T-001279) | how to detect penetration against the animated body mesh | the 24-direction algebraic crossing vote is the only measured method that stays right across the open mesh: false positives 0.018 %, false negatives 5.2 % against exact winding > 0.5, 100 % above 0.75; 0.6-1.2 s/frame in the Editor; SDFs, inclusion fields and nearest-surface sign tests fail; a per-bone distance field is cheap to query (3.3 ms per 9,900) but rigid and open at the joints; the recommended runtime form is a per-character collision profile of bone-local primitives |
| [Collision proxy calibration](collision-proxy-calibration.md) (T-001280) | how the capsule proxies fit and what a character-independent profile looks like | the eight-step calibration procedure; the `character-collision-profile/1` JSON (bone-local primitives, per-primitive derivation record, coverage summary, guards); coverage by region (proxied 75.1 % at radius, 89.6 % at the effective surface; torso 16.3 %; pelvis p95 0.101 m against a 0.164 m maximum); structural and pose-driven overlaps; constants cannot be character-independent (the 0.30 x forearm hand fallback is 15 mm short on Seed-san); the automatic calibration of a new VRM |
| [Performance evaluation](performance-evaluation.md) (T-001281) | what the solve and the validation metric cost against the frame budget | solve mean 33.7-46.8 ms/frame in the Editor (1 worker) and 39.48 ms in a Mono player (1.41x the Editor like-for-like); 30 fps is 33.3 ms and is not met; the body-mesh metric is 0.6-1.2 s/frame, of which the vote is 767 ms of 798 ms and `BakeMesh` 0.16 ms; the option costs; the acceptance criteria for the implementation rounds |

### 1.3 The one cell that works today

The committed record is one character, one garment, eight clips. The 8 clips total **1,255
frames** (walk 91, pose_puppet 229, moving_chair 280, parkour 411, four scenarios at 61 each),
and the committed `sequence-report.json` files hold the baseline a matrix cell would be
compared against. The record already shows both halves of the collision question disagreeing
where it matters:

| clip (frame) | proxy samples | body-mesh samples | why they disagree |
| --- | ---: | ---: | --- |
| `pose_puppet` | 0 | 449,968 (worst 46 mm, winding 1.70) | torso, back and pelvis have no capsule; the lying body sits 0.408 m below the floor at frame 51 |
| `parkour` 316 | 127 | 1,370 (worst 33 mm, winding 1.73) | the hips capsule (0.095 m) is narrower than the measured pelvis (0.164 m) |
| `walk` 14 | 192 | 39 (all pinned, 4.3 mm, winding 1.24) | the thigh capsule is 2 mm wider than the thigh mesh; only the pinned waistband is real |
| `moving_chair` 112 | 46 | 216 (winding 0.50, skin 0.00) | the body-mesh samples are inside the top's open bowl (blouse), not the skin |

The per-clip table, the winding classification of the residual frames and the metric's limits
are in [docs/validation/unity-visual.md](../validation/unity-visual.md).

## 2. The target: a matrix of cells

### 2.1 The cell and the run model

A **cell** is one (character, garment, motion) triple. One run of a cell means: load the
character from its VRM, build the garment's cloth rig on it, apply the motion clip frame by
frame at a fixed step, simulate, measure, and write one report. The report is the existing
`sequence-report.json` schema plus the cell's identifiers; the verdict is computed against the
thresholds the profiles carry.

Proposed run objects (all JSON, one schema id each):

| object | schema | lives with |
| --- | --- | --- |
| character physics profile | `character-physics-profile/1` | the fixture (next to the measured `.profile.json`), committed |
| garment profile | `garment-profile/1` | the garment asset, committed |
| motion profile | `motion-profile/1` | the clip, committed |
| suite manifest | lists the cells and the profiles they use, plus the threshold profile | one named suite, e.g. `suites/reference.json` |
| cell report | the sequence report + `character`, `garment`, `motion`, `verdict` | one file per cell |
| matrix summary | per cell the verdict and its worst metric per family | one file per suite run |

Rules the runner adds on top of the existing harness, all of them cheap:

- **One worker.** `-job-worker-count 1` for every cell (the committed reference runs use it); a
  repeated cell must reproduce its report. The one recorded mismatch - `pose_puppet`
  prop/floor samples 1,850 -> 1,844 and lap contact 37.19 -> 37.21 % in a rerun - is a reason
  to carry a repeat check rather than assume byte equality everywhere.
- **The measurement cost is reported separately from the solve.** Never in a performance
  number (`solveMeanMsPerFrame` is the solve only; the metric is 0.6-1.2 s/frame on top).
- **A verdict needs a stated bar.** The existing scenario thresholds are proxy-based; the
  actual body-mesh numbers have no absolute bar today (they are compared with the baseline),
  so the framework must state per-family bars or say plainly that a family is reported-only.
- **The report references the profile hashes**, so a changed profile is visible as a diff in
  the baseline.
- **Coarse and full fidelity.** A coarse cell measures the proxy metric every frame and the
  body-mesh metric on a sampled frame set; a full-fidelity cell runs it on every frame. Only
  full-fidelity numbers are acceptance numbers. No sampling switch exists today: `-vcEvery`
  skips render and image measurements, not the body-mesh metric, which is on whenever the
  skirt rig runs.

### 2.2 The example matrix and its axes

- **Body type** = a VRM plus its calibrated character profile. Five candidates already exist
  among the seven fixtures: humanis-default (1.703 m), humanis-wick (1.42 m, 21 humanoid
  bones, a sparse rig), Seed-san (1.580 m, 51 bones), Sendagaya_Shino (1.645 m) and
  Sakurada_Fumiriya (1.921 m). None is a heavy or child-proportioned build; `fixtures/README.md`
  still asks for such a character.
- **Garment** = a cloth asset with its garment profile. The review names a skirt, a long coat,
  a shirt and trousers; a fifth (a dress, say) completes the set. Today the only garment is
  the skirt, and it exists only as a cut of humanis-default's own `Body` sub-mesh.
- **Motion** = a clip with its motion profile. Today: 8 clips. A 10-motion set covering walk,
  run, sit, lie, jump and their transitions needs at least a run, a jump, a front/side lie and
  a recover-and-stand clip, none of which exist.

**The garment-body coupling is the matrix's central tension.** A skirt cut from
humanis-default's mesh is not an asset for Seed-san: the garment is skinned to the character's
own bones and cut from its own sub-mesh. So "5 garments x 5 body types" is **25 garment
instances** (a cut per character) unless a garment becomes a standalone skinned mesh fitted to
a body, with its own skin weights. The first reading is what the existing pipeline does; the
second is what a garment library would need. This is an open question (section 8), and the
phasing below assumes cuts per character.

### 2.3 What a cell's verdict looks like

The verdict is a conjunction of the bars that apply to the cell: the scenario-style bars
(non-finite samples, failures, proxy penetration <= 1 cm, stretch <= 20x, arm-end per-substep
motion, sweep crossings, contact run, mean solve <= 50 ms/frame) plus the garment's drape bars
where the motion has a lying or seated phase, plus the motion's own thresholds. The
body-mesh numbers are always reported next to the verdict; whether they gate a cell is a bar
the framework must add (open question).

### 2.4 Cost of the example matrix

| quantity | arithmetic | result |
| --- | --- | ---: |
| cells | 5 x 5 x 10 | 250 |
| frames per pass | 250 x 157 (the 8-clip average) | 39,219 |
| wall time, full fidelity | 39,219 x 1.3-2.16 s/frame (measured wall, renderer every frame) | 14.2-23.5 h |
| without the renderer | 39,219 x 0.63-1.25 s/frame (metric + solve) | 6.9-13.6 h |
| body-mesh metric alone | 39,219 x 0.9 s/frame | 9.8 h |
| solve alone | 39,219 x 0.04 s/frame | 26 min |
| body-mesh metric on every 5th frame | 39,219 / 5 x 0.9 s | 2.0 h |
| body-mesh metric on every 10th frame | 39,219 / 10 x 0.9 s | 1.0 h |
| reports | 250 x 261,659 bytes (the mean of the seven committed sequence reports) | 62.4 MiB |

A shorter motion set moves this proportionally: at 90 frames average the same 250 cells are
22,500 frames (8.1-13.5 h at 1.3-2.16 s/frame; 5.6 h of body-mesh metric). The arithmetic uses
measured numbers from the record; the only assumption is the 157-frame average and the 0.9
s/frame metric mean inside its 0.6-1.2 s range.

## 3. The metrics

Each family below says what is measured today, by which report fields, with which bar, and at
what cost. "New" means the metric does not exist and the framework needs it.

### 3.1 Collision

| measure | question | report fields | bar / status | cost |
| --- | --- | --- | --- | --- |
| proxy penetration | is a skirt-surface sample inside a body capsule (radius `r`)? | `meshSurfaceOverlapSamples`, `...FreeSamples`, `...PinnedSamples`, `meshSurfaceMaxDepthByCollider`, `meshSurfaceMinClearanceM` | exists; scenario bar: no sample > 1 cm, worst <= 1 cm | 9.9 ms/frame (9,900 samples x 11 capsules) |
| actual body-mesh penetration | is the sample inside the skinned body mesh? | `bodyMeshSurfaceInsideSamples`, `...PinnedSamples`, `...FreeSamples`, `...InsideSamplesDeeperThan1cm`, `...DeeperThan2cm`, `...WorstDepthM`, `...WorstWinding`, topology counts | exists; **no absolute bar** - compared with the baseline for every profile change | 0.6-1.2 s/frame (the vote 767 ms of the 798 ms metric) |
| winding at the worst sample | is that sample in the body skin or in the open top's bowl? | `bodyMeshSurfaceWorstWinding`, per-frame `bodyWorstWinding` | exists; 1.05-1.95 inside the body skin, 0.4-0.7 in the bowl, about 0 outside | 0.6 ms/frame (one exact winding) |
| tunnelling | can an arm capsule pass a particle or an edge inside one substep? | `armEndMaxFrameMoveM`, `armEndWorstSubstepMoveM`, `armEndSubstepOverParticleRadius`, `armEndSubstepOverRestEdgeMin`, `armEndSubstepOverRestEdgeMedian`, `armSweepCrossings`, `armSweepEdgeTests`, `armSweepNearFrames` | exists; bar: 0 crossings; <= 1x particle radius (4 mm); <= 1x min rest edge (10.6 mm) | 1.3 ms/frame |
| hand contact and overlap | does the hand touch the cloth, or is cloth inside the hand capsule? | `armEndContactFrames`, `armEndContactLongestRunFrames`, `handOverlapSamples`, `worstHandOverlapDepthM`, `worstFreeHandOverlapDepthM` | exists; bar: contact run >= 5 frames on the two hand scenarios; hand-overlap frames 0 | cheap |
| profile coverage | do the primitives cover the body? | character profile `coverage` (vertex counts, inside radius, inside effective, by region) | procedure exists offline; the rest-pose fitter is committed as `tools/collision-profile` (T-001287); the posed-clip calibration is not committed | offline, seconds |

Reading rules the record establishes and the framework must keep: the proxy metric
over-counts where a capsule is wider than the limb and under-counts where the body has no
capsule; the body-mesh samples inside the open blouse bowl are counted as inside the body mesh
and must be told apart by the winding number; the pinned waistband is a real shallow
penetration in every clip (walk 734 samples at most 6 mm, winding 1.19) and is not a
simulation result.

### 3.2 Deformation

| measure | report fields | status |
| --- | --- | --- |
| stretch | `clothMeshMaxEdgeStretchRatio` (bar 20x), `...StretchFrame`, `clothMeshStretchEdgesOver15x`, `...Over2x`, `clothMeshMaxDeformedEdgeM` / `Frame`, `restEdgeMinM` 0.0106, `restEdgeMedianM` 0.0173 | exists |
| displacement from the rigid pose | `maxDisplacementM`, `p99DisplacementM`, `meanDisplacementM`, `maxDisplacementParticle` / `Frame`, `waistbandMaxDisplacementM` | exists (whole clip) |
| bend | none: `bendingCompliance` 0.05 and `maxBending` 0.08 are solver settings, `maxCompression` 1 is a distance setting | **new** |

The review asks for a bend measure. Nothing reads the cloth's bending today: a bend metric
would compare the posed cloth with its rest surface - e.g. the change of the dihedral angle
across each interior edge, or the total curvature / area change of the garment - and needs a
bar. It is cheap to compute from the data the rig already holds, but has to be defined and
measured before a bar is set.

### 3.3 Recovery after the motion

There is no recovery metric today. The closest existing fields are the whole-clip displacement
maximum, `minColliderClearanceM`, and the drape summary (`drapeMinHeightM`, `drapeMeanHeightM`,
`drapeMaxHeightM`, `drapeLapContactFraction`, `drapeFloorContactFraction`, the lying-frame
count) - all reported for the clip as a whole, none for the state after the motion.

Proposed definition: every motion clip ends with a **settle window** - final pose held still,
fixed step, at least 1 s (30 frames). Recovery is the state at the end of that window,
measured on the free (unpinned) cloth samples:

- **residual penetration**: the fraction of samples still inside the body mesh and the worst
  depth at the last frame (the existing `bodyMeshSurface*` counts, taken at the last frame);
- **residual displacement**: the mean and maximum distance of a cloth particle from its rigid
  skinned position at the last frame (the existing displacement definition, last frame only);
- **time to settle**: the frame at which the per-frame particle displacement falls below a
  threshold and stays there;
- **drape state at rest**: the hem height range and the lap/floor contact fractions.

Some clips already hold still at the end (the seated scenarios hold the last 5 frames), so the
fields can be added to the existing report from data already computed; the bar and the window
length are open questions.

### 3.4 Performance

| quantity | fields | measured today |
| --- | --- | --- |
| solve | `solveMeanMsPerFrame`, `solveMinMsPerFrame`, `solveMaxMsPerFrame`, `solveWarmupMeanMsPerStep`, `solveFrames`, `solveSubsteps`, `solveTotalMs` | mean 33.74-46.80 ms/frame over the eight clips (Editor, 1 worker); player 39.48 ms (walk, frames 1-29), 1.41x the Editor like-for-like |
| measurement pass | - | 812.14 ms/frame: proxy 9.95, body-mesh metric 798.20 (`BakeMesh` 0.16, world transform 0.07, BVH build 30.27, vote + depth 767.18, exact winding 0.63), arm sweep 1.30 |
| phase split | - | pose 0.074 ms, collider sync 0.54 ms, solve 27.66 ms (default workers), measure 812.14 ms, `Camera.Render()` 66.97 ms, full capture path 103.61 ms (llvmpipe, software) |
| frame budget | - | 30 fps = 33.33 ms; the solve alone is 1.01x-1.40x of it; a frame that measured the body-mesh metric took 1,305 ms in the Editor |
| option costs | - | substeps 12 -> 6 roughly halves the solve (about 17-23 ms); self-collision 1.9-2.4x (off); surface collisions ~1.9x broadphase (not measured); a rebuilt 10 mm SDF 206 ms before queries; a bone-local field 3.3 ms per 9,900 queries but rigid |

Two rules the performance note fixes and the framework must keep: the measurement pass is
never counted in the solve and never enabled in a shipped frame; and a budget claim must be a
player measurement, not an Editor one (the player is 1.41x the Editor on the same frames
today, the Burst target being the leading suspect).

### 3.5 Validity, determinism and synchronisation

Existing guards a cell keeps unchanged: `failures` (sequence failures; 0 on the four
scenarios), non-finite samples (0), the gravity free-fall probe (`gravityProbeMps2` 9.8070
m/s2, `gravityProbeDropM` 4.9184 m against `gravityProbeExpectedDropM` 4.9186 m), and the
collider-sync proof (`syncMaxColliderToBoneM` 3.0e-8 m, `syncStaleReads` 0,
`syncMaxObiAabbToBoneM`, `syncMaxPhysicsBoundsToBoneM`). These are the checks that make a
number a measurement rather than a stale read, and a matrix cell needs all of them.

## 4. The reusable physical profile

### 4.1 Three layers, and what belongs to which

| item | per character | per garment | per motion | shared |
| --- | :---: | :---: | :---: | :---: |
| body mesh identity, topology, hash | yes | | | |
| skeleton proportions; hand length and its source | yes | | | |
| collision primitives: bone-local capsules / boxes, radius, thickness, derivation, coverage | yes | | | |
| bone-local field tier (later, if a primitive leaves residual) | yes | | | |
| garment cut and segmentation rule (triangle list / token) | the garment instance belongs to its character | yes | | |
| particle mesh: subdivision, rest edges, particle radius | | yes | | |
| pins: set, target bone, compliance | | yes | | |
| material: stretch, bend, drag, lift, compression, tethers, self-collision, skin | | yes | | |
| solver settings: substeps, iterations, warm-up, damping, gravity | | yes (defaults) | overrides (e.g. contact passes 2 on seated) | backend |
| clip, frames, fps, phases, planted contacts, props | | | yes | |
| per-motion thresholds and which guards apply | | garment bars | yes | default bars |
| settle window | | | yes | |
| metric definitions, report schema, determinism pin | | | | yes |
| baselines and verdicts | | | | per cell |

### 4.2 The character profile

The `character-collision-profile/1` format of the proxy-calibration note is the collision
section, unchanged: primitives in bone-local rest coordinates (glTF right-handed, +Y up, +Z
forward; Unity world = (-x, y, z)), each with a **derivation record** - the evidence the radius
came from - and a coverage summary, plus the validation clip list and its guards. The implemented
schema (T-001287, recorded in
[docs/validation/collision-profile.md](../validation/collision-profile.md)) differs from the
worked example below in details the [reuse audit](reuse-audit.md) lists: the `validation` block
was not implemented, `byRegion` is an array, and the box and convex-hull fields were added. The
wrapper adds what the other layers reference: mesh identity, skeleton proportions, and the
fixture's own profile (height, limbs). A worked entry and the proposed format are in
[collision-proxy-calibration.md](collision-proxy-calibration.md) section 3.3.

```json
{
  "schema": "character-physics-profile/1",
  "character": {
    "fixture": "humanis-default",
    "source": "fixtures/humanis-default/humanis-default.vrm",
    "mesh": { "renderer": "Body", "vertices": 6642, "triangles": 10774,
              "garmentTrianglesRemoved": 220, "weldCellM": 0.0001,
              "sha256": "<rest-pose body mesh hash>" }
  },
  "units": "m",
  "frame": "bone-local rest; glTF right-handed, +Y up, +Z forward",
  "skeleton": {
    "heightM": 1.70343, "hipSeparationM": 0.158,
    "handLengthM": 0.065, "handLengthSource": "middleFingerProximal",
    "humanoidBones": 54
  },
  "collision": {
    "schema": "character-collision-profile/1",
    "primitives": [
      {
        "id": "leftUpperLeg", "kind": "capsule",
        "bone": "leftUpperLeg", "tailBone": "leftLowerLeg",
        "head": [0.0, 0.0, 0.0], "tail": [0.0, -0.359, 0.0],
        "headFraction": 0.12, "radius": 0.092, "thickness": 0.002,
        "derivation": { "dominantVertices": 184,
                        "radialP50": 0.063, "radialP95": 0.084,
                        "worstPosedMax": 0.090,
                        "coverRadius": 0.97, "coverEffective": 0.98,
                        "overCoverMedian": 0.032, "overCoverMax": 0.082 }
      }
    ],
    "coverage": {
      "proxiedVertices": 2869, "insideRadius": 2155, "insideEffective": 2571,
      "byRegion": { "torso": { "vertices": 1573, "insideEffective": 257 } }
    }
  },
  "validation": {
    "clips": ["walk", "pose_puppet", "moving_chair", "parkour",
              "arms_crossing", "hand_on_thigh", "sit_on_floor", "stand_up"],
    "guards": ["bodyMeshSurface*", "meshSurface*", "drapeLapContactFraction",
               "drapeFloorContactFraction", "clothMeshMaxEdgeStretchRatio",
               "solveMeanMsPerFrame", "failures"],
    "pelvisGuard": "a pelvis or torso primitive that drops drapeLapContactFraction or drapeFloorContactFraction below the recorded baseline is rejected"
  }
}
```

A primitive kind the note explicitly reserves for later is the **bone-local field** of the
collision-detection note: 64 per-bone fields at 5 mm, 1.75 M cells, 6.7 MB, built once in
325 ms, 3.3 ms per 9,900 queries. It is the right class only in its simplest form (primitives
on the bone axes) because a per-bone field is rigid, the skin blends up to four bones and the
patches are open at the joints (46.4 % inside the bowl, 29.2 % false negatives). The profile
schema can carry a `kind: "field"` primitive with its grid and the numbers so the tier is
selectable later; nothing selects it now.

### 4.3 The garment profile

The skirt's current values, all from the harness README and the committed reports, are the
worked example: the profile is the data that is hand-set in the rig today.

```json
{
  "schema": "garment-profile/1",
  "garment": {
    "name": "skirt", "class": "skirt", "character": "humanis-default",
    "cut": {
      "rule": "bone-token", "boneToken": "Skirt", "minimumWeight": 0.5,
      "renderer": "Body", "subMesh": 1,
      "sourceVertices": 138, "sourceTriangles": 220,
      "triangleListSha256": "<hash of the selected triangle indices>"
    }
  },
  "particles": {
    "subdivisionOrder": 4, "vertices": 1869, "triangles": 3520,
    "particles": 1848, "restEdgeMinM": 0.0106,
    "restEdgeMedianM": 0.0173, "restEdgeMaxM": 0.026,
    "particleRadiusM": 0.004
  },
  "pins": { "particles": 212, "bone": "hips", "compliance": 2.0,
            "rule": "the skirt vertices that carry skin weight on hips, subdivided" },
  "material": {
    "stretchCompliance": 0.0, "maxCompression": 1.0,
    "bendingCompliance": 0.05, "maxBending": 0.08,
    "drag": 0.05, "lift": 0.05, "selfCollisions": false, "tethers": false,
    "skinRadiusM": 0.50, "skinCompliance": 0.05, "skinBackstopRadiusM": 0.0
  },
  "solver": {
    "substeps": 12, "distanceIterations": 12, "collisionIterations": 6,
    "bendingIterations": 2, "skinIterations": 2, "contactPasses": 1,
    "warmupSteps": 60, "damping": 0.05, "gravityY": -9.81
  },
  "bars": {
    "maxEdgeStretchRatio": 20.0, "maxCapsulePenetrationDepthM": 0.01,
    "meanSolveMsPerFrame": 50.0, "drapeLapContactFractionMin": 0.35,
    "drapeFloorContactFractionMin": 0.57
  }
}
```

The `cut` block is what has to be designed for the other garment classes (section 5). The
`bars` block is the garment's share of the thresholds; the drape fractions are recorded for
`pose_puppet` today and would belong to the motion profile once the motion set has more lying
clips.

### 4.4 The motion profile

The motion profile holds what the clip knows beyond its frame data: phases, planted contacts,
the grounding the clip was authored against, props, per-motion thresholds and the settle
window. The existing scenario clips already carry phases and planted contacts in their
expected data; the profile is the same information in one place, with the bars.

```json
{
  "schema": "motion-profile/1",
  "motion": {
    "name": "sit_on_floor", "class": "seated",
    "source": "tools/visual-clip-generator/scenario-clips/sit_on_floor.json",
    "frames": 61, "fps": 30,
    "phases": [
      { "name": "standing", "first": 0, "last": 2 },
      { "name": "crouch", "first": 14, "last": 14 },
      { "name": "seated", "first": 56, "last": 60 }
    ],
    "plantedContacts": ["leftFoot", "rightFoot"],
    "grounding": "per-character rest-mesh contact proxies",
    "props": [],
    "settle": { "first": 56, "last": 60 },
    "solverOverrides": { "contactPasses": 2 },
    "bars": {
      "armEndSubstepMoveM": 0.004,
      "armEndSubstepOverRestEdgeMin": 1.0,
      "armEndContactRunFramesMin": 0
    }
  }
}
```

### 4.5 Calibrating a new VRM

The procedure is the one the proxy-calibration note specifies and is reproduced here as the
framework step it becomes. It is mesh-driven and copies no number between characters.

1. Load the VRM; read the skeleton and the skinned body mesh; identify the body mesh (the
   largest skinned mesh), drop its garment and hair sub-meshes; record rest positions, skin
   joints and weights, and inverse bind matrices.
2. Partition the vertices by dominant bone; group them into the regions of interest (limb
   bones, finger-proximal, torso chain, pelvis band, feet, rest).
3. Replay the calibration clips (the eight-clip set, 1,255 frames, is the default) with the
   character's skeleton; skin the mesh per frame; measure the radial distance of each bone's
   vertices to its posed bone segment (p50, p95, max and a 0.1-t bin profile). Capsule
   endpoints come from the character's own joints - the hand tail is the middle-finger
   proximal joint when present, otherwise a length measured from the hand mesh (not
   0.30 x forearm, which is 15 mm short on Seed-san).
4. Size the limb primitives: effective radius `r + t` = the worst posed bin maximum plus
   1-2 mm; pick `r` and the thickness `t` together under the chord-sag constraint for the
   cloth edge length (sag under 3 mm at the current fine mesh).
5. Size the pelvis and torso from percentiles, not maxima (pelvis p95 0.101 m against a
   0.164 m maximum; the 0.164 m capsule collapsed the `pose_puppet` drape to 6.31 % / 39.69 %).
   The torso needs 0.11-0.14 m around the spine axis; a circular capsule over-covers the
   narrower direction by 20-30 % and the torso set includes the blouse, so judge with the
   winding, not the vertex count.
6. Check every primitive pair per frame: structural overlaps (shared joint, hip, crotch,
   thighs, shins) versus pose-driven ones; report any new non-structural overlap.
7. Measure coverage at both surfaces (radius and effective), per bone and per region, plus
   over-cover depth and free-space excess.
8. Accept against the clips: body-mesh counts, depths and winding, proxy counts, stretch, the
   drape guard (lap >= 35 %, floor >= 57 % on `pose_puppet`), failures, solve time, and a
   deterministic repeat. The profile is accepted only when it improves the target measure
   without breaking a guard.

Step 8 is the expensive step (it needs Unity and the cloth solve). Steps 1-7 are the offline
part and need no Unity: the calibration note records that they run in a few seconds in a
compiled language. The rest-pose fitter is committed as `tools/collision-profile` (T-001287;
schema and record in
[docs/validation/collision-profile.md](../validation/collision-profile.md)): it reads the GLB
with its own reader (including normalised integer `JOINTS_0`/`WEIGHTS_0` accessors), fits
capsules and boxes from rest-pose dominant-weight vertices and writes
`character-collision-profile/1`. It does not replay the calibration clips (step 3), check
primitive overlaps (step 6) or read inverse bind matrices, and the library's own glTF accessor
reader still accepts `FLOAT` only, so the posed calibration remains a build item.

### 4.6 Pre-import evaluation of a user's VRM

The review asks for a physical compatibility evaluation of a user's VRM before it is accepted.
It has two levels, both built from the same fit.

**Offline structural fit (no Unity, no cloth solve).** Run steps 1-7 on the VRM; write a
compatibility report:

- mesh identity and topology: vertex and triangle counts, welded vertices, components,
  boundary and non-manifold edges (the reference `Body` mesh: 6,642 vertices, 10,774 triangles,
  5,507 welded, 20 components, 222 boundary edges, 40 non-manifold edges);
- the skeleton proportions the profile depends on: bone lengths, hip-joint separation, the
  wrist-to-middle-finger length and whether it came from a bone or a fallback;
- the fitted primitives with their derivation numbers and the coverage by region
  (humanis-default: 75.1 % at radius, 89.6 % at the effective surface; torso 16.3 %);
- the uncovered regions - the list a user can act on;
- the overlap classes the calibration predicts;
- for each garment class, whether its segmentation rule finds the expected triangles (the
  skirt rule finds none on Seed-san or Sakurada_Fumiriya today).

Its verdict is an estimate: "profile fits, coverage x %, regions uncovered: ...". It does not
simulate, so it cannot say a garment survives a motion.

**Reference run (Unity harness).** The cell, or a motion subset against reference garments;
this is the matrix verdict and the only thing that can carry a compatibility claim.

**What "accepted" means** is a policy decision (open question): for example the profile fits
with coverage above a bar on the pelvis and torso, and the reference garments pass a motion
subset. Until that bar exists, the honest pre-import statement is the coverage numbers and the
list of uncovered regions, with a compatibility badge reserved for the reference run.

## 5. Gaps and costs

**Garment segmentation beyond the skirt.** `SkirtLookup` is the only garment selector: bone
names containing `Skirt`, three vertices at >= 0.5 weight. Only humanis-default has
skirt-weighted triangles; the other two visual-check characters report `skirtCloth.enabled
false` with the note `no skirt-weighted triangles on this character`. A shirt, trousers or
coat has no dedicated bone on a VRM humanoid: its triangles live in the body sub-meshes, or
in their own sub-mesh or material, and share the body's bones. The skirt itself is cut from
the `top` sub-mesh (1,902 triangles before the skirt's 220 are removed), so a garment can
share a sub-mesh with the body. A garment declaration needs an authored triangle list or a
rule, a pins rule (the skirt's pins are the 33 vertices weighted on hips), and a provenance
hash - none of which exists. The solver is not the risk here; the triangle classification is.

**Garments across body types.** A garment is a cut of one character's own mesh, skinned to
that character's bones. "5 garments x 5 body types" is therefore 25 cuts unless a garment
becomes a standalone skinned mesh fitted to a body. Which reading the framework takes is an
open question; the phasing assumes cuts per character.

**One character carries cloth data.** The cloth rig runs only on humanis-default; the other
two characters have no skirt-weighted triangles. The offline calibration pass "has been
designed for them but not run" and the record notes their skin structures differ (sequential
skins, a different body mesh name). Five body types need five calibrated profiles and the
body-mesh path working on each. The seven fixtures span 1.42-1.92 m and 21-54 humanoid bones;
none is a heavy or child build.

**The motion set is incomplete and coupled to the character.** Eight clips exist; run, jump,
and a front or side lie do not (parkour includes a vault and a landing; `pose_puppet` lies on
the back). The scenario clips are grounded on humanis-default's measured rest proxies (shoe
sole corners, pelvis underside, thigh and shin radial profiles); the clip generator retargets
a clip per character, but a grounded scenario clip is humanis-default data. A ten-motion set
needs the missing clips authored and a per-character grounding step.

**Recovery has no metric and no hold.** No report field measures the state after the motion;
the longest hold is 5 frames at the end of the seated scenarios. The settle window, the
recovery fields and the bar are all new (section 3.3).

**Bend has no metric.** Stretch is measured; bend is a solver setting only (section 3.2).

**The body-mesh metric costs 0.6-1.2 s/frame.** The vote is 767 ms of the 798 ms metric;
`BakeMesh` is 0.16 ms; the BVH build is 30 ms. There is no switch: the metric is on whenever
the skirt rig runs, and `-vcEvery` skips only render and image measurements. The measured
matrix arithmetic is in section 2.4: 9.8 h of body-mesh metric for one full-fidelity
250-cell pass, 1.0 h if sampled every tenth frame. No cheaper classifier kept the accuracy
in the prototype (exact winding 1,735 ms per 9,900 samples; a rebuilt 10 mm SDF 206 ms before
queries and 43 % bowl inside rate; inclusion field has no internal cells; bone-local fields
are rigid). A sampling protocol is a proposal, not a measurement: the error it introduces
into the worst-depth and >1 cm counts is unknown.

**The performance budget is negative.** Solve mean 33.74-46.80 ms/frame in the Editor and
39.48 ms in the player against a 33.3 ms frame; the measurement pass is 0.6-1.2 s and must
never ship. The framework can only report this honestly; the fix is measured solver work
(substeps 12 -> 6 roughly halves the solve; fewer particles; the player's Burst target is
X64_SSE2 while the host has AVX2). A per-cell performance number must be a player
measurement.

**The posed calibration is not committed.** A rest-pose fitter is committed as
`tools/collision-profile` (T-001287): it reads skin joints and weights with its own GLB reader
and writes the `character-collision-profile/1` collision layer for three fixtures. The
posed-clip sampling (step 3), the overlap check (step 6), inverse bind matrices and the
pre-import report are still open, and the library's own accessor reader (`GltfAccessors`)
supports `FLOAT` accessors only.

**The rig's character constants are hand-set.** Eleven capsule colliders with radii and
thicknesses, the hand-length fallback and the head fraction are constants in the rig. Loading
a profile changes them, and the drape numbers move with them (the 0.164 m pelvis capsule is
the recorded failure), so switching the rig to a profile is a validation round in itself and
the existing eight-clip baselines are its comparison.

**There is no matrix layer and the reports are large.** One committed sequence report is 56
to 636 KB (261,659 bytes mean over the seven committed); 250 cells are about 62 MiB of
baselines. The harness is invoked one clip at a time by `-executeMethod`; there is no manifest,
combination runner, verdict summariser, naming scheme or baseline policy.

**Layering and more than one garment at once.** One cloth rig runs at a time; self-collision
is off (1.9-2.4x the solve) and surface collisions are unmeasured. A shirt under a coat would
need garment-garment collision, which does not exist. Out of scope for the first phases.

**Determinism is pinned, not universal.** The reference runs use `-job-worker-count 1`;
default-worker numbers differ from pinned ones (27.66 vs 35.8 ms/frame on the walk clip). One
recorded rerun differed by 6 samples out of 1,850 and 0.02 percentage points of lap contact
and did not reproduce. The matrix must pin workers and carry a repeat cell.

## 6. Phased plan

The order is: profiles first (they are what every later phase references), then body types
and the matrix core, then the garment and motion catalogue, then the frame budget. Each phase
is a set of validation rounds against the existing bars; nothing in the list is production
code yet.

**Phase 1 - the profile spine, one character.**

- Commit the offline profile fit as a tool, and the `character-physics-profile/1` for
  humanis-default. The rest-pose fitter and `character-collision-profile/1` are committed
  (T-001287) for three fixtures; the posed calibration, the wrapper and the humanis-default
  physics profile remain. Regression check: it reproduces the record's fit numbers (11 capsules,
  75.1 % proxy coverage, pelvis p95 0.101 m, torso 16.3 %, the capsule-capsule intersections on
  the recorded frames).
- Load the profile in the skirt rig instead of the hand-set constants; re-run the eight clips
  and record the before/after against the existing baselines (the profile values are the same
  ones, so the re-run is a regression, not a change).
- Write the garment profile for the skirt (no behaviour change), then add one non-skirt
  garment - a shirt or a long coat - with its cut rule, pin rule and material, measured on the
  eight clips.
- Add the settle window to the seated/standing clips and the recovery fields to the report;
  state the bar or mark it reported-only.
- Add the suite manifest and the cell runner for 1 character x 2 garments x 8 clips.
- Exit: one manifest drives the runs; every cell writes the same report schema with a verdict;
  a repeated cell reproduces; all existing bars hold.

**Phase 2 - body types, the matrix core and the pre-import report.**

- Calibrate three visual-check characters and two more fixtures (humanis-wick, Sendagaya_Shino)
  to reach five body types; validate each profile on the eight clips (coarse first).
- Make the scenario grounding per character and confirm the clips apply on each body type.
- Build the pre-import CLI on the Phase 1 tool: `physics-evaluate <vrm>` writes the offline
  compatibility report of section 4.6. It needs no Unity and no cloth solve.
- Add the matrix runner and summary, with a coarse body-mesh sampling protocol.
- Exit: 5 body types x the two existing garments x 8 clips; a pre-import report for each of
  the seven fixtures; the matrix summary committed.

**Phase 3 - the garment and motion catalogue.**

- Five garment classes (5 garment instances per character, 25 cuts) with garment profiles.
- Ten motions, adding at least run, jump, front or side lie and a settle/recover clip, each
  with a motion profile.
- The full 5 x 5 x 10 matrix at coarse fidelity, plus full-fidelity confirmation on a subset.
- Exit: one committed matrix summary with the wall time and storage measured; the sampling
  protocol's error on the full-fidelity subset reported.

**Phase 4 - the frame budget.**

- Player benchmark per cell (solve, render, total, backend, Burst target).
- The substeps 12 -> 6 experiment (or a particle-count reduction) validated on the eight clips
  and re-baselined.
- Exit: a player total frame <= 33.3 ms on the target hardware, or a documented supported frame
  rate that the framework reports as the product number.

## 7. Acceptance criteria

- **A cell** passes when every bar its profiles and motion apply holds, and its report carries
  the same schema and verdict shape as every other cell. The existing scenario bars are the
  starting set; the body-mesh numbers are compared with the baseline and gate a profile change
  only once a bar is stated.
- **A profile change** is accepted only when it improves the target measure without breaking a
  guard: `bodyMeshSurface*`, `meshSurface*`, `drapeLapContactFraction`,
  `drapeFloorContactFraction`, `clothMeshMaxEdgeStretchRatio`, `solveMeanMsPerFrame`,
  `failures`, a deterministic repeat.
- **A calibration** is accepted when the committed tool reproduces the reference numbers on
  humanis-default and produces a profile that passes the eight clips on the new character.
- **The matrix** is accepted when a suite run is reproducible cell by cell with workers pinned,
  the summary names the worst metric per family per cell, and the run wall time and report
  size are recorded next to the pass count.
- **The pre-import report** is accepted when it runs with no Unity, completes in seconds, names
  the uncovered regions and every number it claims, and never prints a compatibility badge
  without the reference run.
- **A performance claim** is accepted only from a player measurement with solve, render and
  total reported separately and the graphics device, scripting backend and Burst target named.

## 8. Open questions

- What defines the five body types: the fixture selection above, or new characters (a heavy
  and a child build are still missing)?
- Which is a garment: a per-character cut of the body mesh (25 cuts for 5 x 5), or a
  standalone skinned mesh that fits any body?
- What is the bar for the actual body-mesh penetration, and on which samples (all samples, or
  the free ones only; pinned waistband excluded)?
- What defines recovery: window length, which of the four measures, and the bar?
- Which bend measure, and per which garment class?
- What is the sampling protocol for the body-mesh metric (every Nth frame, candidate frames,
  or the worst frames only), and what error does it introduce?
- Should the matrix be exhaustive (250 cells) or a covering array?
- How many cells can a nightly run afford, and for how long are the baselines kept?
- Does a garment test include the open-top bowl (the blouse) as "inside the body", or per
  class?
- Where do profiles live (next to fixtures, next to garments, one `profiles/` tree), who owns
  them, and how are schema changes migrated?
- Is the target 30 fps for cloth at all, on which hardware, Mono or IL2CPP, and which Burst
  target?

## 9. Limits of this note

- It is a proposal: no code was changed by this note and the proposed `character-physics-profile/1`,
  `garment-profile/1` and `motion-profile/1` schemas are not implemented; the collision layer
  `character-collision-profile/1` it builds on is implemented (T-001287). Every existing number
  is quoted from the four research notes, the validation record or the committed reports.
- The cost arithmetic (section 2.4) uses the measured per-frame wall times and the eight-clip
  average; a different motion set or a different worker count moves it. The 0.9 s/frame
  body-mesh mean sits inside the measured 0.6-1.2 s range and is not itself a measurement.
- The calibration step counts and the offline run time ("a few seconds") come from the
  proxy-calibration note's prototype; the committed rest-pose fitter runs in seconds on the
  three fixtures, while the posed calibration has not been re-timed.
- The five body types and ten motions are examples; the gaps they expose hold for any set of
  that size.
- The garment-body coupling (25 cuts versus standalone garments) is unresolved and changes the
  size of Phase 3 by a factor of up to five.

## Sources

- [Obi 7.2 collision architecture](obi-collision-architecture.md) (T-001278).
- [Skinned-mesh collision detection](skinned-mesh-collision-detection.md) (T-001279).
- [Collision proxy calibration](collision-proxy-calibration.md) (T-001280).
- [Performance evaluation](performance-evaluation.md) (T-001281).
- [Character collision profile](../validation/collision-profile.md) (T-001287), the committed
  `fixtures/<character>/<character>.collision-profile.json` files and the fitting report.
- [Reuse audit](reuse-audit.md) (T-001291).
- [Unity visual validation](../validation/unity-visual.md) and the committed
  `docs/validation/unity-visual/*.sequence-report.json`.
- `tools/unity-visual-check/README.md` (the skirt cloth rig, its settings and report fields);
  `tools/visual-clip-generator/README.md`; `fixtures/README.md`.
