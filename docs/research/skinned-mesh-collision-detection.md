# Skinned-mesh collision detection: methods, prototypes and recommendation

Research note for the question: how can cloth penetration be detected against an animated
`SkinnedMeshRenderer` body mesh? It answers which detection method classifies the project's
known cases right, at what cost and memory, and which representation fits (a) the per-frame
validation metric now and (b) a possible runtime collider for the cloth solver later. It
changes no production code. Companion to
[the Obi 7.2 collision study](obi-collision-architecture.md), whose experiment 6 (body-mesh
collider or per-bone distance field) is the runtime question this note closes.

Sources: the Unity manual pages for `SkinnedMeshRenderer.BakeMesh` and
`SkinnedMeshRenderer.updateWhenOffscreen`; Fuhrmann, Sobottka and Gross, *Distance Fields
for Rapid Collision Detection in Physically Based Modeling* (GraphiCon 2003); ElBadrawy,
Hemayed and Fayek, *Rapid collision detection for deformable objects using inclusion-fields
applied to cloth simulation* (Journal of Advanced Research, 2012); Muller et al., *Position
Based Dynamics* (2007); Macklin, Muller and Chentanez, *XPBD* (2016); the installed Obi 7.2
source (git-ignored `tools/unity-visual-check/Assets/Obi/`); the body-mesh penetration validation record
in [docs/validation/unity-visual.md](../validation/unity-visual.md) and its committed
`sequence-report.json` files.

## Answer

**Validation metric now: keep the 24-direction algebraic crossing vote.** The body-mesh penetration
metric (per-frame `BakeMesh`, world-space BVH, 24 fixed Fibonacci rays, inside when the mean
algebraic crossing count is above 0.5, depth from the nearest body triangle, exact
winding number at the worst sample) is the only measured method that stays right across the
mesh's open parts at a usable cost: false positives 0.018 % and false negatives 5.2 %
against exact winding above 0.5 (all false negatives in the ambiguous 0.50-0.75 winding
band), 147 ms per 9,900 samples in a single-threaded .NET 8 prototype. The Unity Editor
measured 0.6-1.2 s per frame for the same code, 4-8x slower. Exact winding for every sample
would cost 1,735 ms per 9,900 samples (12x the vote).

**Signed distance fields, inclusion fields and nearest-surface-normal sign tests all fail on
this mesh.** They inherit the open-hem ambiguity or leak through the mesh's openings: in the
0.25-0.50 winding band (the blouse bowl) their inside rate is 43-79 % for the SDF variants
and the sign test, and the inclusion field has no inside cells at all (0.0-0.1 % of its
grid) because the mesh is not watertight. An 8-direction vote is not enough either
(13.9 % false negatives against the winding test, against 5.2 % at 24 directions).

**Runtime collider later: not a distance field of the skinned mesh.** Rebuilding a 10 mm
narrow-band field per frame costs 206 ms before the first query (the solver runs at
34-46 ms/frame) and still misclassifies the bowl; Obi's `ObiDistanceField` (an adaptive
signed distance field octree) is static, built from a `MeshCollider`, with an
angle-weighted-normal sign of its own. A per-bone rigid representation builds once (64
fields, 1.75 M cells, 6.7 MB, 325 ms at 5 mm; 3.3 ms per 9,900 queries) but is rigid:
skinning blends up to four bones, the patches are open at their joints and the rest-pose
union already misclassifies the bowl (46 % inside in the 0.25-0.50 band). The recommended
later step is a **character collision profile** - per-bone simple closed primitives fitted
from the rest-pose mesh and validated by this same body-mesh metric - not a distance field
of the skinned mesh. Section 6 sketches it.

One finding touches the metric's reading rather than its cost: in three of the seven
committed body-mesh reports the worst-depth sample has an exact winding number below 0.5
(moving_chair frame 265: 0.49, sit_on_floor frame 0: 0.44, stand_up frame 57: 0.44), i.e. it
lies in the blouse-bowl band where the vote and the exact winding disagree. Section 3.4.

## 1. The methods

### 1.1 `SkinnedMeshRenderer.BakeMesh` - the snapshot, not a classifier

`BakeMesh(Mesh)` writes a snapshot of the skinned mesh into a static `Mesh`; vertices are
relative to the renderer's Transform and the snapshot compensates for the Transform's
position and rotation. The manual notes two facts that a per-frame metric depends on: the
snapshot is computed even when `updateWhenOffscreen` is false and the renderer is offscreen,
and the skinning always runs on the CPU regardless of the GPU Skinning setting (the
`updateWhenOffscreen` page adds that disabling it also disables updating animations). So
`BakeMesh` is the only way to obtain the current world-space skinned triangles on the CPU,
and it is a main-thread Unity API, not Burst/Jobs code.

What the metric pays per frame on top of the snapshot: 6,642 vertices transformed to world,
a BVH rebuilt over 10,774 triangles, 9,900 samples x 24 rays, the nearest-triangle depth for
every inside sample and one exact winding number. The prototype measures the non-Unity parts
of that (section 4): the BVH build is 9.2 ms, the vote 147 ms, the depth query 24 ms and the
exact winding 1.74 s per 9,900 samples of the same 10,774-triangle mesh.

### 1.2 Triangle point-in-mesh testing

A BVH over the triangles plus a point query. Three flavours were measured or are in use:

