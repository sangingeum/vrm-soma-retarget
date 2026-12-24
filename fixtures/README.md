# Fixtures

Two CC0 VRM 1.0 characters of different proportions, used by the round-trip and retarget
tests, plus the SOMA side of every test (the 30-joint rest pose carried as data in
`SomaAdapter`).

| File | What it is | Licence | Role | SHA-256 |
| --- | --- | --- | --- | --- |
| `humanis-default.vrm` | VRM 1.0, 54 humanoid bones, 1.70343 m, T-pose, faces +Z | CC0 1.0 | VRM A (the tall rig) | `b02cbfbff2b77f06817aa37a7ce30bdf0eb6750122fec0899fd5162d4d73ba42` |
| `humanis-wick.vrm` | VRM 1.0, 21 humanoid bones, 1.420 m, short-legged, large-headed | CC0 1.0 | VRM B (the different proportion) | `2b78c99c4593166acd5118e75f9a8e7730812498ed3458dbeb141bfddedcff59` |

Each fixture has its own provenance record and the verbatim CC0 1.0 legal code next to it:

- `humanis-default/PROVENANCE.md`, `humanis-default/LICENSE.txt`
- `humanis-wick/PROVENANCE.md`, `humanis-wick/LICENSE.txt`

Both files are shipped unmodified from the provenance records above; `sha256sum fixtures/*.vrm`
reproduces the hashes in the table. The tests copy `fixtures/*.vrm` to their output directory
and read them from disk, so `dotnet test` needs no network access.

The SOMA side needs no file: the SOMA 30-joint rest pose (SOMA-X `t_pose_world__v0.2.0` world
orientations with the 30-joint BVH offsets) is carried as data in `SomaAdapter`, and the
synthetic SOMA poses used by the tests are authored in code.

## A third character

The first two fixtures differ in height and limb proportion (1.70 m vs 1.42 m). A third that
differs in *shape* — long-limbed, child-proportioned, heavy — is still wanted; see
`docs/DESIGN.md` section 7 (open question 2) and the test-character issue template. A
contributed character needs a provenance record, a licence that allows redistribution (CC0,
CC-BY or your own) and the hashes of the shipped file.
