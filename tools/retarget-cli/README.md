# Retarget command-line tool

`retarget` reads a SOMA motion file, retargets every frame onto a VRM avatar, writes a VRM
Animation 1.0 (`.vrma`) clip and a JSON report. The library path it drives is
`VrmAdapter` -> a source `SomaClip` -> `TransferClip` -> `VrmaExporter`, with a `VrmaReader`
read-back check before the file is written.

```sh
retarget <motion> --avatar a.vrm --out a.vrma --report r.json
         [--rest-reference producer|somax] [--convention absolute|tpose] [--soma77]
```

From the repository root:

```sh
dotnet run --project tools/retarget-cli -c Release -- fixtures/producers/kimodo-somaskel77.npz \
  --avatar fixtures/humanis-default/humanis-default.vrm \
  --out artifacts/kimodo.vrma --report artifacts/kimodo.report.json
```

The built binary is `tools/retarget-cli/bin/Release/net10.0/retarget` (`AssemblyName` is
`retarget`).

## Motion formats

Detected from the extension, and from the arrays of an NPZ archive:

| File | Format | Notes |
| --- | --- | --- |
| `.npz` with `pred_global_motions` and `pred_num_tokens` | MotionBricks tensor | 366-value rows, 3-frame boundary trim per end, absolute rotations, 30 Hz |
| `.npz` with `global_rot_mats` | Kimodo `somaskel77` export | T-pose-relative rotations, `foot_contacts` labels, 30 Hz |
| `.json` | keyframe JSON clip | The `tools/visual-clip-generator` format (`VrmSomaRetarget.Clips.SourceClip`) |

An unknown extension or an NPZ that carries neither producer array is an error naming what was
expected and, for an NPZ, the arrays present.

## Options

| Option | Meaning |
| --- | --- |
| `--avatar <path>` | A VRM 1.0 or VRM 0.x avatar |
| `--out <path>` | The `.vrma` file to write (parent directories are created) |
| `--report <path>` | The JSON report to write |
| `--rest-reference producer\|somax` | The SOMA rest reference of the source data: `producer` (default, the producer standard T-pose) or `somax` (SOMA-X v0.2.0). For the MotionBricks tensor the decoder uses it for forward kinematics; for the other formats the clip is re-tagged with it. |
| `--convention absolute\|tpose` | How the source rotations are interpreted: `absolute` (the default for a MotionBricks tensor and a keyframe clip) or `tpose` (T-pose-relative deltas, the default for a Kimodo NPZ). The flag overrides the format default; the report records which applied. |
| `--soma77` | Transfer through the 77-joint SOMA skeleton (`Soma77Adapter`): expands SOMA-30 inputs with Kimodo's `relaxed_hands_rest_pose.npy` template or uses the native 77-joint pose of a 77-joint Kimodo NPZ (`KimodoNpzResult.Clip77`) to drive all 30 VRM finger bones directly. Off by default. |
| `-h`, `--help` | Print the usage and exit 0 |

## Report

The JSON report (`kind: "vrm-soma-retarget-report"`) carries:

- `status` (`ok` or `error`) and `exitCode`.
- `source`: path, format, name, format `details` (MotionBricks raw/trimmed frames and token count;
  Kimodo source/mapped joint counts; keyframe counts) and decoder `diagnostics`.
- `options`: the `convention` and `restReference` used and whether each came from the
  `format-default` or a `flag`.
- `clip`: name, frames, fps, duration, rotation convention, rest reference, contact labels,
  phase and capture counts.
- `avatar`: VRM version, meta name, skeleton name, joint count, mesh height, skeleton height, hip
  height and adapter diagnostics.
- `rootScale` and `diagnostics`: the target-to-source hip-height ratio and the per-clip
  deduplicated transfer diagnostics (one entry per code and joint, with the first frame and the
  occurrence count).
- `metrics`: `SourceRelativeMetrics.Evaluate` on the source and target poses, with the source
  contact labels when present: segment direction error per limb segment and overall, worst
  segment and frame, planted-foot height error and drift, lowest sole gap, body-relative hand
  position, and `passes` against the default 6 degree segment-direction bar.
- `output`: the written path, byte count, frame count and read-back check (`valid`, `samples`,
  `maxPositionErrorMetres`, diagnostics).

Exit code 0 on success; 1 on an argument error, a missing or unreadable input, or any error
diagnostic. Runtime failures still write the report; no `.vrma` is written on a failure.

## Tests

The CLI is covered in `tests/VrmSomaRetarget.Tests/RetargetCliArgumentTests.cs` (argument parsing,
missing files, unknown formats, error reports) and `RetargetCliEndToEndTests.cs` (Kimodo NPZ,
MotionBricks tensor and keyframe JSON runs through `Program.Run` in-process, with the `.vrma`
read back through `VrmaReader` and the report parsed).
