using UnityEngine;

/// <summary>Moves the four outrigger shoes and the cooling head through the placement interval.</summary>
[DisallowMultipleComponent]
public sealed class RepairStationDeployment : MonoBehaviour
{
    [SerializeField] private Transform[] shoes;
    [SerializeField] private Transform coolingHead;
    private Vector3[] openShoes;
    private Vector3 openHead;
    private TrapInstance trap;
    private bool deploying;

    private void OnEnable()
    {
        trap = GetComponent<TrapInstance>();
        if (!trap) return;
        trap.DeploymentStarted += BeginDeployment;
        if (trap.DeploymentProgress < 1f) BeginDeployment();
    }

    private void OnDisable()
    {
        if (trap) trap.DeploymentStarted -= BeginDeployment;
        if (deploying) Apply(1f);
        deploying = false;
    }

    private void BeginDeployment()
    {
        deploying = true;
        Apply(trap.DeploymentProgress);
    }

    private void Update()
    {
        if (!deploying) return;
        float progress = trap.DeploymentProgress;
        Apply(progress);
        deploying = progress < 1f;
    }

    public void Configure(Transform[] supports, Transform head)
    {
        shoes = supports;
        coolingHead = head;
        openShoes = null;
    }

    public void Apply(float progress)
    {
        if (!coolingHead || shoes == null) return;
        if (openShoes == null)
        {
            openHead = coolingHead.localPosition;
            openShoes = new Vector3[shoes.Length];
            for (int i = 0; i < shoes.Length; i++) openShoes[i] = shoes[i].localPosition;
        }
        for (int i = 0; i < shoes.Length; i++)
        {
            Vector3 radial = Vector3.ProjectOnPlane(openShoes[i], Vector3.up).normalized;
            float travel = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp((i % 2) * .12f, .55f, progress));
            shoes[i].localPosition = openShoes[i] - radial * (.16f * (1f - travel));
        }
        float lift = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.35f, .94f, progress));
        coolingHead.localPosition = openHead - Vector3.up * (.21f * (1f - lift));
    }
}
