using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;
using UnityEngine.UI;

// summary
// Editor tool for the MainMenu scene (run it with MainMenu open, then save the scene):
//
//   Tools > Main Menu > Build Tablet
//     1. "Tablet Pickup" next to the car's headlights (GTA style): a glowing see-through cylinder with
//        a white tablet floating and spinning inside, "TABLET" written on both sides. Always visible.
//        Look at it + left click -> the tablet opens (MenuTabletPickup -> MainMenu.OnTablet).
//     2. "TabletPanel" on MainMenuCanvas: dark backdrop, a tablet-sized white screen with
//        Setting / Tutorial / Recipe buttons and Close. Each button opens an empty page with a Return button.
//        Put the page contents under each page's "Content" object.
//     3. Connects MainMenu.tabletPanel and every button.
//     4. The "Clock In" page (New Game / Continue) opened from the staff door - see Setup Door Clock-In.
//
//   Tools > Main Menu > Setup Door Clock-In
//     Adds (or rebuilds) only the "ClockIn" page inside the existing TabletPanel, so the other pages
//     you filled in are kept, and puts MenuDoor on the Door (replacing its ClickDebugLog).
//     Also runs Tools > Main Menu > Use Player UI (PlayerUI HUD + controls tutorial in the menu).
//     Door + left click -> tablet on Clock In: New Game or Continue (save slots) -> the night starts in the Hallway.
//
// Safe to run again: it removes the pick-up and panel it built before (so anything you added inside
// them is lost - move the pick-up by moving it after building, not by editing this file).
// The car is the selected object with "car" in its name, or "Car (placeholder)".
public static class MainMenuTabletSetup
{
    private const string PickupName = "Tablet Pickup";
    private const string PanelName = "TabletPanel";
    private const string ClockInName = "ClockIn";
    private const string DoorName = "Door";

    // ---- pick-up ----
    private static readonly Vector3 PickupOffset = new Vector3(0.4f, 0f, 1.6f);   // from the right headlight: out to the side, ahead
    private const float MarkerRadius = 0.55f, MarkerHeight = 1.1f;
    private static readonly Color MarkerColor = new Color(1f, 0.8f, 0.3f, 0.55f);
    private const float TabletHeight = 1.15f;                                       // centre of the floating tablet
    private static readonly Vector3 TabletSize = new Vector3(0.44f, 0.6f, 0.035f);

    // ---- UI ----
    private static readonly Color Backdrop = new Color(0f, 0f, 0f, 0.6f);
    private static readonly Color Bezel = new Color(0.07f, 0.07f, 0.08f);
    private static readonly Color ScreenWhite = Color.white;
    private static readonly Color TextDark = new Color(0.1f, 0.1f, 0.12f);
    private static readonly Color ButtonNormal = new Color(0.16f, 0.16f, 0.18f);
    private static readonly Color ButtonHover = new Color(1f, 0.82f, 0.35f);

