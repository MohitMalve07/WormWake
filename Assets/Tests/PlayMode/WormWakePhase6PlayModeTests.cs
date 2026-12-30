using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace WormWake.Tests
{
    public class WormWakePhase6PlayModeTests
    {
        private IEnumerator LoadScene()
        {
            var op = SceneManager.LoadSceneAsync("WormWake", LoadSceneMode.Single);
            Assert.IsNotNull(op);
            while (!op.isDone) yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator AudioManager_AdaptiveStemsCrossfadeAcrossZonesFlowWormRideAndBoss()
        {
            yield return LoadScene();

            var am = AudioManager.Instance;
            Assert.IsNotNull(am);
            Assert.IsNotNull(am.Library);

            // Last Well menu boots cleanly.
            Assert.AreEqual(AudioMusicMode.LastWell, am.CurrentMusicMode);
            Assert.AreEqual(1f, am.GetStemTargetGain("LastWell"), 0.001f);
            Assert.Greater(am.GetStemTargetGain("AmbOasis"), 0f);

            // Safe gameplay stem.
            am.SetMusicMode(AudioMusicMode.Gameplay);
            am.SetAdaptiveState(WakeZone.Safe, FlowStage.Still, false);
            Assert.AreEqual(1f, am.GetStemTargetGain("Safe"), 0.001f);
            Assert.AreEqual(0f, am.GetStemTargetGain("Rumble"), 0.001f);
            Assert.AreEqual(0f, am.GetStemTargetGain("Teeth"), 0.001f);

            // Rumble adds bass.
            am.SetAdaptiveState(WakeZone.Rumble, FlowStage.Still, false);
            Assert.AreEqual(1f, am.GetStemTargetGain("Rumble"), 0.001f);
            Assert.AreEqual(0f, am.GetStemTargetGain("Teeth"), 0.001f);

            // Teeth + Storm brings full band + soaring melody.
            am.SetAdaptiveState(WakeZone.Teeth, FlowStage.Storm, false);
            Assert.AreEqual(1f, am.GetStemTargetGain("Teeth"), 0.001f);
            Assert.AreEqual(1f, am.GetStemTargetGain("Storm"), 0.001f);

            // Worm Ride activates Mabel's hum.
            am.SetAdaptiveState(WakeZone.Teeth, FlowStage.Storm, true);
            Assert.AreEqual(1f, am.GetStemTargetGain("WormRideHum"), 0.001f);

            // Boss mode switches to Toll Crab music.
            am.SetMusicMode(AudioMusicMode.Boss);
            Assert.AreEqual(1f, am.GetStemTargetGain("Boss"), 0.001f);
            Assert.AreEqual(0f, am.GetStemTargetGain("Safe"), 0.001f);
        }

        [UnityTest]
        public IEnumerator AudioManager_FacePlantDucksMusic300MsAndMelodicProgressionWorks()
        {
            yield return LoadScene();

            var am = AudioManager.Instance;
            Assert.IsNotNull(am);

            am.SetMusicMode(AudioMusicMode.Gameplay);
            am.TriggerFacePlantDuck(0.3f);
            Assert.IsTrue(am.IsFacePlantDucked);
            yield return null;
            Assert.Less(am.CurrentMusicDuckFactor, 0.99f);

            // Wait > 0.35s unscaled for recovery.
            float wait = 0.42f;
            while (wait > 0f)
            {
                wait -= Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsFalse(am.IsFacePlantDucked);

            // Clean landing climbs pentatonic scale (respecting 0.06s anti-overlap cooldown).
            am.PlayCleanLanding(1);
            float clean1 = am.LastPlayedSfxPitch;
            yield return new WaitForSecondsRealtime(0.08f);
            am.PlayCleanLanding(3);
            float clean3 = am.LastPlayedSfxPitch;
            Assert.Greater(clean3, clean1);

            // Slam chain climbs +9% per step (respecting 0.05s anti-overlap cooldown).
            am.PlaySlam(1);
            float slam1 = am.LastPlayedSfxPitch;
            yield return new WaitForSecondsRealtime(0.07f);
            am.PlaySlam(4);
            float slam4 = am.LastPlayedSfxPitch;
            Assert.Greater(slam4, slam1);
            Assert.AreEqual(Mathf.Pow(1.09f, 3), slam4, 0.001f);
        }

        [UnityTest]
        public IEnumerator AudioManager_SfxPoolingCooldownsAndPersistentVolumeSlidersWork()
        {
            yield return LoadScene();

            var am = AudioManager.Instance;
            var profile = Object.FindAnyObjectByType<WormWakeProfileService>();
            Assert.IsNotNull(am);
            Assert.IsNotNull(profile);

            // First ui_tap succeeds; immediate second call throttled by cooldown.
            Assert.IsTrue(am.PlaySfx("ui_tap"));
            Assert.AreEqual("ui_tap", am.LastPlayedSfxKey);
            Assert.IsFalse(am.PlaySfx("ui_tap"), "Immediate duplicate ui_tap must be blocked by cooldown.");

            // Persistent volume bus round-trip.
            string tmp = Path.Combine(Application.temporaryCachePath, "wormwake_p6_vol_test.json");
            if (File.Exists(tmp)) File.Delete(tmp);
            profile.ConfigureForTest(new SaveSystem(tmp));
            profile.SetBusVolume(AudioBus.Music, 0.42f);
            profile.SetBusVolume(AudioBus.Sfx, 0.63f);
            profile.FlushVolumesIfDirty();

            Assert.AreEqual(0.42f, am.GetBusVolume(AudioBus.Music), 0.001f);
            Assert.AreEqual(0.63f, am.GetBusVolume(AudioBus.Sfx), 0.001f);

            var reloaded = new SaveSystem(tmp);
            reloaded.Load();
            Assert.AreEqual(0.42f, reloaded.Data.musicVolume, 0.001f);
            Assert.AreEqual(0.63f, reloaded.Data.sfxVolume, 0.001f);

            if (File.Exists(tmp)) File.Delete(tmp);
            if (File.Exists(tmp + ".bak")) File.Delete(tmp + ".bak");
        }
    }
}
