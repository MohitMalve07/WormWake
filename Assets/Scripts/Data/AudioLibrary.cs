using System;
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
    /// Registry ScriptableObject populated in Phase 6 with mastered Openverse and Fish Audio clips.
    /// </summary>
    [CreateAssetMenu(menuName = "WormWake/Audio Library", fileName = "AudioLibrary")]
    public class AudioLibrary : ScriptableObject
    {
        [Header("Adaptive Music Stems")]
        public AudioClip musicSafe;
        public AudioClip musicRumble;
        public AudioClip musicTeeth;
        public AudioClip musicStorm;
        public AudioClip musicWormRideHum;
        public AudioClip musicBoss;
        public AudioClip musicLastWell;

        [Header("Ambience Loops")]
        public AudioClip ambienceDesert;
        public AudioClip ambienceOasis;

        [Header("SFX Entries")]
        public SfxEntry[] sfxEntries;
    }
}
