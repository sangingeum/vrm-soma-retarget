# Rig reuse audit: Unity/Obi skirt cloth rig, generalizable physics core vs test-rig code

This note classifies the Unity/Obi rig code under `tools/unity-visual-check/Assets/` into what
is generalizable physics-and-measurement logic and what is specific to the current test rig,
and proposes the boundary between an engine-independent physics core and a per-engine adapter.
It is a read-only audit: no code, fixture or configuration changed. Every line range is by
inspection of the committed source.

It complements, and does not repeat,
[docs/research/reuse-audit.md](reuse-audit.md) (the engine-independent .NET
mesh-analysis and collision-profile stack; that note already classifies the Unity profile
loader as an engine-bound mirror) and
[docs/research/character-physics-validation-framework.md](character-physics-validation-framework.md)
(the three-layer profile and shared measurement contract this boundary feeds into).

## Answer

- **The test-rig code is 17,843 lines in the visual-check project** (13 editor files, 7,885
  lines; `Assets/ObiSmoke/Editor/ObiSkirtClothRig.cs`, 9,438 lines; `ObiSkirtSmoke.cs`, 520
  lines). The Obi rig alone is 52.9 % of it.
- **The generalizable part is the measurement and geometry, not the simulation plumbing.**
  Four things would move behind an engine-neutral interface with little change in substance:
  the surface-sample penetration metric, the 24-direction body-mesh inside test (BVH, ray
  crossings, winding, nearest distance), the humanoid-bone capsule builder and profile
  collider resolution, and the per-frame checks (stretch, fast-hand tunnelling sweep,
  particle clearance, drape, collider synchronisation proof, solve cost). All of them are
  already free of Obi types; the only engine type they touch is `UnityEngine.Vector3` /
  `Mesh` / `Transform` in loops that are pure array math.
- **What stays test-rig** is equally clear: the Obi solver construction and drive loop, the
  Unity physics sync (`Physics.SyncTransforms`, `ObiColliderWorld`), mesh write-back and
  capture, the material/shader look, clip names and frame windows, per-character radii and
  tuned constants, the 37 `-vc` option flags parsed in `VisualCheckSequence.cs`, and the
  report schema. The skirt-cloth report class alone carries **315 public fields**.
- **The boundary is not the existing factory seam.** `ISkirtClothRig` + `SkirtCloth.Factory`
  (`VisualCheckSkirtCloth.cs` 48-85, 176) already separates the local Obi rig from the
  sequence renderer, but it is Unity-shaped end to end (`Vrm10Instance`,
  `SkinnedMeshRenderer`, `ClothObstacle` with a `BoxCollider`, a report object out). The
  boundary proposed in section 5 puts the data contracts and metric services in one
  engine-neutral library and leaves a thin host adapter to create colliders, sync physics,
  step a solver and hand back arrays.

## 1. Inventory and verdict per file

