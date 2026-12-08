using UnityEngine;

/// <summary>Local +Z is the jet axis. All layers share the moving outlet as their origin.</summary>
[DisallowMultipleComponent]
public sealed class FlamethrowerFlameJet : MonoBehaviour
{
    public const float AuthoredReach = 8f;
    [SerializeField] private ParticleSystem ignition, stream, exhaust;
    public ParticleSystem Ignition => ignition;
    public ParticleSystem Stream => stream;
    public ParticleSystem Exhaust => exhaust;

    private ParticleSystem[] movingLayers;
    private ParticleSystem.MinMaxCurve[] authoredSpeeds;

    public void FitToReach(float metres)
    {
        if (movingLayers == null)
        {
            movingLayers = stream.GetComponentsInChildren<ParticleSystem>(true);
            authoredSpeeds = new ParticleSystem.MinMaxCurve[movingLayers.Length];
            for (int i = 0; i < movingLayers.Length; i++)
                authoredSpeeds[i] = movingLayers[i].main.startSpeed;
        }
        float scale = Mathf.Max(.1f, metres) / AuthoredReach;
        for (int i = 0; i < movingLayers.Length; i++)
        {
            var main = movingLayers[i].main;
            var speed = authoredSpeeds[i];
            if (speed.mode == ParticleSystemCurveMode.Constant) speed.constant *= scale;
            else if (speed.mode == ParticleSystemCurveMode.TwoConstants)
            {
                speed.constantMin *= scale;
                speed.constantMax *= scale;
            }
            else speed.curveMultiplier *= scale;
            main.startSpeed = speed;
        }
    }

    private void OnEnable()
    {
        if (stream && !GetComponentInParent<FlamethrowerFeedback>()) stream.Play(true);
    }

    private void OnDisable()
    {
        if (stream) stream.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (ignition) ignition.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (exhaust) exhaust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }
}
