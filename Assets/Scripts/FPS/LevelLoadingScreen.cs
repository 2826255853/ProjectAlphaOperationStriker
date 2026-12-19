using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Keeps level entry covered through scene activation and the first initialization frame.</summary>
public sealed class LevelLoadingScreen : MonoBehaviour
{
    private const string FactoryScreenshotPath = "UI/LevelLoading/ThunderFactory";
    private const float MinimumVisibleSeconds = 0.7f;
    private const float CardAspect = 1.48f;
    private const float PhotoBottom = .10f;
    private const float PhotoTop = .88f;
    private static readonly Color Accent = new Color32(118, 219, 232, 255);

    private static LevelLoadingScreen activeScreen;
    private RectTransform progressFill;

    public static bool IsLoading => activeScreen != null;

    public static void Show(MapSceneCatalog.Entry map, Func<AsyncOperation> loadScene, Action<bool> onComplete)
    {
        if (IsLoading) return;

        var root = new GameObject("Level Loading Screen", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        DontDestroyOnLoad(root);
        activeScreen = root.AddComponent<LevelLoadingScreen>();
        activeScreen.BuildView(map.DisplayName);
        activeScreen.StartCoroutine(activeScreen.Load(loadScene, onComplete));
    }

    private IEnumerator Load(Func<AsyncOperation> loadScene, Action<bool> onComplete)
    {
        float visibleUntil = Time.realtimeSinceStartup + MinimumVisibleSeconds;
        yield return null;

        AsyncOperation operation = null;
        if (loadScene != null)
        {
            try
            {
                operation = loadScene();
                if (operation == null) Debug.LogError("Could not start loading the selected map.");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        bool succeeded = loadScene == null || operation != null;
        if (succeeded)
        {
            while (operation != null && !operation.isDone)
            {
                SetProgress(operation.progress);
                yield return null;
            }

            SetProgress(1f);
            // Run the destination scene's Start methods under the overlay.
            yield return null;
            while (Time.realtimeSinceStartup < visibleUntil) yield return null;
        }

        activeScreen = null;
        Destroy(gameObject);
        onComplete(succeeded);
    }

    private void BuildView(string mapName)
    {
        Canvas canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = short.MaxValue;
        CanvasScaler scaler = GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 900f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        RectTransform backdrop = Region<RectTransform>("Backdrop", transform, 0f, 0f, 1f, 1f);
        var backdropImage = backdrop.gameObject.AddComponent<Image>();
        backdropImage.color = new Color32(11, 15, 21, 255);

        RectTransform margins = Region<RectTransform>("Screen Margins", backdrop, .08f, .07f, .92f, .93f);
        RectTransform card = Region<RectTransform>("Map Card", margins, 0f, 0f, 1f, 1f);
        var fitter = card.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fitter.aspectRatio = CardAspect;

        TMP_FontAsset font = Resources.Load<TMP_FontAsset>(GameStartMenuView.MenuFontResourcePath);
        Tint("Mode Accent", card, 0f, .924f, .003f, .97f, Accent);
        Text("Game Mode", card, font, "经典塔防", .018f, .903f, .38f, .992f, 31f,
            TextAlignmentOptions.MidlineLeft, Accent);
        Text("Map Name", card, font, mapName, .40f, .903f, 1f, .992f, 43f,
            TextAlignmentOptions.MidlineRight, Color.white);

        Tint("Photo Frame", card, 0f, PhotoBottom, 1f, PhotoTop, new Color32(67, 88, 105, 255));
        RawImage photo = Region<RawImage>("Factory Screenshot", card, 0f, PhotoBottom, 1f, PhotoTop);
        photo.rectTransform.offsetMin = new Vector2(1f, 1f);
        photo.rectTransform.offsetMax = new Vector2(-1f, -1f);
        photo.raycastTarget = false;
        photo.texture = Resources.Load<Texture2D>(FactoryScreenshotPath);
        if (photo.texture != null)
        {
            float photoAspect = CardAspect / (PhotoTop - PhotoBottom);
            float sourceAspect = (float)photo.texture.width / photo.texture.height;
            float width = Mathf.Min(1f, photoAspect / sourceAspect);
            float height = Mathf.Min(1f, sourceAspect / photoAspect);
            photo.uvRect = new Rect((1f - width) * .5f, (1f - height) * .5f, width, height);
        }
        else photo.color = new Color32(24, 36, 48, 255);

        RectTransform progress = Tint("Progress Track", card, 0f, .064f, 1f, .069f,
            new Color32(41, 56, 68, 255)).rectTransform;
        progressFill = Tint("Progress Fill", progress, 0f, 0f, 0f, 1f, Accent).rectTransform;
        Text("Loading Status", card, font, "正在加载…", 0f, 0f, .55f, .052f, 24f,
            TextAlignmentOptions.MidlineLeft, new Color32(208, 221, 230, 255));
    }

    private void SetProgress(float progress)
    {
        progressFill.anchorMax = new Vector2(progress, 1f);
    }

    private static void Text(string name, Transform parent, TMP_FontAsset font, string value,
        float left, float bottom, float right, float top, float size, TextAlignmentOptions alignment, Color color)
    {
        TextMeshProUGUI label = Region<TextMeshProUGUI>(name, parent, left, bottom, right, top);
        if (font != null) label.font = font;
        label.text = value;
        label.fontStyle = FontStyles.Bold;
        label.enableAutoSizing = true;
        label.fontSizeMin = 10f;
        label.fontSizeMax = size;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Ellipsis;
        label.alignment = alignment;
        label.color = color;
        label.raycastTarget = false;
    }

    private static Image Tint(string name, Transform parent, float left, float bottom, float right, float top, Color color)
    {
        Image image = Region<Image>(name, parent, left, bottom, right, top);
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static T Region<T>(string name, Transform parent, float left, float bottom, float right, float top)
        where T : Component
    {
        var region = new GameObject(name, typeof(RectTransform));
        var rect = (RectTransform)region.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(left, bottom);
        rect.anchorMax = new Vector2(right, top);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect is T component ? component : region.AddComponent<T>();
    }
}
