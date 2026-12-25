using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using VRM10.MToon10;

namespace UnityVisualCheck.Editor
{
    /// <summary>
    /// The MToon look of the <c>mtoon</c> variant of the demo sequence (the tuned round of the
    /// shader comparison). Every VRM MToon10 material is copied and then adjusted:
    ///
    /// - the shade colour is set per material class instead of one tint for everything: skin and
    ///   face get a peach-pink, white / low-saturation cloth a light lavender-blue (both at the
    ///   material's own shade lightness, so a dark material keeps a dark shade), hair a darker,
    ///   richer version of its own colour, and every other material keeps the soft lavender tint
    ///   of the previous round;
    /// - the shading is crisp: <c>_ShadingToonyFactor</c> 0.9 on every material, and the shading
    ///   shift moves the terminator per class - the face is shifted towards the lit side so a face
    ///   keeps very little shadow;
    /// - the matcap is off (the migrated VRM 0.x additive sphere map read as a pale warm fringe
    ///   along the silhouette); a dim, cool parametric rim on hair and clothes only, narrow
    ///   (Fresnel power 5), never on the face;
    /// - every solid part gets a thin world-coordinate ink outline in a darkened version of its own
    ///   shade colour (never pure black); alpha-blended decals and the eye / brow / lash / eyeline /
    ///   mouth / robo_face materials keep no outline.
    ///
    /// Nothing here touches the validation render: the look is applied to the demo sequence's
    /// snapshot copy of a material, never to the loaded VRM asset. All colour values in this class
    /// are in sRGB, the space MToon10 stores its colour properties in (UniVRM's MToon10Context
    /// getters and setters read and write sRGB factors; the shader converts on upload).
    /// </summary>
    internal static class MToonLook
    {
        public const string MToon10ShaderName = "VRM10/MToon10";

        /// <summary>Peach-pink shade tint (sRGB) for skin and face materials.</summary>
        public static readonly Color SkinShadeTint = new Color(1.00f, 0.80f, 0.78f, 1f);

        /// <summary>Light lavender-blue shade tint (sRGB) for white / low-saturation cloth.</summary>
        public static readonly Color WhiteClothShadeTint = new Color(0.78f, 0.82f, 0.96f, 1f);

        /// <summary>Soft lavender shade tint (sRGB) the previous round used for every material; kept for the fallback class.</summary>
        public static readonly Color FallbackShadeTint = new Color(0.86f, 0.84f, 0.96f, 1f);

        /// <summary>Hair shade: the material's own colour with its value scaled by this and its saturation scaled by <see cref="HairShadeSaturate"/>.</summary>
        public const float HairShadeDarken = 0.78f;
        public const float HairShadeSaturate = 1.30f;

        /// <summary>Shading Toony (crisp anime terminator) on every material.</summary>
        public const float ShadingToony = 0.90f;

        /// <summary>Shading Shift per shade class: positive moves the terminator towards the lit side.</summary>
        public const float SkinShadingShift = 0.20f;
        public const float HairShadingShift = 0.00f;
        public const float WhiteClothShadingShift = -0.05f;
        public const float FallbackShadingShift = 0.00f;

        /// <summary>Outline widths in world metres (0.5-0.7 mm: the thin end of the MToon10 range).</summary>
        public const float FaceSkinOutlineWidth = 0.0005f;
        public const float HairOutlineWidth = 0.0005f;
        public const float ClothesOutlineWidth = 0.0006f;

        /// <summary>Outline ink = the material's own (applied) shade colour darkened by this factor.</summary>
        public const float InkDarken = 0.30f;

        /// <summary>Parametric rim on hair and clothes only: dim, cool, narrow.</summary>
        public static readonly Color RimColor = new Color(0.32f, 0.38f, 0.48f, 1f);
        public const float RimFresnelPower = 5.0f;
        public const float RimLightingMix = 0.30f;

        /// <summary>A cloth material counts as white when its base texture mean is this bright and this neutral.</summary>
        public const float WhiteClothMinLuminance = 0.55f;
        public const float WhiteClothMaxChroma = 0.12f;

