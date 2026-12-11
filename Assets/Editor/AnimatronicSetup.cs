using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

// summary
// Editor tools for the animatronics. Safe to run again (they reuse what is already there).
//
// Tools > Animatronic > Create Data Assets
//   Creates the ScriptableObject data in Assets/Settings/Animatronic (one profile per animatronic +
//   their settings) with the values the animatronics used before the refactor, and links them to
//   the Sheepy / Bearly prefabs and KeyKey in the Kitchen scene. Existing assets are NOT overwritten.
//
// Tools > Animatronic > Setup Sheepy Model
//   1. Imports the Sheepy FBX files as Generic, "sheep run" looping.
//   2. Builds Assets/Animation/Sheepy/SheepyAnimController.controller:
//      Idle (idle anim sheep) <- default, Move (sheep run, speed = PlaybackSpeed),
//      WalkBack (walk back sheep, speed = PlaybackSpeed), Jumpscare (Any State, Jumpscare trigger), Active bool.
//      (Idle / WalkBack keep the frame ranges set in their FBX import settings, they are not re-imported here.)
//   3. Sheepy.prefab: removes the placeholder capsule, puts sheepy.fbx in as the "Model" child
//      (sized to the old capsule: 2 units tall, feet at the bottom), adds the Animator and links it.
//      The model is turned ModelYaw degrees so its face points along the prefab's blue Z axis.
public static class AnimatronicSetup
{
    private const string DataFolder = "Assets/Settings/Animatronic";
    private const string AnimFolder = "Assets/Animation/Sheepy";
    private const string ControllerPath = AnimFolder + "/SheepyAnimController.controller";

    private const string SheepyModelPath = "Assets/3DModels/Animatronic/sheepy.fbx";
    private const string SheepyRunPath = AnimFolder + "/sheep run criticed.fbx";
    private const string SheepyJumpscarePath = AnimFolder + "/sheep jumpscare solo.fbx";
    private const string SheepyIdlePath = AnimFolder + "/idle anim sheep.fbx";
    private const string SheepyWalkBackPath = AnimFolder + "/walk back sheep.fbx";
    private const string RunClipName = "SheepyRun";
    private const string JumpscareClipName = "SheepyJumpscare";

    private const string SheepyPrefabPath = "Assets/Prefeb/animatronic/Sheepy.prefab";
    private const string BearlyPrefabPath = "Assets/Prefeb/animatronic/BearlySetup.prefab";
    private const string KitchenScenePath = "Assets/Scenes/Kitchen.unity";
    private const string ModelChildName = "Model";

    // the placeholder capsule: 2 units tall, centred on the pivot (so the feet are at -1)
    private const float ModelHeight = 2f;
    private const float ModelFeetY = -1f;

    // sheepy.fbx faces Unity's -X (its snout is on the FBX +X side, and Unity flips X on import).
    // Turning it +90 degrees makes it face +Z, the direction the code turns toward the player.
    private const float ModelYaw = 90f;

    // KeyKey's order (Batter Chicken -> Cook Chicken), as it was set in the Kitchen scene
    private static readonly string[] KeyKeyOrderGuids =
    {
        "7b3d3425bb0cad6499a9a4193c526291",
        "85ce7d5e60e550046ae801c26b256e4f",
    };

    // Sheepy's sight block layers before the refactor
    private const int SheepySightMask = 193;

    // ---------- menu ----------

    [MenuItem("Tools/Animatronic/Create Data Assets")]
    private static void CreateDataAssetsMenu()
    {
        if (!CheckNotPlaying()) return;
        CreateDataAssets();
    }

    [MenuItem("Tools/Animatronic/Setup Sheepy Model")]
    private static void SetupSheepyMenu()
    {
        if (!CheckNotPlaying()) return;
        SetupSheepyModel();
    }

    [MenuItem("Tools/Animatronic/Run All Setup")]
    private static void RunAllMenu()
    {
        if (!CheckNotPlaying()) return;
        RunAll();
    }

