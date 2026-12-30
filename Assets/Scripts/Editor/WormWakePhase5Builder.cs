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
    /// Idempotent builder for Phase 5: TMP Mirage materials, 12 Relic + 2 Shelf assets,
    /// and the complete modular portrait UI hierarchy inside Assets/Scenes/WormWake.unity.
    /// </summary>
    public static class WormWakePhase5Builder
    {
        private const string UiMatDir = "Assets/Data/UI";
        private const string RelicsDir = "Assets/Data/Relics";
        private const string ShelvesDir = "Assets/Data/Shelves";
        private const string ShadowMatPath = "Assets/Data/UI/TMP_Mirage_Shadow.mat";
        private const string OutlineMatPath = "Assets/Data/UI/TMP_Mirage_Outline.mat";
        private const string ScenePath = "Assets/Scenes/WormWake.unity";

        public static void BuildPhase5AssetsAndScene(
            GameTuningConfig tuning,
            ArtLibrary art)
        {
            Directory.CreateDirectory(UiMatDir);
            Directory.CreateDirectory(RelicsDir);
            Directory.CreateDirectory(ShelvesDir);

            var shelves = CreateOrUpdateRelicsAndShelves();
            var font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF")
                ?? AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            var shadowMat = CreateOrUpdateTmpMaterial(font, ShadowMatPath, withOutline: false);
            var outlineMat = CreateOrUpdateTmpMaterial(font, OutlineMatPath, withOutline: true);

            // Grab existing Phase 4 scene objects.
            var gm = Object.FindAnyObjectByType<GameStateManager>();
            var run = Object.FindAnyObjectByType<GrayBoxRunController>();
            var cam = Object.FindAnyObjectByType<SurfCameraController>();

            // Remove legacy Phase 1-4 gray-box HUD canvas.
            var oldCanvas = GameObject.Find("GrayBoxHudCanvas");
            if (oldCanvas != null) Object.DestroyImmediate(oldCanvas);

            // Profile Service.
            var systems = GameObject.Find("Systems") ?? new GameObject("Systems");
            var profile = systems.GetComponent<WormWakeProfileService>() ?? systems.AddComponent<WormWakeProfileService>();
            profile.Configure(tuning, shelves);
            EditorUtility.SetDirty(profile);

            // Root Screen Space - Overlay Canvas with ResponsiveCanvasScaler + SafeAreaFitter.
            var canvasGo = new GameObject("WormWakeUiCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(tuning.refResolutionX * 2f, tuning.refResolutionY * 2f);
            scaler.referencePixelsPerUnit = 32f; // 16 PPU sprites render borders at exact 2x pixel scale on 432x768 canvas.
            scaler.matchWidthOrHeight = 0f;
            canvasGo.AddComponent<ResponsiveCanvasScaler>();
            canvasGo.AddComponent<GraphicRaycaster>();

            // Screen Flash Controller (1-frame magenta border + Teeth shadow).
            var flashRoot = CreateRect("ScreenFlashes", canvasGo.transform);
            StretchFull(flashRoot);
            var hitBorder = CreateHitBorder(flashRoot);
            var teethShadow = CreateRect("TeethShadowOverlay", flashRoot);
            teethShadow.anchorMin = new Vector2(0f, 0.25f);
            teethShadow.anchorMax = new Vector2(0.08f, 1f);
            teethShadow.offsetMin = Vector2.zero;
            teethShadow.offsetMax = Vector2.zero;
            var teethImg = teethShadow.gameObject.AddComponent<Image>();
            teethImg.color = MiragePalette.NightInk;
            teethImg.raycastTarget = false;
            teethShadow.gameObject.SetActive(false);

            var flashCtrl = canvasGo.AddComponent<ScreenFlashController>();
            flashCtrl.Configure(hitBorder, teethShadow.gameObject);

            // Safe area container for all menus and HUD.
            var safeGo = new GameObject("SafeAreaRoot");
            safeGo.transform.SetParent(canvasGo.transform, false);
            var safeRt = safeGo.AddComponent<RectTransform>();
            StretchFull(safeRt);
            safeGo.AddComponent<SafeAreaFitter>();

            // Router GameObject (placed under canvas root so it stays active).
            var routerGo = new GameObject("ScreenRouter");
            routerGo.transform.SetParent(canvasGo.transform, false);
            var router = routerGo.AddComponent<ScreenRouter>();

            // Build all 6 modular screens + Toast + FloatingText.
            var menu = BuildLastWellMenu(safeRt, art, profile, router, font, shadowMat, outlineMat);
            var hud = BuildHud(safeRt, art, router, font, outlineMat);
            var floating = BuildFloatingTextLayer(safeRt, font, outlineMat);
            var toast = BuildToastService(safeRt, art, font, shadowMat);
            var pause = BuildPauseModal(safeRt, art, router, font, shadowMat);
            var results = BuildResultsScreen(safeRt, art, profile, router, font, shadowMat, outlineMat);
            var settings = BuildSettingsModal(safeRt, art, profile, cam, flashCtrl, router, font, shadowMat);
            var subPanels = BuildSubPanels(safeRt, art, profile, router, font, shadowMat);

            hud.BindPause(() => router.RequestPause());

            router.Configure(gm, run, profile, cam, flashCtrl, toast, menu, hud, pause, results, settings, subPanels);
            EditorUtility.SetDirty(router);

            if (run != null)
            {
                run.AutoStartRun = false;
                run.ConfigurePhase2(
                    Object.FindAnyObjectByType<FlowScarfRenderer>(),
                    Object.FindAnyObjectByType<DewFieldManager>(),
                    GameObject.Find("OasisMarker")?.GetComponent<SpriteRenderer>(),
                    Object.FindAnyObjectByType<ParallaxBackdropController>()?.GoldenHourFlare,
                    teethShadow.gameObject,
                    null,
                    null,
                    null);
                run.ConfigurePhase5(profile, hud, flashCtrl, toast, floating, router);
                EditorUtility.SetDirty(run);
            }

            // Boot in MainMenu state (Last Well).
            if (gm != null)
            {
                var so = new SerializedObject(gm);
                var initProp = so.FindProperty("initialState");
                if (initProp != null)
                {
                    initProp.enumValueIndex = (int)GameState.MainMenu;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                EditorUtility.SetDirty(gm);
            }

            // Set default active states matching MainMenu boot.
            menu.gameObject.SetActive(true);
            hud.gameObject.SetActive(false);
            pause.gameObject.SetActive(false);
            results.gameObject.SetActive(false);
            settings.gameObject.SetActive(false);
            subPanels.HideAll();

            EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), ScenePath);
        }

        private static MuseumShelfConfig[] CreateOrUpdateRelicsAndShelves()
        {
            var shipwreckSpecs = new[]
            {
                ("relic_anchor", "Anchor", "shipwreck", 1, "Too heavy for Pip."),
                ("relic_compass", "Compass", "shipwreck", 1, "Points straight to lunch."),
                ("relic_spyglass", "Spyglass", "shipwreck", 2, "Mabel looks closer."),
                ("relic_helm", "Ship Helm", "shipwreck", 2, "No ship. Just sand."),
                ("relic_bottle", "Bottle", "shipwreck", 3, "Note says: keep surfing."),
                ("relic_bell", "Brass Bell", "shipwreck", 3, "Rings when sand gets loud."),
            };

            var kitchenSpecs = new[]
            {
                ("relic_teapot", "Teapot", "kitchen", 1, "Teapot. Still warm."),
                ("relic_kettle", "Kettle", "kitchen", 1, "Whistles at Gale speed."),
                ("relic_ladle", "Ladle", "kitchen", 2, "Scoops dew, not soup."),
                ("relic_mug", "Tin Mug", "kitchen", 2, "Dent shaped like Tavi."),
                ("relic_clock", "Alarm Clock", "kitchen", 3, "Rings every lunge."),
                ("relic_spoon", "Giant Spoon", "kitchen", 3, "Mabel denies eating it."),
            };

            var shipwreckRelics = UpsertRelicSet(shipwreckSpecs, 0);
            var kitchenRelics = UpsertRelicSet(kitchenSpecs, 1);

            var s1 = UpsertShelf($"{ShelvesDir}/Shelf_01_Shipwreck.asset", "shelf_shipwreck", "Shipwreck", shipwreckRelics, "Sea Captain Scarf", "shipwreck_arch");
            var s2 = UpsertShelf($"{ShelvesDir}/Shelf_02_Kitchen.asset", "shelf_kitchen", "Kitchen", kitchenRelics, "Tea Tray Board", "kitchen_stall");
            return new[] { s1, s2 };
        }

        private static RelicConfig[] UpsertRelicSet((string id, string name, string cat, int rarity, string joke)[] specs, int shelfIdx)
        {
            var list = new RelicConfig[specs.Length];
            for (int i = 0; i < specs.Length; i++)
            {
                string path = $"{RelicsDir}/Relic_{shelfIdx * 6 + i + 1:00}_{specs[i].id}.asset";
                var r = AssetDatabase.LoadAssetAtPath<RelicConfig>(path);
                if (r == null)
                {
                    r = ScriptableObject.CreateInstance<RelicConfig>();
                    AssetDatabase.CreateAsset(r, path);
                }
                r.relicId = specs[i].id;
                r.displayName = specs[i].name;
                r.category = specs[i].cat;
                r.shelfIndex = shelfIdx;
                r.rarityTier = specs[i].rarity;
                r.oneLineJoke = specs[i].joke;
                r.duplicateDewValue = 15 + specs[i].rarity * 5;
                EditorUtility.SetDirty(r);
                list[i] = r;
            }
            return list;
        }

        private static MuseumShelfConfig UpsertShelf(string path, string id, string title, RelicConfig[] relics, string reward, string propId)
        {
            var s = AssetDatabase.LoadAssetAtPath<MuseumShelfConfig>(path);
            if (s == null)
            {
                s = ScriptableObject.CreateInstance<MuseumShelfConfig>();
                AssetDatabase.CreateAsset(s, path);
            }
            s.shelfId = id;
            s.title = title;
            s.relics = relics;
            s.rewardDescription = reward;
            s.townPropId = propId;
            EditorUtility.SetDirty(s);
            return s;
        }

        private static Material CreateOrUpdateTmpMaterial(TMP_FontAsset font, string path, bool withOutline)
        {
            if (font == null || font.material == null) return null;
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(font.material);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.CopyPropertiesFromMaterial(font.material);
            }

            if (withOutline)
            {
                mat.EnableKeyword("OUTLINE_ON");
                if (mat.HasProperty("_OutlineWidth")) mat.SetFloat("_OutlineWidth", 0.22f);
                if (mat.HasProperty("_OutlineColor")) mat.SetColor("_OutlineColor", MiragePalette.NightInk);
            }
            else
            {
                mat.DisableKeyword("OUTLINE_ON");
                if (mat.HasProperty("_OutlineWidth")) mat.SetFloat("_OutlineWidth", 0f);
            }

            mat.EnableKeyword("UNDERLAY_ON");
            if (mat.HasProperty("_UnderlayColor")) mat.SetColor("_UnderlayColor", MiragePalette.NightInk);
            if (mat.HasProperty("_UnderlayOffsetX")) mat.SetFloat("_UnderlayOffsetX", 0.6f);
            if (mat.HasProperty("_UnderlayOffsetY")) mat.SetFloat("_UnderlayOffsetY", -0.6f);
            if (mat.HasProperty("_UnderlayDilate")) mat.SetFloat("_UnderlayDilate", 0.15f);
            if (mat.HasProperty("_UnderlaySoftness")) mat.SetFloat("_UnderlaySoftness", 0f);

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static LastWellMenuPresenter BuildLastWellMenu(
            RectTransform parent,
            ArtLibrary art,
            WormWakeProfileService profile,
            ScreenRouter router,
            TMP_FontAsset font,
            Material shadowMat,
            Material outlineMat)
        {
            var root = CreateRect("MainMenuPanel", parent);
            StretchFull(root);

            // Solid sky backing so tall 9:20 phones extend cleanly upward with zero stretching.
            var bgFill = root.gameObject.AddComponent<Image>();
            bgFill.color = MiragePalette.HighBlue;
            bgFill.raycastTarget = true;

            var townRt = CreateRect("LastWellBg", root);
            townRt.anchorMin = new Vector2(0.5f, 0f);
            townRt.anchorMax = new Vector2(0.5f, 0f);
            townRt.pivot = new Vector2(0.5f, 0f);
            townRt.anchoredPosition = Vector2.zero;
            townRt.sizeDelta = new Vector2(432f, 768f);
            var townImg = townRt.gameObject.AddComponent<Image>();
            townImg.sprite = art.uiLastWellMenuBg;
            townImg.raycastTarget = false;

            // Top bank strip.
            var dewPill = CreatePanelImage("DewPill", root, art.uiPanelDark, new Vector2(120f, 52f));
            AnchorTopLeft(dewPill, new Vector2(14f, -14f));
            var dewIcon = CreateImage("DewIcon", dewPill, art.dewSprite, new Vector2(18f, 22f));
            AnchorLeft(dewIcon, new Vector2(12f, 0f));
            var dewText = CreateTmp("DewValue", dewPill, "0", 20f, MiragePalette.DewCyan, TextAlignmentOptions.MidlineLeft, font, shadowMat);
            dewText.rectTransform.anchorMin = new Vector2(0f, 0f);
            dewText.rectTransform.anchorMax = new Vector2(1f, 1f);
            dewText.rectTransform.offsetMin = new Vector2(36f, 0f);
            dewText.rectTransform.offsetMax = new Vector2(-8f, 0f);

            var bestText = CreateTmp("BestDist", root, "BEST 0M", 18f, MiragePalette.BoneWhite, TextAlignmentOptions.Center, font, outlineMat);
            bestText.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            bestText.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            bestText.rectTransform.pivot = new Vector2(0.5f, 1f);
            bestText.rectTransform.anchoredPosition = new Vector2(4f, -24f);
            bestText.rectTransform.sizeDelta = new Vector2(148f, 36f);

            var settingsBtn = CreateStyledButton("SettingsButton", root, "OPTS", 16f, new Vector2(92f, 68f), art.uiPanelDark, null, MiragePalette.BoneWhite, font, shadowMat);
            AnchorTopRight(settingsBtn.GetComponent<RectTransform>(), new Vector2(-12f, -10f));

            // WORMWAKE logo.
            var logoRt = CreateImage("Logo", root, art.uiLogoWormWake, new Vector2(320f, 124f));
            logoRt.anchorMin = new Vector2(0.5f, 1f);
            logoRt.anchorMax = new Vector2(0.5f, 1f);
            logoRt.pivot = new Vector2(0.5f, 1f);
            logoRt.anchoredPosition = new Vector2(0f, -92f);
            logoRt.GetComponent<Image>().preserveAspect = true;

            // Peeking Mabel + speech bubble reacting to last run.
            var mabelRt = CreateImage("PeekingMabel", root, art.mabelHeadFrames?.Length > 0 ? art.mabelHeadFrames[0] : null, new Vector2(128f, 128f));
            mabelRt.anchorMin = new Vector2(0.5f, 0.5f);
            mabelRt.anchorMax = new Vector2(0.5f, 0.5f);
            mabelRt.pivot = new Vector2(0.5f, 0.5f);
            mabelRt.anchoredPosition = new Vector2(-88f, -16f);
            var mabelImg = mabelRt.GetComponent<Image>();
            mabelImg.preserveAspect = true;

            var speechRt = CreatePanelImage("MabelSpeech", root, art.uiPanelDark, new Vector2(204f, 52f));
            speechRt.anchorMin = new Vector2(0.5f, 0.5f);
            speechRt.anchorMax = new Vector2(0.5f, 0.5f);
            speechRt.anchoredPosition = new Vector2(68f, 18f);
            var speechTmp = CreateTmp("Text", speechRt, "READY TO SURF?", 15f, MiragePalette.SunCream, TextAlignmentOptions.Center, font, shadowMat);
            StretchPad(speechTmp.rectTransform, 8f);

            // Single Cyan primary CTA (RIDE).
            var rideBtn = CreateStyledButton("RideButton", root, "RIDE", 30f, new Vector2(260f, 76f),
                art.uiButtonCyan?.Length > 0 ? art.uiButtonCyan[0] : null,
                art.uiButtonCyan?.Length > 1 ? art.uiButtonCyan[1] : null,
                MiragePalette.NightInk, font, null);
            var rideRt = rideBtn.GetComponent<RectTransform>();
            rideRt.anchorMin = new Vector2(0.5f, 0f);
            rideRt.anchorMax = new Vector2(0.5f, 0f);
            rideRt.pivot = new Vector2(0.5f, 0f);
            rideRt.anchoredPosition = new Vector2(0f, 122f);

            // Bottom compact Deep Plum navigation row (4 x 96 x 68 = 408 px wide).
            var museumBtn = CreateStyledButton("MuseumButton", root, "MUSEUM", 13f, new Vector2(96f, 68f), art.uiPanelDark, null, MiragePalette.BoneWhite, font, shadowMat);
            PlaceNavButton(museumBtn, -153f);
            var museumDot = CreateDot("MuseumDot", museumBtn.transform, MiragePalette.DewCyan);

            var upgradesBtn = CreateStyledButton("UpgradesButton", root, "UPGRADES", 12f, new Vector2(96f, 68f), art.uiPanelDark, null, MiragePalette.BoneWhite, font, shadowMat);
            PlaceNavButton(upgradesBtn, -51f);
            var upgradesDot = CreateDot("UpgradesDot", upgradesBtn.transform, MiragePalette.SunCream);

            var boardsBtn = CreateStyledButton("BoardsButton", root, "BOARDS", 13f, new Vector2(96f, 68f), art.uiPanelDark, null, MiragePalette.BoneWhite, font, shadowMat);
            PlaceNavButton(boardsBtn, 51f);

            var dailyBtn = CreateStyledButton("DailyButton", root, "DAILY", 13f, new Vector2(96f, 68f), art.uiPanelDark, null, MiragePalette.BoneWhite, font, shadowMat);
            PlaceNavButton(dailyBtn, 153f);
            var dailyDot = CreateDot("DailyDot", dailyBtn.transform, MiragePalette.HotMagenta);

            var presenter = root.gameObject.AddComponent<LastWellMenuPresenter>();
            presenter.Configure(art, profile, router, logoRt, mabelImg, speechTmp, dewText, bestText,
                rideBtn, settingsBtn, museumBtn, upgradesBtn, boardsBtn, dailyBtn,
                museumDot, upgradesDot, dailyDot);
            return presenter;
        }

        private static HudPresenter BuildHud(
            RectTransform parent,
            ArtLibrary art,
            ScreenRouter router,
            TMP_FontAsset font,
            Material outlineMat)
        {
            var root = CreateRect("HudPanel", parent);
            StretchFull(root);

            // Top-Left: Canteens (up to 5 slots), Dew icon + value, 3 Mabel proximity pips.
            var canteenIcons = new Image[5];
            for (int i = 0; i < 5; i++)
            {
                var rt = CreateImage($"Canteen_{i}", root, art.canteenFull, new Vector2(22f, 26f));
                AnchorTopLeft(rt, new Vector2(14f + i * 24f, -14f));
                rt.GetComponent<Image>().preserveAspect = true;
                canteenIcons[i] = rt.GetComponent<Image>();
                if (i >= 3) canteenIcons[i].enabled = false;
            }

            var dewIcon = CreateImage("HudDewIcon", root, art.dewSprite, new Vector2(16f, 20f));
            AnchorTopLeft(dewIcon, new Vector2(14f, -48f));
            var dewText = CreateTmp("HudDewText", root, "0", 20f, MiragePalette.DewCyan, TextAlignmentOptions.MidlineLeft, font, outlineMat);
            AnchorTopLeft(dewText.rectTransform, new Vector2(36f, -44f));
            dewText.rectTransform.sizeDelta = new Vector2(100f, 28f);

            var pips = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                var rt = CreateImage($"MabelPip_{i}", root, art.uiMabelPips?.Length > 0 ? art.uiMabelPips[0] : null, new Vector2(20f, 20f));
                AnchorTopLeft(rt, new Vector2(14f + i * 24f, -78f));
                pips[i] = rt.GetComponent<Image>();
            }

            // Top-Right: Distance, 2x Flow multiplier, compact Pause button.
            var pauseBtn = CreateStyledButton("PauseButton", root, "II", 20f, new Vector2(68f, 68f), art.uiPanelDark, null, MiragePalette.BoneWhite, font, outlineMat);
            AnchorTopRight(pauseBtn.GetComponent<RectTransform>(), new Vector2(-12f, -12f));

            var distText = CreateTmp("DistanceText", root, "0M", 22f, MiragePalette.BoneWhite, TextAlignmentOptions.MidlineRight, font, outlineMat);
            AnchorTopRight(distText.rectTransform, new Vector2(-90f, -14f));
            distText.rectTransform.sizeDelta = new Vector2(140f, 30f);

            var flowText = CreateTmp("FlowMultText", root, "X1", 38f, MiragePalette.BoneWhite, TextAlignmentOptions.MidlineRight, font, outlineMat);
            AnchorTopRight(flowText.rectTransform, new Vector2(-90f, -44f));
            flowText.rectTransform.sizeDelta = new Vector2(140f, 44f);

            // Worm Ride countdown bar.
            var rideBar = CreatePanelImage("WormRideBar", root, art.uiBarFrame, new Vector2(256f, 22f));
            rideBar.anchorMin = new Vector2(0.5f, 1f);
            rideBar.anchorMax = new Vector2(0.5f, 1f);
            rideBar.pivot = new Vector2(0.5f, 1f);
            rideBar.anchoredPosition = new Vector2(0f, -108f);
            var rideFillRt = CreateImage("Fill", rideBar, art.uiBarFill?.Length > 0 ? art.uiBarFill[0] : null, Vector2.zero);
            StretchPad(rideFillRt, 4f);
            var rideFill = rideFillRt.GetComponent<Image>();
            rideFill.type = Image.Type.Filled;
            rideFill.fillMethod = Image.FillMethod.Horizontal;
            rideFill.fillAmount = 1f;
            rideBar.gameObject.SetActive(false);

            // Boss Bar.
            var bossBar = CreatePanelImage("BossBar", root, art.uiBarFrame, new Vector2(300f, 24f));
            bossBar.anchorMin = new Vector2(0.5f, 1f);
            bossBar.anchorMax = new Vector2(0.5f, 1f);
            bossBar.pivot = new Vector2(0.5f, 1f);
            bossBar.anchoredPosition = new Vector2(0f, -156f);
            var bossFillRt = CreateImage("Fill", bossBar, art.uiBarFill?.Length > 1 ? art.uiBarFill[1] : null, Vector2.zero);
            StretchPad(bossFillRt, 4f);
            var bossFill = bossFillRt.GetComponent<Image>();
            bossFill.type = Image.Type.Filled;
            bossFill.fillMethod = Image.FillMethod.Horizontal;
            bossFill.fillAmount = 1f;
            var bossName = CreateTmp("BossName", bossBar, "THE TOLL CRAB", 15f, MiragePalette.SunCream, TextAlignmentOptions.Center, font, outlineMat);
            bossName.rectTransform.anchorMin = new Vector2(0f, 1f);
            bossName.rectTransform.anchorMax = new Vector2(1f, 1f);
            bossName.rectTransform.pivot = new Vector2(0.5f, 0f);
            bossName.rectTransform.anchoredPosition = new Vector2(0f, 4f);
            bossName.rectTransform.sizeDelta = new Vector2(0f, 28f);
            bossName.overflowMode = TextOverflowModes.Overflow;
            bossBar.gameObject.SetActive(false);

            // Right-edge Danger Mark.
            var dangerRt = CreateImage("DangerEdgeMark", root, art.dangerEdgeMark, new Vector2(24f, 32f));
            dangerRt.anchorMin = new Vector2(1f, 0.50f);
            dangerRt.anchorMax = new Vector2(1f, 0.50f);
            dangerRt.pivot = new Vector2(1f, 0.5f);
            dangerRt.anchoredPosition = new Vector2(-8f, 0f);
            var dangerImg = dangerRt.GetComponent<Image>();
            dangerImg.enabled = false;

            // Upper-middle non-blocking Onboarding Cue pill.
            var onboardRt = CreatePanelImage("OnboardingPill", root, art.uiPanelDark, new Vector2(320f, 52f));
            onboardRt.anchorMin = new Vector2(0.5f, 0.70f);
            onboardRt.anchorMax = new Vector2(0.5f, 0.70f);
            onboardRt.anchoredPosition = Vector2.zero;
            onboardRt.GetComponent<Image>().raycastTarget = false;
            var onboardTxt = CreateTmp("Text", onboardRt, string.Empty, 18f, MiragePalette.SunCream, TextAlignmentOptions.Center, font, outlineMat);
            StretchPad(onboardTxt.rectTransform, 6f);
            onboardRt.gameObject.SetActive(false);

            // Callout text in upper-middle playband (bottom quarter strictly clear).
            var callout = CreateTmp("CalloutText", root, string.Empty, 24f, MiragePalette.DewGlint, TextAlignmentOptions.Center, font, outlineMat);
            callout.rectTransform.anchorMin = new Vector2(0.5f, 0.60f);
            callout.rectTransform.anchorMax = new Vector2(0.5f, 0.60f);
            callout.rectTransform.sizeDelta = new Vector2(360f, 44f);

            var presenter = root.gameObject.AddComponent<HudPresenter>();
            presenter.Configure(art, canteenIcons, dewText, pips, distText, flowText, pauseBtn,
                rideBar.gameObject, rideFill, bossBar.gameObject, bossFill, bossName,
                dangerImg, onboardRt.gameObject, onboardTxt, callout);
            return presenter;
        }

        private static FloatingTextManager BuildFloatingTextLayer(RectTransform parent, TMP_FontAsset font, Material outlineMat)
        {
            var layer = CreateRect("FloatingTextLayer", parent);
            StretchFull(layer);
            var mgr = layer.gameObject.AddComponent<FloatingTextManager>();
            mgr.Configure(layer, font, outlineMat, 16);
            return mgr;
        }

        private static ToastService BuildToastService(RectTransform parent, ArtLibrary art, TMP_FontAsset font, Material shadowMat)
        {
            var root = CreateRect("ToastServiceRoot", parent);
            StretchFull(root);
            var card = CreatePanelImage("ToastCard", root, art.uiPanelDark, new Vector2(320f, 56f));
            card.anchorMin = new Vector2(0.5f, 0.80f);
            card.anchorMax = new Vector2(0.5f, 0.80f);
            card.anchoredPosition = Vector2.zero;
            card.GetComponent<Image>().raycastTarget = false;

            var accentRt = CreateRect("AccentBar", card);
            accentRt.anchorMin = new Vector2(0f, 0f);
            accentRt.anchorMax = new Vector2(0f, 1f);
            accentRt.pivot = new Vector2(0f, 0.5f);
            accentRt.offsetMin = new Vector2(4f, 4f);
            accentRt.offsetMax = new Vector2(10f, -4f);
            var accentImg = accentRt.gameObject.AddComponent<Image>();
            accentImg.color = MiragePalette.DewCyan;
            accentImg.raycastTarget = false;

            var title = CreateTmp("Title", card, string.Empty, 17f, MiragePalette.BoneWhite, TextAlignmentOptions.MidlineLeft, font, shadowMat);
            title.rectTransform.anchorMin = new Vector2(0f, 0.42f);
            title.rectTransform.anchorMax = new Vector2(1f, 0.96f);
            title.rectTransform.offsetMin = new Vector2(18f, 0f);
            title.rectTransform.offsetMax = new Vector2(-10f, 0f);

            var sub = CreateTmp("Subtitle", card, string.Empty, 12f, MiragePalette.SunCream, TextAlignmentOptions.MidlineLeft, font, shadowMat);
            sub.rectTransform.anchorMin = new Vector2(0f, 0.08f);
            sub.rectTransform.anchorMax = new Vector2(1f, 0.46f);
            sub.rectTransform.offsetMin = new Vector2(18f, 0f);
            sub.rectTransform.offsetMax = new Vector2(-10f, 0f);

            var svc = root.gameObject.AddComponent<ToastService>();
            svc.Configure(card, accentImg, title, sub);
            return svc;
        }

        private static PausePresenter BuildPauseModal(RectTransform parent, ArtLibrary art, ScreenRouter router, TMP_FontAsset font, Material shadowMat)
        {
            var root = CreateRect("PausePanel", parent);
            StretchFull(root);
            var card = CreatePanelImage("Card", root, art.uiPanelDark, new Vector2(320f, 430f));
            card.anchorMin = new Vector2(0.5f, 0.5f);
            card.anchorMax = new Vector2(0.5f, 0.5f);

            var title = CreateTmp("Title", card, "PAUSED", 28f, MiragePalette.SunCream, TextAlignmentOptions.Center, font, shadowMat);
            title.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            title.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            title.rectTransform.pivot = new Vector2(0.5f, 1f);
            title.rectTransform.anchoredPosition = new Vector2(0f, -24f);
            title.rectTransform.sizeDelta = new Vector2(260f, 42f);

            var resumeBtn = CreateStyledButton("ResumeButton", card, "RESUME", 22f, new Vector2(252f, 72f),
                art.uiButtonCyan?.Length > 0 ? art.uiButtonCyan[0] : null,
                art.uiButtonCyan?.Length > 1 ? art.uiButtonCyan[1] : null,
                MiragePalette.NightInk, font, null);
            PlaceVertical(resumeBtn.GetComponent<RectTransform>(), -90f);

            var restartBtn = CreateStyledButton("RestartButton", card, "RESTART", 18f, new Vector2(252f, 68f), art.uiPanelDark, null, MiragePalette.BoneWhite, font, shadowMat);
            PlaceVertical(restartBtn.GetComponent<RectTransform>(), -176f);

            var settingsBtn = CreateStyledButton("SettingsButton", card, "SETTINGS", 18f, new Vector2(252f, 68f), art.uiPanelDark, null, MiragePalette.BoneWhite, font, shadowMat);
            PlaceVertical(settingsBtn.GetComponent<RectTransform>(), -256f);

            var wellBtn = CreateStyledButton("LastWellButton", card, "LAST WELL", 18f, new Vector2(252f, 68f), art.uiPanelDark, null, MiragePalette.BoneWhite, font, shadowMat);
            PlaceVertical(wellBtn.GetComponent<RectTransform>(), -336f);

            var presenter = root.gameObject.AddComponent<PausePresenter>();
            presenter.Configure(router, resumeBtn, restartBtn, settingsBtn, wellBtn);
            return presenter;
        }

        private static ResultsPresenter BuildResultsScreen(
            RectTransform parent,
            ArtLibrary art,
            WormWakeProfileService profile,
            ScreenRouter router,
            TMP_FontAsset font,
            Material shadowMat,
            Material outlineMat)
        {
            var root = CreateRect("ResultsPanel", parent);
            StretchFull(root);

            var wellBtn = CreateStyledButton("LastWellButton", root, "WELL", 16f, new Vector2(92f, 68f), art.uiPanelDark, null, MiragePalette.BoneWhite, font, shadowMat);
            AnchorTopLeft(wellBtn.GetComponent<RectTransform>(), new Vector2(12f, -12f));

            var card = CreatePanelImage("ResultsCard", root, art.uiPanelDark, new Vector2(396f, 600f));
            card.anchorMin = new Vector2(0.5f, 0.5f);
            card.anchorMax = new Vector2(0.5f, 0.5f);
            card.anchoredPosition = new Vector2(0f, -24f);

            var headline = CreateTmp("Headline", card, "NICE RIDE!", 28f, MiragePalette.SunCream, TextAlignmentOptions.Center, font, outlineMat);
            AnchorTopCenter(headline.rectTransform, -20f, new Vector2(360f, 44f));

            // 5 core stats (Art Bible p. 10).
            var distVal = CreateStatCell(card, "DISTANCE", "0M", new Vector2(-94f, 174f), MiragePalette.BoneWhite, font, shadowMat);
            var distDelta = CreateTmp("DistDelta", card, string.Empty, 12f, MiragePalette.SunCream, TextAlignmentOptions.Center, font, shadowMat);
            distDelta.rectTransform.anchoredPosition = new Vector2(-94f, 140f);
            distDelta.rectTransform.sizeDelta = new Vector2(170f, 20f);

            var flowVal = CreateStatCell(card, "BEST FLOW", "STILL X1", new Vector2(94f, 174f), MiragePalette.DewCyan, font, shadowMat);
            var teethVal = CreateStatCell(card, "IN TEETH", "0S", new Vector2(-94f, 88f), MiragePalette.HotMagenta, font, shadowMat);
            var relicsVal = CreateStatCell(card, "RELICS", "0", new Vector2(94f, 88f), MiragePalette.SunCream, font, shadowMat);
            var dewVal = CreateStatCell(card, "DEW EARNED", "0", new Vector2(0f, 22f), MiragePalette.DewCyan, font, shadowMat);

            // One Next Goal spotlight banner (solid Mirage NightInk, zero tint multiply).
            var goalBg = CreateRect("NextGoalBg", card);
            goalBg.anchoredPosition = new Vector2(0f, -44f);
            goalBg.sizeDelta = new Vector2(356f, 52f);
            var goalBgImg = goalBg.gameObject.AddComponent<Image>();
            goalBgImg.sprite = null;
            goalBgImg.color = MiragePalette.NightInk;
            goalBgImg.raycastTarget = false;
            var goalText = CreateTmp("NextGoalText", goalBg, "3000M TO SALT MIRROR", 14f, MiragePalette.DewCyan, TextAlignmentOptions.Center, font, shadowMat);
            StretchPad(goalText.rectTransform, 6f);

            // Featured Museum Shelf (6 slots: Dust Gray backing so missing Night Ink silhouettes pop).
            var shelfTitle = CreateTmp("ShelfTitle", card, "SHELF: SHIPWRECK", 14f, MiragePalette.BoneWhite, TextAlignmentOptions.Center, font, shadowMat);
            shelfTitle.rectTransform.anchoredPosition = new Vector2(0f, -92f);
            shelfTitle.rectTransform.sizeDelta = new Vector2(340f, 24f);

            var slots = new Image[6];
            for (int i = 0; i < 6; i++)
            {
                var slotBg = CreateRect($"ShelfSlot_{i}", card);
                slotBg.anchoredPosition = new Vector2(-135f + i * 54f, -138f);
                slotBg.sizeDelta = new Vector2(46f, 46f);
                var bgImg = slotBg.gameObject.AddComponent<Image>();
                bgImg.color = MiragePalette.DustGray;
                bgImg.raycastTarget = false;

                var iconRt = CreateImage("Icon", slotBg, null, new Vector2(36f, 36f));
                var iconImg = iconRt.GetComponent<Image>();
                iconImg.preserveAspect = true;
                iconImg.enabled = false;
                slots[i] = iconImg;
            }

            // Two buttons: 1 Cyan (RIDE AGAIN) + 1 Violet Ad (DOUBLE DEW).
            var rideAgainBtn = CreateStyledButton("RideAgainButton", card, "RIDE AGAIN", 18f, new Vector2(180f, 74f),
                art.uiButtonCyan?.Length > 0 ? art.uiButtonCyan[0] : null,
                art.uiButtonCyan?.Length > 1 ? art.uiButtonCyan[1] : null,
                MiragePalette.NightInk, font, null);
            rideAgainBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(-94f, -234f);

            var doubleDewBtn = CreateStyledButton("DoubleDewButton", card, "30S+ FOR 2X", 14f, new Vector2(174f, 74f),
                art.uiButtonViolet?.Length > 0 ? art.uiButtonViolet[0] : null,
                art.uiButtonViolet?.Length > 1 ? art.uiButtonViolet[1] : null,
                MiragePalette.BoneWhite, font, shadowMat);
            var ddRt = doubleDewBtn.GetComponent<RectTransform>();
            ddRt.anchoredPosition = new Vector2(96f, -234f);
            doubleDewBtn.gameObject.AddComponent<DeniedTapFeedback>();
            var ddLabel = doubleDewBtn.GetComponentInChildren<TextMeshProUGUI>();
            if (ddLabel != null)
            {
                ddLabel.rectTransform.offsetMin = new Vector2(34f, 4f);
                ddLabel.rectTransform.offsetMax = new Vector2(-8f, -4f);
            }

            var presenter = root.gameObject.AddComponent<ResultsPresenter>();
            presenter.Configure(art, profile, router, card, headline, distVal, distDelta,
                flowVal, teethVal, relicsVal, dewVal, goalText, shelfTitle, slots,
                rideAgainBtn, doubleDewBtn, ddLabel, wellBtn);
            return presenter;
        }

        private static SettingsPresenter BuildSettingsModal(
            RectTransform parent,
            ArtLibrary art,
            WormWakeProfileService profile,
            SurfCameraController cam,
            ScreenFlashController flash,
            ScreenRouter router,
            TMP_FontAsset font,
            Material shadowMat)
        {
            var root = CreateRect("SettingsPanel", parent);
            StretchFull(root);
            var card = CreatePanelImage("Card", root, art.uiPanelDark, new Vector2(380f, 628f));
            card.anchorMin = new Vector2(0.5f, 0.5f);
            card.anchorMax = new Vector2(0.5f, 0.5f);

            var title = CreateTmp("Title", card, "SETTINGS", 26f, MiragePalette.SunCream, TextAlignmentOptions.Center, font, shadowMat);
            AnchorTopCenter(title.rectTransform, -18f, new Vector2(300f, 40f));

            var (shakeBtn, shakeBadge) = CreateToggleRow(card, "SCREEN SHAKE", -68f, art, font, shadowMat);
            var (flashBtn, flashBadge) = CreateToggleRow(card, "HIT FLASHES", -144f, art, font, shadowMat);
            var (vibBtn, vibBadge) = CreateToggleRow(card, "VIBRATION", -220f, art, font, shadowMat);

            var master = CreateSliderRow(card, "MASTER", -306f, font, shadowMat);
            var music = CreateSliderRow(card, "MUSIC", -352f, font, shadowMat);
            var amb = CreateSliderRow(card, "AMBIENCE", -398f, font, shadowMat);
            var sfx = CreateSliderRow(card, "SFX", -444f, font, shadowMat);
            var ui = CreateSliderRow(card, "UI", -490f, font, shadowMat);

            var closeBtn = CreateStyledButton("CloseButton", card, "CLOSE", 18f, new Vector2(220f, 68f), art.uiPanelDark, null, MiragePalette.BoneWhite, font, shadowMat);
            PlaceVertical(closeBtn.GetComponent<RectTransform>(), -542f);

            var presenter = root.gameObject.AddComponent<SettingsPresenter>();
            presenter.Configure(profile, cam, flash, router,
                shakeBtn, shakeBadge, flashBtn, flashBadge, vibBtn, vibBadge,
                master, music, amb, sfx, ui, closeBtn);
            return presenter;
        }

        private static LastWellSubPanelsPresenter BuildSubPanels(
            RectTransform parent,
            ArtLibrary art,
            WormWakeProfileService profile,
            ScreenRouter router,
            TMP_FontAsset font,
            Material shadowMat)
        {
            var root = CreateRect("SubPanelsRoot", parent);
            StretchFull(root);

            // Museum modal (12 relic slots across 2 shelves).
            var (musPanel, musClose) = CreateModalShell(root, "MuseumPanel", "MUSEUM", art, font, shadowMat);
            var musIcons = new Image[12];
            for (int i = 0; i < 12; i++)
            {
                int row = i / 6;
                int col = i % 6;
                var slot = CreateRect($"Relic_{i}", musPanel.transform);
                slot.anchoredPosition = new Vector2(-135f + col * 54f, 108f - row * 72f);
                slot.sizeDelta = new Vector2(46f, 46f);
                var bg = slot.gameObject.AddComponent<Image>();
                bg.color = MiragePalette.DustGray;
                bg.raycastTarget = false;

                var iconRt = CreateImage("Icon", slot, null, new Vector2(36f, 36f));
                var icon = iconRt.GetComponent<Image>();
                icon.preserveAspect = true;
                musIcons[i] = icon;
            }
            var musCaption = CreateTmp("Caption", musPanel.transform, "0/12 FOUND", 14f, MiragePalette.DewCyan, TextAlignmentOptions.Center, font, shadowMat);
            musCaption.rectTransform.anchoredPosition = new Vector2(0f, -66f);
            musCaption.rectTransform.sizeDelta = new Vector2(340f, 64f);

            // Upgrades preview modal.
            var (upgPanel, upgClose) = CreateModalShell(root, "UpgradesPanel", "UPGRADES", art, font, shadowMat);
            var upgList = CreateTmp("List", upgPanel.transform,
                "DEW MAGNET   80\nPIP SLING    80\nCANTEENS    300\nSLAM POWER  LOCK\nSOFT KNEES  LOCK\nGUST LIFT   LOCK\nSTICKY BOOTS LOCK\n\nFULL SHOP IN PHASE 7",
                16f, MiragePalette.BoneWhite, TextAlignmentOptions.Center, font, shadowMat);
            upgList.rectTransform.anchoredPosition = new Vector2(0f, 22f);
            upgList.rectTransform.sizeDelta = new Vector2(340f, 280f);

            // Boards preview modal.
            var (brdPanel, brdClose) = CreateModalShell(root, "BoardsPanel", "BOARDS", art, font, shadowMat);
            var brdList = CreateTmp("List", brdPanel.transform,
                "MABEL'S SCALE  [ON]\nTEA TRAY       LOCK\nCHURCH DOOR    LOCK\nTUNING FORK    LOCK\nCROCODILE      LOCK\n\nUNLOCKS IN PHASE 7",
                16f, MiragePalette.BoneWhite, TextAlignmentOptions.Center, font, shadowMat);
            brdList.rectTransform.anchoredPosition = new Vector2(0f, 22f);
            brdList.rectTransform.sizeDelta = new Vector2(340f, 260f);

            // Daily Route preview modal.
            var (dayPanel, dayClose) = CreateModalShell(root, "DailyPanel", "DAILY ROUTE", art, font, shadowMat);
            var dayList = CreateTmp("List", dayPanel.transform,
                "SAME DUNES. SAME KITES.\nONE RULE TWIST.\n3 TRIES PER DAY.\n\nLIVE IN PHASE 7",
                16f, MiragePalette.DewCyan, TextAlignmentOptions.Center, font, shadowMat);
            dayList.rectTransform.anchoredPosition = new Vector2(0f, 22f);
            dayList.rectTransform.sizeDelta = new Vector2(340f, 220f);

            var presenter = root.gameObject.AddComponent<LastWellSubPanelsPresenter>();
            presenter.Configure(art, profile, router,
                musPanel, musCaption, musIcons, musClose,
                upgPanel, upgClose, brdPanel, brdClose, dayPanel, dayClose);
            return presenter;
        }

        private static (GameObject panel, Button closeBtn) CreateModalShell(
            RectTransform parent,
            string name,
            string heading,
            ArtLibrary art,
            TMP_FontAsset font,
            Material shadowMat)
        {
            var card = CreatePanelImage(name, parent, art.uiPanelDark, new Vector2(388f, 520f));
            card.anchorMin = new Vector2(0.5f, 0.5f);
            card.anchorMax = new Vector2(0.5f, 0.5f);
            var title = CreateTmp("Title", card, heading, 24f, MiragePalette.SunCream, TextAlignmentOptions.Center, font, shadowMat);
            AnchorTopCenter(title.rectTransform, -20f, new Vector2(320f, 38f));
            var close = CreateStyledButton("CloseButton", card, "CLOSE", 18f, new Vector2(220f, 68f), art.uiPanelDark, null, MiragePalette.BoneWhite, font, shadowMat);
            PlaceVertical(close.GetComponent<RectTransform>(), -428f);
            card.gameObject.SetActive(false);
            return (card.gameObject, close);
        }

        private static (Button btn, TextMeshProUGUI badge) CreateToggleRow(
            RectTransform parent,
            string label,
            float topOffsetY,
            ArtLibrary art,
            TMP_FontAsset font,
            Material shadowMat)
        {
            var btn = CreateStyledButton(label.Replace(" ", ""), parent, string.Empty, 16f, new Vector2(332f, 68f), art.uiPanelDark, null, MiragePalette.BoneWhite, font, shadowMat);
            PlaceVertical(btn.GetComponent<RectTransform>(), topOffsetY);
            var rt = btn.GetComponent<RectTransform>();
            var lbl = CreateTmp("RowLabel", rt, label, 16f, MiragePalette.BoneWhite, TextAlignmentOptions.MidlineLeft, font, shadowMat);
            lbl.rectTransform.anchorMin = Vector2.zero;
            lbl.rectTransform.anchorMax = Vector2.one;
            lbl.rectTransform.offsetMin = new Vector2(18f, 0f);
            lbl.rectTransform.offsetMax = new Vector2(-84f, 0f);

            var badge = CreateTmp("Badge", rt, "ON", 18f, MiragePalette.DewCyan, TextAlignmentOptions.MidlineRight, font, shadowMat);
            badge.rectTransform.anchorMin = Vector2.zero;
            badge.rectTransform.anchorMax = Vector2.one;
            badge.rectTransform.offsetMin = new Vector2(180f, 0f);
            badge.rectTransform.offsetMax = new Vector2(-18f, 0f);
            return (btn, badge);
        }

        private static Slider CreateSliderRow(RectTransform parent, string label, float topOffsetY, TMP_FontAsset font, Material shadowMat)
        {
            var row = CreateRect($"Slider_{label}", parent);
            row.anchorMin = new Vector2(0.5f, 1f);
            row.anchorMax = new Vector2(0.5f, 1f);
            row.pivot = new Vector2(0.5f, 1f);
            row.anchoredPosition = new Vector2(0f, topOffsetY);
            row.sizeDelta = new Vector2(332f, 38f);

            var lbl = CreateTmp("Label", row, label, 14f, MiragePalette.BoneWhite, TextAlignmentOptions.MidlineLeft, font, shadowMat);
            lbl.rectTransform.anchorMin = new Vector2(0f, 0f);
            lbl.rectTransform.anchorMax = new Vector2(0.36f, 1f);
            lbl.rectTransform.offsetMin = Vector2.zero;
            lbl.rectTransform.offsetMax = Vector2.zero;

            var sGo = new GameObject("Slider");
            sGo.transform.SetParent(row, false);
            var sRt = sGo.AddComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0.38f, 0.2f);
            sRt.anchorMax = new Vector2(1f, 0.8f);
            sRt.offsetMin = Vector2.zero;
            sRt.offsetMax = Vector2.zero;

            var bg = CreateRect("Background", sRt);
            StretchFull(bg);
            var bgImg = bg.gameObject.AddComponent<Image>();
            bgImg.color = MiragePalette.NightInk;

            var fillArea = CreateRect("FillArea", sRt);
            StretchPad(fillArea, 3f);
            var fill = CreateRect("Fill", fillArea);
            StretchFull(fill);
            var fillImg = fill.gameObject.AddComponent<Image>();
            fillImg.color = MiragePalette.DewCyan;

            var handleArea = CreateRect("HandleSlideArea", sRt);
            StretchPad(handleArea, 2f);
            var handle = CreateRect("Handle", handleArea);
            handle.sizeDelta = new Vector2(18f, 26f);
            var handleImg = handle.gameObject.AddComponent<Image>();
            handleImg.color = MiragePalette.BoneWhite;

            var slider = sGo.AddComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handleImg;
            return slider;
        }

        private static TextMeshProUGUI CreateStatCell(
            RectTransform parent,
            string label,
            string initialValue,
            Vector2 pos,
            Color valColor,
            TMP_FontAsset font,
            Material shadowMat)
        {
            var lbl = CreateTmp($"{label}_Lbl", parent, label, 12f, MiragePalette.DustGray, TextAlignmentOptions.Center, font, shadowMat);
            lbl.rectTransform.anchoredPosition = new Vector2(pos.x, pos.y + 18f);
            lbl.rectTransform.sizeDelta = new Vector2(170f, 18f);

            var val = CreateTmp($"{label}_Val", parent, initialValue, 22f, valColor, TextAlignmentOptions.Center, font, shadowMat);
            val.rectTransform.anchoredPosition = new Vector2(pos.x, pos.y - 6f);
            val.rectTransform.sizeDelta = new Vector2(170f, 30f);
            return val;
        }

        private static GameObject CreateHitBorder(RectTransform parent)
        {
            var go = new GameObject("HitFlashBorder");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            StretchFull(rt);
            AddStrip(rt, "Top", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -10), Vector2.zero);
            AddStrip(rt, "Bottom", new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, 10));
            AddStrip(rt, "Left", new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(10, 0));
            AddStrip(rt, "Right", new Vector2(1, 0), new Vector2(1, 1), new Vector2(-10, 0), Vector2.zero);
            go.SetActive(false);
            return go;
        }

        private static void AddStrip(RectTransform parent, string name, Vector2 min, Vector2 max, Vector2 offMin, Vector2 offMax)
        {
            var rt = CreateRect(name, parent);
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = offMin;
            rt.offsetMax = offMax;
            var img = rt.gameObject.AddComponent<Image>();
            img.color = MiragePalette.HotMagenta;
            img.raycastTarget = false;
        }

        private static void PlaceNavButton(Button btn, float x)
        {
            var rt = btn.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(x, 22f);
        }

        private static GameObject CreateDot(string name, Transform parent, Color color)
        {
            var rt = CreateRect(name, parent);
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-6f, -6f);
            rt.sizeDelta = new Vector2(10f, 10f);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return rt.gameObject;
        }

        private static Button CreateStyledButton(
            string name,
            Transform parent,
            string label,
            float fontSize,
            Vector2 size,
            Sprite normalSprite,
            Sprite pressedSprite,
            Color textColor,
            TMP_FontAsset font,
            Material mat)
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
            string name,
            Transform parent,
            string text,
            float size,
            Color color,
            TextAlignmentOptions align,
            TMP_FontAsset font,
            Material mat)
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
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void StretchPad(RectTransform rt, float pad)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(pad, pad);
            rt.offsetMax = new Vector2(-pad, -pad);
        }

        private static void AnchorTopLeft(RectTransform rt, Vector2 pos)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
        }

        private static void AnchorTopRight(RectTransform rt, Vector2 pos)
        {
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = pos;
        }

        private static void AnchorTopCenter(RectTransform rt, float topY, Vector2 size)
        {
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, topY);
            rt.sizeDelta = size;
        }

        private static void AnchorLeft(RectTransform rt, Vector2 pos)
        {
            rt.anchorMin = new Vector2(0f, 0.5f);
            rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = pos;
        }

        private static void PlaceVertical(RectTransform rt, float topOffsetY)
        {
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, topOffsetY);
        }
    }
}
