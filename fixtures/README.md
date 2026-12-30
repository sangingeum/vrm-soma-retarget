# Fixtures

Seven VRM characters of different proportions and both VRM versions: two home-made CC0 models
(the project's own) and five public files (two VRM 1.0 specification samples and three CC0 VRoid
Studio beta samples), plus the SOMA side of every test (the 30-joint rest pose carried as data in
`SomaAdapter`). Every file is pinned by its source URL and its SHA-256; the files are shipped
unmodified.

| File | Set | Format | Skeleton (measured) | Height | Role | Licence | SHA-256 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| `humanis-default/humanis-default.vrm` | home-made | VRM 1.0 | 54 humanoid bones: no jaw; upperChest, eyes, neck, shoulders, toes, all 30 fingers | 1.70343 m | VRM A (home-made pair) | CC0 1.0 | `b02cbfbff2b77f06817aa37a7ce30bdf0eb6750122fec0899fd5162d4d73ba42` |
| `humanis-wick/humanis-wick.vrm` | home-made | VRM 1.0 | 21 humanoid bones: no upperChest, eyes, jaw or fingers; neck, shoulders, toes present | 1.42 m | VRM B (home-made sparse short rig) | CC0 1.0 | `186296d3bdcfbdf1a0aea374ab5b90d9e0a16fdff9e389719dc03bfc5ef56be0` |
| `VRM1_Constraint_Twist_Sample/VRM1_Constraint_Twist_Sample.vrm` | public | VRM 1.0 | 54 humanoid bones: no jaw; upperChest, eyes, neck, shoulders, toes, all 30 fingers | 1.61542 m | public VRM 1.0, complete mapped set | VRM Public License 1.0, (c) 2022 pixiv Inc. | `12c2b97e95e700783a6a550dc0eee2d7880aeedccef9ae67bc4c5a2f0f2631a2` |
| `Seed-san/Seed-san.vrm` | public | VRM 1.0 | 51 humanoid bones: no upperChest, no eyes, no jaw; neck, shoulders, toes, all 30 fingers | 1.58014 m | public VRM 1.0, sparse optional bones | VRM Public License 1.0, credit VirtualCast, Inc. | `624d0d554bc205bbdc33e22a68a2c3c20edebb3e573011ead8878a65e5329b23` |
| `Sendagaya_Shibu/Sendagaya_Shibu.vrm` | public | VRM 0.x | 54 humanoid bones: no jaw; upperChest, eyes, neck, shoulders, toes, all 30 fingers | 1.61596 m | public VRM 0.x reader fixture | CC0 1.0 | `b7bcad5e5890abc4d7c65f9afc31da2445db03197d44f1ec10447f9db5abeaff` |
| `Sakurada_Fumiriya/Sakurada_Fumiriya.vrm` | public | VRM 0.x | 54 humanoid bones: no jaw; upperChest, eyes, neck, shoulders, toes, all 30 fingers | 1.9214 m | public VRM 0.x, the tall rig (proportion stress against Seed-san) | CC0 1.0 | `d8fb05f33e377df028cb6b9d58c441ce68326c41fa23f6c735d40c65ae3dc710` |
| `Sendagaya_Shino/Sendagaya_Shino.vrm` | public | VRM 0.x | 54 humanoid bones: no jaw; upperChest, eyes, neck, shoulders, toes, all 30 fingers | 1.64522 m | public VRM 0.x sample | CC0 1.0 | `1e177c1a7b14f783a9c48395831db8616260d3bddd4154cb2784b779adca49b5` |

## Provenance and licences

Every fixture lives in its own folder with its VRM file, measured profile, provenance record and
licence statement:

- `humanis-default/PROVENANCE.md`, `humanis-default/LICENCE.md`
- `humanis-wick/PROVENANCE.md`, `humanis-wick/LICENCE.md`
- `VRM1_Constraint_Twist_Sample/PROVENANCE.md`, `VRM1_Constraint_Twist_Sample/LICENCE.md`
- `Seed-san/PROVENANCE.md`, `Seed-san/LICENCE.md`
- `Sendagaya_Shibu/PROVENANCE.md`, `Sendagaya_Shibu/LICENCE.md`
- `Sakurada_Fumiriya/PROVENANCE.md`, `Sakurada_Fumiriya/LICENCE.md`
- `Sendagaya_Shino/PROVENANCE.md`, `Sendagaya_Shino/LICENCE.md`

The two **home-made** files are the project's own models, dedicated to the public domain under
CC0 1.0: `humanis-default.vrm` is derived from the CC0 VRoid sample β Ver AvatarSample_2 (see
its provenance for the edits); `humanis-wick.vrm` is an original low-poly character authored
from code, deliberately short-legged and large-headed.

