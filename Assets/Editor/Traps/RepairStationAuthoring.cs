using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

/// <summary>Repeatable URP import, gameplay prefab and catalogue definition generation.</summary>
public static class RepairStationAuthoring
{
    public const string ModelPath = "Assets/Models/RepairStation/RepairStation.fbx";
    public const string MaterialDir = "Assets/Models/RepairStation/Materials";
    public const string PrefabPath = "Assets/Resources/RepairStation.prefab";
    public const string DefinitionPath = "Assets/Resources/RepairStation.asset";
    public const string PreviewDir = @"C:\Users\ASUS\Desktop\陷阱素材文件夹\RepairStation\service-cell\unity";
    private const string Lit = "Universal Render Pipeline/Lit";
    private const string ModelDir = "Assets/Models/RepairStation/";
    private const string FinishName = "RS_ServiceFinish";
    private const string LensName = "RS_CyanEmission";

    private static Material MaterialAsset(string name, Shader shader)
    {
        if (!shader) throw new InvalidOperationException("Missing shader for " + name);
        string path = MaterialDir + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Texture2D SurfaceMap(string name, TextureImporterType type, bool color)
    {
        string path = ModelDir + name + ".png";
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        if (!importer) throw new InvalidOperationException("Missing surface map " + path);
        if (importer.textureType != type || importer.sRGBTexture != color)
        {
            importer.textureType = type;
            importer.sRGBTexture = color;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    [MenuItem("Tools/塔防/维修站/生成材质、Prefab 与陷阱定义")]
    public static void CreateAssetsBatch()
    {
        Shader shader = Shader.Find(Lit);
        if (shader == null) throw new InvalidOperationException("URP/Lit shader missing.");
        EnsureFolder(MaterialDir);
        EnsureFolder("Assets/Resources");
        var finish = MaterialAsset(FinishName, shader);
        finish.SetColor("_BaseColor", Color.white);
        finish.SetTexture("_BaseMap", SurfaceMap("ServiceColor", TextureImporterType.Default, true));
        finish.SetTexture("_BumpMap", SurfaceMap("ServiceNormal", TextureImporterType.NormalMap, false));
        finish.SetTexture("_MetallicGlossMap", SurfaceMap("ServiceMetalSmooth", TextureImporterType.Default, false));
        finish.SetFloat("_BumpScale", .55f);
        finish.SetFloat("_Metallic", 1f);
        finish.SetFloat("_Smoothness", 1f);
        finish.EnableKeyword("_NORMALMAP");
        finish.EnableKeyword("_METALLICSPECGLOSSMAP");
        var lens = MaterialAsset(LensName, shader);
        lens.SetColor("_BaseColor", new Color(.17f, .37f, .37f));
        lens.SetColor("_EmissionColor", new Color(.12f, .64f, .63f));
        lens.EnableKeyword("_EMISSION");
        var weld = MaterialAsset("RS_WeldArc", Shader.Find("AlphaStriker/Repair Weld"));
        AssetDatabase.SaveAssets();
        var importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
        if (importer == null) throw new InvalidOperationException("RepairStation FBX importer missing.");
        importer.importAnimation = false;
        importer.importCameras = false;
        importer.importLights = false;
        importer.addCollider = false;
        importer.globalScale = 1f;
        importer.useFileScale = true;
        importer.preserveHierarchy = true;
        importer.bakeAxisConversion = true;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
        foreach (var entry in importer.GetExternalObjectMap()) importer.RemoveRemap(entry.Key);
        foreach (string name in new[] { FinishName, LensName })
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name),
                AssetDatabase.LoadAssetAtPath<Material>(MaterialDir + "/" + name + ".mat"));
        importer.SaveAndReimport();

        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (model == null) throw new InvalidOperationException("Model import failed.");
        GameObject existingPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        GameObject root = new GameObject("RepairStation");
        try
        {
            GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
            PrefabUtility.UnpackPrefabInstance(visual, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            Bounds bounds = RendererBounds(root);
            visual.transform.localPosition -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            bounds = RendererBounds(root);
            if (Mathf.Abs(bounds.size.x - 1.916f) > .025f || Mathf.Abs(bounds.size.z - 1.916f) > .025f
                || Mathf.Abs(bounds.size.y - 1.256f) > .025f)
                throw new InvalidOperationException("Unexpected imported dimensions: " + bounds.size);
            var body = root.AddComponent<BoxCollider>();
            body.center = new Vector3(0f, .625f, 0f);
            body.size = new Vector3(1.90f, 1.25f, 1.90f);
            TrapInstance instance = root.AddComponent<TrapInstance>();
            if (existingPrefab != null && existingPrefab.TryGetComponent(out TrapInstance previousInstance))
                CopyManualFloat(previousInstance, instance, "maxHealth");
            var repair = root.AddComponent<RepairStationTrap>();
            if (existingPrefab != null && existingPrefab.TryGetComponent(out RepairStationTrap previousRepair))
                CopyManualRepairTuning(previousRepair, repair);
            var head = Pivot(visual.transform, root.transform, "Cooling_Head");
            var reel = Pivot(visual.transform, head, "Wire_Reel");
            var shoes = new Transform[4];
            for (int i = 0; i < shoes.Length; i++)
                shoes[i] = Pivot(visual.transform, root.transform, "Shoe_" + i);
            root.AddComponent<RepairStationDeployment>().Configure(shoes, head);
            repair.ConfigureArms(BindArms(visual.transform, root.transform), reel, weld, RepairContactSurfaceBaker.Build(root));
            if (PrefabUtility.SaveAsPrefabAsset(root, PrefabPath) == null)
                throw new InvalidOperationException("Could not save RepairStation prefab.");
        }
        finally { Object.DestroyImmediate(root); }

        TrapDefinition definition = AssetDatabase.LoadAssetAtPath<TrapDefinition>(DefinitionPath);
        bool isNew = definition == null;
        if (isNew)
        {
            definition = ScriptableObject.CreateInstance<TrapDefinition>();
            AssetDatabase.CreateAsset(definition, DefinitionPath);
        }
        var serialized = new SerializedObject(definition);
        serialized.FindProperty("trapId").stringValue = "repair-station";
        serialized.FindProperty("displayName").stringValue = "维修站";
        serialized.FindProperty("prefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        // Preserve later balance edits on repeat generation.
        if (isNew) serialized.FindProperty("cost").intValue = 40;
        serialized.FindProperty("footprintWidth").intValue = 2;
        serialized.FindProperty("footprintHeight").intValue = 2;
        serialized.FindProperty("worldFootprint").vector2Value = new Vector2(2f, 2f);
        serialized.FindProperty("localRotation").vector3Value = Vector3.zero;
        serialized.FindProperty("walkableFloorTrap").boolValue = false;
        serialized.FindProperty("mountType").enumValueIndex = (int)TrapMountType.Ground;
        serialized.FindProperty("installBoundsCenter").vector3Value = new Vector3(0f, .625f, 0f);
        serialized.FindProperty("installBoundsSize").vector3Value = new Vector3(1.9f, 1.25f, 1.9f);
        serialized.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
        ValidateBatch();
        Debug.Log("REPAIR_STATION_ASSETS_PASS");
    }

    private static void CopyManualRepairTuning(RepairStationTrap source, RepairStationTrap destination)
    {
        foreach (string property in new[] { "repairAmount", "cooldownSeconds", "deploySeconds", "holdSeconds", "retractSeconds" })
            CopyManualFloat(source, destination, property);
    }

    private static void CopyManualFloat(UnityEngine.Object source, UnityEngine.Object destination, string property)
    {
        if (source == null || destination == null) return;
        var sourceSettings = new SerializedObject(source);
        var destinationSettings = new SerializedObject(destination);
        SerializedProperty sourceValue = sourceSettings.FindProperty(property);
        SerializedProperty destinationValue = destinationSettings.FindProperty(property);
        if (sourceValue == null || destinationValue == null || sourceValue.propertyType != SerializedPropertyType.Float ||
            destinationValue.propertyType != SerializedPropertyType.Float)
            throw new InvalidOperationException("Unable to preserve authored float property '" + property + "'.");
        destinationValue.floatValue = sourceValue.floatValue;
        destinationSettings.ApplyModifiedPropertiesWithoutUndo();
    }

    // Give the rig metre-scale, upright pivots while retaining the imported meshes' FBX basis.
    private static Transform Pivot(Transform model, Transform parent, string name)
    {
        Transform part = model.Find(name);
        if (!part) throw new InvalidOperationException("Missing FBX part " + name);
        var pivot = new GameObject(name + " Pivot").transform;
        pivot.SetParent(parent, false);
        pivot.position = part.position;
        part.SetParent(pivot, true);
        return pivot;
    }

    private static RepairStationArm[] BindArms(Transform model, Transform root)
    {
        var rigs = new RepairStationArm[4];
        for (int i = 0; i < rigs.Length; i++)
        {
            var arm = new RepairStationArm();
            arm.yaw = Pivot(model, root, "Yaw_" + i);
            arm.shoulder = Pivot(model, arm.yaw, "Upper_" + i);
            arm.elbow = Pivot(model, arm.shoulder, "Fore_" + i);
            arm.wrist = Pivot(model, arm.elbow, "Torch_" + i);
            arm.outlet = Pivot(model, arm.wrist, "Outlet_" + i);
            Vector3 pos = root.InverseTransformPoint(arm.yaw.position);
            int side = Mathf.Abs(pos.z) > Mathf.Abs(pos.x) ? (pos.z > 0f ? 0 : 2) : (pos.x > 0f ? 1 : 3);
            if (rigs[side] != null) throw new InvalidOperationException("Duplicate repair arm side " + side);
            rigs[side] = arm;
        }
        return rigs;
    }

    public static Bounds RendererBounds(GameObject root)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) throw new InvalidOperationException("No mesh renderers.");
        Bounds bounds = renderers[0].bounds;
        foreach (Renderer renderer in renderers) bounds.Encapsulate(renderer.bounds);
        return bounds;
    }

    [MenuItem("Tools/塔防/维修站/校验资源")]
    public static void ValidateBatch()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        TrapDefinition definition = AssetDatabase.LoadAssetAtPath<TrapDefinition>(DefinitionPath);
        if (prefab == null || definition == null || definition.Prefab != prefab
            || !prefab.GetComponent<RepairStationTrap>().HasBoundArms || prefab.GetComponent<TrapInstance>() == null
            || definition.MountType != TrapMountType.Ground || definition.WorldFootprint != new Vector2(2f, 2f))
            throw new InvalidOperationException("RepairStation asset wiring invalid.");
        Material[] materials = prefab.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Distinct().ToArray();
        Material finish = materials.Single(m => m && m.name == FinishName);
        if (materials.Length != 2 || materials.Any(m => !m || m.shader.name != Lit)
            || !finish.GetTexture("_BaseMap") || !finish.GetTexture("_BumpMap") || !finish.GetTexture("_MetallicGlossMap"))
            throw new InvalidOperationException("Repair station surface materials or textures missing.");
        Directory.CreateDirectory(PreviewDir);
        long triangles = prefab.GetComponentsInChildren<MeshFilter>(true).Sum(filter =>
            Enumerable.Range(0, filter.sharedMesh.subMeshCount).Sum(i => (long)filter.sharedMesh.GetIndexCount(i) / 3));
        Bounds bounds = RendererBounds(prefab);
        if (bounds.size.x > definition.WorldFootprint.x || bounds.size.z > definition.WorldFootprint.y
            || Mathf.Abs(bounds.min.y) > .002f)
            throw new InvalidOperationException("Repair station extends beyond its mounting surface.");
        var report = new List<string> { "REPAIR_STATION_VALIDATION_PASS", $"Arms=4; maps=3; triangles={triangles}", "Bounds=" + bounds };
        File.WriteAllLines(Path.Combine(PreviewDir, "asset-validation.txt"), report);
        Debug.Log("REPAIR_STATION_VALIDATION_PASS: " + string.Join("; ", report.Take(3)));
    }

