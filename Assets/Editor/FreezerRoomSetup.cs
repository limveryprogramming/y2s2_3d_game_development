using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;

// summary
// Editor tool: Tools > FreezerRoom > Setup FreezerRoom
// Run it with the FreezerRoom scene open. It sets up everything the freezer needs:
// 1. Paper Bag Prefab (Assets/Prefeb/Food Prefab) + its material, if they do not exist yet.
// 2. Player prefab: adds HeldFoodCarrier (carries food / the bag to the next scene) and links the bag prefab.
// 3. Rack: uses the rack already in the scene, or places "rack textured" in front of the player.
//    Reads the rack mesh to find every shelf, and puts a row of chicken slots inside each shelf.
//    Adds MeshColliders and FoodRack (Raw Chicken Wing Prefab).
// 4. Exit door "DoorToHallway" on DoorMiddlePoint: SceneDoor to the Hallway + FullBagDoorRequirement
//    (the player can only leave holding a full bag).
// 5. "SpawnFromHallway" spawn point in front of the door, one paper bag next to it,
//    and "FreezerObjective" (ObjectiveOnBagFilled: GetFood finishes when the bag is full).
// Safe to run again: it reuses what is there and rebuilds the rack slots.
public static class FreezerRoomSetup
{
    private const string SceneName = "FreezerRoom";
    private const string RackModelPath = "Assets/3DModels/FreezerRoom/rack textured.fbx";
    private const string ChickenPrefabPath = "Assets/Prefeb/Food Prefab/Raw Chicken Wing Prefab.prefab";
    private const string BagPrefabPath = "Assets/Prefeb/Food Prefab/Paper Bag Prefab.prefab";
    private const string BagMaterialPath = "Assets/3DModels/Materials/PaperBagMat.mat";
    private const string PlayerPrefabPath = "Assets/Prefeb/basic setup on each scene/Player.prefab";
    private const string InputActionsPath = "Assets/Scripts/Player/PlayerInputActions.inputactions";

    private const string RackName = "Rack";
    private const string SlotsName = "Slots";
    private const string DoorModelName = "DoorMiddlePoint";
    private const string SceneDoorName = "DoorToHallway";
    private const string SpawnName = "SpawnFromHallway";
    private const string ObjectiveName = "FreezerObjective";

    private const float SlotSpacing = 0.3f;      // about one chicken every 30 cm along a shelf
    private const int MaxColumns = 6;            // chicken per shelf at most
    private const float ShelfInset = 0.15f;      // keep the chicken this far (fraction of the shelf) from the ends
    private const float MinShelfAreaRatio = 0.25f; // a level needs 25% of the biggest shelf's flat area to count as a shelf
    private const float SlotLift = 0.01f;        // FoodRack puts the chicken's bottom on the slot, so just above the surface
    private const float DoorMinThickness = 0.3f;

