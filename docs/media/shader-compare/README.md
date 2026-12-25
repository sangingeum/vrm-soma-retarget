# Demo shader comparison

The same `soma_walk_demo` clip is rendered six times, once per character material variant, so the
same three characters (Seed-san 1.58 m, humanis-default 1.70 m, Sakurada_Fumiriya 1.92 m) can be
compared side by side before the README demo GIF picks a shader. Every variant comes from
`tools/unity-visual-check` (`UnityVisualCheck.Editor.Sequence.Run -vcShader <variant>`) with the
same camera, framing, lighting, resolution (1920 x 1080), MSAA 4x, linear colour space and plain
studio floor (`-vcStripes off`), and its own frame sequence: 3 characters x 91 frames at 30 fps
(3.0 s, frame 90 repeats frame 0 so frames 0-89 loop).

Only the character materials change. Each variant is a conversion of the VRM's own `VRM10/MToon10`
materials applied to the baked-mesh snapshot, so vertices, normals, tangents, UVs, sub-meshes and
skinning are identical across the set; the studio floor keeps its Standard-shader material and the
lights, ambient and shadow settings are identical in every variant (no per-variant exposure or
ambient tweak).

The studio lighting is the second-round balance: a warm key directional light with soft shadows
(strength 0.55, intensity 0.80 - it was 1.25 in the first round), a cool fill light without shadows
(intensity 0.35) and a trilight ambient over a neutral grey backdrop. Lowering the key light brings
the folds of the white clothes back: on the Seed-san white-cloth mask at frame 22 (53 730 px,
white pixels below the head band) the luminance p05-p95 range went from 24.7 to 45.4 and the
clipped (>= 254) pixel share from 80.4 % to 0.0 %. The fill light and the ambient needed no nudge.

## Variants

| Variant | Shader | What was mapped | Files | Trade-off |
| --- | --- | --- | --- | --- |
| `mtoon` (baseline) | `VRM10/MToon10` - the VRM's own materials with the second-round MToon look | no conversion; the look re-tints `_ShadeColor`, turns matcap/rim off and sets the ink outlines (see "The MToon look" below) | `still-mtoon.png`, `demo-walk-mtoon.gif` | the avatars' designed look with readable faces, a tinted shadow side and thin ink outlines; the shading model is still the flattest of the lit variants |
| `liltoon` | lilToon 2.4.1 built-in pipeline shaders: `lilToon`, `Hidden/lilToonCutout`, `Hidden/lilToonTransparent`, and the `*Outline` shader of the same render mode for a solid | `_MainTex`, `_Color`, `_Cutoff`, `_Cull`, `_UseBumpMap` / `_BumpMap` / `_BumpScale`, emission if non-black; lilToon's own shadow on with its default lavender shadow colour (0.82, 0.76, 0.85), border 0.5, blur 0.1, and its outline at the same per-class ink and width | `still-liltoon.png`, `demo-walk-liltoon.gif` | a toon shader designed for the same job: soft lavender shadow, a clean highlight and thin outlines; its shadow multiplies the albedo instead of replacing it, so shadows read lighter than the MToon ones (same mean frame luminance) |
| `unlit` | `UniGLTF/UniUnlit` (from the UniVRM package) | `_MainTex`, `_Color`, `_Cutoff`, alpha mode (opaque / cutout / transparent), double-sidedness | `still-unlit.png`, `demo-walk-unlit.gif` | raw albedo with no shading or self-shadow at all: the brightest and most saturated read, but the character looks pasted on the floor |
| `standard` | Unity built-in Standard (PBR), smoothness 0.25 | `_MainTex`, `_Color`, real `_BumpMap` / `_BumpScale` if present, metallic 0, smoothness 0.25, emission if non-black, alpha mode (opaque / cutout / transparent, `_ALPHATEST_ON` or Fade `_ALPHABLEND_ON`), `_Cutoff`, double-sidedness (`_Cull`), render queue; reflections off (the studio has no probe) | `still-standard.png`, `demo-walk-standard.gif` | realistic lit shading with a proper contact shadow, but the textures were painted for toon: shaded surfaces (thighs, under the hair, the far side) drop much darker and the face loses its clean flat read |
| `standard-gloss` | Unity built-in Standard (PBR), smoothness 0.55 | as `standard`, smoothness 0.55 (tighter, glossier highlight) | `still-standard-gloss.png`, `demo-walk-standard-gloss.gif` | same as `standard` with a tighter highlight; the sheen is subtle on these non-metallic, toon-painted textures, so the two PBR grades look close in the GIF |
| `legacy-diffuse` | `Legacy Shaders/Diffuse` (Lambert); `Legacy Shaders/Transparent/Cutout/Diffuse` for cutout and `Legacy Shaders/Transparent/Diffuse` for transparent materials | `_MainTex`, `_Color`, `_Cutoff`, alpha mode; sub-mesh order unchanged | `still-legacy-diffuse.png`, `demo-walk-legacy-diffuse.gif` | the neutral cheap lit look: close to `standard` smoothness 0.25 without the PBR normal-map and specular detail; the legacy shaders have no double-sided variant, so double-sided materials (some hair, eyelines) are back-face culled |