- **algebraic crossing vote** - the body-mesh penetration baseline: for each of 24 fixed Fibonacci-sphere
directions, sum the algebraic crossings of a ray with the mesh (Möller-Trumbore, no
back-face culling; +1 when the ray leaves through a front face, -1 when it enters). For a
closed, consistently oriented mesh the algebraic count of every ray is the winding number;
for the mesh's open components the mean over directions is a mean solid-angle fraction. A
sample is inside when the mean is above 0.5.
- **single-ray parity** - even/odd crossing count along one direction. Cheap, and fails at
the first open edge (the body skin alone has 44 pieces and 1,480 boundary edges before the
0.1 mm weld).
- **nearest-surface-normal sign** - closest body triangle, sign of `dot(sample - closest,
interpolated vertex normal)`. This is the test body-mesh penetration rejected: a skirt sample 0.118 m
below the top's hem (open air under the blouse) reads inside, while the exact winding
number there is 0.13. The prototype reproduces it (section 3.3).

### 1.3 Generalized winding numbers

The exact solid-angle sum over every triangle (van Oosterom and Strackee's `atan2` form: 2
atan2(a.(b x c), |a||b||c| + (a.b)|c| + (a.c)|b| + (b.c)|a|), summed and divided by 4 pi). It
is exact for any oriented triangle set, closed or not, and it is the reference the body-mesh penetration
metric records at the worst sample. It costs one `atan2` per triangle per sample - 10,774
per sample, 106 M per frame at 9,900 samples - so it is affordable at one sample per frame
and not at 9,900 (section 4).

### 1.4 Signed distance fields

Fuhrmann et al. (2003) build a signed distance field on a Cartesian grid from an oriented
triangular mesh that need not be closed: for every triangle a prism of half-thickness
epsilon (delta times the cell diagonal) is placed around the triangle, every grid point in
the prism's bounding box gets the distance to that triangle, signed by which side of the
triangle's face normal it lies, and the minimum absolute value wins. The field is therefore
exact and signed only within the envelope; the paper argues this is enough for collision
because a simulated particle crosses the envelope in at most one step, and it accepts
sign errors in overlapping prisms when triangles are large. Its examples: 1.1 M
triangles into a 167 x 167 x 401 grid (11.2 M cells) in 14 s on a 1.8 GHz Pentium IV, and
1.8 M triangles into 356 x 278 x 600 in 29 s - about 0.8-2 M cells per second in 2003.

The variant used by physics engines and by Obi 7.2 (`ObiDistanceField` -> `ASDF`) is an
adaptive octree: each node stores eight corner distances sampled by a bounding interval
hierarchy against the mesh, subdivides while the trilinear error exceeds `maxError`
(0.01) and the distance at the centre is below the node's half-size, to `maxDepth` 5; the
sign comes from angle-weighted pseudo-normals (`CalculateAngleWeightedNormals`). Obi builds
it from a `MeshCollider`'s mesh (a static asset, `Scripts/Common/Collisions/ObiDistanceField.cs`)
and samples it in the Burst and Compute backends (`BurstDistanceField.cs`, `IJobParallelFor`
contact generation). It is not a deforming-skinned-mesh collider: the field has to be re-made
whenever the mesh changes.

The body-mesh penetration lesson stands: the signed nearest-surface test fails at the open hem for both
face normals and pseudo-normals, because both answer "which side of the nearest surface"
and the question a non-watertight mesh cannot answer that way.

### 1.5 Inclusion fields

