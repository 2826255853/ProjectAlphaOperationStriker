using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>Serialized Canvas view for TrapSelectionMenu; layout is authored in its prefab.</summary>
public sealed partial class TrapSelectionMenuView : MonoBehaviour
{
    private const int PageCapacity = 54;
    private const string SlotInstructions = "选择槽位后点选陷阱 · 放置时支付 · 槽位右上角 × 出售 · 卡片右下角 ↑ 升级 · N / Esc 关闭";
    [SerializeField] private TrapSelectionMenuCardView[] cards = Array.Empty<TrapSelectionMenuCardView>();
    [SerializeField] private Button[] slotButtons = Array.Empty<Button>();
    [SerializeField] private TextMeshProUGUI[] slotLabels = Array.Empty<TextMeshProUGUI>();
    [SerializeField] private Image[] slotHighlights = Array.Empty<Image>();
    [SerializeField] private Button[] filterButtons = Array.Empty<Button>();
    [SerializeField] private TextMeshProUGUI[] filterLabels = Array.Empty<TextMeshProUGUI>();
    [SerializeField] private TextMeshProUGUI balanceLabel;
    [SerializeField] private TextMeshProUGUI instructionLabel;
    [SerializeField] private Image detailIcon;
    [SerializeField] private TextMeshProUGUI detailFallbackIcon;
    [SerializeField] private TextMeshProUGUI detailName;
    [SerializeField] private TextMeshProUGUI detailMount;
    [SerializeField] private TextMeshProUGUI detailFootprint;
    [SerializeField] private TextMeshProUGUI detailCost;
    [SerializeField] private TextMeshProUGUI purchaseHint;
    [SerializeField] private Button clearButton;
    [SerializeField] private Button closeButton;
    [SerializeField] private Button previousPageButton;
    [SerializeField] private Button nextPageButton;
    [SerializeField] private TextMeshProUGUI pageLabel;
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private Color selectedFilterColor = new Color(.22f, .92f, 1f);
    [SerializeField] private Color idleFilterColor = new Color(.72f, .82f, .87f);
    private TrapSelectionMenu owner;
    private TrapDefinition hovered;
    private string previewHint;
    private bool initialized;
    private Button[] slotSaleButtons;
    private GameObject replacementModal;
    private GameObject focusBeforeReplacement;
    private TextMeshProUGUI replacementBody;
    private TextMeshProUGUI replacementFeedback;
    private Button cancelReplacementButton;

    internal bool DialogOpen => UpgradeDialogOpen || (replacementModal != null && replacementModal.activeSelf);

    public void Initialize(TrapSelectionMenu menu)
    {
        owner = menu;
        if (initialized) return;
        initialized = true;
        if (cards == null || cards.Length != PageCapacity)
            cards = GetComponentsInChildren<TrapSelectionMenuCardView>(true);
        for (int i = 0; i < cards.Length; i++)
            if (cards[i] != null)
            {
                cards[i].Configure(HandleTrapClick, HandleHover);
                cards[i].ConfigureUpgrade(OpenUpgrade);
            }
        InitializeUpgrades();
        EnsureSlotSaleButtons();
        for (int i = 0; i < slotButtons.Length; i++)
        {
            int slot = i;
            slotButtons[i].onClick.AddListener(() => owner.SelectSlot(slot));
            slotSaleButtons[i].onClick.AddListener(() => owner.SellSlot(slot));
        }
        for (int i = 0; i < filterButtons.Length; i++)
        {
            int filter = i;
            filterButtons[i].onClick.AddListener(() => owner.SelectFilter(filter));
        }
        if (closeButton != null) closeButton.onClick.AddListener(owner.CloseMenu);
        if (previousPageButton != null) previousPageButton.onClick.AddListener(() => owner.ChangePage(-1));
        if (nextPageButton != null) nextPageButton.onClick.AddListener(() => owner.ChangePage(1));
        EnsureEventSystem();
        Refresh();
    }

