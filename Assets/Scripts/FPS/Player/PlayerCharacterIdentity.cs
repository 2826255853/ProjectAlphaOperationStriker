using UnityEngine;
using KINEMATION.FPSAnimationPack.Scripts.Player;

/// <summary>Records which lobby character was applied to the spawned player.</summary>
[DisallowMultipleComponent]
public sealed class PlayerCharacterIdentity : MonoBehaviour
{
    public PlayableCharacterDefinition Character { get; private set; }
    public string CharacterId => Character != null ? Character.Id : PlayableCharacterCatalog.DefaultCharacterId;

    public void Apply(PlayableCharacterDefinition character)
    {
        Character = character ?? PlayableCharacterCatalog.Selected;
    }

    public void ApplySelected() => Apply(PlayableCharacterCatalog.Selected);

    public static PlayerCharacterIdentity ApplyTo(GameObject playerRoot)
    {
        if (playerRoot == null) return null;
        PlayerCharacterIdentity identity = playerRoot.GetComponent<PlayerCharacterIdentity>();
        if (identity == null) identity = playerRoot.AddComponent<PlayerCharacterIdentity>();
        identity.ApplySelected();
        return identity;
    }

    /// <summary>Applies the confirmed lobby character to the active player, if one exists.</summary>
    public static PlayerCharacterIdentity ApplyToLocalPlayer()
    {
        FPSPlayer packagePlayer = Object.FindAnyObjectByType<FPSPlayer>();
        if (packagePlayer != null)
            return ApplyTo(packagePlayer.transform.root.gameObject);
        FirstPersonController legacyPlayer = Object.FindAnyObjectByType<FirstPersonController>();
        if (legacyPlayer != null)
            return ApplyTo(legacyPlayer.gameObject);
        return null;
    }
}
