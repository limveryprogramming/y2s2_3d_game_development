using System;
using System.Collections.Generic;
using UnityEngine;

// summary
// The fryer. Put it on the "Oil" trigger inside the Fryer Prefab.
//
// 1. The fryer starts EMPTY (no oil) and OFF.
// 2. Hold the oil bottle (OilBottleScript) and hold left-click on the fryer -> oil is poured in.
// 3. Empty hand, hold left-click on the fryer -> the fire turns on / off.
//    Turning it on with NO oil -> DryFired (KeyKey's anger goes straight to max and it chases the player).
// 4. Food only cooks while the fire is on AND there is oil.
//    A recipe with "Is Burnt" ticked (e.g. Overcook Chicken) fires Burnt instead of Cooked.
public class FryerScript : MonoBehaviour
{
    public RecipeData[] validRecipes;

    [Tooltip("Name shown in KeyKey's tips. Empty = Fryer.")]
    [SerializeField] private string displayName = "Fryer";

    [Header("Oil / fire")]
    [Tooltip("Ticked = the fryer already has oil when the scene starts (for testing).")]
    [SerializeField] private bool startWithOil = false;

    [Tooltip("Shown only while there is oil. Empty = this object's own renderer (the oil surface).")]
    [SerializeField] private Renderer oilVisual;

    [Tooltip("Optional: turned on while the fire is on (flame / heat particles).")]
    [SerializeField] private GameObject fireEffect;

    [Tooltip("Optional: turned on when the fryer is turned on without oil (smoke).")]
    [SerializeField] private GameObject dryFireEffect;

    private class CookingSlot
    {
        public GameObject foodObj;
        public Collider foodCol;
        public RecipeData recipe;
        public float timer;
    }

    private List<CookingSlot> cookingItems = new List<CookingSlot>();
    private List<Collider> foodInOil = new List<Collider>();
    private int foodLayerMask;

    public bool HasOil { get; private set; }
    public bool IsOn { get; private set; }

    public string DisplayName
    {
        get { return string.IsNullOrEmpty(displayName) ? "Fryer" : displayName; }
    }

    // ---------- events (KeyKey listens to them) ----------
    public event Action<RecipeData> Cooked;     // a normal recipe finished frying
    public event Action<RecipeData> Burnt;      // a recipe with Is Burnt finished (the food got burnt)
    public event Action DryFired;               // turned on with no oil
    public event Action OilPoured;
    public event Action<bool> PowerChanged;     // true = on

    void Awake()
    {
        foodLayerMask = 1 << LayerMask.NameToLayer("Interactables");
        if (oilVisual == null) oilVisual = GetComponent<Renderer>();
    }

    void Start()
    {
        HasOil = startWithOil;
        IsOn = false;
        RefreshVisuals();
    }

    // true if this fryer can cook the recipe (used by KeyKey's tips)
    public bool CanCook(RecipeData recipe)
    {
        if (validRecipes == null) return false;
        foreach (RecipeData r in validRecipes)
        {
            if (r == recipe) return true;
        }
        return false;
    }

    // every collider of every fryer (the walls are siblings of the Oil object, so they cannot find it by themselves)
    private static readonly Dictionary<Collider, FryerScript> partsToFryer = new Dictionary<Collider, FryerScript>();
    private Collider[] parts;

    // Finds the fryer that a raycast hit belongs to, or null.
    public static FryerScript FindFrom(Collider col)
    {
        if (col == null) return null;
        return partsToFryer.TryGetValue(col, out FryerScript fryer) ? fryer : null;
    }

    void OnEnable()
    {
        // the Fryer Prefab root = this object's parent; all its colliders count as "the fryer"
        Transform root = transform.parent != null ? transform.parent : transform;
        parts = root.GetComponentsInChildren<Collider>(true);
        foreach (Collider c in parts) partsToFryer[c] = this;
    }

    void OnDisable()
    {
        if (parts == null) return;
        foreach (Collider c in parts)
        {
            if (c != null && partsToFryer.TryGetValue(c, out FryerScript f) && f == this) partsToFryer.Remove(c);
        }
    }

    // ---------- player actions ----------

    // the player pours the oil bottle in; returns false if there is already oil
    public bool PourOil()
    {
        if (HasOil) return false;

        HasOil = true;
        if (dryFireEffect != null) dryFireEffect.SetActive(false);
        RefreshVisuals();
        Debug.Log("[Fryer] oil poured in");
        OilPoured?.Invoke();
        return true;
    }

