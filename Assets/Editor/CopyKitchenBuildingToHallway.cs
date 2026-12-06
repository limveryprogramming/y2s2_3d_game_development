using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// summary
// Editor tools that copy things from other rooms into the Hallway scene. The source scenes are never changed.
//
// Tools > Map > Copy Kitchen Building To Hallway
//   Copies only the room / building model from Kitchen ("kitchen and whole building").
//   Props, lights, animatronics, player, managers and UI are NOT copied.
//   The copy goes under "Kitchen Building (copied)", at the same world position as in Kitchen.
//
// Tools > Map > Copy Freezer Room Door To Hallway
//   Copies the freezer room's door (Map/DoorMiddlePoint, a Door.prefab) from FreezerRoom into Hallway as "FreezerRoomDoor".
//   Its SceneDoor now leads to FreezerRoom (in FreezerRoom it led back to Kitchen). The UI / input references
//   (inputActions, holdRing, promptText) are taken from the Hallway's StoreRoomDoor, because references to
//   objects in another scene are lost when an object is moved between scenes.
//   It keeps its world position from FreezerRoom, so you will probably need to move it to the right wall.
//
// Both copies keep their prefab connection and overrides. Safe to run again: the old copy is deleted first.
public static class CopyKitchenBuildingToHallway
{
    private const string KitchenPath = "Assets/Scenes/Kitchen.unity";
    private const string FreezerPath = "Assets/Scenes/FreezerRoom.unity";
    private const string HallwayPath = "Assets/Scenes/Hallway.unity";

    private const string BuildingParentName = "Kitchen Building (copied)";
    // root objects in Kitchen that make up the room model. Add "FULL KITCHEN temp" here if you want it too.
    private static readonly string[] BuildingObjects = { "kitchen and whole building" };

    private const string FreezerDoorPath = "Map/DoorMiddlePoint";      // path inside FreezerRoom
    private const string FreezerDoorName = "FreezerRoomDoor";          // name in Hallway
    private const string FreezerSceneName = "FreezerRoom";             // where the door leads
    private const string ReferenceDoorName = "StoreRoomDoor";          // Hallway door whose UI refs we reuse

    [MenuItem("Tools/Map/Copy Kitchen Building To Hallway")]
    private static void CopyBuilding()
    {
        Run(KitchenPath, (hallway, source) =>
        {
            DeleteRoot(hallway, BuildingParentName);
            GameObject parent = new GameObject(BuildingParentName);
            SceneManager.MoveGameObjectToScene(parent, hallway);

            int copied = 0;
            foreach (string name in BuildingObjects)
            {
                GameObject copy = Duplicate(source, FindRoot(source, name), name, hallway);
                if (copy == null) continue;
                copy.transform.SetParent(parent.transform, true);   // keep world position
                copied++;
            }
            Debug.Log("[CopyToHallway] copied " + copied + " building object(s) under '" + BuildingParentName + "'.", parent);
            return parent;
        });
    }

    [MenuItem("Tools/Map/Copy Freezer Room Door To Hallway")]
    private static void CopyFreezerDoor()
    {
        Run(FreezerPath, (hallway, source) =>
        {
            DeleteRoot(hallway, FreezerDoorName);
            GameObject door = Duplicate(source, FindByPath(source, FreezerDoorPath), FreezerDoorPath, hallway);
            if (door == null) return null;

            door.name = FreezerDoorName;
            door.transform.SetParent(null, true);   // root of Hallway, same world position

            SceneDoor sceneDoor = door.GetComponentInChildren<SceneDoor>(true);
            if (sceneDoor == null)
            {
                Debug.LogWarning("[CopyToHallway] the copied door has no SceneDoor component.", door);
                return door;
            }

            var so = new SerializedObject(sceneDoor);
            so.FindProperty("targetScene").stringValue = FreezerSceneName;

            // reuse the Hallway's UI / input wiring from an existing door
            GameObject reference = FindRoot(hallway, ReferenceDoorName);
            SceneDoor refDoor = reference != null ? reference.GetComponent<SceneDoor>() : null;
            if (refDoor != null)
            {
                var refSo = new SerializedObject(refDoor);
                foreach (string prop in new[] { "inputActions", "holdRing", "promptText" })
                    so.FindProperty(prop).objectReferenceValue = refSo.FindProperty(prop).objectReferenceValue;
            }
            else
            {
                Debug.LogWarning("[CopyToHallway] no '" + ReferenceDoorName + "' SceneDoor in Hallway: set inputActions / holdRing / promptText on "
                                 + FreezerDoorName + " by hand.", door);
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.RecordPrefabInstancePropertyModifications(sceneDoor);

            Debug.Log("[CopyToHallway] copied the freezer room door as '" + FreezerDoorName + "' (leads to "
                      + FreezerSceneName + "). Move it onto the right wall in the Hallway.", door);
            return door;
        });
    }

    // opens Hallway + the source scene, runs the copy, closes the source scene without saving, saves Hallway
    private static void Run(string sourcePath, System.Func<Scene, Scene, GameObject> copy)
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Copy To Hallway", "Stop Play mode first.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string previous = EditorSceneManager.GetActiveScene().path;

        Scene hallway = EditorSceneManager.OpenScene(HallwayPath, OpenSceneMode.Single);
        Scene source = EditorSceneManager.OpenScene(sourcePath, OpenSceneMode.Additive);

        GameObject result = copy(hallway, source);

        SceneManager.SetActiveScene(hallway);
        EditorSceneManager.CloseScene(source, true);   // source scene is discarded unchanged
        EditorSceneManager.MarkSceneDirty(hallway);
        EditorSceneManager.SaveScene(hallway);

        if (result != null)
        {
            Selection.activeGameObject = result;
            EditorGUIUtility.PingObject(result);
        }

        if (!string.IsNullOrEmpty(previous) && previous != HallwayPath
            && !EditorUtility.DisplayDialog("Copy To Hallway", "Done. Stay in Hallway to check it?", "Stay", "Go back"))
            EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
    }

    // duplicates through the pasteboard so the prefab connection and overrides survive, then moves it to Hallway
    private static GameObject Duplicate(Scene source, GameObject original, string label, Scene hallway)
    {
        if (original == null)
        {
            Debug.LogWarning("[CopyToHallway] '" + label + "' not found in " + source.name + ".");
            return null;
        }

        SceneManager.SetActiveScene(source);
        Selection.activeGameObject = original;
        Unsupported.DuplicateGameObjectsUsingPasteboard();
        GameObject copy = Selection.activeGameObject;
        if (copy == null || copy == original)
        {
            Debug.LogWarning("[CopyToHallway] could not duplicate '" + label + "'.");
            return null;
        }

        copy.name = original.name;
        copy.transform.SetParent(null, true);            // only root objects can change scene
        SceneManager.MoveGameObjectToScene(copy, hallway);
        return copy;
    }

    private static GameObject FindRoot(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == name) return root;
        return null;
    }

    private static GameObject FindByPath(Scene scene, string path)
    {
        string[] parts = path.Split('/');
        GameObject root = FindRoot(scene, parts[0]);
        if (root == null) return null;
        if (parts.Length == 1) return root;
        Transform t = root.transform.Find(string.Join("/", parts, 1, parts.Length - 1));
        return t != null ? t.gameObject : null;
    }

    private static void DeleteRoot(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == name) Object.DestroyImmediate(root);
    }
}
