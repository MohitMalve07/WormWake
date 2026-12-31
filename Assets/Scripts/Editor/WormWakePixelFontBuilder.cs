using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TextCore;

namespace WormWake.Editor
{
    /// <summary>
    /// Builds the TextMeshPro pixel fonts from the drawn glyph sheets and puts them on every label in the open scene.
    /// </summary>
    public static class WormWakePixelFontBuilder
    {
        public const string FontFolder = "Assets/Data/UI";
        private const string SheetFolder = "Assets/Art/UI";
        private const int PointSize = 10;

        [Serializable] private class Sheet { public Entry[] glyphs; }
        [Serializable] private class Entry { public string font; public bool outlined; public int code, x, y, w, h, bearingX, bearingY, advance; }

        [MenuItem("WormWake/UI/Rebuild Pixel Fonts And Apply To Scene")]
        public static void RebuildAndApply()
        {
            BuildFonts();
            ApplyToOpenScene();
        }

        public static void BuildFonts()
        {
            var sheet = JsonUtility.FromJson<Sheet>(File.ReadAllText($"{SheetFolder}/pixel_font.json"));
            foreach (var group in sheet.glyphs.GroupBy(g => (g.font, g.outlined)))
                BuildFont(group.Key.font, group.Key.outlined, group.ToList());

            var settings = new SerializedObject(TMP_Settings.instance);
            settings.FindProperty("m_defaultFontAsset").objectReferenceValue = Load(small: false, outlined: true);
            settings.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        public static TMP_FontAsset Load(bool small, bool outlined) => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath(small ? "ui_font_pixel_small" : "ui_font_pixel", outlined));

        private static string FontPath(string sheet, bool outlined) =>
            $"{FontFolder}/{(sheet.EndsWith("small") ? "PixelFontSmall" : "PixelFont")}{(outlined ? "Outlined" : "Plain")}.asset";

        private static void BuildFont(string sheet, bool outlined, List<Entry> entries)
        {
            string path = FontPath(sheet, outlined);
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{SheetFolder}/{sheet}.png");
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (font == null)
            {
                font = ScriptableObject.CreateInstance<TMP_FontAsset>();
                AssetDatabase.CreateAsset(font, path);
                var created = new Material(Shader.Find("WormWake/PixelFont")) { name = Path.GetFileNameWithoutExtension(path) + " Material" };
                AssetDatabase.AddObjectToAsset(created, font);
                font.material = created;
            }
            font.material.mainTexture = texture;

            int cap = entries.First(e => e.code == 'H').h - (outlined ? 2 : 0);
            font.faceInfo = new FaceInfo
            {
                familyName = "WormWake", styleName = sheet, pointSize = PointSize, scale = 1f, lineHeight = cap + 3,
                ascentLine = cap, capLine = cap, meanLine = cap, baseline = 0, descentLine = 0,
            };

            // Small letters use the capital glyphs, long dashes use the hyphen.
            var codes = entries.ToDictionary(e => (uint)e.code, e => e);
            for (char c = 'a'; c <= 'z'; c++) codes[c] = codes[char.ToUpperInvariant(c)];
            codes[0x2014] = codes[0x2013] = codes['-'];
            codes[0x2019] = codes['\''];

            font.glyphTable.Clear();
            font.characterTable.Clear();
            var space = new Glyph(1, new GlyphMetrics(0, 0, 0, 0, cap == 7 ? 4 : 3), new GlyphRect(0, 0, 0, 0), 1f, 0);
            font.glyphTable.Add(space);
            font.characterTable.Add(new TMP_Character(' ', space));
            foreach (var pair in codes)
            {
                Entry e = pair.Value;
                var glyph = new Glyph((uint)font.glyphTable.Count + 1, new GlyphMetrics(e.w, e.h, e.bearingX, e.bearingY, e.advance), new GlyphRect(e.x, e.y, e.w, e.h), 1f, 0);
                font.glyphTable.Add(glyph);
                font.characterTable.Add(new TMP_Character(pair.Key, glyph));
            }

            var so = new SerializedObject(font);
            so.FindProperty("m_Version").stringValue = "1.1.0";
            so.FindProperty("m_AtlasPopulationMode").intValue = (int)AtlasPopulationMode.Static;
            so.FindProperty("m_AtlasWidth").intValue = texture.width;
            so.FindProperty("m_AtlasHeight").intValue = texture.height;
            so.FindProperty("m_AtlasPadding").intValue = 1;
            so.FindProperty("m_AtlasRenderMode").intValue = (int)UnityEngine.TextCore.LowLevel.GlyphRenderMode.RASTER;
            var textures = so.FindProperty("m_AtlasTextures");
            textures.arraySize = 1;
            textures.GetArrayElementAtIndex(0).objectReferenceValue = texture;
            so.ApplyModifiedPropertiesWithoutUndo();
            font.ReadFontAssetDefinition();
            EditorUtility.SetDirty(font);
            EditorUtility.SetDirty(font.material);
        }

        public static void ApplyToOpenScene()
        {
            foreach (var text in UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include))
            {
                // Dark labels sit on bright buttons, where an outline would only smear them.
                bool outlined = text.color.maxColorComponent > 0.3f;
                var pixel = text.GetComponent<PixelText>();
                int scale = text.fontSize >= 34f ? 3 : text.fontSize >= 21f ? 2 : 1;
                if (pixel == null) pixel = text.gameObject.AddComponent<PixelText>();
                else scale = new SerializedObject(pixel).FindProperty("maxScale").intValue;
                text.font = Load(small: false, outlined);
                text.fontSharedMaterial = text.font.material;
                pixel.Configure(Load(small: false, outlined), Load(small: true, outlined), scale);
                EditorUtility.SetDirty(text);
                EditorUtility.SetDirty(pixel);
            }
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }
    }
}
