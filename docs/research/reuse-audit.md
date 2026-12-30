# Reuse audit: mesh-analysis and collision-profile stack

This note inventories the mesh-analysis and collision-profile stack and asks what in it is
reusable as the core of a character-physics toolchain for a host engine's character import
pipeline. It is a read-only audit: no code, fixture or configuration changed. Every dependency
claim below is by inspection of the source; the build and run checks are at the end.

The stack is the four files in `src/VrmSomaRetarget/Collision/`, the two-layer accounting helper
`src/VrmSomaRetarget/Validation/BodyMeshLayerAccounting.cs`, the console generator
`tools/collision-profile/` (`Program.cs`, `VrmReader.cs`, `CollisionProfileTool.csproj`), and
the mesh helpers those files contain. The host-side Unity loader and the local Obi adapter are
listed separately because they are consumers, not part of the reusable core.

## Answer

- **The engine-independent core is 896 lines of pure .NET.** The four `Collision` files and
  `BodyMeshLayerAccounting.cs` use only `System.Numerics` and `System.Text.Json` (one file has
  no `using` directives at all) and reference no Unity, UnityEditor or Obi type. They contain
  the reusable mathematics: the `character-collision-profile/1` model and validation, closed
  primitive signed distances, capsule / oriented-box / convex-hull fitting, coverage and
  derivation records, the glTF-to-Unity convention helper, and the two-layer accounting
  identity. The library targets `netstandard2.1` and `net10.0`.
- **The generator is engine-independent but character-shaped.** `tools/collision-profile`
  (1,171 lines including the project file) has no Unity/UnityEditor/Obi dependency and
  regenerates all three committed profiles byte for byte. Its bone names, region list, head
  fractions, material and skirt tokens, body-mesh selection, fixture paths, thresholds and
  hand-length fallback are hard-coded, and it carries a private GLB reader instead of sharing
  the library's glTF reader.
- **Host integration is engine-bound and mirrored.** The Unity loader
  (`tools/unity-visual-check/Assets/Editor/VisualCheckCollisionProfile.cs`, 301 lines) repeats
  the schema DTOs and geometry with `UnityEngine`, `UniHumanoid` and `UniVRM10` types and
  supports only capsules and boxes; the Obi adapter is compiled only under `OBI_PRESENT`.
- **Against the review's ten metadata fields, `character-collision-profile/1` is 2 present,
  3 partial, 5 missing** (section 5): present - collider bone-local transform, collider fitting
  error; partial - source mesh hash + version, skeleton/bone mapping, skin coverage; missing -
  clothing configuration, solver configuration, profile generator version, validation results,
  supported animation capability.

## 1. Inventory

| Asset | Lines | Role |
| --- | ---: | --- |
| `src/VrmSomaRetarget/Collision/CollisionProfile.cs` | 210 | Schema types for `character-collision-profile/1`: character/mesh identity, primitives, derivation record, coverage; `ToJson` / `Save` / `Load` / `FromJson`, `Validate`, `IsSelected`, `FindPrimitive`. |
| `src/VrmSomaRetarget/Collision/CollisionPrimitiveGeometry.cs` | 212 | Closed-primitive signed distance (capsule, box, convex hull from supporting planes), point-segment distance, inverse rotation, array-to-vector/quaternion conversion, quantile. |
| `src/VrmSomaRetarget/Collision/CollisionProfileFitter.cs` | 415 | `CollisionFitOptions`; `FitCapsule`, `FitBox` (principal-axis oriented box), `FitConvexHull` (farthest-point sample), `EvaluateCoverage`; Jacobi eigen decomposition of the covariance. |
| `src/VrmSomaRetarget/Collision/CollisionProfileCoordinates.cs` | 24 | glTF to Unity bone-local convention: position `(-x, y, z)`, quaternion `(x, -y, -z, w)`. |
| `src/VrmSomaRetarget/Validation/BodyMeshLayerAccounting.cs` | 35 | Integer accounting for the two-layer body-mesh metric: `ExpectedWhole`, `LayerOnlyResidual`, `IsConsistent` for `whole = skin + clothing - both + neither - layerOnly`. |
| `tools/collision-profile/CollisionProfileTool.csproj` | 14 | `net10.0` console (`AssemblyName` `collision-profile`); one project reference to `src/VrmSomaRetarget/VrmSomaRetarget.csproj`; no packages. |
| `tools/collision-profile/Program.cs` | 612 | CLI, fixture list, hard-coded bone/region layout, fit orchestration, false-collision count, coverage, limb extents, fitting report writer. |
| `tools/collision-profile/VrmReader.cs` | 545 | Private GLB/glTF reader: node tree and rest-pose world transforms, VRM 1.0 and 0.x humanoid maps, skins, accessors, body-mesh selection, dominant joint, skin material rule, skirt cut, SHA-256. Also defines `VrmNode`, `VrmPrimitive`, `VrmFile`, `BodyMeshData`. |
| `tests/VrmSomaRetarget.Tests/CollisionProfileTests.cs` | 280 | 11 tests: JSON round trip and validation, selection, signed distances, quantile, capsule/box/hull fits on synthetic clouds, coordinate convention. |
| `tests/VrmSomaRetarget.Tests/BodyMeshLayerAccountingTests.cs` | 71 | 5 tests: the accounting identity on synthetic and recorded clip counts. |
| `fixtures/<character>/<character>.collision-profile.json` | 732 / 688 / 732 | Committed profiles for humanis-default, Seed-san and Sakurada_Fumiriya. |
| `docs/validation/collision-profile/fitting-report.json` | 2,316 | Committed fitting report for the three fixtures (`collision-profile-fitting-report/1`). |
| `docs/validation/collision-profile.md` | 438 | Validation record and implemented-schema reference for `character-collision-profile/1`. |

