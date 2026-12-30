# Reproducible Unity and ONNX Validation Procedure

This document is the single canonical runbook for reproducing the repository's two local-only
validation layers — the **MotionBricks SOMA ONNX** inference/generation checks and the
**Unity + UniVRM** visual and sequence checks — alongside the CI-safe baseline. It consolidates
the pinned versions, model hashes, exact commands, expected outputs, and failure bars previously
split across [`tools/unity-visual-check/README.md`](../tools/unity-visual-check/README.md),
[`tools/motionbricks-demo/README.md`](../tools/motionbricks-demo/README.md),
[`docs/validation/motionbricks.md`](validation/motionbricks.md), and
[`docs/validation/unity-visual.md`](validation/unity-visual.md).

## 1. CI vs Local-Only Boundary

| Validation layer | Runs in CI? | Why |
| --- | --- | --- |
| `.NET` build (`netstandard2.1` + `net10.0`), 663 xUnit tests (incl. public-API contract, version coherence, README smoke, 7-fixture golden regression dataset, runtime playback / blending / crossfade / character profile / runtime diagnostics, body orientation coordination, foot-contact locomotion stabilization, hand contact IK & two-hand coordination, contact-aware blending, body–environment collision awareness, Mixamo source adapter, BVH reader, custom skeleton mapping, manual bone-mapping override, automatic bone mapping, batch retargeting, portable SIMD math, joint limits, motion smoothing, producer slice fixtures) | **Yes** (`build-and-test`) | Clean checkout, no external models or Unity required. |
| Khronos glTF Validator (`tools/gltf-validate`) + `@pixiv/three-vrm-animation` playback (`tools/three-vrm-check`) | **Yes** (`validate-exports`) | Pure Node 22 over the committed `.vrma` files. |
| NuGet dual-TFM pack & external-project smoke (`tools/nuget-smoke.sh`) | **Yes** (`pack-and-nuget-smoke`) | Pure `.NET` SDK + Python stdlib, offline-safe; uploads `.nupkg` artifact. |
| MotionBricks demo unit tests (`tools/motionbricks-demo/test_generate.py`) | **Yes** (`python-tool-tests`) | `uv` + `pytest` + `numpy` only (24 tests); does **not** require the ONNX model. |
| Tracked Markdown links, SemVer/CHANGELOG hygiene & Unity project pins | **Yes** (`docs-and-release-hygiene`) | `tools/check-markdown-links.py`, `tools/release-check.sh --allow-branch`, `tools/unity-repro.sh --check-only`. |
| **MotionBricks SOMA ONNX** (`motionbricks_check.py`, `tools/motionbricks-demo/generate.py`) | **Local-only** | Requires a 758 MB external ONNX model (`NVIDIA Open Model Agreement`, not redistributed in this repository). |
| **Unity visual harness & demo sequence renders** (`tools/unity-visual-check`) | **Local-only** | Requires a licensed Unity 6000.7.0f1 Linux editor and OpenGL display (`xvfb-run` + `llvmpipe`). |
| **Obi 7.2 skirt cloth** (`-vcSkirtCloth obi`) | **Local-only (optional)** | Paid Unity Asset Store package; never committed (`Assets/Obi/` and `Assets/csc.rsp` are git-ignored). Clean checkouts use `-vcSkirtCloth off`. |
| **1–500 character CPU scaling benchmarks** (`tools/benchmarks`) | **Local-only (build-checked in CI)** | Timing/memory measurement record (`docs/validation/benchmarks.md`); compiled by `dotnet build` in CI so it stays current, never run as a CI timing gate. |

Nothing produced by these local procedures belongs in git unless you are intentionally refreshing
committed reports/media; wrapper scripts write exclusively under git-ignored `artifacts/`.

## 2. Prerequisites and Exact Pins

