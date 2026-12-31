using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using KINEMATION.FPSAnimationPack.Scripts.Player;

public static class FirstPersonPlayerBootstrap
{
    private const float SpawnClearance = 0.05f;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CreatePlayerIfMissing()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        EnsurePlayerForCurrentScene();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsurePlayerForCurrentScene();
    }

    private static void EnsurePlayerForCurrentScene()
    {
        // The KINEMATION prefab owns the camera, PlayerInput, weapon animation,
        // recoil and ADS state. Do not create a second player when a scene
        // already contains either the package player or the legacy controller.
        FPSPlayer existingPackagePlayer = Object.FindAnyObjectByType<FPSPlayer>();
        if (existingPackagePlayer != null)
        {
            EnsureBridgeComponents(existingPackagePlayer.transform.root.gameObject);
            SetupDroneIntegration(existingPackagePlayer.transform.root.gameObject);
            EnsureTacticalPing(existingPackagePlayer.transform.root.gameObject);
            PlayerCharacterIdentity.ApplyTo(existingPackagePlayer.transform.root.gameObject);
            return;
        }

        FirstPersonController legacyPlayer = Object.FindAnyObjectByType<FirstPersonController>();
        if (legacyPlayer != null)
        {
            if (legacyPlayer.GetComponent<PlayerHealth>() == null)
                legacyPlayer.gameObject.AddComponent<PlayerHealth>();
            EnsureObserverMode(legacyPlayer.gameObject);
            EnsureLifeStateController(legacyPlayer.gameObject);
            if (legacyPlayer.GetComponent<PlayerSprintAimBridge>() == null)
            {
                legacyPlayer.gameObject.AddComponent<PlayerSprintAimBridge>();
            }
            EnsureHipFireCrosshair(legacyPlayer.gameObject);
            EnsureLadderClimbStateLogger(legacyPlayer.gameObject);
            SetupDroneIntegration(legacyPlayer.gameObject);
            EnsurePlayerAbilities(legacyPlayer.gameObject);
            EnsureTacticalPing(legacyPlayer.gameObject);
            PlayerCharacterIdentity.ApplyTo(legacyPlayer.gameObject);
            return;
        }

        Camera sceneCamera = Camera.main;
        Vector3 cameraPosition;
        Quaternion cameraRotation;
        if (sceneCamera != null)
        {
            cameraPosition = sceneCamera.transform.position;
            cameraRotation = sceneCamera.transform.rotation;
        }
        else
        {
            cameraPosition = Vector3.up * 2f;
            cameraRotation = Quaternion.identity;
        }

        GameObject playerPrefab = Resources.Load<GameObject>("FPSPlayer");
        if (playerPrefab == null)
        {
            Debug.LogError("FPSPlayer prefab was not found in Assets/Resources. "
                           + "The KINEMATION FPS package cannot be bootstrapped.");
            return;
        }

        Vector3 spawnPosition = FindSpawnPosition(cameraPosition);
        Quaternion spawnRotation = Quaternion.Euler(0f, cameraRotation.eulerAngles.y, 0f);
        GameObject player = Object.Instantiate(playerPrefab, spawnPosition, spawnRotation);
        player.name = "FPS Player";
        EnsureBridgeComponents(player);
        SetupDroneIntegration(player);
        EnsureTacticalPing(player);
        PlayerCharacterIdentity.ApplyTo(player);

        Camera packageCamera = player.GetComponentInChildren<Camera>(true);
        if (packageCamera != null)
        {
            packageCamera.tag = "MainCamera";
            packageCamera.enabled = true;
        }

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        // The scene camera is only used as an authored spawn marker. Keep it
        // disabled (rather than destroying it) so scene references remain valid
        // while ensuring there is a single active view and audio listener.
        if (sceneCamera != null && sceneCamera != packageCamera)
        {
            sceneCamera.tag = "Untagged";
            sceneCamera.enabled = false;
            AudioListener sceneListener = sceneCamera.GetComponent<AudioListener>();
            if (sceneListener != null)
            {
                sceneListener.enabled = false;
            }
        }
    }

    private static void EnsureBridgeComponents(GameObject player)
    {
        DisableGrenadeKeyboardBindings(player.GetComponentInChildren<PlayerInput>(true)?.actions);

        if (player.GetComponent<PlayerHealth>() == null)
            player.AddComponent<PlayerHealth>();
        EnsureObserverMode(player);
        EnsureLifeStateController(player);

        if (player.GetComponent<FPSPackagePlayerMotion>() == null)
        {
            player.AddComponent<FPSPackagePlayerMotion>();
        }
        if (player.GetComponent<PlayerSprintAimBridge>() == null)
        {
            player.AddComponent<PlayerSprintAimBridge>();
        }
        if (player.GetComponent<PlayerWeaponCategorySwitcher>() == null)
        {
            player.AddComponent<PlayerWeaponCategorySwitcher>();
        }
        if (player.GetComponent<LadderClimbing>() == null)
        {
            player.AddComponent<LadderClimbing>();
        }
        EnsureLadderClimbStateLogger(player);

        if (player.GetComponent<FPSHitscanShooter>() == null)
        {
            player.AddComponent<FPSHitscanShooter>();
        }

        if (player.GetComponent<AmmoDisplayUI>() == null)
        {
            player.AddComponent<AmmoDisplayUI>();
        }

        EnsureHipFireCrosshair(player);
        EnsureWeaponScopeSight(player);
        EnsurePlayerAbilities(player);
    }

    private static void EnsurePlayerAbilities(GameObject player)
    {
        if (!player.TryGetComponent<PlayerGrappleController>(out _))
            player.AddComponent<PlayerGrappleController>();
        if (!player.TryGetComponent<PlayerSkills>(out _))
            player.AddComponent<PlayerSkills>();
    }

    private static void DisableGrenadeKeyboardBindings(InputActionAsset actions)
    {
        InputAction throwGrenade = actions?.FindAction("Player/ThrowGrenade", false);
        if (throwGrenade == null) return;

        for (int index = 0; index < throwGrenade.bindings.Count; index++)
        {
            string path = throwGrenade.bindings[index].effectivePath;
            if (string.Equals(path, "<Keyboard>/g", System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(path, "<Keyboard>/q", System.StringComparison.OrdinalIgnoreCase))
            {
                // G is reserved for skipping wave preparation.
                throwGrenade.ApplyBindingOverride(index, string.Empty);
            }
        }
    }

    private static void EnsureHipFireCrosshair(GameObject player)
    {
        if (player.GetComponent<HipFireCrosshairUI>() == null)
            player.AddComponent<HipFireCrosshairUI>();
    }

    private static void EnsureTacticalPing(GameObject player)
    {
        if (player.GetComponent<TacticalPingHUD>() == null)
            player.AddComponent<TacticalPingHUD>();
    }

    private static void EnsureWeaponScopeSight(GameObject player)
    {
        if (player.GetComponent<WeaponScopeSight>() == null)
            player.AddComponent<WeaponScopeSight>();
    }

    private static void EnsureLifeStateController(GameObject player)
    {
        if (player.GetComponent<PlayerLifeStateController>() == null)
            player.AddComponent<PlayerLifeStateController>();
    }

    private static void EnsureObserverMode(GameObject player)
    {
        if (player.GetComponent<PlayerObserverMode>() == null)
            player.AddComponent<PlayerObserverMode>();
    }

    private static void EnsureLadderClimbStateLogger(GameObject player)
    {
        if (player.GetComponent<LadderClimbStateLogger>() == null)
        {
            player.AddComponent<LadderClimbStateLogger>();
        }
    }

#if ENABLE_DRONE_CODE
    private static void SetupDroneIntegration(GameObject player)
    {
        // Reuse the existing scene/player binding if scene initialization runs again.
        DroneControlSession session = player.GetComponent<DroneControlSession>();
        if (session != null && session.IsBoundTo(player))
        {
            SetupDroneHUD(session);
            return;
        }

        GameObject dronePrefab = Resources.Load<GameObject>("QuadcopterDrone");
        if (dronePrefab == null)
        {
            Debug.LogWarning("[Bootstrap] QuadcopterDrone prefab was not found at Resources/QuadcopterDrone.prefab.");
            return;
        }

        // Spawn one drone above and forward of the player for this session.
        Vector3 droneSpawnOffset = new Vector3(0f, 3f, 2f);
        Vector3 droneSpawnPos = player.transform.position + player.transform.TransformDirection(droneSpawnOffset);
        GameObject drone = Object.Instantiate(dronePrefab, droneSpawnPos, Quaternion.identity);
        drone.name = "Quadcopter Drone";

        if (session == null) session = player.AddComponent<DroneControlSession>();
        session.Bind(player, drone);
        // Setup HUD
        SetupDroneHUD(session);
        Debug.Log("[Bootstrap] Drone integration setup complete. Press V to toggle drone control.");
    }

    private static void SetupDroneHUD(DroneControlSession session)
    {
        DroneHUD hud = session.GetComponentInChildren<DroneHUD>(true);
        if (hud != null)
        {
            hud.BindSession(session);
            return;
        }

        // Create canvas for drone HUD
        GameObject hudObj = new GameObject("DroneHUD");
        hudObj.transform.SetParent(session.transform, false);
        Canvas canvas = hudObj.AddComponent<Canvas>();
        hudObj.AddComponent<UnityEngine.UI.CanvasScaler>();
        hudObj.AddComponent<UnityEngine.UI.GraphicRaycaster>();

        hud = hudObj.AddComponent<DroneHUD>();
        hud.BindSession(session);
    }
#else
    private static void SetupDroneIntegration(GameObject player)
    {
        // No-op when drone code is disabled
    }
#endif

    private static Vector3 FindSpawnPosition(Vector3 cameraPosition)
    {
        Vector3 rayOrigin = cameraPosition + Vector3.up * 2f;
        if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, 1000f, ~0,
                QueryTriggerInteraction.Ignore))
        {
            return hit.point + Vector3.up * SpawnClearance;
        }

        Collider[] colliders = Object.FindObjectsByType<Collider>();
        Collider closest = null;
        float closestSqrDistance = float.PositiveInfinity;
        Vector2 cameraPlanar = new Vector2(cameraPosition.x, cameraPosition.z);

        foreach (Collider candidate in colliders)
        {
            if (!candidate.enabled || candidate.isTrigger)
            {
                continue;
            }

            Bounds bounds = candidate.bounds;
            Vector2 candidatePlanar = new Vector2(bounds.center.x, bounds.center.z);
            float sqrDistance = (candidatePlanar - cameraPlanar).sqrMagnitude;
            if (sqrDistance < closestSqrDistance)
            {
                closestSqrDistance = sqrDistance;
                closest = candidate;
            }
        }

        if (closest != null)
        {
            Bounds bounds = closest.bounds;
            return new Vector3(bounds.center.x, bounds.max.y + SpawnClearance, bounds.center.z);
        }

        return new Vector3(cameraPosition.x, Mathf.Max(SpawnClearance, cameraPosition.y), cameraPosition.z);
    }
}
