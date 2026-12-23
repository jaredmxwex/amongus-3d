using UnityEngine;
using UnityEngine.InputSystem;

/// Cámara que orbita al jugador con el mouse y no atraviesa paredes.
/// Esc suelta el mouse, clic lo vuelve a capturar.
public class ThirdPersonCamera : MonoBehaviour
{
    public Transform target;
    public float distance = 6f;
    public float height = 1.5f;
    public float sensitivity = 0.12f;
    public float minPitch = -10f;
    public float maxPitch = 70f;

    float yaw;
    float pitch = 30f;
    float ignoreMouseUntil;
    int ignoreMouseFrames;

    void Start()
    {
        yaw = transform.eulerAngles.y;
        LockCursor();
    }

    // Al capturar el mouse llega un salto falso: se ignora un instante.
    void LockCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        ignoreMouseUntil = Time.unscaledTime + 0.3f;
        ignoreMouseFrames = Time.frameCount + 10;
    }

    void LateUpdate()
    {
        if (target == null) return;

        Keyboard kb = Keyboard.current;
        Mouse mouse = Mouse.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame) Cursor.lockState = CursorLockMode.None;
        if (mouse != null)
        {
            if (mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked) LockCursor();
            if (Cursor.lockState == CursorLockMode.Locked && Time.unscaledTime > ignoreMouseUntil
                && Time.frameCount > ignoreMouseFrames)
            {
                Vector2 delta = mouse.delta.ReadValue() * sensitivity;
                yaw += delta.x;
                pitch = Mathf.Clamp(pitch - delta.y, minPitch, maxPitch);
            }
        }

        Vector3 pivot = target.position + Vector3.up * height;
        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0);
        Vector3 back = rotation * Vector3.back;

        // El jugador está en la capa Ignore Raycast, así que no se bloquea a sí mismo.
        float d = distance;
        if (Physics.SphereCast(pivot, 0.25f, back, out RaycastHit hit, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            d = Mathf.Max(hit.distance, 0.5f);
        }

        transform.SetPositionAndRotation(pivot + back * d, rotation);
    }
}
