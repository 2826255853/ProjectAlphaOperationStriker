using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Shared pigments and projection for the in-game visor. Aim-space graphics stay unprojected.</summary>
internal static class VisorHud
{
    public static readonly Color Ink = new Color32(0x08, 0x13, 0x1E, 255);
    public static readonly Color Steel = new Color32(0x12, 0x25, 0x36, 255);
    public static readonly Color Navy = new Color32(0x1D, 0x3D, 0x57, 255);
    public static readonly Color Blue = new Color32(0x25, 0x89, 0xD8, 255);
    public static readonly Color Cyan = new Color32(0x55, 0xBF, 0xFF, 255);
    public static readonly Color Ice = new Color32(0xDC, 0xE8, 0xF2, 255);
    public static readonly Color Muted = new Color32(0x82, 0x95, 0xA8, 255);

    public static Color WithAlpha(Color color, float alpha)
    {
        color.a = alpha;
        return color;
    }

    private static float impactTime;
    private static float amplitude;
    private static float duration;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void ClearImpact() => amplitude = 0f;

    // One finite, damped pulse. A new movement replaces the old one, never stacks with it.
    private static void Pulse(float pixels, float seconds)
    {
        impactTime = Time.unscaledTime;
        amplitude = pixels;
        duration = seconds;
    }

    private static float Motion
    {
        get
        {
            if (amplitude == 0f) return 0f;
            float t = (Time.unscaledTime - impactTime) / duration;
            if (t >= 1f || t < 0f || Time.timeScale <= 0f || GameStartMenu.CursorOwned
                || TrapSelectionMenu.IsOpen || BossEntranceCinematicState.IsPlaying)
            {
                ClearImpact();
                return 0f;
            }
            return amplitude * Mathf.Cos(t * Mathf.PI * 2.25f) * (1f - t) * (1f - t);
        }
    }

    // Each movement driver tracks its own last free-flight peak. The package can touch
    // down in its horizontal pass, before our vertical Move gets its collision flags.
    internal struct Flight
    {
        private bool airborne;
        private float peak;

        public void Reset()
        {
            airborne = false;
            ClearImpact();
        }

        public void Moved(float before, float after, bool grounded, float launchSpeed)
        {
            if (Time.deltaTime <= 0f || TrapSelectionMenu.IsOpen ||
                (PlayerHealth.Instance != null && PlayerHealth.Instance.IsDead))
            {
                Reset();
                return;
            }
            if (launchSpeed > 0f && after > before)
            {
                Pulse(-Mathf.Min(3.25f, launchSpeed * .34f), .135f);
                peak = after;
                airborne = true;
            }
            if (!grounded)
            {
                peak = Mathf.Max(airborne ? peak : before, after);
                airborne = true;
                return;
            }
            if (!airborne) return;
            airborne = false;
            // TODO(确认): Ignore steps and a normal 1.1 m jump. Cap the response at a 7 m fall.
            float strength = Mathf.InverseLerp(1.3f, 7f, peak - after);
            if (strength > 0f) Pulse(Mathf.Lerp(2f, 6f, strength), Mathf.Lerp(.16f, .22f, strength));
        }
    }

    // Approximate the curved surface by its local tangent at each readout. A quadratic
    // inset and its slope keep adjacent readouts on one arc without bending glyphs.
    // The arc bends away from the player: edge readouts pull toward the screen centre.
    private static Vector2 Offset(Vector2 p) =>
        new Vector2(-5f * p.x * p.y * p.y, Motion - 15f * p.y * p.x * p.x);

    private static Vector3 Scale(Vector2 p) =>
        new Vector3(1f - .032f * p.x * p.x, 1f - .014f * p.y * p.y, 1f);

    public static void Project(RectTransform rect, Vector2 restPosition, Vector2 normalized)
    {
        rect.anchoredPosition = restPosition + Offset(normalized);
        rect.localRotation = Quaternion.Euler(0f, 0f, 1.8f * normalized.x * normalized.y);
        rect.localScale = Scale(normalized);
    }

    public static Projection Project(Rect bounds) => new Projection(bounds);

    internal readonly struct Projection : System.IDisposable
    {
        private readonly Matrix4x4 original;

        public Projection(Rect bounds)
        {
            original = GUI.matrix;
            Vector2 center = bounds.center;
            Vector2 p = new Vector2(2f * center.x / Screen.width - 1f, 1f - 2f * center.y / Screen.height);
            Vector2 offset = Offset(p) * Mathf.Clamp(Screen.height / 1080f, .65f, 2f);
            offset.y = -offset.y;
            Matrix4x4 tangent = Matrix4x4.Scale(Scale(p));
            tangent.m10 = -.0314f * p.x * p.y;
            tangent.m01 = -.011f * p.x * p.y;
            GUI.matrix = original * Matrix4x4.Translate(center + offset) * tangent * Matrix4x4.Translate(-center);
        }

        public void Dispose() => GUI.matrix = original;
    }

    public static void Line(Rect rect, Color color)
    {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = previous;
    }

    public static void Label(Rect rect, string text, GUIStyle style)
    {
        if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(text)) return;
        Color glyph = style.normal.textColor;
        Color previous = GUI.color;
        style.normal.textColor = Ink;
        GUI.color = new Color(1f, 1f, 1f, previous.a * glyph.a * .9f);
        Rect edge = rect;
        edge.position += new Vector2(-1f, -1f);
        GUI.Label(edge, text, style);
        edge.position = rect.position + new Vector2(1f, 1.5f);
        GUI.Label(edge, text, style);
        GUI.color = previous;
        style.normal.textColor = glyph;
        GUI.Label(rect, text, style);
    }

    public static void Shadow(Graphic graphic)
    {
        if (graphic is TMP_Text text)
        {
            text.outlineColor = Ink;
            text.outlineWidth = .22f;
            return;
        }
        var shadow = graphic.gameObject.AddComponent<UnityEngine.UI.Shadow>();
        shadow.effectColor = Ink;
        shadow.effectDistance = new Vector2(1f, -1.5f);
    }
}
