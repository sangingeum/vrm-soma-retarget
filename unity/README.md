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
| `VrmSomaRetarget.dll` (precompiled `netstandard2.1`) | `Runtime/Plugins/` | `System.Numerics`, `System.Text.Json` (zero `UnityEngine` / `UnityEditor` / `UniVRM`) | Complete frozen 1.0 retargeting library (`SimdQuaternionMath`, `VrmAdapter`, `SomaAdapter`, `Soma77Adapter`, `MixamoAdapter`, `BvhReader`, `CustomSkeletonAdapter`, `CustomSkeletonMapping`, `AutoBoneMapper`, `BoneMappingOverride`, `RetargetCore`, `TransferClip`, `BatchRetargeter`, `SkeletonCache`, `RestPoseCache`, `PoseCache`, `AnimationCompressor`, `CompressedClip`, `RuntimePoseBuffer`, `RuntimeClipPlayer`, `RuntimeClipCrossfader`, `RuntimeDiagnosticsCollector`, `CharacterRetargetProfile`, `CharacterRetargetConfig`, `BodyOrientationCoordinator`, `FootContactSolver`, `HandContactSolver`, `ContactBlender`, `CollisionAwarenessSolver`, `MotionSmoother`, `JointLimitSolver`, `VrmaExporter`, `VrmaReader`, producers, validation, collision incl. `EnvironmentObstacle`). |
| `VrmSomaRetarget.Unity.Runtime` | `Runtime/VrmSomaRetarget.Unity.Runtime.asmdef` | `VrmSomaRetarget.dll`, `UnityEngine` (`com.unity.modules.animation`) | Unity Humanoid adapter (`UnityHumanoidAdapter`, `UnityHumanoidRig`, `UnityHumanoidOptions`), coordinate conversion (`UnityCoordinateBridge` incl. `ToCanonicalHandTarget` & `ToCanonicalTwoHandConstraint`), 55-bone `HumanBodyBones` ↔ `HumanoidJoint` ↔ VRM 1.0 bone-name table (`HumanoidBoneMap`), zero-alloc bone cache (`HumanoidBoneBinding`), per-character profile (`UnityCharacterProfile`), Unity log sink (`UnityDiagnosticsSink`), direct playback & crossfade (`SomaClipPlayerBehaviour`), opt-in Unity Job System pose sampler (`UnityJobPoseSampler`, `SamplePoseParallelJob`, `SampleSinglePoseJob`), and runtime metadata (`VrmSomaRetargetRuntimeInfo`). **No `UnityEditor`, no `com.unity.collections`, no Burst, and no UniVRM dependency.** |
| `VrmSomaRetarget.Unity.UniVrm` *(optional)* | `Runtime/UniVrm/VrmSomaRetarget.Unity.UniVrm.asmdef` | `VrmSomaRetarget.Unity.Runtime`, `VRM10`, `UniGLTF`, `UniHumanoid` | Guarded by `versionDefines` on `com.vrmc.vrm` (`>= 0.120.0`, symbol `VRM_SOMA_UNIVRM_10`). Compiles **only** when UniVRM 1.0 is installed; provides `UniVrmRetargetBridge` (`CreateCharacterProfile`, `CreateBoneBinding`, `ApplyPoseBuffer`, `ApplyRestNormalizedPose`) for `Vrm10Instance` (VRM 1.0 and UniVRM-migrated VRM 0.x). |
| `VrmSomaRetarget.Unity.Editor` | `Editor/VrmSomaRetarget.Unity.Editor.asmdef` | `VrmSomaRetarget.Unity.Runtime`, `UnityEditor` | Strictly `"includePlatforms": ["Editor"]`. Provides `Tools/VRM SOMA Retarget/Package Info` window and batch-mode verification hooks (`VerifyPackageLoaded`, `VerifyRuntimePlayback`, `VerifyCrossfade`, `VerifyCharacterProfile`, `VerifyRuntimeDiagnostics`, `VerifyHandContactIk`, `VerifyTwoHandConstraint`, `VerifyUnityHumanoidAdapter`, `VerifyJobSystem`). |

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