    // batch mode: Unity -batchmode -quit -executeMethod AnimatronicSetup.RunAll
    public static void RunAll()
    {
        CreateDataAssets();
        SetupSheepyModel();
    }

    // ---------- data assets ----------

    public static void CreateDataAssets()
    {
        EnsureFolder(DataFolder);

        AnimatronicProfile sheepyProfile = GetOrCreate<AnimatronicProfile>("Profile_Sheepy", so =>
            SetProfile(so, AnimatronicId.Sheepy, "Sheepy"));
        AnimatronicProfile bearlyProfile = GetOrCreate<AnimatronicProfile>("Profile_Bearly", so =>
            SetProfile(so, AnimatronicId.Bearly, "Bearly"));
        AnimatronicProfile keyKeyProfile = GetOrCreate<AnimatronicProfile>("Profile_KeyKey", so =>
            SetProfile(so, AnimatronicId.KeyKey, "KeyKey"));

        PhaseAttackSettings bearlyAttack = GetOrCreate<PhaseAttackSettings>("PhaseAttack_Bearly", so =>
        {
            so.FindProperty("teleportToAttack").boolValue = true;
            so.FindProperty("attackDuration").floatValue = 10f;
        });

        SheepySettings sheepySettings = GetOrCreate<SheepySettings>("SheepySettings", so =>
            so.FindProperty("sightBlockMask").FindPropertyRelative("m_Bits").intValue = SheepySightMask);

        BearlySettings bearlySettings = GetOrCreate<BearlySettings>("BearlySettings", null);

        KeyKeySettings keyKeySettings = GetOrCreate<KeyKeySettings>("KeyKeySettings", so =>
        {
            SerializedProperty steps = so.FindProperty("orderSteps");
            steps.arraySize = KeyKeyOrderGuids.Length;
            for (int i = 0; i < KeyKeyOrderGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(KeyKeyOrderGuids[i]);
                steps.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<RecipeData>(path);
            }
        });

        // link them
        EditPrefab<SheepyAnimatronic>(SheepyPrefabPath, so =>
        {
            SetIfEmpty(so, "profile", sheepyProfile);
            SetIfEmpty(so, "settings", sheepySettings);
        });

        EditPrefab<BearlyAnimatronic>(BearlyPrefabPath, so =>
        {
            SetIfEmpty(so, "profile", bearlyProfile);
            SetIfEmpty(so, "attackSettings", bearlyAttack);
            SetIfEmpty(so, "settings", bearlySettings);
        });

        LinkKeyKeyInKitchen(keyKeyProfile, keyKeySettings);

        AssetDatabase.SaveAssets();
        Debug.Log("[AnimatronicSetup] data assets ready in " + DataFolder);
    }

    private static void SetProfile(SerializedObject so, AnimatronicId id, string displayName)
    {
        so.FindProperty("id").intValue = (int)id;
        so.FindProperty("displayName").stringValue = displayName;
    }

