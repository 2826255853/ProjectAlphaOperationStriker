using UnityEngine;
using Object = UnityEngine.Object;

namespace AlphaStriker.Cinematics
{
    sealed partial class AfterThunderSequence
    {
        GameObject smoke, blast, trace;
        ParticleSystem groundDust;
        // A2 stays in the player's view. Keep the three flashes on separate sight lines.
        static readonly (string id, float at, Vector3 from, Vector3 to, float strength)[] firstWave =
        {
            ("coldFar", 67f/30, new(29,36,-64), new(1,0,-55), .44f),
            ("coldMid", 75f/30, new(16,31,-46), new(-11,0,-35), .7f),
            ("coldNear", 84f/30, new(1,20,-21), new(6,0,-12), 1f)
        };
        readonly LineRenderer[] streaks = new LineRenderer[firstWave.Length];
        readonly Light[] flashes = new Light[firstWave.Length];
        // Stage units are metres. Sample the props from the director clock, including on seeks.
        const float FlybySpeed = .85f * 343f;
        const float FarHit = 330f / 30, NearHit = 373f / 30;
        static readonly (string id, float at, string panel, float height, Vector3 travel)[] secondWave =
        {
            ("facadeFar", FarHit, "front-wall-2", .72f, new Vector3(2.45f,-.34f,1).normalized),
            ("facadeNear", NearHit, "front-wall-1", .58f, new Vector3(-.27f,-.12f,1).normalized)
        };
        readonly Transform[] silhouettes = new Transform[secondWave.Length];
        readonly Vector3[] surfaceNormals = new Vector3[secondWave.Length];
        readonly Vector3[] contacts = new Vector3[secondWave.Length];
        readonly LineRenderer[] wakes = new LineRenderer[secondWave.Length];
        uint seed = 474;

