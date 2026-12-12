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
        if (!visible || Event.current.type != EventType.Repaint) return;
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
