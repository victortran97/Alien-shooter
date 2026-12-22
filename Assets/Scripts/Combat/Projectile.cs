using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public class Projectile : MonoBehaviour
{
    [SerializeField] private float speed = 15f;
    [SerializeField] private float lifetime = 3f;
    [SerializeField] private int damage = 25;

    private Rigidbody2D rb;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
    }

    /// <summary>Applies per-weapon stats. Called by the firing Weapon right after Instantiate.</summary>
    public void Initialize(int newDamage, float newSpeed)
    {
        damage = newDamage;
        speed = newSpeed;
    }

    private void Start()
    {
        if (rb == null)
            rb = GetComponent<Rigidbody2D>();

        rb.linearVelocity = transform.right * speed;
        Destroy(gameObject, lifetime);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other == null)
            return;

        EnemyHealth enemyHealth = other.GetComponentInParent<EnemyHealth>();
        if (enemyHealth != null)
        {
            enemyHealth.TakeDamage(damage);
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
