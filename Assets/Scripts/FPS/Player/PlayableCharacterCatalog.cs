using System.Collections.Generic;
using UnityEngine;

/// <summary>One selectable operator shown in the lobby.</summary>
public sealed class PlayableCharacterDefinition
{
    public string Id { get; }
    public string DisplayName { get; }
    public string RoleName { get; }
    public string Description { get; }
    public bool Implemented { get; }

    public PlayableCharacterDefinition(string id, string displayName, string roleName, string description, bool implemented = true)
    {
        Id = id;
        DisplayName = displayName;
        RoleName = roleName;
        Description = description;
        Implemented = implemented;
    }
}

/// <summary>Source of truth for the lobby character selection.</summary>
public static class PlayableCharacterCatalog
{
    public const string DefaultCharacterId = "alpha_striker";
    public const string SelectedPreferenceKey = "PlayerCharacter.SelectedId";
    public const string RuntimeLabels = "当前角色已选择角色选择仅显示已实现角色确认后应用到开局";

    // Only characters that are actually playable belong here. Locked or future
    // operators are intentionally not listed and have no gameplay assets yet.
    private static readonly PlayableCharacterDefinition[] Characters =
    {
        new PlayableCharacterDefinition(
            DefaultCharacterId,
            "阿尔法突击手",
            "前线突击",
            "阿尔法项目一线作战人员，装备制式武器，负责阵地防御与陷阱部署。")
    };

    private static readonly List<PlayableCharacterDefinition> implemented = BuildImplemented();

    public static IReadOnlyList<PlayableCharacterDefinition> Implemented => implemented;

    public static PlayableCharacterDefinition Selected =>
        Resolve(PlayerPrefs.GetString(SelectedPreferenceKey, DefaultCharacterId));

    public static string DisplayText
    {
        get
        {
            string text = RuntimeLabels;
            foreach (PlayableCharacterDefinition character in implemented)
                text += character.DisplayName + character.RoleName + character.Description;
            return text;
        }
    }

    public static bool IsImplemented(string characterId) => Find(characterId) != null;

    public static PlayableCharacterDefinition Resolve(string characterId)
    {
        return Find(characterId) ?? implemented[0];
    }

    public static bool TrySelect(string characterId)
    {
        PlayableCharacterDefinition character = Find(characterId);
        if (character == null) return false;
        PlayerPrefs.SetString(SelectedPreferenceKey, character.Id);
        PlayerPrefs.Save();
        return true;
    }

    private static PlayableCharacterDefinition Find(string characterId)
    {
        if (string.IsNullOrEmpty(characterId)) return null;
        foreach (PlayableCharacterDefinition character in implemented)
            if (character.Id == characterId) return character;
        return null;
    }

    private static List<PlayableCharacterDefinition> BuildImplemented()
    {
        var result = new List<PlayableCharacterDefinition>();
        foreach (PlayableCharacterDefinition character in Characters)
            if (character.Implemented) result.Add(character);
        return result;
    }
}
