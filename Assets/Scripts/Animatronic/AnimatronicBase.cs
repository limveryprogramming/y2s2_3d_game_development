using System;
using UnityEngine;
using UnityEngine.AI;

// Base class for every animatronic.
// It only holds what ALL animatronics share: finding the player, activating,
// jumpscare, reset and events.
// Each character writes its own behaviour in Tick().
//
// Data vs behaviour:
// - Profile (AnimatronicProfile asset): who it is (Id) + its dice numbers. Shared by every scene.
// - Each character also has its own settings asset (SheepySettings, BearlySettings...) for its numbers.
// - This component only keeps scene things (Animator, points, door, camera...).
public abstract class AnimatronicBase : MonoBehaviour
{
    [Header("Data")]
    [Tooltip("Who this animatronic is + its dice numbers (Create > Game > Animatronic > Profile).")]
    [SerializeField] private AnimatronicProfile profile;

    [Header("Common References")]
    [Tooltip("Optional. Empty = the first Animator on this object or its children (e.g. the model).")]
    [SerializeField] protected Animator animator;

    [Tooltip("Ticked = turns on by itself when the scene starts, no trigger needed.\n" +
             "Not ticked = waits until the player walks into an AnimatronicActivationZone.")]
    [SerializeField] private bool activateOnStart = false;

    [Tooltip("If the NavMeshAgent is not on the NavMesh at start, look this far for the closest NavMesh point.")]
    [SerializeField] private float navMeshSnapDistance = 5f;

    [Tooltip("Teleport without a NavMesh (e.g. Bearly): stand the model's FEET on the floor under the point.\n" +
             "So a point placed at floor height does not push the model into the floor, whatever the model's pivot is.")]
    [SerializeField] private bool snapTeleportToFloor = true;

    public AnimatronicProfile Profile
    {
        get { return profile; }
    }

    // Which animatronic this is (used by AnimatronicLevelManager to give it the right level)
    public AnimatronicId Id
    {
        get { return profile != null ? profile.Id : default; }
    }

    public bool HasProfile
    {
        get { return profile != null; }
    }

    // true = this animatronic must stay hidden at the current night step (e.g. Bearly before 6 AM).
    // AnimatronicLevelManager never switches it on while this is true.
    public virtual bool HiddenAtCurrentStage
    {
        get { return false; }
    }

    public bool IsActive { get; private set; }
    public bool HasJumpscared { get; private set; }

    // Other scripts (UI, audio, game manager) can listen to these
    public event Action Activated;
    public event Action Jumpscared;

    protected NavMeshAgent Agent { get; private set; }      // can be null if the character does not use NavMesh
    protected NavMover Mover { get; private set; }          // never null (works without an agent too)
    protected AnimatronicPoints Points { get; private set; }    // optional, null if this animatronic has no points
    protected Transform Player { get; private set; }
    protected Vector3 SpawnPosition { get; private set; }
    protected Quaternion SpawnRotation { get; private set; }

    private float feetOffset;       // pivot height above the lowest point of the model
    private bool hasFeetOffset;
    private JumpscareCameraRig jumpscareCamera;     // null if the profile has no Jumpscare Camera settings
    private PlayerController lockedPlayer;          // the player we froze for the jumpscare (given back on reset)

    protected static readonly int ActiveHash = Animator.StringToHash("Active");
    protected static readonly int JumpscareHash = Animator.StringToHash("Jumpscare");

    protected virtual void Awake()
    {
        if (profile == null)
            Debug.LogError(name + ": no Animatronic Profile assigned. Drag one in (Assets/Settings/Animatronic).", this);

        Agent = GetComponent<NavMeshAgent>();
        Mover = new NavMover(Agent, transform);
        Points = GetComponent<AnimatronicPoints>();
        if (animator == null) animator = GetComponentInChildren<Animator>();

        // remember where we started, used for reset
        SpawnPosition = transform.position;
        SpawnRotation = transform.rotation;
        CacheFeetOffset();

        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null) Player = playerObj.transform;

