# Demo shader comparison

The same `soma_walk_demo` clip is rendered six times, once per character material variant, so the
same three characters (Seed-san 1.58 m, humanis-default 1.70 m, Sakurada_Fumiriya 1.92 m) can be
compared side by side; the README demo media use the `mtoon` variant. Every variant comes from
`tools/unity-visual-check` (`UnityVisualCheck.Editor.Sequence.Run -vcShader <variant>`) with the
same camera, framing, lighting, resolution (1920 x 1080), MSAA 4x, linear colour space and plain
studio floor (`-vcStripes off`), and its own frame sequence: 3 characters x 91 frames at 30 fps
(3.0 s, frame 90 repeats frame 0 so frames 0-89 loop).

Only the character materials change. Each variant is a conversion of the VRM's own `VRM10/MToon10`
materials applied to the baked-mesh snapshot, so vertices, normals, tangents, UVs, sub-meshes and
skinning are identical across the set; the studio floor keeps its Standard-shader material and the
lights, ambient and shadow settings are identical in every variant (no per-variant exposure or
ambient tweak).

The studio lighting is the tuned balance: a near-white, slightly warm key directional light, colour
(1.00, 0.97, 0.92), intensity 0.95, with soft shadows (strength 0.55), a cool fill directional light
without shadows (intensity 0.35) and a trilight ambient (sky (0.58, 0.62, 0.68), equator
(0.42, 0.45, 0.50), ground (0.24, 0.26, 0.29)) over a neutral grey backdrop (sRGB 87/92/99).
`QualitySettings.antiAliasing` is 4x, matching the render target's MSAA sample count, and the
sequence asserts linear colour space at start (every report records `colorSpace: Linear`). The key
light was 1.25 in the first round and 0.80 in the second; the ambient was not changed - at 0.95 the
characters read brighter than before, not dim.

Lowering the key light from 1.25 to 0.80 brought the folds of the white clothes back, and the fold
contrast at 0.95 is higher still without clipping. On the Seed-san white-cloth mask of frame 22
taken from the round-1 frame (63 232 px: luminance >= 200 and saturation <= 22) the luminance
p05-p95 range is 55.4 at 0.95, 50.7 at 0.80 and 27.1 at 1.25, and the clipped (>= 254) pixel share
0.0 % / 0.0 % / 77.7 %. On the white-cloth mask of the tuned look's own frame 22 (17 342 px, white
pixels below the head band) the range is 5.9 (second round: 5.1) and the clipped share 0.0 %.

## Variants

