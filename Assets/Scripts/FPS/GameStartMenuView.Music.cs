using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class GameStartMenuView
{
    private sealed class MusicRow
    {
        public RectTransform rect;
        public TextMeshProUGUI label;
        public Button up;
        public Button down;
    }

    private readonly Dictionary<LobbyMusicLibrary.Track, MusicRow> musicRows = new();
    private LobbyMusic music;
    private GameObject musicTransport;
    private TextMeshProUGUI nowPlaying;
    private TextMeshProUGUI musicStatus;
    private Button previousTrack;
    private Button nextTrack;
    private Button togglePlayback;
    private TextMeshProUGUI playbackLabel;
    private TextMeshProUGUI playlistStatus;
    private ScrollRect playlistScroll;
    private Button savePlaylist;
    private List<LobbyMusicLibrary.Track> playlistDraft;

    private void InitializeMusic()
    {
        music = LobbyMusic.Instance;
        if (music == null) return;
        BuildMusicTransport();
        BuildPlaylistEditor();
        music.Changed += RefreshMusicTransport;
        RefreshMusicTransport();
    }

    private void OnDestroy()
    {
        if (music != null) music.Changed -= RefreshMusicTransport;
    }

    private void ShowMusicPanels(bool showTransport, bool showEditor)
    {
        if (music == null) return;
        musicTransport.SetActive(showTransport);
        if (showEditor && playlistDraft == null)
        {
            music.Rescan();
            playlistDraft = music.CreateDraft();
            BuildPlaylistRows();
            ShowPlaylistStatus();
        }
        else if (!showEditor) playlistDraft = null;
    }

    private void BuildMusicTransport()
    {
        Transform card = Image(transform, "Lobby Music Controls", Vector2.right, Vector2.right,
            new Vector2(-542, 42), new Vector2(-44, 214), null, Panel).transform;
        musicTransport = card.gameObject;
        Image(card, "Accent", Vector2.up, Vector2.up, new Vector2(0, -4), new Vector2(68, 0), null, Cyan);
        musicStatus = Text(card, "大厅音乐", new Vector2(24, -52), new Vector2(-24, -16), 21, Cyan);
        nowPlaying = Text(card, string.Empty, new Vector2(24, -93), new Vector2(-24, -48), 27, Body);
        ConfigureFileLabel(nowPlaying);
        previousTrack = MusicButton(card, "Previous Track", 24, -108, 134, "上一首", () => music.Skip(-1));
        togglePlayback = MusicButton(card, "Toggle Playback", 168, -108, 162, "播放", music.TogglePlayback, Amber);
        playbackLabel = togglePlayback.GetComponentInChildren<TextMeshProUGUI>();
        nextTrack = MusicButton(card, "Next Track", 340, -108, 134, "下一首", () => music.Skip(1));
        musicTransport.SetActive(false);
    }

    private void RefreshMusicTransport()
    {
        bool playable = music.HasPlayableTracks;
        previousTrack.interactable = nextTrack.interactable = playable;
        togglePlayback.interactable = playable || music.PlayRequested;
        playbackLabel.text = music.PlayRequested ? "暂停" : music.CanResume ? "继续" : "播放";
        string status = music.PlaylistEnded && playable ? "已播完" : music.Loading ? "正在加载"
            : music.PlayRequested ? "播放中" : "已暂停";
        musicStatus.text = playable ? $"大厅音乐  /  {status}" : "大厅音乐";
        nowPlaying.text = music.CurrentTrack ?? (music.ScanFailed ? "无法读取音乐文件夹"
            : playable && music.PlaylistEnded ? "再次播放将从列表开头开始"
            : music.HasTrackErrors ? "无法播放可用曲目" : "没有可播放曲目");
    }

    private void BuildPlaylistEditor()
    {
        var rightCenter = new Vector2(1, .5f);
        Transform panel = Image(settingsPanel.transform, "Lobby Music Settings", rightCenter, rightCenter,
            new Vector2(24, -345), new Vector2(864, 345), null, Panel).transform;
        Text(panel, "大厅音乐", new Vector2(40, -98), new Vector2(-40, -34), 42, Color.white).fontStyle = FontStyles.Bold;
        Text(panel, "勾选要播放的曲目，并用上移、下移调整顺序。", new Vector2(40, -144), new Vector2(-40, -98), 23, Body);
        TextMeshProUGUI folder = Text(panel, music.Folder, new Vector2(40, -202), new Vector2(-198, -151), 19, Cyan);
        ConfigureFileLabel(folder);
        MusicButton(panel, "Copy Music Folder", 664, -152, 136, "复制路径", CopyMusicFolder);

        Image viewport = Image(panel, "Playlist Viewport", Vector2.up, Vector2.one,
            new Vector2(40, -568), new Vector2(-40, -218), null, new Color32(12, 18, 22, 242));
        viewport.raycastTarget = true;
        viewport.gameObject.AddComponent<RectMask2D>();
        playlistScroll = viewport.gameObject.AddComponent<ScrollRect>();
        playlistScroll.viewport = viewport.rectTransform;
        playlistScroll.horizontal = false;
        playlistScroll.movementType = ScrollRect.MovementType.Clamped;
        playlistScroll.scrollSensitivity = 58;
        RectTransform content = Obj(viewport.transform, "Playlist Rows").GetComponent<RectTransform>();
        content.anchorMin = Vector2.up;
        content.anchorMax = Vector2.one;
        content.pivot = new Vector2(.5f, 1);
        content.sizeDelta = Vector2.zero;
        var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 4;
        layout.padding = new RectOffset(8, 8, 8, 8);
        layout.childControlHeight = true;
        layout.childControlWidth = true;
        layout.childForceExpandHeight = false;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        playlistScroll.content = content;

        MusicButton(panel, "Rescan Music Folder", 40, -586, 174, "重新扫描", RescanPlaylist);
        savePlaylist = MusicButton(panel, "Save Playlist", 612, -586, 188, "保存列表", SavePlaylist, Amber);
        playlistStatus = Text(panel, string.Empty, new Vector2(40, -681), new Vector2(-40, -642), 20, Body);
    }

    private void CopyMusicFolder()
    {
        GUIUtility.systemCopyBuffer = music.Folder;
        playlistStatus.text = "已复制音乐文件夹路径";
    }

    private void RescanPlaylist()
    {
        if (playlistDraft == null) return;
        music.Rescan();
        var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (LobbyMusicLibrary.Track track in playlistDraft) existing.Add(track.fileName);
        foreach (LobbyMusicLibrary.Track track in music.CreateDraft())
            if (existing.Add(track.fileName)) playlistDraft.Add(track);
        BuildPlaylistRows();
        ShowPlaylistStatus();
    }

    private void BuildPlaylistRows()
    {
        foreach (MusicRow row in musicRows.Values)
        {
            row.rect.gameObject.SetActive(false);
            Destroy(row.rect.gameObject);
        }
        musicRows.Clear();

        foreach (LobbyMusicLibrary.Track track in playlistDraft)
        {
            var rect = Obj(playlistScroll.content, "Playlist Track").GetComponent<RectTransform>();
            rect.gameObject.AddComponent<LayoutElement>().preferredHeight = 54;
            rect.gameObject.AddComponent<Image>().color = Panel;
            var include = Toggle(rect, new Vector2(12, -4), string.Empty);
            ((RectTransform)include.transform).sizeDelta = new Vector2(42, 46);
            include.name = "Include Track";
            include.SetIsOnWithoutNotify(track.enabled);
            include.onValueChanged.AddListener(enabled =>
            {
                track.enabled = enabled;
                playlistStatus.text = "有未保存的更改";
            });
            var label = Text(rect, string.Empty, new Vector2(63, -54), new Vector2(-240, 0), 23, Body);
            ConfigureFileLabel(label);
            var up = MusicButton(rect, "Move Track Up", 526, -5, 104, "上移", () => MoveTrack(track, -1));
            var down = MusicButton(rect, "Move Track Down", 640, -5, 104, "下移", () => MoveTrack(track, 1));
            musicRows.Add(track, new MusicRow { rect = rect, label = label, up = up, down = down });
        }
        RefreshPlaylistRows();
        playlistScroll.verticalNormalizedPosition = 1;
    }

    private void RefreshPlaylistRows()
    {
        for (int i = 0; i < playlistDraft.Count; i++)
        {
            LobbyMusicLibrary.Track track = playlistDraft[i];
            MusicRow row = musicRows[track];
            row.rect.SetSiblingIndex(i);
            row.up.interactable = i > 0;
            row.down.interactable = i + 1 < playlistDraft.Count;
            var prefix = music.IsAvailable(track.fileName) ? string.Empty : "[缺失] ";
            row.label.text = $"{i + 1}. {prefix}{track.fileName}";
        }
        savePlaylist.interactable = playlistDraft.Count > 0;
    }

    private void MoveTrack(LobbyMusicLibrary.Track track, int step)
    {
        int from = playlistDraft.IndexOf(track);
        int to = from + step;
        if (to < 0 || to >= playlistDraft.Count) return;
        (playlistDraft[to], playlistDraft[from]) = (playlistDraft[from], playlistDraft[to]);
        RefreshPlaylistRows();
        playlistStatus.text = "有未保存的更改";
    }

    private void SavePlaylist()
    {
        if (playlistDraft == null) return;
        try
        {
            music.SavePlaylist(playlistDraft);
            playlistStatus.text = "播放列表已保存";
        }
        catch (PlayerPrefsException exception)
        {
            playlistStatus.text = "保存失败，请重试";
            Debug.LogWarning($"Could not save lobby music settings: {exception.Message}");
        }
    }

    private void ShowPlaylistStatus()
    {
        playlistStatus.text = music.ScanFailed ? "无法读取音乐文件夹" : playlistDraft.Count == 0
            ? "将 MP3、OGG 或 WAV 文件放入上方文件夹，再重新扫描。" : "保存后应用到播放列表。";
    }

    private static void ConfigureFileLabel(TextMeshProUGUI label)
    {
        label.richText = false;
        label.parseCtrlCharacters = false;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Ellipsis;
    }

    private static Button MusicButton(Transform parent, string name, float x, float y, float width, string label,
        UnityEngine.Events.UnityAction action, Color? color = null)
    {
        Button button = Button(parent, name, new Vector2(x, y), label, color ?? Body, width);
        ((RectTransform)button.transform).sizeDelta = new Vector2(width, 44);
        var caption = button.GetComponentInChildren<TextMeshProUGUI>();
        caption.alignment = TextAlignmentOptions.Center;
        caption.rectTransform.offsetMin = Vector2.zero;
        caption.rectTransform.offsetMax = Vector2.zero;
        button.onClick.AddListener(action);
        return button;
    }
}
