using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;

namespace UnityVisualCheck.Editor
{
    /// <summary>
    /// Material conversions for the demo sequence renderer's <c>-vcShader</c> switch. The same
    /// snapshot mesh and the same lighting are rendered with the VRM's own MToon10 materials under
    /// the second-round MToon look (the baseline, see <see cref="MToonLook"/>) or with a converted
    /// material set: UniGLTF/UniUnlit, Unity built-in Standard (PBR) at two smoothness grades,
    /// Legacy Shaders/Diffuse, or lilToon (the lilToon package's built-in pipeline shaders). Every
    /// conversion carries the source material's main texture, base colour, normal map, alpha mode
    /// (opaque / cutout / transparent), alpha cutoff, double-sidedness and render queue, so hair
    /// and lashes keep their cutout and transparency. Sub-mesh order and count are unchanged: one
    /// converted material per source material, in the same array order.
    /// </summary>
    internal static class ShaderVariants
    {
        public const string MToon = "mtoon";
        public const string Unlit = "unlit";
        public const string Standard = "standard";
        public const string StandardGloss = "standard-gloss";
        public const string LegacyDiffuse = "legacy-diffuse";
        public const string LilToon = "liltoon";

        public const float StandardSmoothness = 0.25f;
        public const float StandardGlossSmoothness = 0.55f;

        // lilToon ships one built-in pipeline shader per render mode, and the outline passes live in
        // the *Outline shaders: the shader named "lilToon" is opaque without an outline.
        public const string LilToonOpaqueShader = "lilToon";
        public const string LilToonCutoutShader = "Hidden/lilToonCutout";
        public const string LilToonTransparentShader = "Hidden/lilToonTransparent";
        public const string LilToonOpaqueOutlineShader = "Hidden/lilToonOutline";
        public const string LilToonCutoutOutlineShader = "Hidden/lilToonCutoutOutline";

        // lilToon's own demo defaults: its shadow on with the default lavender shadow colour, border
        // and blur, and its outline on at the same per-class ink and width as the MToon look
        // (lilToon scales _OutlineWidth by 0.01 m, so a width in metres is divided by 0.01).
        public const float LilToonShadowStrength = 1f;
        public const float LilToonShadowBorder = 0.5f;
        public const float LilToonShadowBlur = 0.1f;
        public static readonly Color LilToonShadowColor = new Color(0.82f, 0.76f, 0.85f, 1f);

        public static readonly string[] All = { MToon, Unlit, Standard, StandardGloss, LegacyDiffuse, LilToon };

        private enum AlphaMode
        {
            Opaque,
            Cutout,
            Transparent,
        }

        public static bool IsKnown(string variant)
        {
            return Array.IndexOf(All, variant) >= 0;
        }

        /// <summary>One-line description of the variant, recorded in the sequence report.</summary>
        public static string Describe(string variant)
        {
            switch (variant)
            {
                case MToon:
                    return "the VRM's own MToon10 materials on a world-space snapshot mesh of the baked skinned meshes under the tuned MToon look (per-class shade colours, shading toony 0.9 with a per-class shift, matcap off, a dim cool rim on hair and clothes only, thin darkened-colour ink outlines in world coordinates); Standard shader for the studio floor";
                case Unlit:
                    return "UniGLTF/UniUnlit (main texture x base colour, no lighting) converted from each VRM material on the snapshot mesh; main texture, base colour, alpha mode/cutoff and double-sidedness carried; Standard shader for the studio floor";
                case Standard:
                    return "Unity built-in Standard (PBR) converted from each VRM material on the snapshot mesh: main texture, base colour, normal map, metallic 0, smoothness 0.25, alpha mode/cutoff and double-sidedness carried; Standard shader for the studio floor";
                case StandardGloss:
                    return "Unity built-in Standard (PBR) converted from each VRM material on the snapshot mesh: main texture, base colour, normal map, metallic 0, smoothness 0.55, alpha mode/cutoff and double-sidedness carried; Standard shader for the studio floor";
                case LegacyDiffuse:
                    return "Unity built-in Legacy Shaders/Diffuse (Lambert) converted from each VRM material on the snapshot mesh: main texture, base colour, alpha mode/cutoff and double-sidedness carried (opaque Diffuse, Transparent/Cutout/Diffuse for cutout, Transparent/Diffuse for transparent; the legacy shaders have no double-sided variant); Standard shader for the studio floor";
                case LilToon:
                    return "lilToon 2.4.1 built-in pipeline shaders (lilToon / Hidden/lilToonCutout / Hidden/lilToonTransparent, or the *Outline shader of the same render mode for a solid that gets an outline) converted from each VRM material on the snapshot mesh: main texture, base colour, alpha mode/cutoff, normal map, emission and double-sidedness carried; lilToon's own shadow on with its default lavender shadow colour (0.82, 0.76, 0.85), border 0.5 and blur 0.1; lilToon's outline on with the same per-class ink and width as the MToon look, fixed colour (outline lighting off); Standard shader for the studio floor";
                default:
                    throw new ArgumentOutOfRangeException(nameof(variant), variant, "unknown shader variant");
            }
        }

