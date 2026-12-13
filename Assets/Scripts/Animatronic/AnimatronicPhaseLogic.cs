using UnityEngine;

// An animatronic that attacks, and the player has to defend against it.
//
// How it works:
// 1. Wait. Every few seconds, roll the dice (AnimatronicDice).
// 1b. (only if AnimatronicPoints has an Approach Point) dice passes -> it appears at the approach point and waits
//    there, rolling the dice again every Roll Interval. Pass -> the attack (step 2). Fail -> stays and rolls again.
// 2. Dice passes -> the attack starts. Two ways to attack (choose with Teleport To Attack):
//    - Walk:     walks toward its target with the NavMeshAgent, until it gets close.
//    - Teleport: appears at the attack start point and stays there for Attack Duration seconds,
//                then (Roll To Break In) rolls the dice every Roll Interval until a roll passes.
//    Dice fails  -> keep waiting and roll again.
// 3. When the attack is over, check if the player defended.
//    Defended     -> go back to the rest point, cooldown, then start again from step 1.
//    Not defended -> OnDefenseFailed() runs. By default that is a jumpscare,
//                    but every animatronic can replace it with its own failure logic.
//
// To make a new animatronic with this behaviour:
// 1. Create a new script that inherits from AnimatronicPhaseLogic.
// 2. Write IsDefenseSuccessful() and return true when the player defended
//    (for example "the door is closed").
// 3. (Optional) Override OnDefenseFailed() if failing should do something other than a jumpscare.
//    If it does not end the game, call EndAttack() at the end so the animatronic starts its cooldown.
//
// 4. Create (or reuse) a Phase Attack Settings asset and drag it into Attack Settings.
//
// Walk mode needs a NavMeshAgent. Teleport mode does not.
[RequireComponent(typeof(AnimatronicDice))]
public abstract class AnimatronicPhaseLogic : AnimatronicBase
{
    private enum Phase { Waiting, Approaching, Attacking, Cooldown, Failed }

    [Header("Phase Attack")]
    [Tooltip("How this animatronic waits and attacks (Create > Game > Animatronic > Phase Attack Settings).\n" +
             "Several animatronics can share one asset.")]
    [SerializeField] private PhaseAttackSettings attackSettings;

    [Tooltip("Walk mode: where it walks to (empty = the player). Scene object, so it stays here.")]
    [SerializeField] private Transform moveTarget;

    protected PhaseAttackSettings AttackSettings
    {
        get { return attackSettings; }
    }

    protected AnimatronicDice Dice { get; private set; }
    private Phase phase = Phase.Waiting;
    private float timer;
    private int stopIndex;      // which stop it is standing at (0 = approach point, or check point if there is no approach)

    // Each animatronic decides what "defense" means.
    // Return true if the player defended successfully.
    protected abstract bool IsDefenseSuccessful();

    // Optional: do something when it reaches the approach point (footstep sound, animation...)
    protected virtual void OnApproachStarted() { }

    // Optional: do something when the attack starts (sound, open a door, animation...)
    protected virtual void OnAttackStarted() { }

    // Optional (teleport mode): return true to end the attack before Attack Duration is over
    // (for example "the player already held the door long enough"). The defense check then runs right away.
    protected virtual bool ShouldEndAttackEarly() { return false; }

    // Optional: do something when the player defended (sound, effect...)
    protected virtual void OnDefended() { }

    // What happens when the player did NOT defend.
    // Default is a jumpscare. Override it to give an animatronic its own failure logic
    // (lose health, steal an item, cut the power...).
    // If your version does not end the game, call EndAttack() when you are done.
    protected virtual void OnDefenseFailed()
    {
        TriggerJumpscare();
    }

    // Send the animatronic back to spawn and start the cooldown.
    // Used after a successful defense, and by animatronics whose failure is not a jumpscare.
    protected void EndAttack()
    {
        Dice.ResetGuarantee();   // the attack is over, refresh the guarantee countdown
        if (attackSettings.ReturnToSpawnWhenDefended) TeleportTo(RestPosition);   // rest point if it has one, otherwise its start position

        phase = Phase.Cooldown;
        timer = attackSettings.CooldownDuration;
    }

    // Teleport mode: give the current attack more time (e.g. Bearly's lights-off moment before he shows up)
    protected void ExtendAttack(float seconds)
    {
        if (phase == Phase.Attacking) timer += seconds;
    }

    // Jumpscare only happens from the defense check, not from just touching the player
    protected override bool CanJumpscare()
    {
        return false;
    }

    protected override void Awake()
    {
        base.Awake();
        Dice = GetComponent<AnimatronicDice>();

        if (!RequireSettings(attackSettings, "Attack Settings")) return;

        if (!attackSettings.TeleportToAttack && !Mover.HasAgent)
            Debug.LogError(name + ": walk mode needs a NavMeshAgent. Add one, or tick Teleport To Attack.", this);
    }

