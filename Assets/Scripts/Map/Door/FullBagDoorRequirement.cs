using UnityEngine;

// summary
// The door only opens when the player is HOLDING a full paper bag.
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
                return held.IsFull ? null : fillReason + " (" + held.Count + "/" + held.Capacity + ")";
            }

            // not holding it: still show how full the bag lying in the room is
            if (sceneBag == null) sceneBag = FindAnyObjectByType<PaperBag>();
            if (sceneBag == null) return carryReason;

            return sceneBag.IsFull ? carryReason : fillReason + " (" + sceneBag.Count + "/" + sceneBag.Capacity + ")";
        }
    }
}