| Component | Exact pin | Notes / source |
| --- | --- | --- |
| .NET SDK | `10.0.405` (`.NET 10.0.x`) | Builds `VrmSomaRetarget` (`netstandard2.1` + `net10.0`), tools, and tests. |
| Node.js | `22.x` (CI pin) | Runs `tools/gltf-validate` and `tools/three-vrm-check`. |
| Python / `uv` | `uv` (resolves `onnxruntime`, `numpy`) | Recorded ONNX check used Python `3.13.15`, `onnxruntime 1.32.0` (`CPUExecutionProvider`), `numpy 2.5.5`. |
| MotionBricks SOMA ONNX model | `mmm_v6_soma_fp32.onnx` (`757,864,273` bytes) | From `NVlabs/motionbricks` commit `54fc563aeaaf819a753d72cc9fdc6713989cdd43` (tag `v0.2.0`), manifest `motionbricks/assets/onnx/soma/soma_n1.json`, **SHA-256 `856419dc72aeb14e591eebf4dd0ea05734a2506ddb00bcd39dd6dac2ad60f4fb`**. Not shipped in this repository. |
| Unity Editor | `6000.7.0f1` (`ea2b73bb28cf`, Unity 6.7 LTS) | Linux editor; pinned in `tools/unity-visual-check/ProjectSettings/ProjectVersion.txt`. |
| UniVRM | `v0.131.4` (`com.vrmc.vrm`, `com.vrmc.gltf`) | Pinned in `tools/unity-visual-check/Packages/manifest.json` (plus `com.unity.burst 2.0.0`, `com.unity.collections 6.7.0`, `com.unity.mathematics 1.2.6`, `jp.lilxyzw.liltoon 2.4.1`). Network access to `github.com` is needed on first Unity project open to resolve git packages. |
| Headless Linux display | `xvfb-run` + Mesa `llvmpipe` (`OpenGLCore`) | Never pass `-nographics`; frames render to a `RenderTexture`. Drop `xvfb-run` on a desktop display. |
| Obi Cloth (optional) | Obi `7.2` (paid Asset Store package) | Local copy at `tools/unity-visual-check/Assets/Obi/` plus `tools/unity-visual-check/Assets/csc.rsp` containing `-define:OBI_PRESENT` (both git-ignored). |

## 3. Baseline Checks (Always Run First)

Run the CI-equivalent baseline from the repository root (~10–20 s total):

```bash
dotnet restore
dotnet build -c Release --no-restore
dotnet test -c Release --no-build --logger "console;verbosity=normal"

(cd tools/gltf-validate && npm ci && node validate.mjs)
(cd tools/three-vrm-check && npm ci && node check.mjs)
```

Expected baseline results:

- `dotnet build -c Release`: 0 warnings, 0 errors across `netstandard2.1` and `net10.0`.
- `dotnet test -c Release`: 663 passed, 0 failed, 0 skipped (including `GoldenDatasetTests`, `RuntimePoseBufferTests`, `RuntimeAnimationBlendingTests`, `CharacterProfileTests`, `RuntimeDiagnosticsTests`, `BodyOrientationTests`, `FootContactStabilizationTests`, `HandContactIkTests`, `TwoHandCoordinationTests`, `JointLimitTests`, `MotionSmoothingTests`, `ContactBlendingTests`, `CollisionAwarenessTests`, `MixamoAdapterTests`, `BvhReaderTests`, `CustomSkeletonMappingTests`, `BoneMappingOverrideTests`, `AutoBoneMapperTests`, `BatchRetargeterTests`, and `SimdQuaternionMathTests`).

### 3.1 Golden Regression Dataset (Seven Fixtures)

`tests/VrmSomaRetarget.Tests/GoldenDataset/` commits five human-readable JSON files (`golden-dataset/1`)
enforced on every CI `build-and-test` run by [`GoldenDatasetTests`](../tests/VrmSomaRetarget.Tests/GoldenDatasetTests.cs):

