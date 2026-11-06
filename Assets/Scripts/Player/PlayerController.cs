using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerController : MonoBehaviour
{
    public InputActionAsset inputActions;
    public float speed = 5f;

    private InputAction moveAction;
    private Vector2 moveInput;

    void Awake()
    {
        moveAction = inputActions.FindActionMap("Player").FindAction("PlayerMove");
    }

    void OnEnable() => moveAction.Enable();
    void OnDisable() => moveAction.Disable();

    void Update()
    {
        moveInput = moveAction.ReadValue<Vector2>().normalized;
        Vector3 move = new Vector3(moveInput.x, 0, moveInput.y);
        transform.Translate(move * speed * Time.deltaTime);
    }
}