Host-side consumers, listed for boundary completeness and not counted in the core:

| Asset | Lines | Role |
| --- | ---: | --- |
| `tools/unity-visual-check/Assets/Editor/VisualCheckCollisionProfile.cs` | 301 | Unity loader and mirror of the schema DTOs and signed-distance geometry (`JsonUtility`); `SupportedKinds = "capsule, box"`. |
| `tools/unity-visual-check/Assets/ObiSmoke/Editor/ObiSkirtClothRig.cs` | - | `#if OBI_PRESENT` skirt cloth rig; loads the profile through the Unity loader and creates Obi colliders from capsule/box primitives each frame. |

### 1.1 Mesh helpers (functions, not separate files)

| Helper | Where | What it does |
| --- | --- | --- |
| Rest-pose world transforms | `VrmFile.ComputeWorld` (`VrmReader.cs`) | Composes node TRS or decomposed `matrix` down the hierarchy: world position, rotation, scale; depth-capped at 256. |
| Bone-local conversion | `Program.ToLocal` (`Program.cs`) | World point to bone-local rest: subtract bone world position, rotate by the conjugate world rotation, divide by each world-scale axis. |
| Rest-pose vertex positions | `VrmFile.ReadBodyMesh` (`VrmReader.cs`) | Applies the mesh node's world transform to each `POSITION` value. |
| Dominant-weight vertices | `VrmFile.ReadBodyMesh` | Largest of the first four `JOINTS_0`/`WEIGHTS_0` influences; maps joint index through the node's skin to a node index. |
| Material-name skin heuristic | `VrmFile.ReadBodyMesh` | `IsSkin` is true when the primitive's material name contains `SKIN` (case-insensitive); if no primitive matches, every vertex is marked skin. |
| Skirt cut heuristic | `VrmFile.ReadBodyMesh` | A vertex is skirt-weighted when the summed weight on joint nodes whose name contains `Skirt` is at least 0.5; a triangle is removed when all three vertices are skirt-weighted. |
| Body-mesh selection | `VrmFile.ReadBodyMesh` | Skinned mesh with `body` in its name scores vertex count + 100,000,000; otherwise the largest skinned mesh by `POSITION` count. |
| Humanoid mapping | `VrmFile.ReadHumanoid` | VRM 1.0 `extensions.VRMC_vrm.humanoid.humanBones` object map, else VRM 0.x `extensions.VRM.humanoid.humanBones` array of `{bone, node}`; also records the spec string (`1.0`, `0.x`, `unknown`). |
| Hand/limb extents | `MeasureExtents` (`Program.cs`) | Radial statistics for 11 bones; hand tail is `leftMiddleProximal` / `rightMiddleProximal` when present, otherwise 0.30 x forearm length from the wrist. |

## 2. Per-asset contracts and dependencies

