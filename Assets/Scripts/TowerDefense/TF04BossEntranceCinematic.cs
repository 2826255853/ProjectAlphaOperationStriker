using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Plays the one-time arrival reveal before handing the boss to normal combat.</summary>
[DisallowMultipleComponent]
public sealed class TF04BossEntranceCinematic : MonoBehaviour
{
    private const string LeftDroneEntranceId = "enemy-spawn-flying-front-left";
    private const string RightDroneEntranceId = "enemy-spawn-flying-front-right";
    private const int DronesPerColumn = 7;
    private const float DroneSpacing = 8.5f;

    [SerializeField] private Transform visualRoot;
    [SerializeField] private GameObject droneVisualPrefab;
    [SerializeField] private GameObject missilePrefab;
    [SerializeField] private GameObject explosionPrefab;
    [SerializeField] private GameObject smokePrefab;
    [SerializeField, Min(0f)] private float openingDelay = .8f;
    [SerializeField, Min(0f)] private float chargeDuration = 2.4f;
    [SerializeField, Min(.1f)] private float walkSpeedAfterReveal = 3.2f;

    private Camera sceneCamera;
    private GameObject revealLights;
    private GameObject activeMissile;
    private Camera[] gameplayCameras;
    private bool[] gameplayCameraStates;
    private AudioListener[] gameplayListeners;
    private bool[] gameplayListenerStates;
    private readonly List<Behaviour> pausedTrapBehaviours = new List<Behaviour>();
    private readonly List<bool> pausedTrapBehaviourStates = new List<bool>();
    private float savedWalkSpeed;
    private bool ownsCinematicLock;
    private readonly List<Behaviour> pausedControlBehaviours = new List<Behaviour>();
    private readonly List<bool> pausedControlBehaviourStates = new List<bool>();
    private readonly List<Canvas> hiddenCanvases = new List<Canvas>();
    private readonly List<bool> hiddenCanvasStates = new List<bool>();

    private void Update()
    {
        if (ownsCinematicLock) HideGameplayCanvases();
    }

    private IEnumerator Start()
    {
        if (!TryGetComponent(out EnemyInstance identity) || identity.Resolution != EnemyInstance.ResolutionState.Alive)
            yield break;

        MonsterPathFollower follower = GetComponent<MonsterPathFollower>();
        if (follower != null) { savedWalkSpeed = follower.MoveSpeed; follower.MoveSpeed = 0f; }
        if (visualRoot != null) visualRoot.gameObject.SetActive(false);
        AcquireCinematicControl();
        if (sceneCamera != null)
        {
            Vector3 openingFocus = transform.position + Vector3.up * 1.2f;
            CutTo(openingFocus + transform.forward * 16f - Vector3.up * .65f,
                openingFocus + Vector3.up * 3f, 54f);
        }
        yield return new WaitForSeconds(openingDelay);
        yield return RevealRoutine(follower);
    }

