using System.Globalization;
using UnityEngine;
using VRM10.MToon10;

namespace UnityVisualCheck.Editor
{
    /// <summary>
    /// The MToon look of the <c>mtoon</c> variant of the demo sequence (the second round of the
    /// shader comparison). Every VRM MToon10 material is copied and then adjusted:
    ///
    /// - the shade colour is re-tinted to a soft lavender (0.86, 0.84, 0.96) at the material's own
    ///   shade lightness, so shadowed areas are not plain grey and a dark material's shade stays
    ///   darker than its lit side;
    /// - the matcap / parametric rim highlight is switched off: the migrated VRM 0.x additive
    ///   sphere map becomes an MToon10 matcap with a white factor and lighting mix 1, which reads
    ///   as a pale warm fringe along the silhouette under the key light;
    /// - every solid part gets a thin, uniform, dark tinted ink outline in world coordinates
    ///   (fixed colour, lighting mix 0); alpha-blended decals and the eye / brow / lash / eyeline /
    ///   mouth materials keep no outline.
    ///
    /// Nothing here touches the validation render: the look is applied to the demo sequence's
    /// snapshot copy of a material, never to the loaded VRM asset. All colour values in this class
    /// are in sRGB, the space MToon10 stores its colour properties in (UniVRM's MToon10Context
    /// getters and setters read and write sRGB factors; the shader converts on upload).
    /// </summary>
    internal static class MToonLook
    {
        public const string MToon10ShaderName = "VRM10/MToon10";

        /// <summary>Soft lavender shade tint (sRGB) every shadowed side is tinted towards.</summary>
        public static readonly Color ShadeTint = new Color(0.86f, 0.84f, 0.96f, 1f);

        public const float FaceSkinOutlineWidth = 0.0005f;
        public const float HairOutlineWidth = 0.00075f;
        public const float ClothesOutlineWidth = 0.001f;

        public static readonly Color FaceSkinInk = new Color(0.22f, 0.13f, 0.14f, 1f);
        public static readonly Color HairInk = new Color(0.12f, 0.10f, 0.18f, 1f);
        public static readonly Color ClothesInk = new Color(0.14f, 0.11f, 0.16f, 1f);

        public enum OutlineClass
        {
            None,
            FaceSkin,
            Hair,
            Clothes,
        }

        /// <summary>Returns a copy of <paramref name="source"/> carrying the MToon look.</summary>
        public static Material Apply(Material source)
        {
            var material = new Material(source) { name = source.name };
            if (source.shader == null || source.shader.name != MToon10ShaderName)
            {
                return material;
            }

            material.SetColor("_ShadeColor", TintedShade(source.GetColor("_ShadeColor")));
            material.SetColor("_MatcapColor", Color.black);
            material.SetTexture("_MatcapTex", null);
            material.SetColor("_RimColor", Color.black);
            material.SetTexture("_RimTex", null);
            ApplyOutline(material, source);
            new MToonValidator(material).Validate();
            return material;
        }

        /// <summary>The shade colour with the lavender tint at the source shade colour's lightness.</summary>
        public static Color TintedShade(Color shade)
        {
            var shadeLuminance = Luminance(shade);
            var tintLuminance = Luminance(ShadeTint);
            return new Color(
                Mathf.Min(1f, shadeLuminance * ShadeTint.r / tintLuminance),
                Mathf.Min(1f, shadeLuminance * ShadeTint.g / tintLuminance),
                Mathf.Min(1f, shadeLuminance * ShadeTint.b / tintLuminance),
                shade.a);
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

        public static Color OutlineInk(OutlineClass outlineClass)
        {
            switch (outlineClass)
            {
                case OutlineClass.FaceSkin:
                    return FaceSkinInk;
                case OutlineClass.Hair:
                    return HairInk;
                default:
                    return ClothesInk;
            }
        }

        /// <summary>One-line record of what the look changed on <paramref name="source"/>.</summary>
        public static string Describe(Material source)
        {
            var shade = source.GetColor("_ShadeColor");
            var tinted = TintedShade(shade);
            var outlineClass = Classify(source);
            return string.Format(
                CultureInfo.InvariantCulture,
                "shade ({0:0.00}, {1:0.00}, {2:0.00}) -> ({3:0.00}, {4:0.00}, {5:0.00}); matcap off, rim off; {6}",
                shade.r,
                shade.g,
                shade.b,
                tinted.r,
                tinted.g,
                tinted.b,
                outlineClass == OutlineClass.None
                    ? "no outline (eye / facial decal / alpha-blended)"
                    : string.Format(
                        CultureInfo.InvariantCulture,
                        "outline world {0:0.00} mm, ink ({1:0.00}, {2:0.00}, {3:0.00}), lighting mix 0",
                        OutlineWidth(outlineClass) * 1000f,
                        OutlineInk(outlineClass).r,
                        OutlineInk(outlineClass).g,
                        OutlineInk(outlineClass).b));
        }

        /// <summary>The look as one sentence, recorded at the top of the sequence report.</summary>
        public static string DescribePolicy()
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "shade tint sRGB ({0:0.00}, {1:0.00}, {2:0.00}) at each material's own shade lightness; matcap and parametric rim off; thin dark tinted ink outlines in world coordinates, uniform width, fixed colour (lighting mix 0): face/skin {3:0.00} mm ({4:0.00}, {5:0.00}, {6:0.00}), hair {7:0.00} mm ({8:0.00}, {9:0.00}, {10:0.00}), clothes {11:0.00} mm ({12:0.00}, {13:0.00}, {14:0.00}); no outline on alpha-blended decals and eye / brow / lash / eyeline / mouth materials",
                ShadeTint.r,
                ShadeTint.g,
                ShadeTint.b,
                FaceSkinOutlineWidth * 1000f,
                FaceSkinInk.r,
                FaceSkinInk.g,
                FaceSkinInk.b,
                HairOutlineWidth * 1000f,
                HairInk.r,
                HairInk.g,
                HairInk.b,
                ClothesOutlineWidth * 1000f,
                ClothesInk.r,
                ClothesInk.g,
                ClothesInk.b);
        }

        private static void ApplyOutline(Material material, Material source)
        {
            var outlineClass = Classify(source);
            material.SetTexture("_OutlineWidthTex", null);
            if (outlineClass == OutlineClass.None)
            {
                material.SetInt("_OutlineWidthMode", (int)MToon10OutlineMode.None);
                material.SetFloat("_OutlineWidth", 0f);
                return;
            }

            material.SetInt("_OutlineWidthMode", (int)MToon10OutlineMode.World);
            material.SetFloat("_OutlineWidth", OutlineWidth(outlineClass));
            material.SetColor("_OutlineColor", OutlineInk(outlineClass));
            material.SetFloat("_OutlineLightingMix", 0f);
        }

        private static float Luminance(Color color)
        {
            return 0.2126f * color.r + 0.7152f * color.g + 0.0722f * color.b;
        }
    }
}
