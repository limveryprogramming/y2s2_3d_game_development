using UnityEngine;

// summary
// Lets the player carry food from one scene to another (FreezerRoom -> Hallway -> Kitchen).
// Put it on the Player, next to PlayerCameraPointerScript.
//
// The food object is destroyed when the old scene unloads, so:
// 1. Leaving a scene (SceneTravel.Leaving): remember the FoodData of the food in hand,
//    or, if the player holds a paper bag, the list of foods inside it.
// 2. New scene starts: spawn that food's prefab (or a new paper bag with the same contents) and put it straight into the hand.
// If the player drops the food on the way, it is lost, but the FreezerRoom still has food to pick up again.
[RequireComponent(typeof(PlayerCameraPointerScript))]
public class HeldFoodCarrier : MonoBehaviour
{
    [Tooltip("The paper bag prefab spawned in the new scene when the player walks through a door holding a bag.")]
    [SerializeField] private PaperBag paperBagPrefab;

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

        System.Collections.Generic.List<FoodData> bagContents = SceneTravel.CarriedBag;
        SceneTravel.CarriedBag = null;

        // the bag has its own slot, so the player can carry a bag AND a food in the hand
        if (bagContents != null) SpawnBag(bagContents);

        if (carried == null) return;

        if (carried.prefab == null)
        {
            Debug.LogWarning(name + ": " + carried.name + " has no prefab, the carried food cannot be spawned.", this);
            return;
        }

        GameObject food = Instantiate(carried.prefab, transform.position, Quaternion.identity);
        pointer.GiveFood(food);
    }

    private void SpawnBag(System.Collections.Generic.List<FoodData> contents)
    {
        if (paperBagPrefab == null)
        {
            Debug.LogWarning(name + ": HeldFoodCarrier has no Paper Bag Prefab, the carried bag cannot be spawned.", this);
            return;
        }

        // the prefab also carries KitchenPaperBag (for the Kitchen table bag); tell it this one is the player's bag
        PaperBag bag;
        KitchenPaperBag.SpawningCarriedBag = true;
        try { bag = Instantiate(paperBagPrefab, transform.position, Quaternion.identity); }
        finally { KitchenPaperBag.SpawningCarriedBag = false; }

        bag.SetContents(contents);
        pointer.GiveFood(bag.gameObject);
    }

    private void HandleLeaving(string targetScene)
    {
        PaperBag bag = pointer.HeldBag;
        SceneTravel.CarriedBag = bag != null ? bag.Contents : null;
        SceneTravel.CarriedFood = pointer.HeldFood;
    }
}
