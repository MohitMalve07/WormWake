using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace WormWake.Tests
{
    public class WormWakeStage2EditModeTests
    {
        private static GameTuningConfig Tuning =>
            AssetDatabase.LoadAssetAtPath<GameTuningConfig>("Assets/Data/GameTuningConfig.asset");

        [Test]
        public void FirstRun_RepeatsEasyLungeUntilRideThenFinishes()
        {
            var beats = new List<OnboardingBeatKind>();
            var director = new FirstRunDirector();
            director.OnBeatTriggered += (kind, _) => beats.Add(kind);
            director.Reset(true);

            for (int i = 0; i < 144 * 60; i++) director.Step(1f / 60f);
            int lunges = beats.Count(b => b == OnboardingBeatKind.TriggerEasyWormRide);
            Assert.That(lunges, Is.InRange(9, 11), "One at 45 s plus three lessons of 8 s, then about every 8 s.");
            Assert.IsTrue(director.IsActive);
            Assert.IsTrue(director.IsFirstRunProtected);

            director.NotifyFirstWormRideCompleted();
            for (int i = 0; i < 5 * 60; i++) director.Step(1f / 60f);
            Assert.AreEqual(lunges, beats.Count(b => b == OnboardingBeatKind.TriggerEasyWormRide));
            Assert.AreEqual(OnboardingBeatKind.CompleteTutorial, beats[beats.Count - 1]);
            Assert.AreEqual(OnboardingBeatKind.SpawnFirstPrickler, beats[beats.Count - 2]);
            Assert.IsFalse(director.IsActive);
        }

        [Test]
        public void EncounterScheduler_StartOffsetMovesEveryEvent()
        {
            var normal = new EncounterScheduler();
            var shifted = new EncounterScheduler();
            normal.ResetFromDefaultSchedule(Tuning);
            shifted.ResetFromDefaultSchedule(Tuning, 5200);
            Assert.AreEqual(normal.RemainingCount, shifted.RemainingCount);
            while (normal.HasNext)
            {
                Assert.AreEqual(normal.Next.Type, shifted.Next.Type);
                Assert.AreEqual(normal.Next.TriggerDistanceMeters + 5200, shifted.Next.TriggerDistanceMeters);
                normal.Begin();
                normal.End(0);
                shifted.Begin();
                shifted.End(0);
            }
        }

        [Test]
        public void DailyKiteDeck_NeverRepeatsOrDealsTheFreeKite()
        {
            for (int day = 0; day < 400; day++)
            {
                var spec = DailyRouteService.BuildDailyRouteSpec(20260101 + day);
                CollectionAssert.AllItemsAreUnique(spec.KiteDeck);
                CollectionAssert.AreEqual(spec.GuaranteedKiteOffer, DailyRouteService.GetDailyKiteOffer(in spec, 0));
                bool hasFree = DailyRouteService.TryGetTwistKite(spec.Twist, out KiteType free);
                Assert.AreEqual(hasFree ? 9 : 10, spec.KiteDeck.Length);
                if (hasFree) CollectionAssert.DoesNotContain(spec.KiteDeck, free);
                for (int offer = 0; offer < 4; offer++)
                    CollectionAssert.AllItemsAreUnique(DailyRouteService.GetDailyKiteOffer(in spec, offer));
            }
        }
    }
}
