using UnityEngine;

// Kept on the player root so the detached death animation owns the sprite on defeat.
[RequireComponent(typeof(Rigidbody2D))]
public sealed class MarineVisual : MonoBehaviour
{
    [SerializeField] SpriteRenderer body;
    [SerializeField] Transform aim;
    [Tooltip("Front, side, back. Each row has two idle frames followed by six walking frames.")]
    [SerializeField] Sprite[] frames;

    Rigidbody2D motor;
    float phase;
    bool walking;

    void Awake() => motor = GetComponent<Rigidbody2D>();

    void LateUpdate()
    {
        Vector2 direction = aim.right;
        bool side = Mathf.Abs(direction.x) >= Mathf.Abs(direction.y);
        int row = side ? 1 : direction.y > 0 ? 2 : 0;
        body.flipX = direction.x < 0;
        // When aiming north, the stock and hands should pass behind the helmet.
        body.sortingOrder = direction.y > 0.55f ? 5 : 0;

        var velocity = motor.linearVelocity;
        bool moving = velocity.sqrMagnitude > 0.01f;
        if (moving != walking)
        {
            walking = moving;
            phase = 0;
        }
        int count = walking ? 6 : 2;
        float rate = walking ? Mathf.Clamp(velocity.magnitude * 2.4f, 5f, 18f) : 2f;
        phase = (phase + Time.deltaTime * rate) % count;
        int frame = (int)phase;
        if (walking && Vector2.Dot(velocity, direction) < 0) frame = count - 1 - frame;
        body.sprite = frames[row * 8 + (walking ? 2 : 0) + frame];
    }
}
