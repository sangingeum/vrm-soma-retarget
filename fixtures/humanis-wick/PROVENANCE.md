# Provenance — humanis-wick.vrm

- **File:** `humanis-wick.vrm` (VRM 1.0, glTF 2.0 binary)
- **Size:** 44,808 bytes
- **SHA-256:** `2b78c99c4593166acd5118e75f9a8e7730812498ed3458dbeb141bfddedcff59`
- **Licence:** CC0 1.0 Universal — see [`LICENSE.txt`](LICENSE.txt)
- **Rig:** 21 humanoid bones, 1.42 m, T-pose, faces +Z

## Origin

An original low-poly character authored from code: 21 armature bones over 22 axis-aligned
boxes. No third-party model, mesh, texture, rig, font or motion data is used, and no
external asset was acquired.

It is deliberately short-legged and large-headed so that it tests a second proportion
against `humanis-default.vrm`:

| dimension | humanis-default | humanis-wick |
| --- | --- | --- |
| height | 1.70343 m | 1.42000 m |
| hips rest height | 0.93466 m | 0.58000 m |
| thigh + shin | 0.76042 m | 0.50500 m |
| upper arm + forearm | 0.44071 m | 0.38000 m |
| humanoid bones | 54 | 21 |

It carries no `upperChest`, no eyes, no jaw and no finger bones (its torso is
hips -> spine -> chest -> neck -> head); shoulders, arms, hands, legs, feet and toes are
present, as is a `neck`. That coverage is what exercises the missing-joint rules: the
`upperChest` fold, the SOMA `Neck2` interpolation, the dropped face bones and the absent
finger end markers.

**Redistribution.** Original work dedicated to the public domain under CC0 1.0.
