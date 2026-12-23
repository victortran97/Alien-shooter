using UnityEngine;
using UnityEngine.InputSystem;

public sealed class GrenadeController : MonoBehaviour
{
    [SerializeField, Min(1)] private int maxCharges = 2;
    [SerializeField, Min(0.1f)] private float rechargeSeconds = 10f;
    [SerializeField, Min(0.1f)] private float throwRange = 7f;
    [SerializeField, Min(0.1f)] private float explosionRadius = 3.5f;
    [SerializeField, Min(1)] private int explosionDamage = 50;
    [SerializeField, Min(0.1f)] private float throwDuration = 0.4f;
    [SerializeField, Min(0.1f)] private float grenadeScale = 0.55f;
    [SerializeField] private Texture2D grenadeTexture;

    private int charges;
    private int pendingRecharges;
    private float nextRechargeAt;
    private Camera mainCamera;
    private Sprite grenadeSprite;
    private Sprite explosionSprite;
    private Texture2D explosionTexture;

    public int Charges => charges;
    public int MaxCharges => maxCharges;
    public Sprite GrenadeIcon => grenadeSprite;
    public float NextChargeSeconds => pendingRecharges > 0
        ? Mathf.Max(0f, nextRechargeAt - Time.time)
        : 0f;
    public float RechargeProgress => charges >= maxCharges || pendingRecharges <= 0
        ? 1f
        : Mathf.Clamp01(1f - NextChargeSeconds / rechargeSeconds);

    private void Awake()
    {
        charges = maxCharges;
        mainCamera = Camera.main;
        grenadeSprite = CreateGrenadeSprite();
        CreateExplosionSprite();
    }

    private void Update()
    {
        if (Time.timeScale <= 0f)
            return;

        Recharge();
        if (charges <= 0 || Mouse.current == null || !Mouse.current.rightButton.wasPressedThisFrame)
            return;
        if (!TryGetAimPoint(out Vector2 target))
            return;

        charges--;
        if (pendingRecharges == 0)
            nextRechargeAt = Time.time + rechargeSeconds;
        pendingRecharges++;

        Vector2 direction = target - (Vector2)transform.position;
        if (direction.sqrMagnitude > throwRange * throwRange)
            target = (Vector2)transform.position + direction.normalized * throwRange;

        var grenadeObject = new GameObject("Thrown Grenade");
        var renderer = grenadeObject.AddComponent<SpriteRenderer>();
        renderer.sprite = grenadeSprite;
        renderer.sortingOrder = 20;
        grenadeObject.transform.position = transform.position;
        grenadeObject.transform.localScale = Vector3.one * grenadeScale;
        grenadeObject.AddComponent<ThrownGrenade>().Initialize(
            (Vector2)transform.position,
            target,
            throwDuration,
            explosionRadius,
            explosionDamage,
            grenadeSprite,
            explosionSprite
        );
    }

    private void Recharge()
    {
        while (pendingRecharges > 0 && Time.time >= nextRechargeAt)
        {
            charges = Mathf.Min(maxCharges, charges + 1);
            pendingRecharges--;
            nextRechargeAt = pendingRecharges > 0 ? nextRechargeAt + rechargeSeconds : 0f;
        }
    }

    private bool TryGetAimPoint(out Vector2 target)
    {
        target = transform.position;
        if (!mainCamera)
            mainCamera = Camera.main;
        if (!mainCamera || Pointer.current == null)
            return false;

        Vector3 screenPoint = Pointer.current.position.ReadValue();
        screenPoint.z = transform.position.z - mainCamera.transform.position.z;
        target = CameraFollow.AimPoint(mainCamera, screenPoint);
        return true;
    }

    private Sprite CreateGrenadeSprite()
    {
        if (!grenadeTexture)
            return null;

        Color32[] pixels;
        try
        {
            pixels = grenadeTexture.GetPixels32();
        }
        catch (UnityException)
        {
            Debug.LogError("Grenade texture must have Read/Write enabled.", this);
            return null;
        }

        int minX = grenadeTexture.width, minY = grenadeTexture.height, maxX = -1, maxY = -1;
        for (int y = 0; y < grenadeTexture.height; y++)
        {
            for (int x = 0; x < grenadeTexture.width; x++)
            {
                if (pixels[y * grenadeTexture.width + x].a <= 8)
                    continue;
                minX = Mathf.Min(minX, x);
                minY = Mathf.Min(minY, y);
                maxX = Mathf.Max(maxX, x);
                maxY = Mathf.Max(maxY, y);
            }
        }

        if (maxX < minX || maxY < minY)
            return null;

        var rect = Rect.MinMaxRect(minX, minY, maxX + 1, maxY + 1);
        return Sprite.Create(grenadeTexture, rect, new Vector2(0.5f, 0.5f), 64f);
    }

    private void CreateExplosionSprite()
    {
        const int size = 64;
        explosionTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "Grenade Explosion Ring",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };

        var pixels = new Color[size * size];
        Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
        float radius = size * 0.43f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float distance = Vector2.Distance(new Vector2(x, y), center);
            float alpha = Mathf.Clamp01(1f - Mathf.Abs(distance - radius) / 5f);
            pixels[y * size + x] = new Color(1f, 0.45f, 0.08f, alpha * 0.85f);
        }
        explosionTexture.SetPixels(pixels);
        explosionTexture.Apply(false, false);
        explosionSprite = Sprite.Create(
            explosionTexture,
            new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f),
            size
        );
        explosionSprite.name = "Runtime Grenade Explosion";
    }

    private void OnDestroy()
    {
        if (grenadeSprite)
            Destroy(grenadeSprite);
        if (explosionSprite)
            Destroy(explosionSprite);
        if (explosionTexture)
            Destroy(explosionTexture);
    }
}
