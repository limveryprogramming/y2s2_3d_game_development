using System;
using UnityEngine;
using System.Collections.Generic;

public class FoodInteractablesScript : MonoBehaviour
{
    private GameObject food;
    private RecipeData currentRecipe;
    private float cookTimer;
    private float dropDistance = 1.5f;
    private List<FoodData> currentSeasoning = new List<FoodData>();
    private GameObject flourCube;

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

    // fires when the player tries to put food here that does not fit any recipe right now
    // (wrong ingredient, or the seasoning is missing / wrong). KeyKey listens to it.
    public event Action<FoodData> Rejected;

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

            // Future option: check for a batter mix recipe here later

            return false;
        }

        RecipeData matchedRecipe = FindMatchingRecipe(foodItem.foodData);
        if (matchedRecipe == null)
        {
            Rejected?.Invoke(foodItem.foodData);
            return false;
        }

        passedFood.GetComponent<BoxCollider>().enabled = true;
        passedFood.GetComponent<Rigidbody>().isKinematic = false;
        passedFood.layer = LayerMask.NameToLayer("Interactables");
        passedFood.transform.SetParent(transform);
        passedFood.transform.SetLocalPositionAndRotation(new Vector3(0.0f, dropDistance, 0.0f), Quaternion.identity);

        food = passedFood;
        currentRecipe = matchedRecipe;
        cookTimer = 0f;
        return true;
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

        Destroy(food);

        food = Instantiate(currentRecipe.outputFood.prefab, spawnPos, spawnRot, transform);

        if (currentRecipe.requiredSeasonings.Count > 0)
        {
            ClearBowl();
        }

<<<<<<< Updated upstream
        RecipeData finished = currentRecipe;
        currentRecipe = null;
=======
        currentRecipe = FindMatchingRecipe(currentRecipe.outputFood);
>>>>>>> Stashed changes
        cookTimer = 0f;
        Cooked?.Invoke(finished);
    }
}