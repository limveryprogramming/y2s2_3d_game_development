using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// summary
// A door that animatronics push open (Bearly in the Kitchen, the Store Room...). Use it on any door.
//
// How it works:
// - The player keeps the door shut by looking at it and HOLDING Interact (left click).
//   While holding, the door swings closed fast (Close Seconds).
// - While an animatronic is pushing (BeginPush ... EndPush) and the player is NOT holding,
//   the door slowly opens by itself (Auto Open Seconds).
// - When nobody is pushing, the door just stays where it is.
// - HeldClosedTime = how long the player has kept the door FULLY closed without letting go
//   (only counted while an animatronic is pushing). Animatronics use it to decide if the player defended.
//   Letting go, or the door not being fully closed, resets it to 0.
// - While an animatronic is pushing, the hold ring shows HeldClosedTime / the goal the animatronic asked for.
//
// The door pose comes from an Animator on the hinge (the parent "doorHinge" / "DoorMiddlePoint").
// The Animator has ONE state ("DoorSwing") with the DoorOpen clip (0 = closed, 1 = open).
// This script picks the pose itself every frame (OpenAmount), so the Animator never plays on its own.
// Sound is not handled here: DoorSfx listens to the OpeningChanged event.
public class AnimatronicDoor : MonoBehaviour
{
    // names used in the Animator Controller (the setup tool uses these too)
    public const string SwingStateName = "DoorSwing";
    public const string SpeedParameterName = "DoorSpeed";

    private static readonly int SwingStateHash = Animator.StringToHash(SwingStateName);
    private static readonly int SpeedHash = Animator.StringToHash(SpeedParameterName);

    [Header("Input")]
    [SerializeField] private InputActionAsset inputActions;     // the same asset the Player uses
    [SerializeField] private float interactDistance = 3f;       // how close the player must be to use the door

    [Header("Hold Ring")]
    [Tooltip("The same ring Image the Player uses for holding food (PlayerUI > HoldRing). Empty = borrow the Player's.")]
    [SerializeField] private Image holdRing;

    [Header("Door")]
    [SerializeField] private Animator animator;                 // the Animator on the door hinge
    [SerializeField] private bool startOpen = false;
    [Tooltip("Seconds to swing from fully open to fully closed while the player holds.")]
    [SerializeField] private float closeSeconds = 0.5f;
    [Tooltip("Seconds to creep from fully closed to fully open while an animatronic pushes and nobody holds.")]
    [SerializeField] private float autoOpenSeconds = 3f;

    [Tooltip("Print push / defend info to the Console.")]
    [SerializeField] private bool showDebugLog = true;

    [Tooltip("Draw the interact ray in the Scene view (Game view too if Gizmos is on). Green = aiming at the door, red = not.")]
    [SerializeField] private bool showDebugRay = true;

    // 0 = fully closed, 1 = fully open
    public float OpenAmount { get; private set; }
    public bool IsClosed { get { return OpenAmount <= 0f; } }

    // true while an animatronic is pushing the door open
    public bool IsBeingPushed { get; private set; }

    // true while the player is holding Interact on this door
    public bool IsPlayerHolding { get; private set; }

    // seconds the player has kept the door fully closed without letting go (only while pushed)
    public float HeldClosedTime { get; private set; }

    // Other scripts (sound) can listen to this. true = the door started opening, false = it stopped opening
    public event Action<bool> OpeningChanged;

    private InputAction interactAction;
    private Camera playerCamera;
    private bool isOpening;
    private float holdGoal;          // seconds the pushing animatronic wants, only for the ring
    private bool ringInUse;          // true while this door is drawing on the shared ring

    private void Awake()
    {
        if (inputActions != null) interactAction = inputActions.FindAction("Player/Interact", true);
        else Debug.LogError(name + ": Input Actions is not assigned, the player cannot use the door.", this);

        if (animator == null) animator = GetComponentInParent<Animator>();
        if (animator == null) Debug.LogError(name + ": no Animator found. Run Tools > Kitchen > Setup Door Animator.", this);

        OpenAmount = startOpen ? 1f : 0f;
    }