    private IEnumerator RevealRoutine(MonsterPathFollower follower)
    {
        FacilityNightLighting lighting = FindAnyObjectByType<FacilityNightLighting>();
        FacilityLightning storm = FindAnyObjectByType<FacilityLightning>();
        if (lighting != null) lighting.TriggerPowerOutage();
        Vector3 center = transform.position + Vector3.up * 1.2f;
        yield return MoveCamera(center + transform.forward * 13f - Vector3.up * .65f, center + Vector3.up * 3f, .9f);

        // Lightning and a succession of impacts establish the silhouette of the facility.
        for (int i = 0; i < 6; i++)
        {
            if (i % 2 == 0)
            {
                if (storm != null) storm.PlayCinematicStrike();
                else if (lighting != null) lighting.SetLightning(new Vector4(.42f + i * .04f, .24f, .8f, 1f));
                yield return new WaitForSeconds(.14f);
                if (lighting != null) lighting.SetLightning(Vector4.zero);
            }
            Vector3 side = transform.right * (i < 3 ? -1f : 1f);
            Vector3 impact = center + side * (18f + (i % 3) * 5f) + transform.forward * ((i % 3) * 8f);
            yield return MissileImpact(impact, center + side * 9f, side, false, i % 3 == 2);
        }

        for (int i = 0; i < 2; i++)
        {
            Vector3 side = transform.right * (i == 0 ? -1f : 1f);
            Vector3 impact = center + side * 15f + transform.forward * 17f;
            Vector3 launch = center + side * 21f + Vector3.up * 2f;
            yield return MissileImpact(impact, launch, side, true, true);
        }

        TF04MortarEffects mortar = GetComponent<TF04MortarEffects>();
        Vector3 lane = center + transform.forward * 9f;
        CutTo(lane + transform.forward * 7f - Vector3.up * .75f + transform.right * 3f,
            lane + Vector3.up * 2f, 55f);
        if (mortar != null) mortar.FireLeft(lane - transform.right * 2f);
        yield return new WaitForSeconds(.8f);
        if (mortar != null) mortar.FireRight(lane + transform.right * 2f);
        yield return new WaitForSeconds(1.4f);

        // Keep the curtain between the lens and the front of the chassis during the reveal.
        Vector3 screen = center + transform.forward * 7.2f;
        if (smokePrefab) Instantiate(smokePrefab, screen, transform.rotation);
        CutTo(center + transform.forward * 14f + transform.right * 2f - Vector3.up * .55f,
            center + Vector3.up * 2.1f, 47f);
        yield return new WaitForSeconds(.64f);
        if (visualRoot != null) visualRoot.gameObject.SetActive(true);
        LightChassis();
        SpawnHeadlightBeams();
        yield return MoveCamera(center + transform.forward * 12.5f + transform.right * 4f - Vector3.up * .65f,
            center + Vector3.up * 2.1f, 2.45f);
        yield return RevealDroneColumns(storm);

        if (follower != null) follower.MoveSpeed = savedWalkSpeed > .1f ? savedWalkSpeed : walkSpeedAfterReveal;
        yield return FocusOnBoss(1.8f);
        if (follower != null) follower.MoveSpeed = 0f;

        Transform station = FindChild(visualRoot, "RemoteStation_Yaw") ?? FindChild(visualRoot, "RemoteStation_Yaw_Pivot");
        if (station != null)
        {
            Vector3 detail = station.position + Vector3.up * .43f;
            CutTo(detail + transform.forward * .65f + transform.right * 4.25f - Vector3.up * .25f, detail, 36f);
            yield return ScanRoutine(station, station.localRotation);
        }
        yield return SlamFrontRightLeg();

        TF04LanceEffects lance = GetComponent<TF04LanceEffects>();
        Transform tip = FindChild(visualRoot, "Main Cannon Muzzle");
        Vector3 focus = tip != null ? tip.position : transform.position + Vector3.up * 4f;
        CutTo(focus + transform.forward * 1.7f - transform.right * 3.8f + Vector3.up * .24f,
            focus - transform.forward * 1.45f, 34f);
        if (lance != null) lance.BeginCharge();
        yield return MoveCamera(focus + transform.forward * 1.95f - transform.right * .36f + Vector3.up * 1f,
            focus - transform.forward * 1.3f, chargeDuration * .78f);
        yield return FocusOnBoss(chargeDuration * .22f);
        if (lance != null) lance.CancelCharge();

        if (follower != null) follower.MoveSpeed = savedWalkSpeed > .1f ? savedWalkSpeed : walkSpeedAfterReveal;
        TF04CannonEffects cannons = GetComponent<TF04CannonEffects>();
        if (cannons != null) cannons.PlayBurst();
        ReleaseCinematicControl();
    }

