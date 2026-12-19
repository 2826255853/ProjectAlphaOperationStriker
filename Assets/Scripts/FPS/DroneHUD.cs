#if ENABLE_DRONE_CODE
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Displays a simple HUD prompt when the player is in drone mode.
/// Shows "无人机模式 / 按 V 返回" overlay.
/// </summary>
[RequireComponent(typeof(Canvas))]
public sealed class DroneHUD : MonoBehaviour
{
    private DroneControlSession session;
    private Canvas canvas;
    private TextMeshProUGUI promptText;
    private bool isInitialized;

    private static readonly Vector2 PromptPosition = new Vector2(28f, 32f);

    private void Awake()
    {
        canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100; // High priority to appear on top
        if (TryGetComponent(out CanvasScaler scaler))
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        }

        CreatePromptText();
        isInitialized = true;

        // Start hidden
        canvas.enabled = false;
    }

    private void CreatePromptText()
    {
        // Create text object
        GameObject textObj = new GameObject("DronePrompt");
        textObj.transform.SetParent(transform, false);

        promptText = textObj.AddComponent<TextMeshProUGUI>();
        promptText.text = $"<color=#{ColorUtility.ToHtmlStringRGB(VisorHud.Cyan)}>无人机模式</color>   |   按 V 返回玩家";
        promptText.fontSize = 24;
        promptText.color = VisorHud.Ice;
        promptText.raycastTarget = false;
        promptText.alignment = TextAlignmentOptions.Left;

        // Load font from Resources (reuse existing TMP font)
        TMP_FontAsset font = Resources.Load<TMP_FontAsset>(GameStartMenuView.MenuFontResourcePath);
        if (font != null)
        {
            promptText.font = font;
        }
        else
        {
            Debug.LogWarning("[DroneHUD] MenuChinese SDF font not found. Using default TMP font.");
        }

        // The player skill icons are hidden in drone view. Reuse their corner
        // so the return key never competes with the route text or boss gauges.
        RectTransform rectTransform = promptText.GetComponent<RectTransform>();
        rectTransform.anchorMin = rectTransform.anchorMax = rectTransform.pivot = Vector2.zero;
        rectTransform.anchoredPosition = PromptPosition;
        rectTransform.sizeDelta = new Vector2(430f, 50f);
        VisorHud.Shadow(promptText);
    }

    /// <summary>Bind to a drone control session to track its state.</summary>
    public void BindSession(DroneControlSession droneSession)
    {
        session = droneSession;
    }

    private void LateUpdate()
    {
        if (!isInitialized || session == null) return;

        bool shouldShow = !BossEntranceCinematicState.IsPlaying && !GameStartMenu.CursorOwned
            && !TrapSelectionMenu.IsOpen && session.State == DroneControlState.Drone;

        if (canvas.enabled != shouldShow)
        {
            canvas.enabled = shouldShow;
        }
        if (shouldShow)
            VisorHud.Project(promptText.rectTransform, PromptPosition, new Vector2(-.8f, -.88f));
    }

    private void OnDestroy()
    {
        session = null;
    }
}
#endif
