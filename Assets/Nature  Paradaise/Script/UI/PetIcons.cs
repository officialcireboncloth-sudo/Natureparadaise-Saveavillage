using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Painted pictures for the animal menus, by file name from Resources/UI/IkonHewan. A picture that is not there yet gives
/// null and the menu keeps its simple drawn sign, so new ones only have to be put into the folder.
/// </summary>
public static class PetIcons
{
    public const string Nurse = "ic_rawat", End = "ic_habisi", Food = "ic_makan", Follow = "ic_ikut", Stay = "ic_tunggu", Home = "ic_pulang", Free = "ic_lepas", CallAll = "ic_panggil_semua", Whistle = "ic_siul", Health = "ic_darah";
    static readonly Dictionary<string, Sprite> loaded = new();

    public static Sprite Get(string name)
    {
        if (loaded.TryGetValue(name, out Sprite sprite)) return sprite;
        var texture = Resources.Load<Texture2D>("UI/IkonHewan/" + name);
        return loaded[name] = texture == null ? null : Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect);
    }

    /// <summary>The painted head of a wild animal, else a picture taken of its model.</summary>
    public static Sprite Head(WildKind kind) => Get(kind switch
    {
        WildKind.Wolf => "kepala_serigala",
        WildKind.Boar => "kepala_babi_hutan",
        WildKind.Crocodile => "kepala_buaya",
        WildKind.Deer => "kepala_rusa",
        _ => "kepala_biawak",
    }) ?? WildPet.Portrait(kind);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() => loaded.Clear();
}
