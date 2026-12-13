using System;
using System.Collections.Generic;
using UnityEngine;

public class FoodInteractablesScript : MonoBehaviour
{
    [Serializable]
    public struct SeasoningVisual
    {
        public FoodData seasoning;
        public GameObject visualObject;
    }

    private GameObject food;
    private RecipeData currentRecipe;
    private float cookTimer;
    private bool isCarried;
    private bool isReceivingFood;
    private float lastRejectTime = -10f;
    private List<FoodData> currentSeasoning = new List<FoodData>();
    private List<GameObject> itemsInBowl = new List<GameObject>();
    private readonly Dictionary<GameObject, HashSet<Collider>> bowlCollidersByFood = new Dictionary<GameObject, HashSet<Collider>>();

    public float dropDistance = 0.12f; // Height inside the bowl when placing food via hold-click
    public RecipeData[] validRecipes;
    public SeasoningVisual[] seasoningVisuals;

    [Tooltip("When ticked, any food can be placed or dropped inside without being rejected (e.g. a Bowl).")]
    public bool canHoldAnyFood = true;

    [Header("Tweening")]
    public float placeTweenDuration = 0.18f;
    public float placeArcHeight = 0.10f;

    [Tooltip("Name shown in KeyKey's tips (e.g. Bowl, Grill). Empty = the GameObject's name.")]
    [SerializeField] private string displayName;

    public string DisplayName
    {
        get { return string.IsNullOrEmpty(displayName) ? gameObject.name : displayName; }
    }

    public bool CanCook(RecipeData recipe)
    {
        if (validRecipes == null) return false;
        foreach (RecipeData r in validRecipes)
        {
            if (r == recipe) return true;
        }
        return false;
    }

    public event Action<RecipeData> Cooked;
    public event Action<RecipeData> Burnt;
    public event Action<FoodData> Rejected;
    public event Action<FoodInteractablesScript, FoodData> SeasoningAdded;
    public event Action<FoodData> FoodPlaced;
    public event Action BowlCleared;

    public IReadOnlyList<FoodData> Seasonings
    {
        get { return currentSeasoning; }
    }

    public bool IsCooking => food != null && currentRecipe != null;
    public float CurrentRecipeCookTime => currentRecipe != null ? currentRecipe.cookTime : 0f;

    private void Awake()
    {
        if (GetComponentInChildren<BowlAudio>(true) == null && GetComponentInParent<BowlAudio>() == null)
        {
            gameObject.AddComponent<BowlAudio>();
        }
    }

    void Start()
    {
        HideAllSeasoningVisuals();
    }

    private static bool HasAnyColliderEnabled(GameObject go)
    {
        if (go == null) return false;
        Collider[] cols = go.GetComponentsInChildren<Collider>();
        for (int i = 0; i < cols.Length; i++)
        {
            if (cols[i].enabled) return true;
        }
        return false;
    }

    private static void SetFoodLayer(GameObject go, int layer)
    {
        if (go == null) return;
        go.layer = layer;
        foreach (Collider col in go.GetComponentsInChildren<Collider>())
        {
            col.gameObject.layer = layer;
        }
    }

    void Update()
    {
        if (!isCarried)
        {
            // Remove items that were destroyed or picked up (all colliders disabled)
            for (int i = itemsInBowl.Count - 1; i >= 0; i--)
            {
                GameObject item = itemsInBowl[i];
                if (item == null || !HasAnyColliderEnabled(item))
                {
                    if (item == food)
                    {
                        ClearCurrentFood();
                    }
                    if (!ReferenceEquals(item, null)) bowlCollidersByFood.Remove(item);
                    itemsInBowl.RemoveAt(i);
                }
            }

            if (!isReceivingFood && food != null && !HasAnyColliderEnabled(food))
            {
                ClearCurrentFood();
            }
        }

        if (food != null && currentRecipe != null)
        {
            cookTimer += Time.deltaTime;

            if (cookTimer >= currentRecipe.cookTime)
            {
                FinishCooking();
            }
        }
    }

    // Detects food physically thrown or dropped into the bowl trigger
    private void OnTriggerEnter(Collider other)
    {
        if (isCarried) return;
        FoodScript foodItem = other.GetComponentInParent<FoodScript>();
        if (foodItem == null || foodItem.foodData == null) return;

        // Seasoning containers are added by hold-click (HandFood), not by tossing the bottle in
        if (foodItem.foodData.category == FoodCategory.Seasoning) return;

        GameObject foodRoot = foodItem.gameObject;
        if (!bowlCollidersByFood.TryGetValue(foodRoot, out HashSet<Collider> cols))
        {
            cols = new HashSet<Collider>();
            bowlCollidersByFood[foodRoot] = cols;
        }
        cols.Add(other);

        if (itemsInBowl.Contains(foodRoot)) return;
        itemsInBowl.Add(foodRoot);
        FoodPlaced?.Invoke(foodItem.foodData);

        if (food != null) return;

        RecipeData matchedRecipe = FindMatchingRecipe(foodItem.foodData);
        if (matchedRecipe == null)
        {
            if (!canHoldAnyFood && Time.time - lastRejectTime >= 0.5f)
            {
                lastRejectTime = Time.time;
                Rejected?.Invoke(foodItem.foodData);
            }
            return;
        }

        food = foodRoot;
        currentRecipe = matchedRecipe;
        cookTimer = 0f;
    }

