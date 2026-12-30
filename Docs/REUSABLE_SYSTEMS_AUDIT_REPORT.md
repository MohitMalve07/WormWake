# HELL FALL — Reusable Systems Audit: Upgrade Path, Retention, Weapons & UI Engagement

> **Audit Date:** 2026-12-29  
> **Project Snapshot:** Commit `2be1648` (`SaveSystem` **v6**, post–retention roadmap, biome bosses, boons, dailies, 4 new avatars, and economy rebalance)  
> **Purpose:** Blueprint for extracting **HELL FALL**'s strongest progression, retention, weapon-synergy, and mobile UI engagement systems into future Unity projects—**without carrying over hidden bugs or monolith debt**.  
> **Scope:** Read-only audit. Zero scripts, scenes, assets, or existing `.md` reports were modified.

---

## 1. Executive Reuse Matrix

Current (v6) catalog scale verified against `Assets/Data/` and `ProgressionCatalog.asset` (`missingFromCatalog = 0`):
**8 active permanent upgrades (+1 hidden legacy)** • **5 weapons & 20 mastery steps** • **6 starting perks** • **11 cosmetic avatars** • **16 cosmetics (5 trails, 5 weapon variants, 6 legacy skins)** • **28 achievements** • **16 in-run Descent Boons** • **18 Daily Bounties** • **8 Daily Mutators** • **3 Biome Warden Bosses** • **30 level segments** (`SEG_28..30` special rooms).

| Component / System | Lines | Reuse Verdict | Action Before Porting |
| :--- | ---: | :---: | :--- |
| **`JuiceEase.cs`** | 68 | 🟢 **Drop-In As-Is** | Optional: clamp `unscaledDeltaTime <= 0.05f`, add `InCubic`/`InBack`. |
| **`ResponsiveCanvasScaler.cs`** | 50 | 🟢 **Drop-In As-Is** | Optional: read `scaler.referenceResolution` instead of hardcoded `9f/16f`. |
| **`SafeAreaFitter.cs`** | 60 | 🟢 **Drop-In As-Is** | Optional: add edge toggles & replace per-frame `Update()` polling. |
| **`SliderReleaseHandler.cs`** | 22 | 🟢 **Drop-In As-Is** | Pair with `OnDisable` / `OnApplicationQuit` pending-save flush. |
| **`EncounterScheduler.cs`** | 61 | 🟢 **Drop-In As-Is** | Pure C# milestone queue; directly portable to any distance/wave game. |
| **`GeneratorRng.cs`** | 69 | 🟢 **Drop-In As-Is** | Zero-dependency FNV-1a 32-bit salted date hasher (IL2CPP-safe). |
| **`ProgressionCatalog.cs` + `RunProgressionModifiers` / `RunBoonModifiers`** | ~200 | 🟢 **Drop-In Pattern** | Flat zero-GC structs + `PurchaseResult` enum. Replace linear `for`-loops with lazy `Dictionary` if >150 items. |
| **`SaveSystem.cs` (v6)** | 569 | 🟡 **Patch & Port** | Great `.tmp`/`.bak` + sequential migration pattern. Upgrade `File.Copy` to `File.Replace` and drop legacy `Skin` fields. |
| **`DailyChallengeService.cs`** | 376 | 🟡 **Patch & Port** | Great offline seeded daily + eligibility-filtered bounties. **Fix client-clock rollback exploit** (`!=` → monotonic `>`). |
| **`FloatingTextManager.cs` + `FloatingTextItem.cs`** | 194 | 🟡 **Patch & Port** | **Fix `ClearAll()`** leaving `_active = true`; expose TMP font asset & sorting order. |
| **`MobileHaptics.cs`** | 64 | 🟡 **Patch & Port** | Decouple `SaveSystem` read; add native iOS `UIImpactFeedbackGenerator` (Light/Medium currently silent on iOS). |
| **`DeniedTapFeedback.cs`** | 59 | 🟡 **Patch & Port** | Capture `_restPosition` at shake start (not pre-layout), disable `Update()` at rest, decouple SFX event. |
| **`UIButtonFeedback.cs`** | 94 | 🟠 **Critical Fix Required** | **100% dead code at runtime** because `enabled = false` blocks uGUI `ExecuteEvents`! Drive spring via coroutine/runner while keeping `enabled = true`. |
| **`RunCardSharer.cs`** | 359 | 🟠 **Critical Fix Required** | Extract `PixelCanvas` + `5×7` bitmap font renderer. **Fix Android share sheet** (`filePath` is never attached; `text/plain` only; zero iOS support). |
| **`TouchInputButton.cs`** | 169 | 🟡 **Patch & Port** | Decouple `GameManager` lookup into `UnityEvent<bool>`; guard `_activePointerId` inside `OnPointerEnter`. |
| **`OnboardingCueController.cs`** | 183 | 🔵 **Pattern-Only / Rebuild** | Rebuild data-driven (`OnboardingStep[]`), keep cue alive across Pause, and skip Stomp cue if already stomped. |
| **`BoonChoiceRow.cs` + `BoonChoicePickup.cs`** | 209 | 🔵 **Pattern-Only / Rebuild** | Superb zero-pause in-world drafting UX + HUD auto-fade. Add `gm.Player != null` guard; abstract `IChoiceOffer`. |
| **`WeaponSystem.cs` + `Projectile.cs` + `PlayerLaserBeam.cs`** | 673 | 🔵 **Pattern-Only / Rebuild** | Love the 2-asset mastery design & caps. **Fix Ricochet self-trap, Laser flicker, 16-hit cap, Phase Pierce double-count, Twin Pulse override, Burst GC.** |
| **`UIManager.cs`** | 2,628 | 🔴 **Do Not Port As-Is** | Split into `ScreenRouter`, `ToastService`, `ScreenFlashController`, zero-GC `HudPresenter`, and lazy per-panel presenters. |

