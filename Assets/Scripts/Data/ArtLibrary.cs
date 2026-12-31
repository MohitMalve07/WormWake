using UnityEngine;

namespace WormWake
{
    /// <summary>Order matches ICONS in Pixel-Core's 09-ui-kit.mjs.</summary>
    public enum UiIcon
    {
        Museum, Upgrades, Boards, Daily, Settings, Pause, Play, Restart, Well, Close, Prev, Next, Lock, Check,
        DewMagnet, Slingshot, Canteen, Slam, Knees, Gust, Boots,
        Flag, Flow, Teeth, Relic, Dew,
        Shake, Flash, Vibration, Master, Music, Ambience, Sfx, Tap,
        Star, Gift, Mabel, Crate, Clean, Arch
    }

    /// <summary>
    /// Registry ScriptableObject populated by WormWakeAssetImporter from Pixel-Core exported PNGs.
    /// </summary>
    [CreateAssetMenu(menuName = "WormWake/Art Library", fileName = "ArtLibrary")]
    public class ArtLibrary : ScriptableObject
    {
        [Header("Characters")]
        public Sprite[] taviRiding;
        public Sprite[] taviDiving;
        public Sprite[] taviCheering;
        public Sprite[] taviHurt;
        public Sprite[] taviStuck;
        public Sprite[] pipIdle;
        public Sprite[] pipShooting;
        public Sprite[] pipScared;
        public Sprite[] boardTilts;

        [Header("Mabel")]
        public Sprite[] mabelHeadFrames;
        public Sprite[] mabelRingAngles;
        public Sprite mabelTail;
        public Sprite[] mabelThorns;

        [Header("Enemies (Goldsand Sea)")]
        public Sprite[] enemyScuttle;
        public Sprite[] enemyPrickler;
        public Sprite[] enemySnatcher;

        [Header("Boss 1: The Toll Crab")]
        public Sprite[] bossTollCrabIdle;
        public Sprite[] bossTollCrabClaw;
        public Sprite[] bossTollCrabCracks;
        public Sprite[] bossTollCrabDefeat;

        [Header("World & Pickups")]
        public Sprite dewSprite;
        public Sprite[] dewFrames;
        public Sprite canteenFull;
        public Sprite canteenEmpty;
        public Sprite[] kiteSprites;
        public Sprite[] kiteBadges;
        public Sprite[] relicSprites;
        public Sprite dangerEdgeMark;

        [Header("VFX (14 fps)")]
        public Sprite[] fxClean;
        public Sprite[] fxSlam;
        public Sprite[] fxWormRide;
        public Sprite[] fxBite;
        public Sprite[] fxDew;
        public Sprite[] fxFacePlant;
        public Sprite[] fxMabelWake;

        [Header("Goldsand Sea Environment & Oasis")]
        public Sprite envGoldsandSky;
        public Sprite envGoldsandSun;
        public Sprite envGoldsandMesaFar;
        public Sprite envGoldsandMesaNear;
        public Sprite envGoldsandDust;
        public Sprite[] envOasisPool;
        public Sprite[] envOasisPalm;
        public Sprite envOasisTent;

        [Header("UI, Font & Last Well")]
        public Sprite[] uiFont5x7;
        public Sprite uiPanelDark;
        public Sprite[] uiButtonCyan;
        public Sprite[] uiButtonViolet;
        public Sprite uiBarFrame;
        public Sprite[] uiBarFill;
        /// <summary>Indexed by <see cref="UiIcon"/>.</summary>
        public Sprite[] uiIcons;
        /// <summary>0 plain, 1 highlighted.</summary>
        public Sprite[] uiRow;
        /// <summary>0 empty, 1 relic is home.</summary>
        public Sprite[] uiNiche;
        /// <summary>0 off, 1 on.</summary>
        public Sprite[] uiToggle;
        /// <summary>Draws a sprite's shape in one flat color, for relics still missing.</summary>
        public Material uiSilhouette;
        public Sprite[] uiDangerMark;
        public Sprite[] uiMabelPips;
        public Sprite uiLogoWormWake;
        public Sprite uiLastWellMenuBg;

        [Header("Phase 8 — Remaining Enemies & Projectile")]
        public Sprite[] enemyTumbler;
        public Sprite[] enemyFinback;
        public Sprite[] enemyPotshot;
        public Sprite[] enemySinker;
        public Sprite[] projPotshot;

        [Header("Phase 8 — Boss 2 (Kite Baron) & Boss 3 (Mabel 3-Thorn)")]
        public Sprite[] bossKiteBaronIdle;
        public Sprite[] bossKiteBaronWarn;
        public Sprite[] bossKiteBaronKnots;
        public Sprite[] bossKiteBaronDefeat;
        public Sprite[] bossMabelThorns;

        [Header("Phase 8 — Extra Kites, Full 60 Relics & Thorn Wing")]
        public Sprite[] kiteBadgesPhase8;
        public Sprite[] relicSpritesAll;
        public Sprite uiThornWing;

        [Header("Phase 8 — Salt Mirror, Sunken City & Black Glass Environments")]
        public Sprite envSaltMirrorSky;
        public Sprite envSaltMirrorMesaFar;
        public Sprite envSaltMirrorMesaNear;
        public Sprite envSaltMirrorDust;
        public Sprite envSunkenCitySky;
        public Sprite envSunkenCityMesaFar;
        public Sprite envSunkenCityMesaNear;
        public Sprite envSunkenCityDust;
        public Sprite envBlackGlassSky;
        public Sprite envBlackGlassMesaFar;
        public Sprite envBlackGlassMesaNear;
        public Sprite envBlackGlassDust;
    }
}
