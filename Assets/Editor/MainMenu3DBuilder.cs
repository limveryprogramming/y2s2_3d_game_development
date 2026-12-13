using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;

// summary
// Editor tool: Tools > Main Menu > Build 3D Menu Room
// Run it with the MainMenu scene open. It turns the 2D main menu into a small 3D room
// (placeholder cubes, swap them for real models later):
//
//   - "MenuRoom3D": floor + 4 dark walls, open on top so a plain dark grey sky shows above them
//     (camera background colour, no stars), and a dim cold fill light.
//     Set OpenRoof = false to get the closed box with a ceiling back.
//     Tools > Main Menu > Apply Grey Sky (keep room) does only the sky part on an existing room
//     (lights, car, cabinet, door and lamp are not touched).
//   - Left of the player: "Car (placeholder)" - a long box standing in for the car.
//     Walk close and "SETTINGS" / "QUIT" appear on its side (same as the 2D Settings / Quit buttons).
//   - Right of the player: "Cabinet" - a tall box. Walk close and "NEW GAME" / "LOAD GAME" appear on it.
//   - Next to it: "Door" (placeholder box) with "CONTINUE" above it (only when a save exists),
//     and a shop-house lamp above the door shining down on the floor (Spot Light).
//   - "MenuPlayer3D": capsule + CharacterController + PlayerController, Main Camera on its head,
//     MenuInteractor (look at a word + left click).
//   - "ExplorePanel" on MainMenuCanvas: crosshair and prompt (no controls hint). It is set as
//     MainMenu.explorePanel. Esc does nothing in the menu.
//
// Safe to run again: it deletes what it built before and builds it again.
// Undo: Ctrl+Z right after running it, or just don't save the scene.
public static class MainMenu3DBuilder
{
    private const string SceneName = "Tutorial";   // the 3D parking lot menu (was MainMenu)
    private const string InputActionsPath = "Assets/Scripts/Player/PlayerInputActions.inputactions";
    private const string MaterialFolder = "Assets/Materials/MainMenu3D";

    private const string RoomName = "MenuRoom3D";
    private const string PlayerName = "MenuPlayer3D";
    private const string ExplorePanelName = "ExplorePanel";

    // room: x and z from -HalfSize to +HalfSize, floor at y = 0
    private const float HalfSize = 8f;
    private const float Height = 6f;
    private const float WallThickness = 0.5f;

    // grey sky above the room: the camera clears to this colour, no skybox material
    private static readonly bool OpenRoof = true;   // false = closed box with a ceiling like before
    private static readonly Color SkyColor = new Color(0.16f, 0.16f, 0.18f);

    // the cabinet and the door stand against the right wall (x = +HalfSize)
    private static readonly Vector3 CabinetSize = new Vector3(1f, 3.5f, 1.4f);
    private static readonly Vector3 CabinetPos = new Vector3(HalfSize - 0.5f, 1.75f, 0.5f);
    private const float DoorZ = 2.9f;

