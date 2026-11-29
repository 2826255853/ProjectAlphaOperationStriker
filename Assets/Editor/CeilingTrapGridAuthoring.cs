using System;
using UnityEditor.SceneManagement;
using UnityEditor;
using UnityEngine;

/// <summary>Shared full import, incremental sync and Unity authoring implementation.</summary>
public static class CeilingTrapGridAuthoring
{
    public static bool TryFit(BoxCollider support, float cellSize, out Vector3 origin,
        out Quaternion rotation, out int columns, out int rows, out string failure)
    {
        origin = Vector3.zero; rotation = Quaternion.identity; columns = rows = 0;
        failure = "天花板需要水平、静态、正缩放的盒体底面支撑。";
        if (support == null || !support.enabled || support.isTrigger || !support.gameObject.isStatic
            || !support.gameObject.activeInHierarchy || cellSize < .01f) return false;
        Transform t = support.transform;
        Vector3 scale = t.lossyScale;
        if (scale.x <= 0f || scale.y <= 0f || scale.z <= 0f
            || Vector3.Dot(t.up, Vector3.up) < .999f) return false;
        columns = Mathf.FloorToInt(support.size.x * scale.x / cellSize + .001f);
        rows = Mathf.FloorToInt(support.size.z * scale.z / cellSize + .001f);
        if (columns < 1 || rows < 1 || columns > 256 || rows > 256)
        { failure = "天花板底面必须能容纳 1–256 行/列完整格。"; return false; }
        rotation = Quaternion.LookRotation(-t.up, t.forward);
        Vector3 bottom = t.TransformPoint(support.center - Vector3.up * support.size.y * .5f);
        origin = bottom - t.right * (columns * cellSize * .5f) - t.forward * (rows * cellSize * .5f);
        failure = string.Empty;
        return true;
    }

    public static void Configure(TrapPlacementGrid grid, BoxCollider support,
        MapForgeSceneOrganization.CeilingTrapGridMap mapping)
    {
        if (!TryFit(support, mapping.cellSize, out Vector3 origin, out Quaternion rotation,
            out int columns, out int rows, out string failure)) throw new ArgumentException(failure);
        if (!mapping.autoFit)
        {
            origin = grid.transform.parent.TransformPoint(Vector(mapping.origin));
            rotation = grid.transform.parent.rotation * Quaternion.Euler(Vector(mapping.rotation) * Mathf.Rad2Deg);
            columns = mapping.columns; rows = mapping.rows;
        }
        grid.transform.localScale = Vector3.one;
        grid.transform.SetPositionAndRotation(origin, rotation);
        // Mounted local XY correspond to the support's XZ axes. Cancel parent
        // scale so cellSize, authored solid bounds and offsets stay in metres.
        Vector3 scale = grid.transform.lossyScale;
        grid.transform.localScale = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z);
        var open = new bool[columns * rows];
        for (int y = 0; y < rows; y++) for (int x = 0; x < columns; x++)
            open[x + y * columns] = mapping.openCells == null || x >= mapping.columns || y >= mapping.rows
                || mapping.openCells[x + y * mapping.columns];
        grid.ConfigureLayout(columns, rows, mapping.cellSize, 0f, open,
            TrapPlacementGrid.SurfaceKind.Ground, TrapMountType.Ceiling, support, mapping.surfaceOffset);
        // A grid can be created beside its support and sampled in the same
        // frame (including Play Mode authoring/tests). Push transforms before
        // permanently closing cells whose probes miss the support.
        Physics.SyncTransforms();
        for (int y = 0; y < rows; y++) for (int x = 0; x < columns; x++)
        {
            var cell = new Vector2Int(x, y);
            if (!grid.HasSurfaceSupport(cell, Vector2Int.one, null, out _)) grid.SetOpen(cell, false);
        }
    }

    private static Vector3 Vector(float[] v) => v != null && v.Length == 3 ? new Vector3(v[0], v[1], v[2]) : Vector3.zero;

    [MenuItem("Tools/塔防/为选中盒体底面创建天花板网格")]
    public static void CreateForSelection()
    {
        var support = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInChildren<BoxCollider>() : null;
        if (!TryFit(support, 1f, out _, out _, out _, out _, out string failure))
        { Debug.LogWarning(failure); return; }
        Transform existing = support.transform.Find("CeilingTrapGrid_Authored");
        GameObject go = existing != null ? existing.gameObject : new GameObject("CeilingTrapGrid_Authored");
        if (existing == null) { Undo.RegisterCreatedObjectUndo(go, "Create ceiling grid"); go.transform.SetParent(support.transform, false); }
        Undo.RecordObject(go.transform, "Fit ceiling grid");
        var grid = go.GetComponent<TrapPlacementGrid>() ?? Undo.AddComponent<TrapPlacementGrid>(go);
        Undo.RecordObject(grid, "Configure ceiling grid");
        Configure(grid, support, new MapForgeSceneOrganization.CeilingTrapGridMap());
        EditorUtility.SetDirty(grid);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(go.scene);
        Selection.activeGameObject = go;
    }
}
