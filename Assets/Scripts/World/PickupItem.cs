using UnityEngine;

[RequireComponent(typeof(Collider2D), typeof(SpriteRenderer))]
public sealed class PickupItem : MonoBehaviour
{
    public enum PickupType { Health, Armor, Ammo }

    [SerializeField] private PickupType type;
    [SerializeField, Min(1)] private int amount = 20;
    [SerializeField, Min(1)] private int reserveAmmoAmount = 60;
    [SerializeField, Min(0f)] private float bobHeight = 0.09f;
    [SerializeField, Min(0f)] private float bobSpeed = 2.4f;
    [SerializeField] private Color glowColor = Color.white;

    private SpriteRenderer sprite;
    private Vector3 startPosition;
    private Color baseColor;
    private bool collected;

    private static GameObject healthPrefab, armorPrefab, ammoPrefab;

    private void Awake()
    {
        sprite = GetComponent<SpriteRenderer>();
        startPosition = transform.position;
        baseColor = sprite.color;
        if (!GetComponent<Collider2D>().isTrigger)
            Debug.LogWarning($"{name}: pickup collider should be a trigger.", this);
    }

    private void Update()
    {
        float phase = startPosition.x * 17.13f + startPosition.y * 3.71f;
        float wave = (Mathf.Sin(Time.time * bobSpeed + phase) + 1f) * 0.5f;
        transform.position = startPosition + Vector3.up * (wave * bobHeight);
        sprite.color = Color.Lerp(baseColor, glowColor, wave * 0.32f);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        var player = other.GetComponentInParent<PlayerHealth>();
        TryCollect(player);
    }

    public bool TryCollect(PlayerHealth player)
    {
        if (collected || Time.timeScale <= 0f) return false;
        if (!player || player.IsDead) return false;

        bool accepted;
        switch (type)
        {
            case PickupType.Health:
                accepted = player.RestoreHealth(amount) > 0;
                break;
            case PickupType.Armor:
                accepted = player.RestoreArmor(amount) > 0;
                break;
            case PickupType.Ammo:
                var weapons = player.GetComponent<WeaponSwitcher>();
                accepted = weapons && weapons.AddAmmoToCurrentWeapon(reserveAmmoAmount) > 0;
                break;
            default:
                accepted = false;
                break;
        }

        if (!accepted) return false;
        collected = true;
        Destroy(gameObject);
        return true;
    }

    public static void DropRandom(Vector3 position, float chance)
    {
        if (Random.value > Mathf.Clamp01(chance)) return;

        int roll = Random.Range(0, 100);
        GameObject prefab = roll < 40 ? HealthPrefab() : roll < 70 ? ArmorPrefab() : AmmoPrefab();
        if (prefab) Instantiate(prefab, position, Quaternion.identity);
    }

    private static GameObject HealthPrefab() =>
        healthPrefab ? healthPrefab : healthPrefab = Resources.Load<GameObject>("Pickups/HealthPickup");

    private static GameObject ArmorPrefab() =>
        armorPrefab ? armorPrefab : armorPrefab = Resources.Load<GameObject>("Pickups/ArmorPickup");

    private static GameObject AmmoPrefab() =>
        ammoPrefab ? ammoPrefab : ammoPrefab = Resources.Load<GameObject>("Pickups/AmmoPickup");
}
