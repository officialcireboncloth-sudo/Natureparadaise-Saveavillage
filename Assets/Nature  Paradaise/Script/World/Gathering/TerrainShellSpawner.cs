using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class TerrainShellSaveData
{
    public string terrainId;
    public int day;
    public List<Vector2Int> collectedCells;
}

[DisallowMultipleComponent]
[RequireComponent(typeof(Terrain))]
public sealed class TerrainShellSpawner : MonoBehaviour
{
    const float SpawnRadius = 42f;
    const float DespawnRadius = 48f;
    const int SpawnsPerRefresh = 8;

    static readonly List<TerrainShellSpawner> Active = new();

    [SerializeField] string terrainId;
    [SerializeField] TerrainLayer shellLayer;
    [SerializeField] Transform seaSurface;
    [SerializeField] ItemSO[] shellItems = Array.Empty<ItemSO>();
    [SerializeField, HideInInspector] ItemSO shellItem;
    [SerializeField, Min(1f)] float spacing = 5f;
    [SerializeField, Range(.05f, 1f)] float minimumPaintWeight = .5f;
    [SerializeField, Min(0f)] float clearanceAboveSea = .25f;
    [SerializeField, Range(0f, 90f)] float maximumSlope = 28f;

    readonly Dictionary<Vector2Int, Vector3?> sampledCells = new();
    readonly Dictionary<Vector2Int, WorldItemPickup> pickups = new();
    readonly List<Vector2Int> cellsToRemove = new();
    readonly HashSet<Vector2Int> collectedCells = new();
    readonly List<ItemSO> spawnItems = new();
    Terrain terrain;
    TerrainData sampledTerrainData;
    Transform player;
    float sampledMinimumHeight;
    int collectedDay = -1;
    float nextRefresh;

    static int Today => TimeManager.Instance != null ? TimeManager.Instance.day : 1;

    void Awake() => terrain = GetComponent<Terrain>();

    void OnEnable()
    {
        spawnItems.Clear();
        foreach (ItemSO item in shellItems)
        {
            if (item != null && item.worldPrefab != null && !spawnItems.Contains(item))
                spawnItems.Add(item);
        }
        if (spawnItems.Count == 0 && shellItem != null && shellItem.worldPrefab != null)
            spawnItems.Add(shellItem);

        Active.Add(this);
        nextRefresh = 0f;
    }

    void OnDisable()
    {
        Active.Remove(this);
        ClearPickups();
        sampledCells.Clear();
    }

