using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// summary
// Editor tool: Tools > Lighting > Setup Room Lights (Kitchen + Store Room)
// Opens the Kitchen and the StoreRoom one after the other and, in each:
// 1. Finds every "kitchen light bulb" prefab in the scene and measures where the bulb mesh really is.
// 2. Moves every Point / Spot light to the bulb nearest to it: just under the middle of the bulb,
//    Spot lights pointing straight down. So the light really comes out of the lamp.
// 3. Rooms without PowerLights (the Kitchen) get JumpscareLights (on the room manager), so the lights
//    strobe on a jumpscare there too. The StoreRoom already does this through PowerLights.
// Each scene is saved, and the scene that was open before comes back at the end.
// Safe to run again: it just puts the lights back on the bulbs.
public static class RoomLightsSetup
{
    private const string BulbPrefabPath = "Assets/Prefeb/kitchen light bulb.prefab";
    private static readonly string[] Scenes = { "Assets/Scenes/Kitchen.unity", "Assets/Scenes/StoreRoom.unity" };
    private const float BelowBulb = 0.05f;   // metres under the bottom of the bulb mesh

    [MenuItem("Tools/Lighting/Setup Room Lights (Kitchen + Store Room)")]
    private static void Setup()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        string previous = EditorSceneManager.GetActiveScene().path;

        foreach (string path in Scenes)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
            {
                Debug.LogWarning("[RoomLights] scene not found: " + path);
                continue;
            }

            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            SetupOpenScene(scene.name);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        if (!string.IsNullOrEmpty(previous)) EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
    }

    private static void SetupOpenScene(string sceneName)
    {
        List<Bounds> bulbs = FindBulbs();
        if (bulbs.Count == 0)
        {
            Debug.LogWarning("[RoomLights] " + sceneName + ": no '" + BulbPrefabPath + "' in the scene, lights not moved.");
        }
        else
        {
            foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
            {
                if (light.type == LightType.Directional) continue;
                MoveToBulb(light, Nearest(bulbs, light.transform.position), sceneName);
            }
        }

        // jumpscare flicker for rooms that have no PowerLights
        if (Object.FindAnyObjectByType<PowerLights>(FindObjectsInactive.Include) == null
            && Object.FindAnyObjectByType<JumpscareLights>(FindObjectsInactive.Include) == null)
        {
            GameObject host = FindManager();
            if (host == null)
            {
                host = new GameObject("JumpscareLights");
                Undo.RegisterCreatedObjectUndo(host, "Create JumpscareLights");
            }
            Undo.AddComponent<JumpscareLights>(host);
            Debug.Log("[RoomLights] " + sceneName + ": added JumpscareLights to " + host.name, host);
        }
    }

    // bounds of the mesh of every bulb prefab placed in the scene
    private static List<Bounds> FindBulbs()
    {
        List<Bounds> result = new List<Bounds>();
        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
        {
            GameObject go = t.gameObject;
            if (!PrefabUtility.IsOutermostPrefabInstanceRoot(go)) continue;
            GameObject source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(go);
            if (source == null || AssetDatabase.GetAssetPath(source) != BulbPrefabPath) continue;

            bool found = false;
            Bounds b = default;
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (!(r is MeshRenderer || r is SkinnedMeshRenderer)) continue;
                if (!found) { b = r.bounds; found = true; }
                else b.Encapsulate(r.bounds);
            }
            if (found) result.Add(b);
        }
        return result;
    }

    private static Bounds Nearest(List<Bounds> bulbs, Vector3 position)
    {
        Bounds best = bulbs[0];
        float bestDist = float.MaxValue;
        foreach (Bounds b in bulbs)
        {
            float d = (b.center - position).sqrMagnitude;
            if (d < bestDist) { bestDist = d; best = b; }
        }
        return best;
    }

    private static void MoveToBulb(Light light, Bounds bulb, string sceneName)
    {
        Transform t = light.transform;
        Vector3 from = t.position;
        Vector3 to = new Vector3(bulb.center.x, bulb.min.y - BelowBulb, bulb.center.z);

        Undo.RecordObject(t, "Move Light To Bulb");
        t.position = to;
        if (light.type == LightType.Spot) t.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
        PrefabUtility.RecordPrefabInstancePropertyModifications(t);

        Debug.Log("[RoomLights] " + sceneName + ": moved '" + light.name + "' from " + from + " to " + to
                  + " (moved " + Vector3.Distance(from, to).ToString("0.00") + " m)", light);
    }

    // the room's manager object (KitchenManager, StoreRoomManager...), so the component is easy to find
    private static GameObject FindManager()
    {
        foreach (GameObject root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (root.name.EndsWith("Manager") && root.name != "GameManager") return root;
        }
        return null;
    }
}
