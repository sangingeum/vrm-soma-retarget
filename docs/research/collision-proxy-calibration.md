# Collision proxy calibration: capsule fit, overlaps and the character collision profile

Research note for the collision-proxy question: how well do the rig's eleven body capsules fit the
animated character mesh, which capsule-capsule overlaps are structural and which are pose-driven,
how should the proxies be calibrated, and what should a character-independent collision profile
look like? It changes no production code. Companion to
[the Obi 7.2 collision study](obi-collision-architecture.md) and
[the skinned-mesh collision note](skinned-mesh-collision-detection.md).

**Sources.** The rig source (`ObiSkirtClothRig.cs`), the committed `sequence-report.json` files in
`docs/validation/unity-visual/`, the body-mesh penetration record in
[`docs/validation/unity-visual.md`](../validation/unity-visual.md), and a scratch measurement
prototype (not committed) that re-implements the rig's geometry offline. The prototype reads the
`Body` mesh and skin from `fixtures/humanis-default/humanis-default.vrm` and the eight committed
clip poses (`<character>.expected.json`: walk 91 frames, pose_puppet 229, moving_chair 280,
parkour 411, and the four scenarios at 61 each = **1,255 frames**), and skips the cloth solve: it
measures the mesh vertices, not the 9,900 cloth-surface samples, so every sample-level number below
is quoted from the committed reports and not recomputed.

**The offline model is the same model, verified against the rig.** It reproduces the rig's own
numbers on five independent checks:

| check | rig value | offline prototype |
| --- | --- | --- |
| rest limb mesh extents (`limbMeshExtents`) | hips 363 verts 0.114 / 0.178 / 0.211 m; thigh 184 verts 0.063 / 0.084 / 0.090 m; lower leg 299 verts 0.032 / 0.070 / 0.085 m; ... | identical to 0.001 m for all eleven bones |
| rest coverage of the 2,869 proxied vertices by any capsule | 2,155 / 2,869 = **75.1 %** | 2,155 / 2,869 = 75.1 % (all 19 per-bone counts match `proxyCoverageByBone`) |
| the joint/palm/pelvis proxy pelvis proxy (Hips-dominant vertices in the central band) | 105 verts, radial median 0.068, p95 0.101, max 0.164 m | 105 verts, 0.068 / 0.101 / 0.164 m |
| capsule-capsule intersections on every recorded body-mesh frame | 725 frames, 8,376 pair values | 0 mismatches, worst difference 0.000 m after rounding to 1 mm |
| `pose_puppet` frame 51 body-mesh minimum y | 0.408 m below the floor | -0.408 m |

One caveat carried throughout: the body mesh is the `Body` renderer's 10,774 triangles and 6,642
vertices with the skirt's 220 triangles removed, and "dominant-bone vertices" means the vertices
whose largest skin weight is on that bone. The `Body` mesh's four sub-meshes are body skin 7,732,
top 1,902, shoes 760 and hair back 380 triangles; the top includes the blouse, which behaves as an
open bowl (section 2.5 of the Obi note) and is deliberately not a collision target.

## 1. Capsule fit from the animated mesh

### 1.1 Method

For each frame the humanoid joint world positions come from the clip data; the body mesh vertices
are skinned with the rest skin weights and inverse bind matrices; for each of the eleven capsule
bones the radial distance of every dominant-weight vertex to the posed bone segment is measured
(clamped to the segment, parameter `t` along it, 0.1-t bins). The capsule endpoints are the rig's:
`hips` Hips->Spine, `upperLeg` at 12 % of the thigh below the hip joint to the lower leg, `lowerLeg`
to the foot, `upperArm` to the lower arm, `forearm` to the hand, `hand` to the middle-finger
proximal. Two coverage definitions are kept apart because the rig mixes them:

- **geometric radius** `r` - the radius the proxy *penetration* metric tests (`clearance = distance -
  collider.Radius`, radius only, thickness ignored);
- **effective radius** `r + t` - the surface the Obi solver actually collides against
  (`ObiCollider.Thickness` is added in the narrowphase, so a resting particle sits at
  `r + t + 4 mm` from the axis).

"Over-cover depth" is `(r + t) - distance` for vertices inside the effective capsule: how far the
collision surface sits outside the mesh vertex. "Under-cover" is the opposite, `distance - (r + t)`.

### 1.2 Radial fit per bone, rest and over the eight clips

Rest columns are the rest pose; posed columns are the distribution of the per-frame p95 and the
per-frame maximum over all 1,255 frames (min / median / max of those per-frame values).

| bone | verts | rest p50 / p95 / max | posed p95 (min/med/max) | posed max (min/med/max) | radius | thickness | eff. radius | worst posed max - eff |
| --- | ---: | --- | --- | --- | ---: | ---: | ---: | ---: |
| hips | 363 | 0.114 / 0.178 / 0.211 | 0.165 / 0.177 / 0.179 | 0.210 / 0.211 / 0.211 | 0.095 | 0.002 | 0.097 | **+0.114** |
| leftUpperLeg | 184 | 0.063 / 0.084 / 0.090 | 0.081 / 0.084 / 0.084 | 0.084 / 0.088 / 0.090 | 0.092 | 0.002 | 0.094 | -0.004 |
| rightUpperLeg | 184 | 0.063 / 0.084 / 0.090 | 0.081 / 0.084 / 0.084 | 0.084 / 0.088 / 0.090 | 0.092 | 0.002 | 0.094 | -0.004 |
| leftLowerLeg | 299 | 0.032 / 0.070 / 0.085 | 0.069 / 0.069 / 0.070 | 0.085 / 0.085 / 0.085 | 0.050 | 0.006 | 0.056 | **+0.029** |
| rightLowerLeg | 299 | 0.032 / 0.070 / 0.085 | 0.069 / 0.069 / 0.070 | 0.085 / 0.085 / 0.085 | 0.050 | 0.006 | 0.056 | **+0.029** |
| leftUpperArm | 229 | 0.041 / 0.064 / 0.074 | 0.058 / 0.059 / 0.064 | 0.062 / 0.065 / 0.075 | 0.045 | 0.033 | 0.078 | -0.003 |
| rightUpperArm | 229 | 0.041 / 0.064 / 0.074 | 0.057 / 0.060 / 0.064 | 0.062 / 0.065 / 0.076 | 0.045 | 0.033 | 0.078 | -0.002 |
| leftLowerArm | 273 | 0.029 / 0.062 / 0.066 | 0.062 / 0.062 / 0.062 | 0.066 / 0.066 / 0.066 | 0.032 | 0.036 | 0.068 | -0.002 |
| rightLowerArm | 273 | 0.030 / 0.064 / 0.068 | 0.063 / 0.064 / 0.064 | 0.068 / 0.068 / 0.068 | 0.032 | 0.036 | 0.068 | 0.000 |
| leftHand | 92 | 0.024 / 0.037 / 0.039 | 0.036 / 0.037 / 0.038 | 0.038 / 0.039 / 0.042 | 0.039 | 0.002 | 0.041 | +0.001 |
| rightHand | 93 | 0.024 / 0.037 / 0.039 | 0.037 / 0.037 / 0.038 | 0.038 / 0.039 / 0.040 | 0.039 | 0.002 | 0.041 | -0.001 |

What the table says:

* **The limbs move very little across the clips.** Per-bone p95 varies by at most 14 mm across the
  1,255 frames (hips 0.165-0.179; the other limb bones by <= 7 mm) and the max by at most 14 mm
  (upper arm, 0.062-0.076). A rest-pose fit plus a 1-2 mm
  margin already covers every frame; a per-frame adaptive radius buys nothing for the limbs.
* **Thigh, upper arm, forearm and hand are sized to the mesh maximum** (effective radius exceeds the
  worst posed max by 4, 2, 0 and -1 mm). The lower leg is **29 mm short** of the calf bulge
  (effective radius 0.056 against 0.085) - the one limb where the capsule visibly under-covers.
* **Hips covers 36 % of its 363 dominant vertices** (effective radius 0.097 against a median radial
  of 0.114). The region it is meant to cover is wider than a limb; see 1.4.

### 1.3 Coverage and over-cover depth

Per-frame vertices inside the geometric radius and inside the effective surface (per-frame fraction
over the bone's dominant vertices; mean with the range over 1,255 frames):

| bone | cover at radius r | cover at r + t | over-cover depth (r+t - distance) | worst under-cover | never covered (rest vertex, own capsule) |
| --- | --- | --- | ---: | ---: | ---: |
| hips | 0.33 [0.30, 0.40] | 0.36 [0.34, 0.43] | 0.013 median, 0.043 max | 0.114 | 203 / 363 |
| leftUpperLeg | 0.97 [0.95, 1.00] | 0.98 [0.97, 1.00] | 0.032 median, 0.082 max | 0.011 | 0 / 184 |
| rightUpperLeg | 0.97 [0.96, 1.00] | 0.98 [0.97, 1.00] | 0.032 median, 0.082 max | 0.011 | 0 / 184 |
| leftLowerLeg | 0.85 [0.85, 0.87] | 0.90 [0.90, 0.90] | 0.026 median, 0.040 max | 0.029 | 29 / 299 |
| rightLowerLeg | 0.85 [0.85, 0.87] | 0.90 [0.90, 0.90] | 0.026 median, 0.046 max | 0.029 | 29 / 299 |
| leftUpperArm | 0.69 [0.62, 0.75] | 1.00 [1.00, 1.00] | 0.040 median, 0.068 max | 0.000 | 0 / 229 |
| rightUpperArm | 0.69 [0.61, 0.74] | 1.00 [1.00, 1.00] | 0.040 median, 0.068 max | 0.000 | 0 / 229 |
| leftLowerArm | 0.61 [0.60, 0.62] | 1.00 [1.00, 1.00] | 0.039 median, 0.055 max | 0.000 | 0 / 273 |
| rightLowerArm | 0.58 [0.58, 0.59] | 1.00 [1.00, 1.00] | 0.038 median, 0.055 max | 0.000 | 1 / 273 |
| leftHand | 0.98 [0.97, 1.00] | 1.00 [0.98, 1.00] | 0.017 median, 0.035 max | 0.001 | 0 / 92 |
| rightHand | 0.98 [0.97, 1.00] | 1.00 [1.00, 1.00] | 0.017 median, 0.035 max | 0.000 | 0 / 93 |

Two different failures hide behind "the capsule covers the limb":

* **Radius vs effective radius (the offset question).** The upper arms and forearms are only 69 %
  and 61 % covered at the radius the proxy metric tests, and 100 % covered at the radius plus
  thickness. Their thickness (0.033 and 0.036 m) is what does the work, and it is what the proxy
  metric does not see: at any sample the proxy reads `distance - Radius`, while a resting cloth
  particle is held at `Radius + Thickness + 4 mm`. The same split runs through every coverage number
  in the report - a sample at the arm surface is 33-36 mm inside the collision surface but outside
  the geometric radius.
* **Over-cover of the circular shape.** A capsule fitted to the widest point leaves the typical
  vertex 32-40 mm inside the effective surface (thigh 32 mm, upper arm 40 mm, forearm 39 mm, lower
  leg 26 mm, hand 17 mm). The thigh capsule radius 0.092 is 2 mm over the thigh mesh radial maximum
  0.090; the circle's widest point only touches the mesh at one line, and the capsule shell sits up
  to 4 mm outside the visible thigh there. That 4 mm plus the 40 mm median slack is why the walk 14
  frame can report 153 free "proxy" samples against 39 real body-mesh samples: the samples are
  inside the capsule shell, outside the thigh.

### 1.4 Cross-sections along each bone

Maximum radial distance per 0.1-t bin (t = 0 at the head joint, 1 at the tail; values clamped to
the segment). "Rest" is the rest pose; "worst" is the maximum over the 1,255 frames for that bin.

| bone | rest bins | worst-over-frames bins |
| --- | --- | --- |
| hips | 0.211 / 0.145 / 0.148 / 0.150 / 0.169 / 0.185 / 0.150 / 0.102 / 0.132 / 0.160 | 0.211 / 0.173 / 0.169 / 0.170 / 0.182 / 0.185 / 0.185 / 0.163 / 0.153 / 0.161 |
| leftUpperLeg | 0.090 / 0.087 / 0.085 / 0.081 / 0.069 / 0.074 / 0.068 / 0.061 / 0.055 / 0.051 | 0.090 / 0.087 / 0.086 / 0.081 / 0.070 / 0.074 / 0.068 / 0.062 / 0.055 / 0.053 |
| leftLowerLeg | 0.059 / 0.070 / 0.084 / 0.085 / 0.079 / 0.075 / 0.060 / 0.050 / 0.044 / 0.043 | 0.059 / 0.070 / 0.084 / 0.085 / 0.079 / 0.075 / 0.060 / 0.050 / 0.044 / 0.044 |
| leftUpperArm | 0.073 / 0.074 / 0.053 / 0.064 / 0.061 / 0.060 / 0.061 / 0.062 / 0.058 / 0.065 | 0.075 / 0.073 / 0.065 / 0.063 / 0.060 / 0.060 / 0.061 / 0.063 / 0.060 / 0.065 |
| leftLowerArm | 0.062 / 0.062 / 0.056 / 0.061 / 0.064 / 0.066 / 0.065 / 0.062 / 0.054 / 0.066 | 0.062 / 0.062 / 0.056 / 0.061 / 0.064 / 0.066 / 0.065 / 0.062 / 0.054 / 0.066 |
| leftHand | 0.026 / 0.029 / 0.024 / 0.032 / 0.033 / 0.036 / 0.019 / 0.038 / 0.039 / 0.037 | 0.029 / 0.029 / 0.024 / 0.032 / 0.033 / 0.036 / 0.019 / 0.039 / 0.042 / 0.038 |

(Right-side bones match the left to 0-2 mm; the full precision table is in the prototype output.)
The shape of each limb is where the fit is decided: the thigh and lower leg are widest near the
proximal end (thigh 0.090 in the first bin, 0.051 in the last; calf 0.085 at bins 2-3), the upper
arm is widest in the first two bins (sleeve 0.073-0.075), and the forearm is nearly uniform
(0.054-0.066) - a single radius has to clear the first bins, so the distal half is over-covered.

### 1.5 Torso, pelvis and the uncovered regions

Vertex coverage by the eleven capsules, body mesh at rest (excess = `distance - (r + t)`, the
distance from the nearest collision surface):

| region | verts | inside radius r | inside r + t | excess median / p95 / max |
| --- | ---: | --- | --- | --- |
| proxied set (11 limb + 8 finger-proximal bones) | 2,869 | 2,155 (75.1 %) | 2,571 (89.6 %) | -0.026 / 0.024 / 0.085 |
| torso / neck / head / shoulders | 1,573 | 92 (5.8 %) | 257 (16.3 %) | 0.048 / 0.241 / 0.295 |
| feet / toes | 820 | 106 (12.9 %) | 122 (14.9 %) | 0.051 / 0.115 / 0.130 |
| finger detail + eyes | 922 | 22 (2.4 %) | 106 (11.5 %) | 0.026 / 0.042 / 0.045 |
| non-humanoid (skirt / hair / etc.) | 458 | 4 (0.9 %) | 35 (7.6 %) | 0.077 / 0.139 / 0.188 |

Per frame, as fractions over all 1,255 frames:

* the 2,869 proxied vertices are **76.9-78.3 %** inside the geometric radius and **91.4-92.4 %**
  inside the effective surface (min 89.6, max 94.4) - so the coverage rises slightly in motion;
* the 1,573 torso vertices are only **20.4-35.9 %** inside the effective surface (lowest on
  `pose_puppet` at 20.4 %, highest on `arms_crossing` at 35.9 %), with a median excess of 37 mm
  over the clips (range 11-50 mm) and a maximum of 0.295 m;
* all 6,642 vertices together: mean 50.7 % inside the effective surface (frame range 46.5-62.8 %).

**What a torso primitive would have to cover.** The torso bones' own radial profiles (dominant
vertices, distance to the bone axis, same convention as the limb extents):