ElBadrawy et al. (2012) discretize the space around a deforming object into cubic cells and
give each cell an **inclusion property**: internal, external, or surface (a zero cell).
Surface cells are those that contain a surface vertex; the zero cells stand for the surface
and are assumed to be closed ("the zero cells approximate the surface of the object which is
assumed to be a closed surface"). An internal cell is one totally surrounded by internal or
surface cells and not in contact with an external cell. The field holds no distance; a
cloth particle is in collision when its cell is internal or surface, an O(1) lookup
independent of mesh complexity. On deformation the moved vertices are re-registered and the
cells that intersect the triangle planes are updated to fill gaps; the paper's motivating
case is human skin, whose deformation is bounded by joint angles.

The assumption is the failure here: this body mesh has 222 boundary edges, 40 non-manifold
edges and 20 components, and the blouse is an open bowl. Section 3.2 shows what the measured
inclusion field becomes on it.

### 1.6 Bone-local collision representations

The class covers anything held in a bone's local frame and posed by that bone: the rig's 11
capsules today (a radius on the bone axis, rebuilt each frame from the humanoid bones), fit
to the mesh but stored as primitives. The generalised forms add per-bone boxes, convex
hulls, or precomputed per-bone fields built once in the bone's rest frame and queried after
transforming the sample by the inverse bone matrix.

Two limits are structural. Skinning blends up to four bone transforms per vertex, so a rigid
per-bone shape cannot reproduce the blended skin: at a joint the surface is a blend of both
bones and lies inside neither patch. And a per-bone patch is an open surface by
construction: the cuts at the joints are boundary edges, which brings the open-surface
ambiguity of sections 1.2-1.4 back at every joint. The measured evidence for the capsule
form is in the body-mesh penetration record: 75.1 % of the 2,869 body vertices the 11 capsules proxy at
rest; the hips capsule is 0.095 m against a measured pelvis width 0.164 m; `parkour` frame
316's 1,370 body-mesh samples are the pelvis skin the capsule does not cover.

### 1.7 Where PBD/XPBD stiffness matters

Position Based Dynamics (Muller et al. 2007) resolves weak constraints by repeated
gauss-Seidel projection: stiffness is a function of the number of iterations and the time
step. XPBD (Macklin et al. 2016) adds a compliance alpha, scaled to a time step as
alpha~ = alpha / h^2, with the multiplier update
`dLambda = (-C - alpha~ lambda) / (grad C M^-1 grad C^T + alpha~)`, which makes the
stiffness independent of the iteration count. The collision study found exactly this form in
Obi 7.2's pin constraints (compliance scaled by 1/substepTime^2) while collision projection
is a one-sided position constraint without compliance: the contact's lambda is clamped at
zero and the correction is capped by `maxDepenetration` times the step duration.

The consequence for this note is one of interpretation: a measured penetration depth is the
residual after the solver's projection, not a property of the detector alone. Per substep
the rig runs 6 collision iterations in the iteration loop plus a final pass and a closing
pass (7 projections at 12 substeps), with contact geometry refreshed from the previous
position each substep and regenerated only once per step. Any change of contact stiffness,
substep count or contact refresh moves the `bodyMeshSurface*` numbers while the detector
is unchanged - so the metric must not be validated against a moving stiffness, and a runtime
collision representation is judged by the same metric only at fixed solver settings.


## 2. Prototype: mesh, samples, what was measured

### 2.1 The mesh and its checks

The body mesh was extracted from `fixtures/humanis-default/humanis-default.vrm` (the glTF
`Body.baked` mesh, four primitives) with the same rule the visual-check skirt lookup uses:
the skirt is the 220 triangles of the top sub-mesh whose three vertices each carry at least
half their skin weight on a bone whose name contains `Skirt`. That gives **10,774 triangles,
6,642 vertices** (skin 7,732 / top 1,902 / shoes 760 / hair back 380 triangles). Welding at
0.1 mm on the used vertices gives **5,507 welded vertices, 20 components, 222 boundary
edges, 40 non-manifold edges** and an outward face-normal sign - identical to the topology
the committed body-mesh penetration report records for the Unity `Body` renderer (which removes the same
220 skirt triangles).

Rest-pose exact winding numbers at probes, against the recorded numbers:

| probe | prototype | recorded |
| --- | --- | --- |
| hips joint | 1.66 | 1.86 |
| 35 % down the right thigh | 1.25 | 1.69 |
| chest + 5 cm | 1.93 | 1.95 |
| 0.5 m right of the hips | -0.005 | -0.04 |
| 0.2 m in front of the hips | -0.125 | -0.10 |
| top sub-mesh alone at the thigh | 0.25 | 0.25 |
| 0.118 m below the lowest hem vertex | 0.121 | 0.13 |

The hips and thigh probes differ only because the record does not give their coordinates
(ours sit on the bone axis); chest, outside, top-only and hem match. The mesh and the
winding implementation are therefore the same objects the committed numbers came from.

### 2.2 Sample sets

All on the rest pose, 109,326 points in total, each with its exact whole-mesh generalized
winding number as the reference (inside = winding > 0.5):

| kind | n | what it is | winding > 0.5 |
| --- | --- | --- | --- |
| 0 | 9,900 | body-mesh penetration skirt lattice: 45 barycentric points on each of the 220 rest skirt triangles (8 subdivisions) | 8 |
| 1 | 39,600 | the same lattice, four times, each point jittered 0-50 mm in a random direction | 409 |
| 2 | 19,800 | the lattice, twice, jittered 0-15 mm | 92 |
| 3 | 40,000 | uniform in the skirt bounding box expanded by 0.2 m (x -0.72..0.72, y 0.23..1.29, z -0.68..0.63) | 1,621 |
| 4 | 26 | hem and bowl probes: 0.01-0.20 m below the lowest hem boundary vertex, 0.118 m below the 12 lowest hem vertices, 0.05 m inward from hem vertices at hem height (winding 0.477-0.489), the lowest hem vertex | 0 |

The accuracy measurements are **rest pose only**: the committed reports hold per-frame
counts, not baked deformed meshes, so the in-motion evidence is the committed report numbers
(section 3.3) and the rest-pose samples stand in for the volume the skirt moves in.

### 2.3 The prototype

A single-threaded .NET 8 console (SDK 8.0.134) that re-implements the parts of the metric
that do not need Unity, with the same choices as the Editor code: 24 Fibonacci rays
`y = 1 - 2 (r + 0.5)/N`, `theta = r * 2.39996323`; BVH median split on the longest centroid
axis, 8-triangle leaves; Moller-Trumbore ray crossings; Ericson closest point; the `atan2`
winding sum; a weld at 0.1 mm. The field variants:

- **sdf-nb** - Fuhrmann's narrow band: each triangle's prism of half-thickness 2 cells
  (`eps = 2 h`), grid points signed by the triangle face normal, the smallest absolute
  value wins; cells the band did not fill are flood-filled from the grid boundary through
  face-adjacent unfilled cells, unreached cells are inside. (Band 2 cells at every
  resolution.)
- **sdf-full** - every cell centre gets the nearest triangle (BVH) and the interpolated
  vertex-normal sign: the signed distance everywhere.
- **inclusion** - a cell is a surface cell when its centre is within 0.866 h of a triangle
  (the triangle-intersected cell); the rest is flood-filled through non-surface cells from
  the boundary; unreached cells are internal; a sample in a surface or internal cell is
  inside.
- **bone-local** - 64 per-bone fields at 5 mm: triangles are assigned to the bone that owns
  the majority of their three dominant-weight vertices; the field is built in that bone's
  rest frame (the glTF inverse bind matrices), and a sample is inside when any field is
  negative. 64 of 152 joints carry body triangles (dominant weight mean 0.827, min 0.282).
  No flood fill: an unfilled cell is outside, as a collision shape needs only the band.

The prototype is scratch (not committed). Its timings are .NET 8 JIT on the same machine as
the Editor; the Editor measured 0.6-1.2 s per frame for the vote where the prototype takes
147 ms, so the Editor is **4-8x slower for this code**; scale prototype times by that when
comparing with Editor wall time.

## 3. Accuracy

### 3.1 The band table (the main result)

Percent of samples each method calls **inside**, by the exact winding number of the sample
(kinds 0-3, 108,962 samples; the probe points are excluded). Winding is the reference; the
rows are the answer to "what does the mesh really say here" and the columns say what each
method does with it.

| winding band | n | vote24 | vote8 | sign | sdf-nb 20 mm | sdf-nb 10 mm | sdf-nb 5 mm | sdf-full 10 mm | incl 20 mm | incl 10 mm | bone-local 5 mm |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| [0.00, 0.25) | 92,095 | 0.0 % | 0.0 % | 10.1 % | 2.7 % | 1.1 % | 0.4 % | 11.9 % | 2.9 % | 1.1 % | 1.1 % |
| [0.25, 0.50) | 1,710 | 1.1 % | 0.6 % | 79.2 % | 65.4 % | 43.1 % | 28.8 % | 76.9 % | 43.3 % | 20.2 % | 46.4 % |
| [0.50, 0.75) | 776 | 85.8 % | 61.7 % | 81.7 % | 73.3 % | 74.2 % | 76.9 % | 74.2 % | 75.0 % | 50.4 % | 83.4 % |
| [0.75, 1.00) | 223 | 100.0 % | 100.0 % | 62.3 % | 57.0 % | 59.2 % | 60.1 % | 59.2 % | 93.7 % | 56.5 % | 69.1 % |
| [1.00, 1.25) | 414 | 100.0 % | 100.0 % | 99.3 % | 90.1 % | 94.9 % | 80.4 % | 94.9 % | 54.6 % | 29.7 % | 75.8 % |
| [1.25, 1.50) | 206 | 100.0 % | 100.0 % | 98.1 % | 87.9 % | 94.2 % | 67.5 % | 94.2 % | 40.8 % | 25.2 % | 67.5 % |
| [1.50, 2.00) | 511 | 100.0 % | 100.0 % | 99.0 % | 91.6 % | 98.0 % | 50.1 % | 97.5 % | 32.1 % | 17.4 % | 49.5 % |

What the bands mean on this mesh: [0.25, 0.50) is the blouse bowl and the air under the hem
(a skirt sample there sees one wall of the open bowl: winding 0.25-0.50); [0.50, 0.75) is
the top of the bowl band (winding 0.49-0.58 in motion in the body-mesh penetration record); [0.75, 2.00)
is inside the body skin and inside both shells (the record: 1.2-1.9).

Read the table by row:

- **vote24** is 0 % inside below 0.25, 1.1 % in the bowl, 85.8 % in 0.50-0.75 and 100 %
above 0.75. Its errors are confined to the two ambiguous bands.
- **vote8** halves the 0.50-0.75 sensitivity (61.7 %) and outside that band matches vote24 -
its 13.9 % false-negative total is all from this band and from the truth threshold.
- **sign** (nearest surface normal): 79.2 % inside the bowl where the truth is outside
(1,354 false positives on that band alone), and 62.3 % inside in 0.75-1.00 where the truth
is inside: it is wrong in both directions at the open edges.
- **sdf-nb** gets the bowl wrong at every resolution (65 % at 20 mm; 43 % at 10 mm; 29 % at
5 mm) and its inside rate for the true-inside bands (1.0-2.0) falls with the resolution
(94.9 % at 10 mm, 50-80 % at 5 mm) because the thinner band no longer seals the mesh's
openings: the flood fill reaches the interior and calls it outside. Finer does not buy
accuracy; it trades it.
- **sdf-full** is the same as the sign test with interpolation: 11.9 % inside below 0.25
(the bowl false positives) and 97.5 % of the deep inside band.
- **inclusion** has no inside cells to classify with (internal 0.0 % of the grid at 20 mm and
10 mm) - the flood fill through non-surface cells reaches the whole interior because the
surface is not closed. Its answers are mostly "surface cell" near the mesh (93.7 % at
20 mm in 0.75-1.00) and "outside" everywhere else (17.4 % at 1.50-2.00 at 10 mm).
- **bone-local** (rest frame, 5 mm): 46.4 % in the bowl band (one wall of the patch, half
the time) and only 49.5 % of the true-inside band, because a band-only classification does
not claim deep interior. As a collision shape it covers the surface; as a classifier it is
remarkably thin.

### 3.2 False positives and negatives against winding > 0.5

All 109,326 samples (kinds 0-4), reference = exact winding > 0.5:

| method | true positives | false positives | false negatives | false-positive rate | false-negative rate |
| --- | ---: | ---: | ---: | ---: | ---: |
| vote24 | 2,020 | 19 | 110 | 0.018 % | 5.2 % |
| vote8 | 1,833 | 10 | 297 | 0.009 % | 13.9 % |
| sign | 1,892 | 10,746 | 238 | 10.0 % | 11.2 % |
| sdf-nb 20 mm | 1,718 | 3,800 | 412 | 3.5 % | 19.3 % |
| sdf-nb 10 mm | 1,796 | 1,920 | 334 | 1.8 % | 15.7 % |
| sdf-nb 5 mm | 1,459 | 1,000 | 671 | 0.9 % | 31.5 % |
| sdf-full 10 mm | 1,793 | 12,418 | 337 | 11.6 % | 15.8 % |
| inclusion 20 mm | 1,265 | 4,412 | 865 | 4.1 % | 40.6 % |
| inclusion 10 mm | 781 | 1,995 | 1,349 | 1.9 % | 63.3 % |
| bone-local 5 mm | 1,507 | 1,927 | 623 | 1.8 % | 29.2 % |

By sample set, the three pure classifiers (false-positive rate / false-negative rate):

| set | n | vote24 FP / FN | vote8 FP / FN | sign FP / FN |
| --- | ---: | --- | --- | --- |
| 0 rest lattice | 9,900 | 0 / 100 % (8 true-inside) | 0 / 100 % | 5.0 % / 75 % |
| 1 jitter 0-50 mm | 39,600 | 0.026 % / 12.7 % | 0.018 % / 39.1 % | 17.0 % / 2.7 % |
| 2 jitter 0-15 mm | 19,800 | 0.030 % / 10.9 % | 0.005 % / 39.1 % | 16.3 % / 0 |
| 3 uniform box | 40,000 | 0.008 % / 2.5 % | 0.005 % / 5.7 % | 0.94 % / 13.6 % |
| 4 hem probes | 26 | 0 / 0 | 0 / 0 | 30.8 % / 0 |

The rest-lattice row is the only odd one: the 9,900 rest skirt-lattice points lie on the
surface that was removed from the body mesh (open air at the hem), and 8 of them have a
winding above 0.5; the vote calls all 8 outside. The 26 hem probes all have winding 0.08-0.49
(outside) and the vote calls all 26 outside; the nearest-normal sign calls 8 of them inside.

### 3.3 The known cases

**The open blouse hem.** The prototype reproduces the body-mesh penetration lesson: straight below the
lowest hem boundary vertex the winding is 0.121 at 0.118 m, and the nearest-normal sign
test calls the samples from 0.01 to 0.118 m below the hem inside while the 24-ray vote gives
0.17 (0.01 m), 0.17 (0.03), 0.17 (0.06), 0.08 (0.09), 0.04 (0.118), 0.04 (0.15), 0 (0.20)
- all outside. Six points 0.05 m inward from the hem at hem height have winding 0.477-0.489
and the vote 0.46-0.50 (all outside by the > 0.5 threshold; three exactly 0.50, so the
margin is zero there); the sign test calls two of the six inside. This is the band where a
single-vote metric has no margin; nothing in the band table improves it except exact
winding.

**The pelvis region.** `parkour`: 56,595 inside samples over 411 frames (26,076 pinned,
30,519 free), 24,693 deeper than 1 cm, 5,164 deeper than 2 cm, 260 frames with inside
samples, worst 0.0631 m at frame 312 (winding 1.887), worst pinned 0.0625 m at 313; solve
mean 37.9 ms/frame. The winding of these samples lies in the 1.50-2.00 band, where vote24
is 100 % inside: the detector has no trouble with the pelvis, the 0.095 m hips capsule does
not cover the 0.164 m pelvis mesh (section 2.5).

**The lying pose.** `pose_puppet`: 449,968 inside samples over 229 frames (84,017 pinned,
365,951 free; 202 frames), 221,802 deeper than 1 cm, 43,716 deeper than 2 cm, worst 0.0456 m
at frame 110 (winding 1.700), worst pinned 0.0384 m at 45; solve mean 46.8 ms/frame. The
clip puts the body 0.408 m below the floor at frame 51 and the torso, back and
pelvis have no capsule at all: the proxy metric reports 0 on this clip while the body mesh
reports the largest count of the eight. The samples are in the 1.50-2.00 band; vote24 is
100 % inside.

**The blouse bowl in motion.** In the record, 216 samples inside the top's bowl at
`moving_chair` frame 112 (winding 0.50, skin winding 0.00 there). In the 0.50-0.75 band the
vote is 85.8 % inside: the majority of such samples are counted as body-mesh penetration
even though the exact winding is at the threshold. This is the least well-defined class in
the metric and the one where the methods disagree most.

### 3.4 What this says about the body-mesh penetration metric

- **Cost stands.** The vote is the right side of the accuracy/cost trade. Exact winding for
all 9,900 samples would cost 1,735 ms per 9,900 in the prototype - 12x the vote (147 ms) and
a 4-8x Editor factor on top, about 7-14 s per frame: two to four hours across the eight
clips against the measured 0.6-1.2 s/frame. The metric's design (vote for all samples,
exact winding only at the worst sample) is the measured optimum of the options here.
- **24 directions are justified.** 8 directions gives 13.9 % false negatives against winding
> 0.5 (39 % on the jittered skirt samples); 24 gives 5.2 % (12.7 %).
- **Reading the numbers: three clips have a worst-sample winding below 0.5.**
`bodyMeshSurfaceWorstWinding` in the committed reports is 0.48999 (`moving_chair`, worst
sample frame 265), 0.43590 (`sit_on_floor`, frame 0) and 0.43765 (`stand_up`, frame 57),
against 1.20-1.89 for `arms_crossing`, `hand_on_thigh`, `parkour` and `pose_puppet`. At the
single worst sample of three clips the independent check disagrees with the vote (which
called it inside, mean > 0.5; exact winding < 0.5). Those worst samples are blouse-bowl
samples, not skin; the depths (0.035, 0.020, 0.021 m) should be read as "inside the bowl
band" rather than as a penetration of the body skin.
- **The metric's inside is the vote's inside, not winding > 0.5.** In 0.50-0.75 the vote
calls 85.8 % inside (110 of 776 below vote 0.5: those are the 5.2 % "false negatives");
below 0.25 it calls 0 % inside and above 0.75 it calls 100 %. Keep the wording "inside when
the 24-ray vote is above 0.5" rather than "inside when the winding is above 0.5", and keep
reporting the winding band at the worst sample.
- **No committed number is wrong** by any of this; the metric's topology constants, rest-pose
probes and known cases reproduce exactly (section 2.1).


