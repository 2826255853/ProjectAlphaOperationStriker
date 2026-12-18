using UnityEngine;

[DisallowMultipleComponent, RequireComponent(typeof(BoxCollider))]
public sealed class GrappleZone : MonoBehaviour
{
    [SerializeField] private Vector3 start = new Vector3(0, .5f, -.5f);
    [SerializeField] private Vector3 end = new Vector3(0, .5f, .5f);
    public const float MaxTolerance = .5f;
    [SerializeField, Range(0, MaxTolerance)] private float aimTolerance = .2f;
    [SerializeField, Range(0, 1.5f)] private float minimumPullLift;

    public Vector3 StartPoint => transform.TransformPoint(start);
    public Vector3 EndPoint => transform.TransformPoint(end);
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
        Vector3 a = StartPoint;
        Vector3 line = EndPoint - a;
        float length = line.magnitude;
        if (length < .001f) return a;
        float inset = Mathf.Min(.08f, length * .5f);
        Vector3 direction = line / length;
        return a + direction * Mathf.Clamp(Vector3.Dot(hit - a, direction), inset, length - inset);
    }

    private void OnDrawGizmosSelected()
    {
        BoxCollider box = GetComponent<BoxCollider>();
        if (!box) return;
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(StartPoint, EndPoint);
        Vector3 center = (StartPoint + EndPoint) * .5f;
        Gizmos.DrawWireSphere(center, .08f);
        Gizmos.DrawLine(center, center + Vector3.up * 1.8f);
        Gizmos.color = new Color(0, 1, 1, .4f);
        Matrix4x4 previous = Gizmos.matrix;
        Gizmos.matrix = transform.localToWorldMatrix;
        Vector3 scale = transform.lossyScale;
        Vector3 padding = new Vector3(1f / Mathf.Abs(scale.x), 1f / Mathf.Abs(scale.y), 1f / Mathf.Abs(scale.z));
        Gizmos.DrawWireCube(box.center, box.size + padding * (2 * aimTolerance));
        Gizmos.matrix = previous;
    }
}
