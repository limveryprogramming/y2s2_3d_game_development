using UnityEngine;

// summary
// Finishes GetFood in the FreezerRoom once the paper bag is full (Paper Bag Prefab > Capacity, 5 chicken).
// Put it in the FreezerRoom. (Also finishes if the player somehow took every chicken from the racks.)
// The Kitchen keeps its chicken hidden until GetFood is done (KitchenManager), so it only shows up
// after the player filled the bag in the freezer and came back.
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

    // Checked every frame: a stored chicken is destroyed at the end of the frame, so the bag event comes too early
    private void Update()
    {
        if (NightObjective.HasCompleted(ObjectiveStage.GetFood)) return;
        if (FoodRack.AllTaken()) NightObjective.Complete(ObjectiveStage.GetFood);
    }

    private void HandleContentsChanged(PaperBag bag, int count, int capacity)
    {
        if (bag != null && bag.gameObject.scene == gameObject.scene && count >= capacity)
            NightObjective.Complete(ObjectiveStage.GetFood);
    }
}
