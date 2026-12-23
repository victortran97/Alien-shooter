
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

    private EnemyState currentState;
    private float nextAttackTime;
    private bool attackWindupActive;
    private float attackResolveTime;
    private Vector2 pendingAttackDirection;

    private float targetAngle;
    private bool targetWarningLogged;

    public event System.Action<Vector2> AttackPerformed;
    public event System.Action<Vector2> AttackWindupStarted;
    public event System.Action AttackWindupCancelled;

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

        if (currentState == EnemyState.Chase)
        {
            Vector2 direction = EnemyNavigation.GetChaseDirection(
                rb.position,
                player.position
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
               EnemyNavigation.HasClearAttackLine(rb.position, player.position);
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
