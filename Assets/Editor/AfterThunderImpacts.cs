using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AlphaStriker.Cinematics
{
    sealed partial class AfterThunderSequence
    {
        const string ModelDir = "Assets/Models/ThunderFoundryBoss/";
        GameObject smoke, blast, trace;
        ParticleSystem groundDust;
        LineRenderer streak;
        readonly Transform[] silhouettes = new Transform[3];
        readonly Vector3[] starts = { new(64,29,-48), new(4,31,-58), new(-20,19,-43) };
        readonly Vector3[] ends = { new(-12,2,-34), new(13,1,-43), new(5,1,-24) };
        readonly float[] bursts = {11,11.72f,12.43f};
        uint seed = 474;

        void BuildImpacts()
        {
            GameObject Load(string label) => AssetDatabase.LoadAssetAtPath<GameObject>(ModelDir+"Entrance/TF04Entrance"+label+".prefab");
            smoke = Load("Smoke");
            blast = Load("Explosion");
            trace = Load("SubsonicCruiseMissile");
            streak = Node("Cold afterimage",set).gameObject.AddComponent<LineRenderer>();
            streak.useWorldSpace = false;
            streak.positionCount = 2;
            streak.startWidth = .071f;
            streak.endWidth = .26f;
            streak.sharedMaterial = Own(new Material(Shader.Find("Sprites/Default")));
            streak.enabled = false;

            // Reuse the soft billow texture, with world-space sizes independent of the smoke prefab scale.
            groundDust = Node("Sole | displaced dust", world).gameObject.AddComponent<ParticleSystem>();
            groundDust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            groundDust.useAutoRandomSeed = false;
            groundDust.randomSeed = 1741;
            var main = groundDust.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 320;
            var emission = groundDust.emission;
            emission.enabled = false;
            var shape = groundDust.shape;
            shape.enabled = false;
            var renderer = groundDust.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = smoke.transform.Find("Lifting veil").GetComponent<ParticleSystemRenderer>().sharedMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var fade = groundDust.colorOverLifetime;
            fade.enabled = true;
            var tint = new Gradient();
            tint.SetKeys(new[]{ new GradientColorKey(new Color(.79f,.69f,.55f),0), new GradientColorKey(Ice,1) },
                new[]{ new GradientAlphaKey(.32f,0), new GradientAlphaKey(.65f,.085f),
                    new GradientAlphaKey(.22f,.54f), new GradientAlphaKey(0,1) });
            fade.color = tint;
            var growth = groundDust.sizeOverLifetime;
            growth.enabled = true;
            growth.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0,.4f),new Keyframe(.32f,1),new Keyframe(1,1.75f)));
            var drag = groundDust.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.limit = .41f;
            drag.dampen = .09f;
            groundDust.Play();
        }

        GameObject Spawn(GameObject asset, Vector3 p, float size, Quaternion rotation, bool drift = false)
        {
            var o = Object.Instantiate(asset, p, rotation, world);
            o.transform.localScale *= size;
            foreach (var source in o.GetComponentsInChildren<AudioSource>()) source.enabled = false;
            if (drift && o.TryGetComponent<TF04EntranceEffect>(out var lifetime)) lifetime.enabled = false;
            foreach (var ps in o.GetComponentsInChildren<ParticleSystem>(true))
            {
                ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                ps.useAutoRandomSeed = false;
                ps.randomSeed = ++seed;
                var m = ps.main;
                m.simulationSpace = ParticleSystemSimulationSpace.World;
                if (drift)
                {
                    m.startLifetime = new ParticleSystem.MinMaxCurve(9,16);
                    m.startSpeed = new ParticleSystem.MinMaxCurve(.28f,1.04f);
                    m.startColor = new Color(.61f,.67f,.75f,.52f);
                }
                ps.Play(false);
            }
            return o;
        }

        void FootDust(Vector3 p, bool heavy)
        {
            // Emit at the sole perimeter so the first frames aren't buried inside the foot.
            int count = heavy ? 54 : 24;
            var roll = new System.Random((int)++seed);
            float Range(float a, float b) => Mathf.Lerp(a,b,(float)roll.NextDouble());
            for (int i = 0; i < count; i++)
            {
                float angle = (i+Range(0,1))*2*Mathf.PI/count;
                var radial = new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                Vector3 edge = Vector3.Scale(radial, new Vector3(.68f,0,.91f));
                groundDust.Emit(new ParticleSystem.EmitParams
                {
                    position = p + edge + new Vector3(0,Range(.04f,.115f),.085f),
                    velocity = radial * Range(1.4f,4.8f) + Vector3.up * Range(.17f,.64f),
                    rotation = angle * Mathf.Rad2Deg,
                    startLifetime = Range(.46f,1.04f),
                    startSize = Range(.27f,.65f) * (heavy ? 1 : .68f),
                    startColor = new Color(1,1,1,heavy ? .85f : .53f)
                }, 1);
            }
        }

        void SampleImpacts(float before)
        {
            float t = T;
            streak.enabled = t>=2.13f && t<2.72f;
            if (streak.enabled)
            {
                var start = new Vector3(32,32,-56);
                var end = new Vector3(-6,2,-40);
                streak.SetPosition(0,Vector3.Lerp(start,end,Mathf.InverseLerp(2.19f,2.73f,t)));
                streak.SetPosition(1,Vector3.Lerp(start,end,Mathf.InverseLerp(2.13f,2.25f,t)));
                streak.startColor = new Color(.36f,.74f,1,.04f);
                streak.endColor = new Color(.77f,.93f,1,Decay(Mathf.Max(0,t-2.28f),7));
            }
            if (before<2.25f && t>=2.25f)
                Spawn(smoke,gate+new Vector3(-4,1,-39),1.85f,Quaternion.identity,true);
            for (int i=0; i<3; i++)
            {
                float entry = 7.05f+i*.19f;
                float u = Mathf.InverseLerp(entry,bursts[i],t);
                Vector3 pos = gate+Vector3.Lerp(starts[i],ends[i],u);
                if (!silhouettes[i] && t >= entry && t < bursts[i])
                {
                    var o = Spawn(trace,pos,1.59f,Quaternion.LookRotation(ends[i]-starts[i]));
                    silhouettes[i] = o.transform;
                    Lamp(o.transform,"Ember",new Vector3(0,0,-2.5f),Amber,56,14);
                    var ember = Paint("Hot exhaust",Amber,.03f);
                    ember.SetColor("_EmissionColor",Amber*6);
                    Shape(o.transform,"Trailing light",new Vector3(0,0,-1.69f),
                        new Vector3(.23f,.23f,.72f),ember,"Sphere.fbx");
                    foreach (var ps in o.GetComponentsInChildren<ParticleSystem>())
                    {
                        if (!ps.TryGetComponent<TF04EntranceWake>(out _)) continue;
                        var main = ps.main;
                        main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f,2.08f);
                        main.startSize = new ParticleSystem.MinMaxCurve(.25f,.61f);
                        main.startColor = new Color(.95f,.79f,.62f,.62f);
                    }
                }
                if (silhouettes[i]) silhouettes[i].position = pos;
                if (before>=bursts[i] || t<bursts[i]) continue;
                if (silhouettes[i])
                {
                    foreach (var plume in silhouettes[i].GetComponentsInChildren<ParticleSystem>())
                    {
                        plume.transform.SetParent(world,true);
                        plume.Stop(false,ParticleSystemStopBehavior.StopEmitting);
                    }
                    silhouettes[i].gameObject.SetActive(false);
                    silhouettes[i] = null;
                }
                var fire = Spawn(blast,pos,.92f+i*.42f,Quaternion.Euler(0,i*71,0));
                foreach (var ps in fire.GetComponentsInChildren<ParticleSystem>())
                {
                    if (ps.name != "Rolling fire") continue;
                    var main = ps.main;
                    main.startSize = new ParticleSystem.MinMaxCurve(2.4f+i,5.5f+i*1.45f);
                    main.startLifetime = new ParticleSystem.MinMaxCurve(.78f,1.26f);
                }
                Spawn(smoke,pos,1.2f+i*.27f,Quaternion.identity,true);
                Cue("Blast",pos,.27f+.076f*i,.93f+.084f*i);
            }
            if (before<12.8f && t>=12.8f)
                Spawn(smoke,halt+new Vector3(.34f,.05f,-1),1.05f,Quaternion.identity,true);
        }
    }
}
