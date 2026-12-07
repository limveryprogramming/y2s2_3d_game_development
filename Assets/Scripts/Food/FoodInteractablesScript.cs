using System;
using System.Collections.Generic;
using UnityEngine;

public class FoodInteractablesScript : MonoBehaviour
{
    private GameObject food;
    private RecipeData currentRecipe;
    private float cookTimer;
    private bool isCarried;
    private List<FoodData> currentSeasoning = new List<FoodData>();
    private GameObject flourCube;

    public float dropDistance = 0.6f; // Adjust per prefab so food sits snugly inside the bowl
    public RecipeData[] validRecipes;

    [Tooltip("Name shown in KeyKey's tips (e.g. Bowl, Grill). Empty = the GameObject's name.")]
    [SerializeField] private string displayName;

    public string DisplayName
    {
        get { return string.IsNullOrEmpty(displayName) ? gameObject.name : displayName; }
    }

    // true if this station can cook the recipe
    public bool CanCook(RecipeData recipe)
    {
        if (validRecipes == null) return false;
        foreach (RecipeData r in validRecipes)
        {
            if (r == recipe) return true;
        }
        return false;
    }

    // fires when a recipe finishes cooking (argument = the recipe). Objective / sound / particles listen to it.
    public event Action<RecipeData> Cooked;

    // fires when a recipe with Is Burnt finishes (matches FryerScript so KeyKey can listen here too)
    public event Action<RecipeData> Burnt;

    // fires when the player tries to put food here that does not fit any recipe right now
    // (wrong ingredient, or the seasoning is missing / wrong). KeyKey listens to it.
    public event Action<FoodData> Rejected;

    // fires when a seasoning is put in the bowl (argument = the seasoning). KeyKey checks it is in the recipe.
    public event Action<FoodInteractablesScript, FoodData> SeasoningAdded;

    // the seasonings in the bowl right now
    public IReadOnlyList<FoodData> Seasonings
    {
        get { return currentSeasoning; }
    }

    void Start()
    {
        Transform foundVisual = transform.Find("FlourCube");
        if (foundVisual != null)
        {
            flourCube = foundVisual.gameObject;
        }
    }

    void Update()
    {
        if (food != null && food.transform.parent != transform)
        {
            food = null;
            currentRecipe = null;
            cookTimer = 0f;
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

    public bool HandFood(GameObject passedFood)
    {
        if (food != null) return false;

        if (!passedFood.TryGetComponent(out FoodScript foodItem)) return false;

        if (foodItem.foodData.category == FoodCategory.Seasoning)
        {
            if (!CanHoldSeasonings())
            {
                Rejected?.Invoke(foodItem.foodData);
                return false;
            }

            currentSeasoning.Add(foodItem.foodData);
            Debug.Log($"Added {foodItem.foodData.foodName}. Total seasonings in bowl: {currentSeasoning.Count}");

            if (flourCube != null)
            {
                flourCube.SetActive(true);
            }

            SeasoningAdded?.Invoke(this, foodItem.foodData);

            // Future option: check for a batter mix recipe here later

            return false;
        }

        RecipeData matchedRecipe = FindMatchingRecipe(foodItem.foodData);
        if (matchedRecipe == null)
        {
            Rejected?.Invoke(foodItem.foodData);
            return false;
        }

        if (passedFood.TryGetComponent(out Collider col)) col.enabled = true;
        if (passedFood.TryGetComponent(out Rigidbody rb)) rb.isKinematic = true; // Locks food to the bowl so it moves with it
        passedFood.layer = LayerMask.NameToLayer("Interactables");
        passedFood.transform.SetParent(transform);
        passedFood.transform.SetLocalPositionAndRotation(new Vector3(0.0f, dropDistance, 0.0f), Quaternion.identity);

        food = passedFood;
        currentRecipe = matchedRecipe;
        cookTimer = 0f;
        return true;
    }

    // Called by PlayerCameraPointerScript when picking up or dropping the bowl
    public void SetCarried(bool carried, int targetLayer)
    {
        isCarried = carried;

        if (food != null)
        {
            if (food.TryGetComponent(out Collider col)) col.enabled = !carried;
            if (food.TryGetComponent(out Rigidbody rb)) rb.isKinematic = true;
            food.layer = targetLayer;
        }
    }

    public void ClearBowl()
    {
        if (currentSeasoning.Count == 0) return;

        currentSeasoning.Clear();
        if (flourCube != null)
        {
            flourCube.SetActive(false);
        }
        Debug.Log("Bowl dumped!");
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

        Destroy(food);

        food = Instantiate(finished.outputFood.prefab, spawnPos, spawnRot, transform);
        if (food.TryGetComponent(out Rigidbody rb)) rb.isKinematic = true;

        // If it finishes while the player is carrying the bowl, keep it out of raycasts
        if (isCarried)
        {
            if (food.TryGetComponent(out Collider col)) col.enabled = false;
            food.layer = LayerMask.NameToLayer("Ignore Raycast");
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