## 4. Cost, memory and the comparison table

### 4.1 The comparison table

| method | accuracy on this mesh | robustness | memory | per-frame cost (prototype, .NET 8) | as the validation metric | as a runtime collider | Burst/Jobs |
| --- | --- | --- | --- | --- | --- | --- | --- |
| `SkinnedMeshRenderer.BakeMesh` | input, not a classifier | main-thread Unity API; always CPU skinning; snapshot computed offscreen; `updateWhenOffscreen` false also disables animation updates | one Mesh + 1 world copy of the vertices | not measured (Unity API) | mandatory input of the metric | not a collider | Unity API only |
| triangle point-in-mesh: 24-ray algebraic vote + BVH | FP 0.018 %, FN 5.2 % vs winding > 0.5; 100 % above 0.75, 0 % below 0.25; 85.8 % in 0.50-0.75 | best measured; fails only in the open 0.50-0.75 bowl band | BVH over 10,774 triangles (2N node arrays) + 9,900 sample positions | BVH build 9.2 ms, vote 147 ms, depth 24 ms, + winding 1.7 s for one sample | **chosen** | would need a closed proxy; 24 rays per particle is too much per step | plain arrays, Burst-able; currently Editor C# |
| generalized winding number (exact) | exact | exact for any oriented triangle set, closed or not | none beyond the mesh | 1,735 ms per 9,900 samples = 12x the vote | reference at the worst sample (as now) | too slow per query | Burst-able but atan2-bound |
| signed distance field: narrow band (Fuhrmann) | bowl 65 % (20 mm) / 43 % (10 mm) / 29 % (5 mm) inside; FP 3.5 -> 0.9 %; FN 19 -> 31.5 % | sign from the nearest face normal (the hem lesson); the band must seal every opening or the flood leaks | 0.9 MB (20 mm), 6.5 MB (10 mm), 48.7 MB (5 mm) | build 165 / 206 / 367 ms; query 0.06 ms per 9,900 | no improvement over the vote | rebuild every frame: 206 ms at 10 mm is 5x the 34-46 ms solver | raster build is parallel per triangle (min-atomic); query trivial |
| signed distance field: full grid (nearest triangle + vertex normal sign) | bowl 76.9 % inside; FP 11.6 %, FN 15.8 % | same sign failure as the sign test | 5.2 MB at 10 mm (1.36 M cells) | build 2,177 ms at 10 mm | no | no | nearest query per cell is BVH-bound |
| inclusion field (ElBadrawy) | internal cells 0.0 % (20 mm) / 0.0 % (10 mm); FN 40.6 / 63.3 % | assumes a closed surface; the flood leaks through 222 boundary edges and 20 components | 0.2 MB (20 mm) / 1.3 MB (10 mm) byte grid | build 16 / 22 ms; query 0.05 ms per 9,900; incremental update not measured | no | no on this mesh | byte grid, Burst-able |
| bone-local (64 per-bone fields at 5 mm, rest frame) | FP 1.8 %, FN 29.2 %; 49.5 % of the deep inside band (band only); bowl 46.4 % | rigid patches open at joints; skinning blends 4 bones; current capsules 75.1 % vertex coverage | 1.75 M cells, 6.7 MB | build once 325 ms; 3.3 ms per 9,900 queries | no (does not follow the pose) | the viable class; capsules are its simplest form | Burst-able; Obi colliders are Burst today |