    private void Start()
    {
        playerCamera = Camera.main;

        // if no ring is assigned in the Inspector, borrow the Player's food hold ring
        if (holdRing == null)
        {
            PlayerCameraPointerScript pointer = FindAnyObjectByType<PlayerCameraPointerScript>();
            if (pointer != null) holdRing = pointer.holdRing;
            if (holdRing == null) Debug.LogWarning(name + ": no Hold Ring found, the door still works but no ring is shown.", this);
        }

        // the Animator never plays by itself, this script sets the pose every frame
        if (animator != null) animator.SetFloat(SpeedHash, 0f);
        ApplyPose();
    }

    private void OnEnable()
    {
        interactAction?.Enable();
    }

    // An animatronic starts pushing the door. holdSeconds is only used to fill the hold ring.
    public void BeginPush(float holdSeconds)
    {
        IsBeingPushed = true;
        holdGoal = holdSeconds;
        HeldClosedTime = 0f;
        if (showDebugLog) Debug.Log("[" + name + "] is being pushed. Hold it closed for " + holdSeconds + "s!");
    }

    // The animatronic stops pushing. The door stays where it is.
    public void EndPush()
    {
        IsBeingPushed = false;
        HeldClosedTime = 0f;
        SetOpening(false);
        ClearRing();
    }

    private void Update()
    {
        IsPlayerHolding = interactAction != null && interactAction.IsPressed() && IsPlayerLookingAtDoor();

        // move the door
        if (IsPlayerHolding)
        {
            OpenAmount = closeSeconds > 0f ? Mathf.MoveTowards(OpenAmount, 0f, Time.deltaTime / closeSeconds) : 0f;
        }
        else if (IsBeingPushed)
        {
            OpenAmount = autoOpenSeconds > 0f ? Mathf.MoveTowards(OpenAmount, 1f, Time.deltaTime / autoOpenSeconds) : 1f;
        }

        SetOpening(!IsPlayerHolding && IsBeingPushed && OpenAmount < 1f);
        ApplyPose();

        // count how long the player has held it fully closed (only matters while being pushed)
        if (IsBeingPushed && IsPlayerHolding && IsClosed) HeldClosedTime += Time.deltaTime;
        else HeldClosedTime = 0f;

        UpdateRing();
    }

    private void UpdateRing()
    {
        if (holdRing == null) return;

        // only use the ring while the player is fighting an animatronic on this door
        if (IsBeingPushed && IsPlayerHolding)
        {
            ringInUse = true;
            holdRing.fillAmount = holdGoal > 0f ? Mathf.Clamp01(HeldClosedTime / holdGoal) : 1f;
        }
        else
        {
            ClearRing();
        }
    }

    // only clear the ring if the door was the one filling it,
    // so it does not wipe the ring while the player is holding food
    private void ClearRing()
    {
        if (!ringInUse) return;
        ringInUse = false;
        if (holdRing != null) holdRing.fillAmount = 0f;
    }

    private void SetOpening(bool opening)
    {
        if (isOpening == opening) return;
        isOpening = opening;
        OpeningChanged?.Invoke(opening);
    }

    private void ApplyPose()
    {
        if (animator == null) return;
        animator.Play(SwingStateHash, 0, OpenAmount);
    }

    // true if the center of the screen is pointing at this door (or its handle) and it is close enough
    private bool IsPlayerLookingAtDoor()
    {
        if (playerCamera == null) playerCamera = Camera.main;
        if (playerCamera == null) return false;

        //create a line
        Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);

        //launch a line and check the line have hit something or not
        bool hitSomething = Physics.Raycast(ray, out RaycastHit hit, interactDistance, ~0, QueryTriggerInteraction.Ignore);

        //check is it hit door
        bool hitDoor = hitSomething && hit.transform.IsChildOf(transform);

        // debug only: the line stops where the ray hit something, otherwise it shows the full interact distance
        if (showDebugRay)
        {
            float length = hitSomething ? hit.distance : interactDistance;
            Debug.DrawRay(ray.origin, ray.direction * length, hitDoor ? Color.green : Color.red);
        }

        return hitDoor;
    }
}
