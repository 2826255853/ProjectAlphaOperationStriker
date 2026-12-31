using System.Collections.Generic;
using UnityEngine;

/// <summary>One continuous flight segment per frame, followed by a short luminous afterimage.</summary>
public sealed class TF04LanceShell : MonoBehaviour
{
    public const float Speed = 2000f;
    public const float FuseRadius = 2f;
    public const float BlastRadius = 10f;
    internal const float MaxTravel = 500f;
    private Transform owner;
    private Vector3 origin, direction;
    private float travelled, peak, elapsed;
    private bool finished;
    private LineRenderer trail, core, ring;
    private LineRenderer[] arcs;
    private TF04MortarEffects impacts;

    public static float DamageAt(float distance, float peak) =>
        peak * Mathf.Clamp01(1f - distance / BlastRadius);

    internal static bool Valid(TrapInstance trap) =>
        trap && trap.isActiveAndEnabled && !trap.IsDestroyed && trap.CanTakeSelfDestructBlastDamage;

    internal static void Launch(Transform boss, Transform muzzle, Material plasma, float damage)
    {
        var shell = new GameObject("TF-04 Lance Shell").AddComponent<TF04LanceShell>();
        shell.owner = boss;
        shell.impacts = boss.GetComponent<TF04MortarEffects>();
        shell.origin = shell.transform.position = muzzle.position;
        shell.direction = muzzle.forward;
        shell.peak = damage;
        shell.trail = shell.Line("Ion wake", plasma, .35f, new Color(.04f,.35f,1f,.8f));
        shell.core = shell.Line("Armature", plasma, .19f, new Color(.7f,1f,1f));
    }

    private LineRenderer Line(string label, Material material, float width, Color color)
    {
        var line = new GameObject(label).AddComponent<LineRenderer>();
        line.transform.SetParent(transform, false);
        line.sharedMaterial = material;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.widthMultiplier = width;
        line.startColor = line.endColor = color;
        line.SetPosition(0, origin);
        line.SetPosition(1, origin);
        return line;
    }

    // First entry on a unit ray, including shots starting inside the proximity sphere.
    public static float Entry(Vector3 delta, Vector3 axis)
    {
        float along = Vector3.Dot(delta, axis);
        float chordSq = FuseRadius * FuseRadius - (delta - axis * along).sqrMagnitude;
        if (chordSq < 0f) return float.PositiveInfinity;
        float half = Mathf.Sqrt(chordSq);
        return along + half < 0f ? float.PositiveInfinity : Mathf.Max(0f, along - half);
    }

    private void Update()
    {
        if (BossEntranceCinematicState.IsPlaying) { Destroy(gameObject); return; }
        if (Time.deltaTime <= 0f) return;
        if (finished)
        {
            elapsed += Time.deltaTime;
            float fade = Mathf.Clamp01(1f - elapsed / .25f);
            trail.widthMultiplier = .35f * fade * fade;
            core.widthMultiplier = .19f * Mathf.Clamp01(1f - elapsed / .065f);
            if (ring)
            {
                ring.transform.localScale = Vector3.one * (BlastRadius * (1f - fade * fade));
                ring.widthMultiplier = .54f * fade;
                foreach (LineRenderer arc in arcs)
                    arc.widthMultiplier = .22f * Mathf.Clamp01(1f - elapsed / .14f);
            }
            if (fade == 0f) Destroy(gameObject);
            return;
        }

        Vector3 start = transform.position;
        float step = Mathf.Min(MaxTravel - travelled, Speed * Time.deltaTime);
        float nearest = float.PositiveInfinity;
        Vector3 normal = -direction;
        foreach (TrapInstance trap in TrapInstance.ActiveTraps)
            if (Valid(trap))
                nearest = Mathf.Min(nearest, Entry(trap.transform.position - start, direction));

        foreach (RaycastHit hit in Physics.RaycastAll(start, direction, step,
                     Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.distance >= nearest || (owner && hit.collider.transform.IsChildOf(owner))) continue;
            nearest = hit.distance;
            normal = hit.normal;
        }
        travelled += Mathf.Min(step, nearest);
        Vector3 end = transform.position = origin + direction * travelled;
        trail.SetPosition(1, end);
        core.SetPosition(0, end - direction * Mathf.Min(6f, travelled));
        core.SetPosition(1, end);
        if (nearest <= step)
        {
            finished = true;
            if (impacts) impacts.Explode(end, normal);
            PlasmaFront(end);
            Blast(end, peak);
        }
        else if (travelled >= MaxTravel) finished = true;
    }

    private void PlasmaFront(Vector3 center)
    {
        ring = Line("Plasma front", trail.sharedMaterial, .54f, new Color(.12f,.65f,1f));
        ring.useWorldSpace = false;
        ring.loop = true;
        ring.positionCount = 64;
        ring.transform.position = center;
        ring.transform.rotation = Quaternion.LookRotation(direction);
        for (int i = 0; i < ring.positionCount; ++i)
        {
            float angle = i * 2f * Mathf.PI / ring.positionCount;
            ring.SetPosition(i, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f));
        }

        // Seed locally so cosmetic variation never changes gameplay random sequences.
        var random = new System.Random(center.GetHashCode());
        arcs = new LineRenderer[9];
        for (int i = 0; i < arcs.Length; i++)
        {
            var arc = arcs[i] = Line("Breakdown arc", trail.sharedMaterial, .22f, new Color(.3f,.72f,1f));
            arc.endWidth = .025f;
            arc.positionCount = 8;
            float angle = (i + (float)random.NextDouble()) * 2f * Mathf.PI / arcs.Length;
            Vector3 radial = ring.transform.rotation * new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
            Vector3 tangent = Vector3.Cross(radial, direction);
            float length = 3f + 4f * (float)random.NextDouble();
            for (int j = 0; j < arc.positionCount; j++)
            {
                float t = j / (arc.positionCount - 1f);
                float jitter = (float)random.NextDouble() - .5f;
                arc.SetPosition(j, center + radial * (length * t) + tangent * (jitter * 1.4f * t)
                    + direction * (jitter * t * 3f));
            }
        }
    }

    private static void Blast(Vector3 point, float damage)
    {
        // Destruction and shield callbacks can remove traps during the blast.
        foreach (TrapInstance trap in new List<TrapInstance>(TrapInstance.ActiveTraps))
        {
            if (!Valid(trap)) continue;
            float amount = DamageAt(Vector3.Distance(point, trap.transform.position), damage);
            if (amount > 0f) trap.TakeDamageFrom(amount, point);
        }
        PlayerHealth player = PlayerHealth.Instance;
        if (player && player.isActiveAndEnabled && !player.IsDead)
            player.TakeDamage(DamageAt(Vector3.Distance(point, player.FeetPosition + Vector3.up), damage), point);
    }
}