        private static readonly Dictionary<Texture, Color> TextureMeans = new Dictionary<Texture, Color>();

        /// <summary>False turns every outline off: the speckle diagnostic (<c>-vcOutlines off</c>).</summary>
        public static bool OutlinesEnabled = true;

        public enum OutlineClass
        {
            None,
            FaceSkin,
            Hair,
            Clothes,
        }

        /// <summary>The shade class: decides which shade tint (and which shading shift) a material gets.</summary>
        public enum ShadeClass
        {
            Other,
            Skin,
            WhiteCloth,
            Hair,
        }

        /// <summary>Returns a copy of <paramref name="source"/> carrying the MToon look.</summary>
        public static Material Apply(Material source)
        {
            var material = new Material(source) { name = source.name };
            if (source.shader == null || source.shader.name != MToon10ShaderName)
            {
                return material;
            }

            var shade = Shade(source);
            material.SetColor("_ShadeColor", shade);
            material.SetFloat("_ShadingToonyFactor", ShadingToony);
            material.SetFloat("_ShadingShiftFactor", ShadingShift(ClassifyShade(source)));
            material.SetColor("_MatcapColor", Color.black);
            material.SetTexture("_MatcapTex", null);
            ApplyRim(material, source);
            ApplyOutline(material, source, shade);
            new MToonValidator(material).Validate();
            return material;
        }

        /// <summary>The shade colour this material gets under the look (sRGB).</summary>
        public static Color Shade(Material source)
        {
            var shade = source.GetColor("_ShadeColor");
            switch (ClassifyShade(source))
            {
                case ShadeClass.Skin:
                    return TintedShade(shade, SkinShadeTint);
                case ShadeClass.WhiteCloth:
                    return TintedShade(shade, WhiteClothShadeTint);
                case ShadeClass.Hair:
                    return HairShade(shade, source.GetColor("_Color"));
                default:
                    return TintedShade(shade, FallbackShadeTint);
            }
        }

        /// <summary>The shade colour with <paramref name="tint"/> at the source shade colour's lightness.</summary>
        public static Color TintedShade(Color shade, Color tint)
        {
            var shadeLuminance = Luminance(shade);
            var tintLuminance = Luminance(tint);
            return new Color(
                Mathf.Min(1f, shadeLuminance * tint.r / tintLuminance),
                Mathf.Min(1f, shadeLuminance * tint.g / tintLuminance),
                Mathf.Min(1f, shadeLuminance * tint.b / tintLuminance),
                shade.a);
        }

        /// <summary>
        /// Hair shade: a darker, richer version of the material's own colour. The base colour factor
        /// carries that colour for VRM 1.0 avatars; when the factor is white the colour lives in the
        /// texture and the material's own shade colour is the colour reference instead.
        /// </summary>
        public static Color HairShade(Color shade, Color baseColor)
        {
            var reference = Chroma(baseColor) < 0.05f && Luminance(baseColor) > 0.85f ? shade : baseColor;
            return DarkerRicher(reference);
        }

        /// <summary>Keeps the hue, scales the value by <see cref="HairShadeDarken"/> and the saturation by <see cref="HairShadeSaturate"/>.</summary>
        public static Color DarkerRicher(Color colour)
        {
            var max = Mathf.Max(colour.r, Mathf.Max(colour.g, colour.b));
            var min = Mathf.Min(colour.r, Mathf.Min(colour.g, colour.b));
            if (max <= 0f)
            {
                return colour;
            }

            var value = max * HairShadeDarken;
            var saturation = Mathf.Clamp01((max - min) / max * HairShadeSaturate);
            var newMin = value * (1f - saturation);
            var spread = max - min;
            if (spread <= 0.00001f)
            {
                // Neutral colour (a grey or white hair): there is no saturation to raise.
                return new Color(value, value, value, colour.a);
            }

            var scale = (value - newMin) / spread;
            return new Color(
                newMin + (colour.r - min) * scale,
                newMin + (colour.g - min) * scale,
                newMin + (colour.b - min) * scale,
                colour.a);
        }

