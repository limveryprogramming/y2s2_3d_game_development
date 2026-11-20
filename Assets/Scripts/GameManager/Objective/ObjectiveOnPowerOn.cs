using UnityEngine;

// summary
// Finishes TurnOnPower when the electric device in the StoreRoom is fully charged.
// Put it on the electric device (or anywhere in the StoreRoom and drag the device in).
//
// The StoreRoom is loaded again when the player comes back at the end (Exit step).
// Then the device would start empty again, so if power is already on it is shown as full right away.
public class ObjectiveOnPowerOn : MonoBehaviour
{
    [SerializeField] private ElectricDevice device;

    private void Awake()
    {
        if (device == null) device = GetComponent<ElectricDevice>();
        if (device == null) Debug.LogError(name + ": no ElectricDevice assigned.", this);
    }

    private void Start()
    {
        if (device != null && NightObjective.HasCompleted(ObjectiveStage.TurnOnPower)) device.SetAlreadyCharged();
    }

    private void OnEnable()
    {
        if (device != null) device.FullyCharged += HandleFullyCharged;
    }

    private void OnDisable()
    {
        if (device != null) device.FullyCharged -= HandleFullyCharged;
    }

    private void HandleFullyCharged()
    {
        NightObjective.Complete(ObjectiveStage.TurnOnPower);
    }
}
