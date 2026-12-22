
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

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerController : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private InputActionReference moveAction;

    [Header("Aiming")]
    [SerializeField] private InputActionReference aimAction;

    private Rigidbody2D rb;
    private SpriteRenderer spriteRenderer;
    private Camera mainCamera;

    private Vector2 moveInput;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        mainCamera = Camera.main;
    }

    private void OnEnable()
    {
        if (moveAction != null)
            moveAction.action.Enable();

        if (aimAction != null)
            aimAction.action.Enable();
    }

    private void OnDisable()
    {
        if (moveAction != null)
            moveAction.action.Disable();

        if (aimAction != null)
            aimAction.action.Disable();
    }

    private void Update()
    {
        // Read movement input
        moveInput = moveAction.action.ReadValue<Vector2>().normalized;

        // Read mouse position
        Vector2 mouseScreenPosition = aimAction.action.ReadValue<Vector2>();

        // Convert screen position to world position
        float cameraDistance = -mainCamera.transform.position.z;

        Vector3 mouseWorldPosition = mainCamera.ScreenToWorldPoint(
            new Vector3(
                mouseScreenPosition.x,
                mouseScreenPosition.y,
                cameraDistance
            )
        );

        // Flip Player based on mouse position
        spriteRenderer.flipX =
            mouseWorldPosition.x < transform.position.x;
    }

    private void FixedUpdate()
    {
        rb.linearVelocity = moveInput * moveSpeed;
    }
}
