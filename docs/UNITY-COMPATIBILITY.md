# Unity Compatibility Matrix

This document records the tested-versus-expected compatibility of `VrmSomaRetarget` and its
validation harness across Unity 6000.x, UniVRM versions, and scripting backends (Mono / IL2CPP).

> **Scope and honesty boundary:**
> - The in-repo **Unity Package Manager (UPM) package** lives at
>   [`unity/com.sangingeum.vrm-soma-retarget/`](../unity/README.md) with isolated Core
>   (`VrmSomaRetarget.dll`), Runtime (`VrmSomaRetarget.Unity.Runtime`), optional UniVRM 1.0
>   (`VrmSomaRetarget.Unity.UniVrm`), and Editor (`VrmSomaRetarget.Unity.Editor`) assemblies.
>   This matrix covers both that UPM package / `netstandard2.1` library and the Editor-only
>   visual-check harness (`tools/unity-visual-check/`).
> - **Verified rows were genuinely executed in Unity `6000.7.0f1` (Linux Editor batch mode, Mono):**
>   (1) the `.vrma` playback & visual-check harness with UniVRM `v0.131.4`
>   ([`docs/validation/unity-visual.md`](validation/unity-visual.md)), and (2) the UPM package
>   loading and executing `VrmSomaRetarget.dll` end to end (SOMA transfer + VRMA export/readback
>   via `System.Text.Json`) both **without** UniVRM (`uniVrmAdapter=absent`) and **with** UniVRM
>   `v0.131.4` (`uniVrmAdapter=loaded`). Every other row is explicitly marked **Expected,
>   untested** or **Unsupported** with its technical basis; no other Unity version, UniVRM
>   release, or IL2CPP player build has been executed.

## 1. Pinned Reference Configuration (In Repository)

The facts currently pinned in this repository (re-verified at the tip):

| Item | Pinned value | Source in repo |
| --- | --- | --- |
| Library target frameworks | `netstandard2.1` + `net10.0` (identical 149-type / 13-namespace surface, enforced by `PublicApiContractTests`) | [`src/VrmSomaRetarget/VrmSomaRetarget.csproj`](../src/VrmSomaRetarget/VrmSomaRetarget.csproj) |
| C# language level | `LangVersion=latest`, `Nullable=enable`, `Deterministic=true`, `TreatWarningsAsErrors=true`; internal `#if NETSTANDARD2_1` polyfills (`IsExternalInit`, `CallerArgumentExpressionAttribute`) are never exported | [`Directory.Build.props`](../Directory.Build.props), `src/VrmSomaRetarget/Compat/` |
| `netstandard2.1` runtime dependency | `System.Text.Json 10.0.16` (pulls 4 transitive packages: `Microsoft.Bcl.AsyncInterfaces 10.0.16`, `System.IO.Pipelines 10.0.16`, `System.Runtime.CompilerServices.Unsafe 6.1.2`, `System.Text.Encodings.Web 10.0.16`); zero Unity dependency | `VrmSomaRetarget.csproj`, `VrmSomaRetarget.deps.json` |
| Unity Editor (visual harness) | `6000.7.0f1 (ea2b73bb28cf)` (Unity 6.7 LTS), Linux Editor under `xvfb-run` + Mesa `llvmpipe` (`OpenGLCore`) | [`tools/unity-visual-check/ProjectSettings/ProjectVersion.txt`](../tools/unity-visual-check/ProjectSettings/ProjectVersion.txt) |
| UniVRM (visual harness) | `v0.131.4` (`com.vrmc.vrm` from `Packages/VRM10` + `com.vrmc.gltf` from `Packages/UniGLTF`) | [`tools/unity-visual-check/Packages/manifest.json`](../tools/unity-visual-check/Packages/manifest.json) |
| Unity API Compatibility Level | `.NET Standard 2.1` (`apiCompatibilityLevel: 6`) | `tools/unity-visual-check/ProjectSettings/ProjectSettings.asset` |
| Scripting backend (harness) | Mono (Editor default; `scriptingBackend: {}` in `ProjectSettings.asset`) | `tools/unity-visual-check/ProjectSettings/ProjectSettings.asset` |
| Unity harness assembly | `UnityVisualCheck.Editor` (`includePlatforms: ["Editor"]`, Editor-only), references `VRM10`, `VRM10.MToon10`, `UniGLTF`, `UniGLTF.Utils`, `UniHumanoid` | [`tools/unity-visual-check/Assets/Editor/UnityVisualCheck.Editor.asmdef`](../tools/unity-visual-check/Assets/Editor/UnityVisualCheck.Editor.asmdef) |