| File | What it pins |
| --- | --- |
| `manifest.json` | Schema version, explicit tolerances (`1e-5 m` position, `1e-3 deg` rotation, `1e-5` scale/ratio), SOMA rest reference (`ProducerTpose`), and all 7 fixtures' SHA-256 hashes, VRM versions, heights, hip heights, joint counts, and load diagnostics. |
| `rest-poses.json` | Canonical rest pose per fixture (ordered humanoid joints with local/world positions and quaternions). |
| `soma-to-vrm.json` | Single-pose SOMA → VRM transfer + `.vrma` export/readback, plus `source-clip-demo.json` clip transfers across all 7 fixtures under standard FK, SOMA-77 finger expansion (`TransferExpanded`), and opt-in foot-contact IK (`ContactIkOptions`). |
| `cross-rig-pairs.json` | All 42 ordered cross-rig pairs (`VRM -> SOMA 6D tensor -> target VRM`) with root scales, world-delta/FK/bone-length/root metrics, target root translations, and diagnostic counts. |
| `producers.json` | MotionBricks (`motionbricks-pred-global-motions.npz`) and Kimodo (`kimodo-somaskel77.npz`) decode outputs, file SHA-256s, and end-to-end retarget + `.vrma` readback metrics on `humanis-default` (VRM 1.0) and `Sakurada_Fumiriya` (VRM 0.x). |

**Deliberate refresh procedure:** Any unrecorded change to fixture hashes, rest poses, retargeted
positions/rotations, diagnostics, or metrics fails `GoldenDatasetTests` with a per-field diff. To
refresh after an intentional change:

```bash
VRM_SOMA_UPDATE_GOLDEN_DATASET=1 dotnet test -c Release --filter GoldenDatasetTests
```

That command rewrites the diverged JSON file(s) under `tests/VrmSomaRetarget.Tests/GoldenDataset/`
and **fails on purpose** so it cannot pass silently in CI. Review `git diff tests/VrmSomaRetarget.Tests/GoldenDataset/`,
update `CHANGELOG.md` and commit the refreshed JSON in the same commit explaining why, then re-run
`dotnet build -c Release && dotnet test -c Release --no-build` without the environment variable.
- `tools/gltf-validate`: `6 files validated, 0 errors, 0 warnings`.
- `tools/three-vrm-check`: `6 files played`, worst joint error `<= 1e-5 m` (committed tip: `2.49e-6 m`).

## 4. MotionBricks SOMA ONNX Reproduction

### 4.1 Obtaining and Verifying the Model (Not in This Repo)

Clone `NVlabs/motionbricks` at tag `v0.2.0` (`54fc563aeaaf819a753d72cc9fdc6713989cdd43`) in a
separate directory outside this repository and pull the Git LFS ONNX file (or export from Hugging
Face `nvidia/MotionBricks` per upstream `tools/onnx/README.md`), then verify the SHA-256:

```bash
sha256sum /path/to/mmm_v6_soma_fp32.onnx
# Expected:
# 856419dc72aeb14e591eebf4dd0ea05734a2506ddb00bcd39dd6dac2ad60f4fb
```

Export the path so the commands and wrapper can locate it without hardcoding machine paths:

```bash
export MOTIONBRICKS_MODEL=/path/to/mmm_v6_soma_fp32.onnx
```

### 4.2 Thin Wrapper (`tools/onnx-repro.sh`)

```bash
# Prerequisite + model-free unit tests only (no ONNX model required; ~1 s):
./tools/onnx-repro.sh --check-only

# Single-request ONNX convention check (~10-30 s on CPU):
./tools/onnx-repro.sh --model "$MOTIONBRICKS_MODEL"

# Full ONNX check + demo-clip regeneration into artifacts/onnx-repro/demo-clips + SHA-256 comparison (~1-3 min on CPU):
./tools/onnx-repro.sh --model "$MOTIONBRICKS_MODEL" --with-demos
```

The wrapper never downloads a model, refuses a SHA-256 mismatch, and writes only under
`artifacts/onnx-repro/`.

### 4.3 Raw Commands (In Order)

