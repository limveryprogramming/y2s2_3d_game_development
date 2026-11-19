using UnityEngine;

// A trigger area that turns an animatronic on when the player walks in (only once).
// Not needed if the animatronic has "Activate On Start" ticked.
//
// Animatronic left empty: it uses the animatronic that shares the same parent
// (for example the Sheepy inside the SheepySetup prefab).
[RequireComponent(typeof(Collider))]
public class AnimatronicActivationZone : MonoBehaviour
{
    [SerializeField] private AnimatronicBase animatronic;

    private Collider zoneCollider;

    private void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    private void Awake()
    {
        zoneCollider = GetComponent<Collider>();

        if (animatronic == null && transform.parent != null)
            animatronic = transform.parent.GetComponentInChildren<AnimatronicBase>(true);

        if (animatronic == null)
            Debug.LogError(name + ": no animatronic assigned and none found next to this zone.", this);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        if (animatronic == null) return;

        Debug.Log("[" + animatronic.name + "] player entered the activation zone");
        animatronic.Activate();     // does nothing if it is already active (Activate On Start)
        zoneCollider.enabled = false; // trigger only once
    }
}
