#if UNITY_EDITOR
using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AlphaStriker.Cinematics
{
    // Only attached in the dedicated preview scene. Keeps internal game types out of the Editor assembly.
    public sealed class AfterThunderView : MonoBehaviour
    {
        public Camera eye;
        public bool CanLook { get; private set; } = true;
        public string BossName { get; private set; }
        public float Seconds { get; set; } = -1;
        public Vector3 Shake { get; set; }
        public event Action<int, Pose> Contact;
        TF04FoundryBossMovement walker;
        Vector3 savedPosition;
        Quaternion savedRotation;
        float savedFov;
        CursorLockMode savedLock;
        bool savedVisible;
        GUIStyle radio, nameplate, identifier;

        public void Bind(TF04FoundryBossMovement actor)
        {
            Unbind();
            walker = actor;
            walker.FootTouchedDown += Land;
            string label = walker.GetComponent<EnemyInstance>()?.DisplayName;
            BossName = string.IsNullOrWhiteSpace(label) ? "雷鸣工厂守卫" : label;
        }

        void Land(int index, Pose foot) => Contact?.Invoke(index, foot);
        public void Settle() => walker.SettleFeet();
        public void Compress(float amount) => walker.LowerBody(amount);

        public void Unbind()
        {
            if (walker) walker.FootTouchedDown -= Land;
            walker = null;
            Seconds = -1;
            Shake = Vector3.zero;
            if (eye) eye.transform.localPosition = Vector3.zero;
            Release();
        }

        public void Take(Transform dolly)
        {
            if (!CanLook) return;
            savedPosition = transform.position;
            savedRotation = transform.rotation;
            savedFov = eye.fieldOfView;
            savedLock = Cursor.lockState;
            savedVisible = Cursor.visible;
            CanLook = false;
            eye.transform.SetParent(dolly, false);
            eye.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        }

        public void Release()
        {
            if (CanLook) return;
            transform.SetPositionAndRotation(savedPosition, savedRotation);
            if (eye)
            {
                eye.fieldOfView = savedFov;
                eye.transform.SetParent(transform, false);
                eye.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            }
            CanLook = true;
            Cursor.lockState = savedLock;
            Cursor.visible = savedVisible;
        }

        public void Look(Vector2 delta)
        {
            if (!CanLook || delta == Vector2.zero) return;
            Vector3 angles = transform.eulerAngles;
            float pitch = Mathf.DeltaAngle(0, angles.x);
            transform.rotation = Quaternion.Euler(Mathf.Clamp(pitch - delta.y, -84, 84), angles.y + delta.x, 0);
        }

        void Update()
        {
            if (!Application.isFocused || Mouse.current == null) return;
            var mouse = Mouse.current;
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else if (CanLook && mouse.leftButton.wasPressedThisFrame)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            if (Cursor.lockState == CursorLockMode.Locked)
                Look(mouse.delta.ReadValue() * .105f);
        }

        void LateUpdate()
        {
            if (CanLook && eye) eye.transform.localPosition = Shake;
        }

        void OnGUI()
        {
            float t = Seconds;
            if (t < 0 || Event.current.type != EventType.Repaint) return;
            if (radio == null)
            {
                radio = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 32, fontStyle = FontStyle.Bold };
                nameplate = new GUIStyle(radio) { alignment = TextAnchor.MiddleLeft, fontSize = 38 };
                identifier = new GUIStyle(nameplate) { fontSize = 19 };
            }
            var matrix = GUI.matrix;
            var color = GUI.color;
            float scale = Mathf.Min(Screen.width / 1920f, Screen.height / 1080f);
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 1920 * scale) / 2,
                (Screen.height - 1080 * scale) / 2, 0), Quaternion.identity, Vector3.one * scale);
            if (t < 2 || (t >= 6 && t < 7.85f))
            {
                float a = t < 2 ? Fade(t, .32f, 1.72f) : Fade(t, 6.23f, 7.77f);
                string text = t < 2 ? "支援已抵达。" : "……还有第二波。";
                GUI.color = new Color(0,0,0,.96f*a);
                GUI.Label(new Rect(360,897,1200,60), text, radio);
                GUI.color = new Color(.96f,.99f,1,a);
                GUI.Label(new Rect(360,894,1200,60), text, radio);
            }
            if (t > 27.5f)
            {
                float a = Mathf.SmoothStep(0,1,Mathf.InverseLerp(27.5f,27.8f,t)) *
                    Mathf.SmoothStep(1,0,Mathf.InverseLerp(29,29.83f,t));
                float width = Mathf.Max(320, nameplate.CalcSize(new GUIContent(BossName)).x + 52);
                GUI.color = new Color(.016f,.031f,.046f,.81f*a);
                GUI.DrawTexture(new Rect(95,922,width,102), Texture2D.whiteTexture);
                GUI.color = new Color(.98f,.63f,.22f,a);
                GUI.DrawTexture(new Rect(95,922,4,102), Texture2D.whiteTexture);
                GUI.Label(new Rect(117,929,width-35,29), "TF-04", identifier);
                GUI.color = new Color(.96f,.98f,1,a);
                GUI.Label(new Rect(115,954,width-33,59), BossName, nameplate);
            }
            GUI.color = color;
            GUI.matrix = matrix;
        }

        static float Fade(float t, float a, float b) =>
            Mathf.InverseLerp(a, a+.12f, t) * Mathf.InverseLerp(b, b-.16f, t);
    }
}
#endif
