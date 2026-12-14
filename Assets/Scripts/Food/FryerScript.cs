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
// 5. Taking food out before it is done keeps its frying progress: putting the same piece back continues the timer.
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
        public RecipeData recipe;
        public float timer;
    }

    private List<CookingSlot> cookingItems = new List<CookingSlot>();
    private List<GameObject> foodInOil = new List<GameObject>();
    private readonly Dictionary<GameObject, HashSet<Collider>> oilCollidersByFood = new Dictionary<GameObject, HashSet<Collider>>();
    private readonly HashSet<GameObject> freshlyFriedItems = new HashSet<GameObject>();
    // frying progress of food taken out before it was done (food -> seconds already fried for that recipe)
    private readonly Dictionary<GameObject, (RecipeData recipe, float timer)> savedProgress = new Dictionary<GameObject, (RecipeData recipe, float timer)>();
    private Collider oilTrigger;
    private int foodLayerMask;
    private float lastRejectTime = -10f;

    public bool HasOil { get; private set; }
    public bool IsOn { get; private set; }
    public bool HasCookingFood { get { return cookingItems.Count > 0; } }

    public string DisplayName
    {
        get { return string.IsNullOrEmpty(displayName) ? "Fryer" : displayName; }
    }

    // ---------- events (KeyKey & VFX listen to them) ----------
    public event Action<RecipeData> Cooked;     // a normal recipe finished frying
    public event Action<RecipeData> Burnt;      // a recipe with Is Burnt finished (the food got burnt)
    public event Action DryFired;               // turned on with no oil
    public event Action OilPoured;
    public event Action<bool> PowerChanged;     // true = on
    public event Action<Vector3, float> OilSplashed;        // (world surface position, impact speed)
    public event Action<GameObject> FriedFoodRemoved;       // freshly fried item taken out of the oil
    public event Action<FoodData> Rejected;                 // unbattered / invalid food dropped into the fryer

    void Awake()
    {
        foodLayerMask = 1 << LayerMask.NameToLayer("Interactables");
        oilTrigger = GetComponent<Collider>();
        if (oilVisual == null) oilVisual = GetComponent<Renderer>();

        Transform root = transform.parent != null ? transform.parent : transform;
        if (root.GetComponentInChildren<FryerAudio>(true) == null)
        {
            gameObject.AddComponent<FryerAudio>();
        }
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
        IsOn = false;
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

    /// <summary>
    /// Computes a clean drop point just above either the left or right oil vat based on where the player is aiming.
    /// </summary>
    public Vector3 GetVatDropPosition(Vector3 aimWorldPoint)
    {
        Vector3 localAim = transform.InverseTransformPoint(aimWorldPoint);
        float targetLocalX = Mathf.Clamp(localAim.x, -0.18f, 0.18f);
        float targetLocalZ = localAim.z < 0f ? -0.26f : 0.26f;
        return transform.TransformPoint(new Vector3(targetLocalX, 0.62f, targetLocalZ));
    }

    private void RefreshVisuals()
    {
        if (oilVisual != null) oilVisual.enabled = HasOil;
        if (fireEffect != null) fireEffect.SetActive(IsOn && HasOil);
    }

    // ---------- cooking ----------

    private void SetFoodExcludeMask(GameObject foodRoot, bool exclude)
    {
        if (foodRoot == null) return;
        foreach (Collider col in foodRoot.GetComponentsInChildren<Collider>())
        {
            if (exclude) col.excludeLayers |= foodLayerMask;
            else col.excludeLayers &= ~foodLayerMask;
        }
    }

    private static bool HasAnyColliderEnabled(GameObject foodRoot)
    {
        if (foodRoot == null) return false;
        Collider[] cols = foodRoot.GetComponentsInChildren<Collider>();
        for (int i = 0; i < cols.Length; i++)
        {
            if (cols[i].enabled) return true;
        }
        return false;
    }

    void Update()
    {
        // Restore food-vs-food collision if a piece is picked up (all colliders disabled)
        for (int i = foodInOil.Count - 1; i >= 0; i--)
        {
            GameObject foodObj = foodInOil[i];

            if (foodObj == null)
            {
                if (!ReferenceEquals(foodObj, null)) oilCollidersByFood.Remove(foodObj);
                foodInOil.RemoveAt(i);
                continue;
            }

            if (!HasAnyColliderEnabled(foodObj))
            {
                SetFoodExcludeMask(foodObj, false);
                oilCollidersByFood.Remove(foodObj);
                foodInOil.RemoveAt(i);
                NotifyIfFreshlyFried(foodObj);
            }
        }

        bool cooking = IsOn && HasOil;

        // Update active cooking timers
        for (int i = cookingItems.Count - 1; i >= 0; i--)
        {
            CookingSlot slot = cookingItems[i];

            if (slot.foodObj == null || !HasAnyColliderEnabled(slot.foodObj))
            {
                SaveProgress(slot);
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
        FoodScript foodItem = other.GetComponentInParent<FoodScript>();
        if (foodItem == null) return;

        GameObject foodRoot = foodItem.gameObject;
        if (!oilCollidersByFood.TryGetValue(foodRoot, out HashSet<Collider> cols))
        {
            cols = new HashSet<Collider>();
            oilCollidersByFood[foodRoot] = cols;
        }
        cols.Add(other);

        // Ignore other Interactables while inside the oil (including already-cooked/overcooked food)
        bool isNewEntry = !foodInOil.Contains(foodRoot);
        if (isNewEntry)
        {
            SetFoodExcludeMask(foodRoot, true);
            foodInOil.Add(foodRoot);

            FriedOilDripVfx existingDrip = foodRoot.GetComponentInChildren<FriedOilDripVfx>();
            if (existingDrip != null) existingDrip.StopDripping();

            if (HasOil)
            {
                Vector3 splashPos = other.bounds.center;
                if (oilTrigger != null)
                {
                    Bounds ob = oilTrigger.bounds;
                    splashPos = new Vector3(
                        Mathf.Clamp(splashPos.x, ob.min.x, ob.max.x),
                        ob.max.y,
                        Mathf.Clamp(splashPos.z, ob.min.z, ob.max.z));
                }
                float impactSpeed = other.attachedRigidbody != null ? other.attachedRigidbody.linearVelocity.magnitude : 1f;
                OilSplashed?.Invoke(splashPos, impactSpeed);
            }
        }

        if (IsAlreadyTracking(foodRoot)) return;

        RecipeData matchedRecipe = FindMatchingRecipe(foodItem.foodData);
        if (matchedRecipe == null)
        {
            // Only reject newly entered items (never freshly spawned outputs from FinishCooking, which are pre-added to foodInOil)
            if (isNewEntry && foodItem.foodData != null && Time.time - lastRejectTime >= 0.5f)
            {
                lastRejectTime = Time.time;
                Rejected?.Invoke(foodItem.foodData);
            }
            return;
        }

        // put back after being taken out early: continue where it stopped
        float startTimer = 0f;
        if (savedProgress.TryGetValue(foodRoot, out var saved))
        {
            if (saved.recipe == matchedRecipe) startTimer = saved.timer;
            savedProgress.Remove(foodRoot);
        }

        cookingItems.Add(new CookingSlot
        {
            foodObj = foodRoot,
            recipe = matchedRecipe,
            timer = startTimer
        });
    }

    private void OnTriggerExit(Collider other)
    {
        FoodScript foodItem = other.GetComponentInParent<FoodScript>();
        GameObject foodRoot = foodItem != null ? foodItem.gameObject : other.gameObject;

        if (oilCollidersByFood.TryGetValue(foodRoot, out HashSet<Collider> cols))
        {
            cols.Remove(other);
            cols.RemoveWhere(c => c == null || !c.enabled);
            if (cols.Count > 0) return;
            oilCollidersByFood.Remove(foodRoot);
        }

        if (foodInOil.Remove(foodRoot))
        {
            SetFoodExcludeMask(foodRoot, false);
            NotifyIfFreshlyFried(foodRoot);
        }

        for (int i = cookingItems.Count - 1; i >= 0; i--)
        {
            if (cookingItems[i].foodObj == foodRoot)
            {
                SaveProgress(cookingItems[i]);
                cookingItems.RemoveAt(i);
                break;
            }
        }
    }

    private void FinishCooking(int index)
    {
        CookingSlot slot = cookingItems[index];
        if (slot.recipe == null || slot.recipe.outputFood == null || slot.recipe.outputFood.prefab == null)
        {
            string recipeName = slot.recipe != null ? slot.recipe.name : "(null)";
            Debug.LogError($"[{DisplayName}] Cannot finish recipe '{recipeName}': outputFood or its prefab is missing!", this);
            cookingItems.RemoveAt(index);
            return;
        }

        Vector3 spawnPos = slot.foodObj.transform.position;
        Quaternion spawnRot = slot.foodObj.transform.rotation;

        freshlyFriedItems.Remove(slot.foodObj);
        foodInOil.Remove(slot.foodObj);
        oilCollidersByFood.Remove(slot.foodObj);
        cookingItems.RemoveAt(index);
        slot.foodObj.SetActive(false);
        Destroy(slot.foodObj);

        GameObject cookedFood = Instantiate(slot.recipe.outputFood.prefab, spawnPos, spawnRot);

        // Apply immediately so the newly spawned piece doesn't bump neighboring food for 1 frame
        SetFoodExcludeMask(cookedFood, true);
        foodInOil.Add(cookedFood);

        if (!slot.recipe.isBurnt)
        {
            freshlyFriedItems.Add(cookedFood);
        }

        if (slot.recipe.isBurnt) Burnt?.Invoke(slot.recipe);
        else Cooked?.Invoke(slot.recipe);
    }

    // remember how long this piece already fried, so putting it back continues the timer
    private void SaveProgress(CookingSlot slot)
    {
        if (slot == null || slot.foodObj == null || slot.recipe == null || slot.timer <= 0f) return;
        savedProgress[slot.foodObj] = (slot.recipe, slot.timer);

        var stale = new List<GameObject>();
        foreach (GameObject key in savedProgress.Keys)
        {
            if (key == null) stale.Add(key);
        }
        foreach (GameObject key in stale) savedProgress.Remove(key);
    }

    private void NotifyIfFreshlyFried(GameObject foodObj)
    {
        if (foodObj == null) return;
        if (freshlyFriedItems.Remove(foodObj))
        {
            FriedFoodRemoved?.Invoke(foodObj);
        }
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
        if (validRecipes == null || inputData == null) return null;

        foreach (RecipeData recipe in validRecipes)
        {
            if (recipe == null) continue;
            if (recipe.inputFood == inputData &&
                (recipe.requiredSeasonings == null || recipe.requiredSeasonings.Count == 0))
            {
                return recipe;
            }
        }
        return null;
    }
}
