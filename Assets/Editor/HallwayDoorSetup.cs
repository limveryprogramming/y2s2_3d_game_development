using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// summary
// Editor tool: Tools > Kitchen > Fit Hallway Door To DoorMiddlePoint
// Run it once with the Kitchen scene open. It:
// 1. Moves "DoorToHallway" (the SceneDoor to the Hallway) under "DoorMiddlePoint", so it sits on the real door model.
// 2. Fits its BoxCollider to the door model's size, so looking at the door hits the SceneDoor.
// The lock is not changed: the door stays Manual + Start Locked and KitchenManager unlocks it at 6:00 AM.
// Safe to run again.
public static class HallwayDoorSetup
{
    private const string SceneDoorName = "DoorToHallway";
    private const string DoorModelName = "DoorMiddlePoint";
    private const float MinThickness = 0.3f;

    [MenuItem("Tools/Kitchen/Fit Hallway Door To DoorMiddlePoint")]
    private static void Setup()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Hallway Door", "Stop Play mode first.", "OK");
            return;
        }

        GameObject sceneDoor = GameObject.Find(SceneDoorName);
        GameObject model = GameObject.Find(DoorModelName);
        if (sceneDoor == null || model == null)
        {
            EditorUtility.DisplayDialog("Hallway Door",
                "Need both \"" + SceneDoorName + "\" and \"" + DoorModelName + "\" in the open scene. Open the Kitchen scene first.", "OK");
            return;
        }

        Renderer[] renderers = model.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
        {
            EditorUtility.DisplayDialog("Hallway Door", DoorModelName + " has no mesh to fit the collider to.", "OK");
            return;
        }

        // parent first, so the collider moves with the door if it swings
        Undo.SetTransformParent(sceneDoor.transform, model.transform, "Move Hallway Door");
        Undo.RecordObject(sceneDoor.transform, "Move Hallway Door");
        sceneDoor.transform.localRotation = Quaternion.identity;
        sceneDoor.transform.localScale = Vector3.one;

        // door model bounds in DoorMiddlePoint's local space
        Transform parent = model.transform;
        bool first = true;
        Bounds local = new Bounds();
        foreach (Renderer r in renderers)
        {
            if (r.transform.IsChildOf(sceneDoor.transform)) continue;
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

        sceneDoor.transform.localPosition = local.center;

        BoxCollider box = sceneDoor.GetComponent<BoxCollider>();
        if (box == null) box = Undo.AddComponent<BoxCollider>(sceneDoor);
        Undo.RecordObject(box, "Fit Hallway Door Collider");
        // DoorToHallway has scale 1 under DoorMiddlePoint, so the parent's local size is the collider size
        Vector3 size = local.size;
        // the thin side of the door gets a minimum thickness so the ray does not miss it
        if (size.x < size.z) size.x = Mathf.Max(size.x, MinThickness);
        else size.z = Mathf.Max(size.z, MinThickness);
        box.center = Vector3.zero;
        box.size = size;
        box.isTrigger = false;

        EditorSceneManager.MarkSceneDirty(sceneDoor.scene);
        Selection.activeGameObject = sceneDoor;
        Debug.Log("[HallwayDoorSetup] " + SceneDoorName + " moved onto " + DoorModelName + ". Save the scene (Ctrl+S).");
    }
}
