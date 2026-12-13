using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// summary
// Tools > Animatronic > Setup KeyKey Animations
//   1. Imports "idle monke" and "monke walk" as Generic, looping clips (KeyKeyIdle / KeyKeyWalk),
//      and "monke js2" as the Generic, one-shot jumpscare clip (KeyKeyJumpscare).
//   2. Updates Assets/Animation/KeyKey/KeyKeyAnimController.controller in place:
//      Idle state      -> idle monke (speed 1, still the default state),
//      Walk state      -> monke walk, speed = WalkSpeed float parameter (KeyKeyAnimatronic sets it while chasing),
//      Jumpscare state -> monke js2.
//   3. JumpscareCamera_KeyKey: the animated camera is "camera1", moved by the "camera monke" clip.
//   4. Kitchen scene: the monke model faces -X (like Sheepy), so its "Model" child under KeyKey is turned
//      ModelYaw degrees (around KeyKey's pivot) so the face points along KeyKey's blue Z axis,
//      the way KeyKey turns to the player. Done only once (skipped if the model is already turned).
// Safe to run again.
//
// Tools > Animatronic > Apply KeyKey Animator And Material
//   For a model swapped in by hand under KeyKey (in the open scene): puts the KeyKey Animator Controller
//   on its Animator (adds one with the FBX's avatar if needed) and monke.mat on every renderer,
//   and turns it 90 degrees (like step 4 above) if it is not turned yet, so it faces the player while walking.
//   The scene is only marked as changed: save it yourself.
public static class KeyKeyAnimationSetup
{
    private const string ModelFolder = "Assets/3DModels/Animatronic/monke";
    private const string IdlePath = ModelFolder + "/idle monke.fbx";
    private const string WalkPath = ModelFolder + "/monke walk.fbx";
    private const string JumpscarePath = ModelFolder + "/monke js2.fbx";
    private const string CameraPath = ModelFolder + "/camera monke.fbx";
    private const string CameraSettingsPath = "Assets/Settings/Animatronic/JumpscareCamera_KeyKey.asset";
    private const string AnimatedCameraName = "camera1";
    private const string KitchenScenePath = "Assets/Scenes/Kitchen.unity";
    private const float ModelYaw = 90f;
    private const string ControllerPath = "Assets/Animation/KeyKey/KeyKeyAnimController.controller";
    private const string WalkSpeedParameter = "WalkSpeed";
    private const string MaterialPath = ModelFolder + "/monke.mat";

    [MenuItem("Tools/Animatronic/Setup KeyKey Animations")]
    private static void Setup()
    {
        ImportClip(IdlePath, "KeyKeyIdle", true);
        ImportClip(WalkPath, "KeyKeyWalk", true);
        ImportClip(JumpscarePath, "KeyKeyJumpscare", false);

        AnimationClip idle = LoadClip(IdlePath);
        AnimationClip walk = LoadClip(WalkPath);
        AnimationClip jumpscare = LoadClip(JumpscarePath);
        AnimationClip cameraClip = LoadClip(CameraPath);
        if (idle == null || walk == null || jumpscare == null || cameraClip == null)
        {
            Debug.LogError("[KeyKeyAnimationSetup] missing a clip: idle=" + idle + " walk=" + walk
                + " jumpscare=" + jumpscare + " camera=" + cameraClip + " (in " + ModelFolder + ")");
            return;
        }

        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null)
        {
            Debug.LogError("[KeyKeyAnimationSetup] no Animator Controller at " + ControllerPath);
            return;
        }

        if (!HasParameter(controller, WalkSpeedParameter))
        {
            controller.AddParameter(new AnimatorControllerParameter
            {
                name = WalkSpeedParameter,
                type = AnimatorControllerParameterType.Float,
                defaultFloat = 1f
            });
        }

        AnimatorStateMachine sm = controller.layers[0].stateMachine;

