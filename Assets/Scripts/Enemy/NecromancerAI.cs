using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D), typeof(EnemyHealth))]
public sealed class NecromancerAI : MonoBehaviour
{
    [Header("Targeting")]
    [SerializeField] Transform player;
    [SerializeField, Min(0.5f)] float preferredRange = 5.5f;
    [SerializeField, Min(1f)] float maximumRange = 9f;
    [SerializeField, Min(0f)] float minimumRange = 3.2f;
    [SerializeField, Min(0f)] float moveSpeed = 2.8f;

    [Header("Ranged attack")]
    [SerializeField] GameObject projectilePrefab;
    [SerializeField, Min(0f)] int projectileDamage = 10;
    [SerializeField, Min(0.1f)] float projectileSpeed = 5.5f;
    [SerializeField, Min(0.05f)] float attackCooldown = 1.8f;
    [SerializeField, Min(0f)] float windupDuration = 0.55f;

    Rigidbody2D body;
    Collider2D bodyCollider;
    PlayerHealth targetHealth;
    readonly List<Collider2D> wallContacts = new List<Collider2D>(4);
    Vector2 wallEscapeTarget;
    bool hasWallEscapeTarget;
    float targetAngle;
    float nextAttackTime;
    float fireAt;
    bool windingUp;
    bool warningLogged;

    public event System.Action<Vector2> AttackWindupStarted;
    public event System.Action AttackWindupCancelled;
    public event System.Action<Vector2> AttackPerformed;

    public float WindupDuration => windupDuration;
    public Vector2 AimDirection => new Vector2(
        Mathf.Cos(targetAngle * Mathf.Deg2Rad),
        Mathf.Sin(targetAngle * Mathf.Deg2Rad));
    public bool IsWindingUp => windingUp;

