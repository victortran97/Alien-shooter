using UnityEngine;

[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class BossFireball : MonoBehaviour
{
    private static Sprite fireballSprite;
    private Rigidbody2D body;
    private float damage;
    private float expiresAt;
    private PlayerHealth target;

    public static void Launch(
        Vector2 position,
        Vector2 direction,
        float speed,
        int damage,
        float lifetime,
        Collider2D[] ownerColliders)
    {
        GameObject fireball = new GameObject("Boss Fireball");
        fireball.transform.position = position;

        Rigidbody2D rb = fireball.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.mass = 0.05f;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.linearVelocity = direction.normalized * speed;

        CircleCollider2D hitbox = fireball.AddComponent<CircleCollider2D>();
        hitbox.isTrigger = true;
        hitbox.radius = 0.28f;

        SpriteRenderer renderer = fireball.AddComponent<SpriteRenderer>();
        renderer.sprite = GetFireballSprite();
        renderer.color = new Color(1f, 0.48f, 0.12f, 1f);
        renderer.sortingOrder = 20;

        BossFireball projectile = fireball.AddComponent<BossFireball>();
        projectile.Initialize(damage, lifetime);

        if (ownerColliders == null)
            return;

        for (int i = 0; i < ownerColliders.Length; i++)
        {
            if (ownerColliders[i] != null)
                Physics2D.IgnoreCollision(hitbox, ownerColliders[i]);
        }
    }

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
    }

    private void Initialize(float hitDamage, float lifetime)
    {
        damage = hitDamage;
        expiresAt = Time.time + lifetime;
    }

    private void Update()
    {
        if (Time.time >= expiresAt)
            Destroy(gameObject);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        PlayerHealth hitPlayer = other.GetComponentInParent<PlayerHealth>();
        if (hitPlayer != null)
        {
            hitPlayer.TakeDamage(Mathf.RoundToInt(damage));
            Destroy(gameObject);
            return;
        }

        if (other.GetComponentInParent<EnemyHealth>() != null)
            return;

        if (!other.isTrigger)
            Destroy(gameObject);
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.collider.GetComponentInParent<EnemyHealth>() == null)
            Destroy(gameObject);
    }

    private static Sprite GetFireballSprite()
    {
        if (fireballSprite != null)
            return fireballSprite;

        const int size = 16;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "Runtime Boss Fireball",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };

        Color[] pixels = new Color[size * size];
        Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float distance = Vector2.Distance(new Vector2(x, y), center);
                float alpha = Mathf.Clamp01((7.5f - distance) * 2f);
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        texture.SetPixels(pixels);
        texture.Apply(false, true);
        fireballSprite = Sprite.Create(
            texture,
            new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f),
            16f
        );
        fireballSprite.name = "Runtime Boss Fireball";
        fireballSprite.hideFlags = HideFlags.HideAndDontSave;
        return fireballSprite;
    }
}