| bone | verts | rest p50 / p95 / max | posed p95 (min/med/max) | posed max (min/med/max) |
| --- | ---: | --- | --- | --- |
| spine | 83 | 0.107 / 0.135 / 0.136 | 0.127 / 0.134 / 0.137 | 0.128 / 0.135 / 0.140 |
| chest | 290 | 0.093 / 0.110 / 0.115 | 0.105 / 0.107 / 0.111 | 0.114 / 0.115 / 0.123 |
| upperChest | 453 | 0.100 / 0.132 / 0.143 | 0.130 / 0.130 / 0.131 | 0.141 / 0.142 / 0.143 |
| neck | 140 | 0.036 / 0.058 / 0.058 | 0.057 / 0.059 / 0.060 | 0.057 / 0.060 / 0.061 |
| leftShoulder / rightShoulder | 98 each | 0.037 / 0.058 / 0.063 | 0.050 / 0.055 / 0.057 | 0.059 / 0.061 / 0.065 |

That is 0.11-0.14 m needed around the spine axis for the torso, with the caveat that the dominant
set includes the blouse (its open hem is in the mesh), so "cover the torso" is not the same goal as
"block the torso skin". The anisotropy in the rest pose (lateral vs sagittal, around the bone
head, in the hips frame): spine is +/-0.125 lateral and -0.131..-0.022 sagittal; chest +/-0.108 and
-0.108..+0.088; upperChest +/-0.132 and -0.101..+0.085. A single circular capsule therefore
over-covers the narrower direction by ~20-30 %.

**The pelvis.** The joint/palm/pelvis proxy pelvis measurement (Hips-dominant vertices within half a hip-joint
separation of the midline, t in [0,1] on the Hips->crotch axis) selects 105 vertices; across the
clips the same rest-selected 105 vertices read (distance to the posed Hips->crotch axis):

| quantity | rest | across frames (min / median / max) |
| --- | ---: | --- |
| median radial | 0.068 | 0.053 / 0.065 / 0.069 |
| p95 radial | 0.101 | 0.091 / 0.098 / 0.105 |
| max radial | **0.164** | 0.105 / 0.146 / 0.169 |

The 0.164 m figure is the single farthest vertex: the p95 of the same set is 0.101 m. Measured
against the existing hips capsule axis (Hips->Spine) instead, the same 105 vertices give the radius
sweep below - at rest and over sampled frames. The second column pair is the whole 363-vertex
Hips-dominant set.

| hips capsule radius R (with +0.002 thickness from 0.097) | pelvis band 105 inside, rest | pelvis band 105 inside, sampled frames (min/med/max) | hips-dominant 363 inside, rest |
| --- | ---: | --- | ---: |
| R = 0.095 (geometric radius) | 64.8 % | 59-87 % | 31.4 % |
| R = 0.097 | 74.3 % | 72 / 80 / 90 % | 34.2 % |
| R = 0.110 | 91.4 % | 90 / 93 / 96 % | 46.3 % |
| R = 0.120 | 95.2 % | 93 / 95 / 98 % | 55.1 % |
| R = 0.130 | 95.2 % | 95 / 96 / 100 % | 65.6 % |
| R = 0.145 | 95.2 % | 95 / 96 / 100 % | 78.5 % |
| R = 0.164 | 97.1 % | 97 / 98 / 100 % | 91.5 % |

So a radius of 0.11-0.13 reaches 93-96 % of the pelvis-band vertices; 0.164 adds 2-4 points over
0.13 for two vertices and is the radius that collapsed `pose_puppet` drape (lap contact 37.19 % ->
6.31 %, floor 59.67 % -> 39.69 %). The band is also strongly flattened: the rest-selected vertices
run +/-0.05 m laterally and -0.164..+0.169 m front-to-back around the hip centre, while the whole
Hips-dominant cloud spans -0.208..+0.208 laterally, -0.164..+0.164 fore-aft and 0.843..1.059 m in
height. A single circle around the vertical axis cannot be both tight fore-aft and clear of the lap.

### 1.6 Why the constants cannot be character-independent

The rig's radii, thicknesses and fractions are absolute humanis-default numbers. The three
characters of the visual check differ far more than rounding (bone lengths from their committed
`expected.json` rest poses):

| character | height | thigh | shin | upper arm | forearm | wrist->middle finger | hip-joint separation |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Seed-san | 1.580 m | 0.342 | 0.388 | 0.255 | 0.220 | 0.081 | 0.178 |
| humanis-default | 1.703 m | 0.359 | 0.401 | 0.224 | 0.216 | 0.065 | 0.158 |
| Sakurada_Fumiriya | 1.921 m | 0.527 | 0.457 | 0.220 | 0.249 | 0.073 | 0.170 |

Seed-san's humanoid also has 51 joints against humanis-default's 54 (it has no `upperChest`, for
example). The concrete failure of a fixed fraction: the hand-length fallback is 0.30 x the forearm
length, which is exact on humanis-default (0.30 x 0.216 = 0.065 m) and 15 mm short on Seed-san
(0.30 x 0.220 = 0.066 m against the 0.081 m wrist-to-middle-finger distance). A character profile
must store radii, lengths and fractions derived from the character's own mesh and skeleton, not
copied between characters.

## 2. Capsule-capsule overlaps and squeezes

### 2.1 How the rig computes them

The rig reports three things per frame (source: `BodyFrameCapsulePairs`):

* **intersection** `= r_i + r_j - d`, where `d` is the segment-to-segment axis distance and `r` is the
  geometric radius (thickness is not included);