    private IEnumerator MissileImpact(Vector3 impact, Vector3 launch, Vector3 side, bool cruise, bool track)
    {
        Vector3 control = Vector3.Lerp(launch, impact, .5f) + Vector3.up * (cruise ? 1.5f : 7f);
        float duration = cruise ? 1.05f : .58f;
        Vector3 forward = (impact - launch).normalized;
        Vector3 across = Vector3.Cross(Vector3.up, forward).normalized;
        if (Vector3.Dot(across, -side) < 0f) across = -across;
        Vector3 low = impact + transform.forward * (track ? 5.4f : 6.7f) - side * 3.2f - Vector3.up * .77f;
        Vector3 target = impact + Vector3.up * 1.32f;
        if (!track) CutTo(low, target, 52f);

        activeMissile = missilePrefab ? Instantiate(missilePrefab, launch, Quaternion.LookRotation(control - launch)) : null;
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
        {
            float t = elapsed / duration;
            Vector3 a = Vector3.Lerp(launch, control, t);
            Vector3 b = Vector3.Lerp(control, impact, t);
            Vector3 position = Vector3.Lerp(a, b, t);
            if (activeMissile) activeMissile.transform.SetPositionAndRotation(position, Quaternion.LookRotation(b - a));
            if (track)
            {
                // A side dolly follows the silhouette, then lets the prop run ahead into the impact cut.
                float lag = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.62f, 1f, t));
                Vector3 offset = across * (cruise ? 2.15f : 2.1f) + forward * (.96f - 2.7f * lag);
                CutTo(position + offset - Vector3.up * .63f, position + forward * .17f, cruise ? 42f : 49f);
            }
            yield return null;
        }
        if (activeMissile)
        {
            foreach (ParticleSystem ps in activeMissile.GetComponentsInChildren<ParticleSystem>())
            {
                if (ps.main.simulationSpace != ParticleSystemSimulationSpace.World) continue;
                ps.transform.SetParent(null, true);
                ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                Destroy(ps.gameObject, ps.main.startLifetime.constantMax + .1f);
            }
            Destroy(activeMissile);
            activeMissile = null;
        }
        if (track) CutTo(low, target, 51f);
        if (explosionPrefab)
        {
            var blast = Instantiate(explosionPrefab, impact, Quaternion.identity);
            if (cruise) blast.transform.localScale *= .8f;
        }
        yield return MoveCamera(low + transform.forward * .76f, target + Vector3.up * .4f, cruise ? .65f : .4f);
    }

    private void CutTo(Vector3 position, Vector3 focus, float fieldOfView)
    {
        if (sceneCamera == null) return;
        sceneCamera.fieldOfView = fieldOfView;
        sceneCamera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(focus - position, Vector3.up));
    }

    private IEnumerator MoveCamera(Vector3 position, Vector3 focus, float duration)
    {
        if (sceneCamera == null) yield break;
        Transform view = sceneCamera.transform;
        Vector3 startPosition = view.position;
        Quaternion startRotation = view.rotation;
        Quaternion targetRotation = Quaternion.LookRotation(focus - position, Vector3.up);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float blend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            view.SetPositionAndRotation(Vector3.Lerp(startPosition, position, blend),
                Quaternion.Slerp(startRotation, targetRotation, blend));
            yield return null;
        }
        view.SetPositionAndRotation(position, targetRotation);
    }

    private void AcquireCinematicControl()
    {
        if (ownsCinematicLock) return;
        ownsCinematicLock = true;
        BossEntranceCinematicState.IsPlaying = true;
        HideGameplayCanvases();

        Camera sourceCamera = Camera.main;
        gameplayCameras = FindObjectsByType<Camera>(FindObjectsSortMode.None);
        gameplayCameraStates = new bool[gameplayCameras.Length];
        gameplayListeners = FindObjectsByType<AudioListener>(FindObjectsSortMode.None);
        gameplayListenerStates = new bool[gameplayListeners.Length];
        for (int i = 0; i < gameplayCameras.Length; i++)
        {
            gameplayCameraStates[i] = gameplayCameras[i].enabled;
            if (gameplayCameras[i].enabled) gameplayCameras[i].enabled = false;
        }
        for (int i = 0; i < gameplayListeners.Length; i++)
        {
            gameplayListenerStates[i] = gameplayListeners[i].enabled;
            if (gameplayListeners[i].enabled) gameplayListeners[i].enabled = false;
        }

        GameObject cameraObject = new GameObject("TF-04 Boss Entrance Cinematic Camera");
        sceneCamera = cameraObject.AddComponent<Camera>();
        if (sourceCamera != null)
        {
            sceneCamera.CopyFrom(sourceCamera);
            sceneCamera.enabled = true;
            sceneCamera.transform.SetPositionAndRotation(sourceCamera.transform.position, sourceCamera.transform.rotation);
        }
        else
        {
            sceneCamera.fieldOfView = 58f;
            sceneCamera.nearClipPlane = .1f;
            sceneCamera.farClipPlane = 500f;
        }
        sceneCamera.tag = "Untagged";
        sceneCamera.gameObject.AddComponent<AudioListener>();

        foreach (TrapInstance trap in TrapInstance.ActiveTraps)
        {
            if (trap == null) continue;
            foreach (Behaviour behaviour in trap.GetComponentsInChildren<Behaviour>(true))
            {
                if (behaviour == null || behaviour is TrapInstance || !behaviour.enabled) continue;
                pausedTrapBehaviours.Add(behaviour);
                pausedTrapBehaviourStates.Add(behaviour.enabled);
                behaviour.enabled = false;
            }
        }
        foreach (MonoBehaviour behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
        {
            if (behaviour == null || !(behaviour.GetType().Name is "QuadcopterFlightController" or "FirstPersonController"
                    or "FPSPackagePlayerMotion" or "PlayerInput" or "FPSHitscanShooter"
                    or "PlayerWeaponCategorySwitcher" or "PlayerGrappleController" or "PlayerObserverMode"
                    or "PlayerSprintAimBridge" or "LadderClimbing")) continue;
            pausedControlBehaviours.Add(behaviour);
            pausedControlBehaviourStates.Add(behaviour.enabled);
            behaviour.enabled = false;
        }
    }

    private void ReleaseCinematicControl()
    {
        if (!ownsCinematicLock) return;
        ownsCinematicLock = false;
        if (activeMissile) Destroy(activeMissile);
        if (revealLights) Destroy(revealLights);
        if (sceneCamera != null) Destroy(sceneCamera.gameObject);
        sceneCamera = null;
        for (int i = 0; gameplayCameras != null && i < gameplayCameras.Length; i++)
            if (gameplayCameras[i] != null) gameplayCameras[i].enabled = gameplayCameraStates[i];
        for (int i = 0; gameplayListeners != null && i < gameplayListeners.Length; i++)
            if (gameplayListeners[i] != null) gameplayListeners[i].enabled = gameplayListenerStates[i];
        for (int i = 0; i < pausedTrapBehaviours.Count; i++)
            if (pausedTrapBehaviours[i] != null) pausedTrapBehaviours[i].enabled = pausedTrapBehaviourStates[i];
        for (int i = 0; i < pausedControlBehaviours.Count; i++)
            if (pausedControlBehaviours[i] != null) pausedControlBehaviours[i].enabled = pausedControlBehaviourStates[i];
        for (int i = 0; i < hiddenCanvases.Count; i++)
            if (hiddenCanvases[i] != null) hiddenCanvases[i].enabled = hiddenCanvasStates[i];
        pausedTrapBehaviours.Clear();
        pausedTrapBehaviourStates.Clear();
        pausedControlBehaviours.Clear();
        pausedControlBehaviourStates.Clear();
        hiddenCanvases.Clear();
        hiddenCanvasStates.Clear();
        BossEntranceCinematicState.IsPlaying = false;
    }

    private void HideGameplayCanvases()
    {
        Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (Canvas canvas in canvases)
        {
            if (canvas == null || hiddenCanvases.Contains(canvas)) continue;
            hiddenCanvases.Add(canvas);
            hiddenCanvasStates.Add(canvas.enabled);
            canvas.enabled = false;
        }
    }

    private IEnumerator FocusOnBoss(float duration)
    {
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            Vector3 position = transform.position + transform.forward * (14.5f - t * 1.5f)
                + transform.right * (7f - 2f * t) + Vector3.up * .63f;
            CutTo(position, transform.position + Vector3.up * 3.05f, 48f);
            yield return null;
        }
    }

    private void LightChassis()
    {
        // Local fill keeps panel edges readable while the factory mains are off.
        revealLights = new GameObject("TF-04 Reveal Lights");
        revealLights.transform.SetParent(transform, false);
        AddFill("Storm key", new Vector3(4.5f, 7.8f, 9f), new Color(.62f, .78f, 1f), 165f);
        AddFill("Door spill", new Vector3(-6f, 3.7f, 3.5f), new Color(1f, .43f, .17f), 70f);
        AddFill("Deck rim", new Vector3(3f, 7f, -5.5f), new Color(.48f, .73f, 1f), 80f);
    }

    private void AddFill(string label, Vector3 offset, Color color, float intensity)
    {
        var light = new GameObject(label).AddComponent<Light>();
        light.transform.SetParent(revealLights.transform, false);
        light.transform.localPosition = offset;
        light.type = LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.range = 16f;
    }

    private void SpawnHeadlightBeams()
    {
        if (visualRoot == null) return;
        foreach (string name in new[] { "Headlight_L", "Headlight_R", "Headlamp_L", "Headlamp_R" })
        {
            Transform lamp = FindChild(visualRoot, name);
            if (lamp == null) continue;
            var beam = new GameObject("TF-04 Headlight Beam");
            beam.transform.SetPositionAndRotation(lamp.position, lamp.rotation);
            var light = beam.AddComponent<Light>();
            light.type = LightType.Spot; light.range = 42f; light.spotAngle = 26f;
            light.intensity = 8f; light.color = new Color(.72f, .84f, 1f);
            Destroy(beam, 14f);
        }
    }

    private IEnumerator RevealDroneColumns(FacilityLightning storm)
    {
        EnemySpawnPoint left = null;
        EnemySpawnPoint right = null;
        // The boss test scene retains the side entrances with their GameObjects inactive.
        EnemySpawnPoint[] entrances = FindObjectsByType<EnemySpawnPoint>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (EnemySpawnPoint entrance in entrances)
        {
            if (entrance.gameObject.scene != gameObject.scene || !entrance.IsFlyingEntrance) continue;
            if (!entrance.TryGetComponent(out MapForgeObjectProperties mapObject)) continue;
            if (mapObject.objectId == LeftDroneEntranceId) left = entrance;
            if (mapObject.objectId == RightDroneEntranceId) right = entrance;
        }

        if (droneVisualPrefab == null || left == null || right == null)
        {
            yield return FocusOnBoss(1.1f);
            yield return new WaitForSeconds(1.4f);
            yield break;
        }

        Vector3 leftCenter = SpawnDroneColumn(left, 0);
        Vector3 rightCenter = SpawnDroneColumn(right, DronesPerColumn);
        Vector3 focus = (leftCenter + rightCenter) * .5f;
        Vector3 cameraPosition = focus + transform.forward * 47f - Vector3.up * 14f;
        CutTo(cameraPosition, focus, 66f);
        yield return new WaitForSeconds(.25f);
        if (storm != null) storm.PlayCinematicStrike();
        yield return new WaitForSeconds(1.15f);
    }

    private Vector3 SpawnDroneColumn(EnemySpawnPoint entrance, int firstIndex)
    {
        Vector3 origin = entrance.transform.position;
        origin.y = Mathf.Max(origin.y, entrance.EntranceAltitude);
        Vector3 step = entrance.transform.forward * DroneSpacing;
        for (int i = 0; i < DronesPerColumn; i++)
        {
            var drone = Instantiate(droneVisualPrefab, origin + step * i, entrance.transform.rotation);
            drone.name = "Hurricane Drone Cinematic Formation";
            foreach (Collider collider in drone.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            foreach (MonoBehaviour behaviour in drone.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled = false;
            StartCoroutine(DroneHover(drone.transform, firstIndex + i));
            Destroy(drone, 18f);
        }
        return origin + step * ((DronesPerColumn - 1) * .5f);
    }

    private IEnumerator DroneHover(Transform drone, int index)
    {
        Vector3 anchor = drone.position;
        float elapsed = 0f;
        while (drone != null && elapsed < 17f)
        {
            elapsed += Time.deltaTime;
            float phase = index * .71f;
            drone.position = anchor + Vector3.up * (Mathf.Sin(elapsed * 1.35f + phase) * .24f)
                + transform.right * (Mathf.Sin(elapsed * .45f + phase) * .12f);
            drone.Rotate(Vector3.up, 5f * Time.deltaTime, Space.Self);
            yield return null;
        }
    }

    private IEnumerator ScanRoutine(Transform station, Quaternion rest)
    {
        float yaw = 0f;
        for (int i = 0; i < 4; i++)
        {
            float targetYaw = i % 2 == 0 ? -38f : 38f;
            float elapsed = 0f;
            while (elapsed < .36f)
            {
                elapsed += Time.deltaTime;
                yaw = Mathf.Lerp(yaw, targetYaw, Time.deltaTime * 8f);
                // Express world up in the pivot parent's space, preserving the model's imported rest rotation.
                Vector3 yawAxis = station.parent.InverseTransformDirection(Vector3.up);
                station.localRotation = Quaternion.AngleAxis(yaw, yawAxis) * rest;
                yield return null;
            }
        }
        station.localRotation = rest;
    }

    private IEnumerator SlamFrontRightLeg()
    {
        if (!TryGetComponent(out TF04FoundryBossMovement walk) || !walk.isActiveAndEnabled) yield break;
        Pose support = walk.FrontRightSupport();
        Vector3 sole = support.position;
        Vector3 outside = Vector3.Dot(sole - transform.position, transform.right) > 0f ? transform.right : -transform.right;
        CutTo(sole + outside * 3.3f + transform.forward * 2.5f + Vector3.up * .26f, sole + Vector3.up * .74f, 46f);
        for (float elapsed = 0f; elapsed < .56f; elapsed += Time.deltaTime)
        {
            float lift = elapsed < .4f ? Mathf.SmoothStep(0f, 1f, elapsed / .4f)
                : 1f - Mathf.Pow((elapsed - .4f) / .16f, 2f);
            walk.PoseFrontRightFoot(support, lift * .95f);
            yield return null;
        }
        walk.PoseFrontRightFoot(support, 0f);
        SpawnCracks(sole);
        yield return new WaitForSeconds(.45f);
    }

    private static void SpawnCracks(Vector3 origin)
    {
        Material crack = new Material(Shader.Find("Sprites/Default")) { color = new Color(.95f, .32f, .12f, .95f) };
        for (int i = 0; i < 8; i++)
        {
            float angle = i * Mathf.PI / 4f + .16f;
            var fissure = new GameObject("TF-04 Ground Fissure");
            var line = fissure.AddComponent<LineRenderer>();
            line.useWorldSpace = true; line.positionCount = 4; line.startWidth = .056f; line.endWidth = .003f;
            line.sharedMaterial = crack;
            Vector3 direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            float length = 2.3f + (i % 3) * .7f;
            for (int p = 0; p < 4; p++)
            {
                Vector3 point = origin + direction * (length * p / 3f);
                point += Vector3.Cross(direction, Vector3.up) * ((p % 2 == 0 ? 1f : -1f) * .22f);
                point.y = origin.y + .05f;
                line.SetPosition(p, point);
            }
            Destroy(fissure, 5f);
        }
        Destroy(crack, 5f);
    }

    private static Transform FindChild(Transform root, string childName)
    {
        if (root == null) return null;
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            if (child.name == childName) return child;
        return null;
    }

    private void OnDestroy()
    {
        RestoreBossMovement();
        ReleaseCinematicControl();
    }

    private void OnDisable()
    {
        RestoreBossMovement();
        ReleaseCinematicControl();
    }

    private void RestoreBossMovement()
    {
        MonsterPathFollower follower = GetComponent<MonsterPathFollower>();
        if (follower != null && savedWalkSpeed > .1f) follower.MoveSpeed = savedWalkSpeed;
    }
}
