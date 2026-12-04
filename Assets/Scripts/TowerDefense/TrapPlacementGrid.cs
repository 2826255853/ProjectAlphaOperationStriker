using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Developer-authored grid for trap placement. The local X/Z plane is the grid.
/// Availability is edited in the custom inspector (row-major openCells array) or
/// painted directly in the Scene view via TrapPlacementGridEditor.
/// </summary>
public sealed class TrapPlacementGrid : MonoBehaviour
{
    public enum SurfaceKind { Legacy = 0, Ground = 1, Road = 2, Platform = 3, InterceptionRoad = 4 }

    [Header("Grid layout")]
    [SerializeField, Tooltip("放置表面类型；Legacy 按旧网格名称识别，兼容已有场景。")]
    private SurfaceKind surfaceKind;
    [SerializeField, Min(1)] private int columns = 16;
    [SerializeField, Min(1)] private int rows = 10;
    [SerializeField, Min(0.01f)] private float cellSize = 1f;
    [SerializeField] private float placementHeight;
    [SerializeField] private Transform trapParent;

    [Header("Surface category")]
    [SerializeField, Tooltip("表面类别：Ground=地面/道路/高台（旧网格默认值），Wall=指定墙面网格。显式配置，不靠对象名或旋转角推断。")]
    private TrapMountType surfaceType = TrapMountType.Ground;
    [SerializeField, Tooltip("墙面网格绑定的静态墙体碰撞体；墙面支撑校验与遮挡判定使用。")]
    private Collider supportCollider;
    [SerializeField, Min(0f), Tooltip("墙面贴合与网格绘制偏移（米）；不影响地面 placementHeight 语义。")]
    private float surfaceOffset = 0.01f;

    [Header("Wall support and clearance validation")]
    [SerializeField, Min(0.01f), Tooltip("墙面支撑检测距离（米）：自格面沿 -法线 采样，允许支撑面与网格平面有小量偏移。")]
    private float wallSupportProbeDistance = 0.1f;
    [SerializeField, Range(0.5f, 45f), Tooltip("支撑命中法线与网格法线的最大夹角容差（度）。")]
    private float wallSupportNormalTolerance = 5f;
    [SerializeField, Range(0f, 0.45f), Tooltip("支撑采样点自格边向内缩进的比例；0.15 表示缩进 15% 格宽。")]
    private float wallSupportInsetRatio = 0.15f;
    [SerializeField, Min(0f), Tooltip("怪物通行净空高度（米）：墙面实体侵入该高度带且与道路格重叠即判定冲突。")]
    private float monsterClearanceHeight = 2f;

    [Header("Developer-authored availability")]
    [Tooltip("One entry per cell, row-major (x + y * columns). True means a trap may be placed there.")]
    [SerializeField] private bool[] openCells;
    [SerializeField, Tooltip("兼容旧道路网格的标记；道路上的陷阱碰撞体设为触发器，避免阻挡移动。")]
    private bool walkableTrapsOnly;

    private readonly Dictionary<Vector2Int, TrapInstance> occupiedCells = new Dictionary<Vector2Int, TrapInstance>();
    private readonly HashSet<TrapInstance> placedTraps = new HashSet<TrapInstance>();
    private readonly Collider[] overlapBuffer = new Collider[64];
    private readonly Vector3[] installCorners = new Vector3[8];
    private readonly Vector3[] probeBuffer = new Vector3[5];
    private MonsterPathGrid cachedPathGrid;

    private readonly GridMaskRuns maskRuns = new GridMaskRuns();

    // Coordinates stay on the authored lattice, including for legacy full-map masks.
    public IReadOnlyList<RectInt> OpenRuns
    {
        get { EnsureCellData(); return maskRuns.Get(openCells, columns); }
    }
    internal Dictionary<Vector2Int, TrapInstance>.KeyCollection OccupiedCells => occupiedCells.Keys;
    internal int MaskRevision => maskRuns.Revision;
    internal int VisualRevision { get; private set; }

    private void InvalidateMask()
    {
        maskRuns.Invalidate();
        VisualRevision++;
    }

    public int Columns => columns;
    public int Rows => rows;
    public float CellSize => cellSize;
    public float PlacementHeight => placementHeight;
    public SurfaceKind Surface => surfaceKind != SurfaceKind.Legacy ? surfaceKind
        : gameObject.name == "TrapPlacementGrid_Platform" ? SurfaceKind.Platform
        : walkableTrapsOnly || gameObject.name == "TrapPlacementGrid_Road" ? SurfaceKind.Road
        : SurfaceKind.Ground;
    public bool IsInterceptionRoad => Surface == SurfaceKind.InterceptionRoad;
    private bool RequiresWalkableTrap => SurfaceType == TrapMountType.Ground && Surface == SurfaceKind.Road;

    /// <summary>Installation surface category. Wall grids only accept Wall traps.</summary>
    public TrapMountType SurfaceType => surfaceType;
    public bool IsWallSurface => surfaceType == TrapMountType.Wall;
    public bool IsCeilingSurface => surfaceType == TrapMountType.Ceiling;
    public bool IsMountedSurface => IsWallSurface || IsCeilingSurface;
    public Collider SupportCollider => supportCollider;
    public float SurfaceOffset => Mathf.Max(0f, surfaceOffset);

    /// <summary>Outward-facing normal of the placement surface (+Z of the grid).</summary>
    public Vector3 SurfaceNormal => transform.forward;

    /// <summary>Unified category matching used by placement, painting and validation.</summary>
    public bool SupportsDefinition(TrapDefinition definition) => surfaceType.SupportsDefinition(definition);
    /// <summary>Wall support sampling distance, in metres, along -SurfaceNormal.</summary>
    public float WallSupportProbeDistance => Mathf.Max(0.01f, wallSupportProbeDistance);
    /// <summary>Allowed angle between the support hit normal and the grid normal.</summary>
    public float WallSupportNormalToleranceDegrees => Mathf.Clamp(wallSupportNormalTolerance, 0.5f, 45f);
    /// <summary>Fraction of a cell trimmed from each edge before support sampling.</summary>
    public float WallSupportInsetRatio => Mathf.Clamp(wallSupportInsetRatio, 0f, 0.45f);
    /// <summary>Vertical band above the road surface that a wall entity must not intrude.</summary>
    public float MonsterClearanceHeight => Mathf.Max(0f, monsterClearanceHeight);
    /// <summary>Optional path-grid override; keeps validation testable without scene lookups.</summary>
    public MonsterPathGrid PathGridOverride { get; set; }

