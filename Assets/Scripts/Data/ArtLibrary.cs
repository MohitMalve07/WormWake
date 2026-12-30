using UnityEngine;

namespace WormWake
{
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
        public Sprite[] uiDangerMark;
        public Sprite[] uiMabelPips;
        public Sprite uiLogoWormWake;
        public Sprite uiLastWellMenuBg;
    }
}
