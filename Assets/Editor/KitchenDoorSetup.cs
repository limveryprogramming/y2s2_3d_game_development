using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

// summary
// Editor tool: Tools > Kitchen > Setup Door Animator
// Run it once with the Kitchen scene open. It:
// 1. Uses the door's "Hinge" child (Door prefab). Old cube doors without one get a "doorHinge" parent
//    at the door's left edge (so the door swings around its edge, not its center).
// 2. Creates Assets/Animation/Door/DoorOpen.anim (closed -> open -20 degrees, 4 seconds) and DoorAnimController.controller.
// 3. Adds an Animator to the hinge, an AudioSource + DoorSfx to the door, and connects everything.
// Safe to run again: it reuses the hinge and rebuilds the clip and controller.
public static class KitchenDoorSetup
{
    private const string Folder = "Assets/Animation/Door";
    private const string ClipPath = Folder + "/DoorOpen.anim";
    private const string ControllerPath = Folder + "/DoorAnimController.controller";
    private const string SoundPath = "Assets/Sound/door_creaking.mp3";
    private const string HingeName = "doorHinge";

    private const float OpenSeconds = 4f;   // same length as the creak sound
    private const float OpenAngle = -20f;   // negative = swings away from the wall; flip the sign to swing the other way

    [MenuItem("Tools/Kitchen/Setup Door Animator")]
    private static void Setup()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Door Setup", "Stop Play mode first.", "OK");
            return;
        }

        AnimatronicDoor door = Object.FindAnyObjectByType<AnimatronicDoor>();
        if (door == null)
        {
            EditorUtility.DisplayDialog("Door Setup", "No AnimatronicDoor found. Open the Kitchen scene first.", "OK");
            return;
        }

        Transform hinge = GetOrCreateHinge(door.transform);
        AnimationClip clip = CreateOpenClip(hinge);
        AnimatorController controller = CreateController(clip);

        // Animator on the hinge
        Animator animator = hinge.GetComponent<Animator>();
        if (animator == null) animator = Undo.AddComponent<Animator>(hinge.gameObject);
        Undo.RecordObject(animator, "Setup Door Animator");
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;

        // AnimatronicDoor -> Animator
        SerializedObject doorSo = new SerializedObject(door);
        doorSo.FindProperty("animator").objectReferenceValue = animator;
        doorSo.ApplyModifiedProperties();

        // 3D AudioSource on the door
        AudioSource source = door.GetComponent<AudioSource>();
        if (source == null) source = Undo.AddComponent<AudioSource>(door.gameObject);
        Undo.RecordObject(source, "Setup Door Audio");
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 1f;       // 3D: the player hears where the door is
        source.minDistance = 1.5f;
        source.maxDistance = 25f;

        // DoorSfx: plays the creak when the door opens
        DoorSfx sfx = door.GetComponent<DoorSfx>();
        if (sfx == null) sfx = Undo.AddComponent<DoorSfx>(door.gameObject);
        SerializedObject sfxSo = new SerializedObject(sfx);
        sfxSo.FindProperty("door").objectReferenceValue = door;
        sfxSo.FindProperty("creakClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(SoundPath);
        sfxSo.ApplyModifiedProperties();

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(door.gameObject.scene);
        Selection.activeGameObject = hinge.gameObject;
        Debug.Log("Door setup done. Save the scene (Ctrl+S).");
    }

    // the door is a scaled cube, so its pivot is in the middle. The hinge goes on its left edge.
    private static Transform GetOrCreateHinge(Transform door)
    {
        // the Door prefab already has a "Hinge" child holding the door leaf + handle (the frame is not in it)
        Transform prefabHinge = door.Find("Hinge");
        if (prefabHinge != null) return prefabHinge;

        if (door.parent != null && door.parent.name == HingeName) return door.parent;

        GameObject hingeObj = new GameObject(HingeName);
        Undo.RegisterCreatedObjectUndo(hingeObj, "Create Door Hinge");
        Transform hinge = hingeObj.transform;

        hinge.SetParent(door.parent, false);
        float halfWidth = door.lossyScale.x * 0.5f;
        hinge.SetPositionAndRotation(door.position - door.right * halfWidth, door.rotation);
        hinge.SetSiblingIndex(door.GetSiblingIndex());

        Undo.SetTransformParent(door, hinge, "Parent Door To Hinge");
        return hinge;
    }

    private static AnimationClip CreateOpenClip(Transform hinge)
    {
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Animation", "Door");

        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath);
        if (clip == null)
        {
            clip = new AnimationClip();
            AssetDatabase.CreateAsset(clip, ClipPath);
        }
        clip.ClearCurves();

        // closed pose = the hinge's current rotation, open pose = turned by OpenAngle around Y
        Vector3 closed = hinge.localEulerAngles;
        SetEulerCurve(clip, "x", AnimationCurve.Constant(0f, OpenSeconds, closed.x));
        SetEulerCurve(clip, "y", AnimationCurve.EaseInOut(0f, closed.y, OpenSeconds, closed.y + OpenAngle));
        SetEulerCurve(clip, "z", AnimationCurve.Constant(0f, OpenSeconds, closed.z));

        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = false;      // hold the last pose
        AnimationUtility.SetAnimationClipSettings(clip, settings);

        EditorUtility.SetDirty(clip);
        return clip;
    }

    private static void SetEulerCurve(AnimationClip clip, string axis, AnimationCurve curve)
    {
        EditorCurveBinding binding = EditorCurveBinding.FloatCurve("", typeof(Transform), "localEulerAnglesRaw." + axis);
        AnimationUtility.SetEditorCurve(clip, binding, curve);
    }

    // One state that plays the open clip. Its speed comes from the DoorSpeed parameter:
    // positive = opening, negative = closing (the clip plays backward), 0 = hold.
    private static AnimatorController CreateController(AnimationClip clip)
    {
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
            AssetDatabase.DeleteAsset(ControllerPath);

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        controller.AddParameter(AnimatronicDoor.SpeedParameterName, AnimatorControllerParameterType.Float);

        AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
        AnimatorState swing = stateMachine.AddState(AnimatronicDoor.SwingStateName);
        swing.motion = clip;
        swing.speedParameterActive = true;
        swing.speedParameter = AnimatronicDoor.SpeedParameterName;
        stateMachine.defaultState = swing;

        return controller;
    }
}