    public MonsterPathGrid PermissionGrid => Surface == SurfaceKind.Platform || IsMountedSurface ? null : ResolvePathGrid();

    public bool TryGetPermissionCell(Vector2Int cell, out MonsterPathGrid owner, out Vector2Int permissionCell)
    {
        owner = PermissionGrid;
        permissionCell = default;
        return owner != null && IsInside(cell) && owner.TryWorldToCell(CellToWorld(cell), out permissionCell);
    }

    public bool Allows(Vector2Int cell, GridPermission permission)
    {
        if (permission == GridPermission.TrapPlacement) return IsOpen(cell);
        return TryGetPermissionCell(cell, out var owner, out var mapped) && owner.Allows(mapped, permission);
    }

    public void SetPermission(Vector2Int cell, GridPermission permission, bool enabled)
    {
        if (TryGetPermissionCell(cell, out var owner, out var mapped)) owner.SetPermission(mapped, permission, enabled);
        if (permission == GridPermission.TrapPlacement && !IsInterceptionRoad) SetOpen(cell, enabled);
    }

    public IReadOnlyCollection<TrapInstance> PlacedTraps => placedTraps;

    /// <summary>True when this grid created/manages the given trap instance.</summary>
    public bool OwnsTrap(TrapInstance trap) => trap != null && placedTraps.Contains(trap);

    /// <summary>
    /// Initializes an independent placement mask. The caller supplies a snapshot,
    /// so this grid never needs to reference the monster path grid at runtime.
    /// </summary>
    public void ConfigureLayout(int newColumns, int newRows, float newCellSize, float newHeight, bool[] openCellSnapshot,
        SurfaceKind newSurfaceKind = SurfaceKind.Legacy)
    {
        ConfigureLayout(newColumns, newRows, newCellSize, newHeight, openCellSnapshot, newSurfaceKind,
            TrapMountType.Ground);
    }

    /// <summary>
    /// Wall-aware layout entry point. Ground callers keep using the legacy
    /// overload above; nothing changes for existing grids.
    /// </summary>
    public void ConfigureLayout(int newColumns, int newRows, float newCellSize, float newHeight, bool[] openCellSnapshot,
        SurfaceKind newSurfaceKind, TrapMountType newSurfaceType, Collider newSupportCollider = null,
        float newSurfaceOffset = 0.01f)
    {
        InvalidateMask();
        surfaceType = newSurfaceType;
        supportCollider = newSupportCollider;
        surfaceOffset = Mathf.Max(0f, newSurfaceOffset);
        surfaceKind = newSurfaceKind;
        columns = Mathf.Max(1, newColumns);
        rows = Mathf.Max(1, newRows);
        cellSize = Mathf.Max(0.01f, newCellSize);
        placementHeight = newHeight;
        openCells = new bool[columns * rows];
        if (openCellSnapshot != null)
            System.Array.Copy(openCellSnapshot, openCells, Mathf.Min(openCellSnapshot.Length, openCells.Length));
        EnsureCellData();
        RebuildOccupancy();
    }

    public bool HasSameOpenCells(bool[] other)
    {
        EnsureCellData();
        if (other == null || other.Length != openCells.Length) return false;
        for (int i = 0; i < openCells.Length; i++) if (openCells[i] != other[i]) return false;
        return true;
    }

    private void Awake()
    {
        EnsureCellData();
        RebuildOccupancy();
    }

    private void OnEnable()
    {
        // Also runs in the editor, allowing scene-authored traps to be edited
        // immediately after a domain reload or scene reopen.
        EnsureCellData();
        RebuildOccupancy();
    }

    private void OnValidate()
    {
        InvalidateMask();
        columns = Mathf.Max(1, columns);
        rows = Mathf.Max(1, rows);
        cellSize = Mathf.Max(0.01f, cellSize);
        EnsureCellData();
    }

    public void EnsureCellData()
    {
        int count = columns * rows;
        if (openCells != null && openCells.Length == count) return;
        var previous = openCells;
        openCells = new bool[count];
        InvalidateMask();
        if (previous != null) System.Array.Copy(previous, openCells, Mathf.Min(previous.Length, openCells.Length));
    }

    /// <summary>Reconstructs runtime/editor occupancy from serialized TrapInstance data.</summary>
    public void RebuildOccupancy()
    {
        VisualRevision++;
        occupiedCells.Clear();
        placedTraps.Clear();
        var traps = new List<TrapInstance>(GetComponentsInChildren<TrapInstance>(true));
        if (trapParent != null && trapParent != transform)
        {
            var externalTraps = trapParent.GetComponentsInChildren<TrapInstance>(true);
            for (int i = 0; i < externalTraps.Length; i++)
                if (!traps.Contains(externalTraps[i])) traps.Add(externalTraps[i]);
        }
        foreach (var trap in traps)
        {
            if (trap == null || trap.Definition == null || !IsInside(trap.OriginCell)) continue;
            // Scene-authored traps may have been saved with the old cell-center
            // placement. Re-align their root so the model and every collider
            // follow the grid intersection coordinate after loading.
            if (!TryGetFootprint(trap.Definition, out Vector2Int footprint)) continue;
            // One shared pose for spawn, preview, rebuild and painting keeps a
            // reloaded wall trap on the same wall spot instead of dropping it
            // back to a ground anchor.
            GetPlacementPose(trap.OriginCell, trap.Definition, out Vector3 posePosition, out Quaternion poseRotation);
            trap.transform.SetPositionAndRotation(posePosition, poseRotation);
            MakeTrapPassableIfRequired(trap.gameObject, trap.Definition);
            if ((trap.Definition.WalkableFloorTrap || IsMountedSurface)
                && !CanPlaceTrap(trap.OriginCell, trap.Definition, trap, null, out _)) continue;
            bool valid = true;
            for (int y = 0; y < footprint.y && valid; y++)
            for (int x = 0; x < footprint.x; x++)
            {
                Vector2Int cell = trap.OriginCell + new Vector2Int(x, y);
                if (!IsInside(cell) || occupiedCells.ContainsKey(cell)) { valid = false; break; }
            }
            if (!valid) continue;
            placedTraps.Add(trap);
            trap.OwnerGrid = this;
            for (int y = 0; y < footprint.y; y++)
            for (int x = 0; x < footprint.x; x++)
                occupiedCells[trap.OriginCell + new Vector2Int(x, y)] = trap;
        }
    }

    public bool IsInside(Vector2Int cell) => cell.x >= 0 && cell.x < columns && cell.y >= 0 && cell.y < rows;