    public void SetVisible(bool visible)
    {
        if (!visible) CancelUpgrade();
        if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null) return;
        canvasGroup.alpha = visible ? 1f : 0f;
        canvasGroup.interactable = visible;
        canvasGroup.blocksRaycasts = visible;
    }

    public void Refresh()
    {
        if (owner == null) return;
        BindUpgradeService();
        IReadOnlyList<TrapDefinition> items = owner.VisibleTraps;
        int pageCount = Mathf.Max(1, Mathf.CeilToInt(items.Count / (float)PageCapacity));
        owner.ClampPage(pageCount);
        int start = owner.CurrentPage * PageCapacity;
        TrapPlacementController placement = owner.Placement;
        int selectedSlot = placement != null ? placement.SelectedSlot : 0;
        TrapDefinition current = placement != null ? placement.GetTrapSlot(selectedSlot) : null;
        for (int i = 0; i < cards.Length; i++)
        {
            TrapDefinition trap = start + i < items.Count ? items[start + i] : null;
            bool affordable = trap == null || owner.CanAfford(trap);
            int occupiedSlot = placement != null ? placement.FindOtherSlotWithTrap(selectedSlot, trap) : -1;
            string status = trap == null ? string.Empty
                : occupiedSlot >= 0 ? $"已在槽位 {occupiedSlot + 1}" : owner.StatusFor(trap);
            cards[i]?.SetCard(trap, TrapSaleService.IsSameTrapType(trap, current), affordable, status,
                upgradeService.GetMenuIcon(trap), canAssign: occupiedSlot < 0);
            int level = trap != null && TrapUpgradeCatalog.IsValidId(trap.TrapId)
                ? upgradeService.GetState(trap.TrapId).Level : 1;
            cards[i]?.SetUpgradeState(true, level);
        }
        for (int i = 0; i < slotButtons.Length; i++)
        {
            slotButtons[i].interactable = placement != null;
            SetSlotDisplay(i, placement != null ? placement.GetTrapSlot(i) : null, i == selectedSlot);
        }
        if (balanceLabel != null) balanceLabel.text = owner.BalanceText;
        if (instructionLabel != null)
            instructionLabel.text = placement == null
                ? "未检测到陷阱放置控制器，当前无法分配"
                : SlotInstructions;
        for (int i = 0; i < filterLabels.Length; i++)
            if (filterLabels[i] != null) filterLabels[i].color = owner.FilterIndex == i
                ? selectedFilterColor : idleFilterColor;
        if (pageLabel != null) pageLabel.text = $"{owner.CurrentPage + 1} / {pageCount}";
        if (previousPageButton != null) previousPageButton.interactable = owner.CurrentPage > 0;
        if (nextPageButton != null) nextPageButton.interactable = owner.CurrentPage + 1 < pageCount;
        ShowDetails(hovered != null ? hovered : current);
        RefreshUpgradeDialog();
    }

    public void ResetHoveredTrap() => hovered = null;

    private void EnsureSlotSaleButtons()
    {
        if (slotSaleButtons != null) return;
        if (clearButton != null) clearButton.gameObject.SetActive(false);

        slotSaleButtons = new Button[slotButtons.Length];
        Vector2 topRight = Vector2.one;
        for (int i = 0; i < slotButtons.Length; i++)
        {
            Button sale = TrapUpgradeMenuUI.Button(slotButtons[i].transform, "Sell Slot", instructionLabel,
                topRight, topRight, new Vector2(-6, -6), new Vector2(32, 32), "×", out TextMeshProUGUI label);
            sale.image.color = new Color(.34f, .13f, .12f);
            label.color = Color.white;
            sale.gameObject.SetActive(false);
            slotSaleButtons[i] = sale;
        }
    }

    private void SetSlotDisplay(int slot, TrapDefinition trap, bool selected)
    {
        bool occupied = trap != null;
        if (slot < slotLabels.Length && slotLabels[slot] != null)
        {
            TextMeshProUGUI label = slotLabels[slot];
            label.text = $"{TrapPlacementProjectionGunController.GetSlotKeyLabel(slot)}  ·  {(occupied ? trap.DisplayName : "空槽")}";
            label.margin = occupied ? new Vector4(36, 0, 36, 0) : Vector4.zero;
        }
        if (slot < slotHighlights.Length && slotHighlights[slot] != null) slotHighlights[slot].enabled = selected;
        slotSaleButtons[slot].gameObject.SetActive(occupied);
    }

    internal void ShowReplacementConfirmation(TrapDefinition current, TrapDefinition replacement, int count, long refund)
    {
        EnsureReplacementUI();
        string change = replacement != null ? $"更换为「{replacement.DisplayName}」" : "清空该槽位";
        replacementBody.text = $"已放置 {count} 个「{current.DisplayName}」。\n出售全部后将返还 {refund} 金币，并{change}。";
        replacementFeedback.text = string.Empty;
        if (replacementModal.activeSelf) return;

        EventSystem eventSystem = EventSystem.current;
        focusBeforeReplacement = eventSystem != null ? eventSystem.currentSelectedGameObject : null;
        replacementModal.SetActive(true);
        RefreshDialogBackground();
        eventSystem?.SetSelectedGameObject(cancelReplacementButton.gameObject);
    }

    internal void ShowReplacementFeedback(string message) => replacementFeedback.text = message;

    internal void HideReplacementConfirmation()
    {
        replacementModal.SetActive(false);
        RefreshDialogBackground();
        EventSystem.current?.SetSelectedGameObject(focusBeforeReplacement);
        focusBeforeReplacement = null;
    }

    private void EnsureReplacementUI()
    {
        if (replacementModal != null) return;
        RectTransform overlay = TrapUpgradeMenuUI.Rect(transform, "Replacement Modal", Vector2.zero,
            Vector2.zero, Vector2.zero, Vector2.zero);
        overlay.anchorMax = Vector2.one;
        overlay.offsetMin = overlay.offsetMax = Vector2.zero;
        overlay.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .78f);
        replacementModal = overlay.gameObject;
        replacementModal.SetActive(false);

        Vector2 center = new Vector2(.5f, .5f);
        RectTransform panel = TrapUpgradeMenuUI.Rect(overlay, "Confirmation", center, center,
            Vector2.zero, new Vector2(700, 310));
        panel.gameObject.AddComponent<Image>().color = TrapUpgradeMenuUI.Background;
        TrapUpgradeMenuUI.Label(panel, "Title", detailName, center, new Vector2(0, 110),
            new Vector2(636, 44), "出售已放置陷阱？", 27);
        replacementBody = TrapUpgradeMenuUI.Label(panel, "Sale Details", detailName, center,
            new Vector2(0, 32), new Vector2(636, 100), "", 21);
        replacementFeedback = TrapUpgradeMenuUI.Label(panel, "Result", instructionLabel, center,
            new Vector2(0, -50), new Vector2(636, 45), "", 18);
        Button confirm = TrapUpgradeMenuUI.Button(panel, "Confirm Sale", instructionLabel, new Vector2(1, 0),
            new Vector2(1, 0), new Vector2(-32, 25), new Vector2(290, 48), "出售并继续", out _);
        cancelReplacementButton = TrapUpgradeMenuUI.Button(panel, "Cancel Sale", instructionLabel, Vector2.zero,
            Vector2.zero, new Vector2(32, 25), new Vector2(290, 48), "取消", out _);
        confirm.image.color = new Color(.08f, .36f, .42f);
        cancelReplacementButton.image.color = new Color(.08f, .23f, .29f);
        confirm.onClick.AddListener(owner.ConfirmReplacement);
        cancelReplacementButton.onClick.AddListener(() => owner.CancelReplacement());
    }

    public void SetPreview(IReadOnlyList<TrapDefinition> traps, int selectedIndex, TrapDefinition detail, string balance, string hint)
    {
        HideUpgradeTabs();
        EnsureSlotSaleButtons();
        previewHint = hint;
        for (int i = 0; i < cards.Length; i++)
        {
            TrapDefinition trap = i < traps.Count ? traps[i] : null;
            cards[i]?.SetCard(trap, trap != null && i == selectedIndex, hint == null || i != selectedIndex, hint != null && i == selectedIndex ? "金币不足" : string.Empty);
            cards[i]?.SetUpgradeState(trap != null, 1);
        }
        if (balanceLabel != null) balanceLabel.text = balance;
        if (instructionLabel != null) instructionLabel.text = SlotInstructions;
        for (int i = 0; i < slotButtons.Length; i++)
        {
            TrapDefinition equipped = i == 0 && selectedIndex >= 0 && selectedIndex < traps.Count ? traps[selectedIndex] : null;
            SetSlotDisplay(i, equipped, i == 0);
        }
        ShowDetails(detail);
    }

    private void HandleTrapClick(TrapDefinition trap)
    {
        if (DialogOpen) return;
        owner?.AssignTrap(trap);
    }

    private void HandleHover(TrapDefinition trap)
    {
        if (replacementModal != null && replacementModal.activeSelf) return;
        hovered = trap;
        ShowDetails(hovered != null ? hovered : owner?.SelectedTrap);
    }

    private void ShowDetails(TrapDefinition trap)
    {
        Sprite sprite = upgradeService != null ? upgradeService.GetMenuIcon(trap) : TrapDefinition.ResolveMenuIcon(trap);
        if (detailIcon != null)
        {
            detailIcon.sprite = sprite;
            detailIcon.enabled = sprite != null;
        }
        if (detailFallbackIcon != null)
        {
            detailFallbackIcon.text = trap == null ? "—" : sprite != null ? string.Empty
                : trap.MountType == TrapMountType.Ground ? "GROUND" : trap.MountType == TrapMountType.Wall ? "WALL" : "CEILING";
            detailFallbackIcon.enabled = sprite == null;
        }
        if (detailName != null) detailName.text = trap != null ? trap.DisplayName : "选择一个防御设施";
        if (detailMount != null) detailMount.text = trap != null ? trap.MountType.DisplayName() : "将鼠标移到卡片上查看详情";
        if (detailFootprint != null) detailFootprint.text = trap != null
            ? $"{(trap.MountType == TrapMountType.Ground ? "占地" : "占格")}  {trap.Footprint.x} × {trap.Footprint.y}" : string.Empty;
        if (detailCost != null) detailCost.text = trap != null ? $"部署费用  {trap.Cost} 金币" : string.Empty;
        if (purchaseHint != null) purchaseHint.text = trap == null ? string.Empty
            : owner != null ? owner.DetailHintFor(trap) : previewHint ?? "已就绪 · 选择不扣款，放置时支付";
    }

    private void OnDestroy()
    {
        UnbindUpgradeService();
        if (!initialized) return;
        for (int i = 0; i < cards.Length; i++) if (cards[i] != null)
        { cards[i].Configure(null, null); cards[i].ConfigureUpgrade(null); }
    }

    private static void EnsureEventSystem()
    {
        EventSystem system = FindAnyObjectByType<EventSystem>();
        if (system == null) system = new GameObject("EventSystem", typeof(EventSystem)).GetComponent<EventSystem>();
        StandaloneInputModule legacy = system.GetComponent<StandaloneInputModule>();
        if (legacy != null)
        {
            legacy.enabled = false;
            Destroy(legacy);
        }
        if (system.GetComponent<InputSystemUIInputModule>() == null)
            system.gameObject.AddComponent<InputSystemUIInputModule>();
        if (Application.isPlaying) DontDestroyOnLoad(system.gameObject);
    }
}
