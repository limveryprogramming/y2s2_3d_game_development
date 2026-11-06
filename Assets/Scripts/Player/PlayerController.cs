using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerController : MonoBehaviour
{
    public InputActionAsset inputActions;
    public Transform cameraTarget;      
    public float speed = 5f;
    public float lookSensitivity = 0.1f;

    private InputAction moveAction;
    private InputAction lookAction;
    private float pitch;                // Current up/down camera angle

    void Awake()
    {
        // Passing true makes Unity log a clear error if the map/action isn't found
        var map = inputActions.FindActionMap("Player", true);
        moveAction = map.FindAction("Move", true);
        lookAction = map.FindAction("Look", true);
    }

    void OnEnable()
    {
        moveAction.Enable();
        lookAction.Enable();

        // Lock and hide the cursor for first-person mouse look
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void OnDisable()
    {
        moveAction.Disable();
        lookAction.Disable();
    }

    void Update()
    {
        // Look: rotate the body left/right (yaw), rotate the camera target up/down (pitch)
        Vector2 look = lookAction.ReadValue<Vector2>() * lookSensitivity;
        transform.Rotate(0f, look.x, 0f);

        // Clamp pitch so the camera can't flip over
        pitch = Mathf.Clamp(pitch - look.y, -85f, 85f);
        cameraTarget.localRotation = Quaternion.Euler(pitch, 0f, 0f);

        // Move: WASD relative to the direction the body is facing
        Vector2 move = moveAction.ReadValue<Vector2>();
        Vector3 dir = transform.right * move.x + transform.forward * move.y;
        transform.position += dir * speed * Time.deltaTime;
    }
}