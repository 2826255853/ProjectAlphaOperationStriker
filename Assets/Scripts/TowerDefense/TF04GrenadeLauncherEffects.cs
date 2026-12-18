using System.Collections;
using UnityEngine;

/// <summary>Combat and audiovisual cues for the TF-04 grenade launcher.</summary>
[DisallowMultipleComponent]
public sealed class TF04GrenadeLauncherEffects : MonoBehaviour
{
    private const int RoundsPerVolley = 5;
    private const float ShotInterval = .2f;
    private const float VolleyCooldown = 10f;
    private const float TargetRange = 40f;
    private const float LandingSpreadRadius = 3.5f;

    [SerializeField] private Transform muzzle;
    [SerializeField] private Transform caseOutlet;
    [SerializeField] private TF04GrenadeShot shotPrefab;
    [SerializeField] private TF04GrenadeExplosion explosionPrefab;

    private EnemyInstance enemy;
    private int roundsRemaining;
    private float nextShotAt;
    private Vector3 lastTarget;

    private void Awake() => enemy = GetComponent<EnemyInstance>();

    private void OnDisable() => EndVolley();

    private void Update()
    {
        if (!enemy || enemy.Resolution != EnemyInstance.ResolutionState.Alive ||
            !enemy.Health || enemy.Health.IsDead || enemy.Health.IsProtected ||
            BossEntranceCinematicState.IsPlaying)
        {
            EndVolley();
            return;
        }
        if (Time.deltaTime <= 0f || !muzzle || !muzzle.gameObject.activeInHierarchy) return;

        PlayerHealth player = PlayerHealth.Instance;
        if (!player || !player.isActiveAndEnabled || player.IsDead)
        {
            EndVolley();
            return;
        }

        Vector3 target = player.FeetPosition;
        bool inRange = (target - transform.position).sqrMagnitude <= TargetRange * TargetRange;
        // A committed volley finishes at the last valid aim point if the player leaves range.
        if (inRange) lastTarget = target;
        if (Time.time < nextShotAt || (roundsRemaining == 0 && !inRange)) return;

        if (roundsRemaining == 0) roundsRemaining = RoundsPerVolley;
        Vector2 spread = Random.insideUnitCircle * LandingSpreadRadius;
        Vector3 landingPoint = lastTarget + new Vector3(spread.x, 0f, spread.y);
        Fire();
        TF04GrenadeRound.Launch(muzzle.position, landingPoint, transform, player, explosionPrefab);
        roundsRemaining--;
        nextShotAt = Time.time + (roundsRemaining > 0 ? ShotInterval : VolleyCooldown);
    }

    private void EndVolley()
    {
        if (roundsRemaining == 0) return;
        roundsRemaining = 0;
        nextShotAt = Time.time + VolleyCooldown;
    }

    [ContextMenu("预览榴弹发射")]
    public void Fire()
    {
        if (!Application.isPlaying || !isActiveAndEnabled || muzzle == null || shotPrefab == null) return;
        Instantiate(shotPrefab, muzzle.position, muzzle.rotation, transform).Play(caseOutlet);
    }

    public void Explode(Vector3 position, Vector3 normal)
    {
        if (!Application.isPlaying || explosionPrefab == null) return;
        Instantiate(explosionPrefab, position, Quaternion.LookRotation(normal)).Play();
    }

    [ContextMenu("预览榴弹发射与爆炸")]
    public void PreviewSequence()
    {
        if (Application.isPlaying && isActiveAndEnabled) StartCoroutine(PreviewRoutine());
    }

    private IEnumerator PreviewRoutine()
    {
        Fire();
        yield return new WaitForSeconds(.9f);
        if (muzzle == null) yield break;

        Vector3 direction = muzzle.forward;
        Vector3 origin = muzzle.position + direction * 2f;
        Vector3 impact = origin + direction * 24f;
        Vector3 normal = -direction;
        if (Physics.Raycast(origin, direction, out RaycastHit hit, 24f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            impact = hit.point;
            normal = hit.normal;
        }
        Explode(impact, normal);
    }
}
