using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The lawn, tufts and flowers that cover the wild island (Pulau C), in the look of the Meadow Environment pack: what grows
/// how densely, and where it may grow. Made by WildRoadPlanner (editor), grown by <see cref="WildRoads"/>.
/// </summary>
public sealed class MeadowCoverPlan : ScriptableObject
{
    public const string ResourcePath = "World/Meadow Cover";

    [Serializable]
    public struct Plant
    {
        public GameObject prefab;
        [Tooltip("Versi ringan untuk HP (boleh kosong).")]
        public GameObject phone;
        [Tooltip("Rumpun per meter persegi di tempat paling subur.")]
        public float perSquare;
        public Vector2 size;
        [Tooltip("Pola petak: rumpun dengan nomor pola yang sama tumbuh bersama.")]
        public int pattern;
        [Tooltip("Mulai tumbuh dan penuh pada nilai pola ini (0-1).")]
        public Vector2 share;
        [Tooltip("Jenis bunga (1..): hanya tumbuh di petak bunga jenis itu. 0 = rumput dan daun, memakai pola.")]
        public int species;
    }

    [Tooltip("Lebar petak tiap pola, dalam meter.")]
    public List<float> patterns = new();
    public List<Plant> plants = new();
    [Tooltip("Pewarnaan tanah di pulau ini saat main: rumput lebih cerah, jalan lebih hangat.")]
    public Color grassTint = Color.white, dirtTint = Color.white, leafTint = Color.white;
    public int width, height;
    [HideInInspector] public byte[] grass, bloom, species;
}
