using UnityEngine;
using UnityEngine.AI;

// Sheepy (Freezer Room animatronic) - "red light, green light" style
//
// Resting:   Sheepy waits at its rest point. Every few seconds the dice is rolled.
//            When the dice passes, an attack begins.
// Attacking: Sheepy goes to the attack start point. From there it plays "red light, green light":
//            - player NOT looking: Sheepy walks toward the player.
//            - player looking:     Sheepy freezes for a moment, then retreats in small steps
//                                  (walk a bit, pause, walk a bit, pause...) back to the attack start point.
//            - back at the attack start point and still watched: the attack ends
//                                  and Sheepy goes back to its rest point.
// Touches the player: jumpscare (handled in AnimatronicBase).
//
// The rest point and attack start point come from the optional AnimatronicPoints component.
// Without it, Sheepy rests and attacks from its starting position.
[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(AnimatronicDice))]
public class SheepyAnimatronic : AnimatronicBase
{
    private enum Mode { Resting, Chasing, Frozen, Retreating }

    [Header("Points")]
    // true  = Sheepy appears at the attack start point and goes back to the rest point instantly
    // false = Sheepy walks between the rest point and the attack start point
    [SerializeField] private bool teleportBetweenRestAndAttack = true;

    [Header("Movement")]
    [SerializeField] private float approachSpeed = 3.5f;
    [SerializeField] private float retreatSpeed = 2f;
    [SerializeField] private float arriveDistance = 0.5f;   // how close counts as "reached the point"
    [SerializeField] private float repathInterval = 0.1f;   // how often the destination is refreshed

    [Header("When Watched")]
    [SerializeField] private float freezeDuration = 1f;         // how long it freezes when first seen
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

    private AnimatronicDice dice;

    public override AnimatronicId Id
    {
        get { return AnimatronicId.Sheepy; }
    }
    private Mode mode = Mode.Resting;

    private bool attackStarted;     // true once Sheepy has reached the attack start point
    private bool attackReady;       // the dice passed, waiting for the player to look away before starting
    private bool wasWatched;        // only used to print a log when this changes
    private bool retreatToRest;     // true = retreat all the way to the rest point, false = back to the attack start point
    private float restTimer;
    private float freezeTimer;
    private float repathTimer;

    // retreat step state
    private bool retreatPaused;
    private float retreatPauseTimer;
    private Vector3 retreatStepStart;

    private readonly RaycastHit[] sightHits = new RaycastHit[8];

    protected override void Awake()
    {
        base.Awake();
        dice = GetComponent<AnimatronicDice>();
        if (playerCamera == null) playerCamera = Camera.main;
    }

    protected override void OnActivated()
    {
        attackStarted = false;
        dice.ResetGuarantee();
        SetMode(Mode.Resting);
    }

    protected override void OnReset()
    {
        mode = Mode.Resting;
        attackStarted = false;
        retreatPaused = false;
        if (animator != null) animator.SetFloat(PlaybackSpeedHash, 0f);
    }

    protected override void Tick()
    {
        bool watched = IsWatchedByPlayer();

        if (watched != wasWatched)
        {
            wasWatched = watched;
            dice.Log(watched ? "player is looking at it" : "player looked away");
        }

        switch (mode)
        {
            case Mode.Resting:
                UpdateResting(watched);
                break;

            case Mode.Chasing:
                if (watched) StartFreeze();
                else UpdateChasing();
                break;

            case Mode.Frozen:
                UpdateFrozen(watched);
                break;

            case Mode.Retreating:
                if (!watched) SetMode(Mode.Chasing);    // player looked away, keep going
                else UpdateRetreating();
                break;
        }

        UpdateMoveAnimation();
    }

    // ---------- resting: wait and roll the dice ----------

    private void UpdateResting(bool watched)
    {
        // the dice already passed, but the player was looking: start as soon as they look away
        if (attackReady)
        {
            if (!watched) BeginAttack();
            return;
        }

        // the dice keeps rolling even if the player is looking at the rest point
        restTimer -= Time.deltaTime;
        if (restTimer > 0f) return;

        if (dice.Roll())
        {
            attackReady = true;
            if (watched) dice.Log("dice passed, waiting for the player to look away");
        }
        else
        {
            restTimer = dice.RollInterval;
        }
    }

