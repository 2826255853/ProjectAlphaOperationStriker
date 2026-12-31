using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static partial class DoubleLayerFacilityAuthoring
{
    // Bake the small fittings into shared meshes. Only the curtain and sill move during play.
    private sealed class ShutterParts
    {
        private readonly Material graphite = Finish("Graphite", 0x202B34, .53f);
        private readonly Material steel = Finish("Steel", 0x647988, .52f);
        private readonly Material edge = Finish("Brushed", 0xA9BCC2, .65f);
        private readonly Material amber = Finish("Safety", 0xFFAD18, .18f);
        private readonly Material ready = Finish("Ready", 0x19FFAB, 0f, 2f);
        private readonly Material locked = Finish("Locked", 0xFF3219, 0f, 2f);
        private readonly Material cooling = Finish("Cooling", 0xFFB211, 0f, 2f);
        private readonly Mesh cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        private readonly Mesh cylinder = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
        private readonly Dictionary<Material, List<CombineInstance>> batches = new();
        private readonly Dictionary<string, (Mesh mesh, Material[] paints)> library = new();

        private static Material Finish(string label, int rgb, float metal, float glow = 0f)
        {
            string path = $"{ShutterFolder}/{label}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat) mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = label };
            Color color = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Metallic", metal);
            mat.SetFloat("_Smoothness", .42f);
            if (glow > 0)
            {
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color.linear * glow);
            }
            if (!AssetDatabase.Contains(mat)) AssetDatabase.CreateAsset(mat, path);
            else EditorUtility.SetDirty(mat);
            return mat;
        }

        private void Add(Material paint, Mesh shape, Vector3 position, Vector3 size, Quaternion rotation)
        {
            if (!batches.TryGetValue(paint, out var items)) batches[paint] = items = new List<CombineInstance>();
            items.Add(new CombineInstance { mesh = shape, transform = Matrix4x4.TRS(position, rotation, size) });
        }

        private void Box(Material paint, float x, float y, float z, float w, float h, float d, float angle = 0) =>
            Add(paint, cube, new Vector3(x, y, z), new Vector3(w, h, d), Quaternion.Euler(0, 0, angle));

        private void Disc(Material paint, float x, float y, float z, float diameter, float depth)
        {
            var size = cylinder.bounds.size;
            Add(paint, cylinder, new Vector3(x, y, z), new Vector3(diameter / size.x, depth / size.y,
                diameter / size.z), Quaternion.Euler(90, 0, 0));
        }

        private MeshFilter Bake(Transform parent, string name, string key, System.Action draw)
        {
            if (!library.TryGetValue(key, out var model))
            {
                draw();
                var groups = new List<CombineInstance>();
                foreach (var pieces in batches.Values)
                {
                    var submesh = new Mesh();
                    submesh.CombineMeshes(pieces.ToArray());
                    groups.Add(new CombineInstance { mesh = submesh });
                }
                string path = $"{ShutterFolder}/{key}.asset";
                Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (!mesh) mesh = new Mesh { name = key };
                mesh.Clear();
                mesh.CombineMeshes(groups.ToArray(), false, false);
                if (!AssetDatabase.Contains(mesh)) AssetDatabase.CreateAsset(mesh, path);
                else EditorUtility.SetDirty(mesh);
                foreach (var group in groups) Object.DestroyImmediate(group.mesh);
                library[key] = model = (mesh, batches.Keys.ToArray());
                batches.Clear();
            }
            var obj = ShutterChild(parent, name).gameObject;
            if (!obj.TryGetComponent(out MeshFilter filter)) filter = obj.AddComponent<MeshFilter>();
            if (!obj.TryGetComponent(out MeshRenderer renderer)) renderer = obj.AddComponent<MeshRenderer>();
            filter.sharedMesh = model.mesh;
            renderer.sharedMaterials = model.paints;
            return filter;
        }

        public void Install(Transform root, float width, float height, bool frontDoor)
        {
            string key = $"{Mathf.RoundToInt(width * 100)}x{Mathf.RoundToInt(height * 100)}";
            float jamb = width * .5f + (frontDoor ? .18f : -.16f);
            float stationX = jamb - .46f;
            float curtainWidth = frontDoor ? width + .42f : width;
            float drumWidth = frontDoor ? 2f * jamb + .56f : width + .24f;
            // Existing jambs own the permanent collision, including the upper-road grid boundary.
            string frameKey = frontDoor ? "Front-" + key : key;
            Bake(root, "Drum and guides", "Tracks-" + frameKey, () => Frame(width, height, jamb, drumWidth));
            var leaf = Bake(root, "Interlocking slats", "Curtain-" + frameKey, () => Slats(curtainWidth, height));
            leaf.gameObject.SetActive(false);
            string railKey = (frontDoor ? "Front-" : "") + Mathf.RoundToInt(width * 100);
            var rail = Bake(root, "Safety edge", "Rail-" + railKey, () => Rail(curtainWidth));
            rail.transform.localPosition = Vector3.up * height;
            var lights = Bake(root, "Status lamps", "Signals-" + frameKey, () => Signals(jamb, height, stationX));
            var outer = Bake(root, "Outside switch", "Station", Station).transform;
            var inner = Bake(root, "Inside switch", "Station", Station).transform;
            outer.localPosition = new Vector3(stationX, 1.58f, -.84f);
            inner.localPosition = new Vector3(stationX, 1.58f, .84f);
            inner.localRotation = Quaternion.Euler(0, 180, 0);
            if (!root.TryGetComponent(out BoxCollider box)) box = root.gameObject.AddComponent<BoxCollider>();
            box.enabled = false;
            box.center = Vector3.up * (height * .5f);
            box.size = new Vector3(width, height, .25f);
            if (!root.TryGetComponent(out FacilityShutter gate)) gate = root.gameObject.AddComponent<FacilityShutter>();
            var so = new SerializedObject(gate);
            void Assign(string field, Object value) => so.FindProperty(field).objectReferenceValue = value;
            Assign("barrier", box);
            Assign("curtain", leaf);
            Assign("bottomRail", rail.transform);
            Assign("outsideSwitch", outer);
            Assign("insideSwitch", inner);
            Assign("signals", lights.GetComponent<MeshRenderer>());
            Assign("readyLight", ready);
            Assign("closedLight", locked);
            Assign("coolingLight", cooling);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private void Frame(float w, float h, float jamb, float drumWidth)
        {
            Box(graphite, 0, h + .34f, 0, drumWidth, .72f, 1.52f);
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * jamb;
                for (int i = -1; i <= 1; i += 2)
                    Box(steel, jamb - .23f, 1.58f + i * .27f, s * .72f, .56f, .105f, .16f);
                Box(graphite, x, h / 2, 0, .34f, h, 1.46f);
                Box(steel, 0, h + .37f, s * .77f, w - .72f, .47f, .075f);
                Box(edge, 0, h + .57f, s * .813f, w - .8f, .035f, .025f);
                Box(amber, 0, h + .15f, s * .816f, w - .8f, .065f, .03f);
                for (int k = -4; k <= 4; k++)
                    Box(graphite, k * w / 10f, h + .37f, s * .82f, .08f, .46f, .035f);
                for (int face = -1; face <= 1; face += 2)
                {
                    float z = face * .76f;
                    Box(steel, x, h / 2, z, .27f, h, .08f);
                    Box(amber, x - s * .125f, h / 2, z * 1.06f, .05f, h, .045f);
                    Box(graphite, x, .34f, z * 1.06f, .35f, .68f, .15f);
                    Box(graphite, x, h + .29f, z, .56f, .85f, .16f);
                    Disc(steel, x, h + .3f, face * .86f, .42f, .07f);
                    Disc(graphite, x, h + .3f, face * .9f, .32f, .06f);
                    Box(graphite, x, h - .45f, z * 1.07f, .28f, .84f, .1f);
                    for (int k = 0; k < 5; k++)
                    {
                        Box(amber, x, .1f + k * .12f, face * .89f, .29f, .058f, .018f, s * 20);
                        Box(graphite, x, 2.04f + k * .42f, face * .812f, .24f, .09f, .035f);
                        Disc(edge, x, 2.04f + k * .42f, face * .84f, .052f, .035f);
                    }
                }
            }
        }

        private void Station()
        {
            Box(graphite, 0, 0, 0, .55f, .95f, .21f);
            Box(amber, 0, 0, -.102f, .5f, .9f, .095f);
            Box(graphite, 0, 0, -.155f, .385f, .72f, .055f);
            Box(amber, 0, .45f, -.08f, .56f, .06f, .36f);
            Disc(steel, 0, -.109f, -.186f, .317f, .045f);
            Disc(graphite, 0, -.109f, -.211f, .267f, .04f);
            // A raised white E above the illuminated pushbutton, readable without a font asset.
            Box(edge, -.055f, .19f, -.195f, .035f, .18f, .02f);
            for (int i = -1; i <= 1; i++) Box(edge, .012f, .19f + .075f * i, -.195f, .11f, .03f, .02f);
            for (int i = -1; i <= 1; i += 2)
            for (int j = -1; j <= 1; j += 2)
                Disc(graphite, .21f * i, .39f * j, -.155f, .037f, .02f);
        }

        private void Signals(float x, float h, float stationX)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                Disc(ready, stationX, 1.471f, s * 1.084f, .22f, .07f);
                for (int i = -1; i <= 1; i += 2)
                {
                    Disc(ready, i * x, h + .3f, s * .945f, .22f, .05f);
                    for (int j = 0; j < 3; j++) Box(ready, i * x, h - .22f - j * .23f, .88f * s, .15f, .17f, .05f);
                }
            }
        }

        private void Slats(float w, float h)
        {
            int rows = Mathf.RoundToInt(h / .265f);
            float pitch = h / rows;
            Box(graphite, 0, h / 2, 0, w - .38f, h, .132f);
            for (int row = 0; row < rows; row++)
            {
                float y = (row + .5f) * pitch;
                Box(steel, 0, y, 0, w - .42f, pitch - .018f, .17f);
                Box(edge, 0, y + pitch * .32f, 0, w - .45f, .023f, .19f);
                Box(graphite, 0, y - pitch * .32f, 0, w - .45f, .023f, .19f);
                for (int s = -1; s <= 1; s += 2)
                    Box(graphite, s * (w / 2 - .39f), y, 0, .23f, pitch - .025f, .205f);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                Box(graphite, 0, h * .53f, .105f * s, 1.85f, 1.22f, .035f);
                for (int i = -1; i <= 1; i += 2)
                {
                    Box(amber, i * (w / 4 + .28f), h * .53f, .105f * s, w / 2 - 1.28f, .17f, .025f);
                    for (int k = 0; k < 2; k++)
                        Box(amber, i * .28f, h * .53f + .22f - .4f * k, .13f * s, .735f, .14f, .032f, 34 * i);
                }
            }
        }

        private void Rail(float w)
        {
            Box(graphite, 0, .15f, 0, w - .36f, .3f, .29f);
            int count = Mathf.FloorToInt((w - .8f) / .42f);
            for (int k = 0; k < count; k++)
                Box(amber, (k - (count - 1) * .5f) * .42f, .15f, 0, .19f, .235f, .305f, -30);
        }
    }
}
