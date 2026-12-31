using System.Collections.Generic;
using UnityEngine;

public enum GridPermission { MonsterTravel, TrapPlacement }

/// <summary>Grid describing the cells that monsters may traverse.</summary>
public sealed class MonsterPathGrid : MonoBehaviour
{
    [Header("Grid layout")]
    [SerializeField, Min(1)] private int columns = 16;
    [SerializeField, Min(1)] private int rows = 10;
    [SerializeField, Min(1f)] private float cellSize = 1f;
    [SerializeField] private float pathHeight;
    [SerializeField, HideInInspector] private SurfaceStrip[] surfaceStrips;

    [System.Serializable]
    public struct SurfaceStrip
    {
        [SerializeField] private Vector2 xRange;
        [SerializeField] private float flatStart;
        [SerializeField] private float slopeStart;
        [SerializeField] private float slopeEnd;
        [SerializeField] private float[] heights;

        /// <summary>A flat lead-in followed by uniformly spaced heights, in grid-local coordinates.</summary>
        public SurfaceStrip(Vector2 xRange, float flatStart, float slopeStart, float slopeEnd, float[] heights)
        {
            this.xRange = xRange;
            this.flatStart = flatStart;
            this.slopeStart = slopeStart;
            this.slopeEnd = slopeEnd;
            this.heights = heights;
        }

        internal bool Contains(Vector3 point) =>
            heights != null && heights.Length > 1 && point.x >= xRange.x && point.x < xRange.y &&
            point.z >= flatStart && point.z <= slopeEnd;

        internal bool IsSloped(float z) => z > slopeStart && z < slopeEnd;

        internal float Height(float z)
        {
            float index = Mathf.InverseLerp(slopeStart, slopeEnd, z) * (heights.Length - 1);
            int lower = Mathf.Min((int)index, heights.Length - 2);
            return Mathf.Lerp(heights[lower], heights[lower + 1], index - lower);
        }
    }

    public void ConfigureSurfaceStrips(SurfaceStrip[] strips) => surfaceStrips = strips;

    [Header("Monster availability")]
    [Tooltip("Row-major (x + y * columns). True cells are traversable by monsters.")]
    [SerializeField] private bool[] openCells;

    // 0 inherits the placement surface's legacy mask, 1 denies and 2 allows.
    [SerializeField, HideInInspector] private byte[] placementPermissions;

    internal int PlacementRevision { get; private set; }

    public bool Allows(Vector2Int cell, GridPermission permission)
        => permission == GridPermission.MonsterTravel ? IsOpen(cell) : AllowsPlacement(cell, false);

    public bool AllowsPlacement(Vector2Int cell, bool inherited)
    {
        if (!IsInside(cell)) return false;
        int index = cell.x + cell.y * columns;
        if (placementPermissions == null || index >= placementPermissions.Length) return inherited;
        byte value = placementPermissions[index];
        return value == 0 ? inherited : value == 2;
    }

    public void SetPermission(Vector2Int cell, GridPermission permission, bool enabled)
    {
        if (!IsInside(cell)) return;
        if (permission == GridPermission.MonsterTravel) { SetOpen(cell, enabled); return; }
        if (placementPermissions == null || placementPermissions.Length != columns * rows)
            System.Array.Resize(ref placementPermissions, columns * rows);
        byte value = enabled ? (byte)2 : (byte)1;
        int index = cell.x + cell.y * columns;
        if (placementPermissions[index] == value) return;
        placementPermissions[index] = value;
        PlacementRevision++;
    }

    private readonly GridMaskRuns maskRuns = new GridMaskRuns();
    private float[] searchCosts = System.Array.Empty<float>();
    private int[] searchParents = System.Array.Empty<int>();
    private int[] searchStamps = System.Array.Empty<int>();
    private int[] closedStamps = System.Array.Empty<int>();
    private int[] heapPositions = System.Array.Empty<int>();
    private int[] searchHeap = System.Array.Empty<int>();
    private int[] reversePath = System.Array.Empty<int>();
    private int searchGeneration;
    private int searchHeapCount;

    private static readonly int[] NeighbourX = { 1, -1, 0, 0 };
    private static readonly int[] NeighbourY = { 0, 0, 1, -1 };

    public int Columns => columns;
    public int Rows => rows;
    public float CellSize => cellSize;
    public float PathHeight => pathHeight;

    /// <summary>Copies the authored walkable mask without exposing its backing array.</summary>
    public bool[] CreateOpenCellSnapshot()
    {
        EnsureCellData();
        return (bool[])openCells.Clone();
    }

    private void Awake() => EnsureCellData();

