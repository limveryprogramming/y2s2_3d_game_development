using UnityEngine;
using UnityEngine.AI;

// Summary
// Sheepy (Freezer Room Animatronic)
// If Player Not watched      -> moves toward the player (NavMesh avoids obstacles)
// If Player Watched          -> freezes for freezeDuration seconds, then slowly retreats to its spawn point
// Touches player   -> jumpscare (handled by AnimatronicBase)

[RequireComponent(typeof(NavMeshAgent))]
public class SheepyAnimatronic : AnimatronicBase
{
    private enum Mode { Approaching, Frozen, Retreating }

    [Header("Sheepy Settings")]
    [SerializeField] private float approachSpeed = 3.5f;
    [SerializeField] private float retreatSpeed = 2f;
    [SerializeField] private float freezeDuration = 1f;
    [SerializeField] private float repathInterval = 0.1f;

    private static readonly int PlaybackSpeedHash = Animator.StringToHash("PlaybackSpeed");

    private Mode mode = Mode.Approaching;
    private float repathTimer;
    private float freezeTimer;

    protected override void OnActivated()
    {
        SetMode(Mode.Approaching);
    }

    protected override void OnReset()
    {
        mode = Mode.Approaching;
        if (animator != null) animator.SetFloat(PlaybackSpeedHash, 0f);
    }

    protected override void Tick()
    {
        bool watched = IsWatchedByPlayer();

        switch (mode)
        {
            case Mode.Approaching:

                // Player looks at Sheepy -> freeze
                if (watched) SetMode(Mode.Frozen);
                break;

            case Mode.Frozen:
                if (!watched)
                {
                    // Player looked away during the freeze -> keep chasing
                    SetMode(Mode.Approaching);          
                }
                else
                {
                    freezeTimer -= Time.deltaTime;
                    if (freezeTimer <= 0f) SetMode(Mode.Retreating);
                }
                break;

            case Mode.Retreating:
                if (!watched) SetMode(Mode.Approaching);
                break;
        }

        if (mode != Mode.Frozen)
        {
            repathTimer -= Time.deltaTime;
            if (repathTimer <= 0f)
            {
                repathTimer = repathInterval;
                Vector3 destination = mode == Mode.Approaching ? Player.position : SpawnPosition;
                Agent.SetDestination(destination);
            }
        }

        UpdateMoveAnimation();
    }

    private void SetMode(Mode newMode)
    {
        mode = newMode;
        repathTimer = 0f;

        switch (newMode)
        {
            case Mode.Approaching:
                StartMovement();
                Agent.speed = approachSpeed;
                break;

            case Mode.Frozen:
                freezeTimer = freezeDuration;
                StopMovement();
                if (Agent.isOnNavMesh) Agent.velocity = Vector3.zero;   // 立刻停住，不滑行
                break;

            case Mode.Retreating:
                StartMovement();
                Agent.speed = retreatSpeed;
                break;
        }
    }

    private void UpdateMoveAnimation()
    {
        if (animator == null) return;

        bool arrivedAtSpawn = mode == Mode.Retreating
                              && !Agent.pathPending
                              && Agent.remainingDistance <= Agent.stoppingDistance + 0.05f;

        // Forward = 1, backward = -1 (reverse of move animation), frozen / at spawn = 0
        // In the Animator, enable "Multiplier" on the Move state and set it to the PlaybackSpeed parameter
        float speed = 0f;
        if (mode == Mode.Approaching) speed = 1f;
        else if (mode == Mode.Retreating && !arrivedAtSpawn) speed = -1f;

        animator.SetFloat(PlaybackSpeedHash, speed);
    }
}
