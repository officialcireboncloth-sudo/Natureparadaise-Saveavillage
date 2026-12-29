using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>One decoration model and how it is placed (see <see cref="WetlandDecor"/>).</summary>
[Serializable]
public sealed class WetlandPiece
{
    public GameObject prefab;
    [Min(0f)] public float weight = 1f;
    public float minScale = .85f, maxScale = 1.15f;
    [Tooltip("Floats on the water surface (duckweed, lotus). Otherwise it stands on the ground or the water bed.")]
    public bool floating;
    [Tooltip("For plants rooted in water: deepest water it can grow in, in metres (0 = land only).")]
    public float maxDepth;
    [Tooltip("Gets a trunk collider so the player walks around it (trees, big rocks, logs).")]
    public bool solid;
}

/// <summary>
/// The models used to dress the lake, rivers and swamp, and the animals that live there. Loaded from
/// Resources/Wildlife/Wetland Catalog by <see cref="WetlandDecor"/> and <see cref="HostileWildlife"/>.
/// </summary>
[CreateAssetMenu(menuName = "Game/World/Wetland Catalog")]
public sealed class WetlandCatalog : ScriptableObject
{
    [Header("Swamp (rawa)")]
    public List<WetlandPiece> swampTrees = new();
    public List<WetlandPiece> swampLand = new();
    public List<WetlandPiece> swampWater = new();

    [Header("Lake (danau)")]
    public List<WetlandPiece> lakeBank = new();
    public List<WetlandPiece> lakeWater = new();

    [Header("River (sungai)")]
    public List<WetlandPiece> riverBank = new();
    public List<WetlandPiece> riverWater = new();

    [Header("Animals")]
    public GameObject boar;
    public GameObject crocodile;

    [Header("Peaceful wildlife (see AmbientWildlife)")]
    public GameObject deer;
    public GameObject tapir;
    public GameObject monitorLizard;
    public GameObject python;
    public GameObject heron;
    public GameObject otter;
    public GameObject turtle;

    static WetlandCatalog loaded;
    public static WetlandCatalog Load() => loaded != null ? loaded : loaded = Resources.Load<WetlandCatalog>("Wildlife/Wetland Catalog");
}
