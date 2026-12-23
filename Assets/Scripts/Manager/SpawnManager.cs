
using System.Collections.Generic;
using UnityEngine;

public class SpawnManager : MonoBehaviour
{
    private enum SpawnAreaMode
    {
        AroundPlayer,
        FixedArea
    }

    [Header("References")]
    [SerializeField] private GameObject enemyPrefab;
    [Tooltip("Danh sach loai enemy de spawn ngau nhien. Neu co, se uu tien hon enemyPrefab.")]
    [SerializeField] private GameObject[] enemyPrefabs;

    [Header("Spawn Area")]
    [SerializeField] private SpawnAreaMode spawnAreaMode = SpawnAreaMode.AroundPlayer;

    [Tooltip("Around Player: khoang cach nho nhat tu Player.")]
    [SerializeField] private float minSpawnDistance = 12f;

    [Tooltip("Around Player: khoang cach lon nhat tu Player.")]
    [SerializeField] private float maxSpawnDistance = 18f;

    [Tooltip("Fixed Area: tam vung spawn.")]
    [SerializeField] private Vector2 fixedAreaCenter = Vector2.zero;

    [Tooltip("Fixed Area: kich thuoc vung spawn (rong x cao).")]
    [SerializeField] private Vector2 fixedAreaSize = new Vector2(40f, 24f);

    [Header("Spawn Rules")]
    [Tooltip("Khong spawn qua gan Player.")]
    [SerializeField] private float minDistanceFromPlayer = 7f;

    [Tooltip("Ban kinh kiem tra vat can tai vi tri spawn.")]
    [SerializeField] private float obstacleCheckRadius = 0.6f;

    [SerializeField] private int maxPositionAttempts = 30;

    [Header("Auto Spawn")]
    [SerializeField] private bool autoSpawn = true;
    [SerializeField] private float startDelay = 1f;
    [SerializeField] private float spawnInterval = 2f;
    [SerializeField] private int maxAliveEnemies = 10;

    private readonly List<EnemyHealth> aliveEnemies = new List<EnemyHealth>();
    private readonly List<Collider2D> overlapResults = new List<Collider2D>();
    private ContactFilter2D obstacleFilter;

    private float nextSpawnTime;

    private void Awake()
    {
        if (enemyPrefab == null && !HasAnyEnemyPrefab())
        {
            Debug.LogError("SpawnManager is missing an enemy prefab.", this);
        }

        obstacleFilter = new ContactFilter2D();
        obstacleFilter.SetLayerMask(Physics2D.AllLayers);
        obstacleFilter.useTriggers = false;
    }

    private void Start()
    {
        nextSpawnTime = Time.time + startDelay;
    }

    private void OnValidate()
    {
        minSpawnDistance = Mathf.Max(0f, minSpawnDistance);
        maxSpawnDistance = Mathf.Max(minSpawnDistance, maxSpawnDistance);
        fixedAreaSize = new Vector2(
            Mathf.Max(0f, fixedAreaSize.x),
            Mathf.Max(0f, fixedAreaSize.y)
        );
        minDistanceFromPlayer = Mathf.Max(0f, minDistanceFromPlayer);
        obstacleCheckRadius = Mathf.Max(0f, obstacleCheckRadius);
        maxPositionAttempts = Mathf.Max(1, maxPositionAttempts);
        startDelay = Mathf.Max(0f, startDelay);
        spawnInterval = Mathf.Max(0.05f, spawnInterval);
        maxAliveEnemies = Mathf.Max(1, maxAliveEnemies);
    }

    private void Update()
    {
        if (!autoSpawn || Time.timeScale == 0f)
            return;

        if (GameManager.Instance != null && GameManager.Instance.IsGameOver)
            return;

        if (Time.time < nextSpawnTime)
            return;

        nextSpawnTime = Time.time + spawnInterval;

        if (HasReachedEnemyLimit())
            return;

        SpawnEnemy();
    }

