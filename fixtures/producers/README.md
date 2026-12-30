# Motion producer fixtures

Four files derived from public SOMA motion producers, used by the producer and expansion tests
(`MotionBricksDecoderTests`, `KimodoNpzReaderTests`, `Soma77ExpansionTests`). They are small
derived slices or unmodified skeleton assets: the repository ships no model weights and no full
motion sample. `docs/validation/producers.md` carries the full provenance, the licences and the
measured results; `docs/validation/producer_fixtures.py` rebuilds the two `.npz` files from their
pinned sources.

| File | What it is | Source | Licence | SHA-256 |
| --- | --- | --- | --- | --- |
| `motionbricks-pred-global-motions.npz` | 77,135 bytes: the used rows of one real MotionBricks SOMA ONNX inference — `pred_global_motions` `(56, 366)` float32 (14 tokens) and `pred_num_tokens` `14` int32 | NVlabs/motionbricks commit `54fc563` (tag `v0.2.0`), `motionbricks/assets/onnx/soma/mmm_v6_soma_fp32.onnx` (SHA-256 `856419dc72aeb14e591eebf4dd0ea05734a2506ddb00bcd39dd6dac2ad60f4fb`), run on the request of `docs/validation/motionbricks_input.json`; the output rows of that run, nothing else | NVIDIA Open Model Agreement (the model); the slice is a derived output of that model, committed only as a test tensor | `a3cfe54cf63b22dc4e38c73d77c7611bea9b6cb533ffd702747a927e178097f0` |
| `kimodo-somaskel77.npz` | 175,304 bytes: frames 30..61 (32 frames) of a real Kimodo-generated SOMA export — `posed_joints` `(32, 77, 3)`, `global_rot_mats` `(32, 77, 3, 3)`, `local_rot_mats` `(32, 77, 3, 3)` float32 and `foot_contacts` `(32, 4)` bool | NVlabs/ProtoMotions commit `546d5cdea827bc06d30b3fce8be7b0f101ef20f4`, `data/soma-kimodo-generated/output.npz` (Git LFS object SHA-256 `6624bec7c961dde541fb6dacec48f8a6672f393f4baa09bda788237efd55b792`, 971,858 bytes) | Apache-2.0 repository (ProtoMotions); the motion is a Kimodo SOMA export (Kimodo code Apache-2.0, model under the NVIDIA Open Model license) | `a88a04b78f56973923dfd633186855a4758f6b56ffea861acc1ee9f73a9d8acd` |
| `kimodo-somaskel77-standard-tpose.bvh` | 15,702 bytes: the 77-joint Kimodo standard T-pose skeleton, unmodified | `kimodo/assets/skeletons/somaskel77/somaskel77_standard_tpose.bvh` (nv-tlabs/kimodo commit `e1c219c`) — the file the `SomaAdapter` and `Soma77Adapter` rest offsets come from | Apache-2.0 (Kimodo) | `3e8cdaf72d2b12a25450ff1af7da261175a830e186c1e07ff094f99ef604d85b` |
| `kimodo-somaskel77-relaxed-hands-rest-pose.npy` | 2,900 bytes: `(77, 3, 3)` float32 T-pose-relative local rotation template (38 finger joints carrying relaxed curls of 1.55°–34.22°, all other 39 joints identity), unmodified | `kimodo/assets/skeletons/somaskel77/relaxed_hands_rest_pose.npy` (nv-tlabs/kimodo commit `e1c219c`) — the relaxed-hands template used by `Soma77Adapter.Expand` | Apache-2.0 (Kimodo; confirmed for all repo files including skeleton assets in nv-tlabs/kimodo#55) | `64a3828e0d1ef1f1de8228c74eba8040c0810d898169f1892d8997a213b2b64c` |

```sh
uv run --with onnxruntime --with numpy python docs/validation/producer_fixtures.py \
    --model path/to/mmm_v6_soma_fp32.onnx \
    --input docs/validation/motionbricks_input.json \
    --kimodo-npz path/to/output.npz \
    --out-dir fixtures/producers
```

`--skip-motionbricks` / `--skip-kimodo` rebuild one file. The script checks the two source
SHA-256 values before slicing and prints the SHA-256 of each written file. The BVH is a
verbatim copy of the Kimodo asset at the pinned commit.

The tests copy these files to `fixtures/producers/` in the test output directory, so
`dotnet test` needs no network access.
