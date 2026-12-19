using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

public static partial class DoubleLayerFacilityAuthoring
{
    private const string PeripheralSceneryName = "Facility Peripheral Scenery";
    private const string PeripheralAssetFolder = "Assets/Models/FacilityPeriphery";
    private const string PeripheralAssetPath = PeripheralAssetFolder + "/Scenery.asset";
    private static string PeripheralOutput => Path.Combine(OutputDirectory, "peripheral-scenery");

    [MenuItem("MapForge/Update Facility Peripheral Scenery")]
    public static void UpdateFacilityPeripheralScenery()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Stop Play Mode before updating the facility scenery.");
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var world = GameObject.Find(MapForgeWorldImporter.RootName);
        if (world == null) throw new InvalidOperationException("Facility scene has no MapForgeWorld root.");

        string backup = Path.Combine(PeripheralOutput, "backup", DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
        Directory.CreateDirectory(backup);
        foreach (string path in new[] { ScenePath, ScenePath + ".meta", PeripheralAssetPath, PeripheralAssetPath + ".meta" })
            if (File.Exists(path)) File.Copy(path, Path.Combine(backup, Path.GetFileName(path)));

        CreatePeripheralScenery(world.transform);
        RebindApprovedAfterThunder(scene);
        ValidatePeripheralScenery(world.transform);
        Validate(scene, MapForgeSceneOrganization.Parse(File.ReadAllText(SourcePath)).objects.Length);
        if (!EditorSceneManager.SaveScene(scene, ScenePath))
            throw new IOException("Could not save facility peripheral scenery.");
        AssetDatabase.SaveAssets();
        ValidateSavedScene();
    }

    private enum Finish
    {
        Soil, Gravel, Asphalt, AsphaltPatch, Concrete, ConcreteDark, White, Yellow,
        Steel, Galvanized, Cladding, Roof, Glass, Oxide, Blue, Green, Water, Rubber, Leaves, LeavesDark
    }

    private static readonly string[] PeripheralColors =
    {
        "FFFFFF", "797770", "46494A", "515451", "A4A39A", "777D77", "DAD5BE", "CCA350",
        "424B4A", "949D9B", "9DA9A1", "626C68", "354D55", "89594A", "577583", "666F52", "394D4A", "292B29",
        "626A45", "48563C"
    };

    private static void CreatePeripheralScenery(Transform parent)
    {
        if (!AssetDatabase.IsValidFolder(PeripheralAssetFolder))
            AssetDatabase.CreateFolder("Assets/Models", "FacilityPeriphery");
        var previous = parent.Find(PeripheralSceneryName);
        if (previous != null) Object.DestroyImmediate(previous.gameObject);

        var stored = AssetDatabase.LoadAllAssetsAtPath(PeripheralAssetPath).ToDictionary(asset => asset.name);
        if (stored.Count == 0)
        {
            var anchor = new Mesh { name = "Facility Peripheral Meshes" };
            AssetDatabase.CreateAsset(anchor, PeripheralAssetPath);
        }
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) throw new InvalidOperationException("URP/Lit is unavailable for facility scenery.");
        var palette = new Dictionary<Finish, Material>();
        foreach (Finish finish in Enum.GetValues(typeof(Finish)))
        {
            ColorUtility.TryParseHtmlString("#" + PeripheralColors[(int)finish], out Color color);
            float smoothness = finish == Finish.Glass || finish == Finish.Water ? .57f : .16f;
            var material = new Material(shader) { name = finish.ToString(), color = color };
            material.SetFloat("_Smoothness", smoothness);
            palette.Add(finish, StorePeripheralAsset(material, stored));
        }
        if (!stored.Remove("Ground Cover", out Object groundCover))
            groundCover = StorePeripheralAsset(CreatePeripheralGroundCover(), stored);
        palette[Finish.Soil].SetTexture("_BaseMap", (Texture2D)groundCover);
        EditorUtility.SetDirty(palette[Finish.Soil]);

