using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>BG-08 visuals. Power is supplied by the caller, independent of durability.</summary>
[DisallowMultipleComponent]
public sealed class BarrierGeneratorPresentation : MonoBehaviour
{
    public const float Radius = 8f;
    [SerializeField] private bool powered = true;
    [SerializeField] private Transform stageA, stageB, head, rotor, upperCore;
    [SerializeField] private Transform[] feet, clamps, blades, tips;
    [SerializeField] private Renderer[] surfaces;
    [SerializeField] private Light coreGlow;
    [SerializeField] private Mesh unitSphere;
    [SerializeField] private Material fieldMaterial;

    private TrapInstance trap;
    private Renderer field;
    private MaterialPropertyBlock properties;
    private float charge, opening, age, spin, lastDeployment;
    private bool ghost;
    private static readonly int Emission = Shader.PropertyToID("_EmissionColor");
    private static readonly int Phase = Shader.PropertyToID("_Phase");
    private static readonly int Charge = Shader.PropertyToID("_Charge");

    public bool Powered => powered;
    public float FieldRadius => field != null && field.enabled ? field.transform.localScale.x : 0f;
    public void SetPowered(bool value) => powered = value;

    private void OnEnable()
    {
        if (!Application.isPlaying) return;
        trap = GetComponent<TrapInstance>();
        if (trap) trap.DeploymentStarted += Restart;
        Restart();
    }

    private void OnDisable()
    {
        if (trap) trap.DeploymentStarted -= Restart;
        if (coreGlow) coreGlow.enabled = false;
        ReleaseField();
    }

    private void Restart()
    {
        charge = opening = age = spin = lastDeployment = 0f;
        Pose(0f);
    }

    private void Start()
    {
        // The placement system adds its marker after Instantiate, before the first Update.
        ghost = TryGetComponent<TrapPlacementPreview>(out _);
    }

    private void Update()
    {
        if (ghost) return;
        float progress = trap && trap.Definition ? trap.DeploymentProgress : Mathf.Clamp01(lastDeployment + Time.deltaTime);
        Advance(progress, Time.deltaTime, progress >= 1f && (!trap || trap.IsOperational));
    }

    private static float Ease(float from, float to, float value)
        => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, value));

    private void Advance(float deployment, float dt, bool ready)
    {
        age += dt;
        lastDeployment = deployment;
        float target = powered ? Mathf.InverseLerp(.40f,.75f,deployment) : 0f;
        opening = Mathf.MoveTowards(opening, target, dt / .35f);
        bool emit = powered && ready && (charge > 0f || opening >= 1f);
        charge = Mathf.MoveTowards(charge, emit ? 1f : 0f, dt / (emit ? .65f : .55f));
        spin = (spin + dt * 33f * opening) % 360f;
        Pose(deployment);
    }

    private void Pose(float p)
    {
        if (!head) return;
        float lift = Ease(.15f,.55f,p) + .012f * Ease(.46f,.55f,p) * (1f-Ease(.55f,.64f,p));
        stageA.localPosition = Vector3.down * (.54f * (1f - Ease(.15f,.47f,p)));
        stageB.localPosition = Vector3.down * (1.13f * (1f - Ease(.15f,.51f,p)));
        head.localPosition = Vector3.down * (1.49f * (1f - lift));
        upperCore.localPosition = Vector3.down * (.49f * (1f - Ease(.27f,.6f,p)));
        rotor.localRotation = Quaternion.AngleAxis(spin, Vector3.up);
        for (int i = 0; i < blades.Length; i++)
        {
            float unlock = Ease(0f,.07f,p) * (1f - Ease(.15f,.22f,p));
            clamps[i].localRotation = Quaternion.Euler(-31f * unlock,0,0);
            feet[i].localPosition = Vector3.back * (.102f * (1f-Ease(.045f,.18f,p)));
            blades[i].localRotation = Quaternion.Euler(23f * Ease(0f,1f,opening),0,0);
            tips[i].localPosition = Vector3.down * (.49f * (1f - Ease(.27f,.6f,p)));
        }
        properties ??= new MaterialPropertyBlock();
        float intensity = (2.55f + .23f * Mathf.Sin(age * 2.6f) + 2f * Mathf.Pow(1-charge, 6f))
            * Ease(0f,1f,opening);
        for (int i = 0; i < surfaces.Length; i++)
        {
            float start = .65f + .15f * i / (surfaces.Length - 1);
            properties.SetColor(Emission, Color.white * (intensity * Ease(start,start+.1f,p)));
            surfaces[i].SetPropertyBlock(properties);
        }
        coreGlow.enabled = intensity > .001f && p > .79f;
        coreGlow.intensity = intensity * .9f;
        UpdateField();
    }

    private void UpdateField()
    {
        if (charge <= 0f)
        {
            if (field) field.enabled = false;
            return;
        }
        if (!field)
        {
            // A sibling in world space keeps the effect out of trap bounds and collider queries.
            GameObject shell = new GameObject("BG-08 Field") { hideFlags = HideFlags.DontSave, layer = gameObject.layer };
            SceneManager.MoveGameObjectToScene(shell, gameObject.scene);
            shell.AddComponent<MeshFilter>().sharedMesh = unitSphere;
            field = shell.AddComponent<MeshRenderer>();
            field.sharedMaterial = fieldMaterial;
            field.shadowCastingMode = ShadowCastingMode.Off;
            field.receiveShadows = false;
            field.lightProbeUsage = LightProbeUsage.Off;
            field.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }
        field.enabled = true;
        field.transform.position = transform.position;
        field.transform.localScale = Vector3.one * (Radius * Ease(0f,1f,charge));
        properties.Clear();
        properties.SetFloat(Charge,charge);
        properties.SetFloat(Phase,age);
        field.SetPropertyBlock(properties);
        properties.Clear();
    }

    private void ReleaseField()
    {
        if (!field) return;
        field.enabled = false;
        if (Application.isPlaying && Application.IsPlaying(field.gameObject)) Destroy(field.gameObject);
        else DestroyImmediate(field.gameObject);
        field = null;
    }

#if UNITY_EDITOR
    public void Configure(Transform lower, Transform upper, Transform crown, Transform coil, Transform core,
        Transform[] supports, Transform[] locks, Transform[] petals, Transform[] sleeves, Renderer[] materials, Mesh sphere, Material shell, Light lightSource)
    {
        stageA = lower; stageB = upper; head = crown; rotor = coil; upperCore = core;
        feet = supports; clamps = locks; blades = petals; tips = sleeves; surfaces = materials;
        unitSphere = sphere; fieldMaterial = shell; coreGlow = lightSource;
    }

    public void RestartPreview() => Restart();
    public void AdvancePreview(float elapsed, float dt)
        => Advance(Mathf.Clamp01(elapsed), dt, elapsed >= 1f);
#endif
}

