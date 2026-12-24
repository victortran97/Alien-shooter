using System;
using System.Collections;
using UnityEngine;
using AlienCampaign;

public class Weapon : MonoBehaviour
{
    [Header("Identity")]
    [SerializeField] private string weaponName = "Weapon";

    [Header("Sound Effects")]
    [SerializeField] private AudioClip shotSound;
    [SerializeField] private AudioClip magazineOut;
    [SerializeField] private AudioClip magazineIn;
    private AudioSource reloadAudio;

    [Header("Projectile")]
    [Tooltip("Projectile visual carrier. Its bullet sprite is replaced by the energy-bolt visual.")]
    [SerializeField] private GameObject projectilePrefab;
    [SerializeField] private Transform firePoint;
    [Tooltip("Legacy bullet sprite reference; not used by the energy-bolt visual.")]
    [SerializeField] private Sprite projectileSprite;

    [Header("Stats")]
    [SerializeField] private float fireRate = 6f;
    [SerializeField] private int damage = 25;
    [SerializeField] private float projectileSpeed = 18f;

    [Header("Ammo")]
    [SerializeField] private int magazineSize = 30;
    [SerializeField] private int reserveAmmo = 120;
    [SerializeField, Min(0)] private int maxReserveAmmo = 240;
    [SerializeField] private float reloadTime = 1.6f;
    [SerializeField] private bool infiniteReserve = false;

    [Header("Reload Animation")]
    [Tooltip("Single-row sprite sheet, played once over the reload time.")]
    [SerializeField] private Texture2D reloadSheet;
    [SerializeField] private Vector2Int reloadFrameSize;
    [SerializeField] private int reloadFrameCount;
    [Tooltip("Normalized pivot that lines the gun in the sheet up with the idle sprite.")]
    [SerializeField] private Vector2 reloadFramePivot = new Vector2(0.5f, 0.5f);

    private SpriteRenderer spriteRenderer;
    private Sprite idleSprite;
    private Sprite[] reloadFrames;
    private bool initialized;
    private int currentAmmo;
    private float nextFireTime;
    private bool isReloading;
    private Coroutine reloadRoutine;
    private int baseDamage, baseMagazineSize, baseMaxReserveAmmo;
    private float baseReloadTime;
    private bool splitShot;
    private int additionalPierces;

    public string WeaponName => weaponName;
    public int MagazineSize => magazineSize;
    public int ReserveAmmo => reserveAmmo;
    public int MaxReserveAmmo => maxReserveAmmo;
    public bool InfiniteReserve => infiniteReserve;
    public bool IsReloading => isReloading;
    public float ReloadProgress { get; private set; }
    public float FireRate => fireRate;
    public int Damage => damage;
    public float ProjectileSpeed => projectileSpeed;

    public int CurrentAmmo
    {
        get
        {
            EnsureInitialized();
            return currentAmmo;
        }
    }

    /// <summary>Raised with (currentAmmo, reserveAmmo) whenever the ammo state changes.</summary>
    public event Action<int, int> OnAmmoChanged;

    /// <summary>Raised with true when a reload starts and false when it ends or is cancelled.</summary>
    public event Action<bool> OnReloadStateChanged;

    public int AddReserveAmmo(int amount)
    {
        if (amount <= 0 || infiniteReserve) return 0;
        int added = Mathf.Min(amount, Mathf.Max(0, maxReserveAmmo - reserveAmmo));
        if (added <= 0) return 0;
        reserveAmmo += added;
        NotifyAmmoChanged();
        return added;
    }

