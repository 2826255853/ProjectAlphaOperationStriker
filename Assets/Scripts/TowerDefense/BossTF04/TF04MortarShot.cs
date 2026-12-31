using UnityEngine;

/// <summary>Moving shell, launch plume, and spatial flight whistle for one TF-04 mortar round.</summary>
public sealed class TF04MortarShot : MonoBehaviour
{
    private const float BlastRadius = 5f;
    private const float PeakDamage = 100f;

    [SerializeField] private Transform shell;
    [SerializeField] private ParticleSystem tailSmoke;
    [SerializeField] private AudioSource flightWhistle;
    [SerializeField] private float shellSpeed = 36f;
    [SerializeField] private float arcHeight = 13f;
    private Vector3 start;
    private Vector3 target;
    private TF04MortarExplosion explosion;
    private float elapsed;
    private float duration;
    private bool combat;

    public void Launch(Vector3 impactPoint, TF04MortarExplosion impactEffect, bool combat = false)
    {
        start = transform.position;
        target = impactPoint;
        explosion = impactEffect;
        this.combat = combat;
        duration = Mathf.Max(.25f, Vector3.Distance(start, target) / shellSpeed);
        elapsed = 0f;
        if (flightWhistle != null) flightWhistle.Play();
        if (tailSmoke != null) tailSmoke.Play();
        UpdatePosition(0f);
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        float progress = Mathf.Clamp01(elapsed / duration);
        UpdatePosition(progress);
        if (flightWhistle != null)
        {
            float approach = Mathf.SmoothStep(.72f, 1f, progress);
            flightWhistle.volume = Mathf.Lerp(.72f, 1f, approach);
            flightWhistle.pitch = Mathf.Lerp(.88f, 1.08f, approach);
        }
        if (progress >= 1f) Impact();
    }

    private void UpdatePosition(float progress)
    {
        Vector3 direction = target - start;
        transform.position = Vector3.Lerp(start, target, progress) + Vector3.up * (4f * arcHeight * progress * (1f - progress));
        Vector3 tangent = direction + Vector3.up * (4f * arcHeight * (1f - 2f * progress));
        if (tangent.sqrMagnitude > .001f) transform.rotation = Quaternion.LookRotation(tangent.normalized);
        if (shell != null) shell.rotation = transform.rotation * Quaternion.Euler(90f, 0f, 0f);
    }

    private void Impact()
    {
        if (flightWhistle != null) flightWhistle.Stop();
        if (explosion != null) Instantiate(explosion, target, Quaternion.identity).Play();
        if (combat && !BossEntranceCinematicState.IsPlaying)
        {
            PlayerHealth player = PlayerHealth.Instance;
            if (player && player.isActiveAndEnabled && !player.IsDead)
            {
                float distance = Vector3.Distance(target, player.FeetPosition);
                float damage = PeakDamage * Mathf.Clamp01(1f - distance / BlastRadius);
                if (damage > 0f) player.TakeDamage(damage, target);
            }
        }
        Destroy(gameObject);
    }

    private void OnDisable()
    {
        if (flightWhistle != null) flightWhistle.Stop();
    }
}
