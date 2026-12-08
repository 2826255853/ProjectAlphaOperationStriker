using UnityEngine;
using Phase = ArcGeneratorTrap.Phase;

/// <summary>The prefab stores a visible firing pose so it also previews in Prefab Mode.</summary>
public sealed class ArcGeneratorDischarge : MonoBehaviour
{
    [SerializeField] private LineRenderer core, halo;
    [SerializeField] private LineRenderer[] forks, corona, sparks;
    private Phase phase;
    private int lastFrame = -1;
    private float age;
    private int seed;

    private void Start()
    {
        seed = GetEntityId().GetHashCode() & 255;
        if (GetComponentInParent<ArcGeneratorTrap>() == null) Show(Phase.Firing);
    }

    public void Show(Phase next)
    {
        phase = next;
        age = 0f;
        lastFrame = -1;
        bool fire = next == Phase.Firing;
        core.enabled = halo.enabled = fire;
        foreach (var line in forks) line.enabled = fire;
        foreach (var line in sparks) line.enabled = fire;
        foreach (var line in corona) line.enabled = fire || next == Phase.Charging;
        if (fire || next == Phase.Charging) Draw();
    }

    private void Update()
    {
        if (phase != Phase.Firing && phase != Phase.Charging) return;
        age += Time.deltaTime;
        Draw();
    }

    private void Draw()
    {
        int frame = Mathf.FloorToInt(age * 28f);
        if (frame == lastFrame) return;
        lastFrame = frame;
        float key = seed + (frame % 400) * 1.71f;
        for (int arm = 0; arm < corona.Length; arm++)
        {
            var line = corona[arm];
            float from = Mathf.PI * (0.25f + arm * 0.5f);
            for (int i = 0; i < line.positionCount; i++)
            {
                float t = i / (line.positionCount - 1f);
                float a = from + t * Mathf.PI * 0.5f;
                float envelope = Mathf.Sin(t * Mathf.PI);
                float radius = .103f + envelope * Noise(t * 12f, key + arm) * .057f;
                line.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius,
                    .004f + envelope * (.043f + .052f * Noise(t * 8f, key + arm + 4f))));
            }
        }
        if (phase != Phase.Firing) return;
        for (int i = 0; i < core.positionCount; i++)
        {
            float t = i / (core.positionCount - 1f);
            float envelope = Mathf.Clamp01(t * 16f);
            Vector3 p = new Vector3(Offset(t, key), Offset(t, key + 31.9f), 0f) * envelope;
            p.z = ArcGeneratorTrap.Range * t;
            core.SetPosition(i, p);
            halo.SetPosition(i, p);
        }
        for (int branch = 0; branch < forks.Length; branch++)
        {
            var line = forks[branch];
            float t0 = .025f + (.83f / forks.Length) * (branch + Mathf.PerlinNoise(key, branch + .31f));
            Vector3 start = core.GetPosition(Mathf.RoundToInt(t0 * (core.positionCount - 1)));
            float angle = branch * 2.4f + key;
            var side = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
            for (int i = 0; i < line.positionCount; i++)
            {
                float t = i / (line.positionCount - 1f);
                Vector3 p = start + t * (.21f * side + Vector3.forward * .55f);
                p += side * Mathf.Sin(t * Mathf.PI) * Noise(t * 7f, key + branch) * .12f;
                line.SetPosition(i, p);
            }
        }
        for (int i = 0; i < sparks.Length; i++)
        {
            var line = sparks[i];
            Vector3 p = forks[i % forks.Length].GetPosition(forks[i % forks.Length].positionCount - 1);
            p += new Vector3(Noise(key, i) * .08f, Noise(key, i + 7) * .12f, .07f);
            line.SetPosition(0, p);
            line.SetPosition(1, p + new Vector3(.018f * Noise(key, i), -.025f, .061f));
        }
    }

    private static float Noise(float x, float y) => 2f * Mathf.PerlinNoise(x + .17f, y + .63f) - 1f;
    private static float Offset(float t, float key) =>
        .185f * Noise(t * 8f, key) + .102f * Noise(t * 28f, key + 3f) + .045f * Noise(t * 79f, key + 7f);
}
