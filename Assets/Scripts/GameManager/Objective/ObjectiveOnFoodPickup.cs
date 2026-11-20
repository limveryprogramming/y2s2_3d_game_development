using UnityEngine;

// summary
// Finishes GetFood when the player picks up food in this scene. Put it in the FreezerRoom.
// Required Food empty = any food counts. Set it if only one ingredient should count.
public class ObjectiveOnFoodPickup : MonoBehaviour
{
    [SerializeField] private FoodData requiredFood;

    private PlayerCameraPointerScript pointer;

    private void Awake()
    {
        pointer = FindAnyObjectByType<PlayerCameraPointerScript>();
        if (pointer == null) Debug.LogError(name + ": no PlayerCameraPointerScript in the scene.", this);
    }

    private void OnEnable()
    {
        if (pointer != null) pointer.FoodPickedUp += HandleFoodPickedUp;
    }

    private void OnDisable()
    {
        if (pointer != null) pointer.FoodPickedUp -= HandleFoodPickedUp;
    }

    private void HandleFoodPickedUp(FoodData food)
    {
        if (requiredFood != null && food != requiredFood) return;
        NightObjective.Complete(ObjectiveStage.GetFood);
    }
}
