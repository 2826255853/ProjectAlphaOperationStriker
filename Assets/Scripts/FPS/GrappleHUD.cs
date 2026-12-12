using UnityEngine;

[DisallowMultipleComponent]
public sealed class GrappleHUD : MonoBehaviour
{
    private static readonly Color Cyan = new Color32(88, 252, 247, 255);
    private static readonly Color Ink = new Color32(5, 21, 30, 232);
    private static readonly Color Cooling = new Color32(185, 198, 204, 255);
    private GUIStyle label;
    private Vector2 position;
    private bool visible;
    private float remaining, progress;
    private PlayerGrappleController grapple;
    private GUIStyle countdown;
    private const int Size = 160;
    private Texture2D badge;
    private readonly Color32[] colors = new Color32[Size * Size];
    private readonly Color32[] pixels = new Color32[Size * Size];
    private readonly float[] angles = new float[Size * Size];
    private float lastFill = -1;

    private void Start() => grapple = GetComponent<PlayerGrappleController>();

    private void OnDestroy()
    {
        if (badge) Destroy(badge);
    }

    public void Hide() => visible = false;

    public void Show(Camera view, Vector3 anchor, float seconds, float duration)
    {
        Vector3 screen = view.WorldToScreenPoint(anchor);
        visible = screen.z > 0 && view.pixelRect.Contains(screen);
        position = new Vector2(screen.x, Screen.height - screen.y);
        remaining = seconds;
        progress = seconds > 0 ? 1 - seconds / duration : 1;
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        if (grapple && grapple.ShowCooldownIcon)
            DrawBadge(grapple.CooldownRemaining, grapple.CooldownDuration);
        if (!visible) return;
        label ??= new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter, fontSize = 14, fontStyle = FontStyle.Bold,
            padding = new RectOffset(), normal = { textColor = Color.white }
        };
        Matrix4x4 previous = GUI.matrix;
        Color previousColor = GUI.color;
        float scale = Mathf.Max(1f, Screen.height / 1080f);
        GUI.matrix = Matrix4x4.TRS(position, Quaternion.identity, new Vector3(scale, scale, 1));
        Color color = remaining > 0 ? Cooling : Cyan;
        for (int i = 0; i < 4; i++)
            Stroke(Arc(i, 4, 6), Arc(i + 1, 4, 6), color);

        // Hook shank, curved tip and eye, centred 28 pixels below the marker.
        Vector2 hook = new Vector2(-14, 28);
        Stroke(hook + new Vector2(2, -7), hook + new Vector2(2, 3), color);
        Stroke(hook + new Vector2(2, 3), hook + new Vector2(-2, 7), color);
        Stroke(hook + new Vector2(-2, 7), hook + new Vector2(-7, 4), color);
        Stroke(hook + new Vector2(-7, 4), hook + new Vector2(-7, -1), color);
        Stroke(hook + new Vector2(-7, -1), hook + new Vector2(-4, 1), color);
        Ring(hook + new Vector2(2, -9), 3, 10, 1, color);

