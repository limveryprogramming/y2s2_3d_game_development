using UnityEngine;

// summary
// Lets the player carry food from one scene to another (FreezerRoom -> Hallway -> Kitchen).
// Put it on the Player, next to PlayerCameraPointerScript.
//
// The food object is destroyed when the old scene unloads, so:
// 1. Leaving a scene (SceneTravel.Leaving): remember the FoodData of the food in hand.
// 2. New scene starts: spawn that food's prefab again and put it straight into the hand.
// If the player drops the food on the way, it is lost, but the FreezerRoom still has food to pick up again.
[RequireComponent(typeof(PlayerCameraPointerScript))]
public class HeldFoodCarrier : MonoBehaviour
{
    private PlayerCameraPointerScript pointer;

    private void Awake()
    {
        pointer = GetComponent<PlayerCameraPointerScript>();
    }

    private void OnEnable()
    {
        SceneTravel.Leaving += HandleLeaving;
    }

    private void OnDisable()
    {
        SceneTravel.Leaving -= HandleLeaving;
    }

    private void Start()
    {
        FoodData carried = SceneTravel.CarriedFood;
        SceneTravel.CarriedFood = null;
        if (carried == null) return;

        if (carried.prefab == null)
        {
            Debug.LogWarning(name + ": " + carried.name + " has no prefab, the carried food cannot be spawned.", this);
            return;
        }

        GameObject food = Instantiate(carried.prefab, transform.position, Quaternion.identity);
        pointer.GiveFood(food);
    }

    private void HandleLeaving(string targetScene)
    {
        SceneTravel.CarriedFood = pointer.HeldFood;
    }
}