> **How the harness connects to the library today:** `tools/unity-visual-check` does **not** load
> `VrmSomaRetarget.dll` directly inside Unity. Instead, `tools/visual-clip-generator` runs
> `VrmSomaRetarget` under .NET 10 to produce `<character>.vrma` + `<character>.expected.json`, and
> the Unity Editor harness loads the VRM fixtures via
> `Vrm10.LoadPathAsync(path, canLoadVrm0X: true, ControlRigGenerationOption.None)` and verifies
> playback and rendering against those files. Direct in-Unity execution of `VrmSomaRetarget.dll`
> inside a Unity Editor or player runtime has not yet been executed.

## 2. Compatibility Matrix

Status key:
- **Verified** — genuinely executed in Unity on a real run whose report is recorded in this repo.
- **Expected, untested** — inferred from target frameworks, API surface, and static code audit;
  not yet executed in Unity.
- **Unsupported** — blocked by a known platform, API, or licensing constraint.

| Unity version | UniVRM version | Scripting backend | Scope | Status | Basis / notes |
| --- | --- | --- | --- | --- | --- |
| `6000.7.0f1` (6.7 LTS) | `v0.131.4` (`com.vrmc.vrm` + `com.vrmc.gltf`) | Mono (Linux Editor batch mode) | `.vrma` playback & Editor visual harness (VRM 1.0 + migrated VRM 0.x) | **Verified** | Recorded 2026-12-29 / 2026-12-30 runs of `Harness.Run` & `Sequence.Run` on `Seed-san` (VRM 1.0), `humanis-default` (VRM 1.0), and `Sakurada_Fumiriya` (VRM 0.x migrated via `canLoadVrm0X: true`): worst joint diff `2.6e-6 m`, pose delta `3.4e-5°`, `magentaPixels: 0`, `failures: []` ([`report.json`](validation/unity-visual/report.json)). |
| `6000.7.0f1` (6.7 LTS) | None (UniVRM absent) & `v0.131.4` (`com.vrmc.vrm`) | Mono (Linux Editor batch mode) | Direct in-Unity UPM package (`com.sangingeum.vrm-soma-retarget`, `VrmSomaRetarget.dll` `netstandard2.1`, direct playback, crossfade, character profile, runtime diagnostics, hand contact IK, two-hand constraints, Unity Humanoid adapter & opt-in Unity Job System) | **Verified (Editor batch mode); player untested** | Executed 2026-12-30 in isolated scratch projects via `VerifyPackageLoaded`, `VerifyRuntimePlayback`, `VerifyCrossfade`, `VerifyCharacterProfile`, `VerifyRuntimeDiagnostics`, `VerifyHandContactIk`, `VerifyTwoHandConstraint`, `VerifyUnityHumanoidAdapter`, & `VerifyJobSystem`: 0 CS errors; direct playback (`vrmaFilesCreated=0`, VRMA parity `7.95e-16 deg`), crossfade (`<= 1.95e-15 deg`), `UnityCharacterProfile` (`restCached=True`, `TransferClip` parity `2.92e-15 deg` / `0.00 m`), all four runtime diagnostic cases (`RUNTIME_MISSING_BONE`, `RUNTIME_INVALID_POSE`, `SOMA_TPOSE_CONVENTION_SUSPECTED`, `RUNTIME_CONTACT_FAILURE`, healthy=0), two-handed `HandContactSolver.SolveBuffer` (`leftErr=2.98e-8 m`, `rightErr=9.42e-8 m`, `carrySpanErr=1.19e-7 m`, `RETARGET_HAND_CONTACT_OUT_OF_REACH` clamp `0.4997 m`), `TwoHandConstraint` (`requiredSpan=0.34 m`, `spanErr=5.96e-8 m`, `midErr=4.47e-8 m`, `RETARGET_TWO_HAND_SPAN_UNREACHABLE`), `UnityHumanoidAdapter` (55-bone `HumanBodyBones` ↔ `HumanoidJoint` ↔ VRM 1.0 reflection bijection, rest/posed round-trip `0.00 deg` / `0.00 m` with rotated root + intermediate non-humanoid node, cross-rig arm delta `9.08e-6 deg`, hips-Y scale `0.00 m`, direct profile playback `19` bones, `RUNTIME_MISSING_BONE` on non-human `Animator` and missing bone), and `UnityJobPoseSampler` (`IJobParallelFor` + `IJob`, `burst=False`, zero `com.unity.collections` / `com.unity.burst` dependency, `32` characters × `19` joints: `maxLocalDeg=1.58e-15`, `maxDeltaDeg=7.95e-16`, `maxPosErrM=6.66e-8 m`, `maxRootErrM=0.00 m`, `singleIJobMaxDeg=1.13e-15`, `transformDiffDeg=0.00 deg`, `jobTickMs=0.190` / `seqTickMs=0.216` core and `0.387` / `0.218` UniVRM, 0 `NativeArray` leaks) succeeded both without UniVRM (`uniVrmAdapter=absent`) and with UniVRM `0.131.4` (`uniVrmAdapter=loaded`). Standalone player build remains untested. |
| `6000.0 LTS` – `6000.6.x` (other Unity 6000.x) | `v0.131.4` (`VRM10`) | Mono | Library `netstandard2.1` + `.vrma` + Editor harness | **Expected, untested** | All Unity 6000.x releases support `.NET Standard 2.1` and the `UniVRM10` APIs used by the harness (`Vrm10.LoadPathAsync`, `IVrm10SpringBoneRuntime`). Manifest package versions (`com.unity.collections 6.7.0`, `com.unity.burst 2.0.0`) may need adjustment to match the target 6000.x minor when opening `tools/unity-visual-check`. |
| `6000.x` | `v0.127.x` – `v0.131.x` (`VRM10`) | Mono | `.vrma` playback + library `netstandard2.1` | **Expected, untested** | `VrmaExporter` emits spec-compliant glTF 2.0 + `VRMC_vrm_animation` 1.0 (verified in CI by Khronos glTF Validator and `@pixiv/three-vrm-animation 3.7.0`). The visual harness itself pins `v0.131.4` and relies on `Vrm10FastSpringboneRuntimeStandalone` and `MToon10` material properties that may differ on older UniVRM minors. |
| `6000.x` | Legacy UniVRM `0.x` (`com.vrmc.univrm` / `VRM`) | Mono | Library VRM 0.x ingest only (not `.vrma` playback or harness) | **Expected (partial), untested** | `VrmAdapter.ReadFile` reads VRM 0.x `.vrm` files directly from glTF JSON (handling thumb-chain rename and 180° Y frame conversion). However, `.vrma` (`VRMC_vrm_animation`) is a VRM 1.0 extension: playback in Unity needs `VRM10` (`com.vrmc.vrm`, which migrates 0.x avatars via `canLoadVrm0X: true`) or applying retargeted `Pose` rotations directly to Unity `Humanoid` bones. The visual harness does not install or support legacy `com.vrmc.univrm`. |
| `6000.x` | `v0.131.4` (`VRM10`) | **IL2CPP** (Standalone / Mobile / WebGL player) | Direct in-Unity `VrmSomaRetarget.dll` (`netstandard2.1`) | **Expected with caveats, untested** | Static audit of `src/VrmSomaRetarget/` confirms **zero** `System.Reflection`, `Reflection.Emit`, `dynamic`, `Expression<T>`, `unsafe`, or P/Invoke; core VRM/SOMA/Retarget/VRMA/Producer paths use only `System.Numerics` + AOT-safe `JsonDocument`/`Utf8JsonWriter`. **Known IL2CPP caveat:** `CollisionProfileDocument.ToJson()` and `FromJson()` (`src/VrmSomaRetarget/Collision/CollisionProfile.cs`) call reflection-based `JsonSerializer.Serialize`/`Deserialize`, which requires a `link.xml` preserving `VrmSomaRetarget.Collision` DTOs under Managed Code Stripping. Not yet built or executed with IL2CPP. |
| `2022.3 LTS` | `v0.127+` (`VRM10`) | Mono | Library `netstandard2.1` + `.vrma` | **Expected (library only), untested** | Unity 2022.3 LTS supports `.NET Standard 2.1`, matching `VrmSomaRetarget`'s `netstandard2.1` assembly. The `tools/unity-visual-check` project itself targets Unity 6000.7.0f1 package versions and is not tested on 2022.3. |
| `< 2021.2` or `.NET Standard 2.0` profile | Any | Mono / IL2CPP | Library `netstandard2.1` | **Unsupported** | `VrmSomaRetarget` targets `netstandard2.1` (`ReadOnlySpan<T>`, `Span<T>`, `HashCode`, etc.) and cannot load under `.NET Standard 2.0` or older Unity runtimes. |
| Any Unity version with `-nographics` | Any | Any | Visual-check harness (`Harness.Run` / `Sequence.Run`) | **Unsupported** | The harness renders to a `RenderTexture` and requires a GPU or `xvfb-run` + Mesa `llvmpipe` (`OpenGLCore`). Does not restrict headless use of `VrmSomaRetarget.dll` itself. |
| Clean checkout / CI (without local Obi 7.2 license) | `v0.131.4` | Mono | Harness with `-vcSkirtCloth obi` | **Unsupported (local-only paid option)** | Obi 7.2 is a paid Unity Asset Store package (`Assets/Obi/` and `Assets/csc.rsp` are git-ignored). Clean checkouts must use `-vcSkirtCloth off` (the default); `-vcSkirtCloth obi` exits 2 without a local install. |

