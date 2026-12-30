using UnityEngine;

/// <summary>What hunting uses and gives; filled by the editor's hunting item builder. Resources/Wildlife/Hunting Items.</summary>
public sealed class HuntingItems : ScriptableObject
{
    [Header("Hasil buruan")]
    public ItemSO meat;
    public ItemSO hide;
    public ItemSO fang;
    [Header("Amunisi")]
    public ItemSO arrow;
    [Tooltip("Batu biasa, dipakai ketapel.")]
    public ItemSO stone;
    [Header("Serigala")]
    public GameObject wolf;
    public Material wolfMaterial;
    public AnimationClip wolfIdle, wolfWalk, wolfTrot, wolfRun, wolfBark;

    static HuntingItems loaded;
    public static HuntingItems Load() => loaded != null ? loaded : loaded = Resources.Load<HuntingItems>("Wildlife/Hunting Items");
}
