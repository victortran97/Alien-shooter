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
        if (direction.sqrMagnitude > 0.001f)
            fireball.transform.up = direction.normalized;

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
        renderer.color = Color.white;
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
            name = "Pixel Boss Fireball",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };

        Color[] pixels = new Color[size * size];
        int[] left = { 7, 6, 5, 4, 3, 2, 2, 1, 1, 1, 2, 2, 3, 4, 6, 7 };
        int[] right = { 8, 9, 10, 11, 12, 13, 13, 14, 14, 14, 13, 13, 12, 11, 9, 8 };

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                if (x < left[y] || x > right[y])
                    continue;

                bool edge = x == left[y] || x == right[y] ||
                    (y > 0 && (x < left[y - 1] || x > right[y - 1])) ||
                    (y < size - 1 && (x < left[y + 1] || x > right[y + 1]));

                Color color;
                if (edge)
                    color = new Color(0.78f, 0.12f, 0.035f, 1f);
                else if (x >= 6 && x <= 9 && y >= 5 && y <= 10)
                    color = new Color(1f, 0.96f, 0.45f, 1f);
                else if (x >= 5 && x <= 10 && y >= 4 && y <= 11)
                    color = new Color(1f, 0.58f, 0.08f, 1f);
                else
                    color = new Color(1f, 0.27f, 0.035f, 1f);

                if ((x == 7 || x == 8) && (y == 7 || y == 8))
                    color = new Color(1f, 1f, 0.86f, 1f);

                pixels[y * size + x] = color;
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
        fireballSprite.name = "Pixel Boss Fireball";
        fireballSprite.hideFlags = HideFlags.HideAndDontSave;
        return fireballSprite;
    }
}
