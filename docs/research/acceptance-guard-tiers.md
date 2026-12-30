# Acceptance guard tiers: the tiered guard model and the targeted-capsule sweep re-scored under it

This note proposes a tiered guard model for the Unity visual-check acceptance numbers and
re-scores the targeted-capsule capsule-refinement sweep under it: the 58 runs (8 base, 50 candidate
cells) whose matrix is the section "Targeted capsule refinements from the skin-penetration
diagnostics" in [`docs/validation/unity-visual.md`](../validation/unity-visual.md),
with the reports under `artifacts/unity-visual-t1290/sweep/` (local, not committed).

**Status: ratified by the owner on 2026-12-29.** The model applies to acceptance rounds from
that date. The ratification changes no production configuration, threshold, guard or report:
the targeted-capsule decision stands (no candidate passes the model either; the eleven production
capsules and their values are unchanged). The two prerequisites of section 4.1.6 have since
been met: the sequence report carries the memory fields (section 2.5), and a solve-time outlier
is repeated on a quiet host before it counts (section 2.5). The two parkour baseline defects
are recorded as accepted baseline defects (section 2.2): `parkour.json` stays the
committed clip and the recorded baseline is the exemption under the unchanged absolute bars.

The model answers a point raised in a review of the validation approach (2026-12-28): the guard
is binary - a candidate fails if any metric rises by even one sample on any clip - and while a
relative tolerance for small clips is reasonable, the absolute change must be judged as well
(0 to 5 samples is not "just relative"), and the per-guard results must be kept rather than
collapsed into one score.

## Answer

- **Five tiers, one verdict per metric, one verdict per cell.** Critical safety (absolute,
  always fails), major regression (absolute + relative tolerance), quality, performance and
  minor variation. Each metric is judged on its own and keeps its tier; the cell verdict is
  PASS (nothing moved), WARN (only movements inside tolerance) or FAIL (a critical breach, or a
  movement past the major tolerance).
- **The thresholds.** Counts: pass when the rise is <= ceil(1 % of the baseline) AND <= 10
  samples; worst depth: <= 1 % of the baseline AND <= 1 mm; a baseline of 0 has no relative
  allowance, so any rise fails; drape bars 35 % / 57 %; a stretch rise over 10 % and a solve
  rise over 5 % are quality and performance warnings; stretch > 20x, solve > 50 ms/frame,
  non-finite samples, mesh floor below -0.020 m, a changed failure set, sweep crossings and
  arm-end tunnelling are critical.
- **Re-score of the 50 candidate cells.** Old binary guard: 21 PASS, 29 FAIL. Tiered model:
  21 PASS, 5 WARN, 24 FAIL. Five cells change verdict, all FAIL -> WARN: pose_puppet hips100
  and hips105 (drape floor), arms_crossing ll075 and ll085 (1-2 samples), sit_on_floor ll085
  (worst depth +7 um). No cell that passed becomes a warning, and no candidate configuration
  becomes acceptable: each still fails at least two of its clips.
- **hips 0.100 stays rejected.** skin 137,814 -> 118,899 on pose_puppet (-13.7 %) still FAILs:
  walk proxy > 1 cm 0 -> 5 and worst depth 0.0056 -> 0.0062 m (+10.8 %), parkour arm run
  29 -> 31 (+6.9 %). The 0 -> 5 case is exactly what the review says must be judged
  absolutely; it is not rescued by a relative argument.
- **One new critical rule exposes a baseline defect.** The parkour baseline is already outside
  two absolute bars, arm sweep crossings 58 (bar 0) and arm-end substep motion 1.344x the
  particle radius (bar 1.0x). Recorded as accepted baseline defects (section 2.2): the
  committed `parkour.json` stays, because the repaired alternative doubles skirt skin penetration;
  the two arm-extension candidates raise the substep value further (1.363x, 1.382x) and are
  critical FAILs there.

## 1. Why the binary guard is a different barrier on every clip

### 1.1 The scale of the eight clips

| Clip | Frames | Skin inside | Skin > 1 cm | Skin > 2 cm | Whole inside | Worst depth (m) |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| stand_up | 61 | 7 | 0 | 0 | 1972 | 0.0012 |
| sit_on_floor | 61 | 17 | 0 | 0 | 1377 | 0.0047 |
| hand_on_thigh | 61 | 172 | 0 | 0 | 172 | 0.0051 |
| arms_crossing | 61 | 198 | 0 | 0 | 198 | 0.0050 |
| walk | 91 | 734 | 0 | 0 | 734 | 0.0056 |
| moving_chair | 280 | 3229 | 0 | 0 | 8663 | 0.0096 |
| parkour | 411 | 26071 | 11436 | 3035 | 56595 | 0.0631 |
| pose_puppet | 229 | 137814 | 60802 | 23060 | 449968 | 0.0456 |

