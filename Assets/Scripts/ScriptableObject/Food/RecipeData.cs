using UnityEngine;
using System.Collections.Generic;

[CreateAssetMenu(fileName = "RecipeData", menuName = "Scriptable Objects/Recipe Data")]
public class RecipeData : ScriptableObject
{
    public FoodData inputFood;
    public FoodData outputFood;
    public List<FoodData> requiredSeasonings;
    [Min(1)] public int outputCount = 1;
    public float cookTime;

    [Tooltip("Ticked = this recipe means the food got BURNT (e.g. Overcook Chicken). KeyKey gets angry when it happens.")]
    public bool isBurnt;

}
