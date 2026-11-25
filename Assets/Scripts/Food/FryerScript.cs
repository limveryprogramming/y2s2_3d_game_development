using System.Collections.Generic;
using UnityEngine;

public class FryerScript : MonoBehaviour
{
    public RecipeData[] validRecipes;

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

    void Awake()
    {
        foodLayerMask = 1 << LayerMask.NameToLayer("Interactables");
    }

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

        // Update active cooking timers
        for (int i = cookingItems.Count - 1; i >= 0; i--)
        {
            CookingSlot slot = cookingItems[i];

            if (slot.foodObj == null || slot.foodCol == null || !slot.foodCol.enabled)
            {
                cookingItems.RemoveAt(i);
                continue;
            }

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