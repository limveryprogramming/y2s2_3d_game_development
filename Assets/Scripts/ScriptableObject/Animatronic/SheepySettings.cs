using UnityEngine;

// summary
// Sheepy's "red light, green light" numbers. Scene things (camera, look point) stay on SheepyAnimatronic.
[CreateAssetMenu(fileName = "SheepySettings", menuName = "Game/Animatronic/Sheepy Settings")]
public class SheepySettings : ScriptableObject
{
    [Header("Points")]
    [Tooltip("Ticked = appears at the attack start point and goes back to the rest point instantly.\n" +
             "Not ticked = walks from the rest point to the attack start point.")]
    [SerializeField] private bool teleportBetweenRestAndAttack = true;

    [Header("Movement")]
    [Min(0f)] [SerializeField] private float approachSpeed = 7f;
    [Tooltip("How close counts as \"reached the point\".")]
    [Min(0f)] [SerializeField] private float arriveDistance = 0.5f;
    [Min(0.02f)] [SerializeField] private float repathInterval = 0.1f;
    [Tooltip("How fast Sheepy turns to face the player (degrees per second). 0 = instantly.")]
    [Min(0f)] [SerializeField] private float turnSpeed = 720f;

    [Header("When Watched")]
    [Tooltip("When the player looks at Sheepy it keeps running for a random time between Min and Max\n" +
             "(so the player sees it run), then slowly backs away.")]
    [Min(0f)] [SerializeField] private float lookReactionDelayMin = 0.2f;
    [Min(0f)] [SerializeField] private float lookReactionDelayMax = 0.2f;
    [Tooltip("How long it stands still (like a statue) before it starts backing away.")]
    [Min(0f)] [SerializeField] private float freezeBeforeRetreat = 1f;
    [Tooltip("How fast Sheepy backs away while watched (should be slower than Approach Speed).")]
    [Min(0f)] [SerializeField] private float retreatSpeed = 1.2f;
    [Tooltip("Speed of the walk back animation while backing away. 1 = as animated, 0.5 = half speed.")]
    [Min(0f)] [SerializeField] private float retreatAnimSpeed = 0.5f;
    [Tooltip("How far it backs away before each pause.")]
    [Min(0.1f)] [SerializeField] private float retreatStepDistance = 2f;
    [Tooltip("How long it stands still between back-away steps.")]
    [Min(0f)] [SerializeField] private float retreatPauseDuration = 1f;

    [Header("Vision")]
    [Tooltip("Layers that block the player's view, like walls and doors.")]
    [SerializeField] private LayerMask sightBlockMask = ~0;
    [Tooltip("The player counts as watching if the look point, or a point this far above / below it, is visible.")]
    [Min(0f)] [SerializeField] private float lookCheckSpread = 0.8f;

    [Header("Appear / Vanish In The Dark (only when Hide While Resting is ticked on SheepyAnimatronic)")]
    [Tooltip("Seconds the lights stay off the FIRST time Sheepy appears in this room (the whole room goes dark).")]
    [Min(0f)] [SerializeField] private float firstLightsOffSeconds = 1.2f;
    [Tooltip("Seconds the lights stay off every other time Sheepy appears or vanishes.")]
    [Min(0f)] [SerializeField] private float lightsOffSeconds = 0.6f;

    public bool TeleportBetweenRestAndAttack { get { return teleportBetweenRestAndAttack; } }
    public float FirstLightsOffSeconds { get { return firstLightsOffSeconds; } }
    public float LightsOffSeconds { get { return lightsOffSeconds; } }
    public float ApproachSpeed { get { return approachSpeed; } }
    public float ArriveDistance { get { return arriveDistance; } }
    public float RepathInterval { get { return repathInterval; } }
    public float TurnSpeed { get { return turnSpeed; } }
    public float FreezeBeforeRetreat { get { return freezeBeforeRetreat; } }
    public float RetreatSpeed { get { return retreatSpeed; } }
    public float RetreatAnimSpeed { get { return retreatAnimSpeed; } }
    public float RetreatStepDistance { get { return retreatStepDistance; } }
    public float RetreatPauseDuration { get { return retreatPauseDuration; } }
    public LayerMask SightBlockMask { get { return sightBlockMask; } }
    public float LookCheckSpread { get { return lookCheckSpread; } }

    // random delay before freezing, picked each time the player starts looking
    public float RandomLookReactionDelay()
    {
        float max = Mathf.Max(lookReactionDelayMin, lookReactionDelayMax);
        return Random.Range(lookReactionDelayMin, max);
    }
}