    [MenuItem("Tools/Main Menu/Build Tablet")]
    private static void BuildMenu()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Build Tablet", "Stop Play mode first.", "OK");
            return;
        }
        if (EditorSceneManager.GetActiveScene().name != "MainMenu")
        {
            EditorUtility.DisplayDialog("Build Tablet", "Open the MainMenu scene first.", "OK");
            return;
        }

        MainMenu menu = Object.FindAnyObjectByType<MainMenu>(FindObjectsInactive.Include);
        if (menu == null)
        {
            EditorUtility.DisplayDialog("Build Tablet", "No MainMenu in the scene.", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Build Tablet");
        int group = Undo.GetCurrentGroup();

        GameObject panel = BuildPanel(menu);
        GameObject pickup = BuildPickup(menu);

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        if (pickup != null) Selection.activeGameObject = pickup;
        Debug.Log("Tablet built: \"" + PickupName + "\" by the car, \"" + PanelName + "\" on " +
                  (panel != null && panel.transform.parent != null ? panel.transform.parent.name : "the canvas") +
                  ". Save the scene to keep it.", pickup);
    }

    // ---------------------------------------------------------------- pick-up

    private static GameObject BuildPickup(MainMenu menu)
    {
        GameObject old = GameObject.Find(PickupName);
        if (old != null) Undo.DestroyObjectImmediate(old);

        // where: beside the right headlight of the car (same maths as the Car FX tool)
        Vector3 pos = new Vector3(-2f, 0f, 4f);
        GameObject car = Selection.activeGameObject;
        if (car == null || car.name.ToLowerInvariant().IndexOf("car") < 0 || car.GetComponentInChildren<Renderer>() == null)
            car = GameObject.Find(MainMenuAtmosphereSetup.CarName);
        if (car != null)
        {
            Bounds b = MainMenuAtmosphereSetup.LocalBoundsMetres(car.transform);
            float sideX = Mathf.Max(0.2f, b.size.x * 0.5f - 0.3f);
            var local = new Vector3(b.center.x + sideX + PickupOffset.x, b.min.y + PickupOffset.y, b.max.z + PickupOffset.z);
            pos = car.transform.position + car.transform.rotation * local;
        }
        else Debug.LogWarning("Build Tablet: no car found, the pick-up is at " + pos + ". Move it where you like.");

        var root = new GameObject(PickupName);
        Undo.RegisterCreatedObjectUndo(root, "Create Tablet Pickup");
        root.transform.position = pos;
        if (car != null) root.transform.rotation = Quaternion.Euler(0f, car.transform.eulerAngles.y, 0f);

        string folder = MainMenuAtmosphereSetup.AssetFolder;
        Texture2D fade = MainMenuAtmosphereSetup.MakeTexture("MarkerFade", 64, (u, v) => Mathf.Pow(1f - v, 1.5f));
        Material markerMat = MainMenuAtmosphereSetup.Particle("TabletMarker", fade, MarkerColor, true, 0.3f);
        Material bezelMat = MainMenuAtmosphereSetup.Emissive("TabletBezel", Bezel, 0f);
        Material screenMat = MainMenuAtmosphereSetup.Emissive("TabletScreen", ScreenWhite, 0.8f);

        // glowing cylinder (open tube: no caps), bright at the bottom and fading upwards
        var marker = new GameObject("Marker");
        marker.transform.SetParent(root.transform, false);
        marker.AddComponent<MeshFilter>().sharedMesh = Tube(folder + "/TabletMarkerTube.asset", MarkerRadius, MarkerHeight, 32);
        var mr = marker.AddComponent<MeshRenderer>();
        mr.sharedMaterial = markerMat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;

        var lightGo = new GameObject("Marker Light");
        lightGo.transform.SetParent(root.transform, false);
        lightGo.transform.localPosition = new Vector3(0f, 0.5f, 0f);
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = MarkerColor;
        light.intensity = 2f;
        light.range = 3f;
        light.shadows = LightShadows.None;

        // the floating tablet (spins and bobs at runtime)
        var tablet = new GameObject("Tablet");
        tablet.transform.SetParent(root.transform, false);
        tablet.transform.localPosition = new Vector3(0f, TabletHeight, 0f);
        var col = tablet.AddComponent<BoxCollider>();
        col.isTrigger = true;                                    // the player walks through, the look ray still finds it
        col.size = new Vector3(0.6f, 0.85f, 0.6f);

        Block(tablet, "Bezel", TabletSize + new Vector3(0.05f, 0.06f, -0.01f), bezelMat);
        Block(tablet, "Screen", TabletSize, screenMat);
        Label(tablet, "Label Front", -TabletSize.z * 0.5f - 0.004f, 0f);
        Label(tablet, "Label Back", TabletSize.z * 0.5f + 0.004f, 180f);

        var pickup = root.AddComponent<MenuTabletPickup>();
        var so = new SerializedObject(pickup);
        so.FindProperty("menu").objectReferenceValue = menu;
        so.FindProperty("spinner").objectReferenceValue = tablet.transform;
        so.ApplyModifiedPropertiesWithoutUndo();
        return root;
    }

    private static void Block(GameObject parent, string name, Vector3 size, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.name = name;
        go.transform.SetParent(parent.transform, false);
        go.transform.localScale = size;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
    }

    // 3D text on the tablet screen; TMP text is read from -Z, so the back one is turned around
    private static void Label(GameObject parent, string name, float z, float yaw)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, z);
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        var tmp = go.AddComponent<TextMeshPro>();
        tmp.rectTransform.sizeDelta = new Vector2(TabletSize.x * 0.85f, TabletSize.y * 0.8f);
        tmp.text = "TABLET";
        tmp.fontStyle = FontStyles.Bold;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 0.2f;
        tmp.fontSizeMax = 1.2f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = TextDark;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
    }

    // open cylinder along +Y from 0 to height; v = 0 at the bottom, 1 at the top
    private static Mesh Tube(string path, float radius, float height, int segments)
    {
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null)
        {
            mesh = new Mesh();
            AssetDatabase.CreateAsset(mesh, path);
        }
        mesh.Clear();
        var verts = new Vector3[(segments + 1) * 2];
        var uvs = new Vector2[verts.Length];
        var tris = new int[segments * 6];
        for (int i = 0; i <= segments; i++)
        {
            float a = i / (float)segments * Mathf.PI * 2f;
            var d = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
            verts[i * 2] = d;
            verts[i * 2 + 1] = d + Vector3.up * height;
            uvs[i * 2] = new Vector2(i / (float)segments, 0f);
            uvs[i * 2 + 1] = new Vector2(i / (float)segments, 1f);
        }
        for (int i = 0; i < segments; i++)
        {
            int a = i * 2, t = i * 6;
            tris[t] = a; tris[t + 1] = a + 1; tris[t + 2] = a + 2;
            tris[t + 3] = a + 1; tris[t + 4] = a + 3; tris[t + 5] = a + 2;
        }
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    // ---------------------------------------------------------------- UI panel

    private static GameObject BuildPanel(MainMenu menu)
    {
        var menuSo = new SerializedObject(menu);
        var explore = menuSo.FindProperty("explorePanel").objectReferenceValue as GameObject;
        Transform canvas = explore != null ? explore.transform.parent : null;
        if (canvas == null)
        {
            GameObject c = GameObject.Find("MainMenuCanvas");
            if (c != null) canvas = c.transform;
        }
        if (canvas == null)
        {
            Canvas any = menu.GetComponentInParent<Canvas>(true);
            if (any != null) canvas = any.transform;
        }
        if (canvas == null)
        {
            EditorUtility.DisplayDialog("Build Tablet", "No MainMenuCanvas found for the tablet panel.", "OK");
            return null;
        }

        Transform oldPanel = canvas.Find(PanelName);
        if (oldPanel != null) Undo.DestroyObjectImmediate(oldPanel.gameObject);

        Sprite rounded = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

        // full-screen dark backdrop (also stops clicks reaching anything behind)
        RectTransform panel = Rect(PanelName, canvas, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Undo.RegisterCreatedObjectUndo(panel.gameObject, "Create Tablet Panel");
        panel.gameObject.AddComponent<Image>().color = Backdrop;
        var tabletMenu = panel.gameObject.AddComponent<TabletMenu>();

        // the tablet: dark bezel + white screen
        RectTransform frame = Rect("Tablet", panel, new Vector2(0.18f, 0.1f), new Vector2(0.82f, 0.9f), Vector2.zero, Vector2.zero);
        Img(frame, Bezel, rounded, 0.25f);
        RectTransform screen = Rect("Screen", frame, Vector2.zero, Vector2.one, new Vector2(28f, 28f), new Vector2(-28f, -28f));
        Img(screen, ScreenWhite, rounded, 0.5f);

        // Home: three app buttons + Close
        RectTransform home = Rect("Home", screen, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Title(home, "TABLET");
        RectTransform row = Rect("Buttons", home, new Vector2(0.08f, 0.3f), new Vector2(0.92f, 0.7f), Vector2.zero, Vector2.zero);
        var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 40f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = true;
        MakeButton("Setting Button", row, "Setting", tabletMenu.ShowSetting, rounded, 40f);
        MakeButton("Tutorial Button", row, "Tutorial", tabletMenu.ShowTutorial, rounded, 40f);
        MakeButton("Recipe Button", row, "Recipe", tabletMenu.ShowRecipe, rounded, 40f);

        RectTransform close = MakeButton("Close Button", home, "Close", tabletMenu.Close, rounded, 32f);
        close.anchorMin = close.anchorMax = new Vector2(0.5f, 0f);
        close.pivot = new Vector2(0.5f, 0f);
        close.anchoredPosition = new Vector2(0f, 30f);
        close.sizeDelta = new Vector2(220f, 64f);

        // empty pages, each with Return
        GameObject setting = Page(screen, "Setting", "SETTING", tabletMenu, rounded);
        GameObject tutorial = Page(screen, "Tutorial", "TUTORIAL", tabletMenu, rounded);
        GameObject recipe = Page(screen, "Recipe", "RECIPE", tabletMenu, rounded);
        GameObject clockIn = ClockInPage(screen, tabletMenu, rounded);

        var tso = new SerializedObject(tabletMenu);
        tso.FindProperty("menu").objectReferenceValue = menu;
        tso.FindProperty("homePage").objectReferenceValue = home.gameObject;
        tso.FindProperty("settingPage").objectReferenceValue = setting;
        tso.FindProperty("tutorialPage").objectReferenceValue = tutorial;
        tso.FindProperty("recipePage").objectReferenceValue = recipe;
        tso.ApplyModifiedPropertiesWithoutUndo();

        menuSo.Update();
        menuSo.FindProperty("tabletPanel").objectReferenceValue = panel.gameObject;
        menuSo.ApplyModifiedProperties();

        setting.SetActive(false);
        tutorial.SetActive(false);
        recipe.SetActive(false);
        clockIn.SetActive(false);
        panel.gameObject.SetActive(false);   // MainMenu shows it
        return panel.gameObject;
    }

    // ---------------------------------------------------------------- door clock-in

    [MenuItem("Tools/Main Menu/Setup Door Clock-In")]
    private static void SetupDoorClockIn()
    {
        const string title = "Setup Door Clock-In";
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog(title, "Stop Play mode first.", "OK");
            return;
        }
        if (EditorSceneManager.GetActiveScene().name != "MainMenu")
        {
            EditorUtility.DisplayDialog(title, "Open the MainMenu scene first.", "OK");
            return;
        }

        MainMenu menu = Object.FindAnyObjectByType<MainMenu>(FindObjectsInactive.Include);
        GameObject panel = menu != null ? new SerializedObject(menu).FindProperty("tabletPanel").objectReferenceValue as GameObject : null;
        TabletMenu tabletMenu = panel != null ? panel.GetComponent<TabletMenu>() : null;
        Transform screen = panel != null ? panel.transform.Find("Tablet/Screen") : null;
        if (menu == null || tabletMenu == null || screen == null)
        {
            EditorUtility.DisplayDialog(title, "No tablet panel found (MainMenu > Tablet Panel with Tablet/Screen inside). Run Tools > Main Menu > Build Tablet first.", "OK");
            return;
        }

        Undo.SetCurrentGroupName(title);
        int group = Undo.GetCurrentGroup();

        Transform old = screen.Find(ClockInName);
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        Sprite rounded = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        GameObject page = ClockInPage(screen, tabletMenu, rounded);
        Undo.RegisterCreatedObjectUndo(page, "Create Clock In Page");
        page.SetActive(false);

        GameObject door = SetupDoor(menu);
        MainMenuPlayerUISetup.Setup();      // PlayerUI HUD + controls tutorial in the menu

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Selection.activeGameObject = door != null ? door : page;
        Debug.Log("Door clock-in set up: \"" + ClockInName + "\" page on the tablet" +
                  (door != null ? ", MenuDoor on \"" + door.name + "\"" : " (no Door found: add MenuDoor to your door yourself)") +
                  ". Save the scene to keep it.", door != null ? door : page);
    }

    // MenuDoor on the door (the object that had ClickDebugLog, else the object named "Door"), with a collider for the look ray
    private static GameObject SetupDoor(MainMenu menu)
    {
        GameObject door = null;
        foreach (ClickDebugLog log in Object.FindObjectsByType<ClickDebugLog>(FindObjectsInactive.Include))
        {
            if (log.gameObject.scene != menu.gameObject.scene) continue;
            door = log.gameObject;
            Undo.DestroyObjectImmediate(log);
            break;
        }
        if (door == null) door = GameObject.Find(DoorName);
        if (door == null) return null;

        MenuDoor menuDoor = door.GetComponent<MenuDoor>();
        if (menuDoor == null) menuDoor = Undo.AddComponent<MenuDoor>(door);
        var so = new SerializedObject(menuDoor);
        so.FindProperty("menu").objectReferenceValue = menu;
        so.ApplyModifiedProperties();

        if (door.GetComponentInChildren<Collider>() == null)
        {
            BoxCollider box = Undo.AddComponent<BoxCollider>(door);
            Renderer r = door.GetComponentInChildren<Renderer>();
            if (r != null)
            {
                box.center = door.transform.InverseTransformPoint(r.bounds.center);
                Vector3 size = door.transform.InverseTransformVector(r.bounds.size);
                box.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
            }
        }
        return door;
    }

    // "CLOCK IN": New Game / Continue (with "Last played: ..." under it) + Return (closes the tablet)
    private static GameObject ClockInPage(Transform screen, TabletMenu tabletMenu, Sprite sprite)
    {
        RectTransform page = Rect(ClockInName, screen, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Title(page, "CLOCK IN");

        RectTransform sub = Rect("Subtitle", page, new Vector2(0f, 0.7f), new Vector2(1f, 0.8f), Vector2.zero, Vector2.zero);
        var subText = sub.gameObject.AddComponent<TextMeshProUGUI>();
        subText.text = "Start a new shift, or continue a saved one.";
        subText.fontSize = 28f;
        subText.alignment = TextAlignmentOptions.Center;
        subText.color = new Color(TextDark.r, TextDark.g, TextDark.b, 0.7f);
        subText.raycastTarget = false;

        RectTransform back = MakeButton("Return Button", page, "< Return", tabletMenu.Close, sprite, 30f);
        back.anchorMin = back.anchorMax = new Vector2(0f, 1f);
        back.pivot = new Vector2(0f, 1f);
        back.anchoredPosition = new Vector2(24f, -24f);
        back.sizeDelta = new Vector2(200f, 64f);

        RectTransform col = Rect("Buttons", page, new Vector2(0.2f, 0.18f), new Vector2(0.8f, 0.64f), Vector2.zero, Vector2.zero);
        var layout = col.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 36f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = true;
        MakeButton("New Game Button", col, "New Game", tabletMenu.ClockInNewGame, sprite, 44f);
        RectTransform cont = MakeButton("Continue Button", col, "Continue", tabletMenu.ClockInContinue, sprite, 44f);

        // the detail line sits at the bottom of the Continue button, the label moves up a little
        RectTransform label = (RectTransform)cont.Find("Label");
        label.anchorMin = new Vector2(0f, 0.3f);
        RectTransform detailRt = Rect("Detail", cont, new Vector2(0f, 0.05f), new Vector2(1f, 0.38f), Vector2.zero, Vector2.zero);
        var detail = detailRt.gameObject.AddComponent<TextMeshProUGUI>();
        detail.text = "No saved shift yet";
        detail.fontSize = 22f;
        detail.alignment = TextAlignmentOptions.Center;
        detail.color = new Color(1f, 1f, 1f, 0.75f);
        detail.raycastTarget = false;

        Button contButton = cont.GetComponent<Button>();
        ColorBlock colors = contButton.colors;
        colors.disabledColor = new Color(0.55f, 0.55f, 0.58f, 1f);
        contButton.colors = colors;

        var tso = new SerializedObject(tabletMenu);
        tso.FindProperty("clockInPage").objectReferenceValue = page.gameObject;
        tso.FindProperty("continueButton").objectReferenceValue = contButton;
        tso.FindProperty("continueDetail").objectReferenceValue = detail;
        tso.ApplyModifiedProperties();
        return page.gameObject;
    }

    private static GameObject Page(Transform screen, string name, string title, TabletMenu tabletMenu, Sprite sprite)
    {
        RectTransform page = Rect(name, screen, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Title(page, title);

        RectTransform back = MakeButton("Return Button", page, "< Return", tabletMenu.ShowHome, sprite, 30f);
        back.anchorMin = back.anchorMax = new Vector2(0f, 1f);
        back.pivot = new Vector2(0f, 1f);
        back.anchoredPosition = new Vector2(24f, -24f);
        back.sizeDelta = new Vector2(200f, 64f);

        // empty for now: put this page's UI in here
        Rect("Content", page, new Vector2(0.05f, 0.06f), new Vector2(0.95f, 0.8f), Vector2.zero, Vector2.zero);
        return page.gameObject;
    }

    private static void Title(Transform parent, string text)
    {
        RectTransform rt = Rect("Title", parent, new Vector2(0f, 0.8f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
        var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = 56f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = TextDark;
        tmp.raycastTarget = false;
    }

    private static RectTransform MakeButton(string name, Transform parent, string label, UnityAction onClick, Sprite sprite, float fontSize)
    {
        RectTransform rt = Rect(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Image img = Img(rt, Color.white, sprite, 0.5f);
        var button = rt.gameObject.AddComponent<Button>();
        button.targetGraphic = img;
        ColorBlock colors = button.colors;
        colors.normalColor = ButtonNormal;
        colors.highlightedColor = ButtonHover;
        colors.pressedColor = new Color(ButtonHover.r * 0.8f, ButtonHover.g * 0.8f, ButtonHover.b * 0.8f, 1f);
        colors.selectedColor = ButtonNormal;          // do not stay yellow after a click
        colors.colorMultiplier = 1f;
        button.colors = colors;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        UnityEventTools.AddPersistentListener(button.onClick, onClick);
        rt.gameObject.AddComponent<ButtonSfx>();

        RectTransform textRt = Rect("Label", rt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var tmp = textRt.gameObject.AddComponent<TextMeshProUGUI>();
        tmp.text = label;
        tmp.fontSize = fontSize;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.white;
        tmp.raycastTarget = false;
        return rt;
    }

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

    private static Image Img(RectTransform rt, Color color, Sprite sprite, float cornerScale)
    {
        var img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        if (sprite != null)
        {
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = cornerScale;    // smaller = rounder corners
        }
        return img;
    }
}