| File (under `tools/unity-visual-check/Assets/`) | Lines | Role | Verdict |
| --- | ---: | --- | --- |
| `ObiSmoke/Editor/ObiSkirtClothRig.cs` | 9,438 | Local Obi 7.2 skirt cloth rig, collider builder, all cloth metrics, reports (`#if OBI_PRESENT`) | **Mixed** - the metric cores and builders generalise (section 2); solver wiring, reports and option overrides do not |
| `Editor/VisualCheckSkirtCloth.cs` | 1,082 | `ClothObstacle`, `ISkirtClothRig` seam, debug frame, 19 static option fields, `SequenceSkirtClothReport` and diagnostics report classes | **Test-rig** (seam and report schema); `ClothObstacle`'s shape is a candidate core input |
| `Editor/VisualCheckSequence.cs` | 1,895 | Sequence renderer, 37 `-vc` option flags, clip loop, render/look/capture checks, sequence report | **Test-rig** |
| `Editor/VisualCheckCollisionProfile.cs` | 301 | Unity DTO mirror of `character-collision-profile/1`, coordinate conversion, signed distance | **Adapter**; duplicates the library (see [reuse-audit](reuse-audit.md) section 3) |
| `Editor/VisualCheckClothDebug.cs` | 767 | Debug overlay drawing on rendered pixels | **Test-rig** |
| `Editor/VisualCheckHarness.cs` | 864 | Retarget validation harness: joint / pose / foot-contact / lowest-vertex checks | **Test-rig**; `ApplyFrame` and `BuildWorldMesh` are Unity adapter helpers |
| `Editor/VisualCheckData.cs` | 490 | Expected clip data, private `.vrma` reader, glTF-to-Unity mirroring | **Test-rig** harness data |
| `Editor/VisualCheckSkirt.cs` | 446 | Skirt lookup (`Skirt` bone token, >= 0.5 weight), skirt mesh cut | **Mixed** - selection rule is garment config, mesh cut is generalizable |
| `Editor/VisualCheckSpringBones.cs` | 438 | Steps the VRM 1.0 spring-bone runtime as the cloth-off comparison | **Test-rig** (engine-specific comparison arm) |
| `Editor/VisualCheckMToonLook.cs` | 518 | MToon look tuning for the demo sequence | **Test-rig** (render pipeline/look) |
| `Editor/VisualCheckShaderVariants.cs` | 458 | Shader variant conversions for the shader comparison | **Test-rig** (render pipeline/look) |
| `Editor/VisualCheckStage.cs` | 283 | In-memory camera, lights, floor plane, floor collision box | **Test-rig** |
| `Editor/VisualCheckProps.cs` | 209 | Prop spec loader and prop box builder (also cloth obstacle source) | **Test-rig** harness |
| `Editor/VisualCheckReport.cs` | 134 | Harness report DTOs | **Test-rig** |
| `ObiSmoke/Editor/ObiSkirtSmoke.cs` | 520 | Stand-alone Obi smoke scene | **Test-rig** |

One correction to the file list in the brief: the editor-named files live under
`Assets/Editor/`, not `Assets/`; the two Obi files are under `Assets/ObiSmoke/Editor/`.

Two further measured sizes: `SequenceSkirtClothReport`
(`VisualCheckSkirtCloth.cs` 305-690) has **315 public fields**; `SkirtClothDebugFrame` (94-141)
has **38**; `SkirtCloth` exposes **19 static option fields** plus the factory delegate (158-292, set from the `-vc` flags).

## 2. `ObiSkirtClothRig.cs` block classification

Line ranges are in `tools/unity-visual-check/Assets/ObiSmoke/Editor/ObiSkirtClothRig.cs`.
Verdict: **G** generalizable in substance, **T** test-rig-specific, **M** mixed.

