using System.Collections.Generic;
using UnityEngine;

namespace AlphaStriker.Cinematics
{
    sealed partial class AfterThunderSequence
    {
        internal const float SharedBridgeWidth = 56f;
        internal const float SharedBridgeDepth = 2f;
        static readonly Color Ice = new(.59f,.81f,1);
        static readonly Color Amber = new(1,.44f,.115f);
        Transform set, lane, chain, chip;
        Vector3 chipRest, clinkerRest;
        Quaternion chainRest = Quaternion.identity;
        Light warning, interior, flare, gold, edge, bounce;
        Material rim, steel, enamel, glass;
        Light moonRim, deckBounce;
        readonly Material[] strips = new Material[12];
        MeshRenderer[][] chargeSections;
        readonly MaterialPropertyBlock chargeEmission = new();
        bool chargeStripsLit;
        Transform bossFixtures, headlampGroup;
        Light travelingGlow;
        FacilityNightLighting facilityLighting;

        void BindBossFixtures()
        {
            bossFixtures = cinematic ? cinematic.AfterThunderAttachments : null;
            if (!bossFixtures) return;
            headlampGroup = bossFixtures.Find("Running lights");
            restore.Add(ReleaseBossFixtures);
            var rail = bossFixtures.Find("Induction strips");
            if (!rail) return;
            chargeSections = new MeshRenderer[rail.childCount][];
            for (int i = 0; i < chargeSections.Length; i++)
                chargeSections[i] = rail.GetChild(i).GetComponentsInChildren<MeshRenderer>(true);
        }

        void ReleaseBossFixtures()
        {
            SetBossFill(false);
            if (headlampGroup) headlampGroup.gameObject.SetActive(false);
            ClearChargeStrips();
        }

        void BuildBossFill()
        {
            moonRim = Create("Moon rim", new Vector3(-4.5f, 7.8f, 6), Ice, 120, 17);
            deckBounce = Create("Deck bounce", new Vector3(-5, 3.9f, -2.3f), new Color(.57f, .71f, 1), 58, 13);
            restore.Add(() => SetBossFill(false));

            Light Create(string name, Vector3 offset, Color color, float intensity, float range)
            {
                Light light = Lamp(boss.transform, name, offset, color, intensity, range);
                Own(light.gameObject);
                light.shadows = LightShadows.None;
                light.enabled = false;
                return light;
            }
        }

        void SetBossFill(bool enabled)
        {
            if (moonRim && moonRim.enabled != enabled) moonRim.enabled = enabled;
            if (deckBounce && deckBounce.enabled != enabled) deckBounce.enabled = enabled;
        }

        void ClearChargeStrips()
        {
            if (!chargeStripsLit) return;
            foreach (var section in chargeSections)
                foreach (var renderer in section)
                    if (renderer) renderer.SetPropertyBlock(null);
            chargeStripsLit = false;
        }

        readonly List<System.Action> restore = new();
        MeshRenderer pendantRim, pendantGlass;
        MaterialPropertyBlock rimLight, glassLight;

        void BindPendant(Transform pivot)
        {
            chain = pivot;
            if (!chain) return;
            chainRest = chain.localRotation;
            SavePose(chain);
            pendantRim = chain.Find("Reflector")?.GetComponent<MeshRenderer>();
            pendantGlass = chain.Find("Diffuser")?.GetComponent<MeshRenderer>();
            rimLight = SaveEmission(pendantRim);
            glassLight = SaveEmission(pendantGlass);
            if (gold || facilityLighting) return;
            gold = Lamp(chain, "Pendant bounce", new Vector3(.45f,-1.6f,.44f), Amber, 0, 3);
            var light = Own(gold.gameObject);
            restore.Add(() => { if (light) light.SetActive(false); });
        }

        MaterialPropertyBlock SaveEmission(MeshRenderer renderer)
        {
            if (!renderer) return null;
            var original = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(original);
            restore.Add(() => { if (renderer) renderer.SetPropertyBlock(original); });
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            return block;
        }

        static void Reflect(MeshRenderer renderer, MaterialPropertyBlock block, Color color, bool preservePoweredLight = false)
        {
            if (!renderer) return;
            if (preservePoweredLight)
                color += renderer.sharedMaterial.GetColor("_EmissionColor");
            block.SetColor("_EmissionColor", color);
            renderer.SetPropertyBlock(block);
        }

        void BindSet(AfterThunderBindings scene)
        {
            BindFacilityLighting(scene);
            BindLooseDebris(scene);
            warning = scene.warning;
            interior = scene.interior;
            flare = scene.flare;
            gold = scene.gold;
            edge = scene.edge;
            bounce = scene.bounce;
            rim = scene.rim;
            glass = scene.glass;
            foreach (var light in new[] { warning, interior, flare, gold, edge, bounce })
            {
                if (!light) continue;
                var color = light.color;
                float intensity = light.intensity;
                SavePose(light.transform);
                restore.Add(() => { if (light) { light.color = color; light.intensity = intensity; } });
            }
            foreach (var material in new[] { rim, glass })
            {
                if (!material) continue;
                var color = material.GetColor("_EmissionColor");
                restore.Add(() => { if (material) material.SetColor("_EmissionColor", color); });
            }
            BindPendant(scene.pendantPivot);
            if (facilityLighting) BuildPerformanceLighting();
        }

        void BindFacilityLighting(AfterThunderBindings scene)
        {
            if (!scene.warningBeacon) return;
            foreach (var root in scene.gameObject.scene.GetRootGameObjects())
            {
                if (!root.TryGetComponent(out facilityLighting)) continue;
                restore.Add(() => { if (facilityLighting) facilityLighting.ReleaseAfterThunderWarning(); });
                return;
            }
        }

        void SavePose(Transform item)
        {
            if (!item) return;
            var pos = item.localPosition;
            var rot = item.localRotation;
            bool active = item.gameObject.activeSelf;
            restore.Add(() =>
            {
                if (!item) return;
                item.SetLocalPositionAndRotation(pos, rot);
                item.gameObject.SetActive(active);
            });
        }