1. **Model-free generator unit tests** (~1 s, 24 tests):
   ```bash
   uv run --with numpy python -m unittest discover -s tools/motionbricks-demo -p "test_*.py" -v
   ```
2. **Single-request ONNX convention check** (~10–30 s on CPU):
   ```bash
   uv run --with onnxruntime --with numpy python docs/validation/motionbricks_check.py \
     --model "$MOTIONBRICKS_MODEL" \
     --input docs/validation/motionbricks_input.json
   ```
   Optional: pass `--checkpoint-skeleton /path/to/skeleton/joints.npy` to include the novaskel30
   rest-skeleton comparison, or `--dump-frames artifacts/onnx-repro/frames.json` to inspect raw
   decoded frames.
3. **Demo-clip regeneration** (~1–3 min on CPU; outputs to `artifacts/` so committed clips stay
   untouched):
   ```bash
   uv run --with onnxruntime --with numpy python tools/motionbricks-demo/generate.py \
     --model "$MOTIONBRICKS_MODEL" \
     --out artifacts/onnx-repro/demo-clips
   ```

### 4.4 What a Good ONNX Run Looks Like (and Fail Conditions)

**Single-request check (`motionbricks_check.py`):**

- `pred_num_tokens = 14` → `56` raw frames, `50` valid after the 3-frame boundary trim per end.
- All 7 input names/shapes/dtypes and `pred_global_motions` shape `[1, 64, 366]` match the
  manifest (`soma_n1.json`). Script exits non-zero on any slice/shape mismatch.
- `Rotation6D.ToMatrix` degeneracy guard trips: `0 / 1680`; non-finite values: `0`; unit/orthogonal
  pairs outside `1e-3`: `0`.
- Decode → encode → decode round-trip stays within `<= 1e-5 m` position and `<= 1e-3°` rotation
  (recorded library figures: `3.59e-7 m`, `2.5e-5°`).
- **Fail conditions:** non-zero exit code, SHA-256 mismatch on `mmm_v6_soma_fp32.onnx`, any
  non-finite output, any `Rotation6D` degeneracy, or unexpected `pred_num_tokens` / slice offset.

**Demo-clip regeneration (`generate.py`):**

Compare generated JSON files against the committed baselines in
`tools/visual-clip-generator/demo-clips/` (deterministic for the pinned model + ONNX Runtime):

| Clip | Frames | Committed SHA-256 |
| --- | ---: | --- |
| `moving_chair.json` | 293 | `64a6e4e92e4ca79a849862b4ebbe5ffa260b74eea013e22fac1e1023abc9cccb` |
| `parkour.json` | 394 | `c0d77cdae298728039f4cecfcc9eb679238b503f5e64afcfd02b183af3269475` |
| `pose_puppet.json` | 365 | `665e472f26e5ee14a730cf80e330596ca769c14c8c11a9b5f11d34d17938b67a` |
| `dynamic.json` | 257 | `38b2ad77c170b2c5e007dce48132435678b7b7a0240f2ff44e76015782a70d67` |

- **Fail conditions:** frame-count change, conversion readback error reported by `generate.py`, or
  unexplained SHA-256 drift when running the same ONNX Runtime version on CPU (minor float32
  rounding differences across ONNX Runtime major versions should be verified with
  `dotnet run --project tools/demo-clip-checks -c Release` and `dotnet test`).

## 5. Unity Visual and Sequence Reproduction

Export the path to the Unity `6000.7.0f1` Linux editor binary:

```bash
export UNITY_BIN=/path/to/Unity/Hub/Editor/6000.7.0f1/Editor/Unity
```

### 5.1 Thin Wrapper (`tools/unity-repro.sh`)