        /// <summary>
        /// Returns the material array for <paramref name="sources"/> under <paramref name="variant"/>,
        /// caching one material per source material in <paramref name="cache"/> and recording every
        /// created material in <paramref name="created"/> so the caller can destroy them. The
        /// baseline also gets a material per source: a copy carrying the MToon look, so the loaded
        /// VRM asset's own materials are never modified.
        /// </summary>
        public static Material[] Convert(
            Material[] sources,
            string variant,
            Dictionary<Material, Material> cache,
            List<Material> created)
        {
            var converted = new Material[sources.Length];
            for (var i = 0; i < sources.Length; i++)
            {
                var source = sources[i];
                if (source == null)
                {
                    converted[i] = null;
                    continue;
                }

                if (!cache.TryGetValue(source, out var material))
                {
                    material = ConvertOne(source, variant);
                    cache[source] = material;
                    created.Add(material);
                }

                converted[i] = material;
            }

            return converted;
        }

        /// <summary>Describes what a source material maps to under <paramref name="variant"/>.</summary>
        public static string DescribeMaterial(Material source, string variant)
        {
            var info = ReadSource(source);
            var note = string.Format(
                CultureInfo.InvariantCulture,
                "{0}: {1} -> {2}; alpha {3}, cutoff {4:0.00}, {5}, main tex {6}, normal map {7}, emission {8}",
                source.name,
                source.shader != null ? source.shader.name : "no shader",
                variant,
                info.Alpha.ToString().ToLowerInvariant(),
                info.Cutoff,
                info.DoubleSided ? "double-sided" : "single-sided",
                info.MainTex != null ? info.MainTex.name : "none",
                info.NormalMap != null ? info.NormalMap.name : "none",
                info.EmissionColor.maxColorComponent > 0.001f ? "on" : "off");
            if (variant == MToon)
            {
                note += "; look: " + MToonLook.Describe(source);
            }
            else if (variant == LilToon)
            {
                var outlineClass = MToonLook.Classify(source);
                note += "; lilToon shader " + LilToonShader(info.Alpha, outlineClass != MToonLook.OutlineClass.None);
                note += outlineClass == MToonLook.OutlineClass.None
                    ? ", no outline"
                    : string.Format(
                        CultureInfo.InvariantCulture,
                        ", outline {0:0.00} mm ink ({1:0.00}, {2:0.00}, {3:0.00})",
                        MToonLook.OutlineWidth(outlineClass) * 1000f,
                        MToonLook.OutlineInk(source).r,
                        MToonLook.OutlineInk(source).g,
                        MToonLook.OutlineInk(source).b);
            }

            return note;
        }

        private static Material ConvertOne(Material source, string variant)
        {
            var info = ReadSource(source);
            switch (variant)
            {
                case MToon:
                    return MToonLook.Apply(source);
                case Unlit:
                    return ConvertUnlit(source, info);
                case Standard:
                    return ConvertStandard(source, info, StandardSmoothness, variant);
                case StandardGloss:
                    return ConvertStandard(source, info, StandardGlossSmoothness, variant);
                case LegacyDiffuse:
                    return ConvertLegacyDiffuse(source, info);
                case LilToon:
                    return ConvertLilToon(source, info);
                default:
                    throw new ArgumentOutOfRangeException(nameof(variant), variant, "unknown shader variant");
            }
        }

