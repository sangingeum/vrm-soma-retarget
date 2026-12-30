# Final Acceptance & Milestone Freeze Report (`v0.1.0`)

<!--
doc-type: record
owner: maintainers
last-verified: 2026-12-31
related-code: Directory.Build.props, .github/workflows/ci.yml, tests/VrmSomaRetarget.Tests/, tools/benchmarks/, tools/demo-clip-checks/, tools/release-check.sh
-->

> **Milestone Status: ACCEPTED & FROZEN (`v0.1.0`, 2026-12-31).**
> Following this acceptance pass, the `0.1.0` milestone is **frozen**: no new features or
> architectural changes are planned. Maintenance is restricted to critical bug fixes, documentation
> corrections, and dependency or security updates.

---

## 1. Release Identity & Verified Counts

| Property | Verified Value |
| --- | --- |
| Release tag | `v0.1.0` (GPG-signed annotated tag) |
| Verified release commit SHA | `f33119f6b7cbdb0b1567f146f677f19e257a1385` (`G` signed, `HEAD == origin/main` at acceptance) |
| Library version (`Directory.Build.props` & UPM `package.json`) | `0.1.0` (`netstandard2.1` + `net10.0`, deterministic portable `/_/` PDB paths) |
| Public API surface (1.0 API candidate) | **`149`** public types across **`13`** namespaces, **`83`** `DiagnosticCodes` |
| `.NET` automated tests | **`693`** passed, `0` failed, `0` skipped (`80` xUnit test files, `0` build warnings) |
| Python generator tests | **`25`** passed, `0` failed (model-free `tools/motionbricks-demo/test_generate.py`) |
| Export checks | **`6/6`** Khronos `gltf-validate` (`0` errors, `0` warnings); **`6/6`** `@pixiv/three-vrm-animation` playback (worst joint error `2.49e-6 m <= 1e-5 m`) |
| VRM fixtures & cross-rig matrix | **`7`** unmodified VRM 1.0 & 0.x fixtures (`1.42–1.92 m`), **`42`** ordered cross-rig pairs (`<= 3.64e-5°` rot err, `0.00e+0 m` FK consistency), committed golden dataset |
| Rendered demos | **`5`** Unity `6000.7.0f1` 1080p demos (`walk`, `pose_puppet`, `moving_chair`, `parkour`, `dynamic`) |
| Signed commit audit (`main`) | **`181 / 181`** commits verified GPG-signed `G` (`0` unsigned) |

---

## 2. Acceptance Evidence Table

All checks below were executed live on `v0.1.0` (`f33119f6b7cbdb0b1567f146f677f19e257a1385`) on
`2026-12-31`:

| # | Acceptance Item | Command | Measured Result | Status |
| --- | --- | --- | --- | --- |
| 1 | **CI pipeline (`main`)** | `gh run view 52820971509` | Run `52820971509` on `f33119f`: **`success`** across all 5 jobs (`build-and-test`, `validate-exports`, `pack-and-nuget-smoke`, `python-tool-tests`, `docs-and-release-hygiene`) | **PASS** |
| 2a | **`.NET` build & xUnit suite** | `dotnet build -c Release -v minimal && dotnet test -c Release --no-build --verbosity minimal` | `Build succeeded. 0 Warning(s), 0 Error(s)`; `Passed! Failed: 0, Passed: 693, Skipped: 0, Total: 693, Duration: 2 s` | **PASS** |
| 2b | **Python generator tests** | `uv run --with pytest --with numpy pytest -q tools/motionbricks-demo/test_generate.py` | `25 passed in 0.46s` | **PASS** |
| 2c | **glTF / VRMA export checks** | `(cd tools/gltf-validate && node validate.mjs)` & `(cd tools/three-vrm-check && node check.mjs)` | `6 files validated, 0 errors, 0 warnings`; `6 files played, worst joint error 2.49e-6 m, tolerance 1e-5 m` | **PASS** |
| 2d | **NuGet dual-TFM & consumer smoke** | `./tools/nuget-smoke.sh` | `PASS: NuGetSmokeConsumer ran VrmSomaRetarget 0.1.0` (`avatar='Seed-san', singleVrma=21488B, clipFrames=32, clipVrma=47488B`) | **PASS** |
| 2e | **Release & SemVer check** | `./tools/release-check.sh --require-tag` | `OK: branch is 'main'`, clean tree, SemVer `0.1.0`, `CHANGELOG.md` & UPM match, `tag 'v0.1.0' points to HEAD (f33119f)` — `Release check passed for v0.1.0.` | **PASS** |
| 3 | **1–500 character benchmark & batch regression** | `dotnet run -c Release --project tools/benchmarks/Benchmarks.csproj` | Consistent with [`benchmarks.md`](benchmarks.md): `0 B/frame` seq live alloc (`N=1..500`), `100.0%` rest-cache hit, `99.80%` decode reuse at `N=500`, `72.71 MB` heap peak, `1.338 ms` seq live tick at `N=500` (see §4) | **PASS** |
| 4a | **Demo reproduction pre-checks** | `./tools/unity-repro.sh --check-only` & `./tools/onnx-repro.sh --check-only` | Unity `6000.7.0f1` & UniVRM `v0.131.4` pins verified; `onnx-repro` ran 25/25 model-free generator tests (`OK`) | **PASS** |
| 4b | **Demo clip checks & SHA-256 parity** | `dotnet run -c Release --no-build --project tools/demo-clip-checks/DemoClipChecks.csproj -- --clip pose_puppet,moving_chair,parkour,dynamic` + `sha256sum` | All 5 clip JSON hashes and all 8 rendered media hashes match `docs/validation/*.md` byte-for-byte; `demo-clip-checks` reproduced `40 pass / 44 fail / 12 n/a` (`0` centreline hits on `moving_chair`, `dynamic`, `pose_puppet`, and all 3 VRM chars on `parkour`; see §3) | **PASS** |
| 5 | **Clean tree & commit signatures** | `git status --short`, `git rev-parse HEAD origin/main`, `git log --format='%G?'` | Clean tree; `HEAD == origin/main == v0.1.0` (`f33119f`); `181/181` commits signed `G` (`0` unsigned) | **PASS** |
| 6 | **Artifacts, docs & Markdown links** | `python3 tools/check-markdown-links.py` | `README.md`, `docs/ARCHITECTURE.md`, `CHANGELOG.md` (`0.1.0`), `docs/ROADMAP.md`, `docs/DEMOS.md`, and `docs/validation/REPORT.md` present; internal presentation outline intentionally archived out-of-repo during pre-release cleanup; all tracked relative links & anchors verified (`0` errors) | **PASS** |

---

## 3. Five Committed Demos & Hash Verification

All five demos are retargeted onto `Seed-san` (`1.580 m`, VRM 1.0), `humanis-default` (`1.703 m`,
VRM 1.0), and `Sakurada_Fumiriya` (`1.921 m`, VRM 0.x) with `--soma77` and rendered at 1080p in
Unity `6000.7.0f1` + UniVRM `0.131.4` (gallery in [`docs/DEMOS.md`](../DEMOS.md)):

| Demo | Frames (30 fps) | Clip JSON & Verified SHA-256 | Rendered Media SHA-256 | Validation Record |
| --- | ---: | --- | --- | --- |
| **`walk`** | `91` (`3.03 s`) | `source-clip-demo.json` (`bd4a92a6...2c72d4`) | `demo-walk.gif` (`12db347d...fffe8`) · `demo-walk.mp4` (`402a1430...77333`) | [`walk.md`](walk.md) |
| **`pose_puppet`** | `365` (`12.17 s`) | `demo-clips/pose_puppet.json` (`665e472f...38b67a`) | `motionbricks-pose-puppet.gif` (`b5ce4f5d...8843`) | [`pose-puppet.md`](pose-puppet.md) |
| **`moving_chair`** | `293` (`9.77 s`) | `demo-clips/moving_chair.json` (`64a6e4e9...9cccb`) | `motionbricks-moving-chair.gif` (`94a28c96...403ad`) | [`moving-chair.md`](moving-chair.md) |
| **`parkour`** | `394` (`13.13 s`) | `demo-clips/parkour.json` (`c0d77cda...69475`) | `motionbricks-parkour.gif` (`704e5823...7eab3`) | [`parkour.md`](parkour.md) |
| **`dynamic`** | `257` (`8.57 s`) | `demo-clips/dynamic.json` (`38b2ad77...a70d67`) | `motionbricks-dynamic.gif` (`70964395...60bd1`) | [`dynamic.md`](dynamic.md) |