| Lines | Block | Verdict | Note |
| --- | --- | :---: | --- |
| 1-32 | `#if OBI_PRESENT` guard, `[InitializeOnLoad]` factory registration | T | Obi presence and registration |
| 34-163 | Class doc comment | T | Describes the current rig and its tuned numbers; not a contract |
| 166-341 | Constants: solver, material, measurement, capsule radii, sweep knobs | M | Solver/material defaults are a `SolverConfig` candidate; the 0.095/0.092/0.05/0.045/0.032/0.039 m radii, 0.30 hand fallback, 0.25 m lying height, 0.06 m sweep band and 1 cm bands are character/test values |
| 343-430 | `BodyCollider`, `ProfileCollider`, `HandProbe`, `ObstacleCollider`, `GravityProbeResult` | M | Data shapes; the Unity/Obi handles inside them are adapter state |
| 432-1137 | Fields: particle/pin arrays, per-metric accumulators, debug and diagnostics state | M | Bookkeeping is tied to report fields; particle/pin arrays and accumulators are the state a core metric object would own |
| 1139-1627 | Constructor: solver and cloth creation, subdivision, pins, colliders, obstacles | M | Solver/cloth/blueprint setup is adapter; subdivision, pin-set derivation, collider construction are generalizable in substance |
| 1630-1794 | `Create` factory, pin collision-filter helpers, torso collider helpers | T | Obi/Unity wiring and report text |
| 1796-2145 | Profile adapter: bone resolve, coverage, base overlap, profile collider creation and update, signed distance | M | Bone-key resolution, rest coverage, capsule/box signed distance generalise; Unity `GameObject`/`BoxCollider`/`ObiCollider` construction is adapter. Mirrors `VisualCheckCollisionProfile.cs` (already audited in mesh/profile reuse audit) |
| 2147-2208 | Base capsule builder (`AddCollider`, `AddHandCollider`, hand fallback length) | G | Humanoid-bone capsule construction with head fraction, tail direction and hand fallback; the fallback fraction belongs in config |
| 2208-2629 | Joint, palm, pelvis proxies; mesh-measured proxy radius; hand probes | G | Span fractions (0.15), pelvis band (0.5), crotch fraction (0.14) are config values; the measurement is rest-mesh + bone-length math |
| 2631-2725 | Obstacle mirror and activation (`AddObstacle`, `UpdateObstacles`, `SignedDistanceToBox`) | M | Box mirroring is adapter; obstacle window and point-box signed distance are generalizable |
| 2726-2840 | Gravity free-fall probe | G | Solver sanity probe; needs only a tiny solver host (`StartSimulation`/`CompleteSimulation` equivalent) |
| 2840-2891 | Rigid skinned reference | G | Target particle position from bone deform; pure transform math |
| 2891-3004 | `UpdateColliders`, `ResolveColliderEndpoints` | M | Endpoint resolution is generalizable; the `Physics.SyncTransforms()` + Obi world update order is the host adapter job (the order itself is the reusable contract) |
| 3016-3199 | `MeasureColliderSync` | G | Sync proof: re-reads three host copies against the bone centre and flags stale reads; only the read-back values are host input |
| 3201-3263 | Particle initialisation and warm-up | M | Warm-up policy (settle at clip frame 0, zero velocities) is reusable; solver calls are adapter |
| 3265-3307 | Clearance log line | M | Clearance arithmetic generalizes; text output is test-rig |
| 3309-3372 | `Step` and `RecordSolveTime` | M | `Step` is the adapter loop; the cost recorder (min/mean/max, warm-up cost) generalizes |
| 3373-3721 | `Measure`: particle-capsule overlap, clearance, prop/floor overlap, non-finite guard, lying-frame drape | G | Metric arithmetic generalizes; lying rule (hips and chest < 0.25 m) and per-limb names are config/test values |
| 3723-3846 | `MeasureArmSweep`, `SegmentCrossesTriangle` | G | Fast-hand tunnelling sweep: swept capsule axis quad against cloth edges; pure geometry |
| 3846-3921 | Waistband pin batch, mean inverse mass | M | Pin-set and compliance policy is garment config; Obi pin batch creation is adapter |
| 3921-4259 | Limb mesh extents, dominant-weight partition, proxy sizing, lattice helpers | G | Rest-pose mesh measurement; bone/tail rules are config |
| 4259-4494 | `SubdivideSkirtMesh` | G | Barycentric subdivision with skin-weight blend and pin/ring vertex flags; no solver dependency at all |
| 4494-4745 | Surface sample lattice, skirt deformation, stretch records | G | 8-subdivision lattice (45 points per source triangle, 9,900 samples on the 220-triangle skirt), barycentric evaluation, edge stretch |
| 4745-5404 | `MeasureMeshSurface` | G | Point-vs-capsule/box overlap, per-limb arm-end counts, squeeze gap, stretch counters, free/pinned split |
| 5404-5748 | Humanoid region diagnostics, penetration skinning, `InitialiseBodyMesh`, material-name layer split | G | Region classification by humanoid bone, two-layer triangle partition, body BVH input setup; the material-token rule (`SKIN`/`CLOTH`) is config |
| 5748-6327 | Body topology, BVH build, 24-direction algebraic crossing vote, winding, nearest distance | G | Pure triangle geometry; the 24-ray test (false positives 0.018 %, false negatives 5.2 % per the skinned-mesh note) is the reusable inside test |
| 6327-6795 | `MeasureBodyMesh` | G | Two-layer body-mesh penetration metric (whole / skin / clothing votes, depth, worst sample, winding cross-check) |
| 6795-7165 | Skin penetration records, capsule pairs, vertex influence, adjacent proxy gaps, proxy coverage | G | Diagnostic geometry: segment-segment gaps, influence weights, coverage counts |
| 7165-7456 | Text formatters (`ProxyRadiiText`, `ArmLimbStatsText`, ...) | T | Report string formatting |
| 7456-7566 | `WriteSkirtVertices` | T | Unity mesh write-back (vertices, normals, UVs, tangents, sub-mesh triangles) |
| 7568-7797 | Offer/capture/build debug frame, boundary segments | M | Frame data generalizes; the snapshot from Unity state is adapter |
| 7797-8251 | Penetration CSV writer and diagnostics report | T | Report/CSV schema |
| 8251-8313 | `BuildProfileReport` | T | Report schema |
| 8313-9250 | `ToReport` | T | 315-field report assembly; every field name is test-rig |
| 9250-9368 | Per-frame row builders, collider/obstacle name text, percentile | T | Report text |
| 9368-9438 | `Dispose` | T | Destroys Unity/Obi objects |

