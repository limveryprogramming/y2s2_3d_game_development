using System;
using System.Collections;
using UnityEngine;

// summary
// Bearly - door animatronic, moves only by teleporting.
//
// 1. Spawn (Rest Point): waits and rolls the dice.
// 2. Dice passes -> Approach Point ("started moving"): stands there and rolls again (skipped if not assigned).
// 3. Dice passes -> he moves to the CHECK POINT (in front of the door), facing the player, and pushes the door.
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
// - Animator (BearlyAnimController): Idle at the spawn point, Run (the "Run" bool) once he has left it
//   (approach point, check point, attack point). Back at the spawn point -> Idle again.
public class BearlyAnimatronic : AnimatronicPhaseLogic
{
    [Header("Bearly")]
    [Tooltip("Bearly's door rules (Create > Game > Animatronic > Bearly Settings).")]
    [SerializeField] private BearlySettings settings;

    [Tooltip("Scene object. Empty = the AnimatronicDoor in this scene is found automatically.")]
    [SerializeField] private AnimatronicDoor door;

    public event Action LightsOut;      // the lights just went off (sound: power cut / footsteps)
    public event Action Revealed;       // the lights are back and Bearly is at the attack point (sound: sting)

    private Renderer[] renderers;
    private Coroutine revealRoutine;
    private bool standingAtDoor;        // revealed at the attack point, pushing

    private static readonly int RunHash = Animator.StringToHash("Run");

    protected override void Awake()
    {
        base.Awake();
        if (!RequireSettings(settings, "Bearly Settings")) return;
        renderers = GetComponentsInChildren<Renderer>();
        // Bearly is a prefab and the door is a scene object, so the prefab cannot keep a reference to it.
        // If nothing is assigned on the scene instance, find the AnimatronicDoor in the current scene.
        if (door == null) door = FindAnyObjectByType<AnimatronicDoor>();
        if (door == null) Debug.LogWarning(name + ": no AnimatronicDoor found in this scene, Bearly cannot push / check a door.", this);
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

    // at the check point: look at the player and push the door
    protected override void OnAttackStarted()
    {
        SetVisible(true);
        if (settings.FacePlayer) FacePlayer();
        standingAtDoor = true;
        SetRunning(true);

        if (door != null) door.BeginPush(settings.HoldToDefendSeconds);   // AnimatronicDoorAudio knocks
        NightDialogue.Trigger(GameAudioLibrary.NightTrigger.BearlyAtDoor);
        Dice.Log("at the check point, checking the door. Hold it closed for " + settings.HoldToDefendSeconds + "s!");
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
        if (standingAtDoor && settings.FacePlayer && settings.KeepFacingPlayer) FacePlayer();
    }

    // leave as soon as the player has held the door closed long enough
    protected override bool ShouldEndAttackEarly()
    {
        return HasHeldLongEnough();
    }

    protected override bool IsDefenseSuccessful()
    {
        StopReveal();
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
        standingAtDoor = false;
        if (door != null && door.IsBeingPushed) door.EndPush();
    }

    protected override void OnReset()
    {
        base.OnReset();
        StopReveal();
        standingAtDoor = false;
        if (door != null) door.EndPush();
        SetVisible(true);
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
