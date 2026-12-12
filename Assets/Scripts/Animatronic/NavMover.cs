using UnityEngine;
using UnityEngine.AI;

// summary
// Moving an animatronic around: shared by every character, so the "set destination every X seconds,
// stop without sliding, am I close enough" code lives in one place.
// Plain C# class (not a component): AnimatronicBase creates one in Awake, characters use it as Mover.
// Without a NavMeshAgent (or off the NavMesh) it slides straight toward the target instead.
public class NavMover
{
    private readonly NavMeshAgent agent;
    private readonly Transform body;
    private float speed;
    private float repathTimer;

    public NavMover(NavMeshAgent agent, Transform body)
    {
        this.agent = agent;
        this.body = body;
    }

    public bool HasAgent
    {
        get { return agent != null; }
    }

    private bool OnNavMesh
    {
        get { return agent != null && agent.enabled && agent.isOnNavMesh; }
    }

    // current movement speed (for the Animator)
    public float CurrentSpeed
    {
        get { return OnNavMesh && !agent.isStopped ? agent.velocity.magnitude : 0f; }
    }

    // the flat direction it is about to move in (along the NavMesh path); zero when standing still
    public Vector3 MoveDirection
    {
        get
        {
            if (!OnNavMesh || agent.isStopped) return Vector3.zero;
            Vector3 v = agent.desiredVelocity;
            v.y = 0f;
            return v.sqrMagnitude > 0.01f ? v.normalized : Vector3.zero;
        }
    }

    // start moving at this speed; the next MoveTowards sets the destination right away
    public void Go(float newSpeed)
    {
        speed = newSpeed;
        repathTimer = 0f;
        if (!OnNavMesh) return;
        agent.speed = newSpeed;
        agent.isStopped = false;
    }

    // stop where it is (the agent keeps its path, Go continues it)
    public void Stop()
    {
        if (OnNavMesh) agent.isStopped = true;
    }

    // stop right away, no sliding
    public void Halt()
    {
        if (!OnNavMesh) return;
        agent.isStopped = true;
        agent.velocity = Vector3.zero;
    }

    // stop and forget the path (after a jumpscare / reset)
    public void Clear()
    {
        if (!OnNavMesh) return;
        agent.isStopped = true;
        agent.ResetPath();
    }

    // call every frame while moving: refreshes the destination every repathInterval seconds
    public void MoveTowards(Vector3 target, float repathInterval)
    {
        if (OnNavMesh)
        {
            repathTimer -= Time.deltaTime;
            if (repathTimer > 0f) return;
            repathTimer = repathInterval;
            agent.SetDestination(target);
            return;
        }

        // no NavMesh: slide straight to the target (height stays the same)
        Vector3 flat = new Vector3(target.x, body.position.y, target.z);
        body.position = Vector3.MoveTowards(body.position, flat, speed * Time.deltaTime);
    }

    // on the NavMesh, the path is worked out and the agent has reached its end (it cannot get any closer).
    // The agent drops its path when it arrives, so "no path" or "standing still" both count as arrived.
    public bool ReachedPathEnd
    {
        get
        {
            if (!OnNavMesh || agent.pathPending) return false;
            if (agent.remainingDistance > agent.stoppingDistance + 0.1f) return false;
            return !agent.hasPath || agent.velocity.sqrMagnitude < 0.01f;
        }
    }

    // close enough to a position? (ignores height)
    public bool IsNear(Vector3 position, float distance)
    {
        Vector3 offset = position - body.position;
        offset.y = 0f;
        return offset.sqrMagnitude <= distance * distance;
    }
}
