using UnityEngine;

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
    }

    private void OnTriggerEnter(Collider other)
    {

        Debug.Log("Zone hit by: " + other.name + " / tag: " + other.tag);
        if (!other.CompareTag("Player")) return;
        if (animatronic == null) return;

        
        animatronic.Activate();
        zoneCollider.enabled = false; //trigger 1 times
    }
}
