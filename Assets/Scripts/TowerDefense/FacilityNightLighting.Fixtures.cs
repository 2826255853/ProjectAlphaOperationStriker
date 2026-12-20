using System.Collections.Generic;
using AlphaStriker.Cinematics;
using UnityEngine;
using UnityEngine.Rendering;

public sealed partial class FacilityNightLighting
{
    private const float GuideHour = 16.5f;
    private enum Circuit { Mains, BatteryBacked, Standby }
    private readonly Dictionary<Material, List<CombineInstance>> batches = new();
    private Mesh cube, cylinder, cone;
    private Material steel, casing, warm, guide, cyan, orange, window;
    private Light afterThunderWarning;
    private bool afterThunderWarningOverride;
    private readonly List<(Renderer renderer, Material original)> sharedLensMaterials = new();

    private Material Surface(string label, Color color, float metal = 0f, float smoothness = .32f)
    {
        var surface = Own(new Material(litShader) { name = label, color = color });
        surface.SetFloat("_Metallic", metal);
        surface.SetFloat("_Smoothness", smoothness);
        return surface;
    }

    private Material Lens(string label, Color color, float power, float hour, Circuit circuit = Circuit.Mains)
    {
        var surface = Surface(label, color * .35f);
        surface.EnableKeyword("_EMISSION");
        emitters.Add((surface, color.linear * power, hour, circuit));
        return surface;
    }

    private void Part(Material material, Vector3 center, Vector3 size, Quaternion rotation, Mesh mesh)
    {
        if (!batches.TryGetValue(material, out var pieces))
            batches.Add(material, pieces = new List<CombineInstance>());
        pieces.Add(new CombineInstance { mesh = mesh, transform = Matrix4x4.TRS(center, rotation, size) });
    }

    private void Box(Material material, Vector3 center, float width, float height, float depth) =>
        Part(material, center, new Vector3(width, height, depth), Quaternion.identity, cube);

    private void Round(Material material, Vector3 center, float width, float height) =>
        Part(material, center, new Vector3(width, height * .5f, width), Quaternion.identity, cylinder);

    private Transform Draw(string label, Mesh mesh, Material material)
    {
        var item = new GameObject(label);
        item.transform.SetParent(rig, false);
        item.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = item.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        return item.transform;
    }

    private Light Lamp(string label, Vector3 position, Color color, float power, float range, float hour,
        float angle = 0f, Circuit circuit = Circuit.Mains)
    {
        var lamp = new GameObject(label).AddComponent<Light>();
        lamp.transform.SetParent(rig, false);
        lamp.transform.position = position;
        lamp.type = angle > 0f ? LightType.Spot : LightType.Point;
        lamp.color = color;
        lamp.range = range;
        if (angle > 0f)
        {
            lamp.spotAngle = angle;
            lamp.innerSpotAngle = angle * .56f;
        }
        lamp.shadows = LightShadows.None;
        lamps.Add((lamp, power, hour, circuit));
        return lamp;
    }

    private void BuildFixtures()
    {
        cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        cylinder = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
        cone = CreateShaft();
        steel = Surface("Galvanized fittings", new Color(.53f, .58f, .63f), .64f, .63f);
        casing = Surface("Painted steel", new Color(.22f, .26f, .31f), .36f, .46f);
        warm = Lens("Work lights", Factory, 3.8f, 17.55f);
        guide = Lens("Amber guides", Amber, 2.1f, GuideHour, Circuit.BatteryBacked);
        cyan = Lens("Core energy", Energy, 1.1f, 17.1f);
        orange = Lens("Rotary lamps", Warning, 4f, 17f, Circuit.BatteryBacked);
        red = Surface("Obstruction lights", Color.red);
        red.EnableKeyword("_EMISSION");
        window = Lens("Factory glazing", Factory, .76f, 17.9f);

        var backup = Lens("Emergency strips", Warning, 3f, 0f, Circuit.Standby);
        foreach (var lamp in interior)
        {
            var position = lamp.transform.position;
            Box(casing, position + Vector3.up * .37f, 1.92f, .36f, .57f);
            Box(warm, position + Vector3.up * .16f, 1.71f, .08f, .45f);
            Box(backup, position + new Vector3(-.91f, .16f, 0), .09f, .08f, .45f);
            Box(backup, position + new Vector3(.91f, .16f, 0), .09f, .08f, .45f);
            Lamp("Emergency lighting", position, Warning, 15f, 10f, 0f, circuit: Circuit.Standby);
        }
        ConnectExistingFixtures();
        ConnectAfterThunderFixtures();
        BuildYard();
        BuildSkyline();
        foreach (var (material, parts) in batches)
        {
            var mesh = Own(new Mesh { name = material.name });
            mesh.CombineMeshes(parts.ToArray());
            Draw(mesh.name, mesh, material);
        }
        batches.Clear();
    }