The two **public VRM 1.0** files are the official samples of the VRM specification repository
(`vrm-c/vrm-specification`, pinned commit `94e82dd346fa6cf0337c4421728640e5252dd38e`) and are
redistributed under the **VRM Public License 1.0** (<https://vrm.dev/licenses/1.0/>). Required
credit lines:

- Seed-san: "Seed-san by VirtualCast, Inc. — https://vrm.dev/licenses/1.0/"
- VRM1_Constraint_Twist_Sample: "VRM1_Constraint_Twist_Sample (c) 2022 pixiv Inc. — https://vrm.dev/licenses/1.0/"

The three **public VRM 0.x** files are VRoid Studio beta sample avatars, donated to the public
domain under **CC0 1.0** (<https://creativecommons.org/publicdomain/zero/1.0/>); the mirror pin is
`madjin/vrm-samples`, commit `e16eb187100149a315ad92c3c9968f1d5baa6c7d`. The verbatim CC0 1.0
legal code is in [`CC0-1.0.txt`](CC0-1.0.txt).

`sha256sum fixtures/*/*.vrm` reproduces the hashes in the table. The tests copy `fixtures/*/*.vrm`
and `fixtures/*/*.profile.json` to their output directory (as `fixtures/<name>/<file>`) and read
them from disk, so `dotnet test` needs no network access.

## Fixture profiles

Every fixture has a measured profile next to it, `fixtures/<name>/<name>.profile.json`, generated from
the actual file by the test project (never hand-edited):

| File | vrmVersion | boneCount | height (m) | armSpan (m) | legLength (m) | headToBodyRatio | springBone | blendShapes |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| `humanis-default/humanis-default.profile.json` | 1.0 | 54 | 1.70343 | 1.10252 | 0.7602 | 0.15838 | true | true |
| `humanis-wick/humanis-wick.profile.json` | 1.0 | 21 | 1.42 | 1.08 | 0.505 | 0.21127 | false | true |
| `VRM1_Constraint_Twist_Sample/VRM1_Constraint_Twist_Sample.profile.json` | 1.0 | 54 | 1.61542 | 1.08619 | 0.76833 | 0.14185 | true | true |
| `Seed-san/Seed-san.profile.json` | 1.0 | 51 | 1.58014 | 1.23271 | 0.73026 | 0.15692 | true | true |
| `Sendagaya_Shibu/Sendagaya_Shibu.profile.json` | 0.x | 54 | 1.61596 | 1.08252 | 0.76794 | 0.14123 | true | true |
| `Sakurada_Fumiriya/Sakurada_Fumiriya.profile.json` | 0.x | 54 | 1.9214 | 1.23081 | 0.98383 | 0.12353 | true | true |
| `Sendagaya_Shino/Sendagaya_Shino.profile.json` | 0.x | 54 | 1.64522 | 1.08252 | 0.79164 | 0.13895 | true | true |

Definitions (all measured from the file through the canonical skeleton):

- `skeleton.boneCount`: number of humanoid bones the adapter builds.
- `skeleton.hasUpperChest`, `hasToes`, `hasFingerBones`: `upperChest` present; both `leftToes`
  and `rightToes` present; the left index proximal bone present (stands for the finger chains).
- `proportions.height`: mesh height, the union of the `POSITION` accessor min/max Y of every
  mesh primitive (`VrmModel.Height`).
- `proportions.armSpan`: rest distance between the `leftHand` and `rightHand` joints (the T-pose
  span, metres).
- `proportions.legLength`: rest distance from the `leftUpperLeg` joint to the `leftFoot` joint
  (metres).
- `proportions.headToBodyRatio`: `(mesh top Y − head joint rest Y) / height`.
- `features.springBone`: VRM 1.0 `VRMC_springBone.springs` (or VRM 0.x
  `VRM.secondaryAnimation.boneGroups`) is present and non-empty.
- `features.blendShapes`: VRM 1.0 `VRMC_vrm.expressions` has a non-empty preset or custom group
  (or VRM 0.x `VRM.blendShapeMaster.blendShapeGroups` is non-empty).

Regenerate and verify:

```bash
VRM_WRITE_PROFILES=1 dotnet test --filter GenerateFixtureProfiles_WhenRequested
dotnet test --filter Profiles_Match_TheCommittedFiles
```

The first command rewrites all profile files from the VRM binaries; the second is part of
the normal test suite and fails if a profile and its fixture disagree.

## SOMA side

The SOMA side needs no file: both SOMA 30-joint rest references are carried as data in
`SomaAdapter` (MATH-EVIDENCE Appendix A): the default is the producer standard T-pose (Kimodo
`somaskel77_standard_tpose.bvh` and `standard_t_pose_global_offsets_rots.p`, Apache-2.0, commit
`e1c219c`: hips 1.00000 m, shin tilt −4.72°, thigh −1.065°), and SOMA-X `t_pose_world__v0.2.0`
with the SOMA-X 30-joint offsets is selectable (`SomaRestReference.SomaXv020`: hips 1.01282 m,
vertical shins). The rotation convention is explicit too (`SomaRotationConvention.Absolute`
default, or `.TposeRelative` for Kimodo NPZ `global_rot_mats`). The synthetic SOMA poses used by
the tests are authored in code.

## Motion producer fixtures

`fixtures/producers/` holds four small derived files or unmodified skeleton assets from public SOMA
motion producers: one real MotionBricks `pred_global_motions` slice (56 rows × 366 values, no model
weights), 32 frames of a real Kimodo 77-joint NPZ, Kimodo's standard T-pose BVH (verbatim), and
Kimodo's relaxed-hands local rotation template (`kimodo-somaskel77-relaxed-hands-rest-pose.npy`,
verbatim). Each row of [`fixtures/producers/README.md`](producers/README.md) gives its source URL,
commit, SHA-256 and licence; the consolidated licence audit is in
[`docs/LICENSES.md`](../docs/LICENSES.md), and the decoder and measured results are in
[`docs/validation/producers.md`](../docs/validation/producers.md). The tests copy them to
`fixtures/producers/` in the output directory.

## More characters

The set covers VRM 1.0 and VRM 0.x, the home-made and the public fixtures, 1.42 m to 1.92 m,
and both the complete and sparse optional-bone sets. A public character of a genuinely
different shape (long-limbed, child-proportioned, heavy) is still welcome as a contribution; see
`docs/DESIGN.md` §5.4 (fixtures and the test matrix) and the test-character issue template
(`.github/ISSUE_TEMPLATE/test_character.md`). A
contributed character needs a provenance record, a licence that allows redistribution (CC0,
CC-BY or your own), the hashes of the shipped file and a generated profile.