        /// <summary>
        /// Which shade class a material belongs to. Hair by name; skin / face by name (face, skin or
        /// body); white / low-saturation cloth when the name marks cloth (cloth, huku, wear,
        /// onepiece) and the material's base colour is bright and near-neutral; everything else is
        /// the fallback class.
        /// </summary>
        public static ShadeClass ClassifyShade(Material source)
        {
            var name = source.name.ToLowerInvariant();
            if (name.Contains("hair"))
            {
                return ShadeClass.Hair;
            }

            if (name.Contains("face") || name.Contains("skin") || name.Contains("body"))
            {
                return ShadeClass.Skin;
            }

            if (IsClothName(name) && IsWhiteCloth(source))
            {
                return ShadeClass.WhiteCloth;
            }

            return ShadeClass.Other;
        }

        public static float ShadingShift(ShadeClass shadeClass)
        {
            switch (shadeClass)
            {
                case ShadeClass.Skin:
                    return SkinShadingShift;
                case ShadeClass.Hair:
                    return HairShadingShift;
                case ShadeClass.WhiteCloth:
                    return WhiteClothShadingShift;
                default:
                    return FallbackShadingShift;
            }
        }

        /// <summary>
        /// The MToon forward-base shade term, 1 = lit and 0 = shade, as the shader computes it:
        /// mtoon_linearstep(-1 + toony, 1 - toony, dotNL + shift). The shading shift texture and the
        /// cast shadow are not part of this term.
        /// </summary>
        public static float ShadeFactor(float dotNL, float toony, float shift)
        {
            var start = -1f + toony;
            var end = 1f - toony;
            return Mathf.Clamp01((dotNL + shift - start) / (end - start));
        }

        public static OutlineClass Classify(Material source)
        {
            var name = source.name.ToLowerInvariant();
            var alphaMode = source.HasProperty("_AlphaMode") ? (int)source.GetFloat("_AlphaMode") : 0;
            if (alphaMode == 2)
            {
                return OutlineClass.None;
            }

            if (name.Contains("eye") || name.Contains("brow") || name.Contains("lash") ||
                name.Contains("line") || name.Contains("mouth") || name.Contains("robo_face"))
            {
                return OutlineClass.None;
            }

            if (name.Contains("hair"))
            {
                return OutlineClass.Hair;
            }

            if (name.Contains("face") || name.Contains("skin") || name.Contains("body"))
            {
                return OutlineClass.FaceSkin;
            }

            return OutlineClass.Clothes;
        }

        public static float OutlineWidth(OutlineClass outlineClass)
        {
            switch (outlineClass)
            {
                case OutlineClass.FaceSkin:
                    return FaceSkinOutlineWidth;
                case OutlineClass.Hair:
                    return HairOutlineWidth;
                case OutlineClass.Clothes:
                    return ClothesOutlineWidth;
                default:
                    return 0f;
            }
        }

        /// <summary>The ink of an already applied shade colour: the shade darkened, never pure black.</summary>
        public static Color Ink(Color shade)
        {
            return new Color(shade.r * InkDarken, shade.g * InkDarken, shade.b * InkDarken, 1f);
        }

        /// <summary>The ink this material's outline gets: its own applied shade colour darkened.</summary>
        public static Color OutlineInk(Material source)
        {
            return Ink(Shade(source));
        }

        /// <summary>Whether the rim light is on for <paramref name="source"/> (hair and clothes, never the face).</summary>
        public static bool RimEnabled(Material source)
        {
            var outlineClass = Classify(source);
            return outlineClass == OutlineClass.Hair || outlineClass == OutlineClass.Clothes;
        }

