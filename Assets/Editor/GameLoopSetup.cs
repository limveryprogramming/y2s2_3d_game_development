using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// summary
// Editor tools for the night flow and Bearly's model. Safe to run again.
//
// Tools > Game Loop > Setup Bearly Model
//   1. Imports bear still / bear jumpscare / bear jumpscare cam FBX as Generic (clips BearlyIdle, BearlyJumpscare, BearlyJumpscareCamera).
//   2. Builds Assets/Animation/Bearly/BearlyAnimController.controller:
//      Idle (default) + Jumpscare (Any State, Jumpscare trigger), Active bool.
//   3. JumpscareCamera_Bearly.asset (copy of Sheepy's, with Bearly's camera clip) -> Profile_Bearly.
//   4. BearlySetup.prefab: the placeholder capsule mesh goes, bear still.fbx becomes the "Model" child
//      (sized to the capsule: 2 units tall, feet at the bottom), Animator added and linked.
//
// Tools > Game Loop > Setup Night Flow Scenes
//   Sets every door of the night flow from the DoorRules table (target scene + lock), e.g.
//   Hallway: StoreRoomDoor -> StoreRoom, KitchenDoor -> Kitchen after the power is on,
//            LeaveDoor = clock out (ClockOutDoor, task 5) -> MainMenu save slots;
//   StoreRoom exit -> Hallway; Kitchen -> Hallway at 6 AM, Kitchen -> FreezerRoom once a night (Lock After Left);
//   FreezerRoom exit -> Kitchen.
//
// Tools > Game Loop > Copy Hallway Doors To Kitchen
//   Copies the Hallway's KitchenDoor and Freezer doors into the Kitchen (same world position), then sets the doors.
//
// Tools > Game Loop > Run All
public static class GameLoopSetup
{
    private const string BearlyModelPath = "Assets/3DModels/Animatronic/Bearly/bear still.fbx";
    private const string BearlyJumpscarePath = "Assets/Animation/Bearly/bear jumpscare.fbx";
    private const string BearlyCameraPath = "Assets/Animation/Bearly/bear jumpscare cam.fbx";
    private const string BearlyControllerPath = "Assets/Animation/Bearly/BearlyAnimController.controller";
    private const string BearlyPrefabPath = "Assets/Prefeb/animatronic/BearlySetup.prefab";

    private const string SettingsFolder = "Assets/Settings/Animatronic";
    private const string SheepyCameraPath = SettingsFolder + "/JumpscareCamera_Sheepy.asset";
    private const string BearlyCameraSettingsPath = SettingsFolder + "/JumpscareCamera_Bearly.asset";
    private const string BearlyProfilePath = SettingsFolder + "/Profile_Bearly.asset";

    private const string ModelChildName = "Model";
    private const float ModelHeight = 2f;      // the placeholder capsule: 2 units tall
    private const float ModelFeetY = -1f;      // centred on the pivot
    // bear still.fbx faces Unity's -X (like sheepy.fbx); +90 makes it face +Z, the way the code turns him to the player
    private const float ModelYaw = 90f;


    // Run once automatically when this file exists in the project root (deleted after the run)
    private const string AutoRunFlag = "RunGameLoopSetup.flag";
    private const string DoorsOnlyFlag = "RunGameLoopDoors.flag";

    [MenuItem("Tools/Game Loop/Setup Bearly Model")]
    private static void BearlyMenu() { if (NotPlaying()) SetupBearlyModel(); }

    [MenuItem("Tools/Game Loop/Setup Night Flow Scenes")]
    private static void ScenesMenu() { if (NotPlaying()) SetupNightFlowScenes(); }

    [MenuItem("Tools/Game Loop/Copy Hallway Doors To Kitchen")]
    private static void CopyDoorsMenu() { if (NotPlaying()) { AddPlayerUIToKitchen(); CopyHallwayDoorsToKitchen(); SetupNightFlowScenes(); } }

    [MenuItem("Tools/Game Loop/Run All")]
    private static void RunAllMenu() { if (NotPlaying()) RunAll(); }

    public static void RunAll()
    {
        SetupBearlyModel();
        AddPlayerUIToKitchen();
        SetupNightFlowScenes();
    }

