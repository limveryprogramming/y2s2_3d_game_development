using System;
using System.Collections.Generic;
using UnityEngine;

// summary
// A paper bag the player fills with food (raw chicken from the FreezerRoom rack) and carries to the Kitchen.
// Put it on the bag object with a Collider + Rigidbody, tag "Tool", layer "Interactables" (so it can be picked up).
//
// How the player uses it (handled in PlayerCameraPointerScript):
// - Hold left-click on the bag (Kitchen table)     -> it goes to the Hold Point (hidden while food is in the hand)
// - Empty hand + left-click on nothing to pick up  -> the bag is put down where the player looks
// - Only in the FreezerRoom, before GetFood is done, hold left-click on food (ring) -> into the bag
// - After that (Kitchen), empty hand + right-click  -> take one food out of the bag into the hand
//
// The food objects are destroyed when stored; only their FoodData is kept,
// so the bag can be carried to another scene (see HeldFoodCarrier).
public class PaperBag : MonoBehaviour
{
    [SerializeField] private int capacity = 5;

    [Tooltip("Foods allowed in the bag. Empty = any food that is not a seasoning.")]
    [SerializeField] private FoodData[] allowedFoods;

    [Tooltip("Optional: objects shown one by one as the bag fills (e.g. chicken peeking out). Index 0 = 1 item.")]
    [SerializeField] private GameObject[] fillVisuals;

    [Tooltip("Where food appears when taken out. Empty = just above the bag.")]
    [SerializeField] private Transform takeOutPoint;

    private readonly List<FoodData> contents = new List<FoodData>();

    // fires when food goes in or out (count, capacity). UI / sound can listen to it.
    public event Action<int, int> ContentsChanged;

    // same as ContentsChanged but for EVERY bag (bag, count, capacity). Lets scripts listen to a bag
    // that is spawned later, e.g. the bag HeldFoodCarrier brings in from the Kitchen (see ObjectiveOnBagFilled).
    public static event Action<PaperBag, int, int> AnyContentsChanged;

    public int Count { get { return contents.Count; } }
    public int Capacity { get { return capacity; } }
    public bool IsFull { get { return contents.Count >= capacity; } }

    // a copy of what is inside (used to carry the bag to another scene)
    public List<FoodData> Contents { get { return new List<FoodData>(contents); } }

    private void Awake()
    {
        FixBrokenSkinning();
        MakePickupable();
        RefreshVisuals();
    }

    // A skinned model (the plastic bag has bones) whose bone links were lost, e.g. when its parts were copied
    // into Paper Bag Prefab one by one, does not draw at all. The bag never animates, so draw it as a plain mesh.
    private void FixBrokenSkinning()
    {
        foreach (SkinnedMeshRenderer smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (smr.sharedMesh == null || !System.Array.Exists(smr.bones, b => b == null)) continue;

            Mesh mesh = smr.sharedMesh;
            Material[] materials = smr.sharedMaterials;
            GameObject go = smr.gameObject;
            DestroyImmediate(smr);   // immediate: an object can only have one renderer
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = materials;
        }
    }

    // The player can only pick the bag up if THIS object (the one with PaperBag) has tag "Tool",
    // layer "Interactables" (the only layer PlayerCameraPointerScript's ray hits), a Collider and a Rigidbody.
    // A bag model dropped into a scene (e.g. "plastic bag" inside the Map prefab) often has none of that,
    // so it is fixed here at runtime: nothing has to be set up by hand.
    private void MakePickupable()
    {
        gameObject.tag = "Tool";
        int layer = LayerMask.NameToLayer("Interactables");
        if (layer >= 0) gameObject.layer = layer;

        // colliders on the children would catch the ray instead of this object
        foreach (Collider c in GetComponentsInChildren<Collider>())
        {
            if (c.gameObject != gameObject) c.enabled = false;
        }

        if (!TryGetComponent<Collider>(out _))
        {
            BoxCollider box = gameObject.AddComponent<BoxCollider>();
            Renderer[] renderers = GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                Bounds world = renderers[0].bounds;
                foreach (Renderer r in renderers) world.Encapsulate(r.bounds);

                // world box -> this object's local space (8 corners, so rotation / scale are handled)
                Bounds local = new Bounds(transform.InverseTransformPoint(world.center), Vector3.zero);
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = world.center + Vector3.Scale(world.extents,
                        new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    local.Encapsulate(transform.InverseTransformPoint(corner));
                }
                box.center = local.center;
                box.size = local.size;
            }
        }