The skin-layer count spans four orders of magnitude: 7 samples on stand_up and 17 on
sit_on_floor against 26,071 on parkour and 137,814 on pose_puppet. A one-sample rise is 14 % of
stand_up's 7 samples and 0.0007 % of pose_puppet's 137,814 - the same "must not rise" line is a
different barrier on every clip. The two 61-frame hand scenarios (172 and 198 samples) are
where the relative question bites: one sample is 0.5-0.6 %, two samples about 1 %.

### 1.2 What the binary guard did to the targeted-capsule sweep

Of the 50 candidate cells the binary guard passes 21 and rejects 29. Several rejections are for
a one-sample or sub-millimetre movement:

- arms_crossing ll075: skin 198 -> 199 (+1 sample, +0.51 %), whole 198 -> 199;
- arms_crossing ll085: 198 -> 200 (+2 samples, +1.01 %);
- sit_on_floor ll085: worst depth 0.004675 -> 0.004683 m (+0.000007 m, +0.16 %);
- pose_puppet hips100: drape floor 59.67 -> 59.20 % (-0.47 percentage points, -0.79 %) next to
  a skin-layer cut of 137,814 -> 118,899 (-13.7 %) and a worst depth cut of 0.0456 -> 0.0406 m
  (-11.1 %);
- parkour hips100: worst depth 0.0631 -> 0.0634 m (+0.33 mm, +0.53 %) and arm run 29 -> 31
  (+2 frames, +6.9 %) next to skin > 1 cm 11,436 -> 8,028 (-29.8 %) and > 2 cm 3,035 -> 2,312
  (-23.8 %).

The same sweep holds movements that must stay rejected: parkour he020 > 1 cm 11,436 -> 12,783
(+11.8 %), parkour ll055 free > 1 cm 184 -> 554 (+201 %), walk proxy > 1 cm 0 -> 5, and
moving_chair he020 whole-body 8,663 -> 11,872 (+37 %). A guard model has to keep the second list
rejected and still let the first list be weighed.

## 2. The tiered guard model

### 2.1 Verdicts

Each metric is judged on its own and keeps its own result; nothing is summed, weighted or
collapsed into one score. A cell's record is the list of its violated metrics with the tier of
each. Three verdicts:

- **PASS** - every guard unchanged or improved and every absolute bar holds.
- **WARN** - no critical breach and no movement past a major-regression tolerance, but at least
  one movement in the wrong direction inside tolerance (quality, performance, a minor-variation
  count, or a major-family metric inside its own tolerance). A WARN names the movement for the
  owner and does not veto a candidate by itself.
- **FAIL** - a critical-safety predicate is broken, or a major-regression metric (or a total
  count past its minor band) is beyond tolerance. A FAIL rejects the cell.

The cell verdict is the most severe verdict among its metrics.

### 2.2 Tier 1 - Critical safety (always FAIL)

| Check | Report field | Fails when |
| --- | --- | --- |
| non-finite samples | `nonFiniteParticleSamples` | > 0 |
| mesh floor | `meshMinY` (the drawn skinned mesh, cloth included) | < -0.020 m, the harness `MeshPenetrationLimit`; a mesh-floor entry in `failures` also fails |
| failure set | `failures` | the set of failure strings differs from the baseline's (either direction) |
| stretch, absolute | `clothMeshMaxEdgeStretchRatio` | > 20x |
| solve, absolute | `solveMeanMsPerFrame` | > 50 ms/frame |
| tunnelling | `armEndSubstepOverParticleRadius`, `armEndSubstepOverRestEdgeMin` | > 1.0x the particle radius or > 1.0x the minimum rest edge; where the baseline is already over 1.0 the bound is the baseline value |
| sweep crossings | `armSweepCrossings` | > 0 when the baseline is 0; > baseline when the baseline is > 0 |
| measurement validity | `syncStaleReads`, `gravityProbeMps2` | stale reads != 0; gravity probe off 9.807 m/s2 |

These are absolute: no improvement elsewhere trades against a critical breach. The failure
check is set equality with the baseline, not an empty list, because the coarse sweep runs carry
the same two stride failures in every cell (one rendered frame, no frame-to-frame change) and
the parkour prop-margin failure - 2 / 2 / 3 / 2 for walk / moving_chair / parkour / pose_puppet -
while the committed all-frames runs carry their own 0 / 2 / 15 / 3.

