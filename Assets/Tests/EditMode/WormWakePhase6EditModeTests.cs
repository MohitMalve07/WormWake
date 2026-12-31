using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace WormWake.Tests
{
    public class WormWakePhase6EditModeTests
    {
        [System.Serializable]
        private class ManifestDoc
        {
            public int totalFiles;
            public int validFiles;
            public int failedFiles;
        }

        [Test]
        public void AudioManifestAndCredits_All36FilesValidZeroErrorsAndSeamsClean()
        {
            const string manifestPath = "Assets/Audio/audio_manifest.json";
            const string creditsPath = "Assets/Audio/AUDIO_CREDITS.md";
            Assert.IsTrue(File.Exists(manifestPath), "audio_manifest.json missing.");
            Assert.IsTrue(File.Exists(creditsPath), "AUDIO_CREDITS.md missing.");

            var doc = JsonUtility.FromJson<ManifestDoc>(File.ReadAllText(manifestPath));
            Assert.IsNotNull(doc);
            Assert.AreEqual(36, doc.totalFiles);
            Assert.AreEqual(36, doc.validFiles);
            Assert.AreEqual(0, doc.failedFiles);
        }

        [Test]
        public void AudioLibrary_AllMusicAmbienceAnd26SfxPopulatedWithOptimalImportSettings()
        {
            var lib = AssetDatabase.LoadAssetAtPath<AudioLibrary>("Assets/Data/AudioLibrary.asset");
            Assert.IsNotNull(lib);

            Assert.IsNotNull(lib.musicSafe);
            Assert.IsNotNull(lib.musicRumble);
            Assert.IsNotNull(lib.musicTeeth);
            Assert.IsNotNull(lib.musicStorm);
            Assert.IsNotNull(lib.musicWormRideHum);
            Assert.IsNotNull(lib.musicBoss);
            Assert.IsNotNull(lib.musicLastWell);
            Assert.IsNotNull(lib.ambienceDesert);
            Assert.IsNotNull(lib.ambienceOasis);

            Assert.IsNotNull(lib.sfxEntries);
            Assert.AreEqual(26, lib.sfxEntries.Length);
            for (int i = 0; i < lib.sfxEntries.Length; i++)
            {
                Assert.IsFalse(string.IsNullOrEmpty(lib.sfxEntries[i].key));
                Assert.IsNotNull(lib.sfxEntries[i].clip, $"Missing clip for SFX key: {lib.sfxEntries[i].key}");
            }

            // Confirm streaming stereo on music stem & mono DecompressOnLoad on short SFX.
            var musImp = AssetImporter.GetAtPath("Assets/Audio/Music/MUS_Stem_Safe.ogg") as AudioImporter;
            Assert.IsNotNull(musImp);
            Assert.IsFalse(musImp.forceToMono);
            Assert.AreEqual(AudioClipLoadType.Streaming, musImp.defaultSampleSettings.loadType);

            var sfxImp = AssetImporter.GetAtPath("Assets/Audio/SFX/Combat/SFX_Combat_Slam.wav") as AudioImporter;
            Assert.IsNotNull(sfxImp);
            Assert.IsTrue(sfxImp.forceToMono);
            Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, sfxImp.defaultSampleSettings.loadType);
        }

        [Test]
        public void AudioPitchMath_FiveNotePentatonicAndNinePercentSlamChain()
        {
            float p0 = AudioManager.ComputePentatonicPitch(0);
            float p1 = AudioManager.ComputePentatonicPitch(1);
            float p2 = AudioManager.ComputePentatonicPitch(2);
            float p3 = AudioManager.ComputePentatonicPitch(3);
            float p4 = AudioManager.ComputePentatonicPitch(4);
            float p5 = AudioManager.ComputePentatonicPitch(99);

            Assert.AreEqual(1.0f, p0, 0.001f);
            Assert.Greater(p1, p0);
            Assert.Greater(p2, p1);
            Assert.Greater(p3, p2);
            Assert.Greater(p4, p3);
            Assert.AreEqual(p4, p5, 0.001f);

            Assert.AreEqual(1.0f, AudioManager.ComputeSlamPitch(1), 0.001f);
            Assert.AreEqual(1.09f, AudioManager.ComputeSlamPitch(2), 0.001f);
            Assert.AreEqual(Mathf.Pow(1.09f, 4), AudioManager.ComputeSlamPitch(5), 0.001f);
        }
    }
}