## Runtime Animation API (Direct Playback, Sampling, Blending, Crossfade)

`.vrma` remains the storage and interchange format (`VrmaExporter` / `VrmaReader`). For live
in-game playback, `RuntimeClipPlayer` + `RuntimePoseBuffer` + `RuntimeClipCrossfader` +
`SomaClipPlayerBehaviour` retarget a `SomaClip` or `Soma77Clip` once in memory (or wrap an imported
`VrmaClip` via `RuntimeClipPlayer.FromVrmaClip`) and sample, blend, crossfade, and apply frames
directly to Unity transforms with **zero per-frame heap allocations** and **zero `.vrma` files
created**:

```csharp
using UnityEngine;
using VrmSomaRetarget.Retarget;
using VrmSomaRetarget.Soma;
using VrmSomaRetarget.Unity;
using VrmSomaRetarget.Vrm;

// 1. Parse target VRM skeleton once (or reuse a cached Skeleton).
var target = VrmAdapter.ReadFile(vrmPath).Skeleton;

// 2. Bind a SomaClip (or Soma77Clip / imported VrmaClip) directly to SomaClipPlayerBehaviour.
var player = avatarGameObject.AddComponent<SomaClipPlayerBehaviour>();
player.Loop = true;
player.PlaybackSpeed = 1.0f;
player.Bind(
    walkClip,
    target,
    contactIk: new ContactIkOptions { Enable = true }, // optional IK / FloorClamp
    useSoma77Expansion: true);                         // optional SOMA-77 finger expansion

// 3. Smoothly crossfade to a second clip over 0.35 seconds (zero per-frame allocations):
player.CrossfadeTo(runClip, durationSeconds: 0.35f, nextLoop: true, nextPlaybackSpeed: 1.0f);

// Or drive sampling and manual weighted blending directly in engine-agnostic code:
var bufA = new RuntimePoseBuffer(target);
var bufB = new RuntimePoseBuffer(target);
var blended = new RuntimePoseBuffer(target);
clipPlayerA.Sample(timeSeconds, bufA, loop: true, playbackSpeed: 1.25f);
clipPlayerB.SampleNormalized(0.5f, bufB, loop: true);
blended.Blend(bufA, bufB, weight: 0.5f); // shortest-arc slerp + root lerp, 0 bytes allocated
```

When `com.vrmc.vrm` is installed, the optional `VrmSomaRetarget.Unity.UniVrm` assembly binds a
`Vrm10Instance` directly to the same allocation-free `RuntimePoseBuffer`:

```csharp
using VrmSomaRetarget.Unity.UniVrm;

var binding = UniVrmRetargetBridge.CreateBoneBinding(vrm10Instance, target);
player.Bind(walkClip, target, binding: binding, rootReference: vrm10Instance.transform);
```

Direct runtime playback matches `VrmaExporter` → `VrmaReader` readback within `< 1e-3 deg`
rotation and `< 1e-5 m` position (verified in xUnit across all 7 fixtures and in headless Unity
6000.7.0f1 at `~7.95e-16 deg` / `~5.96e-8 m`).

## Character Profile, Rest-Pose Cache, and Configuration

`CharacterRetargetProfile` (engine-agnostic core) and `UnityCharacterProfile` (Unity Runtime) bind
a character's skeleton and Unity transforms once, caching both the canonical rest pose and Unity
rest world rotations so they are reused across every clip and frame without recomputation. Each
profile carries a reusable `CharacterRetargetConfig` (`ContactIk`, `UseSoma77Expansion`,
`ApplyRootMotion`, `RestReferenceOverride`) and a lightweight named clip registry (the seam for an
external game-side Animation Library — asset cataloging and streaming stay outside this package):