---

## 2. Pillar 1 — Upgrade Path, Avatars, Rewards & Meta-Economy

### 2.1 Current Rebalanced Catalog Inventory (`Assets/Data/`)

#### A. Permanent Upgrades (`Assets/Data/Upgrades/` — 8 Active + 1 Legacy Hidden)
Cost formula (`UpgradeConfig.cs:31-39`): `roundTo5(RoundToInt(baseCost * Pow(costMultiplier, currentLevel)))` (banker's rounding).

| Upgrade | Category | Max Lv | Base / Mult | Step Costs (G) | Total (G) | Max Bonus | Achievement Gate |
| :--- | :--- | ---: | :--- | :--- | ---: | :--- | :--- |
| **Max Health** | Survival | 3 | `150` / `2.35×` | 150, 350, 830 | **1,330** | +3 HP (`3 → 6 HP`) | Open |
| **Weapon Damage** | Offense | 5 | `90` / `2.00×` | 90, 180, 360, 720, 1,440 | **2,790** | +40% DMG (`+8%/lv`) | Open |
| **Coin Magnet** | Utility | 4 | `60` / `1.85×` | 60, 110, 205, 380 | **755** | +1.8m pull (`1.35 → 3.15m`), +6 spd (`11 → 17`) | Open |
| **Agility** | Mobility | 4 | `75` / `1.90×` | 75, 140, 270, 515 | **1,000** | +20% spd, +32% air accel | Open |
| **Fire Rate** | Offense | 5 | `100` / `2.00×` | 100, 200, 400, 800, 1,600 | **3,100** | +30% ROF (`+6%/lv`; 75% on Laser) | `SLAYER_10` (10 kills/run) |
| **Stomp Power** | Combat | 4 | `90` / `1.95×` | 90, 175, 340, 665 | **1,270** | +4 stomp dmg (`4 → 8`), +0.60m splash (`1.55 → 2.15m`) | `STOMPER_5` (5 stomps/run) |
| **Stomp Recharge** | Combat | 4 | `110` / `2.00×` | 110, 220, 440, 880 | **1,650** | -0.40s CD (`1.50s → 1.10s`) | `STOMP_CHAIN_3` (Stomp ×3) |
| **Coin Fortune** | Utility | 5 | `130` / `2.05×` | 130, 265, 545, 1,120, 2,295 | **4,355** | +40% end-of-run gold (`+8%/lv`) | `DEPTH_500` (500 m) |
| *Start Shield (Legacy)* | Survival | 1 | `120` / `1.00×` | — | — | `hiddenFromShop: true` (migrated → `PERK_AEGIS_BUBBLE`) | Hidden |
| **Total (Active)** | | **34 steps** | | | **16,250 G** | Max DPS mult: `1.40 × 1.30 = 1.82×` | 4 open / 4 gated |

#### B. Weapons & 4-Step Mastery (`Assets/Data/Weapons/` — 5 Configs + 5 Tracks)
- **Milestone Unlocks:** `2,000 G` (`0 + 205 + 380 + 570 + 845`) • **Early Buy (~1.5×):** `2,995 G` (`0 + 305 + 570 + 855 + 1,265`)
- **Mastery Tracks (20 steps):** **`12,370 G`** (`1,845 + 2,125 + 2,455 + 2,780 + 3,165`)
- **Combined Weapons Sink:** **`14,370 G`** (milestone) / **`15,365 G`** (early buy) — full table in Section 4.

#### C. Starting Perks (`Assets/Data/Perks/` — Strictly 1 Active Slot, **1,865 G** Total)
| ID | Name | Effect | Prerequisite | Cost (G) |
| :--- | :--- | :--- | :--- | ---: |
| `PERK_NONE` | No Perk | Classic pure descent | Default | 0 |
| `PERK_AEGIS_BUBBLE` | Aegis Bubble | Start run with 1 Shield | `bestDepth >= 250` | 165 |
| `PERK_OVERCLOCK` | Overclock Core | Start run with `WeaponMod +1` | `unlockedWeapons >= 2` | 300 |
| `PERK_BOUNTY` | Bounty Hunter | `+1` extra coin on Stomp kills | `totalStomps >= 25` | 355 |
| `PERK_ADRENALINE` | Adrenaline Drop | Start with `10s` Fire-Rate Boost (`1.45×`) | `totalEnemiesDefeated >= 200` | 435 |
| `PERK_SECOND_WIND` | Second Wind | Survive 1 lethal hit at `1 HP` (`2.0s` i-frames) | `bestDepth >= 1,500` | 610 |

#### D. Playable Avatars (`Assets/Data/Avatars/` — 11 SOs, 100% Cosmetic, Achievement-Only)
All 11 have complete 24×32 sprite sets (`portrait`, `idle[4]`, `fall[3]`, `move[4]`, `shoot[2]`, `stomp[2]`, `damage[2]`, `death[4]`, `landing[2]`).

| # | Avatar ID | Display Name | Unlock Requirement |
| ---: | :--- | :--- | :--- |
| 1 | `AVATAR_EXPLORER` | Default Explorer | Unlocked from start |
| 2 | `AVATAR_SHADOW_DIVER` | Shadow Diver | `DEPTH_500` (500 m) |
| 3 | `AVATAR_MAGMA_SURVIVOR` | Magma Survivor | `DEPTH_1500` (1,500 m) |
| 4 | `AVATAR_BONE_HUNTER` | Bone Hunter | `SLAYER_TOTAL_100` (100 kills) |
| 5 | `AVATAR_TREASURE_SEEKER` | Treasure Seeker | `HOARDER_1000` (1,000 lifetime gold) |
| 6 | `AVATAR_ABYSS_WALKER` | Abyss Walker | `RUNS_25` (25 runs) |
| 7 | `AVATAR_HELL_CONQUEROR` | Hell Conqueror | `DEPTH_5000` (5,000 m) |
| 8 | `AVATAR_SOUL_REAPER` | Soul Reaper | `SLAYER_TOTAL_1000` (1,000 kills) |
| 9 | `AVATAR_FORGE_TITAN` | Forge Titan | `WEAPON_MAX_ALL` (all 5 weapons Lv 5) |
| 10 | `AVATAR_WILD_KING` | Wild King | `BOSS_TOTAL_15` (15 boss defeats) |
| 11 | `AVATAR_FALLEN_SERAPH` | Fallen Seraph | `NO_HIT_1000` (1,000 m no-hit) |

#### E. Cosmetics (`Assets/Data/Unlockables/` — 16 SOs)
- **5 Stomp & Dive Trails (`1,770 G` early buy; all free via milestones):** `TRAIL_CYAN` (0G default), `TRAIL_MAGMA` (205G / 50 stomps), `TRAIL_CRIMSON` (340G / ×4 combo), `TRAIL_FROST` (410G / 1,500m), `TRAIL_GOLD` (815G / 10,000 lifetime gold).
- **5 Weapon Palette Variants (`2,725 G` = `5 × 545 G`; all auto-free at Weapon Lv 5 MAX):** Plasma Blue, Solar Gold, Abyss Violet, Emerald Arc, Prismatic Gold.
- **6 Legacy Skins (`3,090 G`):** **⚠️ STILL ORPHANED** — excluded from Loadout UI (`HellFallProjectBuilder.cs:2365`) and permanently overridden by `avatar.GetEffectiveRendererTint()` (`ProgressionService.cs:89-93`, `PlayerController.cs:215-217`), yet still toasted on `DEPTH_100` (`SKIN_DIVER`) and `DEPTH_3000` (`SKIN_RELIC`).

#### F. Achievements (`Assets/Data/Achievements/` — 28 SOs, **2,965 G** Total)
| Category | Count | Subtotal (G) | Notable Extra Unlocks |
| :--- | ---: | ---: | :--- |
| **Depth** (`100m..5000m`) | 5 | **600** | Shadow Diver, Magma Survivor, Hell Conqueror *(+ 5 orphaned Skins)* |
| **Slayer** (`10/run..1000 total`) | 5 | **510** | Bone Hunter, Soul Reaper, gates `UPG_FireRate` |
| **Stomp** (`5/run..100 total, ×3/×5`) | 4 | **325** | Gates `UPG_StompPower` & `UPG_StompRecharge` |
| **Gold & Runs** (`1st run, 500..2500G, 25 runs`) | 5 | **360** | Treasure Seeker, Abyss Walker |
| **Arsenal** (`5 wpns, 1 Lv5, 5 Lv5`) | 3 | **425** | Forge Titan |
| **No-Hit** (`300m, 1000m`) | 2 | **240** | Fallen Seraph |
| **Bosses** (`Magma, Frost, Broodmother, 15 total`) | 4 | **505** | Wild King |
| **Total** | **28** | **2,965 G** | **10 Avatars • 4 Upgrade Gates** |

#### G. Run Boons (16), Daily Bounties (18) & Mutators (8)
- **16 Run-Only Descent Boons** (`Assets/Data/Boons/`, drafted at `1000, 1750, 2750, 4000, 5500 m`):
  - *Stomp (5):* `ShockwaveBoots`, `ChainCapacitor`, `CrumbleSurge`, `HeavySlam`, `RapidRecovery`
  - *Weapon (5):* `OverheatedBarrels`, `RicochetShrapnel`, `Executioner`, `TwinEcho`, `PhasePierce`
  - *Survival (2):* `VampiricStomp`, `KineticShield`
  - *Utility / Mobility / Risk (4):* `MagnetOverdrive`, `GoldenTouch`, `AirDancer`, `GlassGreed` (`-1 Max HP` for `+50% gold & +25% DMG`)
- **18 Daily Bounties** (3 rolled/day, 1 per tier, filtered by `bestDepth` & unlocked weapons): Tier 0 **+35 G**, Tier 1 **+60 G**, Tier 2 **+95 G**, plus 3-of-3 Chest **+100 G** = **`290 G / day`**.
- **Daily Seeded Tiers** (best-of-3 official attempts): Bronze `300m` (**+40 G**), Silver `750m` (**+80 G**), Gold `1,500m` (**+140 G**) = **`260 G / day`**.
- **8 Rotating Mutators:** `StompFrenzy`, `RicochetFever` (forced weapon), `LaserLabyrinth` (forced weapon), `LowGravityDrift`, `GoldenRush` (`1.6×` gold), `GlassCannon` (`2 HP, +55% DMG, +25% ROF`), `SpreadMayhem` (forced weapon), `BountyBlitz`.

---

### 2.2 Economy Math & `CoinFortune` Break-Even Analysis

| Metric | Milestone Path (G) | Early / Coin-Buy Path (G) |
| :--- | ---: | ---: |
| 8 Permanent Upgrades (34 steps) | 16,250 | 16,250 |
| 4 Weapon Unlocks + 20 Mastery Steps | 14,370 | 15,365 |
| 5 Starting Perks | 1,865 | 1,865 |
| **Core Gameplay Sinks** | **32,485 G** | **33,480 G** |
| Optional Active Cosmetics (all free via milestones) | 0 | +4,495 |
| **All Visible Sinks** | **32,485 G** | **37,975 G** |

- **Faucets:**
  - *In-Run `RunCoins`:* Standard segments average `2.15` coins/`100m` + `3.49` enemy slots/`100m` (enemies yield `2–6 G` + `2–5 G` stomp bonus + physical drop). Stomp combos add `+2 × combo` (≥×2). Special rooms drop Golden Enemies (`5×` reward + 3 coins). Bosses drop `25 / 35 / 45 G` (`105 G` full clear). Typical run estimate: **~25–45 G** beginner (`200–350m`), **~100–180 G** mid-game (`800–1,500m`), **~280–450 G** late-game (`2,500–3,500m`).
  - *End-of-Run Bonuses:* Depth Bonus = `Floor(depth / 100) × 3 G`; Fortune Bonus = `Round((RunCoins + DepthBonus) × (CoinYieldMult - 1))`.
  - *Meta Faucets:* Achievements **`2,965 G`** (`9.1%` of core sink); Daily Cap **`550 G / day`** (`290` bounties + `260` tiers).
  - *Completion Horizon:* ~`35–45` active daily days (+ ~120–180 runs) or ~`180–250` pure endless runs. First upgrade (`60 G`) arrives after **Run 1–2** thanks to `FIRST_RUN` (`25 G`) + `DEPTH_100` (`20 G`).

#### `CoinFortune` Marginal ROI Trap (`130` base / `2.05×` mult / flat `+8%/lv`)

| Level | Bonus | Step Cost | **Marginal Base Gold Required** | Runs @ 150 G Base |
| ---: | ---: | ---: | ---: | ---: |
| Lv 1 | +8% | 130 G | **1,625 G** | 10.8 runs |
| Lv 2 | +16% | 265 G | **3,313 G** | 22.1 runs |
| Lv 3 | +24% | 545 G | **6,813 G** | 45.4 runs |
| **Lv 4** | +32% | **1,120 G** | **14,000 G** | **93.3 runs** |
| **Lv 5** | +40% | **2,295 G** | **28,688 G** | **191.3 runs** |

> **Reuse Lesson:** Excluding `CoinFortune` itself, *all other core sinks combined* total only **`28,130 G`**. Buying Lv 5 (`2,295 G`) mathematically demands earning more gold **after** purchase than the rest of the game costs! In your next project, cap gold-yield upgrades at 3–4 levels or use a gentler multiplier (`1.55–1.65×`) so every level pays itself back within 15–40 runs.

---

### 2.3 Upgrade-Path Bugs & Pitfalls to Fix Before Reusing

1. **HIGH — Integer Rounding Breaks Fractional Gold Multipliers (`GameManager.cs:1003`):** `Mathf.RoundToInt(1f * CoinMultiplier)` turns `1.20×..1.40×` (`RicochetFever`, `SpreadMayhem`, `LowGravityDrift`, `LaserLabyrinth`, `GlassCannon`, `BountyBlitz`) into **`1` (+0% bonus)** while rounding `1.50×` (`GlassGreed`) and `1.60×` (`GoldenRush`) to **`2` (+100% bonus)**! Stomp combo bonuses (`PlayerController.cs:399-401`) and boss gold (`BiomeBossController.cs:480`) also ignore `CoinMultiplier`. **Fix:** Use a float accumulator (`_coinFraction += amt * mult`) or apply the multiplier once at run end.
2. **HIGH — Legacy Skins Still Orphaned & Falsely Toasted (`ProgressionService.cs:89-93, 918-931`):** Strip `UnlockableKind.Skin` entirely in a future project (stick to Avatars + Trails + Weapon Variants).
3. **MEDIUM — Mid-Run Achievements Missing from Game Over `NEW:` List (`GameManager.cs:256-263, 885-935`):** Live-unlocked titles are added to `save.unlockedAchievements`, so `EvaluateRunAchievements` skips them when building `RunSummary.UnlockedAchievementTitles`. Track run-scoped unlocks in a list instead.
4. **MEDIUM — Chained `HOARDER_*` Achievement Lag (`ProgressionService.cs:849-856`, `GameManager.cs:885-904`):** End-of-run achievement coins aren't credited to `totalCoinsEarned` inside the loop, and `EvaluatePeakBounties` runs *after* `EvaluateRunAchievements`, delaying gold milestones by 1 run.
5. **MEDIUM — Single-Run Achievement Progress Stuck at `0/N` (`AchievementConfig.cs:26-34`):** `SLAYER_10` and `STOMPER_5` have no `bestRunEnemies` / `bestRunStomps` fields in save data, so lock hints always read `(0/10)` / `(0/5)`.
6. **MEDIUM — Daily Mode Pollutes Endless Stats & Allows Infinite Practice Gold (`GameManager.cs:834-891`, `DailyChallengeService.cs:344-365`):** Daily runs still update `bestNoHitDepth`, `bestStompCombo`, and `deepestBiomeIndex`, unlock Endless achievements under overpowered mutators, and pay full `RunCoins` (incl. `1.6× GoldenRush`) on unlimited attempt 4+ practice runs.
7. **LOW — Minor Cleanup:** Enforce `WeaponVariant` weapon ownership inside `ProgressionService` (not just UI); update floating text to include `BountyHunter` (+1) and coin multipliers; run `EvaluateMetaAchievements` on migration/menu load; replace hardcoded weapon counts (`4`/`5`), biome depths (`{500, 1500, 3000}`), and base stats with single-source config reads.

---

## 3. Pillar 2 — Player Retention Strategies (Micro / Meso / Macro)

```mermaid
flowchart TD
    subgraph MICRO["Micro Loop (In-Run / Minute-to-Minute)"]
        M1["Play-First Entry + Non-Blocking Cues"] --> M2["Stomp Chains, Coin Streaks & Live Toasts"]
        M2 --> M3["Special Rooms (7-10 segs): Treasure / Weapon Trial / Cursed Vault"]
        M3 --> M4["Best-Depth Ghost Line + 50m Biome Ping"]
        M4 --> M5["Zero-Pause In-World Boon Drafts (150m+ gap)"]
        M5 --> M6["Biome Warden Bosses + Ballistic Recovery Platform"]
    end

    subgraph MESO["Meso Loop (Session / One More Run)"]
        S1["0.8s Death Reveal + Count-Up + +/- Last Run Delta"]
        S2["Next-Goal Spotlight CTA (5-Tier Priority Funnel)"]
        S3["Dual-Path Unlocks (Depth Discount vs Early Buy)"]
        S4["0-Friction Retry + 540x540 Shareable Run Card"]
        S1 --> S2 --> S3 --> S4
    end

    subgraph MACRO["Macro Loop (Day-to-Day / Long-Term)"]
        D1["Daily Seeded Descent (FNV-1a UTC, Best-of-3, 8 Mutators)"]
        D2["3 Eligibility-Filtered Daily Bounties + 3/3 Chest"]
        D3["11 Cosmetic Avatars + 28 Achievements + 5x5 Mastery"]
    end

    MICRO --> MESO
    MESO -->|Retry| MICRO
    MESO -->|Menu Dots| MACRO
    MACRO --> MICRO
```

### 3.1 Highlights Worth Cloning Directly
- **Zero-Pause In-World Boon Drafting (`BoonChoiceRow.cs`, `UIManager.cs:1525-1542`):** 3 lane pickups (`±3.5, 0`) sink gently (`4 u/s` for `6u` within `14u`) inside a zero-RNG `ClearBand`, while the mobile Stomp button auto-fades to `0.08` alpha so it never blocks the right choice.
- **`EncounterScheduler.cs`:** Sorts boon and boss depths into one queue, guarantees 1 active event at a time, enforces `minEventGapMeters = 150m`, and postpones (never skips/stacks) overdue events.
- **Boss Skill Reward & Zero-Softlock Recovery (`BiomeBossController.cs`, `BossRecoveryPlatform.cs`):** 3 Warden bosses (`1250m / 2250m / 3250m`; `40 / 56 / 72 HP`; enrage `<= 45%`; `2.25×` crown stomp bounce; `+1 HP` or Shield on kill). Falling below the arena lifts the player on a collider-free platform at `14 u/s` with exact ballistic apex velocity `sqrt(2*g*deltaY)` while steering & shooting stay live.
- **Emotional Depth Anchors:** `BestDepthMarker` ghost line (`>= 80m`, gold in Endless / cyan in Daily) + `50m` anticipation ping *only* for unreached biomes.
- **Next-Goal Spotlight (`ProgressionService.cs:186-380`):** Single highest-leverage CTA on Game Over: Unseen Avatar → Affordable Upgrade → Affordable Weapon → Near-Miss Biome (`<= 120m`) → Highest completion ratio (Upgrade vs Avatar) → Endless Master fallback.
- **Offline Deterministic Dailies (`DailyChallengeService.cs`, `GeneratorRng.cs`):** FNV-1a 32-bit hash over `"{salt}:{yyyyMMdd}"` using 3 salts (`HELLFALL_DAILY_SHAFT`, `HELLFALL_DAILY_MUTATOR`, `HELLFALL_BOUNTIES`). Best-of-3 official runs (`Bronze/Silver/Gold` = `260 G`) + 3 eligibility-filtered bounties + chest (`290 G`) = **`550 G / day`**.
- **Top-5 Endless Run History** + **4 Main Menu notification dots** + **Special Rooms** (`SEG_28` Treasure Shaft, `SEG_29` Weapon Trial, `SEG_30` Cursed Vault).

### 3.2 Retention Bugs & Gaps to Fix Before Reusing
1. **CRITICAL — Client-Clock Rollback Exploit (`DailyChallengeService.cs:26-28, 74-109`):** `save.dailyDateKey != today` lets offline players toggle device date back/forward to farm `550 G` infinitely. **Fix:** Store `lastDailyDateInt` and only roll forward when `todayInt > lastDailyDateInt` (or use server time).
2. **BUG — Practice Daily Runs Falsely Show `NEW BEST!` & Ghost Line (`GameManager.cs:834-840`, `BestDepthMarker.cs:81-155`):** Attempt 4+ doesn't update `dailyBestDepth` yet still computes `isNewBest = CurrentDepth > prevDailyBest`. Gate `isNewBest` and `"NEW RECORD!"` on `isOfficial`.
3. **BUG — Daily Determinism Leaks:** `GameManager.OfferBoonChoices` (`:446`), `GameManager.ActivateWeaponTrial` (`:765-781`), and `EnemyController` (`:165, 169, 578`) use `UnityEngine.Random` instead of a seeded `IGeneratorRng`.
4. **PACING — First Boon Arrives Too Late (`1,000 m`) & Endless Stops Past `5,500 m`:** New players rarely reach `1,000 m` in their first 5–10 runs, missing the roguelite drafting hook entirely. Place a "hook boon" around `250–350 m` and loop boons/bosses infinitely past `3,250 m` / `5,500 m`.
5. **TUNING — `NextGoalSpotlight` Gaps (`ProgressionService.cs:186-380`):** `NextGoalActionType.OpenDaily` is wired in `UIManager` but **never emitted**! Also skips affordable Weapon Mastery & Perks, and places `UPGRADE READY!` (P2) *above* emotional Near-Miss Biome (P4).
6. **DATA ISOLATION:** `save.lastRunDepth` is shared between Endless and Daily (`GameManager.cs:827-828`), corrupting `vs LAST RUN` deltas; `GameEvents.OnBestDepthBroken` has zero subscribers.

### 3.3 Missing Retention Hooks Worth Adding in a Future Game
1. **Consecutive-Day Login / Daily Play Streak** with a 1-day streak-freeze forgiveness token.
2. **Weekly Contracts / Seasonal Mini-Pass** to bridge D3 → D14 retention beyond 24h dailies.
3. **Async Social Ghost / Seed-Code Sharing** (daily percentile badge or friend seed challenge).
4. **Opt-In Local Mobile Push Notifications** (daily reset / new mutator / streak-at-risk).
5. **Save Drafted Build in Run History & Run Cards** (`RunRecordEntry` currently omits boons, stomp combo, and bosses defeated).
6. **Comeback / Risk-Reward Choice** (optional "Double or Nothing" vault or 1× revive depending on monetization).

---

## 4. Pillar 3 — Weapons Design, Mastery Tracks & Combat Synergy

### 4.1 5-Weapon Archetype & Lv 1 → Lv 5 DPS Matrix (0 Global Upgrades, ModTier 0)

| Weapon | Role | Unlock (Mile / Early) | Lv 1 Base DPS | Lv 2 | Lv 3 (1st Twist) | Lv 4 | Lv 5 (Capstone + Free Style) | Mastery Sum |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | ---: |
| **Basic Blaster** | All-rounder | Free | `4.17` (`1.0 / 0.24s`) | 135G `+10% DMG/spd` (`4.58`) | 270G **Twin Pulse /4th** (`5.73` avg) | 515G `+10% ROF` (`6.30`) | 925G **+1 Pierce** (`12.60` 2-tgt) • Plasma Blue | **1,845 G** |
| **Spread Gun** | Swarm cone | `150m`: 205G / 305G | `7.08` (`3×0.85 / 0.36s`) | 165G `+10% DMG` (`7.79`) | 325G **+1 Pellet, +6°** (`10.39`) | 600G `+10% spd, +8% ROF` (`11.22`) | 1,035G **+1 Pellet (5), +4°** (`14.03`) • Solar Gold | **2,125 G** |
| **Burst Cannon** | Boss / elite | `400m`: 380G / 570G | `7.50` (`3×1.25 / 0.50s`) | 195G `+10% DMG` (`8.25`) | 395G **-25% burst gap** (`0.049s`) | 695G `+10% ROF` (`9.08`) | 1,170G **+1 Round (4)** (`12.10`) • Abyss Violet | **2,455 G** |
| **Ricochet Gun** | Corridor bank | `750m`: 570G / 855G | `7.94` (`2×1.35 / 0.34s`) | 230G `+10% DMG` (`8.74`) | 455G **+1 Bounce (3)** | 790G `+15% spd & life` | 1,305G **+25% Post-Bounce** (`10.92`) • Emerald Arc | **2,780 G** |
| **Laser** | Pierce / armor | `1200m`: 845G / 1265G | `6.60` (`1.1×6, 14u`) | 270G `+10% DPS` (`7.26`) | 515G **+30% Width** (CircleCast) | 885G `+12% DPS, +2m rng` (`8.05`) | 1,495G **50% Armor Bypass** (+93% vs shell) • Gold | **3,165 G** |

### 4.2 High-Value Weapon Design Patterns to Reuse
1. **Two-Asset Split (`WeaponConfig` + `WeaponUpgradeTrack`):** Clean separation between base physics tuning and mastery/hybrid unlock rules.
2. **Alternating 4-Step Mastery Cadence:** `Stat → Mechanical Twist → Handling → Identity Capstone + Free Prestige Variant`. Keeps power creep tight while making every single level feel distinct.
3. **In-Run "Try Before You Buy":** `SEG_29_Special_WeaponTrial` prioritizes **locked** weapons (carrying current `WeaponModTier`, zero save mutation) and 3 Daily Mutators force-equip locked weapons for a whole run.
4. **Layered Additive Core + Multiplicative Spike Formula:**
   - `CoreDmg = 1 + GlobalUpgrade(0..0.40) + Boon/Mutator + ModTier×0.15` → multiplied by `DamageBoost(1.50)` × `Executioner(1.35)` × `EchoSurge(1.25)`.
   - `CoreRof = 1 + GlobalUpgrade(0..0.30) + Mutator + ModTier×0.08` → multiplied by `FireRateBoost(1.45)`. Laser scales global ROF at **`75%` efficiency** (`laserDPS = base × (1+wDmg) × globalDmg × laserRate × 6.0`).
   - Hard caps: `projectiles ∈ [1, 7]`, `bounces ∈ [0, 5]`, `ModTier ∈ [0, 3]`, `fireInterval >= 0.06s`, `burstDelay >= 0.025s`. Flat-damage proc bolts (`RicochetShrapnel 1.15`, `ShockwaveBoots 1.35`) prevent quadratic scaling.
5. **Cross-Archetype Boon Fallbacks:** `TwinEcho` gives `+1 projectile` OR `+22% Laser beam width` so beam weapons never hit "dead boons."

### 4.3 Weapon Bugs & Refactoring Blueprint
- **3 Earlier Bugs Still Unfixed:**
  1. **Ricochet platform self-trap (`Projectile.cs:239-242, 270-285`):** `0.08f` push-out `< 0.22f` radius causes immediate self-re-hit, ignores `hit.normal` (always flips Y), and double-fires with `OnTriggerEnter2D`.
  2. **Laser impact flicker (`PlayerLaserBeam.cs:50-54`):** Sets `impactRenderer.enabled = false` every frame before early-returning on `0.08s` tick (OFF ~80% of frames).
  3. **Laser 16-hit unfiltered buffer (`PlayerLaserBeam.cs:17, 58-62`):** Coins/props/player collider eat slots in `_hits[16]`.
- **Newly Caught Bugs:**
  4. **`Phase Pierce` double-counted on Laser (`WeaponSystem.cs:87` + `EnemyController.cs:486`):** Adds `boonMods.ExtraArmorBypass` twice (`80%` at Lv 1–4, `100%` at Lv 5).
  5. **Basic Blaster Lv 3 `Twin Pulse` disabled by `Twin Echo` (`WeaponSystem.cs:136`):** Checks `count == 1` instead of `cfg.projectileCount == 1`.
  6. **Burst Cannon truncation & GC (`WeaponSystem.cs:104-126`):** `StopCoroutine` cuts off final burst shots at high ROF; `new WaitForSeconds` allocates every shot.
  7. **`WeaponTrial` issues (`GameManager.cs:348, 769-809, 1061-1064`):** Overrides forced-weapon Daily mutators, lasts forever past `3,000 m`, and expires silently with no toast/SFX.
  8. **Other:** Per-projectile `new Gradient()` GC (`Projectile.cs:76-88`), SpreadGun Lv 5 hitting `7`-pellet clamp at `ModTier 2`, asymmetric `ModTier` perks (Laser/Burst get none), and Weapon Inspector UI showing only Lv 1 base stats (`UIManager.cs:2059-2061`).
- **Next-Project Architecture:** Use polymorphic `IWeaponFireMode` strategies, a single-source `DamagePacket` struct, dedicated enemy/solid `LayerMask`s, separated beam visual vs. tick updates, timer-driven bursts, and fixed-duration/distance Weapon Trials with a post-run unlock CTA.

---

## 5. Pillar 4 — UI Engagement, Onboarding, Tactile Feedback & Mobile UX

### 5.1 Engagement Patterns Worth Extracting
- **Main Menu Hooks:** 4 affordance notification dots, tappable Avatar Quick-Carousel (1-tap equip / lock deep-link), unscaled logo bob + `PLAY` breathing pulse (composed with press squash), Play-First entry (zero modal wall before Run 1).
- **Non-Blocking 3-Stage Onboarding (`OnboardingCueController.cs`):** HUD pill adapts copy to active `TouchControlMode` (`DragToSteer → TapStomp → TapWeaponSwap`) and auto-advances on actual player inputs.
- **Tactile & Denied Feedback:** `DeniedTapFeedback` (`IPointerClickHandler` micro-shake + SFX + haptic on non-interactable locked/unaffordable buttons), `SliderReleaseHandler` (deferred save-on-release so volume drags don't thrash disk), `MobileHaptics` (3-tier Android `VibrationEffect`).
- **Staged Game Over Celebration (`UIManager.cs:1174-1208, 1666-1804`):** `0.8s` death-anim hold (`dt <= 0.05f` clamped), `OutBack` card pop, `0.58s` `OutCubic` count-up with `0.08s` staggered rows, confetti + `NEW BEST!` (or `±X m vs LAST RUN`), itemized coin breakdown, timed announcer delay (`+0.45s` + toast hold `+0.9s`).
- **Smart Queued Toasts (`UIManager.cs:1265-1436`):** FIFO queue with context-aware position/scale (`Playing` / `GameOver` / `MainMenu`), `IsToastBlocked()` arbitration against Boss Bar / Biome Banner / Pause, and `1.2s` min-read re-queueing.
- **Zero-Churn HUD:** Buff hash-diffing (skips string formatting until displayed second changes), hollow 9-sliced Low-HP vignette respecting `reduceFlashes`, Damage-preempts-Milestone flash arbitration, Stomp fade during `BoonChoiceRow`, and pooled `FloatingTextManager` with horizontal orthographic clamping.
- **Pixel-Art Share Card (`RunCardSharer.cs`):** Software-rendered `540×540` `Point`-filtered PNG with embedded `5×7` bitmap font + nearest-neighbor sprite blitting from non-readable atlases via temporary `RenderTexture`.

### 5.2 Critical & Medium UX Bugs to Fix Before Porting

| Severity | Bug & Citation | Fix |
| :---: | :--- | :--- |
| **CRITICAL** | **`UIButtonFeedback` is 100% dead code** (`UIButtonFeedback.cs:39, 48, 86` vs. `ExecuteEvents.cs:310-312`). Setting `enabled = false` at rest prevents uGUI from sending `OnPointerDown/Up/Exit` ever again! | Keep `enabled = true`, delete `Update()`, and drive the spring via coroutine or a single static ticker. |
| **CRITICAL** | **`RunCardSharer` never attaches the PNG on Android** (`RunCardSharer.cs:163-190`). Passes `filePath` into `TryOpenNativeShareSheet`, then ignores it and sends `text/plain` only (no iOS share sheet either). | Add Android `FileProvider` + `EXTRA_STREAM` + `image/png` + `FLAG_GRANT_READ_URI_PERMISSION`, plus iOS `UIActivityViewController` (or `NativeShare`). |
| **HIGH** | **`FloatingTextManager.ClearAll()` leaks `_active = true`** (`FloatingTextManager.cs:90-96`). Deactivates GameObjects without clearing `_active`, wasting pool slots until expiry. | Add `Deactivate()` setting `_active = false; gameObject.SetActive(false);`. |
| **MEDIUM** | **Toast `OutBack` clipped + stale `_toastRoutine`** (`UIManager.cs:1397, 386-412`). Uses `Mathf.Lerp` (clamps `[0,1]`) instead of `Mathf.LerpUnclamped`, and `OnDisable()` never nulls `_toastRoutine` (stalls queue on re-enable). | Use `LerpUnclamped` and reset coroutine handles in `OnDisable()`. |
| **MEDIUM** | **`OnboardingCueController` edge bugs** (`OnboardingCueController.cs:52-55, 101, 122-141`). Pause wipes Run 1 cue; stomping early still triggers `"TAP STOMP"`; swaps at `0m` ignored; relies on external `raycastTarget = false`. | Suspend (don't hide/reset) on Pause, guard `!_runHasStomped`, remove `CurrentDepth > 0` check, enforce `raycastTarget = false` in `Awake`. |
| **MEDIUM** | **`DeniedTapFeedback` stale position & idle `Update()`** (`DeniedTapFeedback.cs:29-33, 44-50`). Caches `_restPosition` pre-layout and ticks forever when idle. | Capture `_restPosition` when starting a shake (if idle) and disable `Update()` via coroutine/runner; add optional red tint flash. |
| **MEDIUM** | **iOS Haptics silent for Light/Medium** (`MobileHaptics.cs:58-59`). Only fires coarse `Handheld.Vibrate()` at `>= 36ms`. | Integrate native iOS `UIImpactFeedbackGenerator` bridge. |
| **MEDIUM** | **`TouchInputButton.OnPointerEnter` hijack** (`TouchInputButton.cs:71-79`) + hardcoded stomp deadzone (`PlayerInputHandler.cs:243`). | Guard `_activePointerId` inside `OnPointerEnter`; derive stomp rect from actual `RectTransform`. |
| **MEDIUM** | **Pending volume save lost on non-button close / quit** (`UIManager.cs:1072-1084, 2533-2542`) + `PopCard()` overlapping coroutines (`:1456-1467`). | Flush `SavePendingVolumes()` in `CloseSubPanels`, `OnDisable`, `OnApplicationQuit`; track active pop coroutines per panel. |
| **MEDIUM** | **Notification dot fatigue & missing Trail dot** (`DailyChallengeService.cs:172-177`, `ProgressionService.cs:972-987`). Daily dot stays on until all 3 runs + 3 bounties finish; free-claimable Trails don't light Loadout dot. | Consider dimming Daily dot after 1st run or when bounties claimable; include `IsFreeMilestoneMet` Trails in Loadout badge. |
| **DEBT** | **`UIManager.cs` monolith (2,628 lines)** double-refreshes all 7 inactive meta panels on every `Save()` and allocates a coroutine + closure per coin (`UIManager.cs:1619-1621`). | Split into `ScreenRouter`, `ToastService`, `ScreenFlashController`, zero-GC float-timer `HudPresenter`, and lazy `OnEnable` per-panel presenters. |

---

## 6. Future Project Extraction Playbook (Starter-Kit Checklist)

1. **Copy Directly (Zero Refactor):** `JuiceEase.cs`, `ResponsiveCanvasScaler.cs`, `SafeAreaFitter.cs`, `SliderReleaseHandler.cs`, `EncounterScheduler.cs`, `GeneratorRng.cs`, and the `ProgressionCatalog` + `RunProgressionModifiers` + `PurchaseResult` data architecture.
2. **Copy + Quick Patch (<30 min each):**
   - `UIButtonFeedback.cs` (keep `enabled = true`, coroutine spring).
   - `FloatingTextManager.cs` / `FloatingTextItem.cs` (reset `_active` in `ClearAll`, expose font).
   - `DeniedTapFeedback.cs` (capture `_restPosition` on shake, coroutine shake, optional red flash).
   - `SaveSystem.cs` (strip legacy `Skin` fields, use `File.Replace`).
   - `DailyChallengeService.cs` (monotonic `todayInt > lastDailyDateInt` rollover guard).
   - `RunCardSharer.cs` (wire Android `FileProvider` + `EXTRA_STREAM` + iOS share sheet).
   - `MobileHaptics.cs` (decouple `SaveSystem`, add iOS Taptic Engine bridge).
3. **Rebuild Cleanly From Proven Pattern:**
   - Modular `UIManager` (ScreenRouter + ToastService + lazy panel presenters).
   - `IWeaponFireMode` strategies + unified `DamagePacket` + dedicated physics `LayerMask`s + distance/time-bounded `WeaponTrial`s.
   - Generic `OnboardingStep[]` queue + `IChoiceOffer` zero-pause in-world drafting row.
   - Float-accumulator gold multipliers + single-source biome/base-stat config + realistic `CoinFortune` break-even curve (`1.55–1.65×`).
4. **Add On Top for Stronger D1–D30 Retention:**
   - Early "Hook Boon" around `250–350 m` (and endless post-3250m looping).
   - Consecutive-day streak with 1-day freeze token + weekly contract/pass.
   - Emit `OpenDaily`, Weapon Mastery, and Perk CTAs inside `NextGoalSpotlight` (elevating Near-Miss Biome above `UPGRADE READY!`).
   - Opt-in mobile push notifications for daily resets & async seed-code/leaderboard sharing.
   - Persist drafted boons in Top-5 Run History and render them on the shareable Run Card.
