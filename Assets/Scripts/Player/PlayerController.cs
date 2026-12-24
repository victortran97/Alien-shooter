
//using UnityEngine;
//using UnityEngine.InputSystem;

//[RequireComponent(typeof(Rigidbody2D))]
//public class PlayerController : MonoBehaviour
//{
//    [Header("Movement")]
//    [SerializeField] private float moveSpeed = 5f;
//    [SerializeField] private InputActionReference moveAction;

//    [Header("Aiming")]
//    [SerializeField] private InputActionReference aimAction;

//    private Rigidbody2D rb;
//    private Camera mainCamera;

//    private Vector2 moveInput;
//    private float aimAngle;

//    private void Awake()
//    {
//        rb = GetComponent<Rigidbody2D>();
//        mainCamera = Camera.main;
//    }

//    private void OnEnable()
//    {
//        if (moveAction != null)
//            moveAction.action.Enable();

//        if (aimAction != null)
//            aimAction.action.Enable();
//    }

//    private void OnDisable()
//    {
//        if (moveAction != null)
//            moveAction.action.Disable();

//        if (aimAction != null)
//            aimAction.action.Disable();
//    }

//    private void Update()
//    {
//        // Read movement input
//        moveInput = moveAction.action.ReadValue<Vector2>().normalized;

//        // Read mouse position
//        Vector2 mouseScreenPosition = aimAction.action.ReadValue<Vector2>();

//        // Convert screen position to world position
//        float cameraDistance = -mainCamera.transform.position.z;

//        Vector3 mouseWorldPosition = mainCamera.ScreenToWorldPoint(
//            new Vector3(
//                mouseScreenPosition.x,
//                mouseScreenPosition.y,
//                cameraDistance
//            )
//        );

//        // Calculate aim direction
//        Vector2 aimDirection = (Vector2)(mouseWorldPosition - transform.position);

//        // Calculate rotation angle
//        if (aimDirection.sqrMagnitude > 0.001f)
//        {
//            aimAngle = Mathf.Atan2(
//                aimDirection.y,
//                aimDirection.x
//            ) * Mathf.Rad2Deg;
//        }
//    }

//    private void FixedUpdate()
//    {
//        // Apply movement
//        rb.linearVelocity = moveInput * moveSpeed;

//        // Apply rotation
//        rb.MoveRotation(aimAngle);
//    }
//}

