using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Procedural eight-leg gait and 57 mm cannon firing presentation.</summary>
public sealed class ArtillerySpiderPresentation : MonoBehaviour, IEnemyPoolResettable
{
    [SerializeField] private Transform turret;
    [SerializeField] private Transform cannon;
    [SerializeField] private Transform muzzle;
    [SerializeField] private Transform casePort;
    [SerializeField, Min(0f)] private float gaitFrequency = 1.8f;

    private readonly List<(Transform part, Quaternion rest, int leg, float offset)> legParts = new();
    private MonsterPathFollower follower;
    private Quaternion cannonRest;
    private float gaitTime;
    private float recoil;

    private void Awake()
    {
        follower = GetComponent<MonsterPathFollower>();
        if (turret == null) turret = FindPart("Cannon_57mm_Turret");
        if (cannon == null) cannon = FindPart("Cannon_57mm_Barrel");
        if (muzzle == null) muzzle = FindPart("Cannon_57mm_Muzzle");
        if (casePort == null) casePort = FindPart("Cannon_57mm_CasePort");
        if (cannon != null) cannonRest = cannon.localRotation;

        foreach (Transform part in GetComponentsInChildren<Transform>(true))
        {
            if (!part.name.StartsWith("Leg_")) continue;
            string[] pieces = part.name.Split('_');
            if (pieces.Length < 2 || pieces[1].Length < 2) continue;
            int leg = int.TryParse(pieces[1].Substring(1), out int number) ? number : 0;
            if (leg < 1 || leg > 4) continue;
            int side = pieces[1][0] == 'R' ? 1 : 0;
            legParts.Add((part, part.localRotation, leg, side * Mathf.PI + ((leg % 2) * Mathf.PI)));
        }
    }

    private void Update()
    {
        bool moving = follower != null && follower.IsInitialized && !follower.HasArrived
            && !follower.CombatMovementPaused && !follower.IsFlying;
        if (moving) gaitTime += Time.deltaTime * gaitFrequency * Mathf.PI * 2f;
        float amount = moving ? 1f : 0.12f;
        foreach (var item in legParts)
        {
            float phase = gaitTime + item.offset;
            float stride = Mathf.Sin(phase) * 18f * amount;
            float lift = Mathf.Max(0f, Mathf.Cos(phase)) * 13f * amount;
            item.part.localRotation = item.rest * Quaternion.Euler(stride, 0f, lift);
        }

        if (cannon != null)
        {
            recoil = Mathf.MoveTowards(recoil, 0f, Time.deltaTime * 2.8f);
            cannon.localRotation = cannonRest * Quaternion.Euler(-recoil, 0f, 0f);
        }
    }

    public void ResetForPool()
    {
        gaitTime = 0f;
        recoil = 0f;
        if (cannon != null) cannon.localRotation = cannonRest;
        for (int i = 0; i < legParts.Count; i++)
            if (legParts[i].part != null) legParts[i].part.localRotation = legParts[i].rest;
    }

    public void Fire(Vector3 impactPoint)
    {
        recoil = 7f;
        Vector3 origin = muzzle != null ? muzzle.position : transform.position + transform.forward * 1.5f + Vector3.up * 1.5f;
        Vector3 direction = (impactPoint - origin).normalized;
        ArtillerySpiderFx.Muzzle(origin, direction);
        if (casePort != null) ArtillerySpiderFx.EjectCase(casePort.position, casePort.right, casePort.up);
        StartCoroutine(ArtillerySpiderFx.FlyRound(origin, impactPoint, impactPoint.y));
    }

    private Transform FindPart(string fragment)
    {
        foreach (Transform item in GetComponentsInChildren<Transform>(true))
            if (item.name.IndexOf(fragment, System.StringComparison.OrdinalIgnoreCase) >= 0) return item;
        return null;
    }
}

internal static class ArtillerySpiderFx
{
    private static readonly Dictionary<string, Material> Materials = new();

