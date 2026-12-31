using UnityEngine;

/// <summary>
/// Per-rail ignition flashes on the authored launcher mesh. Flight effects follow the projectile.
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("Tower Defense/Missile Exhaust Fx")]
public sealed class MissileExhaustFx : MonoBehaviour
{
    [Header("Wiring")]
    [Tooltip("Launcher weapon that reports the firing state. Found on this object when empty.")]
    [SerializeField] private MissileLauncherWeapon weapon;
    [Tooltip("Plume roots hung off the pitch pivot, one per rail.")]
    [SerializeField] private Transform[] plumes = new Transform[0];

    [SerializeField, Min(0.01f)] private float flashDuration = 0.12f;

    [Header("Look")]
    [Tooltip("Extra scale multiplier on top of the authored plume scale.")]
    [SerializeField, Min(0f)] private float plumeScale = 1f;
    [Tooltip("Sinusoidal breathing applied on top of the plume scale. 0 freezes the shape.")]
    [SerializeField, Min(0f)] private float flickerAmplitude = 0.12f;
    [SerializeField, Min(0f)] private float flickerHz = 24f;
    [Tooltip("Plume multiplier while the launcher is idle. 0 hides the plumes completely.")]
    [SerializeField, Min(0f)] private float idleScale = 0f;

    private float intensity;
    private float[] flashEnds = new float[0];
    private float previewIntensity = -1f;
    private Vector3[] authoredScales = new Vector3[0];
    private Renderer[][] plumeRenderers = new Renderer[0][];
    private bool cached;

    /// <summary>Current plume strength, 0 = idle, 1 = full burn.</summary>
    public float Intensity => intensity;

    public MissileLauncherWeapon Weapon => weapon;

    public Transform[] Plumes => plumes;

    private void Awake()
    {
        CachePlumes();
        // At rest the plumes are cold: start from the idle look instead of the
        // authored (full burn) scale the prefab is saved with.
        intensity = 0f;
        if (Application.isPlaying) ApplyIntensity(idleScale, false);
    }

    private void OnValidate()
    {
        plumeScale = Mathf.Max(0f, plumeScale);
        flickerAmplitude = Mathf.Max(0f, flickerAmplitude);
        flickerHz = Mathf.Max(0f, flickerHz);
        idleScale = Mathf.Max(0f, idleScale);
        cached = false;
    }

    private void Update()
    {
        if (!cached) CachePlumes();

        if (previewIntensity >= 0f)
        {
            intensity = previewIntensity;
            ApplyIntensity(previewIntensity, false);
            return;
        }

        intensity = idleScale;
        for (int i = 0; i < plumes.Length; i++)
        {
            float remaining = Mathf.Clamp01((flashEnds[i] - Time.time) / flashDuration);
            float strength = Mathf.Lerp(idleScale, 1f, remaining * remaining);
            intensity = Mathf.Max(intensity, strength);
            ApplyRail(i, strength, true);
        }
    }

    public Vector3 FlashRail(int tube, Vector3 fallbackPosition)
    {
        if (!cached) CachePlumes();
        if (tube < 0 || tube >= plumes.Length || plumes[tube] == null) return fallbackPosition;
        flashEnds[tube] = Time.time + flashDuration;
        intensity = 1f;
        ApplyRail(tube, 1f, false);
        foreach (Renderer mesh in plumeRenderers[tube])
            if (mesh != null && mesh.name.Contains("HotGasCore")) return mesh.bounds.center;
        return fallbackPosition;
    }

    /// <summary>
    /// Editor/batch preview hook: forces a plume strength and applies it immediately
    /// (Update does not run in edit mode). Pass a negative value to hand control back
    /// to the weapon state.
    /// </summary>
    public void SetPreviewIntensity(float value)
    {
        if (!cached) CachePlumes();
        previewIntensity = value;
        if (value < 0f) return;
        intensity = Mathf.Max(0f, value);
        ApplyIntensity(value, false);
    }

    /// <summary>Replaces the wired plumes; used by the authoring helper and by tests.</summary>
    public void SetPlumes(Transform[] newPlumes)
    {
        plumes = newPlumes ?? new Transform[0];
        cached = false;
        CachePlumes();
    }

    /// <summary>Replaces the weapon that drives the plumes.</summary>
    public void SetWeapon(MissileLauncherWeapon newWeapon)
    {
        weapon = newWeapon;
    }

    private void CachePlumes()
    {
        cached = true;
        if (weapon == null) weapon = GetComponent<MissileLauncherWeapon>();

        if (plumes == null) plumes = new Transform[0];
        if (authoredScales.Length != plumes.Length) authoredScales = new Vector3[plumes.Length];
        if (flashEnds.Length != plumes.Length) flashEnds = new float[plumes.Length];
        if (plumeRenderers.Length != plumes.Length) plumeRenderers = new Renderer[plumes.Length][];

        for (int i = 0; i < plumes.Length; i++)
        {
            Transform plume = plumes[i];
            if (plume == null)
            {
                authoredScales[i] = Vector3.one;
                plumeRenderers[i] = new Renderer[0];
                continue;
            }

            if (authoredScales[i] == Vector3.zero) authoredScales[i] = plume.localScale;
            plumeRenderers[i] = plume.GetComponentsInChildren<Renderer>(true);
        }
    }

    private void ApplyIntensity(float value, bool flicker)
    {
        if (!cached) CachePlumes();
        for (int i = 0; i < plumes.Length; i++) ApplyRail(i, Mathf.Max(0f, value), flicker);
    }

    private void ApplyRail(int i, float strength, bool flicker)
    {
        Transform plume = plumes[i];
        if (plume == null) return;
        float factor = plumeScale * strength;
        if (flicker && factor > 0f && flickerAmplitude > 0f && flickerHz > 0f)
            factor *= 1f + flickerAmplitude * Mathf.Sin(Time.time * flickerHz * Mathf.PI * 2f + i * 1.7f);
        plume.localScale = authoredScales[i] * factor;
        bool visible = factor > 0.001f;
        foreach (Renderer mesh in plumeRenderers[i])
            if (mesh != null && mesh.enabled != visible) mesh.enabled = visible;
    }
}