| Variant | Shader | What was mapped | Files | Trade-off |
| --- | --- | --- | --- | --- |
| `mtoon` (baseline) | `VRM10/MToon10` - the VRM's own materials with the tuned MToon look | no conversion; the look sets the shade colour per material class, shading toony 0.90 with a per-class shift, matcap off, a cool rim on hair and clothes, and thin world-coordinate ink outlines derived from each material's shade colour (see "The MToon look" below) | `still-mtoon.png`; the walk loop is [`docs/media/demo-walk.gif`](../demo-walk.gif) (the README demo GIF is this variant) | the avatars' designed look with a crisp anime terminator, a class-tinted shadow side (peach-pink skin, lavender-blue white cloth, darker hair), a cool silhouette rim and thin darkened-colour ink outlines |
| `liltoon` | lilToon 2.4.1 built-in pipeline shaders: `lilToon`, `Hidden/lilToonCutout`, `Hidden/lilToonTransparent`, and the `*Outline` shader of the same render mode for a solid | `_MainTex`, `_Color`, `_Cutoff`, `_Cull`, `_UseBumpMap` / `_BumpMap` / `_BumpScale`, emission if non-black; lilToon's own shadow on with its default lavender shadow colour (0.82, 0.76, 0.85), border 0.5, blur 0.1, and its outline at the same per-class ink and width as the MToon look | `still-liltoon.png`, `demo-walk-liltoon.gif` | a toon shader designed for the same job: soft lavender shadow, a clean highlight and thin outlines; its shadow multiplies the albedo instead of replacing it, so shadows read lighter than the MToon ones (same mean frame luminance) |
| `unlit` | `UniGLTF/UniUnlit` (from the UniVRM package) | `_MainTex`, `_Color`, `_Cutoff`, alpha mode (opaque / cutout / transparent), double-sidedness | `still-unlit.png`, `demo-walk-unlit.gif` | raw albedo with no shading or self-shadow at all: the brightest and most saturated read, but the character looks pasted on the floor |
| `standard` | Unity built-in Standard (PBR), smoothness 0.25 | `_MainTex`, `_Color`, real `_BumpMap` / `_BumpScale` if present, metallic 0, smoothness 0.25, emission if non-black, alpha mode (opaque / cutout / transparent, `_ALPHATEST_ON` or Fade `_ALPHABLEND_ON`), `_Cutoff`, double-sidedness (`_Cull`), render queue; reflections off (the studio has no probe) | `still-standard.png`, `demo-walk-standard.gif` | realistic lit shading with a proper contact shadow, but the textures were painted for toon: shaded surfaces (thighs, under the hair, the far side) drop much darker and the face loses its clean flat read |
| `standard-gloss` | Unity built-in Standard (PBR), smoothness 0.55 | as `standard`, smoothness 0.55 (tighter, glossier highlight) | `still-standard-gloss.png`, `demo-walk-standard-gloss.gif` | same as `standard` with a tighter highlight; the sheen is subtle on these non-metallic, toon-painted textures, so the two PBR grades look close in the GIF |
| `legacy-diffuse` | `Legacy Shaders/Diffuse` (Lambert); `Legacy Shaders/Transparent/Cutout/Diffuse` for cutout and `Legacy Shaders/Transparent/Diffuse` for transparent materials | `_MainTex`, `_Color`, `_Cutoff`, alpha mode; sub-mesh order unchanged | `still-legacy-diffuse.png`, `demo-walk-legacy-diffuse.gif` | the neutral cheap lit look: close to `standard` smoothness 0.25 without the PBR normal-map and specular detail; the legacy shaders have no double-sided variant, so double-sided materials (some hair, eyelines) are back-face culled |

All six variants were re-rendered under the tuned studio light; the five non-`mtoon` variants
carry the same light and camera but none of the MToon look.

## The MToon look (tuned round)

The `mtoon` variant copies every `VRM10/MToon10` material and applies the tuned look before the
snapshot is rendered (the loaded VRM asset itself is never modified):

- **Shade colour per material class** (sRGB, set at the material's own shade lightness -
  `new = luminance(old shade) x tint / luminance(tint)` - except hair):

  | Class | Rule | Shade colour (sRGB) |
  | --- | --- | --- |
  | skin / face | name contains `face`, `skin` or `body` | peach-pink (1.00, 0.80, 0.78) |
  | white / low-saturation cloth | name marks cloth (`cloth`, `huku`, `wear`, `onepiece`) and the base colour is bright and near-neutral: base texture mean luminance >= 0.55 and chroma <= 0.12 | light lavender-blue (0.78, 0.82, 0.96) |
  | hair | name contains `hair` | darker, richer version of the material's own colour: value x 0.78, saturation x 1.30 (hue kept); the base colour factor when it carries colour, otherwise the material's own shade colour |
  | other | every other material | the previous round's lavender (0.86, 0.84, 0.96) |

  Examples: Sakurada_Fumiriya skin (0.97, 0.81, 0.86) -> (1.00, 0.81, 0.79); Seed-san `huku_bake`
  (0.49, 0.49, 0.49) -> (0.47, 0.49, 0.57) - its base texture mean is (0.59, 0.63, 0.67), luminance
  0.62, chroma 0.08, so it is the one white-cloth material; Sakurada_Fumiriya `Tops` base mean
  (0.30, 0.31, 0.42) and humanis-default `Tops` (0.76, 0.78, 0.56) are coloured, so those cloth
  materials stay in the fallback class; hair: humanis-default `Hair_00_HAIR_01` base (0.51, 0.39,
  0.31) -> (0.48, 0.32, 0.24), Sakurada_Fumiriya `Hair_00_HAIR_01` base (0.97, 0.71, 0.63) -> (0.76,
  0.50, 0.40), `HAIR_02` base (0.50, 0.24, 0.70) -> (0.34, 0.08, 0.54), Seed-san `hair` (base white,
  its own shade (0.58, 0.58, 0.58)) -> (0.46, 0.46, 0.46).
