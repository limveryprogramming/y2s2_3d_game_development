using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Tools > Game Loop > Add Balloon And Cashier To Kitchen
// Builds URP Lit materials from the balloon / cashier textures and places both models in the Kitchen.
// Running it again replaces the old "Balloon" / "Cashier" objects (keeps their position if you moved them).
public static class KitchenPropsSetup
{
    const string KitchenScene = "Assets/Scenes/Kitchen.unity";
    const string FlagFile = "RunKitchenProps.flag";
    const bool KeepOld = true;    // true = a re-run keeps the spot you moved the props to

    struct Prop
    {
        public string name, model, texDir, texPrefix, matDir;
        public float fallbackHeight;   // used only when the FBX size is clearly wrong
        public Vector3 offsetFromAnchor;
    }

    static readonly Prop[] Props =
    {
        new Prop { name = "Cashier", model = "Assets/3DModels/Kitchen/cashier.fbx",
                   texDir = "Assets/3DModels/Texture/cashier texture", texPrefix = "cashier_standardSurface2_",
                   matDir = "Assets/3DModels/Materials/cashier", fallbackHeight = 0.45f,
                   offsetFromAnchor = new Vector3(1.5f, 0f, 0f) },
        new Prop { name = "Balloon", model = "Assets/3DModels/Hallway/Balloon/balloon.fbx",
                   texDir = "Assets/3DModels/Texture/BalloonTexture", texPrefix = "balloon_ballon_",
                   matDir = "Assets/3DModels/Materials/balloon", fallbackHeight = 1.5f,
                   offsetFromAnchor = new Vector3(-1.5f, 0f, 0f) },
    };

    [InitializeOnLoadMethod]
    static void AutoRun()
    {
        if (!File.Exists(FlagFile)) return;
        File.Delete(FlagFile);
        Debug.Log("[KitchenProps] flag found, running after the editor finishes loading");
        EditorApplication.delayCall += Run;
    }

    [MenuItem("Tools/Game Loop/Add Balloon And Cashier To Kitchen")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[KitchenProps] stop Play mode first"); return; }

        Scene scene = SceneManager.GetSceneByPath(KitchenScene);
        bool opened = false;
        if (!scene.isLoaded) { scene = EditorSceneManager.OpenScene(KitchenScene, OpenSceneMode.Additive); opened = true; }

        Vector3 anchor = FindAnchor(scene);
        foreach (Prop p in Props) Place(scene, p, CreateMaterial(p), anchor);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        if (opened) EditorSceneManager.CloseScene(scene, true);
        AssetDatabase.SaveAssets();
        Debug.Log("[KitchenProps] done");
    }

    // ---------- material ----------

    static Material CreateMaterial(Prop p)
    {
        if (!AssetDatabase.IsValidFolder(p.matDir))
            AssetDatabase.CreateFolder(Path.GetDirectoryName(p.matDir).Replace('\\', '/'), Path.GetFileName(p.matDir));

        string path = p.matDir + "/" + p.name.ToLower() + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }

        Texture baseCol = Tex(p, "BaseColor", false);
        Texture normal = Tex(p, "Normal", true);
        Texture metallic = File.Exists(p.texDir + "/" + p.texPrefix + "Metallic.png") ? Tex(p, "Metallic", false) : null;

        if (baseCol != null) { mat.SetTexture("_BaseMap", baseCol); mat.SetTexture("_MainTex", baseCol); }
        mat.SetColor("_BaseColor", Color.white);
        if (normal != null) { mat.SetTexture("_BumpMap", normal); mat.SetFloat("_BumpScale", 1f); mat.EnableKeyword("_NORMALMAP"); }
        if (metallic != null) { mat.SetTexture("_MetallicGlossMap", metallic); mat.EnableKeyword("_METALLICSPECGLOSSMAP"); }
        else mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Smoothness", p.name == "Balloon" ? 0.6f : 0.35f);   // shiny balloon, matte cashier

        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Texture Tex(Prop p, string kind, bool isNormal)
    {
        string path = p.texDir + "/" + p.texPrefix + kind + ".png";
        if (isNormal && AssetImporter.GetAtPath(path) is TextureImporter ti && ti.textureType != TextureImporterType.NormalMap)
        {
            ti.textureType = TextureImporterType.NormalMap;
            ti.SaveAndReimport();
        }
        Texture t = AssetDatabase.LoadAssetAtPath<Texture>(path);
        if (t == null) Debug.LogWarning("[KitchenProps] missing texture " + path);
        return t;
    }