        if (!TryGetComponent(out Rigidbody rb))
        {
            rb = gameObject.AddComponent<Rigidbody>();
            rb.isKinematic = true;   // stays where it was placed until the player takes it
        }

        if (GetComponentInChildren<Outline>() == null)
        {
            Outline outline = gameObject.AddComponent<Outline>();
            outline.enabled = false;   // PlayerCameraPointerScript switches it on while looking at the bag
        }
    }

    public bool CanStore(GameObject item)
    {
        // food only goes into the bag in the FreezerRoom (Kitchen food is picked up into the hand as usual)
        if (!FreezerNightGate.InFreezerScene) return false;
        if (IsFull || item == null || !item.TryGetComponent(out FoodScript food) || food.foodData == null) return false;
        if (!IsAllowed(food.foodData)) return false;

        // keep room for what tonight's dishes need (e.g. 2 chicken + 1 onion), so a full bag never misses one
        List<FoodData> missing = MissingFoods();
        if (missing.Contains(food.foodData)) return true;
        return capacity - contents.Count - 1 >= missing.Count;
    }

    // food tonight's dishes still need that is not in the bag yet (repeats = that many; empty outside the FreezerRoom)
    public List<FoodData> MissingFoods()
    {
        List<FoodData> missing = FoodRack.RequiredFoods();
        foreach (FoodData f in contents) missing.Remove(f);   // removes one match each
        return missing;
    }

    // Puts the food in the bag and destroys the object. Returns false if it does not fit.
    public bool Store(GameObject item)
    {
        if (!CanStore(item)) return false;

        contents.Add(item.GetComponent<FoodScript>().foodData);
        Destroy(item);
        Changed();
        return true;
    }

    // Spawns the last stored food and removes it from the bag. Returns null if the bag is empty.
    public GameObject TakeOut()
    {
        for (int i = contents.Count - 1; i >= 0; i--)
        {
            FoodData data = contents[i];
            contents.RemoveAt(i);

            if (data.prefab == null)
            {
                Debug.LogWarning(name + ": " + data.name + " has no prefab, it was removed from the bag.", this);
                continue;
            }

            Vector3 pos = takeOutPoint != null ? takeOutPoint.position : transform.position + Vector3.up * 0.3f;
            GameObject item = Instantiate(data.prefab, pos, Quaternion.identity);
            Changed();
            return item;
        }

        Changed();
        return null;
    }

    // Used by HeldFoodCarrier when the bag arrives in a new scene
    public void SetContents(List<FoodData> foods)
    {
        contents.Clear();
        if (foods != null)
        {
            foreach (FoodData f in foods)
            {
                if (f != null && contents.Count < capacity) contents.Add(f);
            }
        }
        Changed();
    }

    private bool IsAllowed(FoodData data)
    {
        if (allowedFoods == null || allowedFoods.Length == 0) return data.category != FoodCategory.Seasoning;

        foreach (FoodData f in allowedFoods)
        {
            if (f == data) return true;
        }
        return false;
    }

    private void Changed()
    {
        RefreshVisuals();
        ContentsChanged?.Invoke(contents.Count, capacity);
        AnyContentsChanged?.Invoke(this, contents.Count, capacity);
    }

    private void RefreshVisuals()
    {
        if (fillVisuals == null) return;
        for (int i = 0; i < fillVisuals.Length; i++)
        {
            if (fillVisuals[i] != null) fillVisuals[i].SetActive(i < contents.Count);
        }
    }
}
