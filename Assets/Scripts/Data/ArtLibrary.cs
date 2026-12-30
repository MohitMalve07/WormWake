using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Registry ScriptableObject populated in Phase 3+ with Pixel-Core exported sprites and VFX strips.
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

        [Header("World & Pickups")]
        public Sprite dewSprite;
        public Sprite canteenFull;
        public Sprite canteenEmpty;
        public Sprite[] kiteSprites;
        public Sprite[] relicSprites;
        public Sprite dangerEdgeMark;
    }
}