Two baseline defects. The parkour baseline already sits outside two absolute bars the tier-1
list carries over from the scenario thresholds: `armSweepCrossings` 58 (bar 0;
`docs/validation/unity-visual/motionbricks-parkour.sequence-report.json:9651`) and
`armEndSubstepOverParticleRadius` 1.344 (bar 1.0x, 5.4 mm per substep against the 4 mm particle
radius; `:9636`). Both are
the clip's own content - the right forearm passes through the right thigh over frames 282-293
([motionbricks-demos.md](../validation/motionbricks-demos.md) `:676-677`) - not a retargeting
defect. **Decision:** the committed `parkour.json` stays the MotionBricks output and
the two violations are recorded as accepted baseline defects. The measured alternative
`parkour-repaired.json` zeroes the crossings (58 -> 0) and the centreline hits
(28 -> 0 on SOMA, 25 / 18 / 27 -> 0 on the three characters; `motionbricks-demos.md` `:712-715`)
but doubles humanis-default skirt skin penetration (skin-layer inside 26,071 -> 53,341, > 2 cm
3,035 -> 3,974, prop overlap 145 -> 289 samples over 6 -> 10 frames; `:730-746`) - not a free
improvement. The repaired clip stays committed as the measured alternative for review; no media
were re-rendered and `parkour.json` is unchanged.

What accepted means for the guards. The absolute bars stay as they are: bar 0 for sweep
crossings and bar 1.0x the particle radius remain the targets, and the recorded baseline is the
exemption. Where a clip's baseline is already past a bar the critical rule is baseline-relative
(tier 1, sections 2.2 and 2.8), so on parkour it reads "no rise above the baseline":
`armSweepCrossings` > 58 and `armEndSubstepOverParticleRadius` > 1.344x FAIL, and a candidate is
measured against the recorded baseline. The candidate sweep is still judged against those
baselines and nothing was relaxed.

### 2.3 Tier 2 - Major regression (FAIL past tolerance)

Metrics: skin-layer > 1 cm, > 2 cm and worst depth; proxy > 1 cm; free > 1 cm.

Rule: pass when the change d = candidate - baseline is <= 0, or d <= the cap AND d <= 1 % of
the baseline - cap 10 samples for the counts, 1 mm for the worst depth. A movement inside the
tolerance is recorded (WARN); past it the metric is a major regression and the cell FAILs.

### 2.4 Tier 3 - Quality (WARN; FAIL only below the absolute bar)

- **Drape contact** (`drapeLapContactFraction`, `drapeFloorContactFraction`; pose_puppet only):
  the absolute bars are lap >= 35 % and floor >= 57 %, the drape guard the framework already
  records. Below either bar -> FAIL; a fall above the bar -> WARN.
- **Stretch** (`clothMeshMaxEdgeStretchRatio`): above 20x it is critical; a rise of more than
  10 % over the baseline and at most 20x -> WARN.
- **Visual inspection**: a reviewer's screen pass over the rendered frames and the debug
  overlay images; it has no number and a visible artefact is recorded as a WARN. The coarse
  sweep runs render one frame in 1000, so this applies to the all-frames runs.

### 2.5 Tier 4 - Performance (WARN; the absolute bar is critical)

- **Solve** (`solveMeanMsPerFrame`): above 50 ms/frame is critical; a rise of more than 5 % over
  the baseline and at most 50 ms -> WARN.
- **Quiet-host repeat rule.** A solve-time outlier is repeated on a quiet host before it
  counts: no concurrent disk scan, build or render. Only the repeated value is scored; both
  numbers are recorded. Precedent: moving_chair base read 55.4 ms and hand_on_thigh
  he020 read 51.1 ms while a disk scan held the host; the quiet-host repeats read 39.1 and
  33.6 ms, inside the 50 ms bar.
- **Memory** (`workingSetRiseBytes`, from `workingSetStartBytes` and `workingSetEndBytes`; plus
  `peakWorkingSetBytes`, `unityAllocatedBytes`, `unityReservedBytes`, `gcTotalMemoryBytes`):
  the sequence report carries these per character/clip fields from tiered-guard acceptance on (reports
  committed before it predate the field). The rule: the working set must not rise more than
  5 % over the baseline - a larger rise is a Performance WARN; there is no absolute bar. The
  targeted-capsule sweep predates the field, so nothing in that sweep measures it.

### 2.6 Tier 5 - Minor variation (WARN; past the band a major regression)

Metrics: the total counts - skin-layer inside (`bodyMeshSkinSurfaceInsideSamples`), whole-body
inside (`bodyMeshSurfaceInsideSamples`) and the arm run (`meshSurfaceArmLongestRunFrames`).

Rule: a rise is accepted as a minor variation (recorded, WARN) when d <= ceil(1 % of the
baseline) AND d <= 10 samples; beyond the band the change is scored as a major regression and
the cell FAILs. The relative leg is rounded up to the next whole sample because the counts are
integers (198 -> 2, 172 -> 2, 734 -> 8).

