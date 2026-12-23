using UnityEngine;

[RequireComponent(typeof(Animator))]
public sealed class CreatureVisual : MonoBehaviour
{
    static readonly int Moving = Animator.StringToHash("IsMoving");
    static readonly int Facing = Animator.StringToHash("Facing");
    static readonly int Attack = Animator.StringToHash("Base Layer.Attack");
    static readonly int Hit = Animator.StringToHash("Base Layer.Hit");
    static readonly int Death = Animator.StringToHash("Base Layer.Death");
    Rigidbody2D body;
    Animator animator;
    EnemyAI ai;
    EnemyHealth health;
    bool dying;

    void Awake()
    {
        body = GetComponentInParent<Rigidbody2D>();
        animator = GetComponent<Animator>();
        ai = GetComponentInParent<EnemyAI>();
        health = GetComponentInParent<EnemyHealth>();
    }

    void OnEnable()
    {
        if (dying) return;
        ai.AttackPerformed += OnAttack;
        health.Hurt += OnHit;
        health.Died += OnDeath;
    }

    void OnDisable()
    {
        if (ai != null) ai.AttackPerformed -= OnAttack;
        if (health == null) return;
        health.Hurt -= OnHit;
        health.Died -= OnDeath;
    }

    void OnAttack(Vector2 direction)
    {
        if (dying) return;
        Face(direction);
        animator.Play(Attack, 0, 0f);
    }

    void OnHit()
    {
        if (!dying) animator.Play(Hit, 0, 0f);
    }

    void OnDeath()
    {
        // Only the artwork survives the gameplay object's destruction.
        dying = true;
        transform.SetParent(null, true);
        transform.rotation = Quaternion.identity;
        animator.Play(Death, 0, 0f);
    }

    void Update()
    {
        if (dying) return;
        Vector2 velocity = body.linearVelocity;
        bool moving = velocity.sqrMagnitude > 0.0001f;
        animator.SetBool(Moving, moving);
        if (moving && animator.GetCurrentAnimatorStateInfo(0).fullPathHash != Attack)
            Face(velocity);
    }

    void Face(Vector2 velocity)
    {
        if (velocity.sqrMagnitude < 0.0001f) return;
        // Exact blend tree thresholds: Down, Right, Up, Left.
        int facing = Mathf.Abs(velocity.x) > Mathf.Abs(velocity.y)
            ? (velocity.x > 0 ? 1 : 3)
            : (velocity.y > 0 ? 2 : 0);
        animator.SetFloat(Facing, facing);
    }

    void LateUpdate()
    {
        // The AI rotates the physics body. Only the artwork stays upright.
        transform.rotation = Quaternion.identity;
        if (!dying) return;
        var state = animator.GetCurrentAnimatorStateInfo(0);
        if (state.fullPathHash == Death && state.normalizedTime >= 1f)
            Destroy(gameObject);
    }
}