| Asset | Input -> output | Imports (`using`) | Engine independence verdict |
| --- | --- | --- | --- |
| `CollisionProfile.cs` | JSON string or file -> `CollisionProfileDocument`; save profile JSON with trailing newline; `Validate` throws `InvalidOperationException` on schema/units/primitive violations; selection by id, region or `all`. | `System.Numerics`; `System.Text.Json`; `System.Text.Json.Serialization`. | **Independent** (pure .NET; no engine type). |
| `CollisionPrimitiveGeometry.cs` | Vectors / primitive / float arrays -> float signed distance (negative inside), segment parameter `t`, quantile; no I/O. | `System.Numerics`. | **Independent**. |
| `CollisionProfileFitter.cs` | Bone-local vertex cloud + capsule endpoints + `CollisionFitOptions` -> `CollisionProfilePrimitive` carrying derivation numbers; no I/O. | `System.Numerics`. | **Independent**. |
| `CollisionProfileCoordinates.cs` | glTF `Vector3` / `Quaternion` -> Unity `Vector3` / `Quaternion`. | `System.Numerics`. | **Independent code; convention-specific** (only useful to a left-handed, x-mirrored host). |
| `BodyMeshLayerAccounting.cs` | Six `long` counts -> `long` expected whole / residual and `bool` consistency; no I/O. | None (no `using` directives). | **Independent**. |
| `CollisionProfileTool.csproj` | Builds the console; references the library project only. | MSBuild `Microsoft.NET.Sdk`; `TargetFramework net10.0`; project reference. | **Independent** (no engine package or assembly). |
| `Program.cs` | CLI arguments -> profile JSON at `--out`, summary on stdout, optional fitting report JSON at `--report`; exit 0 success, 2 usage, 1 failure. | `System.Numerics`; `System.Security.Cryptography`; `System.Text`; `System.Text.Json`; `VrmSomaRetarget.Collision`; `VrmSomaRetarget.Vrm`. By inspection only `System.Numerics`, `System.Text.Json` and `VrmSomaRetarget.Collision` are used; the other three have no referenced symbol in the file. | **Independent of Unity/Obi; VRM-specific behaviour.** |
| `VrmReader.cs` | `.vrm` GLB path -> `VrmFile` (nodes, humanoid map, skins, version) + `BodyMeshData` (rest world positions, dominant node, skin flags, skirt flags, counts, SHA-256). Throws `InvalidDataException` for a non-GLB, missing JSON chunk or no skinned mesh. | `System.Numerics`; `System.Security.Cryptography`; `System.Text.Json`. | **Independent of Unity/Obi; VRM-specific behaviour.** |
| `CollisionProfileTests.cs` | Synthetic clouds and documents -> assertions. | `System.Numerics`; `VrmSomaRetarget.Collision`; xUnit via `tests/.../GlobalUsings.cs`. | **Independent** (xUnit only). |
| `BodyMeshLayerAccountingTests.cs` | Integer counts -> assertions. | Global usings (`VrmSomaRetarget.Validation`, xUnit). | **Independent**. |
| `VisualCheckCollisionProfile.cs` (host) | Profile path -> `CollisionProfileFile` and Unity-space local primitives; distance queries. | `System`; `System.Collections.Generic`; `System.IO`; `UnityEngine`; `UniHumanoid`; `UniVRM10`. | **Engine-bound** (Unity/UniVRM; no reference to the library). |
| `ObiSkirtClothRig.cs` profile adapter (host) | Profile primitives -> local Obi capsule/box colliders per frame. | `System`; `System.Collections.Generic`; `System.Diagnostics`; `System.Globalization`; `System.IO`; `UnityEditor`; `UnityEngine`; `UniVRM10`; `UniHumanoid`; `Obi` (whole file inside `#if OBI_PRESENT`). | **Engine-bound** (Unity, UniVRM, Obi). |

**Independence proof by inspection.** A token search over the five library files, `Program.cs`
and `VrmReader.cs` for `UnityEngine`, `UnityEditor`, `Obi`, `UniVRM`, `UniHumanoid`, `DllImport`
and `Process` returns no match. The library project references only `System.Text.Json`
(version 10.0.16, `netstandard2.1` condition) and no engine assembly; the only non-BCL
reference in the generator is the project reference to `VrmSomaRetarget`, used for
`VrmSomaRetarget.Collision`. The solution test run compiles the library for both
`netstandard2.1` and `net10.0`.

## 3. Model-specific assumptions and what must be parameterised