## 3. Requirements Imposed on a Unity Project

### 3.1 Using `VrmSomaRetarget` (`netstandard2.1`) Inside Unity

1. **API Compatibility Level:** Set **Player Settings → Configuration → Api Compatibility Level**
   to **`.NET Standard 2.1`** (`apiCompatibilityLevel: 6` in `ProjectSettings.asset`; `.NET
   Framework` also works where available, while `.NET Standard 2.0` is unsupported).
2. **Assemblies to install:** Copy `lib/netstandard2.1/VrmSomaRetarget.dll` (and optionally
   `VrmSomaRetarget.xml` for IDE docs) from the NuGet package into `Assets/Plugins/` (or install
   via NuGetForUnity), together with its `netstandard2.1` dependency closure if not already
   present in the project:
   - `System.Text.Json` `10.0.16`
   - `Microsoft.Bcl.AsyncInterfaces` `10.0.16`
   - `System.IO.Pipelines` `10.0.16`
   - `System.Runtime.CompilerServices.Unsafe` `6.1.2`
   - `System.Text.Encodings.Web` `10.0.16`

   Ensure only one version of each `System.*` / `Microsoft.Bcl.*` assembly exists across
   `Assets/Plugins/` and other UPM packages to avoid duplicate-assembly compiler errors.
