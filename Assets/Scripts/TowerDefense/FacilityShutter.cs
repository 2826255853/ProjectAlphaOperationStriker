using System.Collections.Generic;
using UnityEngine;

/// <summary>One independent, reusable security shutter shared by both control stations.</summary>
[DisallowMultipleComponent]
public sealed class FacilityShutter : MonoBehaviour
{
    // TODO(确认): 首版按开局 100 金币定价，之后按各路怪物密度调整。
    [SerializeField, Min(1)] private int cost = 25;
    [SerializeField, Min(1)] private int maxHealth = 300;
    [SerializeField, Min(1)] private float duration = 15f;
    [SerializeField, Min(1)] private float cooldown = 30f;
    [SerializeField, Min(.5f)] private float switchRange = 2.5f;
    [SerializeField] private BoxCollider barrier;
    [SerializeField] private Transform outsideSwitch, insideSwitch;
    [SerializeField] private MeshFilter curtain;
    [SerializeField] private Transform bottomRail;
    [SerializeField] private MeshRenderer signals;
    [SerializeField] private Material readyLight, closedLight, coolingLight;

    private static readonly List<FacilityShutter> Gates = new();
    private static readonly List<FacilityShutter> Barriers = new();
    private EconomyManager economy;
    private Mesh movingMesh;
    private Vector3[] original, vertices;
    private float travel;

    public Transform OutsideSwitch => outsideSwitch;
    public Transform InsideSwitch => insideSwitch;
    public int Cost => cost;
    public int MaxHealth => maxHealth;
    public float Duration => duration;

    public float Health { get; private set; }
    public float Remaining { get; private set; }
    public float CooldownRemaining { get; private set; }
    public bool Closed => Remaining > 0f;

    private void OnEnable()
    {
        Gates.Add(this);
        BindWallet();
    }

    private void BindWallet()
    {
        if (economy == EconomyManager.Instance) return;
        if (economy) economy.RunStarted -= ResetDoor;
        economy = EconomyManager.Instance;
        if (economy) economy.RunStarted += ResetDoor;
        ResetDoor(default);
    }

    private void OnDisable()
    {
        if (economy) economy.RunStarted -= ResetDoor;
        economy = null;
        Gates.Remove(this);
        ResetDoor(default);
    }

    private void OnDestroy()
    {
        if (movingMesh) Destroy(movingMesh);
    }

    private void ResetDoor(System.Guid run)
    {
        Remaining = CooldownRemaining = 0f;
        Health = maxHealth;
        Barriers.Remove(this);
        if (barrier) barrier.enabled = false;
        if (signals) signals.sharedMaterial = readyLight;
        if (travel > 0f) SetTravel(0f);
    }

    internal static FacilityShutter NearbySwitch()
    {
        PlayerHealth player = PlayerHealth.Instance;
        if (!player || player.IsDead || Time.timeScale <= 0f ||
            (GameFlowManager.Instance && GameFlowManager.Instance.CurrentResult != GameFlowManager.Result.Playing))
            return null;
#if ENABLE_DRONE_CODE
        if (DroneControlSession.ActiveSession && DroneControlSession.ActiveSession.IsDroneControlled) return null;
#endif
        Vector3 chest = player.FeetPosition + Vector3.up * 1.25f;
        foreach (var gate in Gates)
        {
            float side = Vector3.Dot(chest - gate.transform.position, gate.transform.forward);
            var station = side < 0f ? gate.outsideSwitch : gate.insideSwitch;
            if (station && Mathf.Abs(side) > .42f &&
                (station.position - chest).sqrMagnitude <= gate.switchRange * gate.switchRange)
                return gate;
        }
        return null;
    }

