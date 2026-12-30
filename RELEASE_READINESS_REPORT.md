# WormWake — Release Readiness Report (Phase 10)

- **Generated (UTC):** 2026-12-30 12:44:20Z
- **Product / Company:** WormWake / WormWakeStudio
- **Bundle ID:** `com.wormwakestudio.wormwake`
- **Version:** `1.0.0` (Android code `1`, iOS build `1`)
- **Scripting / Stripping:** Android `IL2CPP / ARM64 / High`, iOS `IL2CPP / High`, `stripEngineCode=True`

## Automated Bot Balance Benchmarks (10 seeds each)

| Policy | Avg Dist (m) | Max Dist (m) | Oasis Rate | Toll Crab Rate | Avg Dew | Clean/Min | Worm Ride Safe |
| :--- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| `NoInput` | 1949 | 2704 | 100 % | 0 % | 0 | 0.0 | 0 % |
| `AlwaysHold` | 3059 | 4392 | 90 % | 0 % | 1 | 0.1 | 0 % |
| `FixedRhythm` | 2185 | 2963 | 80 % | 0 % | 1 | 0.2 | 0 % |
| `LookAheadSkilled` | 6002 | 9794 | 100 % | 60 % | 198 | 47.9 | 100 % |

- **Wake Risk-Reward (60 s baseline, 10 clean/min):** Safe = `0` Dew/min vs. Teeth = `2400` Dew/min (Wake inactive in Safe).

## Content & Technical Inventory

- Regions: `4` | Enemies: `7` | Bosses: `3` | Kites: `10`
- Museum: `60` Relics / `10` Shelves | Boards: `5` | Upgrades: `7` | Bounties: `10`
- SpriteAtlas V2 packs: `5` | Audio clips: `36`

## Compliance & Licensing Audit

- Franchise / trademark overlap check: `PASS (0 forbidden terms)`
- `Assets/Audio/AUDIO_CREDITS.md`: `PASS`
- `Assets/Audio/audio_manifest.json`: `PASS`
- `Assets/link.xml`: `PASS`
- Opt-in telemetry default (`save.telemetryEnabled`): `false` (local JSONL only, zero network/PII)

## Soft Launch KPI Targets (GDD p. 14)

| Metric | Target |
| :--- | ---: |
| D1 Retention | `32%` |
| D7 Retention | `8%` |
| D30 Retention | `2.5%` |
| First-run Clean Landings | `>= 5–7 / min` |
