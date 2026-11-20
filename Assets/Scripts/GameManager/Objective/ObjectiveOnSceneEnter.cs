using UnityEngine;

// summary
// Finishes a step as soon as this scene starts.
// Put it in the StoreRoom with Stage = GoToStoreRoom: walking into the StoreRoom finishes "go to the store room".
// (Complete only works on the current step, so coming back to the StoreRoom later does nothing.)
public class ObjectiveOnSceneEnter : MonoBehaviour
{
    [SerializeField] private ObjectiveStage stage = ObjectiveStage.GoToStoreRoom;

    private void Start()
    {
        NightObjective.Complete(stage);
    }
}
