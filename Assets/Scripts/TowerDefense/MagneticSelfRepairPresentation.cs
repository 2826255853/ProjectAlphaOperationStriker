using UnityEngine;

/// <summary>Mechanical pose, field effects and spatial audio for the MR-08 art prefab.</summary>
[DisallowMultipleComponent]
public sealed class MagneticSelfRepairPresentation : MonoBehaviour
{
    [SerializeField] private Transform spindle;
    [SerializeField] private Transform[] banks;
    [SerializeField] private Transform[] terminals;
    [SerializeField] private RepairStationArm[] serviceArms = System.Array.Empty<RepairStationArm>();
    [SerializeField] private Material weldMaterial;
    [SerializeField] private Renderer coreGlass;
    [SerializeField] private int glassSlot;
    [SerializeField] private LineRenderer pulseCore, pulseBloom, pulseFork, corona;
    [SerializeField] private LineRenderer[] repairStreams;
    [SerializeField] private AudioSource bed, transients;
    [SerializeField] private AudioClip idleClip, deployClip, pulseClip, repairClip;

    private const float PulseDuration = .4f;
    [SerializeField, HideInInspector] private Vector3[] bankRest;
    [SerializeField, HideInInspector] private Quaternion[] bankRotation;
    [SerializeField, HideInInspector] private Vector3 spindleRest;
    private Vector3 destination;
    private float deployAge = 1f, pulseAge = PulseDuration, repairAge, fieldTime;
    private bool repairing, started, suspended;
    private bool armRestCaptured;
    private float armExtension;
    private int outlet, shot;
    private MaterialPropertyBlock glassProperties;
    private static readonly int Emission = Shader.PropertyToID("_EmissionColor");
    private static readonly int GlassTint = Shader.PropertyToID("_BaseColor");

    private void Start()
    {
        started = true;
        if (!GetComponentInParent<TrapPlacementPreview>()) PlayDeployment();
        else HoldPlacementPose();
    }

    private void OnEnable()
    {
        if (started && !suspended) PlayDeployment();
    }

    private void OnDisable()
    {
        StopSound();
        if (bankRest == null) return;
        repairing = false;
        ParkArms();
        pulseAge = PulseDuration;
        Draw(0f, 0f);
    }

    private void StopSound()
    {
        bed.Stop();
        transients.Stop();
    }

    private void UseBed(AudioClip clip, float volume)
    {
        if (bed.clip != clip) { bed.Stop(); bed.clip = clip; }
        bed.volume = volume;
        if (Application.isPlaying && isActiveAndEnabled && !bed.isPlaying) bed.Play();
    }

    /// <summary>Folded, silent placement ghost.</summary>
    public void HoldPlacementPose()
    {
        suspended = true;
        repairing = false;
        ParkArms();
        deployAge = 0f;
        pulseAge = PulseDuration;
        StopSound();
        coreGlass.SetPropertyBlock(null, glassSlot);
        pulseCore.transform.parent.gameObject.SetActive(false);
        Draw(0f, 0f);
    }

    public void PlayDeployment()
    {
        suspended = repairing = false;
        ParkArms();
        pulseCore.transform.parent.gameObject.SetActive(true);
        deployAge = repairAge = fieldTime = 0f;
        pulseAge = PulseDuration;
        UseBed(idleClip, .17f);
        if (Application.isPlaying) transients.PlayOneShot(deployClip, .76f);
        Draw(0f, 0f);
    }

    /// <summary>Display a discharge from the nearest terminal to the given world-space impact.</summary>
    public void PlayPulse(Vector3 worldImpact)
    {
        if (suspended) return;
        SetRepairing(false);
        destination = worldImpact;
        outlet = 0;
        for (int i = 1; i < terminals.Length; i++)
            if ((terminals[i].position - worldImpact).sqrMagnitude <
                (terminals[outlet].position - worldImpact).sqrMagnitude) outlet = i;
        shot++;
        pulseAge = 0f;
        if (Application.isPlaying) transients.PlayOneShot(pulseClip, .83f);
        Draw(deployAge, 0f);
    }

    public void SetRepairing(bool active)
    {
        if (suspended || repairing == active) return;
        repairing = active;
        if (active) pulseAge = PulseDuration;
        if (active && armExtension == 0f) repairAge = 0f;
        UseBed(active ? repairClip : idleClip, active ? .46f : .17f);
        Draw(deployAge, pulseAge);
    }

