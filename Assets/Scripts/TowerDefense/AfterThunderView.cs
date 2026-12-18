using System;
using UnityEngine;
using UnityEngine.Rendering;


namespace AlphaStriker.Cinematics
{
    public class AfterThunderView : MonoBehaviour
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
        Vector3 eyeLocalPosition;
        Quaternion eyeLocalRotation = Quaternion.identity;
        float savedFov;
        float shotFov;
        Transform shotMount;
        CursorLockMode savedLock;
        bool savedVisible;
        bool runtimeEye;
        GUIStyle radio, nameplate, identifier;

        /// <summary>
        /// Step 05: records the real camera's authored local pose before any take, so an
        /// interruption before the first Sequence sample still restores the exact view.
        /// </summary>
        internal void PrepareRuntime(Camera activeEye)
        {
            eye = activeEye;
            if (eye && eye.transform.parent == transform)
            {
                eyeLocalPosition = eye.transform.localPosition;
                eyeLocalRotation = eye.transform.localRotation;
                runtimeEye = true;
            }
        }

        public void Bind(TF04FoundryBossMovement actor)
        {
            // Keep the active camera's authored offset inside the view root. The standalone preview
            // camera sits at local zero; the real player camera does not.
            if (eye && eye.transform.parent == transform && !runtimeEye)
            {
                eyeLocalPosition = eye.transform.localPosition;
                eyeLocalRotation = eye.transform.localRotation;
            }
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
            try
            {
                Release();
                if (eye && eye.transform.parent == transform)
                    eye.transform.SetLocalPositionAndRotation(eyeLocalPosition, eyeLocalRotation);
            }
            finally
            {
                runtimeEye = false;
            }
        }

        public void Take(Transform dolly)
        {
            if (!CanLook) return;
            savedPosition = transform.position;
            savedRotation = transform.rotation;
            savedFov = eye.fieldOfView;
            shotFov = savedFov;
            savedLock = Cursor.lockState;
            savedVisible = Cursor.visible;
            CanLook = false;
            shotMount = dolly;
            ApplyShot();
            RenderPipelineManager.beginCameraRendering += ApplyBeforeRendering;
        }

        internal void SetShotLens(float fieldOfView)
        {
            shotFov = fieldOfView;
            ApplyShot();
        }

        void ApplyBeforeRendering(ScriptableRenderContext context, Camera camera)
        {
            if (camera == eye) ApplyShot();
        }

        void ApplyShot()
        {
            if (CanLook || !eye || !shotMount) return;
            if (eye.transform.parent != shotMount) eye.transform.SetParent(shotMount, false);
            // A gameplay camera controller may still update local pose and FOV in LateUpdate.
            eye.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            eye.fieldOfView = shotFov;
        }

        public void Release()
        {
            if (CanLook) return;
            RenderPipelineManager.beginCameraRendering -= ApplyBeforeRendering;
            shotMount = null;
            transform.SetPositionAndRotation(savedPosition, savedRotation);
            if (eye)
            {
                eye.fieldOfView = savedFov;
                eye.transform.SetParent(transform, false);
                eye.transform.SetLocalPositionAndRotation(eyeLocalPosition, eyeLocalRotation);
            }
            CanLook = true;
            Cursor.lockState = savedLock;
            Cursor.visible = savedVisible;
        }

        protected void OnDisable() => Release();

        public void Look(Vector2 delta)
        {
            if (!CanLook || delta == Vector2.zero) return;
            Vector3 angles = transform.eulerAngles;
            float pitch = Mathf.DeltaAngle(0, angles.x);
            transform.rotation = Quaternion.Euler(Mathf.Clamp(pitch - delta.y, -84, 84), angles.y + delta.x, 0);
        }

        protected void LateUpdate()
        {
            if (CanLook && eye) eye.transform.localPosition = eyeLocalPosition + Shake;
        }

        protected void OnGUI()
        {
            float t = Seconds;
            if (t < 0 || Event.current.type != EventType.Repaint) return;
            // The pause menu always wins over the cinematic subtitles and title plate.
            if (BossEntranceCinematicState.IsPlaying && GameStartMenu.CursorOwned) return;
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
