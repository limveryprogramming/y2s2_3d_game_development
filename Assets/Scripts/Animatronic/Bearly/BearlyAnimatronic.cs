using System;
using System.Collections;
using UnityEngine;

// summary
// Bearly - door animatronic, walks to the approach / check point, teleports to the attack point in the dark.
//
// 1. Spawn (Rest Point): waits and rolls the dice.
// 2. Dice passes -> Approach Point ("started moving"): stands there and rolls again (skipped if not assigned).
//    He WALKS there (Run animation, facing the point) and turns Idle when he arrives (Walk Speed 0 = teleport).
// 3. Dice passes -> he walks to the CHECK POINT (in front of the door), then Idle, faces the player, pushes the door.
//    While the player is not holding the door (left click), it slowly opens by itself.
// 4. He checks the door for Attack Duration seconds (10):
//    - The player keeps the door FULLY closed for Hold To Defend Seconds (2) without letting go
//      -> defended right away: Bearly goes back to the spawn point, cooldown, rolls again.
//    - Time is up -> the room lights go OFF (Lights Off Seconds), in the dark he moves to the ATTACK POINT,
//      the lights come back on: he is in the room facing the player, stares for Reveal To Jumpscare Seconds (1)
//      -> jumpscare.
//    No check point assigned -> he checks at the attack point instead.
//
// Setup on the Bearly object:
// - AnimatronicPoints: Rest Point = bearlySpawnpoint, Approach Point = bearlyApproachpoint (optional),
//                      Attack Start Point = bearlyAttackpoint, Check Point = bearlyCheckpoint
// - Profile (AnimatronicProfile_Bearly): level / roll interval / start delay
// - Attack Settings (PhaseAttack_Bearly): Teleport To Attack ticked, Attack Duration...
// - Settings (BearlySettings): hold time, blackout, facing.
//   Face Yaw Offset: if the model looks sideways when it faces the player, turn it here (90 / -90 / 180).
// - Door can stay empty: it finds the AnimatronicDoor in the scene.
// - Animator (BearlyAnimController): Run (the "Run" bool) only while walking to a point, Idle when standing.
public class BearlyAnimatronic : AnimatronicPhaseLogic
{
    [Header("Bearly")]
    [Tooltip("Bearly's door rules (Create > Game > Animatronic > Bearly Settings).")]
    [SerializeField] private BearlySettings settings;

    [Tooltip("Scene object. Empty = the AnimatronicDoor in this scene is found automatically.")]
    [SerializeField] private AnimatronicDoor door;

    [Tooltip("Bearly is switched off in the scene before this step (default: after the Kitchen, at 6 AM).")]
    [SerializeField] private ObjectiveStage appearFromStage = ObjectiveStage.TurnOffPower;

    [Tooltip("Ticked = Bearly is invisible until he is activated (e.g. by Activate Together With).")]
    [SerializeField] private bool hideUntilActivated = false;

    [Tooltip("Turn Bearly on at the same moment this animatronic in the same scene turns on\n" +
             "(e.g. Kitchen: Sheepy, so both appear when the player walks into Sheepy's activation zone).\n" +
             "Only used when Activate On Start is not ticked.")]
    [SerializeField] private bool activateTogether = false;
    [SerializeField] private AnimatronicId activateTogetherWith = AnimatronicId.Sheepy;

    private AnimatronicBase partner;    // the animatronic we turn on together with (null = not used)

    public event Action LightsOut;      // the lights just went off (sound: power cut / footsteps)
    public event Action Revealed;       // the lights are back and Bearly is at the attack point (sound: sting)

    private Renderer[] renderers;
    private Coroutine revealRoutine;
    private bool standingAtDoor;        // revealed at the attack point, pushing
    private bool walking;               // walking to walkTarget (Run animation)
    private Vector3 walkTarget;
    private bool doorCheckOnArrival;    // walking to the check point: push the door when he gets there