```bash
# Check Unity project pins, fixtures, and optional Obi status (does not launch Unity):
./tools/unity-repro.sh --check-only

# Print the exact command without launching Unity:
./tools/unity-repro.sh --mode harness --dry-run
./tools/unity-repro.sh --mode walk --cloth off --dry-run

# Run the Level-3 validation harness into artifacts/unity-repro/harness (~30-60 s on llvmpipe):
./tools/unity-repro.sh --mode harness

# Run a demo sequence render into artifacts/unity-repro/<clip> (~1-4 min per clip on llvmpipe):
./tools/unity-repro.sh --mode walk --cloth off            # or --cloth obi when Obi 7.2 is installed
./tools/unity-repro.sh --mode pose_puppet --cloth off     # or --cloth obi
./tools/unity-repro.sh --mode moving_chair --cloth off    # or --cloth obi
./tools/unity-repro.sh --mode parkour --cloth off
./tools/unity-repro.sh --mode dynamic --cloth off
```

The wrapper checks `ProjectVersion.txt` (`6000.7.0f1`), `manifest.json` (`UniVRM v0.131.4`),
`UNITY_BIN`, `xvfb-run` (when `DISPLAY` is unset), and Obi prerequisites (when `--cloth obi` is
requested), regenerates clip data into `artifacts/unity-repro/<mode>/data` for non-default
clips, and writes all renders and logs under `artifacts/unity-repro/`.

### 5.2 Step A — Level-3 Visual Check Harness (`Harness.Run`, 61 frames)

Optional: regenerate the committed 61-frame check clip data (`Assets/VisualCheckData/`):

```bash
dotnet run --project tools/visual-clip-generator -c Release
```

Run `Harness.Run` (writes to `artifacts/unity-repro/harness` so committed
`docs/validation/unity-visual/report.json` stays untouched; ~30–60 s on `llvmpipe`):

```bash
mkdir -p artifacts/unity-repro/harness
xvfb-run -a -s "-screen 0 1280x720x24" \
  "$UNITY_BIN" -batchmode -projectPath tools/unity-visual-check \
  -executeMethod UnityVisualCheck.Editor.Harness.Run \
  -vcOut artifacts/unity-repro/harness \
  -logFile artifacts/unity-repro/harness.log
```

**Good run / pass bars (compare `artifacts/unity-repro/harness/report.json` against
[`docs/validation/unity-visual/report.json`](validation/unity-visual/report.json)):**

- Exit code `0` (`VISUAL-CHECK OK: 3 characters`), `failures: []`.
- `missingJoints: 0` on all three characters (`Seed-san` 51/51, `humanis-default` 54/54,
  `Sakurada_Fumiriya` 54/54).
- `jointMaxDiffM <= 0.005 m` (5 mm bar; recorded: `5.3e-7` / `2.6e-6` / `2.9e-7 m`).
- `poseMaxDeltaAngleDeg <= 0.5°` (recorded: `3.3e-5°` / `3.4e-5°` / `9.8e-6°`).
- `meshMinY` reproduces the committed values (`-0.01608` / `-0.01883` / `-0.02279 m` at frames
  52 / 60 / 56).
- All 15 capture PNGs (5 captures × 3 characters, 1280 × 720) pass non-empty silhouette, border,
  and magenta-pixel checks.
- **Fail conditions:** exit code `1` (integrity assertion failed) or `2` (harness could not run),
  non-empty `failures`, `jointMaxDiffM > 0.005 m`, `poseMaxDeltaAngleDeg > 0.5°`, or any missing
  joint / border-clipping capture.

### 5.3 Step B — Demo Sequence Renders (`Sequence.Run`, 1920 × 1080)

All four README demo clips use `--soma77` (SOMA-30 → SOMA-77 relaxed-hand expansion), 1920 × 1080,
4× MSAA, `Linear` colour space, tuned `mtoon` shader, `-vcSpringBones on -vcSpringGravity 0.3`,
and `-job-worker-count 1` (~1–4 min per clip on `llvmpipe`). Use `-vcSkirtCloth off` on a clean
checkout without Obi 7.2; pass `-vcSkirtCloth obi` only when Obi 7.2 is installed locally at
`tools/unity-visual-check/Assets/Obi/` with `-define:OBI_PRESENT` in `Assets/csc.rsp`.

