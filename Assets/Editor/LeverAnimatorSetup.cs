using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

// summary
// Editor tool: Tools > Store Room > Setup Lever Animator
// Select the lever (the object with ElectricDevice on it) in the StoreRoom scene, then run it. It:
// 1. Finds the handle part (the child called "pCylinder4", or the child given in Handle Name).
// 2. Finds the hinge point = where the handle touches the base ("pCube1").
// 3. Creates Assets/Animation/Lever/LeverPull.anim: the handle turning around that hinge point
//    (0 = up / not charged, end = pulled down / fully charged). The handle is not re-parented (it is part of
//    the model prefab), so the clip moves its position AND rotation to make it swing around the hinge.
// 4. Creates LeverAnimController.controller (one state "LeverPull", speed 0 so it never plays on its own),
//    adds an Animator to the lever and connects it to ElectricDevice.
// ElectricDevice then shows the moment of the clip that matches the charge percent.
// Safe to run again (it rebuilds the clip from the handle's CURRENT pose, so run it while the lever is up).
public static class LeverAnimatorSetup
{
    private const string Folder = "Assets/Animation/Lever";
    private const string ClipPath = Folder + "/LeverPull.anim";
    private const string ControllerPath = Folder + "/LeverAnimController.controller";
    private const string HandleName = "pCylinder4";
    private const string BaseName = "pCube1";

    private const float PullAngle = 70f;   // degrees the handle swings. Flip the sign if it swings the wrong way
    private const int Keys = 12;           // samples of the swing (more = smoother arc)