    private void OnValidate()
    {
        PlacementRevision++;
        maskRuns.Invalidate();
        columns = Mathf.Max(1, columns);
        rows = Mathf.Max(1, rows);
        cellSize = Mathf.Max(1f, cellSize);
        EnsureCellData();
    }

    public void EnsureCellData()
    {
        int count = columns * rows;
        if (openCells != null && openCells.Length == count) return;
        bool[] previous = openCells;
        openCells = new bool[count];
        maskRuns.Invalidate();
        if (previous != null) System.Array.Copy(previous, openCells, Mathf.Min(previous.Length, count));
    }

    public bool IsInside(Vector2Int cell) => cell.x >= 0 && cell.x < columns && cell.y >= 0 && cell.y < rows;

    public bool IsOpen(Vector2Int cell)
    {
        EnsureCellData();
        return IsInside(cell) && openCells[cell.x + cell.y * columns];
    }

    public void SetOpen(Vector2Int cell, bool open)
    {
        EnsureCellData();
        if (!IsInside(cell)) return;
        int index = cell.x + cell.y * columns;
        if (openCells[index] == open) return;
        openCells[index] = open;
        maskRuns.Invalidate();
    }

    public Vector3 CellToWorld(Vector2Int cell)
    {
        Vector3 local = new Vector3((cell.x + 0.5f) * cellSize, pathHeight, (cell.y + 0.5f) * cellSize);
        if (TryFindSurfaceStrip(local, out var strip)) local.y = strip.Height(local.z);
        return transform.TransformPoint(local);
    }

    public bool TryGetAuthoredSurfaceHeight(Vector3 worldPosition, out float height)
    {
        Vector3 local = transform.InverseTransformPoint(worldPosition);
        height = default;
        if (!TryFindSurfaceStrip(local, out var strip)) return false;
        local.y = strip.Height(local.z);
        height = transform.TransformPoint(local).y;
        return true;
    }

    public bool IsOnAuthoredSlope(Vector3 worldPosition)
    {
        if (surfaceStrips == null || surfaceStrips.Length == 0) return false;
        Vector3 local = transform.InverseTransformPoint(worldPosition);
        return TryFindSurfaceStrip(local, out var strip) && strip.IsSloped(local.z);
    }

    private bool TryFindSurfaceStrip(Vector3 local, out SurfaceStrip match)
    {
        foreach (var strip in surfaceStrips ?? System.Array.Empty<SurfaceStrip>())
        {
            if (!strip.Contains(local)) continue;
            match = strip;
            return true;
        }
        match = default;
        return false;
    }

    public bool TryWorldToCell(Vector3 worldPosition, out Vector2Int cell)
    {
        Vector3 local = transform.InverseTransformPoint(worldPosition);
        cell = new Vector2Int(Mathf.FloorToInt(local.x / cellSize), Mathf.FloorToInt(local.z / cellSize));
        return IsInside(cell);
    }

    /// <summary>Builds a shortest path. Direction is used as a tie-breaker so routes follow authored flow.</summary>
    public bool TryFindPath(Vector3 startWorld, Vector3 targetWorld, Vector3 travelDirection, List<Vector3> result)
    {
        return TryFindPath(startWorld, targetWorld, travelDirection, result, out _);
    }