    private static T GetOrCreate<T>(string assetName, System.Action<SerializedObject> fill) where T : ScriptableObject
    {
        string path = DataFolder + "/" + assetName + ".asset";
        T existing = AssetDatabase.LoadAssetAtPath<T>(path);
        if (existing != null) return existing;

        T asset = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(asset, path);
        if (fill != null)
        {
            SerializedObject so = new SerializedObject(asset);
            fill(so);
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        EditorUtility.SetDirty(asset);
        Debug.Log("[AnimatronicSetup] created " + path);
        return asset;
    }

    private static void SetIfEmpty(SerializedObject so, string field, Object value)
    {
        SerializedProperty prop = so.FindProperty(field);
        if (prop == null)
        {
            Debug.LogError("[AnimatronicSetup] no field '" + field + "' on " + so.targetObject.GetType().Name);
            return;
        }
        if (prop.objectReferenceValue == null) prop.objectReferenceValue = value;
    }

    private static void EditPrefab<T>(string path, System.Action<SerializedObject> edit) where T : Component
    {
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            T component = root.GetComponentInChildren<T>(true);
            if (component == null)
            {
                Debug.LogError("[AnimatronicSetup] no " + typeof(T).Name + " in " + path);
                return;
            }

            SerializedObject so = new SerializedObject(component);
            edit(so);
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // KeyKey is a scene object in the Kitchen (not a prefab)
    private static void LinkKeyKeyInKitchen(AnimatronicProfile profile, KeyKeySettings settings)
    {
        var open = EditorSceneManager.GetSceneByPath(KitchenScenePath);
        bool wasOpen = open.IsValid() && open.isLoaded;
        if (!wasOpen && !Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        var scene = wasOpen ? open : EditorSceneManager.OpenScene(KitchenScenePath, OpenSceneMode.Additive);
        bool changed = false;
        foreach (GameObject go in scene.GetRootGameObjects())
        {
            foreach (KeyKeyAnimatronic keyKey in go.GetComponentsInChildren<KeyKeyAnimatronic>(true))
            {
                SerializedObject so = new SerializedObject(keyKey);
                SetIfEmpty(so, "profile", profile);
                SetIfEmpty(so, "settings", settings);
                changed |= so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        if (changed)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        if (!wasOpen) EditorSceneManager.CloseScene(scene, true);
    }

    // ---------- Sheepy model + Animator ----------

    public static void SetupSheepyModel()
    {
        ImportAsGeneric(SheepyModelPath, null, false);
        ImportAsGeneric(SheepyRunPath, RunClipName, true);
        ImportAsGeneric(SheepyJumpscarePath, JumpscareClipName, false);

        AnimationClip run = LoadClip(SheepyRunPath);
        AnimationClip jumpscare = LoadClip(SheepyJumpscarePath);
        if (run == null || jumpscare == null)
        {
            Debug.LogError("[AnimatronicSetup] could not find the Sheepy animation clips in " + AnimFolder);
            return;
        }

        AnimatorController controller = BuildController(run, jumpscare, LoadClip(SheepyIdlePath), LoadClip(SheepyWalkBackPath));
        PutModelInPrefab(controller);
        AssetDatabase.SaveAssets();
        Debug.Log("[AnimatronicSetup] Sheepy model + Animator ready");
    }

    private static void ImportAsGeneric(string path, string clipName, bool loop)
    {
        ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
        if (importer == null)
        {
            Debug.LogError("[AnimatronicSetup] no model at " + path);
            return;
        }

        importer.animationType = ModelImporterAnimationType.Generic;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;

        if (clipName != null)
        {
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

    private static AnimatorController BuildController(AnimationClip run, AnimationClip jumpscare, AnimationClip idle, AnimationClip walkBack)
    {
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
            AssetDatabase.DeleteAsset(ControllerPath);

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        controller.AddParameter("Active", AnimatorControllerParameterType.Bool);
        controller.AddParameter("Jumpscare", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("PlaybackSpeed", AnimatorControllerParameterType.Float);   // default 0 = frozen

        AnimatorStateMachine sm = controller.layers[0].stateMachine;

        AnimatorState move = sm.AddState("Move", new Vector3(300f, 100f, 0f));
        move.motion = run;
        move.speedParameterActive = true;
        move.speedParameter = "PlaybackSpeed";
        sm.defaultState = move;

        if (idle != null)
        {
            AnimatorState idleState = sm.AddState("Idle", new Vector3(300f, 190f, 0f));
            idleState.motion = idle;
            sm.defaultState = idleState;
        }

        if (walkBack != null)
        {
            AnimatorState back = sm.AddState("WalkBack", new Vector3(300f, 280f, 0f));
            back.motion = walkBack;
            back.speedParameterActive = true;
            back.speedParameter = "PlaybackSpeed";
        }

        AnimatorState scare = sm.AddState("Jumpscare", new Vector3(300f, 250f, 0f));
        scare.motion = jumpscare;

        AnimatorStateTransition toScare = sm.AddAnyStateTransition(scare);
        toScare.AddCondition(AnimatorConditionMode.If, 0f, "Jumpscare");
        toScare.hasExitTime = false;
        toScare.duration = 0.05f;
        toScare.canTransitionToSelf = false;

        EditorUtility.SetDirty(controller);
        return controller;
    }

    private static void PutModelInPrefab(AnimatorController controller)
    {
        GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(SheepyModelPath);
        if (modelAsset == null)
        {
            Debug.LogError("[AnimatronicSetup] no model at " + SheepyModelPath);
            return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(SheepyPrefabPath);
        try
        {
            SheepyAnimatronic sheepy = root.GetComponent<SheepyAnimatronic>();
            if (sheepy == null)
            {
                Debug.LogError("[AnimatronicSetup] no SheepyAnimatronic on " + SheepyPrefabPath);
                return;
            }

            // the placeholder capsule mesh goes away (the trigger collider and NavMeshAgent stay)
            MeshRenderer capsuleRenderer = root.GetComponent<MeshRenderer>();
            if (capsuleRenderer != null) Object.DestroyImmediate(capsuleRenderer);
            MeshFilter capsuleFilter = root.GetComponent<MeshFilter>();
            if (capsuleFilter != null) Object.DestroyImmediate(capsuleFilter);

            Transform model = root.transform.Find(ModelChildName);
            if (model == null)
            {
                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, root.transform);
                instance.name = ModelChildName;
                model = instance.transform;
                model.localPosition = Vector3.zero;
                model.localRotation = Quaternion.Euler(0f, ModelYaw, 0f);
                model.localScale = Vector3.one;
                FitModel(root.transform, model);
            }

            Animator animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.gameObject.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;     // the NavMeshAgent moves Sheepy, not the animation
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            SerializedObject so = new SerializedObject(sheepy);
            so.FindProperty("animator").objectReferenceValue = animator;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, SheepyPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // scale the model to the old capsule's height and stand its feet at the capsule's bottom, centred
    private static void FitModel(Transform root, Transform model)
    {
        Bounds bounds;
        if (!TryGetLocalBounds(root, model, out bounds) || bounds.size.y < 0.0001f)
        {
            Debug.LogWarning("[AnimatronicSetup] Sheepy model has no renderers to measure, size it by hand.");
            return;
        }

        float scale = ModelHeight / bounds.size.y;
        model.localScale = Vector3.one * scale;

        TryGetLocalBounds(root, model, out bounds);
        Vector3 shift = new Vector3(-bounds.center.x, ModelFeetY - bounds.min.y, -bounds.center.z);
        model.localPosition += shift;
    }

    // bounds of all the model's renderers, in the prefab root's local space
    private static bool TryGetLocalBounds(Transform root, Transform model, out Bounds bounds)
    {
        bounds = new Bounds();
        bool found = false;
        var corners = new List<Vector3>(8);

        foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
        {
            Bounds b = r.bounds;
            corners.Clear();
            for (int i = 0; i < 8; i++)
            {
                corners.Add(new Vector3(
                    (i & 1) == 0 ? b.min.x : b.max.x,
                    (i & 2) == 0 ? b.min.y : b.max.y,
                    (i & 4) == 0 ? b.min.z : b.max.z));
            }

            foreach (Vector3 c in corners)
            {
                Vector3 local = root.InverseTransformPoint(c);
                if (!found)
                {
                    bounds = new Bounds(local, Vector3.zero);
                    found = true;
                }
                else bounds.Encapsulate(local);
            }
        }
        return found;
    }

    // ---------- helpers ----------

    private static bool CheckNotPlaying()
    {
        if (!EditorApplication.isPlaying) return true;
        EditorUtility.DisplayDialog("Animatronic Setup", "Stop Play mode first.", "OK");
        return false;
    }

    private static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;
        string parent = System.IO.Path.GetDirectoryName(folder).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(folder));
    }
}
