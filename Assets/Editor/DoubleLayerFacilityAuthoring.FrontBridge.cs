using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AlphaStriker.Cinematics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static partial class DoubleLayerFacilityAuthoring
{
    internal const string FrontBridgeKey = "Bridge/Structure/01";
    private const string FrontBridgePanelGroup = "Front Bridge Trap Panels";
    private const string FrontBridgePlatformGroup = "Front Bridge Trap Platforms";
    private const string FrontBridgeLegacyPlatformGroup = "Front Bridge Middle Platform";
    private const string FrontBridgePlatformGridName = "TrapPlacementGrid_front-bridge-platform";
    private const float FrontBridgePlatformRise = .12f;
    private const float FrontBridgePlatformDepth = 4f;
    private const float FrontBridgeWingHalfDepth = 4f;
    private const float FrontBridgeEndInset = .11f;
    private const float FrontBridgeFlareLength = 4.2426407f;
    private const float FrontBridgeFlareWidth = 2.1213203f;
    private const float FrontBridgeNarrowStart = 11f;
    private const float FrontBridgeNarrowEnd = 17f;
    private const float FrontBridgeApronLength = 1.19f;
    private const float FrontBridgeApronWidth = 8f;
    private const float FrontBridgeApronEndInset = .11f;
    private const float FrontBridgeMinStairClearance = 1f;
    private static readonly string[] FrontBridgeLanes = { "left", "middle", "right" };
    private static readonly (string id, float offsetX, float width, int outerSign)[] FrontBridgePlatforms =
    {
        ("left", -24f, 8f, -1),
        ("middle", 0f, 16f, 0),
        ("right", 24f, 8f, 1)
    };
    private static readonly (string suffix, float full, float narrow, int zSide)[] FrontBridgeFlares =
    {
        ("MiddleFrontLeft", -8f, -11f, -1),
        ("MiddleFrontRight", 8f, 11f, -1),
        ("MiddleRearLeft", -8f, -11f, 1),
        ("MiddleRearRight", 8f, 11f, 1),
        ("LeftInnerFront", -20f, -17f, -1),
        ("LeftInnerRear", -20f, -17f, 1),
        ("RightInnerFront", 20f, 17f, -1),
        ("RightInnerRear", 20f, 17f, 1)
    };

    internal static Transform FrontBridgeWorld(Scene scene) => scene.GetRootGameObjects()
        .Single(root => root.name == MapForgeWorldImporter.RootName).transform;

    private static (float left, float right)[] FrontBridgeRoadEdges(Transform world)
    {
        var markers = world.GetComponentsInChildren<MapForgeObjectProperties>(true)
            .Where(marker => marker.objectId != null && marker.objectId.StartsWith("exterior-lane-", StringComparison.Ordinal))
            .ToDictionary(marker => marker.objectId);
        return FrontBridgeLanes.Select(lane => (
            markers[$"exterior-lane-{lane}--1"].transform.position.x,
            markers[$"exterior-lane-{lane}-1"].transform.position.x)).ToArray();
    }

    internal static float FrontBridgeRoadCenterX(Scene scene)
    {
        var edges = FrontBridgeRoadEdges(FrontBridgeWorld(scene));
        return (edges[0].left + edges[edges.Length - 1].right) * .5f;
    }

    internal static float FrontBridgeRoadWidth(Scene scene)
    {
        var edges = FrontBridgeRoadEdges(FrontBridgeWorld(scene));
        return edges[edges.Length - 1].right - edges[0].left;
    }

    private static Transform FrontBridge(Transform world) => AfterThunderSetAuthoring.FindScenery(world.gameObject.scene)
        .items.Single(item => item.key == FrontBridgeKey).instance;

    private static bool IsFrontBridgePlatformGrid(TrapPlacementGrid grid) =>
        grid != null && (grid.name == FrontBridgePlatformGridName ||
            grid.name.StartsWith(FrontBridgePlatformGridName + "-", StringComparison.Ordinal));

    private static bool IsLandingApronPart(string name) =>
        name == "Landing Apron Deck" || name.StartsWith("Apron ", StringComparison.Ordinal);

    private static string FrontBridgePlatformGridNameFor(string id) =>
        id == "middle" ? FrontBridgePlatformGridName : FrontBridgePlatformGridName + "-" + id;

    private static string FrontBridgePlatformLabel(string id) => char.ToUpperInvariant(id[0]) + id.Substring(1);

    // All three bridge ceiling panels are 16/8/16 m wide across the road and 4 m deep
    // (Z=-62...-58) so each matches the 4 m platform directly above it.
    private static float FrontBridgePanelDepth(int laneIndex) => FrontBridgePlatformDepth;

    private static Bounds FrontBridgePanelBounds(Bounds footway, float channelBottom, (float left, float right) road,
        float depth)
    {
        // The top seats 2 cm into the lower channels to keep the mounting plate flush with the steelwork.
        // Width (X), thickness (Y), material, centre and mounting height stay fixed; the road-axis depth (Z)
        // matches the platform above each lane.
        float centerY = channelBottom + .02f - FacilityCeilingPanelThickness * .5f;
        return new Bounds(new Vector3((road.left + road.right) * .5f, centerY, footway.center.z),
            new Vector3(road.right - road.left, FacilityCeilingPanelThickness, depth));
    }

    private static (Vector3 center, Quaternion rotation) FrontBridgeFlareDeckPose(float cx, float cz,
        float fullOffset, float narrowOffset, int zSide, float y)
    {
        var a = new Vector2(fullOffset, zSide * 4f);
        var b = new Vector2(narrowOffset, zSide * 1f);
        Vector2 along = (b - a).normalized;
        var perpendicular = new Vector2(-along.y, along.x);
        if (perpendicular.y * zSide > 0f) perpendicular = -perpendicular;
        Vector2 center = (a + b) * .5f + perpendicular * (FrontBridgeFlareWidth * .5f);
        float yaw = Mathf.Atan2(-along.y, along.x) * Mathf.Rad2Deg;
        return (new Vector3(cx + center.x, y, cz + center.y), Quaternion.Euler(0f, yaw, 0f));
    }

    private static (Vector3 center, Quaternion rotation) FrontBridgeFlareGuardPose(float cx, float cz,
        float fullOffset, float narrowOffset, int zSide, float y)
    {
        float yaw = Mathf.Atan2(-(-3f * zSide), narrowOffset - fullOffset) * Mathf.Rad2Deg;
        return (new Vector3(cx + (fullOffset + narrowOffset) * .5f, y, cz + zSide * 2.39f),
            Quaternion.Euler(0f, yaw, 0f));
    }

    private static void ConfigureFrontBridgeTrapPanels(Transform world)
    {
        Transform bridge = FrontBridge(world);
        Bounds footway = bridge.Find("Footway").GetComponent<Renderer>().bounds;
        ConfigureFrontBridgeWalkwayCollision(world, footway);
        ConfigureFrontBridgePlatformGrids(world, footway);
        float channelBottom = bridge.Find("Channel").GetComponent<Renderer>().bounds.min.y;
        var roads = FrontBridgeRoadEdges(world);
        Transform group = world.Find(FrontBridgePanelGroup);
        if (!group)
        {
            group = new GameObject(FrontBridgePanelGroup).transform;
            group.SetParent(world, false);
            Undo.RegisterCreatedObjectUndo(group.gameObject, "Install front bridge trap panels");
        }

        for (int i = 0; i < roads.Length; i++)
        {
            string lane = FrontBridgeLanes[i];
            Bounds bounds = FrontBridgePanelBounds(footway, channelBottom, roads[i], FrontBridgePanelDepth(i));
            var panel = group.Find(lane);
            if (!panel)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = lane;
                go.isStatic = true;
                go.GetComponent<Renderer>().sharedMaterial = LoadFacilityCeilingPanelMaterial();
                panel = go.transform;
                panel.SetParent(group, false);
                var gridObject = new GameObject("Front Bridge Ceiling Grid " + lane);
                gridObject.transform.SetParent(panel, false);
                gridObject.AddComponent<TrapPlacementGrid>();
                Undo.RegisterCreatedObjectUndo(go, "Install front bridge trap panel");
            }

            var grid = panel.GetComponentInChildren<TrapPlacementGrid>();
            if (grid.IsCeilingSurface && panel.position == bounds.center && panel.localScale == bounds.size) continue;
            Undo.RecordObjects(new UnityEngine.Object[] { panel, grid, grid.transform }, "Align front bridge trap panel");
            panel.position = bounds.center;
            panel.localScale = bounds.size;
            CeilingTrapGridAuthoring.Configure(grid, panel.GetComponent<BoxCollider>(),
                new MapForgeSceneOrganization.CeilingTrapGridMap
                {
                    cellSize = FacilityCeilingCellSize, surfaceOffset = .01f, autoFit = true
                });
        }
    }

    private static void ConfigureFrontBridgeWalkwayCollision(Transform world, Bounds footway)
    {
        const string groupName = "Front Bridge Walkway Collision";
        const float railHeight = 1.1f;
        Transform group = world.Find(groupName);
        if (!group)
        {
            group = new GameObject(groupName).transform;
            group.SetParent(world, false);
        }

        var expected = new HashSet<string>();
        void SetBox(string name, Vector3 center, Vector3 size, Quaternion? rotation = null)
        {
            expected.Add(name);
            var child = group.Find(name);
            if (!child)
            {
                child = new GameObject(name).transform;
                child.SetParent(group, false);
                child.gameObject.isStatic = true;
                child.gameObject.AddComponent<BoxCollider>();
            }
            child.SetPositionAndRotation(center, rotation ?? Quaternion.identity);
            var box = child.GetComponent<BoxCollider>();
            box.size = size;
            box.enabled = true;
            box.isTrigger = false;
        }

        SetBox("Footway", footway.center, footway.size);
        float cx = footway.center.x, cz = footway.center.z, deckTop = footway.max.y;
        float railY = deckTop + railHeight * .5f;
        float platformTop = deckTop + FrontBridgePlatformRise;
        float narrowLength = FrontBridgeNarrowEnd - FrontBridgeNarrowStart;
        float narrowCenter = (FrontBridgeNarrowStart + FrontBridgeNarrowEnd) * .5f;
        foreach (int xSide in new[] { -1, 1 })
        {
            string sideName = xSide < 0 ? "Left" : "Right";
            float x = cx + xSide * narrowCenter;
            SetBox("Front Guardrail " + sideName, new Vector3(x, railY, footway.min.z + .11f),
                new Vector3(narrowLength, railHeight, .09f));
            SetBox("Rear Guardrail " + sideName, new Vector3(x, railY, footway.max.z - .11f),
                new Vector3(narrowLength, railHeight, .09f));
        }

        foreach (var (id, offsetX, width, outerSign) in FrontBridgePlatforms)
        {
            string label = FrontBridgePlatformLabel(id);
            float sectionCx = cx + offsetX;
            bool outerEnd = outerSign != 0;
            float straightSpan = outerEnd ? width - FrontBridgeEndInset : width;
            float straightCenter = outerEnd ? sectionCx - outerSign * FrontBridgeEndInset * .5f : sectionCx;
            SetBox("Platform Deck " + label, new Vector3(sectionCx, platformTop - FrontBridgePlatformRise * .5f, cz),
                new Vector3(width, FrontBridgePlatformRise, FrontBridgePlatformDepth));
            foreach (int zSide in new[] { -1, 1 })
            {
                string endName = zSide < 0 ? "Front" : "Rear";
                SetBox($"Wing Deck {endName} {label}", new Vector3(sectionCx, footway.center.y, cz + zSide * 2.5f),
                    new Vector3(width, .36f, 3f));
                SetBox($"Wing {endName} Guardrail {label}",
                    new Vector3(straightCenter, railY, cz + zSide * (FrontBridgeWingHalfDepth - .11f)),
                    new Vector3(straightSpan, railHeight, .09f));
                // The outer ends stay open across the platform width: the 8 m landing apron
                // below fills the drop and continues straight into both 2 m walkways.
            }
        }

        // Widened landing aprons (1.19 m long x 8 m wide, flush with the bridge outer edges).
        // They are the only part that grew sideways; grid positions and the 1.19 m length stay.
        float apronOuterOffset = 28f + FrontBridgeApronLength;
        float apronGuardStart = 28f - FrontBridgeEndInset;
        float apronGuardEnd = apronOuterOffset - FrontBridgeApronEndInset;
        float apronGuardSpan = apronGuardEnd - apronGuardStart;
        float apronGuardCenter = (apronGuardStart + apronGuardEnd) * .5f;
        foreach (int xSide in new[] { -1, 1 })
        {
            string sideName = xSide < 0 ? "Left" : "Right";
            float sign = xSide;
            SetBox("Landing Apron Deck " + sideName,
                new Vector3(cx + sign * (28f + FrontBridgeApronLength * .5f), footway.center.y, cz),
                new Vector3(FrontBridgeApronLength, .36f, FrontBridgeApronWidth));
            foreach (int zSide in new[] { -1, 1 })
            {
                string endName = zSide < 0 ? "Front" : "Rear";
                SetBox($"Apron {endName} Guardrail {sideName}",
                    new Vector3(cx + sign * apronGuardCenter, railY, cz + zSide * 3.89f),
                    new Vector3(apronGuardSpan, railHeight, .09f));
                SetBox($"Apron End Guardrail {endName} {sideName}",
                    new Vector3(cx + sign * apronGuardEnd, railY, cz + zSide * 2.39f),
                    new Vector3(.09f, railHeight, 3f));
            }
        }

        foreach (var flare in FrontBridgeFlares)
        {
            var deckPose = FrontBridgeFlareDeckPose(cx, cz, flare.full, flare.narrow, flare.zSide, footway.center.y);
            SetBox("Wing Flare Deck " + flare.suffix, deckPose.center,
                new Vector3(FrontBridgeFlareLength, .36f, FrontBridgeFlareWidth), deckPose.rotation);
            var guardPose = FrontBridgeFlareGuardPose(cx, cz, flare.full, flare.narrow, flare.zSide, railY);
            SetBox("Wing Flare Guardrail " + flare.suffix, guardPose.center,
                new Vector3(FrontBridgeFlareLength, railHeight, .09f), guardPose.rotation);
        }

        foreach (var stale in group.Cast<Transform>().Where(child => !expected.Contains(child.name)).ToArray())
            UnityEngine.Object.DestroyImmediate(stale.gameObject);
    }

    private static void ConfigureFrontBridgePlatformGrids(Transform world, Bounds footway)
    {
        var lanes = world.GetComponentInChildren<MonsterPathGrid>();
        if (lanes == null) throw new InvalidOperationException("Facility monster grid is missing.");
        Transform group = world.Find(FrontBridgePlatformGroup);
        if (!group)
        {
            group = world.Find(FrontBridgeLegacyPlatformGroup);
            if (group) group.name = FrontBridgePlatformGroup;
            else
            {
                group = new GameObject(FrontBridgePlatformGroup).transform;
                group.SetParent(world, false);
            }
        }

        Vector3 anchor = TrapGridAuthoring.GroundAnchor(lanes);
        float cell = lanes.CellSize;
        float platformTop = footway.max.y + FrontBridgePlatformRise;
        float height = platformTop + TrapGridAuthoring.SurfaceOffset;
        foreach (var (id, offsetX, width, _) in FrontBridgePlatforms)
        {
            string gridName = FrontBridgePlatformGridNameFor(id);
            Transform existing = group.Cast<Transform>().FirstOrDefault(child => child.name == gridName);
            TrapPlacementGrid grid = existing ? existing.GetComponent<TrapPlacementGrid>() : null;
            if (!grid)
            {
                var gridObject = new GameObject(gridName);
                gridObject.transform.SetParent(group, false);
                grid = gridObject.AddComponent<TrapPlacementGrid>();
            }

            int columns = Mathf.RoundToInt(width / cell);
            var mask = new bool[lanes.Columns * lanes.Rows];
            float minX = footway.center.x + offsetX - width * .5f;
            float minZ = footway.center.z - FrontBridgePlatformDepth * .5f;
            for (int row = 0; row < 4; row++)
            for (int column = 0; column < columns; column++)
            {
                var center = new Vector3(minX + (column + .5f) * cell, platformTop, minZ + (row + .5f) * cell);
                Vector3 delta = (center - anchor) / cell;
                int x = Mathf.RoundToInt(delta.x), y = Mathf.RoundToInt(delta.z);
                if (Mathf.Abs(delta.x - x) > .001f || Mathf.Abs(delta.z - y) > .001f ||
                    x < 0 || y < 0 || x >= lanes.Columns || y >= lanes.Rows)
                    throw new InvalidOperationException("Front bridge " + id + " platform is off the facility trap lattice.");
                mask[x + y * lanes.Columns] = true;
            }

            grid.transform.SetPositionAndRotation(anchor, Quaternion.identity);
            grid.transform.localScale = Vector3.one;
            grid.PathGridOverride = lanes;
            if (grid.Surface == TrapPlacementGrid.SurfaceKind.Platform && grid.Columns == lanes.Columns &&
                grid.Rows == lanes.Rows && Mathf.Abs(grid.CellSize - cell) <= .001f &&
                Mathf.Abs(grid.PlacementHeight - height) <= .001f && grid.HasSameOpenCells(mask))
            {
                if (!grid.TryGetComponent<PlatformTrapGridLines>(out _))
                    grid.gameObject.AddComponent<PlatformTrapGridLines>();
                continue;
            }
            grid.ConfigureLayout(lanes.Columns, lanes.Rows, cell, height, mask, TrapPlacementGrid.SurfaceKind.Platform);
            if (!grid.TryGetComponent<PlatformTrapGridLines>(out _))
                grid.gameObject.AddComponent<PlatformTrapGridLines>();
        }
    }

    private static void ValidateFrontBridgeTrapPanels(Transform world, TrapDefinition trap)
    {
        var bridge = FrontBridge(world);
        Bounds footway = bridge.Find("Footway").GetComponent<Renderer>().bounds;
        float channelBottom = bridge.Find("Channel").GetComponent<Renderer>().bounds.min.y;
        var roads = FrontBridgeRoadEdges(world);
        const float tolerance = .001f;
        if (Mathf.Abs(footway.min.x - roads[0].left) > tolerance ||
            Mathf.Abs(footway.max.x - roads[roads.Length - 1].right) > tolerance ||
            bridge.GetComponentsInChildren<Renderer>().Any(part => (part.bounds.min.x < footway.min.x - tolerance ||
                part.bounds.max.x > footway.max.x + tolerance) && !IsLandingApronPart(part.name)))
            throw new InvalidOperationException("The front bridge projection must reach both outer road edges.");

        var group = world.Find(FrontBridgePanelGroup);
        var lanes = world.GetComponentInChildren<MonsterPathGrid>();
        Vector3 lattice = TrapGridAuthoring.GroundAnchor(lanes);
        for (int i = 0; i < roads.Length; i++)
        {
            string lane = FrontBridgeLanes[i];
            var grid = group ? group.Find(lane)?.GetComponentInChildren<TrapPlacementGrid>() : null;
            float depth = FrontBridgePanelDepth(i);
            Bounds bounds = FrontBridgePanelBounds(footway, channelBottom, roads[i], depth);
            float width = 2f * (i == 1 ? InteriorMainRoadHalfWidth : InteriorParallelRoadHalfWidth);
            int expectedRows = Mathf.RoundToInt(depth / FacilityCeilingCellSize);
            var panelRenderer = grid != null ? grid.transform.parent.GetComponent<Renderer>() : null;
            if (grid == null || !grid.IsCeilingSurface || grid.SupportCollider != grid.transform.parent.GetComponent<BoxCollider>() ||
                grid.SupportCollider == null || grid.transform.parent.parent != group ||
                panelRenderer == null || panelRenderer.sharedMaterial !=
                    AssetDatabase.LoadAssetAtPath<Material>(FacilityCeilingPanelMaterialPath) ||
                !grid.TryGetFootprint(trap, out var footprint) || footprint != new Vector2Int(2, 2) ||
                Mathf.Abs(bounds.size.x - width) > tolerance || Mathf.Abs(bounds.size.y - FacilityCeilingPanelThickness) > tolerance ||
                Mathf.Abs(bounds.size.z - depth) > tolerance || Mathf.Abs(bounds.center.z - footway.center.z) > tolerance ||
                Mathf.Abs(grid.CellSize - FacilityCeilingCellSize) > tolerance ||
                grid.Columns != Mathf.RoundToInt(width) || grid.Rows != expectedRows ||
                Vector3.Distance(grid.SupportCollider.bounds.center, bounds.center) > tolerance ||
                Vector3.Distance(grid.SupportCollider.bounds.size, bounds.size) > tolerance)
                throw new InvalidOperationException("Invalid front bridge ceiling panel or grid: " + lane);

            Vector3 firstCell = grid.CellToWorld(Vector2Int.zero);
            Vector3 delta = (firstCell - lattice) / lanes.CellSize;
            if (Mathf.Abs(delta.x - Mathf.Round(delta.x)) > tolerance || Mathf.Abs(delta.z - Mathf.Round(delta.z)) > tolerance)
                throw new InvalidOperationException("Front bridge ceiling grid is off the road lattice: " + lane);

            for (int y = 0; y < grid.Rows; y += footprint.y)
            for (int x = 0; x < grid.Columns; x += footprint.x)
                if (!grid.CanPlaceTrap(new Vector2Int(x, y), trap, out string failure))
                    throw new InvalidOperationException($"Front bridge {lane} panel cannot fit the 2×2 trap at ({x},{y}): {failure}");
            Debug.Log($"FACILITY_FRONT_BRIDGE_PANEL_PASS {lane} x=[{bounds.min.x},{bounds.max.x}] " +
                $"z=[{bounds.min.z},{bounds.max.z}] depth={bounds.size.z:F0}m grid={grid.Columns}x{grid.Rows} " +
                $"y={bounds.min.y:F2} capacity={(grid.Columns / footprint.x) * (grid.Rows / footprint.y)}");
        }
        ValidateFrontBridgePlatform(world, bridge, footway, channelBottom, roads);
    }

    private static void ValidateFrontBridgePlatform(Transform world, Transform bridge, Bounds footway,
        float channelBottom, (float left, float right)[] roads)
    {
        const float tolerance = .002f;
        const float railHeight = 1.1f;
        float cx = footway.center.x, cz = footway.center.z, deckTop = footway.max.y;
        float railY = deckTop + railHeight * .5f;
        float platformTop = deckTop + FrontBridgePlatformRise;
        var parts = bridge.GetComponentsInChildren<Renderer>(true);
        void RequireMirrored(string name, int count)
        {
            var matches = parts.Where(part => part.name == name).ToArray();
            if (matches.Length != count)
                throw new InvalidOperationException($"Front bridge expects {count} '{name}' parts, found {matches.Length}.");
            foreach (var part in matches)
            {
                Bounds bounds = part.bounds;
                bool sameSize(Vector3 size) => (size - bounds.size).sqrMagnitude <= tolerance * tolerance * 4f;
                bool mirroredZ = Mathf.Abs(bounds.center.z - cz) <= tolerance || matches.Any(other => other != part &&
                    Mathf.Abs(other.bounds.center.x - bounds.center.x) <= tolerance &&
                    Mathf.Abs(cz * 2f - other.bounds.center.z - bounds.center.z) <= tolerance && sameSize(other.bounds.size));
                bool mirroredX = Mathf.Abs(bounds.center.x - cx) <= tolerance || matches.Any(other => other != part &&
                    Mathf.Abs(cx * 2f - other.bounds.center.x - bounds.center.x) <= tolerance &&
                    Mathf.Abs(other.bounds.center.z - bounds.center.z) <= tolerance && sameSize(other.bounds.size));
                if (!mirroredZ || !mirroredX)
                    throw new InvalidOperationException("Front bridge platform part is not mirrored front/back and left/right: " + name);
            }
        }

        // Three raised platform decks: middle 16 x 4 m, left/right 8 x 4 m, each 0.12 m above the deck.
        var platformDecks = parts.Where(part => part.name == "Platform Deck").ToArray();
        if (platformDecks.Length != 3)
            throw new InvalidOperationException("Front bridge expects three raised platform decks, found " + platformDecks.Length);
        for (int i = 0; i < FrontBridgePlatforms.Length; i++)
        {
            var (id, offsetX, width, _) = FrontBridgePlatforms[i];
            float x = cx + offsetX;
            var deck = platformDecks.SingleOrDefault(part => Mathf.Abs(part.bounds.center.x - x) <= tolerance &&
                Mathf.Abs(part.bounds.center.z - cz) <= tolerance);
            if (deck == null)
                throw new InvalidOperationException("Front bridge " + id + " platform deck is missing.");
            Bounds bounds = deck.bounds;
            var expected = new Bounds(new Vector3(x, platformTop - FrontBridgePlatformRise * .5f, cz),
                new Vector3(width, FrontBridgePlatformRise, FrontBridgePlatformDepth));
            if (Vector3.Distance(bounds.center, expected.center) > tolerance ||
                Vector3.Distance(bounds.size, expected.size) > tolerance)
                throw new InvalidOperationException("Front bridge " + id + " platform must measure " + width + " x 4 m above its lane.");
            if (Mathf.Abs((bounds.min.z - (cz - FrontBridgeWingHalfDepth)) - 2f) > tolerance ||
                Mathf.Abs(((cz + FrontBridgeWingHalfDepth) - bounds.max.z) - 2f) > tolerance)
                throw new InvalidOperationException("Front bridge " + id + " platform must leave a full 2 m walkway on both sides.");
            Bounds panel = FrontBridgePanelBounds(footway, channelBottom, roads[i], FrontBridgePanelDepth(i));
            if (Mathf.Abs(panel.center.x - x) > tolerance || Mathf.Abs(panel.center.z - cz) > tolerance ||
                panel.min.x < bounds.min.x - tolerance || panel.max.x > bounds.max.x + tolerance ||
                panel.min.z < bounds.min.z - tolerance || panel.max.z > bounds.max.z + tolerance ||
                panel.max.y >= bounds.max.y - tolerance)
                throw new InvalidOperationException("Front bridge " + id + " platform must sit above and cover its ceiling panel.");
        }

        // Six wing decks, each platform has a 2 m walkway front and rear.
        var wingDecks = parts.Where(part => part.name == "Wing Deck").ToArray();
        if (wingDecks.Length != 6)
            throw new InvalidOperationException("Front bridge expects six wing walkway decks, found " + wingDecks.Length);
        foreach (var (id, offsetX, width, _) in FrontBridgePlatforms)
        {
            float x = cx + offsetX;
            foreach (int zSide in new[] { -1, 1 })
            {
                float expectedZ = cz + zSide * 2.5f;
                var wing = wingDecks.SingleOrDefault(part => Mathf.Abs(part.bounds.center.x - x) <= tolerance &&
                    Mathf.Abs(part.bounds.center.z - expectedZ) <= tolerance);
                var expectedSize = new Vector3(width, .36f, 3f);
                if (wing == null || (wing.bounds.size - expectedSize).sqrMagnitude > tolerance * tolerance * 4f ||
                    Mathf.Abs(wing.bounds.max.y - deckTop) > tolerance)
                    throw new InvalidOperationException("Front bridge " + id + " " + (zSide < 0 ? "front" : "rear") +
                        " walkway must stay 2 m wide beside the platform.");
            }
        }

        // Full-width bypass between the fixed trap grids and the upper stair landings.
        var apronDecks = parts.Where(part => part.name == "Landing Apron Deck").ToArray();
        if (apronDecks.Length != 2)
            throw new InvalidOperationException("Front bridge expects two landing aprons, found " + apronDecks.Length);
        float apronOuterOffset = 28f + FrontBridgeApronLength;
        foreach (int xSide in new[] { -1, 1 })
        {
            float sign = xSide;
            float expectedCenterX = cx + sign * (28f + FrontBridgeApronLength * .5f);
            var apron = apronDecks.SingleOrDefault(part => Mathf.Abs(part.bounds.center.x - expectedCenterX) <= tolerance);
            var expected = new Bounds(new Vector3(expectedCenterX, deckTop - .18f, cz),
                new Vector3(FrontBridgeApronLength, .36f, FrontBridgeApronWidth));
            if (apron == null || Vector3.Distance(apron.bounds.center, expected.center) > tolerance ||
                Vector3.Distance(apron.bounds.size, expected.size) > tolerance ||
                Mathf.Abs(apron.bounds.max.y - deckTop) > tolerance)
                throw new InvalidOperationException("Front bridge landing apron is missing or misaligned on the " +
                    (xSide < 0 ? "left" : "right") + ".");
            if (Mathf.Abs(apron.bounds.size.x - FrontBridgeApronLength) > tolerance ||
                Mathf.Abs(apron.bounds.center.x - expectedCenterX) > tolerance)
                throw new InvalidOperationException("Front bridge landing apron length or position changed on the " +
                    (xSide < 0 ? "left" : "right") + ".");
            if (Mathf.Abs(apron.bounds.min.z - (cz - 4f)) > tolerance || Mathf.Abs(apron.bounds.max.z - (cz + 4f)) > tolerance ||
                Mathf.Abs(apron.bounds.size.z - FrontBridgeWingHalfDepth * 2f) > tolerance)
                throw new InvalidOperationException("Front bridge landing apron must widen to the full 8 m bridge width on the " +
                    (xSide < 0 ? "left" : "right") + ".");
        }
        RequireMirrored("Landing Apron Deck", 2);
        RequireMirrored("Apron Guard", 4);
        RequireMirrored("Apron Stringer", 4);
        RequireMirrored("Apron Channel", 4);
        RequireMirrored("Apron Rail", 4);
        RequireMirrored("Apron End Guard", 4);
        RequireMirrored("Apron End Stringer", 4);
        RequireMirrored("Apron End Channel", 4);
        RequireMirrored("Apron End Rail", 4);
        RequireMirrored("Apron Middle Rail", 4);
        RequireMirrored("Apron Lattice", 4);
        RequireMirrored("Apron End Lattice", 8);
        RequireMirrored("Apron Header", 2);
        RequireMirrored("Apron Return Guard", 4);
        RequireMirrored("Apron Return Stringer", 4);
        RequireMirrored("Apron Outrigger", 6);
        ValidateApronJoints(parts, footway);
        if (parts.Any(part => IsLandingApronPart(part.name) &&
                (part.bounds.max.x - cx > apronOuterOffset + tolerance || cx - part.bounds.min.x > apronOuterOffset + tolerance)))
            throw new InvalidOperationException("Front bridge landing apron extends beyond its stair landing.");
        if (parts.Any(part => part.name.StartsWith("Wing End ", StringComparison.Ordinal)))
            throw new InvalidOperationException("Front bridge wing end guards must stay open onto the widened landing aprons.");

        // Side-step check: the apron spans both 2 m walkway bands (|z| 2..4 m) outside the fixed
        // 4 m trap grid band (|z| < 2 m), so players can step sideways past the grid.
        foreach (string side in new[] { "left", "right" })
        {
            int sign = side == "left" ? -1 : 1;
            float apronX = cx + sign * (28f + FrontBridgeApronLength * .5f);
            float apronGuardX = cx + sign * (apronOuterOffset - FrontBridgeApronEndInset);
            foreach (int zSide in new[] { -1, 1 })
            {
                float corridorZ = cz + zSide * 3f;
                if (Mathf.Abs(corridorZ - cz) <= FrontBridgePlatformDepth * .5f + .5f)
                    throw new InvalidOperationException("Front bridge apron side-step corridor overlaps the trap grid on the " + side + ".");
                // The corridor continues from the stair landing across the apron into the wing walkway.
                var landingProbe = new Vector3(apronX, deckTop - .18f, cz);
                var corridorProbe = new Vector3(apronX, deckTop - .18f, corridorZ);
                if (!Physics.Raycast(corridorProbe + Vector3.up * .5f, Vector3.down, out var corridorHit, 1f, ~0,
                        QueryTriggerInteraction.Ignore) || Mathf.Abs(corridorHit.point.y - deckTop) > .03f ||
                    !Physics.Raycast(landingProbe + Vector3.up * .5f, Vector3.down, out var landingHit, 1f, ~0,
                        QueryTriggerInteraction.Ignore) || Mathf.Abs(landingHit.point.y - deckTop) > .03f)
                    throw new InvalidOperationException("Front bridge widened apron lacks deck support on the " + side + ".");
                // No guard stands in the open crossing (x=28) between apron and walkway.
                var crossing = new Vector3(cx + sign * (28f - .12f), deckTop + .6f, corridorZ);
                if (Physics.CheckSphere(crossing, .08f, ~0, QueryTriggerInteraction.Ignore))
                    throw new InvalidOperationException("Front bridge apron-to-walkway crossing is blocked at x=" + crossing.x +
                        " z=" + crossing.z + " on the " + side + ".");
                Debug.Log($"FACILITY_FRONT_BRIDGE_APRON_SIDESTEP_PASS {side} apron_x=[{Mathf.Min(cx + sign * 28f, cx + sign * apronOuterOffset):F2}," +
                    $"{Mathf.Max(cx + sign * 28f, cx + sign * apronOuterOffset):F2}] apron_z=[{cz - FrontBridgeApronWidth * .5f},{cz + FrontBridgeApronWidth * .5f}] " +
                    $"grid_z=[{cz - FrontBridgePlatformDepth * .5f},{cz + FrontBridgePlatformDepth * .5f}] corridor_z={corridorZ} " +
                    $"guard_x={apronGuardX:F2}");
            }
        }

        // The stair landings must meet the aprons and clear the fixed side grids.
        var markers = world.GetComponentsInChildren<MapForgeObjectProperties>(true)
            .Where(marker => marker.objectId != null).ToDictionary(marker => marker.objectId);
        foreach (string side in new[] { "left", "right" })
        {
            int sign = side == "left" ? -1 : 1;
            float gridOuterX = cx + sign * 28f;
            float apronOuterX = cx + sign * apronOuterOffset;
            Bounds landing = markers[FlankAccessPrefix + side + "-landing"]
                .GetComponentInChildren<BoxCollider>().bounds;
            float landingEdgeX = side == "left" ? landing.max.x : landing.min.x;
            float clearance = Mathf.Abs(apronOuterX - gridOuterX);
            if (Mathf.Abs(landingEdgeX - apronOuterX) > .02f || Mathf.Abs(landing.max.y - deckTop) > .02f ||
                Mathf.Abs(landing.center.z - cz) > .02f)
                throw new InvalidOperationException("Front bridge stair landing must meet the landing apron on the " + side + ".");
            if (Mathf.Abs(clearance - FrontBridgeApronLength) > .02f || clearance < FrontBridgeMinStairClearance - .001f)
                throw new InvalidOperationException("Front bridge stair top must keep at least " +
                    FrontBridgeMinStairClearance + " m clear of the side trap grid on the " + side + ".");
            foreach (var marker in markers.Values.Where(marker =>
                         marker.objectId.StartsWith(FlankAccessPrefix + side + "-", StringComparison.Ordinal)))
            {
                var stairCollider = marker.GetComponentInChildren<Collider>();
                if (stairCollider == null) continue;
                Bounds stair = stairCollider.bounds;
                if (side == "left" ? stair.max.x > apronOuterX + .02f : stair.min.x < apronOuterX - .02f)
                    throw new InvalidOperationException("Front bridge stair assembly intrudes toward the side trap grid: " +
                        marker.objectId);
            }
            Debug.Log($"FACILITY_FRONT_BRIDGE_STAIR_SETBACK_PASS {side} stair_top_x={apronOuterX:F2} " +
                $"grid_outer_x={gridOuterX:F2} clearance={clearance:F2}m apron={FrontBridgeApronLength:F2}m");
        }

        // Eight 45 degree flares: four around the middle platform, four on the inner side of each side platform.
        var flares = parts.Where(part => part.name == "Wing Flare Deck").ToArray();
        if (flares.Length != FrontBridgeFlares.Length)
            throw new InvalidOperationException("Front bridge expects " + FrontBridgeFlares.Length + " flare decks, found " + flares.Length);
        foreach (var flare in FrontBridgeFlares)
        {
            var pose = FrontBridgeFlareDeckPose(cx, cz, flare.full, flare.narrow, flare.zSide, footway.center.y - .001f);
            var match = flares.FirstOrDefault(part => Vector3.Distance(part.bounds.center, pose.center) <= .01f);
            if (match == null || Mathf.Abs(match.bounds.size.x - 4.5f) > .01f || Mathf.Abs(match.bounds.size.z - 4.5f) > .01f)
                throw new InvalidOperationException("Front bridge flare deck missing or misaligned: " + flare.suffix);
        }

        RequireMirrored("Wing Flare Deck", 8);
        RequireMirrored("Wing Guard", 6);
        RequireMirrored("Wing Stringer", 6);
        RequireMirrored("Wing Channel", 6);
        RequireMirrored("Wing Rail", 46);
        RequireMirrored("Wing Lattice", 42);
        RequireMirrored("Wing Outrigger", 22);
        RequireMirrored("Flare Guard", 8);
        RequireMirrored("Flare Stringer", 8);
        RequireMirrored("Flare Channel", 8);
        RequireMirrored("Flare Rail", 24);
        RequireMirrored("Flare Lattice", 16);

        // Walkway collision boxes: full-length legacy guardrails must be gone, every
        // expected box must exist with the right pose and all must mirror on both axes.
        Transform collision = world.Find("Front Bridge Walkway Collision");
        if (!collision || collision.Find("Front Guardrail") || collision.Find("Rear Guardrail"))
            throw new InvalidOperationException("Front bridge guardrails were not split around the widened sections.");
        var expectedBoxes = new Dictionary<string, (Vector3 center, Quaternion rotation, Vector3 size)>();
        void Expect(string name, Vector3 center, Vector3 size, Quaternion? rotation = null) =>
            expectedBoxes.Add(name, (center, rotation ?? Quaternion.identity, size));
        Expect("Footway", footway.center, footway.size);
        float narrowLength = FrontBridgeNarrowEnd - FrontBridgeNarrowStart;
        float narrowCenter = (FrontBridgeNarrowStart + FrontBridgeNarrowEnd) * .5f;
        foreach (int xSide in new[] { -1, 1 })
        {
            string sideName = xSide < 0 ? "Left" : "Right";
            Expect("Front Guardrail " + sideName, new Vector3(cx + xSide * narrowCenter, railY, footway.min.z + .11f),
                new Vector3(narrowLength, railHeight, .09f));
            Expect("Rear Guardrail " + sideName, new Vector3(cx + xSide * narrowCenter, railY, footway.max.z - .11f),
                new Vector3(narrowLength, railHeight, .09f));
        }
        foreach (var (id, offsetX, width, outerSign) in FrontBridgePlatforms)
        {
            string label = FrontBridgePlatformLabel(id);
            float sectionCx = cx + offsetX;
            bool outerEnd = outerSign != 0;
            float straightSpan = outerEnd ? width - FrontBridgeEndInset : width;
            float straightCenter = outerEnd ? sectionCx - outerSign * FrontBridgeEndInset * .5f : sectionCx;
            Expect("Platform Deck " + label, new Vector3(sectionCx, platformTop - FrontBridgePlatformRise * .5f, cz),
                new Vector3(width, FrontBridgePlatformRise, FrontBridgePlatformDepth));
            foreach (int zSide in new[] { -1, 1 })
            {
                string endName = zSide < 0 ? "Front" : "Rear";
                Expect($"Wing Deck {endName} {label}", new Vector3(sectionCx, footway.center.y, cz + zSide * 2.5f),
                    new Vector3(width, .36f, 3f));
                Expect($"Wing {endName} Guardrail {label}",
                    new Vector3(straightCenter, railY, cz + zSide * (FrontBridgeWingHalfDepth - .11f)),
                    new Vector3(straightSpan, railHeight, .09f));
            }
        }
        float apronOuterOffsetBox = 28f + FrontBridgeApronLength;
        float apronGuardStartBox = 28f - FrontBridgeEndInset;
        float apronGuardEndBox = apronOuterOffsetBox - FrontBridgeApronEndInset;
        float apronGuardSpanBox = apronGuardEndBox - apronGuardStartBox;
        float apronGuardCenterBox = (apronGuardStartBox + apronGuardEndBox) * .5f;
        foreach (int xSide in new[] { -1, 1 })
        {
            string sideName = xSide < 0 ? "Left" : "Right";
            float sign = xSide;
            Expect("Landing Apron Deck " + sideName,
                new Vector3(cx + sign * (28f + FrontBridgeApronLength * .5f), footway.center.y, cz),
                new Vector3(FrontBridgeApronLength, .36f, FrontBridgeApronWidth));
            foreach (int zSide in new[] { -1, 1 })
            {
                string endName = zSide < 0 ? "Front" : "Rear";
                Expect($"Apron {endName} Guardrail {sideName}",
                    new Vector3(cx + sign * apronGuardCenterBox, railY, cz + zSide * 3.89f),
                    new Vector3(apronGuardSpanBox, railHeight, .09f));
                Expect($"Apron End Guardrail {endName} {sideName}",
                    new Vector3(cx + sign * apronGuardEndBox, railY, cz + zSide * 2.39f),
                    new Vector3(.09f, railHeight, 3f));
            }
        }
        foreach (var flare in FrontBridgeFlares)
        {
            var deckPose = FrontBridgeFlareDeckPose(cx, cz, flare.full, flare.narrow, flare.zSide, footway.center.y);
            Expect("Wing Flare Deck " + flare.suffix, deckPose.center,
                new Vector3(FrontBridgeFlareLength, .36f, FrontBridgeFlareWidth), deckPose.rotation);
            var guardPose = FrontBridgeFlareGuardPose(cx, cz, flare.full, flare.narrow, flare.zSide, railY);
            Expect("Wing Flare Guardrail " + flare.suffix, guardPose.center,
                new Vector3(FrontBridgeFlareLength, railHeight, .09f), guardPose.rotation);
        }
        var children = collision.Cast<Transform>().ToArray();
        if (children.Length != expectedBoxes.Count || children.Any(child => !expectedBoxes.ContainsKey(child.name)))
            throw new InvalidOperationException("Front bridge walkway collision contains missing or unexpected boxes.");
        foreach (var child in children)
        {
            var box = child.GetComponent<BoxCollider>();
            var expected = expectedBoxes[child.name];
            if (box == null || !box.enabled || box.isTrigger ||
                Vector3.Distance(child.position, expected.center) > tolerance ||
                Quaternion.Angle(child.rotation, expected.rotation) > .1f ||
                Vector3.Distance(box.size, expected.size) > tolerance)
                throw new InvalidOperationException("Front bridge walkway collision box is misconfigured: " + child.name);
        }

        // One-metre ground trap grid on every platform: 16x4 middle and 8x4 on each side.
        var lanes = world.GetComponentInChildren<MonsterPathGrid>();
        Transform group = world.Find(FrontBridgePlatformGroup);
        var groundTrap = Resources.Load<TrapDefinition>("AutoSentryTurret");
        if (group == null || lanes == null || groundTrap == null)
            throw new InvalidOperationException("Front bridge platform grids require the facility lattice and a ground trap definition.");
        Vector3 anchor = TrapGridAuthoring.GroundAnchor(lanes);
        foreach (var (id, offsetX, width, _) in FrontBridgePlatforms)
        {
            string gridName = FrontBridgePlatformGridNameFor(id);
            var grid = group.Find(gridName)?.GetComponent<TrapPlacementGrid>();
            float minX = cx + offsetX - width * .5f, maxX = cx + offsetX + width * .5f;
            int columns = Mathf.RoundToInt(width);
            if (grid == null || !IsFrontBridgePlatformGrid(grid) ||
                grid.Surface != TrapPlacementGrid.SurfaceKind.Platform || grid.IsMountedSurface ||
                grid.Columns != lanes.Columns || grid.Rows != lanes.Rows ||
                Mathf.Abs(grid.CellSize - lanes.CellSize) > tolerance || Mathf.Abs(grid.CellSize - 1f) > tolerance ||
                Mathf.Abs(grid.PlacementHeight - (platformTop + TrapGridAuthoring.SurfaceOffset)) > tolerance)
                throw new InvalidOperationException("Front bridge " + id + " platform trap grid is missing or misconfigured.");
            if (!groundTrap.AllowsPlatformPlacement || !grid.TryGetFootprint(groundTrap, out var footprint) ||
                footprint != new Vector2Int(2, 2))
                throw new InvalidOperationException("Front bridge " + id + " platform grid requires a 2 x 2 ground trap definition.");
            var openCells = new List<Vector2Int>();
            for (int y = 0; y < grid.Rows; y++)
            for (int x = 0; x < grid.Columns; x++)
                if (grid.IsOpen(new Vector2Int(x, y))) openCells.Add(new Vector2Int(x, y));
            int expectedCells = columns * 4;
            if (openCells.Count != expectedCells)
                throw new InvalidOperationException("Front bridge " + id + " platform must open exactly " + expectedCells +
                    " one-metre trap cells, found " + openCells.Count);
            for (int row = 0; row < 4; row++)
            for (int column = 0; column < columns; column++)
            {
                float x = minX + column + .5f;
                float z = cz - FrontBridgePlatformDepth * .5f + row + .5f;
                Vector3 center = new Vector3(x, platformTop + TrapGridAuthoring.SurfaceOffset, z);
                Vector3 delta = (new Vector3(x, 0f, z) - anchor) / grid.CellSize;
                if (Mathf.Abs(delta.x - Mathf.Round(delta.x)) > tolerance || Mathf.Abs(delta.z - Mathf.Round(delta.z)) > tolerance)
                    throw new InvalidOperationException("Front bridge " + id + " platform cell is off the one-metre facility lattice: " + center);
                var cell = new Vector2Int(Mathf.RoundToInt(delta.x), Mathf.RoundToInt(delta.z));
                if (!grid.IsOpen(cell) || Vector3.Distance(grid.CellToWorld(cell), center) > .01f)
                    throw new InvalidOperationException("Front bridge " + id + " platform trap grid is missing or misaligned at " + center);
                if (!Physics.Raycast(center + Vector3.up * .5f, Vector3.down, out var hit, 1f, ~0, QueryTriggerInteraction.Ignore) ||
                    Mathf.Abs(hit.point.y - platformTop) > .03f)
                    throw new InvalidOperationException("Front bridge " + id + " platform cell lacks aligned deck support at " + center);
            }
            int placements = 0;
            foreach (var cell in openCells)
            {
                if (cell.x + footprint.x > grid.Columns || cell.y + footprint.y > grid.Rows) continue;
                bool fits = true;
                for (int dy = 0; dy < footprint.y && fits; dy++)
                for (int dx = 0; dx < footprint.x && fits; dx++)
                    fits = grid.IsOpen(cell + new Vector2Int(dx, dy));
                if (!fits) continue;
                if (!grid.CanPlaceTrap(cell, groundTrap, out string failure))
                    throw new InvalidOperationException("Front bridge " + id + " platform rejects a 2 x 2 ground trap at " + cell + ": " + failure);
                placements++;
            }
            int expectedPlacements = (columns - 1) * 3;
            if (placements != expectedPlacements)
                throw new InvalidOperationException("Front bridge " + id + " platform must accept " + expectedPlacements +
                    " ground trap footprints, found " + placements);
            Debug.Log($"FACILITY_FRONT_BRIDGE_PLATFORM_PASS {id} x=[{minX},{maxX}] z=[{cz - 2f},{cz + 2f}] " +
                $"top={platformTop:F2} walkways=2x2m cells={columns}x4 placements={placements} mirrored_z={cz} mirrored_x={cx}");
        }
    }

    private static void ValidateApronJoints(Renderer[] parts, Bounds footway)
    {
        const float tolerance = .002f;
        foreach (int sx in new[] { -1, 1 })
        foreach (int sz in new[] { -1, 1 })
        {
            Renderer Part(string name) => parts.Single(p => p.name == name &&
                (p.bounds.center.x - footway.center.x) * sx > 19f && (p.bounds.center.z - footway.center.z) * sz > 0f);
            Vector3 End(Renderer p, int direction) => p.transform.TransformPoint(Vector3.right * (.5f * sx * direction));
            foreach (string member in new[] { "Guard", "Stringer", "Channel" })
            {
                var wing = Part("Wing " + member);
                var apron = Part("Apron " + member);
                var corner = Part("Apron End " + member);
                var target = corner.bounds.center;
                target.z = apron.bounds.center.z;
                if (member == "Channel") target.x -= sx * corner.bounds.extents.x;
                if (Vector3.Distance(End(wing, 1), End(apron, -1)) > tolerance ||
                    Vector3.Distance(End(apron, 1), target) > tolerance ||
                    Mathf.Abs(wing.bounds.size.y - apron.bounds.size.y) > tolerance ||
                    Mathf.Abs(wing.bounds.size.z - apron.bounds.size.z) > tolerance ||
                    Mathf.Abs(corner.bounds.size.x - apron.bounds.size.z) > tolerance)
                    throw new InvalidOperationException($"Open bridge {member} joint at X{sx}, Z{sz}.");
            }
            var diagonal = Part("Apron Lattice").transform;
            Vector3 lower = End(Part("Wing Channel"), 1);
            Vector3 upper = new Vector3(Part("Apron End Channel").bounds.center.x, footway.min.y + .02f, lower.z);
            if (Vector3.Distance(diagonal.TransformPoint(Vector3.left * .5f), lower) > tolerance ||
                Vector3.Distance(diagonal.TransformPoint(Vector3.right * .5f), upper) > tolerance)
                throw new InvalidOperationException($"Misaligned apron brace at X{sx}, Z{sz}.");
        }
        Debug.Log("FACILITY_FRONT_BRIDGE_JOINTS_PASS: all four apron seams and corner braces within 2 mm.");
    }

    private static void ValidateFrontBridgePlatformWalks(CharacterController controller)
    {
        var world = GameObject.Find(MapForgeWorldImporter.RootName)?.transform;
        if (world == null) throw new InvalidOperationException("Facility world root is missing.");
        Transform bridge = FrontBridge(world);
        Bounds footway = bridge.Find("Footway").GetComponent<Renderer>().bounds;
        float top = footway.max.y, platformTop = top + FrontBridgePlatformRise, cz = footway.center.z;
        var landings = world.GetComponentsInChildren<MapForgeObjectProperties>(true)
            .Where(marker => marker.objectId is "exterior-flank-access-left-landing" or "exterior-flank-access-right-landing")
            .ToDictionary(marker => marker.objectId, marker => marker.GetComponentInChildren<BoxCollider>().bounds);
        foreach (float side in new[] { -1f, 1f })
        {
            string label = side < 0f ? "left" : "right";
            var landing = landings[FlankAccessPrefix + label + "-landing"];
            Vector3 landingTop = new Vector3(landing.center.x, landing.max.y, landing.center.z);
            foreach (float zSide in new[] { -1f, 1f })
            {
                string end = zSide < 0f ? "front" : "rear";
                // Middle platform: narrow deck -> middle flare -> 2 m walkway.
                WalkWingRoute(controller, $"front bridge middle {end} walkway {label}",
                    new Vector3(side * 13f, top, cz),
                    new Vector3(side * 9.6f, top, cz + zSide * 1f),
                    new Vector3(side * 8.5f, top, cz + zSide * 2.7f),
                    new Vector3(side * 7f, top, cz + zSide * 3f),
                    new Vector3(0f, top, cz + zSide * 3f));
                // Side platform: narrow deck -> inner flare -> 2 m walkway up to the outer end.
                WalkWingRoute(controller, $"front bridge {label} side {end} walkway",
                    new Vector3(side * 13f, top, cz),
                    new Vector3(side * 17f, top, cz + zSide * .2f),
                    new Vector3(side * 18.4f, top, cz + zSide * 1f),
                    new Vector3(side * 19.5f, top, cz + zSide * 2.7f),
                    new Vector3(side * 21f, top, cz + zSide * 3f),
                    new Vector3(side * 26.5f, top, cz + zSide * 3f));
            }
            // Side platform to the stair landing through the 2 m outer opening.
            WalkWingRoute(controller, $"front bridge {label} side platform crossing",
                new Vector3(side * 24f, top, cz - 3f),
                new Vector3(side * 24f, platformTop, cz - 1.5f),
                new Vector3(side * 24f, platformTop, cz),
                new Vector3(side * 27.2f, platformTop, cz),
                new Vector3(side * 28.5f, top, cz),
                landingTop);
            foreach (float zSide in new[] { -1f, 1f })
            {
                // Stair landing -> widened apron -> sideways past the fixed grid band -> 2 m walkway.
                WalkWingRoute(controller, $"front bridge {label} apron {(zSide < 0f ? "front" : "rear")} side-step",
                    landingTop,
                    new Vector3(side * 28.6f, top, cz),
                    new Vector3(side * 28.6f, top, cz + zSide * 3f),
                    new Vector3(side * 24f, top, cz + zSide * 3f),
                    new Vector3(side * 21f, top, cz + zSide * 3f));
            }
        }
        WalkWingRoute(controller, "front bridge middle platform crossing",
            new Vector3(0f, top, cz - 3f),
            new Vector3(0f, platformTop, cz - 1.5f),
            new Vector3(0f, platformTop, cz),
            new Vector3(6f, platformTop, cz),
            new Vector3(-6f, platformTop, cz),
            new Vector3(0f, platformTop, cz),
            new Vector3(0f, platformTop, cz + 1.5f),
            new Vector3(0f, top, cz + 3f));
        Debug.Log("FACILITY_FRONT_BRIDGE_PLATFORM_WALK_PASS: actual FPS capsule walked all three platforms, " +
            "their front and rear 2 m walkways, all flares, both widened landing aprons (including side-step detours " +
            "around the fixed trap grids) and the stair landings in both directions.");
    }

    [MenuItem("MapForge/Update Facility Front Bridge")]
    public static void UpdateFacilityFrontBridge()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        AfterThunderSetAuthoring.UpdateFrontBridgePrefab(scene);
        RebindApprovedAfterThunder(scene);
        ValidateFacilityGeometry(scene);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save the front bridge.");
        ValidateSavedScene();
        Debug.Log("FACILITY_FRONT_BRIDGE_SAVED_PASS");
    }
}
