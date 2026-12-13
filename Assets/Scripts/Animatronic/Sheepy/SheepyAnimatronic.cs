using UnityEngine;
using UnityEngine.AI;

// Sheepy (Freezer Room animatronic) - "red light, green light" style
//
// Resting:   Sheepy waits at its rest point. Every few seconds the dice is rolled.
//            When the dice passes (and the player is not looking), an attack begins.
// Attacking: Sheepy goes to the attack start point, then runs straight at the player.
//            - player NOT looking: Sheepy runs toward the player, facing the player.
//            - player starts looking: Sheepy keeps running for a short delay (0.2s by default)
//                                     so the player actually sees it run, freezes for a moment, then slowly backs away in steps
//                                     (back away a bit, pause, back away a bit, pause...), still facing the player,
//                                     walk back animation, slower than running.
//            - player looks away again: Sheepy starts running at the player again.
//            - backed all the way to the attack start point while still watched: the attack ends
//                                     and Sheepy goes back to its rest point.
// Touches the player: jumpscare (handled in AnimatronicBase).
//
// The rest point and attack start point come from the optional AnimatronicPoints component.
// Without it, Sheepy rests and attacks from its starting position.
//
// Data: Profile (AnimatronicProfile_Sheepy) + Settings (SheepySettings). Scene things (camera, look point) stay here.
//
// Animator (Assets/Animation/Sheepy/SheepyAnimController, built by Tools > Animatronic > Setup Sheepy Model):
// - Idle state     = "idle anim sheep" (default state): only while Sheepy rests at its rest point.
// - Move state     = "sheep run criticed" (looping): running at the player.
//                    Also the statue pose of the freeze before backing away (PlaybackSpeed 0).
// - WalkBack state = "walk back sheep" (looping): backing away while watched (paused between steps).
//   Move and WalkBack use the PlaybackSpeed parameter as their speed (0 = frozen in place).
// - Jumpscare   = "js sheep", from Any State on the Jumpscare trigger.
// - Active (bool) is set by AnimatronicBase.
[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(AnimatronicDice))]
public class SheepyAnimatronic : AnimatronicBase
{
    private enum Mode { Resting, Chasing, Retreating }

    [Header("Sheepy")]
    [Tooltip("Sheepy's numbers (Create > Game > Animatronic > Sheepy Settings).")]
    [SerializeField] private SheepySettings settings;

    [Header("Vision (scene objects)")]
    [Tooltip("Empty = Camera.main.")]
    [SerializeField] private Camera playerCamera;
    [Tooltip("The point the player has to see (empty = own position + 1m).")]
    [SerializeField] private Transform lookPoint;

    private static readonly int PlaybackSpeedHash = Animator.StringToHash("PlaybackSpeed");
    private static readonly int IdleStateHash = Animator.StringToHash("Idle");
    private static readonly int MoveStateHash = Animator.StringToHash("Move");
    private static readonly int WalkBackStateHash = Animator.StringToHash("WalkBack");
    private const float AnimFadeSeconds = 0.15f;

    private int currentAnimState;   // the state we last asked the Animator for (0 = none yet)

    private AnimatronicDice dice;
    private Mode mode = Mode.Resting;

    private bool attackStarted;     // true once Sheepy has reached the attack start point
    private bool attackReady;       // the dice passed, waiting for the player to look away before starting
    private bool wasWatched;        // only used to print a log when this changes
    private float restTimer;

    private bool reacting;          // the player is looking, Sheepy still runs until reactionTimer runs out
    private float reactionTimer;
    private bool retreatingToRest;  // false = back to the attack start point, true = all the way to the rest point
    private bool retreatPaused;     // standing still between two back-away steps (or the freeze before the first one)
    private bool retreatStepped;    // false during the freeze before the first back-away step
    private float retreatPauseTimer;
    private Vector3 retreatStepStart;

    private readonly RaycastHit[] sightHits = new RaycastHit[8];

    protected override void Awake()
    {
        base.Awake();
        dice = GetComponent<AnimatronicDice>();
        if (playerCamera == null) playerCamera = Camera.main;
        RequireSettings(settings, "Sheepy Settings");

        // Sheepy turns itself (UpdateFacing) so it always faces the player while running.
        if (Agent != null) Agent.updateRotation = false;
    }

    protected override void OnActivated()
    {
        attackStarted = false;
        dice.ResetGuarantee();
        SetMode(Mode.Resting);
        currentAnimState = 0;
        PlayAnimState(IdleStateHash);
    }