        void BuildImpacts(AfterThunderBindings scene)
        {
            smoke = definition.smokePrefab;
            blast = definition.blastPrefab;
            trace = definition.cruiseMissilePrefab;
            var iceTrail = definition.iceTrailMaterial;
            var vapour = Own(new Material(definition.vapourMaterial));
            var feather = Own(new Texture2D(1,32,TextureFormat.RGBA32,false) { wrapMode = TextureWrapMode.Clamp });
            for (int y = 0; y < feather.height; y++)
            {
                float a = Mathf.Sin(Mathf.PI*y/(feather.height-1));
                feather.SetPixel(0,y,new Color(1,1,1,a*a));
            }
            feather.Apply(false,true);
            vapour.mainTexture = feather;
            for (int i = 0; i < secondWave.Length; i++)
            {
                var hit = secondWave[i];
                var wall = (i == 0 ? scene.wallFarAnchor : scene.wallNearAnchor).GetComponent<MeshRenderer>().bounds;
                var point = i == 0 ? scene.wallFarHit : scene.wallNearHit;
                contacts[i] = point ? point.position :
                    new Vector3(wall.center.x, Mathf.Lerp(wall.min.y, wall.max.y, hit.height), wall.min.z);
                surfaceNormals[i] = point ? point.forward : Vector3.back;
                var wake = wakes[i] = Node(hit.id + " | wake", world).gameObject.AddComponent<LineRenderer>();
                wake.sharedMaterial = vapour;
                wake.positionCount = 2;
                wake.enabled = false;
            }
            for (int i = 0; i < firstWave.Length; i++)
            {
                var hit = firstWave[i];
                var streak = streaks[i] = Node(hit.id, set).gameObject.AddComponent<LineRenderer>();
                streak.useWorldSpace = false;
                streak.positionCount = 2;
                streak.startWidth = .08f;
                streak.endWidth = .28f;
                streak.sharedMaterial = iceTrail;
                streak.enabled = false;
                flashes[i] = Lamp(streak.transform, "Cold flash", hit.to + Vector3.up * 1.5f, Ice, 0, 14);
            }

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
            renderer.sharedMaterial = definition.dustMaterial;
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

        float SampleFirstWave(float before)
        {
            float spill = 0;
            for (int i = 0; i < firstWave.Length; i++)
            {
                var hit = firstWave[i];
                float age = T - hit.at;
                var streak = streaks[i];
                streak.enabled = age >= -.16f && age < .25f;
                if (streak.enabled)
                {
                    streak.SetPosition(0, Vector3.Lerp(hit.from, hit.to, Mathf.InverseLerp(-.08f, .25f, age)));
                    streak.SetPosition(1, Vector3.Lerp(hit.from, hit.to, Mathf.InverseLerp(-.16f, 0, age)));
                    float alpha = Decay(Mathf.Max(0, age), 13);
                    streak.startColor = new Color(.36f, .74f, 1, .06f * alpha);
                    streak.endColor = new Color(.8f, .95f, 1, alpha);
                }
                float flash = 860 * Decay(age, 13);
                flashes[i].intensity = flash < .01f ? 0 : flash;
                spill = Mathf.Max(spill, hit.strength * Decay(age, 9));
                if (before < hit.at && T >= hit.at)
                {
                    Spawn(smoke, gate + hit.to, 1.35f - .25f * i, Quaternion.identity, true);
                    Mark(hit.id);
                }
            }
            return spill;
        }

        void SampleImpacts(float before)
        {
            float t = T;
            for (int i=0; i<secondWave.Length; i++)
            {
                var hit = secondWave[i];
                float remaining = hit.at - t;
                // Bridge gaps between 30 fps samples and let the last streak fade at the wall.
                var wake = wakes[i];
                wake.enabled = remaining <= .6f && remaining > -.24f;
                if (remaining > .6f || (!wake.enabled && before >= hit.at)) continue;
                Vector3 pos = contacts[i] - hit.travel * (FlybySpeed * Mathf.Max(0, remaining));
                if (wake.enabled)
                {
                    float fade = Ease(-.24f, 0, remaining);
                    wake.SetPosition(0, pos - hit.travel * (remaining > 0 ? 2.6f : 0));
                    wake.SetPosition(1, pos - hit.travel * 31);
                    wake.startWidth = Mathf.Lerp(.52f,.16f,fade);
                    wake.endWidth = .64f;
                    wake.startColor = new Color(1,.78f,.49f,.5f*fade);
                    wake.endColor = new Color(.8f,.84f,.88f,0);
                }
                if (before >= hit.at) continue;
                if (!silhouettes[i] && remaining > 0)
                {
                    var o = Spawn(trace,pos,1.59f,Quaternion.LookRotation(hit.travel));
                    silhouettes[i] = o.transform;
                    Lamp(o.transform,"Ember",new Vector3(0,0,-2.5f),Amber,56,14);
                    var ember = Paint("Hot exhaust",Amber,.03f);
                    ember.SetColor("_EmissionColor",Amber*6);
                    Shape(o.transform,"Trailing light",new Vector3(0,0,-1.69f),
                        new Vector3(.16f,.16f,.5f),ember,"Sphere.fbx");
                    foreach (var ps in o.GetComponentsInChildren<ParticleSystem>())
                    {
                        var main = ps.main;
                        if (!ps.TryGetComponent<TF04EntranceWake>(out _))
                        {
                            main.simulationSpace = ParticleSystemSimulationSpace.Local;
                            continue;
                        }
                        main.startLifetime = new ParticleSystem.MinMaxCurve(.22f,.42f);
                        main.startSize = new ParticleSystem.MinMaxCurve(.25f,.61f);
                        main.startColor = new Color(.95f,.79f,.62f,.62f);
                    }
                }
                if (silhouettes[i]) silhouettes[i].position = pos;
                if (remaining > 0) continue;
                if (silhouettes[i])
                {
                    foreach (var plume in silhouettes[i].GetComponentsInChildren<ParticleSystem>())
                    {
                        if (!plume.TryGetComponent<TF04EntranceWake>(out _)) continue;
                        plume.transform.SetParent(world,true);
                        plume.Stop(false,ParticleSystemStopBehavior.StopEmitting);
                    }
                    silhouettes[i].gameObject.SetActive(false);
                    silhouettes[i] = null;
                }
                FacadeBlast(pos, surfaceNormals[i]);
                Cue("Blast",pos,.35f+.055f*i,.93f+.084f*i);
                Mark(hit.id);
            }
            if (before<12.8f && t>=12.8f)
                Spawn(smoke,halt+new Vector3(.34f,.05f,-1),1.05f,Quaternion.identity,true);
        }

        void FacadeBlast(Vector3 pos, Vector3 outward)
        {
            // Tip the prefab's upward burst out from the wall. Keep all overrides local to this take.
            var fire = Spawn(blast,pos + outward*.33f,1,Quaternion.FromToRotation(Vector3.back,outward)*Quaternion.Euler(-68,0,0));
            var light = fire.GetComponentInChildren<Light>();
            light.transform.localPosition = Vector3.up * 1.65f;
            light.intensity = 320;
            var tint = new MaterialPropertyBlock();
            foreach (var ps in fire.GetComponentsInChildren<ParticleSystem>())
            {
                ps.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                var renderer = ps.GetComponent<ParticleSystemRenderer>();
                switch (ps.name)
                {
                    case "Turbulent ash":
                        main.startDelay = .24f;
                        main.startSize = new ParticleSystem.MinMaxCurve(3.1f,5.9f);
                        break;
                    case "Rolling fire":
                        main.startSize = new ParticleSystem.MinMaxCurve(3.8f,6.1f);
                        main.startLifetime = new ParticleSystem.MinMaxCurve(.92f,1.32f);
                        main.startSpeed = new ParticleSystem.MinMaxCurve(3.2f,7.4f);
                        tint.SetVector("_BaseColor",new Vector4(24,9,2,1));
                        break;
                    case "Falling embers":
                        main.startSize = new ParticleSystem.MinMaxCurve(.09f,.2f);
                        renderer.velocityScale = .049f;
                        tint.SetVector("_BaseColor",new Vector4(12,7,2,1));
                        break;
                    default:
                        tint.SetVector("_BaseColor",new Vector4(6,4,2,1));
                        break;
                }
                if (ps.name != "Turbulent ash") renderer.SetPropertyBlock(tint);
                ps.Play(false);
            }
        }
    }
}
