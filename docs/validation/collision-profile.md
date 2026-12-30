# Character collision profile

A reusable, character-specific collision profile of closed geometric primitives attached to
humanoid bones, fitted from each character's own rest-pose mesh. This note records the schema,
the generator, the per-character fitting numbers, the validation matrix and the decision. The
production collision configuration (the rig's eleven capsules) is unchanged: the prototype is an
isolated add-on selected by `-vcCollisionProfile` and defaults off.

Sources: [`collision-proxy-calibration.md`](../research/collision-proxy-calibration.md) §3
(calibration procedure and profile format), [`skinned-mesh-collision-detection.md`](../research/skinned-mesh-collision-detection.md)
§6 (proposed experiment), [`obi-collision-architecture.md`](../research/obi-collision-architecture.md),
and the committed sweep reports under `docs/validation/unity-visual/`.

## Schema: `character-collision-profile/1`

One JSON file per character, stored in the local rest frame of each primitive's humanoid bone
(glTF right-handed, +Y up, +Z forward; Unity = `(-x, y, z)` for a position and `(x, -y, -z, w)`
for a quaternion, conjugation by the mirror `diag(-1, 1, 1)`).

| Field | Meaning |
| --- | --- |
| `schema` | `character-collision-profile/1` (validated) |
| `character.fixture`, `character.source` | fixture name and the fixture-relative VRM path |
| `character.mesh` | `vertices`, `triangles`, `skirtTrianglesRemoved`, `weldCellM`, `sha256` of the rest-pose mesh it was fitted to |
| `units` | `m` (validated) |
| `frame` | bone-local rest frame convention text |
| `humanoid` | VRMC_vrm humanBones keys (`hips`, `spine`, `chest`, `upperChest`, `leftUpperArm`, `leftLowerArm`, `leftUpperLeg`, `leftLowerLeg`, ...) |
| `primitives[]` | `id`, `region` (`pelvis`, `torso`, `upperArm`, `lowerArm`, `upperLeg`, `lowerLeg`), `kind` (`capsule`, `box`, `convexHull`), `bone`, `tailBone`, capsule `head`/`tail`/`headFraction`/`radius`, box `localCenter`/`localHalfExtents`/`localRotation`, optional `convexHullVertices`, `thickness`, `derivation` |
| `primitives[].derivation` | `dominantVertices`, `radialP50`/`radialP95`/`radialMax` and 10 `tBinsWorst` (radial distance to the full bone segment, for comparison with the rig's limb mesh extents), `coverRadius`, `coverEffective`, `overCoverMedian`/`overCoverMax`, `fitErrorM`, `underCoverMaxM`, `percentile`, `marginM`, `thicknessM`, `falseCollisionVertices`/`falseCollisionShare` (non-skin vertices inside the effective primitive, recorded to track the open blouse bowl), `note` |
| `coverage` | `proxiedVertices`, `insideRadius`, `insideEffective`, and `byRegion[]` (`region`, `vertices`, `insideRadius`, `insideEffective`, `fitErrorM`) over the rest-pose body mesh |

Capsules store the bone-origin-to-child segment in the bone-local frame plus `headFraction` (the
proximal fraction left out of the capsule, 0.12 on the upper legs as in the rig); the effective
collision surface is `radius + thickness`. Boxes are oriented by the principal-axis frame of the
fitted vertex cloud, with half extents at the configured per-axis percentile and the same
`thickness` contact offset. Every primitive is closed (position inside or outside is defined),
which is what makes it usable both as the offline metric and as the runtime collider.

## Generator: `tools/collision-profile`

A .NET console that reads the VRM GLB itself (node hierarchy, skins, JOINTS_0/WEIGHTS_0/indices
accessors, VRM 1.0 map and VRM 0.x array humanoid bones), selects the body mesh (a `Body`-named
skinned mesh, else the largest skinned mesh; humanis-default picks `Body.baked`: 6,642 vertices /
10,994 triangles minus the 220 skirt triangles = 10,774), partitions vertices by dominant skin
weight and fits, in each bone's rest frame:

- **limb capsules** for `leftUpperLeg`, `rightUpperLeg`, `leftLowerLeg`, `rightLowerLeg`,
  `leftUpperArm`, `rightUpperArm`, `leftLowerArm`, `rightLowerArm`: radial extent of the bone's
  dominant vertices about the full bone segment, effective radius = chosen percentile (1.0, the
  rest maximum) + 3 mm margin, geometric radius = effective − 2 mm thickness, 0.12 head fraction
  on the upper legs;
- **pelvis boxes** on `hips`: `hips_box` over the pelvis band (Hips-dominant skin vertices
  within half the hip-joint separation of the midline), and `hips_lateral_left` /
  `hips_lateral_right` over the lateral lobes outside that band;
- **torso boxes**: `spine_box`, `chest_box`, `upper_chest_box` fitted to each bone's dominant
  **body-skin** vertices only (non-skin cloth/hair excluded, so the open blouse bowl is not a fit
  target); each records how many non-skin vertices its effective surface contains;
- **optional convex hulls** (`--hull`) of the same clouds, stored as extreme vertices and tested
  with their supporting planes offline.

```sh
dotnet run --project tools/collision-profile -- \
  --batch . --report docs/validation/collision-profile/fitting-report.json
```

Two opt-in options serve the pelvis/hip candidate work and leave the default output unchanged:
`--pelvis-envelope-box` appends one `hips_pelvis_envelope_box` primitive fitted to all
Hips-dominant skin vertices (principal-axis box at the 95th percentile per axis; see the
pelvis/hip skin-envelope box section below), and `--probe-pelvis` prints the read-only envelope probe (bone-local
frame, radial extents about the vertical and lateral segments, vertical slices, candidate fits)
without writing a profile. `--thickness` and `--box-percentile` set the shared fit options as
before.

## Fitting numbers (three bodies)

Generated profiles: `fixtures/<character>/<character>.collision-profile.json`. The full evidence
is in [`collision-profile/fitting-report.json`](collision-profile/fitting-report.json).

| Character | primitives | body mesh vertices / triangles | skirt tris removed | pelvis coverage (effective) | torso coverage (effective) | limbs coverage (effective) | proxied coverage |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| humanis-default | 14 | 6,642 / 10,774 | 220 | 223 / 363 (61.4 %) | 585 / 826 (70.8 %) | upper arm/lower arm/upper leg/lower leg 100 % (upper leg 97.3 %) | 2,768 / 3,159 |
| Seed-san | 13 | 18,781 / 23,374 | 0 | 1,299 / 1,881 (69.1 %) | 2,153 / 4,602 (46.8 %) | 100 % | 6,450 / 9,481 |
| Sakurada_Fumiriya | 14 | 70,416 / 12,008 | 0 | 5,787 / 7,146 (81.0 %) | 8,163 / 9,234 (88.4 %) | 100 % | 36,396 / 38,826 |

(The two non-default fixtures have no skirt-weighted triangles in the current rig, as recorded;
Sakurada's body mesh stores large per-material vertex arrays with small index lists, and
Seed-san's body is split across several skinned meshes, so its largest mesh `wear` is the fit
source.)

humanis-default primitive sizes (metres; thickness 0.002 on every primitive):

| Primitive | Kind / bone | Size | Effective coverage | Fit error | Non-skin vertices inside |
| --- | --- | --- | ---: | ---: | ---: |
| leftUpperLeg / rightUpperLeg | capsule / upper leg | radius 0.090 | 97.2 % | 0.008 | 0 |
| leftLowerLeg / rightLowerLeg | capsule / lower leg | radius 0.086 | 100 % | 0 | 0 |
| leftUpperArm / rightUpperArm | capsule / upper arm | radius 0.075 | 100 % | 0 | 0 |
| leftLowerArm | capsule / lower arm | radius 0.066 | 100 % | 0 | 0 |
| rightLowerArm | capsule / lower arm | radius 0.069 | 100 % | 0 | 0 |
| hips_box | box / hips | half 0.090 / 0.078 / 0.072 | 87.3 % | 0.032 | 0 |
| hips_lateral_left | box / hips | half 0.081 / 0.066 / 0.025 (42 verts) | 57.1 % | 0.029 | 8 |
| hips_lateral_right | box / hips | half 0.081 / 0.066 / 0.025 (42 verts) | 80.9 % | 0.028 | 5 |
| spine_box | box / spine | half 0.075 / 0.042 / 0.013 | 92.5 % | 0.007 | 2 |
| chest_box | box / chest | half 0.081 / 0.094 / 0.054 | 61.2 % | 0.043 | 122 |
| upper_chest_box | box / upperChest | half 0.108 / 0.104 / 0.086 | 76.5 % | 0.019 | 231 |

**Fit validation against the rig's own measurements.** The offline reader reproduces the
`limbMeshExtents` string of the committed humanis-default parkour report to 0.001 m for all
eleven bones (hips 363 vertices, radial median 0.114 / p95 0.178 / max 0.211; thigh 184,
0.063 / 0.084 / 0.090; lower leg 299, 0.032 / 0.070 / 0.085; upper arm 229, 0.041 / 0.064 / 0.074;
forearm 273, 0.029 / 0.062 / 0.066; hand 92/93, 0.024 / 0.037 / 0.039), and the body-mesh
vertex/triangle/skirt counts match. The pelvis band selects 213 Hips-dominant vertices in the
whole mesh (174 skin); the joint/palm/pelvis proxy measurement restricted the same lateral band to the
Hips-to-crotch t-range and selected 105 vertices, so the box fit also covers the upper pelvis.
Across the three characters the limb capsule radii scale with each body (e.g. upper
legs 0.161-0.190 m on Seed-san's larger outfit mesh, 0.103 m on Sakurada, 0.090 m on
humanis-default; lower arm 0.238 m, 0.046 m, 0.066-0.069 m), demonstrating the profile is
mesh-derived and not a copied constant.

## Validation matrix and sweep (humanis-default)

Setup per run: `-vcCharacter humanis-default -vcEvery 1000 -vcSkirtCloth obi -vcSpringGravity 0.3
-job-worker-count 1 -vcClothSelfCollisions off`, profile
`fixtures/humanis-default/humanis-default.collision-profile.json`, selection `pelvis`
(`hips_box` + both lateral boxes), `hips_box`, `lateral` (`hips_lateral_left,hips_lateral_right`)
or `torso` (`spine_box` + `chest_box` + `upper_chest_box`). Coarse runs render every 1000th frame,
so the report failure list is the two render-stride entries of every prior sweep (no physics
failure, no non-finite particle sample in any run). Every run's profile sync proof is clean:
0 stale reads; profile primitive max |collider − bone| 0.000000 m for the transform, 0 m for the
Obi collider transform, 2.4e-7 m for the Unity bounds and the Obi AABB (the combined sync proof
including profile primitives: max 3.0e-8 m, 0 stale reads).

| Clip | Config | body-mesh (free / pinned) | > 1 cm / > 2 cm | worst depth @ frame (winding) | proxy / > 1 cm (free > 1 cm) | drape lap / floor | stretch | solve ms | arm run | sweep crossings |
| --- | --- | ---: | ---: | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| parkour | base | 56,595 (30,519 / 26,076) | 24,693 / 5,164 | 0.0631 m @ 312 (1.89) | 1,906 / 555 (184) | - | 14.17 | 39.1 | 29 | 58 |
| parkour | pelvis | 41,236 | 18,611 / 6,414 | 0.0628 m @ 310 (1.89) | 1,898 / 507 (224) | - | 13.64 | 39.1 | 31 | 48 |
| parkour | hips_box | 56,365 | 24,417 / 5,406 | 0.0627 m @ 313 (1.89) | 2,000 / 686 (326) | - | 14.08 | 39.3 | 42 | 47 |
| parkour | lateral | 44,590 | 19,685 / 6,221 | 0.0630 m @ 309 (1.90) | 3,886 / 1,368 (706) | - | 14.36 | 39.5 | 42 | 30 |
| parkour | torso | 47,161 | 19,329 / 4,421 | 0.0711 m @ 319 (1.93) | 3,179 / 1,026 (727) | - | 14.42 | 39.2 | 16 | 70 |
| pose_puppet | base | 449,968 (365,951 / 84,017) | 221,802 / 43,716 | 0.0456 m @ 110 (1.70) | 0 / 0 (0) | 37.19 / 59.67 % | 7.63 | 48.0 | 0 | - |
| pose_puppet | pelvis | 312,682 | 148,635 / 19,751 | 0.0390 m @ 113 (0.45) | 0 / 0 (0) | 45.96 / 56.13 % | 8.10 | 51.7 | 0 | - |
| pose_puppet | hips_box | 405,067 | 204,278 / 32,076 | 0.0452 m @ 111 (1.70) | 88 / 0 (0) | 46.74 / 57.14 % | 8.05 | 50.5 | 0 | - |
| pose_puppet | lateral | 331,438 | 161,447 / 20,665 | 0.0383 m @ 45 (0.50) | 0 / 0 (0) | 38.95 / 57.74 % | 6.35 | 49.2 | 0 | - |
| pose_puppet | torso | 410,459 | 211,016 / 42,856 | 0.0455 m @ 112 (1.70) | 693 / 0 (0) | 35.92 / 59.81 % | 6.24 | 48.2 | 0 | - |

Profile placement numbers of the same runs (cloth surface samples inside a profile primitive,
and the overlap between the added profile primitive and the eleven base capsules):

| Clip | Config | primitives | inside samples / > 1 cm | worst profile depth @ frame (primitive) | overlap frames / min effective gap (pair) | squeezed |
| --- | --- | ---: | ---: | --- | --- | ---: |
| parkour | pelvis | 3 | 2,551 / 1,174 | 0.0399 m @ 321 (hips_box) | 411 / -0.1649 m (hips_box/hips) | 536 |
| parkour | hips_box | 1 | 1,621 / 810 | 0.0513 m @ 320 (hips_box) | 411 / -0.1649 m (hips_box/hips) | 509 |
| parkour | lateral | 2 | 784 / 167 | 0.0270 m @ 311 (hips_lateral_right) | 411 / -0.1055 m (hips_lateral_right/hips) | 0 |
| parkour | torso | 3 | 2,719 / 945 | 0.0565 m @ 315 (chest_box) | 411 / -0.0949 m (spine_box/leftUpperLeg) | 81 |
| pose_puppet | pelvis | 3 | 10,821 / 1,343 | 0.0258 m @ 88 (hips_box) | 229 / -0.1649 m (hips_box/hips) | 0 |
| pose_puppet | hips_box | 1 | 8,751 / 1,652 | 0.0255 m @ 88 (hips_box) | 229 / -0.1649 m (hips_box/hips) | 88 |
| pose_puppet | lateral | 2 | 2,988 / 0 | 0.0069 m @ 140 (hips_lateral_left) | 229 / -0.0913 m (hips_lateral_left/hips) | 0 |
| pose_puppet | torso | 3 | 3,659 / 721 | 0.0154 m @ 187 (spine_box) | 229 / -0.0804 m (upper_chest_box/leftUpperArm) | 563 |

**Decision: rejected; the production collider configuration stays the eleven capsules.**
No candidate satisfies the collision-profile prototype acceptance criteria, and no threshold is relaxed:

- **Drape guard (research profile guard: a pelvis/torso primitive that drops either drape
  fraction below the recorded baseline is rejected).** All three pelvis variants and the torso
  boxes drop `drapeFloorContactFraction` or `drapeLapContactFraction`: floor 59.67 → 56.13 %
  (pelvis), 57.14 % (hips_box), 57.74 % (lateral); lap 37.19 → 35.92 % (torso). Pose_puppet
  body-mesh counts fall strongly for the pelvis variants (449,968 → 312,682 / 405,067 / 331,438)
  and for the torso boxes (410,459), with stretch inside the 20× bar, but the drape guard
  rejects every one.
- **Parkour guards.** `meshSurfaceOverlapSamplesDeeperThan1cm` must stay ≤ 555: hips_box 686,
  lateral 1,368, torso 1,026 fail; free deeper-than-1 cm 184 → 224 (pelvis), 326 (hips_box),
  706 (lateral), 727 (torso). The arm-end longest run must stay ≤ 29 frames: pelvis 31,
  hips_box 42, lateral 42 fail (torso improves it to 16). Deep parkour body-mesh samples (> 2 cm)
  rise for all pelvis variants (5,164 → 6,414 / 5,406 / 6,221); torso lowers the total to 47,161
  but its worst depth rises to 0.0711 m @ 319 (winding 1.93, baseline 0.0631 m @ 312) and the
  sweep crossings rise 58 → 70.
- **Solve bar (mean ≤ 50 ms/frame).** pose_puppet pelvis 51.7 ms and hips_box 50.5 ms fail
  (baseline 48.0 ms); lateral 49.2 ms and torso 48.2 ms stay inside.
- **Geometric cause.** The pelvis boxes are added on top of the existing hips capsule and
  overlap it deep and continuously (min effective gap −0.165 m for hips_box, −0.105 m for the
  lateral pair on parkour, −0.091 m on pose_puppet): the pelvis volume grows rather than
  becoming narrower, the skirt is lifted onto the lap (lap contact rises 37.19 → 45.96 /
  46.74 / 38.95 %) and off the floor, parked cloth stays inside the hips_box on parkour (1,174 /
  810 samples deeper than 1 cm, worst 0.051 m @ 320) and the worst pose_puppet samples move into
  the open-blouse winding band (winding 0.45-0.50). The torso boxes were fitted to body-skin
  vertices only (their effective surfaces contain 122 / 231 non-skin blouse vertices for
  chest_box / upper_chest_box, versus 360 for the rejected uniform torso capsule), yet on
  parkour the cloth is pushed out of the torso skin into the blouse bowl volume again: proxy
  deeper than 1 cm 555 → 1,026, free 184 → 727, chest_box holds 945 samples deeper than 1 cm
  (worst 0.0565 m @ 315), and the worst body-mesh depth rises to 0.0711 m @ 319. This is the
  same geometric obstruction recorded for collision-coverage sweep pass's torso capsule: the blouse is an open bowl
  around the skin, so any torso surface tight enough to clear the skin leaves cloth in the
  bowl's winding band, and the body-mesh metric counts it as penetration.
- **What would be accepted.** Nothing in this round: the baseline is preserved and the committed
  seven sequence reports and eight debug images are unchanged (the default `-vcCollisionProfile
  off` path reproduces the depenetration/margin sweep baseline exactly: parkour 56,595 / 1,906 / 555 / 0.0631 m
  @ 312, 29 arm frames, 14.17× stretch; pose_puppet 449,968 / 37.19 % / 59.67 % / 0.0456 m
  @ 110; the base runs above were reproduced with this commit's build). A future round would
  need a profile primitive on the body-skin surface that does not overlap the existing
  capsules and does not push cloth into the blouse bowl (for example separating the cloth
  collision surface from the open blouse in the metric first, as the collision-coverage sweep note asks).

## Layer-split body-mesh metric and candidate re-test

collision-profile prototype pass's torso boxes were rejected partly because the body-mesh metric counted skirt samples
inside the open blouse bowl as inside the body mesh: the blouse (`F00_002_01_Tops_01_CLOTH`) is a
garment, not skin. layer-split splits the body-mesh metric by layer, validates the split on the
known cases and re-tests the collision-profile prototype candidates against the skin-only metric. **Decision: no
candidate passes every guard; the production configuration stays the eleven capsules with
`-vcCollisionProfile off`, no threshold is relaxed, and the committed reports and images are
unchanged.**

### Layer split

The `Body` renderer's mesh has four sub-meshes on humanis-default; they are classified by material
name (the rule the offline fitter already uses: `IsSkin` in `tools/collision-profile/VrmReader.cs`
tests the material name for `SKIN`):

| Layer | Material | Triangles | Vertices |
| --- | --- | ---: | ---: |
| skin | `F00_002_02_Body_00_SKIN` | 7,732 | 4,648 |
| clothing | `F00_002_01_Tops_01_CLOTH` (the blouse top, 1,902 after the 220 skirt triangles are cut) | 1,902 | 1,251 |
| clothing | `F00_002_01_Shoes_01_CLOTH` | 760 | 524 |
| clothing | `F00_000_HairBack_00_HAIR` | 380 | 219 |

The metric stores the skin triangles first and the clothing triangles after them and counts both
layers in the same 24-ray pass as the whole-mesh vote. The two layer triangle sets partition the
mesh, so the whole-mesh vote is the exact sum of the two layer votes and the whole-mesh winding
the sum of the two layer windings: every existing `bodyMeshSurface*` number is unchanged (the base
runs below reproduce the collision-profile prototype numbers exactly). A sample is inside a layer when that layer's
own 24-direction vote is above 0.5; its layer depth is the distance to the nearest triangle of
the same layer, and the layer winding is the exact generalised winding number of that layer alone
at the layer's worst sample of the frame. The report gains `bodyMeshSkinSurface*` and
`bodyMeshClothSurface*` (the whole-body field set mirrored: `Triangles`, `Vertices`, `Materials`,
`InsideSamples`, `InsidePinned/FreeSamples`, `InsideSamplesDeeperThan1cm` with the pinned / free
split, `InsideSamplesDeeperThan2cm`, `InsideFrames`, `InsideFirst/LastFrame`,
`WorstDepthM/Frame/Sample/Pinned`, `WorstFreeDepthM/Frame/Sample`,
`WorstPinnedDepthM/Frame/Sample`, `WorstWinding/WorstWindingFrame`), `bodyMeshLayerMethod`, the
accounting pair `bodyMeshSurfaceInsideBothLayersSamples` / `bodyMeshSurfaceInsideNeitherLayerSamples`
and per-frame `skin*` / `cloth*` entries in `bodyMeshSurfaceFrames` (`skinSamples`,
`skinPinnedSamples`, `skinFreeSamples`, `skinMaxDepthM`, `skinWorstSample`, `skinWorstWinding`,
and the same `cloth*`). The counts account as `whole = skin + clothing - both + neither -
layerOnly`, where `layerOnly` is the samples whose single layer vote is above 0.5 while the
whole-mesh sum is not (the other layer's vote is negative: the open blouse bowl seen from
outside); it is 0-39 samples per run here. The shoes and the hair back are in the clothing layer
so that the two layers partition the mesh; at the 9,900 rest skirt-lattice points their winding
is at most 0.005 while the blouse reaches 0.696, so the clothing numbers are the blouse.

**The two layers are not a partition.** The skin layer and the clothing layer are separate
inside tests over the same sample, not two halves of a sample set: a skirt-surface sample can be
inside both layer votes at once (inside the body skin and inside the blouse, the `both` column
of the table below), or inside neither layer vote while the summed whole-mesh vote crosses the
threshold (`neither`), or inside exactly one layer vote while the summed vote does not
(`layerOnly`, the residual in `whole = skin + clothing - both + neither - layerOnly`). The
accounting is recorded per clip (`bodyMeshSurfaceInsideBothLayersSamples`,
`bodyMeshSurfaceInsideNeitherLayerSamples`, `bodyMeshSurfaceLayerOnlySamples`) and per frame
(`skinClothBothSamples`, `skinClothNeitherSamples`, `layerOnlySamples` in each
`bodyMeshSurfaceFrames` entry), and the identity helper
`VrmSomaRetarget.Validation.BodyMeshLayerAccounting` is pinned by `BodyMeshLayerAccountingTests`.

### Validation on the known cases

Rest pose, humanis-default (the body-mesh penetration research prototype re-run on the layer split):

| Probe | Whole winding | Skin winding | Clothing winding | Whole vote | Skin vote | Clothing vote |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 0.118 m below the lowest hem vertex (the body-mesh penetration false positive) | 0.121 | 0.001 | 0.119 | 0.042 | 0.000 | 0.042 |
| hips joint | 1.662 | 1.001 | 0.661 | 1.667 | 1.000 | 0.667 |
| 35 % down the right thigh | 1.251 | 1.000 | 0.251 | 1.250 | 1.000 | 0.250 |
| chest + 5 cm | 1.927 | 1.002 | 0.925 | 1.958 | 1.000 | 0.958 |
| spine + 5 cm | 1.841 | 1.001 | 0.840 | 1.833 | 1.000 | 0.833 |
| upperChest | 1.951 | 1.000 | 0.951 | 2.000 | 1.000 | 1.000 |
| hips + 0.5 m right | -0.005 | 0.000 | -0.006 | 0.000 | 0.000 | 0.000 |
| hips - 0.2 m front | -0.125 | 0.003 | -0.128 | -0.125 | 0.000 | -0.125 |

- **The open hem.** The sample 0.118 m straight below the lowest hem boundary vertex of the top
  sub-mesh reads winding 0.121 on the whole mesh (the recorded 0.13), 0.001 on the skin layer
  and 0.119 on the clothing layer: the 24-ray vote calls it outside on both layers (0.042 and
  0.000) and so does the skin layer by any measure. The false positive of the signed
  nearest-surface test is gone and the residue is entirely the blouse. Straight below the hem,
  0.01-0.20 m, the skin winding stays at most 0.002 while the whole winding falls 0.215 -> 0.081
  (all outside).
- **Skin-only matches the old numbers where the sample was in skin.** At every in-skin probe the
  skin vote is 1.000 (inside) and the whole vote agrees (inside); at the two outside probes both
  are outside. Over the 9,900-point rest skirt lattice the exact whole winding is -0.327 ...
  0.696 (26 points above 0.5, none above 0.75); the 24-ray vote counts 0 inside on the whole mesh
  and 0 on each layer.
- **In motion (the eight base clips below).** Where the old whole-body samples were in the skin
  the skin layer reproduces them exactly: walk 734 -> skin 734 (clothing 0), arms_crossing 198 ->
  198, hand_on_thigh 172 -> 172, with identical worst depths (walk 0.0056 m @ 7, arms_crossing
  0.0050 m @ 55, hand_on_thigh 0.0051 m @ 58) and skin winding 1.000-1.001. Where the old count
  was the blouse bowl the skin count collapses: moving_chair 8,663 -> skin 3,229 / clothing
  5,432, sit_on_floor 1,377 -> skin 17 / clothing 1,360, stand_up 1,972 -> skin 7 / clothing
  1,972, pose_puppet 449,968 -> skin 137,814 / clothing 433,396, parkour 56,595 -> skin 26,071 /
  clothing 50,730.

The eight base-clip layer numbers (humanis-default, profile off, `-vcEvery 1000`, the depenetration/margin sweep
options; coarse runs, so the failure lists are the two render-stride entries, plus the parkour
prop-margin entry of the single rendered frame):

| Clip | Whole | Skin | Skin > 1 cm / > 2 cm | Skin worst @ frame (winding) | Clothing | Clothing > 1 cm | Clothing worst @ frame (winding) | both / neither |
| --- | ---: | ---: | ---: | --- | ---: | ---: | --- | ---: |
| walk | 734 | 734 | 0 / 0 | 0.0056 m @ 7 (1.0001) | 0 | 0 | - | 0 / 0 |
| pose_puppet | 449,968 | 137,814 | 60,802 / 23,060 | 0.0456 m @ 110 (1.0011) | 433,396 | 365,843 | 0.0940 m @ 134 (0.4780) | 124,330 / 3,092 |
| moving_chair | 8,663 | 3,229 | 0 / 0 | 0.0096 m @ 114 (1.0024) | 5,432 | 2,552 | 0.0488 m @ 250 (0.4269) | 0 / 2 |
| parkour | 56,595 | 26,071 | 11,436 / 3,035 | 0.0631 m @ 312 (0.9996) | 50,730 | 41,148 | 0.1008 m @ 320 (0.5027) | 20,206 / 13 |
| arms_crossing | 198 | 198 | 0 / 0 | 0.0050 m @ 55 (1.0007) | 0 | 0 | - | 0 / 0 |
| hand_on_thigh | 172 | 172 | 0 / 0 | 0.0051 m @ 58 (1.0012) | 0 | 0 | - | 0 / 0 |
| sit_on_floor | 1,377 | 17 | 0 / 0 | 0.0047 m @ 0 (1.0007) | 1,360 | 5 | 0.0426 m @ 0 (0.4348) | 0 / 0 |
| stand_up | 1,972 | 7 | 0 / 0 | 0.0012 m @ 0 (1.0128) | 1,972 | 67 | 0.0379 m @ 57 (0.4365) | 7 / 0 |

### Re-test of the collision-profile prototype candidates against the skin-only metric

Same setup as the collision-profile prototype sweep (`-vcCharacter humanis-default -vcEvery 1000 -vcSkirtCloth obi
-vcSpringGravity 0.3 -job-worker-count 1 -vcClothSelfCollisions off`, profile
`fixtures/humanis-default/humanis-default.collision-profile.json`), ten runs: `parkour` and
`pose_puppet`, configs `base` (profile off), `pelvis`, `hips_box`, `lateral`, `torso`. The base
runs reproduce the collision-profile prototype whole-body numbers exactly. Seven of the eight candidate runs
reproduce them exactly too; the `pose_puppet` `torso` run gave 410,485 on the first run and
410,459 on a repeat (a run-to-run cloth-solver difference in frames 194-208). The table uses the
repeat, which reproduces the collision-profile prototype numbers; the guard numbers agree between the two runs
(solve 48.1 vs 47.9 ms, everything else identical).

Body-mesh, before (whole mesh) -> after (skin layer / clothing layer), same runs:

| Clip | Config | Whole (unchanged) | Skin | Skin > 1 cm / > 2 cm | Skin worst @ frame | Clothing | Clothing > 1 cm |
| --- | --- | ---: | ---: | ---: | --- | ---: | ---: |
| parkour | base | 56,595 | 26,071 | 11,436 / 3,035 | 0.0631 m @ 312 | 50,730 | 41,148 |
| parkour | pelvis | 41,236 | 18,388 | 8,384 / 3,452 | 0.0628 m @ 310 | 34,842 | 25,059 |
| parkour | hips_box | 56,365 | 24,864 | 10,716 / 2,842 | 0.0627 m @ 313 | 50,518 | 40,438 |
| parkour | lateral | 44,590 | 21,150 | 9,726 / 3,939 | 0.0630 m @ 309 | 37,533 | 26,948 |
| parkour | torso | 47,161 | 20,641 | 9,078 / 2,675 | 0.0711 m @ 319 | 42,393 | 31,539 |
| pose_puppet | base | 449,968 | 137,814 | 60,802 / 23,060 | 0.0456 m @ 110 | 433,396 | 365,843 |
| pose_puppet | pelvis | 312,682 | 50,219 | 4,151 / 1 | 0.0202 m @ 131 | 297,505 | 226,711 |
| pose_puppet | hips_box | 405,067 | 107,519 | 41,527 / 12,033 | 0.0452 m @ 111 | 389,816 | 320,627 |
| pose_puppet | lateral | 331,438 | 56,691 | 13,127 / 1,733 | 0.0252 m @ 145 | 313,781 | 244,073 |
| pose_puppet | torso | 410,459 | 125,513 | 55,083 / 22,434 | 0.0455 m @ 112 | 394,406 | 338,657 |

Guard matrix (the non-body-mesh guards are unchanged by the layer split; the body-mesh guard is
now read on the skin layer, against the base run of the same clip: inside samples, > 2 cm and
worst depth must not rise):

| Clip | Config | proxy > 1 cm | free > 1 cm | arm run | stretch | solve ms | drape lap / floor | sweep crossings | failures | skin inside / > 2 cm / worst | verdict |
| --- | --- | ---: | ---: | ---: | ---: | ---: | --- | ---: | ---: | --- | --- |
| parkour | base | 555 | 184 | 29 | 14.17 | 39.1 | - | 58 | 3 | 26,071 / 3,035 / 0.0631 | baseline |
| parkour | pelvis | 507 | 224 | 31 | 13.64 | 39.2 | - | 48 | 3 | 18,388 / 3,452 / 0.0628 | rejected: free 224 > 184, arm 31 > 29, skin > 2 cm 3,452 > 3,035; pose_puppet drape floor 56.13 < 59.67 %, solve 52.0 > 50 |
| parkour | hips_box | 686 | 326 | 42 | 14.08 | 39.5 | - | 47 | 3 | 24,864 / 2,842 / 0.0627 | rejected: proxy 686 > 555, free 326 > 184, arm 42 > 29; pose_puppet drape floor 57.14 < 59.67 %, solve 50.2 > 50 |
| parkour | lateral | 1,368 | 706 | 42 | 14.36 | 39.4 | - | 30 | 3 | 21,150 / 3,939 / 0.0630 | rejected: proxy 1,368 > 555, free 706 > 184, arm 42 > 29, skin > 2 cm 3,939 > 3,035; pose_puppet drape floor 57.74 < 59.67 % |
| parkour | torso | 1,026 | 727 | 16 | 14.42 | 39.2 | - | 70 | 3 | 20,641 / 2,675 / 0.0711 | rejected: proxy 1,026 > 555, free 727 > 184, sweep 70 > 58, skin worst 0.0711 > 0.0631; pose_puppet drape lap 35.92 < 37.19 % |
| pose_puppet | base | 0 | 0 | 0 | 7.63 | 47.2 | 37.19 / 59.67 % | - | 2 | 137,814 / 23,060 / 0.0456 | baseline |
| pose_puppet | pelvis | 0 | 0 | 0 | 8.10 | 52.0 | 45.96 / 56.13 % | - | 2 | 50,219 / 1 / 0.0202 | rejected (drape floor 56.13 < 59.67 %, solve 52.0 > 50; parkour guards above) |
| pose_puppet | hips_box | 0 | 0 | 0 | 8.05 | 50.2 | 46.74 / 57.14 % | - | 2 | 107,519 / 12,033 / 0.0452 | rejected (drape floor 57.14 < 59.67 %, solve 50.2 > 50; parkour guards above) |
| pose_puppet | lateral | 0 | 0 | 0 | 6.35 | 49.1 | 38.95 / 57.74 % | - | 2 | 56,691 / 1,733 / 0.0252 | rejected (drape floor 57.74 < 59.67 %; parkour guards above) |
| pose_puppet | torso | 0 | 0 | 0 | 6.24 | 48.1 | 35.92 / 59.81 % | - | 2 | 125,513 / 22,434 / 0.0455 | rejected (drape lap 35.92 < 37.19 %; parkour guards above) |

**Decision: no candidate is accepted; the production collider configuration stays the eleven
capsules and `-vcCollisionProfile off`.** No threshold is relaxed. The layer split changes the
body-mesh reading materially: on parkour the whole-body 56,595 is 26,071 skin + 50,730 clothing
(20,206 in both), on pose_puppet 449,968 is 137,814 skin + 433,396 clothing (124,330 in both).
Read on the skin layer, two collision-profile prototype body-mesh verdicts change: the torso boxes' parkour numbers
20,641 / 9,078 / 2,675 / 0.0711 are below the base except the worst depth (the 5,164 -> 4,421
whole-mesh > 2 cm gain was the blouse bowl), and `hips_box` passes the skin guard on both clips
(parkour 24,864 / 10,716 / 2,842 / 0.0627, pose_puppet 107,519 / 41,527 / 12,033 / 0.0452 - its
previously failing whole-mesh > 2 cm 5,164 -> 5,406 was blouse bowl). But the body-mesh guard is
one of the guards and the candidates still fail the others exactly as in - **pelvis** fails parkour free > 1 cm (224 > 184), arm run (31 > 29), parkour skin > 2 cm
  (3,452 > 3,035), pose_puppet drape floor (56.13 < 59.67 %) and solve (52.0 > 50 ms).
- **hips_box** passes the skin guard on both clips but fails parkour proxy > 1 cm (686 > 555),
  free > 1 cm (326 > 184), arm run (42 > 29), pose_puppet drape floor (57.14 < 59.67 %) and
  solve (50.2 > 50 ms).
- **lateral** fails parkour proxy > 1 cm (1,368 > 555), free > 1 cm (706 > 184), arm run
  (42 > 29), skin > 2 cm (3,939 > 3,035) and pose_puppet drape floor (57.74 < 59.67 %).
- **torso** fails parkour proxy > 1 cm (1,026 > 555), free > 1 cm (727 > 184), sweep crossings
  (70 > 58), skin worst depth (0.0711 > 0.0631 m) and pose_puppet drape lap (35.92 < 37.19 %).

The geometric cause is unchanged: the pelvis boxes overlap the existing hips capsule deeply
(min effective gap -0.165 m), and any torso surface tight enough to clear the skin leaves cloth
in the open blouse bowl; the layer split removed the bowl from the body-mesh reading but did not
make any candidate pass the rest of the guards. No candidate was integrated, nothing was
re-rendered, and the eleven capsules and the off default stay.

## Scenario re-check and hand-on-thigh target (validation scenarios)

The four validation-scenario scenarios were re-run on humanis-default with the profile option off
(`-vcEvery 1000`, the same coarse options), reproducing the committed baseline exactly:
`arms_crossing` 198 body-mesh / 0.00495 m @ 55 / stretch 1.52 / solve 35.3 ms;
`hand_on_thigh` 172 / 0.00511 m @ 58 / stretch 1.51 / solve 35.7 ms; `sit_on_floor` 1,377 /
0.0198 m / stretch 1.42 / solve 41.7 ms; `stand_up` 1,972 / 0.0213 m @ 57 / stretch 1.52 /
solve 41.6 ms; proxy 0 and physics failures 0 in all four (the only failure entries are the two
coarse render-stride entries).

On the hand-on-thigh target (the existing hand-on-lap interaction):

| Config | body-mesh | worst depth @ frame | stretch | solve ms | profile cloth inside / > 1 cm | min gap to base capsules | sync stale reads |
| --- | ---: | --- | ---: | ---: | ---: | ---: | ---: |
| base (profile off) | 172 | 0.00511 m @ 58 | 1.514 | 35.7 | - | - | 0 |
| pelvis | 174 | 0.00630 m @ 12 | 1.577 | 35.1 | 0 / 0 | -0.1649 m (hips_box/hips) | 0 |
| torso | 172 | 0.00511 m @ 58 | 1.514 | 35.3 | 0 / 0 | -0.0987 m (spine_box/leftUpperLeg) | 0 |

The pelvis boxes make `hand_on_thigh` slightly worse (172 → 174 samples, worst depth
0.00511 → 0.00630 m @ 12, stretch 1.514 → 1.577×) although neither probe primitive touches the
cloth surface in that clip (`clothSurfaceInsideSamples` 0 — the profile primitives overlap only
the base capsules: the skirt sits elsewhere). The torso boxes leave the scenario physics identical
to the baseline. Two `-vcDebugCloth on` worst-frame debug overlays (baseline vs pelvis-profile)
were originally committed alongside the fitting report and removed in demo media rebuild (the profile boxes
are logged in the report geometry text).

## Tests and compile checks

- `dotnet test`: 435 tests, 424 existing + 11 new in `CollisionProfileTests` (profile JSON
  round trip and validation, selection, point-segment / capsule / box signed distances and
  quantiles, capsule / oriented-box / convex-hull fitting on synthetic clouds, and the glTF to
  Unity position/rotation convention).
- Clean-checkout compile without Obi: Unity 6000.7.0f1 batchmode with `Assets/csc.rsp` hidden
  compiled with no `error CS`; the `OBI_PRESENT` build (Obi 7.2 local, `Assets/csc.rsp` restored)
  compiled with no `error CS`. No Obi file is committed.
- the layer-split fields and the candidate re-test were compiled and run the same way
  (no `error CS` with and without `OBI_PRESENT`); `dotnet test` is unchanged at 435 tests (the
  layer-split code is in the local Unity editor rig, which the .NET test project does not
  reference). The re-test is ten coarse runs (five configs, `parkour` and `pose_puppet`), the
  eight base clips of the layer table, and a repeat of the `pose_puppet` `torso` run.

## Deliverables and integration recommendation

- Collision profile schema (this file's schema section) and the three generated profiles under
  `fixtures/<character>/<character>.collision-profile.json`;
- profile generation prototype: `tools/collision-profile` (rest-pose SkinnedMeshRenderer/glTF
  geometry, dominant-weight vertices, capsules + oriented boxes + optional convex hulls);
- per-character fitting report: [`collision-profile/fitting-report.json`](collision-profile/fitting-report.json)
  (the two `hand_on_thigh` before/after debug stills originally committed beside it were removed
  in demo media rebuild);
- runtime integration: committed Obi-free profile loader
  (`Assets/Editor/VisualCheckCollisionProfile.cs`), sequence options
  (`-vcCollisionProfile`, `-vcCollisionProfilePrimitives`), and the `#if OBI_PRESENT` adapter in
  `Assets/ObiSmoke/Editor/ObiSkirtClothRig.cs` (bone-local primitive transforms updated every frame from the
  humanoid bones, `Physics.SyncTransforms()` and the Obi world update in the existing order,
  sync-proof fields extended to the profile primitives, 0 stale reads, max |collider − bone|
  3.0e-8 m); the core `VrmSomaRetarget` library stays Obi-independent;
- **recommendation: do not integrate into the production collision configuration.** The
  prototype is complete and reusable, and the fitting is clean, but no pelvis/torso primitive
  passed the acceptance guards in this round; keep the eleven capsules and the default off
  path, and record the geometric obstruction (blouse bowl + pelvis/base-capsule overlap) for a
  future round once the body-mesh metric separates the blouse-bowl winding band.

## Pelvis/hip skin-envelope box candidate and guarded sweep

Swept 2026-12-29 on the clips and rig flags of the layer-split/targeted-capsule matrices. The largest
measured collision gap is the pelvis/hip skin envelope
([penetration-diagnostics.md](penetration-diagnostics.md) `:386-395`: 133,750 pelvis samples,
80.0 % of all skin penetration, 133,282 of them outside all capsules). This round fitted ONE
pelvis/hip primitive to the rest-pose skin envelope (not to the bone radius) and swept it under
the ratified tiered guard model ([acceptance-guard-tiers.md](../research/acceptance-guard-tiers.md)).
**Decision: rejected; the production collider configuration stays the eleven capsules with
`-vcCollisionProfile off`, no threshold is relaxed, and the committed profiles, fitting report,
sequence reports and images are unchanged.** The candidate cuts the pelvis skin penetration
sharply (pose_puppet skin-layer inside 137,814 -> 11,882, parkour 26,071 -> 18,272) but fails a
major-regression guard on `walk`, `moving_chair` and `pose_puppet` and drops the pose_puppet
drape floor below its 57 % bar.

### The candidate: one oriented box on the hips bone

| Field | Value |
| --- | --- |
| id / region / bone | `hips_pelvis_envelope_box` / `pelvis` / `hips` |
| shape | oriented box (`box`), a closed primitive the schema and the local Obi adapter both support |
| fit cloud | the 258 Hips-dominant **skin** vertices of the rest-pose body mesh (central band and both lateral lobes together; the mesh has 363 Hips-dominant vertices and 1,994 non-skin body vertices) |
| fit target | 95th percentile per principal axis of the cloud (principal axes of the cloud, symmetric percentile bounds; thickness 0.002 m) |
| centre, hips-local (glTF, right-handed) | (0.000, 0.003, -0.004) m |
| half extents | 0.140 / 0.089 / 0.090 m (lateral / depth / vertical) |
| local rotation | (0.000, 0.720, 0.694, 0.000): 180 degrees about an axis in the local YZ plane, so box X -> -lateral, Y -> +depth, Z -> +vertical |
| extents in the hips frame | lateral +-0.140 m (skin +-0.150), depth -0.094..+0.085 m (skin -0.097..+0.091), vertical -0.087..+0.093 m (skin -0.088..+0.124) |
| coverage of the fit cloud | 84.9 % at the geometric surface, 90.3 % at the effective surface; fit error 0.027 m; over-cover median 0.013 m, max 0.042 m |
| non-skin vertices inside | 14 of 1,994 (0.70 %) |
| overlap with the existing hips capsule | minimum effective gap -0.184 m (the box contains the hips capsule axis; overlap in every frame of every clip: 91/91 walk, 280/280 moving_chair, 411/411 parkour, 229/229 pose_puppet) |
| capsule count | unchanged at 11: the candidate is a profile box added through `-vcCollisionProfile <profile> -vcCollisionProfilePrimitives hips_pelvis_envelope_box`; the production rig is not modified |
| volume | 0.0090 m3, against the hips capsule's 0.0052 m3 |

**Why a box and not a capsule.** The rest-pose pelvis skin envelope is 0.30 m wide laterally,
0.19 m deep fore-aft and 0.21 m tall, and the measured radial extents show the same anisotropy:
about the vertical hips -> spine segment p50 0.097 / p95 0.145 / max 0.154 m, about the lateral
hip-joint segment p50 0.088 / p95 0.137 / max 0.172 m. Fitted to the same 258 vertices at p95, a
capsule on the vertical hips -> spine segment needs radius 0.146 m (effective 0.148) and a
capsule on the lateral hip-joint segment needs radius 0.138 m (effective 0.140); each over-covers
the 0.095 m fore-aft depth by 4-5 cm and its bottom sits 0.146 m / 0.179 m below the hips bone
(0.148 m / 0.181 m at the effective surface) against a skin bottom of -0.088 m, i.e. below the
floor in the lying frames (the rejected
collision-coverage sweep 0.11-0.13 m hips-radius hazard). A sphere at the skin centroid is the same hazard
(distance p95 0.154 m, max 0.171 m). The oriented box is the only supported closed shape that
follows the envelope's anisotropy: its bottom is at the skin bottom (-0.087 m), its sides at
+-0.140 m and its depth at -0.094..+0.085 m. The probe (`--probe-pelvis`) prints these fits; on
the 174-vertex pelvis band the same probe reproduces the collision-profile prototype `hips_box` fit exactly (half
0.091 / 0.079 / 0.072 m, centre (0.000, -0.014, -0.005) m, rotation (-0.129, 0.695, 0.129,
0.695), minimum gap to the hips capsule -0.165 m).

**Reproduce.** `dotnet run --project tools/collision-profile -- --vrm fixtures/humanis-default/humanis-default.vrm --fixture humanis-default --out <profile.json> --pelvis-envelope-box`
writes the committed 14-primitive profile (the primitives are identical to
`fixtures/humanis-default/humanis-default.collision-profile.json`, same mesh sha256
`6a7d4156...`) plus the candidate as its 15th primitive; the default `--batch` output is
unchanged. The same flag on the other two fixtures (the sweep is humanis-default, as the
layer-split/targeted-capsule matrices were): Seed-san half extents 0.141 / 0.101 / 0.112 m, centre
(0.000, 0.082, 0.028) m in its own hips frame, 85.7 % effective coverage, fit error 0.080 m;
Sakurada_Fumiriya half extents 0.141 / 0.125 / 0.130 m, centre (-0.001, -0.001, -0.010) m,
87.8 % effective, fit error 0.041 m. The guard sweep is humanis-default only: the other two
demo characters carry no skirt-weighted triangles in the current rig (the report logs `no
skirt-weighted triangles on this character` and the Obi skirt cloth rig is not created for
them), so a walk run on them produces no skirt cloth and no guard numbers.

### Sweep and tiered verdict

Setup per run: `-vcCharacter humanis-default -vcEvery 1000 -vcSkirtCloth obi -vcSpringGravity 0.3
-job-worker-count 1 -vcClothSelfCollisions off`, clips `walk`, `moving_chair`, `parkour` and
`pose_puppet` (the layer-split/targeted-capsule matrix), profile
`artifacts/unity-visual-t1321/humanis-default.collision-profile.json` (15 primitives, selection
`hips_pelvis_envelope_box`, one primitive enabled). Coarse runs: one rendered frame in 1000,
every clip frame solved; the report failure list is the two render-stride entries of every
coarse run plus the parkour prop-margin entry, unchanged in the candidate cells. Reports under
`artifacts/unity-visual-t1321/sweep/<clip>_{base,envelope_box}/` (local, not committed).

- **Base reproduction.** `moving_chair`, `parkour` and `pose_puppet` bases reproduce the
  targeted-capsule base runs exactly (field-by-field comparison, solve timing aside: 0 differing leaves
  of 8,021 / 11,773 / 7,867; the tiered-guard acceptance memory fields are the only new leaves). `walk` base
  moved with the walk demo data regenerated in pelvis-proxy evaluation (per-clip foot-contact default): skin
  inside 734 -> 746, worst 0.0056 m @ 7 -> 0.0061 m @ 52, proxy deeper than 1 cm 0 -> 9. The
  guards are scored against the fresh base run of the same build and clip data.
- **Sync proof.** The profile primitive's own counters are clean in every cell: 0 stale reads,
  max |collider - bone| 0 m, Unity bounds 1.2e-7 m, Obi AABB 1.2e-7 m; combined sync max 6.1e-8 m
  (pose_puppet), 0 stale reads. Non-finite samples 0, mesh floor +0.0004 m, gravity probe
  9.807 m/s2, failure set unchanged.
- **Coverage.** At rest the candidate box contains 295 of the 6,642 body vertices at its
  effective surface (269 at the geometric surface): 247 of the 363 Hips-dominant vertices
  (68.0 %, against 223 / 363 = 61.4 % for the collision-profile prototype three-box pelvis set), 44 upper-leg
  vertices and 4 torso vertices.

| Clip | Cell | Skin inside | Skin > 1 cm | Skin > 2 cm | Skin worst @ frame | Whole | Proxy > 1 cm | Free > 1 cm | Arm run | Stretch | Solve ms | Drape lap / floor % | Sweep crossings | Failures | Verdict |
| --- | --- | ---: | ---: | ---: | --- | ---: | ---: | ---: | ---: | ---: | ---: | --- | ---: | ---: | --- |
| walk | base | 746 | 0 | 0 | 0.0061 @ 52 | 746 | 9 | 9 | 0 | 1.57 | 35.3 | 0.00 / 0.00 | 0 | 2 | baseline |
| walk | envelope_box | 776 | 0 | 0 | 0.0061 @ 8 | 776 | 33 | 33 | 0 | 1.57 | 35.6 | 0.00 / 0.00 | 0 | 2 | FAIL |
| moving_chair | base | 3,229 | 0 | 0 | 0.0096 @ 114 | 8,663 | 52 | 43 | 19 | 5.92 | 38.9 | 0.00 / 0.00 | 0 | 2 | baseline |
| moving_chair | envelope_box | 3,300 | 2 | 0 | 0.0103 @ 112 | 8,577 | 59 | 52 | 19 | 5.91 | 39.3 | 0.00 / 0.00 | 0 | 2 | FAIL |
| parkour | base | 26,071 | 11,436 | 3,035 | 0.0631 @ 312 | 56,595 | 555 | 184 | 29 | 14.17 | 37.0 | 0.00 / 0.00 | 58 | 3 | baseline |
| parkour | envelope_box | 18,272 | 7,777 | 2,596 | 0.0627 @ 312 | 42,773 | 380 | 121 | 30 | 12.90 | 37.3 | 0.00 / 0.00 | 31 | 3 | WARN |
| pose_puppet | base | 137,814 | 60,802 | 23,060 | 0.0456 @ 110 | 449,968 | 0 | 0 | 0 | 7.63 | 45.4 | 37.19 / 59.67 | 0 | 2 | baseline |
| pose_puppet | envelope_box | 11,882 | 317 | 3 | 0.0221 @ 145 | 207,519 | 51 | 51 | 0 | 8.09 | 48.2 | 43.24 / 54.11 | 0 | 2 | FAIL |

**Verdict, per metric (tiered model; candidate against the fresh base of the same clip).**

- **walk - FAIL.** Major: proxy > 1 cm 9 -> 33 (+24), free > 1 cm 9 -> 33 (+24), skin-layer
  inside 746 -> 776 (+30, +4.02 %) beyond the 10-sample / 1 % band, whole-body inside 746 -> 776
  (+30). Performance: working-set rise 202.1 -> 238.6 MB (+18.1 %) above the 5 % rule. Skin
  worst depth 0.0061 -> 0.0061 m @ 8, stretch 1.57, solve 35.3 -> 35.6 ms, no new failure.
- **moving_chair - FAIL.** Major: skin-layer > 1 cm 0 -> 2 (a zero baseline has no relative
  allowance), skin worst depth 0.0096 -> 0.0103 m (+0.0007 m, +7.70 %), proxy > 1 cm 52 -> 59
  (+7), free > 1 cm 43 -> 52 (+9), skin-layer inside 3,229 -> 3,300 (+71, +2.20 %) beyond the
  band. Whole-body inside fell 8,663 -> 8,577; arm run 19, stretch 5.92 -> 5.91, solve 38.9 ->
  39.3 ms.
- **parkour - WARN.** Minor variation: arm run 29 -> 30 (+1 frame, inside the ceil(1 %) band of
  1). Every other guard improved: skin-layer inside 26,071 -> 18,272 (-29.9 %), > 1 cm 11,436 ->
  7,777, > 2 cm 3,035 -> 2,596, worst depth 0.0631 -> 0.0627 m @ 312, whole-body 56,595 ->
  42,773, proxy > 1 cm 555 -> 380, free > 1 cm 184 -> 121, stretch 14.17 -> 12.90, sweep
  crossings 58 -> 31; arm-end substep 1.344 x particle radius and 0.506 x rest edge unchanged;
  solve 37.0 -> 37.3 ms. No critical breach.
- **pose_puppet - FAIL.** Major: proxy > 1 cm 0 -> 51 and free > 1 cm 0 -> 51 (570 overlap
  samples, none deeper than 2 cm). Quality: drape floor contact 59.67 -> 54.11 %, below the 57 %
  bar (drape lap rose 37.19 -> 43.24 %). Performance: solve 45.36 -> 48.24 ms (+6.4 %, above the
  5 % warning line, inside the 50 ms bar). The body-mesh side improved by an order of magnitude:
  skin-layer inside 137,814 -> 11,882 (-91.4 %), > 1 cm 60,802 -> 317, > 2 cm 23,060 -> 3,
  worst depth 0.0456 -> 0.0221 m @ 145, whole-body 449,968 -> 207,519, stretch 7.63 -> 8.09,
  failures unchanged.

**Decision: rejected; production unchanged (eleven capsules, `-vcCollisionProfile off`).** No
critical-safety predicate is broken in any cell (no non-finite sample, mesh floor +0.0004 m,
unchanged failure set, stretch <= 20x, solve <= 50 ms, arm-end substep not risen, sweep
crossings not risen, sync stale reads 0, gravity probe 9.807 m/s2), and the candidate cuts the
dominant pelvis skin cluster hard (pose_puppet skin-layer inside -91.4 %, parkour -29.9 %,
parkour > 1 cm -32.0 %, parkour proxy > 1 cm -31.5 %, sweep crossings 58 -> 31). It fails the
major-regression guard on three of the four clips: the added volume pushes cloth out of the
pelvis skin into the body capsules (pose_puppet proxy > 1 cm 0 -> 51, moving_chair 52 -> 59,
walk 9 -> 33) and into the pinned waistband skin (walk skin 746 -> 776, moving_chair 3,229 ->
3,300), and it lifts the skirt off the floor in the lying frames (pose_puppet floor 59.67 ->
54.11 %, below the 57 % bar) - the collision-profile prototype hazard in milder form: the single envelope box
overlaps the hips capsule just as deeply (minimum effective gap -0.184 m against -0.165 m for
`hips_box`) and its volume is 1.7x the hips capsule's. No threshold is relaxed.

The tiered-guard acceptance memory fields carried by the fresh reports, per character and clip:

| Clip | Cell | Start MB | End MB | Rise MB | Peak MB | Unity allocated MB | Unity reserved MB | GC MB |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| walk | base | 1185.9 | 1388.1 | 202.1 | 1428.6 | 230.6 | 725.4 | 36.1 |
| walk | envelope_box | 1139.8 | 1378.4 | 238.6 | 1382.1 | 230.7 | 725.4 | 44.6 |
| moving_chair | base | 1108.2 | 1363.9 | 255.7 | 1380.7 | 231.0 | 725.4 | 37.8 |
| moving_chair | envelope_box | 1139.6 | 1387.3 | 247.7 | 1405.9 | 231.1 | 725.4 | 32.4 |
| parkour | base | 1132.9 | 1382.9 | 250.0 | 1402.7 | 230.9 | 725.4 | 37.8 |
| parkour | envelope_box | 1145.3 | 1375.5 | 230.2 | 1392.9 | 231.0 | 725.4 | 38.2 |
| pose_puppet | base | 1135.1 | 1373.6 | 238.5 | 1392.9 | 230.9 | 725.4 | 32.1 |
| pose_puppet | envelope_box | 1167.1 | 1372.1 | 205.1 | 1392.3 | 231.7 | 725.4 | 32.5 |

The working-set rise is 205-256 MB in every cell and its start value varies run to run
(1,108-1,186 MB), so the 5 % rule reads only walk as a warning (202.1 -> 238.6 MB, +18.1 %; its
peak is lower than the base, 1,382.1 against 1,428.6 MB); moving_chair -3.1 %, parkour -7.9 %,
pose_puppet -14.0 %. `unityAllocatedBytes` (~231 MB) and `unityReservedBytes` (725.4 MB) are
identical across the eight runs.

Tests and compile checks: `dotnet test -v q` is unchanged at 462 passing (the change is in
`tools/collision-profile`, which the test project does not reference; the library is untouched);
Unity batchmode with `OBI_PRESENT` and without Obi (`csc.rsp` hidden) compiles with no
`error CS`; the committed sequence reports and images are unchanged.

## Closed disposition (2026-12-30)

Re-assessed at `0c14abc` alongside all six candidate families in
[`penetration-diagnostics.md`](penetration-diagnostics.md#final-disposition-under-the-ratified-tiered-guard-2026-12-30)
and [`status.md`](status.md): **the rejection stands and the collision-geometry candidate question
is closed for 1.0.** The Unity/Obi production collider configuration stays at the eleven capsules
with `-vcCollisionProfile off`, and no skinned-mesh collider or runtime mesh SDF will be added to
the core library. Meanwhile, `CollisionProfileDocument` and `CollisionPrimitiveGeometry` are now
directly reused by the core library's opt-in `CollisionAwarenessSolver` against host-supplied
`EnvironmentObstacle` primitives (`Plane`, `Floor`, `Box`, `Capsule`) for kinematic
body–environment collision avoidance.
