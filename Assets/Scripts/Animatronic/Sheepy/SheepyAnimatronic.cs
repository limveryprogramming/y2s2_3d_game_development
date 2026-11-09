using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Sheepy (Freezer Room Animatronic)
/// Not watched    -> moves toward the player (NavMesh avoids obstacles)
/// Watched        -> freezes for freezeDuration seconds, then retreats to the retreat point
///                   in steps: walk a few steps, pause, walk a few steps, pause...
/// Touches player -> jumpscare (handled by AnimatronicBase)
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
public class SheepyAnimatronic : AnimatronicBase
{
    private enum Mode { Approaching, Frozen, Retreating }

    [Header("Sheepy Settings")]
    [SerializeField] private float approachSpeed = 3.5f;
    [SerializeField] private float retreatSpeed = 2f;
    [SerializeField] private float freezeDuration = 1f;      // Freeze time when first seen
    [SerializeField] private float repathInterval = 0.1f;    // How often the destination is updated

    [Header("Retreat")]
    [Tooltip("Point on the map Sheepy retreats to when watched. Leave empty to use its spawn point.")]
    [SerializeField] private Transform retreatPoint;
    [Tooltip("How far Sheepy walks (metres) before each pause while retreating.")]
    [SerializeField] private float retreatStepDistance = 2f;
    [Tooltip("How long Sheepy pauses (seconds) after each retreat step.")]
    [SerializeField] private float retreatPauseDuration = 1f;

    private static readonly int PlaybackSpeedHash = Animator.StringToHash("PlaybackSpeed");

    private Mode mode = Mode.Approaching;
    private float repathTimer;
    private float freezeTimer;

    // Stop-and-go retreat state
    private bool retreatPaused;
    private float retreatPauseTimer;
    private Vector3 retreatStepStart;

    private Vector3 RetreatDestination
    {
        get { return retreatPoint != null ? retreatPoint.position : SpawnPosition; }
    }

    protected override void OnActivated()
    {
        SetMode(Mode.Approaching);
    }

    protected override void OnReset()
    {
        mode = Mode.Approaching;
        retreatPaused = false;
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
                    // Still being watched -> start retreating once the freeze time is over
                    freezeTimer -= Time.deltaTime;
                    if (freezeTimer <= 0f) SetMode(Mode.Retreating);
                }
                break;

            case Mode.Retreating:
                if (!watched) SetMode(Mode.Approaching);   // Player looked away -> chase again
                else UpdateRetreatSteps();
                break;
        }

        // Update the destination periodically (not needed while frozen or paused)
        if (mode != Mode.Frozen && !retreatPaused)
        {
            repathTimer -= Time.deltaTime;
            if (repathTimer <= 0f)
            {
                repathTimer = repathInterval;
                Vector3 destination = mode == Mode.Approaching ? Player.position : RetreatDestination;
                Agent.SetDestination(destination);
            }
        }

        UpdateMoveAnimation();
    }

    /// <summary>Walk retreatStepDistance, pause retreatPauseDuration, then walk again.</summary>
    private void UpdateRetreatSteps()
    {
        if (retreatPaused)
        {
            retreatPauseTimer -= Time.deltaTime;
            if (retreatPauseTimer <= 0f)
            {
                // Pause finished -> start the next step
                retreatPaused = false;
                retreatStepStart = transform.position;
                repathTimer = 0f;
                StartMovement();
            }
        }
        else if (!HasArrivedAtRetreatPoint()
                 && Vector3.Distance(transform.position, retreatStepStart) >= retreatStepDistance)
        {
            // Walked far enough -> pause
            retreatPaused = true;
            retreatPauseTimer = retreatPauseDuration;
            StopMovement();
            if (Agent.isOnNavMesh) Agent.velocity = Vector3.zero;   // Stop immediately, no sliding
        }
    }

    private bool HasArrivedAtRetreatPoint()
    {
        return !Agent.pathPending && Agent.remainingDistance <= Agent.stoppingDistance + 0.05f;
    }

    private void SetMode(Mode newMode)
    {
        mode = newMode;
        repathTimer = 0f;
        retreatPaused = false;

        switch (newMode)
        {
            case Mode.Approaching:
                StartMovement();
                Agent.speed = approachSpeed;
                break;

            case Mode.Frozen:
                freezeTimer = freezeDuration;
                StopMovement();
                if (Agent.isOnNavMesh) Agent.velocity = Vector3.zero;   // Stop immediately, no sliding
                break;

            case Mode.Retreating:
                StartMovement();
                Agent.speed = retreatSpeed;
                retreatStepStart = transform.position;                  // First step starts here
                break;
        }
    }

    private void UpdateMoveAnimation()
    {
        if (animator == null) return;

        bool retreatMoving = mode == Mode.Retreating && !retreatPaused && !HasArrivedAtRetreatPoint();

        // Forward = 1, backward = -1 (reverse of move animation), frozen / paused / arrived = 0
        // In the Animator, enable "Multiplier" on the Move state and set it to the PlaybackSpeed parameter
        float speed = 0f;
        if (mode == Mode.Approaching) speed = 1f;
        else if (retreatMoving) speed = -1f;

        animator.SetFloat(PlaybackSpeedHash, speed);
    }
}