using UnityEngine;

[CreateAssetMenu(fileName = "FoodData", menuName = "Scriptable Objects/Food Data")]

public class FoodData : ScriptableObject
{
    public string foodName;
    public GameObject prefab;
    public FoodCategory category;
}

public enum FoodCategory
{
    Food,
    Seasoning
}