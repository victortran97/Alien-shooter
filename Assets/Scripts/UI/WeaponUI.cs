using UnityEngine;

// Keep the scene's player binding while sharing one HUD across gameplay scenes.
public class WeaponUI : MonoBehaviour
{
    [SerializeField] private WeaponSwitcher weaponSwitcher;

    private void Start()
    {
        if (!weaponSwitcher) weaponSwitcher = FindAnyObjectByType<WeaponSwitcher>();
        var player = PlayerHealth.Instance;
        if (!weaponSwitcher || !player) return;

        var prefab = Resources.Load<GameObject>("GameplayHud");
        if (!prefab) return;
        var hud = Instantiate(prefab).GetComponent<GameplayHud>();
        hud.Bind(weaponSwitcher, player);

        // The original HUD is still referenced by the player and campaign saves.
        // Hide this group only, leaving other Canvas children untouched.
        transform.parent.gameObject.SetActive(false);
    }
}
