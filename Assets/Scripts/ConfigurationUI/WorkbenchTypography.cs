using System;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace ConfigurationUI
{
    /// <summary>One native signed-distance font family with stem hinting and OpenType kerning, shared across views.</summary>
    public static class WorkbenchTypography
    {
        private const string PrewarmedGlyphs = "éβ°×−–—→←↑↓↗↘…·•●λθκμ±≤≥✓⌘ಕನ್ನಡಿ";
        private static FontAsset regular, semibold;

        public static void Apply(VisualElement root)
        {
            if (root == null) return;
            if (regular == null || semibold == null)
            {
                regular = Create("Inter-Regular");
                semibold = Create("Inter-SemiBold");
                if (regular != null && semibold != null)
                    regular.fontWeightTable[7] = new FontWeightPair { regularTypeface = semibold, italicTypeface = semibold };
            }
            if (regular != null)
                root.style.unityFontDefinition = new FontDefinition { fontAsset = regular };
        }

        private static FontAsset Create(string file)
        {
            var source = Resources.Load<Font>("ConfigurationUI/Fonts/" + file);
            if (source == null) return null;
            var asset = FontAsset.CreateFontAsset(
                source,
                56,
                6,
                GlyphRenderMode.SDFAA_HINTED,
                1024,
                1024,
                AtlasPopulationMode.Dynamic,
                true);
            asset.name = "MATREX " + file + " SDF";
            // Retain the face's OpenType positioning (GPOS kern) when dynamic glyphs
            // are added later (file names and participant labels included).
            asset.getFontFeatures = true;
            // TextCore defaults to 7% extra synthetic-bold spacing. We provide
            // the real semibold face, so keep its designed advances instead.
            asset.regularStyleSpacing = 0;
            asset.boldStyleSpacing = 0;
            // Warm common ASCII, scientific units, and UI arrows once in both weights;
            // input-specific Unicode is added dynamically.
            var sb = new System.Text.StringBuilder(160);
            for (int c = 32; c < 127; c++) sb.Append((char)c);
            sb.Append(PrewarmedGlyphs);
            asset.TryAddCharacters(sb.ToString(), out _, true);
            return asset;
        }
    }
}
