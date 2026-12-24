
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public class EnemyAI : MonoBehaviour
{
    private enum EnemyState
    {
        Idle,
        Chase,
        Attack
    }

    [Header("Target")]
    [SerializeField] private Transform player;
    [SerializeField] private float attackRange = 1.2f;

    [Header("Movement")]
    [SerializeField] private float moveSpeed = 5f;

    [Header("Attack")]
    [SerializeField] private int attackDamage = 10;
    [SerializeField] private float attackCooldown = 1f;
    [SerializeField, Min(0f)] private float attackWindup;

    private Rigidbody2D rb;
    private PlayerHealth playerHealth;
    private Collider2D bodyCollider;
    private readonly List<Collider2D> wallContacts = new List<Collider2D>(4);
    private Vector2 wallEscapeTarget;
    private bool hasWallEscapeTarget;

    private EnemyState currentState;
    private float nextAttackTime;
    private bool attackWindupActive;
    private float attackResolveTime;
    private Vector2 pendingAttackDirection;

    private float targetAngle;
    private bool targetWarningLogged;
    private bool forcedMoveActive;
    private Vector2 forcedMoveDirection;
    private float forcedMoveSpeed;
    private float forcedMoveEndTime;

    public event System.Action<Vector2> AttackPerformed;
    public event System.Action<Vector2> AttackWindupStarted;
    public event System.Action AttackWindupCancelled;
    public bool IsForcedMoveActive => forcedMoveActive && Time.time < forcedMoveEndTime;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        bodyCollider = GetComponent<Collider2D>();
        if (bodyCollider != null)
            EnemyNavigation.RegisterAgentClearance(
                this,
                Mathf.Max(bodyCollider.bounds.extents.x, bodyCollider.bounds.extents.y));
    }

    private void OnDestroy()
    {
        EnemyNavigation.UnregisterAgentClearance(this);
    }

    private void Start()
    {
        TryResolveTarget();
    }

    private void OnValidate()
    {
        attackRange = Mathf.Max(0f, attackRange);
        moveSpeed = Mathf.Max(0f, moveSpeed);
        attackCooldown = Mathf.Max(0f, attackCooldown);
        attackWindup = Mathf.Max(0f, attackWindup);
    }

    private void Update()
    {
        if (Time.timeScale == 0f) return;
        if (IsGameOver() || !HasLivingTarget())
        {
            currentState = EnemyState.Idle;
            CancelAttackWindup();
            return;
        }

        Vector2 toPlayer = (Vector2)player.position - rb.position;
        float sqrDistance = toPlayer.sqrMagnitude;

        if (HasBlockingWallContact(player.position))
        {
            CancelAttackWindup();
            currentState = EnemyState.Chase;
            UpdateTargetAngle(toPlayer);
            return;
        }

        switch (currentState)
        {
            case EnemyState.Idle:
            case EnemyState.Chase:
                UpdateTargetAngle(toPlayer);

                currentState = CanAttack(sqrDistance)
                    ? EnemyState.Attack
                    : EnemyState.Chase;
                break;

            case EnemyState.Attack:
                UpdateTargetAngle(toPlayer);

                if (!CanAttack(sqrDistance))
                {
                    CancelAttackWindup();
                    currentState = EnemyState.Chase;
                }
                else
                {
                    Attack();
                }
                break;
        }
    }

    private void FixedUpdate()
    {
        if (IsGameOver() || !HasLivingTarget())
        {
            currentState = EnemyState.Idle;
            rb.linearVelocity = Vector2.zero;
            return;
        }

        if (HasBlockingWallContact(player.position))
        {
            forcedMoveActive = false;
            if (!hasWallEscapeTarget)
            {
                hasWallEscapeTarget = EnemyNavigation.TryGetEscapeTarget(
                    rb.position,
                    player.position,
                    GetBodyHalfExtents(),
                    out wallEscapeTarget);
            }

            Vector2 toEscapeTarget = hasWallEscapeTarget
                ? wallEscapeTarget - rb.position
                : Vector2.zero;
            Vector2 escapeDirection = toEscapeTarget.sqrMagnitude > 0.04f
                ? toEscapeTarget.normalized
                : Vector2.zero;
            rb.linearVelocity = escapeDirection * Mathf.Min(moveSpeed, 2f);
            if (escapeDirection.sqrMagnitude > 0.001f)
                UpdateTargetAngle(escapeDirection);
            rb.MoveRotation(targetAngle);
            return;
        }

        if (forcedMoveActive)
        {
            if (Time.time >= forcedMoveEndTime)
            {
                forcedMoveActive = false;
            }
            else
            {
                rb.linearVelocity = forcedMoveDirection * forcedMoveSpeed;
                rb.MoveRotation(targetAngle);
                return;
            }
        }

        if (currentState == EnemyState.Chase)
        {
            Vector2 direction = EnemyNavigation.GetChaseDirection(
                rb.position,
                player.position,
                this
            );

            UpdateTargetAngle(direction);
            rb.linearVelocity = direction * moveSpeed;
            rb.MoveRotation(targetAngle);
        }
        else
        {
            rb.linearVelocity = Vector2.zero;

            if (currentState == EnemyState.Attack)
            {
                rb.MoveRotation(targetAngle);
            }
        }
    }

    public void ForceMove(Vector2 direction, float speed, float duration)
    {
        if (direction.sqrMagnitude < 0.001f || speed <= 0f || duration <= 0f)
            return;

        CancelAttackWindup();
        forcedMoveDirection = direction.normalized;
        forcedMoveSpeed = speed;
        forcedMoveEndTime = Time.time + duration;
        forcedMoveActive = true;
        currentState = EnemyState.Chase;
        UpdateTargetAngle(forcedMoveDirection);
        AttackPerformed?.Invoke(forcedMoveDirection);
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        TrackWallContact(collision.collider);
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        TrackWallContact(collision.collider);
    }

    private void OnCollisionExit2D(Collision2D collision)
    {
        wallContacts.Remove(collision.collider);
        if (wallContacts.Count == 0)
            hasWallEscapeTarget = false;
    }

    private void TrackWallContact(Collider2D other)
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

    private bool HasBlockingWallContact(Vector2 playerPosition)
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

            if (EnemyNavigation.IsColliderBlockingPath(contact, rb.position, playerPosition))
                hasBlockingContact = true;
        }

        if (!hasBlockingContact)
            hasWallEscapeTarget = false;
        return hasBlockingContact;
    }

    private Vector2 GetBodyHalfExtents()
    {
        return bodyCollider != null
            ? bodyCollider.bounds.extents
            : Vector2.one * 0.5f;
    }

    private void UpdateTargetAngle(Vector2 direction)
    {
        if (direction.sqrMagnitude > 0.001f)
        {
            targetAngle = Mathf.Atan2(
                direction.y,
                direction.x
            ) * Mathf.Rad2Deg;
        }
    }

    private bool CanAttack(float sqrDistance)
    {
        return sqrDistance <= attackRange * attackRange &&
               EnemyNavigation.HasClearAttackLine(rb.position, player.position) &&
               !EnemyNavigation.HasEnemyBlockingPath(this, rb.position, player.position);
    }

    private void Attack()
    {
        if (attackWindupActive)
        {
            if (Time.time >= attackResolveTime)
                PerformAttack(pendingAttackDirection);
            return;
        }

        if (Time.time < nextAttackTime)
            return;

        Vector2 direction = new Vector2(
            player.position.x - rb.position.x,
            player.position.y - rb.position.y
        );
        if (attackWindup > 0f)
        {
            attackWindupActive = true;
            pendingAttackDirection = direction.normalized;
            attackResolveTime = Time.time + attackWindup;
            nextAttackTime = attackResolveTime + attackCooldown;
            AttackWindupStarted?.Invoke(pendingAttackDirection);
            return;
        }

        PerformAttack(direction);
        nextAttackTime = Time.time + attackCooldown;
    }

    private void PerformAttack(Vector2 direction)
    {
        attackWindupActive = false;
        if (playerHealth == null || IsGameOver() || playerHealth.IsDead)
            return;

        direction = new Vector2(
            player.position.x - rb.position.x,
            player.position.y - rb.position.y
        );
        playerHealth.TakeDamage(attackDamage);
        AttackPerformed?.Invoke(direction);
    }

    private void CancelAttackWindup()
    {
        if (!attackWindupActive)
            return;

        attackWindupActive = false;
        AttackWindupCancelled?.Invoke();
    }

    private bool TryResolveTarget()
    {
        if (player == null && PlayerHealth.Instance != null)
        {
            player = PlayerHealth.Instance.transform;
        }

        if (player != null)
        {
            playerHealth = player.GetComponent<PlayerHealth>();
        }

        bool resolved = player != null && playerHealth != null;

        if (resolved)
        {
            targetWarningLogged = false;
        }
        else if (!targetWarningLogged)
        {
            targetWarningLogged = true;

            Debug.LogWarning(
                "EnemyAI could not find a PlayerHealth target. " +
                "Make sure the Player exists and has a PlayerHealth component.",
                this
            );
        }

        return resolved;
    }

    private bool HasLivingTarget()
    {
        if (player == null || playerHealth == null)
        {
            if (!TryResolveTarget())
                return false;
        }

        if (playerHealth.IsDead || !player.gameObject.activeInHierarchy)
        {
            // Drop the stale reference so a respawned Player can be acquired later.
            player = null;
            playerHealth = null;
            return false;
        }

        return true;
    }

    private static bool IsGameOver()
    {
        return GameManager.Instance != null && GameManager.Instance.IsGameOver;
    }
}
