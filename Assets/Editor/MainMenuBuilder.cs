using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// summary
// Editor tool: Tools > Main Menu > Build Menu UI
// Run it once with the MainMenu scene open. Under the canvas that has the MainMenu script it builds:
// - MainPanel:        Continue / New Game / Load Game / Settings / Quit
// - SaveSlotPanel:    3 slot rows (with Delete), Back, Skip, and an "Are you sure?" dialog
// - QuitConfirmPanel: Quit / Cancel
// - NightTransition:  black "NIGHT 2 / 12:00 AM" screen with an Animator fade
//                     (creates Assets/Animation/UI/NightTransitionShow.anim + NightTransition.controller)
// It also adds SettingsMenuCanvas (if missing) with a Back button and connects every reference and button.
// Tools > Main Menu > Setup Settings Panel does ONLY the settings part, without rebuilding the menu.
//
// Every button is an instance of Assets/Prefeb/UI Prefeb/UIButton.prefab with ButtonSfx added,
// so restyling that ONE prefab (sprite, font, colours) restyles the whole menu.
// Safe to run again: it deletes the objects it built before and builds them fresh
// (anything you changed by hand on those objects is lost, so restyle the prefab instead).
public static class MainMenuBuilder
{
    private const string ButtonPrefabPath = "Assets/Prefeb/UI Prefeb/UIButton.prefab";
    private const string AnimFolder = "Assets/Animation/UI";
    private const string ClipPath = AnimFolder + "/NightTransitionShow.anim";
    private const string ControllerPath = AnimFolder + "/NightTransition.controller";

    private const string MainPanelName = "MainPanel";
    private const string SlotPanelName = "SaveSlotPanel";
    private const string QuitPanelName = "QuitConfirmPanel";
    private const string TransitionName = "NightTransition";
    private const string SettingsBackName = "BackButton";
    private const string SettingsCanvasName = "SettingsMenuCanvas";
    private const string SettingsPrefabPath = "Assets/Prefeb/UI Prefeb/SettingsMenuCanvas.prefab";

    private static readonly Color PanelColor = new Color(0f, 0f, 0f, 0.8f);
    private static readonly Color RowColor = new Color(0.12f, 0.12f, 0.14f, 0.95f);

    private static GameObject buttonPrefab;
    private static TMP_FontAsset font;