    public bool IsOpen(Vector2Int cell)
    {
        EnsureCellData();
        if (!IsInside(cell) || !openCells[cell.x + cell.y * columns]) return false;
        if (!TryGetPermissionCell(cell, out var owner, out var mapped)) return !IsInterceptionRoad;
        return owner.AllowsPlacement(mapped, !IsInterceptionRoad);
    }

    public bool IsOccupied(Vector2Int cell) => occupiedCells.ContainsKey(cell);

    public bool IsOpenForTrap(Vector2Int cell, TrapDefinition definition) => IsOpen(cell) && AllowsOpenCell(definition);

    internal bool IsFootprintOpen(Vector2Int origin, Vector2Int footprint)
    {
        for (int y = 0; y < footprint.y; y++)
        for (int x = 0; x < footprint.x; x++)
            if (!IsOpen(origin + new Vector2Int(x, y))) return false;
        return true;
    }

    internal bool TryGetPreviewOrigin(Vector3 hit, Vector2Int footprint, out Vector2Int origin)
    {
        origin = NearestFootprintOrigin(hit, footprint);
        // The origin and the crosshair can both be outside a sparse grid.
        // Only inspect the part of the footprint inside its authored rectangle.
        int endX = Mathf.Min(columns, origin.x + footprint.x);
        int endY = Mathf.Min(rows, origin.y + footprint.y);
        for (int y = Mathf.Max(0, origin.y); y < endY; y++)
        for (int x = Mathf.Max(0, origin.x); x < endX; x++)
            if (IsOpen(new Vector2Int(x, y))) return true;
        return false;
    }

    internal bool AllowsOpenCell(TrapDefinition definition) => SupportsDefinition(definition)
        && (SurfaceType == TrapMountType.Wall || Surface != SurfaceKind.Platform || definition.AllowsPlatformPlacement);

    public bool TryGetFootprint(TrapDefinition definition, out Vector2Int footprint)
    {
        footprint = Vector2Int.one;
        if (definition == null) return false;
        Vector3 scale = transform.lossyScale;
        if (definition.WalkableFloorTrap && (Vector3.Dot(transform.up, Vector3.up) < 0.999f
            || Mathf.Abs(Mathf.Abs(scale.x) - Mathf.Abs(scale.z)) > 0.001f)) return false;
        return definition.TryGetFootprint(cellSize * Mathf.Abs(scale.x), out footprint);
    }

    public bool CanPlaceTrap(Vector2Int origin, TrapDefinition definition, out string failure)
    {
        return CanPlaceTrap(origin, definition, null, null, out failure);
    }

    /// <summary>
    /// Placement validation shared by editor painting, runtime placement and
    /// atomic batch placement. <paramref name="ignoreInstance"/> and
    /// <paramref name="ignoreRoot"/> let the creation path re-validate itself
    /// without its own freshly built body counting as a conflicting entity.
    /// </summary>
    public bool CanPlaceTrap(Vector2Int origin, TrapDefinition definition, TrapInstance ignoreInstance,
        GameObject ignoreRoot, out string failure)
    {
        failure = string.Empty;
        if (definition == null)
        {
            failure = "No trap definition selected.";
            return false;
        }
        // Category interception runs before any geometry work so wall traps can
        // never land on ground grids (and vice versa) through a stale mask.
        if (!SupportsDefinition(definition))
        {
            failure = SurfaceType.DescribeMismatch();
            return false;
        }
        if (IsMountedSurface && supportCollider == null)
        {
            failure = "贴面网格未绑定支撑碰撞体。";
            return false;
        }
        if (definition != null && SurfaceType == TrapMountType.Ground
            && Surface == SurfaceKind.Platform && !definition.AllowsPlatformPlacement)
        {
            failure = "地刺等地面陷阱只能放置在地面或道路上，不能放在高台。";
            return false;
        }
        if (!TryGetFootprint(definition, out Vector2Int footprint))
        {
            failure = "Trap dimensions do not fit this grid.";
            return false;
        }
        if (!IsFootprintOpen(origin, footprint))
        {
            failure = "Trap footprint is outside the available floor.";
            return false;
        }
        for (int y = 0; y < footprint.y; y++)
        for (int x = 0; x < footprint.x; x++)
        {
            Vector2Int cell = origin + new Vector2Int(x, y);
            if (IsOccupied(cell)) { failure = "Trap footprint is occupied."; return false; }
        }
        if ((IsInterceptionRoad || definition.WalkableFloorTrap) && !HasFloorSupport(origin, footprint, definition))
        {
            failure = "Ground spikes require a flat supporting floor.";
            return false;
        }
        if (OverlapsAnotherGrid(origin, footprint, definition))
        {
            failure = "Trap overlaps an occupied footprint on another grid.";
            return false;
        }
        // Wall-specific checks run after the shared footprint rules so a wall
        // trap is never rejected for a support/clearance reason when it already
        // failed the cheaper category or occupancy test.
        if (IsMountedSurface && !HasWallSupport(origin, footprint, definition, out failure)) return false;
        if ((IsMountedSurface || definition.HasExplicitInstallBounds)
            && ConflictsWithSolidEntity(origin, footprint, definition, ignoreInstance, ignoreRoot, out failure)) return false;
        if (IsMountedSurface && ConflictsWithMonsterClearance(origin, footprint, definition, out failure)) return false;
        return true;
    }

    /// <summary>
    /// Wall support test. Every covered cell probes its centre plus four inset
    /// corners inward along -SurfaceNormal; all of them must land on the bound
    /// support collider with a matching normal. A hole, a detached grid or a
    /// tilted backing wall therefore fails instead of silently placing a trap
    /// that hangs in mid air.
    /// </summary>
    public bool HasWallSupport(Vector2Int origin, Vector2Int footprint, TrapDefinition definition, out string failure)
        => HasSurfaceSupport(origin, footprint, definition, out failure);