    private void BeginAttack()
    {
        attackReady = false;
        dice.Log("starts moving");

        if (teleportBetweenRestAndAttack)
        {
            // appear at the attack start point
            TeleportTo(AttackStartPosition);
            attackStarted = true;
        }
        else
        {
            // walk to the attack start point first
            attackStarted = false;
        }

        SetMode(Mode.Chasing);
    }

    // ---------- chasing: "green light", walk toward the player ----------

    private void UpdateChasing()
    {
        Vector3 target;

        if (!attackStarted)
        {
            // still walking to the attack start point
            target = AttackStartPosition;
            if (IsNear(target))
            {
                attackStarted = true;
                target = Player.position;
            }
        }
        else
        {
            target = Player.position;
        }

        RefreshDestination(target);
    }

    // ---------- watched: "red light", freeze, then retreat ----------

    private void StartFreeze()
    {
        // already at the attack start point (or never reached it): the attack ends, go back to rest
        // further away: retreat back to the attack start point
        retreatToRest = !attackStarted || IsNear(AttackStartPosition);

        SetMode(Mode.Frozen);
    }

    private void UpdateFrozen(bool watched)
    {
        if (!watched)
        {
            // player looked away, keep chasing
            SetMode(Mode.Chasing);
            return;
        }

        freezeTimer -= Time.deltaTime;
        if (freezeTimer > 0f) return;

        // going back to rest and teleporting is on: instant
        if (retreatToRest && teleportBetweenRestAndAttack)
        {
            EndAttack();
            return;
        }

        SetMode(Mode.Retreating);
    }

    // walk a few steps, pause, then walk again
    private void UpdateRetreating()
    {
        Vector3 target = retreatToRest ? RestPosition : AttackStartPosition;

        // reached the point it was retreating to
        if (IsNear(target))
        {
            if (retreatToRest) EndAttack();
            else SetMode(Mode.Chasing);     // back at the attack start point, keep playing
            return;
        }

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
            return;
        }

        RefreshDestination(target);

        if (Vector3.Distance(transform.position, retreatStepStart) >= retreatStepDistance)
        {
            // walked far enough, pause here
            retreatPaused = true;
            retreatPauseTimer = retreatPauseDuration;
            HaltAgent();
        }
    }

    // the attack is over: go back to the rest point and wait for the next dice roll
    private void EndAttack()
    {
        TeleportTo(RestPosition);
        attackStarted = false;
        dice.ResetGuarantee();   // refresh the guarantee countdown
        dice.Log("attack ended, back at the rest point");
        SetMode(Mode.Resting);
    }

    // ---------- helpers ----------

    private void SetMode(Mode newMode)
    {
        mode = newMode;
        repathTimer = 0f;
        retreatPaused = false;

        switch (newMode)
        {
            case Mode.Resting:
                attackReady = false;
                restTimer = dice.RollInterval;
                HaltAgent();
                break;

            case Mode.Chasing:
                StartMovement();
                Agent.speed = approachSpeed;
                break;

            case Mode.Frozen:
                freezeTimer = freezeDuration;
                HaltAgent();
                break;

            case Mode.Retreating:
                StartMovement();
                Agent.speed = retreatSpeed;
                retreatStepStart = transform.position;
                break;
        }
    }

    // stop moving right away, no sliding
    private void HaltAgent()
    {
        StopMovement();
        if (Agent.isOnNavMesh) Agent.velocity = Vector3.zero;
    }

    private void RefreshDestination(Vector3 target)
    {
        repathTimer -= Time.deltaTime;
        if (repathTimer > 0f) return;

        repathTimer = repathInterval;
        if (Agent.isOnNavMesh) Agent.SetDestination(target);
    }

    // close enough to a position? (ignores height)
    private bool IsNear(Vector3 position)
    {
        Vector3 offset = position - transform.position;
        offset.y = 0f;
        return offset.magnitude <= arriveDistance;
    }

    private void UpdateMoveAnimation()
    {
        if (animator == null) return;

        // 1 = move animation, -1 = move animation in reverse, 0 = standing still
        // (in the Animator, set the Move state's Multiplier to the PlaybackSpeed parameter)
        float speed = 0f;
        if (mode == Mode.Chasing) speed = 1f;
        else if (mode == Mode.Retreating && !retreatPaused) speed = -1f;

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