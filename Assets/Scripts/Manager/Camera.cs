using UnityEngine;
using UnityEngine.InputSystem;

public class CameraFollow : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField, Min(0.01f)] private float followTime = 0.1f;
    [SerializeField, Min(0)] private float lookAhead = 1.25f;
    [SerializeField, Range(0, 2)] private float shakeStrength = 1f;

    private Camera view;
    private Vector3 center, velocity, shakeOffset;
    private float amplitude, shakeStart, duration;

    private void OnEnable()
    {
        view = GetComponent<Camera>();
        center = transform.position;
        velocity = Vector3.zero;
    }

    private void OnDisable()
    {
        transform.position -= shakeOffset;
        shakeOffset = Vector3.zero;
        amplitude = 0f;
    }

    // Keep the cosmetic camera displacement out of weapon and dash direction.
    public static Vector3 AimPoint(Camera camera, Vector3 screenPoint)
    {
        Vector3 point = camera.ScreenToWorldPoint(screenPoint);
        return camera.TryGetComponent(out CameraFollow follow) ? point - follow.shakeOffset : point;
    }

    private float Envelope => amplitude * Mathf.Clamp01(1f - (Time.time - shakeStart) / Mathf.Max(duration, 0.001f));

    public static void Shake(float strength, float seconds)
    {
        // A burst of automatic fire can't stack indefinitely or cancel a bigger hit.
        Camera camera = Camera.main;
        if (!camera || !camera.TryGetComponent(out CameraFollow active) ||
            !active.isActiveAndEnabled || strength < active.Envelope) return;
        active.amplitude = strength;
        active.duration = seconds;
        active.shakeStart = Time.time;
    }

    private void LateUpdate()
    {
        if (!target || Time.timeScale == 0f) return;
        Vector3 desired = target.position;
        desired.z = center.z;
        if (Pointer.current != null && Application.isFocused)
        {
            Rect rect = view.pixelRect;
            Vector2 offset = Pointer.current.position.ReadValue() - rect.center;
            float radius = Mathf.Max(1f, Mathf.Min(rect.width, rect.height) * 0.5f);
            desired += (Vector3)Vector2.ClampMagnitude(offset / radius, 1f) * lookAhead;
        }
        center = Vector3.SmoothDamp(center, desired, ref velocity, followTime);
        float phase = Time.time * 95f;
        shakeOffset = new Vector3(Mathf.Sin(phase), Mathf.Cos(phase * 1.31f), 0f)
            * (Envelope * shakeStrength);
        transform.position = center + shakeOffset;
    }
}