| Asset | Model-specific assumptions | Parameterise for another VRM / another engine |
| --- | --- | --- |
| `CollisionProfile.cs` | Schema string and units are validated as exact `character-collision-profile/1` and `m`; `frame` and `humanoid` are constant convention strings, not per-file facts; the validator checks primitives only (not the character block, coverage, frame or humanoid text); `thickness < 0` does not reject NaN. `FindPrimitive`'s comment says id or region but the predicate matches `Id` only (`IsSelected` handles id, region and `all`). | Schema version negotiation/migration; explicit frame and forward-axis record; skeleton mapping; provenance block; validation of metadata and non-finite values; add or keep a host-neutral selection API. |
| `CollisionPrimitiveGeometry.cs` | Closed primitives in glTF right-handed bone-local rest frames; arrays of 3 (position/half-extents) or 4 (quaternion) with silent zero/identity fallback on wrong length; convex-hull containment uses every supporting-plane triple (O(n^4), sized for the 24-point hull sample, not a general hull); `effective` adds thickness to radius or surface. | Keep the frame conversion outside the math or pass it in; expose the hull point budget; state the effective-surface convention in the schema and host adapter. |
| `CollisionProfileFitter.cs` | Defaults are compiled (capsule percentile 1.0, margin 3 mm, thickness 2 mm, box percentile 0.95, minimum half extent 5 mm, 24 hull points); capsules are axisymmetric about the bone segment; boxes use the principal-axis frame with symmetric per-axis percentile bounds; hull is a farthest-point sample, not a true convex hull; fitting error is the largest outside distance over the supplied cloud only; no containment or overlap check against other primitives. | Options are already a type: expose all six through the CLI/config; add overlap/containment diagnostics; record options in the profile; if a host wants anisotropic limbs, that is a new primitive strategy rather than an option. |
| `CollisionProfileCoordinates.cs` | Hard-wired Unity convention (left-handed, x-mirrored). | Move to the host adapter, or let the caller pass the frame; keep the canonical profile in one documented frame. |
| `BodyMeshLayerAccounting.cs` | None; pure integer identity for the user's own counts. | Nothing; reusable as-is (also in a host engine's metric code). |
| `Program.cs` | Batch mode hard-codes three fixtures and their paths (`humanis-default`, `Seed-san`, `Sakurada_Fumiriya`) and writes `fixtures/<name>/<name>.collision-profile.json`; source path is rewritten by finding `/fixtures/`; eight limb bones and their tail bones are fixed; `headFraction` 0.12 on upper legs; minimum 8 vertices per fitted cloud; pelvis band is half the hip-joint separation; chest falls back to `upperChest` when `chest` is absent; coverage regions are six fixed names (pelvis, torso, upperArm, lowerArm, upperLeg, lowerLeg) and count all dominant-bone vertices, not only body skin; `weldCellM` is written as 0.0001 although no weld step exists; `MeasureExtents` hard-codes 11 bone specs, finger-proximal tails and the 0.30 x forearm hand fallback; single-mode report `output` is empty because it is only set in batch mode. | Move fixture list, path rules, bone/region map, head fractions, tail-bone rules and fallbacks, mesh/skin/garment tokens, vertex thresholds, output naming and all fit options into one rig/fit configuration document; accept an arbitrary profile output path; add a provenance and options block to profile and report; remove the unused imports. |
| `VrmReader.cs` | GLB only (one file, JSON + BIN chunks), no `.gltf`, external buffer, sparse accessor, Draco/quantization or primitive-mode handling (all index lists are read as triangles); accessor types 5120-5126 with `normalized`, other component types rejected; only `JOINTS_0`/`WEIGHTS_0` (first four influences), no further joint sets; inverse bind matrices and bind pose are ignored - rest node transforms are assumed to be the bind pose and the mesh node transform is applied to vertices; only a node's own `skin`; humanoid map keys are VRM bone keys; no VRM 0.x axis or rest-pose normalization even though the 0.x spec faces -Z; skin rule is material name contains `SKIN`, else all vertices skin; skirt rule is joint node name contains `Skirt` with weight sum >= 0.5; body mesh is `body`-named or largest; mesh hash is SHA-256 over local `POSITION` float bytes in primitive order only (no indices, weights, joints or node transform). | Replace the private reader with a shared, engine-independent mesh/skeleton input service: float and normalized integer accessors, skins and inverse bind matrices, multiple joint sets, mesh-node transform and bind pose, explicit rejection of unsupported modes, and a caller-supplied body-mesh / layer / garment classifier. Record the source VRM version, forward axis and what the hash covers. |
| Unity loader / Obi adapter (host) | Mirrors schema fields as Unity-serialisable DTOs; `TryBone` maps a VRM humanoid key to Unity `HumanBodyBones` by capitalising the first letter; expects a UniVRM10 humanoid; only `capsule` and `box` are implemented (`convexHull` is skipped with a console line); coordinate conversion and signed-distance math are duplicated. | Generate or share one schema contract; keep one coordinate conversion; implement or reject every primitive kind in one place; treat the existing Unity files as reference adapters, not owners of the format. |

