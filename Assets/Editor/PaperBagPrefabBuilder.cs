using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// summary
// Editor tool: Tools > Game Loop > Build Paper Bag Prefab (plastic bag)
// 1. Bakes "plastic bag.fbx" (a skinned model with bones) into ONE plain mesh, centred, longest side = BagSize metres,
//    saved as Assets/Prefeb/Food Prefab/PlasticBagMesh.asset. A plain mesh always draws, no bones to lose.
// 2. Rebuilds Paper Bag Prefab with it (same file, so the Player's HeldFoodCarrier link stays):
//    MeshFilter + MeshRenderer, BoxCollider, kinematic Rigidbody, PaperBag (capacity 8), Outline, tag Tool, layer Interactables.
// 3. Kitchen: every bag that is not this prefab (e.g. "plastic bag" inside Map) is switched off and its PaperBag /
//    KitchenPaperBag removed; a Paper Bag Prefab (+ KitchenPaperBag) is placed at the same spot instead.
//    So the bag on the table, in the hand and in the FreezerRoom is the same prefab.
// Safe to run again.
public static class PaperBagPrefabBuilder
{
    const string ModelPath = "Assets/3DModels/Kitchen/plastic bag.fbx";
    const string MeshPath = "Assets/Prefeb/Food Prefab/PlasticBagMesh.asset";
    const string BagPrefabPath = "Assets/Prefeb/Food Prefab/Paper Bag Prefab.prefab";
    const string KitchenScene = "Assets/Scenes/Kitchen.unity";
    const string PlayerPrefabPath = "Assets/Prefeb/basic setup on each scene/Player.prefab";
    const string FlagFile = "RunPaperBagPrefab.flag";
    const float BagSize = 0.5f;

    [InitializeOnLoadMethod]
    static void AutoRun()
    {
        if (!File.Exists(FlagFile)) return;
        File.Delete(FlagFile);
        Debug.Log("[PaperBagPrefab] flag found, running after the editor finishes loading");
        EditorApplication.delayCall += Run;
    }

    [MenuItem("Tools/Game Loop/Build Paper Bag Prefab (plastic bag)")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[PaperBagPrefab] stop Play mode first"); return; }

        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (model == null) { Debug.LogError("[PaperBagPrefab] model not found: " + ModelPath); return; }

        Material[] materials;
        Mesh mesh = BakeMesh(model, out materials);
        if (mesh == null) return;

        BuildPrefab(mesh, materials);
        ReplaceKitchenBag();
        AssetDatabase.SaveAssets();
        Debug.Log("[PaperBagPrefab] done: Paper Bag Prefab uses the plastic bag, Kitchen bag replaced.");
    }

    // ---------- 1. bake ----------

