using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;

namespace WormWake.Tests
{
    public class WormWakePhase2EditModeTests
    {
        private GameTuningConfig LoadTuning()
        {
            var tuning = AssetDatabase.LoadAssetAtPath<GameTuningConfig>("Assets/Data/GameTuningConfig.asset");
            Assert.IsNotNull(tuning);
            return tuning;
        }

        [Test]
        public void FlowSystem_ProgressesStillBreezeGaleStormAndHalvesWithSilkScarf()
        {
            var tuning = LoadTuning();
            var sim = new FlowAndRewardSimulation();
            sim.Reset(tuning);

            Assert.AreEqual(FlowStage.Still, sim.Stage);
            Assert.AreEqual(1, sim.FlowMultiplier);

            for (int i = 0; i < 3; i++) sim.RegisterCleanMove(tuning);
            Assert.AreEqual(FlowStage.Breeze, sim.Stage);
            Assert.AreEqual(2, sim.FlowMultiplier);

            for (int i = 0; i < 3; i++) sim.RegisterCleanMove(tuning);
            Assert.AreEqual(FlowStage.Gale, sim.Stage);
            Assert.AreEqual(3, sim.FlowMultiplier);

            for (int i = 0; i < 3; i++) sim.RegisterCleanMove(tuning);
            Assert.AreEqual(FlowStage.Storm, sim.Stage);
            Assert.AreEqual(4, sim.FlowMultiplier);

            // Plain landing preserves Flow.
            sim.HandlePlainLanding();
            Assert.AreEqual(9, sim.CleanMoves);

            // Silk Scarf halves Flow instead of ending it.
            var silk = RunKiteModifiers.Build(new[] { KiteType.SilkScarf });
            sim.HandleFacePlant(tuning, silk);
            Assert.AreEqual(4, sim.CleanMoves);
            Assert.AreEqual(FlowStage.Breeze, sim.Stage);

            // Without Silk Scarf, face plant ends Flow.
            sim.HandleFacePlant(tuning, RunKiteModifiers.Build(null));
            Assert.AreEqual(0, sim.CleanMoves);
            Assert.AreEqual(FlowStage.Still, sim.Stage);
        }

        [Test]
        public void WakeSystem_PaysZeroWithoutFlowAndScalesAcrossSafeRumbleTeeth()
        {
            var tuning = LoadTuning();
            var kite = RunKiteModifiers.Build(null);
            var sim = new FlowAndRewardSimulation();
            sim.Reset(tuning);

            // Flow == 0 -> Teeth pays NOTHING (GDD p. 5).
            for (int i = 0; i < 60; i++) sim.StepWake(1f / 60f, WakeZone.Teeth, tuning, kite);
            Assert.AreEqual(0, sim.RunDew);

            // With Flow = 1 (Still x1), Safe pays 0, Rumble pays 3/s, Teeth pays 16/s.
            sim.RegisterCleanMove(tuning);
            for (int i = 0; i < 60; i++) sim.StepWake(1f / 60f, WakeZone.Safe, tuning, kite);
            Assert.AreEqual(0, sim.RunDew);

            for (int i = 0; i < 60; i++) sim.StepWake(1f / 60f, WakeZone.Rumble, tuning, kite);
            Assert.AreEqual(3, sim.RunDew);

            int beforeTeeth = sim.RunDew;
            for (int i = 0; i < 60; i++) sim.StepWake(1f / 60f, WakeZone.Teeth, tuning, kite);
            Assert.AreEqual(16, sim.RunDew - beforeTeeth);
        }

        [Test]
        public void SlamChains_PayEscalatingDewAndAwardAirMailAtFive()
        {
            var tuning = LoadTuning();
            var kite = RunKiteModifiers.Build(null);
            var sim = new FlowAndRewardSimulation();
            sim.Reset(tuning);

            var tricks = new List<TrickType>();
            sim.OnTrickAwarded += (t, _) => tricks.Add(t);

            int s1 = sim.AwardSlam(1, WakeZone.Safe, tuning, kite);
            int s2 = sim.AwardSlam(2, WakeZone.Safe, tuning, kite);
            int s3 = sim.AwardSlam(3, WakeZone.Safe, tuning, kite);
            int s4 = sim.AwardSlam(4, WakeZone.Safe, tuning, kite);
            int s5 = sim.AwardSlam(5, WakeZone.Safe, tuning, kite);

            Assert.Greater(s2, s1);
            Assert.Greater(s3, s2);
            Assert.Greater(s4, s3);
            Assert.Greater(s5, s4);
            Assert.Contains(TrickType.AirMail, tricks);
        }

