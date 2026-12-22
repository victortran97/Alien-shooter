using System;
using System.Collections;
using UnityEngine;

public class Weapon : MonoBehaviour
{
    [Header("Identity")]
    [SerializeField] private string weaponName = "Weapon";

    [Header("Projectile")]
    [SerializeField] private GameObject projectilePrefab;
    [SerializeField] private Transform firePoint;

    [Header("Stats")]
    [SerializeField] private float fireRate = 6f;
    [SerializeField] private int damage = 25;
    [SerializeField] private float projectileSpeed = 18f;

    [Header("Ammo")]
    [SerializeField] private int magazineSize = 30;
    [SerializeField] private int reserveAmmo = 120;
    [SerializeField] private float reloadTime = 1.6f;
    [SerializeField] private bool infiniteReserve = false;

    private bool initialized;
    private int currentAmmo;
    private float nextFireTime;
    private bool isReloading;
    private Coroutine reloadRoutine;

    public string WeaponName => weaponName;
    public int MagazineSize => magazineSize;
    public int ReserveAmmo => reserveAmmo;
    public bool InfiniteReserve => infiniteReserve;
    public bool IsReloading => isReloading;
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

    private void Awake()
    {
        EnsureInitialized();
    }

    private void OnDisable()
    {
        // Deactivating a GameObject stops its coroutines, so keep the reload state consistent.
        if (isReloading)
        {
            isReloading = false;
            reloadRoutine = null;
            OnReloadStateChanged?.Invoke(false);
        }
    }

    private void EnsureInitialized()
    {
        if (initialized)
            return;

        initialized = true;
        currentAmmo = Mathf.Max(0, magazineSize);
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

        GameObject projectileObject = Instantiate(projectilePrefab, firePoint.position, firePoint.rotation);
        Projectile projectile = projectileObject.GetComponent<Projectile>();
        if (projectile != null)
            projectile.Initialize(damage, projectileSpeed);

        currentAmmo--;
        nextFireTime = Time.time + 1f / Mathf.Max(fireRate, 0.01f);
        NotifyAmmoChanged();
        return true;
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
        isReloading = true;
        OnReloadStateChanged?.Invoke(true);

        yield return new WaitForSeconds(Mathf.Max(0f, reloadTime));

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