    /// <summary>
    /// Builds a path toward a target. If the target is unreachable, result contains
    /// the route to the closest reachable open cell and reachedTarget is false.
    /// </summary>
    public bool TryFindPath(Vector3 startWorld, Vector3 targetWorld, Vector3 travelDirection, List<Vector3> result, out bool reachedTarget)
    {
        reachedTarget = false;
        if (result == null) return false;
        EnsureCellData();
        result.Clear();
        Vector2Int requestedStart = WorldToCellUnclamped(startWorld);
        Vector2Int requestedTarget = WorldToCellUnclamped(targetWorld);
        Vector2Int start = IsOpen(requestedStart) ? requestedStart : FindNearestOpen(requestedStart);
        Vector2Int target = IsOpen(requestedTarget) ? requestedTarget : FindNearestOpen(requestedTarget);
        if (!IsOpen(start) || !IsOpen(target)) return false;
        if (start == target)
        {
            reachedTarget = requestedTarget == target;
            result.Add(reachedTarget ? targetWorld : CellToWorld(target));
            return true;
        }

        EnsureSearchCapacity(columns * rows);
        BeginSearch();
        int startIndex = start.x + start.y * columns;
        int targetIndex = target.x + target.y * columns;
        searchCosts[startIndex] = 0f;
        searchStamps[startIndex] = searchGeneration;
        HeapPush(startIndex, start.x, start.y, target.x, target.y, start.x, start.y,
            new Vector2(travelDirection.x, travelDirection.z).normalized);
        Vector2Int closestCell = start;
        int closestDistance = Manhattan(start, target);
        Vector2 direction = new Vector2(travelDirection.x, travelDirection.z).normalized;

        while (searchHeapCount > 0)
        {
            int currentIndex = HeapPop(start.x, start.y, target.x, target.y, direction);
            int currentX = currentIndex % columns;
            int currentY = currentIndex / columns;
            Vector2Int current = new Vector2Int(currentX, currentY);
            closedStamps[currentIndex] = searchGeneration;
            int distanceToTarget = Manhattan(current, target);
            if (distanceToTarget < closestDistance)
            {
                closestCell = current;
                closestDistance = distanceToTarget;
            }
            if (currentIndex == targetIndex)
            {
                AddPathToResult(startIndex, currentIndex, result);
                reachedTarget = requestedTarget == target;
                if (reachedTarget) result.Add(targetWorld);
                return result.Count > 0;
            }

            for (int i = 0; i < NeighbourX.Length; i++)
            {
                int nextX = currentX + NeighbourX[i];
                int nextY = currentY + NeighbourY[i];
                if (nextX < 0 || nextX >= columns || nextY < 0 || nextY >= rows) continue;
                int nextIndex = nextX + nextY * columns;
                if (!openCells[nextIndex] || closedStamps[nextIndex] == searchGeneration) continue;
                float directionalPenalty = 0f;
                if (direction.sqrMagnitude > 0.001f)
                {
                    // Keep the route shortest, while preferring cells that advance in the authored direction.
                    directionalPenalty = (1f - (NeighbourX[i] * direction.x + NeighbourY[i] * direction.y)) * 0.05f;
                }
                float newCost = searchCosts[currentIndex] + 1f + directionalPenalty;
                if (searchStamps[nextIndex] != searchGeneration)
                {
                    searchStamps[nextIndex] = searchGeneration;
                    searchCosts[nextIndex] = newCost;
                    searchParents[nextIndex] = currentIndex;
                    HeapPush(nextIndex, nextX, nextY, target.x, target.y, start.x, start.y, direction);
                }
                else if (newCost < searchCosts[nextIndex])
                {
                    searchCosts[nextIndex] = newCost;
                    searchParents[nextIndex] = currentIndex;
                    HeapDecreaseKey(nextIndex, start.x, start.y, target.x, target.y, direction);
                }
            }
        }

        // If the core is separated from the spawn area, walk to the closest
        // reachable open cell instead of incorrectly treating the enemy as arrived.
        if (closestCell != start)
            AddPathToResult(startIndex, closestCell.x + closestCell.y * columns, result);
        return result.Count > 0;
    }

    private void AddPathToResult(int startIndex, int endIndex, List<Vector3> result)
    {
        int pathCount = 0;
        int current = endIndex;
        while (current != startIndex)
        {
            if (pathCount >= reversePath.Length || searchStamps[current] != searchGeneration) return;
            reversePath[pathCount++] = current;
            current = searchParents[current];
        }

        for (int i = pathCount - 1; i >= 0; i--)
        {
            int index = reversePath[i];
            result.Add(CellToWorld(new Vector2Int(index % columns, index / columns)));
        }
    }

    private Vector2Int FindNearestOpen(Vector2Int origin)
    {
        Vector2Int best = origin; int bestDistance = int.MaxValue;
        for (int index = 0; index < openCells.Length; index++)
        {
            if (!openCells[index]) continue;
            var c = new Vector2Int(index % columns, index / columns);
            int distance = Mathf.Abs(c.x - origin.x) + Mathf.Abs(c.y - origin.y);
            if (distance < bestDistance) { bestDistance = distance; best = c; }
        }
        return bestDistance == int.MaxValue ? origin : best;
    }

    private void EnsureSearchCapacity(int count)
    {
        if (searchCosts.Length == count) return;
        searchCosts = new float[count];
        searchParents = new int[count];
        searchStamps = new int[count];
        closedStamps = new int[count];
        heapPositions = new int[count];
        searchHeap = new int[count];
        reversePath = new int[count];
        searchGeneration = 0;
    }

    private void BeginSearch()
    {
        // Reaching a target can leave unvisited cells in the heap.
        searchHeapCount = 0;
        unchecked { searchGeneration++; }
        if (searchGeneration != 0) return;
        System.Array.Clear(searchStamps, 0, searchStamps.Length);
        System.Array.Clear(closedStamps, 0, closedStamps.Length);
        searchGeneration = 1;
    }

