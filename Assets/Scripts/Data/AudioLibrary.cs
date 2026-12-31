using System;
using System.Collections.Generic;
using UnityEngine;

namespace WormWake
{
    [Serializable]
    public struct SfxEntry
    {
        public string key;
        public AudioClip clip;
        public AudioBus bus;
        [Range(0f, 1f)] public float volume;
        public float minPitch;
        public float maxPitch;
        public float cooldownSeconds;
        public int maxConcurrentVoices;
        public int priority;
    }

    /// <summary>
    /// Registry ScriptableObject populated by WormWakeAudioImporter with mastered Openverse,
    /// CC0 shared library, Fish Audio (s3-pro-free), and DSP-synthesized clips.
    /// </summary>
    [CreateAssetMenu(menuName = "WormWake/Audio Library", fileName = "AudioLibrary")]
    public class AudioLibrary : ScriptableObject
    {
        [Header("Adaptive Music Stems (116 BPM phase-locked)")]
        public AudioClip musicSafe;
        public AudioClip musicRumble;
        public AudioClip musicTeeth;
        public AudioClip musicStorm;
        public AudioClip musicWormRideHum;

        [Header("Menu & Boss Music")]
        public AudioClip musicBoss;
        public AudioClip musicLastWell;

        [Header("Ambience Loops")]
        public AudioClip ambienceDesert;
        public AudioClip ambienceOasis;

        [Header("Board on Sand")]
        public AudioClip surfGlideLoop;

        [Header("SFX Entries")]
        public SfxEntry[] sfxEntries;

        private Dictionary<string, SfxEntry> _lookup;

        private void OnEnable()
        {
            RebuildLookup();
        }

        public void RebuildLookup()
        {
            _lookup = new Dictionary<string, SfxEntry>(sfxEntries != null ? sfxEntries.Length : 16, StringComparer.Ordinal);
            if (sfxEntries == null) return;
            for (int i = 0; i < sfxEntries.Length; i++)
            {
                var entry = sfxEntries[i];
                if (!string.IsNullOrEmpty(entry.key))
                {
                    _lookup[entry.key] = entry;
                }
            }
        }

        public bool TryGetSfx(string key, out SfxEntry entry)
        {
            if (string.IsNullOrEmpty(key))
            {
                entry = default;
                return false;
            }
            if (_lookup == null) RebuildLookup();
            return _lookup.TryGetValue(key, out entry);
        }
    }
}
