using UnityEditor;
using UnityEngine;

// Replaces MeshColliders with BoxColliders on the selected objects (and their children).
// Fixes the PhysX warning "triangles where the distance between any 2 vertices is greater than 500 units"
// for simple box-shaped meshes such as walls, floors and cubes.
public static class MeshColliderToBoxCollider
{
    [MenuItem("Tools/Colliders/Replace Mesh Collider with Box Collider (Selection)")]
    private static void ReplaceOnSelection()
    {
        int count = 0;
        Undo.SetCurrentGroupName("Replace Mesh Colliders with Box Colliders");
        int group = Undo.GetCurrentGroup();

        foreach (GameObject root in Selection.gameObjects)
        {
            foreach (MeshCollider mc in root.GetComponentsInChildren<MeshCollider>(true))
            {
                GameObject go = mc.gameObject;
                bool isTrigger = mc.isTrigger;
                PhysicsMaterial material = mc.sharedMaterial;
                bool enabled = mc.enabled;

                Undo.DestroyObjectImmediate(mc);

                // A new BoxCollider automatically fits the MeshRenderer/MeshFilter bounds.
                BoxCollider box = Undo.AddComponent<BoxCollider>(go);
                box.isTrigger = isTrigger;
                box.sharedMaterial = material;
                box.enabled = enabled;
                count++;
            }
        }

        Undo.CollapseUndoOperations(group);
        Debug.Log($"[MeshColliderToBoxCollider] Replaced {count} Mesh Collider(s) with Box Collider(s).");
    }

    [MenuItem("Tools/Colliders/Replace Mesh Collider with Box Collider (Selection)", true)]
    private static bool Validate() => Selection.gameObjects.Length > 0;
}
