using System;
using System.Collections.Generic;
using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Pure domain logic for WormWake's Phase 7 economy:
    /// 7 use-gated upgrades, 5 boards, 60-relic/10-shelf museum, duplicate conversion, and town growth.
    /// Zero scene dependencies so every rule is directly testable in EditMode.
    /// </summary>
    public static class EconomyAndProgressionService
    {
        public const string KitchenShelfId = "shelf_kitchen";

        public static bool IsUpgradeUnlocked(WormWakeSaveData save, UpgradeConfig config)
        {
            if (config == null) return false;
            if (config.unlockedAtStart) return true;
            return save != null && save.unlockedUpgrades != null && save.unlockedUpgrades.Contains(config.upgradeType);
        }

        public static bool CanPurchaseUpgrade(
            WormWakeSaveData save,
            UpgradeConfig config,
            out int cost,
            out PurchaseResult reason)
        {
            cost = -1;
            if (save == null || config == null)
            {
                reason = PurchaseResult.Invalid;
                return false;
            }

            if (!IsUpgradeUnlocked(save, config))
            {
                reason = PurchaseResult.Locked;
                return false;
            }

            int level = save.GetUpgradeLevel(config.upgradeType);
            if (level >= config.maxLevel)
            {
                reason = PurchaseResult.MaxLevel;
                return false;
            }

            cost = config.GetCostForNextLevel(level);
            if (cost < 0)
            {
                reason = PurchaseResult.MaxLevel;
                return false;
            }

            if (save.totalDew < cost)
            {
                reason = PurchaseResult.InsufficientDew;
                return false;
            }

            reason = PurchaseResult.Success;
            return true;
        }

        public static PurchaseResult TryPurchaseUpgrade(WormWakeSaveData save, UpgradeConfig config, out int spentDew)
        {
            spentDew = 0;
            if (!CanPurchaseUpgrade(save, config, out int cost, out PurchaseResult reason))
                return reason;

            save.totalDew -= cost;
            save.SetUpgradeLevel(config.upgradeType, save.GetUpgradeLevel(config.upgradeType) + 1);
            spentDew = cost;
            return PurchaseResult.Success;
        }

        public static bool HasAffordableUpgrade(WormWakeSaveData save, UpgradeConfig[] upgrades)
        {
            if (save == null || upgrades == null) return false;
            for (int i = 0; i < upgrades.Length; i++)
            {
                if (CanPurchaseUpgrade(save, upgrades[i], out _, out _)) return true;
            }
            return false;
        }

        public static bool IsBoardUnlocked(WormWakeSaveData save, BoardType boardType)
        {
            if (boardType == BoardType.MabelsScale) return true;
            return save != null && save.unlockedBoards != null && save.unlockedBoards.Contains(boardType);
        }

        public static bool TryEquipBoard(WormWakeSaveData save, BoardType boardType)
        {
            if (save == null || !IsBoardUnlocked(save, boardType)) return false;
            save.equippedBoard = boardType;
            return true;
        }

        public static BoardConfig GetEquippedBoard(WormWakeSaveData save, BoardConfig[] boards)
        {
            if (boards == null || boards.Length == 0) return null;
            BoardType target = save != null ? save.equippedBoard : BoardType.MabelsScale;
            for (int i = 0; i < boards.Length; i++)
            {
                if (boards[i] != null && boards[i].boardType == target) return boards[i];
            }
            for (int i = 0; i < boards.Length; i++)
            {
                if (boards[i] != null && boards[i].boardType == BoardType.MabelsScale) return boards[i];
            }
            return boards[0];
        }

        public static int EvaluateRunUnlocks(
            WormWakeSaveData save,
            in RunSummaryData summary,
            List<string> unlockedOut = null)
        {
            if (save == null) return 0;
            save.EnsureDefaults();
            int count = 0;

            if (summary.MaxConsecutiveCleanLandings > save.bestConsecutiveCleanLandings)
            {
                save.bestConsecutiveCleanLandings = summary.MaxConsecutiveCleanLandings;
            }

            // 4 use-gated upgrades (GDD pp. 11-12).
            if (summary.SlamsInRun >= 5 && UnlockUpgrade(save, UpgradeType.SlamPower))
            {
                unlockedOut?.Add("UPGRADE: SLAM POWER");
                count++;
            }
            if (summary.BestFlowStage >= FlowStage.Gale && UnlockUpgrade(save, UpgradeType.SoftKnees))
            {
                unlockedOut?.Add("UPGRADE: SOFT KNEES");
                count++;
            }
            if (summary.GustSavesInRun >= 3 && UnlockUpgrade(save, UpgradeType.GustLift))
            {
                unlockedOut?.Add("UPGRADE: GUST LIFT");
                count++;
            }
            if (summary.MaxRelicsInSingleRide >= 2 && UnlockUpgrade(save, UpgradeType.StickyBoots))
            {
                unlockedOut?.Add("UPGRADE: STICKY BOOTS");
                count++;
            }

            // 3 skill-gated boards + Kitchen shelf board (GDD p. 11).
            if (summary.DefeatedTollCrab && UnlockBoard(save, BoardType.ChurchDoor))
            {
                unlockedOut?.Add("BOARD: CHURCH DOOR");
                count++;
            }
            if (summary.MaxConsecutiveCleanLandings >= 10 && UnlockBoard(save, BoardType.TuningFork))
            {
                unlockedOut?.Add("BOARD: TUNING FORK");
                count++;
            }
            if (summary.SecondsInTeeth >= 30f && UnlockBoard(save, BoardType.Crocodile))
            {
                unlockedOut?.Add("BOARD: CROCODILE");
                count++;
            }
            if (save.completedShelfIds.Contains(KitchenShelfId) && UnlockBoard(save, BoardType.TeaTray))
            {
                unlockedOut?.Add("BOARD: TEA TRAY");
                count++;
            }

            return count;
        }

        public static void ProcessSavedRelics(
            WormWakeSaveData save,
            string[] relicIds,
            RelicConfig[] allRelics,
            MuseumShelfConfig[] shelves,
            out int newRelics,
            out int duplicateDew,
            List<MuseumShelfConfig> newlyCompletedShelves,
            out bool matchedMabelMood)
        {
            newRelics = 0;
            duplicateDew = 0;
            matchedMabelMood = false;
            if (save == null) return;
            save.EnsureDefaults();

            if (relicIds != null)
            {
                for (int i = 0; i < relicIds.Length; i++)
                {
                    string id = relicIds[i];
                    if (string.IsNullOrEmpty(id)) continue;

                    var cfg = FindRelic(allRelics, shelves, id);
                    if (!string.IsNullOrEmpty(save.mabelWantedCategory)
                        && cfg != null
                        && string.Equals(cfg.category, save.mabelWantedCategory, StringComparison.OrdinalIgnoreCase))
                    {
                        matchedMabelMood = true;
                        if (!save.mabelGiftClaimed) save.mabelGiftReady = true;
                    }

                    if (!save.collectedRelicIds.Contains(id))
                    {
                        save.collectedRelicIds.Add(id);
                        newRelics++;
                    }
                    else
                    {
                        int dupValue = cfg != null ? Mathf.Max(5, cfg.duplicateDewValue) : 15;
                        duplicateDew += dupValue;
                        save.totalDew += dupValue;
                        save.lifetimeDewEarned += dupValue;
                    }
                }
            }

            EvaluateCompletedShelves(save, shelves, newlyCompletedShelves);
        }

        public static void EvaluateCompletedShelves(
            WormWakeSaveData save,
            MuseumShelfConfig[] shelves,
            List<MuseumShelfConfig> newlyCompletedOut = null)
        {
            if (save == null || shelves == null) return;
            for (int i = 0; i < shelves.Length; i++)
            {
                var shelf = shelves[i];
                if (shelf == null || string.IsNullOrEmpty(shelf.shelfId) || shelf.relics == null || shelf.relics.Length == 0)
                    continue;
                if (save.completedShelfIds.Contains(shelf.shelfId)) continue;

                bool complete = true;
                for (int r = 0; r < shelf.relics.Length; r++)
                {
                    var relic = shelf.relics[r];
                    if (relic == null || !save.collectedRelicIds.Contains(relic.relicId))
                    {
                        complete = false;
                        break;
                    }
                }

                if (!complete) continue;

                save.completedShelfIds.Add(shelf.shelfId);
                if (shelf.completionDewBonus > 0)
                {
                    save.totalDew += shelf.completionDewBonus;
                    save.lifetimeDewEarned += shelf.completionDewBonus;
                }
                if (!string.IsNullOrEmpty(shelf.rewardId) && !save.unlockedMuseumRewards.Contains(shelf.rewardId))
                {
                    save.unlockedMuseumRewards.Add(shelf.rewardId);
                    if (shelf.rewardId.StartsWith("kite_", StringComparison.OrdinalIgnoreCase)
                        && !save.unlockedKiteIds.Contains(shelf.rewardId))
                    {
                        save.unlockedKiteIds.Add(shelf.rewardId);
                    }
                }
                if (shelf.shelfId == KitchenShelfId)
                {
                    UnlockBoard(save, BoardType.TeaTray);
                }
                newlyCompletedOut?.Add(shelf);
            }
        }

        public static int GetTownGrowthLevel(WormWakeSaveData save)
        {
            return save?.completedShelfIds != null ? save.completedShelfIds.Count : 0;
        }

        public static RelicConfig FindRelic(RelicConfig[] allRelics, MuseumShelfConfig[] shelves, string relicId)
        {
            if (string.IsNullOrEmpty(relicId)) return null;
            if (allRelics != null)
            {
                for (int i = 0; i < allRelics.Length; i++)
                {
                    if (allRelics[i] != null && allRelics[i].relicId == relicId) return allRelics[i];
                }
            }
            if (shelves != null)
            {
                for (int s = 0; s < shelves.Length; s++)
                {
                    var sh = shelves[s];
                    if (sh?.relics == null) continue;
                    for (int r = 0; r < sh.relics.Length; r++)
                    {
                        if (sh.relics[r] != null && sh.relics[r].relicId == relicId) return sh.relics[r];
                    }
                }
            }
            return null;
        }

        private static bool UnlockUpgrade(WormWakeSaveData save, UpgradeType type)
        {
            if (save.unlockedUpgrades.Contains(type)) return false;
            save.unlockedUpgrades.Add(type);
            return true;
        }

        private static bool UnlockBoard(WormWakeSaveData save, BoardType board)
        {
            if (save.unlockedBoards.Contains(board)) return false;
            save.unlockedBoards.Add(board);
            return true;
        }
    }
}
