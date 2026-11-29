using UnityEngine;

/// <summary>Slides the Phalanx outriggers and feet into their firing footprint.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(TrapInstance))]
public sealed class PhalanxDeploymentAnimation : MonoBehaviour
{
    [SerializeField] private Transform[] legs = new Transform[4];
    [SerializeField] private Transform[] feet = new Transform[4];
    [SerializeField, Min(0f)] private float legTravel = 0.28f;
    [SerializeField, Min(0f)] private float footTravel = 0.48f;
    [SerializeField, Min(0f)] private float footDrop = 0.045f;

    private TrapInstance trap;
    private Vector3[] legRest;
    private Vector3[] footRest;
    private Vector3[] legDirection;
    private Vector3[] footDirection;
    private Vector3[] localUp;
    private bool holdFolded;

    public bool IsWired
    {
        get
        {
            if (legs == null || feet == null || legs.Length != 4 || feet.Length != 4) return false;
            for (int i = 0; i < 4; i++)
                if (legs[i] == null || feet[i] == null) return false;
            return true;
        }
    }

    private void Awake()
    {
        trap = GetComponent<TrapInstance>();
        CaptureRestPose(legs, out legRest, out legDirection);
        CaptureRestPose(feet, out footRest, out footDirection);
        localUp = new Vector3[feet.Length];
        for (int i = 0; i < feet.Length; i++)
            localUp[i] = feet[i] != null
                ? feet[i].parent.InverseTransformDirection(Vector3.up)
                : Vector3.up;
        ApplyPose(0f);
    }

    private void LateUpdate()
    {
        if (!holdFolded) ApplyPose(trap.DeploymentProgress);
    }

    public void HoldPlacementPose()
    {
        holdFolded = true;
        ApplyPose(0f);
    }

    private void ApplyPose(float progress)
    {
        float legProgress = Ease(Mathf.InverseLerp(0.08f, 0.82f, progress));
        float footProgress = Ease(Mathf.InverseLerp(0.46f, 1f, progress));
        for (int i = 0; i < legs.Length; i++)
        {
            if (legs[i] != null)
                legs[i].localPosition = legRest[i] - legDirection[i] * (legTravel * (1f - legProgress));
            if (feet[i] != null)
                feet[i].localPosition = footRest[i] - footDirection[i] * (footTravel * (1f - footProgress))
                    + localUp[i] * (footDrop * (1f - footProgress));
        }
    }

    private void CaptureRestPose(Transform[] parts, out Vector3[] positions, out Vector3[] directions)
    {
        positions = new Vector3[parts.Length];
        directions = new Vector3[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            Transform part = parts[i];
            if (part == null) continue;
            positions[i] = part.localPosition;
            Vector3 worldRadial = Vector3.ProjectOnPlane(part.position - transform.position, Vector3.up).normalized;
            directions[i] = part.parent.InverseTransformDirection(worldRadial);
        }
    }

    private static float Ease(float value)
    {
        value = Mathf.Clamp01(value);
        return value * value * (3f - 2f * value);
    }
}