        AnimatorState idleState = FindState(sm, "Idle") ?? sm.AddState("Idle", new Vector3(300f, 100f, 0f));
        idleState.motion = idle;
        idleState.speed = 1f;
        idleState.speedParameterActive = false;
        sm.defaultState = idleState;

        AnimatorState walkState = FindState(sm, "Walk") ?? sm.AddState("Walk", new Vector3(300f, 190f, 0f));
        walkState.motion = walk;
        walkState.speed = 1f;
        walkState.speedParameterActive = true;
        walkState.speedParameter = WalkSpeedParameter;

        AnimatorState scareState = FindState(sm, "Jumpscare");
        if (scareState == null)
        {
            scareState = sm.AddState("Jumpscare", new Vector3(300f, 280f, 0f));
            if (!HasParameter(controller, "Jumpscare")) controller.AddParameter("Jumpscare", AnimatorControllerParameterType.Trigger);
            AnimatorStateTransition toScare = sm.AddAnyStateTransition(scareState);
            toScare.AddCondition(AnimatorConditionMode.If, 0f, "Jumpscare");
            toScare.hasExitTime = false;
            toScare.duration = 0.05f;
            toScare.canTransitionToSelf = false;
        }
        scareState.motion = jumpscare;
        scareState.speed = 1f;
        scareState.speedParameterActive = false;

