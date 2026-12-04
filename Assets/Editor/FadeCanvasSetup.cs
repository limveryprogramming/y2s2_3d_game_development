using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.UI;

// summary
// Tools > UI > Create Fade Canvas
// Builds everything the black scene transition (ScreenFader) needs:
//   Assets/Animation/UI/ScreenFade/Clear.anim, FadeOut.anim, FadeIn.anim (CanvasGroup alpha, 1 second each)
//   Assets/Animation/UI/ScreenFade/ScreenFade.controller (default Clear, states FadeOut / FadeIn)
//   Assets/Resources/FadeCanvas.prefab
// Running it again rebuilds the clips / controller and overwrites the prefab.
public static class FadeCanvasSetup
{
    private const string AnimFolder = "Assets/Animation/UI/ScreenFade";
    private const string PrefabFolder = "Assets/Resources";
    private const string PrefabPath = PrefabFolder + "/" + ScreenFader.ResourcePath + ".prefab";

    [MenuItem("Tools/UI/Create Fade Canvas")]
    public static void Create()
    {
        Directory.CreateDirectory(AnimFolder);
        Directory.CreateDirectory(PrefabFolder);
        AssetDatabase.Refresh();

        AnimationClip clear = MakeClip("Clear", 0f, 0f);
        AnimationClip fadeOut = MakeClip(ScreenFader.FadeOutState, 0f, 1f);
        AnimationClip fadeIn = MakeClip(ScreenFader.FadeInState, 1f, 0f);
        AnimatorController controller = MakeController(clear, fadeOut, fadeIn);

        GameObject root = new GameObject(ScreenFader.ResourcePath);
        try
        {
            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 999;   // above every other UI (HoldRing, PlayerUI, menus)

            CanvasScaler scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            root.AddComponent<GraphicRaycaster>();

            CanvasGroup group = root.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;

            Animator animator = root.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.updateMode = AnimatorUpdateMode.UnscaledTime;

            GameObject black = new GameObject("Black", typeof(RectTransform), typeof(Image));
            black.transform.SetParent(root.transform, false);
            RectTransform rt = (RectTransform)black.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            black.GetComponent<Image>().color = Color.black;

            ScreenFader fader = root.AddComponent<ScreenFader>();
            SerializedObject so = new SerializedObject(fader);
            so.FindProperty("group").objectReferenceValue = group;
            so.FindProperty("animator").objectReferenceValue = animator;
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Debug.Log("[Fade] created " + PrefabPath + " and the clips / controller in " + AnimFolder, saved);
            EditorGUIUtility.PingObject(saved);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static AnimationClip MakeClip(string name, float from, float to)
    {
        string path = AnimFolder + "/" + name + ".anim";
        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip == null)
        {
            clip = new AnimationClip { name = name };
            AssetDatabase.CreateAsset(clip, path);
        }
        clip.ClearCurves();

        // 1 second long: ScreenFader sets animator.speed = 1 / seconds
        AnimationCurve curve = from == to
            ? AnimationCurve.Constant(0f, 1f, from)
            : AnimationCurve.EaseInOut(0f, from, 1f, to);
        clip.SetCurve("", typeof(CanvasGroup), "m_Alpha", curve);

        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = false;
        AnimationUtility.SetAnimationClipSettings(clip, settings);

        EditorUtility.SetDirty(clip);
        return clip;
    }

    private static AnimatorController MakeController(AnimationClip clear, AnimationClip fadeOut, AnimationClip fadeIn)
    {
        string path = AnimFolder + "/ScreenFade.controller";
        AssetDatabase.DeleteAsset(path);   // rebuild clean every time
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        AnimatorStateMachine sm = controller.layers[0].stateMachine;

        AnimatorState clearState = sm.AddState("Clear");
        clearState.motion = clear;
        sm.AddState(ScreenFader.FadeOutState).motion = fadeOut;
        sm.AddState(ScreenFader.FadeInState).motion = fadeIn;
        sm.defaultState = clearState;

        // no transitions: ScreenFader plays the states directly
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        return controller;
    }
}