    private static readonly int RunHash = Animator.StringToHash("Run");

    // Bearly only shows up once the Kitchen is done (6 AM -> Turn Off Power). Before that he is not in
    // any room at all (Hallway, StoreRoom while turning the power on, Kitchen).
    public override bool HiddenAtCurrentStage
    {
        get { return NightObjective.IsBefore(NightObjective.Stage, appearFromStage); }
    }

    protected override void Awake()
    {
        // always initialise first: if anything switches him back on later, nothing is null
        base.Awake();
        if (RequireSettings(settings, "Bearly Settings"))
        {
            renderers = GetComponentsInChildren<Renderer>();
            // Bearly is a prefab and the door is a scene object, so the prefab cannot keep a reference to it.
            // If nothing is assigned on the scene instance, find the AnimatronicDoor in the current scene.
            if (door == null) door = FindAnyObjectByType<AnimatronicDoor>();
            if (door == null) Debug.LogWarning(name + ": no AnimatronicDoor found in this scene, Bearly cannot push / check a door.", this);
        }

        // Listen from Awake (not OnEnable): he may be switched off right below and must still hear the
        // stage move on, e.g. the player walks into the Kitchen before the food is fetched (stage GetFood),
        // then the stage becomes Cook while still in the Kitchen.
        NightObjective.StageChanged += HandleStageChanged;

        // hide AFTER init (AnimatronicLevelManager also keeps him off while HiddenAtCurrentStage is true)
        if (HiddenAtCurrentStage)
        {
            Debug.Log("[Bearly] hidden until " + appearFromStage + " (now " + NightObjective.Stage + ")");
            gameObject.SetActive(false);
        }
    }

    protected override void Start()
    {
        base.Start();
        if (IsActive) return;   // Activate On Start

        if (hideUntilActivated) SetVisible(false);
        if (activateTogether) LinkToPartner();
    }

    // find the partner animatronic in this scene and turn on when it turns on
    private void LinkToPartner()
    {
        foreach (AnimatronicBase body in FindObjectsByType<AnimatronicBase>(FindObjectsInactive.Include))
        {
            if (body == this || body.gameObject.scene != gameObject.scene) continue;
            if (!body.HasProfile || body.Id != activateTogetherWith) continue;
            partner = body;
            break;
        }

        if (partner == null)
        {
            Debug.LogWarning(name + ": no " + activateTogetherWith + " in this scene, Bearly is never activated.", this);
            return;
        }

        if (partner.IsActive)
        {
            Activate();
            return;
        }

        partner.Activated += HandlePartnerActivated;
        Debug.Log("[Bearly] waiting for " + partner.name + " to be activated");
    }

    private void HandlePartnerActivated()
    {
        partner.Activated -= HandlePartnerActivated;
        Activate();
    }

    private void OnDestroy()
    {
        NightObjective.StageChanged -= HandleStageChanged;
        if (partner != null) partner.Activated -= HandlePartnerActivated;
    }

    // The night reached his step while this scene is already loaded: switch him back on
    // (only if tonight's level for this room is above 0, the same rule AnimatronicLevelManager uses).
    private void HandleStageChanged(ObjectiveStage stage)
    {
        if (this == null || gameObject.activeSelf || HiddenAtCurrentStage) return;

        AnimatronicDice dice = GetComponent<AnimatronicDice>();
        if (dice != null && dice.Level <= 0) return;

        Debug.Log("[Bearly] stage reached " + stage + ", appearing now");
        gameObject.SetActive(true);     // Start runs now: links to his partner / waits as usual
    }

    protected override void OnActivated()
    {
        SetVisible(true);
        Dice.Log("activated, waiting at the spawn point");
        base.OnActivated();
    }

    // dice passed, he left the spawn point and stands at the approach point
    protected override void OnApproachStarted()
    {
        SetRunning(true);
        GameAudioLibrary lib = GameSfx.Lib;
        if (lib != null) GameSfx.PlayAt(lib.animatronicMove, transform.position, lib.animatronicVolume, 2f, 25f);
    }

