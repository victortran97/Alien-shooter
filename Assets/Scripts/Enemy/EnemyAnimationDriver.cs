using UnityEngine;

/// <summary>
/// Bridges the existing EnemyAI / EnemyHealth gameplay components to the Animator.
/// Animator parameters: IsMoving (Bool), IsAttacking (Trigger), IsHurt (Trigger), IsDead (Bool).
/// </summary>
[RequireComponent(typeof(Animator))]
public class EnemyAnimationDriver : MonoBehaviour
{
    private static readonly int IsMovingParam = Animator.StringToHash("IsMoving");
    private static readonly int IsAttackingParam = Animator.StringToHash("IsAttacking");
    private static readonly int IsHurtParam = Animator.StringToHash("IsHurt");
    private static readonly int IsDeadParam = Animator.StringToHash("IsDead");

    private Animator animator;
    private EnemyAI enemyAI;
    private EnemyHealth enemyHealth;
    private Rigidbody2D rb;
    private bool isDead;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        enemyAI = GetComponent<EnemyAI>();
        enemyHealth = GetComponent<EnemyHealth>();
        rb = GetComponent<Rigidbody2D>();
    }

    private void OnEnable()
    {
        if (enemyAI != null)
            enemyAI.AttackPerformed += HandleAttackPerformed;

        if (enemyHealth != null)
        {
            enemyHealth.Damaged += HandleDamaged;
            enemyHealth.Died += HandleDied;
        }
    }

    private void OnDisable()
    {
        if (enemyAI != null)
            enemyAI.AttackPerformed -= HandleAttackPerformed;

        if (enemyHealth != null)
        {
            enemyHealth.Damaged -= HandleDamaged;
            enemyHealth.Died -= HandleDied;
        }
    }

    private void Update()
    {
        if (isDead || animator == null)
            return;

        animator.SetBool(IsMovingParam, enemyAI != null && enemyAI.IsMoving);
    }

    private void HandleAttackPerformed()
    {
        if (isDead || animator == null)
            return;

        animator.SetTrigger(IsAttackingParam);
    }

    private void HandleDamaged()
    {
        if (isDead || animator == null)
            return;

        animator.SetTrigger(IsHurtParam);
    }

    private void HandleDied()
    {
        if (isDead)
            return;

        isDead = true;

        if (animator != null)
        {
            animator.SetBool(IsMovingParam, false);
            animator.SetBool(IsDeadParam, true);
        }

        // Stop movement and AI while the death animation plays out.
        if (enemyAI != null)
            enemyAI.enabled = false;

        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
        }
    }
}
