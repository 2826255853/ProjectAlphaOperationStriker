using System;
using UnityEngine;

/// <summary>按实际行程驱动四足。支撑期脚掌相对地面静止，摆动期抬脚并折叠膝关节。</summary>
public sealed class BombHoundGait : MonoBehaviour, IEnemyPoolResettable
{
    [Serializable]
    private sealed class Leg
    {
        public Transform upper, lower, paw;
        public float phase;
        private Vector3 hip, knee, ankle;
        private Quaternion upperRest, lowerRest;
        private float thighLength, shinLength;

        public void Bind()
        {
            hip = upper.localPosition;
            knee = lower.localPosition;
            ankle = paw.localPosition;
            upperRest = upper.localRotation;
            lowerRest = lower.localRotation;
            thighLength = (knee - hip).magnitude;
            shinLength = (ankle - knee).magnitude;
        }

        public void RestoreRestPose()
        {
            upper.SetLocalPositionAndRotation(hip, upperRest);
            lower.SetLocalPositionAndRotation(knee, lowerRest);
            paw.localPosition = ankle;
        }

        public void Pose(float cycle, float lift, float weight)
        {
            const float stance = .26f;
            float t = Mathf.Repeat(cycle + phase, 1f);
            float swing = Mathf.Clamp01((t - stance) / (1f - stance));
            float forward = t < stance ? .5f - t / stance : Mathf.SmoothStep(-.5f, .5f, swing);
            Vector3 a = hip + Vector3.up * lift;
            Vector3 c = ankle + weight * (Vector3.forward * (forward * stance * Stride)
                + Vector3.up * (.205f * Mathf.Sin(Mathf.PI * swing)));

            // 在矢状面上求两个定长连杆的交点，前肘向后折，后膝向前折。
            Vector3 axis = (c - a).normalized;
            float span = Mathf.Min((c - a).magnitude, thighLength + shinLength);
            float along = (thighLength * thighLength - shinLength * shinLength + span * span) / (2f * span);
            float bend = Mathf.Sqrt(Mathf.Max(0f, thighLength * thighLength - along * along));
            Vector3 b = a + axis * along + Vector3.Cross(Vector3.right, axis) * (Mathf.Sign(hip.z) * bend);
            upper.localPosition = a;
            lower.localPosition = b;
            paw.localPosition = a + axis * span;
            upper.localRotation = Quaternion.FromToRotation(knee - hip, b - a) * upperRest;
            lower.localRotation = Quaternion.FromToRotation(ankle - knee, paw.localPosition - b) * lowerRest;
        }
    }

    private const float Stride = 2.4f;
    [SerializeField] private Transform chassis, payload;
    [SerializeField] private Leg[] legs;
    private Vector3 chassisRest, payloadRest;
    private Vector3 lastPosition;
    private float cycle, weight;
    private bool restPoseBound;

    private void Awake()
    {
        BindRestPose();
        lastPosition = transform.position;
    }

    private void BindRestPose()
    {
        if (restPoseBound) return;
        chassisRest = chassis.localPosition;
        payloadRest = payload.localPosition;
        foreach (var leg in legs) leg.Bind();
        restPoseBound = true;
    }

    public void ResetForPool()
    {
        BindRestPose();
        chassis.localPosition = chassisRest;
        payload.localPosition = payloadRest;
        foreach (var leg in legs) leg.RestoreRestPose();
        cycle = 0f;
        weight = 0f;
        lastPosition = transform.position;
    }

    private void LateUpdate()
    {
        float distance = Vector3.Distance(lastPosition, transform.position);
        lastPosition = transform.position;
        if (distance == 0f && weight == 0f) return;
        cycle = Mathf.Repeat(cycle + distance / Stride, 1f);
        weight = Mathf.MoveTowards(weight, distance > 0f ? 1f : 0f, Time.deltaTime * 10f);
        float lift = weight * (.033f * Mathf.Sin(cycle * 4f * Mathf.PI) - .025f);
        chassis.localPosition = chassisRest + Vector3.up * lift;
        payload.localPosition = payloadRest + Vector3.up * lift;
        foreach (var leg in legs) leg.Pose(cycle, lift, weight);
    }
}
