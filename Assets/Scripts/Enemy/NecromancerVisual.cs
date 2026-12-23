using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public sealed class NecromancerVisual : MonoBehaviour
{
    const int DirectionCount = 4;
    const int FramesPerDirection = 4;

    [SerializeField] Sprite[] idleWalkFrames;
    [SerializeField] Sprite[] attackFrames;
    [SerializeField] Sprite[] hitDeathFrames;
    [SerializeField, Min(0.02f)] float idleFrameDuration = 0.18f;
    [SerializeField, Min(0.02f)] float castFrameDuration = 0.12f;
    [SerializeField, Min(0.02f)] float deathFrameDuration = 0.12f;

    SpriteRenderer spriteRenderer;
    Rigidbody2D body;
    NecromancerAI ai;
    EnemyHealth health;
    Color baseColor;
    int facing;
    int idleFrame;
    float nextFrameTime;
    float castStarted;
    float castReleaseUntil;
    float flashUntil;
    float deathStarted;
    bool casting;
    bool dying;

    void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        body = GetComponentInParent<Rigidbody2D>();
        ai = GetComponentInParent<NecromancerAI>();
        health = GetComponentInParent<EnemyHealth>();
        baseColor = spriteRenderer.color;

        if (idleWalkFrames == null || idleWalkFrames.Length != DirectionCount * FramesPerDirection ||
            attackFrames == null || attackFrames.Length != DirectionCount * FramesPerDirection ||
            hitDeathFrames == null || hitDeathFrames.Length != DirectionCount * FramesPerDirection)
        {
            Debug.LogError($"{name}: Necromancer sprite arrays must each contain 16 frames.", this);
            enabled = false;
            return;
        }

        spriteRenderer.sprite = idleWalkFrames[0];
        nextFrameTime = Time.time + idleFrameDuration;
    }

    void OnEnable()
    {
        if (ai != null)
        {
            ai.AttackWindupStarted += OnAttackWindupStarted;
            ai.AttackWindupCancelled += OnAttackWindupCancelled;
            ai.AttackPerformed += OnAttackPerformed;
        }

        if (health != null)
        {
            health.Hurt += OnHurt;
            health.Died += OnDeath;
        }
    }

    void OnDisable()
    {
        if (ai != null)
        {
            ai.AttackWindupStarted -= OnAttackWindupStarted;
            ai.AttackWindupCancelled -= OnAttackWindupCancelled;
            ai.AttackPerformed -= OnAttackPerformed;
        }
        if (health != null)
        {
            health.Hurt -= OnHurt;
            health.Died -= OnDeath;
        }
    }

    void Update()
    {
        if (dying)
        {
            UpdateDeath();
            return;
        }

        transform.rotation = Quaternion.identity;

        if (casting || Time.time < castReleaseUntil)
        {
            float elapsed = casting ? Time.time - castStarted : 999f;
            int frame = casting
                ? Mathf.Clamp(Mathf.FloorToInt(elapsed / castFrameDuration), 0, FramesPerDirection - 1)
                : FramesPerDirection - 1;
            spriteRenderer.sprite = attackFrames[facing * FramesPerDirection + frame];
        }
        else if (body != null && body.linearVelocity.sqrMagnitude > 0.025f)
        {
            facing = DirectionIndex(body.linearVelocity);
            if (Time.time >= nextFrameTime)
            {
                idleFrame = (idleFrame + 1) % FramesPerDirection;
                nextFrameTime = Time.time + idleFrameDuration;
            }
            spriteRenderer.sprite = idleWalkFrames[facing * FramesPerDirection + idleFrame];
        }
        else
        {
            if (ai != null && ai.AimDirection.sqrMagnitude > 0.001f)
                facing = DirectionIndex(ai.AimDirection);
            if (Time.time >= nextFrameTime)
            {
                idleFrame = idleFrame == 0 ? 1 : 0;
                nextFrameTime = Time.time + idleFrameDuration * 1.5f;
            }
            spriteRenderer.sprite = idleWalkFrames[facing * FramesPerDirection + idleFrame];
        }

        spriteRenderer.color = Time.time < flashUntil ? Color.white : baseColor;
    }

    void OnAttackWindupStarted(Vector2 direction)
    {
        if (dying)
            return;
        facing = DirectionIndex(direction);
        casting = true;
        castStarted = Time.time;
    }

    void OnAttackWindupCancelled()
    {
        casting = false;
    }

    void OnAttackPerformed(Vector2 direction)
    {
        if (dying)
            return;
        facing = DirectionIndex(direction);
        casting = false;
        castReleaseUntil = Time.time + 0.16f;
        spriteRenderer.sprite = attackFrames[facing * FramesPerDirection + FramesPerDirection - 1];
        nextFrameTime = Time.time + 0.12f;
    }

    void OnHurt()
    {
        if (!dying)
            flashUntil = Time.time + 0.1f;
    }

    void OnDeath()
    {
        if (dying)
            return;

        dying = true;
        casting = false;
        deathStarted = Time.unscaledTime;
        transform.SetParent(null, true);
        transform.rotation = Quaternion.identity;
    }

    void UpdateDeath()
    {
        float elapsed = Time.unscaledTime - deathStarted;
        int frame = Mathf.Min(Mathf.FloorToInt(elapsed / deathFrameDuration), FramesPerDirection - 1);
        spriteRenderer.sprite = hitDeathFrames[facing * FramesPerDirection + frame];
        float fade = Mathf.Clamp01((elapsed - deathFrameDuration * FramesPerDirection) / 0.3f);
        spriteRenderer.color = new Color(baseColor.r, baseColor.g, baseColor.b, 1f - fade);
        if (fade >= 1f)
            Destroy(gameObject);
    }

    static int DirectionIndex(Vector2 direction)
    {
        if (Mathf.Abs(direction.x) > Mathf.Abs(direction.y))
            return direction.x >= 0f ? 1 : 3;
        return direction.y >= 0f ? 2 : 0;
    }
}
