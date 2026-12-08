using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace RopuchNightShift.EditorTools
{
    /// <summary>
    /// Repairs broken/missing post-clone textures & materials across RetroStyleGames, Forst,
    /// npc_casual_set_00, and Mutant1 by converting shaders to active URP/Lit, generating
    /// clean procedural PBR fallback textures where Git LFS pointers are missing, and fixing
    /// Conifer LOD billboard null materials.
    /// </summary>
    public static class RopuchAssetRepairTool
    {
        private const string ProceduralTexDir = "Assets/Textures/Repaired";

        [MenuItem("Ropuch/1. Repair Materials & Textures (URP)")]
        public static void RepairAllMaterialsAndTextures()
        {
            Directory.CreateDirectory(ProceduralTexDir);

            // 1. Force reimport folders (skipping broken 132-byte LFS pointers gracefully)
            AssetDatabase.ImportAsset("Assets/RetroStyleGames/GasStation/Materials", ImportAssetOptions.ImportRecursive);
            AssetDatabase.ImportAsset("Assets/Forst/Conifers [BOTD]/Render Pipeline Support/URP", ImportAssetOptions.ImportRecursive);

            // 2. Generate cohesive PBR procedural textures (albedo + normal)
            var tex = GenerateProceduralTextureSet();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            ConfigureNormalMaps(tex);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 3. Repair RetroStyleGames materials -> URP/Lit
            int rsgFixed = RepairRetroStyleGamesMaterials(tex);

            // 4. Repair Forst conifer materials & LODs -> URP/Lit with alpha-cutout needles
            int forstFixed = RepairForstMaterialsAndPrefabs(tex);

            // 5. Repair NPC materials (also affected by missing LFS .tif files)
            int npcFixed = RepairNpcMaterials(tex);

            // 6. Repair Mutant1 materials -> URP/Lit using its genuine high-res textures
            int mutantFixed = RepairMutantMaterials();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[RopuchAssetRepairTool] Completed! Repaired RSG={rsgFixed}, Forst={forstFixed}, NPC={npcFixed}, Mutant1={mutantFixed}.");
        }

        private class TexSet
        {
            public Texture2D WallPlaster, WallPlasterN;
            public Texture2D WallTrim, WallTrimN;
            public Texture2D FloorTile, FloorTileN;
            public Texture2D RoofTar, RoofTarN;
            public Texture2D Pavement, PavementN;
            public Texture2D MetalShelf, MetalShelfN;
            public Texture2D CounterLam, CounterLamN;
            public Texture2D SodaCan, FoodCan;
            public Texture2D Bark, BarkN;
            public Texture2D PineLeaves, PineLeavesN;
            public Texture2D GroundDirt, GroundDirtN;
            public Texture2D Fabric, FabricN;
            public Texture2D Skin;
        }

        private static TexSet GenerateProceduralTextureSet()
        {
            var t = new TexSet();
            t.WallPlaster = SaveTex("T_Repaired_WallPlaster.png", MakeGrittyWallTex(512, new Color(0.58f, 0.60f, 0.57f), new Color(0.28f, 0.30f, 0.28f), true));
            t.WallPlasterN = SaveTex("T_Repaired_WallPlaster_N.png", MakeNormalFromHeight(512, (x, y) => Noise2D(x * 0.06f, y * 0.06f) * 0.6f + Noise2D(x * 0.2f, y * 0.2f) * 0.4f, 2.2f));

            t.WallTrim = SaveTex("T_Repaired_WallTrim.png", MakeGrittyWallTex(512, new Color(0.22f, 0.34f, 0.25f), new Color(0.12f, 0.17f, 0.14f), false));
            t.WallTrimN = SaveTex("T_Repaired_WallTrim_N.png", MakeNormalFromHeight(512, (x, y) => Noise2D(x * 0.08f, y * 0.08f), 1.8f));

            t.FloorTile = SaveTex("T_Repaired_FloorTile.png", MakeTileTex(512, 4, new Color(0.46f, 0.48f, 0.46f), new Color(0.39f, 0.41f, 0.40f), new Color(0.18f, 0.19f, 0.18f)));
            t.FloorTileN = SaveTex("T_Repaired_FloorTile_N.png", MakeTileNormal(512, 4, 2.4f));

            t.RoofTar = SaveTex("T_Repaired_RoofTar.png", MakeNoiseTex(256, new Color(0.14f, 0.15f, 0.16f), new Color(0.22f, 0.23f, 0.24f), 0.14f));
            t.RoofTarN = SaveTex("T_Repaired_RoofTar_N.png", MakeNormalFromHeight(256, (x, y) => Noise2D(x * 0.18f, y * 0.18f), 2.5f));

            t.Pavement = SaveTex("T_Repaired_Pavement.png", MakeTileTex(512, 2, new Color(0.30f, 0.31f, 0.32f), new Color(0.25f, 0.26f, 0.27f), new Color(0.12f, 0.13f, 0.13f)));
            t.PavementN = SaveTex("T_Repaired_Pavement_N.png", MakeTileNormal(512, 2, 3.0f));

            t.MetalShelf = SaveTex("T_Repaired_MetalShelf.png", MakeBrushedMetalTex(256, new Color(0.38f, 0.41f, 0.44f)));
            t.MetalShelfN = SaveTex("T_Repaired_MetalShelf_N.png", MakeNormalFromHeight(256, (x, y) => Noise2D(x * 0.04f, y * 0.35f), 1.2f));

            t.CounterLam = SaveTex("T_Repaired_Counter.png", MakeGrittyWallTex(256, new Color(0.17f, 0.26f, 0.20f), new Color(0.11f, 0.15f, 0.12f), true));
            t.CounterLamN = SaveTex("T_Repaired_Counter_N.png", MakeNormalFromHeight(256, (x, y) => Noise2D(x * 0.1f, y * 0.1f), 1.0f));

            t.SodaCan = SaveTex("T_Repaired_SodaCan.png", MakeProductLabelTex(256, new Color(0.10f, 0.56f, 0.26f), new Color(0.92f, 0.95f, 0.88f), new Color(0.85f, 0.18f, 0.14f)));
            t.FoodCan = SaveTex("T_Repaired_FoodCan.png", MakeProductLabelTex(256, new Color(0.76f, 0.24f, 0.16f), new Color(0.94f, 0.84f, 0.52f), new Color(0.24f, 0.18f, 0.14f)));

            t.Bark = SaveTex("T_Repaired_ConiferBark.png", MakeBarkTex(512));
            t.BarkN = SaveTex("T_Repaired_ConiferBark_N.png", MakeNormalFromHeight(512, (x, y) => BarkHeight(x, y), 4.0f));

            t.PineLeaves = SaveTex("T_Repaired_ConiferLeaves.png", MakePineLeavesAlphaTex(512));
            t.PineLeavesN = SaveTex("T_Repaired_ConiferLeaves_N.png", MakeNormalFromHeight(512, (x, y) => Noise2D(x * 0.25f, y * 0.25f), 2.0f));

            t.GroundDirt = SaveTex("T_Repaired_GroundDirt.png", MakeNoiseTex(512, new Color(0.08f, 0.09f, 0.06f), new Color(0.16f, 0.14f, 0.10f), 0.08f));
            t.GroundDirtN = SaveTex("T_Repaired_GroundDirt_N.png", MakeNormalFromHeight(512, (x, y) => Noise2D(x * 0.12f, y * 0.12f), 3.0f));

            t.Fabric = SaveTex("T_Repaired_Fabric.png", MakeFabricTex(256));
            t.FabricN = SaveTex("T_Repaired_Fabric_N.png", MakeNormalFromHeight(256, (x, y) => ((x % 4 == 0) ? 0.6f : 0.3f) + ((y % 4 == 0) ? 0.3f : 0f), 1.4f));

            t.Skin = SaveTex("T_Repaired_Skin.png", MakeNoiseTex(128, new Color(0.95f, 0.91f, 0.88f), new Color(1f, 0.97f, 0.95f), 0.15f));
            return t;
        }

        private static Texture2D SaveTex(string fileName, Texture2D tex)
        {
            string path = $"{ProceduralTexDir}/{fileName}";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static void ConfigureNormalMaps(TexSet t)
        {
            string[] normals =
            {
                "T_Repaired_WallPlaster_N.png", "T_Repaired_WallTrim_N.png", "T_Repaired_FloorTile_N.png",
                "T_Repaired_RoofTar_N.png", "T_Repaired_Pavement_N.png", "T_Repaired_MetalShelf_N.png",
                "T_Repaired_Counter_N.png", "T_Repaired_ConiferBark_N.png", "T_Repaired_ConiferLeaves_N.png",
                "T_Repaired_GroundDirt_N.png", "T_Repaired_Fabric_N.png"
            };
            foreach (string n in normals)
            {
                string p = $"{ProceduralTexDir}/{n}";
                var imp = AssetImporter.GetAtPath(p) as TextureImporter;
                if (imp != null)
                {
                    imp.textureType = TextureImporterType.NormalMap;
                    imp.wrapMode = TextureWrapMode.Repeat;
                    imp.SaveAndReimport();
                }
            }

            // Ensure PineLeaves has alphaIsTransparency = true and repeat/clamp nicely
            var leafImp = AssetImporter.GetAtPath($"{ProceduralTexDir}/T_Repaired_ConiferLeaves.png") as TextureImporter;
            if (leafImp != null)
            {
                leafImp.alphaIsTransparency = true;
                leafImp.mipmapEnabled = true;
                leafImp.mipMapsPreserveCoverage = true;
                leafImp.alphaTestReferenceValue = 0.42f;
                leafImp.SaveAndReimport();
            }

            // Reload all handles cleanly
            t.WallPlaster = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ProceduralTexDir}/T_Repaired_WallPlaster.png");
            t.WallPlasterN = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ProceduralTexDir}/T_Repaired_WallPlaster_N.png");
            t.WallTrim = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ProceduralTexDir}/T_Repaired_WallTrim.png");
            t.WallTrimN = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ProceduralTexDir}/T_Repaired_WallTrim_N.png");
            t.FloorTile = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ProceduralTexDir}/T_Repaired_FloorTile.png");
            t.FloorTileN = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ProceduralTexDir}/T_Repaired_FloorTile_N.png");
            t.RoofTar = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ProceduralTexDir}/T_Repaired_RoofTar.png");
            t.RoofTarN = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ProceduralTexDir}/T_Repaired_RoofTar_N.png");
            t.Pavement = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ProceduralTexDir}/T_Repaired_Pavement.png");
            t.PavementN = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ProceduralTexDir}/T_Repaired_Pavement_N.png");
            t.MetalShelf = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ProceduralTexDir}/T_Repaired_MetalShelf.png");
            t.MetalShelfN = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ProceduralTexDir}/T_Repaired_MetalShelf_N.png");
            t.CounterLam = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ProceduralTexDir}/T_Repaired_Counter.png");
            t.CounterLamN = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ProceduralTexDir}/T_Repaired_Counter_N.png");
            t.SodaCan = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ProceduralTexDir}/T_Repaired_SodaCan.png");
            t.FoodCan = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ProceduralTexDir}/T_Repaired_FoodCan.png");
            t.Bark = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ProceduralTexDir}/T_Repaired_ConiferBark.png");
            t.BarkN = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ProceduralTexDir}/T_Repaired_ConiferBark_N.png");
            t.PineLeaves = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ProceduralTexDir}/T_Repaired_ConiferLeaves.png");
            t.PineLeavesN = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ProceduralTexDir}/T_Repaired_ConiferLeaves_N.png");
            t.GroundDirt = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ProceduralTexDir}/T_Repaired_GroundDirt.png");
            t.GroundDirtN = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ProceduralTexDir}/T_Repaired_GroundDirt_N.png");
            t.Fabric = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ProceduralTexDir}/T_Repaired_Fabric.png");
            t.FabricN = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ProceduralTexDir}/T_Repaired_Fabric_N.png");
            t.Skin = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ProceduralTexDir}/T_Repaired_Skin.png");
        }

        private static int RepairRetroStyleGamesMaterials(TexSet tex)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) return 0;

            string[] guids = AssetDatabase.FindAssets("t:Material", new[] { "Assets/RetroStyleGames" });
            int fixedCount = 0;
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.EndsWith(".shadergraph")) continue;
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) continue;
                if (mat.shader != null && mat.shader.name.StartsWith("Skybox/")) continue;

                string n = mat.name.ToLowerInvariant();
                mat.shader = urpLit;
                ResetUrpOpaque(mat);

                if (n.Contains("wall_straight") || n.Contains("wall_column"))
                {
                    ApplyUrpMaps(mat, tex.WallPlaster, tex.WallPlasterN, new Color(0.76f, 0.78f, 0.74f), 0.05f, 0.24f, new Vector2(1.5f, 1.5f));
                }
                else if (n.Contains("wall_door") || n.Contains("wall_window"))
                {
                    ApplyUrpMaps(mat, tex.WallPlaster, tex.WallPlasterN, new Color(0.68f, 0.72f, 0.68f), 0.12f, 0.30f, new Vector2(1.5f, 1.5f));
                }
                else if (n.Contains("wall_top") || n.Contains("wall_gates"))
                {
                    ApplyUrpMaps(mat, tex.WallTrim, tex.WallTrimN, new Color(0.55f, 0.72f, 0.58f), 0.18f, 0.32f, new Vector2(2f, 1f));
                }
                else if (n.Contains("concretetiles"))
                {
                    ApplyUrpMaps(mat, tex.FloorTile, tex.FloorTileN, new Color(0.74f, 0.76f, 0.73f), 0.05f, 0.38f, new Vector2(2f, 2f));
                }
                else if (n.Contains("ruberoid"))
                {
                    ApplyUrpMaps(mat, tex.RoofTar, tex.RoofTarN, new Color(0.55f, 0.57f, 0.58f), 0.02f, 0.18f, new Vector2(2f, 2f));
                }
                else if (n.Contains("pavement"))
                {
                    ApplyUrpMaps(mat, tex.Pavement, tex.PavementN, new Color(0.68f, 0.70f, 0.72f), 0.02f, 0.26f, new Vector2(1f, 1f));
                }
                else if (n.Contains("shelf"))
                {
                    ApplyUrpMaps(mat, tex.MetalShelf, tex.MetalShelfN, new Color(0.62f, 0.66f, 0.68f), 0.45f, 0.42f, Vector2.one);
                }
                else if (n.Contains("shopcounter"))
                {
                    ApplyUrpMaps(mat, tex.CounterLam, tex.CounterLamN, new Color(0.75f, 0.85f, 0.78f), 0.12f, 0.46f, Vector2.one);
                }
                else if (n.Contains("cashregister"))
                {
                    ApplyUrpMaps(mat, tex.MetalShelf, tex.MetalShelfN, new Color(0.24f, 0.27f, 0.28f), 0.35f, 0.55f, Vector2.one);
                }
                else if (n.Contains("icefreezer"))
                {
                    ApplyUrpMaps(mat, tex.MetalShelf, tex.MetalShelfN, new Color(0.78f, 0.86f, 0.90f), 0.28f, 0.62f, Vector2.one);
                }
                else if (n.Contains("sodacan"))
                {
                    ApplyUrpMaps(mat, tex.SodaCan, null, Color.white, 0.65f, 0.74f, Vector2.one);
                }
                else if (n.Contains("foodcan"))
                {
                    ApplyUrpMaps(mat, tex.FoodCan, null, Color.white, 0.25f, 0.42f, Vector2.one);
                }
                else if (n.Contains("waterbottle"))
                {
                    ApplyUrpMaps(mat, tex.MetalShelf, null, new Color(0.65f, 0.88f, 0.98f, 0.65f), 0.05f, 0.88f, Vector2.one);
                    SetUrpTransparent(mat);
                }
                else if (n.Contains("lamp_glow"))
                {
                    ApplyUrpMaps(mat, null, null, new Color(0.95f, 1f, 0.92f), 0f, 0.5f, Vector2.one);
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", new Color(1.6f, 1.9f, 1.65f));
                }
                else if (n.Contains("lamp_body"))
                {
                    ApplyUrpMaps(mat, tex.MetalShelf, tex.MetalShelfN, new Color(0.26f, 0.28f, 0.30f), 0.6f, 0.45f, Vector2.one);
                }
                else if (n.Contains("neon"))
                {
                    ApplyUrpMaps(mat, null, null, new Color(0.2f, 0.95f, 0.4f), 0f, 0.5f, Vector2.one);
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", new Color(0.35f, 1.85f, 0.55f));
                }
                else if (n.Contains("ground"))
                {
                    ApplyUrpMaps(mat, tex.GroundDirt, tex.GroundDirtN, new Color(0.42f, 0.45f, 0.40f), 0f, 0.14f, new Vector2(8f, 8f));
                }
                else
                {
                    ApplyUrpMaps(mat, tex.WallPlaster, tex.WallPlasterN, new Color(0.65f, 0.67f, 0.65f), 0.05f, 0.25f, Vector2.one);
                }

                EditorUtility.SetDirty(mat);
                fixedCount++;
            }
            return fixedCount;
        }

        private static int RepairForstMaterialsAndPrefabs(TexSet tex)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) return 0;

            int fixedCount = 0;
            string[] guids = AssetDatabase.FindAssets("t:Material", new[] { "Assets/Forst" });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.EndsWith(".shadergraph")) continue;
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) continue;

                string n = mat.name.ToLowerInvariant();
                bool isBroken = mat.shader == null || !mat.shader.isSupported || mat.shader.name.Contains("InternalError");
                bool isUrp = path.Contains("/URP/");

                if (!isUrp && !isBroken) continue;

                mat.shader = urpLit;
                ResetUrpOpaque(mat);

                if (n.Contains("leaves") || n.Contains("billboard"))
                {
                    ApplyUrpMaps(mat, tex.PineLeaves, tex.PineLeavesN, new Color(0.45f, 0.58f, 0.44f), 0f, 0.16f, Vector2.one);
                    mat.SetFloat("_AlphaClip", 1f);
                    mat.SetFloat("_Cutoff", 0.40f);
                    mat.EnableKeyword("_ALPHATEST_ON");
                    mat.SetFloat("_Cull", 0f); // Double-sided foliage
                    mat.renderQueue = (int)RenderQueue.AlphaTest;
                    mat.SetOverrideTag("RenderType", "TransparentCutout");
                }
                else if (n.Contains("bark"))
                {
                    ApplyUrpMaps(mat, tex.Bark, tex.BarkN, new Color(0.62f, 0.56f, 0.50f), 0f, 0.12f, new Vector2(1f, 2f));
                }
                else
                {
                    ApplyUrpMaps(mat, tex.GroundDirt, tex.GroundDirtN, new Color(0.45f, 0.45f, 0.42f), 0f, 0.15f, Vector2.one);
                }

                EditorUtility.SetDirty(mat);
                fixedCount++;
            }

            // Fix Forst URP conifer prefabs: remove broken NULL-material Billboard LOD2 and extend LOD1
            string[] prefabPaths =
            {
                "Assets/Forst/Conifers [BOTD]/Render Pipeline Support/URP/Prefabs/PF Conifer Tall BOTD URP.prefab",
                "Assets/Forst/Conifers [BOTD]/Render Pipeline Support/URP/Prefabs/PF Conifer Medium BOTD URP.prefab",
                "Assets/Forst/Conifers [BOTD]/Render Pipeline Support/URP/Prefabs/PF Conifer Small BOTD URP.prefab",
                "Assets/Forst/Conifers [BOTD]/Render Pipeline Support/URP/Prefabs/PF Conifer Bare BOTD URP.prefab"
            };

            Material barkMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Forst/Conifers [BOTD]/Render Pipeline Support/URP/Sources/Materials/M Conifer Bark Simple URP.mat");
            Material leavesMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Forst/Conifers [BOTD]/Render Pipeline Support/URP/Sources/Materials/M Conifer Leaves URP.mat");

            foreach (string pp in prefabPaths)
            {
                if (!File.Exists(pp)) continue;
                GameObject root = PrefabUtility.LoadPrefabContents(pp);
                if (root == null) continue;

                // Disable any BillboardRenderer with null material and adjust LODGroup to use LOD0 + LOD1
                var bbRenderers = root.GetComponentsInChildren<BillboardRenderer>(true);
                foreach (var bb in bbRenderers)
                {
                    bb.enabled = false;
                    bb.gameObject.SetActive(false);
                }

                var lg = root.GetComponent<LODGroup>();
                if (lg != null)
                {
                    var lods = lg.GetLODs();
                    if (lods.Length >= 2)
                    {
                        var newLods = new LOD[2];
                        newLods[0] = new LOD(0.45f, lods[0].renderers);
                        newLods[1] = new LOD(0.01f, lods[1].renderers);
                        lg.SetLODs(newLods);
                        lg.RecalculateBounds();
                    }
                }

                // Ensure all MeshRenderers have valid bark + leaves materials
                foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var mats = mr.sharedMaterials;
                    bool changed = false;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        if (mats[i] == null)
                        {
                            mats[i] = i == 0 ? barkMat : leavesMat;
                            changed = true;
                        }
                    }
                    if (changed) mr.sharedMaterials = mats;
                }

                PrefabUtility.SaveAsPrefabAsset(root, pp);
                PrefabUtility.UnloadPrefabContents(root);
                fixedCount++;
            }

            return fixedCount;
        }

        private static int RepairNpcMaterials(TexSet tex)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) return 0;

            Color[] skinTones =
            {
                new Color(0.84f, 0.70f, 0.59f),
                new Color(0.76f, 0.59f, 0.47f),
                new Color(0.62f, 0.45f, 0.34f),
                new Color(0.88f, 0.76f, 0.67f),
                new Color(0.48f, 0.33f, 0.24f)
            };
            Color[] shirtColors =
            {
                new Color(0.20f, 0.28f, 0.36f),
                new Color(0.42f, 0.16f, 0.16f),
                new Color(0.22f, 0.32f, 0.22f),
                new Color(0.32f, 0.30f, 0.28f),
                new Color(0.48f, 0.38f, 0.22f),
                new Color(0.18f, 0.20f, 0.24f)
            };
            Color[] pantsColors =
            {
                new Color(0.16f, 0.22f, 0.32f),
                new Color(0.14f, 0.15f, 0.16f),
                new Color(0.30f, 0.26f, 0.20f),
                new Color(0.22f, 0.24f, 0.28f)
            };
            Color[] hairColors =
            {
                new Color(0.12f, 0.09f, 0.07f),
                new Color(0.28f, 0.18f, 0.11f),
                new Color(0.48f, 0.38f, 0.22f),
                new Color(0.18f, 0.17f, 0.16f)
            };

            string[] guids = AssetDatabase.FindAssets("t:Material", new[] { "Assets/npc_casual_set_00" });
            int fixedCount = 0;
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) continue;

                // Only touch if its BaseMap is currently null (broken LFS pointer) or shader is not URP/Lit
                Texture existingBase = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : null;
                if (mat.shader != urpLit)
                {
                    mat.shader = urpLit;
                }
                if (existingBase != null) continue;

                string n = mat.name.ToLowerInvariant();
                int hash = Mathf.Abs(n.GetHashCode());
                ResetUrpOpaque(mat);

                if (n.Contains("face") || n.Contains("body") || n.Contains("hmn"))
                {
                    ApplyUrpMaps(mat, tex.Skin, null, skinTones[hash % skinTones.Length], 0f, 0.22f, Vector2.one);
                }
                else if (n.Contains("hair"))
                {
                    ApplyUrpMaps(mat, tex.Fabric, tex.FabricN, hairColors[hash % hairColors.Length], 0f, 0.28f, new Vector2(2f, 2f));
                }
                else if (n.Contains("pants"))
                {
                    ApplyUrpMaps(mat, tex.Fabric, tex.FabricN, pantsColors[hash % pantsColors.Length], 0f, 0.18f, new Vector2(4f, 4f));
                }
                else if (n.Contains("shoe"))
                {
                    ApplyUrpMaps(mat, tex.Fabric, null, new Color(0.14f, 0.13f, 0.13f), 0.08f, 0.38f, Vector2.one);
                }
                else
                {
                    Color existingCol = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : Color.white;
                    Color pick = (existingCol.r < 0.92f || existingCol.g < 0.92f || existingCol.b < 0.92f)
                        ? existingCol
                        : shirtColors[hash % shirtColors.Length];
                    ApplyUrpMaps(mat, tex.Fabric, tex.FabricN, pick, 0f, 0.20f, new Vector2(4f, 4f));
                }

                EditorUtility.SetDirty(mat);
                fixedCount++;
            }
            return fixedCount;
        }

        public static int RepairMutantMaterials()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) return 0;

            Texture2D v1Base = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Mutant1/Textures/Mutant1_BaseColor.png");
            Texture2D v1Norm = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Mutant1/Textures/Mutant1_Normal.png");
            Texture2D v2Base = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Mutant1/Textures/Mutan1_V2_Basecolor.png");
            Texture2D v2Norm = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Mutant1/Textures/Mutant1_V2_Normal.png");
            Texture2D v3Base = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Mutant1/Textures/Mutant1_V3_Basecolor.png");
            Texture2D maskMap = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Mutant1/Textures/Mutant1_MaskMap.png");

            // Ensure normal maps are imported as NormalMap
            foreach (string np in new[] { "Assets/Mutant1/Textures/Mutant1_Normal.png", "Assets/Mutant1/Textures/Mutant1_V2_Normal.png" })
            {
                var imp = AssetImporter.GetAtPath(np) as TextureImporter;
                if (imp != null && imp.textureType != TextureImporterType.NormalMap)
                {
                    imp.textureType = TextureImporterType.NormalMap;
                    imp.SaveAndReimport();
                }
            }
            v1Norm = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Mutant1/Textures/Mutant1_Normal.png");
            v2Norm = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Mutant1/Textures/Mutant1_V2_Normal.png");

            int count = 0;
            string[] guids = AssetDatabase.FindAssets("t:Material", new[] { "Assets/Mutant1" });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.EndsWith(".fbx")) continue;
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) continue;

                mat.shader = urpLit;
                ResetUrpOpaque(mat);

                if (mat.name.Contains("V2"))
                {
                    ApplyUrpMaps(mat, v2Base, v2Norm, Color.white, 0.08f, 0.42f, Vector2.one);
                }
                else if (mat.name.Contains("V3"))
                {
                    ApplyUrpMaps(mat, v3Base, v2Norm, Color.white, 0.08f, 0.42f, Vector2.one);
                }
                else if (mat.name.Contains("Mutated1"))
                {
                    ApplyUrpMaps(mat, v1Base, v1Norm, Color.white, 0.08f, 0.45f, Vector2.one);
                }
                else
                {
                    ApplyUrpMaps(mat, null, null, new Color(0.18f, 0.18f, 0.18f), 0f, 0.2f, Vector2.one);
                }

                if (mat.name.Contains("Mutated1") && maskMap != null)
                {
                    mat.SetTexture("_MetallicGlossMap", maskMap);
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                    mat.SetFloat("_Smoothness", 0.55f);
                }

                EditorUtility.SetDirty(mat);
                count++;
            }
            return count;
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

        private static void ApplyUrpMaps(Material mat, Texture2D baseMap, Texture2D normalMap, Color baseColor, float metallic, float smoothness, Vector2 tiling)
        {
            mat.SetColor("_BaseColor", baseColor);
            mat.SetTexture("_BaseMap", baseMap);
            mat.SetTextureScale("_BaseMap", tiling);
            if (normalMap != null)
            {
                mat.SetTexture("_BumpMap", normalMap);
                mat.SetTextureScale("_BumpMap", tiling);
                mat.SetFloat("_BumpScale", 1.0f);
                mat.EnableKeyword("_NORMALMAP");
            }
            else
            {
                mat.SetTexture("_BumpMap", null);
                mat.DisableKeyword("_NORMALMAP");
            }
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_ReceiveShadows", 1f);
        }

        // --- Procedural Texture Generators ---

        private static float Hash(int x, int y)
        {
            int n = x * 374761393 + y * 668265263;
            n = (n ^ (n >> 13)) * 1274126177;
            return ((n ^ (n >> 16)) & 0x7fffffff) / (float)0x7fffffff;
        }

        private static float Noise2D(float x, float y)
        {
            int xi = Mathf.FloorToInt(x);
            int yi = Mathf.FloorToInt(y);
            float xf = x - xi;
            float yf = y - yi;
            float u = xf * xf * (3f - 2f * xf);
            float v = yf * yf * (3f - 2f * yf);
            float a = Hash(xi, yi);
            float b = Hash(xi + 1, yi);
            float c = Hash(xi, yi + 1);
            float d = Hash(xi + 1, yi + 1);
            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }

        private static Texture2D MakeNoiseTex(int size, Color cA, Color cB, float freq)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float n = Noise2D(x * freq, y * freq) * 0.65f + Noise2D(x * freq * 2.5f, y * freq * 2.5f) * 0.35f;
                    px[y * size + x] = Color.Lerp(cA, cB, n);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeGrittyWallTex(int size, Color upperCol, Color lowerGrime, bool withPanelLines)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = y / (float)size;
                float grime = Mathf.Clamp01(1f - ny * 2.6f);
                for (int x = 0; x < size; x++)
                {
                    float n1 = Noise2D(x * 0.035f, y * 0.035f);
                    float n2 = Noise2D(x * 0.14f, y * 0.14f);
                    float streak = Noise2D(x * 0.12f, y * 0.015f);
                    Color baseC = Color.Lerp(upperCol * 0.86f, upperCol * 1.06f, n1 * 0.6f + n2 * 0.4f);
                    baseC = Color.Lerp(baseC, lowerGrime, grime * (0.5f + streak * 0.5f));
                    if (withPanelLines && (x % 128 < 2 || y % 128 < 2))
                    {
                        baseC *= 0.80f;
                    }
                    baseC.a = 1f;
                    px[y * size + x] = baseC;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeTileTex(int size, int tilesPerSide, Color c1, Color c2, Color grout)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];
            int step = size / tilesPerSide;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int lx = x % step;
                    int ly = y % step;
                    bool isGrout = lx < 4 || ly < 4 || lx > step - 3 || ly > step - 3;
                    if (isGrout)
                    {
                        px[y * size + x] = grout;
                        continue;
                    }
                    int tx = x / step;
                    int ty = y / step;
                    Color baseCol = ((tx + ty) % 2 == 0) ? c1 : c2;
                    float n = Noise2D(x * 0.07f, y * 0.07f) * 0.7f + Noise2D(x * 0.25f, y * 0.25f) * 0.3f;
                    Color c = baseCol * Mathf.Lerp(0.84f, 1.08f, n);
                    c.a = 1f;
                    px[y * size + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeTileNormal(int size, int tilesPerSide, float strength)
        {
            int step = size / tilesPerSide;
            return MakeNormalFromHeight(size, (x, y) =>
            {
                int lx = Mathf.FloorToInt(x) % step;
                int ly = Mathf.FloorToInt(y) % step;
                float edge = (lx < 4 || ly < 4 || lx > step - 3 || ly > step - 3) ? 0.1f : 0.85f;
                return edge + Noise2D(x * 0.1f, y * 0.1f) * 0.15f;
            }, strength);
        }

        private static Texture2D MakeBrushedMetalTex(int size, Color tint)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float streak = Noise2D(x * 0.02f, y * 0.45f) * 0.7f + Noise2D(x * 0.12f, y * 0.12f) * 0.3f;
                    Color c = tint * Mathf.Lerp(0.78f, 1.12f, streak);
                    c.a = 1f;
                    px[y * size + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeProductLabelTex(int size, Color primary, Color band, Color accent)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = y / (float)size;
                for (int x = 0; x < size; x++)
                {
                    Color c = primary;
                    if (ny > 0.38f && ny < 0.62f) c = band;
                    else if (ny > 0.32f && ny <= 0.38f || ny >= 0.62f && ny < 0.68f) c = accent;
                    else if (ny < 0.10f || ny > 0.90f) c = new Color(0.75f, 0.77f, 0.78f);
                    c *= Mathf.Lerp(0.92f, 1.05f, Noise2D(x * 0.1f, y * 0.1f));
                    c.a = 1f;
                    px[y * size + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static float BarkHeight(float x, float y)
        {
            float ridge = Mathf.Sin(x * 0.22f + Noise2D(x * 0.04f, y * 0.02f) * 4.5f) * 0.5f + 0.5f;
            float fine = Noise2D(x * 0.16f, y * 0.05f);
            return ridge * 0.65f + fine * 0.35f;
        }

        private static Texture2D MakeBarkTex(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];
            Color darkCrevice = new Color(0.11f, 0.08f, 0.06f);
            Color midBark = new Color(0.24f, 0.17f, 0.12f);
            Color mossTint = new Color(0.14f, 0.19f, 0.11f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float h = BarkHeight(x, y);
                    float moss = Mathf.Clamp01((Noise2D(x * 0.03f, y * 0.03f) - 0.62f) * 3f);
                    Color c = Color.Lerp(darkCrevice, midBark, h);
                    c = Color.Lerp(c, mossTint, moss * 0.45f);
                    c.a = 1f;
                    px[y * size + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        /// <summary>
        /// Generates a realistic pine/spruce needle bough texture with proper alpha cutout silhouette
        /// so Forst conifer branch cards render dense feathery conifer needles instead of flat blocks.
        /// </summary>
        private static Texture2D MakePineLeavesAlphaTex(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(0.10f, 0.18f, 0.10f, 0f);

            // Tile a grid of conifer branch sprays across the atlas so any UV region hits dense pine needles
            int grid = 4;
            int cell = size / grid;
            System.Random rng = new System.Random(4242);

            for (int gy = 0; gy < grid; gy++)
            {
                for (int gx = 0; gx < grid; gx++)
                {
                    int cx = gx * cell + cell / 2;
                    int cy = gy * cell + cell / 2;
                    DrawPineSpray(px, size, cx, cy, cell * 0.48f, rng);
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static void DrawPineSpray(Color[] px, int size, int cx, int cy, float radius, System.Random rng)
        {
            // Central woody twig + radiating pine needle clusters
            int twigs = 7;
            for (int t = 0; t < twigs; t++)
            {
                float angle = (t / (float)twigs) * Mathf.PI * 2f + (float)(rng.NextDouble() * 0.4);
                float len = radius * (0.65f + (float)rng.NextDouble() * 0.4f);
                Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 perp = new Vector2(-dir.y, dir.x);

                int steps = Mathf.CeilToInt(len);
                for (int s = 0; s < steps; s++)
                {
                    float frac = s / (float)Mathf.Max(1, steps);
                    float bx = cx + dir.x * s;
                    float by = cy + dir.y * s;
                    PlotPixel(px, size, bx, by, new Color(0.18f, 0.13f, 0.08f, 1f), 2);

                    // Pine needles fanning off both sides of the twig
                    if (s % 2 == 0)
                    {
                        float needleLen = (1f - frac * 0.55f) * radius * 0.34f;
                        for (int side = -1; side <= 1; side += 2)
                        {
                            Vector2 ndir = (dir * 0.55f + perp * (side * 0.85f)).normalized;
                            float shade = 0.72f + (float)rng.NextDouble() * 0.45f;
                            Color needleCol = new Color(0.11f * shade, 0.25f * shade, 0.12f * shade, 1f);
                            for (float d = 1f; d < needleLen; d += 1f)
                            {
                                PlotPixel(px, size, bx + ndir.x * d, by + ndir.y * d, needleCol, 1);
                            }
                        }
                    }
                }
            }
        }

        private static void PlotPixel(Color[] px, int size, float fx, float fy, Color col, int radius)
        {
            int ix = Mathf.RoundToInt(fx);
            int iy = Mathf.RoundToInt(fy);
            for (int dy = -radius; dy <= radius; dy++)
            {
                int py = (iy + dy + size) % size;
                for (int dx = -radius; dx <= radius; dx++)
                {
                    int pxIdx = py * size + ((ix + dx + size) % size);
                    px[pxIdx] = col;
                }
            }
        }

        private static Texture2D MakeFabricTex(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float weave = ((x % 4 < 2) ^ (y % 4 < 2)) ? 0.94f : 1.0f;
                    float n = Noise2D(x * 0.12f, y * 0.12f) * 0.12f + 0.88f;
                    float v = weave * n;
                    px[y * size + x] = new Color(v, v, v, 1f);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeNormalFromHeight(int size, System.Func<float, float, float> heightFunc, float strength)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float hL = heightFunc((x - 1 + size) % size, y);
                    float hR = heightFunc((x + 1) % size, y);
                    float hD = heightFunc(x, (y - 1 + size) % size);
                    float hU = heightFunc(x, (y + 1) % size);
                    Vector3 n = new Vector3((hL - hR) * strength, (hD - hU) * strength, 1f).normalized;
                    px[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }
    }
}
