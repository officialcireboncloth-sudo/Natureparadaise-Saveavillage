using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>The player's own character: set by a new game or a save, and put on the player in every scene. Without one the player looks as before.</summary>
public static class PlayerLook
{
    public static CharacterLook Current { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Begin() { Current = null; SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded; }
    static void Loaded(Scene scene, LoadSceneMode mode) { var player = Object.FindFirstObjectByType<PlayerController>(); if (player != null && Current != null && player.GetComponentInChildren<CharacterOutfit>(true) == null) Put(player.gameObject, Current); }

    public static void Set(CharacterLook look)
    {
        Current = look != null && look.made ? look.Copy() : null;
        var player = Object.FindFirstObjectByType<PlayerController>(); if (player != null) Put(player.gameObject, Current);
    }

    /// <summary>Dresses any copy of the player's figure. Null gives the old one-piece body back.</summary>
    public static CharacterOutfit Put(GameObject figure, CharacterLook look)
    {
        var body = figure.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(s => s.name == "PlayerModel"); if (body == null) return null;
        var rig = body.GetComponentInParent<Animator>(true); var tall = rig != null && rig.GetComponent<CharacterController>() == null ? rig.transform : null;
        var holder = body.transform.parent.Find(CharacterOutfit.Name); var outfit = holder != null ? holder.GetComponent<CharacterOutfit>() : null; var parts = look != null && look.made ? CharacterParts.Of(look.female) : null;
        if (holder != null && (outfit == null || outfit.Parts != parts)) { if (outfit != null) { outfit.Stretch(tall, 1); outfit.Leave(); } holder.name = "Lepas"; holder.gameObject.SetActive(false); Object.Destroy(holder.gameObject); outfit = null; }
        if (parts == null) { body.enabled = true; return null; }
        if (outfit == null) { outfit = parts.Wear(body); outfit.Drive(rig); }
        outfit.Dress(look); outfit.Stretch(tall, look.Scale); return outfit;
    }
}
