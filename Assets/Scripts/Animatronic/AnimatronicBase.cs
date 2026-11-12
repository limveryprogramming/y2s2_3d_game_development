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

    public bool IsActive { get; private set; }
    public bool HasJumpscared { get; private set; }

    // Other scripts (UI, audio, game manager) can listen to these
    public event Action Activated;
    public event Action Jumpscared;

    protected NavMeshAgent Agent { get; private set; }      // can be null if the character does not use NavMesh
    protected Transform Player { get; private set; }
    protected Vector3 SpawnPosition { get; private set; }
    protected Quaternion SpawnRotation { get; private set; }

    protected static readonly int ActiveHash = Animator.StringToHash("Active");
    protected static readonly int JumpscareHash = Animator.StringToHash("Jumpscare");

    protected virtual void Awake()
    {
        Agent = GetComponent<NavMeshAgent>();

        // remember where we started, used for reset
        SpawnPosition = transform.position;
        SpawnRotation = transform.rotation;

        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null) Player = playerObj.transform;
    }

    protected virtual void Start()
    {
        // stay still until an activation zone turns us on
        StopMovement();
        SetAnimatorActive(false);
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

        if (Agent != null)
        {
            Agent.enabled = true;
            Agent.Warp(SpawnPosition);
        }
        else
        {
            transform.position = SpawnPosition;
        }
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