    public bool HasSurfaceSupport(Vector2Int origin, Vector2Int footprint, TrapDefinition definition, out string failure)
    {
        failure = string.Empty;
        if (!IsMountedSurface) return true;
        SyncPhysicsForEditorValidation();
        if (IsCeilingSurface && (Vector3.Dot(SurfaceNormal, Vector3.down) < 0.999f
            || supportCollider == null || !supportCollider.enabled || !supportCollider.gameObject.isStatic
            || supportCollider.isTrigger || !(supportCollider is BoxCollider)
            || supportCollider.transform.lossyScale.x <= 0f || supportCollider.transform.lossyScale.y <= 0f
            || supportCollider.transform.lossyScale.z <= 0f
            || Vector3.Dot(supportCollider.transform.up, Vector3.up) < 0.999f))
        {
            failure = "天花板需要水平、静态、正缩放的盒体底面支撑。";
            return false;
        }
        if (supportCollider == null)
        {
            failure = "贴面网格未绑定支撑碰撞体。";
            return false;
        }
        SurfaceAxes(out Vector3 right, out Vector3 up);
        Vector3 normal = SurfaceNormal;
        float inset = cellSize * WallSupportInsetRatio;
        float castDistance = WallSupportProbeDistance + SurfaceOffset + 0.05f;
        float allowedCos = Mathf.Cos(WallSupportNormalToleranceDegrees * Mathf.Deg2Rad);
        for (int y = 0; y < footprint.y; y++)
        for (int x = 0; x < footprint.x; x++)
        {
            Vector2Int cell = origin + new Vector2Int(x, y);
            // CellOriginToWorld already includes surfaceOffset, so the probe starts
            // just off the wall face and may use the full probe distance inward.
            TrapPlacementGeometry.FillCellProbePattern(CellOriginToWorld(cell), right, up, cellSize, inset, probeBuffer);
            for (int i = 0; i < probeBuffer.Length; i++)
            {
                if (TryFindSupportHit(probeBuffer[i] + normal * 0.02f, -normal, castDistance + 0.02f, normal, allowedCos))
                    continue;
                failure = $"支撑不足：格 {cell} 的采样点未命中绑定支撑体的正面。";
                return false;
            }
        }
        return true;
    }

    /// <summary>
    /// True when the bound support collider is present along the probe with an
    /// aligned normal. Other wall-mounted colliders are checked separately as
    /// installation conflicts and must not mask this support result.
    /// </summary>
    private bool TryFindSupportHit(Vector3 start, Vector3 direction, float distance, Vector3 expectedNormal,
        float allowedCos)
    {
        // The support query answers whether the authored backing collider is
        // present. Unrelated wall-mounted props (buttons, trim, etc.) must not
        // hide that backing surface from the probe; actual installation still
        // checks those props separately against the trap's solid bounds.
        if (supportCollider == null) return false;
        if (!supportCollider.Raycast(new Ray(start, direction), out RaycastHit hit, distance)) return false;
        return Vector3.Dot(hit.normal, expectedNormal) >= allowedCos;
    }

    /// <summary>
    /// True when the collider belongs to the bound backing wall, including
    /// compound walls whose colliders live on child objects. Callers must rule
    /// out real entities first, because traps are commonly parented directly to
    /// the grid object and would otherwise be mistaken for wall geometry.
    /// </summary>
    public bool IsSupportCollider(Collider candidate)
    {
        if (candidate == null || supportCollider == null) return false;
        if (candidate == supportCollider) return true;
        Transform wall = supportCollider.transform;
        Transform other = candidate.transform;
        return other.IsChildOf(wall) || wall.IsChildOf(other);
    }

    /// <summary>
    /// Rejects installation when the trap's solid body would overlap another
    /// trap, a protruding wall-corner prop or the player. Ghost previews, the
    /// trap being validated and the bound backing wall are excluded; visual
    /// effect ranges never take part. Thin floor contact at a wall trap's
    /// lower edge is tolerated within the small platform seam allowance.
    /// </summary>
    public bool ConflictsWithSolidEntity(Vector2Int origin, Vector2Int footprint, TrapDefinition definition,
        TrapInstance ignoreInstance, GameObject ignoreRoot, out string failure)
    {
        failure = string.Empty;
        if (definition == null) return false;
        SyncPhysicsForEditorValidation();
        GetPlacementPose(origin, definition, out Vector3 anchor, out Quaternion rotation);
        definition.ResolveInstallBounds(footprint, CellWorldSize, out Vector3 localCenter, out Vector3 halfExtents);
        Vector3 boxCenter = anchor + rotation * localCenter;
        int count = Physics.OverlapBoxNonAlloc(boxCenter, halfExtents, overlapBuffer, rotation,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Collider other = overlapBuffer[i];
            if (other == null || other.isTrigger) continue;
            if (other.GetComponentInParent<TrapPlacementPreview>() != null) continue;
            // Traps are parented to the grid by default, so the backing-wall
            // test must run only after real entities are excluded; otherwise a
            // placed trap's collider would look like part of the wall and every
            // later placement would silently ignore it.
            if (ignoreRoot != null
                && (other.transform == ignoreRoot.transform || other.transform.IsChildOf(ignoreRoot.transform))) continue;
            TrapInstance trap = other.GetComponentInParent<TrapInstance>();
            if (ignoreInstance != null && trap == ignoreInstance) continue;
            if (trap != null)
            {
                // Wall and ground traps occupy independent installation surfaces.
                // Keep same-category collision checks, but ignore a classified
                // trap from the other category even when its body overlaps.
                if (trap.Definition != null
                    && trap.Definition.MountType != definition.MountType) continue;
                failure = "实体冲突：安装位置与已有陷阱重叠。";
                return true;
            }
            // Installation supports belong to their own surface category. A
            // ceiling slab must not block a ground or wall installation that
            // happens to share its footprint (and vice versa).
            if (IsOtherMountSupportCollider(other, definition.MountType)) continue;
            if (IsSupportCollider(other)) continue;
            if (other.GetComponentInParent<PlayerHealth>() != null
                || other.GetComponentInParent<FirstPersonController>() != null)
            {
                failure = "实体冲突：安装位置与玩家重叠。";
                return true;
            }
            // Bounds-level overlap alone is too eager (a floor slab under the
            // wall, a neighbouring wall's AABB). Require the collider's solid
            // surface to actually reach inside the installation box.
            Vector3 closest = other.ClosestPoint(boxCenter);
            // A wall trap's lower edge can be within a few centimetres of a
            // thin road/floor slab at the platform base. Treat a slab that is
            // entirely below the body as contact, while still rejecting props
            // that protrude materially into the solid installation body.
            if (IsMinorWallFloorContact(other, boxCenter, halfExtents)) continue;
            if (!TrapPlacementGeometry.PointInOrientedBox(closest, boxCenter, rotation, halfExtents, 0.005f)) continue;
            failure = $"实体冲突：安装位置被 {other.name} 占用。";
            return true;
        }
        return false;
    }

    private bool IsOtherMountSupportCollider(Collider candidate, TrapMountType definitionType)
    {
        if (candidate == null) return false;
        foreach (TrapPlacementGrid grid in FindObjectsByType<TrapPlacementGrid>(FindObjectsSortMode.None))
        {
            if (grid == null || grid == this || grid.SupportCollider == null
                || grid.SurfaceType == definitionType) continue;
            Collider support = grid.SupportCollider;
            if (candidate == support || candidate.transform.IsChildOf(support.transform)) return true;
        }
        return false;
    }