**When the baseline is zero the relative leg is zero.** Only the absolute leg is left, and a
rise is outside the band. That is the walk proxy > 1 cm 0 -> 5 case: five new samples deeper
than 1 cm where there were none is not a relative argument, it is a new defect, and it FAILs.

### 2.7 The numbers and where they come from

- **1 % relative.** One sample on the 172- and 198-sample hand scenarios is 0.58 % and 0.51 %;
  rounded up, the relative leg allows 2 samples there and 8 on walk (734). It is the smallest
  round fraction that lets the single-sample flips through without letting a 2 % movement pass.
- **10 samples absolute.** Read off the small-clip scale: the two 61-frame hand scenarios carry
  172 and 198 skin samples, so 10 samples is about 5 % of that scale; it is 0.09 % of parkour's
  11,436 > 1 cm samples and 0.016 % of pose_puppet's 60,802. It is a ceiling, not a floor: on
  clips below about 1,000 samples the relative leg binds first (sit_on_floor 1, the hand
  scenarios 2, walk 8); on the three larger clips the cap binds (10).
- **1 mm worst depth.** A tenth of the first depth bin (1 cm). The 1 % leg allows 0.63 mm on
  parkour's 63.1 mm and 0.46 mm on pose_puppet's 45.6 mm; the 1 mm cap would bind only if a
  baseline were deeper than 100 mm.
- **10 % stretch, 5 % solve, 35 % / 57 % drape.** Margins over the baseline for the two
  continuous deformation and timing numbers, and the framework's existing absolute drape bars.
- **Both legs must hold.** A relative-only rule has no meaning at a zero baseline, and an
  absolute-only band (e.g. +-50 samples) would allow 17 -> 67 on sit_on_floor; the conjunction
  answers the review's 0 -> 5 point and still lets a 1-sample flip on a 172-sample clip pass.

### 2.8 Metric-to-tier map

| Metric (report field) | Tier | Rule on a rise |
| --- | --- | --- |
| `nonFiniteParticleSamples` | Critical safety | > 0 -> FAIL |
| `meshMinY` | Critical safety | < -0.020 m -> FAIL |
| `failures` | Critical safety | set differs from the baseline -> FAIL |
| `clothMeshMaxEdgeStretchRatio` | Critical safety + Quality | > 20x -> FAIL; > 10 % over the baseline -> WARN |
| `solveMeanMsPerFrame` | Critical safety + Performance | > 50 ms -> FAIL; > 5 % over the baseline -> WARN |
| `armEndSubstepOverParticleRadius`, `armEndSubstepOverRestEdgeMin` | Critical safety | > 1.0x (or > baseline when the baseline is over 1.0: parkour 1.344) -> FAIL |
| `armSweepCrossings` | Critical safety | > 0 where the baseline is 0, or > baseline (parkour 58) -> FAIL |
| `syncStaleReads`, `gravityProbeMps2` | Critical safety | != 0, or != 9.807 -> FAIL |
| `bodyMeshSkinSurfaceInsideSamplesDeeperThan1cm` | Major regression | > 1 % and > 10 samples -> FAIL; inside -> WARN |
| `...InsideSamplesDeeperThan2cm` | Major regression | same |
| `bodyMeshSkinSurfaceWorstDepthM` | Major regression | > 1 % and > 1 mm -> FAIL; inside -> WARN |
| `meshSurfaceOverlapSamplesDeeperThan1cm` | Major regression | as > 1 cm |
| `meshSurfaceOverlapFreeDeeperThan1cm` | Major regression | as > 1 cm |
| `bodyMeshSkinSurfaceInsideSamples` | Minor variation | > ceil(1 %) or > 10 samples -> Major FAIL; inside -> WARN |
| `bodyMeshSurfaceInsideSamples` | Minor variation | same |
| `meshSurfaceArmLongestRunFrames` | Minor variation | same |
| `drapeLapContactFraction`, `drapeFloorContactFraction` | Quality | < 35 % / < 57 % -> FAIL; a fall above the bar -> WARN |
| `workingSetRiseBytes` (`workingSetStartBytes`, `workingSetEndBytes`, `peakWorkingSetBytes`, `unityAllocatedBytes`, `unityReservedBytes`, `gcTotalMemoryBytes`) | Performance | > 5 % over the baseline -> WARN |

### 2.9 What the model does not change

- It changes no absolute scenario threshold; the four scenarios' stated acceptance thresholds
  stand as written.
- It produces no score; the per-guard results are part of the record.
- It does not treat a baseline as perfect: a baseline past an absolute bar is recorded as a
  defect and the critical rule is baseline-relative there.
- It does not score the diagnostic fields that are not guards: the total proxy count, the
  whole-body > 1 cm / > 2 cm counts and worst depth, prop and floor overlap,
  `minParticleHeightM`, hand overlap. Several of them move in the sweep (e.g. parkour hips100
  total proxy 1,906 -> 2,049); they are open items, not verdict inputs.

