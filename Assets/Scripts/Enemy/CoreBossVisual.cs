using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class CoreBossVisual : MonoBehaviour
{
    private enum Pose
    {
        Move,
        Cast,
        Dash,
        Death
    }

    private static readonly Dictionary<Texture2D, Sprite> FrameCache = new();

    [SerializeField] private Texture2D[] idleFrames;
    [SerializeField] private Texture2D[] walkFrames;
    [SerializeField] private Texture2D[] cleaveFrames;
    [SerializeField] private Texture2D[] hitFrames;
    [SerializeField] private Texture2D[] deathFrames;
    [SerializeField, Min(1f)] private float pixelsPerUnit = 96f;
    [SerializeField, Min(0.02f)] private float idleFrameDuration = 0.16f;
    [SerializeField, Min(0.02f)] private float walkFrameDuration = 0.075f;
    [SerializeField, Min(0.02f)] private float castFrameDuration = 0.075f;
    [SerializeField, Min(0.02f)] private float dashFrameDuration = 0.03f;
    [SerializeField, Min(0.02f)] private float hitFrameDuration = 0.1f;
    [SerializeField, Min(0.02f)] private float deathFrameDuration = 0.075f;

    private SpriteRenderer spriteRenderer;
    private Rigidbody2D body;
    private CoreBossCombat combat;
    private EnemyHealth health;
    private Sprite[] idleSprites;
    private Sprite[] walkSprites;
    private Sprite[] cleaveSprites;
    private Sprite[] hitSprites;
    private Sprite[] deathSprites;
    private Color baseColor;
    private Vector3 baseLocalPosition;
    private Vector3 baseLocalScale;
    private float actionStarted;
    private float hurtStarted;
    private float deathStarted;
    private Vector3 deathScale;
    private Pose pose;
    private bool hurtActive;
    private bool dying;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        body = GetComponentInParent<Rigidbody2D>();
        combat = GetComponentInParent<CoreBossCombat>();
        health = GetComponentInParent<EnemyHealth>();
        baseColor = spriteRenderer.color;
        spriteRenderer.enabled = true;
        spriteRenderer.flipY = false;
        baseLocalPosition = transform.localPosition;
        baseLocalScale = transform.localScale;

        idleSprites = CreateSprites(idleFrames);
        walkSprites = CreateSprites(walkFrames);
        cleaveSprites = CreateSprites(cleaveFrames);
        hitSprites = CreateSprites(hitFrames);
        deathSprites = CreateSprites(deathFrames);

        if (idleSprites.Length == 0 || walkSprites.Length == 0 ||
            cleaveSprites.Length == 0 || deathSprites.Length == 0)
        {
            Debug.LogError($"{name}: Demon idle, walk, cleave, and death frames must be assigned.", this);
            enabled = false;
            return;
        }

        spriteRenderer.sprite = idleSprites[0];
        pose = Pose.Move;
    }

    private void OnEnable()
    {
        if (combat != null)
        {
            combat.FireballVolleyStarted += OnFireballVolleyStarted;
            combat.DashStarted += OnDashStarted;
        }

        if (health != null)
        {
            health.Hurt += OnHurt;
            health.Died += OnDeath;
        }
    }

    private void OnDisable()
    {
        if (combat != null)
        {
            combat.FireballVolleyStarted -= OnFireballVolleyStarted;
            combat.DashStarted -= OnDashStarted;
        }

        if (health != null)
        {
            health.Hurt -= OnHurt;
            health.Died -= OnDeath;
        }
    }

    private void Update()
    {
        if (dying)
        {
            UpdateDeath();
            return;
        }

        if (hurtActive)
        {
            int hitFrame = Mathf.FloorToInt((Time.time - hurtStarted) / hitFrameDuration);
            if (hitFrame < hitSprites.Length)
            {
                spriteRenderer.sprite = hitSprites[Mathf.Max(0, hitFrame)];
                return;
            }

            hurtActive = false;
        }

        if (combat != null && combat.IsDashActive)
        {
            if (pose != Pose.Dash)
                BeginPose(Pose.Dash, body != null ? body.linearVelocity : Vector2.zero);
        }
        else if (combat != null && combat.IsFireballVolleyActive)
        {
            if (pose != Pose.Cast)
                BeginPose(Pose.Cast, body != null ? body.linearVelocity : Vector2.zero);
        }
        else if (pose == Pose.Cast || pose == Pose.Dash)
        {
            pose = Pose.Move;
        }

        if (pose == Pose.Move)
        {
            bool moving = body != null && body.linearVelocity.sqrMagnitude > 0.04f;
            if (moving)
                SetFacing(body.linearVelocity);

            Sprite[] frames = moving ? walkSprites : idleSprites;
            float frameDuration = moving ? walkFrameDuration : idleFrameDuration;
            int frame = Mathf.FloorToInt(Time.time / frameDuration) % frames.Length;
            spriteRenderer.sprite = frames[frame];
        }
        else
        {
            float frameDuration = pose == Pose.Dash ? dashFrameDuration : castFrameDuration;
            int frame = Mathf.FloorToInt((Time.time - actionStarted) / frameDuration) % cleaveSprites.Length;
            spriteRenderer.sprite = cleaveSprites[frame];
        }

        transform.localPosition = baseLocalPosition;
        transform.localScale = baseLocalScale;
        spriteRenderer.color = baseColor;
    }

    private void LateUpdate()
    {
        // EnemyAI turns the physics body toward its target; keep the sprite upright.
        transform.rotation = Quaternion.identity;
    }

    private void OnFireballVolleyStarted(Vector2 direction)
    {
        BeginPose(Pose.Cast, direction);
    }

    private void OnDashStarted(Vector2 direction)
    {
        BeginPose(Pose.Dash, direction);
    }

    private void BeginPose(Pose newPose, Vector2 direction)
    {
        if (dying)
            return;

        if (direction.sqrMagnitude > 0.001f)
            SetFacing(direction);

        pose = newPose;
        actionStarted = Time.time;
        transform.localPosition = baseLocalPosition;
        transform.localScale = baseLocalScale;
    }

    private void OnHurt()
    {
        if (!dying && hitSprites.Length > 0)
        {
            hurtActive = true;
            hurtStarted = Time.time;
        }
    }

    private void OnDeath()
    {
        if (dying)
            return;

        dying = true;
        pose = Pose.Death;
        deathStarted = Time.unscaledTime;
        transform.localPosition = baseLocalPosition;
        transform.localScale = baseLocalScale;
        transform.SetParent(null, true);
        deathScale = transform.localScale;
        spriteRenderer.sortingOrder = 20;
    }

    private void UpdateDeath()
    {
        float elapsed = Time.unscaledTime - deathStarted;
        int frame = Mathf.Clamp(
            Mathf.FloorToInt(elapsed / deathFrameDuration),
            0,
            deathSprites.Length - 1);
        spriteRenderer.sprite = deathSprites[frame];

        float progress = Mathf.Clamp01(elapsed / (deathFrameDuration * deathSprites.Length));
        float shrink = Mathf.Lerp(1f, 0.18f, progress);
        transform.localScale = deathScale * shrink;
        spriteRenderer.color = new Color(
            baseColor.r,
            baseColor.g,
            baseColor.b,
            1f - progress);

        if (progress >= 1f)
            Destroy(gameObject);
    }

    private void SetFacing(Vector2 direction)
    {
        if (Mathf.Abs(direction.x) > 0.05f)
            // The demon artwork's unflipped frames face left.
            spriteRenderer.flipX = direction.x > 0f;
    }

    private Sprite[] CreateSprites(Texture2D[] textures)
    {
        var created = new List<Sprite>();
        if (textures == null)
            return created.ToArray();

        foreach (Texture2D texture in textures)
        {
            if (texture == null)
                continue;

            if (!FrameCache.TryGetValue(texture, out Sprite sprite) || sprite == null)
            {
                sprite = Sprite.Create(
                    texture,
                    new Rect(0f, 0f, texture.width, texture.height),
                    new Vector2(0.5f, 0.5f),
                    pixelsPerUnit,
                    0,
                    SpriteMeshType.FullRect);
                sprite.name = $"{texture.name}_BossFrame";
                FrameCache[texture] = sprite;
            }

            created.Add(sprite);
        }

        return created.ToArray();
    }
}
