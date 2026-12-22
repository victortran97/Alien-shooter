using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class WeaponUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private WeaponSwitcher weaponSwitcher;
    [SerializeField] private Image[] slotBackgrounds = new Image[2];
    [SerializeField] private Image[] slotIcons = new Image[2];
    [SerializeField] private TMP_Text ammoText;

    [Header("Highlight")]
    [SerializeField] private Color activeBackgroundColor = new Color(1f, 0.84f, 0.25f, 1f);
    [SerializeField] private Color inactiveBackgroundColor = new Color(0.42f, 0.42f, 0.48f, 0.55f);
    [SerializeField] private Color activeIconColor = Color.white;
    [SerializeField] private Color inactiveIconColor = new Color(1f, 1f, 1f, 0.45f);
    [SerializeField] private float activeScaleMultiplier = 1.22f;
    [SerializeField] private float inactiveScaleMultiplier = 0.9f;
    [Tooltip("How quickly slots animate toward their highlighted state. 0 = instant.")]
    [SerializeField] private float highlightSpeed = 14f;

    [Header("Ammo Text")]
    [SerializeField] private string reloadingText = "RELOADING";
    [SerializeField] private string noWeaponText = "--";
    [SerializeField] private Color lowAmmoColor = new Color(1f, 0.35f, 0.3f, 1f);

    private Vector3[] baseScales;
    private int selectedIndex;
    private Weapon subscribedWeapon;
    private bool started;

    private void Awake()
    {
        EnsureBaseScales();

        if (weaponSwitcher == null)
            weaponSwitcher = FindAnyObjectByType<WeaponSwitcher>();

        selectedIndex = weaponSwitcher != null ? weaponSwitcher.CurrentIndex : 0;
    }

    private void OnEnable()
    {
        if (weaponSwitcher != null)
            weaponSwitcher.OnWeaponChanged += HandleWeaponChanged;

        if (started)
            ResyncWeapon();
    }

    private void Start()
    {
        started = true;

        if (weaponSwitcher == null)
            return;

        selectedIndex = weaponSwitcher.CurrentIndex;
        ResyncWeapon();
    }

    private void OnDisable()
    {
        if (weaponSwitcher != null)
            weaponSwitcher.OnWeaponChanged -= HandleWeaponChanged;

        UnsubscribeFromWeapon();
    }

    private void Update()
    {
        if (slotBackgrounds == null)
            return;

        float blend = highlightSpeed > 0f
            ? 1f - Mathf.Exp(-highlightSpeed * Time.unscaledDeltaTime)
            : 1f;

        for (int i = 0; i < slotBackgrounds.Length; i++)
        {
            bool isActive = i == selectedIndex;

            Image background = slotBackgrounds[i];
            if (background != null)
            {
                Transform backgroundTransform = background.transform;
                Vector3 baseScale = baseScales != null && i < baseScales.Length
                    ? baseScales[i]
                    : backgroundTransform.localScale;
                float scaleMultiplier = isActive ? activeScaleMultiplier : inactiveScaleMultiplier;

                backgroundTransform.localScale = Vector3.Lerp(
                    backgroundTransform.localScale,
                    baseScale * scaleMultiplier,
                    blend
                );

                Color targetBackground = isActive ? activeBackgroundColor : inactiveBackgroundColor;
                background.color = Color.Lerp(background.color, targetBackground, blend);
            }

            if (slotIcons != null && i < slotIcons.Length && slotIcons[i] != null)
            {
                Color targetIcon = isActive ? activeIconColor : inactiveIconColor;
                slotIcons[i].color = Color.Lerp(slotIcons[i].color, targetIcon, blend);
            }
        }
    }

    private void HandleWeaponChanged(int index, Weapon weapon)
    {
        selectedIndex = index;
        ResyncWeapon();
    }

    private void ResyncWeapon()
    {
        SubscribeToWeapon(weaponSwitcher != null ? weaponSwitcher.CurrentWeapon : null);
        RefreshAmmoText();
    }

    private void SubscribeToWeapon(Weapon weapon)
    {
        if (subscribedWeapon == weapon)
            return;

        UnsubscribeFromWeapon();

        subscribedWeapon = weapon;
        if (subscribedWeapon == null)
            return;

        subscribedWeapon.OnAmmoChanged += HandleAmmoChanged;
        subscribedWeapon.OnReloadStateChanged += HandleReloadStateChanged;
    }

    private void UnsubscribeFromWeapon()
    {
        if (subscribedWeapon == null)
            return;

        subscribedWeapon.OnAmmoChanged -= HandleAmmoChanged;
        subscribedWeapon.OnReloadStateChanged -= HandleReloadStateChanged;
        subscribedWeapon = null;
    }

    private void HandleAmmoChanged(int currentAmmo, int reserveAmmo)
    {
        RefreshAmmoText();
    }

    private void HandleReloadStateChanged(bool isReloading)
    {
        RefreshAmmoText();
    }

    private void RefreshAmmoText()
    {
        if (ammoText == null)
            return;

        if (subscribedWeapon == null)
        {
            ammoText.text = noWeaponText;
            ammoText.color = Color.white;
            return;
        }

        if (subscribedWeapon.IsReloading)
        {
            ammoText.text = reloadingText;
            ammoText.color = Color.white;
            return;
        }

        string reserve = subscribedWeapon.InfiniteReserve
            ? "MAX"
            : subscribedWeapon.ReserveAmmo.ToString();

        ammoText.text = subscribedWeapon.CurrentAmmo + " / " + reserve;

        bool outOfAmmo = subscribedWeapon.CurrentAmmo <= 0
            && (subscribedWeapon.InfiniteReserve || subscribedWeapon.ReserveAmmo <= 0);

        ammoText.color = outOfAmmo ? lowAmmoColor : Color.white;
    }

    private void EnsureBaseScales()
    {
        if (slotBackgrounds == null)
        {
            baseScales = new Vector3[0];
            return;
        }

        baseScales = new Vector3[slotBackgrounds.Length];
        for (int i = 0; i < slotBackgrounds.Length; i++)
        {
            baseScales[i] = slotBackgrounds[i] != null
                ? slotBackgrounds[i].transform.localScale
                : Vector3.one;
        }
    }
}