| Clip | Frames | Generator flags (`visual-clip-generator`) | Camera (`-vcDirection` / `-vcDistance` / `-vcFollow`) | Props & floor | Recorded cloth (`humanis-default`) |
| --- | ---: | --- | --- | --- | --- |
| `walk` (`source-clip-demo.json`) | 91 | `--contact-ik --soma77` | `0.80,0.10,0.60` / `4.2` / `z` | `-vcStripes off` | `obi` (`off` without Obi) |
| `pose_puppet` (`demo-clips/pose_puppet.json`) | 365 | `--floor-clamp --soma77` | `0.80,0.10,0.60` / `5.6` / `xz` | `-vcStripes off` | `obi` (`off` without Obi) |
| `moving_chair` (`demo-clips/moving_chair.json`) | 293 | `--soma77` (unclamped) | `0.90,0.10,0.44` / `5.1` / `fixed` | `-vcProps tools/visual-clip-generator/demo-clips/moving_chair.props.json` | `obi` (`off` without Obi) |
| `parkour` (`demo-clips/parkour.json`) | 394 | `--floor-clamp --soma77` | `1.00,0.10,0.00` / `6.2` / `z` | `-vcStripes off -vcProps tools/visual-clip-generator/demo-clips/parkour.props.json` | `off` (VRM spring bones) |
| `dynamic` (`demo-clips/dynamic.json`) | 257 | `--floor-clamp --soma77` | `0.80,0.14,0.59` / `6.4` / `xz` | `-vcStripes off -vcProps tools/visual-clip-generator/demo-clips/dynamic.props.json` | `off` (VRM spring bones) |

Example raw sequence for `walk` (into `artifacts/unity-repro/walk`):

```bash
dotnet run --project tools/visual-clip-generator -c Release -- \
  --clip tools/visual-clip-generator/source-clip-demo.json \
  --out artifacts/unity-repro/walk/data \
  --contact-ik --soma77

xvfb-run -a -s "-screen 0 1280x720x24" \
  "$UNITY_BIN" -batchmode -projectPath tools/unity-visual-check \
  -executeMethod UnityVisualCheck.Editor.Sequence.Run \
  -vcData "$(pwd)/artifacts/unity-repro/walk/data" \
  -vcOut "$(pwd)/artifacts/unity-repro/walk/frames" \
  -vcDirection 0.80,0.10,0.60 -vcDistance 4.2 -vcFollow z -vcStripes off \
  -vcSpringBones on -vcSpringGravity 0.3 -vcSkirtCloth off -job-worker-count 1 \
  -logFile artifacts/unity-repro/walk.log
```

(Pass `-vcEvery 10` during quick local iteration to render every 10th frame while still stepping
spring bones / cloth on every clip frame.)

### 5.4 What a Good Sequence Run Looks Like (and Fail Conditions)