    private void ConnectAfterThunderFixtures()
    {
        foreach (var root in gameObject.scene.GetRootGameObjects())
        {
            if (!root.TryGetComponent<AfterThunderScenery>(out var scenery)) continue;
            foreach (var item in scenery.items)
            {
                if (!item.target) continue;
                switch (item.slot)
                {
                    case AfterThunderScenery.Slot.PendantPivot:
                        var pendant = Lamp("Pendant work light", item.target.TransformPoint(new Vector3(0,-1.54f,0)),
                            Factory, 18f, 7f, 17.55f, 108f);
                        pendant.transform.forward = Vector3.down;
                        pendant.transform.SetParent(item.target, true);
                        Own(pendant.gameObject);
                        ConnectSharedLens(item.target.Find("Diffuser")?.GetComponent<MeshRenderer>(), Factory, .85f,
                            17.55f, Circuit.Mains);
                        break;
                    case AfterThunderScenery.Slot.LoadingBay:
                        foreach (var renderer in item.target.GetComponentsInChildren<MeshRenderer>())
                            if (renderer.name == "Safety lens")
                                ConnectSharedLens(renderer, Amber, 1.45f, GuideHour, Circuit.BatteryBacked);
                        break;
                    case AfterThunderScenery.Slot.Facade:
                        foreach (var renderer in item.target.GetComponentsInChildren<MeshRenderer>())
                            if (renderer.name == "Marker")
                                ConnectSharedLens(renderer, Color.red, 2.4f, 17f, Circuit.BatteryBacked);
                        break;
                    case AfterThunderScenery.Slot.WarningBeacon:
                        var pivot = item.target.Find("Sweep pivot");
                        if (!pivot || afterThunderWarning) break;
                        afterThunderWarning = Lamp("Loading warning sweep", pivot.position, Warning, 49f, 17f,
                            17f, 54f, Circuit.BatteryBacked);
                        afterThunderWarning.transform.SetParent(pivot, true);
                        Own(afterThunderWarning.gameObject);
                        ConnectSharedLens(item.target.Find("Beacon lens")?.GetComponent<MeshRenderer>(), Warning,
                            3.1f, 17f, Circuit.BatteryBacked);
                        break;
                }
            }
        }
    }

    private void ConnectSharedLens(Renderer renderer, Color color, float strength, float hour, Circuit circuit)
    {
        if (!renderer || !renderer.sharedMaterial || !renderer.sharedMaterial.HasProperty("_EmissionColor")) return;
        var original = renderer.sharedMaterial;
        var powered = Own(new Material(original));
        renderer.sharedMaterial = powered;
        sharedLensMaterials.Add((renderer, original));
        emitters.Add((powered, color.linear * strength, hour, circuit));
    }

    internal void SampleAfterThunderWarning(float yaw, float intensity)
    {
        if (rig == null) SetHour(12f);
        if (!afterThunderWarning) return;
        afterThunderWarningOverride = true;
        afterThunderWarning.transform.localRotation = Quaternion.Euler(8f, yaw, 0f);
        SetAfterThunderWarningPower(intensity);
    }

    internal void ReleaseAfterThunderWarning()
    {
        afterThunderWarningOverride = false;
        UpdateAfterThunderWarning();
    }

    private void UpdateAfterThunderWarning()
    {
        if (!afterThunderWarning || afterThunderWarningOverride) return;
        afterThunderWarning.transform.localRotation = Quaternion.Euler(22f, 150f * Time.time, 0f);
        SetAfterThunderWarningPower(49f * FixturePower(lastLightingHour, 17f, Circuit.BatteryBacked));
    }

