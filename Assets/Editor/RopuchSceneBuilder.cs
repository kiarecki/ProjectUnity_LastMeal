using System.Collections.Generic;
using System.IO;
using RopuchNightShift;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

public static class RopuchSceneBuilder
{
    private const string DemoScenePath = "Assets/RetroStyleGames/GasStation/Scenes/FreeStore/GasStation_FreeStore_Demo_URP.unity";
    private const string TargetScenePath = "Assets/Scenes/RopuchNightShift.unity";
    private static TMP_FontAsset _polishDynamicFont;
    private static readonly Dictionary<string, Material> _cachedColorMats = new Dictionary<string, Material>();

    [MenuItem("Ropuch/Build Ropuch Night Shift Scene")]
    public static void BuildScene()
    {
        _cachedColorMats.Clear();
        EnsureLayerExists("CCTVOnly", 10);
        EnsurePolishDynamicTmpFont();
        UpgradeNpcMaterialsToUrp();

        if (!File.Exists(DemoScenePath))
        {
            Debug.LogError($"[RopuchSceneBuilder] Demo scene not found at {DemoScenePath}");
            return;
        }

        // Open demo scene and immediately save a fresh copy as RopuchNightShift.unity
        Scene scene = EditorSceneManager.OpenScene(DemoScenePath, OpenSceneMode.Single);
        EditorSceneManager.SaveScene(scene, TargetScenePath);
        scene = EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);

        CleanDemoOnlyObjects();
        ConfigureAtmosphereAndLighting();
        BuildStorefrontRopuchSign();
        BuildExteriorRoadAndForest();

        // Build Managers Root
        GameObject managersRoot = new GameObject("--- MANAGERS ---");
        managersRoot.AddComponent<ProceduralAudioBank>();
        GameManager gm = managersRoot.AddComponent<GameManager>();
        ChoreManager cm = managersRoot.AddComponent<ChoreManager>();
        CustomerSpawner spawner = managersRoot.AddComponent<CustomerSpawner>();

        // Player
        FirstPersonController fpc = BuildPlayer();

        // Store gameplay stations, backroom, freezer, chores
        BuildKitchenAndStoreStations(spawner, cm, out Transform[] knockPoints, out GameObject backroomSilhouette);
        GameObject[] forestSilhouettes = BuildForestSilhouettes();

        // Wire GameManager horror references
        var gmSo = new SerializedObject(gm);
        SetObjectArrayProp(gmSo, "windowKnockPoints", knockPoints);
        SetObjectArrayProp(gmSo, "forestShadowSilhouettes", forestSilhouettes);
        gmSo.FindProperty("backroomShadowSilhouette").objectReferenceValue = backroomSilhouette;
        gmSo.ApplyModifiedPropertiesWithoutUndo();

        // CCTV System at counter
        BuildCctvSystem();

        // Spawner waypoints & shuffled NPC pool
        WireCustomerSpawner(spawner);

        // Retro VHS HUD + End Screens + EventSystem (InputSystemUIInputModule)
        BuildHudAndEventSystem(gm);