        if (remaining > 0)
        {
            Ring(hook, 15, 40, progress, color);
            Rect timer = new Rect(5, 18, 39, 21);
            Box(timer, Ink);
            GUI.color = color;
            GUI.Label(timer, (Mathf.Ceil(remaining * 10) / 10).ToString("0.0") + "s", label);
        }
        else
        {
            Box(new Rect(0, 16, 25, 24), Ink);
            Box(new Rect(1, 17, 23, 22), color);
            Box(new Rect(2, 18, 21, 20), Ink);
            GUI.color = Color.white;
            GUI.Label(new Rect(1, 16, 23, 23), "Q", label);
        }
        GUI.color = previousColor;
        GUI.matrix = previous;
    }

    private void DrawBadge(float seconds, float duration)
    {
        float fill = seconds > 0 && duration > 0 ? Mathf.Clamp01(1 - seconds / duration) : 1;
        UpdateBadge(fill);
        Matrix4x4 matrix = GUI.matrix;
        Color tint = GUI.color;
        float scale = Mathf.Clamp(Screen.height / 1080f, .75f, 2f);
        GUI.matrix = Matrix4x4.TRS(new Vector3(72 * scale, Screen.height * .56f, 0),
            Quaternion.identity, new Vector3(scale, scale, 1));
        GUI.color = Color.white;
        GUI.DrawTexture(new Rect(-40, -40, 80, 80), badge);
        if (seconds > 0)
        {
            float angle = fill * 2 * Mathf.PI;
            Vector2 direction = new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle));
            Stroke(Vector2.zero, direction * (38 / HexRadius(direction)), Color.white);
            countdown ??= new GUIStyle(GUI.skin.label)
            {
                fontSize = 22, fontStyle = FontStyle.Bold, padding = new RectOffset(),
                alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white }
            };
            string digits = Mathf.CeilToInt(seconds).ToString();
            Rect timer = new Rect(30, 25, Mathf.Max(26, countdown.CalcSize(new GUIContent(digits)).x + 8), 26);
            Box(timer, Color.black);
            GUI.color = Color.white;
            GUI.Label(timer, digits, countdown);
        }
        GUI.matrix = matrix;
        GUI.color = tint;
    }

    // Distance in units of the circumradius of a point-up regular hexagon.
    private static float HexRadius(Vector2 p)
    {
        float x = Mathf.Abs(p.x) / Mathf.Sqrt(3);
        return Mathf.Max(2 * x, x + Mathf.Abs(p.y));
    }

    private void UpdateBadge(float fill)
    {
        if (!badge)
        {
            badge = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave
            };
            for (int i = 0; i < pixels.Length; i++)
            {
                Vector2 p = new Vector2(i % Size + .5f, i / Size + .5f) / Size * 2 - Vector2.one;
                colors[i] = BadgeColor(p);
                angles[i] = Mathf.Repeat(Mathf.Atan2(p.x, p.y) / (2 * Mathf.PI), 1);
            }
            lastFill = -1;
        }
        if (lastFill == fill) return;
        for (int i = 0; i < pixels.Length; i++)
        {
            Color32 color = colors[i];
            if (angles[i] >= fill)
            {
                byte gray = (byte)((color.r + 2 * color.g + color.b) / 6);
                color.r = color.g = color.b = gray;
            }
            pixels[i] = color;
        }
        badge.SetPixels32(pixels);
        badge.Apply(false);
        lastFill = fill;
    }

    private static Color BadgeColor(Vector2 p)
    {
        float radius = HexRadius(p);
        if (radius > 1) return Color.clear;
        if (radius > .95f || radius > .82f && radius < .87f) return Ink;
        if (radius >= .87f) return Cyan;

        // Eye, shank, curved lower jaw and inward-facing barb.
        float eye = Vector2.Distance(p, new Vector2(.12f, .44f));
        Vector2 bend = p - new Vector2(-.09f, -.2f);
        bool hook = Mathf.Abs(eye - .13f) < .052f ||
            (Mathf.Abs(p.x - .12f) < .066f && p.y >= -.2f && p.y < .34f) ||
            (bend.y <= 0 && Mathf.Abs(bend.magnitude - .21f) < .066f) ||
            (p.y > -.21f && p.y < .095f && p.x >= -.366f && p.x < -.27f - p.y * .85f);
        if (hook) return new Color32(184, 255, 247, 255);
        return Color.Lerp(new Color32(6, 38, 58, 255), new Color32(0, 143, 157, 255), (p.y + 1) * .5f);
    }

    private static Vector2 Arc(int i, int count, float radius)
    {
        float angle = 2 * Mathf.PI * i / count;
        return new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle)) * radius;
    }

    private static void Ring(Vector2 center, float radius, int count, float fraction, Color color)
    {
        for (int i = 0; i < count * fraction; i++)
            Stroke(center + Arc(i, count, radius), center + Arc(i + 1, count, radius), color);
    }

    private static void Stroke(Vector2 a, Vector2 b, Color color)
    {
        Matrix4x4 previous = GUI.matrix;
        Vector2 delta = b - a;
        GUI.matrix *= Matrix4x4.TRS(a, Quaternion.Euler(0, 0,
            Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg), Vector3.one);
        Box(new Rect(-1, -2, delta.magnitude + 2, 4), Ink);
        Box(new Rect(-.5f, -1, delta.magnitude + 1, 2), color);
        GUI.matrix = previous;
    }

    private static void Box(Rect rect, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
    }
}
