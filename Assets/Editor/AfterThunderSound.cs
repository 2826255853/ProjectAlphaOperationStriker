using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace AlphaStriker.Cinematics
{
    sealed partial class AfterThunderSequence
    {
        readonly Dictionary<string, AudioClip> library = new();
        AudioSource wind, idle, incoming, thunder;
        void BuildSound()
        {
            foreach (var name in new[]{"Tread","Armour","Chain","Clinker","Wind","Incoming","Idle","Slew",
                "Support","SecondWave","Ring","Undertone"})
                library.Add(name, AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Editor/AfterThunderAudio/"+name+".wav"));
            library.Add("Thunder",AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Models/FacilityPeriphery/Thunder.wav"));
            library.Add("Blast",AssetDatabase.LoadAssetAtPath<AudioClip>(ModelDir+"TF04MortarBlast.wav"));
        }

        AudioSource Cue(string id, Vector3 p, float gain, float pitch = 1, bool local = false, bool repeat = false)
        {
            var s = Node("Audio | "+id,world).gameObject.AddComponent<AudioSource>();
            s.transform.position = p;
            s.playOnAwake = false;
            s.clip = library[id];
            s.volume = gain;
            s.pitch = pitch;
            s.loop = repeat;
            s.spatialBlend = local ? 0 : .82f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 5;
            s.maxDistance = 104;
            s.dopplerLevel = 0;
            s.Play();
            return s;
        }

        void DebrisSound(Vector3 p) => Cue("Clinker",p,.24f);
        void ApproachSound(Vector3 p)
        {
            Cue("Tread",p,.64f,.71f);
            Cue("Chain",chain.position,.092f,.76f);
        }

        void PlayFoot(Vector3 p, bool heavy)
        {
            Cue("Tread",p, heavy ? .61f : .23f, heavy ? .86f : 1.12f);
            if (heavy) Cue("Armour",p,.14f,.72f);
            if (T >= 28.96f) Cue("Chain",chain.position,.144f,.8f);
        }

        void SampleSound(float before)
        {
            bool Hit(float s) => before < s && T >= s;
            if (!wind) wind = Cue("Wind",gate,.1f,1,true,true);
            wind.volume = .062f*(1-.91f*Ease(4.34f,5,T)+.75f*Ease(7,8,T))*(1-.71f*Ease(20.9f,21.6f,T));
            if (Hit(.32f)) Cue("Support",gate,.46f,1,true);
            if (Hit(3))
            {
                thunder = Cue("Thunder",gate+firstWave[0].to,.21f);
                Cue("Chain",chain.position,.18f);
            }
            // Let the reports follow the light, keeping the single camera jolt at 3 s.
            for (int i = 0; i < firstWave.Length; i++)
                if (Hit(3 + (firstWave[i].at - firstWave[0].at)))
                    Cue("Tread",gate+firstWave[i].to,.12f+.05f*i,.99f-.08f*i);
            if (thunder) thunder.volume = .21f*(1-Ease(4.2f,4.94f,T));
            if (Hit(3.84f)) Cue("Clinker",gate+Vector3.back*31,.13f,1.09f);
            if (Hit(4.51f)) Cue("Armour",gate,.14f,1.35f);
            if (Hit(5)) Cue("Ring",gate,.024f,1,true);
            if (Hit(5.2f)) Cue("Chain",chain.position,.043f,.73f);
            if (Hit(6.23f)) Cue("SecondWave",gate,.47f,1,true);
            if (Hit(7)) incoming = Cue("Incoming",gate+new Vector3(31,13,-51),.04f);
            if (incoming)
            {
                incoming.transform.position = gate + Vector3.Lerp(new Vector3(31,13,-51),new Vector3(-11,6,-17),Ease(7,12.1f,T));
                incoming.volume = Mathf.Lerp(.038f,.33f,Ease(7,11,T));
            }
            if (Hit(9.27f)) Cue("Undertone",gate,.19f,1,true);
            if (Hit(NearHit)) Cue("Tread",gate,.63f,.63f);
            if (!idle && T >= 15) idle = Cue("Idle",halt,.08f,1,false,true);
            if (idle)
            {
                idle.transform.position = boss.transform.position;
                idle.volume = .118f - .083f*Ease(18.8f,21.4f,T) + .105f*Ease(26.4f,29,T);
            }
            if (Hit(19.21f)) Cue("Armour",halt,.32f,.72f);
            if (Hit(21.41f)) Cue("Slew",station.position,.131f);
            if (Hit(23.4f)) Cue("Armour",station.position,.23f,1.42f);
        }
    }
}
