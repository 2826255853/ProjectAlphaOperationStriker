using UnityEngine;

internal static class TrapGroundCollision
{
    internal static bool TryGetBody(TrapInstance trap, out BoxCollider body)
    {
        body = null;
        return trap != null && !trap.IsDestroyed && TrapInstance.HasGroundBody(trap.Definition)
            && trap.TryGetComponent(out body) && body.enabled && !body.isTrigger;
    }

    internal static Vector3 Contact(TrapInstance trap, Vector3 from)
    {
        if (!TryGetBody(trap, out BoxCollider body)) return trap.transform.position;
        Transform frame = body.transform;
        Vector3 point = frame.InverseTransformPoint(from);
        point.y = body.center.y;
        Vector3 contact = frame.TransformPoint(new Bounds(body.center, body.size).ClosestPoint(point));
        contact.y = trap.transform.position.y;
        return contact;
    }

    internal static float LimitStep(Vector3 position, Vector3 direction, float distance, Collider enemyBody)
    {
        if (TrapInstance.ActiveTraps.Count == 0) return distance;
        Vector3 extents = enemyBody != null ? enemyBody.bounds.extents : Vector3.zero;
        float radius = Mathf.Max(extents.x, extents.z);
        if (enemyBody is BoxCollider enemyBox)
        {
            // Keep clearance for a long body while it turns.
            Vector3 halfSize = Vector3.Scale(enemyBox.size * 0.5f, enemyBox.transform.lossyScale);
            radius = new Vector2(halfSize.x, halfSize.z).magnitude;
        }
        position.y += extents.y;
        foreach (TrapInstance trap in TrapInstance.ActiveTraps)
        {
            if (!TryGetBody(trap, out BoxCollider body)) continue;
            Transform frame = body.transform;
            Vector3 scale = frame.lossyScale;
            // Sweep against the oriented body because path followers write transforms directly.
            Bounds obstacle = new Bounds(body.center, body.size);
            obstacle.Expand(2f * new Vector3(radius / Mathf.Abs(scale.x),
                extents.y / Mathf.Abs(scale.y), radius / Mathf.Abs(scale.z)));
            Vector3 start = frame.InverseTransformPoint(position);
            Vector3 localDirection = frame.InverseTransformVector(direction);
            if (obstacle.Contains(start))
            {
                // Let a unit already touching the clearance margin leave through its nearest side.
                Vector3 offset = start - obstacle.center;
                float xClearance = obstacle.extents.x - Mathf.Abs(offset.x);
                float zClearance = obstacle.extents.z - Mathf.Abs(offset.z);
                bool movesDeeper = xClearance < zClearance
                    ? offset.x * localDirection.x < 0f : offset.z * localDirection.z < 0f;
                if (movesDeeper) return 0f;
                continue;
            }
            if (obstacle.IntersectRay(new Ray(start, localDirection), out float hit))
                distance = Mathf.Min(distance, Mathf.Max(0f, hit / localDirection.magnitude - 0.01f));
        }
        return distance;
    }
}