Rough share: the **G** rows total about 4,560 lines, the **M** rows about 2,490 lines, and the
**T** rows about 2,380 lines (report schema, text, registration and document comment).

## 3. Committed editor files: what is check vs. rig

| File | Generalizable part | Test-rig part |
| --- | --- | --- |
| `VisualCheckSequence.cs` | None beyond the per-frame order it implies (pose -> colliders -> sync -> step -> measure -> bake -> render) | Option parsing (97-600), clip/character loop (855-1630), look and lighting (49-81), frame-pixel and props checks (1253-1452), `SequenceReport` / `SequenceCharacterReport` schema (1746-1895) |
| `VisualCheckSkirtCloth.cs` | `ClothObstacle` window shape (14-35); the debug frame fields are a sensible debug contract (94-141) | `ISkirtClothRig` (48-85) and `SkirtCloth.Factory` (176) are a Unity seam; 19 static option fields (186-291); all report classes (305-1082) |
| `VisualCheckCollisionProfile.cs` | Coordinate conversion and signed distance (198-285) duplicate the library | DTO mirror (11-97), `TryBone` humanoid mapping, `SupportedKinds = capsule, box` |
| `VisualCheckSkirt.cs` | Skirt mesh cut (`BuildSkirtMesh`, 262-316) | Bone token `Skirt` and 0.5 weight threshold (31-32), the lookup's report fields |
| `VisualCheckClothDebug.cs` | Nothing (drawing only) | All: colours, labels, camera projection, pixel drawing |
| `VisualCheckSpringBones.cs` | Nothing | Everything (engine-specific comparison) |
| `VisualCheckHarness.cs` | Nothing directly (it validates retargeting, not cloth) | Joint/pose/foot-contact checks and tolerances (28-31) |
| `VisualCheckData.cs`, `VisualCheckProps.cs`, `VisualCheckStage.cs`, `VisualCheckReport.cs`, `VisualCheckMToonLook.cs`, `VisualCheckShaderVariants.cs`, `ObiSkirtSmoke.cs` | Nothing | All (data loading, props, stage, look, capture) |

## 4. What generalizes first (ordered by reuse value per effort)

