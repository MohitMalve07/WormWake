# WormWake — Pre-Production Asset Reuse Report (Phase 6 Audio)

**Date:** 2026-12-30  
**Library Audited:** `D:\Gen GSAP\reusable_asset_library\asset_library.json` (v1.4, `307` cataloged, `239` approved)  
**Policy:** Only assets with `"status": "approved"` and `"reuse_allowed": true` are reused. Originals inside `reusable_asset_library` are NEVER modified.

## Availability Matrix (Audio — `02_audio/`)

| Role | Reused Library ID | Original Path | License | Action |
| :--- | :--- | :--- | :--- | :--- |
| Desert wind bed | `SFX-0066` | `02_audio/ambience/SFX-0066_gentle-outdoor-wind_v001.mp3` | CC0 1.0 | Layered into `AMB_DesertWind.ogg` |
| Sand rustle / surf bed | `SFX-0092` | `02_audio/sound_effects/foley/SFX-0092_granular-sand-pour-on-slate_v001.mp3` | CC0 1.0 | Layered into `AMB_DesertWind.ogg` & `SFX_Surf_CleanLanding.wav` |
| Oasis birds | `SFX-0083` | `02_audio/ambience/SFX-0083_morning-forest-birds_v001.mp3` | CC0 1.0 | Layered into `AMB_OasisPool.ogg` |
| Oasis water bubbles | `SFX-0076` | `02_audio/sound_effects/science/SFX-0076_chemistry-beaker-bubbles_v001.mp3` | CC0 1.0 | Layered into `AMB_OasisPool.ogg` |
| Warm drum thump | `SFX-0078` | `02_audio/sound_effects/impacts/SFX-0078_warm-cinematic-drum-thump_v001.mp3` | CC0 1.0 | Layered into `SFX_Combat_Slam.wav` |
| Dew bubble pop | `SFX-0038` | `02_audio/sound_effects/cartoon/SFX-0038_wet-bubble-pop_v001.mp3` | CC0 1.0 | Layered into `SFX_Pickup_Dew.wav` |
| Reward bell ding | `SFX-0064` | `02_audio/sound_effects/celebration/SFX-0064_positive-reward-ding_v001.mp3` | CC0 1.0 | Layered into `SFX_Pickup_Relic.wav` |
| UI pop accent | `SFX-0002` | `audio/v001_fx03_pop.mp3` | CC0 1.0 | Layered into `SFX_UI_Tap.wav` |
| Metallic clink | `SFX-0003` | `audio/v001_fx04_metal_clink.mp3` | CC0 1.0 | Layered into `SFX_Boss_TollCrabCrack.wav` |

## New Assets Acquired / Generated (Project-Specific)
- **Openverse verified fetches:** attempted via `Tools/audio_pipeline/fetch_openverse_audio.py` with live Freesound license-page checks (`CC0 1.0` / `CC BY 3.0/4.0` only; `NC`/`SA`/`ND` rejected).
- **Fish Audio TTS (`model: s3-pro-free`):** comic vocalizations (`fish_mabel_bleh`, `fish_faceplant_mmf`, `fish_mabel_sneeze`) via `Tools/audio_pipeline/generate_fish_cues.py`, with automatic formant-synth fallback if API unavailable.
- **Original Python DSP + FFmpeg mastering:** 7 seamless stereo music loops (5 phase-locked `116 BPM` adaptive stems + Toll Crab boss + Last Well menu), 2 seamless ambience loops, and 27 mono 44.1 kHz SFX under `Assets/Audio/`.

All outputs are audited by `Tools/audio_pipeline/validate_audio.py` (`Assets/Audio/audio_manifest.json` + `Assets/Audio/AUDIO_CREDITS.md`).