* **effective gap** `= d - (r_i + t_i + 0.004) - (r_j + t_j + 0.004) = -intersection - t_i - t_j - 0.008`
  (0.004 m is the cloth particle radius);
* **squeezed samples** - skirt-surface samples inside **two or more** capsules (`clearance = distance -
  Radius < 0` for each).

Because every thickness is positive, `effective gap < 0` exactly when `intersection > 0`: the gap field
is the largest intersection minus the thicknesses and particle diameters, not an independent
measure. The knee pair (intersection 0.142 m) sits at -0.158 m in 1,242 of the 1,255 frames; the
13 remaining frames are the clip poses where a non-structural overlap is deeper (thighs 0.153 m ->
gap -0.165 on moving_chair 170; leftUpperLeg/leftForearm 0.123 m -> gap -0.169 on parkour 297). So
-0.158 m is a useful reference floor: a gap below it means a non-structural overlap deeper than the
knee's, and a gap above it (up to 0) is dominated by the structural knee pair.

The offline model computes the same 55 pair values per frame; on the 725 recorded body-mesh frames
of the committed reports (8,376 pair values) every `capsuleIntersections` string matches to 0.000 m.

### 2.2 Structural overlaps

Pairs that overlap because of the capsule construction (present in most or all frames):

| pair | frames overlapping / 1,255 | intersection (m) | effective gap (m) | why it is structural |
| --- | ---: | --- | --- | --- |
| leftUpperLeg/leftLowerLeg and rightUpperLeg/rightLowerLeg | 1,255 | 0.142 constant | -0.158 | both end caps are centred on the shared joint (overlap = r_1 + r_2) |
| leftUpperArm/leftForearm and rightUpperArm/rightForearm | 1,255 | 0.077 constant | -0.154 | both caps centred on the elbow joint |
| leftForearm/leftHand and rightForearm/rightHand | 1,255 | 0.071 constant | -0.117 | both caps centred on the wrist joint |
| hips/leftUpperLeg and hips/rightUpperLeg | 1,255 | 0.073 (rest, arms_crossing 23) to 0.101 (parkour 300 left; 0.096 parkour 296 right) | -0.085 to -0.113 | the hips capsule and the thigh capsule head cap both enclose the hip region |
| leftUpperLeg/rightUpperLeg | 1,255 | 0.026 (rest) to 0.153 (moving_chair 170) | -0.038 to -0.165 | the two thigh capsules are wider than the hip-joint separation (0.158 m at rest against 2 x 0.092 m) |
| leftLowerLeg/rightLowerLeg | 518 | 0.003 (rest) to 0.095 (parkour 45) | -0.023 to -0.115 | the two shins touch when the legs are together |

None of these is a fit problem: a capsule model that closes at the joint will always overlap its
neighbour by the sum of the two radii, and the same is true at the hip, the elbows, the wrists,
the two thighs and (when the legs meet) the shins. The only consequence for calibration is that
the report's `minEffectiveGap` and `squeezedSamples` fields are saturated by these pairs.

### 2.3 Pose-driven overlaps

The largest intersections that are *not* structural, sorted by maximum (all 55 pairs per frame; the
same pair can appear in several clips):

| pair | frames overlapping / 1,255 | max intersection (m) | frame (clip) | gap there (m) |
| --- | ---: | ---: | --- | ---: |
| leftUpperLeg/rightUpperLeg | 1,255 | 0.153 | moving_chair 170 | -0.165 |
| rightUpperLeg/rightHand | 330 | 0.124 | parkour 288 | -0.136 |
| leftUpperLeg/leftForearm | 325 | 0.123 | parkour 297 | -0.169 |
| rightUpperLeg/rightForearm | 226 | 0.122 | parkour 289 | -0.168 |
| rightUpperLeg/leftLowerLeg | 628 | 0.120 | moving_chair 170 | -0.136 |
| leftUpperLeg/leftHand | 395 | 0.111 | parkour 291 | -0.123 |
| leftUpperLeg/rightLowerLeg | 625 | 0.107 | moving_chair 170 | -0.123 |
| rightLowerLeg/rightHand | 18 | 0.087 | parkour 289 | -0.103 |
| rightLowerLeg/rightForearm | 14 | 0.081 | parkour 297 | -0.131 |
| leftUpperLeg/leftUpperArm | 12 | 0.080 | parkour 301 | -0.123 |
| leftLowerLeg/leftForearm | 17 | 0.078 | parkour 297 | -0.128 |
| leftHand/rightHand | 16 | 0.078 | arms_crossing 39 | -0.090 |
| leftUpperArm/rightUpperArm | 14 | 0.074 | arms_crossing 31 | -0.148 |
| leftForearm/rightForearm | 23 | 0.064 | arms_crossing 23 | -0.144 |
| rightUpperArm/leftForearm | 13 | 0.063 | arms_crossing 31 | -0.140 |
| hips/rightForearm | 45 | 0.037 | hand_on_thigh 31 | -0.083 |
| hips/rightHand | 40 | 0.020 | hand_on_thigh 23 | -0.032 |

Every one of these is the clip's own pose or interpenetration:

* **parkour 283-297** - the vault passes an arm through or across the legs: rightUpperLeg/rightHand
  up to 0.124 m and rightUpperLeg/rightForearm up to 0.122 m, with the left-side equivalents up to
  0.123 m (the leftUpperLeg/leftForearm pair). The report's squeezed samples there: 11, 7, 6 at
  frames 283-285, 2 and 2 at 296-297, and 48, 3, 1, 43 at 318, 320-322 (123 samples in 9 frames,
  103 pinned).
* **moving_chair 170** - the legs cross (leftUpperLeg/rightLowerLeg 0.120, rightUpperLeg/leftLowerLeg
  0.107, thighs 0.153); the lap frames 112-119 give 114 squeezed samples (104 pinned, max 22 at
  116), where the hand capsule sits 0.010 m inside the right thigh capsule (gap -0.022) plus the
  thigh/thigh 0.026 m (gap -0.038).
* **arms_crossing 23-39** - the forearms pass through one another (forearm/forearm 0.064 m, gap
  -0.144; hand/hand 0.078 m, gap -0.090; upper arm/upper arm 0.074 m, gap -0.148). The scenario
  reports 0 squeezed samples because the cloth does not sit between the arms.
* **hand_on_thigh 23-31** - the hand/forearm enters the hips capsule (hips/rightHand 0.020 m, gap
  -0.032; hips/rightForearm 0.037 m, gap -0.083); 0 squeezed samples in the report.

The squeezed-sample totals written by the rig (`SqueezedSamples`, `SqueezedPinnedSamples`,
`SqueezedParticles`) measure samples inside two or more capsules. Two caveats when reading them:
(a) the frames with the largest totals, parkour 318 and 322 (48 and 43 samples, 16 and 14 particles),
list only structural intersections (knees 0.142, hips/thigh 0.084/0.072, elbows 0.077, wrists 0.071,
thighs 0.026/0.040), so those counts come from the joint and crotch overlaps, not from a bad pose;
(b) the lap/vault frames (moving_chair 112-119, parkour 296-297) mix a pose overlap with the
structural ones in the same list. No radius or offset can open space between two colliders whose
axes are themselves interpenetrating; surface collisions cannot either (no triangle position is
free when no particle position is). Those poses belong to the clips and are outside the calibration
objective - record them, do not try to shape the capsules around them.

