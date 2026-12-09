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
    private Collider foodCol;
    private RecipeData currentRecipe;
    private float cookTimer;
    private bool isCarried;
    private float lastRejectTime = -10f;
    private List<FoodData> currentSeasoning = new List<FoodData>();
    private List<Collider> itemsInBowl = new List<Collider>();

    public float dropDistance = 0.12f; // Height inside the bowl when placing food via hold-click
    public RecipeData[] validRecipes;
    public SeasoningVisual[] seasoningVisuals;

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

    public IReadOnlyList<FoodData> Seasonings
    {
        get { return currentSeasoning; }
    }

    void Start()
    {
        HideAllSeasoningVisuals();
    }

    void Update()
    {
        if (!isCarried)
        {
            // Remove items that were destroyed or picked up (collider disabled)
            for (int i = itemsInBowl.Count - 1; i >= 0; i--)
            {
                Collider col = itemsInBowl[i];
                if (col == null || !col.enabled)
                {
                    if (col != null && col.gameObject == food)
                    {
                        ClearCurrentFood();
                    }
                    itemsInBowl.RemoveAt(i);
                }
            }

            if (food != null && (foodCol == null || !foodCol.enabled))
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
        if (itemsInBowl.Contains(other)) return;
        if (!other.TryGetComponent(out FoodScript foodItem)) return;

        // Seasoning containers are added by hold-click (HandFood), not by tossing the bottle in
        if (foodItem.foodData.category == FoodCategory.Seasoning) return;

        itemsInBowl.Add(other);

        if (food != null) return;

        RecipeData matchedRecipe = FindMatchingRecipe(foodItem.foodData);
        if (matchedRecipe == null)
        {
            if (Time.time - lastRejectTime >= 0.5f)
            {
                lastRejectTime = Time.time;
                Rejected?.Invoke(foodItem.foodData);
            }
            return;
        }

        food = other.gameObject;
        foodCol = other;
        currentRecipe = matchedRecipe;
        cookTimer = 0f;
    }

    private void OnTriggerExit(Collider other)
    {
        if (isCarried) return;

        itemsInBowl.Remove(other);

        if (other.gameObject == food)
        {
            ClearCurrentFood();
        }
    }

    // Handles hold-clicking Flour/Seasoning or Food onto the bowl
    public bool HandFood(GameObject passedFood)
    {
        if (!passedFood.TryGetComponent(out FoodScript foodItem)) return false;

        if (foodItem.foodData.category == FoodCategory.Seasoning)
        {
            if (food != null && currentRecipe != null) return false;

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

        if (food != null) return false;

        RecipeData matchedRecipe = FindMatchingRecipe(foodItem.foodData);
        if (matchedRecipe == null)
        {
            Rejected?.Invoke(foodItem.foodData);
            return false;
        }

        passedFood.transform.SetParent(null);
        passedFood.transform.SetPositionAndRotation(transform.TransformPoint(0.0f, dropDistance, 0.0f), Quaternion.identity);
        passedFood.layer = LayerMask.NameToLayer("Interactables");

        if (passedFood.TryGetComponent(out Collider col))
        {
            col.enabled = true;
            if (!itemsInBowl.Contains(col)) itemsInBowl.Add(col);
            foodCol = col;
        }

        if (passedFood.TryGetComponent(out Rigidbody rb))
        {
            rb.isKinematic = false;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        food = passedFood;
        currentRecipe = matchedRecipe;
        cookTimer = 0f;
        return true;
    }

    // Called by PlayerCameraPointerScript BEFORE moving the bowl to holdPoint, and AFTER moving it on drop
    public void SetCarried(bool carried, int targetLayer)
    {
        isCarried = carried;

        for (int i = itemsInBowl.Count - 1; i >= 0; i--)
        {
            Collider col = itemsInBowl[i];
            if (col == null)
            {
                itemsInBowl.RemoveAt(i);
                continue;
            }

            GameObject item = col.gameObject;
            col.enabled = !carried;
            item.layer = targetLayer;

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
        foodCol = null;
        currentRecipe = null;
        cookTimer = 0f;
    }

    private void TryStartCookingItemInBowl()
    {
        if (food != null) return;

        foreach (Collider col in itemsInBowl)
        {
            if (col == null || !col.TryGetComponent(out FoodScript foodItem)) continue;

            RecipeData matched = FindMatchingRecipe(foodItem.foodData);
            if (matched != null)
            {
                food = col.gameObject;
                foodCol = col;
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
        foreach (RecipeData recipe in validRecipes)
        {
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
        Vector3 spawnPos = food.transform.position;
        Quaternion spawnRot = food.transform.rotation;
        RecipeData finished = currentRecipe;

        itemsInBowl.Remove(foodCol);
        Destroy(food);

        GameObject newFood = Instantiate(finished.outputFood.prefab, spawnPos, spawnRot, isCarried ? transform : null);
        food = newFood;
        foodCol = newFood.GetComponent<Collider>();

        // Register immediately so OnTriggerEnter doesn't treat the finished food as a wrong ingredient
        if (foodCol != null)
        {
            itemsInBowl.Add(foodCol);
        }

        if (isCarried)
        {
            if (foodCol != null) foodCol.enabled = false;
            if (newFood.TryGetComponent(out Rigidbody rb)) rb.isKinematic = true;
            newFood.layer = LayerMask.NameToLayer("Ignore Raycast");
        }

        if (finished.requiredSeasonings.Count > 0)
        {
            ClearBowl();
        }

        if (finished.isBurnt) Burnt?.Invoke(finished);
        else Cooked?.Invoke(finished);

        currentRecipe = FindMatchingRecipe(finished.outputFood);
        cookTimer = 0f;
    }
}