## 3. Re-scoring the targeted-capsule sweep (58 runs)

### 3.1 Method

- Corpus: the 58 reports under `artifacts/unity-visual-t1290/sweep` (8 base runs and 50
  candidate cells); every candidate cell is compared with the base run of its own clip.
- The Old column reproduces the targeted-capsule binary guard (the rules of `analyze.py`); the New
  column applies section 2. The scorer is `artifacts/unity-visual-t1290/rescore_tiers.py`
  (local, not committed).
- Scored metrics are the ones the targeted-capsule guard scored (skin inside, > 1 cm, > 2 cm, worst
  depth, whole-body inside, proxy > 1 cm, free > 1 cm, arm run, stretch, solve, drape lap /
  floor, sweep crossings, failures) plus the new critical predicates of 2.2. Of those, the
  non-finite count, the mesh floor, the measurement validity fields and the failure set hold
  in all 58 runs.
- Tiers in the table: C critical safety; M major regression (breached); M accepted (a
  major-family metric inside tolerance); Q quality; P performance; V minor variation.

### 3.2 The re-score, one row per candidate cell

| Clip | Cell | Old | New | Tier of each violated metric |
| --- | --- | --- | --- | --- |
| parkour | he010 | FAIL | FAIL | C arm substep 1.363 > 1.344 x particle radius · M proxy>1cm 555->717 (+162, +29.19%); free>1cm 184->264 (+80, +43.48%) · Q stretch 14.17->15.74 (+11.0%) |
| parkour | he020 | FAIL | FAIL | C arm substep 1.382 > 1.344 x particle radius · M >1cm 11436->12783 (+1347, +11.78%); >2cm 3035->3288 (+253, +8.34%); proxy>1cm 555->773 (+218, +39.28%); free>1cm 184->278 (+94, +51.09%) |
| parkour | hips100 | FAIL | FAIL | M armrun 29->31 (+2, +6.90%) beyond the minor band · M accepted worst 0.0631->0.0634 (+0.0003 m, +0.53%) |
| parkour | hips105 | FAIL | FAIL | M proxy>1cm 555->671 (+116, +20.90%); worst 0.0631->0.0642 (+0.0011 m, +1.75%); whole 56595->60017 (+3422, +6.05%) beyond the minor band; armrun 29->42 (+13, +44.83%) beyond the minor band |
| parkour | ll055 | FAIL | FAIL | M >1cm 11436->11556 (+120, +1.05%); >2cm 3035->3140 (+105, +3.46%); proxy>1cm 555->993 (+438, +78.92%); free>1cm 184->554 (+370, +201.09%); skin 26071->26383 (+312, +1.20%) beyond the minor band; whole 56595->56987 (+392, +0.69%) beyond the minor band; armrun 29->43 (+14, +48.28%) beyond the minor band |
| parkour | ll065 | FAIL | FAIL | C sweep crossings 58 -> 62 · M >1cm 11436->12021 (+585, +5.12%); >2cm 3035->3438 (+403, +13.28%); skin 26071->26563 (+492, +1.89%) beyond the minor band; whole 56595->57238 (+643, +1.14%) beyond the minor band; armrun 29->33 (+4, +13.79%) beyond the minor band · Q stretch 14.17->16.09 (+13.6%) |
| parkour | ll075 | PASS | PASS | none |
| parkour | ll085 | FAIL | FAIL | M >2cm 3035->3147 (+112, +3.69%); proxy>1cm 555->579 (+24, +4.32%); free>1cm 184->210 (+26, +14.13%) |
| moving_chair | he010 | FAIL | FAIL | M proxy>1cm 52->65 (+13, +25.00%); free>1cm 43->45 (+2, +4.65%); whole 8663->9187 (+524, +6.05%) beyond the minor band · V armrun 19->20 (+1, +5.26%) |
| moving_chair | he020 | FAIL | FAIL | M proxy>1cm 52->111 (+59, +113.46%); free>1cm 43->69 (+26, +60.47%); whole 8663->11872 (+3209, +37.04%) beyond the minor band; armrun 19->24 (+5, +26.32%) beyond the minor band · M accepted worst 0.0096->0.0096 (+0.0000 m, +0.14%) |
| moving_chair | ll055 | FAIL | FAIL | M skin 3229->3255 (+26, +0.81%) beyond the minor band; whole 8663->8701 (+38, +0.44%) beyond the minor band |
| moving_chair | ll065 | FAIL | FAIL | M skin 3229->3261 (+32, +0.99%) beyond the minor band; whole 8663->8697 (+34, +0.39%) beyond the minor band |
| moving_chair | ll075 | FAIL | FAIL | M skin 3229->3249 (+20, +0.62%) beyond the minor band; whole 8663->8711 (+48, +0.55%) beyond the minor band |
| moving_chair | ll085 | FAIL | FAIL | M worst 0.0096->0.0097 (+0.0001 m, +1.07%) · V skin 3229->3238 (+9, +0.28%) |
| pose_puppet | hips100 | FAIL | WARN | Q drape floor 59.67->59.20 |
| pose_puppet | hips105 | FAIL | WARN | Q drape floor 59.67->58.61 |
| walk | hips100 | FAIL | FAIL | M proxy>1cm 0->5 (+5, +inf); free>1cm 0->5 (+5, +inf); worst 0.0056->0.0062 (+0.0006 m, +10.81%); skin 734->749 (+15, +2.04%) beyond the minor band; whole 734->749 (+15, +2.04%) beyond the minor band |
| walk | hips105 | FAIL | FAIL | M proxy>1cm 0->6 (+6, +inf); free>1cm 0->6 (+6, +inf); worst 0.0056->0.0059 (+0.0003 m, +4.62%) · V skin 734->737 (+3, +0.41%); whole 734->737 (+3, +0.41%) |
| arms_crossing | he010 | FAIL | FAIL | M worst 0.0050->0.0051 (+0.0001 m, +2.68%) |
| arms_crossing | he020 | PASS | PASS | none |
| arms_crossing | hips100 | FAIL | FAIL | M skin 198->201 (+3, +1.52%) beyond the minor band; whole 198->201 (+3, +1.52%) beyond the minor band |
| arms_crossing | hips105 | PASS | PASS | none |
| arms_crossing | ll055 | PASS | PASS | none |
| arms_crossing | ll065 | PASS | PASS | none |
| arms_crossing | ll075 | FAIL | WARN | V skin 198->199 (+1, +0.51%); whole 198->199 (+1, +0.51%) |
| arms_crossing | ll085 | FAIL | WARN | V skin 198->200 (+2, +1.01%); whole 198->200 (+2, +1.01%) |
| hand_on_thigh | he010 | PASS | PASS | none |
| hand_on_thigh | he020 | PASS | PASS | none |
| hand_on_thigh | hips100 | FAIL | FAIL | M worst 0.0051->0.0057 (+0.0005 m, +10.68%); skin 172->175 (+3, +1.74%) beyond the minor band; whole 172->175 (+3, +1.74%) beyond the minor band |
| hand_on_thigh | hips105 | FAIL | FAIL | M worst 0.0051->0.0054 (+0.0003 m, +5.35%) |
| hand_on_thigh | ll055 | PASS | PASS | none |
| hand_on_thigh | ll065 | PASS | PASS | none |
| hand_on_thigh | ll075 | FAIL | FAIL | M worst 0.0051->0.0053 (+0.0002 m, +3.79%); skin 172->182 (+10, +5.81%) beyond the minor band; whole 172->182 (+10, +5.81%) beyond the minor band |
| hand_on_thigh | ll085 | FAIL | FAIL | M worst 0.0051->0.0053 (+0.0001 m, +2.90%); skin 172->175 (+3, +1.74%) beyond the minor band; whole 172->175 (+3, +1.74%) beyond the minor band |
| sit_on_floor | he010 | FAIL | FAIL | M whole 1377->1439 (+62, +4.50%) beyond the minor band |
| sit_on_floor | he020 | FAIL | FAIL | M whole 1377->1551 (+174, +12.64%) beyond the minor band |
| sit_on_floor | hips100 | PASS | PASS | none |
| sit_on_floor | hips105 | PASS | PASS | none |
| sit_on_floor | ll055 | PASS | PASS | none |
| sit_on_floor | ll065 | PASS | PASS | none |
| sit_on_floor | ll075 | FAIL | FAIL | M skin 17->21 (+4, +23.53%) beyond the minor band · V whole 1377->1381 (+4, +0.29%) |
| sit_on_floor | ll085 | FAIL | WARN | M accepted worst 0.0047->0.0047 (+0.0000 m, +0.16%) |
| stand_up | he010 | PASS | PASS | none |
| stand_up | he020 | PASS | PASS | none |
| stand_up | hips100 | PASS | PASS | none |
| stand_up | hips105 | PASS | PASS | none |
| stand_up | ll055 | PASS | PASS | none |
| stand_up | ll065 | PASS | PASS | none |
| stand_up | ll075 | PASS | PASS | none |
| stand_up | ll085 | PASS | PASS | none |