using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerController : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private InputActionReference moveAction;

    [Header("Aiming")]
    [SerializeField] private InputActionReference aimAction;

    [Header("Tactical Dash")]
    [SerializeField, Min(0.1f)] private float dashDistance = 3f;
    [SerializeField, Min(0.02f)] private float dashDuration = 0.18f;
    [SerializeField, Min(0.1f)] private float dashCooldown = 2.5f;
    [SerializeField, Min(0)] private float dashProtection = 0.15f;

    private Collider2D body;
    private readonly System.Collections.Generic.List<Collider2D> nearby = new();
    private readonly System.Collections.Generic.List<Collider2D> ignored = new();
    private Vector2 queuedDirection, dashDirection;
    private float readyAt, protectedUntil, remaining;
    private float queuedUntil = -1f;
    private readonly SpriteRenderer[] trail = new SpriteRenderer[4];
    private readonly float[] trailTimes = new float[4];
    private int nextImage;
    private float nextImageTime;
    public bool DashProtected => isActiveAndEnabled && Time.time < protectedUntil;

    private Rigidbody2D rb;
    private SpriteRenderer spriteRenderer;
    private Camera mainCamera;

    private Vector2 moveInput;
    private Texture2D crosshairTexture;
    private bool crosshairActive;
    private bool cursorForUI;
    private float baseMoveSpeed, baseDashCooldown;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        body = GetComponent<Collider2D>();
        baseMoveSpeed = moveSpeed;
        baseDashCooldown = dashCooldown;

        Transform visual = transform.Find("CharacterVisual");
        spriteRenderer = visual != null
            ? visual.GetComponent<SpriteRenderer>()
            : GetComponent<SpriteRenderer>();

        mainCamera = Camera.main;
        CreateCrosshairTexture();
    }

    public void ApplyCampaignBonuses(int movementStacks, int dashStacks)
    {
        moveSpeed = baseMoveSpeed * Mathf.Pow(1.1f, Mathf.Max(0, movementStacks));
        dashCooldown = baseDashCooldown * Mathf.Pow(0.85f, Mathf.Max(0, dashStacks));
    }

    private void OnEnable()
    {
        Cursor.visible = false;
        crosshairActive = true;

        if (moveAction != null)
            moveAction.action.Enable();

        if (aimAction != null)
            aimAction.action.Enable();
    }

    private void OnDisable()
    {
        RestoreContacts();
        foreach (var image in trail)
            if (image) image.enabled = false;
        remaining = protectedUntil = 0f;
        queuedUntil = -1f;
        if (rb) rb.linearVelocity = Vector2.zero;

        if (moveAction != null)
            moveAction.action.Disable();

        if (aimAction != null)
            aimAction.action.Disable();

        if (crosshairActive)
        {
            Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
            Cursor.visible = true;
            crosshairActive = false;
        }

    }

    private void Update()
    {
        if (SceneManager.GetActiveScene().name == "MainMenu")
        {
            moveInput = Vector2.zero;
            queuedUntil = -1f;
            if (rb) rb.linearVelocity = Vector2.zero;
            UpdateCrosshair();
            return;
        }

        UpdateCrosshair();

        if (Time.timeScale == 0f)
        {
            queuedUntil = -1f;
            return;
        }
        // Read movement input
        moveInput = moveAction.action.ReadValue<Vector2>().normalized;

        // The 'Look' action reports mouse movement, so read the pointer position directly
        Vector2 aim = Vector2.zero;
        if (Pointer.current != null && mainCamera)
        {
            Vector3 screen = Pointer.current.position.ReadValue();
            screen.z = transform.position.z - mainCamera.transform.position.z;
            aim = CameraFollow.AimPoint(mainCamera, screen) - transform.position;
            if (spriteRenderer) spriteRenderer.flipX = aim.x < 0f;
        }

        if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            queuedDirection = moveInput != Vector2.zero ? moveInput : aim.normalized;
            queuedUntil = Time.time + 0.1f;
        }
    }

    private void FixedUpdate()
    {
        if (remaining <= 0f)
        {
            RestoreContacts();
            if (Time.time < readyAt || Time.time > queuedUntil || queuedDirection == Vector2.zero)
            {
                rb.linearVelocity = moveInput * moveSpeed;
                return;
            }

            dashDirection = queuedDirection;
            queuedUntil = -1f;
            remaining = dashDuration;
            nextImageTime = Time.time;
            readyAt = Time.time + dashCooldown;
            protectedUntil = Time.time + Mathf.Min(dashDuration, dashProtection);
            CameraFollow.Shake(0.035f, 0.1f);

            // Enemies and walls share a layer. Only bypass nearby enemy pairs.
            Physics2D.OverlapCircle(rb.position, dashDistance + 2f, ContactFilter2D.noFilter, nearby);
            foreach (var other in nearby)
            {
                if (!other.isTrigger && other.GetComponentInParent<EnemyAI>() &&
                    !Physics2D.GetIgnoreCollision(body, other))
                {
                    Physics2D.IgnoreCollision(body, other);
                    ignored.Add(other);
                }
            }
        }

        // Scale the last physics step so changing the timestep preserves range.
        float step = Mathf.Min(remaining, Time.fixedDeltaTime);
        rb.linearVelocity = dashDirection * (dashDistance / dashDuration * step / Time.fixedDeltaTime);
        remaining -= step;
        if (remaining < 0.000001f) remaining = 0f;
    }

    private void LateUpdate()
    {
        if (!spriteRenderer || Time.timeScale == 0f) return;
        if (remaining > 0f && Time.time >= nextImageTime)
        {
            var image = trail[nextImage];
            if (!image)
            {
                image = new GameObject("Dash afterimage").AddComponent<SpriteRenderer>();
                trail[nextImage] = image;
                image.sharedMaterial = spriteRenderer.sharedMaterial;
                image.sortingLayerID = spriteRenderer.sortingLayerID;
                image.sortingOrder = spriteRenderer.sortingOrder - 1;
            }
            Transform source = spriteRenderer.transform;
            image.transform.SetPositionAndRotation(source.position, source.rotation);
            image.transform.localScale = source.lossyScale;
            image.sprite = spriteRenderer.sprite;
            image.flipX = spriteRenderer.flipX;
            image.enabled = true;
            trailTimes[nextImage] = Time.time;
            nextImage = (nextImage + 1) % trail.Length;
            nextImageTime = Time.time + dashDuration / trail.Length;
        }
        for (int i = 0; i < trail.Length; i++)
        {
            if (!trail[i] || !trail[i].enabled) continue;
            float fade = 1f - (Time.time - trailTimes[i]) / 0.16f;
            if (fade <= 0f) trail[i].enabled = false;
            else trail[i].color = new Color(0.35f, 0.9f, 1f, 0.45f * fade);
        }
    }

    private void OnDestroy()
    {
        foreach (var image in trail)
            if (image) Destroy(image.gameObject);

        if (crosshairTexture != null)
            Destroy(crosshairTexture);
    }

    private void CreateCrosshairTexture()
    {
        if (crosshairTexture != null)
            return;

        const int size = 33;
        const int center = size / 2;
        crosshairTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "Runtime Crosshair",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };

        Color clear = new Color(0f, 0f, 0f, 0f);
        Color outline = new Color(0.02f, 0.06f, 0.09f, 0.95f);
        Color cyan = new Color(0.2f, 1f, 0.95f, 1f);

        Color[] pixels = new Color[size * size];
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = clear;

        // Circular ring, cyan with a dark outline for contrast over bright and dark scenes.
        const float ringRadius = 10.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float distance = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                if (Mathf.Abs(distance - ringRadius) <= 1.75f)
                    SetCrosshairPixel(pixels, size, x, y, outline);
            }
        }

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float distance = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                if (Mathf.Abs(distance - ringRadius) <= 0.85f)
                    SetCrosshairPixel(pixels, size, x, y, cyan);
            }
        }

        // Four small cardinal ticks and a clearly visible center point.
        for (int step = 13; step <= 15; step++)
        {
            for (int offset = -1; offset <= 1; offset++)
            {
                SetCrosshairPixel(pixels, size, center + offset, center - step, outline);
                SetCrosshairPixel(pixels, size, center + offset, center + step, outline);
                SetCrosshairPixel(pixels, size, center - step, center + offset, outline);
                SetCrosshairPixel(pixels, size, center + step, center + offset, outline);
            }

            SetCrosshairPixel(pixels, size, center, center - step, cyan);
            SetCrosshairPixel(pixels, size, center, center + step, cyan);
            SetCrosshairPixel(pixels, size, center - step, center, cyan);
            SetCrosshairPixel(pixels, size, center + step, center, cyan);
        }

        for (int y = -1; y <= 1; y++)
        {
            for (int x = -1; x <= 1; x++)
                SetCrosshairPixel(pixels, size, center + x, center + y, outline);
        }
        SetCrosshairPixel(pixels, size, center, center, cyan);

        crosshairTexture.SetPixels(pixels);
        crosshairTexture.Apply(false, false);
    }

    private void UpdateCrosshair()
    {
        if (!crosshairActive)
            return;

        if (SceneManager.GetActiveScene().name == "MainMenu")
        {
            cursorForUI = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
            Cursor.visible = true;
            return;
        }

        if (cursorForUI)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            return;
        }

        // Keep the OS cursor hidden even if focus/click changes its visibility.
        if (Cursor.visible)
            Cursor.visible = false;
    }

    public void SetCursorForUI(bool visible)
    {
        cursorForUI = visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = visible;
    }

    private static void SetCrosshairPixel(Color[] pixels, int size, int x, int y, Color color)
    {
        // Cursor texture coordinates start at the bottom-left; the crosshair is symmetric.
        if (x >= 0 && x < size && y >= 0 && y < size)
            pixels[y * size + x] = color;
    }

    private void RestoreContacts()
    {
        foreach (var other in ignored)
            if (body && other) Physics2D.IgnoreCollision(body, other, false);
        ignored.Clear();
    }

    private void OnGUI()
    {
        if (SceneManager.GetActiveScene().name == "MainMenu")
            return;

        if (crosshairActive && Time.timeScale > 0f && crosshairTexture != null && Pointer.current != null)
        {
            // Input System pointer positions use a bottom-left origin; IMGUI uses top-left.
            Vector2 pointerPosition = Pointer.current.position.ReadValue();
            const float size = 33f;
            GUI.DrawTexture(
                new Rect(pointerPosition.x - size * 0.5f, Screen.height - pointerPosition.y - size * 0.5f, size, size),
                crosshairTexture,
                ScaleMode.StretchToFill,
                true
            );
        }

        if (!mainCamera || Time.timeScale == 0f || Time.time >= readyAt) return;
        Vector3 p = mainCamera.WorldToScreenPoint(transform.position + Vector3.down * 0.8f);
        float fill = Mathf.Clamp01(1f - (readyAt - Time.time) / dashCooldown);
        Color previous = GUI.color;
        GUI.color = Color.black;
        GUI.DrawTexture(new Rect(p.x - 21, Screen.height - p.y, 42, 5), Texture2D.whiteTexture);
        GUI.color = Color.cyan;
        GUI.DrawTexture(new Rect(p.x - 20, Screen.height - p.y + 1, 40 * fill, 3), Texture2D.whiteTexture);
        GUI.color = previous;
    }
}
