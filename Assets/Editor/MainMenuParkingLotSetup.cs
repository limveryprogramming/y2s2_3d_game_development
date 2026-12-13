using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// summary
// Editor tool for the MainMenu scene (run it with MainMenu open, then save the scene):
//
//   Tools > Main Menu > Use Shared Player Prefab
//     Replaces "MenuPlayer3D" (the capsule built by MainMenu3DBuilder) with the same
//     Prefeb/basic setup on each scene/Player.prefab used in every other scene.
//     - Scale 1 (the menu room is built for a 2 m tall player; the game scenes use 2-3).
//     - MenuInteractor is added to it (same menu / prompt / reach as before).
//     - PlayerCameraPointerScript and HeldFoodCarrier are switched OFF on this copy only:
//       there is no food in the menu, and carried food must not spawn here.
//     - Its Main Camera gets the menu's dark grey sky.
//
//   Tools > Main Menu > Build Parking Lot
//     Puts "parking lot.fbx" under the menu room as the ground, with Pine trees around it and
//     Bush2 bushes on the planters and the lamp base. Materials are made from the textures
//     in 3DModels/parking lot. The room's Floor and Left / Front / Back walls are switched off
//     (not deleted); Wall Right stays as the shop front with the cabinet and the door.
//     Invisible walls on the lot edges keep the player in.
//
//   Tools > Main Menu > Shared Player + Parking Lot   (both of the above)
//
//   Tools > Main Menu > Bushes On pCubes
//     Bush2 bushes on the selected pCube objects, or (nothing selected) on every planter / kerb
//     pCube of the lot, under "pCube Bushes". Keeps clear of the menu words and of existing bushes.
//
// Safe to run again: it removes what it built before. Ctrl+Z undoes it.
public static class MainMenuParkingLotSetup
{
    private const string SceneName = "Tutorial";   // the 3D parking lot menu (was MainMenu)
    private const string PlayerPrefabPath = "Assets/Prefeb/basic setup on each scene/Player.prefab";
    private const string OldPlayerName = "MenuPlayer3D";
    private const string RoomName = "MenuRoom3D";
    private const string LotRootName = "ParkingLot3D";

    private const string ModelFolder = "Assets/3DModels/parking lot";
    private const string LotModelPath = ModelFolder + "/parking lot.fbx";
    private const string PineModelPath = ModelFolder + "/Pine.fbx";
    private const string BushModelPath = ModelFolder + "/source/Bush2.fbx";
    private const string MaterialFolder = "Assets/Materials/MainMenu3D/ParkingLot";

    // ---- player ----
    private const float MenuPlayerScale = 1f;
    private static readonly Color SkyColor = new Color(0.16f, 0.16f, 0.18f);   // same as MainMenu3DBuilder

    // ---- parking lot (tweak and run again) ----
    private const float LotWidth = 26f;          // metres across X (the model is in cm and has no real-world size)
    private const float ShopWallX = 8f;          // the room's Wall Right (cabinet + door) = the lot's +X edge
    private const float LotCenterZ = 0f;
    private const float PineMinHeight = 7f, PineMaxHeight = 10f;
    private const float PineSpacing = 4.5f;
    private const float PineDistanceOutside = 3f; // how far outside the lot edge the tree line stands
    private const float BushHeight = 1.1f;
    private const int Seed = 2254;

    // ---------------------------------------------------------------- menu items

    [MenuItem("Tools/Main Menu/Use Shared Player Prefab")]
    private static void SwapPlayerMenu()
    {
        if (!CheckScene("Shared Player")) return;
        Run("Use Shared Player Prefab", () => SwapPlayer());
    }

    [MenuItem("Tools/Main Menu/Build Parking Lot")]
    private static void BuildParkingLotMenu()
    {
        if (!CheckScene("Parking Lot")) return;
        Run("Build Parking Lot", () => BuildParkingLot());
    }

    [MenuItem("Tools/Main Menu/Shared Player + Parking Lot")]
    private static void BothMenu()
    {
        if (!CheckScene("Main Menu")) return;
        Run("Shared Player + Parking Lot", () => { if (BuildParkingLot()) SwapPlayer(); });
    }