    private void HeapPush(int cellIndex, int startX, int startY, int targetX, int targetY,
        int initialX, int initialY, Vector2 direction)
    {
        int position = searchHeapCount++;
        searchHeap[position] = cellIndex;
        heapPositions[cellIndex] = position;
        HeapBubbleUp(position, startX, startY, targetX, targetY, initialX, initialY, direction);
    }

    private int HeapPop(int startX, int startY, int targetX, int targetY, Vector2 direction)
    {
        int result = searchHeap[0];
        int last = searchHeap[--searchHeapCount];
        if (searchHeapCount > 0)
        {
            searchHeap[0] = last;
            heapPositions[last] = 0;
            HeapBubbleDown(0, startX, startY, targetX, targetY, direction);
        }
        return result;
    }

    private void HeapDecreaseKey(int cellIndex, int startX, int startY, int targetX, int targetY, Vector2 direction)
    {
        HeapBubbleUp(heapPositions[cellIndex], startX, startY, targetX, targetY, startX, startY, direction);
    }

    private void HeapBubbleUp(int position, int startX, int startY, int targetX, int targetY,
        int initialX, int initialY, Vector2 direction)
    {
        while (position > 0)
        {
            int parent = (position - 1) / 2;
            if (CompareCells(searchHeap[position], searchHeap[parent], startX, startY, targetX, targetY,
                    initialX, initialY, direction) >= 0) break;
            SwapHeapEntries(position, parent);
            position = parent;
        }
    }

    private void HeapBubbleDown(int position, int startX, int startY, int targetX, int targetY, Vector2 direction)
    {
        while (true)
        {
            int left = position * 2 + 1;
            if (left >= searchHeapCount) return;
            int right = left + 1;
            int best = right < searchHeapCount && CompareCells(searchHeap[right], searchHeap[left],
                startX, startY, targetX, targetY, startX, startY, direction) < 0 ? right : left;
            if (CompareCells(searchHeap[best], searchHeap[position], startX, startY, targetX, targetY,
                    startX, startY, direction) >= 0) return;
            SwapHeapEntries(position, best);
            position = best;
        }
    }

    private int CompareCells(int first, int second, int startX, int startY, int targetX, int targetY,
        int initialX, int initialY, Vector2 direction)
    {
        float firstScore = SearchScore(first, startX, startY, targetX, targetY, initialX, initialY, direction);
        float secondScore = SearchScore(second, startX, startY, targetX, targetY, initialX, initialY, direction);
        int scoreComparison = firstScore.CompareTo(secondScore);
        return scoreComparison != 0 ? scoreComparison : first.CompareTo(second);
    }

    private float SearchScore(int cellIndex, int startX, int startY, int targetX, int targetY,
        int initialX, int initialY, Vector2 direction)
    {
        int x = cellIndex % columns;
        int y = cellIndex / columns;
        float score = searchCosts[cellIndex] + Mathf.Abs(x - targetX) + Mathf.Abs(y - targetY);
        if (direction.sqrMagnitude > 0.001f)
        {
            Vector2 step = new Vector2(x - initialX, y - initialY).normalized;
            score -= Vector2.Dot(step, direction) * 0.001f;
        }
        return score;
    }

    private void SwapHeapEntries(int firstPosition, int secondPosition)
    {
        int first = searchHeap[firstPosition];
        int second = searchHeap[secondPosition];
        searchHeap[firstPosition] = second;
        searchHeap[secondPosition] = first;
        heapPositions[first] = secondPosition;
        heapPositions[second] = firstPosition;
    }

    private Vector2Int WorldToCellUnclamped(Vector3 worldPosition)
    {
        Vector3 local = transform.InverseTransformPoint(worldPosition);
        return new Vector2Int(Mathf.FloorToInt(local.x / cellSize), Mathf.FloorToInt(local.z / cellSize));
    }

    private static int Manhattan(Vector2Int a, Vector2Int b) => Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);

#if UNITY_EDITOR
    private void OnDisable() => maskRuns.ReleaseMesh();

    private void OnDrawGizmos()
    {
        EnsureCellData();
        var firstCenter = new Vector3(cellSize * .5f, pathHeight, cellSize * .5f);
        var matrix = transform.localToWorldMatrix * Matrix4x4.TRS(firstCenter,
            Quaternion.Euler(90f, 0f, 0f), Vector3.one * cellSize);
        maskRuns.Draw(this, openCells, columns, matrix, new Color(.2f, .8f, 1f, .25f));
    }
#endif
}
