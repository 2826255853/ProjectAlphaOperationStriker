using System.Collections;
using System.Collections.Generic;
using AlphaStriker.Cinematics;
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
    [SerializeField] private Transform afterThunderAttachments;
    [SerializeField] private Transform afterThunderStation;
    [SerializeField] private GameObject droneVisualPrefab;
    [SerializeField] private GameObject missilePrefab;
    [SerializeField] private GameObject hypersonicMissilePrefab;
    [SerializeField] private GameObject subsonicCruiseMissilePrefab;
    [SerializeField] private GameObject explosionPrefab;
    [SerializeField] private GameObject smokePrefab;
    [SerializeField, Min(0f)] private float openingDelay;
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
    private readonly List<Transform> cinematicDrones = new List<Transform>();
    private Vector3 openingCameraPosition;
    private Vector3 openingCameraTarget;
    private TF04FoundryBossMovement bossMovement;
    private bool heavyStepArmed;
    private bool heavyStepLanded;
    private float cinematicWalkElapsed;
    private float heavyStepTime;
    private bool showBossTitle;
    private bool showRadioSubtitle;
    private string bossDisplayName;
    private Transform scannedStation;
    private Quaternion scannedStationRest;
    private GUIStyle titleEyebrowStyle;
    private GUIStyle titleMainStyle;
    private GUIStyle radioStyle;

    private void Update()
    {
        if (ownsCinematicLock) HideGameplayCanvases();
    }

    private void OnGUI()
    {
        if (!showBossTitle && !showRadioSubtitle) return;
        if (titleEyebrowStyle == null)
        {
            titleEyebrowStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleLeft,
                fontSize = 20,
                fontStyle = FontStyle.Bold
            };
            titleMainStyle = new GUIStyle(titleEyebrowStyle) { fontSize = 42 };
            radioStyle = new GUIStyle(titleEyebrowStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 24
            };
        }

        Color previousColor = GUI.color;
        if (showBossTitle)
        {
            float width = Mathf.Min(620f, Screen.width * .45f);
            Rect panel = new Rect(Screen.width * .055f, Screen.height * .76f, width, 124f);
            GUI.color = new Color(.015f, .025f, .04f, .82f);
            GUI.Box(panel, GUIContent.none);
            GUI.color = Color.white;
            GUI.Label(new Rect(panel.x + 20f, panel.y + 8f, width - 40f, 32f), "TF-04", titleEyebrowStyle);
            GUI.Label(new Rect(panel.x + 20f, panel.y + 39f, width - 40f, 72f), bossDisplayName, titleMainStyle);
        }
        if (showRadioSubtitle)
        {
            float width = Mathf.Min(1040f, Screen.width * .78f);
            Rect subtitle = new Rect((Screen.width - width) * .5f, Screen.height * .81f, width, 54f);
            GUI.color = Color.white;
            GUI.Label(subtitle, "中门失守！拦住它，保护核心！", radioStyle);
        }
        GUI.color = previousColor;
    }

    private IEnumerator Start()
    {
        // Single version branch for the middle entrance: a preflighted After Thunder takeover skips
        // the whole old reveal, including its camera, lights and display-only stand-in.
        if (!TryGetComponent(out EnemyInstance identity) || identity.Resolution != EnemyInstance.ResolutionState.Alive)
            yield break;
        TryGetComponent(out AfterThunderPlayback afterThunder);
        var flow = GameFlowManager.Instance;
        AfterThunderTransition transition = flow ? flow.BossTransitionFor(identity) : null;
        if (transition != null)
        {
            if (transition.IsCancelled)
            {
                if (afterThunder) afterThunder.CancelPrepared("transition cancelled");
                yield break;
            }
            bool prepared = transition.CanPrepare && afterThunder && afterThunder.TryPrepare(this, transition);
            if (prepared)
            {
                // Spawn, binding and effects/graph preparation use distinct frames under the mask.
                do { yield return null; }
                while (transition.CanPrepare && transition.IsPaused);
                if (transition.IsCancelled) yield break;
                prepared = afterThunder && afterThunder.TryPrime();
            }
            bool withinBudget = transition.Reveal(prepared ? afterThunder : null);
            if (prepared && !withinBudget)
            {
                afterThunder.CancelPrepared("black preparation timed out");
                prepared = false;
            }
            if (!prepared && transition.IsWaiting) transition.HoldLegacy(identity);
            while (transition.IsWaiting) yield return null;
            if (transition.IsCancelled || !isActiveAndEnabled || identity.Resolution != EnemyInstance.ResolutionState.Alive)
            {
                if (afterThunder) afterThunder.CancelPrepared("transition cancelled");
                transition.Dispose();
                yield break;
            }
            if (prepared && afterThunder && afterThunder.PlayPrepared(transition)) yield break;
            transition.CompleteLegacy();
        }
        else if (afterThunder && afterThunder.TryBegin(this)) yield break;

        MonsterPathFollower follower = GetComponent<MonsterPathFollower>();
        if (follower != null) { savedWalkSpeed = follower.MoveSpeed; follower.MoveSpeed = 0f; }
        if (visualRoot != null) visualRoot.gameObject.SetActive(false);
        AcquireCinematicControl();
        if (sceneCamera != null)
        {
            Vector3 openingFocus = transform.position + Vector3.up * 1.2f;
            openingCameraPosition = openingFocus + transform.forward * 16f - Vector3.up * .65f;
            openingCameraTarget = openingFocus + Vector3.up * 3f;
            CutTo(openingCameraPosition, openingCameraTarget, 54f);
        }
        yield return new WaitForSeconds(openingDelay);
        yield return RevealRoutine(follower);
    }

    private IEnumerator RevealRoutine(MonsterPathFollower follower)
    {
        float sequenceStarted = Time.time;
        FacilityNightLighting lighting = FindAnyObjectByType<FacilityNightLighting>();
        FacilityLightning storm = FindAnyObjectByType<FacilityLightning>();
        if (lighting != null) lighting.TriggerCinematicPowerOutage(20f);
        Vector3 start = transform.position;
        if (sceneCamera != null) CutTo(openingCameraPosition, openingCameraTarget, 54f);

        // Hold on the amber route lights while the boss remains hidden.
        yield return new WaitForSeconds(1.8f);
        // Missile attack routines and their prefabs remain available as reserved material.
        if (lighting != null) lighting.SetLightning(Vector4.zero);
        float revealWait = 3.8f - (Time.time - sequenceStarted);
        if (revealWait > 0f) yield return new WaitForSeconds(revealWait);

        Vector3 screen = start + transform.forward * 7.2f;
        if (smokePrefab) Instantiate(smokePrefab, screen, transform.rotation);
        Vector3 mainCameraPosition = start + transform.forward * 10f + transform.right * 3.6f + Vector3.up * 1.25f;
        CutTo(mainCameraPosition, start + Vector3.up * 2.1f, 55f);
        if (visualRoot != null) visualRoot.gameObject.SetActive(true);
        LightChassis();
        SpawnHeadlightBeams();
        yield return new WaitForSeconds(1f);

        bossMovement = GetComponent<TF04FoundryBossMovement>();
        if (bossMovement != null)
        {
            bossMovement.FootTouchedDown += OnBossFootTouchedDown;
            heavyStepArmed = true;
        }
        if (follower != null) follower.MoveSpeed = Mathf.Min(walkSpeedAfterReveal, 1.92f);
        float walkElapsed = 0f;
        cinematicWalkElapsed = 0f;
        bool retreatStarted = false;
        float retreatElapsed = 0f;
        Vector3 retreatStart = Vector3.zero;
        Vector3 retreatEnd = Vector3.zero;
        while (walkElapsed < 3f)
        {
            walkElapsed += Time.deltaTime;
            cinematicWalkElapsed = walkElapsed;
            if (sceneCamera != null)
            {
                Vector3 target = transform.position + Vector3.up * 2.2f;
                if (heavyStepLanded && !retreatStarted)
                {
                    retreatStarted = true;
                    retreatStart = sceneCamera.transform.position;
                    retreatEnd = retreatStart + transform.forward * .8f;
                }
                Vector3 cameraPosition = retreatStarted ? retreatEnd : mainCameraPosition;
                if (retreatStarted && retreatElapsed < .2f)
                {
                    retreatElapsed += Time.deltaTime;
                    cameraPosition = Vector3.Lerp(retreatStart, retreatEnd,
                        Mathf.SmoothStep(0f, 1f, retreatElapsed / .2f));
                }
                float impactAge = walkElapsed - heavyStepTime;
                if (heavyStepLanded && impactAge >= 0f && impactAge < .18f)
                    cameraPosition += sceneCamera.transform.right * (Mathf.Sin(impactAge * 70f)
                        * .035f * Mathf.Exp(-18f * impactAge));
                sceneCamera.transform.SetPositionAndRotation(cameraPosition,
                    Quaternion.LookRotation(target - cameraPosition, Vector3.up));
            }
            yield return null;
        }
        heavyStepArmed = false;
        if (follower != null) follower.MoveSpeed = 0f;
        if (bossMovement != null)
        {
            bossMovement.FootTouchedDown -= OnBossFootTouchedDown;
            bossMovement.SettleFeet();
            for (float elapsed = 0f; elapsed < .3f; elapsed += Time.deltaTime)
            {
                float previous = Mathf.SmoothStep(0f, .1f, elapsed / .3f);
                float next = Mathf.SmoothStep(0f, .1f, Mathf.Min(1f, (elapsed + Time.deltaTime) / .3f));
                bossMovement.LowerBody(next - previous);
                yield return null;
            }
        }

        yield return new WaitForSeconds(.1f);
        EnemyInstance identity = GetComponent<EnemyInstance>();
        bossDisplayName = identity != null && !string.IsNullOrEmpty(identity.DisplayName)
            ? identity.DisplayName : "雷鸣工厂守卫";
        showBossTitle = true;
        yield return new WaitForSeconds(1.8f);
        showBossTitle = false;

        // Hold one high angle while the formation passes and the cannon charges.
        StartCoroutine(RevealDroneColumns(storm));
        CutTo(transform.position + transform.forward * 10f + transform.right * 5f + Vector3.up * 15f,
            transform.position + Vector3.up * 2.6f, 70f);
        yield return new WaitForSeconds(.4f);
        TF04LanceEffects lance = GetComponent<TF04LanceEffects>();
        if (lance != null) lance.BeginCharge();
        Transform station = FindChild(visualRoot, "RemoteStation_Yaw") ?? FindChild(visualRoot, "RemoteStation_Yaw_Pivot");
        if (station != null)
        {
            scannedStation = station;
            scannedStationRest = station.localRotation;
            StartCoroutine(ScanRoutine(station, scannedStationRest));
        }
        yield return new WaitForSeconds(chargeDuration);
        if (lance != null) lance.CancelCharge();

        showRadioSubtitle = true;
        yield return MoveCamera(openingCameraPosition, openingCameraTarget, .45f);
        float handoffWait = 15f - (Time.time - sequenceStarted);
        if (handoffWait > 0f) yield return new WaitForSeconds(handoffWait);
        showRadioSubtitle = false;
        if (follower != null) follower.MoveSpeed = savedWalkSpeed > .1f ? savedWalkSpeed : walkSpeedAfterReveal;
        TF04CannonEffects cannons = GetComponent<TF04CannonEffects>();
        if (cannons != null) cannons.PlayBurst();
        CleanupCinematicDrones();
        ReleaseCinematicControl();
    }

    private void OnBossFootTouchedDown(int legIndex, Pose support)
    {
        if (!heavyStepArmed || heavyStepLanded || legIndex != 1) return;
        heavyStepLanded = true;
        heavyStepTime = cinematicWalkElapsed;
        SpawnCracks(support.position);
        if (smokePrefab != null)
        {
            GameObject dust = Instantiate(smokePrefab, support.position + Vector3.up * .04f, Quaternion.identity);
            dust.transform.localScale = Vector3.Scale(dust.transform.localScale, new Vector3(.38f, .22f, .38f));
        }
    }

    private void CleanupCinematicDrones()
    {
        foreach (Transform drone in cinematicDrones)
            if (drone != null) Destroy(drone.gameObject);
        cinematicDrones.Clear();
    }

    private IEnumerator HypersonicImpactBarrage(Vector3 impact, Vector3 side,
        FacilityLightning storm, FacilityNightLighting lighting)
    {
        Vector3 cameraPosition = impact + transform.forward * 12f - side * 10f + Vector3.up * 6f;
        CutTo(cameraPosition, impact + Vector3.up * .7f, 39f);
        GameObject model = hypersonicMissilePrefab ? hypersonicMissilePrefab : missilePrefab;
        const int missileCount = 5;
        for (int i = 0; i < missileCount; i++)
        {
            Vector3 launch = impact + Vector3.up * 95f + side * ((i - (missileCount - 1) * .5f) * 2.4f);
            Vector3 direction = (impact - launch).normalized;
            activeMissile = model ? Instantiate(model, launch, Quaternion.LookRotation(direction, Vector3.up)) : null;
            for (float elapsed = 0f; elapsed < .105f; elapsed += Time.deltaTime)
            {
                float t = Mathf.Clamp01(elapsed / .105f);
                if (activeMissile)
                    activeMissile.transform.SetPositionAndRotation(Vector3.Lerp(launch, impact, t),
                        Quaternion.LookRotation(direction, Vector3.up));
                yield return null;
            }
            if (activeMissile)
            {
                activeMissile.transform.SetPositionAndRotation(impact, Quaternion.LookRotation(direction, Vector3.up));
                foreach (ParticleSystem ps in activeMissile.GetComponentsInChildren<ParticleSystem>())
                    if (ps.main.simulationSpace == ParticleSystemSimulationSpace.World)
                    {
                        ps.transform.SetParent(null, true);
                        ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                        Destroy(ps.gameObject, ps.main.startLifetime.constantMax + .1f);
                    }
                Destroy(activeMissile);
                activeMissile = null;
            }
            if (storm != null) storm.PlayCinematicStrike();
            else if (lighting != null) lighting.SetLightning(new Vector4(.58f, .3f, .9f, 1f));
            if (explosionPrefab) Instantiate(explosionPrefab, impact, Quaternion.identity);
            yield return new WaitForSeconds(.22f);
        }
        yield return new WaitForSeconds(.35f);
    }

    private IEnumerator SubsonicFactoryStrikes(Vector3 bossStart, Vector3 side,
        FacilityLightning storm, FacilityNightLighting lighting)
    {
        Vector3 approach = transform.forward;
        Vector3 rayOrigin = bossStart + approach * 2f + Vector3.up * 1.4f;
        Vector3 impact = bossStart + transform.forward * 34f + Vector3.up * 2f;
        Vector3 surfaceNormal = -transform.forward;
        bool foundFacadeSurface = false;
        RaycastHit[] hits = Physics.RaycastAll(rayOrigin, approach, 120f, Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit hit in hits)
        {
            if (hit.transform == transform || hit.transform.IsChildOf(transform)) continue;
            if (Mathf.Abs(hit.normal.y) > .45f) continue;
            impact = hit.point;
            surfaceNormal = hit.normal;
            foundFacadeSurface = true;
            break;
        }
        if (!foundFacadeSurface)
        {
            float closestDistance = float.PositiveInfinity;
            Ray facadeRay = new Ray(rayOrigin, approach);
            foreach (MeshRenderer renderer in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (renderer == null || renderer.transform == transform || renderer.transform.IsChildOf(transform)) continue;
                if (!renderer.bounds.IntersectRay(facadeRay, out float distance) || distance <= 0f || distance >= closestDistance) continue;
                closestDistance = distance;
                impact = rayOrigin + approach * distance;
                surfaceNormal = -approach;
                foundFacadeSurface = true;
            }
        }

        Vector3 wallTangent = Vector3.ProjectOnPlane(side, surfaceNormal).normalized;
        if (wallTangent.sqrMagnitude < .01f) wallTangent = Vector3.Cross(surfaceNormal, Vector3.up).normalized;
        GameObject model = subsonicCruiseMissilePrefab ? subsonicCruiseMissilePrefab : missilePrefab;
        for (int i = 0; i < 2; i++)
        {
            Vector3 target = impact + wallTangent * (i == 0 ? -2.7f : 2.7f);
            Vector3 launch = target - transform.forward * 58f + Vector3.up * .35f;
            Vector3 direction = (target - launch).normalized;
            activeMissile = model ? Instantiate(model, launch, Quaternion.LookRotation(direction, Vector3.up)) : null;
            CutTo(launch - direction * 3.1f + Vector3.up * .25f,
                launch + direction * 22f, 50f);
            for (float elapsed = 0f; elapsed < .52f; elapsed += Time.deltaTime)
            {
                float t = Mathf.Clamp01(elapsed / .52f);
                Vector3 position = Vector3.Lerp(launch, target, t);
                if (activeMissile)
                    activeMissile.transform.SetPositionAndRotation(position,
                        Quaternion.LookRotation(direction, Vector3.up));
                CutTo(position - direction * 3.1f + Vector3.up * .25f,
                    position + direction * 22f, 50f);
                yield return null;
            }
            if (activeMissile)
                activeMissile.transform.SetPositionAndRotation(target, Quaternion.LookRotation(direction, Vector3.up));
            if (activeMissile) Destroy(activeMissile);
            activeMissile = null;
            if (storm != null) storm.PlayCinematicStrike();
            else if (lighting != null) lighting.SetLightning(new Vector4(.58f, .3f, .9f, 1f));
            if (explosionPrefab)
            {
                GameObject blast = Instantiate(explosionPrefab, target, Quaternion.LookRotation(surfaceNormal));
                blast.transform.localScale *= .8f;
            }
            yield return new WaitForSeconds(.42f);
        }
        CutTo(impact + transform.forward * 10f + Vector3.up * 4f, impact, 48f);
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
        if (bossMovement != null) bossMovement.FootTouchedDown -= OnBossFootTouchedDown;
        heavyStepArmed = false;
        showBossTitle = false;
        showRadioSubtitle = false;
        if (scannedStation != null) scannedStation.localRotation = scannedStationRest;
        scannedStation = null;
        TF04LanceEffects lance = GetComponent<TF04LanceEffects>();
        if (lance != null) lance.CancelCharge();
        CleanupCinematicDrones();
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
            beam.transform.SetParent(lamp, false);
            var light = beam.AddComponent<Light>();
            light.type = LightType.Spot; light.range = 42f; light.spotAngle = 26f;
            light.intensity = 8f; light.color = new Color(.72f, .84f, 1f);
            cinematicDrones.Add(beam.transform);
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

        if (droneVisualPrefab == null || left == null || right == null) yield break;

        SpawnDroneColumn(left, 0);
        SpawnDroneColumn(right, DronesPerColumn);
        if (storm != null) storm.PlayCinematicStrike();
        yield return null;
    }

    private void SpawnDroneColumn(EnemySpawnPoint entrance, int firstIndex)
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
            cinematicDrones.Add(drone.transform);
            StartCoroutine(DroneHover(drone.transform, firstIndex + i));
            Destroy(drone, 3.5f);
        }
    }

    private IEnumerator DroneHover(Transform drone, int index)
    {
        Vector3 anchor = drone.position;
        float elapsed = 0f;
        while (drone != null && elapsed < 3.5f)
        {
            elapsed += Time.deltaTime;
            float phase = index * .71f;
            float departure = Mathf.SmoothStep(0f, 8f, Mathf.InverseLerp(1.25f, 3.5f, elapsed));
            float side = index < DronesPerColumn ? -1f : 1f;
            drone.position = anchor + Vector3.up * (Mathf.Sin(elapsed * 1.35f + phase) * .24f)
                + transform.right * (side * departure + Mathf.Sin(elapsed * .45f + phase) * .12f);
            yield return null;
        }
    }

    private IEnumerator ScanRoutine(Transform station, Quaternion rest)
    {
        Vector3 yawAxis = station.parent.InverseTransformDirection(Vector3.up);
        for (float elapsed = 0f; elapsed < 1.05f; elapsed += Time.deltaTime)
        {
            float yaw = Mathf.Lerp(-38f, 38f, Mathf.SmoothStep(0f, 1f, elapsed / 1.05f));
            station.localRotation = Quaternion.AngleAxis(yaw, yawAxis) * rest;
            yield return null;
        }
        station.localRotation = rest;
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
            Destroy(fissure, 10f);
        }
        Destroy(crack, 10f);
    }

    private static Transform FindChild(Transform root, string childName)
    {
        if (root == null) return null;
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            if (child.name == childName) return child;
        return null;
    }

    /// <summary>Appearance root used by the After Thunder takeover to keep the real body hidden until 15 s.</summary>
    internal Transform VisualRoot => visualRoot;
    internal Transform AfterThunderAttachments => afterThunderAttachments;
    internal Transform AfterThunderStation => afterThunderStation;

    internal void SetVisualVisible(bool visible)
    {
        if (visualRoot != null) visualRoot.gameObject.SetActive(visible);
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
        if (bossMovement != null && bossMovement.isActiveAndEnabled) bossMovement.SettleFeet();
    }
}
