
using System;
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

    [Header("Detection")]
    [SerializeField] private Transform player;
    [SerializeField] private float detectionRange = 8f;
    [SerializeField] private float loseTargetRange = 10f;
    [SerializeField] private float attackRange = 1.2f;

    [Header("Movement")]
    [SerializeField] private float moveSpeed = 3f;

    [Header("Attack")]
    [SerializeField] private int attackDamage = 10;
    [SerializeField] private float attackCooldown = 1f;

    private Rigidbody2D rb;
    private PlayerHealth playerHealth;

    private EnemyState currentState;
    private float nextAttackTime;

    private float targetAngle;
    private bool targetWarningLogged;

    /// <summary>Raised each time the enemy actually deals an attack hit.</summary>
    public event Action AttackPerformed;

    /// <summary>True while the enemy is chasing (and therefore moving).</summary>
    public bool IsMoving => currentState == EnemyState.Chase;

    /// <summary>True while the enemy is within attack range of its target.</summary>
    public bool IsAttacking => currentState == EnemyState.Attack;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
    }

    private void Start()
    {
        TryResolveTarget();
    }

    private void OnValidate()
    {
        detectionRange = Mathf.Max(0f, detectionRange);
        loseTargetRange = Mathf.Max(detectionRange, loseTargetRange);
        attackRange = Mathf.Max(0f, attackRange);
        moveSpeed = Mathf.Max(0f, moveSpeed);
        attackCooldown = Mathf.Max(0f, attackCooldown);
    }

    private void Update()
    {
        if (IsGameOver() || !HasLivingTarget())
        {
            currentState = EnemyState.Idle;
            return;
        }

        Vector2 toPlayer = (Vector2)player.position - rb.position;
        float sqrDistance = toPlayer.sqrMagnitude;

        switch (currentState)
        {
            case EnemyState.Idle:
                if (sqrDistance <= detectionRange * detectionRange)
                {
                    currentState = EnemyState.Chase;
                    UpdateTargetAngle(toPlayer);
                }
                break;

            case EnemyState.Chase:
                UpdateTargetAngle(toPlayer);

                if (sqrDistance <= attackRange * attackRange)
                {
                    currentState = EnemyState.Attack;
                }
                else if (sqrDistance > loseTargetRange * loseTargetRange)
                {
                    currentState = EnemyState.Idle;
                }
                break;

            case EnemyState.Attack:
                UpdateTargetAngle(toPlayer);

                if (sqrDistance > attackRange * attackRange)
                {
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

        if (currentState == EnemyState.Chase)
        {
            Vector2 direction = (
                (Vector2)player.position - rb.position
            ).normalized;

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

    private void Attack()
    {
        if (Time.time < nextAttackTime)
            return;

        if (playerHealth != null)
        {
            playerHealth.TakeDamage(attackDamage);
        }

        nextAttackTime = Time.time + attackCooldown;
        AttackPerformed?.Invoke();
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