    private void Update() => Advance(Time.deltaTime);

    // The same scaled-time sampling is used for real-time playback and editor scrubbing.
    public void Advance(float deltaTime)
    {
        if (suspended || deltaTime <= 0f) return;
        fieldTime += deltaTime;
        deployAge = Mathf.Min(1f, deployAge + deltaTime);
        pulseAge = Mathf.Min(PulseDuration, pulseAge + deltaTime);
        if (repairing) repairAge += deltaTime;
        armExtension = Mathf.MoveTowards(armExtension, repairing ? 1f : 0f, deltaTime / .68f);
        Draw(deployAge, pulseAge);
    }

    private void ParkArms()
    {
        armExtension = 0f;
        if (armRestCaptured)
            foreach (var arm in serviceArms) arm.Stop();
    }

    private void PoseArms()
    {
        if (armExtension == 0f)
        {
            if (armRestCaptured)
            {
                ParkArms();
                armRestCaptured = false;
            }
            return;
        }

        float blend = Mathf.SmoothStep(0f, 1f, armExtension);
        for (int i = 0; i < serviceArms.Length; i++)
        {
            var arm = serviceArms[i];
            if (!armRestCaptured) arm.CaptureRest();
            // Follow the height of the moving spindle while tracing a short seam on its crown.
            Vector3 radial = arm.yaw.localPosition;
            radial.y = 0f;
            float sweep = 9f * Mathf.Sin(repairAge * 3.5f + i * Mathf.PI * .5f);
            Vector3 seam = Quaternion.Euler(0f, sweep, 0f) * radial.normalized * .39f;
            seam.y = 2.211f + spindle.localPosition.y - spindleRest.y;
            arm.BindContact(transform, seam);
            arm.Work(blend, repairing && armExtension == 1f, repairAge + i * .13f, transform.up, weldMaterial);
        }
        armRestCaptured = true;
    }

    private void Draw(float deployment, float pulse)
    {
        float lift = Mathf.SmoothStep(0f, 1f, deployment);
        bool striking = !suspended && pulseAge < PulseDuration;
        float strike = striking ? Mathf.Sin(Mathf.PI * Mathf.Pow(pulse / PulseDuration, .72f)) : 0f;
        float circulation = repairing ? Mathf.SmoothStep(0f, 1f, repairAge * 5f) : 0f;
        if (!suspended)
        {
            if (glassProperties == null) glassProperties = new MaterialPropertyBlock();
            coreGlass.GetPropertyBlock(glassProperties, glassSlot);
            glassProperties.SetColor(GlassTint, Color.Lerp(new Color(.12f,.28f,.34f), new Color(.14f,.34f,.24f), circulation));
            Color light = Color.Lerp(new Color(.13f, .51f, .72f), new Color(.18f, .78f, .41f), circulation);
            float intensity = .72f + .28f * lift + .12f * Mathf.Sin(fieldTime * 2.6f) + 2.3f * strike;
            glassProperties.SetColor(Emission, light * intensity);
            coreGlass.SetPropertyBlock(glassProperties, glassSlot);
        }
        spindle.localPosition = spindleRest + Vector3.up *
            (-.32f * (1f - lift) + .10f * strike - .09f * circulation);
        spindle.localRotation = Quaternion.Euler(0f, 20f * lift + 14f * strike +
            (repairing ? 7f * Mathf.Sin(repairAge * 3f) * circulation : 0f), 0f);
        for (int i = 0; i < banks.Length; i++)
        {
            Vector3 radial = bankRotation[i] * Vector3.forward;
            float arrival = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(deployment * 1.28f - i * .09f));
            banks[i].localPosition = bankRest[i] + radial * (.16f * strike - .043f * circulation)
                - Vector3.up * ((1f - arrival) * .18f);
            banks[i].localRotation = bankRotation[i] * Quaternion.Euler(
                -12f * strike + 4f * circulation + (1f - arrival) * 7f, 0f, 0f);
        }