    // Bush2 on the pCube parts of the parking lot.
    // - pCube objects selected in the Hierarchy: bushes go on those (added to what is there).
    // - nothing selected: every planter / kerb pCube of "Parking Lot" (not the asphalt, paint or metal parts),
    //   rebuilt each time under "pCube Bushes".
    // Spots near the menu words (cabinet, door, car) and next to an existing Bush are skipped.
    [MenuItem("Tools/Main Menu/Bushes On pCubes")]
    private static void BushesOnPCubesMenu()
    {
        if (!CheckScene("Bushes On pCubes")) return;
        Run("Bushes On pCubes", () => BushesOnPCubes());
    }

    private const string PCubeBushRootName = "pCube Bushes";
    private const float BushClearOfMenu = 2.2f;     // metres kept free around each MenuStation / MenuOption
    private const float BushMinGap = 0.8f;          // metres between two bushes

    private static bool BushesOnPCubes()
    {
        var bushModel = AssetDatabase.LoadAssetAtPath<GameObject>(BushModelPath);
        if (bushModel == null)
        {
            EditorUtility.DisplayDialog("Bushes On pCubes", "Missing " + BushModelPath, "OK");
            return false;
        }

        var mats = new LotMaterials();

        // targets: the selected pCubes, or every planter / kerb pCube in the lot
        var targets = new List<Renderer>();
        foreach (GameObject sel in Selection.gameObjects)
            foreach (Renderer r in sel.GetComponentsInChildren<Renderer>(true))
                if (r.name.StartsWith("pCube") && !targets.Contains(r)) targets.Add(r);

        bool fromSelection = targets.Count > 0;
        if (!fromSelection)
        {
            GameObject lot = GameObject.Find(LotRootName);
            Transform lotModel = lot != null ? lot.transform.Find("Parking Lot") : null;
            if (lotModel == null)
            {
                EditorUtility.DisplayDialog("Bushes On pCubes",
                    "No pCube selected and no " + LotRootName + "/Parking Lot in the scene.", "OK");
                return false;
            }
            foreach (Renderer r in lotModel.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.name.StartsWith("pCube")) continue;
                Material m = mats.For(r.name);
                if (m == mats.planter || m == mats.concrete) targets.Add(r);
            }
        }

        // the root that holds what this tool placed (cleared when rebuilding everything)
        GameObject root = GameObject.Find(PCubeBushRootName);
        if (root != null && !fromSelection)
        {
            Undo.DestroyObjectImmediate(root);
            root = null;
        }
        if (root == null)
        {
            root = new GameObject(PCubeBushRootName);
            Undo.RegisterCreatedObjectUndo(root, "Create pCube bushes");
            GameObject lot = GameObject.Find(LotRootName);
            if (lot != null) root.transform.SetParent(lot.transform, false);
        }

        // keep the menu words readable and reachable
        var keepClear = new List<Vector3>();
        foreach (MenuStation s in Object.FindObjectsByType<MenuStation>(FindObjectsInactive.Exclude)) keepClear.Add(s.transform.position);
        foreach (MenuOption o in Object.FindObjectsByType<MenuOption>(FindObjectsInactive.Exclude)) keepClear.Add(o.transform.position);

        // bushes already in the scene (the planter ones and earlier runs)
        var taken = new List<Vector3>();
        foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
        {
            Transform t = r.transform;
            while (t != null && t.name != "Bush") t = t.parent;
            if (t != null) taken.Add(t.position);
        }

        var rng = new System.Random(Seed + 17);
        int placed = 0;
        foreach (Renderer target in targets)
        {
            Bounds pb = target.bounds;
            int count = Mathf.Clamp(Mathf.RoundToInt(pb.size.x * pb.size.z / 2.5f), 1, 6);
            float mx = Mathf.Min(0.4f, pb.size.x * 0.25f), mz = Mathf.Min(0.4f, pb.size.z * 0.25f);
            for (int i = 0; i < count; i++)
            {
                var p = new Vector3(Range(rng, pb.min.x + mx, pb.max.x - mx), pb.max.y,
                                    Range(rng, pb.min.z + mz, pb.max.z - mz));
                if (Near(p, keepClear, BushClearOfMenu) || Near(p, taken, BushMinGap)) continue;
                Place(bushModel, root, "Bush", p, BushHeight * Range(rng, 0.8f, 1.2f), rng, mats);
                taken.Add(p);
                placed++;
            }
        }

