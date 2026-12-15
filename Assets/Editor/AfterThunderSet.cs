using System.Collections.Generic;
using UnityEngine;

namespace AlphaStriker.Cinematics
{
    sealed partial class AfterThunderSequence
    {
        static readonly Color Ice = new(.59f,.81f,1);
        static readonly Color Amber = new(1,.44f,.115f);
        Transform set, chain, chip;
        Light warning, interior, flare, gold, edge, bounce;
        Material rim, steel, enamel, glass;
        readonly Light[] keys = new Light[3];
        readonly Material[] strips = new Material[12];
        Light travelingGlow;

        void BuildCharge()
        {
            var rig = boss.transform.Find("Walking Rig");
            for (int i=0; i<strips.Length; i++)
            {
                float z = 1.68f + i*.566f;
                var m = strips[i] = Paint("Induction "+i,new Color(.07f,.13f,.18f));
                foreach (float side in new[]{-1,1})
                {
                    var p = new Vector3(side*(i<2?.56f:.503f),3.63f,z);
                    Shape(rig,"Charge strip",p,new Vector3(.069f,.039f,.493f),m);
                    Shape(rig,"Charge notch",p+new Vector3(0,.059f,-.21f),new Vector3(.07f,.1f,.023f),m);
                }
            }
            travelingGlow = Lamp(rig,"Charge spill",Vector3.zero,new Color(.11f,.56f,1),0,3.75f);
        }

        void SampleCharge()
        {
            float t = Mathf.InverseLerp(24,26.4f,T);
            travelingGlow.enabled = charge;
            if (!charge && t==0) return;
            float front = Mathf.Pow(t,.74f);
            travelingGlow.transform.localPosition = new Vector3(-.91f,3.72f,Mathf.Lerp(1.47f,8.49f,front));
            travelingGlow.intensity = 2.8f+6.5f*t;
            for (int i=0; i<strips.Length; i++)
            {
                float phase = front * strips.Length-i;
                float power = charge ? Ease(-.26f,.52f,phase)*(2.1f+4.6f*Decay(Mathf.Max(0,phase-.55f),1.6f)) : 0;
                strips[i].SetColor("_EmissionColor",new Color(.09f,.55f,1)*power);
            }
        }

        Material Paint(string name, Color color, float metal = .6f)
        {
            var m = Own(new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name, color = color });
            m.SetFloat("_Metallic",metal);
            m.SetFloat("_Smoothness",.59f);
            m.EnableKeyword("_EMISSION");
            return m;
        }

        static Transform Shape(Transform parent, string name, Vector3 position, Vector3 size, Material material,
            string mesh = "Cube.fbx")
        {
            var obj = Node(name, parent);
            obj.localPosition = position;
            obj.localScale = size;
            obj.gameObject.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>(mesh);
            obj.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
            return obj;
        }

        static Light Lamp(Transform parent, string name, Vector3 local, Color color, float power, float range)
        {
            var l = Node(name, parent).gameObject.AddComponent<Light>();
            l.transform.localPosition = local;
            l.type = LightType.Point;
            l.color = color;
            l.intensity = power;
            l.range = range;
            return l;
        }

        void BuildSet()
        {
            set = Node("Freight entrance", world);
            set.position = gate;
            steel = Paint("Oxide", new Color(.24f,.275f,.31f));
            enamel = Paint("Safety yellow", new Color(.74f,.42f,.115f),.33f);
            rim = Paint("Polished lip",new Color(.65f,.63f,.54f));
            glass = Paint("Frosted glass",new Color(.69f,.74f,.77f),.16f);
            BuildPendant();
            BuildBridge();
            BuildInterior();
            for (int i=0; i<10; i++)
            {
                var p = new Vector3(-5.94f,.57f,-22.5f+i*1.75f);
                Shape(set,"Rail upright",p,new Vector3(.096f,1.14f,.096f),steel);
                Shape(set,"Post foot",p-Vector3.up*.5f,new Vector3(.24f,.14f,.24f),steel);
                Shape(set,"Reflector",p+Vector3.up*.33f,new Vector3(.102f,.14f,.105f),enamel);
            }
            foreach (float y in new[]{.45f,1.12f})
                Shape(set,"Rail",new Vector3(-5.94f,y,-14.625f),new Vector3(.083f,.084f,15.85f),steel);

            warning = Lamp(set,"Beacon sweep",new Vector3(4.7f,4.6f,-3.5f),new Color(1,.045f,.01f),45,17);
            warning.type = LightType.Spot;
            warning.spotAngle = 54;
            warning.innerSpotAngle = 19;
            interior = Lamp(set,"Reflected light",new Vector3(-1,3.5f,1),Ice,0,22);
            flare = Lamp(set,"Sky spill",new Vector3(2,6,-19),Ice,0,53);
            gold = Lamp(chain,"Pendant bounce",new Vector3(.45f,-1.6f,.44f),Amber,0,3);
            edge = Lamp(set,"Moving edge",new Vector3(0,5,-10), Amber,0,19);
            keys[0] = Lamp(boss.transform,"Moon rim",new Vector3(-4.5f,7.8f,6),Ice,120,17);
            keys[1] = Lamp(boss.transform,"Afterglow",new Vector3(4,5.8f,-5),Amber,96,16);
            keys[2] = Lamp(boss.transform,"Deck bounce",new Vector3(-5,3.9f,-2.3f),new Color(.57f,.71f,1),58,13);
            BuildRunningLights();

            chip = Shape(set,"Loose clinker",new Vector3(-5,.05f,-10),new Vector3(.097f,.079f,.15f),steel);
            chip.localRotation = Quaternion.Euler(3,27,8);
        }