3. **C# compiler / polyfills:** No special Unity C# version or extra polyfill package is needed.
   Although the library compiles with `LangVersion=latest`, its `netstandard2.1` polyfills
   (`IsExternalInit`, `CallerArgumentExpressionAttribute`) are `internal` and emit standard
   `.NET Standard 2.1` IL.
4. **Coordinate conversion at the Unity boundary:** `VrmSomaRetarget` operates in glTF 2.0
   right-handed coordinates (`+Y` up, `+Z` forward, metres). When applying `Pose` world positions
   or quaternions directly in Unity's left-handed space without `.vrma`, negate `X` on positions
   `(-x, y, z)` and negate `(y, z)` on quaternions `(x, -y, -z, w)` (or use
   `CollisionProfileCoordinates` for bone-local collision geometry). When going through `.vrma`
   and UniVRM 1.0, UniVRM handles the handedness conversion on import.
5. **IL2CPP & Managed Code Stripping:**
   - Core retargeting, VRM/VRMA I/O, SOMA/SOMA-77 adapters, and MotionBricks/Kimodo NPZ readers
     do not use reflection or runtime code generation.
   - If your IL2CPP build calls `CollisionProfileDocument.ToJson()` or
     `CollisionProfileDocument.FromJson(string)`, add a `link.xml` preserving
     `VrmSomaRetarget.Collision` types (`preserve="all"`) until source-generated or DOM
     serialization replaces reflection-based `JsonSerializer`.

### 3.2 VRM Runtime Packages in Unity

- **VRM 1.0 avatars and `.vrma` playback (recommended):** Install UniVRM 1.0 (`com.vrmc.vrm` and
  `com.vrmc.gltf`, pinned at `v0.131.4` in this repo). Loading with
  `Vrm10.LoadPathAsync(path, canLoadVrm0X: true, ...)` handles **both** VRM 1.0 and migrated
  VRM 0.x avatars through one runtime path.
- **Legacy VRM 0.x projects (`com.vrmc.univrm` / `VRM` package):** `VrmAdapter` reads VRM 0.x
  files natively, but `.vrma` (`VRMC_vrm_animation`) is a VRM 1.0 specification extension. Legacy
  0.x runtimes without `VRM10` must either migrate avatars on load with `com.vrmc.vrm` or apply
  retargeted `Pose` rotations directly to Unity `Humanoid` bone transforms.

### 3.3 Editor-Only vs Runtime Separation

- **Runtime-safe (zero Unity dependency):** The entire `VrmSomaRetarget` assembly
  (`src/VrmSomaRetarget/`) contains no `UnityEditor` or `UnityEngine` references and can run in
  Editor scripts, standalone .NET tools, or Unity Runtime player code (subject to the
  `System.Text.Json` and IL2CPP notes above).
