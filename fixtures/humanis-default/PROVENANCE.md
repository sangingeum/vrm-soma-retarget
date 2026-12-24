# Provenance — humanis-default.vrm

- **File:** `humanis-default.vrm` (VRM 1.0, glTF 2.0 binary)
- **Size:** 9,585,840 bytes
- **SHA-256:** `b02cbfbff2b77f06817aa37a7ce30bdf0eb6750122fec0899fd5162d4d73ba42`
- **Licence:** CC0 1.0 Universal — see [`LICENSE.txt`](LICENSE.txt)
- **Rig:** 54 humanoid bones (25 body bones, both eyes, all 30 finger bones, toes; no jaw), 1.70343 m, T-pose, faces +Z

## Origin

Derived from **β Ver AvatarSample_2** (also distributed as **Vivi**), a VRoid Project sample
model by pixiv Inc.

- Model page: <https://hub.vroid.com/en/characters/945152946522067123/models/1622417912888236740>
- Licence statement: <https://vroid.pixiv.help/hc/en-us/articles/360014900273-%CE%B2-Ver-AvatarSample-2>
  — the model is CC0: "The CC license for this model is CC0. This model can be edited and used
  freely. Copyright is waived, and there is no particular limit when using them."

The source export is a VRM 0.0 file. This file was prepared from it for the test suite:

1. scaled uniformly to 1.70 m;
2. converted from VRM 0.x to VRM 1.0 (including the 180-degree yaw the 1.0 format requires,
   so the exported model faces +Z: its toes sit forward of its ankles);
3. its three 2048x2048 character textures downscaled to 1024x1024 and the thumbnail dropped;
4. the hair mesh widened where it cut through the head skin.

The result is VRM 1.0 with 54 humanoid bones, 16 MToon materials and 25,820 triangles. The
exported file's own VRM metadata records `otherLicenseUrl: https://creativecommons.org/publicdomain/zero/1.0/`.

**Redistribution.** The source model is dedicated to the public domain under CC0 1.0; this
derived model is redistributed under the same CC0 1.0 dedication.