Obi's `ObiDistanceField` (ASDF) is the full-grid-like variant with an octree and pseudo-normal sign;
its sampling is implemented in the Burst and Compute backends
(`BurstDistanceField.cs` contact job), so the runtime plumbing for a static
field exists - what is missing is a deforming source and a sign that survives the bowl.

### 4.2 The prototype cost table

| what | measurement |
| --- | --- |
| BVH build over 10,774 triangles (median split, leaf 8) | 9.2 ms (mean of 100) |
| 24-ray vote, 9,900 samples | 147 ms (14.9 us/sample); 8-ray: 41 ms; nearest: 24.3 ms; sign+nearest: 23.7 ms |
| exact winding | 19,158 ms for 109,326 samples = 1,735 ms per 9,900 samples |
| sdf-nb 20 mm | 195,360 cells, 16.3 % filled, 0.9 MB, build 165 ms |
| sdf-nb 10 mm | 1,362,240 cells, 10.4 % filled, 6.5 MB, build 206 ms |
| sdf-nb 5 mm | 10,205,256 cells, 7.0 % filled, 48.7 MB, build 367 ms |
| sdf-full 10 mm | 1,362,240 cells, 5.2 MB, build 2,177 ms |
| inclusion 20 mm | 206,925 cells, surface 3.7 %, internal 0.0 %, 0.2 MB, build 16 ms |
| inclusion 10 mm | 1,404,760 cells, surface 2.4 %, internal 0.0 %, 1.3 MB, build 22 ms |
| bone-local 5 mm | 1,745,050 cells, 6.7 MB, build 325 ms, 3.3 ms per 9,900 queries (62.8 fields tested per sample) |
| field queries | sdf-nb 10 mm 0.06 ms per 9,900; inclusion 10 mm 0.05 ms per 9,900; vote24 in the same run 157 ms |

