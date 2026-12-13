using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// summary
// Tools > Main Menu > Build MainMenu Scene (from Tutorial)
//   Run it with the Tutorial scene (the 3D parking lot) open. It fills Assets/Scenes/MainMenu.unity with the
//   2D main menu the PLAY sign leads to, by copying the menu UI that already lives in the lot:
//
//   MainMenuCanvas (MainMenu component) with
//     - MainPanel:  New Game / Continue / Settings / Recipe / Quit
//         New Game -> Night 1 in the first empty slot (all full -> pick a slot to overwrite) -> Hallway
//         Continue -> save slot panel (Load), greyed out without a save              -> Hallway
//         Recipe   -> RecipePanel (empty "Content" to fill in, Back button)
//     - SaveSlotPanel, QuitConfirmPanel, NightTransition (copied as they are)
//     - no ExplorePanel / TabletPanel (those are for walking around the lot)
//   SettingsMenuCanvas, AudioManager and an EventSystem.
//   After a night is won the game comes back to this scene and the save slot panel opens (Save mode).
//
//   Also puts Tutorial first and MainMenu second in Scenes In Build.
//   Safe to run again: the copied objects in MainMenu.unity are replaced (other objects there are kept).
public static class MainMenuSceneBuilder
{
    private const string MenuScenePath = "Assets/Scenes/MainMenu.unity";
    private const string LotScenePath = "Assets/Scenes/Tutorial.unity";
    private static readonly string[] CopiedRoots = { "MainMenuCanvas", "SettingsMenuCanvas", "AudioManager", "EventSystem" };

    [MenuItem("Tools/Main Menu/Build MainMenu Scene (from Tutorial)")]
    private static void Build()
    {
        const string title = "Build MainMenu Scene";
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog(title, "Stop Play mode first.", "OK");
            return;
        }
        Scene lot = EditorSceneManager.GetActiveScene();
        if (lot.name != MainMenuPlayerUISetup.LotScene)
        {
            EditorUtility.DisplayDialog(title, "Open the Tutorial scene (the 3D lot) first: the menu UI is copied from it.", "OK");
            return;
        }

        GameObject srcCanvas = FindRoot(lot, "MainMenuCanvas");
        MainMenu srcMenu = srcCanvas != null ? srcCanvas.GetComponent<MainMenu>() : null;
        if (srcMenu == null)
        {
            EditorUtility.DisplayDialog(title, "No MainMenuCanvas with a MainMenu component in the Tutorial scene.", "OK");
            return;
        }

