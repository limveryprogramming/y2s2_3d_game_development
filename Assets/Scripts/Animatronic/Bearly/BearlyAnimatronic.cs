using UnityEngine;

// summary
// Bearly (Kitchen animatronic) - door animatronic, moves only by teleporting.
//
// 1. Waits at the spawn point (rest point) and rolls the dice.
// 2. Dice passes -> teleports to the attack point and OPENS the kitchen door.
// 3. Stays there (visible) for Attack Duration seconds (8 by default).
// 4. Disappears, then checks the door:
//    - door closed -> defended, teleports back to the spawn point, cooldown, rolls again.
//    - door open   -> jumpscare (for now only a Debug.Log).
//
// Setup on the Bearly object:
// - AnimatronicPoints: Rest Point = bearlySpawnpoint, Attack Start Point = bearlyAttackpoint
// - AnimatronicDice:   level / roll interval
// - This script:       tick Teleport To Attack, assign the Kitchen Door
public class BearlyAnimatronic : AnimatronicPhaseLogic
{
    [Header("Bearly")]
    [SerializeField] private KitchenDoor door;

    private Renderer[] renderers;

    protected override void Awake()
    {
        base.Awake();
        renderers = GetComponentsInChildren<Renderer>();
        if (door == null) Debug.LogError(name + ": Kitchen Door is not assigned.", this);
    }

    protected override void OnActivated()
    {
        SetVisible(true);
        Dice.Log("activated, waiting at the spawn point");
        base.OnActivated();
    }

    protected override void OnAttackStarted()
    {
        if (door != null) door.Open();
        Dice.Log("teleported to the attack point and opened the door. Close it before Bearly disappears!");
    }

    protected override bool IsDefenseSuccessful()
    {
        // Bearly disappears first, then the door is checked
        SetVisible(false);
        bool closed = door != null && door.IsClosed;
        Dice.Log("disappeared. Door is " + (closed ? "CLOSED" : "OPEN"));
        return closed;
    }

    protected override void OnDefended()
    {
        // EndAttack (called right after this) teleports Bearly back to the spawn point
        SetVisible(true);
        Debug.Log("[" + name + "] DEFENSE SUCCESS! The door was closed when Bearly disappeared -> back to the spawn point");
    }

    protected override void OnDefenseFailed()
    {
        // TODO: real jumpscare (animation + sound + game over). For now only a log.
        Dice.Log("JUMPSCARE! The door was open when Bearly disappeared.");
        TriggerJumpscare();
    }

    protected override void OnReset()
    {
        base.OnReset();
        SetVisible(true);
    }

    private void SetVisible(bool visible)
    {
        foreach (Renderer r in renderers)
        {
            if (r != null) r.enabled = visible;
        }
    }
}