    public static void Muzzle(Vector3 position, Vector3 forward)
    {
        GameObject flash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        flash.name = "ArtillerySpider_57mm_MuzzleFlash";
        Object.Destroy(flash.GetComponent<Collider>());
        flash.transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward));
        flash.transform.localScale = new Vector3(0.38f, 0.38f, 0.95f);
        SetMaterial(flash.GetComponent<Renderer>(), "Muzzle", new Color(1f, 0.48f, 0.12f), 2.8f);
        Object.Destroy(flash, 0.07f);
        Emit(position, 14, new Color(1f, 0.52f, 0.16f), 0.8f, 3.4f, 0.18f, 0.08f, 0.24f, 0.32f);
        Emit(position, 10, new Color(0.24f, 0.25f, 0.25f), 0.15f, 1.1f, 0.38f, 0.28f, 0.65f, 0.65f);
    }

    public static void EjectCase(Vector3 position, Vector3 right, Vector3 up)
    {
        GameObject casing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        casing.name = "ArtillerySpider_57mm_SpentCase";
        casing.transform.SetPositionAndRotation(position, Random.rotation);
        casing.transform.localScale = new Vector3(0.055f, 0.11f, 0.055f);
        SetMaterial(casing.GetComponent<Renderer>(), "Brass", new Color(0.68f, 0.43f, 0.13f), 0.65f);
        Rigidbody body = casing.AddComponent<Rigidbody>();
        body.mass = 0.35f;
        body.AddForce(right * 2.5f + up * 2f + Random.insideUnitSphere * 0.8f, ForceMode.VelocityChange);
        body.AddTorque(Random.insideUnitSphere * 8f, ForceMode.VelocityChange);
        Object.Destroy(casing, 4f);
    }

    public static void Explosion(Vector3 position)
    {
        Emit(position, 28, new Color(1f, 0.42f, 0.08f), 1.2f, 5.5f, 0.45f, 0.15f, 0.5f, 1.1f);
        Emit(position, 22, new Color(0.19f, 0.2f, 0.2f), 0.25f, 1.8f, 0.9f, 0.48f, 1.8f, 2.4f);
        Emit(position, 18, new Color(0.95f, 0.62f, 0.26f), 0.6f, 4f, 0.55f, 0.035f, 0.45f, 0.8f);
        GameObject lightObject = new GameObject("ArtillerySpider_57mm_ImpactLight");
        lightObject.transform.position = position + Vector3.up * 0.3f;
        Light light = lightObject.AddComponent<Light>();
        light.color = new Color(1f, 0.42f, 0.12f);
        light.intensity = 4f;
        light.range = 4f;
        Object.Destroy(lightObject, 0.12f);
    }

    public static IEnumerator FlyRound(Vector3 origin, Vector3 destination, float height)
    {
        GameObject round = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        round.name = "ArtillerySpider_57mm_Round";
        Object.Destroy(round.GetComponent<Collider>());
        round.transform.localScale = new Vector3(0.057f, 0.28f, 0.057f);
        SetMaterial(round.GetComponent<Renderer>(), "Round", new Color(0.22f, 0.24f, 0.23f), 0.04f);
        float distance = Vector3.Distance(origin, destination);
        float duration = Mathf.Clamp(distance / 65f, 0.08f, 0.45f);
        Vector3 control = Vector3.Lerp(origin, destination, 0.5f) + Vector3.up * Mathf.Min(0.18f, distance * 0.015f);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            Vector3 previous = round.transform.position;
            Vector3 next = Vector3.Lerp(Vector3.Lerp(origin, control, t), Vector3.Lerp(control, destination, t), t);
            round.transform.SetPositionAndRotation(next, Quaternion.FromToRotation(Vector3.up, (next - previous).normalized));
            yield return null;
        }
        Object.Destroy(round);
        Explosion(new Vector3(destination.x, height, destination.z));
    }

    private static void Emit(Vector3 position, int count, Color color, float minSpeed, float maxSpeed,
        float lifetime, float size, float spread, float gravity)
    {
        GameObject host = new GameObject("ArtillerySpider_57mm_Particles");
        host.transform.position = position;
        ParticleSystem system = host.AddComponent<ParticleSystem>();
        var main = system.main;
        main.loop = false;
        main.duration = 0.1f;
        main.startLifetime = lifetime;
        main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.55f, size);
        main.startColor = color;
        main.gravityModifier = gravity;
        main.maxParticles = count;
        var emission = system.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = spread * 0.16f;
        var renderer = host.GetComponent<ParticleSystemRenderer>();
        renderer.material = GetMaterial(color);
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        Object.Destroy(host, lifetime + 0.3f);
    }

    private static void SetMaterial(Renderer renderer, string key, Color color, float emission)
    {
        Material material = GetMaterial(color, emission);
        renderer.sharedMaterial = material;
    }

    private static Material GetMaterial(Color color, float emission = 0f)
    {
        string key = ColorUtility.ToHtmlStringRGBA(color) + emission;
        if (!Materials.TryGetValue(key, out Material material))
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            material = new Material(shader);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", color * emission);
            Materials.Add(key, material);
        }
        return material;
    }
}
