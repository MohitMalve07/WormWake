using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace WormWake.Tests
{
    /// <summary>Stage 1: bosses must be reachable with normal input, never by teleporting Tavi.</summary>
    public class WormWakeStage1EditModeTests
    {
        private const float Dt = 1f / 60f;

        private GameTuningConfig _tuning;
        private DuneChunkConfig[] _chunks;

        [SetUp]
        public void SetUp()
        {
            _tuning = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameTuningConfig>("Assets/Data/GameTuningConfig.asset"));
            _chunks = AssetDatabase.FindAssets("t:DuneChunkConfig", new[] { "Assets/Data/Chunks" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .OrderBy(p => p, System.StringComparer.Ordinal)
                .Select(AssetDatabase.LoadAssetAtPath<DuneChunkConfig>)
                .ToArray();
            Assert.IsNotEmpty(_chunks);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_tuning);

        private delegate void BossStep(TaviSurfSimulation tavi, DuneHeightfield terrain, RunKiteModifiers kites);

        /// <summary>Rides the dunes where the boss really lives: dive on downhills, float elsewhere (or hold all the time).</summary>
        private void Ride(int seed, float distance, float topSpeed, float seconds, bool alwaysHold, System.Action<float, DuneHeightfield> start, BossStep step, System.Func<bool> isOver, System.Func<bool> jumps = null)
        {
            _tuning.maxSpeed = topSpeed;
            var terrain = new DuneHeightfield();
            float from = WorldScale.TraveledToWorldX(distance);
            terrain.Initialize(_chunks, new SeededGeneratorRng(seed), from + 800f);
            var prog = RunProgressionModifiers.Compute(_tuning, null, null);
            var kites = RunKiteModifiers.Build(null);
            var tavi = new TaviSurfSimulation();
            tavi.Reset(from, terrain.GetHeight(from), _tuning, prog, kites);

            bool started = false;
            for (int i = 0; i < seconds * 60f && !isOver(); i++)
            {
                terrain.EnsureGeneratedAhead(tavi.X, 520f);
                terrain.PruneBehind(tavi.X - 320f);
                bool hold = alwaysHold || terrain.GetSlope(tavi.X + tavi.Vx * 0.1f) < -0.12f;
                tavi.Step(Dt, new InputFrame { IsHolding = hold, GustFlickTriggered = tavi.Mode == TaviRideMode.GroundedDune && jumps != null && jumps() }, terrain, null, _tuning, prog, kites);

                if (!started && tavi.X > from + 300f)
                {
                    started = true;
                    start(tavi.X, terrain);
                }
                if (started) step(tavi, terrain, kites);
            }
        }

        [TestCase(100f)]
        [TestCase(150f)]
        [TestCase(190f)]
        public void TollCrab_IsBeatenWithNormalInputAtAnySpeed(float topSpeed)
        {
            int wins = 0;
            for (int seed = 0; seed < 10; seed++)
            {
                var crab = new TollCrabSimulation();
                Ride(seed, _tuning.tollCrabDistance, topSpeed, 90f, false, crab.StartEncounter, (tavi, terrain, kites) =>
                {
                    crab.Step(Dt, tavi.X, terrain, out _);
                    if (crab.IsClawVulnerable && tavi.Mode == TaviRideMode.Airborne && tavi.Vy <= 20f
                        && crab.IsClawTouching(tavi.X, tavi.Y) && crab.TryRegisterClawSlam())
                        tavi.ApplySlamBounce(_tuning, kites);
                }, () => crab.Phase == TollCrabPhase.Defeated || crab.Phase == TollCrabPhase.Leaving, 
                    // Too slow to fly off most crests, so this rider has to swipe up to reach the claw.
                    () => topSpeed <= 100f && crab.IsClawVulnerable);
                if (crab.Phase == TollCrabPhase.Defeated) wins++;
            }
            Assert.GreaterOrEqual(wins, 8, $"Beat the Toll Crab in {wins}/10 rides at {topSpeed} m/s.");
        }

        [TestCase(100f)]
        [TestCase(150f)]
        [TestCase(190f)]
        public void KiteBaron_IsBeatenWithNormalInputAtAnySpeed(float topSpeed)
        {
            int wins = 0;
            for (int seed = 0; seed < 10; seed++)
            {
                var baron = new KiteBaronSimulation();
                var birds = new List<Vector2>();
                Ride(seed, _tuning.kiteBaronDistance, topSpeed, 90f, false, baron.StartEncounter, (tavi, terrain, kites) =>
                {
                    baron.Step(Dt, tavi.X, terrain, out bool sendBird);
                    if (sendBird) birds.Add(new Vector2(tavi.X + 52f, terrain.GetHeight(tavi.X + 52f) + 18f));
                    // Same contact rule the spawner uses for a Scuttle: Tavi radius 10 + bird radius 12.
                    int hit = birds.FindIndex(b => Vector2.Distance(b, new Vector2(tavi.X, tavi.Y + 10f)) <= 22f);
                    if (hit >= 0 && (tavi.Mode == TaviRideMode.Airborne || tavi.Vy <= 15f))
                    {
                        birds.RemoveAt(hit);
                        tavi.ApplySlamBounce(_tuning, kites);
                    }
                    if (tavi.Mode == TaviRideMode.Airborne && baron.IsKnotTouching(tavi.X, tavi.Y) && baron.TryPopKnot())
                        tavi.ApplySlamBounce(_tuning, kites);
                }, () => baron.Phase == KiteBaronPhase.Defeated || baron.Phase == KiteBaronPhase.Leaving);
                if (baron.Phase == KiteBaronPhase.Defeated) wins++;
            }
            Assert.GreaterOrEqual(wins, 8, $"Beat the Kite Baron in {wins}/10 rides at {topSpeed} m/s.");
        }

        [Test]
        public void UnbeatenBosses_LeaveOnceSoonAfterSixtySeconds()
        {
            var crab = new TollCrabSimulation();
            var baron = new KiteBaronSimulation();
            crab.StartEncounter(5000f, null);
            baron.StartEncounter(8500f, null);
            var leftAt = new List<float>();
            float t = 0f;
            crab.OnLeft += () => leftAt.Add(t);
            baron.OnLeft += () => leftAt.Add(t);

            for (; t < 90f; t += Dt)
            {
                crab.Step(Dt, 5000f + t * 150f, null, out _);
                baron.Step(Dt, 8500f + t * 150f, null, out _);
            }

            Assert.AreEqual(2, leftAt.Count, "Each boss leaves exactly once.");
            foreach (float at in leftAt)
            {
                Assert.GreaterOrEqual(at, 60f);
                Assert.LessOrEqual(at, 65f);
            }
            Assert.AreEqual(TollCrabPhase.Inactive, crab.Phase);
            Assert.AreEqual(KiteBaronPhase.Inactive, baron.Phase);
        }

        [Test]
        public void OnDamaged_FiresForDamageButNeverForRefillOrRevive()
        {
            var tavi = new TaviSurfSimulation();
            tavi.Reset(0f, 0f, _tuning, RunProgressionModifiers.Compute(_tuning, null, null), RunKiteModifiers.Build(null));
            int damaged = 0;
            tavi.OnDamaged += () => damaged++;

            Assert.IsTrue(tavi.ApplyDamage(3, _tuning));
            Assert.AreEqual(1, damaged);
            Assert.IsFalse(tavi.IsAlive);

            tavi.ReviveWithTickle(_tuning);
            Assert.Greater(tavi.InvulnerabilityTimer, 0f);
            tavi.RefillCanteen(1);
            Assert.AreEqual(2, tavi.Canteens);
            Assert.AreEqual(1, damaged, "Healing while invulnerable must not count as a hit.");
        }

        [Test]
        public void ReleaseBuilds_NeverOfferOrPayMockAds()
        {
            var go = new GameObject("Ads");
            try
            {
                var ads = go.AddComponent<RewardedAdManager>();
                ads.SetProvider(ads.CreateDefaultProvider(allowMock: false));
                foreach (RewardedAdPlacement p in System.Enum.GetValues(typeof(RewardedAdPlacement)))
                {
                    Assert.IsFalse(RewardedAdManager.CanOffer(ads, p), $"{p} must be hidden.");
                    var result = RewardedAdResult.Completed;
                    ads.ShowRewardedAd(p, r => result = r);
                    Assert.AreEqual(RewardedAdResult.Unavailable, result);
                }

                ads.SetProvider(ads.CreateDefaultProvider(allowMock: true));
                Assert.IsTrue(RewardedAdManager.CanOffer(ads, RewardedAdPlacement.Tickle));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
