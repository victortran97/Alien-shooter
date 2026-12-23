using UnityEngine;
using UnityEngine.InputSystem;

public class WeaponHolder : MonoBehaviour
{
    [Header("Aiming")]
    [Tooltip("Optional gamepad fallback. Mouse/pen/touch aiming reads the pointer's screen position directly.")]
    [SerializeField] private InputActionReference aimAction;
    [SerializeField] private float gamepadDeadzone = 0.2f;

    private Camera mainCamera;

    private void Awake()
    {
        mainCamera = Camera.main;
    }

    private void Update()
    {
        if (Time.timeScale == 0f) return;
        if (mainCamera == null)
        {
            mainCamera = Camera.main;
            if (mainCamera == null)
                return;
        }

        Vector2 direction;
        Pointer pointer = Pointer.current;

        if (pointer != null)
        {
            // 'Look' in the input asset is bound to <Pointer>/delta (mouse movement since last
            // frame), not the cursor position, so read the pointer position directly instead.
            Vector2 pointerScreenPosition = pointer.position.ReadValue();
            float cameraDistance = -mainCamera.transform.position.z;

            Vector3 pointerWorldPosition = CameraFollow.AimPoint(mainCamera,
                new Vector3(
                    pointerScreenPosition.x,
                    pointerScreenPosition.y,
                    cameraDistance
                )
            );

            direction = (Vector2)pointerWorldPosition - (Vector2)transform.position;
        }
        else
        {
            // No pointing device (for example a gamepad-only setup): treat the Look stick
            // as an aim direction and keep the last rotation while it is idle.
            Vector2 stick = aimAction != null && aimAction.action != null
                ? aimAction.action.ReadValue<Vector2>()
                : Vector2.zero;

            if (stick.sqrMagnitude <= gamepadDeadzone * gamepadDeadzone)
                return;

            direction = stick;
        }

        if (direction.sqrMagnitude < 0.0001f)
            return;

        Vector2 aimDirection = direction.normalized;
        float angle = Mathf.Atan2(aimDirection.y, aimDirection.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);

        // Flip the pivot vertically when aiming left so the gun stays upright.
        Vector3 scale = transform.localScale;
        float absY = Mathf.Abs(scale.y);
        scale.y = aimDirection.x < 0f ? -absY : absY;
        transform.localScale = scale;
    }
}