### 2.4 Badly shaped pieces

**The upper-leg head fraction (0.12).** The comment says it leaves 12 % of the thigh uncovered at
the hip joint so the seated thigh does not swallow the waistband ring. On humanis-default the thigh
is 0.359 m, so 12 % is 0.043 m; the thigh capsule's head cap radius is 0.092 m (0.094 m effective),
so the cap sphere still reaches 0.051 m beyond the head point - the hip joint is inside the thigh
capsule. Measured directly: at rest 179 of the 184 thigh-dominant vertices are inside the effective
capsule; the 5 outside are all at `t < 0` (`t = -0.11..-0.20`, radial 0.094-0.101 m, up to 7 mm
outside), i.e. above the hip joint on the lateral side. In motion 2-6 of the 184 vertices per frame
are outside. The fraction therefore trims 5 hip-top vertices rather than a 12 % arc, and it does not
remove the hips/upper-leg overlap (still 0.073-0.101 m). Treat the fraction as a no-op unless the
proximal cap is given an explicit centre and reach; do not use it as the guard for the waistband
ring (the ring's measured radius around the hips axis is 0.182-0.272 m, far outside both).

**The hand-length fallback (0.30 x forearm).** Exact on humanis-default (0.30 x 0.216 = 0.065 m =
the wrist-to-middle-finger distance) but 15 mm short on Seed-san (0.30 x 0.220 = 0.066 m against
0.081 m) - see section 1.6. Use the middle-finger proximal bone when it exists; when it does not,
measure the fallback from the finger mesh or store a per-character fraction.

**The contact offsets are sized for the old coarse cloth.** The report's rest skirt edges are now
0.0106 m minimum and 0.0173 m median (at most 0.026 m after the four-way mesh subdivision). For a
circle of radius R, a chord of length L sags `R - sqrt(R^2 - (L/2)^2)`: with the current radii that
is 0.3-0.9 mm at R = 0.092, 1.9-2.8 mm at R = 0.045 and 2.2-2.8 mm at R = 0.032 for L = 0.026.
The thickness comments still cite a 0.102 m longest edge (the pre-subdivision cloth), and the
0.033 m / 0.036 m offsets make the upper arm and forearm effective radii 73 % and 113 % larger
than their geometric radii. The effect is real on the median vertex: the over-cover depth is
40 mm (upper arm) and 39 mm (forearm) - the collision surface sits 4 cm outside the typical
sleeve vertex, tightly matched only to the widest vertex (worst posed max 0.076 m against 0.078 m
effective). Fold the thickness into the radius or cut it back to a few millimetres; do not change
the effective radius without saying so, because Obi's resting distance depends on it.

### 2.5 The committed proxy and body-mesh numbers, per clip

From the body-mesh penetration record (humanis-default, standard invocations):

| clip | proxy samples (pinned / free) | proxy frames | proxy worst | body-mesh samples (pinned / free) | body frames | body > 1 cm / > 2 cm | body worst | winding at worst |
| --- | ---: | ---: | --- | ---: | ---: | ---: | --- | ---: |
| walk | 245 (39 / 206) | 5 | 0.0100 @14 leftUpperLeg (free) | 734 (734 / 0) | 50 | 0 / 0 | 0.006 @7 (pinned) | 1.19 |
| pose_puppet | 0 | 0 | - | 449,968 (84,017 / 365,951) | 202 | 221,802 / 43,716 | 0.046 @110 (free) | 1.70 |
| moving_chair | 1,045 (645 / 400) | 36 | 0.0145 @112 rightHand (free) | 8,663 (6,307 / 2,356) | 175 | 2,552 / 682 | 0.035 @265 (pinned) | 0.49 |
| parkour | 1,906 (1,136 / 770) | 61 | 0.0370 @284 rightHand (pinned) | 56,595 (26,076 / 30,519) | 260 | 24,693 / 5,164 | 0.063 @312 (free) | 1.89 |
| arms_crossing | 0 | 0 | - | 198 (198 / 0) | 18 | 0 / 0 | 0.005 @55 (pinned) | 1.22 |
| hand_on_thigh | 0 | 0 | - | 172 (169 / 3) | 23 | 0 / 0 | 0.005 @58 (pinned) | 1.20 |
| sit_on_floor | 0 | 0 | - | 1,377 (48 / 1,329) | 11 | 5 / 0 | 0.020 @0 (pinned) | 0.44 |
| stand_up | 0 | 0 | - | 1,972 (202 / 1,770) | 24 | 60 / 1 | 0.021 @57 (pinned) | 0.44 |

Read across the table: the proxy fails to see the torso and pelvis (pose_puppet, sit_on_floor,
stand_up report 0 proxy samples against 449,968 / 1,377 / 1,972 body-mesh samples; parkour 316
reports 127 proxy samples against 1,370 body samples) and the two measures disagree at the squeeze
frames (walk 14: 192 proxy samples against 39 body samples, 153 free proxy samples with no free
body sample; moving_chair 112: 46 against 216; parkour 284: 17 against 15). The free proxy counts in
those frames are mostly the circular shell, not skin (section 1.3); the real residuals need the
torso and pelvis coverage from section 1.5.

## 3. Calibration procedure and the character collision profile

### 3.1 The procedure

The procedure is deliberately mesh-driven: it fits the character's own rest mesh and poses, and
never copies numbers between characters. It has eight steps.

1. **Extract the mesh and skeleton.** Read the character's body renderer (the skinned mesh with the
   body skin; exclude face/hair; remove the skirt's own triangles if the renderer includes them) - on
   humanis-default that is 10,774 triangles and 6,642 vertices. Record the vertex positions, the
   skin joints/weights and the inverse bind matrices in the rest pose.
2. **Partition the vertices by dominant bone.** For each vertex take the largest skin weight; the
   vertex belongs to that bone's set. Group the vertices into the regions of interest: the limb bones,
   the finger-proximal vertices, the torso chain, the pelvis band, the feet and the rest.
3. **Sample the pose set.** Replay the calibration clips (the eight validation clips, 1,255 frames)
   with the character's skeleton; skin the mesh per frame. For each bone measure the radial distance
   of its vertices to the posed bone segment (p50, p95, max, and a 0.1-t bin profile). Measure the
   capsule endpoints from the character's own joints, not from absolute constants: for example the
   hand tail is the middle-finger proximal joint when present, otherwise a length measured from the
   hand mesh (not 0.30 x forearm, which is 15 mm short on Seed-san).
4. **Size the limb primitives.** For each bone the target is the *effective radius* `r + t` equal to
   the worst posed radial extent in its widest t-bin plus a small margin (1-2 mm). Across the eight
   clips the limbs' radial extents change by at most 14 mm, so the fit is the worst pose (not the
   rest pose) plus the margin, checked per bin so the caps at each end are sized correctly. The
   geometric radius `r` and the contact offset `t` are then chosen together: `t` must keep the cloth
   particle (4 mm) and the rest-edge chord sag inside the stated allowance; with an edge of L and a
   surface radius `R + t`, the sag is `(R + t) - sqrt((R + t)^2 - (L/2)^2)`. On the current fine mesh
   (edges 0.0106-0.026 m) the sag is under 3 mm for every capsule, so `t` of 2-6 mm is enough and the
   33/36 mm offsets can be folded back into `r` (keep the effective radius unchanged).
