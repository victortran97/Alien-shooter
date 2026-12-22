using System.Collections;
using UnityEngine;

public class PlayerHealth : MonoBehaviour
{
    public static PlayerHealth Instance { get; private set; }

    [SerializeField] public int maxHealth = 100;
    public int maxArmor = 0;

    public int currentHealth;
    public int CurrentHealth => currentHealth;

    public bool IsDead => currentHealth <= 0;

    public int currentArmor;
    public int CurrentArmor => currentArmor;

    public HealthUI healthUI;
    public ArmorUI armorUI;

    [SerializeField] private float invincibilityDuration = 1f;

    private bool isInvincible;
    [SerializeField] private DamageFlash damageFlash;

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Start()
    {
        currentHealth = maxHealth;
        healthUI.UpdateHealth(currentHealth);
    }

    public void TakeDamage(int damage)
    {
        if (isInvincible || currentHealth <= 0) return;

        if (currentArmor > 0)
        {
            int armorDamage = Mathf.Min(currentArmor, damage);
            currentArmor -= armorDamage;
            damage -= armorDamage;
        }

        currentHealth -= damage;
        currentHealth = Mathf.Max(0, currentHealth);

        healthUI.UpdateHealth(currentHealth);
        armorUI.UpdateArmor(currentArmor);

        Debug.Log("Player HP: " + currentHealth);
        Debug.Log("Player Armor: " + currentArmor);

        if (currentHealth <= 0)
        {
            Die();
            return;
        }

        StartCoroutine(InvincibilityCoroutine());
        StartCoroutine(damageFlash.Flash(invincibilityDuration));

    }

    private IEnumerator InvincibilityCoroutine()
    {
        isInvincible = true;

        yield return new WaitForSeconds(invincibilityDuration);

        isInvincible = false;
    }

    private void Die()
    {
        GameManager.Instance.GameOver();
        gameObject.SetActive(false);
    }

}
