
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
    [Tooltip("Danh sach loai enemy de spawn ngau nhien. Lap lai prefab de tang ti le spawn. Neu co, se uu tien hon enemyPrefab.")]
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
    [Tooltip("Khoang nghi sau khi ket thuc mot dot spawn.")]
    [SerializeField] private float spawnInterval = 2f;
    [SerializeField, Min(2)] private int enemiesPerWave = 6;
    [Tooltip("Do tre giua tung enemy trong cung mot dot.")]
    [SerializeField, Min(0.05f)] private float waveMemberInterval = 0.35f;
    [SerializeField] private int maxAliveEnemies = 10;

    private readonly List<EnemyHealth> aliveEnemies = new List<EnemyHealth>();
    private readonly List<Collider2D> overlapResults = new List<Collider2D>();
    private ContactFilter2D obstacleFilter;

    private float nextSpawnTime;
    private int spawnedInWave;
    private int currentWaveSize;
    private int firstSpawnSector;
    private int secondSpawnSector;
    private bool waveActive;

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
        aliveEnemies.AddRange(
            FindObjectsByType<EnemyHealth>(
                FindObjectsInactive.Exclude,
                FindObjectsSortMode.None
            )
        );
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
        enemiesPerWave = Mathf.Max(2, enemiesPerWave);
        waveMemberInterval = Mathf.Max(0.05f, waveMemberInterval);
        maxAliveEnemies = Mathf.Max(2, maxAliveEnemies);
    }

    private void Update()
    {
        if (Time.timeScale == 0f)
            return;

        if (GameManager.Instance != null && GameManager.Instance.IsGameOver)
            return;

        aliveEnemies.RemoveAll(enemy => enemy == null);

        if (waveActive)
        {
            SpawnNextWaveMember();
            return;
        }

        if (!autoSpawn)
            return;

        if (Time.time < nextSpawnTime)
            return;

        int freeSlots = maxAliveEnemies - aliveEnemies.Count;
        // Never start a one-enemy wave: it could only approach from one side.
        if (freeSlots < 2)
            return;

        BeginWave(Mathf.Min(enemiesPerWave, freeSlots));
    }

    public void SpawnEnemy()
    {
        if (waveActive)
            return;

        aliveEnemies.RemoveAll(enemy => enemy == null);
        int freeSlots = maxAliveEnemies - aliveEnemies.Count;
        if (freeSlots < 2)
            return;

        BeginWave(Mathf.Min(enemiesPerWave, freeSlots));
    }

    private void BeginWave(int waveSize)
    {
        currentWaveSize = Mathf.Max(2, waveSize);
        spawnedInWave = 0;
        firstSpawnSector = Random.Range(0, 8);

        // Pick a second sector at least 90 degrees away from the first one.
        int sectorOffset = Random.Range(2, 7);
        secondSpawnSector = (firstSpawnSector + sectorOffset) % 8;
        waveActive = true;

        SpawnNextWaveMember();
    }

    private void SpawnNextWaveMember()
    {
        if (Time.time < nextSpawnTime)
            return;

        if (spawnedInWave >= currentWaveSize)
        {
            waveActive = false;
            nextSpawnTime = Time.time + spawnInterval;
            return;
        }

        aliveEnemies.RemoveAll(enemy => enemy == null);
        if (aliveEnemies.Count >= maxAliveEnemies)
            return;

        // The first two enemies establish two distinct attack directions.
        // Remaining enemies alternate between those same directions.
        int sector = spawnedInWave % 2 == 0
            ? firstSpawnSector
            : secondSpawnSector;

        if (!TrySpawnEnemy(sector))
        {
            // Retry the same side after a short delay if the spawn area is blocked.
            nextSpawnTime = Time.time + waveMemberInterval;
            return;
        }

        spawnedInWave++;
        nextSpawnTime = Time.time + waveMemberInterval;
    }

    private bool TrySpawnEnemy(int sector)
    {
        GameObject prefab = PickEnemyPrefab();

        if (prefab == null)
            return false;

        if (!TryGetRandomSpawnPosition(sector, out Vector2 spawnPosition))
        {
            Debug.LogWarning("SpawnManager could not find a free spawn position.", this);
            return false;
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

        return true;
    }

    private bool TryGetRandomSpawnPosition(int sector, out Vector2 spawnPosition)
    {
        Vector2 playerPosition = PlayerHealth.Instance != null
            ? (Vector2)PlayerHealth.Instance.transform.position
            : Vector2.zero;

        for (int i = 0; i < maxPositionAttempts; i++)
        {
            Vector2 candidate;

            if (spawnAreaMode == SpawnAreaMode.AroundPlayer)
            {
                float sectorCenter = sector * 45f;
                float angle = (sectorCenter + Random.Range(-18f, 18f)) * Mathf.Deg2Rad;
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

                if (!IsInSpawnSector(candidate, playerPosition, sector))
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

    private static bool IsInSpawnSector(Vector2 candidate, Vector2 playerPosition, int sector)
    {
        Vector2 direction = candidate - playerPosition;
        if (direction.sqrMagnitude < 0.001f)
            return false;

        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        float sectorCenter = sector * 45f;
        return Mathf.Abs(Mathf.DeltaAngle(sectorCenter, angle)) <= 22.5f;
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
