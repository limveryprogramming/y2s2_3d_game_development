using System;
using UnityEngine;
using UnityEngine.InputSystem;

// CharacterController handles collision for us: Move() slides along walls instead of
// passing through them, and it walks up steps/slopes without a Rigidbody.
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private InputActionAsset inputActions;
    [SerializeField] private Transform cameraTarget;

    [Header("Movement")]
    [SerializeField, Min(0f)] private float baseSpeed = 5f;
    [SerializeField] private float maxSpeed = 15f;
    [SerializeField] private float gravity = -20f;
    [SerializeField] private float groundedStickForce = -2f;   // small push down so isGrounded stays true on slopes

    [Header("Look")]
    [SerializeField, Min(0f)] private float lookSensitivity = 0.1f;
    [SerializeField] private float minPitch = -85f;
    [SerializeField] private float maxPitch = 85f;

    private CharacterController controller;
    private InputAction moveAction;
    private InputAction lookAction;
    private float currentSpeed;
    private float verticalVelocity;     // Falling speed, only changed by gravity
    private float pitch;                // Current up/down camera angle

    // Read-only properties: other scripts can read these but not write them
    public float Speed => currentSpeed;
    public float BaseSpeed => baseSpeed;

    // Event: fired when speed changes, so UI / audio / particles can react
    public event Action<float> OnSpeedChanged;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();

        // Fail early with a clear message if Inspector references are missing
        if (inputActions == null || cameraTarget == null)
        {
            Debug.LogError($"{name}: InputActions or CameraTarget is not assigned in the Inspector!", this);
            enabled = false;
            return;
        }

        // Passing true makes Unity log a clear error if the map/action isn't found
        var map = inputActions.FindActionMap("Player", true);
        moveAction = map.FindAction("Move", true);
        lookAction = map.FindAction("Look", true);

        currentSpeed = baseSpeed;
    }

    private void OnEnable()
    {
        moveAction?.Enable();
        lookAction?.Enable();
        // The cursor (hidden in gameplay, shown in MainMenu) is handled by CursorManager
    }

    private void OnDisable()
    {
        moveAction?.Disable();
        lookAction?.Disable();
    }

    private void Update()
    {
        HandleLook();
        HandleMovement();
    }

    private void HandleLook()
    {
        // Look: rotate the body left/right (yaw), rotate the camera target up/down (pitch)
        Vector2 look = lookAction.ReadValue<Vector2>() * lookSensitivity;
        transform.Rotate(0f, look.x, 0f);

        // Clamp pitch so the camera can't flip over
        pitch = Mathf.Clamp(pitch - look.y, minPitch, maxPitch);
        cameraTarget.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    private void HandleMovement()
    {
        // Move: WASD relative to the direction the body is facing
        Vector2 move = moveAction.ReadValue<Vector2>();
        Vector3 dir = transform.right * move.x + transform.forward * move.y;
        if (dir.sqrMagnitude > 1f) dir.Normalize();   // diagonal is not faster than straight

        // Gravity: reset when standing on the ground, otherwise keep falling faster
        if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = groundedStickForce;
        else verticalVelocity += gravity * Time.deltaTime;

        Vector3 velocity = dir * currentSpeed + Vector3.up * verticalVelocity;
        controller.Move(velocity * Time.deltaTime);
    }

    // Moves the player instantly (spawn points, respawn).
    // CharacterController keeps its own copy of the position, so it must be turned off
    // while we move the transform, otherwise it snaps the player back.
    public void Teleport(Vector3 position, Quaternion rotation)
    {
        controller.enabled = false;
        transform.SetPositionAndRotation(position, rotation);
        controller.enabled = true;
        verticalVelocity = 0f;
    }

    // ---------- Controlled public interface ----------

    // Sets the speed, automatically clamped to 0 ~ maxSpeed. Used by speed boosts and slow traps.
    public void SetSpeed(float newSpeed)
    {
        float clamped = Mathf.Clamp(newSpeed, 0f, maxSpeed);
        if (Mathf.Approximately(clamped, currentSpeed)) return;

        currentSpeed = clamped;
        OnSpeedChanged?.Invoke(currentSpeed);
    }

    // Restores the default speed. Used when a buff ends or the game restarts.
    public void ResetSpeed() => SetSpeed(baseSpeed);

    // Sets the mouse sensitivity. Used by the settings menu slider.
    public void SetLookSensitivity(float value)
    {
        lookSensitivity = Mathf.Max(0f, value);
    }
}