        private static Material ConvertStandard(Material source, SourceInfo info, float smoothness, string variant)
        {
            var material = new Material(RequireShader("Standard")) { name = source.name + " (" + variant + ")" };
            material.SetTexture("_MainTex", info.MainTex);
            material.SetColor("_Color", info.Color);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Glossiness", smoothness);
            material.SetFloat("_GlossMapScale", smoothness);
            if (info.NormalMap != null)
            {
                material.SetTexture("_BumpMap", info.NormalMap);
                material.SetFloat("_BumpScale", info.NormalScale);
                material.EnableKeyword("_NORMALMAP");
            }

            if (info.EmissionColor.maxColorComponent > 0.001f)
            {
                material.SetColor("_EmissionColor", info.EmissionColor);
                material.SetTexture("_EmissionMap", info.EmissionMap);
                material.EnableKeyword("_EMISSION");
            }

            // No environment reflections in the studio look: keep the specular highlight, drop the
            // reflection probe contribution so the PBR grades differ from each other only by smoothness.
            material.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");
            material.EnableKeyword("_GLOSSYREFLECTIONS_OFF");
            material.SetInt("_Cull", info.DoubleSided ? (int)CullMode.Off : (int)CullMode.Back);

            switch (info.Alpha)
            {
                case AlphaMode.Opaque:
                    material.SetFloat("_Mode", 0f);
                    material.SetOverrideTag("RenderType", "Opaque");
                    material.SetInt("_SrcBlend", (int)BlendMode.One);
                    material.SetInt("_DstBlend", (int)BlendMode.Zero);
                    material.SetInt("_ZWrite", 1);
                    material.DisableKeyword("_ALPHATEST_ON");
                    material.DisableKeyword("_ALPHABLEND_ON");
                    material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                    material.renderQueue = (int)RenderQueue.Geometry;
                    break;
                case AlphaMode.Cutout:
                    material.SetFloat("_Mode", 1f);
                    material.SetOverrideTag("RenderType", "TransparentCutout");
                    material.SetInt("_SrcBlend", (int)BlendMode.One);
                    material.SetInt("_DstBlend", (int)BlendMode.Zero);
                    material.SetInt("_ZWrite", 1);
                    material.SetFloat("_Cutoff", info.Cutoff);
                    material.EnableKeyword("_ALPHATEST_ON");
                    material.DisableKeyword("_ALPHABLEND_ON");
                    material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                    material.renderQueue = (int)RenderQueue.AlphaTest;
                    break;
                default:
                    // Standard "Fade" mode: SrcAlpha / OneMinusSrcAlpha, ZWrite off.
                    material.SetFloat("_Mode", 2f);
                    material.SetOverrideTag("RenderType", "Transparent");
                    material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                    material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                    material.SetInt("_ZWrite", 0);
                    material.DisableKeyword("_ALPHATEST_ON");
                    material.EnableKeyword("_ALPHABLEND_ON");
                    material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                    material.renderQueue = (int)RenderQueue.Transparent;
                    break;
            }

            return material;
        }

