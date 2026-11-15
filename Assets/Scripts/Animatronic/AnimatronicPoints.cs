using UnityEngine;

// Two optional points for an animatronic.
// Add this component ONLY to the animatronics that need it.
// - Rest point:         where the animatronic stays while it is NOT attacking.
// - Attack start point: where the animatronic appears when it starts an attack.
// An animatronic without this component stays at its starting position and attacks from there.
public class AnimatronicPoints : MonoBehaviour
{
    [SerializeField] private Transform restPoint;
    [SerializeField] private Transform attackStartPoint;

    public bool HasRestPoint
    {
        get { return restPoint != null; }
    }

    public bool HasAttackStartPoint
    {
        get { return attackStartPoint != null; }
    }

    // fallback = the position to use when this point is not set
    public Vector3 GetRestPosition(Vector3 fallback)
    {
        return restPoint != null ? restPoint.position : fallback;
    }

    public Vector3 GetAttackStartPosition(Vector3 fallback)
    {
        return attackStartPoint != null ? attackStartPoint.position : fallback;
    }
}