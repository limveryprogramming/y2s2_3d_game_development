using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;
using UnityEngine.UI;

// summary
// A door that animatronics push open (Bearly in the Kitchen, the Store Room...). Use it on any door.
//
// How it works:
// - The door starts OPEN (Start Open) and rests open.
// - The player closes it by looking at it and HOLDING Interact (left click). It swings closed fast (Close Seconds).
//   It only counts while the interact ray hits the door leaf's collider (under the Hinge), every frame.
// - Let go -> the door slowly swings open again by itself (Auto Open Seconds).
//   (Untick Open When Released to make it stay where it is unless an animatronic pushes it.)
// - While an animatronic is pushing (BeginPush ... EndPush) it always swings open when not held.
// - HeldClosedTime = how long the player has kept the door FULLY closed without letting go
//   (only counted while an animatronic is pushing). Animatronics use it to decide if the player defended.
//   Letting go, or the door not being fully closed, resets it to 0.
// - The hold ring (the Player's HoldRing) shows while the player holds the door:
//   it fills as the door closes. While an animatronic pushes it is hidden (Show Hold Progress While Pushed to show it).
//
// Door movement (Animator):
// - The Animator sits on the "Hinge" child (door leaf + handle), so only the leaf turns and the frame stays still.
// - It has ONE state ("DoorSwing") with the DoorOpen clip: Hinge rotation 0 -> -20 degrees (closed -> open).
// - This script picks the moment of the clip every frame (OpenAmount), so the Animator never plays on its own.
// - The clip only turns the Hinge (local rotation), so the whole door can be placed at any angle in the scene.
// - No Animator found: the hinge is turned from code by Open Angle instead.
public class AnimatronicDoor : MonoBehaviour
{
    // names used in the Animator Controller (the setup tool uses these too)
    public const string SwingStateName = "DoorSwing";
    public const string SpeedParameterName = "DoorSpeed";

    private static readonly int SwingStateHash = Animator.StringToHash(SwingStateName);
    private static readonly int SpeedHash = Animator.StringToHash(SpeedParameterName);

    [Header("Input")]
    [SerializeField] private InputActionAsset inputActions;     // the same asset the Player uses
    [SerializeField] private float interactDistance = 4.5f;       // how close the player must be to use the door

    [Header("Hold Ring")]
    [Tooltip("The same ring Image the Player uses for holding food (PlayerUI > HoldRing). Empty = borrow the Player's.")]
    [SerializeField] private Image holdRing;
    [Tooltip("Ticked: while an animatronic pushes, the ring shows the hold-to-defend progress. Unticked (default): no ring while pushed.")]
    [SerializeField] private bool showHoldProgressWhilePushed = false;

    [Header("Door")]
    [Tooltip("The part that swings (door leaf + handle). Empty = the child called \"Hinge\".")]
    [SerializeField] private Transform hinge;
    [Tooltip("The Animator on the Hinge. Empty = found automatically.")]
    [SerializeField] private Animator animator;
    [Tooltip("Only used when there is no Animator: degrees the hinge turns from code.")]
    [SerializeField] private float openAngle = -20f;
    [SerializeField] private bool startOpen = true;
    [Tooltip("Ticked: the door swings back open by itself when the player lets go. Unticked: only an animatronic opens it.")]
    [SerializeField] private bool openWhenReleased = true;
    [Tooltip("Only matters if this door also has a SceneDoor.\n" +
             "Ticked: while the SceneDoor is LOCKED, holding Interact holds this door shut (no 'Locked' rattle). " +
             "Once it unlocks (e.g. power at 100%), holding fills the ring and travels as usual.\n" +
             "Unticked: holding always travels, except while an animatronic pushes the door.")]
    [FormerlySerializedAs("blockSceneTravel")]
    [SerializeField] private bool holdShutWhileLocked = false;
    [Tooltip("Seconds to swing from fully open to fully closed while the player holds.")]
    [SerializeField] private float closeSeconds = 0.5f;
    [Tooltip("Seconds to creep from fully closed to fully open when nobody holds it.")]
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

    // true = holding Interact on this door means "hold it shut" right now, so a SceneDoor on it must step aside:
    // no SceneDoor, an animatronic is pushing, or (Hold Shut While Locked) the SceneDoor is still locked
    public bool OwnsHold
    {
        get { return sceneDoor == null || IsBeingPushed || (holdShutWhileLocked && sceneDoor.IsLocked); }
    }

    // seconds the player has kept the door fully closed without letting go (only while pushed)
    public float HeldClosedTime { get; private set; }

