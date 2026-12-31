using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public sealed class GameStartMenu : MonoBehaviour
{
    private const string ViewPrefabPath = "UI/GameStartMenu";
    private readonly List<InputAction> pausedActions = new List<InputAction>();
    private GameStartMenuView view;
    private bool open;
    private bool settings;
    private bool mapSelection;
    private bool statistics;
    private bool configuringWeapons;
    private bool trapCodex;
    private bool trapShop;
    private bool selectingCharacter;
    private string pendingCharacterId;
    private (string TrapId, string BranchId)? pendingTrapPurchase;
    private PlayerWeaponCategorySwitcher weaponSwitcher;
    private bool started;
    private bool loading;
    private bool attemptedAutomaticReturn;
    private bool restoreInputPending;
    private bool previousCursorVisible;
    private CursorLockMode previousCursorLock;
    private float previousTimeScale = 1f;
    private static int cursorReleasedFrame = -1;
    private static string entryScenePath;

    public static bool CursorOwned { get; private set; }
    public static bool BlocksPlayerCursor => CursorOwned || cursorReleasedFrame == Time.frameCount;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InitializeForGame()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        CreateForScene();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single)
            CreateForScene();
    }

    private static void CreateForScene()
    {
        if (FindAnyObjectByType<GameStartMenu>() == null)
            new GameObject("Game Start Menu").AddComponent<GameStartMenu>();
    }

    private void Awake()
    {
        loading = LevelLoadingScreen.IsLoading;
        if (!loading) LobbyMusic.Instance?.SetLobbyActive(true);
        GameObject prefab = Resources.Load<GameObject>(ViewPrefabPath);
        view = prefab != null ? Instantiate(prefab).GetComponent<GameStartMenuView>() : GameStartMenuView.CreateFallback();
        view.Initialize(this);
        view.SetVisible(false);
        Open();
    }

    private void Update()
    {
        RestoreInputAfterClick();
        if (loading) return;

        Keyboard keyboard = Keyboard.current;
        GameFlowManager flow = GameFlowManager.Instance;
        if (started && flow != null && flow.CurrentResult != GameFlowManager.Result.Playing)
        {
            bool timerExpired = flow.ReturnSecondsRemaining <= 0;
            if ((timerExpired && !attemptedAutomaticReturn) || keyboard?.gKey.wasPressedThisFrame == true)
            {
                attemptedAutomaticReturn = timerExpired;
                ReturnToMainMenu();
                return;
            }
        }

        if (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame) return;
        if (open)
        {
            if (settings) ShowSettings(false);
            else if (mapSelection) CloseMapSelection();
            else if (statistics) CloseStatistics();
            else if (configuringWeapons) CloseWeaponLoadout();
            else if (trapCodex) CloseTrapCodex();
            else if (pendingTrapPurchase.HasValue) CancelTrapBranchPurchase();
            else if (trapShop) CloseTrapShop();
            else if (selectingCharacter) CloseCharacterSelection();
            else if (started) Close();
        }
        else if (!TrapSelectionMenu.CursorOwned) Open();
    }

    private void LateUpdate()
    {
        if (!open) return;
        PausePlayerInput();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void BeginOrResume()
    {
        if (!open || loading || settings || mapSelection || statistics || configuringWeapons || trapCodex || trapShop || selectingCharacter) return;
        if (started) Close();
        else OpenMapSelection();
    }

    private void OpenMapSelection()
    {
        if (!open || started || loading || selectingCharacter) return;
        settings = false;
        mapSelection = true;
        RefreshView();
    }

    public void CloseMapSelection()
    {
        if (!open || !mapSelection || loading) return;
        mapSelection = false;
        RefreshView();
    }

    public void SelectMap(int buildIndex)
    {
        if (!open || !mapSelection || loading || !MapSceneCatalog.TryGet(buildIndex, out MapSceneCatalog.Entry map))
            return;

        entryScenePath = SceneManager.GetActiveScene().path;
        LoadMap(map);
    }

    public void OpenSettings() => ShowSettings(true);
    public void CloseSettings() => ShowSettings(false);
    public void OpenStatistics()
    {
        if (!open || started || loading || settings || mapSelection || statistics || configuringWeapons || trapCodex || trapShop || selectingCharacter) return;
        statistics = true;
        RefreshView();
    }

    public void CloseStatistics()
    {
        if (!open || !statistics) return;
        statistics = false;
        RefreshView();
    }

    public void SetMasterVolume(float value) => AudioListener.volume = Mathf.Clamp01(value);

    public void OpenWeaponLoadout()
    {
        if (!open || started || loading || settings || mapSelection || statistics || configuringWeapons || trapCodex || trapShop || selectingCharacter) return;
        weaponSwitcher = FindAnyObjectByType<PlayerWeaponCategorySwitcher>();
        configuringWeapons = true;
        RefreshView();
    }

    public void CloseWeaponLoadout()
    {
        if (!configuringWeapons) return;
        configuringWeapons = false;
        RefreshView();
    }

    public void OpenTrapCodex()
    {
        if (!open || started || loading || settings || mapSelection || statistics || configuringWeapons || trapCodex || trapShop || selectingCharacter) return;
        trapCodex = true;
        view.ShowTrapCodexList();
        RefreshView();
    }

    public void CloseTrapCodex()
    {
        if (!trapCodex) return;
        trapCodex = false;
        RefreshView();
    }

    public void OpenTrapShop()
    {
        if (!open || started || loading || settings || mapSelection || statistics || configuringWeapons || trapCodex || trapShop || selectingCharacter) return;
        trapShop = true;
        RefreshView();
    }

    public void CloseTrapShop()
    {
        if (!trapShop) return;
        CancelTrapBranchPurchase();
        trapShop = false;
        RefreshView();
    }

    public void OpenCharacterSelection()
    {
        if (!open || started || loading || settings || mapSelection || statistics || configuringWeapons || trapCodex || trapShop || selectingCharacter) return;
        selectingCharacter = true;
        pendingCharacterId = PlayableCharacterCatalog.Selected.Id;
        RefreshView();
    }

    public void CloseCharacterSelection()
    {
        if (!open || !selectingCharacter) return;
        selectingCharacter = false;
        pendingCharacterId = null;
        RefreshView();
    }

    public void SelectCharacter(string characterId)
    {
        if (!open || started || loading || !selectingCharacter) return;
        if (!PlayableCharacterCatalog.IsImplemented(characterId)) return;
        pendingCharacterId = characterId;
        RefreshView();
    }

    public void ConfirmCharacterSelection()
    {
        if (!open || started || loading || !selectingCharacter) return;
        string characterId = pendingCharacterId ?? PlayableCharacterCatalog.Selected.Id;
        if (!PlayableCharacterCatalog.TrySelect(characterId))
        {
            RefreshView();
            return;
        }
        selectingCharacter = false;
        pendingCharacterId = null;
        PlayerCharacterIdentity.ApplyToLocalPlayer();
        RefreshView();
    }

    internal void RequestTrapBranchPurchase(string trapId, TrapUpgradeCatalog.Branch branch)
    {
        if (!open || started || loading || !trapShop || pendingTrapPurchase.HasValue
            || !TrapUpgradeRuntime.IsImplementedBranch(trapId, branch)
            || GameSaveSystem.Current.StrategicResources < GameSaveSystem.TrapBranchPrice
            || GameSaveSystem.IsTrapBranchUnlocked(trapId, branch.branchId)) return;

        pendingTrapPurchase = (trapId, branch.branchId);
        view.ShowTrapPurchaseConfirmation(branch.displayName);
    }

    internal void CancelTrapBranchPurchase()
    {
        if (!pendingTrapPurchase.HasValue) return;
        pendingTrapPurchase = null;
        view.HideTrapPurchaseConfirmation();
    }

    internal void ConfirmTrapBranchPurchase()
    {
        if (!open || started || loading || !trapShop || !pendingTrapPurchase.HasValue) return;
        var purchase = pendingTrapPurchase.Value;
        pendingTrapPurchase = null;
        try
        {
            GameSaveSystem.TryPurchaseTrapBranch(purchase.TrapId, purchase.BranchId);
            RefreshView();
        }
        finally
        {
            view.HideTrapPurchaseConfirmation();
        }
    }

    public void CycleWeapon(int slot, int direction)
    {
        if (!configuringWeapons || weaponSwitcher == null || weaponSwitcher.Loadout == null) return;
        var loadout = weaponSwitcher.Loadout;
        if (loadout.TryChoose(slot, loadout.NextOption(slot, direction)))
            view.ShowWeapons(loadout);
    }
    public void SetFullscreen(bool value) => Screen.fullScreen = value;

    public void QuitGame()
    {
        if (loading) return;
        if (started)
        {
            ReturnToMainMenu();
            return;
        }
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void ReturnToMainMenu()
    {
        loading = true;
        RefreshView();
        try
        {
            string scenePath = string.IsNullOrEmpty(entryScenePath)
                ? SceneManager.GetActiveScene().path : entryScenePath;
#if UNITY_EDITOR
            if (SceneUtility.GetBuildIndexByScenePath(scenePath) < 0)
            {
                if (UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(scenePath,
                    new LoadSceneParameters(LoadSceneMode.Single)) != null) return;
            }
            else
#endif
            if (SceneManager.LoadSceneAsync(scenePath, LoadSceneMode.Single) != null) return;
        }
        catch (System.Exception exception)
        {
            Debug.LogException(exception);
        }
        loading = false;
        RefreshView();
    }

    private void PausePlayerInput()
    {
        foreach (PlayerInput input in FindObjectsByType<PlayerInput>())
        {
            if (input.actions == null) continue;
            foreach (InputAction action in input.actions)
            {
                if (!action.enabled) continue;
                action.Disable();
                pausedActions.Add(action);
            }
        }
    }

    private void Open()
    {
        if (open) return;
        restoreInputPending = false;
        previousTimeScale = Time.timeScale;
        previousCursorLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        open = true;
        CursorOwned = true;
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        PausePlayerInput();
        RefreshView();
    }

    private void Close()
    {
        if (!open) return;
        CancelTrapBranchPurchase();
        open = false;
        settings = false;
        mapSelection = false;
        statistics = false;
        configuringWeapons = false;
        trapCodex = false;
        trapShop = false;
        selectingCharacter = false;
        pendingCharacterId = null;
        started = true;
        CursorOwned = false;
        cursorReleasedFrame = Time.frameCount;
        Time.timeScale = previousTimeScale;
        restoreInputPending = true;
        RefreshView();
        RestoreInputAfterClick();
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void ShowSettings(bool show)
    {
        if (!open || loading || configuringWeapons || trapCodex || trapShop || selectingCharacter || settings == show) return;
        settings = show;
        if (show)
        {
            mapSelection = false;
            statistics = false;
        }
        RefreshView();
    }

    private void LoadMap(MapSceneCatalog.Entry map)
    {
        loading = true;
        LobbyMusic.Instance?.SetLobbyActive(false);
        RefreshView();
        System.Func<AsyncOperation> loadScene = SceneManager.GetActiveScene().path == map.Path
            ? null
            : () => SceneManager.LoadSceneAsync(map.BuildIndex, LoadSceneMode.Single);
        LevelLoadingScreen.Show(map, loadScene, FinishMapLoad);
    }

    private static void FinishMapLoad(bool succeeded)
    {
        GameStartMenu menu = FindAnyObjectByType<GameStartMenu>();
        if (menu == null) return;

        menu.loading = false;
        if (succeeded)
        {
            menu.weaponSwitcher?.ApplyLoadout();
            PlayerCharacterIdentity.ApplyToLocalPlayer();
            menu.Close();
        }
        else
        {
            LobbyMusic.Instance?.SetLobbyActive(true);
            menu.RefreshView();
        }
    }

    private void RefreshView()
    {
        if (view == null) return;
        view.SetVisible(open);
        if (open)
            view.SetState(started, settings, mapSelection, AudioListener.volume, Screen.fullScreen,
                loading, MapSceneCatalog.GetMaps(), statistics, configuringWeapons, trapCodex, trapShop, selectingCharacter);
        if (configuringWeapons) view.ShowWeapons(weaponSwitcher != null ? weaponSwitcher.Loadout : null);
        if (selectingCharacter)
            view.ShowCharacters(PlayableCharacterCatalog.Selected, pendingCharacterId ?? PlayableCharacterCatalog.Selected.Id);
    }

    private void RestoreInputAfterClick()
    {
        if (!restoreInputPending || (Mouse.current != null && Mouse.current.leftButton.isPressed)) return;
        restoreInputPending = false;
        foreach (InputAction action in pausedActions)
            if (action != null) action.Enable();
        pausedActions.Clear();
    }

    private void OnDestroy()
    {
        if (open) Close();
        restoreInputPending = false;
        foreach (InputAction action in pausedActions)
            if (action != null) action.Enable();
        pausedActions.Clear();
    }
}
