using UnityEngine;

// summary
// The door only opens while the player is HOLDING a paper bag (empty or not).
// Put it on the Kitchen door that leads to the FreezerRoom, next to SceneDoor.
// The player takes the paper bag from the Kitchen table, and HeldFoodCarrier brings it into the FreezerRoom,
// where the chicken is packed into it (FullBagDoorRequirement on the FreezerRoom exit).
[RequireComponent(typeof(SceneDoor))]
public class HeldBagDoorRequirement : MonoBehaviour, ISceneDoorRequirement
{
    [SerializeField] private string reason = "Take the paper bag first";

    private PlayerCameraPointerScript pointer;

    public string BlockReason
    {
        get
        {
            if (pointer == null) pointer = FindAnyObjectByType<PlayerCameraPointerScript>();
            return pointer != null && pointer.HeldBag != null ? null : reason;
        }
    }
}
