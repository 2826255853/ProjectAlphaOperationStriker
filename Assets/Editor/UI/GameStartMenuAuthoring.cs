using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class GameStartMenuAuthoring
{
    private const string BackgroundPath = "Assets/UI/MainMenuBackground.png";
    private const string PrefabPath = "Assets/Resources/UI/GameStartMenu.prefab";
    private const string FontPath = "Assets/Resources/UI/Fonts/MenuChinese SDF.asset";
    private const string SourceFontPath = "Assets/Resources/UI/Fonts/NotoSansCJKsc-Regular.otf";
    private static string PreviewDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
        "陷阱素材文件夹", "GameStartMenu", "command-lobby");
    private static readonly string RuntimeLabels = "继续游戏0123456789,.%" + GameStartMenuView.MapLoadingMessage
        + GameStartMenuView.EmptyMapMessage + GameStartMenuView.PauseTitle + GameStartMenuView.PauseDescription
        + GameStartMenuView.PauseQuitLabel + GameStartMenuView.PauseFooter + GameStartMenuView.TrapShopRuntimeLabels
        + GameStartMenuView.TrapPurchaseQuestion + " · 设置大厅地图选择雷鸣工厂双层设施地空防守陷阱图鉴返回大厅返回主陷阱"
        + GameStartMenuView.CharacterRuntimeLabels + PlayableCharacterCatalog.DisplayText;

    [MenuItem("Tools/行动打击/生成战术主菜单")]
    public static void Generate()
    {
        EnsureFolder("Assets/UI"); EnsureFolder("Assets/Resources"); EnsureFolder("Assets/Resources/UI");
        TMP_FontAsset font = EnsureChineseFont();
        TextureImporter importer = AssetImporter.GetAtPath(BackgroundPath) as TextureImporter;
        if (importer != null) { importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single; importer.mipmapEnabled = false; importer.wrapMode = TextureWrapMode.Clamp; importer.filterMode = FilterMode.Bilinear; importer.SaveAndReimport(); }
        Sprite background = AssetDatabase.LoadAssetAtPath<Sprite>(BackgroundPath);
        if (background == null) throw new System.InvalidOperationException("Missing menu Sprite: " + BackgroundPath);
        GameObject root = new GameObject("Game Start Menu");
        try
        {
            GameStartMenuView.BuildLayout(root, background);
            string characters = string.Concat(root.GetComponentsInChildren<TextMeshProUGUI>(true).Select(t => t.text)) + RuntimeLabels;
            if (!font.TryAddCharacters(characters.Replace("\n", string.Empty), out string missing))
                throw new InvalidOperationException("Chinese menu font is missing characters: " + missing);
            SaveFontSubAssets(font);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally { Object.DestroyImmediate(root); }
        AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
    }

    [MenuItem("Tools/行动打击/验证战术主菜单")]
    public static void Validate()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null || prefab.GetComponent<Canvas>() == null || prefab.GetComponent<GameStartMenuView>() == null)
            throw new System.InvalidOperationException("Menu prefab is missing or incomplete: " + PrefabPath);
        if (prefab.transform.Find("Map Panel") == null
            || prefab.transform.Find("Map Panel/Map Viewport/Map List") == null
            || prefab.transform.Find("Map Panel/Map Back") == null)
            throw new InvalidOperationException("Menu prefab is missing the map selection page.");
        if (prefab.transform.Find("Main Panel/Primary Action") == null
            || prefab.transform.Find("Main Panel/Map Selection") != null)
            throw new InvalidOperationException("Enter the map selection page through the main menu's primary action.");
        Transform statistics = prefab.transform.Find("Statistics Panel");
        if (statistics == null || statistics.gameObject.activeSelf
            || prefab.transform.Find("Main Panel/Statistics") == null
            || statistics.Find("Statistics Back") == null)
            throw new InvalidOperationException("Menu prefab is missing saved-game statistics.");
        Transform resources = prefab.transform.Find("Strategic Resources");
        Transform loadout = prefab.transform.Find("Weapon Loadout Panel");
        if (prefab.transform.Find("Main Panel/Weapon Loadout") == null || loadout == null || loadout.gameObject.activeSelf
            || loadout.Find("Loadout Back") == null)
            throw new InvalidOperationException("Menu prefab is missing the weapon loadout page.");
        Transform codex = prefab.transform.Find("Trap Codex Panel");
        Transform codexGrid = prefab.transform.Find("Trap Codex Panel/Trap Codex Main List/Trap Codex Viewport/Trap Codex Main Grid");
        Transform codexPages = codex?.Find("Trap Codex Detail Pages");
        if (prefab.transform.Find("Main Panel/Trap Codex") == null || codex == null || codex.gameObject.activeSelf
            || codex.Find("Trap Codex Back") == null || codexGrid == null || codexGrid.childCount != 0
            || codexPages == null || codexPages.childCount != 0)
            throw new InvalidOperationException("Menu prefab must contain the empty trap codex layout.");
        Transform shop = prefab.transform.Find("Trap Shop Panel");
        Transform shopGrid = shop?.Find("Trap Codex Viewport/Trap Shop Grid");
        if (prefab.transform.Find("Main Panel/Trap Shop") == null || shop == null || shop.gameObject.activeSelf
            || shop.Find("Trap Shop Back") == null || shopGrid == null || shopGrid.childCount != 0)
            throw new InvalidOperationException("Menu prefab must contain the empty trap shop layout.");
        Transform confirmation = prefab.transform.Find("Trap Purchase Confirmation");
        if (confirmation == null || confirmation.gameObject.activeSelf || confirmation.GetComponent<Image>()?.raycastTarget != true
            || confirmation.Find("Dialog/Cancel Purchase")?.GetComponent<Button>() == null
            || confirmation.Find("Dialog/Confirm Purchase")?.GetComponent<Button>() == null
            || shop.GetComponent<CanvasGroup>() == null)
            throw new InvalidOperationException("Menu prefab must contain the modal purchase confirmation.");
        Transform characterEntry = prefab.transform.Find("Character Entry");
        Transform characterPanel = prefab.transform.Find("Character Panel");
        Transform characterList = characterPanel?.Find("Character Viewport/Character List");
        if (characterEntry == null || characterEntry.GetComponent<Button>() == null
            || characterEntry.Find("Character Name")?.GetComponent<TextMeshProUGUI>() == null
            || prefab.transform.Find("Main Panel/Character Entry") != null
            || characterPanel == null || characterPanel.gameObject.activeSelf
            || characterPanel.Find("Confirm Character")?.GetComponent<Button>() == null
            || characterPanel.Find("Character Back")?.GetComponent<Button>() == null
            || characterList == null || characterList.childCount != 0)
            throw new InvalidOperationException("Menu prefab is missing the character selection entry or panel.");

        var resourcesValue = new SerializedObject(prefab.GetComponent<GameStartMenuView>())
            .FindProperty("strategicResourcesValue").objectReferenceValue as TextMeshProUGUI;
        if (resources == null || resourcesValue == null || !resourcesValue.transform.IsChildOf(resources))
            throw new InvalidOperationException("Menu prefab is missing the strategic resources balance.");
        var maps = MapSceneCatalog.GetMaps();
        if (maps.Count != UnityEngine.SceneManagement.SceneManager.sceneCountInBuildSettings || maps.Count == 0)
            throw new InvalidOperationException("Build Settings map catalog is empty or inconsistent.");
        if (AssetDatabase.LoadAssetAtPath<Sprite>(BackgroundPath) == null)
            throw new System.InvalidOperationException("Menu background is missing: " + BackgroundPath);
        TMP_FontAsset font = Resources.Load<TMP_FontAsset>(GameStartMenuView.MenuFontResourcePath);
        if (font == null || font.sourceFontFile == null)
            throw new InvalidOperationException("Chinese menu font or bundled source font is missing.");
        if (font.atlasPopulationMode != AtlasPopulationMode.Dynamic)
            throw new InvalidOperationException("Menu font must retain dynamic glyph support for future Chinese text.");
        TextMeshProUGUI[] labels = prefab.GetComponentsInChildren<TextMeshProUGUI>(true);
        if (labels.Length == 0) throw new InvalidOperationException("Menu prefab has no text labels.");
        foreach (TextMeshProUGUI label in labels)
        {
            if (label.font != font) throw new InvalidOperationException("Menu label uses the wrong font: " + label.text);
            ValidateCharacters(font, label.text);
        }
        ValidateCharacters(font, RuntimeLabels);
        ValidateTrapPages(prefab, font);
        string output = Path.Combine(PreviewDirectory, "font-validation.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        File.WriteAllText(output, "PASS: bundled Chinese font covers all " + labels.Length + " menu labels, including inactive settings and resume text.\nFont: " + font.name + "\n" + string.Join("\n", labels.Select(t => t.text)) + "\n继续游戏\n");
        Debug.Log("Tactical menu Chinese font validation passed. " + output);
    }

    private static void ValidateTrapPages(GameObject prefab, TMP_FontAsset font)
    {
        GameObject root = Object.Instantiate(prefab);
        try
        {
            GameStartMenuView view = root.GetComponent<GameStartMenuView>();
            view.ShowTrapCodexList();
            Transform codex = root.transform.Find("Trap Codex Panel");
            Transform list = codex.Find("Trap Codex Main List");
            Transform grid = list.Find("Trap Codex Viewport/Trap Codex Main Grid");
            Transform pages = codex.Find("Trap Codex Detail Pages");
            var catalog = Resources.Load<TrapUpgradeCatalog>(TrapUpgradeCatalog.ResourcePath);
            if (catalog == null) throw new InvalidOperationException("Trap upgrade catalog is missing.");
            var branches = catalog.Entries.SelectMany(entry => entry.branches
                .Where(branch => TrapUpgradeRuntime.IsImplementedBranch(entry.trapId, branch))
                .Select(branch => new { entry.trapId, Branch = branch })).ToLookup(item => item.trapId, item => item.Branch);
            var branchIds = branches.SelectMany(group => group).Select(branch => branch.branchId).ToHashSet();
            var definitions = Resources.LoadAll<TrapDefinition>(string.Empty)
                .Where(definition => definition.Prefab != null && !string.IsNullOrWhiteSpace(definition.TrapId)
                    && !branchIds.Contains(definition.TrapId))
                .GroupBy(definition => definition.TrapId).Select(group => group.First()).ToArray();
            if (definitions.Length == 0 || grid.childCount != definitions.Length || pages.childCount != definitions.Length)
                throw new InvalidOperationException("Trap codex does not match the available trap definitions.");

            int branchCount = 0;
            foreach (TrapDefinition definition in definitions)
            {
                string id = definition.TrapId;
                ValidateCodexIcon(grid, "Trap Card " + id, definition.MenuIcon);
                Transform details = pages.Find("Trap Codex Details " + id);
                grid.Find("Trap Card " + id).GetComponent<Button>().onClick.Invoke();
                Transform entries = details?.Find("Trap Codex Viewport/Trap Codex Entries " + id);
                if (entries == null || list.gameObject.activeSelf || !details.gameObject.activeSelf
                    || entries.childCount != 1 + branches[id].Count())
                    throw new InvalidOperationException("Trap codex details have the wrong entries for " + id);
                ValidateCodexIcon(entries, "Trap Card " + id, definition.MenuIcon);
                foreach (TrapUpgradeCatalog.Branch branch in branches[id])
                {
                    string cardName = "Trap Branch Card " + branch.branchId;
                    ValidateCodexIcon(entries, cardName, branch.menuIcon);
                    Transform badge = entries.Find(cardName + "/Branch Locked Badge");
                    if (badge == null || badge.gameObject.activeSelf == GameSaveSystem.IsTrapBranchUnlocked(id, branch.branchId))
                        throw new InvalidOperationException("Trap codex has the wrong unlock state for " + branch.branchId);
                    branchCount++;
                }
                details.Find("Trap Codex Back To List").GetComponent<Button>().onClick.Invoke();
                if (details.gameObject.activeSelf || !list.gameObject.activeSelf)
                    throw new InvalidOperationException("Trap codex did not return to the list for " + id);
            }
            if (branchCount != branches.Sum(group => group.Count()))
                throw new InvalidOperationException("A configured trap branch has no base entry in the codex.");
            foreach (TextMeshProUGUI label in codex.GetComponentsInChildren<TextMeshProUGUI>(true))
                ValidateCharacters(font, label.text);
            Debug.Log($"TRAP_CODEX_ICON_VALIDATION_PASS: {definitions.Length} traps, {branchCount} branches.");

            view.SetState(false, false, false, 1f, true, false, MapSceneCatalog.GetMaps(), showCharacters: true);
            view.ShowCharacters(PlayableCharacterCatalog.Selected, PlayableCharacterCatalog.Selected.Id);
            Transform roster = root.transform.Find("Character Panel/Character Viewport/Character List");
            int implementedCount = PlayableCharacterCatalog.Implemented.Count;
            if (implementedCount == 0 || roster.childCount != implementedCount)
                throw new InvalidOperationException("Character selection does not match the implemented characters.");
            foreach (PlayableCharacterDefinition character in PlayableCharacterCatalog.Implemented)
            {
                Transform card = roster.Find("Character Option " + character.Id);
                if (card == null || card.Find("Character Badge")?.gameObject.activeInHierarchy != true
                    || card.Find("Character Badge/Badge Label")?.GetComponent<TextMeshProUGUI>().text != GameStartMenuView.CharacterCurrentLabel)
                    throw new InvalidOperationException("Character selection is missing the current state for " + character.Id);
                foreach (TextMeshProUGUI label in card.GetComponentsInChildren<TextMeshProUGUI>(true))
                    ValidateCharacters(font, label.text);
            }
            Debug.Log($"CHARACTER_SELECTION_VALIDATION_PASS: {implementedCount} implemented characters.");

            view.SetState(false, false, false, 1f, true, false, MapSceneCatalog.GetMaps(), showTrapShop: true);
            Transform shopGrid = root.transform.Find("Trap Shop Panel/Trap Codex Viewport/Trap Shop Grid");
            if (shopGrid.childCount != branchCount)
                throw new InvalidOperationException("Trap shop does not match the implemented branches.");
            Transform confirmation = root.transform.Find("Trap Purchase Confirmation");
            var prompt = confirmation.Find("Dialog/Purchase Prompt").GetComponent<TextMeshProUGUI>();
            CanvasGroup shopInput = root.transform.Find("Trap Shop Panel").GetComponent<CanvasGroup>();
            bool affordable = GameSaveSystem.Current.StrategicResources >= GameSaveSystem.TrapBranchPrice;
            foreach (var group in branches)
                foreach (TrapUpgradeCatalog.Branch branch in group)
                {
                    Button buy = shopGrid.Find("Trap Branch Card " + branch.branchId + "/Purchase Branch")?.GetComponent<Button>();
                    bool unlocked = GameSaveSystem.IsTrapBranchUnlocked(group.Key, branch.branchId);
                    if (buy == null || buy.interactable != (!unlocked && affordable))
                        throw new InvalidOperationException("Trap shop has the wrong purchase state for " + branch.branchId);
                    ValidateCharacters(font, buy.GetComponentInChildren<TextMeshProUGUI>().text);
                    view.ShowTrapPurchaseConfirmation(branch.displayName);
                    if (!confirmation.gameObject.activeInHierarchy || shopInput.interactable || shopInput.blocksRaycasts
                        || !prompt.text.Contains(branch.displayName) || !prompt.text.Contains(GameSaveSystem.TrapBranchPrice.ToString("N0")))
                        throw new InvalidOperationException("Trap purchase confirmation is incomplete for " + branch.branchId);
                    ValidateCharacters(font, prompt.text);
                    view.HideTrapPurchaseConfirmation();
                    if (confirmation.gameObject.activeSelf || !shopInput.interactable || !shopInput.blocksRaycasts)
                        throw new InvalidOperationException("Trap shop did not restore input after dismissing confirmation.");
                }
            Debug.Log($"TRAP_SHOP_LAYOUT_VALIDATION_PASS: {branchCount} branches.");
        }
        finally { Object.DestroyImmediate(root); }
    }

    private static void ValidateCodexIcon(Transform grid, string cardName, Sprite expected)
    {
        Image icon = grid.Find(cardName + "/Trap Icon")?.GetComponent<Image>();
        if (expected == null || icon == null || !icon.enabled || icon.sprite != expected)
            throw new InvalidOperationException("Trap codex Sprite does not match its source: " + cardName);
    }

    public static void GenerateAndValidate()
    {
        Generate();
        Validate();
        RenderFontPreview();
    }

    [MenuItem("Tools/行动打击/预览战术菜单")]
    private static void RenderFontPreview()
    {
        var scene = EditorSceneManager.NewPreviewScene();
        RenderTexture previous = RenderTexture.active;
        var target = new RenderTexture(1339, 753, 24);
        var pixels = new Texture2D(1339, 753, TextureFormat.RGB24, false);
        try
        {
            GameObject root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
            var cameraObject = new GameObject("Menu Font Preview Camera", typeof(Camera));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cameraObject, scene);
            Camera camera = cameraObject.GetComponent<Camera>();
            camera.scene = scene;
            camera.targetTexture = target;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            Canvas canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1f;
            var view = root.GetComponent<GameStartMenuView>();
            string directory = PreviewDirectory;
            Directory.CreateDirectory(directory);
            string[] names = { "font-main-menu.png", "font-settings.png", "font-map-selection.png",
                "pause-menu.png", "pause-settings.png", "font-statistics.png", "weapon-loadout.png",
                "trap-codex.png", "trap-codex-xm777.png", "trap-codex-sentry.png", "trap-shop.png", "trap-shop-confirmation.png",
                "character-select.png" };
            for (int page = 0; page < names.Length; page++)
            {
                bool paused = page == 3 || page == 4;
                bool showCodex = page >= 7 && page <= 9;
                bool showCharacters = page == 12;
                if (showCharacters) view.HideTrapPurchaseConfirmation();
                camera.backgroundColor = paused ? new Color(.25f, .32f, .38f) : Color.black;
                view.SetState(paused, page == 1 || page == 4, page == 2, 1f, true, false,
                    MapSceneCatalog.GetMaps(), page == 5, page == 6, showCodex, page == 10 || page == 11, showCharacters);
                if (showCharacters)
                    view.ShowCharacters(PlayableCharacterCatalog.Selected, PlayableCharacterCatalog.Selected.Id);
                if (page == 11)
                {
                    TrapUpgradeCatalog catalog = Resources.Load<TrapUpgradeCatalog>(TrapUpgradeCatalog.ResourcePath);
                    TrapUpgradeCatalog.Branch branch = catalog.Entries.SelectMany(entry => entry.branches
                        .Where(candidate => TrapUpgradeRuntime.IsImplementedBranch(entry.trapId, candidate))).FirstOrDefault();
                    if (branch != null) view.ShowTrapPurchaseConfirmation(branch.displayName);
                }
                if (showCodex)
                {
                    view.ShowTrapCodexList();
                    string trapId = page == 8 ? "xm777" : page == 9 ? "auto_sentry_turret" : null;
                    if (trapId != null)
                        root.transform.Find("Trap Codex Panel/Trap Codex Main List/Trap Codex Viewport/Trap Codex Main Grid/Trap Card " + trapId)
                            ?.GetComponent<Button>().onClick.Invoke();
                }
                if (page == 6)
                {
                    var sample = new PlayerWeaponLoadout();
                    foreach (string id in new[] { "M1911", "X18", "AK", "Mk14EBR", "MGX5" })
                        sample.AddWeapon(id, PlayerWeaponCategories.FromClass(WeaponDamageStats.DefaultsFor(id).WeaponClass));
                    sample.Restore();
                    view.ShowWeapons(sample);
                }
                Canvas.ForceUpdateCanvases();
                foreach (TextMeshProUGUI text in root.GetComponentsInChildren<TextMeshProUGUI>()) text.ForceMeshUpdate();
                camera.Render();
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                pixels.Apply();
                string name = names[page];
                File.WriteAllBytes(Path.Combine(directory, name), pixels.EncodeToPNG());
            }
        }
        finally
        {
            RenderTexture.active = previous;
            EditorSceneManager.ClosePreviewScene(scene);
            Object.DestroyImmediate(pixels);
            target.Release();
            Object.DestroyImmediate(target);
        }
    }

    private static TMP_FontAsset EnsureChineseFont()
    {
        AssetDatabase.ImportAsset(SourceFontPath, ImportAssetOptions.ForceSynchronousImport);
        Font source = AssetDatabase.LoadAssetAtPath<Font>(SourceFontPath);
        if (source == null) throw new InvalidOperationException("Missing bundled Chinese font: " + SourceFontPath);
        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if (font != null) return font;
        font = TMP_FontAsset.CreateFontAsset(source);
        font.name = "MenuChinese SDF";
        font.isMultiAtlasTexturesEnabled = true;
        AssetDatabase.CreateAsset(font, FontPath);
        return font;
    }

    private static void SaveFontSubAssets(TMP_FontAsset font)
    {
        if (!AssetDatabase.Contains(font.material)) AssetDatabase.AddObjectToAsset(font.material, font);
        EditorUtility.SetDirty(font.material);
        foreach (Texture2D atlas in font.atlasTextures)
        {
            if (atlas == null) continue;
            if (!AssetDatabase.Contains(atlas)) AssetDatabase.AddObjectToAsset(atlas, font);
            EditorUtility.SetDirty(atlas);
        }
        EditorUtility.SetDirty(font);
    }

    private static void ValidateCharacters(TMP_FontAsset font, string text)
    {
        foreach (char character in text)
            if (!char.IsWhiteSpace(character) && !font.HasCharacter(character, false, true))
                throw new InvalidOperationException("Chinese menu font is missing U+" + ((int)character).ToString("X4") + ": " + character);
    }

    private static void EnsureFolder(string path)
    { if (AssetDatabase.IsValidFolder(path)) return; int split = path.LastIndexOf('/'); if (split <= 0) throw new System.InvalidOperationException(path); string parent = path.Substring(0, split); EnsureFolder(parent); AssetDatabase.CreateFolder(parent, path.Substring(split + 1)); }
}
