using UnityEngine;

// Render the existing weapon/reload sprites on a uniform mount. The actual gun
// and its projectile spawn point are never moved by cosmetic recoil.
[RequireComponent(typeof(Weapon), typeof(SpriteRenderer))]
public sealed class MarineWeaponVisual : MonoBehaviour
{
    [SerializeField] Transform muzzle;
    [SerializeField] Sprite glove, panel, flash, brass, sleeve, band;
    [SerializeField] float artScale;
    [SerializeField] Vector2 barrel, grip, support, display;

    Weapon weapon;
    SpriteRenderer source, gun, burst, forwardHand, indicator;
    Transform mount, arm, triggerHand;
    int lastAmmo;
    float lastShot = float.NegativeInfinity;
    readonly SpriteRenderer[] casings = new SpriteRenderer[5];
    int nextCasing;

    void Awake()
    {
        weapon = GetComponent<Weapon>();
        source = GetComponent<SpriteRenderer>();
        var player = GetComponentInParent<WeaponSwitcher>().transform;
        var frame = new GameObject(name + " Art").transform;
        frame.SetParent(player, false);
        Vector3 scale = player.lossyScale;
        frame.localScale = new Vector3(1 / scale.x, 1 / scale.y, 1);
        mount = new GameObject("Grip").transform;
        mount.SetParent(frame, false);
        arm = Part("Forearm", sleeve, Vector2.zero, 1, 1f).transform;
        gun = Part("Weapon", source.sprite, Vector2.zero, 2, artScale);
        triggerHand = Part("Trigger hand", glove, grip, 4, .76f).transform;
        forwardHand = Part("Support hand", glove, support, 4, .8f);
        indicator = Part("Charge indicator", panel, display, 3, .55f);
        Part("Barrel band", band, barrel - new Vector2(.1f, .006f), 3, .52f);
        burst = Part("Flash", flash, barrel, 6, .84f);
        for (int i = 0; i < casings.Length; i++)
        {
            var shell = Part("Casing", brass, Vector2.zero, 5, .55f);
            shell.transform.SetParent(frame, false);
            shell.enabled = false;
            casings[i] = shell;
        }
    }

    SpriteRenderer Part(string label, Sprite sprite, Vector2 position, int order, float size)
    {
        var part = new GameObject(label).AddComponent<SpriteRenderer>();
        part.transform.SetParent(mount, false);
        part.transform.localPosition = position;
        part.transform.localScale = new Vector3(size, size, 1);
        part.sprite = sprite;
        part.sharedMaterial = source.sharedMaterial;
        part.sortingLayerID = source.sortingLayerID;
        part.sortingOrder = order;
        return part;
    }

    void OnEnable()
    {
        source.forceRenderingOff = true;
        mount.gameObject.SetActive(true);
        lastAmmo = weapon.CurrentAmmo;
        weapon.OnAmmoChanged += AmmoChanged;
        lastShot = float.NegativeInfinity;
    }

    void OnDisable()
    {
        StopAllCoroutines();
        weapon.OnAmmoChanged -= AmmoChanged;
        if (source) source.forceRenderingOff = false;
        if (mount) mount.gameObject.SetActive(false);
        foreach (var shell in casings)
            if (shell) shell.enabled = false;
    }

    void OnDestroy()
    {
        if (mount) Destroy(mount.parent.gameObject);
    }

    void AmmoChanged(int ammo, int reserve)
    {
        if (ammo < lastAmmo)
        {
            lastShot = Time.time;
            var shell = casings[nextCasing];
            nextCasing = (nextCasing + 1) % casings.Length;
            StartCoroutine(Eject(shell));
        }
        lastAmmo = ammo;
    }

    System.Collections.IEnumerator Eject(SpriteRenderer shell)
    {
        Vector3 origin = transform.position;
        Vector3 velocity = Vector3.up * 2.4f - transform.right * 1.3f;
        shell.enabled = true;
        for (float t = 0; t < .32f; t += Time.deltaTime)
        {
            shell.transform.position = origin + velocity * t + Vector3.down * (9f * t * t);
            shell.transform.rotation = Quaternion.Euler(0, 0, 1000f * t);
            yield return null;
        }
        shell.enabled = false;
    }

    void LateUpdate()
    {
        float elapsed = Time.time - lastShot;
        float kick = .065f * Mathf.Clamp01(1 - elapsed / .08f);
        mount.rotation = muzzle.rotation;
        mount.localScale = new Vector3(1, transform.parent.localScale.y < 0 ? -1 : 1, 1);
        mount.position = muzzle.position - mount.TransformVector(barrel) - mount.right * kick;
        // Connect the shoulder to the actual grip, including during recoil.
        float side = Mathf.Sign(mount.localScale.y);
        Vector3 shoulder = mount.parent.position + Vector3.left * (side * .14f);
        Vector3 reachToGrip = triggerHand.position - shoulder;
        arm.position = shoulder + reachToGrip * .5f;
        arm.rotation = Quaternion.FromToRotation(Vector3.right, reachToGrip);
        arm.localScale = new Vector3(reachToGrip.magnitude * sleeve.pixelsPerUnit / 12f, .78f, 1);
        gun.sprite = source.sprite;
        burst.enabled = elapsed < .04f;
        indicator.enabled = !weapon.IsReloading;
        float reach = weapon.IsReloading ? Mathf.Sin(weapon.ReloadProgress * Mathf.PI) : 0;
        forwardHand.transform.localPosition = Vector2.Lerp(support, new Vector2(0, -.15f), reach);
    }
}
