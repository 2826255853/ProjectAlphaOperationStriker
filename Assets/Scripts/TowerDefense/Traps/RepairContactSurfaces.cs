using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Small sets of points on the visible triangle surfaces. No CPU copy of the target FBX is required in a build.</summary>
public sealed class RepairContactSurfaces : ScriptableObject
{
    [Serializable]
    public sealed class Patch
    {
        public string meshName;
        public int vertexCount;
        public Bounds bounds;
        public Vector3[] points;
    }

    [SerializeField] private Patch[] patches;
    private Dictionary<(string, int, Bounds), Vector3[]> index;

    public void Configure(Patch[] values)
    {
        patches = values;
        index = null;
    }

    public Vector3[] PointsFor(Mesh mesh)
    {
        if (index == null)
        {
            index = new Dictionary<(string, int, Bounds), Vector3[]>();
            foreach (var patch in patches)
                index[(patch.meshName, patch.vertexCount, patch.bounds)] = patch.points;
        }
        index.TryGetValue((mesh.name, mesh.vertexCount, mesh.bounds), out var points);
        return points;
    }
}

