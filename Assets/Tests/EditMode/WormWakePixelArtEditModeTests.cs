using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace WormWake.Tests
{
    /// <summary>Guards the pixel grid: one pixel size, whole-pixel pivots, and only Mirage colors on screen.</summary>
    public class WormWakePixelArtEditModeTests
    {
        [Test]
        public void EverySprite_IsPointFiltered16PpuWithAWholePixelPivot()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Art" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.AreEqual(FilterMode.Point, importer.filterMode, path);
                Assert.IsFalse(importer.mipmapEnabled, path);
                Assert.AreEqual(TextureImporterCompression.Uncompressed, importer.textureCompression, path);
                foreach (var sprite in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>())
                {
                    Assert.AreEqual(16f, sprite.pixelsPerUnit, path);
                    Assert.AreEqual(Mathf.Round(sprite.pivot.x), sprite.pivot.x, 0.001f, sprite.name);
                    Assert.AreEqual(Mathf.Round(sprite.pivot.y), sprite.pivot.y, 0.001f, sprite.name);
                }
            }
        }

        [Test]
        public void EveryLabel_UsesThePixelFontWithAllItsLetters()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/WormWake.unity", OpenSceneMode.Single);
            var labels = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<TMP_Text>(true)).ToArray();
            Assert.Greater(labels.Length, 100);
            foreach (var label in labels)
            {
                Assert.IsNotNull(label.GetComponent<PixelText>(), label.name);
                StringAssert.StartsWith("PixelFont", label.font.name, label.name);
                Assert.AreEqual(0f, label.fontSize % (label.font.faceInfo.pointSize * PixelText.UnitsPerPixel), 0.001f, label.name);
            }

            foreach (string guid in AssetDatabase.FindAssets("PixelFont t:TMP_FontAsset", new[] { "Assets/Data/UI" }))
            {
                var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guid));
                foreach (char ch in "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 !?.,:'+-/%&()[]<>#*=_\u2014")
                    Assert.IsTrue(font.characterLookupTable.ContainsKey(ch), $"{font.name} lacks '{ch}'");
            }
        }

        [Test]
        public void EveryControl_WearsTheUiKitAndIsBigEnoughToTouch()
        {
            const float minTouch = 34f * PixelText.UnitsPerPixel; // Art Bible: at least 34 px high.
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/WormWake.unity", OpenSceneMode.Single);
            var controls = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Selectable>(true)).ToArray();
            Assert.Greater(controls.Length, 30);
            foreach (var control in controls)
            {
                string label = control.transform.parent.name + "/" + control.name;
                var size = ((RectTransform)control.transform).rect.size;
                Assert.GreaterOrEqual(size.y, minTouch, label);
                Assert.GreaterOrEqual(size.x, minTouch, label);
                if (control is Slider || control.name.StartsWith("RelicSlot")) continue;

                Sprite face = control.GetComponent<Image>().sprite, off = control.spriteState.disabledSprite;
                StringAssert.StartsWith("ui_button_", face.name, label);
                Assert.AreEqual(face.name.Replace("_01", "_03"), off.name, label);
                var press = new SerializedObject(control.GetComponent<UIButtonFeedback>());
                Assert.AreEqual(face, press.FindProperty("normalSprite").objectReferenceValue, label);
                Assert.AreEqual(face.name.Replace("_01", "_02"), press.FindProperty("pressedSprite").objectReferenceValue.name, label);
            }

            var art = AssetDatabase.LoadAssetAtPath<ArtLibrary>("Assets/Data/ArtLibrary.asset");
            Assert.AreEqual(System.Enum.GetValues(typeof(UiIcon)).Length, art.uiIcons.Length);
            Assert.IsNotNull(art.uiSilhouette);
        }

        [Test]
        public void PixelText_PicksTheBiggestSizeThatFits()
        {
            TMP_FontAsset big = Load("PixelFontOutlined"), small = Load("PixelFontSmallOutlined");
            var go = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(PixelText));
            try
            {
                var text = go.GetComponent<TextMeshProUGUI>();
                var pixel = go.GetComponent<PixelText>();
                pixel.Configure(big, small, 3);
                void Expect(string value, float width, float height, TMP_FontAsset font, int scale)
                {
                    text.rectTransform.sizeDelta = new Vector2(width, height);
                    text.text = value;
                    pixel.Fit();
                    Assert.AreEqual(font, text.font, value);
                    Assert.AreEqual(20f * scale, text.fontSize, value);
                }

                // "HELLO" is 5 letters of 6 pixels less the last gap: 29 pixels, 58 units.
                Expect("HELLO", 58f * 3f, 60f, big, 3);
                Expect("HELLO", 58f * 3f - 2f, 60f, big, 2);
                Expect("HELLO", 58f, 60f, big, 1);
                Expect("HELLO HELLO", 58f, 40f, big, 1);
                Expect("HELLO HELLO", 58f, 20f, small, 1);
            }
            finally { Object.DestroyImmediate(go); }

            static TMP_FontAsset Load(string name) => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>($"Assets/Data/UI/{name}.asset");
        }

        [Test]
        public void Sand_UsesOnlyMirageColorsOnWholePixels()
        {
            var camGo = new GameObject("Cam", typeof(Camera));
            var terrainGo = new GameObject("Terrain");
            var sandGo = new GameObject("Sand", typeof(MeshFilter), typeof(MeshRenderer));
            try
            {
                var terrain = terrainGo.AddComponent<DuneTerrainSystem>();
                var chunks = AssetDatabase.FindAssets("t:DuneChunkConfig", new[] { "Assets/Data/Chunks" })
                    .Select(g => AssetDatabase.LoadAssetAtPath<DuneChunkConfig>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
                terrain.Heightfield.Initialize(chunks, new SeededGeneratorRng(7));
                camGo.transform.position = WorldScale.MetersToWorld(250f, 96f, -10f);

                var sand = sandGo.AddComponent<DuneSandRenderer>();
                sand.Configure(terrain, null, camGo.GetComponent<Camera>());
                // The run count changes from place to place; a stale triangle logs an error, which fails the test.
                for (int x = 0; x < 250; x += 10)
                {
                    camGo.transform.position = WorldScale.MetersToWorld(x, 96f, -10f);
                    sand.RebuildMesh();
                }

                var mesh = sandGo.GetComponent<MeshFilter>().sharedMesh;
                Assert.Greater(mesh.vertexCount, 1000);
                foreach (var v in mesh.vertices)
                {
                    float x = v.x * 16f, y = v.y * 16f;
                    Assert.AreEqual(Mathf.Round(x), x, 0.01f);
                    Assert.AreEqual(Mathf.Round(y), y, 0.01f);
                }
                var palette = new HashSet<Color32>(Enumerable.Range(0, 32).Select(i => MiragePalette.GetColor32((MirageColor)i)));
                foreach (var c in mesh.colors.Distinct())
                    Assert.IsTrue(palette.Contains(c.gamma), $"Off-palette sand {(Color32)c.gamma}");
            }
            finally
            {
                Object.DestroyImmediate(sandGo);
                Object.DestroyImmediate(terrainGo);
                Object.DestroyImmediate(camGo);
            }
        }
    }
}
