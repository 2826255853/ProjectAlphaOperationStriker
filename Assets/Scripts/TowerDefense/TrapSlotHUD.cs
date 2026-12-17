using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class TrapSlotHUD : MonoBehaviour
{
    private static readonly Color PanelColor = new Color(.025f, .04f, .055f, .92f);
    private static readonly Color BorderColor = new Color(.24f, .34f, .42f, .85f);
    private static readonly Color SelectedColor = new Color(1f, .76f, .31f);
    private static readonly Color EmptyColor = new Color(.51f, .61f, .67f);

    private TrapPlacementController placement;
    private Canvas canvas;
    private readonly Image[] borders = new Image[TrapPlacementProjectionGunController.SlotCount];
    private readonly Image[] icons = new Image[TrapPlacementProjectionGunController.SlotCount];
    private readonly TMP_Text[] fallbackLabels = new TMP_Text[TrapPlacementProjectionGunController.SlotCount];
    private readonly TMP_Text[] keys = new TMP_Text[TrapPlacementProjectionGunController.SlotCount];

    private void Awake()
    {
        placement = GetComponent<TrapPlacementController>();
        CreateHUD();
    }

    private void LateUpdate()
    {
        canvas.enabled = !BossEntranceCinematicState.IsPlaying
            && placement != null && placement.isActiveAndEnabled && placement.PlacementCamera != null
            && !GameStartMenu.CursorOwned && !TrapSelectionMenu.IsOpen;
        if (!canvas.enabled) return;

        EconomyManager wallet = EconomyManager.Instance;
        TrapUpgradeService upgrades = wallet != null ? wallet.UpgradeService : null;
        for (int i = 0; i < icons.Length; i++)
        {
            TrapDefinition trap = placement.GetTrapSlot(i);
            Sprite icon = upgrades != null ? upgrades.GetMenuIcon(trap) : TrapDefinition.ResolveMenuIcon(trap);
            bool selected = placement.PlacementMode && placement.SelectedSlot == i;
            borders[i].color = selected ? SelectedColor : BorderColor;
            keys[i].color = selected ? SelectedColor : Color.white;
            icons[i].sprite = icon;
            icons[i].enabled = icon != null;
            fallbackLabels[i].enabled = icon == null;
            if (icon == null)
                fallbackLabels[i].text = trap != null ? trap.DisplayName : "—";
        }
    }

    private void OnDisable()
    {
        if (canvas != null) canvas.enabled = false;
    }

    private void CreateHUD()
    {
        var root = new GameObject("Trap Slot HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        root.transform.SetParent(transform, false);
        canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        canvas.enabled = false;

        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        TMP_FontAsset font = Resources.Load<TMP_FontAsset>(GameStartMenuView.MenuFontResourcePath);
        var center = new Vector2(.5f, .5f);
        var bottomCenter = new Vector2(.5f, 0f);
        var slotSize = new Vector2(82f, 88f);
        const float gap = 8f;
        float rowWidth = slotSize.x * icons.Length + gap * (icons.Length - 1);
        RectTransform row = TrapUpgradeMenuUI.Rect(root.transform, "Slots", bottomCenter, bottomCenter,
            new Vector2(0f, 24f), new Vector2(rowWidth, slotSize.y));
        for (int i = 0; i < icons.Length; i++)
        {
            string key = TrapPlacementProjectionGunController.GetSlotKeyLabel(i);
            float x = (i - (icons.Length - 1) * .5f) * (slotSize.x + gap);
            RectTransform slot = TrapUpgradeMenuUI.Rect(row, "Slot " + key, center, center,
                new Vector2(x, 0f), slotSize);
            borders[i] = AddImage(slot, BorderColor);
            RectTransform panel = TrapUpgradeMenuUI.Rect(slot, "Panel", center, center, Vector2.zero,
                slotSize - new Vector2(4f, 4f));
            AddImage(panel, PanelColor);

            var iconPosition = new Vector2(0f, 11f);
            var iconSize = new Vector2(76f, 60f);
            RectTransform icon = TrapUpgradeMenuUI.Rect(panel, "Trap Icon", center, center, iconPosition, iconSize);
            icons[i] = AddImage(icon, Color.white);
            icons[i].preserveAspect = true;
            fallbackLabels[i] = AddLabel(panel, "Trap Fallback", font, iconPosition, iconSize, "—", 15f);
            fallbackLabels[i].color = EmptyColor;
            keys[i] = AddLabel(panel, "Shortcut", font, new Vector2(0f, -29f),
                new Vector2(34f, 28f), key, 18f);
            keys[i].fontStyle = FontStyles.Bold;
            keys[i].textWrappingMode = TextWrappingModes.NoWrap;
            keys[i].overflowMode = TextOverflowModes.Overflow;
        }
    }

    private static Image AddImage(RectTransform rect, Color color)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        image.raycastTarget = false;
        image.color = color;
        return image;
    }

    private static TMP_Text AddLabel(Transform parent, string name, TMP_FontAsset font,
        Vector2 position, Vector2 size, string value, float fontSize)
    {
        TextMeshProUGUI text = TrapUpgradeMenuUI.Label(parent, name, null, new Vector2(.5f, .5f),
            position, size, value, fontSize);
        if (font != null) text.font = font;
        text.alignment = TextAlignmentOptions.Center;
        text.overflowMode = TextOverflowModes.Ellipsis;
        return text;
    }
}
