using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public sealed partial class GameStartMenuView : MonoBehaviour
{
    public const string MenuFontResourcePath = "UI/Fonts/MenuChinese SDF";
    private const string ColoredLobbyTitle = "<color=#BF2947>阿尔法项目</color>：<color=#A8DFFF>强袭行动</color>";
    public const string StatisticsTitle = "统计数据";
    public const string LoadoutTitle = "武器配置";
    public const string TrapShopTitle = "商城";
    public const string CharacterTitle = "角色选择";
    public const string CharacterSubtitle = "仅显示已实现角色";
    public const string CharacterCurrentLabel = "当前角色";
    public const string CharacterPendingLabel = "已选择";
    public const string CharacterConfirmLabel = "确认选择";
    public const string CharacterBackLabel = "返回大厅";
    public const string CharacterEntryHint = "角色选择 ›";
    public const string CharacterFooterText = "确认后应用到开局。";
    public const string CharacterRuntimeLabels = CharacterTitle + CharacterCurrentLabel + CharacterPendingLabel
        + CharacterConfirmLabel + CharacterBackLabel + CharacterSubtitle + CharacterEntryHint + CharacterFooterText
        + "当前角色选择";
    public const string TrapBranchLockedLabel = "未解锁";
    public const string TrapBranchUnlockedLabel = "已解锁";
    public const string TrapShopRuntimeLabels = "购买资源不足" + TrapBranchLockedLabel + TrapBranchUnlockedLabel;
    public const string TrapPurchaseQuestion = "是否使用 {0:N0} 战略资源购买\n「{1}」？";
    public const string MapPrompt = "点击地图进入游戏";
    public const string MapLoadingMessage = "正在加载地图...";
    public const string EmptyMapMessage = "没有可用地图";
    public const string PauseTitle = "游戏已暂停";
    public const string PauseDescription = "按 Esc 或选择继续游戏返回战斗。";
    public const string PauseQuitLabel = "退出游戏（返回主菜单）";
    public const string PauseFooter = "退出后返回主菜单，本局进度将结束";
    private static TMP_FontAsset menuFont;
    private static readonly Color Panel = new Color32(18, 25, 29, 244);
    private static readonly Color ButtonColor = new Color32(49, 61, 66, 255);
    private static readonly Color Amber = new Color32(255, 190, 68, 255);
    private static readonly Color Cyan = new Color32(152, 217, 210, 255);
    private static readonly Color Body = new Color(.80f, .90f, .95f, 1f);

    [SerializeField] private GameObject mainPanel;
    [SerializeField] private GameObject settingsPanel;
    [SerializeField] private GameObject mapPanel;
    [SerializeField] private TextMeshProUGUI primaryLabel;
    [SerializeField] private Button primaryButton;
    [SerializeField] private Button settingsButton;
    [SerializeField] private Button quitButton;
    [SerializeField] private TextMeshProUGUI quitLabel;
    [SerializeField] private Button backButton;
    [SerializeField] private Button mapBackButton;
    [SerializeField] private Slider volumeSlider;
    [SerializeField] private Toggle fullscreenToggle;
    [SerializeField] private Transform mapListContainer;
    [SerializeField] private TextMeshProUGUI mapStatusLabel;
    [SerializeField] private Image backdrop;
    [SerializeField] private Image darkening;
    [SerializeField] private GameObject masthead;
    [SerializeField] private TextMeshProUGUI mainTitle;
    [SerializeField] private TextMeshProUGUI mainDescription;
    [SerializeField] private TextMeshProUGUI mainFooter;
    [SerializeField] private TextMeshProUGUI settingsTitle;
    [SerializeField] private GameObject statisticsPanel;
    [SerializeField] private Button statisticsButton;
    [SerializeField] private Button statisticsBackButton;
    [SerializeField] private GameObject loadoutPanel;
    [SerializeField] private Button loadoutButton;
    [SerializeField] private Button loadoutBackButton;
    [SerializeField] private Button[] previousWeapons;
    [SerializeField] private Button[] nextWeapons;
    [SerializeField] private TextMeshProUGUI[] weaponNames;
    [SerializeField] private Image[] weaponPortraits;
    public const string WeaponPortraitFolder = "UI/WeaponPortraits/";
    [SerializeField] private TextMeshProUGUI[] statisticValues;
    [SerializeField] private TextMeshProUGUI pageLabel;
    [SerializeField] private TextMeshProUGUI volumeValue;
    [SerializeField] private TextMeshProUGUI strategicResourcesValue;
    [SerializeField] private GameObject trapCodexPanel;
    [SerializeField] private GameObject trapCodexListPanel;
    [SerializeField] private Transform trapCodexMainGrid;
    [SerializeField] private Transform trapCodexDetailPagesRoot;
    private GameObject[] trapCodexDetailsPages;
    [SerializeField] private Button trapCodexButton;
    [SerializeField] private Button trapCodexBackButton;
    [SerializeField] private GameObject trapShopPanel;
    [SerializeField] private Button trapShopButton;
    [SerializeField] private Button trapShopBackButton;
    [SerializeField] private TextMeshProUGUI trapShopBalance;
    [SerializeField] private TextMeshProUGUI trapShopEmptyLabel;
    [SerializeField] private Transform trapShopGrid;
    [SerializeField] private CanvasGroup trapShopInput;
    [SerializeField] private GameObject trapPurchaseOverlay;
    [SerializeField] private TextMeshProUGUI trapPurchasePrompt;
    [SerializeField] private Button trapPurchaseCancelButton;
    [SerializeField] private Button trapPurchaseConfirmButton;
    [SerializeField] private GameObject characterEntry;
    [SerializeField] private Button characterButton;
    [SerializeField] private TextMeshProUGUI characterEntryName;
    [SerializeField] private GameObject characterPanel;
    [SerializeField] private Button characterConfirmButton;
    [SerializeField] private Button characterBackButton;
    [SerializeField] private Transform characterListContainer;
    private readonly List<(string CharacterId, Button Button, Image Accent, GameObject Badge, TextMeshProUGUI BadgeLabel)> characterCards = new();
    private Action<string> requestCharacterSelect;
    private bool characterCardsBuilt;
    private readonly List<(string TrapId, string BranchId, Image Icon, GameObject LockedBadge)> codexBranches = new();
    private readonly List<(string TrapId, string BranchId, Button Button, TextMeshProUGUI Label)> shopBranches = new();
    private Action<string, TrapUpgradeCatalog.Branch> requestTrapPurchase;
    private GameObject selectionBeforeTrapPurchase;
    private bool shopEntriesBuilt;
    private readonly List<Button> mapButtons = new List<Button>();
    private bool initialized;

    public event Action<int> MapSelectionRequested;

    public static GameStartMenuView CreateFallback()
    {
        Debug.LogWarning("GameStartMenu prefab missing; using the generated-layout fallback without artwork.");
        return BuildLayout(new GameObject("Game Start Menu Fallback", typeof(RectTransform)), LoadRuntimeBackground());
    }

    public static GameStartMenuView BuildLayout(GameObject root, Sprite background)
    {
        root.name = "Game Start Menu";
        Canvas canvas = Add<Canvas>(root);
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        CanvasScaler scaler = Add<CanvasScaler>(root);
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        Add<GraphicRaycaster>(root);
        GameStartMenuView view = Add<GameStartMenuView>(root);

        Image bg = Image(root.transform, "Tactical Backdrop", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, background, Color.white);
        view.backdrop = bg;
        bg.preserveAspect = false;
        view.darkening = Image(root.transform, "Darkening", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, null, new Color(.005f, .015f, .028f, .44f));
        view.darkening.raycastTarget = true;
        if (background != null)
        {
            AspectRatioFitter crop = bg.gameObject.AddComponent<AspectRatioFitter>();
            crop.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            crop.aspectRatio = background.rect.width / background.rect.height;
        }
        view.masthead = BuildMasthead(root.transform, out view.pageLabel);

        view.mainPanel = PanelObject(root.transform, "Main Panel");
        BuildMain(view, view.mainPanel.transform);
        view.settingsPanel = PanelObject(root.transform, "Settings Panel");
        BuildSettings(view, view.settingsPanel.transform);
        view.mapPanel = PanelObject(root.transform, "Map Panel");
        BuildMapSelection(view, view.mapPanel.transform);
        BuildStrategicResources(view, root.transform);
        BuildCharacterEntry(view, root.transform);
        view.characterPanel = PanelObject(root.transform, "Character Panel");
        BuildCharacterSelection(view, view.characterPanel.transform);
        view.statisticsPanel = PanelObject(root.transform, "Statistics Panel");
        BuildStatistics(view, view.statisticsPanel.transform);
        view.loadoutPanel = PanelObject(root.transform, "Weapon Loadout Panel");
        BuildWeaponLoadout(view, view.loadoutPanel.transform);
        view.trapCodexPanel = PanelObject(root.transform, "Trap Codex Panel");
        BuildTrapCodex(view, view.trapCodexPanel.transform);
        view.BuildTrapShop();
        view.BuildTrapPurchaseConfirmation();
        view.loadoutPanel.SetActive(false);
        view.trapCodexPanel.SetActive(false);
        view.settingsPanel.SetActive(false);
        view.mapPanel.SetActive(false);
        view.statisticsPanel.SetActive(false);
        view.characterPanel.SetActive(false);
        return view;
    }

    public void Initialize(GameStartMenu owner)
    {
        if (primaryButton == null || mapPanel == null || pageLabel == null || statisticsButton == null
            || loadoutPanel == null || weaponPortraits == null || weaponPortraits.Length != PlayerWeaponLoadout.SlotCount
            || trapCodexPanel == null || trapCodexButton == null || trapCodexBackButton == null
            || trapCodexListPanel == null || trapCodexMainGrid == null || trapCodexDetailPagesRoot == null
            || characterPanel == null || characterEntry == null || characterButton == null
            || characterEntryName == null || characterConfirmButton == null || characterBackButton == null
            || characterListContainer == null)
        {
            foreach (Transform child in transform)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            BuildLayout(gameObject, backdrop != null ? backdrop.sprite : LoadRuntimeBackground());
        }
        if (trapShopPanel == null) BuildTrapShop();
        if (trapPurchaseOverlay == null) BuildTrapPurchaseConfirmation();

        EnsureEventSystem();
        TMP_FontAsset font = LoadMenuFont();
        if (font != null)
            foreach (TextMeshProUGUI label in GetComponentsInChildren<TextMeshProUGUI>(true))
                label.font = font;
        if (initialized) return;
        initialized = true;
        primaryButton.onClick.AddListener(owner.BeginOrResume);
        settingsButton.onClick.AddListener(owner.OpenSettings);
        quitButton.onClick.AddListener(owner.QuitGame);
        backButton.onClick.AddListener(owner.CloseSettings);
        mapBackButton.onClick.AddListener(owner.CloseMapSelection);
        statisticsButton.onClick.AddListener(owner.OpenStatistics);
        statisticsBackButton.onClick.AddListener(owner.CloseStatistics);
        loadoutButton.onClick.AddListener(owner.OpenWeaponLoadout);
        loadoutBackButton.onClick.AddListener(owner.CloseWeaponLoadout);
        trapCodexButton.onClick.AddListener(owner.OpenTrapCodex);
        trapCodexBackButton.onClick.AddListener(owner.CloseTrapCodex);
        trapShopButton.onClick.AddListener(owner.OpenTrapShop);
        trapShopBackButton.onClick.AddListener(owner.CloseTrapShop);
        characterButton.onClick.AddListener(owner.OpenCharacterSelection);
        characterConfirmButton.onClick.AddListener(owner.ConfirmCharacterSelection);
        characterBackButton.onClick.AddListener(owner.CloseCharacterSelection);
        requestCharacterSelect = owner.SelectCharacter;
        requestTrapPurchase = owner.RequestTrapBranchPurchase;
        trapPurchaseCancelButton.onClick.AddListener(owner.CancelTrapBranchPurchase);
        trapPurchaseConfirmButton.onClick.AddListener(owner.ConfirmTrapBranchPurchase);
        for (int i = 0; i < weaponNames.Length; i++)
        {
            int slot = i;
            previousWeapons[i].onClick.AddListener(() => owner.CycleWeapon(slot, -1));
            nextWeapons[i].onClick.AddListener(() => owner.CycleWeapon(slot, 1));
        }
        volumeSlider.onValueChanged.AddListener(owner.SetMasterVolume);
        volumeSlider.onValueChanged.AddListener(UpdateVolumeLabel);
        fullscreenToggle.onValueChanged.AddListener(owner.SetFullscreen);
        MapSelectionRequested += owner.SelectMap;
        InitializeMusic();
    }

    public void SetVisible(bool visible) => gameObject.SetActive(visible);

    public void ShowTrapCodexList()
    {
        EnsureTrapCodexEntries();
        foreach (var branch in codexBranches)
        {
            bool locked = !GameSaveSystem.IsTrapBranchUnlocked(branch.TrapId, branch.BranchId);
            branch.Icon.color = locked ? new Color(.47f, .52f, .56f) : Color.white;
            branch.LockedBadge.SetActive(locked);
        }
        trapCodexListPanel.SetActive(true);
        foreach (GameObject page in trapCodexDetailsPages)
            page.SetActive(false);
    }

    private void ShowTrapCodexDetails(int pageIndex)
    {
        trapCodexListPanel.SetActive(false);
        for (int i = 0; i < trapCodexDetailsPages.Length; i++)
            trapCodexDetailsPages[i].SetActive(i == pageIndex);
    }

    public void SetState(bool started, bool showSettings, float volume, bool fullscreen)
    {
        SetState(started, showSettings, false, volume, fullscreen, false, MapSceneCatalog.GetMaps());
    }

    public void SetState(bool started, bool showSettings, bool showMaps, float volume, bool fullscreen,
        bool loading, IReadOnlyList<MapSceneCatalog.Entry> maps, bool showStatistics = false, bool showLoadout = false,
        bool showTrapCodex = false, bool showTrapShop = false, bool showCharacters = false)
    {
        primaryLabel.text = started ? "继续游戏" : "开始游戏";
        primaryButton.interactable = !loading;
        settingsButton.interactable = !loading;
        quitButton.interactable = !loading;
        statisticsButton.gameObject.SetActive(!started);
        statisticsButton.interactable = !loading;
        loadoutButton.gameObject.SetActive(!started);
        loadoutButton.interactable = !loading;
        trapCodexButton.gameObject.SetActive(!started);
        trapCodexButton.interactable = !loading;
        trapShopButton.gameObject.SetActive(!started);
        trapShopButton.interactable = !loading;
        quitLabel.text = started ? PauseQuitLabel : "退出游戏";
        mainTitle.text = started ? PauseTitle : ColoredLobbyTitle;
        mainTitle.fontSize = started ? 69 : 80;
        mainDescription.text = started ? PauseDescription : "部署防御设施，守住边境前线。";
        mainFooter.text = loading ? MapLoadingMessage : PauseFooter;
        mainFooter.gameObject.SetActive(started);
        pageLabel.text = showMaps ? "大厅   /   地图选择" : showSettings ? "大厅   /   设置"
            : showStatistics ? "大厅   /   " + StatisticsTitle : showLoadout ? "大厅   /   " + LoadoutTitle
            : showTrapCodex ? "大厅   /   陷阱图鉴" : showTrapShop ? "大厅   /   " + TrapShopTitle
            : showCharacters ? "大厅   /   " + CharacterTitle : "作战大厅";
        settingsTitle.text = started ? PauseTitle + " · 设置" : "设置";
        settingsTitle.fontSize = started ? 46 : 65;
        backdrop.gameObject.SetActive(!started);
        masthead.SetActive(!started);
        darkening.color = new Color(.005f, .015f, .028f, started ? .28f : .14f);
        Color panelColor = new Color(Panel.r, Panel.g, Panel.b, started ? .72f : Panel.a);
        mainPanel.GetComponent<Image>().color = started ? panelColor : Color.clear;
        settingsPanel.GetComponent<Image>().color = panelColor;
        mainPanel.SetActive(!showSettings && !showMaps && !showStatistics && !showLoadout && !showTrapCodex && !showTrapShop && !showCharacters);
        settingsPanel.SetActive(showSettings);
        mapPanel.SetActive(showMaps);
        statisticsPanel.SetActive(showStatistics);
        loadoutPanel.SetActive(showLoadout);
        trapCodexPanel.SetActive(showTrapCodex);
        trapShopPanel.SetActive(showTrapShop);
        characterPanel.SetActive(showCharacters);
        if (showTrapShop) RefreshTrapShop();
        bool showResources = !started && mainPanel.activeSelf;
        strategicResourcesValue.transform.parent.gameObject.SetActive(showResources);
        characterEntry.SetActive(!started && mainPanel.activeSelf);
        characterEntryName.text = PlayableCharacterCatalog.Selected.DisplayName;
        volumeSlider.SetValueWithoutNotify(Mathf.Clamp01(volume));
        UpdateVolumeLabel(volume);
        fullscreenToggle.SetIsOnWithoutNotify(fullscreen);
        if (showResources || showStatistics)
        {
            GameSaveSystem.Statistics statistics = GameSaveSystem.Current;
            if (showResources)
                strategicResourcesValue.text = statistics.StrategicResources.ToString("N0");
            if (showStatistics)
            {
                double winRate = statistics.TotalGamesPlayed == 0 ? 0d
                    : (double)statistics.GamesWon / statistics.TotalGamesPlayed * 100d;
                statisticValues[0].text = statistics.TotalGamesPlayed.ToString("N0");
                statisticValues[1].text = statistics.GamesWon.ToString("N0");
                statisticValues[2].text = statistics.GamesLost.ToString("N0");
                statisticValues[3].text = $"{winRate:F1}%";
            }
        }
        if (showMaps) RefreshMaps(maps, loading);
        ShowMusicPanels(!started && !loading && (mainPanel.activeSelf || showMaps), showSettings);
    }

    private static GameObject BuildMasthead(Transform parent, out TextMeshProUGUI page)
    {
        Image bar = Image(parent, "Lobby Masthead", new Vector2(0, 1), Vector2.one,
            new Vector2(0, -98), Vector2.zero, null, Panel);
        for (int i = 0; i < 3; i++)
        {
            int x = 90 + i * 14;
            Image slash = Image(bar.transform, "Insignia", Vector2.zero, Vector2.zero,
                new Vector2(x, 35), new Vector2(x + 8, 63), null, Amber);
            slash.rectTransform.localRotation = Quaternion.Euler(0, 0, -25);
        }
        TextMeshProUGUI brand = Text(bar.transform, "ALPHA STRIKER", new Vector2(152, -96), new Vector2(-400, 0), 25, Color.white);
        brand.fontStyle = FontStyles.Bold;
        brand.characterSpacing = 5;
        page = Text(bar.transform, "作战大厅", new Vector2(600, -96), new Vector2(-88, 0), 23, Body, TextAlignmentOptions.Right);
        Image(bar.transform, "Hairline", Vector2.zero, Vector2.right, Vector2.zero, new Vector2(0, 1), null, ButtonColor);
        return bar.gameObject;
    }

    private static void BuildMain(GameStartMenuView view, Transform panel)
    {
        var series = Text(panel, "边 境 防 御 协 议", new Vector2(45, -119), new Vector2(-30, -77), 23, Amber);
        series.fontStyle = FontStyles.Bold;
        view.mainTitle = Text(panel, ColoredLobbyTitle, new Vector2(36, -275), new Vector2(300, -105), 80, Color.white);
        view.mainTitle.fontStyle = FontStyles.Bold;
        view.mainDescription = Text(panel, "部署防御设施，守住边境前线。", new Vector2(45, -337), new Vector2(-20, -275), 27, Body);
        view.primaryButton = Button(panel, "Primary Action", new Vector2(44, -397), "开始游戏", Amber, 502, true);
        view.primaryLabel = view.primaryButton.GetComponentInChildren<TextMeshProUGUI>();
        view.settingsButton = Button(panel, "Settings", new Vector2(44, -489), "设置", Body, 162);
        view.quitButton = Button(panel, "Quit", new Vector2(218, -489), "退出游戏", Body, 328);
        view.quitLabel = view.quitButton.GetComponentInChildren<TextMeshProUGUI>();
        view.loadoutButton = Button(panel, "Weapon Loadout", new Vector2(44, -563), LoadoutTitle, Cyan, 244);
        view.statisticsButton = Button(panel, "Statistics", new Vector2(300, -563), StatisticsTitle, Body, 246);
        view.trapCodexButton = Button(panel, "Trap Codex", new Vector2(44, -633), "陷阱图鉴", Body, 502);
        view.mainFooter = Footer(panel, PauseFooter);
        view.mainFooter.gameObject.SetActive(false);
    }

    private void UpdateVolumeLabel(float volume)
    {
        volumeValue.text = Mathf.RoundToInt(Mathf.Clamp01(volume) * 100) + "%";
    }

    private static void BuildWeaponLoadout(GameStartMenuView view, Transform panel)
    {
        panel.GetComponent<RectTransform>().sizeDelta = new Vector2(1030, 774);
        Text(panel, LoadoutTitle, new Vector2(40, -115), new Vector2(-40, -30), 65, Color.white).fontStyle = FontStyles.Bold;
        Text(panel, "选择两把不同的主武器", new Vector2(44, -158), new Vector2(-44, -115), 24, Body);
        int count = PlayerWeaponLoadout.SlotCount;
        view.weaponNames = new TextMeshProUGUI[count];
        view.weaponPortraits = new Image[count];
        view.previousWeapons = new Button[count];
        view.nextWeapons = new Button[count];
        for (int i = 0; i < count; i++)
        {
            float y = -180 - i * 143;
            Image(panel, "Slot Card", Vector2.up, Vector2.one, new Vector2(44, y - 132), new Vector2(-44, y), null, new Color32(39, 49, 54, 255));
            view.previousWeapons[i] = Button(panel, "Previous " + (i + 1), new Vector2(58, y - 35), "‹", Body, 66);
            view.weaponPortraits[i] = Image(panel, "Weapon Portrait " + (i + 1), Vector2.up, Vector2.up,
                new Vector2(140, y - 129), new Vector2(602, y - 3), null, Color.white);
            view.weaponPortraits[i].preserveAspect = true;
            view.weaponPortraits[i].enabled = false;
            Text(panel, (i + 1) + (i == 0 ? "  手枪" : "  主武器"), new Vector2(630, y - 56), new Vector2(-130, y - 18), 24, Cyan);
            view.weaponNames[i] = Text(panel, "—", new Vector2(630, y - 112), new Vector2(-130, y - 56), 36, Color.white);
            view.nextWeapons[i] = Button(panel, "Next " + (i + 1), new Vector2(906, y - 35), "›", Body, 66);
        }
        view.loadoutBackButton = Button(panel, "Loadout Back", new Vector2(44, -624), "返回大厅", Amber, 942, true);
        Footer(panel, "配置自动保存，开局时装备。");
    }

    public void ShowWeapons(PlayerWeaponLoadout loadout)
    {
        for (int i = 0; i < weaponNames.Length; i++)
        {
            string id = loadout?[i];
            weaponNames[i].text = id ?? "—";
            Image portrait = weaponPortraits[i];
            portrait.sprite = id == null ? null : Resources.Load<Sprite>(WeaponPortraitFolder + id);
            portrait.enabled = portrait.sprite != null;
            bool canChange = loadout?.NextOption(i, 1) != null;
            previousWeapons[i].interactable = canChange;
            nextWeapons[i].interactable = canChange;
        }
    }

    private static void BuildCharacterEntry(GameStartMenuView view, Transform parent)
    {
        GameObject entry = Obj(parent, "Character Entry");
        RectTransform rect = entry.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(1, 0);
        rect.pivot = new Vector2(1, 0);
        rect.anchoredPosition = new Vector2(-88, 42);
        rect.sizeDelta = new Vector2(340, 132);
        Image background = entry.AddComponent<Image>();
        background.color = Color.white;
        Button button = entry.AddComponent<Button>();
        button.targetGraphic = background;
        ColorBlock colors = button.colors;
        colors.normalColor = ButtonColor;
        colors.highlightedColor = new Color32(76, 96, 103, 255);
        colors.pressedColor = new Color32(65, 80, 84, 255);
        colors.selectedColor = colors.highlightedColor;
        colors.disabledColor = new Color32(100, 108, 110, 255);
        colors.fadeDuration = .10f;
        button.colors = colors;
        view.characterEntry = entry;
        view.characterButton = button;
        Image(entry.transform, "Accent", Vector2.up, Vector2.up, new Vector2(0, -4), new Vector2(76, 0), null, Cyan);
        Text(entry.transform, CharacterCurrentLabel, new Vector2(24, -44), new Vector2(-24, -14), 19, Body);
        view.characterEntryName = Text(entry.transform, PlayableCharacterCatalog.Selected.DisplayName,
            new Vector2(24, -86), new Vector2(-24, -44), 30, Amber);
        view.characterEntryName.gameObject.name = "Character Name";
        view.characterEntryName.fontStyle = FontStyles.Bold;
        view.characterEntryName.enableAutoSizing = true;
        view.characterEntryName.fontSizeMin = 18;
        view.characterEntryName.fontSizeMax = 30;
        view.characterEntryName.textWrappingMode = TextWrappingModes.NoWrap;
        Text(entry.transform, CharacterEntryHint, new Vector2(24, -116), new Vector2(-24, -88), 18, Cyan);
    }

    private static void BuildCharacterSelection(GameStartMenuView view, Transform panel)
    {
        panel.GetComponent<RectTransform>().sizeDelta = new Vector2(960, 760);
        Text(panel, CharacterTitle, new Vector2(40, -115), new Vector2(-40, -30), 65, Color.white).fontStyle = FontStyles.Bold;
        Text(panel, CharacterSubtitle, new Vector2(44, -158), new Vector2(-44, -115), 24, Body);
        GameObject viewport = Obj(panel, "Character Viewport");
        RectTransform viewportRect = viewport.GetComponent<RectTransform>();
        viewportRect.anchorMin = Vector2.up;
        viewportRect.anchorMax = Vector2.one;
        viewportRect.offsetMin = new Vector2(44, -560);
        viewportRect.offsetMax = new Vector2(-44, -186);
        viewport.AddComponent<Image>().color = Color.clear;
        viewport.AddComponent<RectMask2D>();
        ScrollRect scroll = viewport.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 56;
        GameObject list = Obj(viewport.transform, "Character List");
        RectTransform listRect = list.GetComponent<RectTransform>();
        listRect.anchorMin = Vector2.up;
        listRect.anchorMax = Vector2.one;
        listRect.pivot = new Vector2(.5f, 1);
        listRect.sizeDelta = Vector2.zero;
        scroll.content = listRect;
        scroll.viewport = viewportRect;
        list.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        VerticalLayoutGroup layout = list.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 12f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        view.characterListContainer = list.transform;
        view.characterConfirmButton = Button(panel, "Confirm Character", new Vector2(44, -608), CharacterConfirmLabel, Amber, 430, true);
        view.characterBackButton = Button(panel, "Character Back", new Vector2(490, -615), CharacterBackLabel, Body, 426);
        Footer(panel, CharacterFooterText);
    }

    private void EnsureCharacterCards()
    {
        if (characterCardsBuilt) return;
        characterCardsBuilt = true;
        foreach (PlayableCharacterDefinition character in PlayableCharacterCatalog.Implemented)
        {
            string id = character.Id;
            GameObject card = Obj(characterListContainer, "Character Option " + id);
            Image background = card.AddComponent<Image>();
            background.color = Color.white;
            Button button = card.AddComponent<Button>();
            button.targetGraphic = background;
            ColorBlock colors = button.colors;
            colors.normalColor = ButtonColor;
            colors.highlightedColor = new Color32(70, 92, 99, 255);
            colors.pressedColor = Panel;
            colors.selectedColor = colors.highlightedColor;
            colors.disabledColor = new Color32(100, 108, 110, 255);
            colors.fadeDuration = .10f;
            button.colors = colors;
            card.AddComponent<LayoutElement>().preferredHeight = 112f;
            Image accent = Image(card.transform, "Accent", new Vector2(0, 0), new Vector2(0, 1),
                new Vector2(0, 0), new Vector2(6, 0), null, Cyan);
            TextMeshProUGUI name = Text(card.transform, character.DisplayName, new Vector2(26, -44), new Vector2(-180, -10), 32, Color.white);
            name.fontStyle = FontStyles.Bold;
            name.enableAutoSizing = true;
            name.fontSizeMin = 20;
            name.fontSizeMax = 32;
            name.textWrappingMode = TextWrappingModes.NoWrap;
            Text(card.transform, character.RoleName, new Vector2(26, -76), new Vector2(-180, -46), 20, Cyan);
            TextMeshProUGUI description = Text(card.transform, character.Description, new Vector2(26, -106), new Vector2(-180, -80), 18, Body);
            description.enableAutoSizing = true;
            description.fontSizeMin = 14;
            description.fontSizeMax = 18;
            description.textWrappingMode = TextWrappingModes.NoWrap;
            Image badge = Image(card.transform, "Character Badge", new Vector2(1, .5f), new Vector2(1, .5f),
                new Vector2(-164, -19), new Vector2(-20, 19), null, Amber);
            TextMeshProUGUI badgeLabel = Text(badge.transform, CharacterCurrentLabel, Vector2.zero, Vector2.zero,
                20, Panel, TextAlignmentOptions.Center, Vector2.zero, Vector2.one);
            badgeLabel.gameObject.name = "Badge Label";
            badgeLabel.fontStyle = FontStyles.Bold;
            button.onClick.AddListener(() => requestCharacterSelect?.Invoke(id));
            characterCards.Add((id, button, accent, badge.gameObject, badgeLabel));
        }
    }

    public void ShowCharacters(PlayableCharacterDefinition current, string pendingId)
    {
        if (characterListContainer == null) return;
        EnsureCharacterCards();
        string currentId = current != null ? current.Id : PlayableCharacterCatalog.DefaultCharacterId;
        string shownPending = string.IsNullOrEmpty(pendingId) ? currentId : pendingId;
        foreach (var card in characterCards)
        {
            bool isCurrent = card.CharacterId == currentId;
            bool isPending = card.CharacterId == shownPending;
            bool pendingOnly = isPending && !isCurrent;
            card.Badge.SetActive(isPending || isCurrent);
            card.BadgeLabel.text = pendingOnly ? CharacterPendingLabel : CharacterCurrentLabel;
            Image badgeBackground = card.Badge.GetComponent<Image>();
            if (badgeBackground != null) badgeBackground.color = pendingOnly ? Cyan : Amber;
            card.BadgeLabel.color = Panel;
            card.Accent.color = isPending ? Amber : Cyan;
            card.Button.interactable = true;
        }
    }

    private static void BuildSettings(GameStartMenuView view, Transform panel)
    {
        view.settingsTitle = Text(panel, "设置", new Vector2(40, -140), new Vector2(-40, -38), 65, Color.white);
        view.settingsTitle.fontStyle = FontStyles.Bold;
        Image(panel, "Rule", new Vector2(0, 1), Vector2.one, new Vector2(44, -174), new Vector2(-44, -172), null, ButtonColor);
        Text(panel, "主音量", new Vector2(44, -261), new Vector2(-150, -204), 28, Body);
        view.volumeValue = Text(panel, "100%", new Vector2(320, -261), new Vector2(-44, -204), 31, Amber, TextAlignmentOptions.Right);
        view.volumeSlider = Slider(panel, new Vector2(44, -281));
        view.fullscreenToggle = Toggle(panel, new Vector2(44, -375), "全屏模式");
        view.backButton = Button(panel, "Back", new Vector2(44, -507), "返回", Amber, 502, true);
        Footer(panel, "变更会立即生效");
    }

    private static void BuildStrategicResources(GameStartMenuView view, Transform parent)
    {
        Transform card = Image(parent, "Strategic Resources", Vector2.zero, Vector2.zero,
            new Vector2(88, 42), new Vector2(356, 174), null, Panel).transform;
        Image(card, "Accent", Vector2.up, Vector2.up, new Vector2(0, -4), new Vector2(68, 0), null, Amber);
        Text(card, "战略资源", new Vector2(24, -58), new Vector2(-24, -22), 23, Body);
        view.strategicResourcesValue = BuildStatValue(card, "0", new Vector2(24, -112), new Vector2(-24, -58), Amber);
    }

    private static void BuildStatistics(GameStartMenuView view, Transform panel)
    {
        Text(panel, StatisticsTitle, new Vector2(40, -140), new Vector2(-40, -38), 65, Color.white).fontStyle = FontStyles.Bold;
        Image(panel, "Rule", Vector2.up, Vector2.one, new Vector2(44, -174), new Vector2(-44, -172), null, ButtonColor);
        string[] labels = { "已完成局数", "胜场", "败场", "胜率" };
        view.statisticValues = new TextMeshProUGUI[labels.Length];
        for (int i = 0; i < labels.Length; i++)
        {
            float x = 44 + i % 2 * 256;
            float y = -210 - i / 2 * 134;
            Transform card = Image(panel, labels[i], Vector2.up, Vector2.up, new Vector2(x, y - 118),
                new Vector2(x + 246, y), null, ButtonColor).transform;
            Text(card, labels[i], new Vector2(20, -53), new Vector2(-20, -18), 23, Body);
            view.statisticValues[i] = BuildStatValue(card, i == 3 ? "0.0%" : "0",
                new Vector2(20, -104), new Vector2(-20, -53), Color.white);
        }
        view.statisticsBackButton = Button(panel, "Statistics Back", new Vector2(44, -507), "返回", Amber, 502, true);
    }

    private static void BuildTrapCodex(GameStartMenuView view, Transform panel)
    {
        panel.GetComponent<RectTransform>().sizeDelta = new Vector2(1500, 850);
        view.trapCodexListPanel = Obj(panel, "Trap Codex Main List");
        StretchToParent(view.trapCodexListPanel.GetComponent<RectTransform>());
        Text(view.trapCodexListPanel.transform, "陷阱图鉴", new Vector2(40, -106), new Vector2(-40, -28), 56, Color.white)
            .fontStyle = FontStyles.Bold;
        BuildCodexGrid(view.trapCodexListPanel.transform, "Trap Codex Main Grid", out view.trapCodexMainGrid);
        GameObject detailPagesRoot = Obj(panel, "Trap Codex Detail Pages");
        StretchToParent(detailPagesRoot.GetComponent<RectTransform>());
        view.trapCodexDetailPagesRoot = detailPagesRoot.transform;
        view.trapCodexBackButton = Button(panel, "Trap Codex Back", new Vector2(40, -770), "返回大厅", Amber, 220);
    }

    private void EnsureTrapCodexEntries()
    {
        if (trapCodexDetailsPages != null) return;

        List<TrapDefinition> definitions = LoadTrapCodexDefinitions();
        TrapUpgradeCatalog catalog = Resources.Load<TrapUpgradeCatalog>(TrapUpgradeCatalog.ResourcePath);
        HashSet<string> branchIds = GetAvailableCodexBranchIds(catalog);
        definitions.RemoveAll(definition => branchIds.Contains(definition.TrapId));
        trapCodexDetailsPages = new GameObject[definitions.Count];
        for (int i = 0; i < definitions.Count; i++)
        {
            TrapDefinition definition = definitions[i];
            int page = i;
            BuildTrapCard(trapCodexMainGrid, definition, clickable: true).GetComponent<Button>()
                .onClick.AddListener(() => ShowTrapCodexDetails(page));
            GameObject details = Obj(trapCodexDetailPagesRoot, "Trap Codex Details " + definition.TrapId);
            StretchToParent(details.GetComponent<RectTransform>());
            trapCodexDetailsPages[i] = details;
            Text(details.transform, definition.DisplayName, new Vector2(40, -106), new Vector2(-40, -28), 56, Color.white)
                .fontStyle = FontStyles.Bold;
            BuildCodexGrid(details.transform, "Trap Codex Entries " + definition.TrapId, out Transform entryGrid);
            BuildTrapCard(entryGrid, definition);
            if (catalog != null)
                foreach (TrapUpgradeCatalog.Branch branch in catalog.GetBranches(definition.TrapId))
                {
                    if (!TrapUpgradeRuntime.IsImplementedBranch(definition.TrapId, branch)) continue;
                    Transform card = BuildTrapCard(entryGrid, definition, branch);
                    Image badge = Image(card, "Branch Locked Badge", Vector2.up, Vector2.up,
                        new Vector2(60, -150), new Vector2(204, -116), null, Panel);
                    Text(badge.transform, TrapBranchLockedLabel, Vector2.zero, Vector2.zero, 20, Amber,
                        TextAlignmentOptions.Center, Vector2.zero, Vector2.one);
                    codexBranches.Add((definition.TrapId, branch.branchId, card.Find("Trap Icon").GetComponent<Image>(), badge.gameObject));
                }
            Button(details.transform, "Trap Codex Back To List", new Vector2(300, -770), "返回主陷阱", Amber, 220)
                .onClick.AddListener(ShowTrapCodexList);
            details.SetActive(false);
        }
    }

    private static void StretchToParent(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void BuildCodexGrid(Transform parent, string name, out Transform gridTransform, float cardHeight = 218)
    {
        GameObject viewport = Obj(parent, "Trap Codex Viewport");
        RectTransform viewportRect = viewport.GetComponent<RectTransform>();
        viewportRect.anchorMin = Vector2.up;
        viewportRect.anchorMax = Vector2.one;
        viewportRect.offsetMin = new Vector2(40, -742);
        viewportRect.offsetMax = new Vector2(-40, -132);
        viewport.AddComponent<Image>().color = Color.clear;
        viewport.AddComponent<RectMask2D>();
        ScrollRect scroll = viewport.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 64;
        GameObject grid = Obj(viewport.transform, name);
        RectTransform gridRect = grid.GetComponent<RectTransform>();
        gridRect.anchorMin = Vector2.up;
        gridRect.anchorMax = Vector2.one;
        gridRect.pivot = new Vector2(.5f, 1);
        gridRect.sizeDelta = Vector2.zero;
        scroll.content = gridRect;
        scroll.viewport = viewportRect;
        grid.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        GridLayoutGroup layout = grid.AddComponent<GridLayoutGroup>();
        layout.cellSize = new Vector2(264, cardHeight);
        layout.spacing = new Vector2(12, 12);
        layout.padding = new RectOffset(2, 2, 2, 2);
        layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        layout.constraintCount = 5;
        layout.childAlignment = TextAnchor.UpperCenter;
        gridTransform = grid.transform;
    }

    private static List<TrapDefinition> LoadTrapCodexDefinitions()
    {
        List<TrapDefinition> definitions = new List<TrapDefinition>(Resources.LoadAll<TrapDefinition>(string.Empty));
        definitions.RemoveAll(definition => definition == null || definition.Prefab == null);
        definitions.Sort((left, right) => string.Compare(left.DisplayName, right.DisplayName, StringComparison.Ordinal));
        HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
        definitions.RemoveAll(definition => string.IsNullOrWhiteSpace(definition.TrapId) || !seen.Add(definition.TrapId));
        return definitions;
    }

    private static HashSet<string> GetAvailableCodexBranchIds(TrapUpgradeCatalog catalog)
    {
        HashSet<string> branchIds = new HashSet<string>(StringComparer.Ordinal);
        if (catalog == null) return branchIds;
        foreach (TrapUpgradeCatalog.Entry entry in catalog.Entries)
            foreach (TrapUpgradeCatalog.Branch branch in entry.branches)
                if (TrapUpgradeRuntime.IsImplementedBranch(entry.trapId, branch))
                    branchIds.Add(branch.branchId);
        return branchIds;
    }

    private static Transform BuildTrapCard(Transform parent, TrapDefinition definition,
        TrapUpgradeCatalog.Branch branch = null, bool clickable = false)
    {
        string displayName = branch != null ? branch.displayName : definition.DisplayName;
        Sprite sprite = TrapDefinition.ResolveMenuIcon(definition, branch);
        GameObject card = Obj(parent, branch != null ? "Trap Branch Card " + branch.branchId : "Trap Card " + definition.TrapId);
        Image background = card.AddComponent<Image>();
        background.color = ButtonColor;
        if (clickable)
        {
            Button button = card.AddComponent<Button>();
            button.targetGraphic = background;
        }
        Image icon = Image(card.transform, "Trap Icon", Vector2.up, Vector2.up,
            new Vector2(18, -156), new Vector2(246, -14), sprite, Color.white);
        icon.preserveAspect = true;
        icon.enabled = sprite != null;
        Image(card.transform, "Icon Frame", Vector2.up, Vector2.up,
            new Vector2(16, -158), new Vector2(248, -12), null, new Color32(18, 25, 29, 255)).transform.SetAsFirstSibling();
        var label = Text(card.transform, displayName, new Vector2(14, -207), new Vector2(-14, -164),
            22, Color.white, TextAlignmentOptions.Center);
        label.enableAutoSizing = true;
        label.fontSizeMin = 15;
        label.fontSizeMax = 22;
        return card.transform;
    }

    private void BuildTrapShop()
    {
        trapCodexButton.GetComponent<RectTransform>().SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 244);
        trapShopButton = Button(mainPanel.transform, "Trap Shop", new Vector2(300, -633), TrapShopTitle, Cyan, 246);
        trapShopPanel = PanelObject(transform, "Trap Shop Panel");
        Transform panel = trapShopPanel.transform;
        panel.GetComponent<RectTransform>().sizeDelta = new Vector2(1500, 850);
        Text(panel, TrapShopTitle, new Vector2(40, -106), new Vector2(-360, -28), 56, Color.white).fontStyle = FontStyles.Bold;
        Text(panel, "战略资源", new Vector2(40, -63), new Vector2(-40, -27), 23, Body, TextAlignmentOptions.Right);
        trapShopBalance = BuildStatValue(panel, "0", new Vector2(650, -110), new Vector2(-40, -65), Amber);
        trapShopBalance.alignment = TextAlignmentOptions.Right;
        BuildCodexGrid(panel, "Trap Shop Grid", out trapShopGrid, 316);
        trapShopEmptyLabel = Text(panel, "暂无可购买的四级分支", new Vector2(40, -224), new Vector2(-40, -136), 28, Body,
            TextAlignmentOptions.Center);
        trapShopBackButton = Button(panel, "Trap Shop Back", new Vector2(40, -770), "返回大厅", Amber, 220);
        trapShopPanel.SetActive(false);
    }

    private void RefreshTrapShop()
    {
        if (!shopEntriesBuilt)
        {
            shopEntriesBuilt = true;
            TrapUpgradeCatalog catalog = Resources.Load<TrapUpgradeCatalog>(TrapUpgradeCatalog.ResourcePath);
            if (catalog != null)
                foreach (TrapDefinition definition in LoadTrapCodexDefinitions())
                    foreach (TrapUpgradeCatalog.Branch branch in catalog.GetBranches(definition.TrapId))
                    {
                        if (!TrapUpgradeRuntime.IsImplementedBranch(definition.TrapId, branch)) continue;
                        Transform card = BuildTrapCard(trapShopGrid, definition, branch);
                        Text(card, definition.DisplayName, new Vector2(14, -231), new Vector2(-14, -205),
                            17, Body, TextAlignmentOptions.Center);
                        Button buy = Button(card, "Purchase Branch", new Vector2(16, -239), string.Empty, Amber, 232);
                        ColorBlock colors = buy.colors;
                        colors.normalColor = new Color32(32, 43, 50, 255);
                        colors.disabledColor = new Color32(39, 49, 55, 255);
                        buy.colors = colors;
                        TextMeshProUGUI label = buy.GetComponentInChildren<TextMeshProUGUI>();
                        label.alignment = TextAlignmentOptions.Center;
                        label.fontSize = 21;
                        buy.onClick.AddListener(() => requestTrapPurchase?.Invoke(definition.TrapId, branch));
                        shopBranches.Add((definition.TrapId, branch.branchId, buy, label));
                    }
            trapShopEmptyLabel.gameObject.SetActive(shopBranches.Count == 0);
        }

        long balance = GameSaveSystem.Current.StrategicResources;
        trapShopBalance.text = balance.ToString("N0");
        bool affordable = balance >= GameSaveSystem.TrapBranchPrice;
        foreach (var item in shopBranches)
        {
            bool unlocked = GameSaveSystem.IsTrapBranchUnlocked(item.TrapId, item.BranchId);
            item.Button.interactable = !unlocked && affordable;
            item.Label.text = unlocked ? TrapBranchUnlockedLabel
                : $"{(affordable ? "购买" : "资源不足")} · {GameSaveSystem.TrapBranchPrice:N0}";
            item.Label.color = unlocked ? Cyan : affordable ? Amber : Body;
        }
    }

    private void BuildTrapPurchaseConfirmation()
    {
        trapShopInput = Add<CanvasGroup>(trapShopPanel);
        Image overlay = Image(transform, "Trap Purchase Confirmation", Vector2.zero, Vector2.one,
            Vector2.zero, Vector2.zero, null, new Color(.01f, .025f, .035f, .76f));
        overlay.raycastTarget = true;
        trapPurchaseOverlay = overlay.gameObject;

        Transform dialog = Image(overlay.transform, "Dialog", new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(-342, -170), new Vector2(342, 170), null, new Color32(18, 25, 29, 255)).transform;
        Image(dialog, "Accent", Vector2.up, Vector2.up, new Vector2(0, -4), new Vector2(92, 0), null, Amber);
        Text(dialog, "确认购买", new Vector2(40, -96), new Vector2(-40, -26), 42, Color.white).fontStyle = FontStyles.Bold;
        trapPurchasePrompt = Text(dialog, string.Empty, new Vector2(40, -215), new Vector2(-40, -100), 30, Body);
        trapPurchasePrompt.gameObject.name = "Purchase Prompt";
        trapPurchasePrompt.enableAutoSizing = true;
        trapPurchasePrompt.fontSizeMin = 22;
        trapPurchasePrompt.fontSizeMax = 30;
        trapPurchaseCancelButton = Button(dialog, "Cancel Purchase", new Vector2(40, -232), "取消", Body, 288);
        trapPurchaseCancelButton.GetComponent<RectTransform>().SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 76);
        trapPurchaseConfirmButton = Button(dialog, "Confirm Purchase", new Vector2(344, -232), "确定", Amber, 300, true);
        trapPurchaseCancelButton.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = trapPurchaseConfirmButton };
        trapPurchaseConfirmButton.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = trapPurchaseCancelButton };
        trapPurchaseOverlay.SetActive(false);
    }

    public void ShowTrapPurchaseConfirmation(string branchName)
    {
        EventSystem eventSystem = EventSystem.current;
        selectionBeforeTrapPurchase = eventSystem != null ? eventSystem.currentSelectedGameObject : null;
        trapPurchasePrompt.text = string.Format(TrapPurchaseQuestion, GameSaveSystem.TrapBranchPrice, branchName);
        trapShopInput.interactable = false;
        trapShopInput.blocksRaycasts = false;
        trapPurchaseOverlay.SetActive(true);
        if (eventSystem != null) eventSystem.SetSelectedGameObject(trapPurchaseCancelButton.gameObject);
    }

    public void HideTrapPurchaseConfirmation()
    {
        if (!trapPurchaseOverlay.activeSelf) return;
        trapPurchaseOverlay.SetActive(false);
        trapShopInput.interactable = true;
        trapShopInput.blocksRaycasts = true;
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem != null && trapShopPanel.activeInHierarchy)
        {
            Selectable selected = selectionBeforeTrapPurchase != null ? selectionBeforeTrapPurchase.GetComponent<Selectable>() : null;
            eventSystem.SetSelectedGameObject(selected != null && selected.IsActive() && selected.IsInteractable()
                ? selected.gameObject : trapShopBackButton.gameObject);
        }
        selectionBeforeTrapPurchase = null;
    }

    private static TextMeshProUGUI BuildStatValue(Transform parent, string value, Vector2 bottomLeft, Vector2 topRight, Color color)
    {
        TextMeshProUGUI label = Text(parent, value, bottomLeft, topRight, 46, color);
        label.enableAutoSizing = true;
        label.fontSizeMin = 16;
        label.fontSizeMax = 46;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        return label;
    }

    private static void BuildMapSelection(GameStartMenuView view, Transform panel)
    {
        panel.GetComponent<RectTransform>().sizeDelta = new Vector2(990, 690);
        Text(panel, "地图选择", new Vector2(40, -140), new Vector2(-40, -38), 65, Color.white).fontStyle = FontStyles.Bold;
        view.mapStatusLabel = Text(panel, MapPrompt, new Vector2(44, -196), new Vector2(-44, -143), 24, Body);
        GameObject viewport = Obj(panel, "Map Viewport");
        RectTransform viewportRect = viewport.GetComponent<RectTransform>();
        viewportRect.anchorMin = Vector2.up;
        viewportRect.anchorMax = Vector2.one;
        viewportRect.offsetMin = new Vector2(44, -554);
        viewportRect.offsetMax = new Vector2(-44, -226);
        viewport.AddComponent<Image>().color = Color.clear;
        viewport.AddComponent<RectMask2D>();
        ScrollRect scroll = viewport.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 56;
        GameObject list = Obj(viewport.transform, "Map List");
        RectTransform listRect = list.GetComponent<RectTransform>();
        listRect.anchorMin = Vector2.up;
        listRect.anchorMax = Vector2.one;
        listRect.pivot = new Vector2(.5f, 1);
        listRect.sizeDelta = Vector2.zero;
        scroll.content = listRect;
        scroll.viewport = viewportRect;
        list.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        VerticalLayoutGroup layout = list.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 10f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        view.mapListContainer = list.transform;
        view.mapBackButton = Button(panel, "Map Back", new Vector2(44, -582), "返回", Body, 210);
    }

    private void RefreshMaps(IReadOnlyList<MapSceneCatalog.Entry> maps, bool loading)
    {
        for (int i = 0; i < mapButtons.Count; i++)
            if (mapButtons[i] != null)
            {
                mapButtons[i].gameObject.SetActive(false);
                if (Application.isPlaying) Destroy(mapButtons[i].gameObject);
                else DestroyImmediate(mapButtons[i].gameObject);
            }
        mapButtons.Clear();

        mapBackButton.interactable = !loading;
        mapStatusLabel.text = loading ? MapLoadingMessage : MapPrompt;
        if (maps == null || maps.Count == 0)
        {
            mapStatusLabel.text = EmptyMapMessage;
            return;
        }

        for (int i = 0; i < maps.Count; i++)
        {
            MapSceneCatalog.Entry entry = maps[i];
            Button button = MapButton(mapListContainer, entry, loading);
            button.name = "Map Option " + entry.BuildIndex;
            int buildIndex = entry.BuildIndex;
            button.onClick.AddListener(() => MapSelectionRequested?.Invoke(buildIndex));
            mapButtons.Add(button);
        }
    }

    private static Button MapButton(Transform parent, MapSceneCatalog.Entry entry, bool loading)
    {
        GameObject go = Obj(parent, "Map Option");
        Image image = go.AddComponent<Image>();
        image.color = Color.white;
        Button button = go.AddComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.normalColor = ButtonColor;
        colors.highlightedColor = new Color32(74, 94, 101, 255);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = Panel;
        colors.disabledColor = Panel;
        button.colors = colors;
        button.interactable = !loading;
        LayoutElement element = go.AddComponent<LayoutElement>();
        bool factory = entry.Path == MapSceneCatalog.ThunderFactoryPath;
        element.preferredHeight = factory ? 221f : 110f;
        Image(go.transform, "Map Accent", Vector2.zero, Vector2.up, Vector2.zero, new Vector2(5, 0), null, Amber);
        float textEnd = factory ? .49f : 1f;
        var title = Text(go.transform, entry.DisplayName, new Vector2(28, 0), new Vector2(-18, factory ? 47 : 0),
            38, Color.white, TextAlignmentOptions.Left, Vector2.zero, new Vector2(textEnd, 1));
        title.enableAutoSizing = true;
        title.fontSizeMin = 18;
        title.fontSizeMax = 38;
        title.fontStyle = FontStyles.Bold;
        if (factory)
        {
            Text(go.transform, "双层设施  /  地空防守", new Vector2(28, 43), new Vector2(-8, 92), 21,
                Cyan, TextAlignmentOptions.Left, Vector2.zero, new Vector2(textEnd, 0));
            var art = Obj(go.transform, "Facility Plan").AddComponent<RawImage>();
            art.texture = Resources.Load<Texture2D>("UI/ThunderFactoryPlan");
            art.raycastTarget = false;
            art.rectTransform.anchorMin = new Vector2(.5f, 0);
            art.rectTransform.anchorMax = Vector2.one;
            art.rectTransform.offsetMin = Vector2.zero;
            art.rectTransform.offsetMax = Vector2.zero;
        }
        return button;
    }

    private static GameObject PanelObject(Transform parent, string name)
    {
        GameObject panel = Obj(parent, name);
        RectTransform r = panel.GetComponent<RectTransform>();
        r.anchorMin = r.anchorMax = new Vector2(0, .5f);
        r.pivot = new Vector2(0, .5f);
        r.anchoredPosition = new Vector2(44, 4);
        r.sizeDelta = new Vector2(590, 690);
        panel.AddComponent<Image>().color = Panel;
        return panel;
    }

    private static Button Button(Transform parent, string name, Vector2 pos, string label, Color accent, float width = 502, bool primary = false)
    {
        GameObject go = Obj(parent, name);
        RectTransform r = go.GetComponent<RectTransform>();
        r.anchorMin = r.anchorMax = new Vector2(0, 1);
        r.pivot = new Vector2(0, 1);
        r.anchoredPosition = pos;
        r.sizeDelta = new Vector2(width, primary ? 76 : 62);
        Image image = go.AddComponent<Image>(); image.color = ButtonColor;
        Button button = go.AddComponent<Button>(); button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.highlightedColor = primary ? new Color32(255, 213, 118, 255) : new Color32(76, 96, 103, 255);
        colors.pressedColor = primary ? new Color32(233, 162, 54, 255) : new Color32(65, 80, 84, 255);
        colors.normalColor = primary ? Amber : ButtonColor;
        colors.selectedColor = colors.highlightedColor;
        colors.disabledColor = new Color32(100, 108, 110, 255);
        colors.fadeDuration = .10f;
        image.color = Color.white;
        button.colors = colors;
        var caption = Text(go.transform, label, new Vector2(24, 0), new Vector2(-18, 0), primary ? 32 : 24,
            primary ? Panel : accent, TextAlignmentOptions.Left, Vector2.zero);
        if (primary)
        {
            caption.fontStyle = FontStyles.Bold;
            Text(go.transform, "›", new Vector2(0, 0), new Vector2(-24, 4), 49, Panel, TextAlignmentOptions.Right, Vector2.zero);
        }
        return button;
    }

    private static Slider Slider(Transform parent, Vector2 pos)
    {
        GameObject root = Obj(parent, "Master Volume");
        RectTransform r = root.GetComponent<RectTransform>();
        r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0, 1); r.anchoredPosition = pos; r.sizeDelta = new Vector2(502, 40);
        Slider slider = root.AddComponent<Slider>(); slider.minValue = 0; slider.maxValue = 1; slider.value = 1;
        Image sliderBackground = Image(root.transform, "Background", new Vector2(0, .5f), new Vector2(1, .5f), new Vector2(0, -4), new Vector2(0, 4), null, new Color(.01f, .03f, .05f, .95f));
        sliderBackground.raycastTarget = true;
        GameObject fillArea = Obj(root.transform, "Fill Area");
        RectTransform fr = fillArea.GetComponent<RectTransform>(); fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.one; fr.offsetMin = new Vector2(10, 0); fr.offsetMax = new Vector2(-10, 0);
        slider.fillRect = Image(fillArea.transform, "Fill", Vector2.zero, Vector2.one, new Vector2(0, 16), new Vector2(0, -16), null, Amber).rectTransform;
        GameObject handleArea = Obj(root.transform, "Handle Slide Area");
        RectTransform hr = handleArea.GetComponent<RectTransform>(); hr.anchorMin = Vector2.zero; hr.anchorMax = Vector2.one; hr.offsetMin = new Vector2(10, 0); hr.offsetMax = new Vector2(-10, 0);
        Image handle = Image(handleArea.transform, "Handle", new Vector2(.5f, 0), new Vector2(.5f, 1), new Vector2(-8, 4), new Vector2(8, -4), null, Color.white);
        handle.raycastTarget = true;
        slider.handleRect = handle.rectTransform; slider.targetGraphic = handle;
        return slider;
    }

    private static Toggle Toggle(Transform parent, Vector2 pos, string label)
    {
        GameObject root = Obj(parent, "Fullscreen");
        RectTransform r = root.GetComponent<RectTransform>();
        r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0, 1); r.anchoredPosition = pos; r.sizeDelta = new Vector2(502, 46);
        Toggle toggle = root.AddComponent<Toggle>();
        Image clickArea = root.AddComponent<Image>();
        clickArea.color = Color.clear;
        Image box = Image(root.transform, "Box", new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0, -15), new Vector2(30, 15), null, ButtonColor);
        box.raycastTarget = true;
        toggle.targetGraphic = box;
        toggle.graphic = Image(box.transform, "Checkmark", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(-8, -8), new Vector2(8, 8), null, Cyan);
        Text(root.transform, label, new Vector2(48, 0), Vector2.zero, 24, Body, TextAlignmentOptions.Left, Vector2.zero);
        return toggle;
    }

    private static TextMeshProUGUI Footer(Transform panel, string content) => Text(panel, content, new Vector2(44, 18), new Vector2(-44, 50), 16, new Color(.55f, .72f, .78f, .95f), TextAlignmentOptions.Left, Vector2.zero, new Vector2(1, 0));

    private static Image Image(Transform p, string n, Vector2 amin, Vector2 amax, Vector2 omin, Vector2 omax, Sprite s, Color c)
    {
        GameObject go = Obj(p, n);
        RectTransform r = go.GetComponent<RectTransform>(); r.anchorMin = amin; r.anchorMax = amax; r.offsetMin = omin; r.offsetMax = omax;
        Image i = go.AddComponent<Image>(); i.sprite = s; i.color = c; i.raycastTarget = false; return i;
    }

    private static TextMeshProUGUI Text(Transform p, string text, Vector2 omin, Vector2 omax, float size, Color color,
        TextAlignmentOptions align = TextAlignmentOptions.Left, Vector2? amin = null, Vector2? amax = null)
    {
        GameObject go = Obj(p, "Text");
        RectTransform r = go.GetComponent<RectTransform>(); r.anchorMin = amin ?? new Vector2(0, 1); r.anchorMax = amax ?? new Vector2(1, 1); r.offsetMin = omin; r.offsetMax = omax;
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>(); t.font = LoadMenuFont(); t.text = text; t.fontSize = size; t.color = color; t.alignment = align; t.raycastTarget = false; return t;
    }

    private static TMP_FontAsset LoadMenuFont()
    {
        if (menuFont == null) menuFont = Resources.Load<TMP_FontAsset>(MenuFontResourcePath);
        if (menuFont != null) return menuFont;
        Debug.LogError("Missing Chinese menu font. Run the menu authoring tool to generate it.");
        return TMP_Settings.defaultFontAsset;
    }

    private static GameObject Obj(Transform parent, string name) { GameObject go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false); return go; }
    private static T Add<T>(GameObject go) where T : Component { T value = go.GetComponent<T>(); return value != null ? value : go.AddComponent<T>(); }
    private static Sprite LoadRuntimeBackground()
    {
        Texture2D texture = Resources.Load<Texture2D>("UI/MainMenuBackground");
        return texture == null ? null : Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f));
    }

    private static void EnsureEventSystem()
    {
        EventSystem system = FindAnyObjectByType<EventSystem>();
        if (system == null) system = new GameObject("EventSystem", typeof(EventSystem)).GetComponent<EventSystem>();
        if (system.GetComponent<InputSystemUIInputModule>() == null) system.gameObject.AddComponent<InputSystemUIInputModule>();
    }
}
