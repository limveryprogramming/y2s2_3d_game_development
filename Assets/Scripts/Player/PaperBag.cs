using System;
using System.Collections.Generic;
using UnityEngine;

// summary
// A paper bag the player fills with food (raw chicken from the FreezerRoom rack) and carries to the Kitchen.
// Put it on the bag object with a Collider + Rigidbody, tag "Tool", layer "Interactables" (so it can be picked up).
//
// How the player uses it (handled in PlayerCameraPointerScript):
// - Holding the bag, hold left-click on food      -> the food goes into the bag
// - Holding food, hold left-click on the bag      -> the food goes into the bag
// - Empty hand, right-click on the bag            -> take one food out into the hand
//
// The food objects are destroyed when stored; only their FoodData is kept,
// so the bag can be carried to another scene (see HeldFoodCarrier).
public class PaperBag : MonoBehaviour
{
    [SerializeField] private int capacity = 8;

    [Tooltip("Foods allowed in the bag. Empty = any food that is not a seasoning.")]
    [SerializeField] private FoodData[] allowedFoods;

    [Tooltip("Optional: objects shown one by one as the bag fills (e.g. chicken peeking out). Index 0 = 1 item.")]
    [SerializeField] private GameObject[] fillVisuals;

    [Tooltip("Where food appears when taken out. Empty = just above the bag.")]
    [SerializeField] private Transform takeOutPoint;

    private readonly List<FoodData> contents = new List<FoodData>();

    // fires when food goes in or out (count, capacity). UI / sound can listen to it.
    public event Action<int, int> ContentsChanged;

    public int Count { get { return contents.Count; } }
    public int Capacity { get { return capacity; } }
    public bool IsFull { get { return contents.Count >= capacity; } }

    // a copy of what is inside (used to carry the bag to another scene)
    public List<FoodData> Contents { get { return new List<FoodData>(contents); } }

    private void Awake()
    {
        RefreshVisuals();
    }

    public bool CanStore(GameObject item)
    {
        if (IsFull || item == null || !item.TryGetComponent(out FoodScript food) || food.foodData == null) return false;
        return IsAllowed(food.foodData);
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