### 3.3 Cells whose verdict changes

| Clip | Cell | Old | New | Tier of each violated metric |
| --- | --- | --- | --- | --- |
| pose_puppet | hips100 | FAIL | WARN | Q drape floor 59.67->59.20 |
| pose_puppet | hips105 | FAIL | WARN | Q drape floor 59.67->58.61 |
| arms_crossing | ll075 | FAIL | WARN | V skin 198->199 (+1, +0.51%); whole 198->199 (+1, +0.51%) |
| arms_crossing | ll085 | FAIL | WARN | V skin 198->200 (+2, +1.01%); whole 198->200 (+2, +1.01%) |
| sit_on_floor | ll085 | FAIL | WARN | M accepted worst 0.0047->0.0047 (+0.0000 m, +0.16%) |

### 3.4 Per candidate configuration

| Config | Clips | Old FAIL cells | New FAIL | New WARN | New PASS | Acceptable under the tiered model |
| --- | ---: | ---: | ---: | ---: | ---: | --- |
| ll055 | 6 | 2 | 2 | 0 | 4 | no |
| ll065 | 6 | 2 | 2 | 0 | 4 | no |
| ll075 | 6 | 4 | 3 | 1 | 2 | no |
| ll085 | 6 | 5 | 3 | 2 | 1 | no |
| he010 | 6 | 4 | 4 | 0 | 2 | no |
| he020 | 6 | 3 | 3 | 0 | 3 | no |
| hips100 | 7 | 5 | 4 | 1 | 2 | no |
| hips105 | 7 | 4 | 3 | 1 | 3 | no |

