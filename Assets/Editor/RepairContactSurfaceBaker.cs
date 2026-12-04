using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

internal static class RepairContactSurfaceBaker
{
    private const string Path = "Assets/Models/RepairStation/RepairContacts.asset";

    public static RepairContactSurfaces Build(GameObject station)
    {
        var meshes = new HashSet<Mesh>();
        void Collect(GameObject root)
        {
            if (!root) return;
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
                if (filter.sharedMesh) meshes.Add(filter.sharedMesh);
        }

        Collect(station);
        foreach (string guid in AssetDatabase.FindAssets("t:TrapDefinition", new[] { "Assets/Resources", "Assets/TrapDefinitions" }))
        {
            var definition = AssetDatabase.LoadAssetAtPath<TrapDefinition>(AssetDatabase.GUIDToAssetPath(guid));
            if (definition.MountType == TrapMountType.Ground && definition.TrapId != "repair-station") Collect(definition.Prefab);
        }
        // These visual replacements are installed by their runtime branch adapters.
        Collect(Resources.Load<GameObject>("SentryMachineGun"));
        Collect(Resources.Load<GameObject>("PhalanxVisual"));
        Collect(Resources.Load<GameObject>("RG777Visual"));
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Collect(cube);
        Object.DestroyImmediate(cube);
        var library = AssetDatabase.LoadAssetAtPath<RepairContactSurfaces>(Path);
        if (!library)
        {
            library = ScriptableObject.CreateInstance<RepairContactSurfaces>();
            AssetDatabase.CreateAsset(library, Path);
        }
        library.Configure(meshes.OrderBy(m => m.name, System.StringComparer.Ordinal).ThenBy(m => m.vertexCount)
            .Select(Sample).ToArray());
        EditorUtility.SetDirty(library);
        return library;
    }

    private static RepairContactSurfaces.Patch Sample(Mesh mesh)
    {
        // Quantize only for thinning the samples. Every stored point lies on an original triangle.
        using var data = UnityEditor.MeshUtility.AcquireReadOnlyMeshData(mesh);
        var geometry = data[0];
        using var vertices = new NativeArray<Vector3>(geometry.vertexCount, Allocator.Temp);
        geometry.GetVertices(vertices);
        Bounds bounds = mesh.bounds;
        var cells = new Dictionary<Vector3Int, Vector3>();
        void Add(Vector3 p)
        {
            Vector3Int key = new Vector3Int(
                Mathf.RoundToInt(8 * Mathf.InverseLerp(bounds.min.x, bounds.max.x, p.x)),
                Mathf.RoundToInt(8 * Mathf.InverseLerp(bounds.min.y, bounds.max.y, p.y)),
                Mathf.RoundToInt(8 * Mathf.InverseLerp(bounds.min.z, bounds.max.z, p.z)));
            cells.TryAdd(key, p);
        }
        for (int sub = 0; sub < geometry.subMeshCount; sub++)
        {
            var part = geometry.GetSubMesh(sub);
            if (part.topology != MeshTopology.Triangles) continue;
            using var indices = new NativeArray<int>(part.indexCount, Allocator.Temp);
            geometry.GetIndices(indices, sub);
            for (int i = 0; i < indices.Length; i += 3)
            {
                Vector3 a = vertices[indices[i]], b = vertices[indices[i+1]], c = vertices[indices[i+2]];
                Add(a); Add(b); Add(c);
                Add((a+b+c)/3f);
                Add((a+b)*.5f); Add((b+c)*.5f); Add((c+a)*.5f);
            }
        }
        return new RepairContactSurfaces.Patch
        {
            meshName = mesh.name, vertexCount = mesh.vertexCount, bounds = bounds, points = cells.Values.ToArray()
        };
    }
}

