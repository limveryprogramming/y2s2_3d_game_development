using UnityEngine;

// summary
// A rack in the FreezerRoom that holds food (raw chicken) for the player to take.
// Put it on the rack. Make one empty child per shelf spot and drag them into Slots,
// then drag the food prefab (e.g. Raw Chicken Wing Prefab) into Food Prefab.
//
// - When the scene starts every empty slot gets one Food Prefab, parented to the slot and kinematic
//   so it stays on the shelf until the player takes it (picks it up or stores it in the paper bag).
// - There is NO restock: the FreezerRoom door locks after the player leaves (SceneDoor > Lock After Left),
//   so the player gets one visit per night. Next night the scene loads fresh and the rack is full again.
// - Food you already placed by hand under a slot is kept (that slot is skipped).
public class FoodRack : MonoBehaviour
{
    [Tooltip("The food prefab put on every slot, e.g. Raw Chicken Wing Prefab. It needs a FoodScript.")]
    [SerializeField] private GameObject foodPrefab;

    [Tooltip("Empty child transforms where each food sits on the shelf.")]
    [SerializeField] private Transform[] slots;

    private void Start()
    {
        if (foodPrefab == null || !foodPrefab.TryGetComponent<FoodScript>(out _))
        {
            Debug.LogWarning(name + ": FoodRack needs a Food Prefab with a FoodScript, nothing was placed.", this);
            return;
        }

        foreach (Transform slot in slots)
        {
            if (slot != null && slot.childCount == 0) Fill(slot);
        }
    }

    // Right-click the FoodRack component > Collect Slots From Children:
    // fills Slots with every child whose name starts with "Slot" (use it after adding / removing positions).
    [ContextMenu("Collect Slots From Children")]
    private void CollectSlots()
    {
        System.Collections.Generic.List<Transform> found = new System.Collections.Generic.List<Transform>();
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            if (t != transform && t.name.StartsWith("Slot_")) found.Add(t);
        }
        slots = found.ToArray();
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
        Debug.Log(name + ": collected " + slots.Length + " slots.", this);
    }

#if UNITY_EDITOR
    // Scene view preview: shows a green copy of the food on every slot, so you can see where the chicken will be
    // without pressing Play (the real food is spawned in Start).
    private void OnDrawGizmos()
    {
        if (slots == null || foodPrefab == null) return;

        MeshFilter[] meshes = foodPrefab.GetComponentsInChildren<MeshFilter>();
        Gizmos.color = new Color(0.4f, 1f, 0.4f, 0.8f);

        foreach (Transform slot in slots)
        {
            if (slot == null || slot.childCount > 0) continue;

            if (meshes.Length == 0)
            {
                Gizmos.DrawWireCube(slot.position + Vector3.up * 0.05f, Vector3.one * 0.1f);
                continue;
            }

            // same placement as Fill: the food's lowest point sits on the slot
            Matrix4x4 root = Matrix4x4.TRS(slot.position, slot.rotation, foodPrefab.transform.localScale);
            float bottom = float.MaxValue;
            foreach (MeshFilter mf in meshes)
            {
                if (mf.sharedMesh == null) continue;
                Matrix4x4 m = root * RelativeTo(mf.transform, foodPrefab.transform);
                Bounds b = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    bottom = Mathf.Min(bottom, m.MultiplyPoint3x4(c).y);
                }
            }
            if (bottom == float.MaxValue) continue;

            Matrix4x4 lift = Matrix4x4.Translate(Vector3.up * (slot.position.y - bottom));
            foreach (MeshFilter mf in meshes)
            {
                if (mf.sharedMesh == null) continue;
                Gizmos.matrix = lift * root * RelativeTo(mf.transform, foodPrefab.transform);
                Gizmos.DrawWireMesh(mf.sharedMesh);
            }
            Gizmos.matrix = Matrix4x4.identity;
        }
    }

    // child's local matrix relative to the prefab root (root's own scale is applied separately)
    private static Matrix4x4 RelativeTo(Transform child, Transform root)
    {
        Matrix4x4 m = Matrix4x4.identity;
        for (Transform t = child; t != null && t != root; t = t.parent)
            m = Matrix4x4.TRS(t.localPosition, t.localRotation, t.localScale) * m;
        return m;
    }
#endif

    private void Fill(Transform slot)
    {
        GameObject item = Instantiate(foodPrefab, slot);
        item.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        if (item.TryGetComponent(out Rigidbody rb)) rb.isKinematic = true;   // stay on the shelf until picked up

        // the food's pivot may be in its middle: lift it so its BOTTOM sits on the slot (not half inside the shelf)
        Renderer[] renderers = item.GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            float bottom = renderers[0].bounds.min.y;
            foreach (Renderer r in renderers) bottom = Mathf.Min(bottom, r.bounds.min.y);
            item.transform.position += Vector3.up * (slot.position.y - bottom);
        }
    }
}