    private void OnTriggerExit(Collider other)
    {
        if (isCarried) return;

        FoodScript foodItem = other.GetComponentInParent<FoodScript>();
        GameObject foodRoot = foodItem != null ? foodItem.gameObject : other.gameObject;

        if (bowlCollidersByFood.TryGetValue(foodRoot, out HashSet<Collider> cols))
        {
            cols.Remove(other);
            cols.RemoveWhere(c => c == null || !c.enabled);
            if (cols.Count > 0) return;
            bowlCollidersByFood.Remove(foodRoot);
        }

        itemsInBowl.Remove(foodRoot);

        if (foodRoot == food)
        {
            ClearCurrentFood();
        }
    }

    // Handles hold-clicking Flour/Seasoning or Food onto the bowl
    public bool HandFood(GameObject passedFood)
    {
        if (!passedFood.TryGetComponent(out FoodScript foodItem)) return false;
        if (foodItem.foodData == null) return false;

        if (foodItem.foodData.category == FoodCategory.Seasoning)
        {
            if (food != null && (currentRecipe != null || isReceivingFood)) return false;

            if (!CanHoldSeasonings())
            {
                Rejected?.Invoke(foodItem.foodData);
                return false;
            }

            currentSeasoning.Add(foodItem.foodData);
            Debug.Log($"Added {foodItem.foodData.foodName}. Total seasonings in bowl: {currentSeasoning.Count}");

            ShowSeasoningVisual(foodItem.foodData);
            SeasoningAdded?.Invoke(this, foodItem.foodData);

            // If food was already resting in the bowl before batter was finished, start battering it now
            TryStartCookingItemInBowl();
            return false;
        }

        if (isReceivingFood || (food != null && currentRecipe != null)) return false;

        RecipeData matchedRecipe = FindMatchingRecipe(foodItem.foodData);
        if (matchedRecipe == null && !canHoldAnyFood)
        {
            Rejected?.Invoke(foodItem.foodData);
            return false;
        }

        SimpleTween.Cancel(passedFood);
        foreach (Collider col in passedFood.GetComponentsInChildren<Collider>()) col.enabled = false;
        if (passedFood.TryGetComponent(out Rigidbody rb)) rb.isKinematic = true;
        SetFoodLayer(passedFood, LayerMask.NameToLayer("Ignore Raycast"));
        passedFood.transform.SetParent(transform, true);

        food = passedFood;
        currentRecipe = null;
        cookTimer = 0f;
        isReceivingFood = true;

        SimpleTween.TweenLocal(
            passedFood,
            new Vector3(0.0f, dropDistance, 0.0f),
            passedFood.transform.localRotation,
            placeTweenDuration,
            placeArcHeight,
            () =>
            {
                if (this == null || passedFood == null || food != passedFood) return;
                isReceivingFood = false;
                FinishPlacingFood(passedFood, matchedRecipe);
            });

        return true;
    }