    [MenuItem("Tools/Main Menu/Build 3D Menu Room")]
    private static void Build()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("3D Menu Room", "Stop Play mode first.", "OK");
            return;
        }
        if (EditorSceneManager.GetActiveScene().name != SceneName)
        {
            EditorUtility.DisplayDialog("3D Menu Room", "Open the Tutorial scene (the 3D lot) first.", "OK");
            return;
        }

        MainMenu menu = Object.FindAnyObjectByType<MainMenu>(FindObjectsInactive.Include);
        if (menu == null)
        {
            EditorUtility.DisplayDialog("3D Menu Room", "No MainMenu component in this scene.", "OK");
            return;
        }

        var inputActions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
        if (inputActions == null)
        {
            EditorUtility.DisplayDialog("3D Menu Room", "Input actions not found at " + InputActionsPath, "OK");
            return;
        }

        Undo.SetCurrentGroupName("Build 3D Menu Room");
        int undoGroup = Undo.GetCurrentGroup();

        Camera cam = FindMainCamera();
        RemoveOldBuild(cam);

        var mats = new Materials();
        BuildRoom(mats, out MenuOption[] cabinetOptions, out MenuOption[] doorOptions);
        PlayerController player = BuildPlayer(cam, inputActions, out Camera playerCam);
        GameObject explorePanel = BuildExplorePanel(menu, out TMP_Text prompt);

        var interactor = Undo.AddComponent<MenuInteractor>(player.gameObject);
        SetRefs(interactor, ("menu", menu), ("player", player), ("cam", playerCam), ("promptText", prompt));

        SetRefs(menu, ("explorePanel", explorePanel));
        SetupLighting();

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Selection.activeGameObject = player.gameObject;

        Debug.Log("3D Menu Room built. Press Play: WASD to walk, mouse to look, left click on a word. Save the scene to keep it.");
    }

    // ---------- clean up a previous build ----------

    private static void RemoveOldBuild(Camera cam)
    {
        // keep the Main Camera: take it off the old player before deleting it
        if (cam != null && cam.transform.root.name == PlayerName)
            Undo.SetTransformParent(cam.transform, null, "Unparent camera");

        foreach (string name in new[] { RoomName, PlayerName })
        {
            GameObject old = GameObject.Find(name);
            if (old != null) Undo.DestroyObjectImmediate(old);
        }

        foreach (RectTransform rt in Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Include))
        {
            if (rt != null && rt.name == ExplorePanelName && rt.gameObject.scene.IsValid())
                Undo.DestroyObjectImmediate(rt.gameObject);
        }
    }

    // ---------- room ----------

    private static void BuildRoom(Materials mats, out MenuOption[] cabinetOptions, out MenuOption[] doorOptions)
    {
        var root = new GameObject(RoomName);
        Undo.RegisterCreatedObjectUndo(root, "Create menu room");

        // the big cube: floor, ceiling, 4 walls (cubes so they also have colliders)
        float full = HalfSize * 2f + WallThickness * 2f;
        float h = WallThickness * 0.5f;
        Box("Floor", root, new Vector3(0f, -h, 0f), new Vector3(full, WallThickness, full), mats.floor);
        // no ceiling: the room is open on top so the grey sky shows above the walls
        if (!OpenRoof)
            Box("Ceiling", root, new Vector3(0f, Height + h, 0f), new Vector3(full, WallThickness, full), mats.ceiling);
        Box("Wall Left", root, new Vector3(-HalfSize - h, Height / 2f, 0f), new Vector3(WallThickness, Height, full), mats.wall);
        Box("Wall Right", root, new Vector3(HalfSize + h, Height / 2f, 0f), new Vector3(WallThickness, Height, full), mats.wall);
        Box("Wall Front", root, new Vector3(0f, Height / 2f, HalfSize + h), new Vector3(full, Height, WallThickness), mats.wall);
        Box("Wall Back", root, new Vector3(0f, Height / 2f, -HalfSize - h), new Vector3(full, Height, WallThickness), mats.wall);

        // left of the player: the car (placeholder)
        Vector3 carPos = new Vector3(-4.5f, 0.75f, 0.5f);
        Vector3 carSize = new Vector3(2f, 1.5f, 4.4f);
        GameObject car = Box("Car (placeholder)", root, carPos, carSize, mats.car);

        // SETTINGS / QUIT side by side on the car's side that faces the middle of the room (+X)
        float carFaceX = carPos.x + carSize.x / 2f + 0.03f;
        AddStation(car, new[]
        {
            Word("SETTINGS", MenuOption.MenuAction.Setting, root, new Vector3(carFaceX, 1f, carPos.z + 1f), Vector3.left),
            Word("QUIT", MenuOption.MenuAction.Quit, root, new Vector3(carFaceX, 1f, carPos.z - 1f), Vector3.left),
        }, 4f);

        // right of the player: tall cabinet with NEW GAME / LOAD GAME
        GameObject cabinet = Box("Cabinet", root, CabinetPos, CabinetSize, mats.cabinet);
        float faceX = CabinetPos.x - CabinetSize.x / 2f - 0.03f;
        cabinetOptions = new[]
        {
            Word("NEW GAME", MenuOption.MenuAction.NewGame, root, new Vector3(faceX, 2.45f, CabinetPos.z)),
            Word("LOAD GAME", MenuOption.MenuAction.LoadGame, root, new Vector3(faceX, 1.85f, CabinetPos.z)),
        };
        AddStation(cabinet, cabinetOptions, 4f);

        // next to it: the shop-house door (placeholder) with CONTINUE above it
        Box("Door Frame", root, new Vector3(HalfSize - 0.03f, 1.4f, DoorZ), new Vector3(0.06f, 2.8f, 1.6f), mats.frame);
        GameObject door = Box("Door", root, new Vector3(HalfSize - 0.08f, 1.3f, DoorZ), new Vector3(0.12f, 2.6f, 1.4f), mats.door);
        Box("Door Handle", root, new Vector3(HalfSize - 0.17f, 1.2f, DoorZ - 0.5f), new Vector3(0.06f, 0.06f, 0.18f), mats.frame);
        doorOptions = new[]
        {
            Word("CONTINUE", MenuOption.MenuAction.Continue, root, new Vector3(HalfSize - 0.2f, 2.95f, DoorZ)),
        };
        AddStation(door, doorOptions, 4f);
        door.AddComponent<ClickDebugLog>();   // look at the door + click -> "click" in the Console

        // shop-house lamp above the door, shining down on the floor in front of it
        GameObject lamp = Box("Door Lamp", root, new Vector3(HalfSize - 0.3f, 3.55f, DoorZ), new Vector3(0.6f, 0.1f, 0.35f), mats.frame);
        GameObject bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        bulb.name = "Bulb";
        Object.DestroyImmediate(bulb.GetComponent<Collider>());
        bulb.transform.SetParent(root.transform, false);
        bulb.transform.position = new Vector3(HalfSize - 0.4f, 3.45f, DoorZ);
        bulb.transform.localScale = Vector3.one * 0.14f;
        bulb.GetComponent<MeshRenderer>().sharedMaterial = mats.bulb;
        bulb.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

        var spotGo = new GameObject("Door Lamp Light");
        spotGo.transform.SetParent(lamp.transform.parent, false);
        spotGo.transform.position = new Vector3(HalfSize - 0.45f, 3.35f, DoorZ);
        spotGo.transform.rotation = Quaternion.Euler(80f, -90f, 0f);   // down, tipped a little away from the wall
        var spot = spotGo.AddComponent<Light>();
        spot.type = LightType.Spot;
        spot.color = new Color(1f, 0.8f, 0.55f);
        spot.intensity = 18f;
        spot.range = 8f;
        spot.spotAngle = 85f;
        spot.innerSpotAngle = 40f;
        spot.shadows = LightShadows.Soft;

        // very dim cold light so the rest of the room (and the car) is just visible
        var fillGo = new GameObject("Room Fill Light");
        fillGo.transform.SetParent(root.transform, false);
        fillGo.transform.position = new Vector3(0f, Height - 0.5f, 0f);
        var fill = fillGo.AddComponent<Light>();
        fill.type = LightType.Point;
        fill.color = new Color(0.55f, 0.62f, 0.85f);
        fill.intensity = 3f;
        fill.range = 16f;
        fill.shadows = LightShadows.None;
    }

    private static GameObject Box(string name, GameObject parent, Vector3 position, Vector3 size, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent.transform, false);
        go.transform.position = position;
        go.transform.localScale = size;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    // a 3D word on the face of a box, facing -X (towards the middle of the room)
    // readFrom = the direction the player looks in to read it (default: towards the right wall)
    private static MenuOption Word(string text, MenuOption.MenuAction action, GameObject parent, Vector3 position,
        Vector3? readFrom = null)
    {
        var go = new GameObject("Option " + text);
        go.transform.SetParent(parent.transform, false);
        go.transform.position = position;
        go.transform.rotation = Quaternion.LookRotation(readFrom ?? Vector3.right);   // TMP is read looking along its +Z

        var tmp = go.AddComponent<TextMeshPro>();
        tmp.text = text;
        tmp.fontSize = 3f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.color = new Color(1f, 1f, 1f, 0f);
        tmp.rectTransform.sizeDelta = new Vector2(1.3f, 0.45f);

        var col = go.AddComponent<BoxCollider>();
        col.size = new Vector3(1.3f, 0.45f, 0.04f);
        col.isTrigger = true;   // only for the look ray, the player walks through it

        var option = go.AddComponent<MenuOption>();
        SetRefs(option, ("label", tmp), ("hitCollider", col));
        SetEnum(option, "action", (int)action);
        return option;
    }

    private static void AddStation(GameObject host, MenuOption[] options, float distance)
    {
        var station = host.AddComponent<MenuStation>();
        var so = new SerializedObject(station);
        SerializedProperty list = so.FindProperty("options");
        list.arraySize = options.Length;
        for (int i = 0; i < options.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = options[i];
        so.FindProperty("showDistance").floatValue = distance;
        so.ApplyModifiedProperties();
    }

    // ---------- player ----------

    private static PlayerController BuildPlayer(Camera existingCam, InputActionAsset inputActions, out Camera cam)
    {
        var root = new GameObject(PlayerName);
        Undo.RegisterCreatedObjectUndo(root, "Create menu player");
        root.transform.position = new Vector3(0f, 0.05f, -4f);   // middle of the room, facing +Z

        var cc = root.AddComponent<CharacterController>();
        cc.height = 2f;
        cc.radius = 0.4f;
        cc.center = new Vector3(0f, 1f, 0f);

        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "Capsule";
        Object.DestroyImmediate(body.GetComponent<Collider>());
        body.transform.SetParent(root.transform, false);
        body.transform.localPosition = new Vector3(0f, 1f, 0f);
        body.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

        var head = new GameObject("Head");
        head.transform.SetParent(root.transform, false);
        head.transform.localPosition = new Vector3(0f, 1.6f, 0f);

        cam = existingCam;
        if (cam == null)
        {
            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            Undo.RegisterCreatedObjectUndo(camGo, "Create camera");
            cam = camGo.GetComponent<Camera>();
        }
        Undo.RecordObject(cam, "Camera settings");
        Undo.SetTransformParent(cam.transform, head.transform, "Camera on player");
        cam.transform.localPosition = Vector3.zero;
        cam.transform.localRotation = Quaternion.identity;
        cam.nearClipPlane = 0.05f;
        ApplyGreySky(cam);

        var player = root.AddComponent<PlayerController>();
        SetRefs(player, ("inputActions", inputActions), ("cameraTarget", head.transform));
        return player;
    }

    private static Camera FindMainCamera()
    {
        foreach (Camera c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include))
            if (c.CompareTag("MainCamera")) return c;
        return null;
    }

    // ---------- UI ----------

    private static GameObject BuildExplorePanel(MainMenu menu, out TMP_Text prompt)
    {
        Canvas canvas = menu.GetComponentInParent<Canvas>(true);
        if (canvas == null)
        {
            GameObject canvasGo = GameObject.Find("MainMenuCanvas");
            if (canvasGo != null) canvas = canvasGo.GetComponent<Canvas>();
        }
        if (canvas == null) canvas = Object.FindAnyObjectByType<Canvas>(FindObjectsInactive.Include);

        // the full-screen 2D background would cover the 3D room
        Transform background = canvas.transform.Find("Background");
        if (background != null)
        {
            Undo.RecordObject(background.gameObject, "Hide background");
            background.gameObject.SetActive(false);
        }

        var panel = new GameObject(ExplorePanelName, typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(panel, "Create explore panel");
        var rt = (RectTransform)panel.transform;
        rt.SetParent(canvas.transform, false);
        rt.SetAsFirstSibling();
        Stretch(rt);

        // crosshair dot
        var dot = new GameObject("Crosshair", typeof(RectTransform), typeof(Image));
        var dotRt = (RectTransform)dot.transform;
        dotRt.SetParent(rt, false);
        dotRt.sizeDelta = new Vector2(6f, 6f);
        var dotImg = dot.GetComponent<Image>();
        dotImg.color = new Color(1f, 1f, 1f, 0.8f);
        dotImg.raycastTarget = false;

        prompt = Label("Prompt", rt, "", 30f, new Vector2(0.5f, 0.5f), new Vector2(0f, -60f), new Vector2(800f, 50f), TextAlignmentOptions.Center);
        prompt.color = new Color(1f, 0.85f, 0.45f);

        return panel;
    }

    private static TMP_Text Label(string name, RectTransform parent, string text, float size,
        Vector2 anchor, Vector2 pos, Vector2 box, TextAlignmentOptions align)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = box;
        var tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.alignment = align;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    // ---------- lighting ----------

    private static void SetupLighting()
    {
        // the room is a closed box: the sun would only light it through gaps, so turn it off
        foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude))
        {
            if (l.type != LightType.Directional) continue;
            Undo.RecordObject(l.gameObject, "Disable sun");
            l.gameObject.SetActive(false);
        }

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.05f, 0.05f, 0.06f);
        RenderSettings.reflectionIntensity = 0.2f;
    }

    // Tools > Main Menu > Apply Grey Sky (keep room)
    // Only changes the sky: removes the ceiling and makes the camera clear to a dark grey colour.
    // Lights, the car, cabinet, door, lamp and everything else in the room are left as they are.
    [MenuItem("Tools/Main Menu/Apply Grey Sky (keep room)")]
    private static void ApplyGreySkyMenu()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Grey Sky", "Stop Play mode first.", "OK");
            return;
        }
        if (EditorSceneManager.GetActiveScene().name != SceneName)
        {
            EditorUtility.DisplayDialog("Grey Sky", "Open the Tutorial scene (the 3D lot) first.", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Apply Grey Sky");
        int undoGroup = Undo.GetCurrentGroup();

        GameObject room = GameObject.Find(RoomName);
        Transform ceiling = room != null ? room.transform.Find("Ceiling") : null;
        if (ceiling != null && OpenRoof) Undo.DestroyObjectImmediate(ceiling.gameObject);

        Camera cam = FindMainCamera();
        if (cam != null) ApplyGreySky(cam);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("Grey sky applied. Save the scene to keep it.");
    }

    private static void ApplyGreySky(Camera cam)
    {
        Undo.RecordObject(cam, "Grey sky");
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = SkyColor;
    }

    // ---------- materials ----------

    private class Materials
    {
        public readonly Material floor = Mat("MenuFloor", new Color(0.22f, 0.22f, 0.22f));
        public readonly Material wall = Mat("MenuWall", new Color(0.17f, 0.17f, 0.19f));
        public readonly Material ceiling = Mat("MenuCeiling", new Color(0.1f, 0.1f, 0.1f));
        public readonly Material car = Mat("MenuCarPlaceholder", new Color(0.45f, 0.08f, 0.08f));
        public readonly Material cabinet = Mat("MenuCabinet", new Color(0.3f, 0.3f, 0.33f));
        public readonly Material door = Mat("MenuDoor", new Color(0.32f, 0.2f, 0.12f));
        public readonly Material frame = Mat("MenuMetal", new Color(0.08f, 0.08f, 0.08f));
        public readonly Material bulb = Mat("MenuBulb", new Color(1f, 0.85f, 0.6f), new Color(1f, 0.8f, 0.5f) * 4f);
    }

    private static Material Mat(string name, Color color, Color? emission = null)
    {
        EnsureFolder(MaterialFolder);
        string path = MaterialFolder + "/" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null && GraphicsSettings.currentRenderPipeline != null)
                shader = GraphicsSettings.currentRenderPipeline.defaultMaterial.shader;
            if (shader == null) shader = Shader.Find("Standard");
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }

        mat.color = color;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.15f);
        if (emission.HasValue && mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission.Value);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int slash = path.LastIndexOf('/');
        string parent = path.Substring(0, slash);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
    }

    // ---------- serialized field helpers ----------

    private static void SetRefs(Object target, params (string field, Object value)[] refs)
    {
        var so = new SerializedObject(target);
        foreach (var (field, value) in refs)
        {
            SerializedProperty p = so.FindProperty(field);
            if (p == null) { Debug.LogError(target.GetType().Name + " has no field '" + field + "'", target); continue; }
            p.objectReferenceValue = value;
        }
        so.ApplyModifiedProperties();
    }

    private static void SetEnum(Object target, string field, int index)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).enumValueIndex = index;
        so.ApplyModifiedProperties();
    }
}
