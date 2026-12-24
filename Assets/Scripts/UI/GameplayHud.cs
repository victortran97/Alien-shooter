using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class GameplayHud : MonoBehaviour
{
    [System.Serializable]
    private class Slot
    {
        public RawImage panel, icon;
        public Image key, progress;
        public TMP_Text title, magazine, reserve;
        [System.NonSerialized] public Weapon weapon;

        public void Select(bool selected)
        {
            var accent = selected ? Yellow : new Color32(169, 189, 202, 255);
            panel.color = selected ? Yellow : new Color32(76, 96, 110, 255);
            key.color = title.color = accent;
            icon.color = selected ? Color.white : new Color32(178, 198, 208, 255);
        }

        public void Refresh()
        {
            if (!weapon) return;
            title.text = weapon.IsReloading ? "RELOAD" : weapon.WeaponName.ToUpperInvariant();
            magazine.text = weapon.CurrentAmmo.ToString();
            magazine.color = weapon.CurrentAmmo <= weapon.MagazineSize * .2f ? Red : Color.white;
            reserve.text = weapon.InfiniteReserve ? "/ MAX" : "/ " + weapon.ReserveAmmo;
            progress.gameObject.SetActive(weapon.IsReloading);
        }
    }

    [SerializeField] private Slot[] slots;
    [SerializeField] private Image healthFill, armorFill;
    [SerializeField] private TMP_Text healthValue, armorValue;
    [SerializeField] private CanvasGroup display;

    private static readonly Color32 Yellow = new(255, 232, 27, 255);
    private static readonly Color32 Red = new(255, 81, 82, 255);
    private WeaponSwitcher switcher;
    private PlayerHealth player;
    private GrenadeController grenades;
    private GameObject grenadeWidget;
    private TMP_Text grenadeCount;
    private Image grenadeCooldownFill;
    private Image grenadeIcon;
    private Sprite hudSolidSprite;
    private Texture2D hudSolidTexture;
    private int lastHealth = -1, lastArmor = -1, lastMaxHealth = -1;

    public void Bind(WeaponSwitcher weapons, PlayerHealth owner)
    {
        player = owner;
        grenades = owner.GetComponent<GrenadeController>();
        switcher = weapons;
        CreateGrenadeStatus();
        for (int i = 0; i < slots.Length; i++)
        {
            var slot = slots[i];
            slot.weapon = switcher.GetWeapon(i);
            slot.panel.transform.parent.gameObject.SetActive(slot.weapon != null);
            if (!slot.weapon) continue;
            slot.weapon.OnAmmoChanged += AmmoChanged;
            slot.weapon.OnReloadStateChanged += ReloadChanged;
        }
        switcher.OnWeaponChanged += SelectWeapon;
        SelectWeapon(switcher.CurrentIndex, switcher.CurrentWeapon);
    }

    private void OnDestroy()
    {
        if (switcher) switcher.OnWeaponChanged -= SelectWeapon;
        foreach (var slot in slots)
        {
            if (!slot.weapon) continue;
            slot.weapon.OnAmmoChanged -= AmmoChanged;
            slot.weapon.OnReloadStateChanged -= ReloadChanged;
        }
        if (hudSolidSprite) Destroy(hudSolidSprite);
        if (hudSolidTexture) Destroy(hudSolidTexture);
    }

    private void SelectWeapon(int index, Weapon weapon)
    {
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i].Select(index == i);
            slots[i].Refresh();
        }
    }

    private void AmmoChanged(int ammo, int reserve) => RefreshCurrent();
    private void ReloadChanged(bool reloading) => RefreshCurrent();

    private void RefreshCurrent()
    {
        int index = switcher.CurrentIndex;
        if (index >= 0 && index < slots.Length) slots[index].Refresh();
    }

    private void LateUpdate()
    {
        bool isMainMenu = SceneManager.GetActiveScene().name == "MainMenu";
        bool visible = !isMainMenu && player && !player.IsDead && Time.timeScale > 0f;
        display.alpha = visible ? 1f : 0f;
        if (!visible) return;

        if (grenadeWidget)
        {
            if (grenades)
            {
                grenadeCount.text = $"{grenades.Charges}/{grenades.MaxCharges}";
                grenadeIcon.sprite = grenades.GrenadeIcon;
                if (grenadeCooldownFill)
                    grenadeCooldownFill.fillAmount = grenades.RechargeProgress;
            }
            else
            {
                grenadeWidget.SetActive(false);
            }
        }

        if (lastHealth != player.CurrentHealth ||
            lastArmor != player.CurrentArmor ||
            lastMaxHealth != player.maxHealth)
        {
            lastHealth = player.CurrentHealth;
            lastArmor = player.CurrentArmor;
            lastMaxHealth = player.maxHealth;
            healthValue.text = lastHealth.ToString();
            armorValue.text = lastArmor.ToString();
            healthFill.fillAmount = (float)lastHealth / Mathf.Max(1, player.maxHealth);
            armorFill.fillAmount = (float)lastArmor / Mathf.Max(1, player.maxArmor);
        }

        bool critical = healthFill.fillAmount <= .25f;
        healthValue.color = critical ? Red : Color.white;
        healthFill.color = critical ? Color.Lerp(Red, Color.white, .25f + .25f * Mathf.Sin(Time.time * 8f)) : Red;
        foreach (var slot in slots)
            if (slot.weapon && slot.weapon.IsReloading)
                slot.progress.fillAmount = slot.weapon.ReloadProgress;
    }

    private void CreateGrenadeStatus()
    {
        hudSolidTexture = new Texture2D(1, 1, TextureFormat.RGBA32, false)
        {
            name = "Runtime HUD Solid",
            hideFlags = HideFlags.HideAndDontSave
        };
        hudSolidTexture.SetPixel(0, 0, Color.white);
        hudSolidTexture.Apply(false, false);
        hudSolidSprite = Sprite.Create(
            hudSolidTexture,
            new Rect(0f, 0f, 1f, 1f),
            new Vector2(0.5f, 0.5f),
            1f
        );

        var borderObject = new GameObject("Grenade HUD", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        grenadeWidget = borderObject;
        borderObject.transform.SetParent(display.transform, false);
        var borderRect = borderObject.GetComponent<RectTransform>();
        borderRect.anchorMin = borderRect.anchorMax = new Vector2(1f, 0f);
        borderRect.pivot = new Vector2(1f, 0f);
        borderRect.anchoredPosition = new Vector2(-24f, 146f);
        borderRect.sizeDelta = new Vector2(58f, 58f);
        var borderImage = borderObject.GetComponent<Image>();
        borderImage.sprite = hudSolidSprite;
        borderImage.color = new Color32(74, 190, 255, 255);
        borderImage.raycastTarget = false;

        var slotObject = new GameObject("Grenade Cooldown Slot", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        slotObject.transform.SetParent(borderObject.transform, false);
        var slotRect = slotObject.GetComponent<RectTransform>();
        slotRect.anchorMin = Vector2.zero;
        slotRect.anchorMax = Vector2.one;
        slotRect.offsetMin = new Vector2(2f, 2f);
        slotRect.offsetMax = new Vector2(-2f, -2f);
        var slotImage = slotObject.GetComponent<Image>();
        slotImage.sprite = hudSolidSprite;
        slotImage.color = new Color32(9, 20, 31, 255);
        slotImage.raycastTarget = false;

        var fillObject = new GameObject("Cooldown Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        fillObject.transform.SetParent(slotObject.transform, false);
        var fillRect = fillObject.GetComponent<RectTransform>();
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = fillRect.offsetMax = Vector2.zero;
        grenadeCooldownFill = fillObject.GetComponent<Image>();
        grenadeCooldownFill.sprite = hudSolidSprite;
        grenadeCooldownFill.type = Image.Type.Filled;
        grenadeCooldownFill.fillMethod = Image.FillMethod.Vertical;
        grenadeCooldownFill.fillOrigin = (int)Image.OriginVertical.Bottom;
        grenadeCooldownFill.fillAmount = 1f;
        grenadeCooldownFill.color = new Color32(30, 156, 255, 220);
        grenadeCooldownFill.raycastTarget = false;

        var iconObject = new GameObject("Grenade Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        iconObject.transform.SetParent(slotObject.transform, false);
        var iconRect = iconObject.GetComponent<RectTransform>();
        iconRect.anchorMin = iconRect.anchorMax = new Vector2(0.5f, 0.5f);
        iconRect.pivot = new Vector2(0.5f, 0.5f);
        iconRect.anchoredPosition = new Vector2(-2f, 2f);
        iconRect.sizeDelta = new Vector2(39f, 39f);
        grenadeIcon = iconObject.GetComponent<Image>();
        grenadeIcon.preserveAspect = true;
        grenadeIcon.color = Color.white;
        grenadeIcon.raycastTarget = false;

        var badgeObject = new GameObject("Grenade Count Badge", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        badgeObject.transform.SetParent(slotObject.transform, false);
        var badgeRect = badgeObject.GetComponent<RectTransform>();
        badgeRect.anchorMin = badgeRect.anchorMax = new Vector2(1f, 0f);
        badgeRect.pivot = new Vector2(1f, 0f);
        badgeRect.anchoredPosition = Vector2.zero;
        badgeRect.sizeDelta = new Vector2(34f, 18f);
        var badgeImage = badgeObject.GetComponent<Image>();
        badgeImage.sprite = hudSolidSprite;
        badgeImage.color = new Color32(4, 12, 20, 235);
        badgeImage.raycastTarget = false;

        var countObject = new GameObject("Grenade Count", typeof(RectTransform), typeof(TextMeshProUGUI));
        countObject.transform.SetParent(badgeObject.transform, false);
        var countRect = countObject.GetComponent<RectTransform>();
        countRect.anchorMin = Vector2.zero;
        countRect.anchorMax = Vector2.one;
        countRect.offsetMin = countRect.offsetMax = Vector2.zero;
        grenadeCount = countObject.GetComponent<TextMeshProUGUI>();
        grenadeCount.font = healthValue.font;
        grenadeCount.fontSize = 11f;
        grenadeCount.fontStyle = FontStyles.Bold;
        grenadeCount.alignment = TextAlignmentOptions.Center;
        grenadeCount.raycastTarget = false;
        grenadeCount.text = "2/2";

    }
}