    private bool IsMinorWallFloorContact(Collider other, Vector3 boxCenter, Vector3 halfExtents)
    {
        if (!IsWallSurface || other == null) return false;
        float installationBottom = boxCenter.y - halfExtents.y;
        return other.bounds.max.y <= installationBottom + 0.025f;
    }

    /// <summary>
    /// Wall traps must not intrude into the clearance band monsters use to walk.
    /// Only the authored road mask takes part; attack coverage may still face the
    /// road. Ground traps keep their existing rules and are skipped.
    /// </summary>
    public bool ConflictsWithMonsterClearance(Vector2Int origin, Vector2Int footprint, TrapDefinition definition,
        out string failure)
    {
        failure = string.Empty;
        if (definition == null) return false;
        if (definition.SkipMonsterClearanceCheck) return false;
        MonsterPathGrid pathGrid = ResolvePathGrid();
        if (pathGrid == null) return false;
        GetPlacementPose(origin, definition, out Vector3 anchor, out Quaternion rotation);
        definition.ResolveInstallBounds(footprint, CellWorldSize, out Vector3 localCenter, out Vector3 halfExtents);
        Vector3 boxCenter = anchor + rotation * localCenter;
        TrapPlacementGeometry.GetWorldVerticalSpan(boxCenter, rotation, halfExtents, out float bottom, out float top);
        float bandBottom = pathGrid.PathHeight;
        float bandTop = bandBottom + MonsterClearanceHeight;
        // Hanging entirely above the walking band (or entirely below it) is fine.
        if (bottom >= bandTop - 0.001f || top <= bandBottom + 0.001f) return false;
        TrapPlacementGeometry.FillBoxCorners(boxCenter, rotation, halfExtents, installCorners);
        for (int i = 0; i <= installCorners.Length; i++)
        {
            Vector3 sample = i == installCorners.Length ? boxCenter : installCorners[i];
            if (!pathGrid.TryWorldToCell(sample, out Vector2Int cell) || !pathGrid.IsOpen(cell)) continue;
            failure = $"占据通道：陷阱实体侵入道路格 {cell} 的怪物通行净空。";
            return true;
        }
        return false;
    }

    /// <summary>
    /// Editor-side tools create and move objects and immediately validate them in
    /// the same frame. Play Mode keeps its transforms synchronised automatically,
    /// but the editor needs an explicit push before raycasts and overlap queries
    /// see the fresh collider state.
    /// </summary>
    private static void SyncPhysicsForEditorValidation()
    {
        if (!Application.isPlaying) Physics.SyncTransforms();
    }

    private MonsterPathGrid ResolvePathGrid()
    {
        if (PathGridOverride != null) return PathGridOverride;
        if (cachedPathGrid == null) cachedPathGrid = FindAnyObjectByType<MonsterPathGrid>();
        return cachedPathGrid;
    }

    public Quaternion GetTrapWorldRotation(TrapDefinition definition)
    {
        // Wall traps inherit the grid orientation so they face away from the
        // wall; LocalRotation then only corrects the authored model axes.
        // Ground traps keep the historical behavior exactly as before.
        if (IsMountedSurface) return transform.rotation * definition.LocalRotation;
        return definition.WalkableFloorTrap
            ? transform.rotation * definition.LocalRotation : definition.LocalRotation;
    }

    private bool OverlapsAnotherGrid(Vector2Int origin, Vector2Int footprint, TrapDefinition definition)
    {
        Vector3 center = TrapWorldPosition(origin, footprint);
        SurfaceAxes(out Vector3 right, out Vector3 forward);
        Vector2 half = new Vector2(footprint.x * CellWorldSize.x, footprint.y * CellWorldSize.y) * 0.5f;
        // Scene editing can inspect instances before play-mode OnEnable registration.
        IReadOnlyCollection<TrapInstance> candidates = Application.isPlaying ? TrapInstance.ActiveTraps
            : FindObjectsByType<TrapInstance>(FindObjectsSortMode.None);
        if (candidates.Count == 0) return false;
        foreach (TrapInstance other in candidates)
        {
            if (!other.isActiveAndEnabled || other.Definition == null) continue;
            TrapPlacementGrid owner = other.OwnerGrid != null ? other.OwnerGrid : other.GetComponentInParent<TrapPlacementGrid>();
            if (owner == null || owner == this) continue;
            // Installation categories have independent occupancy. Do not let a
            // wall footprint block a ground footprint (or the reverse), even
            // when their world-space rectangles overlap across grids.
            if (definition.MountType != other.Definition.MountType) continue;
            if (!owner.TryGetFootprint(other.Definition, out Vector2Int otherFootprint)) continue;
            Vector3 delta = other.transform.position - center;
            if (Mathf.Abs(IsCeilingSurface ? Vector3.Dot(delta, SurfaceNormal) : delta.y) > 0.15f) continue;
            owner.SurfaceAxes(out Vector3 otherRight, out Vector3 otherForward);
            Vector2 otherHalf = new Vector2(otherFootprint.x * owner.CellWorldSize.x,
                otherFootprint.y * owner.CellWorldSize.y) * 0.5f;
            bool Separated(Vector3 axis)
            {
                float extent = Mathf.Abs(Vector3.Dot(right, axis)) * half.x + Mathf.Abs(Vector3.Dot(forward, axis)) * half.y
                    + Mathf.Abs(Vector3.Dot(otherRight, axis)) * otherHalf.x + Mathf.Abs(Vector3.Dot(otherForward, axis)) * otherHalf.y;
                return Mathf.Abs(Vector3.Dot(delta, axis)) >= extent - 0.001f;
            }
            if (!Separated(right) && !Separated(forward) && !Separated(otherRight) && !Separated(otherForward)) return true;
        }
        return false;
    }

