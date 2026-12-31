using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace WormWake.Editor
{
    /// <summary>
    /// Configures Unity 6 AudioImporter settings for all clips under Assets/Audio/,
    /// populates Assets/Data/AudioLibrary.asset, and optionally routes AudioManager
    /// to an existing AudioMixer asset (never creates or edits .mixer YAML).
    /// </summary>
    public static class WormWakeAudioImporter
    {
        private const string AudioRoot = "Assets/Audio";
        private const string LibraryPath = "Assets/Data/AudioLibrary.asset";

        [MenuItem("WormWake/Audio/Import & Configure All Audio Assets")]
        public static void MenuConfigureAll()
        {
            var lib = ConfigureAllAudioAndBuildLibrary();
            Debug.Log($"[WormWakeAudioImporter] Configured audio assets and updated {LibraryPath} ({lib.sfxEntries.Length} SFX entries).");
        }

        [MenuItem("WormWake/Audio/Route AudioManager To Existing Mixer")]
        public static void MenuRouteExistingMixer()
        {
            var mgr = Object.FindAnyObjectByType<AudioManager>();
            if (mgr == null)
            {
                Debug.LogWarning("[WormWakeAudioImporter] No AudioManager found in the active scene.");
                return;
            }
            bool routed = TryRouteAudioManagerToExistingMixer(mgr);
            if (routed)
            {
                EditorUtility.SetDirty(mgr);
                Debug.Log("[WormWakeAudioImporter] Routed AudioManager to existing AudioMixer.");
            }
            else
            {
                Debug.Log("[WormWakeAudioImporter] No AudioMixer asset found. Software bus routing remains active.");
            }
        }

        public static AudioLibrary ConfigureAllAudioAndBuildLibrary()
        {
            if (!AssetDatabase.IsValidFolder(AudioRoot))
                throw new DirectoryNotFoundException($"Missing audio root folder: {AudioRoot}");

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { AudioRoot });
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string guid in guids)
                {
                    ConfigureAudioClipImporter(AssetDatabase.GUIDToAssetPath(guid));
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }

            if (!AssetDatabase.IsValidFolder("Assets/Data"))
                AssetDatabase.CreateFolder("Assets", "Data");

            var lib = AssetDatabase.LoadAssetAtPath<AudioLibrary>(LibraryPath);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<AudioLibrary>();
                AssetDatabase.CreateAsset(lib, LibraryPath);
            }

            PopulateAudioLibrary(lib);
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            return lib;
        }

        private static void ConfigureAudioClipImporter(string assetPath)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as AudioImporter;
            if (importer == null) return;

            string norm = assetPath.Replace('\\', '/');
            bool isLongStream = norm.Contains("/Music/") || norm.Contains("/Ambience/");
            bool isLongSfx = norm.Contains("Boss_TollCrabDefeat") || norm.Contains("Mabel_Bite")
                || norm.Contains("World_GoldenHour") || norm.Contains("UI_Results");

            importer.forceToMono = !isLongStream;
            importer.loadInBackground = false;

            var def = importer.defaultSampleSettings;
            if (isLongStream)
            {
                def.loadType = AudioClipLoadType.Streaming;
                def.compressionFormat = AudioCompressionFormat.Vorbis;
                def.quality = 0.72f;
                def.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                def.preloadAudioData = false;
            }
            else if (isLongSfx)
            {
                def.loadType = AudioClipLoadType.DecompressOnLoad;
                def.compressionFormat = AudioCompressionFormat.Vorbis;
                def.quality = 0.75f;
                def.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                def.preloadAudioData = true;
            }
            else
            {
                def.loadType = AudioClipLoadType.DecompressOnLoad;
                def.compressionFormat = AudioCompressionFormat.ADPCM;
                def.quality = 0.75f;
                def.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                def.preloadAudioData = true;
            }
            importer.defaultSampleSettings = def;

            if (!isLongStream && !isLongSfx)
            {
                var mob = def;
                mob.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
                mob.sampleRateOverride = 22050;
                importer.SetOverrideSampleSettings("Android", mob);
                importer.SetOverrideSampleSettings("iPhone", mob);
            }

            importer.SaveAndReimport();
        }

        private static AudioClip LoadClip(string path) => AssetDatabase.LoadAssetAtPath<AudioClip>(path);

        private static void PopulateAudioLibrary(AudioLibrary lib)
        {
            lib.musicSafe = LoadClip("Assets/Audio/Music/MUS_Stem_Safe.ogg");
            lib.musicRumble = LoadClip("Assets/Audio/Music/MUS_Stem_Rumble.ogg");
            lib.musicTeeth = LoadClip("Assets/Audio/Music/MUS_Stem_Teeth.ogg");
            lib.musicStorm = LoadClip("Assets/Audio/Music/MUS_Stem_Storm.ogg");
            lib.musicWormRideHum = LoadClip("Assets/Audio/Music/MUS_Stem_WormRideHum.ogg");
            lib.musicBoss = LoadClip("Assets/Audio/Music/MUS_Boss_TollCrab.ogg");
            lib.musicLastWell = LoadClip("Assets/Audio/Music/MUS_Menu_LastWell.ogg");

            lib.ambienceDesert = LoadClip("Assets/Audio/Ambience/AMB_DesertWind.ogg");
            lib.ambienceOasis = LoadClip("Assets/Audio/Ambience/AMB_OasisPool.ogg");

            lib.surfGlideLoop = LoadClip("Assets/Audio/SFX/Surf/SFX_Surf_GlideLoop.wav");

            var list = new List<SfxEntry>
            {
                // Surf (4)
                Entry("surf_clean",           "Assets/Audio/SFX/Surf/SFX_Surf_CleanLanding.wav",     AudioBus.Sfx, 0.78f, 1.00f, 1.00f, 0.06f, 2, 140),
                Entry("surf_plain",           "Assets/Audio/SFX/Surf/SFX_Surf_PlainLanding.wav",     AudioBus.Sfx, 0.62f, 0.94f, 1.06f, 0.08f, 1, 95),
                Entry("surf_gust",            "Assets/Audio/SFX/Surf/SFX_Surf_Gust.wav",             AudioBus.Sfx, 0.72f, 0.96f, 1.05f, 0.10f, 1, 115),
                Entry("surf_faceplant",       "Assets/Audio/SFX/Surf/SFX_Surf_FacePlant.wav",        AudioBus.Sfx, 0.88f, 0.96f, 1.04f, 0.14f, 1, 165),

                // Combat (6)
                Entry("combat_slam",          "Assets/Audio/SFX/Combat/SFX_Combat_Slam.wav",         AudioBus.Sfx, 0.92f, 1.00f, 1.00f, 0.05f, 2, 155),
                Entry("combat_pip_shot",      "Assets/Audio/SFX/Combat/SFX_Combat_PipShot.wav",      AudioBus.Sfx, 0.42f, 0.92f, 1.12f, 0.06f, 2, 65),
                Entry("combat_prickler_hit",  "Assets/Audio/SFX/Combat/SFX_Combat_PricklerHit.wav",  AudioBus.Sfx, 0.92f, 0.96f, 1.04f, 0.14f, 1, 200),
                Entry("combat_snatcher_steal","Assets/Audio/SFX/Combat/SFX_Combat_SnatcherSteal.wav",AudioBus.Sfx, 0.78f, 0.96f, 1.05f, 0.12f, 1, 130),
                Entry("combat_snatcher_slam", "Assets/Audio/SFX/Combat/SFX_Combat_SnatcherSlam.wav", AudioBus.Sfx, 0.86f, 0.96f, 1.05f, 0.08f, 2, 150),
                Entry("combat_scarf_slice",   "Assets/Audio/SFX/Combat/SFX_Combat_ScarfSlice.wav",   AudioBus.Sfx, 0.68f, 0.92f, 1.10f, 0.06f, 2, 110),

                // Mabel & Boss (7)
                Entry("mabel_lunge",          "Assets/Audio/SFX/Mabel/SFX_Mabel_Lunge.wav",          AudioBus.Sfx, 0.82f, 0.96f, 1.04f, 0.30f, 1, 175),
                Entry("mabel_wormride_start", "Assets/Audio/SFX/Mabel/SFX_Mabel_WormRideStart.wav",  AudioBus.Sfx, 0.88f, 1.00f, 1.00f, 0.30f, 1, 190),
                Entry("mabel_bite",           "Assets/Audio/SFX/Mabel/SFX_Mabel_Bite.wav",           AudioBus.Sfx, 0.95f, 0.98f, 1.02f, 0.20f, 1, 220),
                Entry("mabel_sneeze",         "Assets/Audio/SFX/Mabel/SFX_Mabel_Sneeze.wav",         AudioBus.Sfx, 0.88f, 0.98f, 1.02f, 0.25f, 1, 195),
                Entry("boss_tollcrab_warn",   "Assets/Audio/SFX/Mabel/SFX_Boss_TollCrabWarn.wav",    AudioBus.Sfx, 0.84f, 1.00f, 1.00f, 0.25f, 1, 180),
                Entry("boss_tollcrab_crack",  "Assets/Audio/SFX/Mabel/SFX_Boss_TollCrabCrack.wav",   AudioBus.Sfx, 0.92f, 0.96f, 1.05f, 0.12f, 1, 205),
                Entry("boss_tollcrab_defeat", "Assets/Audio/SFX/Mabel/SFX_Boss_TollCrabDefeat.wav",  AudioBus.Sfx, 0.98f, 1.00f, 1.00f, 0.50f, 1, 235),

                // Pickups & World (6)
                Entry("pickup_dew",           "Assets/Audio/SFX/Pickups/SFX_Pickup_Dew.wav",         AudioBus.Sfx, 0.56f, 0.95f, 1.12f, 0.04f, 3, 90),
                Entry("pickup_relic",         "Assets/Audio/SFX/Pickups/SFX_Pickup_Relic.wav",       AudioBus.Sfx, 0.84f, 1.00f, 1.00f, 0.08f, 2, 165),
                Entry("pickup_kite",          "Assets/Audio/SFX/Pickups/SFX_Pickup_Kite.wav",        AudioBus.Sfx, 0.82f, 1.00f, 1.00f, 0.20f, 1, 160),
                Entry("world_golden_hour",    "Assets/Audio/SFX/Pickups/SFX_World_GoldenHour.wav",   AudioBus.Sfx, 0.78f, 1.00f, 1.00f, 0.50f, 1, 175),
                Entry("world_oasis",          "Assets/Audio/SFX/Pickups/SFX_World_Oasis.wav",        AudioBus.Sfx, 0.76f, 1.00f, 1.00f, 0.40f, 1, 155),
                Entry("world_trick",          "Assets/Audio/SFX/Pickups/SFX_World_Trick.wav",        AudioBus.Sfx, 0.80f, 0.98f, 1.06f, 0.10f, 2, 160),

                // UI (4)
                Entry("ui_tap",               "Assets/Audio/SFX/UI/SFX_UI_Tap.wav",                  AudioBus.Ui,  0.66f, 0.97f, 1.04f, 0.04f, 2, 180),
                Entry("ui_denied",            "Assets/Audio/SFX/UI/SFX_UI_Denied.wav",               AudioBus.Ui,  0.72f, 1.00f, 1.00f, 0.10f, 1, 185),
                Entry("ui_pause",             "Assets/Audio/SFX/UI/SFX_UI_Pause.wav",                AudioBus.Ui,  0.68f, 1.00f, 1.00f, 0.08f, 1, 180),
                Entry("ui_results",           "Assets/Audio/SFX/UI/SFX_UI_Results.wav",              AudioBus.Ui,  0.84f, 1.00f, 1.00f, 0.30f, 1, 225),
            };

            lib.sfxEntries = list.ToArray();
            lib.RebuildLookup();
        }

        private static SfxEntry Entry(
            string key, string path, AudioBus bus, float vol,
            float minPitch, float maxPitch, float cooldown, int maxVoices, int prio)
        {
            return new SfxEntry
            {
                key = key,
                clip = LoadClip(path),
                bus = bus,
                volume = vol,
                minPitch = minPitch,
                maxPitch = maxPitch,
                cooldownSeconds = cooldown,
                maxConcurrentVoices = maxVoices,
                priority = prio
            };
        }

        public static bool TryRouteAudioManagerToExistingMixer(AudioManager audioMgr)
        {
            if (audioMgr == null) return false;
            string[] mixerGuids = AssetDatabase.FindAssets("t:AudioMixer");
            if (mixerGuids == null || mixerGuids.Length == 0) return false;

            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(AssetDatabase.GUIDToAssetPath(mixerGuids[0]));
            if (mixer == null) return false;

            var allGroups = mixer.FindMatchingGroups(string.Empty);
            AudioMixerGroup FindGroup(string name)
            {
                foreach (var g in allGroups)
                    if (g != null && string.Equals(g.name, name, System.StringComparison.OrdinalIgnoreCase))
                        return g;
                return null;
            }

            var master = FindGroup("Master");
            var music = FindGroup("Music") ?? master;
            var ambience = FindGroup("Ambience") ?? master;
            var sfx = FindGroup("SFX") ?? master;
            var ui = FindGroup("UI") ?? sfx;

            var so = new SerializedObject(audioMgr);
            so.FindProperty("audioMixer").objectReferenceValue = mixer;
            so.FindProperty("masterGroup").objectReferenceValue = master;
            so.FindProperty("musicGroup").objectReferenceValue = music;
            so.FindProperty("ambienceGroup").objectReferenceValue = ambience;
            so.FindProperty("sfxGroup").objectReferenceValue = sfx;
            so.FindProperty("uiGroup").objectReferenceValue = ui;
            so.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }
    }
}