## 4. Audit of `tools/collision-profile`

**Reader.** It reads the GLB itself (`VrmReader.cs`, 545 lines); it does not use
`VrmSomaRetarget.Vrm` (whose internal `GltfAccessors` accepts `FLOAT` only). `Program.cs`
imports `VrmSomaRetarget.Vrm` but references no type from it. The reader parses the GLB header
and JSON/BIN chunks, node TRS or `matrix` (decomposed into TRS), children/parents, node `mesh`
and `skin` indices, skins' joint lists, `meshes[].primitives[]` `POSITION`, `JOINTS_0`,
`WEIGHTS_0`, `indices` and `material` names. It handles accessor component types 5120, 5121,
5122, 5123, 5125 and 5126, with the `normalized` flag, `byteStride`, accessor/bufferView
offsets, and the node hierarchy's rest-pose world transforms. It does not read inverse bind
matrices, animation, morph targets or `TEXCOORD`/normals. The vertex hash is a SHA-256 over each
primitive's local `POSITION` float bytes, in file order.

**VRM 0.x and 1.0 support.** Both humanoid maps are read: `VRMC_vrm.humanoid.humanBones` as an
object map (version `1.0`) and `VRM.humanoid.humanBones` as an array of `{bone, node}` entries
(version `0.x`). Measured on the committed fixtures: humanis-default and Seed-san are `1.0`,
Sakurada_Fumiriya is `0.x`; each produces a profile (14, 13 and 14 primitives). There is no
spec validation, no humanoid completeness check and no VRM 0.x axis/rest normalization; if
neither extension is present the version string is `unknown` and fitting proceeds with an
empty humanoid map (yielding zero primitives).

**Assumed file layout and heuristics.** Single GLB with JSON and BIN chunks; skinned mesh on a
node with `mesh` and `skin`; `body` in the mesh name wins over vertex count; body skin is the
material whose name contains `SKIN` (if none does, every primitive becomes skin); the skirt is
cut by joint node names containing `Skirt` (weight sum >= 0.5) and removed by triangle; vertices
are partitioned by their single largest weight among the first four influences; bone names are
VRM humanoid keys (`hips`, `spine`, `chest`, `upperChest`, `leftUpperLeg`, ...). Batch mode
assumes the repository root layout `fixtures/<fixture>/<fixture>.vrm` for the three hard-coded
fixtures; single mode takes the VRM path directly.

**CLI contract.**

```sh
collision-profile --vrm <file.vrm> --fixture <name> --out <profile.json> [--report <report.json>] [--hull]
collision-profile --batch <repo-root> --report <report.json> [--hull]
```

| Option | Default | Effect |
| --- | --- | --- |
| `--vrm` | required in single mode | Input VRM GLB. |
| `--fixture` | VRM file name without extension | `character.fixture` in single mode; ignored by `--batch`, which uses its hard-coded names. |
| `--out` | required in single mode | Profile JSON output path. |
| `--report` | none | Writes `collision-profile-fitting-report/1` JSON (`characters[]`: `fixture`, `output`, `vrmVersion`, `character`, `coverage`, `limbExtents`, `primitives`). |
| `--batch` | none | Runs the three hard-coded fixtures and writes `fixtures/<name>/<name>.collision-profile.json`. |
| `--hull` | off | Adds `pelvis_hull` and `chest_hull` convex-hull primitives. |
| `--capsule-percentile` | `1` | Radial quantile used for capsule effective radius. |
| `--capsule-margin` | `0.003` | Metres added to the capsule effective radius. |
| `--thickness` | `0.002` | Contact offset recorded on every primitive. |
| `--box-percentile` | `0.95` | Per-axis percentile bounded by an oriented box. |

Exit codes: 0 success; 2 usage (missing `--vrm` or `--out` in single mode); 1 any exception
(including an unknown argument). Single mode without `--report` writes only the profile and
prints one `PROFILE` summary line. There is no `--version`, no `--min-half-extent` and no
`--hull-points` option, and no options block in the profile JSON.

