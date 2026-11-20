using System;
using UnityEngine;
using UnityEngine.AI;

// Base class for every animatronic.
// It only holds what ALL animatronics share: finding the player, activating,
// jumpscare, reset and events.
// Each character writes its own behaviour in Tick().
public abstract class AnimatronicBase : MonoBehaviour
{
    [Header("Common References")]
    [SerializeField] protected Animator animator;   // optional

    [Tooltip("Ticked = turns on by itself when the scene starts, no trigger needed.\n" +
             "Not ticked = waits until the player walks into an AnimatronicActivationZone.")]
    [SerializeField] private bool activateOnStart = false;

    [Tooltip("If the NavMeshAgent is not on the NavMesh at start, look this far for the closest NavMesh point.")]
    [SerializeField] private float navMeshSnapDistance = 5f;

    // Which animatronic this is (used by AnimatronicLevelManager to give it the right level)
    public abstract AnimatronicId Id { get; }

    public bool IsActive { get; private set; }
    public bool HasJumpscared { get; private set; }

    // Other scripts (UI, audio, game manager) can listen to these
    public event Action Activated;
    public event Action Jumpscared;

    protected NavMeshAgent Agent { get; private set; }      // can be null if the character does not use NavMesh
    protected AnimatronicPoints Points { get; private set; }    // optional, null if this animatronic has no points
    protected Transform Player { get; private set; }
    protected Vector3 SpawnPosition { get; private set; }
    protected Quaternion SpawnRotation { get; private set; }

    protected static readonly int ActiveHash = Animator.StringToHash("Active");
    protected static readonly int JumpscareHash = Animator.StringToHash("Jumpscare");

    protected virtual void Awake()
    {
        Agent = GetComponent<NavMeshAgent>();
        Points = GetComponent<AnimatronicPoints>();

        // remember where we started, used for reset
        SpawnPosition = transform.position;
        SpawnRotation = transform.rotation;

        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null) Player = playerObj.transform;
    }

    protected virtual void Start()
    {
        // an agent that starts floating above (or inside) the floor never moves, so snap it down
        EnsureOnNavMesh();

        // stay still until an activation zone turns us on
        StopMovement();
        SetAnimatorActive(false);

        // begin at the rest point, if this animatronic has one
        if (Points != null && Points.HasRestPoint) TeleportTo(RestPosition);

        if (activateOnStart) Activate();
    }

    private void Update()
    {
        if (!IsActive || HasJumpscared || Player == null) return;
        Tick();
    }

    // Each character writes its own behaviour here (runs every frame)
    protected abstract void Tick();

    // Optional: extra things to do when activated
    protected virtual void OnActivated() { }

    // Optional: extra things to do when reset
    protected virtual void OnReset() { }

    // Optional: return false if touching the player should not cause a jumpscare right now
    protected virtual bool CanJumpscare() { return true; }

    // Turn the character on (called by the activation zone)
    public void Activate()
    {
        if (IsActive) return;
        IsActive = true;
        StartMovement();
        SetAnimatorActive(true);
        OnActivated();
        Activated?.Invoke();
    }

    // Put the character back at its spawn point (for example when the game restarts)
    public void ResetAnimatronic()
    {
        IsActive = false;
        HasJumpscared = false;

        if (Agent != null) Agent.enabled = true;
        TeleportTo(RestPosition);
        transform.rotation = SpawnRotation;

        StopMovement();
        SetAnimatorActive(false);
        OnReset();
    }

    // Stop the character and tell everyone the jumpscare happened
    protected void TriggerJumpscare()
    {
        if (HasJumpscared) return;
        HasJumpscared = true;

        if (Agent != null && Agent.isOnNavMesh)
        {
            Agent.isStopped = true;
            Agent.ResetPath();
        }
        if (animator != null) animator.SetTrigger(JumpscareHash);

        Jumpscared?.Invoke();
    }

    // Runs when this character touches the player
    private void OnTriggerEnter(Collider other)
    {
        if (!IsActive || HasJumpscared) return;
        if (!other.CompareTag("Player")) return;
        if (!CanJumpscare()) return;

        TriggerJumpscare();
    }

    // ---------- helpers ----------

    // Where the animatronic stays when not attacking (its starting position if it has no rest point)
    protected Vector3 RestPosition
    {
        get { return Points != null ? Points.GetRestPosition(SpawnPosition) : SpawnPosition; }
    }

    // Where the animatronic begins an attack (the rest position if it has no attack start point)
    protected Vector3 AttackStartPosition
    {
        get { return Points != null ? Points.GetAttackStartPosition(RestPosition) : RestPosition; }
    }

    // Put the agent on the closest NavMesh point. Logs an error if there is no NavMesh nearby.
    private void EnsureOnNavMesh()
    {
        if (Agent == null || !Agent.enabled || Agent.isOnNavMesh) return;

        NavMeshHit hit;
        if (NavMesh.SamplePosition(transform.position, out hit, navMeshSnapDistance, NavMesh.AllAreas))
        {
            Agent.Warp(hit.position);
            SpawnPosition = hit.position;   // so reset / rest position is on the NavMesh too
            Debug.Log(name + ": was not on the NavMesh, moved to the closest NavMesh point " + hit.position, this);
        }
        else
        {
            Debug.LogError(name + ": no NavMesh within " + navMeshSnapDistance + "m, it cannot move. "
                + "Bake the NavMesh for this room, or move the animatronic onto the floor.", this);
        }
    }

    // Instantly move the animatronic to a position
    protected void TeleportTo(Vector3 position)
    {
        if (Agent != null && Agent.isOnNavMesh) Agent.Warp(position);
        else transform.position = position;
    }

    protected void StopMovement()
    {
        if (Agent != null && Agent.isOnNavMesh) Agent.isStopped = true;
    }

    protected void StartMovement()
    {
        if (Agent != null && Agent.isOnNavMesh) Agent.isStopped = false;
    }

    protected void SetAnimatorActive(bool active)
    {
        if (animator != null) animator.SetBool(ActiveHash, active);
    }
}