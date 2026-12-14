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
    [SerializeField, Min(0f)] private float openingDelay = .8f;
    [SerializeField, Min(0f)] private float chargeDuration = 2.4f;
    [SerializeField, Min(.1f)] private float walkSpeedAfterReveal = 3.2f;

    private Camera sceneCamera;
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
            Vector3 openingPosition = openingFocus + transform.forward * 26f + Vector3.up * 15f;
            sceneCamera.transform.SetPositionAndRotation(openingPosition,
                Quaternion.LookRotation(openingFocus - openingPosition, Vector3.up));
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
        yield return MoveCamera(center + transform.forward * 26f + Vector3.up * 15f, center, .9f);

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
            yield return MoveCamera(impact - transform.forward * 12f + Vector3.up * 8f, impact, .32f);
            yield return MissileImpact(impact, center + side * 9f, false, i == 2);
        }

        // Two lower, flatter passes read as cruise missiles. The camera follows the second one.
        for (int i = 0; i < 2; i++)
        {
            Vector3 side = transform.right * (i == 0 ? -1f : 1f);
            Vector3 impact = center + side * 15f + transform.forward * 17f;
            Vector3 launch = center + side * 21f + Vector3.up * 2f;
            yield return MoveCamera(launch - transform.forward * 8f + Vector3.up * 2.5f, launch + transform.forward * 10f, .45f);
            yield return MissileImpact(impact, launch, true);
        }

        TF04MortarEffects mortar = GetComponent<TF04MortarEffects>();
        Vector3 lane = center + transform.forward * 9f;
        yield return MoveCamera(transform.position - transform.forward * 13f + transform.right * 16f + Vector3.up * 8f, lane, .65f);
        if (mortar != null) mortar.FireLeft(lane - transform.right * 2f);
        yield return new WaitForSeconds(.8f);
        if (mortar != null) mortar.FireRight(lane + transform.right * 2f);
        yield return new WaitForSeconds(1.4f);

        // Smoke hides the reveal cut, then headlights and a drone formation frame the boss.
        SpawnSmoke(center);
        yield return MoveCamera(center - transform.forward * 19f + transform.right * 7f + Vector3.up * 6f, center + Vector3.up * 3f, .5f);
        yield return new WaitForSeconds(1.1f);
        if (visualRoot != null) visualRoot.gameObject.SetActive(true);
        SpawnHeadlightBeams(center);
        yield return RevealDroneColumns(storm);
        if (follower != null)
        {
            follower.MoveSpeed = savedWalkSpeed > .1f ? savedWalkSpeed : walkSpeedAfterReveal;
            yield return new WaitForSeconds(1.8f);
            follower.MoveSpeed = 0f;
        }
        yield return MoveCamera(transform.position - transform.forward * 17f + transform.right * 9f + Vector3.up * 6f,
            transform.position + Vector3.up * 3f, .55f);
        ScanRemoteWeaponStation();
        yield return new WaitForSeconds(.65f);
        yield return SlamFrontRightLeg();

        TF04LanceEffects lance = GetComponent<TF04LanceEffects>();
        if (lance != null) lance.BeginCharge();
        yield return new WaitForSeconds(chargeDuration);
        if (lance != null) lance.CancelCharge();

        if (follower != null) follower.MoveSpeed = savedWalkSpeed > .1f ? savedWalkSpeed : walkSpeedAfterReveal;
        TF04CannonEffects cannons = GetComponent<TF04CannonEffects>();
        if (cannons != null) cannons.PlayBurst();
        ReleaseCinematicControl();
    }

    private IEnumerator MissileImpact(Vector3 impact, Vector3 launch, bool cruise = false, bool focusCamera = false)
    {
        GameObject missile = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        missile.name = cruise ? "Boss Entrance Cruise Missile" : "Boss Entrance Ballistic Missile";
        missile.transform.position = launch;
        missile.transform.localScale = cruise ? new Vector3(.16f, .9f, .16f) : new Vector3(.24f, .65f, .24f);
        Collider body = missile.GetComponent<Collider>();
        if (body != null) Destroy(body);
        Renderer renderer = missile.GetComponent<Renderer>();
        renderer.material = new Material(Shader.Find("Standard")) { color = new Color(.12f, .16f, .19f) };
        TrailRenderer trail = missile.AddComponent<TrailRenderer>();
        trail.time = .7f;
        trail.startWidth = cruise ? .17f : .28f;
        trail.endWidth = .015f;
        trail.material = new Material(Shader.Find("Sprites/Default"));
        trail.startColor = new Color(1f, .55f, .18f, .9f);
        trail.endColor = new Color(.2f, .2f, .2f, 0f);
        float duration = cruise ? .85f : .58f;
        Vector3 start = launch;
        Vector3 control = Vector3.Lerp(start, impact, .5f) + Vector3.up * (cruise ? 1.5f : 7f);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            missile.transform.position = (1f - t) * (1f - t) * start + 2f * (1f - t) * t * control + t * t * impact;
            missile.transform.rotation = Quaternion.LookRotation((impact - missile.transform.position).normalized, Vector3.up) * Quaternion.Euler(90f, 0f, 0f);
            if ((cruise || focusCamera) && sceneCamera != null)
                AimCamera(missile.transform.position + Vector3.up * 2f, impact - missile.transform.position);
            yield return null;
        }
        Destroy(missile);
        SpawnExplosion(impact, cruise ? 3.2f : 4.8f);
        if (cruise) yield return new WaitForSeconds(.45f);
    }

    private void AimCamera(Vector3 focus, Vector3 direction)
    {
        Vector3 desired = focus - direction.normalized * 7f + Vector3.up * 2f;
        sceneCamera.transform.position = Vector3.Lerp(sceneCamera.transform.position, desired, Time.deltaTime * 3f);
        sceneCamera.transform.rotation = Quaternion.Slerp(sceneCamera.transform.rotation,
            Quaternion.LookRotation(direction.normalized, Vector3.up), Time.deltaTime * 4f);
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
        if (sceneCamera == null) yield break;
        Transform view = sceneCamera.transform;
        Vector3 startPosition = view.position;
        Quaternion startRotation = view.rotation;
        Vector3 focus = transform.position + Vector3.up * 2.7f;
        Vector3 endPosition = transform.position - transform.forward * 16f + transform.right * 8f + Vector3.up * 7f;
        Quaternion endRotation = Quaternion.LookRotation(focus - endPosition, Vector3.up);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float blend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            view.SetPositionAndRotation(Vector3.Lerp(startPosition, endPosition, blend),
                Quaternion.Slerp(startRotation, endRotation, blend));
            yield return null;
        }
    }

    private static void SpawnExplosion(Vector3 position, float radius)
    {
        GameObject flash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        flash.name = "Boss Entrance Impact Flash";
        flash.transform.position = position;
        flash.transform.localScale = Vector3.one * .3f;
        if (flash.TryGetComponent(out Collider collider)) Destroy(collider);
        Renderer renderer = flash.GetComponent<Renderer>();
        renderer.material = new Material(Shader.Find("Standard")) { color = new Color(1f, .3f, .045f) };
        renderer.material.EnableKeyword("_EMISSION");
        renderer.material.SetColor("_EmissionColor", new Color(3f, .55f, .08f));
        Light light = flash.AddComponent<Light>();
        light.color = new Color(1f, .28f, .055f);
        light.intensity = 7f;
        light.range = radius * 3f;
        var fire = flash.AddComponent<ParticleSystem>();
        var main = fire.main;
        main.duration = 3.2f; main.loop = false; main.startLifetime = new ParticleSystem.MinMaxCurve(.45f, 1.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(.8f, 4.5f); main.startSize = new ParticleSystem.MinMaxCurve(.25f, 1.3f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, .72f, .2f), new Color(.78f, .12f, .025f));
        var emission = fire.emission; emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 40), new ParticleSystem.Burst(.45f, 18) });
        var shape = fire.shape; shape.shapeType = ParticleSystemShapeType.Hemisphere; shape.radius = radius * .38f;
        fire.Play();
        Destroy(flash, 3.5f);
    }

    private static void SpawnSmoke(Vector3 center)
    {
        var smoke = new GameObject("TF-04 Entrance Smoke Screen");
        smoke.transform.position = center;
        var particles = smoke.AddComponent<ParticleSystem>();
        var main = particles.main;
        main.duration = 7f; main.loop = false; main.startLifetime = 3f;
        main.startSpeed = 1.2f; main.startSize = 5f; main.startColor = new Color(.24f, .27f, .3f, .72f);
        var emission = particles.emission; emission.rateOverTime = 0f; emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 44) });
        var shape = particles.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 2.5f;
        particles.Play();
        Destroy(smoke, 7f);
    }

    private void SpawnHeadlightBeams(Vector3 center)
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
        Vector3 cameraPosition = focus - transform.forward * 66f + transform.right * 22f + Vector3.up * 32f;
        yield return MoveCamera(cameraPosition, focus, 1.1f);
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

    private void ScanRemoteWeaponStation()
    {
        if (visualRoot == null) return;
        Transform station = FindChild(visualRoot, "RemoteStation_Yaw") ?? FindChild(visualRoot, "RemoteStation_Yaw_Pivot");
        if (station != null) StartCoroutine(ScanRoutine(station, station.localRotation));
    }

    private IEnumerator ScanRoutine(Transform station, Quaternion rest)
    {
        for (int i = 0; i < 4; i++)
        {
            Quaternion target = rest * Quaternion.Euler(0f, i % 2 == 0 ? -38f : 38f, 0f);
            float elapsed = 0f;
            while (elapsed < .36f)
            {
                elapsed += Time.deltaTime;
                station.localRotation = Quaternion.Slerp(station.localRotation, target, Time.deltaTime * 8f);
                yield return null;
            }
        }
        station.localRotation = rest;
    }

    private IEnumerator SlamFrontRightLeg()
    {
        Transform hip = FindChild(visualRoot, "Fore_R_Hip");
        if (hip != null)
        {
            Quaternion rest = hip.localRotation;
            hip.localRotation = rest * Quaternion.Euler(-31f, 0f, 0f);
            yield return new WaitForSeconds(.42f);
            SpawnCracks(hip.position + transform.forward * 2f);
            hip.localRotation = rest;
        }
        else SpawnCracks(transform.position + transform.forward * 2f);
        yield return new WaitForSeconds(.35f);
    }

    private static void SpawnCracks(Vector3 origin)
    {
        Material crack = new Material(Shader.Find("Sprites/Default")) { color = new Color(.95f, .32f, .12f, .95f) };
        for (int i = 0; i < 8; i++)
        {
            float angle = i * Mathf.PI / 4f + .16f;
            var fissure = new GameObject("TF-04 Ground Fissure");
            var line = fissure.AddComponent<LineRenderer>();
            line.useWorldSpace = true; line.positionCount = 4; line.widthMultiplier = .12f; line.material = crack;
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
