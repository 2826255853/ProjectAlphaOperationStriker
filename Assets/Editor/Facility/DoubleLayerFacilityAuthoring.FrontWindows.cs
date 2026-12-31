using System;
using System.IO;
using System.Linq;
using AlphaStriker.Cinematics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Layout = AlphaStriker.Cinematics.FacilityFrontWindowsLayout;

public static partial class DoubleLayerFacilityAuthoring
{
    internal const string FrontRailId = "2f-front-edge-rail";
    private const string OldFrontGrappleName = "Front Facade Grapple Zone";
    private const string FrontWindowCollisionName = "Front Maintenance Collision";
    private const string RailSegmentPrefix = "Front guard segment ";

    [MenuItem("MapForge/Update Facility Front Windows")]
    public static void UpdateFrontWindows()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var world = GameObject.Find(MapForgeWorldImporter.RootName);
        string backup = Path.Combine(OutputDirectory, "backup", "front-windows-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
        Directory.CreateDirectory(backup);
        string prefab = AfterThunderSetAuthoring.ClerestoryPrefabPath;
        string[] assets = { ScenePath, AfterThunderStage.ScenePath, prefab, Path.ChangeExtension(prefab, ".asset") };
        foreach (string path in assets.SelectMany(path => new[] { path, path + ".meta" }))
            File.Copy(path, Path.Combine(backup, Path.GetFileName(path)));

        try
        {
            AfterThunderSetAuthoring.UpdateClerestoryPrefab(scene);
            ConfigureFrontWindowCollision(world);
            ConfigureGrappleZones(world);
            ValidateApprovedAfterThunder(scene);
            ValidateFacilityGeometry(scene);
            AfterThunderStage.RefreshFrontEdge(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save " + ScenePath);
            ValidateSavedScene();
        }
        catch
        {
            foreach (string path in assets)
                File.Copy(Path.Combine(backup, Path.GetFileName(path)), path, true);
            AssetDatabase.Refresh();
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            throw;
        }
    }

    private static Transform FrontWindowsFacade(Scene scene, out Transform gate)
    {
        var bindings = FindAfterThunderBindings(scene, out _);
        gate = bindings ? bindings.gateAnchor : null;
        var facade = bindings ? bindings.facade : null;
        if (!gate || !facade || !facade.Find(Layout.GroupName))
            throw new InvalidOperationException("The shared clerestory is missing its maintenance platforms.");
        return facade;
    }

    private static Transform AddFrontWindowNode(Transform parent, string name)
    {
        var node = new GameObject(name).transform;
        node.SetParent(parent, false);
        node.gameObject.isStatic = true;
        return node;
    }

    private static BoxCollider AddFrontWindowBox(Transform parent, string name, Vector3 center, Vector3 size)
    {
        var node = AddFrontWindowNode(parent, name);
        node.localPosition = center;
        var box = node.gameObject.AddComponent<BoxCollider>();
        box.size = size;
        return box;
    }

    private static void ConfigureFrontWindowCollision(GameObject world)
    {
        var facade = FrontWindowsFacade(world.scene, out var gate);
        var oldZone = gate.Find(OldFrontGrappleName);
        if (oldZone) Object.DestroyImmediate(oldZone.gameObject);
        var oldGroup = gate.Find(FrontWindowCollisionName);
        if (oldGroup) Object.DestroyImmediate(oldGroup.gameObject);
        var group = AddFrontWindowNode(gate, FrontWindowCollisionName);
        group.SetPositionAndRotation(facade.position, facade.rotation);
        ConfigureFrontGuard(world, facade);

        float cursor = -36f;
        foreach (float x in Layout.Centers)
        {
            float left = x - Layout.OpeningWidth * .5f;
            AddClosedWindowCollision(cursor, left);
            cursor = x + Layout.OpeningWidth * .5f;

            var platform = AddFrontWindowNode(group, Layout.PlatformName(x));
            platform.localPosition = new Vector3(x, Layout.Floor, 0);
            var visual = facade.Find(Layout.GroupName).Find(platform.name);
            var beam = visual.Find(Layout.BeamName);
            AddFrontWindowBox(platform, Layout.BeamName, beam.localPosition, beam.localScale);

            float grateFront = Layout.DeckFront + Layout.BeamDepth;
            float depth = Layout.DeckBack - grateFront;
            AddFrontWindowBox(platform, Layout.DeckName,
                new Vector3(0, -.05f, (Layout.DeckBack + grateFront) * .5f), new Vector3(Layout.DeckWidth, .10f, depth));
            foreach (int side in new[] { -1, 1 })
            {
                AddFrontWindowBox(platform, "Side guard",
                    new Vector3(side * Layout.SideRailX, .494f, -1.83f), new Vector3(.10f, .988f, 2.34f));
                float width = (Layout.DeckWidth - Layout.FrontClearWidth) * .5f;
                AddFrontWindowBox(platform, "Front guard",
                    new Vector3(side * (Layout.FrontClearWidth * .5f + width * .5f), .494f, -2.98f),
                    new Vector3(width, .988f, .10f));
            }
        }
        AddClosedWindowCollision(cursor, 36f);
        Physics.SyncTransforms();

        void AddClosedWindowCollision(float left, float right)
        {
            float height = Layout.Header - Layout.Floor;
            AddFrontWindowBox(group, "Closed clerestory",
                new Vector3((left + right) * .5f, Layout.Floor + height * .5f, -.53f),
                new Vector3(right - left, height, .28f));
        }
    }

    internal static void AlignFrontGuard(GameObject world) =>
        ConfigureFrontGuard(world, FrontWindowsFacade(world.scene, out _), recordUndo: true);

    private static void ConfigureFrontGuard(GameObject world, Transform facade, bool recordUndo = false, bool validateOnly = false)
    {
        var rail = world.GetComponentsInChildren<MapForgeObjectProperties>(true).Single(p => p.objectId == FrontRailId);
        var geometry = rail.transform.Find(FrontRailId);
        var original = geometry ? geometry.GetComponent<BoxCollider>() : null;
        var originalRenderer = geometry ? geometry.GetComponent<MeshRenderer>() : null;
        var mesh = geometry ? geometry.GetComponent<MeshFilter>()?.sharedMesh : null;
        if (!original || !originalRenderer || !mesh)
            throw new InvalidOperationException("Missing original front guard geometry.");

        if (!validateOnly && !recordUndo)
        {
            original.enabled = false;
            originalRenderer.enabled = false;
        }
        if (original.enabled || originalRenderer.enabled)
            throw new InvalidOperationException("The continuous front guard is still enabled.");

        var axis = geometry.TransformVector(Vector3.forward);
        if (Mathf.Abs(Vector3.Dot(axis.normalized, facade.right)) < .999f)
            throw new InvalidOperationException("The front guard is not parallel to the clerestory.");
        float half = original.size.z * .5f;
        float start = original.center.z - half;
        float end = original.center.z + half;
        float inset = Layout.OpeningWidth * .5f / axis.magnitude;
        int index = 0;
        foreach (float center in Layout.Centers.Select(x => geometry.InverseTransformPoint(facade.TransformPoint(Vector3.right * x)).z)
                     .OrderBy(z => z))
        {
            if (center - inset <= start || center + inset >= end)
                throw new InvalidOperationException("Front maintenance opening falls outside its guard.");
            Segment(start, center - inset);
            start = center + inset;
        }
        Segment(start, end);
        if (geometry.Cast<Transform>().Count(part => part.name.StartsWith(RailSegmentPrefix, StringComparison.Ordinal)) != index)
            throw new InvalidOperationException("Unexpected front guard segments.");

        void Segment(float from, float to)
        {
            string name = RailSegmentPrefix + ++index;
            var part = geometry.Find(name);
            if (!part && !recordUndo && !validateOnly)
            {
                part = AddFrontWindowNode(geometry, name);
                part.gameObject.layer = rail.gameObject.layer;
                part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                part.gameObject.AddComponent<MeshRenderer>().sharedMaterials = originalRenderer.sharedMaterials;
                part.gameObject.AddComponent<BoxCollider>().sharedMaterial = original.sharedMaterial;
            }
            var box = part ? part.GetComponent<BoxCollider>() : null;
            if (!box || !box.enabled || box.isTrigger)
                throw new InvalidOperationException("Missing solid front guard segment " + name);
            var center = new Vector3(original.center.x, original.center.y, (from + to) * .5f);
            var size = new Vector3(original.size.x, original.size.y, to - from);
            if (Vector3.Distance(part.localPosition, center) < .00001f &&
                Vector3.Distance(part.localScale, size) < .00001f) return;
            if (validateOnly) throw new InvalidOperationException("Misaligned front guard segment " + name);
            if (recordUndo) Undo.RecordObject(part, "Move front guard around maintenance openings");
            part.localPosition = center;
            part.localScale = size;
        }
    }

    private static CharacterController FrontWindowsPlayerCapsule()
    {
        var player = Resources.Load<GameObject>("FPSPlayer");
        var controller = player ? player.GetComponentInChildren<CharacterController>(true) : null;
        if (!controller) throw new InvalidOperationException("FPSPlayer has no CharacterController.");
        return controller;
    }
}

