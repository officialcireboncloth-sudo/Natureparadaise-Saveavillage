using System;
using UnityEngine;

/// <summary>Everything the player chose when making their character. Kept in the save file.</summary>
[Serializable]
public sealed class CharacterLook
{
    public bool made, female;
    public string playerName = "", farmName = "";
    /// <summary>-1 to 1: thin to fat, short to tall, soft to muscular, narrow to broad, small to large, low to high.</summary>
    public float weight, height, muscle, shoulders, hips, chest, chestLift, seat, seatLift;
    /// <summary>Places in the lists of their own sex. Hair 0 is bald, shoes 0 is barefoot, bag 0 is none. New pieces are only ever added at the end of a list.</summary>
    public int hair = 1, headShape, eyes, brows, top, bottom, shoes = 1, bag;
    /// <summary>See-through means: as the piece was painted.</summary>
    public Color skinColor = new(.80f, .56f, .40f), hairColor = new(.20f, .14f, .12f), topColor = Color.clear, bottomColor = Color.clear, shoesColor = Color.clear, bagColor = Color.clear;

    public static readonly string[] HeadShapes = { "Oval", "Bulat", "Lonjong", "Rahang tegas", "Lancip", "Lembut", "Tirus", "Imut" };
    public float Scale => 1f + height * .07f;
    public CharacterLook Copy() => JsonUtility.FromJson<CharacterLook>(JsonUtility.ToJson(this));
}
