using System;
using UnityEngine;

public class EnemyHealth : MonoBehaviour
{
    [SerializeField] private int maxHealth = 100;
    [SerializeField] private float deathDelay = 0f;

    private int currentHealth;
    private bool isDead;

    public bool IsDead => isDead;

    /// <summary>Raised when damage is taken but the enemy survives.</summary>
    public event Action Damaged;

    /// <summary>Raised once when health reaches zero, just before the enemy is removed.</summary>
    public event Action Died;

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
            Died?.Invoke();
            Die();
        }
        else
        {
            Damaged?.Invoke();
        }
    }

    private void Die()
    {
        // deathDelay lets the death animation play before the enemy disappears.
        // It defaults to 0, which keeps the original immediate-destroy behaviour.
        if (deathDelay > 0f)
            Destroy(gameObject, deathDelay);
        else
            Destroy(gameObject);
    }
}
