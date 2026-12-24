using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace AlienCampaign
{
    public class EnemyWaveDirector : MonoBehaviour
    {
        public float delay, interval;
        public int peak;
        [Min(0)] public int bonusEnemiesPerWave;
        public int Wave { get; private set; }
        public int Remaining { get; private set; }
        public bool Cleared { get; private set; }
        public Transform Target { get; private set; }
        public bool HasLiveEnemies => live.Count > 0;
        public bool HasPendingSpawns => pending.Count > 0;

        readonly struct SpawnRequest
        {
            public readonly SpawnMarker marker;
            public readonly Vector2 position;

            public SpawnRequest(SpawnMarker source, Vector2 spawnPosition)
            {
                marker = source;
                position = spawnPosition;
            }
        }

        readonly List<EnemyHealth> live = new();
        readonly List<SpawnRequest> pending = new();
        readonly List<Collider2D> overlapResults = new();
        ContactFilter2D obstacleFilter;
        Transform player;

        void Awake()
        {
            obstacleFilter = new ContactFilter2D();
            obstacleFilter.SetLayerMask(Physics2D.AllLayers);
            obstacleFilter.useTriggers = false;
        }

        public IEnumerator Run(Transform hero)
        {
            player = hero;
            var markers = GetComponentsInChildren<SpawnMarker>();
            Remaining = markers.Length;
            int last = 0;
            foreach (var m in markers) last = Mathf.Max(last, m.wave);
            for (Wave = 1; Wave <= last; Wave++)
            {
                foreach (var m in markers)
                    if (m && m.wave == Wave) pending.Add(new SpawnRequest(m, m.transform.position));
                AddBonusSpawns(markers, Wave);
                float next = Time.time + (Wave == 1 ? delay : 2.5f);
                while (pending.Count > 0 || live.Count > 0)
                {
                    if (Time.timeScale == 0f)
                    {
                        yield return null;
                        continue;
                    }
                    Remaining -= live.RemoveAll(e => !e);
                    Target = null;
                    float distance = float.PositiveInfinity;
                    foreach (var enemy in live)
                    {
                        float d = Vector2.Distance(enemy.transform.position, player.position);
                        if (d >= distance) continue;
                        Target = enemy.transform;
                        distance = d;
                    }
                    if (!Target && pending.Count > 0)
                        Target = pending[0].marker.transform;
                    if (pending.Count > 0 && live.Count < peak && Time.time >= next)
                    {
                        // Release the initial pack together; stagger reinforcements.
                        int count = live.Count == 0 ? peak : 1;
                        while (count-- > 0 && pending.Count > 0 && TrySpawn()) {}
                        next = Time.time + interval;
                    }
                    yield return null;
                }
            }
            Cleared = true;
        }

        bool Safe(SpawnRequest request)
        {
            SpawnMarker marker = request.marker;
            if (!marker || !marker.enemy) return false;
            Vector2 p = request.position;
            if (Vector2.Distance(p, player.position) < 7) return false;
            foreach (var e in live)
                if (Vector2.Distance(p, e.transform.position) < 1.6f) return false;
            return true;
        }

        void AddBonusSpawns(SpawnMarker[] all, int wave)
        {
            if (bonusEnemiesPerWave <= 0)
                return;

            var waveMarkers = new List<SpawnMarker>();
            foreach (var marker in all)
                if (marker && marker.enemy && marker.wave == wave)
                    waveMarkers.Add(marker);
            if (waveMarkers.Count == 0)
                return;

            Vector2 playerPosition = player.position;
            Vector2 min = new(float.PositiveInfinity, float.PositiveInfinity);
            Vector2 max = new(float.NegativeInfinity, float.NegativeInfinity);
            foreach (var marker in all)
            {
                if (!marker || !marker.enemy)
                    continue;

                Vector2 p = marker.transform.position;
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }
            min -= Vector2.one;
            max += Vector2.one;

            var bonusPositions = new List<Vector2>();
            for (int i = 0; i < bonusEnemiesPerWave; i++)
            {
                SpawnMarker source = waveMarkers[Random.Range(0, waveMarkers.Count)];
                if (!TryFindBonusPosition(source, waveMarkers, bonusPositions, playerPosition, min, max,
                        out Vector2 position))
                {
                    Debug.LogWarning($"Could not find a clear extra spawn position for wave {wave}.", this);
                    continue;
                }

                bonusPositions.Add(position);
                pending.Add(new SpawnRequest(source, position));
                Remaining++;
            }
        }

        bool TryFindBonusPosition(
            SpawnMarker source,
            List<SpawnMarker> waveMarkers,
            List<Vector2> bonusPositions,
            Vector2 playerPosition,
            Vector2 min,
            Vector2 max,
            out Vector2 position)
        {
            const float minSpacing = 1.9f;

            for (int attempt = 0; attempt < 96; attempt++)
            {
                float angle = Random.Range(0f, Mathf.PI * 2f);
                float radius = Random.Range(2.1f, 4f);
                Vector2 candidate = (Vector2)source.transform.position +
                    new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;

                if (candidate.x < min.x || candidate.x > max.x ||
                    candidate.y < min.y || candidate.y > max.y ||
                    Vector2.Distance(candidate, playerPosition) < 7f)
                    continue;

                bool spaced = true;
                foreach (var marker in waveMarkers)
                {
                    if (Vector2.Distance(candidate, marker.transform.position) < minSpacing)
                    {
                        spaced = false;
                        break;
                    }
                }
                if (!spaced)
                    continue;

                foreach (Vector2 previous in bonusPositions)
                {
                    if (Vector2.Distance(candidate, previous) < minSpacing)
                    {
                        spaced = false;
                        break;
                    }
                }
                if (!spaced || !IsClearOfSolidGeometry(candidate))
                    continue;

                position = candidate;
                return true;
            }

            position = default;
            return false;
        }

        bool IsClearOfSolidGeometry(Vector2 position)
        {
            overlapResults.Clear();
            Physics2D.OverlapCircle(position, .65f, obstacleFilter, overlapResults);

            foreach (var hit in overlapResults)
            {
                if (!hit || hit.isTrigger)
                    continue;
                if (hit.GetComponentInParent<PlayerHealth>() != null ||
                    hit.GetComponentInParent<EnemyHealth>() != null)
                    continue;
                return false;
            }

            return true;
        }

        bool TrySpawn()
        {
            int index = pending.FindIndex(Safe);
            SpawnRequest request = default;
            if (index >= 0) request = pending[index];
            else
            {
                int valid = pending.FindIndex(r => r.marker && r.marker.enemy);
                if (valid < 0)
                {
                    var broken = pending[0].marker;
                    pending.RemoveAt(0);
                    Remaining = Mathf.Max(0, Remaining - 1);
                    Debug.LogError("Skipping a spawn marker with no enemy prefab.", broken);
                    return true;
                }

                // If every valid marker is inside the player safety radius, don't strand
                // the final wave entry in pending forever. Use the farthest pending point.
                if (live.Count > 0) return false;
                index = valid;
                float farthest = float.NegativeInfinity;
                for (int i = 0; i < pending.Count; i++)
                {
                    var candidate = pending[i];
                    if (!candidate.marker || !candidate.marker.enemy) continue;
                    float d = Vector2.Distance(candidate.position, player.position);
                    if (d <= farthest) continue;
                    request = candidate;
                    index = i;
                    farthest = d;
                }
                Debug.LogWarning(
                    $"No safe spawn point remains; deploying {request.marker.enemy.name} at its configured point.",
                    this);
            }
            live.Add(Instantiate(
                request.marker.enemy,
                request.position,
                Quaternion.identity));
            pending.RemoveAt(index);
            return true;
        }
    }
}