    private bool HasFloorSupport(Vector2Int origin, Vector2Int footprint, TrapDefinition definition)
    {
        Vector3 center = TrapWorldPosition(origin, footprint);
        // Sample the entire 2m plate at 0.5m intervals, including its edges.
        Vector2 physicalSize = definition.WorldFootprint != Vector2.zero ? definition.WorldFootprint
            : new Vector2(footprint.x * cellSize * Mathf.Abs(transform.lossyScale.x),
                footprint.y * cellSize * Mathf.Abs(transform.lossyScale.z));
        float halfX = physicalSize.x * 0.5f - 0.01f;
        float halfZ = physicalSize.y * 0.5f - 0.01f;
        Quaternion rotation = GetTrapWorldRotation(definition);
        for (int z = 0; z <= 4; z++)
        for (int x = 0; x <= 4; x++)
        {
            Vector3 point = center + rotation * new Vector3(
                Mathf.Lerp(-halfX, halfX, x / 4f), 0f, Mathf.Lerp(-halfZ, halfZ, z / 4f));
            bool supported = false;
            foreach (RaycastHit hit in Physics.RaycastAll(point + Vector3.up * 0.1f, Vector3.down,
                0.15f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.GetComponentInParent<TrapInstance>() != null
                    || hit.collider.GetComponentInParent<EnemyHealth>() != null
                    || hit.collider.GetComponentInParent<PlayerHealth>() != null) continue;
                if (Vector3.Dot(hit.normal, Vector3.up) >= 0.98f
                    && Mathf.Abs(hit.point.y - point.y) <= 0.035f) supported = true;
            }
            if (!supported) return false;
        }
        return true;
    }

    /// <summary>Returns the trap occupying a cell, if any.</summary>
    public bool TryGetTrapAtCell(Vector2Int cell, out TrapInstance instance)
    {
        return occupiedCells.TryGetValue(cell, out instance) && instance != null;
    }

    public void SetOpen(Vector2Int cell, bool open)
    {
        EnsureCellData();
        if (!IsInside(cell)) return;
        int index = cell.x + cell.y * columns;
        if (openCells[index] == open) return;
        openCells[index] = open;
        InvalidateMask();
    }

    public Vector3 CellToWorld(Vector2Int cell) => transform.TransformPoint(CellToLocal(cell));

    internal Vector3 CellToLocal(Vector2Int cell)
    {
        // Wall markers and gizmos are centered inside each cell so the first
        // row no longer extends below the support's lower edge and the last
        // row reaches the platform top. The grid transform itself remains the
        // lower-left boundary, which keeps cell lookup and footprint bounds
        // unchanged. Ground grids retain their historical anchor convention.
        return IsMountedSurface
            ? new Vector3((cell.x + 0.5f) * cellSize, (cell.y + 0.5f) * cellSize, SurfaceOffset)
            : new Vector3(cell.x * cellSize, placementHeight, cell.y * cellSize);
    }

    private Vector3 CellOriginToWorld(Vector2Int cell)
    {
        Vector3 local = IsMountedSurface
            ? new Vector3(cell.x * cellSize, cell.y * cellSize, SurfaceOffset)
            : new Vector3(cell.x * cellSize, placementHeight, cell.y * cellSize);
        return transform.TransformPoint(local);
    }

    /// <summary>World-space push that lifts a trap off the wall along its normal.</summary>
    public Vector3 SurfaceOffsetWorld => transform.TransformVector(new Vector3(0f, 0f, SurfaceOffset));

    /// <summary>World size of one cell along the grid's two in-plane axes.</summary>
    public Vector2 CellWorldSize => IsMountedSurface
        ? new Vector2(cellSize * Mathf.Abs(transform.lossyScale.x), cellSize * Mathf.Abs(transform.lossyScale.y))
        : new Vector2(cellSize * Mathf.Abs(transform.lossyScale.x), cellSize * Mathf.Abs(transform.lossyScale.z));

    /// <summary>In-plane axes: right is local +X, "up" is local +Y (wall) or +Z (ground).</summary>
    private void SurfaceAxes(out Vector3 right, out Vector3 up)
    {
        right = transform.right;
        up = IsMountedSurface ? transform.up : transform.forward;
    }

    /// <summary>Returns the same footprint anchor used by real trap instances.</summary>
    public Vector3 GetTrapWorldPosition(Vector2Int origin, Vector2Int footprint)
    {
        return TrapWorldPosition(origin, footprint);
    }

    /// <summary>
    /// Single source of truth for spawn, preview, occupancy rebuild and painting.
    /// Ground grids return their historical position/rotation unchanged; wall
    /// grids hang a trap at the center of its covered area, facing off the wall.
    /// </summary>
    public void GetPlacementPose(Vector2Int origin, TrapDefinition definition,
        out Vector3 position, out Quaternion rotation)
    {
        if (!TryGetFootprint(definition, out Vector2Int footprint)) footprint = Vector2Int.one;
        position = TrapWorldPosition(origin, footprint);
        rotation = definition != null ? GetTrapWorldRotation(definition) : transform.rotation;
    }

    /// <summary>
    /// Four world-space corners of one cell, ordered lower-left, lower-right,
    /// upper-right, upper-left in the grid's own placement plane.
    /// </summary>
    public void GetCellCorners(Vector2Int cell, Vector3[] corners)
    {
        SurfaceAxes(out Vector3 right, out Vector3 up);
        Vector3 gridOrigin = CellOriginToWorld(cell);
        right *= cellSize;
        up *= cellSize;
        corners[0] = gridOrigin;
        corners[1] = gridOrigin + right;
        corners[2] = gridOrigin + right + up;
        corners[3] = gridOrigin + up;
    }

    /// <summary>
    /// Intersects a world ray with this grid's placement plane. Used by the
    /// runtime controller to decide whether the cursor is over the ground grid,
    /// the platform grid, or neither.
    /// </summary>
    public bool TryRaycastPlane(Ray ray, out Vector3 point, out float distance)
    {
        // Ground grids intersect on their horizontal plane; wall grids intersect
        // on the backplate plane pushed out by surfaceOffset, so the cursor lands
        // where the trap will actually hang.
        Plane plane = IsMountedSurface
            ? new Plane(SurfaceNormal, transform.position + SurfaceOffsetWorld)
            : new Plane(transform.up, CellToWorld(Vector2Int.zero));
        if (plane.Raycast(ray, out distance))
        {
            point = ray.GetPoint(distance);
            return true;
        }
        point = Vector3.zero;
        distance = 0f;
        return false;
    }

    public bool TryWorldToCell(Vector3 worldPosition, out Vector2Int cell)
    {
        cell = NearestFootprintOrigin(worldPosition, Vector2Int.one);
        return IsInside(cell);
    }

    private Vector2Int NearestFootprintOrigin(Vector3 worldPosition, Vector2Int footprint)
    {
        Vector3 delta = transform.InverseTransformPoint(worldPosition) - FootprintCenterLocal(Vector2Int.zero, footprint);
        float second = IsMountedSurface ? delta.y : delta.z;
        return new Vector2Int(Mathf.FloorToInt(delta.x / cellSize + 0.5f),
            Mathf.FloorToInt(second / cellSize + 0.5f));
    }

