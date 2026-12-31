using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Builds and validates the mechanical spider enemy prefab.</summary>
public static class MechanicalSpiderAuthoring
{
    private const string ModelFolder = "Assets/Models/MechanicalSpider";
    public const string ModelPath = ModelFolder + "/MechanicalSpider.fbx";
    public const string MaterialPath = "Assets/Models/MechanicalSpider/Materials/MechanicalSpider_Vent.mat";
    public const string PrefabPath = "Assets/Resources/MechanicalSpider.prefab";
    public const string ResourceName = "MechanicalSpider";
    public const string ArtilleryPrefabPath = "Assets/Resources/ArtillerySpider.prefab";
    private const string ArtilleryModelPath = "Assets/Models/ArtillerySpider/ArtillerySpider.fbx";
    public const float MaxLength = 7.5f;
    public const float MaxWidth = 5f;

    // TODO(确认): 电易伤暂沿用轻装追击兵的 30% 易伤幅度。
    private const float ElectricResistancePercent = -30f;

    [MenuItem("Tools/Tower Defense/Mechanical Spider/Build Prefab")]
    public static void BuildMenu() => Build();

    [MenuItem("Tools/Tower Defense/Mechanical Spider/Validate")]
    public static void ValidateMenu() => Validate();

    public static void BuildAndValidate()
    {
        Build();
        Validate();
    }

    public static void Build() => BuildSpider(false);

    [MenuItem("Tools/Tower Defense/Mechanical Spider/Build Artillery")]
    public static void BuildArtillery() => BuildSpider(true);

    public static void BuildAndIntegrateArtillery()
    {
        BuildArtillery();
        DoubleLayerFacilityAuthoring.UpdateFacilityWaves();
    }

