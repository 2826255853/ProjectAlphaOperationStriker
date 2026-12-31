using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Travels to the locked impact point, then suppresses traps within the visible sphere.</summary>
[DefaultExecutionOrder(-100)]
internal sealed class EmpTrapField : MonoBehaviour
{
    private const float Duration = 5f;
    private const float TravelSpeed = 32f;
    private const float PulseDiameter = 0.6f;

    private readonly HashSet<TrapInstance> affected = new();
    private readonly List<TrapInstance> leaving = new();
    private Transform visual;
    private Vector3 destination;
    private float radius;
    private float expiresAt;
    private bool hasImpacted;

    internal Material DisabledTrapMaterial { get; private set; }

    internal static void Launch(Scene scene, Vector3 start, Vector3 destination, float radius,
        Material fieldMaterial, Material disabledTrapMaterial)
    {
        var root = new GameObject("EM-07 EMP");
        SceneManager.MoveGameObjectToScene(root, scene);
        root.transform.position = start;
        var field = root.AddComponent<EmpTrapField>();
        field.destination = destination;
        field.radius = radius;
        field.DisabledTrapMaterial = disabledTrapMaterial;

        var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere.name = "EMP Surface";
        sphere.transform.SetParent(root.transform, false);
        sphere.transform.localScale = Vector3.one * PulseDiameter;
        var collider = sphere.GetComponent<Collider>();
        collider.enabled = false;
        Destroy(collider);
        var renderer = sphere.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = fieldMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        field.visual = sphere.transform;
    }

    private void Update()
    {
        if (!hasImpacted)
        {
            transform.position = Vector3.MoveTowards(transform.position, destination, TravelSpeed * Time.deltaTime);
            if (transform.position != destination) return;
            hasImpacted = true;
            expiresAt = Time.time + Duration;
            visual.localScale = Vector3.one * (radius * 2f);
        }

        if (Time.time >= expiresAt)
        {
            ReleaseTraps();
            Destroy(gameObject);
            return;
        }

        foreach (TrapInstance trap in TrapInstance.ActiveTraps)
        {
            if (!Contains(trap)) continue;
            affected.Add(trap);
            trap.EnterEmpField(this);
        }

        leaving.Clear();
        foreach (TrapInstance trap in affected)
            if (!Contains(trap)) leaving.Add(trap);
        foreach (TrapInstance trap in leaving)
        {
            if (trap) trap.ExitEmpField(this);
            affected.Remove(trap);
        }
    }

    private bool Contains(TrapInstance trap) => trap && trap.isActiveAndEnabled && !trap.IsDestroyed
        && (trap.transform.position - destination).sqrMagnitude <= radius * radius;

    private void OnDisable() => ReleaseTraps();

    private void ReleaseTraps()
    {
        foreach (TrapInstance trap in affected)
            if (trap) trap.ExitEmpField(this);
        affected.Clear();
        leaving.Clear();
    }
}