    public bool TryPlaceTrap(Vector2Int origin, TrapDefinition definition, out TrapInstance instance, out string failure)
    {
        instance = null;
        failure = string.Empty;
        if (!CanPlaceTrap(origin, definition, out failure)) return false;
        TryGetFootprint(definition, out Vector2Int footprint);
        var cells = new List<Vector2Int>(footprint.x * footprint.y);
        for (int y = 0; y < footprint.y; y++)
        for (int x = 0; x < footprint.x; x++)
        {
            var cell = origin + new Vector2Int(x, y);
            if (!IsInside(cell)) { failure = "Trap footprint is outside the grid."; return false; }
            if (!IsOpen(cell)) { failure = $"Cell {cell} is not open for trap placement."; return false; }
            if (IsOccupied(cell)) { failure = $"Cell {cell} is already occupied."; return false; }
            cells.Add(cell);
        }

        GameObject root = null;
        try
        {
            CreateTrapObject(definition, origin, footprint, out root);
            // Imported art assets do not necessarily carry colliders. Keep every
            // placed trap selectable/targetable by providing a footprint collider
            // when the authored prefab has none (the launcher FBX is visual-only).
            if (root.GetComponentInChildren<Collider>() == null)
            {
                BoxCollider collider = root.AddComponent<BoxCollider>();
                collider.isTrigger = definition.WalkableFloorTrap || RequiresWalkableTrap;
                if (IsMountedSurface)
                {
                    if (definition.HasExplicitInstallBounds)
                    {
                        // Use the same solid body for physics and placement.
                        // In particular, a flamethrower's spray range is not a collider.
                        definition.ResolveInstallBounds(footprint, CellWorldSize,
                            out Vector3 center, out Vector3 halfExtents);
                        collider.center = center;
                        collider.size = halfExtents * 2f;
                    }
                    else
                    {
                        // Wall traps get a backplate box (width x height x thickness).
                        // The ground turret's tall vertical box would poke straight
                        // through the wall it is mounted on.
                        Vector2 cell = CellWorldSize;
                        collider.center = new Vector3(0f, 0f, 0.05f);
                        collider.size = new Vector3(Mathf.Max(0.25f, footprint.x * cell.x * 0.8f),
                            Mathf.Max(0.25f, footprint.y * cell.y * 0.8f), 0.2f);
                    }
                }
                else
                {
                    collider.center = new Vector3(0f, 0.65f, 0f);
                    collider.size = new Vector3(Mathf.Max(0.5f, footprint.x * cellSize * 0.8f), 1.3f,
                        Mathf.Max(0.5f, footprint.y * cellSize * 0.8f));
                }
            }
            MakeTrapPassableIfRequired(root, definition);
            root.transform.SetParent(trapParent != null ? trapParent : transform, true);
            // Prefab/parent callbacks can place another trap while this object is created.
            if (!CanPlaceTrap(origin, definition, null, root, out failure))
                throw new System.InvalidOperationException(failure);
            instance = root.GetComponent<TrapInstance>() ?? root.AddComponent<TrapInstance>();
            instance.Initialize(definition, origin);
            // Keep the root authoritative for both visuals and colliders. This is
            // also applied after parenting because trapParent may have a transform.
            GetPlacementPose(origin, definition, out Vector3 finalPosition, out Quaternion finalRotation);
            root.transform.SetPositionAndRotation(finalPosition, finalRotation);
#if UNITY_EDITOR
            // Objects created by the editor painting tool must be scene objects,
            // otherwise they can be discarded during a domain reload/reopen.
            if (!Application.isPlaying)
            {
                EditorUtility.SetDirty(root);
                EditorUtility.SetDirty(instance);
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);
            }
#endif
            placedTraps.Add(instance);
            instance.OwnerGrid = this;
            foreach (var cell in cells) occupiedCells[cell] = instance;
            if (Application.isPlaying) instance.BeginDeployment();
            VisualRevision++;
            return true;
        }
        catch
        {
            // The purchase layer owns money; this layer owns partial objects and cells.
            if (instance != null) ForgetTrap(instance);
            instance = null;
            if (root != null)
            {
                root.SetActive(false);
                if (Application.isPlaying) Destroy(root); else DestroyImmediate(root);
            }
            throw;
        }
    }

    private void MakeTrapPassableIfRequired(GameObject root, TrapDefinition definition)
    {
        if (!definition.WalkableFloorTrap && !RequiresWalkableTrap) return;
        foreach (Collider collider in root.GetComponentsInChildren<Collider>(true)) collider.isTrigger = true;
    }

    private void CreateTrapObject(TrapDefinition definition, Vector2Int origin, Vector2Int footprint, out GameObject root)
    {
        root = null;
        if (definition.Prefab != null)
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                // PrefabUtility preserves a proper prefab instance in the
                // scene, including added/generated child meshes.
                root = (GameObject)PrefabUtility.InstantiatePrefab(definition.Prefab, gameObject.scene);
                // Test and authoring probes may use a scene object as their
                // definition prefab; PrefabUtility only accepts prefab assets.
                if (root != null)
                {
                    GetPlacementPose(origin, definition, out Vector3 posePosition, out Quaternion poseRotation);
                    root.transform.SetPositionAndRotation(posePosition, poseRotation);
                    return;
                }
            }