    static Mesh BakeMesh(GameObject model, out Material[] materials)
    {
        materials = null;
        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
        inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        inst.transform.localScale = Vector3.one;

        List<CombineInstance> parts = new List<CombineInstance>();
        List<Material> mats = new List<Material>();
        List<Mesh> temp = new List<Mesh>();
        try
        {
            foreach (SkinnedMeshRenderer smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.sharedMesh == null) continue;
                Mesh baked = new Mesh();
                smr.BakeMesh(baked, true);   // current pose, scale included -> only position + rotation left
                temp.Add(baked);
                AddParts(parts, mats, baked, Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one), smr.sharedMaterials);
            }
            foreach (MeshFilter mf in inst.GetComponentsInChildren<MeshFilter>(true))
            {
                MeshRenderer mr = mf.GetComponent<MeshRenderer>();
                if (mf.sharedMesh == null || mr == null) continue;
                AddParts(parts, mats, mf.sharedMesh, mf.transform.localToWorldMatrix, mr.sharedMaterials);
            }
        }
        finally
        {
            Object.DestroyImmediate(inst);
        }

        if (parts.Count == 0) { Debug.LogError("[PaperBagPrefab] the model has no mesh"); return null; }

        Mesh mesh = new Mesh { name = "PlasticBagMesh", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.CombineMeshes(parts.ToArray(), false, true);
        foreach (Mesh m in temp) Object.DestroyImmediate(m);

        // centre it and make the longest side BagSize metres
        mesh.RecalculateBounds();
        Bounds b = mesh.bounds;
        float longest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
        float scale = longest > 0.0001f ? BagSize / longest : 1f;
        Vector3[] v = mesh.vertices;
        for (int i = 0; i < v.Length; i++) v[i] = (v[i] - b.center) * scale;
        mesh.vertices = v;
        mesh.RecalculateBounds();

        Mesh old = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        if (old != null)
        {
            EditorUtility.CopySerialized(mesh, old);   // keep the asset (and its GUID)
            Object.DestroyImmediate(mesh);
            mesh = old;
            EditorUtility.SetDirty(mesh);
        }
        else
        {
            AssetDatabase.CreateAsset(mesh, MeshPath);
        }

        materials = mats.ToArray();
        return mesh;
    }

    static void AddParts(List<CombineInstance> parts, List<Material> mats, Mesh mesh, Matrix4x4 matrix, Material[] meshMats)
    {
        for (int s = 0; s < mesh.subMeshCount; s++)
        {
            parts.Add(new CombineInstance { mesh = mesh, subMeshIndex = s, transform = matrix });
            mats.Add(meshMats != null && meshMats.Length > 0 ? meshMats[Mathf.Min(s, meshMats.Length - 1)] : null);
        }
    }

    // ---------- 2. prefab ----------

    // Built from a NEW empty object every time, so nothing left over from an older version of the prefab survives.
    static void BuildPrefab(Mesh mesh, Material[] materials)
    {
        GameObject root = new GameObject("Paper Bag Prefab");
        try
        {
            root.tag = "Tool";
            root.layer = LayerMask.NameToLayer("Interactables");

            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            root.AddComponent<MeshRenderer>().sharedMaterials = materials;

            BoxCollider box = root.AddComponent<BoxCollider>();
            box.center = mesh.bounds.center;
            box.size = mesh.bounds.size;

            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.mass = 0.5f;
            rb.isKinematic = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            PaperBag bag = root.AddComponent<PaperBag>();
            SerializedObject so = new SerializedObject(bag);
            so.FindProperty("capacity").intValue = 8;
            so.ApplyModifiedPropertiesWithoutUndo();

            root.AddComponent<Outline>().enabled = false;

            PrefabUtility.SaveAsPrefabAsset(root, BagPrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }

        // check what was saved
        GameObject saved = AssetDatabase.LoadAssetAtPath<GameObject>(BagPrefabPath);
        MeshFilter mf = saved != null ? saved.GetComponent<MeshFilter>() : null;
        if (mf == null || mf.sharedMesh != mesh || saved.transform.childCount != 0)
            Debug.LogError("[PaperBagPrefab] Paper Bag Prefab was not saved as expected, please tell me what the Console says.", saved);
        else
            Debug.Log("[PaperBagPrefab] Paper Bag Prefab saved: plastic bag mesh, " + mesh.vertexCount + " vertices, no children.", saved);

        LinkPlayerPrefab(saved);
    }

    // the Player's HeldFoodCarrier spawns this bag in the next scene; point it at the new prefab again
    static void LinkPlayerPrefab(GameObject bagPrefab)
    {
        if (bagPrefab == null) return;
        GameObject player = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
        try
        {
            HeldFoodCarrier carrier = player.GetComponentInChildren<HeldFoodCarrier>(true);
            if (carrier == null) { Debug.LogWarning("[PaperBagPrefab] Player prefab has no HeldFoodCarrier"); return; }
            SerializedObject so = new SerializedObject(carrier);
            so.FindProperty("paperBagPrefab").objectReferenceValue = bagPrefab.GetComponent<PaperBag>();
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(player, PlayerPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(player);
        }
    }

    // ---------- 3. Kitchen ----------

    static void ReplaceKitchenBag()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BagPrefabPath);
        Scene scene = SceneManager.GetSceneByPath(KitchenScene);
        bool opened = false;
        if (!scene.isLoaded) { scene = EditorSceneManager.OpenScene(KitchenScene, OpenSceneMode.Additive); opened = true; }

        List<PaperBag> bags = new List<PaperBag>();
        foreach (GameObject r in scene.GetRootGameObjects()) bags.AddRange(r.GetComponentsInChildren<PaperBag>(true));

        bool hasPrefabBag = false;
        Vector3 pos = Vector3.zero;
        bool foundSpot = false;
        foreach (PaperBag b in bags)
        {
            GameObject go = b.gameObject;
            if (PrefabUtility.GetCorrespondingObjectFromOriginalSource(go) == prefab)
            {
                // an older Paper Bag Prefab instance: keep its spot, put a fresh instance there (it may hold old overrides)
                if (!foundSpot) { pos = go.transform.position; foundSpot = true; }
                Debug.Log("[PaperBagPrefab] Kitchen: removed old instance \"" + go.name + "\", a fresh one goes in its place", go);
                Object.DestroyImmediate(go);
                continue;
            }

            // an old bag (the plastic bag model inside Map): remember where it was, then switch it off
            if (!foundSpot)
            {
                Renderer[] rs = go.GetComponentsInChildren<Renderer>();
                pos = go.transform.position;
                if (rs.Length > 0)
                {
                    Bounds wb = rs[0].bounds;
                    foreach (Renderer r in rs) wb.Encapsulate(r.bounds);
                    pos = wb.center;
                }
                foundSpot = true;
            }
            KitchenPaperBag kpb = go.GetComponent<KitchenPaperBag>();
            if (kpb != null) Object.DestroyImmediate(kpb, true);
            Object.DestroyImmediate(b, true);
            go.SetActive(false);
            Debug.Log("[PaperBagPrefab] Kitchen: switched off old bag \"" + go.name + "\"", go);
        }

        if (!hasPrefabBag)
        {
            GameObject bag = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            bag.name = "Paper Bag";
            bag.AddComponent<KitchenPaperBag>();
            // stand it where the old bag was (its bottom on the surface below)
            Vector3 p = foundSpot ? pos : Vector3.zero;
            Physics.SyncTransforms();
            float half = prefab.GetComponent<MeshFilter>().sharedMesh.bounds.extents.y;
            if (Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 3f, ~0, QueryTriggerInteraction.Ignore))
                p = hit.point + Vector3.up * half;
            bag.transform.position = p;
            Debug.Log("[PaperBagPrefab] Kitchen: placed Paper Bag Prefab at " + p + ". Move it if you like.", bag);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        if (opened) EditorSceneManager.CloseScene(scene, true);
    }
}
