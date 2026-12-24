using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Lightweight grid flow field around the player so enemies can route around walls
/// instead of pushing straight into them.
/// </summary>
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public static class EnemyNavigation
{
    private const float CellSize = 0.5f;
    private const int CellCount = 129;
    private const int CellTotal = CellCount * CellCount;
    private const float GridExtent = CellCount * CellSize;
    private const float DefaultClearanceRadius = 0.65f;
    private const float RecenterDistance = 5f;
    private const float GridRefreshInterval = 0.75f;
    private const float FlowRefreshInterval = 0.15f;
    private const float DiagonalCost = 1.41421356f;
    private const int BlockedSearchRadius = 6;

    private struct HeapNode
    {
        public float Cost;
        public int Index;
    }

    private struct EnemyDetourState
    {
        public float Angle;
        public float LockUntil;
    }

    private static readonly bool[] blocked = new bool[CellTotal];
    private static readonly float[] distance = new float[CellTotal];
    private static readonly sbyte[] nextX = new sbyte[CellTotal];
    private static readonly sbyte[] nextY = new sbyte[CellTotal];
    private static readonly List<HeapNode> heap = new List<HeapNode>(CellTotal);
    private static readonly List<Collider2D> obstacles = new List<Collider2D>();
    private static readonly List<Collider2D> nearbyColliders = new List<Collider2D>(16);
    private static readonly List<RaycastHit2D> castHits = new List<RaycastHit2D>();
    private static readonly Dictionary<Component, float> agentClearances =
        new Dictionary<Component, float>();
    private static readonly Dictionary<Component, EnemyDetourState> enemyDetours =
        new Dictionary<Component, EnemyDetourState>();

    private static ContactFilter2D obstacleFilter;
    private static bool filterInitialized;
    private static bool gridReady;
    private static float clearanceRadius = DefaultClearanceRadius;
    private static Vector2 gridOrigin;
    private static Vector2 gridCenter;
    private static int flowCellX = -1;
    private static int flowCellY = -1;
    private static float nextFlowTime;
    private static float nextGridRefreshTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        filterInitialized = false;
        gridReady = false;
        clearanceRadius = DefaultClearanceRadius;
        flowCellX = -1;
        flowCellY = -1;
        nextFlowTime = 0f;
        nextGridRefreshTime = 0f;
        heap.Clear();
        obstacles.Clear();
        nearbyColliders.Clear();
        castHits.Clear();
        agentClearances.Clear();
        enemyDetours.Clear();

        for (int i = 0; i < CellTotal; i++)
        {
            blocked[i] = false;
            distance[i] = float.PositiveInfinity;
            nextX[i] = 0;
            nextY[i] = 0;
        }
    }

    /// <summary>
    /// Returns the movement direction a chasing enemy should use to reach the target.
    /// Moves directly when the path is clear, otherwise follows the flow field around obstacles.
    /// </summary>
    public static Vector2 GetChaseDirection(Vector2 from, Vector2 to)
    {
        return GetChaseDirection(from, to, null);
    }

    public static Vector2 GetChaseDirection(Vector2 from, Vector2 to, Component agent)
    {
        Vector2 toTarget = to - from;
        float sqrDistance = toTarget.sqrMagnitude;
        if (sqrDistance < 0.0001f)
            return Vector2.zero;

        if (agent != null &&
            TryGetEnemyDetourDirection(agent, from, to, out Vector2 detourDirection))
        {
            return detourDirection;
        }

        EnsureFlowField(to);

        if (gridReady && HasClearPath(from, to, clearanceRadius))
            return toTarget / Mathf.Sqrt(sqrDistance);

        if (gridReady && TryGetFlowDirection(from, out Vector2 flowDirection))
            return flowDirection;

        return toTarget / Mathf.Sqrt(sqrDistance);
    }

    /// <summary>
    /// Finds the nearest clear point around an enemy that is touching a solid obstacle.
    /// Among equally near points, prefers the point closest to the player.
    /// </summary>
    public static bool TryGetEscapeTarget(
        Vector2 from,
        Vector2 playerPosition,
        Vector2 actorHalfExtents,
        out Vector2 escapeTarget)
    {
        escapeTarget = default;
        EnsureFlowField(playerPosition);

        if (!gridReady || !TryWorldToCell(from, out int cellX, out int cellY))
            return false;

        actorHalfExtents = Vector2.Max(actorHalfExtents, Vector2.one * 0.1f);
        const float minimumTravelDistance = CellSize;
        int searchRadius = 8;
        float minimumTravelSqr = minimumTravelDistance * minimumTravelDistance;
        float bestTravelSqr = float.PositiveInfinity;
        float bestPlayerSqr = float.PositiveInfinity;
        float bestPathDistance = float.PositiveInfinity;
        int bestIndex = -1;

        for (int offsetY = -searchRadius; offsetY <= searchRadius; offsetY++)
        {
            for (int offsetX = -searchRadius; offsetX <= searchRadius; offsetX++)
            {
                int candidateX = cellX + offsetX;
                int candidateY = cellY + offsetY;
                if (candidateX < 0 || candidateX >= CellCount ||
                    candidateY < 0 || candidateY >= CellCount)
                    continue;

                int candidateIndex = candidateY * CellCount + candidateX;
                if (blocked[candidateIndex] ||
                    float.IsPositiveInfinity(distance[candidateIndex]))
                    continue;

                Vector2 candidate = GetCellCenter(candidateX, candidateY);
                float travelSqr = (candidate - from).sqrMagnitude;
                if (travelSqr < minimumTravelSqr ||
                    !HasActorClearanceAt(candidate, actorHalfExtents) ||
                    !HasClearPath(from, candidate, 0.05f))
                    continue;

                float playerSqr = (candidate - playerPosition).sqrMagnitude;
                float pathDistance = distance[candidateIndex];
                const float distanceTieTolerance = 0.01f;
                bool closerToEnemy = travelSqr < bestTravelSqr - distanceTieTolerance;
                bool equallyNearButCloserToPlayer =
                    Mathf.Abs(travelSqr - bestTravelSqr) <= distanceTieTolerance &&
                    (playerSqr < bestPlayerSqr - distanceTieTolerance ||
                     (Mathf.Abs(playerSqr - bestPlayerSqr) <= distanceTieTolerance &&
                      pathDistance < bestPathDistance));

                if (!closerToEnemy && !equallyNearButCloserToPlayer)
                    continue;

                bestIndex = candidateIndex;
                bestTravelSqr = travelSqr;
                bestPlayerSqr = playerSqr;
                bestPathDistance = pathDistance;
            }
        }

        if (bestIndex < 0)
            return false;

        escapeTarget = GetCellCenter(
            bestIndex % CellCount,
            bestIndex / CellCount);
        return (escapeTarget - from).sqrMagnitude > 0.0001f;
    }

    /// <summary>
    /// Keeps the shared flow field clear enough for the largest enemy currently in the scene.
    /// </summary>
    public static void RegisterAgentClearance(Component agent, float radius)
    {
        if (agent == null)
            return;

        agentClearances[agent] = Mathf.Max(DefaultClearanceRadius, radius);
        RefreshClearanceRadius();
    }

    public static void UnregisterAgentClearance(Component agent)
    {
        if (agent == null)
            return;

        enemyDetours.Remove(agent);
        if (agentClearances.Remove(agent))
            RefreshClearanceRadius();
    }

    private static void RefreshClearanceRadius()
    {
        float largestRadius = DefaultClearanceRadius;
        foreach (float radius in agentClearances.Values)
            largestRadius = Mathf.Max(largestRadius, radius);

        if (Mathf.Abs(largestRadius - clearanceRadius) <= 0.01f)
            return;

        clearanceRadius = largestRadius;
        gridReady = false;
        flowCellX = -1;
    }

    /// <summary>
    /// Returns true when no wall or other static obstacle blocks the line between two points.
    /// </summary>
    public static bool HasClearAttackLine(Vector2 from, Vector2 to)
    {
        return HasClearPath(from, to, 0.05f);
    }

    /// <summary>
    /// Returns true only if this particular contacted obstacle blocks the direct path to the target.
    /// Contacts beside the enemy do not count as a reason to run the wall-escape behavior.
    /// </summary>
    public static bool IsColliderBlockingPath(Collider2D candidate, Vector2 from, Vector2 to)
    {
        if (!IsObstacle(candidate))
            return false;

        Vector2 delta = to - from;
        float pathLength = delta.magnitude;
        if (pathLength < 0.001f)
            return false;

        EnsureFilter();
        castHits.Clear();
        int hitCount = Physics2D.CircleCast(
            from,
            0.05f,
            delta / pathLength,
            obstacleFilter,
            castHits,
            pathLength);

        for (int i = 0; i < hitCount; i++)
        {
            if (castHits[i].collider == candidate)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Checks whether another living enemy is physically in the direct approach lane.
    /// </summary>
    public static bool HasEnemyBlockingPath(Component agent, Vector2 from, Vector2 to)
    {
        if (agent == null)
            return false;

        Vector2 delta = to - from;
        float pathLength = delta.magnitude;
        if (pathLength < 0.001f)
            return false;

        EnsureFilter();
        castHits.Clear();
        int hitCount = Physics2D.CircleCast(
            from,
            0.05f,
            delta / pathLength,
            obstacleFilter,
            castHits,
            pathLength);

        for (int i = 0; i < hitCount; i++)
        {
            if (IsOtherLivingEnemy(castHits[i].collider, agent))
                return true;
        }

        return false;
    }

    private static bool TryGetEnemyDetourDirection(
        Component agent,
        Vector2 from,
        Vector2 to,
        out Vector2 direction)
    {
        direction = Vector2.zero;
        Vector2 toTarget = to - from;
        bool blockedByEnemy = HasEnemyBlockingPath(agent, from, to);
        bool hasDetourState = enemyDetours.TryGetValue(agent, out EnemyDetourState detourState);
        bool detourLocked = hasDetourState && Time.time < detourState.LockUntil;

        if (!blockedByEnemy)
        {
            if (!detourLocked)
                enemyDetours.Remove(agent);
            return false;
        }

        float clearanceRadius = agentClearances.TryGetValue(agent, out float registeredRadius)
            ? registeredRadius
            : DefaultClearanceRadius;
        float lookAhead = Mathf.Max(0.8f, clearanceRadius * 2.2f);
        Vector2 towardTarget = toTarget.normalized;

        if (detourLocked)
        {
            Vector2 cachedDirection = Quaternion.Euler(0f, 0f, detourState.Angle) * towardTarget;
            if (IsDetourCandidateClear(
                    agent,
                    from,
                    cachedDirection,
                    clearanceRadius,
                    lookAhead))
            {
                direction = cachedDirection;
                return true;
            }
        }

        float bestProgress = float.NegativeInfinity;
        float bestAngle = 0f;
        int preferredSide = detourLocked ? (detourState.Angle >= 0f ? 1 : -1) : 0;
        const float candidateAngleStep = 30f;

        for (int step = 1; step <= 5; step++)
        {
            float angle = candidateAngleStep * step;
            float firstAngle = preferredSide < 0 ? -angle : angle;
            float secondAngle = -firstAngle;
            TryDetourCandidate(agent, from, towardTarget, clearanceRadius, lookAhead, firstAngle,
                ref bestProgress, ref bestAngle, ref direction);
            TryDetourCandidate(agent, from, towardTarget, clearanceRadius, lookAhead, secondAngle,
                ref bestProgress, ref bestAngle, ref direction);
        }

        if (direction.sqrMagnitude > 0.001f)
        {
            float lockUntil = detourLocked
                ? detourState.LockUntil
                : Time.time + 0.4f;
            enemyDetours[agent] = new EnemyDetourState
            {
                Angle = bestAngle,
                LockUntil = lockUntil
            };
            return true;
        }

        if (detourLocked)
        {
            direction = Quaternion.Euler(0f, 0f, detourState.Angle) * towardTarget;
            return true;
        }

        enemyDetours.Remove(agent);
        return false;
    }

    private static void TryDetourCandidate(
        Component agent,
        Vector2 from,
        Vector2 towardTarget,
        float clearanceRadius,
        float lookAhead,
        float angle,
        ref float bestProgress,
        ref float bestAngle,
        ref Vector2 bestDirection)
    {
        Vector2 candidateDirection = Quaternion.Euler(0f, 0f, angle) * towardTarget;

        if (!IsDetourCandidateClear(agent, from, candidateDirection, clearanceRadius, lookAhead))
        {
            return;
        }

        float progress = Vector2.Dot(candidateDirection, towardTarget);
        if (progress <= bestProgress)
            return;

        bestProgress = progress;
        bestAngle = angle;
        bestDirection = candidateDirection;
    }

    private static bool IsDetourCandidateClear(
        Component agent,
        Vector2 from,
        Vector2 direction,
        float clearanceRadius,
        float lookAhead)
    {
        Vector2 candidatePosition = from + direction * lookAhead;
        return HasClearPath(from, candidatePosition, 0.05f) &&
               HasAgentClearanceAt(candidatePosition, clearanceRadius, agent);
    }

    private static bool HasAgentClearanceAt(Vector2 position, float radius, Component agent)
    {
        EnsureFilter();
        nearbyColliders.Clear();
        Physics2D.OverlapCircle(position, radius, obstacleFilter, nearbyColliders);

        for (int i = 0; i < nearbyColliders.Count; i++)
        {
            Collider2D candidate = nearbyColliders[i];
            if (IsAgentBlocker(candidate, agent))
                return false;
        }

        return true;
    }

    private static bool IsAgentBlocker(Collider2D candidate, Component agent)
    {
        if (candidate == null || !candidate.enabled ||
            !candidate.gameObject.activeInHierarchy || candidate.isTrigger)
        {
            return false;
        }

        if (candidate.GetComponentInParent<PlayerHealth>() != null)
            return false;

        EnemyHealth enemyHealth = candidate.GetComponentInParent<EnemyHealth>();
        if (enemyHealth != null)
        {
            EnemyHealth agentHealth = agent != null
                ? agent.GetComponentInParent<EnemyHealth>()
                : null;
            return enemyHealth != agentHealth && !enemyHealth.IsDead;
        }

        Transform agentTransform = agent != null ? agent.transform : null;
        return agentTransform == null ||
               (candidate.transform != agentTransform &&
                !candidate.transform.IsChildOf(agentTransform));
    }

    private static bool IsOtherLivingEnemy(Collider2D candidate, Component agent)
    {
        if (candidate == null || !candidate.enabled ||
            !candidate.gameObject.activeInHierarchy || candidate.isTrigger)
        {
            return false;
        }

        EnemyHealth enemyHealth = candidate.GetComponentInParent<EnemyHealth>();
        if (enemyHealth == null || enemyHealth.IsDead)
            return false;

        EnemyHealth agentHealth = agent.GetComponentInParent<EnemyHealth>();
        return enemyHealth != agentHealth;
    }

    private static void EnsureFlowField(Vector2 target)
    {
        EnsureFilter();

        float now = Time.time;

        if (!gridReady ||
            (target - gridCenter).sqrMagnitude > RecenterDistance * RecenterDistance ||
            now >= nextGridRefreshTime)
        {
            BuildGrid(target);
            RebuildFlow(target);
            nextFlowTime = now + FlowRefreshInterval;
            nextGridRefreshTime = now + GridRefreshInterval;
            return;
        }

        if (now < nextFlowTime)
            return;

        if (!TryWorldToCell(target, out int cellX, out int cellY))
            return;

        if (cellX != flowCellX || cellY != flowCellY)
        {
            RebuildFlow(target);
            nextFlowTime = now + FlowRefreshInterval;
        }
    }

    private static void BuildGrid(Vector2 target)
    {
        gridOrigin = new Vector2(
            Mathf.Floor((target.x - GridExtent * 0.5f) / CellSize) * CellSize,
            Mathf.Floor((target.y - GridExtent * 0.5f) / CellSize) * CellSize
        );
        gridCenter = gridOrigin + Vector2.one * (GridExtent * 0.5f);

        for (int i = 0; i < CellTotal; i++)
            blocked[i] = false;

        obstacles.Clear();
        Physics2D.OverlapArea(
            gridOrigin,
            gridOrigin + Vector2.one * GridExtent,
            obstacleFilter,
            obstacles
        );

        for (int i = 0; i < obstacles.Count; i++)
        {
            Collider2D obstacle = obstacles[i];
            if (!IsObstacle(obstacle))
                continue;

            Bounds bounds = obstacle.bounds;
            float minX = bounds.min.x - clearanceRadius;
            float maxX = bounds.max.x + clearanceRadius;
            float minY = bounds.min.y - clearanceRadius;
            float maxY = bounds.max.y + clearanceRadius;

            int minCellX = Mathf.Clamp(
                Mathf.FloorToInt((minX - gridOrigin.x) / CellSize), 0, CellCount - 1);
            int maxCellX = Mathf.Clamp(
                Mathf.FloorToInt((maxX - gridOrigin.x) / CellSize), 0, CellCount - 1);
            int minCellY = Mathf.Clamp(
                Mathf.FloorToInt((minY - gridOrigin.y) / CellSize), 0, CellCount - 1);
            int maxCellY = Mathf.Clamp(
                Mathf.FloorToInt((maxY - gridOrigin.y) / CellSize), 0, CellCount - 1);

            float clearanceSqr = clearanceRadius * clearanceRadius;

            for (int cellY = minCellY; cellY <= maxCellY; cellY++)
            {
                for (int cellX = minCellX; cellX <= maxCellX; cellX++)
                {
                    Vector2 cellCenter = GetCellCenter(cellX, cellY);

                    if (obstacle.OverlapPoint(cellCenter) ||
                        (obstacle.ClosestPoint(cellCenter) - cellCenter).sqrMagnitude < clearanceSqr)
                    {
                        blocked[cellY * CellCount + cellX] = true;
                    }
                }
            }
        }

        gridReady = true;
        flowCellX = -1;
        flowCellY = -1;
    }

    private static void RebuildFlow(Vector2 target)
    {
        if (!TryWorldToCell(target, out int startCellX, out int startCellY))
            return;

        flowCellX = startCellX;
        flowCellY = startCellY;

        for (int i = 0; i < CellTotal; i++)
        {
            distance[i] = float.PositiveInfinity;
            nextX[i] = 0;
            nextY[i] = 0;
        }

        heap.Clear();
        int startIndex = startCellY * CellCount + startCellX;
        distance[startIndex] = 0f;
        PushHeap(new HeapNode { Cost = 0f, Index = startIndex });

        while (heap.Count > 0)
        {
            HeapNode current = PopHeap();

            if (current.Cost > distance[current.Index])
                continue;

            int cellX = current.Index % CellCount;
            int cellY = current.Index / CellCount;

            for (int offsetY = -1; offsetY <= 1; offsetY++)
            {
                for (int offsetX = -1; offsetX <= 1; offsetX++)
                {
                    if (offsetX == 0 && offsetY == 0)
                        continue;

                    int neighborX = cellX + offsetX;
                    int neighborY = cellY + offsetY;

                    if (neighborX < 0 || neighborX >= CellCount ||
                        neighborY < 0 || neighborY >= CellCount)
                    {
                        continue;
                    }

                    int neighborIndex = neighborY * CellCount + neighborX;
                    if (blocked[neighborIndex])
                        continue;

                    bool diagonal = offsetX != 0 && offsetY != 0;
                    if (diagonal &&
                        (blocked[cellY * CellCount + neighborX] ||
                         blocked[neighborY * CellCount + cellX]))
                    {
                        continue;
                    }

                    float newCost = current.Cost + (diagonal ? DiagonalCost : 1f);
                    if (newCost >= distance[neighborIndex])
                        continue;

                    distance[neighborIndex] = newCost;
                    nextX[neighborIndex] = (sbyte)(-offsetX);
                    nextY[neighborIndex] = (sbyte)(-offsetY);
                    PushHeap(new HeapNode { Cost = newCost, Index = neighborIndex });
                }
            }
        }
    }

    private static bool TryGetFlowDirection(Vector2 from, out Vector2 direction)
    {
        direction = default;

        if (!TryWorldToCell(from, out int cellX, out int cellY))
            return false;

        int cellIndex = cellY * CellCount + cellX;

        if (!blocked[cellIndex])
        {
            int stepX = nextX[cellIndex];
            int stepY = nextY[cellIndex];

            if (stepX == 0 && stepY == 0)
                return false;

            Vector2 cellCenter = GetCellCenter(cellX + stepX, cellY + stepY);
            Vector2 toCellCenter = cellCenter - from;

            if (toCellCenter.sqrMagnitude < 0.0001f)
                return false;

            direction = toCellCenter.normalized;
            return true;
        }

        // The enemy is pressed against an obstacle; steer it to the nearest reachable free cell.
        int bestIndex = -1;
        float bestSqrDistance = float.PositiveInfinity;

        for (int offsetY = -BlockedSearchRadius; offsetY <= BlockedSearchRadius; offsetY++)
        {
            for (int offsetX = -BlockedSearchRadius; offsetX <= BlockedSearchRadius; offsetX++)
            {
                int neighborX = cellX + offsetX;
                int neighborY = cellY + offsetY;

                if (neighborX < 0 || neighborX >= CellCount ||
                    neighborY < 0 || neighborY >= CellCount)
                {
                    continue;
                }

                int neighborIndex = neighborY * CellCount + neighborX;
                if (blocked[neighborIndex] ||
                    float.IsPositiveInfinity(distance[neighborIndex]))
                {
                    continue;
                }

                Vector2 neighborCenter = GetCellCenter(neighborX, neighborY);
                float sqrDistance = (neighborCenter - from).sqrMagnitude;

                if (sqrDistance >= bestSqrDistance)
                    continue;

                bestSqrDistance = sqrDistance;
                bestIndex = neighborIndex;
            }
        }

        if (bestIndex < 0)
            return false;

        Vector2 toFreeCell = GetCellCenter(
            bestIndex % CellCount,
            bestIndex / CellCount
        ) - from;

        if (toFreeCell.sqrMagnitude < 0.0001f)
            return false;

        direction = toFreeCell.normalized;
        return true;
    }

    private static bool HasClearPath(Vector2 from, Vector2 to, float radius)
    {
        EnsureFilter();

        Vector2 delta = to - from;
        float distanceToTarget = delta.magnitude;

        if (distanceToTarget < 0.001f)
            return true;

        castHits.Clear();
        int hitCount = Physics2D.CircleCast(
            from,
            radius,
            delta / distanceToTarget,
            obstacleFilter,
            castHits,
            distanceToTarget
        );

        for (int i = 0; i < hitCount; i++)
        {
            if (IsObstacle(castHits[i].collider))
                return false;
        }

        return true;
    }

    private static bool HasActorClearanceAt(Vector2 position, Vector2 halfExtents)
    {
        const float padding = 0.05f;
        Vector2 clearance = halfExtents + Vector2.one * padding;

        for (int i = 0; i < obstacles.Count; i++)
        {
            Collider2D obstacle = obstacles[i];
            if (!IsObstacle(obstacle))
                continue;

            Bounds bounds = obstacle.bounds;
            if (position.x >= bounds.min.x - clearance.x &&
                position.x <= bounds.max.x + clearance.x &&
                position.y >= bounds.min.y - clearance.y &&
                position.y <= bounds.max.y + clearance.y)
                return false;
        }

        return true;
    }

    private static bool IsObstacle(Collider2D candidate)
    {
        if (candidate == null || !candidate.enabled || !candidate.gameObject.activeInHierarchy)
            return false;

        if (candidate.isTrigger)
            return false;

        if (candidate.GetComponentInParent<PlayerHealth>() != null)
            return false;

        if (candidate.GetComponentInParent<EnemyHealth>() != null)
            return false;

        return true;
    }

    private static void EnsureFilter()
    {
        if (filterInitialized)
            return;

        obstacleFilter = new ContactFilter2D();
        obstacleFilter.SetLayerMask(Physics2D.AllLayers);
        obstacleFilter.useTriggers = false;
        filterInitialized = true;
    }

    private static bool TryWorldToCell(Vector2 position, out int cellX, out int cellY)
    {
        cellX = Mathf.FloorToInt((position.x - gridOrigin.x) / CellSize);
        cellY = Mathf.FloorToInt((position.y - gridOrigin.y) / CellSize);

        return cellX >= 0 && cellX < CellCount &&
               cellY >= 0 && cellY < CellCount;
    }

    private static Vector2 GetCellCenter(int cellX, int cellY)
    {
        return new Vector2(
            gridOrigin.x + (cellX + 0.5f) * CellSize,
            gridOrigin.y + (cellY + 0.5f) * CellSize
        );
    }

    private static void PushHeap(HeapNode node)
    {
        heap.Add(node);

        int index = heap.Count - 1;
        while (index > 0)
        {
            int parent = (index - 1) >> 1;

            if (heap[parent].Cost <= node.Cost)
                break;

            heap[index] = heap[parent];
            index = parent;
        }

        heap[index] = node;
    }

    private static HeapNode PopHeap()
    {
        HeapNode root = heap[0];
        int lastIndex = heap.Count - 1;
        HeapNode tail = heap[lastIndex];
        heap.RemoveAt(lastIndex);

        if (lastIndex > 0)
        {
            int index = 0;
            int half = heap.Count >> 1;

            while (index < half)
            {
                int child = index * 2 + 1;

                if (child + 1 < heap.Count && heap[child + 1].Cost < heap[child].Cost)
                    child++;

                if (tail.Cost <= heap[child].Cost)
                    break;

                heap[index] = heap[child];
                index = child;
            }

            heap[index] = tail;
        }

        return root;
    }
}