    [MenuItem("Tools/塔防/维修站/渲染预览")]
    public static void RenderPreviewBatch()
    {
        ValidateBatch();
        var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
        var root = new GameObject("Repair Station Preview");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
        RenderTexture rt = null;
        AmbientMode oldMode = RenderSettings.ambientMode;
        Color oldAmbient = RenderSettings.ambientLight;
        try
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.48f, .5f, .55f);
            var model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), root.transform);
            model.GetComponent<RepairStationTrap>().enabled = false;
            var cameraObject = new GameObject("Preview Camera");
            cameraObject.transform.SetParent(root.transform, false);
            var camera = cameraObject.AddComponent<Camera>();
            camera.scene = scene;
            camera.fieldOfView = 32f;
            camera.nearClipPlane = .05f;
            camera.farClipPlane = 60f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.23f, .26f, .32f);
            rt = new RenderTexture(1200, 1000, 24) { antiAliasing = 4 };
            camera.targetTexture = rt;
            MakeLight(root, new Vector3(45f, -30f, 0f), 1.25f);
            MakeLight(root, new Vector3(60f, 150f, 0f), .55f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.GetComponent<Collider>().enabled = false;
            floor.transform.SetParent(root.transform, false);
            floor.transform.position = new Vector3(0f, -.1f, 0f);
            floor.transform.localScale = new Vector3(12f, .2f, 12f);
            var floorMat = new Material(Shader.Find(Lit));
            floorMat.SetColor("_BaseColor", new Color(.38f, .4f, .44f));
            floor.GetComponent<Renderer>().sharedMaterial = floorMat;
            camera.transform.position = new Vector3(3.0f, 2.45f, 3.25f);
            camera.transform.LookAt(new Vector3(0f, .6f, 0f));
            camera.Render(); camera.Render();
            SaveFrame(camera, rt, "01_idle");
            var deployment = model.GetComponent<RepairStationDeployment>();
            deployment.Apply(0f);
            SaveFrame(camera, rt, "02_packed");
            deployment.Apply(.48f);
            SaveFrame(camera, rt, "02a_supports");
            // Real purchase/placement and runtime tick; this shot is also an integration acceptance probe.
            Object.DestroyImmediate(model);
            IntegrationPreview(root, camera, rt);
            Object.DestroyImmediate(floorMat);
            Debug.Log("REPAIR_STATION_PREVIEW_PASS: " + PreviewDir);
        }
        finally
        {
            RenderSettings.ambientMode = oldMode;
            RenderSettings.ambientLight = oldAmbient;
            if (rt != null) { rt.Release(); Object.DestroyImmediate(rt); }
            Object.DestroyImmediate(root);
            UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    public static void GenerateAndPreviewBatch()
    {
        CreateAssetsBatch();
        RenderPreviewBatch();
        TrapSelectionMenuAuthoring.RegenerateRepairStationIconBatch();
    }

    private static void IntegrationPreview(GameObject root, Camera camera, RenderTexture rt)
    {
        var gridObject = new GameObject("Repair Integration Grid");
        gridObject.transform.SetParent(root.transform, false);
        gridObject.transform.position = new Vector3(-3.5f, .01f, -3.5f);
        var grid = gridObject.AddComponent<TrapPlacementGrid>();
        grid.ConfigureLayout(10, 10, 1f, 0f, Enumerable.Repeat(true, 100).ToArray(), TrapPlacementGrid.SurfaceKind.Ground);
        var walletObject = new GameObject("Repair Preview Wallet");
        walletObject.transform.SetParent(root.transform, false);
        var wallet = walletObject.AddComponent<EconomyManager>();
        // Awake is not invoked by editor AddComponent for all non-ExecuteAlways behaviours.
        if (EconomyManager.Instance == null)
            typeof(EconomyManager).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(wallet, null);
        wallet.BeginRun(500);
        var definition = AssetDatabase.LoadAssetAtPath<TrapDefinition>(DefinitionPath);
        if (!TrapPurchaseService.TryPurchase(grid, new Vector2Int(3, 3), definition, out TrapInstance source, out string failure))
            throw new InvalidOperationException("Purchase failed: " + failure);
        // A disposable definition provides four compact, visually distinct repair targets.
        var targetDefinition = ScriptableObject.CreateInstance<TrapDefinition>();
        var so = new SerializedObject(targetDefinition);
        so.FindProperty("displayName").stringValue = "Repair target";
        so.ApplyModifiedPropertiesWithoutUndo();
        var positions = new[] { new Vector2Int(3, 5), new Vector2Int(5, 3), new Vector2Int(3, 2), new Vector2Int(2, 3) };
        var targets = new List<TrapInstance>();
        try
        {
            foreach (Vector2Int cell in positions)
            {
                if (!grid.TryPlaceTrap(cell, targetDefinition, out TrapInstance target, out failure))
                    throw new InvalidOperationException("Target placement failed: " + failure);
                EnsureHealthAwake(target);
                target.TakeDamage(60f);
                targets.Add(target);
            }
            EnsureHealthAwake(source);
            RepairStationTrap repair = source.GetComponent<RepairStationTrap>();
            repair.Tick(0f);
            if (targets.Any(t => !Mathf.Approximately(t.CurrentHealth, 65f)) || wallet.Balance != 460)
                throw new InvalidOperationException("Four-way repair or paid placement failed.");
            // At a mid-action time no extra healing may occur.
            repair.Tick(.5f);
            camera.transform.position = new Vector3(4.0f, 3.4f, 4.8f);
            camera.transform.LookAt(new Vector3(0f, .5f, 0f));
            SaveFrame(camera, rt, "03_adjacent_targets_repaired");
            repair.Tick(3.99f);
            if (targets.Any(t => !Mathf.Approximately(t.CurrentHealth, 65f))) throw new InvalidOperationException("Cooldown bypass.");
            repair.Tick(4f);
            if (targets.Any(t => !Mathf.Approximately(t.CurrentHealth, 90f))) throw new InvalidOperationException("4-second cooldown failed.");
            if (!TrapSaleService.TrySell(grid, source, out int refund, out failure) || refund != 20 || wallet.Balance != 480)
                throw new InvalidOperationException("Sale failed: " + failure);
            File.WriteAllText(Path.Combine(PreviewDir, "integration-validation.txt"),
                "REPAIR_STATION_INTEGRATION_PASS\nPurchase: 500 -> 460; four targets: 40 -> 65 immediately, unchanged at 3.99s, 90 at 4s; sale: +20 -> 480.\n");
        }
        finally { Object.DestroyImmediate(targetDefinition); }
    }

    private static void EnsureHealthAwake(TrapInstance trap)
    {
        var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        if (trap.IsDestroyed) typeof(TrapInstance).GetMethod("Awake", flags).Invoke(trap, null);
        typeof(TrapInstance).GetMethod("OnEnable", flags).Invoke(trap, null);
    }

    private static void MakeLight(GameObject root, Vector3 angles, float intensity)
    {
        var go = new GameObject("Preview Light");
        go.transform.SetParent(root.transform, false);
        go.transform.rotation = Quaternion.Euler(angles);
        var light = go.AddComponent<Light>(); light.type = LightType.Directional; light.intensity = intensity;
    }

    private static void SaveFrame(Camera camera, RenderTexture rt, string name)
    {
        camera.Render();
        RenderTexture previous = RenderTexture.active;
        var texture = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        try
        {
            RenderTexture.active = rt;
            texture.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); texture.Apply();
            File.WriteAllBytes(Path.Combine(PreviewDir, name + ".png"), texture.EncodeToPNG());
        }
        finally { RenderTexture.active = previous; Object.DestroyImmediate(texture); }
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
