using System.Collections.Generic;
using System.IO;
using System.Linq;
using RopuchNightShift;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RopuchNightShift.EditorTools
{
    /// <summary>
    /// End-to-end upgrade tool for RopuchNightShift.unity:
    /// - Interactive hinged doors with solid BoxColliders & NavMeshObstacles
    /// - Humanoid Idle/Walk AnimationClips & CustomerAnimator.controller (eliminating T-pose)
    /// - Articulated Humanoid customer prefabs + npc_casual_set_00 prefab Animator wiring
    /// - Mutant1 prefab (Assets/Prefabs/MutantMonster.prefab), MutantAnimator.controller, 4-stage AI + Backroom CCTV
    /// - End-of-shift Police Report, Fired Notice, and 06:00 AM Victory + Paycheck UI panels
    /// - Populated RetroStyleGames store shelves, coolers, products & NavMesh rebake
    /// </summary>
    public static class RopuchSceneUpgradeTool
    {
        private const string AnimDir = "Assets/Animations";
        private const string PrefabDir = "Assets/Prefabs";
        private const string CustomerPrefabDir = "Assets/Prefabs/Customers";
        private const string TargetScenePath = "Assets/Scenes/RopuchNightShift.unity";

        [MenuItem("Ropuch/2. Apply Full Horror & Store Upgrade")]
        public static void ApplyAllUpgrades()
        {
            Directory.CreateDirectory(AnimDir);
            Directory.CreateDirectory(PrefabDir);
            Directory.CreateDirectory(CustomerPrefabDir);

            // Ensure target scene is open
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != TargetScenePath && File.Exists(TargetScenePath))
            {
                scene = EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);
            }

            // 0. Repair Polish TMP Font using Unity's built-in LegacyRuntime.ttf so all digits & diacritics render crisply
            RepairPolishTmpFont();

            // 1. Setup Customer Humanoid Animations & Controller
            AnimatorController customerCtrl = BuildCustomerAnimatorAndClips();
            ConfigureNpcPrefabsWithAnimator(customerCtrl);
            GameObject[] articulatedCustomers = BuildArticulatedHumanoidCustomers(customerCtrl);

            // 2. Setup Mutant1 Animations, Controller & Prefab
            AnimatorController mutantCtrl = BuildMutantAnimatorAndClips();
            GameObject mutantPrefab = BuildMutantMonsterPrefab(mutantCtrl);

            // 3. Configure Interactive Doors & Solid Colliders
            InteractiveDoor backroomDoor = SetupInteractiveDoors();

            // 4. Integrate MutantMonster & 4-Stage Waypoints + Backroom CCTV Cam
            SetupMutantInScene(mutantPrefab, backroomDoor);
            SetupBackroomCctvAndPolishCounter();

            // 5. Wire CustomerSpawner with active animated Humanoid prefabs
            WireCustomerSpawnerPrefabs(articulatedCustomers);

            // 6. Upgrade End-of-Shift UI Panels (Police Report, Fired Notice, 06:00 AM Paycheck)
            UpgradeEndScreenPanels();

            // 7. Populate Store Shelves, Coolers, Products & Colliders
            PopulateStoreShelvesAndProps();

            // 8. Rebake NavMesh cleanly
            RebakeNavMesh();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, TargetScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[RopuchSceneUpgradeTool] All upgrades applied and saved to RopuchNightShift.unity!");
        }

        // =========================================================================
        // 1. HUMANOID ANIMATION CLIPS & CONTROLLERS
        // =========================================================================

        private static AnimatorController BuildCustomerAnimatorAndClips()
        {
            AnimationClip idleClip = CreateHumanoidClip($"{AnimDir}/Customer_Idle.anim", 2.4f, true, clip =>
            {
                // Keep Hips at full standing height (~0.95m) so character stands cleanly on Y=0
                SetRootStandingPose(clip, 0.95f, 0.008f, 1f, 2.4f);
                // Relaxed arms lowered at sides (eliminates T-pose completely!)
                SetConstMuscle(clip, "Left Shoulder Down-Up", -0.18f, 2.4f);
                SetConstMuscle(clip, "Right Shoulder Down-Up", -0.18f, 2.4f);
                SetSineMuscle(clip, "Left Arm Down-Up", -0.74f, 0.03f, 1f, 0f, 2.4f);
                SetSineMuscle(clip, "Right Arm Down-Up", -0.74f, 0.03f, 1f, 0.5f, 2.4f);
                SetConstMuscle(clip, "Left Arm Front-Back", 0.06f, 2.4f);
                SetConstMuscle(clip, "Right Arm Front-Back", 0.06f, 2.4f);
                SetConstMuscle(clip, "Left Forearm Stretch", 0.72f, 2.4f);
                SetConstMuscle(clip, "Right Forearm Stretch", 0.72f, 2.4f);
                SetConstMuscle(clip, "Left Upper Leg In-Out", -0.05f, 2.4f);
                SetConstMuscle(clip, "Right Upper Leg In-Out", -0.05f, 2.4f);
                SetConstMuscle(clip, "Left Lower Leg Stretch", 0.96f, 2.4f);
                SetConstMuscle(clip, "Right Lower Leg Stretch", 0.96f, 2.4f);
                // Gentle breathing & slight head idle
                SetSineMuscle(clip, "Chest Front-Back", 0.02f, 0.05f, 1f, 0f, 2.4f);
                SetSineMuscle(clip, "Spine Left-Right", 0.0f, 0.03f, 1f, 0.25f, 2.4f);
                SetSineMuscle(clip, "Head Turn Left-Right", 0.0f, 0.06f, 1f, 0.1f, 2.4f);
                SetSineMuscle(clip, "Head Nod Down-Up", -0.02f, 0.03f, 1f, 0f, 2.4f);
            });

            AnimationClip walkClip = CreateHumanoidClip($"{AnimDir}/Customer_Walk.anim", 1.0f, true, clip =>
            {
                // Standing hips height with subtle natural 2-steps-per-cycle vertical bob
                SetRootStandingPose(clip, 0.94f, 0.028f, 2f, 1.0f);
                // Natural human walking cycle with lowered swinging arms & knee bend
                SetConstMuscle(clip, "Left Shoulder Down-Up", -0.16f, 1.0f);
                SetConstMuscle(clip, "Right Shoulder Down-Up", -0.16f, 1.0f);
                SetConstMuscle(clip, "Left Arm Down-Up", -0.68f, 1.0f);
                SetConstMuscle(clip, "Right Arm Down-Up", -0.68f, 1.0f);
                SetSineMuscle(clip, "Left Arm Front-Back", 0.05f, -0.34f, 1f, 0f, 1.0f);
                SetSineMuscle(clip, "Right Arm Front-Back", 0.05f, 0.34f, 1f, 0f, 1.0f);
                SetSineMuscle(clip, "Left Forearm Stretch", 0.62f, 0.16f, 1f, 0.5f, 1.0f);
                SetSineMuscle(clip, "Right Forearm Stretch", 0.62f, 0.16f, 1f, 0f, 1.0f);

                // Alternating upper leg stride & knee bend
                SetSineMuscle(clip, "Left Upper Leg Front-Back", 0.08f, 0.42f, 1f, 0f, 1.0f);
                SetSineMuscle(clip, "Right Upper Leg Front-Back", 0.08f, -0.42f, 1f, 0f, 1.0f);
                SetSineMuscle(clip, "Left Lower Leg Stretch", 0.62f, 0.34f, 1f, 0.25f, 1.0f);
                SetSineMuscle(clip, "Right Lower Leg Stretch", 0.62f, 0.34f, 1f, 0.75f, 1.0f);
                SetSineMuscle(clip, "Left Foot Up-Down", 0.0f, 0.18f, 1f, 0.5f, 1.0f);
                SetSineMuscle(clip, "Right Foot Up-Down", 0.0f, -0.18f, 1f, 0.5f, 1.0f);

                // Subtle torso counter-twist & lean
                SetConstMuscle(clip, "Spine Front-Back", -0.06f, 1.0f);
                SetSineMuscle(clip, "Spine Twist Left-Right", 0.0f, 0.12f, 1f, 0f, 1.0f);
                SetSineMuscle(clip, "Chest Twist Left-Right", 0.0f, 0.10f, 1f, 0f, 1.0f);
            });

            string ctrlPath = $"{AnimDir}/CustomerAnimator.controller";
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath) != null)
            {
                AssetDatabase.DeleteAsset(ctrlPath);
            }
            AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);

            var sm = ctrl.layers[0].stateMachine;
            AnimatorState idleState = sm.AddState("Idle");
            idleState.motion = idleClip;
            sm.defaultState = idleState;

            AnimatorState walkState = sm.AddState("Walk");
            walkState.motion = walkClip;

            var toWalk = idleState.AddTransition(walkState);
            toWalk.hasExitTime = false;
            toWalk.duration = 0.15f;
            toWalk.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");

            var toIdle = walkState.AddTransition(idleState);
            toIdle.hasExitTime = false;
            toIdle.duration = 0.15f;
            toIdle.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");

            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
            Debug.Log("[RopuchSceneUpgradeTool] Built Assets/Animations/CustomerAnimator.controller with Idle & Walk clips.");
            return ctrl;
        }

        private static AnimatorController BuildMutantAnimatorAndClips()
        {
            AnimationClip idleClip = CreateHumanoidClip($"{AnimDir}/Mutant_Idle.anim", 2.2f, true, clip =>
            {
                SetRootStandingPose(clip, 0.96f, 0.015f, 1f, 2.2f);
                // Hunched predatory horror posture
                SetSineMuscle(clip, "Spine Front-Back", -0.28f, 0.06f, 1f, 0f, 2.2f);
                SetSineMuscle(clip, "Chest Front-Back", -0.22f, 0.09f, 1f, 0f, 2.2f);
                SetSineMuscle(clip, "Head Nod Down-Up", 0.25f, 0.06f, 1f, 0.2f, 2.2f);
                SetSineMuscle(clip, "Head Tilt Left-Right", 0.14f, 0.12f, 1f, 0.1f, 2.2f);
                SetSineMuscle(clip, "Left Arm Down-Up", -0.52f, 0.06f, 1f, 0f, 2.2f);
                SetSineMuscle(clip, "Right Arm Down-Up", -0.52f, 0.06f, 1f, 0.5f, 2.2f);
                SetConstMuscle(clip, "Left Arm Front-Back", 0.34f, 2.2f);
                SetConstMuscle(clip, "Right Arm Front-Back", 0.34f, 2.2f);
                SetConstMuscle(clip, "Left Forearm Stretch", 0.32f, 2.2f);
                SetConstMuscle(clip, "Right Forearm Stretch", 0.32f, 2.2f);
                SetConstMuscle(clip, "Left Upper Leg Front-Back", 0.16f, 2.2f);
                SetConstMuscle(clip, "Right Upper Leg Front-Back", 0.16f, 2.2f);
                SetConstMuscle(clip, "Left Lower Leg Stretch", 0.72f, 2.2f);
                SetConstMuscle(clip, "Right Lower Leg Stretch", 0.72f, 2.2f);
            });

            AnimationClip walkClip = CreateHumanoidClip($"{AnimDir}/Mutant_Walk.anim", 1.15f, true, clip =>
            {
                SetRootStandingPose(clip, 0.94f, 0.032f, 2f, 1.15f);
                SetConstMuscle(clip, "Spine Front-Back", -0.30f, 1.15f);
                SetSineMuscle(clip, "Spine Twist Left-Right", 0f, 0.20f, 1f, 0f, 1.15f);
                SetConstMuscle(clip, "Head Nod Down-Up", 0.28f, 1.15f);
                SetConstMuscle(clip, "Left Arm Down-Up", -0.48f, 1.15f);
                SetConstMuscle(clip, "Right Arm Down-Up", -0.48f, 1.15f);
                SetSineMuscle(clip, "Left Arm Front-Back", 0.35f, -0.32f, 1f, 0f, 1.15f);
                SetSineMuscle(clip, "Right Arm Front-Back", 0.35f, 0.32f, 1f, 0f, 1.15f);
                SetConstMuscle(clip, "Left Forearm Stretch", 0.25f, 1.15f);
                SetConstMuscle(clip, "Right Forearm Stretch", 0.25f, 1.15f);
                SetSineMuscle(clip, "Left Upper Leg Front-Back", 0.15f, 0.45f, 1f, 0f, 1.15f);
                SetSineMuscle(clip, "Right Upper Leg Front-Back", 0.15f, -0.45f, 1f, 0f, 1.15f);
                SetSineMuscle(clip, "Left Lower Leg Stretch", 0.55f, 0.35f, 1f, 0.25f, 1.15f);
                SetSineMuscle(clip, "Right Lower Leg Stretch", 0.55f, 0.35f, 1f, 0.75f, 1.15f);
            });

            AnimationClip runClip = CreateHumanoidClip($"{AnimDir}/Mutant_Run.anim", 0.55f, true, clip =>
            {
                SetRootStandingPose(clip, 0.90f, 0.045f, 2f, 0.55f);
                SetConstMuscle(clip, "Spine Front-Back", -0.42f, 0.55f);
                SetConstMuscle(clip, "Chest Front-Back", -0.25f, 0.55f);
                SetConstMuscle(clip, "Head Nod Down-Up", 0.45f, 0.55f);
                SetSineMuscle(clip, "Spine Twist Left-Right", 0f, 0.28f, 1f, 0f, 0.55f);
                SetConstMuscle(clip, "Left Arm Down-Up", -0.25f, 0.55f);
                SetConstMuscle(clip, "Right Arm Down-Up", -0.25f, 0.55f);
                SetSineMuscle(clip, "Left Arm Front-Back", 0.48f, -0.48f, 1f, 0f, 0.55f);
                SetSineMuscle(clip, "Right Arm Front-Back", 0.48f, 0.48f, 1f, 0f, 0.55f);
                SetConstMuscle(clip, "Left Forearm Stretch", 0.15f, 0.55f);
                SetConstMuscle(clip, "Right Forearm Stretch", 0.15f, 0.55f);
                SetSineMuscle(clip, "Left Upper Leg Front-Back", 0.20f, 0.68f, 1f, 0f, 0.55f);
                SetSineMuscle(clip, "Right Upper Leg Front-Back", 0.20f, -0.68f, 1f, 0f, 0.55f);
                SetSineMuscle(clip, "Left Lower Leg Stretch", 0.38f, 0.48f, 1f, 0.25f, 0.55f);
                SetSineMuscle(clip, "Right Lower Leg Stretch", 0.38f, 0.48f, 1f, 0.75f, 0.55f);
            });

            AnimationClip roarClip = CreateHumanoidClip($"{AnimDir}/Mutant_Roar.anim", 0.85f, false, clip =>
            {
                SetRootStandingPose(clip, 1.00f, 0.02f, 1f, 0.85f);
                SetSineMuscle(clip, "Spine Front-Back", 0.15f, 0.25f, 0.5f, 0f, 0.85f);
                SetSineMuscle(clip, "Head Nod Down-Up", 0.45f, 0.30f, 0.5f, 0f, 0.85f);
                SetSineMuscle(clip, "Left Arm Down-Up", 0.15f, 0.30f, 0.5f, 0f, 0.85f);
                SetSineMuscle(clip, "Right Arm Down-Up", 0.15f, 0.30f, 0.5f, 0f, 0.85f);
                SetConstMuscle(clip, "Left Arm Front-Back", -0.25f, 0.85f);
                SetConstMuscle(clip, "Right Arm Front-Back", -0.25f, 0.85f);
                SetConstMuscle(clip, "Left Forearm Stretch", 0.20f, 0.85f);
                SetConstMuscle(clip, "Right Forearm Stretch", 0.20f, 0.85f);
            });

            AnimationClip attackClip = CreateHumanoidClip($"{AnimDir}/Mutant_Attack.anim", 0.65f, true, clip =>
            {
                SetRootStandingPose(clip, 0.94f, 0.03f, 2f, 0.65f);
                // Violent lunging claw slashes toward player camera
                SetSineMuscle(clip, "Spine Front-Back", -0.25f, -0.35f, 1f, 0f, 0.65f);
                SetSineMuscle(clip, "Head Nod Down-Up", 0.10f, 0.35f, 2f, 0f, 0.65f);
                SetSineMuscle(clip, "Head Tilt Left-Right", 0f, 0.32f, 2f, 0.25f, 0.65f);
                SetSineMuscle(clip, "Left Arm Down-Up", 0.35f, 0.45f, 1f, 0f, 0.65f);
                SetSineMuscle(clip, "Right Arm Down-Up", 0.35f, -0.45f, 1f, 0f, 0.65f);
                SetSineMuscle(clip, "Left Arm Front-Back", 0.62f, 0.35f, 1f, 0f, 0.65f);
                SetSineMuscle(clip, "Right Arm Front-Back", 0.62f, -0.35f, 1f, 0f, 0.65f);
                SetConstMuscle(clip, "Left Forearm Stretch", 0.25f, 0.65f);
                SetConstMuscle(clip, "Right Forearm Stretch", 0.25f, 0.65f);
            });

            string ctrlPath = $"{AnimDir}/MutantAnimator.controller";
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath) != null)
            {
                AssetDatabase.DeleteAsset(ctrlPath);
            }
            AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Roar", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Attack", AnimatorControllerParameterType.Trigger);

            var sm = ctrl.layers[0].stateMachine;
            AnimatorState sIdle = sm.AddState("Idle"); sIdle.motion = idleClip; sm.defaultState = sIdle;
            AnimatorState sWalk = sm.AddState("Walk"); sWalk.motion = walkClip;
            AnimatorState sRun = sm.AddState("Run"); sRun.motion = runClip;
            AnimatorState sRoar = sm.AddState("Roar"); sRoar.motion = roarClip;
            AnimatorState sAttack = sm.AddState("Attack"); sAttack.motion = attackClip;

            var tIdleWalk = sIdle.AddTransition(sWalk); tIdleWalk.hasExitTime = false; tIdleWalk.duration = 0.15f;
            tIdleWalk.AddCondition(AnimatorConditionMode.Greater, 0.15f, "Speed");

            var tWalkIdle = sWalk.AddTransition(sIdle); tWalkIdle.hasExitTime = false; tWalkIdle.duration = 0.15f;
            tWalkIdle.AddCondition(AnimatorConditionMode.Less, 0.15f, "Speed");

            var tWalkRun = sWalk.AddTransition(sRun); tWalkRun.hasExitTime = false; tWalkRun.duration = 0.12f;
            tWalkRun.AddCondition(AnimatorConditionMode.Greater, 2.5f, "Speed");

            var tIdleRun = sIdle.AddTransition(sRun); tIdleRun.hasExitTime = false; tIdleRun.duration = 0.10f;
            tIdleRun.AddCondition(AnimatorConditionMode.Greater, 2.5f, "Speed");

            var tRunWalk = sRun.AddTransition(sWalk); tRunWalk.hasExitTime = false; tRunWalk.duration = 0.15f;
            tRunWalk.AddCondition(AnimatorConditionMode.Less, 2.5f, "Speed");

            var tAnyRoar = sm.AddAnyStateTransition(sRoar); tAnyRoar.hasExitTime = false; tAnyRoar.duration = 0.08f;
            tAnyRoar.AddCondition(AnimatorConditionMode.If, 0f, "Roar");

            var tRoarRun = sRoar.AddTransition(sRun); tRoarRun.hasExitTime = true; tRoarRun.exitTime = 0.55f; tRoarRun.duration = 0.12f;

            var tAnyAttack = sm.AddAnyStateTransition(sAttack); tAnyAttack.hasExitTime = false; tAnyAttack.duration = 0.08f;
            tAnyAttack.AddCondition(AnimatorConditionMode.If, 0f, "Attack");

            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
            Debug.Log("[RopuchSceneUpgradeTool] Built Assets/Animations/MutantAnimator.controller.");
            return ctrl;
        }

        private static HashSet<string> _validMuscleNames;

        private static AnimationClip CreateHumanoidClip(string assetPath, float length, bool loop, System.Action<AnimationClip> populate)
        {
            if (_validMuscleNames == null)
            {
                _validMuscleNames = new HashSet<string>(HumanTrait.MuscleName);
            }
            if (AssetDatabase.LoadAssetAtPath<AnimationClip>(assetPath) != null)
            {
                AssetDatabase.DeleteAsset(assetPath);
            }
            AnimationClip clip = new AnimationClip { name = Path.GetFileNameWithoutExtension(assetPath), frameRate = 30f };
            populate(clip);

            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            settings.keepOriginalPositionY = true;
            settings.keepOriginalPositionXZ = true;
            settings.keepOriginalOrientation = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            AssetDatabase.CreateAsset(clip, assetPath);
            return clip;
        }

        private static void SetRootStandingPose(AnimationClip clip, float hipsY, float bobAmp, float bobCycles, float duration)
        {
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), "RootT.x"), AnimationCurve.Linear(0f, 0f, duration, 0f));
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), "RootT.z"), AnimationCurve.Linear(0f, 0f, duration, 0f));
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), "RootQ.x"), AnimationCurve.Linear(0f, 0f, duration, 0f));
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), "RootQ.y"), AnimationCurve.Linear(0f, 0f, duration, 0f));
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), "RootQ.z"), AnimationCurve.Linear(0f, 0f, duration, 0f));
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), "RootQ.w"), AnimationCurve.Linear(0f, 1f, duration, 1f));

            const int samples = 16;
            Keyframe[] keys = new Keyframe[samples + 1];
            for (int i = 0; i <= samples; i++)
            {
                float frac = i / (float)samples;
                float y = hipsY + Mathf.Sin(frac * bobCycles * Mathf.PI * 2f) * bobAmp;
                keys[i] = new Keyframe(frac * duration, y);
            }
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), "RootT.y"), new AnimationCurve(keys));
        }

        private static void RepairPolishTmpFont()
        {
            const string fontAssetPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans_Polish_Dynamic.asset";
            Font builtinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (builtinFont == null) builtinFont = Font.CreateDynamicFontFromOSFont("Arial", 48);
            if (builtinFont == null) return;

            TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(builtinFont, 64, 6, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic);
            if (fontAsset == null) return;

            // Pre-bake all ASCII, digits, punctuation, symbols, and Polish diacritics into the SDF atlas
            string chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789"
                         + " !@#$%^&*()-_=+[]{}|;:'\",.<>?/\\~`—–•●"
                         + "ąćęłńóśźżĄĆĘŁŃÓŚŹŻ";
            fontAsset.TryAddCharacters(chars, out _);

            if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(fontAssetPath) != null)
            {
                AssetDatabase.DeleteAsset(fontAssetPath);
            }
            fontAsset.name = "LiberationSans_Polish_Dynamic";
            AssetDatabase.CreateAsset(fontAsset, fontAssetPath);
            if (fontAsset.material != null)
            {
                fontAsset.material.name = "LiberationSans_Polish_Dynamic Material";
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            }
            if (fontAsset.atlasTexture != null)
            {
                fontAsset.atlasTexture.name = "LiberationSans_Polish_Dynamic Atlas";
                AssetDatabase.AddObjectToAsset(fontAsset.atlasTexture, fontAsset);
            }
            AssetDatabase.SaveAssets();

            TMP_FontAsset saved = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(fontAssetPath);
            TMP_Settings settings = AssetDatabase.LoadAssetAtPath<TMP_Settings>("Assets/TextMesh Pro/Resources/TMP Settings.asset");
            if (settings != null && saved != null)
            {
                var so = new SerializedObject(settings);
                SerializedProperty defFont = so.FindProperty("m_defaultFontAsset");
                if (defFont != null) defFont.objectReferenceValue = saved;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(settings);
            }

            // Rebind all TMP components in the active scene to the repaired font
            if (saved != null)
            {
                foreach (var tmp in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include))
                {
                    tmp.font = saved;
                    EditorUtility.SetDirty(tmp);
                }
            }
            Debug.Log("[RopuchSceneUpgradeTool] Rebuilt Polish TMP SDF Font from built-in LegacyRuntime.ttf with all digits & diacritics.");
        }

        private static void SetConstMuscle(AnimationClip clip, string muscle, float value, float duration)
        {
            if (!_validMuscleNames.Contains(muscle))
            {
                Debug.LogWarning($"[RopuchSceneUpgradeTool] Unknown Humanoid muscle: {muscle}");
                return;
            }
            var binding = EditorCurveBinding.FloatCurve("", typeof(Animator), muscle);
            var curve = AnimationCurve.Linear(0f, value, duration, value);
            AnimationUtility.SetEditorCurve(clip, binding, curve);
        }

        private static void SetSineMuscle(AnimationClip clip, string muscle, float center, float amplitude, float cycles, float phase01, float duration)
        {
            if (!_validMuscleNames.Contains(muscle))
            {
                Debug.LogWarning($"[RopuchSceneUpgradeTool] Unknown Humanoid muscle: {muscle}");
                return;
            }
            var binding = EditorCurveBinding.FloatCurve("", typeof(Animator), muscle);
            const int samples = 16;
            Keyframe[] keys = new Keyframe[samples + 1];
            for (int i = 0; i <= samples; i++)
            {
                float frac = i / (float)samples;
                float t = frac * duration;
                float val = Mathf.Clamp(center + Mathf.Sin((frac * cycles + phase01) * Mathf.PI * 2f) * amplitude, -1f, 1f);
                keys[i] = new Keyframe(t, val);
            }
            var curve = new AnimationCurve(keys);
            for (int i = 0; i < curve.length; i++) AnimationUtility.SetKeyBroken(curve, i, false);
            AnimationUtility.SetEditorCurve(clip, binding, curve);
        }

        private static void ConfigureNpcPrefabsWithAnimator(AnimatorController customerCtrl)
        {
            // Ensure base NPC FBX models have Humanoid animationType configured
            foreach (string fbxPath in new[] { "Assets/npc_casual_set_00/Mesh/npc_hmn_01f.fbx", "Assets/npc_casual_set_00/Mesh/npc_hmn_01m.fbx" })
            {
                var imp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
                if (imp != null && imp.animationType != ModelImporterAnimationType.Human)
                {
                    imp.animationType = ModelImporterAnimationType.Human;
                    imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                    imp.SaveAndReimport();
                }
            }

            // Wire CustomerAnimator.controller and applyRootMotion = false onto every npc_csl_00_character_* prefab
            string[] guids = AssetDatabase.FindAssets("npc_csl_00_character_ t:Prefab", new[] { "Assets/npc_casual_set_00/Prefabs" });
            int count = 0;
            foreach (string g in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                if (root == null) continue;
                Animator anim = root.GetComponentInChildren<Animator>();
                if (anim == null) anim = root.AddComponent<Animator>();
                anim.runtimeAnimatorController = customerCtrl;
                anim.applyRootMotion = false;
                PrefabUtility.SaveAsPrefabAsset(root, path);
                PrefabUtility.UnloadPrefabContents(root);
                count++;
            }
            Debug.Log($"[RopuchSceneUpgradeTool] Wired CustomerAnimator.controller to {count} npc_casual_set_00 prefabs.");
        }

        /// <summary>
        /// Builds 12 articulated stylized Humanoid customer prefabs with a genuine AvatarBuilder Humanoid Avatar
        /// driven natively by CustomerAnimator.controller (Idle & Walk muscle clips, zero T-pose).
        /// Used whenever npc_casual_set_00 FBX files are missing (e.g. unpulled Git LFS pointers).
        /// </summary>
        private static GameObject[] BuildArticulatedHumanoidCustomers(AnimatorController customerCtrl)
        {
            // Check whether npc_casual_set_00 prefabs currently have real meshes
            string[] npcGuids = AssetDatabase.FindAssets("npc_csl_00_character_ t:Prefab", new[] { "Assets/npc_casual_set_00/Prefabs" });
            List<GameObject> realNpcPrefabs = new List<GameObject>();
            foreach (string g in npcGuids)
            {
                var p = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(g));
                if (p != null && (p.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(r => r.sharedMesh != null) ||
                                  p.GetComponentsInChildren<MeshFilter>(true).Any(f => f.sharedMesh != null)))
                {
                    realNpcPrefabs.Add(p);
                }
            }
            if (realNpcPrefabs.Count > 0)
            {
                Debug.Log($"[RopuchSceneUpgradeTool] Found {realNpcPrefabs.Count} valid npc_casual_set_00 meshes; using them directly.");
                return realNpcPrefabs.ToArray();
            }

            Debug.Log("[RopuchSceneUpgradeTool] npc_casual_set_00 FBX files are 132-byte Git LFS pointers (0 vertices). Building 12 articulated Humanoid customer prefabs with valid Humanoid Avatar + CustomerAnimator.controller.");

            Color[] jacketColors =
            {
                new Color(0.18f, 0.25f, 0.34f), new Color(0.42f, 0.16f, 0.16f), new Color(0.20f, 0.31f, 0.22f),
                new Color(0.32f, 0.28f, 0.22f), new Color(0.15f, 0.16f, 0.19f), new Color(0.44f, 0.34f, 0.18f),
                new Color(0.28f, 0.20f, 0.32f), new Color(0.22f, 0.30f, 0.32f), new Color(0.36f, 0.22f, 0.16f),
                new Color(0.25f, 0.26f, 0.24f), new Color(0.16f, 0.28f, 0.28f), new Color(0.38f, 0.30f, 0.26f)
            };
            Color[] pantsColors =
            {
                new Color(0.14f, 0.19f, 0.28f), new Color(0.13f, 0.14f, 0.15f), new Color(0.26f, 0.23f, 0.18f), new Color(0.19f, 0.21f, 0.24f)
            };
            Color[] skinColors =
            {
                new Color(0.84f, 0.69f, 0.58f), new Color(0.75f, 0.58f, 0.46f), new Color(0.88f, 0.76f, 0.67f), new Color(0.56f, 0.40f, 0.30f)
            };
            Color[] hairColors =
            {
                new Color(0.10f, 0.08f, 0.06f), new Color(0.28f, 0.18f, 0.11f), new Color(0.46f, 0.36f, 0.20f), new Color(0.22f, 0.21f, 0.20f)
            };

            Texture2D fabricTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/Repaired/T_Repaired_Fabric.png");
            Texture2D fabricN = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/Repaired/T_Repaired_Fabric_N.png");
            Texture2D skinTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/Repaired/T_Repaired_Skin.png");

            List<GameObject> result = new List<GameObject>();
            Avatar sharedAvatar = null;

            for (int i = 0; i < 12; i++)
            {
                string charName = $"RopuchCustomer_{i + 1:00}";
                GameObject root = BuildArticulatedHumanoidInstance(
                    charName,
                    MakeCustomerMat($"M_Cust_{i:00}_Jacket", jacketColors[i % jacketColors.Length], fabricTex, fabricN, 0.2f),
                    MakeCustomerMat($"M_Cust_{i:00}_Pants", pantsColors[i % pantsColors.Length], fabricTex, fabricN, 0.16f),
                    MakeCustomerMat($"M_Cust_{i:00}_Skin", skinColors[i % skinColors.Length], skinTex, null, 0.22f),
                    MakeCustomerMat($"M_Cust_{i:00}_Hair", hairColors[i % hairColors.Length], fabricTex, null, 0.25f),
                    MakeCustomerMat("M_Cust_Shared_Shoe", new Color(0.10f, 0.10f, 0.11f), fabricTex, null, 0.35f),
                    i % 2 == 1);

                if (sharedAvatar == null)
                {
                    sharedAvatar = BuildAndSaveHumanoidAvatar(root, $"{CustomerPrefabDir}/RopuchCustomerAvatar.asset");
                }

                Animator anim = root.AddComponent<Animator>();
                anim.avatar = sharedAvatar;
                anim.runtimeAnimatorController = customerCtrl;
                anim.applyRootMotion = false;

                string prefabPath = $"{CustomerPrefabDir}/{charName}.prefab";
                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                Object.DestroyImmediate(root);
                result.Add(saved);
            }

            AssetDatabase.SaveAssets();
            return result.ToArray();
        }

        private static GameObject BuildArticulatedHumanoidInstance(string name, Material jacketMat, Material pantsMat, Material skinMat, Material hairMat, Material shoeMat, bool slimBuild)
        {
            GameObject root = new GameObject(name);
            float w = slimBuild ? 0.90f : 1.04f;

            // Standard T-pose bone hierarchy matching Unity Humanoid conventions
            Transform hips = MakeBone(root.transform, "Hips", new Vector3(0f, 0.95f, 0f));
            Transform spine = MakeBone(hips, "Spine", new Vector3(0f, 0.10f, 0f));
            Transform chest = MakeBone(spine, "Chest", new Vector3(0f, 0.22f, 0f));
            Transform neck = MakeBone(chest, "Neck", new Vector3(0f, 0.24f, 0f));
            Transform head = MakeBone(neck, "Head", new Vector3(0f, 0.11f, 0f));

            Transform lShoulder = MakeBone(chest, "LeftShoulder", new Vector3(-0.08f, 0.18f, 0f));
            Transform lUpperArm = MakeBone(lShoulder, "LeftUpperArm", new Vector3(-0.14f, 0f, 0f));
            Transform lLowerArm = MakeBone(lUpperArm, "LeftLowerArm", new Vector3(-0.27f, 0f, 0f));
            Transform lHand = MakeBone(lLowerArm, "LeftHand", new Vector3(-0.25f, 0f, 0f));

            Transform rShoulder = MakeBone(chest, "RightShoulder", new Vector3(0.08f, 0.18f, 0f));
            Transform rUpperArm = MakeBone(rShoulder, "RightUpperArm", new Vector3(0.14f, 0f, 0f));
            Transform rLowerArm = MakeBone(rUpperArm, "RightLowerArm", new Vector3(0.27f, 0f, 0f));
            Transform rHand = MakeBone(rLowerArm, "RightHand", new Vector3(0.25f, 0f, 0f));

            Transform lUpLeg = MakeBone(hips, "LeftUpperLeg", new Vector3(-0.10f, -0.04f, 0f));
            Transform lLowLeg = MakeBone(lUpLeg, "LeftLowerLeg", new Vector3(0f, -0.44f, 0f));
            Transform lFoot = MakeBone(lLowLeg, "LeftFoot", new Vector3(0f, -0.42f, 0f));

            Transform rUpLeg = MakeBone(hips, "RightUpperLeg", new Vector3(0.10f, -0.04f, 0f));
            Transform rLowLeg = MakeBone(rUpLeg, "RightLowerLeg", new Vector3(0f, -0.44f, 0f));
            Transform rFoot = MakeBone(rLowLeg, "RightFoot", new Vector3(0f, -0.42f, 0f));

            // Attach clean proportional body parts to each bone (no colliders on limbs)
            AddPart(hips, PrimitiveType.Cube, new Vector3(0f, 0f, 0f), new Vector3(0.32f * w, 0.16f, 0.21f), pantsMat);
            AddPart(spine, PrimitiveType.Cube, new Vector3(0f, 0.12f, 0f), new Vector3(0.35f * w, 0.26f, 0.22f), jacketMat);
            AddPart(chest, PrimitiveType.Cube, new Vector3(0f, 0.12f, 0f), new Vector3(0.40f * w, 0.26f, 0.24f), jacketMat);
            AddPart(neck, PrimitiveType.Cylinder, new Vector3(0f, 0.05f, 0f), new Vector3(0.11f, 0.07f, 0.11f), skinMat);
            AddPart(head, PrimitiveType.Sphere, new Vector3(0f, 0.09f, 0f), new Vector3(0.21f, 0.24f, 0.22f), skinMat);
            // Hair cap + dark eyes for recognizable face facing +Z
            AddPart(head, PrimitiveType.Sphere, new Vector3(0f, 0.14f, -0.02f), new Vector3(0.225f, 0.18f, 0.23f), hairMat);
            Material eyeMat = MakeCustomerMat("M_Cust_Shared_Eye", new Color(0.05f, 0.05f, 0.06f), null, null, 0.8f);
            AddPart(head, PrimitiveType.Sphere, new Vector3(-0.045f, 0.10f, 0.095f), Vector3.one * 0.026f, eyeMat);
            AddPart(head, PrimitiveType.Sphere, new Vector3(0.045f, 0.10f, 0.095f), Vector3.one * 0.026f, eyeMat);

            // Arms (oriented along +/- X in T-pose so Humanoid muscle curves fold them down cleanly!)
            AddPart(lUpperArm, PrimitiveType.Capsule, new Vector3(-0.135f, 0f, 0f), new Vector3(0.105f, 0.14f, 0.105f), jacketMat, Quaternion.Euler(0f, 0f, 90f));
            AddPart(lLowerArm, PrimitiveType.Capsule, new Vector3(-0.125f, 0f, 0f), new Vector3(0.09f, 0.13f, 0.09f), jacketMat, Quaternion.Euler(0f, 0f, 90f));
            AddPart(lHand, PrimitiveType.Sphere, new Vector3(-0.04f, 0f, 0f), new Vector3(0.08f, 0.07f, 0.08f), skinMat);

            AddPart(rUpperArm, PrimitiveType.Capsule, new Vector3(0.135f, 0f, 0f), new Vector3(0.105f, 0.14f, 0.105f), jacketMat, Quaternion.Euler(0f, 0f, 90f));
            AddPart(rLowerArm, PrimitiveType.Capsule, new Vector3(0.125f, 0f, 0f), new Vector3(0.09f, 0.13f, 0.09f), jacketMat, Quaternion.Euler(0f, 0f, 90f));
            AddPart(rHand, PrimitiveType.Sphere, new Vector3(0.04f, 0f, 0f), new Vector3(0.08f, 0.07f, 0.08f), skinMat);

            // Legs
            AddPart(lUpLeg, PrimitiveType.Capsule, new Vector3(0f, -0.22f, 0f), new Vector3(0.14f, 0.23f, 0.14f), pantsMat);
            AddPart(lLowLeg, PrimitiveType.Capsule, new Vector3(0f, -0.21f, 0f), new Vector3(0.12f, 0.22f, 0.12f), pantsMat);
            AddPart(lFoot, PrimitiveType.Cube, new Vector3(0f, -0.03f, 0.06f), new Vector3(0.11f, 0.08f, 0.23f), shoeMat);

            AddPart(rUpLeg, PrimitiveType.Capsule, new Vector3(0f, -0.22f, 0f), new Vector3(0.14f, 0.23f, 0.14f), pantsMat);
            AddPart(rLowLeg, PrimitiveType.Capsule, new Vector3(0f, -0.21f, 0f), new Vector3(0.12f, 0.22f, 0.12f), pantsMat);
            AddPart(rFoot, PrimitiveType.Cube, new Vector3(0f, -0.03f, 0.06f), new Vector3(0.11f, 0.08f, 0.23f), shoeMat);

            return root;
        }

        private static Avatar BuildAndSaveHumanoidAvatar(GameObject root, string assetPath)
        {
            string[] humanBoneNames =
            {
                "Hips", "Spine", "Chest", "Neck", "Head",
                "LeftShoulder", "LeftUpperArm", "LeftLowerArm", "LeftHand",
                "RightShoulder", "RightUpperArm", "RightLowerArm", "RightHand",
                "LeftUpperLeg", "LeftLowerLeg", "LeftFoot",
                "RightUpperLeg", "RightLowerLeg", "RightFoot"
            };

            List<HumanBone> humanBones = new List<HumanBone>();
            foreach (string bn in humanBoneNames)
            {
                humanBones.Add(new HumanBone
                {
                    boneName = bn,
                    humanName = bn,
                    limit = new HumanLimit { useDefaultValues = true }
                });
            }

            List<SkeletonBone> skeletonBones = new List<SkeletonBone>();
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                skeletonBones.Add(new SkeletonBone
                {
                    name = t.name,
                    position = t.localPosition,
                    rotation = t.localRotation,
                    scale = t.localScale
                });
            }

            HumanDescription desc = new HumanDescription
            {
                human = humanBones.ToArray(),
                skeleton = skeletonBones.ToArray(),
                upperArmTwist = 0.5f,
                lowerArmTwist = 0.5f,
                upperLegTwist = 0.5f,
                lowerLegTwist = 0.5f,
                armStretch = 0.05f,
                legStretch = 0.05f,
                feetSpacing = 0f,
                hasTranslationDoF = false
            };

            Avatar avatar = AvatarBuilder.BuildHumanAvatar(root, desc);
            avatar.name = "RopuchCustomerAvatar";
            if (!avatar.isValid || !avatar.isHuman)
            {
                Debug.LogError($"[RopuchSceneUpgradeTool] Failed to build Humanoid Avatar! valid={avatar.isValid}, human={avatar.isHuman}");
            }
            else
            {
                Debug.Log("[RopuchSceneUpgradeTool] Successfully created valid Humanoid Avatar for customers!");
            }

            if (AssetDatabase.LoadAssetAtPath<Avatar>(assetPath) != null)
            {
                AssetDatabase.DeleteAsset(assetPath);
            }
            AssetDatabase.CreateAsset(avatar, assetPath);
            AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<Avatar>(assetPath);
        }

        private static Transform MakeBone(Transform parent, string name, Vector3 localPos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        private static void AddPart(Transform parent, PrimitiveType type, Vector3 localPos, Vector3 scale, Material mat, Quaternion? localRot = null)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot ?? Quaternion.identity;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private static Material MakeCustomerMat(string matName, Color color, Texture2D albedo, Texture2D normal, float smoothness)
        {
            string path = $"Assets/Materials/{matName}.mat";
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            Shader urp = Shader.Find("Universal Render Pipeline/Lit");
            Material m = new Material(urp);
            m.SetColor("_BaseColor", color);
            if (albedo != null) m.SetTexture("_BaseMap", albedo);
            if (normal != null)
            {
                m.SetTexture("_BumpMap", normal);
                m.EnableKeyword("_NORMALMAP");
            }
            m.SetFloat("_Smoothness", smoothness);
            AssetDatabase.CreateAsset(m, path);
            return AssetDatabase.LoadAssetAtPath<Material>(path);
        }

        // =========================================================================
        // 2. MUTANT1 PREFAB & SCENE INTEGRATION
        // =========================================================================

        private static GameObject BuildMutantMonsterPrefab(AnimatorController mutantCtrl)
        {
            GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Mutant1/Prefab/Mutated1.prefab");
            if (src == null)
            {
                Debug.LogError("[RopuchSceneUpgradeTool] Assets/Mutant1/Prefab/Mutated1.prefab not found!");
                return null;
            }

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(src);
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            inst.name = "MutantMonster";

            // Ensure Animator has Mutated1Avatar & MutantAnimator.controller
            Animator anim = inst.GetComponentInChildren<Animator>();
            if (anim == null) anim = inst.AddComponent<Animator>();
            if (anim.avatar == null)
            {
                var sub = AssetDatabase.LoadAllAssetsAtPath("Assets/Mutant1/Mesh/Mutated1.fbx");
                anim.avatar = sub.OfType<Avatar>().FirstOrDefault();
            }
            anim.runtimeAnimatorController = mutantCtrl;
            anim.applyRootMotion = false;

            // Ensure URP material is assigned
            Material v1Mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Mutant1/Material/Mutated1_MAT.mat");
            if (v1Mat != null)
            {
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    r.sharedMaterial = v1Mat;
                }
            }

            // Solid CapsuleCollider for flashlight raycast & door detection
            CapsuleCollider cap = inst.GetComponent<CapsuleCollider>();
            if (cap == null) cap = inst.AddComponent<CapsuleCollider>();
            cap.center = new Vector3(0f, 1.0f, 0f);
            cap.radius = 0.42f;
            cap.height = 2.0f;

            // Head focus anchor for visceral camera lock-on during Stage 5 attack
            GameObject headAnchor = new GameObject("HeadFocusAnchor");
            Transform headBone = anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
            if (headBone != null)
            {
                headAnchor.transform.SetParent(headBone, false);
                headAnchor.transform.localPosition = new Vector3(0f, 0.06f, 0.08f);
            }
            else
            {
                headAnchor.transform.SetParent(inst.transform, false);
                headAnchor.transform.localPosition = new Vector3(0f, 1.68f, 0.12f);
            }

            // Spatial AudioSource for heavy breathing / footsteps
            AudioSource audio = inst.GetComponent<AudioSource>();
            if (audio == null) audio = inst.AddComponent<AudioSource>();
            audio.spatialBlend = 1f;
            audio.minDistance = 2f;
            audio.maxDistance = 14f;
            audio.playOnAwake = false;

            MonsterEntityAI ai = inst.GetComponent<MonsterEntityAI>();
            if (ai == null) ai = inst.AddComponent<MonsterEntityAI>();
            var so = new SerializedObject(ai);
            so.FindProperty("headFocusAnchor").objectReferenceValue = headAnchor.transform;
            so.ApplyModifiedPropertiesWithoutUndo();

            string prefabPath = $"{PrefabDir}/MutantMonster.prefab";
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(inst, prefabPath);
            Object.DestroyImmediate(inst);
            Debug.Log($"[RopuchSceneUpgradeTool] Created {prefabPath} from Assets/Mutant1.");
            return saved;
        }

        private static void SetupMutantInScene(GameObject mutantPrefab, InteractiveDoor backroomDoor)
        {
            if (mutantPrefab == null) return;

            GameObject oldRoot = GameObject.Find("--- MONSTER ENTITY (MUTANT1) ---");
            if (oldRoot != null) Object.DestroyImmediate(oldRoot);

            GameObject root = new GameObject("--- MONSTER ENTITY (MUTANT1) ---");

            // Stage 1: Deep among Forst trees across road outside front glass window (visible on Exterior CCTV Cam)
            Transform wp1 = CreateWp(root.transform, "Mutant_Stage1_Forest", new Vector3(3.8f, 0f, -0.2f), 0f);
            // Stage 2: Right outside front glass window (SM_WallWindow.002 at X=3, Z=12) peering inside
            Transform wp2 = CreateWp(root.transform, "Mutant_Stage2_FrontWindow", new Vector3(3.05f, 0f, 11.05f), 0f);
            // Stage 3: Standing in dark backroom hallway / freezer doorway behind counter
            Transform wp3 = CreateWp(root.transform, "Mutant_Stage3_BackroomHallway", new Vector3(6.15f, 0f, 19.35f), 180f);
            // Stage 4: Stalking near backroom doorway & counter shadows
            Transform wp4a = CreateWp(root.transform, "Mutant_Stage4_Doorway", new Vector3(5.85f, 0f, 17.45f), 210f);
            Transform wp4b = CreateWp(root.transform, "Mutant_Stage4_CounterShadow", new Vector3(5.65f, 0f, 16.05f), 200f);

            GameObject monster = (GameObject)PrefabUtility.InstantiatePrefab(mutantPrefab);
            monster.name = "MutantMonster";
            monster.transform.SetParent(root.transform, false);
            monster.transform.position = wp1.position;
            monster.transform.rotation = wp1.rotation;

            MonsterEntityAI ai = monster.GetComponent<MonsterEntityAI>();
            var so = new SerializedObject(ai);
            so.FindProperty("stage1ForestPoint").objectReferenceValue = wp1;
            so.FindProperty("stage2WindowPoint").objectReferenceValue = wp2;
            so.FindProperty("stage3BackroomPoint").objectReferenceValue = wp3;
            so.FindProperty("stage4DoorwayPoint").objectReferenceValue = wp4a;
            so.FindProperty("stage4CounterShadowPoint").objectReferenceValue = wp4b;
            so.FindProperty("backroomDoor").objectReferenceValue = backroomDoor;
            so.ApplyModifiedPropertiesWithoutUndo();

            // Deactivate primitive placeholder shadow capsules so Mutant1 is the centerpiece horror entity
            GameObject oldBackShadow = GameObject.Find("Backroom_ShadowEntity");
            if (oldBackShadow != null) oldBackShadow.SetActive(false);
        }

        private static Transform CreateWp(Transform parent, string name, Vector3 pos, float yaw)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            return go.transform;
        }

        // =========================================================================
        // 3. INTERACTIVE HINGED DOORS + SOLID COLLIDERS + NAVMESH OBSTACLES
        // =========================================================================

        private static InteractiveDoor SetupInteractiveDoors()
        {
            // 1. Backroom door (SM_Door): inside SM_WallDoor (rotY=90). Pivot already at hinge edge (x=0..-1.146).
            InteractiveDoor backroomDoor = ConfigureExistingMeshDoor(
                "SM_Door",
                closedYaw: 90f,
                openAngle: -90f,
                carveWhenClosed: true,
                allowAutoOpen: false);

            // 2. Front entrance door (SM_Door.002): inside SM_WallDoor.002 (rotY=0).
            //    Solid BoxCollider blocks player; allowAutoOpen=true & carveWhenClosed=false lets Customers path & swing it open smoothly!
            ConfigureExistingMeshDoor(
                "SM_Door.002",
                closedYaw: 0f,
                openAngle: -90f,
                carveWhenClosed: false,
                allowAutoOpen: true);

            // 3. Rear dumpster exit door (SM_Door.002 (1)): inside SM_WallDoor.002 (1) (rotY=180).
            ConfigureExistingMeshDoor(
                "SM_Door.002 (1)",
                closedYaw: 180f,
                openAngle: -90f,
                carveWhenClosed: true,
                allowAutoOpen: false);

            // 4. Walk-In Freezer interactive hinged door in the dark backroom
            BuildWalkInFreezerDoor();

            return backroomDoor;
        }

        private static InteractiveDoor ConfigureExistingMeshDoor(string doorName, float closedYaw, float openAngle, bool carveWhenClosed, bool allowAutoOpen)
        {
            GameObject door = GameObject.Find(doorName);
            if (door == null)
            {
                Debug.LogWarning($"[RopuchSceneUpgradeTool] Door not found: {doorName}");
                return null;
            }

            // Reset to clean closed flush rotation around its edge hinge pivot
            Vector3 e = door.transform.localEulerAngles;
            door.transform.localEulerAngles = new Vector3(0f, closedYaw, 0f);

            // Remove/disable disabled MeshCollider and replace with clean solid BoxCollider fitted to mesh localBounds
            foreach (var mc in door.GetComponents<MeshCollider>())
            {
                Object.DestroyImmediate(mc);
            }

            BoxCollider box = door.GetComponent<BoxCollider>();
            if (box == null) box = door.AddComponent<BoxCollider>();
            MeshFilter mf = door.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                Bounds b = mf.sharedMesh.bounds;
                box.center = b.center;
                box.size = new Vector3(b.size.x, b.size.y, Mathf.Max(0.14f, b.size.z * 0.55f));
            }
            else
            {
                box.center = new Vector3(-0.573f, 0.015f, 0.093f);
                box.size = new Vector3(1.146f, 2.34f, 0.16f);
            }
            box.isTrigger = false;
            box.enabled = true;

            // Keep NavMeshModifier ignoreFromBuild=true so static bake ignores the dynamic door leaf
            NavMeshModifier mod = door.GetComponent<NavMeshModifier>();
            if (mod == null) mod = door.AddComponent<NavMeshModifier>();
            mod.ignoreFromBuild = true;

            // Add NavMeshObstacle fitted to door leaf
            NavMeshObstacle obs = door.GetComponent<NavMeshObstacle>();
            if (obs == null) obs = door.AddComponent<NavMeshObstacle>();
            obs.shape = NavMeshObstacleShape.Box;
            obs.center = box.center;
            obs.size = new Vector3(box.size.x, box.size.y, 0.24f);
            obs.carving = carveWhenClosed;
            obs.enabled = carveWhenClosed;

            InteractiveDoor idoor = door.GetComponent<InteractiveDoor>();
            if (idoor == null) idoor = door.AddComponent<InteractiveDoor>();
            var so = new SerializedObject(idoor);
            so.FindProperty("hingeTransform").objectReferenceValue = door.transform;
            so.FindProperty("openAngle").floatValue = openAngle;
            so.FindProperty("openSpeed").floatValue = 4.8f;
            so.FindProperty("startOpen").boolValue = false;
            so.FindProperty("navObstacle").objectReferenceValue = obs;
            so.FindProperty("carveNavMeshWhenClosed").boolValue = carveWhenClosed;
            so.FindProperty("allowEntityAutoOpen").boolValue = allowAutoOpen;
            so.ApplyModifiedPropertiesWithoutUndo();

            return idoor;
        }

        private static void BuildWalkInFreezerDoor()
        {
            GameObject freezerRoot = GameObject.Find("WalkInFreezer");
            if (freezerRoot == null) return;

            Transform oldHinge = freezerRoot.transform.Find("FreezerDoor_Hinge");
            if (oldHinge != null) Object.DestroyImmediate(oldHinge.gameObject);

            // Hinge positioned at front-left edge of the freezer chest/alcove
            GameObject hinge = new GameObject("FreezerDoor_Hinge");
            hinge.transform.SetParent(freezerRoot.transform, false);
            hinge.transform.localPosition = new Vector3(-0.72f, 0f, -0.82f);
            hinge.transform.localRotation = Quaternion.identity;

            // Heavy steel walk-in freezer door leaf swinging cleanly around hinge edge
            GameObject leaf = GameObject.CreatePrimitive(PrimitiveType.Cube);
            leaf.name = "FreezerDoor_Leaf";
            leaf.transform.SetParent(hinge.transform, false);
            leaf.transform.localPosition = new Vector3(0.55f, 1.05f, 0f);
            leaf.transform.localScale = new Vector3(1.10f, 2.10f, 0.10f);

            Material metalMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/RetroStyleGames/GasStation/Materials/M_RSG_IceFreezer.mat");
            if (metalMat != null) leaf.GetComponent<Renderer>().sharedMaterial = metalMat;

            // Handle bar on the door (explicit URP material so never pink)
            GameObject handle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            handle.name = "FreezerDoor_Handle";
            Object.DestroyImmediate(handle.GetComponent<Collider>());
            handle.transform.SetParent(leaf.transform, false);
            handle.transform.localPosition = new Vector3(0.36f, 0.0f, -0.75f);
            handle.transform.localScale = new Vector3(0.08f, 0.24f, 0.8f);
            Material handleMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/RetroStyleGames/GasStation/Materials/M_RSG_Shelf.mat");
            if (handleMat != null) handle.GetComponent<Renderer>().sharedMaterial = handleMat;

            // Ensure TaintedMeat_Visual inside the freezer uses valid dark crimson URP/Lit material (never pink!)
            Transform meatT = freezerRoot.transform.Find("TaintedMeat_Visual");
            if (meatT != null)
            {
                var mr = meatT.GetComponent<Renderer>();
                Material meatMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/M_Ropuch_TaintedMeat.mat");
                Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
                if (meatMat != null && urpLit != null)
                {
                    meatMat.shader = urpLit;
                    meatMat.SetColor("_BaseColor", new Color(0.32f, 0.04f, 0.04f));
                    meatMat.SetFloat("_Smoothness", 0.65f);
                    meatMat.EnableKeyword("_EMISSION");
                    meatMat.SetColor("_EmissionColor", new Color(0.28f, 0.02f, 0.02f));
                    EditorUtility.SetDirty(meatMat);
                    if (mr != null) mr.sharedMaterial = meatMat;
                }
            }

            // NavMeshModifier ignore + dynamic NavMeshObstacle
            var mod = leaf.AddComponent<NavMeshModifier>();
            mod.ignoreFromBuild = true;
            var obs = leaf.AddComponent<NavMeshObstacle>();
            obs.shape = NavMeshObstacleShape.Box;
            obs.size = new Vector3(1.0f, 1.0f, 1.8f);
            obs.carving = true;

            InteractiveDoor idoor = hinge.AddComponent<InteractiveDoor>();
            var so = new SerializedObject(idoor);
            so.FindProperty("hingeTransform").objectReferenceValue = hinge.transform;
            so.FindProperty("openAngle").floatValue = 95f;
            so.FindProperty("openSpeed").floatValue = 4.2f;
            so.FindProperty("startOpen").boolValue = false;
            so.FindProperty("navObstacle").objectReferenceValue = obs;
            so.FindProperty("carveNavMeshWhenClosed").boolValue = true;
            so.FindProperty("allowEntityAutoOpen").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // =========================================================================
        // 4. BACKROOM CCTV CAM + COUNTER POLISH
        // =========================================================================

        private static void SetupBackroomCctvAndPolishCounter()
        {
            GameObject cctvRoot = GameObject.Find("--- CCTV SYSTEM ---");
            CCTVMonitor monitor = Object.FindFirstObjectByType<CCTVMonitor>();
            if (cctvRoot != null && monitor != null)
            {
                // Add 4th CCTV Camera: Backroom / Freezer Hallway Cam so Stage 3 Mutant is clearly visible on CCTV!
                GameObject existingCam4 = GameObject.Find("CCTV_Cam04_Backroom");
                Camera cam4;
                if (existingCam4 != null)
                {
                    cam4 = existingCam4.GetComponent<Camera>();
                    existingCam4.transform.position = new Vector3(5.78f, 2.72f, 16.15f);
                    existingCam4.transform.LookAt(new Vector3(6.35f, 1.10f, 19.65f));
                }
                else
                {
                    GameObject go = new GameObject("CCTV_Cam04_Backroom");
                    go.transform.SetParent(cctvRoot.transform, false);
                    go.transform.position = new Vector3(5.78f, 2.72f, 16.15f);
                    go.transform.LookAt(new Vector3(6.35f, 1.10f, 19.65f));
                    cam4 = go.AddComponent<Camera>();
                    cam4.fieldOfView = 64f;
                    cam4.nearClipPlane = 0.1f;
                    cam4.farClipPlane = 25f;
                    cam4.enabled = false;
                }

                var so = new SerializedObject(monitor);
                SerializedProperty feeds = so.FindProperty("feeds");
                if (feeds != null && feeds.arraySize < 4)
                {
                    feeds.arraySize = 4;
                    feeds.GetArrayElementAtIndex(3).FindPropertyRelative("label").stringValue = "KAM 04 - ZAPLECZE";
                    feeds.GetArrayElementAtIndex(3).FindPropertyRelative("camera").objectReferenceValue = cam4;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }

                // Polish oversized CRT worldCamLabel so it sits cleanly inside monitor bezel
                var lblProp = so.FindProperty("worldCamLabel");
                if (lblProp != null && lblProp.objectReferenceValue is TextMeshPro tmp)
                {
                    tmp.fontSize = 0.52f;
                    tmp.transform.localPosition = new Vector3(0f, 0.25f, -0.175f);
                    tmp.rectTransform.sizeDelta = new Vector2(0.60f, 0.14f);
                }
            }

            // Move Pickup_SodaCooler slightly out of front window center so player has clear sightline to Stage 2 Mutant
            GameObject sodaCooler = GameObject.Find("Pickup_SodaCooler");
            if (sodaCooler != null)
            {
                sodaCooler.transform.position = new Vector3(1.15f, 0.85f, 12.60f);
                foreach (var tmp in sodaCooler.GetComponentsInChildren<TextMeshPro>(true))
                {
                    tmp.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                }
            }
        }

        private static void WireCustomerSpawnerPrefabs(GameObject[] prefabs)
        {
            CustomerSpawner spawner = Object.FindFirstObjectByType<CustomerSpawner>();
            if (spawner == null || prefabs == null || prefabs.Length == 0) return;

            var so = new SerializedObject(spawner);
            SerializedProperty prop = so.FindProperty("npcPrefabs");
            prop.arraySize = prefabs.Length;
            for (int i = 0; i < prefabs.Length; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = prefabs[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log($"[RopuchSceneUpgradeTool] Wired {prefabs.Length} animated Humanoid prefabs into CustomerSpawner.");
        }

        // =========================================================================
        // 5. END-OF-SHIFT UI SCREENS (POLICE REPORT, FIRED NOTICE, VICTORY PAYCHECK)
        // =========================================================================

        private static void UpgradeEndScreenPanels()
        {
            UIManager ui = Object.FindFirstObjectByType<UIManager>();
            if (ui == null) return;

            TMP_FontAsset polishFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans_Polish_Dynamic.asset");

            var uiSo = new SerializedObject(ui);

            // Black Fade Overlay
            Transform canvasT = ui.transform;
            Transform existingFade = canvasT.Find("BlackFadeOverlay");
            Image fadeImg;
            if (existingFade != null)
            {
                fadeImg = existingFade.GetComponent<Image>();
            }
            else
            {
                GameObject fadeGo = new GameObject("BlackFadeOverlay");
                fadeGo.transform.SetParent(canvasT, false);
                RectTransform rt = fadeGo.AddComponent<RectTransform>();
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                fadeImg = fadeGo.AddComponent<Image>();
                fadeImg.color = new Color(0f, 0f, 0f, 0f);
                fadeImg.raycastTarget = false;
                Transform firedT = canvasT.Find("EndPanel_Fired");
                if (firedT != null) fadeGo.transform.SetSiblingIndex(firedT.GetSiblingIndex());
                fadeGo.SetActive(false);
            }
            uiSo.FindProperty("blackFadeOverlay").objectReferenceValue = fadeImg;

            // Upgrade EndPanel_Monster -> Diegetic Morning Police Report
            GameObject monsterPanel = uiSo.FindProperty("monsterEndPanel").objectReferenceValue as GameObject;
            if (monsterPanel != null)
            {
                Image bg = monsterPanel.GetComponent<Image>();
                if (bg != null) bg.color = new Color(0.03f, 0.035f, 0.045f, 0.98f);

                SetChildTmp(monsterPanel.transform, "Title", "RAPORT POLICYJNY // 06:15 AM", new Color(0.92f, 0.22f, 0.20f), 44, new Vector2(0f, 190f), new Vector2(1100f, 70f));
                TextMeshProUGUI reportTmp = EnsureChildTmp(monsterPanel.transform, "Subtitle",
                    "06:15 AM — Policja znalazła nocną zmianę sklepu Ropuch opuszczoną. Ślady krwi prowadzą w głąb lasu...",
                    Color.white, 26, new Vector2(0f, 80f), new Vector2(1050f, 110f), polishFont);
                TextMeshProUGUI statsTmp = EnsureChildTmp(monsterPanel.transform, "StatsText", "",
                    new Color(0.74f, 0.80f, 0.78f), 22, new Vector2(0f, -55f), new Vector2(960f, 130f), polishFont);
                MoveButton(monsterPanel.transform, "RestartButton", new Vector2(0f, -185f));

                uiSo.FindProperty("monsterReportText").objectReferenceValue = reportTmp;
                uiSo.FindProperty("monsterStatsText").objectReferenceValue = statsTmp;
            }

            // Upgrade EndPanel_Fired -> Boss Termination Notice + Stats
            GameObject firedPanel = uiSo.FindProperty("firedEndPanel").objectReferenceValue as GameObject;
            if (firedPanel != null)
            {
                SetChildTmp(firedPanel.transform, "Title", "WYPOWIEDZENIE UMOWY // ZWOLNIONY", new Color(1f, 0.68f, 0.25f), 44, new Vector2(0f, 190f), new Vector2(1100f, 70f));
                TextMeshProUGUI reasonTmp = EnsureChildTmp(firedPanel.transform, "Subtitle",
                    "Nocna zmiana zakończona dyscyplinarnie.", Color.white, 25, new Vector2(0f, 85f), new Vector2(1000f, 90f), polishFont);
                TextMeshProUGUI statsTmp = EnsureChildTmp(firedPanel.transform, "StatsText", "",
                    new Color(0.92f, 0.85f, 0.72f), 22, new Vector2(0f, -45f), new Vector2(960f, 130f), polishFont);
                MoveButton(firedPanel.transform, "RestartButton", new Vector2(0f, -185f));

                uiSo.FindProperty("firedReasonText").objectReferenceValue = reasonTmp;
                uiSo.FindProperty("firedStatsText").objectReferenceValue = statsTmp;
            }

            // Upgrade EndPanel_Victory -> 06:00 AM Dawn + Paycheck + Stats
            GameObject victoryPanel = uiSo.FindProperty("victoryEndPanel").objectReferenceValue as GameObject;
            if (victoryPanel != null)
            {
                Image bg = victoryPanel.GetComponent<Image>();
                if (bg != null) bg.color = new Color(0.05f, 0.11f, 0.09f, 0.90f);

                SetChildTmp(victoryPanel.transform, "Title", "06:00 AM — KONIEC ZMIANY", new Color(0.45f, 1f, 0.58f), 46, new Vector2(0f, 200f), new Vector2(1100f, 75f));
                TextMeshProUGUI sumTmp = EnsureChildTmp(victoryPanel.transform, "Subtitle",
                    "Przetrwałeś nocną zmianę w Ropuchu. Pierwsze światło dnia rozprasza mgłę nad lasem.",
                    Color.white, 25, new Vector2(0f, 95f), new Vector2(1050f, 90f), polishFont);
                TextMeshProUGUI statsTmp = EnsureChildTmp(victoryPanel.transform, "StatsText", "",
                    new Color(0.75f, 1f, 0.80f), 23, new Vector2(0f, -45f), new Vector2(980f, 160f), polishFont);
                MoveButton(victoryPanel.transform, "RestartButton", new Vector2(0f, -195f));

                uiSo.FindProperty("victorySummaryText").objectReferenceValue = sumTmp;
                uiSo.FindProperty("victoryStatsText").objectReferenceValue = statsTmp;
            }

            uiSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetChildTmp(Transform parent, string name, string text, Color col, int fontSize, Vector2 pos, Vector2 size)
        {
            Transform t = parent.Find(name);
            if (t == null) return;
            var tmp = t.GetComponent<TextMeshProUGUI>();
            if (tmp == null) return;
            tmp.text = text;
            tmp.color = col;
            tmp.fontSize = fontSize;
            tmp.rectTransform.anchoredPosition = pos;
            tmp.rectTransform.sizeDelta = size;
        }

        private static TextMeshProUGUI EnsureChildTmp(Transform parent, string name, string text, Color col, int fontSize, Vector2 pos, Vector2 size, TMP_FontAsset font)
        {
            Transform t = parent.Find(name);
            TextMeshProUGUI tmp;
            if (t != null)
            {
                tmp = t.GetComponent<TextMeshProUGUI>();
            }
            else
            {
                GameObject go = new GameObject(name);
                go.transform.SetParent(parent, false);
                RectTransform rt = go.AddComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                tmp = go.AddComponent<TextMeshProUGUI>();
                if (font != null) tmp.font = font;
                tmp.alignment = TextAlignmentOptions.Center;
            }
            tmp.text = text;
            tmp.color = col;
            tmp.fontSize = fontSize;
            tmp.rectTransform.anchoredPosition = pos;
            tmp.rectTransform.sizeDelta = size;
            return tmp;
        }

        private static void MoveButton(Transform parent, string btnName, Vector2 pos)
        {
            Transform t = parent.Find(btnName);
            if (t != null && t is RectTransform rt)
            {
                rt.anchoredPosition = pos;
            }
        }

        // =========================================================================
        // 6. POPULATE STORE SHELVES, BEVERAGE COOLERS & PROPS + SOLID COLLIDERS
        // =========================================================================

        private static void PopulateStoreShelvesAndProps()
        {
            GameObject oldExtra = GameObject.Find("--- POPULATED STORE SHELVES & PROPS ---");
            if (oldExtra != null) Object.DestroyImmediate(oldExtra);

            GameObject root = new GameObject("--- POPULATED STORE SHELVES & PROPS ---");

            GameObject shelfPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/RetroStyleGames/GasStation/Prefabs/P_RSG_Shelf.prefab");
            GameObject coolerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/RetroStyleGames/GasStation/Prefabs/P_RSG_IceFreezer.prefab");
            GameObject sodaPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/RetroStyleGames/GasStation/Prefabs/P_RSG_SodaCan.prefab");
            GameObject foodPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/RetroStyleGames/GasStation/Prefabs/P_RSG_FoodCan.prefab");
            GameObject waterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/RetroStyleGames/GasStation/Prefabs/P_RSG_WaterBottle.prefab");

            GameObject[] products = new[] { sodaPrefab, foodPrefab, waterPrefab }.Where(p => p != null).ToArray();

            // Place shelves cleanly preserving wide customer walkway (Z = 12.6..14.6) from front door (-1, 12) to counter (3.95, 14.1)
            (Vector3 pos, float yaw, bool stock)[] shelfPlacements =
            {
                // Row 1 left gondola (matches Restock_Shelf_A & existing floating cans!)
                (new Vector3(-0.06f, 0.01f, 15.52f), 0f, true),
                // Row 2 back aisle gondolas (matches Restock_Shelf_C + right pair)
                (new Vector3(0.31f, 0.01f, 18.40f), 0f, true),
                (new Vector3(2.35f, 0.01f, 18.40f), 0f, true),
                // West wall shelves (matches existing floating water bottles + rear west wall)
                (new Vector3(-2.22f, 0.01f, 13.35f), 90f, true),
                (new Vector3(-2.22f, 0.01f, 19.65f), 90f, true),
                // North wall shelf beside beverage coolers
                (new Vector3(1.15f, 0.01f, 21.28f), 180f, true),
                // Backroom storage shelf
                (new Vector3(5.65f, 0.01f, 21.28f), 180f, true)
            };

            System.Random rng = new System.Random(2026);
            int idx = 0;
            foreach (var sp in shelfPlacements)
            {
                idx++;
                if (shelfPrefab == null) continue;
                GameObject sh = (GameObject)PrefabUtility.InstantiatePrefab(shelfPrefab);
                sh.name = $"Ropuch_Shelf_{idx:00}";
                sh.transform.SetParent(root.transform, false);
                sh.transform.position = sp.pos;
                sh.transform.rotation = Quaternion.Euler(0f, sp.yaw, 0f);
                EnsureSolidBoxCollider(sh);

                if (sp.stock && products.Length > 0)
                {
                    StockShelfWithProducts(sh.transform, products, rng);
                }
            }

            // Also stock the existing SM_Shelf at (2.35, 0.01, 15.52) with extra products & ensure solid collider
            GameObject existingShelf = GameObject.Find("SM_Shelf");
            if (existingShelf != null)
            {
                EnsureSolidBoxCollider(existingShelf);
                if (products.Length > 0) StockShelfWithProducts(existingShelf.transform, products, rng);
            }

            // Beverage coolers along north wall (left of rear exit door)
            if (coolerPrefab != null)
            {
                (Vector3 pos, float yaw)[] coolers =
                {
                    (new Vector3(-1.60f, 0.06f, 21.20f), 180f),
                    (new Vector3(-0.20f, 0.06f, 21.20f), 180f)
                };
                for (int i = 0; i < coolers.Length; i++)
                {
                    GameObject c = (GameObject)PrefabUtility.InstantiatePrefab(coolerPrefab);
                    c.name = $"Ropuch_BeverageCooler_{i + 1:00}";
                    c.transform.SetParent(root.transform, false);
                    c.transform.position = coolers[i].pos;
                    c.transform.rotation = Quaternion.Euler(0f, coolers[i].yaw, 0f);
                    EnsureSolidBoxCollider(c);
                }
            }

            // Cardboard product boxes stacked near shelves & in backroom
            Material boxMat = MakeCustomerMat("M_Ropuch_CardboardBox", new Color(0.54f, 0.39f, 0.23f),
                AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/Repaired/T_Repaired_Fabric.png"), null, 0.12f);
            (Vector3 pos, Vector3 scale, float yaw)[] boxes =
            {
                (new Vector3(-2.25f, 0.22f, 15.10f), new Vector3(0.48f, 0.44f, 0.42f), 12f),
                (new Vector3(-2.22f, 0.62f, 15.12f), new Vector3(0.40f, 0.36f, 0.38f), -8f),
                (new Vector3(4.15f, 0.22f, 21.35f), new Vector3(0.55f, 0.44f, 0.46f), 5f),
                (new Vector3(6.95f, 0.24f, 16.05f), new Vector3(0.52f, 0.48f, 0.48f), 18f),
                (new Vector3(6.95f, 0.68f, 16.08f), new Vector3(0.42f, 0.40f, 0.42f), -14f),
                (new Vector3(7.15f, 0.24f, 19.05f), new Vector3(0.50f, 0.48f, 0.44f), 6f)
            };
            for (int i = 0; i < boxes.Length; i++)
            {
                GameObject b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                b.name = $"ProductBox_{i + 1:00}";
                b.transform.SetParent(root.transform, false);
                b.transform.position = boxes[i].pos;
                b.transform.rotation = Quaternion.Euler(0f, boxes[i].yaw, 0f);
                b.transform.localScale = boxes[i].scale;
                b.GetComponent<Renderer>().sharedMaterial = boxMat;
            }

            // Counter impulse props (cans & water bottles neatly beside cash register)
            if (sodaPrefab != null && waterPrefab != null)
            {
                PlaceCounterProp(root.transform, sodaPrefab, new Vector3(4.96f, 1.07f, 14.88f), 15f);
                PlaceCounterProp(root.transform, sodaPrefab, new Vector3(5.06f, 1.07f, 14.95f), -22f);
                PlaceCounterProp(root.transform, waterPrefab, new Vector3(4.92f, 1.07f, 14.72f), 40f);
            }

            // Ensure solid colliders on SM_ShopCounter and all existing interior furniture
            GameObject counter = GameObject.Find("SM_ShopCounter");
            if (counter != null) EnsureSolidBoxCollider(counter);

            Debug.Log("[RopuchSceneUpgradeTool] Populated Ropuch store with shelves, beverage coolers, products, boxes & counter props.");
        }

        private static void StockShelfWithProducts(Transform shelfTransform, GameObject[] productPrefabs, System.Random rng)
        {
            // Shelf tiers at Y = 0.62, 1.02, 1.42, 1.82; X = -0.44 .. +0.44; Z = -0.18 / +0.18
            float[] tierYs = { 0.62f, 1.02f, 1.42f, 1.82f };
            float[] rowZs = { -0.18f, 0.18f };

            foreach (float y in tierYs)
            {
                GameObject tierPrefab = productPrefabs[rng.Next(productPrefabs.Length)];
                foreach (float z in rowZs)
                {
                    for (float x = -0.42f; x <= 0.43f; x += 0.15f)
                    {
                        if (rng.NextDouble() < 0.22) continue; // Natural slight gaps
                        GameObject item = (GameObject)PrefabUtility.InstantiatePrefab(tierPrefab);
                        item.transform.SetParent(shelfTransform, false);
                        item.transform.localPosition = new Vector3(x + (float)(rng.NextDouble() - 0.5) * 0.02f, y, z);
                        item.transform.localRotation = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
                        // Strip tiny rigidbodies/colliders from decorative shelf cans so NavMesh & physics stay ultra-clean
                        foreach (var rb in item.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(rb);
                        foreach (var col in item.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col);
                    }
                }
            }
        }

        private static void PlaceCounterProp(Transform parent, GameObject prefab, Vector3 worldPos, float yaw)
        {
            GameObject item = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            item.transform.SetParent(parent, false);
            item.transform.position = worldPos;
            item.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            foreach (var rb in item.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(rb);
            foreach (var col in item.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col);
        }

        private static void EnsureSolidBoxCollider(GameObject go)
        {
            if (go.GetComponent<Collider>() != null)
            {
                foreach (var c in go.GetComponents<Collider>()) c.enabled = true;
                return;
            }
            BoxCollider bc = go.AddComponent<BoxCollider>();
            MeshFilter mf = go.GetComponentInChildren<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                bc.center = mf.sharedMesh.bounds.center;
                bc.size = mf.sharedMesh.bounds.size;
            }
        }

        // =========================================================================
        // 7. NAVMESH REBAKE
        // =========================================================================

        private static void RebakeNavMesh()
        {
            NavMeshSurface surface = Object.FindFirstObjectByType<NavMeshSurface>();
            if (surface == null)
            {
                GameObject navRoot = new GameObject("NavMeshSurface_Ropuch");
                surface = navRoot.AddComponent<NavMeshSurface>();
            }
            surface.collectObjects = CollectObjects.All;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.overrideVoxelSize = true;
            surface.voxelSize = 0.06f;
            surface.BuildNavMesh();
            Debug.Log("[RopuchSceneUpgradeTool] NavMeshSurface rebaked cleanly!");
        }
    }
}