        [Test]
        public void NamedTricks_DentalWorkLastStopAndToothFairyAwardDewAndFlow()
        {
            var tuning = LoadTuning();
            var kite = RunKiteModifiers.Build(null);
            var sim = new FlowAndRewardSimulation();
            sim.Reset(tuning);

            var tricks = new List<TrickType>();
            sim.OnTrickAwarded += (t, _) => tricks.Add(t);

            sim.AwardSlam(1, WakeZone.Teeth, tuning, kite);
            Assert.Contains(TrickType.DentalWork, tricks);

            sim.BeginWormRide();
            sim.StepWormRideRelics(0.5f, tuning);
            sim.CompleteWormRideSafe(0.4f, tuning, kite);
            Assert.Contains(TrickType.LastStop, tricks);

            sim.EvaluateToothFairyTransition(WakeZone.Teeth, WakeZone.Rumble, 1, tuning, kite, 10f);
            Assert.Contains(TrickType.ToothFairy, tricks);
            Assert.Greater(sim.RunDew, 0);
            Assert.GreaterOrEqual(sim.CleanMoves, 3);
        }

        [Test]
        public void WormRideRelics_SpawnOnIntervalBankOnSafeExitAndLoseOnDive()
        {
            var tuning = LoadTuning();
            var kite = RunKiteModifiers.Build(null);
            var sim = new FlowAndRewardSimulation();
            sim.Reset(tuning);

            sim.BeginWormRide();
            for (int i = 0; i < 120; i++) sim.StepWormRideRelics(1f / 60f, tuning);
            Assert.AreEqual(2, sim.UnsavedWormRideRelics.Count);

            int saved = sim.CompleteWormRideSafe(2f, tuning, kite);
            Assert.AreEqual(2, saved);
            Assert.AreEqual(2, sim.SavedRunRelics.Count);
            Assert.AreEqual(0, sim.UnsavedWormRideRelics.Count);

            sim.BeginWormRide();
            for (int i = 0; i < 120; i++) sim.StepWormRideRelics(1f / 60f, tuning);
            int lost = sim.FailWormRideDive();
            Assert.AreEqual(2, lost);
            Assert.AreEqual(2, sim.LastLostWormRideRelics.Count);
            Assert.AreEqual(2, sim.SavedRunRelics.Count);
        }

        [Test]
        public void OasisHealing_RequiresFiveCleanMovesOrSlamsSinceLastOasis()
        {
            var tuning = LoadTuning();
            var prog = RunProgressionModifiers.Compute(tuning, null, null);
            var kite = RunKiteModifiers.Build(null);

            var tavi = new TaviSurfSimulation();
            tavi.Reset(0f, 0f, tuning, prog, kite);
            tavi.ApplyDamage(1, tuning);
            Assert.AreEqual(2, tavi.Canteens);

            var sim = new FlowAndRewardSimulation();
            sim.Reset(tuning);
            for (int i = 0; i < 4; i++) sim.RegisterCleanMove(tuning);

            // 4 moves < 5 required -> no refill.
            Assert.IsFalse(sim.TryOasisHeal(tavi, tuning));
            Assert.AreEqual(2, tavi.Canteens);

            // 5 moves >= 5 required -> refills 1 canteen.
            for (int i = 0; i < 5; i++) sim.RegisterCleanMove(tuning);
            Assert.IsTrue(sim.TryOasisHeal(tavi, tuning));
            Assert.AreEqual(3, tavi.Canteens);
        }

        [Test]
        public void GoldenHourAndFirstRunDirector_TriggerBeatsAndProtectBeforeFirstWormRide()
        {
            var tuning = LoadTuning();
            var rewards = new FlowAndRewardSimulation();
            rewards.Reset(tuning);

            rewards.StepGoldenHour(60.1f, tuning);
            Assert.IsTrue(rewards.IsGoldenHourActive);
            rewards.StepGoldenHour(6.1f, tuning);
            Assert.IsFalse(rewards.IsGoldenHourActive);

            var beats = new List<OnboardingBeatKind>();
            var director = new FirstRunDirector();
            director.OnBeatTriggered += (kind, _) => beats.Add(kind);
            director.Reset(true);

            Assert.IsTrue(director.IsFirstRunProtected);
            Assert.Contains(OnboardingBeatKind.Prompt, beats);

            // Nobody does the three lessons here, so each one waits its full time.
            for (int i = 0; i < 95; i++) director.Step(1f);
            Assert.Contains(OnboardingBeatKind.SpawnSingleScuttle, beats);
            Assert.Contains(OnboardingBeatKind.SpawnDoubleScuttleWithDew, beats);
            Assert.Contains(OnboardingBeatKind.WakeMabel, beats);
            Assert.Contains(OnboardingBeatKind.TriggerOasis, beats);
            Assert.Contains(OnboardingBeatKind.TriggerEasyWormRide, beats);
            CollectionAssert.DoesNotContain(beats, OnboardingBeatKind.SpawnFirstPrickler, "The first Prickler waits for the first ride.");
            Assert.IsTrue(director.IsFirstRunProtected, "Protection lasts until the first ride.");

            director.NotifyFirstWormRideCompleted();
            Assert.IsFalse(director.IsFirstRunProtected);
            for (int i = 0; i < 5; i++) director.Step(1f);
            Assert.Contains(OnboardingBeatKind.SpawnFirstPrickler, beats);
            Assert.Contains(OnboardingBeatKind.CompleteTutorial, beats);
        }
    }
}
