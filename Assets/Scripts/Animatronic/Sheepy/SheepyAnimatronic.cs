using UnityEngine;
using UnityEngine.AI;

// Sheepy (Freezer Room animatronic) - "red light, green light" style
//
// Resting:   Sheepy waits at its rest point. Every few seconds the dice is rolled.
//            When the dice passes, an attack begins.
// Attacking: Sheepy goes to the attack start point. From there it plays "red light, green light":
//            - player NOT looking: Sheepy runs toward the player, facing the player.
//            - player looking:     Sheepy freezes for a moment (like a statue), then retreats in small steps
//                                  (walk a bit, pause, walk a bit, pause...) back to the attack start point,
//                                  still facing the player (it backs away, the run animation plays backwards).
//            - back at the attack start point and still watched: the attack ends
//                                  and Sheepy goes back to its rest point.
// Touches the player: jumpscare (handled in AnimatronicBase).
//
// The rest point and attack start point come from the optional AnimatronicPoints component.
// Without it, Sheepy rests and attacks from its starting position.
//
// Data: Profile (AnimatronicProfile_Sheepy) + Settings (SheepySettings). Scene things (camera, look point) stay here.
//
// Animator (Assets/Animation/Sheepy/SheepyAnimController, built by Tools > Animatronic > Setup Sheepy Model):
// - Move state  = "sheep run", its speed is the PlaybackSpeed parameter:
//                 1 = running at the player, -1 = run played backwards while retreating, 0 = frozen (statue pose).
// - Jumpscare   = "sheep jumpscare", from Any State on the Jumpscare trigger.
// - Active (bool) is set by AnimatronicBase.
[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(AnimatronicDice))]
public class SheepyAnimatronic : AnimatronicBase
{
    private enum Mode { Resting, Chasing, Frozen, Retreating }

    [Header("Sheepy")]
    [Tooltip("Sheepy's numbers (Create > Game > Animatronic > Sheepy Settings).")]
    [SerializeField] private SheepySettings settings;

    [Header("Vision (scene objects)")]
    [Tooltip("Empty = Camera.main.")]
    [SerializeField] private Camera playerCamera;
    [Tooltip("The point the player has to see (empty = own position + 1m).")]
    [SerializeField] private Transform lookPoint;

    private static readonly int PlaybackSpeedHash = Animator.StringToHash("PlaybackSpeed");

    private AnimatronicDice dice;
    private Mode mode = Mode.Resting;

    private bool attackStarted;     // true once Sheepy has reached the attack start point
    private bool attackReady;       // the dice passed, waiting for the player to look away before starting
    private bool wasWatched;        // only used to print a log when this changes
    private bool retreatToRest;     // true = retreat all the way to the rest point, false = back to the attack start point
    private float restTimer;
    private float freezeTimer;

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
        RequireSettings(settings, "Sheepy Settings");

        // Sheepy turns itself (UpdateFacing). If the agent turned it toward where it walks, every
        // chase <-> retreat switch would be a slow 180 degree turn while moving = running in circles.
        if (Agent != null) Agent.updateRotation = false;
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
        attackReady = false;
        retreatPaused = false;
        SetPlaybackSpeed(0f);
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

        UpdateFacing();
        UpdateMoveAnimation();
    }

    // Running: always face the player's position (or the attack start point while still walking there).
    // Retreating: keep looking at the player and back away (the run plays backwards).
    // Frozen / resting: do not turn at all, like a statue.
    private void UpdateFacing()
    {
        switch (mode)
        {
            case Mode.Chasing:
                TurnTowards(attackStarted ? Player.position : AttackStartPosition, settings.TurnSpeed);
                break;

            case Mode.Retreating:
                TurnTowards(Player.position, settings.TurnSpeed);
                break;
        }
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

        if (settings.TeleportBetweenRestAndAttack)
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

    // ---------- chasing: "green light", run toward the player ----------

    private void UpdateChasing()
    {
        Vector3 target = Player.position;

        if (!attackStarted)
        {
            // still walking to the attack start point
            if (IsNear(AttackStartPosition)) attackStarted = true;
            else target = AttackStartPosition;
        }

        Mover.MoveTowards(target, settings.RepathInterval);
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
        if (retreatToRest && settings.TeleportBetweenRestAndAttack)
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
                Mover.Go(settings.RetreatSpeed);
            }
            return;
        }

        Mover.MoveTowards(target, settings.RepathInterval);

        if (Vector3.Distance(transform.position, retreatStepStart) >= settings.RetreatStepDistance)
        {
            // walked far enough, pause here
            retreatPaused = true;
            retreatPauseTimer = settings.RetreatPauseDuration;
            Mover.Halt();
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
        retreatPaused = false;

        switch (newMode)
        {
            case Mode.Resting:
                attackReady = false;
                restTimer = dice.RollInterval;
                Mover.Halt();
                break;

            case Mode.Chasing:
                Mover.Go(settings.ApproachSpeed);
                break;

            case Mode.Frozen:
                freezeTimer = settings.FreezeDuration;
                Mover.Halt();
                break;

            case Mode.Retreating:
                Mover.Go(settings.RetreatSpeed);
                retreatStepStart = transform.position;
                break;
        }
    }

    private bool IsNear(Vector3 position)
    {
        return Mover.IsNear(position, settings.ArriveDistance);
    }

    private void UpdateMoveAnimation()
    {
        // 1 = run, -1 = run in reverse (retreating), 0 = frozen
        float speed = 0f;
        if (mode == Mode.Chasing) speed = 1f;
        else if (mode == Mode.Retreating && !retreatPaused) speed = -1f;

        SetPlaybackSpeed(speed);
    }

    private void SetPlaybackSpeed(float speed)
    {
        if (animator != null && animator.runtimeAnimatorController != null)
            animator.SetFloat(PlaybackSpeedHash, speed);
    }

    // ---------- vision ----------

    // True if the player's camera can see Sheepy right now
    private bool IsWatchedByPlayer()
    {
        if (playerCamera == null) return false;

        Vector3 center = lookPoint != null ? lookPoint.position : transform.position + Vector3.up;
        float spread = settings.LookCheckSpread;

        if (IsPointVisible(center)) return true;
        if (IsPointVisible(center + Vector3.up * spread)) return true;
        if (IsPointVisible(center - Vector3.up * spread)) return true;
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

        int count = Physics.RaycastNonAlloc(from, dir / dist, sightHits, dist, settings.SightBlockMask, QueryTriggerInteraction.Ignore);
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
