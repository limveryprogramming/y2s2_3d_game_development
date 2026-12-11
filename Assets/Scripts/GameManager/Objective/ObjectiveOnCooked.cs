using UnityEngine;

// summary
// Finishes Cook when any cooking station in this scene finishes a recipe. Put it in the Kitchen.
// Required Dish empty = any finished recipe counts. Set it to the final dish
// if there are in-between steps (e.g. batter) that should not count yet.
public class ObjectiveOnCooked : MonoBehaviour
{
    [SerializeField] private FoodData requiredDish;

    private FoodInteractablesScript[] stations;
    private FryerScript[] fryers;

    private void Awake()
    {
        stations = FindObjectsByType<FoodInteractablesScript>();
        fryers = FindObjectsByType<FryerScript>();
        if (stations.Length == 0 && fryers.Length == 0)
            Debug.LogWarning(name + ": no cooking stations (FoodInteractablesScript / FryerScript) in this scene.", this);
    }

    private void OnEnable()
    {
        foreach (FoodInteractablesScript station in stations) station.Cooked += HandleCooked;
        foreach (FryerScript fryer in fryers) fryer.Cooked += HandleCooked;   // burnt food does not count
    }

    private void OnDisable()
    {
        foreach (FoodInteractablesScript station in stations)
        {
            if (station != null) station.Cooked -= HandleCooked;
        }
        foreach (FryerScript fryer in fryers)
        {
            if (fryer != null) fryer.Cooked -= HandleCooked;
        }
    }

    private void HandleCooked(RecipeData recipe)
    {
        if (requiredDish != null && recipe.outputFood != requiredDish) return;
        NightObjective.Complete(ObjectiveStage.Cook);
    }
}
