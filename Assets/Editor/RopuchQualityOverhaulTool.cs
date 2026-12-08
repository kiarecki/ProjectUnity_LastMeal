using System.Collections.Generic;
using System.IO;
using System.Linq;
using RopuchNightShift;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace RopuchNightShift.EditorTools
{
    /// <summary>
    /// Strict visual quality & real-asset overhaul tool for RopuchNightShift.unity:
    /// 1. Enforces globalTextureMipmapLimit=0 across all quality levels, MSAA 4x, full-res TextureImporters (>=2048), removes low-res procedural textures.
    /// 2. Restores clean URP/Lit materials on RetroStyleGames & Forst (using real 22MB Bark Array & original textures where available).
    /// 3. Integrates Assets/Alexproxy Drink Cooler Fridge as the real interactive Soda Cooler.
    /// 4. Integrates Assets/Pandazole_Ultimate_Pack Prop_Frier, Prop_Griller, KitchenTable, Food_French Fries, Food_HotDog, Food_Susage, Food_Oil, Food_Meet (and Player hold visuals).
    /// 5. Deletes all capsule/primitive customer prefabs and wires CustomerSpawner strictly to Assets/npc_casual_set_00.
    /// 6. Deletes duplicate Mutant1 & shadow capsules; keeps exactly ONE MutantMonster, strictly SetActive(false) at 0% threat.
    /// 7. Preserves InteractiveDoor components and rebakes NavMesh cleanly.
    /// </summary>
    public static class RopuchQualityOverhaulTool
    {
        private const string TargetScenePath = "Assets/Scenes/RopuchNightShift.unity";

        [MenuItem("Ropuch/3. Run Critical Quality Overhaul & Real Asset Integration")]
        public static void RunFullOverhaul()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != TargetScenePath && File.Exists(TargetScenePath))
            {
                scene = EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);
            }

            // 1. Global texture quality & URP sharpness
            EnforceMaxTextureQuality();

            // 2. Remove low-res procedural textures and restore clean crisp RetroStyleGames & Forst materials
            CleanupLowResProceduralTexturesAndRestoreMaterials();

            // 3. Convert & integrate Assets/Alexproxy Cold Drinks Fridge
            ConvertAlexproxyMaterials();
            ReplaceSodaCoolerWithAlexproxyFridge();

            // 4. Convert & integrate Assets/Pandazole_Ultimate_Pack Kitchen Equipment & Food Props
            ConvertPandazoleMaterials();
            ReplaceKitchenStationsWithPandazoleAssets();
            WirePlayerHandPrefabs();

            // 5. Delete ALL capsule/primitive customer prefabs and switch CustomerSpawner strictly to npc_casual_set_00
            DeleteCapsuleCustomersAndWireRealNpcs();

            // 6. Delete duplicate Mutant1 + shadow capsules, enforce single MutantMonster inactive at 0% threat
            FixSingleMonsterAndHideAtZeroThreat();

            // 7. Rebake NavMesh around newly placed fridge & kitchen appliances
            RebakeNavMesh();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, TargetScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[RopuchQualityOverhaulTool] Critical quality overhaul & real asset integration COMPLETE!");
        }

        // =========================================================================
        // 1. GLOBAL TEXTURE QUALITY & SHARPNESS
        // =========================================================================

        private static void EnforceMaxTextureQuality()
        {
            // Enforce globalTextureMipmapLimit = 0 and ForceEnable anisotropic filtering across ALL Quality Levels
            int originalLevel = QualitySettings.GetQualityLevel();
            string[] names = QualitySettings.names;
            for (int i = 0; i < names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.globalTextureMipmapLimit = 0;
                QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
                QualitySettings.lodBias = Mathf.Max(QualitySettings.lodBias, 1.5f);
            }
            QualitySettings.SetQualityLevel(originalLevel, true);

            // Ensure URP Asset has renderScale = 1.0 and MSAA 4x for crisp rendering
            string[] urpGuids = AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset", new[] { "Assets/Settings" });
            foreach (string g in urpGuids)
            {
                var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(g));
                if (urp == null) continue;
                urp.renderScale = 1.0f;
                urp.msaaSampleCount = 4;
                EditorUtility.SetDirty(urp);
            }

            // Ensure Main Camera has no downsampled targetTexture
            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                mainCam.targetTexture = null;
                mainCam.allowMSAA = true;
            }

            // Upgrade TextureImporter maxTextureSize >= 2048 & anisoLevel=8 on all real textures
            string[] folders = { "Assets/Alexproxy", "Assets/Pandazole_Ultimate_Pack", "Assets/Mutant1", "Assets/RetroStyleGames", "Assets/Forst", "Assets/npc_casual_set_00" };
            int upgraded = 0;
            foreach (string folder in folders)
            {
                if (!AssetDatabase.IsValidFolder(folder)) continue;
                foreach (string g in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(g);
                    var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (imp == null) continue;
                    bool dirty = false;
                    if (imp.maxTextureSize < 2048) { imp.maxTextureSize = 2048; dirty = true; }
                    if (imp.anisoLevel < 8) { imp.anisoLevel = 8; dirty = true; }
                    if (imp.filterMode == FilterMode.Point) { imp.filterMode = FilterMode.Bilinear; dirty = true; }
                    if (imp.textureCompression != TextureImporterCompression.CompressedHQ && imp.textureCompression != TextureImporterCompression.Uncompressed)
                    {
                        imp.textureCompression = TextureImporterCompression.CompressedHQ;
                        dirty = true;
                    }
                    if (dirty)
                    {
                        imp.SaveAndReimport();
                        upgraded++;
                    }
                }
            }
            Debug.Log($"[RopuchQualityOverhaulTool] QualitySettings globalTextureMipmapLimit=0 across {names.Length} levels, upgraded {upgraded} textures to >=2048 HQ.");
        }

        // =========================================================================
        // 2. REMOVE LOW-RES PROCEDURAL OVERRIDES & RESTORE CLEAN MATERIALS
        // =========================================================================

        private static void CleanupLowResProceduralTexturesAndRestoreMaterials()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) return;

            // Remove low-res 256/512 procedural textures directory
            if (AssetDatabase.IsValidFolder("Assets/Textures/Repaired"))
            {
                AssetDatabase.DeleteAsset("Assets/Textures/Repaired");
            }

            // Restore RetroStyleGames materials -> URP/Lit using original textures if readable, else clean crisp architectural PBR (zero blurry noise!)
            RestoreRetroStyleGamesMaterials(urpLit);

            // Restore Forst materials -> real 22MB Bark Array + original textures if readable (or crisp 2K pine needle cutout fallback if LFS stub)
            RestoreForstMaterials(urpLit);
        }

        [MenuItem("Ropuch/4. Restore Original Asset Store Textures (After Re-Import)")]
        public static void RestoreOriginalTexturesAfterReimport()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) return;
            RestoreRetroStyleGamesMaterials(urpLit);
            RestoreForstMaterials(urpLit);
            RestoreNpcOriginalTextures(urpLit);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[RopuchQualityOverhaulTool] Remapped all available original Asset Store textures!");
        }

        private static void RestoreRetroStyleGamesMaterials(Shader urpLit)
        {
            string[] guids = AssetDatabase.FindAssets("t:Material", new[] { "Assets/RetroStyleGames" });
            int realTexMapped = 0;
            foreach (string g in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                if (path.EndsWith(".shadergraph")) continue;
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) continue;
                if (mat.shader != null && mat.shader.name.StartsWith("Skybox/")) continue;

                mat.shader = urpLit;
                ResetUrpOpaque(mat);

                // Look up original RetroStyleGames textures by naming convention (M_RSG_<Name> -> T_RSG_<Name>_BC / _N / _MAS)
                string suffix = mat.name.StartsWith("M_RSG_") ? mat.name.Substring(6) : mat.name;
                Texture2D origBC = FindRealTextureByPrefix("Assets/RetroStyleGames", $"T_RSG_{suffix}_BC");
                Texture2D origN = FindRealTextureByPrefix("Assets/RetroStyleGames", $"T_RSG_{suffix}_N");
                Texture2D origMAS = FindRealTextureByPrefix("Assets/RetroStyleGames", $"T_RSG_{suffix}_MAS");

                string n = mat.name.ToLowerInvariant();
                if (origBC != null)
                {
                    mat.SetTexture("_BaseMap", origBC);
                    mat.SetColor("_BaseColor", Color.white);
                    mat.SetTextureScale("_BaseMap", Vector2.one);
                    if (origN != null)
                    {
                        mat.SetTexture("_BumpMap", origN);
                        mat.SetFloat("_BumpScale", 1f);
                        mat.EnableKeyword("_NORMALMAP");
                    }
                    if (origMAS != null)
                    {
                        mat.SetTexture("_MetallicGlossMap", origMAS);
                        mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                    }
                    realTexMapped++;
                }
                else
                {
                    // Original PNG is still a 132-byte Git LFS stub: use clean, crisp un-blurred PBR colors (zero blurry procedural noise!)
                    mat.SetTexture("_BaseMap", null);
                    mat.SetTexture("_BumpMap", null);
                    mat.DisableKeyword("_NORMALMAP");

                    if (n.Contains("wall_straight") || n.Contains("wall_column"))
                        SetCleanPbr(mat, new Color(0.68f, 0.70f, 0.66f), 0.04f, 0.22f);
                    else if (n.Contains("wall_door") || n.Contains("wall_window"))
                        SetCleanPbr(mat, new Color(0.56f, 0.60f, 0.58f), 0.12f, 0.30f);
                    else if (n.Contains("wall_top") || n.Contains("wall_gates"))
                        SetCleanPbr(mat, new Color(0.18f, 0.36f, 0.22f), 0.15f, 0.34f);
                    else if (n.Contains("concretetiles"))
                        SetCleanPbr(mat, new Color(0.46f, 0.48f, 0.47f), 0.05f, 0.42f);
                    else if (n.Contains("ruberoid"))
                        SetCleanPbr(mat, new Color(0.16f, 0.17f, 0.18f), 0.02f, 0.18f);
                    else if (n.Contains("pavement"))
                        SetCleanPbr(mat, new Color(0.32f, 0.33f, 0.34f), 0.02f, 0.24f);
                    else if (n.Contains("shelf"))
                        SetCleanPbr(mat, new Color(0.42f, 0.45f, 0.48f), 0.55f, 0.48f);
                    else if (n.Contains("shopcounter"))
                        SetCleanPbr(mat, new Color(0.16f, 0.28f, 0.20f), 0.10f, 0.46f);
                    else if (n.Contains("cashregister"))
                        SetCleanPbr(mat, new Color(0.18f, 0.20f, 0.22f), 0.35f, 0.58f);
                    else if (n.Contains("icefreezer"))
                        SetCleanPbr(mat, new Color(0.76f, 0.84f, 0.88f), 0.25f, 0.65f);
                    else if (n.Contains("sodacan"))
                        SetCleanPbr(mat, new Color(0.12f, 0.58f, 0.26f), 0.72f, 0.78f);
                    else if (n.Contains("foodcan"))
                        SetCleanPbr(mat, new Color(0.78f, 0.32f, 0.20f), 0.35f, 0.48f);
                    else if (n.Contains("waterbottle"))
                    {
                        SetCleanPbr(mat, new Color(0.68f, 0.88f, 0.98f, 0.48f), 0.05f, 0.92f);
                        SetUrpTransparent(mat);
                    }
                    else if (n.Contains("lamp_glow"))
                    {
                        SetCleanPbr(mat, new Color(0.95f, 1f, 0.92f), 0f, 0.5f);
                        mat.EnableKeyword("_EMISSION");
                        mat.SetColor("_EmissionColor", new Color(1.6f, 1.9f, 1.65f));
                    }
                    else if (n.Contains("lamp_body"))
                        SetCleanPbr(mat, new Color(0.22f, 0.24f, 0.26f), 0.65f, 0.48f);
                    else if (n.Contains("neon"))
                    {
                        SetCleanPbr(mat, new Color(0.2f, 0.95f, 0.4f), 0f, 0.5f);
                        mat.EnableKeyword("_EMISSION");
                        mat.SetColor("_EmissionColor", new Color(0.35f, 1.85f, 0.55f));
                    }
                    else if (n.Contains("ground"))
                        SetCleanPbr(mat, new Color(0.10f, 0.11f, 0.09f), 0f, 0.14f);
                    else
                        SetCleanPbr(mat, new Color(0.55f, 0.57f, 0.55f), 0.05f, 0.25f);
                }

                EditorUtility.SetDirty(mat);
            }
            Debug.Log($"[RopuchQualityOverhaulTool] RetroStyleGames materials updated (real original textures mapped: {realTexMapped}).");
        }

        private static void RestoreForstMaterials(Shader urpLit)
        {
            // 1. Restore M Conifer Bark Array URP.mat to its ORIGINAL real 5.5MB & 22.3MB Texture2DArray assets!
            Material barkArrayMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Forst/Conifers [BOTD]/Render Pipeline Support/URP/Sources/Materials/M Conifer Bark Array URP.mat");
            Shader ctiBarkArrayShader = Shader.Find("CTI/URP/CTI URP SG Bark Array");
            Texture2DArray barkAlbedoArr = AssetDatabase.LoadAssetAtPath<Texture2DArray>("Assets/Forst/Conifers [BOTD]/Sources/Textures/BODT Conifer Bark Array [Albedo] [Smoothness].asset");
            Texture2DArray barkBumpArr = AssetDatabase.LoadAssetAtPath<Texture2DArray>("Assets/Forst/Conifers [BOTD]/Sources/Textures/BODT Conifer Bark Array [Normal] [AO] [Specular].asset");
            if (barkArrayMat != null && ctiBarkArrayShader != null && barkAlbedoArr != null)
            {
                barkArrayMat.shader = ctiBarkArrayShader;
                barkArrayMat.SetTexture("_BaseMapArray", barkAlbedoArr);
                if (barkBumpArr != null) barkArrayMat.SetTexture("_BumpOcclusionMapArray", barkBumpArr);
                EditorUtility.SetDirty(barkArrayMat);
                Debug.Log("[RopuchQualityOverhaulTool] Restored M Conifer Bark Array URP with original 22MB Texture2DArray assets!");
            }

            // 2. Restore M Conifer Bark Simple URP.mat (check for real original Trunk texture; else clean dark rough bark PBR)
            Material barkSimpleMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Forst/Conifers [BOTD]/Render Pipeline Support/URP/Sources/Materials/M Conifer Bark Simple URP.mat");
            if (barkSimpleMat != null)
            {
                Texture2D origTrunk = FindRealTextureByPrefix("Assets/Forst", "BODT Conifer Trunk [Albedo]");
                barkSimpleMat.shader = urpLit;
                ResetUrpOpaque(barkSimpleMat);
                if (origTrunk != null)
                {
                    barkSimpleMat.SetTexture("_BaseMap", origTrunk);
                    barkSimpleMat.SetColor("_BaseColor", Color.white);
                }
                else
                {
                    barkSimpleMat.SetTexture("_BaseMap", null);
                    barkSimpleMat.SetTexture("_BumpMap", null);
                    barkSimpleMat.DisableKeyword("_NORMALMAP");
                    SetCleanPbr(barkSimpleMat, new Color(0.20f, 0.14f, 0.10f), 0f, 0.12f);
                }
                EditorUtility.SetDirty(barkSimpleMat);
            }

            // 3. Restore M Conifer Leaves URP.mat: use original Branches Albedo+Alpha .tif if readable, else crisp 2048x2048 alpha cutout needles
            Material leavesMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Forst/Conifers [BOTD]/Render Pipeline Support/URP/Sources/Materials/M Conifer Leaves URP.mat");
            if (leavesMat != null)
            {
                Texture2D origLeaves = FindRealTextureByPrefix("Assets/Forst", "BODT Conifer  Branches [Albedo]")
                                    ?? FindRealTextureByPrefix("Assets/Forst", "BODT Conifer Branches");
                leavesMat.shader = urpLit;
                ResetUrpOpaque(leavesMat);

                Texture2D leafTex = origLeaves != null ? origLeaves : EnsureCrisp2KConiferLeavesCutout();
                leavesMat.SetTexture("_BaseMap", leafTex);
                leavesMat.SetTexture("_BumpMap", null);
                leavesMat.DisableKeyword("_NORMALMAP");
                leavesMat.SetColor("_BaseColor", origLeaves != null ? Color.white : new Color(0.55f, 0.70f, 0.52f));
                leavesMat.SetFloat("_Metallic", 0f);
                leavesMat.SetFloat("_Smoothness", 0.16f);
                leavesMat.SetFloat("_AlphaClip", 1f);
                leavesMat.SetFloat("_Cutoff", 0.42f);
                leavesMat.EnableKeyword("_ALPHATEST_ON");
                leavesMat.SetFloat("_Cull", 0f); // Double-sided pine boughs
                leavesMat.renderQueue = (int)RenderQueue.AlphaTest;
                leavesMat.SetOverrideTag("RenderType", "TransparentCutout");
                EditorUtility.SetDirty(leavesMat);
            }
        }

        private static Texture2D EnsureCrisp2KConiferLeavesCutout()
        {
            Directory.CreateDirectory("Assets/Textures");
            const string path = "Assets/Textures/T_Forst_ConiferNeedles_2K.png";
            Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null && existing.width >= 2048) return existing;

            const int size = 2048;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color32[] px = new Color32[size * size];
            Color32 clear = new Color32(22, 42, 22, 0);
            for (int i = 0; i < px.Length; i++) px[i] = clear;

            int grid = 4;
            int cell = size / grid;
            System.Random rng = new System.Random(777);
            for (int gy = 0; gy < grid; gy++)
            {
                for (int gx = 0; gx < grid; gx++)
                {
                    int cx = gx * cell + cell / 2;
                    int cy = gy * cell + cell / 2;
                    DrawCrisp2KPineSpray(px, size, cx, cy, cell * 0.48f, rng);
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);

            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null)
            {
                imp.maxTextureSize = 2048;
                imp.alphaIsTransparency = true;
                imp.mipmapEnabled = true;
                imp.mipMapsPreserveCoverage = true;
                imp.alphaTestReferenceValue = 0.42f;
                imp.anisoLevel = 8;
                imp.textureCompression = TextureImporterCompression.CompressedHQ;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static void DrawCrisp2KPineSpray(Color32[] px, int size, int cx, int cy, float radius, System.Random rng)
        {
            int twigs = 9;
            Color32 barkCol = new Color32(52, 36, 24, 255);
            for (int t = 0; t < twigs; t++)
            {
                float angle = (t / (float)twigs) * Mathf.PI * 2f + (float)(rng.NextDouble() * 0.35);
                float len = radius * (0.70f + (float)rng.NextDouble() * 0.35f);
                float dx = Mathf.Cos(angle);
                float dy = Mathf.Sin(angle);
                float pxDir = -dy;
                float pyDir = dx;

                int steps = Mathf.CeilToInt(len);
                for (int s = 0; s < steps; s += 2)
                {
                    float frac = s / (float)Mathf.Max(1, steps);
                    float bx = cx + dx * s;
                    float by = cy + dy * s;
                    Plot32(px, size, bx, by, barkCol, 3);

                    if (s % 4 == 0)
                    {
                        float needleLen = (1f - frac * 0.5f) * radius * 0.34f;
                        for (int side = -1; side <= 1; side += 2)
                        {
                            float nx = dx * 0.55f + pxDir * (side * 0.85f);
                            float ny = dy * 0.55f + pyDir * (side * 0.85f);
                            float inv = 1f / Mathf.Sqrt(nx * nx + ny * ny);
                            nx *= inv; ny *= inv;
                            byte gVal = (byte)Mathf.Clamp(52 + rng.Next(0, 42), 0, 255);
                            byte rVal = (byte)(gVal * 0.46f);
                            byte bVal = (byte)(gVal * 0.44f);
                            Color32 nCol = new Color32(rVal, gVal, bVal, 255);
                            for (float d = 2f; d < needleLen; d += 1.5f)
                            {
                                Plot32(px, size, bx + nx * d, by + ny * d, nCol, 2);
                            }
                        }
                    }
                }
            }
        }

        private static void Plot32(Color32[] px, int size, float fx, float fy, Color32 col, int r)
        {
            int ix = Mathf.RoundToInt(fx);
            int iy = Mathf.RoundToInt(fy);
            for (int dy = -r; dy <= r; dy++)
            {
                int py = (iy + dy + size) % size;
                int row = py * size;
                for (int dx = -r; dx <= r; dx++)
                {
                    px[row + ((ix + dx + size) % size)] = col;
                }
            }
        }

        private static Texture2D FindRealTextureByPrefix(string folder, string prefix)
        {
            foreach (string g in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                string fn = Path.GetFileNameWithoutExtension(p);
                if (fn.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase))
                {
                    Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
                    if (tex != null && tex.width >= 64) return tex;
                }
            }
            return null;
        }

        // =========================================================================
        // 3. ALEXPROXY COLD DRINKS FRIDGE INTEGRATION
        // =========================================================================

        private static void ConvertAlexproxyMaterials()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) return;

            Texture2D baseCol = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Alexproxy/Drink Cooler Fridge 1/Texture/nevera mediana Base Color copia.png");
            Texture2D metalTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Alexproxy/Drink Cooler Fridge 1/Texture/nevera mediana metal.png");

            Material mainMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Alexproxy/Drink Cooler Fridge 1/Materials/Main.mat");
            if (mainMat != null)
            {
                mainMat.shader = urpLit;
                ResetUrpOpaque(mainMat);
                mainMat.SetTexture("_BaseMap", baseCol);
                mainMat.SetColor("_BaseColor", Color.white);
                if (metalTex != null)
                {
                    mainMat.SetTexture("_MetallicGlossMap", metalTex);
                    mainMat.EnableKeyword("_METALLICSPECGLOSSMAP");
                }
                mainMat.SetFloat("_Metallic", 0.35f);
                mainMat.SetFloat("_Smoothness", 0.68f);
                EditorUtility.SetDirty(mainMat);
            }

            Material metalMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Alexproxy/Drink Cooler Fridge 1/Materials/Metal.mat");
            if (metalMat != null)
            {
                metalMat.shader = urpLit;
                ResetUrpOpaque(metalMat);
                SetCleanPbr(metalMat, new Color(0.80f, 0.83f, 0.86f), 0.85f, 0.78f);
                EditorUtility.SetDirty(metalMat);
            }

            Material glassMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Alexproxy/Drink Cooler Fridge 1/Materials/glass.006.mat");
            if (glassMat != null)
            {
                glassMat.shader = urpLit;
                SetUrpTransparent(glassMat);
                glassMat.SetTexture("_BaseMap", null);
                glassMat.SetColor("_BaseColor", new Color(0.76f, 0.91f, 0.98f, 0.22f));
                glassMat.SetFloat("_Metallic", 0.08f);
                glassMat.SetFloat("_Smoothness", 0.95f);
                EditorUtility.SetDirty(glassMat);
            }

            Debug.Log("[RopuchQualityOverhaulTool] Converted Alexproxy Drink Cooler Fridge materials (Main, Metal, glass.006) to full-res URP/Lit.");
        }

        private static void ReplaceSodaCoolerWithAlexproxyFridge()
        {
            GameObject fridgePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Alexproxy/Drink Cooler Fridge 1/Prefab/Cooler Fridge.prefab");
            if (fridgePrefab == null)
            {
                Debug.LogError("[RopuchQualityOverhaulTool] Cooler Fridge.prefab not found in Assets/Alexproxy!");
                return;
            }

            GameObject oldCooler = GameObject.Find("Pickup_SodaCooler");
            Transform parent = oldCooler != null ? oldCooler.transform.parent : GameObject.Find("--- STORE STATIONS & CHORES ---")?.transform;
            if (oldCooler != null) Object.DestroyImmediate(oldCooler);

            GameObject fridge = (GameObject)PrefabUtility.InstantiatePrefab(fridgePrefab);
            fridge.name = "Pickup_SodaCooler";
            if (parent != null) fridge.transform.SetParent(parent, false);
            // Position neatly beside the front-south wall pillar near the counter (clear of window & walkway)
            fridge.transform.position = new Vector3(1.18f, 0.0f, 12.72f);
            fridge.transform.rotation = Quaternion.Euler(0f, 0f, 0f); // Glass door faces +Z into store interior
            fridge.transform.localScale = Vector3.one * 0.92f;

            // Add solid BoxCollider matching full fridge body for collision + [E] interaction
            BoxCollider col = fridge.GetComponent<BoxCollider>();
            if (col == null) col = fridge.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 1.18f, -0.04f);
            col.size = new Vector3(0.92f, 2.36f, 0.84f);

            // Wire ItemPickupStation -> CarriedItemType.Soda ("Zimny napój")
            ItemPickupStation ips = fridge.GetComponent<ItemPickupStation>();
            if (ips == null) ips = fridge.AddComponent<ItemPickupStation>();
            var so = new SerializedObject(ips);
            so.FindProperty("itemToGive").enumValueIndex = (int)CarriedItemType.Soda;
            so.FindProperty("actionVerb").stringValue = "Weź z lodówki";
            so.FindProperty("isTaintedFreezer").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();

            // Stock interior chrome shelves with soda cans & water bottles visible through glass door!
            GameObject sodaCan = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/RetroStyleGames/GasStation/Prefabs/P_RSG_SodaCan.prefab");
            GameObject waterBottle = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/RetroStyleGames/GasStation/Prefabs/P_RSG_WaterBottle.prefab");
            float[] shelfYs = { 0.62f, 1.10f, 1.56f };
            for (int row = 0; row < shelfYs.Length; row++)
            {
                GameObject itemPrefab = (row == 2 && waterBottle != null) ? waterBottle : sodaCan;
                if (itemPrefab == null) continue;
                for (float x = -0.26f; x <= 0.27f; x += 0.13f)
                {
                    for (float z = -0.14f; z <= 0.14f; z += 0.14f)
                    {
                        GameObject item = (GameObject)PrefabUtility.InstantiatePrefab(itemPrefab);
                        item.transform.SetParent(fridge.transform, false);
                        item.transform.localPosition = new Vector3(x, shelfYs[row], z);
                        foreach (var c in item.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                        foreach (var rb in item.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(rb);
                    }
                }
            }

            // Crisp cool-white interior fridge light so drinks gleam through the glass door
            GameObject lightGo = new GameObject("FridgeInteriorLight");
            lightGo.transform.SetParent(fridge.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 1.95f, 0.08f);
            Light fl = lightGo.AddComponent<Light>();
            fl.type = LightType.Point;
            fl.color = new Color(0.76f, 0.93f, 1.0f);
            fl.intensity = 1.6f;
            fl.range = 2.6f;

            Debug.Log("[RopuchQualityOverhaulTool] Replaced placeholder soda cube with real Alexproxy Cooler Fridge!");
        }

        // =========================================================================
        // 4. PANDAZOLE KITCHEN EQUIPMENT & FOOD PROPS INTEGRATION
        // =========================================================================

        private static void ConvertPandazoleMaterials()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) return;

            int count = 0;
            foreach (string g in AssetDatabase.FindAssets("t:Material", new[] { "Assets/Pandazole_Ultimate_Pack" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) continue;

                Texture mainTex = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
                Texture baseTex = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : null;
                Texture pick = baseTex != null ? baseTex : mainTex;
                if (pick == null)
                {
                    pick = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Pandazole_Ultimate_Pack/Pandazole Kitchen Food/Textures/PandaMat.png");
                }

                mat.shader = urpLit;
                ResetUrpOpaque(mat);
                mat.SetTexture("_BaseMap", pick);
                mat.SetColor("_BaseColor", Color.white);
                mat.SetFloat("_Metallic", 0.12f);
                mat.SetFloat("_Smoothness", 0.36f);
                EditorUtility.SetDirty(mat);
                count++;
            }
            Debug.Log($"[RopuchQualityOverhaulTool] Converted {count} Pandazole_Ultimate_Pack materials to full-res URP/Lit.");
        }

        private static void ReplaceKitchenStationsWithPandazoleAssets()
        {
            Transform stationsRoot = GameObject.Find("--- STORE STATIONS & CHORES ---")?.transform;
            if (stationsRoot == null) return;

            TMP_FontAsset polishFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/Ropuch_Arial_Polish_SDF.asset");

            GameObject frierPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Pandazole_Ultimate_Pack/Pandazole Kitchen Food/Prefabs/Prop_Frier.prefab");
            GameObject grillerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Pandazole_Ultimate_Pack/Pandazole Kitchen Food/Prefabs/Prop_Griller.prefab");
            GameObject tablePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Pandazole_Ultimate_Pack/Pandazole Kitchen Food/Prefabs/Prop_KitchenTable_02.prefab");
            GameObject trayPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Pandazole_Ultimate_Pack/Pandazole Kitchen Food/Prefabs/Prop_Tray.prefab");
            GameObject friesPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Pandazole_Ultimate_Pack/Pandazole Kitchen Food/Prefabs/Food_French Fries.prefab");
            GameObject potatoPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Pandazole_Ultimate_Pack/Pandazole Kitchen Food/Prefabs/Food_Potato.prefab");
            GameObject hotDogPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Pandazole_Ultimate_Pack/Pandazole Kitchen Food/Prefabs/Food_HotDog Sandwich.001.prefab");
            GameObject sausagePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Pandazole_Ultimate_Pack/Pandazole Kitchen Food/Prefabs/Food_Susage.prefab");
            GameObject breadPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Pandazole_Ultimate_Pack/Pandazole Kitchen Food/Prefabs/Food_Bread.prefab");
            GameObject oilPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Pandazole_Ultimate_Pack/Pandazole Kitchen Food/Prefabs/Food_Oil.prefab");
            GameObject spatulaPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Pandazole_Ultimate_Pack/Pandazole Kitchen Food/Prefabs/Prop_BurgerSpatula.prefab");
            GameObject meetPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Pandazole_Ultimate_Pack/Pandazole Kitchen Food/Prefabs/Food_Meet.prefab");

            // 1. Replace Station_DeepFryer with real Pandazole Prop_Frier + Food_Oil + Food_French Fries
            ReplaceCookingStation(stationsRoot, "Station_DeepFryer", frierPrefab,
                new Vector3(7.28f, 0.0f, 13.45f), -90f, CookingStation.ApplianceType.Fryer, polishFont, root =>
                {
                    PlaceDecorProp(root, oilPrefab, new Vector3(-0.20f, 1.02f, -0.22f), Vector3.zero, 0.9f);
                    PlaceDecorProp(root, friesPrefab, new Vector3(0.16f, 1.02f, 0.16f), new Vector3(0f, 35f, 0f), 1.0f);
                });

            // 2. Replace Station_RollerGrill with real Pandazole Prop_Griller + Food_Susage + Food_HotDog + Spatula
            ReplaceCookingStation(stationsRoot, "Station_RollerGrill", grillerPrefab,
                new Vector3(7.28f, 0.0f, 14.48f), -90f, CookingStation.ApplianceType.RollerGrill, polishFont, root =>
                {
                    PlaceDecorProp(root, sausagePrefab, new Vector3(-0.22f, 1.04f, 0.05f), new Vector3(0f, 12f, 0f), 1.05f);
                    PlaceDecorProp(root, sausagePrefab, new Vector3(-0.10f, 1.04f, -0.05f), new Vector3(0f, -8f, 0f), 1.05f);
                    PlaceDecorProp(root, hotDogPrefab, new Vector3(0.28f, 1.04f, 0.04f), new Vector3(0f, 20f, 0f), 1.0f);
                    PlaceDecorProp(root, spatulaPrefab, new Vector3(0.45f, 1.03f, -0.14f), new Vector3(0f, 65f, 0f), 1.0f);
                });

            // 3. Replace Pickup_RawFries & Pickup_RawHotDog cubes with a real Pandazole Kitchen Prep Table + Trays of Fries/Potatoes & Sausages/Buns!
            GameObject oldPrepTable = GameObject.Find("Kitchen_PrepTable");
            if (oldPrepTable != null) Object.DestroyImmediate(oldPrepTable);
            if (tablePrefab != null)
            {
                GameObject table = (GameObject)PrefabUtility.InstantiatePrefab(tablePrefab);
                table.name = "Kitchen_PrepTable";
                table.transform.SetParent(stationsRoot, false);
                table.transform.position = new Vector3(6.82f, 0.0f, 12.64f);
                table.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
                BoxCollider tcol = table.GetComponent<BoxCollider>();
                if (tcol == null) tcol = table.AddComponent<BoxCollider>();
                tcol.center = new Vector3(0f, 0.52f, 0f);
                tcol.size = new Vector3(1.42f, 1.04f, 0.76f);
                PlaceDecorProp(table.transform, oilPrefab, new Vector3(0.58f, 1.03f, -0.18f), new Vector3(0f, 25f, 0f), 1.0f);
            }

            // Raw Fries pickup tray on prep table
            ReplacePickupWithPropGroup(stationsRoot, "Pickup_RawFries", new Vector3(7.12f, 1.03f, 12.66f),
                CarriedItemType.RawFries, "Weź", new Vector3(0.46f, 0.34f, 0.42f), root =>
                {
                    PlaceDecorProp(root, trayPrefab, Vector3.zero, Vector3.zero, 1.1f);
                    PlaceDecorProp(root, potatoPrefab, new Vector3(-0.08f, 0.02f, 0.02f), new Vector3(0f, 20f, 0f), 0.7f);
                    PlaceDecorProp(root, friesPrefab, new Vector3(0.08f, 0.02f, -0.02f), new Vector3(0f, -15f, 0f), 0.95f);
                });

            // Raw Hot-Dog & Buns pickup tray on prep table
            ReplacePickupWithPropGroup(stationsRoot, "Pickup_RawHotDog", new Vector3(6.50f, 1.03f, 12.66f),
                CarriedItemType.RawHotDog, "Weź", new Vector3(0.46f, 0.34f, 0.42f), root =>
                {
                    PlaceDecorProp(root, trayPrefab, Vector3.zero, Vector3.zero, 1.1f);
                    PlaceDecorProp(root, breadPrefab, new Vector3(-0.08f, 0.02f, 0.02f), new Vector3(0f, 15f, 0f), 0.9f);
                    PlaceDecorProp(root, sausagePrefab, new Vector3(0.08f, 0.02f, 0.04f), new Vector3(0f, 80f, 0f), 0.95f);
                    PlaceDecorProp(root, sausagePrefab, new Vector3(0.04f, 0.02f, -0.05f), new Vector3(0f, 72f, 0f), 0.95f);
                });

            // 4. Replace primitive sphere TaintedMeat_Visual inside WalkInFreezer with real Pandazole Food_Meet!
            GameObject freezerRoot = GameObject.Find("WalkInFreezer");
            if (freezerRoot != null && meetPrefab != null)
            {
                Transform oldMeat = freezerRoot.transform.Find("TaintedMeat_Visual");
                if (oldMeat != null) Object.DestroyImmediate(oldMeat.gameObject);

                GameObject meat = (GameObject)PrefabUtility.InstantiatePrefab(meetPrefab);
                meat.name = "TaintedMeat_Visual";
                meat.transform.SetParent(freezerRoot.transform, false);
                meat.transform.localPosition = new Vector3(-0.18f, 0.97f, 0.08f);
                meat.transform.localScale = Vector3.one * 1.45f;
                foreach (var c in meat.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            }

            Debug.Log("[RopuchQualityOverhaulTool] Replaced Fryer, Grill, Raw Pickups, and Tainted Meat with real Pandazole_Ultimate_Pack 3D prefabs!");
        }

        private static void ReplaceCookingStation(Transform parent, string objName, GameObject appliancePrefab,
            Vector3 worldPos, float yaw, CookingStation.ApplianceType type, TMP_FontAsset font, System.Action<Transform> addProps)
        {
            GameObject old = GameObject.Find(objName);
            if (old != null) Object.DestroyImmediate(old);

            GameObject go;
            if (appliancePrefab != null)
            {
                go = (GameObject)PrefabUtility.InstantiatePrefab(appliancePrefab);
            }
            else
            {
                go = new GameObject();
            }
            go.name = objName;
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            // Clean solid BoxCollider for physics + [E] raycast interaction
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            BoxCollider col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.65f, 0f);
            col.size = type == CookingStation.ApplianceType.Fryer
                ? new Vector3(0.62f, 1.32f, 0.78f)
                : new Vector3(1.18f, 1.32f, 0.78f);

            addProps?.Invoke(go.transform);

            // Diegetic compact status text facing front of appliance (+Z in local space -> -X in world space toward player)
            GameObject statusObj = new GameObject("StatusText");
            statusObj.transform.SetParent(go.transform, false);
            statusObj.transform.localPosition = new Vector3(0f, 1.48f, 0.05f);
            statusObj.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            TextMeshPro tmp = statusObj.AddComponent<TextMeshPro>();
            if (font != null) tmp.font = font;
            tmp.fontSize = 1.6f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.rectTransform.sizeDelta = new Vector2(1.2f, 0.35f);

            GameObject lightObj = new GameObject("StatusLight");
            lightObj.transform.SetParent(go.transform, false);
            lightObj.transform.localPosition = new Vector3(0f, 1.25f, 0.32f);
            Light l = lightObj.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = 1.9f;
            l.intensity = 0.75f;

            AudioSource audioSrc = go.AddComponent<AudioSource>();
            audioSrc.spatialBlend = 1f;
            audioSrc.maxDistance = 8f;
            audioSrc.volume = 0.35f;

            CookingStation cs = go.AddComponent<CookingStation>();
            var so = new SerializedObject(cs);
            so.FindProperty("appliance").enumValueIndex = (int)type;
            so.FindProperty("statusLabel").objectReferenceValue = tmp;
            so.FindProperty("statusLight").objectReferenceValue = l;
            so.FindProperty("loopAudio").objectReferenceValue = audioSrc;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ReplacePickupWithPropGroup(Transform parent, string objName, Vector3 worldPos,
            CarriedItemType item, string verb, Vector3 colliderSize, System.Action<Transform> populate)
        {
            GameObject old = GameObject.Find(objName);
            if (old != null) Object.DestroyImmediate(old);

            GameObject root = new GameObject(objName);
            root.transform.SetParent(parent, false);
            root.transform.position = worldPos;

            populate?.Invoke(root.transform);

            BoxCollider col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, colliderSize.y * 0.5f, 0f);
            col.size = colliderSize;

            ItemPickupStation ips = root.AddComponent<ItemPickupStation>();
            var so = new SerializedObject(ips);
            so.FindProperty("itemToGive").enumValueIndex = (int)item;
            so.FindProperty("actionVerb").stringValue = verb;
            so.FindProperty("isTaintedFreezer").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void PlaceDecorProp(Transform parent, GameObject prefab, Vector3 localPos, Vector3 localEuler, float scale)
        {
            if (prefab == null) return;
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            go.transform.localScale = Vector3.one * scale;
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(rb);
        }

        private static void WirePlayerHandPrefabs()
        {
            PlayerInteraction pi = Object.FindAnyObjectByType<PlayerInteraction>();
            if (pi == null) return;
            var so = new SerializedObject(pi);
            so.FindProperty("friesPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Pandazole_Ultimate_Pack/Pandazole Kitchen Food/Prefabs/Food_French Fries.prefab");
            so.FindProperty("hotDogPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Pandazole_Ultimate_Pack/Pandazole Kitchen Food/Prefabs/Food_HotDog Sandwich.001.prefab");
            so.FindProperty("sausagePrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Pandazole_Ultimate_Pack/Pandazole Kitchen Food/Prefabs/Food_Susage.prefab");
            so.FindProperty("sodaCanPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/RetroStyleGames/GasStation/Prefabs/P_RSG_SodaCan.prefab");
            so.FindProperty("taintedMeatPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Pandazole_Ultimate_Pack/Pandazole Kitchen Food/Prefabs/Food_Meet.prefab");
            so.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log("[RopuchQualityOverhaulTool] Wired real 3D Pandazole & RetroStyleGames hand item prefabs to PlayerInteraction.");
        }

        // =========================================================================
        // 5. DELETE ALL CAPSULE/PRIMITIVE CUSTOMERS & WIRE ONLY npc_casual_set_00
        // =========================================================================

        private static void DeleteCapsuleCustomersAndWireRealNpcs()
        {
            // STRICT RULE: Delete all capsule/primitive customer prefabs immediately!
            if (AssetDatabase.IsValidFolder("Assets/Prefabs/Customers"))
            {
                AssetDatabase.DeleteAsset("Assets/Prefabs/Customers");
            }
            foreach (string g in AssetDatabase.FindAssets("M_Cust_", new[] { "Assets/Materials" }))
            {
                AssetDatabase.DeleteAsset(AssetDatabase.GUIDToAssetPath(g));
            }

            // Ensure CustomerAnimator.controller is attached to all 12 real npc_casual_set_00 character prefabs
            RuntimeAnimatorController custCtrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Animations/CustomerAnimator.controller");
            string[] guids = AssetDatabase.FindAssets("npc_csl_00_character_ t:Prefab", new[] { "Assets/npc_casual_set_00/Prefabs" });
            List<GameObject> realNpcs = new List<GameObject>();

            foreach (string g in guids)
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                if (custCtrl != null)
                {
                    GameObject root = PrefabUtility.LoadPrefabContents(p);
                    if (root != null)
                    {
                        Animator a = root.GetComponentInChildren<Animator>();
                        if (a == null) a = root.AddComponent<Animator>();
                        a.runtimeAnimatorController = custCtrl;
                        a.applyRootMotion = false;
                        PrefabUtility.SaveAsPrefabAsset(root, p);
                        PrefabUtility.UnloadPrefabContents(root);
                    }
                }
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                if (prefab != null) realNpcs.Add(prefab);
            }

            // Restore original NPC textures where available
            RestoreNpcOriginalTextures(Shader.Find("Universal Render Pipeline/Lit"));

            // Wire CustomerSpawner strictly to ONLY the 12 npc_casual_set_00 prefabs
            CustomerSpawner spawner = Object.FindAnyObjectByType<CustomerSpawner>();
            if (spawner != null)
            {
                var so = new SerializedObject(spawner);
                SerializedProperty arr = so.FindProperty("npcPrefabs");
                arr.arraySize = realNpcs.Count;
                for (int i = 0; i < realNpcs.Count; i++)
                {
                    arr.GetArrayElementAtIndex(i).objectReferenceValue = realNpcs[i];
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            Debug.Log($"[RopuchQualityOverhaulTool] Deleted all capsule/primitive customer prefabs and wired CustomerSpawner strictly to {realNpcs.Count} Assets/npc_casual_set_00 prefabs.");
        }

        private static void RestoreNpcOriginalTextures(Shader urpLit)
        {
            if (urpLit == null) return;
            foreach (string g in AssetDatabase.FindAssets("t:Material", new[] { "Assets/npc_casual_set_00" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) continue;
                mat.shader = urpLit;

                // Try matching original _c albedo & _n normal textures by material name
                string stem = mat.name.StartsWith("mtl_") ? mat.name.Substring(4) : mat.name;
                Texture2D origC = FindRealTextureByPrefix("Assets/npc_casual_set_00/Textures", stem + "_c");
                Texture2D origN = FindRealTextureByPrefix("Assets/npc_casual_set_00/Textures", stem + "_n");
                if (origC != null)
                {
                    mat.SetTexture("_BaseMap", origC);
                    mat.SetColor("_BaseColor", Color.white);
                    if (origN != null)
                    {
                        mat.SetTexture("_BumpMap", origN);
                        mat.EnableKeyword("_NORMALMAP");
                    }
                }
                else
                {
                    // Clear dead procedural texture reference cleanly (keep crisp solid material color until LFS pack is re-imported)
                    mat.SetTexture("_BaseMap", null);
                    mat.SetTexture("_BumpMap", null);
                    mat.DisableKeyword("_NORMALMAP");
                }
                EditorUtility.SetDirty(mat);
            }
        }

        // =========================================================================
        // 6. SINGLE MUTANT1 INSTANCE & STRICT 0% THREAT HIDING
        // =========================================================================

        private static void FixSingleMonsterAndHideAtZeroThreat()
        {
            // Delete primitive capsule shadows so they never appear as extra monsters
            foreach (string shadowName in new[] { "Forest_ShadowSilhouettes", "Backroom_ShadowEntity" })
            {
                GameObject sh = GameObject.Find(shadowName);
                if (sh != null) Object.DestroyImmediate(sh);
            }

            // Find ALL MonsterEntityAI / MutantMonster objects in scene (active or inactive)
            GameObject monsterRoot = GameObject.Find("--- MONSTER ENTITY (MUTANT1) ---");
            MonsterEntityAI keep = null;
            if (monsterRoot != null)
            {
                keep = monsterRoot.GetComponentInChildren<MonsterEntityAI>(true);
            }

            // Destroy EVERY duplicate MutantMonster / Mutated1 / MonsterEntityAI instance in scene
            var allTransforms = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).ToArray();
            foreach (Transform t in allTransforms)
            {
                if (t == null) continue;
                if (keep != null && (t == keep.transform || t.IsChildOf(keep.transform))) continue;
                string n = t.name.ToLowerInvariant();
                if ((n == "mutantmonster" || n == "mutated1" || t.GetComponent<MonsterEntityAI>() != null) && t != monsterRoot?.transform)
                {
                    Debug.Log($"[RopuchQualityOverhaulTool] Deleted duplicate monster object: {t.name} at {t.position}");
                    Object.DestroyImmediate(t.gameObject);
                }
            }

            if (keep == null)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/MutantMonster.prefab");
                if (prefab != null)
                {
                    if (monsterRoot == null) monsterRoot = new GameObject("--- MONSTER ENTITY (MUTANT1) ---");
                    GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                    inst.name = "MutantMonster";
                    inst.transform.SetParent(monsterRoot.transform, false);
                    keep = inst.GetComponent<MonsterEntityAI>();
                }
            }

            if (keep != null)
            {
                // Place Stage 1 waypoint deep in the Forst treeline across the road (visible on KAM 03 once Threat >= 1%)
                Transform wp1 = GameObject.Find("Mutant_Stage1_Forest")?.transform;
                if (wp1 != null) wp1.position = new Vector3(4.5f, 0f, -1.8f);

                // STRICTLY DEACTIVATE at 0% threat so zero monsters exist/render anywhere at shift start!
                keep.gameObject.SetActive(false);
                EditorUtility.SetDirty(keep.gameObject);
            }

            GameManager gm = Object.FindAnyObjectByType<GameManager>();
            if (gm != null)
            {
                gm.MonsterThreatLevel = 0f;
                var gmSo = new SerializedObject(gm);
                gmSo.FindProperty("monsterEntity").objectReferenceValue = keep;
                gmSo.FindProperty("forestShadowSilhouettes").arraySize = 0;
                gmSo.FindProperty("backroomShadowSilhouette").objectReferenceValue = null;
                gmSo.ApplyModifiedPropertiesWithoutUndo();
            }

            Debug.Log("[RopuchQualityOverhaulTool] Verified strictly ONE MutantMonster in scene, wired to GameManager, and SetActive(false) at 0% threat.");
        }

        // =========================================================================
        // 7. NAVMESH REBAKE & HELPERS
        // =========================================================================

        private static void RebakeNavMesh()
        {
            NavMeshSurface surface = Object.FindAnyObjectByType<NavMeshSurface>();
            if (surface != null)
            {
                surface.BuildNavMesh();
                Debug.Log("[RopuchQualityOverhaulTool] NavMeshSurface rebaked cleanly around Alexproxy fridge & Pandazole kitchen.");
            }
        }

        private static void ResetUrpOpaque(Material mat)
        {
            mat.SetFloat("_Surface", 0f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_AlphaClip", 0f);
            mat.SetFloat("_Cull", 2f);
            mat.SetFloat("_ZWrite", 1f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.One);
            mat.SetFloat("_DstBlend", (float)BlendMode.Zero);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_EMISSION");
            mat.SetOverrideTag("RenderType", "Opaque");
            mat.renderQueue = (int)RenderQueue.Geometry;
        }

        private static void SetUrpTransparent(Material mat)
        {
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;
        }

        private static void SetCleanPbr(Material mat, Color color, float metallic, float smoothness)
        {
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_ReceiveShadows", 1f);
        }
    }
}
