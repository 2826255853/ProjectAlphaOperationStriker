using UnityEngine;

/// <summary>TF-04 main cannon. Cinematic cues share the muzzle but never launch live rounds.</summary>
[DisallowMultipleComponent]
public sealed class TF04LanceEffects : MonoBehaviour
{
    public const int ArcPoints = 9;
    private const float ArcRefreshSeconds = .043f;
    private const float CombatRange = 20f;
    private const int ShotsPerRound = 2;
    private const float ShotCooldown = 1f;
    private const float RoundCooldown = 20f;

    [SerializeField] private AudioSource chargeAudio;
    [SerializeField] private Light[] chargeLights;
    [SerializeField] private LineRenderer[] railArcs;
    [SerializeField] private LineRenderer channel;
    [SerializeField] private Transform muzzle;
    [SerializeField] private TF04LanceBurst discharge;

    private readonly Vector3[] arcPoints = new Vector3[ArcPoints];
    private float chargeStarted;
    private float chargeDuration;
    private float originalPitch;
    private float nextArcRefresh;
    private bool charging;
    private bool fireWhenCharged;
    private bool audioPaused;

    [SerializeField, Min(1f)] private float peakDamage = 200f;
    private int shotsFiredInRound;
    private EnemyInstance enemy;
    private Transform turret, pitch;
    private Quaternion restYaw, restPitch;
    private bool combatCharge;
    private float nextFire;

    private void Start()
    {
        enemy = GetComponent<EnemyInstance>();
        if (!enemy || !muzzle || !muzzle.parent) return;
        pitch = muzzle.parent;
        for (Transform part = pitch.parent; part; part = part.parent)
            if (part.name == "MainTurret_Yaw") { turret = part; break; }
        if (!turret) return;
        restYaw = turret.localRotation;
        restPitch = pitch.localRotation;
    }

    private void UpdateCombat()
    {
        if (!enemy || !turret || Time.deltaTime <= 0f) return;
        if (BossEntranceCinematicState.IsPlaying || enemy.Resolution != EnemyInstance.ResolutionState.Alive)
        {
            if (combatCharge) CancelCharge();
            return;
        }
        if (charging && !combatCharge) return;
        float now = Time.time;
        float duration = shotsFiredInRound == 0 ? chargeAudio.clip.length : ShotCooldown;
        float prechargeAt = nextFire - duration;
        float turn = 100f * Time.deltaTime;
        TrapInstance target = now >= prechargeAt ? FindClosestTarget() : null;
        if (!target)
        {
            if (combatCharge) CancelCharge();
            turret.localRotation = Quaternion.RotateTowards(turret.localRotation, restYaw, turn);
            pitch.localRotation = Quaternion.RotateTowards(pitch.localRotation, restPitch, turn);
            return;
        }

        if (!combatCharge)
        {
            // Start charging during cooldown and account for the frame that crossed the threshold.
            float elapsed = now < nextFire ? Mathf.Clamp(now - prechargeAt, 0f, Time.deltaTime) : 0f;
            BeginCharge(duration, elapsed);
            combatCharge = true;
        }

        if (!AimAt(target.transform.position, turn) || now < nextFire || now < chargeStarted + chargeDuration) return;
        Fire();
        TF04LanceShell.Launch(transform, muzzle, channel.sharedMaterial, peakDamage);
        shotsFiredInRound = (shotsFiredInRound + 1) % ShotsPerRound;
        nextFire = now + (shotsFiredInRound == 0 ? RoundCooldown : ShotCooldown);
    }

    private TrapInstance FindClosestTarget()
    {
        TrapInstance closest = null;
        float best = CombatRange * CombatRange;
        float barrelLengthSq = (muzzle.position - pitch.position).sqrMagnitude;
        Vector3 origin = transform.position;
        Vector3 forward = transform.forward;
        forward.y = 0f;
        foreach (TrapInstance trap in TrapInstance.ActiveTraps)
        {
            if (!TF04LanceShell.Valid(trap) || !trap.CanBeTargetedByEnemies) continue;
            if (trap.OwnerGrid && trap.OwnerGrid.Surface is TrapPlacementGrid.SurfaceKind.Platform
                or TrapPlacementGrid.SurfaceKind.ElevatedInterceptionRoad) continue;
            Vector3 point = trap.transform.position;
            Vector3 offset = point - origin;
            offset.y = 0f;
            float distance = offset.sqrMagnitude;
            if (distance > best || (closest && distance >= best) || Vector3.Dot(forward, offset) < 0f) continue;
            // A target under the barrel would put the muzzle through the floor.
            if ((point - pitch.position).sqrMagnitude < barrelLengthSq) continue;
            closest = trap;
            best = distance;
        }
        return closest;
    }

