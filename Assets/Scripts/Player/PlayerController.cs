using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private InputActionAsset inputActions;
    [SerializeField] private Transform cameraTarget;

    [Header("Movement")]
    [SerializeField, Min(0f)] private float baseSpeed = 5f;
    [SerializeField] private float maxSpeed = 15f;

    [Header("Look")]
    [SerializeField, Min(0f)] private float lookSensitivity = 0.1f;
    [SerializeField] private float minPitch = -85f;
    [SerializeField] private float maxPitch = 85f;

    private InputAction moveAction;
    private InputAction lookAction;
    private float currentSpeed;
    private float pitch;                // Current up/down camera angle

    // Read-only properties: other scripts can read these but not write them
    public float Speed => currentSpeed;
    public float BaseSpeed => baseSpeed;

    // Event: fired when speed changes, so UI / audio / particles can react
    public event Action<float> OnSpeedChanged;

    private void Awake()
    {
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

        // Lock and hide the cursor for first-person mouse look
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void OnDisable()
    {
        moveAction?.Disable();
        lookAction?.Disable();

        // Release the cursor so the mouse can be used on UI (pause / game over / menu)
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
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
        transform.position += dir * currentSpeed * Time.deltaTime;
    }

    // ---------- Controlled public interface ----------

    /// <summary>Sets the speed, automatically clamped to 0 ~ maxSpeed. Used by speed boosts and slow traps.</summary>
    public void SetSpeed(float newSpeed)
    {
        float clamped = Mathf.Clamp(newSpeed, 0f, maxSpeed);
        if (Mathf.Approximately(clamped, currentSpeed)) return;

        currentSpeed = clamped;
        OnSpeedChanged?.Invoke(currentSpeed);
    }

    /// <summary>Restores the default speed. Used when a buff ends or the game restarts.</summary>
    public void ResetSpeed() => SetSpeed(baseSpeed);

    /// <summary>Sets the mouse sensitivity. Used by the settings menu slider.</summary>
    public void SetLookSensitivity(float value)
    {
        lookSensitivity = Mathf.Max(0f, value);
    }
}