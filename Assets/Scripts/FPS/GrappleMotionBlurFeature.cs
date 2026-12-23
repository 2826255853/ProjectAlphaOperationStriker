using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

public sealed class GrappleMotionBlurFeature : ScriptableRendererFeature
{
    internal struct MotionSample
    {
        public bool Active;
        public float Speed;
        public float Acceleration;
        public float Tension;
        public bool Aiming;
        public float Impact;
        public Vector3 Focus;
    }

    public enum SampleCount { Low = 8, Medium = 16, High = 24 }

    private const string ShaderName = "Hidden/GrappleMotionBlur";
    private const string Samples8Keyword = "GRAPPLE_BLUR_SAMPLES_8";
    private const string Samples24Keyword = "GRAPPLE_BLUR_SAMPLES_24";

    [SerializeField] private Shader blurShader;
    [SerializeField, Range(0f, 1.5f)] private float strength = .6f;
    [SerializeField] private SampleCount samples = SampleCount.Medium;

    [Header("Streaks")]
    // Screen fraction around the vanishing point that stays perfectly sharp.
    [SerializeField, Range(0f, .6f)] private float clearRadius = .2f;
    [SerializeField, Range(.05f, 1f)] private float clearFalloff = .4f;
    // Longest streak at full strength, as a fraction of the screen height.
    [SerializeField, Range(.02f, .5f)] private float maxSpread = .12f;

    [Header("Motion Response")]
    // Camera speed below this adds no blur beyond the rope and impacts.
    [SerializeField, Min(0f)] private float minSpeed = 4f;
    [SerializeField, Min(.1f)] private float fullSpeed = 16f;
    [SerializeField, Range(0f, 1f)] private float accelerationWeight = .35f;
    // Acceleration that reaches the full bonus. The yank from rest is far above it.
    [SerializeField, Min(.1f)] private float accelerationReference = 40f;
    // Baseline while the rope pulls, so the blur is present as the speed ramps up.
    [SerializeField, Range(0f, 1f)] private float tensionFloor = .6f;
    // Faint pull toward the anchor while the hook flies, before the yank.
    [SerializeField, Range(0f, 1f)] private float anticipation = .12f;
    [SerializeField, Min(.01f)] private float attackTime = .07f;
    // Short, so a landing or a release reads as a stop instead of a smear.
    [SerializeField, Min(.01f)] private float releaseTime = .2f;

    private Material material;
    private Pass pass;

    public override void Create()
    {
        CoreUtils.Destroy(material);
        Shader shader = blurShader ? blurShader : Shader.Find(ShaderName);
        material = shader && shader.isSupported ? CoreUtils.CreateEngineMaterial(shader) : null;
        if (material)
        {
            CoreUtils.SetKeyword(material, Samples8Keyword, samples == SampleCount.Low);
            CoreUtils.SetKeyword(material, Samples24Keyword, samples == SampleCount.High);
        }
        pass = new Pass(this) { renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing };
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        CameraData cameraData = renderingData.cameraData;
        Camera camera = cameraData.camera;
        if (!Application.isPlaying || !material || !camera || camera.cameraType != CameraType.Game ||
            cameraData.renderType != CameraRenderType.Base)
            return;

        PlayerGrappleController grapple = camera.GetComponentInParent<PlayerGrappleController>();
        if (!grapple || !grapple.TryGetMotionBlur(camera, out MotionSample sample))
        {
            pass.Clear(camera);
            return;
        }

        if (pass.Prepare(camera, sample, material))
            renderer.EnqueuePass(pass);
    }

    protected override void Dispose(bool disposing)
    {
        pass = null;
        CoreUtils.Destroy(material);
        material = null;
    }

    private sealed class Pass : ScriptableRenderPass
    {
        private const float Invisible = .004f;
        private const float FocusSmoothing = .05f;
        private const float ImpactDecay = .08f;

        private static readonly int CenterId = Shader.PropertyToID("_GrappleBlurCenter");
        private static readonly int ParamsId = Shader.PropertyToID("_GrappleBlurParams");

        private sealed class MotionState
        {
            public int Frame = -1;
            public float Level;
            public float Impact;
            public float Direction;
            public Vector2 Center;
            public bool HasCenter;
        }

        private readonly GrappleMotionBlurFeature feature;
        private readonly ConditionalWeakTable<Camera, MotionState> states = new();
        private readonly MaterialPropertyBlock properties = new();
        private Material material;

