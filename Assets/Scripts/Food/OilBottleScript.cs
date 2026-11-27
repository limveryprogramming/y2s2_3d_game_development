using UnityEngine;

// summary
// The oil bottle. Put it on the bottle object (Tag = Tool, Layer = Interactables, with a Collider + Rigidbody,
// like the knife). Pick it up, look at the fryer and hold left-click to pour the oil in.
public class OilBottleScript : MonoBehaviour
{
    [Tooltip("Ticked = the bottle can be poured any number of times. Unticked = it is empty after one pour.")]
    [SerializeField] private bool infinite = true;

    public bool IsEmpty { get; private set; }

    // true if pouring into this fryer would do something
    public bool CanPour(FryerScript fryer)
    {
        return fryer != null && !IsEmpty && !fryer.HasOil;
    }

    public bool PourInto(FryerScript fryer)
    {
        if (!CanPour(fryer)) return false;
        if (!fryer.PourOil()) return false;

        if (!infinite) IsEmpty = true;
        return true;
    }
}
