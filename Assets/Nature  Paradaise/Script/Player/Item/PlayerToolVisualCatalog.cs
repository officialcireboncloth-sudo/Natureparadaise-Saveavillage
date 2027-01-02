using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName="Nature Paradise/Player/Tool Visual Catalog")]
public sealed class PlayerToolVisualCatalog : ScriptableObject
{
    public const string ResourcePath="Player/Player Tool Visual Catalog";

    [Serializable]
    public sealed class LevelVisual
    {
        [Min(2)] public int level = 2;
        public GameObject prefab;
        public Sprite icon;
    }

    [Serializable]
    public sealed class Entry
    {
        public string id;
        public PlayerToolType tool;
        [Tooltip("Prefab dalam meter, pivot tepat pada genggaman.")]
        public GameObject prefab;
        [Tooltip("Offset dari pusat telapak dalam meter, mengikuti rotasi RightHand. Pivot prefab harus berada pada gagang.")]
        public Vector3 handPosition=new(.025f,0f,0f);
        [Tooltip("Rotasi alat relatif telapak saat aksi. Fit kapak/palu/sabit dikalibrasi dari clip; penyiram memakai cerat lokal +X.")]
        public Vector3 handEuler=new(0f,-90f,90f);
        [Tooltip("Rotasi lokal saat dibawa untuk workGrip, relatif titik genggaman tangan. Alat tetap mengikuti ayunan walk/run.")]
        public Vector3 carryHandEuler=new(0f,-90f,90f);
        [Min(.01f)] public float scale=1f;
        [Tooltip("Gagang lokal +Z menuju kepala; +Y mata pacul/kapak atau muka palu; sabit +X normal bidang bilah. Penyiram memakai cerat +X/badan +Y. Pose dibedakan antara membawa dan memakai.")]
        public bool workGrip;
        [Tooltip("Gunakan tangan kiri pada secondHandGrip selama aksi; sabit tetap satu tangan.")]
        public bool twoHandsDuringAction=true;
        public bool twoHandsWhileCarrying;
        [Tooltip("Titik genggaman tangan kiri pada prefab, dalam meter sebelum scale.")]
        public Vector3 secondHandGrip=new(0f,0f,.25f);
        [Tooltip("Jari-jari gagang utama dalam meter. Nol = diukur sendiri dari mesh; isi bila mesh gagangnya terputus-putus.")]
        public float handleRadius;
        [Tooltip("Tengah gagang dari pivot (sebelum scale) dan arahnya; hanya dipakai bila handleRadius diisi.")]
        public Vector3 handleMiddle, handleAlong=Vector3.forward;
        [Tooltip("Arah gagang saat membawa, relatif arah player.")]
        public Vector3 carryDirection=new(0f,-.75f,.66f);
        [Tooltip("Normal bidang ayunan relatif player. Nol memakai arah target lama; diisi oleh kalibrasi clip untuk kapak/palu agar muka alat tidak berputar miring saat benturan.")]
        public Vector3 actionPlaneNormal;
        [Tooltip("Model dan ikon opsional per level. Slot kosong memakai model dan ikon dasar. Model harus memakai pivot dan anchor yang sama.")]
        public List<LevelVisual> levelVisuals = new();

        public GameObject PrefabForLevel(int level)
        {
            GameObject variant = FindLevel(level)?.prefab;
            return variant != null ? variant : prefab;
        }

        public Sprite IconForLevel(int level)
        {
            Sprite variant = FindLevel(level)?.icon;
            return variant != null ? variant : null;
        }

        LevelVisual FindLevel(int level)
        {
            if (level < 2 || levelVisuals == null) return null;
            foreach (LevelVisual visual in levelVisuals)
                if (visual != null && visual.level == level) return visual;
            return null;
        }
    }
    public List<Entry> entries=new();
    public Entry Find(PlayerToolType tool)
    {
        if (tool == PlayerToolType.None) return null;
        foreach (Entry entry in entries)
            if (entry != null && entry.tool == tool && entry.prefab != null) return entry;
        return null;
    }
    public Entry Find(string id)=>entries.Find(x=>x!=null && x.id==id && x.prefab!=null);
}
