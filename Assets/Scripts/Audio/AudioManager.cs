using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace WormWake
{
    public enum AudioMusicMode
    {
        None,
        LastWell,
        Gameplay,
        Boss
    }

    /// <summary>
    /// Centralized interactive audio mixer for WormWake (Art Bible p. 10):
    /// - 5 phase-synchronized adaptive stems mixed by Mabel's proximity, Flow stage, and Worm Ride.
    /// - Last Well menu & Toll Crab boss music modes + Desert/Oasis ambience beds.
    /// - 0.3s Face Plant music dropout, Pause (0.35x) & Results (0.45x) ducking.
    /// - 5-note rising pentatonic Clean Landing cue & +9%/step Slam chain pitch progression.
    /// - 16-voice pooled 2D SFX pool with cooldown, concurrent cap, priority stealing & headroom scaling.
    /// - Software 5-bus volume routing plus optional AudioMixer groups (never fabricates .mixer YAML).
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public const int SfxPoolSize = 16;
        private const float StemFadeSpeed = 3.5f;
        private const float ModeFadeSpeed = 2.2f;

        private static readonly float[] PentatonicRatios =
        {
            1.00000f, // D
            1.12246f, // E
            1.25992f, // F#
            1.49831f, // A
            1.68179f, // B
        };

        public static AudioManager Instance { get; private set; }

        [SerializeField] private AudioLibrary library;
        [SerializeField] private AudioMixer audioMixer;
        [SerializeField] private AudioMixerGroup masterGroup;
        [SerializeField] private AudioMixerGroup musicGroup;
        [SerializeField] private AudioMixerGroup ambienceGroup;
        [SerializeField] private AudioMixerGroup sfxGroup;
        [SerializeField] private AudioMixerGroup uiGroup;

        private readonly float[] _busVolumes = { 1.0f, 0.70f, 0.65f, 0.85f, 0.85f };

        private AudioSource _srcSafe;
        private AudioSource _srcRumble;
        private AudioSource _srcTeeth;
        private AudioSource _srcStorm;
        private AudioSource _srcWormRideHum;
        private AudioSource _srcBoss;
        private AudioSource _srcLastWell;
        private AudioSource _srcAmbDesert;
        private AudioSource _srcAmbOasis;

        private float _curSafe, _tgtSafe;
        private float _curRumble, _tgtRumble;
        private float _curTeeth, _tgtTeeth;
        private float _curStorm, _tgtStorm;
        private float _curHum, _tgtHum;
        private float _curBoss, _tgtBoss;
        private float _curMenu, _tgtMenu;
        private float _curAmbDesert, _tgtAmbDesert;
        private float _curAmbOasis, _tgtAmbOasis;

        private class PooledVoice
        {
            public AudioSource Source;
            public string Key;
            public AudioBus Bus;
            public float EntryVolume;
            public int Priority;
            public float EndTime;
        }

        private readonly PooledVoice[] _sfxPool = new PooledVoice[SfxPoolSize];
        private readonly Dictionary<string, float> _lastPlayedTime = new Dictionary<string, float>();

        private AudioSource _srcGlide;
        private float _glideGain, _glidePitch = 1f;

        private float _facePlantDuckTimer;
        private float _currentDuckFactor = 1f;
        private GameState _gameState = GameState.MainMenu;
        private bool _stemsStarted;
        private bool _initialized;

        public AudioLibrary Library => library;
        public AudioMusicMode CurrentMusicMode { get; private set; } = AudioMusicMode.None;
        public WakeZone ActiveWakeZone { get; private set; } = WakeZone.Safe;
        public FlowStage ActiveFlowStage { get; private set; } = FlowStage.Still;
        public bool IsWormRideActive { get; private set; }
        public bool IsFacePlantDucked => _facePlantDuckTimer > 0f;
        public float CurrentMusicDuckFactor => _currentDuckFactor;
        public string LastPlayedSfxKey { get; private set; } = string.Empty;
        public float LastPlayedSfxPitch { get; private set; } = 1f;

        public int ActiveSfxVoiceCount
        {
            get
            {
                int count = 0;
                float now = Time.unscaledTime;
                for (int i = 0; i < _sfxPool.Length; i++)
                {
                    var v = _sfxPool[i];
                    if (v != null && v.Source != null && (v.Source.isPlaying || now < v.EndTime)) count++;
                }
                return count;
            }
        }

        public static float ComputePentatonicPitch(int streakStep)
        {
            int idx = Mathf.Clamp(streakStep, 0, PentatonicRatios.Length - 1);
            return PentatonicRatios[idx];
        }

        public static float ComputeSlamPitch(int chainIndex)
        {
            int steps = Mathf.Clamp(chainIndex - 1, 0, 8);
            return Mathf.Pow(1.09f, steps);
        }

        public void SetLibrary(AudioLibrary audioLibrary)
        {
            library = audioLibrary;
            EnsureInitialized();
            AssignClipsFromLibrary();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            EnsureInitialized();
            AssignClipsFromLibrary();
            GameEvents.OnGameStateChanged += HandleGameStateChanged;
        }

        private void OnDestroy()
        {
            GameEvents.OnGameStateChanged -= HandleGameStateChanged;
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            if (CurrentMusicMode == AudioMusicMode.None)
            {
                SetMusicMode(GameStateManager.Instance != null && GameStateManager.Instance.CurrentState == GameState.Playing
                    ? AudioMusicMode.Gameplay
                    : AudioMusicMode.LastWell);
            }
        }

        private void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            _srcSafe = CreateLoopSource("Music_Safe", musicGroup);
            _srcRumble = CreateLoopSource("Music_Rumble", musicGroup);
            _srcTeeth = CreateLoopSource("Music_Teeth", musicGroup);
            _srcStorm = CreateLoopSource("Music_Storm", musicGroup);
            _srcWormRideHum = CreateLoopSource("Music_WormRideHum", musicGroup);
            _srcBoss = CreateLoopSource("Music_Boss", musicGroup);
            _srcLastWell = CreateLoopSource("Music_LastWell", musicGroup);
            _srcAmbDesert = CreateLoopSource("Amb_Desert", ambienceGroup);
            _srcAmbOasis = CreateLoopSource("Amb_Oasis", ambienceGroup);
            _srcGlide = CreateLoopSource("Sfx_Glide", sfxGroup);

            var poolRoot = new GameObject("SfxVoices");
            poolRoot.transform.SetParent(transform, false);
            for (int i = 0; i < SfxPoolSize; i++)
            {
                var go = new GameObject($"Voice_{i:00}");
                go.transform.SetParent(poolRoot.transform, false);
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false;
                src.spatialBlend = 0f;
                src.outputAudioMixerGroup = sfxGroup;
                _sfxPool[i] = new PooledVoice { Source = src, Key = string.Empty };
            }
        }

        private AudioSource CreateLoopSource(string childName, AudioMixerGroup group)
        {
            var t = transform.Find(childName);
            var go = t != null ? t.gameObject : new GameObject(childName);
            go.transform.SetParent(transform, false);
            var src = go.GetComponent<AudioSource>();
            if (src == null) src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = true;
            src.spatialBlend = 0f;
            src.volume = 0f;
            src.outputAudioMixerGroup = group;
            return src;
        }

        private void AssignClipsFromLibrary()
        {
            if (library == null) return;
            library.RebuildLookup();
            _srcSafe.clip = library.musicSafe;
            _srcRumble.clip = library.musicRumble;
            _srcTeeth.clip = library.musicTeeth;
            _srcStorm.clip = library.musicStorm;
            _srcWormRideHum.clip = library.musicWormRideHum;
            _srcBoss.clip = library.musicBoss;
            _srcLastWell.clip = library.musicLastWell;
            _srcAmbDesert.clip = library.ambienceDesert;
            _srcAmbOasis.clip = library.ambienceOasis;
            _srcGlide.clip = library.surfGlideLoop;
        }

        private void HandleGameStateChanged(GameState newState)
        {
            _gameState = newState;
            if (newState == GameState.MainMenu) SetMusicMode(AudioMusicMode.LastWell);
            else if (newState == GameState.Playing && CurrentMusicMode == AudioMusicMode.LastWell)
                SetMusicMode(AudioMusicMode.Gameplay);
        }

        public void SetMusicMode(AudioMusicMode mode)
        {
            EnsureInitialized();
            AssignClipsFromLibrary();
            CurrentMusicMode = mode;

            if (mode == AudioMusicMode.LastWell)
            {
                EnsurePlaying(_srcLastWell);
                EnsurePlaying(_srcAmbOasis);
            }
            else if (mode == AudioMusicMode.Gameplay)
            {
                EnsureStemsStartedSynchronized();
                EnsurePlaying(_srcAmbDesert);
            }
            else if (mode == AudioMusicMode.Boss)
            {
                EnsurePlaying(_srcBoss);
                EnsurePlaying(_srcAmbDesert);
            }

            RecomputeTargetGains();
        }

        public void SetAdaptiveState(WakeZone zone, FlowStage flow, bool isWormRide)
        {
            ActiveWakeZone = zone;
            ActiveFlowStage = flow;
            IsWormRideActive = isWormRide;
            RecomputeTargetGains();
        }

        public void TriggerFacePlantDuck(float duration = 0.3f)
        {
            _facePlantDuckTimer = Mathf.Max(_facePlantDuckTimer, duration);
        }

        public float GetStemTargetGain(string stemName)
        {
            switch (stemName)
            {
                case "Safe": return _tgtSafe;
                case "Rumble": return _tgtRumble;
                case "Teeth": return _tgtTeeth;
                case "Storm": return _tgtStorm;
                case "WormRideHum": return _tgtHum;
                case "Boss": return _tgtBoss;
                case "LastWell": return _tgtMenu;
                case "AmbDesert": return _tgtAmbDesert;
                case "AmbOasis": return _tgtAmbOasis;
                default: return 0f;
            }
        }

        private void RecomputeTargetGains()
        {
            _tgtSafe = 0f;
            _tgtRumble = 0f;
            _tgtTeeth = 0f;
            _tgtStorm = 0f;
            _tgtHum = 0f;
            _tgtBoss = 0f;
            _tgtMenu = 0f;
            _tgtAmbDesert = 0f;
            _tgtAmbOasis = 0f;

            switch (CurrentMusicMode)
            {
                case AudioMusicMode.LastWell:
                    _tgtMenu = 1f;
                    _tgtAmbOasis = 0.72f;
                    break;
                case AudioMusicMode.Boss:
                    _tgtBoss = 1f;
                    _tgtAmbDesert = 0.55f;
                    break;
                case AudioMusicMode.Gameplay:
                    _tgtAmbDesert = 0.65f;
                    if (IsWormRideActive)
                    {
                        _tgtSafe = 0.55f;
                        _tgtRumble = 0.45f;
                        _tgtHum = 1f;
                    }
                    else
                    {
                        _tgtSafe = 1f;
                        _tgtRumble = ActiveWakeZone >= WakeZone.Rumble ? 1f : 0f;
                        _tgtTeeth = ActiveWakeZone == WakeZone.Teeth ? 1f : 0f;
                        _tgtStorm = ActiveFlowStage >= FlowStage.Gale ? (ActiveFlowStage == FlowStage.Storm ? 1f : 0.45f) : 0f;
                    }
                    break;
            }
        }

        private void EnsureStemsStartedSynchronized()
        {
            if (_stemsStarted && _srcSafe.isPlaying) return;
            double startTime = AudioSettings.dspTime + 0.06;
            ScheduleIfClip(_srcSafe, startTime);
            ScheduleIfClip(_srcRumble, startTime);
            ScheduleIfClip(_srcTeeth, startTime);
            ScheduleIfClip(_srcStorm, startTime);
            ScheduleIfClip(_srcWormRideHum, startTime);
            _stemsStarted = true;
        }

        private static void ScheduleIfClip(AudioSource src, double dspTime)
        {
            if (src == null || src.clip == null) return;
            src.Stop();
            src.PlayScheduled(dspTime);
        }

        private static void EnsurePlaying(AudioSource src)
        {
            if (src != null && src.clip != null && !src.isPlaying)
            {
                src.Play();
            }
        }

        public void ApplyVolumesFromSave(WormWakeSaveData data)
        {
            if (data == null) return;
            SetBusVolume(AudioBus.Master, data.masterVolume);
            SetBusVolume(AudioBus.Music, data.musicVolume);
            SetBusVolume(AudioBus.Ambience, data.ambienceVolume);
            SetBusVolume(AudioBus.Sfx, data.sfxVolume);
            SetBusVolume(AudioBus.Ui, data.uiVolume);
        }

        public void SetBusVolume(AudioBus bus, float value)
        {
            float clamped = Mathf.Clamp01(value);
            _busVolumes[(int)bus] = clamped;

            if (audioMixer != null)
            {
                string param = bus switch
                {
                    AudioBus.Master => "MasterVolume",
                    AudioBus.Music => "MusicVolume",
                    AudioBus.Ambience => "AmbienceVolume",
                    AudioBus.Sfx => "SfxVolume",
                    AudioBus.Ui => "UiVolume",
                    _ => "MasterVolume"
                };
                float db = clamped > 0.0001f ? Mathf.Log10(clamped) * 20f : -80f;
                audioMixer.SetFloat(param, db);
            }
        }

        public float GetBusVolume(AudioBus bus) => _busVolumes[(int)bus];

        private float GetEffectiveBusGain(AudioBus bus)
        {
            if (audioMixer != null) return 1f;
            float master = _busVolumes[(int)AudioBus.Master];
            return bus == AudioBus.Master ? master : master * _busVolumes[(int)bus];
        }

        public void PlayCleanLanding(int cleanStreakCount)
        {
            float pitch = ComputePentatonicPitch(Mathf.Max(0, cleanStreakCount - 1));
            PlaySfx("surf_clean", pitch);
        }

        /// <summary>The hiss of the board on sand, or of the air in a dive. Call it every step; it falls silent outside a run.</summary>
        public void SetGlide(float gain01, float pitch)
        {
            _glideGain = Mathf.Clamp01(gain01);
            _glidePitch = pitch;
        }

        public void PlaySlam(int chainIndex)
        {
            float pitch = ComputeSlamPitch(chainIndex);
            PlaySfx("combat_slam", pitch);
        }

        public bool PlaySfx(string key, float pitchOverride = -1f, float volumeScale = 1f)
        {
            EnsureInitialized();
            if (library == null || !library.TryGetSfx(key, out var entry) || entry.clip == null)
                return false;

            float now = Time.unscaledTime;
            if (entry.cooldownSeconds > 0f && _lastPlayedTime.TryGetValue(key, out float lastT) && now - lastT < entry.cooldownSeconds)
                return false;

            int activeOfKey = 0;
            int totalActive = 0;
            PooledVoice freeVoice = null;
            PooledVoice lowestVoice = null;

            for (int i = 0; i < _sfxPool.Length; i++)
            {
                var v = _sfxPool[i];
                bool playing = v.Source.isPlaying || now < v.EndTime;
                if (playing)
                {
                    totalActive++;
                    if (v.Key == key) activeOfKey++;
                    if (lowestVoice == null || v.Priority < lowestVoice.Priority)
                        lowestVoice = v;
                }
                else if (freeVoice == null)
                {
                    freeVoice = v;
                }
            }

            if (entry.maxConcurrentVoices > 0 && activeOfKey >= entry.maxConcurrentVoices)
                return false;

            PooledVoice chosen = freeVoice;
            if (chosen == null && lowestVoice != null && lowestVoice.Priority <= entry.priority)
                chosen = lowestVoice;
            if (chosen == null) return false;

            float pitch = pitchOverride > 0f
                ? pitchOverride
                : Random.Range(Mathf.Max(0.25f, entry.minPitch), Mathf.Max(entry.minPitch, entry.maxPitch));

            float headroom = totalActive > 3 ? (1f / Mathf.Sqrt(totalActive / 3f)) : 1f;
            float busGain = GetEffectiveBusGain(entry.bus);

            chosen.Key = key;
            chosen.Bus = entry.bus;
            chosen.EntryVolume = entry.volume * volumeScale;
            chosen.Priority = entry.priority;
            chosen.EndTime = now + (entry.clip.length / Mathf.Max(0.25f, pitch));

            var src = chosen.Source;
            src.Stop();
            src.clip = entry.clip;
            src.outputAudioMixerGroup = entry.bus == AudioBus.Ui ? (uiGroup ?? sfxGroup) : sfxGroup;
            src.pitch = pitch;
            src.volume = Mathf.Clamp01(chosen.EntryVolume * headroom * busGain);
            src.Play();

            _lastPlayedTime[key] = now;
            LastPlayedSfxKey = key;
            LastPlayedSfxPitch = pitch;
            return true;
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

            if (_facePlantDuckTimer > 0f)
            {
                _facePlantDuckTimer = Mathf.Max(0f, _facePlantDuckTimer - dt);
            }

            float targetDuck = 1f;
            if (_gameState == GameState.Paused) targetDuck = 0.35f;
            else if (_gameState == GameState.Results) targetDuck = 0.45f;
            else if (_facePlantDuckTimer > 0f) targetDuck = 0.15f;

            _currentDuckFactor = Mathf.MoveTowards(_currentDuckFactor, targetDuck, dt * (targetDuck < _currentDuckFactor ? 16f : 5.5f));

            float musicBus = GetEffectiveBusGain(AudioBus.Music) * _currentDuckFactor;
            float ambBus = GetEffectiveBusGain(AudioBus.Ambience) * (_gameState == GameState.Paused ? 0.45f : 1f);

            if (_srcGlide != null && _srcGlide.clip != null)
            {
                EnsurePlaying(_srcGlide);
                float glide = _gameState == GameState.Playing ? _glideGain : 0f;
                float follow = Mathf.Min(1f, dt * 14f);
                _srcGlide.volume = Mathf.Lerp(_srcGlide.volume, glide * GetEffectiveBusGain(AudioBus.Sfx) * 0.4f, follow);
                _srcGlide.pitch = Mathf.Lerp(_srcGlide.pitch, _glidePitch, follow);
            }

            float sf = Mathf.Min(1f, dt * StemFadeSpeed);
            float mf = Mathf.Min(1f, dt * ModeFadeSpeed);

            _curSafe = Mathf.Lerp(_curSafe, _tgtSafe, sf);
            _curRumble = Mathf.Lerp(_curRumble, _tgtRumble, sf);
            _curTeeth = Mathf.Lerp(_curTeeth, _tgtTeeth, sf);
            _curStorm = Mathf.Lerp(_curStorm, _tgtStorm, sf);
            _curHum = Mathf.Lerp(_curHum, _tgtHum, sf);
            _curBoss = Mathf.Lerp(_curBoss, _tgtBoss, mf);
            _curMenu = Mathf.Lerp(_curMenu, _tgtMenu, mf);
            _curAmbDesert = Mathf.Lerp(_curAmbDesert, _tgtAmbDesert, mf);
            _curAmbOasis = Mathf.Lerp(_curAmbOasis, _tgtAmbOasis, mf);

            if (_srcSafe != null) _srcSafe.volume = _curSafe * musicBus * 0.72f;
            if (_srcRumble != null) _srcRumble.volume = _curRumble * musicBus * 0.70f;
            if (_srcTeeth != null) _srcTeeth.volume = _curTeeth * musicBus * 0.75f;
            if (_srcStorm != null) _srcStorm.volume = _curStorm * musicBus * 0.68f;
            if (_srcWormRideHum != null) _srcWormRideHum.volume = _curHum * musicBus * 0.85f;
            if (_srcBoss != null) _srcBoss.volume = _curBoss * musicBus * 0.82f;
            if (_srcLastWell != null) _srcLastWell.volume = _curMenu * musicBus * 0.72f;
            if (_srcAmbDesert != null) _srcAmbDesert.volume = _curAmbDesert * ambBus * 0.62f;
            if (_srcAmbOasis != null) _srcAmbOasis.volume = _curAmbOasis * ambBus * 0.62f;
        }
    }
}
