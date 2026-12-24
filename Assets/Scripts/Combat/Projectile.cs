using UnityEngine;
using System.Collections.Generic;

[RequireComponent(typeof(Rigidbody2D))]
public class Projectile : MonoBehaviour
{
    private static Sprite energyCoreSprite;

    [SerializeField] private float speed = 15f;
    [SerializeField] private float lifetime = 3f;
    [SerializeField] private int damage = 25;

    private Rigidbody2D rb;
    private int remainingPierces;
    private readonly HashSet<EnemyHealth> alreadyHit = new();

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        transform.localScale = Vector3.one;

        if (TryGetComponent(out CircleCollider2D hitCollider))
            hitCollider.radius = 0.16f;
        if (TryGetComponent(out SpriteRenderer oldBulletSprite))
            oldBulletSprite.enabled = false;

        CreateEnergyBoltVisual();
    }

    /// <summary>Applies per-weapon stats. Called by the firing Weapon right after Instantiate.</summary>
    public void Initialize(int newDamage, float newSpeed, int additionalPierces = 0)
    {
        damage = newDamage;
        speed = newSpeed;
        remainingPierces = Mathf.Max(0, additionalPierces);
    }

    private void Start()
    {
        if (rb == null)
            rb = GetComponent<Rigidbody2D>();

        rb.linearVelocity = transform.right * speed;
        Destroy(gameObject, lifetime);
    }

    private void CreateEnergyBoltVisual()
    {
        Sprite ball = GetEnergyBallSprite();
        CreateGlowSpriteRenderer("Energy Ball Halo", ball, new Vector3(0.52f, 0.52f, 1f),
            new Color(1f, 0.28f, 0.025f, 0.72f), 10);
        CreateGlowSpriteRenderer("Energy Ball", ball, new Vector3(0.31f, 0.31f, 1f),
            new Color(1f, 0.62f, 0.12f, 0.96f), 11);
        CreateGlowSpriteRenderer("Energy Ball Hot Core", ball, new Vector3(0.14f, 0.14f, 1f),
            new Color(1f, 0.98f, 0.72f, 1f), 12);
    }

    private void CreateGlowSpriteRenderer(string childName, Sprite sprite, Vector3 scale, Color color, int order)
    {
        var glowObject = new GameObject(childName);
        glowObject.transform.SetParent(transform, false);
        glowObject.transform.localScale = scale;

        var renderer = glowObject.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.color = color;
        renderer.sortingOrder = order;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    private static Sprite GetEnergyBallSprite()
    {
        if (energyCoreSprite)
            return energyCoreSprite;

        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "Energy Ball Glow",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        var pixels = new Color[size * size];
        Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
        float radius = size * 0.48f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float distance = Vector2.Distance(new Vector2(x, y), center) / radius;
            float alpha = Mathf.Pow(Mathf.Clamp01(1f - distance), 1.6f);
            pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
        }
        texture.SetPixels(pixels);
        texture.Apply(false, false);

        energyCoreSprite = Sprite.Create(
            texture,
            new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f),
            size
        );
        energyCoreSprite.name = "Runtime Energy Ball Glow";
        return energyCoreSprite;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other == null)
            return;

        EnemyHealth enemyHealth = other.GetComponentInParent<EnemyHealth>();
        if (enemyHealth != null)
        {
            if (!alreadyHit.Add(enemyHealth))
                return;
            enemyHealth.TakeDamage(damage);
            if (remainingPierces > 0)
            {
                remainingPierces--;
                return;
            }
            Destroy(gameObject);
            return;
        }

        // Never destroy the projectile on the player who fired it (it spawns close to the body).
        if (other.GetComponentInParent<PlayerHealth>() != null)
            return;

        // Destroy on solid obstacles such as walls; ignore non-solid trigger zones.
        if (!other.isTrigger)
            Destroy(gameObject);
    }
}
