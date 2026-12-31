using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>Isolated model viewer. Never adds a purchasable definition or saves a gameplay scene.</summary>
public sealed class BarrierGeneratorPreview : EditorWindow
{
    private Stage stage;
    private double last;
    private bool night, paused;
    private int view;
    private float orbit;

    [MenuItem("Tools/塔防/屏障发生器/独立演示")]
    public static void Open()
    {
        var window = GetWindow<BarrierGeneratorPreview>("BG-08 屏障发生器");
        window.minSize = new Vector2(600,380);
        window.Show();
    }

    private void OnDisable() { stage?.Dispose(); stage = null; }

    private void Update()
    {
        if (stage == null || paused || EditorApplication.timeSinceStartup-last < 1.0/60) return;
        var now = EditorApplication.timeSinceStartup;
        stage.Step((float)Math.Min(.08,now-last));
        last = now;
        Repaint();
    }

    private void OnGUI()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            OnDisable();
            EditorGUILayout.HelpBox("退出播放模式即可独立预览。",MessageType.Info);
            return;
        }
        if (stage == null)
        {
            stage = new Stage(1280,720);
            last = EditorApplication.timeSinceStartup;
        }
        GUILayout.BeginHorizontal(EditorStyles.toolbar);
        if (GUILayout.Button("重新部署",EditorStyles.toolbarButton)) { stage.Restart(); paused = false; }
        bool on = GUILayout.Toggle(stage.Art.Powered,"供能",EditorStyles.toolbarButton);
        stage.Art.SetPowered(on);
        paused = GUILayout.Toggle(paused,"暂停",EditorStyles.toolbarButton);
        night = GUILayout.Toggle(night,"夜间",EditorStyles.toolbarButton);
        view = GUILayout.Toolbar(view,new[]{"塔身","屏障全景","屏障内部","塔冠","俯视"},EditorStyles.toolbarButton);
        GUILayout.EndHorizontal();
        orbit = EditorGUILayout.Slider("环绕角度",orbit,-180,180);
        var area = GUILayoutUtility.GetRect(10,10000,10,10000,GUILayout.ExpandHeight(true),GUILayout.ExpandWidth(true));
        if (Event.current.type == EventType.Repaint)
        {
            stage.Render(view,night,orbit);
            GUI.DrawTexture(area,stage.Target,ScaleMode.ScaleToFit,false);
        }
        GUILayout.Label($"BG-08     |     占地 2 × 2 m     |     半径 {stage.Art.FieldRadius:F2} m     |     {(on ? "已供能" : "已断电")}");
    }

    public sealed class Stage : IDisposable
    {
        private readonly Scene scene;
        private readonly List<Material> materials = new();
        private GameObject root;
        private Camera camera;
        private Light key, rim;
        private Material floor;
        private TrapDefinition definition;
        private float elapsed;
        public BarrierGeneratorPresentation Art { get; private set; }
        public RenderTexture Target { get; private set; }

        public Stage(int width,int height)
        {
            scene = EditorSceneManager.NewPreviewScene();
            try
            {
                root = new GameObject("BG08 isolated preview");
                SceneManager.MoveGameObjectToScene(root,scene);
                Target = new RenderTexture(width,height,24) { antiAliasing=4 };
                camera = Child("Camera").AddComponent<Camera>();
                camera.enabled = false;
                camera.scene = scene;
                camera.targetTexture = Target;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.nearClipPlane = .035f;
                camera.farClipPlane = 90f;
                key = Sun(new Vector3(39,-28,0),new Color(1,.91f,.78f));
                rim = Sun(new Vector3(49,154,0),new Color(.46f,.74f,1f));
                Place();
                Studio();
                Restart();
            }
            catch { Dispose(); throw; }
        }

        private GameObject Child(string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(root.transform,false);
            return child;
        }

        private Light Sun(Vector3 angles,Color tint)
        {
            var light = Child("Key").AddComponent<Light>();
            light.type=LightType.Directional;
            light.color=tint;
            light.transform.eulerAngles=angles;
            return light;
        }

        private void Place()
        {
            var grid = Child("1 m grid").AddComponent<TrapPlacementGrid>();
            grid.transform.position = new Vector3(-1.5f,0,-1.5f);
            grid.ConfigureLayout(4,4,1,0,Enumerable.Repeat(true,16).ToArray(),TrapPlacementGrid.SurfaceKind.Ground);
            definition = ScriptableObject.CreateInstance<TrapDefinition>();
            var so = new SerializedObject(definition);
            so.FindProperty("displayName").stringValue="BG-08";
            so.FindProperty("worldFootprint").vector2Value=Vector2.one*2;
            so.FindProperty("footprintWidth").intValue=so.FindProperty("footprintHeight").intValue=2;
            so.FindProperty("prefab").objectReferenceValue=AssetDatabase.LoadAssetAtPath<GameObject>(BarrierGeneratorAuthoring.Prefab);
            so.ApplyModifiedPropertiesWithoutUndo();
            if (!grid.TryPlaceTrap(Vector2Int.one,definition,out var placed,out var failure))
                throw new InvalidOperationException(failure);
            Art=placed.GetComponent<BarrierGeneratorPresentation>();
        }

        private Material Surface(string shader, Color color)
        {
            var mat = new Material(Shader.Find(shader)) { hideFlags=HideFlags.HideAndDontSave };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor",color);
            materials.Add(mat);
            return mat;
        }

        private void Panel(Material material,Vector3 position,Vector3 size,float angle=0)
        {
            GameObject block=GameObject.CreatePrimitive(PrimitiveType.Cube);
            DestroyImmediate(block.GetComponent<Collider>());
            block.transform.SetParent(root.transform,false);
            block.transform.position=Quaternion.Euler(0,angle,0)*position;
            block.transform.eulerAngles=Vector3.up*angle;
            block.transform.localScale=size;
            block.GetComponent<Renderer>().sharedMaterial=material;
        }

        private void Studio()
        {
            floor=Surface("Hidden/BG08/PreviewFloor",Color.white);
            Panel(floor,new Vector3(0,-.055f,0),new Vector3(80,.1f,80));
            const string lit="Universal Render Pipeline/Lit";
            var steel=Surface(lit,new Color(.21f,.267f,.33f));
            var dark=Surface(lit,new Color(.11f,.14f,.175f));
            var yellow=Surface(lit,new Color(.82f,.48f,.095f));
            var strip=Surface("Universal Render Pipeline/Unlit",new Color(.64f,.85f,1));
            for (int side=0;side<4;side++)
            {
                float angle=90*side;
                Panel(dark,new Vector3(0,7,26),new Vector3(52,14,1),angle);
                for (int i=-4;i<=4;i++)
                {
                    float x=i*6;
                    Panel(steel,new Vector3(x,6,25),new Vector3(.65f,12,.7f),angle);
                    Panel(yellow,new Vector3(x,.78f,24.62f),new Vector3(.67f,1.56f,.12f),angle);
                    Panel(dark,new Vector3(x,.9f,24.53f),new Vector3(.68f,.28f,.1f),angle);
                    Panel(strip,new Vector3(x,5.8f,24.57f),new Vector3(.16f,1.7f,.16f),angle);
                }
                Panel(steel,new Vector3(0,4.6f,24.6f),new Vector3(52,.35f,.9f),angle);
                Panel(steel,new Vector3(0,9.4f,24.6f),new Vector3(52,.6f,.9f),angle);
                Panel(dark,new Vector3(0,2,24),new Vector3(5,4,.4f),angle);
                Panel(strip,new Vector3(0,4,23.75f),new Vector3(4.6f,.1f,.1f),angle);
                for (int j=0;j<8;j++)
                    Panel(steel,new Vector3(0,.27f+.45f*j,23.75f),new Vector3(4.65f,.41f,.12f),angle);
            }
        }

        public void Restart()
        {
            elapsed=0;
            Art.RestartPreview();
        }

        public void Step(float dt)
        {
            elapsed+=dt;
            Art.AdvancePreview(elapsed,dt);
        }

        public void Render(int view,bool night,float orbit=0)
        {
            key.intensity=night ? .25f : 1.65f;
            rim.intensity=night ? .46f : 1.2f;
            floor.SetFloat("_Night",night?1:0);
            camera.backgroundColor=night?new Color(.02f,.03f,.06f):new Color(.19f,.25f,.32f);
            Vector3 eye=new Vector3(3.5f,3.1f,-5.5f), aim=new Vector3(0,1.51f,0);
            camera.fieldOfView=37;
            switch(view)
            {
                case 1: eye=new Vector3(11,8,-16); aim=Vector3.up*2.1f; camera.fieldOfView=42; break;
                case 2: eye=new Vector3(-1.8f,1.65f,-4); aim=new Vector3(.8f,1.57f,0); camera.fieldOfView=62; break;
                case 3: eye=new Vector3(1.85f,3.37f,-2.48f); aim=Vector3.up*2.48f; camera.fieldOfView=33; break;
                case 4: eye=new Vector3(0,7,-.001f); aim=Vector3.zero; camera.fieldOfView=38; break;
            }
            Quaternion turn=Quaternion.AngleAxis(orbit,Vector3.up);
            camera.transform.position=turn*eye;
            camera.transform.LookAt(turn*aim);
            camera.Render();
        }

        public void Dispose()
        {
            if (camera) camera.targetTexture=null;
            if (scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
            if (definition) DestroyImmediate(definition);
            if (Target) DestroyImmediate(Target);
            foreach (var material in materials) if (material) DestroyImmediate(material);
        }
    }
}