        private static Material ConvertUnlit(Material source, SourceInfo info)
        {
            var material = new Material(RequireShader("UniGLTF/UniUnlit")) { name = source.name + " (unlit)" };
            material.SetTexture("_MainTex", info.MainTex);
            material.SetColor("_Color", info.Color);
            material.SetFloat("_Cutoff", info.Cutoff);
            material.SetFloat("_CullMode", info.DoubleSided ? (float)CullMode.Off : (float)CullMode.Back);
            material.SetFloat("_VColBlendMode", 0f);
            material.DisableKeyword("_VERTEXCOL_MUL");
            switch (info.Alpha)
            {
                case AlphaMode.Opaque:
                    material.SetFloat("_BlendMode", 0f);
                    material.SetOverrideTag("RenderType", "Opaque");
                    material.SetFloat("_SrcBlend", (float)BlendMode.One);
                    material.SetFloat("_DstBlend", (float)BlendMode.Zero);
                    material.SetFloat("_ZWrite", 1f);
                    material.DisableKeyword("_ALPHATEST_ON");
                    material.DisableKeyword("_ALPHABLEND_ON");
                    material.renderQueue = (int)RenderQueue.Geometry;
                    break;
                case AlphaMode.Cutout:
                    material.SetFloat("_BlendMode", 1f);
                    material.SetOverrideTag("RenderType", "TransparentCutout");
                    material.SetFloat("_SrcBlend", (float)BlendMode.One);
                    material.SetFloat("_DstBlend", (float)BlendMode.Zero);
                    material.SetFloat("_ZWrite", 1f);
                    material.EnableKeyword("_ALPHATEST_ON");
                    material.DisableKeyword("_ALPHABLEND_ON");
                    material.renderQueue = (int)RenderQueue.AlphaTest;
                    break;
                default:
                    material.SetFloat("_BlendMode", 2f);
                    material.SetOverrideTag("RenderType", "Transparent");
                    material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                    material.SetFloat("_ZWrite", 0f);
                    material.DisableKeyword("_ALPHATEST_ON");
                    material.EnableKeyword("_ALPHABLEND_ON");
                    material.renderQueue = (int)RenderQueue.Transparent;
                    break;
            }

            return material;
        }

        private static Material ConvertLegacyDiffuse(Material source, SourceInfo info)
        {
            string shaderName;
            switch (info.Alpha)
            {
                case AlphaMode.Cutout:
                    shaderName = "Legacy Shaders/Transparent/Cutout/Diffuse";
                    break;
                case AlphaMode.Transparent:
                    shaderName = "Legacy Shaders/Transparent/Diffuse";
                    break;
                default:
                    shaderName = "Legacy Shaders/Diffuse";
                    break;
            }

            var material = new Material(RequireShader(shaderName)) { name = source.name + " (legacy-diffuse)" };
            material.SetTexture("_MainTex", info.MainTex);
            material.SetColor("_Color", info.Color);
            if (info.Alpha == AlphaMode.Cutout)
            {
                material.SetFloat("_Cutoff", info.Cutoff);
            }

            material.renderQueue = info.Alpha == AlphaMode.Opaque
                ? (int)RenderQueue.Geometry
                : info.Alpha == AlphaMode.Cutout ? (int)RenderQueue.AlphaTest : (int)RenderQueue.Transparent;
            return material;
        }

        private static Material ConvertLilToon(Material source, SourceInfo info)
        {
            var outlineClass = MToonLook.Classify(source);
            var withOutline = outlineClass != MToonLook.OutlineClass.None;
            var shaderName = LilToonShader(info.Alpha, withOutline);
            var material = new Material(RequireShader(shaderName)) { name = source.name + " (liltoon)" };
            material.SetTexture("_MainTex", info.MainTex);
            material.SetColor("_Color", info.Color);
            material.SetFloat("_Cutoff", info.Cutoff);
            material.SetInt("_Cull", info.DoubleSided ? 0 : 2);
            if (info.NormalMap != null)
            {
                material.SetInt("_UseBumpMap", 1);
                material.SetTexture("_BumpMap", info.NormalMap);
                material.SetFloat("_BumpScale", info.NormalScale);
            }

            // lilToon's own shading: its shadow on with its default lavender shadow colour, border and
            // blur, so the comparison shows lilToon's shading rather than MToon's shade tint.
            material.SetInt("_UseShadow", 1);
            material.SetColor("_ShadowColor", LilToonShadowColor);
            material.SetFloat("_ShadowStrength", LilToonShadowStrength);
            material.SetFloat("_ShadowBorder", LilToonShadowBorder);
            material.SetFloat("_ShadowBlur", LilToonShadowBlur);

            if (withOutline)
            {
                // lilToon scales _OutlineWidth by 0.01 m (lilGetOutlineWidth), so a width in
                // metres is divided by 0.01. Outline lighting off keeps the ink fixed.
                material.SetInt("_UseOutline", 1);
                material.SetFloat("_OutlineWidth", MToonLook.OutlineWidth(outlineClass) / 0.01f);
                material.SetColor("_OutlineColor", MToonLook.OutlineInk(source));
                material.SetInt("_OutlineCull", 1);
                material.SetInt("_OutlineEnableLighting", 0);
            }

            if (info.EmissionColor.maxColorComponent > 0.001f)
            {
                material.SetInt("_UseEmission", 1);
                material.SetColor("_EmissionColor", info.EmissionColor);
                material.SetTexture("_EmissionMap", info.EmissionMap);
            }

            return material;
        }

