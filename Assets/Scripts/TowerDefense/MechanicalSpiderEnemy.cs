using UnityEngine;

/// <summary>Attack presentation and target damage for the mechanical spider.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(GroundEnemyCombat), typeof(EnemyHealth))]
public sealed class MechanicalSpiderEnemy : MonoBehaviour, IEnemyPoolResettable
{
    [SerializeField] private Transform leftPincer;
    [SerializeField] private Transform rightPincer;
    [SerializeField] private Transform leftSaw;
    [SerializeField] private Transform rightSaw;
    [SerializeField] private Renderer[] heatVents;
    [SerializeField] private Renderer eyes;
    [SerializeField] private Transform dorsalPlate;
    private const float OpenAngle = 60f;
    private MaterialPropertyBlock eyeProperties;
    private Quaternion closedPlateRotation;
    private Vector3 hingeAxis;
    private float plateAngle;
    private bool alert;
    [SerializeField, Min(0.05f)] private float attackInterval = 1.4f;
    [SerializeField, Min(1f)] private float ventPulseSpeed = 2.5f;

    private GroundEnemyCombat combat;
    private EnemyHealth health;
    private Vector3[] pincerRestPositions;
    private Vector3[] sawRestRotations;
    private float pulsePhase;
    private float strikeRemaining;
    private Vector3 strikeDirection;
    private MaterialPropertyBlock ventProperties;

    private void Awake()
    {
        combat = GetComponent<GroundEnemyCombat>();
        health = GetComponent<EnemyHealth>();
        ventProperties = new MaterialPropertyBlock();
        eyeProperties = new MaterialPropertyBlock();
        if (dorsalPlate != null)
        {
            closedPlateRotation = dorsalPlate.localRotation;
            hingeAxis = dorsalPlate.parent.InverseTransformDirection(transform.right);
        }
        if (combat != null) combat.Attacked += HandleAttacked;
        CacheWeaponPose();
    }

    private void OnDestroy()
    {
        if (combat != null) combat.Attacked -= HandleAttacked;
    }

    public void ResetForPool()
    {
        alert = false;
        plateAngle = 0f;
        pulsePhase = 0f;
        strikeRemaining = 0f;
        strikeDirection = default;
        if (eyes != null) eyes.SetPropertyBlock(null);
        if (dorsalPlate != null) dorsalPlate.localRotation = closedPlateRotation;
        Transform[] pincers = { leftPincer, rightPincer };
        if (pincerRestPositions != null)
        {
            for (int i = 0; i < pincers.Length && i < pincerRestPositions.Length; i++)
                if (pincers[i] != null) pincers[i].localPosition = pincerRestPositions[i];
        }
        Transform[] saws = { leftSaw, rightSaw };
        if (sawRestRotations != null)
        {
            for (int i = 0; i < saws.Length && i < sawRestRotations.Length; i++)
                if (saws[i] != null) saws[i].localEulerAngles = sawRestRotations[i];
        }
    }

    private void Update()
    {
        UpdateAlertPose(Time.deltaTime);
        pulsePhase += Time.deltaTime * ventPulseSpeed;
        float pulse = 0.62f + Mathf.Sin(pulsePhase) * 0.28f;
        if (heatVents == null) return;

        foreach (Renderer vent in heatVents)
        {
            if (vent == null) continue;
            vent.GetPropertyBlock(ventProperties);
            ventProperties.SetColor("_EmissionColor", new Color(1f, 0.13f, 0.025f) * pulse);
            vent.SetPropertyBlock(ventProperties);
        }

        UpdateWeaponPose();
    }

    private void UpdateAlertPose(float deltaTime)
    {
        bool hasTarget = combat.CurrentTarget != null && !health.IsDead;
        if (alert != hasTarget)
        {
            alert = hasTarget;
            if (eyes != null)
            {
                if (alert)
                {
                    eyeProperties.SetColor("_BaseColor", new Color(0.92f, 0.018f, 0.008f));
                    eyeProperties.SetColor("_EmissionColor", new Color(2.8f, 0.012f, 0.004f));
                }
                eyes.SetPropertyBlock(alert ? eyeProperties : null);
            }
        }
        if (dorsalPlate == null) return;
        float targetAngle = hasTarget ? OpenAngle : 0f;
        if (plateAngle == targetAngle) return;
        plateAngle = Mathf.MoveTowards(plateAngle, targetAngle, deltaTime * 90f);
        dorsalPlate.localRotation = Quaternion.AngleAxis(plateAngle, hingeAxis) * closedPlateRotation;
    }

    private void HandleAttacked(GroundEnemyCombat sender, Transform target)
    {
        if (target == null || health == null || health.IsDead) return;
        strikeDirection = transform.InverseTransformPoint(target.position).normalized;
        strikeRemaining = attackInterval;
    }

    private void CacheWeaponPose()
    {
        Transform[] pincers = { leftPincer, rightPincer };
        pincerRestPositions = new Vector3[pincers.Length];
        for (int i = 0; i < pincers.Length; i++)
            if (pincers[i] != null) pincerRestPositions[i] = pincers[i].localPosition;

        Transform[] saws = { leftSaw, rightSaw };
        sawRestRotations = new Vector3[saws.Length];
        for (int i = 0; i < saws.Length; i++)
            if (saws[i] != null) sawRestRotations[i] = saws[i].localEulerAngles;
    }

    private void UpdateWeaponPose()
    {
        strikeRemaining = Mathf.Max(0f, strikeRemaining - Time.deltaTime * health.AttackSpeedMultiplier);
        float progress = strikeRemaining > 0f ? strikeRemaining / attackInterval : 0f;
        float strike = Mathf.Sin(progress * Mathf.PI);
        Transform[] pincers = { leftPincer, rightPincer };
        for (int i = 0; i < pincers.Length; i++)
        {
            if (pincers[i] == null) continue;
            Vector3 direction = strikeDirection.sqrMagnitude > 0.001f ? strikeDirection : Vector3.forward;
            Vector3 reach = transform.TransformVector(direction * (0.32f * strike));
            pincers[i].localPosition = pincerRestPositions[i] + pincers[i].parent.InverseTransformVector(reach);
        }

        Transform[] saws = { leftSaw, rightSaw };
        for (int i = 0; i < saws.Length; i++)
        {
            if (saws[i] == null) continue;
            Vector3 spin = sawRestRotations[i];
            float sawSpin = strikeRemaining > 0f ? 640f * (1f - progress) : 0f;
            saws[i].localRotation = Quaternion.Euler(spin + new Vector3(0f, 0f, sawSpin));
        }
    }
}
