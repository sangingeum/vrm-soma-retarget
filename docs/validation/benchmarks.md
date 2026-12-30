# Multi-Character Scaling Benchmark (1–500 Characters)

> **Measurement record, not a CI pass/fail timing bar.** Numbers below were captured
> by [`tools/benchmarks/`](../../tools/benchmarks/README.md) on a shared VM host and
> reflect real VM CPU scheduling variance. CI does not run or gate on these timings.

## 1. Measurement Context

| Property | Value |
| --- | --- |
| Date (UTC) | `2026-12-30` |
| OS / Architecture | `Ubuntu 24.04.5 LTS` (`X64`) |
| Runtime / Configuration | `.NET 10.0.16` (`Release`) |
| Logical CPUs | `12` |
| Portable SIMD | `Vector.IsHardwareAccelerated=True`, `Vector<float>.Count=8` |
| Workload clip | `soma_walk_demo` (`91` frames @ `30` fps, committed `tools/visual-clip-generator/source-clip-demo.json`) |
| Character pool | All `7` committed VRM fixtures cycled across `N` `CharacterRetargetProfile` instances (mean `48.86` joints/character) |
| Real-time update horizon | `60` animation update ticks per scenario (`RuntimeClipPlayer.Sample` → reusable `RuntimePoseBuffer`) |

## 2. Batch Clip Retargeting (`BatchRetargeter.Transfer`, 91-Frame Clip)

| Characters (`N`) | Seq total (ms) | Par total (ms) | Par time / frame (ms) | Par / char-frame (µs) | Alloc / frame (KB) | Rest cache hit | Source decode reuse | Par CPU util |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 1.10 | 1.10 | 0.012 | 12.09 | 6.4 | 100.0% | 0.00% (91 decoded) | 8.3% |
| 10 | 8.17 | 2.38 | 0.026 | 2.62 | 34.8 | 100.0% | 90.00% (91 decoded) | 45.4% |
| 50 | 41.81 | 11.51 | 0.126 | 2.53 | 166.8 | 100.0% | 98.00% (91 decoded) | 45.3% |
| 100 | 70.79 | 18.33 | 0.202 | 2.02 | 329.1 | 100.0% | 99.00% (91 decoded) | 50.2% |
| 500 | 300.67 | 65.50 | 0.720 | 1.44 | 1606.8 | 100.0% | 99.80% (91 decoded) | 44.7% |

## 3. Real-Time Animation Update Latency & Memory (`RuntimeClipPlayer.Sample` → `RuntimePoseBuffer`)

| Characters (`N`) | Seq mean / P95 / max (ms) | Seq µs / char | Seq alloc / frame (B) | Par mean / P95 / max (ms) | Par CPU util | Par alloc / frame (B) | Managed heap peak (MB) | OS RSS / Peak (MB) |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 0.005 / 0.007 / 0.012 | 5.11 | 0 | 0.004 / 0.004 / 0.005 | 8.4% | 33 | 4.03 | 172.6 / 172.6 |
| 10 | 0.042 / 0.045 / 0.145 | 4.23 | 0 | 0.025 / 0.028 / 0.247 | 66.5% | 3176 | 11.28 | 144.3 / 174.0 |
| 50 | 0.142 / 0.148 / 0.164 | 2.84 | 0 | 0.044 / 0.055 / 0.129 | 93.8% | 3811 | 18.23 | 137.4 / 174.0 |
| 100 | 0.281 / 0.291 / 0.316 | 2.81 | 0 | 0.059 / 0.070 / 0.127 | 96.6% | 3851 | 32.39 | 123.4 / 174.0 |
| 500 | 1.258 / 1.198 / 7.842 | 2.52 | 0 | 0.824 / 0.989 / 2.607 | 48.3% | 3148 | 72.92 | 147.1 / 174.0 |

## 4. Notes & Takeaways

- **Zero-allocation real-time playback:** Sequential `RuntimeClipPlayer.Sample` across all `N` characters allocates `0` bytes/frame up to `500` characters (`GC.GetAllocatedBytesForCurrentThread()`; the small allocation in the parallel update row comes solely from `Parallel.For`'s per-call closure/partitioner dispatch, not from `RuntimePoseBuffer`).
- **Memory scaling:** `OS Peak RSS` reflects the one-time `.vrm` GLB fixture load buffers at startup (including textures/meshes before GC reclamation), while `Managed heap peak` tracks live retargeted clips, `RuntimeClipPlayer`s, and `RuntimePoseBuffer`s (`~4 MB` at `N=1` scaling linearly to `~72 MB` at `N=500`, fitting comfortably within a `1 GiB` memory limit).
- **Rest-pose cache & source-decode sharing:** Every `CharacterRetargetProfile` reuses its precomputed rest pose (`100.0%` hit rate), and `BatchRetargeter` decodes the 91-frame SOMA clip once per batch regardless of `N` (`99.80%` decode reuse at `N=500`).
- **Frame-budget headroom:** Even single-threaded sequential sampling for `500` full-body + finger VRM avatars stays far below both a 60 Hz (`16.67 ms`) and 30 Hz (`33.33 ms`) frame budget, and `Parallel.For` reduces 500-character tick latency into the sub-millisecond range without GPU retargeting.
- **How to reproduce:**
  ```bash
  dotnet run -c Release --project tools/benchmarks/Benchmarks.csproj -- --json artifacts/benchmarks.json --markdown artifacts/benchmarks.md
  ```
