# Skin penetration spatial and temporal diagnostics

This note diagnoses where and when the skirt penetrates the **skin layer** of the body mesh
under the current production configuration: the eleven body capsules, `-vcCollisionProfile
off`, no solver-parameter change and no guard relaxed. No collider was added and no production
setting was changed; every measurement below is read-only diagnosis. The metric is the skin
layer of the layer-split body-mesh metric: 9,900 skirt-surface samples per frame (45 per skirt
triangle at 8 subdivisions), a sample is in the skin layer when its skin-layer 24-direction
algebraic crossing vote is above 0.5, and its depth is the distance to the nearest
skin-layer triangle.

Clips: `pose_puppet`, `parkour`, `moving_chair` (humanis-default, the production setup of
depenetration/margin sweep-`-vcCharacter humanis-default -vcEvery 1000 -vcSkirtCloth obi
-vcSpringGravity 0.3 -job-worker-count 1 -vcClothSelfCollisions off`, with the new read-only
options `-vcPenetrationDiagnostics on -vcDebugCloth on -vcDiagnosticFrames ...`). Data: the
`skirtCloth.penetrationDiagnostics` object of the run reports (the local `artifacts/` tree is
not tracked), the committed per-frame files under [`penetration-diagnostics/`](penetration-diagnostics/)
(`per-frame-pose_puppet.json`, `per-frame-parkour.json`, `per-frame-moving_chair.json`) and the
deterministic table generator and identity checker
[`penetration_diagnostics.py`](penetration_diagnostics.py) (the eight diagnostic overlay PNGs
originally committed under `unity-visual/` were removed in demo media rebuild; the per-frame counts below
are the retained record).

## Metric accounting: the two layers are not a partition

