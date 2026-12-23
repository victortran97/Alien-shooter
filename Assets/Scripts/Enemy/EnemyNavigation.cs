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
    private const float ClearanceRadius = 0.65f;
    private const float RecenterDistance = 5f;
    private const float GridRefreshInterval = 0.75f;
    private const float FlowRefreshInterval = 0.15f;
    private const float LineClearance = 0.45f;
    private const float DiagonalCost = 1.41421356f;
    private const int BlockedSearchRadius = 6;

    private struct HeapNode
    {
        public float Cost;
        public int Index;
    }

    private static readonly bool[] blocked = new bool[CellTotal];
    private static readonly float[] distance = new float[CellTotal];
    private static readonly sbyte[] nextX = new sbyte[CellTotal];
    private static readonly sbyte[] nextY = new sbyte[CellTotal];
    private static readonly List<HeapNode> heap = new List<HeapNode>(CellTotal);
    private static readonly List<Collider2D> obstacles = new List<Collider2D>();
    private static readonly List<RaycastHit2D> castHits = new List<RaycastHit2D>();

    private static ContactFilter2D obstacleFilter;
    private static bool filterInitialized;
    private static bool gridReady;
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
        flowCellX = -1;
        flowCellY = -1;
        nextFlowTime = 0f;
        nextGridRefreshTime = 0f;
        heap.Clear();
        obstacles.Clear();
        castHits.Clear();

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
        Vector2 toTarget = to - from;
        float sqrDistance = toTarget.sqrMagnitude;
        if (sqrDistance < 0.0001f)
            return Vector2.zero;

        EnsureFlowField(to);

        if (gridReady && HasClearPath(from, to, LineClearance))
            return toTarget / Mathf.Sqrt(sqrDistance);

        if (gridReady && TryGetFlowDirection(from, out Vector2 flowDirection))
            return flowDirection;

        return toTarget / Mathf.Sqrt(sqrDistance);
    }

    /// <summary>
    /// Returns true when no wall or other static obstacle blocks the line between two points.
    /// </summary>
    public static bool HasClearAttackLine(Vector2 from, Vector2 to)
    {
        return HasClearPath(from, to, 0.05f);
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
            float minX = bounds.min.x - ClearanceRadius;
            float maxX = bounds.max.x + ClearanceRadius;
            float minY = bounds.min.y - ClearanceRadius;
            float maxY = bounds.max.y + ClearanceRadius;

            int minCellX = Mathf.Clamp(
                Mathf.FloorToInt((minX - gridOrigin.x) / CellSize), 0, CellCount - 1);
            int maxCellX = Mathf.Clamp(
                Mathf.FloorToInt((maxX - gridOrigin.x) / CellSize), 0, CellCount - 1);
            int minCellY = Mathf.Clamp(
                Mathf.FloorToInt((minY - gridOrigin.y) / CellSize), 0, CellCount - 1);
            int maxCellY = Mathf.Clamp(
                Mathf.FloorToInt((maxY - gridOrigin.y) / CellSize), 0, CellCount - 1);

            float clearanceSqr = ClearanceRadius * ClearanceRadius;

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
