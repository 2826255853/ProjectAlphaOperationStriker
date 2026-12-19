using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent, DefaultExecutionOrder(1050)]
public sealed class TrapSlotHUD : MonoBehaviour
{
    private const float SlotPitch = 90f;

    private TrapPlacementController placement;
    private Canvas canvas;
    private readonly RectTransform[] slots = new RectTransform[TrapPlacementProjectionGunController.SlotCount];
    private readonly Image[] underlines = new Image[TrapPlacementProjectionGunController.SlotCount];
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
            float x = (i - (icons.Length - 1) * .5f) * SlotPitch;
            // Curve the five slots around the player's centre line as one strip.
            float arc = x / (SlotPitch * icons.Length * .75f);
            VisorHud.Project(slots[i], new Vector2(x, selected ? 10f : 0f), new Vector2(arc, -.88f));
            underlines[i].color = selected ? VisorHud.Cyan : trap != null ? VisorHud.Blue : VisorHud.Muted;
            underlines[i].rectTransform.sizeDelta = selected ? new Vector2(66f, 4f) : new Vector2(20f, 2f);
            keys[i].color = selected ? VisorHud.Cyan : VisorHud.Ice;
            fallbackLabels[i].color = selected ? VisorHud.Cyan : trap != null ? VisorHud.Ice : VisorHud.Muted;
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
        float rowWidth = slotSize.x + SlotPitch * (icons.Length - 1);
        RectTransform row = TrapUpgradeMenuUI.Rect(root.transform, "Slots", bottomCenter, bottomCenter,
            new Vector2(0f, 24f), new Vector2(rowWidth, slotSize.y));
        for (int i = 0; i < icons.Length; i++)
        {
            string key = TrapPlacementProjectionGunController.GetSlotKeyLabel(i);
            RectTransform slot = TrapUpgradeMenuUI.Rect(row, "Slot " + key, center, center,
                Vector2.zero, slotSize);
            slots[i] = slot;
            RectTransform mark = TrapUpgradeMenuUI.Rect(slot, "Selection", center, center,
                new Vector2(0f, -45f), new Vector2(20f, 2f));
            underlines[i] = AddImage(mark, VisorHud.Blue);

            var iconPosition = new Vector2(0f, 15f);
            var iconSize = new Vector2(82f, 68f);
            RectTransform icon = TrapUpgradeMenuUI.Rect(slot, "Trap Icon", center, center, iconPosition, iconSize);
            icons[i] = AddImage(icon, Color.white);
            icons[i].preserveAspect = true;
            fallbackLabels[i] = AddLabel(slot, "Trap Fallback", font, iconPosition, iconSize, "—", 17f);
            keys[i] = AddLabel(slot, "Shortcut", font, new Vector2(0f, -29f),
                new Vector2(34f, 28f), key, 21f);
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
        VisorHud.Shadow(image);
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
        VisorHud.Shadow(text);
        return text;
    }
}