        void BuildInterior()
        {
            var concrete = Paint("Ribbed panels",new Color(.39f,.445f,.48f),.17f);
            var marker = Paint("Standby strip",Amber);
            marker.SetColor("_EmissionColor",Amber*.68f);
            foreach (int side in new[]{-1,1})
            {
                float x = 5.25f*side;
                Shape(set,"Inner wall",new Vector3(6.96f*side,2.6f,12),new Vector3(.4f,5.2f,16),concrete);
                Shape(set,"Loading bay end",new Vector3(5.67f*side,2.6f,16),new Vector3(2.6f,5.2f,.3f),concrete);
                Shape(set,"Kick plate",new Vector3(x,.11f,11.5f),new Vector3(.28f,.21f,14),steel);
                for (int k=0;k<8;k++)
                {
                    float z = 4.85f + 1.86f*k;
                    Shape(set,"Rib",new Vector3(side*6.69f,2.65f,z),new Vector3(.22f,5.3f,.19f),steel);
                    Shape(set,"Stripe",new Vector3(side*6.52f,1.63f,z),new Vector3(.12f,.13f,1.83f),enamel);
                    Shape(set,"Safety post",new Vector3(x,.79f,z),new Vector3(.119f,1.5f,.13f),steel);
                    Shape(set,"Safety light",new Vector3(x,1.31f,z),new Vector3(.136f,.06f,.15f),marker);
                }
                foreach (float h in new[]{.71f,1.47f})
                    Shape(set,"Loading bay rail",new Vector3(x,h,11.38f),new Vector3(.094f,.083f,13.2f),steel);
            }
            bounce = Lamp(set,"Headlamp bounce",new Vector3(0,1.23f,3.2f),Ice,0,22);
            bounce.type = LightType.Spot;
            bounce.innerSpotAngle = 40;
            bounce.spotAngle = 96;
            bounce.shadows = LightShadows.Soft;
            bounce.transform.rotation = Quaternion.Euler(-3,-19,0);
        }

