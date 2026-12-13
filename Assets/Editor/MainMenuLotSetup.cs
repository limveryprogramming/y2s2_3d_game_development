using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

// summary
// Tools > Main Menu > Setup Lot Interactions   (run with the Tutorial scene = the 3D parking lot open, then save)
//
// The lot works like any game room and only teaches the basics:
//   - Player: the plain shared prefab (Assets/Prefeb/basic setup on each scene/Player.prefab). Components and
//     changes added to it in this scene (MenuInteractor, LotTutorialGuide...) are reverted; only its position stays.
//   - PlayerUI: crosshair, HintText, HoldRing as in every room (hidden during the car intro).
//     Its top-right ControlsTutorial panel is off in this scene.
//   - Door: a normal SceneDoor -> look at it and HOLD left click (Player/Interact), the HoldRing fills, MainMenu loads.
//   - "Lot Tutorial Guide" object (LotTutorialGuide): HintText says "Use W A S D to walk",
//     then "Go to the door and hold Left Click to enter".
// Clean-up of the old lot features: tablet pick-up + TabletPanel, car "quit", PLAY sign "hold to play",
// the old 3D menu word, MenuStation and the missing scripts they left behind.
// The PlaySign model stays as decoration, as a casino-style neon sign (NeonSign):
//   letters = hot-pink neon tubes (HDR emission, glows with the Global Volume's Bloom),
//   back board = dark lacquer, frame = gold, warm marquee bulbs around the board (chase pattern),
//   and a pink point light in front of it.
// Safe to run again.
public static class MainMenuLotSetup
{
    private const string Folder = "Assets/Materials/MainMenu3D/Neon";
    private const string SignName = "PlaySign";
    private const string CarName = "Car";
    private const string BulbsName = "Marquee Bulbs";
    private const string LightName = "Neon Glow Light";
    private const string DoorName = "Door";
    private const string GuideName = "Lot Tutorial Guide";
    private const string PlayerPrefabPath = "Assets/Prefeb/basic setup on each scene/Player.prefab";

    private static readonly Color NeonPink = new Color(1f, 0.12f, 0.45f);
    private const float NeonIntensity = 6f;
    private static readonly Color BulbWarm = new Color(1f, 0.85f, 0.55f);

    [MenuItem("Tools/Main Menu/Setup Lot Interactions")]
    private static void Run()
    {
        const string title = "Setup Lot Interactions";
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog(title, "Stop Play mode first.", "OK");
            return;
        }
        if (EditorSceneManager.GetActiveScene().name != MainMenuPlayerUISetup.LotScene)
        {
            EditorUtility.DisplayDialog(title, "Open the Tutorial scene (the 3D lot) first.", "OK");
            return;
        }

        Undo.SetCurrentGroupName(title);
        int group = Undo.GetCurrentGroup();

