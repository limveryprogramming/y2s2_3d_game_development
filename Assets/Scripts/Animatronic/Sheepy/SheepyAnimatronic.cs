using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Sheepy (Freezer Room animatronic) - "red light, green light" style
//
// Resting:   Sheepy waits at its rest point. Every few seconds the dice is rolled.
//            When the dice passes (and the player is not looking), an attack begins.
// Attacking: Sheepy goes to the attack start point, then runs straight at the player.
//            - player NOT looking: Sheepy runs toward the player, facing along its NavMesh path (not straight at the player).
//            - player starts looking: Sheepy keeps running for a short delay (0.2s by default)
//                                     so the player actually sees it run, freezes for a moment, then slowly backs away in steps
//                                     (back away a bit, pause, back away a bit, pause...), walking backwards along its path,
//                                     walk back animation, slower than running.
//            - player looks away again: Sheepy starts running at the player again.
//            - backed all the way to the attack start point while still watched: the attack ends
//                                     and Sheepy goes back to its rest point.
// Touches the player: jumpscare (handled in AnimatronicBase).
//
// Hide While Resting (Kitchen): Sheepy is invisible while it rests.
//            - Dice passes: lights off -> Sheepy appears at the attack start point in the dark -> lights on -> chase.
//            - Backed all the way to the attack start point (e.g. RetreativePoint): lights off -> vanishes -> lights on.
//            The first appearance in the room switches off the whole room (RoomBlackout, with the sting);
//            later ones only switch off the Local Lights (e.g. sheepyLights). No Local Lights = whole room every time.
//            Sheepy is frozen and cannot jumpscare while the lights are off.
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
    private enum Mode { Resting, Chasing, Retreating, InTheDark }

    [Header("Sheepy")]
    [Tooltip("Sheepy's numbers (Create > Game > Animatronic > Sheepy Settings).")]
    [SerializeField] private SheepySettings settings;

    [Header("Vision (scene objects)")]
    [Tooltip("Empty = Camera.main.")]
    [SerializeField] private Camera playerCamera;
    [Tooltip("The point the player has to see (empty = own position + 1m).")]
    [SerializeField] private Transform lookPoint;

    [Header("Appear / Vanish In The Dark (scene)")]
    [Tooltip("Ticked = Sheepy is invisible while resting. It appears (lights off -> on) when it attacks,\n" +
             "and vanishes (lights off -> on) when it has backed all the way to the attack start point.")]
    [SerializeField] private bool hideWhileResting = false;
    [Tooltip("Lights switched off for the appear / vanish after the first one (e.g. sheepyLights). " +
             "Every Light under these objects is used. Empty = the whole room every time.")]
    [SerializeField] private Transform[] localLights;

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

    private Renderer[] bodyRenderers;
    private Collider[] bodyColliders;
    private bool[] colliderStartEnabled;
    private bool visible = true;
    private bool appearedOnce;                  // the first appearance in this room switches off the whole room
    private Coroutine darkRoutine;
    private bool roomBlackoutByMe;              // we switched RoomBlackout on and must switch it back
    private readonly List<Light> localLightsOff = new List<Light>();   // the local lights we switched off

    // hidden mode always teleports between the rest point and the attack start point (nobody sees it walk)
    private bool Teleports
    {
        get { return settings.TeleportBetweenRestAndAttack || hideWhileResting; }
    }

    protected override void Awake()
    {
        base.Awake();
        dice = GetComponent<AnimatronicDice>();
        if (playerCamera == null) playerCamera = Camera.main;
        RequireSettings(settings, "Sheepy Settings");

        // Sheepy turns itself (UpdateFacing) so it always faces the player while running.
        if (Agent != null) Agent.updateRotation = false;

        bodyRenderers = GetComponentsInChildren<Renderer>(true);
        bodyColliders = GetComponentsInChildren<Collider>(true);
        colliderStartEnabled = new bool[bodyColliders.Length];
        for (int i = 0; i < bodyColliders.Length; i++) colliderStartEnabled[i] = bodyColliders[i].enabled;
    }

    protected override void Start()
    {
        base.Start();
        // not activated yet: it must not stand visible at the rest point either
        if (hideWhileResting) SetVisible(false);
    }

    private void OnDisable()
    {
        // turned off in the middle of a blackout (level 0, scene change): never leave the lights off
        StopDark();
    }

    // touching the player in the dark / while hidden does nothing
    protected override bool CanJumpscare()
    {
        return visible && mode != Mode.InTheDark;
    }

    protected override void OnActivated()
    {
        attackStarted = false;
        dice.ResetGuarantee();
        SetMode(Mode.Resting);
        currentAnimState = 0;
        PlayAnimState(IdleStateHash);
        if (hideWhileResting) SetVisible(false);
    }

    // another animatronic jumpscared the player: cancel an appear / vanish and switch its lights back on
    protected override void OnFrozenByOtherJumpscare()
    {
        StopDark();
        SetPlaybackSpeed(0f);
    }

    protected override void OnReset()
    {
        StopDark();
        SetVisible(!hideWhileResting);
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
        // the appear / vanish runs in its own coroutine, Sheepy stands still meanwhile
        if (mode == Mode.InTheDark) return;

        // an invisible Sheepy cannot be watched
        bool watched = visible && IsWatchedByPlayer();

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

        // running: face along its NavMesh path (around corners, not straight at the player through walls);
        // backing away: its back leads along the path, so it walks backwards the way it came
        if (mode == Mode.Chasing)
            FaceAlongPath(attackStarted ? Player.position : AttackStartPosition, settings.TurnSpeed);
        else if (mode == Mode.Retreating)
            FaceAlongPath(Player.position, settings.TurnSpeed, true);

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

        if (hideWhileResting)
        {
            // lights off -> appear at the attack start point -> lights on -> chase
            darkRoutine = StartCoroutine(AppearInTheDark());
            return;
        }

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

        StartChase();
    }

    private void StartChase()
    {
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
            if (retreatingToRest || Teleports) EndAttack();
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
        if (hideWhileResting)
        {
            // lights off -> vanish -> lights on
            darkRoutine = StartCoroutine(VanishInTheDark());
            return;
        }

        FinishEndAttack();
    }

    private void FinishEndAttack()
    {
        TeleportTo(RestPosition);
        attackStarted = false;
        dice.ResetGuarantee();   // refresh the guarantee countdown
        dice.Log("attack ended, back at the rest point");
        SetMode(Mode.Resting);
    }

    // ---------- appear / vanish in the dark ----------

    private IEnumerator AppearInTheDark()
    {
        SetMode(Mode.InTheDark);
        bool first = !appearedOnce;
        appearedOnce = true;
        dice.Log(first ? "lights OFF (whole room), appearing" : "lights OFF, appearing");

        LightsOff(first);
        TeleportTo(AttackStartPosition);
        FaceFirstPathCorner(Player.position);    // already facing the way it will run
        SetVisible(true);
        currentAnimState = 0;
        PlayAnimState(MoveStateHash);
        SetPlaybackSpeed(0f);           // stands in the run pose when the lights come back

        yield return new WaitForSeconds(first ? settings.FirstLightsOffSeconds : settings.LightsOffSeconds);

        LightsOn();
        darkRoutine = null;
        attackStarted = true;
        StartChase();
    }

    private IEnumerator VanishInTheDark()
    {
        SetMode(Mode.InTheDark);
        dice.Log("lights OFF, vanishing");

        LightsOff(false);
        yield return new WaitForSeconds(settings.LightsOffSeconds);

        SetVisible(false);
        LightsOn();
        darkRoutine = null;
        FinishEndAttack();
    }

    // wholeRoom = RoomBlackout (with the sting). Otherwise only the local lights (falls back to the whole room).
    // If the room is already dark (e.g. Bearly's blackout) nothing is switched, Sheepy just uses the darkness.
    private void LightsOff(bool wholeRoom)
    {
        if (RoomBlackout.IsOn) return;

        if (!wholeRoom && HasLocalLights())
        {
            localLightsOff.Clear();
            foreach (Transform root in localLights)
            {
                if (root == null) continue;
                foreach (Light l in root.GetComponentsInChildren<Light>())
                {
                    if (!l.enabled) continue;
                    l.enabled = false;
                    localLightsOff.Add(l);
                }
            }
            PlayLightSound(false);
            return;
        }

        RoomBlackout.Set(true);
        roomBlackoutByMe = true;
    }

    private void LightsOn()
    {
        if (roomBlackoutByMe)
        {
            roomBlackoutByMe = false;
            RoomBlackout.Set(false);
        }

        if (localLightsOff.Count > 0)
        {
            foreach (Light l in localLightsOff)
            {
                if (l != null) l.enabled = true;
            }
            localLightsOff.Clear();
            PlayLightSound(true);
        }
    }

    private bool HasLocalLights()
    {
        if (localLights == null) return false;
        foreach (Transform root in localLights)
        {
            if (root != null) return true;
        }
        return false;
    }

    // switch click at Sheepy's position (no sting, that is only for the whole room)
    private void PlayLightSound(bool on)
    {
        GameAudioLibrary lib = GameSfx.Lib;
        if (lib == null) return;
        GameSfx.PlayAt(on ? lib.lightsOn : lib.lightsOff, transform.position, lib.lightsVolume, 2f, 25f);
    }

    // cancel a running appear / vanish and give the lights back
    private void StopDark()
    {
        if (darkRoutine != null) StopCoroutine(darkRoutine);
        darkRoutine = null;
        LightsOn();
    }

    // show / hide the model; colliders follow so an invisible Sheepy cannot be bumped into
    private void SetVisible(bool show)
    {
        visible = show;
        if (bodyRenderers != null)
        {
            foreach (Renderer r in bodyRenderers)
            {
                if (r != null) r.enabled = show;
            }
        }
        if (bodyColliders != null)
        {
            for (int i = 0; i < bodyColliders.Length; i++)
            {
                if (bodyColliders[i] != null) bodyColliders[i].enabled = show && colliderStartEnabled[i];
            }
        }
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

            case Mode.InTheDark:
                Mover.Halt();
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
