using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// summary
// Editor tool: Tools > Map > Copy Kitchen Building To Hallway
// Copies only the room / building model from the Kitchen scene into the Hallway scene.
// Props, lights, animatronics, player, managers and UI are NOT copied.
// 1. Opens Hallway, then Kitchen additively.
// 2. Duplicates each object named in ObjectsToCopy (prefab link + overrides such as colliders are kept),
//    moves the copy into Hallway under a "Kitchen Building (copied)" parent, at the same world position.
// 3. Closes Kitchen WITHOUT saving it (Kitchen is never changed), saves Hallway.
// Safe to run again: the old "Kitchen Building (copied)" parent is deleted first.
public static class CopyKitchenBuildingToHallway
{
    private const string KitchenPath = "Assets/Scenes/Kitchen.unity";
    private const string HallwayPath = "Assets/Scenes/Hallway.unity";
    private const string ParentName = "Kitchen Building (copied)";

    // root objects in Kitchen that make up the room model. Add "FULL KITCHEN temp" here if you want it too.
    private static readonly string[] ObjectsToCopy = { "kitchen and whole building" };

    [MenuItem("Tools/Map/Copy Kitchen Building To Hallway")]
    private static void Copy()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string previous = EditorSceneManager.GetActiveScene().path;

        Scene hallway = EditorSceneManager.OpenScene(HallwayPath, OpenSceneMode.Single);
        Scene kitchen = EditorSceneManager.OpenScene(KitchenPath, OpenSceneMode.Additive);

        // remove a copy from an earlier run
        foreach (GameObject root in hallway.GetRootGameObjects())
            if (root.name == ParentName) Object.DestroyImmediate(root);

        GameObject parent = new GameObject(ParentName);
        SceneManager.MoveGameObjectToScene(parent, hallway);

        int copied = 0;
        foreach (string name in ObjectsToCopy)
        {
            GameObject source = FindRoot(kitchen, name);
            if (source == null)
            {
                Debug.LogWarning("[CopyKitchenBuilding] '" + name + "' not found at the root of Kitchen.");
                continue;
            }

            // duplicate through the pasteboard so the prefab connection and overrides survive
            SceneManager.SetActiveScene(kitchen);
            Selection.activeGameObject = source;
            Unsupported.DuplicateGameObjectsUsingPasteboard();
            GameObject copy = Selection.activeGameObject;
            if (copy == null || copy == source)
            {
                Debug.LogWarning("[CopyKitchenBuilding] could not duplicate '" + name + "'.");
                continue;
            }

            copy.name = source.name;
            SceneManager.MoveGameObjectToScene(copy, hallway);
            copy.transform.SetParent(parent.transform, true);   // keep world position
            copied++;
        }

        SceneManager.SetActiveScene(hallway);
        EditorSceneManager.CloseScene(kitchen, true);   // Kitchen is discarded unchanged
        EditorSceneManager.MarkSceneDirty(hallway);
        EditorSceneManager.SaveScene(hallway);

        Selection.activeGameObject = parent;
        EditorGUIUtility.PingObject(parent);
        Debug.Log("[CopyKitchenBuilding] copied " + copied + " object(s) into Hallway under '" + ParentName + "'.", parent);

        if (!string.IsNullOrEmpty(previous) && previous != HallwayPath)
            if (EditorUtility.DisplayDialog("Copy Kitchen Building", "Done. Stay in Hallway to check it?", "Stay", "Go back"))
                return;
            else
                EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
    }

    private static GameObject FindRoot(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == name) return root;
        return null;
    }
}