The prototype numbers are .NET 8 JIT, single thread. The Editor measured 0.6-1.2 s/frame for
the vote against 147 ms here (4-8x).

### 4.3 As the per-frame validation metric, for the eight clips

The eight clips total 1,255 frames (4 scenarios x 61, walk 91, moving_chair 280, parkour 411,
pose_puppet 229):

| method | per frame (prototype) | Editor equivalent (x4-8) | eight clips |
| --- | ---: | ---: | ---: |
| current vote + depth + 1 winding (measured) | 176 ms + winding | 0.6-1.2 s | 12-25 min (measured: parkour 11 min 19 s) |
| exact winding on all 9,900 samples | 1,735 ms | 7-14 s | 2.4-4.9 h |
| sdf-nb 10 mm rebuilt every frame | 206 ms + 0.06 ms | 0.8-1.6 s | 17-34 min |
| sdf-nb 5 mm rebuilt every frame | 367 ms | 1.5-2.9 s | 31-61 min |
| inclusion field 10 mm rebuilt every frame | 22 ms | 0.1-0.2 s | 2-4 min |
| bone-local, built once | 3.3 ms queries | 0.03 s | negligible |

The point of the metric is the true-inside bands, where the vote is exact (100 % above 0.75).
No field variant gets those bands right without a closed proxy, and the two that are cheap
(inclusion, bone-local) are cheap precisely because they do not solve inside/outside (the
inclusion field has no internal cells; the bone-local field stops at its band). A cheap
replacement metric does not exist in this list.

