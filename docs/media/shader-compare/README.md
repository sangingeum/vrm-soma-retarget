# Demo shader comparison

The same `soma_walk_demo` clip is rendered five times, once per character material variant, so the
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
ambient tweak). The lighting is a warm key directional light with soft shadows (strength 0.55), a
cool fill light without shadows, and a trilight ambient over a neutral grey backdrop.

## Variants

| Variant | Shader | What was mapped | Files | Trade-off |
| --- | --- | --- | --- | --- |
| `mtoon` (baseline) | `VRM10/MToon10` - the VRM's own materials, nothing converted | nothing (the baseline look of the current README demo) | `still-mtoon.png`, `demo-walk-mtoon.gif` | the avatars' designed look: clean flat toon shading and readable faces, but the flattest shadows and the least contact with the floor |
| `unlit` | `UniGLTF/UniUnlit` (from the UniVRM package) | `_MainTex`, `_Color`, `_Cutoff`, alpha mode (opaque / cutout / transparent), double-sidedness | `still-unlit.png`, `demo-walk-unlit.gif` | raw albedo with no shading or self-shadow at all: the brightest and most saturated read, but the character looks pasted on the floor |
| `standard` | Unity built-in Standard (PBR), smoothness 0.25 | `_MainTex`, `_Color`, real `_BumpMap` / `_BumpScale` if present, metallic 0, smoothness 0.25, emission if non-black, alpha mode (opaque / cutout / transparent, `_ALPHATEST_ON` or Fade `_ALPHABLEND_ON`), `_Cutoff`, double-sidedness (`_Cull`), render queue; reflections off (the studio has no probe) | `still-standard.png`, `demo-walk-standard.gif` | realistic lit shading with a proper contact shadow, but the textures were painted for toon: shaded surfaces (thighs, under the hair, the far side) drop much darker and the face loses its clean flat read |
| `standard-gloss` | Unity built-in Standard (PBR), smoothness 0.55 | as `standard`, smoothness 0.55 (tighter, glossier highlight) | `still-standard-gloss.png`, `demo-walk-standard-gloss.gif` | same as `standard` with a tighter highlight; the sheen is subtle on these non-metallic, toon-painted textures, so the two PBR grades look close in the GIF |
| `legacy-diffuse` | `Legacy Shaders/Diffuse` (Lambert); `Legacy Shaders/Transparent/Cutout/Diffuse` for cutout and `Legacy Shaders/Transparent/Diffuse` for transparent materials | `_MainTex`, `_Color`, `_Cutoff`, alpha mode; sub-mesh order unchanged | `still-legacy-diffuse.png`, `demo-walk-legacy-diffuse.gif` | the neutral cheap lit look: close to `standard` smoothness 0.25 without the PBR normal-map and specular detail; the legacy shaders have no double-sided variant, so double-sided materials (some hair, eyelines) are back-face culled |

Mapped from the MToon10 material properties: alpha mode from `_AlphaMode` (0 opaque, 1 cutout,
2 transparent) with `_Cutoff` and `_DoubleSided`; base colour from `_Color` and `_MainTex`; normal
map from `_BumpMap` / `_BumpScale` (only a real map; the shader's default `bump` placeholder is
dropped); emission from `_EmissionColor` / `_EmissionMap` when the colour is non-black. Toon-only
features that have no equivalent are intentionally not carried: `_ShadeTex` / `_ShadeColor`, matcap,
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
  every other check in the tool. The four non-toon variants above use shaders that ship with the
  project's existing packages and Unity's built-in shaders.
- No per-variant lighting change was made: the studio lighting is byte-identical across the set,
  so the comparison is fair even though the PBR grades read darker.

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
magenta pixels, frame 0 character pixels, consecutive frames differ); the run of 2026-12-25 exited
0 for all five variants with zero failures and zero magenta pixels (frame 0 character pixels
120 006 / 109 235 / 130 493 for Sakurada_Fumiriya / humanis-default / Seed-san on the baseline,
which reproduces the committed README poster pixel for pixel; the lit variants sit within 3 % of
those counts, the unlit variant lower because its flat albedo has no shadow pixels). Encode the
stills and GIFs with the commands in the tool README.
