# Visual clip generator

Builds the synthetic check clip and the expected data for the Unity visual check
([`tools/unity-visual-check`](../unity-visual-check)).

```sh
dotnet run --project tools/visual-clip-generator -c Release
```

Options: `--clip <path>` (default `source-clip.json` next to this README), `--characters a,b,c`
(default `Seed-san,humanis-default,Sakurada_Fumiriya`), `--fixtures <dir>` (default `fixtures/`),
`--out <dir>` (default `tools/unity-visual-check/Assets/VisualCheckData`).

## What it does

1. Reads `source-clip.json`: a list of keyframes, each a set of rest-normalised rotations on SOMA
   joints (axis-angle in degrees, in the SOMA rest-world frame) plus a root offset in metres.
   The frames between keyframes are interpolated (slerp for rotations, linear for the root offset).
   The pose angles compose down the SOMA hierarchy, so a key that bends a limb also carries an
   ankle key to keep the foot level: `LeftShin` +100° with `LeftFoot` −30° in the knee lift, and
   `LeftShin` / `RightShin` +80° with `LeftFoot` / `RightFoot` −35° in the root steps. Joints not
   named in a keyframe are at rest.
   The clip is 61 frames at 30 fps (2.0 s): rest, left arm raise, head nod, left knee lift, then
   three root advances with a downward root dip.
2. Samples the clip into SOMA poses (`SomaAdapter.Skeleton.PoseFromNormalizedRotations`) and runs
   `RetargetCore.Transfer` onto each character's canonical VRM skeleton read from the fixture
   (`VrmAdapter.ReadFile`).
3. Writes per character:
   - `<character>.vrma` — the retargeted clip through `VrmaExporter.Export` (30 fps).
   - `<character>.expected.json` — the per-frame world position and local rotation of every
     humanoid joint (canonical model space, glTF right-handed, metres), the joint hierarchy
     (`parents`), the rest positions, the clip's phases with the contact joints the source
     keeps planted, and the frames to render.
4. Reads each `.vrma` back with `VrmaReader` and exits non-zero unless its forward kinematics
   reproduces the expected positions to 1e-4 m.

The tool is deterministic: the same `source-clip.json` and fixtures give the same bytes.

## The clip has no foot IK

The arm raise, head nod and knee lift keep the root still, so the feet stay at their rest
position. The root steps translate the root forward and dip it 2 cm; the feet are not
re-planted (there is no IK in the library yet), so in that phase the feet slide, and the dip
pushes the mesh below the ground plane. That is deliberate: it gives the contact and
penetration measurements a non-trivial signal to report.