    void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        bodyCollider = GetComponent<Collider2D>();
        if (bodyCollider != null)
            EnemyNavigation.RegisterAgentClearance(
                this,
                Mathf.Max(bodyCollider.bounds.extents.x, bodyCollider.bounds.extents.y));
    }

    void OnDestroy()
    {
        EnemyNavigation.UnregisterAgentClearance(this);
    }

    void Start()
    {
        ResolveTarget();
        nextAttackTime = Time.time + Random.Range(0.2f, 0.8f);
    }

    void OnValidate()
    {
        minimumRange = Mathf.Max(0f, minimumRange);
        preferredRange = Mathf.Max(minimumRange + 0.1f, preferredRange);
        maximumRange = Mathf.Max(preferredRange + 0.1f, maximumRange);
        moveSpeed = Mathf.Max(0f, moveSpeed);
        projectileSpeed = Mathf.Max(0.1f, projectileSpeed);
        attackCooldown = Mathf.Max(0.05f, attackCooldown);
        windupDuration = Mathf.Max(0f, windupDuration);
    }

    void Update()
    {
        if (Time.timeScale == 0f)
            return;

        if (GameManager.Instance != null && GameManager.Instance.IsGameOver)
        {
            CancelWindup();
            return;
        }

        if (!HasLivingTarget())
        {
            CancelWindup();
            return;
        }

        Vector2 delta = (Vector2)player.position - body.position;
        float distance = delta.magnitude;
        if (delta.sqrMagnitude > 0.0001f)
            targetAngle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;

        if (HasBlockingWallContact(player.position))
        {
            CancelWindup();
            return;
        }

        bool enemyBlocksPath = EnemyNavigation.HasEnemyBlockingPath(
            this,
            body.position,
            player.position);
        bool canSeeTarget = distance <= maximumRange &&
                            EnemyNavigation.HasClearAttackLine(body.position, player.position) &&
                            !enemyBlocksPath;

        if (windingUp)
        {
            if (!canSeeTarget || distance < minimumRange * 0.75f)
            {
                CancelWindup();
                return;
            }

            if (Time.time >= fireAt)
                FireAtTarget();
            return;
        }

        if (canSeeTarget && distance >= minimumRange && Time.time >= nextAttackTime)
        {
            windingUp = true;
            fireAt = Time.time + windupDuration;
            nextAttackTime = fireAt + attackCooldown;
            AttackWindupStarted?.Invoke(delta.normalized);
        }
    }

    void FixedUpdate()
    {
        if (!HasLivingTarget() ||
            (GameManager.Instance != null && GameManager.Instance.IsGameOver))
        {
            body.linearVelocity = Vector2.zero;
            return;
        }

        if (HasBlockingWallContact(player.position))
        {
            CancelWindup();
            if (!hasWallEscapeTarget)
            {
                hasWallEscapeTarget = EnemyNavigation.TryGetEscapeTarget(
                    body.position,
                    player.position,
                    GetBodyHalfExtents(),
                    out wallEscapeTarget);
            }

            Vector2 toEscapeTarget = hasWallEscapeTarget
                ? wallEscapeTarget - body.position
                : Vector2.zero;
            Vector2 escapeDirection = toEscapeTarget.sqrMagnitude > 0.04f
                ? toEscapeTarget.normalized
                : Vector2.zero;
            body.linearVelocity = escapeDirection * Mathf.Min(moveSpeed, 2f);
            if (escapeDirection.sqrMagnitude > 0.001f)
                targetAngle = Mathf.Atan2(escapeDirection.y, escapeDirection.x) * Mathf.Rad2Deg;
            body.MoveRotation(targetAngle);
            return;
        }

        Vector2 delta = (Vector2)player.position - body.position;
        float distance = delta.magnitude;
        bool clear = EnemyNavigation.HasClearAttackLine(body.position, player.position);
        bool enemyBlocksPath = EnemyNavigation.HasEnemyBlockingPath(
            this,
            body.position,
            player.position);

        if (windingUp)
        {
            body.linearVelocity = Vector2.zero;
        }
        else if (distance > preferredRange + 0.45f || !clear || enemyBlocksPath)
        {
            Vector2 direction = EnemyNavigation.GetChaseDirection(
                body.position,
                player.position,
                this);
            body.linearVelocity = direction * moveSpeed;
        }
        else if (distance < minimumRange)
        {
            body.linearVelocity = delta.sqrMagnitude > 0.0001f
                ? -delta.normalized * moveSpeed
                : Vector2.zero;
        }
        else
        {
            body.linearVelocity = Vector2.zero;
        }

        body.MoveRotation(targetAngle);
    }

    void OnCollisionEnter2D(Collision2D collision)
    {
        TrackWallContact(collision.collider);
    }

    void OnCollisionStay2D(Collision2D collision)
    {
        TrackWallContact(collision.collider);
    }

    void OnCollisionExit2D(Collision2D collision)
    {
        wallContacts.Remove(collision.collider);
        if (wallContacts.Count == 0)
            hasWallEscapeTarget = false;
    }

    void TrackWallContact(Collider2D other)
    {
        if (other == null || other.isTrigger ||
            other.GetComponentInParent<EnemyHealth>() != null ||
            other.GetComponentInParent<PlayerHealth>() != null)
            return;

        if (!wallContacts.Contains(other))
        {
            wallContacts.Add(other);
            hasWallEscapeTarget = false;
        }
    }

    bool HasBlockingWallContact(Vector2 playerPosition)
    {
        bool hasBlockingContact = false;

        for (int i = wallContacts.Count - 1; i >= 0; i--)
        {
            Collider2D contact = wallContacts[i];
            if (contact == null || !contact.enabled || !contact.gameObject.activeInHierarchy)
            {
                wallContacts.RemoveAt(i);
                continue;
            }

            if (EnemyNavigation.IsColliderBlockingPath(contact, body.position, playerPosition))
                hasBlockingContact = true;
        }

        if (!hasBlockingContact)
            hasWallEscapeTarget = false;
        return hasBlockingContact;
    }

    Vector2 GetBodyHalfExtents()
    {
        return bodyCollider != null
            ? bodyCollider.bounds.extents
            : Vector2.one * 0.5f;
    }

    void FireAtTarget()
    {
        windingUp = false;
        if (!HasLivingTarget() || projectilePrefab == null)
            return;

        Vector2 direction = ((Vector2)player.position - body.position).normalized;
        if (direction.sqrMagnitude < 0.001f)
            return;

        targetAngle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        Vector2 spawnPosition = body.position + direction * 0.52f;
        GameObject projectile = Instantiate(
            projectilePrefab,
            spawnPosition,
            Quaternion.FromToRotation(Vector3.right, direction));

        var spell = projectile.GetComponent<NecromancerProjectile>();
        if (spell != null)
            spell.Initialize(direction, projectileDamage, projectileSpeed);

        AttackPerformed?.Invoke(direction);
    }

    void CancelWindup()
    {
        if (!windingUp)
            return;
        windingUp = false;
        nextAttackTime = Mathf.Max(nextAttackTime, Time.time + 0.25f);
        AttackWindupCancelled?.Invoke();
    }

    bool ResolveTarget()
    {
        if (player == null && PlayerHealth.Instance != null)
            player = PlayerHealth.Instance.transform;

        targetHealth = player != null ? player.GetComponent<PlayerHealth>() : null;
        bool found = player != null && targetHealth != null;
        if (found)
        {
            warningLogged = false;
        }
        else if (!warningLogged)
        {
            warningLogged = true;
            Debug.LogWarning($"{name}: Necromancer could not find a living PlayerHealth target.", this);
        }
        return found;
    }

    bool HasLivingTarget()
    {
        if (player == null || targetHealth == null)
        {
            if (!ResolveTarget())
                return false;
        }

        if (targetHealth.IsDead || !player.gameObject.activeInHierarchy)
        {
            player = null;
            targetHealth = null;
            return false;
        }

        return true;
    }
}