    [MenuItem("Tools/Main Menu/Build Menu UI")]
    private static void Build()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Main Menu Builder", "Stop Play mode first.", "OK");
            return;
        }

        MainMenu menu = Object.FindAnyObjectByType<MainMenu>(FindObjectsInactive.Include);
        if (menu == null)
        {
            EditorUtility.DisplayDialog("Main Menu Builder", "No MainMenu script found. Open the MainMenu scene first.", "OK");
            return;
        }

        buttonPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ButtonPrefabPath);
        if (buttonPrefab == null)
        {
            EditorUtility.DisplayDialog("Main Menu Builder", "Button prefab not found at " + ButtonPrefabPath, "OK");
            return;
        }

        TMP_Text prefabText = buttonPrefab.GetComponentInChildren<TMP_Text>(true);
        font = prefabText != null ? prefabText.font : TMP_Settings.defaultFontAsset;

        Transform canvas = menu.transform;
        foreach (string old in new[] { MainPanelName, SlotPanelName, QuitPanelName, TransitionName })
        {
            Transform found = canvas.Find(old);
            if (found != null) Undo.DestroyObjectImmediate(found.gameObject);
        }

        // ---------- build ----------
        BuildMainPanel(canvas, menu, out GameObject mainPanel, out Button continueButton, out Button loadButton);
        SaveSlotMenu slotMenu = BuildSlotPanel(canvas);
        GameObject quitPanel = BuildQuitPanel(canvas, menu);
        NightTransition transition = BuildTransition(canvas);
        GameObject settingsPanel = SetupSettingsPanel(menu);

        // ---------- connect MainMenu ----------
        SerializedObject so = new SerializedObject(menu);
        so.FindProperty("mainPanel").objectReferenceValue = mainPanel;
        so.FindProperty("saveSlotMenu").objectReferenceValue = slotMenu;
        so.FindProperty("settingsPanel").objectReferenceValue = settingsPanel;
        so.FindProperty("quitConfirmPanel").objectReferenceValue = quitPanel;
        so.FindProperty("nightTransition").objectReferenceValue = transition;
        so.FindProperty("continueButton").objectReferenceValue = continueButton;
        so.FindProperty("loadButton").objectReferenceValue = loadButton;
        so.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(menu.gameObject.scene);
        Selection.activeGameObject = mainPanel;

        EditorUtility.DisplayDialog("Main Menu Builder",
            "Menu built. Save the scene (Ctrl+S).\n\n" +
            "If there is an old \"Play\" button directly under the canvas, delete it.\n" +
            (settingsPanel == null ? "\nNo SettingsMenuCanvas found: assign Settings Panel on MainMenu by hand." : ""),
            "OK");
    }

    // ---------- panels ----------

    private static void BuildMainPanel(Transform canvas, MainMenu menu, out GameObject panel, out Button continueButton, out Button loadButton)
    {
        panel = CreateUI(MainPanelName, canvas);
        RectTransform rt = (RectTransform)panel.transform;
        // left side of the screen, buttons stacked from the middle down
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(0.4f, 1f);
        rt.offsetMin = new Vector2(120f, 120f);
        rt.offsetMax = new Vector2(0f, -120f);

        VerticalLayoutGroup layout = panel.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 18f;
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        continueButton = CreateButton(panel.transform, "ContinueButton", "Continue", new Vector2(360f, 80f), menu.OnContinue);
        CreateButton(panel.transform, "NewGameButton", "New Game", new Vector2(360f, 80f), menu.OnNewGame);
        loadButton = CreateButton(panel.transform, "LoadGameButton", "Load Game", new Vector2(360f, 80f), menu.OnLoadGame);
        CreateButton(panel.transform, "SettingsButton", "Settings", new Vector2(360f, 80f), menu.OnSettings);
        CreateButton(panel.transform, "QuitButton", "Quit", new Vector2(360f, 80f), menu.OnQuit);
    }

    private static SaveSlotMenu BuildSlotPanel(Transform canvas)
    {
        GameObject panel = CreateUI(SlotPanelName, canvas);
        Stretch(panel);
        panel.AddComponent<Image>().color = PanelColor;
        panel.SetActive(false);

        TMP_Text header = CreateText(panel.transform, "Header", "NEW GAME", 56f, TextAlignmentOptions.Center);
        Place(header.gameObject, new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(1200f, 180f));

        // the slot rows
        GameObject list = CreateUI("SlotList", panel.transform);
        Place(list, new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(1100f, 520f));
        VerticalLayoutGroup layout = list.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 24f;
        layout.childControlWidth = true;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        SaveSlotUI[] slots = new SaveSlotUI[SaveSystem.SlotCount];
        for (int i = 0; i < slots.Length; i++) slots[i] = BuildSlotRow(list.transform, i);

        Button back = CreateButton(panel.transform, "BackButton", "Back", new Vector2(300f, 80f), null);
        Place(back.gameObject, new Vector2(0.5f, 0f), new Vector2(0f, 110f), new Vector2(300f, 80f));

        Button skip = CreateButton(panel.transform, "SkipButton", "Continue Without Saving", new Vector2(520f, 80f), null);
        Place(skip.gameObject, new Vector2(0.5f, 0f), new Vector2(0f, 110f), new Vector2(520f, 80f));

        // confirm dialog, last child so it draws on top
        GameObject confirm = CreateUI("ConfirmDialog", panel.transform);
        Stretch(confirm);
        confirm.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.7f);   // also blocks clicks behind it
        GameObject box = CreateUI("Box", confirm.transform);
        Place(box, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820f, 380f));
        box.AddComponent<Image>().color = RowColor;
        TMP_Text confirmText = CreateText(box.transform, "Message", "Are you sure?", 38f, TextAlignmentOptions.Center);
        Place(confirmText.gameObject, new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(740f, 180f));
        Button yes = CreateButton(box.transform, "YesButton", "Yes", new Vector2(260f, 80f), null);
        Place(yes.gameObject, new Vector2(0.5f, 0f), new Vector2(-160f, 80f), new Vector2(260f, 80f));
        Button no = CreateButton(box.transform, "NoButton", "No", new Vector2(260f, 80f), null);
        Place(no.gameObject, new Vector2(0.5f, 0f), new Vector2(160f, 80f), new Vector2(260f, 80f));
        confirm.SetActive(false);

        SaveSlotMenu slotMenu = panel.AddComponent<SaveSlotMenu>();
        SerializedObject so = new SerializedObject(slotMenu);
        so.FindProperty("headerText").objectReferenceValue = header;
        SerializedProperty slotsProp = so.FindProperty("slots");
        slotsProp.arraySize = slots.Length;
        for (int i = 0; i < slots.Length; i++) slotsProp.GetArrayElementAtIndex(i).objectReferenceValue = slots[i];
        so.FindProperty("backButton").objectReferenceValue = back;
        so.FindProperty("skipButton").objectReferenceValue = skip;
        so.FindProperty("confirmPanel").objectReferenceValue = confirm;
        so.FindProperty("confirmText").objectReferenceValue = confirmText;
        so.FindProperty("confirmYesButton").objectReferenceValue = yes;
        so.FindProperty("confirmNoButton").objectReferenceValue = no;
        so.ApplyModifiedProperties();
        return slotMenu;
    }

    private static SaveSlotUI BuildSlotRow(Transform parent, int index)
    {
        GameObject row = CreateUI("Slot" + (index + 1), parent);
        ((RectTransform)row.transform).sizeDelta = new Vector2(0f, 150f);
        Image bg = row.AddComponent<Image>();
        bg.color = RowColor;
        Button select = row.AddComponent<Button>();
        select.targetGraphic = bg;
        row.AddComponent<ButtonSfx>();

        TMP_Text title = CreateText(row.transform, "Title", "Slot " + (index + 1), 44f, TextAlignmentOptions.Left);
        RectTransform t = (RectTransform)title.transform;
        t.anchorMin = new Vector2(0f, 0f);
        t.anchorMax = new Vector2(0.35f, 1f);
        t.offsetMin = new Vector2(40f, 0f);
        t.offsetMax = Vector2.zero;

        TMP_Text detail = CreateText(row.transform, "Detail", "- Empty -", 32f, TextAlignmentOptions.Left);
        RectTransform d = (RectTransform)detail.transform;
        d.anchorMin = new Vector2(0.35f, 0f);
        d.anchorMax = new Vector2(1f, 1f);
        d.offsetMin = Vector2.zero;
        d.offsetMax = new Vector2(-220f, 0f);

        Button delete = CreateButton(row.transform, "DeleteButton", "Delete", new Vector2(170f, 70f), null);
        RectTransform del = (RectTransform)delete.transform;
        del.anchorMin = del.anchorMax = new Vector2(1f, 0.5f);
        del.pivot = new Vector2(1f, 0.5f);
        del.anchoredPosition = new Vector2(-30f, 0f);

        SaveSlotUI ui = row.AddComponent<SaveSlotUI>();
        SerializedObject so = new SerializedObject(ui);
        so.FindProperty("selectButton").objectReferenceValue = select;
        so.FindProperty("deleteButton").objectReferenceValue = delete;
        so.FindProperty("titleText").objectReferenceValue = title;
        so.FindProperty("detailText").objectReferenceValue = detail;
        so.ApplyModifiedProperties();
        return ui;
    }

    private static GameObject BuildQuitPanel(Transform canvas, MainMenu menu)
    {
        GameObject panel = CreateUI(QuitPanelName, canvas);
        Stretch(panel);
        panel.AddComponent<Image>().color = PanelColor;

        TMP_Text text = CreateText(panel.transform, "Message", "Quit the game?", 52f, TextAlignmentOptions.Center);
        Place(text.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0f, 90f), new Vector2(900f, 140f));

        Button quit = CreateButton(panel.transform, "QuitButton", "Quit", new Vector2(280f, 80f), menu.OnConfirmQuit);
        Place(quit.gameObject, new Vector2(0.5f, 0.5f), new Vector2(-170f, -60f), new Vector2(280f, 80f));
        Button cancel = CreateButton(panel.transform, "CancelButton", "Cancel", new Vector2(280f, 80f), menu.Back);
        Place(cancel.gameObject, new Vector2(0.5f, 0.5f), new Vector2(170f, -60f), new Vector2(280f, 80f));

        panel.SetActive(false);
        return panel;
    }

    private static NightTransition BuildTransition(Transform canvas)
    {
        GameObject panel = CreateUI(TransitionName, canvas);
        Stretch(panel);
        panel.AddComponent<Image>().color = Color.black;
        CanvasGroup group = panel.AddComponent<CanvasGroup>();
        group.alpha = 0f;

        TMP_Text night = CreateText(panel.transform, "NightText", "NIGHT 1", 110f, TextAlignmentOptions.Center);
        Place(night.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(1200f, 160f));
        TMP_Text time = CreateText(panel.transform, "TimeText", "12:00 AM", 44f, TextAlignmentOptions.Center);
        Place(time.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0f, -70f), new Vector2(800f, 80f));

        Animator animator = panel.AddComponent<Animator>();
        animator.runtimeAnimatorController = CreateTransitionController();
        animator.updateMode = AnimatorUpdateMode.UnscaledTime;

        NightTransition transition = panel.AddComponent<NightTransition>();
        SerializedObject so = new SerializedObject(transition);
        so.FindProperty("nightText").objectReferenceValue = night;
        so.FindProperty("animator").objectReferenceValue = animator;
        so.ApplyModifiedProperties();

        panel.transform.SetAsLastSibling();   // draws over everything
        panel.SetActive(false);
        return transition;
    }

    // fade in (0.8s), hold, the scene loads when the clip ends (screen stays black while loading)
    private static AnimatorController CreateTransitionController()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Animation")) AssetDatabase.CreateFolder("Assets", "Animation");
        if (!AssetDatabase.IsValidFolder(AnimFolder)) AssetDatabase.CreateFolder("Assets/Animation", "UI");

        AnimationClip clip = new AnimationClip { name = "NightTransitionShow" };
        AnimationCurve alpha = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.8f, 1f), new Keyframe(2.6f, 1f));
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(CanvasGroup), "m_Alpha"), alpha);

        AssetDatabase.DeleteAsset(ClipPath);
        AssetDatabase.CreateAsset(clip, ClipPath);

        AssetDatabase.DeleteAsset(ControllerPath);
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        AnimatorState idle = sm.AddState("Idle");                       // default: does nothing
        AnimatorState show = sm.AddState(NightTransition.ShowStateName);
        show.motion = clip;
        sm.defaultState = idle;

        AssetDatabase.SaveAssets();
        return controller;
    }

    // Tools > Main Menu > Setup Settings Panel
    // Only fixes the Settings panel (does NOT rebuild the rest of the menu):
    // puts SettingsMenuCanvas in the scene if it is missing, gives it a Back button,
    // connects it to MainMenu, and adds an AudioManager if the scene has none (so the sliders work).
    [MenuItem("Tools/Main Menu/Setup Settings Panel")]
    private static void SetupSettingsOnly()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Settings Setup", "Stop Play mode first.", "OK");
            return;
        }

        MainMenu menu = Object.FindAnyObjectByType<MainMenu>(FindObjectsInactive.Include);
        if (menu == null)
        {
            EditorUtility.DisplayDialog("Settings Setup", "No MainMenu script found. Open the MainMenu scene first.", "OK");
            return;
        }

        buttonPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ButtonPrefabPath);
        if (buttonPrefab == null)
        {
            EditorUtility.DisplayDialog("Settings Setup", "Button prefab not found at " + ButtonPrefabPath, "OK");
            return;
        }
        TMP_Text prefabText = buttonPrefab.GetComponentInChildren<TMP_Text>(true);
        font = prefabText != null ? prefabText.font : TMP_Settings.defaultFontAsset;

        GameObject settingsPanel = SetupSettingsPanel(menu);
        if (settingsPanel == null)
        {
            EditorUtility.DisplayDialog("Settings Setup", "SettingsMenuCanvas prefab not found at " + SettingsPrefabPath, "OK");
            return;
        }

        SerializedObject so = new SerializedObject(menu);
        so.FindProperty("settingsPanel").objectReferenceValue = settingsPanel;
        so.ApplyModifiedProperties();

        bool addedAudio = EnsureAudioManager(menu.gameObject.scene);

        EditorSceneManager.MarkSceneDirty(menu.gameObject.scene);
        Selection.activeGameObject = settingsPanel;

        EditorUtility.DisplayDialog("Settings Setup",
            "Settings panel connected. Save the scene (Ctrl+S)." +
            (addedAudio ? "\n\nAn AudioManager was added: drag your BGM clip and button click clip into it." : ""),
            "OK");
    }

    // SettingsMenuCanvas is a separate prefab in the scene: use it as the settings panel and give it a Back button.
    // If the scene does not have it yet, it is added from the prefab.
    private static GameObject SetupSettingsPanel(MainMenu menu)
    {
        GameObject settings = null;
        foreach (GameObject root in menu.gameObject.scene.GetRootGameObjects())
        {
            Transform found = root.name == SettingsCanvasName ? root.transform : FindDeep(root.transform, SettingsCanvasName);
            if (found != null) { settings = found.gameObject; break; }
        }

        if (settings == null)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SettingsPrefabPath);
            if (prefab == null) return null;

            settings = (GameObject)PrefabUtility.InstantiatePrefab(prefab, menu.gameObject.scene);
            Undo.RegisterCreatedObjectUndo(settings, "Setup Settings Panel");
            settings.name = SettingsCanvasName;
        }

        // draw above the main menu canvas
        Canvas menuCanvas = menu.GetComponentInParent<Canvas>(true);
        Canvas settingsCanvas = settings.GetComponent<Canvas>();
        if (menuCanvas != null && settingsCanvas != null && settingsCanvas.sortingOrder <= menuCanvas.sortingOrder)
        {
            Undo.RecordObject(settingsCanvas, "Setup Settings Panel");
            settingsCanvas.sortingOrder = menuCanvas.sortingOrder + 1;
        }

        Transform oldBack = settings.transform.Find(SettingsBackName);
        if (oldBack != null) Undo.DestroyObjectImmediate(oldBack.gameObject);

        Button back = CreateButton(settings.transform, SettingsBackName, "Back", new Vector2(300f, 80f), menu.Back);
        Place(back.gameObject, new Vector2(0.5f, 0f), new Vector2(0f, 110f), new Vector2(300f, 80f));
        settings.SetActive(false);
        return settings;
    }

    // The settings sliders need an AudioManager. Adds one (with a BGM and an SFX AudioSource) if the scene has none.
    private static bool EnsureAudioManager(UnityEngine.SceneManagement.Scene scene)
    {
        AudioManager existing = Object.FindAnyObjectByType<AudioManager>(FindObjectsInactive.Include);
        if (existing != null && existing.gameObject.scene == scene) return false;

        GameObject go = new GameObject("AudioManager");
        Undo.RegisterCreatedObjectUndo(go, "Setup Settings Panel");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
        AudioManager manager = go.AddComponent<AudioManager>();

        AudioSource bgm = CreateAudioChild(go.transform, "BGM", true);
        AudioSource sfx = CreateAudioChild(go.transform, "SFX", false);

        SerializedObject so = new SerializedObject(manager);
        so.FindProperty("bgmSource").objectReferenceValue = bgm;
        so.FindProperty("sfxSource").objectReferenceValue = sfx;
        so.ApplyModifiedProperties();
        return true;
    }

    private static AudioSource CreateAudioChild(Transform parent, string name, bool loop)
    {
        GameObject child = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(child, "Setup Settings Panel");
        child.transform.SetParent(parent, false);
        AudioSource source = child.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = loop;
        source.spatialBlend = 0f;   // 2D sound
        return source;
    }

    // ---------- helpers ----------

    private static GameObject CreateUI(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(go, "Build Main Menu");
        go.layer = LayerMask.NameToLayer("UI");
        go.transform.SetParent(parent, false);
        return go;
    }

    private static Button CreateButton(Transform parent, string name, string label, Vector2 size, UnityAction onClick)
    {
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(buttonPrefab, parent);
        Undo.RegisterCreatedObjectUndo(go, "Build Main Menu");
        go.name = name;
        ((RectTransform)go.transform).sizeDelta = size;

        TMP_Text text = go.GetComponentInChildren<TMP_Text>(true);
        if (text != null) text.text = label;

        if (go.GetComponent<ButtonSfx>() == null) go.AddComponent<ButtonSfx>();

        Button button = go.GetComponent<Button>();
        if (onClick != null) UnityEventTools.AddPersistentListener(button.onClick, onClick);
        return button;
    }

    private static TMP_Text CreateText(Transform parent, string name, string content, float size, TextAlignmentOptions align)
    {
        GameObject go = CreateUI(name, parent);
        TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
        text.text = content;
        text.fontSize = size;
        text.alignment = align;
        text.color = Color.white;
        text.raycastTarget = false;     // text never blocks button clicks
        if (font != null) text.font = font;
        return text;
    }

    private static void Stretch(GameObject go)
    {
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    // anchor + pivot at the same point, then offset and size from there
    private static void Place(GameObject go, Vector2 anchor, Vector2 position, Vector2 size)
    {
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
    }

    private static Transform FindDeep(Transform parent, string name)
    {
        foreach (Transform child in parent)
        {
            if (child.name == name) return child;
            Transform found = FindDeep(child, name);
            if (found != null) return found;
        }
        return null;
    }
}
