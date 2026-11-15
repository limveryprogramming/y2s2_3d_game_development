using UnityEngine;
using UnityEngine.AI;

// An animatronic that attacks, and the player has to defend against it.
//
// How it works:
// 1. Wait. Every few seconds, roll the dice (AnimatronicDice).
// 2. Dice passes -> the animatronic walks toward its target.
//    Dice fails  -> keep waiting and roll again.
// 3. When it reaches the target, check if the player defended.
//    Defended     -> go back to spawn, cooldown, then start again from step 1.
//    Not defended -> OnDefenseFailed() runs. By default that is a jumpscare,
//                    but every animatronic can replace it with its own failure logic.
//
// To make a new animatronic with this behaviour:
// 1. Create a new script that inherits from AnimatronicPhaseLogic.
// 2. Write IsDefenseSuccessful() and return true when the player defended
//    (for example "the door is closed").
// 3. (Optional) Override OnDefenseFailed() if failing should do something other than a jumpscare.
//    If it does not end the game, call EndAttack() at the end so the animatronic starts its cooldown.
[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(AnimatronicDice))]
public abstract class AnimatronicPhaseLogic : AnimatronicBase
{
    private enum Phase { Waiting, Moving, Cooldown }

    [Header("Cooldown")]
    [SerializeField] private float cooldownDuration = 3f;   // wait time after the player defends

    [Header("Movement")]
    [SerializeField] private Transform moveTarget;      // where it walks to (empty = the player)
    [SerializeField] private float moveSpeed = 3f;
    [SerializeField] private float arriveDistance = 1.5f;   // how close it must get before the defense check
    [SerializeField] private float repathInterval = 0.2f;
    [SerializeField] private bool returnToSpawnWhenDefended = true;

    private AnimatronicDice dice;
    private Phase phase = Phase.Waiting;
    private float timer;
    private float repathTimer;

    // Each animatronic decides what "defense" means.
    // Return true if the player defended successfully.
    protected abstract bool IsDefenseSuccessful();

    // Optional: do something when it starts moving (sound, animation...)
    protected virtual void OnMoveStarted() { }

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
        dice.ResetGuarantee();   // the attack is over, refresh the guarantee countdown
        if (returnToSpawnWhenDefended) TeleportTo(RestPosition);   // rest point if it has one, otherwise its start position

        phase = Phase.Cooldown;
        timer = cooldownDuration;
    }

    // Jumpscare only happens from the defense check, not from just touching the player
    protected override bool CanJumpscare()
    {
        return false;
    }

    protected override void Awake()
    {
        base.Awake();
        dice = GetComponent<AnimatronicDice>();
    }

    protected override void OnActivated()
    {
        dice.ResetGuarantee();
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

            case Phase.Moving:
                UpdateMoving();
                break;
        }
    }

    private void RollDice()
    {
        if (dice.Roll())
        {
            StartMoving();
        }
        else
        {
            // dice failed, wait and roll again
            phase = Phase.Waiting;
            timer = dice.RollInterval;
            StopMovement();
        }
    }

    private void StartMoving()
    {
        phase = Phase.Moving;
        repathTimer = 0f;
        dice.Log("starts moving");

        // if this animatronic has an attack start point, it appears there
        if (Points != null && Points.HasAttackStartPoint) TeleportTo(AttackStartPosition);

        Agent.speed = moveSpeed;
        StartMovement();
        OnMoveStarted();
    }

    private void UpdateMoving()
    {
        Vector3 target = moveTarget != null ? moveTarget.position : Player.position;

        // refresh the destination every now and then
        repathTimer -= Time.deltaTime;
        if (repathTimer <= 0f)
        {
            repathTimer = repathInterval;
            Agent.SetDestination(target);
        }

        // arrived? (ignore height difference)
        Vector3 offset = target - transform.position;
        offset.y = 0f;
        if (offset.magnitude <= arriveDistance) CheckDefense();
    }

    private void CheckDefense()
    {
        StopMovement();
        if (Agent.isOnNavMesh) Agent.velocity = Vector3.zero;

        if (IsDefenseSuccessful())
        {
            OnDefended();
            EndAttack();
        }
        else
        {
            OnDefenseFailed();
        }
    }
}