5. **Size the pelvis and torso primitives from percentiles, not maxima.** A maximum over a cloud
   with outliers is not a shape. For the pelvis band: p50 0.068, p95 0.101, max 0.164 m, and the
   0.164 capsule collapsed the drape; the usable radius is at the p95 (0.10-0.11 m), or a shape that
   follows the anisotropy (the band is +/-0.05 m lateral and -0.164..+0.169 m fore-aft in the sampled
poses). For the
   torso: 0.14 m would cover the outer blouse vertex, while p95 is 0.107-0.135 m. Choose the
   percentile first, then check the axis it was measured around.
6. **Check the overlaps.** For every pair of primitives per frame compute the intersection
   `r_i + r_j - d` and the effective gap. Pairs that share a joint (or that close the hip, the
   crotch, the thighs or the shins) are structural; check that the calibration has not created a
   new non-structural overlap, and report the non-structural worst separately. Do not tune a shape
   to remove an overlap that the clip itself makes (section 2.3).
7. **Measure coverage at both surfaces.** Report, per bone and per region:
   - **radius coverage**: the fraction of vertices inside the geometric radius `r` (the existing
     proxy definition);
   - **collision-surface coverage**: the fraction inside `r + t`;
   - **over-cover depth**: for covered vertices, `(r + t) - distance` (median and max);
   - **free-space excess**: for uncovered vertices, `distance - (r + t)` (median, p95 and max).
   Sample-level equivalents on the 9,900 skirt samples per frame are listed in 3.2.
8. **Accept against the clips.** Any fitted profile is checked on the eight clips with the existing
   metrics: body-mesh samples and depths, proxy samples, edge stretch, drape fractions (
   `drapeLapContactFraction`, `drapeFloorContactFraction`), failures, solve time, and the
   deterministic repeat. The profile is accepted only when it improves the target measure without
   breaking a guard; the 0.164 m pelvis capsule is the reference failure (section 4).

### 3.2 Coverage definitions for the report

The rig measures penetration against *capsules*, not vertices, so the calibration needs both sides:

* **vertex level (offline, cheap, no cloth solve).** Per bone: coverage(r), coverage(r + t),
  over-cover depth, free-space excess, and the 0.1-t bin profile above. This is what sections 1.2-1.5
  report; it needs only the mesh and the clip poses.
* **sample level (in the rig).** For each of the 9,900 skirt-surface samples the classification
  should report, per frame: inside the body mesh (existing `bodyMeshSurface*`), inside at least one
  capsule at radius `r` (existing `meshSurface*`), inside `r + t` (**new**), inside two or more
  (existing `squeezedSamples`), and the clearance to the nearest capsule surface.
* **the coverage question the calibration must answer** is whether the body-mesh samples lie where
  the capsules are: `body-mesh samples with no capsule nearby` (nearest capsule surface further than
  a threshold, say 10 mm) versus `samples inside a capsule`. For the humanis-default reports the
  split is already visible in the body-mesh penetration table: 449,968 samples inside the torso on `pose_puppet`
  with no capsule nearby against 0 proxy samples, and 1,370 on `parkour` 316.

### 3.3 The profile format

A character collision profile is a JSON-like document, stored per character, in bone-local rest
coordinates (the VRM 1.0 glTF frame: right-handed, +Y up, +Z forward; Unity world = (-x, y, z)).
The schema below is the proposal; the values shown are humanis-default's current eleven capsules
with the derivation record from section 1 (the `leftUpperLeg` entry is one worked example; a new
entry is added in the same form per primitive).

```json
{
  "schema": "character-collision-profile/1",
  "character": {
    "fixture": "humanis-default",
    "source": "fixtures/humanis-default/humanis-default.vrm",
    "mesh": { "vertices": 6642, "triangles": 10774, "skirtTrianglesRemoved": 220,
              "weldCellM": 0.0001, "sha256": "<rest-pose mesh hash>" }
  },
  "units": "m",
  "frame": "bone-local rest; glTF right-handed, +Y up, +Z forward",
  "humanoid": "VRMC_vrm humanBones keys (hips, leftUpperLeg, …)",
  "primitives": [
    {
      "id": "leftUpperLeg",
      "kind": "capsule",
      "bone": "leftUpperLeg", "tailBone": "leftLowerLeg",
      "head": [0.0, 0.0, 0.0],
      "tail": [0.0, -0.359, 0.0],
      "headFraction": 0.12,
      "radius": 0.092,
      "thickness": 0.002,
      "derivation": {
        "dominantVertices": 184,
        "radialP50": 0.063, "radialP95": 0.084, "worstPosedMax": 0.090,
        "tBinsWorst": [0.090, 0.087, 0.086, 0.081, 0.070, 0.074, 0.068, 0.062, 0.055, 0.053],
        "coverRadius": 0.97, "coverEffective": 0.98,
        "overCoverMedian": 0.032,
        "overCoverMax": 0.082
      }
    }
  ],
  "coverage": {
    "proxiedVertices": 2869,
    "insideRadius": 2155, "insideEffective": 2571,
    "byRegion": { "torso": { "vertices": 1573, "insideEffective": 257 } }
  },
  "validation": {
    "clips": ["walk", "pose_puppet", "moving_chair", "parkour",
              "arms_crossing", "hand_on_thigh", "sit_on_floor", "stand_up"],
    "guards": ["bodyMeshSurface*", "meshSurface*", "drapeLapContactFraction",
               "drapeFloorContactFraction", "clothMeshMaxEdgeStretchRatio",
               "solveMeanMsPerFrame", "failures"],
    "pelvisGuard": "a pelvis/torso primitive that drops drapeLapContactFraction or
                    drapeFloorContactFraction below the recorded baseline is rejected"
  }
}
```

The per-primitive `derivation` block is what makes the profile auditable: it records the evidence
the radius came from (vertex count, radial p50/p95/worst posed max and the bin profile) so a later
change to the mesh, the pose set or the clip list is visible as a diff.

### 3.4 Calibrating a new VRM automatically

The same offline pass that produced the numbers above is the recipe; it is cheap (the eight clips
skin and measure in a few seconds in a compiled language) and needs no hand tuning:

1. Load the VRM, read its skeleton and skinned body mesh; remove the character's own skirt/hair
   sub-meshes and identify the body mesh (the largest skinned mesh; named `Body` here).
2. Compute rest world transforms from the node hierarchy; skin every vertex from its four
   influences and record the IBMs in the bone-local frame (no Unity needed).
3. Convert each capsule bone's joint positions to its bone frame (head/tail expressed in bone-local
   coordinates), so the primitive follows the character's own skeleton after retargeting, with no
   dependence on world-space constants.
4. Partition the mesh vertices by dominant bone and compute the radial profiles at rest and over the
   calibration clips (the eight-validation-clip set is the default; a shorter neutral set also works
   if the radii are checked against the worst pose).
5. Choose each primitive's effective radius from the worst posed bin maximum plus a margin; choose
   the geometric radius and thickness under the chord constraint for the cloth edge length.
6. Measure the overlap classes (joint / cross-side / pose) and reject or report any new
   non-structural overlap.
7. Record the coverage numbers, compare against the previous profile (per bone and per region), and
   commit the profile JSON together with the generated numbers.