    // Other scripts (sound) can listen to this. true = the door started opening, false = it stopped opening
    public event Action<bool> OpeningChanged;

    private InputAction interactAction;
    private Camera playerCamera;
    private bool isOpening;
    private float holdGoal;          // seconds the pushing animatronic wants, only for the ring
    private bool ringInUse;          // true while this door is drawing on the shared ring
    private Quaternion hingeClosedRotation;
    private SceneDoor sceneDoor;     // the same door may also take the player to another scene

    private void Awake()
    {
        if (inputActions != null) interactAction = inputActions.FindAction("Player/Interact", true);
        else Debug.LogError(name + ": Input Actions is not assigned, the player cannot use the door.", this);

        if (hinge == null) hinge = transform.Find("Hinge");
        sceneDoor = GetComponentInParent<SceneDoor>();
        if (sceneDoor == null) sceneDoor = GetComponentInChildren<SceneDoor>();

        // the Animator lives on the Hinge, so only the door leaf turns and the frame stays still
        if (animator == null && hinge != null) animator = hinge.GetComponent<Animator>();
        if (animator == null) animator = GetComponentInParent<Animator>();

        if (hinge != null) hingeClosedRotation = hinge.localRotation;
        if (animator == null && hinge == null)
            Debug.LogError(name + ": no Animator and no Hinge child found, the door cannot move.", this);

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
        // holding counts only while Interact is pressed AND the interact ray hits the door leaf's collider this frame.
        // Look away (or the ray hits something else first) -> not holding, the door starts opening.
        // If this door is also a SceneDoor that the player may travel through, holding is only for animatronic pushes.
        bool canHold = OwnsHold;
        bool pressed = interactAction != null && interactAction.IsPressed();
        IsPlayerHolding = canHold && pressed && IsPlayerLookingAtDoor();

        // move the door
        bool opensByItself = IsBeingPushed || openWhenReleased;
        if (IsPlayerHolding)
        {
            OpenAmount = closeSeconds > 0f ? Mathf.MoveTowards(OpenAmount, 0f, Time.deltaTime / closeSeconds) : 0f;
        }
        else if (opensByItself)
        {
            OpenAmount = autoOpenSeconds > 0f ? Mathf.MoveTowards(OpenAmount, 1f, Time.deltaTime / autoOpenSeconds) : 1f;
        }

        SetOpening(!IsPlayerHolding && opensByItself && OpenAmount < 1f);
        ApplyPose();

        // count how long the player has held it fully closed (only matters while being pushed)
        if (IsBeingPushed && IsPlayerHolding && IsClosed) HeldClosedTime += Time.deltaTime;
        else HeldClosedTime = 0f;

        UpdateRing();
    }

    private void UpdateRing()
    {
        if (holdRing == null) return;

        // show the ring while the player holds the door and nobody pushes it (how far the door is closed).
        // While an animatronic pushes, the ring is hidden: the player must not see how long they still have to hold.
        if (IsPlayerHolding && (!IsBeingPushed || showHoldProgressWhilePushed))
        {
            ringInUse = true;
            if (IsBeingPushed) holdRing.fillAmount = holdGoal > 0f ? Mathf.Clamp01(HeldClosedTime / holdGoal) : 1f;
            else holdRing.fillAmount = 1f - OpenAmount;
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

    // show the pose for OpenAmount: pick that moment of the DoorOpen clip (0 = closed, 1 = open)
    private void ApplyPose()
    {
        if (animator != null)
        {
            animator.Play(SwingStateHash, 0, OpenAmount);
            return;
        }

        // no Animator: turn the hinge from code instead (same ease in / out as the clip)
        if (hinge != null)
        {
            float angle = openAngle * Mathf.SmoothStep(0f, 1f, OpenAmount);
            hinge.localRotation = hingeClosedRotation * Quaternion.Euler(0f, angle, 0f);
        }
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
        // it must be the door leaf's own collider (under the Hinge), not the frame, a wall or anything in front of it
        Transform leaf = hinge != null ? hinge : transform;
        bool hitDoor = hitSomething && hit.collider.transform.IsChildOf(leaf);

        // debug only: the line stops where the ray hit something, otherwise it shows the full interact distance
        if (showDebugRay)
        {
            float length = hitSomething ? hit.distance : interactDistance;
            Debug.DrawRay(ray.origin, ray.direction * length, hitDoor ? Color.green : Color.red);
        }

        return hitDoor;
    }
}