#endif
            GetPlacementPose(origin, definition, out Vector3 runtimePosition, out Quaternion runtimeRotation);
            root = Instantiate(definition.Prefab, runtimePosition, runtimeRotation);
            return;
        }
        CreateFallbackTrap(definition, origin, footprint, out root);
    }

    /// <summary>
    /// Places a batch of traps in one validation/placement pass. Origins are
    /// expressed in grid coordinates. When <paramref name="atomic"/> is true
    /// (the default), no trap is created if any origin is invalid; this makes
    /// editor tools and drag painting safe to use with a single undo action.
    /// </summary>
    public int TryPlaceTraps(IReadOnlyList<Vector2Int> origins, TrapDefinition definition,
        out List<TrapInstance> instances, out string failure, bool atomic = true)
    {
        instances = new List<TrapInstance>();
        failure = string.Empty;
        if (definition == null) { failure = "No trap definition selected."; return 0; }
        if (origins == null || origins.Count == 0) return 0;

        var planned = new HashSet<Vector2Int>();
        if (!TryGetFootprint(definition, out Vector2Int footprint))
        { failure = "Trap dimensions do not fit this grid."; return 0; }
        for (int i = 0; i < origins.Count; i++)
        {
            Vector2Int origin = origins[i];
            bool valid = CanPlaceTrap(origin, definition, out failure);
            var candidateCells = new List<Vector2Int>(footprint.x * footprint.y);
            for (int y = 0; y < footprint.y && valid; y++)
            for (int x = 0; x < footprint.x; x++)
            {
                Vector2Int cell = origin + new Vector2Int(x, y);
                if (!IsInside(cell) || !IsOpen(cell) || IsOccupied(cell) || planned.Contains(cell))
                {
                    valid = false;
                    failure = !IsInside(cell) ? "Trap footprint is outside the grid."
                        : !IsOpen(cell) ? $"Cell {cell} is not open for trap placement."
                        : IsOccupied(cell) ? $"Cell {cell} is already occupied."
                        : $"Trap origins overlap at cell {cell}.";
                    break;
                }
                candidateCells.Add(cell);
            }
            if (!valid && atomic) return 0;
            if (valid)
                for (int c = 0; c < candidateCells.Count; c++) planned.Add(candidateCells[c]);
        }

        // In non-atomic mode, validation above only reserves cells. Re-check
        // each origin while placing so invalid entries can be skipped safely.
        for (int i = 0; i < origins.Count; i++)
        {
            if (TryPlaceTrap(origins[i], definition, out TrapInstance instance, out _))
                instances.Add(instance);
            else if (atomic)
            {
                // This should be unreachable unless an external caller changed
                // occupancy between validation and placement; clean up anyway.
                for (int j = 0; j < instances.Count; j++) RemoveTrap(instances[j]);
                instances.Clear();
                failure = "Grid changed while placing traps.";
                return 0;
            }
        }
        return instances.Count;
    }

    /// <summary>Convenience helper for quickly tiling a rectangular area.</summary>
    public int TryPlaceRectangle(Vector2Int origin, Vector2Int size, TrapDefinition definition,
        out List<TrapInstance> instances, out string failure, bool atomic = true)
    {
        instances = new List<TrapInstance>();
        failure = string.Empty;
        if (size.x <= 0 || size.y <= 0) return 0;
        if (!TryGetFootprint(definition, out Vector2Int footprint))
        { failure = "Trap dimensions do not fit this grid."; return 0; }
        var origins = new List<Vector2Int>(size.x * size.y);
        for (int y = 0; y < size.y; y++)
        for (int x = 0; x < size.x; x++)
            origins.Add(origin + new Vector2Int(x * footprint.x, y * footprint.y));
        return TryPlaceTraps(origins, definition, out instances, out failure, atomic);
    }

    public bool RemoveTrap(TrapInstance instance)
    {
        if (!ForgetTrap(instance)) return false;
        DestroyRemovedTrap(instance);
        return true;
    }

    internal static void DestroyRemovedTrap(TrapInstance instance)
    {
        if (instance == null) return;
        // Destroy is deferred in Play Mode; disable immediately, including on rollback.
        instance.gameObject.SetActive(false);
        if (Application.isPlaying) Destroy(instance.gameObject); else DestroyImmediate(instance.gameObject);
    }

    internal bool ForgetTrap(TrapInstance instance)
    {
        if (instance == null || !placedTraps.Remove(instance)) return false;
        VisualRevision++;
        var toRemove = new List<Vector2Int>();
        foreach (var pair in occupiedCells) if (pair.Value == instance) toRemove.Add(pair.Key);
        foreach (var cell in toRemove) occupiedCells.Remove(cell);
        instance.OwnerGrid = null;
        return true;
    }

    private void CreateFallbackTrap(TrapDefinition definition, Vector2Int origin, Vector2Int footprint, out GameObject root)
    {
        root = GameObject.CreatePrimitive(PrimitiveType.Cube);
        GetPlacementPose(origin, definition, out Vector3 posePosition, out Quaternion poseRotation);
        root.transform.position = posePosition;
        root.transform.rotation = poseRotation;
        // The cube is a placeholder for the authored model, so match the layout
        // of whichever plane the grid uses: thin plate for ground, flat backplate
        // for a wall.
        Vector2 cell = CellWorldSize;
        Vector2 plate = new Vector2(footprint.x * cell.x * 0.8f, footprint.y * cell.y * 0.8f);
        root.transform.localScale = IsMountedSurface
            ? new Vector3(plate.x, plate.y, 0.15f)
            : new Vector3(plate.x, 0.25f, plate.y);
        // Keep the fallback usable when a definition's prefab reference is
        // unavailable at runtime. AutoSentryTurret builds its machine-gun
        // visuals in Awake, replacing the otherwise bare gray cube.
        if (definition.TrapId == "auto_sentry_turret")
        {
            root.transform.localScale = Vector3.one;
            root.AddComponent<TrapInstance>();
            root.AddComponent<AutoSentryTurret>();
            // The cube is only the generic fallback footprint; hide it once
            // the turret component has generated its visible machine gun.
            Renderer renderer = root.GetComponent<Renderer>();
            if (renderer != null) renderer.enabled = false;
            Collider collider = root.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
        }
    }

    private Vector3 TrapWorldPosition(Vector2Int origin, Vector2Int footprint)
        => transform.TransformPoint(FootprintCenterLocal(origin, footprint));

    private Vector3 FootprintCenterLocal(Vector2Int origin, Vector2Int footprint)
    {
        Vector2Int opposite = origin + footprint - Vector2Int.one;
        return (CellToLocal(origin) + CellToLocal(opposite)) * 0.5f;
    }

#if UNITY_EDITOR
    private void OnDisable() => maskRuns.ReleaseMesh();

    private void OnDrawGizmos()
    {
        EnsureCellData();
        var rotation = IsMountedSurface ? Quaternion.identity : Quaternion.Euler(90f, 0f, 0f);
        var matrix = transform.localToWorldMatrix * Matrix4x4.TRS(CellToLocal(Vector2Int.zero),
            rotation, Vector3.one * cellSize);
        maskRuns.Draw(this, openCells, columns, matrix, new Color(.2f, 1f, .35f, .28f));
        if (occupiedCells.Count == 0) return;
        var previousMatrix = Gizmos.matrix;
        var previousColor = Gizmos.color;
        Gizmos.matrix = matrix;
        Gizmos.color = new Color(1f, .65f, .1f, .75f);
        foreach (var cell in occupiedCells.Keys)
            Gizmos.DrawCube(new Vector3(cell.x, cell.y), new Vector3(.96f, .96f, .02f));
        Gizmos.matrix = previousMatrix;
        Gizmos.color = previousColor;
    }
#endif
}