    // the door check happens at the check point (falls back to the attack point)
    protected override Vector3 AttackPosition
    {
        get { return Points != null && Points.HasCheckPoint ? Points.GetCheckPosition(AttackStartPosition) : AttackStartPosition; }
    }

    // Walk (Run animation, facing the point) to the approach point / check point instead of teleporting.
    // Walk Speed 0 in BearlySettings = teleport like before.
    protected override void MoveToPoint(Vector3 position)
    {
        if (settings.WalkSpeed <= 0f)
        {
            base.MoveToPoint(position);
            return;
        }

        walkTarget = FloorPosition(position);
        walking = true;
        SetRunning(true);
    }

    // the check point: walk there first, then push the door once he arrives
    protected override void OnAttackStarted()
    {
        SetVisible(true);
        if (walking)
        {
            doorCheckOnArrival = true;
            // the walk does not eat into the time the player has to hold the door
            ExtendAttack(Vector3.Distance(transform.position, walkTarget) / settings.WalkSpeed);
            Dice.Log("walking to the check point");
            return;
        }

        BeginDoorCheck();
    }

    // at the check point: Idle, look at the player and push the door
    private void BeginDoorCheck()
    {
        SetRunning(false);
        if (settings.FacePlayer) FacePlayer();
        standingAtDoor = true;

        if (door != null) door.BeginPush(settings.HoldToDefendSeconds);   // AnimatronicDoorAudio knocks
        NightDialogue.Trigger(GameAudioLibrary.NightTrigger.BearlyAtDoor);
        Dice.Log("at the check point, checking the door. Hold it closed for " + settings.HoldToDefendSeconds + "s!");
    }

    // one frame of walking: turn toward the point, step toward it, Idle when there
    private void UpdateWalk()
    {
        Vector3 flat = walkTarget - transform.position;
        flat.y = 0f;
        if (flat.sqrMagnitude > 0.0001f)
        {
            Quaternion look = Quaternion.LookRotation(flat) * Quaternion.Euler(0f, settings.FaceYawOffset, 0f);
            transform.rotation = settings.WalkTurnSpeed <= 0f
                ? look
                : Quaternion.RotateTowards(transform.rotation, look, settings.WalkTurnSpeed * Time.deltaTime);
        }

        transform.position = Vector3.MoveTowards(transform.position, walkTarget, settings.WalkSpeed * Time.deltaTime);
        if ((transform.position - walkTarget).sqrMagnitude > 0.0001f) return;

        // arrived
        walking = false;
        SetRunning(false);
        if (doorCheckOnArrival)
        {
            doorCheckOnArrival = false;
            BeginDoorCheck();
        }
    }

    private void StopWalking()
    {
        walking = false;
        doorCheckOnArrival = false;
    }

    // failed: lights off, in the dark to the attack point, lights on -> jumpscare
    private IEnumerator AttackInTheDark()
    {
        SetVisible(false);
        RoomBlackout.Set(true);
        Dice.Log("lights OFF");
        LightsOut?.Invoke();

        TeleportTo(AttackStartPosition);
        yield return new WaitForSeconds(settings.LightsOffSeconds);

        RoomBlackout.Set(false);
        yield return RevealThenJumpscare();
    }

    // in the room facing the player: stand and stare for Reveal To Jumpscare Seconds, then jumpscare
    private IEnumerator RevealThenJumpscare()
    {
        ShowAtAttackPoint();
        SetRunning(false);

        float wait = settings.RevealToJumpscareSeconds;
        if (wait > 0f) Dice.Log("in the room, staring at the player for " + wait + "s");
        for (float t = 0f; t < wait && !HasJumpscared; t += Time.deltaTime)
        {
            if (settings.FacePlayer) FacePlayer();
            yield return null;
        }

        revealRoutine = null;
        if (HasJumpscared) yield break;   // the player walked into him while he was staring
        Dice.Log("JUMPSCARE! The door was not held closed in time.");
        TriggerJumpscare();
    }

