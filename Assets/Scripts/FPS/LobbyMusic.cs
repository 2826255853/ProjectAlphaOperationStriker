using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Networking;

[RequireComponent(typeof(AudioSource))]
internal sealed class LobbyMusic : MonoBehaviour
{
    private static readonly StringComparer FileNames = StringComparer.OrdinalIgnoreCase;
    private readonly HashSet<string> failedTracks = new(FileNames);
    private readonly List<string> order = new();
    private LobbyMusicLibrary library;
    private AudioSource source;
    private UnityWebRequest request;
    private UnityWebRequestAsyncOperation download;
    private int currentIndex = -1;
    private int loadDirection;
    private bool wrapOnLoadFailure;
    private bool lobbyActive;
    private bool playRequested;
    private bool startedClip;
    private bool playlistEnded;

    internal static LobbyMusic Instance { get; private set; }
    internal event Action Changed;
    internal string Folder => library.Folder;
    internal bool ScanFailed => library.ScanFailed;
    internal bool Loading => request != null;
    internal bool PlayRequested => playRequested;
    internal bool CanResume => startedClip;
    internal bool PlaylistEnded => playlistEnded;
    internal string CurrentTrack => currentIndex >= 0 ? order[currentIndex] : null;
    internal bool HasPlayableTracks => FindTrack(0, 1, false) >= 0;
    internal bool HasTrackErrors => failedTracks.Count != 0;
    internal bool IsAvailable(string name) => library.TryGetPath(name, out _);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        if (Instance == null) new GameObject("Lobby Music").AddComponent<LobbyMusic>();
    }

    private void Awake()
    {
        Instance = this;
        DontDestroyOnLoad(gameObject);
        source = GetComponent<AudioSource>();
        source.playOnAwake = false;
        source.ignoreListenerPause = true;
        library = new LobbyMusicLibrary();
        ApplyPlaylist(library.CreateDraft());
    }

    internal void SetLobbyActive(bool active)
    {
        if (lobbyActive == active) return;
        lobbyActive = active;
        UpdatePlayback();
    }

    internal void TogglePlayback()
    {
        if (!lobbyActive) return;
        if (playRequested)
        {
            playRequested = false;
        }
        else
        {
            if (!HasPlayableTracks) return;
            playRequested = true;
            if (playlistEnded || currentIndex < 0) SelectTrack(FindTrack(0, 1, false));
        }
        UpdatePlayback();
        Changed?.Invoke();
    }

    internal void Skip(int direction)
    {
        if (!lobbyActive || !HasPlayableTracks) return;
        int start = currentIndex < 0 ? (direction > 0 ? 0 : order.Count - 1) : currentIndex + direction;
        SelectTrack(FindTrack(start, direction, true), direction, true);
    }

    internal List<LobbyMusicLibrary.Track> CreateDraft() => library.CreateDraft();

    internal void Rescan()
    {
        library.Scan();
        failedTracks.Clear();
        ApplyPlaylist(library.CreateDraft());
    }

    internal void SavePlaylist(IReadOnlyList<LobbyMusicLibrary.Track> draft)
    {
        library.Save(draft);
        ApplyPlaylist(draft);
    }

    private void ApplyPlaylist(IEnumerable<LobbyMusicLibrary.Track> tracks)
    {
        string previous = CurrentTrack;
        order.Clear();
        order.AddRange(tracks.Where(track => track.enabled).Select(track => track.fileName));
        currentIndex = order.FindIndex(name => FileNames.Equals(name, previous) && CanPlay(name));
        if (currentIndex < 0) SelectTrack(FindTrack(0, 1, false));
        else Changed?.Invoke();
    }

    private bool CanPlay(string name) => !failedTracks.Contains(name) && IsAvailable(name);

    private int FindTrack(int start, int step, bool wrap)
    {
        for (int i = 0, index = start; i < order.Count; i++, index += step)
        {
            if (wrap) index = (index + order.Count) % order.Count;
            else if (index < 0 || index >= order.Count) break;
            if (CanPlay(order[index])) return index;
        }
        return -1;
    }

    private void SelectTrack(int index, int direction = 1, bool wrap = false)
    {
        DisposeRequest();
        StopClip();
        if (source.clip != null) Destroy(source.clip);
        source.clip = null;
        playlistEnded = false;
        currentIndex = index;
        loadDirection = direction;
        wrapOnLoadFailure = wrap;
        while (currentIndex >= 0)
        {
            string name = CurrentTrack;
            if (library.TryGetPath(name, out string path))
            {
                try
                {
                    // Unity's file requests decode a bare '+' as a space.
                    string uri = new Uri(path).AbsoluteUri.Replace("+", "%2B");
                    request = UnityWebRequestMultimedia.GetAudioClip(uri, LobbyMusicLibrary.GetAudioType(path));
                    download = request.SendWebRequest();
                    break;
                }
                catch (Exception exception) when (exception is ArgumentException || exception is InvalidOperationException || exception is UriFormatException)
                {
                    RejectTrack(name, exception.Message);
                    DisposeRequest();
                }
            }
            else failedTracks.Add(name);
            currentIndex = FindTrack(currentIndex + direction, direction, wrap);
        }
        if (currentIndex < 0) playRequested = false;
        Changed?.Invoke();
    }

    private void Update()
    {
        if (download != null && download.isDone) FinishDownload();
        if (!lobbyActive || !playRequested || !startedClip || source.isPlaying) return;

        int next = FindTrack(currentIndex + 1, 1, false);
        if (next >= 0) SelectTrack(next);
        else EndPlaylist();
    }

    private void FinishDownload()
    {
        string failure = request.error;
        AudioClip clip = null;
        try
        {
            if (request.result == UnityWebRequest.Result.Success)
                clip = DownloadHandlerAudioClip.GetContent(request);
        }
        catch (InvalidOperationException exception)
        {
            failure = exception.Message;
        }
        finally
        {
            DisposeRequest();
        }
        if (clip != null && clip.samples > 0 && clip.loadState != AudioDataLoadState.Failed)
        {
            source.clip = clip;
            UpdatePlayback();
            Changed?.Invoke();
            return;
        }

        if (clip != null) Destroy(clip);
        RejectTrack(CurrentTrack, failure ?? "No audio samples decoded.");
        int next = FindTrack(currentIndex + loadDirection, loadDirection, wrapOnLoadFailure);
        if (next >= 0) SelectTrack(next, loadDirection, wrapOnLoadFailure);
        else
        {
            currentIndex = -1;
            EndPlaylist();
        }
    }

    private void RejectTrack(string name, string reason)
    {
        failedTracks.Add(name);
        Debug.LogWarning($"Could not load lobby music '{name}': {reason}");
    }

    private void EndPlaylist()
    {
        StopClip();
        playlistEnded = true;
        playRequested = false;
        Changed?.Invoke();
    }

    private void UpdatePlayback()
    {
        if (source.clip == null) return;
        if (!lobbyActive || !playRequested)
        {
            if (source.isPlaying) source.Pause();
        }
        else if (!source.isPlaying)
        {
            if (startedClip) source.UnPause();
            else source.Play();
            startedClip = true;
        }
    }

    private void StopClip()
    {
        source.Stop();
        startedClip = false;
    }

    private void DisposeRequest()
    {
        request?.Dispose();
        request = null;
        download = null;
    }

    private void OnDestroy()
    {
        DisposeRequest();
        if (source != null && source.clip != null) Destroy(source.clip);
        if (Instance == this) Instance = null;
    }
}
