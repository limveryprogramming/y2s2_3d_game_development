using UnityEngine;

// Optional points for an animatronic.
// Add this component ONLY to the animatronics that need it.
// - Rest point:         (point 1) where the animatronic stays while it is NOT attacking.
// - Approach point:     (optional, between 1 and 2) where it goes first when the dice passes ("started moving").
//                       It waits there and rolls the dice again; only when that roll passes it goes to point 2.
//                       Bearly: the player can peek through the door gap and see he has left his spawn.
//                       Empty = goes straight from the rest point to the attack start point.
// - Attack start point: (point 2) where the animatronic appears when it starts an attack.
// - Check point:        (point 3) where the animatronic goes at the end of the attack to check the defense
//                       (Bearly: checks if the door is open). Leave empty if the animatronic does not need it.
// An animatronic without this component stays at its starting position and attacks from there.
public class AnimatronicPoints : MonoBehaviour
{
    [SerializeField] private Transform restPoint;
    [SerializeField] private Transform approachPoint;
    [SerializeField] private Transform attackStartPoint;
    [SerializeField] private Transform checkPoint;

    public bool HasRestPoint
    {
        get { return restPoint != null; }
    }

    public bool HasApproachPoint
    {
        get { return approachPoint != null; }
    }

    public bool HasAttackStartPoint
    {
        get { return attackStartPoint != null; }
    }

    public bool HasCheckPoint
    {
        get { return checkPoint != null; }
    }

    // fallback = the position to use when this point is not set
    public Vector3 GetRestPosition(Vector3 fallback)
    {
        return restPoint != null ? restPoint.position : fallback;
    }

    public Vector3 GetApproachPosition(Vector3 fallback)
    {
        return approachPoint != null ? approachPoint.position : fallback;
    }

    public Vector3 GetAttackStartPosition(Vector3 fallback)
    {
        return attackStartPoint != null ? attackStartPoint.position : fallback;
    }

    public Vector3 GetCheckPosition(Vector3 fallback)
    {
        return checkPoint != null ? checkPoint.position : fallback;
    }
}
