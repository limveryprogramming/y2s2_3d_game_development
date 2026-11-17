using System;
using UnityEngine;
using UnityEngine.InputSystem;

// summary
// The kitchen door. The player looks at it and presses Interact (left click) to open / close it.
// Animatronics (like Bearly) can force it open with Open() and check it with IsClosed.
// The door's position in the scene is the CLOSED position.
// When open, it slides sideways (along its own right direction) by Open Distance.
public class KitchenDoor : MonoBehaviour
{
    [Header("Input")]
    [SerializeField] private InputActionAsset inputActions;     // the same asset the Player uses
    [SerializeField] private float interactDistance = 3f;       // how close the player must be to use the door

    [Header("Door")]
    [SerializeField] private bool startOpen = false;     // closed at the start, Bearly opens it when it attacks
    [SerializeField] private float openDistance = 2.1f;         // how far it slides when open
    [SerializeField] private float slideSpeed = 8f;             // meters per second

    [Tooltip("Print open / close to the Console.")]
    [SerializeField] private bool showDebugLog = true;

    public bool IsClosed { get; private set; }

    // Other scripts (sound, UI) can listen to this. true = closed, false = opened
    public event Action<bool> StateChanged;

    private InputAction interactAction;
    private Camera playerCamera;
    private Vector3 closedPosition;
    private Vector3 openPosition;

    private void Awake()
    {
        closedPosition = transform.position;
        openPosition = closedPosition + transform.right * openDistance;

        if (inputActions != null) interactAction = inputActions.FindAction("Player/Interact", true);
        else Debug.LogError(name + ": Input Actions is not assigned, the player cannot use the door.", this);

        IsClosed = !startOpen;
        transform.position = IsClosed ? closedPosition : openPosition;
    }

    private void Start()
    {
        playerCamera = Camera.main;
    }

    private void OnEnable()
    {
        interactAction?.Enable();
    }

    private void Update()
    {
        // slide toward the current state
        Vector3 target = IsClosed ? closedPosition : openPosition;
        transform.position = Vector3.MoveTowards(transform.position, target, slideSpeed * Time.deltaTime);

        if (interactAction != null && interactAction.WasPressedThisFrame() && IsPlayerLookingAtDoor())
        {
            if (IsClosed) Open();
            else Close();
        }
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
        if (showDebugLog) Debug.Log("[" + name + "] " + (closed ? "closed" : "opened"));
        StateChanged?.Invoke(closed);
    }

    // true if the center of the screen is pointing at this door (or its handle) and it is close enough
    private bool IsPlayerLookingAtDoor()
    {
        if (playerCamera == null) playerCamera = Camera.main;
        if (playerCamera == null) return false;

        Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
        if (!Physics.Raycast(ray, out RaycastHit hit, interactDistance, ~0, QueryTriggerInteraction.Ignore)) return false;
        return hit.transform.IsChildOf(transform);
    }
}
