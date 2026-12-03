using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// summary
// The kitchen door. The player can only CLOSE it: look at the open door and HOLD Interact (left click)
// until the hold ring fills up (Hold To Close Seconds). Letting go or looking away resets the ring.
// The player can never open it. Only animatronics (like Bearly) open it with Open(), and check it with IsClosed.
//
// The movement is done by an Animator on the door's hinge (the parent object "doorHinge").
// The Animator has ONE state ("DoorSwing") that plays the DoorOpen clip (closed -> open, 4 seconds).
// - Opening: the clip plays forward at normal speed.
// - Closing: the SAME clip plays backward, faster (Close Speed), starting from wherever the door is now.
//   So if the player closes the door halfway through opening, it swings back smoothly with no jump.
// Sound is not handled here: DoorSfx listens to the StateChanged event.
public class KitchenDoor : MonoBehaviour
{
    // names used in the Animator Controller (the setup tool uses these too)
    public const string SwingStateName = "DoorSwing";
    public const string SpeedParameterName = "DoorSpeed";

    private static readonly int SwingStateHash = Animator.StringToHash(SwingStateName);
    private static readonly int SpeedHash = Animator.StringToHash(SpeedParameterName);

    [Header("Input")]
    [SerializeField] private InputActionAsset inputActions;     // the same asset the Player uses
    [SerializeField] private float interactDistance = 3f;       // how close the player must be to use the door

    [Header("Hold To Close")]
    [Tooltip("The same ring Image the Player uses for holding food (PlayerUI > HoldRing).")]
    [SerializeField] private Image holdRing;
    [Tooltip("How many seconds the player must hold Interact while looking at the door before it closes.")]
    [SerializeField] private float holdToCloseSeconds = 1f;

    [Header("Door")]
    [SerializeField] private Animator animator;                 // the Animator on the door hinge
    [SerializeField] private bool startOpen = false;            // closed at the start, Bearly opens it when it attacks
    [SerializeField] private float openSpeed = 1f;              // 1 = the open clip's normal length (4 seconds)
    [SerializeField] private float closeSpeed = 8f;             // 8 = closes 8x faster than it opens (0.5 seconds)

    [Tooltip("Print open / close to the Console.")]
    [SerializeField] private bool showDebugLog = true;

    [Tooltip("Draw the interact ray in the Scene view (Game view too if Gizmos is on). Green = aiming at the door, red = not.")]
    [SerializeField] private bool showDebugRay = true;

    public bool IsClosed { get; private set; }

    // Other scripts (sound, UI) can listen to this. true = closed, false = opened
    public event Action<bool> StateChanged;

    private InputAction interactAction;
    private Camera playerCamera;
    private float holdTimer;
    private bool isHolding;

    private void Awake()
    {
        if (inputActions != null) interactAction = inputActions.FindAction("Player/Interact", true);
        else Debug.LogError(name + ": Input Actions is not assigned, the player cannot use the door.", this);

        if (animator == null) animator = GetComponentInParent<Animator>();
        if (animator == null) Debug.LogError(name + ": no Animator found. Run Tools > Kitchen > Setup Door Animator.", this);

        IsClosed = !startOpen;
    }

    private void Start()
    {
        playerCamera = Camera.main;

        // if no ring is assigned in the Inspector, borrow the Player's food hold ring
        if (holdRing == null)
        {
            PlayerCameraPointerScript pointer = FindAnyObjectByType<PlayerCameraPointerScript>();
            if (pointer != null) holdRing = pointer.holdRing;
            if (holdRing == null) Debug.LogWarning(name + ": no Hold Ring found, the door still closes after holding but no ring is shown.", this);
        }

        // show the starting state right away, without playing the animation
        if (animator != null)
        {
            animator.Play(SwingStateHash, 0, IsClosed ? 0f : 1f);
            animator.SetFloat(SpeedHash, 0f);
        }
    }

    private void OnEnable()
    {
        interactAction?.Enable();
    }

    private void Update()
    {
        bool lookingAtDoor = IsPlayerLookingAtDoor();

        // the player can only CLOSE the door. Opening is done by animatronics (Bearly) through Open().
        // closing needs a hold: keep Interact pressed while looking at the door until the ring is full.
        bool holdingOnDoor = !IsClosed && lookingAtDoor && interactAction != null && interactAction.IsPressed();

        if (!holdingOnDoor)
        {
            CancelHold();
            return;
        }

        isHolding = true;
        holdTimer += Time.deltaTime;
        float progress = holdToCloseSeconds > 0f ? Mathf.Clamp01(holdTimer / holdToCloseSeconds) : 1f;
        if (holdRing != null) holdRing.fillAmount = progress;

        if (progress >= 1f)
        {
            Close();
            CancelHold();
        }
    }

    // reset the hold. Only clear the ring if the door was the one filling it,
    // so it does not wipe the ring while the player is holding food.
    private void CancelHold()
    {
        if (!isHolding) return;
        isHolding = false;
        holdTimer = 0f;
        if (holdRing != null) holdRing.fillAmount = 0f;
    }

    public void Open()
    {
        SetClosed(false);
    }

    public void Close()
    {
        SetClosed(true);
    }

    private void SetClosed(bool closed)
    {
        if (IsClosed == closed) return;
        IsClosed = closed;
        PlaySwing(closed ? -closeSpeed : openSpeed);

        if (showDebugLog) Debug.Log("[" + name + "] " + (closed ? "closed" : "opened"));
        StateChanged?.Invoke(closed);
    }

    // play the swing clip forward (positive speed) or backward (negative speed) from the current pose
    private void PlaySwing(float speed)
    {
        if (animator == null) return;

        // the clip time keeps counting past 0 / 1 while it holds the end pose, so clamp it first
        float time = Mathf.Clamp01(animator.GetCurrentAnimatorStateInfo(0).normalizedTime);
        animator.Play(SwingStateHash, 0, time);
        animator.SetFloat(SpeedHash, speed);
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