        Selection.activeGameObject = root;
        Debug.Log("Bushes On pCubes: " + placed + " bushes on " + targets.Count + " pCube(s)" +
                  (fromSelection ? " (selection)." : ".") + " Save the scene to keep them.");
        return true;
    }

    // horizontal distance only
    private static bool Near(Vector3 p, List<Vector3> points, float radius)
    {
        foreach (Vector3 q in points)
        {
            float dx = p.x - q.x, dz = p.z - q.z;
            if (dx * dx + dz * dz < radius * radius) return true;
        }
        return false;
    }

    private static bool CheckScene(string title)
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog(title, "Stop Play mode first.", "OK");
            return false;
        }
        if (EditorSceneManager.GetActiveScene().name != SceneName)
        {
            EditorUtility.DisplayDialog(title, "Open the Tutorial scene (the 3D lot) first.", "OK");
            return false;
        }
        return true;
    }

    private static void Run(string undoName, System.Action action)
    {
        Undo.SetCurrentGroupName(undoName);
        int group = Undo.GetCurrentGroup();
        action();
        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    // ---------------------------------------------------------------- player

    private static bool SwapPlayer()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        if (prefab == null)
        {
            EditorUtility.DisplayDialog("Shared Player", "Player prefab not found at " + PlayerPrefabPath, "OK");
            return false;
        }

        // the old menu player, or a shared Player this tool placed before
        GameObject old = GameObject.Find(OldPlayerName);
        GameObject existing = FindPlayerInstance(prefab);

        MenuInteractor oldInteractor = null;
        if (old != null) oldInteractor = old.GetComponent<MenuInteractor>();
        if (oldInteractor == null && existing != null) oldInteractor = existing.GetComponent<MenuInteractor>();

        MainMenu menu = null;
        TMP_Text prompt = null;
        float reach = 4f;
        if (oldInteractor != null)
        {
            var so = new SerializedObject(oldInteractor);
            menu = so.FindProperty("menu").objectReferenceValue as MainMenu;
            prompt = so.FindProperty("promptText").objectReferenceValue as TMP_Text;
            reach = so.FindProperty("reach").floatValue;
        }
        if (menu == null) menu = Object.FindAnyObjectByType<MainMenu>(FindObjectsInactive.Include);
        if (prompt == null) prompt = FindPrompt();

        // feet position and facing of the player being replaced
        Vector3 feet = new Vector3(0f, 0.05f, -4f);
        Quaternion facing = Quaternion.identity;
        if (old != null) { feet = old.transform.position; facing = old.transform.rotation; }
        else if (existing != null)
        {
            var cc0 = existing.GetComponent<CharacterController>();
            float half = cc0 != null ? cc0.height * 0.5f * existing.transform.lossyScale.y : 1f;
            feet = existing.transform.position - Vector3.up * (half + 0.05f);
            facing = existing.transform.rotation;
        }

        if (old != null) Undo.DestroyObjectImmediate(old);       // also removes its old Main Camera
        if (existing != null) Undo.DestroyObjectImmediate(existing);

        var player = (GameObject)PrefabUtility.InstantiatePrefab(prefab, EditorSceneManager.GetActiveScene());
        Undo.RegisterCreatedObjectUndo(player, "Create shared player");
        player.name = "Player";
        player.transform.localScale = Vector3.one * MenuPlayerScale;

        // the prefab's CharacterController is centred on the transform, so lift it by half its height
        var cc = player.GetComponent<CharacterController>();
        float halfHeight = cc != null ? (cc.height * 0.5f - cc.center.y) * MenuPlayerScale : MenuPlayerScale;
        player.transform.SetPositionAndRotation(feet + Vector3.up * (halfHeight + 0.05f), facing);

        // nothing to pick up in the menu, and carried food must not spawn here
        foreach (var pointer in player.GetComponents<PlayerCameraPointerScript>()) pointer.enabled = false;
        foreach (var carrier in player.GetComponents<HeldFoodCarrier>()) carrier.enabled = false;

        Camera cam = player.GetComponentInChildren<Camera>(true);
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = SkyColor;
            cam.nearClipPlane = 0.05f;
        }

        var controller = player.GetComponent<PlayerController>();
        var interactor = Undo.AddComponent<MenuInteractor>(player);
        var iso = new SerializedObject(interactor);
        iso.FindProperty("menu").objectReferenceValue = menu;
        iso.FindProperty("player").objectReferenceValue = controller;
        iso.FindProperty("cam").objectReferenceValue = cam;
        iso.FindProperty("promptText").objectReferenceValue = prompt;
        iso.FindProperty("reach").floatValue = reach;
        iso.ApplyModifiedProperties();

        // only one camera may be the main camera, or MenuStation (Camera.main) picks the wrong one
        foreach (Camera c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include))
            if (c != cam && c.CompareTag("MainCamera"))
                Debug.LogWarning("Another camera is tagged MainCamera: " + c.name + ". Remove it or untag it.", c);

        Selection.activeGameObject = player;
        Debug.Log("MainMenu now uses the shared Player prefab (scale " + MenuPlayerScale + "). Save the scene to keep it.");
        return true;
    }

    private static GameObject FindPlayerInstance(GameObject prefab)
    {
        foreach (GameObject root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            if (PrefabUtility.GetCorrespondingObjectFromSource(root) == prefab) return root;
        return null;
    }

    private static TMP_Text FindPrompt()
    {
        foreach (TMP_Text t in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include))
            if (t.name == "Prompt" && t.transform.parent != null && t.transform.parent.name == "ExplorePanel") return t;
        return null;
    }

    // ---------------------------------------------------------------- parking lot

    private static bool BuildParkingLot()
    {
        var lotModel = AssetDatabase.LoadAssetAtPath<GameObject>(LotModelPath);
        var pineModel = AssetDatabase.LoadAssetAtPath<GameObject>(PineModelPath);
        var bushModel = AssetDatabase.LoadAssetAtPath<GameObject>(BushModelPath);
        if (lotModel == null || pineModel == null || bushModel == null)
        {
            EditorUtility.DisplayDialog("Parking Lot", "Missing model in " + ModelFolder +
                " (parking lot.fbx, Pine.fbx, source/Bush2.fbx).", "OK");
            return false;
        }

        GameObject oldRoot = GameObject.Find(LotRootName);
        if (oldRoot != null) Undo.DestroyObjectImmediate(oldRoot);

        var mats = new LotMaterials();
        var root = new GameObject(LotRootName);
        Undo.RegisterCreatedObjectUndo(root, "Create parking lot");

        // ---- the lot ----
        var lot = (GameObject)PrefabUtility.InstantiatePrefab(lotModel);
        lot.name = "Parking Lot";
        lot.transform.SetParent(root.transform, false);

        Renderer slab = FindRenderer(lot, "pCube1");
        Bounds b = slab != null ? slab.bounds : AllBounds(lot);
        float scale = LotWidth / Mathf.Max(0.001f, b.size.x);
        lot.transform.localScale = lot.transform.localScale * scale;

        // after scaling: slab top at y = 0, its +X edge on the shop wall, centred on LotCenterZ
        b = slab != null ? slab.bounds : AllBounds(lot);
        lot.transform.position += new Vector3(ShopWallX + 0.25f - b.max.x, -b.max.y, LotCenterZ - b.center.z);
        b = slab != null ? slab.bounds : AllBounds(lot);

        foreach (MeshRenderer r in lot.GetComponentsInChildren<MeshRenderer>(true))
        {
            r.sharedMaterial = mats.For(r.name);
            r.gameObject.isStatic = true;
            if (r.GetComponent<Collider>() == null) r.gameObject.AddComponent<MeshCollider>();
        }

        // ---- ground outside the lot (just under the slab top, so it never flickers with it) ----
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.name = "Ground";
        ground.transform.SetParent(root.transform, false);
        ground.transform.position = new Vector3(b.center.x, -0.06f - 0.05f, b.center.z);
        ground.transform.localScale = new Vector3(b.size.x + 60f, 0.1f, b.size.z + 60f);
        ground.GetComponent<MeshRenderer>().sharedMaterial = mats.grass;
        ground.isStatic = true;

        // ---- invisible walls on the lot edges ----
        var walls = new GameObject("Lot Bounds");
        walls.transform.SetParent(root.transform, false);
        const float wallH = 4f, wallT = 0.5f;
        AddWall(walls, "West", new Vector3(b.min.x - wallT / 2f, wallH / 2f, b.center.z), new Vector3(wallT, wallH, b.size.z + 1f));
        AddWall(walls, "East", new Vector3(b.max.x + wallT / 2f, wallH / 2f, b.center.z), new Vector3(wallT, wallH, b.size.z + 1f));
        AddWall(walls, "South", new Vector3(b.center.x, wallH / 2f, b.min.z - wallT / 2f), new Vector3(b.size.x + 1f, wallH, wallT));
        AddWall(walls, "North", new Vector3(b.center.x, wallH / 2f, b.max.z + wallT / 2f), new Vector3(b.size.x + 1f, wallH, wallT));

        var rng = new System.Random(Seed);

        // ---- pine trees around the lot (not behind the shop wall, not in the entrance under the bar) ----
        var trees = new GameObject("Pine Trees");
        trees.transform.SetParent(root.transform, false);
        Renderer bar = FindRenderer(lot, "pCube101");
        float d = PineDistanceOutside;
        var treeSpots = new List<Vector3>();
        for (float x = b.min.x - d; x <= b.max.x; x += PineSpacing)
        {
            treeSpots.Add(new Vector3(x, 0f, b.min.z - d));
            treeSpots.Add(new Vector3(x, 0f, b.max.z + d));
        }
        for (float z = b.min.z - d + PineSpacing; z < b.max.z + d; z += PineSpacing)
            treeSpots.Add(new Vector3(b.min.x - d, 0f, z));

        foreach (Vector3 spot in treeSpots)
        {
            if (bar != null && spot.z > b.center.z && spot.x > bar.bounds.min.x - 1.5f && spot.x < bar.bounds.max.x + 1.5f)
                continue;   // keep the entrance open
            Vector3 jitter = new Vector3(Range(rng, -1f, 1f), 0f, Range(rng, -1f, 1f));
            Place(pineModel, trees, "Pine", spot + jitter, Range(rng, PineMinHeight, PineMaxHeight), rng, mats);
        }

        // ---- bushes on the planters (lot corners, the corner block) and round the lamp base ----
        var bushes = new GameObject("Bushes");
        bushes.transform.SetParent(root.transform, false);
        foreach (string planter in new[] { "pCube85", "pCube86", "pCube87", "pCube88", "pCube100", "pCube89" })
        {
            Renderer r = FindRenderer(lot, planter);
            if (r == null) continue;
            Bounds pb = r.bounds;
            int count = Mathf.Clamp(Mathf.RoundToInt(pb.size.x * pb.size.z / 2.5f), 2, 6);
            for (int i = 0; i < count; i++)
            {
                Vector3 p = new Vector3(Range(rng, pb.min.x + 0.4f, pb.max.x - 0.4f), pb.max.y,
                                        Range(rng, pb.min.z + 0.4f, pb.max.z - 0.4f));
                // the lamp post stands in the middle of pCube89
                Renderer post = FindRenderer(lot, "pCube91");
                if (planter == "pCube89" && post != null && post.bounds.Contains(new Vector3(p.x, post.bounds.center.y, p.z)))
                    continue;
                Place(bushModel, bushes, "Bush", p, BushHeight * Range(rng, 0.8f, 1.2f), rng, mats);
            }
        }

        // ---- a lamp on top of the post (pCube91) ----
        Renderer lampPost = FindRenderer(lot, "pCube91");
        if (lampPost != null)
        {
            var lampGo = new GameObject("Lot Lamp");
            lampGo.transform.SetParent(root.transform, false);
            lampGo.transform.position = new Vector3(lampPost.bounds.center.x, lampPost.bounds.max.y + 0.3f, lampPost.bounds.center.z);
            lampGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var spot = lampGo.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.color = new Color(1f, 0.85f, 0.6f);
            spot.intensity = 40f;
            spot.range = 14f;
            spot.spotAngle = 120f;
            spot.innerSpotAngle = 60f;
            spot.shadows = LightShadows.Soft;
        }

        HideRoomShell();

        Selection.activeGameObject = root;
        Debug.Log("Parking lot built (" + b.size.x.ToString("0.0") + " x " + b.size.z.ToString("0.0") +
                  " m). Tweak LotWidth / ShopWallX in MainMenuParkingLotSetup.cs and run again if needed. Save the scene to keep it.");
        return true;
    }

    // the lot replaces the room's floor and the 3 plain walls; Wall Right stays as the shop front
    private static void HideRoomShell()
    {
        GameObject room = GameObject.Find(RoomName);
        if (room == null) return;
        foreach (string part in new[] { "Floor", "Wall Left", "Wall Front", "Wall Back", "Ceiling" })
        {
            Transform t = room.transform.Find(part);
            if (t == null) continue;
            Undo.RecordObject(t.gameObject, "Hide " + part);
            t.gameObject.SetActive(false);
        }
    }

    private static void Place(GameObject model, GameObject parent, string name, Vector3 footPos, float height,
        System.Random rng, LotMaterials mats)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
        go.name = name;
        go.transform.SetParent(parent.transform, false);
        go.transform.rotation = Quaternion.Euler(0f, Range(rng, 0f, 360f), 0f);

        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            Material[] slots = r.sharedMaterials;
            for (int i = 0; i < slots.Length; i++) slots[i] = mats.ForPlant(model.name, r.name);
            r.sharedMaterials = slots;
            r.gameObject.isStatic = true;
        }

        Bounds bb = AllBounds(go);
        float s = height / Mathf.Max(0.001f, bb.size.y);
        go.transform.localScale = go.transform.localScale * s;
        bb = AllBounds(go);
        go.transform.position += footPos - new Vector3(bb.center.x, bb.min.y, bb.center.z);

        // trunks block the player, leaves do not
        if (name == "Pine")
        {
            var col = go.AddComponent<CapsuleCollider>();
            col.radius = 0.35f / s;
            col.height = height / s;
            col.center = go.transform.InverseTransformPoint(footPos + Vector3.up * height * 0.5f);
        }
    }

    private static void AddWall(GameObject parent, string name, Vector3 pos, Vector3 size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        go.transform.position = pos;
        go.AddComponent<BoxCollider>().size = size;
    }

    private static Renderer FindRenderer(GameObject root, string name)
    {
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            if (r.name == name) return r;
        return null;
    }

    private static Bounds AllBounds(GameObject go)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one);
        Bounds b = rs[0].bounds;
        foreach (Renderer r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    private static float Range(System.Random rng, float min, float max) => min + (float)rng.NextDouble() * (max - min);

    // ---------------------------------------------------------------- materials

    private class LotMaterials
    {
        public readonly Material asphalt = Mat("LotAsphalt", new Color(0.13f, 0.13f, 0.14f), 0.25f);
        public readonly Material concrete = Mat("LotConcrete", new Color(0.42f, 0.42f, 0.4f), 0.1f);
        public readonly Material paint = Mat("LotPaintYellow", new Color(0.75f, 0.6f, 0.12f), 0.2f);
        public readonly Material metal = Mat("LotMetal", new Color(0.1f, 0.1f, 0.11f), 0.45f);
        public readonly Material planter = Mat("LotPlanterSoil", new Color(0.14f, 0.1f, 0.07f), 0.05f);
        public readonly Material grass = Mat("LotGrass", new Color(0.06f, 0.1f, 0.05f), 0.05f);
        public readonly Material bark;
        public readonly Material pineLeaves;
        public readonly Material bush;

        public LotMaterials()
        {
            string tree = ModelFolder + "/tree texture/";
            string tex = ModelFolder + "/textures/";

            bark = Mat("PineBark", Color.white, 0.1f);
            SetTex(bark, "_BaseMap", Load(tree + "bark09.png"));
            SetTex(bark, "_BumpMap", LoadNormal(tree + "bark09_normal.png"));

            pineLeaves = Mat("PineLeaves", Color.white, 0.1f);
            SetTex(pineLeaves, "_BaseMap", Combine(tree + "pine branch.png", tree + "pine branch_alpha.png", "PineBranchCutout"));
            SetTex(pineLeaves, "_BumpMap", LoadNormal(tree + "pine branch_Normal.png"));
            Cutout(pineLeaves);

            bush = Mat("Bush", Color.white, 0.1f);
            SetTex(bush, "_BaseMap", Combine(tex + "stylized_bush_basecolor.png", tex + "stylized_bush_opacity.png", "BushCutout"));
            SetTex(bush, "_BumpMap", LoadNormal(tex + "stylized_bush_normal.png"));
            SetTex(bush, "_OcclusionMap", Load(tex + "stylized_bush_AmbientOcclusion.png"));
            Cutout(bush);
        }

        // parts of parking lot.fbx, by object name
        public Material For(string part)
        {
            switch (part)
            {
                case "pCube1": case "pCube2": return asphalt;                 // the slab
                case "pCube90": case "pCube92": case "pCube94": case "pCube95":
                case "pCube97": case "pCube98": return paint;                 // wheel stops
                case "pCube93": case "pCube96": case "pCube99": return paint; // lane lines
                case "pCube91": case "pCube101": return metal;                // lamp post + bar over the entrance
                case "pCube85": case "pCube86": case "pCube87": case "pCube88":
                case "pCube100": case "pCube89": return planter;              // planters (bushes go here)
                default: return concrete;                                     // kerb ring
            }
        }

        public Material ForPlant(string model, string rendererName)
        {
            if (model == "Pine") return rendererName == "Tree_1" ? pineLeaves : bark;
            return bush;
        }
    }

    private static Material Mat(string name, Color color, float smoothness)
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
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void SetTex(Material mat, string prop, Texture tex)
    {
        if (tex == null || !mat.HasProperty(prop)) return;
        mat.SetTexture(prop, tex);
        if (prop == "_BaseMap" && mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
        if (prop == "_BumpMap") mat.EnableKeyword("_NORMALMAP");
        if (prop == "_OcclusionMap") mat.EnableKeyword("_OCCLUSIONMAP");
        EditorUtility.SetDirty(mat);
    }

    // leaves: alpha clip, both sides visible
    private static void Cutout(Material mat)
    {
        if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 1f);
        if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", 0.4f);
        if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)CullMode.Off);
        mat.EnableKeyword("_ALPHATEST_ON");
        mat.SetOverrideTag("RenderType", "TransparentCutout");
        mat.renderQueue = (int)RenderQueue.AlphaTest;
        mat.doubleSidedGI = true;
        EditorUtility.SetDirty(mat);
    }

    private static Texture2D Load(string path) => AssetDatabase.LoadAssetAtPath<Texture2D>(path);

    private static Texture2D LoadNormal(string path)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null && importer.textureType != TextureImporterType.NormalMap)
        {
            importer.textureType = TextureImporterType.NormalMap;
            importer.SaveAndReimport();
        }
        return Load(path);
    }

    // colour from one PNG + cut-out mask from another -> one RGBA PNG (URP Lit reads alpha from the base map)
    private static Texture2D Combine(string colorPath, string maskPath, string outName)
    {
        string outPath = MaterialFolder + "/" + outName + ".png";
        if (!File.Exists(colorPath) || !File.Exists(maskPath)) return Load(colorPath);

        var color = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        var mask = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        color.LoadImage(File.ReadAllBytes(colorPath));
        mask.LoadImage(File.ReadAllBytes(maskPath));

        Color32[] c = color.GetPixels32();
        Color32[] m = mask.width == color.width && mask.height == color.height ? mask.GetPixels32() : null;
        if (m != null)
        {
            // the mask is either in its alpha channel or in its grey value
            bool alphaUsed = false;
            for (int i = 0; i < m.Length; i += 97) if (m[i].a < 250) { alphaUsed = true; break; }
            for (int i = 0; i < c.Length; i++) c[i].a = alphaUsed ? m[i].a : m[i].r;
        }
        color.SetPixels32(c);
        File.WriteAllBytes(outPath, color.EncodeToPNG());
        Object.DestroyImmediate(color);
        Object.DestroyImmediate(mask);

        AssetDatabase.ImportAsset(outPath);
        var importer = AssetImporter.GetAtPath(outPath) as TextureImporter;
        if (importer != null)
        {
            importer.alphaIsTransparency = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.mipMapsPreserveCoverage = true;
            importer.alphaTestReferenceValue = 0.4f;
            importer.SaveAndReimport();
        }
        return Load(outPath);
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int slash = path.LastIndexOf('/');
        string parent = path.Substring(0, slash);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
    }
}
