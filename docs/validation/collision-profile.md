# Character collision profile (T-001287)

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
whole mesh (174 skin); the T-001273 measurement restricted the same lateral band to the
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
No candidate satisfies the T-001287 acceptance criteria, and no threshold is relaxed:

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
  same geometric obstruction recorded for T-001283's torso capsule: the blouse is an open bowl
  around the skin, so any torso surface tight enough to clear the skin leaves cloth in the
  bowl's winding band, and the body-mesh metric counts it as penetration.
- **What would be accepted.** Nothing in this round: the baseline is preserved and the committed
  seven sequence reports and eight debug images are unchanged (the default `-vcCollisionProfile
  off` path reproduces the T-001286 baseline exactly: parkour 56,595 / 1,906 / 555 / 0.0631 m
  @ 312, 29 arm frames, 14.17× stretch; pose_puppet 449,968 / 37.19 % / 59.67 % / 0.0456 m
  @ 110; the base runs above were reproduced with this commit's build). A future round would
  need a profile primitive on the body-skin surface that does not overlap the existing
  capsules and does not push cloth into the blouse bowl (for example separating the cloth
  collision surface from the open blouse in the metric first, as the T-001283 note asks).

## Scenario re-check and hand-on-thigh target (T-001274 scenarios)

The four T-001274 scenarios were re-run on humanis-default with the profile option off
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
to the baseline. Debug overlays (`-vcDebugCloth on`, coarse):
[`before-hand_on_thigh.png`](collision-profile/before-hand_on_thigh.png) is the committed
baseline worst-frame overlay, [`after-hand_on_thigh-pelvis.png`](collision-profile/after-hand_on_thigh-pelvis.png)
the pelvis-profile run's worst-frame overlay (note the added boxes are drawn by the overlay as
capsule approximations only to the extent the base rig draws capsules; the profile boxes are
logged in the report geometry text).

## Tests and compile checks

- `dotnet test`: 435 tests, 424 existing + 11 new in `CollisionProfileTests` (profile JSON
  round trip and validation, selection, point-segment / capsule / box signed distances and
  quantiles, capsule / oriented-box / convex-hull fitting on synthetic clouds, and the glTF to
  Unity position/rotation convention).
- Clean-checkout compile without Obi: Unity 6000.7.0f1 batchmode with `Assets/csc.rsp` hidden
  compiled with no `error CS`; the `OBI_PRESENT` build (Obi 7.2 local, `Assets/csc.rsp` restored)
  compiled with no `error CS`. No Obi file is committed.

## Deliverables and integration recommendation

- Collision profile schema (this file's schema section) and the three generated profiles under
  `fixtures/<character>/<character>.collision-profile.json`;
- profile generation prototype: `tools/collision-profile` (rest-pose SkinnedMeshRenderer/glTF
  geometry, dominant-weight vertices, capsules + oriented boxes + optional convex hulls);
- per-character fitting report: [`collision-profile/fitting-report.json`](collision-profile/fitting-report.json);
- before/after debug visualisations: `docs/validation/collision-profile/before-hand_on_thigh.png`
  and `after-hand_on_thigh-pelvis.png`;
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