        var report = new List<string>();
        CleanUp(report);
        SetupPlayer(report);
        SetupHud(report);
        SetupDoor(report);
        SetupGuide(report);
        SetupSign(report);

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("Lot interactions set up:\n- " + string.Join("\n- ", report) + "\nSave the scene to keep it.");
    }

    // ---------------------------------------------------------------- clean-up of the old lot features

    private static void CleanUp(List<string> report)
    {
        // the tablet (pick-up by the car + its panel) and the old 3D menu word
        foreach (string n in new[] { "Tablet Pickup", "TabletPanel", "Option NEW GAME" })
        {
            GameObject go = FindInScene(n);
            if (go == null) continue;
            Undo.DestroyObjectImmediate(go);
            report.Add("Deleted \"" + n + "\"");
        }

        // MenuCarQuit / MenuPlaySign / MenuDoor scripts were deleted: drop the missing components they left
        foreach (string rootName in new[] { CarName, SignName, DoorName })
        {
            GameObject root = FindInScene(rootName);
            if (root == null) continue;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                int missing = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
                if (missing == 0) continue;
                Undo.RegisterCompleteObjectUndo(t.gameObject, "Remove missing scripts");
                GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
                report.Add("Removed " + missing + " missing script(s) from \"" + t.name + "\"");
            }

            // the trigger box that was only there for "hold to quit" / "hold to play"
            BoxCollider trigger = root.GetComponent<BoxCollider>();
            if (rootName != DoorName && trigger != null && trigger.isTrigger)
            {
                Undo.DestroyObjectImmediate(trigger);
                report.Add("Removed the interaction trigger on \"" + rootName + "\"");
            }
        }

        // MenuStation only faded the 3D menu words in and out: there are none left
        foreach (MenuStation station in Object.FindObjectsByType<MenuStation>(FindObjectsInactive.Include))
        {
            if (station.gameObject.scene != EditorSceneManager.GetActiveScene()) continue;
            report.Add("Removed MenuStation from \"" + station.name + "\"");
            Undo.DestroyObjectImmediate(station);
        }
    }

    // ---------------------------------------------------------------- player = plain prefab

    private static void SetupPlayer(List<string> report)
    {
        PlayerController pc = null;
        foreach (PlayerController p in Object.FindObjectsByType<PlayerController>(FindObjectsInactive.Include))
            if (p.gameObject.scene == EditorSceneManager.GetActiveScene()) { pc = p; break; }
        if (pc == null)
        {
            report.Add("WARNING: no Player in the scene. Drag " + PlayerPrefabPath + " in and run this again.");
            return;
        }

        GameObject root = PrefabUtility.GetOutermostPrefabInstanceRoot(pc.gameObject);
        if (root == null)
        {
            report.Add("WARNING: \"" + pc.name + "\" is not a prefab instance. Replace it with " + PlayerPrefabPath);
            return;
        }
        string source = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(root);
        if (source != PlayerPrefabPath) report.Add("WARNING: the player comes from " + source + ", not " + PlayerPrefabPath);

        // missing scripts first (they cannot be reverted like normal components)
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) == 0) continue;
            Undo.RegisterCompleteObjectUndo(t.gameObject, "Remove missing scripts");
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
        }

        int count = 0;
        foreach (var added in PrefabUtility.GetAddedComponents(root))
        {
            report.Add("Player: removed added " + added.instanceComponent.GetType().Name);
            added.Revert(InteractionMode.UserAction);
            count++;
        }
        foreach (var removed in PrefabUtility.GetRemovedComponents(root)) { removed.Revert(InteractionMode.UserAction); count++; }
        foreach (var addedGo in PrefabUtility.GetAddedGameObjects(root)) { addedGo.Revert(InteractionMode.UserAction); count++; }
        foreach (var o in PrefabUtility.GetObjectOverrides(root, false))
        {
            // keep where the player stands in the lot (root transform) and its name
            if (o.instanceObject == root || o.instanceObject == root.transform) continue;
            o.Revert(InteractionMode.UserAction);
            count++;
        }
        report.Add("Player \"" + root.name + "\" is the plain prefab again (" + count + " change(s) reverted, position kept)");
    }

    // ---------------------------------------------------------------- PlayerUI

    private static void SetupHud(List<string> report)
    {
        GameObject ui = FindRoot("PlayerUI");
        if (ui == null)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MainMenuPlayerUISetup.PrefabPath);
            ui = (GameObject)PrefabUtility.InstantiatePrefab(prefab, EditorSceneManager.GetActiveScene());
            Undo.RegisterCreatedObjectUndo(ui, "Add PlayerUI");
            report.Add("PlayerUI added");
        }

        // the old menu hid the HUD and switched it on while walking: now it is always on (except the intro)
        Canvas canvas = ui.GetComponent<Canvas>();
        if (canvas != null && !canvas.enabled)
        {
            Undo.RecordObject(canvas, "Show PlayerUI");
            canvas.enabled = true;
        }

        // no top-right controls panel in the lot (Awake still hides it, Start never shows it)
        foreach (ControlsTutorial t in ui.GetComponentsInChildren<ControlsTutorial>(true))
        {
            if (!t.enabled) continue;
            Undo.RecordObject(t, "Disable top-right tutorial");
            t.enabled = false;
        }

        // hide the crosshair / hints while the car intro plays
        MenuIntroCinematic intro = Object.FindAnyObjectByType<MenuIntroCinematic>(FindObjectsInactive.Include);
        if (intro != null)
        {
            var so = new SerializedObject(intro);
            so.FindProperty("menuInteractor").objectReferenceValue = null;
            SerializedProperty hide = so.FindProperty("hideDuringIntro");
            bool listed = false;
            for (int i = 0; i < hide.arraySize; i++)
                if (hide.GetArrayElementAtIndex(i).objectReferenceValue == ui) listed = true;
            if (!listed)
            {
                hide.arraySize++;
                hide.GetArrayElementAtIndex(hide.arraySize - 1).objectReferenceValue = ui;
            }
            so.ApplyModifiedProperties();
        }
        report.Add("PlayerUI on (hidden during the car intro), top-right controls panel off");
    }

    // ---------------------------------------------------------------- door = SceneDoor -> MainMenu

    private static void SetupDoor(List<string> report)
    {
        GameObject door = FindInScene(DoorName);
        if (door == null)
        {
            report.Add("WARNING: no object named \"" + DoorName + "\"");
            return;
        }

        SceneDoor sd = door.GetComponent<SceneDoor>();
        if (sd == null) sd = Undo.AddComponent<SceneDoor>(door);
        var so = new SerializedObject(sd);
        so.FindProperty("targetScene").stringValue = "MainMenu";
        so.FindProperty("lockMode").enumValueIndex = (int)SceneDoor.LockMode.Manual;
        so.FindProperty("startLocked").boolValue = false;
        so.FindProperty("inputActions").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<UnityEngine.InputSystem.InputActionAsset>(MainMenuPlayerUISetup.InputPath);
        so.FindProperty("holdToOpenSeconds").floatValue = 1f;
        so.FindProperty("openPrompt").stringValue = "Hold Left Click to enter";
        so.ApplyModifiedProperties();

        if (door.GetComponentInChildren<Collider>() == null) AddBoundsCollider(door, false);
        report.Add("Door \"" + door.name + "\": SceneDoor, hold left click -> MainMenu");
        MakeDoorFirstHit(door, report);
    }

    // SceneDoor only reacts when the player's look ray hits the door FIRST (solid colliders, triggers ignored).
    // In the lot the "Door Frame" box and the building's walls sit almost exactly on the door, so they can catch
    // the ray. Test it from the player's side and, if something else is in front, push the door's box collider
    // out towards the player (only the collider moves, the door looks the same).
    private static void MakeDoorFirstHit(GameObject door, List<string> report)
    {
        var box = door.GetComponent<BoxCollider>();
        if (box == null || box.isTrigger)
        {
            report.Add("WARNING: the door needs a solid BoxCollider on itself for SceneDoor");
            return;
        }

        Physics.SyncTransforms();
        Bounds b = box.bounds;
        int axis = b.size.x <= b.size.y && b.size.x <= b.size.z ? 0 : (b.size.y <= b.size.z ? 1 : 2);   // thin side
        Vector3 viewer = ViewerPosition(b.center - door.transform.forward * 3f);
        Vector3 normal = Vector3.zero;
        normal[axis] = Mathf.Sign(viewer[axis] - b.center[axis]);
        if (normal == Vector3.zero) normal[axis] = -1f;

        // a few rays at chest / head height across the door, from 2 m in front of it
        float worst = 0f;
        var blockers = new HashSet<string>();
        Vector3 face = b.center + normal * b.extents[axis];
        foreach (float h in new[] { -0.2f, 0f, 0.2f, 0.35f })
        {
            Vector3 target = face + Vector3.up * (b.size.y * h);
            Vector3 origin = target + normal * 2f;
            RaycastHit[] hits = Physics.RaycastAll(origin, -normal, 2.5f, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));
            foreach (RaycastHit hit in hits)
            {
                if (hit.transform.IsChildOf(door.transform)) break;          // the door is first: fine
                if (hit.collider.GetComponentInParent<PlayerController>() != null) continue;
                blockers.Add(hit.collider.name);
                float inFront = Vector3.Dot(hit.point - face, normal);       // how far the blocker sticks out
                worst = Mathf.Max(worst, inFront);
                break;
            }
        }

        if (blockers.Count == 0)
        {
            report.Add("Door look test: the door is the first thing the look ray hits");
            return;
        }

        // grow the collider towards the player so its face is just in front of the blocker
        float grow = worst + 0.05f;
        Vector3 localNormal = door.transform.InverseTransformDirection(normal);
        int localAxis = Mathf.Abs(localNormal.x) > 0.5f ? 0 : (Mathf.Abs(localNormal.y) > 0.5f ? 1 : 2);
        float localScale = Mathf.Abs(door.transform.lossyScale[localAxis]);
        float growLocal = grow / Mathf.Max(0.0001f, localScale);
        Undo.RecordObject(box, "Door look test");
        Vector3 size = box.size, center = box.center;
        size[localAxis] += growLocal;
        center[localAxis] += Mathf.Sign(localNormal[localAxis]) * growLocal * 0.5f;
        box.size = size;
        box.center = center;
        report.Add("Door look test: \"" + string.Join("\", \"", blockers) + "\" was in front of the door (" +
                   worst.ToString("0.000") + " m). The door's collider now sticks out " + grow.ToString("0.00") +
                   " m towards the player, so the door is hit first");
    }

    // ---------------------------------------------------------------- WASD / door hints

    private static void SetupGuide(List<string> report)
    {
        GameObject go = FindRoot(GuideName);
        if (go == null)
        {
            go = new GameObject(GuideName);
            Undo.RegisterCreatedObjectUndo(go, "Create Lot Tutorial Guide");
        }
        LotTutorialGuide guide = go.GetComponent<LotTutorialGuide>();
        if (guide == null) guide = Undo.AddComponent<LotTutorialGuide>(go);
        var so = new SerializedObject(guide);
        so.FindProperty("inputActions").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<UnityEngine.InputSystem.InputActionAsset>(MainMenuPlayerUISetup.InputPath);
        so.ApplyModifiedProperties();
        report.Add("\"" + GuideName + "\": WASD, then hold left click on the door (HintText)");
    }

    // ---------------------------------------------------------------- neon PLAY sign

    private static void SetupSign(List<string> report)
    {
        GameObject sign = FindRoot(SignName);
        if (sign == null)
        {
            report.Add("WARNING: no root object named \"" + SignName + "\" (drag Assets/3DModels/Sign/PlaySign.fbx into the scene)");
            return;
        }

        // old bulbs / light from a previous run
        foreach (string n in new[] { BulbsName, LightName })
        {
            Transform old = sign.transform.Find(n);
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        }

        MeshRenderer[] parts = sign.GetComponentsInChildren<MeshRenderer>(true);
        if (parts.Length == 0)
        {
            report.Add("WARNING: PlaySign has no MeshRenderer");
            return;
        }

        // letters = typeMesh1 in the fbx (the wide, flat "PLAY" mesh); fallback: the widest-looking part
        MeshRenderer letters = parts.FirstOrDefault(r => r.name.EndsWith("Mesh1"))
                               ?? parts.OrderByDescending(r => Aspect(r.bounds)).First();
        MeshRenderer[] boards = parts.Where(r => r != letters).OrderByDescending(r => Volume(r.bounds)).ToArray();

        EnsureFolder(Folder);
        Material lettersMat = Lit("NeonLetters", new Color(1f, 0.75f, 0.85f), NeonPink * NeonIntensity, 0f, 0.9f);
        Material boardMat = Lit("NeonBoard", new Color(0.07f, 0.05f, 0.06f), Color.black, 0.6f, 0.55f);
        Material frameMat = Lit("NeonFrameGold", new Color(0.85f, 0.62f, 0.25f), new Color(0.85f, 0.62f, 0.25f) * 0.25f, 1f, 0.75f);
        Material bulbOn = Lit("MarqueeBulbOn", BulbWarm, BulbWarm * 5f, 0f, 0.9f);
        Material bulbOff = Lit("MarqueeBulbOff", BulbWarm * 0.6f, BulbWarm * 0.25f, 0f, 0.9f);

        SetAll(letters, lettersMat);
        for (int i = 0; i < boards.Length; i++) SetAll(boards[i], i == 0 ? boardMat : frameMat);

        // the board the bulbs go around = the biggest part (else the letters)
        Bounds board = boards.Length > 0 ? boards[0].bounds : letters.bounds;
        Vector3 viewer = ViewerPosition(sign.transform.position);
        Renderer[] bulbs = BuildBulbs(sign.transform, board, viewer, bulbOn);
        Light glow = BuildGlowLight(sign.transform, board, viewer);

        NeonSign neon = sign.GetComponent<NeonSign>();
        if (neon == null) neon = Undo.AddComponent<NeonSign>(sign);
        var so = new SerializedObject(neon);
        SetArray(so.FindProperty("letters"), new Object[] { letters });
        so.FindProperty("letterGlow").colorValue = NeonPink * NeonIntensity;
        SetArray(so.FindProperty("bulbs"), bulbs);
        so.FindProperty("bulbOn").objectReferenceValue = bulbOn;
        so.FindProperty("bulbOff").objectReferenceValue = bulbOff;
        so.FindProperty("glowLight").objectReferenceValue = glow;
        so.ApplyModifiedProperties();

        report.Add("PlaySign: neon letters (" + letters.name + "), " + boards.Length + " board part(s), " + bulbs.Length +
                   " marquee bulbs, glow light (decoration only). Materials in " + Folder);
    }

    // bulbs around the face of the board that looks at the player
    private static Renderer[] BuildBulbs(Transform sign, Bounds board, Vector3 viewer, Material mat)
    {
        Vector3 size = board.size;
        int normalAxis = size.x <= size.y && size.x <= size.z ? 0 : (size.y <= size.z ? 1 : 2);
        int uAxis = normalAxis == 1 ? 0 : (normalAxis == 0 ? 2 : 0);
        int vAxis = normalAxis == 1 ? 2 : 1;

        Vector3 normal = Vector3.zero;
        normal[normalAxis] = Mathf.Sign(viewer[normalAxis] - board.center[normalAxis]);
        if (normal == Vector3.zero) normal[normalAxis] = 1f;
        Vector3 u = Vector3.zero; u[uAxis] = 1f;
        Vector3 v = Vector3.zero; v[vAxis] = 1f;

        float w = size[uAxis], h = size[vAxis];
        float bulb = Mathf.Min(w, h) * 0.045f;
        float inset = bulb * 1.2f;
        float hw = w * 0.5f - inset, hh = h * 0.5f - inset;
        Vector3 face = board.center + normal * (size[normalAxis] * 0.5f + bulb * 0.35f);

        var root = new GameObject(BulbsName);
        Undo.RegisterCreatedObjectUndo(root, "Create Marquee Bulbs");
        root.transform.SetParent(sign, true);

        // walk the rectangle: top, right, bottom, left
        Vector3[] corners = { face - u * hw + v * hh, face + u * hw + v * hh, face + u * hw - v * hh, face - u * hw - v * hh };
        float spacing = bulb * 2.4f;
        var list = new List<Renderer>();
        for (int side = 0; side < 4; side++)
        {
            Vector3 a = corners[side], b = corners[(side + 1) % 4];
            int count = Mathf.Max(1, Mathf.RoundToInt(Vector3.Distance(a, b) / spacing));
            for (int i = 0; i < count; i++)
            {
                GameObject s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.DestroyImmediate(s.GetComponent<Collider>());
                s.name = "Bulb " + list.Count;
                s.transform.SetParent(root.transform, true);
                s.transform.position = Vector3.Lerp(a, b, i / (float)count);
                s.transform.rotation = Quaternion.identity;
                SetWorldScale(s.transform, Vector3.one * bulb);
                var r = s.GetComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                list.Add(r);
            }
        }
        return list.ToArray();
    }

    private static Light BuildGlowLight(Transform sign, Bounds board, Vector3 viewer)
    {
        Vector3 size = board.size;
        float big = Mathf.Max(size.x, size.y, size.z);
        Vector3 toViewer = viewer - board.center;
        toViewer.y = 0f;
        Vector3 dir = toViewer.sqrMagnitude > 0.001f ? toViewer.normalized : Vector3.forward;

        var go = new GameObject(LightName);
        Undo.RegisterCreatedObjectUndo(go, "Create Neon Light");
        go.transform.SetParent(sign, true);
        go.transform.position = board.center + dir * (big * 0.35f);
        var light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = NeonPink;
        light.intensity = 4f;
        light.range = big * 1.8f;
        light.shadows = LightShadows.None;
        return light;
    }

    // ---------------------------------------------------------------- helpers

    private static Vector3 ViewerPosition(Vector3 fallbackFrom)
    {
        PlayerController p = Object.FindAnyObjectByType<PlayerController>(FindObjectsInactive.Include);
        if (p != null) return p.transform.position;
        Camera cam = Camera.main;
        return cam != null ? cam.transform.position : fallbackFrom + Vector3.back * 5f;
    }

    private static Material Lit(string name, Color baseColor, Color emission, float metallic, float smoothness)
    {
        string path = Folder + "/" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null && GraphicsSettings.currentRenderPipeline != null)
                shader = GraphicsSettings.currentRenderPipeline.defaultMaterial.shader;
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
        mat.color = baseColor;
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission);
        if (emission.maxColorComponent > 0f) mat.EnableKeyword("_EMISSION");
        else mat.DisableKeyword("_EMISSION");
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void SetAll(Renderer r, Material m)
    {
        Undo.RecordObject(r, "Neon material");
        var mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
        for (int i = 0; i < mats.Length; i++) mats[i] = m;
        r.sharedMaterials = mats;
    }

    private static void SetArray(SerializedProperty prop, Object[] values)
    {
        prop.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }

    private static void AddBoundsCollider(GameObject go, bool trigger)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return;
        Bounds b = rs[0].bounds;
        foreach (Renderer r in rs) b.Encapsulate(r.bounds);
        BoxCollider col = Undo.AddComponent<BoxCollider>(go);
        FitCollider(col, go.transform, b);
        col.isTrigger = trigger;
    }

    private static void FitCollider(BoxCollider col, Transform t, Bounds world)
    {
        col.center = t.InverseTransformPoint(world.center);
        Vector3 s = t.InverseTransformVector(world.size);
        col.size = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
    }

    private static void SetWorldScale(Transform t, Vector3 world)
    {
        Vector3 p = t.parent != null ? t.parent.lossyScale : Vector3.one;
        t.localScale = new Vector3(world.x / p.x, world.y / p.y, world.z / p.z);
    }

    private static float Volume(Bounds b) => b.size.x * b.size.y * b.size.z;

    private static float Aspect(Bounds b)
    {
        float[] s = { b.size.x, b.size.y, b.size.z };
        System.Array.Sort(s);
        return s[2] / Mathf.Max(0.0001f, s[1]);
    }

    private static GameObject FindRoot(string name)
    {
        foreach (GameObject r in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            if (r.name == name) return r;
        return null;
    }

    private static GameObject FindInScene(string name)
    {
        foreach (GameObject r in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            foreach (Transform t in r.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t.gameObject;
        return null;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }
}