    private void ShowAtAttackPoint()
    {
        TeleportTo(AttackStartPosition);
        SetVisible(true);
        if (settings.FacePlayer) FacePlayer();
        Revealed?.Invoke();
    }

    protected override void Tick()
    {
        base.Tick();
        if (walking) UpdateWalk();
        else if (standingAtDoor && settings.FacePlayer && settings.KeepFacingPlayer) FacePlayer();
    }

    // leave as soon as the player has held the door closed long enough
    protected override bool ShouldEndAttackEarly()
    {
        return !walking && standingAtDoor && HasHeldLongEnough();
    }

    protected override bool IsDefenseSuccessful()
    {
        StopReveal();
        StopWalking();
        standingAtDoor = false;

        bool defended = HasHeldLongEnough();
        if (door != null) door.EndPush();

        if (defended)
        {
            Dice.Log("the door was held closed for " + settings.HoldToDefendSeconds + "s -> leaving");
            return true;
        }

        Dice.Log("time is up, the door was not held closed long enough -> attack");
        return false;
    }

    protected override void OnDefended()
    {
        // always go back to the spawn (rest) point, even if Return To Spawn When Defended is unticked
        // in the attack settings. EndAttack (called right after this) then starts the cooldown.
        StopWalking();
        TeleportTo(RestPosition);
        transform.rotation = SpawnRotation;
        SetVisible(true);
        SetRunning(false);
        Debug.Log("[" + name + "] DEFENSE SUCCESS! The door was held closed -> back to the spawn point");
    }

    protected override void OnDefenseFailed()
    {
        StopReveal();
        revealRoutine = StartCoroutine(settings.LightsOffSeconds > 0f ? AttackInTheDark() : RevealThenJumpscare());
    }

    // Bearly switched off or hidden (e.g. level 0 for this night -> AnimatronicLevelManager hides it, or the
    // scene unloads) while it was pushing: let go of the door and bring the lights back.
    private void OnDisable()
    {
        StopReveal();
        StopWalking();
        standingAtDoor = false;
        if (door != null && door.IsBeingPushed) door.EndPush();
    }

    // another animatronic jumpscared the player: cancel the door check / lights-off attack and bring the lights back
    protected override void OnFrozenByOtherJumpscare()
    {
        StopReveal();
        StopWalking();
        standingAtDoor = false;
        if (door != null && door.IsBeingPushed) door.EndPush();
        SetRunning(false);
    }

    protected override void OnReset()
    {
        base.OnReset();
        StopReveal();
        StopWalking();
        standingAtDoor = false;
        if (door != null) door.EndPush();
        SetVisible(!hideUntilActivated);   // reset = not active anymore, so hidden again if he hides until activated
        SetRunning(false);
    }

    // cancel a blackout in progress and make sure the lights are on again
    private void StopReveal()
    {
        if (revealRoutine != null)
        {
            StopCoroutine(revealRoutine);
            revealRoutine = null;
            RoomBlackout.Set(false);
        }
    }

    private void FacePlayer()
    {
        if (Player == null) return;

        Vector3 dir = Player.position - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return;

        transform.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(0f, settings.FaceYawOffset, 0f);
    }

    private bool HasHeldLongEnough()
    {
        return door != null && door.HeldClosedTime >= settings.HoldToDefendSeconds;
    }

    // Idle <-> Run in BearlyAnimController
    private void SetRunning(bool running)
    {
        if (animator != null && animator.runtimeAnimatorController != null) animator.SetBool(RunHash, running);
    }

    private void SetVisible(bool visible)
    {
        if (renderers == null) return;
        foreach (Renderer r in renderers)
        {
            if (r != null) r.enabled = visible;
        }
    }
}