        /// <summary>One-line record of what the look changed on <paramref name="source"/>.</summary>
        public static string Describe(Material source)
        {
            var shade = source.GetColor("_ShadeColor");
            var applied = Shade(source);
            var shadeClass = ClassifyShade(source);
            var outlineClass = Classify(source);
            var note = string.Format(
                CultureInfo.InvariantCulture,
                "class {0}; shade ({1:0.00}, {2:0.00}, {3:0.00}) -> ({4:0.00}, {5:0.00}, {6:0.00}); toony {7:0.00}, shift {8:0.00}; matcap off; {9}; {10}",
                ShadeClassName(shadeClass),
                shade.r,
                shade.g,
                shade.b,
                applied.r,
                applied.g,
                applied.b,
                ShadingToony,
                ShadingShift(shadeClass),
                RimEnabled(source)
                    ? string.Format(CultureInfo.InvariantCulture, "rim ({0:0.00}, {1:0.00}, {2:0.00}) fresnel {3:0.0} mix {4:0.00}", RimColor.r, RimColor.g, RimColor.b, RimFresnelPower, RimLightingMix)
                    : "rim off",
                outlineClass == OutlineClass.None
                    ? "no outline (eye / facial decal / alpha-blended)"
                    : string.Format(
                        CultureInfo.InvariantCulture,
                        "outline world {0:0.00} mm, ink ({1:0.00}, {2:0.00}, {3:0.00}), lighting mix 0",
                        OutlineWidth(outlineClass) * 1000f,
                        Ink(applied).r,
                        Ink(applied).g,
                        Ink(applied).b));
            if (IsClothName(source.name.ToLowerInvariant()))
            {
                var mean = BaseColourMean(source);
                note += string.Format(
                    CultureInfo.InvariantCulture,
                    "; cloth base mean ({0:0.00}, {1:0.00}, {2:0.00}) luminance {3:0.00} chroma {4:0.00}",
                    mean.r,
                    mean.g,
                    mean.b,
                    Luminance(mean),
                    Chroma(mean));
            }

            return note;
        }