        EditorUtility.SetDirty(controller);
        SetupJumpscareCamera(cameraClip);
        AssetDatabase.SaveAssets();
        TurnModelInKitchen();
        Debug.Log("[KeyKeyAnimationSetup] KeyKey ready: Idle = idle monke, Walk = monke walk (speed = WalkSpeed), "
            + "Jumpscare = monke js2, camera = camera monke");
    }

    private static void SetupJumpscareCamera(AnimationClip cameraClip)
    {
        JumpscareCameraSettings settings = AssetDatabase.LoadAssetAtPath<JumpscareCameraSettings>(CameraSettingsPath);
        if (settings == null)
        {
            Debug.LogError("[KeyKeyAnimationSetup] no Jumpscare Camera settings at " + CameraSettingsPath);
            return;
        }

        SerializedObject so = new SerializedObject(settings);
        so.FindProperty("animatedCameraName").stringValue = AnimatedCameraName;
        so.FindProperty("animatedCameraClip").objectReferenceValue = cameraClip;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(settings);
    }

    // turn KeyKey's model so the monkey's face points along KeyKey's forward (blue Z) axis
    private static void TurnModelInKitchen()
    {
        Scene scene = SceneManager.GetSceneByPath(KitchenScenePath);
        if (!scene.isLoaded)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(KitchenScenePath, OpenSceneMode.Single);
        }

        bool turned = false;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (KeyKeyAnimatronic keyKey in root.GetComponentsInChildren<KeyKeyAnimatronic>(true))
            {
                Animator animator = keyKey.GetComponentInChildren<Animator>(true);
                if (animator == null || animator.transform == keyKey.transform) continue;

                if (TurnModel(animator.transform)) turned = true;
            }
        }

        if (turned)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[KeyKeyAnimationSetup] turned KeyKey's model " + ModelYaw + " degrees in the Kitchen scene.");
        }
    }

    private static void ImportClip(string path, string clipName, bool loop)
    {
        ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
        if (importer == null)
        {
            Debug.LogError("[KeyKeyAnimationSetup] no model at " + path);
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

    // The monke model faces -X: turn it ModelYaw degrees around KeyKey's pivot so its face points along
    // KeyKey's blue Z axis (the way KeyKey turns to the player). Only when it is not turned yet (Y = 0).
    private static bool TurnModel(Transform model)
    {
        if (Mathf.Abs(Mathf.DeltaAngle(model.localEulerAngles.y, 0f)) > 1f)
        {
            Debug.Log("[KeyKeyAnimationSetup] " + model.name + " is already turned (Y = "
                + model.localEulerAngles.y.ToString("0") + "), left as it is.", model);
            return false;
        }

        Undo.RecordObject(model, "Turn KeyKey model");
        Quaternion yaw = Quaternion.Euler(0f, ModelYaw, 0f);
        model.localPosition = yaw * model.localPosition;
        model.localRotation = yaw * model.localRotation;
        PrefabUtility.RecordPrefabInstancePropertyModifications(model);
        Debug.Log("[KeyKeyAnimationSetup] turned " + model.name + " " + ModelYaw + " degrees so it faces KeyKey's forward.", model);
        return true;
    }

    [MenuItem("Tools/Animatronic/Apply KeyKey Animator And Material")]
    private static void ApplyAnimatorAndMaterial()
    {
        RuntimeAnimatorController controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
        Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (controller == null) Debug.LogError("[KeyKeyAnimationSetup] no Animator Controller at " + ControllerPath);
        if (material == null) Debug.LogError("[KeyKeyAnimationSetup] no material at " + MaterialPath);

        KeyKeyAnimatronic[] keyKeys = Object.FindObjectsByType<KeyKeyAnimatronic>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (keyKeys.Length == 0) Debug.LogWarning("[KeyKeyAnimationSetup] no KeyKey in the open scene(s). Open the Kitchen scene first.");

        foreach (KeyKeyAnimatronic keyKey in keyKeys)
        {
            GameObject model = FindModel(keyKey.transform);
            if (model == null)
            {
                Debug.LogWarning("[KeyKeyAnimationSetup] " + keyKey.name + " has no model child (no renderers under it).", keyKey);
                continue;
            }

            Animator animator = model.GetComponent<Animator>();
            if (animator == null)
            {
                animator = Undo.AddComponent<Animator>(model);
                animator.avatar = FindAvatar(model);
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            Undo.RecordObject(animator, "Apply KeyKey Animator");
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;

            if (material != null)
            {
                foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
                {
                    Undo.RecordObject(r, "Apply KeyKey material");
                    Material[] mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = material;
                    r.sharedMaterials = mats;
                }
            }

            // KeyKey's own "animator" slot (empty = it finds the model's Animator by itself)
            SerializedObject so = new SerializedObject(keyKey);
            SerializedProperty slot = so.FindProperty("animator");
            if (slot != null && slot.objectReferenceValue != animator)
            {
                slot.objectReferenceValue = animator;
                so.ApplyModifiedProperties();
            }

            TurnModel(model.transform);
            EditorSceneManager.MarkSceneDirty(keyKey.gameObject.scene);
            Debug.Log("[KeyKeyAnimationSetup] " + model.name + " (under " + keyKey.name + "): Animator = "
                + (controller != null ? controller.name : "none") + ", material = " + (material != null ? material.name : "unchanged")
                + ". Save the scene.", model);
        }
    }

    // the child of KeyKey that holds the model: the one with an Animator, else the first one with renderers
    private static GameObject FindModel(Transform keyKey)
    {
        Animator animator = keyKey.GetComponentInChildren<Animator>(true);
        if (animator != null && animator.transform != keyKey) return animator.gameObject;

        foreach (Transform child in keyKey)
            if (child.GetComponentInChildren<Renderer>(true) != null) return child.gameObject;
        return null;
    }

    // the avatar Unity made for the model's FBX (Generic rig)
    private static Avatar FindAvatar(GameObject model)
    {
        Object source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(model);
        if (source == null) return null;
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(source)))
            if (asset is Avatar avatar) return avatar;
        return null;
    }

    private static AnimatorState FindState(AnimatorStateMachine sm, string stateName)
    {
        foreach (ChildAnimatorState child in sm.states)
            if (child.state.name == stateName) return child.state;
        return null;
    }

    private static bool HasParameter(AnimatorController controller, string parameterName)
    {
        foreach (AnimatorControllerParameter p in controller.parameters)
            if (p.name == parameterName) return true;
        return false;
    }
}
