using UnityEngine;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
public sealed class GrappleVisual : MonoBehaviour
{
    private GameObject rig;
    private Transform head, flash;
    private readonly Transform[] fingers = new Transform[3];
    private LineRenderer cable, glint;
    private Material steel, dark, light;
    private Quaternion approach;

    public static Vector3 Origin(Camera view)
    {
        return view.ViewportToWorldPoint(new Vector3(.23f, -.035f, Mathf.Max(.16f, view.nearClipPlane + .015f)));
    }

    public void Hide()
    {
        if (rig) rig.SetActive(false);
    }

    public void Draw(Camera view, Vector3 tip, float fixedSeconds)
    {
        if (!rig) Build();
        Vector3 start = Origin(view);
        Vector3 direction = (tip - start).normalized;
        if (!rig.activeSelf || fixedSeconds < 0)
            approach = Quaternion.LookRotation(direction, view.transform.up);
        rig.SetActive(true);
        head.SetPositionAndRotation(tip, approach);
        float open = Mathf.SmoothStep(0, 1, fixedSeconds / .09f);
        for (int i = 0; i < fingers.Length; i++)
            fingers[i].localRotation = Quaternion.Euler(0, 0, 120 * i) * Quaternion.Euler(-12 - 54 * open, 0, 0);
        flash.gameObject.SetActive(fixedSeconds >= 0 && fixedSeconds < .12f);
        flash.localScale = Vector3.one * (.32f * (1 - Mathf.Clamp01(fixedSeconds / .12f)));
        Vector3 end = head.TransformPoint(0, 0, -.27f);
        Vector3 edge = Vector3.Cross(direction, view.transform.forward).normalized * .006f
            - view.transform.forward * .002f;
        cable.SetPosition(0, start);
        cable.SetPosition(1, end);
        glint.SetPosition(0, start + edge);
        glint.SetPosition(1, end + edge);
    }

    private void Build()
    {
        rig = new GameObject("Grapple");
        rig.SetActive(false);
        steel = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(.53f, .63f, .72f) };
        steel.SetFloat("_Metallic", .75f);
        steel.SetFloat("_Smoothness", .72f);
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
        dark = new Material(unlit) { color = new Color(.055f, .09f, .12f) };
        light = new Material(unlit) { color = new Color(.18f, 1.5f, 1.6f) };
        cable = Line("Cable", dark, .016f);
        glint = Line("Cable rim", light, .0025f);
        head = new GameObject("Grapple head").transform;
        head.SetParent(rig.transform, false);
        Part(head, PrimitiveType.Cylinder, steel, new Vector3(0, 0, -.155f), new Vector3(.085f, .125f, .085f), 90);
        Part(head, PrimitiveType.Cylinder, light, new Vector3(0, 0, -.2f), new Vector3(.098f, .012f, .098f), 90);
        Part(head, PrimitiveType.Cylinder, dark, new Vector3(0, 0, -.09f), new Vector3(.12f, .036f, .12f), 90);
        for (int i = 0; i < fingers.Length; i++)
        {
            Transform pivot = new GameObject("Claw hinge").transform;
            pivot.SetParent(head, false);
            pivot.localPosition = new Vector3(0, 0, -.15f);
            fingers[i] = pivot;
            Part(pivot, PrimitiveType.Cube, steel, new Vector3(0, .043f, .086f), new Vector3(.034f, .035f, .18f), 0);
            Part(pivot, PrimitiveType.Cube, steel, new Vector3(0, .016f, .189f), new Vector3(.03f, .032f, .09f), 52);
        }
        flash = Part(head, PrimitiveType.Sphere, light, new Vector3(0, 0, -.07f), Vector3.one, 0);
    }

    private LineRenderer Line(string label, Material material, float width)
    {
        var line = new GameObject(label).AddComponent<LineRenderer>();
        line.transform.SetParent(rig.transform, false);
        line.sharedMaterial = material;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.widthMultiplier = width;
        line.positionCount = 2;
        line.useWorldSpace = true;
        return line;
    }

    private static Transform Part(Transform parent, PrimitiveType type, Material material,
        Vector3 localPosition, Vector3 size, float pitch)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        Collider collider = part.GetComponent<Collider>();
        collider.enabled = false;
        Destroy(collider);
        part.GetComponent<Renderer>().sharedMaterial = material;
        part.transform.SetParent(parent, false);
        part.transform.SetLocalPositionAndRotation(localPosition, Quaternion.Euler(pitch, 0, 0));
        part.transform.localScale = size;
        return part.transform;
    }

    private void OnDestroy()
    {
        if (rig) Destroy(rig);
        if (steel) Destroy(steel);
        if (dark) Destroy(dark);
        if (light) Destroy(light);
    }
}
