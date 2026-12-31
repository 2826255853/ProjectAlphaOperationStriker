using UnityEngine;

[DisallowMultipleComponent]
public sealed class GrappleHUD : MonoBehaviour
{
    private static readonly Color Cyan = VisorHud.Cyan;
    private static readonly Color Ink = VisorHud.Ink;
    private static readonly Color Cooling = VisorHud.Muted;
    private GUIStyle label;
    private Vector2 position;
    private bool visible;
    private float remaining, progress;
    private PlayerGrappleController grapple;
    private PlayerSkills skills;
    private readonly Badge hookBadge = new Badge(false);
    private readonly Badge sprintBadge = new Badge(true);

    private void Start()
    {
        grapple = GetComponent<PlayerGrappleController>();
        skills = GetComponent<PlayerSkills>();
    }

    private void OnDestroy()
    {
        hookBadge.Dispose();
        sprintBadge.Dispose();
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
        if (BossEntranceCinematicState.IsPlaying) return;
        if (Event.current.type != EventType.Repaint) return;
        if (grapple && grapple.ShowCooldownIcon)
        {
            hookBadge.Draw(0, grapple.CooldownRemaining, grapple.CooldownDuration);
            if (skills && skills.isActiveAndEnabled)
            {
                TimedSkill sprint = skills.Sprint;
                sprintBadge.Draw(92, sprint.Active ? 0 : sprint.CooldownRemaining, sprint.Cooldown,
                    sprint.Active ? sprint.ActiveProgress : -1);
            }
        }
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
            GUI.color = color;
            VisorHud.Label(timer, (Mathf.Ceil(remaining * 10) / 10).ToString("0.0") + "s", label);
        }
        else
        {
            GUI.color = VisorHud.Ice;
            VisorHud.Label(new Rect(1, 16, 23, 23), "Q", label);
        }
        GUI.color = previousColor;
        GUI.matrix = previous;
    }

    private sealed class Badge
    {
        private readonly bool runner;
        private bool lastActive;
        private GUIStyle countdown;
        private const int Size = 160;
        private Texture2D badge;
        private readonly Color32[] colors = new Color32[Size * Size];
        private readonly Color32[] pixels = new Color32[Size * Size];
        private readonly float[] angles = new float[Size * Size];
        private float lastFill = -1;

        public Badge(bool runner) => this.runner = runner;

        public void Dispose()
        {
            if (badge) Destroy(badge);
        }

        public void Draw(float offset, float seconds, float duration, float activeProgress = -1)
        {
            float fill = seconds > 0 && duration > 0 ? Mathf.Clamp01(1 - seconds / duration) : 1;
            bool active = activeProgress >= 0;
            if (active) fill = activeProgress;
            UpdateBadge(fill, active);
            Color tint = GUI.color;
            float scale = Mathf.Clamp(Screen.height / 1080f, .70f, 2f);
            Vector2 center = new Vector2((55f + offset) * scale, Screen.height - 142f * scale);
            using var projection = VisorHud.Project(new Rect(center - Vector2.one * (32f * scale), Vector2.one * (64f * scale)));
            GUI.matrix *= Matrix4x4.TRS(center, Quaternion.identity, new Vector3(scale, scale, 1));
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(-32, -32, 64, 64), badge);
            if (active || seconds > 0)
            {
                float angle = fill * 2 * Mathf.PI;
                Vector2 direction = new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle));
                Stroke(Vector2.zero, direction * (30 / HexRadius(direction)), VisorHud.Ice);
            }
            if (countdown == null)
            {
                countdown = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 19, fontStyle = FontStyle.Bold, padding = new RectOffset(),
                    alignment = TextAnchor.MiddleCenter, normal = { textColor = VisorHud.Ice }
                };
            }
            string digits = seconds > 0 ? Mathf.CeilToInt(seconds).ToString() : runner ? "F" : "Q";
            GUI.color = Color.white;
            VisorHud.Label(new Rect(21f, 10f, 36f, 26f), digits, countdown);
            GUI.color = tint;
        }

        // Distance in units of the circumradius of a point-up regular hexagon.
        private static float HexRadius(Vector2 p)
        {
            float x = Mathf.Abs(p.x) / Mathf.Sqrt(3);
            return Mathf.Max(2 * x, x + Mathf.Abs(p.y));
        }

        private void UpdateBadge(float fill, bool active)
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
            if (lastFill == fill && lastActive == active) return;
            for (int i = 0; i < pixels.Length; i++)
            {
                Color32 color = colors[i];
                if (active ? angles[i] < fill : angles[i] >= fill)
                {
                    byte gray = (byte)((color.r + 2 * color.g + color.b) / 6);
                    color.r = color.g = color.b = gray;
                }
                pixels[i] = color;
            }
            badge.SetPixels32(pixels);
            badge.Apply(false);
            lastFill = fill;
            lastActive = active;
        }

        private Color BadgeColor(Vector2 p)
        {
            float radius = HexRadius(p);
            if (radius > 1) return Color.clear;
            if (radius > .95f || radius > .84f && radius < .89f) return Ink;
            if (radius >= .89f) return Cyan;
            if (Glyph(p)) return VisorHud.Ice;
            const float edge = .05f;
            if (Glyph(p + Vector2.right * edge) || Glyph(p - Vector2.right * edge)
                || Glyph(p + Vector2.up * edge) || Glyph(p - Vector2.up * edge)) return Ink;
            return Color.clear;
        }

        private bool Glyph(Vector2 p)
        {
            if (runner) return IsRunner(p);
            // Eye, shank, curved lower jaw and inward-facing barb.
            float eye = Vector2.Distance(p, new Vector2(.12f, .44f));
            Vector2 bend = p - new Vector2(-.09f, -.2f);
            return Mathf.Abs(eye - .13f) < .052f ||
                (Mathf.Abs(p.x - .12f) < .066f && p.y >= -.2f && p.y < .34f) ||
                (bend.y <= 0 && Mathf.Abs(bend.magnitude - .21f) < .066f) ||
                (p.y > -.21f && p.y < .095f && p.x >= -.366f && p.x < -.27f - p.y * .85f);
        }

        private static bool IsRunner(Vector2 p)
        {
            Vector2 shoulder = new Vector2(.07f, .22f);
            Vector2 hip = new Vector2(-.1f, -.08f);
            Vector2 knee = new Vector2(.17f, -.17f);
            Vector2 backKnee = new Vector2(-.26f, -.31f);
            return Vector2.Distance(p, new Vector2(.2f, .445f)) < .122f ||
                Segment(p, shoulder, hip, .103f) ||
                Segment(p, shoulder, new Vector2(-.2f, .24f), .055f) ||
                Segment(p, new Vector2(-.2f, .24f), new Vector2(-.36f, .06f), .055f) ||
                Segment(p, shoulder, new Vector2(.26f, .03f), .055f) ||
                Segment(p, new Vector2(.26f, .03f), new Vector2(.44f, .17f), .055f) ||
                Segment(p, hip, knee, .074f) ||
                Segment(p, knee, new Vector2(.27f, -.47f), .065f) ||
                Segment(p, hip, backKnee, .072f) ||
                Segment(p, backKnee, new Vector2(-.5f, -.24f), .061f);
        }

        private static bool Segment(Vector2 p, Vector2 a, Vector2 b, float radius)
        {
            Vector2 line = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, line) / line.sqrMagnitude);
            return (p - a - t * line).sqrMagnitude <= radius * radius;
        }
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
