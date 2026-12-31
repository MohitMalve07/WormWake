using System;
using System.Collections.Generic;
using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Scene-level owner of SaveSystem persistence, accessibility/audio settings,
    /// run result recording, upgrades, boards, 60-relic museum, Daily Route, and ad rewards.
    /// </summary>
    public class WormWakeProfileService : MonoBehaviour
    {
        [SerializeField] private GameTuningConfig tuning;
        [SerializeField] private MuseumShelfConfig[] shelves;
        [SerializeField] private UpgradeConfig[] upgrades;
        [SerializeField] private BoardConfig[] boards;
        [SerializeField] private RelicConfig[] allRelics;
        [SerializeField] private BountyConfig[] bounties;

        private static readonly string[] ThornIds = { "thorn_01", "thorn_02", "thorn_03" };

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
        public UpgradeConfig[] Upgrades => upgrades;
        public BoardConfig[] Boards => boards;
        public RelicConfig[] AllRelics => allRelics;
        public BountyConfig[] Bounties => bounties;
        public GameTuningConfig Tuning => tuning;

        public event Action OnProfileChanged;

        private void Awake()
        {
            EnsureInitialized();
            ApplyAccessibilitySettings();
        }

        private void Start()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.ApplyVolumesFromSave(Data);
            EnsureDailyRolled();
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

        public void ConfigurePhase7(
            UpgradeConfig[] upgradeConfigs,
            BoardConfig[] boardConfigs,
            RelicConfig[] relicCatalog,
            MuseumShelfConfig[] museumShelves,
            BountyConfig[] bountyConfigs)
        {
            upgrades = upgradeConfigs;
            boards = boardConfigs;
            allRelics = relicCatalog;
            shelves = museumShelves;
            bounties = bountyConfigs;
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

        public void EnsureDailyRolled(int? overrideDateInt = null)
        {
            int today = overrideDateInt ?? DailyRouteService.GetTodayDateInt();
            if (DailyRouteService.EnsureDailyState(SaveSystem, today, bounties, shelves))
            {
                OnProfileChanged?.Invoke();
            }
        }

        public void ApplySettingsToScene(SurfCameraController cam, ScreenFlashController flash)
        {
            var d = Data;
            if (cam != null) cam.ScreenShakeEnabled = d.screenShakeEnabled;
            if (flash != null) flash.FlashesEnabled = d.flashesEnabled;
            MobileHaptics.Enabled = d.vibrationEnabled;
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

        /// <summary>Raise this when the controls change, so returning players are taught again.</summary>
        public const int ControlsVersion = 2;
        public bool NeedsTutorial => !Data.tutorialCompleted || Data.controlsTaught < ControlsVersion;

        public void MarkTutorialCompleted()
        {
            if (!NeedsTutorial) return;
            Data.tutorialCompleted = true;
            Data.controlsTaught = ControlsVersion;
            SaveSystem.Save();
            OnProfileChanged?.Invoke();
        }

        public void RecordMabelBefriended(int loopCount)
        {
            var d = Data;
            d.mabelBefriended = true;
            if (loopCount > d.bestRegionLoop) d.bestRegionLoop = loopCount;
            for (int i = 0; i < ThornIds.Length; i++)
            {
                string tid = ThornIds[i];
                if (!d.unlockedThornIds.Contains(tid)) d.unlockedThornIds.Add(tid);
            }
            SaveSystem.Save();
            OnProfileChanged?.Invoke();
        }

        // ---------- Upgrades & Boards ----------

        public UpgradeConfig FindUpgradeConfig(UpgradeType type)
        {
            if (upgrades == null) return null;
            for (int i = 0; i < upgrades.Length; i++)
            {
                if (upgrades[i] != null && upgrades[i].upgradeType == type) return upgrades[i];
            }
            return null;
        }

        public BoardConfig GetEquippedBoard()
        {
            return EconomyAndProgressionService.GetEquippedBoard(Data, boards);
        }

        public bool TryPurchaseUpgrade(UpgradeType type, out PurchaseResult result, out int spentDew)
        {
            spentDew = 0;
            var cfg = FindUpgradeConfig(type);
            result = EconomyAndProgressionService.TryPurchaseUpgrade(Data, cfg, out spentDew);
            if (result != PurchaseResult.Success) return false;
            SaveSystem.Save();
            OnProfileChanged?.Invoke();
            return true;
        }

        public bool TryEquipBoard(BoardType type)
        {
            if (!EconomyAndProgressionService.TryEquipBoard(Data, type)) return false;
            SaveSystem.Save();
            OnProfileChanged?.Invoke();
            return true;
        }

        public bool HasAffordableUpgrade()
        {
            return EconomyAndProgressionService.HasAffordableUpgrade(Data, upgrades);
        }

        // ---------- Daily Route, Bounties & Mabel Mood ----------

        public DailyRouteSpec GetDailyRouteSpec(int? overrideDateInt = null)
        {
            int date = overrideDateInt ?? (Data.lastDailyDateInt > 0 ? Data.lastDailyDateInt : DailyRouteService.GetTodayDateInt());
            return DailyRouteService.BuildDailyRouteSpec(date);
        }

        public bool CanStartDailyRoute()
        {
            return DailyRouteService.CanStartDailyAttempt(Data);
        }

        public bool ConsumeDailyRouteAttempt()
        {
            if (!DailyRouteService.ConsumeDailyAttempt(Data)) return false;
            SaveSystem.Save();
            OnProfileChanged?.Invoke();
            return true;
        }

        public bool TryClaimBounty(string bountyId, out int dewAwarded)
        {
            if (!DailyRouteService.TryClaimBounty(Data, bountyId, bounties, out dewAwarded)) return false;
            SaveSystem.Save();
            OnProfileChanged?.Invoke();
            return true;
        }

        public bool HasClaimableBounty()
        {
            return DailyRouteService.HasClaimableBounty(Data);
        }

        public bool TryClaimMabelMoodGift(out int dewAwarded, out string bonusRelicId)
        {
            int seed = SeededGeneratorRng.HashDateKey((Data.lastDailyDateInt + Data.totalRuns + 1).ToString(), "MABEL_GIFT");
            if (!DailyRouteService.TryClaimMabelMoodGift(Data, allRelics, shelves, seed, out dewAwarded, out bonusRelicId))
                return false;
            SaveSystem.Save();
            OnProfileChanged?.Invoke();
            return true;
        }

        // ---------- Rewarded Ad Caps & Claims ----------

        public int GetPeddlerCratesRemaining()
        {
            return Mathf.Max(0, DailyRouteService.MaxPeddlerCratesPerDay - Data.peddlerCratesClaimedToday);
        }

        public bool CanClaimPeddlerCrate() => GetPeddlerCratesRemaining() > 0;

        public bool TryClaimPeddlerCrate(out int dewAwarded, out string bonusRelicId)
        {
            dewAwarded = 0;
            bonusRelicId = null;
            if (!CanClaimPeddlerCrate()) return false;

            Data.peddlerCratesClaimedToday++;
            dewAwarded = 60;
            int seed = SeededGeneratorRng.HashDateKey(Data.lastDailyDateInt.ToString(), $"PEDDLER_{Data.peddlerCratesClaimedToday}");
            bonusRelicId = DailyRouteService.PickUnownedRelicId(Data, allRelics, seed);
            if (!string.IsNullOrEmpty(bonusRelicId))
            {
                Data.collectedRelicIds.Add(bonusRelicId);
                EconomyAndProgressionService.EvaluateCompletedShelves(Data, shelves);
            }
            else
            {
                dewAwarded += 25;
            }
            Data.totalDew += dewAwarded;
            Data.lifetimeDewEarned += dewAwarded;
            SaveSystem.Save();
            OnProfileChanged?.Invoke();
            return true;
        }

        public bool CanClaimExtraDailyRoute() => !Data.dailyExtraAttemptUsed;

        public bool TryGrantExtraDailyRoute()
        {
            if (!CanClaimExtraDailyRoute()) return false;
            Data.dailyExtraAttemptUsed = true;
            SaveSystem.Save();
            OnProfileChanged?.Invoke();
            return true;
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

        public bool CanClaimDigAgain(in RunSummaryData summary)
        {
            return !summary.DigAgainClaimed
                && summary.LostWormRideRelicIds != null
                && summary.LostWormRideRelicIds.Length > 0;
        }

        public bool TryClaimDigAgain(ref RunSummaryData summary, out int recoveredCount, out int duplicateDew)
        {
            recoveredCount = 0;
            duplicateDew = 0;
            if (!CanClaimDigAgain(in summary)) return false;

            var recovered = summary.LostWormRideRelicIds;
            recoveredCount = recovered.Length;
            summary.DigAgainClaimed = true;
            summary.RelicsSaved += recoveredCount;

            var newlyCompleted = new List<MuseumShelfConfig>();
            EconomyAndProgressionService.ProcessSavedRelics(
                Data, recovered, allRelics, shelves, out _, out duplicateDew, newlyCompleted, out bool matchedMood);
            summary.DuplicateRelicDew += duplicateDew;
            if (matchedMood) summary.MatchedMabelMood = true;

            var newlyUnlocked = new List<string>();
            if (newlyCompleted.Count > 0)
            {
                for (int i = 0; i < newlyCompleted.Count; i++)
                {
                    newlyUnlocked.Add($"SHELF: {newlyCompleted[i].title.ToUpperInvariant()}");
                }
            }
            EconomyAndProgressionService.EvaluateRunUnlocks(Data, in summary, newlyUnlocked);
            MergeUnlockedLabels(ref summary, newlyUnlocked);

            SaveSystem.Save();
            OnProfileChanged?.Invoke();
            return true;
        }

        // ---------- Run Recording ----------

        public void RecordRunResult(ref RunSummaryData summary)
        {
            var d = Data;
            d.totalRuns++;

            if (summary.IsDailyRoute)
            {
                summary.IsNewBest = summary.DistanceMeters > d.dailyBestDistance;
                summary.DeltaVsLastRun = 0;
                if (summary.IsNewBest) d.dailyBestDistance = Mathf.Max(0, summary.DistanceMeters);
            }
            else
            {
                int prevBest = d.bestDistanceMeters;
                int prevLast = d.lastRunDistanceMeters;
                summary.IsNewBest = summary.DistanceMeters > prevBest;
                summary.DeltaVsLastRun = prevLast > 0 || d.totalRuns > 1 ? summary.DistanceMeters - prevLast : 0;
                d.lastRunDistanceMeters = Mathf.Max(0, summary.DistanceMeters);
                if (summary.IsNewBest) d.bestDistanceMeters = summary.DistanceMeters;
            }

            int earnedDew = Mathf.Max(0, summary.RunDew);
            d.totalDew += earnedDew;
            d.lifetimeDewEarned += earnedDew;

            var newlyCompletedShelves = new List<MuseumShelfConfig>();
            EconomyAndProgressionService.ProcessSavedRelics(
                d, summary.SavedRelicIds, allRelics, shelves, out _, out int dupDew, newlyCompletedShelves, out bool matchedMood);
            summary.DuplicateRelicDew = dupDew;
            summary.MatchedMabelMood = matchedMood;

            var newlyUnlocked = new List<string>();
            for (int i = 0; i < newlyCompletedShelves.Count; i++)
            {
                newlyUnlocked.Add($"SHELF: {newlyCompletedShelves[i].title.ToUpperInvariant()}");
            }

            EconomyAndProgressionService.EvaluateRunUnlocks(d, in summary, newlyUnlocked);
            DailyRouteService.EvaluateRunBounties(d, in summary, bounties);
            MergeUnlockedLabels(ref summary, newlyUnlocked);

            SaveSystem.Save();
            OnProfileChanged?.Invoke();
        }

        private static void MergeUnlockedLabels(ref RunSummaryData summary, List<string> added)
        {
            if (added == null || added.Count == 0) return;
            var merged = new List<string>();
            if (summary.NewlyUnlockedItems != null) merged.AddRange(summary.NewlyUnlockedItems);
            for (int i = 0; i < added.Count; i++)
            {
                if (!merged.Contains(added[i])) merged.Add(added[i]);
            }
            summary.NewlyUnlockedItems = merged.ToArray();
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

            for (int i = 0; i < shelves.Length; i++)
            {
                var s = shelves[i];
                if (s != null && !Data.completedShelfIds.Contains(s.shelfId)) return s;
            }
            return shelves[0];
        }
    }
}