    protected override void OnReset()
    {
        mode = Mode.Resting;
        attackStarted = false;
        attackReady = false;
        reacting = false;
        SetPlaybackSpeed(0f);
        currentAnimState = 0;           // the jumpscare took over the Animator, pick the state again
        PlayAnimState(IdleStateHash);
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
                UpdateChasing(watched);
                break;

            case Mode.Retreating:
                UpdateRetreating(watched);
                break;
        }

        // running: face where it runs; backing away: keep looking at the player
        if (mode == Mode.Chasing)
            TurnTowards(attackStarted ? Player.position : AttackStartPosition, settings.TurnSpeed);
        else if (mode == Mode.Retreating)
            TurnTowards(Player.position, settings.TurnSpeed);

        UpdateAnimation();
    }

    // Resting = idle, chasing = run, retreating = walk back.
    // The freeze before backing away keeps the run pose (statue), the pauses between steps keep the walk back pose.
    private void UpdateAnimation()
    {
        switch (mode)
        {
            case Mode.Resting:
                PlayAnimState(IdleStateHash);
                break;

            case Mode.Chasing:
                PlayAnimState(MoveStateHash);
                SetPlaybackSpeed(1f);
                break;

            case Mode.Retreating:
                PlayAnimState(retreatStepped ? WalkBackStateHash : MoveStateHash);
                SetPlaybackSpeed(retreatPaused ? 0f : settings.RetreatAnimSpeed);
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

        GameAudioLibrary lib = GameSfx.Lib;
        if (lib != null) GameSfx.PlayAt(lib.animatronicMove, transform.position, lib.animatronicVolume * lib.sheepyVolume, 2f, 25f);
    }

    // ---------- chasing: "green light", run toward the player ----------

    private void UpdateChasing(bool watched)
    {
        if (watched)
        {
            // just got seen: keep running a little so the player sees it run, then freeze
            if (!reacting)
            {
                reacting = true;
                reactionTimer = settings.RandomLookReactionDelay();
            }

            reactionTimer -= Time.deltaTime;
            if (reactionTimer <= 0f)
            {
                StartRetreat();
                return;
            }
        }
        else
        {
            reacting = false;
        }

        Vector3 target = Player.position;

        if (!attackStarted)
        {
            // still walking to the attack start point
            if (IsNear(AttackStartPosition)) attackStarted = true;
            else target = AttackStartPosition;
        }

        Mover.MoveTowards(target, settings.RepathInterval);
    }

    // ---------- watched: "red light", slowly back away ----------

    private void StartRetreat()
    {
        // never reached the attack start point (was still walking there): back off to the rest point
        retreatingToRest = !attackStarted;
        dice.Log("seen, freezing then backing away");
        SetMode(Mode.Retreating);

        GameAudioLibrary lib = GameSfx.Lib;
        if (lib != null) GameSfx.PlayAt(lib.sheepyRetreatLaugh, transform.position, lib.animatronicVolume * lib.sheepyVolume, 2f, 25f);
        NightDialogue.Trigger(GameAudioLibrary.NightTrigger.SheepySeen);

        // stand still like a statue first, then start backing away
        retreatPaused = true;
        retreatStepped = false;
        retreatPauseTimer = settings.FreezeBeforeRetreat;
        Mover.Halt();
    }

    private void UpdateRetreating(bool watched)
    {
        if (!watched)
        {
            // player looked away, run at them again
            SetMode(Mode.Chasing);
            return;
        }

        if (retreatPaused)
        {
            retreatPauseTimer -= Time.deltaTime;
            if (retreatPauseTimer <= 0f)
            {
                // pause / freeze is over, back away a step
                retreatPaused = false;
                retreatStepped = true;
                retreatStepStart = transform.position;
                Mover.Go(settings.RetreatSpeed);
            }
            return;
        }

        Vector3 target = retreatingToRest ? RestPosition : AttackStartPosition;

        if (IsNear(target))
        {
            // back at the attack start point and still watched: the attack ends
            if (retreatingToRest || settings.TeleportBetweenRestAndAttack) EndAttack();
            else retreatingToRest = true;   // keep backing away to the rest point
            return;
        }

        Mover.MoveTowards(target, settings.RepathInterval);

        if (Vector3.Distance(transform.position, retreatStepStart) >= settings.RetreatStepDistance)
        {
            // backed away far enough, pause here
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
        reacting = false;
        retreatPaused = false;
        retreatStepped = true;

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

    // cross-fade to an Animator state, only when it changes
    private void PlayAnimState(int stateHash)
    {
        if (currentAnimState == stateHash) return;
        if (animator == null || animator.runtimeAnimatorController == null) return;
        if (!animator.HasState(0, stateHash)) return;

        currentAnimState = stateHash;
        animator.CrossFadeInFixedTime(stateHash, AnimFadeSeconds);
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