```csharp
using VrmSomaRetarget.Retarget;
using VrmSomaRetarget.Unity;
using VrmSomaRetarget.Unity.UniVrm; // optional when com.vrmc.vrm is installed

var config = new CharacterRetargetConfig
{
    ContactIk = new ContactIkOptions { Enable = false, FloorClamp = true },
    UseSoma77Expansion = true,
    ApplyRootMotion = true,
};

// Build once per character (caches canonical rest pose, hip height, and Unity bone transforms):
var profile = UnityCharacterProfile.FromVrmFileAndAnimator("hero", vrmPath, animator, config);
// Or with UniVRM 1.0:
// var profile = UniVrmRetargetBridge.CreateCharacterProfile("hero", vrm10Instance, skeleton, config);

// Register clips from your Animation Library onto the profile's seam:
profile.RegisterClip("walk", walkSomaClip);
profile.RegisterClip("idle", idleSomaClip);

// Play and crossfade by clip ID with zero per-frame allocations:
var player = avatarGameObject.AddComponent<SomaClipPlayerBehaviour>();
player.BindProfile(profile);
player.PlayRegisteredClip("walk");
player.CrossfadeToRegisteredClip("idle", durationSeconds: 0.30f);
```

## Runtime Diagnostics

Attach a `RuntimeDiagnosticsCollector` (or `UnityDiagnosticsSink.CreateUnityLogCollector()`) to
`UnityCharacterProfile` and `SomaClipPlayerBehaviour` to observe runtime issues using the
library's own `Diagnostic` / `DiagnosticSeverity` / `DiagnosticCodes` vocabulary with **zero heap
allocations on healthy frames**:

- **Missing bone (`RUNTIME_MISSING_BONE`):** Reported once per missing humanoid bone when binding
  a Unity rig (`Error` for required bones, `Warning` for optional bones).
- **Invalid pose (`RUNTIME_INVALID_POSE`):** Non-finite or zero-length quaternions / root
  translations are rejected (`Error`) before mutating `RuntimePoseBuffer` or Unity transforms.
- **Retargeting warning:** Clip transfer warnings (such as `SOMA_TPOSE_CONVENTION_SUSPECTED` or
  `SOMA_DEGENERATE_6D`) are forwarded automatically on clip registration and playback.
- **Contact failure (`RUNTIME_CONTACT_FAILURE`):** Planted feet violating `ContactTolerances`
  (default penetration `< -0.03 m` or elevation `> 0.02 m`) or soles penetrating the floor are
  reported as `Warning` per sample.

```csharp
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Unity;

// Route Warning+ diagnostics to Unity's Debug console and keep an inspectable list:
var diagnostics = UnityDiagnosticsSink.CreateUnityLogCollector(DiagnosticSeverity.Warning);

var profile = UnityCharacterProfile.FromVrmFileAndAnimator(
    "hero", vrmPath, animator, config, diagnostics: diagnostics);
profile.RegisterClip("walk", walkSomaClip);

var player = avatarGameObject.AddComponent<SomaClipPlayerBehaviour>();
player.Diagnostics = diagnostics;
player.BindProfile(profile);
player.PlayRegisteredClip("walk");

// Inspect or clear per-sample diagnostics without resetting bind-time missing-bone deduplication:
foreach (var d in diagnostics.Diagnostics)
    Debug.Log(d.ToString());
diagnostics.Clear();
```

## Hand Contact IK (Live Runtime & Clip Transfer)

Convert Unity world-space table, armrest, or prop grasp points into canonical
`HandContactTarget`s with `UnityCoordinateBridge.ToCanonicalHandTarget` and apply them directly to
a live `RuntimePoseBuffer` via `HandContactSolver.SolveBuffer` (zero allocations on reachable
frames; out-of-reach targets clamp cleanly and emit `RETARGET_HAND_CONTACT_OUT_OF_REACH`):