        void ResetSet()
        {
            foreach (var reset in restore)
            {
                try { reset(); }
                catch (System.Exception exception) { Debug.LogException(exception); }
            }
            restore.Clear();
        }

#if UNITY_EDITOR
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

#endif
        void SampleCharge()
        {
            if (!charge) ClearChargeStrips();
            if (charge && chargeSections != null)
            {
                chargeStripsLit = true;
                float progress = Mathf.Pow(Mathf.InverseLerp(ChargeStart, ChargeFull, T), .74f);
                for (int i = 0; i < chargeSections.Length; i++)
                {
                    Color emission = ChargeEmission(progress * chargeSections.Length - i);
                    chargeEmission.SetColor("_EmissionColor", emission);
                    foreach (var renderer in chargeSections[i])
                        if (renderer) renderer.SetPropertyBlock(chargeEmission);
                }
            }
            if (!travelingGlow) return;
            float t = Mathf.InverseLerp(ChargeStart, ChargeFull, T);
            travelingGlow.enabled = charge;
            if (!charge && t==0) return;
            float front = Mathf.Pow(t,.74f);
            travelingGlow.transform.localPosition = new Vector3(-.91f,3.72f,Mathf.Lerp(1.47f,8.49f,front));
            travelingGlow.intensity = 2.8f+6.5f*t;
            for (int i=0; i<strips.Length; i++)
            {
                float phase = front * strips.Length-i;
                strips[i].SetColor("_EmissionColor",ChargeEmission(phase));
            }
        }

        Color ChargeEmission(float phase)
        {
            float power = charge ? Ease(-.26f,.52f,phase)*(2.1f+4.6f*Decay(Mathf.Max(0,phase-.55f),1.6f)) : 0;
            return new Color(.09f,.55f,1)*power;
        }

