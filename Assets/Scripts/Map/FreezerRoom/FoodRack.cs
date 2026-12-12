using System.Collections.Generic;
using UnityEngine;

// summary
// A rack in the FreezerRoom that holds food (raw chicken) for the player to take.
// Put it on the rack. Make one empty child per shelf spot and drag them into Slots,
// then drag the food prefab (e.g. Raw Chicken Wing Prefab) into Food Prefab.
//
// - Night Menu set (Assets/Settings/Game/NightMenu): the rack holds TONIGHT's raw food instead,
//   one per dish, repeated along the shelf (Night 3: chicken, chicken, onion, chicken, chicken...).
//   Food Prefab is then only used if the menu has nothing.
//   PaperBag keeps room for what tonight needs (e.g. 2 chicken + 1 onion), so a full bag always has it.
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

    [Tooltip("Optional: tonight's raw food comes from this menu (Assets/Settings/Game/NightMenu). Empty = always Food Prefab.")]
    [SerializeField] private NightMenu nightMenu;

    [Tooltip("Empty child transforms where each food sits on the shelf.")]
    [SerializeField] private Transform[] slots;

    // racks in the loaded scenes (the paper bag asks them what must go in)
    private static readonly List<FoodRack> active = new List<FoodRack>();

    // what tonight needs from this rack, one entry per dish (2 chicken dishes = chicken twice)
    private readonly List<FoodData> needed = new List<FoodData>();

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
            Debug.LogWarning(name + ": FoodRack needs a Food Prefab (or a Night Menu) with a FoodScript, nothing was placed.", this);
            return;
        }

        foreach (GameObject p in prefabs) needed.Add(p.GetComponent<FoodScript>().foodData);

        int next = 0;
        foreach (Transform slot in slots)
        {
            if (slot == null || slot.childCount > 0) continue;
            Fill(slot, prefabs[next % prefabs.Count]);   // kinds take turns along the shelf
            next++;
        }
    }

    // tonight's raw food prefabs from the Night Menu (one per dish), or just Food Prefab
    private List<GameObject> TonightsPrefabs()
    {
        List<GameObject> result = new List<GameObject>();
        if (nightMenu != null)
        {
            foreach (FoodData raw in nightMenu.RawFoodPerDish(GameProgress.CurrentNight))
            {
                if (raw.prefab != null && raw.prefab.TryGetComponent<FoodScript>(out _)) result.Add(raw.prefab);
                else Debug.LogWarning(name + ": " + raw.name + " has no prefab with a FoodScript, it is not put on the rack.", this);
            }
        }
        if (result.Count == 0 && foodPrefab != null && foodPrefab.TryGetComponent<FoodScript>(out _)) result.Add(foodPrefab);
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

    private void Fill(Transform slot, GameObject prefab)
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
    }
}