    public void SpawnEnemy()
    {
        GameObject prefab = PickEnemyPrefab();

        if (prefab == null)
            return;

        if (!TryGetRandomSpawnPosition(out Vector2 spawnPosition))
        {
            Debug.LogWarning("SpawnManager could not find a free spawn position.", this);
            return;
        }

        GameObject spawnedEnemy = Instantiate(
            prefab,
            new Vector3(spawnPosition.x, spawnPosition.y, 0f),
            Quaternion.identity
        );

        EnemyHealth enemyHealth = spawnedEnemy.GetComponent<EnemyHealth>();

        if (enemyHealth != null)
        {
            aliveEnemies.Add(enemyHealth);
        }
    }

    private bool TryGetRandomSpawnPosition(out Vector2 spawnPosition)
    {
        Vector2 playerPosition = PlayerHealth.Instance != null
            ? (Vector2)PlayerHealth.Instance.transform.position
            : Vector2.zero;

        for (int i = 0; i < maxPositionAttempts; i++)
        {
            Vector2 candidate;

            if (spawnAreaMode == SpawnAreaMode.AroundPlayer)
            {
                float angle = Random.Range(0f, Mathf.PI * 2f);
                float distance = Random.Range(minSpawnDistance, maxSpawnDistance);

                candidate = playerPosition + new Vector2(
                    Mathf.Cos(angle),
                    Mathf.Sin(angle)
                ) * distance;
            }
            else
            {
                candidate = fixedAreaCenter + new Vector2(
                    Random.Range(-fixedAreaSize.x * 0.5f, fixedAreaSize.x * 0.5f),
                    Random.Range(-fixedAreaSize.y * 0.5f, fixedAreaSize.y * 0.5f)
                );

                if (Vector2.Distance(candidate, playerPosition) < minDistanceFromPlayer)
                    continue;
            }

            if (IsSpawnPositionFree(candidate))
            {
                spawnPosition = candidate;
                return true;
            }
        }

        spawnPosition = default;
        return false;
    }

    private bool IsSpawnPositionFree(Vector2 position)
    {
        overlapResults.Clear();

        Physics2D.OverlapCircle(
            position,
            obstacleCheckRadius,
            obstacleFilter,
            overlapResults
        );

        foreach (Collider2D hit in overlapResults)
        {
            if (hit == null || hit.isTrigger)
                continue;

            if (hit.GetComponentInParent<PlayerHealth>() != null)
                continue;

            if (hit.GetComponentInParent<EnemyHealth>() != null)
                continue;

            return false;
        }

        return true;
    }

    private GameObject PickEnemyPrefab()
    {
        if (enemyPrefabs != null && enemyPrefabs.Length > 0)
        {
            int startIndex = Random.Range(0, enemyPrefabs.Length);

            for (int i = 0; i < enemyPrefabs.Length; i++)
            {
                GameObject candidate = enemyPrefabs[(startIndex + i) % enemyPrefabs.Length];

                if (candidate != null)
                    return candidate;
            }
        }

        return enemyPrefab;
    }

    private bool HasAnyEnemyPrefab()
    {
        if (enemyPrefabs == null)
            return false;

        for (int i = 0; i < enemyPrefabs.Length; i++)
        {
            if (enemyPrefabs[i] != null)
                return true;
        }

        return false;
    }

    private bool HasReachedEnemyLimit()
    {
        aliveEnemies.RemoveAll(enemy => enemy == null);

        return aliveEnemies.Count >= maxAliveEnemies;
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        if (spawnAreaMode == SpawnAreaMode.AroundPlayer)
        {
            PlayerHealth player = PlayerHealth.Instance != null
                ? PlayerHealth.Instance
                : FindAnyObjectByType<PlayerHealth>();

            if (player == null)
                return;

            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(player.transform.position, minSpawnDistance);

            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(player.transform.position, maxSpawnDistance);
        }
        else
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireCube(fixedAreaCenter, fixedAreaSize);
        }
    }
#endif
}