    public void ApplyCampaignBonuses(
        int reloadStacks,
        int magazineStacks,
        int damageStacks,
        int supplyStacks,
        CampaignWeaponMod weaponMod)
    {
        EnsureInitialized();
        int reloadCount = Mathf.Max(0, reloadStacks);
        int magazineCount = Mathf.Max(0, magazineStacks);
        int damageCount = Mathf.Max(0, damageStacks);
        int supplyCount = Mathf.Max(0, supplyStacks);

        damage = Mathf.Max(1, Mathf.RoundToInt(baseDamage * Mathf.Pow(1.1f, damageCount)));
        magazineSize = Mathf.Max(1, Mathf.RoundToInt(baseMagazineSize * Mathf.Pow(1.2f, magazineCount)));
        reloadTime = baseReloadTime * Mathf.Pow(0.85f, reloadCount);
        currentAmmo = Mathf.Min(currentAmmo, magazineSize);

        // Extra Supplies grants one more magazine for this weapon at each stage.
        int reserveBonus = magazineSize * supplyCount;
        maxReserveAmmo = baseMaxReserveAmmo + reserveBonus;
        reserveAmmo = Mathf.Min(maxReserveAmmo, reserveAmmo + reserveBonus);
        splitShot = weaponName == "Vector" && weaponMod == CampaignWeaponMod.SplitShot;
        additionalPierces = weaponName == "SCAR" && weaponMod == CampaignWeaponMod.PiercingRounds ? 1 : 0;
        NotifyAmmoChanged();
    }

    public void SetReserveAmmo(int amount)
    {
        EnsureInitialized();
        if (infiniteReserve) return;
        reserveAmmo = Mathf.Clamp(amount, 0, maxReserveAmmo);
        NotifyAmmoChanged();
    }

    private void Awake()
    {
        EnsureInitialized();
    }

    private void OnDisable()
    {
        if (reloadAudio) reloadAudio.Stop();
        // Deactivating a GameObject stops its coroutines, so keep the reload state consistent.
        ShowIdleSprite();

        if (isReloading)
        {
            isReloading = false;
            reloadRoutine = null;
            OnReloadStateChanged?.Invoke(false);
        }
    }

    private void OnDestroy()
    {
        if (reloadFrames == null)
            return;

        foreach (Sprite frame in reloadFrames)
            Destroy(frame);
    }

    private void EnsureInitialized()
    {
        if (initialized)
            return;

        initialized = true;
        baseDamage = damage;
        baseMagazineSize = magazineSize;
        baseReloadTime = reloadTime;
        baseMaxReserveAmmo = maxReserveAmmo;
        currentAmmo = Mathf.Max(0, magazineSize);

        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer != null)
            idleSprite = spriteRenderer.sprite;

