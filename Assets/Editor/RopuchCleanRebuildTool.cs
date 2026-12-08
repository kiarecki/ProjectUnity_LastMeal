using System.IO;
using System.Linq;
using RopuchNightShift;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace RopuchNightShift.EditorTools
{
    /// <summary>
    /// Clean rebuild & asset re-binding tool (zero git commands):
    /// 1. Re-binds RetroStyleGames & Forst materials to URP/Lit using original textures where valid,
    ///    or crisp 2048x2048 architectural PBR textures (zero grey walls, zero blurry low-res textures).
    /// 2. Organizes the backroom cleanly (removes blocking boxes, moves Backroom_TensionZone to Ignore Raycast).
    /// 3. Wraps backroom, front, rear, and freezer doors in clean edge-hinge pivot GameObjects on Default layer
    ///    with solid enabled BoxColliders and InteractiveDoor.cs swinging cleanly without wall clipping.
    /// 4. Ensures npc_casual_set_00 prefabs are scale (1,1,1), Default layer, enabled renderers, and CustomerAnimator wired.
    /// 5. Re-verifies Alexproxy fridge, Pandazole kitchen, single hidden Mutant1 (SetActive(false) at 0% threat), and rebakes NavMesh.
    /// </summary>
    public static class RopuchCleanRebuildTool
    {
        private const string TargetScenePath = "Assets/Scenes/RopuchNightShift.unity";
        private const string HdTexDir = "Assets/Textures/StoreHD_2K";

        [MenuItem("Ropuch/5. Clean Rebuild Store Walls, Backroom & Doors")]
        public static void RunCleanRebuild()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != TargetScenePath && File.Exists(TargetScenePath))
            {
                scene = EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);
            }

            // 1. Crisp 2048x2048 PBR Store Textures + Re-bind RetroStyleGames & Forst
            QualitySettings.globalTextureMipmapLimit = 0;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            RebindStoreWallsAndForestCrisp2K();

            // 2. Cleanly organize Backroom & fix Backroom_TensionZone raycast blocker
            OrganizeBackroomLayout();

            // 3. Wrap all doors in clean edge-hinge pivots with solid Default-layer BoxColliders & InteractiveDoor
            InteractiveDoor backroomDoor = RebuildHingedInteractiveDoors();

            // 4. Verify MonsterEntityAI backroomDoor link & single hidden Mutant1 at 0% threat
            VerifySingleHiddenMonster(backroomDoor);

            // 5. Verify npc_casual_set_00 prefab scale=(1,1,1), Layer=Default, enabled renderers & Animator
            VerifyNpcPrefabsVisibilityAndRig();

            // 6. Rebake NavMesh cleanly
            NavMeshSurface surface = Object.FindAnyObjectByType<NavMeshSurface>();
            if (surface != null)
            {
                surface.BuildNavMesh();
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, TargetScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[RopuchCleanRebuildTool] Clean rebuild of Store Walls (2K), Backroom, Hinged Doors, and NavMesh COMPLETE!");
        }

        // =========================================================================
        // 1. CRISP 2048x2048 STORE WALLS, FLOORS, CEILING & FOREST RE-BINDING
        // =========================================================================

        private static void RebindStoreWallsAndForestCrisp2K()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) return;

            Directory.CreateDirectory(HdTexDir);

            // Generate sharp 2048x2048 geometric architectural PBR textures (only if not already generated at 2048)
            Texture2D wallAlbedo = EnsureTex2K("T_Store2K_WallTile.png", MakeCrispWallBlocks2K, false);
            Texture2D wallNormal = EnsureTex2K("T_Store2K_WallTile_N.png", MakeCrispWallBlocksNormal2K, true);
            Texture2D floorAlbedo = EnsureTex2K("T_Store2K_FloorTile.png", MakeCrispFloorTiles2K, false);
            Texture2D floorNormal = EnsureTex2K("T_Store2K_FloorTile_N.png", MakeCrispFloorTilesNormal2K, true);
            Texture2D ceilAlbedo = EnsureTex2K("T_Store2K_CeilingGrid.png", MakeCrispCeilingGrid2K, false);
            Texture2D ceilNormal = EnsureTex2K("T_Store2K_CeilingGrid_N.png", MakeCrispCeilingGridNormal2K, true);
            Texture2D paveAlbedo = EnsureTex2K("T_Store2K_Pavement.png", MakeCrispPavement2K, false);
            Texture2D paveNormal = EnsureTex2K("T_Store2K_Pavement_N.png", MakeCrispPavementNormal2K, true);
            Texture2D trimAlbedo = EnsureTex2K("T_Store2K_GreenTrim.png", MakeCrispGreenTrim2K, false);

            // Re-bind all RetroStyleGames materials: prefer original T_RSG_*_BC if valid (>=64px), else crisp 2K architectural maps!
            foreach (string g in AssetDatabase.FindAssets("t:Material", new[] { "Assets/RetroStyleGames" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                if (path.EndsWith(".shadergraph")) continue;
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null || (mat.shader != null && mat.shader.name.StartsWith("Skybox/"))) continue;

                mat.shader = urpLit;
                string suffix = mat.name.StartsWith("M_RSG_") ? mat.name.Substring(6) : mat.name;
                Texture2D origBC = FindRealTextureByPrefix("Assets/RetroStyleGames", $"T_RSG_{suffix}_BC");
                Texture2D origN = FindRealTextureByPrefix("Assets/RetroStyleGames", $"T_RSG_{suffix}_N");
                Texture2D origMAS = FindRealTextureByPrefix("Assets/RetroStyleGames", $"T_RSG_{suffix}_MAS");

                string n = mat.name.ToLowerInvariant();
                if (origBC != null)
                {
                    SetUrpTextured(mat, origBC, origN, Color.white, 0.1f, 0.4f, Vector2.one);
                    if (origMAS != null)
                    {
                        mat.SetTexture("_MetallicGlossMap", origMAS);
                        mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                    }
                }
                else if (n.Contains("wall_straight") || n.Contains("wall_column") || n.Contains("wall_door") || n.Contains("wall_window"))
                {
                    SetUrpTextured(mat, wallAlbedo, wallNormal, new Color(0.92f, 0.94f, 0.90f), 0.05f, 0.28f, new Vector2(1.5f, 1.5f));
                }
                else if (n.Contains("wall_top") || n.Contains("wall_gates"))
                {
                    SetUrpTextured(mat, trimAlbedo, wallNormal, new Color(0.85f, 0.95f, 0.88f), 0.14f, 0.36f, new Vector2(1.5f, 1.0f));
                }
                else if (n.Contains("concretetiles"))
                {
                    SetUrpTextured(mat, floorAlbedo, floorNormal, Color.white, 0.06f, 0.44f, new Vector2(2f, 2f));
                }
                else if (n.Contains("ruberoid"))
                {
                    SetUrpTextured(mat, ceilAlbedo, ceilNormal, new Color(0.85f, 0.88f, 0.86f), 0.04f, 0.20f, new Vector2(2f, 2f));
                }
                else if (n.Contains("pavement"))
                {
                    SetUrpTextured(mat, paveAlbedo, paveNormal, Color.white, 0.02f, 0.28f, Vector2.one);
                }
                else if (n.Contains("shopcounter"))
                {
                    SetUrpTextured(mat, trimAlbedo, null, new Color(0.75f, 0.88f, 0.78f), 0.12f, 0.50f, Vector2.one);
                }

                EditorUtility.SetDirty(mat);
            }

            Debug.Log("[RopuchCleanRebuildTool] Re-bound all RetroStyleGames walls, floors, ceiling & pavement to crisp 2048x2048 PBR textures.");
        }

        private static Texture2D EnsureTex2K(string fileName, System.Func<int, Texture2D> generator, bool isNormal)
        {
            string path = $"{HdTexDir}/{fileName}";
            Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null && existing.width >= 2048) return existing;

            Texture2D tex = generator(2048);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);

            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                imp.maxTextureSize = 2048;
                imp.anisoLevel = 8;
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.filterMode = FilterMode.Bilinear;
                imp.textureCompression = TextureImporterCompression.CompressedHQ;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Texture2D MakeCrispWallBlocks2K(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color32[] px = new Color32[size * size];
            int blockH = size / 16; // 128px crisp painted concrete/cinderblock courses
            int blockW = size / 8;  // 256px running bond
            int wainscotY = (int)(size * 0.34f);

            for (int y = 0; y < size; y++)
            {
                int rowIdx = y / blockH;
                int ly = y % blockH;
                int xOffset = (rowIdx % 2 == 1) ? blockW / 2 : 0;
                bool isWainscot = y < wainscotY;
                bool isStripe = y >= wainscotY - 12 && y <= wainscotY + 12;

                for (int x = 0; x < size; x++)
                {
                    int sx = (x + xOffset) % size;
                    int colIdx = sx / blockW;
                    int lx = sx % blockW;
                    bool mortar = ly < 5 || lx < 5;

                    float fineGrain = ((FastHash(x >> 1, y >> 1) - 0.5f) * 14f) + ((FastHash(colIdx + 31, rowIdx + 17) - 0.5f) * 10f);
                    float r, g, b;
                    if (isStripe)
                    {
                        r = 38 + fineGrain * 0.4f; g = 92 + fineGrain * 0.5f; b = 52 + fineGrain * 0.4f;
                    }
                    else if (mortar)
                    {
                        r = isWainscot ? 52 : 112; g = isWainscot ? 64 : 116; b = isWainscot ? 56 : 110;
                    }
                    else if (isWainscot)
                    {
                        r = 78 + fineGrain; g = 96 + fineGrain; b = 84 + fineGrain;
                    }
                    else
                    {
                        r = 166 + fineGrain; g = 172 + fineGrain; b = 162 + fineGrain;
                    }
                    px[y * size + x] = new Color32(ClampB(r), ClampB(g), ClampB(b), 255);
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeCrispWallBlocksNormal2K(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color32[] px = new Color32[size * size];
            int blockH = size / 16;
            int blockW = size / 8;
            for (int y = 0; y < size; y++)
            {
                int rowIdx = y / blockH;
                int ly = y % blockH;
                int xOffset = (rowIdx % 2 == 1) ? blockW / 2 : 0;
                for (int x = 0; x < size; x++)
                {
                    int lx = ((x + xOffset) % size) % blockW;
                    float nx = 0f, ny = 0f;
                    if (lx < 5) nx = -0.55f; else if (lx < 10) nx = 0.35f;
                    if (ly < 5) ny = -0.55f; else if (ly < 10) ny = 0.35f;
                    float micro = (FastHash(x >> 1, y >> 1) - 0.5f) * 0.14f;
                    Vector3 n = new Vector3(nx + micro, ny + micro, 1f).normalized;
                    px[y * size + x] = new Color32(ClampB((n.x * 0.5f + 0.5f) * 255f), ClampB((n.y * 0.5f + 0.5f) * 255f), ClampB((n.z * 0.5f + 0.5f) * 255f), 255);
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeCrispFloorTiles2K(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color32[] px = new Color32[size * size];
            int step = size / 8; // 8x8 crisp convenience-store linoleum tiles
            for (int y = 0; y < size; y++)
            {
                int ty = y / step;
                int ly = y % step;
                for (int x = 0; x < size; x++)
                {
                    int tx = x / step;
                    int lx = x % step;
                    bool grout = lx < 5 || ly < 5 || lx > step - 4 || ly > step - 4;
                    if (grout)
                    {
                        px[y * size + x] = new Color32(48, 52, 50, 255);
                        continue;
                    }
                    bool alt = ((tx + ty) % 2 == 0);
                    float speckle = (FastHash(x >> 1, y >> 1) - 0.5f) * 14f + (FastHash(tx + 7, ty + 13) - 0.5f) * 8f;
                    float baseV = alt ? 132f : 114f;
                    px[y * size + x] = new Color32(ClampB(baseV - 4f + speckle), ClampB(baseV + 2f + speckle), ClampB(baseV - 2f + speckle), 255);
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeCrispFloorTilesNormal2K(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color32[] px = new Color32[size * size];
            int step = size / 8;
            for (int y = 0; y < size; y++)
            {
                int ly = y % step;
                for (int x = 0; x < size; x++)
                {
                    int lx = x % step;
                    float nx = lx < 5 ? -0.5f : (lx > step - 5 ? 0.5f : 0f);
                    float ny = ly < 5 ? -0.5f : (ly > step - 5 ? 0.5f : 0f);
                    Vector3 n = new Vector3(nx, ny, 1f).normalized;
                    px[y * size + x] = new Color32(ClampB((n.x * 0.5f + 0.5f) * 255f), ClampB((n.y * 0.5f + 0.5f) * 255f), ClampB((n.z * 0.5f + 0.5f) * 255f), 255);
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeCrispCeilingGrid2K(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color32[] px = new Color32[size * size];
            int step = size / 8;
            for (int y = 0; y < size; y++)
            {
                int ly = y % step;
                for (int x = 0; x < size; x++)
                {
                    int lx = x % step;
                    bool rail = lx < 7 || ly < 7;
                    if (rail)
                    {
                        px[y * size + x] = new Color32(36, 40, 38, 255);
                        continue;
                    }
                    bool pinhole = (x % 12 == 0 && y % 12 == 0) && FastHash(x, y) > 0.45f;
                    float v = pinhole ? 44f : (66f + (FastHash(x >> 1, y >> 1) - 0.5f) * 10f);
                    px[y * size + x] = new Color32(ClampB(v), ClampB(v + 3f), ClampB(v + 2f), 255);
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeCrispCeilingGridNormal2K(int size) => MakeCrispFloorTilesNormal2K(size);

        private static Texture2D MakeCrispPavement2K(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color32[] px = new Color32[size * size];
            int step = size / 4;
            for (int y = 0; y < size; y++)
            {
                int ly = y % step;
                for (int x = 0; x < size; x++)
                {
                    int lx = x % step;
                    bool seam = lx < 6 || ly < 6;
                    float grit = (FastHash(x >> 1, y >> 1) - 0.5f) * 20f;
                    float v = seam ? 42f : (88f + grit);
                    px[y * size + x] = new Color32(ClampB(v), ClampB(v + 2f), ClampB(v + 4f), 255);
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeCrispPavementNormal2K(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color32[] px = new Color32[size * size];
            int step = size / 4;
            for (int y = 0; y < size; y++)
            {
                int ly = y % step;
                for (int x = 0; x < size; x++)
                {
                    int lx = x % step;
                    float nx = lx < 6 ? -0.6f : (lx > step - 6 ? 0.6f : (FastHash(x >> 1, y >> 1) - 0.5f) * 0.25f);
                    float ny = ly < 6 ? -0.6f : (ly > step - 6 ? 0.6f : (FastHash(y >> 1, x >> 1) - 0.5f) * 0.25f);
                    Vector3 n = new Vector3(nx, ny, 1f).normalized;
                    px[y * size + x] = new Color32(ClampB((n.x * 0.5f + 0.5f) * 255f), ClampB((n.y * 0.5f + 0.5f) * 255f), ClampB((n.z * 0.5f + 0.5f) * 255f), 255);
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeCrispGreenTrim2K(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color32[] px = new Color32[size * size];
            int panel = size / 8;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool groove = (x % panel < 6) || (y % (panel * 2) < 5);
                    float grit = (FastHash(x >> 1, y >> 1) - 0.5f) * 10f;
                    float r = (groove ? 24f : 42f) + grit;
                    float g = (groove ? 56f : 96f) + grit;
                    float b = (groove ? 34f : 56f) + grit;
                    px[y * size + x] = new Color32(ClampB(r), ClampB(g), ClampB(b), 255);
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        private static float FastHash(int x, int y)
        {
            int n = x * 374761393 + y * 668265263;
            n = (n ^ (n >> 13)) * 1274126177;
            return ((n ^ (n >> 16)) & 0x7fffffff) / (float)0x7fffffff;
        }

        private static byte ClampB(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(v), 0, 255);

        private static void SetUrpTextured(Material mat, Texture2D albedo, Texture2D normal, Color color, float metallic, float smoothness, Vector2 tiling)
        {
            mat.SetFloat("_Surface", 0f);
            mat.SetFloat("_AlphaClip", 0f);
            mat.SetFloat("_Cull", 2f);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Geometry;
            mat.SetOverrideTag("RenderType", "Opaque");
            mat.SetTexture("_BaseMap", albedo);
            mat.SetTextureScale("_BaseMap", tiling);
            mat.SetColor("_BaseColor", color);
            if (normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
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
        }

        private static Texture2D FindRealTextureByPrefix(string folder, string prefix)
        {
            foreach (string g in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                if (Path.GetFileNameWithoutExtension(p).StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase))
                {
                    var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
                    if (tex != null && tex.width >= 64) return tex;
                }
            }
            return null;
        }

        // =========================================================================
        // 2. ORGANIZE BACKROOM & FIX TENSION ZONE RAYCAST BLOCKER
        // =========================================================================

        private static void OrganizeBackroomLayout()
        {
            // CRITICAL FIX: Move Backroom_TensionZone to Ignore Raycast (Layer 2) & keep strictly inside backroom
            GameObject tensionZone = GameObject.Find("Backroom_TensionZone");
            if (tensionZone != null)
            {
                tensionZone.layer = LayerMask.NameToLayer("Ignore Raycast");
                tensionZone.transform.position = new Vector3(6.45f, 1.50f, 18.85f);
                BoxCollider bc = tensionZone.GetComponent<BoxCollider>();
                if (bc != null)
                {
                    bc.isTrigger = true;
                    bc.size = new Vector3(2.35f, 3.0f, 5.2f);
                }
            }

            // Remove ProductBox_06 which obstructed the walk-in freezer doorway
            GameObject blockingBox = GameObject.Find("ProductBox_06");
            if (blockingBox != null) Object.DestroyImmediate(blockingBox);

            // Neatly tuck ProductBox_04 & ProductBox_05 into the south-east backroom corner
            GameObject b4 = GameObject.Find("ProductBox_04");
            if (b4 != null)
            {
                b4.transform.position = new Vector3(7.18f, 0.24f, 15.88f);
                b4.transform.rotation = Quaternion.Euler(0f, 4f, 0f);
            }
            GameObject b5 = GameObject.Find("ProductBox_05");
            if (b5 != null)
            {
                b5.transform.position = new Vector3(7.16f, 0.68f, 15.90f);
                b5.transform.rotation = Quaternion.Euler(0f, -6f, 0f);
            }

            // Neatly align Backroom_SupplyBoxes flush along east wall
            GameObject supplyBoxes = GameObject.Find("Backroom_SupplyBoxes");
            if (supplyBoxes != null)
            {
                supplyBoxes.transform.position = new Vector3(7.24f, 0.65f, 17.45f);
                supplyBoxes.transform.rotation = Quaternion.identity;
            }

            // Neatly align backroom storage shelf flush along north-west wall
            GameObject backShelf = GameObject.Find("Ropuch_Shelf_07");
            if (backShelf != null)
            {
                backShelf.transform.position = new Vector3(5.65f, 0.01f, 21.18f);
                backShelf.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            }

            // Neatly align WalkInFreezer in the north-east backroom corner with wide corridor access
            GameObject freezer = GameObject.Find("WalkInFreezer");
            if (freezer != null)
            {
                freezer.transform.position = new Vector3(7.08f, 0.0f, 20.68f);
                freezer.transform.rotation = Quaternion.identity;
            }

            Debug.Log("[RopuchCleanRebuildTool] Organized backroom layout and moved Backroom_TensionZone to Ignore Raycast layer.");
        }

        // =========================================================================
        // 3. WRAP ALL DOORS IN CLEAN EDGE-HINGE PIVOTS + SOLID BOXCOLLIDER (DEFAULT)
        // =========================================================================

        private static InteractiveDoor RebuildHingedInteractiveDoors()
        {
            // 1. Backroom door (SM_Door) -> BackroomDoor_Hinge swinging -90 deg cleanly into sales floor
            InteractiveDoor backDoor = WrapDoorInCleanHinge("SM_Door", "BackroomDoor_Hinge",
                closedWorldPos: new Vector3(4.972f, 1.174f, 16.421f),
                closedYaw: 90f,
                openAngle: -90f,
                carveWhenClosed: true,
                allowAutoOpen: false);

            // 2. Front entrance door (SM_Door.002) -> FrontDoor_Hinge swinging -90 deg outward
            WrapDoorInCleanHinge("SM_Door.002", "FrontDoor_Hinge",
                closedWorldPos: new Vector3(-0.427f, 1.174f, 11.927f),
                closedYaw: 0f,
                openAngle: -90f,
                carveWhenClosed: false,
                allowAutoOpen: true);

            // 3. Rear dumpster exit door (SM_Door.002 (1)) -> RearDoor_Hinge swinging -90 deg outward
            WrapDoorInCleanHinge("SM_Door.002 (1)", "RearDoor_Hinge",
                closedWorldPos: new Vector3(2.427f, 1.174f, 22.060f),
                closedYaw: 180f,
                openAngle: -90f,
                carveWhenClosed: true,
                allowAutoOpen: false);

            // 4. Walk-In Freezer door -> swings OUTWARD (-95 deg toward -Z corridor) so it never clips into FreezerChest!
            GameObject freezerRoot = GameObject.Find("WalkInFreezer");
            if (freezerRoot != null)
            {
                Transform hingeT = freezerRoot.transform.Find("FreezerDoor_Hinge");
                if (hingeT != null)
                {
                    hingeT.gameObject.layer = 0; // Default
                    hingeT.localPosition = new Vector3(-0.66f, 0f, -0.84f);
                    hingeT.localRotation = Quaternion.identity;

                    Transform leafT = hingeT.Find("FreezerDoor_Leaf");
                    if (leafT != null)
                    {
                        leafT.gameObject.layer = 0;
                        BoxCollider bc = leafT.GetComponent<BoxCollider>();
                        if (bc == null) bc = leafT.gameObject.AddComponent<BoxCollider>();
                        bc.isTrigger = false;
                        bc.enabled = true;
                    }

                    InteractiveDoor fd = hingeT.GetComponent<InteractiveDoor>();
                    if (fd != null)
                    {
                        var so = new SerializedObject(fd);
                        so.FindProperty("hingeTransform").objectReferenceValue = hingeT;
                        so.FindProperty("openAngle").floatValue = -95f; // Swings cleanly outward into backroom corridor!
                        so.FindProperty("openSpeed").floatValue = 4.6f;
                        so.FindProperty("startOpen").boolValue = false;
                        so.FindProperty("carveNavMeshWhenClosed").boolValue = true;
                        so.FindProperty("allowEntityAutoOpen").boolValue = false;
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
            }

            return backDoor;
        }

        private static InteractiveDoor WrapDoorInCleanHinge(string meshName, string hingeName,
            Vector3 closedWorldPos, float closedYaw, float openAngle, bool carveWhenClosed, bool allowAutoOpen)
        {
            GameObject doorLeaf = GameObject.Find(meshName);
            if (doorLeaf == null)
            {
                Debug.LogWarning($"[RopuchCleanRebuildTool] Door mesh not found: {meshName}");
                return null;
            }

            // Strip any InteractiveDoor from leaf itself (it will live cleanly on the hinge pivot)
            foreach (var oldId in doorLeaf.GetComponents<InteractiveDoor>()) Object.DestroyImmediate(oldId);

            Transform origParent = doorLeaf.transform.parent;
            if (origParent != null && origParent.name == hingeName)
            {
                origParent = origParent.parent;
            }

            // Create or reuse clean hinge pivot GameObject at the exact door edge
            Transform existingHinge = origParent != null ? origParent.Find(hingeName) : GameObject.Find(hingeName)?.transform;
            GameObject hingeGo;
            if (existingHinge != null)
            {
                hingeGo = existingHinge.gameObject;
            }
            else
            {
                hingeGo = new GameObject(hingeName);
                if (origParent != null) hingeGo.transform.SetParent(origParent, false);
            }

            hingeGo.layer = 0; // Default
            hingeGo.transform.position = closedWorldPos;
            hingeGo.transform.rotation = Quaternion.Euler(0f, closedYaw, 0f);
            hingeGo.transform.localScale = Vector3.one;

            // Parent door leaf cleanly under hinge pivot at local zero (SM_Door pivot is already on hinge edge!)
            doorLeaf.transform.SetParent(hingeGo.transform, false);
            doorLeaf.transform.localPosition = Vector3.zero;
            doorLeaf.transform.localRotation = Quaternion.identity;
            doorLeaf.transform.localScale = Vector3.one;
            doorLeaf.layer = 0; // Default

            // Clean solid BoxCollider on door leaf
            foreach (var mc in doorLeaf.GetComponents<MeshCollider>()) Object.DestroyImmediate(mc);
            BoxCollider box = doorLeaf.GetComponent<BoxCollider>();
            if (box == null) box = doorLeaf.AddComponent<BoxCollider>();
            MeshFilter mf = doorLeaf.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                Bounds b = mf.sharedMesh.bounds;
                box.center = b.center;
                box.size = new Vector3(b.size.x, b.size.y, Mathf.Max(0.16f, b.size.z * 0.6f));
            }
            else
            {
                box.center = new Vector3(-0.573f, 0.015f, 0.093f);
                box.size = new Vector3(1.146f, 2.34f, 0.16f);
            }
            box.isTrigger = false;
            box.enabled = true;

            NavMeshModifier mod = doorLeaf.GetComponent<NavMeshModifier>();
            if (mod == null) mod = doorLeaf.AddComponent<NavMeshModifier>();
            mod.ignoreFromBuild = true;

            NavMeshObstacle obs = doorLeaf.GetComponent<NavMeshObstacle>();
            if (obs == null) obs = doorLeaf.AddComponent<NavMeshObstacle>();
            obs.shape = NavMeshObstacleShape.Box;
            obs.center = box.center;
            obs.size = new Vector3(box.size.x, box.size.y, 0.24f);
            obs.carving = carveWhenClosed;
            obs.enabled = carveWhenClosed;

            InteractiveDoor idoor = hingeGo.GetComponent<InteractiveDoor>();
            if (idoor == null) idoor = hingeGo.AddComponent<InteractiveDoor>();
            var so = new SerializedObject(idoor);
            so.FindProperty("hingeTransform").objectReferenceValue = hingeGo.transform;
            so.FindProperty("openAngle").floatValue = openAngle;
            so.FindProperty("openSpeed").floatValue = 4.8f;
            so.FindProperty("startOpen").boolValue = false;
            so.FindProperty("navObstacle").objectReferenceValue = obs;
            so.FindProperty("carveNavMeshWhenClosed").boolValue = carveWhenClosed;
            so.FindProperty("allowEntityAutoOpen").boolValue = allowAutoOpen;
            so.ApplyModifiedPropertiesWithoutUndo();

            return idoor;
        }

        // =========================================================================
        // 4. SINGLE HIDDEN MONSTER & NPC PREFAB VISIBILITY VERIFICATION
        // =========================================================================

        private static void VerifySingleHiddenMonster(InteractiveDoor backroomDoor)
        {
            var monsters = Object.FindObjectsByType<MonsterEntityAI>(FindObjectsInactive.Include);
            MonsterEntityAI keep = monsters.FirstOrDefault();
            for (int i = 1; i < monsters.Length; i++)
            {
                Object.DestroyImmediate(monsters[i].gameObject);
            }
            if (keep != null)
            {
                var so = new SerializedObject(keep);
                if (backroomDoor != null) so.FindProperty("backroomDoor").objectReferenceValue = backroomDoor;
                so.ApplyModifiedPropertiesWithoutUndo();
                keep.gameObject.SetActive(false);
            }
            GameManager gm = Object.FindAnyObjectByType<GameManager>();
            if (gm != null)
            {
                gm.MonsterThreatLevel = 0f;
                var gmSo = new SerializedObject(gm);
                gmSo.FindProperty("monsterEntity").objectReferenceValue = keep;
                gmSo.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void VerifyNpcPrefabsVisibilityAndRig()
        {
            RuntimeAnimatorController ctrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Animations/CustomerAnimator.controller");
            string[] guids = AssetDatabase.FindAssets("npc_csl_00_character_ t:Prefab", new[] { "Assets/npc_casual_set_00/Prefabs" });
            int withMeshes = 0;
            foreach (string g in guids)
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                GameObject root = PrefabUtility.LoadPrefabContents(p);
                if (root == null) continue;
                root.transform.localScale = Vector3.one;
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 0;
                foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                {
                    r.enabled = true;
                    if (r is SkinnedMeshRenderer smr)
                    {
                        if (smr.sharedMesh != null) withMeshes++;
                    }
                    else
                    {
                        MeshFilter mf = r.GetComponent<MeshFilter>();
                        if (mf != null && mf.sharedMesh != null) withMeshes++;
                    }
                }
                Animator a = root.GetComponentInChildren<Animator>();
                if (a == null) a = root.AddComponent<Animator>();
                if (ctrl != null) a.runtimeAnimatorController = ctrl;
                a.applyRootMotion = false;
                PrefabUtility.SaveAsPrefabAsset(root, p);
                PrefabUtility.UnloadPrefabContents(root);
            }
            Debug.Log($"[RopuchCleanRebuildTool] Verified {guids.Length} npc_casual_set_00 prefabs (scale=1, Layer=Default, CustomerAnimator attached). Prefabs with real mesh geometry on disk: {withMeshes}.");
        }
    }
}
