using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class PillSpawner : MonoBehaviour
{
    [System.Serializable]
    public class PillType
    {
        public string name = "Pill";
        public GameObject prefab;
        public float weight = 25f;   //higher = more common
    }

    public static PillSpawner Instance { get; private set; }

    private readonly List<Transform> _spawnPoints = new List<Transform>();
    private readonly List<GameObject> _activePills = new List<GameObject>();
    private readonly List<GameObject> _reservedItems = new List<GameObject>();   //don't count toward the cap
    private float _timer;

    [SerializeField] private List<PillType> pillTypes = new List<PillType>();
    [SerializeField] private Vector2 intervalRange = new Vector2(20, 60);
    [SerializeField] private int maxActivePills = 5;
    [SerializeField] private float occupiedRadius = 0.3f;

    //Setup
    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        ResetTimer();
    }

    //Spawn points (supplied by rooms)
    public void Register(IEnumerable<Transform> points)
    {
        foreach (Transform point in points)
        {
            if (!_spawnPoints.Contains(point)) _spawnPoints.Add(point);
        }
    }

    public void Unregister(IEnumerable<Transform> points)
    {
        foreach (Transform point in points) _spawnPoints.Remove(point);
    }

    //Pill spawning
    private void Update()
    {
        _activePills.RemoveAll(pill => pill == null);
        _reservedItems.RemoveAll(item => item == null);
        _spawnPoints.RemoveAll(point => point == null);

        if (_spawnPoints.Count == 0) return;   //room is swapping

        if (_activePills.Count >= Mathf.RoundToInt(UpgradeManager.Get("maxPills", maxActivePills)))
        {
            ResetTimer();
            return;
        }

        _timer -= Time.deltaTime;
        if (_timer > 0f) return;

        Transform spot = GetFreeSpawnPoint();
        if (spot != null)
        {
            GameObject pill = Instantiate(PickPrefab(), spot.position, spot.rotation);
            SceneManager.MoveGameObjectToScene(pill, gameObject.scene);   //survives room swaps
            _activePills.Add(pill);
        }

        ResetTimer();
    }

    private void ResetTimer()
    {
        float scale = Mathf.Max(0.1f, UpgradeManager.Get("pillInterval", 1f));
        _timer = Random.Range(intervalRange.x, intervalRange.y) * scale;
    }

    private GameObject PickPrefab()
    {
        float total = 0f;
        foreach (PillType type in pillTypes) total += type.weight;

        float roll = Random.value * total;
        foreach (PillType type in pillTypes)
        {
            roll -= type.weight;
            if (roll <= 0f) return type.prefab;
        }
        return null;
    }

    private Transform GetFreeSpawnPoint()
    {
        var occupants = new List<GameObject>(_activePills);
        occupants.AddRange(_reservedItems);

        var free = new List<Transform>();
        foreach (Transform point in _spawnPoints)
        {
            if (point == null) continue;

            bool taken = false;
            foreach (GameObject occupant in occupants)
            {
                if (occupant != null && Vector3.Distance(occupant.transform.position, point.position) < occupiedRadius)
                    taken = true;
            }
            if (!taken) free.Add(point);
        }

        if (free.Count == 0) return null;
        return free[Random.Range(0, free.Count)];
    }

    //Placing other items
    public bool CanPlaceItem()
    {
        return FindSpotForItem(out _, out _);
    }

    public GameObject PlaceItem(GameObject prefab)
    {
        if (!FindSpotForItem(out Transform spot, out GameObject pillToDelete)) return null;

        if (pillToDelete != null)
        {
            _activePills.Remove(pillToDelete);
            Destroy(pillToDelete);
        }

        GameObject item = Instantiate(prefab, spot.position, spot.rotation);
        SceneManager.MoveGameObjectToScene(item, gameObject.scene);
        _reservedItems.Add(item);
        return item;
    }

    private bool FindSpotForItem(out Transform spot, out GameObject pillToDelete)
    {
        pillToDelete = null;
        spot = GetFreeSpawnPoint();
        if (spot != null) return true;

        //No free spot: replace a pill sitting on one
        var options = new List<(Transform spot, GameObject pill)>();
        foreach (Transform point in _spawnPoints)
        {
            if (point == null) continue;

            foreach (GameObject pill in _activePills)
            {
                if (pill != null && Vector3.Distance(pill.transform.position, point.position) < occupiedRadius)
                    options.Add((point, pill));
            }
        }
        if (options.Count == 0) return false;

        (spot, pillToDelete) = options[Random.Range(0, options.Count)];
        return true;
    }
}