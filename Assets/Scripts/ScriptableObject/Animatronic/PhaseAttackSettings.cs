using UnityEngine;

// summary
// HOW a "wait -> roll -> attack -> defend" animatronic (AnimatronicPhaseLogic) attacks.
// The same asset can be shared by several animatronics, or copied to make an Easy / Hard version.
[CreateAssetMenu(fileName = "PhaseAttackSettings", menuName = "Game/Animatronic/Phase Attack Settings")]
public class PhaseAttackSettings : ScriptableObject
{
    [Header("Cooldown")]
    [Tooltip("Wait time after the player defends.")]
    [Min(0f)]
    [SerializeField] private float cooldownDuration = 3f;

    [Tooltip("After every move to a new point (rest -> approach point) it does NOT roll the dice for this many seconds.")]
    [Min(0f)]
    [SerializeField] private float moveCooldownSeconds = 5f;

    [Header("Attack")]
    [Tooltip("Ticked = teleport to the attack point and stay there (no NavMesh needed).\n" +
             "Not ticked = walk toward the move target with the NavMeshAgent.")]
    [SerializeField] private bool teleportToAttack = false;

    [Tooltip("Teleport mode: how long it stays before the defense check.")]
    [Min(0f)]
    [SerializeField] private float attackDuration = 8f;

    [Tooltip("Teleport mode: after Attack Duration roll the dice every Roll Interval and only break in when a roll passes.")]
    [SerializeField] private bool rollToBreakIn = false;

    [SerializeField] private bool returnToSpawnWhenDefended = true;

    [Header("Walk Mode Only")]
    [Min(0f)]
    [SerializeField] private float moveSpeed = 3f;
    [Tooltip("How close it must get before the defense check.")]
    [Min(0f)]
    [SerializeField] private float arriveDistance = 1.5f;
    [Min(0.02f)]
    [SerializeField] private float repathInterval = 0.2f;

    public float CooldownDuration { get { return cooldownDuration; } }
    public float MoveCooldownSeconds { get { return moveCooldownSeconds; } }
    public bool TeleportToAttack { get { return teleportToAttack; } }
    public float AttackDuration { get { return attackDuration; } }
    public bool RollToBreakIn { get { return rollToBreakIn; } }
    public bool ReturnToSpawnWhenDefended { get { return returnToSpawnWhenDefended; } }
    public float MoveSpeed { get { return moveSpeed; } }
    public float ArriveDistance { get { return arriveDistance; } }
    public float RepathInterval { get { return repathInterval; } }
}