    [MenuItem("Tools/Store Room/Setup Lever Animator")]
    private static void Setup()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Lever Setup", "Stop Play mode first.", "OK");
            return;
        }

        ElectricDevice device = FindDevice();
        if (device == null)
        {
            EditorUtility.DisplayDialog("Lever Setup",
                "Select the lever (the object with ElectricDevice and the " + HandleName + " child) in the StoreRoom scene first.", "OK");
            return;
        }

        Transform root = device.transform;
        Transform handle = FindChild(root, HandleName);
        Transform baseBox = FindChild(root, BaseName);
        if (handle == null)
        {
            EditorUtility.DisplayDialog("Lever Setup", "No child called " + HandleName + " under " + root.name + ".", "OK");
            return;
        }

        AnimationClip clip = CreatePullClip(root, handle, baseBox);
        AnimatorController controller = CreateController(clip);

        Animator animator = root.GetComponent<Animator>();
        if (animator == null) animator = Undo.AddComponent<Animator>(root.gameObject);
        Undo.RecordObject(animator, "Setup Lever Animator");
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;

        SerializedObject deviceSo = new SerializedObject(device);
        deviceSo.FindProperty("leverAnimator").objectReferenceValue = animator;
        deviceSo.ApplyModifiedProperties();

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        Selection.activeGameObject = root.gameObject;
        Debug.Log("Lever setup done on " + root.name + ". Save the scene (Ctrl+S). " +
                  "Wrong direction? Change PullAngle in LeverAnimatorSetup.cs to the other sign and run it again.");
    }

    // the selected object (or its parent) with ElectricDevice; otherwise the only device that has a handle
    private static ElectricDevice FindDevice()
    {
        if (Selection.activeTransform != null)
        {
            ElectricDevice selected = Selection.activeTransform.GetComponentInParent<ElectricDevice>();
            if (selected != null) return selected;
        }

        foreach (ElectricDevice d in Object.FindObjectsByType<ElectricDevice>(FindObjectsSortMode.None))
        {
            if (FindChild(d.transform, HandleName) != null) return d;
        }
        return null;
    }

    private static Transform FindChild(Transform root, string childName)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == childName) return t;
        }
        return null;
    }

    private static AnimationClip CreatePullClip(Transform root, Transform handle, Transform baseBox)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Animation")) AssetDatabase.CreateFolder("Assets", "Animation");
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Animation", "Lever");

        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath);
        if (clip == null)
        {
            clip = new AnimationClip();
            AssetDatabase.CreateAsset(clip, ClipPath);
        }
        clip.ClearCurves();

        Transform parent = handle.parent;

        // hinge point (world): the point of the handle closest to the base box, or its lowest point if there is no base
        Bounds handleBounds = GetBounds(handle);
        Vector3 hingeWorld = baseBox != null
            ? handleBounds.ClosestPoint(GetBounds(baseBox).center)
            : new Vector3(handleBounds.center.x, handleBounds.min.y, handleBounds.center.z);

        // swing axis: the base's (or lever's) right axis, like a wall switch going up / down
        Vector3 axisWorld = (baseBox != null ? baseBox : root).right;

        // work in the handle's parent space, so the clip stays correct wherever the lever is placed
        Vector3 hinge = parent.InverseTransformPoint(hingeWorld);
        Vector3 axis = parent.InverseTransformDirection(axisWorld).normalized;
        Vector3 startPos = handle.localPosition;
        Quaternion startRot = handle.localRotation;

        AnimationCurve px = new AnimationCurve(), py = new AnimationCurve(), pz = new AnimationCurve();
        AnimationCurve rx = new AnimationCurve(), ry = new AnimationCurve(), rz = new AnimationCurve();
        Vector3 lastEuler = startRot.eulerAngles;

        for (int i = 0; i <= Keys; i++)
        {
            float t = (float)i / Keys;                  // clip time 0..1 second = charge 0..100%
            Quaternion turn = Quaternion.AngleAxis(PullAngle * t, axis);
            Vector3 pos = hinge + turn * (startPos - hinge);
            Vector3 euler = ContinuousEuler((turn * startRot).eulerAngles, lastEuler);
            lastEuler = euler;

            px.AddKey(t, pos.x); py.AddKey(t, pos.y); pz.AddKey(t, pos.z);
            rx.AddKey(t, euler.x); ry.AddKey(t, euler.y); rz.AddKey(t, euler.z);
        }

        string path = AnimationUtility.CalculateTransformPath(handle, root);
        SetCurve(clip, path, "m_LocalPosition.x", px);
        SetCurve(clip, path, "m_LocalPosition.y", py);
        SetCurve(clip, path, "m_LocalPosition.z", pz);
        SetCurve(clip, path, "localEulerAnglesRaw.x", rx);
        SetCurve(clip, path, "localEulerAnglesRaw.y", ry);
        SetCurve(clip, path, "localEulerAnglesRaw.z", rz);

        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = false;
        AnimationUtility.SetAnimationClipSettings(clip, settings);

        EditorUtility.SetDirty(clip);
        return clip;
    }

    // keep euler angles from jumping 359 -> 0 between keys, so the curve does not spin the wrong way
    private static Vector3 ContinuousEuler(Vector3 e, Vector3 previous)
    {
        e.x = previous.x + Mathf.DeltaAngle(previous.x, e.x);
        e.y = previous.y + Mathf.DeltaAngle(previous.y, e.y);
        e.z = previous.z + Mathf.DeltaAngle(previous.z, e.z);
        return e;
    }

    private static Bounds GetBounds(Transform t)
    {
        Renderer[] renderers = t.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return new Bounds(t.position, Vector3.zero);
        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
        return b;
    }

    private static void SetCurve(AnimationClip clip, string path, string property, AnimationCurve curve)
    {
        for (int i = 0; i < curve.length; i++)
        {
            AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
            AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
        }
        EditorCurveBinding binding = EditorCurveBinding.FloatCurve(path, typeof(Transform), property);
        AnimationUtility.SetEditorCurve(clip, binding, curve);
    }

    // One state that holds the pull clip. Speed 0: the clip never plays by itself,
    // ElectricDevice picks the moment that matches the charge.
    private static AnimatorController CreateController(AnimationClip clip)
    {
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
            AssetDatabase.DeleteAsset(ControllerPath);

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
        AnimatorState pull = stateMachine.AddState(ElectricDevice.LeverStateName);
        pull.motion = clip;
        pull.speed = 0f;
        stateMachine.defaultState = pull;
        return controller;
    }
}
