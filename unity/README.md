# Unity Package (`com.sangingeum.vrm-soma-retarget`)

This directory holds the official Unity Package Manager (UPM) package for `vrm-soma-retarget`,
exposing the engine-independent `VrmSomaRetarget` library (`netstandard2.1`) to Unity 6000.x
projects with strict assembly isolation between the core library, Unity Runtime glue, optional
UniVRM 1.0 integration, and Editor tooling.

## Installation

### Via Git URL (Unity Package Manager)

In Unity (`Window → Package Manager → + → Add package from git URL...`), or in your project's
`Packages/manifest.json`:

```json
{
  "dependencies": {
    "com.sangingeum.vrm-soma-retarget": "https://github.com/sangingeum/vrm-soma-retarget.git?path=/unity/com.sangingeum.vrm-soma-retarget"
  }
}
```

Pin a specific release tag by appending `#vX.Y.Z` once tagged:
`https://github.com/sangingeum/vrm-soma-retarget.git?path=/unity/com.sangingeum.vrm-soma-retarget#v0.1.0`.

### Via Local Path (Source Checkout)

```json
{
  "dependencies": {
    "com.sangingeum.vrm-soma-retarget": "file:../path/to/vrm-soma-retarget/unity/com.sangingeum.vrm-soma-retarget"
  }
}
```

## Assembly Layout and Dependency Isolation

The package separates engine-independent retargeting from Unity Runtime, Unity Editor, and UniVRM
into four distinct assembly boundaries:

| Assembly / Plugin | Path | Depends on | Purpose |
| --- | --- | --- | --- |
| `VrmSomaRetarget.dll` (precompiled `netstandard2.1`) | `Runtime/Plugins/` | `System.Numerics`, `System.Text.Json` (zero `UnityEngine` / `UnityEditor` / `UniVRM`) | Complete frozen 1.0 retargeting library (`VrmAdapter`, `SomaAdapter`, `Soma77Adapter`, `RetargetCore`, `TransferClip`, `FootContactSolver`, `VrmaExporter`, `VrmaReader`, producers, validation, collision). |
| `VrmSomaRetarget.Unity.Runtime` | `Runtime/VrmSomaRetarget.Unity.Runtime.asmdef` | `VrmSomaRetarget.dll`, `UnityEngine` (`com.unity.modules.animation`) | Coordinate conversion (`UnityCoordinateBridge`), `HumanBodyBones` ↔ `HumanoidJoint` table (`HumanoidBoneMap`), `Animator` rest-normalised pose application, and runtime metadata (`VrmSomaRetargetRuntimeInfo`). **No `UnityEditor` and no UniVRM dependency.** |
| `VrmSomaRetarget.Unity.UniVrm` *(optional)* | `Runtime/UniVrm/VrmSomaRetarget.Unity.UniVrm.asmdef` | `VrmSomaRetarget.Unity.Runtime`, `VRM10`, `UniGLTF`, `UniHumanoid` | Guarded by `versionDefines` on `com.vrmc.vrm` (`>= 0.120.0`, symbol `VRM_SOMA_UNIVRM_10`). Compiles **only** when UniVRM 1.0 is installed; provides `UniVrmRetargetBridge` for `Vrm10Instance` (VRM 1.0 and UniVRM-migrated VRM 0.x). |
| `VrmSomaRetarget.Unity.Editor` | `Editor/VrmSomaRetarget.Unity.Editor.asmdef` | `VrmSomaRetarget.Unity.Runtime`, `UnityEditor` | Strictly `"includePlatforms": ["Editor"]`. Provides `Tools/VRM SOMA Retarget/Package Info` window and batch-mode verification hook `VrmSomaRetargetMenu.VerifyPackageLoaded`. |

### Why Precompiled `netstandard2.1` Plugins Are Shipped

1. **C# language boundary:** `src/VrmSomaRetarget/` compiles with `<LangVersion>latest</LangVersion>`
   (C# 10+ syntax such as file-scoped namespaces), whereas Unity 6000.x compiles package scripts
   with C# 9.0. Shipping the compiled `netstandard2.1` `VrmSomaRetarget.dll` avoids maintaining a
   divergent C# 9 source fork and guarantees exact parity with the frozen 1.0 API snapshot
   (`PublicApi_NetStandard21_MatchesFrozenSnapshot`).
2. **`System.Text.Json` closure:** Unity 6000.x's `.NET Standard 2.1` profile does not ship
   `System.Text.Json`. `Runtime/Plugins/` therefore bundles `System.Text.Json 10.0.16` and its
   four transitive MIT-licensed BCL assemblies (`System.IO.Pipelines`, `System.Text.Encodings.Web`,
   `Microsoft.Bcl.AsyncInterfaces`, `System.Runtime.CompilerServices.Unsafe`) alongside
   `Runtime/Plugins/link.xml` (preserving `VrmSomaRetarget.Collision` DTOs under IL2CPP Managed
   Code Stripping).
3. **Refreshing the plugins:** After modifying `src/VrmSomaRetarget/`, run:
   ```bash
   ./tools/sync-unity-plugins.sh
   ```
   This publishes `src/VrmSomaRetarget` (`Release`, `netstandard2.1`) and updates `Runtime/Plugins/`.

## Version Synchronization

`unity/com.sangingeum.vrm-soma-retarget/package.json` (`"version"`) and
`VrmSomaRetargetRuntimeInfo.PackageVersion` track `<Version>` in [`Directory.Build.props`](../Directory.Build.props).
`./tools/release-check.sh` verifies all three match on every CI run and before every release.

## Headless Verification

To verify the package compiles and executes `VrmSomaRetarget.dll` end to end in Unity 6000.7.0f1
(both with and without UniVRM installed):

```bash
Unity -batchmode -nographics -quit \
  -projectPath /path/to/unity-project \
  -executeMethod VrmSomaRetarget.Unity.Editor.VrmSomaRetargetMenu.VerifyPackageLoaded \
  -logFile verify.log
```

A healthy run exits `0` and logs `VRM-SOMA-RETARGET UPM VERIFY OK:` with `vrmaBytes > 0`,
`readbackSamples=1`, and `uniVrmAdapter=absent` (without UniVRM) or `uniVrmAdapter=loaded` (with
`com.vrmc.vrm` installed).

## What Is In vs Out

- **In:** Precompiled `VrmSomaRetarget` `netstandard2.1` library + XML docs + `link.xml`,
  `System.Text.Json` BCL plugins, `UnityCoordinateBridge`, `HumanoidBoneMap`,
  `VrmSomaRetargetRuntimeInfo`, optional `UniVrmRetargetBridge`, and Editor info/smoke tooling.
- **Out (kept outside the UPM package):** VRM avatar fixtures (`fixtures/`), producer `.npz`
  slices, demo media, ONNX models, paid Obi Cloth 7.2 assets, and the visual-check harness
  (`tools/unity-visual-check/`).

## Licence

Apache-2.0 (`LICENSE.md`). Bundled Microsoft .NET BCL plugin assemblies in `Runtime/Plugins/` are
MIT-licensed — see [`com.sangingeum.vrm-soma-retarget/Third Party Notices.md`](com.sangingeum.vrm-soma-retarget/Third%20Party%20Notices.md)
and [`docs/LICENSES.md`](../docs/LICENSES.md).
