using System;
using UnityEngine;

public class KnifeScript : MonoBehaviour
{
    public RecipeData[] cutRecipes;
    public float sliceSpacing = 0.25f;

    // fires when any knife finishes a cut (argument = the cut recipe). KeyKey listens to it to check the recipe order.
    // static, so knives spawned / picked up later are heard too.
    public static event Action<RecipeData> AnyCut;

    public bool CanCut(GameObject targetFood)
    {
        return FindCutRecipe(targetFood) != null;
    }

    public bool CutFood(GameObject targetFood)
    {
        RecipeData matchedRecipe = FindCutRecipe(targetFood);
        if (matchedRecipe == null) return false;
        if (matchedRecipe.outputFood == null || matchedRecipe.outputFood.prefab == null)
        {
            Debug.LogError($"[{name}] Cannot cut with recipe '{matchedRecipe.name}': outputFood or its prefab is missing!", this);
            return false;
        }

        Vector3 spawnPos = targetFood.transform.position;
        Quaternion spawnRot = targetFood.transform.rotation;
        Transform parentTransform = targetFood.transform.parent;

        // Flatten the spread direction onto the XZ plane so tilted food never spawns slices inside the table
        Vector3 spreadDir = Vector3.ProjectOnPlane(targetFood.transform.right, Vector3.up);
        if (spreadDir.sqrMagnitude < 0.001f) spreadDir = Vector3.right;
        spreadDir.Normalize();

        int count = Mathf.Max(1, matchedRecipe.outputCount);

        Destroy(targetFood);

        for (int i = 0; i < count; i++)
        {
            // Centers the row of pieces around the original food's position
            float offset = (i - (count - 1) * 0.5f) * sliceSpacing;
            Vector3 piecePos = spawnPos + (spreadDir * offset);

            Instantiate(matchedRecipe.outputFood.prefab, piecePos, spawnRot, parentTransform);
        }

        AnyCut?.Invoke(matchedRecipe);
        return true;
    }

    private RecipeData FindCutRecipe(GameObject targetFood)
    {
        if (targetFood == null || cutRecipes == null ||
            !targetFood.TryGetComponent(out FoodScript foodItem) ||
            foodItem.foodData == null)
        {
            return null;
        }

        foreach (RecipeData recipe in cutRecipes)
        {
            if (recipe == null) continue;
            if (recipe.inputFood == foodItem.foodData)
            {
                return recipe;
            }
        }

        return null;
    }
}