    [InitializeOnLoadMethod]
    private static void AutoRun()
    {
        bool all = File.Exists(AutoRunFlag), doors = File.Exists(DoorsOnlyFlag);
        if ((!all && !doors) || Application.isBatchMode) return;
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            File.Delete(AutoRunFlag);
            File.Delete(DoorsOnlyFlag);
            Debug.Log("[GameLoopSetup] auto run started");
            try { if (all) RunAll(); else SetupNightFlowScenes(); }
            catch (System.Exception e) { Debug.LogException(e); }
            Debug.Log("[GameLoopSetup] auto run finished");
        };
    }

    // ---------- Bearly ----------

    public static void SetupBearlyModel()
    {
        ImportAsGeneric(BearlyModelPath, "BearlyIdle", true);
        ImportAsGeneric(BearlyJumpscarePath, "BearlyJumpscare", false);
        ImportAsGeneric(BearlyCameraPath, "BearlyJumpscareCamera", false);

        AnimationClip idle = LoadClip(BearlyModelPath);
        AnimationClip jumpscare = LoadClip(BearlyJumpscarePath);
        AnimationClip cameraClip = LoadClip(BearlyCameraPath);
        if (jumpscare == null) Debug.LogWarning("[GameLoopSetup] no clip in " + BearlyJumpscarePath + ", Bearly has no jumpscare animation.");

        AnimatorController controller = BuildBearlyController(idle, jumpscare);
        SetupBearlyCamera(jumpscare, cameraClip);
        PutBearlyModelInPrefab(controller);

        AssetDatabase.SaveAssets();
        Debug.Log("[GameLoopSetup] Bearly model + Animator ready");
    }

    private static void ImportAsGeneric(string path, string clipName, bool loop)
    {
        ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
        if (importer == null)
        {
            Debug.LogError("[GameLoopSetup] no model at " + path);
            return;
        }

        importer.animationType = ModelImporterAnimationType.Generic;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.importAnimation = true;

        ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
        if (clips.Length > 0)
        {
            ModelImporterClipAnimation clip = clips[0];
            clip.name = clipName;
            clip.loopTime = loop;
            clip.loopPose = false;
            importer.clipAnimations = new[] { clip };
        }

        importer.SaveAndReimport();
    }

    private static AnimationClip LoadClip(string path)
    {
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
        {
            AnimationClip clip = asset as AnimationClip;
            if (clip != null && !clip.name.StartsWith("__preview__")) return clip;
        }
        return null;
    }

    private static AnimatorController BuildBearlyController(AnimationClip idle, AnimationClip jumpscare)
    {
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(BearlyControllerPath) != null)
            AssetDatabase.DeleteAsset(BearlyControllerPath);

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(BearlyControllerPath);
        controller.AddParameter("Active", AnimatorControllerParameterType.Bool);
        controller.AddParameter("Jumpscare", AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine sm = controller.layers[0].stateMachine;

        AnimatorState idleState = sm.AddState("Idle", new Vector3(300f, 100f, 0f));
        idleState.motion = idle;
        sm.defaultState = idleState;

        if (jumpscare != null)
        {
            AnimatorState scare = sm.AddState("Jumpscare", new Vector3(300f, 250f, 0f));
            scare.motion = jumpscare;

            AnimatorStateTransition toScare = sm.AddAnyStateTransition(scare);
            toScare.AddCondition(AnimatorConditionMode.If, 0f, "Jumpscare");
            toScare.hasExitTime = false;
            toScare.duration = 0.05f;
            toScare.canTransitionToSelf = false;
        }

        EditorUtility.SetDirty(controller);
        return controller;
    }

    // Copy Sheepy's jumpscare camera settings and point them at Bearly's camera clip
    private static void SetupBearlyCamera(AnimationClip jumpscare, AnimationClip cameraClip)
    {
        JumpscareCameraSettings settings = AssetDatabase.LoadAssetAtPath<JumpscareCameraSettings>(BearlyCameraSettingsPath);
        if (settings == null)
        {
            JumpscareCameraSettings sheepy = AssetDatabase.LoadAssetAtPath<JumpscareCameraSettings>(SheepyCameraPath);
            settings = sheepy != null ? Object.Instantiate(sheepy) : ScriptableObject.CreateInstance<JumpscareCameraSettings>();
            AssetDatabase.CreateAsset(settings, BearlyCameraSettingsPath);
        }

        SerializedObject so = new SerializedObject(settings);
        string cameraNode = FindCameraNode(cameraClip) ?? FindCameraNode(jumpscare) ?? FindCameraInModel(BearlyCameraPath);
        if (cameraNode != null && cameraClip != null)
        {
            so.FindProperty("animatedCameraName").stringValue = cameraNode;
            so.FindProperty("animatedCameraClip").objectReferenceValue = cameraClip;
        }
        else
        {
            // no Maya camera found: the rig places the camera in front of the face in code
            so.FindProperty("animatedCameraName").stringValue = "";
            so.FindProperty("animatedCameraClip").objectReferenceValue = null;
            Debug.LogWarning("[GameLoopSetup] no camera node in Bearly's clips, the jumpscare camera is placed in front of the face.");
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(settings);

        AnimatronicProfile profile = AssetDatabase.LoadAssetAtPath<AnimatronicProfile>(BearlyProfilePath);
        if (profile != null)
        {
            SerializedObject p = new SerializedObject(profile);
            SerializedProperty cam = p.FindProperty("jumpscareCamera");
            if (cam != null && cam.objectReferenceValue == null)
            {
                cam.objectReferenceValue = settings;
                p.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(profile);
            }
        }
        Debug.Log("[GameLoopSetup] Bearly jumpscare camera: node '" + cameraNode + "'");
    }

    // the name of the animated node whose name contains "camera" (Maya's camera1)
    private static string FindCameraNode(AnimationClip clip)
    {
        if (clip == null) return null;
        foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(clip))
        {
            if (string.IsNullOrEmpty(b.path)) continue;
            string node = b.path.Substring(b.path.LastIndexOf('/') + 1);
            if (node.ToLowerInvariant().Contains("camera")) return node;
        }
        return null;
    }

    // the camera FBX animates its own root (Maya's camera1), so the clip has no path: take the node's name from the FBX
    private static string FindCameraInModel(string path)
    {
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (model == null) return null;
        // a single-node FBX: Unity renames the root after the file, the Maya name was camera1 (like Sheepy's)
        foreach (Camera cam in model.GetComponentsInChildren<Camera>(true))
            return cam.transform == model.transform ? "camera1" : cam.name;
        foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
        {
            if (t.name.ToLowerInvariant().Contains("camera") && t != model.transform) return t.name;
        }
        return null;
    }

    private static void PutBearlyModelInPrefab(AnimatorController controller)
    {
        GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(BearlyModelPath);
        if (modelAsset == null)
        {
            Debug.LogError("[GameLoopSetup] no model at " + BearlyModelPath);
            return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(BearlyPrefabPath);
        try
        {
            BearlyAnimatronic bearly = root.GetComponentInChildren<BearlyAnimatronic>(true);
            if (bearly == null)
            {
                Debug.LogError("[GameLoopSetup] no BearlyAnimatronic in " + BearlyPrefabPath);
                return;
            }
            Transform body = bearly.transform;

            // the placeholder capsule mesh goes away (the collider stays)
            MeshRenderer capsuleRenderer = body.GetComponent<MeshRenderer>();
            if (capsuleRenderer != null) Object.DestroyImmediate(capsuleRenderer);
            MeshFilter capsuleFilter = body.GetComponent<MeshFilter>();
            if (capsuleFilter != null) Object.DestroyImmediate(capsuleFilter);

            Transform model = body.Find(ModelChildName);
            if (model == null)
            {
                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, body);
                instance.name = ModelChildName;
                model = instance.transform;
            }
            model.localPosition = Vector3.zero;
            model.localRotation = Quaternion.Euler(0f, ModelYaw, 0f);
            model.localScale = Vector3.one;
            FitModel(body, model);

            Animator animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.gameObject.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;     // Bearly teleports, the animation must not move him
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            SerializedObject so = new SerializedObject(bearly);
            SerializedProperty animProp = so.FindProperty("animator");
            if (animProp != null) animProp.objectReferenceValue = animator;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, BearlyPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // scale the model to the capsule's height and stand its feet at the capsule's bottom, centred
    private static void FitModel(Transform root, Transform model)
    {
        if (!TryGetLocalBounds(root, model, out Bounds bounds) || bounds.size.y < 0.0001f)
        {
            Debug.LogWarning("[GameLoopSetup] Bearly model has no renderers to measure, size it by hand.");
            return;
        }

        model.localScale = Vector3.one * (ModelHeight / bounds.size.y);
        TryGetLocalBounds(root, model, out bounds);
        model.localPosition += new Vector3(-bounds.center.x, ModelFeetY - bounds.min.y, -bounds.center.z);
    }

    private static bool TryGetLocalBounds(Transform root, Transform model, out Bounds bounds)
    {
        bounds = new Bounds();
        bool found = false;
        foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
        {
            Bounds b = r.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = new Vector3(
                    (i & 1) == 0 ? b.min.x : b.max.x,
                    (i & 2) == 0 ? b.min.y : b.max.y,
                    (i & 4) == 0 ? b.min.z : b.max.z);
                Vector3 local = root.InverseTransformPoint(corner);
                if (!found) { bounds = new Bounds(local, Vector3.zero); found = true; }
                else bounds.Encapsulate(local);
            }
        }
        return found;
    }

    // ---------- scenes ----------

    // How every door of the night flow must be set (scene, door object name, target, lock).
    // ByObjective = opens from that step; Manual = a manager script (StoreRoomManager / KitchenManager) or nothing opens it.
    private struct DoorRule
    {
        public string scene, door, target;
        public SceneDoor.LockMode mode;
        public ObjectiveStage openFrom;
        public bool startLocked, lockAfterLeft, clockOut;
    }

    private static readonly DoorRule[] DoorRules =
    {
        // Hallway: StoreRoomDoor -> StoreRoom (always open), Kitchen after the power is on
        new DoorRule { scene = "Hallway", door = "StoreRoomDoor", target = "StoreRoom", mode = SceneDoor.LockMode.ByObjective, openFrom = ObjectiveStage.GoToStoreRoom },
        new DoorRule { scene = "Hallway", door = "KitchenDoor", target = "Kitchen", mode = SceneDoor.LockMode.ByObjective, openFrom = ObjectiveStage.GetFood },
        new DoorRule { scene = "Hallway", door = "Freezer", target = "FreezerRoom", mode = SceneDoor.LockMode.ByObjective, openFrom = ObjectiveStage.GetFood, lockAfterLeft = true },
        // Hallway LeaveDoor: task 5, clock out -> CLOCK OUT card -> MainMenu save slots. Locked until the power is turned off.
        new DoorRule { scene = "Hallway", door = "LeaveDoor", target = "MainMenu", mode = SceneDoor.LockMode.ByObjective, openFrom = ObjectiveStage.Exit, clockOut = true },
        // Hallway decoration door: stays locked
        new DoorRule { scene = "Hallway", door = "ToiletDoor", target = "Hallway", mode = SceneDoor.LockMode.Manual, startLocked = true },
        // StoreRoom exit: StoreRoomManager locks it while the power is being turned on / off
        new DoorRule { scene = "StoreRoom", door = "DoorMiddlePoint", target = "Hallway", mode = SceneDoor.LockMode.Manual },
        // Kitchen: copies of the Hallway's KitchenDoor / Freezer doors (CopyHallwayDoorsToKitchen).
        // KitchenDoor -> Hallway: locked until 6:00 AM, KitchenManager unlocks it. Freezer -> FreezerRoom once a night.
        new DoorRule { scene = "Kitchen", door = "KitchenDoor", target = "Hallway", mode = SceneDoor.LockMode.Manual, startLocked = true },
        new DoorRule { scene = "Kitchen", door = "FreezerDoor", target = "FreezerRoom", mode = SceneDoor.LockMode.ByObjective, openFrom = ObjectiveStage.GetFood, lockAfterLeft = true },
        // the toilet door in the Map prefab is decoration now
        new DoorRule { scene = "Kitchen", door = "ToiletDoor", target = "Kitchen", mode = SceneDoor.LockMode.Manual, startLocked = true },
        // FreezerRoom exit: opens when the bag is full (GetFood done -> Cook)
        new DoorRule { scene = "FreezerRoom", door = "DoorMiddlePoint", target = "Kitchen", mode = SceneDoor.LockMode.ByObjective, openFrom = ObjectiveStage.Cook },
    };

    // Where the player appears when coming back into a scene through a door (PlayerSpawnPoint).
    // The point is turned to face away from that door, into the room.
    private struct SpawnRule { public string scene, point, cameFrom, door; }

    private static readonly SpawnRule[] SpawnRules =
    {
        new SpawnRule { scene = "Hallway", point = "ComeOutStoreRoomSpawnPoint", cameFrom = "StoreRoom", door = "StoreRoomDoor" },
        new SpawnRule { scene = "Hallway", point = "ComeOutKitchenSpawnPoint", cameFrom = "Kitchen", door = "KitchenDoor" },
    };

    public static void SetupNightFlowScenes()
    {
        foreach (string sceneName in new[] { "Hallway", "StoreRoom", "Kitchen", "FreezerRoom" })
        {
            string path = "Assets/Scenes/" + sceneName + ".unity";
            Scene open = SceneManager.GetSceneByPath(path);
            bool wasLoaded = open.IsValid() && open.isLoaded;
            Scene scene = wasLoaded ? open : EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);

            bool changed = false;
            foreach (DoorRule rule in DoorRules)
            {
                if (rule.scene != sceneName) continue;
                SceneDoor door = FindDoor(scene, rule.door);
                if (door == null)
                {
                    Debug.LogWarning("[GameLoopSetup] " + sceneName + ": no SceneDoor on '" + rule.door + "'");
                    continue;
                }

                SerializedObject so = new SerializedObject(door);
                so.FindProperty("targetScene").stringValue = rule.target;
                so.FindProperty("lockMode").enumValueIndex = (int)rule.mode;
                so.FindProperty("openFromStage").intValue = (int)rule.openFrom;
                so.FindProperty("lockAgain").boolValue = false;
                so.FindProperty("startLocked").boolValue = rule.mode == SceneDoor.LockMode.Manual && rule.startLocked;
                so.FindProperty("lockAfterLeft").boolValue = rule.lockAfterLeft;
                changed |= so.ApplyModifiedPropertiesWithoutUndo();

                ClockOutDoor clockOut = door.GetComponent<ClockOutDoor>();
                if (rule.clockOut && clockOut == null)
                {
                    door.gameObject.AddComponent<ClockOutDoor>();
                    changed = true;
                }
                else if (!rule.clockOut && clockOut != null)
                {
                    Object.DestroyImmediate(clockOut, true);
                    changed = true;
                }
                Debug.Log("[GameLoopSetup] " + sceneName + "/" + rule.door + " -> " + rule.target + " (" + rule.mode
                          + (rule.mode == SceneDoor.LockMode.ByObjective ? " from " + rule.openFrom : rule.startLocked ? ", locked" : "") + ")");
            }

            foreach (SpawnRule rule in SpawnRules)
            {
                if (rule.scene != sceneName) continue;
                changed |= SetupSpawnPoint(scene, rule);
            }

            if (changed)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            if (!wasLoaded) EditorSceneManager.CloseScene(scene, true);
        }
        Debug.Log("[GameLoopSetup] night flow doors ready");
    }

    // ---------- copy the Hallway's Kitchen / Freezer doors into the Kitchen ----------
    // Hallway and Kitchen both use the Map prefab (the whole building), placed differently: the copies are moved
    // by the difference between the two Maps, so they sit on the same door frames.
    // The copies keep their Door prefab connection; DoorRules then points them the Kitchen way.
    // Hallway name -> Kitchen name
    private static readonly string[,] DoorsToCopy = { { "KitchenDoor", "KitchenDoor" }, { "Freezer", "FreezerDoor" } };

    private const string PlayerUIPrefabPath = "Assets/Prefeb/UI Prefeb/PlayerUI.prefab";

    // The Kitchen lost its PlayerUI (hold ring, HintText, crosshair, objective text) in commit beb6c00.
    // Put the shared PlayerUI prefab back, like in every other room, and fill every empty "holdRing" in the Kitchen.
    public static void AddPlayerUIToKitchen()
    {
        Scene kitchen = OpenAdditive("Assets/Scenes/Kitchen.unity", out bool wasLoaded);

        GameObject ui = null;
        foreach (GameObject root in kitchen.GetRootGameObjects())
            if (root.name == "PlayerUI") ui = root;

        if (ui == null)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerUIPrefabPath);
            if (prefab == null)
            {
                Debug.LogError("[GameLoopSetup] no PlayerUI prefab at " + PlayerUIPrefabPath);
                return;
            }
            ui = (GameObject)PrefabUtility.InstantiatePrefab(prefab, kitchen);
            ui.name = "PlayerUI";
            Debug.Log("[GameLoopSetup] PlayerUI added to the Kitchen");
        }

        UnityEngine.UI.Image ring = null;
        foreach (UnityEngine.UI.Image img in ui.GetComponentsInChildren<UnityEngine.UI.Image>(true))
            if (img.name == "HoldRing") ring = img;

        int linked = 0;
        if (ring != null)
        {
            foreach (GameObject root in kitchen.GetRootGameObjects())
            {
                foreach (MonoBehaviour mb in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (mb == null) continue;
                    SerializedObject so = new SerializedObject(mb);
                    SerializedProperty prop = so.FindProperty("holdRing");
                    if (prop == null || prop.propertyType != SerializedPropertyType.ObjectReference || prop.objectReferenceValue != null) continue;
                    prop.objectReferenceValue = ring;
                    if (so.ApplyModifiedPropertiesWithoutUndo())
                    {
                        if (PrefabUtility.IsPartOfPrefabInstance(mb)) PrefabUtility.RecordPrefabInstancePropertyModifications(mb);
                        linked++;
                        Debug.Log("[GameLoopSetup] Kitchen " + mb.name + "." + mb.GetType().Name + ".holdRing -> HoldRing");
                    }
                }
            }
        }
        else Debug.LogWarning("[GameLoopSetup] PlayerUI has no HoldRing image");

        EditorSceneManager.MarkSceneDirty(kitchen);
        EditorSceneManager.SaveScene(kitchen);
        if (!wasLoaded) EditorSceneManager.CloseScene(kitchen, true);
        Debug.Log("[GameLoopSetup] Kitchen PlayerUI ready, " + linked + " hold ring reference(s) linked");
    }

    public static void CopyHallwayDoorsToKitchen()
    {
        Scene hallway = OpenAdditive("Assets/Scenes/Hallway.unity", out bool hallwayWasLoaded);
        Scene kitchen = OpenAdditive("Assets/Scenes/Kitchen.unity", out bool kitchenWasLoaded);
        Scene previousActive = SceneManager.GetActiveScene();
        Object previousSelection = Selection.activeObject;

        // the shared building (Map prefab) sits at a different position in each scene: move the copies by the same amount
        Vector3 offset = Vector3.zero;
        Quaternion turn = Quaternion.identity;
        Transform hallwayMap = FindRootTransform(hallway, "Map"), kitchenMap = FindRootTransform(kitchen, "Map");
        if (hallwayMap != null && kitchenMap != null)
        {
            turn = kitchenMap.rotation * Quaternion.Inverse(hallwayMap.rotation);
            offset = kitchenMap.position - turn * hallwayMap.position;
        }
        else Debug.LogWarning("[GameLoopSetup] no 'Map' in Hallway or Kitchen, the copied doors keep their Hallway position");

        // the Kitchen's own hold ring (the one the player uses) and HintText
        UnityEngine.UI.Image kitchenHoldRing = null;
        TMPro.TMP_Text kitchenHint = null;
        foreach (GameObject root in kitchen.GetRootGameObjects())
        {
            foreach (PlayerCameraPointerScript pointer in root.GetComponentsInChildren<PlayerCameraPointerScript>(true))
                if (kitchenHoldRing == null) kitchenHoldRing = pointer.holdRing;
            foreach (UnityEngine.UI.Image img in root.GetComponentsInChildren<UnityEngine.UI.Image>(true))
                if (kitchenHoldRing == null && img.name == "HoldRing") kitchenHoldRing = img;
            foreach (TMPro.TMP_Text t in root.GetComponentsInChildren<TMPro.TMP_Text>(true))
                if (kitchenHint == null && t.name == "HintText") kitchenHint = t;
        }
        Debug.Log("[GameLoopSetup] Kitchen HoldRing = " + (kitchenHoldRing ? kitchenHoldRing.name : "NOT FOUND")
                  + ", HintText = " + (kitchenHint ? kitchenHint.name : "NOT FOUND"));

        for (int i = 0; i < DoorsToCopy.GetLength(0); i++)
        {
            string doorName = DoorsToCopy[i, 0], kitchenName = DoorsToCopy[i, 1];
            // old copy goes first, so running again does not stack doors
            foreach (GameObject root in kitchen.GetRootGameObjects())
                if (root.name == kitchenName || root.name == doorName) Object.DestroyImmediate(root);

            GameObject original = null;
            foreach (GameObject root in hallway.GetRootGameObjects())
                if (root.name == doorName) original = root;
            if (original == null)
            {
                Debug.LogWarning("[GameLoopSetup] no '" + doorName + "' in Hallway to copy");
                continue;
            }

            // pasteboard duplicate keeps the prefab connection and overrides
            SceneManager.SetActiveScene(hallway);
            Selection.activeGameObject = original;
            Unsupported.DuplicateGameObjectsUsingPasteboard();
            GameObject copy = Selection.activeGameObject;
            if (copy == null || copy == original)
            {
                Debug.LogWarning("[GameLoopSetup] could not duplicate " + doorName);
                continue;
            }
            copy.name = kitchenName;
            SceneManager.MoveGameObjectToScene(copy, kitchen);
            copy.transform.SetPositionAndRotation(turn * original.transform.position + offset, turn * original.transform.rotation);

            foreach (SceneDoor door in copy.GetComponentsInChildren<SceneDoor>(true))
            {
                // references to Hallway objects cannot cross scenes: point them at the Kitchen's own PlayerUI
                SerializedObject so = new SerializedObject(door);
                so.FindProperty("holdRing").objectReferenceValue = kitchenHoldRing;
                so.FindProperty("promptText").objectReferenceValue = kitchenHint;
                so.ApplyModifiedPropertiesWithoutUndo();
                ClockOutDoor clockOut = door.GetComponent<ClockOutDoor>();
                if (clockOut != null) Object.DestroyImmediate(clockOut, true);
            }
            Debug.Log("[GameLoopSetup] copied Hallway/" + doorName + " into Kitchen as " + kitchenName + " at " + copy.transform.position);
        }

        if (previousActive.IsValid() && previousActive.isLoaded) SceneManager.SetActiveScene(previousActive);
        Selection.activeObject = previousSelection;

        EditorSceneManager.MarkSceneDirty(kitchen);
        EditorSceneManager.SaveScene(kitchen);
        if (!kitchenWasLoaded) EditorSceneManager.CloseScene(kitchen, true);
        if (!hallwayWasLoaded) EditorSceneManager.CloseScene(hallway, true);
    }

    private static Transform FindRootTransform(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == name) return root.transform;
        return null;
    }

    private static Scene OpenAdditive(string path, out bool wasLoaded)
    {
        Scene open = SceneManager.GetSceneByPath(path);
        wasLoaded = open.IsValid() && open.isLoaded;
        return wasLoaded ? open : EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
    }

    private static bool SetupSpawnPoint(Scene scene, SpawnRule rule)
    {
        Transform point = FindByName(scene, rule.point);
        if (point == null)
        {
            Debug.LogWarning("[GameLoopSetup] " + scene.name + ": no object named '" + rule.point + "'");
            return false;
        }

        PlayerSpawnPoint spawn = point.GetComponent<PlayerSpawnPoint>();
        if (spawn == null) spawn = point.gameObject.AddComponent<PlayerSpawnPoint>();
        SerializedObject so = new SerializedObject(spawn);
        so.FindProperty("cameFromScene").stringValue = rule.cameFrom;
        so.ApplyModifiedPropertiesWithoutUndo();

        // face away from the door the player just came through
        Transform door = FindByName(scene, rule.door);
        if (door != null)
        {
            Vector3 away = point.position - door.position;
            away.y = 0f;
            if (away.sqrMagnitude > 0.01f) point.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);
        }
        Debug.Log("[GameLoopSetup] " + scene.name + "/" + rule.point + ": spawn when coming from " + rule.cameFrom
                  + ", facing " + point.eulerAngles.y.ToString("F0") + " deg");
        return true;
    }

    private static Transform FindByName(Scene scene, string objectName)
    {
        foreach (GameObject go in scene.GetRootGameObjects())
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
                if (t.name == objectName) return t;
        return null;
    }

    // the SceneDoor on the object with this name (or on its children)
    private static SceneDoor FindDoor(Scene scene, string objectName)
    {
        foreach (GameObject go in scene.GetRootGameObjects())
        {
            foreach (SceneDoor d in go.GetComponentsInChildren<SceneDoor>(true))
            {
                for (Transform t = d.transform; t != null; t = t.parent)
                    if (t.name == objectName) return d;
            }
        }
        return null;
    }

    // ---------- helpers ----------

    private static bool NotPlaying()
    {
        if (!EditorApplication.isPlaying) return true;
        EditorUtility.DisplayDialog("Game Loop Setup", "Stop Play mode first.", "OK");
        return false;
    }
}
