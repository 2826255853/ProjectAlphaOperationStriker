using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>A metre-sized box starting at the outlet and extending along its local Z axis.</summary>
internal sealed class ForwardTrapVolume
{
    private const float Tolerance = 0.00001f;
    private Collider[] buffer = new Collider[32];
    private readonly HashSet<Collider> overlaps = new HashSet<Collider>();
    private readonly List<Collider> parts = new List<Collider>();

    public void Collect(Transform outlet, Vector3 size, List<EnemyHealth> results)
    {
        results.Clear();
        if (EnemyHealth.ActiveEnemies.Count == 0) return;
        Physics.SyncTransforms();
        var physics = outlet.gameObject.scene.GetPhysicsScene();
        var half = size * 0.5f + Vector3.one * Tolerance;
        var center = outlet.position + outlet.forward * (size.z * 0.5f);
        int count;
        while ((count = physics.OverlapBox(center, half, buffer, outlet.rotation, Physics.AllLayers,
                   QueryTriggerInteraction.Ignore)) == buffer.Length)
            Array.Resize(ref buffer, buffer.Length * 2);
        for (int i = 0; i < count; i++) overlaps.Add(buffer[i]);
        Array.Clear(buffer, 0, count);
        Quaternion inverse = Quaternion.Inverse(outlet.rotation);
        foreach (EnemyHealth enemy in EnemyHealth.ActiveEnemies)
        {
            if (!enemy || enemy.IsDead || !enemy.IsTargetable || enemy.gameObject.scene != outlet.gameObject.scene) continue;
            var identity = enemy.GetComponentInParent<EnemyInstance>();
            Transform body = identity ? identity.transform : enemy.transform;
            if (Touches(body, center, inverse, half)) results.Add(enemy);
        }
        parts.Clear();
        overlaps.Clear();
    }

    private bool Touches(Transform body, Vector3 center, Quaternion inverse, Vector3 half)
    {
        body.GetComponentsInChildren(false, parts);
        bool hasCollider = false;
        foreach (Collider part in parts)
        {
            if (part.isTrigger || !part.enabled) continue;
            hasCollider = true;
            if (overlaps.Contains(part)) return true;
        }
        Vector3 local = inverse * (body.position - center);
        return !hasCollider && Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y
            && Mathf.Abs(local.z) <= half.z;
    }
}
