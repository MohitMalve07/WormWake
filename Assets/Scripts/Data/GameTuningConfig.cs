using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Single source of truth for WormWake's GDD starting numbers and pacing constants.
    /// One world meter equals one pixel of the 216 x 384 portrait canvas (16 PPU). Milestones, difficulty and visits are in
    /// traveled meters, see <see cref="WorldScale.ToTraveled"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "WormWake/Game Tuning Config", fileName = "GameTuningConfig")]
    public class GameTuningConfig : ScriptableObject
    {
        [Header("Canvas & Camera")]
        public int refResolutionX = 216;
        public int refResolutionY = 384;
        public int pixelsPerUnit = 16;
        public int taviLeftOffsetPx = 52;
        public int taviCloseOffsetPx = 100;
        public int lookAheadMeters = 164;

        // The whole ride runs at 0.8x the GDD's speeds: speeds and jumps x0.8, gravity x0.64. Every arc keeps its
        // shape, so the dunes ride the same, but there is 25% more time to see and answer what comes.
        [Header("Surfing Physics")]
        public float minSpeed = 56f;
        public float maxSpeed = 152f;
        public float lightGravity = 134f;
        public float heavyGravity = 410f;
        public float cleanLandingAngleDeg = 45f;
        /// <summary>For a landing exactly along the slope. Fades to nothing at the clean angle.</summary>
        public float cleanLandingSpeedBoost = 13f;
        public float slamBounceUp = 140f;
        public float slamBounceForward = 13f;
        public float gustUpSpeed = 96f;
        /// <summary>Gravity while crouched on a downhill.</summary>
        public float tuckGravity = 192f;
        /// <summary>Speed kept at worst: by a dive onto flat sand, by one onto a slope just too gentle to face-plant, and by a glide.</summary>
        public float blindDiveSpeedKeep = 0.88f;
        public float steepDiveSpeedKeep = 0.8f;
        public float plainLandingSpeedKeep = 0.88f;
        /// <summary>Diving into a climb about this steep is a face plant.</summary>
        public float facePlantSlopeDeg = 40f;
        public float facePlantSpeedKeep = 0.65f;
        /// <summary>Forward push of a full drag, in m/s per second: in a dive, and while gliding.</summary>
        public float diveSteer = 154f;
        public float airSteer = 60f;
        /// <summary>Speed kept when swiping up: height is bought with speed.</summary>
        public float swipeUpSpeedKeep = 0.9f;
        /// <summary>Each swipe up in a row is this much weaker, down to the floor. A clean landing, a slam or a rest on sand restores it.</summary>
        public float swipeUpTireStep = 0.35f;
        public float swipeUpTireFloor = 0.3f;
        public float swipeUpRestSeconds = 1.5f;
        public float swipeUpMm = 4f;
        public float leanDeadMm = 2.5f;
        public float leanFullMm = 12f;
        public float facePlantStuckSeconds = 0.35f;

        [Header("Momentum")]
        /// <summary>Won by a perfect landing ridden out crouched, from the fourth in a row on. The first one pays half. 1 = full momentum.</summary>
        public float momentumPerSlide = 0.35f;
        /// <summary>Lost by the worst landing that is not a face plant.</summary>
        public float momentumMissLoss = 0.08f;
        /// <summary>A hit or a full face plant leaves this share.</summary>
        public float momentumHitKeep = 0.5f;
        /// <summary>Seconds after a clean landing or a slam before momentum starts to fade, and from full to nothing.</summary>
        public float momentumHoldSeconds = 5f;
        public float momentumFadeSeconds = 14f;
        /// <summary>At full momentum: extra top speed, and the share of a climb's cost that is spared.</summary>
        public float momentumTopSpeed = 28f;
        public float momentumClimbRelief = 0.5f;
        /// <summary>At full momentum the board planes over sand this much steeper before it digs in. The mistake costs momentum instead of a stop.</summary>
        public float momentumPlaneDeg = 24f;

        [Header("Dunes")]
        public float duneMinWidth = 100f;
        public float duneMaxWidth = 175f;
        public float duneMaxHeight = 44f;

        [Header("Mabel & The Wake")]
        /// <summary>Her speed while she chases, at the start and after the ramp.</summary>
        public float mabelStartSpeed = 90f;
        public float mabelMaxSpeed = 168f;
        public float mabelSpeedRampDistance = 4000f;
        public float mabelLungeSpeedBonus = 27f;
        public float mabelLungeDuration = 4f;
        /// <summary>Behind Tavi between visits. Faster than someone who does nothing, slower than anyone who surfs.</summary>
        public float mabelTrailSpeed = 85f;
        /// <summary>Quiet traveled meters between two visits, at the start and from 9,000 m.</summary>
        public float mabelVisitGapEarly = 780f;
        public float mabelVisitGapLate = 660f;
        /// <summary>Seconds she chases before she leaps, at the start and once she is at full speed.</summary>
        public float mabelHuntSecondsEarly = 6f;
        public float mabelHuntSecondsLate = 9f;
        public float mabelMaxLagMeters = 200f;
        public float wakeRumbleDistance = 130f;
        public float wakeTeethDistance = 70f;
        public float wakeRumbleDewPerSec = 3f;
        public float wakeTeethDewPerSec = 16f;
        public float wormRideDuration = 6f;
        public float wormRideRelicInterval = 1.2f;

        [Header("Flow & Combat")]
        public int flowBreezeThreshold = 3;
        public int flowGaleThreshold = 6;
        public int flowStormThreshold = 9;
        public int startingCanteens = 3;
        public float invulnerabilitySeconds = 1.6f;
        public float enemyWarningFlashSeconds = 0.3f;
        public float bossWarningFlashSeconds = 0.5f;
        public float dangerEdgeMarkSeconds = 0.4f;
        public float slamHitstopSeconds = 0.05f;
        public float slamShakeStrength = 0.24f;

        [Header("Pacing & Milestones")]
        public int oasisIntervalMeters = 1500;
        public int oasisHealMovesRequired = 5;
        public float goldenHourIntervalSeconds = 60f;
        public float goldenHourDurationSeconds = 6f;
        public int saltMirrorDistance = 3000;
        public int tollCrabDistance = 5000;
        public int sunkenCityDistance = 6000;
        public int kiteBaronDistance = 8500;
        public int blackGlassDistance = 9000;
        public int mabelBossDistance = 12000;
        public int difficultyBlendMeters = 400;
        public int minEncounterGapMeters = 300;
        /// <summary>Empty sand between two enemy groups at the start and from 9,000 m. Keep both wider than the 216 m screen.</summary>
        public float restMetersEarly = 320f;
        public float restMetersLate = 220f;
    }
}
