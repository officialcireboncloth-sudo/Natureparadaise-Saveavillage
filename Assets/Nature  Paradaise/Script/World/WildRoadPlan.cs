using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Where the lamps, bridges, benches, flowers and stones along the roads of the wild island (Pulau C) stand. Computed
/// from the painted road by WildRoadPlanner (editor), shown by <see cref="WildRoads"/>. Resources/World/Wild Road Plan.
/// </summary>
public sealed class WildRoadPlan : ScriptableObject
{
    public const string ResourcePath = "World/Wild Road Plan";

    [Serializable]
    public struct Model
    {
        public GameObject prefab;
        [Tooltip("Blocks the player: a slim post for lamps and signs, a box for benches.")]
        public bool post, box;
        [Tooltip("Small greenery: phones show only half of it.")]
        public bool small;
        [Tooltip("Butterflies like to stay around it.")]
        public bool flower;
    }

    [Serializable]
    public struct Piece
    {
        public int model;
        public Vector3 position;
        public Quaternion rotation;
        public float scale;
    }

    [Serializable]
    public struct Bridge
    {
        public Vector3 position;
        public Quaternion rotation;
        public Vector3 scale;
    }

    public GameObject bridgePrefab;
    public List<Bridge> bridges = new();
    public List<Model> models = new();
    public List<Piece> pieces = new();
}