1. **Surface-sample metric and collision math** (`SubdivideSkirtMesh` 4259-4494,
   `BuildSurfaceSamples` 4494-4672, `UpdateSkirtDeformation` 4672-4705, the sample loop of
   `MeasureMeshSurface` 4745-5404, `SegmentCrossesTriangle` 3815-3846,
   `SignedDistanceToBox`/`SegmentSegmentDistance`/`DistanceToSegment`). It depends only on
   vertex/triangle arrays and point/segment/box primitives; it also serves an offline
   evaluator (mesh/profile reuse audit item 5).
2. **Body-mesh inside test** (5600-6327, plus `MeasureBodyMesh` 6327-6795): BVH build,
   24-ray algebraic crossing vote with per-layer split, winding cross-check, nearest
   triangle. No Obi or Unity scene state enters.
3. **Collider builder and profile resolution** (2147-2629, 3921-4259, 1796-2145): rest-pose
   capsule/joint/palm/pelvis sizing from the mesh and bone lengths, and resolving bone-local
   primitives (`character-collision-profile/1`) to world collider frames. Needs a pose input
   contract only.
4. **Checks that are pure bookkeeping around the solver** (3016-3199 sync proof, 3356-3371
   solve cost, 3201-3263 warm-up policy, 2726-2840 gravity probe, 3733-3846 tunnelling
   sweep, 3373-3721 clearance/drape/non-finite).
5. **`SolverConfig` as data** (the solver/material constants 166-341 plus the per-option
   overrides in `SkirtCloth` 186-291): the values are garment/motion profile fields in the
   framework's section 4.1, not code.

**What stays test-rig even after the core exists:** the Obi solver and blueprint construction
(1139-1627), the `Step` drive loop and contact-pass split (3310-3353), `UpdateColliders` and
`Physics.SyncTransforms`/`ObiColliderWorld` (2891-2956), `WriteSkirtVertices` (7456-7566),
rendering, capture, look and shaders, the debug overlay, clip names and frame windows, the
per-character capsule radii and hand fallback, `SKIN`/`CLOTH`/`Skirt` material and bone
tokens, the `-vc` option switches, and the whole report schema (`ToReport` 8313-9250, CSV
7797-7853).

## 5. Proposed boundary: engine-independent core vs host adapter

### 5.1 Core data contracts (design level, no engine types)

Plain value types and arrays only (`System.Numerics.Vector3` / `Quaternion` in the existing
`VrmSomaRetarget` library style; the frame is the caller's and handedness conversion stays in
the adapter). No behaviour is implemented by this note.

| Contract | Carries |
| --- | --- |
| `ColliderSpec` | Per character: id, region, kind (capsule / box), bone key, bone-local rest geometry (head/tail/radius, or centre/rotation/half-extents), thickness, source (profile or builder). Same content as `character-collision-profile/1` primitives |
| `ColliderFrame` | Per frame: id, region, kind, world endpoints or world box pose, radius/half-extents, thickness, pinned-contact filter flag |
| `ObstacleFrame` | Per frame: name, world box (centre, rotation, half-extents), active flag (window resolved by the caller) |
| `PoseFrame` | Humanoid key -> world position/rotation (and rest lengths where the builder needs them) |
| `ParticleFrame` | Count, positions, velocities (optional), pinned flags, particle radius |
| `GarmentFrame` | Rest and deformed world positions, triangles, pin-set ids; reference to a `SampleSet` |
| `BodyMeshFrame` | World positions, triangles, per-triangle layer (skin / clothing / other), layer boundary edges |
| `SolverConfig` | Step seconds, substeps, contact passes, per-constraint iterations, gravity, damping, skin radius/compliance/backstop, particle radius, collider thickness, warm-up steps, contact margin, max depenetration, self-collision flag |
| `MetricConfig` | Depth bands, stretch ratios (1.5 / 2), arm-end move bound, solve-cost bar, arm contact band, lying height, arm limb names, region names |
| `ClipMetrics` / `FrameMetrics` | Named measured values (overlaps, worst depth, stretch, gaps, counts, timings) independent of report field names |
| `Verdict` | Failures: metric name, threshold, measured value, frame |