All five clip JSON SHA-256 hashes and all eight rendered media SHA-256 hashes matched their
committed validation records byte-for-byte. On `demo-clip-checks` (`96` checks across the 4
MotionBricks clips × 4 subjects), the deterministic `40 pass / 44 fail / 12 n/a` output matches the
recorded per-clip expectations (with the `moving_chair`, `parkour`, and `dynamic` zero-centreline
assertions also enforced in CI by `DemoClipChecksTests`).

---

## 4. Benchmark Regression Check (1–500 Characters)

Re-run of `dotnet run -c Release --project tools/benchmarks/Benchmarks.csproj` on the 12-vCPU
Ubuntu 24.04.5 LTS VM (`.NET 10.0.16` Release, AVX2 `Vector<float>.Count=8`, 91-frame
`soma_walk_demo` cycled across all 7 VRM fixtures) compared against the committed baseline in
[`docs/validation/benchmarks.md`](benchmarks.md):

| `N` | Batch Par (ms) — Acceptance vs Baseline | Live Update Seq Mean (ms) — Acceptance vs Baseline | Seq Alloc / Frame | Rest Cache / Decode Reuse | Managed Heap Peak (MB) — Acceptance vs Baseline |
| ---: | --- | --- | ---: | --- | --- |
| `1` | `0.77` vs `1.10` | `0.004` vs `0.005` | `0 B` | `100.0%` / `0.00%` | `3.77` vs `4.03` |
| `10` | `3.18` vs `2.38` | `0.024` vs `0.042` | `0 B` | `100.0%` / `90.00%` | `10.54` vs `11.28` |
| `50` | `34.48` vs `11.51` | `0.207` vs `0.142` | `0 B` | `100.0%` / `98.00%` | `17.93` vs `18.23` |
| `100` | `45.87` vs `18.33` | `0.707` vs `0.281` | `0 B` | `100.0%` / `99.00%` | `31.11` vs `32.39` |
| `500` | `135.40` vs `65.50` | `1.338` vs `1.258` | `0 B` | `100.0%` / `99.80%` | `72.71` vs `72.92` |

*Note:* The acceptance benchmark ran concurrently with the parallel `.NET` build/test command on
the shared VM, explaining the higher wall-clock parallel batch totals at `N=50..500` (`12–24%`
CPU utilization vs `45–50%` idle baseline). All structural invariants — `0 B/frame` sequential
live sampling up to `500` characters, `100.0%` rest-pose cache hits, `99.80%` source decode reuse,
and `~72.7 MB` managed heap peak — match the committed baseline, and single-threaded live sampling
for `500` characters (`1.338 ms`) stays ~12× below a 60 Hz (`16.67 ms`) frame budget.

---

## 5. Out-of-Scope & Deferred Summary

Per [`docs/ROADMAP.md`](../ROADMAP.md), the following items are intentionally outside the frozen
`0.1.0` library scope:

- **Host authoring GUIs & persistence:** interactive 3D retarget previewers, visual skeleton-mapping
  editors, and host-level JSON character-profile databases belong in downstream host tools rather
  than this engine-independent library.
- **Additional CLI wrappers:** multi-avatar CLI fan-out, bulk directory conversion wrappers, and
  standalone diagnostic report viewers are deferred (`BatchRetargeter` and
  `RuntimeDiagnosticsCollector` already cover programmatic workflows).
- **Physics, cloth, and neural weights:** the library stays purely kinematic with zero bundled
  neural weights; all six Obi skirt-cloth collision-geometry candidates were formally evaluated and
  closed as rejected under the tiered acceptance guard.
- **Untested Unity environments:** direct execution covers Unity `6000.7.0f1` + UniVRM `0.131.4` +
  Mono (Linux headless); other Unity `6000.x` versions and IL2CPP remain expected-untested
  ([`docs/UNITY-COMPATIBILITY.md`](../UNITY-COMPATIBILITY.md)).

---

## 6. Milestone Freeze Policy

As of **`2026-12-31`** (`v0.1.0` acceptance):

- **Frozen:** No new features, new source adapters, or architectural changes will be added to the
  `0.1.0` milestone branch.
- **Allowed maintenance:** Critical bug fixes, documentation corrections, and dependency or security
  updates only.
- **Promotion to `1.0.0`:** Reserved for after downstream Unity host integration validates the
  `1.0` API candidate surface in a live production scene ([`docs/RELEASING.md`](../RELEASING.md)).
