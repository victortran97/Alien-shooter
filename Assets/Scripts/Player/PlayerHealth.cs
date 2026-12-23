using System.Collections;
using UnityEngine;

public class PlayerHealth : MonoBehaviour
{
    public static PlayerHealth Instance { get; private set; }

    [SerializeField, Tooltip("Base max health. Vitality buffs increase this limit.")]
    public int maxHealth = 100;
    [Min(0)] public int maxArmor = 50;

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
    private RuntimeAnimatorController deathController;
    private int baseMaxHealth;

    private void Awake()
    {
        Instance = this;
        baseMaxHealth = maxHealth;
        deathController = Resources.Load<RuntimeAnimatorController>("Player/PlayerDefeat");
    }

    public void ApplyMaxHealthBonus(int bonus)
    {
        maxHealth = baseMaxHealth + Mathf.Max(0, bonus);
        if (healthUI && currentHealth > 0) healthUI.UpdateHealth(currentHealth);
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
        armorUI.UpdateArmor(currentArmor);
    }

    public int RestoreHealth(int amount)
    {
        if (amount <= 0 || IsDead) return 0;
        int restored = Mathf.Min(amount, maxHealth - currentHealth);
        if (restored <= 0) return 0;
        currentHealth += restored;
        healthUI.UpdateHealth(currentHealth);
        return restored;
    }

    public int RestoreArmor(int amount)
    {
        if (amount <= 0 || IsDead) return 0;
        int restored = Mathf.Min(amount, maxArmor - currentArmor);
        if (restored <= 0) return 0;
        currentArmor += restored;
        armorUI.UpdateArmor(currentArmor);
        return restored;
    }

    public void TakeDamage(int damage)
    {
        if (isInvincible || currentHealth <= 0 || damage <= 0) return;
        if (TryGetComponent(out PlayerController controller) && controller.DashProtected) return;
        CameraFollow.Shake(0.14f, 0.2f);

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
        // Leave only the artwork in the scene. Disabling the root also stops
        // input, shooting, hit flashes and physics immediately.
        Transform visual = transform.Find("CharacterVisual");
        if (visual != null)
        {
            visual.SetParent(null, true);
            if (visual.TryGetComponent(out SpriteRenderer renderer))
                renderer.enabled = true;
        }
        gameObject.SetActive(false);
        GameManager.Instance.GameOver(visual, deathController);
    }

}
