using UnityEngine;

// summary
// Put it on the paper bag placed on a Kitchen table (the empty bag the player takes into the FreezerRoom).
// The Kitchen scene loads fresh every time the player walks in, so without this a new empty bag
// would appear again when the player comes back from the FreezerRoom with the full one.
// The bag removes itself when:
// - the player walks in already carrying a bag (HeldFoodCarrier gives that one to the hand), or
// - GetFood is already finished tonight (the chicken was already fetched), or
// - tonight's menu needs nothing from the freezer (FreezerNightGate, e.g. Night 1).
[RequireComponent(typeof(PaperBag))]
public class KitchenPaperBag : MonoBehaviour
{
    private void Awake()
    {
        // HeldFoodCarrier clears CarriedBag in Start, so it is still set here
        bool carryingBag = SceneTravel.CarriedBag != null;
        bool notNeeded = NightObjective.HasCompleted(ObjectiveStage.GetFood) || !FreezerNightGate.IsNeededTonight;

        if (carryingBag || notNeeded)
        {
            Debug.Log("[Bag] Kitchen bag removed: " + (carryingBag ? "the player brought a bag in" : "not needed tonight"), this);
            Destroy(gameObject);
        }
    }
}
