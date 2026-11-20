using UnityEngine;

// summary
// Bearly (Kitchen animatronic) - door animatronic, moves only by teleporting.
//
// 1. (point 1) Waits at the spawn point (rest point) and rolls the dice.
// 2. (point 2) Dice passes -> teleports to the attack point and OPENS the door.
// 3. Stays there (visible) for Attack Duration seconds (8 by default).
// 4. (point 3) Teleports to the check point and checks the door right away:
//    - door closed -> defended, teleports back to the spawn point, cooldown, rolls again.
//    - door open   -> jumpscare (for now only a Debug.Log).
//    No check point assigned -> old behaviour: Bearly disappears, then checks the door.
//
// Setup on the Bearly object:
// - AnimatronicPoints: Rest Point = bearlySpawnpoint, Attack Start Point = bearlyAttackpoint,
//                      Check Point = bearlyCheckpoint
// - AnimatronicDice:   level / roll interval
// - This script:       tick Teleport To Attack, assign the Kitchen Door
public class BearlyAnimatronic : AnimatronicPhaseLogic
{
    [Header("Bearly")]
    [SerializeField] private KitchenDoor door;

    private Renderer[] renderers;

    public override AnimatronicId Id
    {
        get { return AnimatronicId.Bearly; }
    }

    protected override void Awake()
    {
        base.Awake();
        renderers = GetComponentsInChildren<Renderer>();
        if (door == null) Debug.LogError(name + ": Door is not assigned.", this);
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
        if (Points != null && Points.HasCheckPoint)
        {
            // point 3: Bearly arrives at the check point, then the door is checked
            TeleportTo(Points.GetCheckPosition(transform.position));
            bool closedAtCheck = door != null && door.IsClosed;
            Dice.Log("reached the check point. Door is " + (closedAtCheck ? "CLOSED" : "OPEN"));
            return closedAtCheck;
        }

        // no check point: Bearly disappears first, then the door is checked
        SetVisible(false);
        bool closed = door != null && door.IsClosed;
        Dice.Log("disappeared. Door is " + (closed ? "CLOSED" : "OPEN"));
        return closed;
    }

    protected override void OnDefended()
    {
        // EndAttack (called right after this) teleports Bearly back to the spawn point
        SetVisible(true);
        Debug.Log("[" + name + "] DEFENSE SUCCESS! The door was closed when Bearly checked it -> back to the spawn point");
    }

    protected override void OnDefenseFailed()
    {
        // TODO: real jumpscare (animation + sound + game over). For now only a log.
        Dice.Log("JUMPSCARE! The door was open when Bearly checked it.");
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