    private void SetAfterThunderWarningPower(float intensity)
    {
        afterThunderWarning.intensity = intensity;
        afterThunderWarning.enabled = intensity > 0f;
    }

    private void ConnectExistingFixtures()
    {
        var streetLens = Lens("Street lamps", Amber, 2.1f, GuideHour);
        foreach (var node in FindObjectsByType<MapForgeObjectProperties>(FindObjectsInactive.Include))
        {
            if (node.gameObject.scene != gameObject.scene) continue;
            string id = node.objectId;
            if (string.IsNullOrEmpty(id)) continue;
            bool stairs = id.StartsWith("stair-") || id.StartsWith("wing-stair-");
            bool street = id.Contains("-lamp-head-") || id.Contains("-light-head-");
            bool core = id == "energy-core" || id == "core-glow-ring";
            bool glazing = id.Contains("-district-window-");
            bool metal = id.Contains("-rail-") || id.EndsWith("-ramp-deck");
            if (!(stairs || street || core || glazing || metal)) continue;
            var renderer = node.GetComponentInChildren<MeshRenderer>(true);
            if (renderer == null) continue;
            Bounds bounds = renderer.bounds;
            Vector3 center = bounds.center;
            if (stairs && (id.Contains("-lower-") || id.Contains("-upper-")) &&
                bounds.size.x > 2f && bounds.size.z < .5f)
            {
                float edge = id.Contains("-lower-") ? bounds.min.z + .042f : bounds.max.z - .042f;
                foreach (float side in new[] { -1f, 1f })
                    Box(guide, new Vector3(center.x + side * (bounds.extents.x - .24f), bounds.max.y + .008f, edge),
                        .39f, .016f, .052f);
            }
            if (street)
            {
                var underside = new Vector3(center.x, bounds.min.y, center.z);
                Box(streetLens, underside, bounds.size.x * .84f, .045f, .32f);
                Lamp("Street light", underside + Vector3.down * .2f, Amber, 76f, 13f, GuideHour, 108f)
                    .transform.forward = Vector3.down;
            }
            if (core || glazing)
                replacements.Add((renderer, renderer.sharedMaterial, core ? cyan : window));
            if (metal && renderer.sharedMaterial.HasProperty("_Metallic"))
            {
                var finish = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(finish);
                finish.SetFloat("_Metallic", .42f);
                finish.SetFloat("_Smoothness", id.EndsWith("-ramp-deck") ? .345f : .55f);
                renderer.SetPropertyBlock(finish);
            }
        }
    }

    private void BuildYard()
    {
        foreach (int x in new[] { -24, 0, 24 })
        {
            float edge = x == 0 ? 7.83f : 3.83f;
            foreach (int sign in new[] { -1, 1 })
            {
                for (int z = -99; z <= -33; z += 6)
                    Box(guide, new Vector3(x + sign * edge, .025f, z), .12f, .05f, .91f);
                Beacon(new Vector3(x + sign * 6.55f, .9f, -103.5f));
            }
            WallLamp(new Vector3(x, 6.06f, -30.35f), Vector3.back);
        }
        foreach (int side in new[] { -1, 1 })
        {
            for (int z = -86; z <= -50; z += 12)
            {
                bool middle = side == -1 ? z == -74 : z == -50;
                float target = middle ? 0f : side * 24f;
                Mast(new Vector3(side * 16.95f, 0, z), new Vector3(target, 0, z + 3f));
            }
            Mast(new Vector3(side * 34f, 0f, 97f), new Vector3(side * 27f, 3f, 91f));
            Mast(new Vector3(side * 35f, 0f, 72f), new Vector3(side * 27f, 6.4f, 68f));
            WallLamp(new Vector3(side * 27f, 12.36f, 56.41f), Vector3.forward);
            WallLamp(new Vector3(side * 35.95f, 5.91f, -18f), Vector3.right * side);
            Beacon(new Vector3(side * 20.7f, 3.53f, 123.5f));
            Beacon(new Vector3(side * 119.5f, 5.76f, -18f));
            Beacon(new Vector3(side * 61.1f, 5.86f, -18f));
            Obstruction(new Vector3(side * 33.3f, 12.84f, 55.6f));
            Obstruction(new Vector3(side * 147f, 17f, 18f));
            for (int z = 74; z <= 108; z += 5)
            foreach (int sign in new[] { -1, 1 })
                Box(guide, new Vector3(side * 27f + sign * 5.38f, (110 - z) * .16f + .058f, z), .13f, .08f, .42f);

            Lamp("Stairwell", new Vector3(side * 14.5f, 6.8f, 24f), Factory, 37f, 10f, 17f);
            var flood = new Vector3(side * 6.6f, 7.94f, -26.95f);
            Box(casing, flood, .72f, .5f, .47f);
            Box(cyan, flood + Vector3.forward * .24f, .61f, .39f, .036f);
            Lamp("Core flood", flood + Vector3.forward * .35f, Energy, 174f, 19f, 17.1f, 68f)
                .transform.LookAt(new Vector3(0f, 7.4f, -18f));
        }
        Lamp("Core radiance", new Vector3(0, 9.1f, -18f), Energy, 49f, 13f, 17.1f);
        halos.Add((new Vector3(0, 8.7f, -18), 5.6f, 1.62f, Glow.Core));
    }

