using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace WormWake.Tests
{
    /// <summary>Mabel's fight played by simulated thumbs, over several deserts and at every pace.</summary>
    public class WormWakeThornFightEditModeTests
    {
        private const float Dt = 1f / 60f;
        private const int Seeds = 12;
        private DuneChunkConfig[] _chunks;
        private GameTuningConfig _tuning;

        private struct Result
        {
            public bool Won, Died, Left;
            public int Thorns, Bites;
            public float Seconds;
        }

        [SetUp]
        public void SetUp()
        {
            _tuning = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameTuningConfig>("Assets/Data/GameTuningConfig.asset"));
            _chunks = System.Array.ConvertAll(AssetDatabase.FindAssets("t:DuneChunkConfig", new[] { "Assets/Data/Chunks" }),
                g => AssetDatabase.LoadAssetAtPath<DuneChunkConfig>(AssetDatabase.GUIDToAssetPath(g)));
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_tuning);

        private Result Play(MabelFightRider rider, int seed, float topSpeed)
        {
            _tuning.maxSpeed = Mathf.Min(152f, topSpeed);
            if (topSpeed < 152f) _tuning.momentumTopSpeed = 0f;
            var prog = RunProgressionModifiers.Compute(_tuning, null, null);
            const float x0 = 20000f;
            var hf = new DuneHeightfield();
            hf.Initialize(_chunks, new SeededGeneratorRng(seed), x0 + 900f);
            var tavi = new TaviSurfSimulation();
            tavi.Reset(x0, hf.GetHeight(x0), _tuning, prog);
            var mabel = new MabelSimulation();
            mabel.Reset(x0, _tuning, prog);
            var fight = new MabelBossSimulation();
            var result = new Result();
            fight.OnMabelBefriended += () => result.Won = true;
            fight.OnLeft += () => result.Left = true;
            fight.StartEncounter(mabel);
            for (; result.Seconds < 90f && tavi.IsAlive && fight.IsActive; result.Seconds += Dt)
            {
                hf.EnsureGeneratedAhead(tavi.X, 520f);
                hf.PruneBehind(tavi.X - 320f);
                tavi.Step(Dt, rider.Decide(tavi, mabel, hf, _tuning), hf, mabel, _tuning, prog);
                mabel.Step(Dt, tavi.X, tavi.Speed, hf, _tuning, prog);
                if (mabel.CanBiteTavi(tavi.X, tavi.Y - hf.GetHeight(tavi.X)) && tavi.ApplyMabelBite(_tuning))
                {
                    mabel.NotifyBiteCompleted(tavi.X, _tuning);
                    result.Bites++;
                }
                fight.Step(Dt, tavi, mabel, _tuning);
            }
            result.Died = !tavi.IsAlive;
            result.Thorns = fight.ThornsPulled;
            return result;
        }

        [Test]
        public void DoingNothing_AlwaysEndsInDeath([Values(70f, 105f, 152f)] float topSpeed)
        {
            for (int seed = 0; seed < Seeds; seed++)
            {
                var r = Play(new MabelFightRider(MabelFightRider.Style.Idle), seed, topSpeed);
                Assert.IsTrue(r.Died, $"seed {seed}");
                Assert.AreEqual(0, r.Thorns);
                Assert.GreaterOrEqual(r.Bites, 1, $"seed {seed}"); // She may also dive with him asleep on her back.
                Assert.Less(r.Seconds, 45f);
            }
        }

        [Test]
        public void OnlyDodging_KeepsYouAlive_ButShesNotBeaten([Values(70f, 152f)] float topSpeed)
        {
            int left = 0;
            for (int seed = 0; seed < Seeds; seed++)
            {
                var r = Play(new MabelFightRider(MabelFightRider.Style.DodgesOnly), seed, topSpeed);
                Assert.IsFalse(r.Won);
                Assert.AreEqual(0, r.Thorns);
                if (r.Left)
                {
                    left++;
                    Assert.That(r.Seconds, Is.InRange(MabelBossSimulation.MaxEncounterSeconds - 0.1f, MabelBossSimulation.MaxEncounterSeconds + 20f));
                }
            }
            Assert.GreaterOrEqual(left, Seeds * 3 / 4);
        }

        [Test]
        public void SharpRidersWin_AtAnyPace([Values(70f, 105f, 152f)] float topSpeed)
        {
            int won = 0;
            for (int seed = 0; seed < Seeds; seed++)
            {
                var r = Play(new MabelFightRider(MabelFightRider.Style.Fights, 0.3f, 0.2f, seed), seed, topSpeed);
                if (r.Won) won++;
                if (r.Won) Assert.AreEqual(MabelBossSimulation.RequiredThorns, r.Thorns);
                if (r.Won) Assert.Greater(r.Seconds, 15f, "three rounds, not three seconds");
            }
            Assert.GreaterOrEqual(won, Seeds - 1);
        }

        [Test]
        public void SlowRidersGetHurt_AndSomeLose()
        {
            int lost = 0, bites = 0;
            const int rounds = 40;
            for (int seed = 0; seed < rounds; seed++)
            {
                var r = Play(new MabelFightRider(MabelFightRider.Style.Fights, 0.5f, 0.6f, seed), seed, 152f);
                if (!r.Won) lost++;
                bites += r.Bites;
            }
            Assert.That(lost, Is.InRange(rounds / 20, rounds / 2));
            Assert.Greater(bites, rounds);
        }

        [Test]
        public void ThornNeedsADive_NotJustATouch()
        {
            var prog = RunProgressionModifiers.Compute(_tuning, null, null);
            var hf = new DuneHeightfield();
            hf.Initialize(_chunks, new SeededGeneratorRng(1), 20900f);
            var mabel = new MabelSimulation();
            mabel.Reset(20000f, _tuning, prog);
            var tavi = new TaviSurfSimulation();
            tavi.Reset(20000f, 0f, _tuning, prog);
            var fight = new MabelBossSimulation();
            fight.StartEncounter(mabel);
            for (int i = 0; i < 60 * 20 && !(mabel.IsThornUp && mabel.Leap >= 1f); i++) mabel.Step(Dt, 20000f, 100f, hf, _tuning, prog);
            Assert.IsTrue(mabel.IsThornUp);

            tavi.PlaceForTest(mabel.ThornX, mabel.ThornY + 8f, 100f, -40f, TaviRideMode.Airborne, 1);
            fight.Step(Dt, tavi, mabel, _tuning);
            Assert.AreEqual(0, fight.ThornsPulled, "falling past it does nothing");

            for (int i = 0; i < 4 && !tavi.IsDiving; i++) tavi.Step(Dt, new InputFrame { IsHolding = true }, hf, null, _tuning, prog);
            Assert.IsTrue(tavi.IsDiving);
            fight.Step(Dt, tavi, mabel, _tuning);
            Assert.AreEqual(1, fight.ThornsPulled);
            Assert.IsFalse(mabel.IsThornUp, "one thorn a leap");
            fight.Step(Dt, tavi, mabel, _tuning);
            Assert.AreEqual(1, fight.ThornsPulled);
            Assert.AreEqual(2, fight.SnapsPerRound, "angrier with every thorn");
            Assert.AreEqual(0, fight.MissedOpenings);
        }
    }
}
