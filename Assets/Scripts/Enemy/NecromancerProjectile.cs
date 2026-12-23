using UnityEngine;

[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D), typeof(SpriteRenderer))]
public sealed class NecromancerProjectile : MonoBehaviour
{
    [SerializeField] Sprite[] flightFrames;
    [SerializeField, Min(0.02f)] float frameDuration = 0.09f;
    [SerializeField, Min(0.1f)] float lifetime = 5f;

    Rigidbody2D body;
    SpriteRenderer spriteRenderer;
    int damage;
    float nextFrameTime;
    int frameIndex;

    void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (flightFrames != null && flightFrames.Length > 0)
            spriteRenderer.sprite = flightFrames[0];
    }

    public void Initialize(Vector2 direction, int hitDamage, float speed)
    {
        damage = Mathf.Max(0, hitDamage);
        body.linearVelocity = direction.normalized * speed;
        if (direction.sqrMagnitude > 0.001f)
            body.rotation = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        Destroy(gameObject, lifetime);
    }

    void Update()
    {
        if (flightFrames == null || flightFrames.Length < 2 || Time.time < nextFrameTime)
            return;

        frameIndex = (frameIndex + 1) % flightFrames.Length;
        spriteRenderer.sprite = flightFrames[frameIndex];
        nextFrameTime = Time.time + frameDuration;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (other == null)
            return;

        PlayerHealth player = other.GetComponentInParent<PlayerHealth>();
        if (player != null)
        {
            player.TakeDamage(damage);
            Destroy(gameObject);
            return;
        }

        // Enemy shots pass through all enemy colliders, including their owner.
        if (other.GetComponentInParent<EnemyHealth>() != null || other.isTrigger)
            return;

        Destroy(gameObject);
    }
}