### 5.2 Interfaces the core provides (engine-independent code)

| Interface / service | Operations (design level) | Comes from today |
| --- | --- | --- |
| `ISurfaceSampler` | `SampleSet Build(GarmentMesh rest, int subdivisions, PinMask pins)`; `Vector3[] Evaluate(SampleSet, Vector3[] deformedVertices)` | `BuildSurfaceSamples`, `UpdateSkirtDeformation`, lattice helpers |
| `ICollisionQuery` | `float SignedDistance(ColliderFrame, Vector3 p, bool effective)`, `int Nearest(Vector3 p, ColliderFrame[] set)` | `ProfileSignedDistance`, `BoxSignedDistanceLocal`, `SignedDistanceToBox`, `NearestCollider` |
| `IBodyInsideTester` | `void Build(BodyMeshFrame rest)`; `LayerVotes Classify(Vector3 p)` (whole/skin/clothing); `float NearestDistance(Vector3 p, out int triangle)`; `float Winding(Vector3 p)` | body BVH, 24-ray vote, winding, nearest-triangle code (5748-6327) |
| `ITunnelTest` | `int Sweep(ColliderFrame prev, ColliderFrame current, Vector3[] deformed, int[] triangles, float nearBand)` | `MeasureArmSweep`, `SegmentCrossesTriangle` |
| `IFrameMetrics` | `FrameMetrics Measure(FrameInputs)` where `FrameInputs` = pose, colliders, obstacles, particles, garment, body mesh | `Measure`, `MeasureMeshSurface` (sample part), `MeasureBodyMesh`, `MeasureAdjacentProxyGaps` |
| `ISyncVerifier` | `SyncProof Verify(ColliderFrame[] expected, HostReadback[] readback, int frame)` | `MeasureColliderSync` |
| `ISolveCostRecorder` | `Add(double ms)`; warm-up cost; summary (min/mean/max/count) | `RecordSolveTime` |
| `IColliderBuilder` | `ColliderSpec[] BuildFromRest(PoseFrame rest, BodyMesh rest, ColliderBuildConfig)`; `ColliderFrame[] Resolve(ColliderSpec[], PoseFrame)` | base capsule builder, joint/palm/pelvis proxies, limb extents, profile resolution |
| `IVerdictEvaluator` | `Verdict Evaluate(ClipMetrics, MetricConfig)` | thresholds currently scattered in `VisualCheckSequence` and report notes |

### 5.3 Interfaces the host adapter implements

| Interface | Operations (design level) | Today's implementation |
| --- | --- | --- |
| `IPoseSource` | `PoseFrame CurrentPose { get; }`; `BodyMeshFrame CurrentBody { get; }` (baked world triangles with layer tags) | `Harness.ApplyFrame`, `Harness.BuildWorldMesh`, `InitialiseBodyMesh`, `MeasureBodyMesh` bake step |
| `IColliderWorld` | `void Create(ColliderSpec[])`; `void Apply(ColliderFrame[])`; `void Sync()` (physics + solver world); `HostReadback[] ReadBack()` | `AddCollider`, `UpdateColliders`, `Physics.SyncTransforms`, `ObiColliderWorld.UpdateWorld`, `ObiCollider`/`CapsuleCollider` objects |
| `IClothSolverHost` | `void Build(GarmentMesh rest, PinSet pins, SolverConfig)`; `void Initialise(ParticleFrame)`; `SolveResult Step(SolverConfig, int contactPasses)` (ms, contact count); `ParticleFrame Snapshot()` | Obi `ObiSolver` / `ObiSkinnedCloth` constructor block and `Step` / `WarmUp` |
| `IGarmentBinding` | `GarmentFrame Frame { get; }` (deformed vertices); `void WriteBack(renderMesh)`; rest mesh + skin weights + pin selection | `SkirtLookup.BuildSkirtMesh`, `SubdivideSkirtMesh`, `ComputeSourceWaistband`, `WriteSkirtVertices` |
| `IObstacleSource` | `ObstacleFrame[] ActiveAt(int frame)` | `ClothObstacles`, `UpdateObstacles`, prop boxes, floor box |
| `IMetricsSink` | Receives `FrameMetrics` / `ClipMetrics`; owns report field names, JSON, CSV, text | `ToReport`, `BuildPenetrationDiagnosticsReport`, `BuildProfileReport`, `WritePenetrationSampleCsv`, text helpers |

