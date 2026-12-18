using UnityEngine;

[DisallowMultipleComponent]
public sealed class TF04CannonEffects : MonoBehaviour
{
    private const int CombatBurstLength = 10;
    private const float CombatRange = 60f;
    private const float MinimumSpreadRadius = .85f;
    private const float SpreadPerMeter = .025f;
    private const float DamagePerShot = 20f;
    private const double CombatShotInterval = 0.1;
    private const double CombatCooldown = 5.0;

    [SerializeField] private Transform[] muzzles;
    [SerializeField] private Transform[] outlets;
    [SerializeField] private Transform[] slides;
    [SerializeField] private TF04CannonFlash effectPrefab;
    [SerializeField, Min(1)] private int burstLength = 12;
    [SerializeField, Min(.05f)] private float interval = .094f;
    [SerializeField, Min(0f)] private float entranceDelay = 3.85f;

    private readonly TF04CannonFlash[] effects = new TF04CannonFlash[2];
    private readonly Vector3[] closed = new Vector3[2];
    private readonly float[] slideUntil = new float[2];
    private readonly RaycastHit[] shotHits = new RaycastHit[16];
    private int remaining;
    private int nextSide;
    private float nextShot;
    private EnemyInstance enemy;
    private int combatShots;
    private double nextCombatShot;
    private double combatReadyAt;

    private void Awake()
    {
        enemy = GetComponent<EnemyInstance>();
        for (int i = 0; i < slides.Length; i++) closed[i] = slides[i].localPosition;
    }

    private void UpdateCombat()
    {
        if (!enemy || enemy.Resolution != EnemyInstance.ResolutionState.Alive || !enemy.Health ||
            enemy.Health.IsDead || enemy.Health.IsProtected || BossEntranceCinematicState.IsPlaying)
        {
            combatShots = 0;
            return;
        }
        if (Time.deltaTime <= 0f) return;

        double now = Time.timeAsDouble;
        if (now + 0.00001 < (combatShots == 0 ? combatReadyAt : nextCombatShot)) return;

        PlayerHealth player = PlayerHealth.Instance;
        if (!player || !player.isActiveAndEnabled || player.IsDead ||
            (player.FeetPosition - transform.position).sqrMagnitude > CombatRange * CombatRange)
        {
            combatShots = 0;
            return;
        }

        if (!TryFireCombat(combatShots % 2, player)) return;
        combatReadyAt = now + CombatCooldown;
        nextCombatShot = now + CombatShotInterval;
        combatShots = (combatShots + 1) % CombatBurstLength;
    }

    private bool TryFireCombat(int side, PlayerHealth player)
    {
        Transform muzzle = muzzles[side];
        if (!muzzle || !muzzle.gameObject.activeInHierarchy) return false;

        Vector3 origin = muzzle.position;
        Vector3 aim = player.FeetPosition + Vector3.up - origin;
        float aimDistance = aim.magnitude;
        Vector3 forward = aimDistance > .001f ? aim / aimDistance : muzzle.forward;
        Vector2 spread = Random.insideUnitCircle * Mathf.Max(MinimumSpreadRadius, aimDistance * SpreadPerMeter);
        Vector3 dispersedAim = aim + Quaternion.LookRotation(forward) * new Vector3(spread.x, spread.y, 0f);
        Vector3 direction = dispersedAim.sqrMagnitude > .000001f ? dispersedAim.normalized : forward;
        float distance = Mathf.Max(CombatRange, dispersedAim.magnitude);
        bool hitSurface = TF04GroundMissileEffects.FirstSurface(origin, direction, distance, transform,
            shotHits, out RaycastHit hit);

        PrepareEffect(side).Emit(muzzle, outlets[side], direction, hitSurface ? hit.distance : distance);
        if (hitSurface && hit.collider.transform.IsChildOf(player.transform))
            player.TakeDamage(DamagePerShot, origin);
        return true;
    }

    [ContextMenu("预览机炮短点射")]
    public void PlayBurst()
    {
        if (!Application.isPlaying || !isActiveAndEnabled) return;
        remaining = burstLength;
        nextShot = Time.time;
    }

    public void CancelBurst() => remaining = 0;

    private void LateUpdate()
    {
        for (int i = 0; i < slides.Length; i++)
        {
            if (slideUntil[i] <= 0f) continue;
            float t = Mathf.Clamp01((slideUntil[i] - Time.time) / .096f);
            slides[i].localPosition = closed[i] + Vector3.up * Mathf.SmoothStep(0f, .13f, t);
            if (t <= 0f) slideUntil[i] = 0f;
        }
        if (remaining == 0)
        {
            UpdateCombat();
            return;
        }

        if (Time.timeScale == 0f || Time.time < nextShot) return;
        Fire();
        remaining--;
        nextShot = Mathf.Max(nextShot + interval, Time.time);
    }

    public void Fire()
    {
        if (!Application.isPlaying || !isActiveAndEnabled || Time.timeScale == 0f) return;
        int side = nextSide;
        nextSide = 1 - side;
        PrepareEffect(side).Emit(muzzles[side], outlets[side]);
    }

    private TF04CannonFlash PrepareEffect(int side)
    {
        slides[side].localPosition = closed[side] + Vector3.up * .13f;
        slideUntil[side] = Time.time + .137f;
        if (!effects[side]) effects[side] = Instantiate(effectPrefab, transform);
        return effects[side];
    }

    private void OnDisable()
    {
        CancelBurst();
        combatShots = 0;
        for (int i = 0; i < slides.Length; i++)
        {
            slideUntil[i] = 0f;
            slides[i].localPosition = closed[i];
        }
        foreach (TF04CannonFlash flash in effects)
            if (flash) flash.Clear();
    }
}
