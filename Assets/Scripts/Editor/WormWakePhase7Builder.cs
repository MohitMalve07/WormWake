using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace WormWake.Editor
{
    /// <summary>
    /// Idempotent builder for Phase 7:
    /// 7 Upgrades, 5 Boards, 60 Relics / 10 Museum Shelves (preserving 01..12 & 01..02),
    /// 10 Daily Bounties, RewardedAdManager, BestRunFlagMarker, Town Growth props,
    /// Peddler & Mabel Gift buttons, Dig Again, Tickle Revive, and 4 interactive modals.
    /// </summary>
    public static class WormWakePhase7Builder
    {
        private const string UpgradesDir = "Assets/Data/Upgrades";
        private const string BoardsDir = "Assets/Data/Boards";
        private const string RelicsDir = "Assets/Data/Relics";
        private const string ShelvesDir = "Assets/Data/Shelves";
        private const string BountiesDir = "Assets/Data/Bounties";
        private const string ShadowMatPath = "Assets/Data/UI/TMP_Mirage_Shadow.mat";
        private const string OutlineMatPath = "Assets/Data/UI/TMP_Mirage_Outline.mat";
        private const string ScenePath = "Assets/Scenes/WormWake.unity";

        public static void BuildPhase7AssetsAndScene(GameTuningConfig tuning, ArtLibrary art)
        {
            Directory.CreateDirectory(UpgradesDir);
            Directory.CreateDirectory(BoardsDir);
            Directory.CreateDirectory(RelicsDir);
            Directory.CreateDirectory(ShelvesDir);
            Directory.CreateDirectory(BountiesDir);

            var upgrades = CreateOrUpdateUpgrades();
            var boards = CreateOrUpdateBoards();
            var (allRelics, shelves) = CreateOrUpdate60RelicsAnd10Shelves();
            var bounties = CreateOrUpdateBounties();

            var font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF")
                ?? AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            var shadowMat = AssetDatabase.LoadAssetAtPath<Material>(ShadowMatPath);
            var outlineMat = AssetDatabase.LoadAssetAtPath<Material>(OutlineMatPath);

            var systems = GameObject.Find("Systems") ?? new GameObject("Systems");
            var ads = systems.GetComponent<RewardedAdManager>() ?? systems.AddComponent<RewardedAdManager>();
            var profile = systems.GetComponent<WormWakeProfileService>() ?? systems.AddComponent<WormWakeProfileService>();
            profile.ConfigurePhase7(upgrades, boards, allRelics, shelves, bounties);
            EditorUtility.SetDirty(profile);

            // Best-Run Flag marker in world space.
            var existingFlag = GameObject.Find("BestRunFlag");
            if (existingFlag == null) existingFlag = new GameObject("BestRunFlag");
            if (existingFlag.GetComponent<SpriteRenderer>() == null) existingFlag.AddComponent<SpriteRenderer>();
            var flag = existingFlag.GetComponent<BestRunFlagMarker>() ?? existingFlag.AddComponent<BestRunFlagMarker>();

            var run = Object.FindAnyObjectByType<GrayBoxRunController>();
            if (run != null)
            {
                run.ConfigurePhase7(flag, ads);
                EditorUtility.SetDirty(run);
            }

            var router = Object.FindAnyObjectByType<ScreenRouter>();
            var safeRt = GameObject.Find("SafeAreaRoot")?.GetComponent<RectTransform>();
            if (router == null || safeRt == null)
            {
                Debug.LogError("[WormWake] Phase 7 builder could not locate ScreenRouter or SafeAreaRoot.");
                return;
            }

            // 1. Upgrade Main Menu with Town Growth props, Peddler Crate ad button, and Mabel Gift button.
            WireMainMenuAdditions(router.MainMenu, art, ads, font, shadowMat);

            // 2. Replace Phase 5 preview SubPanelsRoot with interactive Phase 7 modals.
            var oldSub = GameObject.Find("SubPanelsRoot");
            if (oldSub != null) Object.DestroyImmediate(oldSub);
            var subPanels = BuildInteractiveSubPanels(safeRt, art, profile, ads, router, font, shadowMat);

            // 3. Upgrade Results card with Dig Again ad button & unlock/duplicate note.
            WireResultsAdditions(router.Results, art, ads, font, shadowMat);

            // 4. Add Tickle Revive modal.
            var existingTickle = GameObject.Find("TickleRevivePanel");
            if (existingTickle != null) Object.DestroyImmediate(existingTickle);
            var tickle = BuildTickleReviveModal(safeRt, art, font, shadowMat, outlineMat);

            // 5. Re-wire ScreenRouter.
            router.Configure(
                Object.FindAnyObjectByType<GameStateManager>(),
                run,
                profile,
                Object.FindAnyObjectByType<SurfCameraController>(),
                Object.FindAnyObjectByType<ScreenFlashController>(),
                Object.FindAnyObjectByType<ToastService>(),
                router.MainMenu,
                router.Hud,
                router.Pause,
                router.Results,
                router.Settings,
                subPanels);
            router.ConfigureTickleRevive(tickle);
            EditorUtility.SetDirty(router);

            subPanels.HideAll();
            tickle.Hide();
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), ScenePath);
        }

        private static UpgradeConfig[] CreateOrUpdateUpgrades()
        {
            var specs = new (string file, UpgradeType type, string name, int maxLv, int baseCost, float bonus, bool start, string unlock)[]
            {
                ("Upgrade_01_DewMagnet", UpgradeType.DewMagnet, "Dew Magnet", 4, 80, 6f, true, "Available at start"),
                ("Upgrade_02_PipsSlingshot", UpgradeType.PipsSlingshot, "Pip's Slingshot", 5, 80, 0.10f, true, "Available at start"),
                ("Upgrade_03_Canteens", UpgradeType.Canteens, "Canteens", 2, 300, 1f, true, "Available at start"),
                ("Upgrade_04_SlamPower", UpgradeType.SlamPower, "Slam Power", 4, 120, 10f, false, "5 slams in one run"),
                ("Upgrade_05_SoftKnees", UpgradeType.SoftKnees, "Soft Knees", 3, 140, 2f, false, "Reach Gale flow"),
                ("Upgrade_06_GustLift", UpgradeType.GustLift, "Gust Lift", 3, 140, 0.10f, false, "3 Gust saves in one run"),
                ("Upgrade_07_StickyBoots", UpgradeType.StickyBoots, "Sticky Boots", 4, 160, 0.5f, false, "Save 2 relics in one ride"),
            };

            var list = new UpgradeConfig[specs.Length];
            for (int i = 0; i < specs.Length; i++)
            {
                string path = $"{UpgradesDir}/{specs[i].file}.asset";
                var u = AssetDatabase.LoadAssetAtPath<UpgradeConfig>(path);
                if (u == null)
                {
                    u = ScriptableObject.CreateInstance<UpgradeConfig>();
                    AssetDatabase.CreateAsset(u, path);
                }
                u.upgradeType = specs[i].type;
                u.displayName = specs[i].name;
                u.maxLevel = specs[i].maxLv;
                u.baseCost = specs[i].baseCost;
                u.costMultiplier = 2f;
                u.bonusPerLevel = specs[i].bonus;
                u.unlockedAtStart = specs[i].start;
                u.unlockDescription = specs[i].unlock;
                EditorUtility.SetDirty(u);
                list[i] = u;
            }
            return list;
        }

        private static BoardConfig[] CreateOrUpdateBoards()
        {
            var specs = new (string file, BoardType type, string name, string desc, float grav, float slam, float accel, float cleanMult, float cleanDeg, float teethOverride, int canDelta, int canCap, string unlock)[]
            {
                ("Board_01_MabelsScale", BoardType.MabelsScale, "Mabel's Scale", "Balanced all-rounder", 1f, 1f, 1f, 1f, 0f, 0f, 0, 0, "Available at start"),
                ("Board_02_TeaTray", BoardType.TeaTray, "Tea Tray", "Floaty air, light slams", 0.84f, 0.72f, 1.08f, 1f, 2f, 0f, 0, 0, "Finish Kitchen shelf"),
                ("Board_03_ChurchDoor", BoardType.ChurchDoor, "Church Door", "Wide slams, slow accel", 1.16f, 1.45f, 0.86f, 1f, 0f, 0f, 0, 0, "Beat the Toll Crab"),
                ("Board_04_TuningFork", BoardType.TuningFork, "Tuning Fork", "2x clean boost, tight angle", 1f, 1f, 1f, 2f, -6f, 0f, 0, 0, "10 clean landings in a row"),
                ("Board_05_Crocodile", BoardType.Crocodile, "Crocodile", "Teeth at 90m, 2 canteens", 1.02f, 1.15f, 1.06f, 1.1f, 0f, 90f, -1, 2, "30s in Teeth in one run"),
            };

            var list = new BoardConfig[specs.Length];
            for (int i = 0; i < specs.Length; i++)
            {
                string path = $"{BoardsDir}/{specs[i].file}.asset";
                var b = AssetDatabase.LoadAssetAtPath<BoardConfig>(path);
                if (b == null)
                {
                    b = ScriptableObject.CreateInstance<BoardConfig>();
                    AssetDatabase.CreateAsset(b, path);
                }
                b.boardType = specs[i].type;
                b.displayName = specs[i].name;
                b.description = specs[i].desc;
                b.gravityScale = specs[i].grav;
                b.slamPowerScale = specs[i].slam;
                b.speedAccelScale = specs[i].accel;
                b.cleanBonusMultiplier = specs[i].cleanMult;
                b.cleanAngleDeltaDeg = specs[i].cleanDeg;
                b.teethDistanceOverrideMeters = specs[i].teethOverride;
                b.startingCanteensDelta = specs[i].canDelta;
                b.maxCanteensCap = specs[i].canCap;
                b.unlockDescription = specs[i].unlock;
                EditorUtility.SetDirty(b);
                list[i] = b;
            }
            return list;
        }

        private static (RelicConfig[] relics, MuseumShelfConfig[] shelves) CreateOrUpdate60RelicsAnd10Shelves()
        {
            var shelfDefs = new (string file, string id, string title, string category, string rewardDesc, string rewardId, int bonusDew, string propId, (string id, string name, int rarity, string joke)[] items)[]
            {
                ("Shelf_01_Shipwreck", "shelf_shipwreck", "Shipwreck", "shipwreck", "Sea Captain Scarf", "scarf_sea_captain", 100, "shipwreck_arch", new[]
                {
                    ("relic_anchor", "Anchor", 1, "Too heavy for Pip."),
                    ("relic_compass", "Compass", 1, "Points straight to lunch."),
                    ("relic_spyglass", "Spyglass", 2, "Mabel looks closer."),
                    ("relic_helm", "Ship Helm", 2, "No ship. Just sand."),
                    ("relic_bottle", "Bottle", 3, "Note says: keep surfing."),
                    ("relic_bell", "Brass Bell", 3, "Rings when sand gets loud."),
                }),
                ("Shelf_02_Kitchen", "shelf_kitchen", "Kitchen", "kitchen", "Tea Tray Board", "board_tea_tray", 120, "kitchen_stall", new[]
                {
                    ("relic_teapot", "Teapot", 1, "Teapot. Still warm."),
                    ("relic_kettle", "Kettle", 1, "Whistles at Gale speed."),
                    ("relic_ladle", "Ladle", 2, "Scoops dew, not soup."),
                    ("relic_mug", "Tin Mug", 2, "Dent shaped like Tavi."),
                    ("relic_clock", "Alarm Clock", 3, "Rings every lunge."),
                    ("relic_spoon", "Giant Spoon", 3, "Mabel denies eating it."),
                }),
                ("Shelf_03_Music", "shelf_music", "Music", "music", "Oasis Jam Song", "song_oasis_jam", 120, "music_stage", new[]
                {
                    ("relic_oud", "Mini Oud", 1, "Missing one worm string."),
                    ("relic_flute", "Reed Flute", 1, "Only plays in Gale."),
                    ("relic_drum", "Hand Drum", 2, "Still hums at 116 BPM."),
                    ("relic_maraca", "Gourd Shaker", 2, "Full of gold sand."),
                    ("relic_horn", "Brass Horn", 3, "Honks like Mabel."),
                    ("relic_cymbal", "Cymbal", 3, "Loudest relic ever."),
                }),
                ("Shelf_04_Royal", "shelf_royal", "Royal", "royal", "Gilded Scarf", "scarf_gilded", 140, "royal_banner", new[]
                {
                    ("relic_crown", "Tin Crown", 1, "Barely fits Pip."),
                    ("relic_scepter", "Scepter", 1, "Good for poking crabs."),
                    ("relic_goblet", "Goblet", 2, "Dew tastes fancier."),
                    ("relic_signet", "Signet Ring", 2, "Belonged to a camel."),
                    ("relic_brooch", "Sun Brooch", 3, "Brighter than noon."),
                    ("relic_throne_knob", "Throne Knob", 3, "Leftover from a lounge."),
                }),
                ("Shelf_05_Toys", "shelf_toys", "Toys", "toys", "Confetti Scarf", "scarf_confetti", 120, "toy_cart", new[]
                {
                    ("relic_top", "Spinning Top", 1, "Spins on dune crests."),
                    ("relic_marble", "Dew Marble", 1, "Looks edible. Isn't."),
                    ("relic_kite_spool", "Kite Spool", 2, "Tangled since 1998."),
                    ("relic_wooden_duck", "Wood Duck", 2, "Quacks underwater."),
                    ("relic_whistle", "Slide Whistle", 3, "Scoretrack to falls."),
                    ("relic_dice", "Ivory Dice", 3, "Always rolls six."),
                }),
                ("Shelf_06_Travel", "shelf_travel", "Travel", "travel", "Sweet Tooth Kite", "kite_sweet_tooth", 140, "travel_sign", new[]
                {
                    ("relic_passport", "Passport", 1, "Stamped by Mabel."),
                    ("relic_map", "Torn Map", 1, "Says: go right."),
                    ("relic_boot", "Lost Boot", 2, "Still sandy inside."),
                    ("relic_satchel", "Satchel", 2, "Holds ten dew drops."),
                    ("relic_lantern", "Lantern", 3, "Glows in Black Glass."),
                    ("relic_postcard", "Postcard", 3, "Wish you were faster!"),
                }),
                ("Shelf_07_Clockwork", "shelf_clockwork", "Clockwork", "clockwork", "Tick-Tock Song", "song_ticktock", 140, "clock_tower", new[]
                {
                    ("relic_gear", "Brass Gear", 1, "Clicks in the wind."),
                    ("relic_spring", "Coil Spring", 1, "Bouncy like Scuttles."),
                    ("relic_pendulum", "Pendulum", 2, "Swings with Flow."),
                    ("relic_key", "Windup Key", 2, "Fits zero doors."),
                    ("relic_hourglass", "Hourglass", 3, "Irony in a desert."),
                    ("relic_dial", "Sun Dial", 3, "Says it's snack time."),
                }),
                ("Shelf_08_Fossils", "shelf_fossils", "Fossils", "fossils", "Bone Scarf", "scarf_bone", 150, "fossil_arch", new[]
                {
                    ("relic_shell", "Spiral Shell", 1, "Hears tiny waves."),
                    ("relic_tooth", "Ancient Tooth", 1, "Baby Mabel's first."),
                    ("relic_fern", "Fern Print", 2, "Before the desert."),
                    ("relic_amber", "Sun Amber", 2, "A trapped tiny beetle."),
                    ("relic_skull", "Bird Skull", 3, "Not a Snatcher. Yet."),
                    ("relic_egg", "Stone Egg", 3, "Please don't hatch."),
                }),
                ("Shelf_09_Pottery", "shelf_pottery", "Pottery", "pottery", "Clay Drum Song", "song_clay_drum", 150, "pottery_rack", new[]
                {
                    ("relic_vase", "Painted Vase", 1, "No Potshots allowed."),
                    ("relic_bowl", "Clay Bowl", 1, "Holds good vibes."),
                    ("relic_tile", "Blue Tile", 2, "From Sunken City."),
                    ("relic_jar", "Honey Jar", 2, "Mabel's favorite."),
                    ("relic_pitcher", "Pitcher", 3, "One drop left."),
                    ("relic_lamp", "Oil Lamp", 3, "No genie. Just lint."),
                }),
                ("Shelf_10_Oddballs", "shelf_oddballs", "Oddballs", "oddballs", "Last Well Fountain", "town_fountain", 200, "grand_fountain", new[]
                {
                    ("relic_sock", "One Sock", 1, "The other escaped."),
                    ("relic_glasses", "Tiny Shades", 1, "For Pip on noon runs."),
                    ("relic_trophy", "Tiny Cup", 2, "Best Sand Eater."),
                    ("relic_rubber_fish", "Rubber Fish", 2, "Squeaks on slam."),
                    ("relic_button", "Big Button", 3, "Says: do not hold."),
                    ("relic_postcard_mabel", "Mabel Doodle", 3, "Signed with a bite."),
                }),
            };

            var allRelics = new List<RelicConfig>(60);
            var shelves = new MuseumShelfConfig[shelfDefs.Length];

            for (int s = 0; s < shelfDefs.Length; s++)
            {
                var def = shelfDefs[s];
                var shelfRelics = new RelicConfig[def.items.Length];
                for (int r = 0; r < def.items.Length; r++)
                {
                    var item = def.items[r];
                    int globalIdx = s * 6 + r + 1;
                    string path = $"{RelicsDir}/Relic_{globalIdx:00}_{item.id}.asset";
                    var rc = AssetDatabase.LoadAssetAtPath<RelicConfig>(path);
                    if (rc == null)
                    {
                        rc = ScriptableObject.CreateInstance<RelicConfig>();
                        AssetDatabase.CreateAsset(rc, path);
                    }
                    rc.relicId = item.id;
                    rc.displayName = item.name;
                    rc.category = def.category;
                    rc.shelfIndex = s;
                    rc.rarityTier = item.rarity;
                    rc.oneLineJoke = item.joke;
                    rc.duplicateDewValue = 15 + item.rarity * 5;
                    EditorUtility.SetDirty(rc);
                    shelfRelics[r] = rc;
                    allRelics.Add(rc);
                }

                string shelfPath = $"{ShelvesDir}/{def.file}.asset";
                var sh = AssetDatabase.LoadAssetAtPath<MuseumShelfConfig>(shelfPath);
                if (sh == null)
                {
                    sh = ScriptableObject.CreateInstance<MuseumShelfConfig>();
                    AssetDatabase.CreateAsset(sh, shelfPath);
                }
                sh.shelfId = def.id;
                sh.title = def.title;
                sh.relics = shelfRelics;
                sh.rewardDescription = def.rewardDesc;
                sh.rewardId = def.rewardId;
                sh.completionDewBonus = def.bonusDew;
                sh.townPropId = def.propId;
                EditorUtility.SetDirty(sh);
                shelves[s] = sh;
            }

            return (allRelics.ToArray(), shelves);
        }

        private static BountyConfig[] CreateOrUpdateBounties()
        {
            var specs = new (string file, string id, string desc, BountyGoalType goal, bool style, int target, int dew, int minDist)[]
            {
                ("Bounty_01_DentalWork", "bounty_dental_2", "2 Dental Works in one run", BountyGoalType.DentalWorks, true, 2, 75, 0),
                ("Bounty_02_Threader", "bounty_threader_2", "2 Threaders in one run", BountyGoalType.Threaders, true, 2, 75, 0),
                ("Bounty_03_SlamChain", "bounty_chain_3", "Reach a 3x slam chain", BountyGoalType.SlamChain, true, 3, 80, 0),
                ("Bounty_04_ReachGale", "bounty_gale", "Reach Gale flow stage", BountyGoalType.ReachGale, true, 1, 60, 0),
                ("Bounty_05_CleanLandings", "bounty_clean_5", "5 clean landings in one run", BountyGoalType.CleanLandings, false, 5, 55, 0),
                ("Bounty_06_Slams", "bounty_slams_6", "Land 6 slams in one run", BountyGoalType.Slams, false, 6, 55, 0),
                ("Bounty_07_DewRun", "bounty_dew_80", "Earn 80 dew in one run", BountyGoalType.DewInRun, false, 80, 65, 0),
                ("Bounty_08_Distance1500", "bounty_dist_1500", "Reach 1,500 m", BountyGoalType.DistanceMeters, false, 1500, 60, 0),
                ("Bounty_09_TeethTime", "bounty_teeth_15", "Spend 15 s in Teeth", BountyGoalType.SecondsInTeeth, true, 15, 85, 800),
                ("Bounty_10_Relics", "bounty_relics_2", "Save 2 relics in one run", BountyGoalType.RelicsSaved, false, 2, 70, 800),
            };

            var list = new BountyConfig[specs.Length];
            for (int i = 0; i < specs.Length; i++)
            {
                string path = $"{BountiesDir}/{specs[i].file}.asset";
                var b = AssetDatabase.LoadAssetAtPath<BountyConfig>(path);
                if (b == null)
                {
                    b = ScriptableObject.CreateInstance<BountyConfig>();
                    AssetDatabase.CreateAsset(b, path);
                }
                b.bountyId = specs[i].id;
                b.description = specs[i].desc;
                b.goalType = specs[i].goal;
                b.isStyleBounty = specs[i].style;
                b.targetCount = specs[i].target;
                b.dewReward = specs[i].dew;
                b.minBestDistance = specs[i].minDist;
                EditorUtility.SetDirty(b);
                list[i] = b;
            }
            return list;
        }

        private static void WireMainMenuAdditions(
            LastWellMenuPresenter menu,
            ArtLibrary art,
            RewardedAdManager ads,
            TMP_FontAsset font,
            Material shadowMat)
        {
            if (menu == null) return;
            var root = menu.GetComponent<RectTransform>();

            // Town Growth Props container behind UI buttons (up to 10 props unlocked by shelf completion).
            var oldTown = root.Find("TownGrowthProps");
            if (oldTown != null) Object.DestroyImmediate(oldTown.gameObject);
            var townRoot = CreateRect("TownGrowthProps", root);
            townRoot.SetSiblingIndex(1);
            StretchFull(townRoot);

            var props = new GameObject[10];
            Vector2[] positions =
            {
                new Vector2(-150f, -158f), new Vector2(150f, -158f), new Vector2(-120f, -120f),
                new Vector2(126f, -120f), new Vector2(-178f, -92f), new Vector2(178f, -92f),
                new Vector2(-92f, -154f), new Vector2(92f, -154f), new Vector2(0f, -148f), new Vector2(0f, -110f)
            };
            Sprite fountainSp = PixelSpriteFactory.GetTownFountainSprite();
            Sprite bannerSp = PixelSpriteFactory.GetTownBannerSprite();
            Sprite palmSp = art.envOasisPalm != null && art.envOasisPalm.Length > 0 ? art.envOasisPalm[0] : bannerSp;
            Sprite tentSp = art.envOasisTent != null ? art.envOasisTent : bannerSp;

            for (int i = 0; i < 10; i++)
            {
                Sprite sp = (i % 4 == 0) ? palmSp : ((i % 4 == 1) ? tentSp : ((i % 4 == 2) ? bannerSp : fountainSp));
                if (i == 9) sp = fountainSp;
                var pRt = CreateImage($"TownProp_{i + 1}", townRoot, sp, new Vector2(48f, 48f));
                pRt.anchorMin = new Vector2(0.5f, 0.5f);
                pRt.anchorMax = new Vector2(0.5f, 0.5f);
                pRt.anchoredPosition = positions[i];
                pRt.GetComponent<Image>().preserveAspect = true;
                pRt.gameObject.SetActive(false);
                props[i] = pRt.gameObject;
            }

            // Peddler Crate Violet ad button (3/day).
            var oldPed = root.Find("PeddlerButton");
            if (oldPed != null) Object.DestroyImmediate(oldPed.gameObject);
            var pedBtn = CreateStyledButton("PeddlerButton", root, "PEDDLER 3/3", 12f, new Vector2(148f, 68f),
                art.uiButtonViolet?.Length > 0 ? art.uiButtonViolet[0] : null,
                art.uiButtonViolet?.Length > 1 ? art.uiButtonViolet[1] : null,
                MiragePalette.BoneWhite, font, shadowMat);
            var pedRt = pedBtn.GetComponent<RectTransform>();
            pedRt.anchorMin = new Vector2(0.5f, 0.5f);
            pedRt.anchorMax = new Vector2(0.5f, 0.5f);
            pedRt.anchoredPosition = new Vector2(130f, -126f);
            var pedLbl = pedBtn.GetComponentInChildren<TextMeshProUGUI>();
            if (pedLbl != null)
            {
                pedLbl.rectTransform.offsetMin = new Vector2(40f, 4f);
                pedLbl.rectTransform.offsetMax = new Vector2(-6f, -4f);
            }
            pedBtn.gameObject.AddComponent<DeniedTapFeedback>();

            // Mabel's Mood bonus gift button (hidden until earned).
            var oldGift = root.Find("MabelGiftButton");
            if (oldGift != null) Object.DestroyImmediate(oldGift.gameObject);
            var giftBtn = CreateStyledButton("MabelGiftButton", root, "CLAIM GIFT!", 13f, new Vector2(142f, 68f),
                art.uiButtonCyan?.Length > 0 ? art.uiButtonCyan[0] : null,
                art.uiButtonCyan?.Length > 1 ? art.uiButtonCyan[1] : null,
                MiragePalette.NightInk, font, null);
            var giftRt = giftBtn.GetComponent<RectTransform>();
            giftRt.anchorMin = new Vector2(0.5f, 0.5f);
            giftRt.anchorMax = new Vector2(0.5f, 0.5f);
            giftRt.anchoredPosition = new Vector2(-128f, -126f);
            var giftLbl = giftBtn.GetComponentInChildren<TextMeshProUGUI>();
            giftBtn.gameObject.SetActive(false);

            menu.ConfigurePhase7(props, pedBtn, pedLbl, giftBtn, giftLbl, ads);
            EditorUtility.SetDirty(menu);
        }

        private static void WireResultsAdditions(
            ResultsPresenter results,
            ArtLibrary art,
            RewardedAdManager ads,
            TMP_FontAsset font,
            Material shadowMat)
        {
            if (results == null) return;
            var card = results.transform.Find("ResultsCard")?.GetComponent<RectTransform>();
            if (card == null) return;

            var oldDig = results.transform.Find("DigAgainButton");
            if (oldDig != null) Object.DestroyImmediate(oldDig.gameObject);
            var oldCardDig = card.Find("DigAgainButton");
            if (oldCardDig != null) Object.DestroyImmediate(oldCardDig.gameObject);
            var digBtn = CreateStyledButton("DigAgainButton", results.transform, "DIG AGAIN", 13f, new Vector2(196f, 68f),
                art.uiButtonViolet?.Length > 0 ? art.uiButtonViolet[0] : null,
                art.uiButtonViolet?.Length > 1 ? art.uiButtonViolet[1] : null,
                MiragePalette.BoneWhite, font, shadowMat);
            var dRt = digBtn.GetComponent<RectTransform>();
            dRt.anchorMin = new Vector2(1f, 1f);
            dRt.anchorMax = new Vector2(1f, 1f);
            dRt.pivot = new Vector2(1f, 1f);
            dRt.anchoredPosition = new Vector2(-12f, -12f);
            var digLbl = digBtn.GetComponentInChildren<TextMeshProUGUI>();
            if (digLbl != null)
            {
                digLbl.rectTransform.offsetMin = new Vector2(32f, 4f);
                digLbl.rectTransform.offsetMax = new Vector2(-8f, -4f);
            }
            digBtn.gameObject.SetActive(false);

            var oldNote = card.Find("UnlockNote");
            if (oldNote != null) Object.DestroyImmediate(oldNote.gameObject);
            var note = CreateTmp("UnlockNote", card, string.Empty, 11f, MiragePalette.SunCream, TextAlignmentOptions.Center, font, shadowMat);
            note.rectTransform.anchoredPosition = new Vector2(0f, -179f);
            note.rectTransform.sizeDelta = new Vector2(360f, 22f);

            results.ConfigurePhase7(digBtn, digLbl, note, ads);
            EditorUtility.SetDirty(results);
        }

        private static LastWellSubPanelsPresenter BuildInteractiveSubPanels(
            RectTransform parent,
            ArtLibrary art,
            WormWakeProfileService profile,
            RewardedAdManager ads,
            ScreenRouter router,
            TMP_FontAsset font,
            Material shadowMat)
        {
            var root = CreateRect("SubPanelsRoot", parent);
            StretchFull(root);

            var musModal = BuildMuseumModal(root, art, profile, router, font, shadowMat);
            var upgModal = BuildUpgradesModal(root, art, profile, router, font, shadowMat);
            var brdModal = BuildBoardsModal(root, art, profile, router, font, shadowMat);
            var dayModal = BuildDailyModal(root, art, profile, ads, router, font, shadowMat);

            var presenter = root.gameObject.AddComponent<LastWellSubPanelsPresenter>();
            presenter.Configure(art, profile, router,
                musModal.gameObject, null, null, null,
                upgModal.gameObject, null,
                brdModal.gameObject, null,
                dayModal.gameObject, null);
            presenter.ConfigurePhase7Presenters(musModal, upgModal, brdModal, dayModal);
            return presenter;
        }

        private static MuseumModalPresenter BuildMuseumModal(
            RectTransform parent, ArtLibrary art, WormWakeProfileService profile, ScreenRouter router, TMP_FontAsset font, Material shadowMat)
        {
            var (card, close) = CreateModalShell(parent, "MuseumPanel", "MUSEUM", new Vector2(404f, 592f), art, font, shadowMat);

            var header = CreateTmp("ShelfHeader", card, "SHELF 1/10: SHIPWRECK", 16f, MiragePalette.DewCyan, TextAlignmentOptions.Center, font, shadowMat);
            AnchorTopCenter(header.rectTransform, -64f, new Vector2(360f, 28f));

            var progress = CreateTmp("Progress", card, "0/6   TOTAL 0/60   TOWN LV 0/10", 12f, MiragePalette.BoneWhite, TextAlignmentOptions.Center, font, shadowMat);
            AnchorTopCenter(progress.rectTransform, -94f, new Vector2(360f, 24f));

            var icons = new Image[6];
            var btns = new Button[6];
            for (int i = 0; i < 6; i++)
            {
                int row = i / 3;
                int col = i % 3;
                var slotRt = CreateRect($"RelicSlot_{i}", card);
                slotRt.anchoredPosition = new Vector2(-104f + col * 104f, 108f - row * 94f);
                slotRt.sizeDelta = new Vector2(82f, 82f);
                var bg = slotRt.gameObject.AddComponent<Image>();
                bg.color = MiragePalette.DustGray;
                bg.raycastTarget = true;
                var btn = slotRt.gameObject.AddComponent<Button>();
                btn.targetGraphic = bg;
                btns[i] = btn;

                var iconRt = CreateImage("Icon", slotRt, null, new Vector2(64f, 64f));
                var icon = iconRt.GetComponent<Image>();
                icon.preserveAspect = true;
                icons[i] = icon;
            }

            var reward = CreateTmp("Reward", card, "FINISH FOR: SEA CAPTAIN SCARF", 13f, MiragePalette.DewCyan, TextAlignmentOptions.Center, font, shadowMat);
            reward.rectTransform.anchoredPosition = new Vector2(0f, -66f);
            reward.rectTransform.sizeDelta = new Vector2(364f, 28f);

            var caption = CreateTmp("Caption", card, "TAP A FOUND RELIC FOR ITS STORY", 13f, MiragePalette.SunCream, TextAlignmentOptions.Center, font, shadowMat);
            caption.rectTransform.anchoredPosition = new Vector2(0f, -108f);
            caption.rectTransform.sizeDelta = new Vector2(364f, 44f);

            var prevBtn = CreateStyledButton("PrevShelf", card, "<", 22f, new Vector2(68f, 68f), art.uiPanelDark, null, MiragePalette.BoneWhite, font, shadowMat);
            var pRt = prevBtn.GetComponent<RectTransform>();
            pRt.anchorMin = new Vector2(0.5f, 1f); pRt.anchorMax = new Vector2(0.5f, 1f); pRt.pivot = new Vector2(0.5f, 1f);
            pRt.anchoredPosition = new Vector2(-138f, -500f);

            var nextBtn = CreateStyledButton("NextShelf", card, ">", 22f, new Vector2(68f, 68f), art.uiPanelDark, null, MiragePalette.BoneWhite, font, shadowMat);
            var nRt = nextBtn.GetComponent<RectTransform>();
            nRt.anchorMin = new Vector2(0.5f, 1f); nRt.anchorMax = new Vector2(0.5f, 1f); nRt.pivot = new Vector2(0.5f, 1f);
            nRt.anchoredPosition = new Vector2(138f, -500f);

            var closeRt = close.GetComponent<RectTransform>();
            closeRt.sizeDelta = new Vector2(160f, 68f);
            closeRt.anchoredPosition = new Vector2(0f, -500f);

            var presenter = card.gameObject.AddComponent<MuseumModalPresenter>();
            presenter.Configure(art, profile, router, header, progress, reward, caption, icons, btns, prevBtn, nextBtn, close);
            return presenter;
        }

        private static UpgradesModalPresenter BuildUpgradesModal(
            RectTransform parent, ArtLibrary art, WormWakeProfileService profile, ScreenRouter router, TMP_FontAsset font, Material shadowMat)
        {
            var (card, close) = CreateModalShell(parent, "UpgradesPanel", "UPGRADES", new Vector2(404f, 668f), art, font, shadowMat);

            var bank = CreateTmp("DewBank", card, "DEW 0", 16f, MiragePalette.DewCyan, TextAlignmentOptions.Center, font, shadowMat);
            AnchorTopCenter(bank.rectTransform, -60f, new Vector2(300f, 26f));

            var status = CreateTmp("Status", card, string.Empty, 12f, MiragePalette.SunCream, TextAlignmentOptions.Center, font, shadowMat);
            AnchorTopCenter(status.rectTransform, -552f, new Vector2(340f, 22f));

            // ScrollRect + RectMask2D viewport holding 7 x 70 px rows with 68 px BUY buttons.
            var scrollRt = CreateRect("UpgradesScroll", card);
            AnchorTopCenter(scrollRt, -88f, new Vector2(382f, 458f));
            var scrollRect = scrollRt.gameObject.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;

            var viewport = CreateRect("Viewport", scrollRt);
            StretchFull(viewport);
            viewport.gameObject.AddComponent<RectMask2D>();
            var vpImg = viewport.gameObject.AddComponent<Image>();
            vpImg.color = new Color(0f, 0f, 0f, 0f);
            vpImg.raycastTarget = true;

            var content = CreateRect("Content", viewport);
            content.anchorMin = new Vector2(0.5f, 1f);
            content.anchorMax = new Vector2(0.5f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(376f, 7 * 74f);

            scrollRect.viewport = viewport;
            scrollRect.content = content;

            var types = new[]
            {
                UpgradeType.DewMagnet, UpgradeType.PipsSlingshot, UpgradeType.Canteens,
                UpgradeType.SlamPower, UpgradeType.SoftKnees, UpgradeType.GustLift, UpgradeType.StickyBoots
            };
            var views = new UpgradeRowView[types.Length];
            for (int i = 0; i < types.Length; i++)
            {
                var row = CreateRect($"Row_{types[i]}", content);
                AnchorTopCenter(row, -i * 74f, new Vector2(376f, 70f));
                var bg = row.gameObject.AddComponent<Image>();
                bg.color = MiragePalette.NightInk;
                bg.raycastTarget = false;

                var nameTxt = CreateTmp("Name", row, types[i].ToString().ToUpperInvariant(), 13f, MiragePalette.BoneWhite, TextAlignmentOptions.MidlineLeft, font, shadowMat);
                nameTxt.rectTransform.anchorMin = new Vector2(0f, 0.48f);
                nameTxt.rectTransform.anchorMax = new Vector2(0.67f, 0.96f);
                nameTxt.rectTransform.offsetMin = new Vector2(10f, 0f);
                nameTxt.rectTransform.offsetMax = Vector2.zero;

                var metaTxt = CreateTmp("Meta", row, string.Empty, 10f, MiragePalette.DewCyan, TextAlignmentOptions.MidlineLeft, font, shadowMat);
                metaTxt.rectTransform.anchorMin = new Vector2(0f, 0.06f);
                metaTxt.rectTransform.anchorMax = new Vector2(0.67f, 0.50f);
                metaTxt.rectTransform.offsetMin = new Vector2(10f, 0f);
                metaTxt.rectTransform.offsetMax = Vector2.zero;

                var buyBtn = CreateStyledButton("BuyBtn", row, "BUY", 12f, new Vector2(108f, 68f),
                    art.uiButtonCyan?.Length > 0 ? art.uiButtonCyan[0] : null,
                    art.uiButtonCyan?.Length > 1 ? art.uiButtonCyan[1] : null,
                    MiragePalette.NightInk, font, null);
                var bRt = buyBtn.GetComponent<RectTransform>();
                bRt.anchorMin = new Vector2(1f, 0.5f);
                bRt.anchorMax = new Vector2(1f, 0.5f);
                bRt.pivot = new Vector2(1f, 0.5f);
                bRt.anchoredPosition = new Vector2(-4f, 0f);
                buyBtn.gameObject.AddComponent<DeniedTapFeedback>();

                views[i] = new UpgradeRowView
                {
                    type = types[i],
                    nameText = nameTxt,
                    metaText = metaTxt,
                    actionButton = buyBtn,
                    actionLabel = buyBtn.GetComponentInChildren<TextMeshProUGUI>()
                };
            }

            close.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -584f);
            var presenter = card.gameObject.AddComponent<UpgradesModalPresenter>();
            presenter.Configure(profile, router, bank, status, views, close);
            return presenter;
        }

        private static BoardsModalPresenter BuildBoardsModal(
            RectTransform parent, ArtLibrary art, WormWakeProfileService profile, ScreenRouter router, TMP_FontAsset font, Material shadowMat)
        {
            var (card, close) = CreateModalShell(parent, "BoardsPanel", "BOARDS", new Vector2(404f, 590f), art, font, shadowMat);
            var types = new[] { BoardType.MabelsScale, BoardType.TeaTray, BoardType.ChurchDoor, BoardType.TuningFork, BoardType.Crocodile };
            var views = new BoardRowView[types.Length];

            for (int i = 0; i < types.Length; i++)
            {
                var row = CreateRect($"Board_{types[i]}", card);
                AnchorTopCenter(row, -64f - i * 76f, new Vector2(376f, 72f));
                var bg = row.gameObject.AddComponent<Image>();
                bg.color = MiragePalette.NightInk;
                bg.raycastTarget = false;

                var nameTxt = CreateTmp("Name", row, types[i].ToString().ToUpperInvariant(), 14f, MiragePalette.BoneWhite, TextAlignmentOptions.MidlineLeft, font, shadowMat);
                nameTxt.rectTransform.anchorMin = new Vector2(0f, 0.50f);
                nameTxt.rectTransform.anchorMax = new Vector2(0.68f, 0.96f);
                nameTxt.rectTransform.offsetMin = new Vector2(10f, 0f);
                nameTxt.rectTransform.offsetMax = Vector2.zero;

                var descTxt = CreateTmp("Desc", row, string.Empty, 11f, MiragePalette.DewCyan, TextAlignmentOptions.MidlineLeft, font, shadowMat);
                descTxt.rectTransform.anchorMin = new Vector2(0f, 0.06f);
                descTxt.rectTransform.anchorMax = new Vector2(0.68f, 0.52f);
                descTxt.rectTransform.offsetMin = new Vector2(10f, 0f);
                descTxt.rectTransform.offsetMax = Vector2.zero;

                var equipBtn = CreateStyledButton("EquipBtn", row, "EQUIP", 12f, new Vector2(104f, 68f),
                    art.uiButtonCyan?.Length > 0 ? art.uiButtonCyan[0] : null,
                    art.uiButtonCyan?.Length > 1 ? art.uiButtonCyan[1] : null,
                    MiragePalette.NightInk, font, null);
                var eRt = equipBtn.GetComponent<RectTransform>();
                eRt.anchorMin = new Vector2(1f, 0.5f);
                eRt.anchorMax = new Vector2(1f, 0.5f);
                eRt.pivot = new Vector2(1f, 0.5f);
                eRt.anchoredPosition = new Vector2(-4f, 0f);
                equipBtn.gameObject.AddComponent<DeniedTapFeedback>();

                views[i] = new BoardRowView
                {
                    boardType = types[i],
                    nameText = nameTxt,
                    descText = descTxt,
                    actionButton = equipBtn,
                    actionLabel = equipBtn.GetComponentInChildren<TextMeshProUGUI>()
                };
            }

            close.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -504f);
            var presenter = card.gameObject.AddComponent<BoardsModalPresenter>();
            presenter.Configure(profile, router, views, close);
            return presenter;
        }

        private static DailyModalPresenter BuildDailyModal(
            RectTransform parent, ArtLibrary art, WormWakeProfileService profile, RewardedAdManager ads, ScreenRouter router, TMP_FontAsset font, Material shadowMat)
        {
            var (card, close) = CreateModalShell(parent, "DailyPanel", "DAILY ROUTE", new Vector2(404f, 614f), art, font, shadowMat);
            var titleRt = card.Find("Title")?.GetComponent<RectTransform>();
            if (titleRt != null) titleRt.anchoredPosition = new Vector2(0f, -14f);

            var header = CreateTmp("DateHeader", card, "DAILY ROUTE", 15f, MiragePalette.DewCyan, TextAlignmentOptions.Center, font, shadowMat);
            AnchorTopCenter(header.rectTransform, -50f, new Vector2(360f, 22f));

            var twist = CreateTmp("Twist", card, "TWIST", 12f, MiragePalette.SunCream, TextAlignmentOptions.Center, font, shadowMat);
            AnchorTopCenter(twist.rectTransform, -74f, new Vector2(364f, 32f));

            var tries = CreateTmp("Tries", card, "TRIES 3/3", 13f, MiragePalette.BoneWhite, TextAlignmentOptions.Center, font, shadowMat);
            AnchorTopCenter(tries.rectTransform, -110f, new Vector2(360f, 22f));

            var rideDailyBtn = CreateStyledButton("RideDailyBtn", card, "RIDE DAILY", 15f, new Vector2(174f, 68f),
                art.uiButtonCyan?.Length > 0 ? art.uiButtonCyan[0] : null,
                art.uiButtonCyan?.Length > 1 ? art.uiButtonCyan[1] : null,
                MiragePalette.NightInk, font, null);
            var rdRt = rideDailyBtn.GetComponent<RectTransform>();
            rdRt.anchorMin = new Vector2(0.5f, 1f); rdRt.anchorMax = new Vector2(0.5f, 1f); rdRt.pivot = new Vector2(0.5f, 1f);
            rdRt.anchoredPosition = new Vector2(-94f, -136f);

            var extraBtn = CreateStyledButton("ExtraTryBtn", card, "AD: +1 TRY", 12f, new Vector2(174f, 68f),
                art.uiButtonViolet?.Length > 0 ? art.uiButtonViolet[0] : null,
                art.uiButtonViolet?.Length > 1 ? art.uiButtonViolet[1] : null,
                MiragePalette.BoneWhite, font, shadowMat);
            var exRt = extraBtn.GetComponent<RectTransform>();
            exRt.anchorMin = new Vector2(0.5f, 1f); exRt.anchorMax = new Vector2(0.5f, 1f); exRt.pivot = new Vector2(0.5f, 1f);
            exRt.anchoredPosition = new Vector2(94f, -136f);
            var extraLbl = extraBtn.GetComponentInChildren<TextMeshProUGUI>();
            if (extraLbl != null)
            {
                extraLbl.rectTransform.offsetMin = new Vector2(30f, 4f);
                extraLbl.rectTransform.offsetMax = new Vector2(-6f, -4f);
            }
            extraBtn.gameObject.AddComponent<DeniedTapFeedback>();

            var bountyTitle = CreateTmp("BountyHeading", card, "DAILY BOUNTIES", 14f, MiragePalette.SunCream, TextAlignmentOptions.Center, font, shadowMat);
            AnchorTopCenter(bountyTitle.rectTransform, -214f, new Vector2(340f, 22f));

            var bountyRows = new BountyRowView[3];
            for (int i = 0; i < 3; i++)
            {
                var row = CreateRect($"Bounty_{i}", card);
                AnchorTopCenter(row, -240f - i * 74f, new Vector2(376f, 70f));
                var bg = row.gameObject.AddComponent<Image>();
                bg.color = MiragePalette.NightInk;
                bg.raycastTarget = false;

                var desc = CreateTmp("Desc", row, "---", 11f, MiragePalette.BoneWhite, TextAlignmentOptions.MidlineLeft, font, shadowMat);
                desc.rectTransform.anchorMin = new Vector2(0f, 0.48f); desc.rectTransform.anchorMax = new Vector2(0.70f, 0.96f);
                desc.rectTransform.offsetMin = new Vector2(10f, 0f); desc.rectTransform.offsetMax = Vector2.zero;

                var prog = CreateTmp("Prog", row, "0/1", 11f, MiragePalette.DewCyan, TextAlignmentOptions.MidlineLeft, font, shadowMat);
                prog.rectTransform.anchorMin = new Vector2(0f, 0.06f); prog.rectTransform.anchorMax = new Vector2(0.70f, 0.50f);
                prog.rectTransform.offsetMin = new Vector2(10f, 0f); prog.rectTransform.offsetMax = Vector2.zero;

                var claim = CreateStyledButton("ClaimBtn", row, "GO", 12f, new Vector2(96f, 68f),
                    art.uiButtonCyan?.Length > 0 ? art.uiButtonCyan[0] : null,
                    art.uiButtonCyan?.Length > 1 ? art.uiButtonCyan[1] : null,
                    MiragePalette.NightInk, font, null);
                var cRt = claim.GetComponent<RectTransform>();
                cRt.anchorMin = new Vector2(1f, 0.5f); cRt.anchorMax = new Vector2(1f, 0.5f); cRt.pivot = new Vector2(1f, 0.5f);
                cRt.anchoredPosition = new Vector2(-4f, 0f);

                bountyRows[i] = new BountyRowView
                {
                    descText = desc,
                    progressText = prog,
                    claimButton = claim,
                    claimLabel = claim.GetComponentInChildren<TextMeshProUGUI>()
                };
            }

            var mood = CreateTmp("MoodText", card, "MABEL WANTS: KITCHEN", 13f, MiragePalette.HotMagenta, TextAlignmentOptions.Center, font, shadowMat);
            AnchorTopCenter(mood.rectTransform, -474f, new Vector2(360f, 36f));

            close.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -526f);

            var presenter = card.gameObject.AddComponent<DailyModalPresenter>();
            presenter.Configure(profile, ads, router, header, twist, tries, mood, rideDailyBtn, extraBtn, extraLbl, bountyRows, close);
            return presenter;
        }

        private static TickleRevivePresenter BuildTickleReviveModal(
            RectTransform parent, ArtLibrary art, TMP_FontAsset font, Material shadowMat, Material outlineMat)
        {
            var root = CreateRect("TickleRevivePanel", parent);
            StretchFull(root);
            var dim = root.gameObject.AddComponent<Image>();
            dim.color = new Color(MiragePalette.NightInk.r, MiragePalette.NightInk.g, MiragePalette.NightInk.b, 0.65f);
            dim.raycastTarget = true;

            var card = CreatePanelImage("Card", root, art.uiPanelDark, new Vector2(368f, 360f));
            card.anchorMin = new Vector2(0.5f, 0.5f);
            card.anchorMax = new Vector2(0.5f, 0.5f);

            var title = CreateTmp("Title", card, "TICKLE MABEL?", 26f, MiragePalette.SunCream, TextAlignmentOptions.Center, font, outlineMat);
            AnchorTopCenter(title.rectTransform, -22f, new Vector2(320f, 40f));

            var relics = CreateTmp("Relics", card, "KEEP ALL SAVED RELICS!", 15f, MiragePalette.DewCyan, TextAlignmentOptions.Center, font, shadowMat);
            AnchorTopCenter(relics.rectTransform, -80f, new Vector2(320f, 40f));

            var disclosure = CreateTmp("Disclosure", card, "WATCH AD: PIP TICKLES MABEL (+1 CANTEEN, KEEP RELICS)", 12f, MiragePalette.BoneWhite, TextAlignmentOptions.Center, font, shadowMat);
            AnchorTopCenter(disclosure.rectTransform, -130f, new Vector2(326f, 48f));

            var tickleBtn = CreateStyledButton("TickleButton", card, "TICKLE MABEL", 15f, new Vector2(268f, 70f),
                art.uiButtonViolet?.Length > 0 ? art.uiButtonViolet[0] : null,
                art.uiButtonViolet?.Length > 1 ? art.uiButtonViolet[1] : null,
                MiragePalette.BoneWhite, font, shadowMat);
            var tRt = tickleBtn.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0.5f, 1f); tRt.anchorMax = new Vector2(0.5f, 1f); tRt.pivot = new Vector2(0.5f, 1f);
            tRt.anchoredPosition = new Vector2(0f, -190f);
            var tLbl = tickleBtn.GetComponentInChildren<TextMeshProUGUI>();
            if (tLbl != null)
            {
                tLbl.rectTransform.offsetMin = new Vector2(34f, 4f);
                tLbl.rectTransform.offsetMax = new Vector2(-8f, -4f);
            }

            var declineBtn = CreateStyledButton("DeclineButton", card, "NO THANKS", 16f, new Vector2(268f, 68f), art.uiPanelDark, null, MiragePalette.BoneWhite, font, shadowMat);
            var dRt = declineBtn.GetComponent<RectTransform>();
            dRt.anchorMin = new Vector2(0.5f, 1f); dRt.anchorMax = new Vector2(0.5f, 1f); dRt.pivot = new Vector2(0.5f, 1f);
            dRt.anchoredPosition = new Vector2(0f, -270f);

            root.gameObject.SetActive(false);
            var presenter = root.gameObject.AddComponent<TickleRevivePresenter>();
            presenter.Configure(title, disclosure, relics, tickleBtn, declineBtn);
            return presenter;
        }

        private static (RectTransform card, Button closeBtn) CreateModalShell(
            RectTransform parent, string name, string heading, Vector2 size, ArtLibrary art, TMP_FontAsset font, Material shadowMat)
        {
            var card = CreatePanelImage(name, parent, art.uiPanelDark, size);
            card.anchorMin = new Vector2(0.5f, 0.5f);
            card.anchorMax = new Vector2(0.5f, 0.5f);
            var title = CreateTmp("Title", card, heading, 24f, MiragePalette.SunCream, TextAlignmentOptions.Center, font, shadowMat);
            AnchorTopCenter(title.rectTransform, -16f, new Vector2(320f, 36f));
            var close = CreateStyledButton("CloseButton", card, "CLOSE", 16f, new Vector2(180f, 68f), art.uiPanelDark, null, MiragePalette.BoneWhite, font, shadowMat);
            var cRt = close.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0.5f, 1f); cRt.anchorMax = new Vector2(0.5f, 1f); cRt.pivot = new Vector2(0.5f, 1f);
            cRt.anchoredPosition = new Vector2(0f, -(size.y - 84f));
            card.gameObject.SetActive(false);
            return (card, close);
        }

        private static Button CreateStyledButton(
            string name, Transform parent, string label, float fontSize, Vector2 size,
            Sprite normalSprite, Sprite pressedSprite, Color textColor, TMP_FontAsset font, Material mat)
        {
            var rt = CreateRect(name, parent);
            rt.sizeDelta = size;
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = normalSprite;
            img.type = normalSprite != null && normalSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            img.raycastTarget = true;

            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var fb = rt.gameObject.AddComponent<UIButtonFeedback>();
            fb.ConfigureSprites(img, normalSprite, pressedSprite);

            if (!string.IsNullOrEmpty(label))
            {
                var tmp = CreateTmp("Label", rt, label, fontSize, textColor, TextAlignmentOptions.Center, font, mat);
                StretchPad(tmp.rectTransform, 4f);
            }
            return btn;
        }

        private static RectTransform CreatePanelImage(string name, Transform parent, Sprite sprite, Vector2 size)
        {
            var rt = CreateRect(name, parent);
            rt.sizeDelta = size;
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            return rt;
        }

        private static RectTransform CreateImage(string name, Transform parent, Sprite sprite, Vector2 size)
        {
            var rt = CreateRect(name, parent);
            rt.sizeDelta = size;
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.raycastTarget = false;
            return rt;
        }

        private static TextMeshProUGUI CreateTmp(
            string name, Transform parent, string text, float size, Color color,
            TextAlignmentOptions align, TMP_FontAsset font, Material mat)
        {
            var rt = CreateRect(name, parent);
            var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            if (mat != null) tmp.fontSharedMaterial = mat;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.AddComponent<RectTransform>();
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }

        private static void StretchPad(RectTransform rt, float pad)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(pad, pad); rt.offsetMax = new Vector2(-pad, -pad);
        }

        private static void AnchorTopCenter(RectTransform rt, float topY, Vector2 size)
        {
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, topY);
            rt.sizeDelta = size;
        }
    }
}
