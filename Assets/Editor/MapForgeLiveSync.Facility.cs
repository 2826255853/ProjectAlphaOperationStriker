using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Facility = DoubleLayerFacilityAuthoring;

public static partial class MapForgeLiveSync
{
    // The facility builds its routes, grids and gameplay outside the generic importer.
    // Only translations of these existing references can use the incremental path.
    private static readonly HashSet<string> FacilityPositionIds = new(StringComparer.Ordinal)
    {
        Facility.AfterThunderGateId, "door-jamb-0--1", "door-jamb-0-1", "door-roller-0", "entrance-lintel-0",
        Facility.AfterThunderWallFarId, Facility.AfterThunderWallNearId, "front-wall-0", "front-wall-3",
        Facility.AfterThunderMiddleEntranceId, Facility.AfterThunderMiddleRouteStartId, Facility.AfterThunderMiddleRouteNextId
    };

    private static bool TargetsFacility(string sceneName, string world = null)
    {
        string facilityName = Path.GetFileNameWithoutExtension(Facility.ScenePath);
        return string.Equals(sceneName, facilityName, StringComparison.OrdinalIgnoreCase) ||
            (!string.IsNullOrWhiteSpace(world) && string.Equals(
                Sanitize(JsonUtility.FromJson<MapForgeWorldImporter.World>(world)?.name),
                facilityName, StringComparison.OrdinalIgnoreCase));
    }

    private static string FacilityBuildRequired(string change) =>
        $"雷鸣工厂同步未写入（{change}）。请审核地图源变更，核对两处 double-layer-facility.json 的 SHA256，" +
        "再重新完整发送，或使用 MapForge/Build Double Layer Facility 并验证通行与布防。";

    private static string FullRebuildFacility(Revision revision, string sceneName, Outcome outcome)
    {
        outcome.SceneName = Path.GetFileNameWithoutExtension(Facility.ScenePath);
        if (!TargetsFacility(sceneName) || string.IsNullOrWhiteSpace(revision.world))
            return FacilityBuildRequired("完整重建缺少雷鸣工厂地图数据或目标地图名称不一致");
        var requested = MapForgeSceneOrganization.Parse(revision.world);
        var source = MapForgeSceneOrganization.Parse(File.ReadAllText(Facility.SourcePath));
        if (JsonUtility.ToJson(requested) != JsonUtility.ToJson(source))
            return FacilityBuildRequired("完整重建的地图内容与设施专用源不一致");

        Facility.BuildFacilityFromSource();
        RefreshDiagnostics(outcome);
        outcome.Ok = true;
        outcome.Log.Add("已使用设施专用生成器及已验收的外观清单。");
        return "已使用设施专用生成器完整重建雷鸣工厂并重绑《雷霆之后》。";
    }

