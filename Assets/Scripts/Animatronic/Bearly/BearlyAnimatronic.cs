using UnityEngine;

// summary
// Bearly (Kitchen animatronic) - door animatronic, moves only by teleporting.
//
// 1. (point 1) Waits at the spawn point (rest point) and rolls the dice.
// 2. (point 2) Dice passes -> teleports to the attack point and starts PUSHING the door.
//    While the player is not holding the door (left click), it slowly opens by itself.
// 3. Stays there for Attack Duration seconds (8 by default, set on this script under Attack).
//    - The player keeps the door FULLY closed for Hold To Defend Seconds (2) without letting go
//      -> defended right away: Bearly goes back to the spawn point, cooldown, rolls again.
//    - Time runs out before that -> (point 3) teleports to the check point and jumpscares.
//      No check point assigned -> Bearly disappears, then jumpscares.
//
// Setup on the Bearly object:
// - AnimatronicPoints: Rest Point = bearlySpawnpoint, Attack Start Point = bearlyAttackpoint,
//                      Check Point = bearlyCheckpoint
// - AnimatronicDice:   level / roll interval
// - This script:       tick Teleport To Attack. Door can stay empty: it finds the AnimatronicDoor in the scene.
public class BearlyAnimatronic : AnimatronicPhaseLogic
{
    [Header("Bearly")]
    [SerializeField] private AnimatronicDoor door;

    [Tooltip("How long the player must keep the door fully closed (without letting go) to make Bearly leave.")]
    [SerializeField] private float holdToDefendSeconds = 2f;

    private Renderer[] renderers;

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
        if (door != null) door.BeginPush(holdToDefendSeconds);
        Dice.Log("teleported to the attack point and is pushing the door. Hold it closed for " + holdToDefendSeconds + "s!");
    }

    // leave as soon as the player has held the door closed long enough
    protected override bool ShouldEndAttackEarly()
    {
        return HasHeldLongEnough();
    }

    protected override bool IsDefenseSuccessful()
    {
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
        Debug.Log("[" + name + "] DEFENSE SUCCESS! The door was held closed -> back to the spawn point");
    }

    protected override void OnDefenseFailed()
    {
        // TODO: real jumpscare (animation + sound + game over). For now only a log.
        Dice.Log("JUMPSCARE! The door was not held closed in time.");
        TriggerJumpscare();
    }

    // Bearly switched off or hidden (e.g. level 0 for this night -> AnimatronicLevelManager hides it, or the
    // scene unloads) while it was pushing: let go of the door, otherwise the door would think it is still
    // being pushed forever (it keeps opening by itself and holding it would only ever close it).
    private void OnDisable()
    {
        if (door != null && door.IsBeingPushed) door.EndPush();
    }

    protected override void OnReset()
    {
        base.OnReset();
        if (door != null) door.EndPush();
        SetVisible(true);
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
