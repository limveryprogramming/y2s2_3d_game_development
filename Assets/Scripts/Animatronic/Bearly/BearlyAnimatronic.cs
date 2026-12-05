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
//      the lights come back on: he is there facing the player -> jumpscare.
//    No check point assigned -> he checks at the attack point instead.
//
// Setup on the Bearly object:
// - AnimatronicPoints: Rest Point = bearlySpawnpoint, Approach Point = bearlyApproachpoint (optional),
//                      Attack Start Point = bearlyAttackpoint, Check Point = bearlyCheckpoint
// - AnimatronicDice:   level / roll interval / start delay
// - This script:       tick Teleport To Attack. Door can stay empty: it finds the AnimatronicDoor in the scene.
//                      Face Yaw Offset: if the model looks sideways when it faces the player, turn it here (90 / -90 / 180).
public class BearlyAnimatronic : AnimatronicPhaseLogic
{
    [Header("Bearly")]
    [SerializeField] private AnimatronicDoor door;

    [Tooltip("How long the player must keep the door fully closed (without letting go) to make Bearly leave.")]
    [SerializeField] private float holdToDefendSeconds = 2f;

    [Header("Appear In The Dark")]
    [Tooltip("When he goes from the check point to the attack point the room lights are off this long; " +
             "he shows up (and jumpscares) when they come back. 0 = no blackout.")]
    [Min(0f)]
    [SerializeField] private float lightsOffSeconds = 1.5f;

    [Tooltip("Turn to face the player when he shows up at the door.")]
    [SerializeField] private bool facePlayer = true;
    [Tooltip("Keep turning toward the player while he stands at the attack point.")]
    [SerializeField] private bool keepFacingPlayer = true;
    [Tooltip("Extra turn (degrees) if the model's front is not its blue Z axis.")]
    [SerializeField] private float faceYawOffset = 0f;

    public event Action LightsOut;      // the lights just went off (sound: power cut / footsteps)
    public event Action Revealed;       // the lights are back and Bearly is at the attack point (sound: sting)

    private Renderer[] renderers;
    private Coroutine revealRoutine;
    private bool standingAtDoor;        // revealed at the attack point, pushing

    public override AnimatronicId Id
    {
        get { return AnimatronicId.Bearly; }
    }

    protected override void Awake()
    {
        base.Awake();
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

    // the door check happens at the check point (falls back to the attack point)
    protected override Vector3 AttackPosition
    {
        get { return Points != null && Points.HasCheckPoint ? Points.GetCheckPosition(AttackStartPosition) : AttackStartPosition; }
    }

    // at the check point: look at the player and push the door
    protected override void OnAttackStarted()
    {
        SetVisible(true);
        if (facePlayer) FacePlayer();
        standingAtDoor = true;

        if (door != null) door.BeginPush(holdToDefendSeconds);
        Dice.Log("at the check point, checking the door. Hold it closed for " + holdToDefendSeconds + "s!");
    }

    // failed: lights off, in the dark to the attack point, lights on -> jumpscare
    private IEnumerator AttackInTheDark()
    {
        SetVisible(false);
        RoomBlackout.Set(true);
        Dice.Log("lights OFF");
        LightsOut?.Invoke();

        TeleportTo(AttackStartPosition);
        yield return new WaitForSeconds(lightsOffSeconds);

        RoomBlackout.Set(false);
        revealRoutine = null;
        ShowAtAttackPoint();
        Dice.Log("JUMPSCARE! The door was not held closed in time.");
        TriggerJumpscare();
    }

    private void ShowAtAttackPoint()
    {
        TeleportTo(AttackStartPosition);
        SetVisible(true);
        if (facePlayer) FacePlayer();
        Revealed?.Invoke();
    }

    protected override void Tick()
    {
        base.Tick();
        if (standingAtDoor && facePlayer && keepFacingPlayer) FacePlayer();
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
            Dice.Log("the door was held closed for " + holdToDefendSeconds + "s -> leaving");
            return true;
        }

        Dice.Log("time is up, the door was not held closed long enough -> attack");
        return false;
    }

    protected override void OnDefended()
    {
        // EndAttack (called right after this) teleports Bearly back to the spawn point
        SetVisible(true);
        transform.rotation = SpawnRotation;
        Debug.Log("[" + name + "] DEFENSE SUCCESS! The door was held closed -> back to the spawn point");
    }

    protected override void OnDefenseFailed()
    {
        StopReveal();
        if (lightsOffSeconds > 0f)
        {
            revealRoutine = StartCoroutine(AttackInTheDark());
            return;
        }

        ShowAtAttackPoint();
        Dice.Log("JUMPSCARE! The door was not held closed in time.");
        TriggerJumpscare();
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

        transform.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(0f, faceYawOffset, 0f);
    }

    private bool HasHeldLongEnough()
    {
        return door != null && door.HeldClosedTime >= holdToDefendSeconds;
    }

    private void SetVisible(bool visible)
    {
        foreach (Renderer r in renderers)
        {
            if (r != null) r.enabled = visible;
        }
    }
}