        CreateJumpscareCamera();
        PreloadJumpscareSound();
    }

    // In a build, clips with "Preload Audio Data" off are only loaded on their first play, and a PlayOneShot
    // on a clip that is not loaded yet can stay silent (the Editor always has them loaded, so it never shows there).
    // Load the scream now, when the room starts, so it is ready the moment the jumpscare happens.
    private void PreloadJumpscareSound()
    {
        float volume;
        AudioClip clip = GetJumpscareClip(out volume);
        if (clip != null && clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
    }

    // the camera that locks onto this animatronic's face when it jumpscares (only if the profile asks for it).
    // Uses the JumpscareCamera already in the Hierarchy (see Tools > Animatronic > Add Jumpscare Camera + Light), else makes one now.
    private void CreateJumpscareCamera()
    {
        if (profile == null || profile.JumpscareCamera == null) return;

        jumpscareCamera = GetComponentInChildren<JumpscareCameraRig>(true);
        if (jumpscareCamera == null)
        {
            GameObject cam = new GameObject("JumpscareCamera");
            cam.transform.SetParent(transform, false);
            jumpscareCamera = cam.AddComponent<JumpscareCameraRig>();
        }
        jumpscareCamera.Init(profile.JumpscareCamera, transform, animator);
    }

#if UNITY_EDITOR
    // Edit mode: Tools > Animatronic > Add Jumpscare Camera + Light (or right-click this component's header).
    // Adds a "JumpscareCamera" child and a "JumpscareLight" child (placed where the automatic light would be),
    // so the light can be moved / tuned by hand in the Scene view. Returns false if both were already there.
    public bool EditorAddJumpscareCameraAndLight()
    {
        bool added = false;

        if (GetComponentInChildren<JumpscareCameraRig>(true) == null)
        {
            GameObject cam = new GameObject("JumpscareCamera");
            UnityEditor.Undo.RegisterCreatedObjectUndo(cam, "Add Jumpscare Camera");
            cam.transform.SetParent(transform, false);
            cam.AddComponent<JumpscareCameraRig>();
            added = true;
        }

        if (GetComponentInChildren<JumpscareFaceLight>(true) == null)
        {
            JumpscareCameraSettings settings = profile != null ? profile.JumpscareCamera : null;
            JumpscareFaceLight light = JumpscareFaceLight.CreateInEditor(transform, settings);
            UnityEditor.Undo.RegisterCreatedObjectUndo(light.gameObject, "Add Jumpscare Light");
            added = true;
        }

        return added;
    }

    [ContextMenu("Add Jumpscare Camera + Light")]
    private void AddJumpscareCameraAndLightMenu()
    {
        if (Application.isPlaying) { Debug.LogWarning("Do this in Edit mode (or in the prefab).", this); return; }
        if (!EditorAddJumpscareCameraAndLight()) Debug.Log(name + ": already has a Jumpscare Camera and Light.", this);
    }
#endif

    // Log an error and switch this animatronic off when its settings asset is missing (no nulls at runtime)
    protected bool RequireSettings(UnityEngine.Object settings, string slotName)
    {
        if (settings != null) return true;
        Debug.LogError(name + ": " + slotName + " is empty, the animatronic is switched off. "
            + "Drag the asset in from Assets/Settings/Animatronic.", this);
        enabled = false;
        return false;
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

    // Called when a player collider contact passes CanJumpscare()
    protected virtual void OnPlayerContact()
    {
        TriggerJumpscare();
    }

    // Turn the character on (called by the activation zone)
    public void Activate()
    {
        if (IsActive || !enabled) return;
        IsActive = true;
        StartMovement();
        SetAnimatorActive(true);
        OnActivated();
        Activated?.Invoke();
    }

    // Put the character back at its spawn point (for example when the game restarts)
    public void ResetAnimatronic()
    {
        if (!enabled) return;   // switched off because its settings asset is missing (error already logged)
        IsActive = false;
        HasJumpscared = false;

        if (Agent != null) Agent.enabled = true;
        TeleportTo(RestPosition);
        transform.rotation = SpawnRotation;

        StopMovement();
        ResetAnimator();
        if (jumpscareCamera != null) jumpscareCamera.Stop();
        UnlockPlayer();
        OnReset();
    }

    // Another animatronic just jumpscared the player: stop right where we are.
    // No more Tick(), no contact jumpscare (both need IsActive), so a second jumpscare cannot steal
    // the camera and no blackout can darken the first one. The room reloads soon after (NightFailRestart).
    public void FreezeForOtherJumpscare()
    {
        if (!enabled || !IsActive || HasJumpscared) return;
        IsActive = false;
        Mover.Clear();
        OnFrozenByOtherJumpscare();
    }

    // Optional: stop running coroutines and give back anything changed in the room (lights, doors...)
    protected virtual void OnFrozenByOtherJumpscare() { }

    // The player cannot walk or look around during a jumpscare (every animatronic, camera lock or not).
    // Disabling PlayerController also switches off its move / look input (its OnDisable).
    private void LockPlayer()
    {
        PlayerController controller = Player != null ? Player.GetComponent<PlayerController>() : null;
        if (controller == null || !controller.enabled) return;

        controller.enabled = false;
        lockedPlayer = controller;
    }

    private void UnlockPlayer()
    {
        if (lockedPlayer != null) lockedPlayer.enabled = true;
        lockedPlayer = null;
    }

    // Stop the character and tell everyone the jumpscare happened
    protected void TriggerJumpscare()
    {
        if (HasJumpscared) return;
        HasJumpscared = true;

        Mover.Clear();
        PlayJumpscareAnimation();
        LockPlayer();
        if (jumpscareCamera != null)
        {
            jumpscareCamera.SampleCameraClip(0f);     // separate camera clip: first frame now (no-op otherwise)
            if (profile.JumpscareCamera.SnapToPlayerView) SnapToPlayerView();
            jumpscareCamera.Play();
        }
        else Debug.Log("[" + name + "] jumpscare (no Jumpscare Camera in its profile, the view stays as it is)", this);

        PlayJumpscareSound();
        Jumpscared?.Invoke();
    }

    // Jumpscare scream from GameAudioLibrary (2D, loud). Sheepy's is played quieter (Sheepy Jumpscare Volume).
    private void PlayJumpscareSound()
    {
        float volume;
        AudioClip clip = GetJumpscareClip(out volume);
        if (clip == null) return;
        if (clip.loadState != AudioDataLoadState.Loaded) clip.LoadAudioData();
        GameSfx.Play2D(clip, volume);
    }

    // this animatronic's scream from GameAudioLibrary and how loud it plays (null when there is none)
    private AudioClip GetJumpscareClip(out float volume)
    {
        volume = 1f;
        GameAudioLibrary lib = GameSfx.Lib;
        if (lib == null) return null;
        volume = lib.jumpscareVolume;
        if (Id == AnimatronicId.Sheepy)
        {
            volume *= lib.sheepyJumpscareVolume;
            return lib.sheepyJumpscare;
        }
        if (Id == AnimatronicId.Bearly) return lib.bearlyJumpscare;
        if (Id == AnimatronicId.KeyKey) return lib.keyKeyJumpscare;
        return null;
    }

    // Testing: right-click the component header in Play mode -> Test Jumpscare / Test Reset
    [ContextMenu("Test Jumpscare")]
    private void TestJumpscare()
    {
        if (!Application.isPlaying) { Debug.LogWarning("Test Jumpscare only works in Play mode.", this); return; }
        TriggerJumpscare();
    }

    [ContextMenu("Test Reset")]
    private void TestReset()
    {
        if (Application.isPlaying) ResetAnimatronic();
    }

    // Jump straight into the Jumpscare state (no cross-fade), and pose it now: so an animated camera
    // is already on its first key this frame, instead of at the model's pivot for a frame or two.
    // Falls back to the Jumpscare trigger if the controller has no state called "Jumpscare".
    private void PlayJumpscareAnimation()
    {
        if (animator == null || animator.runtimeAnimatorController == null) return;

        if (animator.HasState(0, JumpscareHash))
        {
            animator.Play(JumpscareHash, 0, 0f);
            animator.Update(0f);
        }
        else
        {
            animator.SetTrigger(JumpscareHash);
        }
    }

    // Turn to the player and slide (flat, feet stay on the floor) so the animated camera's first frame sits
    // at the player's eyes. The view stays where the player was standing and the animatronic lunges at them,
    // like the shot made in Maya.
    private void SnapToPlayerView()
    {
        Transform cam = jumpscareCamera.AnimatedCamera;
        Camera view = Camera.main;
        if (cam == null || view == null) return;

        Vector3 eye = view.transform.position;
        TurnTowards(eye, 0f);

        Vector3 slide = eye - jumpscareCamera.AnimatedViewPosition;   // the pulled-back view, not the Maya node
        slide.y = 0f;

        // the agent would pull it back onto its NavMesh path; ResetAnimatronic turns it back on
        if (Agent != null) Agent.enabled = false;
        transform.position += slide;
    }

    // How far from the player (flat) the animatronic has to stand so the jumpscare camera's first frame
    // is already at the player's eyes: jumpscaring at this distance means SnapToPlayerView barely moves it.
    // -1 = no animated camera clip to measure (or no snap), use your own distance.
    private float standDistance = float.NaN;    // NaN = not measured yet

    protected float JumpscareStandDistance()
    {
        if (!float.IsNaN(standDistance)) return standDistance;
        standDistance = -1f;

        if (jumpscareCamera == null || jumpscareCamera.AnimatedCamera == null) return standDistance;
        JumpscareCameraSettings cam = profile.JumpscareCamera;
        if (!cam.SnapToPlayerView || cam.AnimatedCameraClip == null) return standDistance;

        jumpscareCamera.SampleCameraClip(0f);   // pose the camera node at its first frame
        Vector3 offset = jumpscareCamera.AnimatedViewPosition - transform.position;
        offset.y = 0f;
        standDistance = offset.magnitude;
        Debug.Log("[" + name + "] jumpscare stand distance = " + standDistance.ToString("0.00") + "m", this);
        return standDistance;
    }

    // Runs when this character touches or collides with the player
    private void OnTriggerEnter(Collider other)
    {
        TryJumpscareOnContact(other);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (collision != null) TryJumpscareOnContact(collision.collider);
    }

    private void TryJumpscareOnContact(Collider other)
    {
        if (!IsActive || HasJumpscared || other == null) return;
        if (!other.CompareTag("Player")) return;
        if (!CanJumpscare()) return;

        OnPlayerContact();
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
        else transform.position = OnFloor(position);
    }

    // Where TeleportTo would put the pivot for this point (feet on the floor), without moving there.
    // For characters that walk to a point themselves instead of teleporting.
    protected Vector3 FloorPosition(Vector3 point)
    {
        return OnFloor(point);
    }

    // how far the pivot is above the bottom of the model (the feet), measured once at the start
    private void CacheFeetOffset()
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return;

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);

        feetOffset = transform.position.y - bounds.min.y;
        hasFeetOffset = true;
    }

    // the floor under the point (ignoring our own colliders), then lift the pivot so the feet stand on it.
    // No floor found -> the point itself is treated as the feet height.
    private Vector3 OnFloor(Vector3 point)
    {
        if (!snapTeleportToFloor || !hasFeetOffset) return point;

        float floorY = point.y;
        float nearest = float.MaxValue;
        RaycastHit[] hits = Physics.RaycastAll(point + Vector3.up * 2f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit hit in hits)
        {
            if (hit.transform.IsChildOf(transform)) continue;
            if (hit.distance < nearest)
            {
                nearest = hit.distance;
                floorY = hit.point.y;
            }
        }

        return new Vector3(point.x, floorY + feetOffset, point.z);
    }

    // Scene view helper for tuning the jumpscare camera: red = face point, yellow = camera position
    // (with an Animated Camera the yellow sphere only shows up in Play mode, once the node exists)
    private void OnDrawGizmosSelected()
    {
        if (profile == null || profile.JumpscareCamera == null) return;

        JumpscareCameraSettings cam = profile.JumpscareCamera;
        Vector3 face = cam.GetFacePoint(transform, cam.FindFaceBone(transform));
        Vector3 eye;
        if (cam.UsesAnimatedCamera)
        {
            Transform node = cam.FindAnimatedCamera(transform);
            if (node == null) return;
            eye = node.position;
        }
        else
        {
            eye = cam.GetCameraPoint(transform, face);
        }

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(face, 0.08f);
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(eye, 0.12f);
        Gizmos.DrawLine(eye, face);
    }

    // Turn (around Y only) toward a point. degreesPerSecond <= 0 = turn instantly.
    // For characters that control their own facing (NavMeshAgent.updateRotation = false).
    protected void TurnTowards(Vector3 point, float degreesPerSecond)
    {
        Vector3 dir = point - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return;

        Quaternion target = Quaternion.LookRotation(dir);
        transform.rotation = degreesPerSecond <= 0f
            ? target
            : Quaternion.RotateTowards(transform.rotation, target, degreesPerSecond * Time.deltaTime);
    }

    // Turn to face the way it is moving along its NavMesh path (so it runs around corners, not at the
    // player through walls). backwards = turn its back to the path (walking backwards the way it came).
    // Standing still: keeps the current facing. No NavMesh: falls back to facing the target itself.
    protected void FaceAlongPath(Vector3 fallbackTarget, float degreesPerSecond, bool backwards = false)
    {
        Vector3 dir = Mover.MoveDirection;
        if (dir == Vector3.zero)
        {
            if (Agent != null && Agent.enabled && Agent.isOnNavMesh) return;
            dir = fallbackTarget - transform.position;
        }
        if (backwards) dir = -dir;

        TurnTowards(transform.position + dir, degreesPerSecond);
    }

    private NavMeshPath facingPath;

    // Instantly face the first corner of the NavMesh path to the target (the target itself if there is no path).
    // For the moment it starts moving, so it already faces the way it is about to go.
    protected void FaceFirstPathCorner(Vector3 target)
    {
        Vector3 look = target;
        if (Agent != null && Agent.enabled && Agent.isOnNavMesh)
        {
            if (facingPath == null) facingPath = new NavMeshPath();
            if (Agent.CalculatePath(target, facingPath) && facingPath.corners.Length > 1)
                look = facingPath.corners[1];
        }
        TurnTowards(look, 0f);
    }

    protected void StopMovement()
    {
        Mover.Stop();
    }

    protected void StartMovement()
    {
        if (Agent != null && Agent.isOnNavMesh) Agent.isStopped = false;
    }

    protected void SetAnimatorActive(bool active)
    {
        if (animator != null && animator.runtimeAnimatorController != null) animator.SetBool(ActiveHash, active);
    }

    // back to the default state (after a jumpscare the Animator is still in the Jumpscare state)
    private void ResetAnimator()
    {
        if (animator == null || animator.runtimeAnimatorController == null) return;
        animator.Rebind();
        animator.Update(0f);
        SetAnimatorActive(false);
    }
}
