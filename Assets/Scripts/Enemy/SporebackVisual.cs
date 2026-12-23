using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public sealed class SporebackVisual : MonoBehaviour
{
    const int FrameSize = 96;
    const int FramesPerDirection = 10;
    const int DirectionCount = 4;
    const float DeathDuration = 0.45f;

    static readonly Dictionary<Texture2D, Sprite[]> FrameCache = new();

    [SerializeField] private Texture2D idleSheet;
    [SerializeField, Min(0.02f)] private float frameDuration = 0.14f;
    [SerializeField, Min(1f)] private float pixelsPerUnit = 48f;
    [SerializeField, Min(0.02f)] private float attackWindupDuration = 0.24f;
    [SerializeField, Min(0f)] private float windupPullback = 0.12f;
    [SerializeField, Range(0f, 0.5f)] private float windupSquash = 0.16f;
    [SerializeField, Min(0f)] private float attackLungeDistance = 0.18f;
    [SerializeField, Min(0.02f)] private float attackLungeDuration = 0.2f;
    [SerializeField, Min(1f)] private float attackStretch = 1.2f;

    private SpriteRenderer spriteRenderer;
    private Rigidbody2D body;
    private EnemyAI enemyAI;
    private EnemyHealth enemyHealth;
    private Sprite[] frames;
    private int facingRow;
    private int currentFrame;
    private float nextFrameTime;
    private float faceLockUntil;
    private float windupStarted = float.NegativeInfinity;
    private Vector3 windupDirectionLocal;
    private float attackStarted = float.NegativeInfinity;
    private Vector3 attackDirectionLocal;
    private Vector3 baseLocalPosition;
    private Vector3 baseLocalScale;
    private float flashUntil;
    private float deathStarted;
    private Color baseColor;
    private bool dying;

    public bool IsLunging => !dying && Time.time - attackStarted < attackLungeDuration;
    public bool IsWindingUp => !dying && Time.time - windupStarted < attackWindupDuration;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        body = GetComponentInParent<Rigidbody2D>();
        enemyAI = GetComponentInParent<EnemyAI>();
        enemyHealth = GetComponentInParent<EnemyHealth>();
        baseColor = spriteRenderer.color;
        baseLocalPosition = transform.localPosition;
        baseLocalScale = transform.localScale;

        if (idleSheet == null)
        {
            Debug.LogError($"{name}: Sporeback idle sheet is not assigned.", this);
            enabled = false;
            return;
        }

        frames = GetFrames(idleSheet);
        spriteRenderer.sprite = frames[facingRow * FramesPerDirection];
        nextFrameTime = Time.time + frameDuration;
    }

    private void OnEnable()
    {
        if (enemyAI != null)
        {
            enemyAI.AttackWindupStarted += OnAttackWindupStarted;
            enemyAI.AttackWindupCancelled += OnAttackWindupCancelled;
            enemyAI.AttackPerformed += OnAttack;
        }
        if (enemyHealth != null)
        {
            enemyHealth.Hurt += OnHurt;
            enemyHealth.Died += OnDeath;
        }
    }

    private void OnDisable()
    {
        if (enemyAI != null)
        {
            enemyAI.AttackWindupStarted -= OnAttackWindupStarted;
            enemyAI.AttackWindupCancelled -= OnAttackWindupCancelled;
            enemyAI.AttackPerformed -= OnAttack;
        }
        if (enemyHealth != null)
        {
            enemyHealth.Hurt -= OnHurt;
            enemyHealth.Died -= OnDeath;
        }
    }

    private void Update()
    {
        if (dying)
        {
            UpdateDeath();
            return;
        }

        // EnemyAI turns the physics body toward its target; keep the sprite upright.
        transform.rotation = Quaternion.identity;
        transform.localPosition = baseLocalPosition;
        transform.localScale = baseLocalScale;

        if (IsWindingUp)
        {
            float windupProgress = Mathf.Clamp01((Time.time - windupStarted) / attackWindupDuration);
            float windupPulse = Mathf.Sin(windupProgress * Mathf.PI);
            transform.localPosition -= windupDirectionLocal * (windupPullback * windupPulse);
            float squash = 1f - windupSquash * windupPulse;
            transform.localScale = new Vector3(
                baseLocalScale.x * Mathf.Lerp(1f, squash, Mathf.Abs(windupDirectionLocal.x)),
                baseLocalScale.y * Mathf.Lerp(1f, squash, Mathf.Abs(windupDirectionLocal.y)),
                baseLocalScale.z);
        }

        float attackProgress = Mathf.Clamp01((Time.time - attackStarted) / attackLungeDuration);
        float attackPulse = Mathf.Sin(attackProgress * Mathf.PI);
        if (IsLunging)
        {
            transform.localPosition = baseLocalPosition + attackDirectionLocal * (attackLungeDistance * attackPulse);
            transform.localScale = baseLocalScale * (1f + (attackStretch - 1f) * attackPulse);
        }

        if (body != null && Time.time >= faceLockUntil && body.linearVelocity.sqrMagnitude > 0.001f)
            facingRow = DirectionRow(body.linearVelocity);

        if (Time.time >= nextFrameTime)
        {
            currentFrame = (currentFrame + 1) % FramesPerDirection;
            nextFrameTime = Time.time + frameDuration;
        }

        spriteRenderer.sprite = frames[facingRow * FramesPerDirection + currentFrame];
        spriteRenderer.color = Time.time < flashUntil ? Color.white : baseColor;
    }

    private void OnAttackWindupStarted(Vector2 direction)
    {
        if (dying || direction.sqrMagnitude < 0.001f)
            return;

        facingRow = DirectionRow(direction);
        windupStarted = Time.time;
        windupDirectionLocal = ToLocalDirection(direction);
        faceLockUntil = Time.time + attackWindupDuration + attackLungeDuration;
    }

    private void OnAttackWindupCancelled()
    {
        windupStarted = float.NegativeInfinity;
    }

    private void OnAttack(Vector2 direction)
    {
        if (dying || direction.sqrMagnitude < 0.001f)
            return;

        windupStarted = float.NegativeInfinity;
        facingRow = DirectionRow(direction);
        faceLockUntil = Time.time + 0.16f;
        attackStarted = Time.time;
        attackDirectionLocal = ToLocalDirection(direction);
    }

    private Vector3 ToLocalDirection(Vector2 direction) =>
        transform.parent
            ? transform.parent.InverseTransformDirection(direction.normalized)
            : (Vector3)direction.normalized;

    private void OnHurt()
    {
        if (!dying)
            flashUntil = Time.time + 0.09f;
    }

    private void OnDeath()
    {
        if (dying)
            return;

        dying = true;
        deathStarted = Time.unscaledTime;
        transform.localPosition = baseLocalPosition;
        transform.localScale = baseLocalScale;
        transform.SetParent(null, true);
        transform.rotation = Quaternion.identity;
    }

    private void UpdateDeath()
    {
        float progress = Mathf.Clamp01((Time.unscaledTime - deathStarted) / DeathDuration);
        transform.localScale = baseLocalScale * (1f - progress * 0.7f);
        spriteRenderer.color = new Color(baseColor.r, baseColor.g, baseColor.b, 1f - progress);
        if (progress >= 1f)
            Destroy(gameObject);
    }

    private static int DirectionRow(Vector2 direction)
    {
        // Source sheet rows are SW, SE, NE, NW; choose the nearest diagonal view.
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        return (Mathf.RoundToInt((angle + 135f) / 90f) % DirectionCount + DirectionCount) % DirectionCount;
    }

    private Sprite[] GetFrames(Texture2D sheet)
    {
        if (FrameCache.TryGetValue(sheet, out Sprite[] cached))
            return cached;

        if (sheet.width != FrameSize * FramesPerDirection || sheet.height != FrameSize * DirectionCount)
        {
            Debug.LogError($"{name}: Expected a 960x384 Sporeback sheet, got {sheet.width}x{sheet.height}.", this);
            return new Sprite[FramesPerDirection * DirectionCount];
        }

        var created = new Sprite[FramesPerDirection * DirectionCount];
        Vector2 pivot = new Vector2(0.5f, (FrameSize - 70f) / FrameSize);
        for (int row = 0; row < DirectionCount; row++)
        {
            for (int frame = 0; frame < FramesPerDirection; frame++)
            {
                var rect = new Rect(
                    frame * FrameSize,
                    sheet.height - (row + 1) * FrameSize,
                    FrameSize,
                    FrameSize);
                var sprite = Sprite.Create(sheet, rect, pivot, pixelsPerUnit, 0, SpriteMeshType.FullRect);
                sprite.name = $"{sheet.name}_{row}_{frame:00}";
                created[row * FramesPerDirection + frame] = sprite;
            }
        }

        FrameCache.Add(sheet, created);
        return created;
    }
}
