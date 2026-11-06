using UnityEngine;

// right click Project window > Create > KeyKey > Night Config
// for each night settings
[CreateAssetMenu(fileName = "Night_", menuName = "KeyKey/Night Config")]
public class NightConfigSO : ScriptableObject
{
    public int night = 1;

    [Tooltip("Maximum number of mistakes allowed in the anger system shown in the KeyKey flowchart. Exceeding this limit triggers a jumpscare.")]
    public int maxAnger = 4;

    [Tooltip("Minimum number of fast food orders that must be completed before time runs out, as shown in the Kitchen flowchart.")]
    public int requiredOrders = 3;

    [Tooltip("New recipe unlocked during this night. Leave empty if there is no new recipe.")]
    public RecipeSO newRecipe;
}
