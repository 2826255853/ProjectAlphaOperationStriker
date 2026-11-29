using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Creates a small scorch mark where a hitscan weapon hits world geometry.</summary>
public sealed class BulletImpactMark : MonoBehaviour
{
    private const int TextureSize = 64;
    private const int MaximumVisibleMarks = 180;
    private const float HoldDuration = 4f;
    private const float FadeDuration = 2f;
    private const float MarkSize = 0.12f;
    private const float SurfaceOffset = 0.002f;

    private static readonly Queue<GameObject> ActiveMarks = new Queue<GameObject>();
    private static Material sharedMaterial;
    private static Texture2D sharedTexture;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private MaterialPropertyBlock propertyBlock;
    private Renderer markRenderer;
    private float elapsed;

    public static void Spawn(Vector3 point, Vector3 surfaceNormal)
    {
        if (!EnsureSharedMaterial())
        {
            return;
        }

        while (ActiveMarks.Count >= MaximumVisibleMarks)
        {
            GameObject oldest = ActiveMarks.Dequeue();
            if (oldest != null)
            {
                Destroy(oldest);
            }
        }

        Vector3 normal = surfaceNormal.sqrMagnitude > 0.0001f ? surfaceNormal.normalized : Vector3.up;
        // Unity's built-in Quad faces local -Z. Point its visible face out of the surface.
        Quaternion orientation = Quaternion.FromToRotation(Vector3.back, normal)
            * Quaternion.AngleAxis(Random.Range(0f, 360f), Vector3.forward);

        GameObject mark = GameObject.CreatePrimitive(PrimitiveType.Quad);
        mark.name = "Bullet Impact Mark";
        Destroy(mark.GetComponent<Collider>());
        mark.transform.SetPositionAndRotation(point + normal * SurfaceOffset, orientation);
        mark.transform.localScale = new Vector3(MarkSize, MarkSize, 1f);

        BulletImpactMark lifetime = mark.AddComponent<BulletImpactMark>();
        lifetime.Initialize();
        ActiveMarks.Enqueue(mark);
    }

    private void Initialize()
    {
        propertyBlock = new MaterialPropertyBlock();
        markRenderer = GetComponent<Renderer>();
        markRenderer.sharedMaterial = sharedMaterial;
        markRenderer.shadowCastingMode = ShadowCastingMode.Off;
        markRenderer.receiveShadows = false;
        markRenderer.lightProbeUsage = LightProbeUsage.Off;
        markRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        UpdateOpacity(1f);
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        if (elapsed >= HoldDuration + FadeDuration)
        {
            Destroy(gameObject);
            return;
        }

        if (elapsed > HoldDuration)
        {
            UpdateOpacity(1f - (elapsed - HoldDuration) / FadeDuration);
        }
    }

    private void UpdateOpacity(float opacity)
    {
        propertyBlock.Clear();
        Color tint = new Color(1f, 1f, 1f, Mathf.Clamp01(opacity));
        propertyBlock.SetColor(BaseColorId, tint);
        propertyBlock.SetColor(ColorId, tint);
        markRenderer.SetPropertyBlock(propertyBlock);
    }

    private static bool EnsureSharedMaterial()
    {
        if (sharedMaterial != null)
        {
            return true;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null)
        {
            shader = Shader.Find("Unlit/Transparent");
        }

        if (shader == null)
        {
            Debug.LogWarning("Bullet impact marks require a supported unlit shader.");
            return false;
        }

        sharedTexture = CreateImpactTexture();
        sharedMaterial = new Material(shader)
        {
            name = "Runtime Bullet Impact Mark",
            renderQueue = (int)RenderQueue.Transparent
        };
        sharedMaterial.SetTexture("_BaseMap", sharedTexture);
        sharedMaterial.SetTexture("_MainTex", sharedTexture);
        sharedMaterial.SetColor(BaseColorId, Color.white);
        sharedMaterial.SetColor(ColorId, Color.white);
        sharedMaterial.SetFloat("_Surface", 1f);
        sharedMaterial.SetFloat("_Blend", 0f);
        sharedMaterial.SetFloat("_ZWrite", 0f);
        sharedMaterial.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        sharedMaterial.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        sharedMaterial.SetOverrideTag("RenderType", "Transparent");
        sharedMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        sharedMaterial.DisableKeyword("_ALPHATEST_ON");
        return true;
    }

    private static Texture2D CreateImpactTexture()
    {
        Texture2D texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false, true)
        {
            name = "Runtime Bullet Impact Texture",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        Color[] pixels = new Color[TextureSize * TextureSize];
        for (int y = 0; y < TextureSize; y++)
        {
            float v = ((y + 0.5f) / TextureSize) * 2f - 1f;
            for (int x = 0; x < TextureSize; x++)
            {
                float u = ((x + 0.5f) / TextureSize) * 2f - 1f;
                float radius = Mathf.Sqrt((u * u + v * v) * 0.5f);
                float angle = Mathf.Atan2(v, u);
                float roughEdge = 0.105f
                    + Mathf.Sin(angle * 9f + 0.7f) * 0.008f
                    + Mathf.Sin(angle * 17f - 1.2f) * 0.004f;
                float edgeProgress = Mathf.InverseLerp(roughEdge - 0.008f, roughEdge + 0.008f, radius);
                float hole = 1f - Mathf.SmoothStep(0f, 1f, edgeProgress);
                float soot = Mathf.Clamp01((0.39f - radius) / 0.23f) * (1f - hole);
                float grain = 0.82f + 0.18f * Mathf.Sin(x * 1.7f + y * 2.3f);
                float alpha = Mathf.Max(hole * 0.98f, soot * grain * 0.32f);
                Color color = hole > 0.01f
                    ? new Color(0.012f, 0.01f, 0.009f, alpha)
                    : new Color(0.09f, 0.085f, 0.078f, alpha);
                pixels[y * TextureSize + x] = color;
            }
        }

        texture.SetPixels(pixels);
        texture.Apply(false, true);
        return texture;
    }
}
