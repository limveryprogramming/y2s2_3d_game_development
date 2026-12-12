using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

// summary
// Tools > Animatronic > Setup KeyKey Model  (safe to run again)
//
// Puts the monke model in as KeyKey in the Kitchen scene:
//   1. Imports "monke js.fbx" (jumpscare) and "moke walk.fbx" as Generic.
//   2. Builds a URP Lit material from the monke textures (BaseColor / Normal / Metallic).
//   3. Rebuilds Assets/Animation/KeyKey/KeyKeyAnimController.controller:
//      Idle (walk clip, frozen: KeyKey stands still) <- default, Jumpscare (Any State, Jumpscare trigger), Active bool.
//   4. Kitchen scene, KeyKey object: removes the placeholder capsule mesh and the empty root Animator,
//      puts the monke model in as the "Model" child (sized to the old capsule, feet at its bottom),
//      adds the Animator and links it to KeyKeyAnimatronic.
//   5. Creates JumpscareCamera_KeyKey (camera in front of the "head" bone) and links it to Profile_KeyKey.
//
// If KeyKey faces away from the player, change ModelYaw (e.g. 180) and run the tool again
// after deleting the "Model" child.
public static class KeyKeyModelSetup
{
    private const string ModelFolder = "Assets/3DModels/Animatronic/monke";
    private const string JumpscarePath = ModelFolder + "/monke js.fbx";
    private const string WalkPath = ModelFolder + "/moke walk.fbx";
    private const string TextureFolder = ModelFolder + "/monke";
    private const string MaterialPath = ModelFolder + "/monke.mat";

    private const string ControllerPath = "Assets/Animation/KeyKey/KeyKeyAnimController.controller";
    private const string DataFolder = "Assets/Settings/Animatronic";
    private const string ProfilePath = DataFolder + "/Profile_KeyKey.asset";
    private const string CameraSettingsPath = DataFolder + "/JumpscareCamera_KeyKey.asset";
    private const string KitchenScenePath = "Assets/Scenes/Kitchen.unity";

    private const string ModelChildName = "Model";
    private const string JumpscareClipName = "KeyKeyJumpscare";
    private const string IdleClipName = "KeyKeyIdle";
    private const string FaceBoneName = "head";

    // the placeholder capsule: 2 units tall (local), centred on the pivot (so the feet are at -1)
    private const float ModelHeight = 2f;
    private const float ModelFeetY = -1f;

    // Maya models face +Z, which is the direction the code turns toward the player
    private const float ModelYaw = 0f;