    public bool TryClose()
    {
        BindWallet();
        var wallet = EconomyManager.Instance;
        if (!isActiveAndEnabled || !barrier || Closed || CooldownRemaining > 0f || !wallet ||
            !wallet.TryReserve(cost, out var payment)) return false;
        using (payment)
        {
            if (!payment.Commit(false)) return false;
            Health = maxHealth;
            Remaining = duration;
            barrier.enabled = true;
            Barriers.Add(this);
            signals.sharedMaterial = closedLight;
            wallet.NotifyBalanceChanged();
            return true;
        }
    }

    public void TakeDamage(float amount)
    {
        if (!Closed || amount <= 0f) return;
        Health = Mathf.Max(0f, Health - amount);
        if (Health <= 0f) Release();
    }

    private void Release()
    {
        Remaining = 0f;
        CooldownRemaining = cooldown;
        Barriers.Remove(this);
        barrier.enabled = false;
        signals.sharedMaterial = coolingLight;
    }

    private void Update()
    {
        if (economy != EconomyManager.Instance) BindWallet();
        if (Closed)
        {
            Remaining -= Time.deltaTime;
            if (Remaining <= 0f) Release();
        }
        else if (CooldownRemaining > 0f)
        {
            CooldownRemaining = Mathf.Max(0f, CooldownRemaining - Time.deltaTime);
            if (CooldownRemaining == 0f) signals.sharedMaterial = readyLight;
        }
        float next = Mathf.MoveTowards(travel, Closed ? 1f : 0f, Time.deltaTime / .55f);
        if (next != travel) SetTravel(next);
    }

    // Feed rigid slats out of the drum. Clip hidden rows at the lintel without stretching the ribs.
    private void SetTravel(float value)
    {
        travel = value;
        float height = barrier.size.y;
        float lift = height * (1f - Mathf.SmoothStep(0f, 1f, value));
        bottomRail.localPosition = Vector3.up * lift;
        curtain.gameObject.SetActive(value > 0f);
        if (value <= 0f) return;
        if (!movingMesh)
        {
            movingMesh = curtain.mesh;
            movingMesh.MarkDynamic();
            original = movingMesh.vertices;
            vertices = new Vector3[original.Length];
        }
        for (int i = 0; i < vertices.Length; i++)
        {
            vertices[i] = original[i];
            vertices[i].y = Mathf.Min(height, original[i].y + lift);
        }
        movingMesh.vertices = vertices;
    }

    // Followers move by writing transforms. Sweep every segment, including short steps into a door waypoint.
    internal static FacilityShutter LimitStep(Vector3 start, Vector3 direction, Collider body, ref float distance)
    {
        if (Barriers.Count == 0) return null;
        Vector3 extents = body ? body.bounds.extents : Vector3.zero;
        FacilityShutter contact = null;
        foreach (var gate in Barriers)
        {
            Vector3 local = gate.transform.InverseTransformPoint(start);
            Vector3 velocity = gate.transform.InverseTransformDirection(direction);
            if (Mathf.Abs(velocity.z) < .0001f || local.z * velocity.z > 0f) continue;
            float depth = Mathf.Abs(gate.transform.forward.z) > .5f ? extents.z : extents.x;
            float clearance = gate.barrier.size.z * .5f + Mathf.Max(.25f, depth);
            float hit = Mathf.Max(0f, (Mathf.Abs(local.z) - clearance) / Mathf.Abs(velocity.z));
            if (hit > distance) continue;
            Vector3 point = local + velocity * hit;
            if (point.y >= gate.barrier.size.y || point.y + Mathf.Max(.5f, 2f * extents.y) < 0f ||
                Mathf.Abs(point.x) > gate.barrier.size.x * .5f + Mathf.Max(extents.x, extents.z)) continue;
            distance = hit;
            contact = gate;
        }
        return contact;
    }

    internal static bool Separates(Vector3 from, Vector3 to)
    {
        if (Barriers.Count == 0) return false;
        Vector3 delta = to - from;
        float distance = delta.magnitude;
        return LimitStep(from, delta.normalized, null, ref distance) != null;
    }
}