        void BuildPendant()
        {
            chain = Node("Bay 04 | hanging light",set);
            chain.localPosition = new Vector3(1.76f,5.48f,-4.97f);
            Shape(set,"Header",new Vector3(0,chain.localPosition.y,chain.localPosition.z),new Vector3(16,.26f,.39f),steel);
            foreach (int side in new[]{-1,1})
            {
                Shape(set,"Canopy post",new Vector3(side*7.92f,2.7f,-4.97f),new Vector3(.24f,5.5f,.29f),steel);
                Shape(set,"Rafter",new Vector3(side*7.92f,5.46f,-2.48f),new Vector3(.24f,.28f,5),steel);
                Shape(set,"Knee brace",new Vector3(side*7.26f,4.81f,-4.97f),new Vector3(1.89f,.16f,.21f),steel)
                    .localRotation = Quaternion.Euler(0,0,-45*side);
            }
            Shape(chain,"Cord",Vector3.down*.57f,new Vector3(.025f,.57f,.025f),steel,"Cylinder.fbx");
            for (int i=0; i<12; i++)
            {
                var ring = Shape(chain,"Link",Vector3.down*(.08f+i*.083f),
                    new Vector3(.069f,.056f,.033f),steel,"Cylinder.fbx");
                ring.localRotation = Quaternion.Euler(0,i%2*90,0);
            }
            Shape(chain,"Cap",Vector3.down*1.06f,new Vector3(.28f,.13f,.28f),steel,"Cylinder.fbx");
            var shell = Node("Pressed shade",chain);
            var mesh = Own(new Mesh { name = "Flared enamel dome" });
            var vertices = new List<Vector3>();
            var idx = new List<int>();
            var rings = new[]{new Vector2(.12f,1.09f),new Vector2(.31f,1.16f),new Vector2(.46f,1.31f),
                new Vector2(.61f,1.41f),new Vector2(.61f,1.44f),new Vector2(.44f,1.35f), new Vector2(.10f,1.16f)};
            const int sides = 48;
            for (int i=0; i<rings.Length; i++)
                for (int j=0; j<sides; j++)
                {
                    float a = 2*Mathf.PI*j/sides;
                    vertices.Add(new Vector3(Mathf.Cos(a)*rings[i].x,-rings[i].y,Mathf.Sin(a)*rings[i].x));
                    if (i==0) continue;
                    int v = i*sides+j, w = i*sides+(j+1)%sides;
                    idx.AddRange(new[]{v-sides,w-sides,v, v,w-sides,w});
                }
            mesh.SetVertices(vertices);
            mesh.SetTriangles(idx,0);
            mesh.RecalculateNormals();
            shell.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            shell.gameObject.AddComponent<MeshRenderer>().sharedMaterial = steel;
            Shape(chain,"Lip",Vector3.down*1.425f,new Vector3(1.235f,.018f,1.235f),rim,"Cylinder.fbx");
            Shape(chain,"Diffuser",Vector3.down*1.415f,new Vector3(.61f,.26f,.61f),glass,"Sphere.fbx");
            for (int i=0; i<5; i++)
                Shape(chain,"Wire guard",Vector3.down*1.536f,new Vector3(.68f,.015f,.015f),steel).localRotation =
                    Quaternion.Euler(0,36*i,0);
        }

        void BuildBridge()
        {
            var beam = Node("Gantry",set);
            beam.localPosition = new Vector3(0,7.8f,-31);
            Shape(beam,"Footway",Vector3.zero,new Vector3(47,.36f,2),steel);
            foreach (int side in new[]{-1,1})
            {
                Shape(beam,"Channel",new Vector3(0,-.64f,side*.76f),new Vector3(47,.16f,.22f),steel);
                Shape(beam,"Guard",new Vector3(0,1.28f,side*.89f),new Vector3(47,.07f,.07f),enamel);
                Shape(beam,"Stringer",new Vector3(0,.77f,side*.89f),new Vector3(47,.05f,.05f),steel);
                for (int i=-14; i<=14; i++)
                {
                    Shape(beam,"Rail",new Vector3(i*1.6f,.66f,.89f*side),new Vector3(.08f,1.3f,.08f),steel);
                    Shape(beam,"Lattice",new Vector3(i*1.6f,-.38f,.76f*side),new Vector3(1.71f,.096f,.13f),steel)
                        .localRotation = Quaternion.Euler(0,0,i%2==0?18:-18);
                }
                for (int i=0; i<3; i++)
                    Shape(beam,"Pier",new Vector3(side*(9.3f+i*6f),-3.9f,0),new Vector3(.56f,7.8f,.84f),steel);
            }
        }

        void BuildRunningLights()
        {
            Material lens = Paint("Headlight lens",Ice,.1f);
            lens.SetColor("_EmissionColor",Ice*4);
            foreach (float side in new[]{-1f,1f})
            {
                var socket = Node("Headlamp",boss.transform.Find("Walking Rig"));
                socket.localPosition = new Vector3(side*1.46f,1.87f,4.05f);
                Shape(socket,"Housing",Vector3.zero,new Vector3(.52f,.31f,.47f),steel);
                Shape(socket,"Cold lens",Vector3.forward*.245f,new Vector3(.44f,.2f,.05f),lens);
                var light = Lamp(socket,"Road light",Vector3.forward*.3f,Ice,360,32);
                light.type=LightType.Spot;
                light.innerSpotAngle = 14;
                light.spotAngle = 32;
                light.shadows = LightShadows.Soft;
                light.transform.localRotation = Quaternion.Euler(6,side*4,0);
                Shaft(light.transform);
            }
        }

