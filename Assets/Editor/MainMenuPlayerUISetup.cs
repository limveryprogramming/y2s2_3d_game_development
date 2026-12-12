using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// summary
// Tools > Main Menu > Use Player UI   (run with the MainMenu scene open, then save the scene)
//
// 1. PlayerUI prefab: adds the "ControlsTutorial" panel (top-right: CONTROLS / WASD / Mouse / Left Click /
//    Hold Left Click) and fills the ControlsTutorial component on the prefab root. Every scene with
//    PlayerUI gets it. Edit the texts / look in the prefab afterwards; running again keeps your panel.
// 2. MainMenu scene: puts the same PlayerUI prefab in the parking lot and connects MenuInteractor to it
//    (HintText = the "Clock In" / "Tablet" prompt, its Canvas = HUD shown only while walking,
//    PlayerInputActions = left click through Player/Interact).
//    The old ExplorePanel crosshair / prompt / controls hint are switched off (ExplorePanel itself stays,
//    MainMenu uses it to know the player is walking). The night clock is hidden in the menu.
public static class MainMenuPlayerUISetup
{
    public const string PrefabPath = "Assets/Prefeb/UI Prefeb/PlayerUI.prefab";
    public const string InputPath = "Assets/Scripts/Player/PlayerInputActions.inputactions";
    private const string PanelName = "ControlsTutorial";

    private static readonly Color PanelColor = new Color(0f, 0f, 0f, 0.6f);
    private const string KeyColorHex = "FFD159";

