using UnityEngine;
using UnityEngine.InputSystem;

/// Movimiento en tercera persona: WASD para caminar, Shift para correr.
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    public float walkSpeed = 4f;
    public float runSpeed = 6.5f;
    public float turnSpeed = 12f;
    public float gravity = -20f;

    CharacterController controller;
    Transform cam;
    float verticalSpeed;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
    }

    void Start()
    {
        if (Camera.main != null) cam = Camera.main.transform;
    }

    void Update()
    {
        Vector2 input = Vector2.zero;
        bool running = false;
        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.wKey.isPressed) input.y += 1;
            if (kb.sKey.isPressed) input.y -= 1;
            if (kb.dKey.isPressed) input.x += 1;
            if (kb.aKey.isPressed) input.x -= 1;
            running = kb.leftShiftKey.isPressed;
        }

        // La dirección depende de hacia dónde mira la cámara.
        float yaw = cam != null ? cam.eulerAngles.y : 0f;
        Vector3 move = Quaternion.Euler(0, yaw, 0) * new Vector3(input.x, 0, input.y);
        move = Vector3.ClampMagnitude(move, 1f);

        if (move.sqrMagnitude > 0.01f)
        {
            transform.rotation = Quaternion.Slerp(
                transform.rotation, Quaternion.LookRotation(move), turnSpeed * Time.deltaTime);
        }

        if (controller.isGrounded && verticalSpeed < 0) verticalSpeed = -2f;
        verticalSpeed += gravity * Time.deltaTime;

        Vector3 velocity = move * (running ? runSpeed : walkSpeed);
        velocity.y = verticalSpeed;
        controller.Move(velocity * Time.deltaTime);
    }
}