        void Shaft(Transform parent)
        {
            var cone = Node("Headlight mist",parent);
            cone.localScale = new Vector3(2.3f,2.3f,14);
            var mesh = Own(new Mesh { name = "Shaft" });
            var points = new List<Vector3>();
            var faces = new List<int>();
            for (int i=0; i<=36; i++)
            {
                float a = 2*Mathf.PI*i/36;
                var spoke = new Vector3(Mathf.Cos(a),Mathf.Sin(a),0);
                points.Add(.07f*spoke);
                points.Add(spoke + Vector3.forward);
                if (i < 36)
                {
                    int j = 2*i;
                    faces.AddRange(new[]{j,j+1,j+2, j+2,j+1,j+3});
                }
            }
            mesh.SetVertices(points);
            mesh.SetTriangles(faces,0);
            mesh.RecalculateNormals();
            var m = Own(new Material(Shader.Find("Alpha Striker/Facility/Light shaft")));
            m.SetColor("_Tint", Ice*.18f);
            cone.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            cone.gameObject.AddComponent<MeshRenderer>().sharedMaterial = m;
        }

        static float Decay(float age, float speed) => age < 0 ? 0 : Mathf.Exp(-age*speed);
        static float Swing(float age, float drag) => Mathf.Sin(age*3.74f)*Decay(age,drag);

        void SampleSet(float before)
        {
            float t=T;
            float cold = Decay(t-2.24f,4.8f);
            float approach = Ease(6,10.8f,t) * (1-Ease(11.8f,13,t));
            float fire = .56f*Decay(t-11,2.3f)+.81f*Decay(t-11.72f,2.35f)+Decay(t-12.43f,2.05f);
            float after = Ease(11,12.5f,t) * (1-Ease(13,25,t));
            float head = Ease(28.45f,29.35f,t);
            bounce.intensity = 365*head;
            bounce.transform.localPosition = new Vector3(-1.27f,.93f,Mathf.Lerp(1.15f,3.4f,head));
            float heat = .55f*approach + 1.45f*fire + .08f*after;
            float signal = Mathf.Repeat(t+.35f,13.25f);
            warning.transform.localRotation = Quaternion.Euler(8, 84 + 28*signal, 0);
            warning.intensity = 145*(1-Ease(1.4f,3.2f,signal));
            interior.color = flare.color = Color.Lerp(Ice,Amber,Ease(5,6,t));
            interior.intensity = 95*cold+76*heat;
            flare.intensity = 1470*cold+1120*heat;
            edge.transform.localPosition = new Vector3(Mathf.Lerp(12,-11,Ease(7,11,t)),3.1f,-7);
            edge.intensity = approach*183+after*52;
            gold.color = Color.Lerp(Amber,Ice,head);
            gold.intensity = 1.2f*Ease(6,6.85f,t)*(1-Ease(7,9,t))+2*fire+.7f*head;
            gold.transform.localPosition = new Vector3(Mathf.Lerp(.56f,-.49f,Ease(6,7.5f,t)),-1.62f,.32f);
            Color reflection = Ice*(cold+.27f*head)+Amber*(heat+.31f*gold.intensity);
            rim.SetColor("_EmissionColor", reflection*.76f);
            glass.SetColor("_EmissionColor", reflection*1.6f+Ice*.09f);
            float swing = 16*Swing(t-3,.74f)+23*Swing(t-12.43f,1.21f)-5*Swing(t-14.6f,.94f)+9*Swing(t-29,1);
            chain.localRotation = Quaternion.Euler(.33f*swing,0,swing);
            float shake = .032f*Decay(t-3,9)*Mathf.Sin((t-3)*56)+.103f*Decay(t-12.43f,6)*Mathf.Sin((t-12.43f)*32);
            view.Shake = new Vector3(shake*.27f,shake,shake*-.51f);
            var p = new Vector3(-5.55f,.2f,-9.65f);
            float hop = .22f*Bounce(t-14,.22f)+.073f*Bounce(t-14.22f,.13f)+.092f*Bounce(t-15.08f,.31f);
            chip.localPosition = p+new Vector3(.51f,-.161f+hop,-.67f);
            chip.localRotation = Quaternion.Euler(12,32+Ease(15.08f,15.39f,t)*94,hop*560);
            if (before < 14 && t>=14) { DebrisSound(gate + new Vector3(.2f,.05f,-.78f)); Mark("debris"); }
            if (before < 14.6f && t>=14.6f) { ApproachSound(halt); Mark("low"); }
        }

        static float Bounce(float age, float duration)
        {
            float u = Mathf.Clamp01(age/duration);
            return 4*u*(1-u);
        }
    }
}