        Material Paint(string name, Color color, float metal = .6f)
        {
            var m = Own(new Material(definition.litShader) { name = name, color = color });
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

#if UNITY_EDITOR
        internal const float SharedPendantHeight = 6.95f;

        AfterThunderSequence(AfterThunderDefinition definition)
        {
            this.definition = definition;
        }

        internal static void WithSharedGeometry(AfterThunderDefinition definition, Transform sandbox,
            string key, System.Action<GameObject> publish, System.Func<Vector3, float> surfaceHeight)
        {
            var geometry = new AfterThunderSequence(definition);
            try
            {
                geometry.PaintSet();
                var root = key switch
                {
                    "Gate/Pendant/01" => geometry.BuildPendantGeometry(sandbox),
                    "Gate/Canopy/01" => geometry.BuildCanopy(sandbox, SharedPendantHeight),
                    "Facade/Clerestory/01" => geometry.BuildFacade(sandbox, true),
                    "Facade/Far/01" => geometry.BuildImpactFacing(sandbox, .72f),
                    "Facade/Near/01" => geometry.BuildImpactFacing(sandbox, .58f),
                    "Facade/Outer/01" => geometry.BuildOuterFacing(sandbox),
                    "Lane/Rail/01" => geometry.BuildSharedLane(sandbox, surfaceHeight),
                    "Lane/Clinker/01" => geometry.BuildDebrisProp(sandbox, true, geometry.SlagMesh()),
                    "Lane/Slag/01" => geometry.BuildDebrisProp(sandbox, false, geometry.SlagMesh()),
                    "Interior/Trim/01" => geometry.BuildLoadingBay(sandbox),
                    "Bridge/Structure/01" => geometry.BuildBridge(sandbox, true),
                    "Lights/Beacon/01" => geometry.BuildWarningBeacon(sandbox),
                    "Boss/Attachments/01" => geometry.BuildBossAttachments(sandbox),
                    _ => throw new System.ArgumentException(key)
                };
                publish(root.gameObject);
            }
            finally
            {
                for (int i = geometry.owned.Count - 1; i >= 0; i--)
                    if (geometry.owned[i]) UnityEngine.Object.DestroyImmediate(geometry.owned[i]);
            }
        }

        void PaintSet()
        {
            steel = Paint("Oxide", new Color(.24f,.275f,.31f));
            enamel = Paint("Safety yellow", new Color(.74f,.42f,.115f),.33f);
            rim = Paint("Polished lip",new Color(.65f,.63f,.54f));
            glass = Paint("Frosted glass",new Color(.69f,.74f,.77f),.16f);
        }

        void BuildSet(AfterThunderBindings scene)
        {
            PaintSet();
            BindFacilityLighting(scene);
            if (!scene.canopy) BuildCanopy(set, 5.48f);
            if (scene.pendantPivot) BindPendant(scene.pendantPivot);
            else
            {
                chain = BuildPendantGeometry(set);
                chain.localPosition = new Vector3(1.76f,5.48f,-4.97f);
            }
            if (!scene.gantry)
            {
                var bridge = BuildBridge(set, false);
                bridge.localPosition = new Vector3(0, 7.8f, -31);
            }
            if (!scene.loadingBay) BuildInterior(Node("Loading bay", set));
            if (!scene.facade) BuildFacade(set, false);
            if (!scene.laneScenery)
            {
                lane = BuildRails(world, -5.76f);
                lane.position = halt + Vector3.forward * 12.2f;
            }

            BuildPerformanceLighting();
            if (!bossFixtures) BuildRunningLights();
        }

        Transform BuildRails(Transform parent, float x, System.Func<Vector3, float> height = null)
        {
            var rails = Node("Middle lane", parent);
            for (int i=0; i<10; i++)
            {
                var p = new Vector3(x,.54f,-22.5f+i*1.75f);
                if (height != null) p.y += height(p);
                Shape(rails,"Rail upright",p,new Vector3(.07f,1.08f,.075f),steel);
                Shape(rails,"Post foot",p-Vector3.up*.5f,new Vector3(.24f,.14f,.24f),steel);
                Shape(rails,"Reflector",p+Vector3.up*.33f,new Vector3(.074f,.108f,.079f),enamel);
            }
            foreach (float y in new[]{.41f,1.06f})
                Shape(rails,"Rail",new Vector3(x,y,-14.625f),new Vector3(.058f,.058f,15.85f),steel);
            return rails;
        }

        // The isolated stage only contains the lower storey. Extend the roofline for the low angle.
        Transform BuildFacade(Transform parent, bool thin)
        {
            var facade = Node("Clerestory", parent);
            var siding = Paint("Blue steel cladding",new Color(.22f,.29f,.36f),.32f);
            var lit = Paint("Clerestory glass",new Color(.18f,.24f,.28f),.1f);
            lit.SetColor("_EmissionColor",Ice*.68f);
            var dark = Paint("Unlit glass",new Color(.08f,.12f,.17f));
            var red = Paint("Roof marker",Color.red);
            red.SetColor("_EmissionColor",new Color(3,.044f,.008f));
            if (thin)
            {
                WindowGlass(lit, .28f);
                WindowGlass(dark, .15f);
            }
            Shape(facade,"Eaves",new Vector3(0,6.41f,-1.18f),new Vector3(72,.23f,.62f),steel);
            for (int bay=-4; bay<=4; bay++)
            {
                float x = bay*8;
                float top = Mathf.Abs(bay)<=1 ? 12.7f : 10.5f;
                if (thin)
                {
                    // Match the opaque band to the existing second-floor guardrail.
                    const float sill = 7.60f, header = 9.62f, front = -.45f;
                    Shape(facade,"Lower cladding",new Vector3(x,(6.4f+sill)/2,front),new Vector3(8,sill-6.4f,.29f),siding);
                    Shape(facade,"Upper cladding",new Vector3(x,(header+top)/2,front),new Vector3(8,top-header,.29f),siding);
                    Shape(facade,"Interior sill",new Vector3(x,sill,-.22f),new Vector3(7.94f,.14f,.49f),steel);
                    Shape(facade,"Interior lintel",new Vector3(x,header,-.22f),new Vector3(7.94f,.13f,.49f),steel);
                    Shape(facade,"End return",new Vector3(x-3.94f,8.61f,-.4f),new Vector3(.12f,2.02f,.35f),siding);
                    if (bay == 4)
                        Shape(facade,"End return",new Vector3(x+3.94f,8.61f,-.4f),new Vector3(.12f,2.02f,.35f),siding);
                }
                else
                    Shape(facade,"High bay",new Vector3(x,(6.4f+top)/2,2.1f),new Vector3(8,top-6.4f,5.4f),siding);
                Shape(facade,"Roof lip",new Vector3(x,top,-.65f),new Vector3(8,.24f,.75f),steel);
                Shape(facade,"Stanchion",new Vector3(x-3.89f,(6.4f+top)/2,-.72f),new Vector3(.22f,top-6.4f,.37f),steel);
                Shape(facade,"Sill",new Vector3(x,thin ? 7.60f : 8.06f,-.82f),new Vector3(7.7f,.14f,.46f),steel);
                for (int pane=0; pane<6; pane++)
                {
                    float dx=x-3.14f+pane*1.26f;
                    Shape(facade,"Clerestory",new Vector3(dx,thin ? 8.61f : 8.85f,-.63f),new Vector3(1.17f,thin ? 1.96f : 1.47f,.075f),
                        (bay*bay+pane*3)%7<4 ? lit : dark);
                    if (thin)
                        Shape(facade,"Rear mullion",new Vector3(dx-.63f,8.61f,-.44f),new Vector3(.11f,2.02f,.39f),steel);
                    Shape(facade,"Seam",new Vector3(dx-.63f,(top+6.4f)/2,-.65f),new Vector3(.052f,top-6.4f,.12f),steel);
                }
                Shape(facade,"Transom",new Vector3(x,8.8f,-.7f),new Vector3(7.67f,.075f,.09f),steel);
            }
            foreach (int side in new[]{-1,1})
            {
                float x = 12*side;
                if (!thin)
                {
                    for (int rib=-5; rib<=5; rib++)
                        Shape(facade,"Panel seam",new Vector3(x+rib+.5f,3.18f,-1.12f),new Vector3(.065f,6.34f,.075f),steel);
                    foreach (float y in new[]{.38f,1.13f,5.65f})
                        Shape(facade,"Wall channel",new Vector3(x,y,-1.18f),new Vector3(11.94f,.15f,.2f),steel);
                    Shape(facade,"Downpipe",new Vector3(x+side*4,3.2f,-1.41f),new Vector3(.28f,3.2f,.28f),steel,"Cylinder.fbx");
                    foreach (float h in new[]{.65f,2.75f,5.71f})
                        Shape(facade,"Collar",new Vector3(x+side*4,h,-1.41f),new Vector3(.35f,.057f,.35f),rim,"Cylinder.fbx");
                }
                const float top = 12.7f;
                Shape(facade,"Marker socket",new Vector3(x,top+.24f,-.58f),new Vector3(.24f,.51f,.24f),steel);
                Shape(facade,"Marker",new Vector3(x,top+.59f,-.58f),new Vector3(.19f,.23f,.19f),red);
            }
            FacilityFrontWindowsLayout.Apply(facade, steel, enamel);
            return facade;
        }

        static void WindowGlass(Material material, float opacity)
        {
            var color = material.color;
            color.a = opacity;
            material.color = color;
            material.SetFloat("_Surface",1);
            material.SetInt("_SrcBlend",(int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetInt("_DstBlend",(int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetInt("_ZWrite",0);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetShaderPassEnabled("ShadowCaster",false);
            material.renderQueue=(int)UnityEngine.Rendering.RenderQueue.Transparent;
        }

        Transform BuildImpactFacing(Transform parent, float height)
        {
            var facing = Node("Impact wall facing", parent);
            var siding = Paint("Blue steel cladding",new Color(.22f,.29f,.36f),.32f);
            float bottom = -6.4f * height;
            const float contact = .034f;
            var surface = Shape(facing,"Impact surface",new Vector3(0,bottom+3.2f,.018f),new Vector3(11.98f,6.38f,.032f),siding);
            surface.localRotation = Quaternion.Euler(0,180,0);
            Node("Impact point", facing).localPosition = Vector3.forward * contact;
            for (int rib=-5; rib<=5; rib++)
                Shape(facing,"Panel seam",new Vector3(rib+.5f,bottom+3.18f,.054f),new Vector3(.065f,6.34f,.047f),steel);
            foreach (float y in new[]{.38f,1.13f,5.65f})
                Shape(facing,"Wall channel",new Vector3(0,bottom+y,.10f),new Vector3(11.94f,.15f,.14f),steel);
            float pipe = height > .65f ? -4 : 4;
            Shape(facing,"Downpipe",new Vector3(pipe,bottom+3.2f,.27f),new Vector3(.28f,3.2f,.28f),steel,"Cylinder.fbx");
            foreach (float y in new[]{.65f,2.75f,5.71f})
                Shape(facing,"Collar",new Vector3(pipe,bottom+y,.27f),new Vector3(.35f,.057f,.35f),rim,"Cylinder.fbx");
            return facing;
        }

        Transform BuildOuterFacing(Transform parent)
        {
            var facing = Node("Outer wall facing", parent);
            var siding = Paint("Blue steel cladding",new Color(.22f,.29f,.36f),.32f);
            Shape(facing,"Outer cladding",Vector3.zero,new Vector3(5.98f,6.38f,.032f),siding);
            for (int rib=-2; rib<=2; rib++)
                Shape(facing,"Panel seam",new Vector3(rib+.5f,0,-.034f),new Vector3(.065f,6.34f,.047f),steel);
            foreach (float y in new[]{-2.82f,-2.07f,2.45f})
                Shape(facing,"Wall channel",new Vector3(0,y,-.082f),new Vector3(5.94f,.15f,.14f),steel);
            return facing;
        }

        void BuildInterior(Transform parent)
        {
            var concrete = Paint("Ribbed panels",new Color(.39f,.445f,.48f),.17f);
            var marker = Paint("Standby strip",Amber);
            marker.SetColor("_EmissionColor",Amber*.68f);
            foreach (int side in new[]{-1,1})
            {
                float x = 5.25f*side;
                Shape(parent,"Inner wall",new Vector3(6.96f*side,2.6f,12),new Vector3(.4f,5.2f,16),concrete);
                Shape(parent,"Loading bay end",new Vector3(5.67f*side,2.6f,16),new Vector3(2.6f,5.2f,.3f),concrete);
                Shape(parent,"Kick plate",new Vector3(x,.11f,11.5f),new Vector3(.28f,.21f,14),steel);
                for (int k=0;k<8;k++)
                {
                    float z = 4.85f + 1.86f*k;
                    Shape(parent,"Rib",new Vector3(side*6.69f,2.65f,z),new Vector3(.22f,5.3f,.19f),steel);
                    Shape(parent,"Stripe",new Vector3(side*6.52f,1.63f,z),new Vector3(.12f,.13f,1.83f),enamel);
                    Shape(parent,"Safety post",new Vector3(x,.79f,z),new Vector3(.119f,1.5f,.13f),steel);
                    Shape(parent,"Safety light",new Vector3(x,1.31f,z),new Vector3(.136f,.06f,.15f),marker);
                }
                foreach (float h in new[]{.71f,1.47f})
                    Shape(parent,"Loading bay rail",new Vector3(x,h,11.38f),new Vector3(.094f,.083f,13.2f),steel);
            }
        }

        Transform BuildWarningBeacon(Transform parent)
        {
            var beacon = Node("Loading warning", parent);
            var lens = Paint("Warning lens", new Color(.62f,.045f,.012f),.18f);
            Shape(beacon, "Wall backplate", new Vector3(0,0,.13f), new Vector3(.54f,.37f,.14f), steel);
            Shape(beacon, "Stand-off", new Vector3(0,0,-.09f), new Vector3(.23f,.13f,.39f), steel);
            Shape(beacon, "Beacon base", new Vector3(0,.04f,-.26f), new Vector3(.41f,.10f,.41f), steel);
            Shape(beacon, "Beacon lens", new Vector3(0,.22f,-.26f), new Vector3(.29f,.14f,.29f), lens, "Cylinder.fbx");
            Shape(beacon, "Beacon cap", new Vector3(0,.40f,-.26f), new Vector3(.35f,.08f,.35f), steel);
            Node("Sweep pivot", beacon).localPosition = new Vector3(0,.21f,-.44f);
            return beacon;
        }
#endif

        void BuildPerformanceLighting()
        {
            if (!warning && !facilityLighting)
            {
                warning = Lamp(set,"Beacon sweep",new Vector3(4.7f,4.6f,-3.5f),new Color(1,.045f,.01f),45,17);
                warning.type = LightType.Spot;
                warning.spotAngle = 54;
                warning.innerSpotAngle = 19;
            }
            if (!interior) interior = Lamp(set,"Reflected light",new Vector3(-1,3.5f,1),Ice,0,22);
            if (!flare) flare = Lamp(set,"Sky spill",new Vector3(2,6,-19),Ice,0,53);
            if (!edge) edge = Lamp(set,"Moving edge",new Vector3(0,5,-10),Amber,0,19);
            if (!bounce)
            {
                bounce = Lamp(set,"Headlamp bounce",new Vector3(0,1.23f,3.2f),Ice,0,22);
                bounce.type = LightType.Spot;
                bounce.innerSpotAngle = 40;
                bounce.spotAngle = 96;
                bounce.shadows = LightShadows.Soft;
                bounce.transform.rotation = Quaternion.Euler(-3,-19,0);
            }
            if (!gold && !facilityLighting && chain)
                gold = Lamp(chain,"Pendant bounce",new Vector3(.45f,-1.6f,.44f),Amber,0,3);
        }

#if UNITY_EDITOR
        Transform BuildLoadingBay(Transform parent)
        {
            var bay = Node("Loading bay", parent);
            var panel = Paint("Loading bay cladding", new Color(.39f,.445f,.48f),.17f);
            var lens = Paint("Standby strip", Amber);
            foreach (int side in new[] { -1, 1 })
            {
                // Front-wall returns supply the backing and collision for each short section.
                // Leave both doorways and the interior cross route open.
                var section = Node(side < 0 ? "West return" : "East return", bay);
                section.localPosition = new Vector3(side * 13f, 0f, -.101f);
                Shape(section, "Ribbed wall skin", new Vector3(0, 2.78f, .014f), new Vector3(6.2f, 5.54f, .028f), panel);
                Shape(section, "Kick plate", new Vector3(0, .22f, .053f), new Vector3(6.2f, .34f, .055f), steel);
                Shape(section, "Safety marking", new Vector3(0, 1.8f, .043f), new Vector3(6.2f, .105f, .022f), enamel);
                for (int i = -4; i <= 4; i++)
                    Shape(section, "Stiffening rib", new Vector3(i * .68f, 2.78f, .043f), new Vector3(.083f, 5.54f, .046f), steel);
                foreach (float end in new[] { -2.8f, 0f, 2.8f })
                {
                    Shape(section, "Safety post", new Vector3(end, .76f, .095f), new Vector3(.13f, 1.48f, .13f), steel);
                    Shape(section, "Safety lens", new Vector3(end, 1.31f, .168f), new Vector3(.13f, .084f, .038f), lens);
                }
                foreach (float height in new[] { .71f, 1.47f })
                    Shape(section, "End guard", new Vector3(0f, height, .122f), new Vector3(5.7f, .075f, .074f), steel);
            }
            return bay;
        }

        Transform BuildCanopy(Transform parent, float height)
        {
            var canopy = Node("Gate canopy",parent);
            float lift = height - 5.48f;
            Shape(canopy,"Header",new Vector3(0,height,-4.97f),new Vector3(16,.26f,.39f),steel);
            Shape(canopy,"Lower flange",new Vector3(0,5.34f+lift,-4.97f),new Vector3(16.16f,.047f,.51f),steel);
            Shape(canopy,"Lamp clamp",new Vector3(1.76f,height-.16f,-4.97f),new Vector3(.39f,.115f,.46f),enamel);
            foreach (int side in new[]{-1,1})
            {
                Shape(canopy,"Canopy post",new Vector3(side*7.92f,2.7f+lift/2,-4.97f),new Vector3(.24f,5.5f+lift,.29f),steel);
                Shape(canopy,"Rafter",new Vector3(side*7.92f,5.46f+lift,-2.48f),new Vector3(.24f,.28f,5),steel);
                Shape(canopy,"Knee brace",new Vector3(side*7.26f,4.81f+lift,-4.97f),new Vector3(1.89f,.16f,.21f),steel)
                    .localRotation = Quaternion.Euler(0,0,-45*side);
                Shape(canopy,"Gusset",new Vector3(side*7.91f,5.31f+lift,-4.746f),new Vector3(.49f,.61f,.042f),steel);
                foreach (float y in new[]{5.12f,5.48f})
                    foreach (float dx in new[]{-.155f,.155f})
                        Shape(canopy,"Rivet",new Vector3(side*7.91f+dx,y+lift,-4.714f),Vector3.one*.068f,rim,"Sphere.fbx");
                Shape(canopy,"Column shoe",new Vector3(side*7.92f,.36f,-4.97f),new Vector3(.38f,.72f,.43f),steel);
                for (int band=0; band<3; band++)
                    Shape(canopy,"Safety band",new Vector3(side*7.92f,.23f+band*.16f,-4.97f),new Vector3(.386f,.071f,.44f),enamel);
            }
            return canopy;
        }

        Transform BuildPendantGeometry(Transform parent)
        {
            var pendant = Node("Bay 04 | hanging light", parent);
            var link = ChainLink();
            for (int i=0; i<10; i++)
            {
                var ring = Node("Chain link",pendant);
                ring.localPosition = Vector3.down*(.228f+i*.085f);
                ring.localRotation = Quaternion.Euler(0,i%2*90+28,0);
                ring.gameObject.AddComponent<MeshFilter>().sharedMesh = link;
                ring.gameObject.AddComponent<MeshRenderer>().sharedMaterial = steel;
            }
            Shape(pendant,"Cap",Vector3.down*1.06f,new Vector3(.28f,.13f,.28f),steel,"Cylinder.fbx");
            var shell = Node("Pressed shade",pendant);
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
            Shape(pendant,"Reflector",Vector3.down*1.425f,new Vector3(1.235f,.018f,1.235f),rim,"Cylinder.fbx");
            Shape(pendant,"Diffuser",Vector3.down*1.415f,new Vector3(.61f,.26f,.61f),glass,"Sphere.fbx");
            for (int i=0; i<8; i++)
            {
                var latch = Node("Guard",pendant);
                latch.localRotation = Quaternion.Euler(0,45*i,0);
                Shape(latch,"Clip",new Vector3(.573f,-1.432f,0),new Vector3(.052f,.061f,.067f),steel);
                Shape(latch,"Cage",new Vector3(.166f,-1.513f,0),new Vector3(.36f,.017f,.017f),steel)
                    .localRotation = Quaternion.Euler(0,18,20);
            }
            return pendant;
        }

        Mesh ChainLink()
        {
            const int segments = 16, sides = 6;
            var mesh = Own(new Mesh { name = "Oval link" });
            var points = new List<Vector3>();
            var faces = new List<int>();
            for (int i=0; i<segments; i++)
            {
                float a = i*2*Mathf.PI/segments;
                var centre = new Vector3(.034f*Mathf.Cos(a),.058f*Mathf.Sin(a),0);
                var normal = new Vector3(.058f*Mathf.Cos(a),.034f*Mathf.Sin(a),0).normalized;
                for (int j=0; j<sides; j++)
                {
                    float b = j*2*Mathf.PI/sides;
                    points.Add(centre+.009f*(normal*Mathf.Cos(b)+Vector3.forward*Mathf.Sin(b)));
                    int v=i*sides+j, w=i*sides+(j+1)%sides;
                    int next=(v+sides)%(segments*sides), other=(w+sides)%(segments*sides);
                    faces.AddRange(new[]{v,next,w, w,next,other});
                }
            }
            mesh.SetVertices(points);
            mesh.SetTriangles(faces,0);
            mesh.RecalculateNormals();
            return mesh;
        }

        Transform BuildBridge(Transform parent, bool shared)
        {
            const float railSpacing = 1.6f;
            const float platformWidth = 16f;
            const float sidePlatformWidth = 8f;
            const float platformDepth = 4f;
            const float sideCenter = 24f;
            const float endInset = .11f;
            const float flareLength = 4.2426407f;
            const float flareWidth = 2.1213203f;
            float width = shared ? SharedBridgeWidth : 47f;
            int lastRail = Mathf.FloorToInt((width * .5f - .79f) / railSpacing);
            var beam = Node("Gantry", parent);
            Shape(beam,"Footway",Vector3.zero,new Vector3(width,.36f,SharedBridgeDepth),steel);

            if (shared)
            {
                // Middle-lane skybridge platform (16 x 4 m) and the mirrored left/right
                // lane platforms (8 x 4 m): each raised deck is 4 m wide front-to-back,
                // leaves a 2 m walkway on both sides and rejoins the 2 m deck by 45 degree
                // flares. The side platforms close their outer end at the stair landings.
                void AddFlare(float xFull, float xNarrow, int zSide)
                {
                    var a = new Vector2(xFull, zSide * 4f);
                    var b = new Vector2(xNarrow, zSide * 1f);
                    Vector2 along = (b - a).normalized;
                    var perpendicular = new Vector2(-along.y, along.x);
                    if (perpendicular.y * zSide > 0f) perpendicular = -perpendicular;
                    Vector2 center = (a + b) * .5f + perpendicular * (flareWidth * .5f);
                    float yaw = Mathf.Atan2(-along.y, along.x) * Mathf.Rad2Deg;
                    var rotation = Quaternion.Euler(0f, yaw, 0f);
                    // The flare deck sits 1 mm low so its hidden overlap under the
                    // wing deck and original footway cannot z-fight with their top faces.
                    Shape(beam, "Wing Flare Deck", new Vector3(center.x, -.001f, center.y),
                        new Vector3(flareLength, .36f, flareWidth), steel).localRotation = rotation;
                    Shape(beam, "Flare Guard", new Vector3((xFull + xNarrow) * .5f, 1.28f, zSide * 2.39f),
                        new Vector3(flareLength, .07f, .07f), enamel).localRotation = rotation;
                    Shape(beam, "Flare Stringer", new Vector3((xFull + xNarrow) * .5f, .77f, zSide * 2.39f),
                        new Vector3(flareLength, .05f, .05f), steel).localRotation = rotation;
                    Shape(beam, "Flare Channel", new Vector3((xFull + xNarrow) * .5f, -.64f, zSide * 2.26f),
                        new Vector3(flareLength, .16f, .22f), steel).localRotation = rotation;
                    for (int i = 0; i < 3; i++)
                    {
                        float t = (i + 1) * .25f;
                        float x = Mathf.Lerp(xFull, xNarrow, t);
                        Shape(beam, "Flare Rail", new Vector3(x, .66f, zSide * (3.89f - 3f * t)),
                            new Vector3(.08f, 1.3f, .08f), steel);
                        if (i == 1) continue;
                        Shape(beam, "Flare Lattice", new Vector3(x, -.38f, zSide * (3.76f - 3f * t)),
                            new Vector3(1.71f, .096f, .13f), steel).localRotation =
                            rotation * Quaternion.Euler(0f, 0f, i == 0 ? 18f : -18f);
                    }
                }

                void Brace(string name, Vector3 a, Vector3 b)
                {
                    Vector3 span = b - a;
                    Shape(beam, name, (a + b) * .5f, new Vector3(span.magnitude, .096f, .13f), steel)
                        .localRotation = Quaternion.FromToRotation(Vector3.right, span);
                }

                void AddSection(float centerX, float sectionWidth, bool outerEnd, int outerSign)
                {
                    Shape(beam, "Platform Deck", new Vector3(centerX, .24f, 0f),
                        new Vector3(sectionWidth, .12f, platformDepth), steel);
                    float straightSpan = outerEnd ? sectionWidth - endInset : sectionWidth;
                    float straightCenter = outerEnd ? centerX - outerSign * endInset * .5f : centerX;
                    foreach (int zSide in new[] { -1, 1 })
                    {
                        float z = zSide;
                        Shape(beam, "Wing Deck", new Vector3(centerX, 0f, z * 2.5f),
                            new Vector3(sectionWidth, .36f, 3f), steel);
                        Shape(beam, "Wing Guard", new Vector3(straightCenter, 1.28f, z * 3.89f),
                            new Vector3(straightSpan, .07f, .07f), enamel);
                        Shape(beam, "Wing Stringer", new Vector3(straightCenter, .77f, z * 3.89f),
                            new Vector3(straightSpan, .05f, .05f), steel);
                        Shape(beam, "Wing Channel", new Vector3(straightCenter, -.64f, z * 3.76f),
                            new Vector3(straightSpan, .16f, .22f), steel);
                        float lastX = outerEnd ? centerX + outerSign * (sectionWidth * .5f - endInset)
                            : centerX + sectionWidth * .5f;
                        float firstX = centerX - outerSign * sectionWidth * .5f;
                        int railCount = outerEnd ? 6 : 11;
                        for (int i = 0; i < railCount; i++)
                        {
                            float t = i / (float)(railCount - 1);
                            float x = outerEnd ? Mathf.Lerp(lastX, firstX, t)
                                : Mathf.Lerp(centerX - sectionWidth * .5f, centerX + sectionWidth * .5f, t);
                            Shape(beam, "Wing Rail", new Vector3(x, .66f, z * 3.89f),
                                new Vector3(.08f, 1.3f, .08f), steel);
                            if (outerEnd)
                            {
                                // One diagonal per bay. The outermost node is shared with the apron.
                                if (i == 0) continue;
                                float previous = Mathf.Lerp(lastX, firstX, (i - 1f) / (railCount - 1));
                                Brace("Wing Lattice", new Vector3(previous, i % 2 == 1 ? -.64f : -.16f, z * 3.76f),
                                    new Vector3(x, i % 2 == 1 ? -.16f : -.64f, z * 3.76f));
                                continue;
                            }
                            Shape(beam, "Wing Lattice", new Vector3(x, -.38f, z * 3.76f),
                                new Vector3(1.71f, .096f, .13f), steel).localRotation =
                                Quaternion.Euler(0f, 0f, i % 2 == 0 ? 18f : -18f);
                        }
                        float[] arms = outerEnd ? new[] { -2.8f, 0f, 2.8f } : new[] { -6f, -3f, 0f, 3f, 6f };
                        foreach (float offset in arms)
                            Shape(beam, "Wing Outrigger", new Vector3(centerX + offset, -.28f, z * 2.36f),
                                new Vector3(.18f, .2f, 2.68f), steel);
                        // The platform outer end stays open across its full 8 m width: the
                        // widened landing apron below fills the drop, so no wing end guard.
                    }
                }

                AddSection(0f, platformWidth, false, 0);
                AddSection(-sideCenter, sidePlatformWidth, true, -1);
                AddSection(sideCenter, sidePlatformWidth, true, 1);
                foreach (int zSide in new[] { -1, 1 })
                {
                    AddFlare(8f, 11f, zSide);
                    AddFlare(-8f, -11f, zSide);
                    AddFlare(-20f, -17f, zSide);
                    AddFlare(20f, 17f, zSide);
                }

                const float narrowStart = 11f;
                const float narrowEnd = 17f;
                const float narrowLength = narrowEnd - narrowStart;
                const float narrowCenter = (narrowStart + narrowEnd) * .5f;
                foreach (int zSide in new[] { -1, 1 })
                {
                    foreach (int xSide in new[] { -1, 1 })
                    {
                        Shape(beam, "Channel", new Vector3(xSide * narrowCenter, -.64f, zSide * .76f),
                            new Vector3(narrowLength, .16f, .22f), steel);
                        Shape(beam, "Guard", new Vector3(xSide * narrowCenter, 1.28f, zSide * .89f),
                            new Vector3(narrowLength, .07f, .07f), enamel);
                        Shape(beam, "Stringer", new Vector3(xSide * narrowCenter, .77f, zSide * .89f),
                            new Vector3(narrowLength, .05f, .05f), steel);
                    }
                    for (int i = -lastRail; i <= lastRail; i++)
                    {
                        float x = i * railSpacing;
                        if (Mathf.Abs(x) < narrowStart - .001f || Mathf.Abs(x) > narrowEnd + .001f) continue;
                        Shape(beam, "Rail", new Vector3(x, .66f, zSide * .89f),
                            new Vector3(.08f, 1.3f, .08f), steel);
                        Shape(beam, "Lattice", new Vector3(x, -.38f, zSide * .76f),
                            new Vector3(1.71f, .096f, .13f), steel).localRotation =
                            Quaternion.Euler(0f, 0f, i % 2 == 0 ? 18f : -18f);
                    }
                }
                const float pier = 17.7f;
                foreach (int xSide in new[] { -1, 1 })
                {
                    Shape(beam, "Pier", new Vector3(xSide * pier, -3.9f, 0f), new Vector3(.56f, 7.8f, .84f), steel);
                    Shape(beam, "Pier foundation", new Vector3(xSide * pier, -7.61f, 0f), new Vector3(1.08f, .38f, 1.18f), steel);
                    foreach (float direction in new[] { -1f, 1f })
                    {
                        var lower = new Vector3(xSide * pier, -2.6f, 0f);
                        var upper = new Vector3(xSide * (pier + direction * 3.4f), -.5f, 0f);
                        var span = upper - lower;
                        Shape(beam, "Cantilever knee", (lower + upper) * .5f, new Vector3(span.magnitude, .24f, .48f), steel)
                            .localRotation = Quaternion.FromToRotation(Vector3.right, span);
                    }
                }
                // Keep the full-width bypass outside the trap grids. The upper rails and
                // lower channels turn at different insets, just as on the wing sides.
                const float apronLength = 1.19f;
                const float apronWidth = 8f;
                const float apronCenter = 28f + apronLength * .5f;
                const float apronOuter = 28f + apronLength;
                const float apronGuardStart = 28f - endInset;
                const float apronGuardEnd = apronOuter - endInset;
                const float apronGuardLength = apronGuardEnd - apronGuardStart;
                const float apronGuardCenter = (apronGuardStart + apronGuardEnd) * .5f;
                const float apronEndChannel = apronOuter - .24f;
                // Butt the longitudinal channel against the inside face of the transverse beam.
                const float channelStop = apronEndChannel - .11f;
                foreach (int xSide in new[] { -1, 1 })
                {
                    float sign = xSide;
                    Shape(beam, "Landing Apron Deck", new Vector3(sign * apronCenter, 0f, 0f),
                        new Vector3(apronLength, .36f, apronWidth), steel);
                    foreach (int zSide in new[] { -1, 1 })
                    {
                        float z = zSide;
                        Shape(beam, "Apron Guard", new Vector3(sign * apronGuardCenter, 1.28f, z * 3.89f),
                            new Vector3(apronGuardLength, .07f, .07f), enamel);
                        Shape(beam, "Apron Stringer", new Vector3(sign * apronGuardCenter, .77f, z * 3.89f),
                            new Vector3(apronGuardLength, .05f, .05f), steel);
                        Shape(beam, "Apron Channel", new Vector3(sign * (apronGuardStart + channelStop) * .5f, -.64f, z * 3.76f),
                            new Vector3(channelStop - apronGuardStart, .16f, .22f), steel);
                        Shape(beam, "Apron Rail", new Vector3(sign * apronGuardEnd, .66f, z * 3.89f),
                            new Vector3(.08f, 1.3f, .08f), steel);
                        Shape(beam, "Apron End Guard", new Vector3(sign * apronGuardEnd, 1.28f, z * 2.39f),
                            new Vector3(.07f, .07f, 3f), enamel);
                        Shape(beam, "Apron End Stringer", new Vector3(sign * apronGuardEnd, .77f, z * 2.39f),
                            new Vector3(.05f, .05f, 3f), steel);
                        Shape(beam, "Apron End Channel", new Vector3(sign * apronEndChannel, -.64f, z * 2.38f),
                            new Vector3(.22f, .16f, 2.98f), steel);
                        Brace("Apron Lattice", new Vector3(sign * apronGuardStart, -.64f, z * 3.76f),
                            new Vector3(sign * apronEndChannel, -.16f, z * 3.76f));
                        var knee = new Vector3(sign * apronEndChannel, -.64f, z * 2.39f);
                        Brace("Apron End Lattice", new Vector3(knee.x, -.16f, z * 3.76f), knee);
                        Brace("Apron End Lattice", knee, new Vector3(knee.x, -.16f, z * .89f));
                        Shape(beam, "Apron Middle Rail", new Vector3(sign * apronGuardEnd, .66f, z * 2.39f),
                            new Vector3(.08f, 1.3f, .08f), steel);
                        Shape(beam, "Apron End Rail", new Vector3(sign * apronGuardEnd, .66f, z * .89f),
                            new Vector3(.08f, 1.3f, .08f), steel);
                        // Return both rails to the landing face, past the inset corner post.
                        float returnX = sign * (apronGuardEnd + apronOuter) * .5f;
                        Shape(beam, "Apron Return Guard", new Vector3(returnX, 1.28f, z * .89f),
                            new Vector3(endInset, .07f, .07f), enamel);
                        Shape(beam, "Apron Return Stringer", new Vector3(returnX, .77f, z * .89f),
                            new Vector3(endInset, .05f, .05f), steel);
                    }
                    Shape(beam, "Apron Header", new Vector3(sign * apronEndChannel, -.64f, 0f),
                        new Vector3(.22f, .16f, 1.78f), steel);
                    foreach (float z in new[] { -2.39f, 0f, 2.39f })
                        Shape(beam, "Apron Outrigger", new Vector3(sign * apronGuardCenter, -.37f, z),
                            new Vector3(apronGuardLength, .38f, .18f), steel);
                }
                return beam;
            }

            foreach (int zSide in new[]{-1,1})
            {
                Shape(beam,"Channel",new Vector3(0,-.64f,zSide*.76f),new Vector3(width,.16f,.22f),steel);
                Shape(beam,"Guard",new Vector3(0,1.28f,zSide*.89f),new Vector3(width,.07f,.07f),enamel);
                Shape(beam,"Stringer",new Vector3(0,.77f,zSide*.89f),new Vector3(width,.05f,.05f),steel);
                for (int i = -lastRail; i <= lastRail; i++)
                {
                    Shape(beam,"Rail",new Vector3(i*railSpacing,.66f,.89f*zSide),new Vector3(.08f,1.3f,.08f),steel);
                    float latticeLength = Mathf.Abs(i) == lastRail ? 1.6f : 1.71f;
                    Shape(beam,"Lattice",new Vector3(i*railSpacing,-.38f,.76f*zSide),new Vector3(latticeLength,.096f,.13f),steel)
                        .localRotation = Quaternion.Euler(0,0,i%2==0?18:-18);
                }
                for (int i=0; i<3; i++)
                    Shape(beam,"Pier",new Vector3(zSide*(9.3f+i*6f),-3.9f,0),new Vector3(.56f,7.8f,.84f),steel);
            }
            return beam;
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

        Transform BuildBossAttachments(Transform parent)
        {
            var fixtures = Node("After Thunder attachments", parent);
            var heads = Node("Running lights", fixtures);
            var lens = Paint("Headlight lens", Ice, .1f);
            lens.SetColor("_EmissionColor", Ice * 4f);
            foreach (int side in new[] { -1, 1 })
            {
                var head = Node(side < 0 ? "Left" : "Right", heads);
                head.localPosition = new Vector3(side * 1.46f, 1.87f, 4.05f);
                Shape(head, "Housing", Vector3.zero, new Vector3(.52f,.31f,.47f), steel);
                Shape(head, "Cold lens", Vector3.forward * .245f, new Vector3(.44f,.2f,.05f), lens);
                var beam = Node("Road light", head);
                beam.SetLocalPositionAndRotation(Vector3.forward * .3f, Quaternion.Euler(6f, side * 4f, 0f));
                Shaft(beam);
            }
            var rail = Node("Induction strips", fixtures);
            var stripMaterial = Paint("Induction strip", new Color(.07f,.13f,.18f));
            for (int i = 0; i < strips.Length; i++)
            {
                var section = Node($"Strip {i + 1:00}", rail);
                foreach (int side in new[] { -1, 1 })
                {
                    var p = new Vector3(side * (i < 2 ? .56f : .503f), 3.63f, 1.68f + i * .566f);
                    Shape(section, "Charge strip", p, new Vector3(.069f,.039f,.493f), stripMaterial);
                    Shape(section, "Charge notch", p + new Vector3(0,.059f,-.21f), new Vector3(.07f,.1f,.023f), stripMaterial);
                }
            }
            return fixtures;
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
            var m = Own(new Material(definition.lightShaftShader));
            m.SetVector("_Tint", Ice.linear * .26f);
            cone.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = cone.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = m;
        }

#endif
        static float Decay(float age, float speed) => age < 0 ? 0 : Mathf.Exp(-age*speed);
        static float Swing(float age, float drag) => Mathf.Sin(age*3.74f)*Decay(age,drag);

        void SampleSet(float before)
        {
            float t=T;
            SetBossFill(t >= 15f && t < 29f && !handedBack);
            float cold = SampleFirstWave(before);
            float approach = Ease(6,10.8f,t) * (1-Ease(11.8f,13,t));
            float fire = .78f*Decay(t-FarHit,2.3f)+Decay(t-NearHit,2.05f);
            float after = Ease(11,12.5f,t) * (1-Ease(13,25,t));
            float head = Ease(28.45f,29.35f,t);
            if (bounce) bounce.intensity = 365*head;
            if (bounce) bounce.transform.localPosition = new Vector3(-1.27f,.93f,Mathf.Lerp(1.15f,3.4f,head));
            float heat = .55f*approach + 1.45f*fire + .08f*after;
            float signal = Mathf.Repeat(t+.35f,13.25f);
            float warningYaw = 84 + 28*signal;
            float warningPower = 145*(1-Ease(1.4f,3.2f,signal));
            if (facilityLighting) facilityLighting.SampleAfterThunderWarning(warningYaw, warningPower);
            else if (warning)
            {
                warning.transform.localRotation = Quaternion.Euler(8, warningYaw, 0);
                warning.intensity = warningPower;
            }
            if (interior) interior.color = Color.Lerp(Ice,Amber,Ease(5,6,t));
            if (flare) flare.color = Color.Lerp(Ice,Amber,Ease(5,6,t));
            if (interior) interior.intensity = 95*cold+76*heat;
            if (flare) flare.intensity = 1470*cold+1120*heat;
            if (edge) edge.transform.localPosition = new Vector3(Mathf.Lerp(12,-11,Ease(7,11,t)),3.1f,-7);
            if (edge) edge.intensity = approach*54+after*52;
            if (gold) gold.color = Color.Lerp(Amber,Ice,head);
            float pendantSpill = 1.2f*Ease(6,6.85f,t)*(1-Ease(7,9,t))+2*fire+.7f*head;
            if (gold) gold.intensity = pendantSpill;
            if (gold) gold.transform.localPosition = new Vector3(Mathf.Lerp(.56f,-.49f,Ease(6,7.5f,t)),-1.62f,.32f);
            Color reflection = Ice*(cold+.27f*head)+Amber*(heat+.31f*pendantSpill);
            if (rim) rim.SetColor("_EmissionColor", reflection*.76f);
            if (glass) glass.SetColor("_EmissionColor", reflection*1.6f+Ice*.09f);
            float swing = 16*Swing(t-3,.74f)+23*Swing(t-NearHit,1.21f)-5*Swing(t-14.6f,.94f)+9*Swing(t-29,1);
            Reflect(pendantRim, rimLight, reflection * .76f);
            Reflect(pendantGlass, glassLight, reflection * 1.6f + Ice * .09f, facilityLighting);
            if (chain) chain.localRotation = chainRest * Quaternion.Euler(.33f*swing,0,swing);
            float shake = .032f*Decay(t-3,9)*Mathf.Sin((t-3)*56)+.103f*Decay(t-NearHit,6)*Mathf.Sin((t-NearHit)*32);
            view.Shake = new Vector3(shake*.27f,shake,shake*-.51f);
            float hop = .22f*Bounce(t-14,.22f)+.073f*Bounce(t-14.22f,.13f)+.092f*Bounce(t-15.08f,.31f);
            if (chip) chip.localPosition = chipRest + Vector3.up * hop;
            if (chip) chip.localRotation = Quaternion.Euler(12,32+Ease(15.08f,15.39f,t)*94,hop*560);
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
