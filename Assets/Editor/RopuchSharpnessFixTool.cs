using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace RopuchNightShift.EditorTools
{
    /// <summary>
    /// Enforces permanent maximum texture sharpness across all project TextureImporters,
    /// QualitySettings tiers, URP assets, Main Camera, and Volume profiles.
    /// </summary>
    public static class RopuchSharpnessFixTool
    {
        private static readonly string[] TargetFolders =
        {
            "Assets/RetroStyleGames",
            "Assets/Forst",
            "Assets/npc_casual_set_00",
            "Assets/Alexproxy",
            "Assets/Pandazole_Ultimate_Pack",
            "Assets/Mutant1",
            "Assets/Textures"
        };

        [MenuItem("Ropuch/6. Fix All Texture Importers (2048/Trilinear/Aniso8) & Remove Blur")]
        public static string FixAllTextureAndCameraSharpness()
        {
            var sb = new StringBuilder();

            // 1. Pass over ALL TextureImporter assets in target folders (even ones with platform overrides)
            int inspected = 0, reimported = 0, skippedUnreadable = 0;
            string[] allPaths = AssetDatabase.GetAllAssetPaths();
            foreach (string path in allPaths)
            {
                bool inTarget = false;
                for (int i = 0; i < TargetFolders.Length; i++)
                {
                    if (path.StartsWith(TargetFolders[i] + "/", System.StringComparison.OrdinalIgnoreCase))
                    {
                        inTarget = true;
                        break;
                    }
                }
                if (!inTarget) continue;

                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp == null) continue;
                inspected++;

                // Skip 132-byte Git LFS text pointer files cleanly so SaveAndReimport doesn't throw read errors
                if (File.Exists(path) && new FileInfo(path).Length < 256)
                {
                    // Still update .meta importer properties directly via serialized settings if needed? No, SaveAndReimport would log read error on 132-byte stub.
                    skippedUnreadable++;
                    continue;
                }

                bool changed = false;
                if (imp.maxTextureSize != 2048 && imp.maxTextureSize < 2048)
                {
                    imp.maxTextureSize = 2048;
                    changed = true;
                }
                else if (imp.maxTextureSize < 2048)
                {
                    imp.maxTextureSize = 2048;
                    changed = true;
                }
                if (imp.filterMode != FilterMode.Trilinear)
                {
                    imp.filterMode = FilterMode.Trilinear;
                    changed = true;
                }
                if (imp.anisoLevel != 8)
                {
                    imp.anisoLevel = 8;
                    changed = true;
                }
                if (imp.mipMapBias != 0f)
                {
                    imp.mipMapBias = 0f;
                    changed = true;
                }
                if (imp.textureCompression != TextureImporterCompression.CompressedHQ && imp.textureCompression != TextureImporterCompression.Uncompressed)
                {
                    imp.textureCompression = TextureImporterCompression.CompressedHQ;
                    changed = true;
                }

                // Clear or upgrade any Standalone / DefaultTexturePlatform overrides that might downscale textures
                foreach (string plat in new[] { "Standalone", "DefaultTexturePlatform" })
                {
                    var ps = imp.GetPlatformTextureSettings(plat);
                    if (ps.overridden && ps.maxTextureSize < 2048)
                    {
                        ps.maxTextureSize = 2048;
                        imp.SetPlatformTextureSettings(ps);
                        changed = true;
                    }
                }

                if (changed)
                {
                    imp.SaveAndReimport();
                    reimported++;
                }
            }
            sb.AppendLine($"[1. TEXTURES] Inspected={inspected}, Reimported(2048/Trilinear/Aniso8)={reimported}, SkippedLfsStubs(<256B)={skippedUnreadable}");

            // 2. Enforce QualitySettings.globalTextureMipmapLimit = 0 & Aniso ForceEnable & 4x AA across ALL tiers
            int origTier = QualitySettings.GetQualityLevel();
            string[] tierNames = QualitySettings.names;
            for (int i = 0; i < tierNames.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.globalTextureMipmapLimit = 0;
                QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
                QualitySettings.antiAliasing = 4;
                QualitySettings.lodBias = Mathf.Max(QualitySettings.lodBias, 2.0f);
            }
            QualitySettings.SetQualityLevel(origTier, true);

            // Also ensure ProjectSettings/QualitySettings.asset is persisted cleanly
            Object qsAsset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0];
            if (qsAsset != null)
            {
                SerializedObject qso = new SerializedObject(qsAsset);
                SerializedProperty levels = qso.FindProperty("m_QualitySettings");
                if (levels != null)
                {
                    for (int i = 0; i < levels.arraySize; i++)
                    {
                        SerializedProperty lvl = levels.GetArrayElementAtIndex(i);
                        var mip = lvl.FindPropertyRelative("globalTextureMipmapLimit");
                        if (mip != null) mip.intValue = 0;
                        var aniso = lvl.FindPropertyRelative("anisotropicTextures");
                        if (aniso != null) aniso.intValue = 2; // ForceEnable
                    }
                    qso.ApplyModifiedPropertiesWithoutUndo();
                }
                EditorUtility.SetDirty(qsAsset);
            }
            sb.AppendLine($"[2. QUALITY] Enforced globalTextureMipmapLimit=0, ForceEnable Aniso, 4x AA across all {tierNames.Length} tiers.");

            // 3. Enforce crisp URP Assets (renderScale = 1.0, MSAA = 4x) & remove blur post-processing overrides
            foreach (string g in AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset", new[] { "Assets" }))
            {
                var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(g));
                if (urp == null) continue;
                urp.renderScale = 1.0f;
                urp.msaaSampleCount = 4;
                EditorUtility.SetDirty(urp);
            }

            // Disable blurring overrides (DepthOfField, MotionBlur, ChromaticAberration, FilmGrain, LensDistortion) in VolumeProfiles
            int disabledBlurOverrides = 0;
            foreach (string g in AssetDatabase.FindAssets("t:VolumeProfile", new[] { "Assets" }))
            {
                string vpPath = AssetDatabase.GUIDToAssetPath(g);
                var vp = AssetDatabase.LoadAssetAtPath<VolumeProfile>(vpPath);
                if (vp == null) continue;
                bool vpDirty = false;
                foreach (var comp in vp.components)
                {
                    if (comp == null) continue;
                    if (comp is DepthOfField || comp is MotionBlur || comp is ChromaticAberration || comp is FilmGrain || comp is LensDistortion)
                    {
                        if (comp.active)
                        {
                            comp.active = false;
                            vpDirty = true;
                            disabledBlurOverrides++;
                        }
                    }
                    else if (comp is Bloom bloom && bloom.active)
                    {
                        // Keep subtle crisp glow without washing out wall/prop sharpness
                        if (bloom.intensity.value > 0.35f)
                        {
                            bloom.intensity.Override(0.25f);
                            bloom.scatter.Override(0.45f);
                            vpDirty = true;
                        }
                    }
                }
                if (vpDirty) EditorUtility.SetDirty(vp);
            }

            // 4. Inspect & clean Main Camera (zero downsampled RenderTexture, crisp MSAA + SMAA)
            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                mainCam.targetTexture = null;
                mainCam.allowMSAA = true;
                mainCam.allowDynamicResolution = false;
                var uacd = mainCam.GetComponent<UniversalAdditionalCameraData>();
                if (uacd == null) uacd = mainCam.gameObject.AddComponent<UniversalAdditionalCameraData>();
                uacd.renderPostProcessing = true;
                uacd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                uacd.antialiasingQuality = AntialiasingQuality.High;
                EditorUtility.SetDirty(mainCam);
                EditorUtility.SetDirty(uacd);
            }

            // Update CCTVMonitor serialized renderWidth/renderHeight on scene instance
            var cctv = Object.FindAnyObjectByType<RopuchNightShift.CCTVMonitor>();
            if (cctv != null)
            {
                var cso = new SerializedObject(cctv);
                cso.FindProperty("renderWidth").intValue = 1024;
                cso.FindProperty("renderHeight").intValue = 768;
                cso.ApplyModifiedPropertiesWithoutUndo();
            }

            sb.AppendLine($"[3. CAMERA & POST-PROC] Main Camera targetTexture=null, allowDynRes=False, MSAA 4x + SMAA High, disabled {disabledBlurOverrides} blur/grain Volume overrides.");

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            Debug.Log("[RopuchSharpnessFixTool]\n" + sb.ToString());
            return sb.ToString();
        }
    }
}
