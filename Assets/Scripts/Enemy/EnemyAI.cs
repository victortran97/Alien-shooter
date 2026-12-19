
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

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
    }

    private void Start()
    {
        if (player != null)
        {
            playerHealth = player.GetComponent<PlayerHealth>();
        }
    }

    private void Update()
    {
        if (player == null)
            return;

        float distance = Vector2.Distance(
            transform.position,
            player.position
        );

        Vector2 direction = (Vector2)(player.position - transform.position);

        if (direction.sqrMagnitude > 0.001f)
        {
            targetAngle = Mathf.Atan2(
                direction.y,
                direction.x
            ) * Mathf.Rad2Deg;
        }

        switch (currentState)
        {
            case EnemyState.Idle:
                if (distance <= detectionRange)
                {
                    currentState = EnemyState.Chase;
                }
                break;

            case EnemyState.Chase:
                if (distance <= attackRange)
                {
                    currentState = EnemyState.Attack;
                }
                break;

            case EnemyState.Attack:
                if (distance > attackRange)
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
        if (player == null)
            return;

        if (currentState == EnemyState.Chase)
        {
            Vector2 direction = (
                (Vector2)player.position - rb.position
            ).normalized;

            rb.linearVelocity = direction * moveSpeed;
        }
        else
        {
            rb.linearVelocity = Vector2.zero;
        }

        rb.MoveRotation(targetAngle);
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
    }
}
