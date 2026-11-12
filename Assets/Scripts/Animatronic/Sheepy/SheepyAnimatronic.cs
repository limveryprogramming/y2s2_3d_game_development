using UnityEngine;
using UnityEngine.AI;

// Sheepy (Freezer Room animatronic)
// - Player not looking: walks toward the player
// - Player looking: freezes for a moment, then retreats to the retreat point
//   in small steps (walk a bit, pause, walk a bit, pause...)
// - Touches the player: jumpscare (handled in AnimatronicBase)
// The "being watched" logic only belongs to Sheepy, other animatronics behave differently.
[RequireComponent(typeof(NavMeshAgent))]
public class SheepyAnimatronic : AnimatronicBase
{
    private enum Mode { Approaching, Frozen, Retreating }

    [Header("Sheepy Settings")]
    [SerializeField] private float approachSpeed = 3.5f;
    [SerializeField] private float retreatSpeed = 2f;
    [SerializeField] private float freezeDuration = 1f;     // how long it freezes when first seen
    [SerializeField] private float repathInterval = 0.1f;   // how often the destination is refreshed

    [Header("Retreat")]
    [SerializeField] private Transform retreatPoint;        // empty = go back to spawn point
    [SerializeField] private float retreatStepDistance = 2f;    // how far it walks before each pause
    [SerializeField] private float retreatPauseDuration = 1f;   // how long each pause lasts

    [Header("Vision (is the player looking at Sheepy?)")]
    [SerializeField] private Camera playerCamera;           // empty = use Camera.main
    [SerializeField] private Transform lookPoint;           // the point the player has to see (empty = own position + 1m)
    [SerializeField] private LayerMask sightBlockMask = ~0; // layers that block the view, like walls and doors

    // The player counts as watching if any of the 3 check points is visible
    // (look point, one above it, one below it)
    [SerializeField] private float lookCheckSpread = 0.8f;

    private static readonly int PlaybackSpeedHash = Animator.StringToHash("PlaybackSpeed");

    private Mode mode = Mode.Approaching;
    private float repathTimer;
    private float freezeTimer;

    // retreat step state
    private bool retreatPaused;
    private float retreatPauseTimer;
    private Vector3 retreatStepStart;

    private readonly RaycastHit[] sightHits = new RaycastHit[8];

    private Vector3 RetreatDestination
    {
        get { return retreatPoint != null ? retreatPoint.position : SpawnPosition; }
    }

    protected override void Awake()
    {
        base.Awake();
        if (playerCamera == null) playerCamera = Camera.main;
    }

    protected override void OnActivated()
    {
        SetMode(Mode.Approaching);
    }

    protected override void OnReset()
    {
        mode = Mode.Approaching;
        retreatPaused = false;
        if (animator != null) animator.SetFloat(PlaybackSpeedHash, 0f);
    }

    protected override void Tick()
    {
        bool watched = IsWatchedByPlayer();

        switch (mode)
        {
            case Mode.Approaching:
                if (watched) SetMode(Mode.Frozen);
                break;

            case Mode.Frozen:
                if (!watched)
                {
                    // player looked away, keep chasing
                    SetMode(Mode.Approaching);
                }
                else
                {
                    // still being watched, retreat when the freeze time is over
                    freezeTimer -= Time.deltaTime;
                    if (freezeTimer <= 0f) SetMode(Mode.Retreating);
                }
                break;

            case Mode.Retreating:
                if (!watched) SetMode(Mode.Approaching);
                else UpdateRetreatSteps();
                break;
        }

        // refresh the destination every now and then (not needed while standing still)
        if (mode != Mode.Frozen && !retreatPaused)
        {
            repathTimer -= Time.deltaTime;
            if (repathTimer <= 0f)
            {
                repathTimer = repathInterval;
                Vector3 destination = mode == Mode.Approaching ? Player.position : RetreatDestination;
                Agent.SetDestination(destination);
            }
        }

        UpdateMoveAnimation();
    }

    // walk a few steps, pause, then walk again
    private void UpdateRetreatSteps()
    {
        if (retreatPaused)
        {
            retreatPauseTimer -= Time.deltaTime;
            if (retreatPauseTimer <= 0f)
            {
                // pause is over, start the next step
                retreatPaused = false;
                retreatStepStart = transform.position;
                repathTimer = 0f;
                StartMovement();
            }
        }
        else if (!HasArrivedAtRetreatPoint()
                 && Vector3.Distance(transform.position, retreatStepStart) >= retreatStepDistance)
        {
            // walked far enough, pause here
            retreatPaused = true;
            retreatPauseTimer = retreatPauseDuration;
            StopMovement();
            if (Agent.isOnNavMesh) Agent.velocity = Vector3.zero;   // stop right away, no sliding
        }
    }

    private bool HasArrivedAtRetreatPoint()
    {
        return !Agent.pathPending && Agent.remainingDistance <= Agent.stoppingDistance + 0.05f;
    }

    private void SetMode(Mode newMode)
    {
        mode = newMode;
        repathTimer = 0f;
        retreatPaused = false;

        switch (newMode)
        {
            case Mode.Approaching:
                StartMovement();
                Agent.speed = approachSpeed;
                break;

            case Mode.Frozen:
                freezeTimer = freezeDuration;
                StopMovement();
                if (Agent.isOnNavMesh) Agent.velocity = Vector3.zero;
                break;

            case Mode.Retreating:
                StartMovement();
                Agent.speed = retreatSpeed;
                retreatStepStart = transform.position;
                break;
        }
    }

    private void UpdateMoveAnimation()
    {
        if (animator == null) return;

        bool retreatMoving = mode == Mode.Retreating && !retreatPaused && !HasArrivedAtRetreatPoint();

        // 1 = move animation, -1 = move animation in reverse, 0 = standing still
        // (in the Animator, set the Move state's Multiplier to the PlaybackSpeed parameter)
        float speed = 0f;
        if (mode == Mode.Approaching) speed = 1f;
        else if (retreatMoving) speed = -1f;

        animator.SetFloat(PlaybackSpeedHash, speed);
    }

    // ---------- vision ----------

    // True if the player's camera can see Sheepy right now
    private bool IsWatchedByPlayer()
    {
        if (playerCamera == null) return false;

        Vector3 center = lookPoint != null ? lookPoint.position : transform.position + Vector3.up;

        if (IsPointVisible(center)) return true;
        if (IsPointVisible(center + Vector3.up * lookCheckSpread)) return true;
        if (IsPointVisible(center - Vector3.up * lookCheckSpread)) return true;
        return false;
    }

    private bool IsPointVisible(Vector3 point)
    {
        // is the point on the screen?
        Vector3 vp = playerCamera.WorldToViewportPoint(point);
        bool onScreen = vp.z > 0f && vp.x > 0f && vp.x < 1f && vp.y > 0f && vp.y < 1f;
        if (!onScreen) return false;

        // is something in between? (ignore Sheepy and the player)
        Vector3 from = playerCamera.transform.position;
        Vector3 dir = point - from;
        float dist = dir.magnitude;
        if (dist < 0.01f) return true;

        int count = Physics.RaycastNonAlloc(from, dir / dist, sightHits, dist, sightBlockMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Transform hit = sightHits[i].transform;
            if (hit.IsChildOf(transform)) continue;
            if (Player != null && hit.IsChildOf(Player)) continue;
            return false;
        }
        return true;
    }
}