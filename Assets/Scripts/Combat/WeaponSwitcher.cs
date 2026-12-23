using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class WeaponSwitcher : MonoBehaviour
{
    [Header("Loadout (slot order)")]
    [Tooltip("Slot 1 (key 1) = first entry, slot 2 (key 2) = second entry.")]
    [SerializeField] private Weapon[] weapons;
    [SerializeField] private int startingIndex = 0;

    [Header("Input Actions")]
    [SerializeField] private InputActionReference shootAction;
    [SerializeField] private InputActionReference slot1Action;
    [SerializeField] private InputActionReference slot2Action;
    [SerializeField] private InputActionReference reloadAction;

    private int currentIndex;
    private bool initialized;

    public int CurrentIndex => currentIndex;
    public int WeaponCount => weapons != null ? weapons.Length : 0;
    public Weapon GetWeapon(int index) => index >= 0 && index < WeaponCount ? weapons[index] : null;

    public Weapon CurrentWeapon
    {
        get
        {
            if (weapons == null || weapons.Length == 0)
                return null;

            if (currentIndex < 0 || currentIndex >= weapons.Length)
                return null;

            return weapons[currentIndex];
        }
    }

    /// <summary>Add reserve ammo to the weapon currently equipped, never to the other slot.</summary>
    public int AddAmmoToCurrentWeapon(int magazines = 2)
    {
        Weapon weapon = CurrentWeapon;
        if (weapon == null || magazines <= 0) return 0;
        return weapon.AddReserveAmmo(weapon.MagazineSize * magazines);
    }

    /// <summary>Raised with (slot index, weapon) after the equipped weapon changes.</summary>
    public event Action<int, Weapon> OnWeaponChanged;

    private void Awake()
    {
        InitializeWeapons();
    }

    private void OnEnable()
    {
        EnableAction(shootAction);
        EnableAction(slot1Action);
        EnableAction(slot2Action);
        EnableAction(reloadAction);
    }

    private void OnDisable()
    {
        DisableAction(shootAction);
        DisableAction(slot1Action);
        DisableAction(slot2Action);
        DisableAction(reloadAction);
    }

    private void Start()
    {
        // Notify listeners (such as the HUD) that subscribed during OnEnable.
        OnWeaponChanged?.Invoke(currentIndex, CurrentWeapon);
    }

    private void InitializeWeapons()
    {
        if (initialized)
            return;

        initialized = true;

        if (weapons == null || weapons.Length == 0)
        {
            currentIndex = 0;
            return;
        }

        currentIndex = Mathf.Clamp(startingIndex, 0, weapons.Length - 1);

        for (int i = 0; i < weapons.Length; i++)
        {
            Weapon weapon = weapons[i];
            if (weapon == null)
                continue;

            bool shouldBeActive = i == currentIndex;
            if (weapon.gameObject.activeSelf != shouldBeActive)
                weapon.gameObject.SetActive(shouldBeActive);
        }

        Weapon current = CurrentWeapon;
        if (current != null)
            current.OnEquipped();
    }

    private void Update()
    {
        if (Time.timeScale == 0f) return;
        if (IsPerformedThisFrame(slot1Action))
            Equip(0);

        if (IsPerformedThisFrame(slot2Action))
            Equip(1);

        Weapon current = CurrentWeapon;
        if (current == null)
            return;

        if (IsPerformedThisFrame(reloadAction))
            current.TryStartReload();

        if (shootAction != null && shootAction.action != null)
            current.HandleShootInput(shootAction.action.IsPressed());
    }

    /// <summary>Equips the weapon at the given slot index. Returns false if it was already equipped or invalid.</summary>
    public bool Equip(int index)
    {
        InitializeWeapons();

        if (weapons == null || index < 0 || index >= weapons.Length)
            return false;

        if (index == currentIndex)
            return false;

        Weapon next = weapons[index];
        if (next == null)
            return false;

        Weapon previous = CurrentWeapon;
        if (previous != null)
            previous.OnUnequipped();

        currentIndex = index;

        for (int i = 0; i < weapons.Length; i++)
        {
            Weapon weapon = weapons[i];
            if (weapon == null)
                continue;

            bool shouldBeActive = i == currentIndex;
            if (weapon.gameObject.activeSelf != shouldBeActive)
                weapon.gameObject.SetActive(shouldBeActive);
        }

        next.OnEquipped();
        OnWeaponChanged?.Invoke(currentIndex, next);
        return true;
    }

    private static bool IsPerformedThisFrame(InputActionReference reference)
    {
        return reference != null
            && reference.action != null
            && reference.action.WasPerformedThisFrame();
    }

    private static void EnableAction(InputActionReference reference)
    {
        if (reference != null && reference.action != null)
            reference.action.Enable();
    }

    private static void DisableAction(InputActionReference reference)
    {
        if (reference != null && reference.action != null)
            reference.action.Disable();
    }
}
