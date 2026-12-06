using UnityEngine;

// summary
// Sheepy's "red light, green light" numbers. Scene things (camera, look point) stay on SheepyAnimatronic.
[CreateAssetMenu(fileName = "SheepySettings", menuName = "Game/Animatronic/Sheepy Settings")]
public class SheepySettings : ScriptableObject
{
    [Header("Points")]
    [Tooltip("Ticked = appears at the attack start point and goes back to the rest point instantly.\n" +
             "Not ticked = walks between the rest point and the attack start point.")]
    [SerializeField] private bool teleportBetweenRestAndAttack = true;

    [Header("Movement")]
    [Min(0f)] [SerializeField] private float approachSpeed = 3.5f;
    [Min(0f)] [SerializeField] private float retreatSpeed = 2f;
    [Tooltip("How close counts as \"reached the point\".")]
    [Min(0f)] [SerializeField] private float arriveDistance = 0.5f;
    [Min(0.02f)] [SerializeField] private float repathInterval = 0.1f;
    [Tooltip("How fast Sheepy turns to face the player (degrees per second). 0 = instantly.\n" +
             "Sheepy runs facing the player, and backs away facing the player (run played backwards) when retreating.")]
    [Min(0f)] [SerializeField] private float turnSpeed = 720f;

    [Header("When Watched")]
    [Tooltip("How long it freezes when first seen.")]
    [Min(0f)] [SerializeField] private float freezeDuration = 1f;
    [Tooltip("How far it walks back before each pause.")]
    [Min(0.1f)] [SerializeField] private float retreatStepDistance = 2f;
    [Min(0f)] [SerializeField] private float retreatPauseDuration = 1f;

    [Header("Vision")]
    [Tooltip("Layers that block the player's view, like walls and doors.")]
    [SerializeField] private LayerMask sightBlockMask = ~0;
    [Tooltip("The player counts as watching if the look point, or a point this far above / below it, is visible.")]
    [Min(0f)] [SerializeField] private float lookCheckSpread = 0.8f;

    public bool TeleportBetweenRestAndAttack { get { return teleportBetweenRestAndAttack; } }
    public float ApproachSpeed { get { return approachSpeed; } }
    public float RetreatSpeed { get { return retreatSpeed; } }
    public float ArriveDistance { get { return arriveDistance; } }
    public float RepathInterval { get { return repathInterval; } }
    public float TurnSpeed { get { return turnSpeed; } }
    public float FreezeDuration { get { return freezeDuration; } }
    public float RetreatStepDistance { get { return retreatStepDistance; } }
    public float RetreatPauseDuration { get { return retreatPauseDuration; } }
    public LayerMask SightBlockMask { get { return sightBlockMask; } }
    public float LookCheckSpread { get { return lookCheckSpread; } }
}