        private static string LilToonShader(AlphaMode alpha, bool withOutline)
        {
            switch (alpha)
            {
                case AlphaMode.Cutout:
                    return withOutline ? LilToonCutoutOutlineShader : LilToonCutoutShader;
                case AlphaMode.Transparent:
                    return LilToonTransparentShader;
                default:
                    return withOutline ? LilToonOpaqueOutlineShader : LilToonOpaqueShader;
            }
        }

        private struct SourceInfo
        {
            public AlphaMode Alpha;
            public float Cutoff;
            public bool DoubleSided;
            public Texture MainTex;
            public Color Color;
            public Texture NormalMap;
            public float NormalScale;
            public Texture EmissionMap;
            public Color EmissionColor;
        }

        private static SourceInfo ReadSource(Material source)
        {
            var info = new SourceInfo
            {
                Alpha = AlphaMode.Opaque,
                Cutoff = 0.5f,
                DoubleSided = false,
                MainTex = source.HasProperty("_MainTex") ? source.GetTexture("_MainTex") : null,
                Color = source.HasProperty("_Color") ? source.GetColor("_Color") : Color.white,
                NormalMap = null,
                NormalScale = source.HasProperty("_BumpScale") ? source.GetFloat("_BumpScale") : 1f,
                EmissionMap = null,
                EmissionColor = source.HasProperty("_EmissionColor") ? source.GetColor("_EmissionColor") : Color.black,
            };

            // A material that never assigned a normal map still returns the shader's default "bump"
            // texture, so the default is filtered out by name.
            var bump = source.HasProperty("_BumpMap") ? source.GetTexture("_BumpMap") : null;
            if (bump != null && !string.Equals(bump.name, "bump", StringComparison.OrdinalIgnoreCase))
            {
                info.NormalMap = bump;
            }

            var emissionMap = source.HasProperty("_EmissionMap") ? source.GetTexture("_EmissionMap") : null;
            if (emissionMap != null && !string.Equals(emissionMap.name, "white", StringComparison.OrdinalIgnoreCase))
            {
                info.EmissionMap = emissionMap;
            }

            if (source.HasProperty("_AlphaMode"))
            {
                // VRM10/MToon10: _AlphaMode 0 opaque, 1 cutout, 2 transparent; _Cutoff; _DoubleSided 0/1.
                var mode = (int)source.GetFloat("_AlphaMode");
                info.Cutoff = source.HasProperty("_Cutoff") ? source.GetFloat("_Cutoff") : 0.5f;
                info.DoubleSided = source.HasProperty("_DoubleSided") && source.GetFloat("_DoubleSided") > 0.5f;
                info.Alpha = mode == 1 ? AlphaMode.Cutout : mode == 2 ? AlphaMode.Transparent : AlphaMode.Opaque;
            }
            else if (source.HasProperty("_BlendMode"))
            {
                // VRM/MToon (0.x): _BlendMode 0 opaque, 1 cutout, 2 transparent, 3 transparent with ZWrite.
                var mode = (int)source.GetFloat("_BlendMode");
                info.Cutoff = source.HasProperty("_Cutoff") ? source.GetFloat("_Cutoff") : 0.5f;
                info.DoubleSided = source.HasProperty("_CullMode") && source.GetFloat("_CullMode") < 0.5f;
                info.Alpha = mode == 1 ? AlphaMode.Cutout : mode >= 2 ? AlphaMode.Transparent : AlphaMode.Opaque;
            }

            return info;
        }

        private static Shader RequireShader(string name)
        {
            var shader = Shader.Find(name);
            if (shader == null)
            {
                throw new InvalidOperationException("shader not found: " + name);
            }

            return shader;
        }
    }
}