## 5. What a runtime collider would need

The collision study's experiment 6 named the blockers: the body mesh is not
watertight (222 boundary edges, 40 non-manifold edges, 20 components), the top is an open
bowl, the body deforms every frame, and the mesh measurement already costs 0.6-1.2 s/frame.
The measurements here quantify what each candidate would cost as the solver's collision
representation (the solver budget is 34-46 ms/frame mean, bar 50 ms):

- **Distance field of the posed mesh, rebuilt per frame.** 206 ms at 10 mm (1.36 M cells,
6.5 MB) before any query in the prototype; in the Editor 0.8-1.6 s per frame. That is
5-40x the solver's whole frame, so a per-frame rebuild of the field is out even before the
accuracy question. A coarser 20 mm field is 165 ms and 195 k cells but its bowl inside rate
is 65 % (vs 43 % at 10 mm) and its band still seals openings only by thickness. And Obi's
ASDF build (octree, 8 corner distances + 10 error samples per node through a BIH) is not
cheaper than this raster - it was designed as a one-time asset build.
- **Inclusion field as the collider.** 16-22 ms to build and a 0.05 ms lookup are
attractive, but with no internal cells on this mesh (0.0-0.1 % of the grid) a particle test
can only ever hit a surface cell; that is a 1-2 cell thick shell of ~2.4-3.7 % of the grid,
not an inside test, and the incremental update the paper describes was not implemented or
measured here.
- **Bone-local fields.** 64 fields, 6.7 MB, built once in 325 ms at 5 mm in the rest frame,
3.3 ms per 9,900 queries for the union (62.8 fields examined per sample - the per-bone
bounding box test is nearly free, and 1,848 particles would be ~0.6 ms per pass). The cost
fits the solver. The physics does not: a per-bone field is rigid, the skin blends up to
four bone transforms, and the patches cut at the joints. It is the right class only in its
simplest form - primitives on the bone axes.
- **The capsules are already a bone-local representation**, and the measured gap is
coverage, not shape: 75.1 % of the proxied vertices inside the 11 capsules, the pelvis
0.164 m wide against a 0.095 m capsule, the torso and the back with no capsule (collision-proxy calibration
section 2.5). Every clip whose worst depth is in the unambiguous winding band (parkour
1.887, pose_puppet 1.700, arms_crossing 1.22, hand_on_thigh 1.20) is a coverage gap the
detector saw correctly.

So the next step for the runtime side is not a better representation of the mesh surface;
it is a better distribution of the primitives that stand for it, fitted from the mesh and
checked against the body-mesh metric. Section 6 proposes that as a reusable character
collision profile.

## 6. Proposed experiment: a reusable character collision profile

**Idea.** A per-character, committed collision profile: for every humanoid bone, a short
list of simple closed primitives in that bone's local frame (capsules, boxes, optionally
convex hulls), fitted once from the character's rest-pose mesh, with the fit numbers and the
coverage recorded. The rig loads the profile instead of its hand-set 11 capsules. Nothing in
this section is implemented here; it is the experiment to run next.

**Profile content (proposal).**

- one record per humanoid bone (the VRM humanoid names are the keys), each a list of:
  - capsule: endpoints on the bone axis (or off it), radius;
  - box: centre, half extents, rotation in the bone frame;
  - optional convex hull: vertices in the bone frame.