        /// <summary>The look as one sentence, recorded at the top of the sequence report.</summary>
        public static string DescribePolicy()
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "shade per class: skin/face peach-pink sRGB ({0:0.00}, {1:0.00}, {2:0.00}), white/low-saturation cloth light lavender-blue ({3:0.00}, {4:0.00}, {5:0.00}), both at the material's own shade lightness, hair a darker richer version of its own colour (value x {6:0.00}, saturation x {7:0.00}), other the previous lavender tint ({8:0.00}, {9:0.00}, {10:0.00}); shading toony {11:0.00} with shift skin {12:0.00}, white cloth {13:0.00}, hair {14:0.00}, other {15:0.00}; matcap off; parametric rim ({16:0.00}, {17:0.00}, {18:0.00}) fresnel {19:0.0} lighting mix {20:0.00} on hair and clothes only (never the face); thin world-coordinate ink outlines (lighting mix 0) in the material's own shade colour x {21:0.00}: face/skin {22:0.00} mm, hair {23:0.00} mm, clothes {24:0.00} mm; no outline on alpha-blended decals and eye / brow / lash / eyeline / mouth / robo_face materials; cloth classification: name marks cloth (cloth, huku, wear, onepiece) and base texture mean luminance >= {25:0.00} with chroma <= {26:0.00}",
                SkinShadeTint.r,
                SkinShadeTint.g,
                SkinShadeTint.b,
                WhiteClothShadeTint.r,
                WhiteClothShadeTint.g,
                WhiteClothShadeTint.b,
                HairShadeDarken,
                HairShadeSaturate,
                FallbackShadeTint.r,
                FallbackShadeTint.g,
                FallbackShadeTint.b,
                ShadingToony,
                SkinShadingShift,
                WhiteClothShadingShift,
                HairShadingShift,
                FallbackShadingShift,
                RimColor.r,
                RimColor.g,
                RimColor.b,
                RimFresnelPower,
                RimLightingMix,
                InkDarken,
                FaceSkinOutlineWidth * 1000f,
                HairOutlineWidth * 1000f,
                ClothesOutlineWidth * 1000f,
                WhiteClothMinLuminance,
                WhiteClothMaxChroma);
        }

        public static string ShadeClassName(ShadeClass shadeClass)
        {
            switch (shadeClass)
            {
                case ShadeClass.Skin:
                    return "skin";
                case ShadeClass.WhiteCloth:
                    return "white-cloth";
                case ShadeClass.Hair:
                    return "hair";
                default:
                    return "other";
            }
        }

        private static bool IsClothName(string name)
        {
            return name.Contains("cloth") || name.Contains("huku") || name.Contains("wear") || name.Contains("onepiece");
        }

        /// <summary>Whether a cloth material is white / low-saturation: its base colour is bright and near-neutral.</summary>
        private static bool IsWhiteCloth(Material source)
        {
            var mean = BaseColourMean(source);
            return Luminance(mean) >= WhiteClothMinLuminance && Chroma(mean) <= WhiteClothMaxChroma;
        }

        /// <summary>
        /// The mean colour (sRGB) of the material's base colour: the main texture's mean texel colour
        /// times the base colour factor, or the base colour factor alone when the texture cannot be
        /// read. A material whose texture cannot be read falls back to its own shade colour for the
        /// whiteness test.
        /// </summary>
        public static Color BaseColourMean(Material source)
        {
            var factor = source.HasProperty("_Color") ? source.GetColor("_Color") : Color.white;
            var main = source.GetTexture("_MainTex") as Texture2D;
            if (main == null || !main.isReadable)
            {
                return factor;
            }

            var mean = TextureMean(main);
            return new Color(mean.r * factor.r, mean.g * factor.g, mean.b * factor.b, 1f);
        }

        private static Color TextureMean(Texture2D texture)
        {
            if (TextureMeans.TryGetValue(texture, out var cached))
            {
                return cached;
            }

            var mean = Color.white;
            try
            {
                var pixels = texture.GetPixels32();
                var step = Mathf.Max(1, pixels.Length / 4096);
                var r = 0.0;
                var g = 0.0;
                var b = 0.0;
                var weightSum = 0.0;
                for (var i = 0; i < pixels.Length; i += step)
                {
                    var pixel = pixels[i];
                    var weight = pixel.a / 255.0;
                    if (weight <= 0.0)
                    {
                        continue;
                    }

                    r += pixel.r * weight;
                    g += pixel.g * weight;
                    b += pixel.b * weight;
                    weightSum += weight;
                }

                if (weightSum > 0.0)
                {
                    mean = new Color((float)(r / weightSum / 255.0), (float)(g / weightSum / 255.0), (float)(b / weightSum / 255.0), 1f);
                }
            }
            catch (Exception)
            {
                mean = Color.white;
            }

            TextureMeans[texture] = mean;
            return mean;
        }

        private static void ApplyRim(Material material, Material source)
        {
            material.SetTexture("_RimTex", null);
            if (!RimEnabled(source))
            {
                material.SetColor("_RimColor", Color.black);
                return;
            }

            material.SetColor("_RimColor", RimColor);
            material.SetFloat("_RimFresnelPower", RimFresnelPower);
            material.SetFloat("_RimLift", 0f);
            material.SetFloat("_RimLightingMix", RimLightingMix);
        }

        private static void ApplyOutline(Material material, Material source, Color shade)
        {
            var outlineClass = Classify(source);
            material.SetTexture("_OutlineWidthTex", null);
            if (outlineClass == OutlineClass.None || !OutlinesEnabled)
            {
                material.SetInt("_OutlineWidthMode", (int)MToon10OutlineMode.None);
                material.SetFloat("_OutlineWidth", 0f);
                return;
            }

            material.SetInt("_OutlineWidthMode", (int)MToon10OutlineMode.World);
            material.SetFloat("_OutlineWidth", OutlineWidth(outlineClass));
            material.SetColor("_OutlineColor", Ink(shade));
            material.SetFloat("_OutlineLightingMix", 0f);
        }

        private static float Luminance(Color color)
        {
            return 0.2126f * color.r + 0.7152f * color.g + 0.0722f * color.b;
        }

        private static float Chroma(Color color)
        {
            return Mathf.Max(color.r, Mathf.Max(color.g, color.b)) - Mathf.Min(color.r, Mathf.Min(color.g, color.b));
        }
    }
}
