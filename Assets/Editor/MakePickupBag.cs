using UnityEditor;
using UnityEngine;

// summary
// Editor tool: select a bag model (the object that has PaperBag on it) and run
// Tools > Game Loop > Make Selected Into Pickup Bag
// The player can only click / pick up something that has, ON THE SAME OBJECT as PaperBag:
//   tag "Tool", layer "Interactables" (PlayerCameraPointerScript only raycasts Interactables + Walls),
//   a Collider (the ray must hit the PaperBag object itself, not a child) and a Rigidbody.
// This adds all of that: a BoxCollider fitted around the child meshes, a Rigidbody, an Outline (hidden),
// adds PaperBag if missing, and turns off colliders on the children (they would catch the ray instead).
// Works on a scene object or on a prefab opened in Prefab Mode. Undo works.
public static class MakePickupBag
{
    [MenuItem("Tools/Game Loop/Make Selected Into Pickup Bag")]
    static void Run()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[PickupBag] stop Play mode first"); return; }

        foreach (GameObject go in Selection.gameObjects) Setup(go);
    }

    [MenuItem("Tools/Game Loop/Make Selected Into Pickup Bag", true)]
    [MenuItem("Tools/Game Loop/Use Selected Bag As Paper Bag Prefab", true)]
    static bool HasSelection() { return Selection.activeGameObject != null; }

    const string BagPrefabPath = "Assets/Prefeb/Food Prefab/Paper Bag Prefab.prefab";

    // Select the bag in the Kitchen (e.g. "plastic bag") and run this:
    // 1. makes it a pickup bag (same as the menu above)
    // 2. rebuilds Paper Bag Prefab with a copy of its model, materials, scale and collider.
    //    That prefab is what HeldFoodCarrier spawns in the player's hand in the next scene (FreezerRoom),
    //    so the bag the player carries in looks the same as the one taken from the Kitchen table.
    // The prefab keeps its file (and GUID), so the Player prefab's link to it stays.
    [MenuItem("Tools/Game Loop/Use Selected Bag As Paper Bag Prefab")]
    static void UseAsPrefab()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[PickupBag] stop Play mode first"); return; }

        GameObject source = Selection.activeGameObject;
        Setup(source);

        GameObject root = PrefabUtility.LoadPrefabContents(BagPrefabPath);
        try
        {
            // remove the old look: the brown box mesh on the root and every child
            foreach (Outline o in root.GetComponents<Outline>()) Object.DestroyImmediate(o);
            foreach (Collider c in root.GetComponents<Collider>()) Object.DestroyImmediate(c);
            if (root.TryGetComponent(out MeshRenderer mr)) Object.DestroyImmediate(mr);
            if (root.TryGetComponent(out MeshFilter mf)) Object.DestroyImmediate(mf);
            for (int i = root.transform.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(root.transform.GetChild(i).gameObject);

            // same size as the scene bag; rotation is reset anyway when it is put in the hand
            root.transform.localScale = source.transform.lossyScale;

            // copy the model: instantiate the WHOLE bag once, so links between its parts
            // (a SkinnedMeshRenderer's bones) point to the copies, then move its children over
            GameObject whole = Object.Instantiate(source);
            while (whole.transform.childCount > 0)
            {
                Transform child = whole.transform.GetChild(0);
                child.SetParent(root.transform, false);
                child.name = child.name.Replace("(Clone)", "");
            }
            Object.DestroyImmediate(whole);

            BoxCollider srcBox = source.GetComponent<BoxCollider>();
            BoxCollider box = root.AddComponent<BoxCollider>();
            box.center = srcBox.center;
            box.size = srcBox.size;

            if (!root.TryGetComponent(out Rigidbody rb)) rb = root.AddComponent<Rigidbody>();
            rb.mass = 0.5f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            if (!root.TryGetComponent(out PaperBag bag)) bag = root.AddComponent<PaperBag>();
            SerializedObject so = new SerializedObject(bag);
            so.FindProperty("capacity").intValue = new SerializedObject(source.GetComponent<PaperBag>()).FindProperty("capacity").intValue;
            so.ApplyModifiedPropertiesWithoutUndo();

            root.AddComponent<Outline>().enabled = false;
            root.tag = "Tool";
            root.layer = LayerMask.NameToLayer("Interactables");

            PrefabUtility.SaveAsPrefabAsset(root, BagPrefabPath);
            Debug.Log("[PickupBag] Paper Bag Prefab now uses the model of \"" + source.name + "\". Save the scene (Ctrl+S).",
                AssetDatabase.LoadAssetAtPath<GameObject>(BagPrefabPath));
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    static void Setup(GameObject go)
    {
        int layer = LayerMask.NameToLayer("Interactables");
        if (layer < 0) { Debug.LogError("[PickupBag] no \"Interactables\" layer in the project"); return; }

        Undo.RegisterFullObjectHierarchyUndo(go, "Make Pickup Bag");
        go.tag = "Tool";
        go.layer = layer;

        // child colliders would be hit instead of the PaperBag object -> switch them off
        foreach (Collider c in go.GetComponentsInChildren<Collider>(true))
        {
            if (c.gameObject != go && c.enabled)
            {
                c.enabled = false;
                Debug.Log("[PickupBag] disabled child collider on " + c.name, c);
            }
        }

        // one BoxCollider on the root, fitted around every child renderer
        BoxCollider box = go.GetComponent<BoxCollider>();
        if (box == null)
        {
            foreach (Collider c in go.GetComponents<Collider>()) Undo.DestroyObjectImmediate(c);
            box = Undo.AddComponent<BoxCollider>(go);
        }
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            Bounds world = renderers[0].bounds;
            foreach (Renderer r in renderers) world.Encapsulate(r.bounds);

            // world bounds -> root local space (8 corners, so rotation / scale are handled)
            Bounds local = new Bounds(go.transform.InverseTransformPoint(world.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = world.center + Vector3.Scale(world.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                local.Encapsulate(go.transform.InverseTransformPoint(corner));
            }
            box.center = local.center;
            box.size = local.size;
        }
        box.isTrigger = false;

        Rigidbody rb = go.GetComponent<Rigidbody>();
        if (rb == null) rb = Undo.AddComponent<Rigidbody>(go);
        rb.mass = 0.5f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;

        if (go.GetComponent<PaperBag>() == null) Undo.AddComponent<PaperBag>(go);

        Outline outline = go.GetComponent<Outline>();
        if (outline == null) outline = Undo.AddComponent<Outline>(go);
        outline.enabled = false;   // PlayerCameraPointerScript switches it on while looking at the bag

        EditorUtility.SetDirty(go);
        Debug.Log("[PickupBag] " + go.name + " is now a pickup bag (tag Tool, layer Interactables, BoxCollider, Rigidbody). Save the scene / prefab.", go);
    }
}
