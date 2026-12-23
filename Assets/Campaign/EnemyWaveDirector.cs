using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace AlienCampaign
{
    public class EnemyWaveDirector : MonoBehaviour
    {
        public float delay, interval;
        public int peak;
        public int Wave { get; private set; }
        public int Remaining { get; private set; }
        public bool Cleared { get; private set; }
        public Transform Target { get; private set; }
        public bool HasLiveEnemies => live.Count > 0;
        public bool HasPendingSpawns => pending.Count > 0;
        readonly List<EnemyHealth> live = new();
        readonly List<SpawnMarker> pending = new();
        Transform player;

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
                    if (m.wave == Wave) pending.Add(m);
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
                        Target = pending[0].transform;
                    if (pending.Count > 0 && live.Count < peak && Time.time >= next)
                    {
                        // Release the initial pack together; stagger reinforcements.
                        int count = live.Count == 0 ? peak : 1;
                        while (count-- > 0 && pending.Count > 0 && TrySpawn(markers)) {}
                        next = Time.time + interval;
                    }
                    yield return null;
                }
            }
            Cleared = true;
        }

        bool Safe(SpawnMarker marker)
        {
            if (!marker || !marker.enemy) return false;
            Vector2 p = marker.transform.position;
            if (Vector2.Distance(p, player.position) < 7) return false;
            foreach (var e in live)
                if (Vector2.Distance(p, e.transform.position) < 1.6f) return false;
            return true;
        }

        bool TrySpawn(SpawnMarker[] all)
        {
            int index = pending.FindIndex(Safe);
            SpawnMarker point;
            if (index >= 0) point = pending[index];
            else
            {
                int valid = pending.FindIndex(m => m && m.enemy);
                if (valid < 0)
                {
                    var broken = pending[0];
                    pending.RemoveAt(0);
                    Remaining = Mathf.Max(0, Remaining - 1);
                    Debug.LogError("Skipping a spawn marker with no enemy prefab.", broken);
                    return true;
                }

                // If every valid marker is inside the player safety radius, don't strand
                // the final wave entry in pending forever. Use the farthest valid marker.
                if (live.Count > 0) return false;
                index = valid;
                point = null;
                float farthest = float.NegativeInfinity;
                foreach (var marker in all)
                {
                    if (!marker || !marker.enemy) continue;
                    float d = Vector2.Distance(marker.transform.position, player.position);
                    if (d <= farthest) continue;
                    point = marker;
                    farthest = d;
                }
                if (!point) point = pending[index];
                Debug.LogWarning(
                    $"No safe spawn point remains; deploying {pending[index].enemy.name} at {point.name}.",
                    this);
            }
            live.Add(Instantiate(pending[index].enemy, point.transform.position, Quaternion.identity));
            pending.RemoveAt(index);
            return true;
        }
    }
}
