using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// summary
// Tools > Animatronic > Setup Bearly Material  (safe to run again)
//
// Gives every Bearly model its textures:
//   1. Builds a URP Lit material (Bearly.mat) from the bear textures (BaseColor / Normal / Metallic).
//   2. Remaps the materials of every bear FBX to Bearly.mat, so ANY bear dropped into a scene is textured.
//   3. Puts Bearly.mat on every renderer of the BearlySetup prefab.
//   4. Opens every scene in Assets/Scenes and replaces the material on any bear model renderer that still
//      uses something else (a material override in the scene), then saves only the scenes it changed.
public static class BearlyMaterialSetup
{
    private const string ModelFolder = "Assets/3DModels/Animatronic/Bearly";
    private const string TextureFolder = ModelFolder + "/Bearly";
    private const string MaterialPath = ModelFolder + "/Bearly.mat";
    private const string TexturePrefix = "bear_idle_standardSurface1_";

    private const string AnimationFolder = "Assets/Animation/Bearly";
    private const string PrefabPath = "Assets/Prefeb/animatronic/BearlySetup.prefab";
    private const string SceneFolder = "Assets/Scenes";

    [MenuItem("Tools/Animatronic/Setup Bearly Material")]
    private static void SetupMenu()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Bearly Material", "Stop Play mode first.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Setup();
    }

    // batch mode: Unity -batchmode -quit -executeMethod BearlyMaterialSetup.Setup
    public static void Setup()
    {
        Material material = BuildMaterial();
        if (material == null) return;

        List<string> models = BearModelPaths();
        foreach (string path in models) RemapModel(path, material);

        ApplyToPrefab(material);
        int scenes = ApplyToScenes(models, material);

        AssetDatabase.SaveAssets();
        Debug.Log("[BearlyMaterialSetup] Bearly.mat on " + models.Count + " bear model(s), the prefab and "
            + scenes + " scene(s) with overrides");
    }

    // ---------- material ----------

    private static Material BuildMaterial()
    {
        Texture2D baseColor = LoadTexture("BaseColor", TextureImporterType.Default, true);
        Texture2D normal = LoadTexture("Normal", TextureImporterType.NormalMap, false);
        Texture2D metallic = LoadTexture("Metallic", TextureImporterType.Default, false);

        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null) lit = Shader.Find("Standard");

        Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            material = new Material(lit) { name = "Bearly" };
            AssetDatabase.CreateAsset(material, MaterialPath);
        }
        else material.shader = lit;

        if (baseColor != null)
        {
            material.SetTexture("_BaseMap", baseColor);
            material.SetTexture("_MainTex", baseColor);
        }
        if (normal != null)
        {
            material.SetTexture("_BumpMap", normal);
            material.EnableKeyword("_NORMALMAP");
        }
        if (metallic != null)
        {
            material.SetTexture("_MetallicGlossMap", metallic);
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
        }
        material.SetFloat("_Smoothness", 0.3f);

        EditorUtility.SetDirty(material);
        return material;
    }

    private static Texture2D LoadTexture(string map, TextureImporterType type, bool sRGB)
    {
        string path = TextureFolder + "/" + TexturePrefix + map + ".png";
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            Debug.LogWarning("[BearlyMaterialSetup] texture not found: " + path);
            return null;
        }

        if (importer.textureType != type || importer.sRGBTexture != sRGB)
        {
            importer.textureType = type;
            importer.sRGBTexture = sRGB;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // ---------- models ----------

    // the still model + every animation FBX of Bearly
    private static List<string> BearModelPaths()
    {
        var paths = new List<string>();
        foreach (string folder in new[] { ModelFolder, AnimationFolder })
        {
            if (!AssetDatabase.IsValidFolder(folder)) continue;
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!paths.Contains(path)) paths.Add(path);
            }
        }
        return paths;
    }

    // every material slot of the FBX -> Bearly.mat (the FBX has no real materials of its own)
    private static void RemapModel(string path, Material material)
    {
        ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
        if (importer == null) return;

        bool changed = false;
        Dictionary<AssetImporter.SourceAssetIdentifier, Object> existing = importer.GetExternalObjectMap();

        foreach (Object sub in AssetDatabase.LoadAllAssetsAtPath(path))
        {
            Material imported = sub as Material;
            if (imported == null) continue;

            var id = new AssetImporter.SourceAssetIdentifier(imported);
            Object current;
            if (existing.TryGetValue(id, out current) && current == material) continue;

            importer.AddRemap(id, material);
            changed = true;
        }

        // slots already remapped to something else (e.g. an old material) also point to Bearly.mat
        foreach (KeyValuePair<AssetImporter.SourceAssetIdentifier, Object> pair in existing)
        {
            if (pair.Key.type != typeof(Material) || pair.Value == material) continue;
            importer.AddRemap(pair.Key, material);
            changed = true;
        }

        if (changed) importer.SaveAndReimport();
    }

    private static bool IsBearModel(Renderer r, List<string> models)
    {
        Object source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(r.gameObject);
        return source != null && models.Contains(AssetDatabase.GetAssetPath(source));
    }

    private static bool SetMaterial(Renderer r, Material material)
    {
        Material[] mats = r.sharedMaterials;
        if (mats.Length == 0) mats = new Material[1];
        if (mats.All(m => m == material)) return false;

        for (int i = 0; i < mats.Length; i++) mats[i] = material;
        r.sharedMaterials = mats;
        return true;
    }

    // ---------- prefab ----------

    private static void ApplyToPrefab(Material material)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null)
        {
            Debug.LogWarning("[BearlyMaterialSetup] no prefab at " + PrefabPath);
            return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        bool changed = false;
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (SetMaterial(r, material)) changed = true;
        }

        if (changed) PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        PrefabUtility.UnloadPrefabContents(root);
    }

    // ---------- scenes ----------

    private static int ApplyToScenes(List<string> models, Material material)
    {
        int changedScenes = 0;
        string[] guids = AssetDatabase.FindAssets("t:Scene", new[] { SceneFolder });

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var open = EditorSceneManager.GetSceneByPath(path);
            bool wasOpen = open.IsValid() && open.isLoaded;
            var scene = wasOpen ? open : EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);

            bool changed = false;
            foreach (GameObject go in scene.GetRootGameObjects())
            {
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
                {
                    if (IsBearModel(r, models) && SetMaterial(r, material)) changed = true;
                }
            }

            if (changed)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                changedScenes++;
                Debug.Log("[BearlyMaterialSetup] Bearly.mat set in " + path);
            }
            if (!wasOpen) EditorSceneManager.CloseScene(scene, true);
        }
        return changedScenes;
    }
}
