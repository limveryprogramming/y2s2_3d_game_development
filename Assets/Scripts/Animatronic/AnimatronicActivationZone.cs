using UnityEngine;

// A trigger area that turns an animatronic on when the player walks in (only once).
// Not needed if the animatronic has "Activate On Start" ticked.
//
// Animatronic left empty: it uses the animatronic that shares the same parent
// (for example the Sheepy inside the SheepySetup prefab).
// The zone is drawn as an orange box in the Scene view so it is easy to see where the player has to walk.
//
// Required Stage: the zone only works once the night has reached this step.
// E.g. Kitchen Sheepy = Cook: it only appears after the food was taken in the FreezerRoom
// and the player walks into the zone back in the Kitchen. Go To Store Room = no limit.
[RequireComponent(typeof(Collider))]
public class AnimatronicActivationZone : MonoBehaviour
{
    [SerializeField] private AnimatronicBase animatronic;

    [Tooltip("The zone does nothing before the night reaches this step. Go To Store Room = always works.")]
    [SerializeField] private ObjectiveStage requiredStage = ObjectiveStage.GoToStoreRoom;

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
        else if (!zoneCollider.isTrigger)
            Debug.LogWarning(name + ": the collider is not a trigger, the player will bump into it instead of activating "
                + animatronic.name + ". Tick Is Trigger.", this);
    }

    private void Start()
    {
        if (animatronic != null && !animatronic.IsActive)
            Debug.Log("[" + animatronic.name + "] waiting for the player to walk into the activation zone \"" + name + "\""
                + (NightObjective.HasReached(requiredStage) ? "" : " (works from step " + requiredStage + ")"), this);
    }

    private void OnTriggerEnter(Collider other)
    {
        TryActivate(other);
    }

    // also catches a player that was placed (spawned / teleported) inside the zone, where Enter can be missed
    private void OnTriggerStay(Collider other)
    {
        TryActivate(other);
    }

    private void TryActivate(Collider other)
    {
        if (!zoneCollider.enabled || animatronic == null) return;
        if (!other.CompareTag("Player")) return;
        if (!NightObjective.HasReached(requiredStage)) return;  // too early in the night (e.g. food not taken yet)

        Debug.Log("[" + animatronic.name + "] player entered the activation zone");
        animatronic.Activate();     // does nothing if it is already active (Activate On Start)
        zoneCollider.enabled = false; // trigger only once
    }

    private void OnDrawGizmos()
    {
        Collider c = GetComponent<Collider>();
        if (c == null) return;

        Gizmos.color = new Color(1f, 0.5f, 0f, 0.35f);
        Gizmos.DrawCube(c.bounds.center, c.bounds.size);
        Gizmos.color = new Color(1f, 0.5f, 0f, 1f);
        Gizmos.DrawWireCube(c.bounds.center, c.bounds.size);
    }
}