### 3.5 Reading the re-score

- **Tally.** Old: 21 PASS / 29 FAIL. Tiered: 21 PASS / 5 WARN / 24 FAIL. No cell that passed the
  binary guard becomes a WARN: the new rules (arm-end tunnelling, stretch-relative,
  solve-relative) flag no previously passing cell. Every remaining FAIL cell has a major breach;
  three also have a critical (parkour he010, he020, ll065).
- **The five changes are the small movements.** pose_puppet hips100 and hips105: the drape floor
  falls 0.47 and 1.06 percentage points (0.79 % and 1.77 %) against skin-layer cuts of 13.7 %
  and 25.4 %; above the 57 % bar, so quality WARN. arms_crossing ll075 / ll085: +1 / +2 samples
  on 198 (0.51 % / 1.01 %), inside the minor band (allowance 2). sit_on_floor ll085: worst
  depth +0.000007 m (+0.16 %), inside the major tolerance.
- **hips 0.100 (hips100): still rejected.** pose_puppet goes FAIL -> WARN (drape floor 59.67 ->
  59.20 %). parkour stays FAIL on arm run 29 -> 31 (+2 frames, +6.9 %; the minor band for 29
  frames is ceil(0.29) = 1). walk stays FAIL on proxy > 1 cm 0 -> 5, free > 1 cm 0 -> 5, worst
  depth 0.0056 -> 0.0062 m (+10.8 %) and skin 734 -> 749 (+2.04 %, eight-sample band).
  arms_crossing stays FAIL on skin +3 (+1.52 %, beyond the two-sample band) and hand_on_thigh
  on worst depth +10.68 % and +3 samples. The candidate's large improvements (pose_puppet skin
  -13.7 %, > 1 cm -18.0 %, worst depth -11.1 %) do not offset the walk's new > 1 cm samples:
  the model is a gate, not a score.
- **ll075: still rejected.** parkour PASS; moving_chair FAIL on skin +20 and whole-body +48
  (0.62 % / 0.55 %, inside 1 % but past the 10-sample cap); hand_on_thigh FAIL on +10 samples
  (+5.81 %) and worst depth +3.79 %; sit_on_floor FAIL on skin 17 -> 21 (+4, +23.53 %, beyond
  the 1-sample band); arms_crossing FAIL -> WARN; stand_up PASS.
- **he010: still rejected.** arms_crossing stays FAIL on the worst depth 0.00495 -> 0.00509 m
  (+0.13 mm, +2.68 %) - under a 3 % worst-depth leg it would flip (section 3.6); parkour and
  moving_chair fail on proxy > 1 cm / free > 1 cm (and, on parkour, the arm substep 1.363 >
  1.344); sit_on_floor fails on whole-body +62 (+4.50 %).

### 3.6 Sensitivity of the re-score to the thresholds

One parameter changed at a time from the proposed set (1 %, 10 samples, 1 %, 1 mm):

| Change | FAIL cells (of 50) | Verdicts that change |
| --- | ---: | --- |
| proposed set | 24 | - |
| relative count leg 1 % -> 2 % | 23 | arms_crossing hips100 FAIL -> WARN |
| count cap 10 -> 25 samples | 24 | none |
| count cap 10 -> 50 samples | 21 | moving_chair ll055, ll065, ll075 FAIL -> WARN |
| worst-depth relative 1 % -> 3 % | 22 | moving_chair ll085, arms_crossing he010 FAIL -> WARN |
| worst-depth relative 1 % -> 5 % | 22 | same two |
| worst-depth cap 1 mm -> 0.5 mm | 24 | none |