### 5.4 The per-frame order the core assumes

1. The host applies the clip pose to the skeleton; `IPoseSource` exposes `PoseFrame`.
2. `IColliderBuilder.Resolve` (or the loaded profile) yields `ColliderFrame[]`; the adapter
   applies them and calls `IColliderWorld.Sync()`.
3. `ISyncVerifier` checks the adapter's read-back copies against this frame's bone pose.
4. `IClothSolverHost.Step` advances the cloth; core records the cost and takes a
   `ParticleFrame`.
5. `IFrameMetrics.Measure` updates the surface sampler, the body-inside tester, stretch,
   tunnelling, clearance, drape and overlap counters.
6. At clip end `IVerdictEvaluator` turns `ClipMetrics` and `MetricConfig` into a verdict.

This is the order the rig already executes and documents (`SyncOrderText`, line 251); the
proposal only makes it an interface instead of a comment.

### 5.5 Where today's code lands

| Today | After |
| --- | --- |
| Section 2 **G** blocks (about 4,560 lines) | Core library (engine-neutral; section 5.2 services) |
| Section 2 **M** blocks | Split: measurement half in the core, Unity/Obi half in the adapter |
| Section 2 **T** blocks (about 2,380 lines), `VisualCheckSkirtCloth.cs` report classes, `VisualCheckSequence.cs`, `VisualCheckClothDebug.cs`, look/shader/stage/props/data files | Stay in the Unity test project |
| `VisualCheckCollisionProfile.cs` | Stays the reference adapter for the profile; duplicated DTOs/geometry replaced by the core contracts (mesh/profile reuse audit item 7) |

## 6. Relation to the framework note

The contracts in 5.1 map onto the framework's section 4.1 layers: `ColliderSpec` and the
mesh/skeleton identity are the character layer; `GarmentFrame`, the pin set and the garment
part of `SolverConfig` are the garment layer; the remaining `SolverConfig` overrides,
`MetricConfig` and `PoseFrame` per clip are the motion layer; `ClipMetrics`, `FrameMetrics`
and `Verdict` are the shared measurement contract. This note does not assign fields (the
framework note does) and does not re-audit the profile schema (the reuse audit does).

## 7. Checks and limits

- **Read-only.** No source, fixture or configuration file changed; the only repository change
  is this note.
- **Line counts measured** with `wc -l` over the C# files (17,843 lines under
  `tools/unity-visual-check/Assets`); field, constant and option counts with `rg` counts on
  the committed files. Line ranges are current at commit `9dd4f59c`.
- **Plain English, repo-neutral.** No local paths, agent names or internal project names.
- **No Unity run.** The classification is by inspection of the committed source; the Obi rig
  compiles only with `OBI_PRESENT` and a local licensed Obi install, so it is not built in
  this repository's normal checks. No claim about runtime behaviour is made here beyond what
  the source states.
- **Limits.** The block verdicts are a judgement about where code would belong, not a
  refactoring plan; the M rows are bounded only to the work their block needs. The core
  library's target framework, project layout and the relation to the existing
  `VrmSomaRetarget.Collision` types are left to the implementation round.
