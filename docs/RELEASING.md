# Release Procedure

This document defines how `vrm-soma-retarget` is versioned and released. It is written so any
maintainer or automation agent can execute a release repeatably without guessing.

## 1. Versioning Model

`vrm-soma-retarget` uses [Semantic Versioning 2.0.0](https://semver.org/spec/v2.0.0.html)
(`MAJOR.MINOR.PATCH`, with optional `-prerelease` suffixes such as `1.0.0-rc.1`).

### Single Source of Truth

The version is defined in **one place only**: `<Version>` in
[`Directory.Build.props`](../Directory.Build.props). Do not add `<Version>`, `<VersionPrefix>`,
`<AssemblyVersion>`, or `<FileVersion>` overrides in individual `.csproj` files or duplicate
version constants in C# code.

From that single `<Version>` element, the .NET SDK derives coherent metadata for both target
frameworks (`netstandard2.1` and `net10.0`) and all tool projects:

| Metadata | Derived value for `<Version>0.1.0</Version>` | Derived value for `<Version>1.0.0-rc.1</Version>` |
| --- | --- | --- |
| `PackageVersion` | `0.1.0` | `1.0.0-rc.1` |
| `AssemblyVersion` | `0.1.0.0` | `1.0.0.0` |
| `AssemblyFileVersion` | `0.1.0.0` | `1.0.0.0` |
| `AssemblyInformationalVersion` | `0.1.0+<commit-sha>` | `1.0.0-rc.1+<commit-sha>` |

`AssemblyVersionTests` (`tests/VrmSomaRetarget.Tests/AssemblyVersionTests.cs`) verifies on every
test run that `<Version>` is valid SemVer 2.0.0 and matches the compiled assembly attributes on
both `net10.0` and `netstandard2.1`.

### Pre-1.0 vs 1.0.0+

- **Current baseline (`0.1.0`):** Pre-1.0 development while Phase 0 release hardening completes
  (NuGet packaging, CI release checks, and release documentation). The 1.0 public API surface is
  already frozen and enforced by contract tests in [`docs/API.md`](API.md).
- **1.0.0 and later:** Full SemVer 1.x compatibility guarantees take effect when `v1.0.0` is tagged.

### Choosing the Next Version (from [`docs/API.md`](API.md#2-stability-promise-semver))

| Change scope | Bump | Required accompanying updates |
| --- | --- | --- |
| Bug fixes, internal refactors, performance/numerical hardening, docs — `PublicApi.snapshot.txt` unchanged | **Patch** (`x.y.Z`) | Add entry under `### Fixed` / `### Changed` in `CHANGELOG.md`. |
| Backwards-compatible public API additions (new types, new non-ambiguous overloads, new `DiagnosticCodes` constants, new opt-in properties with defaults) | **Minor** (`x.Y.0`) | Update `tests/VrmSomaRetarget.Tests/PublicApi.snapshot.txt` and `docs/API.md` in the feature commit; add entry under `### Added` in `CHANGELOG.md`. |
| Any breaking public API or data-contract change (removed/renamed public type or member, changed parameter/return type, nullability change, changed enum numeric value, changed default value, or modified existing method parameter list) | **Major** (`X.0.0`) | Update `PublicApi.snapshot.txt` and `docs/API.md`; document migration steps under `### Changed` / `### Removed` in `CHANGELOG.md`. |
| Release candidate prior to a stable tag | **Pre-release** (`X.Y.Z-rc.N`) | Same verification gates; mark the GitHub Release as a pre-release. |

## 2. Pre-Release Verification Gates

Before bumping the version or creating a tag, ensure you are on a clean, up-to-date `main` branch:

```bash
git checkout main
git fetch origin
git status --short               # must be empty
git rev-parse HEAD origin/main   # must match
```

Run the full .NET build and test suite (both `netstandard2.1` and `net10.0`, warnings-as-errors,
public-API contract tests, assembly-version tests, and README smoke tests):

```bash
dotnet restore
dotnet build -c Release --no-restore
dotnet test -c Release --no-build --logger "console;verbosity=normal"
```

Run both `.vrma` export validation checks (the exact CI `validate-exports` job, requires Node 22):

```bash
(cd tools/gltf-validate && npm ci && node validate.mjs)
(cd tools/three-vrm-check && npm ci && node check.mjs)
```

Verify dual-TFM NuGet packaging and the isolated external-project consumer smoke test:

```bash
dotnet pack src/VrmSomaRetarget -c Release -o artifacts/nupkg
./tools/nuget-smoke.sh
```

All commands above must pass with 0 errors and 0 warnings before proceeding.

## 3. Release Steps

Let `X.Y.Z` be the target release version (for example `1.0.0` or `1.1.0-rc.1`).

1. **Set the version** in [`Directory.Build.props`](../Directory.Build.props):
   ```xml
   <Version>X.Y.Z</Version>
   ```
   Also update `"version"` in `unity/com.sangingeum.vrm-soma-retarget/package.json` and
   `PackageVersion` in `unity/com.sangingeum.vrm-soma-retarget/Runtime/VrmSomaRetargetRuntimeInfo.cs`,
   then refresh the UPM plugins with `./tools/sync-unity-plugins.sh` (`./tools/release-check.sh`
   verifies all three versions match).
2. **Update [`CHANGELOG.md`](../CHANGELOG.md):**
   - Move the entries under `## [Unreleased]` into a new heading `## [X.Y.Z] - YYYY-MM-DD` (UTC
     or local release date in ISO-8601 format).
   - Leave an empty `## [Unreleased]` heading above it for future work.
   - If the release includes a public API change, verify it matches `docs/API.md` and
     `tests/VrmSomaRetarget.Tests/PublicApi.snapshot.txt`.
3. **Rebuild, re-run the test suite, and pack the `.nupkg`** so `AssemblyVersionTests` confirms
   the new version flows into both `net10.0` and `netstandard2.1` and the external-project NuGet
   smoke check passes:
   ```bash
   dotnet build -c Release --no-restore
   dotnet test -c Release --no-build --logger "console;verbosity=normal"
   dotnet pack src/VrmSomaRetarget -c Release -o artifacts/nupkg
   ./tools/nuget-smoke.sh
   ```
4. **Commit the release bump** on `main` with a signed Conventional Commit:
   ```bash
   git add Directory.Build.props CHANGELOG.md
   git commit -S -m "chore(release): vX.Y.Z"
   git log -1 --format="%H %G? %s"   # confirm signature status is G
   ```
5. **Run the pre-tag release check** on the clean working tree:
   ```bash
   ./tools/release-check.sh X.Y.Z
   ```
6. **Create an annotated, signed git tag** pointing at the release commit:
   ```bash
   git tag -s "vX.Y.Z" -m "Release vX.Y.Z"
   ```
7. **Re-run the release check with tag verification**:
   ```bash
   ./tools/release-check.sh --require-tag X.Y.Z
   ```
8. **Push `main` and the tag** to `origin`:
   ```bash
   git push origin main
   git push origin "vX.Y.Z"
   ```
9. **Create the GitHub Release** for tag `vX.Y.Z` (attaching `artifacts/nupkg/VrmSomaRetarget.X.Y.Z.nupkg`):
   - Using the GitHub CLI (add `--prerelease` if `X.Y.Z` contains a `-` suffix):
     ```bash
     gh release create "vX.Y.Z" "artifacts/nupkg/VrmSomaRetarget.X.Y.Z.nupkg" \
       --title "vX.Y.Z" --notes "<paste CHANGELOG.md section for X.Y.Z>"
     ```
   - Or via the GitHub web UI under **Releases → Draft a new release**, selecting tag `vX.Y.Z`,
     attaching `VrmSomaRetarget.X.Y.Z.nupkg`, and copying the matching section from `CHANGELOG.md`.
10. **Publish to NuGet.org (optional, once a NuGet.org API key is configured):**
    ```bash
    dotnet nuget push "artifacts/nupkg/VrmSomaRetarget.X.Y.Z.nupkg" \
      --api-key "${NUGET_API_KEY}" \
      --source https://api.nuget.org/v3/index.json
    ```

## 4. Related Release Documents

- **Frozen API contract & SemVer policy:** [`docs/API.md`](API.md)
- **Generated API reference:** [`docs/API-REFERENCE.md`](API-REFERENCE.md) (regenerate with
  `python3 tools/generate-api-reference.py`)
- **Architecture & troubleshooting:** [`docs/ARCHITECTURE.md`](ARCHITECTURE.md),
  [`docs/TROUBLESHOOTING.md`](TROUBLESHOOTING.md)
- **Local Unity & ONNX validation runbook:** [`docs/REPRODUCIBLE-VALIDATION.md`](REPRODUCIBLE-VALIDATION.md)
