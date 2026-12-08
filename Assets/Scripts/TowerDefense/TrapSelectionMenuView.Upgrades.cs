using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed partial class TrapSelectionMenuView
{
    [SerializeField] private Button selectionTab;
    [SerializeField] private Button upgradeTab;
    [SerializeField] private GameObject upgradeModal;
    [SerializeField] private TextMeshProUGUI upgradeTitle;
    [SerializeField] private TextMeshProUGUI upgradeBody;
    [SerializeField] private TextMeshProUGUI upgradeBalance;
    [SerializeField] private TextMeshProUGUI upgradeFeedback;
    [SerializeField] private Button confirmUpgradeButton;
    [SerializeField] private TextMeshProUGUI confirmUpgradeLabel;
    [SerializeField] private Button cancelUpgradeButton;
    [SerializeField] private TextMeshProUGUI cancelUpgradeLabel;
    [SerializeField] private CanvasGroup upgradeBackgroundGroup;
    [SerializeField] private GameObject directionOptionsPanel;
    private Image upgradeIcon;
    private RectTransform directionOptionsContent;
    private readonly List<DirectionOptionControl> directionOptionControls = new List<DirectionOptionControl>();
    private TrapUpgradeService upgradeService;
    private TrapUpgradeMenuSession upgradeSession;
    private GameObject focusBeforeUpgrade;
    private string upgradePreviewBalance;
    private bool upgradePage;
    public bool UpgradeDialogOpen => upgradeSession != null && upgradeSession.IsOpen;

    private sealed class DirectionOptionControl
    {
        public Button Button;
        public TextMeshProUGUI Label;
        public Image Icon;
    }

    // Called by the incremental editor migration as well as old-prefab runtime compatibility.
    public void EnsureUpgradeUI()
    {
        HideUpgradeTabs();
        Transform panel = filterButtons.Length > 0 && filterButtons[0] != null ? filterButtons[0].transform.parent : transform;
        if (upgradeBackgroundGroup == null && panel != transform)
        {
            upgradeBackgroundGroup = panel.GetComponent<CanvasGroup>();
            if (upgradeBackgroundGroup == null) upgradeBackgroundGroup = panel.gameObject.AddComponent<CanvasGroup>();
        }
        foreach (var card in GetComponentsInChildren<TrapSelectionMenuCardView>(true)) card.EnsureUpgradeUI();
        if (upgradeModal == null)
        {
            RectTransform overlay = TrapUpgradeMenuUI.Rect(transform, "Upgrade Modal", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            overlay.anchorMax = Vector2.one;
            overlay.offsetMin = overlay.offsetMax = Vector2.zero;
            overlay.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .78f);
            upgradeModal = overlay.gameObject;
            RectTransform dialog = TrapUpgradeMenuUI.Rect(overlay, "Confirmation", new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(700, 500));
            dialog.gameObject.AddComponent<Image>().color = TrapUpgradeMenuUI.Background;
            upgradeTitle = TrapUpgradeMenuUI.Label(dialog, "Title", detailName, new Vector2(.5f, 1), new Vector2(0, -42), new Vector2(636, 48), "升级确认", 27);
            upgradeBody = TrapUpgradeMenuUI.Label(dialog, "Quote and Attributes", detailName, new Vector2(.5f, 1), new Vector2(0, -184), new Vector2(636, 222), "", 21);
            upgradeBalance = TrapUpgradeMenuUI.Label(dialog, "Balance", balanceLabel, new Vector2(.5f, 0), new Vector2(0, 162), new Vector2(636, 32), "", 21);
            upgradeFeedback = TrapUpgradeMenuUI.Label(dialog, "Result", instructionLabel, new Vector2(.5f, 0), new Vector2(0, 112), new Vector2(636, 60), "", 18);
            confirmUpgradeButton = TrapUpgradeMenuUI.Button(dialog, "Confirm Upgrade", instructionLabel, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-32, 28), new Vector2(290, 48), "确认升级", out confirmUpgradeLabel);
            cancelUpgradeButton = TrapUpgradeMenuUI.Button(dialog, "Cancel Upgrade", instructionLabel, new Vector2(0, 0), new Vector2(0, 0), new Vector2(32, 28), new Vector2(290, 48), "取消", out cancelUpgradeLabel);
            upgradeModal.SetActive(false);
        }
        if (upgradeIcon == null)
        {
            Transform dialog = upgradeBody.transform.parent;
            upgradeIcon = dialog.Find("Upgrade Trap Icon")?.GetComponent<Image>();
            if (upgradeIcon == null)
                upgradeIcon = CreateUpgradeIcon(dialog, "Upgrade Trap Icon", Vector2.one,
                    new Vector2(-110, -170), 156);
        }
        EnsureDirectionOptionsUI();
    }

    private static Image CreateUpgradeIcon(Transform parent, string name, Vector2 anchor, Vector2 position, float size)
    {
        Image image = TrapUpgradeMenuUI.Rect(parent, name, anchor, new Vector2(.5f, .5f),
            position, new Vector2(size, size)).gameObject.AddComponent<Image>();
        image.preserveAspect = true;
        image.raycastTarget = false;
        image.enabled = false;
        return image;
    }

    private void EnsureDirectionOptionsUI()
    {
        Transform dialog = upgradeBody != null ? upgradeBody.transform.parent : upgradeModal.transform.Find("Confirmation");
        if (dialog == null) return;
        if (directionOptionsPanel == null)
        {
            RectTransform viewport = TrapUpgradeMenuUI.Rect(dialog, "Direction Options", new Vector2(.5f, 1),
                new Vector2(.5f, 1), new Vector2(0, -78), new Vector2(636, 336));
            viewport.gameObject.AddComponent<RectMask2D>();
            directionOptionsPanel = viewport.gameObject;
        }
        var optionsRect = (RectTransform)directionOptionsPanel.transform;
        optionsRect.anchorMin = optionsRect.anchorMax = optionsRect.pivot = new Vector2(.5f, 1);
        optionsRect.anchoredPosition = new Vector2(0, -78);
        optionsRect.sizeDelta = new Vector2(636, 336);
        if (directionOptionsContent == null)
            directionOptionsContent = directionOptionsPanel.transform.Find("Content") as RectTransform;
        if (directionOptionsContent == null)
            directionOptionsContent = TrapUpgradeMenuUI.Rect(directionOptionsPanel.transform, "Content",
                new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, Vector2.zero);
        directionOptionsContent.anchorMin = new Vector2(0, 1);
        directionOptionsContent.anchorMax = new Vector2(1, 1);
        directionOptionsContent.pivot = new Vector2(0, 1);
        directionOptionsContent.offsetMin = Vector2.zero;
        directionOptionsContent.offsetMax = Vector2.zero;
        ScrollRect scroll = directionOptionsPanel.GetComponent<ScrollRect>();
        if (scroll == null) scroll = directionOptionsPanel.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 28;
        scroll.viewport = directionOptionsPanel.transform as RectTransform;
        scroll.content = directionOptionsContent;
    }

    private void InitializeUpgrades()
    {
        EnsureUpgradeUI();
        confirmUpgradeButton.onClick.AddListener(ConfirmUpgrade);
        cancelUpgradeButton.onClick.AddListener(() => BackFromUpgrade());
        BindUpgradeService();
    }

    public void SetUpgradePage(bool value)
    {
        if (DialogOpen) return;
        upgradePage = value;
        Refresh();
    }

    private void BindUpgradeService()
    {
        TrapUpgradeService current = TrapUpgradeRuntime.GetOrCreate();
        if (ReferenceEquals(current, upgradeService)) return;
        UnbindUpgradeService();
        upgradeService = current;
        upgradeSession = new TrapUpgradeMenuSession(current);
        current.Upgraded += OnTrapUpgraded;
        current.RunReset += OnUpgradeRunReset;
    }

    private void HideUpgradeTabs()
    {
        if (selectionTab != null) selectionTab.gameObject.SetActive(false);
        if (upgradeTab != null) upgradeTab.gameObject.SetActive(false);
    }

    private void UnbindUpgradeService()
    {
        if (upgradeService == null) return;
        upgradeService.Upgraded -= OnTrapUpgraded;
        upgradeService.RunReset -= OnUpgradeRunReset;
        upgradeService = null;
    }

    private void OnTrapUpgraded(string id, TrapUpgradeState state) => Refresh();
    private void OnUpgradeRunReset(Guid runId)
    {
        owner?.CancelReplacement();
        CancelUpgrade();
        Refresh();
    }

    public void OpenUpgrade(TrapDefinition trap)
    {
        if (DialogOpen || trap == null) return;
        BindUpgradeService();
        EventSystem eventSystem = EventSystem.current;
        focusBeforeUpgrade = eventSystem != null ? eventSystem.currentSelectedGameObject : null;
        upgradeSession.Open(trap);
        RefreshUpgradeDialog();
        if (eventSystem != null)
            eventSystem.SetSelectedGameObject(upgradeSession.Step == TrapUpgradeMenuSession.DialogStep.Direction
                ? directionOptionControls[0].Button.gameObject : cancelUpgradeButton.gameObject);
    }

    public void ConfirmUpgrade()
    {
        if (!UpgradeDialogOpen || upgradeSession.Quote == null) return;
        TrapUpgradeQuote quote = upgradeSession.Quote;
        if (upgradeSession.Confirm(quote.TrapId, quote.Current.Level, quote.Version)) CancelUpgrade();
        Refresh();
    }

    private void ChooseNormalDirection()
    {
        upgradeSession.ChooseNormal();
        RefreshUpgradeDialog();
    }

    private void ChooseBranchDirection(string branchId)
    {
        upgradeSession.SelectBranch(branchId);
        RefreshUpgradeDialog();
    }

    public bool BackFromUpgrade()
    {
        if (!UpgradeDialogOpen) return false;
        CancelUpgrade();
        return true;
    }

    private void RestoreUpgradeFocus()
    {
        GameObject target = focusBeforeUpgrade;
        if (target != null && target.TryGetComponent(out Selectable selectable) && !selectable.IsInteractable())
            target = target.GetComponentInParent<TrapSelectionMenuCardView>()?.gameObject;
        EventSystem.current?.SetSelectedGameObject(target);
        focusBeforeUpgrade = null;
    }

    private void CancelUpgrade()
    {
        upgradeSession?.Cancel();
        RefreshUpgradeDialog();
    }

    private void RefreshDialogBackground()
    {
        if (upgradeBackgroundGroup == null) return;
        upgradeBackgroundGroup.interactable = !DialogOpen;
        upgradeBackgroundGroup.blocksRaycasts = !DialogOpen;
    }

    private void RefreshUpgradeDialog()
    {
        if (upgradeModal == null) return;
        bool visible = UpgradeDialogOpen;
        bool wasVisible = upgradeModal.activeSelf;
        upgradeModal.SetActive(visible);
        RefreshDialogBackground();
        if (selectionTab != null) selectionTab.interactable = upgradePage;
        if (upgradeTab != null) upgradeTab.interactable = upgradePage == false;
        if (!visible)
        {
            if (wasVisible) RestoreUpgradeFocus();
            return;
        }
        TrapUpgradeQuote quote = upgradeSession.Quote;
        var step = upgradeSession.Step;
        bool directions = step == TrapUpgradeMenuSession.DialogStep.Direction;
        bool complete = step == TrapUpgradeMenuSession.DialogStep.Result;
        RectTransform dialog = (RectTransform)upgradeBody.transform.parent;
        dialog.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, directions ? 620 : 500);
        Sprite sprite = directions ? null : TrapDefinition.ResolveMenuIcon(upgradeSession.Definition);
        upgradeIcon.sprite = sprite;
        upgradeIcon.enabled = sprite != null;
        upgradeBody.rectTransform.sizeDelta = new Vector2(upgradeIcon.enabled ? 468 : 636, 222);
        upgradeBody.rectTransform.anchoredPosition = new Vector2(upgradeIcon.enabled ? -84 : 0, -184);
        upgradeTitle.text = $"{(upgradeSession.Definition != null ? upgradeSession.Definition.DisplayName : "陷阱")} · " +
            (directions ? "四级升级" : "升级确认");
        upgradeBody.gameObject.SetActive(!directions);
        upgradeBalance.gameObject.SetActive(true);
        upgradeFeedback.gameObject.SetActive(true);
        confirmUpgradeButton.gameObject.SetActive(true);
        bool enteringDirections = directions && (!wasVisible || !directionOptionsPanel.activeSelf);
        directionOptionsPanel.SetActive(directions);
        if (directions)
        {
            RefreshDirectionOptions();
            if (enteringDirections) directionOptionsPanel.GetComponent<ScrollRect>().verticalNormalizedPosition = 1;
        }
        else if (quote != null)
            upgradeBody.text = $"当前等级 {quote.Current.Level} → 目标等级 {quote.Target.Level}" +
                $"\n升级费用：{quote.Cost} 金币\n" + TrapUpgradeMenuSession.AttributePreview(upgradeSession.Definition, quote);
        upgradeBalance.text = upgradePreviewBalance ?? (owner != null ? owner.BalanceText : "金币：--");
        EconomyManager wallet = EconomyManager.Instance;
        bool affordable = quote != null && (upgradePreviewBalance != null || (wallet != null && wallet.CanAfford(quote.Cost)));
        upgradeFeedback.text = upgradeSession.Feedback;
        if (string.IsNullOrEmpty(upgradeFeedback.text))
        {
            if (quote == null) upgradeFeedback.text = "请选择升级方向";
            else if (!complete && !affordable) upgradeFeedback.text = "金币不足，确认不会扣款。";
            else if (directions)
                upgradeFeedback.text = $"已选：{upgradeSession.SelectedBranch?.displayName ?? "普通四级"} · {quote.Cost} 金币";
        }
        confirmUpgradeButton.interactable = !complete && quote != null && quote.CanUpgrade && (!directions || affordable);
        confirmUpgradeButton.image.color = directions ? new Color(.08f, .36f, .42f) : TrapUpgradeMenuUI.Background;
        confirmUpgradeLabel.text = directions ? "确认四级升级" : "确认升级";
        cancelUpgradeLabel.text = "取消";
    }

    private void RefreshDirectionOptions()
    {
        if (upgradeSession == null) return;
        if (directionOptionsContent == null)
        {
            directionOptionControls.Clear();
            EnsureDirectionOptionsUI();
        }
        if (directionOptionsContent == null) return;
        if (directionOptionControls.Count == 0)
        {
            foreach (Transform child in directionOptionsContent)
            {
                if (!child.TryGetComponent(out Button button)) continue;
                TextMeshProUGUI label = child.Find("Label")?.GetComponent<TextMeshProUGUI>();
                Image icon = child.Find("Direction Trap Icon")?.GetComponent<Image>();
                if (label == null || icon == null) continue;
                directionOptionControls.Add(new DirectionOptionControl { Button = button, Label = label, Icon = icon });
            }
        }
        IReadOnlyList<TrapUpgradeCatalog.Branch> branches = upgradeSession.Branches;
        int count = 1 + branches.Count;
        const float rowHeight = 150f;
        while (directionOptionControls.Count < count)
        {
            Button button = TrapUpgradeMenuUI.Button(directionOptionsContent, "Direction Option", detailName,
                new Vector2(.5f, 1), new Vector2(.5f, 1), Vector2.zero, new Vector2(612, rowHeight), "", out TextMeshProUGUI label);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.fontSize = 14;
            Image icon = CreateUpgradeIcon(button.transform, "Direction Trap Icon", new Vector2(0, .5f),
                new Vector2(67, 0), 118);
            directionOptionControls.Add(new DirectionOptionControl { Button = button, Label = label, Icon = icon });
        }
        directionOptionsContent.sizeDelta = new Vector2(0, count * rowHeight + 8);
        TrapUpgradeQuote selectedQuote = upgradeSession.Quote;
        bool normalSelected = selectedQuote != null && upgradeSession.SelectedBranch == null;
        TrapUpgradeQuote normalQuote = normalSelected ? selectedQuote : upgradeSession.QuoteForNormalDirection();
        ConfigureDirectionOption(0, rowHeight, "普通四级", "沿用普通四级成长倍率。", normalQuote,
            TrapDefinition.ResolveMenuIcon(upgradeSession.Definition),
            normalQuote != null && normalQuote.CanUpgrade ? "可用" : normalQuote?.Message ?? "报价不可用",
            normalSelected, ChooseNormalDirection);
        for (int i = 0; i < branches.Count; i++)
        {
            TrapUpgradeCatalog.Branch item = branches[i];
            bool selected = item == upgradeSession.SelectedBranch;
            TrapUpgradeQuote branchQuote = selected ? selectedQuote : upgradeSession.QuoteForBranch(item.branchId);
            string status = branchQuote != null && branchQuote.CanUpgrade ? "已接入，可选择" : branchQuote?.Message ?? "尚未接入";
            ConfigureDirectionOption(i + 1, rowHeight, item.displayName, item.description, branchQuote,
                TrapDefinition.ResolveMenuIcon(upgradeSession.Definition, item),
                status, selected, () => ChooseBranchDirection(item.branchId));
        }
        for (int i = count; i < directionOptionControls.Count; i++) directionOptionControls[i].Button.gameObject.SetActive(false);
    }

    private void ConfigureDirectionOption(int index, float rowHeight, string title, string description,
        TrapUpgradeQuote quote, Sprite sprite, string status, bool selected, UnityEngine.Events.UnityAction onClick)
    {
        DirectionOptionControl option = directionOptionControls[index];
        option.Button.gameObject.SetActive(true);
        RectTransform rect = option.Button.transform as RectTransform;
        rect.anchoredPosition = new Vector2(0, -rowHeight * index - 4);
        rect.sizeDelta = new Vector2(612, rowHeight - 8);
        option.Icon.sprite = sprite;
        option.Icon.enabled = sprite != null;
        option.Button.image.color = selected ? new Color(.08f, .37f, .43f) : new Color(.06f, .22f, .28f);
        option.Label.rectTransform.anchoredPosition = new Vector2(sprite != null ? 66 : 0, 0);
        option.Label.rectTransform.sizeDelta = new Vector2(sprite != null ? 456 : 588, rowHeight - 8);
        string attributes = quote != null ? TrapUpgradeMenuSession.AttributePreview(upgradeSession.Definition, quote) : "属性预览不可用";
        string selection = selected ? " · 已选" : string.Empty;
        option.Label.text = $"{title}{selection} · {status}\n{description}\n费用：{quote?.Cost.ToString() ?? "--"} 金币\n{attributes}";
        option.Button.onClick.RemoveAllListeners();
        option.Button.onClick.AddListener(onClick);
    }

    public void SetUpgradePreview(System.Collections.Generic.IReadOnlyList<TrapDefinition> definitions,
        TrapUpgradeService service, TrapDefinition detail, string balance)
    {
        EnsureUpgradeUI();
        SetPreview(definitions, -1, detail, balance, null);
        upgradePreviewBalance = balance;
        upgradeSession = new TrapUpgradeMenuSession(service);
        upgradeSession.Open(detail);
        for (int i = 0; i < cards.Length; i++)
            cards[i]?.SetUpgradeState(i < definitions.Count, i < definitions.Count ? service.GetState(definitions[i].TrapId).Level : 1);
        RefreshUpgradeDialog();
    }
}
