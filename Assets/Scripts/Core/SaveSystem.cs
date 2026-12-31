using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace WormWake
{
    [Serializable]
    public class UpgradeLevelEntry
    {
        public UpgradeType type;
        public int level;
    }

    [Serializable]
    public class BountyProgressEntry
    {
        public string bountyId;
        public int progress;
        public bool completed;
        public bool rewardClaimed;
    }

    [Serializable]
    public class WormWakeSaveData
    {
        public const int CurrentVersion = 4;

        public int version = CurrentVersion;
        public int totalDew;
        public int lifetimeDewEarned;
        public int bestDistanceMeters;
        public int lastRunDistanceMeters;
        public int totalRuns;

        public BoardType equippedBoard = BoardType.MabelsScale;
        public List<BoardType> unlockedBoards = new List<BoardType> { BoardType.MabelsScale };
        public List<UpgradeLevelEntry> upgradeLevels = new List<UpgradeLevelEntry>();
        public List<UpgradeType> unlockedUpgrades = new List<UpgradeType>
        {
            UpgradeType.DewMagnet,
            UpgradeType.PipsSlingshot,
            UpgradeType.Canteens
        };

        public List<string> collectedRelicIds = new List<string>();
        public List<string> completedShelfIds = new List<string>();
        public List<string> unlockedMuseumRewards = new List<string>();
        public List<string> unlockedKiteIds = new List<string>();
        public bool tutorialCompleted;
        /// <summary>Which version of the controls the player was taught. Older saves replay the tutorial once.</summary>
        public int controlsTaught;
        public int bestConsecutiveCleanLandings;
        public bool mabelBefriended;
        public int bestRegionLoop;
        public List<string> unlockedThornIds = new List<string>();

        // Monotonic daily tracking prevents device clock rollback exploits.
        public int lastDailyDateInt;
        public string dailyDateKey = string.Empty;
        public int dailyAttemptsUsed;
        public bool dailyExtraAttemptUsed;
        public int dailyBestDistance;
        public List<BountyProgressEntry> activeBounties = new List<BountyProgressEntry>();

        public int mabelMoodDateInt;
        public string mabelWantedCategory = string.Empty;
        public bool mabelGiftReady;
        public bool mabelGiftClaimed;

        public int peddlerCratesDateInt;
        public int peddlerCratesClaimedToday;

        public float masterVolume = 1.0f;
        public float musicVolume = 0.7f;
        public float ambienceVolume = 0.65f;
        public float sfxVolume = 0.85f;
        public float uiVolume = 0.85f;

        public bool screenShakeEnabled = true;
        public bool flashesEnabled = true;
        public bool vibrationEnabled = true;
        public bool telemetryEnabled = false;

        public int GetUpgradeLevel(UpgradeType type)
        {
            if (upgradeLevels == null) return 0;
            for (int i = 0; i < upgradeLevels.Count; i++)
            {
                if (upgradeLevels[i].type == type) return upgradeLevels[i].level;
            }
            return 0;
        }

        public void SetUpgradeLevel(UpgradeType type, int level)
        {
            if (upgradeLevels == null) upgradeLevels = new List<UpgradeLevelEntry>();
            int clamped = Mathf.Max(0, level);
            for (int i = 0; i < upgradeLevels.Count; i++)
            {
                if (upgradeLevels[i].type == type)
                {
                    upgradeLevels[i].level = clamped;
                    return;
                }
            }
            upgradeLevels.Add(new UpgradeLevelEntry { type = type, level = clamped });
        }

        public void EnsureDefaults()
        {
            if (unlockedBoards == null) unlockedBoards = new List<BoardType>();
            if (!unlockedBoards.Contains(BoardType.MabelsScale)) unlockedBoards.Add(BoardType.MabelsScale);
            if (!unlockedBoards.Contains(equippedBoard)) equippedBoard = BoardType.MabelsScale;

            if (upgradeLevels == null) upgradeLevels = new List<UpgradeLevelEntry>();
            if (unlockedUpgrades == null) unlockedUpgrades = new List<UpgradeType>();
            if (!unlockedUpgrades.Contains(UpgradeType.DewMagnet)) unlockedUpgrades.Add(UpgradeType.DewMagnet);
            if (!unlockedUpgrades.Contains(UpgradeType.PipsSlingshot)) unlockedUpgrades.Add(UpgradeType.PipsSlingshot);
            if (!unlockedUpgrades.Contains(UpgradeType.Canteens)) unlockedUpgrades.Add(UpgradeType.Canteens);

            if (collectedRelicIds == null) collectedRelicIds = new List<string>();
            if (completedShelfIds == null) completedShelfIds = new List<string>();
            if (unlockedMuseumRewards == null) unlockedMuseumRewards = new List<string>();
            if (unlockedKiteIds == null) unlockedKiteIds = new List<string>();
            if (unlockedThornIds == null) unlockedThornIds = new List<string>();
            if (activeBounties == null) activeBounties = new List<BountyProgressEntry>();

            totalDew = Mathf.Max(0, totalDew);
            lifetimeDewEarned = Mathf.Max(0, lifetimeDewEarned);
            bestDistanceMeters = Mathf.Max(0, bestDistanceMeters);
            lastRunDistanceMeters = Mathf.Max(0, lastRunDistanceMeters);
            totalRuns = Mathf.Max(0, totalRuns);
            bestConsecutiveCleanLandings = Mathf.Max(0, bestConsecutiveCleanLandings);

            masterVolume = Mathf.Clamp01(masterVolume);
            musicVolume = Mathf.Clamp01(musicVolume);
            ambienceVolume = Mathf.Clamp01(ambienceVolume);
            sfxVolume = Mathf.Clamp01(sfxVolume);
            uiVolume = Mathf.Clamp01(uiVolume);

            if (version < 4)
            {
                // Records from before version 4 counted every world meter.
                bestDistanceMeters = WorldScale.TraveledMeters(bestDistanceMeters);
                lastRunDistanceMeters = WorldScale.TraveledMeters(lastRunDistanceMeters);
                dailyBestDistance = WorldScale.TraveledMeters(dailyBestDistance);
            }
            if (version < CurrentVersion) version = CurrentVersion;
        }
    }

    /// <summary>
    /// Atomic JSON save system with backup recovery (.tmp -> .bak via File.Replace)
    /// and monotonic daily rollover to guard against device clock rollback.
    /// </summary>
    public class SaveSystem
    {
        public const string DefaultFileName = "wormwake_save.json";

        public string FilePath { get; }
        public string BackupPath => FilePath + ".bak";
        public string TempPath => FilePath + ".tmp";
        public WormWakeSaveData Data { get; private set; }

        public SaveSystem()
            : this(Path.Combine(Application.persistentDataPath, DefaultFileName))
        {
        }

        public SaveSystem(string filePath)
        {
            if (string.IsNullOrEmpty(filePath))
                throw new ArgumentException("Save file path cannot be null or empty.", nameof(filePath));

            FilePath = filePath;
            Data = new WormWakeSaveData();
            Data.EnsureDefaults();
        }

        public WormWakeSaveData Load()
        {
            if (TryReadFile(FilePath, out var primary))
            {
                Data = primary;
                return Data;
            }

            if (TryReadFile(BackupPath, out var backup))
            {
                Data = backup;
                Save();
                return Data;
            }

            Data = new WormWakeSaveData();
            Data.EnsureDefaults();
            return Data;
        }

        public void Save()
        {
            if (Data == null) Data = new WormWakeSaveData();
            Data.EnsureDefaults();

            string directory = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string json = JsonUtility.ToJson(Data, true);
            File.WriteAllText(TempPath, json);

            if (File.Exists(FilePath))
            {
                try
                {
                    File.Replace(TempPath, FilePath, BackupPath);
                }
                catch (Exception)
                {
                    // Fallback for platforms/filesystems where File.Replace is unsupported.
                    File.Copy(FilePath, BackupPath, true);
                    File.Copy(TempPath, FilePath, true);
                    File.Delete(TempPath);
                }
            }
            else
            {
                File.Move(TempPath, FilePath);
            }
        }

        /// <summary>
        /// Advances daily state strictly forward in time (yyyyMMdd integer comparison).
        /// Backward clock shifts return false and preserve existing daily limits.
        /// </summary>
        public bool TryRollDailyDate(int todayDateInt)
        {
            if (Data == null) Data = new WormWakeSaveData();
            if (todayDateInt <= Data.lastDailyDateInt) return false;

            Data.lastDailyDateInt = todayDateInt;
            Data.dailyDateKey = todayDateInt.ToString();
            Data.dailyAttemptsUsed = 0;
            Data.dailyExtraAttemptUsed = false;
            Data.dailyBestDistance = 0;
            if (Data.activeBounties == null) Data.activeBounties = new List<BountyProgressEntry>();
            else Data.activeBounties.Clear();

            Data.peddlerCratesDateInt = todayDateInt;
            Data.peddlerCratesClaimedToday = 0;

            Data.mabelMoodDateInt = todayDateInt;
            Data.mabelGiftReady = false;
            Data.mabelGiftClaimed = false;

            return true;
        }

        private static bool TryReadFile(string path, out WormWakeSaveData loaded)
        {
            loaded = null;
            if (!File.Exists(path)) return false;

            try
            {
                string json = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(json)) return false;

                var parsed = JsonUtility.FromJson<WormWakeSaveData>(json);
                if (parsed == null) return false;

                parsed.EnsureDefaults();
                loaded = parsed;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