        Scene target = EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Additive);
        try
        {
            foreach (string n in CopiedRoots)
            {
                GameObject old = FindRoot(target, n);
                if (old != null) Object.DestroyImmediate(old);
            }

            GameObject canvas = Copy(srcCanvas, target);
            Copy(FindRoot(lot, "SettingsMenuCanvas"), target);
            Copy(FindRoot(lot, "AudioManager"), target);
            CreateEventSystem(target);

            MainMenu menu = canvas.GetComponent<MainMenu>();
            RetargetButtons(target, srcMenu, menu);
            var report = new List<string>();
            SetupCanvas(canvas, menu, target, report);

            EditorSceneManager.MarkSceneDirty(target);
            EditorSceneManager.SaveScene(target);
            SetBuildOrder();
            Debug.Log("MainMenu scene built and saved:\n- " + string.Join("\n- ", report) +
                      "\nPLAY sign in the Tutorial lot -> this scene. Tutorial is scene 0, MainMenu scene 1 in Scenes In Build.");
        }
        finally
        {
            EditorSceneManager.CloseScene(target, true);
        }
    }

    // ---------------------------------------------------------------- canvas

    private static void SetupCanvas(GameObject canvas, MainMenu menu, Scene target, List<string> report)
    {
        var so = new SerializedObject(menu);

        // walking-around-the-lot parts are not needed here: with no Explore Panel MainMenu shows MainPanel
        var explore = so.FindProperty("explorePanel").objectReferenceValue as GameObject;
        if (explore != null) Object.DestroyImmediate(explore);
        so.FindProperty("explorePanel").objectReferenceValue = null;
        Transform tablet = canvas.transform.Find("TabletPanel");     // old lot tablet, if it is still there
        if (tablet != null) Object.DestroyImmediate(tablet.gameObject);

        var mainPanel = so.FindProperty("mainPanel").objectReferenceValue as GameObject;
        if (mainPanel == null)
        {
            report.Add("WARNING: the MainMenu has no Main Panel, buttons not set up");
            so.ApplyModifiedPropertiesWithoutUndo();
            return;
        }
        mainPanel.SetActive(true);
        Transform background = canvas.transform.Find("Background");
        if (background != null) background.gameObject.SetActive(true);

        Transform newGame = mainPanel.transform.Find("NewGameButton");
        Transform oldContinue = mainPanel.transform.Find("ContinueButton");
        Transform load = mainPanel.transform.Find("LoadGameButton");
        Transform settings = mainPanel.transform.Find("SettingsButton");
        Transform quit = mainPanel.transform.Find("QuitButton");
        bool upper = newGame != null && IsUpper(Label(newGame));

        // the old Continue (= latest save straight away) goes; Load Game becomes Continue (= save slots)
        if (oldContinue != null) Object.DestroyImmediate(oldContinue.gameObject);
        if (load != null)
        {
            load.name = "ContinueButton";
            SetLabel(load, upper ? "CONTINUE" : "Continue");
            so.FindProperty("loadButton").objectReferenceValue = load.GetComponent<Button>();
        }
        so.FindProperty("continueButton").objectReferenceValue = null;

        // Credits: a copy of the Settings button that calls OnRecipe (opens the credits panel)
        Transform recipe = mainPanel.transform.Find("CreditsButton");
        if (recipe == null && settings != null)
        {
            recipe = Object.Instantiate(settings.gameObject, mainPanel.transform).transform;
            recipe.name = "CreditsButton";
            SetLabel(recipe, upper ? "CREDITS" : "Credits");
            SetOnlyListener(recipe.GetComponent<Button>(), menu.OnRecipe);
        }

        // order: New Game, Continue, Settings, Recipe, Quit
        int i = 0;
        foreach (Transform t in new[] { newGame, load, settings, recipe, quit })
            if (t != null) t.SetSiblingIndex(i++);

        GameObject recipePanel = BuildRecipePanel(canvas.transform, menu, settings, upper);
        so.FindProperty("recipePanel").objectReferenceValue = recipePanel;

        // settings panel: the copy in this scene
        SettingsMenu settingsMenu = null;
        GameObject settingsRoot = FindRoot(target, "SettingsMenuCanvas");
        if (settingsRoot != null) settingsMenu = settingsRoot.GetComponentInChildren<SettingsMenu>(true);
        so.FindProperty("settingsPanel").objectReferenceValue = settingsMenu != null ? settingsMenu.gameObject : null;

        so.ApplyModifiedPropertiesWithoutUndo();
        report.Add("MainPanel: New Game / Continue (save slots) / Settings / Recipe / Quit");
        report.Add("RecipePanel added (put the recipes under RecipePanel/Content)");
        report.Add(settingsMenu != null ? "Settings panel linked" : "WARNING: no SettingsMenu copied");
    }

    private static GameObject BuildRecipePanel(Transform canvas, MainMenu menu, Transform buttonTemplate, bool upper)
    {
        Transform old = canvas.Find("CreditsPanel");
        if (old != null) Object.DestroyImmediate(old.gameObject);

        var panel = Rect("CreditsPanel", canvas, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        // above the menu, below the fade of NightTransition
        Transform transition = canvas.Find("NightTransition");
        panel.SetSiblingIndex(transition != null ? transition.GetSiblingIndex() : canvas.childCount - 1);
        var bg = panel.gameObject.AddComponent<Image>();
        bg.color = new Color(0.04f, 0.04f, 0.05f, 0.96f);

        RectTransform titleRt = Rect("Title", panel, new Vector2(0f, 0.85f), new Vector2(1f, 0.97f), Vector2.zero, Vector2.zero);
        var title = titleRt.gameObject.AddComponent<TextMeshProUGUI>();
        title.text = upper ? "CREDITS" : "Credits";
        title.fontSize = 64f;
        title.fontStyle = FontStyles.Bold;
        title.alignment = TextAlignmentOptions.Center;
        title.color = Color.white;
        title.raycastTarget = false;

        // credits list
        RectTransform content = Rect("Content", panel, new Vector2(0.1f, 0.18f), new Vector2(0.9f, 0.83f), Vector2.zero, Vector2.zero);
        RectTransform creditsRt = Rect("CreditsText", content, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var credits = creditsRt.gameObject.AddComponent<TextMeshProUGUI>();
        credits.text = "PROGRAMMER:\nLIM ZHEN XING\nSIA CHI KHENG\nGOH JIAN XUN\n\n3D ARTIST:\nMAXIMUS CHONG\nNICHOLAS";
        credits.fontSize = 44f;
        credits.alignment = TextAlignmentOptions.Top;
        credits.color = Color.white;
        credits.raycastTarget = false;

        if (buttonTemplate != null)
        {
            var back = (RectTransform)Object.Instantiate(buttonTemplate.gameObject, panel).transform;
            back.name = "BackButton";
            back.anchorMin = back.anchorMax = back.pivot = new Vector2(0.5f, 0f);
            back.anchoredPosition = new Vector2(0f, 60f);
            SetLabel(back, upper ? "BACK" : "Back");
            SetOnlyListener(back.GetComponent<Button>(), menu.Back);
        }

        panel.gameObject.SetActive(false);
        return panel.gameObject;
    }

    // ---------------------------------------------------------------- copying

    private static GameObject Copy(GameObject src, Scene target)
    {
        if (src == null) return null;
        GameObject copy = Object.Instantiate(src);
        copy.name = src.name;
        SceneManager.MoveGameObjectToScene(copy, target);
        return copy;
    }

    private static void CreateEventSystem(Scene target)
    {
        var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        SceneManager.MoveGameObjectToScene(go, target);
    }

    // Buttons outside the canvas (e.g. the settings Back button) still call the MainMenu of the lot: point them at the copy
    private static void RetargetButtons(Scene target, MainMenu from, MainMenu to)
    {
        foreach (GameObject root in target.GetRootGameObjects())
        {
            foreach (Button b in root.GetComponentsInChildren<Button>(true))
            {
                var so = new SerializedObject(b);
                SerializedProperty calls = so.FindProperty("m_OnClick.m_PersistentCalls.m_Calls");
                bool changed = false;
                for (int i = 0; i < calls.arraySize; i++)
                {
                    SerializedProperty t = calls.GetArrayElementAtIndex(i).FindPropertyRelative("m_Target");
                    if (t.objectReferenceValue == from) { t.objectReferenceValue = to; changed = true; }
                    else if (t.objectReferenceValue == from.gameObject) { t.objectReferenceValue = to.gameObject; changed = true; }
                }
                if (changed) so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }

    private static void SetOnlyListener(Button button, UnityEngine.Events.UnityAction action)
    {
        if (button == null) return;
        while (button.onClick.GetPersistentEventCount() > 0) UnityEventTools.RemovePersistentListener(button.onClick, 0);
        UnityEventTools.AddPersistentListener(button.onClick, action);
    }

    private static void SetBuildOrder()
    {
        var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        scenes.RemoveAll(s => s.path == LotScenePath || s.path == MenuScenePath);
        scenes.Insert(0, new EditorBuildSettingsScene(LotScenePath, true));
        scenes.Insert(1, new EditorBuildSettingsScene(MenuScenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    // ---------------------------------------------------------------- helpers

    private static string Label(Transform button)
    {
        TMP_Text t = button.GetComponentInChildren<TMP_Text>(true);
        return t != null ? t.text : "";
    }

    private static void SetLabel(Transform button, string text)
    {
        TMP_Text t = button.GetComponentInChildren<TMP_Text>(true);
        if (t != null) t.text = text;
    }

    private static bool IsUpper(string s) => s.Length > 0 && s == s.ToUpperInvariant();

    private static RectTransform Rect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
        return rt;
    }

    private static GameObject FindRoot(Scene scene, string name)
    {
        foreach (GameObject r in scene.GetRootGameObjects())
            if (r.name == name) return r;
        return null;
    }
}
