using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace WormWake.Editor
{
    /// <summary>
    /// Phase 9 Mobile Optimization & Performance configuration:
    /// IL2CPP ARM64 (Android) & IL2CPP (iOS), ManagedStrippingLevel.High, stripEngineCode,
    /// SpriteAtlasV2 prebuild verification, audio mobile override verification, and size report.
    /// </summary>
    public static class WormWakePhase9Builder
    {
        private const string UrpAssetPath = "Assets/Settings/UniversalRP.asset";

        [MenuItem("WormWake/Phase 9/Configure Mobile Build & Verify")]
        public static void ConfigureMobileBuildAndVerify()
        {
            // Android: IL2CPP + ARM64 + High stripping
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.High);

            // iOS: IL2CPP + High stripping
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.iOS, ManagedStrippingLevel.High);

            // Engine stripping & portrait-only mobile orientation lock
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;

            // Quality & URP 2D integer-pixel performance settings
            QualitySettings.antiAliasing = 0;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;
            EditorSettings.spritePackerMode = SpritePackerMode.SpriteAtlasV2;

            var urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpAssetPath);
            if (urpAsset != null)
            {
                urpAsset.supportsHDR = false;
                urpAsset.msaaSampleCount = 1;
                urpAsset.useSRPBatcher = true;
                EditorUtility.SetDirty(urpAsset);
            }

            // Re-sync mobile audio overrides and SpriteAtlas V2 packs
            var audioLib = WormWakeAudioImporter.ConfigureAllAudioAndBuildLibrary();
            WormWakeSpriteAtlasPrebuild.GenerateAllAtlases();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            long artBytes = ComputeDirectoryBytes("Assets/Art");
            long audioBytes = ComputeDirectoryBytes("Assets/Audio");
            int atlasCount = AssetDatabase.FindAssets("t:SpriteAtlas", new[] { "Assets/Atlases" }).Length;
            int audioCount = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Audio" }).Length;

            Debug.Log(
                $"[WormWakePhase9] Mobile build configured: Android=IL2CPP/ARM64/High, iOS=IL2CPP/High, " +
                $"stripEngineCode={PlayerSettings.stripEngineCode}, atlases={atlasCount}, " +
                $"audioClips={audioCount}, sfxEntries={audioLib.sfxEntries?.Length ?? 0}, " +
                $"artMB={artBytes / (1024f * 1024f):F2}, audioMB={audioBytes / (1024f * 1024f):F2}");
        }

        private static long ComputeDirectoryBytes(string relDir)
        {
            if (!Directory.Exists(relDir)) return 0;
            long total = 0;
            foreach (string file in Directory.GetFiles(relDir, "*", SearchOption.AllDirectories))
            {
                if (file.EndsWith(".meta")) continue;
                total += new FileInfo(file).Length;
            }
            return total;
        }
    }
}
