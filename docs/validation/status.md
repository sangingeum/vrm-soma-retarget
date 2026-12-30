# Validation status

<!--
doc-type: record
owner: maintainers
last-verified: 2026-12-30
verified-against: 0c14abcd5cad98825ea71860695dbc6c22d5b693
related-code: src/VrmSomaRetarget/, tools/visual-clip-generator/, tools/unity-visual-check/, docs/validation/, .github/workflows/ci.yml
-->

## Snapshot at 8b79e26 (2026-12-29)

This record reconciles the repository at the tip of `main` with its validation claims, test
suite and CI history. It is a status snapshot, not a new measurement: every number below was
read from the cited file, test run or CI record on 2026-12-29.

**Checks run for this record.** Tip `8b79e265d0a559c3d51314001ea0330b288f2fcd`
(`fix(retarget): follow the source ankle height on the in-place blend frames`,
2026-12-29), `main`, clean working tree. `dotnet test -v q` on .NET SDK 10.0.405: **456
passed, 0 failed, 0 skipped** (total 456). `gh run list -R sangingeum/vrm-soma-retarget`:
**68 run records, all 68 `success`**; latest run **52467514043** on this commit
(2026-12-29T06:49:25Z). The repository has no `tools/lint.sh` and no day-gate script.

## Completed

| Area | Evidence |
| --- | --- |
| Library, VRM 0.x/1.0 and SOMA adapters, retarget core, VRMA export, 42-pair cross-rig matrix | [cross-rig.md](cross-rig.md) first section; covered by the CI `build-and-test` job |
| Motion producer readers (MotionBricks 366-value decoder, Kimodo NPZ reader) | [producers.md](producers.md); unit tests in CI |
| Opt-in foot-contact solve (root-motion path) | earlier pass, commit `eb718b0`; [MATH.md](../MATH.md) section 11.8 (`:1591-1599`); [foot-contact.md](foot-contact.md) `:1-122`; bar tests `tests/VrmSomaRetarget.Tests/FootContactTests.cs:110-181` |
| `--contact-ik` switch and the four-clip IK-off vs IK-on measurement on the three demo characters | tiered-guard evaluation, commit `24bfcc6`; [foot-contact.md](foot-contact.md) `:124-204`; `tools/visual-clip-generator/README.md:166-186`; `VisualClipGeneratorContactIkTests` |
| In-place ground-frame contact solve | earlier pass `008433f` and earlier pass `8b79e26`; [foot-contact.md](foot-contact.md) `:206-264`; [MATH.md](../MATH.md) `:1675-1703`; `ContactIkOptions.InPlace` defaults to `false` (`src/VrmSomaRetarget/Retarget/ContactIkOptions.cs:72`); `InPlaceFootContactTests` (8 facts); fixture `tools/visual-clip-generator/source-clip-demo-inplace.json` |
| Parkour repaired clip authored and re-measured | parkour-keyframe repair, commit `c443064`; [motionbricks-demos.md](motionbricks-demos.md) `:673-775`; [unity-visual.md](unity-visual.md) `:2240-2272`; clip committed as `tools/visual-clip-generator/demo-clips/parkour-repaired.json` |
| Four validation scenarios pass | motionbricks-demo, commit `3993b7e`; [unity-visual.md](unity-visual.md) `:342-347` (all four PASS), `:363-365`, `:429-490`; committed reports `docs/validation/unity-visual/scenario-*.sequence-report.json` (each has 0 failures) |
| Tiered acceptance guard model, ratified | tiered acceptance-guard, commits `739ca75` and `0849c81`; [acceptance-guard-tiers.md](../research/acceptance-guard-tiers.md) `:9-13`, `:384-386` |
| Collision-profile prototype (measured, rejected, default off) | collision-profile prototype, commits `9e37577` and `c417b61`; [collision-profile.md](collision-profile.md); recommendation at `:434-438` |
| Skin-penetration spatial and temporal diagnostics | spatial skin-penetration diagnostic, commits `3dfa2b9` and `12c03a1`; [penetration-diagnostics.md](penetration-diagnostics.md) `:376-384` |
| Research notes (collision architecture, skinned-mesh detection, proxy calibration, performance, framework, reuse audits, profile contract v2) | earlier validation rounds and earlier validation rounds; `docs/research/` |
| CI: both jobs green over the full history | `.github/workflows/ci.yml:8-44`; 68 runs, 68 `success`; latest run 52467514043 on this commit |

## Partially completed