    private void WallLamp(Vector3 position, Vector3 outward)
    {
        var facing = Quaternion.LookRotation(outward);
        Part(casing, position, new Vector3(2.2f, .32f, .83f), facing, cube);
        Part(warm, position + Vector3.down * .16f, new Vector3(1.9f, .085f, .61f), facing, cube);
        halos.Add((position, 2f, .55f, Glow.Work));
        Lamp("Loading door", position + Vector3.down * .33f + outward * .71f, Factory, 69f, 13f, 17.55f, 116f)
            .transform.forward = Vector3.down;
    }

    private void Beacon(Vector3 mount)
    {
        Round(casing, mount + Vector3.up * .18f, .42f, .36f);
        Round(orange, mount + Vector3.up * .55f, .34f, .4f);
        Round(steel, mount + Vector3.up * .78f, .39f, .06f);
        halos.Add((mount + Vector3.up * .55f, 1.96f, .24f, Glow.Warning));
        beacons.Add(Lamp("Rotating warning", mount + Vector3.up * .55f, Warning, 49f, 12f, 17f, 56f,
            Circuit.BatteryBacked));
    }

    private void Obstruction(Vector3 mount)
    {
        Round(steel, mount + Vector3.up * .32f, .21f, .64f);
        Round(red, mount + Vector3.up * .81f, .38f, .38f);
        halos.Add((mount + Vector3.up * .81f, 1.7f, .27f, Glow.Aviation));
    }

    private void Mast(Vector3 foot, Vector3 target)
    {
        const float height = 15f;
        var top = foot + Vector3.up * height;
        Round(casing, foot + Vector3.up * .52f, .76f, 1.04f);
        Round(steel, foot + Vector3.up * (height * .5f), .29f, height);
        Round(casing, top, .54f, .84f);
        Obstruction(top + Vector3.up * .42f);
        var aim = Quaternion.LookRotation(target - top);
        var head = top + aim * Vector3.forward * .72f;
        Part(casing, head, new Vector3(2.22f, 1.07f, .78f), aim, cube);
        var glass = head + aim * Vector3.forward * .41f;
        halos.Add((glass, 3.1f, .54f, Glow.Work));
        for (int i = -1; i <= 1; i++)
            Part(warm, glass + aim * Vector3.right * (i * .7f), new Vector3(.62f, .88f, .06f), aim, cube);

        var lamp = Lamp("Yard searchlight", glass, Factory, 620f, 34f, 17.55f, 43f);
        lamp.transform.rotation = aim;
        float length = Vector3.Distance(glass, target) * 1.06f;
        float radius = length * Mathf.Tan(.5f * lamp.spotAngle * Mathf.Deg2Rad);
        var shaft = Draw("Light shaft", cone, beam);
        nightEffects.Add(shaft.GetComponent<Renderer>());
        shaft.SetPositionAndRotation(glass, aim);
        shaft.localScale = new Vector3(radius, radius, length);
    }
}
