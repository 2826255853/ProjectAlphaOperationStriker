using System;
using System.IO;
using System.Linq;
using AlphaStriker.Cinematics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;

/// <summary>
/// Scene-level After Thunder switch, director and anchor binding. The formal facility defaults
/// to AfterThunder and preserves an explicit Legacy selection during refresh and rebuild.
/// Anchors are derived from the saved scene (§3.2) under the "After Thunder Director" root.
/// </summary>
public static partial class DoubleLayerFacilityAuthoring
{
    public const string AfterThunderDirectorName = "After Thunder Director";
    public const string AfterThunderDefinitionPath = "Assets/Models/ThunderFoundryBoss/AfterThunder/AfterThunderDefinition.asset";
    public const string AfterThunderTestScenePath = "Assets/Scenes/TF04_BOSS_TEST.unity";
    public const string AfterThunderGateId = "door-head-0";
    public const string AfterThunderMiddleEntranceId = "enemy-spawn-middle";
    public const string AfterThunderMiddleRouteStartId = "route-cargo-middle-start";
    public const string AfterThunderMiddleRouteNextId = "route-cargo-route-middle-1";
    public const string AfterThunderWallFarId = "front-wall-2";
    public const string AfterThunderWallNearId = "front-wall-1";
    public const string AfterThunderGateAnchorName = "Gate Anchor";
    public const string AfterThunderMiddleAnchorName = "Middle Lane Anchor";
    public const string AfterThunderWallFarHitName = "Wall Far Hit";
    public const string AfterThunderWallNearHitName = "Wall Near Hit";
    public const float AfterThunderWallFarHitRatio = .72f;
    public const float AfterThunderWallNearHitRatio = .58f;

    // §3.2 first-pass reference values (metres). Preflight reports the measured anchors against them.
    public static readonly Vector3 AfterThunderGateReference = new Vector3(0f, 0f, -28.9f);
    public static readonly Vector3 AfterThunderMiddleReference = new Vector3(0f, 0f, -96f);
    public static readonly Vector3 AfterThunderWallFarHitReference = new Vector3(12f, 4.608f, -30f);
    public static readonly Vector3 AfterThunderWallNearHitReference = new Vector3(-12f, 3.712f, -30f);

    const float AfterThunderPositionTolerance = .01f;
    const float AfterThunderAngleTolerance = .1f;

    private static AfterThunderBindings.VersionChoice ReadAfterThunderVersion(string scenePath)
    {
        if (!File.Exists(scenePath)) return AfterThunderBindings.VersionChoice.AfterThunder;
        var scene = SceneManager.GetSceneByPath(scenePath);
        if (!scene.isLoaded) scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        var bindings = scene.GetRootGameObjects().SelectMany(root =>
            root.GetComponentsInChildren<AfterThunderBindings>(true)).SingleOrDefault();
        return bindings ? bindings.selectedVersion : AfterThunderBindings.VersionChoice.AfterThunder;
    }

    private static void ApplyApprovedAfterThunder(Scene scene, AfterThunderBindings.VersionChoice version)
    {
        BindAfterThunder(scene, version);
        int installed = AfterThunderSetAuthoring.SyncApproved(scene, install: true);
        Debug.Log($"AFTER_THUNDER_REBUILD_INSTALLED count={installed} version={version}");
    }

    internal static int RebindApprovedAfterThunder(Scene scene)
    {
        int updated = AfterThunderSetAuthoring.SyncApproved(scene, install: false);
        ConfigureFrontBridgeTrapPanels(FrontBridgeWorld(scene));
        ValidateApprovedAfterThunder(scene);
        return updated;
    }

    private static void ValidateApprovedAfterThunder(Scene scene)
    {
        AfterThunderSetAuthoring.ValidateApproved(scene);
        string reason = ValidateAfterThunderScene(scene, out string report);
        if (reason.Length != 0) throw new InvalidOperationException("Facility binding invalid: " + reason);
        Debug.Log("AFTER_THUNDER_SCENERY_CONSISTENCY_PASS " + report);
    }

