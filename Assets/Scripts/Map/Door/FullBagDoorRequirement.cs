using UnityEngine;

// summary
// The door only opens when the player is HOLDING a full paper bag (5 chicken, Paper Bag Prefab > Capacity).
// Put it on the FreezerRoom exit door, next to SceneDoor.
// The player must hold the bag because only the held item is carried to the next scene (HeldFoodCarrier).
[RequireComponent(typeof(SceneDoor))]
public class FullBagDoorRequirement : MonoBehaviour, ISceneDoorRequirement
{
    [SerializeField] private string fillReason = "Fill the paper bag first";
    [SerializeField] private string carryReason = "Pick up the paper bag";

    private PlayerCameraPointerScript pointer;
    private PaperBag sceneBag;

    public string BlockReason
    {
        get
        {
            if (pointer == null) pointer = FindAnyObjectByType<PlayerCameraPointerScript>();

            PaperBag held = pointer != null ? pointer.HeldBag : null;
            if (held != null)
            {
                sceneBag = held;
                return Done(held) ? null : FillText(held);
            }

            // not holding it: still show how full the bag lying in the room is
            if (sceneBag == null) sceneBag = FindAnyObjectByType<PaperBag>();
            if (sceneBag == null) return carryReason;

            return Done(sceneBag) ? carryReason : FillText(sceneBag);
        }
    }

    private static bool Done(PaperBag bag)
    {
        return bag.IsFull || FoodRack.AllTaken();
    }

    // "Fill the paper bag first (5/8) - still need Onion and Banana"
    private string FillText(PaperBag bag)
    {
        string text = fillReason + " (" + bag.Count + "/" + bag.Capacity + ")";
        System.Collections.Generic.List<FoodData> missing = bag.MissingFoods();
        if (missing.Count > 0) text += " - still need " + NightMenu.JoinCounted(missing, "food");
        return text;
    }
}