**Measured run (scratch output, committed profiles untouched).** Built the tool and ran it in
single mode on the three fixtures: all exit 0; the three generated profiles are byte-identical
to the committed files. Outputs: humanis-default (1.0) 14 primitives, 6,642 vertices /
10,774 triangles, 220 skirt triangles removed, coverage 2,768 / 3,159 effective (87.6 %) and
2,709 / 3,159 radius (85.8 %); Seed-san (1.0) 13 primitives, 18,781 / 23,374, coverage
6,450 / 9,481 effective (68.0 %); Sakurada_Fumiriya (0.x) 14 primitives, 70,416 / 12,008,
coverage 36,396 / 38,826 effective (93.7 %).

## 5. Schema gap list: `character-collision-profile/1` against the review metadata list

| Review field | Status | Evidence and what is missing |
| --- | --- | --- |
| Source mesh hash + version | **Partial** | `character.mesh.sha256` is present (SHA-256 over local `POSITION` float bytes in primitive order; excludes indices, joints, weights and node transforms), with `vertices`, `triangles`, `skirtTrianglesRemoved`, `weldCellM` and `character.source`. No source mesh version and no VRM spec version in the profile (`vrmVersion` appears only in the fitting report); `weldCellM` is recorded but no weld is performed. |
| Skeleton / bone mapping | **Partial** | `humanoid` is one fixed convention string, not a mapping; primitives name `bone` and optional `tailBone` as VRM humanoid keys. No humanoid key to bone/node map, no bone rest transforms, bone lengths, hierarchy, height, hip separation or hand length and its source. |
| Collider bone-local transform | **Present** | Capsule `head`, `tail`, `headFraction`; box `localCenter`, `localHalfExtents`, `localRotation`; convex hull vertices; all expressed in the bone's local rest frame. Caveat: no per-bone rest transform is stored, and `frame` is a constant string (including for the 0.x fixture, whose spec faces -Z while the string says +Z forward). |
| Collider fitting error | **Present** | Per-primitive `derivation.fitErrorM` and `underCoverMaxM` (largest outside distance of the dominant-vertex cloud to the effective surface), plus `coverRadius`, `coverEffective`, `overCoverMedian` and `overCoverMax`; per-region `coverage.byRegion[].fitErrorM`. One-sided maximum only; no error distribution. |
| Skin coverage | **Partial** | `coverage.proxiedVertices`, `insideRadius`, `insideEffective` and `byRegion[]` exist for six fixed regions (pelvis, torso, upperArm, lowerArm, upperLeg, lowerLeg). Coverage assigns every vertex by dominant bone without a skin filter, is rest-pose only, excludes hands, feet, head, fingers, neck and rest, and gives no per-bone or uncovered-region list. |
| Clothing configuration | **Missing** | No garment or clothing layer block. Only `skirtTrianglesRemoved` (a count) and `derivation.falseCollisionVertices` / `falseCollisionShare` (non-skin vertices inside a primitive). The material-name `SKIN` rule lives in the generator code and the Unity rig, not in the profile; the framework assigns garments to a separate `garment-profile/1`. |
| Solver configuration | **Missing** | No solver settings in the profile or the fitting report; the framework assigns them to the garment/motion/shared layers. |
| Profile generator version | **Missing** | No generator name or version in the profile; no options block (only a few per-primitive derivation values); the fitting report has its own schema id `collision-profile-fitting-report/1` but no generator version; the CLI has no version option. |
| Validation results | **Missing** | No clip list, guards, baselines, verdicts or validation reference in the profile schema. The proposal in [collision-proxy-calibration.md](collision-proxy-calibration.md) section 3.3 carried a `validation` block (clips, guards, `pelvisGuard`); the implemented schema dropped it. Validation evidence lives in [docs/validation/collision-profile.md](../validation/collision-profile.md) and the committed sequence reports, and the fitting report holds fit numbers only. |
| Supported animation capability | **Missing** | No motion, pose-set, clip or range-of-motion capability fields, and the generator fits the rest pose only - it replays no animation. |

Status totals: **2 present, 3 partial, 5 missing** (10 fields).

### 5.1 Other schema facts and drift from the proposed format

The implementation in [docs/validation/collision-profile.md](../validation/collision-profile.md) is
the reference for `character-collision-profile/1`; the example in
[collision-proxy-calibration.md](collision-proxy-calibration.md) section 3.3 is the earlier
proposal. Differences to keep straight: `byRegion` is an array of objects, not a map; the
schema adds `region`, box and `convexHull` primitive fields, `falseCollision*`, `underCoverMaxM`,
`percentile`, `marginM`, `thicknessM`, `note` and `radialMax`; `radialMax` is the rest-pose
maximum (the proposal's `worstPosedMax` came from posed sampling, which the committed tool does
not do); `character.mesh` has `skirtTrianglesRemoved` and no renderer field; the `validation`
block and the `skeleton` wrapper are absent. `FromJson` validates schema, units, primitive ids
and primitive geometry, but not the character block, coverage or the convention strings.