```csharp
var targets = new[]
{
    UnityCoordinateBridge.ToCanonicalHandTarget(
        HumanoidJoint.LeftHand,
        leftHoldTransform.position,
        unitySurfaceNormal: Vector3.up,
        rootReference: avatarRoot),
    UnityCoordinateBridge.ToCanonicalHandTarget(
        HumanoidJoint.RightHand,
        rightHoldTransform.position,
        unitySurfaceNormal: Vector3.up,
        rootReference: avatarRoot),
};

HandContactSolver.SolveBuffer(buffer, targets, HandContactOptions.Default, diagnostics);
boneBinding.Apply(buffer, avatarRoot, diagnostics);

// Or enforce a fixed inter-hand grasp span (symmetric or biased residual distribution):
var carry = UnityCoordinateBridge.ToCanonicalTwoHandConstraint(
    spanMetres: 0.34f,
    leftUnityPosition: leftHoldTransform.position,
    rightUnityPosition: rightHoldTransform.position,
    leftDistributionBias: 0.5f,
    rootReference: avatarRoot);
HandContactSolver.SolveTwoHandBuffer(buffer, carry, HandContactOptions.Default, diagnostics);
boneBinding.Apply(buffer, avatarRoot, diagnostics);
```

## Unity Humanoid Adapter (`Animator` & `HumanBodyBones` Source / Target)

`UnityHumanoidAdapter` and `UnityHumanoidRig` are the Unity-side counterpart to `VrmAdapter` and
`MixamoAdapter`, living in `VrmSomaRetarget.Unity.Runtime` so the core `VrmSomaRetarget.dll`
stays completely engine-agnostic:

- **Single shared bone map (no duplication):** Reuses `HumanoidBoneMap` for all 55 Unity
  `HumanBodyBones` entries (excluding `LastBone`), including the VRM 1.0 thumb-chain mapping
  (`HumanBodyBones.LeftThumbProximal` ↔ `HumanoidJoint.LeftThumbMetacarpal` ↔ `"leftThumbMetacarpal"`),
  and chains directly to `HumanoidMapping` for `TryToVrmBoneName` / `TryFromVrmBoneName`.
- **Cached per-character canonical skeleton & rest pose:** `UnityHumanoidAdapter.FromAnimator`
  (or `FromBones` / `FromResolver` for non-`Animator` `HumanBodyBones` rigs) inspects the rest
  transforms once, folds any intervening non-humanoid `Transform` nodes, converts Unity
  left-handed space to canonical glTF right-handed space via `UnityCoordinateBridge`, optionally
  normalizes non-T-pose limbs (`> 10 deg`), and caches both the canonical `Skeleton` and
  `CachedRestPose`.
- **Bidirectional read, apply, and cross-rig retarget:** Read live Unity transforms into a
  canonical `Pose` (`ReadPose`) or `RuntimePoseBuffer` (`ReadPoseInto`), apply canonical poses or
  buffers back onto the rig (`ApplyPose` / `ApplyBuffer`, respecting rotated `RootTransform`s and
  rejecting invalid poses via `RUNTIME_INVALID_POSE`), transfer live poses onto any VRM, SOMA, or
  Unity Humanoid target (`RetargetPose` / `RetargetToRig`), or play `SomaClip`s directly through
  `UnityCharacterProfile.FromUnityHumanoid` / `FromUnityAnimator` and `SomaClipPlayerBehaviour`
  without needing a `.vrm` or `.vrma` file on disk.

```csharp
using UnityEngine;
using VrmSomaRetarget.Unity;
using VrmSomaRetarget.Vrm;

// 1. Bind a Unity Humanoid Animator once (caches canonical Skeleton, rest pose, and transforms):
var sourceRig = UnityHumanoidAdapter.FromAnimator(sourceAnimator);
var targetRig = UnityHumanoidAdapter.FromAnimator(targetAnimator);

// 2. Read a live Unity Humanoid pose and transfer it onto another Unity Humanoid or VRM skeleton:
var canonicalPose = sourceRig.ReadPose(includeJointPositions: true);
UnityHumanoidAdapter.RetargetToRig(sourceRig, targetRig);

var vrmTarget = VrmAdapter.ReadFile(vrmPath).Skeleton;
var vrmTransfer = UnityHumanoidAdapter.RetargetPose(sourceRig, vrmTarget);

// 3. Or play a SomaClip directly on a Unity Humanoid rig (no .vrm or .vrma file needed):
var profile = UnityCharacterProfile.FromUnityHumanoid(targetRig);
profile.RegisterClip("walk", walkSomaClip);
var player = targetAnimator.gameObject.AddComponent<SomaClipPlayerBehaviour>();
player.BindProfile(profile);
player.PlayRegisteredClip("walk");
```