        var scenery = new GameObject(PeripheralSceneryName);
        scenery.transform.SetParent(parent, false);
        foreach (var sector in new (string name, Action<PeripheralGeometry> build)[]
        {
            ("Terrain and district roads", BuildPeripheralGrade),
            ("Front gate and weigh station", BuildFrontServiceYard),
            ("Rear freight depot", BuildRearFreightDepot),
            ("West water treatment", BuildWestWaterTreatment),
            ("East railway loading", BuildEastRailYard)
        })
        {
            using var geometry = new PeripheralGeometry();
            sector.build(geometry);
            geometry.Save(scenery.transform, sector.name, stored, palette);
        }
        foreach (Object obsolete in stored.Values.Where(asset => AssetDatabase.IsSubAsset(asset) &&
                     !asset.name.StartsWith(FrontTunnelAssetPrefix, StringComparison.Ordinal)))
            Object.DestroyImmediate(obsolete, true);
    }

    private static T StorePeripheralAsset<T>(T asset, Dictionary<string, Object> stored) where T : Object
    {
        if (stored.Remove(asset.name, out Object existing))
        {
            EditorUtility.CopySerialized(asset, existing);
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(asset);
            return (T)existing;
        }
        AssetDatabase.AddObjectToAsset(asset, PeripheralAssetPath);
        return asset;
    }

    private static Texture2D CreatePeripheralGroundCover()
    {
        const int size = 512;
        var texture = new Texture2D(size, size, TextureFormat.RGB24, true)
        {
            name = "Ground Cover",
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color32[size * size];
        var soil = new Color32(102, 93, 75, 255);
        var grass = new Color32(116, 123, 88, 255);
        for (int z = 0; z < size; z++)
        for (int x = 0; x < size; x++)
        {
            float growth = .64f * Mathf.PerlinNoise(x / 49f, z / 49f)
                + .24f * Mathf.PerlinNoise(x / 13f + 8f, z / 13f + 4f)
                + .12f * Mathf.PerlinNoise(x * .72f, z * .72f);
            pixels[z * size + x] = Color32.Lerp(soil, grass, Mathf.SmoothStep(0f, 1f, growth));
        }
        texture.SetPixels32(pixels);
        texture.Apply(true, true);
        return texture;
    }

    private static float PeripheralElevation(float x, float z)
    {
        float distance = Mathf.Max(Mathf.Abs(x) - 222f, Mathf.Abs(z - 9f) - 175f);
        float hills = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 180f, distance));
        if (x > 222f)
            hills *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(8f, 37f, Mathf.Abs(z - 11.4f)));
        return -1.38f + hills * (5f + 19f * Mathf.PerlinNoise(x / 136f + 6f, z / 115f + 4f));
    }

    private static void BuildPeripheralGrade(PeripheralGeometry g)
    {
        // Match the district pavement at -1 m and keep the existing water face at -1.17 m exposed.
        const int step = 15;
        for (int x = -450; x < 450; x += step)
        for (int z = -450; z < 450; z += step)
        {
            string chunk = $"Ground {(x + 450) / 150}-{(z + 450) / 150}";
            foreach (Rect cell in OutsideFrontTunnelCuts(x, x + step, z, z + step, FrontTunnelRampTop))
                g.Surface(Finish.Soil, Ground(cell.xMin, cell.yMin), Ground(cell.xMax, cell.yMin),
                    Ground(cell.xMax, cell.yMax), Ground(cell.xMin, cell.yMax), chunk);
        }
        Vector3 Ground(float x, float z) => new Vector3(x, PeripheralElevation(x, z), z);

        // The distributor connects the two side roads to the front gates and rear freight bays.
        g.Box(Finish.Asphalt, 0f, -1.2f, -131f, 324f, .4f, 12f, batch: "Front distributor");
        PeripheralPavement(g, Finish.Asphalt, -170f, 170f, 140f, 152f, -1f);
        foreach (int side in new[] { -1, 1 })
        {
            PeripheralPavement(g, Finish.Asphalt, side * 155f - 6f, side * 155f + 6f, -125f, -31f, -1f);
            PeripheralPavement(g, Finish.Asphalt, side * 163f - 7f, side * 163f + 7f, 44f, 140f, -1f);
            for (int z = -119; z < -34; z += 9)
                g.Box(Finish.White, side * 155f, -.989f, z, .13f, .014f, 3.8f);
            for (int z = 50; z < 135; z += 9)
                g.Box(Finish.White, side * 163f, -.989f, z, .13f, .014f, 3.8f);
        }
        for (int x = -146; x <= 146; x += 9)
        {
            if (Mathf.Abs(x) > 36)
                g.Box(Finish.Yellow, x, -.989f, -131f, 3.8f, .014f, .15f);
            if (Mathf.Abs(Mathf.Abs(x) - 27f) > 10f)
                g.Box(Finish.Yellow, x, -.989f, 146f, 3.8f, .014f, .15f);
        }
        var start = new Vector3(0f, -1f, -137f);
        for (int z = -146; z >= -443; z -= 9)
        {
            float x = -109f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-164f, -415f, z));
            var end = new Vector3(x, PeripheralElevation(x, z) + .38f, z);
            g.Surface(Finish.Asphalt, end - Vector3.right * 5.5f, end + Vector3.right * 5.5f,
                start + Vector3.right * 5.5f, start - Vector3.right * 5.5f, "District approach");
            Vector3 stripeCenter = Vector3.Lerp(start, end, .5f) + Vector3.up * .017f;
            Vector3 stripe = (start - end).normalized * 1.8f;
            g.Segment(Finish.Yellow, stripeCenter - stripe, stripeCenter + stripe, .13f, .014f, "District approach markings");
            start = end;
        }

        var random = new System.Random(31241);
        foreach (var grove in new (int x, int z, int width, int depth)[] { (-89, -165, 34, 17), (88, -176, 31, 13),
                     (-119, 83, 16, 32), (111, 95, 25, 25), (-87, 181, 17, 19), (83, 183, 14, 22),
                     (-221, -45, 35, 24), (230, -66, 38, 25), (-186, -222, 27, 28), (66, -234, 21, 37) })
        {
            string batch = $"Trees {grove.x} {grove.z}";
            for (int i = 0; i < 8; i++)
            {
                float x = grove.x + (float)(random.NextDouble() - .5) * grove.width * 2f;
                float z = grove.z + (float)(random.NextDouble() - .5) * grove.depth * 2f;
                float height = 3.7f + (float)random.NextDouble() * 4f;
                g.Tree(x, PeripheralElevation(x, z) - .25f, z, height, i % 3 == 0 ? Finish.LeavesDark : Finish.Leaves, batch);
            }
        }
    }

    private static void PeripheralPavement(PeripheralGeometry g, Finish finish, float x0, float x1, float z0, float z1, float y)
    {
        g.Box(finish, (x0 + x1) * .5f, y - .20f, (z0 + z1) * .5f, x1 - x0, .40f, z1 - z0);
    }

    private static void StripAlongZ(PeripheralGeometry g, Finish finish, float x, float width, float z0, float y0, float z1, float y1)
    {
        float half = width * .5f;
        var a = new Vector3(x - half, y0, z0);
        var b = new Vector3(x + half, y0, z0);
        var c = new Vector3(x + half, y1, z1);
        var d = new Vector3(x - half, y1, z1);
        g.Surface(finish, a, b, c, d);
        if (width < .2f) return;
        float subgrade = Mathf.Min(y0, y1) - .39f;
        g.Surface(finish, a, d, new Vector3(d.x, subgrade, d.z), new Vector3(a.x, subgrade, a.z));
        g.Surface(finish, c, b, new Vector3(b.x, subgrade, b.z), new Vector3(c.x, subgrade, c.z));
    }

    private static void BuildFrontServiceYard(PeripheralGeometry g)
    {
        foreach (Rect cell in OutsideFrontTunnelCuts(-62f, 62f, -125f, -104f, FrontTunnelPortal))
            PeripheralPavement(g, Finish.Gravel, cell.xMin, cell.xMax, cell.yMin, cell.yMax, -1.05f);
        foreach (Rect cell in OutsideFrontTunnelCuts(-32f, 32f, -125f, -117f, FrontTunnelPortal))
            PeripheralPavement(g, Finish.AsphaltPatch, cell.xMin, cell.xMax, cell.yMin, cell.yMax, -1f);
        StripAlongZ(g, Finish.Asphalt, 0f, 12f, -117f, -1f, -104f, -.03f);
        foreach (float line in new[] { -5.4f, 5.4f })
            StripAlongZ(g, Finish.White, line, .12f, -116.8f, -.971f, -104.25f, -.026f);
        foreach (int side in new[] { -1, 1 })
        {
            float x = side * 42f;
            BuildFrontTunnelDistance(g, side * FrontTunnelLaneCenter);
            g.Box(Finish.Concrete, x, -.93f, -111f, 17f, .24f, 10.5f);
            Fence(g, new Vector3(side * 28.8f, 0, -104.24f), new Vector3(side * 47.9f, 0, -104.24f), -.45f);
            Fence(g, new Vector3(side * 6f, 0, -104.24f), new Vector3(side * 19.2f, 0, -104.24f), -.45f);
            Fence(g, new Vector3(side * 48f, 0, -105f), new Vector3(side * 61f, 0, -119f), -1.05f);
            RoadLamp(g, side * 31.8f, -1f, -119f, -side);
            RoadLamp(g, side * 87f, -1f, -124f, -side);
        }
        g.Box(Finish.Cladding, -43f, .77f, -111f, 5.4f, 3.16f, 3.6f);
        g.Box(Finish.Roof, -43f, 2.4f, -111f, 5.85f, .24f, 4f);
        g.Box(Finish.Glass, -43f, 1.26f, -109.18f, 4.4f, 1.05f, .05f);
        g.Box(Finish.Glass, -40.27f, 1.26f, -111f, .05f, 1.05f, 2.7f);
        g.Box(Finish.Steel, -44.35f, .34f, -112.83f, 1.05f, 2.3f, .07f);
        PeripheralPavement(g, Finish.AsphaltPatch, -50.3f, -44.42f, -125f, -116.25f, -.99f);
        StripAlongZ(g, Finish.Concrete, -47.36f, 3.15f, -117.48f, -.985f, -116.25f, -.798f);
        g.Box(Finish.Galvanized, -47.36f, -.825f, -111f, 2.85f, .062f, 8f);
        g.Box(Finish.Yellow, -45.9f, -.786f, -111f, .08f, .025f, 8f);
        g.Box(Finish.Yellow, -48.8f, -.786f, -111f, .08f, .025f, 8f);
        PeripheralPavement(g, Finish.AsphaltPatch, 34.2f, 50f, -125f, -116.25f, -.99f);
        StripAlongZ(g, Finish.Concrete, 42f, 15.6f, -117.4f, -.98f, -116.25f, -.80f);
        for (int i = 0; i < 5; i++)
        {
            float x = 36f + 2.9f * i;
            g.Box(Finish.White, x, -.795f, -112.5f, .10f, .02f, 5.2f);
            g.Box(Finish.ConcreteDark, x + 1.45f, -.70f, -109.8f, 1.85f, .19f, .26f);
        }

        // The incoming feeder terminates on a fenced transformer pad outside the gate.
        PeripheralPavement(g, Finish.Gravel, 60f, 90f, -159f, -138f, -1.06f);
        PeripheralPavement(g, Finish.Asphalt, 71f, 77f, -138f, -137f, -1f);
        foreach (float x in new[] { 60f, 90f })
            Fence(g, new Vector3(x, 0, -159f), new Vector3(x, 0, -138f), -1.04f);
        Fence(g, new Vector3(60f, 0, -159f), new Vector3(90f, 0, -159f), -1.04f);
        Fence(g, new Vector3(60f, 0, -138f), new Vector3(71f, 0, -138f), -1.04f);
        Fence(g, new Vector3(77f, 0, -138f), new Vector3(90f, 0, -138f), -1.04f);
        foreach (float x in new[] { 67f, 82f })
        {
            g.Box(Finish.Concrete, x, -.9f, -150.5f, 6f, .32f, 5.5f);
            g.Box(Finish.Steel, x, .53f, -150.5f, 4.5f, 2.55f, 2.6f);
            for (int fin = -5; fin <= 5; fin++)
                g.Box(Finish.Galvanized, x + fin * .38f, .48f, -148.95f, .09f, 2.25f, .58f);
            foreach (float offset in new[] { -1.25f, 0f, 1.25f })
                g.Pipe(Finish.Oxide, new Vector3(x + offset, 1.8f, -150.75f), new Vector3(x + offset, 2.6f, -150.75f), .27f);
        }
        for (int x = 74; x <= 194; x += 30)
        {
            g.Pipe(Finish.ConcreteDark, new Vector3(x, -1.36f, -157f), new Vector3(x, 9.4f, -157f), .29f);
            g.Box(Finish.Galvanized, x, 9.13f, -157f, .2f, .15f, 3.85f);
            if (x == 194) continue;
            foreach (float z in new[] { -158.6f, -157f, -155.4f })
            {
                Vector3 a = new Vector3(x, 9.27f, z);
                Vector3 mid = new Vector3(x + 15f, 8.24f, z);
                Vector3 b = new Vector3(x + 30f, 9.27f, z);
                g.Segment(Finish.Steel, a, mid, .045f, .045f);
                g.Segment(Finish.Steel, mid, b, .045f, .045f);
            }
        }
    }

    private static IEnumerable<Rect> OutsideFrontTunnelCuts(float x0, float x1, float z0, float z1, float nearZ)
    {
        const float farZ = FrontTunnelRoadNear;
        if (z1 <= farZ || z0 >= nearZ)
        {
            yield return Rect.MinMaxRect(x0, z0, x1, z1);
            yield break;
        }
        if (z0 < farZ) yield return Rect.MinMaxRect(x0, z0, x1, farZ);
        if (z1 > nearZ) yield return Rect.MinMaxRect(x0, nearZ, x1, z1);
        float bottom = Mathf.Max(z0, farZ), top = Mathf.Min(z1, nearZ);
        float left = x0;
        foreach (int side in new[] { -1, 1 })
        {
            float x = side * FrontTunnelLaneCenter;
            float cutMin = x - FrontTunnelOuterHalfWidth, cutMax = x + FrontTunnelOuterHalfWidth;
            if (cutMax <= left || cutMin >= x1) continue;
            if (cutMin > left) yield return Rect.MinMaxRect(left, bottom, cutMin, top);
            left = cutMax;
        }
        if (left < x1) yield return Rect.MinMaxRect(left, bottom, x1, top);
    }

    private static void BuildFrontTunnelDistance(PeripheralGeometry g, float x)
    {
        const float roof = .18f;
        float[] stations = { FrontTunnelReserveEnd, FrontTunnelRoadNear, FrontTunnelGrate };
        for (int i = 1; i < stations.Length; i++)
        {
            float far = stations[i - 1], near = stations[i];
            float farY = FrontTunnelDistanceHeight(far), nearY = FrontTunnelDistanceHeight(near);
            float farRoof = FrontTunnelDistanceRoofHeight(far), nearRoof = FrontTunnelDistanceRoofHeight(near);
            float a = x - FrontTunnelOuterHalfWidth, b = x + FrontTunnelOuterHalfWidth;
            Vector3 P(float px, float y, float z) => new Vector3(px, y, z);
            g.Surface(Finish.Asphalt, P(a, farY, far), P(b, farY, far), P(b, nearY, near), P(a, nearY, near),
                "Freight tunnel extensions floor");
            g.Surface(Finish.ConcreteDark, P(a, farRoof, far), P(a, nearRoof, near),
                P(b, nearRoof, near), P(b, farRoof, far), "Freight tunnel extensions ceiling");
            g.Surface(Finish.Concrete, P(a, farRoof + roof, far), P(b, farRoof + roof, far),
                P(b, nearRoof + roof, near), P(a, nearRoof + roof, near), "Freight tunnel extensions roof");
            foreach (int side in new[] { -1, 1 })
            {
                float inner = x + side * FrontTunnelClearHalfWidth;
                float outer = x + side * FrontTunnelOuterHalfWidth;
                float sideY = side > 0 ? nearY : farY, endY = side > 0 ? farY : nearY;
                float sideZ = side > 0 ? near : far, endZ = side > 0 ? far : near;
                float sideRoof = side > 0 ? nearRoof : farRoof, endRoof = side > 0 ? farRoof : nearRoof;
                g.Surface(Finish.ConcreteDark, P(inner, sideY, sideZ), P(inner, endY, endZ),
                    P(inner, endRoof, endZ), P(inner, sideRoof, sideZ), "Freight tunnel extensions lining");
                g.Surface(Finish.Concrete, P(outer, endY, endZ), P(outer, sideY, sideZ),
                    P(outer, sideRoof + roof, sideZ), P(outer, endRoof + roof, endZ), "Freight tunnel extensions shell");
            }
        }
        for (int z = -117; z >= -145; z -= 4)
            g.Box(Finish.White, x, FrontTunnelDistanceRoofHeight(z) - .03f, z, 1.65f, .03f, .18f);
        g.Box(Finish.Steel, x, FrontTunnelDistanceHeight(FrontTunnelReserveEnd) + 2.5f,
            FrontTunnelReserveEnd, 9.6f, 5f, .12f);
    }

    private static void BuildRearFreightDepot(PeripheralGeometry g)
    {
        PeripheralPavement(g, Finish.Gravel, -60f, 60f, 126f, 140f, -1.04f);
        PeripheralPavement(g, Finish.AsphaltPatch, -59f, 59f, 152f, 180f, -1f);
        foreach (int x in new[] { -27, 27 })
        {
            StripAlongZ(g, Finish.Asphalt, x, 12f, 126f, -.03f, 140f, -1f);
            foreach (float line in new[] { -5.4f, 5.4f })
                StripAlongZ(g, Finish.White, x + line, .12f, 126.25f, -.024f, 139.8f, -.972f);
            RoadLamp(g, x + 8f, -1f, 156f, -1f);
        }
        for (int x = -33; x <= 33; x += 33)
        {
            const float dockZ = 175f;
            g.Box(Finish.Concrete, x, -.48f, 184f, 29.5f, 1.05f, 18f);
            g.Box(Finish.Cladding, x, 4.15f, 184f, 28f, 8.22f, 17.4f);
            ShedRoof(g, x, 184f, 28.7f, 18.1f, 8.26f, 1.6f);
            g.Box(Finish.Concrete, x, -.44f, dockZ, 28.4f, 1.12f, 2.1f);
            g.Box(Finish.Steel, x, 4.23f, dockZ + .1f, 27.8f, .18f, 2.1f, 0f);
            for (int bay = -2; bay <= 2; bay++)
            {
                float door = x + bay * 4.85f;
                g.Box(Finish.Rubber, door, 1.95f, dockZ + .21f, 3.64f, 3.65f, .19f);
                g.Box(Finish.Galvanized, door, 1.95f, dockZ + .10f, 3.13f, 3.4f, .11f);
                for (int slat = 0; slat < 9; slat++)
                    g.Box(Finish.Steel, door, .45f + slat * .36f, dockZ + .017f, 3.05f, .033f, .04f);
                g.Box(Finish.Glass, door, 6.37f, dockZ + .28f, 3.16f, 1.05f, .045f);
                g.Box(Finish.White, door + 2.28f, -.982f, 166.8f, .11f, .018f, 12f);
            }
            g.Box(Finish.Roof, x + 8.4f, 9.98f, 184f, 1.36f, 1.0f, 1.34f);
        }
        CargoTruck(g, -33f, -1f, 167.1f, Finish.Blue);
        CargoTruck(g, 4.85f, -1f, 167.1f, Finish.Galvanized);
        CargoTruck(g, 37.85f, -1f, 167.1f, Finish.Oxide);
        Fence(g, new Vector3(-59f, 0, 154f), new Vector3(-59f, 0, 194f), -1f);
        Fence(g, new Vector3(59f, 0, 154f), new Vector3(59f, 0, 194f), -1f);
        Fence(g, new Vector3(-59f, 0, 194f), new Vector3(59f, 0, 194f), -1f);
    }

    private static void BuildWestWaterTreatment(PeripheralGeometry g)
    {
        const float x = -128f;
        PeripheralPavement(g, Finish.Gravel, -153f, -99f, 16f, 65f, -1.08f);
        PeripheralPavement(g, Finish.Asphalt, -156f, -123f, 27f, 32.7f, -1f);
        // The existing open channel enters a twin culvert before the district road.
        g.Box(Finish.ConcreteDark, -141.08f, -.52f, 10.5f, 2.16f, 1.68f, 11.1f);
        foreach (float z in new[] { 8.25f, 12.75f })
        {
            g.Pipe(Finish.Rubber, new Vector3(-140.07f, -.58f, z), new Vector3(-139.97f, -.58f, z), 1.44f);
            g.Pipe(Finish.Rubber, new Vector3(-171.92f, -.76f, z), new Vector3(-172.02f, -.76f, z), 1.44f);
        }
        g.Box(Finish.ConcreteDark, -170.97f, -.48f, 10.5f, 1.88f, 1.75f, 10.8f);
        g.Box(Finish.Water, -192.9f, -1.13f, 10.5f, 42f, .035f, 7.6f);
        foreach (float z in new[] { 6.15f, 14.85f })
            g.Box(Finish.ConcreteDark, -192.9f, -.98f, z, 42f, .38f, 1.08f);

        foreach (float tankX in new[] { x - 12f, x + 11f })
        {
            const float tankZ = 42f;
            g.Pipe(Finish.Concrete, new Vector3(tankX, -1.08f, tankZ), new Vector3(tankX, 1.10f, tankZ), 16.9f);
            g.TankRim(tankX, tankZ, 1.10f, 1.36f, 8.58f, 7.87f);
            g.Pipe(Finish.Water, new Vector3(tankX, 1.107f, tankZ), new Vector3(tankX, 1.115f, tankZ), 15.75f);
            g.Box(Finish.Galvanized, tankX, 1.47f, tankZ, 16.8f, .22f, .94f);
            g.Box(Finish.Steel, tankX, 1.89f, tankZ, 1.7f, .73f, 1.58f);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                g.Box(Finish.Yellow, tankX, 2.53f, tankZ + sign * .48f, 16.65f, .055f, .055f);
                for (int i = -8; i <= 8; i += 2)
                    g.Box(Finish.Steel, tankX + i, 1.99f, tankZ + sign * .48f, .055f, 1.11f, .055f);
            }
            ClarifierStair(g, tankX + 8.36f, tankZ);
            if (tankX < -123f)
            {
                // The west branch drops into a sleeve beneath the maintenance road.
                foreach (float z in new[] { 25.6f, 33.6f })
                    g.Pipe(Finish.Green, new Vector3(tankX, -1.07f, z), new Vector3(tankX, -.25f, z), .66f);
                g.Pipe(Finish.Green, new Vector3(tankX, -.25f, 33.6f), new Vector3(tankX, -.25f, 34.15f), .66f);
                g.Pipe(Finish.Green, new Vector3(tankX, -.25f, 23.55f), new Vector3(tankX, -.25f, 25.6f), .66f);
            }
            else
                g.Pipe(Finish.Green, new Vector3(tankX, -.25f, 34.15f), new Vector3(tankX, -.25f, 23.55f), .66f);
        }
        g.Pipe(Finish.Green, new Vector3(-140f, -.25f, 23.55f), new Vector3(-111f, -.25f, 23.55f), .66f);
        g.Pipe(Finish.Green, new Vector3(-111f, -.25f, 27f), new Vector3(-111f, -.25f, 16.04f), .66f);
        g.Pipe(Finish.Green, new Vector3(-111f, -.25f, 16.04f), new Vector3(-111f, -1.02f, 16.04f), .66f);
        foreach (int px in new[] { -138, -133, -127, -121, -115 })
            g.Box(Finish.Concrete, px, -.74f, 23.55f, .64f, .62f, .94f);
        g.Box(Finish.Cladding, -108f, 1.17f, 55.5f, 12f, 4.48f, 9f);
        ShedRoof(g, -108f, 55.5f, 12.5f, 9.5f, 3.4f, .8f);
        g.Box(Finish.Steel, -108f, .36f, 50.96f, 2.85f, 2.65f, .11f);
        g.Box(Finish.Glass, -112f, 1.61f, 50.97f, 2.55f, 1.25f, .10f);
        g.Box(Finish.Glass, -104f, 1.61f, 50.97f, 2.55f, 1.25f, .10f);
        Fence(g, new Vector3(-153f, 0, 17f), new Vector3(-101f, 0, 17f), -1.07f);
        Fence(g, new Vector3(-101f, 0, 17f), new Vector3(-101f, 0, 63f), -1.07f);
        Fence(g, new Vector3(-101f, 0, 63f), new Vector3(-153f, 0, 63f), -1.07f);
        Fence(g, new Vector3(-153f, 0, 17f), new Vector3(-153f, 0, 27f), -1.07f);
        Fence(g, new Vector3(-153f, 0, 32.7f), new Vector3(-153f, 0, 63f), -1.07f);
    }

    private static void ClarifierStair(PeripheralGeometry g, float topX, float z)
    {
        const float top = 1.58f, grade = -1.08f, rise = (top - grade) / 13f, tread = .27f;
        for (int i = 0; i < 13; i++)
            g.Box(Finish.Galvanized, topX + i * tread, top - rise * i - .055f, z, .282f, .11f, .94f);
        foreach (float side in new[] { -.45f, .45f })
        {
            var upper = new Vector3(topX, top, z + side);
            var lower = new Vector3(topX + tread * 13f, grade, z + side);
            g.Segment(Finish.Steel, upper - Vector3.up * .12f, lower + Vector3.up * .04f, .09f, .21f);
            g.Segment(Finish.Yellow, upper + Vector3.up * 1.02f, lower + Vector3.up * 1.02f, .055f, .055f);
            for (int i = 0; i < 13; i += 3)
                g.Box(Finish.Steel, topX + i * tread, top - rise * i + .51f, z + side, .055f, 1.02f, .055f);
        }
    }

    private static void BuildEastRailYard(PeripheralGeometry g)
    {
        PeripheralPavement(g, Finish.Gravel, 135f, 156f, 18f, 67f, -1.09f);
        PeripheralPavement(g, Finish.ConcreteDark, 170f, 230f, 14f, 36f, -1.04f);
        PeripheralPavement(g, Finish.Asphalt, 170f, 185f, 26f, 33f, -1f);
        // The original factory track is a stub. The delivery siding comes in from the east,
        // with a service crossing beyond the platforms and clearance from the district boiler house.
        RailStop(g, 139.6f, 1f);
        const float trackStart = 174f, trackEnd = 447f;
        float trackCenter = (trackStart + trackEnd) * .5f, trackLength = trackEnd - trackStart;
        g.Box(Finish.Gravel, trackCenter, -.37f, 11.4f, trackLength, .66f, 4.05f);
        foreach (int side in new[] { -1, 1 })
        {
            float topZ = 11.4f + side * 2.025f, footZ = 11.4f + side * 3.1f;
            float z0 = Mathf.Min(topZ, footZ), z1 = Mathf.Max(topZ, footZ);
            float y0 = side < 0 ? -1.36f : -.04f, y1 = side < 0 ? -.04f : -1.36f;
            g.Surface(Finish.Gravel, new Vector3(trackStart, y0, z0), new Vector3(trackEnd, y0, z0),
                new Vector3(trackEnd, y1, z1), new Vector3(trackStart, y1, z1));
            g.Surface(Finish.Gravel, new Vector3(trackStart, y1, z1), new Vector3(trackStart, y0, z0),
                new Vector3(trackStart, -1.36f, z0), new Vector3(trackStart, -1.36f, z1));
        }
        g.Box(Finish.Gravel, trackStart + .14f, -.68f, 11.4f, .29f, 1.34f, 4.05f);
        for (float x = trackStart + 1f; x < trackEnd; x += .85f)
            g.Box(Finish.Roof, x, -.038f, 11.4f, .18f, .14f, 2.69f);
        foreach (float z in new[] { 10.5f, 12.3f })
        {
            g.Box(Finish.Steel, trackCenter, .095f, z, trackLength, .16f, .14f);
            g.Box(Finish.Galvanized, trackCenter, .178f, z, trackLength, .012f, .085f);
        }
        RailStop(g, 175.3f, -1f);

        // Grade-separated loading apron, with a ramp for yard vehicles and a level rail transfer edge.
        g.Box(Finish.Concrete, 198.85f, -.02f, 18.5f, 46.3f, 2.0f, 9.8f);
        StripAlongZ(g, Finish.Concrete, 204f, 8f, 23.4f, .98f, 35f, -1.026f);
        g.Box(Finish.Yellow, 198.85f, .99f, 13.86f, 46.3f, .025f, .12f);
        for (int x = 178; x < 220; x += 5)
            g.Box(Finish.Rubber, x, .46f, 13.57f, .55f, .43f, .16f);
        foreach (var wagon in new[] { (x: 189f, paint: Finish.Oxide), (x: 204f, paint: Finish.Blue) })
        {
            g.Box(Finish.Steel, wagon.x, .83f, 11.4f, 14.5f, .29f, 2.74f);
            foreach (float offset in new[] { -5.1f, -3.42f, 3.42f, 5.1f })
            {
                g.Pipe(Finish.Galvanized, new Vector3(wagon.x + offset, .44f, 10.47f),
                    new Vector3(wagon.x + offset, .44f, 12.33f), .14f);
                foreach (float z in new[] { 10.5f, 12.3f })
                    g.Pipe(Finish.Steel, new Vector3(wagon.x + offset, .44f, z - .1f),
                        new Vector3(wagon.x + offset, .44f, z + .1f), .53f);
            }
            g.Box(Finish.Steel, wagon.x - 7.4f, .62f, 11.4f, .48f, .2f, .39f);
            CargoContainer(g, wagon.x, .975f, 11.4f, wagon.paint);
        }
        CargoContainer(g, 190f, .98f, 20.4f, Finish.Green);
        CargoContainer(g, 216f, .98f, 20.4f, Finish.Cladding);
        RailTransferGantry(g);
        RoadLamp(g, 177f, -.99f, 27f, 1f);
        RoadLamp(g, 226f, -.99f, 27f, -1f);

        g.Box(Finish.Concrete, 198.9f, -.79f, 45f, 25f, .44f, 12.5f);
        g.Box(Finish.Cladding, 198.9f, 3.18f, 45f, 24f, 7.52f, 12f);
        ShedRoof(g, 198.9f, 45f, 24.6f, 12.6f, 6.94f, 1.23f);
        foreach (float x in new[] { 192f, 205.8f })
        {
            g.Box(Finish.Steel, x, 1.91f, 38.97f, 4.5f, 4.95f, .11f);
            for (int slat = 0; slat < 12; slat++)
                g.Box(Finish.Galvanized, x, -.26f + slat * .39f, 38.9f, 4.27f, .065f, .05f);
            g.Box(Finish.Glass, x, 5.45f, 38.95f, 4.4f, .86f, .09f);
        }
        PeripheralPavement(g, Finish.AsphaltPatch, 183f, 216f, 36f, 38.72f, -1.01f);
        Fence(g, new Vector3(177f, 0, 34f), new Vector3(177f, 0, 56f), -1.06f);
        Fence(g, new Vector3(177f, 0, 56f), new Vector3(230f, 0, 56f), -1.06f);
        Fence(g, new Vector3(230f, 0, 56f), new Vector3(230f, 0, 14f), -1.06f);

        StripAlongZ(g, Finish.AsphaltPatch, 225.7f, 6f, 2.3f, -1f, 9.9f, .085f);
        StripAlongZ(g, Finish.AsphaltPatch, 225.7f, 6f, 9.9f, .085f, 12.9f, .085f);
        StripAlongZ(g, Finish.AsphaltPatch, 225.7f, 6f, 12.9f, .085f, 20.3f, -.98f);
        PeripheralPavement(g, Finish.Gravel, 205f, 243f, -24f, 2.3f, -1.04f);
        foreach (float z in new[] { 7.75f, 15.5f })
        {
            float x = z < 10f ? 228.8f : 222.6f;
            g.Box(Finish.Galvanized, x, 1.09f, z, .11f, 3.65f, .11f);
            g.Box(Finish.White, x, 2.6f, z, 1.14f, .16f, .09f, 35f);
            g.Box(Finish.White, x, 2.61f, z, 1.14f, .16f, .09f, -35f);
            g.Box(Finish.Rubber, x, 2.01f, z, 1.04f, .36f, .25f);
            g.Box(Finish.Oxide, x - .29f, 2.01f, z - .14f, .22f, .22f, .06f);
            g.Box(Finish.Oxide, x + .29f, 2.01f, z - .14f, .22f, .22f, .06f);
        }
    }

    private static void RailTransferGantry(PeripheralGeometry g)
    {
        const float x = 204f;
        foreach (float dx in new[] { -4.6f, 4.6f })
        foreach (float z in new[] { 7.55f, 20.3f })
        {
            float grade = z < 10f ? -1.38f : .98f;
            g.Box(Finish.Concrete, x + dx, grade + .18f, z, 1.16f, .36f, 1.14f);
            g.Box(Finish.Galvanized, x + dx, (grade + 7.45f) * .5f, z, .37f, 7.45f - grade, .38f);
        }
        foreach (float z in new[] { 7.55f, 20.3f })
        {
            g.Box(Finish.Steel, x, 7.34f, z, 9.65f, .48f, .43f);
            g.Box(Finish.Galvanized, x, 7.63f, z, 9.54f, .11f, .18f);
        }
        g.Box(Finish.Yellow, x, 7.79f, 13.92f, .68f, .46f, 13.23f);
        g.Box(Finish.Steel, x, 7.62f, 11.4f, 1.16f, .46f, 1.05f);
        foreach (float dz in new[] { -.43f, .43f })
            g.Pipe(Finish.Steel, new Vector3(x, 6.25f, 11.4f + dz), new Vector3(x, 7.57f, 11.4f + dz), .055f);
        g.Box(Finish.Yellow, x, 6.19f, 11.4f, 12.12f, .18f, 1.62f);
    }

    private static void RailStop(PeripheralGeometry g, float x, float direction)
    {
        foreach (float z in new[] { 10.5f, 12.3f })
            g.Segment(Finish.Steel, new Vector3(x - direction * 1.2f, .15f, z), new Vector3(x, .77f, z), .17f, .20f);
        g.Box(Finish.Yellow, x, .77f, 11.4f, .27f, .25f, 2.14f);
    }

    private static void Fence(PeripheralGeometry g, Vector3 from, Vector3 to, float grade)
    {
        from.y = grade;
        to.y = grade;
        Vector3 up = Vector3.up;
        int sections = Mathf.CeilToInt(Vector3.Distance(from, to) / 2.8f);
        g.Segment(Finish.Concrete, from + up * .15f, to + up * .15f, .25f, .3f);
        foreach (float y in new[] { .47f, 1.25f, 2.18f })
            g.Segment(Finish.Steel, from + up * y, to + up * y, .075f, .06f);
        for (int i = 0; i <= sections * 4; i++)
        {
            Vector3 foot = Vector3.Lerp(from, to, i / (float)(sections * 4));
            bool post = i % 4 == 0;
            float width = post ? .14f : .04f;
            g.Box(post ? Finish.Steel : Finish.Galvanized, foot.x, grade + 1.24f, foot.z, width, 2.03f, width);
        }
    }

    private static void RoadLamp(PeripheralGeometry g, float x, float y, float z, float side)
    {
        g.Box(Finish.Concrete, x, y + .14f, z, .62f, .28f, .62f);
        g.Pipe(Finish.Galvanized, new Vector3(x, y + .25f, z), new Vector3(x, y + 6.8f, z), .14f);
        g.Pipe(Finish.Galvanized, new Vector3(x, y + 6.8f, z), new Vector3(x + side * 1.58f, y + 7.12f, z), .10f);
        g.Box(Finish.Steel, x + side * 1.63f, y + 7.11f, z, .64f, .17f, .37f);
        g.Box(Finish.White, x + side * 1.63f, y + 7.012f, z, .45f, .045f, .26f);
    }

    private static void ShedRoof(PeripheralGeometry g, float x, float z, float width, float depth, float eave, float rise)
    {
        float x0 = x - width * .5f, x1 = x + width * .5f;
        float z0 = z - depth * .5f, z1 = z + depth * .5f;
        g.Surface(Finish.Roof, new Vector3(x0, eave, z0), new Vector3(x1, eave, z0),
            new Vector3(x1, eave + rise, z), new Vector3(x0, eave + rise, z));
        g.Surface(Finish.Roof, new Vector3(x0, eave + rise, z), new Vector3(x1, eave + rise, z),
            new Vector3(x1, eave, z1), new Vector3(x0, eave, z1));
        float wall = .25f;
        float underside = eave - .14f;
        g.Surface(Finish.Cladding, new Vector3(x0 + wall, underside, z0 + wall),
            new Vector3(x0 + wall, eave + rise, z), new Vector3(x0 + wall, underside, z1 - wall),
            new Vector3(x0 + wall, underside, z1 - wall));
        g.Surface(Finish.Cladding, new Vector3(x1 - wall, underside, z1 - wall),
            new Vector3(x1 - wall, eave + rise, z), new Vector3(x1 - wall, underside, z0 + wall),
            new Vector3(x1 - wall, underside, z0 + wall));
        for (float seam = x0 + .5f; seam < x1; seam += 1.72f)
        {
            g.Segment(Finish.Galvanized, new Vector3(seam, eave + .033f, z0),
                new Vector3(seam, eave + rise + .033f, z), .06f, .05f);
            g.Segment(Finish.Galvanized, new Vector3(seam, eave + rise + .033f, z),
                new Vector3(seam, eave + .033f, z1), .06f, .05f);
        }
    }

    private static void CargoTruck(PeripheralGeometry g, float x, float y, float z, Finish paint)
    {
        g.Box(Finish.Steel, x, y + .72f, z, 2.54f, .42f, 12.8f);
        g.Box(paint, x, y + 2.30f, z + 1.83f, 2.57f, 2.63f, 9.6f);
        g.Box(Finish.Galvanized, x, y + 2.30f, z + 6.647f, 2.49f, 2.57f, .055f);
        g.Box(Finish.White, x, y + 1.86f, z - 4.42f, 2.52f, 2.62f, 2.76f);
        g.Box(Finish.Glass, x, y + 2.57f, z - 5.82f, 2.05f, .83f, .08f);
        g.Box(Finish.Rubber, x, y + 1.22f, z - 5.82f, 1.54f, .41f, .08f);
        foreach (float sign in new[] { -1f, 1f })
        {
            g.Box(Finish.Glass, x + sign * 1.282f, y + 2.57f, z - 4.87f, .06f, .78f, 1.29f);
            foreach (float axle in new[] { -4.8f, -1f, 3.9f, 5.05f })
            {
                Vector3 wheel = new Vector3(x + sign * 1.08f, y + .54f, z + axle);
                g.Pipe(Finish.Rubber, wheel - Vector3.right * .18f, wheel + Vector3.right * .18f, 1.08f);
                g.Pipe(Finish.Galvanized, wheel, wheel + Vector3.right * (sign * .195f), .51f);
            }
        }
    }

    private static void CargoContainer(PeripheralGeometry g, float x, float y, float z, Finish paint)
    {
        g.Box(paint, x, y + 1.29f, z, 12.12f, 2.58f, 2.44f);
        foreach (int sign in new[] { -1, 1 })
        {
            for (float offset = -5.7f; offset <= 5.8f; offset += .34f)
                g.Box(paint, x + offset, y + 1.29f, z + sign * 1.226f, .095f, 2.38f, .07f);
            g.Box(Finish.Steel, x, y + .08f, z + sign * 1.23f, 12.16f, .16f, .1f);
            g.Box(paint, x, y + 2.51f, z + sign * 1.23f, 12.16f, .15f, .1f);
            foreach (float end in new[] { -6f, 6f })
                g.Box(paint, x + end, y + 1.29f, z + sign * 1.22f, .15f, 2.58f, .15f);
            g.Box(Finish.Galvanized, x + 6.075f, y + 1.29f, z + sign * .46f, .05f, 2.23f, .055f);
        }
    }

    private static void ValidatePeripheralScenery(Transform world)
    {
        var scenery = world.Find(PeripheralSceneryName);
        if (scenery == null || scenery.childCount != 5)
            throw new InvalidOperationException("Missing facility peripheral scenery or sector.");
        if (scenery.GetComponentsInChildren<Component>(true)
            .Any(component => component is not Transform && component is not MeshFilter && component is not MeshRenderer))
            throw new InvalidOperationException("Peripheral scenery must contain only render geometry.");
        MeshFilter[] filters = scenery.GetComponentsInChildren<MeshFilter>();
        if (filters.Length == 0 || filters.Any(filter => filter.sharedMesh == null || filter.sharedMesh.vertexCount == 0
            || !AssetDatabase.Contains(filter.sharedMesh) || filter.GetComponent<MeshRenderer>().sharedMaterial == null))
            throw new InvalidOperationException("Peripheral scenery references an empty or unsaved mesh or material.");
        Debug.Log($"FACILITY_PERIPHERY_PASS: {scenery.childCount} sectors, {filters.Length} mesh batches, " +
            $"{filters.Sum(filter => filter.sharedMesh.vertexCount)} vertices and no gameplay components.");
    }

    [MenuItem("MapForge/Preview Facility Peripheral Scenery")]
    public static void RenderFacilityPeripheralPreview()
    {
        ValidateSavedScene();
        Directory.CreateDirectory(PeripheralOutput);
        Camera camera = Camera.main;
        Vector3 position = camera.transform.position;
        Quaternion rotation = camera.transform.rotation;
        float fov = camera.fieldOfView;
        float far = camera.farClipPlane;
        RenderTexture previousTarget = camera.targetTexture;
        RenderTexture previousActive = RenderTexture.active;
        var target = new RenderTexture(1500, 950, 24) { antiAliasing = 4 };
        try
        {
            camera.targetTexture = target;
            camera.farClipPlane = 570f;
            camera.fieldOfView = 60f;
            RenderShot(camera, target, new Vector3(29f, 330f, -111f), new Vector3(5f, 0f, 17f),
                "01-site-overview.png", outputDirectory: PeripheralOutput);
            RenderShot(camera, target, new Vector3(-31f, 5.6f, -76f), new Vector3(-26f, 1.8f, -116f),
                "02-front-gates.png", outputDirectory: PeripheralOutput);
            RenderShot(camera, target, new Vector3(27f, 8.1f, 72f), new Vector3(8f, 3f, 160f),
                "03-rear-depot.png", outputDirectory: PeripheralOutput);
            RenderShot(camera, target, new Vector3(-71f, 8.1f, 21f), new Vector3(-134f, 2f, 37f),
                "04-west-water-treatment.png", outputDirectory: PeripheralOutput);
            RenderShot(camera, target, new Vector3(74f, 8.1f, 35f), new Vector3(180f, 2.5f, 23f),
                "05-east-rail-yard.png", outputDirectory: PeripheralOutput);
            RenderShot(camera, target, new Vector3(169f, 12f, -9f), new Vector3(202f, 2f, 23f),
                "06-rail-platform.png", outputDirectory: PeripheralOutput);
            Debug.Log("FACILITY_PERIPHERY_PREVIEW_PASS: " + PeripheralOutput);
        }
        finally
        {
            camera.transform.SetPositionAndRotation(position, rotation);
            camera.fieldOfView = fov;
            camera.farClipPlane = far;
            camera.targetTexture = previousTarget;
            RenderTexture.active = previousActive;
            Object.DestroyImmediate(target);
        }
    }

    private sealed class PeripheralGeometry : IDisposable
    {
        private readonly Dictionary<(Finish finish, string batch), List<CombineInstance>> pieces = new();
        private readonly Dictionary<PrimitiveType, Mesh> primitives = new();
        private readonly List<Mesh> surfaces = new();
        private Mesh treeCrown;

        public void Box(Finish finish, float x, float y, float z, float w, float h, float d, float yaw = 0f, string batch = "") =>
            Primitive(PrimitiveType.Cube, finish, new Vector3(x, y, z), new Vector3(w, h, d), Quaternion.Euler(0f, yaw, 0f), batch);

        public void Tree(float x, float y, float z, float height, Finish trees, string batch)
        {
            Vector3 foot = new Vector3(x, y, z);
            Primitive(PrimitiveType.Cylinder, Finish.ConcreteDark, foot + Vector3.up * (height * .24f),
                new Vector3(height * .047f, height * .24f, height * .047f), Quaternion.identity, batch + " trunks");
            Vector3 crown = foot + Vector3.up * (height * .65f);
            treeCrown ??= CreateTreeCrown();
            Add(trees, treeCrown, Matrix4x4.TRS(crown, Quaternion.Euler(0f, x * 83f, 0f),
                new Vector3(height * .73f, height * .68f, height * .65f)), batch + " " + trees);
        }

        private static Mesh CreateTreeCrown()
        {
            const int slices = 14, rings = 8;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int ring = 0; ring <= rings; ring++)
            {
                float latitude = Mathf.Lerp(-Mathf.PI * .49f, Mathf.PI * .49f, ring / (float)rings);
                for (int slice = 0; slice < slices; slice++)
                {
                    float angle = 2f * Mathf.PI * slice / slices;
                    var direction = new Vector3(Mathf.Cos(latitude) * Mathf.Cos(angle), Mathf.Sin(latitude),
                        Mathf.Cos(latitude) * Mathf.Sin(angle));
                    float radius = .37f + .19f * Mathf.PerlinNoise(direction.x * 3.12f + 1.8f, direction.z * 3.51f + direction.y + 4.2f);
                    vertices.Add(direction * radius);
                    if (ring == rings) continue;
                    int a = ring * slices + slice;
                    int b = ring * slices + (slice + 1) % slices;
                    triangles.AddRange(new[] { a, a + slices, b + slices, a, b + slices, b });
                }
            }
            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            return mesh;
        }

        public void Pipe(Finish finish, Vector3 from, Vector3 to, float diameter)
        {
            Vector3 span = to - from;
            Primitive(PrimitiveType.Cylinder, finish, (from + to) * .5f,
                new Vector3(diameter, span.magnitude * .5f, diameter), Quaternion.FromToRotation(Vector3.up, span));
        }

        public void Segment(Finish finish, Vector3 from, Vector3 to, float width, float height, string batch = "")
        {
            Vector3 span = to - from;
            Primitive(PrimitiveType.Cube, finish, (from + to) * .5f,
                new Vector3(width, height, span.magnitude), Quaternion.LookRotation(span, Vector3.up), batch);
        }

        public void TankRim(float x, float z, float bottom, float top, float outer, float inner)
        {
            const int segments = 48;
            Vector3 Point(int i, float radius, float y)
            {
                float angle = 2f * Mathf.PI * i / segments;
                return new Vector3(x + Mathf.Cos(angle) * radius, y, z + Mathf.Sin(angle) * radius);
            }

            for (int i = 0; i < segments; i++)
            {
                Vector3 a = Point(i, outer, top);
                Vector3 b = Point(i + 1, outer, top);
                Vector3 c = Point(i + 1, inner, top);
                Vector3 d = Point(i, inner, top);
                Surface(Finish.ConcreteDark, a, b, c, d);
                Surface(Finish.ConcreteDark, b, a, Point(i, outer, bottom), Point(i + 1, outer, bottom));
                Surface(Finish.ConcreteDark, d, c, Point(i + 1, inner, bottom), Point(i, inner, bottom));
            }
        }

        public void Surface(Finish finish, Vector3 a, Vector3 b, Vector3 c, Vector3 d, string batch = "")
        {
            var mesh = new Mesh();
            mesh.vertices = new[] { a, b, c, d };
            mesh.triangles = new[] { 0, 3, 1, 1, 3, 2 };
            if (finish == Finish.Soil)
                mesh.uv = mesh.vertices.Select(vertex => new Vector2(vertex.x / 900f + .5f, vertex.z / 900f + .5f)).ToArray();
            mesh.RecalculateNormals();
            surfaces.Add(mesh);
            Add(finish, mesh, Matrix4x4.identity, batch);
        }

        private void Primitive(PrimitiveType type, Finish finish, Vector3 position, Vector3 scale, Quaternion rotation, string batch = "")
        {
            if (!primitives.TryGetValue(type, out Mesh mesh))
            {
                var probe = GameObject.CreatePrimitive(type);
                mesh = probe.GetComponent<MeshFilter>().sharedMesh;
                Object.DestroyImmediate(probe);
                primitives.Add(type, mesh);
            }
            Add(finish, mesh, Matrix4x4.TRS(position, rotation, scale), batch);
        }

        private void Add(Finish finish, Mesh mesh, Matrix4x4 transform, string batch = "")
        {
            var key = (finish, batch);
            if (!pieces.TryGetValue(key, out var group))
            {
                group = new List<CombineInstance>();
                pieces.Add(key, group);
            }
            group.Add(new CombineInstance { mesh = mesh, transform = transform });
        }

        public void Save(Transform parent, string name, Dictionary<string, Object> stored, Dictionary<Finish, Material> palette)
        {
            var sector = new GameObject(name);
            sector.transform.SetParent(parent, false);
            foreach (var entry in pieces.OrderBy(entry => entry.Key.finish).ThenBy(entry => entry.Key.batch))
            {
                string label = entry.Key.batch.Length == 0 ? entry.Key.finish.ToString() : entry.Key.batch;
                string meshName = name + " - " + label;
                var mesh = new Mesh { name = meshName };
                if (entry.Value.Sum(piece => piece.mesh.vertexCount) > ushort.MaxValue)
                    mesh.indexFormat = IndexFormat.UInt32;
                mesh.CombineMeshes(entry.Value.ToArray());
                var piece = new GameObject(label);
                piece.transform.SetParent(sector.transform, false);
                piece.AddComponent<MeshFilter>().sharedMesh = StorePeripheralAsset(mesh, stored);
                piece.AddComponent<MeshRenderer>().sharedMaterial = palette[entry.Key.finish];
            }
        }

        public void Dispose()
        {
            foreach (Mesh mesh in surfaces) Object.DestroyImmediate(mesh);
            if (treeCrown != null) Object.DestroyImmediate(treeCrown);
        }
    }
}