## The MToon look (second round)

The `mtoon` variant copies every `VRM10/MToon10` material and applies three changes before the
snapshot is rendered (the loaded VRM asset itself is never modified):

- **Shade colour** - `_ShadeColor` is re-tinted to a soft lavender, sRGB (0.86, 0.84, 0.96), at the
  material's own shade lightness: `new = luminance(old shade) x tint / luminance(tint)`. One tint
  per character, so shadowed areas read lavender instead of grey, and a dark material keeps a dark
  shade (Seed-san `huku_bake` (0.49, 0.49, 0.49) -> (0.49, 0.48, 0.55), Sakurada_Fumiriya skin
  (0.97, 0.81, 0.86) -> (0.85, 0.83, 0.95), humanis-default body -> (0.86, 0.84, 0.96)).
- **Rim and matcap off** - `_MatcapColor` and `_RimColor` to black, `_MatcapTex` and `_RimTex`
  cleared. Sakurada_Fumiriya is a migrated VRM 0.x model whose additive sphere map (`_SphereAdd`,
  512 x 512, dark in the centre and about (162, 160, 155) at the rim) becomes an MToon10 matcap with
  a white factor and rim lighting mix 1: that was the pale warm fringe along his silhouette under
  the warm key light. In the frame-22 still the pale-yellow pixel count on Sakurada_Fumiriya drops
  from 2 174 to 508, and in a band 3 px inside his silhouette (upper frame) the pale-yellow edge
  pixels drop from 554 to 205.
- **Outlines** - world-coordinate mode, uniform width (the outline width texture is cleared), fixed
  colour (`_OutlineLightingMix` = 0, so the ink is never multiplied by the light):

  | Class | Materials | Width | Ink (sRGB) |
  | --- | --- | --- | --- |
  | face / skin | names with `face`, `skin` or `body` | 0.50 mm | (0.22, 0.13, 0.14) deep warm brown |
  | hair | names with `hair` | 0.75 mm | (0.12, 0.10, 0.18) deep indigo |
  | clothes | every other solid (clothing, shoes, accessories, mechanical parts) | 1.00 mm | (0.14, 0.11, 0.16) deep brown-indigo |

  No outline on alpha-blended materials and on the eye, brow, lash, eyeline, mouth and robot-face
  materials.

The `liltoon` variant uses lilToon's own shadow (on, default lavender shadow colour (0.82, 0.76,
0.85), border 0.5, blur 0.1 - not the MToon tint) and the same per-class outline ink and width
(lilToon scales `_OutlineWidth` by 0.01 m, so the values set are 0.05 / 0.075 / 0.10).

### lilToon notes

