using System.Collections.Generic;
using UnityEngine;

/// <summary>A friendly trap projectile with health that enemy air defense can engage.</summary>
public abstract class TrapAirborneProjectile : MonoBehaviour
{
    private static readonly HashSet<TrapAirborneProjectile> activeProjectiles = new();

    internal static IReadOnlyCollection<TrapAirborneProjectile> ActiveProjectiles => activeProjectiles;
    internal TF04AirMissile AssignedInterceptor { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => activeProjectiles.Clear();

    public abstract bool IsTargetable { get; }
    public abstract Vector3 Velocity { get; }
    public abstract void TakeDamage(float amount);

    protected virtual void OnEnable() => activeProjectiles.Add(this);
    protected virtual void OnDisable() => activeProjectiles.Remove(this);
}