- per primitive: thickness / contact offset (the existing `ObiCollider.Thickness`);
- per primitive: the mesh evidence it was fitted from - vertex count, radial p50 / p95 /
  max, and the share of those vertices inside the primitive;
- a coverage summary: body vertices inside some primitive / all body vertices (the body-mesh penetration
  recorded baseline: 75.1 % for the 11 capsules, 89.1 % adding the 9 rejected proxies);
- the mesh the profile was fitted to: fixture name, triangle count, weld cell, and the
  rest-pose mesh hash.

**Fit procedure.** Assign each vertex to its dominant bone (largest skin weight). For a limb
segment, take the bone axis from the rest skeleton and the radial distance of that
dominant-bone vertex set; the capsule radius is the p95 (which the recorded sweep already
tried: thigh p95 0.084 m was measured worse than 0.092 m, so the radius has to be chosen
against the metric rather than by rule). Where the skeleton has no bone for a region (the
pelvis, the chest, the back), add a primitive on the nearest parent bone (hips, chest) sized
from the mesh - e.g. a pelvis capsule between the hip joints, or a pair of lateral capsules,
sized from the measured 0.164 m pelvis span without engulfing the lap (the recorded full
pelvis capsule collapsed the pose_puppet drape to 6.31 % / 39.69 %, which is the guard).
The open blouse bowl is deliberately left without a collider: the skirt is legitimately
inside the bowl, and a collider there would fight it.

**Validation.** The body-mesh metric is the acceptance gate: fit and compare on the same
eight clips at fixed solver settings - `bodyMeshSurface*` counts, depths, winding and frames
per clip, with the proxy metric, the drape fractions, the edge stretch and the solve-time
bar as guards, exactly as the collision-proxy calibration experiment list specifies. Because every primitive is
closed and bone-local, a collider can only be too small or too large, never open or
ambiguous; the winding number at the metric's worst sample says which winding band the
remaining penetration is in.

**Steps / numbers to collect.**

1. Fit the profile for humanis-default from the rest mesh; report the per-bone vertex
   coverage against the 11-capsule 75.1 % baseline (target: cover the pelvis and torso
   vertices the current set misses before touching the limbs).
2. Add only the pelvis and torso primitives first (the collision-proxy calibration experiment 1) and run the
   clips: expect `parkour` frame 312-316 and `pose_puppet` to fall, watch the drape guard.
3. Replace the whole capsule set with the profile and re-run; compare per clip.
4. Only if body-mesh penetration remains where the profile's primitives do cover the
   surface (i.e. the residual is not a coverage gap), consider a per-bone field or an SDF
   - and then with the numbers above (condition 5.7 ms/frame queries for 1,848 particles,
   not a per-frame rebuild).

**What not to build (measured dead ends).** A per-frame-rebuilt SDF of the skinned mesh
(206 ms before queries, bowl inside rate 43 % at 10 mm); an inclusion field on this mesh
(no internal cells); `ObiDistanceField` on a `MeshCollider` of the body mesh (static, and
the pseudo-normal sign fails at the open hem as the nearest-normal test does).

## 7. Sources

- Unity manual: `SkinnedMeshRenderer.BakeMesh` (6000.3): vertices relative to the renderer
  Transform; compensates the Transform position and rotation; snapshot computed even when
  `updateWhenOffscreen` is false and the renderer offscreen; skinning always on the CPU.
  `SkinnedMeshRenderer.updateWhenOffscreen`: disabling also disables updating animations.
- A. Fuhrmann, G. Sobottka, C. Gross, *Distance Fields for Rapid Collision Detection in
  Physically Based Modeling*, GraphiCon 2003 - oriented triangle prism narrow band, sign
  from the face normal, not closed, envelope.
- A. A. ElBadrawy, E. E. Hemayed, M. B. Fayek, *Rapid collision detection for deformable
  objects using inclusion-fields applied to cloth simulation*, Journal of Advanced Research
  (2012), doi:10.1016/j.jare.2011.07.006 - cell inclusion property (internal / external /
  zero), vertex-cell registration, update through triangle planes.
- M. Muller, B. Heidelberger, M. Hennix, J. Ratcliff, *Position Based Dynamics*, 2007;
  M. Macklin, M. Muller, N. Chentanez, *XPBD: Position-Based Simulation of Compliant
  Constrained Dynamics*, 2016 - compliance alpha~ = alpha / h^2.
- Obi 7.2 (local, git-ignored): `Scripts/Common/DataStructures/ASDF/ASDF.cs` (octree build,
  angle-weighted normals, `maxError` 0.01, `maxDepth` 5), `Scripts/Common/Collisions/ObiDistanceField.cs`
  (built from `MeshCollider` vertices and triangles),
  `Scripts/Common/Backends/Burst/Collisions/BurstDistanceField.cs` (job sampling).
- body-mesh penetration record: [docs/validation/unity-visual.md](../validation/unity-visual.md), section
  "Actual body-mesh penetration and the residual frames", and the committed
  `docs/validation/unity-visual/*.sequence-report.json`.
- [docs/research/obi-collision-architecture.md](obi-collision-architecture.md),
  sections 2.5 and 4 (experiment 6 blockers).

*The prototype (a .NET 8 console: mesh extraction, BVH and ray vote, winding, narrow-band and
full-grid distance fields, inclusion field, bone-local fields) is scratch and is not
committed; the numbers above are its output on the humanis-default `Body` mesh.*