Inspect `sequence-report.json` against the committed reports under
[`docs/validation/unity-visual/`](validation/unity-visual/) and the 2026-12-30 summary table in
[`docs/validation/unity-visual.md`](validation/unity-visual.md#unity-sequence-render-measurements-all-four-demos):

- **Hard pixel & frame checks (every clip, every character):**
  - `magentaPixels`: **`0`** (any non-zero value indicates a broken/missing shader).
  - `colorSpace`: `"Linear"`, `antiAliasing`: `4`, `imageWidth`: `1920`, `imageHeight`: `1080`.
  - `minViewportMargin`: `>= 0.02` (2% character framing margin; recorded `0.0306..0.1397`).
  - `characterPixelsFrame0 > 0` and `meanFrameDelta > 0` (no frozen/blank renders).
  - `springBone` reports non-zero motion when `-vcSpringBones on`.
- **Obi cloth checks (only when `-vcSkirtCloth obi` on `humanis-default`):**
  - `skirtCloth.syncStaleReads`: **`0`** and `skirtCloth.syncMaxColliderToBoneM` `<= 1e-6 m`
    (recorded `3.0e-8 m`).
  - Memory telemetry keys present per character: `workingSetStartBytes`, `workingSetEndBytes`,
    `workingSetRiseBytes`, `peakWorkingSetBytes`, `unityAllocatedBytes`, `unityReservedBytes`,
    `gcTotalMemoryBytes`.
- **Expected exit codes and known `failures` entries:**
  - `walk`: exit **`0`**, `failures: []` ([walk.md](validation/walk.md)).
  - `pose_puppet`: exit `1` with only the 3 expected lying-pose floor-dip entries (`meshMinY`
    `-0.6143` / `-0.0555` / `-0.0442 m`; [pose-puppet.md](validation/pose-puppet.md)).
  - `moving_chair`: exit `1` with only the 3 expected unclamped seated floor-dip entries
    (`meshMinY` `-0.0202` / `-0.0408` / `-0.0224 m`; [moving-chair.md](validation/moving-chair.md)).
  - `parkour`: exit `1` with only the 14 expected entries (2 deep-duck floor dips on `Seed-san` /
    `Sakurada_Fumiriya` at `-0.0245` / `-0.0488 m` + 12 far-prop margin entries as props
    enter/leave view over the 7 m run; `0` character framing failures at `-vcDistance 6.2`;
    [parkour.md](validation/parkour.md)).
  - `dynamic`: exit `1` with only the 3 expected entries (2 steep toe-off floor dips on
    `Seed-san` / `Sakurada_Fumiriya` at `-0.0403` / `-0.0411 m` + 1 `hurdle_block` margin
    `+0.0069` on `Sakurada_Fumiriya` at frame 253; `0` failures on `humanis-default`;
    [dynamic.md](validation/dynamic.md)).
- **Fail conditions:** exit code `2` (crash, missing Obi when `-vcSkirtCloth obi` requested, or
  non-Linear colour space), any `magentaPixels > 0`, character `minViewportMargin < 0.02`,
  `syncStaleReads > 0`, `meanFrameDelta == 0`, or unexpected new entries in `failures`.

## 6. Local CPU Scaling Benchmarks (1–500 Characters)

To reproduce the 1 / 10 / 50 / 100 / 500-character CPU retargeting, animation update latency,
allocation, cache hit rate, CPU utilization, and memory scaling table locally (pure .NET 10, no
Unity or ONNX model required; ~5 s runtime):

```bash
dotnet run -c Release --project tools/benchmarks/Benchmarks.csproj -- \
  --json artifacts/benchmarks-results.json \
  --markdown artifacts/benchmarks.md
```

Compare against the committed measurement record in [`docs/validation/benchmarks.md`](validation/benchmarks.md)
and [`docs/validation/benchmarks-results.json`](validation/benchmarks-results.json). Timings are
host-dependent measurement records and are **not** CI pass/fail bars; sequential `RuntimeClipPlayer.Sample`
allocations/frame (`0` B/frame) and rest-pose cache hit rate (`100%`) are structural invariants.

## 7. Related Documents

- [`docs/validation/status.md`](validation/status.md) — overall validation audit matrix.
- [`docs/validation/benchmarks.md`](validation/benchmarks.md) — 1–500 character CPU scaling & profiling record (`tools/benchmarks/README.md`).
- [`docs/validation/motionbricks.md`](validation/motionbricks.md) — field-by-field ONNX inference measurements.
- [`docs/validation/motionbricks-demos.md`](validation/motionbricks-demos.md) — ONNX demo generation tables and geometric checks.
- [`docs/validation/unity-visual.md`](validation/unity-visual.md) — full Unity harness and sequence measurements.
- [`tools/unity-visual-check/README.md`](../tools/unity-visual-check/README.md) — Unity editor script flags and Obi cloth notes.
- [`tools/motionbricks-demo/README.md`](../tools/motionbricks-demo/README.md) — MotionBricks generator details.