    [MenuItem("Tools/FreezerRoom/Setup FreezerRoom")]
    private static void Setup()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("FreezerRoom Setup", "Stop Play mode first.", "OK");
            return;
        }
        if (EditorSceneManager.GetActiveScene().name != SceneName)
        {
            EditorUtility.DisplayDialog("FreezerRoom Setup", "Open the FreezerRoom scene first.", "OK");
            return;
        }

        PlayerController player = Object.FindAnyObjectByType<PlayerController>();
        if (player == null)
        {
            EditorUtility.DisplayDialog("FreezerRoom Setup", "No Player in the scene. Add the Player prefab first.", "OK");
            return;
        }

        List<string> report = new List<string>();

        PaperBag bagPrefab = GetOrCreateBagPrefab(report);
        SetupPlayerPrefab(bagPrefab, report);

        GameObject rack = SetupRack(player.transform, report);
        Transform door = SetupExitDoor(report);
        Transform spawn = SetupSpawnPoint(door, player.transform, report);
        SetupSceneBag(bagPrefab, spawn != null ? spawn : player.transform, report);
        SetupObjective(report);

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        if (rack != null) Selection.activeGameObject = rack;

        Debug.Log("[FreezerRoomSetup] done. Save the scene (Ctrl+S).\n- " + string.Join("\n- ", report));
    }

    // ---------- paper bag prefab ----------

    private static PaperBag GetOrCreateBagPrefab(List<string> report)
    {
        PaperBag existing = AssetDatabase.LoadAssetAtPath<PaperBag>(BagPrefabPath);
        if (existing != null)
        {
            report.Add("Paper Bag Prefab already exists, kept it.");
            return existing;
        }

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(BagMaterialPath);
        if (mat == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            mat = new Material(shader) { name = "PaperBagMat" };
            Color paper = new Color(0.76f, 0.6f, 0.42f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", paper);
            mat.color = paper;
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.1f);
            AssetDatabase.CreateAsset(mat, BagMaterialPath);
        }

        // body: a brown box. The model can be swapped later, keep the components on the root.
        GameObject root = GameObject.CreatePrimitive(PrimitiveType.Cube);
        root.name = "Paper Bag";
        root.transform.localScale = new Vector3(0.25f, 0.32f, 0.16f);
        root.GetComponent<Renderer>().sharedMaterial = mat;
        root.tag = "Tool";
        root.layer = LayerMask.NameToLayer("Interactables");

        Rigidbody rb = root.AddComponent<Rigidbody>();
        rb.mass = 0.5f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;

        root.AddComponent<PaperBag>();
        Outline outline = root.AddComponent<Outline>();
        outline.enabled = false;   // PlayerCameraPointerScript switches it on while looking at the bag

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, BagPrefabPath);
        Object.DestroyImmediate(root);

        report.Add("Created " + BagPrefabPath + " (brown box, capacity 8, tag Tool, layer Interactables).");
        return prefab.GetComponent<PaperBag>();
    }

    // ---------- player prefab ----------

    private static void SetupPlayerPrefab(PaperBag bagPrefab, List<string> report)
    {
        GameObject contents = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
        try
        {
            PlayerCameraPointerScript pointer = contents.GetComponentInChildren<PlayerCameraPointerScript>(true);
            if (pointer == null)
            {
                report.Add("WARNING: Player prefab has no PlayerCameraPointerScript, HeldFoodCarrier not added.");
                return;
            }

            HeldFoodCarrier carrier = pointer.GetComponent<HeldFoodCarrier>();
            if (carrier == null) carrier = pointer.gameObject.AddComponent<HeldFoodCarrier>();

            SerializedObject so = new SerializedObject(carrier);
            so.FindProperty("paperBagPrefab").objectReferenceValue = bagPrefab;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(contents, PlayerPrefabPath);
            report.Add("Player prefab: HeldFoodCarrier added and linked to the Paper Bag Prefab (applies to every scene).");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    // ---------- rack ----------

    private static GameObject SetupRack(Transform player, List<string> report)
    {
        GameObject chicken = AssetDatabase.LoadAssetAtPath<GameObject>(ChickenPrefabPath);
        if (chicken == null)
        {
            report.Add("WARNING: " + ChickenPrefabPath + " not found, rack skipped.");
            return null;
        }

        GameObject rack = FindRack();
        if (rack == null)
        {
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(RackModelPath);
            if (model == null)
            {
                report.Add("WARNING: " + RackModelPath + " not found, rack skipped.");
                return null;
            }

            rack = (GameObject)PrefabUtility.InstantiatePrefab(model);
            Undo.RegisterCreatedObjectUndo(rack, "Create Rack");
            rack.name = RackName;
            Vector3 forward = Flat(player.forward);
            rack.transform.position = FloorBelow(player.position + forward * 2.5f, player.position.y);
            rack.transform.rotation = Quaternion.LookRotation(-forward);   // front faces the player
            report.Add("Placed the rack 2.5 m in front of the Player. MOVE IT to where it belongs, then run this tool again so the slots follow the shelves.");
        }
        else
        {
            report.Add("Using the rack \"" + rack.name + "\" already in the scene.");
        }

        // solid shelves (the player and dropped food do not fall through) + needed to find the shelves
        foreach (MeshFilter mf in rack.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh != null && mf.GetComponent<Collider>() == null)
                Undo.AddComponent<MeshCollider>(mf.gameObject).sharedMesh = mf.sharedMesh;
        }

        FoodRack foodRack = rack.GetComponent<FoodRack>();
        if (foodRack == null) foodRack = Undo.AddComponent<FoodRack>(rack);

        Transform[] slots = BuildSlots(rack, report);
        PlaceChicken(chicken, slots);

        SerializedObject so = new SerializedObject(foodRack);
        so.FindProperty("foodPrefab").objectReferenceValue = chicken;
        SerializedProperty slotsProp = so.FindProperty("slots");
        slotsProp.arraySize = slots.Length;
        for (int i = 0; i < slots.Length; i++) slotsProp.GetArrayElementAtIndex(i).objectReferenceValue = slots[i];
        so.ApplyModifiedProperties();

        report.Add("FoodRack: " + slots.Length + " slots with Raw Chicken Wing Prefab.");
        return rack;
    }

    private static GameObject FindRack()
    {
        FoodRack existing = Object.FindAnyObjectByType<FoodRack>();
        if (existing != null) return existing.gameObject;

        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(RackModelPath);
        foreach (GameObject go in EditorSceneManager.GetActiveScene().GetRootGameObjects())
        {
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
            {
                if (!PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject)) continue;
                if (PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject) == model) return t.gameObject;
            }
        }
        return null;
    }

    // One flat, upward-facing level of the rack (a shelf top) found in the mesh.
    private class Shelf
    {
        public float y;                 // world height of the surface
        public float area;              // how much flat surface is at this height
        public float minA, maxA;        // extent along the rack's right axis
        public float minB, maxB;        // extent along the rack's forward axis
    }

    // Reads the rack's mesh, finds every shelf surface (triangles facing up, grouped by height)
    // and puts a row of slots INSIDE each shelf, so every shelf gets chicken.
    private static Transform[] BuildSlots(GameObject rack, List<string> report)
    {
        Transform slotsRoot = rack.transform.Find(SlotsName);
        if (slotsRoot != null) Undo.DestroyObjectImmediate(slotsRoot.gameObject);

        GameObject rootObj = new GameObject(SlotsName);
        Undo.RegisterCreatedObjectUndo(rootObj, "Create Rack Slots");
        slotsRoot = rootObj.transform;
        slotsRoot.SetParent(rack.transform, false);

        // the rack's own horizontal axes, so a rotated rack still gets its rows along the shelf
        Vector3 axisA = Flat(rack.transform.right);
        Vector3 axisB = Flat(rack.transform.forward);
        if (axisA == Vector3.zero || axisB == Vector3.zero) { axisA = Vector3.right; axisB = Vector3.forward; }
        Quaternion slotRotation = Quaternion.LookRotation(axisB, Vector3.up);

        List<Shelf> shelves = FindShelves(rack, axisA, axisB, report);
        if (shelves.Count == 0)
        {
            report.Add("WARNING: no flat shelf surface found in the rack mesh. Slots not created.");
            return new Transform[0];
        }

        // enough columns that the rack holds at least 8 (one full bag)
        int minColumns = Mathf.CeilToInt(8f / shelves.Count);

        List<Transform> slots = new List<Transform>();
        for (int s = 0; s < shelves.Count; s++)
        {
            Shelf shelf = shelves[s];
            float lenA = shelf.maxA - shelf.minA;
            float lenB = shelf.maxB - shelf.minB;
            bool alongA = lenA >= lenB;                        // the row runs along the long side of the shelf
            float length = alongA ? lenA : lenB;
            int columns = Mathf.Clamp(Mathf.RoundToInt(length / SlotSpacing), Mathf.Max(2, minColumns), MaxColumns);

            float midA = (shelf.minA + shelf.maxA) * 0.5f;
            float midB = (shelf.minB + shelf.maxB) * 0.5f;

            for (int c = 0; c < columns; c++)
            {
                // spread inside the shelf, away from the frame posts at the ends
                float t = Mathf.Lerp(ShelfInset, 1f - ShelfInset, columns == 1 ? 0.5f : c / (columns - 1f));
                float a = alongA ? Mathf.Lerp(shelf.minA, shelf.maxA, t) : midA;
                float b = alongA ? midB : Mathf.Lerp(shelf.minB, shelf.maxB, t);
                Vector3 pos = axisA * a + axisB * b + Vector3.up * (shelf.y + SlotLift);

                GameObject slot = new GameObject("Slot_Shelf" + (s + 1) + "_" + (c + 1));
                Undo.RegisterCreatedObjectUndo(slot, "Create Rack Slot");
                slot.transform.SetParent(slotsRoot, false);
                slot.transform.SetPositionAndRotation(pos, slotRotation);
                slots.Add(slot.transform);
            }
        }

        report.Add("Found " + shelves.Count + " shelves in the rack, every shelf got a row of slots.");
        return slots.ToArray();
    }

    private static List<Shelf> FindShelves(GameObject rack, Vector3 axisA, Vector3 axisB, List<string> report)
    {
        // every up-facing triangle: (height, area, a/b of its corners)
        List<Shelf> tris = new List<Shelf>();
        float minY = float.MaxValue, maxY = float.MinValue;

        foreach (MeshFilter mf in rack.GetComponentsInChildren<MeshFilter>())
        {
            Mesh mesh = mf.sharedMesh;
            if (mesh == null) continue;
            if (!MakeReadable(mesh, report)) continue;

            Vector3[] verts = mesh.vertices;
            int[] indices = mesh.triangles;
            Transform t = mf.transform;

            Vector3[] world = new Vector3[verts.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                world[i] = t.TransformPoint(verts[i]);
                minY = Mathf.Min(minY, world[i].y);
                maxY = Mathf.Max(maxY, world[i].y);
            }

            for (int i = 0; i + 2 < indices.Length; i += 3)
            {
                Vector3 p0 = world[indices[i]], p1 = world[indices[i + 1]], p2 = world[indices[i + 2]];
                Vector3 n = Vector3.Cross(p1 - p0, p2 - p0);   // Unity's front-face normal
                float area = n.magnitude * 0.5f;
                if (area < 1e-7f || n.normalized.y < 0.9f) continue;

                Shelf tri = new Shelf { y = Mathf.Max(p0.y, Mathf.Max(p1.y, p2.y)), area = area };
                tri.minA = Mathf.Min(Vector3.Dot(p0, axisA), Mathf.Min(Vector3.Dot(p1, axisA), Vector3.Dot(p2, axisA)));
                tri.maxA = Mathf.Max(Vector3.Dot(p0, axisA), Mathf.Max(Vector3.Dot(p1, axisA), Vector3.Dot(p2, axisA)));
                tri.minB = Mathf.Min(Vector3.Dot(p0, axisB), Mathf.Min(Vector3.Dot(p1, axisB), Vector3.Dot(p2, axisB)));
                tri.maxB = Mathf.Max(Vector3.Dot(p0, axisB), Mathf.Max(Vector3.Dot(p1, axisB), Vector3.Dot(p2, axisB)));
                tris.Add(tri);
            }
        }

        List<Shelf> shelves = new List<Shelf>();
        if (tris.Count == 0) return shelves;

        // group triangles that are at (almost) the same height into one level
        float tolerance = Mathf.Max(0.01f, (maxY - minY) * 0.02f);
        tris.Sort((x, y) => x.y.CompareTo(y.y));
        List<Shelf> levels = new List<Shelf>();
        foreach (Shelf tri in tris)
        {
            Shelf last = levels.Count > 0 ? levels[levels.Count - 1] : null;
            if (last != null && tri.y - last.y <= tolerance)
            {
                last.area += tri.area;
                last.y = Mathf.Max(last.y, tri.y);
                last.minA = Mathf.Min(last.minA, tri.minA); last.maxA = Mathf.Max(last.maxA, tri.maxA);
                last.minB = Mathf.Min(last.minB, tri.minB); last.maxB = Mathf.Max(last.maxB, tri.maxB);
            }
            else
            {
                levels.Add(new Shelf { y = tri.y, area = tri.area, minA = tri.minA, maxA = tri.maxA, minB = tri.minB, maxB = tri.maxB });
            }
        }

        // a shelf has a lot of flat surface; small bits (post caps, feet, bolts) are ignored
        float biggest = 0f;
        foreach (Shelf l in levels) biggest = Mathf.Max(biggest, l.area);
        foreach (Shelf l in levels)
        {
            if (l.area >= biggest * MinShelfAreaRatio) shelves.Add(l);
        }
        return shelves;
    }

    // Puts one chicken in every slot now, so you can SEE them in the Scene view and move them by hand.
    // FoodRack skips slots that already have food, so nothing is doubled in Play mode.
    private static void PlaceChicken(GameObject chicken, Transform[] slots)
    {
        foreach (Transform slot in slots)
        {
            GameObject item = (GameObject)PrefabUtility.InstantiatePrefab(chicken, slot);
            Undo.RegisterCreatedObjectUndo(item, "Place Chicken");
            item.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            if (item.TryGetComponent(out Rigidbody rb)) rb.isKinematic = true;   // stay on the shelf until picked up

            // bottom of the chicken on the shelf, not its middle
            Renderer[] renderers = item.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) continue;
            float bottom = renderers[0].bounds.min.y;
            foreach (Renderer r in renderers) bottom = Mathf.Min(bottom, r.bounds.min.y);
            item.transform.position += Vector3.up * (slot.position.y - bottom);
        }
    }

    // mesh.vertices needs Read/Write on the model. Turns it on in the import settings if needed.
    private static bool MakeReadable(Mesh mesh, List<string> report)
    {
        if (mesh.isReadable) return true;

        ModelImporter importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(mesh)) as ModelImporter;
        if (importer == null)
        {
            report.Add("WARNING: mesh " + mesh.name + " is not readable and has no model importer, skipped.");
            return false;
        }

        importer.isReadable = true;
        importer.SaveAndReimport();
        report.Add("Turned on Read/Write for " + importer.assetPath + " (needed to find the shelves).");
        return mesh.isReadable;
    }

    // ---------- exit door ----------

    private static Transform SetupExitDoor(List<string> report)
    {
        GameObject model = GameObject.Find(DoorModelName);
        if (model == null)
        {
            report.Add("WARNING: no \"" + DoorModelName + "\" in the scene, exit door skipped. Add the DoorMiddlePoint prefab at the exit and run again.");
            return null;
        }

        Transform existing = model.transform.Find(SceneDoorName);
        GameObject doorObj = existing != null ? existing.gameObject : null;
        if (doorObj == null)
        {
            doorObj = new GameObject(SceneDoorName);
            Undo.RegisterCreatedObjectUndo(doorObj, "Create Exit Door");
            doorObj.transform.SetParent(model.transform, false);
        }

        // fit a box collider over the door model (same idea as HallwayDoorSetup)
        Bounds local = LocalBounds(model.transform, doorObj.transform);
        Undo.RecordObject(doorObj.transform, "Fit Exit Door");
        doorObj.transform.localPosition = local.center;
        doorObj.transform.localRotation = Quaternion.identity;
        doorObj.transform.localScale = Vector3.one;

        BoxCollider box = doorObj.GetComponent<BoxCollider>();
        if (box == null) box = Undo.AddComponent<BoxCollider>(doorObj);
        Vector3 size = local.size;
        if (size.x < size.z) size.x = Mathf.Max(size.x, DoorMinThickness);
        else size.z = Mathf.Max(size.z, DoorMinThickness);
        box.center = Vector3.zero;
        box.size = size;
        box.isTrigger = false;

        SceneDoor door = doorObj.GetComponent<SceneDoor>();
        if (door == null) door = Undo.AddComponent<SceneDoor>(doorObj);
        SerializedObject so = new SerializedObject(door);
        so.FindProperty("targetScene").stringValue = "Hallway";
        so.FindProperty("lockMode").enumValueIndex = (int)SceneDoor.LockMode.ByObjective;
        so.FindProperty("openFromStage").enumValueIndex = (int)ObjectiveStage.GoToStoreRoom;   // always open, the bag decides
        so.FindProperty("lockAgain").boolValue = false;
        so.FindProperty("lockAfterLeft").boolValue = false;
        so.FindProperty("completeStageOnOpen").boolValue = false;
        so.FindProperty("inputActions").objectReferenceValue = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
        so.ApplyModifiedProperties();

        if (doorObj.GetComponent<FullBagDoorRequirement>() == null) Undo.AddComponent<FullBagDoorRequirement>(doorObj);

        report.Add("Exit door \"" + SceneDoorName + "\" on " + DoorModelName + ": goes to Hallway, only opens while holding a full bag.");
        return doorObj.transform;
    }

    // ---------- spawn point, bag, objective ----------

    private static Transform SetupSpawnPoint(Transform door, Transform player, List<string> report)
    {
        if (door == null) return null;

        GameObject spawn = GameObject.Find(SpawnName);
        if (spawn == null)
        {
            spawn = new GameObject(SpawnName);
            Undo.RegisterCreatedObjectUndo(spawn, "Create Spawn Point");
        }

        // stand 1.2 m from the door towards the player (the player is placed inside the room), facing away from the door
        Vector3 into = Flat(player.position - door.position);
        if (into == Vector3.zero) into = Vector3.forward;
        Undo.RecordObject(spawn.transform, "Place Spawn Point");
        spawn.transform.SetPositionAndRotation(
            new Vector3(door.position.x, player.position.y, door.position.z) + into * 1.2f,
            Quaternion.LookRotation(into));

        PlayerSpawnPoint point = spawn.GetComponent<PlayerSpawnPoint>();
        if (point == null) point = Undo.AddComponent<PlayerSpawnPoint>(spawn);
        SerializedObject so = new SerializedObject(point);
        so.FindProperty("cameFromScene").stringValue = "Hallway";
        so.ApplyModifiedProperties();

        report.Add("Spawn point \"" + SpawnName + "\" 1.2 m inside the door (Came From Scene = Hallway). Check its blue arrow points into the room.");
        return spawn.transform;
    }

    private static void SetupSceneBag(PaperBag bagPrefab, Transform near, List<string> report)
    {
        if (bagPrefab == null) return;
        if (Object.FindAnyObjectByType<PaperBag>() != null)
        {
            report.Add("A paper bag is already in the scene, kept it.");
            return;
        }

        GameObject bag = (GameObject)PrefabUtility.InstantiatePrefab(bagPrefab.gameObject);
        Undo.RegisterCreatedObjectUndo(bag, "Create Paper Bag");
        Vector3 pos = near.position + Flat(near.forward) * 1f + Flat(near.right) * 0.6f;
        bag.transform.position = FloorBelow(pos, near.position.y) + Vector3.up * 0.17f;
        report.Add("Placed a paper bag next to the spawn point. Move it (e.g. onto a table) if you like.");
    }

    private static void SetupObjective(List<string> report)
    {
        if (Object.FindAnyObjectByType<ObjectiveOnBagFilled>() != null) return;

        ObjectiveOnFoodPickup old = Object.FindAnyObjectByType<ObjectiveOnFoodPickup>();
        if (old != null)
        {
            Undo.RecordObject(old, "Disable ObjectiveOnFoodPickup");
            old.enabled = false;
            report.Add("Disabled ObjectiveOnFoodPickup (GetFood now finishes when the bag is full).");
        }

        GameObject obj = GameObject.Find(ObjectiveName);
        if (obj == null)
        {
            obj = new GameObject(ObjectiveName);
            Undo.RegisterCreatedObjectUndo(obj, "Create Freezer Objective");
        }
        Undo.AddComponent<ObjectiveOnBagFilled>(obj);
        report.Add("\"" + ObjectiveName + "\": GetFood finishes when the paper bag is full.");
    }

    // ---------- helpers ----------

    private static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude < 0.0001f ? Vector3.zero : v.normalized;
    }

    // the floor under a point (ignores triggers); falls back to the given height
    private static Vector3 FloorBelow(Vector3 point, float fallbackY)
    {
        Physics.SyncTransforms();
        Vector3 from = new Vector3(point.x, fallbackY + 1.5f, point.z);
        if (Physics.Raycast(from, Vector3.down, out RaycastHit hit, 10f, ~0, QueryTriggerInteraction.Ignore))
            return hit.point;
        return new Vector3(point.x, fallbackY, point.z);
    }

    private static Bounds RendererBounds(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
        Bounds b = renderers.Length > 0 ? renderers[0].bounds : new Bounds(go.transform.position, Vector3.one);
        foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
        return b;
    }

    // bounds of parent's renderers (except skip's) in parent's local space
    private static Bounds LocalBounds(Transform parent, Transform skip)
    {
        bool first = true;
        Bounds local = new Bounds();
        foreach (Renderer r in parent.GetComponentsInChildren<Renderer>())
        {
            if (r.transform.IsChildOf(skip)) continue;
            Bounds b = r.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = b.center + Vector3.Scale(b.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = parent.InverseTransformPoint(corner);
                if (first) { local = new Bounds(p, Vector3.zero); first = false; }
                else local.Encapsulate(p);
            }
        }
        if (first) local = new Bounds(Vector3.up, new Vector3(1f, 2f, DoorMinThickness));
        return local;
    }
}
