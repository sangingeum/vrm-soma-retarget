# Contributing

Thanks for taking a look. Contributions of every size are welcome: bug reports, test characters, design feedback, documentation fixes, and code.

## Ways to help

- **Report a bug or a wrong retarget** — open an issue with the input pose/animation, the expected result and the actual result (numbers or screenshots help).
- **Add a test character** — a VRM (or other humanoid) with different proportions, rig conventions (T-pose / A-pose) or bone coverage is the most valuable contribution this project can get. Only share assets you have the right to redistribute (CC0, CC-BY or your own).
- **Improve the retargeting** — proportion compensation, rest-pose normalization, IK and contact preservation are the hard parts.
- **Add an adapter** — Mixamo, BVH, Unity Humanoid and other motion models are on the roadmap after VRM ↔ SOMA.

## Development

Requirements: .NET 8 SDK.

```bash
dotnet build
dotnet test
```

Guidelines:

- The core library has **no Unity dependency** (engine-independent C#, `System.Numerics`).
- Every behaviour change comes with a test. Round-trip tests are first-class: VRM → SOMA → VRM must be quantified, not asserted as identical.
- Keep public APIs small and documented.
- Conventional Commits for messages (`feat:`, `fix:`, `docs:`, `test:` …).
- By contributing you agree that your contributions are licensed under Apache-2.0 (see [LICENSE](LICENSE)).

## Reporting security or licensing concerns

Open an issue or contact the maintainer. Please do not attach assets or model weights you cannot redistribute.