        public Pass(GrappleMotionBlurFeature owner)
        {
            feature = owner;
            requiresIntermediateTexture = true;
        }

        public void Clear(Camera camera) => states.Remove(camera);

        public bool Prepare(Camera camera, MotionSample sample, Material blurMaterial)
        {
            if (!states.TryGetValue(camera, out MotionState state))
            {
                if (!sample.Active) return false;
                state = new MotionState();
                states.Add(camera, state);
            }

            int frame = Time.frameCount;
            if (state.Frame != frame)
            {
                if (state.Frame != frame - 1)
                {
                    state.Level = state.Impact = 0f;
                    state.HasCenter = false;
                }

                state.Frame = frame;
                float dt = Mathf.Min(Time.unscaledDeltaTime, .1f);
                float speed = Mathf.InverseLerp(feature.minSpeed,
                    Mathf.Max(feature.minSpeed + .01f, feature.fullSpeed), sample.Speed);
                float acceleration = Mathf.Clamp01(sample.Acceleration / feature.accelerationReference);
                float moving = speed * (1f + feature.accelerationWeight * acceleration);
                float target = Mathf.Max(moving, feature.tensionFloor * sample.Tension);
                if (sample.Aiming) target = Mathf.Max(target, feature.anticipation);

                float response = target > state.Level ? feature.attackTime : feature.releaseTime;
                state.Level = Mathf.Lerp(state.Level, target, 1f - Mathf.Exp(-dt / response));
                state.Impact = Mathf.Max(sample.Impact, state.Impact * Mathf.Exp(-dt / ImpactDecay));

                if (sample.Active)
                {
                    Vector2 center = Project(camera, sample.Focus, out float direction);
                    // Keep the anchor sharp as soon as the player turns the camera.
                    float blend = state.HasCenter && !sample.Aiming
                        ? 1f - Mathf.Exp(-dt / FocusSmoothing) : 1f;
                    state.Center = Vector2.Lerp(state.Center, center, blend);
                    state.Direction = Mathf.Lerp(state.Direction, direction, blend);
                    state.HasCenter = true;
                }
            }

            float intensity = feature.strength * (state.Level + state.Impact);
            if (intensity < Invisible || !state.HasCenter)
            {
                if (!sample.Active) Clear(camera);
                return false;
            }

            material = blurMaterial;
            properties.SetVector(CenterId, new Vector4(state.Center.x, state.Center.y,
                camera.aspect, state.Direction));
            properties.SetVector(ParamsId, new Vector4(intensity,
                feature.clearRadius, feature.clearFalloff, feature.maxSpread));
            return true;
        }

        private static Vector2 Project(Camera camera, Vector3 focus, out float direction)
        {
            Transform eye = camera.transform;
            Vector3 local = eye.InverseTransformDirection(focus - eye.position);
            if (local.sqrMagnitude < 1e-6f) local = Vector3.forward;
            // Looking away from the direction of travel reverses the flow.
            direction = local.z >= 0f ? 1f : -1f;
            local.z = direction * Mathf.Max(Mathf.Abs(local.z), .05f);
            Vector3 viewport = camera.WorldToViewportPoint(eye.position + eye.TransformDirection(local));
            return new Vector2(Mathf.Clamp(viewport.x, -1.5f, 2.5f), Mathf.Clamp(viewport.y, -1.5f, 2.5f));
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            UniversalResourceData resources = frameData.Get<UniversalResourceData>();
            TextureHandle source = resources.activeColorTexture;
            if (!source.IsValid() || resources.isActiveTargetBackBuffer) return;

            TextureDesc desc = renderGraph.GetTextureDesc(source);
            if (desc.bindTextureMS) return; // The shader samples the resolved color texture.
            desc.name = "Grapple Motion Blur Color";
            desc.clearBuffer = false;
            desc.msaaSamples = MSAASamples.None;
            TextureHandle target = renderGraph.CreateTexture(desc);
            var blit = new RenderGraphUtils.BlitMaterialParameters(source, target, material, 0, properties,
                RenderGraphUtils.FullScreenGeometryType.ProceduralTriangle);
            renderGraph.AddBlitPass(blit, "Grapple Motion Blur");

            if (frameData.Get<UniversalCameraData>().resolveFinalTarget)
                resources.cameraColor = target;
            else
                // Overlay cameras start from the base camera's original color attachment.
                renderGraph.AddBlitPass(target, source, Vector2.one, Vector2.zero,
                    passName: "Grapple Motion Blur Copy");
        }
    }
}