        // Bake NavMesh across exterior road, doorway, and sales floor
        BakeNavigation();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, TargetScenePath);
        AddSceneToBuildSettings(TargetScenePath);
        AssetDatabase.SaveAssets();

        Debug.Log("[RopuchSceneBuilder] Successfully built and saved Assets/Scenes/RopuchNightShift.unity!");
    }

    private static void EnsureLayerExists(string layerName, int preferredSlot)
    {
        SerializedObject tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        SerializedProperty layers = tagManager.FindProperty("layers");
        for (int i = 0; i < layers.arraySize; i++)
        {
            if (layers.GetArrayElementAtIndex(i).stringValue == layerName) return;
        }
        if (preferredSlot < layers.arraySize && string.IsNullOrEmpty(layers.GetArrayElementAtIndex(preferredSlot).stringValue))
        {
            layers.GetArrayElementAtIndex(preferredSlot).stringValue = layerName;
            tagManager.ApplyModifiedProperties();
            return;
        }
        for (int i = 8; i < layers.arraySize; i++)
        {
            if (string.IsNullOrEmpty(layers.GetArrayElementAtIndex(i).stringValue))
            {
                layers.GetArrayElementAtIndex(i).stringValue = layerName;
                tagManager.ApplyModifiedProperties();
                return;
            }
        }
    }

    private static void UpgradeNpcMaterialsToUrp()
    {
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null)
        {
            Debug.LogWarning("[RopuchSceneBuilder] URP Lit shader not found.");
            return;
        }

        string[] guids = AssetDatabase.FindAssets("t:Material", new[] { "Assets/npc_casual_set_00" });
        int count = 0;
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null || mat.shader == null) continue;
            if (mat.shader.name == "Standard")
            {
                Texture mainTex = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
                Color col = mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white;
                Texture bump = mat.HasProperty("_BumpMap") ? mat.GetTexture("_BumpMap") : null;
                float bumpScale = mat.HasProperty("_BumpScale") ? mat.GetFloat("_BumpScale") : 1f;
                Texture met = mat.HasProperty("_MetallicGlossMap") ? mat.GetTexture("_MetallicGlossMap") : null;
                float metallic = mat.HasProperty("_Metallic") ? mat.GetFloat("_Metallic") : 0f;
                float smoothness = mat.HasProperty("_Glossiness") ? mat.GetFloat("_Glossiness") : 0.28f;
                float cutoff = mat.HasProperty("_Cutoff") ? mat.GetFloat("_Cutoff") : 0.5f;
                bool alphaTest = mat.IsKeywordEnabled("_ALPHATEST_ON");

                mat.shader = urpLit;
                mat.SetTexture("_BaseMap", mainTex);
                mat.SetColor("_BaseColor", col);
                if (bump != null)
                {
                    mat.SetTexture("_BumpMap", bump);
                    mat.SetFloat("_BumpScale", bumpScale);
                    mat.EnableKeyword("_NORMALMAP");
                }
                if (met != null)
                {
                    mat.SetTexture("_MetallicGlossMap", met);
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                }
                mat.SetFloat("_Metallic", metallic);
                mat.SetFloat("_Smoothness", smoothness);
                if (alphaTest)
                {
                    mat.SetFloat("_AlphaClip", 1f);
                    mat.SetFloat("_Cutoff", cutoff);
                    mat.EnableKeyword("_ALPHATEST_ON");
                    mat.renderQueue = (int)RenderQueue.AlphaTest;
                }
                EditorUtility.SetDirty(mat);
                count++;
            }
        }
        if (count > 0)
        {
            AssetDatabase.SaveAssets();
            Debug.Log($"[RopuchSceneBuilder] Upgraded {count} NPC materials to URP/Lit.");
        }
    }

    private static void CleanDemoOnlyObjects()
    {
        GameObject demoCam = GameObject.Find("Camera | Store Front");
        if (demoCam != null) Object.DestroyImmediate(demoCam);

        GameObject oldTrees = GameObject.Find("Trees");
        if (oldTrees != null) Object.DestroyImmediate(oldTrees);

        // Expand plain ground so forest and road rest cleanly at Y=0
        GameObject ground = GameObject.Find("Ground | Plain");
        if (ground != null)
        {
            ground.transform.position = new Vector3(2.5f, -0.02f, 12f);
            ground.transform.localScale = new Vector3(16f, 1f, 16f);
            Renderer gr = ground.GetComponent<Renderer>();
            if (gr != null)
            {
                Material darkEarth = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                darkEarth.SetColor("_BaseColor", new Color(0.05f, 0.06f, 0.045f));
                darkEarth.SetFloat("_Smoothness", 0.08f);
                SaveMaterialAsset(darkEarth, "Assets/Materials/M_Ropuch_Ground.mat");
                gr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/M_Ropuch_Ground.mat");
            }
        }

        // Disable door-leaf colliders and mark doors ignored by NavMesh so NPCs walk smoothly through entrances
        foreach (string doorName in new[] { "SM_Door.002", "SM_Door", "SM_Door.002 (1)" })
        {
            GameObject door = GameObject.Find(doorName);
            if (door == null) continue;
            foreach (Collider c in door.GetComponentsInChildren<Collider>(true))
            {
                c.enabled = false;
            }
            var mod = door.GetComponent<NavMeshModifier>() ?? door.AddComponent<NavMeshModifier>();
            mod.ignoreFromBuild = true;
        }
    }

    private static void ConfigureAtmosphereAndLighting()
    {
        Material nightSky = AssetDatabase.LoadAssetAtPath<Material>("Assets/RetroStyleGames/GasStation/Settings/NightSky/M_RSG_Sky_Night.mat");
        if (nightSky != null) RenderSettings.skybox = nightSky;

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.028f, 0.04f, 0.045f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.02f, 0.04f, 0.045f);
        RenderSettings.fogDensity = 0.048f;

        // Add LightFlicker to existing interior lights and tune cold fluorescent tint
        Light[] allLights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
        foreach (Light l in allLights)
        {
            if (l.type == LightType.Directional)
            {
                l.intensity = 0.07f;
                l.color = new Color(0.35f, 0.45f, 0.65f);
                continue;
            }

            Vector3 p = l.transform.position;
            bool insideStore = p.x > -3.5f && p.x < 8.5f && p.z > 11.5f && p.z < 22.5f && p.y < 3.5f;
            if (insideStore)
            {
                // Cold fluorescent greenish-white inside sales floor, warmer near counter
                bool nearCounter = p.x > 3.5f && p.z < 16f;
                l.color = nearCounter ? new Color(1.0f, 0.90f, 0.76f) : new Color(0.80f, 0.97f, 0.87f);
                l.intensity = Mathf.Clamp(l.intensity, 1.3f, 2.4f);

                if (l.GetComponent<LightFlicker>() == null)
                {
                    LightFlicker lf = l.gameObject.AddComponent<LightFlicker>();
                    var so = new SerializedObject(lf);
                    so.FindProperty("baseIntensity").floatValue = l.intensity;
                    so.FindProperty("baseFlickerChance").floatValue = 0.035f;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }
        }

        // Dedicated dim flickering backroom light
        GameObject backLightObj = new GameObject("Backroom_FlickerLight");
        backLightObj.transform.position = new Vector3(6.4f, 2.85f, 18.7f);
        Light backLight = backLightObj.AddComponent<Light>();
        backLight.type = LightType.Point;
        backLight.range = 7.5f;
        backLight.intensity = 1.25f;
        backLight.color = new Color(0.70f, 0.88f, 0.75f);
        LightFlicker blf = backLightObj.AddComponent<LightFlicker>();
        var blfSo = new SerializedObject(blf);
        blfSo.FindProperty("baseIntensity").floatValue = 1.25f;
        blfSo.FindProperty("minIntensityRatio").floatValue = 0.08f;
        blfSo.FindProperty("baseFlickerChance").floatValue = 0.16f;
        blfSo.FindProperty("alwaysDimBackroom").boolValue = true;
        blfSo.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void BuildStorefrontRopuchSign()
    {
        GameObject signRoot = new GameObject("ROPUCH_NeonSign");
        signRoot.transform.position = new Vector3(2.5f, 3.68f, 11.42f);

        // Dark backing board
        GameObject board = GameObject.CreatePrimitive(PrimitiveType.Cube);
        board.name = "SignBoard";
        board.transform.SetParent(signRoot.transform, false);
        board.transform.localScale = new Vector3(4.2f, 0.95f, 0.14f);
        Renderer br = board.GetComponent<Renderer>();
        if (br != null)
        {
            Material m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", new Color(0.04f, 0.08f, 0.05f));
            SaveMaterialAsset(m, "Assets/Materials/M_Ropuch_SignBoard.mat");
            br.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/M_Ropuch_SignBoard.mat");
        }

        // 3D TextMeshPro "ROPUCH" with fluorescent green glow
        GameObject textObj = new GameObject("ROPUCH_Text3D");
        textObj.transform.SetParent(signRoot.transform, false);
        textObj.transform.localPosition = new Vector3(0f, 0f, -0.09f);
        TextMeshPro tmp = textObj.AddComponent<TextMeshPro>();
        if (_polishDynamicFont != null) tmp.font = _polishDynamicFont;
        tmp.text = "ROPUCH";
        tmp.fontSize = 6.2f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = new Color(0.32f, 1.0f, 0.45f, 1f);
        tmp.rectTransform.sizeDelta = new Vector2(4.0f, 0.9f);

        // Subtle green neon glow light casting onto the front pavement
        GameObject neonLightObj = new GameObject("RopuchNeonGlow");
        neonLightObj.transform.SetParent(signRoot.transform, false);
        neonLightObj.transform.localPosition = new Vector3(0f, -0.25f, -0.65f);
        Light neonLight = neonLightObj.AddComponent<Light>();
        neonLight.type = LightType.Point;
        neonLight.color = new Color(0.22f, 1.0f, 0.42f);
        neonLight.intensity = 2.6f;
        neonLight.range = 8.5f;
        neonLightObj.AddComponent<LightFlicker>();
    }

    private static void BuildExteriorRoadAndForest()
    {
        GameObject envRoot = new GameObject("--- EXTERIOR ENVIRONMENT ---");

        // Asphalt road running past the front of the store (Z = 4.2)
        Material roadMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        roadMat.SetColor("_BaseColor", new Color(0.06f, 0.065f, 0.07f));
        roadMat.SetFloat("_Smoothness", 0.18f);
        SaveMaterialAsset(roadMat, "Assets/Materials/M_Ropuch_Asphalt.mat");
        Material sharedRoadMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/M_Ropuch_Asphalt.mat");

        GameObject road = GameObject.CreatePrimitive(PrimitiveType.Cube);
        road.name = "AsphaltRoad";
        road.transform.SetParent(envRoot.transform, false);
        road.transform.position = new Vector3(2.5f, -0.005f, 4.2f);
        road.transform.localScale = new Vector3(110f, 0.04f, 6.8f);
        road.GetComponent<Renderer>().sharedMaterial = sharedRoadMat;

        // Dashed white/amber road center line
        Material stripeMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        stripeMat.SetColor("_BaseColor", new Color(0.65f, 0.62f, 0.45f));
        SaveMaterialAsset(stripeMat, "Assets/Materials/M_Ropuch_RoadStripe.mat");
        Material sharedStripeMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/M_Ropuch_RoadStripe.mat");

        for (float x = -48f; x <= 52f; x += 5.5f)
        {
            GameObject stripe = GameObject.CreatePrimitive(PrimitiveType.Cube);
            stripe.name = "RoadStripe";
            Object.DestroyImmediate(stripe.GetComponent<Collider>());
            stripe.transform.SetParent(envRoot.transform, false);
            stripe.transform.position = new Vector3(x, 0.018f, 4.2f);
            stripe.transform.localScale = new Vector3(2.4f, 0.01f, 0.16f);
            stripe.GetComponent<Renderer>().sharedMaterial = sharedStripeMat;
        }

        // Roadside streetlamps using P_RSG_Lamp prefab + flickering spot lights
        GameObject lampPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/RetroStyleGames/GasStation/Prefabs/P_RSG_Lamp.prefab");
        float[] lampXs = { -16f, -5.5f, 10.5f, 22f };
        foreach (float lx in lampXs)
        {
            GameObject lampObj;
            if (lampPrefab != null)
            {
                lampObj = (GameObject)PrefabUtility.InstantiatePrefab(lampPrefab);
                lampObj.name = $"StreetLamp_{lx}";
                lampObj.transform.SetParent(envRoot.transform, false);
                lampObj.transform.position = new Vector3(lx, 0f, 8.2f);
                lampObj.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            }
            else
            {
                lampObj = new GameObject($"StreetLamp_{lx}");
                lampObj.transform.SetParent(envRoot.transform, false);
                lampObj.transform.position = new Vector3(lx, 0f, 8.2f);
            }

            GameObject spotGo = new GameObject("StreetLampSpot");
            spotGo.transform.SetParent(lampObj.transform, false);
            spotGo.transform.localPosition = new Vector3(0f, 4.1f, 0f);
            spotGo.transform.rotation = Quaternion.Euler(78f, 0f, 0f);
            Light spot = spotGo.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.spotAngle = 82f;
            spot.range = 15f;
            spot.intensity = 4.5f;
            spot.color = new Color(0.95f, 0.82f, 0.56f);
            spotGo.AddComponent<LightFlicker>();
        }

        // Parked weathered car & supply crates beside store
        BuildParkedCarProp(envRoot.transform, new Vector3(-9.2f, 0f, 9.2f));

        // Dense Forst Conifer Forest surrounding the store (strictly outside building/pavement bounds)
        string[] coniferPaths =
        {
            "Assets/Forst/Conifers [BOTD]/Render Pipeline Support/URP/Prefabs/PF Conifer Tall BOTD URP.prefab",
            "Assets/Forst/Conifers [BOTD]/Render Pipeline Support/URP/Prefabs/PF Conifer Medium BOTD URP.prefab",
            "Assets/Forst/Conifers [BOTD]/Render Pipeline Support/URP/Prefabs/PF Conifer Small BOTD URP.prefab",
            "Assets/Forst/Conifers [BOTD]/Render Pipeline Support/URP/Prefabs/PF Conifer Bare BOTD URP.prefab"
        };
        List<GameObject> treePrefabs = new List<GameObject>();
        foreach (string p in coniferPaths)
        {
            GameObject tp = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            if (tp != null) treePrefabs.Add(tp);
        }

        GameObject forestRoot = new GameObject("Forst_DenseWoods");
        forestRoot.transform.SetParent(envRoot.transform, false);

        if (treePrefabs.Count > 0)
        {
            Random.InitState(1337);
            // West, East, and Back forest wrap
            PlaceForestRing(forestRoot.transform, treePrefabs, -36f, -6.4f, 9.2f, 44f, 48);
            PlaceForestRing(forestRoot.transform, treePrefabs, 11.4f, 40f, 9.2f, 44f, 48);
            PlaceForestRing(forestRoot.transform, treePrefabs, -12f, 18f, 26.2f, 48f, 46);
            // Across the road south treeline
            PlaceForestRing(forestRoot.transform, treePrefabs, -40f, 44f, -24f, -1.2f, 60);
        }
        else
        {
            Debug.LogWarning("[RopuchSceneBuilder] No Forst URP conifer prefabs found.");
        }
    }

    private static void PlaceForestRing(Transform parent, List<GameObject> prefabs, float minX, float maxX, float minZ, float maxZ, int count)
    {
        for (int i = 0; i < count; i++)
        {
            float x = Random.Range(minX, maxX);
            float z = Random.Range(minZ, maxZ);

            // Strict store + pavement + road exclusion check
            if (x > -6.0f && x < 11.0f && z > 8.5f && z < 25.0f) continue;
            if (z > 0.2f && z < 8.4f) continue;

            GameObject prefab = prefabs[Random.Range(0, prefabs.Count)];
            GameObject tree = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            tree.transform.SetParent(parent, false);
            tree.transform.position = new Vector3(x, 0f, z);
            tree.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            float s = Random.Range(0.85f, 1.25f);
            tree.transform.localScale = Vector3.one * s;
        }
    }

    private static void BuildParkedCarProp(Transform parent, Vector3 pos)
    {
        GameObject car = new GameObject("ParkedCar_OldSedan");
        car.transform.SetParent(parent, false);
        car.transform.position = pos;
        car.transform.rotation = Quaternion.Euler(0f, 14f, 0f);

        Material carMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        carMat.SetColor("_BaseColor", new Color(0.11f, 0.13f, 0.14f));
        carMat.SetFloat("_Smoothness", 0.55f);
        SaveMaterialAsset(carMat, "Assets/Materials/M_Ropuch_Car.mat");
        Material sharedCarMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/M_Ropuch_Car.mat");

        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        body.transform.SetParent(car.transform, false);
        body.transform.localPosition = new Vector3(0f, 0.52f, 0f);
        body.transform.localScale = new Vector3(1.85f, 0.65f, 4.1f);
        body.GetComponent<Renderer>().sharedMaterial = sharedCarMat;

        GameObject cabin = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cabin.transform.SetParent(car.transform, false);
        cabin.transform.localPosition = new Vector3(0f, 1.05f, -0.15f);
        cabin.transform.localScale = new Vector3(1.6f, 0.55f, 2.0f);
        cabin.GetComponent<Renderer>().sharedMaterial = sharedCarMat;
    }

    private static FirstPersonController BuildPlayer()
    {
        GameObject player = new GameObject("Player");
        player.tag = "Player";
        player.transform.position = new Vector3(6.35f, 0.05f, 14.05f);
        player.transform.rotation = Quaternion.Euler(0f, -90f, 0f); // Facing counter & store floor

        CharacterController cc = player.AddComponent<CharacterController>();
        cc.height = 1.75f;
        cc.radius = 0.28f;
        cc.center = new Vector3(0f, 0.88f, 0f);
        cc.stepOffset = 0.35f;

        GameObject camPivot = new GameObject("CameraPivot");
        camPivot.transform.SetParent(player.transform, false);
        camPivot.transform.localPosition = new Vector3(0f, 1.56f, 0f);

        GameObject camObj = new GameObject("Main Camera");
        camObj.tag = "MainCamera";
        camObj.transform.SetParent(camPivot.transform, false);
        Camera cam = camObj.AddComponent<Camera>();
        cam.nearClipPlane = 0.06f;
        cam.farClipPlane = 120f;
        camObj.AddComponent<AudioListener>();

        int cctvLayer = LayerMask.NameToLayer("CCTVOnly");
        if (cctvLayer >= 0) cam.cullingMask &= ~(1 << cctvLayer);

        // Player Flashlight
        GameObject flashObj = new GameObject("Flashlight");
        flashObj.transform.SetParent(camObj.transform, false);
        flashObj.transform.localPosition = new Vector3(0.18f, -0.12f, 0.2f);
        Light flash = flashObj.AddComponent<Light>();
        flash.type = LightType.Spot;
        flash.spotAngle = 48f;
        flash.innerSpotAngle = 24f;
        flash.range = 24f;
        flash.intensity = 3.8f;
        flash.color = new Color(1.0f, 0.96f, 0.86f);

        FirstPersonController fpc = player.AddComponent<FirstPersonController>();
        var fpcSo = new SerializedObject(fpc);
        fpcSo.FindProperty("cameraPivot").objectReferenceValue = camPivot.transform;
        fpcSo.FindProperty("playerCamera").objectReferenceValue = cam;
        fpcSo.FindProperty("flashlight").objectReferenceValue = flash;
        fpcSo.ApplyModifiedPropertiesWithoutUndo();

        PlayerInteraction pi = player.AddComponent<PlayerInteraction>();
        var piSo = new SerializedObject(pi);
        piSo.FindProperty("playerCamera").objectReferenceValue = cam;
        piSo.ApplyModifiedPropertiesWithoutUndo();

        return fpc;
    }

    private static void BuildKitchenAndStoreStations(
        CustomerSpawner spawner,
        ChoreManager choreManager,
        out Transform[] knockPoints,
        out GameObject backroomSilhouette)
    {
        GameObject stationsRoot = new GameObject("--- STORE STATIONS & CHORES ---");

        // 1. Kitchen Prep Appliances behind counter
        CreateCookingStation(stationsRoot.transform, "Station_DeepFryer", new Vector3(7.35f, 0f, 13.55f), CookingStation.ApplianceType.Fryer, new Color(0.55f, 0.58f, 0.62f));
        CreateCookingStation(stationsRoot.transform, "Station_RollerGrill", new Vector3(7.35f, 0f, 14.45f), CookingStation.ApplianceType.RollerGrill, new Color(0.65f, 0.32f, 0.25f));

        // 2. Raw ingredients & cold drinks (leaving wide aisle around front of counter)
        CreatePickupStation(stationsRoot.transform, "Pickup_RawFries", new Vector3(7.35f, 0.45f, 12.65f), new Vector3(0.65f, 0.9f, 0.55f),
            CarriedItemType.RawFries, "Weź", new Color(0.82f, 0.72f, 0.35f), "FRYTKI (SUR.)");
        CreatePickupStation(stationsRoot.transform, "Pickup_RawHotDog", new Vector3(6.55f, 0.45f, 12.65f), new Vector3(0.65f, 0.9f, 0.55f),
            CarriedItemType.RawHotDog, "Weź", new Color(0.75f, 0.42f, 0.38f), "HOT-DOG (SUR.)");
        CreatePickupStation(stationsRoot.transform, "Pickup_SodaCooler", new Vector3(3.95f, 0.85f, 12.60f), new Vector3(0.85f, 1.7f, 0.65f),
            CarriedItemType.Soda, "Weź z lodówki", new Color(0.15f, 0.55f, 0.32f), "NAPOJE");

        // 3. Mop & Bucket corner + Kitchen Trash Bin
        CreateMopCorner(stationsRoot.transform, new Vector3(6.55f, 0f, 14.90f));
        TrashBinStation trashBin = CreateTrashBin(stationsRoot.transform, new Vector3(5.80f, 0f, 14.90f));

        // 4. Refuse service button on the counter
        GameObject refuseBtn = CreateLabeledBox(stationsRoot.transform, "Counter_RefuseBell", new Vector3(5.05f, 1.04f, 13.82f),
            new Vector3(0.24f, 0.08f, 0.24f), new Color(0.85f, 0.12f, 0.12f), "ODMÓW");
        RefuseBellInteractable rbi = refuseBtn.AddComponent<RefuseBellInteractable>();
        var rbiSo = new SerializedObject(rbi);
        rbiSo.FindProperty("spawner").objectReferenceValue = spawner;
        rbiSo.ApplyModifiedPropertiesWithoutUndo();

        // 5. Dark Backroom & Walk-In Freezer (Z > 16.5, X > 4.2)
        GameObject backroomTriggerObj = new GameObject("Backroom_TensionZone");
        backroomTriggerObj.transform.SetParent(stationsRoot.transform, false);
        backroomTriggerObj.transform.position = new Vector3(6.2f, 1.5f, 19.0f);
        BoxCollider bt = backroomTriggerObj.AddComponent<BoxCollider>();
        bt.isTrigger = true;
        bt.size = new Vector3(3.8f, 3.0f, 5.2f);
        backroomTriggerObj.AddComponent<BackroomTrigger>();

        // Supply Boxes on backroom shelf
        CreatePickupStation(stationsRoot.transform, "Backroom_SupplyBoxes", new Vector3(7.35f, 0.65f, 17.55f), new Vector3(0.85f, 1.3f, 1.4f),
            CarriedItemType.SupplyBox, "Weź", new Color(0.58f, 0.43f, 0.25f), "KARTONY TOWARU");

        // Walk-In Freezer (far backroom corner)
        BuildWalkInFreezer(stationsRoot.transform, new Vector3(7.15f, 0f, 20.65f));

        // Creepy shadow silhouette lurking in backroom corner
        backroomSilhouette = BuildShadowFigure(stationsRoot.transform, "Backroom_ShadowEntity", new Vector3(7.55f, 0f, 21.45f), 195f);

        // 6. Floor Spill Spots (sales floor)
        SpillSpot[] spills =
        {
            CreateSpillSpot(stationsRoot.transform, "Spill_Entrance", new Vector3(-0.35f, 0.02f, 13.8f)),
            CreateSpillSpot(stationsRoot.transform, "Spill_MainAisle", new Vector3(1.55f, 0.02f, 14.0f)),
            CreateSpillSpot(stationsRoot.transform, "Spill_BackAisle", new Vector3(1.1f, 0.02f, 17.0f)),
            CreateSpillSpot(stationsRoot.transform, "Spill_NearBackroom", new Vector3(3.3f, 0.02f, 17.2f))
        };

        // 7. Restock Shelves
        RestockShelf[] shelves =
        {
            CreateRestockShelf(stationsRoot.transform, "Restock_Shelf_A", new Vector3(-0.06f, 0.95f, 15.1f)),
            CreateRestockShelf(stationsRoot.transform, "Restock_Shelf_B", new Vector3(2.35f, 0.95f, 15.1f)),
            CreateRestockShelf(stationsRoot.transform, "Restock_Shelf_C", new Vector3(0.31f, 0.95f, 17.95f))
        };

        // 8. Exterior Dumpster behind store
        GameObject dumpster = CreateLabeledBox(stationsRoot.transform, "Exterior_Dumpster", new Vector3(2.85f, 0.55f, 24.4f),
            new Vector3(1.55f, 1.1f, 1.05f), new Color(0.14f, 0.24f, 0.16f), "KONTENER");
        dumpster.AddComponent<DumpsterStation>();

        // Wire ChoreManager
        var cmSo = new SerializedObject(choreManager);
        SetObjectArrayProp(cmSo, "spillSpots", spills);
        SetObjectArrayProp(cmSo, "restockShelves", shelves);
        cmSo.FindProperty("trashBin").objectReferenceValue = trashBin;
        cmSo.ApplyModifiedPropertiesWithoutUndo();

        // 9. Window Knock Points for spatial horror cues
        GameObject kp1 = new GameObject("WindowKnockPoint_Front");
        kp1.transform.SetParent(stationsRoot.transform, false);
        kp1.transform.position = new Vector3(4.5f, 1.4f, 11.7f);
        GameObject kp2 = new GameObject("WindowKnockPoint_Side");
        kp2.transform.SetParent(stationsRoot.transform, false);
        kp2.transform.position = new Vector3(8.2f, 1.4f, 14.0f);
        knockPoints = new[] { kp1.transform, kp2.transform };
    }

    private static void CreateCookingStation(Transform parent, string objName, Vector3 pos, CookingStation.ApplianceType type, Color color)
    {
        string labelStr = type == CookingStation.ApplianceType.Fryer ? "FRYTKOWNICA" : "GRILL";
        GameObject go = CreateLabeledBox(parent, objName, pos + new Vector3(0f, 0.48f, 0f), new Vector3(0.85f, 0.96f, 0.85f), color, labelStr);

        GameObject statusObj = new GameObject("StatusText");
        statusObj.transform.SetParent(go.transform, false);
        statusObj.transform.localPosition = new Vector3(-0.55f, 0.72f, 0f);
        statusObj.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
        TextMeshPro tmp = statusObj.AddComponent<TextMeshPro>();
        if (_polishDynamicFont != null) tmp.font = _polishDynamicFont;
        tmp.fontSize = 2.0f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.white;
        tmp.rectTransform.sizeDelta = new Vector2(1.2f, 0.4f);

        GameObject lightObj = new GameObject("StatusLight");
        lightObj.transform.SetParent(go.transform, false);
        lightObj.transform.localPosition = new Vector3(-0.35f, 0.65f, 0f);
        Light l = lightObj.AddComponent<Light>();
        l.type = LightType.Point;
        l.range = 2.2f;
        l.intensity = 0.85f;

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

    private static void CreatePickupStation(Transform parent, string objName, Vector3 pos, Vector3 size,
        CarriedItemType item, string verb, Color color, string label, bool isTainted = false)
    {
        GameObject go = CreateLabeledBox(parent, objName, pos, size, color, label);
        ItemPickupStation ips = go.AddComponent<ItemPickupStation>();
        var so = new SerializedObject(ips);
        so.FindProperty("itemToGive").enumValueIndex = (int)item;
        so.FindProperty("actionVerb").stringValue = verb;
        so.FindProperty("isTaintedFreezer").boolValue = isTainted;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void CreateMopCorner(Transform parent, Vector3 pos)
    {
        GameObject root = new GameObject("MopCorner");
        root.transform.SetParent(parent, false);
        root.transform.position = pos;

        GameObject bucket = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        bucket.transform.SetParent(root.transform, false);
        bucket.transform.localPosition = new Vector3(0f, 0.22f, 0f);
        bucket.transform.localScale = new Vector3(0.4f, 0.22f, 0.4f);
        ApplyMaterialColor(bucket, new Color(0.2f, 0.45f, 0.72f));

        GameObject stick = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        stick.transform.SetParent(root.transform, false);
        stick.transform.localPosition = new Vector3(0f, 0.75f, 0f);
        stick.transform.localScale = new Vector3(0.05f, 0.65f, 0.05f);
        ApplyMaterialColor(stick, new Color(0.55f, 0.38f, 0.2f));

        BoxCollider col = root.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 0.65f, 0f);
        col.size = new Vector3(0.6f, 1.3f, 0.6f);

        ItemPickupStation ips = root.AddComponent<ItemPickupStation>();
        var so = new SerializedObject(ips);
        so.FindProperty("itemToGive").enumValueIndex = (int)CarriedItemType.Mop;
        so.FindProperty("actionVerb").stringValue = "Weź";
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static TrashBinStation CreateTrashBin(Transform parent, Vector3 pos)
    {
        GameObject bin = CreateLabeledBox(parent, "Kitchen_TrashBin", pos + new Vector3(0f, 0.38f, 0f),
            new Vector3(0.48f, 0.76f, 0.48f), new Color(0.18f, 0.2f, 0.22f), "KOSZ");

        GameObject bag = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        bag.name = "FullTrashBagVisual";
        Object.DestroyImmediate(bag.GetComponent<Collider>());
        bag.transform.SetParent(bin.transform, false);
        bag.transform.localPosition = new Vector3(0f, 0.48f, 0f);
        bag.transform.localScale = new Vector3(0.85f, 0.65f, 0.85f);
        ApplyMaterialColor(bag, new Color(0.06f, 0.06f, 0.07f));
        bag.SetActive(false);

        TrashBinStation tbs = bin.AddComponent<TrashBinStation>();
        var so = new SerializedObject(tbs);
        so.FindProperty("fullBagVisual").objectReferenceValue = bag;
        so.ApplyModifiedPropertiesWithoutUndo();
        return tbs;
    }

    private static void BuildWalkInFreezer(Transform parent, Vector3 pos)
    {
        GameObject freezerRoot = new GameObject("WalkInFreezer");
        freezerRoot.transform.SetParent(parent, false);
        freezerRoot.transform.position = pos;

        // Cold metal freezer chest/alcove
        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        body.name = "FreezerChest";
        body.transform.SetParent(freezerRoot.transform, false);
        body.transform.localPosition = new Vector3(0f, 0.48f, 0f);
        body.transform.localScale = new Vector3(1.25f, 0.96f, 1.55f);
        ApplyMaterialColor(body, new Color(0.45f, 0.52f, 0.58f));

        // Glowing crimson tainted meat inside the freezer
        GameObject meat = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        meat.name = "TaintedMeat_Visual";
        meat.transform.SetParent(freezerRoot.transform, false);
        meat.transform.localPosition = new Vector3(-0.22f, 1.02f, 0.1f);
        meat.transform.localScale = new Vector3(0.42f, 0.24f, 0.38f);
        Material meatMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        meatMat.SetColor("_BaseColor", new Color(0.38f, 0.03f, 0.04f));
        meatMat.EnableKeyword("_EMISSION");
        meatMat.SetColor("_EmissionColor", new Color(0.45f, 0.03f, 0.03f));
        SaveMaterialAsset(meatMat, "Assets/Materials/M_Ropuch_TaintedMeat.mat");
        meat.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/M_Ropuch_TaintedMeat.mat");

        GameObject freezerLightObj = new GameObject("FreezerColdLight");
        freezerLightObj.transform.SetParent(freezerRoot.transform, false);
        freezerLightObj.transform.localPosition = new Vector3(-0.35f, 1.5f, 0f);
        Light fl = freezerLightObj.AddComponent<Light>();
        fl.type = LightType.Point;
        fl.range = 3.5f;
        fl.intensity = 1.1f;
        fl.color = new Color(0.55f, 0.85f, 1.0f);

        ItemPickupStation ips = body.AddComponent<ItemPickupStation>();
        var so = new SerializedObject(ips);
        so.FindProperty("itemToGive").enumValueIndex = (int)CarriedItemType.TaintedMeat;
        so.FindProperty("actionVerb").stringValue = "Wyjmij z dna chłodni";
        so.FindProperty("isTaintedFreezer").boolValue = true;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static SpillSpot CreateSpillSpot(Transform parent, string objName, Vector3 pos)
    {
        GameObject root = new GameObject(objName);
        root.transform.SetParent(parent, false);
        root.transform.position = pos;

        GameObject puddle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Object.DestroyImmediate(puddle.GetComponent<Collider>());
        puddle.transform.SetParent(root.transform, false);
        puddle.transform.localScale = new Vector3(1.1f, 0.015f, 0.95f);
        ApplyMaterialColor(puddle, new Color(0.10f, 0.08f, 0.05f));

        BoxCollider col = root.AddComponent<BoxCollider>();
        col.isTrigger = true;
        col.size = new Vector3(1.15f, 0.35f, 1.0f);

        SpillSpot spot = root.AddComponent<SpillSpot>();
        var so = new SerializedObject(spot);
        so.FindProperty("visualRoot").objectReferenceValue = puddle;
        so.FindProperty("interactCollider").objectReferenceValue = col;
        so.ApplyModifiedPropertiesWithoutUndo();
        spot.SetDirty(false);
        return spot;
    }

    private static RestockShelf CreateRestockShelf(Transform parent, string objName, Vector3 pos)
    {
        GameObject root = new GameObject(objName);
        root.transform.SetParent(parent, false);
        root.transform.position = pos;

        BoxCollider col = root.AddComponent<BoxCollider>();
        col.isTrigger = true;
        col.size = new Vector3(1.2f, 1.4f, 0.85f);

        GameObject emptyTag = CreateTextLabel(root.transform, new Vector3(0f, 0.45f, 0f), "PUSTA PÓŁKA!", new Color(1f, 0.3f, 0.2f), 2.4f);
        GameObject stockedVisual = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(stockedVisual.GetComponent<Collider>());
        stockedVisual.transform.SetParent(root.transform, false);
        stockedVisual.transform.localPosition = new Vector3(0f, 0.1f, 0f);
        stockedVisual.transform.localScale = new Vector3(0.45f, 0.25f, 0.3f);
        ApplyMaterialColor(stockedVisual, new Color(0.62f, 0.45f, 0.26f));

        RestockShelf rs = root.AddComponent<RestockShelf>();
        var so = new SerializedObject(rs);
        so.FindProperty("emptyIndicator").objectReferenceValue = emptyTag;
        so.FindProperty("stockedProps").objectReferenceValue = stockedVisual;
        so.ApplyModifiedPropertiesWithoutUndo();
        rs.SetNeedsRestock(false);
        return rs;
    }

    private static GameObject[] BuildForestSilhouettes()
    {
        GameObject root = new GameObject("Forest_ShadowSilhouettes");
        return new[]
        {
            BuildShadowFigure(root.transform, "ForestShadow_West", new Vector3(-7.6f, 0f, 12.2f), 85f),
            BuildShadowFigure(root.transform, "ForestShadow_East", new Vector3(12.2f, 0f, 13.4f), -95f),
            BuildShadowFigure(root.transform, "ForestShadow_Road", new Vector3(1.5f, 0f, -1.8f), 0f)
        };
    }

    private static GameObject BuildShadowFigure(Transform parent, string objName, Vector3 pos, float yaw)
    {
        GameObject fig = new GameObject(objName);
        fig.transform.SetParent(parent, false);
        fig.transform.position = pos;
        fig.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

        Material shadowMat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        shadowMat.color = new Color(0.01f, 0.01f, 0.015f);
        SaveMaterialAsset(shadowMat, "Assets/Materials/M_Ropuch_Shadow.mat");
        Material sharedShadow = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/M_Ropuch_Shadow.mat");

        GameObject torso = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        Object.DestroyImmediate(torso.GetComponent<Collider>());
        torso.transform.SetParent(fig.transform, false);
        torso.transform.localPosition = new Vector3(0f, 1.05f, 0f);
        torso.transform.localScale = new Vector3(0.55f, 1.05f, 0.45f);
        torso.GetComponent<Renderer>().sharedMaterial = sharedShadow;

        Material eyeMat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        eyeMat.color = new Color(0.95f, 0.95f, 0.85f);
        SaveMaterialAsset(eyeMat, "Assets/Materials/M_Ropuch_ShadowEyes.mat");
        Material sharedEyes = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/M_Ropuch_ShadowEyes.mat");

        for (int s = -1; s <= 1; s += 2)
        {
            GameObject eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(eye.GetComponent<Collider>());
            eye.transform.SetParent(fig.transform, false);
            eye.transform.localPosition = new Vector3(s * 0.07f, 1.78f, 0.21f);
            eye.transform.localScale = Vector3.one * 0.045f;
            eye.GetComponent<Renderer>().sharedMaterial = sharedEyes;
        }

        fig.SetActive(false);
        return fig;
    }

    private static void BuildCctvSystem()
    {
        GameObject root = new GameObject("--- CCTV SYSTEM ---");

        // Counter Monitor Box at (5.12, 1.15, 13.32) facing +X toward player behind counter
        GameObject monitor = new GameObject("Counter_CCTV_Monitor");
        monitor.transform.SetParent(root.transform, false);
        monitor.transform.position = new Vector3(5.12f, 1.18f, 13.32f);
        monitor.transform.rotation = Quaternion.Euler(0f, -90f, 0f);

        GameObject casing = GameObject.CreatePrimitive(PrimitiveType.Cube);
        casing.transform.SetParent(monitor.transform, false);
        casing.transform.localScale = new Vector3(0.62f, 0.46f, 0.34f);
        ApplyMaterialColor(casing, new Color(0.14f, 0.15f, 0.16f));

        GameObject screen = GameObject.CreatePrimitive(PrimitiveType.Quad);
        screen.name = "CRT_Screen";
        Object.DestroyImmediate(screen.GetComponent<Collider>());
        screen.transform.SetParent(monitor.transform, false);
        screen.transform.localPosition = new Vector3(0f, 0.01f, -0.175f);
        screen.transform.localScale = new Vector3(0.54f, 0.38f, 1f);
        Material screenMat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        screenMat.color = Color.white;
        SaveMaterialAsset(screenMat, "Assets/Materials/M_Ropuch_CCTVScreen.mat");
        screen.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/M_Ropuch_CCTVScreen.mat");

        GameObject labelObj = CreateTextLabel(monitor.transform, new Vector3(0f, 0.27f, -0.17f), "● REC KAM 01", new Color(0.3f, 1f, 0.4f), 1.35f);
        TextMeshPro worldLabel = labelObj.GetComponent<TextMeshPro>();

        // 3 Security Cameras
        Camera cam1 = CreateSecurityCamera(root.transform, "CCTV_Cam01_Counter", new Vector3(5.65f, 2.55f, 15.25f), new Vector3(3.95f, 1.35f, 14.1f), 56f);
        Camera cam2 = CreateSecurityCamera(root.transform, "CCTV_Cam02_StoreAisle", new Vector3(-2.3f, 2.75f, 20.4f), new Vector3(1.0f, 0.9f, 13.2f), 68f);
        Camera cam3 = CreateSecurityCamera(root.transform, "CCTV_Cam03_ForestRoad", new Vector3(-2.8f, 3.35f, 11.1f), new Vector3(4.5f, 0.8f, 3.0f), 72f);

        CCTVMonitor cctv = monitor.AddComponent<CCTVMonitor>();
        var so = new SerializedObject(cctv);
        so.FindProperty("screenRenderer").objectReferenceValue = screen.GetComponent<Renderer>();
        so.FindProperty("worldCamLabel").objectReferenceValue = worldLabel;

        SerializedProperty feedsProp = so.FindProperty("feeds");
        feedsProp.arraySize = 3;
        feedsProp.GetArrayElementAtIndex(0).FindPropertyRelative("label").stringValue = "KAM 01 - LADA";
        feedsProp.GetArrayElementAtIndex(0).FindPropertyRelative("camera").objectReferenceValue = cam1;
        feedsProp.GetArrayElementAtIndex(1).FindPropertyRelative("label").stringValue = "KAM 02 - SKLEP";
        feedsProp.GetArrayElementAtIndex(1).FindPropertyRelative("camera").objectReferenceValue = cam2;
        feedsProp.GetArrayElementAtIndex(2).FindPropertyRelative("label").stringValue = "KAM 03 - LAS / DROGA";
        feedsProp.GetArrayElementAtIndex(2).FindPropertyRelative("camera").objectReferenceValue = cam3;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Camera CreateSecurityCamera(Transform parent, string camName, Vector3 pos, Vector3 lookTarget, float fov)
    {
        GameObject go = new GameObject(camName);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.LookAt(lookTarget);
        Camera cam = go.AddComponent<Camera>();
        cam.fieldOfView = fov;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 65f;
        cam.enabled = false;
        return cam;
    }

    private static void WireCustomerSpawner(CustomerSpawner spawner)
    {
        GameObject wpRoot = new GameObject("--- CUSTOMER WAYPOINTS ---");

        Transform spawnPt = CreateWaypoint(wpRoot.transform, "WP_CustomerSpawn", new Vector3(-11.5f, 0f, 6.2f));
        Transform counterPt = CreateWaypoint(wpRoot.transform, "WP_CounterStand", new Vector3(3.95f, 0f, 14.1f));
        Transform lookPt = CreateWaypoint(wpRoot.transform, "WP_CounterLookTarget", new Vector3(5.65f, 0f, 14.1f));
        Transform exitPt = CreateWaypoint(wpRoot.transform, "WP_CustomerExit", new Vector3(13.5f, 0f, 6.2f));

        // Load all 12 distinct human NPC character prefabs from Assets/npc_casual_set_00/Prefabs
        string[] guids = AssetDatabase.FindAssets("npc_csl_00_character_ t:Prefab", new[] { "Assets/npc_casual_set_00/Prefabs" });
        List<GameObject> roster = new List<GameObject>();
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject p = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (p != null) roster.Add(p);
        }

        var so = new SerializedObject(spawner);
        SetObjectArrayProp(so, "npcPrefabs", roster.ToArray());
        so.FindProperty("spawnPoint").objectReferenceValue = spawnPt;
        so.FindProperty("counterStandPoint").objectReferenceValue = counterPt;
        so.FindProperty("counterLookTarget").objectReferenceValue = lookPt;
        so.FindProperty("exitPoint").objectReferenceValue = exitPt;
        so.ApplyModifiedPropertiesWithoutUndo();

        Debug.Log($"[RopuchSceneBuilder] Loaded {roster.Count} unique NPC prefabs into CustomerSpawner.");
    }

    private static Transform CreateWaypoint(Transform parent, string wpName, Vector3 pos)
    {
        GameObject go = new GameObject(wpName);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        return go.transform;
    }

    private static void BuildHudAndEventSystem(GameManager gm)
    {
        // EventSystem using InputSystemUIInputModule (activeInputHandler == 1)
        GameObject esObj = new GameObject("EventSystem");
        esObj.AddComponent<EventSystem>();
        esObj.AddComponent<InputSystemUIInputModule>();

        // Canvas
        GameObject canvasObj = new GameObject("Ropuch_HUD_Canvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        canvasObj.AddComponent<GraphicRaycaster>();

        UIManager ui = canvasObj.AddComponent<UIManager>();

        // Horror Vignette & Static Overlay (behind HUD text)
        Image vignette = CreateUiPanel(canvasObj.transform, "HorrorVignette", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.15f, 0.0f, 0.0f, 0f));
        vignette.raycastTarget = false;

        GameObject staticGo = new GameObject("StaticNoiseOverlay");
        staticGo.transform.SetParent(canvasObj.transform, false);
        RectTransform staticRt = staticGo.AddComponent<RectTransform>();
        staticRt.anchorMin = Vector2.zero;
        staticRt.anchorMax = Vector2.one;
        staticRt.offsetMin = Vector2.zero;
        staticRt.offsetMax = Vector2.zero;
        RawImage staticImg = staticGo.AddComponent<RawImage>();
        staticImg.color = new Color(1f, 1f, 1f, 0f);
        staticImg.raycastTarget = false;
        staticGo.SetActive(false);

        // Top-right digital shift clock
        TextMeshProUGUI clockTxt = CreateUiText(canvasObj.transform, "ClockText", new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-220f, -45f), new Vector2(380f, 60f), "ROPUCH // 00:00", 34, TextAlignmentOptions.Right, new Color(0.38f, 1f, 0.52f));

        // Top-left Boss Warning bar + active chores
        Image firedBg = CreateUiPanel(canvasObj.transform, "FiredBarBg", new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(30f, -65f), new Vector2(330f, -45f), new Color(0.08f, 0.08f, 0.08f, 0.85f));
        Image firedFill = CreateUiPanel(firedBg.transform, "FiredFill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.85f, 0.65f, 0.15f));
        firedFill.type = Image.Type.Filled;
        firedFill.fillMethod = Image.FillMethod.Horizontal;
        firedFill.fillAmount = 0f;

        TextMeshProUGUI firedWarnTxt = CreateUiText(canvasObj.transform, "FiredWarningText", new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(195f, -32f), new Vector2(340f, 32f), "Niezadowolenie szefa: 0%", 18, TextAlignmentOptions.Left, Color.white);

        TextMeshProUGUI choresTxt = CreateUiText(canvasObj.transform, "ChoresText", new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(235f, -92f), new Vector2(420f, 34f), "Sklep czysty • Pilnuj kasy", 18, TextAlignmentOptions.Left, new Color(0.65f, 0.92f, 0.72f));

        // Bottom-left Held Item & Controls hint
        TextMeshProUGUI heldTxt = CreateUiText(canvasObj.transform, "HeldItemText", new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(240f, 75f), new Vector2(420f, 36f), "W rękach: Puste ręce", 22, TextAlignmentOptions.Left, new Color(0.92f, 0.95f, 0.88f));
        CreateUiText(canvasObj.transform, "ControlsHint", new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(290f, 36f), new Vector2(520f, 30f), "[WASD] Ruch | [E/LPM] Interakcja | [Q] Odmów | [F] Latarka | [PPM] Przybliż | [G] Upuść", 15, TextAlignmentOptions.Left, new Color(0.7f, 0.75f, 0.72f));

        // Center Crosshair & Prompt
        Image crosshair = CreateUiPanel(canvasObj.transform, "Crosshair", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(-4f, -4f), new Vector2(4f, 4f), new Color(1f, 1f, 1f, 0.65f));
        crosshair.raycastTarget = false;

        TextMeshProUGUI promptTxt = CreateUiText(canvasObj.transform, "PromptText", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -52f), new Vector2(680f, 72f), "", 23, TextAlignmentOptions.Center, new Color(0.95f, 1f, 0.92f));

        // Top-center Toast
        TextMeshProUGUI toastTxt = CreateUiText(canvasObj.transform, "ToastText", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -72f), new Vector2(880f, 48f), "", 22, TextAlignmentOptions.Center, new Color(1f, 0.82f, 0.38f));

        // Bottom-center Customer Dialogue Box
        Image dlgPanel = CreateUiPanel(canvasObj.transform, "DialoguePanel", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(-360f, 95f), new Vector2(360f, 225f), new Color(0.03f, 0.05f, 0.04f, 0.86f));
        TextMeshProUGUI dlgSpeaker = CreateUiText(dlgPanel.transform, "Speaker", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -22f), new Vector2(680f, 30f), "Klient", 20, TextAlignmentOptions.Left, new Color(0.45f, 1f, 0.58f));
        TextMeshProUGUI dlgBody = CreateUiText(dlgPanel.transform, "Body", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -12f), new Vector2(680f, 80f), "", 22, TextAlignmentOptions.TopLeft, Color.white);
        dlgPanel.gameObject.SetActive(false);

        // End Screens (Fired, Monster, Victory)
        GameObject firedPanel = BuildEndScreen(canvasObj.transform, "EndPanel_Fired", new Color(0.12f, 0.08f, 0.03f, 0.94f),
            "ZWOLNIONY / TERMINATION NOTICE", "Nocna zmiana zakończona dyscyplinarnie.", new Color(1f, 0.68f, 0.25f), out TextMeshProUGUI firedReasonTxt, ui);
        GameObject monsterPanel = BuildEndScreen(canvasObj.transform, "EndPanel_Monster", new Color(0.08f, 0.0f, 0.01f, 0.96f),
            "POŻARTY / CONSUMED", "Otworzyłeś drzwi temu, co czaiło się w lesie.", new Color(1f, 0.18f, 0.18f), out _, ui);
        GameObject victoryPanel = BuildEndScreen(canvasObj.transform, "EndPanel_Victory", new Color(0.03f, 0.10f, 0.06f, 0.94f),
            "06:00 — KONIEC ZMIANY", "Przetrwałeś nocną zmianę w Ropuchu. Słońce wschodzi nad lasem.", new Color(0.42f, 1f, 0.55f), out _, ui);

        // Wire UIManager fields
        var uiSo = new SerializedObject(ui);
        uiSo.FindProperty("clockText").objectReferenceValue = clockTxt;
        uiSo.FindProperty("firedFillBar").objectReferenceValue = firedFill;
        uiSo.FindProperty("firedWarningText").objectReferenceValue = firedWarnTxt;
        uiSo.FindProperty("choresText").objectReferenceValue = choresTxt;
        uiSo.FindProperty("heldItemText").objectReferenceValue = heldTxt;
        uiSo.FindProperty("promptText").objectReferenceValue = promptTxt;
        uiSo.FindProperty("crosshairImage").objectReferenceValue = crosshair;
        uiSo.FindProperty("dialoguePanel").objectReferenceValue = dlgPanel.gameObject;
        uiSo.FindProperty("dialogueSpeakerText").objectReferenceValue = dlgSpeaker;
        uiSo.FindProperty("dialogueBodyText").objectReferenceValue = dlgBody;
        uiSo.FindProperty("toastText").objectReferenceValue = toastTxt;
        uiSo.FindProperty("horrorVignetteImage").objectReferenceValue = vignette;
        uiSo.FindProperty("staticNoiseOverlay").objectReferenceValue = staticImg;
        uiSo.FindProperty("firedEndPanel").objectReferenceValue = firedPanel;
        uiSo.FindProperty("firedReasonText").objectReferenceValue = firedReasonTxt;
        uiSo.FindProperty("monsterEndPanel").objectReferenceValue = monsterPanel;
        uiSo.FindProperty("victoryEndPanel").objectReferenceValue = victoryPanel;
        uiSo.ApplyModifiedPropertiesWithoutUndo();
    }

    private static GameObject BuildEndScreen(Transform parent, string panelName, Color bgColor, string title, string subtitle,
        Color titleColor, out TextMeshProUGUI subTmp, UIManager ui)
    {
        Image panel = CreateUiPanel(parent, panelName, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, bgColor);
        CreateUiText(panel.transform, "Title", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 95f), new Vector2(980f, 90f), title, 52, TextAlignmentOptions.Center, titleColor);
        subTmp = CreateUiText(panel.transform, "Subtitle", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 10f), new Vector2(880f, 70f), subtitle, 26, TextAlignmentOptions.Center, Color.white);

        GameObject btnObj = new GameObject("RestartButton");
        btnObj.transform.SetParent(panel.transform, false);
        RectTransform brt = btnObj.AddComponent<RectTransform>();
        brt.anchorMin = new Vector2(0.5f, 0.5f);
        brt.anchorMax = new Vector2(0.5f, 0.5f);
        brt.anchoredPosition = new Vector2(0f, -95f);
        brt.sizeDelta = new Vector2(280f, 64f);
        Image btnImg = btnObj.AddComponent<Image>();
        btnImg.color = new Color(0.16f, 0.28f, 0.20f, 1f);
        Button btn = btnObj.AddComponent<Button>();
        UnityEventTools.AddPersistentListener(btn.onClick, ui.OnRestartClicked);

        CreateUiText(btnObj.transform, "BtnLabel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(260f, 54f), "RESTART ZMIANY", 24, TextAlignmentOptions.Center, Color.white);

        panel.gameObject.SetActive(false);
        return panel.gameObject;
    }

    private static void BakeNavigation()
    {
        // Configure Humanoid NavMesh agent settings for clean doorway passage (1.15m door width)
        Object navAsset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/NavMeshAreas.asset")[0];
        if (navAsset != null)
        {
            SerializedObject navSo = new SerializedObject(navAsset);
            SerializedProperty settings = navSo.FindProperty("m_Settings");
            if (settings != null && settings.arraySize > 0)
            {
                SerializedProperty s0 = settings.GetArrayElementAtIndex(0);
                s0.FindPropertyRelative("agentRadius").floatValue = 0.24f;
                s0.FindPropertyRelative("agentHeight").floatValue = 1.8f;
                s0.FindPropertyRelative("agentClimb").floatValue = 0.45f;
                s0.FindPropertyRelative("manualCellSize").intValue = 1;
                s0.FindPropertyRelative("cellSize").floatValue = 0.06f;
                navSo.ApplyModifiedProperties();
            }
        }

        GameObject navRoot = new GameObject("NavMeshSurface_Ropuch");
        NavMeshSurface surface = navRoot.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.All;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surface.overrideVoxelSize = true;
        surface.voxelSize = 0.06f;
        surface.BuildNavMesh();
        Debug.Log("[RopuchSceneBuilder] NavMesh baked cleanly.");
    }

    private static void AddSceneToBuildSettings(string scenePath)
    {
        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>();
        scenes.Add(new EditorBuildSettingsScene(scenePath, true));
        foreach (var existing in EditorBuildSettings.scenes)
        {
            if (existing.path != scenePath) scenes.Add(existing);
        }
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    // --- Helper utilities ---

    private static GameObject CreateLabeledBox(Transform parent, string name, Vector3 pos, Vector3 scale, Color color, string label)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.localScale = scale;
        ApplyMaterialColor(go, color);
        if (!string.IsNullOrEmpty(label))
        {
            CreateTextLabel(go.transform, new Vector3(0f, 0.65f, 0f), label, Color.white, 1.5f);
        }
        return go;
    }

    private static void EnsurePolishDynamicTmpFont()
    {
        const string fontAssetPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans_Polish_Dynamic.asset";
        _polishDynamicFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(fontAssetPath);
        if (_polishDynamicFont == null)
        {
            Font ttf = AssetDatabase.LoadAssetAtPath<Font>("Assets/TextMesh Pro/Fonts/LiberationSans.ttf");
            if (ttf != null)
            {
                _polishDynamicFont = TMP_FontAsset.CreateFontAsset(ttf, 64, 6, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic);
                if (_polishDynamicFont != null)
                {
                    _polishDynamicFont.name = "LiberationSans_Polish_Dynamic";
                    AssetDatabase.CreateAsset(_polishDynamicFont, fontAssetPath);
                    if (_polishDynamicFont.material != null)
                    {
                        _polishDynamicFont.material.name = "LiberationSans_Polish_Dynamic Material";
                        AssetDatabase.AddObjectToAsset(_polishDynamicFont.material, _polishDynamicFont);
                    }
                    if (_polishDynamicFont.atlasTexture != null)
                    {
                        _polishDynamicFont.atlasTexture.name = "LiberationSans_Polish_Dynamic Atlas";
                        AssetDatabase.AddObjectToAsset(_polishDynamicFont.atlasTexture, _polishDynamicFont);
                    }
                    AssetDatabase.SaveAssets();
                }
            }
        }

        // Attach dynamic Polish font to TMP_Settings fallback list so all diacritics render cleanly
        TMP_Settings settings = AssetDatabase.LoadAssetAtPath<TMP_Settings>("Assets/TextMesh Pro/Resources/TMP Settings.asset");
        if (settings != null && _polishDynamicFont != null)
        {
            var so = new SerializedObject(settings);
            SerializedProperty defFont = so.FindProperty("m_defaultFontAsset");
            if (defFont != null) defFont.objectReferenceValue = _polishDynamicFont;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
        }
    }

    private static GameObject CreateTextLabel(Transform parent, Vector3 localPos, string text, Color color, float size)
    {
        GameObject obj = new GameObject("Label_" + text);
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = localPos;
        TextMeshPro tmp = obj.AddComponent<TextMeshPro>();
        if (_polishDynamicFont != null) tmp.font = _polishDynamicFont;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = color;
        tmp.rectTransform.sizeDelta = new Vector2(1.8f, 0.5f);
        return obj;
    }

    private static void ApplyMaterialColor(GameObject go, Color color)
    {
        Renderer r = go.GetComponent<Renderer>();
        if (r == null) return;
        string key = ColorUtility.ToHtmlStringRGBA(color);
        if (!_cachedColorMats.TryGetValue(key, out Material shared) || shared == null)
        {
            string matPath = $"Assets/Materials/M_Ropuch_Color_{key}.mat";
            shared = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (shared == null)
            {
                Shader urp = Shader.Find("Universal Render Pipeline/Lit");
                shared = new Material(urp != null ? urp : Shader.Find("Standard"));
                shared.color = color;
                if (shared.HasProperty("_BaseColor")) shared.SetColor("_BaseColor", color);
                SaveMaterialAsset(shared, matPath);
                shared = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            }
            _cachedColorMats[key] = shared;
        }
        r.sharedMaterial = shared;
    }

    private static void SaveMaterialAsset(Material mat, string assetPath)
    {
        string dir = Path.GetDirectoryName(assetPath);
        if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        if (AssetDatabase.LoadAssetAtPath<Material>(assetPath) != null)
        {
            AssetDatabase.DeleteAsset(assetPath);
        }
        AssetDatabase.CreateAsset(mat, assetPath);
    }

    private static void SetObjectArrayProp<T>(SerializedObject so, string propName, T[] objects) where T : Object
    {
        SerializedProperty prop = so.FindProperty(propName);
        if (prop == null) return;
        prop.arraySize = objects != null ? objects.Length : 0;
        if (objects != null)
        {
            for (int i = 0; i < objects.Length; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = objects[i];
            }
        }
    }

    private static Image CreateUiPanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, Color color)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
        Image img = go.AddComponent<Image>();
        img.color = color;
        return img;
    }

    private static TextMeshProUGUI CreateUiText(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 anchoredPos, Vector2 size, string text, int fontSize, TextAlignmentOptions align, Color color)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        if (_polishDynamicFont != null) tmp.font = _polishDynamicFont;
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.alignment = align;
        tmp.color = color;
        return tmp;
    }
}