- **Shading** - `_ShadingToonyFactor` 0.90 on every material (crisp anime terminator) and
  `_ShadingShiftFactor` per class: skin 0.20 (towards the lit side, so a face keeps very little
  shadow), white cloth -0.05, hair 0.00, other 0.00. On the face band (the top 0.22 m of the
  figure) the share of face/skin triangle corners on the shade side of the terminator
  (`mtoon_linearstep(-1 + toony, 1 - toony, dotNL + shift) < 0.5` against the key light direction)
  is 49.7 % -> 36.4 % on Sakurada_Fumiriya, 50.3 % -> 27.9 % on Seed-san and 50.7 % -> 39.2 % on
  humanis-default (tuned shading against each material's own toony/shift, which the previous round
  left alone); the mean shade term rises from 0.487 / 0.484 / 0.484 to 0.633 / 0.717 / 0.621. The
  cast shadow and the shading-shift texture are not part of this measure.
- **Rim and matcap** - the matcap stays off (`_MatcapColor` black, `_MatcapTex` cleared): the
  migrated VRM 0.x additive sphere map (`_SphereAdd`, 512 x 512, dark in the centre and about
  (162, 160, 155) at the rim) becomes an MToon10 matcap with a white factor and rim lighting mix 1,
  which read as the pale warm fringe along Sakurada_Fumiriya's silhouette. A dim, cool parametric
  rim runs on hair and clothes only, never on the face: `_RimColor` (0.32, 0.38, 0.48),
  `_RimFresnelPower` 5.0, `_RimLift` 0, `_RimLightingMix` 0.30, `_RimTex` cleared.
- **Outlines** - world-coordinate mode, uniform width (the outline width texture is cleared), thin
  (0.5-0.6 mm), fixed colour (`_OutlineLightingMix` 0, the ink is never multiplied by the light),
  and the ink derived from each material's own applied shade colour instead of one fixed colour:
  `ink = shade x 0.30`, never pure black.

  | Class | Materials | Width | Ink (sRGB) |
  | --- | --- | --- | --- |
  | face / skin | names with `face`, `skin` or `body` | 0.50 mm | own shade x 0.30: (0.30, 0.24, 0.24) for the peach-pink skin, (0.24, 0.19, 0.19) on Seed-san's body |
  | hair | names with `hair` | 0.50 mm | own shade x 0.30: Sakurada_Fumiriya `HAIR_01` (0.23, 0.15, 0.12), `HAIR_02` (0.10, 0.02, 0.16), humanis-default `HAIR_01` (0.14, 0.10, 0.07), Seed-san `hair` (0.14, 0.14, 0.14) |
  | clothes | every other solid | 0.60 mm | own shade x 0.30: Seed-san `huku_bake` (0.14, 0.15, 0.17), Sakurada_Fumiriya `Tops` (0.26, 0.25, 0.29), Seed-san `arm_plastic` (0.20, 0.20, 0.23) |

  No outline on alpha-blended materials and on the eye, brow, lash, eyeline, mouth and robot-face
  materials.

The `liltoon` variant uses lilToon's own shadow (on, default lavender shadow colour (0.82, 0.76,
0.85), border 0.5, blur 0.1 - not the MToon shade colours) and the same per-class outline width and
ink as the MToon look (lilToon scales `_OutlineWidth` by 0.01 m, so the values set are 0.05 / 0.05 /
0.06).

### What the tuned look measures

- **White-cloth folds** - see the lighting paragraph above: on the fixed round-1 white-cloth mask
  the p05-p95 range is 55.4 against 50.7 in the second round (27.1 in the first), clipped 0.0 %.
- **Face shadow** - the face-band shade share and mean shade term are in the shading bullet above:
  the tuned shading puts 13.3 points (Sakurada_Fumiriya), 22.4 points (Seed-san) and 11.5 points
  (humanis-default) fewer face/skin corners in the shade than each material's own toony/shift.
