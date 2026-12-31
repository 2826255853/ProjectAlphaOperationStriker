using UnityEngine;

[DisallowMultipleComponent, RequireComponent(typeof(BoxCollider))]
public sealed class GrappleZone : MonoBehaviour
{
    public const float PerimeterInset = .12f;
    [SerializeField] private Vector3 start = new Vector3(0, .5f, -.5f);
    [SerializeField] private Vector3 end = new Vector3(0, .5f, .5f);
    [SerializeField] private bool perimeter;
    public const float MaxTolerance = .5f;
    [SerializeField, Range(0, MaxTolerance)] private float aimTolerance = .2f;
    [SerializeField, Range(0, 1.5f)] private float minimumPullLift;

    public Vector3 StartPoint => transform.TransformPoint(start);
    public Vector3 EndPoint => transform.TransformPoint(end);
    public bool IsPerimeter => perimeter;
    public float AimTolerance => aimTolerance;
    public float MinimumPullLift => minimumPullLift;

    private void Reset() => FitToBox();

    [ContextMenu("沿碰撞盒顶面设置挂点")]
    public void FitToBox()
    {
        BoxCollider box = GetComponent<BoxCollider>();
        Vector3 size = box.size;
        Vector3 top = box.center + Vector3.up * (size.y * .5f);
        Vector3 half = transform.TransformVector(Vector3.right * size.x).magnitude >
                       transform.TransformVector(Vector3.forward * size.z).magnitude
            ? Vector3.right * (size.x * .5f)
            : Vector3.forward * (size.z * .5f);
        start = top - half;
        end = top + half;
    }

    public Vector3 Anchor(Vector3 hit)
    {
        if (perimeter) return PerimeterAnchor(hit);
        Vector3 a = StartPoint;
        Vector3 line = EndPoint - a;
        float length = line.magnitude;
        if (length < .001f) return a;
        float inset = Mathf.Min(.08f, length * .5f);
        Vector3 direction = line / length;
        return a + direction * Mathf.Clamp(Vector3.Dot(hit - a, direction), inset, length - inset);
    }

    private Vector3 PerimeterAnchor(Vector3 hit)
    {
        BoxCollider box = GetComponent<BoxCollider>();
        if (!box) return transform.position;
        Vector3 local = transform.InverseTransformPoint(hit);
        Vector3 top = box.center + Vector3.up * (box.size.y * .5f);
        Vector3 half = PerimeterHalfExtents(box);
        Vector2 point = new Vector2(local.x - top.x, local.z - top.z);
        float x = Mathf.Clamp(point.x, -half.x, half.x);
        float z = Mathf.Clamp(point.y, -half.z, half.z);
        Vector2 best = new Vector2(x, half.z);
        float bestDistance = (best - point).sqrMagnitude;
        Consider(new Vector2(x, -half.z));
        Consider(new Vector2(-half.x, z));
        Consider(new Vector2(half.x, z));
        return transform.TransformPoint(new Vector3(top.x + best.x, top.y, top.z + best.y));

        void Consider(Vector2 candidate)
        {
            float distance = (candidate - point).sqrMagnitude;
            if (distance >= bestDistance) return;
            best = candidate;
            bestDistance = distance;
        }
    }

    // Inset rectangle in collider-local space, leaving room to stand on the top face.
    private Vector3 PerimeterHalfExtents(BoxCollider box)
    {
        float scaleX = Mathf.Max(Mathf.Abs(transform.lossyScale.x), .0001f);
        float scaleZ = Mathf.Max(Mathf.Abs(transform.lossyScale.z), .0001f);
        return new Vector3(
            Mathf.Max(box.size.x * .5f - PerimeterInset / scaleX, 0f),
            0f,
            Mathf.Max(box.size.z * .5f - PerimeterInset / scaleZ, 0f));
    }

    private void OnDrawGizmosSelected()
    {
        BoxCollider box = GetComponent<BoxCollider>();
        if (!box) return;
        Gizmos.color = Color.cyan;
        if (perimeter)
        {
            Vector3 top = box.center + Vector3.up * (box.size.y * .5f);
            Vector3 half = PerimeterHalfExtents(box);
            Vector3 a = transform.TransformPoint(top + new Vector3(-half.x, 0, -half.z));
            Vector3 b = transform.TransformPoint(top + new Vector3(half.x, 0, -half.z));
            Vector3 c = transform.TransformPoint(top + new Vector3(half.x, 0, half.z));
            Vector3 d = transform.TransformPoint(top + new Vector3(-half.x, 0, half.z));
            Gizmos.DrawLine(a, b);
            Gizmos.DrawLine(b, c);
            Gizmos.DrawLine(c, d);
            Gizmos.DrawLine(d, a);
        }
        else
        {
            Gizmos.DrawLine(StartPoint, EndPoint);
            Vector3 center = (StartPoint + EndPoint) * .5f;
            Gizmos.DrawWireSphere(center, .08f);
            Gizmos.DrawLine(center, center + Vector3.up * 1.8f);
        }
        Gizmos.color = new Color(0, 1, 1, .4f);
        Matrix4x4 previous = Gizmos.matrix;
        Gizmos.matrix = transform.localToWorldMatrix;
        Vector3 scale = transform.lossyScale;
        Vector3 padding = new Vector3(1f / Mathf.Abs(scale.x), 1f / Mathf.Abs(scale.y), 1f / Mathf.Abs(scale.z));
        Gizmos.DrawWireCube(box.center, box.size + padding * (2 * aimTolerance));
        Gizmos.matrix = previous;
    }
}
