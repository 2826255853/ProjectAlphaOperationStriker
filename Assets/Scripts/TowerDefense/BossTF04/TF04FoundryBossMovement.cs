using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Animates the walker's planted feet and deck-mounted mortars.</summary>
[DisallowMultipleComponent, RequireComponent(typeof(MonsterPathFollower))]
public sealed class TF04FoundryBossMovement : MonoBehaviour
{
    private static readonly string[] LegNames = { "Fore_L", "Fore_R", "Hind_L", "Hind_R" };
    private static readonly float[] PhaseOffsets = { .25f, .75f, 0f, .5f };
    private const float SwingFraction = .34f;
    private const float BodySampleOffset = 4.5f;
    private const float GroundSearchHeight = 1.4f;
    private const float SoleHalfLength = .9f;
    private const float MortarCycleSeconds = 4f;

    [SerializeField] private Transform modelRoot;
    // TODO(确认): 首版行走速度按整条货运路线的交战时间暂定。
    [SerializeField, Min(.1f)] private float walkSpeed = 3.2f;
    [SerializeField, Min(.1f)] private float cycleDistance = 2.4f;
    [SerializeField, Min(0f)] private float footLift = .38f;
    // TODO(确认): 战斗时两侧同步缓慢俯仰，默认每四秒往返一次。
    [SerializeField, Range(0f, 5f)] private float mortarPitchAmplitude = 5f;

    internal float WalkSpeed => walkSpeed;

    private readonly Leg[] legs = new Leg[LegNames.Length];
    private readonly RaycastHit[] groundHits = new RaycastHit[24];
    private MonsterPathFollower pathFollower;
    private EnemyInstance enemy;
    private Transform leftMortar;
    private Transform rightMortar;
    private Quaternion leftRest;
    private Quaternion rightRest;
    private Vector3 previousPosition;
    private float previousYaw;
    private float gaitPhase;
    private float settledBodyDrop;

    internal event Action<int, Pose> FootTouchedDown;

    private void Awake()
    {
        pathFollower = GetComponent<MonsterPathFollower>();
        if (modelRoot == null)
        {
            Debug.LogError("TF04 walking model is missing.", this);
            enabled = false;
            return;
        }

        var pivots = new Dictionary<string, Transform>();
        foreach (Transform part in modelRoot.GetComponentsInChildren<Transform>(true))
            pivots.TryAdd(part.name, part);
        enemy = GetComponent<EnemyInstance>();
        if (pivots.TryGetValue("BossMortar_RecessedTube_L", out leftMortar)
            && pivots.TryGetValue("BossMortar_RecessedTube_R", out rightMortar))
        {
            leftRest = leftMortar.localRotation;
            rightRest = rightMortar.localRotation;
        }

        for (int i = 0; i < legs.Length; i++)
        {
            string prefix = LegNames[i];
            if (!pivots.TryGetValue(prefix + "_Hip", out Transform hip)
                || !pivots.TryGetValue(prefix + "_Knee", out Transform knee)
                || !pivots.TryGetValue(prefix + "_Ankle", out Transform ankle))
            {
                Debug.LogError("TF04 leg pivots are missing: " + prefix, this);
                enabled = false;
                return;
            }

            var leg = new Leg(modelRoot, hip, knee, ankle);
            leg.Foot = MatchSoleToGround(transform.TransformPoint(leg.RestSole), transform.rotation);
            legs[i] = leg;
        }
        previousPosition = transform.position;
        previousYaw = transform.eulerAngles.y;
    }

