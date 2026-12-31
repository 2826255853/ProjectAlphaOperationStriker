using TMPro;
using UnityEngine;
using UnityEngine.UI;
using KINEMATION.FPSAnimationPack.Scripts.Player;
using KINEMATION.FPSAnimationPack.Scripts.Weapon;

/// <summary>
/// Lightweight runtime HUD for the active weapon magazine.
/// The weapon package owns firing and reloading; this component only presents
/// the current magazine count. Reserve ammunition is intentionally infinite.
/// </summary>
[DefaultExecutionOrder(1050)]
public sealed class AmmoDisplayUI : MonoBehaviour
{
    private const string InfiniteReserve = "∞";

    [Header("Layout")]
    [SerializeField, Min(12f)] private float ammoFontSize = 48f;
    [SerializeField, Min(10f)] private float hintFontSize = 18f;
    [SerializeField] private Vector2 panelSize = new Vector2(340f, 108f);
    [SerializeField] private Vector2 panelMargin = new Vector2(28f, 24f);

    [Header("Colors")]
    [SerializeField] private Color normalAmmoColor = VisorHud.Ice;
    [SerializeField] private Color lowAmmoColor = new Color(1f, 0.28f, 0.2f, 1f);
    [SerializeField] private Color hintColor = VisorHud.Ice;

    private FPSPlayer player;
    private FPSHitscanShooter shooter;
    private RectTransform readout;
    private Image magazineLine;
    private TMP_Text ammoText;
    private TMP_Text hintText;
    private int lastAmmo = -1;
    private int lastMaxAmmo = -1;
    private string lastWeaponLabel;
#if ENABLE_DRONE_CODE
    private DroneControlSession droneSession;
#endif

    private void Start()
    {
        player = GetComponentInChildren<FPSPlayer>(true);
        if (player == null)
        {
            player = FindAnyObjectByType<FPSPlayer>();
        }

        shooter = GetComponent<FPSHitscanShooter>();
        if (shooter == null)
        {
            shooter = FindAnyObjectByType<FPSHitscanShooter>();
        }

        CreateHud();
        RefreshHud(true);
    }

    private void LateUpdate()
    {
        // Drone view disables the player's weapons and crosshair, so the whole
        // bottom-right weapon readout stays hidden until control returns.
        bool visible = !BossEntranceCinematicState.IsPlaying && !GameStartMenu.CursorOwned
            && !TrapSelectionMenu.IsOpen && !IsDroneView();
        if (readout.gameObject.activeSelf != visible) readout.gameObject.SetActive(visible);
        if (!visible) return;
        RefreshHud(false);
        VisorHud.Project(readout, new Vector2(-panelMargin.x, panelMargin.y), new Vector2(.88f, -.86f));
    }

    private bool IsDroneView()
    {
#if ENABLE_DRONE_CODE
        if (droneSession == null) droneSession = GetComponentInParent<DroneControlSession>();
        if (droneSession == null)
        {
            DroneControlSession active = DroneControlSession.ActiveSession;
            if (active != null && active.IsBoundTo(gameObject)) droneSession = active;
        }
        return droneSession != null && droneSession.IsDroneControlled;
#else
        return false;
#endif
    }

    private void CreateHud()
    {
        GameObject canvasObject = new GameObject("Ammo HUD");
        canvasObject.transform.SetParent(transform, false);

        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        var bottomRight = new Vector2(1f, 0f);
        readout = TrapUpgradeMenuUI.Rect(canvasObject.transform, "Ammo Readout", bottomRight, bottomRight,
            new Vector2(-panelMargin.x, panelMargin.y), panelSize);
        ammoText = CreateText("Magazine Text", .50f, 1f, ammoFontSize, normalAmmoColor);
        ammoText.fontStyle = FontStyles.Bold;
        hintText = CreateText("Reload Hint", 0f, .43f, hintFontSize, hintColor);
        hintText.text = "R  RELOAD   |   RESERVE: ∞";

        var right = new Vector2(1f, .47f);
        RectTransform line = TrapUpgradeMenuUI.Rect(readout, "Magazine Level", right, right, Vector2.zero, Vector2.zero);
        magazineLine = line.gameObject.AddComponent<Image>();
        magazineLine.raycastTarget = false;
        VisorHud.Shadow(magazineLine);
    }

    private TMP_Text CreateText(string objectName, float bottom, float top, float fontSize, Color color)
    {
        GameObject textObject = new GameObject(objectName);
        textObject.transform.SetParent(readout, false);

        RectTransform rect = textObject.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, bottom);
        rect.anchorMax = new Vector2(1f, top);
        rect.offsetMin = rect.offsetMax = Vector2.zero;

        TextMeshProUGUI text = textObject.AddComponent<TextMeshProUGUI>();
        text.font = TMP_Settings.defaultFontAsset;
        text.fontSize = fontSize;
        text.color = color;
        text.alignment = TextAlignmentOptions.Right;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.enableAutoSizing = true;
        text.fontSizeMin = fontSize * .82f;
        text.fontSizeMax = fontSize;
        text.raycastTarget = false;
        VisorHud.Shadow(text);
        return text;
    }

    private void RefreshHud(bool force)
    {
        if (player == null || ammoText == null)
        {
            return;
        }

        FPSWeapon activeWeapon;
        try
        {
            activeWeapon = player.GetActiveWeapon();
        }
        catch (System.ArgumentOutOfRangeException)
        {
            // FPSPlayer fills its weapon list in Start; retry next frame.
            return;
        }

        if (activeWeapon == null)
        {
            return;
        }

        int ammo = activeWeapon.GetActiveAmmo();
        int maxAmmo = activeWeapon.GetMaxAmmo();
        string weaponLabel = BuildWeaponLabel(activeWeapon);
        if (!force && ammo == lastAmmo && maxAmmo == lastMaxAmmo && weaponLabel == lastWeaponLabel)
        {
            return;
        }

        lastAmmo = ammo;
        lastMaxAmmo = maxAmmo;
        lastWeaponLabel = weaponLabel;
        bool low = ammo <= Mathf.Max(1, Mathf.CeilToInt(maxAmmo * .2f));
        ammoText.text = $"{ammo}<size=65%> / {InfiniteReserve}</size>";
        ammoText.color = low ? lowAmmoColor : normalAmmoColor;
        magazineLine.color = low ? lowAmmoColor : VisorHud.Cyan;
        float fraction = Mathf.Clamp01(ammo / (float)Mathf.Max(1, maxAmmo));
        magazineLine.rectTransform.sizeDelta = new Vector2(172f * fraction, 3f);

        // Surface the per-weapon damage so switching guns is visibly different.
        hintText.text = weaponLabel;
    }

    private string BuildWeaponLabel(FPSWeapon weapon)
    {
        if (shooter == null || weapon == null)
        {
            return "R  RELOAD   |   RESERVE: ∞";
        }

        // Resolve through the shooter's own rule so the HUD can never disagree
        // with the damage actually applied on hit (including the opt-out toggle).
        WeaponDamageStats stats = FPSHitscanShooter.ResolveStatsFor(weapon, 25f, shooter.UsesPerWeaponDamage);

        string weaponName = weapon.gameObject.name.Replace("(Clone)", string.Empty).Trim();
        return $"{weaponName}    |    R  RELOAD\n伤害 {stats.BaseDamage:0.#}    弱点 x{stats.WeakPointMultiplier:0.##}";
    }
}