lilToon's lit region clamps to `_LightMaxLimit` = 1 and its shadow is multiplicative on the albedo
(`albedo x _ShadowColor`), while MToon10 replaces the albedo with the material's own shade colour.
The two variants therefore have the same mean frame luminance (94.0 vs 94.3 on Sakurada_Fumiriya at
frame 22, per-pixel mean delta +1.0) but lilToon keeps more pixels above the pale-yellow test
(Sakurada_Fumiriya 18 385 vs 7 346, humanis-default 26 527 vs 10 688) - its shadows on peach hair
and skin read lighter, not brighter-exposed. There is no colour-space mismatch: the brightness
ratio against the unlit (albedo) frame is flat across albedo bands (0.75-1.0) for both variants,
where a gamma slip would shift mid-tones by about a factor of two.

## Mapped from the MToon10 material properties

alpha mode from `_AlphaMode` (0 opaque, 1 cutout, 2 transparent) with `_Cutoff` and `_DoubleSided`;
base colour from `_Color` and `_MainTex`; normal map from `_BumpMap` / `_BumpScale` (only a real
map; the shader's default `bump` placeholder is dropped); emission from `_EmissionColor` /
`_EmissionMap` when the colour is non-black. Toon-only features that have no equivalent in the
PBR/Lambert/unlit variants are intentionally not carried: `_ShadeTex` / `_ShadeColor`, matcap,
rim light, outline, UV animation, shading shift/toony factors. Standard transparent materials use
the built-in Fade setup (`SrcAlpha` / `OneMinusSrcAlpha`, ZWrite off); `_TransparentWithZWrite` and
`_RenderQueueOffset` are not reproduced. A material whose source has no normal map still returns the
shader's default `bump` texture from `Material.GetTexture`, so the default is filtered out by name
and not treated as a normal map.

`still-<variant>.png` is a three-up contact sheet (Seed-san | humanis-default | Sakurada_Fumiriya)
at frame 22 of the clip - a mid-stride contact pose - cropped to the same 720 x 1080 window per
character that the README poster uses and scaled to 1920 x 960. `demo-walk-<variant>.gif` is the
full 3.0 s three-up loop at 960 x 480, 30 fps, 90 frames, encoded from the same frames with the
same ffmpeg command as `docs/media/demo-walk.gif`.

## What was skipped

- **URP `Lit`** - skipped. The Unity project is a built-in render pipeline project (the URP package
  is not in `Packages/manifest.json` and not in the package cache); adding it means the URP package
  plus a pipeline asset and a project-wide render-pipeline setting change, which would also change
  every other check in the tool. The five non-toon variants above use shaders that ship with the
  project's existing packages and Unity's built-in shaders.
- No per-variant lighting change was made: the studio lighting is byte-identical across the set,
  so the comparison is fair even though the PBR grades read darker.
- The top-level README media is unchanged: it still points at the first-round MToon demo.

## Regenerating

From the repository root, once per variant (the shared commands are in
[`tools/unity-visual-check/README.md`](../../../tools/unity-visual-check/README.md)):

```sh
xvfb-run -a -s "-screen 0 1280x720x24" \
  Unity -batchmode -projectPath tools/unity-visual-check \
  -executeMethod UnityVisualCheck.Editor.Sequence.Run \
  -vcShader <variant> -vcStripes off -vcOut <frames>/<variant>
```

Each run exits 0 only when every frame passes the demo sequence checks (2 % viewport margin, no
magenta pixels, frame 0 character pixels, consecutive frames differ). All six variants exited 0
with zero failures and zero magenta pixels; frame 0 character pixels for Sakurada_Fumiriya /
humanis-default / Seed-san were 121 640 / 108 435 / 128 539 on `mtoon`, 121 639 / 111 113 /
129 061 on `liltoon`, 100 692 / 88 431 / 104 437 on `unlit`, 120 254 / 107 114 / 125 811 on
`standard`, 120 214 / 107 067 / 125 046 on `standard-gloss` and 120 262 / 107 057 / 126 079 on
`legacy-diffuse`. Encode the stills and GIFs with the commands in the tool README.
