using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

// summary
// Editor tool: Tools > Main Menu > Setup Sign End Shot
// Run it with the Tutorial scene open, after placing "LookSign" (a CinemachineCamera) where the sign shot starts.
// It builds the shot that plays right after the car intro:
//
//   - SignZoomIn.anim on LookSign: the camera moves (dollies) toward the sign for Shot Seconds, eased.
//   - NeonFlicker.anim on "Neon Glow Light": its intensity flickers on/off like a faulty neon sign,
//     ending fully lit.
//   - An Animator + controller on each (switched off: MenuIntroCinematic turns them on at the right time).
//   - MenuIntroCinematic: End Shot Vcam = LookSign, End Shot Seconds, End Shot Animators, Cut To Player on.
//
// Safe to run again: the clips are rebuilt from LookSign's current position.
// Tweak the result by opening the clips in the Animation window (keys are normal keyframes).
public static class SignEndShotSetup
{
    private const string VcamName = "LookSign";
    private const string LightName = "Neon Glow Light";
    private const string Folder = "Assets/Animation/KeykeySign";

    private const float ShotSeconds = 2f;
    // how much of the way to the sign the camera travels during the shot
    private const float DollyFraction = 0.4f;

    [MenuItem("Tools/Main Menu/Setup Sign End Shot")]
    private static void Setup()
    {
        CinemachineCamera vcam = FindInScene<CinemachineCamera>(VcamName);
        Light neon = FindInScene<Light>(LightName);
        MenuIntroCinematic intro = Object.FindFirstObjectByType<MenuIntroCinematic>(FindObjectsInactive.Include);

        if (vcam == null || intro == null)
        {
            EditorUtility.DisplayDialog("Setup Sign End Shot",
                "Need a CinemachineCamera named \"" + VcamName + "\" and a MenuIntroCinematic in the open scene.", "OK");
            return;
        }
        if (neon == null)
            Debug.LogWarning("[SignEndShot] no Light named \"" + LightName + "\": the shot will only zoom, no flicker.");

        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets/Animation", "KeykeySign");

        // ---- camera zoom in ----
        Transform cam = vcam.transform;
        Vector3 from = cam.localPosition;
        Vector3 target = neon != null ? neon.transform.position : cam.position + cam.forward * 5f;
        float distance = Mathf.Max(0.5f, Vector3.Dot(target - cam.position, cam.forward));
        Vector3 worldTo = cam.position + cam.forward * distance * DollyFraction;
        Vector3 to = cam.parent != null ? cam.parent.InverseTransformPoint(worldTo) : worldTo;

        var zoom = new AnimationClip { name = "SignZoomIn" };
        SetEased(zoom, "m_LocalPosition.x", from.x, to.x);
        SetEased(zoom, "m_LocalPosition.y", from.y, to.y);
        SetEased(zoom, "m_LocalPosition.z", from.z, to.z);
        Animator camAnimator = BuildAnimator(cam.gameObject, zoom);

        // ---- neon flicker ----
        Animator lightAnimator = null;
        if (neon != null)
        {
            var flicker = new AnimationClip { name = "NeonFlicker" };
            AnimationCurve curve = BuildFlickerCurve(neon.intensity);
            flicker.SetCurve("", typeof(Light), "m_Intensity", curve);
            lightAnimator = BuildAnimator(neon.gameObject, flicker);
        }

        // ---- wire MenuIntroCinematic ----
        var so = new SerializedObject(intro);
        so.FindProperty("endShotVcam").objectReferenceValue = vcam;
        so.FindProperty("endShotSeconds").floatValue = ShotSeconds;
        so.FindProperty("cutToPlayer").boolValue = true;
        SerializedProperty animators = so.FindProperty("endShotAnimators");
        animators.arraySize = lightAnimator != null ? 2 : 1;
        animators.GetArrayElementAtIndex(0).objectReferenceValue = camAnimator;
        if (lightAnimator != null) animators.GetArrayElementAtIndex(1).objectReferenceValue = lightAnimator;
        so.ApplyModifiedProperties();

        // the shot camera stays off until the intro turns it on
        Undo.RecordObject(vcam, "Setup Sign End Shot");
        vcam.enabled = false;

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(intro.gameObject.scene);
        Debug.Log("[SignEndShot] done: " + ShotSeconds + "s zoom in"
                  + (neon != null ? " + neon flicker" : "") + ". Save the scene.", intro);
    }

    private static void SetEased(AnimationClip clip, string property, float from, float to)
    {
        clip.SetCurve("", typeof(Transform), property, AnimationCurve.EaseInOut(0f, from, ShotSeconds, to));
    }

    // random on/off steps (fixed seed, so every run gives the same pattern), last key fully on
    private static AnimationCurve BuildFlickerCurve(float onIntensity)
    {
        var rng = new System.Random(1234);
        var curve = new AnimationCurve();
        float t = 0f;
        bool on = true;
        while (t < ShotSeconds - 0.15f)
        {
            curve.AddKey(t, on ? onIntensity : onIntensity * 0.05f);
            t += Mathf.Lerp(0.04f, 0.2f, (float)rng.NextDouble());
            on = rng.NextDouble() < (on ? 0.5 : 0.85);   // short dark blinks, longer lit stretches
        }
        curve.AddKey(Mathf.Max(t, ShotSeconds - 0.15f), onIntensity);
        curve.AddKey(ShotSeconds, onIntensity);

        // stepped: the light snaps on/off instead of fading
        for (int i = 0; i < curve.length; i++)
        {
            AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Constant);
            AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Constant);
        }
        return curve;
    }

    private static Animator BuildAnimator(GameObject go, AnimationClip clip)
    {
        string clipPath = Folder + "/" + clip.name + ".anim";
        string controllerPath = Folder + "/" + clip.name + ".controller";
        AssetDatabase.DeleteAsset(clipPath);
        AssetDatabase.DeleteAsset(controllerPath);

        // play once, hold the last frame
        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = false;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        AssetDatabase.CreateAsset(clip, clipPath);

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPathWithClip(controllerPath, clip);

        Animator animator = go.GetComponent<Animator>();
        if (animator == null) animator = Undo.AddComponent<Animator>(go);
        Undo.RecordObject(animator, "Setup Sign End Shot");
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.enabled = false;   // MenuIntroCinematic turns it on when the end shot starts
        return animator;
    }

    private static T FindInScene<T>(string objectName) where T : Component
    {
        foreach (T c in Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (c.gameObject.name == objectName) return c;
        }
        return null;
    }
}
