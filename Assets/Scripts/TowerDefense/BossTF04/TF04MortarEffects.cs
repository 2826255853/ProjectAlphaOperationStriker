using UnityEngine;

/// <summary>Combat and audiovisual cues for the TF-04 twin mortar launchers.</summary>
[DisallowMultipleComponent]
public sealed class TF04MortarEffects : MonoBehaviour
{
    private const float SlotCooldown = 5f;
    private const float CombatRange = 20f;
    private const float CombatHeight = 20f;
    private const float LandingSpreadRadius = 8f;

    [SerializeField] private Transform leftMuzzle;
    [SerializeField] private Transform rightMuzzle;
    [SerializeField] private TF04MortarMuzzleFlash muzzlePrefab;
    [SerializeField] private TF04MortarShot shotPrefab;
    [SerializeField] private TF04MortarExplosion explosionPrefab;

    private EnemyInstance enemy;
    private float leftReadyAt;
    private float rightReadyAt;

    private void Awake() => enemy = GetComponent<EnemyInstance>();

    private void Update()
    {
        if (!enemy || enemy.Resolution != EnemyInstance.ResolutionState.Alive ||
            enemy.Health.IsProtected || BossEntranceCinematicState.IsPlaying || Time.deltaTime <= 0f) return;

        float now = Time.time;
        if (now < leftReadyAt && now < rightReadyAt) return;

        PlayerHealth player = PlayerHealth.Instance;
        if (!player || !player.isActiveAndEnabled || player.IsDead) return;
        Vector3 target = player.FeetPosition;
        Vector3 offset = target - transform.position;
        if (Mathf.Abs(offset.y) > CombatHeight) return;

        offset.y = 0f;
        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        if (offset.sqrMagnitude > CombatRange * CombatRange || Vector3.Dot(forward, offset) < -.0001f) return;

        if (now >= leftReadyAt && Fire(leftMuzzle, target, combat: true)) leftReadyAt = now + SlotCooldown;
        if (now >= rightReadyAt && Fire(rightMuzzle, target, combat: true)) rightReadyAt = now + SlotCooldown;
    }

    public void FireLeft(Vector3 target) => Fire(leftMuzzle, target);
    public void FireRight(Vector3 target) => Fire(rightMuzzle, target);

    public void Explode(Vector3 position, Vector3 normal)
    {
        if (!Application.isPlaying || explosionPrefab == null) return;
        Instantiate(explosionPrefab, position, Quaternion.LookRotation(normal)).Play();
    }

    private bool Fire(Transform muzzle, Vector3 target, bool combat = false)
    {
        if (!Application.isPlaying || !isActiveAndEnabled || !muzzle || !muzzlePrefab || !shotPrefab) return false;
        if (combat && !muzzle.gameObject.activeInHierarchy) return false;
        if (combat)
        {
            Vector2 spread = Random.insideUnitCircle * LandingSpreadRadius;
            target += new Vector3(spread.x, 0f, spread.y);
        }

        Instantiate(muzzlePrefab, muzzle.position, muzzle.rotation).Play();
        Instantiate(shotPrefab, muzzle.position, muzzle.rotation).Launch(target, explosionPrefab, combat);
        return true;
    }
}
