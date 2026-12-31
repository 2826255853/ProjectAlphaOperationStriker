using UnityEngine;

/// <summary>Persistent runtime balance display below the wave and health readouts.</summary>
public sealed class EconomyHUD : MonoBehaviour
{
    private readonly EconomyUIState economy = new EconomyUIState();
    private GUIStyle balanceStyle;
    public string BalanceText => economy.BalanceText;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureHUD()
    {
        if (FindAnyObjectByType<EconomyHUD>() != null) return;
        var host = new GameObject("Economy HUD");
        DontDestroyOnLoad(host);
        host.AddComponent<EconomyHUD>();
    }

    private void OnEnable() => economy.Enable();
    private void Update() => economy.Refresh();
    private void OnDisable() => economy.Dispose();
    private void OnDestroy() => economy.Dispose();

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || BossEntranceCinematicState.IsPlaying) return;
        if (GameStartMenu.CursorOwned || TrapSelectionMenu.IsOpen) return;
        economy.Refresh();
        if (balanceStyle == null)
            balanceStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 20,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(),
                normal = { textColor = VisorHud.Ice }
            };
        var bounds = new Rect(22f, 168f, 244f, 30f);
        using var projection = VisorHud.Project(bounds);
        for (int i = 0; i < 3; i++)
            VisorHud.Line(new Rect(25f, 176f + 5f * i, 12f, 3f), i == 0 ? VisorHud.Ice : VisorHud.Cyan);
        VisorHud.Label(new Rect(46f, bounds.y, 220f, bounds.height), BalanceText, balanceStyle);
    }
}