- **Editor-only (not for player builds):** Everything under `tools/unity-visual-check/Assets/Editor/`
  (`UnityVisualCheck.Editor.asmdef`, `"includePlatforms": ["Editor"]`) and
  `tools/unity-visual-check/Assets/ObiSmoke/Editor/` depends on `UnityEditor`, batch-mode
  `EditorApplication.Exit`, and edit-mode `SkinnedMeshRenderer.BakeMesh` snapshots. Do not copy
  harness scripts into a runtime assembly.

## 4. How to Verify a New Matrix Row

Follow [`docs/REPRODUCIBLE-VALIDATION.md`](REPRODUCIBLE-VALIDATION.md) and
[`tools/unity-visual-check/README.md`](../tools/unity-visual-check/README.md):

1. **Verify the `.NET` baseline and `netstandard2.1` contract first:**
   ```bash
   dotnet build -c Release
   dotnet test -c Release --no-build
   (cd tools/gltf-validate && npm ci && node validate.mjs)
   (cd tools/three-vrm-check && npm ci && node check.mjs)
   ```
   Confirm `PublicApi_NetStandard21_MatchesFrozenSnapshot` passes and all 6 committed `.vrma`
   files pass glTF Validator and `three-vrm-check`.
2. **Configure the target Unity / UniVRM environment:**
   - Open or point `UNITY_BIN` at the Unity editor version under test.
   - Check `tools/unity-visual-check/ProjectSettings/ProjectVersion.txt`,
     `Packages/manifest.json` (`com.vrmc.vrm` / `com.vrmc.gltf` tag), and
     `ProjectSettings/ProjectSettings.asset` (`apiCompatibilityLevel: 6`, `ColorSpace.Linear`).
   - For the pinned baseline (`6000.7.0f1` + `v0.131.4`), run `./tools/unity-repro.sh --check-only`.
3. **Run the batch-mode visual integrity harness and sequence check:**
   ```bash
   # Integrity harness (61 frames x 3 characters -> report.json)
   ./tools/unity-repro.sh --mode harness --out artifacts/unity-repro/harness

   # Walk demo sequence (91 frames x 3 characters, clean-checkout spring-bone default)
   ./tools/unity-repro.sh --mode walk --cloth off --out artifacts/unity-repro/walk
   ```
   (For a non-pinned Unity/UniVRM version, invoke the raw `Unity -batchmode -projectPath ...`
   commands in [`docs/REPRODUCIBLE-VALIDATION.md`](REPRODUCIBLE-VALIDATION.md#5-unity-visual-and-sequence-reproduction)
   directly so the pin guard does not reject the new version.)
4. **Check pass bars before promoting a row to Verified:**
   - `Harness.Run` exits `0`, `failures: []`, max joint position diff `<= 0.005 m` (5 mm), max
     pose delta `<= 0.5°`, `magentaPixels: 0` on all 15 capture frames.
   - `Sequence.Run` exits `0`, `failures: []`, `magentaPixels: 0`, silhouette margins `>= 2%`.
5. **Additional check for Runtime / IL2CPP rows:**
   - Build a Standalone or target-platform player with **IL2CPP** and **Managed Code Stripping**
     enabled (record the stripping level).
   - Run an end-to-end smoke call inside the player (`VrmAdapter.Read` → `SomaAdapter.Decode` →
     `TransferClip.Transfer` → `VrmaExporter.Export` → `VrmaReader.Read`, plus
     `CollisionProfileDocument.ToJson`/`FromJson` if used) and confirm zero `MissingMethodException`
     or `NotSupportedException` errors.
6. **Record the result:** Promote the row in §2 to **Verified** with the exact Unity version,
   UniVRM tag, scripting backend, platform/graphics API, date, and measured evidence.

## 5. Related Documents and Roadmap

- **Canonical local Unity & ONNX runbook:** [`docs/REPRODUCIBLE-VALIDATION.md`](REPRODUCIBLE-VALIDATION.md)
- **Measured Unity 6000.7.0f1 + UniVRM 0.131.4 results:** [`docs/validation/unity-visual.md`](validation/unity-visual.md)
- **Library architecture & data flow:** [`docs/ARCHITECTURE.md`](ARCHITECTURE.md)
- **1.0 API candidate & dual-TFM parity:** [`docs/API.md`](API.md)
- **Unity UPM package (`com.sangingeum.vrm-soma-retarget`):** [`unity/README.md`](../unity/README.md) — installable UPM package with isolated Core, Runtime, optional UniVRM 1.0, and Editor assemblies plus `Runtime/Plugins/link.xml`. Standalone Mono and IL2CPP player build verification remains the next step.
