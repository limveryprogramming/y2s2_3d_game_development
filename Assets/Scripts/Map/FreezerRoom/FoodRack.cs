using System.Collections.Generic;
using UnityEngine;

// summary
// A rack in the FreezerRoom that holds food (raw chicken) for the player to take.
// Put it on the rack. Make one empty child per shelf spot and drag them into Slots,
// then drag the food prefab (e.g. Raw Chicken Wing Prefab) into Food Prefab.
//
// - The FreezerRoom only has chicken: every slot gets Food Prefab, nothing else (no Night Menu food).
// - GetFood is finished once the paper bag is full (5 chicken, ObjectiveOnBagFilled),
//   the Kitchen shows its chicken only after that (KitchenManager > Freezer Foods).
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

    // racks in the loaded scenes (the paper bag asks them what must go in)
    private static readonly List<FoodRack> active = new List<FoodRack>();

    // what tonight needs from this rack, one entry per dish (2 chicken dishes = chicken twice)
    private readonly List<FoodData> needed = new List<FoodData>();

    // the food put on each shelf spot (same index as placedSlots), to know what the player already took
    private readonly List<GameObject> placed = new List<GameObject>();
    private readonly List<Transform> placedSlots = new List<Transform>();

    // true once every rack has filled its slots (Start ran)
    private bool filled;

    // ---------- "did the player take everything?" (all racks in the loaded scenes) ----------

    // food placed on all racks tonight
    public static int TotalFood()
    {
        int total = 0;
        foreach (FoodRack rack in active) total += rack.placed.Count;
        return total;
    }

    // food still lying on the racks (not picked up, not stored in the bag)
    public static int FoodLeft()
    {
        int left = 0;
        foreach (FoodRack rack in active) left += rack.CountLeft();
        return left;
    }

    // true when there are racks with food and the player took every piece of it
    public static bool AllTaken()
    {
        if (active.Count == 0) return false;
        foreach (FoodRack rack in active) if (!rack.filled) return false;
        return TotalFood() > 0 && FoodLeft() == 0;
    }

    public static bool AnyRack { get { return active.Count > 0; } }

    // A piece is taken once it is destroyed (stored in the bag) or no longer sits under its slot (picked up).
    // Note: Destroy() is applied at the end of the frame, so a piece stored this frame counts from the next frame.
    private int CountLeft()
    {
        int left = 0;
        for (int i = 0; i < placed.Count; i++)
        {
            if (placed[i] != null && placed[i].transform.parent == placedSlots[i]) left++;
        }
        return left;
    }

    // What the paper bag must hold tonight (repeats = that many). Racks share one menu, so the
    // biggest count of each food over all racks is used, not the sum.
    public static List<FoodData> RequiredFoods()
    {
        List<FoodData> result = new List<FoodData>();
        foreach (FoodRack rack in active)
        {
            foreach (FoodData f in rack.needed)
            {
                if (f == null) continue;
                int want = rack.needed.FindAll(x => x == f).Count;
                int have = result.FindAll(x => x == f).Count;
                for (int i = have; i < want; i++) result.Add(f);
            }
        }
        return result;
    }

    private void OnEnable()
    {
        if (!active.Contains(this)) active.Add(this);
    }

    private void OnDisable()
    {
        active.Remove(this);
    }

    private void Start()
    {
        List<GameObject> prefabs = TonightsPrefabs();
        if (prefabs.Count == 0)
        {
            Debug.LogWarning(name + ": FoodRack needs a Food Prefab with a FoodScript, nothing was placed.", this);
            filled = true;
            return;
        }

        foreach (GameObject p in prefabs) needed.Add(p.GetComponent<FoodScript>().foodData);

        int next = 0;
        foreach (Transform slot in slots)
        {
            if (slot == null) continue;

            // food placed by hand under the slot also has to be taken
            if (slot.childCount > 0)
            {
                Remember(slot.GetChild(0).gameObject, slot);
                continue;
            }

            Remember(Fill(slot, prefabs[next % prefabs.Count]), slot);
            next++;
        }
        filled = true;
    }

    private void Remember(GameObject item, Transform slot)
    {
        placed.Add(item);
        placedSlots.Add(slot);
    }

    // The FreezerRoom only holds chicken: always Food Prefab
    private List<GameObject> TonightsPrefabs()
    {
        List<GameObject> result = new List<GameObject>();
        if (foodPrefab != null && foodPrefab.TryGetComponent<FoodScript>(out _)) result.Add(foodPrefab);
        return result;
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

    private GameObject Fill(Transform slot, GameObject prefab)
    {
        GameObject item = Instantiate(prefab, slot);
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
        return item;
    }
}
