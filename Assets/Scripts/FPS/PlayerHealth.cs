using System;
using UnityEngine;

/// <summary>Damage receiver and ground position for the local FPS player.</summary>
[DisallowMultipleComponent]
public sealed class PlayerHealth : MonoBehaviour
{
    private const float RespawnInvulnerabilitySeconds = 3f;

    [SerializeField, Min(1f)] private float maxHealth = 100f;
    private CharacterController characterController;
    private double respawnInvulnerableUntil;

    public static PlayerHealth Instance { get; private set; }
    public float MaxHealth => maxHealth;
    public float CurrentHealth { get; private set; }
    public bool IsDead => CurrentHealth <= 0f;
    public event Action<PlayerHealth> Damaged;
    public event Action<PlayerHealth, Vector3> DamagedFrom;
    public event Action<PlayerHealth> Died;
    public event Action<PlayerHealth> Revived;
    private bool initialized;

    public Vector3 FeetPosition
    {
        get
        {
            if (characterController == null || !characterController.enabled) return transform.position;
            Bounds bounds = characterController.bounds;
            return new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Instance = null;

    private void Awake()
    {
        characterController = GetComponentInChildren<CharacterController>();
        CurrentHealth = Mathf.Max(1f, maxHealth);
        initialized = true;
    }

    private void OnEnable() => Instance = this;
    private void OnDisable()
    {
        if (Instance == this) Instance = null;
    }

    public void TakeDamage(float amount)
    {
        TakeDamage(amount, transform.position);
    }

    /// <summary>Applies damage and reports the world position of its source to the HUD.</summary>
    public void TakeDamage(float amount, Vector3 sourcePosition)
    {
        if (IsDead || amount <= 0f || Time.timeAsDouble < respawnInvulnerableUntil) return;
        CurrentHealth = Mathf.Max(0f, CurrentHealth - amount);
        Damaged?.Invoke(this);
        DamagedFrom?.Invoke(this, sourcePosition);
        if (IsDead) Died?.Invoke(this);
    }

    public void ResetHealth()
    {
        bool wasDead = IsDead;
        CurrentHealth = Mathf.Max(1f, maxHealth);
        if (initialized && wasDead)
        {
            respawnInvulnerableUntil = Time.timeAsDouble + RespawnInvulnerabilitySeconds;
            Revived?.Invoke(this);
        }
    }
}