## 6. Reconciliation with the character-physics validation framework

[docs/research/character-physics-validation-framework.md](character-physics-validation-framework.md)
is the target shape for the reusable stack: three JSON layers - character
(`character-physics-profile/1`), garment (`garment-profile/1`), motion (`motion-profile/1`) -
plus a shared measurement contract (metric definitions, report schema, determinism pin). This
audit does not restate its field assignments (section 4.1 there); the relationship is:

- **What the framework's character layer calls the collision section is implemented** as
  `character-collision-profile/1` (`primitives`, `derivation`, `coverage`) plus a rest-pose
  generator. Everything the review asks for in the audit's gap table is either the wrapper the
  framework already plans (mesh/source version, skeleton block, validation clips/guards and
  their results, supported animation capability) or a layer the framework assigns elsewhere
  (clothing configuration and solver defaults in `garment-profile/1`; clip list, settle window
  and thresholds in `motion-profile/1`).
- **Agreements / overlaps.** The framework's gap "the calibration tool is not committed" is
  closed by the rest-pose tool, and its "no code reads skin joints or weights" is closed by
  `VrmReader.cs`. The framework's calibration steps 1, 2, 4 and 7 are partly implemented (rest
  mesh and skeleton read without inverse bind matrices; dominant-bone partition into six
  regions; rest-pose capsule sizing; coverage at radius and effective surface), while step 3
  (posed-clip sampling), step 5 (pelvis/torso percentile sizing: boxes use the 0.95 percentile, capsules use the rest maximum), step 6 (primitive
  overlap classes), the `character-physics-profile/1` wrapper, the matrix layer and the
  pre-import CLI remain proposals. The `BodyMeshLayerAccounting` helper belongs to the shared
  measurement contract (two-layer metric); at present only its tests call it - the Unity rig
  keeps its own counts.
- **Divergences.** The framework's worked JSON predates the implementation and still shows a
  `validation` block, a `byRegion` map, `garmentTrianglesRemoved` and `worstPosedMax`; the
  committed generator writes this repository's implemented `character-collision-profile/1`
  (section 5.1). The framework's rest-pose paragraph was also the source of the now-stale
  "tool is not committed" facts, corrected in that note with the evidence below.
- **Factual corrections applied to the framework note** (three statements, same commit as this
  audit): the tool `tools/collision-profile` is committed; it reads `JOINTS_0` and
  `WEIGHTS_0` with its own GLB reader (including normalised integer accessors); it fits the
  rest pose only, reads no inverse bind matrices and does not replay calibration clips, so the
  posed calibration, the `character-physics-profile/1` wrapper and the pre-import report remain
  open items.

## 7. What a reusable character-physics core would need

Ordered by impact per effort (cheapest high-impact item first):

