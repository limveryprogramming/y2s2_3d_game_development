using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Auto-creates Assets/Resources/KitchenAudioLibrary.asset and attaches FryerAudio, BowlAudio,
/// and PlayerInteractionAudio to their respective prefabs so drag-and-drop audio slots appear immediately in Inspector.
/// Also provides menu shortcuts under Tools > Food.
/// </summary>
[InitializeOnLoad]
public static class KitchenAudioSetup
{
    public const string LibraryPath = "Assets/Resources/KitchenAudioLibrary.asset";
    private const string FryerPrefabPath = "Assets/Prefeb/Kitchen Tools Prefab/Fryer Prefab.prefab";
    private const string BowlPrefabPath = "Assets/Prefeb/Kitchen Tools Prefab/Bowl Prefab.prefab";
    private const string PlayerPrefabPath = "Assets/Prefeb/basic setup on each scene/Player.prefab";

    static KitchenAudioSetup()
    {
        EditorApplication.delayCall += EnsureSetupOnce;
    }

    private static void EnsureSetupOnce()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isUpdating) return;
        if (!NeedsSetup()) return;

        EnsureLibraryAndAttachToPrefabs(selectLibrary: false);
    }

    [MenuItem("Tools/Food/Open Kitchen Audio Library")]
    public static void OpenLibrary()
    {
        KitchenAudioLibrary lib = EnsureLibraryAsset();
        if (lib == null) return;
        Selection.activeObject = lib;
        EditorGUIUtility.PingObject(lib);
    }

    [MenuItem("Tools/Food/Attach Audio Components To Prefabs")]
    public static void AttachToPrefabsMenu()
    {
        EnsureLibraryAndAttachToPrefabs(selectLibrary: true);
    }

    private static bool NeedsSetup()
    {
        if (AssetDatabase.LoadAssetAtPath<KitchenAudioLibrary>(LibraryPath) == null) return true;
        if (PrefabNeedsAudio<FryerAudio>(FryerPrefabPath)) return true;
        if (PrefabNeedsAudio<BowlAudio>(BowlPrefabPath)) return true;
        if (PrefabNeedsAudio<PlayerInteractionAudio>(PlayerPrefabPath)) return true;
        return false;
    }

    private static bool PrefabNeedsAudio<T>(string prefabPath) where T : Component
    {
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (asset == null) return false;
        return asset.GetComponentInChildren<T>(true) == null;
    }

    private static KitchenAudioLibrary EnsureLibraryAsset()
    {
        KitchenAudioLibrary existing = AssetDatabase.LoadAssetAtPath<KitchenAudioLibrary>(LibraryPath);
        if (existing != null) return existing;

        if (!AssetDatabase.IsValidFolder("Assets/Resources"))
        {
            AssetDatabase.CreateFolder("Assets", "Resources");
        }

        KitchenAudioLibrary created = ScriptableObject.CreateInstance<KitchenAudioLibrary>();
        AssetDatabase.CreateAsset(created, LibraryPath);
        AssetDatabase.SaveAssets();
        Debug.Log("[KitchenAudioSetup] Created " + LibraryPath, created);
        return created;
    }

    private static void EnsureLibraryAndAttachToPrefabs(bool selectLibrary)
    {
        KitchenAudioLibrary lib = EnsureLibraryAsset();
        List<string> updated = new List<string>();

        if (AttachToFryerPrefab(FryerPrefabPath, lib)) updated.Add("Fryer Prefab");
        if (AttachToBowlPrefab(BowlPrefabPath, lib)) updated.Add("Bowl Prefab");
        if (AttachToPlayerPrefab(PlayerPrefabPath, lib)) updated.Add("Player");

        if (updated.Count > 0)
        {
            AssetDatabase.SaveAssets();
            Debug.Log("[KitchenAudioSetup] Attached modular audio components to: " + string.Join(", ", updated), lib);
        }

        if (selectLibrary && lib != null)
        {
            Selection.activeObject = lib;
            EditorGUIUtility.PingObject(lib);
        }
    }

    private static bool AttachToFryerPrefab(string prefabPath, KitchenAudioLibrary lib)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null) return false;

        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        bool dirty = false;
        try
        {
            FryerScript fryer = root.GetComponentInChildren<FryerScript>(true);
            FryerAudio audio = root.GetComponentInChildren<FryerAudio>(true);
            if (audio == null)
            {
                GameObject host = fryer != null ? fryer.gameObject : root;
                audio = host.AddComponent<FryerAudio>();
                dirty = true;
            }

            dirty |= WireReferences(audio, ("fryer", fryer), ("libraryOverride", lib));

            if (dirty) PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        return dirty;
    }

    private static bool AttachToBowlPrefab(string prefabPath, KitchenAudioLibrary lib)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null) return false;

        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        bool dirty = false;
        try
        {
            FoodInteractablesScript station = root.GetComponentInChildren<FoodInteractablesScript>(true);
            BowlAudio audio = root.GetComponentInChildren<BowlAudio>(true);
            if (audio == null)
            {
                GameObject host = station != null ? station.gameObject : root;
                audio = host.AddComponent<BowlAudio>();
                dirty = true;
            }

            dirty |= WireReferences(audio, ("station", station), ("libraryOverride", lib));

            if (dirty) PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        return dirty;
    }

    private static bool AttachToPlayerPrefab(string prefabPath, KitchenAudioLibrary lib)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null) return false;

        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        bool dirty = false;
        try
        {
            PlayerCameraPointerScript pointer = root.GetComponentInChildren<PlayerCameraPointerScript>(true);
            PlayerInteractionAudio audio = root.GetComponentInChildren<PlayerInteractionAudio>(true);
            if (audio == null)
            {
                GameObject host = pointer != null ? pointer.gameObject : root;
                audio = host.AddComponent<PlayerInteractionAudio>();
                dirty = true;
            }

            dirty |= WireReferences(audio, ("pointer", pointer), ("libraryOverride", lib));

            if (dirty) PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        return dirty;
    }

    private static bool WireReferences(Component target, params (string propName, Object value)[] bindings)
    {
        if (target == null) return false;
        SerializedObject so = new SerializedObject(target);
        bool changed = false;

        foreach ((string propName, Object value) in bindings)
        {
            if (value == null) continue;
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null && prop.objectReferenceValue == null)
            {
                prop.objectReferenceValue = value;
                changed = true;
            }
        }

        if (changed) so.ApplyModifiedPropertiesWithoutUndo();
        return changed;
    }
}