The skin layer and the clothing layer are two separate inside tests over the same 9,900
samples, not two halves of a sample set. A sample can be inside **both** layer votes (inside
the body skin and inside the blouse), inside **neither** layer vote while the summed
whole-mesh vote is above 0.5 (the two fractional votes sum across the threshold), or inside
exactly one layer vote while the summed whole-mesh vote is not (`layerOnly`: the other
layer's vote is negative, as with the open blouse bowl seen from outside). The exact
accounting is

`whole = skin + clothing - both + neither - layerOnly`.

The eight layer-split clip counts, re-read from the sweep reports and verified by
`penetration_diagnostics.py --verify-legacy` (both/neither printed, `layerOnly` is the
residual `skin + clothing - both + neither - whole`, itself an explicit count of samples
inside exactly one layer vote with the whole-mesh vote at or below 0.5):

| Clip | Whole | Skin | Clothing | Both | Neither | layerOnly | Identity |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | --- |
| walk | 734 | 734 | 0 | 0 | 0 | 0 | PASS |
| pose_puppet | 449,968 | 137,814 | 433,396 | 124,330 | 3,092 | 4 | PASS |
| moving_chair | 8,663 | 3,229 | 5,432 | 0 | 2 | 0 | PASS |
| parkour | 56,595 | 26,071 | 50,730 | 20,206 | 13 | 13 | PASS |
| arms_crossing | 198 | 198 | 0 | 0 | 0 | 0 | PASS |
| hand_on_thigh | 172 | 172 | 0 | 0 | 0 | 0 | PASS |
| sit_on_floor | 1,377 | 17 | 1,360 | 0 | 0 | 0 | PASS |
| stand_up | 1,972 | 7 | 1,972 | 7 | 0 | 0 | PASS |

The eight committed `docs/validation/unity-visual/*.sequence-report.json` reports predate
the layer split and carry no layer fields; the raw layer-split layer-split reports are the local
sweep reports whose numbers are the committed table in
[`collision-profile.md`](collision-profile.md), and the identities above reproduce that table
exactly. Per frame, the layer-split reports had no both/neither fields, so spatial skin-penetration diagnostic adds
`bodyMeshSurfaceLayerOnlySamples` at clip level and `skinClothBothSamples`,
`skinClothNeitherSamples`, `layerOnlySamples` to each `bodyMeshSurfaceFrames` entry, plus
`wholeSamples`, `bothLayers`, `neitherLayer`, `layerOnly` to every diagnostic frame row. The
identity holds on every one of the 587 diagnostic frame rows across the three clips
(194 + 254 + 139) and on all three clips (verified by the generator, 0 failures). The pure
helper `VrmSomaRetarget.Validation.BodyMeshLayerAccounting` (the residual, the implied whole
and the consistency test) is pinned by `BodyMeshLayerAccountingTests` over synthetic counts
and the eight recorded clip counts; `dotnet test` reports 440 passing tests (435 before).
The plain-English clarification is also in [`collision-profile.md`](collision-profile.md),
section "Layer-split body-mesh metric and candidate re-test".

## Method and classification rules

**Region rule.** The nearest skin-layer triangle of the sample is found by the same BVH query
the skin-layer depth uses. Each vertex's bone weights are summed per anatomical region over its
humanoid bones (weights on non-humanoid bones count toward `other/unclassified`); a triangle's
region is the region with the largest summed weight over its three vertices (ties resolve in the
listed region order; no weight at all is `other/unclassified`). Regions: `pelvis` (Hips),
`abdomen` (Spine), `chest` (Chest, UpperChest), `upper legs` (Left/RightUpperLeg), `lower legs`
(Left/RightLowerLeg), `arms` (shoulders, upper/lower arms, hands and all fingers) and the
explicit `other/unclassified` bucket (neck, head, eyes, jaw, feet, toes, non-humanoid bones or
no weight). All seven rows are always reported; no sample is dropped.

**Coverage rule.** The nearest existing capsule is the production capsule (of the eleven) with
the smallest signed distance from the sample to its surface: distance to the capsule axis
segment minus the capsule radius (negative inside; the radius the capsule proxy metric uses, the
2 mm solver contact thickness is not added). A sample whose nearest signed distance is positive
is **outside all capsules** (missing coverage: no collider surface is near it). A sample whose
nearest capsule surface contains it is **inside a capsule but still penetrated** (solver /
contact-resolution failure). The two causes are kept separate in every table.

**Skinning and near-joint evidence.** For the nearest skin triangle: influence count = the
largest number of non-zero bone-weight entries over its three vertices; dominant weight = the
largest single-bone weight over its three vertices. Skinning summaries: `blendedShare` = share
of samples whose triangle influence count is at least 2; `dominantWeightBelowHalfShare` = share
with dominant weight below 0.5. Nearest humanoid joint = the nearest bone origin among the VRM
humanoid's bones (finger joints included) measured from the sample position;
`jointDistanceMedianM` is the median and `jointDistanceWithin3cmShare` the share within 3 cm.

**Percentiles.** `p95` is the nearest-rank 95th percentile of the sample depths (sorted
ascending, index `ceil(0.95 n) - 1`); `median` is the middle value (mean of the two middle
values for an even count).

**Baseline reproduction.** The three diagnostic runs reproduce the layer-split base numbers
exactly on every existing field, so the diagnostics are inert on the metric and the solver:

| Clip | Skin samples (new / layer-split) | Worst skin depth m (new / old) | Worst frame (new / old) | Skin > 1 cm (new / old) | Skin > 2 cm (new / old) | Whole body-mesh (new / old) |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| pose_puppet | 137,814 / 137,814 | 0.0456 / 0.0456 | 110 / 110 | 60,802 / 60,802 | 23,060 / 23,060 | 449,968 / 449,968 |
| parkour | 26,071 / 26,071 | 0.0631 / 0.0631 | 312 / 312 | 11,436 / 11,436 | 3,035 / 3,035 | 56,595 / 56,595 |
| moving_chair | 3,229 / 3,229 | 0.0096 / 0.0096 | 114 / 114 | 0 / 0 | 0 / 0 | 8,663 / 8,663 |

Compile checks: the Unity editor project compiles with no `error CS` with Obi present
(`OBI_PRESENT`) and without Obi; no Obi file is committed and the production configuration is
unchanged.

## Part 2 - Spatial distribution by anatomical region

Per clip, every region including the explicit `other/unclassified` bucket (`share` is of the
clip's skin-penetration samples; `blended` is the share with influence count >= 2; `dominant
mean` is the mean dominant weight; `low dom` is the share of samples with dominant weight below
0.5; `joint median` is the median distance to the nearest humanoid joint; `near joint` is the
share within 3 cm):

### pose_puppet (137,814 samples; 194 of 229 frames)

| Region | Samples | Share % | Max depth m | p95 depth m | > 1 cm | > 2 cm | Outside all capsules | Inside a capsule | Blended share % | Dominant mean | Low dom % | Joint median m | Near joint % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| pelvis | 124,582 | 90.4 | 0.0456 | 0.0339 | 58,278 | 22,320 | 124,582 | 0 | 100.0 | 0.841 | 0.0 | 0.0800 | 0.0 |
| abdomen | 6,086 | 4.4 | 0.0168 | 0.0145 | 927 | 0 | 6,086 | 0 | 100.0 | 0.590 | 5.3 | 0.1008 | 0.0 |
| chest | 0 | 0.0 | 0 | 0 | 0 | 0 | 0 | 0 | 0.0 | 0 | 0.0 | 0 | 0.0 |
| upper legs | 3,620 | 2.6 | 0.0401 | 0.0297 | 1,443 | 739 | 3,620 | 0 | 100.0 | 0.786 | 0.0 | 0.0831 | 0.0 |
| lower legs | 0 | 0.0 | 0 | 0 | 0 | 0 | 0 | 0 | 0.0 | 0 | 0.0 | 0 | 0.0 |
| arms | 3,084 | 2.2 | 0.0080 | 0.0047 | 0 | 0 | 3,084 | 0 | 79.3 | 0.913 | 0.0 | 0.0090 | 100.0 |
| other/unclassified | 442 | 0.3 | 0.0202 | 0.0163 | 154 | 1 | 442 | 0 | 100.0 | 0.904 | 0.0 | 0.0652 | 0.0 |

### parkour (26,071 samples; 254 of 411 frames)

| Region | Samples | Share % | Max depth m | p95 depth m | > 1 cm | > 2 cm | Outside all capsules | Inside a capsule | Blended share % | Dominant mean | Low dom % | Joint median m | Near joint % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| pelvis | 9,168 | 35.2 | 0.0524 | 0.0223 | 4,313 | 616 | 8,700 | 468 | 99.8 | 0.785 | 1.1 | 0.0987 | 0.0 |
| abdomen | 2,221 | 8.5 | 0.0231 | 0.0140 | 281 | 16 | 2,221 | 0 | 100.0 | 0.592 | 30.1 | 0.1014 | 0.0 |
| chest | 8,424 | 32.3 | 0.0631 | 0.0422 | 5,362 | 2,146 | 8,424 | 0 | 98.9 | 0.635 | 15.9 | 0.0827 | 1.1 |
| upper legs | 547 | 2.1 | 0.0418 | 0.0328 | 157 | 69 | 197 | 350 | 100.0 | 0.744 | 0.0 | 0.0812 | 0.7 |
| lower legs | 2,826 | 10.8 | 0.0243 | 0.0207 | 1,264 | 180 | 2,811 | 15 | 31.3 | 1.000 | 0.0 | 0.1294 | 0.0 |
| arms | 2,724 | 10.4 | 0.0229 | 0.0051 | 48 | 8 | 2,610 | 114 | 77.6 | 0.916 | 0.0 | 0.0086 | 96.7 |
| other/unclassified | 161 | 0.6 | 0.0119 | 0.0109 | 11 | 0 | 161 | 0 | 100.0 | 0.882 | 0.0 | 0.0697 | 0.0 |

### moving_chair (3,229 samples; 139 of 280 frames)

| Region | Samples | Share % | Max depth m | p95 depth m | > 1 cm | > 2 cm | Outside all capsules | Inside a capsule | Blended share % | Dominant mean | Low dom % | Joint median m | Near joint % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| pelvis | 0 | 0.0 | 0 | 0 | 0 | 0 | 0 | 0 | 0.0 | 0 | 0.0 | 0 | 0.0 |
| abdomen | 0 | 0.0 | 0 | 0 | 0 | 0 | 0 | 0 | 0.0 | 0 | 0.0 | 0 | 0.0 |
| chest | 0 | 0.0 | 0 | 0 | 0 | 0 | 0 | 0 | 0.0 | 0 | 0.0 | 0 | 0.0 |
| upper legs | 0 | 0.0 | 0 | 0 | 0 | 0 | 0 | 0 | 0.0 | 0 | 0.0 | 0 | 0.0 |
| lower legs | 15 | 0.5 | 0.0066 | 0.0066 | 0 | 0 | 7 | 8 | 0.0 | 1.000 | 0.0 | 0.0896 | 0.0 |
| arms | 3,214 | 99.5 | 0.0096 | 0.0050 | 0 | 0 | 2,806 | 408 | 82.1 | 0.898 | 0.0 | 0.0098 | 100.0 |
| other/unclassified | 0 | 0.0 | 0 | 0 | 0 | 0 | 0 | 0 | 0.0 | 0 | 0.0 | 0 | 0.0 |

### Combined across the three clips (167,114 samples)

| Region | Samples | Share % | Max depth m | > 1 cm | > 2 cm | Outside all capsules | Inside a capsule |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| pelvis | 133,750 | 80.0 | 0.0524 | 62,591 | 22,936 | 133,282 | 468 |
| abdomen | 8,307 | 5.0 | 0.0231 | 1,208 | 16 | 8,307 | 0 |
| chest | 8,424 | 5.0 | 0.0631 | 5,362 | 2,146 | 8,424 | 0 |
| upper legs | 4,167 | 2.5 | 0.0418 | 1,600 | 808 | 3,817 | 350 |
| lower legs | 2,841 | 1.7 | 0.0243 | 1,264 | 180 | 2,818 | 23 |
| arms | 9,022 | 5.4 | 0.0229 | 48 | 8 | 8,500 | 522 |
| other/unclassified | 603 | 0.4 | 0.0202 | 165 | 1 | 603 | 0 |
| total | 167,114 | 100.0 | | 72,238 | 26,095 | 165,751 | 1,363 |

**What the spatial distribution says.**

- **The pelvis dominates: 133,750 samples (80.0 % of all skin penetration), 22,936 of them
  deeper than 2 cm and up to 5.24 cm deep.** On `pose_puppet` 124,582 pelvis samples alone
  (90.4 % of that clip) reach p95 3.39 cm and max 4.56 cm inside the skin while the skirt lies
  on the lap; on `parkour` 9,168 pelvis samples peak at 5.24 cm. The pelvis and abdomen together
  are 142,057 samples (85.0 %).
- **The chest is a separate parkour-only cluster: 8,424 samples (32.3 % of parkour), max
  6.31 cm - the deepest single sample of all three clips - p95 4.22 cm, 2,146 deeper than
  2 cm.** Every one of them is outside all capsules; the nearest capsule is the hips capsule
  (4,087 samples) or a thigh capsule (4,337), i.e. no torso capsule exists, and the hips
  capsule surface is only 5.5-6.5 mm from the worst chest samples.
- **The arms (hands and fingers) are the whole of `moving_chair` (99.5 %, 3,214 samples) and
  10.4 % of `parkour` (2,724).** These are shallow on `moving_chair` (max 9.6 mm) but reach
  2.29 cm on `parkour`; 96.7-100 % of arm samples are within 3 cm of a finger joint (median
  8.6-9.8 mm), the dominant weight is high (mean 0.90-0.92) and the nearest capsule is a hand
  capsule 1.1-1.8 cm *outside* its surface: the fingers extend past the hand capsule.
- **The lower legs are a parkour cluster: 2,826 samples (10.8 %), max 2.43 cm, 1,264 > 1 cm,
  99.4 % outside all capsules at a mean +13.6 mm from the right lower-leg capsule surface.**
  The lower-leg triangles are rigid (blended share 31.3 %, dominant weight 1.000), so this is a
  capsule-radius shortfall, not a skinning artefact.
- **`upper legs` 4,167 (2.5 %) and `other/unclassified` 603 (0.4 %)** are the remaining
  explicit buckets; `other/unclassified` is not dropped: 442 of its samples on `pose_puppet`
  reach up to 20.2 mm deep next to the left lower-leg capsule (154 deeper than 1 cm), and 161
  parkour samples sit near the shins/ankles.
- **Blended skinning is widespread, not the discriminator.** Almost every triangle has two or
  more influences (blended share 77.6-100 % on the torso/legs, 82.1 % on moving-chair arms);
  the only region with a substantial low-dominant-weight share is the parkour abdomen (30.1 %
  with dominant weight < 0.5, mean 0.592) and chest (15.9 %, mean 0.635). Joint proximity is a
  strong discriminator only for the arms: 96.7-100 % of arm samples are within 3 cm of a
  finger joint; pelvis, abdomen, chest and leg samples are 0-1.1 % within 3 cm, with median
  joint distances of 8.0-12.9 cm. So the torso/pelvis/leg penetration is broad-surface
  collider shortfall, not a joint-crease or weight-blend failure.

## Part 3 - Temporal distribution

Per-frame rows live in the committed `per-frame-<clip>.json` files (frame, samples, pinned /
free, max depth, p95 depth, > 1 cm, > 2 cm, coverage split, per-frame layer accounting
`wholeSamples`/`bothLayers`/`neitherLayer`/`layerOnly`, worst sample classification and the
seven per-region counts, max depths and p95 depths). Skin penetration is **persistent, not a
set of transient spikes**:

| Clip | Frames with skin penetration | Clip frames | Contiguous spans | Spans of 1 frame | Longest span (frames) | Samples in that span | Samples in spans >= 10 frames | Deep (> 1 cm) frames |
| --- | ---: | ---: | ---: | ---: | --- | ---: | ---: | ---: |
| pose_puppet | 194 | 229 | 3 | 0 | 35..207 (173 frames) | 137,513 (99.8 %) | 137,809 (100.0 %) | 152 |
| parkour | 254 | 411 | 25 | 2 | 274..334 (61 frames) | 22,572 (86.6 %) | 24,155 (92.7 %) | 59 |
| moving_chair | 139 | 280 | 17 | 3 | 63..91 (29 frames) | 990 (30.7 %) | 2,610 (80.8 %) | 0 |

Longest spans and the clips' worst frames (deep order / count order):

| Clip | Span (frames) | Length | Samples | Max depth m | Deep frames | Worst frame by depth | Worst frame by count |
| --- | --- | ---: | ---: | ---: | ---: | --- | --- |
| pose_puppet | 35..207 | 173 | 137,513 | 0.0456 | 152 | 110 (863 samples, 0.0456 m) | 141 (2,102 samples, 0.0440 m) |
| pose_puppet | 2..20 | 19 | 296 | 0.0057 | 0 | | |
| parkour | 274..334 | 61 | 22,572 | 0.0631 | 50 | 312 (2,442 samples, 0.0631 m) | 312 (2,442 samples, 0.0631 m) |
| parkour | 21..50 | 30 | 579 | 0.0054 | 0 | | |
| parkour | 1..18 | 18 | 285 | 0.0054 | 0 | | |
| moving_chair | 63..91 | 29 | 990 | 0.0071 | 0 | | |
| moving_chair | 108..135 | 28 | 838 | 0.0096 | 0 | 114 (60 samples, 0.0096 m) | 267 (128 samples, 0.0059 m) |
| moving_chair | 173..193 | 21 | 233 | 0.0064 | 0 | | |

- **`pose_puppet` is one continuous event.** A single 173-frame span (frames 35..207, 75.5 % of
  the 229-frame clip) carries 99.8 % of the samples and all 152 deep frames; the two early
  spans (frames 2..20 and 27..28) are shallow (<= 5.7 mm). The worst frame (110) and the
  largest frame (141) are inside the same span; the per-frame p95 depth is 4.19 cm at frame 110.
- **`parkour` is one dominant 61-frame event plus shallow lead-in.** The 274..334 span carries
  86.6 % of the samples and 50 of its 61 frames are deep; its worst frame (312) also has the
  largest count (2,442 samples, p95 4.91 cm, 1,942 > 1 cm, chest 1,216 / pelvis 1,176 / abdomen
  47 / arms 3). Other spans (1..50, 93..104, 115..128) are shallow (<= 7.1 mm) except
  246..256 (11 frames, max 18.2 mm, 3 deep frames). The later frames 311-313 are the chest worst; frames 318 and 320 are a separate, small, deep
  inside-capsule cluster (199 and 261 samples, 80 and 211 inside a capsule).
- **`moving_chair` is low-amplitude but persistent.** No frame exceeds 1 cm. Its 139 frames
  form 17 spans; the three spans of at least 10 frames (63..91, 108..135, 173..193) cover
  80.8 % of the samples and track the hand near the lap/thigh; the count peak (frame 267, 128 samples, 0.59 cm) is
  outside all capsules and the depth peak (frame 114, 60 samples, 0.96 cm) is inside the
  right-hand capsule (-10.5 mm).

Worst rendered frames (the frames committed as images and their per-frame rows; coverage split
is outside all capsules / inside a capsule; region split is pelvis / abdomen / chest / upper
legs / lower legs / arms / other):

| Clip | Frame | Samples | Pinned | Max depth m | p95 m | > 1 cm | Cover out / in | Region split | Worst sample |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | --- | --- | --- |
| pose_puppet | 110 | 863 | 0 | 0.0456 | 0.0419 | 546 | 863 / 0 | 843/0/0/20/0/0/0 | pelvis, hips +4.7 mm, RightUpperLeg joint 6.0 cm |
| pose_puppet | 134 | 2,047 | 451 | 0.0446 | 0.0352 | 1,225 | 2,047 / 0 | 1,987/0/0/60/0/0/0 | pelvis, hips +4.9 mm, RightUpperLeg joint 6.3 cm |
| pose_puppet | 141 | 2,102 | 464 | 0.0440 | 0.0329 | 1,051 | 2,102 / 0 | 2,066/0/0/36/0/0/0 | pelvis, hips +5.1 mm, RightUpperLeg joint 6.5 cm |
| parkour | 311 | 2,293 | 629 | 0.0597 | 0.0388 | 1,615 | 2,291 / 2 | 1,164/282/845/0/0/2/0 | chest, hips +6.0 mm, Chest joint 3.1 cm |
| parkour | 312 | 2,442 | 800 | 0.0631 | 0.0491 | 1,942 | 2,439 / 3 | 1,176/47/1,216/0/0/3/0 | chest, hips +5.7 mm, Chest joint 3.4 cm |
| parkour | 313 | 1,986 | 793 | 0.0625 | 0.0404 | 1,232 | 1,983 / 3 | 995/0/988/0/0/3/0 | chest, hips +6.5 mm, Chest joint 3.1 cm |
| parkour | 318 | 199 | 197 | 0.0524 | 0.0444 | 139 | 119 / 80 | 190/0/0/7/0/2/0 | pelvis, hips -24.1 mm (inside), RightUpperLeg joint 5.2 cm |
| parkour | 320 | 261 | 258 | 0.0418 | 0.0349 | 172 | 50 / 211 | 94/0/0/164/0/3/0 | upper legs, rightUpperLeg -25.6 mm (inside), RightUpperLeg joint 4.8 cm |
| moving_chair | 114 | 60 | 37 | 0.0096 | 0.0065 | 0 | 28 / 32 | 0/0/0/0/0/60/0 | arms, rightHand -10.5 mm (inside), RightLittleProximal 8.6 mm |
| moving_chair | 116 | 53 | 22 | 0.0091 | 0.0066 | 0 | 27 / 26 | 0/0/0/0/0/53/0 | arms, rightHand -9.0 mm (inside), RightLittleProximal 6.9 mm |
| moving_chair | 250 | 0 | 0 | 0 | 0 | 0 | 0 / 0 | 0 | clothing-only frame (2 clothing markers) |
| moving_chair | 267 | 128 | 97 | 0.0059 | 0.0054 | 0 | 128 / 0 | 0/0/0/0/0/128/0 | arms, leftUpperLeg +5.7 mm, LeftThumbIntermediate 1.2 cm |
| moving_chair | 268 | 80 | 67 | 0.0056 | 0.0045 | 0 | 80 / 0 | 0/0/0/0/0/80/0 | arms, rightUpperLeg +5.6 mm, RightIndexDistal 7.5 mm |

## Part 4 - Existing capsule coverage: missing coverage vs solver-limited

Every skin-penetration sample is classified once by its nearest existing capsule and coverage
cause. Totals:

| Clip | Skin samples | Outside all capsules (missing coverage) | Inside a capsule but still penetrated (solver-limited) |
| --- | ---: | ---: | ---: |
| pose_puppet | 137,814 | 137,814 (100.0 %) | 0 (0.0 %) |
| parkour | 26,071 | 25,124 (96.4 %) | 947 (3.6 %) |
| moving_chair | 3,229 | 2,813 (87.1 %) | 416 (12.9 %) |
| combined | 167,114 | 165,751 (99.2 %) | 1,363 (0.8 %) |

Per clip, the nearest existing capsule (only capsules that are nearest to at least one sample
are listed; the remaining capsules of the eleven have zero samples; signed distance is to the
capsule surface, negative inside):

### pose_puppet

| Nearest capsule | Samples | Outside | Inside | Share % | Max depth m | p95 m | > 1 cm | Mean signed distance m |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| hips | 35,522 | 35,522 | 0 | 25.8 | 0.0456 | 0.0254 | 12,393 | +0.0086 |
| leftUpperLeg | 41,955 | 41,955 | 0 | 30.4 | 0.0444 | 0.0325 | 20,968 | +0.0073 |
| rightUpperLeg | 57,064 | 57,064 | 0 | 41.4 | 0.0455 | 0.0353 | 27,287 | +0.0066 |
| leftLowerLeg | 442 | 442 | 0 | 0.3 | 0.0202 | 0.0163 | 154 | +0.0167 |
| leftHand | 1,384 | 1,384 | 0 | 1.0 | 0.0080 | 0.0047 | 0 | +0.0162 |
| rightHand | 1,447 | 1,447 | 0 | 1.0 | 0.0079 | 0.0048 | 0 | +0.0138 |

### parkour

| Nearest capsule | Samples | Outside | Inside | Share % | Max depth m | p95 m | > 1 cm | Mean signed distance m |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| hips | 9,866 | 9,676 | 190 | 37.8 | 0.0631 | 0.0404 | 5,781 | +0.0094 |
| leftUpperLeg | 8,611 | 8,506 | 105 | 33.0 | 0.0225 | 0.0182 | 3,261 | +0.0073 |
| rightUpperLeg | 2,519 | 1,983 | 536 | 9.7 | 0.0418 | 0.0273 | 1,078 | +0.0060 |
| leftLowerLeg | 80 | 80 | 0 | 0.3 | 0.0077 | 0.0062 | 0 | +0.0184 |
| rightLowerLeg | 2,639 | 2,639 | 0 | 10.1 | 0.0243 | 0.0209 | 1,268 | +0.0136 |
| rightForearm | 79 | 0 | 79 | 0.3 | 0.0229 | 0.0226 | 46 | -0.0192 |
| leftHand | 828 | 818 | 10 | 3.2 | 0.0057 | 0.0045 | 0 | +0.0175 |
| rightHand | 1,449 | 1,422 | 27 | 5.6 | 0.0159 | 0.0048 | 2 | +0.0157 |

### moving_chair

| Nearest capsule | Samples | Outside | Inside | Share % | Max depth m | p95 m | > 1 cm | Mean signed distance m |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| leftUpperLeg | 620 | 620 | 0 | 19.2 | 0.0071 | 0.0055 | 0 | +0.0066 |
| rightUpperLeg | 1,028 | 1,020 | 8 | 31.8 | 0.0066 | 0.0044 | 0 | +0.0057 |
| rightLowerLeg | 1 | 1 | 0 | 0.0 | 0.0003 | 0.0003 | 0 | +0.0332 |
| leftHand | 480 | 464 | 16 | 14.9 | 0.0064 | 0.0047 | 0 | +0.0111 |
| rightHand | 1,100 | 708 | 392 | 34.1 | 0.0096 | 0.0056 | 0 | +0.0058 |

**Region x nearest capsule (where the nearest surface actually is).** The cross-tab (from the
per-sample CSV, local artifacts) makes the coverage hole explicit: on `pose_puppet` the 124,582
pelvis samples are nearest to rightUpperLeg (49,396), leftUpperLeg (41,125) and hips (34,061),
all outside; the 6,086 abdomen samples are nearest to rightUpperLeg (4,802) and hips (1,284),
all outside. On `parkour` the 8,424 chest samples are nearest to leftUpperLeg (4,337) and hips
(4,087), all outside; the 2,221 abdomen samples are nearest to hips (1,454) and leftUpperLeg
(767), all outside. On `moving_chair` 1,634 of the 3,214 arm samples are nearest to a thigh
capsule (rightUpperLeg 1,014, leftUpperLeg 620) and 1,580 to a hand capsule.

**The two causes kept separate.**

- **Missing coverage (165,751 samples, 99.2 %).** The whole `pose_puppet` skin penetration
  (137,814 samples) is missing coverage - the clip's capsule proxy overlap is 0, so no capsule
  constraint is even engaged there. On `parkour` 96.4 % (25,124) and on `moving_chair` 87.1 %
  (2,813) are outside all capsules. The nearest-capsule surfaces are only 5.6-9.4 mm from the
  torso/pelvis clusters at the worst samples (+4.6 to +9.4 mm; mean signed distance by nearest
  capsule +5.7 to +9.4 mm), and mean +11.1 to +17.5 mm for the finger-driven arm clusters,
  while the skin penetration reaches 4.6-6.3 cm: the collision capsules sit well inside the body
  skin surface, and there is no torso capsule at all. This is the dominant cause and the
  collision-geometry opportunity.
- **Solver / contact-resolution failure (1,363 samples, 0.8 %).** Where a sample is inside a
  capsule surface and still inside the skin: `parkour` 947 (pelvis 468, upper legs 350, arms
  114, lower legs 15 - nearest capsules rightUpperLeg 536, hips 190, leftUpperLeg 105,
  rightForearm 79, rightHand 27, leftHand 10), `moving_chair` 416 (rightHand 392, leftHand 16,
  rightUpperLeg 8), `pose_puppet` 0. The deepest inside-capsule cluster is the parkour
  rightForearm (79 samples, mean signed distance -19.2 mm, 46 deeper than 1 cm) and the
  parkour frames 318-320 (worst samples 24.1 mm inside the hips capsule and 25.6 mm inside the
  right-upper-leg capsule while 52.4 / 41.8 mm inside the skin). The hand clusters are mostly
  finger skin around the hand capsule (arm-region median joint distance 8.6-9.8 mm).

## Part 5 - Visualisation

`-vcDebugCloth on` is extended by the diagnostics overlay: the eleven capsules are cyan (the
worst skin sample's nearest capsule white), cloth particles are green/yellow as before, the
body-mesh **skin-layer boundary edges are blue and the clothing-layer boundary edges are
magenta** (skin geometry distinguished from clothing geometry), clothing-penetration markers
are magenta rings, skin-penetration markers are filled discs in the region colour (pelvis red,
abdomen orange, chest yellow, upper legs green, lower legs teal, arms blue-violet,
other/unclassified white) with a white ring when the sample is **outside all capsules**
(missing coverage), the worst skin sample's nearest skin triangle and marker are outlined in
white, and text at the top-left prints the clip name, frame, counts and the region legend with
colour swatches. `-vcDiagnosticFrames a,b,c` renders the listed frames in addition to the
`-vcEvery` stride.

Rendered diagnostic frames (1920 x 1080; the eight overlay PNGs were removed from the repository
in demo media rebuild while keeping the measured counts below; the overlay colours were verified by exact
pixel counts on each PNG: legend swatches 140 px per region colour, capsule cyan 3,200-4,510 px,
skin boundary 180-265 px, clothing boundary plus clothing markers 950-3,244 px, white worst
triangle/rings 1,100-3,800 px, text/legend band 1,780-2,050 bright px at the top-left):

| Clip | Frame | Why this frame | Overlay content (console counts) |
| --- | ---: | --- | --- |
| pose_puppet | 110 | worst skin depth (45.6 mm, pelvis) | 863 skin markers (all pelvis/upper legs, all outside capsules), 4,192 clothing markers, nearest capsule hips +4.7 mm, influence 3, dominant 0.910 |
| pose_puppet | 134 | clothing-layer worst frame (0.0940 m) for the skin vs clothing distinction | 2,047 skin markers, 3,844 clothing markers, worst skin 44.6 mm pelvis, hips +4.9 mm |
| pose_puppet | 141 | largest skin sample count (2,102) | 2,102 skin markers, 3,991 clothing markers, worst 44.0 mm pelvis, hips +5.1 mm |
| parkour | 312 | worst skin depth and largest count (63.1 mm, 2,442 samples) | 2,442 skin markers (chest 1,216 / pelvis 1,176), 3,339 clothing markers, nearest capsule hips +5.7 mm, 2,439 outside / 3 inside |
| parkour | 320 | inside-capsule cluster (solver-limited) and clothing-layer worst frame (0.1008 m) | 261 skin markers, 696 clothing markers, 50 outside / 211 inside, worst 41.8 mm upper legs with rightUpperLeg -25.6 mm |
| moving_chair | 114 | worst skin depth (9.6 mm, arms) | 60 skin markers, 137 clothing markers, 28 outside / 32 inside, worst rightHand -10.5 mm |
| moving_chair | 250 | clothing-only frame (skin layer clear, clothing worst 0.0488 m) | 0 skin markers, 2 clothing markers (magenta rings only) |
| moving_chair | 267 | largest skin count (128), all outside all capsules | 128 skin markers, 0 clothing markers, worst 5.9 mm arms, leftUpperLeg +5.7 mm |

## Prioritised collision-geometry improvement candidates (measured evidence; NOT implemented)

Nothing below was implemented: the eleven capsules and `-vcCollisionProfile off` are
unchanged. Each candidate names the measured cluster, the nearest existing capsule(s), the
coverage cause and how many samples and how deep the cluster is. Earlier rejected candidates
(collision-coverage sweep pelvis/torso proxies, collision-profile prototype pelvis boxes and torso boxes, layer-split re-test, and the
pelvis/hip skin-envelope box pelvis/hip skin-envelope box fitted to the whole pelvis skin cloud; see
[collision-profile.md](collision-profile.md))
remain rejected; every candidate here would have to pass the same guards (skin inside / > 2 cm /
worst depth, parkour proxy > 1 cm and free > 1 cm, arm-end run, stretch, solve <= 50 ms,
pose_puppet drape lap/floor).

1. **Pelvis / hip skin-envelope coverage - the largest cluster.** 133,750 pelvis samples
   (80.0 % of all skin penetration, 62,591 > 1 cm, 22,936 > 2 cm, max 5.24 cm) plus 4,167
   upper-leg samples; 133,282 of the pelvis samples are outside all capsules, nearest to the
   hips (+8.6 mm mean on pose_puppet, +9.4 mm on parkour), leftUpperLeg (+7.3 mm) and
   rightUpperLeg (+6.6 mm). The existing hips radius (0.095 m) and thigh radii (0.092 m) sit
   far inside the pelvis skin envelope (the collision-profile prototype fit measured pelvis radial extent median
   0.114 / p95 0.178 / max 0.211 m; thigh max 0.090 m). A candidate is a pelvis/hip primitive
   fitted to the skin envelope rather than to the bone radius; the known hazard from the
   rejected sweeps is that a larger or extra pelvis volume also swallows the lap/floor wedge
   and fails the pose_puppet drape guard (the collision-profile prototype pelvis boxes overlapped the hips capsule
   by up to 0.165 m and dropped the floor contact 59.67 -> 56.13-57.74 %). This diagnostic
   shows where the surface is missing (outside the current capsule surface, 6-9 mm at the
   worst samples, up to 4.6-5.2 cm inside the skin) rather than proposing a radius. The
   pelvis/hip skin-envelope box round fitted and swept one such candidate (a single oriented box over the whole
   pelvis skin cloud): it cuts the pose_puppet skin-layer inside count 137,814 -> 11,882 and
   parkour 26,071 -> 18,272 but fails a tiered major guard on walk, moving_chair and
   pose_puppet and drops the pose_puppet drape floor to 54.11 % against the 57 % bar; the
   numbers are in [collision-profile.md](collision-profile.md).
2. **Torso (chest and abdomen) coverage.** 16,731 samples (10.0 % of all skin penetration):
   chest 8,424 (all parkour, max 6.31 cm - the deepest of all clips - p95 4.22 cm, 2,146
   > 2 cm, 100 % outside all capsules, nearest capsule leftUpperLeg 4,337 / hips 4,087, only
   5.5-6.5 mm from the worst samples) and abdomen 8,307 (max 2.31 cm, 100 % outside, nearest
   hips/leftUpperLeg). There is no torso capsule in the production eleven; the nearest
   existing capsule is the top of the hips capsule or a thigh capsule. A chest/abdomen
   primitive on the body-skin surface is the geometric candidate; the collision-profile prototype torso boxes and
   the uniform torso capsule were rejected on the drape lap guard and the open-blouse-bowl
   contact, and the layer-split re-test showed the torso box lowered parkour skin counts but
   raised the worst skin depth (0.0711 vs 0.0631 m) and failed the non-body-mesh guards.
3. **Hand / finger coverage.** 9,022 arm samples (5.4 %, 99.5 % of moving_chair, 10.4 % of
   parkour); 8,500 outside all capsules, nearest to a hand capsule (mean signed distance
   +11.1 to +17.5 mm outside the surface in the missing-coverage clusters) or a thigh capsule
   (1,634); 96.7-100 % within 3 cm of a finger joint
   (median 8.6-9.8 mm), 2-4 influences, dominant weight 0.80-1.00. The hand capsule runs from
   the wrist to the middle-finger proximal bone (0.30 of the forearm length on humanis-default),
   so the fingers and finger-side skin extend past it. A candidate is an extended hand capsule
   (toward the finger tips) or finger segments; measured gap ~1.4-1.8 cm beyond the current
   hand capsule surface. This cluster is shallow on moving_chair (<= 9.6 mm) but reaches
   2.29 cm on parkour and includes the 392 moving_chair right-hand inside-capsule samples.
4. **Lower-leg capsule radius.** 2,841 lower-leg samples (1.7 %; 2,826 on parkour, 10.8 % of
   that clip; max 2.43 cm, 1,264 > 1 cm); 99.4 % outside all capsules with a mean +13.6 mm
   from the right lower-leg capsule surface, rigid weights (dominant weight 1.000). The
   production lower-leg capsule radius is 0.050 m while the collision-profile prototype rest-pose fit measured
   lower-leg radial extent max 0.085 m; a mesh-derived lower-leg radius (the fit's ~0.086 m
   effective) is the candidate, not a weighting change.
5. **Solver-limited contact-resolution clusters (not a new collider).** 1,363 samples (0.8 %)
   are inside a capsule surface and still inside the skin: rightHand 392 + leftHand 16 on
   moving_chair, rightForearm 79 on parkour (mean signed distance -19.2 mm, 46 > 1 cm),
   rightUpperLeg 536 / hips 190 / leftUpperLeg 105 on parkour vault frames 318-320, plus
   rightHand 27 / leftHand 10 / rightUpperLeg 8. The parkour arm-sweep check reports 58
   cloth-edge crossings, and the deepest inside-capsule samples (24.1-25.6 mm inside the
   capsule, 41.8-52.4 mm inside the skin) sit in the frames where the skirt is squeezed between
   the vault box and the thigh. This is a solver/contact-resolution opportunity (iterations,
   surface collisions, CCD) rather than a collider one; the surface-collision sweep/depenetration/margin sweep sweeps of
   surface collisions, margin and depenetration were rejected on solve cost and guard
   regressions.
6. **Other/unclassified bucket (0.4 %, 603 samples).** The explicit bucket is small but not
   empty: 442 pose_puppet samples (max 2.02 cm, 154 > 1 cm) are nearest the left lower-leg
   capsule (+16.7 mm mean) and 161 parkour samples sit near the shins; the region rule maps
   feet/toes and non-humanoid bones here. Verify whether these are foot/ankle skin (a region
   rule question) before treating them as a collider target; they are not silently dropped in
   any table.

## Verification and deliverables

- `dotnet test`: 440 tests passing (435 before; 5 new `BodyMeshLayerAccountingTests`).
- Compile without Obi and with `OBI_PRESENT`: both Unity batch-mode compile checks report no
  `error CS`; no Obi file is committed.
- Deterministic validation preserved: the three diagnostic runs reproduce the layer-split base
  skin and whole-body numbers exactly (table above); the eight committed sequence reports and
  debug images in `docs/validation/unity-visual/` are unchanged.
- Deliverables: this note; the per-frame machine-readable files in
  [`penetration-diagnostics/`](penetration-diagnostics/); the generator/identity checker
  [`penetration_diagnostics.py`](penetration_diagnostics.py); the accounting helper and tests
  `src/VrmSomaRetarget/Validation/BodyMeshLayerAccounting.cs` and
  `tests/VrmSomaRetarget.Tests/BodyMeshLayerAccountingTests.cs`; the rig/overlay instrumentation
  in `tools/unity-visual-check/Assets/` and the option/field documentation in
  `tools/unity-visual-check/README.md` (the eight overlay PNGs originally committed in
  `unity-visual/` were removed in demo media rebuild).
- No production collider, solver parameter or guard was changed; the prioritised candidates
  above are a read-only diagnosis for a future round.

The targeted-capsule round re-tested the capsule candidates of this note with two new local-rig sweep
switches (`-vcLowerLegRadius`, `-vcHandCapsuleExtension`) and the existing `-vcHipsRadius`: the
lower-leg radius {0.055, 0.065, 0.075, 0.085} m on parkour and moving_chair, the hand capsule
extension {0.010, 0.020} m on moving_chair and parkour, the hips radius {0.100, 0.105} m on
pose_puppet, parkour and walk, plus the four scenario clips for every candidate cell. No candidate
passes every guard, so the production capsules are unchanged and no threshold was relaxed; the
guard matrix, the base reproduction and the per-family reading are the section "Targeted capsule
refinements from the skin-penetration diagnostics" in [`unity-visual.md`](unity-visual.md).

## Final disposition under the ratified tiered guard (2026-12-30)

All six candidate families above were re-assessed at the current tip (`0c14abc`, 619 tests, 100
public types) against the ratified tiered acceptance guard
([`acceptance-guard-tiers.md`](../research/acceptance-guard-tiers.md)) and the opt-in
retargeting passes landed since the original sweeps (SOMA-77 relaxed-hand finger expansion,
`HandContactSolver`, `TwoHandConstraint`, `JointLimitSolver`, `MotionSmoother`, `ContactBlender`,
`ContactIkOptions.Stabilized`, `BodyOrientationCoordinator`, and `CollisionAwarenessSolver` +
`EnvironmentObstacle`).

**Ruling: all six Obi skirt-cloth collision-geometry candidate families are CLOSED as rejected for
the 1.0 production configuration.** The Unity/Obi visual-check rig keeps the eleven production
capsules and `-vcCollisionProfile off`, no guard threshold is relaxed, and no skinned-mesh
collider or runtime mesh signed-distance field will be added to the core `VrmSomaRetarget`
library (per [`skinned-mesh-collision-detection.md`](../research/skinned-mesh-collision-detection.md)
§6). Closed-primitive SDFs now live in `VrmSomaRetarget.Collision` (`CollisionPrimitiveGeometry`
and `EnvironmentObstacle`) for kinematic body–environment clearance (`CollisionAwarenessSolver`),
while cloth and rigid-body mesh physics stay outside the engine-independent core library.

| # | Candidate family | Cluster | Ratified tiered-guard sweep result | Effect of recent retargeting passes | Final ruling |
| --- | --- | --- | --- | --- | --- |
| 1 | **Pelvis / hip skin-envelope** (`hips100`/`105`, 3-box `pelvis`/`hips_box`/`lateral`, `hips_pelvis_envelope_box`) | 133,750 samples (80.0 %), 22,936 > 2 cm, max 52.4 mm | **FAIL across every sweep:** `hips100` 4 FAIL / 1 WARN / 2 PASS (`walk` proxy > 1 cm `0 -> 5`, worst `+10.8 %`; `parkour` arm run `29 -> 31`; `hand_on_thigh` worst `+10.7 %`); `hips105` 3 FAIL; collision-profile prototype/1288 boxes fail `parkour` proxy/free/arm-run and `pose_puppet` drape floor; pelvis/hip skin-envelope box `hips_pelvis_envelope_box` cuts `pose_puppet` skin `-91.4 %` (`137,814 -> 11,882`) and `parkour` `-29.9 %` (WARN) but FAILs `walk` (proxy `9 -> 33`, skin `746 -> 776`), `moving_chair` (> 1 cm `0 -> 2`, skin `3,229 -> 3,300`), and `pose_puppet` (proxy `0 -> 51`, drape floor `59.67 -> 54.11 % < 57 %` bar) due to `-184 mm` overlap with the base hips capsule. | Opt-in kinematic passes do not change Obi cloth-vs-pelvis overlap; `CollisionAwarenessSolver` reuses `CollisionProfileDocument` for body–environment clearance without altering Obi. | **Rejected (closed).** Keep 11 capsules / `-vcCollisionProfile off`; revisit only if the base hips capsule is replaced (not overlapped) in a future host physics track. |
| 2 | **Torso (chest & abdomen)** (`spine_box`, `chest_box`, `upper_chest_box`, uniform torso capsule) | 16,731 samples (10.0 %): chest 8,424 (max 63.1 mm, parkour) + abdomen 8,307 (max 23.1 mm) | **FAIL (Tier-1 Critical + Major):** even on the skin-only metric, `torso` fails `parkour` `armSweepCrossings` `58 -> 70` (Tier-1 Critical), `proxy > 1 cm` `555 -> 1,026`, `free > 1 cm` `184 -> 727`, skin worst depth `63.1 -> 71.1 mm`, and `pose_puppet` drape lap `37.19 -> 35.92 %`. Pushing cloth off torso skin traps it in the open blouse bowl. | `BodyOrientationCoordinator` reduces spine twist kinematically (`pose_puppet` `4.88° -> 1.66°`) and `CollisionAwarenessSolver` clears torso-vs-environment obstacles, but neither removes the blouse-bowl cloth geometry obstruction. | **Rejected (closed).** Keep no torso collider in the 11 production capsules. |
| 3 | **Hand / finger extension** (`he010` +10 mm, `he020` +20 mm) | 9,022 samples (5.4 %; 99.5 % of `moving_chair`, max 9.6 mm; `parkour` max 22.9 mm) | **FAIL (Tier-1 Critical + Major):** both `he010` (4 FAIL) and `he020` (3 FAIL) breach Tier-1 arm-end substep tunnelling on `parkour` (`1.363x` and `1.382x > 1.344x` baseline) and fail major guards on `parkour`, `moving_chair`, `sit_on_floor`, and (`he010`) `arms_crossing`. | SOMA-77 relaxed-hand expansion curls all 30 finger bones (`6.34°–34.22°`) and `HandContactSolver` / `TwoHandConstraint` align hands kinematically; extending rigid hand cloth capsules still increases tip substep speed on fast swings. | **Rejected (closed).** Keep current hand capsule length; use SOMA-77 finger curl and opt-in `HandContactSolver`. |
| 4 | **Lower-leg capsule radius** (`ll055` / `ll065` / `ll075` / `ll085` vs base 0.050 m) | 2,841 samples (1.7 %; 2,826 on `parkour`, max 24.3 mm) | **FAIL across all four radii:** `ll055` (2 FAIL: `parkour` `free > 1 cm` `+201 %`, `moving_chair` skin `+26`), `ll065` (2 FAIL incl. Tier-1 Critical `parkour` sweep crossings `58 -> 62`), `ll075` (3 FAIL / 1 WARN: `moving_chair` skin `+20`, `hand_on_thigh` skin `+10` / worst `+3.79 %`, `sit_on_floor` skin `17 -> 21`), `ll085` (3 FAIL / 2 WARN: `parkour` `> 2 cm` `+112`, `moving_chair` worst `+1.07 %`, `hand_on_thigh` worst `+2.90 %`). | `ContactIkOptions.Stabilized` and `CollisionAwarenessSolver` stabilize foot contact and leg–obstacle clearance without changing `parkour` cloth collision; no single radius passes all clips simultaneously. | **Rejected (closed).** Keep production lower-leg capsule radius `0.050 m`. |
| 5 | **Solver-limited clusters** (Obi iterations, surface collisions, CCD, behaviour map) | 1,363 samples (0.8 %): `parkour` 947 (vault squeeze), `moving_chair` 416, `pose_puppet` 0 | **FAIL across surface-collision sweep/1286 and seated-skirt floor..1334:** surface collisions/depenetration failed solve-time (> 50 ms Critical) and guard regressions; the cleanest seated behaviour-map point (`-vcBehaviourMap ramp -vcBehaviourLeashCompliance 0.002`) still failed `drapeLap` (`19.07 % < 35 %`), total `proxy > 1 cm` (`4 -> 11`), and `skinWorst` (`+1.6 mm`). `parkour` frames 282–293 / 318–320 are accepted baseline clip content (tiered-guard disposition; demo uses spring-bone skirt). | Host-supplied prop boxes (e.g. a vault box) can now be avoided upstream at the kinematic level via `EnvironmentObstacle` + `CollisionAwarenessSolver` without altering Obi solver defaults. | **Rejected for production Obi defaults (closed).** Keep Obi solver defaults and behaviour overrides default-off. |
| 6 | **Other / unclassified bucket** (ankles/feet/toes and non-humanoid weights) | 603 samples (0.4 %): `pose_puppet` 442 (max 20.2 mm), `parkour` 161 (max 11.9 mm) | **No collider candidate warranted:** 0.4 % of total skin samples at the ankle/foot boundary; adding ankle/foot colliders risks lifting the lying skirt hem off the floor (`pose_puppet` 57 % drape-floor bar). | `--floor-clamp` and `ContactIkOptions.Stabilized` handle ground/foot placement cleanly without adding cloth colliders. | **Rejected / closed as non-target.** Keep explicit accounting in `BodyMeshLayerAccounting` (never dropped). |