Because every primitive is closed (capsule, box or convex hull), a sample can be inside or outside
but never "open", which is why this class of representation is the fit for both the metric and the
runtime collider (see the methods table in the skinned-mesh collision note).

## 4. Experiment plan for the implementation round

The experiments are ordered so that the measurement changes come first: the current pair fields
cannot tell a joint overlap from a pose overlap, and the proxy metric measures a different surface
from the solver. Each experiment states what changes in the rig, what it is expected to move, its
cost and the guards that reject it.

**Status.** E1 (4.2) and E2 (4.3) were swept on humanis-default: the hips radius
0.11 / 0.12 / 0.13 m, the pelvis capsule at the measured p95 (0.101 m), and a Spine -> Chest
torso capsule 0.10 / 0.11 / 0.12 m each failed at least one acceptance guard (drape lap floor
35 %, parkour proxy deeper than 1 cm <= 555, parkour body-mesh count <= 56,595); no collider
change was accepted. E2's blouse-bowl guard is the reason: the torso capsule's added body-mesh
samples are in the bowl band (winding 0.47-0.66), so E2 needs the winding-band split of the
body-mesh count before a torso primitive (box or lateral pair) can be judged on skin
penetration. The collision-proxy calibration collision-parameter instrumentation landed (surface collisions,
simplex counts, depenetration / margin / CCD / surface parameters, constraint-group orders and
iterations); this note's 4.1 proxy-penetration histogram and coverage-class fields are not yet
reported. E3-E6 remain open. Numbers: see
[docs/validation/unity-visual.md](../validation/unity-visual.md), section "Collision coverage
sweep and collision instrumentation".

### 4.1 Instrumentation first (no physics change)

Add these to the rig report so every later experiment is judged on numbers that separate the
classes:

* **two-surface proxy penetration.** Keep `meshSurface*` (clearance against `Radius`) and add the
  same sample counts with clearance against `Radius + Thickness` (the surface Obi collides
  against), plus the nearest capsule name and a clearance histogram (inside / 0-10 / 10-20 / 20-50 /
  >50 mm), split pinned and free.
* **coverage classes.** Count `bodyMeshSurface` samples whose nearest capsule surface is further
  than 0 / 10 mm away: that is the "body-mesh samples with no capsule nearby" figure the
  calibration is about.
* **capsule-pair classes.** Split `capsuleIntersections*` into structural (joint: knee, elbow, wrist,
  hip/thigh; and cross-side: thighs, calves) and non-structural, and report a
  `minEffectiveGapNonStructural` with its pair. The current `minEffectiveGap` is a knee pair at
  -0.158 m in 1,242 of the 1,255 frames (the 13 exceptions are non-structural overlaps deeper than
  the knee's), so by itself it only detects a squeeze when it falls below that floor.
* per-collider sample counts and worst depth, so a change can be attributed to one primitive.

The measurement loop already walks every collider for every sample, so recording these costs an
addition and a compare per collider and no extra geometry tests.

### 4.2 E1 - Pelvis coverage (continuation of collision-proxy calibration experiment 1)

*What to change:* sweep `HipsRadiusM` 0.095 -> 0.11 / 0.12 / 0.13 (and no further: the radius is the
only constant touched).

*Expected effect from the measurements:* the 105-vertex pelvis band gains coverage from 72-90 %
(mean 80 %) at the current 0.097 to 90-96 % (mean 93 %) at 0.11, 93-98 % (95 %) at 0.12 and
95-100 % (96 %) at 0.13; the 363-vertex Hips-dominant set gains from 37 % to 47 / 56 / 67 %. On the
clips the target is the free body-mesh penetration in the pelvis: `parkour` 316 (1,370 samples,
643 pinned / 727 free, 33 mm, winding 1.73) and frames 310-313 (3,000+ samples, 63 mm at 312,
winding 1.89); `pose_puppet`'s pelvis share and `sit_on_floor` / `stand_up` should follow.

*The guard is the 0.164 m failure.* The joint/palm/pelvis proxy pelvis capsule at its maximum radius 0.164 m (the
outlier: p95 0.101, p99/max 0.164) collapsed `pose_puppet` drape from 37.19 % lap contact
and 59.67 % floor contact to 6.31 % / 39.69 %. Reject any radius that approaches that; an explicit
acceptance floor of lap >= 35 % and floor >= 57 % on `pose_puppet` is proposed, with the existing
bars (edge stretch <= 20x, mean solve <= 50 ms/frame, no failures, body-mesh worst and >1 cm counts,
non-finite 0). Also keep the pinned/free split: most of the `parkour` 316 samples (643 of 1,370) are
pinned waistband samples, which are not a capsule-coverage result (4.6).

*Cost:* none beyond the existing collider; pair count stays 55. Run the coarse comparison first
(`-vcEvery`) on `parkour` 300-322 and `pose_puppet`, then the full eight clips.

### 4.3 E2 - Torso and back coverage (continuation of collision-proxy calibration experiment 1)

*What to change:* add one or two capsules on the spine chain, where 1,573 torso/neck/head/shoulder
vertices currently sit 16.3 % inside on the effective surface at rest (20.4-35.9 % across clips),
with a median excess of 48 mm at rest (37 mm mean across frames) and a worst of 0.295 m from any
capsule. Start with one capsule
`Spine -> Chest` at radius 0.10 / 0.11 / 0.12 and only go to the measured p95 0.135 if the body-mesh
counts do not move. The spine-chain p95s are 0.135 (spine), 0.107 (chest), 0.130 (upperChest); the
posed maxima 0.140 / 0.123 / 0.143. If a single capsule pushes the blouse, switch to a box or two
lateral capsules, because the cross-section is not circular: +/-0.132 m lateral against -0.101..+0.085
sagittal at `upperChest` (+/-0.125 and -0.131..-0.022 at `spine`).

*Expected effect:* the free body-mesh penetration whose worst winding is in the body-skin band
(1.0-2.0): `pose_puppet` 449,968 samples (84,017 pinned, 365,951 free; 221,802 deeper than 1 cm,
43,716 deeper than 2 cm; worst 46 mm at frame 110, winding 1.70) and `parkour` 312 (3,339 samples,
2,114 free, 63 mm). Those counts should fall where the skirt is against the torso or back.

*Guard:* the body mesh contains the blouse (the top sub-mesh, an open bowl; winding 0.44-0.58 at
the worst samples of `moving_chair` 265, `sit_on_floor` 0 and `stand_up` 57). The skirt is
legitimately between the blouse and the body, so a torso capsule can push the skirt out of the
top: accept only reductions in samples with winding 1.0-2.0, not in the bowl band, and keep the
drape floors above. Also watch the `arms_crossing`/`hand_on_thigh` free counts: the arms move near
the torso and a torso capsule must not collide with the arm capsules in a way that changes the arm
contacts.

*Cost:* +1-2 colliders: collider count 11 -> 12/13, pairs 55 -> 66/78, and the measurement loop's
collider tests +9-27 %. The solve's dominant work is the distance constraints (12 iterations x 12
substeps), so the expected solve-time change is small; measure `solveMeanMsPerFrame` anyway.

### 4.4 E3 - Make the proxy metric and the collision surface the same surface

