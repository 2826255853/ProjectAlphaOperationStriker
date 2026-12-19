using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

internal sealed class LobbyMusicLibrary
{
    private const string PreferencesKey = "LobbyMusic.Playlist.v1";
    private static readonly StringComparer FileNames = StringComparer.OrdinalIgnoreCase;

    [Serializable]
    internal sealed class Track
    {
        public string fileName;
        public bool enabled;
    }

    [Serializable]
    private sealed class Playlist
    {
        public List<Track> tracks = new();
    }

    private readonly Dictionary<string, string> files = new(FileNames);
    private Playlist saved;

    internal string Folder { get; } = Path.Combine(Application.persistentDataPath, "LobbyMusic");
    internal bool ScanFailed { get; private set; }

    internal LobbyMusicLibrary()
    {
        try
        {
            saved = JsonUtility.FromJson<Playlist>(PlayerPrefs.GetString(PreferencesKey, "{}"));
        }
        catch (ArgumentException)
        {
            Debug.LogWarning("Ignoring invalid lobby music settings.");
        }
        saved ??= new Playlist();
        Scan();
    }

    internal void Scan()
    {
        files.Clear();
        ScanFailed = false;
        try
        {
            Directory.CreateDirectory(Folder);
            string[] paths = Directory.GetFiles(Folder);
            Array.Sort(paths, (left, right) =>
            {
                int insensitiveOrder = FileNames.Compare(left, right);
                return insensitiveOrder != 0 ? insensitiveOrder : StringComparer.Ordinal.Compare(left, right);
            });
            foreach (string path in paths)
                if (GetAudioType(path) != AudioType.UNKNOWN)
                    files.TryAdd(Path.GetFileName(path), path);
        }
        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
        {
            ScanFailed = true;
            Debug.LogWarning($"Could not scan lobby music folder: {exception.Message}");
        }
    }

    internal List<Track> CreateDraft()
    {
        var result = new List<Track>();
        var seen = new HashSet<string>(FileNames);
        if (saved.tracks != null)
            foreach (Track track in saved.tracks)
                if (track != null && !string.IsNullOrEmpty(track.fileName) && seen.Add(track.fileName))
                    result.Add(new Track { fileName = track.fileName, enabled = track.enabled });

        var found = new List<string>(files.Keys);
        found.Sort(FileNames);
        foreach (string name in found)
            if (seen.Add(name)) result.Add(new Track { fileName = name, enabled = true });

        return result;
    }

    internal void Save(IReadOnlyList<Track> tracks)
    {
        var next = new Playlist();
        foreach (Track track in tracks)
            next.tracks.Add(new Track { fileName = track.fileName, enabled = track.enabled });
        PlayerPrefs.SetString(PreferencesKey, JsonUtility.ToJson(next));
        PlayerPrefs.Save();
        saved = next;
    }

    internal bool TryGetPath(string name, out string path) => files.TryGetValue(name, out path) && File.Exists(path);

    internal static AudioType GetAudioType(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".wav" => AudioType.WAV,
        ".ogg" => AudioType.OGGVORBIS,
        ".mp3" => AudioType.MPEG,
        _ => AudioType.UNKNOWN
    };
}
