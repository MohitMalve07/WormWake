using System;
using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Scene-level owner of SaveSystem persistence, accessibility/audio settings,
    /// run result recording, and museum shelf progress.
    /// </summary>
    public class WormWakeProfileService : MonoBehaviour
    {
        [SerializeField] private GameTuningConfig tuning;
        [SerializeField] private MuseumShelfConfig[] shelves;

        private SaveSystem _saveSystem;
        private bool _volumesDirty;

        public SaveSystem SaveSystem
        {
            get
            {
                EnsureInitialized();
                return _saveSystem;
            }
        }

        public WormWakeSaveData Data => SaveSystem.Data;
        public MuseumShelfConfig[] Shelves => shelves;
        public GameTuningConfig Tuning => tuning;

        public event Action OnProfileChanged;

        private void Awake()
        {
            EnsureInitialized();
            ApplyAccessibilitySettings();
        }

        private void OnApplicationQuit()
        {
            FlushVolumesIfDirty();
        }

        public void Configure(GameTuningConfig tuningConfig, MuseumShelfConfig[] museumShelves)
        {
            tuning = tuningConfig;
            shelves = museumShelves;
        }

        public void ConfigureForTest(SaveSystem customSaveSystem, GameTuningConfig tuningConfig = null, MuseumShelfConfig[] museumShelves = null)
        {
            _saveSystem = customSaveSystem;
            if (tuningConfig != null) tuning = tuningConfig;
            if (museumShelves != null) shelves = museumShelves;
            ApplyAccessibilitySettings();
        }

        private void EnsureInitialized()
        {
            if (_saveSystem != null) return;
            _saveSystem = new SaveSystem();
            _saveSystem.Load();
        }

        public void ApplySettingsToScene(SurfCameraController cam, ScreenFlashController flash)
        {
            var d = Data;
            if (cam != null) cam.ScreenShakeEnabled = d.screenShakeEnabled;
            if (flash != null) flash.FlashesEnabled = d.flashesEnabled;
            MobileHaptics.Enabled = d.vibrationEnabled;
        }

        private void Start()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.ApplyVolumesFromSave(Data);
        }

        private void ApplyAccessibilitySettings()
        {
            MobileHaptics.Enabled = Data.vibrationEnabled;
            if (AudioManager.Instance != null) AudioManager.Instance.ApplyVolumesFromSave(Data);
        }

        public void SetScreenShake(bool enabled)
        {
            Data.screenShakeEnabled = enabled;
            SaveSystem.Save();
            OnProfileChanged?.Invoke();
        }

        public void SetFlashes(bool enabled)
        {
            Data.flashesEnabled = enabled;
            SaveSystem.Save();
            OnProfileChanged?.Invoke();
        }

        public void SetVibration(bool enabled)
        {
            Data.vibrationEnabled = enabled;
            MobileHaptics.Enabled = enabled;
            SaveSystem.Save();
            OnProfileChanged?.Invoke();
        }

        public void SetBusVolume(AudioBus bus, float value)
        {
            float v = Mathf.Clamp01(value);
            var d = Data;
            switch (bus)
            {
                case AudioBus.Master: d.masterVolume = v; break;
                case AudioBus.Music: d.musicVolume = v; break;
                case AudioBus.Ambience: d.ambienceVolume = v; break;
                case AudioBus.Sfx: d.sfxVolume = v; break;
                case AudioBus.Ui: d.uiVolume = v; break;
            }
            AudioManager.Instance?.SetBusVolume(bus, v);
            _volumesDirty = true;
        }

        public void FlushVolumesIfDirty()
        {
            if (!_volumesDirty) return;
            _volumesDirty = false;
            SaveSystem.Save();
            OnProfileChanged?.Invoke();
        }

        public void MarkTutorialCompleted()
        {
            if (Data.tutorialCompleted) return;
            Data.tutorialCompleted = true;
            SaveSystem.Save();
            OnProfileChanged?.Invoke();
        }

        public void RecordRunResult(ref RunSummaryData summary)
        {
            var d = Data;
            int prevBest = d.bestDistanceMeters;
            int prevLast = d.lastRunDistanceMeters;

            summary.IsNewBest = summary.DistanceMeters > prevBest;
            summary.DeltaVsLastRun = d.totalRuns > 0 ? summary.DistanceMeters - prevLast : 0;

            d.totalRuns++;
            d.lastRunDistanceMeters = Mathf.Max(0, summary.DistanceMeters);
            if (summary.IsNewBest) d.bestDistanceMeters = summary.DistanceMeters;

            int earnedDew = Mathf.Max(0, summary.RunDew);
            d.totalDew += earnedDew;
            d.lifetimeDewEarned += earnedDew;

            if (summary.SavedRelicIds != null)
            {
                for (int i = 0; i < summary.SavedRelicIds.Length; i++)
                {
                    string id = summary.SavedRelicIds[i];
                    if (!string.IsNullOrEmpty(id) && !d.collectedRelicIds.Contains(id))
                    {
                        d.collectedRelicIds.Add(id);
                    }
                }
            }

            if (shelves != null)
            {
                for (int i = 0; i < shelves.Length; i++)
                {
                    var shelf = shelves[i];
                    if (shelf == null || string.IsNullOrEmpty(shelf.shelfId) || shelf.relics == null || shelf.relics.Length == 0)
                        continue;
                    if (d.completedShelfIds.Contains(shelf.shelfId)) continue;

                    bool complete = true;
                    for (int r = 0; r < shelf.relics.Length; r++)
                    {
                        var relic = shelf.relics[r];
                        if (relic == null || !d.collectedRelicIds.Contains(relic.relicId))
                        {
                            complete = false;
                            break;
                        }
                    }
                    if (complete) d.completedShelfIds.Add(shelf.shelfId);
                }
            }

            SaveSystem.Save();
            OnProfileChanged?.Invoke();
        }

        public bool CanClaimDoubleDew(in RunSummaryData summary)
        {
            return summary.RunDurationSeconds > 30f && !summary.DoubleDewClaimed && summary.RunDew > 0;
        }

        public bool TryClaimDoubleDew(ref RunSummaryData summary)
        {
            if (!CanClaimDoubleDew(in summary)) return false;

            int bonus = summary.RunDew;
            summary.DoubleDewClaimed = true;
            Data.totalDew += bonus;
            Data.lifetimeDewEarned += bonus;
            SaveSystem.Save();
            OnProfileChanged?.Invoke();
            return true;
        }

        public MuseumShelfConfig GetFeaturedShelfForResults(in RunSummaryData summary)
        {
            if (shelves == null || shelves.Length == 0) return null;

            if (summary.SavedRelicIds != null && summary.SavedRelicIds.Length > 0)
            {
                string firstId = summary.SavedRelicIds[0];
                for (int i = 0; i < shelves.Length; i++)
                {
                    var s = shelves[i];
                    if (s?.relics == null) continue;
                    for (int r = 0; r < s.relics.Length; r++)
                    {
                        if (s.relics[r] != null && s.relics[r].relicId == firstId) return s;
                    }
                }
            }

            // Pick first incomplete shelf, else shelf 0.
            for (int i = 0; i < shelves.Length; i++)
            {
                var s = shelves[i];
                if (s != null && !Data.completedShelfIds.Contains(s.shelfId)) return s;
            }
            return shelves[0];
        }
    }
}