The proposed set is the strict end: it flips 5 of 29 rejections and every flip is a single
sample, 7 um or a drape fraction. The levers and what they would buy are the table above.

## 4. Recommendation

### 4.1 What to adopt

1. The five tiers and the PASS / WARN / FAIL ladder; a cell verdict is the most severe of its
   per-metric verdicts and the per-metric record is kept.
2. The thresholds as stated: 1 % relative with ceil for counts, 10 samples, 1 % / 1 mm for
   worst depth, 35 % / 57 % drape bars, 10 % stretch, 5 % solve.
3. The base-zero rule: a metric with a zero baseline has no relative allowance and any rise is
   outside the band (the walk proxy > 1 cm 0 -> 5 case).
4. WARN does not veto a candidate: a candidate whose only violations are WARNs goes to the
   owner with the movements named; any FAIL rejects the cell.
5. Not retroactive: the targeted-capsule decision stands, and under the tiered model no candidate
   becomes acceptable anyway (section 4.3).
6. The two prerequisites before the quality / performance tiers are used in anger are met: the
   sequence report carries the memory fields (section 2.5; per character/clip
   `workingSetStartBytes`, `workingSetEndBytes`, `workingSetRiseBytes`, `peakWorkingSetBytes`,
   `unityAllocatedBytes`, `unityReservedBytes`, `gcTotalMemoryBytes`), and a solve-time outlier
   is repeated on a quiet host before it counts (section 2.5).
7. The two parkour baseline defects (crossings 58, arm substep 1.344x) are recorded as accepted
   baseline defects: `parkour.json` stays the committed clip and
   `parkour-repaired.json` the measured alternative; the absolute bars stay the targets and the
   recorded baseline is the exemption (section 2.2).

### 4.2 The trade-off

The binary guard is a perfect regression barrier and a poor optimisation gate: on this sweep it
rejected 29 of 50 cells, 5 of them for a movement that is one or two samples, 7 um or 0.47
percentage points, while a 13.7 % cut of a 137,814-sample skin count sat in the same cell. The
tiered model keeps the barrier where the movement is real (24 cells still FAIL on a major
breach) and turns the smallest movements into named warnings. It is deliberately strict: the
recommended numbers flip 5 of 29 cells; looser values (section 3.6) are the owner's dials.

### 4.3 Would any candidate become acceptable?

No. Under the tiered model every one of the eight configurations still fails at least two of
its clips: ll055 and ll065 fail 2 of 6; ll075, ll085, he020 and hips105 fail 3; he010 and
hips100 fail 4. What changes is the composition of the rejection, not the verdict: e.g. ll075
moves from 4 FAIL cells to 3 FAIL + 1 WARN, and hips100 from 5 FAIL to 4 FAIL + 1 WARN, but
their remaining breaches are large (moving_chair skin +20 / whole-body +48 for ll075; walk
proxy > 1 cm 0 -> 5 and worst depth +10.8 % for hips100). The targeted-capsule decision and the
production capsules stay as they are.

### 4.4 What the owner would be ratifying

- the five tiers, the per-metric verdict record and the PASS / WARN / FAIL ladder;
- the numeric bands: 1 % relative (ceil for counts), 10-sample count cap, 1 % and 1 mm for worst
  depth, 35 % / 57 % drape bars, 10 % stretch, 5 % solve;
- the base-zero rule and the WARN-does-not-veto rule;
- the critical arm-end tunnelling rule and the parkour baseline defect it exposes;
- and explicitly not: any change to the production eleven capsules, any threshold applied in
  code, or any change to the targeted-capsule decision.

## 5. Limits and open items

- One sweep (50 candidate cells, 8 clips, one character, one garment, coarse render stride).
  The thresholds are a policy choice, not a measurement; section 3.6 names the levers.
- Memory is instrumented from tiered-guard acceptance on (per character/clip working-set and allocation
  fields, section 2.5); the targeted-capsule sweep predates the field, so its cells carry no memory
  numbers. Visual inspection (a reviewer pass, no number) remains unmeasured by a guard.
- Not scored (diagnostics only, some of which move): total proxy count, whole-body > 1 cm /
  > 2 cm / worst depth, prop and floor overlap, `minParticleHeightM`, hand overlap.
- The two parkour baseline defects are inherited from the baseline and recorded as accepted
  baseline defects (section 2.2); `parkour.json` stays the committed clip,
  `parkour-repaired.json` stays the measured alternative, and no media were re-rendered.
- The re-score is read-only: no code, configuration, threshold or report changed; the scorer is
  local (`artifacts/unity-visual-t1290/rescore_tiers.py`), not committed.
