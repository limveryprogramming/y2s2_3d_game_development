using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// summary
// Editor tool: Tools > Map > Set Hallway Door Targets
// Run it with the Hallway scene open. It sets the Target Scene of each door in the Hallway:
//   HallwayDoor -> StoreRoom   (the store room door, moved into place)
//   KitchenDoor -> Kitchen
//   Freezer     -> FreezerRoom
// Only targetScene is changed; lock settings stay as they are. Safe to run again.
public static class HallwayDoorTargetsSetup
{
    private static readonly string[,] Targets =
    {
        { "HallwayDoor", "StoreRoom" },
        { "KitchenDoor", "Kitchen" },
        { "Freezer", "FreezerRoom" },
    };

    [MenuItem("Tools/Map/Set Hallway Door Targets")]
    private static void Setup()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Hallway Doors", "Stop Play mode first.", "OK");
            return;
        }

        string report = "";
        for (int i = 0; i < Targets.GetLength(0); i++)
        {
            string doorName = Targets[i, 0];
            string scene = Targets[i, 1];

            GameObject door = GameObject.Find(doorName);
            if (door == null)
            {
                report += doorName + ": not found in the open scene\n";
                continue;
            }

            SceneDoor[] sceneDoors = door.GetComponentsInChildren<SceneDoor>(true);
            if (sceneDoors.Length == 0)
            {
                report += doorName + ": has no SceneDoor component\n";
                continue;
            }

            foreach (SceneDoor sd in sceneDoors)
            {
                SerializedObject so = new SerializedObject(sd);
                so.FindProperty("targetScene").stringValue = scene;
                so.ApplyModifiedProperties();
            }
            report += doorName + " -> " + scene + "\n";
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[HallwayDoorTargets]\n" + report);
        EditorUtility.DisplayDialog("Hallway Doors", report + "\nSave the scene (Ctrl+S).", "OK");
    }
}
