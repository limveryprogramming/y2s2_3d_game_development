using UnityEngine;

// summary
// Finishes GetFood when the paper bag in this scene is full. Put it in the FreezerRoom
// (use it instead of ObjectiveOnFoodPickup, so the mission moves on only after all the chicken is packed).
// Empty Bag = the first PaperBag found in the scene.
public class ObjectiveOnBagFilled : MonoBehaviour
{
    [SerializeField] private PaperBag bag;

    private void Awake()
    {
        if (bag == null) bag = FindAnyObjectByType<PaperBag>();
        if (bag == null) Debug.LogWarning(name + ": no PaperBag in the scene, GetFood will never finish here.", this);
    }

    private void OnEnable()
    {
        if (bag != null) bag.ContentsChanged += HandleContentsChanged;
    }

    private void OnDisable()
    {
        if (bag != null) bag.ContentsChanged -= HandleContentsChanged;
    }

    private void HandleContentsChanged(int count, int capacity)
    {
        if (count >= capacity) NightObjective.Complete(ObjectiveStage.GetFood);
    }
}