    private bool AimAt(Vector3 point, float turn)
    {
        Vector3 up = transform.up;
        float yaw = Vector3.SignedAngle(Vector3.ProjectOnPlane(muzzle.forward, up),
            Vector3.ProjectOnPlane(point - turret.position, up), up);
        turret.Rotate(up, Mathf.Clamp(yaw, -turn, turn), Space.World);
        Vector3 right = muzzle.right;
        float tilt = Vector3.SignedAngle(muzzle.forward,
            Vector3.ProjectOnPlane(point - pitch.position, right), right);
        pitch.Rotate(right, Mathf.Clamp(tilt, -turn, turn), Space.World);
        return Mathf.Abs(yaw) <= turn && Mathf.Abs(tilt) <= turn;
    }

    [ContextMenu("预览电磁炮充能和开火")]
    public void PlaySequence()
    {
        BeginCharge();
        fireWhenCharged = charging;
    }

    public void BeginCharge() => BeginCharge(0f, 0f);

    public void BeginCharge(float duration, float elapsed)
    {
        if (!Application.isPlaying || !isActiveAndEnabled) return;
        CancelCharge();
        charging = true;
        chargeStarted = Time.time - elapsed;
        chargeDuration = duration > 0f ? duration : chargeAudio.clip.length;
        originalPitch = chargeAudio.pitch;
        if (duration > 0f) chargeAudio.pitch = chargeAudio.clip.length / duration;
        nextArcRefresh = 0f;
        if (elapsed < chargeDuration)
        {
            chargeAudio.time = elapsed * chargeAudio.pitch;
            chargeAudio.Play();
        }
    }

    public void CancelCharge()
    {
        if (!charging) return;
        charging = fireWhenCharged = audioPaused = combatCharge = false;
        chargeAudio.Stop();
        chargeAudio.pitch = originalPitch;
        channel.enabled = false;
        foreach (Light light in chargeLights) light.enabled = false;
        foreach (LineRenderer arc in railArcs) arc.enabled = false;
    }

    public void Fire() => Fire(null);

    public void Fire(Transform effectsRoot)
    {
        if (!Application.isPlaying || !isActiveAndEnabled) return;
        CancelCharge();
        Instantiate(discharge, muzzle.position, muzzle.rotation, effectsRoot).Play();
    }

    private void LateUpdate()
    {
        UpdateCombat();
        if (!charging) return;
        bool paused = Time.timeScale == 0f;
        if (paused != audioPaused)
        {
            if (paused) chargeAudio.Pause();
            else chargeAudio.UnPause();
            audioPaused = paused;
        }
        if (paused) return;

        float elapsed = Time.time - chargeStarted;
        if (fireWhenCharged && elapsed >= chargeDuration)
        {
            Fire();
            return;
        }

        float progress = Mathf.Clamp01(elapsed / chargeDuration);
        float fill = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.06f, .88f, progress));
        channel.enabled = fill > .01f;
        channel.SetPosition(1, Vector3.forward * (6.06f * fill));
        channel.widthMultiplier = Mathf.Lerp(.04f, .21f, progress);
        channel.startColor = new Color(.04f, .31f, 1f, .35f * fill);
        channel.endColor = new Color(.16f, .65f, 1f, .9f * fill);
        for (int i = 0; i < chargeLights.Length; i++)
        {
            Light light = chargeLights[i];
            float envelope = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.16f * i, .68f + .08f * i, progress));
            float ripple = .86f + .24f * Mathf.PerlinNoise(elapsed * 26f, i * 6.7f);
            light.enabled = envelope > .005f;
            light.intensity = envelope * ripple * (i == chargeLights.Length - 1 ? 5.5f : 2.3f);
        }

        if (elapsed < nextArcRefresh) return;
        nextArcRefresh = elapsed + ArcRefreshSeconds;
        for (int i = 0; i < railArcs.Length; i++)
        {
            float energy = Mathf.InverseLerp(.19f + .105f * i, .73f + .06f * i, progress);
            RefreshArc(railArcs[i], i, elapsed, energy);
        }
    }

    private void RefreshArc(LineRenderer arc, int index, float elapsed, float energy)
    {
        float seed = index * 17.31f + Mathf.Floor(elapsed / ArcRefreshSeconds) * 1.31f;
        float Flicker(float offset) => Mathf.PerlinNoise(seed, offset);

        arc.enabled = energy > .02f && Flicker(3.562f) > Mathf.Lerp(.64f, .26f, energy);
        if (!arc.enabled) return;

        float z = (Flicker(.3f) - .5f) * .43f;
        for (int i = 0; i < ArcPoints; i++)
        {
            float section = i / (ArcPoints - 1f);
            float interior = Mathf.Sin(Mathf.PI * section);
            arcPoints[i] = new Vector3(Mathf.Lerp(-.145f, .145f, section),
                interior * (Flicker(4.6f + i * 1.32f) * .19f + .15f),
                z + .20f * section + interior * (Flicker(15.5f + i * 1.17f) - .5f) * .33f);
        }
        arc.widthMultiplier = Mathf.Lerp(.057f, .135f, energy);
        arc.SetPositions(arcPoints);
        arc.startColor = arc.endColor = new Color(.20f, .60f, 1f, Mathf.Lerp(.43f, 1f, energy));
    }

    private void OnDisable() => CancelCharge();
}

