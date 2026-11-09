using System;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Shared logic for every animatronic: finding the player, NavMeshAgent setup,
/// activation, jumpscare, reset and events.
/// Each character (Sheepy, etc.) inherits from this class and only needs to
/// implement its own behaviour in Tick().
/// </summary>
public abstract class AnimatronicBase : MonoBehaviour
{
    [Header("Common References")]
    [SerializeField] protected Animator animator;          // Optional
    [SerializeField] protected Camera playerCamera;        // Leave empty to use Camera.main
    [SerializeField] protected Transform lookPoint;        // Point used to check if the player is looking at this character (empty = own position + 1m)
    [SerializeField] protected LayerMask sightBlockMask = ~0;   // Layers that block line of sight (walls, doors)

    public bool IsActive { get; private set; }
    public bool HasJumpscared { get; private set; }

    // Events: GameManager / UI / Audio can subscribe without referencing this class directly
    public event Action Activated;
    public event Action Jumpscared;

    protected NavMeshAgent Agent { get; private set; }     // Can be null for characters that do not use NavMesh
    protected Transform Player { get; private set; }
    protected Vector3 SpawnPosition { get; private set; }
    protected Quaternion SpawnRotation { get; private set; }

    protected static readonly int ActiveHash = Animator.StringToHash("Active");
    protected static readonly int JumpscareHash = Animator.StringToHash("Jumpscare");

    protected virtual void Awake()
    {
        Agent = GetComponent<NavMeshAgent>();

        // Remember the spawn point so the character can retreat or reset to it
        SpawnPosition = transform.position;
        SpawnRotation = transform.rotation;

        // Find the player by tag
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null) Player = playerObj.transform;

        if (playerCamera == null) playerCamera = Camera.main;
    }

    protected virtual void Start()
    {
        // Start in the disabled state until an activation zone triggers it
        StopMovement();
        SetAnimatorActive(false);
    }

    private void Update()
    {
        if (!IsActive || HasJumpscared || Player == null) return;
        Tick();
    }

    // Each character implements its own per-frame behaviour here.
    protected abstract void Tick();

    // Optional hook: extra setup when the character is activated.
    protected virtual void OnActivated() { }

    // Optional hook: extra cleanup when the character is reset.
    protected virtual void OnReset() { }

    // Optional override: whether touching the player causes a jumpscare in the current state.
    protected virtual bool CanJumpscare() { return true; }

    // <summary>Starts the character. Usually called by an activation zone.
    public void Activate()
    {
        if (IsActive) return;
        IsActive = true;
        StartMovement();
        SetAnimatorActive(true);
        OnActivated();
        Activated?.Invoke();
    }

    // Returns the character to its spawn point and disabled state (e.g. on game restart).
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

    // Stops the character, plays the jumpscare animation and raises the Jumpscared event.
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

    // Detects when this character touches the player
    private void OnTriggerEnter(Collider other)
    {
        if (!IsActive || HasJumpscared) return;
        if (!other.CompareTag("Player")) return;
        if (!CanJumpscare()) return;

        TriggerJumpscare();
    }

    // ---------- Shared helpers ----------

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

    // Summary
    // Returns true if the player's camera can currently see this character
    // (inside the camera view and not blocked by walls).
    protected bool IsWatchedByPlayer()
    {
        if (playerCamera == null) return false;

        Vector3 target = lookPoint != null ? lookPoint.position : transform.position + Vector3.up;

        // Is the point inside the camera's view?
        Vector3 vp = playerCamera.WorldToViewportPoint(target);
        bool inView = vp.z > 0f && vp.x > 0f && vp.x < 1f && vp.y > 0f && vp.y < 1f;
        if (!inView) return false;

        // Is the line of sight blocked by a wall?
        return !Physics.Linecast(playerCamera.transform.position, target, sightBlockMask, QueryTriggerInteraction.Ignore);
    }
}