    private static void BuildSpider(bool artillery)
    {
        AssetDatabase.Refresh();
        if (!artillery) BindModelMaterials();
        string modelPath = artillery ? ArtilleryModelPath : ModelPath;
        string prefabPath = artillery ? ArtilleryPrefabPath : PrefabPath;
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        if (model == null) throw new FileNotFoundException("Mechanical spider FBX not found", modelPath);

        GameObject root = new GameObject(artillery ? "ArtillerySpider" : ResourceName);
        try
        {
            GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(model);
            visual.name = "MechanicalSpider_Visual";
            visual.transform.SetParent(root.transform, false);
            // The nose of the authored FBX points along Unity's negative Z.
            visual.transform.Rotate(Vector3.up, 180f, Space.World);
            Bounds bounds = CalculateBounds(visual);
            if (bounds.size.z > MaxLength || bounds.size.x > MaxWidth)
                throw new InvalidOperationException($"Model exceeds dimensions: {bounds.size.x:F2} x {bounds.size.z:F2} m");

            BoxCollider bodyCollider = root.AddComponent<BoxCollider>();
            Bounds hull = artillery ? bounds : FindPart(visual.transform, "Spider_Body_Armor").GetComponent<Renderer>().bounds;
            bodyCollider.center = hull.center;
            bodyCollider.size = hull.size;

            EnemyHealth health = root.AddComponent<EnemyHealth>();
            health.SetResistancePercent(DamageType.Electric, ElectricResistancePercent);
            if (artillery)
            {
                ArtillerySpiderCombat artilleryCombat = root.AddComponent<ArtillerySpiderCombat>();
                ArtillerySpiderPresentation presentation = root.AddComponent<ArtillerySpiderPresentation>();
                SetFloat(artilleryCombat, "detectionRange", 20f);
                SetFloat(artilleryCombat, "terminalRange", 5f);
                SetFloat(artilleryCombat, "splashRadius", 0.75f);
                SetFloat(artilleryCombat, "damage", 2f);
                SetFloat(artilleryCombat, "attackCooldown", 2f);
                SerializedObject artilleryData = new SerializedObject(artilleryCombat);
                Transform turret = FindPart(visual.transform, "Cannon_57mm_Turret");
                artilleryData.FindProperty("cannon").objectReferenceValue = turret;
                artilleryData.FindProperty("presentation").objectReferenceValue = presentation;
                artilleryData.ApplyModifiedPropertiesWithoutUndo();
                SerializedObject presentationData = new SerializedObject(presentation);
                presentationData.FindProperty("turret").objectReferenceValue = turret;
                Transform barrel = FindPart(visual.transform, "Cannon_57mm_Barrel")
                    ?? FindPart(visual.transform, "Cannon_Fairing");
                presentationData.FindProperty("cannon").objectReferenceValue = barrel;
                Transform muzzle = FindPart(visual.transform, "Cannon_57mm_Muzzle");
                Transform casePort = FindPart(visual.transform, "Cannon_57mm_CasePort");
                if (muzzle == null || casePort == null)
                {
                    Renderer shell = barrel != null ? barrel.GetComponentInChildren<Renderer>(true) : null;
                    if (shell != null)
                    {
                        Bounds shellBounds = shell.bounds;
                        if (muzzle == null)
                            muzzle = CreateSocket(visual.transform, "Cannon_57mm_MuzzleSocket",
                                shellBounds.center + visual.transform.forward * shellBounds.extents.z, visual.transform.forward);
                        if (casePort == null)
                            casePort = CreateSocket(visual.transform, "Cannon_57mm_CasePortSocket",
                                shellBounds.center + visual.transform.right * shellBounds.extents.x, visual.transform.right);
                    }
                }
                presentationData.FindProperty("muzzle").objectReferenceValue = muzzle;
                presentationData.FindProperty("casePort").objectReferenceValue = casePort;
                presentationData.ApplyModifiedPropertiesWithoutUndo();
            }
            else
            {
                GroundEnemyCombat combat = root.AddComponent<GroundEnemyCombat>();
                SetFloat(combat, "playerDetectionDistance", 10f);
                SetFloat(combat, "playerDisengageDistance", 14f);
                SetFloat(combat, "trapDetectionDistance", 8f);
                SetFloat(combat, "attackRange", 2.4f);
                SetFloat(combat, "attackDamage", 24f);
                SetFloat(combat, "attackInterval", 1.4f);
                MechanicalSpiderEnemy spider = root.AddComponent<MechanicalSpiderEnemy>();
                ConfigureSpider(spider, visual);
            }
            Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath) ?? "Assets/Resources");
            if (PrefabUtility.SaveAsPrefabAsset(root, prefabPath, out bool saved) == null || !saved)
                throw new InvalidOperationException("Could not save mechanical spider prefab");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"MECHANICAL_SPIDER_BUILD_PASS prefab={prefabPath}");
    }

    public static void Validate()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null) throw new FileNotFoundException("Mechanical spider prefab not found", PrefabPath);

        Bounds bounds = CalculateBounds(prefab);
        EnemyHealth health = prefab.GetComponent<EnemyHealth>();
        if (health == null || health.GetResistancePercent(DamageType.Electric) != ElectricResistancePercent)
            throw new InvalidOperationException("Mechanical spider prefab has incorrect electric resistance.");

        GroundEnemyCombat combat = prefab.GetComponent<GroundEnemyCombat>();
        MechanicalSpiderEnemy spider = prefab.GetComponent<MechanicalSpiderEnemy>();
        EnemyWeakPoint[] weakPoints = prefab.GetComponentsInChildren<EnemyWeakPoint>(true);
        SerializedObject spiderData = spider != null ? new SerializedObject(spider) : null;
        bool weaponsWired = spiderData != null
            && spiderData.FindProperty("leftPincer").objectReferenceValue != null
            && spiderData.FindProperty("rightPincer").objectReferenceValue != null
            && spiderData.FindProperty("leftSaw").objectReferenceValue != null
            && spiderData.FindProperty("rightSaw").objectReferenceValue != null;
        bool dimensionsFit = bounds.size.z <= MaxLength && bounds.size.x <= MaxWidth;
        ValidateArmorAndStance(prefab);
        bool wiringValid = Resources.Load<GameObject>(ResourceName) != null
            && combat != null && spider != null
            && weakPoints.Length == 12
            && weakPoints.All(point => point.GetComponent<Collider>() != null
                && Mathf.Approximately(point.DamageMultiplier, 2.5f))
            && weaponsWired
            && spiderData.FindProperty("eyes").objectReferenceValue == FindPart(prefab.transform, "Radar_Optical_Array").GetComponent<Renderer>()
            && spiderData.FindProperty("dorsalPlate").objectReferenceValue is Transform hatch
            && hatch.name == "Dorsal_Armor_Plate"
            && prefab.GetComponentInChildren<MonsterPathFollower>(true) != null;

        Debug.Log($"MECHANICAL_SPIDER_VALIDATE dimensions={dimensionsFit} size={bounds.size.x:F2}x{bounds.size.z:F2}m weakPoints={weakPoints.Length} weapons={weaponsWired} wiring={wiringValid} electricDamageMultiplier={health.GetDamageMultiplier(DamageType.Electric):F2}");
        if (!dimensionsFit || !wiringValid)
            throw new InvalidOperationException("Mechanical spider validation failed. See the preceding dimensions and wiring report.");
    }

    private static void ConfigureSpider(MechanicalSpiderEnemy spider, GameObject visual)
    {
        Transform leftPincer = FindPart(visual.transform, "Mandible_-1_Arm1");
        Transform rightPincer = FindPart(visual.transform, "Mandible_+1_Arm1");
        Transform leftSaw = FindPart(visual.transform, "Chainsaw_-1_Blade");
        Transform rightSaw = FindPart(visual.transform, "Chainsaw_+1_Blade");
        Renderer[] vents = visual.GetComponentsInChildren<Renderer>(true)
            .Where(renderer => renderer.name.IndexOf("Vent", StringComparison.OrdinalIgnoreCase) >= 0)
            .ToArray();
        SerializedObject data = new SerializedObject(spider);
        data.FindProperty("leftPincer").objectReferenceValue = leftPincer;
        data.FindProperty("rightPincer").objectReferenceValue = rightPincer;
        data.FindProperty("leftSaw").objectReferenceValue = leftSaw;
        data.FindProperty("rightSaw").objectReferenceValue = rightSaw;
        data.FindProperty("eyes").objectReferenceValue = FindPart(visual.transform, "Radar_Optical_Array").GetComponent<Renderer>();
        data.FindProperty("dorsalPlate").objectReferenceValue = FindPart(visual.transform, "Dorsal_Armor_Plate");
        data.FindProperty("heatVents").arraySize = vents.Length;
        for (int i = 0; i < vents.Length; i++)
            data.FindProperty("heatVents").GetArrayElementAtIndex(i).objectReferenceValue = vents[i];
        data.ApplyModifiedPropertiesWithoutUndo();

        foreach (var group in vents.GroupBy(GetVentGroupKey))
        {
            Renderer[] groupVents = group.ToArray();
            Bounds b = groupVents[0].bounds;
            for (int i = 1; i < groupVents.Length; i++) b.Encapsulate(groupVents[i].bounds);

            GameObject weakPoint = new GameObject(group.Key + "_WeakPoint");
            weakPoint.transform.SetParent(spider.transform, false);
            weakPoint.transform.position = b.center;
            BoxCollider collider = weakPoint.AddComponent<BoxCollider>();
            collider.size = new Vector3(Mathf.Max(0.22f, b.size.x * 1.35f),
                Mathf.Max(0.22f, b.size.y * 1.35f), Mathf.Max(0.22f, b.size.z * 1.6f));
            EnemyWeakPoint marker = weakPoint.AddComponent<EnemyWeakPoint>();
            SerializedObject markerData = new SerializedObject(marker);
            markerData.FindProperty("damageMultiplier").floatValue = 2.5f;
            markerData.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    private static string GetVentGroupKey(Renderer renderer)
    {
        string[] pieces = renderer.name.Split('_');
        if (pieces.Length >= 4 && pieces[0] == "Flank" && pieces[1] == "Vent")
            return string.Join("_", pieces.Take(4));
        if (pieces.Length >= 3 && pieces[0] == "Cooling" && pieces[1] == "Vent")
            return string.Join("_", pieces.Take(3));
        return renderer.name;
    }

    private static Material EnsureVentMaterial()
    {
        string folder = Path.GetDirectoryName(MaterialPath)?.Replace('\\', '/');
        if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
        Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, MaterialPath);
        }
        material.shader = shader;
        material.SetColor("_BaseColor", new Color(0.75f, 0.13f, 0.035f));
        material.SetColor("_Color", new Color(0.75f, 0.13f, 0.035f));
        material.SetFloat("_Metallic", 0.18f);
        material.SetFloat("_Smoothness", 0.35f);
        material.EnableKeyword("_EMISSION");
        material.SetColor("_EmissionColor", new Color(1f, 0.08f, 0.015f) * 2.5f);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static void BindModelMaterials()
    {
        Texture2D color = SurfaceTexture("BaseColor", TextureImporterType.Default, true);
        Texture2D normal = SurfaceTexture("Normal", TextureImporterType.NormalMap, false);
        Texture2D mask = SurfaceTexture("MetalSmooth", TextureImporterType.Default, false);
        Material armor = LitMaterial("Surface");
        armor.SetTexture("_BaseMap", color);
        armor.SetColor("_BaseColor", Color.white);
        armor.SetTexture("_BumpMap", normal);
        armor.SetFloat("_BumpScale", 0.63f);
        armor.EnableKeyword("_NORMALMAP");
        armor.SetTexture("_MetallicGlossMap", mask);
        armor.SetFloat("_Smoothness", 1f);
        armor.EnableKeyword("_METALLICSPECGLOSSMAP");
        EditorUtility.SetDirty(armor);

        Material optics = LitMaterial("Optics");
        optics.SetColor("_BaseColor", new Color(0.1f, 0.57f, 0.66f));
        optics.SetFloat("_Smoothness", 0.8f);
        optics.EnableKeyword("_EMISSION");
        optics.SetColor("_EmissionColor", new Color(0.035f, 0.74f, 0.95f) * 1.6f);
        EditorUtility.SetDirty(optics);

        var importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
        var existing = importer.GetExternalObjectMap();
        bool changed = false;
        foreach (var binding in new[] { ("MechanicalSpider_Surface", armor), ("MechanicalSpider_Optics", optics), ("Cooling_Heat", EnsureVentMaterial()) })
        {
            var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), binding.Item1);
            if (existing.TryGetValue(id, out var old) && old == binding.Item2) continue;
            importer.AddRemap(id, binding.Item2);
            changed = true;
        }
        if (changed) importer.SaveAndReimport();
    }

    private static Texture2D SurfaceTexture(string suffix, TextureImporterType type, bool srgb)
    {
        string path = $"{ModelFolder}/MechanicalSpider_{suffix}.png";
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) throw new FileNotFoundException("Missing spider surface texture", path);
        if (importer.textureType != type || importer.sRGBTexture != srgb || importer.alphaIsTransparency)
        {
            importer.textureType = type;
            importer.sRGBTexture = srgb;
            importer.alphaIsTransparency = false;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static Material LitMaterial(string name)
    {
        string path = $"{ModelFolder}/Materials/MechanicalSpider_{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static void ValidateArmorAndStance(GameObject prefab)
    {
        var parts = prefab.GetComponentsInChildren<MeshRenderer>(true).ToDictionary(part => part.name);
        var hull = parts["Spider_Body_Armor"];
        if (parts["Radar_Optical_Array"].bounds.center.z <= hull.bounds.center.z)
            throw new InvalidOperationException("Spider optics must face the travel direction.");
        var surface = hull.sharedMaterial;
        if (surface == null || surface.shader.name != "Universal Render Pipeline/Lit" ||
            new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap" }.Any(slot =>
                surface.GetTexture(slot) == null || surface.GetTexture(slot).width < 2048))
            throw new InvalidOperationException("The hull must use the three 2K armor maps.");

        float roof = hull.bounds.max.y;
        float lowestKnee = float.PositiveInfinity;
        foreach (string side in new[] { "L", "R" })
        for (int i = 1; i <= 4; i++)
        {
            string leg = $"Leg_{side}{i}";
            var hip = parts[leg + "_Armor"];
            var knee = parts[leg + "_Knee"];
            var foot = parts[leg + "_Foot"];
            float kneeX = Mathf.Abs(knee.transform.position.x);
            if (knee.transform.position.y <= roof || kneeX <= Mathf.Abs(hip.transform.position.x) ||
                kneeX >= Mathf.Abs(foot.transform.position.x) || Mathf.Abs(foot.bounds.min.y) > 0.015f ||
                hip.sharedMaterial != surface || knee.sharedMaterial != surface || foot.sharedMaterial != surface)
                throw new InvalidOperationException($"{leg} fails the armored A-stance or foot contact check.");
            lowestKnee = Mathf.Min(lowestKnee, knee.transform.position.y);
        }
        Debug.Log($"MECHANICAL_SPIDER_STANCE_PASS legs=8 roof={roof:F2}m lowestKneeAxle={lowestKnee:F2}m");
    }

    private static Transform FindPart(Transform root, string name)
    {
        return root.GetComponentsInChildren<Transform>(true)
            .FirstOrDefault(transform => transform.name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0);
    }

    private static Transform CreateSocket(Transform parent, string name, Vector3 position, Vector3 forward)
    {
        GameObject socket = new GameObject(name);
        socket.transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward, Vector3.up));
        socket.transform.SetParent(parent, true);
        return socket.transform;
    }

    private static Bounds CalculateBounds(GameObject root)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) throw new InvalidOperationException("Model has no renderers");
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        return bounds;
    }

    private static void SetFloat(UnityEngine.Object target, string propertyName, float value)
    {
        SerializedObject data = new SerializedObject(target);
        data.FindProperty(propertyName).floatValue = value;
        data.ApplyModifiedPropertiesWithoutUndo();
    }
}
