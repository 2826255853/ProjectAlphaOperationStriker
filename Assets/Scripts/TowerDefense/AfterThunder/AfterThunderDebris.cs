using UnityEngine;

namespace AlphaStriker.Cinematics
{
    sealed partial class AfterThunderSequence
    {
        readonly Transform[] grit = new Transform[96];
        readonly Vector3[] origins = new Vector3[96];
        readonly Vector3[] speeds = new Vector3[96];
        readonly float[] startsAt = new float[96];
        Transform clinker;

#if UNITY_EDITOR
        void BuildDebris()
        {
            var dark = Paint("Drain",new Color(.1f,.117f,.14f));
            var ash = Paint("Cinder",new Color(.34f,.32f,.29f),.12f);
            var hot = Own(new Material(definition.emberMaterial));
            hot.SetColor("_EmissionColor",new Color(2.3f,.464f,.061f));
            var stone = Own(new Mesh {name="Slag"});
            stone.vertices = new[]
            {
                new Vector3(-.48f,-.4f,-.46f),new Vector3(.55f,-.32f,-.33f),
                new Vector3(.31f,-.45f,.52f),new Vector3(-.35f,-.43f,.33f),
                new Vector3(-.31f,.48f,-.1f),new Vector3(.27f,.12f,.22f)
            };
            stone.triangles = new[]{0,1,2,0,2,3,0,4,1,1,4,5,1,5,2,2,5,3,3,5,4,3,4,0};
            stone.RecalculateNormals();
            chip.GetComponent<MeshFilter>().sharedMesh = stone;
            chip.GetComponent<MeshRenderer>().sharedMaterial = ash;
            clinker = Shape(set,"Loose slag",Vector3.zero,new Vector3(.135f,.15f,.18f),ash);
            clinker.GetComponent<MeshFilter>().sharedMesh = stone;
            var random = new System.Random(714);
            float R(float min,float max) => Mathf.Lerp(min,max,(float)random.NextDouble());
            for (int i=0; i<grit.Length; i++)
            {
                bool dust = i<49;
                bool ember = !dust && i%4==0;
                float size = dust ? R(.008f,.041f) : R(.014f,.056f);
                var piece = grit[i] = Shape(set,"Falling debris",Vector3.zero,Vector3.one*size,ember ? hot : ash);
                piece.GetComponent<MeshFilter>().sharedMesh = stone;
                origins[i] = dust ? new Vector3(R(-4.9f,5.3f),5.35f,R(-5.3f,-4.7f))
                    : new Vector3(R(-6,5),R(3,8),R(-17,-6));
                startsAt[i] = dust ? R(3,3.61f) : R(12.52f,14.26f);
                speeds[i] = new Vector3(R(.21f,1.27f),dust ? R(.87f,2.69f) : R(.32f,1.17f),R(.13f,.44f));
                piece.gameObject.SetActive(false);
            }
            Shape(lane,"Grating",new Vector3(-5.66f,.018f,-16),new Vector3(.34f,.022f,15),dark);
            for (int i=0; i<110; i++)
                Shape(lane,"Rib",new Vector3(-5.66f,.035f,-23.47f+i*.136f),new Vector3(.31f,.013f,.056f),steel);
            var film = WetAsphalt();
            for (int i=0; i<30; i++)
            {
                float z = R(-19,1.4f);
                var wet = Shape(lane,"Damp patch",new Vector3(R(-5.34f,6),.007f+i*.00008f,z),
                    new Vector3(R(.38f,2.4f),R(1.59f,4.24f),1),film,"Quad.fbx");
                wet.localRotation = Quaternion.Euler(90,R(-19,19),0);
            }
        }

        Material WetAsphalt()
        {
            const int size = 192;
            var film = Paint("Wet joint",new Color(.19f,.21f,.23f),.23f);
            var map = Own(new Texture2D(size,size,TextureFormat.RGBA32,true));
            var pixels = new Color32[size*size];
            for (int i=0; i<pixels.Length; i++)
            {
                float x = (i%size+.5f)/size, y = (i/size+.5f)/size;
                float r = new Vector2(x-.5f,y-.5f).magnitude;
                float water = Mathf.PerlinNoise(4*x+17,6*y+6)+.31f*Mathf.PerlinNoise(27*x,106*y);
                float mask = Ease(.38f,.84f,water)*(1-Ease(.09f,.49f,r));
                pixels[i] = new Color(.86f,.9f,.94f,mask*.44f);
            }
            map.SetPixels32(pixels);
            map.Apply(true,true);
            film.SetTexture("_BaseMap",map);
            film.SetFloat("_Smoothness",.69f);
            film.SetFloat("_Surface",1);
            film.SetInt("_SrcBlend",(int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            film.SetInt("_DstBlend",(int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            film.SetFloat("_ZWrite",0);
            film.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            film.SetShaderPassEnabled("ShadowCaster",false);
            film.renderQueue=(int)UnityEngine.Rendering.RenderQueue.Transparent;
            return film;
        }

#endif
        void SampleDebris()
        {
            float t = T;
            if (!clinker) return;
            clinker.gameObject.SetActive(t>=13.34f);
            float y = t<14 ? 4.62f*(1-Mathf.Pow((t-13.34f)/.66f,2)) :
                .34f*Bounce(t-14,.206f)+.091f*Bounce(t-14.206f,.135f);
            clinker.localPosition = new Vector3(-.21f+Ease(13.34f,14.36f,t)*.41f,.064f+y,-.78f);
            clinker.localRotation = Quaternion.Euler(21,42,7+Ease(13.34f,14.34f,t)*538);
            for (int i=0; i<grit.Length; i++)
            {
                if (!grit[i]) continue;
                float age = t-startsAt[i];
                Vector3 p = origins[i] + new Vector3(speeds[i].x,-speeds[i].y,speeds[i].z)*age;
                p.y -= age*age*.19f;
                bool on = age>=0 && p.y>.023f;
                if (grit[i].gameObject.activeSelf!=on) grit[i].gameObject.SetActive(on);
                if (on) grit[i].SetLocalPositionAndRotation(p,Quaternion.Euler(age*91,i*67,age*43));
            }
        }
    }
}