        PoseArms();
        bool showArc = striking && pulse < .235f;
        pulseCore.enabled = pulseBloom.enabled = pulseFork.enabled = showArc;
        if (showArc) DrawBolt(pulse);
        for (int i = 0; i < repairStreams.Length; i++)
        {
            var line = repairStreams[i];
            line.enabled = repairing && !suspended;
            if (line.enabled) DrawReturn(line, i, circulation);
        }
        corona.enabled = striking || repairing;
        if (!corona.enabled) return;
        float step = striking ? pulse / PulseDuration : Mathf.Repeat(repairAge * .83f, 1f);
        float radius = striking ? Mathf.Lerp(1.05f, 2.48f, step) : Mathf.Lerp(.75f, .38f, step);
        float height = striking ? Mathf.Lerp(1.53f, 1.03f, step) : Mathf.Lerp(.77f, 2.13f, step);
        Color color = striking ? new Color(.28f,.68f,1f) : new Color(.15f,1f,.58f);
        color.a = (striking ? .82f : .76f) * Mathf.Sin(Mathf.PI * Mathf.Clamp(step,.03f,.97f));
        corona.startColor = corona.endColor = color;
        corona.widthMultiplier = striking ? Mathf.Lerp(.054f,.012f,step) : .036f;
        for (int j = 0; j < corona.positionCount; j++)
        {
            float angle = 2f * Mathf.PI * j / corona.positionCount;
            corona.SetPosition(j, new Vector3(Mathf.Cos(angle)*radius, height, Mathf.Sin(angle)*radius));
        }
    }

    private void DrawBolt(float age)
    {
        Vector3 start = transform.InverseTransformPoint(terminals[outlet].position);
        Vector3 end = transform.InverseTransformPoint(destination);
        Vector3 axis = (end-start).normalized;
        Vector3 side = Vector3.Cross(axis, Mathf.Abs(axis.y) > .9f ? Vector3.right : Vector3.up).normalized;
        Vector3 up = Vector3.Cross(side, axis);
        float noise = shot * 17.11f + Mathf.Floor(age * 42f) * 1.759f;
        float fade = Mathf.Clamp01((.235f - age) * 13f);
        pulseCore.widthMultiplier = .040f * fade;
        pulseBloom.widthMultiplier = .139f * fade;
        pulseFork.widthMultiplier = .022f * fade;
        float amplitude = Mathf.Min(.24f, Vector3.Distance(start,end) * .065f);
        for (int j = 0; j < pulseCore.positionCount; j++)
        {
            float t = (float)j / (pulseCore.positionCount-1);
            float envelope = Mathf.Sin(t * Mathf.PI) * amplitude;
            Vector3 point = Vector3.Lerp(start,end,t) + envelope * (
                side * (Mathf.PerlinNoise(noise+j*3.17f,1.7f)*2f-1f) +
                up * (Mathf.PerlinNoise(2.93f,noise+j*5.61f)*2f-1f));
            pulseCore.SetPosition(j,point);
            pulseBloom.SetPosition(j,point);
        }
        Vector3 forkStart = pulseCore.GetPosition(pulseCore.positionCount/2);
        Vector3 tip = Vector3.Lerp(start,end,.88f) + side*.17f + up*.13f;
        for (int j = 0; j < pulseFork.positionCount; j++)
        {
            float t = (float)j/(pulseFork.positionCount-1);
            pulseFork.SetPosition(j, Vector3.Lerp(forkStart,tip,t) +
                up * (.085f * Mathf.Sin(t*Mathf.PI) * Mathf.Sin(j*12.19f+noise)));
        }
    }

    private void DrawReturn(LineRenderer line, int index, float amplitude)
    {
        float timing = Mathf.Repeat(repairAge * .80f + index * .25f, 1f);
        float bearing = (45f+index*90f)*Mathf.Deg2Rad;
        line.widthMultiplier = .082f * amplitude * Mathf.Sin(Mathf.PI*timing);
        for (int j = 0; j < line.positionCount; j++)
        {
            float t = Mathf.Clamp01(timing * 1.38f - .38f + .38f*j/(line.positionCount-1));
            // Climb the outside of the winding before turning in over the crown.
            float climb = Mathf.Min(1f,t/.66f);
            float inward = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.66f,1f,t));
            float r = Mathf.Lerp(1.80f,1.30f,climb) - .96f*inward;
            float a = bearing + .31f*t + .34f*inward;
            float y = .65f + 1.33f*climb + .25f*inward + .052f*Mathf.Sin(t*34f+fieldTime*11f)*Mathf.Sin(t*Mathf.PI);
            line.SetPosition(j,new Vector3(Mathf.Cos(a)*r,y,Mathf.Sin(a)*r));
        }
    }
}

