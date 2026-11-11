using System;
using UnityEngine;
using UnityEngine.AI;

// Base class for every animatronic.
// It handles the things all animatronics share: finding the player,
// activating, jumpscare, reset and events.
// Each character only needs to write its own movement logic in Tick().
public abstract class AnimatronicBase : MonoBehaviour
{
    [Header("Common References")]
    [SerializeField] protected Animator animator;           // optional
    [SerializeField] protected Camera playerCamera;         // empty = use Camera.main
    [SerializeField] protected Transform lookPoint;         // the point the player has to see (empty = own position + 1m)
    [SerializeField] protected LayerMask sightBlockMask = ~0;   // layers that block the view, like walls and doors

    // The player counts as watching if any of the 3 check points is visible
    // (look point, one above it, one below it)
    [SerializeField] protected float lookCheckSpread = 0.8f;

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

    private readonly RaycastHit[] sightHits = new RaycastHit[8];

    protected virtual void Awake()
    {
        Agent = GetComponent<NavMeshAgent>();

        // remember where we started, used for reset
        SpawnPosition = transform.position;
        SpawnRotation = transform.rotation;

        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null) Player = playerObj.transform;

        if (playerCamera == null) playerCamera = Camera.main;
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

    // True if the player's camera can see this character right now
    protected bool IsWatchedByPlayer()
    {
        if (playerCamera == null) return false;

        Vector3 center = lookPoint != null ? lookPoint.position : transform.position + Vector3.up;

        if (IsPointVisible(center)) return true;
        if (IsPointVisible(center + Vector3.up * lookCheckSpread)) return true;
        if (IsPointVisible(center - Vector3.up * lookCheckSpread)) return true;
        return false;
    }

    private bool IsPointVisible(Vector3 point)
    {
        // is the point on the screen?
        Vector3 vp = playerCamera.WorldToViewportPoint(point);
        bool onScreen = vp.z > 0f && vp.x > 0f && vp.x < 1f && vp.y > 0f && vp.y < 1f;
        if (!onScreen) return false;

        // is something in between? (ignore ourselves and the player)
        Vector3 from = playerCamera.transform.position;
        Vector3 dir = point - from;
        float dist = dir.magnitude;
        if (dist < 0.01f) return true;

        int count = Physics.RaycastNonAlloc(from, dir / dist, sightHits, dist, sightBlockMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Transform hit = sightHits[i].transform;
            if (hit.IsChildOf(transform)) continue;
            if (Player != null && hit.IsChildOf(Player)) continue;
            return false;
        }
        return true;
    }
}