    [MenuItem("Tools/Animatronic/Setup KeyKey Model")]
    private static void SetupMenu()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("KeyKey Setup", "Stop Play mode first.", "OK");
            return;
        }
        Setup();
    }

    // batch mode: Unity -batchmode -quit -executeMethod KeyKeyModelSetup.Setup
    public static void Setup()
    {
        ImportAsGeneric(JumpscarePath, JumpscareClipName, false);
        ImportAsGeneric(WalkPath, IdleClipName, true);

        AnimationClip jumpscare = LoadClip(JumpscarePath);
        AnimationClip idle = LoadClip(WalkPath);
        if (jumpscare == null)
        {
            Debug.LogError("[KeyKeyModelSetup] no animation clip in " + JumpscarePath);
            return;
        }

        Material material = BuildMaterial();
        AnimatorController controller = BuildController(idle, jumpscare);
        LinkJumpscareCamera();
        PutModelInKitchen(controller, material);

        AssetDatabase.SaveAssets();
        Debug.Log("[KeyKeyModelSetup] KeyKey model + Animator ready in the Kitchen");
    }

    // ---------- import ----------

    private static void ImportAsGeneric(string path, string clipName, bool loop)
    {
        ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
        if (importer == null)
        {
            Debug.LogError("[KeyKeyModelSetup] no model at " + path + " (let Unity import it first)");
            return;
        }

        importer.animationType = ModelImporterAnimationType.Generic;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.importAnimation = true;
        importer.importCameras = false;
        importer.importLights = false;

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

    // ---------- material ----------

    private static Material BuildMaterial()
    {
        Texture2D baseColor = LoadTexture("monke_lambert1_BaseColor.png", false);
        Texture2D normal = LoadTexture("monke_lambert1_Normal.png", true);
        Texture2D metallic = LoadTexture("monke_lambert1_Metallic.png", false);

        Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null) lit = Shader.Find("Standard");
        if (material == null)
        {
            material = new Material(lit);
            AssetDatabase.CreateAsset(material, MaterialPath);
        }
        else material.shader = lit;

        if (baseColor != null)
        {
            material.SetTexture("_BaseMap", baseColor);
            material.SetTexture("_MainTex", baseColor);
        }
        if (normal != null)
        {
            material.SetTexture("_BumpMap", normal);
            material.EnableKeyword("_NORMALMAP");
        }
        if (metallic != null)
        {
            material.SetTexture("_MetallicGlossMap", metallic);
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
        }
        material.SetFloat("_Smoothness", 0.3f);

        EditorUtility.SetDirty(material);
        return material;
    }

    private static Texture2D LoadTexture(string fileName, bool isNormalMap)
    {
        string path = TextureFolder + "/" + fileName;
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            Debug.LogWarning("[KeyKeyModelSetup] texture not found: " + path);
            return null;
        }

        TextureImporterType wanted = isNormalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
        if (importer.textureType != wanted)
        {
            importer.textureType = wanted;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // ---------- animator ----------

    private static AnimatorController BuildController(AnimationClip idle, AnimationClip jumpscare)
    {
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
            AssetDatabase.DeleteAsset(ControllerPath);

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        controller.AddParameter("Active", AnimatorControllerParameterType.Bool);
        controller.AddParameter("Jumpscare", AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine sm = controller.layers[0].stateMachine;

        // KeyKey never walks: hold the first frame of the walk as its standing pose
        AnimatorState idleState = sm.AddState("Idle", new Vector3(300f, 100f, 0f));
        idleState.motion = idle != null ? idle : jumpscare;
        idleState.speed = 0f;
        sm.defaultState = idleState;

        AnimatorState scare = sm.AddState("Jumpscare", new Vector3(300f, 200f, 0f));
        scare.motion = jumpscare;

        AnimatorStateTransition toScare = sm.AddAnyStateTransition(scare);
        toScare.AddCondition(AnimatorConditionMode.If, 0f, "Jumpscare");
        toScare.hasExitTime = false;
        toScare.duration = 0.05f;
        toScare.canTransitionToSelf = false;

        EditorUtility.SetDirty(controller);
        return controller;
    }

    // ---------- jumpscare camera ----------

    private static void LinkJumpscareCamera()
    {
        JumpscareCameraSettings cam = AssetDatabase.LoadAssetAtPath<JumpscareCameraSettings>(CameraSettingsPath);
        if (cam == null)
        {
            cam = ScriptableObject.CreateInstance<JumpscareCameraSettings>();
            AssetDatabase.CreateAsset(cam, CameraSettingsPath);
            SerializedObject so = new SerializedObject(cam);
            so.FindProperty("animatedCameraName").stringValue = "";   // no Maya camera: camera in front of the face
            so.FindProperty("faceBoneName").stringValue = FaceBoneName;
            so.FindProperty("distance").floatValue = 1f;
            so.FindProperty("heightOffset").floatValue = -0.1f;
            so.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log("[KeyKeyModelSetup] created " + CameraSettingsPath);
        }

        AnimatronicProfile profile = AssetDatabase.LoadAssetAtPath<AnimatronicProfile>(ProfilePath);
        if (profile == null)
        {
            Debug.LogWarning("[KeyKeyModelSetup] no " + ProfilePath + ", jumpscare camera not linked.");
            return;
        }

        SerializedObject profileSo = new SerializedObject(profile);
        SerializedProperty slot = profileSo.FindProperty("jumpscareCamera");
        if (slot != null && slot.objectReferenceValue == null)
        {
            slot.objectReferenceValue = cam;
            profileSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(profile);
        }
    }

    // ---------- Kitchen scene ----------

    private static void PutModelInKitchen(AnimatorController controller, Material material)
    {
        GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(JumpscarePath);
        if (modelAsset == null)
        {
            Debug.LogError("[KeyKeyModelSetup] no model at " + JumpscarePath);
            return;
        }

        var open = EditorSceneManager.GetSceneByPath(KitchenScenePath);
        bool wasOpen = open.IsValid() && open.isLoaded;
        if (!wasOpen && !Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = wasOpen ? open : EditorSceneManager.OpenScene(KitchenScenePath, OpenSceneMode.Additive);

        KeyKeyAnimatronic keyKey = null;
        foreach (GameObject go in scene.GetRootGameObjects())
        {
            keyKey = go.GetComponentInChildren<KeyKeyAnimatronic>(true);
            if (keyKey != null) break;
        }

        if (keyKey == null)
        {
            Debug.LogError("[KeyKeyModelSetup] no KeyKeyAnimatronic in " + KitchenScenePath);
            if (!wasOpen) EditorSceneManager.CloseScene(scene, true);
            return;
        }

        GameObject root = keyKey.gameObject;

        // the placeholder capsule mesh and the empty root Animator go away (collider, NavMeshAgent, scripts stay)
        MeshRenderer capsuleRenderer = root.GetComponent<MeshRenderer>();
        if (capsuleRenderer != null) Object.DestroyImmediate(capsuleRenderer);
        MeshFilter capsuleFilter = root.GetComponent<MeshFilter>();
        if (capsuleFilter != null) Object.DestroyImmediate(capsuleFilter);
        Animator rootAnimator = root.GetComponent<Animator>();
        if (rootAnimator != null) Object.DestroyImmediate(rootAnimator);

        Transform model = root.transform.Find(ModelChildName);
        if (model == null)
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, scene);
            instance.transform.SetParent(root.transform, false);
            instance.name = ModelChildName;
            model = instance.transform;
            model.localPosition = Vector3.zero;
            model.localRotation = Quaternion.Euler(0f, ModelYaw, 0f);
            model.localScale = Vector3.one;
            FitModel(root.transform, model);
        }

        if (material != null)
        {
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = material;
                r.sharedMaterials = mats;
            }
        }

        Animator animator = model.GetComponent<Animator>();
        if (animator == null) animator = model.gameObject.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;   // the jumpscare camera follows the head bone

        SerializedObject so = new SerializedObject(keyKey);
        so.FindProperty("animator").objectReferenceValue = animator;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        if (!wasOpen) EditorSceneManager.CloseScene(scene, true);
    }

    // scale the model to the old capsule's height and stand its feet at the capsule's bottom, centred
    private static void FitModel(Transform root, Transform model)
    {
        Bounds bounds;
        if (!TryGetLocalBounds(root, model, out bounds) || bounds.size.y < 0.0001f)
        {
            Debug.LogWarning("[KeyKeyModelSetup] KeyKey model has no renderers to measure, size it by hand.");
            return;
        }

        model.localScale = Vector3.one * (ModelHeight / bounds.size.y);

        TryGetLocalBounds(root, model, out bounds);
        model.localPosition += new Vector3(-bounds.center.x, ModelFeetY - bounds.min.y, -bounds.center.z);
    }

    // bounds of all the model's renderers, in the root's local space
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
}