- **Foot-contact solve adoption.** Of the 28 root-motion rows (four clips x seven fixtures),
only `soma_walk_demo` passes all four bars on all three demo characters; `pose_puppet`,
`moving_chair` and `parkour` each fail at least one bar ([foot-contact.md](foot-contact.md)
`:102-110`, `:184-189`). The solve is opt-in and off by default everywhere:
`TransferClip.Transfer(clip, target)` passes no options
(`src/VrmSomaRetarget/Retarget/TransferClip.cs:70-85`), the generator passes options only with
`--contact-ik` or `--contact-ik-inplace` (`tools/visual-clip-generator/Program.cs:156-187`), and
`ContactIkOptions.InPlace` defaults to `false`
(`src/VrmSomaRetarget/Retarget/ContactIkOptions.cs:72`). The committed demo media and
`tools/unity-visual-check/Assets/VisualCheckDataDemo/` are IK off
([foot-contact.md](foot-contact.md) `:126-131`, `:203-204`). The IK-on preview media exist only
out of tree (`artifacts/unity-visual-ik/preview/ik-on-*.mp4`; `artifacts/` is git-ignored,
`.gitignore:6`).
- **Validation reports match the tip.** Several statements still describe an earlier state;
they are listed under [Stale statements](#stale-statements-and-gaps) below.
- **Unity visual validation.** The top-level measurement is dated 2026-12-25 and its own note
says it was not re-run after the earlier pass/earlier pass clip-data regeneration
([unity-visual.md](unity-visual.md) `:11-24`); the harness applies the plain transfer without
the contact solve (`:210-212`). The demo clips, the four scenarios, penetration diagnostics and
the collision-profile sweep are separate later sections with their own dates.
- **Collision geometry (closed as rejected for 1.0 cloth rig).** Diagnostics and candidate sweeps
are complete (earlier validation rounds), and all six candidate families were formally closed
as rejected under the ratified tiered guard on 2026-12-30
([penetration-diagnostics.md](penetration-diagnostics.md#final-disposition-under-the-ratified-tiered-guard-2026-12-30),
[collision-profile.md](collision-profile.md#closed-disposition-2026-12-30)); production stays at
the eleven capsules with `-vcCollisionProfile off`, while closed-primitive body–environment
collision awareness landed in the core library (`CollisionAwarenessSolver`, `EnvironmentObstacle`).
- **Local-only validation layers.** The Unity visual check, the Obi skirt cloth, the scenario
renders, the MotionBricks demo generator and the ONNX inference check run locally and are not
in CI (see the CI-covered table below).

## Outstanding

- **tiered-guard acceptance and tiered-guard disposition are closed.** The 2026-12-29 audit recorded both as open; the board
has them `done`, and the 2026-12-30 reconciliation below records the fix for each: the memory
fields and the quiet-host rule in `bba2eff`, and the parkour baseline recorded as
accepted in `945e133` with the parkour demo keeping the spring-bone skirt
(`8a73ff8`). No item from that audit remains open.
- **Planned features not started:** hand contact preservation, automatic and manual bone mapping
override, a Unity package/adapter, Mixamo/BVH adapters (`README.md:109`), and a NuGet package
(`README.md:164`).
- **Collision-geometry candidates** from [penetration-diagnostics.md](penetration-diagnostics.md)
`:386-441` (pelvis/hip, torso, hand, lower-leg, solver-limited, other): **closed as rejected
(2026-12-30)** under the ratified tiered guard (see the [Reconciliation at tip](#reconciliation-at-tip-2026-12-30)
and [penetration-diagnostics.md](penetration-diagnostics.md#final-disposition-under-the-ratified-tiered-guard-2026-12-30)).
The Unity/Obi cloth rig keeps the eleven production capsules with `-vcCollisionProfile off`.
Closed-primitive SDFs now exist in `VrmSomaRetarget.Collision` (`CollisionPrimitiveGeometry`,
`EnvironmentObstacle`) for kinematic body–environment collision awareness
(`CollisionAwarenessSolver`), while skinned-mesh colliders and runtime mesh SDFs remain explicitly
out of scope for the core library.
- **Reusable character-physics core** is a research track only: the profile contract v2 note
lists the code changes an implementation round would make and states they are not in that
round ([profile-contract-v2.md](../research/profile-contract-v2.md) `:505-540`); the framework
note (`character-physics-validation-framework.md`) states the cell matrix and its cost.

## Gap analysis

### What is validated, previewed and unmeasured

| State | What it covers |
| --- | --- |
| **Validated and committed** (reproducible from a clean checkout or CI) | The 456-test suite in CI; the 42 cross-rig pairs ([cross-rig.md](cross-rig.md)); the 28 source-relative rows, IK off ([source-metrics.md](source-metrics.md)); the 28 foot-contact rows, IK off vs on ([foot-contact.md](foot-contact.md) `:38-122`); the 12 demo-character four-bar rows (`FootContactTests.cs:164-183`); the 46-frame in-place fixture on `humanis-default` ([foot-contact.md](foot-contact.md) `:240-245`); the six committed `.vrma` files through the Khronos glTF Validator and three-vrm playback (CI `validate-exports`); the committed visual-check clip data re-checked by `UnityVisualCheckDataTests`. |
| **Previewed only** (measured or rendered, local/out of tree) | The IK-on demo renders and clip data (`artifacts/unity-visual-ik/`); the parkour-keyframe repair production-rig re-measure of the repaired parkour clip (`artifacts/unity-visual-t1295/`, `unity-visual.md:2247`); the tiered-guard re-score scorer (`artifacts/unity-visual-t1290/rescore_tiers.py`, `acceptance-guard-tiers.md:7`, `:428`); the Obi skirt-cloth renders and scenario runs, which need a paid local Obi 7.2 install (`tools/unity-visual-check/README.md:302-330`). |
| **Unmeasured** | A visual inspection pass of the cloth frames (no number, `acceptance-guard-tiers.md:146-149`); IK-on mesh penetration and floor minima as a committed measurement (only the out-of-tree preview report covers the IK-on renders); the foot-contact bars on the four scenario clips (`sit_on_floor`, `stand_up`, `arms_crossing`, `hand_on_thigh` are not in `foot-contact.md`); the in-place solve on the other six fixtures, other clips and three characters (fixture is `humanis-default` only; the 60-sample in-place walk is not committed, `foot-contact.md:244-248`); a pelvis/hip proxy candidate under the ratified tiered guard (measured and not adopted, `3efddd2`). |

### CI-covered vs local-only

| Layer | Coverage |
| --- | --- |
| CI `build-and-test` | `.github/workflows/ci.yml`: .NET 10.0.x, `dotnet restore`, `dotnet build -c Release`, `dotnet test -c Release` - the 693-test suite, including `PublicApiContractTests`, `AssemblyVersionTests`, `ReadmeQuickStartContractTests`, `GoldenDatasetTests` (7-fixture golden regression dataset), `RuntimePoseBufferTests`, `RuntimeAnimationBlendingTests`, `CharacterProfileTests`, `RuntimeDiagnosticsTests`, `HandContactIkTests`, `TwoHandCoordinationTests`, `JointLimitTests`, `MotionSmoothingTests`, `ContactBlendingTests`, `FootContactStabilizationTests`, `BodyOrientationTests`, `CollisionAwarenessTests`, `MixamoAdapterTests`, `BvhReaderTests`, `CustomSkeletonMappingTests`, `BoneMappingOverrideTests`, `AutoBoneMapperTests`, `BatchRetargeterTests`, `SimdQuaternionMathTests`, `CacheTests`, `AnimationCompressionTests`, `FootContactTests`, `InPlaceFootContactTests`, `VisualClipGeneratorContactIkTests`, `SourceRelativeMetricsTests`, `CollisionProfileTests`, `DemoClipPropsTests`, `UnityVisualCheckDataTests`. |
| CI `validate-exports` | `.github/workflows/ci.yml`: Node 22; Khronos glTF Validator over every `.vrma` in the repository (`tools/gltf-validate/validate.mjs:1-2`, fails on any error or warning); three-vrm playback of every `.vrma` against its sibling `.expected.json`, bar 1e-5 m (`tools/three-vrm-check/check.mjs:1-15`). |
| CI `pack-and-nuget-smoke` | `.github/workflows/ci.yml`: .NET 10.0.x; `dotnet pack src/VrmSomaRetarget -c Release -o artifacts/nupkg` (dual-TFM `netstandard2.1` + `net10.0`) and `./tools/nuget-smoke.sh` (isolated external console consumer referencing only the packed `.nupkg`), uploading the `.nupkg` artifact. |
| CI `python-tool-tests` | `.github/workflows/ci.yml`: Python 3.12 + `uv`; `uv run --with pytest --with numpy pytest -v tools/motionbricks-demo/test_generate.py` (25 model-free unit tests; no ONNX model). |
| CI `docs-and-release-hygiene` | `.github/workflows/ci.yml`: Python 3.12; `python3 tools/check-markdown-links.py` (all tracked relative Markdown links and heading anchors), `./tools/release-check.sh --allow-branch` (SemVer `<Version>` + `CHANGELOG.md` coherence), and `./tools/unity-repro.sh --check-only` (Unity 6000.7.0f1 + UniVRM v0.131.4 project pins). |
| Local-only | Unity 6000.7.0f1 with UniVRM 0.131.4: `Harness.Run`, `Sequence.Run`, the four scenarios, demo and MotionBricks renders (`tools/unity-visual-check/`); the Obi 7.2 skirt cloth (`tools/unity-visual-check/README.md:302-330`); `tools/visual-clip-generator` runs (its committed output is re-checked by tests, but regeneration is not a CI step); `tools/motionbricks-demo/generate.py` (needs onnxruntime and the model, `tools/motionbricks-demo/README.md:7-15`); `docs/validation/motionbricks_check.py` (`docs/validation/motionbricks.md:18`); `docs/validation/penetration_diagnostics.py`; `docs/validation/producer_fixtures.py` (needs external ONNX model and Kimodo LFS archive); `tools/collision-profile` generation (the committed profiles are unit-tested by `CollisionProfileTests`). Canonical local runbook: [REPRODUCIBLE-VALIDATION.md](../REPRODUCIBLE-VALIDATION.md). |

## Reproducibility and Git LFS

A clean checkout with the .NET 10 SDK reproduces `dotnet test` and both CI jobs **without LFS,
without the ONNX model, without Unity and without Obi**. This repository has no
`.gitattributes`, no Git LFS pointer and no `.onnx` blob (`git ls-files` lists no ONNX file;
`git grep` over the tracked tree finds no `git-lfs` pointer line). All 68 CI runs succeeded from a
plain checkout.

LFS appears only in external sources quoted for provenance: the MotionBricks ONNX model lives
in NVlabs/motionbricks and ships through Git LFS, with the pull and export instructions in
[motionbricks.md](motionbricks.md) `:12-14`, `:28-33`; the Kimodo source sample in
NVlabs/ProtoMotions is a Git LFS object ([producers.md](producers.md) `:17`). Neither is
fetched by this repository's build, tests or CI. The committed producer slice
`fixtures/producers/motionbricks-pred-global-motions.npz` lets the decoder tests run without
the model. Regenerating the MotionBricks demo clips needs the model and is not part of CI;
the committed clips' SHA-256 values are in [motionbricks-demos.md](motionbricks-demos.md)
`:13-19`.

## Demo media

The repository tracks only the **seven** media files referenced by `README.md` (earlier shader-compare
stills/GIFs, MotionBricks MP4s, debug overlays and penetration stills were pruned in demo media rebuild, with
their measurements retained in the validation docs and JSON reports):

| File | Bytes | Source / last refresh |
| --- | ---: | --- |
| `docs/media/demo-walk.gif` | 4,787,020 | 2026-12-31 re-authored walk (`--contact-ik --soma77`, Obi skirt on `humanis-default`; [walk.md](walk.md)) |
| `docs/media/demo-walk-poster.png` | 384,370 | 2026-12-31 re-authored walk ([walk.md](walk.md)) |
| `docs/media/demo-walk-single.gif` | 1,822,082 | 2026-12-31 re-authored walk ([walk.md](walk.md)) |
| `docs/media/demo-walk.mp4` | 703,750 | 2026-12-31 re-authored walk ([walk.md](walk.md)) |
| `docs/validation/unity-visual/motionbricks-pose-puppet.gif` | 4,794,124 | 2026-12-31 re-authored `pose_puppet` (365 f, `--floor-clamp --soma77`, Obi skirt on `humanis-default`; [pose-puppet.md](pose-puppet.md)) |
| `docs/validation/unity-visual/motionbricks-moving-chair.gif` | 4,683,805 | 2026-12-31 re-authored `moving_chair` (276 f, `--soma77` unclamped, Obi skirt on `humanis-default`; [moving-chair.md](moving-chair.md)) |
| `docs/validation/unity-visual/motionbricks-parkour.gif` | 4,841,585 | 2026-12-31 re-authored `parkour` (422 f, `--floor-clamp --soma77`, VRM spring-bone skirt; [parkour.md](parkour.md)) |
| `docs/media/motionbricks-dynamic.gif` | 4,846,138 | 2026-12-31 new multi-action `dynamic` showcase (257 f, `--floor-clamp --soma77`, VRM spring-bone skirt; [dynamic.md](dynamic.md)) |

The committed media follow the recorded per-clip defaults: `soma_walk_demo` uses `--contact-ik`,
`pose_puppet` and `parkour` use `--floor-clamp` (clamp alone, IK off), and `moving_chair` stays
unclamped (IK off; `--floor-clamp` was rejected on Obi cloth penetration guards in floor-clamp & behaviour-map sweep). The
renders for `demo-walk`, `pose_puppet` and `moving_chair` use the local Obi 7.2 skirt cloth on
`humanis-default` (a clean checkout renders the VRM spring-bone skirt instead, `README.md:53-54`),
while `parkour` uses the VRM spring-bone skirt (`-vcSkirtCloth off`). The full IK-on preview set
for the MotionBricks clips exists only out of tree in `artifacts/unity-visual-ik/preview/`
(git-ignored, not committed).

## Stale statements and gaps

No source doc was edited in this round; each row names the fix for the next docs pass.

| Location | Quote | Proposed one-line fix |
| --- | --- | --- |
| `README.md:13-16` | "One synthetic 30 fps SOMA clip was retargeted ... pose and 15 frames — in docs/validation/unity-visual.md" | The 15 capture stills were removed and replaced by the MotionBricks demo GIFs (`unity-visual.md:164-167`), and the validation record now also covers the demo clips, four scenarios, penetration diagnostics, the collision profile and the foot-contact solve; point the status paragraph at [status.md](status.md) and say "pose, frames and the demo renders". |
| `README.md:55-56` | "What it is not: a quality benchmark, a naturalness score or a contact solver — the demo clips are retargeted without the library's opt-in foot-contact solve (the default)" | The library now contains an opt-in foot-contact solve, so drop "or a contact solver" and keep the demo-clip clause. |
| `README.md:105` | Foot-contact bullet describes only the root-motion path (anchors, E32 root height, two-bone IK, 5-frame blend) | Add the in-place ground-frame mode (`ContactIkOptions.InPlace`). |
| `README.md:132` | `docs/` summary lists only cross-rig, source-relative, MotionBricks ONNX and Unity visual check | Add `foot-contact.md`, `motionbricks-demos.md`, `penetration-diagnostics.md`, `collision-profile.md`, `producers.md`, `status.md` and the newer research notes. |
| `docs/validation/source-metrics.md:76-77` | "measured and reported without a pass bar in v0.1 (the library has no foot contact solver yet); the numbers are the baseline for the contact work" | The opt-in foot-contact solve exists and is measured in [foot-contact.md](foot-contact.md); replace the parenthetical with a pointer to those IK-on rows as the post-solve comparison. |
| `docs/validation/motionbricks-demos.md:175-176` | "leg segment direction change 28 degrees (bar 10)" | The worst IK-on leg segment change at the tip is 17.940 deg ([foot-contact.md](foot-contact.md) `:108`, `:118`); replace 28 with 17.9 and link the table. |
| `docs/DESIGN.md:63` | "Non-goals for v0.1. Two-bone IK and contact preservation (Phase 3)" | Add a note that the opt-in two-bone leg IK and foot-contact solve landed ahead of Phase 3 ([foot-contact.md](foot-contact.md)); hand contact preservation stays out. |
| `docs/validation/unity-visual.md:210` | "**No foot IK and no contact solving.**" | True of this harness measurement but reads stale beside the opt-in solve; say the harness applies the plain transfer and the opt-in solve is measured in [foot-contact.md](foot-contact.md). |

Confirmed accurate at the tip (no change needed):

- `docs/validation/penetration-diagnostics.md:376-384` - "NOT implemented" / "Nothing below was
implemented": still true; the targeted-capsule sweep accepted no candidate and the production capsules
are unchanged ([collision-profile.md](collision-profile.md) `:434-438`).
- `README.md:55-56` remaining clause "the demo clips are retargeted without the library's
opt-in foot-contact solve (the default)" - still accurate for the committed media.
- Historical test counts in round records (`penetration-diagnostics.md:445` 440 tests;
`collision-profile.md:405` 435; `producers.md:108` 359) are round snapshots, not tip claims;
the tip count is 456.

## Proposed milestone plan

Costs are rough developer legs (one leg = one focused work round); dependencies are named per
item.

### P0 - Stabilization (now)

| Item | Work | Cost | Depends on |
| --- | --- | ---: | --- |
| P0-a Validation reports match the tip | Apply the fixes in [Stale statements](#stale-statements-and-gaps); no code change | 1 leg (docs only) | none |
| P0-b memory field and quiet-host rule | Add peak working-set/allocation fields to the Unity sequence report and docs; state the quiet-host repeat procedure in `README.md` and the guard note | 1 leg | P0-a (same doc set) |
| P0-c parkour baseline decision | Decide adopt `parkour-repaired.json` (re-render media, update bars/reports) or record the two defects as accepted baseline; record the decision and re-measure the guard lines | 1 leg for the record-only option; 2-3 legs if the repaired clip is adopted (host-engine re-render + docs) | P0-b for any re-measure; P0-a |
| P0-d CI and reproducibility | No LFS or model needed (confirmed above); document the local-only matrix in `README.md`/`CONTRIBUTING.md`; keep the two CI jobs as they are | 0.5 leg | P0-a |

### P1 - Animation quality (foot-contact comparison and demo media)

Compare IK off vs IK on across walk, sit, stand, lying and parkour on the three demo characters:
planted-foot slide (height error, drift), ground penetration (lowest sole gap, mesh minimum y),
joint discontinuity (added frame-to-frame jump, maximum joint angle change) and contact
stability (planted intervals, hysteresis). The four demo clips already cover walk, sit, stand,
lying and parkour phases ([foot-contact.md](foot-contact.md) `:102-204`); extend the measurement
to the scenario clips `sit_on_floor` and `stand_up`, to the in-place fixture on all three
characters, and to the repaired parkour clip; then decide the per-clip default and refresh the
demo media to the current implementation (IK on for `soma_walk_demo` if adopted, otherwise
record IK off).

| Item | Cost | Depends on |
| --- | ---: | --- |
| P1-a Extend foot-contact measurement (scenario clips, 3-character in-place, repaired parkour) and commit the tables | 2 legs (.NET tests + docs) | P0-a, P0-b |
| P1-b Decide per-clip default and implement it if changed | 0.5 leg | P1-a, P0-c for parkour |
| P1-c Refresh demo media to the chosen implementation (host engine render, walk + three MotionBricks clips, 3 characters) | 1-2 legs (Unity + local Obi; clean-checkout fallback without Obi) | P1-b |
| P1-d Re-run the Unity visual check measurement against the current clip data (earlier pass/earlier pass notes) | 1 leg | P1-b |

### P2 - Collision geometry (measured, guarded; no mesh collider/SDF)

A pelvis/hip proxy fitted to the skin envelope rather than the bone radius is the largest
measured gap: 133,750 pelvis samples, 80.0 % of all skin penetration
([penetration-diagnostics.md](penetration-diagnostics.md) `:386-395`). Any candidate is measured
under the ratified tiered guard ([acceptance-guard-tiers.md](../research/acceptance-guard-tiers.md))
with the drape guard kept, and the known hazard is the lap/floor wedge and the overlap with
the existing hips capsule ([collision-profile.md](collision-profile.md) `:154-172`). No mesh
collider and no signed-distance field: the research note recommends a per-bone
simple-primitive character collision profile rather than a distance field of the skinned
mesh ([skinned-mesh-collision-detection.md](../research/skinned-mesh-collision-detection.md)
`:40-50`).

| Item | Cost | Depends on |
| --- | ---: | --- |
| P2-a Fit one pelvis/hip primitive to the skin envelope and run the guarded sweep (all-frames, tiered verdicts) | 2 legs | P0-b (memory field for the performance tier), P1-b (IK decision as baseline) |
| P2-b Implement and re-validate only if a candidate passes every tier-1 and major guard | 1-2 legs | P2-a |
| P2-c Torso, hand and lower-leg candidates from the same note, one at a time | 1 leg each | P2-a |

### P3 - Reusable character physics (research track only, deferred)

The profile contract v2 ([profile-contract-v2.md](../research/profile-contract-v2.md)), the
engine-independent core / host-adapter boundary ([rig-reuse-audit.md](../research/rig-reuse-audit.md),
[reuse-audit.md](../research/reuse-audit.md)) and the cell-based validation framework
([character-physics-validation-framework.md](../research/character-physics-validation-framework.md))
are proposals only. No implementation is planned in this cycle; cost is not estimated beyond
the framework note's matrix sizing (250 cells at 1.3-2.16 s per frame,
`character-physics-validation-framework.md:27`).

| Item | Cost | Depends on |
| --- | ---: | --- |
| P3-a Adopt a profile contract version and the engine-independent/host boundary | research only (not costed) | P2 decision, an owner call on scope |

## Reconciliation at tip (2026-12-30)

The `8b79e26` snapshot above is preserved as the 2026-12-29 audit record. Between `8b79e26` and
the 2026-12-30 stabilization pass, the P0 and P1 milestone items, the P2-a pelvis/hip
sweep and the seated-garment behaviour track landed:

**Checks run on 2026-12-30.**
- `dotnet test -c Release -v q` (.NET SDK 10.0.405): **480 passed, 0 failed, 0 skipped** (warn-clean with `TreatWarningsAsErrors`).
- `(cd tools/gltf-validate && node validate.mjs)`: **6/6 `.vrma` files valid** (0 errors, 0 warnings).
- `(cd tools/three-vrm-check && node check.mjs)`: **6/6 `.vrma` files pass** three-vrm playback against `.expected.json` (worst joint error `2.49e-6 m`, bar `1e-5 m`).

### Milestone and stale-statement disposition

| Item | Disposition | Evidence |
| --- | --- | --- |
| P0-a Stale statements and validation report sync | **Completed.** Initial doc fixes landed in earlier pass (`1c0800f`); in floor-clamp & behaviour-map sweep [source-metrics.md](source-metrics.md) was regenerated from the current 91 / 385 / 280 / 411-frame clips (fixing the stale 99 / 148 / 144 table and the generator prose in `SourceRelativeMetricsTests`), [foot-contact.md](foot-contact.md) `Method [SPEC]` was synced to the sole-plane clamp formula, and [MATH-EVIDENCE.md](../MATH-EVIDENCE.md) §§11.2, 11.5, 11.7, 11.8 and T7/T9 were updated and pinned by `ValidationTests.OwnedClips_ContactEvidenceAndRoundTripBounds_MatchCurrentClips`. | `1c0800f`, floor-clamp & behaviour-map sweep |
| P0-b Memory field and quiet-host rule | **Completed.** Per-clip memory fields added to the sequence report; quiet-host rule documented. | `bba2eff` |
| P0-c Parkour baseline decision | **Completed.** Recorded the two parkour baseline defects as accepted and kept `parkour.json` (with `-vcSkirtCloth off` spring-bone skirt on the parkour demo render). | `945e133`, `8a73ff8` |
| P0-d CI and reproducibility matrix | **Completed.** CI-covered vs local-only layers documented in `README.md` (`Validation coverage`). | `1c0800f` |
| P1-a Extended foot-contact tables | **Completed.** Scenario clips (`sit_on_floor`, `stand_up`), three-character in-place fixture and `parkour-repaired.json` measured and committed in [foot-contact.md](foot-contact.md). | `a129233` |
| P1-b / P1-c Per-clip contact-solve default and demo media refresh | **Completed.** `--contact-ik` adopted for `soma_walk_demo` (3/3 demo characters pass all four bars; walk demo data and `docs/media/demo-walk.*` refreshed in `a7077e8`); the three MotionBricks clips stay IK-off, with `pose_puppet` adopting the sole-plane `--floor-clamp` pass (`9b37eee`, `1a72dc2`) and smoother knees-up/recline intermediate keyframes (`6b547b7`, `27c1e0c`, max frame-to-frame rotation `154.5° -> 10.1°`), and `parkour` adopting `--floor-clamp` in floor-clamp & behaviour-map sweep (sole penetration `17.67–28.36 mm -> 0.10–0.15 mm`, `Seed-san` and `humanis-default` skinned-mesh floor-dip failures eliminated, sequence failures `15 -> 13`, `motionbricks-parkour.{gif,mp4,sequence-report.json}` refreshed; `moving_chair` `--floor-clamp` measured and rejected because lifting the seated feet raises the thighs into the Obi skirt cloth: free proxy `> 1 cm` `43 -> 181`, skin-layer inside `3 229 -> 5 530`). | `805ac7f`, `a7077e8`, `9b37eee`..`27c1e0c`, floor-clamp & behaviour-map sweep |
| P1-d Unity visual check re-run | **Completed.** `Harness.Run` re-run on 2026-12-29 against the current `Assets/VisualCheckData`; `report.json` and [unity-visual.md](unity-visual.md) updated. | `fdabc36` |
| P2-a / P2-b Pelvis/hip skin-envelope candidate | **Measured and not adopted.** Fitted pelvis/hip box candidate swept under the ratified tiered guard in `3efddd2`; failed the drape guard (`collision-profile.md`), so production capsules remain unchanged. | `3efddd2` |
| Seated-skirt garment behaviour track | **Active research & harness switches.** Seated lap/floor contact diagnostic, skin-constraint compliance/radius sweep, separated cloth/body collision-material friction, per-vertex garment behaviour map and region-limited thigh sticking added in `d512e53`..`c0e0c9c`, followed in floor-clamp & behaviour-map sweep by single-variable tuning of leash radius/compliance, ramp band, soft-pin and compression-slack ablations, fine-mesh bend sagitta scaling (`(2/3) L <= 0.0173 m`, waking bend from `0.00 %` to `7.39–22.00 %` active particles) and sticking release (`0.030 / 0.035 / 0.040 m`). Cleanest point (`-vcBehaviourMap ramp -vcBehaviourLeashCompliance 0.002`: `18.72x` stretch, `0` free samples `> 1 cm`, `0.00 %` conflict, `17 898` skin inside, `48.6 ms` quiet solve) still misses `drapeLap` (`19.07 % < 35 %`), total proxy `> 1 cm` (`4 -> 11`) and `skinWorst` (`+1.6 mm`), so all Obi cloth overrides remain default-off; recorded in [garment-behavior.md](../research/garment-behavior.md) §7.7 and [unity-visual.md](unity-visual.md). | `d512e53`..`c0e0c9c`, floor-clamp & behaviour-map sweep |
| Input hardening and boundary stabilization | **Completed.** Nine boundary defects fixed and pinned in `InputHardeningAndSolverBoundaryTests` (non-finite VRMA channels, non-finite exporter sample rate, `FootContactSolver` on partial-leg rigs, non-finite `Contact.Classify`, undefined `SomaRestReference`, non-finite MotionBricks endpoint guides, `SourceClip` zero-axis/short-vector validation, duplicate node indices in VRM 0.x/1.0 `humanBones`, and CLI keyframe failure report options), plus GLB chunk alignment, accessor byte offset and cycle detection in Unity's `VrmaClipData`. | floor-clamp & behaviour-map sweep |
| README demo media rebuild, stale imagery prune and history shrink | **Completed.** Re-rendered walk (`--contact-ik`), `pose_puppet` (`--floor-clamp`) and `moving_chair` (unclamped) at the tip (walk and `moving_chair` reproduced byte-identically; `pose_puppet` refreshed to `4,948,549` bytes; sequence reports updated); removed all 32 non-README media files and `shader-compare/README.md`, leaving only the 7 README media files under `docs/`. | demo media rebuild |
| SOMA-30 → SOMA-77 expansion and VRM finger-chain retarget | **Completed.** Added `Soma77Pose`, `Soma77Clip`, `Soma77Adapter` (Kimodo `to_SOMASkeleton77` template fill using Apache-2.0 `relaxed_hands_rest_pose.npy`, commit `e1c219c`, SHA-256 `64a3828e...`, plus 77-tree BVH T-pose FK and 4→6 foot contact expansion), direct 30-finger retargeting onto `HumanoidJoint`, `KimodoNpzResult.Clip77`, and `--soma77` in `visual-clip-generator` and `retarget-cli` (existing 30-joint path unchanged). Added 22 tests in `Soma77ExpansionTests` (**503 passed, 0 failed**, warn-clean across `netstandard2.1` and `net10.0`; `gltf-validator` 6/6 valid; `three-vrm-check` 6/6 pass, worst `2.49e-6 m`). Regenerated `VisualCheckDataDemo` (`--contact-ik --soma77`) and re-rendered all four README demos (`demo-walk.*`, `motionbricks-pose-puppet.gif`, `motionbricks-moving-chair.gif`, `motionbricks-parkour.gif`) + sequence reports; finger curl moved from `0.00°` to `6.34°–34.22°` (mean `16.33°`) across all 30 finger bones. | 2026-12-30 |
| P2-a / P2-b / P2-c Collision-geometry candidates decision | **Closed (all 6 families rejected for 1.0 production cloth rig).** Re-assessed all six families from [penetration-diagnostics.md](penetration-diagnostics.md#final-disposition-under-the-ratified-tiered-guard-2026-12-30) (`pelvis/hip`, `torso`, `hand`, `lower-leg`, `solver-limited`, `other`) against the ratified tiered guard ([acceptance-guard-tiers.md](../research/acceptance-guard-tiers.md)) and the opt-in retargeting passes landed through `0c14abc` (`619` tests, `100` public types: hand IK, two-hand constraints, joint limits, motion smoothing, contact blending, foot stabilization, body orientation, and body–environment collision awareness). Every cloth-collider candidate family still fails Tier-1 Critical (`parkour` arm-end substep tunnelling `1.363x`/`1.382x` for `he010`/`he020`; `armSweepCrossings` `58 -> 70` for `torso` and `58 -> 62` for `ll065`) or Tier-2 Major / drape-floor guards (`hips_pelvis_envelope_box` fails `walk`, `moving_chair`, and `pose_puppet` drape floor `54.11 % < 57 %`; `ll055`/`ll075`/`ll085` fail 2–3 clips each; Obi solver/behaviour overrides fail `drapeLap` `19.07 % < 35 %` or solve cost; `other` is 0.4 % ankle/foot boundary). Production stays at the eleven capsules with `-vcCollisionProfile off`. Closed-primitive SDFs now live in `VrmSomaRetarget.Collision` (`CollisionPrimitiveGeometry`, `EnvironmentObstacle`) for kinematic body–environment `CollisionAwarenessSolver`; no skinned-mesh collider or runtime mesh SDF will be added to the core library. | `0c14abc`, [penetration-diagnostics.md](penetration-diagnostics.md#final-disposition-under-the-ratified-tiered-guard-2026-12-30), [collision-profile.md](collision-profile.md#closed-disposition-2026-12-30) |

## Related documents

- [REPORT.md](REPORT.md) · [FINAL-REPORT.md](FINAL-REPORT.md) - **final `0.1.0` milestone validation report** and acceptance / freeze evidence (test layers, 5 demos, 7-fixture proportions, producers, batch/benchmarks, honest limitations)
- [ROADMAP.md](../ROADMAP.md) - milestone roadmap, deferred scope, host-studio boundaries, and NVIDIA watchlist summary
- [DEMOS.md](../DEMOS.md) - rendered demo gallery across all five Unity scenarios
- [benchmarks.md](benchmarks.md) - reproducible 1–500 character CPU retargeting, live update latency, allocation, and memory scaling record
- [walk.md](walk.md), [pose-puppet.md](pose-puppet.md), [moving-chair.md](moving-chair.md), [parkour.md](parkour.md), [dynamic.md](dynamic.md) - per-demo validation records (2026-12-31 re-authored target poses, multi-action showcase, before/after checks, Unity renders)
- [garment-behavior.md](../research/garment-behavior.md) - seated-skirt drape mechanisms, per-vertex behaviour map and region sticking

- [foot-contact.md](foot-contact.md) - opt-in foot-contact solve and in-place ground-frame rows
- [unity-visual.md](unity-visual.md) - Unity visual validation, scenarios, sweeps
- [motionbricks-demos.md](motionbricks-demos.md) - MotionBricks demo clips and parkour repair
- [penetration-diagnostics.md](penetration-diagnostics.md) - skin-penetration diagnostics and candidates
- [collision-profile.md](collision-profile.md) - character collision profile prototype
- [source-metrics.md](source-metrics.md), [cross-rig.md](cross-rig.md), [producers.md](producers.md), [motionbricks.md](motionbricks.md)
- [acceptance-guard-tiers.md](../research/acceptance-guard-tiers.md) - ratified tiered guard model
- [nvidia-humanoid-works.md](../research/nvidia-humanoid-works.md) - NVIDIA humanoid & SOMA ecosystem technical survey, licence matrix, adoption decisions, and 6–12 month watchlist (2026-12-31)