    private static string IncrementFacility(Revision revision, Scene scene, GameObject world, Outcome outcome)
    {
        outcome.SceneName = scene.name;
        if (scene.isDirty) return "雷鸣工厂场景有未保存的修改。保存后重新发送即可。";

        var source = MapForgeSceneOrganization.Parse(File.ReadAllText(Facility.SourcePath))
            .objects.ToDictionary(node => node.id, StringComparer.Ordinal);
        var sceneObjects = MapForgeWorldImporter.IndexObjects(world);
        var deleted = revision.changes?.deleted ?? Array.Empty<string>();
        foreach (string id in deleted)
        {
            var anchor = FacilityPositionIds.OrderBy(key => key, StringComparer.Ordinal).FirstOrDefault(key => key == id ||
                (sceneObjects.TryGetValue(id, out var parent) && sceneObjects.TryGetValue(key, out var child) &&
                    child.transform.IsChildOf(parent.transform)));
            if (anchor != null) return FacilityBuildRequired($"删除必需锚点 {anchor}（变更 ID {id}）");
        }
        if (deleted.Length != 0) return FacilityBuildRequired("删除对象 " + string.Join(", ", deleted));
        if (revision.unityChanged) return FacilityBuildRequired("场景级 Unity 玩法映射变更");
        if (revision.changes?.created?.Length > 0)
            return FacilityBuildRequired("新增对象 " + string.Join(", ", revision.changes.created));

        var gridSupports = world.GetComponentsInChildren<TrapPlacementGrid>(true)
            .Select(grid => grid.SupportCollider).Where(support => support).ToArray();
        var positions = new Dictionary<Transform, Vector3>();
        foreach (var node in revision.objects ?? Array.Empty<MapForgeSceneOrganization.Node>())
        {
            string id = node?.id;
            if (string.IsNullOrEmpty(id) || !FacilityPositionIds.Contains(id) || !source.TryGetValue(id, out var baseline) ||
                !sceneObjects.TryGetValue(id, out var marker) || !FacilityPositionOnly(node, baseline) ||
                gridSupports.Any(support => support.transform.IsChildOf(marker.transform)))
                return FacilityBuildRequired("变更需要设施专用生成 " + id);
            var parent = string.IsNullOrEmpty(node.parentId) ? world.transform :
                sceneObjects.TryGetValue(node.parentId, out var parentMarker) ? parentMarker.transform : null;
            if (marker.transform.parent != parent)
                return FacilityBuildRequired("场景中的对象层级与源图不同 " + id);
            var position = new Vector3(node.transform.position[0], node.transform.position[1], node.transform.position[2]);
            if (!positions.TryAdd(marker.transform, position)) return FacilityBuildRequired("重复变更 ID " + id);
        }
        if (revision.changes?.updated?.Any(id => !sceneObjects.TryGetValue(id, out var marker) ||
                !positions.ContainsKey(marker.transform)) == true)
            return FacilityBuildRequired("增量缺少已更新对象的数据");

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("同步雷鸣工厂并重绑演出");
        try
        {
            foreach (var entry in positions.Where(entry => entry.Key.localPosition != entry.Value))
            {
                Undo.RegisterCompleteObjectUndo(entry.Key, "移动设施地图对象");
                entry.Key.localPosition = entry.Value;
                outcome.Updated++;
                outcome.Log.Add("移动：" + entry.Key.GetComponent<MapForgeObjectProperties>().objectId);
            }

            var entrance = sceneObjects[Facility.AfterThunderMiddleEntranceId].transform.position;
            var start = sceneObjects[Facility.AfterThunderMiddleRouteStartId].transform.position;
            if (Vector2.Distance(new Vector2(entrance.x, entrance.z), new Vector2(start.x, start.z)) > .01f)
                throw new InvalidOperationException("中路入口 enemy-spawn-middle 与 route-cargo-middle-start 须同步移动。");
            Facility.AlignShutters(world);
            Physics.SyncTransforms();
            int rebound = Facility.RebindApprovedAfterThunder(scene);
            Facility.AlignFrontGuard(world);
            Facility.ValidateFacilityGeometry(scene, writeCargoReport: false);
            RefreshDiagnostics(outcome);
            if (scene.isDirty && !EditorSceneManager.SaveScene(scene)) throw new IOException("保存雷鸣工厂场景失败。");
            Undo.CollapseUndoOperations(undoGroup);
            outcome.Ok = true;
            outcome.Log.Add($"重绑 {rebound} 个布景条目，已校验货运和布防。");
            return $"已增量更新雷鸣工厂：移动 {outcome.Updated} / 重绑 {rebound}。";
        }
        catch (Exception exception)
        {
            Undo.RevertAllDownToGroup(undoGroup);
            if (scene.isDirty) EditorSceneManager.OpenScene(scene.path, OpenSceneMode.Single);
            outcome.Updated = 0;
            outcome.Log.Clear();
            outcome.Log.Add(exception.Message);
            return FacilityBuildRequired(exception.Message);
        }
    }

    private static bool FacilityPositionOnly(MapForgeSceneOrganization.Node node, MapForgeSceneOrganization.Node baseline)
    {
        var position = node.transform?.position;
        if (position == null || position.Length != 3 || position.Any(value => !float.IsFinite(value))) return false;
        // A revision sends complete objects, including original Unity mappings. Compare the
        // rest with the facility source, and preserve the scene's filtered components.
        node.transform.position = baseline.transform.position;
        try { return JsonUtility.ToJson(node) == JsonUtility.ToJson(baseline); }
        finally { node.transform.position = position; }
    }
}