    private void LateUpdate()
    {
        float pitch = 0f;
        if (enemy != null && enemy.Resolution == EnemyInstance.ResolutionState.Alive)
        {
            float phase = (Time.time - enemy.SpawnTime) * (2f * Mathf.PI / MortarCycleSeconds);
            pitch = mortarPitchAmplitude * Mathf.Sin(phase);
        }
        SetMortarPitch(pitch);

        if (!pathFollower.IsInitialized || pathFollower.HasArrived) return;

        Vector3 position = transform.position;
        float yaw = transform.eulerAngles.y;
        Vector3 travel = Vector3.ProjectOnPlane(position - previousPosition, Vector3.up);
        float turn = Mathf.DeltaAngle(previousYaw, yaw);
        previousPosition = position;
        previousYaw = yaw;
        float distance = Mathf.Max(travel.magnitude, Mathf.Abs(turn) * Mathf.Deg2Rad * BodySampleOffset);
        if (distance < .0001f) return;

        settledBodyDrop = Mathf.MoveTowards(settledBodyDrop, 0f, .25f * Time.deltaTime);
        gaitPhase = Mathf.Repeat(gaitPhase + distance / cycleDistance, 1f);
        AlignBodyToGround();
        // Aim past the next touchdown so the foot can stay planted while the body moves over it.
        float lead = cycleDistance * .67f / distance;
        Vector3 predictedPosition = position + travel * lead;
        Quaternion predictedRotation = Quaternion.AngleAxis(turn * lead, Vector3.up) * transform.rotation;
        for (int i = 0; i < legs.Length; i++)
        {
            Leg leg = legs[i];
            float phase = Mathf.Repeat(gaitPhase + PhaseOffsets[i], 1f);
            bool swinging = phase < SwingFraction;
            if (swinging && !leg.Swinging)
            {
                leg.Takeoff = leg.Foot;
                leg.Touchdown = MatchSoleToGround(predictedPosition + predictedRotation * leg.RestSole, predictedRotation);
            }
            bool touchedDown = !swinging && leg.Swinging;
            if (swinging)
            {
                float progress = phase / SwingFraction;
                float blend = Mathf.SmoothStep(0f, 1f, progress);
                Vector3 foot = Vector3.Lerp(leg.Takeoff.position, leg.Touchdown.position, blend);
                Quaternion footRotation = Quaternion.Slerp(leg.Takeoff.rotation, leg.Touchdown.rotation, blend);
                Pose support = MatchSoleToGround(foot, footRotation);
                foot.y = Mathf.Max(foot.y, support.position.y) + Mathf.Sin(Mathf.PI * progress) * footLift;
                leg.Foot = new Pose(foot, footRotation);
            }
            else if (leg.Swinging)
            {
                leg.Foot = leg.Touchdown;
            }
            leg.Swinging = swinging;
            leg.PlaceFoot();
            if (touchedDown) FootTouchedDown?.Invoke(i, leg.Foot);
        }
    }

    private void OnDisable() => SetMortarPitch(0f);

    // The walk cycle can pause mid-stride. Use its leg solver for the entrance close-up.
    internal Pose FrontRightSupport()
    {
        Leg leg = legs[1];
        return MatchSoleToGround(leg.Foot.position, transform.rotation);
    }

    internal void PoseFrontRightFoot(Pose support, float lift)
    {
        Leg leg = legs[1];
        leg.Foot = new Pose(support.position + Vector3.up * lift, support.rotation);
        leg.Swinging = false;
        leg.PlaceFoot();
    }

    internal void SettleFeet()
    {
        foreach (Leg leg in legs)
        {
            if (leg == null) continue;
            if (leg.Swinging) leg.Foot = MatchSoleToGround(leg.Foot.position, transform.rotation);
            leg.Swinging = false;
            leg.PlaceFoot();
        }
    }

    internal void LowerBody(float distance)
    {
        if (modelRoot == null || distance <= 0f) return;
        modelRoot.position -= Vector3.up * distance;
        settledBodyDrop += distance;
        foreach (Leg leg in legs)
            if (leg != null) leg.PlaceFoot();
    }

    private void SetMortarPitch(float degrees)
    {
        if (leftMortar == null || rightMortar == null) return;
        Quaternion offset = Quaternion.AngleAxis(degrees, Vector3.right);
        leftMortar.localRotation = leftRest * offset;
        rightMortar.localRotation = rightRest * offset;
    }

