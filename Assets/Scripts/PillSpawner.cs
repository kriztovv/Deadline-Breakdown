using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;

public class PillSpawner : MonoBehaviour
{
    [Serializable]
    public class PillType
    {
        public string name = "Pill";
        public GameObject prefab;
        [Min(0f)] public float weight = 25f; // relative chance, higher = more common
    }

    public static PillSpawner Instance { get; private set; }

    [Header("Pill Types")]
    [SerializeField] private List<PillType> pillTypes = new List<PillType>();

    [Header("Spawning")]
    [SerializeField] private Vector2 intervalRange = new Vector2(20, 60);
    [SerializeField] private int maxActivePills = 5;
    [SerializeField] private float occupiedRadius = 0.3f;

    // filled by the PillSpawnPoints script of whichever room is loaded
    private readonly List<Transform> spawnPoints = new List<Transform>();
    private readonly List<GameObject> activePills = new List<GameObject>();

    // Non-pill items placed on a spot (e.g. the door's money). They occupy a spot, but don't
    // count toward the pill cap and are never deleted to make room.
    private readonly List<GameObject> reservedItems = new List<GameObject>();
    private float timer;

    private void Awake() => Instance = this;

    private void Start() => ResetTimer();

    // ---------- Spawn points are supplied by the rooms ----------

    public void Register(IEnumerable<Transform> points)
    {
        foreach (Transform p in points)
            if (p != null && !spawnPoints.Contains(p)) spawnPoints.Add(p);
    }

    public void Unregister(IEnumerable<Transform> points)
    {
        foreach (Transform p in points) spawnPoints.Remove(p);
    }

    private void Update()
    {
        activePills.RemoveAll(p => p == null);
        reservedItems.RemoveAll(p => p == null);
        spawnPoints.RemoveAll(p => p == null);

        // no room loaded (a moment during a room swap): wait instead of wasting a spawn
        if (spawnPoints.Count == 0) return;

        int cap = Mathf.RoundToInt(UpgradeManager.Get("maxPills", maxActivePills));

        if (activePills.Count >= cap)
        {
            ResetTimer();
            return;
        }

        timer -= Time.deltaTime;
        if (timer > 0f) return;

        Transform point = GetFreeSpawnPoint();
        GameObject prefab = PickPrefab();
        if (point != null && prefab != null)
        {
            GameObject pill = Instantiate(prefab, point.position, point.rotation);
            SceneManager.MoveGameObjectToScene(pill, gameObject.scene);   // keep it in the persistent scene, not the active room
            activePills.Add(pill);
        }

        ResetTimer();
    }

    private GameObject PickPrefab()
    {
        float total = 0f;
        foreach (PillType t in pillTypes)
            if (t.prefab != null) total += t.weight;

        if (total <= 0f) return null;

        float roll = Random.value * total;
        foreach (PillType t in pillTypes)
        {
            if (t.prefab == null) continue;
            roll -= t.weight;
            if (roll <= 0f) return t.prefab;
        }

        return null;
    }

    private void ResetTimer()
    {
        float scale = Mathf.Max(0.1f, UpgradeManager.Get("pillInterval", 1f));   // 1 = normal, 0.8 = 20% faster
        timer = Random.Range(intervalRange.x, intervalRange.y) * scale;
        //Debug.Log($"[PillSpawner] next pill in {timer:F1}s (scale = {scale})");
    }

    private Transform GetFreeSpawnPoint()
    {
        var free = new List<Transform>();
        foreach (Transform point in spawnPoints)
            if (point != null && !IsTaken(point)) free.Add(point);

        return free.Count > 0 ? free[Random.Range(0, free.Count)] : null;
    }

    // A spot is taken if a pill or a reserved item sits on it
    private bool IsTaken(Transform point)
    {
        foreach (GameObject pill in activePills)
            if (pill != null && Vector3.Distance(pill.transform.position, point.position) < occupiedRadius)
                return true;

        foreach (GameObject item in reservedItems)
            if (item != null && Vector3.Distance(item.transform.position, point.position) < occupiedRadius)
                return true;

        return false;
    }

    // ---------- Placing other items on the spots (used by the door action) ----------

    /// <summary>True if an item could be placed right now: a free spot, or a pill that can be replaced.</summary>
    public bool CanPlaceItem() => FindSpotForItem(out _, out _);

    /// <summary>
    /// Spawns the prefab on a free spot. If every spot is taken, a random pill that sits on a spot
    /// is deleted and its spot is used. Returns the new object, or null if nothing could be placed.
    /// </summary>
    public GameObject PlaceItem(GameObject prefab)
    {
        if (prefab == null || !FindSpotForItem(out Transform spot, out GameObject pillToDelete))
            return null;

        if (pillToDelete != null)
        {
            activePills.Remove(pillToDelete);
            Destroy(pillToDelete);
        }

        GameObject item = Instantiate(prefab, spot.position, spot.rotation);
        SceneManager.MoveGameObjectToScene(item, gameObject.scene);   // survives room swaps like the pills do
        reservedItems.Add(item);
        return item;
    }

    private bool FindSpotForItem(out Transform spot, out GameObject pillToDelete)
    {
        pillToDelete = null;

        spot = GetFreeSpawnPoint();
        if (spot != null) return true;

        // No free spot: collect every (spot, pill) pair where a pill sits on a spot.
        // Pills that were picked up and carried away don't sit on a spot, so they're never chosen.
        var options = new List<(Transform spot, GameObject pill)>();
        foreach (Transform point in spawnPoints)
        {
            if (point == null) continue;
            foreach (GameObject pill in activePills)
                if (pill != null && Vector3.Distance(pill.transform.position, point.position) < occupiedRadius)
                    options.Add((point, pill));
        }

        if (options.Count == 0) return false;

        var pick = options[Random.Range(0, options.Count)];
        spot = pick.spot;
        pillToDelete = pick.pill;
        return true;
    }
}