    protected override void OnActivated()
    {
        Dice.ResetGuarantee();
        RollDice();
    }

    protected override void OnReset()
    {
        phase = Phase.Waiting;
        timer = 0f;
    }

    protected override void Tick()
    {
        switch (phase)
        {
            case Phase.Waiting:
            case Phase.Cooldown:
                timer -= Time.deltaTime;
                if (timer <= 0f) RollDice();
                break;

            case Phase.Approaching:
                timer -= Time.deltaTime;
                if (timer <= 0f) RollFromApproach();
                break;

            case Phase.Attacking:
                if (attackSettings.TeleportToAttack) UpdateTeleportAttack();
                else UpdateWalkAttack();
                break;
        }
    }

    private void RollDice()
    {
        if (Dice.Roll())
        {
            if (TryGetStop(0, out Vector3 first)) GoToStop(0, first);
            else StartAttack();
        }
        else
        {
            // dice failed, wait and roll again
            phase = Phase.Waiting;
            timer = Dice.RollInterval;
            StopMovement();
        }
    }

    // the stops between the rest point and the attack (only the approach point for now)
    private bool TryGetStop(int index, out Vector3 position)
    {
        position = Vector3.zero;
        if (index != 0 || Points == null || !Points.HasApproachPoint) return false;
        position = Points.GetApproachPosition(RestPosition);
        return true;
    }

    // where a teleport attack takes place. Bearly: the check point (in front of the door)
    protected virtual Vector3 AttackPosition
    {
        get { return AttackStartPosition; }
    }

    // How it gets to the approach point / attack position. Default: teleport.
    // Override to walk there instead (e.g. Bearly).
    protected virtual void MoveToPoint(Vector3 position)
    {
        TeleportTo(position);
    }

    // stand at a stop and roll again from there
    private void GoToStop(int index, Vector3 position)
    {
        phase = Phase.Approaching;
        stopIndex = index;
        float moveCooldown = attackSettings.MoveCooldownSeconds;
        timer = moveCooldown > 0f ? moveCooldown : Dice.RollInterval;   // no rolling right after moving
        StopMovement();
        MoveToPoint(position);
        Dice.ResetGuarantee();   // the guarantee countdown starts again for the next roll
        Dice.Log("moved to the approach point, no rolling for " + moveCooldown + "s, then rolls to move on");
        OnApproachStarted();
    }

    // at a stop: pass -> next stop or the attack, fail -> stay here and roll again later
    private void RollFromApproach()
    {
        if (Dice.Roll())
        {
            if (TryGetStop(stopIndex + 1, out Vector3 next)) GoToStop(stopIndex + 1, next);
            else StartAttack();
        }
        else
        {
            timer = Dice.RollInterval;
        }
    }

    private void StartAttack()
    {
        phase = Phase.Attacking;
        Dice.Log("attack starts");

        if (attackSettings.TeleportToAttack)
        {
            MoveToPoint(AttackPosition);
            timer = attackSettings.AttackDuration;
            Dice.ResetGuarantee();   // the guarantee counts from the start of this attack
        }
        else
        {
            // if this animatronic has an attack start point, it appears there before walking
            if (Points != null && Points.HasAttackStartPoint) TeleportTo(AttackStartPosition);

            Mover.Go(attackSettings.MoveSpeed);
        }

        OnAttackStarted();
    }

    // teleport mode: stay at the attack start point until the time is up (or the animatronic ends it early)
    // Roll To Break In: once the time is up, roll every Roll Interval; a pass breaks in.
    private void UpdateTeleportAttack()
    {
        if (ShouldEndAttackEarly())
        {
            CheckDefense();
            return;
        }

        timer -= Time.deltaTime;
        if (timer > 0f) return;

        if (!attackSettings.RollToBreakIn)
        {
            CheckDefense();
            return;
        }

        if (Dice.Roll())
        {
            Dice.Log("breaks in!");
            CheckDefense();
        }
        else
        {
            timer = Dice.RollInterval;   // stays at the door, rolls again later
        }
    }

    // walk mode: walk toward the target until close enough
    private void UpdateWalkAttack()
    {
        Vector3 target = moveTarget != null ? moveTarget.position : Player.position;
        Mover.MoveTowards(target, attackSettings.RepathInterval);
        if (Mover.IsNear(target, attackSettings.ArriveDistance)) CheckDefense();
    }

    private void CheckDefense()
    {
        Mover.Halt();

        if (IsDefenseSuccessful())
        {
            OnDefended();
            EndAttack();
        }
        else
        {
            phase = Phase.Failed;   // no more ticking; OnDefenseFailed may call EndAttack to start a cooldown
            OnDefenseFailed();
        }
    }
}