| # | Item | Effort | Impact | Why |
| ---: | --- | --- | --- | --- |
| 1 | **Provenance and reproducibility block** in the profile and report: generator name/version, source VRM/spec version, the fit-options block, and a stated definition of the mesh hash (or a full skinned-mesh digest covering positions, indices, joints and weights). | Low | High | Makes a profile diff auditable and answers "which tool and inputs produced this?" without external notes; the schema already records per-primitive derivation, so this is a small additive change. |
| 2 | **Externalise the character/rig and fit configuration**: fixture list and paths, bone-to-region map, head fractions, tail-bone rules and fallbacks, mesh/skin/garment selection tokens, vertex thresholds, output naming and all six `CollisionFitOptions` in one config document; accept any VRM path. | Low | High | The math core already takes options; only `Program.cs` hard-coding blocks a second character or a host engine. Removes the three-fixture assumption, the 0.30 x forearm fallback and the `SKIN`/`Skirt` tokens from code. |
| 3 | **One shared engine-independent mesh/skeleton input layer** in the library: float and normalised integer accessors, `JOINTS_n`/`WEIGHTS_n` sets, skins and inverse bind matrices, bind-pose handling, explicit unsupported-mode errors, VRM 0.x and 1.0 humanoid maps with forward-axis record; delete the private duplicate reader and the unused imports; store a skeleton/bone mapping (humanoid key -> bone/node, rest transform, bone length, height, hip separation, hand length and source). | Medium | High | Removes the two-reader duplication (`GltfAccessors` is FLOAT-only, `VrmReader` is private), fixes the rest-pose-equals-bind-pose assumption, and gives another engine a clean data contract instead of a VRM-only parser. |
| 4 | **Complete the profile metadata fields against the review list**, following the framework's three-layer split: source mesh/source version, skeleton mapping, generator version, validation block (clips, guards, results) and supported animation capability on the character side; clothing configuration and solver defaults as `garment-profile/1`; clips, settle window and thresholds as `motion-profile/1`; version negotiation/migration in the schema. | Medium | High | The review's acceptance fields are the import pipeline's contracts; keeping garment and motion out of the character file avoids the drift already visible between the proposal and implementation. |
| 5 | **Standalone offline evaluator** (`physics-evaluate` style CLI, no engine): apply a pose set to the skeleton and skin the mesh with inverse bind matrices, size primitives from worst-posed bin maxima, report per-bone coverage, uncovered regions, over-cover and free-space excess, primitive overlap classes and mesh topology (welded vertices, components, boundary and non-manifold edges); emit a compatibility report without a cloth solve. | Medium-high | High | This is the pre-import evaluation the framework describes and the only offline check that can say a profile fits; today only rest-pose coverage and fit numbers exist. |
| 6 | **Fit correctness and primitive hygiene**: record the coordinate frame and forward axis per profile (VRM 0.x vs 1.0), validate or drop `convexHull` in the host adapter, add an overlap/containment rule against existing or adjacent primitives (the recorded collision-profile prototype failures include a hips box overlapping the base capsule by 0.165 m), deterministic repeat of a fit, and either implement welding or remove `weldCellM`. | Medium | Medium-high | Prevents profiles that reproduce the known guard failures and removes misleading fields; all checks can live in the library and evaluator. |
| 7 | **Host adapter contract**: a thin per-engine adapter (load the profile JSON, resolve humanoid keys to bones, convert coordinates, build colliders, reject unsupported kinds) generated from or sharing one schema contract rather than mirroring DTOs and math; the Unity loader and Obi adapter become reference implementations. | Medium | Medium | Needed for any real integration, and removes the duplicated schema/geometry in `VisualCheckCollisionProfile.cs` (which also lacks `convexHull`). |
| 8 | **Posed calibration and harness validation**: replay the calibration clips, size from worst posed bins, check primitive pairs per frame, and run the acceptance guards in the host harness (Unity/Obi today). | High | High | The step that decides whether a primitive set is accepted; depends on items 3, 5 and 7. The current committed profiles are rest-pose fits and the collision-profile prototype candidates were rejected by the guards. |

## 8. Checks and code-level observations

**Checks run** (no source or fixture file modified):

- `dotnet test VrmSomaRetarget.sln`: **440 passed**, 0 failed, 0 skipped (3 s), compiling the
  library for `netstandard2.1` and `net10.0`.
- `dotnet build tools/collision-profile/CollisionProfileTool.csproj`: **0 warnings, 0 errors**.
- Generator run on the three fixtures into a scratch directory: all exit 0; the converted
  profiles are **byte-identical** to `fixtures/<character>/<character>.collision-profile.json`
  (measured with `cmp`).

**Code-level observations** (read-only, no behaviour change made):

1. `Program.cs` has three unused imports (`System.Security.Cryptography`, `System.Text`,
   `VrmSomaRetarget.Vrm`); the project reference to the library is still required for
   `VrmSomaRetarget.Collision`.
2. `weldCellM` is written as `0.0001` by `Program.cs` and exists in the schema, but no weld or
   vertex-merge step exists in the tool or library.
3. `FindPrimitive`'s comment promises id-or-region matching; the predicate compares `Id` only
   (it has no callers in the repository today; `IsSelected` does support region).
4. The profile `frame` string is a single constant (`glTF right-handed, +Y up, +Z forward`) for
   all files, including the 0.x fixture Sakurada_Fumiriya; the generator records no VRM version
   or forward axis in the profile and applies no 0.x axis normalization.
5. Single-mode `--report` writes `"output": ""`; the output path is only populated in batch
   mode.
6. `FromJson` / `Validate` does not check the `character`, `coverage`, `frame` or `humanoid`
   blocks, and `thickness < 0f` does not reject a NaN thickness.
7. The mesh hash covers local `POSITION` floats per primitive in file order; it does not cover
   indices, joints, weights, node transforms or the material partition.