## Unity Job System Integration (Opt-In, Pure C#)

The managed `RuntimeClipPlayer` / `SomaClipPlayerBehaviour` path remains the default. For
multi-character scenes that want off-main-thread pose sampling scheduled through Unity's Job
System, `VrmSomaRetarget.Unity.Runtime` provides an opt-in `UnityJobPoseSampler`:

- **Core Unity APIs only (zero extra UPM dependencies):** Uses only `Unity.Jobs` (`IJob`,
  `IJobParallelFor`, `JobHandle`) and `Unity.Collections.NativeArray<T>` built into
  `UnityEngine.CoreModule`. Requires **no** `com.unity.collections`, **no** `com.unity.burst`,
  and **no** UniVRM package; `src/VrmSomaRetarget` stays completely engine-agnostic.
- **No Burst assumed:** `UnityJobPoseSampler.IsBurstCompiled` returns `false`. Both
  `SamplePoseParallelJob` (`IJobParallelFor`, batches N characters across worker threads) and
  `SampleSinglePoseJob` (`IJob`, single character for custom dependency chains) run as pure C#
  Unity jobs so real workload cost is measured before considering Burst or GPU paths.
- **Parity and lifecycle:** Shortest-arc quaternion slerp, root lerp, forward kinematics, and
  rest-normalized world deltas match sequential `RuntimeClipPlayer.Sample` to `< 1e-3 deg` and
  `< 1e-5 m` (verified in Unity `6000.7.0f1` at `1.58e-15 deg` / `6.66e-8 m` / `0.00 deg`
  Transform diff across 32 characters × 19 joints, 0 `NativeArray` leaks). Always call
  `sampler.Dispose()` (e.g. in `OnDestroy`) to release persistent native buffers.

```csharp
using Unity.Jobs;
using UnityEngine;
using VrmSomaRetarget.Retarget;
using VrmSomaRetarget.Unity;

// 1. Register transferred clip(s) and character slots once:
var sampler = new UnityJobPoseSampler();
var clipId = sampler.RegisterClip(runtimeClipPlayer);
var char0 = sampler.AddCharacter(clipId, initialTime: 0f, loop: true, playbackSpeed: 1f);
var char1 = sampler.AddCharacter(clipId, initialTime: 0.25f, loop: true, playbackSpeed: 1f);

// 2. Each frame, update character times and schedule parallel sampling off the main thread:
sampler.SetCharacterSample(char0, Time.time, loop: true);
sampler.SetCharacterSample(char1, Time.time + 0.25f, loop: true);
JobHandle handle = sampler.Schedule(innerLoopBatchCount: 4);

// ... do other main-thread work ...

handle.Complete();
sampler.Complete();

// 3. Apply sampled world deltas directly to Unity transforms (zero per-frame heap allocations):
sampler.ApplyToBinding(char0, binding0, root0);
sampler.ApplyToBinding(char1, binding1, root1);

// 4. Release persistent NativeArray buffers on teardown:
sampler.Dispose();
```

## Headless Verification

To verify the package compiles, loads `VrmSomaRetarget.dll`, plays a `SomaClip` directly,
crossfades two clips, runs `UnityCharacterProfile`, exercises all four runtime diagnostic cases,
solves two-handed `HandContactSolver` targets, verifies `UnityHumanoidAdapter`, and schedules
`UnityJobPoseSampler` (`IJobParallelFor` + `IJob`, verifying parity with sequential
`RuntimeClipPlayer.Sample` and 0 `NativeArray` leaks) in Unity 6000.7.0f1 without creating any
`.vrma` file:

```bash
Unity -batchmode -nographics -quit \
  -projectPath /path/to/unity-project \
  -executeMethod VrmSomaRetarget.Unity.Editor.VrmSomaRetargetMenu.VerifyPackageLoaded \
  -logFile verify.log

Unity -batchmode -nographics -quit \
  -projectPath /path/to/unity-project \
  -executeMethod VrmSomaRetarget.Unity.Editor.VrmSomaRetargetMenu.VerifyRuntimePlayback \
  -logFile playback.log

Unity -batchmode -nographics -quit \
  -projectPath /path/to/unity-project \
  -executeMethod VrmSomaRetarget.Unity.Editor.VrmSomaRetargetMenu.VerifyCrossfade \
  -logFile crossfade.log

Unity -batchmode -nographics -quit \
  -projectPath /path/to/unity-project \
  -executeMethod VrmSomaRetarget.Unity.Editor.VrmSomaRetargetMenu.VerifyCharacterProfile \
  -logFile profile.log

Unity -batchmode -nographics -quit \
  -projectPath /path/to/unity-project \
  -executeMethod VrmSomaRetarget.Unity.Editor.VrmSomaRetargetMenu.VerifyRuntimeDiagnostics \
  -logFile diagnostics.log

Unity -batchmode -nographics -quit \
  -projectPath /path/to/unity-project \
  -executeMethod VrmSomaRetarget.Unity.Editor.VrmSomaRetargetMenu.VerifyHandContactIk \
  -logFile handik.log

Unity -batchmode -nographics -quit \
  -projectPath /path/to/unity-project \
  -executeMethod VrmSomaRetarget.Unity.Editor.VrmSomaRetargetMenu.VerifyTwoHandConstraint \
  -logFile twohand.log

Unity -batchmode -nographics -quit \
  -projectPath /path/to/unity-project \
  -executeMethod VrmSomaRetarget.Unity.Editor.VrmSomaRetargetMenu.VerifyUnityHumanoidAdapter \
  -logFile unity-humanoid.log

Unity -batchmode -nographics -quit \
  -projectPath /path/to/unity-project \
  -executeMethod VrmSomaRetarget.Unity.Editor.VrmSomaRetargetMenu.VerifyJobSystem \
  -logFile job-system.log
```

A healthy `VerifyCrossfade` run exits `0` and logs `VRM-SOMA-RETARGET CROSSFADE OK:` confirming
start == clip A (`wStart=0.00`), midpoint == weighted blend (`wMid=0.50`), clean completion onto
clip B (`completed=True`), and `vrmaFilesCreated=0`. A healthy `VerifyJobSystem` run exits `0`
and logs `VRM-SOMA-RETARGET JOB SYSTEM OK:` with `burst=False`, parity errors `< 1e-3 deg` /
`< 1e-5 m`, and zero `NativeArray` leak warnings.

## What Is In vs Out

- **In:** Precompiled `VrmSomaRetarget` `netstandard2.1` library + XML docs + `link.xml`,
  `System.Text.Json` BCL plugins, `UnityHumanoidAdapter` / `UnityHumanoidRig`,
  `UnityCoordinateBridge`, `HumanoidBoneMap`, `HumanoidBoneBinding`, `UnityCharacterProfile`,
  `UnityDiagnosticsSink`, `SomaClipPlayerBehaviour`, `UnityJobPoseSampler` (`IJobParallelFor` /
  `IJob`, pure C#), `VrmSomaRetargetRuntimeInfo`, optional `UniVrmRetargetBridge`, and Editor
  info/smoke tooling.
- **Out (kept outside the UPM package):** VRM avatar fixtures (`fixtures/`), producer `.npz`
  slices, demo media, ONNX models, paid Obi Cloth 7.2 assets, and the visual-check harness
  (`tools/unity-visual-check/`).

## Licence

Apache-2.0 (`LICENSE.md`). Bundled Microsoft .NET BCL plugin assemblies in `Runtime/Plugins/` are
MIT-licensed — see [`com.sangingeum.vrm-soma-retarget/Third Party Notices.md`](com.sangingeum.vrm-soma-retarget/Third%20Party%20Notices.md)
and [`docs/LICENSES.md`](../docs/LICENSES.md).