    // the player turns the fire on / off
    public void ToggleFire()
    {
        IsOn = !IsOn;
        Debug.Log("[Fryer] fire " + (IsOn ? "ON" : "OFF") + (HasOil ? "" : " (no oil!)"));

        if (IsOn && !HasOil)
        {
            if (dryFireEffect != null) dryFireEffect.SetActive(true);
            DryFired?.Invoke();
        }
        else if (!IsOn && dryFireEffect != null)
        {
            dryFireEffect.SetActive(false);
        }

        RefreshVisuals();
        PowerChanged?.Invoke(IsOn);
    }

    private void RefreshVisuals()
    {
        if (oilVisual != null) oilVisual.enabled = HasOil;
        if (fireEffect != null) fireEffect.SetActive(IsOn && HasOil);
    }

    // ---------- cooking ----------

    void Update()
    {
        // Restore food-vs-food collision if a piece is picked up (collider disabled)
        for (int i = foodInOil.Count - 1; i >= 0; i--)
        {
            Collider col = foodInOil[i];

            if (col == null)
            {
                foodInOil.RemoveAt(i);
                continue;
            }

            if (!col.enabled)
            {
                col.excludeLayers &= ~foodLayerMask;
                foodInOil.RemoveAt(i);
            }
        }

        bool cooking = IsOn && HasOil;

        // Update active cooking timers
        for (int i = cookingItems.Count - 1; i >= 0; i--)
        {
            CookingSlot slot = cookingItems[i];

            if (slot.foodObj == null || slot.foodCol == null || !slot.foodCol.enabled)
            {
                cookingItems.RemoveAt(i);
                continue;
            }

            if (!cooking) continue;   // food waits in the fryer until the fire is on and there is oil

            slot.timer += Time.deltaTime;

            if (slot.timer >= slot.recipe.cookTime)
            {
                FinishCooking(i);
            }
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.TryGetComponent(out FoodScript foodItem)) return;

        // Ignore other Interactables while inside the oil (including already-cooked/overcooked food)
        if (!foodInOil.Contains(other))
        {
            other.excludeLayers |= foodLayerMask;
            foodInOil.Add(other);
        }

        if (IsAlreadyTracking(other.gameObject)) return;

        RecipeData matchedRecipe = FindMatchingRecipe(foodItem.foodData);
        if (matchedRecipe == null) return;

        cookingItems.Add(new CookingSlot
        {
            foodObj = other.gameObject,
            foodCol = other,
            recipe = matchedRecipe,
            timer = 0f
        });
    }

    private void OnTriggerExit(Collider other)
    {
        if (foodInOil.Remove(other))
        {
            other.excludeLayers &= ~foodLayerMask;
        }

        for (int i = cookingItems.Count - 1; i >= 0; i--)
        {
            if (cookingItems[i].foodObj == other.gameObject)
            {
                cookingItems.RemoveAt(i);
                break;
            }
        }
    }

    private void FinishCooking(int index)
    {
        CookingSlot slot = cookingItems[index];
        Vector3 spawnPos = slot.foodObj.transform.position;
        Quaternion spawnRot = slot.foodObj.transform.rotation;

        foodInOil.Remove(slot.foodCol);
        cookingItems.RemoveAt(index);
        Destroy(slot.foodObj);

        GameObject cookedFood = Instantiate(slot.recipe.outputFood.prefab, spawnPos, spawnRot);

        // Apply immediately so the newly spawned piece doesn't bump neighboring food for 1 frame
        if (cookedFood.TryGetComponent(out Collider newCol))
        {
            newCol.excludeLayers |= foodLayerMask;
            foodInOil.Add(newCol);
        }

        if (slot.recipe.isBurnt) Burnt?.Invoke(slot.recipe);
        else Cooked?.Invoke(slot.recipe);
    }

    private bool IsAlreadyTracking(GameObject foodObj)
    {
        foreach (CookingSlot slot in cookingItems)
        {
            if (slot.foodObj == foodObj) return true;
        }
        return false;
    }

    private RecipeData FindMatchingRecipe(FoodData inputData)
    {
        foreach (RecipeData recipe in validRecipes)
        {
            if (recipe.inputFood == inputData && recipe.requiredSeasonings.Count == 0)
            {
                return recipe;
            }
        }
        return null;
    }
}