    private void FinishPlacingFood(GameObject passedFood, RecipeData matchedRecipe)
    {
        if (!itemsInBowl.Contains(passedFood))
        {
            itemsInBowl.Add(passedFood);
            if (passedFood.TryGetComponent(out FoodScript placedFood)) FoodPlaced?.Invoke(placedFood.foodData);
        }

        if (!isCarried)
        {
            passedFood.transform.SetParent(null, true);
            SetFoodLayer(passedFood, LayerMask.NameToLayer("Interactables"));
            foreach (Collider c in passedFood.GetComponentsInChildren<Collider>()) c.enabled = true;

            if (passedFood.TryGetComponent(out Rigidbody rb))
            {
                rb.isKinematic = false;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
        }
        else
        {
            passedFood.transform.SetParent(transform, true);
            SetFoodLayer(passedFood, LayerMask.NameToLayer("Ignore Raycast"));
            foreach (Collider c in passedFood.GetComponentsInChildren<Collider>()) c.enabled = false;
            if (passedFood.TryGetComponent(out Rigidbody rb)) rb.isKinematic = true;
        }

        if (matchedRecipe == null && passedFood.TryGetComponent(out FoodScript fs) && fs.foodData != null)
        {
            matchedRecipe = FindMatchingRecipe(fs.foodData);
        }

        if (matchedRecipe != null)
        {
            food = passedFood;
            currentRecipe = matchedRecipe;
            cookTimer = 0f;
        }
        else
        {
            food = null;
            currentRecipe = null;
            cookTimer = 0f;
        }
    }

    // Called by PlayerCameraPointerScript BEFORE moving the bowl to holdPoint, and AFTER moving it on drop
    public void SetCarried(bool carried, int targetLayer)
    {
        isCarried = carried;
        if (carried) bowlCollidersByFood.Clear();

        for (int i = itemsInBowl.Count - 1; i >= 0; i--)
        {
            GameObject item = itemsInBowl[i];
            if (item == null)
            {
                if (!ReferenceEquals(item, null)) bowlCollidersByFood.Remove(item);
                itemsInBowl.RemoveAt(i);
                continue;
            }

            foreach (Collider c in item.GetComponentsInChildren<Collider>()) c.enabled = !carried;
            SetFoodLayer(item, targetLayer);

            if (item.TryGetComponent(out Rigidbody rb))
            {
                rb.isKinematic = carried;
                if (!carried)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
            }

            item.transform.SetParent(carried ? transform : null, true);
        }
    }

    public void ClearBowl()
    {
        if (currentSeasoning.Count == 0) return;

        currentSeasoning.Clear();
        HideAllSeasoningVisuals();
        BowlCleared?.Invoke();
        Debug.Log("Bowl dumped!");
    }

    private void ShowSeasoningVisual(FoodData seasoning)
    {
        if (seasoningVisuals == null) return;
        foreach (SeasoningVisual sv in seasoningVisuals)
        {
            if (sv.seasoning == seasoning && sv.visualObject != null)
            {
                sv.visualObject.SetActive(true);
            }
        }
    }

    private void HideAllSeasoningVisuals()
    {
        if (seasoningVisuals == null) return;
        foreach (SeasoningVisual sv in seasoningVisuals)
        {
            if (sv.visualObject != null)
            {
                sv.visualObject.SetActive(false);
            }
        }
    }

    private void ClearCurrentFood()
    {
        food = null;
        currentRecipe = null;
        cookTimer = 0f;
        isReceivingFood = false;
    }

    private void TryStartCookingItemInBowl()
    {
        if (food != null) return;

        foreach (GameObject item in itemsInBowl)
        {
            if (item == null || !item.TryGetComponent(out FoodScript foodItem)) continue;

            RecipeData matched = FindMatchingRecipe(foodItem.foodData);
            if (matched != null)
            {
                food = item;
                currentRecipe = matched;
                cookTimer = 0f;
                return;
            }
        }
    }

    private bool CanHoldSeasonings()
    {
        foreach (RecipeData recipe in validRecipes)
        {
            if (recipe.requiredSeasonings.Count > 0)
            {
                return true;
            }
        }
        return false;
    }

    private RecipeData FindMatchingRecipe(FoodData inputData)
    {
        if (validRecipes == null || inputData == null) return null;

        foreach (RecipeData recipe in validRecipes)
        {
            if (recipe == null) continue;
            if (recipe.inputFood == inputData && SeasoningsMatch(recipe.requiredSeasonings))
            {
                return recipe;
            }
        }
        return null;
    }

    private bool SeasoningsMatch(List<FoodData> required)
    {
        if (currentSeasoning.Count != required.Count) return false;

        List<FoodData> tempSeasonings = new List<FoodData>(currentSeasoning);
        foreach (FoodData req in required)
        {
            if (!tempSeasonings.Remove(req))
            {
                return false;
            }
        }
        return true;
    }

    private void FinishCooking()
    {
        if (currentRecipe == null || currentRecipe.outputFood == null || currentRecipe.outputFood.prefab == null)
        {
            string recipeName = currentRecipe != null ? currentRecipe.name : "(null)";
            Debug.LogError($"[{DisplayName}] Cannot finish recipe '{recipeName}': outputFood or its prefab is missing!", this);
            currentRecipe = null;
            cookTimer = 0f;
            return;
        }

        Vector3 spawnPos = food.transform.position;
        Quaternion spawnRot = food.transform.rotation;
        RecipeData finished = currentRecipe;

        itemsInBowl.Remove(food);
        bowlCollidersByFood.Remove(food);
        food.SetActive(false);
        Destroy(food);

        GameObject newFood = Instantiate(finished.outputFood.prefab, spawnPos, spawnRot, isCarried ? transform : null);
        food = newFood;

        // Register immediately so OnTriggerEnter doesn't treat the finished food as a wrong ingredient
        itemsInBowl.Add(newFood);

        if (isCarried)
        {
            foreach (Collider c in newFood.GetComponentsInChildren<Collider>()) c.enabled = false;
            if (newFood.TryGetComponent(out Rigidbody rb)) rb.isKinematic = true;
            SetFoodLayer(newFood, LayerMask.NameToLayer("Ignore Raycast"));
        }

        if (finished.requiredSeasonings.Count > 0)
        {
            ClearBowl();
        }

        if (finished.isBurnt) Burnt?.Invoke(finished);
        else Cooked?.Invoke(finished);

        currentRecipe = FindMatchingRecipe(finished.outputFood);
        cookTimer = 0f;
        if (currentRecipe == null)
        {
            food = null;
        }
    }
}