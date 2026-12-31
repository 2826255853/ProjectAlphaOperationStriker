using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class BarrierGeneratorAuthoring
{
    public const string Directory = "Assets/Models/BarrierGenerator/";
    public const string Prefab = "Assets/Resources/BarrierGenerator.prefab";

    [MenuItem("Tools/塔防/屏障发生器/重建美术预制体")]
    public static void Build()
    {
        string path = Directory + "BarrierGenerator.fbx";
        var importer = (ModelImporter)AssetImporter.GetAtPath(path);
        importer.importAnimation = importer.importLights = importer.importCameras = importer.addCollider = false;
        importer.useFileScale = importer.bakeAxisConversion = importer.preserveHierarchy = true;
        importer.materialImportMode = ModelImporterMaterialImportMode.None;
        importer.SaveAndReimport();
        var paint = Finish("BG08", "Universal Render Pipeline/Lit");
        paint.SetTexture("_BaseMap", Texture("Paint"));
        paint.SetTexture("_MetallicGlossMap", Texture("MetalSmooth", true));
        paint.SetTexture("_EmissionMap", Texture("Flux"));
        paint.SetFloat("_Smoothness",1);
        paint.SetColor("_EmissionColor",new Color(2.5f,2.5f,2.5f));
        paint.EnableKeyword("_METALLICSPECGLOSSMAP");
        paint.EnableKeyword("_EMISSION");
        paint.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        EditorUtility.SetDirty(paint);
        var field = Finish("Field","AlphaStriker/Barrier Field");
        var repairBeam = Finish("RepairBeam", "AlphaStriker/Barrier Repair Beam");
        var sphere = BuildSphere();
        var root = new GameObject("BarrierGenerator");
        try
        {
            var model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path),root.transform);
            var renderers = model.GetComponentsInChildren<MeshRenderer>().OrderBy(r=>r.bounds.center.y).ToArray();
            var bounds = renderers[0].bounds;
            foreach (var r in renderers)
            {
                bounds.Encapsulate(r.bounds);
                r.sharedMaterial = paint;
            }
            if (bounds.size.x > 2.001f || bounds.size.z > 2.001f || Mathf.Abs(bounds.max.y-3.2135f)>.01f ||
                Mathf.Abs(bounds.min.y)>.001f || renderers.Length != 22)
                throw new InvalidOperationException($"BG-08 import {bounds}, parts {renderers.Length}");
            Transform Part(string name) => renderers.Single(r=>r.name==name).transform;
            Transform Mount(string name, Transform parent, Vector3 position, Quaternion rotation)
            {
                var mount = new GameObject(name+" Pivot").transform;
                mount.SetParent(parent,false);
                mount.SetPositionAndRotation(position,rotation);
                Part(name).SetParent(mount,true);
                return mount;
            }
            Transform Slide(string name, Transform parent) => Mount(name,parent,Vector3.zero,Quaternion.identity);
            Vector3 Outward(string name) => Vector3.ProjectOnPlane(Part(name).GetComponent<Renderer>().bounds.center,
                Vector3.up).normalized;
            Part("Bed").SetParent(root.transform,true);
            var lower = Slide("LiftA",root.transform);
            var upper = Slide("LiftB",root.transform);
            var head = Slide("Head",root.transform);
            var core = Slide("CoreTop",head);
            var coil = Slide("Rotor",head);
            var blades = new Transform[4];
            var tips = new Transform[4];
            var feet = new Transform[4];
            var locks = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                Vector3 normal = Outward("Blade"+i);
                var axis = Quaternion.LookRotation(normal);
                var pivot = new GameObject("Hinge "+i).transform;
                pivot.SetParent(head,false);
                pivot.SetPositionAndRotation(normal*.405f+Vector3.up*2.126f,axis);
                blades[i] = Mount("Blade"+i,pivot,pivot.position,axis);
                tips[i] = Mount("Tip"+i,blades[i],pivot.position,axis);
                var socket = new GameObject("Socket "+i).transform;
                socket.SetParent(root.transform,false);
                socket.rotation = Quaternion.LookRotation(Outward("Foot"+i));
                feet[i] = Mount("Foot"+i,socket,Vector3.zero,socket.rotation);
                var pin = new GameObject("Pin "+i).transform;
                pin.SetParent(socket,false);
                pin.localPosition = new Vector3(0,.451f,1.04f);
                locks[i] = Mount("Clamp"+i,pin,pin.position,pin.rotation);
            }
            Object.DestroyImmediate(model);
            var glow = new GameObject("Core glow").AddComponent<Light>();
            glow.transform.SetParent(head,false);
            glow.transform.localPosition = Vector3.up * 2.7f;
            glow.type = LightType.Point;
            glow.color = new Color(.075f,.57f,1f);
            glow.range = 2.1f;
            glow.shadows = LightShadows.None;
            glow.enabled = false;
            root.AddComponent<TrapInstance>();
            root.AddComponent<BarrierGeneratorTrap>();
            root.AddComponent<BarrierGeneratorPresentation>().Configure(lower,upper,head,coil,core,feet,locks,
                blades,tips,renderers,sphere,field,glow,repairBeam);
            if (!PrefabUtility.SaveAsPrefabAsset(root,Prefab)) throw new InvalidOperationException(Prefab);
            AssetDatabase.SaveAssets();
            Debug.Log($"BG08_BUILD_PASS {bounds} {renderers.Length} parts");
        }
        finally { Object.DestroyImmediate(root); }
    }

    private static Texture2D Texture(string name, bool linear=false)
    {
        string path = Directory + "BG08_"+name+".png";
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.sRGBTexture = !linear;
        importer.alphaIsTransparency = false;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static Material Finish(string name, string shaderName)
    {
        string path = Directory+name+".mat";
        var shader = Shader.Find(shaderName);
        if (!shader || ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException(shaderName);
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat) AssetDatabase.CreateAsset(mat = new Material(shader),path);
        mat.shader = shader;
        return mat;
    }

    private static Mesh BuildSphere()
    {
        const int longitude=96, latitude=48;
        string path = Directory+"FieldSphere.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (!mesh) AssetDatabase.CreateAsset(mesh = new Mesh { name = "FieldSphere" },path);
        mesh.Clear();
        var vertices = new Vector3[(latitude+1)*longitude];
        var triangles = new int[6*longitude*(latitude-1)];
        int t=0;
        for (int y=0;y<=latitude;y++)
        for (int x=0;x<longitude;x++)
        {
            int i = y*longitude+x, j = y*longitude+(x+1)%longitude;
            float a = (y/(float)latitude-.5f)*Mathf.PI, b = x*2*Mathf.PI/longitude;
            vertices[i] = new Vector3(Mathf.Cos(a)*Mathf.Cos(b),Mathf.Sin(a),Mathf.Cos(a)*Mathf.Sin(b));
            if (y==latitude) continue;
            if (y>0) { triangles[t++]=i; triangles[t++]=i+longitude; triangles[t++]=j; }
            if (y<latitude-1) { triangles[t++]=j; triangles[t++]=i+longitude; triangles[t++]=j+longitude; }
        }
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        return mesh;
    }
}