    [MenuItem("Tools/Main Menu/Use Player UI")]
    private static void MenuItem()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Use Player UI", "Stop Play mode first.", "OK");
            return;
        }
        if (EditorSceneManager.GetActiveScene().name != "MainMenu")
        {
            EditorUtility.DisplayDialog("Use Player UI", "Open the MainMenu scene first.", "OK");
            return;
        }
        Setup();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    public static void Setup()
    {
        InputActionAsset input = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputPath);
        if (input == null) Debug.LogError("Use Player UI: no input actions at " + InputPath);

        if (!SetupPrefab(input)) return;
        SetupMenuScene(input);
    }

    // ---------------------------------------------------------------- prefab

    private static bool SetupPrefab(InputActionAsset input)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        if (root == null)
        {
            Debug.LogError("Use Player UI: no PlayerUI prefab at " + PrefabPath);
            return false;
        }

        try
        {
            ControlsTutorial tutorial = root.GetComponent<ControlsTutorial>();
            if (tutorial == null) tutorial = root.AddComponent<ControlsTutorial>();

            Transform panel = root.transform.Find(PanelName);
            TMP_Text[] lines;
            if (panel == null) panel = BuildPanel(root.transform, out lines);
            else lines = ExistingLines(panel);

            var so = new SerializedObject(tutorial);
            so.FindProperty("inputActions").objectReferenceValue = input;
            so.FindProperty("panel").objectReferenceValue = panel.GetComponent<CanvasGroup>();
            SerializedProperty arr = so.FindProperty("lines");
            arr.arraySize = lines.Length;
            for (int i = 0; i < lines.Length; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = lines[i];
            so.ApplyModifiedPropertiesWithoutUndo();

            panel.gameObject.SetActive(false);    // ControlsTutorial shows it
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        Debug.Log("Use Player UI: ControlsTutorial panel ready in " + PrefabPath);
        return true;
    }

    private static Transform BuildPanel(Transform root, out TMP_Text[] lines)
    {
        var go = new GameObject(PanelName, typeof(RectTransform));
        go.layer = root.gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(root, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);   // top-right, the clock is top-left
        rt.anchoredPosition = new Vector2(-40f, -30f);
        rt.sizeDelta = new Vector2(480f, 0f);

        Image bg = go.AddComponent<Image>();
        bg.color = PanelColor;
        bg.raycastTarget = false;
        Sprite rounded = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        if (rounded != null)
        {
            bg.sprite = rounded;
            bg.type = Image.Type.Sliced;
        }

        CanvasGroup group = go.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        var layout = go.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(24, 24, 16, 20);
        layout.spacing = 6f;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        go.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        Line(rt, "Header", "CONTROLS", 30f, FontStyles.Bold);
        lines = new[]
        {
            Line(rt, "Move", Key("WASD") + "Move", 24f, FontStyles.Normal),
            Line(rt, "Look", Key("Mouse") + "Look around", 24f, FontStyles.Normal),
            Line(rt, "Interact", Key("Left Click") + "Interact / pick up", 24f, FontStyles.Normal),
            Line(rt, "Hold", Key("Hold Left Click") + "Doors & actions", 24f, FontStyles.Normal),
        };
        return rt;
    }

    private static TMP_Text[] ExistingLines(Transform panel)
    {
        string[] names = { "Move", "Look", "Interact", "Hold" };
        var lines = new TMP_Text[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            Transform t = panel.Find(names[i]);
            lines[i] = t != null ? t.GetComponent<TMP_Text>() : null;
        }
        return lines;
    }

    private static string Key(string key) => "<color=#" + KeyColorHex + ">[" + key + "]</color>  ";

    private static TMP_Text Line(Transform parent, string name, string text, float size, FontStyles style)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.fontStyle = style;
        tmp.color = Color.white;
        tmp.richText = true;
        tmp.raycastTarget = false;
        return tmp;
    }

    // ---------------------------------------------------------------- MainMenu scene

    private static void SetupMenuScene(InputActionAsset input)
    {
        var scene = EditorSceneManager.GetActiveScene();

        GameObject ui = null;
        foreach (GameObject r in scene.GetRootGameObjects())
            if (r.name == "PlayerUI") { ui = r; break; }
        if (ui == null)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            ui = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            ui.name = "PlayerUI";
            Undo.RegisterCreatedObjectUndo(ui, "Add PlayerUI");
        }

        // no night clock in the parking lot
        Transform clock = Find(ui.transform, "ClockText");
        if (clock != null)
        {
            Undo.RecordObject(clock.gameObject, "Hide clock");
            clock.gameObject.SetActive(false);
        }

        Transform hint = Find(ui.transform, "HintText");
        Canvas hud = ui.GetComponent<Canvas>();

        MenuInteractor interactor = Object.FindAnyObjectByType<MenuInteractor>(FindObjectsInactive.Include);
        if (interactor != null)
        {
            var so = new SerializedObject(interactor);
            so.FindProperty("promptText").objectReferenceValue = hint != null ? hint.GetComponent<TMP_Text>() : null;
            so.FindProperty("hud").objectReferenceValue = hud;
            so.FindProperty("inputActions").objectReferenceValue = input;
            so.ApplyModifiedProperties();
        }
        else Debug.LogWarning("Use Player UI: no MenuInteractor in the scene (run Tools > Main Menu > Build 3D Menu Room).");

        // the old menu-only HUD: PlayerUI replaces it
        MainMenu menu = Object.FindAnyObjectByType<MainMenu>(FindObjectsInactive.Include);
        GameObject explore = menu != null ? new SerializedObject(menu).FindProperty("explorePanel").objectReferenceValue as GameObject : null;
        if (explore != null)
        {
            foreach (string n in new[] { "Crosshair", "Prompt", "Controls Hint" })
            {
                Transform t = Find(explore.transform, n);
                if (t == null) continue;
                Undo.RecordObject(t.gameObject, "Hide old menu HUD");
                t.gameObject.SetActive(false);
            }
        }

        if (hud != null)
        {
            Undo.RecordObject(hud, "Hide HUD");
            hud.enabled = false;                // MenuInteractor shows it while walking
        }
        Debug.Log("Use Player UI: PlayerUI is the HUD of the menu now. Save the scene to keep it.", ui);
    }

    private static Transform Find(Transform root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }
}
