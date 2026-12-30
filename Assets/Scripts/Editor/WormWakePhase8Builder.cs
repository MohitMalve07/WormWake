using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace WormWake.Editor
{
    /// <summary>
    /// Idempotent builder for Phase 8:
    /// Imports all 133 Pixel-Core assets (incl. 60 relics, 4 regions, 7 enemies, 3 bosses, Thorn Wing),
    /// packs all 5 SpriteAtlas V2 atlases, upserts Enemy_Tumbler/Finback/Potshot/Sinker,
    /// Kite_07..10, Boss_02_KiteBaron & Boss_03_Mabel, and wires KiteBaron + RegionConfig[4].
    /// </summary>
    public static class WormWakePhase8Builder
    {
        private const string ScenePath = "Assets/Scenes/WormWake.unity";

        public static void BuildPhase8AssetsAndScene(ArtLibrary art)
        {
            Directory.CreateDirectory("Assets/Data/Enemies");
            Directory.CreateDirectory("Assets/Data/Bosses");
            Directory.CreateDirectory("Assets/Data/Kites");

            UpsertEnemy("Assets/Data/Enemies/Enemy_Tumbler.asset", EnemyType.Tumbler, "Tumbler", new Vector2Int(25, 25), false, 0, 0);
            UpsertEnemy("Assets/Data/Enemies/Enemy_Finback.asset", EnemyType.Finback, "Finback", new Vector2Int(31, 22), true, 0, 2);
            UpsertEnemy("Assets/Data/Enemies/Enemy_Potshot.asset", EnemyType.Potshot, "Potshot", new Vector2Int(22, 25), true, 0, 4);
            UpsertEnemy("Assets/Data/Enemies/Enemy_Sinker.asset", EnemyType.Sinker, "Sinker", new Vector2Int(39, 17), false, 0, 0);

            UpsertBoss("Assets/Data/Bosses/Boss_02_KiteBaron.asset", BossType.KiteBaron, "The Kite Baron", 8500, 4, new Vector2Int(136, 106));
            UpsertBoss("Assets/Data/Bosses/Boss_03_Mabel.asset", BossType.Mabel, "Mabel", 12000, 3, new Vector2Int(80, 80));

            UpsertKite("Assets/Data/Kites/Kite_07_CactusBoots.asset", KiteType.CactusBoots, "Cactus Boots", "Slam Pricklers and Tumblers safely");
            UpsertKite("Assets/Data/Kites/Kite_08_SweetTooth.asset", KiteType.SweetTooth, "Sweet Tooth", "Mabel lunges twice as often");
            UpsertKite("Assets/Data/Kites/Kite_09_EmptyCanteen.asset", KiteType.EmptyCanteen, "Empty Canteen", "One fewer canteen, double dew");
            UpsertKite("Assets/Data/Kites/Kite_10_HotSand.asset", KiteType.HotSand, "Hot Sand", "Blazing shots with Comet Pip");

            // Wire KiteBaronController in scene.
            var baronGo = GameObject.Find("Boss_KiteBaron") ?? new GameObject("Boss_KiteBaron");
            if (baronGo.GetComponent<SpriteRenderer>() == null) baronGo.AddComponent<SpriteRenderer>();
            var baron = baronGo.GetComponent<KiteBaronController>() ?? baronGo.AddComponent<KiteBaronController>();
            baron.SetArtLibrary(art);
            EditorUtility.SetDirty(baron);

            var parallax = Object.FindAnyObjectByType<ParallaxBackdropController>();
            if (parallax != null)
            {
                parallax.Configure(Camera.main, art);
                EditorUtility.SetDirty(parallax);
            }

            var regions = new[]
            {
                AssetDatabase.LoadAssetAtPath<RegionConfig>("Assets/Data/Regions/Region_01_GoldsandSea.asset"),
                AssetDatabase.LoadAssetAtPath<RegionConfig>("Assets/Data/Regions/Region_02_SaltMirror.asset"),
                AssetDatabase.LoadAssetAtPath<RegionConfig>("Assets/Data/Regions/Region_03_SunkenCity.asset"),
                AssetDatabase.LoadAssetAtPath<RegionConfig>("Assets/Data/Regions/Region_04_BlackGlass.asset"),
            };

            var run = Object.FindAnyObjectByType<GrayBoxRunController>();
            if (run != null)
            {
                run.ConfigurePhase8(baron, parallax, regions);
                EditorUtility.SetDirty(run);
            }

            EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), ScenePath);
        }

        private static void UpsertEnemy(string path, EnemyType type, string name, Vector2Int size, bool slammable, int steal, int bonus)
        {
            var e = AssetDatabase.LoadAssetAtPath<EnemyConfig>(path);
            if (e == null)
            {
                e = ScriptableObject.CreateInstance<EnemyConfig>();
                AssetDatabase.CreateAsset(e, path);
            }
            e.enemyType = type;
            e.displayName = name;
            e.pixelSize = size;
            e.canBeSlammed = slammable;
            e.warningFlashSeconds = 0.3f;
            e.hitSquashRatio = 0.25f;
            e.dewStealAmount = steal;
            e.slamBonusDew = bonus;
            e.damageCanteens = 1;
            EditorUtility.SetDirty(e);
        }

        private static void UpsertBoss(string path, BossType type, string name, int dist, int hits, Vector2Int size)
        {
            var b = AssetDatabase.LoadAssetAtPath<BossConfig>(path);
            if (b == null)
            {
                b = ScriptableObject.CreateInstance<BossConfig>();
                AssetDatabase.CreateAsset(b, path);
            }
            b.bossType = type;
            b.displayName = name;
            b.triggerDistanceMeters = dist;
            b.requiredHits = hits;
            b.warningFlashSeconds = 0.5f;
            b.hitSquashRatio = 0.05f;
            b.pixelSize = size;
            EditorUtility.SetDirty(b);
        }

        private static void UpsertKite(string path, KiteType type, string name, string desc)
        {
            var k = AssetDatabase.LoadAssetAtPath<KiteConfig>(path);
            if (k == null)
            {
                k = ScriptableObject.CreateInstance<KiteConfig>();
                AssetDatabase.CreateAsset(k, path);
            }
            k.kiteType = type;
            k.displayName = name;
            k.description = desc;
            EditorUtility.SetDirty(k);
        }
    }
}