    [MenuItem("Tools/Alpha Striker/雷霆之后/刷新测试关绑定（AfterThunder）", false, 130)]
    public static void RefreshAfterThunderTestScene()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(AfterThunderTestScenePath, OpenSceneMode.Single);
        var bindings = BindAfterThunder(scene, AfterThunderBindings.VersionChoice.AfterThunder);
        if (bindings.selectedVersion != AfterThunderBindings.VersionChoice.AfterThunder)
            throw new InvalidOperationException("Test scene must select AfterThunder.");
        // The wall preflight projects onto each original mesh's local face.
        // Static batching replaces MeshFilter.sharedMesh with a scene-wide mesh in Play Mode.
        foreach (var wall in new[] { bindings.wallFarAnchor.gameObject, bindings.wallNearAnchor.gameObject })
        {
            var flags = GameObjectUtility.GetStaticEditorFlags(wall);
            GameObjectUtility.SetStaticEditorFlags(wall, flags & ~StaticEditorFlags.BatchingStatic);
        }
        ValidateAfterThunderTestSceneConfig(bindings);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene, AfterThunderTestScenePath))
            throw new IOException("Save failed: " + AfterThunderTestScenePath);
        string reason = ValidateAfterThunderScene(scene, out string report);
        if (reason.Length > 0) throw new InvalidOperationException("Test binding invalid: " + reason);
        Debug.Log("AFTER_THUNDER_TEST_BINDING_PASS version=" + bindings.selectedVersion + " " + report);
    }

    [MenuItem("Tools/Alpha Striker/雷霆之后/刷新正式场景绑定（保留所选版本）", false, 131)]
    public static void RefreshAfterThunderFacilityScene()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var version = ReadAfterThunderVersion(ScenePath);
        var bindings = BindAfterThunder(scene, version);
        RebindApprovedAfterThunder(scene);
        if (bindings.EffectiveVersion != version)
            throw new InvalidOperationException("Formal scene did not retain its selected version: " + version);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene, ScenePath))
            throw new IOException("Save failed: " + ScenePath);
        string reason = ValidateAfterThunderScene(scene, out string report);
        if (reason.Length > 0) throw new InvalidOperationException("Facility binding invalid: " + reason);
        Debug.Log("AFTER_THUNDER_FACILITY_BINDING_PASS version=" + bindings.selectedVersion + " " + report);
    }

    [MenuItem("Tools/Alpha Striker/雷霆之后/预检场景绑定", false, 132)]
    public static void PreflightAfterThunder()
    {
        var facility = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        string facilityReason = ValidateAfterThunderScene(facility, out string facilityReport);
        var test = EditorSceneManager.OpenScene(AfterThunderTestScenePath, OpenSceneMode.Single);
        string testReason = ValidateAfterThunderScene(test, out string testReport);
        Debug.Log("AFTER_THUNDER_PREFLIGHT facility=" + (facilityReason.Length == 0 ? "OK " + facilityReport : facilityReason) +
                  " | test=" + (testReason.Length == 0 ? "OK " + testReport : testReason));
        if (facilityReason.Length > 0 || testReason.Length > 0)
            throw new InvalidOperationException("Preflight failed: facility=" + facilityReason + " test=" + testReason);
    }

    /// <summary>
    /// Step 03 acceptance: reopens both saved scenes, checks preflight, the version switch, the
    /// single-middle / zero-preparation test configuration, the old entrance and every missing
    /// anchor case. Nothing is saved here.
    /// </summary>
    public static void VerifyAfterThunderStep03()
    {
        LoadAfterThunderDefinition();

        var facility = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        string facilityReason = ValidateAfterThunderScene(facility, out string facilityReport);
        if (facilityReason.Length > 0) throw new InvalidOperationException("Facility preflight failed: " + facilityReason);
        var facilityBindings = FindAfterThunderBindings(facility, out _);
        var facilityVersion = facilityBindings.selectedVersion;
        VerifyAfterThunderOldEntrance(facility);
        VerifyAfterThunderSwitch(facilityBindings, facilityVersion, "facility");
        try
        {
            facilityBindings.selectedVersion = facilityVersion == AfterThunderBindings.VersionChoice.AfterThunder
                ? AfterThunderBindings.VersionChoice.Legacy : AfterThunderBindings.VersionChoice.AfterThunder;
            VerifyAfterThunderSwitch(facilityBindings, facilityBindings.selectedVersion, "facility alternate");
        }
        finally { facilityBindings.selectedVersion = facilityVersion; }
        VerifyAfterThunderPreflightFailures(facility, facilityBindings, "facility");

        var test = EditorSceneManager.OpenScene(AfterThunderTestScenePath, OpenSceneMode.Single);
        string testReason = ValidateAfterThunderScene(test, out string testReport);
        if (testReason.Length > 0) throw new InvalidOperationException("Test preflight failed: " + testReason);
        var testBindings = FindAfterThunderBindings(test, out _);
        if (testBindings.selectedVersion != AfterThunderBindings.VersionChoice.AfterThunder)
            throw new InvalidOperationException("Test scene must select AfterThunder.");
        ValidateAfterThunderTestSceneConfig(testBindings);
        VerifyAfterThunderSwitch(testBindings, AfterThunderBindings.VersionChoice.AfterThunder, "test");
        VerifyAfterThunderPreflightFailures(test, testBindings, "test");

        Debug.Log("AFTER_THUNDER_STEP03_PASS facility=[" + facilityReport + "] test=[" + testReport + "]");
    }

    /// <summary>
    /// Creates or refreshes the scene-level switch, director and derived anchors. Only the
    /// "After Thunder Director" root and its anchor children are written. Optional M1-M6 scenery
    /// references already stored on the binding are preserved. The definition is loaded after the
    /// target scene is open, because opening a scene unloads previously loaded assets.
    /// </summary>
    public static AfterThunderBindings BindAfterThunder(Scene scene, AfterThunderBindings.VersionChoice choice)
    {
        if (!scene.IsValid() || !scene.isLoaded) throw new InvalidOperationException("Scene must be loaded before binding.");
        var definition = LoadAfterThunderDefinition();
        var props = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MapForgeObjectProperties>(true)).ToArray();
        Transform Source(string id, string label)
        {
            var matches = props.Where(p => p && p.objectId == id).ToArray();
            if (matches.Length != 1)
                throw new MissingReferenceException($"Required anchor {label} ({id}) matched {matches.Length} objects.");
            return matches[0].transform;
        }

        var gateSource = Source(AfterThunderGateId, "gate");
        var middleEntrance = Source(AfterThunderMiddleEntranceId, "middle entrance");
        var routeStart = Source(AfterThunderMiddleRouteStartId, "middle route start");
        var routeNext = Source(AfterThunderMiddleRouteNextId, "middle route next");
        var wallFarSource = Source(AfterThunderWallFarId, "far wall");
        var wallNearSource = Source(AfterThunderWallNearId, "near wall");
        if (!middleEntrance.GetComponent<EnemySpawnPoint>())
            throw new MissingReferenceException(AfterThunderMiddleEntranceId + " has no EnemySpawnPoint.");
        var wallFarMesh = AfterThunderWallMesh(wallFarSource, AfterThunderWallFarId);
        var wallNearMesh = AfterThunderWallMesh(wallNearSource, AfterThunderWallNearId);

        var gatePoint = AfterThunderGatePoint(gateSource, out float groundY);
        var gateRotation = AfterThunderGateRotation(gateSource);
        var (middlePoint, middleTangent) = AfterThunderMiddlePoint(routeStart, routeNext);
        var (wallFarPoint, wallFarOutward) = AfterThunderWallHit(wallFarMesh, AfterThunderWallFarHitRatio);
        var (wallNearPoint, wallNearOutward) = AfterThunderWallHit(wallNearMesh, AfterThunderWallNearHitRatio);

        Transform eye = null;
        foreach (var camera in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Camera>(true)))
        {
            if (camera.CompareTag("MainCamera")) { eye = camera.transform; break; }
            if (!eye) eye = camera.transform;
        }

        var directorGo = scene.GetRootGameObjects().FirstOrDefault(r => r.name == AfterThunderDirectorName);
        if (!directorGo)
        {
            directorGo = new GameObject(AfterThunderDirectorName);
            SceneManager.MoveGameObjectToScene(directorGo, scene);
        }
        directorGo.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        directorGo.transform.localScale = Vector3.one;

        Transform Anchor(string name, Vector3 position, Quaternion rotation)
        {
            var existing = directorGo.transform.Find(name);
            var anchor = existing ? existing : new GameObject(name).transform;
            if (!existing) anchor.SetParent(directorGo.transform, false);
            anchor.SetPositionAndRotation(position, rotation);
            anchor.localScale = Vector3.one;
            return anchor;
        }

        var gateAnchor = Anchor(AfterThunderGateAnchorName, gatePoint, gateRotation);
        var middleAnchor = Anchor(AfterThunderMiddleAnchorName, middlePoint, Quaternion.LookRotation(middleTangent, Vector3.up));
        var wallFarHit = Anchor(AfterThunderWallFarHitName, wallFarPoint, Quaternion.LookRotation(wallFarOutward, Vector3.up));
        var wallNearHit = Anchor(AfterThunderWallNearHitName, wallNearPoint, Quaternion.LookRotation(wallNearOutward, Vector3.up));

        var director = directorGo.GetComponent<PlayableDirector>();
        if (!director) director = directorGo.AddComponent<PlayableDirector>();
        director.playOnAwake = false;
        director.playableAsset = definition.timeline;
        director.extrapolationMode = DirectorWrapMode.None;
        director.timeUpdateMode = DirectorUpdateMode.GameTime;

        var bindings = directorGo.GetComponent<AfterThunderBindings>();
        if (!bindings) bindings = directorGo.AddComponent<AfterThunderBindings>();
        bindings.selectedVersion = choice;
        bindings.definition = definition;
        bindings.director = director;
        bindings.gateAnchor = gateAnchor;
        bindings.middleSpawnAnchor = middleAnchor;
        bindings.wallFarAnchor = wallFarMesh.transform;
        bindings.wallNearAnchor = wallNearMesh.transform;
        bindings.wallFarHit = wallFarHit;
        bindings.wallNearHit = wallNearHit;
        bindings.playerEye = eye;
        bindings.gateSource = gateSource;
        bindings.middleEntrance = middleEntrance;
        bindings.middleRouteStart = routeStart;
        bindings.middleRouteNext = routeNext;
        bindings.wallFarSource = wallFarSource;
        bindings.wallNearSource = wallNearSource;
        EditorUtility.SetDirty(bindings);
        EditorUtility.SetDirty(director);

        Debug.Log(FormattableString.Invariant(
            $"AFTER_THUNDER_BIND_WRITTEN version={choice} gate=({gatePoint.x:F3},{gatePoint.y:F3},{gatePoint.z:F3}) groundY={groundY:F3} middle=({middlePoint.x:F3},{middlePoint.y:F3},{middlePoint.z:F3}) tangent=({middleTangent.x:F3},{middleTangent.y:F3},{middleTangent.z:F3}) wallFarHit=({wallFarPoint.x:F3},{wallFarPoint.y:F3},{wallFarPoint.z:F3}) wallNearHit=({wallNearPoint.x:F3},{wallNearPoint.y:F3},{wallNearPoint.z:F3}) eye={(eye ? eye.name : "missing")}"));
        return bindings;
    }

    /// <summary>Preflight for one saved scene. Empty result means the switch, director and anchors are consistent.</summary>
    public static string ValidateAfterThunderScene(Scene scene, out string report)
    {
        report = string.Empty;
        var bindings = FindAfterThunderBindings(scene, out string error);
        if (!bindings) return error;
        var reason = bindings.Validate();
        if (reason.Length > 0) return reason;

        if (bindings.director.name != AfterThunderDirectorName) return "director is not on " + AfterThunderDirectorName;
        if (bindings.director.transform.parent != null) return "director must be a scene root";
        if (AssetDatabase.GetAssetPath(bindings.definition) != AfterThunderDefinitionPath)
            return "definition is not " + AfterThunderDefinitionPath;
        if (AfterThunderObjectId(bindings.gateSource) != AfterThunderGateId) return "gateSource is not " + AfterThunderGateId;
        if (AfterThunderObjectId(bindings.middleEntrance) != AfterThunderMiddleEntranceId)
            return "middleEntrance is not " + AfterThunderMiddleEntranceId;
        if (!bindings.middleEntrance.GetComponent<EnemySpawnPoint>()) return "middleEntrance has no EnemySpawnPoint";
        if (AfterThunderObjectId(bindings.middleRouteStart) != AfterThunderMiddleRouteStartId)
            return "middleRouteStart is not " + AfterThunderMiddleRouteStartId;
        if (AfterThunderObjectId(bindings.middleRouteNext) != AfterThunderMiddleRouteNextId)
            return "middleRouteNext is not " + AfterThunderMiddleRouteNextId;
        if (AfterThunderObjectId(bindings.wallFarSource) != AfterThunderWallFarId) return "wallFarSource is not " + AfterThunderWallFarId;
        if (AfterThunderObjectId(bindings.wallNearSource) != AfterThunderWallNearId) return "wallNearSource is not " + AfterThunderWallNearId;
        var scenery = AfterThunderSetAuthoring.FindScenery(scene);
        bool BoundWall(Transform surface, Transform hit, string id, AfterThunderScenery.Slot slot) =>
            AfterThunderObjectId(surface) == id || (scenery && scenery.items.Any(item =>
                item.slot == slot && item.objectId == id && item.target == surface && item.hit == hit));
        if (!BoundWall(bindings.wallFarAnchor, bindings.wallFarHit, AfterThunderWallFarId, AfterThunderScenery.Slot.WallFarSurface))
            return "wallFarAnchor is not bound to " + AfterThunderWallFarId;
        if (!BoundWall(bindings.wallNearAnchor, bindings.wallNearHit, AfterThunderWallNearId, AfterThunderScenery.Slot.WallNearSurface))
            return "wallNearAnchor is not bound to " + AfterThunderWallNearId;
        var wallFarMesh = bindings.wallFarAnchor.GetComponent<MeshRenderer>();
        var wallNearMesh = bindings.wallNearAnchor.GetComponent<MeshRenderer>();
        if (!wallFarMesh || !wallNearMesh) return "wall anchors must carry the visible MeshRenderer";

        // Derived anchors must still match the current scene sources (1 cm / 0.1 degree).
        var gatePoint = AfterThunderGatePoint(bindings.gateSource, out float groundY);
        var gateRotation = AfterThunderGateRotation(bindings.gateSource);
        float gateDelta = Vector3.Distance(bindings.gateAnchor.position, gatePoint);
        if (gateDelta > AfterThunderPositionTolerance)
            return FormattableString.Invariant($"gateAnchor is not at {AfterThunderGateId} XZ / threshold ground (delta={gateDelta:F4})");
        if (Quaternion.Angle(bindings.gateAnchor.rotation, gateRotation) > AfterThunderAngleTolerance)
            return "gateAnchor yaw does not follow " + AfterThunderGateId;

        var (middlePoint, middleTangent) = AfterThunderMiddlePoint(bindings.middleRouteStart, bindings.middleRouteNext);
        float middleDelta = Vector3.Distance(bindings.middleSpawnAnchor.position, middlePoint);
        if (middleDelta > AfterThunderPositionTolerance)
            return FormattableString.Invariant($"middleSpawnAnchor is not on {AfterThunderMiddleRouteStartId} (delta={middleDelta:F4})");
        if (Vector3.Angle(bindings.middleSpawnAnchor.forward, middleTangent) > AfterThunderAngleTolerance)
            return "middleSpawnAnchor forward does not follow the middle route tangent";

        var (farPoint, farOutward) = AfterThunderWallHit(wallFarMesh, AfterThunderWallFarHitRatio);
        float farDelta = Vector3.Distance(bindings.wallFarHit.position, farPoint);
        if (farDelta > AfterThunderPositionTolerance || !AfterThunderBindings.HitTouchesSurface(bindings.wallFarAnchor, bindings.wallFarHit))
            return FormattableString.Invariant($"wallFarHit is not on the front face of {AfterThunderWallFarId} (delta={farDelta:F4})");
        if (Vector3.Angle(bindings.wallFarHit.forward, farOutward) > AfterThunderAngleTolerance)
            return "wallFarHit forward is not the outward normal";
        var (nearPoint, nearOutward) = AfterThunderWallHit(wallNearMesh, AfterThunderWallNearHitRatio);
        float nearDelta = Vector3.Distance(bindings.wallNearHit.position, nearPoint);
        if (nearDelta > AfterThunderPositionTolerance || !AfterThunderBindings.HitTouchesSurface(bindings.wallNearAnchor, bindings.wallNearHit))
            return FormattableString.Invariant($"wallNearHit is not on the front face of {AfterThunderWallNearId} (delta={nearDelta:F4})");
        if (Vector3.Angle(bindings.wallNearHit.forward, nearOutward) > AfterThunderAngleTolerance)
            return "wallNearHit forward is not the outward normal";

        report = FormattableString.Invariant(
            $"version={bindings.selectedVersion} gate=({bindings.gateAnchor.position.x:F3},{bindings.gateAnchor.position.y:F3},{bindings.gateAnchor.position.z:F3}) gateRefDelta={Vector3.Distance(bindings.gateAnchor.position, AfterThunderGateReference):F4} groundY={groundY:F3} middle=({bindings.middleSpawnAnchor.position.x:F3},{bindings.middleSpawnAnchor.position.y:F3},{bindings.middleSpawnAnchor.position.z:F3}) middleRefDelta={Vector3.Distance(bindings.middleSpawnAnchor.position, AfterThunderMiddleReference):F4} wallFarHit=({bindings.wallFarHit.position.x:F3},{bindings.wallFarHit.position.y:F3},{bindings.wallFarHit.position.z:F3}) farRefDelta={Vector3.Distance(bindings.wallFarHit.position, AfterThunderWallFarHitReference):F4} wallNearHit=({bindings.wallNearHit.position.x:F3},{bindings.wallNearHit.position.y:F3},{bindings.wallNearHit.position.z:F3}) nearRefDelta={Vector3.Distance(bindings.wallNearHit.position, AfterThunderWallNearHitReference):F4}");
        return string.Empty;
    }

    static AfterThunderDefinition LoadAfterThunderDefinition()
    {
        var definition = AssetDatabase.LoadAssetAtPath<AfterThunderDefinition>(AfterThunderDefinitionPath);
        if (!definition && File.Exists(AfterThunderDefinitionPath))
        {
            // Recover from a stale import cache: force one reimport of the persistent definition asset.
            Debug.Log("AFTER_THUNDER_DEFINITION_REIMPORT " + AfterThunderDefinitionPath);
            AssetDatabase.ImportAsset(AfterThunderDefinitionPath, ImportAssetOptions.ForceUpdate);
            definition = AssetDatabase.LoadAssetAtPath<AfterThunderDefinition>(AfterThunderDefinitionPath);
        }
        if (!definition)
            throw new MissingReferenceException("After Thunder definition missing: " + AfterThunderDefinitionPath +
                " (file=" + File.Exists(AfterThunderDefinitionPath) + " type=" + AssetDatabase.GetMainAssetTypeAtPath(AfterThunderDefinitionPath) + ")");
        if (!definition.Validate(out string reason)) throw new InvalidOperationException("After Thunder definition invalid: " + reason);
        return definition;
    }

    static AfterThunderBindings FindAfterThunderBindings(Scene scene, out string error)
    {
        error = string.Empty;
        var found = scene.GetRootGameObjects()
            .SelectMany(r => r.GetComponentsInChildren<AfterThunderBindings>(true))
            .Where(b => b).ToArray();
        if (found.Length == 0) { error = "AfterThunderBindings missing"; return null; }
        if (found.Length > 1) { error = "multiple AfterThunderBindings in scene (" + found.Length + ")"; return null; }
        return found[0];
    }

    static string AfterThunderObjectId(Transform item) =>
        item ? item.GetComponentInParent<MapForgeObjectProperties>()?.objectId ?? string.Empty : string.Empty;

    internal static Pose ResolveAfterThunderSceneryFrame(Scene scene, AfterThunderBindings bindings,
        Transform source, string kind)
    {
        void Check(bool valid, string id)
        {
            if (!valid) throw new InvalidOperationException("布景锚点缺失或无效 " + id);
        }

        bool IsSource(Transform item, string id) => item && item.gameObject.scene == scene && AfterThunderObjectId(item) == id;
        switch (kind)
        {
            case "Gate":
                var head = bindings.gateSource;
                Check(bindings.gateAnchor && IsSource(head, AfterThunderGateId), AfterThunderGateId);
                Physics.SyncTransforms();
                var mesh = head.GetComponentInChildren<MeshRenderer>(true);
                var start = head.position;
                start.y = (mesh ? mesh.bounds.min.y : start.y) - .2f;
                var hits = new RaycastHit[128];
                int count = scene.GetPhysicsScene().Raycast(start, Vector3.down, hits, 60f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                var ground = hits.Take(count).Where(hit => hit.collider.gameObject.scene == scene)
                    .OrderBy(hit => hit.distance).FirstOrDefault();
                Check(ground.collider && count < hits.Length, "中门门槛地面");
                return new Pose(new Vector3(start.x, ground.point.y, start.z), AfterThunderGateRotation(head));
            case "Middle":
            case "Lane":
                Check(bindings.middleSpawnAnchor && IsSource(bindings.middleRouteStart, AfterThunderMiddleRouteStartId) &&
                    IsSource(bindings.middleRouteNext, AfterThunderMiddleRouteNextId) &&
                    IsSource(bindings.middleEntrance, AfterThunderMiddleEntranceId), AfterThunderMiddleRouteStartId);
                var route = bindings.middleEntrance.GetComponent<AuthoredMonsterRoute>();
                Check(route && route.Routes.Count > 0 && route.Routes.All(branch => branch.points.Length >= 2 &&
                    branch.points[0] == bindings.middleRouteStart && branch.points[1] == bindings.middleRouteNext), "实际中路");
                Pose AtMileage(Transform[] points)
                {
                    float distance = kind == "Lane" ? AfterThunderPlayback.StopMileage + 12.20f : 0;
                    for (int i = 1; i < points.Length; i++)
                    {
                        Check(points[i - 1] && points[i], "中路缺少路线点");
                        var startPoint = points[i - 1].position;
                        var delta = points[i].position - startPoint;
                        float length = delta.magnitude;
                        if (length < .0001f) continue;
                        if (distance < length || (distance <= length && i == points.Length - 1))
                            return new Pose(startPoint + delta * (distance / length), Quaternion.LookRotation(delta, Vector3.up));
                        distance -= length;
                    }
                    throw new InvalidOperationException("实际中路长度不足以定位近景。");
                }
                var frames = route.Routes.Select(branch => AtMileage(branch.points)).ToArray();
                Check(frames.All(frame => Vector3.Distance(frame.position, frames[0].position) <= .01f &&
                    Quaternion.Angle(frame.rotation, frames[0].rotation) <= .1f), "中路分支在布景基准前已分离");
                return frames[0];
            case "WallFar":
            case "WallNear":
                bool far = kind == "WallFar";
                string id = far ? AfterThunderWallFarId : AfterThunderWallNearId;
                var wall = far ? bindings.wallFarSource : bindings.wallNearSource;
                Check(IsSource(wall, id) && (far ? bindings.wallFarHit : bindings.wallNearHit), id);
                var (point, outward) = AfterThunderWallHit(AfterThunderWallMesh(wall, id),
                    far ? AfterThunderWallFarHitRatio : AfterThunderWallNearHitRatio);
                return new Pose(point, Quaternion.LookRotation(outward, Vector3.up));
            case "Object":
                return new Pose(source.position, source.rotation);
            default: throw new InvalidOperationException("未知布景基准 " + kind);
        }
    }

    static MeshRenderer AfterThunderWallMesh(Transform marker, string id)
    {
        var renderer = marker.GetComponentInChildren<MeshRenderer>(true);
        if (!renderer || !renderer.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh)
            throw new MissingReferenceException(id + " has no visible mesh for the facade hit.");
        return renderer;
    }

    static Vector3 AfterThunderGatePoint(Transform doorHead, out float groundY)
    {
        Physics.SyncTransforms();
        groundY = AfterThunderGateReference.y;
        var renderer = doorHead.GetComponentInChildren<MeshRenderer>(true);
        float startY = renderer ? renderer.bounds.min.y - .2f : doorHead.position.y - .2f;
        if (Physics.Raycast(new Vector3(doorHead.position.x, startY, doorHead.position.z), Vector3.down,
                out RaycastHit hit, 60f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            groundY = hit.point.y;
        return new Vector3(doorHead.position.x, groundY, doorHead.position.z);
    }

    static Quaternion AfterThunderGateRotation(Transform doorHead)
    {
        var forward = Quaternion.Euler(0f, doorHead.eulerAngles.y, 0f) * Vector3.forward;
        if (forward.sqrMagnitude < .5f) forward = Vector3.forward;
        return Quaternion.LookRotation(forward.normalized, Vector3.up);
    }

    static (Vector3 point, Vector3 tangent) AfterThunderMiddlePoint(Transform start, Transform next)
    {
        var tangent = Vector3.ProjectOnPlane(next.position - start.position, Vector3.up);
        if (tangent.sqrMagnitude < .0001f)
            throw new InvalidOperationException("Middle route start and next point are degenerate.");
        tangent.Normalize();
        return (start.position, tangent);
    }

    static (Vector3 point, Vector3 outward) AfterThunderWallHit(MeshRenderer wall, float ratio)
    {
        var forward = wall.transform.forward;
        if (Mathf.Abs(forward.x) > .001f || Mathf.Abs(forward.z) < .999f)
            throw new InvalidOperationException("Facade wall " + wall.name + " is not axis-aligned with its outward normal on -Z.");
        var bounds = wall.bounds;
        var outward = -forward;
        var point = new Vector3(bounds.center.x, Mathf.Lerp(bounds.min.y, bounds.max.y, ratio),
            bounds.center.z + outward.z * bounds.extents.z);
        return (point, outward);
    }

    static void ValidateAfterThunderTestSceneConfig(AfterThunderBindings bindings)
    {
        var middle = bindings.middleEntrance.GetComponent<EnemySpawnPoint>();
        var spawns = UnityEngine.Object.FindObjectsByType<EnemySpawnPoint>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var active = spawns.Where(s => s.isActiveAndEnabled && s.SpawningEnabled).ToArray();
        if (active.Length != 1 || active[0] != middle)
            throw new InvalidOperationException("Test scene must keep only the middle entrance active; active=" + active.Length);
        var waveManager = UnityEngine.Object.FindAnyObjectByType<WaveManager>();
        if (!waveManager) throw new MissingReferenceException("WaveManager missing in test scene.");
        var data = new SerializedObject(waveManager);
        float preparation = data.FindProperty("bossPreparationSeconds").floatValue;
        if (Math.Abs(preparation) > .0001f)
            throw new InvalidOperationException("Test scene must keep zero boss preparation; got " + preparation);
        if (data.FindProperty("totalWaves").intValue != 1)
            throw new InvalidOperationException("Test scene must keep one wave.");
        var groups = data.FindProperty("bossGroups");
        if (groups.arraySize != 1)
            throw new InvalidOperationException("Test scene must keep one boss group; got " + groups.arraySize);
        var group = groups.GetArrayElementAtIndex(0);
        if (group.FindPropertyRelative("entrance").objectReferenceValue != middle)
            throw new InvalidOperationException("Test scene boss group is not bound to the middle entrance.");
        if (group.FindPropertyRelative("bossCount").intValue != 1)
            throw new InvalidOperationException("Test scene must spawn one boss.");
        if (group.FindPropertyRelative("escortCount").intValue != 0)
            throw new InvalidOperationException("Test scene must keep zero escorts.");
        var prefab = group.FindPropertyRelative("bossPrefab").objectReferenceValue as GameObject;
        var expected = AssetDatabase.LoadAssetAtPath<GameObject>(TF04FoundryBossAuthoring.PrefabPath);
        if (!prefab || prefab != expected)
            throw new InvalidOperationException("Test scene boss group does not use the TF-04 prefab.");
        var settings = new SerializedObject(middle).FindProperty("waveSpawnSettings");
        for (int i = 0; i < settings.arraySize; i++)
            if (settings.GetArrayElementAtIndex(i).FindPropertyRelative("enabled").boolValue)
                throw new InvalidOperationException("Test scene middle entrance still enables regular wave " + (i + 1) + ".");
    }

    static void VerifyAfterThunderOldEntrance(Scene scene)
    {
        var waveManager = UnityEngine.Object.FindAnyObjectByType<WaveManager>();
        if (!waveManager) throw new MissingReferenceException("Formal scene WaveManager missing.");
        var data = new SerializedObject(waveManager);
        if (data.FindProperty("totalWaves").intValue != FacilityWaveCount)
            throw new InvalidOperationException($"Formal scene must have {FacilityWaveCount} waves.");
        if (Mathf.Abs(data.FindProperty("bossPreparationSeconds").floatValue - 20f) > .0001f)
            throw new InvalidOperationException("Formal scene must keep its 20 second boss preparation.");
        var groups = data.FindProperty("bossGroups");
        if (groups.arraySize < 1) throw new InvalidOperationException("Formal scene has no boss group.");
        var expected = AssetDatabase.LoadAssetAtPath<GameObject>(TF04FoundryBossAuthoring.PrefabPath);
        if (!expected) throw new MissingReferenceException("TF-04 prefab missing: " + TF04FoundryBossAuthoring.PrefabPath);
        var cinematic = expected.GetComponent<TF04BossEntranceCinematic>();
        if (!cinematic || !cinematic.enabled)
            throw new InvalidOperationException("Legacy TF-04 entrance component is missing or disabled on the boss prefab.");
        for (int i = 0; i < groups.arraySize; i++)
            if (groups.GetArrayElementAtIndex(i).FindPropertyRelative("bossPrefab").objectReferenceValue != expected)
                throw new InvalidOperationException("Formal scene boss group " + i + " no longer uses the TF-04 prefab.");
        Debug.Log($"AFTER_THUNDER_OLD_ENTRANCE_OK waves={FacilityWaveCount} preparation=20 bossGroups={groups.arraySize} cinematic={cinematic.name}");
    }

    static void VerifyAfterThunderSwitch(AfterThunderBindings bindings, AfterThunderBindings.VersionChoice expected, string label)
    {
        var middle = bindings.middleEntrance.GetComponent<EnemySpawnPoint>();
        var version = AfterThunderBindings.ResolveVersion(middle, out var resolved);
        if (version != expected || resolved != bindings)
            throw new InvalidOperationException($"{label}: middle entrance resolved {version} (binding={(resolved ? resolved.name : "null")}) instead of {expected}.");
        if (bindings.EffectiveVersion != expected)
            throw new InvalidOperationException($"{label}: effective version {bindings.EffectiveVersion} instead of {expected}.");
        var other = UnityEngine.Object.FindObjectsByType<EnemySpawnPoint>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(s => s != middle);
        if (!other) throw new InvalidOperationException(label + ": no second entrance to check the middle-only restriction.");
        var otherVersion = AfterThunderBindings.ResolveVersion(other, out var otherBinding);
        if (otherVersion != AfterThunderBindings.VersionChoice.Legacy || otherBinding != null)
            throw new InvalidOperationException($"{label}: another entrance ({other.name}) must stay on Legacy.");
        // Disabled configuration falls back to the old entrance.
        bool wasEnabled = bindings.enabled;
        bindings.enabled = false;
        try
        {
            var disabled = AfterThunderBindings.ResolveVersion(middle, out var disabledBinding);
            if (disabled != AfterThunderBindings.VersionChoice.Legacy || disabledBinding != null)
                throw new InvalidOperationException(label + ": disabled configuration must fall back to Legacy.");
        }
        finally { bindings.enabled = wasEnabled; }
        Debug.Log($"AFTER_THUNDER_SWITCH_OK {label} middle={version} other={otherVersion} disabled=Legacy");
    }

    static void VerifyAfterThunderPreflightFailures(Scene scene, AfterThunderBindings bindings, string label)
    {
        VerifyAfterThunderMissing(scene, label, "definition", "definition missing",
            () => bindings.definition, v => bindings.definition = v, null);
        VerifyAfterThunderMissing(scene, label, "director", "director missing",
            () => bindings.director, v => bindings.director = v, null);
        VerifyAfterThunderMissing(scene, label, "gateAnchor", "gateAnchor",
            () => bindings.gateAnchor, v => bindings.gateAnchor = v, null);
        VerifyAfterThunderMissing(scene, label, "middleSpawnAnchor", "middleSpawnAnchor",
            () => bindings.middleSpawnAnchor, v => bindings.middleSpawnAnchor = v, null);
        VerifyAfterThunderMissing(scene, label, "wallFarAnchor", "wallFarAnchor",
            () => bindings.wallFarAnchor, v => bindings.wallFarAnchor = v, null);
        VerifyAfterThunderMissing(scene, label, "wallNearAnchor", "wallNearAnchor",
            () => bindings.wallNearAnchor, v => bindings.wallNearAnchor = v, null);
        VerifyAfterThunderMissing(scene, label, "wallFarHit", "wallFarHit",
            () => bindings.wallFarHit, v => bindings.wallFarHit = v, null);
        VerifyAfterThunderMissing(scene, label, "wallNearHit", "wallNearHit",
            () => bindings.wallNearHit, v => bindings.wallNearHit = v, null);
        VerifyAfterThunderMissing(scene, label, "playerEye", "playerEye",
            () => bindings.playerEye, v => bindings.playerEye = v, null);
        VerifyAfterThunderMissing(scene, label, "gateSource", "gateSource",
            () => bindings.gateSource, v => bindings.gateSource = v, null);
        VerifyAfterThunderMissing(scene, label, "middleEntrance", "middleEntrance",
            () => bindings.middleEntrance, v => bindings.middleEntrance = v, null);
        VerifyAfterThunderMissing(scene, label, "middleRouteStart", "middleRouteStart",
            () => bindings.middleRouteStart, v => bindings.middleRouteStart = v, null);
        VerifyAfterThunderMissing(scene, label, "middleRouteNext", "middleRouteNext",
            () => bindings.middleRouteNext, v => bindings.middleRouteNext = v, null);
        VerifyAfterThunderMissing(scene, label, "wallFarSource", "wallFarSource",
            () => bindings.wallFarSource, v => bindings.wallFarSource = v, null);
        VerifyAfterThunderMissing(scene, label, "wallNearSource", "wallNearSource",
            () => bindings.wallNearSource, v => bindings.wallNearSource = v, null);

        var gateOriginal = bindings.gateAnchor.position;
        bindings.gateAnchor.position = gateOriginal + Vector3.right;
        string movedReason;
        try { movedReason = ValidateAfterThunderScene(scene, out _); }
        finally { bindings.gateAnchor.position = gateOriginal; }
        if (!movedReason.Contains("gateAnchor"))
            throw new InvalidOperationException($"{label}: moved gate anchor not reported; reason='{movedReason}'.");
        Debug.Log($"AFTER_THUNDER_PREFLIGHT_DETECTS {label} field=gateAnchorOffset reason={movedReason}");

        var hitOriginal = bindings.wallFarHit.position;
        bindings.wallFarHit.position = hitOriginal + Vector3.up;
        string hitReason;
        try { hitReason = ValidateAfterThunderScene(scene, out _); }
        finally { bindings.wallFarHit.position = hitOriginal; }
        if (!hitReason.Contains("wallFarHit"))
            throw new InvalidOperationException($"{label}: moved far wall hit not reported; reason='{hitReason}'.");
        Debug.Log($"AFTER_THUNDER_PREFLIGHT_DETECTS {label} field=wallFarHitOffset reason={hitReason}");
    }

    static void VerifyAfterThunderMissing<T>(Scene scene, string label, string field, string token,
        Func<T> get, Action<T> set, T missing) where T : class
    {
        var original = get();
        if (original == null) throw new InvalidOperationException($"{label}: {field} was already missing before the preflight check.");
        set(missing);
        string reason;
        try
        {
            reason = ValidateAfterThunderScene(scene, out _);
            if (reason.Length == 0) throw new InvalidOperationException($"{label}: preflight did not report {field} as missing.");
            if (!reason.Contains(token))
                throw new InvalidOperationException($"{label}: preflight reported '{reason}' for {field}, expected token '{token}'.");
        }
        finally { set(original); }
        Debug.Log($"AFTER_THUNDER_PREFLIGHT_DETECTS {label} field={field} reason={reason}");
    }
}