*Problem measured:* the proxy penetration metric tests `distance - Radius` while Obi collides at
`Radius + Thickness`. The gap is large: upper arm/forearm geometric-radius coverage is 69 % / 61 %
against 100 % at the effective radius; the 2,869 proxied vertices are 75.1 % against 89.6 %; the
1,573 torso vertices 5.8 % against 16.3 %. A "proxy sample" in the report is therefore not a
sample inside the collider.

*What to change:* either change the proxy metric to test the effective radius (and keep the old
field for continuity), or fold the thickness into the radius and keep the offset at the chord
bound (E4). The first option changes only the report definition and is preferred.

*Expected effect:* no physics change; the reported proxy numbers move onto the collision-surface
definition (e.g. rest proxied-vertex coverage 75.1 % -> 89.6 %; in-clip 76.9-78.3 % -> 91.4-92.4 %).
Body-mesh, stretch and drape must be bit-identical on a deterministic repeat.

### 4.5 E4 - Thickness re-split from the fine mesh

*Problem measured:* the upper-arm and forearm offsets 0.033 / 0.036 m were sized when the longest
skirt edge was 0.102 m; the current rest edges in the report are 0.0106 m minimum, 0.0173 m median
and at most 0.026 m. For those edges the chord sag at R = 0.045 is 1.9-2.8 mm and at R = 0.032 is
2.2-2.8 mm - far inside the 10 mm allowance cited. The offsets make the effective radii 73 % and
113 % larger than the geometric radii, and leave the median vertex 40 mm and 39 mm inside the
effective capsule (thigh 32 mm, lower leg 26 mm, hand 17 mm).

*What to change:* sweep UpperArm and Forearm thickness 0.033 / 0.036 -> 0.012 / 0.006 / 0.002 while
keeping `radius + thickness` at the fitted 0.078 / 0.068 (so radius rises to 0.066-0.076 / 0.062-0.066
as the thickness falls). Same for the hand if its 2 mm is ever in question.

*Expected effect:* if the split is truly inert the solver fields (body-mesh, drape, stretch) are
identical; the only change is in the report's radius-based proxy if E3 was not adopted. If they are
not identical, the offset is not the only difference and that is worth knowing before a sweep.

*Guard:* deterministic repeat equals the baseline exactly on solver fields; 2,869-vertex coverage at
both surfaces unchanged.

### 4.6 E5 - Lower leg and start-fraction decisions (small, measured)

*Lower leg under-cover:* the effective radius 0.056 m leaves 29 mm of the calf (worst radial 0.085,
bins 2-3 of the t-profile) outside, and 29 of 299 vertices are never inside the effective capsule. If a future
clip drapes below the knee, sweep `LowerLegRadiusM` 0.050 -> 0.060 / 0.070 / 0.076 with the same
0.006 offset (effective 0.066 / 0.076 / 0.082) and judge with body-mesh counts on the contiguous
frames; in the eight current clips the hem does not reach the calf (no calf penetration is
measured), so this is low priority and is not proposed for the first round.

*Upper-leg head fraction:* 0.12 is worth 0.043 m on humanis-default, inside the 0.094 m head cap;
the measured effect is 5 uncovered hip-top vertices (<= 7 mm) and a hips/thigh overlap of
0.073-0.101 m that it does not remove. Proposed: set `UpperLegHeadFraction` to 0 (head on the hip
joint) only if the hips/thigh overlap stays within the existing numbers, otherwise leave the code
alone - there is no measurable cloth effect expected either way.

### 4.7 E6 - Pinned waistband (collision-proxy calibration experiment 2, not a capsule change)

The pinned samples are most of the body-mesh counts in several clips: `walk` 734 of 734,
`arms_crossing` 198 of 198, `hand_on_thigh` 169 of 172, `sit_on_floor` 48 of 1,377, `stand_up` 202
of 1,972, `moving_chair` 6,307 of 8,663, `parkour` 26,076 of 56,595 and `pose_puppet` 84,017 of
449,968. Any capsule change moves those numbers too, so they are not evidence for or against a
capsule fit; judge capsule experiments on the free samples (or on samples with winding 1.0-2.0) and
run the collision-proxy calibration experiment 2 changes (pin compliance 2.0 -> 4.0 / 8.0, collision category/mask
between the pinned particles and the hips/thigh capsules, skin-relative pin target) as their own
experiment. The waistband ring's radius around the Hips->Spine axis is 0.182-0.272 m, so no
capsule radius near the hip plausibly swallows the ring; the conflict is the pin target being
Hips-relative, not the capsule size.

### 4.8 Cost and validation summary

*Collider count:* adding one collider to a set of N colliders adds N collision pairs (11 -> 12 is 55 -> 66, and 11 -> 13 is 55 -> 78, +42 %). The dominant solve cost is the 12 x 12 distance-constraint iterations, so the solve
budget should not move materially; `solveMeanMsPerFrame` (bar 50 ms/frame) is the measure.
*Runs:* the eight clips, `-job-worker-count 1`, fixed settings as in body-mesh penetration; coarse (`-vcEvery`)
for sweeps, full clips before acceptance; one clip repeated for determinism.
*Bars shared by all experiments:* no non-finite samples, no sequence failures, edge stretch <= 20x,
mean solve <= 50 ms/frame, arm-end substep motion <= 4 mm and <= 10.6 mm rest edge, zero sweep
crossings, contact run >= 5 frames on the hand scenarios, the existing body-mesh worst depth and
>1 cm/>2 cm counts, and the drape guard (lap >= 35 %, floor >= 57 % on `pose_puppet`) that rejects
the 0.164 m pelvis failure mode.

## 5. Limits of this note

* The offline prototype reads the committed clip data (`<character>.expected.json`, humanoid
  world transforms per frame) and skins the body mesh with the library's skeleton transforms; it
  does not run Unity. It matches the rig on the rest mesh extents, the 75.1 % coverage, the
  capsule-capsule intersections (725 frames) and the `pose_puppet` frame 51 minimum y (-0.408 m), so
  the skeleton and skinning agree where checked; a clip or pose that is not in the committed data
  would need the same export before its vertices can be measured.
* Dominant-bone partitioning assigns every vertex to one bone. Vertices blended between two bones
  (at a joint) belong to whichever weight is larger, so limb extents near the joint are approximate;
  the 0.1-t bin table is the finer view there.
* Vertex coverage and sample coverage are not interchangeable: the 9,900 skirt-surface samples are
  weighted by skirt surface area and the body mesh vertices by count. The vertex numbers in
  sections 1.2-1.5 are the vertex weighting; the sample-level classes in 2.5 are the reports' own
  numbers, and a future report should carry both (4.1).
* The torso numbers include the blouse sub-mesh by construction (dominant bone partitions do not
  separate skin from garment), so "torso vertices" are not "torso skin": a torso capsule must be
  judged with the winding at the worst sample, not by vertex count alone.
* The cross-character comparison in 1.6 uses skeleton proportions only; the VRMs of the other
  characters have different skin structures (sequential skins, a different body mesh name), so an
  automatic profile pass has been designed for them but not run.

*The offline prototype (body-mesh skinning from the committed clip data, radial extents, coverage,
overlap and pelvis sweeps) is scratch and is not committed; the measurements above are its output
on humanis-default's Body mesh and the eight committed clips.*