        reloadFrames = CreateReloadFrames();
    }

    private Sprite[] CreateReloadFrames()
    {
        if (reloadSheet == null || idleSprite == null || reloadFrameCount <= 0
            || reloadFrameSize.x <= 0 || reloadFrameSize.y <= 0
            || reloadFrameSize.x * reloadFrameCount > reloadSheet.width
            || reloadFrameSize.y > reloadSheet.height)
            return null;

        Sprite[] frames = new Sprite[reloadFrameCount];
        for (int i = 0; i < frames.Length; i++)
        {
            Rect rect = new Rect(i * reloadFrameSize.x, 0f, reloadFrameSize.x, reloadFrameSize.y);
            frames[i] = Sprite.Create(reloadSheet, rect, reloadFramePivot, idleSprite.pixelsPerUnit, 0, SpriteMeshType.FullRect);
        }

        return frames;
    }

    private void ShowIdleSprite()
    {
        if (spriteRenderer != null && idleSprite != null)
            spriteRenderer.sprite = idleSprite;
    }

    // ------------------------------------------------------------------
    // Equip / unequip (called by WeaponSwitcher)
    // ------------------------------------------------------------------

    public void OnEquipped()
    {
        EnsureInitialized();
        CancelReload();
        NotifyAmmoChanged();
    }

    public void OnUnequipped()
    {
        CancelReload();
    }

    // ------------------------------------------------------------------
    // Firing
    // ------------------------------------------------------------------

    /// <summary>Called every frame by WeaponSwitcher with the current state of the Shoot input.</summary>
    public void HandleShootInput(bool held)
    {
        if (!held || !isActiveAndEnabled)
            return;

        TryShoot();
    }

    /// <summary>Fires one round if the weapon is ready. Returns true when a shot was fired.</summary>
    public bool TryShoot()
    {
        if (!isActiveAndEnabled || isReloading)
            return false;

        if (Time.time < nextFireTime)
            return false;

        if (CurrentAmmo <= 0)
        {
            TryStartReload();
            return false;
        }

        if (projectilePrefab == null || firePoint == null)
            return false;

        if (splitShot)
        {
            const float parallelOffset = 0.28f;
            Vector3 sideOffset = firePoint.up * parallelOffset;
            SpawnProjectile(firePoint.position - sideOffset, firePoint.rotation,
                Mathf.Max(1, Mathf.RoundToInt(damage * 0.65f)));
            SpawnProjectile(firePoint.position + sideOffset, firePoint.rotation,
                Mathf.Max(1, Mathf.RoundToInt(damage * 0.65f)));
        }
        else
        {
            SpawnProjectile(firePoint.position, firePoint.rotation, damage);
        }

        currentAmmo--;
        GameAudio.Shoot(shotSound);
        CameraFollow.Shake(Mathf.Lerp(0.018f, 0.045f, Mathf.InverseLerp(12, 25, damage)), 0.08f);
        nextFireTime = Time.time + 1f / Mathf.Max(fireRate, 0.01f);
        NotifyAmmoChanged();
        return true;
    }

    private void SpawnProjectile(Vector3 position, Quaternion rotation, int shotDamage)
    {
        GameObject projectileObject = Instantiate(projectilePrefab, position, rotation);
        Projectile projectile = projectileObject.GetComponent<Projectile>();
        if (projectile != null)
            projectile.Initialize(shotDamage, projectileSpeed, additionalPierces);
    }

    // ------------------------------------------------------------------
    // Reloading
    // ------------------------------------------------------------------

    /// <summary>Starts a reload when the magazine is not full and reserve ammo is available.</summary>
    public bool TryStartReload()
    {
        if (!isActiveAndEnabled || isReloading)
            return false;

        EnsureInitialized();

        if (currentAmmo >= magazineSize)
            return false;

        if (!infiniteReserve && reserveAmmo <= 0)
            return false;

        reloadRoutine = StartCoroutine(ReloadRoutine());
        return true;
    }

    private IEnumerator ReloadRoutine()
    {
        ReloadProgress = 0f;
        isReloading = true;
        OnReloadStateChanged?.Invoke(true);

        // Fit both magazine sounds into the animation, leaving a gap between them.
        float speed = 1f;
        float insertAt = reloadTime;
        if (magazineOut && magazineIn && reloadTime > 0f)
        {
            if (!reloadAudio)
            {
                reloadAudio = gameObject.AddComponent<AudioSource>();
                reloadAudio.playOnAwake = false;
            }
            speed = Mathf.Max(1f, (magazineOut.length + magazineIn.length) / (reloadTime * .92f));
            insertAt = reloadTime * .97f - magazineIn.length / speed;
            reloadAudio.volume = GameAudio.SfxGain;
            reloadAudio.pitch = speed * Time.timeScale;
            reloadAudio.PlayOneShot(magazineOut);
        }

        for (float elapsed = 0f; elapsed < reloadTime; elapsed += Time.deltaTime)
        {
            if (reloadAudio)
            {
                reloadAudio.volume = GameAudio.SfxGain;
                reloadAudio.pitch = speed * Time.timeScale;
                if (elapsed >= insertAt)
                {
                    reloadAudio.PlayOneShot(magazineIn);
                    insertAt = reloadTime;
                }
            }
            ReloadProgress = elapsed / reloadTime;
            if (reloadFrames != null && spriteRenderer != null)
            {
                int frame = (int)(elapsed / reloadTime * reloadFrames.Length);
                spriteRenderer.sprite = reloadFrames[Mathf.Min(frame, reloadFrames.Length - 1)];
            }

            yield return null;
        }

        ShowIdleSprite();

        int needed = magazineSize - currentAmmo;

        if (infiniteReserve)
        {
            currentAmmo = magazineSize;
        }
        else
        {
            int loaded = Mathf.Min(needed, reserveAmmo);
            currentAmmo += loaded;
            reserveAmmo -= loaded;
        }

        isReloading = false;
        reloadRoutine = null;
        OnReloadStateChanged?.Invoke(false);
        NotifyAmmoChanged();
    }

    private void CancelReload()
    {
        if (reloadAudio) reloadAudio.Stop();
        ShowIdleSprite();

        if (reloadRoutine != null)
        {
            StopCoroutine(reloadRoutine);
            reloadRoutine = null;
        }

        if (!isReloading)
            return;

        isReloading = false;
        OnReloadStateChanged?.Invoke(false);
    }

    private void NotifyAmmoChanged()
    {
        OnAmmoChanged?.Invoke(currentAmmo, reserveAmmo);
    }
}