    private void AlignBodyToGround()
    {
        Vector3 position = transform.position;
        Vector3 offset = transform.forward * BodySampleOffset;
        Vector3 front = ReadGround(position + offset);
        Vector3 rear = ReadGround(position - offset);
        Vector3 forward = (front - rear).normalized;
        Vector3 up = Vector3.Cross(forward, transform.right);
        modelRoot.SetPositionAndRotation((front + rear) * .5f - Vector3.up * settledBodyDrop,
            Quaternion.LookRotation(forward, up));
    }

    private Pose MatchSoleToGround(Vector3 foot, Quaternion heading)
    {
        Vector3 toeOffset = Vector3.ProjectOnPlane(heading * Vector3.forward, Vector3.up).normalized * SoleHalfLength;
        Vector3 toe = ReadGround(foot + toeOffset);
        Vector3 heel = ReadGround(foot - toeOffset);
        Vector3 center = ReadGround(foot);
        center.y = Mathf.Max(center.y, (toe.y + heel.y) * .5f);
        return new Pose(center, Quaternion.LookRotation(toe - heel));
    }

    private Vector3 ReadGround(Vector3 point)
    {
        int count = Physics.RaycastNonAlloc(point + Vector3.up * GroundSearchHeight, Vector3.down, groundHits,
            2f * GroundSearchHeight, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float highest = float.NegativeInfinity;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = groundHits[i];
            if (hit.normal.y < .75f || hit.collider.transform.IsChildOf(transform)) continue;
            if (hit.point.y <= highest) continue;
            highest = hit.point.y;
            point.y = hit.point.y;
        }
        return point;
    }

    private sealed class Leg
    {
        private readonly Transform hip;
        private readonly Transform knee;
        private readonly Transform ankle;
        private readonly Quaternion hipRest;
        private readonly Quaternion kneeRest;
        private readonly Quaternion ankleRest;
        private readonly float upperLength;
        private readonly float lowerLength;
        private readonly float soleHeight;

        public Vector3 RestSole { get; }
        public Pose Foot;
        public Pose Takeoff;
        public Pose Touchdown;
        public bool Swinging;

        public Leg(Transform model, Transform hip, Transform knee, Transform ankle)
        {
            this.hip = hip;
            this.knee = knee;
            this.ankle = ankle;
            hipRest = hip.localRotation;
            kneeRest = knee.localRotation;
            ankleRest = Quaternion.Inverse(model.rotation) * ankle.rotation;
            upperLength = Vector3.Distance(hip.position, knee.position);
            lowerLength = Vector3.Distance(knee.position, ankle.position);

            Vector3 sole = model.InverseTransformPoint(ankle.position);
            soleHeight = sole.y;
            sole.y = 0f;
            RestSole = sole;
        }

        public void PlaceFoot()
        {
            hip.localRotation = hipRest;
            knee.localRotation = kneeRest;

            Vector3 hipPosition = hip.position;
            Vector3 upper = knee.position - hipPosition;
            Vector3 towardFoot = Foot.position + Foot.rotation * Vector3.up * soleHeight - hipPosition;
            float extension = Mathf.Clamp(towardFoot.magnitude, Mathf.Abs(upperLength - lowerLength) + .001f,
                upperLength + lowerLength - .001f);
            Vector3 axis = towardFoot.normalized;
            Vector3 restBend = Vector3.ProjectOnPlane(upper, ankle.position - hipPosition);
            Vector3 bendDirection = Vector3.ProjectOnPlane(restBend, axis).normalized;
            float along = (upperLength * upperLength - lowerLength * lowerLength + extension * extension) / (2f * extension);
            float bend = Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));
            Vector3 upperTarget = axis * along + bendDirection * bend;
            hip.rotation = Quaternion.FromToRotation(upper, upperTarget) * hip.rotation;
            Vector3 lowerTarget = hipPosition + axis * extension - knee.position;
            knee.rotation = Quaternion.FromToRotation(ankle.position - knee.position, lowerTarget) * knee.rotation;
            ankle.rotation = Foot.rotation * ankleRest;
        }
    }
}
