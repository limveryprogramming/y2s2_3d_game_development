using UnityEngine;

// summary
// Finishes GetFood when a paper bag in this scene is full. Put it in the FreezerRoom
// (use it instead of ObjectiveOnFoodPickup, so the mission moves on only after all the chicken is packed).
// The bag is usually not in the scene at the start: the player brings it from the Kitchen
// and HeldFoodCarrier spawns it in the hand, so this listens to every bag (PaperBag.AnyContentsChanged).
public class ObjectiveOnBagFilled : MonoBehaviour
{
    private void OnEnable()
    {
        PaperBag.AnyContentsChanged += HandleContentsChanged;
    }

    private void OnDisable()
    {
        PaperBag.AnyContentsChanged -= HandleContentsChanged;
    }

    private void HandleContentsChanged(PaperBag bag, int count, int capacity)
    {
        if (bag != null && bag.gameObject.scene == gameObject.scene && count >= capacity)
            NightObjective.Complete(ObjectiveStage.GetFood);
    }
}
