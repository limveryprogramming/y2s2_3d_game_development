using System;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// 所有 Animatronic 共用的部分：找 Player、NavMeshAgent、启动、Jumpscare、重置、事件。
/// 每个角色（Sheepy 等）继承它，只需要写自己的 Tick() 行动逻辑。
/// </summary>
public abstract class AnimatronicBase : MonoBehaviour
{
    [Header("Common References")]
    [SerializeField] protected Animator animator;          // 可留空
    [SerializeField] protected Camera playerCamera;        // 留空 = Camera.main
    [SerializeField] protected Transform lookPoint;        // 判断"被看到"的点，留空 = 自身位置 + 1m
    [SerializeField] protected LayerMask sightBlockMask = ~0;

    public bool IsActive { get; private set; }
    public bool HasJumpscared { get; private set; }

    // 事件：GameManager / UI / Audio 订阅，不用互相引用
    public event Action Activated;
    public event Action Jumpscared;

    protected NavMeshAgent Agent { get; private set; }     // 不用 NavMesh 的角色可以是 null
    protected Transform Player { get; private set; }
    protected Vector3 SpawnPosition { get; private set; }
    protected Quaternion SpawnRotation { get; private set; }

    protected static readonly int ActiveHash = Animator.StringToHash("Active");
    protected static readonly int JumpscareHash = Animator.StringToHash("Jumpscare");

    protected virtual void Awake()
    {
        Agent = GetComponent<NavMeshAgent>();
        SpawnPosition = transform.position;
        SpawnRotation = transform.rotation;

        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null) Player = playerObj.transform;

        if (playerCamera == null) playerCamera = Camera.main;
    }

    protected virtual void Start()
    {
        StopMovement();
        SetAnimatorActive(false);
    }

    private void Update()
    {
        if (!IsActive || HasJumpscared || Player == null) return;
        Tick();
    }

    /// <summary>每个角色自己的行动逻辑（每帧）。</summary>
    protected abstract void Tick();

    /// <summary>角色启动时的额外处理（可选）。</summary>
    protected virtual void OnActivated() { }

    /// <summary>角色重置时的额外处理（可选）。</summary>
    protected virtual void OnReset() { }

    /// <summary>这个角色在当前状态下，碰到玩家是否会 Jumpscare（可选覆盖）。</summary>
    protected virtual bool CanJumpscare() { return true; }

    public void Activate()
    {
        if (IsActive) return;
        IsActive = true;
        StartMovement();
        SetAnimatorActive(true);
        OnActivated();
        Activated?.Invoke();
    }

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

    private void OnTriggerEnter(Collider other)
    {
        if (!IsActive || HasJumpscared) return;
        if (!other.CompareTag("Player")) return;
        if (!CanJumpscare()) return;

        TriggerJumpscare();
    }

    // ---------- 共用工具 ----------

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

    /// <summary>玩家摄像机现在是否看得到这个角色（在画面内，且没被墙挡住）。</summary>
    protected bool IsWatchedByPlayer()
    {
        if (playerCamera == null) return false;

        Vector3 target = lookPoint != null ? lookPoint.position : transform.position + Vector3.up;

        Vector3 vp = playerCamera.WorldToViewportPoint(target);
        bool inView = vp.z > 0f && vp.x > 0f && vp.x < 1f && vp.y > 0f && vp.y < 1f;
        if (!inView) return false;

        return !Physics.Linecast(playerCamera.transform.position, target, sightBlockMask, QueryTriggerInteraction.Ignore);
    }
}
