# Contributing

Thanks for taking a look. Contributions of every size are welcome: bug reports, test characters, design feedback, documentation fixes, and code.

## Ways to help

- **Report a bug or a wrong retarget** — open an issue with the input pose/animation, the expected result and the actual result (numbers or screenshots help).
- **Add a test character** — a VRM (or other humanoid) with different proportions, rig conventions (T-pose / A-pose) or bone coverage is the most valuable contribution this project can get. Only share assets you have the right to redistribute (CC0, CC-BY or your own).
- **Improve the retargeting** — proportion compensation, rest-pose normalization, IK and contact preservation are the hard parts.
- **Add an adapter** — Mixamo, BVH, Unity Humanoid and other motion models are on the roadmap after VRM ↔ SOMA.

## Good first contributions

New here? Start with [docs/DESIGN.md](docs/DESIGN.md) — it states the canonical humanoid model, the VRM ↔ SOMA mapping table and the phase plan. Issues labelled `good first issue` are scoped to be picked up without prior context: adding a test character, documenting the SOMA 6D conversion, a per-joint validation report, a `.vrma` round-trip test.

## Development

Requirements: .NET 10 SDK. The core library targets `netstandard2.1` (Unity's Mono backend) and
`net10.0`; `System.Text.Json` is the only package reference on `netstandard2.1`.

```bash
dotnet build
dotnet test
```

Try the command-line tool on a committed fixture (see the Command line section of the
[README](README.md)):

```bash
dotnet run --project tools/retarget-cli -c Release -- fixtures/producers/kimodo-somaskel77.npz --avatar fixtures/humanis-default/humanis-default.vrm --out artifacts/out.vrma --report artifacts/report.json
```

Check the committed `.vrma` exports the way CI does (needs Node):

```bash
(cd tools/gltf-validate && npm ci && node validate.mjs)
(cd tools/three-vrm-check && npm ci && node check.mjs)
```

Verify dual-TFM NuGet packaging and an isolated external-project consumer reference:

```bash
./tools/nuget-smoke.sh
```

CI runs five jobs: `build-and-test` (.NET 10.0.x restore, build and the 693-test suite, including
the 7-fixture golden regression dataset in `GoldenDatasetTests`, `RuntimePoseBufferTests`,
`RuntimeAnimationBlendingTests`, and `CharacterProfileTests`),
`validate-exports` (Node 22: the Khronos glTF Validator and three-vrm playback over every
committed `.vrma`), `pack-and-nuget-smoke` (dual-TFM `dotnet pack` and `./tools/nuget-smoke.sh`),
`python-tool-tests` (25 model-free unit tests in `tools/motionbricks-demo/test_generate.py`), and
`docs-and-release-hygiene` (`tools/check-markdown-links.py`, `tools/release-check.sh --allow-branch`,
and `tools/unity-repro.sh --check-only`). Validation that needs Unity, the MotionBricks ONNX model
or the local Obi cloth package runs locally only — see the Building & validation coverage section of the
[README](README.md#building--validation-coverage) and
[docs/REPRODUCIBLE-VALIDATION.md](docs/REPRODUCIBLE-VALIDATION.md).

Guidelines:

- Read [docs/API.md](docs/API.md), [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md), [docs/DESIGN.md](docs/DESIGN.md) and [docs/MATH.md](docs/MATH.md) before changing a public API: API states the 1.0 API candidate surface, SemVer rules and snapshot update procedure (regenerate [docs/API-REFERENCE.md](docs/API-REFERENCE.md) with `python3 tools/generate-api-reference.py` and keep [docs/TROUBLESHOOTING.md](docs/TROUBLESHOOTING.md) aligned with `DiagnosticCodes`); ARCHITECTURE covers layers, data flow and invariants; DESIGN states the canonical model, the mapping table and the phase plan; MATH is the normative specification (definitions, equations, rules, acceptance bars) and [docs/MATH-EVIDENCE.md](docs/MATH-EVIDENCE.md) holds the measured tables, worked numbers and rest-pose tables. Update the snapshot and the document your change touches, with the code.
- The core library has **no Unity dependency** (engine-independent C#, `System.Numerics`).
- Every behaviour change comes with a test. Round-trip tests are first-class: VRM → SOMA → VRM must be quantified, not asserted as identical.
- If an intentional behaviour change moves any pinned number in the 7-fixture golden regression dataset (`tests/VrmSomaRetarget.Tests/GoldenDataset/`), refresh it deliberately with `VRM_SOMA_UPDATE_GOLDEN_DATASET=1 dotnet test -c Release --filter GoldenDatasetTests`, inspect the diff, and commit the updated dataset with an explanation (see [docs/REPRODUCIBLE-VALIDATION.md](docs/REPRODUCIBLE-VALIDATION.md#31-golden-regression-dataset-seven-fixtures)).
- Test characters need a provenance record and a licence (CC0, CC-BY or your own); see `fixtures/README.md`.
- Keep public APIs small and documented.
- Releases follow Semantic Versioning (`Directory.Build.props` `<Version>` is the single source of truth); see [docs/RELEASING.md](docs/RELEASING.md) and [CHANGELOG.md](CHANGELOG.md).
- Conventional Commits for messages (`feat:`, `fix:`, `docs:`, `test:` …).
- By contributing you agree that your contributions are licensed under Apache-2.0 (see [LICENSE](LICENSE)).

## Reporting security or licensing concerns

Open an issue or contact the maintainer. Please do not attach assets or model weights you cannot redistribute.
