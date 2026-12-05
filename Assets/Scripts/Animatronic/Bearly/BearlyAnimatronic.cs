using System;
using System.Collections;
using UnityEngine;

// summary
// Bearly - door animatronic, moves only by teleporting.
//
// 1. (point 1) Waits at the spawn point (rest point) and rolls the dice.
// 1b. (optional Approach Point on AnimatronicPoints) dice passes -> stands at the approach point and rolls again.
// 2. (point 2) Dice passes -> the room lights go OFF (Lights Off Seconds). In the dark he moves to the attack point.
//    The lights come back on: Bearly is there, facing the player, and starts PUSHING the door.
//    While the player is not holding the door (left click), it slowly opens by itself.
// 3. Stays there for Attack Duration seconds (8 by default, set on this script under Attack; the dark moment is added on top).
//    - The player keeps the door FULLY closed for Hold To Defend Seconds (2) without letting go
//      -> defended right away: Bearly goes back to the spawn point, cooldown, rolls again.
//    - Time runs out before that -> (point 3) teleports to the check point and jumpscares.
//      No check point assigned -> Bearly disappears, then jumpscares.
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
    [Tooltip("When he goes to the attack point the room lights are off this long; he shows up when they come back. 0 = no blackout.")]
    [Min(0f)]
    [SerializeField] private float lightsOffSeconds = 1.5f;

    [Tooltip("Turn to face the player when he shows up (attack point and check point).")]
    [SerializeField] private bool facePlayer = true;
    [Tooltip("Keep turning toward the player while he stands at the attack point.")]
    [SerializeField] private bool keepFacingPlayer = true;
    [Tooltip("Extra turn (degrees) if the model's front is not its blue Z axis.")]
    [SerializeField] private float faceYawOffset = 0f;

    public event Action LightsOut;      // the lights just went off (sound: power cut / footsteps)
    public event Action Revealed;       // the lights are back and Bearly is at the door (sound: sting)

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

    protected override void OnAttackStarted()
    {
        if (lightsOffSeconds <= 0f)
        {
            Reveal();
            return;
        }

        // already teleported to the attack point by the base class: hide him and cut the lights in the same frame
        SetVisible(false);
        ExtendAttack(lightsOffSeconds);     // the dark moment does not eat the player's defend time
        StopReveal();
        revealRoutine = StartCoroutine(RevealAfterBlackout());
    }

    private IEnumerator RevealAfterBlackout()
    {
        RoomBlackout.Set(true);
        Dice.Log("lights OFF");
        LightsOut?.Invoke();

        yield return new WaitForSeconds(lightsOffSeconds);

        RoomBlackout.Set(false);
        revealRoutine = null;
        Reveal();
    }

    // lights are on: Bearly is at the door, looking at the player, pushing
    private void Reveal()
    {
        SetVisible(true);
        if (facePlayer) FacePlayer();
        standingAtDoor = true;

        if (door != null) door.BeginPush(holdToDefendSeconds);
        Dice.Log("appeared at the attack point and is pushing the door. Hold it closed for " + holdToDefendSeconds + "s!");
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

        Dice.Log("time is up, the door was not held closed long enough");
        if (Points != null && Points.HasCheckPoint)
        {
            // point 3: Bearly comes through to the check point, then the jumpscare
            TeleportTo(Points.GetCheckPosition(transform.position));
            SetVisible(true);
            if (facePlayer) FacePlayer();
        }
        else
        {
            // no check point: Bearly disappears, then the jumpscare
            SetVisible(false);
        }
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
