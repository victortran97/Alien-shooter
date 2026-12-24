using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D), typeof(EnemyAI))]
public sealed class CoreBossCombat : MonoBehaviour
{
    [Header("Dash Attack")]
    [SerializeField, Min(0.1f)] private float dashCooldown = 3f;
    [SerializeField, Min(0.1f)] private float dashSpeed = 15f;
    [SerializeField, Min(0.05f)] private float dashDuration = 0.45f;
    [SerializeField, Min(0f)] private float dashDamage = 35f;
    [SerializeField, Min(0f)] private float dashMinDistance = 3f;
    [SerializeField, Min(0f)] private float dashMaxDistance = 12f;
    [SerializeField, Min(0f)] private float dashHitRadius = 1.7f;

    [Header("Fireball Ring")]
    [SerializeField, Min(0.1f)] private float fireballCooldown = 5f;
    [SerializeField, Min(0f)] private float fireballMinDistance = 9f;
    [SerializeField, Min(1)] private int fireballWaves = 5;
    [SerializeField, Min(1)] private int fireballsPerWave = 8;
    [SerializeField, Min(0.05f)] private float fireballWaveInterval = 0.28f;
    [SerializeField, Min(0.1f)] private float fireballSpeed = 6f;
    [SerializeField, Min(0f)] private float fireballDamage = 14f;
    [SerializeField, Min(0.1f)] private float fireballLifetime = 4f;
    [SerializeField, Min(0f)] private float fireballSpawnRadius = 1.55f;

    private Rigidbody2D body;
    private EnemyAI enemyAI;
    private PlayerHealth player;
    private float nextDashTime;
    private float nextFireballTime;
    private float dashEndTime;
    private bool dashActive;
    private bool dashHitApplied;
    private bool fireballVolleyActive;

    public bool IsDashActive => dashActive;
    public bool IsFireballVolleyActive => fireballVolleyActive;
    public event System.Action<Vector2> DashStarted;
    public event System.Action<Vector2> FireballVolleyStarted;

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        enemyAI = GetComponent<EnemyAI>();
    }

    private void Start()
    {
        nextDashTime = Time.time + 2f;
        nextFireballTime = Time.time + 1.5f;
    }

    private void OnValidate()
    {
        dashCooldown = Mathf.Max(0.1f, dashCooldown);
        dashSpeed = Mathf.Max(0.1f, dashSpeed);
        dashDuration = Mathf.Max(0.05f, dashDuration);
        dashDamage = Mathf.Max(0f, dashDamage);
        dashMinDistance = Mathf.Max(0f, dashMinDistance);
        dashMaxDistance = Mathf.Max(dashMinDistance, dashMaxDistance);
        dashHitRadius = Mathf.Max(0f, dashHitRadius);
        fireballCooldown = Mathf.Max(0.1f, fireballCooldown);
        fireballMinDistance = Mathf.Max(0f, fireballMinDistance);
        fireballWaves = Mathf.Max(1, fireballWaves);
        fireballsPerWave = Mathf.Max(1, fireballsPerWave);
        fireballWaveInterval = Mathf.Max(0.05f, fireballWaveInterval);
        fireballSpeed = Mathf.Max(0.1f, fireballSpeed);
        fireballDamage = Mathf.Max(0f, fireballDamage);
        fireballLifetime = Mathf.Max(0.1f, fireballLifetime);
        fireballSpawnRadius = Mathf.Max(0f, fireballSpawnRadius);
    }

    private void Update()
    {
        if (Time.timeScale == 0f || IsGameOver())
            return;

        if (player == null && PlayerHealth.Instance != null)
            player = PlayerHealth.Instance;

        if (player == null || player.IsDead || !player.gameObject.activeInHierarchy)
            return;

        if (dashActive && Time.time >= dashEndTime)
            FinishDash();

        Vector2 toPlayer = (Vector2)player.transform.position - body.position;
        float distance = toPlayer.magnitude;

        if (!dashActive && !fireballVolleyActive &&
            Time.time >= nextFireballTime && distance >= fireballMinDistance)
        {
            nextFireballTime = Time.time + fireballCooldown;
            fireballVolleyActive = true;
            FireballVolleyStarted?.Invoke(toPlayer.normalized);
            StartCoroutine(FireballVolley());
        }

        if (!dashActive && !fireballVolleyActive &&
            Time.time >= nextDashTime &&
            distance >= dashMinDistance && distance <= dashMaxDistance)
        {
            BeginDash(toPlayer);
        }
    }

    private void BeginDash(Vector2 toPlayer)
    {
        dashActive = true;
        dashHitApplied = false;
        dashEndTime = Time.time + dashDuration;
        nextDashTime = Time.time + dashCooldown;
        DashStarted?.Invoke(toPlayer.normalized);
        enemyAI.ForceMove(toPlayer, dashSpeed, dashDuration);
    }

    private void FinishDash()
    {
        dashActive = false;

        if (dashHitApplied || player == null || player.IsDead)
            return;

        float hitDistance = dashHitRadius + 0.5f;
        if (((Vector2)player.transform.position - body.position).sqrMagnitude <= hitDistance * hitDistance)
            ApplyDashDamage();
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        TryHitPlayerDuringDash(collision.collider);
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        TryHitPlayerDuringDash(collision.collider);
    }

    private void TryHitPlayerDuringDash(Collider2D other)
    {
        if (!dashActive || dashHitApplied)
            return;

        if (other.GetComponentInParent<PlayerHealth>() != null)
            ApplyDashDamage();
    }

    private void ApplyDashDamage()
    {
        if (dashHitApplied || player == null || player.IsDead)
            return;

        dashHitApplied = true;
        player.TakeDamage(Mathf.RoundToInt(dashDamage));
    }

    private IEnumerator FireballVolley()
    {
        for (int wave = 0; wave < fireballWaves; wave++)
        {
            if (IsGameOver() || player == null || player.IsDead)
            {
                fireballVolleyActive = false;
                yield break;
            }

            float rotationOffset = wave * (180f / fireballsPerWave) * 0.5f;
            for (int i = 0; i < fireballsPerWave; i++)
            {
                float angle = (360f * i / fireballsPerWave) + rotationOffset;
                Vector2 direction = new Vector2(
                    Mathf.Cos(angle * Mathf.Deg2Rad),
                    Mathf.Sin(angle * Mathf.Deg2Rad)
                );

                Vector2 spawnPosition = body.position + direction * fireballSpawnRadius;
                BossFireball.Launch(
                    spawnPosition,
                    direction,
                    fireballSpeed,
                    Mathf.RoundToInt(fireballDamage),
                    fireballLifetime,
                    GetComponentsInChildren<Collider2D>()
                );
            }

            if (wave + 1 < fireballWaves)
                yield return new WaitForSeconds(fireballWaveInterval);
        }

        fireballVolleyActive = false;
    }

    private static bool IsGameOver()
    {
        return GameManager.Instance != null && GameManager.Instance.IsGameOver;
    }
}
