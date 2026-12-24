
using UnityEngine;

public class EnemyHealth : MonoBehaviour
{
    [SerializeField] private int maxHealth = 100;
    [SerializeField, Range(0f, 1f)] private float pickupDropChance = 0.23f;

    private int currentHealth;
    private bool isDead;

    public bool IsDead => isDead;
    public event System.Action Hurt;
    public event System.Action Died;

    private void Awake()
    {
        currentHealth = maxHealth;
    }

    public void TakeDamage(int damage)
    {
        if (isDead)
            return;

        currentHealth -= damage;

        if (currentHealth <= 0)
        {
            isDead = true;
            Die();
        }
        else if (damage > 0)
        {
            Hurt?.Invoke();
        }
    }

    private void Die()
    {
        if (GameManager.Instance) GameManager.Instance.RecordKill();
        PickupItem.DropRandom(transform.position, pickupDropChance);
        Died?.Invoke();
        Destroy(gameObject);
    }
}
