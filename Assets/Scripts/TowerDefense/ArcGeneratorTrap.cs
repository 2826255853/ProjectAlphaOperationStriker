using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent, RequireComponent(typeof(TrapInstance))]
[DefaultExecutionOrder(1000)]
public sealed class ArcGeneratorTrap : MonoBehaviour
{
    public enum Phase { Ready, Charging, Firing, Cooling }
    public const float Range = 8f;
    public const float BaseDamage = 20f;
    public const float ChargeTime = 0.3f, FireTime = 2f, CoolTime = 1.9f;
    private static readonly Vector3 Volume = new Vector3(1f, 1f, Range);

    [SerializeField] private ArcGeneratorDischarge discharge;
    [SerializeField] private Transform leftGuard, rightGuard, latch;
    [SerializeField] private GameObject indicator;
    [SerializeField] private AudioSource speaker;
    [SerializeField] private AudioClip deploySound, chargeSound, dischargeSound, cutoffSound;
    private readonly ForwardTrapVolume contacts = new ForwardTrapVolume();
    private readonly List<EnemyHealth> targets = new List<EnemyHealth>();
    private readonly HashSet<EnemyHealth> struck = new HashSet<EnemyHealth>();
    private TrapInstance trap;
    private double remaining;
    private bool deploying;

    public Phase State { get; private set; }
    public Transform Outlet => discharge.transform;

    private void OnEnable()
    {
        trap = GetComponent<TrapInstance>();
        trap.DeploymentStarted += BeginDeployment;
        deploying = trap.DeploymentProgress < 1f;
        SetDeploymentPose(trap.DeploymentProgress);
    }

    private void OnDisable()
    {
        if (trap != null) trap.DeploymentStarted -= BeginDeployment;
        if (speaker != null) speaker.Stop();
        if (discharge != null) discharge.Show(Phase.Ready);
        State = Phase.Ready;
        remaining = 0d;
        struck.Clear();
    }

    private void BeginDeployment()
    {
        deploying = true;
        SetDeploymentPose(0f);
        Play(deploySound);
    }

    public void SetDeploymentPose(float progress)
    {
        float slide = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.18f, 0.82f, progress));
        float release = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.25f, progress));
        if (leftGuard) leftGuard.localPosition = Vector3.left * (0.19f * slide);
        if (rightGuard) rightGuard.localPosition = Vector3.right * (0.19f * slide);
        if (latch) latch.localPosition = Vector3.up * (0.085f * release);
        if (indicator) indicator.SetActive(progress >= 0.82f);
    }

    private void Update()
    {
        if (deploying)
        {
            SetDeploymentPose(trap.DeploymentProgress);
            deploying = trap.DeploymentProgress < 1f;
        }
        Tick(Time.deltaTime);
    }

    public void Tick(float deltaTime)
    {
        if (!isActiveAndEnabled || !trap.IsOperational || !discharge || !float.IsFinite(deltaTime)) return;
        double time = deltaTime;
        while (time > 0.0000001d && isActiveAndEnabled && trap.IsOperational)
        {
            if (State == Phase.Ready)
            {
                contacts.Collect(Outlet, Volume, targets);
                if (targets.Count == 0) return;
                struck.Clear();
                Enter(Phase.Charging, ChargeTime);
            }
            if (State == Phase.Firing)
            {
                HitEnemies();
                if (!isActiveAndEnabled || !trap.IsOperational) return;
            }
            double step = System.Math.Min(time, remaining);
            time -= step;
            remaining -= step;
            if (remaining > 0.0000001d) return;
            switch (State)
            {
                case Phase.Charging:
                    Enter(Phase.Firing, FireTime);
                    HitEnemies();
                    break;
                case Phase.Firing: Enter(Phase.Cooling, CoolTime); break;
                case Phase.Cooling: Enter(Phase.Ready, 0f); break;
            }
        }
    }

    private void HitEnemies()
    {
        contacts.Collect(Outlet, Volume, targets);
        foreach (EnemyHealth enemy in targets)
        {
            if (!isActiveAndEnabled || !trap.IsOperational) return;
            if (enemy && !enemy.IsDead && struck.Add(enemy))
                enemy.TakeDamage(trap.GetEffectiveDamage(BaseDamage), TrapDamageType.Energy);
        }
    }

    private void Enter(Phase phase, float seconds)
    {
        State = phase;
        remaining = seconds;
        discharge.Show(phase);
        switch (phase)
        {
            case Phase.Charging: Play(chargeSound); break;
            case Phase.Firing: Play(dischargeSound, true); break;
            case Phase.Cooling: Play(cutoffSound); break;
        }
    }

    private void Play(AudioClip clip, bool loop = false)
    {
        if (!speaker || !clip) return;
        speaker.Stop();
        speaker.loop = loop;
        speaker.clip = clip;
        speaker.Play();
    }
}