- **Pale fringe** - the matcap is still off and the new rim is cool: the mean luminance of the
  3 px silhouette edge band against the band 4-10 px inside it (upper frame) is 0.982 on
  Sakurada_Fumiriya (second round 0.945, first round with the matcap fringe 1.003), and the edge
  band's mean R-B is -1.4 (second round -1.5). The warm pale-yellow edge-band count (luminance >
  150, R-B > 30, G-B > 20) is 556 (second round 205, first round 554) and the full-frame count
  21 300 (second round 7 346): the brighter key light and the peach-pink skin shade - both asked for
  by the look list - put more bright warm pixels over the test, not a fringe.
- **Speckle** - isolated high-contrast single pixels (a pixel whose luminance differs by more than
  45 from the median of its eight neighbours while they agree within 40) at frame 22: 18 / 23 / 8
  on Seed-san / humanis-default / Sakurada_Fumiriya against 88 / 223 / 45 under the second-round
  look (MSAA 4x on the quality setting as well as the render target, and the thinner outlines).
  The outline diagnostic (`-vcOutlines off`, full resolution): 10 / 8 / 2 dots remain,
  so the outline pass accounts for roughly half to two-thirds of them and the residual sits on
  textured silhouette pixels (hair strand cutout edges, skin seams, cloth edges) - not on hair
  alone. Every hair material already uses the default `_Cutoff` 0.50, and the VRM's textures are
  decoded from the `.vrm` at load time (no imported texture assets, so no import settings to
  change); going thinner than 0.5 mm would leave the 0.5-1.0 mm outline range.

### lilToon notes

lilToon's lit region clamps to `_LightMaxLimit` = 1 and its shadow is multiplicative on the albedo
(`albedo x _ShadowColor`), while MToon10 replaces the albedo with the material's own shade colour.
The two variants have almost the same mean frame luminance (103.6 vs 103.5 on Sakurada_Fumiriya at
frame 22, mean per-pixel RGB delta 0.3; 107.7 vs 107.5 on humanis-default, 107.5 vs 107.5 on
Seed-san) but the warm pale-yellow count is now lower on lilToon (Sakurada_Fumiriya 15 875 vs
21 300, humanis-default 21 922 vs 26 911, Seed-san 14 550 vs 17 084) - the tuned MToon shade puts
a warmer peach-pink and a lavender-blue over the shadow side, lilToon keeps its own lavender
multiply. There is no colour-space mismatch: the brightness ratio against the unlit (albedo) frame
across unlit-luminance bands of 40-240 (upper frame) stays 0.99-1.06 on mtoon and 1.00 in the large
mid band (0.96-1.28 in the small ones) on liltoon, where a gamma slip would shift mid-tones by about
a factor of two.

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
same ffmpeg command as `docs/media/demo-walk.gif`; the `mtoon` loop is not duplicated here — it is
that README GIF ([`docs/media/demo-walk.gif`](../demo-walk.gif)), byte for byte.

## What was skipped

- **URP `Lit`** - skipped. The Unity project is a built-in render pipeline project (the URP package
  is not in `Packages/manifest.json` and not in the package cache); adding it means the URP package
  plus a pipeline asset and a project-wide render-pipeline setting change, which would also change
  every other check in the tool. The five non-toon variants above use shaders that ship with the
  project's existing packages and Unity's built-in shaders.
- The look's measurements (shade classes, shading shift, rim, outlines) exist on the `mtoon` variant
  only; the other five variants share the tuned studio light and MSAA 4x, and were re-rendered
  under it, but none of the MToon look.
- No per-variant lighting change: the studio lighting is byte-identical across the set.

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
with zero failures and zero magenta pixels under the tuned lighting; frame 0 character pixels for
Sakurada_Fumiriya / humanis-default / Seed-san were 121 823 / 109 012 / 129 551 on `mtoon`,
122 399 / 111 764 / 130 218 on `liltoon`, 101 734 / 88 961 / 105 635 on `unlit`,
121 746 / 107 894 / 125 757 on `standard`, 121 770 / 107 773 / 124 838 on `standard-gloss` and
121 825 / 107 811 / 125 466 on `legacy-diffuse`. Encode the stills and GIFs with the commands in
the tool README.