    void Update()
    {
        if (Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + .4f;

        if (player == null || !player.gameObject.activeInHierarchy)
            player = FindFirstObjectByType<PlayerController>()?.transform;
        TerrainData data = terrain.terrainData;
        if (player == null || data == null || seaSurface == null || shellLayer == null ||
            spawnItems.Count == 0) return;

        SynchronizeDay();
        float minimumHeight = seaSurface.position.y + clearanceAboveSea;
        CullPickups(player.position, minimumHeight);

        Vector3 origin = terrain.GetPosition();
        Vector3 local = player.position - origin;
        Vector3 size = data.size;
        if (local.x < -SpawnRadius || local.z < -SpawnRadius ||
            local.x > size.x + SpawnRadius || local.z > size.z + SpawnRadius) return;

        int layerIndex = Array.IndexOf(data.terrainLayers, shellLayer);
        if (layerIndex < 0) return;
        if (sampledTerrainData != data || !Mathf.Approximately(sampledMinimumHeight, minimumHeight))
        {
            sampledCells.Clear();
            sampledTerrainData = data;
            sampledMinimumHeight = minimumHeight;
        }

        float cellSize = Mathf.Max(1f, spacing);
        RectInt cells = CellsInRange(local, size, cellSize, SpawnRadius);
        int remaining = SpawnsPerRefresh;
        for (int z = cells.yMin; z < cells.yMax; z++)
        for (int x = cells.xMin; x < cells.xMax; x++)
        {
            Vector2Int cell = new(x, z);
            if (collectedCells.Contains(cell) || pickups.ContainsKey(cell)) continue;
            if (!sampledCells.TryGetValue(cell, out Vector3? point))
            {
                point = FindPaintedPoint(data, layerIndex, cell, cellSize, origin, minimumHeight);
                sampledCells.Add(cell, point);
            }
            if (!point.HasValue || HorizontalDistanceSquared(point.Value, player.position) > SpawnRadius * SpawnRadius) continue;
            SpawnPickup(cell, point.Value);
            if (--remaining == 0) return;
        }
    }

    static RectInt CellsInRange(Vector3 local, Vector3 size, float cellSize, float radius)
    {
        int left = Mathf.Max(0, Mathf.FloorToInt((local.x - radius) / cellSize));
        int bottom = Mathf.Max(0, Mathf.FloorToInt((local.z - radius) / cellSize));
        int right = Mathf.Min(Mathf.CeilToInt(size.x / cellSize), Mathf.FloorToInt((local.x + radius) / cellSize) + 1);
        int top = Mathf.Min(Mathf.CeilToInt(size.z / cellSize), Mathf.FloorToInt((local.z + radius) / cellSize) + 1);
        return new RectInt(left, bottom, Mathf.Max(0, right - left), Mathf.Max(0, top - bottom));
    }

#if UNITY_EDITOR
    readonly List<Vector3> previewPoints = new();
    RectInt previewCells;
    double nextPreviewRefresh;

    void OnDrawGizmosSelected()
    {
        if (Application.isPlaying || shellLayer == null || seaSurface == null) return;
        var view = UnityEditor.SceneView.currentDrawingSceneView;
        Terrain previewTerrain = GetComponent<Terrain>();
        TerrainData data = previewTerrain != null ? previewTerrain.terrainData : null;
        if (view == null || data == null) return;

        Vector3 origin = previewTerrain.GetPosition();
        float cellSize = Mathf.Max(1f, spacing);
        RectInt cells = CellsInRange(view.pivot - origin, data.size, cellSize, SpawnRadius);
        double now = UnityEditor.EditorApplication.timeSinceStartup;
        if (cells != previewCells || now >= nextPreviewRefresh)
        {
            previewPoints.Clear();
            previewCells = cells;
            nextPreviewRefresh = now + .5;
            int layerIndex = Array.IndexOf(data.terrainLayers, shellLayer);
            if (layerIndex >= 0)
            {
                float minimumHeight = seaSurface.position.y + clearanceAboveSea;
                foreach (Vector2Int cell in cells.allPositionsWithin)
                {
                    Vector3? point = FindPaintedPoint(data, layerIndex, cell, cellSize, origin, minimumHeight);
                    if (point.HasValue) previewPoints.Add(point.Value);
                }
            }
        }

        Color previous = Gizmos.color;
        Gizmos.color = new Color(1f, .76f, .27f);
        foreach (Vector3 point in previewPoints)
            Gizmos.DrawWireSphere(point + Vector3.up * .2f, .38f);
        Gizmos.color = previous;
    }
#endif

    Vector3? FindPaintedPoint(TerrainData data, int layerIndex, Vector2Int cell, float cellSize,
        Vector3 origin, float minimumHeight)
    {
        // Leave a gap between neighboring spawn cells while preserving saved cell IDs.
        if (((cell.x + cell.y) & 1) != 0) return null;

        Vector3 size = data.size;
        int mapWidth = data.alphamapWidth;
        int mapHeight = data.alphamapHeight;
        float pixelsPerMetreX = mapWidth / size.x;
        float pixelsPerMetreZ = mapHeight / size.z;
        int xMin = Mathf.CeilToInt(cell.x * cellSize * pixelsPerMetreX - .5f);
        int zMin = Mathf.CeilToInt(cell.y * cellSize * pixelsPerMetreZ - .5f);
        int xMax = Mathf.Min(mapWidth, Mathf.CeilToInt((cell.x + 1) * cellSize * pixelsPerMetreX - .5f));
        int zMax = Mathf.Min(mapHeight, Mathf.CeilToInt((cell.y + 1) * cellSize * pixelsPerMetreZ - .5f));
        int width = xMax - xMin;
        int height = zMax - zMin;
        if (width <= 0 || height <= 0) return null;

        float[,,] paint = data.GetAlphamaps(xMin, zMin, width, height);
        int pixelCount = width * height;
        int start = (int)(CellHash(cell) % (uint)pixelCount);
        for (int offset = 0; offset < pixelCount; offset++)
        {
            int index = (start + offset) % pixelCount;
            int x = index % width;
            int z = index / width;
            if (paint[z, x, layerIndex] < minimumPaintWeight) continue;

            float u = (xMin + x + .5f) / mapWidth;
            float v = (zMin + z + .5f) / mapHeight;
            float worldY = origin.y + data.GetInterpolatedHeight(u, v);
            if (worldY < minimumHeight || data.GetSteepness(u, v) > maximumSlope) continue;

            int holes = data.holesResolution;
            if (holes > 0 && data.IsHole(Mathf.FloorToInt(u * holes), Mathf.FloorToInt(v * holes))) continue;
            return new Vector3(origin.x + u * size.x, worldY + .015f, origin.z + v * size.z);
        }
        return null;
    }

    void SpawnPickup(Vector2Int cell, Vector3 position)
    {
        uint hash = CellHash(cell);
        // Keep the same item when the player's movement unloads and reloads this cell.
        ItemSO item = spawnItems[(int)((hash >> 16) % (uint)spawnItems.Count)];
        Quaternion rotation = Quaternion.Euler(0f, hash % 360u, 0f);
        GameObject shell = Instantiate(item.worldPrefab, position, rotation, transform);
        shell.name = item.itemName;
        shell.transform.localScale = item.worldScale == Vector3.zero ? Vector3.one : item.worldScale;
        SphereCollider trigger = shell.AddComponent<SphereCollider>();
        trigger.radius = .24f;
        trigger.center = Vector3.up * .08f;
        WorldItemPickup pickup = shell.AddComponent<WorldItemPickup>();
        pickup.Initialize(item, onCollected: () =>
        {
            SynchronizeDay();
            collectedCells.Add(cell);
            CoopSession.ShellTaken(terrainId, cell);
        });
        pickups.Add(cell, pickup);
    }

    void CullPickups(Vector3 playerPosition, float minimumHeight)
    {
        cellsToRemove.Clear();
        foreach (var pair in pickups)
        {
            WorldItemPickup pickup = pair.Value;
            if (pickup == null || pickup.transform.position.y < minimumHeight ||
                HorizontalDistanceSquared(pickup.transform.position, playerPosition) > DespawnRadius * DespawnRadius)
            {
                RemovePickup(pickup);
                cellsToRemove.Add(pair.Key);
            }
        }
        foreach (Vector2Int cell in cellsToRemove) pickups.Remove(cell);
    }

    void ClearPickups()
    {
        foreach (WorldItemPickup pickup in pickups.Values) RemovePickup(pickup);
        pickups.Clear();
    }

    static void RemovePickup(WorldItemPickup pickup)
    {
        if (pickup == null) return;
        pickup.gameObject.SetActive(false);
        Destroy(pickup.gameObject);
    }

    void SynchronizeDay()
    {
        int today = Today;
        if (collectedDay == today) return;
        collectedCells.Clear();
        collectedDay = today;
    }

    static float HorizontalDistanceSquared(Vector3 a, Vector3 b)
    {
        float x = a.x - b.x;
        float z = a.z - b.z;
        return x * x + z * z;
    }

    static uint CellHash(Vector2Int cell) => unchecked((uint)cell.x * 73856093u ^ (uint)cell.y * 19349663u ^ 83492791u);

    public static List<TerrainShellSaveData> CaptureAll()
    {
        var result = new List<TerrainShellSaveData>(Active.Count);
        foreach (TerrainShellSpawner spawner in Active)
        {
            spawner.SynchronizeDay();
            result.Add(new TerrainShellSaveData
            {
                terrainId = spawner.terrainId,
                day = spawner.collectedDay,
                collectedCells = new List<Vector2Int>(spawner.collectedCells)
            });
        }
        return result;
    }

    /// <summary>On a visit: someone else picked these up.</summary>
    public static void Echo(TerrainShellSaveData taken)
    {
        if (taken?.collectedCells == null || taken.day != Today) return;
        foreach (TerrainShellSpawner spawner in Active)
        {
            if (spawner.terrainId != taken.terrainId) continue;
            spawner.SynchronizeDay();
            foreach (Vector2Int cell in taken.collectedCells)
                if (spawner.collectedCells.Add(cell) && spawner.pickups.TryGetValue(cell, out WorldItemPickup shell)) { RemovePickup(shell); spawner.pickups.Remove(cell); }
        }
    }

    public static void RestoreAll(List<TerrainShellSaveData> saved)
    {
        int today = Today;
        foreach (TerrainShellSpawner spawner in Active)
        {
            spawner.ClearPickups();
            spawner.collectedDay = today;
            spawner.collectedCells.Clear();
            TerrainShellSaveData state = saved?.Find(entry => entry != null && entry.terrainId == spawner.terrainId);
            if (state?.collectedCells != null && state.day == today)
                spawner.collectedCells.UnionWith(state.collectedCells);
            spawner.nextRefresh = 0f;
        }
    }
}
