using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(MonsterPathGrid))]
public sealed class MonsterPathGridEditor : Editor
{
    private SerializedProperty columns, rows, cellSize, pathHeight;
    private Vector2Int inspectorPage;
    private bool scenePaintMode;
    private GridPermission paintPermission = GridPermission.MonsterTravel;
    private bool paintOpen = true;
    private bool painting;
    private int brushRadius;
    private readonly Vector3[] cellCorners = new Vector3[4];

    private void OnEnable()
    {
        columns = serializedObject.FindProperty("columns");
        rows = serializedObject.FindProperty("rows");
        cellSize = serializedObject.FindProperty("cellSize");
        pathHeight = serializedObject.FindProperty("pathHeight");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        EditorGUILayout.PropertyField(columns, new GUIContent("列数"));
        EditorGUILayout.PropertyField(rows, new GUIContent("行数"));
        EditorGUILayout.PropertyField(cellSize, new GUIContent("格子大小"));
        EditorGUILayout.PropertyField(pathHeight, new GUIContent("路径高度"));
        serializedObject.ApplyModifiedProperties();

        var grid = (MonsterPathGrid)target;
        grid.EnsureCellData();
        EditorGUILayout.Space(6f);
        EditorGUILayout.LabelField("共享网格权限", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("每格分别设置怪物通行与陷阱放置权限。", EditorStyles.wordWrappedMiniLabel);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("全部开放怪物通行")) SetAll(grid, GridPermission.MonsterTravel, true);
        if (GUILayout.Button("全部关闭怪物通行")) SetAll(grid, GridPermission.MonsterTravel, false);
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("全部开放陷阱放置")) SetAll(grid, GridPermission.TrapPlacement, true);
        if (GUILayout.Button("全部关闭陷阱放置")) SetAll(grid, GridPermission.TrapPlacement, false);
        EditorGUILayout.EndHorizontal();
        RectInt visible = GridInspectorPage.VisibleCells(grid.Columns, grid.Rows, ref inspectorPage);
        for (int y = visible.yMax - 1; y >= visible.yMin; y--)
        {
            EditorGUILayout.BeginHorizontal();
            for (int x = visible.xMin; x < visible.xMax; x++)
            {
                var cell = new Vector2Int(x, y);
                DrawPermissionToggle(grid, cell, GridPermission.MonsterTravel, "M", new Color(0.35f, 0.8f, 1f));
                DrawPermissionToggle(grid, cell, GridPermission.TrapPlacement, "T", new Color(0.45f, 1f, 0.45f));
            }
            EditorGUILayout.EndHorizontal();
        }
        GUI.backgroundColor = Color.white;
        EditorGUILayout.Space(6f);
        scenePaintMode = EditorGUILayout.ToggleLeft("场景视图刷格", scenePaintMode);
        using (new EditorGUI.DisabledScope(!scenePaintMode))
        {
            paintPermission = (GridPermission)EditorGUILayout.EnumPopup("编辑权限", paintPermission);
            brushRadius = EditorGUILayout.IntSlider("刷子半径", brushRadius, 0, 4);
            paintOpen = EditorGUILayout.Toggle("开放权限", paintOpen);
        }
        if (scenePaintMode) SceneView.RepaintAll();
    }

    private void DrawPermissionToggle(MonsterPathGrid grid, Vector2Int cell, GridPermission permission,
        string label, Color openColor)
    {
        bool open = grid.Allows(cell, permission);
        GUI.backgroundColor = open ? openColor : new Color(0.35f, 0.35f, 0.35f);
        if (GUILayout.Button(open ? label : ".", GUILayout.Width(24f), GUILayout.Height(22f)))
        {
            Undo.RecordObject(grid, "Change shared grid permission");
            grid.SetPermission(cell, permission, !open);
            EditorUtility.SetDirty(grid);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(grid.gameObject.scene);
        }
    }

    private static void SetAll(MonsterPathGrid grid, GridPermission permission, bool value)
    {
        Undo.RecordObject(grid, "Change all shared grid permissions");
        for (int y = 0; y < grid.Rows; y++)
        for (int x = 0; x < grid.Columns; x++)
            grid.SetPermission(new Vector2Int(x, y), permission, value);
        EditorUtility.SetDirty(grid);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(grid.gameObject.scene);
        SceneView.RepaintAll();
    }

    private void OnSceneGUI()
    {
        if (!scenePaintMode) return;
        var grid = (MonsterPathGrid)target;
        Event evt = Event.current;
        if ((evt.type == EventType.Layout || evt.type == EventType.MouseDown || painting) && !evt.alt)
            HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));

        Plane plane = new Plane(grid.transform.up, grid.CellToWorld(Vector2Int.zero));
        Ray ray = HandleUtility.GUIPointToWorldRay(evt.mousePosition);
        if (!plane.Raycast(ray, out float distance) || !grid.TryWorldToCell(ray.GetPoint(distance), out Vector2Int center))
            return;

        bool active = grid.Allows(center, paintPermission);
        Handles.color = active ? new Color(0.2f, 1f, 0.35f, 0.28f) : new Color(1f, 0.2f, 0.2f, 0.28f);
        for (int y = -brushRadius; y <= brushRadius; y++)
        for (int x = -brushRadius; x <= brushRadius; x++)
        {
            Vector2Int cell = center + new Vector2Int(x, y);
            if (!grid.IsInside(cell)) continue;
            DrawCell(grid, cell);
        }

        if (evt.type == EventType.MouseDown && (evt.button == 0 || evt.button == 1) && !evt.alt)
        {
            painting = true;
            Paint(grid, center, evt.button == 0 ? paintOpen : !paintOpen);
            evt.Use();
        }
        else if (evt.type == EventType.MouseDrag && painting && (evt.button == 0 || evt.button == 1) && !evt.alt)
        {
            Paint(grid, center, evt.button == 0 ? paintOpen : !paintOpen);
            evt.Use();
        }
        else if (evt.type == EventType.MouseUp && painting)
        {
            painting = false;
            evt.Use();
        }
    }

    private void DrawCell(MonsterPathGrid grid, Vector2Int cell)
    {
        Vector3 center = grid.CellToWorld(cell);
        Vector3 right = grid.transform.TransformVector(Vector3.right * grid.CellSize * 0.5f);
        Vector3 forward = grid.transform.TransformVector(Vector3.forward * grid.CellSize * 0.5f);
        cellCorners[0] = center - right - forward;
        cellCorners[1] = center - right + forward;
        cellCorners[2] = center + right + forward;
        cellCorners[3] = center + right - forward;
        Handles.DrawSolidRectangleWithOutline(cellCorners, Handles.color, Color.clear);
    }

    private void Paint(MonsterPathGrid grid, Vector2Int center, bool value)
    {
        Undo.RecordObject(grid, "Paint shared grid permissions");
        for (int y = -brushRadius; y <= brushRadius; y++)
        for (int x = -brushRadius; x <= brushRadius; x++)
        {
            Vector2Int cell = center + new Vector2Int(x, y);
            if (grid.IsInside(cell)) grid.SetPermission(cell, paintPermission, value);
        }
        EditorUtility.SetDirty(grid);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(grid.gameObject.scene);
        SceneView.RepaintAll();
    }
}