    // ---------- placement ----------

    // a real object in the room (not the screen-space order canvas): KeyKey's spot, then the Grill
    static Vector3 FindAnchor(Scene scene)
    {
        // 3 m in front of where the player starts in the Kitchen
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            PlayerController pc = root.GetComponentInChildren<PlayerController>(true);
            if (pc == null) continue;
            Vector3 fwd = Vector3.ProjectOnPlane(pc.transform.forward, Vector3.up).normalized;
            Vector3 a = pc.transform.position + fwd * 3f;
            Debug.Log("[KitchenProps] anchor = 3m in front of the player at " + a);
            return a;
        }
        foreach (string name in new[] { "KeyKey", "Grill", "Bowl" })
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name != name || t.GetComponentInParent<Canvas>(true) != null) continue;
                    Debug.Log("[KitchenProps] anchor = " + name + " at " + t.position);
                    return t.position;
                }
            }
        }
        return Vector3.zero;
    }

    static void Place(Scene scene, Prop p, Material mat, Vector3 anchor)
    {
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(p.model);
        if (model == null) { Debug.LogError("[KitchenProps] model not found " + p.model); return; }

        // keep the spot of an older copy the user may have moved
        Vector3? keepPos = null; Quaternion keepRot = Quaternion.identity; Vector3 keepScale = Vector3.one;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name != p.name) continue;
            if (KeepOld && Vector3.Distance(root.transform.position, anchor) < 50f) keepPos = root.transform.position; keepRot = root.transform.rotation; keepScale = root.transform.localScale;
            Object.DestroyImmediate(root);
            break;
        }

        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(model, scene);
        go.name = p.name;

        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = new Material[r.sharedMaterials.Length];
            for (int i = 0; i < mats.Length; i++) mats[i] = mat;
            r.sharedMaterials = mats;
        }

        if (keepPos.HasValue)
        {
            go.transform.SetPositionAndRotation(keepPos.Value, keepRot);
            go.transform.localScale = keepScale;
            Debug.Log("[KitchenProps] " + p.name + " replaced at its old position " + keepPos.Value);
            return;
        }

        // size sanity: FBX exported in cm etc.
        Bounds b = WorldBounds(go);
        if (b.size.y > 6f || b.size.y < 0.3f)
        {
            float s = p.fallbackHeight / Mathf.Max(b.size.y, 0.0001f);
            go.transform.localScale *= s;
            Debug.Log("[KitchenProps] " + p.name + " was " + b.size.y.ToString("0.00") + "m tall, scaled x" + s.ToString("0.###"));
        }

        // put it next to the anchor, standing on whatever is below
        Vector3 target = anchor + p.offsetFromAnchor;
        Physics.SyncTransforms();
        float floorY = target.y - 1.5f;
        if (Physics.Raycast(target + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 10f, ~0, QueryTriggerInteraction.Ignore))
            floorY = hit.point.y;

        b = WorldBounds(go);
        Vector3 shift = new Vector3(target.x - b.center.x, floorY - b.min.y, target.z - b.center.z);
        go.transform.position += shift;
        b = WorldBounds(go);
        Debug.Log("[KitchenProps] " + p.name + " placed at " + go.transform.position + " size " + b.size);
    }

    static Bounds WorldBounds(GameObject go)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        Bounds b = rs[0].bounds;
        foreach (Renderer r in rs) b.Encapsulate(r.bounds);
        return b;
    }
}
